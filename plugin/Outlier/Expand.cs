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
        _root?.RemoveFromHierarchy();
        _root = null;
        _switch = sw;
        _host = sw.hierarchy.parent;
        _hookAt = 0;
        Note($"expand: Data Hub tab switch found (in #{_host?.name})");
    }

    public static void Tick(float now)
    {
        if (_switch == null) return;
        if (_switch.panel == null || _host == null || _host.panel == null)
        {
            Close("Data Hub left the screen");
            _root?.RemoveFromHierarchy();
            _root = null;
            _switch = _host = null;
            Hooked.Clear();
            return;
        }
        if (now >= _hookAt)
        {
            _hookAt = now + 1f;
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
            Open(g, t);
        }
        if (_closeAsked) { _closeAsked = false; Close("back"); }
        if (_tile == null) return;
        if (_tile.panel == null || _grid.panel == null || !Displayed(_grid, _host)) { Close("tile or tab no longer shown"); return; }
        Enforce(now);
        Place();
        if (now < _readAt) return;
        _readAt = now + (_sig == null ? 0.3f : 2f);
        var m = Read(_tile);
        if (m == null) return;
        if (m.Sig == _sig) return;
        _sig = m.Sig;
        Build(m);
    }

    // ---- catching the click -----------------------------------------------------------------

    private static void Hook(VisualElement grid)
    {
        Hooked[grid.Pointer] = grid;
        try
        {
            Action<PointerDownEvent> down = e => { try { OnDown(grid, e); } catch (Exception ex) { Note("expand: down: " + ex.Message); } };
            Action<PointerUpEvent> up = e => { try { OnUp(grid, e); } catch (Exception ex) { Note("expand: up: " + ex.Message); } };
            Action<ClickEvent> click = e => { try { if (Supported(grid, e.target) != null) e.StopImmediatePropagation(); } catch { } };
            var dd = DelegateSupport.ConvertDelegate<EventCallback<PointerDownEvent>>(down);
            var ud = DelegateSupport.ConvertDelegate<EventCallback<PointerUpEvent>>(up);
            var cd = DelegateSupport.ConvertDelegate<EventCallback<ClickEvent>>(click);
            HookKeep.Add(down); HookKeep.Add(up); HookKeep.Add(click); HookKeep.Add(dd); HookKeep.Add(ud); HookKeep.Add(cd);
            grid.RegisterCallback<PointerDownEvent>(dd, TrickleDown.TrickleDown);
            grid.RegisterCallback<PointerUpEvent>(ud, TrickleDown.TrickleDown);
            grid.RegisterCallback<ClickEvent>(cd, TrickleDown.TrickleDown);
            Out.Line($"expand: listening for tile clicks on #{grid.name}");
        }
        catch (Exception e) { Out.Line($"expand: could not listen on #{grid.name}, FM's card stays: {e.GetType().Name}: {e.Message}"); }
    }

    private static void OnDown(VisualElement grid, PointerDownEvent e)
    {
        if (e.button != 0) return;
        var tile = Supported(grid, e.target);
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

    // The tile under a click when it is one Outlier draws (and the click isn't on a button in it).
    private static VisualElement Supported(VisualElement grid, IEventHandler target)
    {
        VisualElement el = null;
        try { el = target?.TryCast<VisualElement>(); } catch { }
        if (el == null) return null;
        VisualElement tile = null, direct = null;
        for (var a = el; a != null; a = a.hierarchy.parent)
        {
            if (a.Pointer == grid.Pointer) break;
            if (IsControl(a)) return null;
            if (a.name == "layout-tile-base-container") tile = a; // outermost wins
            var p = a.hierarchy.parent;
            if (p != null && p.Pointer == grid.Pointer) direct = a;
        }
        tile ??= direct;
        return tile != null && KindOf(tile) != 0 ? tile : null;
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
        foreach (var e in Walk(tile))
        {
            if (!Displayed(e, tile)) continue;
            var sc = e.TryCast<FMScatterChart>();
            if (sc != null) { var d = sc.ChartData?.DataPoints; return d != null && d.Count > 0 ? 1 : 0; }
            var sp = e.TryCast<FMSpiderChart>();
            if (sp != null) { var st = KeyFindings.Stats(sp); return st != null && st.Count >= 3 ? 2 : 0; }
        }
        return 0;
    }

    private static List<VisualElement> Tiles(VisualElement grid)
    {
        var list = new List<VisualElement>();
        void Scan(VisualElement e, int depth)
        {
            if (e == null || depth > 40) return;
            if (e.name == "layout-tile-base-container")
            {
                if (Displayed(e, grid) && KindOf(e) != 0) list.Add(e);
                return;
            }
            for (int i = 0; i < e.hierarchy.childCount; i++) Scan(e.hierarchy[i], depth + 1);
        }
        Scan(grid, 0);
        return list.OrderBy(t => Mathf.Round(t.worldBound.y / 20f)).ThenBy(t => t.worldBound.x).ToList();
    }

    // ---- open / close / pin ---------------------------------------------------------------

    private static void Open(VisualElement grid, VisualElement tile)
    {
        _grid = grid;
        _tile = tile;
        _sig = null;
        _readAt = 0;
        _lastRect = default;
        if (_root == null || _root.panel == null) MakeRoot();
        _root.style.display = DisplayStyle.Flex;
        Note($"expand: opened a tile from #{grid.name}");
    }

    private static void Close(string why)
    {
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
        Note("expand: closed (" + why + ")");
    }

    private static void MakeRoot()
    {
        _root = new VisualElement { name = RootName };
        var s = _root.style;
        s.position = Position.Absolute;
        s.backgroundColor = Deep;
        s.overflow = Overflow.Hidden;
        s.paddingLeft = 6; s.paddingRight = 6; s.paddingTop = 4; s.paddingBottom = 10;
        _bar = Row(_root);
        _bar.style.height = 40;
        _bar.style.flexShrink = 0;
        _bar.style.alignItems = Align.Center;
        _body = Row(_root);
        _body.style.flexGrow = 1;
        _body.style.marginTop = 10;
        _host.hierarchy.Add(_root);
    }

    private static void Enforce(float now)
    {
        if (_root.hierarchy.parent == null) _host.hierarchy.Add(_root);
        if (_host.hierarchy.IndexOf(_root) != _host.hierarchy.childCount - 1) _root.BringToFront();
        var r = _switch.layout;
        if (float.IsNaN(r.width) || r.width < 10 || float.IsNaN(r.height) || r.height < 10) return;
        var mine = _root.layout;
        bool drift = float.IsNaN(mine.width) || Mathf.Abs(mine.width - r.width) > 1f || Mathf.Abs(mine.height - r.height) > 1f;
        if (r != _lastRect || (drift && now >= _repinAt))
        {
            _repinAt = now + 0.25f;
            _lastRect = r;
            var s = _root.style;
            s.left = r.x; s.top = r.y; s.width = r.width; s.height = r.height;
            Note($"expand: pinned to {r}");
        }
    }

    // ---- reading the tile ------------------------------------------------------------------

    private static Model Read(VisualElement tile)
    {
        var m = new Model();
        FMScatterChart scatter = null;
        FMSpiderChart spider = null;
        string xAxis = "", yAxis = "";
        var axes = new List<string>();
        foreach (var t in Walk(tile))
        {
            if (!Displayed(t, tile)) continue;
            scatter ??= t.TryCast<FMScatterChart>();
            spider ??= t.TryCast<FMSpiderChart>();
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
            var sc = ReadScatter(scatter);
            if (sc == null) return null;
            sc.XLabel = xAxis; sc.YLabel = yAxis;
            m.Scatter = sc;
            sig.Append("|sc").Append(sc.Pts.Count).Append('|').Append(sc.Pts.Count(p => p.Name != ""));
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

    private static readonly Dictionary<IntPtr, (string Raw, string Name)> NameCache = new();
    private static readonly List<(Bindings.Key Key, Bindings.ValueChangedCallback Cb)> Handles = new();

    private static Sc ReadScatter(FMScatterChart ch)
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
            var r = p.DataRef;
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
        if (NameCache.TryGetValue(r.Pointer, out var hit)) return hit;
        string raw = null, name = null;
        try
        {
            foreach (var kv in r)
            {
                string s = null;
                try { s = kv.Value?.AsString(); } catch { }
                if (string.IsNullOrEmpty(s)) continue;
                if (s.IndexOf('\x02') >= 0) { raw = s; name = Fm.Text(s); break; }
                if (name == null && Fm.PropName(kv.Key).ToLowerInvariant().Contains("name")) name = Fm.Text(s);
            }
        }
        catch { }
        if (!string.IsNullOrWhiteSpace(name)) { NameCache[r.Pointer] = (raw, name); return (raw, name); }
        NameCache[r.Pointer] = (null, null);
        Ask(r);
        return (null, null);
    }

    private static void Ask(DynamicReference r)
    {
        var key = r.Pointer;
        bool done = false;
        foreach (var path in new[] { "Name", "Team.Name", "Player.Name", "Person.Name" })
        {
            try
            {
                Handles.Add(Fm.Request(Fm.AsTyped(r), path, v =>
                {
                    if (done || v == null) return;
                    string s = null;
                    try { s = v.AsString(); } catch { }
                    if (string.IsNullOrWhiteSpace(s)) return;
                    done = true;
                    NameCache[key] = (s.IndexOf('\x02') >= 0 ? s : null, Fm.Text(s));
                    _readAt = 0; // pick the name up on the next tick
                }));
            }
            catch { }
        }
        if (Handles.Count > 600) Fm.Release(Handles);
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
        _m = m;
        _bar.Clear();
        _body.Clear();
        _canvas = null;
        Keep.Clear();
        _placed = default;

        // Top bar: Back, Previous, Next (top left, Nathan's green boxes), then what this is.
        var tiles = Tiles(_grid);
        int idx = tiles.FindIndex(t => t.Pointer == _tile.Pointer);
        NavButton(_bar, "←  All tiles", true, () => _closeAsked = true);
        var prev = NavButton(_bar, "‹  Previous", idx > 0, () => Go(-1));
        prev.style.marginLeft = 10;
        NavButton(_bar, "Next  ›", idx >= 0 && idx < tiles.Count - 1, () => Go(1)).style.marginLeft = 6;
        var acc = new VisualElement();
        acc.style.width = 3; acc.style.height = 14; acc.style.marginLeft = 22; acc.style.marginRight = 10;
        acc.style.backgroundColor = Hex(0x9DB9DA);
        _bar.Add(acc);
        var cap = Lbl(_bar, m.Caption.ToUpperInvariant(), 14, Text, true);
        cap.style.letterSpacing = 1.2f;
        if (idx >= 0) Lbl(_bar, $"   {idx + 1} of {tiles.Count}", 13, Muted);
        var spacer = new VisualElement(); spacer.style.flexGrow = 1; _bar.Add(spacer);
        if (m.Comp != "") Lbl(_bar, m.Comp.Replace(", ", " · "), 13, Soft).style.marginRight = 14;
        if (m.Chip != "") Verdict(_bar, m.Chip);

        if (m.Scatter != null) BuildScatter(m);
        else BuildSpider(m);
        Out.Line($"expand: built '{m.Caption}' ({(m.Scatter != null ? $"scatter, {m.Scatter.Pts.Count} points, {m.Scatter.Pts.Count(p => p.Name != "")} named, {m.Scatter.Pts.Count(p => p.Own)} ours" : $"pizza, {m.Stats.Count} measures")}), tile {idx + 1} of {tiles.Count}");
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
        chip.style.paddingLeft = 10; chip.style.paddingRight = 12; chip.style.height = 28;
        chip.style.backgroundColor = new Color(dot.r, dot.g, dot.b, 0.14f);
        Border(chip, 1, new Color(dot.r, dot.g, dot.b, 0.55f));
        Radius(chip, 4);
        var d = new VisualElement();
        d.style.width = 8; d.style.height = 8; d.style.marginRight = 8;
        d.style.backgroundColor = dot;
        Radius(d, 4);
        chip.Add(d);
        Lbl(chip, text, 13, Text);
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

    private static void BuildScatter(Model m)
    {
        var sc = m.Scatter;
        var own = sc.Pts.FirstOrDefault(p => p.Own);

        // Left: what FM's analyst says, and our two numbers with ranks.
        var left = Box(_body, "SUMMARY", 420);
        if (m.Summary != "") Para(left, m.Summary, 14, Text).style.marginTop = 12;
        if (own != null)
        {
            var t = Table(left, 14);
            THead(t, ("OURS", 0, false), ("VALUE", 70, true), ("AVG", 64, true), ("RANK", 64, true));
            TRow(t, false, (Short(sc.YLabel), 0, false, Soft), (Num(own.V.y), 70, true, Text), (Num(sc.YM), 64, true, Muted), ($"{Tip.Ord(own.RankY)}/{sc.Pts.Count}", 64, true, RankColour(own.RankY, sc.Pts.Count)));
            TRow(t, false, (Short(sc.XLabel), 0, false, Soft), (Num(own.V.x), 70, true, Text), (Num(sc.XM), 64, true, Muted), ($"{Tip.Ord(own.RankX)}/{sc.Pts.Count}", 64, true, RankColour(own.RankX, sc.Pts.Count)));
        }
        var spacer = new VisualElement(); spacer.style.flexGrow = 1; left.Add(spacer);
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
        ChipButton(sortRow, "Y  " + Short(sc.YLabel), !_sortByX, () => { _sortByX = false; _sig = null; _readAt = 0; }, Keep);
        ChipButton(sortRow, "X  " + Short(sc.XLabel), _sortByX, () => { _sortByX = true; _sig = null; _readAt = 0; }, Keep);
        var sv = new ScrollView(ScrollViewMode.Vertical);
        sv.style.flexGrow = 1;
        sv.style.marginTop = 10;
        sv.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
        right.Add(sv);
        var t2 = Table(sv.contentContainer, 0);
        THead(t2, ("#", 34, true), ("NAME", 0, false), ("Y", 74, true), ("X", 74, true));
        var order = _sortByX ? sc.Pts.OrderBy(p => p.RankX) : sc.Pts.OrderBy(p => p.RankY);
        foreach (var p in order)
        {
            var r = TRowEl(t2, p.Own);
            Cell(r, (_sortByX ? p.RankX : p.RankY).ToString(), 34, true, Muted);
            var nc = CellBox(r, 0, false);
            Fill(NameLink(nc, p.Raw, p.Name == "" ? "-" : p.Name, 13, p.Own ? Pop : Text, p.Own));
            Cell(r, Num(p.V.y), 74, true, !_sortByX ? Text : Soft, !_sortByX);
            Cell(r, Num(p.V.x), 74, true, _sortByX ? Text : Soft, _sortByX);
        }
    }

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
    // laid out, and again whenever it changes size.
    private static void Place()
    {
        if (_canvas == null || _m == null || _canvas.panel == null) return;
        var r = _canvas.contentRect;
        if (float.IsNaN(r.width) || r.width < 50 || r.height < 50) return;
        var size = r.size;
        if (Mathf.Abs(size.x - _placed.x) < 1 && Mathf.Abs(size.y - _placed.y) < 1) return;
        _placed = size;
        _canvas.Clear();
        if (_m.Scatter != null) PlaceScatter(_canvas, r, _m.Scatter);
        else PlaceSpider(_canvas, r, _m.Stats);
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

        // Names beside the dots, ours first; a name that would overlap one already placed (or a corner note)
        // is left to the hover tip.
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
            float w = Mathf.Min(220, pt.Name.Length * size * 0.56f + 6), h = size * 1.35f;
            Rect? spot = null;
            foreach (var cand in new[]
            {
                new Rect(c.x + 12, c.y - h / 2, w, h), new Rect(c.x - 12 - w, c.y - h / 2, w, h),
                new Rect(c.x - w / 2, c.y - 12 - h, w, h), new Rect(c.x - w / 2, c.y + 12, w, h),
            })
            {
                if (cand.x < pr.x + 2 || cand.xMax > pr.xMax - 2 || cand.y < pr.y + 2 || cand.yMax > pr.yMax - 2) continue;
                if (taken.Any(t => t.Overlaps(cand))) continue;
                if (sc.Pts.Any(o => o != pt && cand.Contains(At(o.V.x, o.V.y)))) continue;
                spot = cand;
                break;
            }
            if (spot == null) continue;
            taken.Add(spot.Value);
            var l = Abs(canvas, pt.Name, size, pt.Own ? Pop : Soft, spot.Value.x, spot.Value.y, spot.Value.width);
            if (pt.Own) l.style.unityFontStyleAndWeight = FontStyle.Bold;
            l.style.unityTextAlign = spot.Value.x < c.x ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
            if (spot.Value.y > c.y + 4 || spot.Value.yMax < c.y - 4) l.style.unityTextAlign = TextAnchor.MiddleCenter;
        }
    }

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

    private static void BuildSpider(Model m)
    {
        var stats = m.Stats;
        var left = Box(_body, "SUMMARY", 420);
        if (m.Summary != "") Para(left, m.Summary, 14, Text).style.marginTop = 12;
        var strong = stats.OrderByDescending(s => s.T).Take(3).ToList();
        var weak = stats.OrderBy(s => s.T).Take(3).ToList();
        var t1 = Table(left, 14);
        THead(t1, ("STRONGEST", 0, false), ("VALUE", 70, true), ("PLACE", 70, true));
        foreach (var s in strong) TRow(t1, false, (Nice(s), 0, false, Soft), (Num(s.Subj), 70, true, Text), ($"{Mathf.RoundToInt(s.T * 100)}%", 70, true, Charts.Band(s.T)));
        var t2 = Table(left, 12);
        THead(t2, ("WEAKEST", 0, false), ("VALUE", 70, true), ("PLACE", 70, true));
        foreach (var s in weak) TRow(t2, false, (Nice(s), 0, false, Soft), (Num(s.Subj), 70, true, Text), ($"{Mathf.RoundToInt(s.T * 100)}%", 70, true, Charts.Band(s.T)));
        var spacer = new VisualElement(); spacer.style.flexGrow = 1; left.Add(spacer);
        Para(left, "Slices run from the league's worst at the centre to its best at the edge, flipped where lower is better. The white arc is the league average. Hover a slice for its numbers.", 12, Muted).style.marginTop = 12;

        var mid = Box(_body, "PROFILE", 0);
        mid.style.marginLeft = 14; mid.style.marginRight = 14;
        var legend = Row(mid);
        legend.style.alignItems = Align.Center;
        legend.style.marginTop = 8;
        legend.style.flexShrink = 0;
        Lbl(legend, "Place in the league's range", 12, Soft).style.marginRight = 4;
        Swatch(legend, Charts.BandGold, "Top 10%", false);
        Swatch(legend, Charts.BandGreen, "65+", false);
        Swatch(legend, Charts.BandBlue, "35+", false);
        Swatch(legend, Charts.BandViolet, "Lower", false);
        _canvas = new VisualElement { name = "olr-expand-pizza" };
        _canvas.style.flexGrow = 1;
        _canvas.style.marginTop = 6;
        mid.Add(_canvas);

        var right = Box(_body, "EVERY MEASURE", 560);
        var t = Table(right, 12);
        THead(t, ("MEASURE", 0, false), ("VALUE", 72, true), ("AVG", 64, true), ("RANGE", 120, true), ("PLACE", 70, true));
        foreach (var s in stats)
        {
            var r = TRowEl(t, false);
            var nc = Cell(r, Nice(s), 0, false, Soft);
            Cell(r, Num(s.Subj), 72, true, Text, true);
            Cell(r, Num(s.Comp), 64, true, Muted);
            Cell(r, $"{Num(Mathf.Min(s.Min, s.Max))} – {Num(Mathf.Max(s.Min, s.Max))}", 120, true, Muted);
            var pc = CellBox(r, 70, true);
            Badge(pc, $"{Mathf.RoundToInt(s.T * 100)}", Charts.Band(s.T), Deep, 40, 20, 12);
        }
    }

    private static void PlaceSpider(VisualElement canvas, Rect r, List<Stat> stats)
    {
        const float labelW = 170;
        float R = Mathf.Min(r.height / 2f - 64f, r.width / 2f - labelW - 22f);
        R = Mathf.Clamp(R, 60f, 300f);
        // PizzaWithLabels replaces the canvas's drawing and adds the labels.
        PizzaWithLabels(canvas, stats, r.center, R, labelW, 17f, 12.5f, 11.5f, Keep);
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
        foreach (var c in cols) Cell(r, c.Text, c.W, c.Right, c.Col, c.Col == Text);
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

    private static void Note(string s)
    {
        if (_notes++ < 80) Out.Line(s);
    }
}
