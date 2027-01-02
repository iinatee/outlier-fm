using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using FM.UI;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;

namespace Outlier;

// The match page (owner 23 Dec 2026 22:34, 24 Dec 01:57 and 02:15; Fm Skin/screens/matchday-overhaul/v3): MatchStage.cs says what goes where, NowBook keeps
// what FM has said, here is what FM is asked, what is read off FM's own elements, and what is pressed. MatchNowBar.cs: a player's card from the squad bar,
// what he can be told, and the replays. MatchStageRead.cs: what was so before the match.
//
//  * The page lies in FM's OverviewPrototype, beside what FM hides and shows and not in it (owner: "The menu keeps flashing when playing the
//    match"). It stands while FM's own part of the screen is there; gone for less than Hold, and nothing of it is seen. Its parts are never
//    emptied: each is changed where another figure has come, at most once a second (ClubView.Renew, Bx.Live).
//  * Under it FM's template holds what only FM can draw or work out (matchdata.py, #OlrNow): the live pitch, seen through a hole in our page; and
//    out of sight the two passing maps, the momentum and the dugout. What those say is read off them; the dugout's buttons are pressed there.
//  * FM works a figure out as it is asked for, and not again by itself (0.20: every figure stood as it was at kick-off). So what never changes in
//    a match is asked once, and all the rest in rounds (Pulse), as often as the match moves on: FM's own clock is one of the few things it keeps
//    up to date by itself. FM's passing maps and its momentum, which would stand still the same way, are taken off their figures and put on them again.
//  * A list with others in it is asked about anew beside the old one, which goes once the new one is in (Feed).
//  * Heat maps: one player at a time (TeamHeat.cs), when the match is paused or ten minutes have gone by; drawn off the game's thread.
//  * A fault, too little room, the setting off: the page of 0.19 in the same place (#OlrNowOr).
// [Views] MatchPage. Log: "matchnow:".
internal static partial class MatchNow
{
    private const string Part = "matchnow";
    private const float Hold = 0.12f, Patient = 20f, Slow = 0.6f, Settle = 1.2f, Again = 2f, Stale = 9f, HeatEvery = 10, HeatPaused = 3;

    // One of FM's lists and what is asked of each thing in it: once, and in rounds
    internal sealed class Feed<T>
    {
        private readonly Func<ClubAsk, Pulse, TypedValue, T> _ask; private readonly Func<ClubAsk.Place> _at; private readonly string _name; private readonly float _every;
        private ClubAsk _new; private List<T> _coming; private List<TypedValue> _next, _is;
        private float _sentAt = -100; private int _heard, _beat;
        public ClubAsk A; public Pulse P; public List<T> Rows = new(); public int Version, Times;
        public Feed(string name, float every, Func<ClubAsk.Place> at, Func<ClubAsk, Pulse, TypedValue, T> ask) { _name = name; _every = every; _at = at; _ask = ask; }

        public void Come(List<TypedValue> l)
        {
            if (l.Count == 0 && _is != null) return;                          // empty for a moment: FM fills it again
            if (!Same(l, _next ?? _is)) _next = l;
        }
        public void Tick(float now, long until, Match m, bool seen)
        {
            if (_new == null && _next != null && now - _sentAt > Again)
            {
                // the rounds of before are over first: an ask of theirs still open would give the new one its old figure
                _is = _next; _next = null; _sentAt = now; Times++; P?.End();
                var at = _at(); _new = new ClubAsk(Part) { At = at, Stays = true }; P = new Pulse(Part, _name, _every, at); _coming = new List<T>(); _beat = 0;
                foreach (var v in _is) _coming.Add(_ask(_new, P, v));
            }
            if (_new != null)
            {
                _new.Pump(until); P.Tick(now, until, m, true);
                if (!(_new.AllIn && P.Rounds > 0) && now - _sentAt < Settle || !_new.Empty) return;
                A?.End(); A = _new; Rows = _coming; _new = null; _coming = null; Version++; _heard = A.Version; _beat = P.Version;
                return;
            }
            if (A == null) return;
            P.Tick(now, until, m, seen);
            if (A.Version != _heard || P.Version != _beat) { _heard = A.Version; _beat = P.Version; Version++; }
        }
        public void Hurry() => P?.Hurry();
        public void End() { A?.End(); _new?.End(); P?.End(); A = _new = null; P = null; _next = _is = null; }
    }

    internal static bool Same(List<TypedValue> a, List<TypedValue> b)
    {
        if (b == null || a.Count != b.Count) return false;
        for (int i = 0; i < a.Count; i++) { try { if (!a[i].Equals(b[i])) return false; } catch { return false; } }
        return true;
    }

    internal sealed class HeatRead
    {
        public List<TypedValue> Men; public readonly Dictionary<int, int> No = new();      // by its place in FM's list: the shirt number
        public TeamHeatPlan Plan; public ClubAsk One, Who; public double Most, Took; public float Began; public int Next = -1, Came, Way, Rounds; public float SentAt; public int DoneAt = -100, Mode; public bool Got;      // Mode: FM's possessionmode
        public Dictionary<int, float[]> Grids = new();
    }

    internal sealed class SideOf
    {
        public TypedValue Team; public ClubAsk.Place At; public Feed<NowSaid> Pitch, Squad; public readonly HeatRead Heat = new(); public readonly HeatRead[] Phases = { null, new() { Mode = 1 }, new() { Mode = 2 } };      // Phases: with the ball and without it, read while a large heat map shows them
        public List<NowEvent> Told = new(), Telling; public float ToldAt; public ClubAsk Incidents; public int TeltAt;
        public ulong NetSum; public float NetAt = -100, OwnAt; public ClubAsk Owners; public bool OwnWait; public (IntPtr At, int No, float Asked)[] Own;      // Own: whose place each on the passing map is
    }

    // One match: what is known of it stays while its page comes and goes
    internal sealed class Match
    {
        public TypedValue V; public readonly NowFacts F = new(); public readonly LivePlay Live = new(); public NowBook Book; public readonly ClubAsk A = new(Part) { Stays = true };
        public readonly SideOf[] S = { new(), new() }; public Feed<NowRow> Table; public Feed<NowScore> Scores; public Feed<RoleOf> Roles; public bool RolesTold; public SetFor Set; public float SetAt = -1, EachAt; public (double, double)? Level; public ClubAsk.Place At; public TypedValue Ours;      // Level: the two goal differences before a goal had fallen (NowTable)
        public readonly float[] WideAt = { -9, -9 };      // when each side's large pitch was opened
        public int Lays, LaidBy = -1; public bool Sides, Playing = true, Replay, Past; public string ReplayOf = ""; public float From; /* Past: opened from Fixtures and the like, nothing moves any more (MatchNowPast.cs) */ public readonly Dictionary<string, float> Due = new(); public readonly HashSet<string> New = new();
        public readonly int[] Seen = new int[5]; public int Tips, TipAt = -1; public ClubAsk By; public List<(Named Who, string[] Words)> Advisers = new(), Coming;
        public string Clock = ""; public long Step = 1; public int ByClock = -1, ByMatch = -1;      // where the match is: FM's own words, and a number that is another one whenever it has moved on
        public Pulse When, Figures, Shots, Lists; public bool Watched; public float HeatAt; public int Stirs; public float StirTill, StirAt, FreshTill = -1, FreshAt; public int Score, Subs;        // Watched: a page of ours that shows them is on the screen
        public readonly List<(float Minute, double Home, double Away)> Chances = new(), Grown = new(); public int ChancesAt;      // expected goals added up: as FM's chart of a break has them, and as they were seen to grow
        public int First = -1;                                               // how bold you began: FM's step of the mentality at kick-off, where it was seen
        public readonly List<(System.Threading.Tasks.Task<Dots> Task, Action<Dots> Done)> Work = new();      // pictures on their way
        public StageRead Stage;                                              // what the page says besides the match itself
        public Action<List<TypedValue>> Eleven; public ClubAsk.Place Bar; public bool ByBar; public string Each = ""; public ClubAsk Ones; public float SidesAt;      // yours on the pitch, with their marks
        public Pulse More; public (string, object, object, object, object) MoreOf; public float MoreAt; public int MoreHeard;      // a player's own page
        public SideOf Of(bool home) => S[home ? 0 : 1];
        public void Mark(params string[] parts) { foreach (string p in parts) New.Add(p); }
        // everything as it is now: play has stopped, or a page of ours comes up
        public void Hurry() { foreach (var p in new[] { More, When, Figures, Shots, Lists }) p?.Hurry(); Table?.Hurry(); Scores?.Hurry(); Roles?.Hurry(); foreach (var s in S) { s.Pitch?.Hurry(); s.Squad?.Hurry(); s.NetAt = -100; } }
        public void End()
        {
            Stage?.End(); Set?.End(); Ones?.End(); By?.End(); A.End(); Table?.End(); Scores?.End(); Roles?.End(); foreach (var p in new[] { More, When, Figures, Shots, Lists }) p?.End();
            foreach (var s in S) { s.Pitch?.End(); s.Squad?.End(); s.Heat.One?.End(); s.Heat.Who?.End(); foreach (var h in s.Phases) h?.One?.End(); s.Incidents?.End(); s.Owners?.End(); }
        }
    }

    // FM's page and ours in it
    private sealed class Page
    {
        public VisualElement Panel, Root, Tiles, Fm, Full, Pitch, Dug, Under, Host; public readonly FMPassMapPanel[] Net = new FMPassMapPanel[2]; public FMMatchMomentumChart Mom; public FMXGMatchStoryChart Xg;
        public List<Renewed> Renew; public float SettledAt;
        public VisualElement Said, Band; public TextElement Words; public float Up, Down; public bool Cut; public ClubView View; public StageCard Card; public Foot Foot; public float X, Y, W, H, K = 1, From, NextFind, NextRoom, GoneAt = -1, OpenAt = -1, SmallAt = -1, NextRead, NextFull, Head = float.NaN; public GridHost Grid; public float OutAt = -1; public bool Hidden, Shown, Built, OldSeen, Flat, Free; public float NextFree;
    }

    private static Page _p; private static Match _m; private static bool _broken, _old; private static int _faults, _notes, _blinks; private static float _wait = -1;
    // Those of yours who play at the moment, by their numbers; null while the match isn't known
    internal static Dictionary<int, string> Playing()
    {
        if (_m is not { } m) return null; var l = new Dictionary<int, string>(); foreach (var q in m.F.Of(m.F.OursHome).Men) if (q.No > 0 && !q.Red) l[q.No] = q.Says; return l;
    }
    private static readonly List<(Bindings.Key Key, Bindings.ValueChangedCallback Cb)> Ask = new();

    private static void Note(string s) { if (_notes++ < 40) Out.Line($"{Part}: {s}"); }
    // Ours is on the screen, the page or a player's card over a highlight: pictures, hover icons and tooltips are served in a match too then (Probe)
    internal static bool Up => _p is { } p && (p.Shown || p.Card is { Open: not "" });
    // Your squad's bar, or a panel beside the play, is on the screen with a highlight running and no card open: the icons on them open FM's card all the same (owner 2 Jan 2027, of
    // 0.59.1: "Player hover icons break mid highlight until you click on the player": only an open card had them served)
    internal static bool Bars => _p?.Grid is { } g && (g.Strip.Seen || g.Left.Seen || g.Right.Seen);
    // The mouse is on one of them. What is under it is looked for only then: a highlight changes the screen in every frame, and each look would be a new one
    internal static bool MouseOnBars
    {
        get
        {
            if (_p?.Grid is not { } g || !Bars) return false; var p = PointerDeviceState.GetPointerPosition(0, ContextType.Player); var at = new Vector2(p.x, p.y);
            bool On(Layer l) => l.Seen && l.Host?.panel != null && l.Host.worldBound.Contains(at); return On(g.Strip) || On(g.Left) || On(g.Right);
        }
    }
    // That, or one of the panels beside the play is open: on Full Match nothing else is ever looked at, and the figures in them go on
    private static bool Watched => Up || _p is { } p && Flanked(p);
    private static bool Flanked(Page p) => p.Grid is { Alone: >= 0 } && _m?.Stage.F.Grid is { } g && !(g.HideLeft && g.HideRight);
    // The page on one grid (MatchNowGrid.cs), as long as it is wanted and has had no fault
    internal static bool GridOn => !_gridOff && Settings.On("MatchGrid"); private static bool _gridOff;
    private static bool Wanted => !_broken && !Settings.PartOff(Part) && Settings.On("MatchPage");

    public static void Opened(VisualElement panel)
    {
        if (panel?.name is "MatchTactics" or "MatchPenaltiesTool" or "MatchOppositionInstructionsTool" or "MatchSetPiecesTool") { _over = panel; _overAt = Time.realtimeSinceStartup; _pass.Came(panel.name == "MatchTactics", _overAt); MatchSmooth.From($"{panel.name} opened"); }
        if (panel?.name != "OverviewPrototype") return;
        Leave(); if (_m is { Sides: true }) _last = _m; _m?.End(); _m = null; _old = false; _blinks = 0;
        _p = new Page { Panel = panel, From = Time.realtimeSinceStartup };
    }
    public static void NewSave() { Leave(); _m?.End(); _m = _last = null; _b = null; _state = null; }
    // The match has been over for a while: nothing of FM's comes back to it
    internal static bool Past(float now) => !MatchMode.Live && now - MatchMode.EndedAt > 30f;

