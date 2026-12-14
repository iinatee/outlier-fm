using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HarmonyLib;
using Il2CppInterop.Runtime;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// The player hover card (FM's PlayerReportTooltip grid). Outlier adds a data section under FM's
// tiles: the data score for the player's position, a percentile pizza (the only place a graph is
// used, per Nathan 13 Dec), and the template's measures as a small table with percentile badges.
// FM's own card stays as it is. Nothing here writes game data.
internal static class Hover
{
    private const string SetName = "PlayerReportTooltipGridCompositionSet";
    private const string SectionName = "olr-hover-data";

    private static Tooltip _pending;
    private static float _pendingAt;
    private static int _notes;
    private static readonly List<object> Keep = new();

    private static Color Hex(uint rgb, float a = 1f) => new(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, a);
    private static readonly Color Deep = Hex(0x0F151D), Line = Hex(0x2B3644), Soft = Hex(0xA9B3C0), Muted = Hex(0x8A95A5), Text = Hex(0xE3E8EE), Track = Hex(0x1F2935);
    private static Color Band(int p) => p >= 90 ? Hex(0xFFD60A) : p >= 65 ? Hex(0x4ED67E) : p >= 35 ? Hex(0x3CC4F5) : Hex(0x8478E0);

    public static void Install(Harmony h)
    {
        var m = AccessTools.Method(typeof(Tooltip.Visuals), nameof(Tooltip.Visuals.Show));
        h.Patch(m, postfix: new HarmonyMethod(typeof(Hover), nameof(ShowPostfix)));
        Out.Line("hover: watching player hover cards");
    }

    private static void ShowPostfix(Tooltip tooltip)
    {
        try { ScatterPop.Shown(tooltip); } catch { }
        try
        {
            _pending = tooltip;
            _pendingAt = Time.realtimeSinceStartup;
            // Try at once, so the card is hidden before its first frame is drawn.
            if (Open(tooltip, _pendingAt)) _pending = null;
        }
        catch { }
    }

    // A card being read: its section and the values asked for.
    private sealed class Card
    {
        public VisualElement Host, Section, Grid;
        public float[] Values;
        public int Asked, Got;
        public float Since;
        public string Name = "";
        public bool Built, Measured;
        public int AlignTries; public bool Aligned;
        public List<(Bindings.Key, Bindings.ValueChangedCallback)> Handles = new();
    }

    private static Card _card;

    public static void Tick(float now)
    {
        try
        {
            // Every frame from the moment FM shows the card (it used to wait 50 ms, visibly), until the
            // player grid is there or half a second has passed.
            if (_pending != null)
            {
                var t = _pending;
                if (Open(t, now) || now - _pendingAt > 0.5f) _pending = null;
            }
            TickVeil(now);
            if (_card == null) return;
            if (_card.Host.panel == null) { Close(); return; }
            BoxTiles(_card.Grid);   // every frame while shown: FM fills the tiles in over several frames (cheap: done tiles are skipped)
            AlignStrip(_card);
            if (!_card.Built && (_card.Got >= _card.Asked || now - _card.Since > 1.5f) && League.Ready)
            {
                _card.Built = true;
                Fm.Release(_card.Handles);
                BoxTiles(_card.Grid);
                Build(_card);
            }
            else if (_card.Built && !_card.Measured && _card.Section.childCount > 0)
            {
                var last = _card.Section[_card.Section.childCount - 1].layout;
                if (!float.IsNaN(last.yMax) && last.height > 0)
                {
                    _card.Measured = true;
                    if (_notes < 8) Note($"hover: data strip needs {last.yMax + 11:0} of the {Reserved:0} reserved");
                }
            }
        }
        catch (Exception e) { Note("hover: " + e); }
    }

    private static void Close()
    {
        try { _card?.Section?.RemoveFromHierarchy(); Fm.Release(_card.Handles); } catch { }
        _card = null;
    }

    private static bool Open(Tooltip tip, float now)
    {
        // Find FM's player report grid in the tooltip's content.
        VisualElement grid = null;
        var roots = new List<VisualElement> { tip };
        try { var c = Tooltip.s_visuals?.m_contentContainer; if (c != null) roots.Add(c); } catch { }
        foreach (var r in roots)
        {
            grid = Find(r, 0);
            if (grid != null) break;
        }
        if (grid == null) return false;

        var sw = grid.hierarchy.parent;
        var host = sw?.hierarchy.parent;
        if (host == null) return false;

        // The player this card is about: the tooltip's "binding" parameter.
        TypedValue player = null;
        try
        {
            var key = tip.Key;
            var span = Fm.Span("binding");
            var nk = Fm.B.FindNodeWithName(ref key, ref span);
            player = Fm.B.Get(ref nk);
        }
        catch (Exception e) { Note("hover: could not read the card's player: " + e.Message); }
        if (player == null) { Note("hover: card has no player value"); return true; }

        if (_card != null) Close();
        for (int i = host.hierarchy.childCount - 1; i >= 0; i--)
            if (host.hierarchy[i]?.name == SectionName) host.hierarchy[i].RemoveFromHierarchy();

        var card = new Card { Host = host, Since = now };
        var fields = League.Fields;
        card.Values = new float[fields.Length];
        for (int i = 0; i < fields.Length; i++) card.Values[i] = float.NaN;
        for (int i = 0; i < fields.Length; i++)
        {
            int fi = i;
            card.Asked++;
            try
            {
                card.Handles.Add(Fm.Request(player, fields[i], v =>
                {
                    if (!float.IsNaN(card.Values[fi])) return;
                    card.Got++;
                    card.Values[fi] = (float)(Fm.Num(v) ?? double.NaN);
                    if (float.IsNaN(card.Values[fi])) card.Values[fi] = float.NegativeInfinity;
                }));
            }
            catch { card.Got++; }
        }
        card.Handles.Add(Fm.Request(player, "Name", v => card.Name = Fm.Text(v?.AsString() ?? "")));
        _card = card;

        // Placeholder while the numbers arrive (and while the league read finishes).
        card.Grid = grid;
        BoxTiles(grid);
        card.Section = Section(host);
        var wait = Lbl(card.Section, League.Ready ? "Reading player data…" : "OUTLIER DATA · reading the league; ready in about a minute", 11, Muted);
        HideUntilSettled(host, now);
        if (_notes < 8) Note($"hover: card for {Fm.Text(Fm.Describe(player)).Substring(0, Math.Min(120, Fm.Text(Fm.Describe(player)).Length))} in #{host.name} ({host.GetType().Name}), grid {grid.layout}");
        return true;
    }

