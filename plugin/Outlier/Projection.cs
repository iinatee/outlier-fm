using System;
using System.Collections.Generic;
using System.Linq;
using FM.UI;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// The owner 14 Dec 19:30: "Can the graphs in the team and player analytics be replaced with outlier projections.
// They're cleaner and easier to interact with."
// Every FM scatter chart in the Data Hub's analytics tiles (Team Analytics, Player Analytics and the other tabs of
// the Data Hub switch; not Key Findings, which has its own Outlier screen, and not FM's opened card, which Expand
// replaces) is drawn as Outlier's scatter plot instead: the same plot as Key Findings (dots, dashed league
// averages, ours in pink and named, a hover tip on every dot with both values and their percentile among the dots).
// FM's chart stays in place for layout and data; only its own drawing is hidden (visibility), and the Outlier plot
// sits inside it at the same size. Rebuilt whenever FM gives the chart new data. Logged as "projection:".
// 0.7.61 (owner 20:59 on the pizzas: "Better but cluttered. Don't show the attribute number outside the graph."):
// FM's own pizza labels set their own visibility, so hiding the chart left them showing on top of Outlier's. Every
// FM child of an Outlier-drawn chart is now taken out of the layout (display none; given back if Outlier stops
// drawing it), re-done the moment FM rebuilds its labels. Outlier's labels are the measure names only (values stay
// in the hover tip), 12 px like Key Findings' pizza, and the pizza takes the largest radius at which every name sits
// inside the chart (4 px in at the sides, 6 at top and bottom), its anchor gap from the ring kept, clear of the
// others (PizzaLabels.FitR); a two-word name at the side goes on two lines where that gives the pizza more room.
// 0.7.63 (owner 23:05: "The team and player graphs still display the old fm graphs to begin with, then load the
// outlier ones. it's a weird flash"). FM's chart used to stay visible from its first frame until Outlier's plot was
// built (one chart a frame, after layout: up to ~8 frames on Team Analytics). Now FM's drawing is hidden from the
// first moment Outlier hears of the chart (FM binding it to its tile, giving it data, making its labels, or at the
// latest FM's own draw call, which is then skipped) when it is in the analytics or not on screen yet; the next frame
// gives back any chart that turns out to be elsewhere. Outlier's plot fades in over 0.15 s when first drawn (later
// rebuilds swap in place). A chart Outlier can't draw within 3 s (no data from FM) gets FM's drawing back (hidden
// again the moment its data comes); one too small for Outlier's names keeps FM's at once.
// One "projection: N graphs drawn by Outlier ..." line per screen says how each was hidden, how soon Outlier's came,
// and how many frames showed FM's drawing (should be 0).
internal static class Projection
{
    private const string Name = "olr-proj";
    private const string SwitchName = "DataHubTabsContent";
    private const float PizzaFont = 12f, EdgeGap = 4f, EdgeGapY = 6f, MinR = 32f;
    private const float FadeIn = 0.15f, HoldMax = 3f;
    private sealed class P
    {
        public VisualElement Chart; public FMScatterChart Scatter; public FMSpiderChart Spider; public VisualElement Plot;
        public float CheckAt; public bool Dirty = true; public float Since; public string Sig;
        public List<object> Keep = new(); public readonly List<VisualElement> Hidden = new();
        // 0.7.63 (owner 23:05 "a weird flash"): FM's drawing hidden from the first moment Outlier knows the chart
        public bool Early, Caught, Repainted, Faded, Counted, GivenBack; public sbyte Elig = -1; public float FirstSeen, EarlyAt, Off = -1f, ParkAt; public string Via = "";
        // FM's own inline visibility on the chart before Outlier first hid it, put back when Outlier lets go
        public bool VisSaved; public StyleKeyword VisKw = StyleKeyword.Null; public Visibility VisVal;
        // 0.7.81: the panel's version when the last 1 s check found the plot in place with FM's drawing out of sight (0: none)
        public uint CheckVer;
        // 0.7.84: on Team Analytics (one dot a club; its pizzas are our team's): scatters give LeagueFigures the clubs'
        // figures, pizzas take them. Set wherever Elig is (Classify; second review: two of the three places left it
        // false, so scatters not yet drawn were never waited for)
        public bool Team;
        // 0.9.0: the tile's own texts while Insight's graph is on it (one per chart, whatever its graphs)
        public InsightPlot.Chrome Chrome;
        public Insight.Plan Words;      // a team pizza's verdict and sentence, in place of FM's
        // 0.10.13: until when FM may still be putting its dots in, and what the last look saw (Late)
        public float LateUntil; public int LateCount = -1; public IntPtr LateLast;
        // 0.23.1: the size a pizza was drawn at and its tile's then; until which frame its size is compared in each; that it is to be drawn for its size alone
        public float W, H, RoomW, RoomH; public int LookTo; public bool Sized;
        // 0.42: on a player's own page (ManPage): what was read while the player's dot is looked for, since when, when again, whose page that was, their place in FM's list
        public bool Man; public KeyFindings.Scatter Held; public float AskFrom, TryAt, StrayAt; public int Turn = -1, Me = -1;
        // the Data Hub's player graphs compare with every player of the league (Everyone): since when that is asked for, what it came to, and the axes FM's own dots were kept for
        public float AllFrom, ReadyFrom; public KeyFindings.Scatter All; public string FmFor; public VisualElement Waits;
        public VisualElement Part;   // 0.19: the part of the Data Hub it is in
    }
    private static readonly Dictionary<IntPtr, P> Charts = new();
    private static readonly Held<bool> Rejected = new(60f, 2000);   // 0.7.78: holds each chart (Held.cs)
    // separate log budgets: a repeating line must never spend another's (0.7.59's pizza lines never printed)
    private static int _errNotes, _pizzaNotes, _smallNotes, _scatterNotes, _valueNotes, _built, _sumNotes, _holdNotes, _feedNotes;

    public static void Install(Harmony h)
    {
        try
        {
            h.Patch(AccessTools.Method(typeof(FMScatterChart), nameof(FMScatterChart.SetFMScatterChartData)),
                postfix: new HarmonyMethod(typeof(Projection), nameof(DataPostfix)));
            Out.Line("projection: Data Hub analytics scatters will be drawn as Outlier plots");
        }
        catch (Exception e) { Out.Line("projection: could not watch scatter data: " + e.Message); }
        // 0.7.63: the earliest moments FM's scatter exists (bound to its tile) and draws, so its own drawing never
        // reaches a frame in the Data Hub's analytics before Outlier's plot is there
        try
        {
            h.Patch(AccessTools.Method(typeof(FMScatterChart), nameof(FMScatterChart.BindToDataInternal)),
                postfix: new HarmonyMethod(typeof(Projection), nameof(BindPostfix)));
            h.Patch(AccessTools.Method(typeof(SI.Bindable.Charts.SIScatterChart), nameof(SI.Bindable.Charts.SIScatterChart.DrawContent)),
                prefix: new HarmonyMethod(typeof(Projection), nameof(ScatterDrawPrefix)));
            Out.Line("projection: FM's analytics graphs hidden from their first frame until Outlier's is drawn, then Outlier's fades in over 0.15 s");
        }
        catch (Exception e) { Out.Line("projection: could not watch FM's scatter binding/drawing (hidden at its data instead): " + e.Message); }
        // 0.10.13 (owner, 21 Dec 23:56: "dots disappear after a second or so"): FM makes a graph's dots after it has set the
        // graph's data, each showing itself whatever its graph does. On a page shown a second time they lay over Outlier's
        // graph until its look once a second. Each is now taken out as it is made.
        try
        {
            h.Patch(AccessTools.Method(typeof(SI.Bindable.Charts.SIChartPoint), nameof(SI.Bindable.Charts.SIChartPoint.Initialise)),
                prefix: new HarmonyMethod(typeof(Projection), nameof(PointPrefix)), postfix: new HarmonyMethod(typeof(Projection), nameof(PointPostfix)));
        }
        catch (Exception e) { Out.Line("projection: could not watch FM's dots being made (looked for every frame instead): " + e.Message); }
    }