    private static void Leave()
    {
        if (_p is not { } p) return;
        _p = null; Take(p); MatchGround.Rest();
    }
    private static void Take(Page p)
    {
        try { p.View?.Dispose(); } catch { }
        p.Card?.End(); p.Foot?.End(); p.Grid?.End(); p.Grid = null;
        foreach (var e in new[] { p.Under, p.Host }) try { e?.RemoveFromHierarchy(); } catch { }
        if (p.Pitch?.panel != null) p.Pitch.style.visibility = StyleKeyword.Null;
        p.View = null; p.Card = null; p.Foot = null; p.Under = p.Host = null; p.Shown = p.Built = p.Hidden = false;
    }

    public static void Tick(float now)
    {
        MatchSmooth.Tick(); if (_p is not { } p) { if (_m != null && Past(now)) { _m.End(); _m = _last = null; } return; }         // Serve began it, without a page of ours to end it with
        try
        {
            // FM says once that it opened this page: ours must not leave it for good over a moment out of the tree, or a match that starts slowly
            bool gone = p.Panel.panel == null;
            if (MatchMode.Live || !MatchMode.Hooked) p.OutAt = -1;
            else if (p.OutAt < 0) p.OutAt = now;
            else if (now - p.OutAt > (gone ? 2f : 30f)) { Leave(); if (_m is { Sides: true }) _last = _m; _m?.End(); _m = null; return; }
            if (gone) return; Quieted(p, now);
            if (!Wanted || _old) { Old(p, now); return; }
            if (_m == null) { Begin(p, now); if (_m == null) return; }
            Read(p, _m, now);
            Bar(p, _m, now);
            Stand(p, now); if (_p != p) return; MatchGround.Tick(p.Root, p.Shown && p.Grid != null, Covered, _m.Replay, _m.F, now);
            // Tactics and the pages like it, over this one, ask for the same and more: it isn't ended under them
            if (Beat.Count - _others > 2 && More(_m, p.Card?.Open ?? "", Watched, now)) { _m.Mark("best", "watch"); p.Card?.Mark(); }
            Comments(p, _m); if (p.Host != null) { Paint(p, _m, now); Under(p); Whole(p, now); }
            if (GridOn) { Widen(p, _m, now); Grown(Time.unscaledDeltaTime); Scened(p, _m, now); Beside(p, _m, now); Pages(p, now); Going(p, now); }
            Fade.Kept(now);
            p.Card?.Tick(_m, now, p.Foot?.Squad is { } bar && bar.panel != null && bar.enabledInHierarchy); Saying(p, now); Took(p, now); Proving(p, now);
        }
        catch (Exception e)
        {
            // the new page first: the one before it stands in for it
            if (GridOn) { _gridOff = true; Note($"the grid is off for this session: {Hover.FirstLine(e.Message)} {ClubPage.Where(e)}"); Take(p); p.W = 0; return; }
            _broken = ++_faults >= ClubStage.MaxFaults;
            Note($"{(_broken ? "off for this session" : "fault")}: {Hover.FirstLine(e.Message)} {ClubPage.Where(e)}");
            Take(p); _old = _broken;
        }
    }

    // ---- where it stands ----------------------------------------------------------------------------------------------------------------------------------

    // The page of 0.19 in our place
    private static void Old(Page p, float now)
    {
        if (p.Host != null || p.Card != null) Take(p);
        if (now < p.NextFind) return;
        p.NextFind = now + (p.OldSeen ? 2f : 0.3f);
        var or = p.Panel.Q("OlrNowOr", (string)null)?.TryCast<BindableSwitchElement>();
        if (or == null) return;
        p.OldSeen = true; if (!or.IsVisible(1)) { or.SetVisible(1); Note("the page of 0.19 is shown"); }
    }

    private static void Find(Page p)
    {
        if (p.Root == null)
        {
            var at = p.Panel.Q("BindableSwitchElement_IsInOverview", (string)null);
            p.Root = at?.hierarchy.parent;
        }
        if (p.Tiles?.panel == null) { p.Tiles = p.Panel.Q("OverviewTiles", (string)null); }
        if (p.Tiles != null && p.Fm?.panel == null)
        {
            p.Fm = p.Tiles.Q("OlrNow", (string)null); if (p.Fm == null) return;
            p.Pitch = p.Fm.Q("OlrNowPitch", (string)null); p.Dug = p.Fm.Q("OlrNowDugout", (string)null);
            for (int i = 0; i < 2; i++) p.Net[i] = p.Fm.Q($"OlrNowPass{i}", (string)null)?.TryCast<FMPassMapPanel>();
            p.Mom = p.Fm.Q("OlrNowMomentum", (string)null)?.TryCast<FMMatchMomentumChart>();
            p.Free = false; p.W = 0; p.Renew = null;                                          // FM made it anew: the pitch goes to its place again
            Note($"FM's part is there after {(Time.realtimeSinceStartup - p.From) * 1000:0} ms (pitch {(p.Pitch != null ? "yes" : "no")}, passing {(p.Net[0] != null && p.Net[1] != null ? "yes" : "no")}, momentum {(p.Mom != null ? "yes" : "no")}, dugout {(p.Dug != null ? "yes" : "no")})");
        }
    }

    private static void Stand(Page p, float now)
    {
        bool lost = p.Tiles?.panel == null || p.Fm?.panel == null;
        if (lost && now >= p.NextFind) { p.NextFind = now + (p.Shown ? 0.02f : 0.15f); Find(p); }
        // FM's page is open and has none of ours in it: a screen it wasn't laid out for (16:9), or templates of another version
        if (p.Host == null && p.Fm == null && p.Tiles?.panel != null && p.Tiles.areAncestorsAndSelfDisplayed)
        {
            if (p.OpenAt < 0) p.OpenAt = now;
            else if (now - p.OpenAt > 5f) { Note("FM's page has no place for ours: left as it is"); Leave(); _m?.End(); _m = null; return; }
        }
        bool there = p.Tiles?.panel != null && p.Fm?.panel != null && p.Tiles.areAncestorsAndSelfDisplayed;
        if (there && (now >= p.NextRoom || p.W == 0)) { p.NextRoom = now + 0.5f; Room(p, now); if (_p != p || _old) return; }
        if (p.Host == null) return;
        if (there && p.Built)
        {
            if (p.GoneAt >= 0) { if (p.Shown && _blinks++ < 5) Note($"FM's page was away for {(now - p.GoneAt) * 1000:0} ms: ours stayed"); p.GoneAt = -1; }
            if (!p.Shown) { p.Shown = true; See(p, true); }
        }
        else if (p.Shown && !there)
        {
            if (p.GoneAt < 0) p.GoneAt = now;
            // play goes on, and a card that is open stays open over the highlight, with the list he was in (owner 26 Dec 2026, of 0.37, on Substitute: "it will disappear on
            // it's own if the highlight progresses"). Only the older page, whose card stands on the page itself, takes it with it
            if (now - p.GoneAt > Hold) { p.Shown = false; p.GoneAt = -1; See(p, false); if (!Broad(p)) p.Card?.Shut(); else if (p.Card is { Open: not "" }) Note("a highlight begins: the open card stays"); }
        }
    }
    // Tactics, Set Pieces, Penalties or Opposition Instructions lie over this page, FM's or ours, and begin a little lower: its first line isn't to be seen over theirs, and
    // a player's card isn't left open behind them. It stays till the other one is really there, and goes in the same frame, FM's live pitch with it (MatchPassRule.cs)
    private static VisualElement _over; private static float _overAt = -100, _coverAt = -100;
    internal static bool Covered
    {
        get
        {
            if (_over != null && _over.panel == null) _over = null; bool ours = MatchTool.Lies || MatchShape.Lies, fms = _over is { } o && o.areAncestorsAndSelfDisplayed; float now = Time.realtimeSinceStartup;
            bool veiled = fms && (MatchShape.Veils(_over) || MatchTool.Veils(_over)); if (fms && !veiled && _overAt > _tabAt) _tabAt = -100; if (ours || fms && !veiled) { _coverAt = now; return true; }
            return MatchCover.Hides(_p is { Hidden: true }, false, fms, veiled, _p is { Hidden: true } && now - _coverAt < MatchCover.Between && Tabbed(now), now - _coverAt);
        }
    }
    // One of FM's pages over the match, with our match page under it: that one stays till this one is there, and nothing is faded in over it
    internal static bool Swaps(VisualElement panel) => _p is { Host: not null } && _over != null && panel != null && _over.Pointer == panel.Pointer && _overAt > Time.realtimeSinceStartup - 1f;
    // Another page than this one of FM's is what he sees or is on the way to
    internal static bool Elsewhere(VisualElement panel) => _pass.On || _over is { panel: not null } o && o.Pointer != panel.Pointer && o.areAncestorsAndSelfDisplayed;
    // The pages over this one have had their turn: what they put up or took away counts in this frame already
    internal static void Swapped() { if (_p is { Host.panel: not null } p) try { Under(p); } catch (Exception e) { Note("under another page: " + Hover.FirstLine(e.Message)); } }
    private static void Under(Page p)
    {
        bool under = Covered; if (under) p.Card?.Shut(); if (under == p.Hidden) return; p.Hidden = under; if (!under) MatchSmooth.From("back on the match page");
        foreach (var e in new[] { p.Under, p.Host }) e.style.opacity = under ? 0 : StyleKeyword.Null; if (_m != null) Pitched(p);
        if (p.Grid is { } g) { g.Pages.At = 0; if (under) { Aside(g, true); g.Strip.Show(false); g.Pages.Show(false); } }
    }
    private static void See(Page p, bool on) { foreach (var e in new[] { p.Under, p.Host }) e.style.display = on ? DisplayStyle.Flex : DisplayStyle.None; }

