using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using FM.UI;
using Il2CppInterop.Runtime;
using SI.Bindable;
using SI.Bindable.Charts;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;

namespace Outlier;

// Team / Player Analytics: a clicked tile opens as Outlier's own full view over the whole tab area
// (Nathan 13 Dec 20:05: "When clicked, I want them to expand to the space in red, with navigation
// buttons where green ... follow a similar theme to we've got and be a high standard").
//
// FM's small centred card is not opened for the tiles drawn here (scatter graphs and analysis spider
// charts): the click is caught on its way down to the tile. Other tile kinds (bars, zone maps) still
// open FM's card. The view reads what FM already put in the tile (chart data, title, verdict, summary),
// sits beside FM's tab switch pinned over its rectangle (as Key Findings does), and has Back,
// Previous and Next at the top left. Nothing here writes game data.
internal static class Expand
{
    private const string RootName = "olr-expand";
    private const string SwitchName = "DataHubTabsContent";
    private static readonly string[] GridNames = { "ScalableBindableGridLayoutElement_TeamAnalysis", "ScalableBindableGridLayoutElement_PlayerAnalytics" };

    private static VisualElement _switch, _host, _root, _bar, _body;
    private static VisualElement _grid, _tile, _pendingGrid, _pendingTile, _downTile;
    private static readonly Dictionary<IntPtr, VisualElement> Hooked = new();
    private static readonly List<object> HookKeep = new();
    private static readonly List<object> Keep = new();
    private static string _sig;
    private static float _readAt, _hookAt, _repinAt;
    private static Rect _lastRect;
    private static int _notes;
    private static bool _refsDumped, _closeAsked;

    // ---- model --------------------------------------------------------------------

    private sealed class Pt
    {
        public Vector2 V;
        public bool Own;
        public string Name = "", Raw;
        public int RankX, RankY;
    }

    private sealed class Sc
    {
        public readonly List<Pt> Pts = new();
        public float XLo, XHi, YLo, YHi, XM, YM;
        public string XLabel = "", YLabel = "";
        public readonly List<(int Zone, string X, string Y, int Score)> Quads = new();
    }

    private sealed class Model
    {
        public string Caption = "", Comp = "", Summary = "", Chip = "";
        public List<Stat> Stats;
        public Sc Scatter;
        public string Sig;
    }

    // ---- finding the Data Hub ---------------------------------------------------------

    // From KeyFindings.Notice (every FM spider chart as it draws): the Data Hub's tab switch.
    public static void NoticeSwitch(VisualElement sw)
    {
        if (sw == null || sw.name != SwitchName) return;
        if (_switch != null && _switch.Pointer == sw.Pointer) return;
        Close("new Data Hub");
        DropNames();
        _root?.RemoveFromHierarchy();
        _root = null;
        _elsewhere = false;
        _switch = sw;
        _host = sw.hierarchy.parent;
        _hookAt = 0;
        Note($"expand: Data Hub tab switch found (in #{_host?.name})");
    }

    // ---- FM's own popup (0.7.0 in game: FM opened its card before our click catch saw anything) ----
    //
    // FM's tile popup is a card (BaseCardTemplateImpl) with the tile's chart in it. When one opens over
    // Team / Player Analytics, Outlier's view takes its place: FM's card is made invisible (it stays open,
    // so FM's own closing still works: clicking outside closes it, and our view with it), and our view is
    // put in the card's layer, over the tab area. Back asks FM's card to close.

    public static void Install(HarmonyLib.Harmony h)
    {
        void Post(System.Reflection.MethodBase m, string name)
        {
            try
            {
                if (m == null) { Out.Line($"expand: {name} not found"); return; }
                h.Patch(m, postfix: new HarmonyLib.HarmonyMethod(typeof(Expand), nameof(CardPostfix)));
            }
            catch (Exception e) { Out.Line($"expand: could not watch {name}: {e.Message}"); }
        }
        Post(HarmonyLib.AccessTools.Method(typeof(BaseCardTemplateImpl), nameof(BaseCardTemplateImpl.OnContentCloned)), "card content");
        Post(HarmonyLib.AccessTools.Method(typeof(BaseCardTemplateImpl), nameof(BaseCardTemplateImpl.BuildContent)), "card build");
        try
        {
            h.Patch(HarmonyLib.AccessTools.Method(typeof(FMScatterChart), nameof(FMScatterChart.SetFMScatterChartData)),
                postfix: new HarmonyLib.HarmonyMethod(typeof(Expand), nameof(ScatterPostfix)));
        }
        catch (Exception e) { Out.Line("expand: could not watch scatter data: " + e.Message); }
        Out.Line("expand: watching FM's cards");
    }

    private static void CardPostfix(BaseCardTemplateImpl __instance)
    {
        try { NoticeCard(__instance); } catch { }
        Fade.Card(__instance);
    }

    private static void ScatterPostfix(FMScatterChart __instance)
    {
        try { NoticeChart(__instance); } catch { }
        // 0.7.37 (D07, B7): the Data Hub's switch was only ever found from a SPIDER chart (KeyFindings.Notice).
        // Opened straight onto Player Analytics (scatters only) nothing drew a spider, so the switch, the
        // section bar, the picker and tile expansion never started. Scatter charts now find it too.
        try
        {
            var e = (VisualElement)__instance;
            for (int i = 0; i < 60 && e != null; i++, e = e.hierarchy.parent)
            {
                if (e.name == RootName || e.name == "olr-expand" || e.name == "olr-keyfindings") return;
                if (e.name == SwitchName) { if (_switch == null || _switch.Pointer != e.Pointer) Note("expand: Data Hub switch found from a scatter chart"); NoticeSwitch(e); return; }
            }
        }
        catch { }
    }

    private static readonly Dictionary<IntPtr, (VisualElement El, float At)> Cards = new();
    private static readonly HashSet<IntPtr> NotInCard = new();
    private static float _cardAt;

    // 0.7.63 (B59: "expand" 92 ms and 58 ms on opening a player's profile, 13 "matched no tile" cards in one session):
    // FM builds a card for many pizzas that are simply part of a page (the profile's attribute pizza, Key Findings'
    // tiles), and every one of them sent Outlier through the whole screen, up to 3 times, looking for an analytics
    // grid. FM opens a tile's card for a click on that tile, so a card is now looked at only if a left click came
    // in the 2 s before it, and the click's own element says which tile and grid (walking up from it, nothing is
    // searched). Any other card is FM's and is left alone at once.
    private const float ClickWindow = 2f;
    private static VisualElement _downEl;
    private static float _downAt = -100f;
    private static int _skipped;
    private static readonly HashSet<IntPtr> ClickRoots = new();
    private static readonly Dictionary<IntPtr, (VisualElement Grid, VisualElement Tile)> Clicks = new();

    // From Census.Seen: every panel Outlier meets (at most 4) gets one root listener that remembers the last left click.
    internal static void WatchClicks(VisualElement root)
    {
        if (root == null || ClickRoots.Contains(root.Pointer)) return;
        ClickRoots.Add(root.Pointer);
        try
        {
            Action<PointerDownEvent> down = e =>
            {
                try
                {
                    if (e.button != 0) return;
                    _downEl = e.target?.TryCast<VisualElement>();
                    _downAt = Time.realtimeSinceStartup;
                }
                catch { }
            };
            var dd = DelegateSupport.ConvertDelegate<EventCallback<PointerDownEvent>>(down);
            HookKeep.Add(down); HookKeep.Add(dd);
            root.RegisterCallback<PointerDownEvent>(dd, TrickleDown.TrickleDown);
            Note($"expand: watching clicks on #{root.name} (a tile's card is recognised by the click that opened it)");
        }
        catch (Exception e) { Note("expand: click watch: " + e.Message); }
    }

    private static void NoticeCard(VisualElement card)
    {
        if (card == null || Cards.ContainsKey(card.Pointer)) return;
        float now = Time.realtimeSinceStartup;
        // a card built with no click just before it is part of a page, not a tile's card (until the first click is
        // seen, every card is looked at as before: the click watch may not be on its panel)
        if ((_downEl == null || now - _downAt > ClickWindow) && _downAt > 0f) { _skipped++; return; }
        if (Cards.Count > 40) Cards.Clear();
        Cards[card.Pointer] = (card, now);
    }

    // The tile and grid under the last click: the nearest tile container above the clicked element (as Tiles() finds
    // a tile from its chart) and the grid around it: the Data Hub's shown grid when the tile is in it, else the
    // outermost GridSelector above the tile (the one the old whole-screen search took). Nulls if the click wasn't
    // on a tile in a grid.
    private static (VisualElement Grid, VisualElement Tile) Clicked(VisualElement el)
    {
        VisualElement tile = null, grid = null;
        var shown = ShownGrid();
        int up = 0;
        for (var a = el; a != null && up < 120; a = a.hierarchy.parent, up++)
        {
            if (a.name == RootName || a.name == "olr-keyfindings") return (null, null);
            if (tile == null) { if (a.name == "layout-tile-base-container") tile = a; continue; }
            if (shown != null && a.Pointer == shown.Pointer) return (shown, tile);
            if (a.TryCast<GridSelector>() != null) grid = a;
        }
        return (grid, tile);
    }

    // From the scatter postfix and KeyFindings.Notice (spider charts): a chart inside one of FM's cards.
    public static void NoticeChart(VisualElement chart)
    {
        if (chart == null || NotInCard.Contains(chart.Pointer)) return;
        Census.Seen(chart);   // 0.7.63: its panel's clicks are watched from the first chart on
        for (var a = chart.hierarchy.parent; a != null; a = a.hierarchy.parent)
        {
            if (a.name == RootName || a.name == "olr-keyfindings") break;
            if (a.TryCast<BaseCardTemplateImpl>() != null) { NoticeCard(a); return; }
        }
        if (NotInCard.Count > 5000) NotInCard.Clear();
        NotInCard.Add(chart.Pointer);
    }

    private static VisualElement ShownGrid()
    {
        if (_switch == null || _host == null) return null;
        for (int i = 0; i < _switch.hierarchy.childCount; i++)
        {
            var c = _switch.hierarchy[i];
            if (c != null && GridNames.Contains(c.name) && c.panel != null && Displayed(c, _host)) return c;
        }
        return null;
    }

    private static bool IsAncestor(VisualElement a, VisualElement of)
    {
        for (var e = of; e != null; e = e.hierarchy.parent) if (e.Pointer == a.Pointer) return true;
        return false;
    }

    private static uint _readHv;
    private static float _readHvAt;

    // Cards that came just after a click (NoticeCard): the click's tile is checked against the card's chart; the click's
    // grid is searched only if that tile doesn't match, once per card.
    private static void TryCards(float now)
    {
        List<IntPtr> drop = null;
        foreach (var kv in Cards)
        {
            var (card, at) = kv.Value;
            try
            {
                if (card.panel == null || now - at > 15f) { (drop ??= new()).Add(kv.Key); continue; }
                if (_switch != null && IsAncestor(card, _switch)) { (drop ??= new()).Add(kv.Key); continue; }   // a card inside the Data Hub's own pages
                if (!Clicks.TryGetValue(kv.Key, out var hit))
                {
                    hit = _downEl != null && _downEl.panel != null && at - _downAt <= ClickWindow ? Clicked(_downEl) : (null, null);
                    // no click seen yet this session (the click watch not on this panel): the Data Hub's shown grid,
                    // searched for the card's chart as before 0.7.63
                    if (hit.Tile == null && _downAt <= 0f) { var sg = ShownGrid(); if (sg != null) hit = (sg, null); }
                    if (Clicks.Count > 40) Clicks.Clear();
                    Clicks[kv.Key] = hit;
                }
                if (hit.Grid == null || (hit.Tile == null && _downAt > 0f)) { (drop ??= new()).Add(kv.Key); continue; }   // the click wasn't on an analytics tile
                if (!Displayed(card, null)) continue;
                var chart = ChartIn(card);
                if (chart == null) { if (now - at > 1.5f) (drop ??= new()).Add(kv.Key); continue; } // FM fills the card a frame or two later; a card with no chart by 1.5 s is not an analytics card (0.7.59: was polled for 15 s)
                (drop ??= new()).Add(kv.Key);   // decided now, either way
                var grid = hit.Grid;
                if (grid.panel == null) continue;
                string want = Fingerprint(chart);
                var c0 = want == null || hit.Tile == null ? null : ChartIn(hit.Tile);
                var tile = c0 != null && Fingerprint(c0) == want ? hit.Tile : Match(grid, chart);
                if (tile == null)
                {
                    Note($"expand: FM card with a {chart.GetType().Name} matched no tile on #{grid.name}; left as FM's");
                    continue;
                }
                var shown = ShownGrid();
                if (shown == null || grid.Pointer != shown.Pointer)
                {
                    // Not the Data Hub: a player's own Player Analytics (profile > Performance) and other analytics grids
                    // open the same FM card (Nathan 22:52: lay it out like the Data Hub view).
                    var pin = PinFor(grid);
                    Note($"expand: card's tile found from the click in a {grid.GetType().Name} outside the Data Hub (#{pin.name} {pin.worldBound.width:0}x{pin.worldBound.height:0})");
                    UseContext(pin);
                }
                Open(grid, tile, card);
                break;
            }
            catch (Exception e) { (drop ??= new()).Add(kv.Key); Note("expand: card: " + e.Message); }
        }
        if (drop != null) foreach (var k in drop) { Cards.Remove(k); Clicks.Remove(k); }
    }

    // The analytics panel around a grid: the outermost ancestor (up to 6 levels) still well inside the screen.
    private static VisualElement PinFor(VisualElement grid)
    {
        var tb = grid.panel.visualTree.worldBound;
        VisualElement pin = grid.hierarchy.parent ?? grid;
        int up = 0;
        for (var a = grid.hierarchy.parent; a != null && up < 6; a = a.hierarchy.parent, up++)
        {
            var r = a.worldBound;
            if (float.IsNaN(r.width) || r.width > tb.width * 0.97f || r.height > tb.height * 0.85f) break;
            pin = a;
        }
        return pin;
    }

    // Our view now belongs to another screen's analytics panel (it covers that panel, as it covers the
    // Data Hub's tab area there).
    private static void UseContext(VisualElement pin)
    {
        if (pin == null || (_switch != null && _switch.Pointer == pin.Pointer)) return;
        Close("other analytics panel");
        DropNames();
        _root?.RemoveFromHierarchy();
        _root = null;
        _switch = pin;
        _host = pin.hierarchy.parent ?? pin;
        _elsewhere = true;
        _tabsMarked = IntPtr.Zero;
    }

    private static bool _elsewhere;
    internal static VisualElement DataHubSwitch => _elsewhere ? null : _switch;

    // 0.7.64: Outlier's opened-tile view is up (the visuals band hides under it).
    internal static bool ViewUp
    {
        get { try { return _tile != null && _root != null && _root.panel != null && _root.style.display.value == DisplayStyle.Flex; } catch { return false; } }
    }

