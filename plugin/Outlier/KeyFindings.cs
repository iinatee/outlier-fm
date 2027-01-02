using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using FM.UI;
using Il2CppInterop.Runtime;
using SI.Bindable.Charts;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// The Data Hub's Key Findings tab, rebuilt to mock-up v2 (datahub/datahub-mockup-v2.png).
//
// FM still builds and binds its own tiles; they stay in place but invisible, and the plugin
// reads what FM put in them (the chart records, tile titles, verdict chips and summaries).
// Over them sits Outlier's own screen: one team pizza (attacking + defending), a summary
// column, and a row of finding panels (pizza, bars or scatter). Nothing here writes game data.
internal static class KeyFindings
{
    private const string GridName = "ScalableBindableGridLayoutElement_KeyFindings";
    private const string RootName = "olr-keyfindings";

    private static VisualElement _grid, _pending, _root, _content, _head, _sv, _next2;
    private static string _sig;
    // 0.7.88 (16:9 check 2, dump c2kf): hidden labels the screen measures its texts on (player names, the team tables'
    // names), so each part gets the width its texts need at any screen width (KfFit); and what the last build gave up
    private static Label _rulerName, _rulerStat;
    private static int _measured, _estimated;
    private static string _layoutNote = "";
    // 0.7.63 (B59: "keyfindings" 63 ms in one frame): the screen is built a slice a frame (at most ~3.5 ms of work a
    // frame on the first build, 2.5 on a rebuild), always out of sight: a first build under its header at opacity 0,
    // faded in (0.15 s) when complete; a rebuild beside the old content (display none) and swapped in when complete.
    // The screen never shows half of it.
    private static IEnumerator<bool> _steps;
    private static double _stepMs = 2.5;
    private static bool _scatterLogged, _tilesDumped;
    private static int _stable;
    private static float _next;
    // 0.7.86 (L1): when Key Findings last came into view (-1: not timing), for the build's log line; and the inputs of the
    // last look (a change looks again at once)
    // 0.7.86: when Key Findings came into view (until a build answers it, or the looks settle with none), and the view-on
    // time of the build that answers it (logged with "built")
    private static float _shownAt = -1f, _buildShownAt = -1f;
    private static int _seenSquad = -1, _seenLens = -1;
    private static int _notes;
    private static readonly List<object> Keep = new();

    // ---- colours (docs/identity.md, mock-up v2) -----------------------------
    // The one way a colour of Outlier's gets on screen: as the theme in use has it (Theme)
    internal static Color Hex(uint rgb, float a = 1f) => Plain(Theme.Map(rgb), a);
    internal static Color Plain(uint rgb, float a = 1f) => new(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, a);
    internal static uint Rgb(Color c) => (uint)((int)(c.r * 255f + 0.5f) << 16 | (int)(c.g * 255f + 0.5f) << 8 | (int)(c.b * 255f + 0.5f));
    // A colour kept since it was made, as it is now: another theme or another look may have come since
    internal static Color Live(Color c) { uint was = Rgb(c), now = Theme.Live(Scale.Live(was)); return now == was ? c : Plain(now, c.a); }
    // The one ground of the whole Data Hub (owner 25 Dec 2026 on 0.35: "Can the data hub have a fixed background throughout so that all graphs are cleanly
    // visible"): the sheets' --olr-deep, which chrome.uss puts under every tab there, whatever the page background and the club tint are set to
    internal static Color Ground => Hex(Olr.Deep);
    internal static Color Deep => Hex(Olr.Well); internal static Color Base => Hex(Olr.Tile); internal static Color Raised => Hex(Olr.Bar); internal static Color Line => Hex(Olr.Rule); internal static Color LineStrong => Hex(Olr.Edge);
    internal static Color RowLine => Hex(Olr.Bar);   // between rows: just enough to follow one across
    internal static Color Divide => Hex(Olr.Lifted);    // between the parts of a screen that stand side by side
    internal static Color Text => Hex(Olr.Text); internal static Color Soft => Hex(Olr.Soft); internal static Color Muted => Hex(Olr.Mute);
    internal static Color Track => Hex(Olr.Rule); internal static Color Pop => Hex(0xFF5FAE); internal static Color Dot => Hex(Olr.Mute);

    // ---- model --------------------------------------------------------------
    internal sealed class Stat
    {
        public string Name, Short;
        public bool Neg;
        public float Subj, Comp, Min, Max;
        // 0.7.84: League = Comp, Min and Max are the clubs' own (their median, worst and best: ClubScale, or
        // a scatter's own dots) and Rank of N is ours among them. Otherwise they are FM's chart figures: its comparison
        // figure and its chart scale, which is not the league's best and worst (0.7.83 run: shots "League best 15.9" with
        // ours at 25.5).
        public bool League;
        public int Rank, N;
        // The scale is set once, for all of a pizza's measures together (ClubScale.Put), before it is drawn (owner 25 Dec 2026, of two slices that
        // changed: "Why do these graphs change?"). Scope: the competition and period it shows, for the place among the clubs a pizza left on FM's range has in its tips
        public string Scope;
        // 0.7.84 (review): FM's record gave no chart range, so Min and Max are Outlier's stand-in (0 to a quarter above
        // the larger of the value and the average): never called FM's chart range
        public bool OwnScale;
        public bool OwnAvg;   // the same for what it is compared with: FM gave none, so Comp is the value itself
        // Whose figures these are among: their median (then Comp is it, drawn as a dotted line), mean and quarters. Null: FM's range, for which FM says a
        // mean alone (Comp): it is said, never drawn as if it were the median
        public Guards.Mids? All;
        // A club's figure on Outlier's scale (ClubScaleRule.Score), 0 to 1: the median is always the half
        public float? Club;
        // One player's figure on Outlier's scale (PeerScaleRule): its percentile among the players of the position in the league.
        // Peers says who they are; Pct null with Peers: too few of them have it, so it has no slice
        public int? Pct;
        public string Peers;
        public bool Better => Neg ? Subj < Comp : Subj > Comp;      // than the median
        public bool Unranked => Peers != null && Pct == null;
        public float T => Peers != null ? (Pct ?? 0) / 100f : Club ?? Scale(Subj);
        public float TC => Peers != null || Club != null ? 0.5f : Scale(Comp);
        public (float Low, float High) Quarters => Peers != null || Club != null ? (0.25f, 0.75f) : (float.NaN, float.NaN);
        private float Scale(float v)
        {
            float lo = Min, hi = Max;
            if (lo > hi) (lo, hi) = (hi, lo);
            float t = hi - lo > 1e-6f ? Mathf.Clamp01((v - lo) / (hi - lo)) : 0.5f;
            return Neg ? 1f - t : t;
        }
    }

    internal sealed class Scatter
    {
        public readonly List<SPt> Points = new();
        public Vector2 XR, YR;
        public float XM, YM;
        public string XLabel = "", YLabel = "";
        public bool One;            // a player's own page: the one marked is that player, of whatever club (ManPage)
    }

    // One scatter point: values, ours or not, and the names FM's point record leads to (asked once, cached).
    internal sealed class SPt
    {
        public Vector2 V;
        public bool Own;
        public int At;              // its place in FM's list
        public PointNames<(SI.Bindable.Bindings.Key Key, SI.Bindable.Bindings.ValueChangedCallback Cb)>.Who Who;
        public string Player => Who?.Player;
        public string Team => Who?.Team;
        public string Name => !string.IsNullOrEmpty(Player) ? Player : Team;
    }

    private static readonly PointNames<(SI.Bindable.Bindings.Key Key, SI.Bindable.Bindings.ValueChangedCallback Cb)> PtNames = new(3000, 1500, Fm.Release);

    // Who a point's record is of: FM's own references to the player and the club in it, compared as FM compares them.
    private sealed class PointId
    {
        public Il2CppSystem.Object Player, Team;
        public int Hash;
        public override int GetHashCode() => Hash;
        public override bool Equals(object o) => o is PointId q && q.Hash == Hash && Same(Player, q.Player) && Same(Team, q.Team);
        private static bool Same(Il2CppSystem.Object a, Il2CppSystem.Object b) => a == null || b == null ? a == null && b == null : a.Pointer == b.Pointer || a.Equals(b);
    }

    private static uint _idData, _idPlayer, _idTeam;   // FM's numbers for the record's parts, found in the first record
    private static int _idTries;

    private static uint PartOf(SI.Core.Record rec, string name)
    {
        foreach (var kv in rec) if (Fm.PropName(kv.Key) == name) return kv.Key;
        return 0;
    }

    private static Il2CppSystem.Object Part(SI.Core.Record rec, uint id) => id != 0 && rec.TryGetValue(id, out var v) ? v?.Get() : null;

    private static PointId IdOf(SI.Bindable.DynamicReference r)
    {
        try
        {
            // a record is {ScatterChartData={GraphPointX, GraphPointY, Team, Player}}
            if (_idData == 0 || _idPlayer == 0 || _idTeam == 0)
            {
                if (_idTries++ > 200) return null;
                if (_idData == 0) _idData = PartOf(r, "ScatterChartData");
                var first = Part(r, _idData)?.TryCast<SI.Core.Record>();
                if (first != null)
                {
                    if (_idPlayer == 0) _idPlayer = PartOf(first, "Player");
                    if (_idTeam == 0) _idTeam = PartOf(first, "Team");
                }
            }
            var data = Part(r, _idData)?.TryCast<SI.Core.Record>();
            if (data == null) return null;
            var id = new PointId { Player = Part(data, _idPlayer), Team = Part(data, _idTeam) };
            if (id.Player == null && id.Team == null) return null;
            id.Hash = unchecked((id.Player?.GetHashCode() ?? 0) * 31 + (id.Team?.GetHashCode() ?? 0));
            return id;
        }
        catch (Exception e) { if (_idNotes++ < 3) Out.Line("names: who a dot is of could not be read: " + Settings.FirstLine(e.Message)); return null; }
    }
    private static int _idNotes;
    private static int _namesFor = -1, _namesAsked, _nameNotes;

    private static float _namePokeAt;
    private static void PokeNames()
    {
        float now = Time.realtimeSinceStartup;
        if (now - _namePokeAt < 0.4f) return;   // names arrive in bursts: one look again per burst
        _namePokeAt = now;
        Poke();
    }

    // The point's names: asked for when FM's record of it is first seen (PointNames).
    private static PointNames<(SI.Bindable.Bindings.Key Key, SI.Bindable.Bindings.ValueChangedCallback Cb)>.Who AskNames(SI.Bindable.DynamicReference r, bool mine)
    {
        // the league read anew (a day played, a season turned): players may have moved club, so names are asked for again
        if (_namesFor != League.Reads) { _namesFor = League.Reads; PtNames.Forget(); }
        var who = PtNames.Of(r.Pointer, r, out bool isNew, () => IdOf(r));
        if ((_namesAsked + PtNames.Shared) % 1000 == 999 && _nameNotes++ < 12) Out.Line($"names: {_namesAsked} dots' names asked for, {PtNames.Shared} of players already known");
        if (!isNew)
        {
            if (mine && !string.IsNullOrEmpty(who.Team) && !ClubTint.Knows(who.Team)) ClubTint.Learn(who.Team, Fm.AsTyped(r));   // once a club; first seen as another's dot
            return who;
        }
        _namesAsked++;
        try
        {
            var tv = Fm.AsTyped(r);
            PtNames.Asked(who, Fm.Request(tv, "Player.Name", v =>
            {
                string n = Fm.Text(v?.AsString() ?? "");
                if (string.IsNullOrWhiteSpace(n)) return;
                who.Player = n;
                PlayerIcon.Known(n, r);
                PokeNames();
            }));
            PtNames.Asked(who, Fm.Request(tv, "Team.Name", v =>
            {
                string n = Fm.Text(v?.AsString() ?? "");
                if (string.IsNullOrWhiteSpace(n)) return;
                who.Team = n;
                if (mine) ClubTint.Learn(n, tv);
                PokeNames();
            }));
        }
        catch { }
        return who;
    }

    private sealed class Finding
    {
        public string Title = "", Chip = "", Summary = "", Competition = "";
        public readonly List<Stat> Stats = new();
        public Scatter Scatter;
        // 0.7.85: the tile's other shown texts (as FM has them), for a line FM drew without its usual class (Harvest)
        public List<string> Texts;
        public string Who = "", Raw = "";      // whose pizza it is, once known (Ranked)
        public string Called = "";             // the same, also where his pizza can't be put on our scale: the panel always says whose it is (the owner's "?" on 0.35.0)
        public VisualElement Chart;            // FM's, which knows whose it is (FindingMen)
        public bool Waits;                     // the league or the squad is still being read: its panel says so until the pizza can stand on our scale
    }

    private sealed class Model
    {
        public string Overall = "", OverallChip = "", Competition = "";
        public Finding General, Attacking, Defending;
        public readonly List<Finding> Others = new();
        public string Sig;
    }

    // ---- hooks ----------------------------------------------------------------

    // Called for every FM spider chart as it draws: finds the Key Findings grid it sits in.
    public static void Notice(VisualElement chart)
    {
        try
        {
            Census.Seen(chart);
            Expand.NoticeChart(chart);
            var e = chart;
            for (int i = 0; i < 60 && e != null; i++, e = e.hierarchy.parent)
            {
                if (e.name == RootName || e.name == "olr-expand") return;
                if (e.name == GridName)
                {
                    if (_grid == null || _grid.Pointer != e.Pointer) _pending = e;
                    Expand.NoticeSwitch(e.hierarchy.parent);
                    return;
                }
                if (e.name == "DataHubTabsContent") { Expand.NoticeSwitch(e); return; }
            }
        }
        catch { }
    }

    public static void Tick(float now)
    {
        try { TickScatters(); } catch (Exception e) { Note("keyfindings: scatter: " + e.Message); }
        try
        {
            if (_pending != null)
            {
                var g = _pending;
                _pending = null;
                Mount(g);
            }
            if (_grid == null) return;
            if (_grid.panel == null || _host == null || _host.panel == null) { Unmount("Key Findings left the screen"); return; }
            // 0.7.81 (read every frame while the Data Hub is open: two resolved styles, then every FM tile's visibility while
            // Key Findings shows, each a new wrapper): looked at again only once something on screen has changed since the
            // last look (the panel's version counts every style, layout and hierarchy change, this look's own included)
            uint v = Ui.Ver(_grid);
            bool still = v != 0 && v == _lookVer;
            bool on = _lookOn;
            if (!still)
            {
                on = Displayed(_grid, _host);
                _root.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
                if (on) Enforce(now);
                // 0.7.86 (0.7.85 run, L1: the clubs' figures came 3-5 s after coming back from Team Analytics): shown
                // again, FM's tiles are read at once and then every half second until they settle, as on a first visit.
                // The slow look (every 5 s once settled) is never carried over from before the tab was left.
                if (on && !_lookOn) { _ranks = null; _waitFrom = -1f; _waitOver = false; FindingMen.Shown(); _next = 0f; _stable = 0; _shownAt = now; if (_steps != null) _buildShownAt = now; }
                else if (!on) { _shownAt = -1f; _buildShownAt = -1f; }
                _lookOn = on;
                _lookVer = Ui.Ver(_grid);   // after this look's own changes
            }
            if (!on) return;
            if (_steps != null) RunSteps();
            TickPin(); KeyOf(); if (_area != null && _areaFaults < 3) try { _area.Tick(); } catch (Exception e) { if (++_areaFaults <= 3) Note($"keyfindings: the squad by area: {e.Message} {ClubPage.Where(e)}"); }
            // 0.7.86: what the screen is built from besides FM's tiles changed (our squad read, the measures lens): look now, not at the next slow look
            if (Squad.Version != _seenSquad || League.LensVersion != _seenLens) _next = 0f;
            if (_ranks == false && !_waitOver) League.Want();       // the read of the league, and of your squad after it, goes quicker for it
            if (_ranks == false && !_waitOver && (CanRank || now - _waitFrom > WaitCap)) { _next = 0f; if (CanRank) _ranks = null; else _waitOver = true; }   // what a panel waited for is there, or won't be
            if (now < _next || now < _holdTill) return;
            // FM fills its tiles over the first second or so; once the data stops changing, look far less often.
            _next = now + (_stable >= 2 ? 5f : 0.5f);
            Squad.Relens();
            _seenSquad = Squad.Version; _seenLens = League.LensVersion;
            // the league's clubs are still being read: what is on show stays, and the first look waits for them, so that every slice is right from its first frame
            if (ClubScale.Hold(null, now) | FindingMen.Hold(now)) { _next = now + 0.05f; return; }
            var m = Harvest();
            if (FindingMen.Asking || _unlisted && FindingMen.Again(now)) { _ranks = null; _next = now + 0.05f; return; }
            // 0.7.86 (L1): FM's tiles not drawn yet (none of them could be read): look again in half a second, not 5 s
            if (m == null) { _next = now + 0.5f; return; }
            m.Sig += "|squad" + Squad.Version + "|lens" + League.LensVersion + "|view" + (FindingsAsPizza ? 1 : 0);
            // 0.7.88: and the width it has (16-unit steps): each part is laid out for it (KfFit)
            m.Sig += "|w" + WidthStep();
            // settled with no build: coming into view needed none, and a later build is not timed from it
            if (m.Sig == _sig) { if (++_stable >= 2) _shownAt = -1f; return; }
            _stable = 0;
            _sig = m.Sig;
            StartBuild(m);
        }
        catch (Exception e) { Note("keyfindings: " + e.GetType().Name + ": " + Hover.FirstLine(e.Message)); }   // 0.7.78: one line, not the stack
    }

    // Our screen is not put inside FM's grid (FM lays out the grid's children itself) or inside the
    // tab switch (it picks tabs by child index). It sits beside the switch, in the switch's parent,
    // pinned over the switch's rectangle, and shows only while the Key Findings tab is the one displayed.
    private static VisualElement _switch, _host;
    private static uint _lookVer;   // 0.7.81: the panel's version after the last look at whether Key Findings shows (0: look)
    private static bool _lookOn;

    private static void Mount(VisualElement grid)
    {
        if (_grid != null) Unmount("new grid");
        var sw = grid.hierarchy.parent;
        var host = sw?.hierarchy.parent;
        if (host == null) { Note("keyfindings: grid has no parent to sit in"); return; }
        _grid = grid; _switch = sw; _host = host;
        _lookVer = 0; _lookOn = false;
        Census.Seen(host);
        _sig = null; _stable = 0; _scatterLogged = false;
        _next = 0;
        _asked = false;   // 0.7.78 (code sweep 18 Dec): our team asked again on each visit (first asked at the title screen, or another save's)
        // A new grid (FM rebuilds the Data Hub when you come back to it) must be pinned afresh,
        // even when the switch rectangle is the same as last time.
        _lastRect = default;
        _root = new VisualElement { name = RootName };
        var s = _root.style;
        s.position = Position.Absolute;
        s.backgroundColor = Ground;
        s.overflow = Overflow.Hidden;
        // The owner 21:14: the key (competition, colour bands) holds at the top while the findings scroll.
        _head = Row(_root);
        _head.style.flexShrink = 0;
        _head.style.justifyContent = Justify.SpaceBetween;
        _head.style.alignItems = Align.Center;
        _head.style.height = 34;
        _head.style.paddingLeft = 8; _head.style.paddingRight = 8;
        _head.style.marginBottom = 8;
        _head.style.backgroundColor = Base;
        _head.style.borderBottomWidth = 1; _head.style.borderBottomColor = Line;
        var sv = new ScrollView(ScrollViewMode.Vertical);
        _sv = sv;
        sv.style.flexGrow = 1;
        sv.verticalScrollerVisibility = ScrollerVisibility.Hidden;
        sv.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
        _root.Add(sv);
        _content = new VisualElement();
        _content.style.paddingLeft = 4; _content.style.paddingRight = RightPad; _content.style.paddingBottom = 24;
        sv.Add(_content);
        _rulerName = Ruler(13.5f, true);
        _rulerStat = Ruler(13f, false);
        _host.hierarchy.Add(_root);
        Fade.Reveal(_root, 0.16f);
        Out.Line($"keyfindings: Outlier screen mounted over #{_switch.name} ({_switch.GetType().Name}) in #{_host.name} ({_host.GetType().Name}); FM's {_grid.hierarchy.childCount} Key Findings tiles hidden under it");
    }