    // ---- no jump (Nathan 13 Dec 20:41: "Fix the jump that happens when loading the player pop up") ----
    // The card used to grow twice after it appeared: once when our placeholder went in, again when the
    // data strip replaced it, and FM moved the card each time to keep it on screen. Now our section has
    // its final height from the start (Reserved), and the whole card is kept invisible until its size and
    // place have held still for a few frames, then faded in. Never hidden longer than MaxHidden.
    private const float Reserved = 236f, MaxHidden = 0.6f, FadeTime = 0.12f;
    private static VisualElement _veil;
    private static float _veilSince, _fadeFrom;
    private static Rect _veilRect;
    private static int _still;

    private static void HideUntilSettled(VisualElement host, float now)
    {
        var top = CardRoot(host);
        if (top == null) return;
        if (_veil != null && _veil.Pointer != top.Pointer) Show(_veil);
        _veil = top;
        Fade.CancelUp(_veil);
        _veil.style.opacity = 0f;
        _veilSince = now;
        _fadeFrom = -1;
        _still = 0;
        _veilRect = default;
    }

    // The card's outermost box: the highest ancestor of the card content that is still card-sized
    // (never a full-screen layer, never the panel root).
    private static VisualElement CardRoot(VisualElement host)
    {
        var root = host.panel?.visualTree;
        if (root == null) return host;
        var rb = root.worldBound;
        VisualElement best = host;
        for (var a = host.hierarchy.parent; a != null && a.Pointer != root.Pointer; a = a.hierarchy.parent)
        {
            var wb = a.worldBound;
            if (float.IsNaN(wb.width) || float.IsNaN(wb.height)) break;
            if (wb.width >= rb.width * 0.7f || wb.height >= rb.height * 0.85f) break;
            best = a;
        }
        return best;
    }

    private static void Show(VisualElement e)
    {
        try { e.style.opacity = new StyleFloat(StyleKeyword.Null); } catch { }
    }

    // After the card is shown: log once if it still moves or resizes in the next 1.5 s (what Nathan sees as a jump).
    private static VisualElement _watch;
    private static float _watchFrom;
    private static Rect _watchRect;
    private static bool _watchNoted;
    private static int _jumpNotes;

    private static void TickWatch(float now)
    {
        if (_watch == null) return;
        if (_watch.panel == null || now - _watchFrom > 1.5f) { _watch = null; return; }
        var r = _watch.worldBound;
        if (float.IsNaN(r.x)) return;
        if (!_watchNoted && (Mathf.Abs(r.x - _watchRect.x) > 1f || Mathf.Abs(r.y - _watchRect.y) > 1f || Mathf.Abs(r.height - _watchRect.height) > 1f || Mathf.Abs(r.width - _watchRect.width) > 1f))
        {
            _watchNoted = true;
            if (_jumpNotes++ < 8) Note($"hover: JUMP {(now - _watchFrom) * 1000:0} ms after showing: moved {r.x - _watchRect.x:0.#},{r.y - _watchRect.y:0.#}, size {_watchRect.width:0}x{_watchRect.height:0} -> {r.width:0}x{r.height:0}; aligned {_card?.Aligned}, built {_card?.Built}");
        }
        _watchRect = r;
    }

    private static void TickVeil(float now)
    {
        TickWatch(now);
        if (_veil == null) return;
        if (_veil.panel == null) { _veil = null; return; }
        if (_fadeFrom >= 0)
        {
            float t = Mathf.Clamp01((now - _fadeFrom) / FadeTime);
            if (t >= 1f) { Show(_veil); _veil = null; return; }
            _veil.style.opacity = t;
            return;
        }
        var r = _veil.worldBound;
        bool same = Mathf.Abs(r.x - _veilRect.x) < 0.5f && Mathf.Abs(r.y - _veilRect.y) < 0.5f && Mathf.Abs(r.width - _veilRect.width) < 0.5f && Mathf.Abs(r.height - _veilRect.height) < 0.5f;
        _still = same && r.width > 10 ? _still + 1 : 0;
        _veilRect = r;
        // 0.7.55 (Nathan 19:30 "the player hover now jumps once the fade is complete"): the strip's alignment sets a
        // new top margin, which makes the card taller and FM moves it to keep it on screen. Stay hidden until it is
        // aligned too (same 0.6 s limit); a move after showing is logged as "hover: JUMP".
        bool aligned = _card == null || _card.Aligned || _card.Section == null;
        if ((_still >= 3 && aligned) || now - _veilSince > MaxHidden)
        {
            _watch = _veil; _watchFrom = now; _watchRect = r; _watchNoted = false;
            if (_notes < 12) Note($"hover: card shown after {(now - _veilSince) * 1000:0} ms ({(_still >= 3 ? "settled" : "time limit")})");
            _fadeFrom = now;
        }
    }