    // Without a template for its dot FM's function does nothing and returns, by a jump at its very beginning that the hook library moves to the wrong place: FM would
    // close. So it isn't called then (tools/hook-check).
    private static bool PointPrefix(UnityEngine.AddressableAssets.AssetReferenceT<VisualTreeAsset> template) => template != null;

    // FM made one dot in 'parent': out of sight at once when the graph is Outlier's.
    private static void PointPostfix(SI.Bindable.Charts.SIChartPoint __instance, VisualElement parent)
    {
        try
        {
            if (parent == null || Charts.Count == 0 || !Charts.TryGetValue(parent.Pointer, out var p) || (p.Plot == null && !p.Early)) return;
            p.LateUntil = Time.realtimeSinceStartup + LateFor;
            var e = __instance.m_element;
            if (e == null) return;   // not made yet: Late finds it
            Out1(p, e);
            _lateHook++;
        }
        catch { }
    }

    private const float LateFor = 3f;
    private static int _lateHook, _lateLook, _lateNotes;
    private static float _lateSaid;

    // For a few seconds after FM set a graph's data: anything FM has put in it since the last look (at the end, after
    // Outlier's plot) taken out. Every frame, two reads when there is nothing new.
    private static void Late(P p, float now)
    {
        if (now > p.LateUntil) return;
        var ch = p.Chart;
        int n = ch.hierarchy.childCount;
        var last = n == 0 ? IntPtr.Zero : ch.hierarchy[n - 1].Pointer;
        if (n == p.LateCount && last == p.LateLast) return;
        p.LateCount = n; p.LateLast = last;
        _lateLook += HideFm(p);
    }

    private static void SayLate(float now)
    {
        if (_lateHook + _lateLook == 0 || now < _lateSaid || _lateNotes >= 12) return;
        _lateSaid = now + 5f;
        _lateNotes++;
        Out.Line($"projection: FM's dots made after its graph was hidden: {_lateHook} taken out as they were made, {_lateLook} at the next frame's look");
        _lateHook = _lateLook = 0;
    }

    private static void Out1(P p, VisualElement e)
    {
        e.style.display = DisplayStyle.None;
        Keep(p, e);
    }

    // What to give back if FM's graph is shown again; elements FM has thrown away since are let go first.
    private static void Keep(P p, VisualElement e)
    {
        if (p.Hidden.Count >= 400) p.Hidden.RemoveAll(q => q.hierarchy.parent == null);
        if (p.Hidden.Count < 1200) p.Hidden.Add(e);
    }

    private static void DataPostfix(FMScatterChart __instance)
    {
        try { See(__instance, __instance, null, "data", true); } catch { }
    }

    private static void BindPostfix(FMScatterChart __instance)
    {
        try { See(__instance, __instance, null, "bind", false); } catch { }
    }

    // FM is about to draw a scatter: never one Outlier draws or is about to draw.
    private static bool ScatterDrawPrefix(SI.Bindable.Charts.SIScatterChart __instance)
    {
        try
        {
            var fm = __instance.TryCast<FMScatterChart>();
            if (fm == null) return true;
            return FmMayDraw(fm, fm, null);
        }
        catch { return true; }
    }

    // 0.7.59 (owner 19:56 "Make the pizza's outlier's own too"): FM's spider charts in the same tiles, from
    // Charts' labels hook (FM created or refilled the labels = new data).
    public static void Spider(FMSpiderChart ch)
    {
        try { See(ch, null, ch, "labels", true); } catch { }
    }

    // From Charts' draw hook: false = FM must not draw this spider (the frame Outlier first hears of it there).
    public static bool SpiderMayDraw(FMSpiderChart ch)
    {
        try { return FmMayDraw(ch, null, ch); } catch { return true; }
    }

    private static bool FmMayDraw(VisualElement ch, FMScatterChart sc, FMSpiderChart sp)
    {
        if (MatchMode.Live) return true;   // in a match Outlier draws no analytics graph: FM's own always
        var key = ch.Pointer;
        if (Rejected.Contains(key, Time.realtimeSinceStartup)) return true;
        if (Charts.TryGetValue(key, out var p))
        {
            // hidden before it was on screen, now drawn: elsewhere than the analytics = FM's (given back next frame)
            if (p.Early && p.Plot == null && p.Elig < 0 && ch.panel != null) Classify(p);
            // a known chart: FM keeps drawing underneath, out of sight (the chart hidden, its own children out of the
            // layout), so FM's data and label updates keep coming as in 0.7.62
            return true;
        }
        // FM draws a chart Outlier has not heard of yet: in the analytics, this one draw is skipped (a visibility set
        // during drawing only applies from the next frame) and FM draws again, out of sight, next frame; elsewhere,
        // never asked again
        if (ch.panel == null) return true;
        if (!Eligible(ch, out _)) { Rejected.Set(key, ch, true, Time.realtimeSinceStartup); return true; }
        p = See(ch, sc, sp, "draw", false);
        if (p == null || !p.Early) return true;
        p.Caught = true;
        return false;
    }

    // A chart Outlier has heard of (bind, data, labels or draw): registered, and FM's drawing hidden at once when it is
    // in the Data Hub's analytics (or not on screen yet, which the next frame settles).
    private static P See(VisualElement ch, FMScatterChart sc, FMSpiderChart sp, string via, bool data)
    {
        if (MatchMode.Live) return null;   // nothing hidden in a match (Outlier's game-world work is off there)
        var key = ch.Pointer;
        float now = Time.realtimeSinceStartup;
        if (Rejected.Contains(key, now)) return null;
        if (Charts.TryGetValue(key, out var p))
        {
            if (data)
            {
                p.Dirty = true;
                p.Held = null;
                // data for an analytics graph Outlier is not drawing yet (FM's given back after the hold, or dropped
                // when its data went away): FM's drawing hidden again at once, Outlier's built next
                if (p.Plot == null && !p.Early && p.Elig != 0 && !(p.Sig != null && p.Sig.StartsWith("small:", StringComparison.Ordinal))) EarlyHide(p, now);
            }
            // FM has just made or refilled its labels: out of sight in the same frame
            if (p.Plot != null || p.Early) HideFm(p);
            p.LateUntil = now + LateFor;
            return p;
        }
        if (Charts.Count > 200) Prune();
        p = new P { Chart = ch, Scatter = sc, Spider = sp, Since = now, FirstSeen = now, Via = via, LateUntil = now + LateFor };
        Charts[key] = p;
        EarlyHide(p, now);
        if (p.Elig != 0) Captions.Seen(ch, sc != null ? "scatter" : "pizza");   // 0.7.68: its tile's competition line
        return p;
    }