    private static void Unmount(string why)
    {
        try
        {
            if (_grid != null)
            {
                for (int i = 0; i < _grid.hierarchy.childCount; i++)
                {
                    var c = _grid.hierarchy[i];
                    if (c != null) c.style.visibility = new StyleEnum<Visibility>(StyleKeyword.Null);
                }
                _grid.style.opacity = new StyleFloat(StyleKeyword.Null);
            }
            _root?.RemoveFromHierarchy();
        }
        catch { }
        Out.Line("keyfindings: unmounted (" + why + ")");
        _grid = _root = _content = _switch = _host = _head = _sv = _next2 = null;
        _headOf = null; _headIn = IntPtr.Zero;
        _rulerName = _rulerStat = null;
        _pin = _pinNext = null; StatGraph.End(); AreaGone();
        _steps = null;
        _sig = null;
    }

    private static Rect _lastRect;
    private static float _repinAt;

    // At 16:9 the page ends at the screen's edge
    private static float RightPad => RailFold.On ? 14f : 4f;
    // 0.7.88: the width the screen's content has: inside the content's padding as laid out (dump c2kf: 1,671.3 at 16:9,
    // its 4 + 4 drawn as 4.4 + 4.4), else the width it is pinned to less that padding (0: not pinned yet; the build then
    // lays out as at 21:9, and the look after pinning builds again for the width)
    private static float ContentW()
    {
        float w = float.NaN;
        try { if (_content != null && _content.panel != null) w = _content.contentRect.width; } catch { }
        if (!float.IsNaN(w) && w >= 100f) return w;
        w = _lastRect.width;
        if (float.IsNaN(w) || w < 100f) w = _root != null ? _root.layout.width : float.NaN;
        return float.IsNaN(w) || w < 100f ? 0f : w - 4f - RightPad;
    }

    // The width the screen is pinned to, in 16-unit steps, for the look's signature (steady: the content's own width
    // comes a frame later)
    private static int WidthStep()
    {
        float w = _lastRect.width;
        return float.IsNaN(w) || w < 100f ? 0 : Mathf.RoundToInt(w / 16f);
    }

    // A hidden label in the screen's own font, to measure texts on (Youth's rulers; ready once UI Toolkit has styled it).
    private static Label Ruler(float size, bool bold)
    {
        var l = Lbl(_root, "", size, Text, bold);
        l.style.position = Position.Absolute;
        l.style.left = 0; l.style.top = 0;
        l.style.visibility = Visibility.Hidden;
        l.style.whiteSpace = WhiteSpace.NoWrap;
        return l;
    }

    // Whether a ruler can measure: on the screen and styled (laid out once)
    private static bool Ready(Label ruler)
    {
        try { return ruler != null && ruler.panel != null && !float.IsNaN(ruler.layout.width); }
        catch { return false; }
    }

    // A text's width in the screen's font, measured on a ruler once it is styled (a bold one measures with the regular
    // face: 6% more, as MatchUp's titles), else estimated (PizzaLabels.TextW, which runs wide).
    private static float TextNeed(Label ruler, string s, float size, bool bold) => TextNeed(ruler, Ready(ruler), s, size, bold);

    // 0.7.88 (review): with the ruler's readiness looked at once for a list of texts
    private static float TextNeed(Label ruler, bool ready, string s, float size, bool bold)
    {
        if (string.IsNullOrEmpty(s)) return 0f;
        if (ready)
        {
            try
            {
                float w = ruler.MeasureTextSize(s, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x;
                if (!float.IsNaN(w) && !float.IsInfinity(w) && w > 0f) { _measured++; return Mathf.Ceil(w * (bold ? 1.06f : 1f) + 1f); }
            }
            catch { }
        }
        _estimated++;
        return PizzaLabels.TextW(s, size);
    }

    private static void Enforce(float now)
    {
        if (_headOf != null && (HubHeader.Words?.Pointer ?? IntPtr.Zero) != _headIn) Head(_headOf);      // the head's line has come, or gone
        int n = _grid.hierarchy.childCount;
        for (int i = 0; i < n; i++)
        {
            var c = _grid.hierarchy[i];
            if (c != null && c.style.visibility.value != Visibility.Hidden) c.style.visibility = Visibility.Hidden;
        }
        // FM's scatter draws its dots with their own visibility, so the grid is also made fully transparent.
        if (_grid.style.opacity.value != 0f) _grid.style.opacity = 0f;
        if (_root.hierarchy.parent == null) _host.hierarchy.Add(_root);
        if (_host.hierarchy.IndexOf(_root) != _host.hierarchy.childCount - 1) _root.BringToFront();
        // Pin to the switch's rectangle, in the host's coordinates.
        var r = _switch.layout;
        if (float.IsNaN(r.width) || r.width < 10 || float.IsNaN(r.height) || r.height < 10) return;
        // Re-pin when the switch moves or resizes, and also when our screen's own size has drifted from it.
        var mine = _root.layout;
        bool drift = float.IsNaN(mine.width) || Mathf.Abs(mine.width - r.width) > 1f || Mathf.Abs(mine.height - r.height) > 1f;
        if (r != _lastRect || (drift && now >= _repinAt))
        {
            _repinAt = now + 0.25f;
            // 0.7.88 (reviews): a new width is laid out for within a tenth of a second, not at the next slow look (5 s once
            // settled); a width that keeps changing (a window being resized) looks at most ten times a second
            int step = WidthStep();
            _lastRect = r;
            if (WidthStep() != step) _next = Mathf.Min(_next, now + 0.1f);
            var s = _root.style;
            s.left = r.x; s.top = r.y; s.width = r.width; s.height = r.height;
            if (_notes < 50) Note($"keyfindings: pinned to {r}");
        }
    }

    // ---- reading FM's tiles --------------------------------------------------

    private static IEnumerable<VisualElement> Walk(VisualElement e, int depth = 0)
    {
        if (e == null || depth > 80) yield break;
        yield return e;
        int n = e.hierarchy.childCount;
        for (int i = 0; i < n; i++)
        {
            var c = e.hierarchy[i];
            if (c == null || c.name == RootName) continue;
            foreach (var d in Walk(c, depth + 1)) yield return d;
        }
    }

    private static string TextOf(VisualElement e)
    {
        var t = e?.TryCast<TextElement>();
        return t == null ? null : Fm.Text(t.text ?? "");
    }

    private static bool Under(VisualElement e, VisualElement top, string name)
    {
        for (var a = e?.hierarchy.parent; a != null && a.Pointer != top.Pointer; a = a.hierarchy.parent)
            if (a.name == name) return true;
        return false;
    }

    private static bool Displayed(VisualElement e, VisualElement top)
    {
        for (var a = e; a != null && a.Pointer != top.Pointer; a = a.hierarchy.parent)
            if (a.resolvedStyle.display == DisplayStyle.None) return false;
        return true;
    }

    private static VisualElement Tile(VisualElement chart)
    {
        for (var a = chart.hierarchy.parent; a != null && a.Pointer != _grid.Pointer; a = a.hierarchy.parent)
            if (a.name == "layout-tile-base-container") return a;
        return null;
    }

    private static Model Harvest()
    {
        var m = new Model();
        var seen = new HashSet<IntPtr>();
        var sig = new StringBuilder();
        var found = new List<Finding>();
        foreach (var e in Walk(_grid))
        {
            if (e.name == "PerformanceSummary") { m.Overall = Clean(TextOf(e)); continue; }
            var spider = e.TryCast<FMSpiderChart>();
            var scatter = spider == null ? e.TryCast<FMScatterChart>() : null;
            if (spider == null && scatter == null) continue;
            if (!Displayed(e, _grid)) continue;
            var tile = Tile(e);
            if (tile == null || !seen.Add(tile.Pointer)) continue;

            var f = new Finding();
            foreach (var t in Walk(tile))
            {
                string tn = t.name;   // code review (0.7.85): read once (each read is a call into the game and a new string)
                if (tn == "title-text" && f.Title == "") f.Title = Clean(TextOf(t));
                else if (tn == "Label" && f.Chip == "" && Under(t, tile, "HasPerformanceValue") && Displayed(t, tile)) f.Chip = Chip(TextOf(t));
                else if (tn == "text" && f.Summary == "" && !Under(t, tile, "empty-content") && Displayed(t, tile)) f.Summary = Clean(TextOf(t));
                else if (f.Competition == "" && (t.ClassListContains("tifo-h") || tn == "Title")) f.Competition = Clean(TextOf(t));
                else if (tn == "CtrlAxis" && scatter != null)
                {
                    f.Scatter ??= new Scatter();
                    string txt = Clean(TextOf(t));
                    if (t.ClassListContains("olr-scatter-axis--x")) f.Scatter.XLabel = txt;
                    else if (t.ClassListContains("olr-scatter-axis--y")) f.Scatter.YLabel = txt;
                    else if (f.Scatter.YLabel == "") f.Scatter.YLabel = txt;
                    else f.Scatter.XLabel = txt;
                }
                else if (spider != null && string.IsNullOrEmpty(tn) && (f.Texts == null || f.Texts.Count < 12))
                {
                    // 0.7.85: an unnamed text of a team tile, kept in case it is the tile's line (see below). (Second review:
                    // the cast stays first: it fails without a call into the game, a class test makes one with a string.)
                    var te = t.TryCast<TextElement>();
                    string s = te == null ? null : Clean(TextOf(t));
                    if (!string.IsNullOrEmpty(s) && Displayed(t, tile)) (f.Texts ??= new()).Add(s);
                }
            }

            if (spider != null && !ReadSpider(spider, f)) continue;
            f.Chart = spider;
            if (scatter != null && !ReadScatter(scatter, f)) continue;

            string key = f.Title.Trim().ToLowerInvariant();
            if (key == "general performance") m.General = f;
            else if (key == "team attacking") m.Attacking = f;
            else if (key == "team defending")
            {
                m.Defending = f;
                if (f.Summary == "" && !_tilesDumped)
                {
                    _tilesDumped = true;
                    var sb = new StringBuilder("keyfindings: Team Defending has no summary text; its text elements:");
                    foreach (var t in Walk(tile))
                    {
                        var te = t.TryCast<TextElement>();
                        if (te == null) continue;
                        string s = Clean(Fm.Text(te.text ?? ""));
                        sb.Append($"\n    #{t.name} shown {Displayed(t, tile)} empty-content {Under(t, tile, "empty-content")}: {(s.Length > 90 ? s.Substring(0, 90) : s)}");
                    }
                    Out.Line(sb.ToString());
                }
            }
            else m.Others.Add(f);
            if (m.Competition == "" && f.Competition != "") m.Competition = f.Competition;
            found.Add(f);
        }

        // 0.7.84: the three team tiles know their league, for our place in it (not the findings: those are groups of our players).
        // 0.7.85 (0.7.84 run): after every tile is read, so a tile whose line FM drew without its usual class (Team
        // Defending's: an unnamed text, no .tifo-h) can take the line another team tile shows, but only when that same
        // line is one of its own texts (each tile has its own competition and period; none is assumed).
        string line = "";
        foreach (var t in new[] { m.General, m.Attacking, m.Defending })
            if (t != null && t.Competition != "") { line = t.Competition; break; }
        foreach (var t in new[] { m.General, m.Attacking, m.Defending })
        {
            if (t == null) continue;
            if (t.Competition == "" && line != "" && t.Texts != null)
                foreach (var s in t.Texts)
                    if (LeagueFigures.Norm(s) == LeagueFigures.Norm(line)) { t.Competition = s; break; }
            ForClubs(t.Stats, t.Competition);
        }
        // Outlier's own scale, for the three together; the words with them, since FM's compare with FM's average
        if (ClubScale.Put(m.General?.Stats, m.Attacking?.Stats, m.Defending?.Stats))
        {
            foreach (var t in new[] { m.Attacking, m.Defending, m.General }) if (t != null) (t.Chip, t.Summary) = InWords(t.Stats);
            // Overall is about the figures shown on this page, attacking and defending together: FM's own general graph has only eight of them ("7 of 8 measures"
            // beside sixteen, the owner 25 Dec 2026 on 0.34: "Are we sure all of these statistics & analysis are accurate")
            var shown = new List<Stat>(); foreach (var t in new[] { m.Attacking, m.Defending }) if (t != null) shown.AddRange(t.Stats);
            if (shown.Count > 0) (m.OverallChip, m.Overall) = InWords(shown);
        }

        if (found.Count > 0) _ranks ??= CanRank;
        if (_ranks == false && _waitFrom < 0f) _waitFrom = Time.realtimeSinceStartup;
        _unlisted = false;
        foreach (var f in m.Others) if (f.Scatter == null) Ranked(f);

        foreach (var f in found)
        {
            sig.Append(f.Called).Append(f.Who).Append(f.Waits ? "?" : "").Append(f.Title).Append('|').Append(f.Chip).Append('|').Append(f.Summary.Length);
            foreach (var s in f.Stats)
            {
                sig.Append('|').Append(s.Subj.ToString("R")).Append(s.Comp.ToString("R"));
                if (s.League) sig.Append('L').Append(s.Rank).Append('/').Append(s.N).Append('/').Append(s.Min.ToString("R")).Append('/').Append(s.Max.ToString("R"));
            }
            if (f.Scatter != null) sig.Append("|sc").Append(f.Scatter.Points.Count).Append('n').Append(f.Scatter.Points.Count(q => !string.IsNullOrEmpty(q.Name)));
        }
        if (m.Attacking == null && m.Defending == null && m.Others.Count == 0) return null;
        sig.Append("|o").Append(m.OverallChip).Append(m.Overall);
        m.Sig = sig.ToString();
        return m;
    }

    // A finding's pizza is one player's, on FM's chart range: put on Outlier's own scale, the percentile among our league's players of the same part of the team (GroupPeers), all of
    // its slices or none. As FM gave it where the league or the squad is not read yet, or whose it is can't be told
    private static readonly HashSet<string> _whose = new();
    private const float WaitCap = 40f;      // the league takes 10 to 16 s after a save is loaded; past this FM's own graph is better than none
    private static float _waitFrom = -1f; private static bool _waitOver;
    private static bool CanRank => Squad.Players.Count > 0 && League.Ready && !FindingMen.Busy;
    private static bool? _ranks;       // are the league and the squad read? Settled as Key Findings comes into view, so that nothing changes over while it is looked at
    private static bool _unlisted;     // a pizza was not in the list of the page's findings as it was read (FindingMen)
    private static void Ranked(Finding f)
    {
        if (f.Stats.Count < 3) return;
        if (_ranks == false) { f.Waits = !_waitOver; return; }
        var men = Squad.Players; string said = " " + f.Summary + " ";
        bool Named(int i) => men[i].Name is { Length: > 3 } n && said.Contains(n, StringComparison.OrdinalIgnoreCase);
        var near = FindingMen.Near(f.Chart, _grid, f.Stats[0].Subj); if (near == null && FindingMen.Asking) return;       // drawn once the tiles have answered (Tick)
        var listed = near ?? FindingMen.Of(f.Stats.ConvertAll(s => (s.Name, (double)s.Subj))); if (listed == null) _unlisted = true;
        int at = listed is { Name: not "" } l ? men.FindIndex(p => p.Raw == l.Raw) is >= 0 and var him ? him : men.FindIndex(p => p.Name == l.Name) : -1; bool byList = at >= 0;
        if (at < 0) at = PeerScaleRule.Told(men.Count, Named);
        f.Called = at >= 0 ? men[at].Name : listed?.Name ?? "";
        var who = at < 0 ? null : men[at]; var peers = GroupPeers.Key(who?.Template) is { } part ? GroupPeers.Pool.Rows(part) : null;
        var fms = f.Stats.ConvertAll(s => s.Subj);      // before ours take their place
        var ranked = OnPeers(f.Stats, who?.Values, GroupPeers.Key(who?.Template), GroupPeers.Pool, out var stats, out string swapped);
        bool ok = ranked != null; var on = (ranked ?? stats).ConvertAll(s => s.Pct);
        if (_whose.Count < 24 && _whose.Add(f.Title + (ok ? "+" : "-") + (listed == null) + byList + f.Stats[0].Subj))
            Out.Line($"keyfindings: finding '{f.Title}'{(at < 0 ? listed == null ? ", not in FM's list" : listed.Value.Name == "" ? ", of no player in FM's list" : ", of a player not in the squad" : byList ? near != null ? ", its player from its own tile" : ", its player from FM's list" : ", its player named in its sentence")}: " + (ok ? $"percentiles among {peers.Count} {Guards.Group(GroupPeers.Key(who.Template))}, {on.Count(p => p != null)} of {on.Count} slices" + swapped + (on.Contains(null) ? ", not ranked: " + string.Join(", ", stats.Where((_, i) => on[i] == null).Select(s => $"{s.Short}/{s.Name}")) : "")
                : "stays on FM's range: " + (at < 0 ? "whose it is could not be told" : peers == null ? "no players to compare with" : "too few of its figures are known")) +
                "; " + string.Join(", ", stats.Select((s, i) => s.Short + " " + Num(fms[i]) + (at >= 0 && PeerScaleRule.For(s.Short, s.Name) is { } o ? "/" + Num(PeerScaleRule.Print(s.Short, o.Get(men[at].Values))) : ""))) + (at >= 0 ? " (FM's/ours)" : ""));
        if (!ok) return;
        (f.Who, f.Raw) = (who.Name, who.Raw);
        for (int i = 0; i < ranked.Count; i++) f.Stats[i] = ranked[i];
        f.Chip = InWords(f.Stats.Where(s => !s.Unranked).ToList()).Chip;      // FM's own compares with FM's average
    }

    // One player's pizza on Outlier's own scale: each figure's percentile among the pool's players of the position, or the part of the team (GroupRule), all of its slices or none (null).
    // tried: the figures as they would stand, FM's still; swapped: which stand in for one that can't be ranked. The list handed in stays as it was
    internal static List<Stat> OnPeers(List<Stat> from, float[] values, string pos, PeerPool pool, out List<Stat> tried, out string swapped)
    {
        tried = from; swapped = "";
        var peers = values == null || pos == null ? null : pool?.Rows(pos); if (peers == null) return null;
        // penalties saved % where it can't be ranked: another figure of the keeper's in its place
        var stats = tried = from.ConvertAll(s => PeerScaleRule.Ours(s.Short, s.Name) is { } n ? new Stat { Short = n.Short, Name = n.Name, Subj = s.Subj, Comp = s.Comp } : s);
        for (int i = 0; i < stats.Count; i++)
            if (PeerScaleRule.For(stats[i].Short, stats[i].Name) is { Few: true } few && PeerScaleRule.Place(few, values, peers) == null
                && PeerScaleRule.Instead(stats.ConvertAll(s => (s.Short, s.Name)), values, peers) is { } q)
            { swapped += $", {q.Short} in place of {stats[i].Short}"; stats[i] = new Stat { Short = q.Short, Name = q.Name, Subj = q.Value, Comp = q.Value }; }
        var on = stats.ConvertAll(s => PeerScaleRule.Place(PeerScaleRule.For(s.Short, s.Name), values, peers));
        if (on.Count(p => p != null) < Math.Max(3, stats.Count * 0.6)) return null;
        for (int i = 0; i < on.Count; i++)
        {
            var s = stats[i]; var of = PeerScaleRule.For(s.Short, s.Name);
            s.Peers = $"{Guards.Group(pos)} in {(pool.League == "" ? "the league" : pool.League)} with {League.MinMinutes}+ minutes{(of?.Few == true ? $" and {PeerScaleRule.MinPenalties} or more penalties faced" : "")}";
            s.Pct = on[i]?.Pct; s.Neg = of?.Low ?? s.Neg;
            // ours for FM's, so that the figure, its percentile and the median are of the same games
            float own = of == null ? float.NaN : PeerScaleRule.Print(s.Short, of.Get(values));
            if (!float.IsNaN(own) && !float.IsInfinity(own)) s.Subj = own;
            s.OwnAvg = on[i] == null; s.All = on[i]?.All.With(v => PeerScaleRule.Print(s.Short, (float)v)); s.Comp = s.All is { } all ? (float)all.Mid : s.Subj;
            if (!s.OwnAvg && of != null) s.Peers += of.League ? ", league games" : ", all competitions";
        }
        return stats;
    }

    private static float F(Record r, string name) => (float)(Charts.Field(r, null, name) ?? double.NaN);
    internal static string S(Record r, string name)
    {
        try
        {
            uint id = Charts.Id(name);
            return r != null && r.ContainsKey(id) ? Fm.Text(r[id]?.AsString() ?? "") : "";
        }
        catch { return ""; }
    }

    internal static List<Stat> Stats(FMSpiderChart ch)
    {
        var f = new Finding();
        return ReadSpider(ch, f) ? f.Stats : null;
    }

    private static int _lfDrops;