    private static VisualElement Find(VisualElement e, int depth)
    {
        if (e == null || depth > 12) return null;
        var g = e.TryCast<ScalableBindableGridLayoutElement>();
        if (g != null)
        {
            string n = null;
            try { n = g.m_gridCompositionSet?.name; } catch { }
            if (n == SetName) return g;
        }
        for (int i = 0; i < e.hierarchy.childCount; i++)
        {
            var f = Find(e.hierarchy[i], depth + 1);
            if (f != null) return f;
        }
        return null;
    }

    // Nathan 13 Dec 19:54: "The player pop-up needs boxing off"; 23:23 "still aren't boxed. 5th time."
    // Every earlier try boxed the wrong element: the probe log shows the grid has ONE child (FM's wrapper,
    // "boxed cell 0 # via # (single child)"), and the tiles are that wrapper's children, which FM fills in
    // later and may rebuild. So: walk down the single-child chain to the element that holds the cells, and
    // give every cell (banner, coach report, attributes, positions, contract, form, season stats, career,
    // happiness, fitness) its own raised plate: an absolute first child inset 3 px (the gap between boxes),
    // filled, outlined, rounded; the cell gets padding so nothing touches the outline. Checked every frame
    // while the card shows, so a plate FM clears away is put back. The attribute block's columns
    // (Technical / Mental / Physical / Info) get a plate each too.
    private const string PlateName = "olr-plate";
    private static int _boxNotes;
    private static readonly Color PlateFill = Hex(0x141B24, 0.97f), PlateLine = Hex(0x33404F);

    // 23:57 "Still. Not. Boxed." (6th): 0.7.21's log shows the "cells" it found were one 1156x664 element
    // (the whole card body: its plate is the rounded outline round the card in his shot). FM nests the
    // tiles deeper and differently per card, so they are now found by GEOMETRY, not by tree shape: the
    // card's layout (PlayerReportTooltipGridComposition, 14 x 8) says where each tile sits; the outermost
    // element whose bounds match a tile's rect is that tile. Each gets a plate. The first card also writes
    // a layout dump (name, type, classes, rect in grid units) so the log proves what was boxed.
    private static readonly (string Name, int X, int Y, int W, int H)[] Layout =
    {
        ("banner", 0, 0, 10, 2), ("coach report", 10, 0, 4, 2), ("attributes", 0, 2, 10, 4),
        ("positional ability", 10, 2, 4, 2), ("contract", 10, 4, 4, 2), ("form", 0, 6, 4, 2),
        ("season stats", 4, 6, 4, 2), ("career stats", 8, 6, 2, 2), ("happiness", 10, 6, 2, 2), ("fitness", 12, 6, 2, 2),
    };
    private static IntPtr _boxedGrid;
    private static readonly Dictionary<int, VisualElement> Found = new();
    // The element that draws each tile's visible outline (the skin's box), when found; the strip aligns to these.
    private static readonly Dictionary<int, VisualElement> Boxes = new();
    private static bool _dumped;
    private static float _boxTries;