    private static void Room(Page p, float now)
    {
        var all = p.Root.worldBound; var at = p.Tiles.worldBound;
        float w = at.width, h = at.height, x = at.x - all.x, y = at.y - all.y;
        if (w > 100 && h > 100 && !float.IsNaN(x + y)) Reach(p, all, ref y, ref h);
        if (!(w > 100) || !(h > 100) || float.IsNaN(x + y)) { if (now - p.From > Patient && p.Host == null) { Note("no room given"); _old = true; } return; }
        if (Math.Abs(w - p.W) < 0.5f && Math.Abs(h - p.H) < 0.5f && Math.Abs(x - p.X) < 0.5f && Math.Abs(y - p.Y) < 0.5f && p.Host != null) return;
        float wide = all.width / MatchTool.Grown(High(p)), need = MatchGrid.NeedW(wide); bool grid = GridOn && Broad(p, all) && Math.Min(w / need, h / MatchGrid.LeastH) >= MatchGrid.LeastK(wide); float k = Math.Min(MatchTool.Grown(High(p)), Math.Min(w / (grid ? need : MatchStage.LeastW), h / (grid ? MatchGrid.LeastH : MatchStage.LeastH)));
        if (k < 0.8f)
        {
            if (p.SmallAt < 0) { p.SmallAt = now; Note($"{w:0} x {h:0} is too little room: waiting for FM's page to settle"); }
            else if (now - p.SmallAt > 1.5f) { Note($"{w:0} x {h:0} is too little room, and stays so"); _old = true; Take(p); }
            return;
        }
        p.SmallAt = -1;
        p.X = x; p.Y = y; p.W = w; p.H = h; p.K = k;
        if (p.Host == null) Mount(p);
        foreach (var e in new[] { p.Under, p.Host }) { var s = e.style; s.left = x; s.top = y; s.width = w; s.height = h; }
        p.View.Zoom = k;
        p.Flat = !grid; if (grid) p.Grid ??= new GridHost(); else { p.Grid?.End(); p.Grid = null; } Lay(p);
        p.Built = false; if (grid) Dims(p, _m.Stage.F.Grid); p.View.Show((grid ? MatchGrid.Build(_m.Stage.F, w / k, h / k) : MatchStage.Build(_m.Stage.F, w / k, h / k)).Zoom(k)); _m.New.Clear(); Pitched(p);
        Note($"{w:0} x {h:0} at {x:0},{y:0} of a screen {High(p):0} high: drawn {k:0.000} times as large{(grid ? ", on the grid" : "")}");
    }
    // FM leaves a strip over its page, under its bar, and one under it, where the commentary comes and goes: ours goes on into both. What was measured once stays, so
    // that nothing moves while a bar is away
    private static void Reach(Page p, Rect all, ref float y, ref float h)
    {
        if (!GridOn || !Broad(p, all)) return; float foot = y + h;
        if ((p.Band is { panel: not null } known && known.areAncestorsAndSelfDisplayed ? known : p.Band = MatchLift.Seen(p.Root.panel.visualTree)) is { } band && band.worldBound.yMax is var under && ShapeRule.Lifts(all.y + y - under))
        {
            string cut = MatchLift.Cut(p.Root, under) ?? (p.Root.ShouldClip() ? "the page itself" : null); if (cut == null) p.Up = all.y + y - under; else if (!p.Cut) { p.Cut = true; Note($"the page can't begin at FM's bar: #{cut} cuts it off"); }
        }
        if (p.Said?.panel == null) p.Said = p.Root.Q("OlrCommentary", (string)null); if (p.Said is { panel: not null } said && said.worldBound is { height: > 10 } s && s.yMax - all.y + MatchGrid.Foot - foot is > 4 and < 90 and var more) p.Down = more;
        y -= p.Up; h += p.Up + p.Down;
    }
    // Where what stands beside the play begins: where the match page does, or would if it had ever been there, right under FM's bar
    private static float Head(Page p, Rect all, float k)
    {
        if (p.W > 0) return p.Y;
        if ((p.Band is { panel: not null } known && known.areAncestorsAndSelfDisplayed ? known : p.Band = MatchLift.Seen(p.Root.panel.visualTree)) is { } band && band.worldBound.yMax is var under && MatchLift.Cut(p.Root, under) == null && !p.Root.ShouldClip()) p.Head = under - all.y;
        return float.IsNaN(p.Head) ? 48 * k : p.Head;
    }
    // What FM's commentary says, and on which colour: read as it is shown, in highlights too
    private static void Comments(Page p, Match m)
    {
        if (p.Said is not { panel: not null } bar || bar.resolvedStyle.visibility != Visibility.Visible || !bar.areAncestorsAndSelfDisplayed) return;
        if (p.Words?.panel == null) { p.Words = null; void Look(VisualElement e) { if (p.Words == null && e.TryCast<TextElement>() is { } t) p.Words = t; for (int i = 0; i < e.hierarchy.childCount && p.Words == null; i++) Look(e.hierarchy[i]); } Look(bar); }
        if (p.Words is not { } words) return; string says = NowRule.Plain(words.text); if (says == "") return; var f = m.Stage.F; uint on = Seen(words.hierarchy.parent.resolvedStyle.backgroundColor), ink = Seen(words.resolvedStyle.color);
        if (says == f.Said && on == f.SaidOn && ink == f.SaidInk) return; (f.Said, f.SaidOn, f.SaidInk) = (says, on, ink); p.Grid?.New.Add("said"); if (_comments++ < 3) Note($"the commentary is on {on & 0xFFFFFF:X6} in {ink & 0xFFFFFF:X6}");
    }
    private static int _comments;
    private static uint Seen(Color c) => c.a < 0.5f ? 0 : 0xFF000000 | (uint)Mathf.RoundToInt(c.r * 255) << 16 | (uint)Mathf.RoundToInt(c.g * 255) << 8 | (uint)Mathf.RoundToInt(c.b * 255);

    // FM's small pitch and the grass under it, in the place our page leaves open for them
    private static void Lay(Page p)
    {
        if (p.Host == null || !(p.K > 0)) return; float k = p.K, w = p.W, h = p.H; var (px, py, pw, ph) = p.Grid != null ? MatchGrid.Hole(w / k, h / k, _m.Stage.F.Grid.On) : MatchStage.Hole(w / k, h / k);
        if (p.Pitch != null) { var o = p.Fm.worldBound; var s = p.Pitch.style; var all = p.Root.worldBound; s.left = px * k + all.x + p.X - o.x; s.top = py * k + all.y + p.Y - o.y; s.width = pw * k; s.height = ph * k; var (ex, ey) = p.Grid != null ? MatchGrid.Edge(pw, ph) : (0, 0); s.paddingLeft = s.paddingRight = ex * k; s.paddingTop = s.paddingBottom = ey * k; }
        var g = p.Under.hierarchy[0].style; g.left = px * k; g.top = py * k; g.width = pw * k; g.height = ph * k;
    }
    // The ball and who stands on the line were cut off at the edge of FM's pitch (owner's picture of 2 Jan 2027): the pitch is a little smaller than the place it has, and nothing
    // between that place and the ball cuts anything off any more. FM makes ball and men a while after the pitch
    private static void Whole(Page p, float now)
    {
        if (p.Free || p.Grid == null || p.Pitch?.panel == null || now < p.NextFree) return; p.NextFree = now + 0.5f; var ball = p.Pitch.Q("FMMatchSimulationWidget", (string)null)?.TryCast<FM.UI.MatchSimulation.FMMatchSimulationWidget>()?.m_ballInstance;
        if (ball?.panel == null) return; p.Free = true; var over = new List<string>(); for (var e = ball.hierarchy.parent; e != null && e.Pointer != p.Pitch.Pointer; e = e.hierarchy.parent) { over.Add(e.name); e.style.overflow = Overflow.Visible; }
        Note($"the live pitch: ball and men may stand over its edge ({string.Join(" in ", over)})");
    }
    // The whole screen's height, in the units of FM's page
    private static float High(Page p) => p.Root.panel?.visualTree.worldBound.height is { } high && high > 100 ? high : p.Root.worldBound.height;
    // FM's own pitch is there while it is looked at, and out of sight otherwise
    private static void Pitched(Page p)
    {
        var v = !p.Hidden && (p.Grid != null ? !(_m.Stage.F.Grid.Stats && _m.Stage.F.Grid.Full >= 1) : _m.Stage.F.View == "live") ? Visibility.Visible : Visibility.Hidden;
        p.Under.style.visibility = v; if (p.Pitch != null) p.Pitch.style.visibility = v;
    }

    // Ours over FM's page and under FM's foot: the commentary and the squad bar
    private static int Below(Page p)
    {
        var foot = p.Root.Q("FooterContainer", (string)null); int n = p.Root.hierarchy.childCount;
        for (int i = 0; i < n; i++) if (foot != null && p.Root.hierarchy[i].Pointer == foot.Pointer) return i;
        return n;
    }

    private static void Mount(Page p)
    {
        BlackBox.Made(Part);
        VisualElement Layer(string name)
        {
            var e = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            e.style.position = Position.Absolute; e.style.overflow = Overflow.Hidden; e.style.display = DisplayStyle.None; ClubStage.Dress(e);
            return e;
        }
        p.Under = Layer("olr-match-now-under"); p.Host = Layer("olr-match-now");
        // what is seen through the hole while FM has no pitch there
        var grass = new VisualElement { pickingMode = PickingMode.Ignore }; grass.style.position = Position.Absolute; grass.style.backgroundColor = Hex(Olr.Pitch); p.Under.Add(grass);
        p.View = new ClubView("olr-match-now-view", Part, what => Clicked(p, what)); p.Host.Add(p.View.Root);
        p.Root.hierarchy.Insert(Below(p), p.Host); p.Root.hierarchy.Insert(0, p.Under);
    }

    // ---- what FM is asked ---------------------------------------------------------------------------------------------------------------------------------------

    private static TypedValue V(bool b) => TypedValue.Create(b);
    private static TypedValue V(int n) => TypedValue.Create(n);

    private static void Begin(Page p, float now)
    {
        Find(p);
        if (p.Root == null) { if (now - p.From > Patient) { Note("FM's page is made in another way"); _old = true; } return; }
        if (!ClubOurs.Who(now)) return;
        TypedValue match = null;
        try { match = Fm.Context(p.Root, "match", out _, true); } catch { }
        if (match?.Get() != null) { Start(Fm.Rewrap(match), now); return; }
        if (now < _wait) return;
        _wait = now + 2f;
        void Got(TypedValue v) { if (v?.Get() != null && _m == null && _p == p) Start(Fm.Rewrap(v), Time.realtimeSinceStartup); }
        try { Fm.Release(Ask); Ask.Add(Fm.Within(Fm.Scope(p.Root, out _), "match", Got)); } catch { }
        if (now - p.From > Patient) { Note("no match behind the page"); _old = true; }
    }

    private static void Start(TypedValue match, float now)
    {
        if (match == null) return;
        Fm.Release(Ask); _wait = -1;
        var m = _m = new Match { V = match, From = now, Ours = ClubOurs.Team }; m.Book = new NowBook(m.F); m.Stage = new StageRead(m); m.Stage.F.View = _view; Keep(m); var a = m.A; var f = m.F;
        // FM closed no match since the look before this one began: the same match goes on, and its graphs stand in the first picture already
        if (_last is { } l && MatchMode.Hooked && MatchMode.EndedAt < l.From) { _last = null; f.Minute = NowRule.Resumed(l.F.Minute); f.OursHome = l.F.OursHome; Carry(m, l); Note($"the match goes on: what was known in the {l.F.Minute}th minute stands (heat maps {(f.Home.Heat.Pic != null ? "yes" : "no")} and {(f.Away.Heat.Pic != null ? "yes" : "no")})"); }
        a.At = m.At = ClubAsk.PlaceOf(null, m.Ours, null, null, null, ("match", match));
        a.Ask(match, "IsHomeTeamHuman", v => f.OursHome = ClubAsk.Yes(v), false);
        a.Ask(match, "HomeTeam", v => { if (v.Get() != null) m.S[0].Team ??= Fm.Rewrap(v); }); a.Ask(match, "AwayTeam", v => { if (v.Get() != null) m.S[1].Team ??= Fm.Rewrap(v); });
        // the clock on FM's own bar and whether play goes on are among the few things FM says anew by itself; the others are asked for beside it
        void Moved(string at) { if (at == m.Clock) return; if (m.Clock == "" || _clocks++ < 3) Note($"the clock: {at}"); m.Clock = at; m.Step++; }
        a.Text(match, "MatchPlaybackTime", x => { Moved(x); m.ByClock = NowRule.Minute(x); Minute(m); }, false);
        m.When = new Pulse(Part, "the time", 2f, m.At); double was = double.NaN;
        m.When.Num(match, "MatchTimeInMinutes", n => { if (n == was) return; was = n; m.Step++; m.ByMatch = Math.Max(m.ByMatch, (int)n); Minute(m); }); m.When.Text(match, "MatchTime", x => { m.Step++; if (!string.IsNullOrEmpty(x)) m.Clock = x; m.ByMatch = Math.Max(m.ByMatch, NowRule.Minute(x)); Minute(m); });
        a.Ask(match, "IsInExtraTime", v => { f.Extra = ClubAsk.Yes(v); m.Mark("band"); }, false);
        a.Ask(match, "IsPlaying", v => { bool on = ClubAsk.Yes(v); if (on == m.Playing) return; m.Playing = on; m.Step++; if (!on) { m.Hurry(); m.FreshTill = Math.Max(m.FreshTill, Time.realtimeSinceStartup + 8); } if (!on) { m.Due.Clear(); m.Of(true).NetAt = m.Of(false).NetAt = -100; } }, false);
        a.Ask(match, "ShowReplayBanner", v => m.Replay = ClubAsk.Yes(v), false); a.Text(match, "ReplayBannerDescription", x => m.ReplayOf = x, false);
        a.Num(match, "Tactic.Mentality", n => { if (m.First < 0 && f.Minute is >= 0 and <= 1) m.First = (int)n; }, false);
        a.Ask(match, "MatchHasLiveLeagueTable", v => { bool none = !ClubAsk.Yes(v); if (none == f.NoTable) return; f.NoTable = none; m.Mark("table"); }, false);
    }

    private static int _clocks; private static string _view = "ratings";       // what he looks at on the pitch stays so in the next match
    // Of the two the later one: a replay takes the clock back, the match goes on
    private static void Minute(Match m)
    {
        int n = Math.Max(m.ByClock, m.ByMatch); if (n < 0 || n <= m.F.Minute || n > 200) return;
        m.F.Minute = n; m.Mark("band");
    }