    private static VisualElement ChartIn(VisualElement root)
    {
        foreach (var e in Walk(root))
        {
            var sc = e.TryCast<FMScatterChart>();
            if (sc != null) { var d = sc.ChartData?.DataPoints; if (d != null && d.Count > 0) return sc; continue; }
            var sp = e.TryCast<FMSpiderChart>();
            if (sp != null) { var st = KeyFindings.Stats(sp); if (st != null && st.Count >= 3) return sp; }
        }
        return null;
    }

    // The tile whose chart holds the same numbers as the card's.
    private static VisualElement Match(VisualElement grid, VisualElement chart)
    {
        string want = Fingerprint(chart);
        if (want == null) return null;
        foreach (var t in Tiles(grid))
        {
            var c = ChartIn(t);
            if (c != null && Fingerprint(c) == want) return t;
        }
        return null;
    }

    private static string Fingerprint(VisualElement chart)
    {
        var sb = new StringBuilder();
        var sc = chart.TryCast<FMScatterChart>();
        if (sc != null)
        {
            var d = sc.ChartData?.DataPoints;
            if (d == null) return null;
            sb.Append("sc").Append(d.Count);
            for (int i = 0; i < d.Count && i < 6; i++) { var p = d[i]; if (p != null) sb.Append('|').Append(p.Value.x.ToString("R", CultureInfo.InvariantCulture)).Append(',').Append(p.Value.y.ToString("R", CultureInfo.InvariantCulture)); }
            return sb.ToString();
        }
        var sp = chart.TryCast<FMSpiderChart>();
        var st = sp == null ? null : KeyFindings.Stats(sp);
        if (st == null) return null;
        sb.Append("sp").Append(st.Count);
        foreach (var s in st) sb.Append('|').Append(s.Subj.ToString("R", CultureInfo.InvariantCulture));
        return sb.ToString();
    }

    private static int _skipNoted, _skipNotes;