    private static void BoxTiles(VisualElement grid)
    {
        if (grid == null) return;
        float now0 = Time.unscaledTime;
        if (_boxedGrid != grid.Pointer) { _boxedGrid = grid.Pointer; Found.Clear(); Boxes.Clear(); Skin.Clear(); _boxTries = 0; _seenAt = now0; }
        // Done.
        if (Found.Count == Layout.Length)
        {
            return;
        }
        var holder = grid;
        for (int d = 0; d < 6 && holder.hierarchy.childCount == 1; d++) holder = holder.hierarchy[0];
        var rb = grid.worldBound;
        if (float.IsNaN(rb.width) || rb.width < 200) rb = holder.worldBound;
        if (float.IsNaN(rb.width) || rb.width < 200 || float.IsNaN(rb.height) || rb.height < 100) return;
        float cw = rb.width / 14f, chh = rb.height / 8f;
        float tol = Mathf.Min(cw, chh) * 0.3f;

        // Every element in the card (breadth first, so the outermost match wins).
        var q = new Queue<(VisualElement, int)>();
        q.Enqueue((grid, 0));
        var all = new List<(VisualElement E, int D)>();
        while (q.Count > 0 && all.Count < 6000)
        {
            var (e, d) = q.Dequeue();
            if (e == null || d > 18 || e.name == PlateName || e.name == SectionName) continue;
            all.Add((e, d));
            for (int i = 0; i < e.hierarchy.childCount; i++) q.Enqueue((e.hierarchy[i], d + 1));
        }
        for (int t = 0; t < Layout.Length; t++)
        {
            if (Found.ContainsKey(t)) continue;
            var L = Layout[t];
            float x0 = rb.xMin + L.X * cw, y0 = rb.yMin + L.Y * chh, x1 = x0 + L.W * cw, y1 = y0 + L.H * chh;
            foreach (var (e, d) in all)
            {
                if (e.Pointer == grid.Pointer || e.Pointer == holder.Pointer) continue;
                var wb = e.worldBound;
                if (float.IsNaN(wb.width) || wb.width < 20) continue;
                if (Mathf.Abs(wb.xMin - x0) > tol || Mathf.Abs(wb.xMax - x1) > tol || Mathf.Abs(wb.yMin - y0) > tol || Mathf.Abs(wb.yMax - y1) > tol) continue;
                if (e.resolvedStyle.display == DisplayStyle.None || e.resolvedStyle.visibility == Visibility.Hidden) continue;
                // One owner per box (00:01 with the skin thread): the skin's cards.uss now raises FM's own tile
                // and block frames. Where that already gives the tile a visible outline, Outlier adds nothing;
                // the plate is only the fallback where no outline shows.
                var uss = VisibleBox(e, wb);
                if (uss != null)
                {
                    Found[t] = e;
                    Boxes[t] = uss;
                    Skin.Add(e.Pointer);
                    if (_boxNotes++ < 3) Note($"hover: {L.Name} boxed by the skin: #{uss.name} [{Classes(uss)}] border {uss.resolvedStyle.borderTopWidth:0.#} px, {wb.width:0}x{wb.height:0} at ({wb.xMin - rb.xMin:0},{wb.yMin - rb.yMin:0}) in the card");
                    if (t == 2) _colsFor = e;
                    break;
                }
                if (now0 - _seenAt < 0.6f) break;   // give the skin's styles time to resolve first
                // 0.7.23: the skin (cards.uss) owns the boxes (coordinator 00:01); Outlier only reports.
                Found[t] = e;
                if (_boxNotes++ < 3) Note($"hover: {L.Name} box not detected (may sit deeper than the check looks): #{e.name} {e.GetType().Name} [{Classes(e)}] depth {d}, {wb.width:0}x{wb.height:0} at ({wb.xMin - rb.xMin:0},{wb.yMin - rb.yMin:0}) in the card");
                if (t == 2) _colsFor = e;
                break;
            }
        }

        _boxTries++;
        if (Found.Count == Layout.Length && _boxNotes < 6) { _boxNotes++; Note($"hover: all {Layout.Length} tiles checked, {Skin.Count} boxed by the skin (card {rb.width:0}x{rb.height:0}, cell {cw:0}x{chh:0})"); }
        if (!_dumped && (Found.Count == Layout.Length || _boxTries == 40))  // 0.7.29: summary only; full dumps via Dump.cs
        {
            _dumped = true;
            if (Found.Count < Layout.Length)
                Note($"hover: only {Found.Count} of {Layout.Length} tiles matched after 40 frames; missing: {string.Join(", ", Enumerable.Range(0, Layout.Length).Where(i => !Found.ContainsKey(i)).Select(i => Layout[i].Name))}");
            int lines = 261;
            foreach (var (e, d) in all)
            {
                var wb = e.worldBound;
                if (float.IsNaN(wb.width) || wb.width < cw * 0.9f || wb.height < chh * 0.4f) continue;
                if (lines++ > 260) break;
                Note($"hover: dump {new string(' ', Mathf.Min(d, 18))}#{e.name} {e.GetType().Name} [{Classes(e)}] ({(wb.xMin - rb.xMin) / cw:0.0},{(wb.yMin - rb.yMin) / chh:0.0},{wb.width / cw:0.0},{wb.height / chh:0.0}) bg {e.resolvedStyle.backgroundColor.a:0.00} border {e.resolvedStyle.borderTopWidth:0.#}/{e.resolvedStyle.borderTopColor.a:0.00}{(e.ShouldClip() ? " clip" : "")}");
            }
        }
    }
    private static VisualElement _colsFor;
    private static readonly HashSet<IntPtr> Skin = new();
    private static float _seenAt;

    // An element in the tile (itself or up to 5 levels down) that covers most of it and draws a visible
    // outline: the skin's raised frame. Null if none.
    private static VisualElement VisibleBox(VisualElement tile, Rect tb)
    {
        var stack = new Stack<(VisualElement, int)>();
        stack.Push((tile, 0));
        while (stack.Count > 0)
        {
            var (e, d) = stack.Pop();
            if (e == null || d > 5 || e.name == PlateName) continue;
            var wb = e.worldBound;
            if (!float.IsNaN(wb.width) && wb.width >= tb.width * 0.8f && wb.height >= tb.height * 0.75f)
            {
                var rs = e.resolvedStyle;
                if (rs.display != DisplayStyle.None && rs.borderTopWidth >= 0.9f && rs.borderLeftWidth >= 0.9f && rs.borderTopColor.a > 0.2f && rs.borderLeftColor.a > 0.2f) return e;
                for (int i = 0; i < e.hierarchy.childCount; i++) stack.Push((e.hierarchy[i], d + 1));
            }
        }
        return null;
    }

    private static string Classes(VisualElement e)
    {
        try { var l = new Il2CppSystem.Collections.Generic.List<string>(e.GetClasses()); var parts = new List<string>(); for (int k = 0; k < l.Count; k++) parts.Add(l[k]); return string.Join(".", parts); }
        catch { return ""; }
    }
    private static int _noCols;