    // 0.7.84: the clubs' figures dropped when they may no longer be the game's: another save loaded, a match starting or
    // ended, the game moving on (Continue). Team Analytics reads them again.
    internal static void DropLeague(string why)
    {
        ClubFigures.Clear();   // 0.9.0: the same figures kept club by club
        if (why == "Continue" || why.StartsWith("a match")) ClubScale.Stale(); else ClubScale.NewSave();
        FindingMen.NewSave();
        ClubTint.Stale();      // 0.9.4: another save, another club
        int n = LeagueFigures.Count;
        if (n == 0) return;
        LeagueFigures.Clear();
        if (_lfDrops++ < 8) Out.Line($"leaguefigures: {n} measures dropped ({why})");
    }

    // A TEAM pizza's measures, for the competition and period its tile shows (the tile's line, "Eredivisie, This Season"): its tips say our place among the clubs where a
    // Team Analytics scatter has given it. Until 0.33 such a measure also changed over to the league's worst and best, on screen, and only the one or two whose scatter
    // happened to be chosen: one pizza then had two scales. Never a player's or a group's pizza (a midfielders' figure is not a club's)
    internal static void ForClubs(List<Stat> stats, string scope) { if (stats != null) foreach (var s in stats) s.Scope = scope; }

    // Our place among the clubs: the figure's own, or the one read for a team pizza's measure; 0 of 0 where nothing is known
    internal static (int Rank, int N) PlaceOf(Stat s) => s.League ? (s.Rank, s.N) : !string.IsNullOrEmpty(s.Scope) && LeagueFigures.TryGet(s.Scope, s.Name, s.Subj, s.Neg, out var f) ? (f.Rank, f.N) : (0, 0);

    private static bool ReadSpider(FMSpiderChart ch, Finding f)
    {
        var series = ch.m_dataSeriesList;
        if (series == null || series.Count == 0) return false;
        var dps = series[0]?.DataPoints;
        if (dps == null || dps.Count < 3) return false;
        for (int i = 0; i < dps.Count; i++)
        {
            var d = dps[i];
            Record r = null;
            try { r = d._DataRef_k__BackingField?.TryCast<Record>(); } catch { }
            if (r == null) return false;
            var st = new Stat
            {
                Name = S(r, "StatNameLabel"), Short = S(r, "StatNameLabelShort"),
                Subj = F(r, "SubjectStatValue"), Comp = F(r, "ComparisonStatValue"), Min = F(r, "MinStatValue"), Max = F(r, "MaxStatValue"),
                Neg = d.IsNegativeField || F(r, "IsNegativeVariableType") == 1f,
            };
            if (float.IsNaN(st.Subj)) return false;
            if (float.IsNaN(st.Comp)) { st.Comp = st.Subj; st.OwnAvg = true; }
            if (float.IsNaN(st.Min) || float.IsNaN(st.Max)) { st.Min = 0; st.Max = Mathf.Max(st.Subj, st.Comp) * 1.25f + 1e-3f; st.OwnScale = true; }
            f.Stats.Add(st);
        }
        return true;
    }

    private static bool ReadScatter(FMScatterChart ch, Finding f)
    {
        f.Scatter ??= new Scatter();
        bool ok = ReadInto(ch, f.Scatter, out int own);
        if (ok && !_scatterLogged) { _scatterLogged = true; var sc = f.Scatter; Note($"keyfindings: scatter '{f.Title}' {sc.Points.Count} teams, {own} marked as ours, x {sc.XR} mean {sc.XM:0.##}, y {sc.YR} mean {sc.YM:0.##}"); }
        return ok;
    }

    // FM's scatter data (values, ours highlighted, names asked through each point's record) into an Outlier Scatter.
    internal static bool ReadInto(FMScatterChart ch, Scatter sc, out int own)
    {
        own = 0;
        var data = ch.ChartData;
        var pts = data?.DataPoints;
        if (pts == null || pts.Count == 0) return false;
        sc.XR = data.XAxisMinMax; sc.YR = data.YAxisMinMax; sc.XM = data.XAxisMeanValue; sc.YM = data.YAxisMeanValue;
        for (int i = 0; i < pts.Count; i++)
        {
            var p = pts[i];
            if (p == null) continue;
            bool mine = false;
            try { mine = HasClass(p.ChartPoint?.m_element, "scattergraph_simple_geometry_highlighted", 0); } catch { }
            if (mine) own++;
            var pt = new SPt { V = p.Value, Own = mine, At = i };
            try { var r = p.DataRef; if (r != null) pt.Who = AskNames(r, mine); } catch { }
            sc.Points.Add(pt);
        }
        return sc.Points.Count > 0;
    }

    // 0.9.4: the colour a scatter's own points are marked with (ClubTint).
    internal static ClubTint.Tint TintOf(Scatter sc)
    {
        SPt own = null;
        foreach (var p in sc.Points) if (p.Own) { own = p; break; }
        if (own == null) return ClubTint.Ours;
        string team = own.Team;
        return sc.One || string.IsNullOrEmpty(own.Player) ? ClubTint.For(team) : ClubTint.Ours;
    }

    private static bool HasClass(VisualElement e, string cls, int depth)
    {
        if (e == null || depth > 8) return false;
        if (e.ClassListContains(cls)) return true;
        for (int i = 0; i < e.hierarchy.childCount; i++)
            if (HasClass(e.hierarchy[i], cls, depth + 1)) return true;
        return false;
    }

    private static string Clean(string s) => string.IsNullOrWhiteSpace(s) ? "" : string.Join(" ", s.Split((char[])null, StringSplitOptions.RemoveEmptyEntries));

    // "Performing much better than average" -> "Much better than average"
    private static string Chip(string s)
    {
        s = Clean(s);
        if (s.StartsWith("Performing ", StringComparison.OrdinalIgnoreCase)) s = s.Substring(11);
        return s.Length > 0 ? char.ToUpperInvariant(s[0]) + s.Substring(1) : s;
    }

    // ---- names -----------------------------------------------------------------