    // Both teams known: the rest
    private static void Teams(Match m)
    {
        m.Sides = true; m.SidesAt = Time.realtimeSinceStartup; var f = m.F; var a = m.A; var v = m.V;
        m.Figures = new Pulse(Part, "the teams' figures", 1f, m.At) { Quick = false }; m.Shots = new Pulse(Part, "the shots", 4f, m.At) { Quick = false }; m.Lists = new Pulse(Part, "the lists", 5f, m.At);
        // your own team by itself where it can be told, else FM's word
        try { if (m.Ours != null) { if (m.Ours.Equals(m.S[0].Team)) f.OursHome = true; else if (m.Ours.Equals(m.S[1].Team)) f.OursHome = false; } } catch { }
        foreach (bool home in new[] { true, false })
        {
            var s = m.Of(home); var d = f.Of(home); var other = m.Of(!home).Team; int i = home ? 0 : 1; string which = home ? "Home" : "Away";
            var at = s.At = ClubAsk.PlaceOf(null, s.Team, null, null, null, ("ishometeam", V(home)), ("oppoteam", other), ("match", v), ("fixture", v));
            void All(params string[] parts) => m.Mark(parts);
            a.Named(s.Team, "", d.Team, 0, true, at); a.Text(s.Team, "ShortName", x => { d.Team.Brief = x; All("band", "table"); }, false, at); a.Text(s.Team, "Name", _ => All(MatchStage.Parts), false, at);
            TypedValue kitted = null;
            a.Ask(v, "KitShirtStyle", k =>
            {
                if (k.Get() == null) return;
                try { if (kitted != null && kitted.Equals(k)) return; } catch { }
                kitted = Fm.Rewrap(k);
                var kit = ClubAsk.PlaceOf(null, s.Team, null, null, null, ("kittype", Fm.Rewrap(k)), ("oppoteam", other), ("match", v));
                a.Ask(s.Team, "KitForMatch.TextBackgroundColour", x => { if (ClubAsk.Colour(x) is { } c && c != d.One) { d.One = c; Coloured(m, home); All(MatchStage.Parts); } }, false, kit);
                a.Ask(s.Team, "KitForMatch.ForegroundColour", x => { if (ClubAsk.Colour(x) is { } c && c != d.Two) { d.Two = c; All("pitch"); } }, false, kit);
            }, false, at);
            s.Pitch = new($"{which.ToLowerInvariant()} side's figures", 2.5f, () => s.At, Man); s.Squad = new($"{which.ToLowerInvariant()} side's ratings", 3f, () => s.At, home == f.OursHome ? Mate : Theirs);
            m.Lists.List(v, "PlayerMatchStatsOnPitch", l => s.Pitch.Come(l), at, 11);
            // your own as FM's squad bar has them (0.20 asked the list below for them too, and that knows a player's number and little more)
            List<TypedValue> eleven = null, bench = null;
            if (home == f.OursHome)
            {
                void Mine() { if (eleven?.Count > 0 && bench != null) s.Squad.Come(eleven.Concat(bench).ToList()); }
                // the eleven only answer where it is said whose turn it is on FM's bar, those on the pitch or the bench ("showingsubs": 0.21.1 had no answer, and with it
                // no condition, mark or body language of anyone, and nobody's name on the bench)
                var bar = m.Bar = ClubAsk.PlaceOf(null, m.Ours, null, null, null, ("match", v), ("fixture", v), ("showingsubs", V(false)));
                m.Eleven = l => { eleven = l; Mine(); };
                m.Lists.List(v, "Tactic.SquadOverviewPlayerInformation", l => { if (l.Count == 0) return; m.ByBar = true; m.Eleven(l); }, bar, 11); m.Lists.List(v, "Tactic.SquadOverviewPlayerInformationSubsOnly", l => { bench = l; Mine(); }, m.At, 40);
            }
            m.Lists.List(v, $"Match{which}TeamPlayers", l => { if (!(eleven?.Count > 0)) s.Squad.Come(l); }, at, 40);
            // what happened to the side, every kind of it; where that isn't answered, the shorter list of FM's live scores
            bool told = false; var kinds = ClubAsk.PlaceOf(null, s.Team, null, null, null, ("ishometeam", V(home)), ("oppoteam", other), ("match", v), ("fixture", v), ("showalleventtypes", V(true)));
            m.Lists.List(v, $"Incidents{which}Team", l => { told |= l.Count > 0; Told(m, s, home, l); }, kinds, 60); m.Lists.List(v, "TeamIncidents", l => { if (!told) Told(m, s, home, l); }, at, 60);
            a.List(v, $"HeatMap{which}TeamPlayerList", l => { if (l.Count > 0) Listed(m, s, l); }, false, at, 40);
            for (int n = 0; n < NowRule.Stats.Length; n++) { int k = n; m.Figures.Num(v, "Stats." + NowRule.Stats[k].Path, x => { d.S[k] = x; m.Mark("stats"); if (k == 0) BreakRule.Grow(m.Grown, f.Minute, f.Home.S[0], f.Away.S[0]); }, at); }
            for (int n = 0; n < LastMatchPlan.Cells.Length; n++)
            {
                int k = n; string cell = $"{which}ShotMap.ShotLocationPitch.{NowRule.Cell(k)}.";
                m.Shots.Num(v, cell + "SubjectStatValue", x => { d.Shots[k] = ((int)x, d.Shots[k].Xg); d.Told[k] = true; m.Mark("shots"); }, at); m.Shots.Num(v, cell + "XgValue", x => { d.Shots[k] = (d.Shots[k].N, x); m.Mark("shots"); }, at);
            }
        }
        if (GridOn) { m.Roles = new("your roles", 5f, () => m.At, Placed); m.Lists.List(v, "Tactic.TacticalPositionsCombined", l => { if (l.Count > 0) m.Roles.Come(l); }, m.At, 11); }
        m.Table = new("the live table", 8f, () => m.At, (q, u, row) => Club(q, u, row, m)); m.Lists.List(v, "MatchLiveLeagueTable", l => m.Table.Come(l), m.At, 30);
        if (GridOn)
        {
            m.Scores = new("the other grounds", 10f, () => m.At, (q, u, row) => { var o = new NowScore(); q.Named(row, "HomeTeam", o.Home, 0, true, null); q.Named(row, "AwayTeam", o.Away, 0, true, null); q.Text(row, "HomeTeam.ShortName", x => o.Home.Brief = x, false); q.Text(row, "AwayTeam.ShortName", x => o.Away.Brief = x, false); q.Text(row, "KickoffTime", x => o.Time = NowRule.Plain(x), false); u.Text(row, "Result", x => o.Result = NowRule.Plain(x)); u.Yes(row, "HasFinalResult", x => o.Final = x); u.Yes(row, "IsFutureMatch", x => o.Ahead = x); return o; });
            m.Lists.List(v, "MatchLatestScores", l => m.Scores.Come(l), m.At, 30);
            m.Figures.Num(v, "Tactic.SubsRemaining", n => { if (f.Subs != (int)n) { f.Subs = (int)n; m.Mark("squad"); } }); m.Figures.Num(v, "Tactic.StoppagesRemaining", n => { if (f.Stops != (int)n) { f.Stops = (int)n; m.Mark("squad"); } });
            m.Figures.Num(v, "Tactic.TotalSubsAllowed", n => { if (f.SubsOf != (int)n) { f.SubsOf = (int)n; m.Mark("squad"); } }); m.Figures.Num(v, "Tactic.TotalStoppagesAllowed", n => { if (f.StopsOf != (int)n) { f.StopsOf = (int)n; m.Mark("squad"); } });
            m.Figures.Yes(v, "Tactic.CanRevert", on => { if (m.Stage.F.Waits == on) return; m.Stage.F.Waits = on; m.Mark("set"); });
        }
        m.Figures.Num(v, "MatchDugoutEventCount", n => { m.Tips = (int)n; m.Mark("advice"); }); m.Figures.Num(v, "MatchDugoutSelectedEventIndex", n => { m.TipAt = (int)n; m.Mark("advice"); });
        // whose advice it is: the list of it has a person to each (Team News reads it so too); those known stay until the new ones are in
        m.Lists.List(v, "MatchDugoutTimelineEvents", l =>
        {
            m.By?.End(); var by = m.By = new ClubAsk(Part) { At = m.At }; var all = m.Coming = new();
            foreach (var row in l) { var t = (Who: new Named(), Words: new string[2]); all.Add(t); by.Words(row, "Description", x => t.Words[0] = x); by.Words(row, "Text", x => t.Words[1] = x); by.Named(row, "PropertyValue.AnalysisFeedbackReportingPerson", t.Who); }
        }, m.At, 12);
    }

    // One on the pitch: PlayerMatchStatsReference
    private static NowSaid Man(ClubAsk a, Pulse u, TypedValue row)
    {
        var q = new NowSaid { Row = row };
        a.Named(row, "Player", q.P, 0, true, null, v => { q.Rec = ClubAsk.Record(v).No; q.Who = v; }); a.Text(row, "Player.ShirtName", x => q.Shirt = x); a.Num(row, "SquadNumber", n => q.No = (int)n);
        u.Any(row, "Position", v => { double n = ClubAsk.Number(v); q.Pos = double.IsNaN(n) ? Spots.Mask(ClubAsk.Str(v)) : (int)n; });
        for (int i = 0; i < NowRule.Row; i++) { int k = i; u.Num(row, NowRule.Paths[k], n => q.V[k] = n); }
        u.Num(row, "Goals", n => q.Goals = n); u.Num(row, "Assists", n => q.Assists = n);
        u.Yes(row, "YellowCardedInMatch", v => q.Yellow = v); u.Yes(row, "RedCardedInMatch", v => q.Red = v);
        u.Num(row, "IncidentType", n => q.Hurt = n is 5 or 7); u.Num(row, "TotalRating", n => q.Total = n);
        return q;
    }
    // One of the squad: MatchPlayerReference
    private static NowSaid Mate(ClubAsk a, Pulse u, TypedValue row)
    {
        var q = new NowSaid { Row = row };
        a.Num(row, "SquadNumber", n => q.No = (int)n); u.Num(row, "MatchRating", n => q.Rating = n); u.Num(row, "CameOnMinute", n => q.On = n); u.Num(row, "CameOffMinute", n => q.Off = n);
        u.Num(row, "Condition", n => q.Fit = n); u.Num(row, "Sharpness", n => q.Sharp = MatchGrid.SharpOf(n)); u.Num(row, "MatchInjuryType", n => { if (n > 0) (q.Hurt, q.Harm) = (true, (int)n); });
        a.Named(row, "Person", q.P, 0, true, null, v => q.Who = v); a.Text(row, "Person.ShirtName", x => q.Shirt = x);
        if (GridOn) { a.Text(row, "Person.PositionCombinedString", x => q.Plays = NowRule.Plain(x)); u.Text(row, "BodyLanguage.InteractionBodyLanguageString", x => q.Mood = NowRule.Plain(x)); u.Num(row, "BodyLanguage.InteractionBodyLanguageLevel", n => q.MoodLevel = n); }
        return q;
    }
    // One place of your tactic: whose it is and which role he has with the ball, on every page of the match alike (to 0.23.0 roles were read off Tactics alone, so the
    // column was there after that page had been opened, and gone again after the break)
    internal sealed class RoleOf { public int No = -1, With, Without; public double Role = double.NaN; }
    private static RoleOf Placed(ClubAsk a, Pulse u, TypedValue row)
    {
        var q = new RoleOf(); u.Num(row, "MatchPlayer.SquadNumber", n => q.No = (int)n); u.Num(row, "IPRole", n => q.Role = n);
        u.Any(row, "IPPosition", v => q.With = Placed(v)); u.Any(row, "OOPPosition", v => q.Without = Placed(v)); return q;
    }
    private static int Placed(TypedValue v) { double n = ClubAsk.Number(v); return double.IsNaN(n) ? Spots.Mask(ClubAsk.Str(v)) : (int)n; }
    private static void Roles(Match m, float now, long until, bool seen)
    {
        if (m.Roles is not { } r) return; int was = r.Version; r.Tick(now, until, m, seen); var us = m.F.Of(m.F.OursHome);
        // the order they stand in: looked at whenever the tactic or the men have changed, as either may come first
        if (r.Rows.Count >= 7 && us.Men.Count > 0 && (r.Version != was || m.LaidBy != m.Lays)) { m.LaidBy = m.Lays; if (m.Book.Lie(m.F.OursHome, r.Rows.Select(q => (q.No, q.With, q.Without)))) { m.Mark("pitch", "squad", "best"); if (_laid++ < 12) Note("your eleven, from the right in each line: " + string.Join(", ", us.Men.Select(x => $"{x.No} {NowRule.Place(x.Pos)}{(x.Lies is { } side && Spots.Line(x.Pos).Side == 0 ? side < 0 ? " left" : side > 0 ? " right" : "" : "")}"))); } }
        // FM says them once, and before the men are known: whoever has none yet gets his as he comes (0.24.0 handed them out that once, to nobody)
        if (r.Rows.Count < 7 || r.Version == was && !NowRule.Bare(us, r.Rows.Select(q => (q.No, q.Role)))) return; bool other = false;
        foreach (var q in r.Rows) if (q.No > 0 && RoleNames.Short(q.Role) is { } s && (us.Men.Find(x => x.No == q.No) ?? us.Rest.Find(x => x.No == q.No)) is { } man) { man.RoleId = q.Role; if (man.Role != s) { man.Role = s; other = true; } }
        if (!m.RolesTold && r.Rows.All(q => q.No > 0)) { m.RolesTold = true; Note("your roles: " + string.Join(", ", r.Rows.Select(q => $"{q.No} {RoleNames.Short(q.Role) ?? "? " + q.Role}"))); }
        if (other) { m.Mark("pitch"); if (_rolesPut++ < 4) Note($"roles put in for {us.Men.Count(x => x.Role != "")} of {us.Men.Count}"); }
    }
    private static int _rolesPut, _laid;
    // One of theirs: FM never says his mark, his condition or his mood in this list (0.23.0 asked 161 questions for them every three seconds, all match, for nothing)
    private static NowSaid Theirs(ClubAsk a, Pulse u, TypedValue row)
    {
        var q = new NowSaid { Row = row }; a.Num(row, "SquadNumber", n => q.No = (int)n); a.Named(row, "Person", q.P, 0, true, null, v => q.Who = v); a.Text(row, "Person.ShirtName", x => q.Shirt = x); if (GridOn) a.Text(row, "Person.PositionCombinedString", x => q.Plays = NowRule.Plain(x)); return q;
    }
    private static NowRow Club(ClubAsk a, Pulse u, TypedValue row, Match m)
    {
        var q = new NowRow();
        a.Named(row, "Team", q.Team, 0, true, null, v => { try { q.Ours = m.Ours != null && m.Ours.Equals(v); } catch { } }); a.Text(row, "Team.ShortName", x => q.Team.Brief = x, false);
        u.Num(row, "TablePosition", n => q.Place = (int)n); u.Num(row, "LeagueGamesPlayed", n => q.Played = n); u.Num(row, "LeagueGoalDifference", n => q.Diff = n); u.Num(row, "LeaguePoints", n => q.Points = n);
        if (GridOn) { u.Num(row, "LeagueGamesWon", n => q.Won = n); u.Num(row, "LeagueGamesDrawn", n => q.Drawn = n); u.Num(row, "LeagueGamesLost", n => q.Lost = n); }
        u.Yes(row, "IsRisingUpTable", v => { if (v) q.Move = 1; else if (q.Move > 0) q.Move = 0; }); u.Yes(row, "IsFallingDownTable", v => { if (v) q.Move = -1; else if (q.Move < 0) q.Move = 0; });
        u.Num(row, "StageQualificationPlaceColorGroupId", n => q.Zone = (int)n);
        return q;
    }