    // Columns already plated somewhere inside this tile (a cheap walk: stops at the first plate found).
    private static bool HasPlateBelow(VisualElement tile)
    {
        var stack = new Stack<(VisualElement, int)>();
        for (int i = 0; i < tile.hierarchy.childCount; i++) stack.Push((tile.hierarchy[i], 1));
        while (stack.Count > 0)
        {
            var (e, d) = stack.Pop();
            if (e == null || d > 11) continue;
            if (e.name == PlateName) { if (d > 1) return true; continue; }
            for (int i = 0; i < e.hierarchy.childCount; i++) stack.Push((e.hierarchy[i], d + 1));
        }
        return false;
    }

    private static bool HasPlate(VisualElement e)
    {
        var c = e.hierarchy.childCount > 0 ? e.hierarchy[0] : null;
        return c != null && c.name == PlateName;
    }

    private static void Plate(VisualElement e, float inset)
    {
        var p = new VisualElement { name = PlateName };
        p.pickingMode = PickingMode.Ignore;
        var s = p.style;
        s.position = Position.Absolute;
        s.left = inset; s.right = inset; s.top = inset; s.bottom = inset;
        s.backgroundColor = PlateFill;
        s.borderTopWidth = 1; s.borderBottomWidth = 1; s.borderLeftWidth = 1; s.borderRightWidth = 1;
        s.borderTopColor = PlateLine; s.borderBottomColor = PlateLine; s.borderLeftColor = PlateLine; s.borderRightColor = PlateLine;
        s.borderTopLeftRadius = 6; s.borderTopRightRadius = 6; s.borderBottomLeftRadius = 6; s.borderBottomRightRadius = 6;
        e.hierarchy.Insert(0, p);
    }

    // The attributes tile: the first element down that lays 3+ wide children side by side (the columns).
    private static void PlateColumns(VisualElement tile)
    {
        var stack = new Stack<(VisualElement, int)>();
        stack.Push((tile, 0));
        while (stack.Count > 0)
        {
            var (e, d) = stack.Pop();
            if (e == null || d > 10 || e.name == PlateName) continue;
            var cols = new List<VisualElement>();
            for (int i = 0; i < e.hierarchy.childCount; i++)
            {
                var c = e.hierarchy[i];
                if (c == null || c.name == PlateName || c.resolvedStyle.display == DisplayStyle.None) continue;
                var l = c.layout;
                if (!float.IsNaN(l.width) && l.width > 120 && l.height > 150) cols.Add(c);
            }
            if (cols.Count >= 3 && cols.Select(c => Mathf.Round(c.layout.x)).Distinct().Count() == cols.Count)
            {
                foreach (var c in cols)
                {
                    if (HasPlate(c) || VisibleBox(c, c.worldBound) != null) continue;
                    Plate(c, -5f);
                    c.style.overflow = Overflow.Visible;
                }
                if (_boxNotes++ < 6) Note($"hover: plated {cols.Count} attribute columns in #{e.name} ({string.Join(", ", cols.Select(c => "#" + c.name + " " + c.layout.width.ToString("0")))})");
                return;
            }
            for (int i = e.hierarchy.childCount - 1; i >= 0; i--) stack.Push((e.hierarchy[i], d + 1));
        }
        if (_noCols++ == 30) Note("hover: no attribute columns found in the big tile after 30 frames");
    }

    // Look's ask A1214-L03 (Nathan's 00:39 shot): the strip ran ~12 px past the tiles on each side and sat
    // a few px lower than the gap between tiles. Its outline now lines up with the outer edges of the
    // tiles FM drew (Found: the boxed tile elements) and its top gap equals the tiles' own row gutter.
    // Measured while the card is still hidden (veil), re-checked for a few frames, then left alone.
    private static void AlignStrip(Card c)
    {
        if (c.Aligned || c.Section == null || c.Section.panel == null || Found.Count < 4) return;
        if (c.AlignTries++ > 40) { c.Aligned = true; if (_notes < 30) Note("hover: strip alignment gave up (tiles not measurable)"); return; }
        var host = c.Section.hierarchy.parent;
        if (host == null) return;
        float minX = float.MaxValue, maxX = float.MinValue, bottom = float.MinValue, gutter = float.MaxValue;
        var rects = new List<Rect>();
        foreach (var kv in Found)
        {
            var e = Boxes.TryGetValue(kv.Key, out var bx) && bx != null ? bx : kv.Value;
            if (e == null || e.panel == null) continue;
            var r = e.worldBound;
            if (float.IsNaN(r.width) || r.width < 4 || r.height < 4) continue;
            rects.Add(r);
            minX = Mathf.Min(minX, r.xMin); maxX = Mathf.Max(maxX, r.xMax); bottom = Mathf.Max(bottom, r.yMax);
        }
        if (rects.Count < 4) return;
        foreach (var a in rects)
            foreach (var b in rects)
            {
                float g = b.yMin - a.yMax;
                bool overlapX = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin) > 4;
                if (overlapX && g > 0.5f && g < gutter) gutter = g;
            }
        if (gutter == float.MaxValue || gutter > 40) gutter = 6f;
        var hs = host.resolvedStyle;
        var hb = host.worldBound;
        float innerL = hb.xMin + hs.borderLeftWidth + hs.paddingLeft, innerR = hb.xMax - hs.borderRightWidth - hs.paddingRight;
        float ml = Mathf.Round((minX - innerL) * 10f) / 10f, mr = Mathf.Round((innerR - maxX) * 10f) / 10f;
        var ss = c.Section.resolvedStyle;
        float mt = Mathf.Round((ss.marginTop + (bottom + gutter) - c.Section.worldBound.yMin) * 10f) / 10f;
        if (ml < -2 || mr < -2 || ml > 60 || mr > 60 || mt < 0 || mt > 40) { if (c.AlignTries == 41 && _notes < 30) Note($"hover: strip alignment out of range (l {ml}, r {mr}, top {mt})"); return; }
        bool same = Mathf.Abs(ss.marginLeft - ml) < 0.6f && Mathf.Abs(ss.marginRight - mr) < 0.6f && Mathf.Abs(ss.marginTop - mt) < 0.6f;
        if (same)
        {
            c.Aligned = true;
            if (_notes < 12) Note($"hover: strip aligned to the tiles: margins l {ml:0.#} r {mr:0.#}, top gap {gutter:0.#} (tile gutter)");
            return;
        }
        c.Section.style.marginLeft = Mathf.Max(0, ml);
        c.Section.style.marginRight = Mathf.Max(0, mr);
        c.Section.style.marginTop = mt;
    }