    private static void EarlyHide(P p, float now)
    {
        var ch = p.Chart;
        if (p.Spider != null && PerfTable.Is(p.Spider)) { p.Elig = 0; return; }   // the profile's Performance Data pizza: PerfTable's
        if (ch.panel != null)
        {
            Classify(p);
            if (p.Elig == 0) return;   // on screen somewhere else: FM's own chart
        }
        HideChart(p);
        HideFm(p);   // FM's children that set a visibility of their own (pizza labels, scatter points)
        p.Early = true; p.EarlyAt = now;
    }

    // FM's match starts (MatchMode): every chart hidden early and not yet drawn by Outlier gets FM's drawing back, since
    // Outlier's game-world work (this Tick) pauses for the match.
    public static void GiveBackEarly()
    {
        var gone = new List<IntPtr>();
        foreach (var kv in Charts) if (kv.Value.Early && kv.Value.Plot == null) { try { Drop(kv.Value); } catch { } gone.Add(kv.Key); }
        foreach (var k in gone) Charts.Remove(k);
    }

    // Too many charts known: forget the ones no longer on screen (FM's drawing given back first).
    private static void Prune()
    {
        var dead = new List<IntPtr>();
        foreach (var kv in Charts) if (kv.Value.Chart.panel == null) dead.Add(kv.Key);
        foreach (var k in dead) { try { if (Touched(Charts[k])) Drop(Charts[k]); } catch { } Charts.Remove(k); }
    }

    // Something of Outlier's is on this chart (hidden, plotted, FM children taken out): only then is there anything to give back.
    private static bool Touched(P p) => p.Early || p.Plot != null || p.Hidden.Count > 0 || p.Spider != null && p.Chrome != null;

    // A chart Outlier draws whole: Charts leaves its FM labels alone.
    public static bool Owns(VisualElement ch) => ch != null && Charts.TryGetValue(ch.Pointer, out var p) && ((p.Plot != null && p.Plot.panel != null) || p.Early);

    // Under the Data Hub's tab switch, and not in Key Findings, Outlier's own views, or one of FM's cards.
    // Also the graphs of a player's own Player Analytics (ManPage), which are the same ones on another page.
    private static bool Eligible(VisualElement chart, out VisualElement tile) => Eligible(chart, out tile, out _, out _, out _);

    // Where a chart is: Outlier's to draw (Elig) and on Team Analytics (Team), both from the one walk up.
    private static void Classify(P p)
    {
        p.Elig = Eligible(p.Chart, out _, out bool team, out p.Part, out p.Man) ? (sbyte)1 : (sbyte)0;
        p.Team = team;
    }

    // The Data Hub pages whose graphs are of clubs: Team Analytics (#ScalableBindableGridLayoutElement_TeamAnalysis in FM
    // 27.2.1) and Set Piece Analysis (_SetPieceAnalysis; 0.9.8: until then its clubs were drawn as players, "Kerkrade among
    // the 18 here", with other graphs than the same tiles have on Team Analytics).
    internal static bool TeamPage(string grid) => grid.EndsWith("_TeamAnalysis", StringComparison.Ordinal) || grid.EndsWith("_SetPieceAnalysis", StringComparison.Ordinal);

    // team: inside such a page's grid

    private static bool Eligible(VisualElement chart, out VisualElement tile, out bool team, out VisualElement part, out bool man)
    {
        tile = part = null;
        team = man = false;
        for (var a = chart.hierarchy.parent; a != null; a = a.hierarchy.parent)
        {
            string n = a.name ?? "";
            if (n == "olr-expand" || n == "olr-keyfindings" || n.EndsWith("_KeyFindings", StringComparison.Ordinal)) return false;
            if (a.TryCast<BaseCardTemplateImpl>() != null) return false;
            if (tile == null && n == "layout-tile-base-container") tile = a;
            if (TeamPage(n)) team = true;
            if (n == SwitchName) return true;
            if (ManPage.Grid(a)) return man = true;
            part = a;
        }
        return false;
    }

    // A scatter on a player's own page: the place of that player's dot in FM's list, -1: not known, or another page's graph
    internal const int Nobody = -2;                             // the player whose page it is isn't in this graph
    internal static int MeOf(VisualElement ch) => ch != null && Charts.TryGetValue(ch.Pointer, out var p) && p.Man ? p.Me : -1;

    // Another player stands on this page (TileRows.Meet): every graph on it is about them now. A page before it that still stands keeps its own
    internal static void Another()
    {
        foreach (var p in Charts.Values) if (p.Man && ManPage.Here(p.Chart)) { p.Dirty = true; p.Held = null; p.Me = -1; }
    }

    // 0.19: is a graph in this part of the page still to be drawn? (TileRows shows it when none is)
    internal static bool Drawing(VisualElement part)
    {
        foreach (var p in Charts.Values)
        {
            if (p.Elig == 0 || p.GivenBack || p.Chart.panel == null || p.Sig != null && p.Sig.StartsWith("small:", StringComparison.Ordinal)) continue;
            if (p.Plot != null && (!p.Dirty || p.CheckAt > 0f && p.Faded) && InsightPlot.Stands(p.Plot)) continue;
            for (var a = p.Chart.hierarchy.parent; a != null; a = a.hierarchy.parent) if (a.Pointer == part.Pointer) return true;
        }
        return false;
    }

    // ---- what the log proves (Gate 23:07: "Say how you'll prove it in the log") ----
    // Per screen: how many graphs Outlier drew, how many had FM's drawing hidden from the first moment Outlier knew of
    // them (bind/data/labels) and how many only at FM's first draw call (FM's own lines never drawn then either, its
    // labels possibly for that one frame), how soon Outlier's followed, and every frame in which an analytics graph
    // was on screen with FM's drawing showing and no Outlier plot (should be 0).
    private static int _bDrawn, _bEarly, _bCaught, _bFmFrames, _bHeld;
    private static float _bMin = float.MaxValue, _bMax, _bLast;

    private static void Count(P p, float now)
    {
        if (p.Counted) return;
        p.Counted = true;
        float ms = (now - p.FirstSeen) * 1000f;
        _bDrawn++;
        if (p.Caught) _bCaught++; else if (p.Early) _bEarly++;
        if (ms < _bMin) _bMin = ms;
        if (ms > _bMax) _bMax = ms;
        _bLast = now;
    }