    private static void Told(Match m, SideOf s, bool home, List<TypedValue> rows)
    {
        if (rows.Count == 0 && s.Told.Count > 0) return;
        // what was told before stays till the new list has said it all: a goal was gone from the head of the page for some seconds after half-time (0.21.7)
        s.Incidents?.End(); var a = s.Incidents = new ClubAsk(Part) { At = s.At, Stays = true }; var l = s.Telling = new List<NowEvent>(); s.ToldAt = Time.realtimeSinceStartup;
        foreach (var row in rows)
        {
            var e = new NowEvent { Home = home, Minute = -1 }; bool shown = false;
            a.Num(row, "IncidentType", n => { shown = NowRule.Kind((int)n) is { } k; if (shown) { e.Kind = NowRule.Kind((int)n).Value; if (!l.Contains(e)) l.Add(e); } }); a.Text(row, "TimeString", x => e.Minute = NowRule.Minute(x));
            a.Text(row, "Player.ShirtName", x => e.Who = x); a.Text(row, "Player2.ShirtName", x => e.Second = x, false);
        }
    }

    // ---- every frame ----------------------------------------------------------------------------------------------------------------------------------------------

    // Tactics lies over this page, which goes on knowing (MatchShape). Where Outlier doesn't draw it, what is known of the match comes from here all the same
    internal static Match Serve(VisualElement at, float now)
    {
        if (_m == null)
        {
            if (!ClubOurs.Who(now)) return null;
            TypedValue match = null; try { match = Fm.Context(at, "match", out _, true); } catch { }
            if (match?.Get() == null) return null;
            Start(Fm.Rewrap(match), now); if (_m == null) return null;
        }
        if (_knew != Beat.Count) Know(_m, now, Idle.ForPage(2));
        return _m;
    }
    private static int _knew, _others = -100, _shots;

    private static void Read(Page p, Match m, float now)
    {
        bool known = Know(m, now, Idle.ForPage(p.Shown || Flanked(p) ? 1.5 : 3)); if (known) { Heat(m, now); Maps(m); } if (!known || !Fuller(p, now) || Afresh(p, m, now) || now < p.NextRead) return;
        p.NextRead = now + 0.35f;
        Momentum(p, m); for (int i = 0; i < 2; i++) Passing(p, m, i, now); Dugout(p, m);
    }

    // What only FM's elements work out (momentum, both passing maps, the dugout) stands in FM's page between highlights, and FM makes that as it is first shown: on Full
    // Match never. The same elements stand in reserve beside FM's page then (matchset.py, #OlrFullOr), made once a panel beside the play is open. True: there is something to read
    private static bool Fuller(Page p, float now)
    {
        if (p.Fm?.panel != null)
        {
            if (p.Full != null) { p.Full = null; p.Panel.Q("OlrFullOr", (string)null)?.TryCast<BindableSwitchElement>()?.SetVisible(0); }
            return true;
        }
        if (p.Full?.panel != null) return true; if (now < p.NextFull || !Flanked(p)) return false; p.NextFull = now + 0.3f;
        if (p.Panel.Q("OlrFullOr", (string)null)?.TryCast<BindableSwitchElement>() is not { } or) { p.NextFull = now + 10; return false; }        // templates of another version
        if (!or.IsVisible(1)) { or.SetVisible(1); return false; }
        if (or.Q("OlrNowRead", (string)null) is not { } e) return false;
        p.Full = e; p.Renew = null; p.Dug = e.Q("OlrNowDugout", (string)null); p.Mom = e.Q("OlrNowMomentum", (string)null)?.TryCast<FMMatchMomentumChart>();
        for (int i = 0; i < 2; i++) p.Net[i] = e.Q($"OlrNowPass{i}", (string)null)?.TryCast<FMPassMapPanel>();
        Note($"no page between highlights so far: momentum ({(p.Mom != null ? "yes" : "no")}) and passing ({(p.Net[0] != null && p.Net[1] != null ? "yes" : "no")}) are read from the reserve"); return true;
    }

    // Tactics that comes on in place of the match page, and FM's page round it: in every frame, a beat or not (Probe.Moves). Until 0.38 only in the
    // frames between two beats: every third step was missing at 180 a second, more at 90 and 120, and at 60 there was none at all
    internal static bool Turning => _ahead != _aheadTo || MatchShape.Rising;
    internal static void Turns() { if (_ahead != _aheadTo) Aheaded(Beat.Step); if (MatchShape.Rising) MatchShape.Rose(Beat.Step); }

    // A press or a release is said by Unity in one frame only: heard in the frames between two beats as well
    private static bool _pressed;
    internal static void Between() { if (Growing) Grown(Time.unscaledDeltaTime); if (!_pressed && _others >= Beat.Count - 2 && _m != null) _pressed = Pressed(); }

    private static bool Pressed()
    {
        if (_pressed) { _pressed = false; return true; }
        var mouse = UnityEngine.InputSystem.Mouse.current; if (mouse != null && (mouse.leftButton.wasReleasedThisFrame || mouse.rightButton.wasReleasedThisFrame)) return true;
        var keys = UnityEngine.InputSystem.Keyboard.current; return keys != null && keys.anyKey.wasPressedThisFrame;
    }

    // What FM has been asked for, put into the book. False: the two teams aren't known yet
    private static bool Know(Match m, float now, long until)
    {
        _knew = Beat.Count; m.A.Pump(until); if (m.Work.Count > 0) Made(m);
        bool seen = Watched || _others >= Beat.Count - 2; if (seen && !m.Watched) m.Hurry(); m.Watched = seen;
        m.When.Tick(now, until, seen || !m.Sides ? (long)now : (long)(now / 10), m.Clock, true);
        // a press on Tactics or a page like it changes the side while the match stands still: FM has done it by some time in the next seconds
        if (_others >= Beat.Count - 2 && Pressed()) { m.StirTill = now + 3; m.StirAt = now + 0.1f; }
        if (now < m.StirTill && now >= m.StirAt) { m.StirAt = now + 0.5f; m.Step++; m.Stirs++; }
        // FM moves its league table a while after the goal, and the match may stand still by then: no new round would come before play goes on
        int score = m.F.Events.Count(NowTable.Scores); if (score != m.Score) { m.Mark("table"); if (score > m.Score) { m.FreshTill = now + 45; m.FreshAt = now + 1; } m.Score = score; }
        // and says who is on the pitch now and then only: told at once after a substitution (0.21.7: the man who went off still stood there)
        int subs = m.F.Events.Count(e => e.Kind == NowKind.Sub); if (subs > m.Subs) { m.FreshTill = Math.Max(m.FreshTill, now + 12); m.FreshAt = now + 0.2f; } m.Subs = subs;
        if (now < m.FreshTill && now >= m.FreshAt) { m.FreshAt = now + 2.5f; m.Step++; m.Lists?.Hurry(); m.Table?.Hurry(); }
        if (!m.Sides) { if (m.S[0].Team != null && m.S[1].Team != null) Teams(m); return false; }
        var f = m.F; Before(m); OneByOne(m, now, until);
        foreach (var p in new[] { m.Figures, m.Lists, m.Shots }) p.Tick(now, until, m, seen);
        m.By?.Pump(until); if (m.Stage.Tick(now, until)) m.Mark("band", "shots", "watch", "table"); if (m.Stage.Hued) { m.Stage.Hued = false; m.Mark(MatchStage.Parts); if (_p is { Grid: not null } g) Redraw(g); }
        for (int i = 0; i < 2; i++)
        {
            var s = m.S[i]; bool home = i == 0; s.Incidents?.Pump(until); s.Heat.Who?.Pump(until); s.Pitch.Tick(now, until, m, seen); s.Squad.Tick(now, until, m, seen);
            if (s.Telling != null && (s.Incidents.AllIn || now - s.ToldAt > 4)) { s.Told = s.Telling; s.Telling = null; s.TeltAt = s.Incidents.Version; m.Mark("book" + i); }
            if (s.Incidents != null && s.Telling == null && s.Incidents.Version != s.TeltAt) { s.TeltAt = s.Incidents.Version; m.Mark("book" + i); }
            if (s.Pitch.Version == m.Seen[i] && s.Squad.Version == m.Seen[2 + i]) continue;
            m.Mark("book" + i);
        }
        Roles(m, now, until, seen);
        if (m.Scores is { } grounds) { int was = grounds.Version; grounds.Tick(now, until, m, seen); if (grounds.Version != was) { f.Scores.Clear(); f.Scores.AddRange(grounds.Rows.Where(r => r.Home.Is && r.Away.Is)); m.Mark("scores"); } }
        int table = m.Table.Version; m.Table.Tick(now, until, m, seen); if (m.Table.Version != table) m.Mark("table", "band");
        for (int i = 0; i < 2; i++)
        {
            if (!m.New.Contains("book" + i) || now < m.Due.GetValueOrDefault("book" + i)) continue;
            var s = m.S[i]; bool home = i == 0; m.New.Remove("book" + i); m.Due["book" + i] = now + 0.8f; m.Seen[i] = s.Pitch.Version; m.Seen[2 + i] = s.Squad.Version;
            m.Book.Squad(home, s.Squad.Rows); m.Book.Pitch(home, s.Pitch.Rows); m.Lays++; m.Book.Told(home, s.Told); m.Book.Events(); MatchGoals.Keep(m.F); m.Mark("band", "pitch", "best", "watch");
            f.Known |= f.Of(home).Men.Count > 0;
        }
        // the shots one by one, from what the areas and the players have got more
        if (now >= m.EachAt && f.Minute >= 0 && _last == null)
        {
            m.EachAt = now + 0.5f; bool each = false;
            for (int i = 0; i < 2; i++)
            {
                var d = f.Of(i == 0); bool home = i == 0; if (d.Men.Count == 0) continue; int had = d.Log.All.Count;
                try { if (!d.Log.Look(f.Minute, d.Shots, d.Told, d.Men.Concat(d.Rest).ToList(), x => f.Events.Where(e => e.Home == home && e.Kind is NowKind.Goal or NowKind.Pen && e.Who == x.Says).Select(e => e.Minute).ToList())) continue; } catch (Exception e) { if (_shots++ < 12) Note("shots: " + Hover.FirstLine(e.Message)); m.EachAt = float.MaxValue; break; }
                each = true; m.Mark("shots"); if (d.Log.All.Count != had && _shots++ < 12) Note($"shots at {m.Clock}: {(home ? "home" : "away")} {d.Log.All.Count}, {d.Log.All.Count(q => q.No == 0)} without a name yet, {d.Log.All.Count(q => q.Mean)} at once with others");
            }
            if (each) ShotSpots.At(m, now);
        }
        return true;
    }

    // FM opens its page of the match anew after the break: what was seen happen before it stays known
    private static Match _last;
    private static void Before(Match m)
    {
        if (_last is not { } l || m.F.Minute < 0) return; _last = null;
        try { if (NowRule.Resumed(l.F.Minute) > m.F.Minute || l.S[0].Team?.Equals(m.S[0].Team) != true || l.S[1].Team?.Equals(m.S[1].Team) != true) return; } catch { return; }
        Carry(m, l);
    }
    private static void Carry(Match m, Match l)
    {
        m.Book.Before(l.Book); m.F.Before(l.F); for (int i = 0; i < 2; i++) if (m.S[i].Told.Count == 0) m.S[i].Told = l.S[i].Told; m.Mark(MatchStage.Parts); m.Mark(MoreParts); m.Level ??= l.Level; m.Grown.InsertRange(0, l.Grown.Where(q => m.Grown.Count == 0 || q.Minute < m.Grown[0].Minute)); if (m.First < 0) { m.First = l.First; m.Mark("band"); } m.Mark("book0", "book1");
    }