    public static void Tick(float now)
    {
        if (_skipped >= _skipNoted + 10 && _skipNotes < 3) { _skipNotes++; _skipNoted = _skipped; Note($"expand: {_skipped} FM cards so far came with no click just before them (part of a page): left alone, nothing searched"); }
        TickOrphan(now);
        try { CheckFit(); } catch { _fitNoted = true; }
        if (_switch == null)
        {
            // No Data Hub on screen: FM cards from other analytics panels are still taken over.
            if (Cards.Count > 0 && now >= _cardAt) { _cardAt = now + 0.05f; TryCards(now); }
            if (_switch == null) return;
        }
        if (_switch.panel == null || _host == null || _host.panel == null)
        {
            DropCard(now);
            Close("Data Hub left the screen");
            DropNames();
            _root?.RemoveFromHierarchy();
            _root = null;
            _switch = _host = null;
            _elsewhere = false;
            Hooked.Clear();
            return;
        }
        if (now >= _hookAt)
        {
            _hookAt = now + 1f;
            MarkTabs();
            int n = _switch.hierarchy.childCount;
            for (int i = 0; i < n; i++)
            {
                var c = _switch.hierarchy[i];
                if (c != null && GridNames.Contains(c.name) && !Hooked.ContainsKey(c.Pointer)) Hook(c);
            }
        }
        if (_pendingTile != null)
        {
            var g = _pendingGrid; var t = _pendingTile;
            _pendingGrid = _pendingTile = null;
            Open(g, t, _card);
        }
        if (_tile == null && Cards.Count > 0 && now >= _cardAt) { _cardAt = now + 0.05f; TryCards(now); }
        if (_closing > 0) { Closing(now); return; }
        if (_closeAsked) { _closeAsked = false; Back(now); }
        TickTab(now);
        if (_tile == null) return;
        // 0.7.83: nothing changed in the view's panel since the last frame's checks (a still screen): the checks and the
        // pinning wait, for up to half a second (they ran every frame: 72 to 79 ms and about 3 MB a minute with a tile
        // open and the mouse still, 19 Dec)
        uint pv = Ui.Ver(_root);
        bool still = pv != 0 && pv == _stillVer && now < _stillUntil && LinkQ.Count == 0 && !_namesDue && !_openedNow;
        if (!still)
        {
            if (_card != null && (_card.panel == null || !Displayed(_card, null))) { Close("FM's card closed"); return; }
            if (_tile.panel == null || _grid.panel == null || !Displayed(_grid, _host))
            {
                // Nathan 22:13: the Data Hub tabs must work from a tile. A tab click now reaches FM's tab bar
                // (the invisible card layer lets it through); FM switches page, and our view and FM's card go.
                DropCard(now);
                Close("tile or tab no longer shown");
                return;
            }
            Enforce(now);
            // 0.7.83: no link texts in a frame that placed the graph's labels (a rename did both in one frame)
            if (!Place()) MakeLinks();
            _stillVer = Ui.Ver(_root);   // after Outlier's own changes
            _stillUntil = now + 0.5f;
        }
        // 0.7.83: the frame that puts the view up (FM's card layer let through) does not also read and build it
        // (19 Dec: one frame of 34 ms on opening a Player Analytics tile)
        if (_openedNow) { _openedNow = false; return; }
        if (now < _readAt) return;
        _readAt = now + (_sig == null ? 0.3f : 2f);
        // 0.7.59: once built, read FM's tiles again only when the screen's elements changed (or every 10 s)
        bool names = _nameDue;
        _nameDue = false;
        // 0.7.83: while names are missing, read again every 4 s for 15 s after the build, so unanswered asks are repeated
        // (they were repeated only when the screen changed, or after 10 s)
        if (!names && _m?.Scatter != null && now - _builtAt < 15f && now >= _missingAt && _m.Scatter.Pts.Exists(q => q.Name == ""))
        {
            names = true;
            _missingAt = now + 4f;
        }
        if (_sig != null && !names && !Ui.Changed(Ui.HierVer(_grid), ref _readHv, now, ref _readHvAt, 10f)) return;
        long r0 = System.Diagnostics.Stopwatch.GetTimestamp();
        var m = Read(_tile);
        _readMs = (System.Diagnostics.Stopwatch.GetTimestamp() - r0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
        if (m == null) return;
        if (m.Sig == _sig) return;
        // 0.7.83: names arriving for the points on show are written into the view (it used to be built again)
        if (_sig != null && SamePoints(_m, m)) { _sig = m.Sig; Rename(m); return; }
        _sig = m.Sig;
        Build(m);
    }

    private static uint _stillVer;
    private static float _stillUntil, _builtAt, _missingAt;
    private static double _readMs;

    // ---- catching the click (works only if FM hasn't acted on it first; the card route covers the rest) ----

    private static int _events;

    // 0.7.78 (code sweep 18 Dec): one set of listeners for every grid, finding its grid from the event. Each grid used to
    // get its own closures (kept for good in HookKeep), and they held that visit's analytics page, and everything under
    // it, for the rest of the session: one page more on every Data Hub visit.
    private static EventCallback<PointerDownEvent> _gridDown;
    private static EventCallback<PointerUpEvent> _gridUp;
    private static EventCallback<ClickEvent> _gridClick;
    private static int _hookNotes;

    private static VisualElement GridOf(UnityEngine.UIElements.EventBase e) { try { return e.currentTarget?.TryCast<VisualElement>(); } catch { return null; } }

    private static void Hook(VisualElement grid)
    {
        Hooked[grid.Pointer] = grid;
        try
        {
            if (_gridDown == null)
            {
                Action<PointerDownEvent> down = e => { try { var g = GridOf(e); if (g != null) OnDown(g, e); } catch (Exception ex) { Note("expand: down: " + ex.Message); } };
                Action<PointerUpEvent> up = e => { try { var g = GridOf(e); if (g != null) OnUp(g, e); } catch (Exception ex) { Note("expand: up: " + ex.Message); } };
                Action<ClickEvent> click = e => { try { var g = GridOf(e); if (g != null && Supported(g, e.target) != null) e.StopImmediatePropagation(); } catch { } };
                var dd = DelegateSupport.ConvertDelegate<EventCallback<PointerDownEvent>>(down);
                var ud = DelegateSupport.ConvertDelegate<EventCallback<PointerUpEvent>>(up);
                var cd = DelegateSupport.ConvertDelegate<EventCallback<ClickEvent>>(click);
                HookKeep.Add(down); HookKeep.Add(up); HookKeep.Add(click); HookKeep.Add(dd); HookKeep.Add(ud); HookKeep.Add(cd);
                _gridDown = dd; _gridUp = ud; _gridClick = cd;
            }
            grid.RegisterCallback<PointerDownEvent>(_gridDown, TrickleDown.TrickleDown);
            grid.RegisterCallback<PointerUpEvent>(_gridUp, TrickleDown.TrickleDown);
            grid.RegisterCallback<ClickEvent>(_gridClick, TrickleDown.TrickleDown);
            if (_hookNotes++ < 4) Out.Line($"expand: listening for tile clicks on #{grid.name}");   // 0.7.78: capped (was a line per visit)
        }
        catch (Exception e) { if (_hookNotes++ < 4) Out.Line($"expand: could not listen on #{grid.name}: {e.GetType().Name}: {e.Message}"); }
    }

    private static void OnDown(VisualElement grid, PointerDownEvent e)
    {
        if (e.button != 0) return;
        var tile = Supported(grid, e.target);
        if (_events++ < 8) { VisualElement t = null; try { t = e.target?.TryCast<VisualElement>(); } catch { } Note($"expand: pointer down on #{t?.name} ({t?.GetType().Name}) in #{grid.name}: {(tile != null ? "a tile Outlier draws" : "not one of ours")}"); }
        _downTile = tile;
        if (tile != null) e.StopImmediatePropagation();
    }

    private static void OnUp(VisualElement grid, PointerUpEvent e)
    {
        if (e.button != 0) return;
        var tile = Supported(grid, e.target);
        if (tile == null) { _downTile = null; return; }
        e.StopImmediatePropagation();
        if (_downTile != null && _downTile.Pointer == tile.Pointer) { _pendingGrid = grid; _pendingTile = tile; }
        _downTile = null;
    }

    // The innermost tile under a click when it is one Outlier draws (and the click isn't on a button in it).
    private static VisualElement Supported(VisualElement grid, IEventHandler target)
    {
        VisualElement el = null;
        try { el = target?.TryCast<VisualElement>(); } catch { }
        if (el == null) return null;
        for (var a = el; a != null; a = a.hierarchy.parent)
        {
            if (a.Pointer == grid.Pointer) break;
            if (IsControl(a)) return null;
            if (a.name == "layout-tile-base-container") return KindOf(a) != 0 ? a : null;
        }
        return null;
    }

    private static bool IsControl(VisualElement a)
    {
        try
        {
            if (a.TryCast<Button>() != null) return true;
            if (a.TryCast<SIFloatingPopupWidget>() != null) return true;
        }
        catch { }
        return a.ClassListContains("sibutton") || a.ClassListContains("unity-button");
    }

    // 1 = scatter, 2 = analysis spider chart, 0 = not drawn here.
    private static int KindOf(VisualElement tile)
    {
        var c = ChartIn(tile);
        return c == null ? 0 : c.TryCast<FMScatterChart>() != null ? 1 : 2;
    }

    // Every tile with a chart Outlier draws: the nearest tile container around each chart (FM nests the
    // analytics tiles inside one big block tile, so the outermost container is the whole block).
    // 0.7.78 (code sweep 18 Dec): one walk a frame: a build asked for the list two or three times (bar, pool, match).
    private static List<VisualElement> _tilesNow;
    private static IntPtr _tilesNowGrid;
    private static int _tilesFrame = -1;

    private static List<VisualElement> Tiles(VisualElement grid)
    {
        int frame = Time.frameCount;
        if (_tilesNow != null && frame == _tilesFrame && grid.Pointer == _tilesNowGrid) return _tilesNow;
        _tilesNow = TilesNow(grid);
        _tilesFrame = frame;
        _tilesNowGrid = grid.Pointer;
        return _tilesNow;
    }

    private static List<VisualElement> TilesNow(VisualElement grid)
    {
        var list = new List<VisualElement>();
        var seen = new HashSet<IntPtr>();
        foreach (var e in Walk(grid))
        {
            if (e.TryCast<FMScatterChart>() == null && e.TryCast<FMSpiderChart>() == null) continue;
            VisualElement tile = null;
            for (var a = e.hierarchy.parent; a != null && a.Pointer != grid.Pointer; a = a.hierarchy.parent)
                if (a.name == "layout-tile-base-container") { tile = a; break; }
            if (tile == null || !seen.Add(tile.Pointer)) continue;
            if (!Displayed(tile, grid) || KindOf(tile) == 0) continue;
            list.Add(tile);
        }
        return list.OrderBy(t => Mathf.Round(t.worldBound.y / 20f)).ThenBy(t => t.worldBound.x).ToList();
    }

    // ---- open / close / pin ---------------------------------------------------------------

    private static VisualElement _card;
    private static int _closing;
    private static float _closingAt;

    private static void Open(VisualElement grid, VisualElement tile, VisualElement card)
    {
        if (_card != null && card != null && _card.Pointer != card.Pointer) Close("another card");
        // Previous / Next: the view is already up; only its contents change (Nathan 22:36: "Navigating
        // between tiles should be smooth"), so no fade of the whole view and no new card set-up.
        bool switching = _tile != null && _root != null && _root.style.display.value == DisplayStyle.Flex
            && (card == null || (_card != null && _card.Pointer == card.Pointer));
        _grid = grid;
        _tile = tile;
        _sig = null;
        _readAt = 0;
        _openedNow = true;
        DropLinks();
        _lastRect = default;
        if (_root == null) MakeRoot();
        VisualElement parent = _host;
        if (card != null)
        {
            _card = card;
            Fade.Cancel(card);
            card.style.opacity = 0f;
            parent = Layer(card) ?? _host;
            if (!switching) PassThrough(card);
        }
        ListenAtRoot(_switch);
        if (_root.hierarchy.parent == null || _root.hierarchy.parent.Pointer != parent.Pointer)
        {
            _root.RemoveFromHierarchy();
            parent.hierarchy.Add(_root);
        }
        _root.style.display = DisplayStyle.Flex;
        if (!switching) { Fade.In(_root, 0.16f); _fadedTile = tile.Pointer; }
        if (_openNotes++ < 6) Note($"expand: opened a tile from #{grid.name}{(card != null ? $" in place of FM's card (our view in #{parent.name} {parent.GetType().Name})" : "")}");
    }

    // Where our view goes when it replaces a card: beside the card's full-screen layer (not inside it,
    // so our clicks don't reach FM's click-outside-to-close background).
    private static VisualElement Layer(VisualElement card)
    {
        var top = card.panel?.visualTree;
        if (top == null) return null;
        var tb = top.worldBound;
        VisualElement layer = null;
        for (var a = card; a != null && a.Pointer != top.Pointer; a = a.hierarchy.parent)
        {
            var wb = a.worldBound;
            if (wb.width >= tb.width * 0.9f && wb.height >= tb.height * 0.9f) { layer = a; break; }
        }
        return layer?.hierarchy.parent ?? layer;
    }

    // Back: ask FM's card to close (as clicking outside it does); if it won't, give FM's card back.
    private static void Back(float now)
    {
        if (_card == null || _card.panel == null) { Close("back"); return; }
        _closing = 1;
        _closingAt = now + 0.5f;
        try { _card.TryCast<BaseCardTemplateImpl>()?.OnClicked(); Note("expand: back: asked FM's card to close"); }
        catch (Exception e) { Note("expand: back: card close failed: " + e.Message); }
    }

    private static void Closing(float now)
    {
        if (_card == null || _card.panel == null || !Displayed(_card, null)) { _closing = 0; Close("back"); return; }
        if (now < _closingAt) return;
        if (_closing == 1)
        {
            _closing = 2;
            _closingAt = now + 0.5f;
            try
            {
                var ev = UnityEngine.UIElements.EventBase<NavigationCancelEvent>.GetPooled();
                _card.SendEvent(ev);
                Note("expand: back: sent cancel to FM's card");
            }
            catch (Exception e) { Note("expand: back: cancel failed: " + e.Message); }
            return;
        }
        _closing = 0;
        Note("expand: back: FM's card stayed open; showing it again so its X can close it");
        Close("back, card stayed");
    }

    private static void Close(string why)
    {
        TipWho = null;
        RestorePicking();
        if (_card != null)
        {
            try { if (_card.panel != null) _card.style.opacity = new StyleFloat(StyleKeyword.Null); } catch { }
            _card = null;
        }
        _closing = 0;
        if (_tile == null) return;
        _tile = null;
        _grid = null;
        _sig = null;
        if (_root != null) _root.style.display = DisplayStyle.None;
        _bar?.Clear();
        _body?.Clear();
        _canvas = null;
        _m = null;
        Keep.Clear();
        NameCells.Clear();
        DropLinks();
        DotNames.Clear();
        _namesDue = false;
        Note("expand: closed (" + why + ")");
    }

    // ---- the Data Hub tabs stay usable while a tile is open (Nathan 22:13) ---------------------------
    //
    // FM's card stays open (invisible) under our view, and its full-screen layer used to take every click
    // outside our view: a click on "Key Findings" only closed the card. Now the full-screen elements of
    // the card's layer ignore the pointer while our view is up, so the tab bar gets the click (and its
    // hover and hand cursor) as usual. In case something in the layer still takes it, a listener at the
    // panel root catches a press over a tab name, closes our view and FM's card, then selects that tab
    // through FM's own selectedTabIndex variable.

    private static readonly List<(VisualElement El, PickingMode Was)> Picking = new();
    private static VisualElement _layerTop;
    private static readonly HashSet<IntPtr> RootsHeard = new();
    private static int _pendingTab = -1;
    private static float _tabAt, _tabCheckAt;
    private static int _tabWant = -1;
    private static bool _swallow;

    private static readonly Dictionary<string, int> TabNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Key Findings"] = 0, ["Last Match"] = 1, ["Team Analytics"] = 2, ["Team Analysis"] = 2, ["Player Analytics"] = 3,
        ["Player Analysis"] = 3, ["Formation Analysis"] = 4, ["Goal Analysis"] = 5, ["Set Piece Analysis"] = 6, ["Set Pieces Analysis"] = 6,
    };

    private static void PassThrough(VisualElement card)
    {
        RestorePicking();
        try
        {
            var top = card.panel?.visualTree;
            if (top == null) return;
            var tb = top.worldBound;
            _layerTop = card;
            for (var a = card; a != null && a.Pointer != top.Pointer; a = a.hierarchy.parent)
            {
                if (a.Pointer == _host?.Pointer || IsAncestor(a, _switch)) break;           // never the screen under it
                _layerTop = a;
                var wb = a.worldBound;
                if (wb.width < tb.width * 0.9f || wb.height < tb.height * 0.6f) continue;   // the card itself: small, centred
                Picking.Add((a, a.pickingMode));
                a.pickingMode = PickingMode.Ignore;
                // full-screen backdrops beside the card in this layer (FM's click-outside-to-close catcher)
                var par = a.hierarchy.parent;
                if (par == null || IsAncestor(par, _switch)) continue;
                for (int i = 0; i < par.hierarchy.childCount; i++)
                {
                    var sib = par.hierarchy[i];
                    if (sib == null || sib.Pointer == a.Pointer || (_root != null && sib.Pointer == _root.Pointer) || IsAncestor(sib, _switch)) continue;
                    var sb = sib.worldBound;
                    if (sb.width < tb.width * 0.9f || sb.height < tb.height * 0.6f || sib.pickingMode == PickingMode.Ignore) continue;
                    if (sib.hierarchy.childCount > 0) continue;   // only empty catchers, never another screen
                    Picking.Add((sib, sib.pickingMode));
                    sib.pickingMode = PickingMode.Ignore;
                }
            }
            // 0.7.10 in game: tab clicks still landed on an element inside the card's layer (the root
            // listener switched the page, but FM's tabs showed no hover or hand cursor). The card is
            // invisible while our view is up, so nothing in its layer needs the pointer: all of it ignores
            // the pointer (our own view excepted) until the view closes.
            int before = Picking.Count;
            var stack = new Stack<VisualElement>();
            // Only the card's own full-screen layer (never the wider popup container, which may hold FM's
            // other bars).
            VisualElement own = null;
            for (var a = card; a != null && a.Pointer != top.Pointer; a = a.hierarchy.parent)
            {
                if (IsAncestor(a, _switch)) break;
                var wb = a.worldBound;
                if (wb.width >= tb.width * 0.9f && wb.height >= tb.height * 0.9f) { own = a; break; }
            }
            stack.Push(own ?? card);
            while (stack.Count > 0 && Picking.Count < 6000)
            {
                var e = stack.Pop();
                if (e == null || (_root != null && e.Pointer == _root.Pointer)) continue;
                if (e.pickingMode == PickingMode.Position) { Picking.Add((e, PickingMode.Position)); e.pickingMode = PickingMode.Ignore; }
                for (int i = 0; i < e.hierarchy.childCount; i++) stack.Push(e.hierarchy[i]);
            }
            Note($"expand: {before} full-screen card layer element(s) + {Picking.Count - before} inside it let clicks through to the tabs");
        }
        catch (Exception e) { Note("expand: pass-through: " + e.Message); }
    }

    // Our view is gone but FM's (invisible) card is still open, because the page changed under it (a tab
    // click passed through) or the screen did: close the card as Back does; if it stays, show it again.
    private static VisualElement _orphan;
    private static int _orphanStep;
    private static float _orphanAt;

    private static void DropCard(float now)
    {
        var c = _card;
        if (c == null || c.panel == null) return;
        _card = null;   // so Close leaves it invisible while it closes
        _closing = 0;
        _orphan = c; _orphanStep = 0; _orphanAt = now;
        Note("expand: page or screen changed under an open tile: closing FM's card");
    }

    private static void TickOrphan(float now)
    {
        if (_orphan == null) return;
        try
        {
            if (_orphan.panel == null || !Displayed(_orphan, null)) { _orphan = null; return; }
            if (now < _orphanAt) return;
            switch (_orphanStep++)
            {
                case 0:
                    _orphan.TryCast<BaseCardTemplateImpl>()?.OnClicked();
                    _orphanAt = now + 0.4f;
                    break;
                case 1:
                    _orphan.SendEvent(UnityEngine.UIElements.EventBase<NavigationCancelEvent>.GetPooled());
                    _orphanAt = now + 0.4f;
                    break;
                default:
                    _orphan.style.opacity = new StyleFloat(StyleKeyword.Null);
                    Note("expand: FM's card stayed open; shown again so its X can close it");
                    _orphan = null;
                    break;
            }
        }
        catch (Exception e) { Note("expand: orphan card: " + e.Message); _orphan = null; }
    }

    private static void RestorePicking()
    {
        foreach (var (el, was) in Picking) { try { if (el.panel != null) el.pickingMode = was; } catch { } }
        Picking.Clear();
    }

    private static void ListenAtRoot(VisualElement anyInPanel)
    {
        var top = anyInPanel?.panel?.visualTree;
        if (top == null || RootsHeard.Contains(top.Pointer)) return;
        RootsHeard.Add(top.Pointer);
        try
        {
            Action<PointerDownEvent> down = e => { try { RootDown(e); } catch (Exception ex) { Note("expand: root down: " + ex.Message); } };
            Action<PointerUpEvent> up = e => { if (_swallow) { _swallow = false; e.StopImmediatePropagation(); } };
            var dd = DelegateSupport.ConvertDelegate<EventCallback<PointerDownEvent>>(down);
            var ud = DelegateSupport.ConvertDelegate<EventCallback<PointerUpEvent>>(up);
            HookKeep.Add(down); HookKeep.Add(up); HookKeep.Add(dd); HookKeep.Add(ud);
            top.RegisterCallback<PointerDownEvent>(dd, TrickleDown.TrickleDown);
            top.RegisterCallback<PointerUpEvent>(ud, TrickleDown.TrickleDown);
            Note("expand: listening for Data Hub tab clicks while a tile is open");
        }
        catch (Exception e) { Note("expand: root listen: " + e.Message); }
    }

    private static void RootDown(PointerDownEvent e)
    {
        if (e.button != 0 || _tile == null || _card == null || _switch == null) return;
        Vector2 pos = e.position;
        if (_root != null && _root.worldBound.Contains(pos)) return;
        VisualElement target = null;
        try { target = e.target?.TryCast<VisualElement>(); } catch { }
        // The click already goes to the screen (the pass-through worked): FM's tab bar handles it.
        if (target != null && !IsAncestor(_layerTop ?? _card, target)) return;
        int idx = TabAt(pos);
        if (idx < 0) return;
        e.StopImmediatePropagation();
        _swallow = true;
        _pendingTab = idx;
        _closeAsked = true;
        Note($"expand: tab {idx} pressed through FM's card layer (target #{target?.name}): closing the tile, then switching");
    }

    // Nathan 22:36: "Page switches need the hover cursor". FM's Data Hub tab names get FM's hand cursor
    // (its .HasSIClickable class) on the name and on its small button wrapper, once per header.
    private static IntPtr _tabsMarked;

    private static VisualElement _header;
    private static VisualElement Header()
    {
        // 0.7.59: found once while it stays attached (the search climbs to large ancestors)
        if (_header != null && _header.panel != null) return _header;
        _header = null;
        int up = 0;
        for (var a = _switch?.hierarchy.parent; a != null && up < 10; a = a.hierarchy.parent, up++)
        {
            VisualElement h = null;
            try { h = a.Q("ReportHeader", (string)null); } catch { }
            if (h != null) return _header = h;
        }
        return null;
    }

    private static void MarkTabs()
    {
        if (_elsewhere) return;
        try
        {
            var header = Header();
            if (header == null || header.Pointer == _tabsMarked) return;
            int n = 0;
            foreach (var el in Walk(header))
            {
                var te = el.TryCast<TextElement>();
                if (te == null) continue;
                string t = Clean(Fm.Text(te.text ?? ""));
                if (t.Length == 0 || !TabNames.ContainsKey(t)) continue;
                var tr = el.worldBound;
                if (float.IsNaN(tr.width) || tr.width < 1) return;   // not laid out yet: next second
                el.AddToClassList("HasSIClickable");
                int up = 0;
                for (var a = el.hierarchy.parent; a != null && up < 3; a = a.hierarchy.parent, up++)
                {
                    var r = a.worldBound;
                    if (float.IsNaN(r.width) || r.width > tr.width + 90f || r.height > tr.height + 40f) break;
                    a.AddToClassList("HasSIClickable");
                }
                n++;
            }
            if (n == 0) return;
            _tabsMarked = header.Pointer;
            Note($"expand: hand cursor on {n} Data Hub tab names");
        }
        catch (Exception e) { Note("expand: tab cursor: " + e.Message); }
    }

    // The Data Hub tab whose name is under the pointer (the header above the tab switch), or -1.
    private static int TabAt(Vector2 pos)
    {
        var sb = _switch.worldBound;
        if (pos.y >= sb.yMin) return -1;
        var header = Header();
        if (header == null) return -1;
        foreach (var el in Walk(header))
        {
            var te = el.TryCast<TextElement>();
            if (te == null) continue;
            string t = Clean(Fm.Text(te.text ?? ""));
            if (t.Length == 0 || !TabNames.TryGetValue(t, out int i)) continue;
            var r = el.worldBound;
            var hit = new Rect(r.x - 12, r.y - 12, r.width + 24, r.height + 24);
            if (hit.Contains(pos)) return i;
        }
        return -1;
    }

    private static void TickTab(float now)
    {
        if (_pendingTab >= 0 && _tile == null && _card == null && _closing == 0)
        {
            int idx = _pendingTab;
            _pendingTab = -1;
            if (SetTab(idx)) { _tabWant = idx; _tabCheckAt = now + 0.5f; }
        }
        if (_tabWant >= 0 && now >= _tabCheckAt)
        {
            int shown = ShownIndex();
            Note(shown == _tabWant ? $"expand: Data Hub page {_tabWant} selected" : $"expand: asked for page {_tabWant}, FM shows {shown}");
            _tabWant = -1;
        }
    }

    private static int ShownIndex()
    {
        if (_switch == null) return -1;
        for (int i = 0; i < _switch.hierarchy.childCount; i++)
        {
            var c = _switch.hierarchy[i];
            if (c != null && c.resolvedStyle.display != DisplayStyle.None) return i;
        }
        return -1;
    }

    private static bool SetTab(int idx)
    {
        try
        {
            var span = Fm.Span("selectedTabIndex");
            for (var a = _switch; a != null; a = a.hierarchy.parent)
            {
                var keys = new List<Bindings.Key>();
                try { var bv = a.TryCast<BindingVariables>(); if (bv != null) keys.Add(bv.Key); } catch { }
                try { var br = a.TryCast<BindingRoot>(); if (br != null) keys.Add(br.Key); } catch { }
                foreach (var k0 in keys)
                {
                    var k = k0;
                    if (!k.IsValid()) continue;
                    var nk = Fm.B.FindNodeWithName(ref k, ref span);
                    if (!nk.IsValid()) continue;
                    Fm.B.Set(ref nk, TypedValue.Create(idx));
                    Note($"expand: selectedTabIndex = {idx} (on #{a.name} {a.GetType().Name})");
                    return true;
                }
            }
            Note("expand: selectedTabIndex not found above the tab switch");
        }
        catch (Exception e) { Note("expand: set tab: " + e.Message); }
        return false;
    }

    private static void MakeRoot()
    {
        _root = new VisualElement { name = RootName };
        var s = _root.style;
        s.position = Position.Absolute;
        s.backgroundColor = Deep;
        s.overflow = Overflow.Hidden;
        s.paddingLeft = 10; s.paddingRight = 10; s.paddingTop = 8; s.paddingBottom = 12;
        Border(_root, 1, Line);
        Radius(_root, 8);
        Tip.Font(_host, _root);
        _bar = Row(_root);
        _bar.style.height = 40;
        _bar.style.flexShrink = 0;
        _bar.style.alignItems = Align.Center;
        _body = Row(_root);
        _body.style.flexGrow = 1;
        _body.style.marginTop = 10;
    }

    // Pin over the tab area (the switch's rectangle), in whatever element our view sits in.
    private static void Enforce(float now)
    {
        var parent = _root.hierarchy.parent;
        if (parent == null) { (_card != null ? Layer(_card) ?? _host : _host).hierarchy.Add(_root); return; }
        if (parent.hierarchy.IndexOf(_root) != parent.hierarchy.childCount - 1) _root.BringToFront();
        var wb = _switch.worldBound;
        if (float.IsNaN(wb.width) || wb.width < 10 || float.IsNaN(wb.height) || wb.height < 10) return;
        var a = parent.WorldToLocal(wb.min);
        var b = parent.WorldToLocal(wb.max);
        var r = new Rect(a.x, a.y, b.x - a.x, b.y - a.y);
        var mine = _root.layout;
        bool drift = float.IsNaN(mine.width) || Mathf.Abs(mine.width - r.width) > 1f || Mathf.Abs(mine.height - r.height) > 1f;
        if (r != _lastRect || (drift && now >= _repinAt))
        {
            _repinAt = now + 0.25f;
            _lastRect = r;
            var s = _root.style;
            s.left = r.x; s.top = r.y; s.width = r.width; s.height = r.height;
            if (_pinNotes++ < 4) Note($"expand: pinned to {r} in #{parent.name}");
        }
    }

    // ---- reading the tile ------------------------------------------------------------------

    // names: false for the other tiles' measures (Pool), which never show names (0.7.83: each of their points' names was
    // asked for, hundreds of asks in the frame that built the view)
    private static Model Read(VisualElement tile, bool names = true)
    {
        var m = new Model();
        FMScatterChart scatter = null;
        FMSpiderChart spider = null;
        string xAxis = "", yAxis = "";
        var axes = new List<string>();
        foreach (var t in Walk(tile))
        {
            if (!Displayed(t, tile))
            {
                // 0.7.78 (code sweep 18 Dec): Captions hides FM's competition line (#Title, olr-scatter-caption) when every
                // tile shows the same one; the opened tile still names its competition in the bar
                if (m.Comp == "" && CaptionHidden(t, tile)) { string ct = TextOf(t); if (!string.IsNullOrWhiteSpace(ct)) m.Comp = Clean(ct); }
                continue;
            }
            // 0.7.83: no casts once the scatter is found (the view uses it over any spider); the spider looked for
            // only until one is found
            if (scatter == null)
            {
                scatter = t.TryCast<FMScatterChart>();
                if (scatter == null && spider == null) spider = t.TryCast<FMSpiderChart>();
            }
            string txt = TextOf(t);
            if (txt == null) continue;
            if (t.name == "title-text" && m.Caption == "") m.Caption = Clean(txt).Replace("★", "").Trim();
            else if (t.name == "Label" && m.Chip == "" && Under(t, tile, "HasPerformanceValue")) m.Chip = Chip(txt);
            else if (t.name == "text" && m.Summary == "" && !Under(t, tile, "empty-content")) m.Summary = Clean(txt);
            else if (t.name == "Title" && m.Comp == "") m.Comp = Clean(txt);
            else if (t.name == "CtrlAxis")
            {
                if (t.ClassListContains("olr-scatter-axis--x")) xAxis = Clean(txt);
                else if (t.ClassListContains("olr-scatter-axis--y")) yAxis = Clean(txt);
                else axes.Add(Clean(txt));
            }
        }
        if (yAxis == "" && axes.Count > 0) yAxis = axes[0];
        if (xAxis == "" && axes.Count > 1) xAxis = axes[1];

        var sig = new StringBuilder().Append(tile.Pointer.ToString()).Append('|').Append(m.Caption).Append('|').Append(m.Summary.Length).Append('|').Append(m.Chip);
        if (scatter != null)
        {
            var sc = ReadScatter(scatter, names);
            if (sc == null) return null;
            sc.XLabel = xAxis; sc.YLabel = yAxis;
            m.Scatter = sc;
            // 0.7.83: the names themselves count (the number named didn't change when one name replaced another)
            int nh = 17;
            foreach (var p in sc.Pts) nh = unchecked(nh * 31 + (p.Name ?? "").GetHashCode()) ^ (p.Raw ?? "").Length;
            sig.Append("|sc").Append(sc.Pts.Count).Append('|').Append(sc.Pts.Count(p => p.Name != "")).Append('|').Append(nh);
        }
        else if (spider != null)
        {
            m.Stats = KeyFindings.Stats(spider);
            if (m.Stats == null || m.Stats.Count < 3) return null;
            foreach (var s in m.Stats) sig.Append('|').Append(s.Subj.ToString("R", CultureInfo.InvariantCulture));
        }
        else return null;
        m.Sig = sig.ToString();
        return m;
    }

    // 0.7.78 (code sweep 18 Dec): each entry keeps its reference, so FM can't free it and hand its address to another
    // team or player while the name is cached; an unanswered ask is repeated twice, 4 s apart; the cache and the
    // asks are dropped with each Data Hub visit and capped.
    private sealed class NameHit { public string Raw, Name; public DynamicReference Ref; public float At; public int Asks; }
    private static readonly Dictionary<IntPtr, NameHit> NameCache = new();
    private static readonly List<(Bindings.Key Key, Bindings.ValueChangedCallback Cb)> Handles = new();
    private static readonly List<float> HandleAt = new();   // when each ask in Handles was made (same order)
    private static bool _nameDue;   // an asked name arrived: read the tile again soon (past the 10 s gate)

    private static void DropNames()
    {
        NameCache.Clear();
        AnsweredBy.Clear();
        Fm.Release(Handles);
        HandleAt.Clear();
        _nameDue = false;
    }

    private static Sc ReadScatter(FMScatterChart ch, bool names)
    {
        var data = ch.ChartData;
        var pts = data?.DataPoints;
        if (pts == null || pts.Count == 0) return null;
        var sc = new Sc { XM = data.XAxisMeanValue, YM = data.YAxisMeanValue };
        for (int i = 0; i < pts.Count; i++)
        {
            var p = pts[i];
            if (p == null) continue;
            var pt = new Pt { V = p.Value };
            try { pt.Own = HasClass(p.ChartPoint?.m_element, "scattergraph_simple_geometry_highlighted", 0); } catch { }
            var r = names ? p.DataRef : null;
            if (r != null)
            {
                if (!_refsDumped) { _refsDumped = true; DumpRef(r); }
                var (raw, name) = NameOf(r);
                pt.Raw = raw; pt.Name = name ?? "";
            }
            sc.Pts.Add(pt);
        }
        try
        {
            var q = data.QuadrantData;
            if (q != null)
                for (int i = 0; i < q.Count; i++)
                {
                    var z = q[i];
                    sc.Quads.Add(((int)z.Zone, Fm.Text(z.XLabel ?? ""), Fm.Text(z.YLabel ?? ""), z.Score));
                }
        }
        catch (Exception e) { Note("expand: quadrants: " + e.Message); }

        sc.XLo = sc.Pts.Min(p => p.V.x); sc.XHi = sc.Pts.Max(p => p.V.x);
        sc.YLo = sc.Pts.Min(p => p.V.y); sc.YHi = sc.Pts.Max(p => p.V.y);
        var byX = sc.Pts.OrderByDescending(p => p.V.x).ToList();
        var byY = sc.Pts.OrderByDescending(p => p.V.y).ToList();
        for (int i = 0; i < byX.Count; i++) byX[i].RankX = i + 1;
        for (int i = 0; i < byY.Count; i++) byY[i].RankY = i + 1;
        return sc;
    }

    // A point's team or player name: a link string in its record (FM's "\x01<data>\x02Name\x01"), else a
    // field called something with "name", else asked for through FM's bindings (answers arrive later).
    private static (string Raw, string Name) NameOf(DynamicReference r)
    {
        float now = Time.realtimeSinceStartup;
        if (NameCache.TryGetValue(r.Pointer, out var hit) && (hit.Name != null || hit.Asks >= 3 || now - hit.At < 4f))
            return (hit.Raw, hit.Name);
        string raw = null, name = null;
        bool hasPlayer = false, hasPerson = false, hasTeam = false;
        try
        {
            foreach (var kv in r)
            {
                string s = null;
                try { s = kv.Value?.AsString(); } catch { }
                if (string.IsNullOrEmpty(s)) continue;
                if (s.IndexOf('\x02') >= 0) { raw = s; name = Fm.Text(s); break; }
                string k = Fm.PropName(kv.Key);
                // 0.7.83: a filled reference gives text (its type's name), an empty one none: Player in Player
                // Analytics, Team in Team Analytics (dumped 14 to 19 Dec)
                if (k == "Player") hasPlayer = true;
                else if (k == "Person") hasPerson = true;
                else if (k == "Team") hasTeam = true;
                if (name == null && k.ToLowerInvariant().Contains("name")) name = Fm.Text(s);
            }
        }
        catch { }
        if (NameCache.Count > 3000) { DropNames(); hit = null; }
        if (!string.IsNullOrWhiteSpace(name)) { NameCache[r.Pointer] = new NameHit { Raw = raw, Name = name, Ref = r, At = now }; return (raw, name); }
        if (hit == null) { hit = new NameHit { Ref = r }; NameCache[r.Pointer] = hit; }
        hit.At = now;
        hit.Asks++;
        // 0.7.83: the first ask is for the filled reference's name only (four asks a point made the opening frame 5 to
        // 6 ms longer); a repeat, or a record with none of them filled, asks all four as before
        string[] paths = hit.Asks > 1 ? AllNamePaths
            : hasPlayer ? PlayerName : hasPerson ? PersonName : hasTeam ? TeamName : AllNamePaths;
        Ask(r, hit, paths);
        return (null, null);
    }

    private static readonly string[] AllNamePaths = { "Player.Name", "Person.Name", "Name", "Team.Name" };
    private static readonly string[] PlayerName = { "Player.Name" }, PersonName = { "Person.Name" }, TeamName = { "Team.Name" };

    private static void Ask(DynamicReference r, NameHit hit, string[] paths)
    {
        var key = r.Pointer;
        float asked = Time.realtimeSinceStartup;
        bool done = false, person = false;
        foreach (var path in paths)
        {
            bool isPerson = path.StartsWith("P");
            try
            {
                var h = Fm.Request(Fm.AsTyped(r), path, v =>
                {
                    // A player's own name wins over the club's, whichever answers first (Player Analytics).
                    if (v == null || person || (done && !isPerson)) return;
                    string s = null;
                    try { s = v.AsString(); } catch { }
                    if (string.IsNullOrWhiteSpace(s)) return;
                    // an answer for a visit already dropped is ignored (its address may name someone else now)
                    if (!NameCache.TryGetValue(key, out var cur) || cur != hit) return;
                    done = true;
                    person = isPerson;
                    AnsweredBy[path] = AnsweredBy.TryGetValue(path, out var c) ? c + 1 : 1;
                    hit.Raw = s.IndexOf('\x02') >= 0 ? s : null;
                    hit.Name = Fm.Text(s);
                    // 0.7.78: picked up by a read a quarter of a second on, so names arriving together make one read
                    float soon = Time.realtimeSinceStartup + 0.25f;
                    if (_readAt > soon) _readAt = soon;
                    _nameDue = true;
                });
                Handles.Add(h);
                HandleAt.Add(asked);
            }
            catch { }
        }
        // 0.7.78: only asks older than 10 s are let go (a newer one may not be answered yet; letting it go lost the name
        // for good), and the oldest beyond 3,000
        if (Handles.Count > 600)
        {
            int n = 0;
            while (n < HandleAt.Count && asked - HandleAt[n] > 10f) n++;
            if (Handles.Count - n > 3000) n = Handles.Count - 3000;
            if (n > 0)
            {
                var old = Handles.GetRange(0, n);
                Handles.RemoveRange(0, n);
                HandleAt.RemoveRange(0, n);
                Fm.Release(old);
            }
        }
    }

    private static void DumpRef(DynamicReference r)
    {
        var sb = new StringBuilder("expand: first scatter point's record {");
        int k = 0;
        try
        {
            foreach (var kv in r)
            {
                if (k++ > 0) sb.Append(", ");
                string v;
                try { v = Fm.Describe(kv.Value, 1); } catch (Exception e) { v = "!" + e.Message; }
                sb.Append(Fm.PropName(kv.Key)).Append('=').Append(v.Length > 100 ? v.Substring(0, 100) + "…" : v);
                if (sb.Length > 2000) { sb.Append(", …"); break; }
            }
        }
        catch (Exception e) { sb.Append("!" + e.Message); }
        Out.Line(sb.Append('}').ToString());
    }

    // ---- building the view ---------------------------------------------------------------------

    private static VisualElement _canvas;
    private static Model _m;
    private static Vector2 _placed;
    private static bool _sortByX;

    private static void Build(Model m)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        _m = m;
        _bar.Clear();
        _body.Clear();
        _canvas = null;
        Keep.Clear();
        NameCells.Clear();
        DropLinks();
        _placed = default;
        _namesDue = false;
        DotNames.Clear();
        _builtAt = Time.realtimeSinceStartup;
        _missingAt = _builtAt + 4f;
        _allNamedNoted = false;

        // Top bar: Back, Previous, Next (top left, Nathan's green boxes), then what this is.
        var tiles = Tiles(_grid);
        int idx = tiles.FindIndex(t => t.Pointer == _tile.Pointer);
        // Nathan 21:06: the competition and FM's verdict sit in the middle of the bar (over the chart), the
        // same on every tile. Left and right halves grow equally, so the middle group is truly centred.
        var lh = Row(_bar);
        lh.style.alignItems = Align.Center;
        lh.style.flexGrow = 1; lh.style.flexBasis = 0;
        NavButton(lh, "←  All tiles", true, () => _closeAsked = true);
        var prev = NavButton(lh, "‹  Previous", idx > 0, () => Go(-1));
        prev.style.marginLeft = 10;
        NavButton(lh, "Next  ›", idx >= 0 && idx < tiles.Count - 1, () => Go(1)).style.marginLeft = 6;
        var acc = new VisualElement();
        acc.style.width = 3; acc.style.height = 14; acc.style.marginLeft = 22; acc.style.marginRight = 10;
        acc.style.backgroundColor = Hex(0x9DB9DA);
        lh.Add(acc);
        var cap = Lbl(lh, m.Caption.ToUpperInvariant(), 14, Text, true);
        cap.style.letterSpacing = 1.2f;
        if (idx >= 0) Lbl(lh, $"   {idx + 1} of {tiles.Count}", 13, Muted);
        var centre = Row(_bar);
        centre.style.alignItems = Align.Center;
        centre.style.flexShrink = 0;
        string comp = CompText(m.Comp);
        if (comp == "") comp = CompText(GridComp());
        // 0.7.78: the last tile's competition stands in only on the same grid (it was kept across screens and saves)
        if (comp != "") { _lastComp = comp; _lastCompGrid = _grid?.Pointer ?? IntPtr.Zero; }
        else if (_grid != null && _lastCompGrid == _grid.Pointer) comp = _lastComp;
        if (comp != "")
        {
            var cl = Lbl(centre, comp, 14, Text, true);
            cl.style.marginRight = 14;
            cl.style.letterSpacing = 0.4f;
        }
        if (m.Chip != "") Verdict(centre, m.Chip);
        var rh = new VisualElement(); rh.style.flexGrow = 1; rh.style.flexBasis = 0; _bar.Add(rh);

        TipWho = _grid != null && (_elsewhere || _grid.name.EndsWith("PlayerAnalytics")) ? "Value" : null;
        if (m.Scatter != null) BuildScatter(m);
        else BuildSpider(m);
        // Previous / Next: the new tile's contents ease in from a dimmed start (no blank frame); a rebuild
        // of the same tile (names arriving a moment later) changes in place without fading again.
        if (_tile != null && _fadedTile != _tile.Pointer)
        {
            _fadedTile = _tile.Pointer;
            Fade.Cancel(_body);
            _body.style.opacity = new StyleFloat(StyleKeyword.Null);
            Fade.In(_body, 0.2f, 0.3f);
        }
        if (_builtNotes++ < 6) Out.Line($"expand: built '{m.Caption}' ({(m.Scatter != null ? $"scatter, {m.Scatter.Pts.Count} points, {m.Scatter.Pts.Count(p => p.Name != "")} named, {m.Scatter.Pts.Count(p => p.Own)} ours" : $"pizza, {m.Stats.Count} measures")}), tile {idx + 1} of {tiles.Count}: read {_readMs:0.0} ms, built in {sw.Elapsed.TotalMilliseconds:0.0} ms");
    }

