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
// (owner 13 Dec 20:05: "When clicked, I want them to expand to the space in red, with navigation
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
    private static readonly string[] GridNames = { "ScalableBindableGridLayoutElement_TeamAnalysis", "ScalableBindableGridLayoutElement_PlayerAnalytics",
        "ScalableBindableGridLayoutElement_SetPieceAnalysis" };   // 0.9.9: its graphs opened FM's own pop-up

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
        public DynamicReference Ref;   // 0.7.83: its name is to be asked for (queued by the read, then let go)
    }

    private sealed class Sc
    {
        public readonly List<Pt> Pts = new();
        public float XLo, XHi, YLo, YHi, XM, YM;      // XM, YM: FM's own means, only for telling two reads apart
        private Guards.Mids? _ax, _ay;                // the points' median, mean and quarters: what is drawn and said
        public Guards.Mids AllX => _ax ??= Guards.Middle(Pts.Select(p => p.V.x)) ?? new(XM, XM, XM, XM);
        public Guards.Mids AllY => _ay ??= Guards.Middle(Pts.Select(p => p.V.y)) ?? new(YM, YM, YM, YM);
        public string XLabel = "", YLabel = "";
        public bool One;           // about one player, the one marked (ManPage)
        public bool LowX, LowY;   // less is better on that axis (from its name)
        public readonly List<(int Zone, string X, string Y, int Score)> Quads = new();
        public string All = "";    // who the dots are where they are every player's of the league (Everyone)
    }

    private sealed class Model
    {
        public string Caption = "", Comp = "", Summary = "", Chip = "";
        public List<Stat> Stats;
        public Sc Scatter;
        public string Sig;
        public Color? ChipCol;   // 0.9.0: the verdict is Insight's graph's own (its colour goes with it)
    }

    // ---- finding the Data Hub ---------------------------------------------------------

    // From KeyFindings.Notice (every FM spider chart as it draws): the Data Hub's tab switch.
    public static void NoticeSwitch(VisualElement sw)
    {
        if (sw == null || sw.name != SwitchName) return;
        if (_switch != null && _switch.Pointer == sw.Pointer) return;
        // a graph of the Data Hub got figures while a player's page lies over it: it is taken up again when that page has gone (LeaveMan)
        if (_man != null && _switch?.panel != null && OnShow(_switch)) { _hub = sw; return; }
        _man = _hub = null;
        Close("new Data Hub");
        DropNames();
        DropTiles();
        _prepGrid = null;
        _gridSeen = IntPtr.Zero;
        _root?.RemoveFromHierarchy();
        _root = null;
        _elsewhere = false;
        _switch = sw;
        _host = sw.hierarchy.parent;
        _hookAt = 0;
        Note($"expand: Data Hub tab switch found (in #{_host?.name})");
        // 0.10.4: back from a page opened out of the Data Hub: on the tab it was left on
        int tab = BackTo.TakeTab(Time.realtimeSinceStartup);
        if (tab >= 0 && tab != ShownIndex()) { _pendingTab = tab; Note($"expand: back on the Data Hub: page {tab} is selected again"); }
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
        // 0.9.9: a name clicked in our view, before FM acts on it (LinkPrefix)
        int links = 0;
        foreach (var t in new[] { typeof(EmbeddedDataHandler.TeamReferenceDataHandler), typeof(EmbeddedDataHandler.ClubReferenceDataHandler),
            typeof(EmbeddedDataHandler.PersonReferenceClickedHandler), typeof(EmbeddedDataHandler.GenericClickedHandler), typeof(EmbeddedDataHandler.DataReferenceHandlerBase) })
            try
            {
                var m = HarmonyLib.AccessTools.DeclaredMethod(t, "HandleClicked");
                if (m == null) continue;
                h.Patch(m, prefix: new HarmonyLib.HarmonyMethod(typeof(Expand), nameof(LinkPrefix)));
                links++;
            }
            catch (Exception e) { Out.Line($"expand: could not watch clicks on names ({t.Name}): {Settings.FirstLine(e.Message)}"); }
        Out.Line($"expand: watching FM's cards; clicks on names watched in {links} place(s)");
    }

    private static void CardPostfix(BaseCardTemplateImpl __instance)
    {
        try { NoticeCard(__instance); } catch { }
        Fade.Card(__instance);
    }

    private static void ScatterPostfix(FMScatterChart __instance)
    {
        try { NoticeChart(__instance); } catch { }
        try { ClubTint.Watch(__instance); } catch { }
        // 0.7.37 (D07, B7): the Data Hub's switch was only ever found from a SPIDER chart (KeyFindings.Notice).
        // Opened straight onto Player Analytics (scatters only) nothing drew a spider, so the switch, the
        // section bar, the picker and tile expansion never started. Scatter charts now find it too.
        try
        {
            var e = (VisualElement)__instance;
            for (int i = 0; i < 60 && e != null; i++, e = e.hierarchy.parent)
            {
                // 0.7.83: a chart on the grid whose tiles are found ahead got new numbers: its tiles' data and measures are
                // looked at again
                if (_watchGrid != IntPtr.Zero && e.Pointer == _watchGrid)
                {
                    if (_chartPtrs.Contains(__instance.Pointer)) DataSet();
                    else MarkStale(__instance.Pointer);   // a chart the walk didn't meet
                }
                if (e.name == RootName || e.name == "olr-expand" || e.name == "olr-keyfindings") return;
                if (e.name == SwitchName) { if (_switch == null || _switch.Pointer != e.Pointer) Note("expand: Data Hub switch found from a scatter chart"); NoticeSwitch(e); return; }
            }
        }
        catch { }
    }

    // 0.7.83 (second review): from Charts (FM made or refilled a pizza's labels, which it does for new numbers): a pizza on
    // the grid whose tiles are found ahead got numbers, so the tiles' data and the measures read from them are looked at
    // again (only scatter data was noticed: a change to pizzas alone left old numbers in the related measures). A pizza the
    // walk didn't meet is looked for above (it may be a tile the list lacks).
    internal static void SpiderData(FMSpiderChart ch)
    {
        try
        {
            if (_watchGrid == IntPtr.Zero || ch == null) return;
            var cp = ch.Pointer;
            if (_chartPtrs.Contains(cp)) { DataSet(); Refilled[cp] = _dataGen; return; }
            IntPtr sw = _switch != null ? _switch.Pointer : IntPtr.Zero;
            int up = 0;
            for (var a = ch.hierarchy.parent; a != null && up < 60; a = a.hierarchy.parent, up++)
            {
                var ap = a.Pointer;
                if (ap == _watchGrid) { MarkStale(cp); return; }
                if (ap == sw) return;   // the grids are under the Data Hub switch: past it, not on the grid
            }
        }
        catch { }   // never in the way of the pizza's own colouring (Charts, the same hook)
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
    // 0.7.86 (L2): when the last left click came (realtimeSinceStartup; -100 before the first): the census looks for a
    // changed screen soon after it
    internal static float LastClickAt => _downAt;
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
            if (a.name == RootName || a.name == "olr-keyfindings" || ManPage.Grid(a)) break;   // (a player's page is itself one of FM's cards)
            if (a.TryCast<BaseCardTemplateImpl>() != null) { NoticeCard(a); return; }
        }
        if (NotInCard.Count > 5000) NotInCard.Clear();
        NotInCard.Add(chart.Pointer);
    }

    private static VisualElement ShownGrid()
    {
        if (_switch == null || _host == null) return null;
        if (_man != null) return _man.panel != null && Displayed(_man, _host) ? _man : null;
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
                var c0 = want == null || hit.Tile == null ? null : ChartOf(hit.Tile);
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
                    // open the same FM card (owner 22:52: lay it out like the Data Hub view).
                    if (ManPage.Grid(grid) && UseMan(grid)) { Open(grid, tile, card); break; }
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
    private static void UseContext(VisualElement pin, VisualElement host = null)
    {
        if (pin == null || (_switch != null && _switch.Pointer == pin.Pointer)) return;
        if (!_elsewhere && _switch != null) _hub = _switch;
        _man = null;
        Close("other analytics panel");
        DropNames();
        DropTiles();
        _prepGrid = null;
        _gridSeen = IntPtr.Zero;
        _root?.RemoveFromHierarchy();
        _root = null;
        _switch = pin;
        _host = host ?? pin.hierarchy.parent ?? pin;
        _elsewhere = true;
        _tabsMarked = IntPtr.Zero;
    }

    private static bool _elsewhere;
    // Also while the view is another page's: the Data Hub stays open under a player's page, and is not to be let go of for that
    internal static VisualElement DataHubSwitch => !_elsewhere ? _switch : _hub?.panel != null ? _hub : null;

    // ---- a player's own Player Analytics (owner 27 Dec 2026, on 0.41.0: "make these graphs interactable like they are in the data hub") ----
    //
    // Its grid is not under the Data Hub's switch, so its clicks opened FM's small card. It is heard like a page of the Data Hub now: a click
    // on a graph opens Outlier's view over the page (its title, the list and the graphs), Back returns to it. While it is on screen the view
    // is that page's; afterwards it is the Data Hub's again where that is still open underneath.

    private static VisualElement _man, _hub, _manSeen;          // its grid while the view is that page's; the Data Hub's switch meanwhile; the last grid heard
    private static float _manAt;

    // From TileRows: that page has got its graphs
    internal static void Listen(VisualElement grid)
    {
        if (grid == null || _manSeen != null && _manSeen.Pointer == grid.Pointer) return;
        _manSeen = grid;
        _manAt = 0f;
        Hook(grid);
    }

    // What the view covers: the block with the page's title, the list and the graphs in it (playergraphs.py)
    private static bool UseMan(VisualElement grid)
    {
        if (_man != null && _man.Pointer == grid.Pointer) return true;
        VisualElement block = null;
        int up = 0;
        for (var a = grid.hierarchy.parent; a != null && block == null && up < 10; a = a.hierarchy.parent, up++)
            for (int i = 0; i < a.hierarchy.childCount; i++) if (a.hierarchy[i]?.name == Picker.Slot) { block = a; break; }
        var host = block?.hierarchy.parent;
        while (host != null && host.TryCast<BindableSwitchElement>() != null) host = host.hierarchy.parent;     // FM's switches choose among their children
        if (host == null) return false;
        UseContext(block, host);
        _man = grid;
        Note($"expand: a player's own page: the view covers #{block.name} {block.worldBound.width:0}x{block.worldBound.height:0} (in #{host.name} {host.GetType().Name})");
        return true;
    }

    // Each frame: the page's view is made ready soon after it is seen, or at once for a click
    private static void TickMan(float now)
    {
        if (_manSeen == null) return;
        if (_manSeen.panel == null) { _manSeen = null; return; }
        bool click = _pendingTile != null && _pendingGrid != null && _pendingGrid.Pointer == _manSeen.Pointer;
        if (_man != null && _man.Pointer == _manSeen.Pointer || !click && (now < _manAt || _tile != null || _card != null || _closing > 0)) return;
        _manAt = now + 0.5f;
        if (!click && !OnShow(_manSeen) || UseMan(_manSeen)) return;
        _pendingGrid = _pendingTile = null;
        _manSeen = null;
        Note("expand: a player's own page is not as expected: its graphs don't open");
    }

    // The page has gone, or another lies over it
    private static void LeaveMan()
    {
        var hub = _hub;
        LetGo("the player's page left the screen");
        if (hub?.panel != null) NoticeSwitch(hub);
    }

    private static void LetGo(string why)
    {
        DropCard(Time.realtimeSinceStartup);
        Close(why);
        DropNames();
        DropTiles();
        _prepGrid = null;
        _gridSeen = IntPtr.Zero;
        _root?.RemoveFromHierarchy();
        _root = null;
        _switch = _host = _man = _hub = null;
        _elsewhere = false;
        Hooked.Clear();
    }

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
            var c = ChartOf(t);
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
        if (Links.Count > 0) SendLinks(now);
        TickOrphan(now);
        try { CheckFit(); } catch { _fitNoted = true; }
        TickMan(now);
        if (_switch == null)
        {
            // No Data Hub on screen: FM cards from other analytics panels are still taken over.
            if (Cards.Count > 0 && now >= _cardAt) { _cardAt = now + 0.05f; TryCards(now); }
            if (_switch == null) return;
        }
        if (_switch.panel == null || _host == null || _host.panel == null)
        {
            if (_elsewhere) LeaveMan(); else LetGo("Data Hub left the screen");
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
        // with a graph open too, once the Data Hub is on screen again: its tabs and graphs are its own from there on
        if (_man != null && !OnShow(_switch) && (_tile == null || _hub?.panel != null && OnShow(_hub))) { LeaveMan(); return; }
        if (_tile == null) { Prepare(now); return; }
        // 0.7.83: nothing changed in the view's panel or the grid's since the last frame's checks (a still screen) and
        // nothing is queued: the checks and the pinning wait, for up to half a second (they ran every frame: 72 to 79 ms
        // and about 3 MB a minute with a tile open and the mouse still, 19 Dec)
        uint pv = Ui.Ver(_root), gv = Ui.Ver(_grid);
        bool still = pv != 0 && pv == _stillVer && gv == _stillGridVer && now < _stillUntil && Idle();
        CountStill(now, still);
        if (!still)
        {
            if (_card != null && (_card.panel == null || !Displayed(_card, null))) { Close("FM's card closed"); return; }
            if (_tile.panel == null || _grid.panel == null || !Displayed(_grid, _host))
            {
                // The owner 22:13: the Data Hub tabs must work from a tile. A tab click now reaches FM's tab bar
                // (the invisible card layer lets it through); FM switches page, and our view and FM's card go.
                DropCard(now);
                Close("tile or tab no longer shown");
                return;
            }
            Enforce(now);
        }
        else if (RailFold.Open != _aside) Enforce(now);
        // 0.7.83: one heavy step a frame. The frame that puts the view up (FM's card layer let through) does no more; the
        // tile is read in a frame of its own and the view built in the next; rows, name asks and link texts are made a
        // little a frame, in frames that did none of these (19 Dec: one frame of 34 ms on opening a Player Analytics tile)
        if (_openedNow) { _openedNow = false; Settle(now); return; }
        // 0.9.4: the club's colour came after the view was built
        if (_buildNext == null && _sig != null && _m?.Scatter != null && _tintSeen != ClubTint.Version)
        {
            _tintSeen = ClubTint.Version;
            if (TintOf(_m.Scatter).InkRgb != _tintBuilt) _buildNext = _m;
        }
        if (_buildNext != null) { var b = _buildNext; _buildNext = null; Build(b); Settle(now); return; }
        // 0.7.83 (fourth review): a tile never read since it opened (reads every 0.3 s) is given back to FM after 1.5 s:
        // the view had nothing to show and no bar, and stayed over the page until the tab changed
        if (_sig == null && now - _openedAt >= 1.5f) { GiveUp(); return; }
        if (ReadNow(now)) { if (!still) Settle(now); return; }
        if (still) return;
        if (!Place()) Work();
        Settle(now);
    }

    private static uint _stillVer, _stillGridVer;
    private static float _stillUntil, _builtAt, _missingAt;
    private static double _readMs;
    private static int _tintSeen;
    private static Model _buildNext;   // read in the last frame, built in this one

    private static bool Idle() => LinkQ.Count == 0 && RowQ.Count == 0 && AskQ.Count == 0 && ManQ.Count == 0 && !_namesDue && !_openedNow && _buildNext == null;

    // After the frame's own changes, so they don't count as a change in the next frame.
    private static void Settle(float now)
    {
        _stillVer = Ui.Ver(_root);
        _stillGridVer = Ui.Ver(_grid);
        _stillUntil = now + 0.5f;
    }

    // 0.7.83 (review): how many frames with a tile open skipped the checks, logged each minute a tile stays open (first 4).
    private static int _frames, _stillFrames, _stillNotes;
    private static float _countFrom;

    private static void CountStill(float now, bool still)
    {
        _frames++;
        if (still) _stillFrames++;
        if (now - _countFrom < 60f) return;
        if (_stillNotes++ < 4) Out.Line($"expand: with a tile open, {_stillFrames} of {_frames} frames in the last {now - _countFrom:0} s skipped the checks (nothing changed on screen)");
        _frames = _stillFrames = 0;
        _countFrom = now;
    }

    // The tile's own numbers and names, read again: 0.3 s after opening, then when FM's elements changed, a name came in,
    // names are missing (every 4 s for 15 s after the build) or every 10 s. New numbers are built in the next frame; names
    // that came in are written into the view at once. True when the tile was read.
    private static bool ReadNow(float now)
    {
        if (now < _readAt) return false;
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
        if (_sig != null && !names && !Ui.Changed(Ui.HierVer(_grid), ref _readHv, now, ref _readHvAt, 10f)) return false;
        long r0 = System.Diagnostics.Stopwatch.GetTimestamp();
        var m = Read(_tile);
        _readMs = Ms(r0);
        if (m == null || m.Sig == _sig) return true;
        // 0.7.83: names arriving for the points on show are written into the view (it used to be built again)
        if (_sig != null && SamePoints(_m, m)) { _sig = m.Sig; Rename(m); return true; }
        _sig = m.Sig;
        _buildNext = m;
        return true;
    }

    private static double Ms(long t0) => (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;

    private static float _openedAt;
    private static int _giveUpNotes;

    private static void GiveUp()
    {
        var t = _tile;
        bool card = _card != null;
        if (t != null) GaveUp[t.Pointer] = (t, _dataGen);
        if (_giveUpNotes++ < 4) Note($"expand: a tile opened but couldn't be read in 1.5 s: given back to FM ({(card ? "FM's card shown" : "its next click goes to FM")})");
        Close("tile could not be read");
    }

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
            if (a.name == "layout-tile-base-container") return KindFast(a) != 0 ? a : null;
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

    // 0.7.83 (review): the same from the tiles found ahead, while the tile's chart is still there with data (a click asked
    // three times, each a walk of the whole tile with two type checks an element); else as above.
    private static int KindFast(VisualElement tile)
    {
        if (GivenBack(tile)) return 0;
        try { if (_tileInfo.TryGetValue(tile.Pointer, out var ti) && StillDrawn(ti)) return ti.Kind; }
        catch { }
        return KindOf(tile);
    }

    // A tile's chart with data: the one found ahead while it is still there with data, else looked for in the tile.
    private static VisualElement ChartOf(VisualElement tile)
    {
        if (GivenBack(tile)) return null;
        try { if (_tileInfo.TryGetValue(tile.Pointer, out var ti) && StillDrawn(ti)) return ti.Chart; }
        catch { }
        return ChartIn(tile);
    }

    // 0.7.83 (fourth review): a tile opened but never readable is given back to FM (GiveUp): its clicks and its card are
    // FM's until FM sets numbers on the grid again. The entry holds the tile, so its address can't pass to another.
    private static readonly Dictionary<IntPtr, (VisualElement Tile, int Gen)> GaveUp = new();
    private static bool GivenBack(VisualElement tile) => GaveUp.Count > 0 && GaveUp.TryGetValue(tile.Pointer, out var g) && g.Gen == _dataGen;

    // A tile found with a chart Outlier draws, its chart still there with its points (no numbers changed on the grid since
    // the last look), or still readable (they did).
    private static bool StillDrawn(TileInfo ti) => ti.Kind != 0 && ti.Chart.panel != null && (_tilesGen == _dataGen ? HasPoints(ti) : HasData(ti));

    // ---- 0.7.83 (review): the shown grid's tiles, found ahead ----------------------------------------------------------
    //
    // Opening a tile needs the grid's tiles in order (the bar's "n of N", Previous and Next) and, on Team Analytics, the
    // other tiles' measures (Pool). Both were found in the frame that built the view: a walk of the whole grid with two
    // type checks an element, then a read of every tile. Now, while a Data Hub page shows and no tile is open, the walk is
    // made a millisecond a frame (from a second after the page appears; a chart's own parts are not walked), then the
    // measures a tile a frame. Before use the list is checked: the same grid, as many tile boxes, every tile and its chart
    // still there, each tile shown or hidden as it was, no empty chart filled since (and, after FM set a chart's numbers,
    // every chart's data); it is then put in the order the tiles sit in now. If anything differs, the grid is walked at
    // once, as before.

    private sealed class TileInfo
    {
        public VisualElement Tile;
        public FMScatterChart Sc;   // the tile's chart with data (with Kind 0: its first chart)
        public FMSpiderChart Sp;
        public int Kind;            // 1 scatter, 2 spider, 0 no chart with data
        public bool Shown;
        public readonly List<(FMScatterChart Sc, FMSpiderChart Sp)> All = new();   // every chart met in the box
        public VisualElement Chart => Sc != null ? Sc : Sp;
    }

    // Readable as the view reads it (exact; a pizza's subject numbers looked at).
    private static bool HasData(TileInfo ti) => ti.Sc != null ? ScatterHasData(ti.Sc) : ti.Sp != null && SpiderValid(ti.Sp);
    // Its points still there (a few calls).
    private static bool HasPoints(TileInfo ti) => ti.Sc != null ? ScatterHasData(ti.Sc) : ti.Sp != null && SpiderHasPoints(ti.Sp);
    private static bool ScatterHasData(FMScatterChart sc) { var d = sc.ChartData?.DataPoints; return d != null && d.Count > 0; }

    private static bool SpiderHasPoints(FMSpiderChart sp)
    {
        var series = sp.m_dataSeriesList;
        if (series == null || series.Count == 0) return false;
        var d = series[0]?.DataPoints;
        return d != null && d.Count >= 3;
    }

    // 0.7.83 (second review): what decides whether KeyFindings.Stats reads a pizza (at least 3 points, each a record with
    // a subject number), without reading the rest of each measure (names and the other four numbers: about four times
    // the calls).
    private static bool SpiderValid(FMSpiderChart sp)
    {
        try
        {
            var series = sp.m_dataSeriesList;
            if (series == null || series.Count == 0) return false;
            var dps = series[0]?.DataPoints;
            int n = dps == null ? 0 : dps.Count;
            if (n < 3) return false;
            for (int i = 0; i < n; i++)
            {
                var r = dps[i]?._DataRef_k__BackingField?.TryCast<Record>();
                if (r == null || Charts.Field(r, null, "SubjectStatValue") == null) return false;
            }
            return true;
        }
        catch { return false; }
    }

    private sealed class TileScan
    {
        public VisualElement Grid;
        public readonly Stack<VisualElement> Stack = new();
        public readonly List<TileInfo> Found = new();
        public readonly Dictionary<IntPtr, TileInfo> ByTile = new();
        public readonly HashSet<IntPtr> Charts = new();
        public readonly List<VisualElement> ChartEls = new();   // held: an address in Charts can't pass to a new chart
        public int Seen, Frames, Gen;
        public long Boxes;
        public double Ms, Max;
    }

    private static TileScan _scan;                   // the walk under way (no tile open)
    private static List<TileInfo> _tileAll;          // every tile box with a chart, as last found
    private static List<VisualElement> _tiles;       // the tiles with a chart Outlier draws, shown, in order
    private static readonly Dictionary<IntPtr, TileInfo> _tileInfo = new();
    private static IntPtr _tilesGrid, _watchGrid;
    private static HashSet<IntPtr> _chartPtrs = new();   // every chart met in the last walk
    private static List<VisualElement> _chartEls = new();   // the same charts, held
    private static long _tilesBoxes;
    private static int _tilesVer, _tilesGen, _tilesHeld = -1, _dataGen, _scanNotes, _poolNotes, _prepFails;
    // Charts on the grid that got numbers but weren't met by the walk the list came from (a chart put in a box, or a tile
    // the list lacks), with the data count when it happened: the list is looked for again until a walk that began after
    // the mark is done (one that met the chart, or began after it and so found it gone).
    private static readonly Dictionary<IntPtr, int> StaleCharts = new();

    // 0.7.83 (fourth review): pizzas the walk met that FM filled again since, with the data count then. The data look
    // reads these exactly (a refill can leave a pizza with its points but a gap where a number was, which the view
    // can't read); the rest only by their point counts.
    private static readonly Dictionary<IntPtr, int> Refilled = new();
    private static int _gridFills;   // chart fills seen on the watched grid (the log's evidence of how often FM fills)

    private static void MarkStale(IntPtr chart)
    {
        _dataGen++;
        _gridFills++;
        _dirtyAt = Time.realtimeSinceStartup;
        StaleCharts[chart] = _dataGen;
    }

    private static void DataSet()
    {
        _dataGen++;
        _gridFills++;
        _dirtyAt = Time.realtimeSinceStartup;
    }
    private static float _dirtyAt;

    private static TileScan NewScan(VisualElement grid)
    {
        var s = new TileScan { Grid = grid, Boxes = Boxes(grid), Gen = _dataGen };
        s.Stack.Push(grid);
        _watchGrid = grid.Pointer;
        return s;
    }

    // The tile boxes in a grid (FM's own query, no walk of ours), as one number from their count and addresses: a box
    // added, taken away or swapped for another changes it; the same boxes in another order don't.
    private static long Boxes(VisualElement grid)
    {
        try
        {
            var list = UQueryExtensions.Query(grid).Name("layout-tile-base-container").ToList();
            int n = list.Count;
            long h = n;
            for (int i = 0; i < n; i++)
            {
                var b = list[i];
                // each address mixed, then summed: the same boxes give the same number in any order (Order sorts them)
                ulong x = b == null ? 0UL : unchecked((ulong)b.Pointer.ToInt64() * 0x9E3779B97F4A7C15UL);
                h = unchecked(h + (long)(x ^ (x >> 29)));
            }
            return h;
        }
        catch { return -1; }
    }

    // Walks on until the budget is spent (looked at every 8 elements; 0: no budget). True once the walk is done.
    private static bool ScanStep(TileScan s, double budgetMs)
    {
        long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
        long stop = budgetMs > 0 ? t0 + (long)(budgetMs * System.Diagnostics.Stopwatch.Frequency / 1000.0) : long.MaxValue;
        int k = 0;
        while (s.Stack.Count > 0 && s.Seen < 40000)
        {
            if ((++k & 7) == 0 && System.Diagnostics.Stopwatch.GetTimestamp() > stop) break;
            var e = s.Stack.Pop();
            s.Seen++;
            var sc = e.TryCast<FMScatterChart>();
            var sp = sc == null ? e.TryCast<FMSpiderChart>() : null;
            if (sc == null && sp == null)
            {
                var h = e.hierarchy;
                for (int i = h.childCount - 1; i >= 0; i--) { var c = h[i]; if (c != null) s.Stack.Push(c); }   // in screen order
                continue;
            }
            // a chart (its own parts hold no tiles); the clock looked at again after it (a pizza's check reads its records)
            if (s.Charts.Add(e.Pointer)) s.ChartEls.Add(e);
            Found(s, e, sc, sp, sc != null ? ScatterHasData(sc) : SpiderValid(sp));
            if (System.Diagnostics.Stopwatch.GetTimestamp() > stop) break;
        }
        double ms = Ms(t0);
        s.Frames++;
        s.Ms += ms;
        if (ms > s.Max) s.Max = ms;
        return s.Stack.Count == 0 || s.Seen >= 40000;
    }

    // A chart met in the walk. Its tile is the nearest tile box above it (FM nests the analytics tiles inside one big block
    // tile, so the outermost box is the whole block); a tile's first chart with data is its chart.
    private static void Found(TileScan s, VisualElement chart, FMScatterChart sc, FMSpiderChart sp, bool data)
    {
        VisualElement tile = null;
        for (var a = chart.hierarchy.parent; a != null && a.Pointer != s.Grid.Pointer; a = a.hierarchy.parent)
            if (a.name == "layout-tile-base-container") { tile = a; break; }
        if (tile == null) return;
        if (s.ByTile.TryGetValue(tile.Pointer, out var ti))
        {
            ti.All.Add((sc, sp));
            if (ti.Kind == 0 && data) { ti.Sc = sc; ti.Sp = sp; ti.Kind = sc != null ? 1 : 2; }
            return;
        }
        ti = new TileInfo { Tile = tile, Sc = sc, Sp = sp, Kind = !data ? 0 : sc != null ? 1 : 2, Shown = tile.areAncestorsAndSelfDisplayed };
        ti.All.Add((sc, sp));
        s.ByTile[tile.Pointer] = ti;
        s.Found.Add(ti);
    }

    // The order the tiles sit in: rows (bands of 20 units by their top), then left to right.
    private static List<TileInfo> Order(IEnumerable<TileInfo> tiles)
    {
        var keyed = new List<(TileInfo T, float Y, float X)>();
        foreach (var ti in tiles) { var wb = ti.Tile.worldBound; keyed.Add((ti, Mathf.Round(wb.y / 20f), wb.x)); }
        return keyed.OrderBy(k => k.Y).ThenBy(k => k.X).Select(k => k.T).ToList();
    }

    private static void FinishScan(TileScan s, string how)
    {
        // 0.7.83 (fourth review): a walk over several frames recorded each tile's display when it met it; read again
        // (one call a tile), and a tile whose chart went from it since isn't offered (the next look walks again)
        if (s.Frames > 1)
            foreach (var t in s.Found)
            {
                t.Shown = t.Tile.areAncestorsAndSelfDisplayed;
                if (t.Kind != 0 && t.Chart.panel == null) t.Kind = 0;
            }
        var order = Order(s.Found.Where(t => t.Kind != 0 && t.Shown));
        // the same tiles with the same charts in the same order: the measures read from them (Pool) still hold
        bool same = _tiles != null && _tilesGrid == s.Grid.Pointer && order.Count == _tiles.Count;
        for (int i = 0; same && i < order.Count; i++)
            same = order[i].Tile.Pointer == _tiles[i].Pointer && _tileInfo.TryGetValue(order[i].Tile.Pointer, out var was) && was.Chart.Pointer == order[i].Chart.Pointer;
        _tileAll = s.Found;
        _tileInfo.Clear();
        foreach (var ti in s.Found) _tileInfo[ti.Tile.Pointer] = ti;
        _chartPtrs = s.Charts;
        _chartEls = s.ChartEls;
        _tiles = order.Select(t => t.Tile).ToList();
        _tilesGrid = s.Grid.Pointer;
        _watchGrid = s.Grid.Pointer;
        _tilesBoxes = s.Boxes;
        _tilesGen = s.Gen;
        // marks this walk settles: made before it began, or for a chart it met (numbers set after it met them are
        // the data look's: _tilesGen is the walk's start)
        if (StaleCharts.Count > 0)
            foreach (var kv in StaleCharts.ToList())
                if (kv.Value <= s.Gen || s.Charts.Contains(kv.Key)) StaleCharts.Remove(kv.Key);
        // refills before the walk began: its own exact read is newer
        if (Refilled.Count > 0)
            foreach (var kv in Refilled.ToList())
                if (kv.Value <= s.Gen) Refilled.Remove(kv.Key);
        _tilesHeld = Beat.Count;
        if (!same) _tilesVer++;
        if (_scanNotes++ < 8)
            Out.Line($"expand: {_tiles.Count} tiles found on #{s.Grid.name} {how} ({s.Seen} elements, {s.Frames} frame(s), {s.Ms:0.0} ms, at most {s.Max:0.0} ms a frame{(s.Found.Count > _tiles.Count ? $"; {s.Found.Count - _tiles.Count} other tile box(es) with a chart hidden or empty" : "")}; {_gridFills} chart fill(s) seen on the page so far)");
    }

    private static void DropTiles()
    {
        _scan = null;
        _poolBuild = null;
        _tiles = null;
        _tileAll = null;
        _tileInfo.Clear();
        _chartPtrs = new HashSet<IntPtr>();
        _chartEls = new List<VisualElement>();
        StaleCharts.Clear();
        Refilled.Clear();
        GaveUp.Clear();
        _gridFills = 0;
        _tilesGrid = _watchGrid = IntPtr.Zero;
        _tilesHeld = -1;
        _pool = null;
        _poolGrid = IntPtr.Zero;
        _poolBuilds = 0;
    }

    // Every tile with a chart Outlier draws, in the order they sit: the list found ahead when it still holds, else the grid
    // walked now.
    private static List<VisualElement> Tiles(VisualElement grid)
    {
        if (TilesHold(grid)) return _tiles;
        // 0.7.83 (second review): a walk under way for this grid is finished rather than started again, when no numbers
        // changed on the grid since it began and its boxes are the same
        var s = _scan != null && _scan.Grid.Pointer == grid.Pointer && _scan.Gen == _dataGen && Boxes(grid) == _scan.Boxes ? _scan : NewScan(grid);
        ScanStep(s, 0);
        FinishScan(s, s == _scan ? "at once (walk under way finished)" : "at once");
        _scan = null;
        return _tiles;
    }

    private static bool TilesHold(VisualElement grid)
    {
        if (_tiles == null || _tileAll == null || _tilesGrid != grid.Pointer || StaleCharts.Count > 0) return false;
        if (_tilesHeld == Beat.Count && _tilesGen == _dataGen) return true;
        try
        {
            if (Boxes(grid) != _tilesBoxes) return false;
            bool data = _tilesGen != _dataGen;   // FM set a chart's numbers on this grid since: every tile's points looked at
            foreach (var ti in _tileAll)
            {
                if (ti.Tile.panel == null || ti.Chart.panel == null) return false;
                if (ti.Tile.areAncestorsAndSelfDisplayed != ti.Shown) return false;
                if (ti.Kind == 0)
                {
                    // a box with no readable chart: any of its charts readable now (exact; such boxes are few)
                    foreach (var (sc, sp) in ti.All) if (sc != null ? ScatterHasData(sc) : SpiderValid(sp)) return false;
                }
                else if (data && (ti.Sp != null && Refilled.ContainsKey(ti.Sp.Pointer) ? !SpiderValid(ti.Sp) : !HasPoints(ti))) return false;
            }
            Refilled.Clear();   // every refilled pizza a tile draws from was read exactly above
            _tiles = Order(_tileAll.Where(t => t.Kind != 0 && t.Shown)).Select(t => t.Tile).ToList();
            _tilesGen = _dataGen;
            _tilesHeld = Beat.Count;
            return true;
        }
        catch { return false; }
    }

    private static VisualElement _prepGrid;
    private static IntPtr _gridSeen;
    private static float _prepAt, _gridSeenAt, _prepLookAt;
    private static uint _prepVer, _noGridVer;

    // No tile open: the shown grid's tiles are found ahead, then (Team Analytics) their measures, a little a frame. Once
    // ready, looked at again only when something on the page changed (at most every 2 s) or FM set a chart's numbers.
    private static void Prepare(float now)
    {
        if (_elsewhere && _man == null) return;
        try
        {
            // 0.7.83 (second review): work for a page no longer shown (Data Hub pages are hidden, not taken away) stops
            if (_scan != null)
            {
                if (_scan.Grid.panel == null || !OnShow(_scan.Grid)) { _scan = null; return; }
                if (ScanStep(_scan, 1.0)) { FinishScan(_scan, "ahead"); _scan = null; }
                return;
            }
            if (_poolBuild != null)
            {
                if (_poolBuild.Grid.panel == null || !OnShow(_poolBuild.Grid) || _poolBuild.Ver != _tilesVer)
                {
                    // stopped for a page put out of sight: not one of the page's five reads ahead
                    if (_poolBuild.Grid.panel != null && _poolBuild.Ver == _tilesVer && _poolBuilds > 0) _poolBuilds--;
                    _poolBuild = null;
                    return;
                }
                if (PoolStep(_poolBuild, 1.0)) { FinishPool(_poolBuild, "ahead"); _poolBuild = null; }
                return;
            }
            if (now < _prepAt) return;
            _prepAt = now + 0.5f;
            var g = _prepGrid;
            if (g == null || g.panel == null || !OnShow(g))
            {
                // a page with no analytics grid (Key Findings and the rest): looked at again only once something changed
                uint sv = Ui.Ver(_switch);
                if (_prepGrid == null && sv != 0 && sv == _noGridVer) return;
                g = ShownGrid();
                if (g != null && !OnShow(g)) g = null;   // the Data Hub itself hidden (another screen up)
                _prepGrid = g;
                _noGridVer = g == null ? sv : 0u;
            }
            if (g == null) return;
            if (g.Pointer != _gridSeen)
            {
                // a new page: a second to settle first (a list already made for it, by a tile opened at once, is kept)
                if (_tilesGrid != g.Pointer) DropTiles();
                _gridSeen = g.Pointer; _gridSeenAt = now; _prepVer = 0;
                return;
            }
            if (now - _gridSeenAt < 1f) return;
            uint v = Ui.Ver(g);
            if (_tiles == null || _tilesGrid != g.Pointer || _dataGen != _tilesGen || (v != _prepVer && now >= _prepLookAt))
            {
                _prepVer = v;
                _prepLookAt = now + 2f;
                if (!TilesHold(g)) { _scan = NewScan(g); return; }
            }
            bool team = Projection.TeamPage(g.name);   // the Data Hub's own page here
            if (!PoolHolds(g, team) && now - _dirtyAt >= 1f && !OfPlayers(g) && PoolMayBuild())
            {
                _poolBuild = NewPool(g, team);
                _poolBuilds++;
            }
        }
        catch (Exception e)
        {
            _scan = null;
            _poolBuild = null;
            if (_prepFails++ < 3) Note("expand: finding the tiles ahead: " + e.Message);
        }
    }

    // ---- open / close / pin ---------------------------------------------------------------

    private static VisualElement _card;
    private static int _closing;
    private static float _closingAt;

    private static void Open(VisualElement grid, VisualElement tile, VisualElement card)
    {
        if (_card != null && card != null && _card.Pointer != card.Pointer) Close("another card");
        // Previous / Next: the view is already up; only its contents change (owner 22:36: "Navigating
        // between tiles should be smooth"), so no fade of the whole view and no new card set-up.
        bool switching = _tile != null && _root != null && _root.style.display.value == DisplayStyle.Flex
            && (card == null || (_card != null && _card.Pointer == card.Pointer));
        _grid = grid;
        _tile = tile;
        _sig = null;
        _readAt = 0;
        _openedNow = true;
        _openedAt = Time.realtimeSinceStartup;
        _buildNext = null;
        _frames = _stillFrames = 0;
        _countFrom = Time.realtimeSinceStartup;
        DropLinks();
        DropRows();
        DropAsks();
        AnsweredBy.Clear();   // 0.7.83 (review): the log's count of answers is this tile's
        long o0 = System.Diagnostics.Stopwatch.GetTimestamp();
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
        if (!switching) { Fade.Reveal(_root, 0.16f); _fadedTile = tile.Pointer; }
        if (_openNotes++ < 6) Note($"expand: opened a tile from #{grid.name}{(card != null ? $" in place of FM's card (our view in #{parent.name} {parent.GetType().Name})" : "")} in {Ms(o0):0.0} ms");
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

    // ---- 0.9.9: a name clicked in an opened tile (run 0.9.8: FM's back arrow then showed the Portal with FM's own pop-up on it) ----
    //
    // Our view stands in for FM's card, which stays open unseen under it. FM keeps an open card in its page history, so a page
    // opened from the view was entered after the card, and Back put the card up again over the wrong page. The click now
    // waits a frame or two: FM's card is closed first, as "All tiles" does, then the same click goes on from the Data Hub's
    // own page, and Back returns there.
    private sealed class Link { public EmbeddedDataHandler.DataReferenceHandlerBase Handler; public Record Data; public Bindings.Key View; }
    private static readonly List<Link> Links = new();
    private static float _linkAt;
    private static int _linkFree, _linkHeld;
    private static bool _linkPass;

    private static bool LinkPrefix(EmbeddedDataHandler.DataReferenceHandlerBase __instance, EmbeddedDataClickedEvent evt)
    {
        if (_linkPass || _tile == null || _card == null || MatchMode.Live) return true;
        try
        {
            var rec = evt?.Record;
            if (rec == null || __instance == null || _card.panel == null || !ViewUp) return true;
            foreach (var l in Links) if (l.Handler.Pointer == __instance.Pointer) return false;   // the base method of the same click
            // the event is FM's pooled one, emptied after the click: its record is kept as a copy
            var copy = new Record();
            foreach (var kv in rec) copy.Add(kv.Key, kv.Value);
            var view = evt.ViewKey;
            // the card's own view goes with the card: the page under it answers for the click
            foreach (var e in new[] { _switch, _host })
                try { var v = BindingUtils.GetViewKey(e); if (v.IsValid()) { view = v; break; } } catch { }
            if (Links.Count == 0) { _linkAt = Time.realtimeSinceStartup; _linkFree = 0; }
            Links.Add(new Link { Handler = __instance, Data = copy, View = view });
            _closeAsked = true;
            return false;
        }
        catch (Exception e) { Note("expand: click on a name left to FM: " + Settings.FirstLine(e.Message)); return true; }
    }

    // Sends the kept click on once FM's card has gone (or after 1.5 s, whatever became of it).
    private static void SendLinks(float now)
    {
        bool open = _closeAsked || _closing > 0 || _tile != null && _card != null;
        if (open && now - _linkAt < 1.5f) { _linkFree = 0; return; }
        if (_linkFree++ < 1) return;   // the frame after: FM has noted the card's closing
        var send = Links.ToArray();
        Links.Clear();
        _linkPass = true;
        try
        {
            foreach (var l in send)
            {
                EmbeddedDataClickedEvent evt = null;
                try { evt = SI.Core.EventBase<EmbeddedDataClickedEvent>.GetPooled(); } catch { }
                evt ??= new EmbeddedDataClickedEvent();
                evt.Record = l.Data;
                evt.ViewKey = l.View;
                l.Handler.HandleClicked(evt);
            }
            if (_linkHeld++ < 6) Out.Line($"expand: click on a name sent on {(now - _linkAt) * 1000f:0} ms later, {(open ? "FM's card still open" : "FM's card closed first")} ({string.Join(", ", send.Select(l => l.Handler.GetType().Name))})");
        }
        catch (Exception e) { Note("expand: click on a name could not be sent on: " + Settings.FirstLine(e.Message)); }
        finally { _linkPass = false; }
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
        DropRows();
        DropAsks();
        _buildNext = null;
        DotNames.Clear(); DotIcons.Clear();
        _namesDue = false;
        Note("expand: closed (" + why + ")");
    }

    // ---- the Data Hub tabs stay usable while a tile is open (owner 22:13) ---------------------------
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

    // The owner 22:36: "Page switches need the hover cursor". FM's Data Hub tab names get FM's hand cursor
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
        if (_elsewhere) return -1;
        var sb = _switch.worldBound;
        if (pos.y >= sb.yMin) return -1;
        if (HubHeader.Slim) return HubHeader.TabAt(pos);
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
            if (idx == CompStats.HubTab) CompStats.HubShow();
            else if (SetTab(idx)) { _tabWant = idx; _tabCheckAt = now + 0.5f; }
        }
        if (_tabWant >= 0 && now >= _tabCheckAt)
        {
            int shown = ShownIndex();
            Note(shown == _tabWant ? $"expand: Data Hub page {_tabWant} selected" : $"expand: asked for page {_tabWant}, FM shows {shown}");
            _tabWant = -1;
        }
    }

    // For BackTo: the tab showing while the Data Hub is on screen (-1: it is not), and whether one of its tiles is open.
    internal static int TabOnScreen() { try { return _switch != null && _switch.panel != null && !_elsewhere ? ShownIndex() : -1; } catch { return -1; } }
    internal static bool TileOpen => _tile != null && !_elsewhere;

    // 0.17: a press on the Data Hub's tabs in the top bar (BarTabs): as on FM's own, an open tile closes first
    internal static void Press(int idx)
    {
        if (_switch == null || _elsewhere) return;
        if (_tile != null || _card != null) { _pendingTab = idx; _closeAsked = true; return; }
        if (idx == CompStats.HubTab) { CompStats.HubShow(); return; }      // 0.18: Outlier's own part, over the one FM has open
        CompStats.HubLeave(idx != ShownIndex());
        if (idx == ShownIndex()) return;
        if (SetTab(idx)) { _tabWant = idx; _tabCheckAt = Time.realtimeSinceStartup + 0.5f; }
    }

    private static int ShownIndex()
    {
        if (_switch == null) return -1;
        for (int i = 0; i < _switch.hierarchy.childCount; i++)
        {
            var c = _switch.hierarchy[i];
            if (c != null && c.resolvedStyle.display != DisplayStyle.None && !HubKeep.Away(c)) return HubRule.Tab(c.name, i);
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
        s.backgroundColor = KeyFindings.Ground;
        s.overflow = Overflow.Hidden;
        s.paddingLeft = 10; s.paddingRight = 10; s.paddingTop = 8; s.paddingBottom = 12;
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
    // 16:9: FM draws this layer over its bar, so over the list that opens there (RailFold) too: the view leaves the list its place while it is
    // open. What is in the view keeps its size and its place, and only its left edge is hidden.
    private static bool _aside;
    private static void Enforce(float now)
    {
        var parent = _root.hierarchy.parent;
        if (parent == null) { (_card != null ? Layer(_card) ?? _host : _host).hierarchy.Add(_root); return; }
        if (parent.hierarchy.IndexOf(_root) != parent.hierarchy.childCount - 1) _root.BringToFront();
        var wb = _switch.worldBound;
        if (float.IsNaN(wb.width) || wb.width < 10 || float.IsNaN(wb.height) || wb.height < 10) return;
        var a = parent.WorldToLocal(wb.min);
        var b = parent.WorldToLocal(wb.max);
        if (_aside != RailFold.Open)
        {
            _aside = RailFold.Open;
            var gone = _aside ? new StyleLength(-RailFoldRule.Aside) : new StyleLength(StyleKeyword.Null);
            _bar.style.marginLeft = gone; _body.style.marginLeft = gone;
        }
        float off = _aside ? RailFoldRule.Aside : 0f;
        var r = new Rect(a.x + off, a.y, b.x - a.x - off, b.y - a.y);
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
    // team: the tile is on Team Analytics (null: the open view's grid says; the pool read ahead passes its own grid's)
    private static Model Read(VisualElement tile, bool names = true, bool? team = null)
    {
        var m = new Model();
        FMScatterChart scatter = null;
        FMSpiderChart spider = null;
        string xAxis = "", yAxis = "";
        var axes = new List<string>();
        // 0.7.83 (review): one pass in screen order, each element's display looked at once (a hidden element's branch is
        // left whole); every element used to look at all its ancestors' display up to the tile, many times over in a deep
        // tile, on every read
        var stack = new Stack<VisualElement>(64);
        stack.Push(tile);
        int looked = 0;
        while (stack.Count > 0 && looked++ < 20000)
        {
            var t = stack.Pop();
            if (t.Pointer != tile.Pointer && t.resolvedStyle.display == DisplayStyle.None)
            {
                // 0.7.78 (code sweep 18 Dec): Captions hides FM's competition line (#Title, olr-scatter-caption) when every
                // tile shows the same one; the opened tile still names its competition in the bar (its parent is shown:
                // hidden branches are never entered)
                if (m.Comp == "" && t.name == "Title" && t.ClassListContains("olr-scatter-caption")) { string ct = TextOf(t); if (!string.IsNullOrWhiteSpace(ct)) m.Comp = Clean(ct); }
                // 0.9.0: the axis names step aside while Insight's graph is on the tile (InsightPlot.Chrome)
                else if (t.name == "CtrlAxis" && t.ClassListContains("olr-scatter-axis--x")) xAxis = Clean(TextOf(t) ?? "");
                else if (t.name == "CtrlAxis" && t.ClassListContains("olr-scatter-axis--y")) yAxis = Clean(TextOf(t) ?? "");
                continue;
            }
            var th = t.hierarchy;
            for (int i = th.childCount - 1; i >= 0; i--) { var c = th[i]; if (c != null) stack.Push(c); }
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

        // 0.9.0: a tile with Insight's graph: its verdict and sentence, whatever FM's texts hold at this moment
        if (InsightPlot.PlanOf(scatter) is { } plan) { m.Chip = plan.Chip; m.Summary = plan.Take; m.ChipCol = InsightPlot.ChipColour(plan); }
        var sig = new StringBuilder().Append(tile.Pointer.ToString()).Append('|').Append(m.Caption).Append('|').Append(m.Summary.Length).Append('|').Append(m.Chip);
        if (scatter != null)
        {
            var sc = ReadScatter(scatter, names);
            if (sc == null) return null;
            sc.XLabel = xAxis; sc.YLabel = yAxis;
            // 0.9.2: first is best where less is better too (the league's lowest expected goals against said 18th of 18)
            sc.LowX = LowerBetter.IsMatch(xAxis); sc.LowY = LowerBetter.IsMatch(yAxis);
            if (sc.LowX || sc.LowY) Places(sc);
            m.Scatter = sc;
            if (sc.All != "") m.Comp = sc.All;
            // 0.7.83: the names themselves count (the number named didn't change when one name replaced another)
            int nh = 17;
            foreach (var p in sc.Pts) nh = unchecked(nh * 31 + (p.Name ?? "").GetHashCode()) ^ (p.Raw ?? "").Length;
            sig.Append("|sc").Append(sc.Pts.Count).Append('|').Append(sc.Pts.Count(p => p.Name != "")).Append('|').Append(nh);
        }
        else if (spider != null)
        {
            m.Stats = KeyFindings.Stats(spider);
            if (m.Stats == null || m.Stats.Count < 3) return null;
            if (_man != null && ManPage.Rank(m.Stats) is { } on) (m.Stats, m.Chip, m.Summary) = on;     // the scale and the words the tile has
            if (team ?? TeamGrid)
            {
                KeyFindings.ForClubs(m.Stats, Captions.LineOf(spider));
                if (ClubScale.Put(m.Stats)) (m.Chip, m.Summary) = InWords(m.Stats);      // the scale and the words the tile has
            }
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
        DropAsks();
    }

    // The least and most of the finite values (NaN, NaN when there are none).
    private static (float Lo, float Hi) Span(IEnumerable<float> vs)
    {
        float lo = float.PositiveInfinity, hi = float.NegativeInfinity;
        foreach (var v in vs) { if (float.IsNaN(v) || float.IsInfinity(v)) continue; if (v < lo) lo = v; if (v > hi) hi = v; }
        return lo > hi ? (float.NaN, float.NaN) : (lo, hi);
    }

    // Every point's place on each axis, the best first; one without a number last.
    private static void Places(Sc sc)
    {
        static float At(float v, bool low) => float.IsNaN(v) ? float.PositiveInfinity : low ? v : -v;
        int i = 0;
        foreach (var p in sc.Pts.OrderBy(p => At(p.V.x, sc.LowX)).ToList()) p.RankX = ++i;
        i = 0;
        foreach (var p in sc.Pts.OrderBy(p => At(p.V.y, sc.LowY)).ToList()) p.RankY = ++i;
    }

    private static string ShortX(Sc sc) => Short(sc.XLabel) + (sc.LowX ? " \u2193" : "");
    private static string ShortY(Sc sc) => Short(sc.YLabel) + (sc.LowY ? " \u2193" : "");

    private static Sc ReadScatter(FMScatterChart ch, bool names)
    {
        var data = ch.ChartData;
        var pts = data?.DataPoints;
        if (pts == null || pts.Count == 0) return null;
        var sc = new Sc { XM = data.XAxisMeanValue, YM = data.YAxisMeanValue };
        int me = _man == null ? -1 : Projection.MeOf(ch);      // a player's own page: they are marked, nobody else
        sc.One = me >= 0;
        // the Data Hub's player graphs: the dots the tile has, every player's of the league
        var every = _man == null ? Projection.EveryoneIn(ch) : null;
        if (every != null)
        {
            sc.All = every.All; sc.XM = every.XM; sc.YM = every.YM;
            foreach (var q in every.Points)
            {
                sc.Pts.Add(new Pt { V = q.V, Own = q.Own, Name = q.Name ?? "", Raw = q.Man?.Raw });
                if (names && q.Man is { Raw: null, Src: not null } man && (man.AskedAt < 0f || Time.realtimeSinceStartup - man.AskedAt > 8f)) { man.AskedAt = Time.realtimeSinceStartup; ManQ.Enqueue(man); }
            }
        }
        else for (int i = 0; i < pts.Count; i++)
        {
            var p = pts[i];
            if (p == null) continue;
            var pt = new Pt { V = p.Value };
            if (sc.One || me == Projection.Nobody) pt.Own = i == me;
            else try { pt.Own = HasClass(p.ChartPoint?.m_element, "scattergraph_simple_geometry_highlighted", 0); } catch { }
            var r = names ? p.DataRef : null;
            if (r != null)
            {
                if (!_refsDumped) { _refsDumped = true; DumpRef(r); }
                var (raw, name, due) = NameCached(r);
                pt.Raw = raw; pt.Name = name ?? "";
                if (due) pt.Ref = r;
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

        // 0.7.84 (second review): from the dots with numbers (Min gives NaN when any is NaN: a score of 50, a range of
        // nothing under "League" labels)
        (sc.XLo, sc.XHi) = Span(sc.Pts.Select(p => p.V.x));
        (sc.YLo, sc.YHi) = Span(sc.Pts.Select(p => p.V.y));
        Places(sc);
        // 0.7.83 (review): names not known yet are asked for in later frames, a few a frame (AskStep): ours first, then the
        // league table from its top. The model keeps no references.
        if (names)
        {
            foreach (var p in sc.Pts.Where(q => q.Ref != null).OrderByDescending(q => q.Own).ThenBy(q => _sortByX ? q.RankX : q.RankY))
                if (AskQd.Add(p.Ref.Pointer)) AskQ.Enqueue(p.Ref);
            foreach (var p in sc.Pts) p.Ref = null;
        }
        return sc;
    }

    // 0.7.83 (review): a point's name from the cache only (null until known), and whether it is to be asked for: never
    // asked, or unanswered 4 s after the last ask (at most 3 asks). Asking (the record's fields read, then one ask of ~50 us
    // or more) was done for every point in the frame that read the tile: 80 asks on a Player Analytics tile.
    private static (string Raw, string Name, bool Due) NameCached(DynamicReference r)
    {
        if (!NameCache.TryGetValue(r.Pointer, out var hit)) return (null, null, true);
        if (hit.Name != null) return (hit.Raw, hit.Name, false);
        return (null, null, hit.Asks < 3 && Time.realtimeSinceStartup - hit.At >= 4f);
    }

    private static readonly Queue<DynamicReference> AskQ = new();
    private static readonly HashSet<IntPtr> AskQd = new();
    private static int _askFrames, _asksMade, _askNotes;
    private static double _askMs, _askMax;

    // The links of every league player's name (Everyone), as FM writes them: the name itself is known, and stands there as text until its link is in
    private static readonly Queue<Everyone.One> ManQ = new();
    private static void AskMen()
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        do
        {
            var m = ManQ.Dequeue();
            try
            {
                Handles.Add(Fm.Request(m.Src, "Name", v =>
                {
                    string s = null; try { s = v?.AsString(); } catch { }
                    if (string.IsNullOrEmpty(s) || m.Raw == s) return;
                    m.Raw = s; _nameDue = true;
                    float soon = Time.realtimeSinceStartup + 0.25f; if (_readAt > soon) _readAt = soon;
                }));
                HandleAt.Add(Time.realtimeSinceStartup);
            }
            catch { }
        } while (ManQ.Count > 0 && sw.Elapsed.TotalMilliseconds < 1.0);
    }

    // The queued names asked for until 1 ms has gone (at least one a frame).
    private static void AskStep()
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        float now = Time.realtimeSinceStartup;
        int made = 0;
        while (AskQ.Count > 0 && (made == 0 || sw.Elapsed.TotalMilliseconds < 1.0))
        {
            var r = AskQ.Dequeue();
            AskQd.Remove(r.Pointer);
            made++;
            try
            {
                var (_, name) = NameOf(r);
                // a name in the record itself: picked up by a read a quarter of a second on, as FM's answers are
                if (name != null) { _nameDue = true; if (_readAt > now + 0.25f) _readAt = now + 0.25f; }
            }
            catch { }
        }
        double ms = sw.Elapsed.TotalMilliseconds;
        _askFrames++;
        _asksMade += made;
        _askMs += ms;
        if (ms > _askMax) _askMax = ms;
        if (AskQ.Count > 0) return;
        if (_askNotes++ < 6) Out.Line($"expand: {_asksMade} name(s) on '{_m?.Caption}' asked for over {_askFrames} frame(s), {_askMs:0.0} ms in all, at most {_askMax:0.0} ms a frame");
        _askFrames = _asksMade = 0;
        _askMs = _askMax = 0;
    }

    private static void DropAsks()
    {
        foreach (var m in ManQ) m.AskedAt = -1f;
        ManQ.Clear();
        AskQ.Clear();
        AskQd.Clear();
        _askFrames = _asksMade = 0;
        _askMs = _askMax = 0;
    }

    // ---- 0.7.83 (review): work made a little a frame after the build ------------------------------------------------
    //
    // One kind a frame, until ~1 ms has gone (at least one item): the rows of the first screenful, then the name asks and
    // the other rows in turn, then the link texts. Never in a frame that read the tile, built the view or placed its
    // labels (Tick).

    private static readonly List<Action> RowQ = new();
    private static int _rowFirst, _rowFrames, _rowsMade, _rowNotes, _rowFails;
    private static double _rowMs, _rowMax;

    private static bool _rowTurn;

    private static void Work()
    {
        // 0.7.83 (second review): after the first screenful the other rows and the name asks take turns a frame each (the
        // table stopped at its first screenful until every name was asked for)
        if (RowQ.Count > 0 && AskQ.Count > 0 && _rowFirst == 0) _rowTurn = !_rowTurn;
        if (RowQ.Count > 0 && (_rowFirst > 0 || AskQ.Count == 0 || _rowTurn)) { MakeRows(); return; }
        if (AskQ.Count > 0) { AskStep(); return; }
        if (ManQ.Count > 0) { AskMen(); return; }
        MakeLinks();
    }

    private static void MakeRows()
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        int i = 0;
        while (i < RowQ.Count && (i == 0 || sw.Elapsed.TotalMilliseconds < 1.0))
        {
            var a = RowQ[i++];
            try { a(); } catch (Exception e) { if (_rowFails++ < 3) Note("expand: row: " + e.Message); }
        }
        RowQ.RemoveRange(0, Math.Min(i, RowQ.Count));
        _rowFirst = Math.Max(0, _rowFirst - i);
        double ms = sw.Elapsed.TotalMilliseconds;
        _rowFrames++;
        _rowsMade += i;
        _rowMs += ms;
        if (ms > _rowMax) _rowMax = ms;
        if (RowQ.Count > 0) return;
        if (_rowNotes++ < 6) Out.Line($"expand: {_rowsMade} row(s) on '{_m?.Caption}' made over {_rowFrames} frame(s) after the build, {_rowMs:0.0} ms in all, at most {_rowMax:0.0} ms a frame");
        DropRows();
    }

    private static void DropRows()
    {
        RowQ.Clear();
        _rowFirst = 0;
        _rowFrames = _rowsMade = 0;
        _rowMs = _rowMax = 0;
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
        if (hasPlayer && !string.IsNullOrWhiteSpace(name)) PlayerIcon.Known(name, r);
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
                    if (isPerson) PlayerIcon.Known(hit.Name, r);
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
    private static ClubTint.Tint _tint = ClubTint.Ours;   // 0.9.4: what is marked as ours in the opened tile
    private static uint _tintBuilt;                        // its colour when the view was built

    private static ClubTint.Tint TintOf(Sc sc)
    {
        var own = sc?.Pts.Find(p => p.Own);
        return own == null ? ClubTint.Ours : sc.One ? ClubTint.For(ManPage.Team) : TeamGrid ? ClubTint.For(own.Name) : ClubTint.Ours;
    }

    private static void Build(Model m)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        _m = m;
        _tint = TintOf(m.Scatter);
        _tintBuilt = _tint.InkRgb;
        _bar.Clear();
        _body.Clear();
        _canvas = null;
        Keep.Clear();
        NameCells.Clear();
        DropLinks();
        DropRows();
        _placed = default;
        _namesDue = false;
        DotNames.Clear(); DotIcons.Clear();
        _builtAt = Time.realtimeSinceStartup;
        _missingAt = _builtAt + 4f;
        _allNamedNoted = false;

        // Top bar: Back, Previous, Next (top left, the owner's green boxes), then what this is.
        var tiles = Tiles(_grid);
        int idx = tiles.FindIndex(t => t.Pointer == _tile.Pointer);
        // The owner 21:06: the competition and FM's verdict sit in the middle of the bar (over the chart), the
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
        acc.style.backgroundColor = Hex(Olr.Accent);
        lh.Add(acc);
        var cap = HeadLbl(lh, m.Caption.ToUpperInvariant(), Olr.HeadSize);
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
        }
        if (m.Chip != "") Verdict(centre, m.Chip, m.ChipCol);
        var rh = new VisualElement(); rh.style.flexGrow = 1; rh.style.flexBasis = 0; _bar.Add(rh);

        TipWho = _grid != null && (_elsewhere || PlayerGrid) ? "Value" : null;
        if (m.Scatter != null) BuildScatter(m);
        else BuildSpider(m);
        // Previous / Next: the new tile's contents ease in from a dimmed start (no blank frame); a rebuild
        // of the same tile (names arriving a moment later) changes in place without fading again.
        if (_tile != null && _fadedTile != _tile.Pointer)
        {
            _fadedTile = _tile.Pointer;
            Fade.Cancel(_body);
            _body.style.opacity = new StyleFloat(StyleKeyword.Null);
            Fade.Reveal(_body, 0.2f, 0.3f);
        }
        if (_builtNotes++ < 6) Out.Line($"expand: built '{m.Caption}' ({(m.Scatter != null ? $"scatter, {m.Scatter.Pts.Count} points, {m.Scatter.Pts.Count(p => p.Name != "")} named, {m.Scatter.Pts.Count(p => p.Own)} ours" : $"pizza, {m.Stats.Count} measures")}), tile {idx + 1} of {tiles.Count}: read {_readMs:0.0} ms, built in {sw.Elapsed.TotalMilliseconds:0.0} ms, {RowQ.Count} row(s) and {AskQ.Count} name ask(s) to follow");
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
                Fill(NameLink(slot.Cell, p.Raw, Words(p), 13, p.Own ? _tint.Ink : Text, p.Own, p.Own ? _tint.InkRgb : null));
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
        var l = Lbl(slot.Cell, Words(p), 13, p.Own ? _tint.Ink : Text, p.Own);
        l.AddToClassList("sitext");
        l.style.unityTextAlign = TextAnchor.MiddleLeft;
        Fill(l);
        slot.Plain = l;
        slot.Shown = Words(p);
        slot.Linked = null;
    }
    private static string Words(Pt p) => p.Name == "" ? "-" : p.Name;

    private static void NameSlotIn(VisualElement cell, Pt p, bool link = true, float face = FaceSize.Row)
    {
        if (Players)   // 0.9.9: another club's player's profile too (the list had no icons there)
        {
            // 21 Dec: the player's picture and the hover icon before every player's name; the name in a box of its own (MakeLink clears that box)
            PlayerIcon.ForName(cell, () => p.Name, p.Own, face: face, raw: () => p.Raw);
            var box = Row(cell);
            box.style.flexGrow = 1; box.style.flexShrink = 1; box.style.flexBasis = 0; box.style.minWidth = 0;
            box.style.alignItems = Align.Center;
            box.style.overflow = Overflow.Hidden;
            cell = box;
        }
        var l = Lbl(cell, Words(p), 13, p.Own ? _tint.Ink : Text, p.Own);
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
        _tintSeen = -1;     // 0.9.4: a name may tell which club it is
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
        b.style.color = enabled ? Text : Hex(Olr.ActionEdge);
        b.style.backgroundColor = enabled ? Hex(Olr.Bar) : Hex(Olr.Well);
        Border(b, 1, enabled ? LineStrong : Line);
        if (enabled) Tip.Hot(b, Hex(Olr.Bar), Hex(Olr.Rule), LineStrong, Hex(Olr.MainEdge));
        else Tip.NotHot(b);
        b.style.marginLeft = 0;
        return b;
    }

    private static void Verdict(VisualElement parent, string text, Color? col = null)
    {
        string t = text.ToLowerInvariant();
        Color dot = col ?? (t.Contains("much better") ? Charts.BandTop : t.Contains("better") ? Charts.BandGood : t.Contains("worse") ? Charts.BandLow : Charts.BandMid);
        var chip = Row(parent);
        chip.style.alignItems = Align.Center;
        chip.style.flexShrink = 0;
        chip.style.height = 30;   // 21 Dec: a dot and its words, no box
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
        Section(p);   // 21 Dec: part of one sheet, under a thin line (KeyFindings.Section)
        p.style.paddingBottom = 8;
        p.style.overflow = Overflow.Hidden;
        parent.Add(p);
        var top = Row(p);
        top.style.alignItems = Align.Center;
        top.style.minHeight = 20;
        top.style.flexShrink = 0;
        var a = new VisualElement();
        a.style.width = 3; a.style.height = 12; a.style.marginRight = 8;
        a.style.backgroundColor = Hex(Olr.Accent);
        top.Add(a);
        var c = HeadLbl(top, caption);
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
    private static bool Players => PlayerGrid || _elsewhere && _grid != null && !Projection.TeamPage(_grid.name);
    private static bool PlayerGrid => _grid != null && OfPlayers(_grid);
    private static bool OfPlayers(VisualElement g) => g.name.EndsWith("PlayerAnalytics") || ManPage.Grid(g);
    // 0.7.84: Team Analytics in the Data Hub (#ScalableBindableGridLayoutElement_TeamAnalysis): each dot a club, its
    // pizzas our team's
    private static bool TeamGrid => _grid != null && !_elsewhere && Projection.TeamPage(_grid.name);

    private static void BuildScatter(Model m)
    {
        var sc = m.Scatter;
        var owns = sc.Pts.Where(p => p.Own).ToList();
        // our team (Team Analytics): one point. 0.7.83: Player Analytics marks several of our players, and the box showed
        // the first one's numbers as "OURS" (19 Dec, 3 to 5 ours on each tile): they get a table of their own
        var own = owns.Count == 1 ? owns[0] : null;
        bool players = owns.Count > 1 || PlayerGrid;

        // Left: what FM's analyst says, and our numbers with ranks.
        var left = Box(_body, "SUMMARY", players ? 560 : 540);   // 0.7.30 (A1214-D05): 420 cut measure names; 0.10.8: the players' pictures
        if (m.Summary != "") Para(left, m.Summary, 14, Text).style.marginTop = 12;
        if (players)
        {
            if (owns.Count > 0) OurPlayers(left, sc, owns);
            Quadrants(left, sc, owns.Count > 0 && !sc.One);
            Spacer(left);
        }
        else if (own == null) { Quadrants(left, sc, false); Spacer(left); }
        else
        {
            var t = Table(left, 14);
            THead(t, (Marked(1), 0, false), ("VALUE", 70, true), ("MEDIAN", 64, true), ("RANK", 64, true));
            TRow(t, false, (ShortY(sc), 0, false, Soft), (Num(own.V.y), 70, true, RankColour(own.RankY, sc.Pts.Count)), (Num((float)sc.AllY.Mid), 64, true, Muted), ($"{Tip.Ord(own.RankY)}/{sc.Pts.Count}", 64, true, RankColour(own.RankY, sc.Pts.Count)));
            TRow(t, false, (ShortX(sc), 0, false, Soft), (Num(own.V.x), 70, true, RankColour(own.RankX, sc.Pts.Count)), (Num((float)sc.AllX.Mid), 64, true, Muted), ($"{Tip.Ord(own.RankX)}/{sc.Pts.Count}", 64, true, RankColour(own.RankX, sc.Pts.Count)));
        }
        // Related measures from the other tiles (same Choose Visuals category first), as score bars.
        if (!players && own != null)
        {
            var rel = Related(m, 14).Where(i => !i.Here && Key(i.S.Name) != Key(sc.XLabel) && Key(i.S.Name) != Key(sc.YLabel)).Take(12).ToList();
            if (rel.Count > 0)
            {
                string cat = Picker.GroupOf(_grid, m.Caption);
                var rh = HeadLbl(left, cat != null ? "MORE " + cat.ToUpperInvariant() : "RELATED MEASURES");
                rh.style.marginTop = 14; rh.style.marginBottom = 4; Clip(rh);
                var rsv = new ScrollView(ScrollViewMode.Vertical);
                rsv.style.flexGrow = 1;
                SlimScroll(rsv);
                left.Add(rsv);
                // 0.7.83 (review): made in the frames after the build (Work), with the league table's first screenful
                var box = rsv.contentContainer;
                foreach (var it0 in rel)
                {
                    var it = it0;
                    RowQ.Add(() =>
                    {
                        var st = it.S;
                        int scv = Score(st);
                        var r = Row(box);
                        r.style.minHeight = 24; r.style.alignItems = Align.Center; r.style.flexShrink = 0;
                        var nl = Lbl(r, Nice(st), 12, Soft);
                        nl.style.width = 250; nl.style.flexShrink = 0; nl.style.whiteSpace = WhiteSpace.Normal;   // whole names (A1214-D05)
                        var vl = Lbl(r, Num(st.Subj), 12, Charts.Band(st.T), true);
                        vl.style.width = 52; vl.style.unityTextAlign = TextAnchor.MiddleRight; vl.style.flexShrink = 0;
                        var bar = Slots.Bar(r, scv / 100f, Charts.Band(st.T), 7, Track);
                        bar.style.flexGrow = 1; bar.style.marginLeft = 10; bar.style.marginRight = 8;
                        // 0.7.31 (A1214-D06): one kind of figure in the column: league rank, or a dash where FM gives
                        // no rank (the bar and the hover tip still give its score).
                        var rk = Lbl(r, it.Rank > 0 ? $"{Tip.Ord(it.Rank)}" : "-", 12, it.Rank > 0 ? Charts.Band(st.T) : Muted, true);
                        rk.style.width = 40; rk.style.unityTextAlign = TextAnchor.MiddleRight; rk.style.flexShrink = 0;
                        Tip.Add(r, (_, __) => MeasureTip(it));
                    });
                }
                _rowFirst += rel.Count;
            }
            else Spacer(left);
        }
        var how = Para(left, "Each dot is a " + (Players ? "player" : "team") + ". Dotted lines: median, with 25% and 75% fainter.", 12, Muted);
        how.style.marginTop = 12;

        // 0.9.0: the tile's graph (Insight) first, FM's two measures beside it with every name; one above the other where the
        // middle is too narrow for both. A map is those two measures already: the plain graph alone, as before.
        var src = _elsewhere && _man == null ? null : new InsightPlot.Source
        {
            Title = m.Caption, XLabel = sc.XLabel, YLabel = sc.YLabel, Scope = m.Comp, Team = TeamGrid, Named = true, Opened = true, One = sc.One, Tint = () => TintOf(sc),
            // the model in place when asked: names arrive in it after the build
            Read = () => (_m?.Scatter ?? sc).Pts.Select(p => InsightPlot.Named(new Insight.Pt { X = p.V.x, Y = p.V.y, Own = p.Own, Name = p.Name == "" ? null : p.Name }, null, TeamGrid)).ToList(),
        };
        var plan = src == null ? null : InsightPlot.PlanNow(src);
        VisualElement centre = _body;
        if (plan != null && plan.Kind != Insight.Kind.Map)
        {
            // the panel's width, not the tab's: the tab has no size yet on the first tile opened (the side boxes take 1000)
            float wide = _grid?.panel?.visualTree.layout.width ?? 0f;
            centre = new VisualElement();
            centre.style.flexGrow = 1; centre.style.flexBasis = 0; centre.style.minWidth = 0;
            centre.style.flexDirection = wide > 1950f ? FlexDirection.Row : FlexDirection.Column;
            Divider(_body, 14);   // 0.10.8: the view's parts side by side have a thin line between them
            _body.Add(centre);
            var gb = Box(centre, plan.Heading.ToUpperInvariant(), 0);
            if (centre.style.flexDirection.value == FlexDirection.Column) gb.style.marginBottom = 14;
            else Divider(centre, 14);
            var graph = new VisualElement { name = "olr-expand-insight" };
            graph.style.flexGrow = 1;
            graph.style.marginTop = 10;
            gb.Add(graph);
            InsightPlot.Mount(graph, src, null);
        }

        // Centre: the graph, as big as the tab allows.
        if (centre == _body) Divider(_body, 14);
        var mid = Box(centre, (sc.YLabel + "  vs  " + sc.XLabel).ToUpperInvariant(), 0);
        var legend = Row(mid);
        legend.style.alignItems = Align.Center;
        legend.style.marginTop = 8;
        legend.style.flexShrink = 0;
        // 0.7.83 (review): named for what they are (it said "Selected" for Player Analytics' several players of ours)
        if (owns.Count > 0) Swatch(legend, _tint.Mark, Marked(owns.Count), true);
        Swatch(legend, Hex(Olr.Mute), "Others", false);
        MedianKeys(legend);
        _canvas = new VisualElement { name = "olr-expand-plot" };
        _canvas.style.flexGrow = 1;
        _canvas.style.marginTop = 10;
        mid.Add(_canvas);
        DrawScatter(_canvas, sc);
        Tip.Add(_canvas, (lp, r) => ScatterTip(sc, lp, r));

        // Right: every team (or player) in order, ours highlighted, names as FM links.
        Divider(_body, 14);
        var right = Box(_body, "THE LEAGUE", TeamGrid ? 460 : 500)   /* players' names are longer */;
        var sortRow = Row(right);
        sortRow.style.alignItems = Align.Center;
        sortRow.style.marginTop = 10;
        sortRow.style.flexShrink = 0;
        var sl = Lbl(sortRow, "Sort by", 12, Muted);
        sl.style.marginRight = 2;
        sortRow.style.flexWrap = Wrap.Wrap;
        foreach (var sb2 in new[]
        {
            ChipButton(sortRow, "Y  " + ShortY(sc), !_sortByX, () => Sort(false), Keep),
            ChipButton(sortRow, "X  " + ShortX(sc), _sortByX, () => Sort(true), Keep),
        })
        {
            sb2.style.flexShrink = 0;   // long measure names stay inside their chip (they wrap to a second line instead)
            sb2.style.marginTop = 3; sb2.style.marginBottom = 3;
        }
        // 0.9.4 (owner 21:09): the headers stay put above the list; a league's clubs all fit at 21:9 without scrolling
        var heads = Table(right, 10);
        heads.style.marginRight = Gutter;
        heads.style.borderBottomLeftRadius = 0; heads.style.borderBottomRightRadius = 0;
        THead(heads, ("#", 34, true), ("NAME", 0, false), ("Y", 74, true), ("X", 74, true));
        var sv = new ScrollView(ScrollViewMode.Vertical);
        sv.style.flexGrow = 1; sv.style.flexShrink = 1; sv.style.flexBasis = 0;
        SlimScroll(sv);
        right.Add(sv);
        var t2 = Table(sv.contentContainer, 0);
        t2.style.borderTopWidth = 0;
        t2.style.borderTopLeftRadius = 0; t2.style.borderTopRightRadius = 0;
        float rowH = sc.Pts.Count <= 20 ? 26 : 30;
        int n = sc.Pts.Count;
        bool byX = _sortByX;
        var order = (byX ? sc.Pts.OrderBy(p => p.RankX) : sc.Pts.OrderBy(p => p.RankY)).ToList();
        // 0.7.83 (review): the rows are made in the frames after the build, a little a frame, the first screenful first
        // (made in the build's frame, 80 of them on a Player Analytics tile)
        foreach (var p0 in order)
        {
            var p = p0;
            RowQ.Add(() =>
            {
                var r = TRowEl(t2, p.Own);
                r.style.height = rowH; r.style.flexShrink = 0;
                Cell(r, (byX ? p.RankX : p.RankY).ToString(), 34, true, Muted);
                NameSlotIn(CellBox(r, 0, false), p, face: rowH < 30 ? FaceSize.Small : FaceSize.Row);
                // Values in their band colour (by place in the league on that axis); the sorted column bold.
                Cell(r, Num(p.V.y), 74, true, Dim(RankColour(p.RankY, n), !byX), !byX);
                Cell(r, Num(p.V.x), 74, true, Dim(RankColour(p.RankX, n), byX), byX);
            });
        }
        _rowFirst += Math.Min(order.Count, 24);
    }

    // 0.9.4: the figures on show, in the other order, built in the next frame. (The tile used to be marked unread to be read
    // again, and Tick gives a tile unread 1.5 s after opening back to FM: any later click ended in FM's own pop-up.)
    private static void Sort(bool byX)
    {
        if (_m == null || _sortByX == byX) return;
        _sortByX = byX;
        _buildNext = _m;
    }

    // 0.7.83 (review): what the highlighted dots are. They are ours: our team on Team Analytics, our
    // players on Player Analytics, and (0.9.6, seen in game) our players on another club's player's profile too.
    private static string Marked(int count) => _m?.Scatter?.One == true ? "This player" : Players ? (count == 1 ? "Our player" : "Our players")
        : count == 1 ? "Us" : "Ours";

    private static void Spacer(VisualElement parent) { var sp = new VisualElement(); sp.style.flexGrow = 1; parent.Add(sp); }

    // 0.7.83: our players on the graph (Player Analytics), each with both numbers and their league ranks, in the order
    // the league table is sorted. Names as plain text (they come in as FM answers; the league table has the links).
    private static void OurPlayers(VisualElement left, Sc sc, List<Pt> owns)
    {
        int n = sc.Pts.Count;
        var h = HeadLbl(left, owns.Count == 1 ? Marked(1).ToUpperInvariant() : $"{Marked(owns.Count).ToUpperInvariant()}  ·  {owns.Count}");
        h.style.marginTop = 14; h.style.marginBottom = 4; Clip(h); h.style.flexShrink = 0;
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
    // medians.
    private static int Zone(Pt p, Sc sc) => p.V.y >= sc.AllY.Mid ? (p.V.x >= sc.AllX.Mid ? 3 : 1) : (p.V.x >= sc.AllX.Mid ? 2 : 0);

    // An opened graph's key for its lines
    private static void MedianKeys(VisualElement legend)
    {
        DotKey(legend, 18f); Lbl(legend, "Median", 12, Soft);
        DotKey(legend, 14f, true); Lbl(legend, "25% and 75%", 12, Soft);
    }

    // 0.7.83: how the dots spread over FM's four quadrants (FM's notes in the graph's corners), FM's best first, with how
    // many of them are ours.
    private static void Quadrants(VisualElement left, Sc sc, bool ours)
    {
        if (sc.Quads.Count != 4 || sc.Quads.All(q => string.IsNullOrWhiteSpace(q.X) && string.IsNullOrWhiteSpace(q.Y))) return;
        int hi = sc.Quads.Max(q => q.Score), lo = sc.Quads.Min(q => q.Score);
        var h = HeadLbl(left, "BY QUADRANT");
        h.style.marginTop = 14; h.style.marginBottom = 4; Clip(h); h.style.flexShrink = 0;
        var t = Table(left, 0);
        string who = Players ? "PLAYERS" : "TEAMS";
        string mine = "OURS";
        float mw = 60;
        if (ours) THead(t, ("QUADRANT", 0, false), (who, 76, true), (mine, mw, true));
        else THead(t, ("QUADRANT", 0, false), (who, 76, true));
        foreach (var q in sc.Quads.OrderByDescending(q => q.Score))
        {
            int all = 0, mineN = 0;
            foreach (var p in sc.Pts) if (Zone(p, sc) == q.Zone) { all++; if (p.Own) mineN++; }
            Color col = q.Score == hi && hi != lo ? Charts.BandGood : q.Score == lo && hi != lo ? Charts.BandLow : Soft;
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
            if (ours) Cell(r, mineN.ToString(CultureInfo.InvariantCulture), mw, true, mineN > 0 ? Text : Muted, mineN > 0);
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
        return label.Replace("/90 Minutes", " / 90").Replace(" / 90 Minutes", " / 90").Replace(" per Game", " / game").Replace(" Per Game", " / game").Replace(" per 90", " / 90").Replace("Ratio (%)", "%").Replace("(%)", "%");
    }

    // Plot geometry inside the canvas: room for the axis numbers left and below.
    private const float PL = 70, PR = 28, PT = 30, PB = 48;

    // 0.9.6: room above and below the dots for FM's quadrant notes, which stand in the corners (they lay over dots there)
    private static (float lo, float hi, float step) AxisY(Sc sc) => Axis(sc.YLo, sc.YHi, sc.Quads.Count == 4 ? 0.2f : 0.08f);

    private static (float lo, float hi, float step) Axis(float lo, float hi, float room = 0.08f)
    {
        if (hi - lo < 1e-6f) { lo -= 1; hi += 1; }
        float pad = (hi - lo) * room;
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
        var (ylo, yhi, ys) = AxisY(sc);
        var best = sc.Quads.Count == 4 ? sc.Quads.OrderByDescending(q => q.Score).First().Zone : -1;
        var worst = sc.Quads.Count == 4 ? sc.Quads.OrderBy(q => q.Score).First().Zone : -1;
        Guards.Mids ax = sc.AllX, ay = sc.AllY;
        Paint(canvas, (p, rect) =>
        {
            var pr = Plot(rect);
            Vector2 At(float x, float y) => new(pr.x + pr.width * (x - xlo) / (xhi - xlo), pr.yMax - pr.height * (y - ylo) / (yhi - ylo));
            // plot area
            p.fillColor = Hex(Olr.Well);
            p.BeginPath(); p.MoveTo(new Vector2(pr.x, pr.y)); p.LineTo(new Vector2(pr.xMax, pr.y)); p.LineTo(new Vector2(pr.xMax, pr.yMax)); p.LineTo(new Vector2(pr.x, pr.yMax)); p.ClosePath(); p.Fill();
            var mid = At((float)ax.Mid, (float)ay.Mid);
            // the best and worst quadrants, faintly tinted
            void Quad(int zone, Color col)
            {
                if (zone < 0) return;
                bool upper = zone == 1 || zone == 3, rightSide = zone == 2 || zone == 3;
                float x0 = rightSide ? mid.x : pr.x, x1 = rightSide ? pr.xMax : mid.x, y0 = upper ? pr.y : mid.y, y1 = upper ? mid.y : pr.yMax;
                p.fillColor = new Color(col.r, col.g, col.b, 0.06f);
                p.BeginPath(); p.MoveTo(new Vector2(x0, y0)); p.LineTo(new Vector2(x1, y0)); p.LineTo(new Vector2(x1, y1)); p.LineTo(new Vector2(x0, y1)); p.ClosePath(); p.Fill();
            }
            Quad(best, Charts.BandGood);
            Quad(worst, Charts.BandLow);
            // grid
            p.strokeColor = new Color(1, 1, 1, 0.06f);
            p.lineWidth = 1;
            for (float x = xlo; x <= xhi + xs * 0.01f; x += xs) { var a = At(x, ylo); p.BeginPath(); p.MoveTo(a); p.LineTo(new Vector2(a.x, pr.y)); p.Stroke(); }
            for (float y = ylo; y <= yhi + ys * 0.01f; y += ys) { var a = At(xlo, y); p.BeginPath(); p.MoveTo(a); p.LineTo(new Vector2(pr.xMax, a.y)); p.Stroke(); }
            // 25% and 75%, then the medians
            void Cross(double x, double y, Color ink, float size)
            {
                var c = At((float)x, (float)y);
                Dotted(p, new Vector2(c.x, pr.y), new Vector2(c.x, pr.yMax), ink, size);
                Dotted(p, new Vector2(pr.x, c.y), new Vector2(pr.xMax, c.y), ink, size);
            }
            Cross(ax.Low, ay.Low, QuarterInk, 1.8f);
            Cross(ax.High, ay.High, QuarterInk, 1.8f);
            Cross(ax.Mid, ay.Mid, MedianInk, 2.4f);
            // frame
            p.strokeColor = Hex(Olr.Rule);
            p.lineWidth = 1;
            p.BeginPath(); p.MoveTo(new Vector2(pr.x, pr.y)); p.LineTo(new Vector2(pr.xMax, pr.y)); p.LineTo(new Vector2(pr.xMax, pr.yMax)); p.LineTo(new Vector2(pr.x, pr.yMax)); p.ClosePath(); p.Stroke();
            // dots: others first, ours on top
            bool crowd = sc.Pts.Count > KeyFindings.CrowdFrom;     // every player of the league: smaller and fainter, in a few fills
            if (crowd) KeyFindings.Crowd(p, sc.Pts.Where(q => !q.Own && !float.IsNaN(q.V.x + q.V.y)).Select(q => At(q.V.x, q.V.y)).ToList(), 4.2f, Hex(Olr.Mute, 0.6f));
            foreach (var pt in sc.Pts.OrderBy(q => q.Own))
            {
                if (crowd && !pt.Own) continue;
                var c = At(pt.V.x, pt.V.y);
                float rr = pt.Own ? 9f : 6.5f;
                p.fillColor = Deep;
                p.BeginPath(); p.Arc(c, rr + 2f, Angle.Degrees(0), Angle.Degrees(360)); p.Fill();
                p.fillColor = pt.Own ? _tint.Mark : Hex(Olr.Mute);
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

    // Labels (axis numbers, names, quadrant notes) need the canvas size: placed from Update once it is
    // laid out, and again whenever it changes size. 0.7.83: names that came in later only place the names beside the
    // dots again (every label was made again); the time is logged for the first few. True when it placed anything.
    private static bool _namesDue;
    private static readonly List<VisualElement> DotNames = new(), DotIcons = new();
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
            DotNames.Clear(); DotIcons.Clear();
            if (_m.Scatter != null) PlaceScatter(_canvas, r, _m.Scatter);
            else PlaceSpider(_canvas, r, _m.Stats);
        }
        else PlaceNames(_canvas, r, _m.Scatter);
        double ms = (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
        if (_placeNotes++ < 6) Out.Line($"expand: {(resized ? "labels placed" : "names beside the dots placed again")} on '{_m.Caption}' in {ms:0.0} ms ({DotNames.Count} names shown)");
        return true;
    }

    // Where a quadrant's two notes go: in its corner, no wider than half the graph (0.9.4: beside the tile's own graph the
    // left and right notes ran through each other); one too long for that takes a second line.
    private const float QuadSize = 12.5f;
    private static Rect QuadBox((int Zone, string X, string Y, int Score) q, Rect pr)
    {
        bool upper = q.Zone == 1 || q.Zone == 3, rightSide = q.Zone == 2 || q.Zone == 3;
        float most = Mathf.Max(60f, pr.width / 2f - 20f);
        float wy = q.Y.Length * QuadSize * 0.65f + 6f, wx = q.X.Length * QuadSize * 0.57f + 6f;
        float w = Mathf.Min(most, Mathf.Max(wy, wx));
        // a wrapped line ends at a word, so a line holds a little less than its width
        int Lines(float t) => t <= most ? 1 : Mathf.CeilToInt(t / (most * 0.88f));
        float h = (Lines(wy) + Lines(wx)) * QuadSize * 1.4f + 2f;
        return new Rect(rightSide ? pr.xMax - 12 - w : pr.x + 12, upper ? pr.y + 10 : pr.yMax - 10 - h, w, h);
    }

    private static void PlaceScatter(VisualElement canvas, Rect r, Sc sc)
    {
        var (xlo, xhi, xs) = Axis(sc.XLo, sc.XHi);
        var (ylo, yhi, ys) = AxisY(sc);
        var pr = Plot(r);
        Vector2 At(float x, float y) => new(pr.x + pr.width * (x - xlo) / (xhi - xlo), pr.yMax - pr.height * (y - ylo) / (yhi - ylo));

        for (float x = xlo; x <= xhi + xs * 0.01f; x += xs)
        {
            if (x < 0 && sc.XLo >= 0) continue;   // 0.9.6: no figures under nothing for a measure that has none
            var a = At(x, ylo);
            var l = Abs(canvas, Tick(x, xs), 11.5f, Muted, a.x - 40, pr.yMax + 6, 80);
            l.style.unityTextAlign = TextAnchor.UpperCenter;
        }
        for (float y = ylo; y <= yhi + ys * 0.01f; y += ys)
        {
            if (y < 0 && sc.YLo >= 0) continue;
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
                Color col = q.Score == hi && hi != lo ? Charts.BandGood : q.Score == lo && hi != lo ? Charts.BandLow : Soft;
                var box = new VisualElement();
                box.style.position = Position.Absolute;
                var at = QuadBox(q, pr);
                box.style.width = at.width;
                box.pickingMode = PickingMode.Ignore;
                box.style.left = at.x;
                box.style.top = at.y;
                box.style.height = at.height;
                box.style.justifyContent = upper ? Justify.FlexStart : Justify.FlexEnd;
                box.style.alignItems = rightSide ? Align.FlexEnd : Align.FlexStart;
                canvas.Add(box);
                foreach (var (note, bold) in new[] { (q.Y, true), (q.X, false) })
                {
                    var l = Lbl(box, note, QuadSize, col, bold);
                    l.style.unityTextAlign = rightSide ? TextAnchor.UpperRight : TextAnchor.UpperLeft;
                    l.style.whiteSpace = WhiteSpace.Normal;
                    l.style.maxWidth = at.width;
                }
            }
        }

        PlaceNames(canvas, r, sc);
    }

    // Names beside the dots, ours first; a name that would overlap one already placed (or a corner note) is left to the
    // hover tip. Those placed before are taken away first.
    private static void PlaceNames(VisualElement canvas, Rect r, Sc sc)
    {
        foreach (var old in DotNames) old.RemoveFromHierarchy();
        DotNames.Clear(); DotIcons.Clear();
        var (xlo, xhi, _) = Axis(sc.XLo, sc.XHi);
        var (ylo, yhi, _) = AxisY(sc);
        var pr = Plot(r);
        Vector2 At(float x, float y) => new(pr.x + pr.width * (x - xlo) / (xhi - xlo), pr.yMax - pr.height * (y - ylo) / (yhi - ylo));
        var taken = new List<Rect>();
        if (sc.Quads.Count == 4)
            foreach (var q in sc.Quads)
            {
                taken.Add(QuadBox(q, pr));
            }
        // 0.9.9: ours are always named, at the spot that covers least (among 80 players no spot was ever free of every dot, so
        // only strangers had names); where the dots are many the others are named only beside their dot, where it is clear whose
        // the name is.
        bool many = sc.Pts.Count > 30;
        var dots = sc.Pts.Select(o => (P: At(o.V.x, o.V.y), Pt: o)).ToList();
        // ours are placed together (NamesApart): a name covers another one of ours, or its dot, only where there is no way round it
        var ours = sc.Pts.Where(q => q.Own && q.Name != "").ToList(); var chosen = new Dictionary<Pt, Rect>(); var costs = new Dictionary<Pt, float>();
        if (ours.Count > 0)
        {
            var places = ours.ConvertAll(pt => SpotsOf(pt, At(pt.V.x, pt.V.y), many, out _, out _).Where(In).Select(q => new NamesApart.Spot(q.x, q.y, q.width, q.height, Cost(pt, q))).ToArray());
            var best = NamesApart.Best(places);
            for (int i = 0; i < ours.Count; i++) if (best[i] >= 0) { var q = places[i][best[i]]; chosen[ours[i]] = new Rect(q.X, q.Y, q.W, q.H); costs[ours[i]] = q.Cost; }
        }
        bool In(Rect q) => q.x >= pr.x + 2 && q.xMax <= pr.xMax - 2 && q.y >= pr.y + 2 && q.yMax <= pr.yMax - 2;
        // 0.7.31 (A1214-D06): a whole dot (radius ~7) counts, not only its centre. One of ours is larger, with a ring, and must stay to be seen
        float Cost(Pt pt, Rect q)
        {
            float cost = taken.Count(t => t.Overlaps(q)) * 60f;
            foreach (var (p, o) in dots) if (o != pt && q.Overlaps(o.Own ? new Rect(p.x - 13, p.y - 13, 26, 26) : DotRect(p))) cost += o.Own ? 200f : 6f;
            return cost;
        }
        foreach (var pt in sc.Pts.OrderByDescending(q => q.Own))
        {
            if (pt.Name == "") continue;
            var c = At(pt.V.x, pt.V.y);
            var spots = SpotsOf(pt, c, many, out float size, out float w); float h = size * 1.35f, least = 0f;
            Rect? spot = null;
            if (pt.Own) { if (chosen.TryGetValue(pt, out var q)) { spot = q; least = costs[pt]; } }
            else foreach (var cand in spots) if (In(cand) && Cost(pt, cand) == 0f) { spot = cand; break; }
            if (spot == null) continue;
            taken.Add(spot.Value);
            // a row: the player hover icon (0.9.8; the lists and the tile's own graph have it), then the name, against the dot
            var row = Row(canvas);
            row.style.position = Position.Absolute;
            row.style.left = spot.Value.x; row.style.top = spot.Value.y; row.style.width = spot.Value.width; row.style.height = h;
            row.style.alignItems = Align.Center;
            bool over = Mathf.Abs(spot.Value.x + w / 2 - c.x) < 1f;   // above or below the dot; else against it
            row.style.justifyContent = over ? Justify.Center : spot.Value.x < c.x ? Justify.FlexEnd : Justify.FlexStart;
            row.pickingMode = PickingMode.Ignore;
            // ours may lie over other dots: a plate of the graph's ground keeps it readable
            if (pt.Own && least > 0f) { row.style.backgroundColor = Hex(Olr.Well, 0.85f); Radius(row, 4); }
            DotNames.Add(row);
            if (Players)
            {
                string who = pt.Name;
                var icon = PlayerIcon.ForName(row, () => who, pt.Own);
                if (icon != null) { icon.style.height = h; DotIcons.Add(icon); }
            }
            var l = Lbl(row, pt.Name, size, pt.Own ? _tint.Ink : Soft, pt.Own);
            l.style.whiteSpace = WhiteSpace.NoWrap;
            l.style.flexShrink = 0;
        }
    }

    // Where a name could stand round its dot, the best first; size, w: of its letters, of all of it
    private static List<Rect> SpotsOf(Pt pt, Vector2 c, bool many, out float size, out float w)
    {
        size = pt.Own ? 13.5f : 12f; float g = pt.Own ? 17f : 12f, h = size * 1.35f;   // clear of the dot (ours: and its ring)
        // The owner 14:57: no cut names. Generous width estimate (bold is wider); the label is not clipped.
        w = Mathf.Min(300, pt.Name.Length * size * (pt.Own ? 0.66f : 0.6f) + 10) + (Players ? PlayerIcon.Room : 0f);
        var l = new List<Rect> { new(c.x + g, c.y - h / 2, w, h), new(c.x - g - w, c.y - h / 2, w, h) };
        if (pt.Own || !many) { l.Add(new(c.x - w / 2, c.y - g - h, w, h)); l.Add(new(c.x - w / 2, c.y + g, w, h)); }
        if (pt.Own)
        {
            l.Add(new(c.x + 11, c.y - h - 9, w, h)); l.Add(new(c.x + 11, c.y + 9, w, h));
            l.Add(new(c.x - 11 - w, c.y - h - 9, w, h)); l.Add(new(c.x - 11 - w, c.y + 9, w, h));
        }
        return l;
    }

    private static Rect DotRect(Vector2 c) => new Rect(c.x - 9, c.y - 9, 18, 18);

    private static Tip.Info ScatterTip(Sc sc, Vector2 lp, Rect r)
    {
        var (xlo, xhi, _) = Axis(sc.XLo, sc.XHi);
        var (ylo, yhi, _) = AxisY(sc);
        var pr = Plot(r);
        // over a name's hover icon FM's card shows, not the dot's figures
        foreach (var ic in DotIcons)
        {
            var ib = ic.worldBound;
            if (ib.width > 0f && ib.Contains(_canvas.LocalToWorld(lp))) return null;
        }
        Pt best = null; float bd = 16f;
        foreach (var pt in sc.Pts)
        {
            var c = new Vector2(pr.x + pr.width * (pt.V.x - xlo) / (xhi - xlo), pr.yMax - pr.height * (pt.V.y - ylo) / (yhi - ylo));
            float d = Vector2.Distance(c, lp);
            if (d < bd) { bd = d; best = pt; }
        }
        if (best == null) return null;
        int n = sc.Pts.Count;
        var info = new Tip.Info { Title = best.Name == "" ? (best.Own ? "Us" : "-") : best.Name, Accent = best.Own ? _tint.Mark : Hex(Olr.Mute) };
        info.Row(ShortY(sc), $"{Num(best.V.y)}  ·  {Tip.Ord(best.RankY)} of {n}");
        info.Row(ShortX(sc), $"{Num(best.V.x)}  ·  {Tip.Ord(best.RankX)} of {n}");
        Guards.Mids ax = sc.AllX, ay = sc.AllY;
        info.Row("Median", $"{Num((float)ay.Mid)} and {Num((float)ax.Mid)}").Row("Mean", $"{Num((float)ay.Mean)} and {Num((float)ax.Mean)}");
        info.Row("25%", $"{Num((float)ay.Low)} and {Num((float)ax.Low)}").Row("75%", $"{Num((float)ay.High)} and {Num((float)ax.High)}");
        return info;
    }

    private static string Tick(float v, float step)
    {
        int dec = step >= 1 ? 0 : step >= 0.1f ? 1 : 2;
        if (Mathf.Abs(step - Mathf.Round(step * 2) / 2) < 1e-4f && step < 1) dec = 1;
        return v.ToString("F" + dec, CultureInfo.InvariantCulture);
    }

    // ---- pizza view -----------------------------------------------------------------------------

    // ---- every measure the grid's other tiles hold (owner 23:15-23:18: opened tiles must be far more detailed,
    // "have them contain more"; our own analysis graphs where needed) ----------------------------------

    private sealed class PoolItem
    {
        public string Tile = "", Cat;
        public Stat S;
        public int Rank = -1, N;
        public bool Here;
        public bool Pizza;   // from a pizza: its direction is FM's own flag, not read from the name
    }

    private static List<PoolItem> _pool;
    private static IntPtr _poolGrid;
    private static int _poolVer, _poolGen, _poolBuilds;
    private static bool _poolTeam;
    private static bool _poolStopNoted;

    // A graph's axis gives no direction, so it is read from the name. Second review: "Fouls Against" (fouls won, higher
    // better: Key Findings' "Fouls won / game") matched "Against" and "Foul"; third review: "Fouls Drawn" and "Fouls
    // Suffered" (fouls won too) as well. A pizza's measure of the same name (FM's own flag) is preferred to this in the
    // pool (FinishPool).
    private static readonly System.Text.RegularExpressions.Regex LowerBetter = new("(?<!Fouls )Against|Conceded|Faced|Lost|Foul(?!s Against|s Won|s Drawn|s Suffered|ed)|Error|Mistake|PPDA|Opposition|Allowed|Offside|Card", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    private static string Key(string s)
    {
        var sb = new StringBuilder();
        foreach (var ch in s ?? "") if (char.IsLetterOrDigit(ch)) sb.Append(char.ToLowerInvariant(ch));
        return sb.ToString();
    }

    // 0.7.83 (review): the measures are read a tile a frame while the page shows and no tile is open (Prepare), and kept
    // while the same tiles show the same numbers (FM setting a chart's numbers on the grid makes them read again); a tile
    // opened before they are ready reads them all at once, as before. Their categories are looked up when used (the page's
    // categories may come after the read).
    private sealed class PoolBuild
    {
        public VisualElement Grid;
        public List<VisualElement> Tiles;
        // 0.7.84 (review): our team's Team Analytics on the Data Hub: its pizzas get the clubs' figures and its graphs'
        // dots are the league's clubs. Any other grid's graphs (a profile's) may plot players: they are left out.
        public bool Team;
        public int Next, Read, Scat, Ver, Gen, Frames;
        public double Ms, Max;
        public readonly List<PoolItem> List = new();
    }

    private static PoolBuild _poolBuild;   // under way (no tile open)

    private static PoolBuild NewPool(VisualElement grid, bool team) => new() { Grid = grid, Team = team, Tiles = new List<VisualElement>(_tiles), Ver = _tilesVer, Gen = _dataGen };

    private static bool PoolHolds(VisualElement grid, bool team) => _pool != null && _poolGrid == grid.Pointer && _poolTeam == team && _poolVer == _tilesVer && _poolGen == _dataGen;

    // At most 5 reads ahead for one page: if FM keeps setting its charts' numbers, they are read when a tile opens instead.
    private static bool PoolMayBuild()
    {
        if (_poolBuilds < 5) return true;
        if (!_poolStopNoted) { _poolStopNoted = true; Note("expand: FM set this page's chart numbers again after 5 reads ahead: the other tiles' measures are read when a tile opens"); }
        return false;
    }

    // Tiles read until the budget is spent (at least one; 0: no budget). True once every tile is read.
    private static bool PoolStep(PoolBuild b, double budgetMs)
    {
        long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
        while (b.Next < b.Tiles.Count)
        {
            PoolTile(b, b.Tiles[b.Next++]);
            if (budgetMs > 0 && Ms(t0) >= budgetMs) break;
        }
        double ms = Ms(t0);
        b.Frames++;
        b.Ms += ms;
        if (ms > b.Max) b.Max = ms;
        return b.Next >= b.Tiles.Count;
    }

    private static void PoolTile(PoolBuild b, VisualElement t)
    {
        Model mm = null;
        // 0.7.84 (review): the pool read ahead has no open view, so the build says whether these are our team's pizzas
        try { mm = Read(t, names: false, team: b.Team); } catch { }
        if (mm == null) return;
        b.Read++;
        if (mm.Stats != null)
            foreach (var st in mm.Stats) b.List.Add(new PoolItem { Tile = mm.Caption, S = st, Rank = PlaceOf(st).Rank, N = PlaceOf(st).N, Pizza = true });
        else if (mm.Scatter != null && b.Team)
        {
            var sc = mm.Scatter;
            var own = sc.Pts.Where(p => p.Own).ToList();
            if (own.Count != 1 || sc.Pts.Count < 4) return;
            b.Scat++;
            var o = own[0];
            for (int axis = 0; axis < 2; axis++)
            {
                string label = axis == 0 ? sc.YLabel : sc.XLabel;
                if (string.IsNullOrWhiteSpace(label)) continue;
                bool neg = LowerBetter.IsMatch(label);
                float v = axis == 0 ? o.V.y : o.V.x;
                if (float.IsNaN(v) || float.IsInfinity(v)) continue;
                // 0.7.84: from the scatter's own dots, so the clubs' figures (Stat.League): their median, mean, worst and best, and
                // our rank (clubs level with ours share it, as LeagueFigures ranks); a dot with no number is left out
                var figs = new List<double>();
                int better = 0, k = 0;
                foreach (var p in sc.Pts)
                {
                    float x = axis == 0 ? p.V.y : p.V.x;
                    if (float.IsNaN(x) || float.IsInfinity(x)) continue;
                    figs.Add(x);
                    k++;
                    if (neg ? x < v : x > v) better++;
                }
                if (k < 4) continue;
                var all = Guards.Middle(figs).Value;
                var st = new Stat
                {
                    Name = label, Short = Short(label), Neg = neg, Subj = v, Comp = (float)all.Mid, All = all,
                    Min = (float)figs.Min(), Max = (float)figs.Max(), Club = ClubScaleRule.Score(v, all, figs.Min(), figs.Max(), neg), League = true, Rank = 1 + better, N = k,
                };
                b.List.Add(new PoolItem { Tile = mm.Caption, S = st, Rank = st.Rank, N = k });
            }
        }
    }

    private static void FinishPool(PoolBuild b, string how)
    {
        // FM set a chart's numbers while they were read a frame at a time: read again (Prepare starts it a second later)
        if (b.Gen != _dataGen) return;
        // One entry per measure; a ranked entry wins over an unranked one of the same name, and of ranked ones a pizza's
        // (0.7.84: it has the clubs' figures too, with FM's own direction where a graph's is read from its name).
        var dedup = new List<PoolItem>();
        foreach (var g in b.List.GroupBy(i => Key(i.S.Name)))
            dedup.Add(g.OrderByDescending(i => i.Rank > 0).ThenByDescending(i => i.Pizza).First());
        _pool = dedup;
        _poolGrid = b.Grid.Pointer;
        _poolTeam = b.Team;
        _poolVer = b.Ver;
        _poolGen = b.Gen;
        if (_poolNotes++ < 8) Out.Line($"expand: pooled {dedup.Count} measures from {b.Read} of {b.Tiles.Count} tiles ({b.Scat} scatters ranked) {how}: {b.Frames} frame(s), {b.Ms:0.0} ms, at most {b.Max:0.0} ms a frame; {_gridFills} chart fill(s) seen on the page so far");
    }

    private static List<PoolItem> Pool()
    {
        if (_grid == null) return new List<PoolItem>();
        Tiles(_grid);   // checks the tiles found ahead (or finds them now)
        bool team = TeamGrid;
        if (!PoolHolds(_grid, team))
        {
            // 0.7.83 (second review): a read under way for these same tiles and numbers is finished rather than started again
            var b = _poolBuild != null && _poolBuild.Grid.Pointer == _grid.Pointer && _poolBuild.Team == team && _poolBuild.Ver == _tilesVer && _poolBuild.Gen == _dataGen ? _poolBuild : NewPool(_grid, team);
            PoolStep(b, 0);
            FinishPool(b, b == _poolBuild ? "at once (read under way finished)" : "at once");
            _poolBuild = null;
        }
        if (_pool == null) return new List<PoolItem>();
        foreach (var it in _pool) { it.Here = false; it.Cat = Picker.GroupOf(_grid, it.Tile); }
        return _pool;
    }

    // The opened tile's measures first, then the same category's from the other tiles, then the rest, up to max.
    private static List<PoolItem> Related(Model m, int max)
    {
        // 0.7.83: on Player Analytics a tile's "ours" is a different player from tile to tile: other tiles' numbers would
        // mix players, so only the tile's own measures
        var pool = PlayerGrid ? new List<PoolItem>() : Pool();
        string cat = Picker.GroupOf(_grid, m.Caption);
        var here = new List<PoolItem>();
        // 0.7.84: a measure's rank is its own (Stat.League: the clubs' figures matched it, value and all); it is no longer
        // borrowed from another tile's measure of the same name, whose figures may be another day's
        if (m.Stats != null)
            foreach (var s in m.Stats)
                here.Add(new PoolItem { Tile = m.Caption, Cat = cat, S = s, Rank = PlaceOf(s).Rank, N = PlaceOf(s).N, Here = true });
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
        // the wheel has one scale, the opened pizza's own: the league's clubs (a scatter's measures are on it too), or FM's chart range where those could not be read
        bool league = items.Any(i => i.Here && i.S.League);
        var stats = items.Where(i => i.Here || i.S.League == league).Select(i => i.S).ToList();
        string cat = Picker.GroupOf(_grid, m.Caption);
        int extra = items.Count(i => !i.Here && i.S.League == league);

        var glow = _pie = new Glow();       // a measure's slice, its bar at the left and its row at the right light up together
        // Left: every measure as a score bar, strongest first (our own analysis graph). No sentence over them, and all in one weight wherever
        // they come from (owner 27 Dec 2026: "take away the text below league rank - why are some statistics bold and others not?")
        bool peers = stats.Count > 0 && stats.All(s => s.Peers != null);     // percentiles among the players of the position
        var left = Box(_body, peers ? "PERCENTILE" : "LEAGUE RANK", RailFold.On ? 330 : 440);     // 16:9: the pizza in the middle needs a third of the page
        float nameW = RailFold.On ? 160 : 236;
        var sv = new ScrollView(ScrollViewMode.Vertical);
        sv.style.flexGrow = 1; sv.style.marginTop = 10;
        SlimScroll(sv);
        left.Add(sv);
        // 0.7.83 (review): both tables' rows are made in the frames after the build, a little a frame (Work)
        var lbox = _scores = sv.contentContainer;
        foreach (var it0 in items.OrderByDescending(i => Score(i.S)))
        {
            var it = it0;
            RowQ.Add(() =>
            {
                var s = it.S;
                int sc = Score(s);
                var r = Row(lbox);
                r.style.minHeight = 24; r.style.alignItems = Align.Center; r.style.flexShrink = 0;
                // Whole names (the owner's no-truncation rule): a long one wraps to a second line.
                var nl = Lbl(r, Nice(s), 12, Text);
                nl.style.width = nameW; nl.style.flexShrink = 0; nl.style.whiteSpace = WhiteSpace.Normal;
                nl.style.paddingTop = 2; nl.style.paddingBottom = 2;
                var bar = Slots.Bar(r, s.Unranked ? 0f : sc / 100f, Charts.Band(s.T), 8, Track);
                bar.style.flexGrow = 1; bar.style.marginLeft = 8; bar.style.marginRight = 8;
                var sl = Lbl(r, s.Unranked ? "\u2013" : sc.ToString(CultureInfo.InvariantCulture), 12.5f, s.Unranked ? Muted : Charts.Band(s.T), true);
                sl.style.width = 30; sl.style.unityTextAlign = TextAnchor.MiddleRight; sl.style.flexShrink = 0;
                glow.Row(Nice(s), r, () => MeasureTip(it, left, r, lbox));
            });
        }
        // (0.7.28: no footnote. The owner 00:39 on "Bold: this tile...": jargon. The score scale is in the
        // middle panel's key; this tile's own measures are grouped first in the table on the right.)

        Divider(_body, 14);
        var mid = Box(_body, extra > 0 ? $"PROFILE · {stats.Count} MEASURES" : "PROFILE", 0);
        var legend = Row(mid);
        legend.style.alignItems = Align.Center;
        legend.style.marginTop = 8;
        legend.style.flexShrink = 0;
        var key = Lbl(legend, KeyFor(stats), 12, Soft);
        key.style.marginRight = 4;
        key.style.flexShrink = 1;
        key.style.whiteSpace = WhiteSpace.Normal;
        if (stats.Any(s => s.All != null)) MedianKeys(legend);
        _canvas = new VisualElement { name = "olr-expand-pizza" };
        _canvas.style.flexGrow = 1;
        _canvas.style.marginTop = 6;
        mid.Add(_canvas);
        _m.Stats = stats;   // the pizza draws the whole set (PlaceSpider reads the model)

        // EVERY MEASURE fits whole (owner 00:39: names cut, category labels squeezing them, a scroll bar):
        // wider panel, no per-row source label (the group header says where rows come from), compact rows
        // sized so 18 measures + 3 group headers fit the ~540 px body without scrolling. The full name and
        // source tile are in each row's hover tip too.
        Divider(_body, 14);
        var right = Box(_body, "EVERY MEASURE", RailFold.On ? 640 : 720);
        var t = Table(right, 12);
        bool mids = stats.Any(s => s.All != null); string midName = mids ? "MEDIAN" : "MEAN";
        if (peers) THead(t, ("MEASURE", 0, false), ("VALUE", 70, true), (midName, 84, true), ("PERCENTILE", 116, true));
        else THead(t, ("MEASURE", 0, false), ("VALUE", 62, true), (midName, 66, true), ("RANGE", 104, true), ("RANK", 60, true), ("SCORE", 58, true));
        string group = null;
        foreach (var it0 in items)
        {
            var it = it0;
            string g = it.Here ? "THIS TILE" : (cat != null && it.Cat == cat ? "MORE " + cat.ToUpperInvariant() : "OTHER DATA HUB TILES");
            string head = g != group ? g : null;
            group = g;
            RowQ.Add(() =>
            {
                if (head != null)
                {
                    var gh = Row(t);
                    gh.style.height = 21; gh.style.alignItems = Align.Center; gh.style.paddingLeft = 12;
                    gh.style.borderTopWidth = 1; gh.style.borderTopColor = Hex(Olr.Lifted);
                    gh.style.flexShrink = 0;
                    ColLbl(gh, head);
                }
                var s = it.S;
                var r = TRowEl(t, false);
                r.style.height = 23; r.style.flexShrink = 0;
                var nc = CellBox(r, 0, false);
                var nl = Lbl(nc, Nice(s), 12.5f, Text);
                Fill(nl);
                if (peers)
                {
                    Cell(r, Num(s.Subj), 70, true, s.Unranked ? Text : Charts.Band(s.T), true);
                    Cell(r, KeyFindings.CompText(s, mids), 84, true, Muted);
                    var at = CellBox(r, 116, true);
                    if (s.Unranked) Lbl(at, "\u2013", 12.5f, Muted); else Badge(at, Score(s).ToString(CultureInfo.InvariantCulture), Charts.Band(s.T), Deep, 40, 18, 12);
                    glow.Row(Nice(s), r, () => MeasureTip(it, right, r, t));
                    return;
                }
                Cell(r, Num(s.Subj), 62, true, Charts.Band(s.T), true);
                Cell(r, KeyFindings.CompText(s, mids), 66, true, Muted);
                Cell(r, RangeText(s), 104, true, Muted);
                Cell(r, it.Rank > 0 ? $"{Tip.Ord(it.Rank)}/{it.N}" : "–", 60, true, it.Rank > 0 ? RankColour(it.Rank, it.N) : Muted);
                var pc = CellBox(r, 58, true);
                Badge(pc, Score(s).ToString(CultureInfo.InvariantCulture), Charts.Band(s.T), Deep, 40, 18, 12);
                glow.Row(Nice(s), r, () => MeasureTip(it, right, r, t));
            });
        }
        _rowFirst = RowQ.Count;   // all of both tables show at once
        _fitTable = t; _fitBox = right; _fitNoted = false;
    }

    // After layout: log whether EVERY MEASURE fits its panel and whether any name is cut (proof for the owner's
    // 00:39 ask); if it overflows, rows shrink to fit.
    private static VisualElement _fitTable, _fitBox, _scores;      // _scores: the list of scores at the left
    private static bool _fitNoted;
    internal static void CheckFit()
    {
        if (_fitNoted || _notes >= 80 || _fitTable == null || _fitTable.panel == null || RowQ.Count > 0) return;   // 0.7.78: no walk once notes stop; 0.7.83: once its rows are all made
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

    private static Glow _pie;

    // panel, row, list: from one of the two tables beside the pizza: the tip stands under the list, or clear of the panel
    private static Tip.Info MeasureTip(PoolItem it, VisualElement panel, VisualElement row, VisualElement list)
    {
        var i = MeasureTip(it); i.Place = Glow.Spare(() => list, panel, row);
        return i;
    }

    private static Tip.Info MeasureTip(PoolItem it)
    {
        var i = StatTip(it.S, TipWho, quarters: true);   // 0.7.84: with the league rank when the figures are the clubs' own
        if (!it.Here && it.Tile != "") i.Note = $"From the graph {it.Tile}. {i.Note}".Trim();      // a row for it broke into three lines
        return i;
    }

    private static void PlaceSpider(VisualElement canvas, Rect r, List<Stat> stats)
    {
        const float labelW = 170;
        if (RailFold.On)
        {
            // 16:9: as large as the names round it leave it, the long ones on two lines
            var inner = new Rect(r.x + 4f, r.y + 2f, r.width - 8f, r.height - 4f);
            float most = Mathf.Clamp(r.height / 2f - 34f, 60f, 300f);
            float fit = PizzaLabels.Largest(r.center, inner, 60f, most, LabelPad, stats.Select(ShortNice).ToArray(), 13f, out var wrap, out bool ok);
            if (ok) { PizzaWithLabels(canvas, stats, r.center, fit, labelW, 0f, 13f, 0f, Keep, inner, null, wrap, TipWho, glow: _pie, spare: (() => _scores, () => _fitTable), quarters: true); return; }
        }
        float R = Mathf.Min(r.height / 2f - 34f, r.width / 2f - labelW - 22f);
        R = Mathf.Clamp(R, 60f, 300f);
        // PizzaWithLabels replaces the canvas's drawing and adds the labels.
        PizzaWithLabels(canvas, stats, r.center, R, labelW, 0f, 13f, 0f, Keep, who: TipWho, glow: _pie, spare: (() => _scores, () => _fitTable), quarters: true);
    }

    // ---- small table kit (soft-bordered, padded: The owner's 14:55 rule) -------------------------

    private static VisualElement Table(VisualElement parent, float marginTop)
    {
        var t = new VisualElement();
        t.style.marginTop = marginTop;
        t.style.flexShrink = 0;
        TableGround(t);
        parent.Add(t);
        return t;
    }

    private static void THead(VisualElement t, params (string Text, float W, bool Right)[] cols)
    {
        var h = Row(t);
        h.style.height = 28;
        h.style.alignItems = Align.Center;
        h.style.borderBottomWidth = 1; h.style.borderBottomColor = Line;
        h.style.paddingLeft = 4; h.style.paddingRight = 4;
        foreach (var c in cols)
        {
            var l = Cell(h, Olr.Words(c.Text), c.W, c.Right, Hex(Olr.Mute));
            l.style.fontSize = Olr.ColSize;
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
        r.style.borderTopWidth = 1; r.style.borderTopColor = Hex(Olr.Lifted);
        r.style.paddingLeft = 4; r.style.paddingRight = 4;
        if (own) r.style.backgroundColor = _tint.Wash(0.10f);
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
            if (a.resolvedStyle.display == DisplayStyle.None || HubKeep.Away(a)) return false;
        return true;
    }

    // displayed, and not in a part of the Data Hub that waits beside the screen (HubKeep)
    private static bool OnShow(VisualElement e) => e.areAncestorsAndSelfDisplayed && !HubKeep.Within(e);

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