    // Where the bar's list doesn't answer, each of yours by himself, as FM's own condition cell in a match asks for him
    private static void OneByOne(Match m, float now, long until)
    {
        m.Ones?.Pump(until); if (m.ByBar || m.Eleven == null || now - m.SidesAt < 4f) return;
        var on = m.Of(m.F.OursHome).Pitch?.Rows; if (on == null || on.Count < 7 || on.Any(q => q.Who == null || q.No <= 0)) return;
        string who = string.Join(" ", on.Select(q => q.No)); if (who == m.Each) return; m.Each = who;
        m.Ones?.End(); var a = m.Ones = new ClubAsk(Part) { Stays = true }; var all = new TypedValue[on.Count]; Note($"FM's bar doesn't say who is on: {on.Count} asked one by one");
        for (int i = 0; i < on.Count; i++)
        {
            int k = i; a.Ask(m.V, "MatchPlayerForPerson", x => { if (x.Get() == null || m.ByBar) return; all[k] = Fm.Rewrap(x); if (all.All(y => y != null)) m.Eleven(all.ToList()); }, false,
                ClubAsk.PlaceOf(null, m.Ours, null, null, null, ("match", m.V), ("person", on[k].Who as TypedValue)));
        }
    }

    // The part that has waited longest for its turn is drawn again, one a frame
    private static void Paint(Page p, Match m, float now)
    {
        bool done = p.View.Pump(p.Shown ? 1.5 : 4);
        if (!p.Built) { if (done) { p.Built = true; Note($"drawn {(now - p.From) * 1000:0} ms after FM opened its page ({p.View.Made} elements)"); } return; }
        if (p.Grid != null) { if (done && p.Shown) Grids(p, m, now); return; }
        if (done && p.Shown)
            foreach (string k in MatchStage.Parts)
            {
                if (!m.New.Contains(k) || now < m.Due.GetValueOrDefault(k)) continue;
                m.New.Remove(k); p.Card?.Mark(); m.Due[k] = now + (k == "advice" ? 0.3f : k == "ground" ? 0 : 1f);
                if (k == "table") Rows(m);
                if (p.View.Renew(MatchStage.Part(m.Stage.F, k, p.W / p.K, p.H / p.K).Zoom(p.K))) break;
            }
    }

    private static void Rows(Match m)
    {
        var l = m.Table.Rows.Where(r => r.Team.Is && r.Place > 0).OrderBy(r => r.Place).ToList();
        if (l.Count < m.Table.Rows.Count || l.Count == 0) return;             // not all of them are in
        static string Whole(double n) => double.IsNaN(n) ? "" : n.ToString("0", Sheet.Inv);
        int Goals(bool home) => m.F.Events.Count(e => e.Home == home && NowTable.Scores(e)); int us = Goals(true), them = Goals(false); string h = m.F.Home.Team.Name, a = m.F.Away.Team.Name;
        if (m.Level == null && us + them == 0 && m.F.Minute is >= 0 and < 5 && l.Find(r => r.Team.Name == h) is { } one && l.Find(r => r.Team.Name == a) is { } two && !double.IsNaN(one.Diff + two.Diff)) m.Level = (one.Diff, two.Diff);
        l = NowTable.Now(l, h, a, m.Level, us, them);
        m.F.Table.Clear(); m.F.Table.AddRange(l); var f = m.Stage.F; f.Table.Clear();
        foreach (var q in l) f.Table.Add(new CompRow { Pos = q.Place, Team = q.Team, Played = Whole(q.Played), Diff = Whole(q.Diff), Points = Whole(q.Points), Zone = q.Zone, Ours = q.Ours, Move = (sbyte)q.Move });
    }

    // FM's own two passing maps and its momentum work their figures out as they are put on them, like everything else: one after the other they are
    // taken off and, two frames later, put on again, while the page is seen and the match has moved on
    private sealed class Renewed { public float Every, At; public long Step = -1; public int Off = -1; public Action Take, Put; }
    // True: one of them is off its figures or has only just been put on them, and isn't to be read
    private static bool Afresh(Page p, Match m, float now)
    {
        if (p.Renew == null)
        {
            p.Renew = new List<Renewed>();
            // (put on again only where that hasn't been done by FM, as it does whenever they come back to the screen)
            foreach (var net in p.Net) if (net != null) p.Renew.Add(new Renewed { Every = 8, Take = net.UnbindFromDataInternal, Put = () => { if (net.panel != null && net.m_bindings == null) net.BindToDataInternal(); } });
            if (p.Mom is { } mom && Fm.B?.TryCast<BindingSubsystem>() is { } b)
                p.Renew.Add(new Renewed { Every = 4, Take = () => mom.UnbindChartData(b), Put = () => { if (mom.panel != null && !mom.m_matchMomentumDatasetKey.IsValid()) mom.BindChartData(b, BindingUtils.GetViewKey(mom)); } });
            if (p.Xg is { } xg && Fm.B?.TryCast<BindingSubsystem>() is { } c)
                p.Renew.Add(new Renewed { Every = 6, Take = () => xg.UnbindChartData(c), Put = () => { if (xg.panel != null && !xg.m_xgDatasetKey.IsValid()) xg.BindChartData(c, BindingUtils.GetViewKey(xg)); } });
            foreach (var r in p.Renew) r.At = now + 2;
        }
        if (p.Renew.Find(r => r.Off >= 0) is { } off) { if (Beat.Count >= off.Off + MatchBeat.Gap) { off.Off = -1; off.Put(); p.SettledAt = now + 0.35f; } return true; }
        if (now < p.SettledAt) return true;
        if (!p.Shown && !Flanked(p)) return false;
        var due = p.Renew.Where(r => r.Step != m.Step && now >= r.At).OrderBy(r => r.At).FirstOrDefault(); if (due == null) return false;
        due.Step = m.Step; due.At = now + due.Every; due.Off = Beat.Count; due.Take(); return true;
    }

    // ---- what is read off FM's own elements ------------------------------------------------------------------------------------------------------------------------

    private static int _tops;
    private static void Momentum(Page p, Match m)
    {
        var list = p.Mom?.m_matchMomentumData; var a = list?._items; int n = list?._size ?? 0;
        if (a == null || n == 0) return;
        var f = m.F; n = Math.Min(n, a.Length); var at = new int[n]; for (int i = 0; i < n; i++) at[i] = a[i]._MatchTime_k__BackingField; var when = NowRule.Stretches(at); int most = n; while (most > 0 && f.Minute >= 0 && when[most - 1] > f.Minute) most--;
        bool other = f.Momentum.Count != most;
        for (int i = 0; i < most && i < a.Length && !other; i++) other = Math.Abs(a[i].MomentumValue - f.Momentum[i]) > 0.004f;
        if (!other) return;
        // what FM gives, to see why its earlier stretches change (0.21.2)
        if (_tops++ < 60 && (most != f.Momentum.Count || _tops < 6)) Out.Line($"{Part}: on top at {f.Minute}': {string.Join(" ", Enumerable.Range(0, n).Select(i => $"{at[i]}:{a[i].MomentumValue:0.00}{(a[i]._HomeGoals_k__BackingField > 0 ? "h" : "")}{(a[i]._AwayGoals_k__BackingField > 0 ? "a" : "")}"))}");
        f.MomentumAt = when; f.Momentum.Clear(); for (int i = 0; i < most && i < a.Length; i++) { float v = a[i].MomentumValue; f.Momentum.Add(float.IsNaN(v) ? 0 : v); }
        m.Mark("band");
    }

    private static readonly int[] _was = { -2, -2 };

    private static int _heaps;
    // Where each stood and to whom he passed. FM moves them all the time: drawn anew when something is really another, at most every 20 s, and as play is stopped
    private static void Passing(Page p, Match m, int i, float now)
    {
        var e = p.Net[i]; var pts = e?.m_playerDataPoints; var s = m.S[i]; var d = m.F.Of(i == 0);
        if (pts == null || d.Men.Count == 0 || now - s.NetAt < (d.Net == null ? 1f : m.Playing ? 12f : 2f)) return;
        int n = Math.Min(pts.Length, 11); if (!Owners(m, s, pts, n, now)) return;
        s.NetAt = now; var o = e.m_outline; if (o.width < 10 || o.height < 10 || float.IsNaN(o.width)) return;
        var net = new NowNet(); var at = new int[n]; var from = new List<IReadOnlyList<(int To, float Scale)>>(); ulong sum = 17;
        for (int k = 0; k < n; k++)
        {
            at[k] = -1; var q = pts[k]; if (q?.DataRef == null || q.VisualElement == null) continue;
            var pos = q.VisualElement.GetPosition(); float x = (pos.x - o.x) / o.width, y = (pos.y - o.y) / o.height; if (float.IsNaN(x + y)) continue;
            var man = d.Men.Concat(d.Rest).FirstOrDefault(x => x.No == s.Own[k].No); if (man == null) continue;
            at[k] = net.Men.Count; net.Men.Add(new NowNode { No = man.No, P = man.P, Name = man.Says, X = Math.Clamp(x, 0, 1), Y = Math.Clamp(y, 0, 1) });
        }
        // FM makes its map anew at a break, and has its players in the corner until it has laid it out (0.46.1: their numbers in a heap at the top left for 3 s as half-time began).
        // What was drawn stays, and it is asked again in a moment
        if (net.Men.Count >= 5 && !NowRule.Placed(net.Men)) { s.NetAt = now - (d.Net == null ? 1f : m.Playing ? 12f : 2f) + 0.3f; if (_heaps++ < 6) Note($"passing map {i} at {m.Clock}: FM hasn't placed its players yet"); return; }
        // attack to the right, whichever way FM drew it: the goalkeeper stands at the left
        NowRule.Lie(net.Men, net.Men.FindIndex(q => d.Men.Find(x => x.No == q.No) is { } g && Spots.Line(g.Pos).Row == 0), e.m_orientation == FM.UI.PitchDrawing.PitchOrientation.Vertical);
        foreach (var q in net.Men) { sum = sum * 31 + (ulong)q.No; sum = sum * 31 + (ulong)(q.X * 60); sum = sum * 31 + (ulong)(q.Y * 60); }
        int seen = net.Men.Count > 0 ? net.Men.Count : pts[0]?.DataRef == null ? 0 : -1;
        if (seen != _was[i] && _notes < 38)
        {
            _was[i] = seen; var q = pts[0];
            Note($"passing map {i} at {m.Clock}: {net.Men.Count} of {n} players known, outline {o.x:0},{o.y:0} {o.width:0}x{o.height:0}, {e.m_orientation}, the first at {q?.VisualElement?.GetPosition()} (FM: {q?.Position})" + (net.Men.Count > 0 || q?.DataRef == null ? "" : ", with " + Within(q.DataRef)));
        }
        // FM fills its map one by one, and anew each time it is asked: what it has only part of doesn't take the place of the whole (0.22.0: five of eleven at both breaks)
        if (net.Men.Count < 5 || net.Men.Count < Math.Min(d.Net?.Men.Count ?? 0, d.Men.Count)) return;
        for (int k = 0; k < n; k++)
        {
            if (at[k] < 0) continue;
            var to = new List<(int, float)>(); foreach (var (r, scale) in LastMatch.PassesOf(pts[k])) if (r >= 0 && r < n && at[r] >= 0) { to.Add((at[r], scale)); sum = sum * 31 + (ulong)(at[r] * 8 + LastMatchPlan.Level(scale)); }
            from.Add(to);
        }
        if (sum == s.NetSum && d.Net != null) return;
        s.NetSum = sum; net.From = from; net.Links = LastMatchPlan.Merge(from, true); net.Most = NowRule.Most(from);
        double all = d.Men.Max(x => x.V[NowRule.PassOf]); foreach (var q in net.Men) if (all > 0 && d.Men.Find(x => x.No == q.No) is { } man && man.V[NowRule.PassOf] >= 0) q.Big = 0.88f + 0.4f * (float)(man.V[NowRule.PassOf] / all);
        d.Net = net; m.Mark("pitch");
    }