    private static string _lastComp = "";
    private static IntPtr _lastCompGrid;
    private static IntPtr _fadedTile;

    // ---- 0.7.83: the league table's names -------------------------------------------------------------
    //
    // Each name in THE LEAGUE is FM's own link text (click opens the profile, hover shows FM's card), and each takes
    // long to make: the view made them all in one frame, and made the whole view again when FM's answers to the name
    // asks came in (19 Dec, 0.7.82: a frame of 34 ms with 29 players; 15 Dec: 49 ms with 62). Now every name is plain
    // text at first (in FM's text font), names that come in later are written into that text, and the link texts
    // replace the plain ones a few a frame, top down.

    private sealed class NameSlot
    {
        public Pt P;
        public VisualElement Cell;
        public Label Plain;           // the plain text, until the link replaces it
        public string Shown, Linked;  // the plain text's words; the link string made
        public bool Queued;
        public bool NoLink;           // 0.7.83: plain text only (the left box's table of our players)
    }

    private static readonly List<NameSlot> NameCells = new();   // in the table's order
    private static readonly List<NameSlot> LinkQ = new();
    private static bool _openedNow;
    private static int _linkNotes, _linkFrames, _linksMade;
    private static double _linkMs, _linkMax;

    private static bool Linkable(Pt p) => !string.IsNullOrEmpty(p.Raw) && p.Raw.IndexOf('\x02') >= 0;
    private static int _linkFails;