    // 0.7.68: a Data Hub tile's competition line was hidden or shown (Captions): every drawn graph's size is looked at
    // again within 0.1 s rather than at its next 1 s check (a pizza is drawn again at its new size; a scatter's plot
    // stretches with its chart and KeyFindings places its names again).
    public static void CheckSoon(float now)
    {
        foreach (var p in Charts.Values) if (!p.Dirty && p.CheckAt > now + 0.1f) p.CheckAt = now + 0.1f;
    }

    // 0.17: tiles have another size (TileRows)
    // 0.23.1 (owner 24 Dec 2026, 18:44: "Pizza charts are sometimes buggy when filling out the screen", half a pizza with four graphs): the
    // tiles have their new sizes now, the charts in them only once this frame is laid out. One look in this very frame found nothing changed,
    // and the next came a second later. So a pizza takes the size its tile's change will give it at once, as it is drawn, and is compared in
    // each of the next frames and drawn anew.
    public static void Resized()
    {
        foreach (var p in Charts.Values)
        {
            p.CheckVer = 0;
            if (p.CheckAt > 0f && !p.Dirty) p.CheckAt = 0f;
            if (p.Spider == null || p.Plot == null) continue;
            p.LookTo = Beat.Count + 4;
            try { if (p.RoomW > 0f && TileRows.Room(p.Chart, out float w, out float h)) Follow(p, TileLayout.With(p.W, p.RoomW, w), TileLayout.With(p.H, p.RoomH, h)); } catch { }
        }
    }

    // The pizza as it is drawn, in the middle of a chart of another size and as large as fits, until it is drawn for that size.
    private static void Follow(P p, float w, float h)
    {
        var (x, y, k) = TileLayout.Held(p.W, p.H, w, h);
        var s = p.Plot.style;
        s.translate = new Translate(x, y);
        s.scale = new UnityEngine.UIElements.Scale(new Vector3(k, k, 1f));
    }

    // In the frames after its tile changed: is the pizza still drawn for another size?
    private static void Compare(P p)
    {
        var l = p.Chart.layout;
        if (float.IsNaN(l.width) || l.width < 60 || l.height < 40 || p.Chart.panel == null) return;
        if (Mathf.Abs(p.W - l.width) <= 1f && Mathf.Abs(p.H - l.height) <= 1f) { Follow(p, p.W, p.H); return; }
        Follow(p, l.width, l.height);
        p.Dirty = p.Sized = true;
        p.CheckVer = 0;
    }

    private static void Summary(float now, bool pending)
    {
        if ((_bDrawn == 0 && _bFmFrames == 0) || pending || now - _bLast < 0.6f) return;
        if (_sumNotes++ < 10)
            Out.Line($"projection: {_bDrawn} graphs drawn: FM's hidden at first sight {_bEarly}, at FM's first draw {_bCaught}, not early {_bDrawn - _bEarly - _bCaught}; " +
                     $"Outlier's {_bMin:0}-{_bMax:0} ms after first sight, faded {FadeIn:0.00} s; frames showing FM's before Outlier's: {_bFmFrames}{(_bHeld > 0 ? $"; {_bHeld} given back after {HoldMax:0} s" : "")}");
        _bDrawn = _bEarly = _bCaught = _bFmFrames = _bHeld = 0;
        _bMin = float.MaxValue; _bMax = 0;
    }