    private static VisualElement Section(VisualElement host)
    {
        var s = new VisualElement { name = SectionName };
        s.style.marginTop = 6;
        s.style.paddingLeft = 14; s.style.paddingRight = 14; s.style.paddingTop = 8; s.style.paddingBottom = 10;
        s.style.backgroundColor = new Color(0.06f, 0.08f, 0.11f, 0.92f);
        s.style.borderTopWidth = 1; s.style.borderBottomWidth = 1; s.style.borderLeftWidth = 1; s.style.borderRightWidth = 1;
        s.style.borderTopColor = Line; s.style.borderBottomColor = Line; s.style.borderLeftColor = Line; s.style.borderRightColor = Line;
        s.style.borderTopLeftRadius = 6; s.style.borderTopRightRadius = 6;
        s.style.borderBottomLeftRadius = 6; s.style.borderBottomRightRadius = 6;
        s.pickingMode = PickingMode.Ignore;
        // Final height from the start, so filling it in later never resizes (and moves) the card.
        // 00:24: while the league read is still running, a one-line strip (no big empty box).
        s.style.height = League.Ready ? Reserved : 34f;
        s.style.flexShrink = 0;
        s.style.overflow = Overflow.Hidden;
        host.hierarchy.Add(s);
        return s;
    }

    private static void Build(Card c)
    {
        var s = c.Section;
        s.Clear();
        s.style.height = Reserved;
        Keep.Clear();
        var d = Fill(s, c.Values, Keep);
        if (_notes < 20) Note($"hover: built for {c.Name}: {d}, {c.Got}/{c.Asked} values");
    }