    private static readonly Dictionary<string, string> Names = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Pass Completion Ratio (%)"] = "Pass %", ["Pas %"] = "Pass %", ["Pass Completion (%)"] = "Pass %",
        ["Fouls Against per Game"] = "Fouls won / game", ["Goals per Game"] = "Goals / game", ["Gl/Gm"] = "Goals / game",
        ["Non Penalty Expected Goals per 90"] = "npxG / 90", ["Np-xG/90"] = "npxG / 90", ["np-xG/90"] = "npxG / 90",
        ["Shots per Game"] = "Shots / game", ["Sh/Gm"] = "Shots / game", ["Shots On Target Ratio (%)"] = "On target %", ["Shot %"] = "On target %",
        // the longest, which ran out of the opened graph (the owner's picture of 27 Dec 2026)
        ["Opposition Expected Set Piece Assists per game"] = "Opp. set piece xA / game", ["Opposition Crosses from Set Pieces per Game"] = "Opp. set piece crosses / game",
        ["Expected Set Piece Assists per game"] = "Set piece xA / game", ["Crosses from Set Pieces per Game"] = "Set piece crosses / game", ["Average Defensive Line Height per game (Yards)"] = "Defensive line (yards)",
        ["Opposition Conversion Rate (%)"] = "Opp. conversion %", ["Opposition Passes Per Defensive Action"] = "PPDA", ["Set piece goals against"] = "Set piece goals conceded",
        ["Final Third Passes Against per game"] = "Opp. F3 passes", ["Final Third Passes For per game"] = "F3 passes",
        ["Dribbles Per Game"] = "Dribbles / game", ["Cross Completion (%)"] = "Cross %",
        ["F 3rd Pas Ag/Gm"] = "Opp. F3 passes", ["Fls/Gm"] = "Fouls / game", ["Conc/Gm"] = "Conceded / game", ["Conceded per Game"] = "Conceded / game",
        ["xGA/Gm"] = "xGA / game", ["Expected Goals Against per Game"] = "xGA / game", ["Cln Sh"] = "Clean sheets", ["Tck %"] = "Tackles won %",
        ["Tackles Won Ratio (%)"] = "Tackles won %", ["OpPPDA"] = "PPDA", ["Psn W/Gm"] = "Poss. won / game",
        ["ShT/90"] = "Shots / 90", ["Asts/90"] = "Assists / 90", ["K Ps/90"] = "Key passes / 90", ["Pr Passes/90"] = "Prog. passes / 90",
        ["Gls/90"] = "Goals / 90", ["OP-xA/90"] = "xA / 90", ["Clr/90"] = "Clearances / 90", ["Hdr W/90"] = "Headers won / 90",
        ["Tck/90"] = "Tackles / 90", ["Int/90"] = "Interceptions / 90", ["Fls/90"] = "Fouls / 90", ["Blk/90"] = "Blocks / 90",
        ["Cln"] = "Clean sheets", ["Drb/90"] = "Dribbles / 90", ["Dribbles/90 Minutes"] = "Dribbles / 90", ["Cr %"] = "Cross %", ["op-xA"] = "xA (open play)", ["Open Play Expected Assists"] = "xA (open play)", ["Conc/90"] = "Conceded / 90", ["xG Conceded/90"] = "xGA / 90", ["Saves/90"] = "Saves / 90",
        ["Sav %"] = "Save %", ["Pens S %"] = "Penalties saved %", ["xGP/90"] = "xG prevented / 90", ["Poss W/90"] = "Poss. won / 90", ["Cln/90"] = "Clean sheets / 90", ["xA/90"] = "xA / 90", ["Ps A/90"] = "Passes / 90", ["Sh Tar %"] = "On target %",
    };

    // Nice name without the "/ game", "/ 90" unit (the tip names the measure in full): pizza labels in small tiles.
    internal static string ShortNice(Stat s) => Nice(s).Replace(" / game", "").Replace(" / 90", "");

    internal static string Nice(Stat s)
    {
        string n = Names.TryGetValue(s.Short ?? "", out var a) ? a : Names.TryGetValue(s.Name ?? "", out var b) ? b : (string.IsNullOrEmpty(s.Short) ? s.Name : s.Short);
        return s.Neg ? n + " ↓" : n;
    }

    // Small per-90 figures need two decimals (0.04 xA is not 0.0).
    internal static string Num(float v) => float.IsNaN(v) ? "-" : Mathf.Abs(v) >= 100 ? v.ToString("0", CultureInfo.InvariantCulture)
        : Mathf.Abs(v) < 1 && v != 0 ? v.ToString("0.00", CultureInfo.InvariantCulture) : v.ToString("0.0", CultureInfo.InvariantCulture);

    // What a team pizza on the league's scale says: FM's verdict and sentences are about FM's own average
    internal static (string Chip, string Summary) InWords(List<Stat> stats)
    {
        var l = Saids(stats);
        return (ClubScaleRule.Verdict(l).Words, ClubScaleRule.Summary(l));
    }
    internal static float Shade(List<Stat> stats) => ClubScaleRule.Shade(ClubScaleRule.Verdict(Saids(stats)).Good);
    private static List<ClubScaleRule.Said> Saids(List<Stat> stats) =>
        stats.ConvertAll(s => new ClubScaleRule.Said(ShortNice(s).Replace(" \u2193", ""), s.T, s.TC, s.Rank, s.N, s.All is { } all && Num(s.Subj) == Num((float)all.Mid)));

    private static readonly (string Key, string Heading)[] Headings =
    {
        ("creativity", "Chance creation"), ("defending", "Duels and positioning"), ("goalkeeping", "Shot stopping and distribution"),
        ("crossing", "Crossing volume and accuracy"), ("attacking", "Goal threat"), ("passing", "Passing and progression"),
        ("pressing", "Pressing"), ("set piece", "Set pieces"), ("aerial", "Aerial duels"), ("possession", "Possession"),
    };

    private static string Heading(Finding f)
    {
        string t = f.Title.ToLowerInvariant();
        foreach (var (k, h) in Headings) if (t.StartsWith(k)) return h;
        return f.Competition.Replace(", ", " \u00b7 ");
    }

    // ---- building the screen -----------------------------------------------------

    private static void StartBuild(Model m)
    {
        // 0.7.86 (review): the view-on time goes with the build that answers it, or with one that replaces it unfinished
        if (_shownAt >= 0f) _buildShownAt = _shownAt;
        else if (_steps == null) _buildShownAt = -1f;
        _shownAt = -1f;
        // a build still running is dropped with its unfinished content
        _steps = null;
        _next2?.RemoveFromHierarchy();
        _next2 = null;
        _stepMs = _content != null && _content.childCount == 0 ? 3.5 : 2.5;
        _steps = Build(m).GetEnumerator();
        _stepNo = 0;
        // 0.7.78 (code sweep 18 Dec): the first step runs on the next frame (Tick), not in the frame that read FM's tiles
    }

    private static int _stepNo, _slowSteps, _failed;
    private static float _holdTill;

    private static void RunSteps()
    {
        long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
        long cap = (long)(System.Diagnostics.Stopwatch.Frequency * _stepMs / 1000.0);
        while (_steps != null)
        {
            bool more;
            long s0 = System.Diagnostics.Stopwatch.GetTimestamp();
            try { more = _steps.MoveNext(); }
            catch (Exception e)
            {
                Note($"keyfindings: build failed: {e.Message} {ClubPage.Where(e)}");
                _steps = null;
                _next2?.RemoveFromHierarchy();
                _next2 = null;
                try { if (_content != null) _content.style.opacity = new StyleFloat(StyleKeyword.Null); } catch { }   // what was built shows
                _sig = null; _failed = Math.Min(_failed + 1, 6); _holdTill = Time.realtimeSinceStartup + (1 << _failed);   // again after 2 seconds, then 4, up to a minute: 0.57.0 tried 53 times
                return;
            }
            // 0.10.7: the 0.10.3 run had one step of 39 ms whose cause its log can't tell
            double ms = (System.Diagnostics.Stopwatch.GetTimestamp() - s0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            _stepNo++;
            if (ms > 12 && _slowSteps++ < 6) Out.Line($"keyfindings: slow build step {_stepNo}: {ms:0.0} ms ({_next2?.childCount ?? -1} parts built)");
            if (!more) { _steps = null; break; }
            if (System.Diagnostics.Stopwatch.GetTimestamp() - t0 > cap) break;
        }
        Perf.PartSince("kf-build", t0);
    }

    private static Model _headOf; private static IntPtr _headIn;

    private static void Head(Model m)
    {
        // Sized to fit the tab on one screen at the owner's 21:9 (about 2260 x 700 UI units), as in mock-up v2.
        _headOf = m;
        var hub = HubHeader.Words;                                          // 0.21: on the Data Hub's own line, beside the colour key
        _headIn = hub?.Pointer ?? IntPtr.Zero;
        _head.Clear();
        _head.style.display = hub == null ? DisplayStyle.Flex : DisplayStyle.None;
        _sv.style.marginTop = hub == null ? 0f : 6f;
        var head = hub ?? _head;
        head.Clear();
        string comp = m.Competition.Replace(", ", " \u00b7 ");
        if (hub != null) Lbl(head, comp, 17, Text, true);                   // the club is named in the bar above
        else Lbl(head, string.IsNullOrEmpty(_team) || comp.StartsWith(_team) ? comp : _team + " \u00b7 " + comp, 14, Soft);
        var legend = Row(head);
        legend.style.alignItems = Align.Center;
        // third review: the team profile's slices only (General's figures are not drawn as scores); the findings row
        // says its own scale under its caption
        var shownStats = new[] { m.Attacking, m.Defending }.Where(f => f?.Stats != null).SelectMany(f => f.Stats);
        var all = legend; var men = Row(all); men.style.alignItems = Align.Center; legend = Row(all); legend.style.alignItems = Align.Center; _keyMen = men; _keyTeam = legend; _keyOf = null;      // the page is about players too: theirs while their list is in view
        Lbl(men, SquadAreaPlan.KeyScore, 12, Soft); var mid = new VisualElement(); mid.style.width = 2; mid.style.height = 10; mid.style.marginLeft = 18; mid.style.marginRight = 7; mid.style.backgroundColor = Soft; men.Add(mid); Lbl(men, "Median", 12, Soft);
        Lbl(men, SquadAreaPlan.KeyFaded, 12, Soft).style.marginLeft = 18; KeyOf();
        string key = KeyFor(shownStats); Lbl(legend, key == LeagueKey ? "Team s" + key[1..] : key, 12, Soft).style.marginRight = 4;
        if (shownStats.Any(s => s.All != null)) { DotKey(legend, 18f); Lbl(legend, "Median", 12, Soft); }
        Lbl(legend, "\u2193 lower is better", 12, Soft).style.marginLeft = 18;
    }

    private static IEnumerable<bool> Build(Model m)
    {
        // First build: straight into the (empty) screen, top first. Rebuild: into new content kept out of sight
        // (display none, but in the panel, so tips and scatter labels register as usual) until it is complete.
        bool live = _content.childCount == 0;
        var content = _content;
        int keepStart = Keep.Count;   // the old content's draw callbacks stay alive until it goes
        if (live)
        {
            Head(m);
            Fade.Cancel(content);
            content.style.opacity = 0f;   // built out of sight, faded in whole at the end
        }
        else
        {
            content = new VisualElement();
            content.style.paddingLeft = 4; content.style.paddingRight = RightPad; content.style.paddingBottom = 24;
            content.style.display = DisplayStyle.None;
            _sv.Add(content);
            _next2 = content;
        }
        yield return true;

        // 0.7.88 (16:9 check 2, dump c2kf): each part laid out for the width the screen has (KfFit; 21:9 as before)
        float cw = ContentW();
        _measured = _estimated = 0;
        var layout = new List<string>();

        // Row 1: team pizza (attacking right, defending left) and the summary.
        var row1 = Row(content);
        // 0.7.88: at least 410 (21:9 as before) and as tall as the summary's texts need: at 16:9 they wrap to more lines,
        // and a fixed 410 made Yoga squeeze the summary's rows until its chips sat over the texts
        row1.style.minHeight = 410;
        var teamStats = new List<Stat>();
        if (m.Attacking != null) teamStats.AddRange(m.Attacking.Stats);
        int split = teamStats.Count;
        if (m.Defending != null) teamStats.AddRange(m.Defending.Stats);

        var left = Panel(row1, "TEAM PROFILE", "Attacking and defending", null);
        left.style.flexGrow = 1.6f;
        Divider(row1, KfFit.RowGap);
        // 0.7.88: the tables' names whole (16:9: 85 units for up to 125): where the 1.6 : 1 split leaves them less, the
        // profile takes the width its pizza and tables need and the value columns narrow; the summary has the rest
        var tcols = KfFit.WideCols;
        if (teamStats.Count >= 3)
        {
            float nameNeed = 0f;
            bool ready = Ready(_rulerStat);
            foreach (var st in teamStats) nameNeed = Mathf.Max(nameNeed, TextNeed(_rulerStat, ready, Nice(st), 13f, false));
            int tables = (split > 0 ? 1 : 0) + (split < teamStats.Count ? 1 : 0);
            float profileW;
            (profileW, tcols) = KfFit.Profile(cw, tables, nameNeed);
            if (profileW > 0f)
            {
                left.style.flexGrow = 0; left.style.flexShrink = 0; left.style.flexBasis = profileW;
                layout.Add($"team profile {profileW:0} wide for names up to {nameNeed:0}");
            }
        }
        if (teamStats.Count >= 3)
        {
            // Pizza with one short name per slice; the figures sit in the tables beside it.
            var inner = Row(left);
            inner.style.flexGrow = 1;
            inner.style.alignItems = Align.Center;
            var canvas = Canvas(inner, 440, 330);
            PizzaWithLabels(canvas, teamStats, new Vector2(220, 165), 112, 120, 0, 11.5f, 0);
            if (teamStats.Any(s => s.All != null))      // beside the wheel itself (owner 27 Dec 2026: "This graph doesn't show median")
            {
                var key = Row(canvas); key.pickingMode = PickingMode.Ignore; key.style.position = Position.Absolute; key.style.left = 0; key.style.bottom = 0; key.style.alignItems = Align.Center;
                DotKey(key, 0f); Lbl(key, "Median", 11.5f, Muted);
            }
            var tables = Row(inner);
            tables.style.flexGrow = 1;
            tables.style.marginLeft = 12;
            tables.style.alignSelf = Align.Center;
            if (split > 0) StatTable(tables, "ATTACKING", teamStats.GetRange(0, split), tcols);
            if (split < teamStats.Count)
            {
                var t2 = StatTable(tables, "DEFENDING", teamStats.GetRange(split, teamStats.Count - split), tcols);
                if (split > 0) t2.style.marginLeft = 14;
            }
        }

        yield return true;
        var right = Panel(row1, "SUMMARY", "", null);
        Section(right, "Overall", m.OverallChip != "" ? m.OverallChip : m.General?.Chip ?? "", m.Overall, true);
        Section(right, "Attacking", m.Attacking?.Chip ?? "", m.Attacking?.Summary ?? "", true);
        Section(right, "Defending", m.Defending?.Chip ?? "", m.Defending?.Summary ?? "", teamStats.Count >= 6);
        // A1214-D10 (Gate A5, the owner 15:02 "target empty space"): the ~90 px under Defending now shows the
        // team's three strongest and three weakest measures by score (0 = league worst, 100 = best).
        if (teamStats.Count >= 6) Extremes(right, teamStats);
        var spacer = new VisualElement(); spacer.style.flexGrow = 1; right.Add(spacer);
        var how = Lbl(right, Explainer(teamStats), 12, Muted);
        how.style.whiteSpace = WhiteSpace.Normal;
        how.style.marginTop = 6;   // 0.7.85 (0.7.84 run): it sat on the Weakest chips once the spacer had no room to give

        yield return true;

        // Row 2: the other findings, as pizzas or bars (owner 13 Dec 20:05: "Can these tables be expressed
        // as charts too"; both kept, switched here), or FM's scatter.
        if (m.Others.Count > 0)
        {
            var bar = Row(content);
            bar.style.marginTop = 14;
            bar.style.height = 24;
            bar.style.alignItems = Align.Center;
            bar.style.justifyContent = Justify.SpaceBetween;
            var capRow = Row(bar);
            capRow.style.alignItems = Align.Center;
            var acc = new VisualElement();
            acc.style.width = 3; acc.style.height = 12; acc.style.marginLeft = 2; acc.style.marginRight = 8;
            acc.style.backgroundColor = Hex(Olr.Accent);
            capRow.Add(acc);
            var fc = HeadLbl(capRow, "FINDINGS");
            // the bars have no tips (their values are printed), so they say what they show instead (Outlier's own range where FM gave none, OwnScaleNote)
            string range = m.Others.Any(f => f.Stats.Any(x => x.OwnScale)) ? "FM's own chart range (Outlier's where FM gave none)" : "FM's own chart range";
            var players = m.Others.Where(f => f.Scatter == null).ToList(); bool ranked = players.Count > 0 && players.All(f => f.Who != "");
            string findCap = ranked ? $"Percentile among the league's players in the same area, such as defenders with defenders; the dotted line is the median. The figures are those of the squad table below"
                : !FindingsAsPizza ? $"Each bar runs along {range}" : "Hover a slice for its value, median, mean and range";
            Lbl(capRow, findCap, 12, Muted).style.marginLeft = 14;
            var sw = Row(bar);
            sw.style.alignItems = Align.Center;
            var sl = Lbl(sw, "Show as", 12, Muted);
            sl.style.marginRight = 4;
            ChipButton(sw, "Pizzas", FindingsAsPizza, () => { FindingsAsPizza = true; Poke(); }, Keep);
            ChipButton(sw, "Bars", !FindingsAsPizza, () => { FindingsAsPizza = false; Poke(); }, Keep);

            // 0.7.88: as many panels a row as keep a pizza's side names whole (KfFit.PerRow: 16:9's five panels of 322 cut
            // them, and the scatter's axis name ran into its key): five at 21:9 as before, three and two at 16:9
            int perRow = KfFit.PerRow(m.Others.Count, cw);
            if (perRow < m.Others.Count) layout.Add($"findings {perRow} a row");
            VisualElement row2 = null;
            for (int i = 0; i < m.Others.Count; i++)
            {
                yield return true;
                if (i % perRow == 0)
                {
                    row2 = Row(content);
                    row2.style.height = FindingsAsPizza ? 330 : 240;
                    row2.style.marginTop = i == 0 ? 8 : KfFit.Gap;
                }
                var f = m.Others[i];
                // 0.9.0: a scatter's panel shows Insight's graph and its own verdict (FM's judged the scatter)
                var src = f.Scatter == null ? null : InsightPlot.FromScatter(f.Scatter, f.Title, f.Competition, f.Scatter.Points.Count(q => q.Own) == 1 && f.Scatter.Points.All(q => string.IsNullOrEmpty(q.Player)));
                var plan = src == null ? null : InsightPlot.PlanNow(src);
                if (src != null) src.Named = true;
                if (i % perRow > 0) Divider(row2, KfFit.Gap);
                var p = Panel(row2, f.Title.Replace(" - ", " \u00b7 ").ToUpperInvariant(), plan != null ? plan.Heading : f.Called != "" ? f.Called : Heading(f), plan != null ? plan.Chip : f.Waits ? "" : f.Chip.Replace(" than average", "").Replace(" than the median", ""));
                var body = new VisualElement();
                body.style.flexGrow = 1;
                body.style.marginTop = 8;
                p.Add(body);
                if (plan != null) InsightBody(body, src, plan);
                else if (f.Scatter != null) ScatterBody(body, f.Scatter, f);
                else if (f.Waits)
                {
                    body.style.justifyContent = Justify.Center;
                    Lbl(body, "Reading the league's players", 14f, Muted).style.unityTextAlign = TextAnchor.MiddleCenter;
                }
                else if (FindingsAsPizza && f.Stats.Count >= 3) FindingPizza(body, f.Stats, KfFit.PanelW(perRow, cw));
                else Bars(body, f.Stats);
            }
        }

        _pinNext = null;
        if (Squad.Players.Count > 0)
        {
            foreach (var _ in Whole("the squad's leaders", SquadBoards(content, cw, layout), null)) yield return true;
            foreach (var _ in Whole("the squad's table", SquadTable(content, cw, layout), null)) yield return true;
        }
        _layoutNote = layout.Count == 0 ? "" : $"; at {cw:0} units: {string.Join("; ", layout)} ({_measured} texts measured, {_estimated} estimated)";

        if (!live)
        {
            // complete: the new content replaces the old in one frame
            Head(m);
            _content.RemoveFromHierarchy();
            content.style.display = StyleKeyword.Null;
            _content = content;
            _next2 = null;
        }
        else
        {
            // complete: shown whole, faded in (at once if Fade has no room)
            content.style.opacity = new StyleFloat(StyleKeyword.Null);
            Fade.Reveal(content, 0.15f, 0f);
        }
        SwapPin(); _failed = 0;
        Lent.Over(Keep, keepStart);
        // 0.7.86 (L1): how long after Key Findings came into view the screen was complete (the build that answered it)
        string after = "";
        float since = Time.realtimeSinceStartup - _buildShownAt;
        if (_buildShownAt >= 0f && since < 30f) after = $"; {since:0.0} s after Key Findings came into view";
        _buildShownAt = -1f;
        Out.Line($"keyfindings: built: team pizza {teamStats.Count} slices, {m.Others.Count} finding panels ({string.Join(", ", m.Others.Select(o => o.Title + (o.Scatter != null ? " [scatter]" : "")))}){(live ? "" : ", swapped in whole")}{after}{_layoutNote}");
    }

    // ---- squad leader boards (0.8.1, WTS idea 12) ---------------------------------------
    // Top three of the squad on eight boards: minutes, average rating, data score and five per-90 measures. The rating,
    // score and per-90 boards count only players with League.MinMinutes or more (as the squad table rates them). A
    // board as wide as its longest name needs; as many a row as fit (Leaders.PerRow: 21:9 one row, 16:9 two of four).
    private static readonly (string Head, int Measure)[] Boards =
    {
        ("MINUTES", -1), ("AVERAGE RATING", -2), ("DATA SCORE", -3),
        ("XG / 90", 0), ("XA / 90", 2), ("KEY PASSES / 90", 3), ("PROG. PASSES / 90", 5), ("TACKLES / 90", 11),
    };

    private static IEnumerable<bool> SquadBoards(VisualElement parent, float contentW, List<string> layout)
    {
        var players = Squad.Players.ToArray();
        var lists = new List<(string Head, List<Leaders.Entry> Top, Dictionary<Leaders.Entry, Squad.Player> Who, int Measure)>();
        foreach (var (head, mi) in Boards)
        {
            var who = new Dictionary<Leaders.Entry, Squad.Player>();
            foreach (var p in players)
            {
                bool trusted = p.Minutes >= League.MinMinutes;
                float v = mi == -1 ? p.Minutes
                    : !trusted ? float.NaN
                    : mi == -2 ? (p.Rating > 0f ? p.Rating : float.NaN)
                    : mi == -3 ? (p.Score != null ? p.Score.Value : float.NaN)
                    : p.Values[mi];
                who[new Leaders.Entry { Name = p.Name, V = v, Minutes = p.Minutes }] = p;
            }
            var top = Leaders.Top(who.Keys, 3);
            string h = mi == -3 && League.Lens != null ? $"Data score as {League.Lens.Short}" : head;
            if (top.Count > 0) lists.Add((h, top, who, mi));
        }
        if (lists.Count == 0) yield break;
        yield return true;

        bool ready = Ready(_rulerName);
        float nameNeed = 0f;
        foreach (var l in lists) foreach (var e in l.Top) nameNeed = Mathf.Max(nameNeed, TextNeed(_rulerName, ready, e.Name, 13.5f, true));
        const float pad = SectionPad, rankW = 14f, valueW = 44f, gap = 8f;   // 0.10.8: the picture's room comes from here, so 21:9 still holds the eight in a row
        float need = pad * 2 + 2 + rankW + FaceSize.RowRoom(FaceSize.Small) + nameNeed + gap + valueW;
        int perRow = Leaders.PerRow(lists.Count, contentW, need, KfFit.Gap);
        if (perRow < lists.Count) layout.Add($"leaders {perRow} a row (names up to {nameNeed:0})");
        yield return true;

        var bar = Row(parent);
        bar.style.marginTop = 14;
        bar.style.height = 24;
        bar.style.alignItems = Align.Center;
        var acc = new VisualElement();
        acc.style.width = 3; acc.style.height = 12; acc.style.marginLeft = 2; acc.style.marginRight = 8;
        acc.style.backgroundColor = Hex(Olr.Accent);
        bar.Add(acc);
        var cap = HeadLbl(bar, "SQUAD LEADERS");
        Lbl(bar, $"Top three in the squad \u00b7 rating, score and per-90 boards count {League.MinMinutes}+ minutes \u00b7 all competitions", 12, Muted).style.marginLeft = 14;

        VisualElement row = null;
        for (int i = 0; i < lists.Count; i++)
        {
            if (i % perRow == 0)
            {
                row = Row(parent);
                row.style.marginTop = i == 0 ? 8 : KfFit.Gap;
            }
            var (head, top, who, mi) = lists[i];
            var b = new VisualElement();
            b.style.flexGrow = 1; b.style.flexBasis = 0; b.style.minWidth = need;
            Section(b);
            b.style.paddingBottom = 6;
            if (i % perRow > 0) Divider(row, KfFit.Gap);
            row.Add(b);
            var hl = ColLbl(b, head); hl.style.marginBottom = 6;
            for (int k = 0; k < top.Count; k++)
            {
                var e = top[k];
                var p = who[e];
                var r = Row(b);
                r.style.height = 26; r.style.alignItems = Align.Center;
                var rk = Lbl(r, (k + 1).ToString(), 12, Muted);
                rk.style.width = rankW; rk.style.flexShrink = 0;
                PlayerIcon.For(r, p.Obj, () => PlayerTip(p, true), FaceSize.Small, Faces.Id(p.Raw, p.Name));
                var nm = NameLink(r, p.Raw, p.Name, 13.5f, k == 0 ? Text : Soft, k == 0);
                nm.style.flexGrow = 1; nm.style.flexShrink = 1; nm.style.minWidth = 0;
                string vt = mi == -1 ? Whole(e.V) : mi == -2 ? e.V.ToString("0.00", CultureInfo.InvariantCulture) : mi == -3 ? Whole(e.V) : e.V.ToString("0.00", CultureInfo.InvariantCulture);
                Color vc = mi == -3 ? Band((int)e.V) : mi == -2 ? RatingCol(e.V) : Text;
                var vl = Lbl(r, vt, 13.5f, vc, true);
                vl.style.width = valueW; vl.style.flexShrink = 0; vl.style.marginLeft = gap; vl.style.unityTextAlign = TextAnchor.MiddleRight;
            }
            yield return true;
        }
        if (_boardNotes++ < 2) Out.Line($"keyfindings: squad leaders: {lists.Count} boards, {perRow} a row, each at least {need:0} wide (names up to {nameNeed:0}, {(ready ? "measured" : "estimated")})");
    }

    private static int _boardNotes;

    // ---- squad data view (data kit board "Squad · data view") -------------------------

    // A rating, an average or one match's: the band of its percentile among the league's players (Ratings, 0.10.7, 0.10.13).
    internal static Color RatingCol(float r) => Ratings.Step(r) is int s ? Hex(Scale.Percentiles.At(s)) : Soft;
    internal static Color Band(int p) => Hex(Scale.Band(p));

    internal static Color Family(League.Template t) => t?.Short switch
    {
        "GK" => Hex(Olr.Keeper), "CB" or "FB" => Hex(Olr.Defence), "DM" or "CM" => Hex(Olr.Midfield), "AM" => Hex(Olr.Attacking), "W" or "ST" => Hex(Olr.Forward), _ => Hex(Olr.Edge),
    };

    // The squad data view's columns by id (KfFit.Squad picks which show and how wide): header and right alignment.
    private static readonly Dictionary<string, (string Head, bool Right)> SquadHeads = new()
    {
        ["pos"] = ("POS", false), ["player"] = ("PLAYER", false),
        ["key"] = ("KEY MEASURES  \u00b7  VALUE AND PERCENTILE BY AREA", false),
        ["age"] = ("AGE", true), ["apps"] = ("APPS", true), ["mins"] = ("MINS", true), ["rating"] = ("AV RAT", true),
        ["score"] = ("SCORE", false), ["top"] = ("STRENGTH", false), ["low"] = ("WEAKNESS", false), ["template"] = ("TEMPLATE", false),
    };

    // A slice per group of rows (0.7.63): the caller yields between them. 0.7.88 (16:9 check 2, dump c2kf: 1,627 units
    // for 2,002 of columns, names cut to six letters and the last two columns past the table's edge): the columns are the
    // ones KfFit.Squad keeps for this width, so the longest name is whole (21:9: all of them, as before).
    // A part of the page with its faults kept to itself: one missing figure emptied everything under it (0.57.0, the owner: "I now can't scroll to squad data")
    private static IEnumerable<bool> Whole(string part, IEnumerable<bool> steps, Action without)
    {
        using var s = steps.GetEnumerator();
        while (true)
        {
            bool more;
            try { more = s.MoveNext(); }
            catch (Exception e) { Note($"keyfindings: {part}: a fault, the rest of the page stands: {e.Message} {ClubPage.Where(e)}"); try { without?.Invoke(); } catch (Exception x) { Note("keyfindings: " + x.Message); } yield break; }
            if (!more) yield break;
            yield return s.Current;
        }
    }

    private static IEnumerable<bool> SquadTable(VisualElement parent, float contentW, List<string> layout)
    {
        var panel = new VisualElement();
        panel.style.marginTop = 20;
        Section(panel);
        panel.style.paddingBottom = 16;
        parent.Add(panel);
        var top = Row(panel);
        top.style.justifyContent = Justify.SpaceBetween;
        top.style.alignItems = Align.Center;
        top.style.marginBottom = 10;
        var capRow = Row(top);
        capRow.style.alignItems = Align.Center;
        capRow.style.flexShrink = 0;
        var accent = new VisualElement();
        accent.style.width = 3; accent.style.height = 12; accent.style.marginRight = 8;
        accent.style.backgroundColor = Hex(Olr.Accent);
        capRow.Add(accent);
        var cap = HeadLbl(capRow, "Squad data");
        string comp = Guards.InLeague(League.Competition, true);
        var lensNote = Lbl(top, League.Lens == null
            ? $"Defenders, midfielders and attackers each compared with their own in {comp} \u00b7 {League.MinMinutes}+ minutes \u00b7 data score: 0 to 100, by position \u00b7 all competitions"
            : $"{League.Lens.Name} measures and weights \u00b7 percentiles by area in {comp} \u00b7 data score by position", 12, Muted);
        Clip(lensNote);
        lensNote.style.flexGrow = 1;
        lensNote.style.marginLeft = 16;
        lensNote.style.unityTextAlign = TextAnchor.MiddleRight;
        var chips = LensChips(top, Keep);

        // by area or by key figures (the owner, 1 Jan 2027: "Build both as drawn"). Both are made, so that the switch shows the other at once; without the league there is only one
        var keys = new VisualElement();
        bool both = League.Ready && contentW > 0f;
        if (both)
        {
            var note = Lbl(top, $"Each number: the share of the league's players in the same part of the team that the player beats \u00b7 {League.MinMinutes}+ minutes \u00b7 all competitions", 12, Muted);
            Clip(note); note.style.flexGrow = 1; note.style.marginLeft = 16; note.style.unityTextAlign = TextAnchor.MiddleRight;
            var sets = new[] { Row(top), Row(top) };
            for (int i = 0; i < 2; i++)
            {
                bool now = i == 0; sets[i].style.flexShrink = 0; sets[i].style.marginLeft = 16;
                ChipButton(sets[i], "By area", now, () => ByArea(true), Keep); ChipButton(sets[i], "Key figures", !now, () => ByArea(false), Keep);
            }
            float w = contentW - 2f * SectionPad; PinnedHead at = null;
            var area = new SquadArea(w, () => at == null || _sv == null ? 0f : _sv.worldBound.y - at.Table.worldBound.y, () => _sv);
            panel.Add(area.Root); at = new PinnedHead { Table = area.Root, Bar = area.Bar };
            area.Bar.style.position = Position.Absolute; area.Bar.style.backgroundColor = Ground; area.Bar.style.display = DisplayStyle.None;
            _areaNext?.End(); _areaNext = area; _areaPinNext = at;
            _areaShowNext = on =>
            {
                static void Set(VisualElement e, bool up) => e.style.display = up ? DisplayStyle.Flex : DisplayStyle.None;
                Set(lensNote, !on); Set(chips, !on); Set(keys, !on); Set(note, on); Set(area.Root, on); Set(sets[0], on); Set(sets[1], !on);
            };
            _areaShowNext(_byArea);
            // a fault in it leaves the key figures, with nothing to switch to
            foreach (var _ in Whole("the squad by area", area.Steps(Squad.Players.ToArray()), () =>
            {
                _areaShowNext?.Invoke(false); sets[1].style.display = DisplayStyle.None; area.Root.RemoveFromHierarchy();
                _areaNext = null; _areaPinNext = null; _areaShowNext = null; area.End();
            })) yield return true;
        }
        panel.Add(keys);

        // the table's inside: the content less the section's padding; the player column: its 12 + 12 padding, the
        // picture, the hover icon and the longest name
        var players = Squad.Players.ToArray();   // a copy: Squad may refill its list while this waits a frame
        // 0.7.88 (review): the names measured 20 a step, so a big squad's can be spread over frames (the build stops a
        // frame's work at 2.5 ms between steps); the ruler looked at once, so every name is measured the same way
        float nameNeed = 0f;
        bool ready = Ready(_rulerName);
        for (int i = 0; i < players.Length; i++)
        {
            nameNeed = Mathf.Max(nameNeed, TextNeed(_rulerName, ready, players[i].Name, 13.5f, true));
            if (i % 20 == 19) yield return true;
        }
        // 21 Dec: TEMPLATE only repeats the group's heading unless a lens is on
        var set = KfFit.Squad(contentW > 0f ? contentW - 2f * SectionPad : 0f, 24f + FaceSize.RowRoom(FaceSize.Row) + nameNeed, template: League.Lens != null);
        if (set.Steps.Length > 0) layout.Add($"squad data view for names up to {nameNeed:0}: {set.Steps}");
        yield return true;

        // 21 Dec 21:09 (owner: "This screen should also be neater as a whole"): the table is its rows on the sheet: no
        // outline, no column rules, no filled bands; the column heads and the group's measure names stay in view while its
        // rows scroll (Pin below).
        var t = new VisualElement();
        keys.Add(t);
        var pin = new PinnedHead { Table = t, Bar = new VisualElement { name = "olr-squad-pinned" } };
        SquadHead(t, set);
        // the same heads again over the scroll view, shown while the table's own are scrolled past
        pin.Bar.style.position = Position.Absolute;
        pin.Bar.style.backgroundColor = Ground;
        pin.Bar.style.borderBottomWidth = 1; pin.Bar.style.borderBottomColor = Line;
        pin.Bar.style.display = DisplayStyle.None;
        SquadHead(pin.Bar, set);
        // under them the heading of the group whose rows are on top (TickPin)
        pin.Bar.Add(pin.Heads);
        // what follows the key measures, for each group's row (their names sit over the key measures' columns)
        float rest = 0;
        bool afterKey = false;
        foreach (var col in set.Cols) { if (afterKey) rest += col.W; if (col.Id == "key") afterKey = true; }

        League.Template group = null;
        bool first = true;
        int done = 0;
        foreach (var p in players)
        {
            if (++done % 3 == 0) yield return true;
            if (first || p.Template != group)
            {
                group = p.Template;
                first = false;
                var g = GroupRow(t, set, group, rest);
                if (done > 1) { g.style.marginTop = KfFit.GroupGap; g.style.borderTopWidth = 1; g.style.borderTopColor = Line; }
                var copy = GroupRow(pin.Heads, set, group, rest);
                copy.style.display = DisplayStyle.None;
                pin.Groups.Add((g, copy));
            }
            bool trusted = p.Minutes >= League.MinMinutes;
            var stand = GroupPeers.Stand(p);
            var r = Row(t);
            r.style.height = 34;
            r.style.borderTopWidth = 1; r.style.borderTopColor = RowLine;
            bool lowTaken = false;   // an unrated player's note spans STANDS OUT and WEAK SPOT where STANDS OUT is narrow
            for (int ci = 0; ci < set.Cols.Count; ci++)
            {
                var col = set.Cols[ci];
                switch (col.Id)
                {
                    case "pos":
                    {
                        // the position after its family's colour (a filled pill a row made a column of blocks)
                        var c0 = SquadCell(r, col.W, false);
                        var mark = new VisualElement();
                        mark.style.width = 3; mark.style.height = 14; mark.style.marginRight = 8; mark.style.flexShrink = 0;
                        mark.style.backgroundColor = Family(p.Template);
                        Radius(mark, 1.5f);
                        c0.Add(mark);
                        Clip(Lbl(c0, string.IsNullOrEmpty(p.Pos) ? p.Template?.Short ?? "-" : p.Pos, 12.5f, p.Mask != p.Own ? Hex(Olr.Accent) : Soft, true));      // another than FM's (PlayAs)
                        break;
                    }
                    case "player":
                    {
                        var c1 = SquadCell(r, 0, false);
                        c1.style.alignItems = Align.Center;
                        var pp = p;
                        PlayerIcon.For(c1, p.Obj, () => PlayerTip(pp, true), FaceSize.Row, Faces.Id(p.Raw, p.Name));   // FM's player hover icon (owner 22:13), as on the Tactics and Squad tables
                        Fill(NameLink(c1, p.Raw, p.Name, 13.5f, Text, true));
                        break;
                    }
                    case "key":
                        KeyCells(SquadCell(r, col.W, false), p, trusted, set.KeyN, set.KeyCell);
                        break;
                    case "age":
                        Lbl(SquadCell(r, col.W, true), Whole(p.Age), 13, Soft);
                        break;
                    case "apps":
                        Lbl(SquadCell(r, col.W, true), !float.IsNaN(p.Apps) ? Whole(p.Apps) : "-", 13, Text);
                        break;
                    case "mins":
                        Lbl(SquadCell(r, col.W, true), Whole(p.Minutes), 13, trusted ? Text : Hex(Olr.Dim));
                        break;
                    case "rating":
                    {
                        float rt = p.Rating;
                        Lbl(SquadCell(r, col.W, true), float.IsNaN(rt) || float.IsInfinity(rt) || rt <= 0 ? "-" : rt.ToString("0.00", CultureInfo.InvariantCulture), 13.5f,
                            RatingCol(rt), true);
                        break;
                    }
                    case "score":
                    {
                        var c6 = SquadCell(r, col.W, false);
                        c6.style.justifyContent = Justify.Center;
                        if (p.Score != null && trusted)
                        {
                            Badge(c6, p.Score.Value.ToString(), Band(p.Score.Value), Deep, 38, 22, 13);
                            Tip.Add(c6, (_, __) => ScoreTip.Of(p.Name, p.Template, p.Values, League.View(p.Template)));
                        }
                        else Lbl(c6, "-", 13, Muted);
                        break;
                    }
                    case "top":
                    {
                        if (!trusted)
                        {
                            float w = col.W;
                            if (col.W < KfFit.NoteW && set.Has("low")) { w += set.W("low"); lowTaken = true; }
                            Fill(Lbl(SquadCell(r, w, false), $"Under {League.MinMinutes} minutes: not rated", 12.5f, Hex(Olr.Dim)));
                            break;
                        }
                        var c7 = SquadCell(r, col.W, false);
                        foreach (var (label, pct) in stand.Top.Take(set.TopN))
                        {
                            var it = Row(c7);
                            it.style.alignItems = Align.Center;
                            it.style.width = set.TopItem;
                            Figure(it, pct);
                            var il = Lbl(it, label, 12.5f, Hex(Olr.Second));
                            il.style.marginLeft = 7;
                            Fill(il);
                        }
                        break;
                    }
                    case "low":
                    {
                        if (lowTaken) break;
                        var c8 = SquadCell(r, col.W, false);
                        if (!trusted) break;
                        foreach (var (label, pct) in stand.Low)
                        {
                            Figure(c8, pct);
                            var il = Lbl(c8, label, 12.5f, Soft);
                            il.style.marginLeft = 7;
                            Fill(il);
                        }
                        break;
                    }
                    case "template":
                        Fill(Lbl(SquadCell(r, col.W, false), TemplateText(p.Template), 12.5f, Soft));
                        break;
                }
            }
        }
        Rules(t, set);
        Rules(pin.Bar, set);
        var grey = Lbl(keys, $"Grey: under {League.MinMinutes} minutes, not rated.", 12, Muted);
        grey.style.marginTop = 8;
        grey.style.whiteSpace = WhiteSpace.Normal;
        _pinNext = pin;
    }

    private static void SquadHead(VisualElement parent, KfFit.SquadSet set)
    {
        var head = Row(parent);
        head.style.height = KfFit.PinHeadH;
        foreach (var col in set.Cols)
        {
            var (h, right) = SquadHeads[col.Id];
            if (col.Id == "key" && set.KeyN < 4) h = "KEY MEASURES  \u00b7  VALUE AND PERCENTILE";   // three: the long one is cut
            var c = SquadCell(head, col.W, right);
            if (col.Id == "score") c.style.justifyContent = Justify.Center;   // over its badges
            ColLbl(c, h);
        }
    }

    // The thin lines between the table's parts (KfFit.Rules), the same through the pinned heads and the rows.
    private static void Rules(VisualElement host, KfFit.SquadSet set)
    {
        foreach (float right in KfFit.Rules(set))
        {
            var l = new VisualElement();
            l.pickingMode = PickingMode.Ignore;
            var s = l.style;
            s.position = Position.Absolute; s.right = right; s.top = 6; s.bottom = 0; s.width = 1;
            s.backgroundColor = Divide;
            host.Add(l);
        }
    }

    // A group's heading: its name, and its key measures' names over their columns.
    private static VisualElement GroupRow(VisualElement parent, KfFit.SquadSet set, League.Template group, float rest)
    {
        var g = Row(parent);
        g.style.height = KfFit.PinGroupH;
        g.style.flexShrink = 0;
        g.style.alignItems = Align.Center;
        var gn = Row(g);
        gn.style.flexGrow = 1; gn.style.flexBasis = 0; gn.style.minWidth = set.W("pos") + KfFit.PlayerMin;
        gn.style.paddingLeft = 12; gn.style.alignItems = Align.Center;
        var gl = HeadLbl(gn, (group?.Name ?? "Other").ToUpperInvariant() + "S");
        gl.style.flexShrink = 0;
        var gk = Row(g);
        gk.style.width = set.W("key"); gk.style.flexShrink = 0;
        foreach (var mi in KeyMeasures(group, set.KeyN))
        {
            var kc = Row(gk);
            kc.style.width = set.KeyCell; kc.style.flexShrink = 0; kc.style.paddingLeft = 12; kc.style.paddingRight = 6;
            Clip(Lbl(kc, League.Measures[mi].Label + (League.Measures[mi].Label.EndsWith("%") || League.Measures[mi].Label == "Clean sheets" ? "" : " / 90"), 11f, Hex(Olr.Soft)));
        }
        var gr = new VisualElement(); gr.style.width = rest; gr.style.flexShrink = 0; g.Add(gr);
        return g;
    }

    // The owner 21 Dec 21:09: "The attached column headers need to freeze when scrolling down." UI Toolkit has no sticky
    // position and moving the real heads would trail the scroll by a frame, so a copy sits over the scroll view and shows
    // while the table's own heads are above it: the column heads, and the heading of the group whose rows are at the top.
    private sealed class PinnedHead
    {
        public VisualElement Table, Bar;
        public readonly VisualElement Heads = new();
        public readonly List<(VisualElement Row, VisualElement Copy)> Groups = new();
        public readonly List<float> Tops = new();
        public int Shown = -1;     // the group whose heading is pinned (-1: none), its own row hidden in the table
        public bool On;
        public float At = float.NaN, W = float.NaN;
    }
    private static PinnedHead _pin, _pinNext;
    private static int _pinNotes;

    // The build is complete: its heads take over from the last build's.
    private static void SwapPin()
    {
        _pin?.Bar.RemoveFromHierarchy(); _keysPin?.Bar.RemoveFromHierarchy(); _area?.End();
        _keysPin = _pinNext; _area = _areaNext; _areaPin = _areaPinNext; _areaShow = _areaShowNext;
        _pinNext = _areaPinNext = null; _areaNext = null; _areaShowNext = null;
        if (_keysPin != null) _root.Add(_keysPin.Bar);
        if (_areaPin != null) _root.Add(_areaPin.Bar);
        _areaShow?.Invoke(_byArea);      // the switch may have been pressed while this was made
        _pin = _areaPin != null && _byArea ? _areaPin : _keysPin;
    }

    // The squad by area (SquadArea) or by key figures: which one is up, for as long as FM runs
    private static bool _byArea = true; private static int _areaFaults;
    private static PinnedHead _keysPin, _areaPin, _areaPinNext; private static SquadArea _area, _areaNext; private static Action<bool> _areaShow, _areaShowNext;
    // Whose scale the page's line explains: the players' from where their list fills half of the view
    private static VisualElement _keyMen, _keyTeam; private static bool? _keyOf;
    private static void KeyOf()
    {
        if (_keyMen == null || _keyTeam == null) return; var t = _byArea ? _areaPin?.Table : null; bool men = false;
        if (t?.panel != null && _sv != null) { var v = _sv.worldBound; float top = t.worldBound.y; men = v.height > 0f && top < v.y + v.height * 0.5f; }
        if (men == _keyOf) return; _keyOf = men; _keyMen.style.display = men ? DisplayStyle.Flex : DisplayStyle.None; _keyTeam.style.display = men ? DisplayStyle.None : DisplayStyle.Flex;
    }
    private static void ByArea(bool on)
    {
        if (on == _byArea) return;
        _byArea = on; _areaShow?.Invoke(on);
        if (_pin != null) { _pin.Bar.style.display = DisplayStyle.None; _pin.On = false; _pin.At = float.NaN; }
        _pin = _areaPin != null && on ? _areaPin : _keysPin;
    }
    private static void AreaGone() { _area?.End(); _areaNext?.End(); _area = _areaNext = null; _keysPin = _areaPin = _areaPinNext = null; _areaShow = _areaShowNext = null; }

    // Each frame Key Findings shows: three rectangles read; nothing is set unless the table moved.
    private static void TickPin()
    {
        var q = _pin;
        if (q == null || q.Table.panel == null) return;
        var tb = q.Table.worldBound;
        var vb = _sv.worldBound;
        float at = tb.y - vb.y, w = tb.width, h = tb.height;
        if (float.IsNaN(at) || float.IsNaN(w) || w < 100f || (at == q.At && w == q.W)) return;
        q.At = at; q.W = w;
        // from the head's first covered line to where only the last row is left under it
        bool on = at < 0f && at + h > KfFit.PinHeadH + KfFit.PinGroupH + 34f;
        int cur = -1;
        if (on)
        {
            q.Tops.Clear();
            foreach (var g in q.Groups) q.Tops.Add(g.Row.layout.y);
            cur = KfFit.PinnedGroup(at, q.Tops);
            var rb = _root.worldBound;
            var s = q.Bar.style;
            s.left = tb.x - rb.x; s.top = vb.y - rb.y; s.width = w;
        }
        if (cur != q.Shown && cur < q.Groups.Count)
        {
            // one heading at a time: the pinned one, or the group's own in the table
            if (q.Shown >= 0) { q.Groups[q.Shown].Copy.style.display = DisplayStyle.None; q.Groups[q.Shown].Row.style.visibility = StyleKeyword.Null; }
            if (cur >= 0) { q.Groups[cur].Copy.style.display = DisplayStyle.Flex; q.Groups[cur].Row.style.visibility = Visibility.Hidden; }
            q.Shown = cur;
        }
        if (on == q.On) return;
        q.On = on;
        q.Bar.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
        if (on && _pinNotes++ < 2) Out.Line($"keyfindings: squad heads pinned ({q.Groups.Count} groups, {w:0} wide)");
    }

    // A percentile as a figure in its band's colour (badges are kept for the score).
    private static void Figure(VisualElement parent, int pct)
    {
        var l = Lbl(parent, pct.ToString(), 13, Band(pct), true);
        l.style.width = 24; l.style.flexShrink = 0; l.style.unityTextAlign = TextAnchor.MiddleRight;
    }

    // The owner 13 Dec 20:42: use the empty space in the squad table. Each player's key measures for their
    // template (the highest weights under the current lens): value, a percentile bar and the percentile.
    private const int KeyN = 5;
    private const float KeyW = KfFit.KeyW;

    // n: how many (the squad data view shows fewer on a narrow screen: KfFit.Squad)
    internal static List<int> KeyMeasures(League.Template t, int n = KeyN)
    {
        if (t == null) return new List<int>();
        var w = League.View(t);
        return Enumerable.Range(0, League.Measures.Length).Where(i => w.W[i] > 0)
            .OrderByDescending(i => w.W[i]).ThenBy(i => i).Take(n).ToList();
    }

    // Outlier's player tip: used by the hover icon only if FM's own card can't be shown.
    // area: on the Data Hub, where a player is compared with those of the same part of the team; elsewhere with those of the position
    internal static Tip.Info PlayerTip(Squad.Player p, bool area = false)
    {
        bool trusted = p.Minutes >= League.MinMinutes;
        var i = new Tip.Info { Title = p.Name, Accent = Family(p.Template) };
        i.Row("Position", string.IsNullOrEmpty(p.Pos) ? p.Template?.Name ?? "-" : $"{p.Pos} \u00b7 {p.Template?.Name}");
        if (!float.IsNaN(p.Age)) i.Row("Age", Whole(p.Age));
        i.Row("Minutes", Whole(p.Minutes));
        if (!float.IsNaN(p.Rating) && p.Rating > 0) i.Row("Average rating", p.Rating.ToString("0.00", CultureInfo.InvariantCulture) + (Ratings.Pct(p.Rating) is int rp ? $"  \u00b7  {Tip.Ord(rp)} percentile" : ""), RatingCol(p.Rating));
        if (p.Score != null && trusted) i.Row("Data score", $"{p.Score.Value} / 100", Band(p.Score.Value));
        if (trusted && p.Template != null)
            foreach (var mi in KeyMeasures(p.Template))
            {
                float v = p.Values[mi];
                if (float.IsNaN(v) || float.IsInfinity(v)) continue;
                var pc = area ? GroupPeers.Pct(p.Template, mi, v) : League.Pct(p.Template, mi, v);
                i.Row(League.Measures[mi].Label, pc != null ? $"{Num(v)}  \u00b7  {Tip.Ord(pc.Value)} percentile" : Num(v), pc != null ? Band(pc.Value) : Text);
            }
        i.Note = trusted ? area && p.Template != null ? "Percentiles against " + Guards.PeerPhrase(GroupPeers.Count(p.Template), GroupPeers.Key(p.Template), League.Competition, true, League.MinMinutes) + ". The data score is by position." : (p.Template != null ? "Percentiles against " + Guards.PeerPhrase(League.Peers(p.Template), p.Template.Short, League.Competition, true, League.MinMinutes) : $"Percentiles against others in the same position in {Guards.InLeague(League.Competition, true)}") : $"Under {League.MinMinutes} minutes: not rated";
        return i;
    }

    private static void KeyCells(VisualElement cell, Squad.Player p, bool trusted, int n, float cellW)
    {
        cell.style.paddingLeft = 0; cell.style.paddingRight = 0;
        foreach (var mi in KeyMeasures(p.Template, n))
        {
            var k = Row(cell);
            k.style.width = cellW; k.style.flexShrink = 0; k.style.alignItems = Align.Center;
            k.style.paddingLeft = 12; k.style.paddingRight = 6;
            float v = p.Values[mi];
            bool has = !float.IsNaN(v) && !float.IsInfinity(v);
            int? pc = trusted && has ? GroupPeers.Pct(p.Template, mi, v) : null;
            // nobody's figure for a player who hasn't played (it read 0.0 all along the row)
            var vl = Lbl(k, has && p.Minutes > 0 ? Num(v) : "-", 13, !trusted ? Hex(Olr.Dim) : pc != null ? Band(pc.Value) : Text, trusted);
            vl.style.width = 40; vl.style.unityTextAlign = TextAnchor.MiddleRight; vl.style.marginRight = 8;
            if (pc == null) continue;   // no percentile, no empty bar
            var track = new VisualElement();
            track.style.width = 44 + (cellW - KeyW); track.style.height = 4; track.style.backgroundColor = Track; track.style.flexShrink = 0;
            Radius(track, 2);
            k.Add(track);
            var fill = new VisualElement();
            fill.style.position = Position.Absolute; fill.style.left = 0; fill.style.top = 0; fill.style.bottom = 0;
            fill.style.width = new StyleLength(new Length(Mathf.Max(pc.Value, 4), LengthUnit.Percent));
            fill.style.backgroundColor = Band(pc.Value);
            Radius(fill, 2);
            track.Add(fill);
            var pl = Lbl(k, pc.Value.ToString(), 11.5f, Muted);   // the value and the bar carry the colour
            pl.style.marginLeft = 6; pl.style.width = 22;
        }
    }

    private static string Whole(float v) => float.IsNaN(v) || float.IsInfinity(v) ? "-" : Mathf.RoundToInt(v).ToString(CultureInfo.InvariantCulture);

    private static VisualElement SquadCell(VisualElement row, float w, bool right)
    {
        var c = new VisualElement();
        c.style.flexDirection = FlexDirection.Row;
        c.style.alignItems = Align.Center;
        c.style.justifyContent = right ? Justify.FlexEnd : Justify.FlexStart;
        c.style.paddingLeft = 12; c.style.paddingRight = 12;
        c.style.overflow = Overflow.Hidden;
        if (w > 0) { c.style.width = w; c.style.flexShrink = 0; } else { c.style.flexGrow = 1; c.style.flexBasis = 0; c.style.minWidth = 120; }
        row.Add(c);
        return c;
    }

    internal static void Badge(VisualElement parent, string text, Color bg, Color fg, float w, float h, float size)
    {
        var b = new VisualElement();
        if (w > 0) b.style.width = w; else { b.style.paddingLeft = 8; b.style.paddingRight = 8; }   // 0.7.30: w 0 = fit the text (was a 0-wide box, text spilling left: A1214-D04)
        b.style.height = h; b.style.flexShrink = 0;
        b.style.alignItems = Align.Center; b.style.justifyContent = Justify.Center;
        b.style.backgroundColor = bg;
        Radius(b, 4);
        parent.Add(b);
        Lbl(b, text, size, fg, true).style.unityTextAlign = TextAnchor.MiddleCenter;
    }

    private static void Extremes(VisualElement p, List<Stat> stats)
    {
        // the strongest and the weakest never share a measure
        string scale = stats.All(x => x.League) ? "" : " ON FM'S CHART RANGE"; var from = stats;
        int top = Math.Min(3, (from.Count + 1) / 2), bottom = Math.Min(3, from.Count / 2);
        var scored = from.Select(x => (ShortNice(x).Replace(" \u2193", ""), Score: Mathf.RoundToInt(x.T * 100))).OrderByDescending(x => x.Score).ToList();
        void Line(string label, IEnumerable<(string, int Score)> items)
        {
            var row = Row(p);
            row.style.alignItems = Align.Center;
            row.style.marginTop = 8;
            var n = Lbl(row, label, 13, Muted, true);
            n.style.minWidth = 96; n.style.marginRight = 12; n.style.flexShrink = 0;
            // 0.7.88: the chips in their own row beside the label, so a narrow summary takes one that doesn't fit to a
            // second line under the first chip (not under the label); on one line (21:9, and 16:9's) as before
            var chips = Row(row);
            chips.style.alignItems = Align.Center;
            chips.style.flexWrap = Wrap.Wrap;
            chips.style.flexGrow = 1; chips.style.flexShrink = 1; chips.style.minWidth = 0;
            foreach (var (name, sc) in items)
            {
                var chip = Row(chips);
                chip.style.alignItems = Align.Center;
                chip.style.marginRight = 14;
                chip.style.flexShrink = 1;
                var nm = Lbl(chip, name, 13, Soft);
                nm.style.marginRight = 6;
                var b = Lbl(chip, sc.ToString(), 11.5f, Deep, true);
                b.style.backgroundColor = Band(sc);
                b.style.paddingLeft = 5; b.style.paddingRight = 5; b.style.height = 17;
                b.style.unityTextAlign = TextAnchor.MiddleCenter;
                b.style.borderTopLeftRadius = 3; b.style.borderTopRightRadius = 3; b.style.borderBottomLeftRadius = 3; b.style.borderBottomRightRadius = 3;
            }
        }
        var head = HeadLbl(p, "Best and worst measures, score out of 100" + scale); head.style.marginTop = 12;
        Line("Strongest", scored.Take(top));
        Line("Weakest", Enumerable.Reverse(scored).Take(bottom));
    }

    private static void Section(VisualElement p, string name, string chip, string text, bool rule)
    {
        var box = new VisualElement();
        box.style.paddingTop = 10;
        box.style.paddingBottom = 12;
        if (rule) { box.style.borderBottomWidth = 1; box.style.borderBottomColor = Line; }
        p.Add(box);
        var top = Row(box);
        top.style.alignItems = Align.Center;
        top.style.marginBottom = 6;
        var n = Lbl(top, name, 15, Text, true);
        n.style.minWidth = 96;
        n.style.marginRight = 12;
        n.style.flexShrink = 0;
        if (!string.IsNullOrEmpty(chip)) ChipEl(top, chip);
        if (!string.IsNullOrEmpty(text))
        {
            var l = Lbl(box, text, 13, Soft);
            l.style.whiteSpace = WhiteSpace.Normal;
        }
    }

    // Soft-bordered table: measure, value, league average, and a blue/orange dot.
    private static VisualElement StatTable(VisualElement parent, string title, List<Stat> stats, (float V, float A, float D) cols)
    {
        var t = new VisualElement();
        t.style.flexGrow = 1;
        t.style.flexBasis = 0;
        TableGround(t);
        parent.Add(t);
        var head = Row(t);
        head.style.height = 28;
        head.style.alignItems = Align.Center;
        head.style.paddingLeft = 10; head.style.paddingRight = 10;
        var h1 = ColLbl(head, title); h1.style.flexGrow = 1;
        var h2 = Lbl(head, "Value", 11, Muted); h2.style.width = cols.V; h2.style.unityTextAlign = TextAnchor.MiddleRight;
        bool mids = stats.Any(s => s.All != null);
        var h3 = Lbl(head, mids ? "Median" : "Mean", 11, Muted); h3.style.width = cols.A; h3.style.unityTextAlign = TextAnchor.MiddleRight;
        var h4 = new VisualElement(); h4.style.width = cols.D; head.Add(h4);
        foreach (var s in stats)
        {
            var r = Row(t);
            r.style.height = 32;
            r.style.alignItems = Align.Center;
            r.style.borderTopWidth = 1;
            r.style.borderTopColor = RowLine;
            r.style.paddingLeft = 10; r.style.paddingRight = 10;
            var n = Lbl(r, Nice(s), 13, Soft); n.style.flexGrow = 1; Clip(n);
            // The owner 21:19: values in their band colour.
            var v = Lbl(r, Num(s.Subj), 13.5f, Charts.Band(s.T), true); v.style.width = cols.V; v.style.unityTextAlign = TextAnchor.MiddleRight;
            var a = Lbl(r, CompText(s, mids), 13, Muted); a.style.width = cols.A; a.style.unityTextAlign = TextAnchor.MiddleRight;
            var dc = new VisualElement(); dc.style.width = cols.D; dc.style.alignItems = Align.FlexEnd; dc.style.justifyContent = Justify.Center; r.Add(dc);
            var dot = new VisualElement(); dot.style.width = 8; dot.style.height = 8; Radius(dot, 4);
            float d = s.T - s.TC;
            dot.style.backgroundColor = Mathf.Abs(d) < 0.02f ? Muted : d > 0 ? Charts.BandGood : Charts.BandLow;
            if (!s.OwnAvg) dc.Add(dot);   // third review: FM gave no average, so no above or below (it showed "level")
        }
        return t;
    }

    internal static bool FindingsAsPizza = true;

    // One finding as a pizza: slice = place in its range (band colour), dotted line = the median (Stat.League says whose),
    // value and short name at each slice; the hover tip has the rest.
    private static void FindingPizza(VisualElement body, List<Stat> stats, float panel)
    {
        body.style.alignItems = Align.Center;
        body.style.justifyContent = Justify.Center;
        // Names only: the value shows when the slice is hovered (owner 13 Dec 20:24).
        const float R = 100, labelW = 140;
        float w = 2 * (R + 10 + labelW), h = 2 * (R + 10) + 2 * 18;
        if (panel > 0f && panel < KfFit.OwnSize)
        {
            float room = panel - 16f;   // the names may stand in the panel's own padding, not at its edge
            var c = new Vector2(room / 2, h / 2); var inner = new Rect(0, 0, room, h);
            float r = PizzaLabels.FitNames(c, inner, 70f, R, LabelPad, stats.Select(ShortNice).ToArray(), 12f, out var wrap, out bool ok, out _);
            if (ok) { PizzaWithLabels(Canvas(body, room, h), stats, c, r, labelW, 0f, 12f, 0f, Keep, inner, null, wrap, "Ours"); return; }
        }
        var canvas = Canvas(body, w, h);
        // 0.7.84 (review): a group of our players, not the team: no clubs' figures, so the tips say whose and that the
        // score is on FM's own chart range
        PizzaWithLabels(canvas, stats, new Vector2(w / 2, h / 2), R, labelW, 0f, 12f, 0f, Keep, who: "Ours");
    }

    private static void Bars(VisualElement body, List<Stat> stats)
    {
        int n = Mathf.Max(stats.Count, 1);
        foreach (var s in stats)
        {
            var r = Row(body);
            r.style.flexGrow = 1;
            r.style.maxHeight = 26;
            r.style.alignItems = Align.Center;
            r.style.borderBottomWidth = 1;
            r.style.borderBottomColor = Hex(Olr.Lifted);
            var name = Lbl(r, Nice(s), 12, Soft);
            name.style.width = new StyleLength(new Length(44, LengthUnit.Percent));
            Clip(name);
            name.style.marginRight = 8;
            var bar = new VisualElement();
            bar.style.flexGrow = 1;
            bar.style.height = 6;
            bar.style.backgroundColor = Track;
            Radius(bar, 2);
            r.Add(bar);
            var fill = new VisualElement();
            fill.style.position = Position.Absolute;
            fill.style.left = 0; fill.style.top = 0; fill.style.bottom = 0;
            fill.style.width = new StyleLength(new Length(Mathf.Max(s.T, 0.03f) * 100f, LengthUnit.Percent));
            fill.style.backgroundColor = Charts.Band(s.T);
            Radius(fill, 2);
            if (!s.Unranked) bar.Add(fill);
            if (s.All != null)
                for (int k = 0; k < 4; k++)
                {
                    var tick = new VisualElement();
                    tick.style.position = Position.Absolute;
                    tick.style.left = new StyleLength(new Length(s.TC * 100f, LengthUnit.Percent));
                    tick.style.top = -3f + k * 3.4f; tick.style.height = 2; tick.style.width = 2;
                    tick.style.backgroundColor = Text;
                    bar.Add(tick);
                }
            var v = Lbl(r, Num(s.Subj), 13, s.Unranked ? Text : Charts.Band(s.T), true);
            v.style.width = 52;
            v.style.unityTextAlign = TextAnchor.MiddleRight;
        }
    }

    // The owner 21:55: "Outlier scatter graphs should be interactable. this doesn't make sense." Every dot
    // answers the mouse (name, club, both values with their percentile among the dots), ours are named on
    // the plot by surname away from other dots, a key says what pink means, and FM's own sentence under the
    // plot says what the verdict chip is based on.
    private static readonly List<(VisualElement Plot, List<(Vector2 P, SPt Pt)> Pts, Rect Done, Scatter Sc)> ScatterLabels = new();

    private static void InsightBody(VisualElement body, InsightPlot.Source src, Insight.Plan plan)
    {
        var plot = new VisualElement { name = "olr-kf-insight" };
        plot.style.flexGrow = 1;
        body.Add(plot);
        InsightPlot.Mount(plot, src, null);
        var why = Lbl(body, plan.Take, 11.5f, Soft);
        why.style.whiteSpace = WhiteSpace.Normal;
        why.style.marginTop = 6;
    }

    private static void ScatterBody(VisualElement body, Scatter sc, Finding f)
    {
        var wrap = new VisualElement();
        wrap.style.flexGrow = 1;
        body.Add(wrap);
        if (!string.IsNullOrEmpty(sc.YLabel)) Lbl(wrap, sc.YLabel + " \u2191", 11, Muted).style.marginBottom = 4;
        var plot = new VisualElement { name = "olr-kf-scatter" };
        plot.style.flexGrow = 1;
        wrap.Add(plot);
        ScatterPlot(plot, sc, null);

        // key + x axis name on one line
        var foot = Row(wrap);
        foot.style.alignItems = Align.Center;
        foot.style.justifyContent = Justify.SpaceBetween;
        foot.style.marginTop = 4;
        var key = Row(foot);
        key.style.alignItems = Align.Center;
        var tint = TintOf(sc);
        OursDots.Add((KeyDot(key, tint.Mark, "Ours"), sc));
        KeyDot(key, Dot, "Others in the league");
        DotKey(key, 10f);
        Lbl(key, "Median", 11, Muted);
        if (!string.IsNullOrEmpty(sc.XLabel)) Lbl(foot, sc.XLabel + " \u2192", 11, Muted);
        if (f != null && !string.IsNullOrEmpty(f.Summary))
        {
            var why = Lbl(wrap, f.Summary, 11.5f, Soft);
            why.style.whiteSpace = WhiteSpace.Normal;
            why.style.marginTop = 4;
        }
    }

    // The interactive plot itself (dots, median lines, hover tip per dot, ours named): Key Findings panels and the
    // Data Hub's Team / Player Analytics tiles (Projection.cs, the owner 14 Dec 19:30). tipScope: an ancestor the mouse
    // may be over (FM's tile lets the mouse through to its own layers) and still count as over the plot.
    internal static void ScatterPlot(VisualElement plot, Scatter sc, VisualElement tipScope)
    {
        float xlo = Mathf.Min(sc.XR.x, sc.XR.y), xhi = Mathf.Max(sc.XR.x, sc.XR.y), ylo = Mathf.Min(sc.YR.x, sc.YR.y), yhi = Mathf.Max(sc.YR.x, sc.YR.y);
        foreach (var p in sc.Points) { xlo = Mathf.Min(xlo, p.V.x); xhi = Mathf.Max(xhi, p.V.x); ylo = Mathf.Min(ylo, p.V.y); yhi = Mathf.Max(yhi, p.V.y); }
        // 0..1 over the data's range; ScatterAt puts that inside the plot's inset
        float fx(float x) => xhi - xlo > 1e-6f ? (x - xlo) / (xhi - xlo) : 0.5f;
        float fy(float y) => yhi - ylo > 1e-6f ? (y - ylo) / (yhi - ylo) : 0.5f;
        var points = sc.Points.Select(p => (P: new Vector2(fx(p.V.x), fy(p.V.y)), Pt: p)).ToList();
        var (ax, ay) = (Guards.Middle(sc.Points.Select(p => p.V.x)), Guards.Middle(sc.Points.Select(p => p.V.y)));
        float mx = fx((float)(ax?.Mid ?? sc.XM)), my = fy((float)(ay?.Mid ?? sc.YM));
        int hot = -1;
        Vector2 At(Rect r, Vector2 v) => ScatterAt(r, v);
        Paint(plot, (p, r) =>
        {
            var m = ScatterAt(r, new Vector2(mx, my));
            Dotted(p, new Vector2(m.x, r.y), new Vector2(m.x, r.yMax), MedianInk);
            Dotted(p, new Vector2(r.x, m.y), new Vector2(r.xMax, m.y), MedianInk);
            bool crowd = points.Count > CrowdFrom;
            if (crowd)
            {
                var all = new List<Vector2>(points.Count);
                for (int i = 0; i < points.Count; i++) if (!points[i].Pt.Own && i != hot) all.Add(At(r, points[i].P));
                Crowd(p, all, 2.6f, new Color(Dot.r, Dot.g, Dot.b, hot >= 0 ? 0.35f : 0.6f));
            }
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < points.Count; i++)
                {
                    var (v, pt) = points[i];
                    if (pt.Own != (pass == 1) || crowd && !pt.Own && i != hot) continue;
                    var c = At(r, v);
                    bool h = i == hot;
                    p.fillColor = pt.Own ? TintOf(sc).Mark : new Color(Dot.r, Dot.g, Dot.b, hot >= 0 && !h ? 0.45f : 0.8f);
                    p.BeginPath();
                    p.Arc(c, pt.Own ? 5.5f : h ? 5.5f : 4f, Angle.Degrees(0), Angle.Degrees(360));
                    p.Fill();
                    if (pt.Own || h)
                    {
                        p.strokeColor = Color.white;
                        p.lineWidth = 1.5f;
                        p.BeginPath();
                        p.Arc(c, (pt.Own ? 5.5f : 5.5f) + 2f, Angle.Degrees(0), Angle.Degrees(360));
                        p.Stroke();
                    }
                }
        });
        int hotFrame = -10;
        string yName = string.IsNullOrEmpty(sc.YLabel) ? "Y" : sc.YLabel, xName = string.IsNullOrEmpty(sc.XLabel) ? "X" : sc.XLabel;
        float[] ys = sc.Points.Select(q => q.V.y).ToArray(), xs = sc.Points.Select(q => q.V.x).ToArray();
        string Pct(float[] all, float v) => Tip.Ord(Scale.Percentile(all, v, near: 1e-6f)) + " percentile";
        // 0.7.78 (code sweep 18 Dec): the hover's search is plain float sums. Rect, Vector2 and Mathf members are calls
        // into the game, about 13 a dot on every frame of a hover; now 4 a frame (the plot's rectangle), whatever the dots.
        float[] px = points.Select(q => q.P.x).ToArray(), py = points.Select(q => q.P.y).ToArray();
        bool[] owns = points.Select(q => q.Pt.Own).ToArray();
        Tip.Add(plot, tipScope, (lp, r) =>
        {
            float rx = r.x, ry = r.y, rw = r.width, rh = r.height, lx = lp.x, ly = lp.y;
            float ix = Math.Max(DotReach + 1.75f, 0.06f * rw), iy = Math.Max(DotReach + 1.75f, 0.06f * rh);
            float sw = Math.Max(0f, rw - 2f * ix), sh = Math.Max(0f, rh - 2f * iy);
            int best = -1; float bd = 10f;
            for (int i = 0; i < px.Length; i++)
            {
                float dx = rx + ix + sw * px[i] - lx, dy = ry + iy + sh * (1f - py[i]) - ly;
                float d = MathF.Sqrt(dx * dx + dy * dy);
                if (d < bd || (Math.Abs(d - bd) < 0.5f && owns[i])) { bd = d; best = i; }
            }
            if (best != hot) { hot = best; plot.MarkDirtyRepaint(); }
            hotFrame = Beat.Count;
            if (best < 0) return null;
            var pt = points[best].Pt;
            var info = new Tip.Info { Title = pt.Name ?? (pt.Own ? "Ours" : "Another player"), Accent = pt.Own ? TintOf(sc).Mark : Dot };
            if (!string.IsNullOrEmpty(pt.Player) && !string.IsNullOrEmpty(pt.Team)) info.Row("Club", pt.Team, pt.Own ? TintOf(sc).Ink : Text);
            info.Row(yName, $"{Num(pt.V.y)}  \u00b7  {Pct(ys, pt.V.y)}");
            info.Row(xName, $"{Num(pt.V.x)}  \u00b7  {Pct(xs, pt.V.x)}");
            float cx = sw * px[best], cy = sh * (1f - py[best]);
            int same = -1;
            for (int i = 0; i < px.Length; i++) { float dx = sw * px[i] - cx, dy = sh * (1f - py[i]) - cy; if (dx * dx + dy * dy < 9f) same++; }
            if (ax is { } mx && ay is { } my) info.Row("Median", $"{Num((float)my.Mid)} and {Num((float)mx.Mid)}").Row("Mean", $"{Num((float)my.Mean)} and {Num((float)mx.Mean)}");
            info.Note = $"Percentiles among the {points.Count} on this chart" + (same > 0 ? $"; {same} more on the same spot." : ".");
            return info;
        });
        // un-highlight once the mouse leaves (the tip stops asking): TickScatters
        ScatterHot.Add((plot, () => hotFrame, () => { if (hot >= 0) { hot = -1; plot.MarkDirtyRepaint(); } }));
        ScatterLabels.Add((plot, points, default, sc));
    }

    private static readonly List<(VisualElement Plot, Func<int> Frame, System.Action Clear)> ScatterHot = new();

    // Where a dot goes in a plot: its 0..1 place over the data's range, inside an inset that keeps the largest dot
    // whole. 0.7.68 (owner 15 Dec 20:08 "the cut off icons on the scatter graphs"): the inset was 6% of the plot, 6.6
    // units on a 110-unit Data Hub chart, and our dots reach 8.25 from their centre (5.5 + a 2-unit ring of 1.5
    // stroke), cut by FM's chart, which clips its children. Now at least 10 units on every side.
    internal const float DotReach = 8.25f;
    internal static Vector2 ScatterAt(Rect r, Vector2 v)
    {
        const float min = DotReach + 1.75f;   // 10 units
        float ix = Mathf.Max(min, 0.06f * r.width), iy = Mathf.Max(min, 0.06f * r.height);
        return new(r.x + ix + Mathf.Max(0f, r.width - 2f * ix) * v.x, r.y + iy + Mathf.Max(0f, r.height - 2f * iy) * (1f - v.y));
    }

    private static readonly List<(VisualElement Dot, Scatter Sc)> OursDots = new();   // the keys' dots in our colour
    private static int _tintVer;

    private static VisualElement KeyDot(VisualElement row, Color c, string text)
    {
        var d = new VisualElement();
        d.style.width = 8; d.style.height = 8; d.style.marginRight = 5; d.style.marginLeft = 8;
        d.style.backgroundColor = c;
        Radius(d, 4);
        row.Add(d);
        Lbl(row, text, 11, Muted);
        return d;
    }

    // Each frame: drop highlights the mouse has left, and name our dots once the plot has a size. 0.7.68: a plot whose
    // size changes after its names went in (a Data Hub chart growing into the competition line's room when Outlier
    // hides it) has them placed again; looked at every 6th frame once named.
    private static void TickScatters()
    {
        for (int i = ScatterHot.Count - 1; i >= 0; i--)
        {
            var (plot, frame, clear) = ScatterHot[i];
            if (plot.panel == null) { ScatterHot.RemoveAt(i); continue; }
            if (Beat.Count - frame() > 1 && !Tip.Showing(plot)) clear();   // 0.7.81: Tip skips still frames
        }
        bool look = Beat.Count % 6 == 0;
        // 0.9.4: a club's colour came in or changed: the dots drawn again, their names and the keys' dots recoloured
        if (_tintVer != ClubTint.Version)
        {
            _tintVer = ClubTint.Version;
            foreach (var (plot, _, _, sc) in ScatterLabels)
            {
                if (plot.panel == null) continue;
                plot.MarkDirtyRepaint();
                for (int k = 0; k < plot.hierarchy.childCount; k++)
                    if (plot.hierarchy[k].name == NameTag) plot.hierarchy[k].style.color = TintOf(sc).Ink;
            }
            OursDots.RemoveAll(q => q.Dot.panel == null);
            foreach (var (dot, sc) in OursDots) dot.style.backgroundColor = TintOf(sc).Mark;
        }
        for (int i = ScatterLabels.Count - 1; i >= 0; i--)
        {
            var (plot, pts, done, sc) = ScatterLabels[i];
            if (plot.panel == null) { ScatterLabels.RemoveAt(i); continue; }
            bool placed = done.width > 0;
            if (placed && !look) continue;
            var r = plot.contentRect;
            if (float.IsNaN(r.width) || r.width < 40 || r.height < 40) continue;
            if (placed)
            {
                if (Mathf.Abs(r.width - done.width) <= 1f && Mathf.Abs(r.height - done.height) <= 1f) continue;
                for (int k = plot.hierarchy.childCount - 1; k >= 0; k--)
                    if (plot.hierarchy[k].name == NameTag) plot.hierarchy[k].RemoveFromHierarchy();
            }
            else
            {
                bool named = pts.All(q => !q.Pt.Own || !string.IsNullOrEmpty(q.Pt.Name));
                if (!named && Beat.Count - LabelWait(plot) < 180) continue;   // names still arriving
            }
            ScatterLabels[i] = (plot, pts, r, sc);
            PlaceNames(plot, pts, r, TintOf(sc).Ink);
        }
    }

    private const string NameTag = "olr-sc-name";

    private static readonly Dictionary<IntPtr, int> LabelFirst = new();
    private static int LabelWait(VisualElement plot)
    {
        if (!LabelFirst.TryGetValue(plot.Pointer, out var f)) { if (LabelFirst.Count > 500) LabelFirst.Clear(); LabelFirst[plot.Pointer] = f = Beat.Count; }
        return f;
    }

    private static void PlaceNames(VisualElement plot, List<(Vector2 P, SPt Pt)> pts, Rect r, Color ink)
    {
        Vector2 At(Vector2 v) => ScatterAt(r, v);
        var dots = pts.Select(q => At(q.P)).ToList();
        var taken = new List<Rect>();
        foreach (var (v, pt) in pts.Where(q => q.Pt.Own))
        {
            string full = pt.Name;
            if (string.IsNullOrEmpty(full)) continue;
            string shortName = !string.IsNullOrEmpty(pt.Player) ? full.Split(' ').Last() : full;
            var c = At(v);
            float w = shortName.Length * 12f * 0.62f + 8, h = 16;
            Rect? spot = null;
            foreach (var cand in new[]
            {
                new Rect(c.x + 9, c.y - h / 2, w, h), new Rect(c.x - 9 - w, c.y - h / 2, w, h),
                new Rect(c.x - w / 2, c.y - 10 - h, w, h), new Rect(c.x - w / 2, c.y + 10, w, h),
                new Rect(c.x + 8, c.y - h - 4, w, h), new Rect(c.x + 8, c.y + 4, w, h),
                new Rect(c.x - 8 - w, c.y - h - 4, w, h), new Rect(c.x - 8 - w, c.y + 4, w, h),
            })
            {
                if (cand.x < r.x + 2 || cand.xMax > r.xMax - 2 || cand.y < r.y + 2 || cand.yMax > r.yMax - 2) continue;
                if (taken.Any(t => t.Overlaps(cand))) continue;
                var inflated = new Rect(cand.x - 4, cand.y - 4, cand.width + 8, cand.height + 8);
                if (dots.Any(d => inflated.Contains(d))) continue;   // never over a dot
                spot = cand;
                break;
            }
            if (spot == null) continue;   // no clear spot: the name is in the hover tip
            taken.Add(spot.Value);
            var l = Lbl(plot, shortName, 12, ink, true);
            l.name = NameTag;
            l.pickingMode = PickingMode.Ignore;
            l.style.position = Position.Absolute;
            l.style.left = spot.Value.x;
            l.style.top = spot.Value.y;
            l.style.unityTextAlign = TextAnchor.MiddleLeft;
        }
    }

    // Gap between the pizza's ring and its labels (PizzaLabels anchors labels at R + LabelPad).
    internal const float LabelPad = 8f;

    // The label geometry PizzaWithLabels uses with bounds: each slice's mid angle and its label's size (value over
    // name, or the name alone when vSize is 0: PizzaLabels.NameGeometry, which Projection fits the radius with).
    // wrap[i]: the name goes on two lines (PizzaLabels.Wrap2).
    internal static void LabelGeometry(List<Stat> stats, float vSize, float nSize, out float[] mids, out Vector2[] sizes, out string[] names, bool[] wrap = null)
    {
        int n = stats.Count;
        var raw = new string[n];
        for (int i = 0; i < n; i++) raw[i] = ShortNice(stats[i]);
        PizzaLabels.NameGeometry(raw, nSize, wrap, out mids, out sizes, out names);
        if (vSize <= 0) return;
        for (int i = 0; i < n; i++)
        {
            float w = Math.Max(sizes[i].x, PizzaLabels.TextW(Num(stats[i].Subj), vSize));
            sizes[i] = new Vector2(w, vSize * 1.25f + nSize * 1.3f * names[i].Split('\n').Length);
        }
    }

    // A pizza drawn in an element of known size, with FM-free labels around it.
    internal static void PizzaWithLabels(VisualElement canvas, List<Stat> stats, Vector2 c, float R, float labelW, float vSize, float nSize, float aSize, List<object> keep = null, Rect? bounds = null, VisualElement tipScope = null, bool[] wrap = null, string who = null, Glow glow = null, (Func<VisualElement> Left, Func<VisualElement> Right)? spare = null, bool quarters = false)      // quarters: opened large, so with the 25% and 75% lines
    {
        int n = stats.Count;
        float step = 360f / n, r0 = Mathf.Max(5f, R * 0.07f), gap = R > 100 ? 0.6f : 1.2f;
        var ts = stats.Select(s => s.T).ToArray();
        var tcs = stats.Select(s => s.TC).ToArray();
        var none = stats.Select(s => s.Unranked).ToArray();
        var hasMid = stats.Select(s => s.All != null).ToArray(); var quarter = stats.Select(s => s.Quarters).ToArray();
        Paint(canvas, (p, rect) =>
        {
            WheelGround.Draw(new ClubView.Pen(p), c.x, c.y, R, n, 0f, r0);
            for (int i = 0; i < n; i++)
            {
                float a0 = -90 + i * step + gap, a1 = -90 + (i + 1) * step - gap;
                if (none[i]) continue;      // no percentile: no slice, not a red one
                Sector(p, c, r0, r0 + (R - r0) * Mathf.Max(ts[i], 0.03f), a0, a1, Charts.Band(ts[i]));
                if (!hasMid[i]) continue;
                DottedArc(p, c, r0 + (R - r0) * tcs[i], a0, a1, MedianInk);
                if (!quarters) continue;
                DottedArc(p, c, r0 + (R - r0) * quarter[i].Low, a0, a1, QuarterInk, 1.7f);
                DottedArc(p, c, r0 + (R - r0) * quarter[i].High, a0, a1, QuarterInk, 1.7f);
            }
            p.strokeColor = new Color(1, 1, 1, 0.45f);
            p.lineWidth = R > 100 ? 2f : 1.5f;
            p.BeginPath();
            p.Arc(c, R + 2f, Angle.Degrees(0), Angle.Degrees(360));
            p.Stroke();
            p.fillColor = Deep;
            p.BeginPath();
            p.Arc(c, r0 + 1, Angle.Degrees(0), Angle.Degrees(360));
            p.Fill();
        }, keep);
        // what lights up under the mouse: the slice, its name and, with glow, its rows in the tables beside it
        glow ??= new Glow(); glow.Gone(canvas);
        var pie = new Pie
        {
            X = c.x, Y = c.y, Core = r0, R = R, Keys = stats.Select((s, i) => stats.FindIndex(q => Nice(q) == Nice(s)) is var first && first == i ? Nice(s) : Nice(s) + i).ToArray(), Ink = ts.Select(t => Scale.Band(t)).ToArray(),
            Reach = ts.Select(t => r0 + (R - r0) * Mathf.Max(t, 0.03f)).ToArray(),
        };
        glow.Slices(canvas, () => pie, keep ?? Keep, canvas);
        // spare: tables at both sides. A tip stands under the one at its slice's side, or under the other where that leaves too little room
        // (27 Dec 2026, 0.46.0: a slice at the left had its tip over the top bar, with half a page free under the table beside it)
        var beside = Glow.Beside(canvas, () => pie); var toLeft = spare is { } l_ ? Glow.Spare(l_.Left, canvas, canvas, true, l_.Right) : beside; var toRight = spare is { } r_ ? Glow.Spare(r_.Right, canvas, canvas, true, r_.Left) : beside;
        Tip.Add(canvas, tipScope, (lp, rect) =>
        {
            int i = pie.At(lp.x, lp.y);
            if (i < 0) return null;
            var info = StatTip(stats[i], who, quarters); info.Place = i * 2 >= n ? toLeft : toRight;
            return glow.Of(info, pie.Keys[i]);
        });

        // 0.7.59 (Projection: Data Hub pizzas drawn by Outlier): with bounds, labels are placed by PizzaLabels (kept
        // apart, off the pizza, inside the canvas) and each value takes its slice's band colour.
        if (bounds != null)
        {
            LabelGeometry(stats, vSize, nSize, out var mids, out var sizes, out var names, wrap);
            var rects = PizzaLabels.Place(c, R, LabelPad, mids, sizes, bounds.Value);
            for (int i = 0; i < n; i++)
            {
                float cs = Mathf.Cos(mids[i]);
                var ta = cs > 0.3f ? TextAnchor.UpperLeft : cs < -0.3f ? TextAnchor.UpperRight : TextAnchor.UpperCenter;
                var block = new VisualElement();
                block.pickingMode = PickingMode.Ignore;
                block.style.position = Position.Absolute;
                block.style.left = rects[i].x; block.style.top = rects[i].y;
                block.style.width = rects[i].width; block.style.height = rects[i].height;
                block.style.alignItems = cs > 0.3f ? Align.FlexStart : cs < -0.3f ? Align.FlexEnd : Align.Center;
                canvas.Add(block);
                if (vSize > 0) { var v = Lbl(block, Num(stats[i].Subj), vSize, Charts.Band(stats[i].T), true); v.style.unityTextAlign = ta; v.style.whiteSpace = WhiteSpace.NoWrap; }
                // a two-line name is two labels: FM's Unity collapses a newline inside a no-wrap label (white-space
                // as in CSS), so one label would come out as one long line
                foreach (var line in names[i].Split('\n'))
                {
                    var nl = Lbl(block, line, nSize, Soft); nl.style.unityTextAlign = ta; nl.style.whiteSpace = WhiteSpace.NoWrap;
                    glow.Words(pie.Keys[i], nl, Soft, Hex(Olr.White), canvas);
                }
            }
            return;
        }

        for (int i = 0; i < n; i++)
        {
            var s = stats[i];
            float mid = (-90 + (i + 0.5f) * step) * Mathf.Deg2Rad, cs = Mathf.Cos(mid), sn = Mathf.Sin(mid);
            float ax = c.x + (R + 10) * cs, ay = c.y + (R + 10) * sn;
            var block = new VisualElement();
            block.style.position = Position.Absolute;
            block.style.width = labelW;
            bool namesOnly = vSize <= 0;
            float h = namesOnly ? nSize * 1.35f : vSize * 1.25f + nSize * 1.3f + aSize * 1.3f;
            Align al; TextAnchor ta; float left;
            if (cs > 0.1f) { al = Align.FlexStart; ta = TextAnchor.UpperLeft; left = ax; }
            else if (cs < -0.1f) { al = Align.FlexEnd; ta = TextAnchor.UpperRight; left = ax - labelW; }
            else { al = Align.Center; ta = TextAnchor.UpperCenter; left = ax - labelW / 2; }
            float top = sn < -0.7f ? ay - h : sn > 0.7f ? ay : ay - h / 2;
            block.style.left = left;
            block.style.top = top;
            block.style.alignItems = al;
            canvas.Add(block);
            if (!namesOnly) Lbl(block, Num(s.Subj), vSize, Text, true).style.unityTextAlign = ta;
            var name = Lbl(block, namesOnly ? ShortNice(s) : Nice(s), nSize, Soft); name.style.unityTextAlign = ta;
            glow.Words(pie.Keys[i], name, Soft, Hex(Olr.White), canvas);
            if (namesOnly) continue;
            if (aSize > 0 && !s.OwnAvg) Lbl(block, (s.All != null ? "median " : "mean ") + Num(s.Comp), aSize, Muted).style.unityTextAlign = ta;
        }
    }

    // The colour bands have one wording everywhere (owner 21:14: "make sure their names are all the same"): Scale.BandNames.
    internal static string TipWho;   // the first row's label when the subject isn't our team (a player's tile)
    internal const string ScoreNote = "Score: 0 = league's worst club, 50 = median, 100 = best.";
    // FM's pizza holds our value, FM's comparison figure and FM's chart scale, which is not the league's range: every slice of it runs along that, ours and a player's
    internal const string FmChartNote = "Score: 0 to 100 across FM's chart range for this measure.";
    internal const string OwnScaleNote = "FM gives no range for this measure: the score places the value between 0 and a quarter above the larger of the value and the mean.";
    // the keys above the scores (Key Findings' header, a tile view's profile); the "FM" mark is RangeText's
    // a view whose scores are all on FM's own chart range (any pizza of FM's)
    internal const string FmChartKey = "Score (0 to 100 across FM's own chart range)";
    internal const string LeagueKey = "Score (0 = league's worst club, 50 = median, 100 = best)";

    // fourth review: a measure FM gives no range for is scored on Outlier's own (OwnScaleNote), not FM's
    internal const string MixedKey = "Score (0 to 100 across FM's own chart range, or Outlier's where FM gave none)";
    internal const string OwnKey = "Score (0 to 100 across Outlier's own range: FM gave none)";

    // The key for the measures a pizza shows
    internal static string KeyFor(IEnumerable<Stat> stats)
    {
        var list = stats?.Where(x => x != null).ToList();
        if (list == null || list.Count == 0) return FmChartKey;
        if (list.Find(x => x.Peers != null) is { } peer) return "Percentile among " + peer.Peers.Split(" and ")[0].Split(", ")[0] + ". The dotted line is their median.";
        if (list.All(x => x.League)) return LeagueKey;
        bool own = list.Any(x => x.OwnScale), fm = list.Any(x => !x.OwnScale);
        return own ? (fm ? MixedKey : OwnKey) : FmChartKey;
    }

    // What the team profile's slices are measured against: the league's clubs (ClubScale); else FM's chart range, or Outlier's own where FM gave none
    internal static string Explainer(List<Stat> stats)
    {
        if (stats == null || stats.Count == 0) return "";
        if (stats.All(x => x.League)) return "Each slice runs from the league's worst club (0) to its best (100), with the median (50) as the dotted line.";
        var sb = new StringBuilder(stats.Any(x => !x.OwnScale) ? "Slices run along FM's own chart range, flipped where lower is better." : "Slices are flipped where lower is better.");
        if (stats.Any(x => x.OwnScale)) sb.Append(" Where FM gave no range, a slice runs from 0 to a quarter above the larger of the value and the mean.");
        return sb.ToString();
    }

    // What a measure is scored against (tables): the median, or on FM's range FM's mean. mids: the column is the medians'
    internal static string CompText(Stat s, bool mids) => s.OwnAvg || mids != (s.All != null) ? "-" : Num(s.Comp);
    // Median and mean under the mouse, and the quarters where they are drawn
    private static void Middles(Tip.Info i, Stat s, bool quarters)
    {
        if (s.All is { } a) { i.Row("Median", Num((float)a.Mid)).Row("Mean", Num((float)a.Mean)); if (quarters) i.Row("25% and 75%", $"{Num((float)a.Low)} and {Num((float)a.High)}"); }
        else if (!s.OwnAvg) i.Row("Mean", Num(s.Comp));
    }
    internal static string RangeText(Stat s)
    {
        if (s.OwnScale) return "-";   // no range from FM (the tip says what the score used)
        float lo = Mathf.Min(s.Min, s.Max), hi = Mathf.Max(s.Min, s.Max);
        return (s.League ? "" : "FM ") + $"{Num(lo)} \u2013 {Num(hi)}";
    }

    // What the hover tip shows for one measure: the value, the median, mean and range it is scored against, and the score.
    // who: the first row's label when the pizza isn't our team's ("Value" for a player's, "Ours" for a group of our
    // players); null for our team's, named after the team.
    internal static Tip.Info StatTip(Stat s, string who = null, bool quarters = false)
    {
        // The owner 21:11 / 21:14: one number, no band words, and easier to read: ours, the median and mean, the league's
        // best and worst, then the score that places ours between them. 0.7.84: the league's only when they are the
        // clubs' own (Stat.League, with our rank); otherwise named as FM's.
        string full = string.IsNullOrEmpty(s.Name) ? Nice(s) : s.Name;
        if (s.Peers != null)
        {
            var ink = s.Unranked ? Text : Charts.Band(s.T);
            var one = new Tip.Info { Title = full, Accent = s.Unranked ? Hex(Olr.Edge) : ink }.Row("Value", Num(s.Subj), ink).Row("Percentile", s.Pct is { } at ? Tip.Ord(at) + " percentile" : "-", ink);
            Middles(one, s, quarters);
            one.Note = (s.Unranked ? "Too few of the " + s.Peers + " have this figure." : "Against " + s.Peers + ".") + (s.Neg ? " Lower is better here." : "");
            return one;
        }
        var info = new Tip.Info { Title = full, Accent = Charts.Band(s.T) };
        info.Row(who ?? (string.IsNullOrEmpty(_team) ? "Ours" : _team), Num(s.Subj), Charts.Band(s.T));
        bool range = !float.IsNaN(s.Min) && !float.IsNaN(s.Max);
        float lo = Mathf.Min(s.Min, s.Max), hi = Mathf.Max(s.Min, s.Max);
        if (s.League)
        {
            Middles(info, s, quarters);
            if (range) info.Row("League best", Num(s.Neg ? lo : hi)).Row("League worst", Num(s.Neg ? hi : lo));
            Place();
        }
        else
        {
            Middles(info, s, quarters);
            if (range && !s.OwnScale) info.Row("FM's chart range", $"{Num(lo)} \u2013 {Num(hi)}");
            Place();
        }
        void Place()
        {
            var (at, of) = PlaceOf(s); if (at > 0 && of > 0) info.Row("League rank", $"{Tip.Ord(at)} of {of}", Charts.Band(of <= 1 ? 1f : 1f - (at - 1f) / (of - 1f)));   // coloured as before 0.7.84
        }
        info.Row("Score", $"{Mathf.RoundToInt(s.T * 100)} / 100", Charts.Band(s.T));
        // opened large the key over the graph says what the score is
        info.Note = (s.League ? quarters ? "" : ScoreNote : s.OwnScale ? OwnScaleNote : FmChartNote) + (s.Neg ? " Lower is better here." : ""); info.Note = info.Note.Trim();
        return info;
    }

    // ---- small builders --------------------------------------------------------------

    // One line, cut with an ellipsis when there is no room (never overlapping its neighbour).
    internal static void Clip(TextElement l)
    {
        l.style.flexShrink = 1;
        l.style.minWidth = 0;
        l.style.overflow = Overflow.Hidden;
        l.style.whiteSpace = WhiteSpace.NoWrap;
        l.style.textOverflow = TextOverflow.Ellipsis;
    }

    // Clip, and fill the cell: a content-sized label is measured with the regular face, so bold names
    // came out a few px too narrow and got an ellipsis despite the room (13 Dec, "T. Bartl…").
    // "MEASURES  Own CB FB DM CM W AM ST": picks League.Lens. GK is left out: keeper measures mean nothing
    // for outfield peers. Clicks only set the lens; each panel rebuilds in its own Update tick.
    internal static VisualElement LensChips(VisualElement parent, List<object> keep)
    {
        var row = Row(parent);
        row.style.alignItems = Align.Center;
        row.style.flexShrink = 0;
        row.style.marginLeft = 16;
        var cap = Lbl(row, "Measures", 12, Muted);
        cap.style.marginRight = 4;
        Chip(row, "Own position", null, keep);
        foreach (var t in League.Templates) if (t.Short != "GK") Chip(row, t.Short, t, keep);
        // 0.8.1 (WTS idea 8): one chip for the role lenses; each click moves to the next role, after the last back to
        // the player's own position (one chip, so the row grows by one button, not eleven)
        bool onRole = League.IsRole(League.Lens);
        ChipButton(row, onRole ? $"Role: {League.Lens.Name}" : "Roles", onRole, () =>
        {
            try
            {
                int i = System.Array.IndexOf(League.Roles, League.Lens);
                League.SetLens(i + 1 < League.Roles.Length ? League.Roles[i + 1] : null);
                Poke();
            }
            catch (Exception e) { Note("lens: " + e.Message); }
        }, keep);
        return row;
    }

    private static void Chip(VisualElement row, string text, League.Template t, List<object> keep) =>
        ChipButton(row, text, League.Lens == t, () => { try { League.SetLens(t); Poke(); } catch (Exception e) { Note("lens: " + e.Message); } }, keep);

    // 0.9.4 (owner 21 Dec 21:09: "Can the attached scroll wheel be fixed in the data hub"): a list's scroll bar as a thin
    // slate line at its right edge, in place of Unity's own grey bar with arrow buttons (the game gives a plain ScrollView
    // no style). The list keeps Gutter clear for it, so it never lies on a figure and nothing moves when it comes or goes.
    internal const float Gutter = 12f;

    internal static void SlimScroll(ScrollView sv)
    {
        sv.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
        sv.contentContainer.style.paddingRight = Gutter;
        try
        {
            var bar = sv.verticalScroller;
            Bare(bar);
            var s = bar.style;
            s.position = Position.Absolute; s.top = 0; s.bottom = 0; s.right = 0;
            s.width = 6; s.minWidth = 6; s.maxWidth = 6;
            foreach (var b in new VisualElement[] { bar.lowButton, bar.highButton }) if (b != null) b.style.display = DisplayStyle.None;
            var slider = bar.slider;
            if (slider == null) return;
            Bare(slider);
            slider.style.flexGrow = 1; slider.style.width = 6; slider.style.minWidth = 6;
            // the slider's own boxes: full width, no room of their own
            foreach (var n in new[] { "unity-slider__input", "unity-base-field__input", "unity-base-slider__input", "unity-base-slider__drag-container" })
            {
                var e = slider.Q((string)null, n);
                if (e == null) continue;
                Bare(e);
                e.style.flexGrow = 1; e.style.width = 6; e.style.minWidth = 6;
            }
            var track = slider.Q("unity-tracker", (string)null);
            if (track != null)
            {
                Bare(track);
                track.style.backgroundColor = Hex(Olr.Bar);
                track.style.position = Position.Absolute;
                track.style.left = 0; track.style.width = 6; track.style.top = 0; track.style.bottom = 0; track.style.height = StyleKeyword.Auto;
                Radius(track, 4);
            }
            var edge = slider.Q("unity-dragger-border", (string)null);
            if (edge != null) edge.style.display = DisplayStyle.None;
            var grip = slider.Q("unity-dragger", (string)null);
            if (grip != null)
            {
                Bare(grip);
                grip.style.left = 0; grip.style.width = 6; grip.style.minWidth = 6;
                grip.style.backgroundColor = Hex(Olr.EdgeStrong);
                Radius(grip, 4);
                Tip.Hot(grip, Hex(Olr.EdgeStrong), Hex(Olr.ActionEdge), Hex(Olr.EdgeStrong), Hex(Olr.ActionEdge));
            }
        }
        catch (Exception e) { Note("scroll bar left as it is: " + e.Message); }
    }

    // No background, picture, border, margin or padding of Unity's.
    private static void Bare(VisualElement e)
    {
        var s = e.style;
        s.backgroundColor = new Color(0, 0, 0, 0);
        s.backgroundImage = new StyleBackground(StyleKeyword.None);
        s.borderLeftWidth = 0; s.borderRightWidth = 0; s.borderTopWidth = 0; s.borderBottomWidth = 0;
        s.marginLeft = 0; s.marginRight = 0; s.marginTop = 0; s.marginBottom = 0;
        s.paddingLeft = 0; s.paddingRight = 0; s.paddingTop = 0; s.paddingBottom = 0;
    }

    // A small Outlier toggle button (lens chips, view switches).
    internal static Button ChipButton(VisualElement row, string text, bool on, System.Action a, List<object> keep)
    {
        var b = new Button(Lent.Press(a, keep)) { text = text };
        b.style.marginLeft = 4; b.style.marginRight = 0; b.style.marginTop = 0; b.style.marginBottom = 0;
        b.style.paddingLeft = 9; b.style.paddingRight = 9; b.style.paddingTop = 0; b.style.paddingBottom = 0;
        b.style.height = 22;
        b.style.minWidth = 34;
        b.style.fontSize = 12;
        b.style.unityTextAlign = TextAnchor.MiddleCenter;
        b.style.unityFontStyleAndWeight = on ? FontStyle.Bold : FontStyle.Normal;
        b.style.color = on ? Text : Soft;
        b.style.backgroundColor = on ? Hex(Olr.Action) : Hex(Olr.Tile);
        b.style.backgroundImage = new StyleBackground(StyleKeyword.None);
        Border(b, 1, on ? Hex(Olr.ActionEdge) : Hex(Olr.Edge));
        Radius(b, 4);
        row.Add(b);
        if (on) Tip.Hot(b, Hex(Olr.Action), Hex(Olr.EdgeStrong), Hex(Olr.ActionEdge), Hex(Olr.MainEdge));
        else Tip.Hot(b, Hex(Olr.Tile), Hex(Olr.Lifted), Hex(Olr.Edge), Hex(Olr.ActionEdge));
        return b;
    }

    // TEMPLATE column: the player's own template, plus the lens while one is on ("Centre-back · as DM").
    private static string TemplateText(League.Template t) =>
        t == null ? "-" : League.Lens == null || League.Lens == t ? t.Name
            // a role cut "Attacking mid · as BWM" in the 170 column: the short forms then ("AM · as BWM")
            : League.IsRole(League.Lens) ? $"{t.Short} \u00b7 as {League.Lens.Short}" : $"{t.Name} \u00b7 as {League.Lens.Short}";

    // Look again on the next tick (the lens changed).
    internal static void Poke() { _next = 0; }

    // A player's name as FM's own link (owner 13 Dec 19:54: click opens the profile, hover shows the
    // player card, as on FM's screens). FM's name strings carry the link data ("\x01<data>\x02Name\x01");
    // an SIText with embedded links turns that into FM's own link with its click and hover. Plain label
    // when the string has no link data.
    // 0.9.6: FM writes a link's words in a text style with a colour of its own (white), over the element's: the colour goes
    // round the words themselves ("\x01<link data>\x02<words>\x01").
    private static string Inked(string raw, uint c)
    {
        int a = raw.IndexOf('\x02'), b = raw.IndexOf('\x01', a + 1);
        return b <= a + 1 ? raw : raw.Substring(0, a + 1) + "<color=#" + c.ToString("X6") + ">" + raw.Substring(a + 1, b - a - 1) + "</color>" + raw.Substring(b);
    }

    internal static TextElement NameLink(VisualElement parent, string raw, string clean, float size, Color col, bool bold = false, uint? ink = null)
    {
        if (string.IsNullOrEmpty(raw) || raw.IndexOf('\x02') < 0) return Lbl(parent, clean, size, col, bold);
        SI.Bindable.SIText t = null;
        try
        {
            t = new SI.Bindable.SIText();
            t.AddToClassList("sitext");
            t.EnableEmbeddedLinks = true;
            t.style.fontSize = size;
            t.style.color = col;
            t.style.unityFontStyleAndWeight = bold ? FontStyle.Bold : FontStyle.Normal;
            t.style.marginLeft = 0; t.style.marginRight = 0; t.style.marginTop = 0; t.style.marginBottom = 0;
            t.style.paddingLeft = 0; t.style.paddingRight = 0; t.style.paddingTop = 0; t.style.paddingBottom = 0;
            t.style.unityTextAlign = TextAnchor.MiddleLeft;
            parent.Add(t);
            t.SetText(ink is { } c ? Inked(raw, c) : raw);
            return t;
        }
        catch (Exception e)
        {
            // 0.7.83 (second review): a link text that failed after it went in is taken out again (it stayed, empty, beside
            // the plain name)
            try { t?.RemoveFromHierarchy(); } catch { }
            Note("namelink: " + e.Message);
            return Lbl(parent, clean, size, col, bold);
        }
    }

    internal static TextElement Fill(TextElement l)
    {
        Clip(l);
        l.style.flexGrow = 1; l.style.flexBasis = 0;
        return l;
    }

    internal static Label Fill(Label l)
    {
        Clip(l);
        l.style.flexGrow = 1;
        l.style.flexBasis = 0;
        return l;
    }

    internal static VisualElement Row(VisualElement parent)
    {
        var r = new VisualElement();
        r.style.flexDirection = FlexDirection.Row;
        parent.Add(r);
        return r;
    }

    internal static Label Lbl(VisualElement parent, string text, float size, Color col, bool bold = false)
    {
        var l = new Label(text ?? "");
        l.style.fontSize = size >= 11 ? Mathf.Floor(size + 0.01f) : size;      // whole units, as the drawn pages (Bx.Size)
        l.style.color = col;
        l.style.marginLeft = 0; l.style.marginRight = 0; l.style.marginTop = 0; l.style.marginBottom = 0;
        l.style.paddingLeft = 0; l.style.paddingRight = 0; l.style.paddingTop = 0; l.style.paddingBottom = 0;
        if (bold) l.style.unityFontStyleAndWeight = FontStyle.Bold;
        l.pickingMode = PickingMode.Ignore;
        parent.Add(l);
        return l;
    }

    // A heading, in FM's condensed face and the colour every page's have: Olr.HeadSize for a panel's own, Olr.SubSize for one within it
    internal static Label HeadLbl(VisualElement parent, string text, float size = Olr.SubSize)
    {
        var l = Lbl(parent, (text ?? "").ToUpperInvariant(), size, Hex(Olr.Accent));
        l.AddToClassList("thematic-sm"); l.style.unityFontStyleAndWeight = FontStyle.Normal;       // that face is a bold one already
        l.style.whiteSpace = WhiteSpace.NoWrap; l.style.flexShrink = 0;
        return l;
    }

    // The name over a column of figures: small, grey and in sentence case, as the drawn pages' tables have theirs
    internal static Label ColLbl(VisualElement parent, string text)
    {
        var l = Lbl(parent, Olr.Words(text), Olr.ColSize, Hex(Olr.Mute));
        l.style.whiteSpace = WhiteSpace.NoWrap;
        return l;
    }

    private static void Abs(VisualElement e, float left, float top)
    {
        e.style.position = Position.Absolute;
        e.style.left = left;
        e.style.top = top;
    }

    internal static void Radius(VisualElement e, float r)
    {
        e.style.borderTopLeftRadius = r; e.style.borderTopRightRadius = r; e.style.borderBottomLeftRadius = r; e.style.borderBottomRightRadius = r;
    }

    internal static void Border(VisualElement e, float w, Color c)
    {
        e.style.borderTopWidth = w; e.style.borderBottomWidth = w; e.style.borderLeftWidth = w; e.style.borderRightWidth = w;
        e.style.borderTopColor = c; e.style.borderBottomColor = c; e.style.borderLeftColor = c; e.style.borderRightColor = c;
    }

    // The owner 21 Dec 21:09: "I don't like how 'tile-y' the UI is. I like organised but neat". Outlier's Data Hub screens are one
    // sheet: a section is its heading under a thin line, with room round it, no box and no fill of its own. A table inside a
    // section keeps a soft ground of its own (his 13 Dec rule: a table inside a larger part is set apart), without an outline.
    internal const float SectionPad = 12f;
    internal static void Section(VisualElement p)
    {
        p.style.borderTopWidth = 1; p.style.borderTopColor = Line;
        p.style.paddingLeft = SectionPad; p.style.paddingRight = SectionPad; p.style.paddingTop = 12;
    }

    // The owner 21 Dec 23:02: "I think I need dividers in screens such as this - without looking tiled". Parts side by side in
    // a row have one thin line in the gap between them, short of the parts' own top line and foot, so nothing closes into a
    // box. It takes the gap's place: call it between the two parts, with no margins of their own there.
    internal static VisualElement Divider(VisualElement row, float gap)
    {
        var d = new VisualElement();
        d.pickingMode = PickingMode.Ignore;
        var s = d.style;
        s.width = 1; s.flexShrink = 0; s.alignSelf = Align.Stretch;
        s.marginLeft = (gap - 1f) / 2f; s.marginRight = (gap - 1f) / 2f; s.marginTop = 14; s.marginBottom = 8;
        s.backgroundColor = Divide;
        row.Add(d);
        return d;
    }

    internal static void TableGround(VisualElement t)
    {
        Radius(t, 6);
        t.style.overflow = Overflow.Hidden;
        t.style.backgroundColor = Hex(Olr.Well);
    }

    private static VisualElement Panel(VisualElement row, string caption, string heading, string chip)
    {
        var p = new VisualElement();
        p.style.flexGrow = 1;
        p.style.flexBasis = 0;
        Section(p);
        p.style.paddingBottom = 14;
        p.style.overflow = Overflow.Hidden;
        row.Add(p);
        var top = Row(p);
        top.style.justifyContent = Justify.SpaceBetween;
        top.style.alignItems = Align.Center;
        top.style.minHeight = 24;
        var capRow = Row(top);
        capRow.style.alignItems = Align.Center;
        capRow.style.flexShrink = 1;
        capRow.style.minWidth = 0;
        var accent = new VisualElement();
        accent.style.width = 3; accent.style.height = 12; accent.style.marginRight = 8; accent.style.flexShrink = 0;
        accent.style.backgroundColor = Hex(Olr.Accent);
        capRow.Add(accent);
        var cap = HeadLbl(capRow, caption);
        Clip(cap);
        cap.style.marginRight = 10;
        if (!string.IsNullOrEmpty(chip)) ChipEl(top, chip);
        if (!string.IsNullOrEmpty(heading)) Lbl(p, heading, 16, Text).style.marginTop = 2;
        return p;
    }

    private static VisualElement Canvas(VisualElement parent, float w, float h)
    {
        var c = new VisualElement();
        c.style.width = w;
        c.style.height = h;
        c.style.flexShrink = 0;
        parent.Add(c);
        return c;
    }

    private static VisualElement ChipEl(VisualElement parent, string text)
    {
        var chip = Row(parent);
        chip.style.flexShrink = 0;
        if (string.IsNullOrEmpty(text)) { chip.style.display = DisplayStyle.None; return chip; }
        string t = text.ToLowerInvariant();
        Color dot = t.Contains("much better") ? Charts.BandTop : t.Contains("better") ? Charts.BandGood : t.Contains("worse") ? Charts.BandLow : Muted;
        chip.style.alignSelf = Align.FlexStart;
        chip.style.alignItems = Align.Center;
        chip.style.paddingTop = 4; chip.style.paddingBottom = 4;   // 21 Dec: a dot and its words, no box
        var d = new VisualElement();
        d.style.width = 8; d.style.height = 8; d.style.marginRight = 8;
        d.style.backgroundColor = dot;
        Radius(d, 4);
        chip.Add(d);
        Lbl(chip, text, 13, Text);
        return chip;
    }

    // A sample of the dotted median line for a graph's key; faint: of the 25% and 75% lines
    internal static void DotKey(VisualElement parent, float left, bool faint = false)
    {
        var ln = new VisualElement { pickingMode = PickingMode.Ignore };
        ln.style.width = 18; ln.style.height = 2.4f; ln.style.marginLeft = left; ln.style.marginRight = 7; ln.style.flexShrink = 0;
        ln.style.flexDirection = FlexDirection.Row; ln.style.justifyContent = Justify.SpaceBetween;
        for (int i = 0; i < 4; i++)
        {
            var d = new VisualElement { pickingMode = PickingMode.Ignore };
            d.style.width = 2.4f; d.style.height = 2.4f; d.style.backgroundColor = faint ? QuarterInk : MedianInk; Radius(d, 1.2f);
            ln.Add(d);
        }
        parent.Add(ln);
    }

    // Painter2D drawing on an element; the delegate is kept alive with the screen.
    internal static void Paint(VisualElement e, Action<Painter2D, Rect> draw, List<object> keep = null)
    {
        Action<MeshGenerationContext> a = ctx =>
        {
            try { draw(ctx.painter2D, e.contentRect); }
            catch (Exception ex) { Note("keyfindings: draw failed: " + ex.Message); }
        };
        e.generateVisualContent = Lent.Brush(a, keep ?? Keep);
        e.MarkDirtyRepaint();
    }

    private static void Sector(Painter2D p, Vector2 c, float r0, float r1, float a0, float a1, Color col)
    {
        p.fillColor = col;
        p.BeginPath();
        p.Arc(c, r0, Angle.Degrees(a0), Angle.Degrees(a1));
        p.Arc(c, r1, Angle.Degrees(a1), Angle.Degrees(a0), ArcDirection.CounterClockwise);
        p.ClosePath();
        p.Fill();
    }

    // The median's line on every graph, and the fainter 25% and 75% of an opened one: round dots, all in one path and one fill
    internal static readonly Color MedianInk = new(1f, 1f, 1f, 0.95f), QuarterInk = new(1f, 1f, 1f, 0.55f);
    internal static void Dotted(Painter2D p, Vector2 a, Vector2 b, Color ink, float size = 2.2f, float gap = 5f)
    {
        float len = Vector2.Distance(a, b); if (!(len >= 1f)) return;
        int n = Mathf.Max(2, Mathf.RoundToInt(len / gap));
        p.fillColor = ink; p.BeginPath();
        for (int i = 0; i < n; i++) Spot(p, Vector2.Lerp(a, b, (i + 0.5f) / n), size / 2f);
        p.Fill();
    }
    internal static void DottedArc(Painter2D p, Vector2 c, float r, float from, float to, Color ink, float size = 2.2f, float gap = 5f)
    {
        if (!(r > 1f)) return;
        int n = Mathf.Max(1, Mathf.RoundToInt(r * (to - from) * Mathf.Deg2Rad / gap));
        p.fillColor = ink; p.BeginPath();
        for (int i = 0; i < n; i++) { float a = (from + (to - from) * (i + 0.5f) / n) * Mathf.Deg2Rad; Spot(p, new Vector2(c.x + r * Mathf.Cos(a), c.y + r * Mathf.Sin(a)), size / 2f); }
        p.Fill();
    }
    // A crowd of dots alike, sixty to a fill: a big league's defenders are some 150, slow as fills of their own
    internal static void Crowd(Painter2D p, List<Vector2> at, float r, Color ink)
    {
        p.fillColor = ink;
        for (int i = 0; i < at.Count;)
        {
            p.BeginPath();
            for (int end = Math.Min(at.Count, i + 60); i < end; i++)
            {
                if (r < 3f) { Spot(p, at[i], r); continue; }
                for (int k = 0; k < 12; k++) { var q = new Vector2(at[i].x + r * Round12[k].X, at[i].y + r * Round12[k].Y); if (k == 0) p.MoveTo(q); else p.LineTo(q); }
                p.ClosePath();
            }
            p.Fill();
        }
    }
    internal const int CrowdFrom = 150;
    private static readonly (float X, float Y)[] Round12 = Enumerable.Range(0, 12).Select(k => ((float)Math.Cos(k * Math.PI / 6), (float)Math.Sin(k * Math.PI / 6))).ToArray();
    // a dot of two units: eight corners are round enough
    private static void Spot(Painter2D p, Vector2 c, float r)
    {
        float k = r * 0.414f;
        p.MoveTo(new Vector2(c.x - k, c.y - r)); p.LineTo(new Vector2(c.x + k, c.y - r)); p.LineTo(new Vector2(c.x + r, c.y - k)); p.LineTo(new Vector2(c.x + r, c.y + k));
        p.LineTo(new Vector2(c.x + k, c.y + r)); p.LineTo(new Vector2(c.x - k, c.y + r)); p.LineTo(new Vector2(c.x - r, c.y + k)); p.LineTo(new Vector2(c.x - r, c.y - k)); p.ClosePath();
    }

    internal static void Dashed(Painter2D p, Vector2 a, Vector2 b)
    {
        float len = Vector2.Distance(a, b);
        if (len < 1) return;
        var dir = (b - a) / len;
        for (float t = 0; t < len; t += 8)
        {
            p.BeginPath();
            p.MoveTo(a + dir * t);
            p.LineTo(a + dir * Mathf.Min(t + 4, len));
            p.Stroke();
        }
    }

    // Our team's name, for the header and the scatter label.
    private static string _team;
    internal static string Team => _team ?? "";
    private static bool _asked;
    public static void AskTeam()
    {
        ClubTint.Tick();
        if (_asked || Fm.B == null) return;
        _asked = true;
        try { Fm.Once("human.Team.Name", v => { string t = Fm.Text(v?.AsString() ?? ""); if (string.IsNullOrWhiteSpace(t) || t == _team) return; _team = t; _sig = null; }); }
        catch (Exception e) { Note("keyfindings: team name: " + e.Message); }
    }

    private static void Note(string s)
    {
        if (_notes++ < 60) Out.Line(s);
    }
}