    public static void Tick(float now)
    {
        Rejected.Sweep(now);   // 0.7.78: turned-down charts let go by time, whatever screen is up
        if (Charts.Count == 0) return;
        int work = 0, most = TileRows.Hidden ? 4 : 1;   // 0.19: a page that isn't seen before all its graphs are there is drawn quicker
        bool pending = false;
        List<IntPtr> dead = null;
        foreach (var kv in Charts)
        {
            var p = kv.Value;
            // 0.7.81 (0.7.80 run: 64-71 ms a minute on a still Data Hub page, most of it each chart's panel read every
            // frame): a drawn chart with nothing to do is looked at from its 1 s check only (a chart that has left the
            // screen is then seen within a second; its 30 s clock was the only thing that read counted for). Early stays
            // set on a chart drawn after FM's was hidden at first sight, and counts only while there is no plot.
            if (p.Scatter != null && (p.Plot != null || p.Early) && now <= p.LateUntil) { try { Late(p, now); } catch { } }
            if (p.Plot != null && p.Spider != null && Beat.Count <= p.LookTo) { try { Compare(p); } catch { } }
            if (p.Plot != null && !p.Dirty && p.Off < 0f && now < p.CheckAt) continue;
            if (p.Plot != null && !p.Dirty && HubKeep.Away(p.Part)) { p.CheckAt = now + 1f; continue; }   // 0.19: drawn, and waiting beside the screen
            try
            {
                var ch = p.Chart;
                if (ch.panel == null)
                {
                    // detached: forget it after a while (FM may re-attach a recycled tile). 0.7.78 (code sweep 18 Dec):
                    // one Outlier hides or draws too, 30 s after it left the screen (FM's drawing given back first);
                    // they were kept up to the 200 cap, each looked at every frame and holding its whole old page.
                    if (p.Off < 0f) p.Off = now;
                    if (p.Early) p.EarlyAt = now;   // the 3 s hold counts only on screen
                    if (now - p.Since > 30f && now - p.Off > 30f)
                    {
                        if (Touched(p)) { try { Drop(p); } catch { } }
                        (dead ??= new()).Add(kv.Key);
                    }
                    continue;
                }
                p.Off = -1f;
                if (p.Elig < 0) Classify(p);   // first frame on screen: where is it? (0.7.84: and is it on Team Analytics?)
                // hidden before it was on screen: once it is, only the analytics stay hidden (any frame, no budget)
                if (p.Early && p.Plot == null)
                {
                    if (p.Elig == 0) { Drop(p); Reject(kv.Key, p.Chart, ref dead); continue; }
                    // 0.7.78 (code sweep 18 Dec): the 3 s hold counts only once the chart is laid out (one on a page or
                    // section not shown yet was given back to FM before Outlier could draw it, so FM's showed first when it
                    // came on). Until then it is kept hidden, looked at four times a second, and is not waited for.
                    if (p.ParkAt > 0f && now < p.ParkAt) { p.EarlyAt = now; continue; }
                    var le = ch.layout;
                    if (float.IsNaN(le.width) || le.width < 1f || le.height < 1f)
                    {
                        p.EarlyAt = now;
                        p.ParkAt = now + 0.25f;
                        HideChart(p);
                        continue;
                    }
                    p.ParkAt = 0f;
                    // FM may set the chart's visibility itself (its data arriving): kept hidden until Outlier's is drawn
                    HideChart(p);
                    if (p.Caught && !p.Repainted)
                    {
                        // FM's skipped draw done again now, out of sight (its points and labels made, its data read
                        // from them); Outlier's plot from the next frame
                        p.Repainted = true;
                        HideFm(p);
                        ch.MarkDirtyRepaint();
                        pending = true;
                        continue;
                    }
                    if (now - p.EarlyAt > HoldMax)
                    {
                        // never drawn by Outlier (no data or no room): FM's chart back rather than an empty tile
                        Drop(p);
                        p.GivenBack = true;
                        _bHeld++;
                        if (_holdNotes++ < 4) Out.Line($"projection: FM's graph given back after {HoldMax} s without Outlier's ({(p.Sig != null && p.Sig.StartsWith("small:") ? "too small for Outlier's names" : "no data from FM yet")})");
                        continue;
                    }
                    pending = true;
                }
                // the check, from what is on screen (not from how it was hidden): an analytics graph laid out and visible
                // before Outlier's first plot = FM's drawing showing (the flash); FM's kept on purpose (too small, given
                // back) aside
                if (p.Elig == 1 && p.Plot == null && !p.Counted && !p.GivenBack && !(p.Sig != null && p.Sig.StartsWith("small:", StringComparison.Ordinal)))
                {
                    var l0 = ch.layout;
                    if (!float.IsNaN(l0.width) && l0.width > 0 && ch.resolvedStyle.visibility == Visibility.Visible && ch.resolvedStyle.display != DisplayStyle.None) _bFmFrames++;
                }
                // FM may rebuild the chart's children: the plot must still be inside it
                if (!p.Dirty && now >= p.CheckAt)
                {
                    p.CheckAt = now + 1f;
                    if (p.Plot == null && p.Sig == $"small:{ch.layout.width:0}x{ch.layout.height:0}") { }   // too small, unchanged: FM's stays
                    else if (p.Plot == null)
                    {
                        if (p.Early) { p.Dirty = true; p.CheckAt = now + 0.1f; }   // no data yet: asked again soon
                        // 0.7.78 (code sweep 18 Dec): too small before, a new size now (its tile grew): tried again
                        else if (p.Sig != null && p.Sig.StartsWith("small:", StringComparison.Ordinal) && p.Elig == 1) p.Dirty = true;
                    }
                    // 0.7.81 (0.7.80 run: 5.5-6 MB of garbage a minute on a still page, each check reading every FM child of
                    // every chart): nothing at all on screen has changed since the last check found this one in place (the
                    // panel's version counts every hierarchy, style and layout change), so this one would find the same
                    else if (p.CheckVer != 0 && p.CheckVer == Ui.Ver(ch)) { }
                    else if (p.Plot.hierarchy.parent == null || p.Plot.hierarchy.parent.Pointer != ch.Pointer) { p.Dirty = true; p.CheckVer = 0; }
                    else if (p.Spider != null && (Mathf.Abs(p.Plot.style.width.value.value - ch.layout.width) > 1f || Mathf.Abs(p.Plot.style.height.value.value - ch.layout.height) > 1f)) { p.Dirty = true; p.CheckVer = 0; }   // resized
                    else
                    {
                        HideChart(p);
                        HideFm(p);
                        if (p.Words != null) p.Chrome?.Keep(p.Words);
                        p.CheckVer = Ui.Ver(ch);   // after its own changes, if it made any
                    }
                }
                if ((p.Held != null || p.AllFrom > 0f && p.Dirty) && now < p.TryAt) { p.EarlyAt = now; pending = true; continue; }     // the player's dot is still looked for
                if (!p.Dirty || work >= most) continue;   // 0.7.62: one chart a frame (was 2)
                var lr = ch.layout;
                if (float.IsNaN(lr.width) || lr.width < 60 || lr.height < 40) continue;   // not laid out yet
                if (!Eligible(ch, out var tile, out bool team, out _, out p.Man) || (p.Spider != null && PerfTable.Is(p.Spider)))
                {
                    if (Touched(p)) Drop(p);   // moved somewhere Outlier does not draw: FM's chart back
                    Reject(kv.Key, p.Chart, ref dead);
                    continue;
                }
                // a player's page that isn't the one last met: drawn, it stays as it is; not yet, its player is waited for (else ours are marked)
                bool stray = p.Man && !ManPage.Here(ch);
                if (!stray) p.StrayAt = 0f;
                else if (p.Plot != null) { p.Dirty = false; p.Held = null; continue; }
                else if (p.StrayAt == 0f || now - p.StrayAt < 1f)
                {
                    if (p.StrayAt == 0f) p.StrayAt = now;
                    p.EarlyAt = now; pending = true;
                    continue;
                }
                // 0.7.69: a graph whose line Captions has not looked for yet (first seen before it was in its tile: the
                // team pizzas in 0.7.68) is handed over now that it is in its tile
                if (!Captions.Known(ch)) Captions.Seen(ch, p.Spider != null ? "pizza" : "scatter");
                // 0.7.68: the competition line above it was just hidden or shown (Captions): drawn once its new size is in
                if (Captions.Settling(ch)) { pending = true; continue; }
                // the league's clubs are still being read: a team pizza is drawn once, on the scale it keeps
                if (p.Spider != null && team && p.Plot == null && ClubScale.Hold(null, now))
                {
                    if (p.Chrome == null) { p.Chrome = InsightPlot.Chrome.OfPizza(ch, tile); p.Chrome?.Hush(); }
                    p.EarlyAt = now; pending = true;
                    continue;
                }
                if (p.Spider != null && p.Man && !stray && ManPage.Asking(now))
                {
                    if (p.Chrome == null) { p.Chrome = InsightPlot.Chrome.OfPizza(ch, tile); p.Chrome?.Hush(); }
                    p.EarlyAt = now; pending = true;
                    continue;
                }
                work++;
                p.Team = team;
                if (p.Spider != null) BuildPizza(p, tile); else Build(p, tile);
                if (p.Plot != null && !p.Faded)
                {
                    // the first plot: faded in (FM's chart was never shown); later rebuilds swap in place
                    p.Faded = true;
                    Fade.Reveal(p.Plot, FadeIn);
                    Count(p, now);
                }
            }
            catch (Exception e)
            {
                (dead ??= new()).Add(kv.Key);
                if (_errNotes++ < 12) Out.Line("projection: " + e.Message);
                try { if (Touched(p)) Drop(p); } catch { }   // never leave FM's labels hidden under a half-built plot
            }
        }
        if (dead != null) foreach (var k in dead) Charts.Remove(k);
        Summary(now, pending);
        SayLate(now);
    }

    private static float Mean(float[] v)
    {
        double sum = 0; int k = 0;
        foreach (var x in v) if (!float.IsNaN(x) && !float.IsInfinity(x)) { sum += x; k++; }
        return k == 0 ? float.NaN : (float)(sum / k);
    }

    private static void Reject(IntPtr key, VisualElement ch, ref List<IntPtr> dead)
    {
        (dead ??= new()).Add(key);
        Rejected.Set(key, ch, true, Time.realtimeSinceStartup);
    }

    private static void BuildPizza(P p, VisualElement tile)
    {
        p.Dirty = p.Sized = false;
        p.CheckAt = Time.realtimeSinceStartup + 1f;
        p.CheckVer = 0;
        var ch = p.Spider;
        var stats = KeyFindings.Stats(ch);
        Insight.Plan words = null;
        if (p.Team)
        {
            KeyFindings.ForClubs(stats, Captions.LineOf(ch));
            // Outlier's own scale; FM's verdict and sentence are about FM's average, so the tile says ours
            if (stats != null && ClubScale.Put(stats)) { var (chip, said) = KeyFindings.InWords(stats); words = new() { Chip = chip, Take = said, Score = KeyFindings.Shade(stats) }; }
            p.Chrome ??= InsightPlot.Chrome.OfPizza(ch, tile);
        }
        else if (p.Man && ManPage.Here(ch) && ManPage.Rank(stats) is { } on)
        {
            stats = on.Stats;
            words = new() { Chip = on.Chip, Take = on.Said, Score = KeyFindings.Shade(stats.Where(s => !s.Unranked).ToList()) };
            p.Chrome ??= InsightPlot.Chrome.OfPizza(ch, tile);
        }
        p.Words = words;
        var lr = ch.layout;
        float w = lr.width, h = lr.height;
        // 0.7.62: unchanged data and size = nothing to redo (FM refills its labels often; each refill used to refit
        // and redraw the pizza, B59 "projection" frames of 13-34 ms). 0.7.84: the figures it is scored against count too.
        string sig = stats != null && stats.Count >= 3 ? $"{w:0}x{h:0}|" + string.Join(",", stats.ConvertAll(s => $"{s.Subj:0.###}/{s.Comp:0.###}/{s.Min:0.###}/{s.Max:0.###}/{s.Pct}/{s.Club:0.###}/{s.Name}")) : null;
        if (sig != null && sig == p.Sig && p.Plot != null && p.Plot.hierarchy.parent != null && p.Plot.hierarchy.parent.Pointer == ch.Pointer)
        {
            if (TileRows.Room(ch, out p.RoomW, out p.RoomH)) Follow(p, p.W, p.H);
            HideFm(p);
            if (words != null) p.Chrome?.Keep(words);
            return;
        }
        var c = new Vector2(w / 2f, h / 2f);
        var inner = new Rect(EdgeGap, EdgeGapY, w - 2f * EdgeGap, h - 2f * EdgeGapY);
        float R = 0f;
        bool ok = false;
        bool[] wrap = null;
        int wrapped = 0;
        if (stats != null && stats.Count >= 3)
        {
            var names = stats.ConvertAll(KeyFindings.ShortNice).ToArray();
            R = PizzaLabels.FitNames(c, inner, MinR, Math.Min(w, h) / 2f - EdgeGapY, KeyFindings.LabelPad, names, PizzaFont, out wrap, out ok, out wrapped);
        }
        if (stats == null || stats.Count < 3 || !ok)
        {
            // 0.7.63: no data (yet, or gone while FM changes it): FM's drawing stays hidden until FM gives some (the
            // hold limit gives FM's back if none comes)
            if (stats == null || stats.Count < 3) { Hold(p); return; }
            // too small for an Outlier pizza with its names: FM's chart (with Outlier's wedges) stays
            Drop(p);
            if (stats != null && stats.Count >= 3)
            {
                p.Sig = $"small:{w:0}x{h:0}";
                if (_smallNotes++ < 4) Out.Line($"projection: pizza {w:0}x{h:0} too small for Outlier's names around it; FM's chart kept");
            }
            return;
        }
        p.Sig = sig;
        p.Plot?.RemoveFromHierarchy();
        for (int i = ch.hierarchy.childCount - 1; i >= 0; i--)
            if (ch.hierarchy[i].name == Name) ch.hierarchy[i].RemoveFromHierarchy();
        var canvas = new VisualElement { name = Name };
        canvas.style.position = Position.Absolute;
        canvas.style.left = 0; canvas.style.top = 0; canvas.style.width = w; canvas.style.height = h;
        canvas.style.visibility = Visibility.Visible;
        canvas.pickingMode = PickingMode.Ignore;
        ch.hierarchy.Add(canvas);
        p.W = w; p.H = h;
        TileRows.Room(ch, out p.RoomW, out p.RoomH);
        p.Keep = new List<object>();   // the old canvas (and its draw delegate) goes with the old list
        // 0.7.84 (review): the tip's first row and note: a team tile's figures are ours (named after the team), any
        // other's (Player Analytics, a profile) are a player's, with FM's figures only (it showed our team's name)
        KeyFindings.PizzaWithLabels(canvas, stats, c, R, 0f, 0f, PizzaFont, 0f, p.Keep, inner, tile ?? ch.hierarchy.parent?.hierarchy.parent, wrap, who: p.Team ? null : "Value");
        if (words != null) p.Chrome?.Keep(words, true); else p.Chrome?.Restore();
        HideChart(p);
        p.Plot = canvas;
        int hidden = HideFm(p);
        _built++;
        if (_pizzaNotes++ < 2) Out.Line($"projection: pizza drawn by Outlier: {stats.Count} slices, {w:0}x{h:0}, R {R:0.#} (largest that keeps every name inside), names only at {PizzaFont:0} px, {wrapped} on two lines, {hidden} FM elements taken out ({_built} so far)");
        if (_valueNotes++ < 2) LogValues(ch, stats);
    }

    // FM's chart out of sight (its own drawing; children without a visibility of their own follow), FM's own value kept.
    private static void HideChart(P p)
    {
        var ch = p.Chart;
        var v = ch.style.visibility;
        if (!p.VisSaved) { p.VisKw = v.keyword; p.VisVal = v.value; p.VisSaved = true; }
        if (v.keyword != StyleKeyword.Undefined || v.value != Visibility.Hidden) ch.style.visibility = Visibility.Hidden;
    }

    // FM's own labels (and the rest of FM's chart children) set their own visibility, so the chart's visibility
    // did not hide them (owner 20:59 "cluttered"): each one is taken out of the layout while Outlier draws the chart.
    private static int HideFm(P p)
    {
        int n = 0;
        try
        {
            var ch = p.Chart;
            for (int i = 0; i < ch.hierarchy.childCount; i++)
            {
                var e = ch.hierarchy[i];
                // never one of Outlier's own (our plot, PerfTable's table on the profile pizza: it keeps its own display)
                if (e == null || (e.name != null && e.name.StartsWith("olr-", StringComparison.Ordinal))) continue;
                var d = e.style.display;
                if (d.keyword == StyleKeyword.Undefined && d.value == DisplayStyle.None) continue;
                e.style.display = DisplayStyle.None;
                Keep(p, e);
                n++;
            }
        }
        catch (Exception e) { if (_errNotes++ < 12) Out.Line("projection: could not hide FM's labels: " + e.Message); }
        return n;
    }

    // No data to draw (yet, or gone while FM changes it): Outlier's plot (if any) goes, FM's drawing stays hidden, and
    // the hold (HoldMax) starts again; FM's comes back only if no data comes within it.
    private static void Hold(P p)
    {
        if (p.Early && p.Plot == null) return;   // already held
        if (p.Plot != null) { InsightPlot.Release(p.Plot); p.Chrome?.Restore(); try { p.Plot.RemoveFromHierarchy(); } catch { } p.Plot = null; }
        try { HideChart(p); } catch { }
        HideFm(p);
        p.Early = true; p.EarlyAt = Time.realtimeSinceStartup;
    }

    // Outlier stops drawing a chart: FM's labels and drawing come back.
    private static void Drop(P p)
    {
        p.Early = false;
        NoWait(p); p.AllFrom = 0f; p.All = null;
        if (p.Plot != null) { InsightPlot.Release(p.Plot); p.Chrome?.Restore(); try { p.Plot.RemoveFromHierarchy(); } catch { } p.Plot = null; }
        else p.Chrome?.Restore();      // its words were out of sight while it waited for the league's clubs or players
        foreach (var e in p.Hidden) { try { e.style.display = StyleKeyword.Null; } catch { } }
        p.Hidden.Clear();
        try
        {
            p.Chart.style.visibility = p.VisSaved && p.VisKw == StyleKeyword.Undefined ? new StyleEnum<Visibility>(p.VisVal)
                : new StyleEnum<Visibility>(p.VisSaved ? p.VisKw : StyleKeyword.Null);
        }
        catch { }
        p.VisSaved = false;
        // FM's own draw was skipped while Outlier held the chart: drawn again now
        try { p.Chart.MarkDirtyRepaint(); } catch { }
    }

    // Once per chart (first 3): the value each slice's tip shows (FM's record, SubjectStatValue) next to the number
    // FM's own label printed. FM prints a value outside its comparison range at the range's end (B58: "Gl/Gm 2.5"
    // for 21 goals in 6 games, record 3.5), so the two differ exactly where a slice is full or empty.
    private static void LogValues(FMSpiderChart ch, List<KeyFindings.Stat> stats)
    {
        try
        {
            var dps = ch.m_dataSeriesList?[0]?.DataPoints;
            var sb = new System.Text.StringBuilder("projection: tip values (record) vs FM's label:");
            for (int i = 0; i < stats.Count; i++)
            {
                var s = stats[i];
                float fm = dps != null && i < dps.Count ? dps[i].StatValue : float.NaN;
                sb.Append($" {KeyFindings.ShortNice(s)} {KeyFindings.Num(s.Subj)}");
                if (!float.IsNaN(fm) && Mathf.Abs(fm - s.Subj) > 0.005f) sb.Append($" [FM {KeyFindings.Num(fm)}; {(s.League ? "clubs" : "FM's range")} {KeyFindings.Num(s.Min)}-{KeyFindings.Num(s.Max)}]");
                if (KeyFindings.PlaceOf(s) is { Rank: > 0 } at) sb.Append($" ({at.Rank} of {at.N})");
                sb.Append(';');
            }
            Out.Line(sb.ToString());
        }
        catch { }
    }

    // The tile's axis titles name the tip's two rows: the skin's axis classes if present, else the nearest text
    // above the chart (y) and below it (x).
    // 0.7.84: returns whether each name is the tile's own axis title (the skin's class), not the nearest text.
    private static (bool X, bool Y) AxisNames(VisualElement ch, VisualElement tile, KeyFindings.Scatter sc)
    {
        var root = tile ?? ch.hierarchy.parent?.hierarchy.parent;
        if (root == null) return (false, false);
        bool xc = false, yc = false;
        var cb = ch.worldBound;
        float bestAbove = float.MaxValue, bestBelow = float.MaxValue;
        string above = null, below = null;
        var st = new Stack<(VisualElement, int)>();
        st.Push((root, 0));
        int seen = 0;
        while (st.Count > 0 && seen++ < 600)
        {
            var (e, d) = st.Pop();
            if (e.Pointer == ch.Pointer || d > 14) continue;
            var te = e.TryCast<TextElement>();
            // 0.9.0: the skin's axis titles count while Outlier's graph has them out of the layout (InsightPlot.Chrome)
            if (te != null && !string.IsNullOrWhiteSpace(te.text) && (e.resolvedStyle.display != DisplayStyle.None || e.ClassListContains("olr-scatter-axis")))
            {
                string t = Dump.Plain(te.text).Trim();
                if (e.ClassListContains("olr-scatter-axis--x")) { sc.XLabel = t; xc = true; }
                else if (e.ClassListContains("olr-scatter-axis--y")) { sc.YLabel = t; yc = true; }
                else
                {
                    var wb = e.worldBound;
                    bool overlapX = Mathf.Min(wb.xMax, cb.xMax) - Mathf.Max(wb.xMin, cb.xMin) > 4;
                    if (overlapX && wb.yMax <= cb.yMin + 3 && cb.yMin - wb.yMax < bestAbove) { bestAbove = cb.yMin - wb.yMax; above = t; }
                    if (overlapX && wb.yMin >= cb.yMax - 3 && wb.yMin - cb.yMax < bestBelow) { bestBelow = wb.yMin - cb.yMax; below = t; }
                }
            }
            for (int i = 0; i < e.hierarchy.childCount; i++) st.Push((e.hierarchy[i], d + 1));
        }
        if (string.IsNullOrEmpty(sc.YLabel) && above != null && bestAbove < 40) sc.YLabel = above;
        if (string.IsNullOrEmpty(sc.XLabel) && below != null && bestBelow < 40) sc.XLabel = below;
        return (xc, yc);
    }

    // 0.7.84: a Team Analytics scatter's two axes (one dot a club) into LeagueFigures, by its tile's line (competition and
    // period) and each axis's own title; a name only guessed from nearby text is not used.
    private static void Feed(VisualElement ch, KeyFindings.Scatter sc, bool xNamed, bool yNamed)
    {
        string scope = Captions.LineOf(ch);
        if (string.IsNullOrEmpty(scope) || sc.Points.Count < 4) return;
        int own = 0;
        Vector2 ours = default;
        foreach (var pt in sc.Points) if (pt.Own) { own++; ours = pt.V; }
        if (own != 1) return;   // ours not marked once: not our team's page
        var xs = new float[sc.Points.Count];
        var ys = new float[sc.Points.Count];
        for (int i = 0; i < xs.Length; i++) { xs[i] = sc.Points[i].V.x; ys[i] = sc.Points[i].V.y; }
        bool fx = xNamed && LeagueFigures.Feed(scope, sc.XLabel, xs, ours.x);
        bool fy = yNamed && LeagueFigures.Feed(scope, sc.YLabel, ys, ours.y);
        // second review: FM's own axis means (the dashed lines, the scatter view's AVG) beside the clubs' mean, to see they agree
        if ((fx || fy) && _feedNotes++ < 6) Out.Line($"leaguefigures: from the scatter '{sc.YLabel}' against '{sc.XLabel}' ('{scope}', {xs.Length} clubs): {(fy ? "y" : "")}{(fx ? (fy ? " and x" : "x") : "")} kept ({LeagueFigures.Count} measures kept); "
            + $"FM's means x {sc.XM:0.###} y {sc.YM:0.###}, the clubs' x {Mean(xs):0.###} y {Mean(ys):0.###}");
    }

    internal static string TitleOf(VisualElement tile)
    {
        var t = tile?.Q("title-text", (string)null)?.TryCast<TextElement>();
        return t == null ? "" : Dump.Plain(t.text ?? "").Replace("\u2605", "").Trim();
    }

    // Every league player's dots in a graph of the Data Hub's Player Analytics, as its tile has them (an opened graph shows the same). Null: FM's own stand in it
    internal static KeyFindings.Scatter EveryoneIn(VisualElement ch) => ch != null && Charts.TryGetValue(ch.Pointer, out var p) && p.Plot != null && !p.Team && !p.Man ? p.All : null;

    // The league takes up to half a minute to read after a save is loaded: the tile says what it waits for
    private static void Waiting(P p)
    {
        if (p.Waits != null && p.Waits.hierarchy.parent != null) return;
        var box = p.Waits = new VisualElement { name = Name + "-waits", pickingMode = PickingMode.Ignore };
        box.style.position = Position.Absolute; box.style.left = 0; box.style.top = 0; box.style.right = 0; box.style.bottom = 0;
        box.style.justifyContent = Justify.Center; box.style.visibility = Visibility.Visible;
        var l = KeyFindings.Lbl(box, "Reading the league's players", 14f, KeyFindings.Muted);
        l.style.unityTextAlign = TextAnchor.MiddleCenter; l.pickingMode = PickingMode.Ignore;
        p.Chart.hierarchy.Add(box);
    }
    private static void NoWait(P p) { if (p.Waits == null) return; try { p.Waits.RemoveFromHierarchy(); } catch { } p.Waits = null; }

    private static void Build(P p, VisualElement tile)
    {
        p.Dirty = false;
        p.CheckAt = Time.realtimeSinceStartup + 1f;
        p.CheckVer = 0;
        var ch = p.Scatter;
        var sc = p.Held ?? new KeyFindings.Scatter();
        int own = 0;
        if (p.Held == null && !KeyFindings.ReadInto(ch, sc, out own))
        {
            // no data (yet, or gone while FM changes it): FM's drawing stays hidden until FM gives some (the hold limit
            // gives FM's back if none comes)
            Hold(p);
            return;
        }
        if (p.Man && ManPage.Here(ch))
        {
            float now = Time.realtimeSinceStartup;
            if (p.Turn != ManPage.Turn) { p.Turn = ManPage.Turn; p.AskFrom = now; }
            if (!ManPage.Mark(sc, p.AskFrom, now)) { p.Held = sc; p.Dirty = true; p.TryAt = now + 0.03f; p.EarlyAt = now; return; }
            p.Held = null;
            var me = sc.One ? sc.Points.Find(q => q.Own) : null;
            p.Me = me?.At ?? (ManPage.Known ? Nobody : -1);
            own = sc.Points.Count(q => q.Own);
        }
        var (xNamed, yNamed) = AxisNames(ch, tile, sc);   // after the data check: the tile walk only when there is a plot to name
        if (p.Team) Feed(ch, sc, xNamed, yNamed);
        else if (!p.Man && xNamed && yNamed)
        {
            // one drawn with FM's own dots keeps them while it is on show: nothing changes over under the eye
            string axes = sc.YLabel + "|" + sc.XLabel;
            if (p.Plot == null || p.FmFor != axes)
            {
                float now = Time.realtimeSinceStartup;
                if (p.AllFrom == 0f) { p.AllFrom = now; p.ReadyFrom = 0f; }
                if (!Everyone.Ready) p.ReadyFrom = 0f; else if (p.ReadyFrom == 0f) p.ReadyFrom = now;
                var dots = Everyone.Take(sc, Captions.LineOf(ch), p.AllFrom, p.ReadyFrom, now);
                if (dots == Everyone.Dots.Wait)
                {
                    if (p.Plot == null)
                    {
                        Hold(p);
                        if (p.Chrome == null) (p.Chrome = InsightPlot.Chrome.Of(ch, tile))?.Hush();
                        if (now - p.AllFrom > 0.5f) Waiting(p);
                    }
                    // while the league is read the graph is not held: FM may mark ours, or change its figures, in that time
                    p.Held = Everyone.Ready ? sc : null; p.Dirty = true; p.TryAt = now + (p.Held != null ? 0.05f : 0.25f); p.EarlyAt = now;
                    return;
                }
                p.Held = null; p.AllFrom = 0f;
                p.All = dots == Everyone.Dots.All ? sc : null; p.FmFor = p.All != null ? null : axes;
                own = sc.Points.Count(q => q.Own);
            }
        }
        // 0.7.62: FM sets the same data again on a relayout; unchanged data and size = nothing to redo
        double ph = 0;
        foreach (var pt in sc.Points) ph = ph * 1.000003 + pt.V.x * 31.0 + pt.V.y + (pt.Own ? 7 : 0);
        // 0.9.0: not the size: the plot stretches with its chart and lays itself out again (ScatterPlot, InsightPlot), and
        // Insight's graph makes its chart taller, which would come back here as a new size
        string sig = $"{sc.YLabel}|{sc.XLabel}|{sc.Points.Count}|{ph:R}|{own}{(p.Man ? $"|{p.Turn}|{p.Me}" : "")}";
        if (sig == p.Sig && p.Plot != null && p.Plot.hierarchy.parent != null && p.Plot.hierarchy.parent.Pointer == ch.Pointer)
        {
            HideChart(p);
            return;
        }
        p.Sig = sig;
        InsightPlot.Release(p.Plot);
        p.Plot?.RemoveFromHierarchy();
        NoWait(p);
        for (int i = ch.hierarchy.childCount - 1; i >= 0; i--)
            if (ch.hierarchy[i].name == Name) ch.hierarchy[i].RemoveFromHierarchy();

        var plot = new VisualElement { name = Name };
        plot.style.position = Position.Absolute;
        plot.style.left = 0; plot.style.top = 0; plot.style.right = 0; plot.style.bottom = 0;
        plot.style.visibility = Visibility.Visible;   // FM's chart is hidden; this child shows regardless
        // 0.9.5: no ground of its own, the graph stands on the page (less "tile-y")
        plot.pickingMode = PickingMode.Ignore;   // clicks still reach FM's tile (it opens the tile view)
        ch.hierarchy.Add(plot);
        // 0.9.0: the graph that answers the tile's question (Insight), where the tile names both measures; else the plain plot
        var scope = tile ?? ch.hierarchy.parent?.hierarchy.parent;
        bool insight = xNamed && yNamed && InsightPlot.Mount(plot, InsightPlot.FromScatter(sc, TitleOf(tile), Captions.LineOf(ch), p.Team), scope, p.Chrome ??= InsightPlot.Chrome.Of(ch, tile));
        if (!insight) { p.Chrome?.Restore(); KeyFindings.ScatterPlot(plot, sc, scope); }
        HideChart(p);
        p.Plot = plot;
        _built++;
        if (_scatterNotes++ < 2) Out.Line($"projection: scatter drawn by Outlier: '{sc.YLabel}' against '{sc.XLabel}', {sc.Points.Count} dots, {own} ours, {ch.layout.width:0}x{ch.layout.height:0} ({_built} so far)");
    }
}