    // One name: FM's link text where the point has a link string, else plain text. False when nothing was to be made.
    // A link that fails leaves the plain name in its place (and the error goes to the caller's log line).
    private static bool MakeLink(NameSlot slot)
    {
        if (slot.Cell.panel == null || (slot.Plain == null && slot.Linked == slot.P.Raw)) return false;
        var p = slot.P;
        slot.Cell.Clear();
        if (Linkable(p))
        {
            try
            {
                Fill(NameLink(slot.Cell, p.Raw, Words(p), 13, p.Own ? Pop : Text, p.Own));
                slot.Plain = null;
                slot.Linked = p.Raw;
                return true;
            }
            catch
            {
                slot.Cell.Clear();
                PlainName(slot);
                throw;
            }
        }
        PlainName(slot);
        return true;
    }

    private static void PlainName(NameSlot slot)
    {
        var p = slot.P;
        var l = Lbl(slot.Cell, Words(p), 13, p.Own ? Pop : Text, p.Own);
        l.AddToClassList("sitext");
        l.style.unityTextAlign = TextAnchor.MiddleLeft;
        Fill(l);
        slot.Plain = l;
        slot.Shown = Words(p);
        slot.Linked = null;
    }
    private static string Words(Pt p) => p.Name == "" ? "-" : p.Name;

    private static void NameSlotIn(VisualElement cell, Pt p, bool link = true)
    {
        var l = Lbl(cell, Words(p), 13, p.Own ? Pop : Text, p.Own);
        l.AddToClassList("sitext");   // FM's text font, as the link text that replaces it
        l.style.unityTextAlign = TextAnchor.MiddleLeft;
        Fill(l);
        var slot = new NameSlot { P = p, Cell = cell, Plain = l, Shown = Words(p), NoLink = !link };
        NameCells.Add(slot);
        if (link && Linkable(p)) { slot.Queued = true; LinkQ.Add(slot); }
    }

    private static void DropLinks()
    {
        foreach (var q in LinkQ) q.Queued = false;
        LinkQ.Clear();
        _linkFrames = _linksMade = 0;
        _linkMs = _linkMax = 0;
    }

    // The same tile's same points (values, ours, axes, averages, FM's notes): only their names may differ.
    private static bool SamePoints(Model a, Model b)
    {
        var x = a?.Scatter; var y = b?.Scatter;
        if (x == null || y == null) return false;
        if (a.Caption != b.Caption || a.Summary != b.Summary || a.Chip != b.Chip || a.Comp != b.Comp) return false;
        if (x.XLabel != y.XLabel || x.YLabel != y.YLabel || x.XM != y.XM || x.YM != y.YM) return false;
        if (x.Pts.Count != y.Pts.Count || x.Quads.Count != y.Quads.Count) return false;
        for (int i = 0; i < x.Pts.Count; i++)
            if (x.Pts[i].V != y.Pts[i].V || x.Pts[i].Own != y.Pts[i].Own) return false;
        for (int i = 0; i < x.Quads.Count; i++)
            if (x.Quads[i] != y.Quads[i]) return false;
        return true;
    }

    // Names that came in: written into the points on show (the graph's hover tip reads them), the plain texts,
    // and the names beside the dots (placed again on the next tick); their link texts queued.
    private static void Rename(Model m)
    {
        var shown = _m.Scatter.Pts;
        var read = m.Scatter.Pts;
        bool any = false;
        for (int i = 0; i < shown.Count; i++)
        {
            var p = shown[i];
            if (p.Name == read[i].Name && p.Raw == read[i].Raw) continue;
            p.Name = read[i].Name;
            p.Raw = read[i].Raw;
            any = true;
        }
        if (!any) return;
        _namesDue = true;   // 0.7.83: only the names beside the dots are placed again (Place)
        foreach (var slot in NameCells)
        {
            var p = slot.P;
            if (slot.Plain != null && slot.Shown != Words(p)) { slot.Shown = Words(p); slot.Plain.text = slot.Shown; }
            if (slot.NoLink) continue;
            bool stale = slot.Plain != null ? Linkable(p) : slot.Linked != p.Raw;
            if (stale && !slot.Queued) { slot.Queued = true; LinkQ.Add(slot); }
        }
        if (!_allNamedNoted && shown.TrueForAll(q => q.Name != ""))
        {
            _allNamedNoted = true;
            if (_namedNotes++ < 6)
                Out.Line($"expand: all {shown.Count} names on '{_m.Caption}' in {Time.realtimeSinceStartup - _builtAt:0.0} s after the build (answered by {Answers()})");
        }
    }

    private static bool _allNamedNoted;
    private static int _namedNotes;
    // 0.7.83: which name path answered, for the log (Player.Name in Player Analytics, Team.Name in Team Analytics)
    private static readonly Dictionary<string, int> AnsweredBy = new();
    private static string Answers() => AnsweredBy.Count == 0 ? "the records themselves" : string.Join(", ", AnsweredBy.Select(kv => $"{kv.Key} {kv.Value}"));

    // The queued link texts, until 1 ms has gone (at least one a frame). 0.7.83: 1 ms (was 2), and a link that fails is
    // dropped from the queue and logged (it was made again every frame).
    private static void MakeLinks()
    {
        if (LinkQ.Count == 0) return;
        var sw = System.Diagnostics.Stopwatch.StartNew();
        int i = 0, made = 0;
        while (i < LinkQ.Count && (made == 0 || sw.Elapsed.TotalMilliseconds < 1.0))
        {
            var slot = LinkQ[i++];
            slot.Queued = false;
            try { if (MakeLink(slot)) made++; }
            catch (Exception e) { if (_linkFails++ < 3) Note("expand: name link: " + e.Message); }
        }
        LinkQ.RemoveRange(0, i);
        double ms = sw.Elapsed.TotalMilliseconds;
        _linkFrames++;
        _linksMade += made;
        _linkMs += ms;
        if (ms > _linkMax) _linkMax = ms;
        if (LinkQ.Count > 0) return;
        if (_linksMade > 0 && _linkNotes++ < 6)
            Out.Line($"expand: {_linksMade} name link(s) on '{_m?.Caption}' made over {_linkFrames} frame(s), {_linkMs:0.0} ms in all, at most {_linkMax:0.0} ms a frame ({_m?.Scatter?.Pts.Count(q => q.Name != "") ?? 0} of {_m?.Scatter?.Pts.Count ?? 0} named)");
        _linkFrames = _linksMade = 0;
        _linkMs = _linkMax = 0;
    }