    // The data strip (header, pizza, two boxed measure columns) for one player's League.Fields values.
    // Used by the hover card and by the profile's Performance Data tile when FM has no report.
    // h = strip height (176 on the hover card). Returns a short description for the log.
    internal static string Fill(VisualElement s, float[] values, List<object> keep, float h = 176f)
    {
        var c = (Values: values, Got: 0, Asked: 0);
        int nm = League.Measures.Length;
        float pos = c.Values[nm], mins = c.Values[nm + 1];
        var t = float.IsNaN(pos) || float.IsInfinity(pos) ? null : League.For((int)pos);
        if (t == null) { Lbl(s, "No data template for this player's position.", 12, Muted); return "no template"; }
        int peers = League.Peers(t);
        var w = League.View(t);
        var score = League.Score(t, c.Values, w);

        // Header line: template, peers, minutes; score on the right.
        var head = Row(s);
        head.style.alignItems = Align.Center;
        head.style.marginBottom = 6;
        string lens = w != t ? $" · {w.Short} MEASURES" : "";
        var cap = Lbl(head, $"DATA · {t.Name.ToUpperInvariant()}{lens} · {peers} PEERS · {League.Scope.ToUpperInvariant()} · {(float.IsNaN(mins) || float.IsInfinity(mins) ? "-" : ((int)mins).ToString())} MIN", 11, Muted);
        cap.style.letterSpacing = 0.8f;
        cap.style.flexGrow = 1;
        if (score != null && mins >= League.MinMinutes)
        {
            Lbl(head, "DATA SCORE", 11, Muted).style.marginRight = 8;
            var sc = Lbl(head, score.Value.score.ToString(), 22, Band(score.Value.score), true);
        }
        else Lbl(head, mins < League.MinMinutes ? $"Under {League.MinMinutes} minutes: no score yet" : "No score", 12, Muted);

        // Rows of the template, in measure order.
        var rows = new List<(string Label, float V, int? P, int W)>();
        for (int i = 0; i < nm; i++)
        {
            if (w.W[i] == 0) continue;
            float v = c.Values[i];
            rows.Add((League.Measures[i].Label, v, float.IsInfinity(v) ? null : League.Pct(t, i, v), w.W[i]));
        }

        // A strip short enough to stay on screen under FM's card: pizza, then the measures in two bordered columns.
        var body = Row(s);
        body.style.alignItems = Align.FlexStart;
        body.style.height = h;
        float k = h / 176f;
        // below the hover card's 176 (a profile box fitted smaller, ProfileFill) the pizza shrinks but its canvas keeps
        // the card's 300 width, so the side labels keep their room
        float kw = Math.Max(k, 1f);
        var canvas = new VisualElement();
        canvas.style.width = 300 * kw; canvas.style.height = h; canvas.style.flexShrink = 0;
        body.Add(canvas);
        string peerText = $"{peers} {t.Name.ToLowerInvariant()} peers in {League.Scope} ({League.MinMinutes}+ min)";
        Pizza(canvas, rows.Select(r => (r.Label, r.P)).ToList(), new Vector2(150 * kw, h / 2f), 62 * k, keep, h > 190 ? 10.5f : 10f,
            i => PctTip(rows[i].Label + " / 90".Substring(rows[i].Label.EndsWith("%") || rows[i].Label == "Clean sheets" ? 5 : 0), rows[i].V, rows[i].P, peerText));

        int per = Math.Min(Math.Max(7, (int)((h - 22) / 21)), (rows.Count + 1) / 2);
        // A1214-D09 (Gate A2: GK profile, 4 measures in two half-empty columns): a short template gets ONE table
        // across the width, taller rows and a percentile bar in each row, so the strip is used edge to edge.
        bool few = rows.Count > 0 && rows.Count <= 6;
        float rowH = 21;
        if (few) { per = rows.Count; rowH = Mathf.Clamp((h - 24) / rows.Count, 21f, 34f); }
        for (int col = 0; col * per < rows.Count && col < 2; col++)
        {
            var table = new VisualElement();
            table.style.flexGrow = 1;
            table.style.flexBasis = 0;
            table.style.marginLeft = 12;
            table.style.borderTopWidth = 1; table.style.borderBottomWidth = 1; table.style.borderLeftWidth = 1; table.style.borderRightWidth = 1;
            table.style.borderTopColor = Line; table.style.borderBottomColor = Line; table.style.borderLeftColor = Line; table.style.borderRightColor = Line;
            table.style.borderTopLeftRadius = 5; table.style.borderTopRightRadius = 5; table.style.borderBottomLeftRadius = 5; table.style.borderBottomRightRadius = 5;
            table.style.overflow = Overflow.Hidden;
            table.style.backgroundColor = Hex(0x141B24);
            body.Add(table);
            var th = Row(table);
            th.style.height = 22; th.style.alignItems = Align.Center;
            th.style.paddingLeft = 10; th.style.paddingRight = 8;
            th.style.backgroundColor = Hex(0x1A222D);
            var h1 = Lbl(th, "MEASURE", 10.5f, Muted); h1.style.flexGrow = 1; h1.style.letterSpacing = 0.8f;
            var h2 = Lbl(th, "VALUE", 10.5f, Muted); h2.style.width = 50; h2.style.unityTextAlign = TextAnchor.MiddleRight; h2.style.marginRight = 8;
            var h3 = Lbl(th, "PCT", 10.5f, Muted); h3.style.width = 30; h3.style.unityTextAlign = TextAnchor.MiddleCenter;
            foreach (var r in rows.Skip(col * per).Take(per))
            {
                var tr = Row(table);
                tr.style.height = rowH;
                tr.style.alignItems = Align.Center;
                tr.style.paddingLeft = 10; tr.style.paddingRight = 8;
                tr.style.borderTopWidth = 1; tr.style.borderTopColor = Hex(0x222C38);
                var n = Lbl(tr, r.Label + " / 90".Substring(r.Label.EndsWith("%") || r.Label == "Clean sheets" ? 5 : 0), 12, Soft);
                n.style.flexGrow = 1;
                if (r.W >= 3) n.style.color = Text;
                if (few)
                {
                    // name, then the percentile bar filling the middle of the row
                    n.style.flexGrow = 0; n.style.width = 150; n.style.flexShrink = 0;
                    var track = new VisualElement();
                    track.style.flexGrow = 1; track.style.height = 6; track.style.marginLeft = 10; track.style.marginRight = 14;
                    track.style.backgroundColor = Hex(0x222C38);
                    track.style.borderTopLeftRadius = 3; track.style.borderTopRightRadius = 3; track.style.borderBottomLeftRadius = 3; track.style.borderBottomRightRadius = 3;
                    if (r.P != null)
                    {
                        var fill = new VisualElement();
                        fill.style.height = 6;
                        fill.style.width = Length.Percent(Mathf.Max(r.P.Value, 2));
                        fill.style.backgroundColor = Band(r.P.Value);
                        fill.style.borderTopLeftRadius = 3; fill.style.borderTopRightRadius = 3; fill.style.borderBottomLeftRadius = 3; fill.style.borderBottomRightRadius = 3;
                        track.Add(fill);
                    }
                    tr.Add(track);
                }
                var v = Lbl(tr, Num(r.V), 12, r.P == null ? Text : Band(r.P.Value), true);
                v.style.width = 50; v.style.unityTextAlign = TextAnchor.MiddleRight; v.style.marginRight = 8;
                var b = Lbl(tr, r.P?.ToString() ?? "-", 11, Deep, true);
                b.style.width = 30; b.style.height = 16; b.style.unityTextAlign = TextAnchor.MiddleCenter;
                b.style.backgroundColor = r.P == null ? Hex(0x3E4C5E) : Band(r.P.Value);
                b.style.borderTopLeftRadius = 3; b.style.borderTopRightRadius = 3; b.style.borderBottomLeftRadius = 3; b.style.borderBottomRightRadius = 3;
            }
        }
        return $"{t.Short}{(w != t ? " as " + w.Short : "")}, {peers} peers, score {score?.score.ToString() ?? "-"}, {rows.Count} measures";
    }