    // Whose place each is, asked once for each of FM's records of them. False: not known yet. FM's own shirts on the map ask their record for
    // "PlayerMatchData.SquadNumber"; so does this (0.20 looked for a "Player" in the record itself, which hasn't got one, and knew nobody)
    private static uint _data;
    private static bool Owners(Match m, SideOf s, Il2CppReferenceArray<FMPassMapPanel.PlayerDataPoint> pts, int n, float now)
    {
        bool same = s.Own?.Length == n; for (int i = 0; same && i < n; i++) same = s.Own[i].At == (pts[i]?.DataRef?.Pointer ?? IntPtr.Zero);
        if (!same) { s.Own = new (IntPtr, int, float)[n]; for (int i = 0; i < n; i++) s.Own[i] = (pts[i]?.DataRef?.Pointer ?? IntPtr.Zero, -1, -1); }
        // FM fills a record in its own time: one that didn't say yet whose it is, is looked at again each time (0.22.0 looked once: 3 to 8 of eleven were known for most
        // of a half), and a man FM hasn't named for a while is asked for afresh
        if (!same || !s.OwnWait && Array.Exists(s.Own, x => NowRule.AskWho(x.At != IntPtr.Zero, x.No, x.Asked, now)))
        {
            bool anew = !same || s.Owners == null || Array.Exists(s.Own, x => x.Asked >= 0 && NowRule.AskWho(true, x.No, x.Asked, now));
            if (anew) { s.Owners?.End(); s.Owners = new ClubAsk(Part) { Stays = true }; for (int i = 0; i < n; i++) s.Own[i].Asked = -1; }
            var a = s.Owners; var own = s.Own; s.OwnAt = now; s.OwnWait = true;
            for (int i = 0; i < n; i++)
            {
                int k = i; var r = pts[i]?.DataRef; if (r == null || own[k].No > 0 || own[k].Asked >= 0) continue;
                foreach (var kv in r)
                {
                    if (_data == 0 && Fm.PropName(kv.Key) == "PlayerMatchData") _data = kv.Key;
                    if (_data != 0 && kv.Key == _data && Fm.Rewrap(kv.Value) is { } v) { own[k].Asked = now; a.Num(v, "SquadNumber", x => own[k].No = (int)x, true, s.At); }
                }
            }
        }
        s.Owners.Pump(Stopwatch.GetTimestamp() + Stopwatch.Frequency / 2000);
        if (!s.Owners.AllIn && now - s.OwnAt <= 1f) return false; s.OwnWait = false; return true;
    }
    // For the log: what FM's own of a place holds
    private static string Within(Record r) { var l = new List<string>(); try { foreach (var kv in r) l.Add($"{Fm.PropName(kv.Key)} = {Fm.Cls(kv.Value?.Get())}"); } catch (Exception e) { l.Add(Hover.FirstLine(e.Message)); } return l.Count == 0 ? "nothing" : string.Join(", ", l.Take(8)); }

    private static void Dugout(Page p, Match m)
    {
        if (p.Dug == null) return;
        var f = m.F; string tip = "", does = ""; bool has = On(p.Dug, "RemoveDugoutEvent"), can = has && On(p.Dug, "DoItDugoutEvent"), back = On(p.Dug, "PreviousDugoutEvent"), on = On(p.Dug, "NextDugoutEvent");
        if (has) { var item = First(p.Dug, e => e.TryCast<DynamicItem>() != null); if (item != null) (tip, does, _) = NowRule.Tip(Words(item)); }
        if (has && tip == "") return;                                         // FM is changing it
        if (_put is { } put) { if (tip == put.Tip && has && Time.realtimeSinceStartup - put.At < 2) return; _put = null; }
        int of = has && m.Tips > 1 ? m.Tips : 1, at = m.TipAt >= 0 && m.TipAt < of ? m.TipAt + 1 : 1; var d = m.Stage.F; if (m.Coming != null && m.By.AllIn) { m.Advisers = m.Coming; m.Coming = null; }
        var who = NowRule.Whose(tip, m.Advisers) ?? _nobody; bool? sure = has ? IsSet(m, tip) : false; if (sure is not { } set) return;      // a moment, with what stood there: not "Do it" first and "Already set" after
        if (tip == d.Advice && does == d.Does && who.Name == d.Adviser.Name && at == d.AdviceAt && of == d.AdviceOf && has == f.TipHas && can == f.TipCan && back == f.TipBack && on == f.TipOn && set == f.TipSet) return;
        (d.Advice, d.Does, d.Adviser, d.AdviceAt, d.AdviceOf, f.TipHas, f.TipCan, f.TipBack, f.TipOn, f.TipSet) = (tip, does, who, at, of, has, can, back, on, set); m.Mark("advice");
    }
    private static readonly Named _nobody = new();
    private static (string Tip, float At)? _put;                              // the piece of advice that was just taken or put away
    private static VisualElement First(VisualElement e, Func<VisualElement, bool> of, int deep = 0)
    {
        if (e == null || deep > 24) return null;
        if (of(e)) return e;
        for (int i = 0; i < e.hierarchy.childCount; i++) if (First(e.hierarchy[i], of, deep + 1) is { } hit) return hit;
        return null;
    }
    private static SIButton Button(VisualElement dug, string name) => First(dug?.Q(name, (string)null), e => e.TryCast<SIButton>() != null)?.TryCast<SIButton>();
    private static bool On(VisualElement dug, string name) => Button(dug, name) is { } b && b.enabledInHierarchy && Displayed(b, dug);
    private static bool Displayed(VisualElement e, VisualElement top) { for (var x = e; x != null && x.Pointer != top.Pointer; x = x.hierarchy.parent) if (x.resolvedStyle.display == DisplayStyle.None) return false; return true; }

    // The words FM shows of one event, each with the name of its element; "PersonIcon": somebody says it
    private static List<(string Name, string Text)> Words(VisualElement item)
    {
        var l = new List<(string, string)>();
        void Walk(VisualElement e, int deep)
        {
            if (deep > 24 || e.resolvedStyle.display == DisplayStyle.None) return;
            if (e.name == "PersonIcon") { l.Add((e.name, "")); return; }
            if (e.TryCast<TextElement>() is { } t) { string s = NowRule.Plain(t.text); if (s.Length > 0) l.Add((e.name ?? "", s)); }
            for (int i = 0; i < e.hierarchy.childCount; i++) Walk(e.hierarchy[i], deep + 1);
        }
        Walk(item, 0);
        return l;
    }

    // ---- heat maps -----------------------------------------------------------------------------------------------------------------------------------------------

    private static void Listed(Match m, SideOf s, List<TypedValue> l)
    {
        if (Same(l, s.Heat.Men)) return;                                      // FM says it again as the match goes on
        s.Heat.Men = l; s.Heat.No.Clear(); s.Heat.Who?.End(); var a = s.Heat.Who = new ClubAsk(Part) { Stays = true };
        for (int i = 0; i < l.Count; i++) { int k = i; a.Ask(l[i], "Player", v => s.Heat.No[k] = ClubAsk.Record(Fm.Rewrap(v)).No, false, s.At); }
    }

    // Looked at every frame: the first maps of a page and those of a match that stands still come one man every other frame (Last Match reads its 29 that way in half
    // a second), later ones while play goes on one man a third of a second, which is what the first took too up to 0.23.0
    private static void Heat(Match m, float now)
    {
        if (now < m.HeatAt) return;
        int minute = m.F.Minute; if (minute < 2 || !m.Past && !Watched && _b is not { Shown: true }) return;
        // a phase that is being looked at comes first
        for (int k = 0; k < 4; k++)
        {
            int i = k & 1; var s = m.S[i]; var h = s.Heat; if (h.Men == null) continue;
            if (k < 2) { var g = m.Stage.F.Grid; if (g.Wide[i] != "heat" || g.Phase[i] == 0 || h.Rounds == 0) continue; var of = s.Phases[g.Phase[i]]; of.Men = h.Men; of.Way = h.Way; h = of; if (minute - h.DoneAt < 0) h.DoneAt = -100; }
            if (h.Next < 0)
            {
                if (h.Way > 2 || minute - h.DoneAt < (m.Playing ? HeatEvery : HeatPaused)) continue;
                h.Plan = new TeamHeatPlan(); h.Next = h.Came = 0; h.Got = true; h.Grids = new(); h.Began = now; h.Took = 0;
            }
            if (!h.Got && now - h.SentAt < Slow) return;                      // on its way: one at a time, the other side after this one
            h.One?.End(); h.One = null;
            if (h.Next >= h.Men.Count || h.Came == 0 && h.Next >= 4) { if (h.Mode > 0) Phased(m, i, h); else Heated(m, i); continue; }
            bool first = h.Rounds == 0 || !m.Playing || h.Mode == 0 && m.F.Of(i == 0).Heat.Pic == null; m.HeatAt = now + (first ? 0.03f : 0.35f);
            long from = Stopwatch.GetTimestamp(); Send(m, s, h, i == 0, h.Next++, now); h.Took = Math.Max(h.Took, (Stopwatch.GetTimestamp() - from) * 1000.0 / Stopwatch.Frequency); return;
        }
    }

    private static void Send(Match m, SideOf s, HeatRead h, bool home, int k, float now)
    {
        h.Got = false; h.SentAt = now; var a = h.One = new ClubAsk(Part) { Stays = true };
        void Of(TypedValue who)
        {
            // a finished match is a fixture to FM and never a match: asked as its own page asks (TeamHeat)
            var at = m.Past ? ClubAsk.PlaceOf(null, m.Ours ?? s.Team, null, null, null, ("fixture", m.V), ("ishometeam", V(home)), ("person", who), ("possessionmode", V(h.Mode))) : ClubAsk.PlaceOf(null, s.Team, null, null, null, ("match", m.V), ("fixture", m.V), ("ishometeam", V(home)), ("person", who), ("possessionmode", V(h.Mode)));
            a.Ask(m.V, (home ? "HomeHeatMap" : "AwayHeatMap") + ".SubjectTeamPlayerData", v =>
            {
                if (h.Got) return;
                long from = Stopwatch.GetTimestamp();
                var grid = TeamHeat.Read(v, out int across, out int along); if (grid == null) return;
                h.Got = true; h.Came++; bool mine = s.Heat.No.TryGetValue(k, out int rec) && rec >= 0; if (mine) h.Grids[rec] = grid; h.Plan.Add(grid, across, along, mine ? Keeps(m.F.Of(home), rec) : null);
                h.Most = Math.Max(h.Most, (Stopwatch.GetTimestamp() - from) * 1000.0 / Stopwatch.Frequency);
            }, false, at);
        }
        // as FM's own list of players for its heat map gives them; should nothing come of that, the player himself
        if (h.Way == 0) Of(h.Men[k]); else a.Ask(h.Men[k], h.Way == 1 ? "Player" : "Player.Person", v => Of(Fm.Rewrap(v)), false, s.At);
        a.Pump(Stopwatch.GetTimestamp()); a.Pump(Stopwatch.GetTimestamp());
    }

    // Is he the goalkeeper? Null: not one of those known
    private static bool? Keeps(NowSide d, int rec) => (d.Men.Find(x => x.Rec == rec) ?? d.Rest.Find(x => x.Rec == rec)) is { Pos: > 0 } man ? Spots.Line(man.Pos).Row == 0 : null;

    // The maps of one phase have come
    private static void Phased(Match m, int i, HeatRead h)
    {
        var d = m.F.Of(i == 0); var p = new NowPhase { Round = d.Heat.Phases[h.Mode].Round + 1 }; h.Next = -1; h.Rounds++; h.DoneAt = m.F.Minute; h.Plan.Turn = d.Heat.Turned; string which = MatchWide.Phases[h.Mode];
        p.Lying = h.Came > 0 ? h.Plan.Lying() : null; float off = NowRule.Apart(p.Lying, d.Heat.Phases[0].Lying);
        // the same map again is FM's of the whole match: it doesn't tell the phases apart
        if (p.Lying == null || off < 0.03f) { p.Lying = null; p.None = true; } else p.Grids = Numbered(d, h.Grids);
        if (h.Rounds <= 2) Note($"heat maps, {which}: {h.Came} of {h.Men.Count} of the {(i == 0 ? "home" : "away")} side's, {off * 100:0}% apart from the whole match's, {(Time.realtimeSinceStartup - h.Began) * 1000:0} ms");
        if (p.None && d.Heat.Phases[h.Mode].Lying != null) return; d.Heat.Phases[h.Mode] = p; m.Mark("pitch"); if (_p?.Grid is { } g) Wider(g, i);
    }
    private static Dictionary<int, float[]> Numbered(NowSide d, Dictionary<int, float[]> grids) { var to = new Dictionary<int, float[]>(); foreach (var (rec, g) in grids) if ((d.Men.Find(x => x.Rec == rec) ?? d.Rest.Find(x => x.Rec == rec)) is { } man) to[man.No] = g; return to; }