    // FM writes the competition line as "Eredivisie, This Season" on some tiles and leaves it off others.
    // One form everywhere: "Eredivisie · This Season".
    private static string CompText(string raw)
    {
        raw = Clean(raw ?? "");
        if (raw == "") return "";
        var parts = raw.Split(new[] { ", ", " · ", " - ", " | " }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Where(x => x != "");
        return string.Join("  ·  ", parts);
    }

    // The competition line from any tile on the grid (spider tiles carry none of their own).
    private static string GridComp()
    {
        if (_grid == null) return "";
        try
        {
            foreach (var t in Walk(_grid))
            {
                if (t.name != "Title") continue;
                string txt = TextOf(t);
                if (!string.IsNullOrWhiteSpace(txt) && (Displayed(t, _grid) || CaptionHidden(t, _grid))) return txt;
            }
        }
        catch (Exception e) { Note("expand: comp: " + e.Message); }
        return "";
    }

    // FM's competition line hidden by Captions alone: the #Title itself is out of the layout, everything above it shown.
    private static bool CaptionHidden(VisualElement t, VisualElement top)
    {
        if (t.name != "Title" || !t.ClassListContains("olr-scatter-caption")) return false;
        var p = t.hierarchy.parent;
        return p != null && Displayed(p, top);
    }

    private static void Go(int step)
    {
        if (_grid == null || _tile == null) return;
        var tiles = Tiles(_grid);
        int idx = tiles.FindIndex(t => t.Pointer == _tile.Pointer);
        int to = idx + step;
        if (idx < 0 || to < 0 || to >= tiles.Count) return;
        _pendingGrid = _grid;
        _pendingTile = tiles[to];
    }

    private static Button NavButton(VisualElement row, string text, bool enabled, System.Action a)
    {
        System.Action guarded = () => { if (enabled) { try { a(); } catch (Exception e) { Note("expand: nav: " + e.Message); } } };
        var b = ChipButton(row, text, false, guarded, Keep);
        b.style.height = 30;
        b.style.paddingLeft = 14; b.style.paddingRight = 14;
        b.style.fontSize = 13;
        b.style.color = enabled ? Text : Hex(0x5B6676);
        b.style.backgroundColor = enabled ? Hex(0x1D2632) : Hex(0x121820);
        Border(b, 1, enabled ? LineStrong : Line);
        if (enabled) Tip.Hot(b, Hex(0x1D2632), Hex(0x2C3A4C), LineStrong, Hex(0x7A92B4));
        else Tip.NotHot(b);
        b.style.marginLeft = 0;
        return b;
    }

    private static void Verdict(VisualElement parent, string text)
    {
        string t = text.ToLowerInvariant();
        Color dot = t.Contains("much better") ? Charts.BandGold : t.Contains("better") ? Charts.BandGreen : t.Contains("worse") ? Charts.BandViolet : Charts.BandBlue;
        var chip = Row(parent);
        chip.style.alignItems = Align.Center;
        chip.style.flexShrink = 0;
        chip.style.paddingLeft = 12; chip.style.paddingRight = 14; chip.style.height = 30;
        chip.style.backgroundColor = new Color(dot.r, dot.g, dot.b, 0.14f);
        Border(chip, 1, new Color(dot.r, dot.g, dot.b, 0.55f));
        Radius(chip, 4);
        var d = new VisualElement();
        d.style.width = 8; d.style.height = 8; d.style.marginRight = 8;
        d.style.backgroundColor = dot;
        Radius(d, 4);
        chip.Add(d);
        Lbl(chip, text, 14, Text, true);
    }

    private static VisualElement Box(VisualElement parent, string caption, float width)
    {
        var p = new VisualElement();
        if (width > 0) { p.style.width = width; p.style.flexShrink = 0; }
        else { p.style.flexGrow = 1; p.style.flexBasis = 0; p.style.minWidth = 200; }
        p.style.backgroundColor = Base;
        Border(p, 1, Line);
        Radius(p, 8);
        p.style.paddingLeft = 18; p.style.paddingRight = 18; p.style.paddingTop = 14; p.style.paddingBottom = 16;
        p.style.overflow = Overflow.Hidden;
        parent.Add(p);
        var top = Row(p);
        top.style.alignItems = Align.Center;
        top.style.minHeight = 20;
        top.style.flexShrink = 0;
        var a = new VisualElement();
        a.style.width = 3; a.style.height = 12; a.style.marginRight = 8;
        a.style.backgroundColor = Hex(0x9DB9DA);
        top.Add(a);
        var c = Lbl(top, caption, 12, Muted);
        c.style.letterSpacing = 1.2f;
        Clip(c);
        return p;
    }

    private static Label Para(VisualElement parent, string text, float size, Color col)
    {
        var l = Lbl(parent, text, size, col);
        l.style.whiteSpace = WhiteSpace.Normal;
        return l;
    }

    // ---- scatter view --------------------------------------------------------------------------

    // Player Analytics: each dot a player, several of them ours.
    private static bool PlayerGrid => _grid != null && _grid.name.EndsWith("PlayerAnalytics");

    private static void BuildScatter(Model m)
    {
        var sc = m.Scatter;
        var owns = sc.Pts.Where(p => p.Own).ToList();
        // our team (Team Analytics): one point. 0.7.83: Player Analytics marks several of our players, and the box showed
        // the first one's numbers as "OURS" (19 Dec, 3 to 5 ours on each tile): they get a table of their own
        var own = owns.Count == 1 ? owns[0] : null;
        bool players = owns.Count > 1 || PlayerGrid;

        // Left: what FM's analyst says, and our numbers with ranks.
        var left = Box(_body, "SUMMARY", 540);   // 0.7.30 (A1214-D05): 420 cut measure names
        if (m.Summary != "") Para(left, m.Summary, 14, Text).style.marginTop = 12;
        if (players)
        {
            if (owns.Count > 0) OurPlayers(left, sc, owns);
            Quadrants(left, sc, owns.Count > 0);
            Spacer(left);
        }
        else if (own == null) { Quadrants(left, sc, false); Spacer(left); }
        else
        {
            var t = Table(left, 14);
            THead(t, ("OURS", 0, false), ("VALUE", 70, true), ("AVG", 64, true), ("RANK", 64, true));
            TRow(t, false, (Short(sc.YLabel), 0, false, Soft), (Num(own.V.y), 70, true, RankColour(own.RankY, sc.Pts.Count)), (Num(sc.YM), 64, true, Muted), ($"{Tip.Ord(own.RankY)}/{sc.Pts.Count}", 64, true, RankColour(own.RankY, sc.Pts.Count)));
            TRow(t, false, (Short(sc.XLabel), 0, false, Soft), (Num(own.V.x), 70, true, RankColour(own.RankX, sc.Pts.Count)), (Num(sc.XM), 64, true, Muted), ($"{Tip.Ord(own.RankX)}/{sc.Pts.Count}", 64, true, RankColour(own.RankX, sc.Pts.Count)));
        }
        // Related measures from the other tiles (same Choose Visuals category first), as score bars.
        if (!players && own != null)
        {
            var rel = Related(m, 14).Where(i => !i.Here && Key(i.S.Name) != Key(sc.XLabel) && Key(i.S.Name) != Key(sc.YLabel)).Take(12).ToList();
            if (rel.Count > 0)
            {
                string cat = Sections.CategoryFor(_grid, m.Caption);
                var rh = Lbl(left, cat != null ? "MORE " + cat.ToUpperInvariant() : "RELATED MEASURES", 10.5f, Muted, true);
                rh.style.letterSpacing = 1f; rh.style.marginTop = 14; rh.style.marginBottom = 4;
                var rsv = new ScrollView(ScrollViewMode.Vertical);
                rsv.style.flexGrow = 1;
                rsv.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
                left.Add(rsv);
                foreach (var it in rel)
                {
                    var st = it.S;
                    int scv = Score(st);
                    var r = Row(rsv.contentContainer);
                    r.style.minHeight = 24; r.style.alignItems = Align.Center; r.style.flexShrink = 0;
                    var nl = Lbl(r, Nice(st), 12, Soft);
                    nl.style.width = 250; nl.style.flexShrink = 0; nl.style.whiteSpace = WhiteSpace.Normal;   // whole names (A1214-D05)
                    var vl = Lbl(r, Num(st.Subj), 12, Charts.Band(st.T), true);
                    vl.style.width = 52; vl.style.unityTextAlign = TextAnchor.MiddleRight; vl.style.flexShrink = 0;
                    var bar = Slots.Bar(r, scv / 100f, Charts.Band(st.T), 7, Track);
                    bar.style.flexGrow = 1; bar.style.marginLeft = 10; bar.style.marginRight = 8;
                    // 0.7.31 (A1214-D06): one kind of figure in the column: league rank, or a dash where FM gives
                    // no rank (the bar and the hover tip still give its score).
                    var rk = Lbl(r, it.Rank > 0 ? $"{Tip.Ord(it.Rank)}" : "\u2013", 12, it.Rank > 0 ? Charts.Band(st.T) : Muted, true);
                    rk.style.width = 40; rk.style.unityTextAlign = TextAnchor.MiddleRight; rk.style.flexShrink = 0;
                    var ss = it;
                    Tip.Add(r, (_, __) => MeasureTip(ss));
                }
            }
            else Spacer(left);
        }
        var how = Para(left, "Each dot is a " + (_grid != null && _grid.name.EndsWith("PlayerAnalytics") ? "player" : "team") + ". The dashed lines are the league averages; hover a dot for its numbers.", 12, Muted);
        how.style.marginTop = 12;

        // Centre: the graph, as big as the tab allows.
        var mid = Box(_body, (sc.YLabel + "  vs  " + sc.XLabel).ToUpperInvariant(), 0);
        mid.style.marginLeft = 14; mid.style.marginRight = 14;
        var legend = Row(mid);
        legend.style.alignItems = Align.Center;
        legend.style.marginTop = 8;
        legend.style.flexShrink = 0;
        Swatch(legend, Pop, own != null ? "Us" : "Selected", true);
        Swatch(legend, Hex(0x8A95A5), "Others", false);
        var dl = new VisualElement(); dl.style.width = 18; dl.style.height = 0; dl.style.borderTopWidth = 1; dl.style.borderTopColor = new Color(1, 1, 1, 0.5f); dl.style.marginLeft = 18; dl.style.marginRight = 7;
        legend.Add(dl);
        Lbl(legend, "League average", 12, Soft);
        _canvas = new VisualElement { name = "olr-expand-plot" };
        _canvas.style.flexGrow = 1;
        _canvas.style.marginTop = 10;
        mid.Add(_canvas);
        DrawScatter(_canvas, sc);
        Tip.Add(_canvas, (lp, r) => ScatterTip(sc, lp, r));

        // Right: every team (or player) in order, ours highlighted, names as FM links.
        var right = Box(_body, "THE LEAGUE", 460);
        var sortRow = Row(right);
        sortRow.style.alignItems = Align.Center;
        sortRow.style.marginTop = 10;
        sortRow.style.flexShrink = 0;
        var sl = Lbl(sortRow, "SORT BY", 10.5f, Muted);
        sl.style.letterSpacing = 1f;
        sl.style.marginRight = 2;
        sortRow.style.flexWrap = Wrap.Wrap;
        foreach (var sb2 in new[]
        {
            ChipButton(sortRow, "Y  " + Short(sc.YLabel), !_sortByX, () => { _sortByX = false; _sig = null; _readAt = 0; }, Keep),
            ChipButton(sortRow, "X  " + Short(sc.XLabel), _sortByX, () => { _sortByX = true; _sig = null; _readAt = 0; }, Keep),
        })
        {
            sb2.style.flexShrink = 0;   // long measure names stay inside their chip (they wrap to a second line instead)
            sb2.style.marginTop = 3; sb2.style.marginBottom = 3;
        }
        var sv = new ScrollView(ScrollViewMode.Vertical);
        sv.style.flexGrow = 1;
        sv.style.marginTop = 10;
        sv.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
        right.Add(sv);
        var t2 = Table(sv.contentContainer, 0);
        THead(t2, ("#", 34, true), ("NAME", 0, false), ("Y", 74, true), ("X", 74, true));
        int n = sc.Pts.Count;
        var order = _sortByX ? sc.Pts.OrderBy(p => p.RankX) : sc.Pts.OrderBy(p => p.RankY);
        foreach (var p in order)
        {
            var r = TRowEl(t2, p.Own);
            Cell(r, (_sortByX ? p.RankX : p.RankY).ToString(), 34, true, Muted);
            NameSlotIn(CellBox(r, 0, false), p);
            // Values in their band colour (by place in the league on that axis); the sorted column bold.
            Cell(r, Num(p.V.y), 74, true, Dim(RankColour(p.RankY, n), !_sortByX), !_sortByX);
            Cell(r, Num(p.V.x), 74, true, Dim(RankColour(p.RankX, n), _sortByX), _sortByX);
        }
    }

    private static void Spacer(VisualElement parent) { var sp = new VisualElement(); sp.style.flexGrow = 1; parent.Add(sp); }

    // 0.7.83: our players on the graph (Player Analytics), each with both numbers and their league ranks, in the order
    // the league table is sorted. Names as plain text (they come in as FM answers; the league table has the links).
    private static void OurPlayers(VisualElement left, Sc sc, List<Pt> owns)
    {
        int n = sc.Pts.Count;
        var h = Lbl(left, owns.Count == 1 ? "OUR PLAYER" : $"OUR PLAYERS  ·  {owns.Count}", 10.5f, Muted, true);
        h.style.letterSpacing = 1f; h.style.marginTop = 14; h.style.marginBottom = 4; h.style.flexShrink = 0;
        var t = Table(left, 0);
        THead(t, ("NAME", 0, false), ("Y", 62, true), ("RANK", 72, true), ("X", 62, true), ("RANK", 72, true));
        foreach (var p in _sortByX ? owns.OrderBy(q => q.RankX) : owns.OrderBy(q => q.RankY))
        {
            var r = TRowEl(t, false);
            NameSlotIn(CellBox(r, 0, false), p, link: false);
            Cell(r, Num(p.V.y), 62, true, RankColour(p.RankY, n), true);
            Cell(r, $"{Tip.Ord(p.RankY)}/{n}", 72, true, RankColour(p.RankY, n));
            Cell(r, Num(p.V.x), 62, true, RankColour(p.RankX, n), true);
            Cell(r, $"{Tip.Ord(p.RankX)}/{n}", 72, true, RankColour(p.RankX, n));
        }
    }

    // A point's quadrant, as FM numbers them (DrawScatter): 0 lower left, 1 upper left, 2 lower right, 3 upper right of the
    // league averages.
    private static int Zone(Pt p, Sc sc) => p.V.y >= sc.YM ? (p.V.x >= sc.XM ? 3 : 1) : (p.V.x >= sc.XM ? 2 : 0);

    // 0.7.83: how the dots spread over FM's four quadrants (FM's notes in the graph's corners), FM's best first, with how
    // many of them are ours.
    private static void Quadrants(VisualElement left, Sc sc, bool ours)
    {
        if (sc.Quads.Count != 4 || sc.Quads.All(q => string.IsNullOrWhiteSpace(q.X) && string.IsNullOrWhiteSpace(q.Y))) return;
        int hi = sc.Quads.Max(q => q.Score), lo = sc.Quads.Min(q => q.Score);
        var h = Lbl(left, "BY QUADRANT", 10.5f, Muted, true);
        h.style.letterSpacing = 1f; h.style.marginTop = 14; h.style.marginBottom = 4; h.style.flexShrink = 0;
        var t = Table(left, 0);
        string who = PlayerGrid ? "PLAYERS" : "TEAMS";
        if (ours) THead(t, ("FM'S QUADRANT", 0, false), (who, 76, true), ("OURS", 60, true));
        else THead(t, ("FM'S QUADRANT", 0, false), (who, 76, true));
        foreach (var q in sc.Quads.OrderByDescending(q => q.Score))
        {
            int all = 0, mine = 0;
            foreach (var p in sc.Pts) if (Zone(p, sc) == q.Zone) { all++; if (p.Own) mine++; }
            Color col = q.Score == hi && hi != lo ? Charts.BandGreen : q.Score == lo && hi != lo ? Charts.BandViolet : Soft;
            var r = TRowEl(t, false);
            var nc = CellBox(r, 0, false);
            var dot = new VisualElement();
            dot.style.width = 8; dot.style.height = 8; dot.style.marginRight = 8; dot.style.flexShrink = 0;
            dot.style.backgroundColor = col;
            Radius(dot, 4);
            nc.Add(dot);
            string note = string.Join("  ·  ", new[] { q.Y, q.X }.Where(x => !string.IsNullOrWhiteSpace(x)));
            var nl = Lbl(nc, note, 12.5f, col);
            Fill(nl);
            Cell(r, all.ToString(CultureInfo.InvariantCulture), 76, true, Soft);
            if (ours) Cell(r, mine.ToString(CultureInfo.InvariantCulture), 60, true, mine > 0 ? Pop : Muted, mine > 0);
        }
    }

    private static Color Dim(Color c, bool full) => full ? c : new Color(c.r, c.g, c.b, 0.72f);

    private static Color RankColour(int rank, int n)
    {
        float t = n <= 1 ? 1f : 1f - (rank - 1f) / (n - 1f);
        return Charts.Band(t);
    }

    private static string Short(string label)
    {
        if (string.IsNullOrEmpty(label)) return "";
        return label.Replace(" per Game", " / game").Replace(" Per Game", " / game").Replace(" per 90", " / 90").Replace("Ratio (%)", "%").Replace("(%)", "%");
    }

    // Plot geometry inside the canvas: room for the axis numbers left and below.
    private const float PL = 70, PR = 28, PT = 30, PB = 48;

    private static (float lo, float hi, float step) Axis(float lo, float hi)
    {
        if (hi - lo < 1e-6f) { lo -= 1; hi += 1; }
        float pad = (hi - lo) * 0.08f;
        lo -= pad; hi += pad;
        float raw = (hi - lo) / 6f;
        float mag = Mathf.Pow(10, Mathf.Floor(Mathf.Log10(raw)));
        float norm = raw / mag;
        float step = (norm < 1.5f ? 1 : norm < 2.25f ? 2 : norm < 3.5f ? 2.5f : norm < 7.5f ? 5 : 10) * mag;
        return (Mathf.Floor(lo / step) * step, Mathf.Ceil(hi / step) * step, step);
    }

    private static Rect Plot(Rect r) => new(r.x + PL, r.y + PT, Mathf.Max(10, r.width - PL - PR), Mathf.Max(10, r.height - PT - PB));

    private static void DrawScatter(VisualElement canvas, Sc sc)
    {
        var (xlo, xhi, xs) = Axis(sc.XLo, sc.XHi);
        var (ylo, yhi, ys) = Axis(sc.YLo, sc.YHi);
        var best = sc.Quads.Count == 4 ? sc.Quads.OrderByDescending(q => q.Score).First().Zone : -1;
        var worst = sc.Quads.Count == 4 ? sc.Quads.OrderBy(q => q.Score).First().Zone : -1;
        Paint(canvas, (p, rect) =>
        {
            var pr = Plot(rect);
            Vector2 At(float x, float y) => new(pr.x + pr.width * (x - xlo) / (xhi - xlo), pr.yMax - pr.height * (y - ylo) / (yhi - ylo));
            // plot area
            p.fillColor = Hex(0x141B24);
            p.BeginPath(); p.MoveTo(new Vector2(pr.x, pr.y)); p.LineTo(new Vector2(pr.xMax, pr.y)); p.LineTo(new Vector2(pr.xMax, pr.yMax)); p.LineTo(new Vector2(pr.x, pr.yMax)); p.ClosePath(); p.Fill();
            var mean = At(sc.XM, sc.YM);
            // the best and worst quadrants, faintly tinted
            void Quad(int zone, Color col)
            {
                if (zone < 0) return;
                bool upper = zone == 1 || zone == 3, rightSide = zone == 2 || zone == 3;
                float x0 = rightSide ? mean.x : pr.x, x1 = rightSide ? pr.xMax : mean.x, y0 = upper ? pr.y : mean.y, y1 = upper ? mean.y : pr.yMax;
                p.fillColor = new Color(col.r, col.g, col.b, 0.06f);
                p.BeginPath(); p.MoveTo(new Vector2(x0, y0)); p.LineTo(new Vector2(x1, y0)); p.LineTo(new Vector2(x1, y1)); p.LineTo(new Vector2(x0, y1)); p.ClosePath(); p.Fill();
            }
            Quad(best, Charts.BandGreen);
            Quad(worst, Charts.BandViolet);
            // grid
            p.strokeColor = new Color(1, 1, 1, 0.06f);
            p.lineWidth = 1;
            for (float x = xlo; x <= xhi + xs * 0.01f; x += xs) { var a = At(x, ylo); p.BeginPath(); p.MoveTo(a); p.LineTo(new Vector2(a.x, pr.y)); p.Stroke(); }
            for (float y = ylo; y <= yhi + ys * 0.01f; y += ys) { var a = At(xlo, y); p.BeginPath(); p.MoveTo(a); p.LineTo(new Vector2(pr.xMax, a.y)); p.Stroke(); }
            // averages
            p.strokeColor = new Color(1, 1, 1, 0.5f);
            p.lineWidth = 1.2f;
            DashedLine(p, new Vector2(mean.x, pr.y), new Vector2(mean.x, pr.yMax));
            DashedLine(p, new Vector2(pr.x, mean.y), new Vector2(pr.xMax, mean.y));
            // frame
            p.strokeColor = Hex(0x2B3644);
            p.lineWidth = 1;
            p.BeginPath(); p.MoveTo(new Vector2(pr.x, pr.y)); p.LineTo(new Vector2(pr.xMax, pr.y)); p.LineTo(new Vector2(pr.xMax, pr.yMax)); p.LineTo(new Vector2(pr.x, pr.yMax)); p.ClosePath(); p.Stroke();
            // dots: others first, ours on top
            foreach (var pt in sc.Pts.OrderBy(q => q.Own))
            {
                var c = At(pt.V.x, pt.V.y);
                float rr = pt.Own ? 9f : 6.5f;
                p.fillColor = Deep;
                p.BeginPath(); p.Arc(c, rr + 2f, Angle.Degrees(0), Angle.Degrees(360)); p.Fill();
                p.fillColor = pt.Own ? Pop : Hex(0x8A95A5);
                p.BeginPath(); p.Arc(c, rr, Angle.Degrees(0), Angle.Degrees(360)); p.Fill();
                if (pt.Own)
                {
                    p.strokeColor = Color.white;
                    p.lineWidth = 2f;
                    p.BeginPath(); p.Arc(c, rr + 3.5f, Angle.Degrees(0), Angle.Degrees(360)); p.Stroke();
                }
            }
        }, Keep);
    }

    private static void DashedLine(Painter2D p, Vector2 a, Vector2 b)
    {
        float len = Vector2.Distance(a, b);
        if (len < 1) return;
        var dir = (b - a) / len;
        for (float t = 0; t < len; t += 9)
        {
            p.BeginPath();
            p.MoveTo(a + dir * t);
            p.LineTo(a + dir * Mathf.Min(t + 5, len));
            p.Stroke();
        }
    }

    // Labels (axis numbers, names, quadrant notes) need the canvas size: placed from Update once it is
    // laid out, and again whenever it changes size. 0.7.83: names that came in later only place the names beside the
    // dots again (every label was made again); the time is logged for the first few. True when it placed anything.
    private static bool _namesDue;
    private static readonly List<VisualElement> DotNames = new();
    private static int _placeNotes;

    private static bool Place()
    {
        if (_canvas == null || _m == null || _canvas.panel == null) return false;
        var r = _canvas.contentRect;
        if (float.IsNaN(r.width) || r.width < 50 || r.height < 50) return false;
        var size = r.size;
        bool resized = Mathf.Abs(size.x - _placed.x) >= 1 || Mathf.Abs(size.y - _placed.y) >= 1;
        if (!resized && !(_namesDue && _m.Scatter != null)) return false;
        long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
        _namesDue = false;
        if (resized)
        {
            _placed = size;
            _canvas.Clear();
            DotNames.Clear();
            if (_m.Scatter != null) PlaceScatter(_canvas, r, _m.Scatter);
            else PlaceSpider(_canvas, r, _m.Stats);
        }
        else PlaceNames(_canvas, r, _m.Scatter);
        double ms = (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
        if (_placeNotes++ < 6) Out.Line($"expand: {(resized ? "labels placed" : "names beside the dots placed again")} on '{_m.Caption}' in {ms:0.0} ms ({DotNames.Count} names shown)");
        return true;
    }

    private static void PlaceScatter(VisualElement canvas, Rect r, Sc sc)
    {
        var (xlo, xhi, xs) = Axis(sc.XLo, sc.XHi);
        var (ylo, yhi, ys) = Axis(sc.YLo, sc.YHi);
        var pr = Plot(r);
        Vector2 At(float x, float y) => new(pr.x + pr.width * (x - xlo) / (xhi - xlo), pr.yMax - pr.height * (y - ylo) / (yhi - ylo));

        for (float x = xlo; x <= xhi + xs * 0.01f; x += xs)
        {
            var a = At(x, ylo);
            var l = Abs(canvas, Tick(x, xs), 11.5f, Muted, a.x - 40, pr.yMax + 6, 80);
            l.style.unityTextAlign = TextAnchor.UpperCenter;
        }
        for (float y = ylo; y <= yhi + ys * 0.01f; y += ys)
        {
            var a = At(xlo, y);
            var l = Abs(canvas, Tick(y, ys), 11.5f, Muted, pr.x - 66, a.y - 8, 58);
            l.style.unityTextAlign = TextAnchor.MiddleRight;
        }
        var yt = Abs(canvas, "↑  " + sc.YLabel, 13, Soft, pr.x, 4, pr.width);
        yt.style.unityFontStyleAndWeight = FontStyle.Bold;
        var xt = Abs(canvas, sc.XLabel + "  →", 13, Soft, pr.x, pr.yMax + 26, pr.width);
        xt.style.unityTextAlign = TextAnchor.UpperRight;
        xt.style.unityFontStyleAndWeight = FontStyle.Bold;

        // FM's quadrant notes in the corners, coloured by how good FM says each corner is.
        if (sc.Quads.Count == 4)
        {
            int hi = sc.Quads.Max(q => q.Score), lo = sc.Quads.Min(q => q.Score);
            foreach (var q in sc.Quads)
            {
                bool upper = q.Zone == 1 || q.Zone == 3, rightSide = q.Zone == 2 || q.Zone == 3;
                Color col = q.Score == hi && hi != lo ? Charts.BandGreen : q.Score == lo && hi != lo ? Charts.BandViolet : Soft;
                var box = new VisualElement();
                box.style.position = Position.Absolute;
                box.style.width = 260;
                box.pickingMode = PickingMode.Ignore;
                box.style.left = rightSide ? pr.xMax - 272 : pr.x + 12;
                box.style.top = upper ? pr.y + 10 : pr.yMax - 50;
                box.style.alignItems = rightSide ? Align.FlexEnd : Align.FlexStart;
                canvas.Add(box);
                Lbl(box, q.Y, 12.5f, col, true).style.unityTextAlign = rightSide ? TextAnchor.UpperRight : TextAnchor.UpperLeft;
                Lbl(box, q.X, 12.5f, col).style.unityTextAlign = rightSide ? TextAnchor.UpperRight : TextAnchor.UpperLeft;
            }
        }

        PlaceNames(canvas, r, sc);
    }

    // Names beside the dots, ours first; a name that would overlap one already placed (or a corner note) is left to the
    // hover tip. Those placed before are taken away first.
    private static void PlaceNames(VisualElement canvas, Rect r, Sc sc)
    {
        foreach (var old in DotNames) old.RemoveFromHierarchy();
        DotNames.Clear();
        var (xlo, xhi, _) = Axis(sc.XLo, sc.XHi);
        var (ylo, yhi, _) = Axis(sc.YLo, sc.YHi);
        var pr = Plot(r);
        Vector2 At(float x, float y) => new(pr.x + pr.width * (x - xlo) / (xhi - xlo), pr.yMax - pr.height * (y - ylo) / (yhi - ylo));
        var taken = new List<Rect>();
        if (sc.Quads.Count == 4)
            foreach (var q in sc.Quads)
            {
                bool upper = q.Zone == 1 || q.Zone == 3, rightSide = q.Zone == 2 || q.Zone == 3;
                float w = Mathf.Max(q.X.Length, q.Y.Length) * 12.5f * 0.56f + 8;
                taken.Add(new Rect(rightSide ? pr.xMax - 12 - w : pr.x + 12, upper ? pr.y + 10 : pr.yMax - 50, w, 36));
            }
        foreach (var pt in sc.Pts.OrderByDescending(q => q.Own))
        {
            if (pt.Name == "") continue;
            var c = At(pt.V.x, pt.V.y);
            float size = pt.Own ? 13.5f : 12f;
            // Nathan 14:57: no cut names. Generous width estimate (bold is wider); the label is not clipped.
            float w = Mathf.Min(300, pt.Name.Length * size * (pt.Own ? 0.66f : 0.6f) + 10), h = size * 1.35f;
            Rect? spot = null;
            foreach (var cand in new[]
            {
                new Rect(c.x + 12, c.y - h / 2, w, h), new Rect(c.x - 12 - w, c.y - h / 2, w, h),
                new Rect(c.x - w / 2, c.y - 12 - h, w, h), new Rect(c.x - w / 2, c.y + 12, w, h),
            })
            {
                if (cand.x < pr.x + 2 || cand.xMax > pr.xMax - 2 || cand.y < pr.y + 2 || cand.yMax > pr.yMax - 2) continue;
                if (taken.Any(t => t.Overlaps(cand))) continue;
                // 0.7.31 (A1214-D06): a whole dot (radius ~7) counts, not only its centre.
                if (sc.Pts.Any(o => o != pt && cand.Overlaps(DotRect(At(o.V.x, o.V.y))))) continue;
                spot = cand;
                break;
            }
            if (spot == null) continue;
            taken.Add(spot.Value);
            var l = Abs(canvas, pt.Name, size, pt.Own ? Pop : Soft, spot.Value.x, spot.Value.y, spot.Value.width);
            DotNames.Add(l);
            l.style.overflow = Overflow.Visible;
            l.style.textOverflow = TextOverflow.Clip;
            if (pt.Own) l.style.unityFontStyleAndWeight = FontStyle.Bold;
            l.style.unityTextAlign = spot.Value.x < c.x ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
            if (spot.Value.y > c.y + 4 || spot.Value.yMax < c.y - 4) l.style.unityTextAlign = TextAnchor.MiddleCenter;
        }
    }

    private static Rect DotRect(Vector2 c) => new Rect(c.x - 9, c.y - 9, 18, 18);

    private static Tip.Info ScatterTip(Sc sc, Vector2 lp, Rect r)
    {
        var (xlo, xhi, _) = Axis(sc.XLo, sc.XHi);
        var (ylo, yhi, _) = Axis(sc.YLo, sc.YHi);
        var pr = Plot(r);
        Pt best = null; float bd = 16f;
        foreach (var pt in sc.Pts)
        {
            var c = new Vector2(pr.x + pr.width * (pt.V.x - xlo) / (xhi - xlo), pr.yMax - pr.height * (pt.V.y - ylo) / (yhi - ylo));
            float d = Vector2.Distance(c, lp);
            if (d < bd) { bd = d; best = pt; }
        }
        if (best == null) return null;
        int n = sc.Pts.Count;
        var info = new Tip.Info { Title = best.Name == "" ? (best.Own ? "Us" : "-") : best.Name, Accent = best.Own ? Pop : Hex(0x8A95A5) };
        info.Row(Short(sc.YLabel), $"{Num(best.V.y)}  ·  {Tip.Ord(best.RankY)} of {n}");
        info.Row(Short(sc.XLabel), $"{Num(best.V.x)}  ·  {Tip.Ord(best.RankX)} of {n}");
        info.Note = $"League average {Num(sc.YM)} and {Num(sc.XM)}";
        return info;
    }

    private static string Tick(float v, float step)
    {
        int dec = step >= 1 ? 0 : step >= 0.1f ? 1 : 2;
        if (Mathf.Abs(step - Mathf.Round(step * 2) / 2) < 1e-4f && step < 1) dec = 1;
        return v.ToString("F" + dec, CultureInfo.InvariantCulture);
    }

    // ---- pizza view -----------------------------------------------------------------------------

    // ---- every measure the grid's other tiles hold (Nathan 23:15-23:18: opened tiles must be far more detailed,
    // "have them contain more"; our own analysis graphs where needed) ----------------------------------

    private sealed class PoolItem
    {
        public string Tile = "", Cat;
        public Stat S;
        public int Rank = -1, N;
        public bool Here;
    }

    private static List<PoolItem> _pool;
    private static IntPtr _poolGrid;
    private static int _poolCount;
    private static float _poolAt;

    private static readonly System.Text.RegularExpressions.Regex LowerBetter = new("Against|Conceded|Faced|Lost|Foul|Error|Mistake|PPDA|Opposition|Allowed|Offside|Card", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    private static string Key(string s)
    {
        var sb = new StringBuilder();
        foreach (var ch in s ?? "") if (char.IsLetterOrDigit(ch)) sb.Append(char.ToLowerInvariant(ch));
        return sb.ToString();
    }

    private static List<PoolItem> Pool()
    {
        if (_grid == null) return new List<PoolItem>();
        var tiles = Tiles(_grid);
        float now = Time.realtimeSinceStartup;
        if (_pool != null && _poolGrid == _grid.Pointer && _poolCount == tiles.Count && now - _poolAt < 20f)
        {
            foreach (var it in _pool) it.Here = false;
            return _pool;
        }
        var list = new List<PoolItem>();
        int read = 0, scat = 0;
        foreach (var t in tiles)
        {
            Model mm = null;
            try { mm = Read(t, names: false); } catch { }
            if (mm == null) continue;
            read++;
            string cat = Sections.CategoryFor(_grid, mm.Caption);
            if (mm.Stats != null)
                foreach (var st in mm.Stats) list.Add(new PoolItem { Tile = mm.Caption, Cat = cat, S = st });
            else if (mm.Scatter != null)
            {
                var sc = mm.Scatter;
                var own = sc.Pts.Where(p => p.Own).ToList();
                if (own.Count != 1 || sc.Pts.Count < 4) continue;
                scat++;
                var o = own[0];
                int n = sc.Pts.Count;
                foreach (var (label, v, mean, lo, hi, rank) in new[] { (sc.YLabel, o.V.y, sc.YM, sc.YLo, sc.YHi, o.RankY), (sc.XLabel, o.V.x, sc.XM, sc.XLo, sc.XHi, o.RankX) })
                {
                    if (string.IsNullOrWhiteSpace(label)) continue;
                    bool neg = LowerBetter.IsMatch(label);
                    var st = new Stat { Name = label, Short = Short(label), Neg = neg, Subj = v, Comp = mean, Min = lo, Max = hi };
                    list.Add(new PoolItem { Tile = mm.Caption, Cat = cat, S = st, Rank = neg ? n - rank + 1 : rank, N = n });
                }
            }
        }
        // One entry per measure; a ranked (scatter) entry wins over an unranked one of the same name.
        var dedup = new List<PoolItem>();
        foreach (var g in list.GroupBy(i => Key(i.S.Name)))
            dedup.Add(g.OrderByDescending(i => i.Rank > 0).First());
        _pool = dedup; _poolGrid = _grid.Pointer; _poolCount = tiles.Count; _poolAt = now;
        Note($"expand: pooled {dedup.Count} measures from {read} of {tiles.Count} tiles ({scat} scatters ranked)");
        return _pool;
    }

    // The opened tile's measures first, then the same category's from the other tiles, then the rest, up to max.
    private static List<PoolItem> Related(Model m, int max)
    {
        // 0.7.83: on Player Analytics a tile's "ours" is a different player from tile to tile: other tiles' numbers would
        // mix players, so only the tile's own measures
        var pool = PlayerGrid ? new List<PoolItem>() : Pool();
        string cat = Sections.CategoryFor(_grid, m.Caption);
        var here = new List<PoolItem>();
        if (m.Stats != null)
            foreach (var s in m.Stats)
            {
                var hit = pool.FirstOrDefault(i => Key(i.S.Name) == Key(s.Name));
                here.Add(new PoolItem { Tile = m.Caption, Cat = cat, S = s, Rank = hit?.Rank ?? -1, N = hit?.N ?? 0, Here = true });
            }
        var keys = new HashSet<string>(here.Select(i => Key(i.S.Name)));
        var others = pool.Where(i => !keys.Contains(Key(i.S.Name)) && i.Tile != m.Caption).ToList();
        var same = cat == null ? new List<PoolItem>() : others.Where(i => i.Cat == cat).ToList();
        var rest = others.Except(same).ToList();
        var outl = new List<PoolItem>(here);
        foreach (var i in same.Concat(rest)) { if (outl.Count >= max) break; outl.Add(i); }
        return outl;
    }

    private static int Score(Stat s) => Mathf.RoundToInt(s.T * 100);

    private static void BuildSpider(Model m)
    {
        var items = Related(m, 18);
        var stats = items.Select(i => i.S).ToList();
        string cat = Sections.CategoryFor(_grid, m.Caption);
        int extra = items.Count(i => !i.Here);

        // Left: FM's verdict, then every measure as a score bar, strongest first (our own analysis graph).
        var left = Box(_body, "WHERE WE STAND", 440);
        if (m.Summary != "") Para(left, m.Summary, 13.5f, Text).style.marginTop = 10;
        var sv = new ScrollView(ScrollViewMode.Vertical);
        sv.style.flexGrow = 1; sv.style.marginTop = 10;
        sv.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
        left.Add(sv);
        foreach (var it in items.OrderByDescending(i => Score(i.S)))
        {
            var s = it.S;
            int sc = Score(s);
            var r = Row(sv.contentContainer);
            r.style.minHeight = 24; r.style.alignItems = Align.Center; r.style.flexShrink = 0;
            // Whole names (Nathan's no-truncation rule): a long one wraps to a second line.
            var nl = Lbl(r, Nice(s), 12, it.Here ? Text : Soft, it.Here);
            nl.style.width = 236; nl.style.flexShrink = 0; nl.style.whiteSpace = WhiteSpace.Normal;
            nl.style.paddingTop = 2; nl.style.paddingBottom = 2;
            var bar = Slots.Bar(r, sc / 100f, Charts.Band(s.T), 8, Track);
            bar.style.flexGrow = 1; bar.style.marginLeft = 8; bar.style.marginRight = 8;
            var sl = Lbl(r, sc.ToString(CultureInfo.InvariantCulture), 12.5f, Charts.Band(s.T), true);
            sl.style.width = 30; sl.style.unityTextAlign = TextAnchor.MiddleRight; sl.style.flexShrink = 0;
            var ss = it; 
            Tip.Add(r, (_, __) => MeasureTip(ss));
        }
        // (0.7.28: no footnote. Nathan 00:39 on "Bold: this tile...": jargon. The score scale is in the
        // middle panel's key; this tile's own measures are grouped first in the table on the right.)

        var mid = Box(_body, extra > 0 ? $"PROFILE · {stats.Count} MEASURES" : "PROFILE", 0);
        mid.style.marginLeft = 14; mid.style.marginRight = 14;
        var legend = Row(mid);
        legend.style.alignItems = Align.Center;
        legend.style.marginTop = 8;
        legend.style.flexShrink = 0;
        Lbl(legend, "Score (0 = league's worst, 100 = best)", 12, Soft).style.marginRight = 4;
        foreach (var (c, w) in ScoreBands) Swatch(legend, c, w, false);
        _canvas = new VisualElement { name = "olr-expand-pizza" };
        _canvas.style.flexGrow = 1;
        _canvas.style.marginTop = 6;
        mid.Add(_canvas);
        _m.Stats = stats;   // the pizza draws the whole set (PlaceSpider reads the model)

        // EVERY MEASURE fits whole (Nathan 00:39: names cut, category labels squeezing them, a scroll bar):
        // wider panel, no per-row source label (the group header says where rows come from), compact rows
        // sized so 18 measures + 3 group headers fit the ~540 px body without scrolling. The full name and
        // source tile are in each row's hover tip too.
        var right = Box(_body, "EVERY MEASURE", 720);
        var t = Table(right, 12);
        THead(t, ("MEASURE", 0, false), ("VALUE", 62, true), ("AVG", 56, true), ("RANGE", 104, true), ("RANK", 60, true), ("SCORE", 58, true));
        string group = null;
        foreach (var it in items)
        {
            string g = it.Here ? "THIS TILE" : (cat != null && it.Cat == cat ? "MORE " + cat.ToUpperInvariant() : "OTHER DATA HUB TILES");
            if (g != group)
            {
                group = g;
                var gh = Row(t);
                gh.style.height = 21; gh.style.alignItems = Align.Center; gh.style.paddingLeft = 12;
                gh.style.borderTopWidth = 1; gh.style.borderTopColor = Hex(0x222C38);
                gh.style.backgroundColor = Hex(0x171F29);
                gh.style.flexShrink = 0;
                var gl = Lbl(gh, g, 10.5f, Muted, true); gl.style.letterSpacing = 1f;
            }
            var s = it.S;
            var r = TRowEl(t, false);
            r.style.height = 23; r.style.flexShrink = 0;
            var nc = CellBox(r, 0, false);
            var nl = Lbl(nc, Nice(s), 12.5f, it.Here ? Text : Soft);
            Fill(nl);
            Cell(r, Num(s.Subj), 62, true, Charts.Band(s.T), true);
            Cell(r, Num(s.Comp), 56, true, Muted);
            Cell(r, $"{Num(Mathf.Min(s.Min, s.Max))} – {Num(Mathf.Max(s.Min, s.Max))}", 104, true, Muted);
            Cell(r, it.Rank > 0 ? $"{Tip.Ord(it.Rank)}/{it.N}" : "–", 60, true, it.Rank > 0 ? RankColour(it.Rank, it.N) : Muted);
            var pc = CellBox(r, 58, true);
            Badge(pc, Score(s).ToString(CultureInfo.InvariantCulture), Charts.Band(s.T), Deep, 40, 18, 12);
            var ss = it;
            Tip.Add(r, (_, __) => MeasureTip(ss));
        }
        _fitTable = t; _fitBox = right; _fitNoted = false;
    }

    // After layout: log whether EVERY MEASURE fits its panel and whether any name is cut (proof for Nathan's
    // 00:39 ask); if it overflows, rows shrink to fit.
    private static VisualElement _fitTable, _fitBox;
    private static bool _fitNoted;
    internal static void CheckFit()
    {
        if (_fitNoted || _notes >= 80 || _fitTable == null || _fitTable.panel == null) return;   // 0.7.78: no walk once notes stop
        var tb = _fitTable.layout; var bb = _fitBox.layout;
        if (float.IsNaN(tb.height) || tb.height < 10 || float.IsNaN(bb.height) || bb.height < 10) return;
        _fitNoted = true;
        float avail = bb.height - 16 - (tb.y);
        int cut = 0, rows = 0;
        foreach (var e in Walk(_fitTable))
        {
            var l = e.TryCast<Label>();
            if (l == null || string.IsNullOrEmpty(l.text)) continue;
            rows++;
            var need = l.MeasureTextSize(l.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined);
            if (need.x > l.layout.width + 1.5f) cut++;
        }
        Note($"expand: EVERY MEASURE table {tb.height:0} of {avail:0} px available{(tb.height > avail ? " (OVERFLOW)" : "")}; {cut} of {rows} labels need more width than they have");
    }

    private static Tip.Info MeasureTip(PoolItem it)
    {
        var i = StatTip(it.S);
        if (it.Rank > 0) i.Row("League rank", $"{Tip.Ord(it.Rank)} of {it.N}", RankColour(it.Rank, it.N));
        if (!it.Here && it.Tile != "") i.Row("From the tile", it.Tile);
        return i;
    }

    private static void PlaceSpider(VisualElement canvas, Rect r, List<Stat> stats)
    {
        const float labelW = 170;
        float R = Mathf.Min(r.height / 2f - 34f, r.width / 2f - labelW - 22f);
        R = Mathf.Clamp(R, 60f, 300f);
        // PizzaWithLabels replaces the canvas's drawing and adds the labels.
        PizzaWithLabels(canvas, stats, r.center, R, labelW, 0f, 13f, 0f, Keep);
    }

    // ---- small table kit (soft-bordered, padded: Nathan's 14:55 rule) -------------------------

    private static VisualElement Table(VisualElement parent, float marginTop)
    {
        var t = new VisualElement();
        t.style.marginTop = marginTop;
        t.style.flexShrink = 0;
        Border(t, 1, Hex(0x2B3644));
        Radius(t, 6);
        t.style.overflow = Overflow.Hidden;
        t.style.backgroundColor = Hex(0x141B24);
        parent.Add(t);
        return t;
    }

    private static void THead(VisualElement t, params (string Text, float W, bool Right)[] cols)
    {
        var h = Row(t);
        h.style.height = 28;
        h.style.alignItems = Align.Center;
        h.style.backgroundColor = Hex(0x1A222D);
        h.style.paddingLeft = 4; h.style.paddingRight = 4;
        foreach (var c in cols)
        {
            var l = Cell(h, c.Text, c.W, c.Right, Muted);
            l.style.fontSize = 10.5f;
            l.style.letterSpacing = 0.8f;
        }
    }

    private static void TRow(VisualElement t, bool own, params (string Text, float W, bool Right, Color Col)[] cols)
    {
        var r = TRowEl(t, own);
        for (int i = 0; i < cols.Length; i++) { var c = cols[i]; Cell(r, c.Text, c.W, c.Right, c.Col, c.Col == Text || i == 1); }
    }

    private static VisualElement TRowEl(VisualElement t, bool own)
    {
        var r = Row(t);
        r.style.height = 30;
        r.style.alignItems = Align.Center;
        r.style.borderTopWidth = 1; r.style.borderTopColor = Hex(0x222C38);
        r.style.paddingLeft = 4; r.style.paddingRight = 4;
        if (own) r.style.backgroundColor = new Color(Pop.r, Pop.g, Pop.b, 0.10f);
        return r;
    }

    private static VisualElement CellBox(VisualElement row, float w, bool right)
    {
        var c = new VisualElement();
        c.style.flexDirection = FlexDirection.Row;
        c.style.alignItems = Align.Center;
        c.style.justifyContent = right ? Justify.FlexEnd : Justify.FlexStart;
        c.style.paddingLeft = 8; c.style.paddingRight = 8;
        c.style.overflow = Overflow.Hidden;
        if (w > 0) { c.style.width = w; c.style.flexShrink = 0; } else { c.style.flexGrow = 1; c.style.flexBasis = 0; c.style.minWidth = 60; }
        row.Add(c);
        return c;
    }

    private static Label Cell(VisualElement row, string text, float w, bool right, Color col, bool bold = false)
    {
        var c = CellBox(row, w, right);
        var l = Lbl(c, text, 13, col, bold);
        l.style.unityTextAlign = right ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
        if (w <= 0) Fill(l);
        return l;
    }

    private static void Swatch(VisualElement parent, Color c, string text, bool round)
    {
        var sw = new VisualElement();
        sw.style.width = 11; sw.style.height = 11; sw.style.marginLeft = 16; sw.style.marginRight = 7;
        sw.style.backgroundColor = c;
        Radius(sw, round ? 6 : 2);
        parent.Add(sw);
        Lbl(parent, text, 12, Soft);
    }

    private static Label Abs(VisualElement parent, string text, float size, Color col, float left, float top, float width)
    {
        var l = Lbl(parent, text, size, col);
        l.style.position = Position.Absolute;
        l.style.left = left;
        l.style.top = top;
        l.style.width = width;
        l.style.overflow = Overflow.Hidden;
        l.style.whiteSpace = WhiteSpace.NoWrap;
        l.style.textOverflow = TextOverflow.Ellipsis;
        return l;
    }

    // ---- helpers --------------------------------------------------------------------------------

    private static IEnumerable<VisualElement> Walk(VisualElement e, int depth = 0)
    {
        if (e == null || depth > 60) yield break;
        yield return e;
        int n = e.hierarchy.childCount;
        for (int i = 0; i < n; i++)
        {
            var c = e.hierarchy[i];
            if (c == null || c.name == RootName) continue;
            foreach (var d in Walk(c, depth + 1)) yield return d;
        }
    }

    private static bool Displayed(VisualElement e, VisualElement top)
    {
        for (var a = e; a != null && (top == null || a.Pointer != top.Pointer); a = a.hierarchy.parent)
            if (a.resolvedStyle.display == DisplayStyle.None) return false;
        return true;
    }

    private static bool Under(VisualElement e, VisualElement top, string name)
    {
        for (var a = e?.hierarchy.parent; a != null && a.Pointer != top.Pointer; a = a.hierarchy.parent)
            if (a.name == name) return true;
        return false;
    }

    private static bool HasClass(VisualElement e, string cls, int depth)
    {
        if (e == null || depth > 8) return false;
        if (e.ClassListContains(cls)) return true;
        for (int i = 0; i < e.hierarchy.childCount; i++)
            if (HasClass(e.hierarchy[i], cls, depth + 1)) return true;
        return false;
    }

    private static string TextOf(VisualElement e)
    {
        var t = e?.TryCast<TextElement>();
        return t == null ? null : Fm.Text(t.text ?? "");
    }

    private static string Clean(string s) => string.IsNullOrWhiteSpace(s) ? "" : string.Join(" ", s.Split((char[])null, StringSplitOptions.RemoveEmptyEntries));

    private static string Chip(string s)
    {
        s = Clean(s);
        if (s.StartsWith("Performing ", StringComparison.OrdinalIgnoreCase)) s = s.Substring(11);
        return s.Length > 0 ? char.ToUpperInvariant(s[0]) + s.Substring(1) : s;
    }

    // 0.7.64 (B61 log 50.3 KB, over the 50 KB budget; expand's 76 lines were 8.1 KB): the lines that repeat with every
    // opened tile have their own caps, so they no longer spend the rest's.
    private static int _openNotes, _pinNotes, _builtNotes;

    private static void Note(string s)
    {
        if (_notes++ < 80) Out.Line(s);
    }
}