    private static string Num(float v) => float.IsNaN(v) || float.IsInfinity(v) ? "-" : Mathf.Abs(v) >= 100 ? v.ToString("0", CultureInfo.InvariantCulture)
        : Mathf.Abs(v) < 1 && v != 0 ? v.ToString("0.00", CultureInfo.InvariantCulture) : v.ToString("0.0", CultureInfo.InvariantCulture);

    internal static void Pizza(VisualElement canvas, List<(string Label, int? P)> slices, Vector2 c, float R, List<object> keep = null, float labelSize = 10f, Func<int, Tip.Info> tip = null)
    {
        int n = slices.Count;
        if (n == 0) return;
        tip ??= i => PctTip(slices[i].Label, null, slices[i].P, null);
        Tip.Add(canvas, (lp, rect) => { int i = Tip.PizzaSlice(lp, c, 8f, R, n); return i < 0 ? null : tip(i); });
        float step = 360f / n, r0 = 8f;
        var ps = slices.Select(x => x.P ?? 0).ToArray();
        Action<MeshGenerationContext> draw = ctx =>
        {
            try
            {
                var p = ctx.painter2D;
                for (int i = 0; i < n; i++)
                {
                    float a0 = -90 + i * step + 0.8f, a1 = -90 + (i + 1) * step - 0.8f;
                    Sector(p, c, r0, R, a0, a1, Track);
                    Sector(p, c, r0, r0 + (R - r0) * Mathf.Max(ps[i], 3) / 100f, a0, a1, Band(ps[i]));
                }
                p.strokeColor = new Color(1, 1, 1, 0.35f);
                p.lineWidth = 1;
                p.BeginPath();
                p.Arc(c, r0 + (R - r0) * 0.5f, Angle.Degrees(0), Angle.Degrees(360));
                p.Stroke();
                p.fillColor = Deep;
                p.BeginPath();
                p.Arc(c, r0, Angle.Degrees(0), Angle.Degrees(360));
                p.Fill();
            }
            catch { }
        };
        var d = DelegateSupport.ConvertDelegate<Il2CppSystem.Action<MeshGenerationContext>>(draw);
        keep ??= Keep;
        keep.Add(draw); keep.Add(d);
        canvas.generateVisualContent = d;
        canvas.MarkDirtyRepaint();

        // 0.7.59 (Nathan 19:56: "Pass %" ran into "Passes"): labels placed by PizzaLabels, which keeps them apart,
        // off the pizza and inside the canvas.
        var mids = new float[n]; var sizes = new Vector2[n];
        for (int i = 0; i < n; i++)
        {
            mids[i] = (-90 + (i + 0.5f) * step) * Mathf.Deg2Rad;
            sizes[i] = new Vector2(PizzaLabels.TextW(slices[i].Label, labelSize), labelSize * 1.3f);
        }
        float cw = canvas.style.width.value.value, chh = canvas.style.height.value.value;
        var rects = PizzaLabels.Place(c, R, 8f, mids, sizes, new Rect(0, 0, cw > 0 ? cw : c.x * 2, chh > 0 ? chh : c.y * 2));
        for (int i = 0; i < n; i++)
        {
            float cs = Mathf.Cos(mids[i]);
            var l = Lbl(canvas, slices[i].Label, labelSize, Soft);
            l.style.position = Position.Absolute;
            l.style.left = rects[i].x; l.style.top = rects[i].y;
            l.style.width = rects[i].width; l.style.height = rects[i].height;
            l.style.whiteSpace = WhiteSpace.NoWrap;
            l.style.unityTextAlign = cs > 0.3f ? TextAnchor.MiddleLeft : cs < -0.3f ? TextAnchor.MiddleRight : TextAnchor.MiddleCenter;
        }
    }

    // Hover tip for a percentile slice: the measure, the player's value, his percentile among the peers.
    internal static Tip.Info PctTip(string label, float? value, int? p, string peers)
    {
        var info = new Tip.Info { Title = label, Accent = p == null ? Hex(0x3E4C5E) : Band(p.Value) };
        var col = p == null ? Text : Band(p.Value);
        if (value.HasValue) info.Row("Value", float.IsNaN(value.Value) || float.IsInfinity(value.Value) ? "-" : Num(value.Value), col);
        info.Row("Percentile", p == null ? "-" : Tip.Ord(p.Value) + " percentile", col);
        if (!string.IsNullOrEmpty(peers)) info.Note = "Against " + peers;
        return info;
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

    private static VisualElement Row(VisualElement parent)
    {
        var r = new VisualElement();
        r.style.flexDirection = FlexDirection.Row;
        r.pickingMode = PickingMode.Ignore;
        parent.Add(r);
        return r;
    }

    private static Label Lbl(VisualElement parent, string text, float size, Color col, bool bold = false)
    {
        var l = new Label(text ?? "");
        l.style.fontSize = size;
        l.style.color = col;
        l.style.marginLeft = 0; l.style.marginRight = 0; l.style.marginTop = 0; l.style.marginBottom = 0;
        l.style.paddingLeft = 0; l.style.paddingRight = 0; l.style.paddingTop = 0; l.style.paddingBottom = 0;
        if (bold) l.style.unityFontStyleAndWeight = FontStyle.Bold;
        l.pickingMode = PickingMode.Ignore;
        parent.Add(l);
        return l;
    }

    private static void Note(string s)
    {
        if (_notes++ < 24) Out.Line(s);   // 0.7.62: 24 (was 60; log budget)
    }
}