    private static void Heated(Match m, int i)
    {
        var h = m.S[i].Heat; var d = m.F.Of(i == 0); h.Next = -1; h.Rounds++;
        if (h.Came == 0)
        {
            h.Way++; h.DoneAt = m.F.Minute - (int)HeatEvery;
            if (h.Way <= 2) return;
            Note($"heat maps: FM has none for the {(i == 0 ? "home" : "away")} side in the {m.F.Minute}th minute"); if (d.Heat.Pic == null) { d.Heat.None = true; m.Mark("pitch"); if (_p?.Grid is { } g) Wider(g, i); }
            return;
        }
        h.DoneAt = m.F.Minute; if (h.Rounds <= 2) Note($"heat maps: {h.Came} of {h.Men.Count} of the {(i == 0 ? "home" : "away")} side's ({h.Plan.Across}x{h.Plan.Along}{(h.Plan.Turned ? ", turned round" : "")}, asked by {(h.Way == 0 ? "the list" : h.Way == 1 ? "player" : "person")}, at most {h.Most:0.0} ms for one, {h.Took:0.0} with FM's part, {(Time.realtimeSinceStartup - h.Began) * 1000:0} ms for all)");
        Coloured(m, i == 0);
    }

    // The maps in the club's colour; also when that has come later. Drawn on another thread (a team's is 0.4 million dots), put on the page by this one
    private static void Coloured(Match m, bool home)
    {
        var h = m.Of(home).Heat; var d = m.F.Of(home); if (h.Plan == null || h.Next >= 0 || h.Came == 0 || h.Plan.Lying() is not { } all) return;
        uint c = MatchNowPlan.Mark(m.F, home); int across = h.Plan.Across, along = h.Plan.Along; string key = $"heat{(home ? 0 : 1)}-{h.Rounds}-{c:X6}";
        d.Heat.None = false; d.Heat.Thirds = NowRule.Thirds(h.Plan); d.Heat.Across = across; d.Heat.Along = along; d.Heat.Turned = h.Plan.Turned; d.Heat.Round = h.Rounds;
        d.Heat.Grids.Clear(); d.Heat.Old.UnionWith(d.Heat.Pics.Keys); d.Heat.Ink = c;      // a man's own map stays on his page till the newer one is drawn
        foreach (var (no, g) in Numbered(d, h.Grids)) d.Heat.Grids[no] = g; d.Heat.Phases[0] = new NowPhase { Grids = new(d.Heat.Grids), Lying = all, Round = Math.Max(h.Rounds, d.Heat.Phases[0].Round + 1) };
        m.Work.Add((System.Threading.Tasks.Task.Run(() => MatchNowPlan.Picture(all, across, along, c, home, key)), q => { d.Heat.Pic = q; m.Mark("pitch"); }));
        if (GridOn) { m.Work.Add((System.Threading.Tasks.Task.Run(() => MatchNowPlan.Picture(all, across, along, c, true, key + "r")), q => { d.Heat.Right = q; m.Mark("pitch"); })); }
    }

    // One man's map, as his card opens and as there is a newer one
    private static void Drawn(Match m, NowMan man)
    {
        var heat = m.F.Of(man.Home).Heat; if (heat.Pics.ContainsKey(man.No) && !heat.Old.Contains(man.No) || !heat.Grids.ContainsKey(man.No)) return;
        heat.Old.Remove(man.No); heat.Pics.TryAdd(man.No, null); int round = heat.Round; uint c = heat.Ink; var one = MatchNowPlan.Lying(heat, man); int across = heat.Across, along = heat.Along; string key = $"man{man.Id}-{round}-{c:X6}"; bool home = man.Home;
        m.Work.Add((System.Threading.Tasks.Task.Run(() => MatchNowPlan.Picture(one, across, along, c, home, key)), q => { if (heat.Round == round && heat.Ink == c) { heat.Pics[man.No] = q; m.Stage.Version++; } }));
    }

    // What was made beside the game's thread
    private static void Made(Match m)
    {
        for (int i = m.Work.Count - 1; i >= 0; i--)
        {
            var (task, done) = m.Work[i]; if (!task.IsCompleted) continue;
            m.Work.RemoveAt(i); if (task.IsFaulted) Note("a heat map: " + Hover.FirstLine(task.Exception?.InnerException?.Message ?? "")); else if (task.Result != null) done(task.Result);
        }
    }

    // ---- what is pressed ---------------------------------------------------------------------------------------------------------------------------------------------

    private static void Clicked(Page p, string what)
    {
        if (_m == null || _p != p || p.Grid != null && Chosen(p, _m, what)) return;
        switch (what)
        {
            case "tip:do": Press(p, "DoItDugoutEvent"); break; case "tip:off": Press(p, "RemoveDugoutEvent"); break;
            case "tip:back": Press(p, "PreviousDugoutEvent"); break; case "tip:next": Press(p, "NextDugoutEvent"); break;
            default:
                if (what.StartsWith("view:", StringComparison.Ordinal)) { _view = _m.Stage.F.View = what[5..]; _m.Due.Remove("pitch"); _m.Mark("pitch"); Pitched(p); }
                else if (what.StartsWith("man:", StringComparison.Ordinal)) Open(p, what); else Card(p).Press(what);
                break;
        }
    }

    // FM's own button of the dugout, out of sight under ours
    private static void Press(Page p, string name)
    {
        if (p.Dug == null || !On(p.Dug, name) || Button(p.Dug, name) is not { } b) { Note($"{name} can't be pressed now"); _m.F.TipHas = _m.F.TipCan = false; _m.Mark("advice"); p.NextRead = 0; return; }
        b.SimulateButtonClick(false); p.NextRead = Time.realtimeSinceStartup + 0.1f; _m.Due.Remove("advice");
        // which of how many it is now, with the match standing still too (0.21.7: always "3 of 3")
        float now = Time.realtimeSinceStartup; _m.StirTill = Math.Max(_m.StirTill, now + 1.5f); _m.StirAt = now + 0.05f;
        // FM takes up to a second to bring the next one. The buttons go with the press and come back with it: in 0.22.0 "Do it" stood lit meanwhile, and pressed
        // a second time it did nothing
        if (name is "DoItDugoutEvent" or "RemoveDugoutEvent") { _put = (_m.Stage.F.Advice, now); _m.F.TipHas = _m.F.TipCan = _m.F.TipSet = false; _m.Mark("advice"); }
    }

    // ---- the report of a break (MatchBreak) ---------------------------------------------------------------------------------------------------------------------------

    // FM has closed the page of the match by then. What only FM's own elements can say stands beside its report (matchdata.py, #OlrBreak) and is read off them the
    // same way; the chances added up are asked for there alone. fm: FM's report, which has a momentum and a chart of its own where ours are missing
    private static Page _b;
    internal static void Behind(VisualElement panel, VisualElement fm, Match m, float now, bool shown)
    {
        if (_b == null || _b.Panel.Pointer != panel.Pointer)
        {
            _b = new Page { Panel = panel, From = now }; m.Step++; m.Hurry(); m.FreshTill = Math.Max(m.FreshTill, now + 8); foreach (var s in m.S) s.Heat.DoneAt = Math.Min(s.Heat.DoneAt, m.F.Minute - (int)HeatEvery);
        }
        var p = _b; p.Shown = shown; Heat(m, now); Maps(m);
        if (p.Fm?.panel == null && now >= p.NextFind)
        {
            p.NextFind = now + 0.25f; p.Fm = panel.Q("OlrBreak", (string)null); p.Renew = null; if (p.Fm == null && now - p.From < 1.5f) return;
            for (int i = 0; i < 2; i++) p.Net[i] = p.Fm?.Q($"OlrNowPass{i}", (string)null)?.TryCast<FMPassMapPanel>();
            p.Dug = p.Fm?.Q("OlrNowDugout", (string)null); p.Mom = p.Fm?.Q("OlrNowMomentum", (string)null)?.TryCast<FMMatchMomentumChart>(); p.Xg = p.Fm?.Q("OlrNowXg", (string)null)?.TryCast<FMXGMatchStoryChart>();
            bool own = p.Fm != null; if (!own) { p.Fm = fm; p.Mom = First(fm, e => e.TryCast<FMMatchMomentumChart>() != null)?.TryCast<FMMatchMomentumChart>(); p.Xg = First(fm, e => e.TryCast<FMXGMatchStoryChart>() != null)?.TryCast<FMXGMatchStoryChart>(); }
            Out.Line($"{Part}: a break: {(own ? "our own part" : "FM's report")} is there after {(now - p.From) * 1000:0} ms (passing {(p.Net[0] != null && p.Net[1] != null ? "yes" : "no")}, momentum {(p.Mom != null ? "yes" : "no")}, chances {(p.Xg != null ? "yes" : "no")}, dugout {(p.Dug != null ? "yes" : "no")})");
        }
        if (p.Fm?.panel == null || Afresh(p, m, now) || now < p.NextRead) return;
        p.NextRead = now + 0.35f; Momentum(p, m); for (int i = 0; i < 2; i++) Passing(p, m, i, now); Dugout(p, m); Chances(p, m);
    }
    internal static void Forget(VisualElement panel) { if (_b != null && (panel == null || _b.Panel.Pointer == panel.Pointer)) _b = null; }
    // The dugout on Tactics: FM's buttons of it are on the match page, which stays under Tactics
    internal static void Answer(string what) { if (_p is { } p && _m != null) Clicked(p, what); else Note("no page of the match to answer the dugout on"); }
    internal static void Tip(string what) { if (_b is { } p && _m != null) Press(p, what switch { "do" => "DoItDugoutEvent", "off" => "RemoveDugoutEvent", "back" => "PreviousDugoutEvent", _ => "NextDugoutEvent" }); }

    // What has come since for a page that isn't the match page: its own parts by name. The book of the two sides stays where it is
    internal static void News(Match m, HashSet<string> into)
    {
        foreach (string k in MatchStage.Parts.Concat(MoreParts)) if (m.New.Remove(k)) { into.Add(k); if (k == "table") Rows(m); if (_p?.Grid is { } g) g.Take(k); }
    }

    private static int _charts;
    private static void Chances(Page p, Match m)
    {
        if (p.Xg == null) return;
        var home = LastMatch.Series(p.Xg.HomeChartData); var away = LastMatch.Series(p.Xg.AwayChartData); if (home.Count + away.Count == 0) return;
        float wide = p.Xg.m_maxXAxisValue, high = p.Xg.m_maxYAxisValue; var l = BreakRule.Chances(home, away, wide, high, BreakRule.Scored(m.F), m.F.Minute);
        if (l.Count == 0 || l.SequenceEqual(m.Chances)) return;
        if (_charts++ < 6) Out.Line($"{Part}: chances: {home.Count} and {away.Count} points of FM's, {wide:0.#} wide and {high:0.##} high, the last at {l[^1].Minute:0.#}': {l[^1].Home:0.00} and {l[^1].Away:0.00} (the teams' figures: {m.F.Home.S[0]:0.00} and {m.F.Away.S[0]:0.00})");
        m.Chances.Clear(); m.Chances.AddRange(l); m.ChancesAt++;
    }

    // Tactics or a page like it is on the screen, over this one: it asks for the same
    internal static bool Over(Match m, string open, float now) { _others = Beat.Count; return More(m, open, true, now); }

    // The rest of everybody's figures: who stands out, who is to be watched, what a man's card sets his against, and how he is. True: something new has come
    private static bool More(Match m, string open, bool all, float now)
    {
        var man = open.StartsWith("man:", StringComparison.Ordinal) ? m.F.Man(open[4..]) : null; if (man != null) Drawn(m, man);
        if (man == null && !all) { m.More?.End(); m.More = null; return false; }
        var of = (man?.Id ?? "", (object)m.S[0].Pitch?.Rows, (object)m.S[1].Pitch?.Rows, (object)m.S[0].Squad?.Rows, (object)m.S[1].Squad?.Rows);
        if (m.More == null || of != m.MoreOf && now > m.MoreAt + 2)
        {
            m.More?.End(); m.MoreOf = of; m.MoreAt = now; m.MoreHeard = 0; var u = m.More = new Pulse(Part, "every player's other figures", man == null ? 6f : 4f, m.At) { Quick = false };
            if (man != null && m.Of(man.Home).Squad?.Rows.Find(q => q.No == man.No)?.Row is TypedValue his)
            {
                u.Text(his, "Performance", x => { if (x.Length is > 1 and < 40) man.Doing = NowRule.Plain(x); });
                u.Text(his, "BodyLanguage.InteractionBodyLanguageString", x => man.Mood = NowRule.Plain(x)); u.Num(his, "BodyLanguage.InteractionBodyLanguageLevel", n => man.MoodLevel = (int)n);
            }
            foreach (bool home in man == null || man.Home ? new[] { true, false } : new[] { false, true })
                foreach (var q in m.Of(home).Pitch?.Rows ?? new())
                    if (q.No > 0 && q.Row is TypedValue row && m.F.Of(home).Men.Find(x => x.No == q.No) is { } one)
                        for (int i = NowRule.Row; i < NowRule.Count; i++) { int k = i; if (GridOn ? !MatchGrid.Wants(m.Stage.F.Grid, k) : k >= NowRule.Sprint) continue; u.Num(row, NowRule.Paths[k], n => one.V[k] = n, m.Of(home).At); }
        }
        m.More.Tick(now, Idle.ForPage(1.5), m, true);
        if (m.More.Version == m.MoreHeard) return false;
        m.MoreHeard = m.More.Version; return true;
    }
}
