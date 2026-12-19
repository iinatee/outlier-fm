using System;
using System.Collections.Generic;
using FM.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// Player profile, Performance Data tile: Nathan wants tables on the screens and graphs only in
// hover cards (13 Dec). The tile's spider chart (marked .olr-perf-chart by the skin) is shown
// as a table of FM's own figures instead: measure, value, the comparison average, and whether
// that is better or worse. FM's radar, points and labels in that chart are hidden.
internal static class PerfTable
{
    private const string Cls = "olr-perf-chart";
    private const string TableName = "olr-perf-table";
    private static readonly Dictionary<IntPtr, int> Sigs = new();
    private static int _notes;

    private static Color Hex(uint rgb, float a = 1f) => new(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, a);
    private static readonly Color Text = Hex(0xE3E8EE), Soft = Hex(0xA9B3C0), Muted = Hex(0x8A95A5), Line = Hex(0x222C38), Head = Hex(0x1A222D);
    private static readonly Color Blue = Hex(0x3B9BE8), Orange = Hex(0xE07B39), Even = Hex(0x8A95A5);

    // The profile's attribute radar (in the skin's .olr-pf-radar slot) becomes a 2 x 4 table too.
    private const string RadarCls = "olr-pf-radar";
    private static readonly Held<bool> Radar = new(120f, 500);   // 0.7.78: holds each chart (Held.cs)

    public static bool Is(FMSpiderChart ch)
    {
        // The profile's attribute-group radar (.olr-pf-radar) was a 2 x 4 table here until 13 Dec 19:54, when
        // Nathan asked for it as a chart: it is left to Charts, which draws it as an attribute pizza.
        try { return ch.ClassListContains(Cls); } catch { return false; }
    }

    private static bool IsRadar(FMSpiderChart ch)
    {
        float now = UnityEngine.Time.realtimeSinceStartup;
        if (Radar.TryGet(ch.Pointer, now, out var r)) return r;
        r = false;
        var e = ch.hierarchy.parent;
        for (int i = 0; i < 6 && e != null; i++, e = e.hierarchy.parent)
            if (e.ClassListContains(RadarCls)) { r = true; break; }
        Radar.Set(ch.Pointer, ch, r, now);
        return r;
    }

    private static Color Attr(float v)
    {
        int n = Mathf.RoundToInt(v);
        return n >= 20 ? Hex(0xFFD60A) : n >= 16 ? Hex(0xF2D878) : n >= 14 ? Hex(0x4ED67E) : n >= 12 ? Hex(0x7AEECA)
             : n >= 10 ? Hex(0x3CC4F5) : n >= 8 ? Hex(0x288CFF) : n >= 5 ? Hex(0x8478E0) : Hex(0x7A85A3);
    }

    private static void ApplyRadar(FMSpiderChart ch)
    {
        var dps = ch.m_dataSeriesList?.Count > 0 ? ch.m_dataSeriesList[0]?.DataPoints : null;
        if (dps == null || dps.Count == 0) return;
        var hc = new HashCode();
        for (int i = 0; i < dps.Count; i++) hc.Add(dps[i].StatValue);
        int sig = hc.ToHashCode();
        var table = Host(ch, sig);
        if (table == null) return;
        table.style.flexDirection = FlexDirection.Row;
        int per = (dps.Count + 1) / 2;
        for (int c = 0; c < 2; c++)
        {
            var col = new VisualElement();
            col.style.flexGrow = 1;
            col.style.flexBasis = 0;
            if (c == 1) { col.style.borderLeftWidth = 1; col.style.borderLeftColor = Line; }
            col.pickingMode = PickingMode.Ignore;
            table.Add(col);
            for (int i = c * per; i < Mathf.Min(dps.Count, (c + 1) * per); i++)
            {
                var d = dps[i];
                float v = d.StatValue;
                var r = Row(col, false);
                r.style.maxHeight = 50;
                Cell(r, Fm.Text(d.LongLabel ?? d.Label ?? ""), 13.5f, Soft, 0, TextAnchor.MiddleLeft, false);
                var val = Cell(r, Mathf.Abs(v - Mathf.Round(v)) < 0.05f ? Mathf.Round(v).ToString("0") : v.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture), 15, Attr(v), 56, TextAnchor.MiddleRight, false);
                val.style.unityFontStyleAndWeight = FontStyle.Bold;
            }
        }
        if (_notes++ < 6) Out.Line($"perftable: profile attribute radar shown as a 2 x {per} table, chart {ch.contentRect}");
    }

    // The overlay inside the chart, emptied for a rebuild; null when the data has not changed.
    private static VisualElement Host(FMSpiderChart ch, int sig)
    {
        VisualElement table = null;
        for (int i = 0; i < ch.hierarchy.childCount; i++)
            if (ch.hierarchy[i]?.name == TableName) { table = ch.hierarchy[i]; break; }
        if (table != null && Sigs.TryGetValue(ch.Pointer, out var old) && old == sig) return null;
        if (Sigs.Count > 200) Sigs.Clear();
        Sigs[ch.Pointer] = sig;
        if (table == null)
        {
            table = new VisualElement { name = TableName };
            table.style.position = Position.Absolute;
            table.style.left = 0; table.style.top = 0; table.style.right = 0; table.style.bottom = StyleKeyword.Auto;   // sized by its rows, never squeezed
            table.pickingMode = PickingMode.Ignore;
            // Boxed off inside FM's tile (Nathan 14:55), nothing touching the border.
            table.style.borderTopWidth = 1; table.style.borderBottomWidth = 1; table.style.borderLeftWidth = 1; table.style.borderRightWidth = 1;
            var bc = Hex(0x2B3644);
            table.style.borderTopColor = bc; table.style.borderBottomColor = bc; table.style.borderLeftColor = bc; table.style.borderRightColor = bc;
            table.style.borderTopLeftRadius = 6; table.style.borderTopRightRadius = 6; table.style.borderBottomLeftRadius = 6; table.style.borderBottomRightRadius = 6;
            table.style.overflow = Overflow.Hidden;
            table.style.backgroundColor = Hex(0x141B24);
            ch.hierarchy.Add(table);
            if (!IsRadar(ch)) Inset(ch);
        }
        table.Clear();
        HideLabels(ch);
        return table;
    }

    // Performance Data tile: FM's row (title + chart | verdict) sits ~2 px from the tile's left edge and
    // runs to its bottom. Pad the row so the title and our box sit 12 px in (Nathan 14:55: nothing touches
    // an outline). The row is the parent of the chart's #Graph column.
    private static void Inset(FMSpiderChart ch)
    {
        var e = ch.hierarchy.parent;
        for (int i = 0; i < 4 && e != null && e.name != "Graph"; i++) e = e.hierarchy.parent;
        var row = e?.name == "Graph" ? e.hierarchy.parent : null;
        if (row == null) { if (_notes++ < 6) Out.Line("perftable: Performance Data row not found for insets"); return; }
        row.style.paddingLeft = 12; row.style.paddingRight = 12; row.style.paddingBottom = 16;
        ProfileFill.Takeover(row);
    }

    public static void HideLabels(FMSpiderChart ch)
    {
        var labels = ch.m_chartLabels;
        if (labels == null) return;
        for (int i = 0; i < labels.Count; i++)
        {
            var el = labels[i]?.m_element;
            if (el != null && el.style.visibility != Visibility.Hidden) el.style.visibility = Visibility.Hidden;
        }
    }

    // FM calls our chart hook while it repaints, and the hierarchy must not change then:
    // the table is built from the plugin's Update instead.
    private static readonly Dictionary<IntPtr, FMSpiderChart> Pending = new();
    public static void Queue(FMSpiderChart ch) => Pending[ch.Pointer] = ch;

    public static void Tick()
    {
        Radar.Sweep(UnityEngine.Time.realtimeSinceStartup);   // 0.7.78: profile charts let go by time
        PlacePizzas();
        if (Pending.Count == 0) return;
        var list = new List<FMSpiderChart>(Pending.Values);
        Pending.Clear();
        foreach (var ch in list)
        {
            try { if (ch != null && ch.panel != null) Apply(ch); }
            catch (Exception e) { if (_notes++ < 12) Out.Line("perftable: " + e.Message); }
        }
    }

    private static void Apply(FMSpiderChart ch)
    {
        Census.Seen(ch);
        if (IsRadar(ch)) { ApplyRadar(ch); return; }
        var stats = KeyFindings.Stats(ch);
        if (stats == null || stats.Count == 0) return;
        var hc = new HashCode();
        foreach (var s in stats) { hc.Add(s.Subj); hc.Add(s.Comp); }
        int sig = hc.ToHashCode();

        var table = Host(ch, sig);
        if (table == null) return;

        var head = Row(table, true);
        Cell(head, "MEASURE", 11, Muted, 0, TextAnchor.MiddleLeft, true);
        Cell(head, "VALUE", 11, Muted, 72, TextAnchor.MiddleRight, true);
        Cell(head, "AVERAGE", 11, Muted, 82, TextAnchor.MiddleRight, true);
        Cell(head, "", 11, Muted, 34, TextAnchor.MiddleCenter, true);
        foreach (var s in stats)
        {
            var r = Row(table, false);
            Cell(r, KeyFindings.Nice(s), 13, Soft, 0, TextAnchor.MiddleLeft, false);
            Cell(r, KeyFindings.Num(s.Subj), 13.5f, Text, 72, TextAnchor.MiddleRight, false).style.unityFontStyleAndWeight = FontStyle.Bold;
            Cell(r, s.OwnAvg ? "\u2013" : KeyFindings.Num(s.Comp), 13, Muted, 82, TextAnchor.MiddleRight, false);   // 0.7.84: FM gave no average
            var c = new VisualElement();
            c.style.width = 34;
            c.style.alignItems = Align.Center;
            c.style.justifyContent = Justify.Center;
            r.Add(c);
            float d = s.T - s.TC;
            var dot = new VisualElement();
            dot.style.width = 8; dot.style.height = 8;
            dot.style.borderTopLeftRadius = 4; dot.style.borderTopRightRadius = 4; dot.style.borderBottomLeftRadius = 4; dot.style.borderBottomRightRadius = 4;
            dot.style.backgroundColor = Mathf.Abs(d) < 0.02f ? Even : d > 0 ? Blue : Orange;
            if (!s.OwnAvg) c.Add(dot);   // above or below an average FM gave (none: no dot)
        }
        if (_notes++ < 6) Out.Line($"perftable: profile Performance Data shown as a table, {stats.Count} rows, chart {ch.contentRect}");
        AttachPizza(ch, stats);
    }

    // ---- Overview pizza (Nathan 13 Dec 05:24: "I want a pie/pizza on the player overview") ----------
    // Drawn in the tile's empty space under FM's verdict text, beside the table. Same figures as the
    // table: each slice runs from the lowest to the highest in FM's comparison range, white arc = average.
    private const string PizzaName = "olr-perf-pizza";

    private sealed class Pz
    {
        public FMSpiderChart Ch;
        public VisualElement Tile, Box, Text;
        public List<KeyFindings.Stat> Stats;
        public Rect Last;
        public bool Tight;
        public int TightRows = -1;
        public readonly List<object> Keep = new();
    }

    private static readonly Dictionary<IntPtr, Pz> Pizzas = new();
    private static float _placeAt;

    private static void AttachPizza(FMSpiderChart ch, List<KeyFindings.Stat> stats)
    {
        if (stats.Count < 3) return;
        VisualElement tile = null;
        var a = ch.hierarchy.parent;
        for (int i = 0; i < 16 && a != null; i++, a = a.hierarchy.parent)
            if (a.name == "layout-tile-base-container") { tile = a; break; }
        if (tile == null)
        {
            if (_notes++ < 12)
            {
                var sb = new System.Text.StringBuilder("perftable: no tile above the chart; ancestors:");
                a = ch.hierarchy.parent;
                for (int i = 0; i < 10 && a != null; i++, a = a.hierarchy.parent) sb.Append(" #").Append(a.name).Append('(').Append(a.GetType().Name).Append(')');
                Out.Line(sb.ToString());
            }
            return;
        }
        if (!Pizzas.TryGetValue(ch.Pointer, out var pz)) { pz = new Pz { Ch = ch }; Pizzas[ch.Pointer] = pz; }
        pz.Tile = tile;
        pz.Stats = stats;
        pz.Last = default;
        pz.TightRows = -1;
        pz.Text = null;
        if (pz.Box == null || pz.Box.hierarchy.parent == null || pz.Box.hierarchy.parent.Pointer != tile.Pointer)
        {
            pz.Box?.RemoveFromHierarchy();
            pz.Box = new VisualElement { name = PizzaName };
            pz.Box.style.position = Position.Absolute;
            pz.Box.style.display = DisplayStyle.None;
            pz.Box.pickingMode = PickingMode.Ignore;
            tile.hierarchy.Add(pz.Box);
        }
        _placeAt = 0;
    }

    // FM's verdict text in the same tile, to the right of the chart.
    private static VisualElement FindText(VisualElement tile, Rect chart)
    {
        VisualElement best = null;
        var stack = new Stack<(VisualElement, int)>();
        stack.Push((tile, 0));
        while (stack.Count > 0)
        {
            var (e, d) = stack.Pop();
            if (e == null || d > 30 || e.name == PizzaName || e.name == TableName) continue;
            if (e.resolvedStyle.display == DisplayStyle.None) continue;
            if (e.name == "text")
            {
                var t = e.TryCast<TextElement>();
                var wb = e.worldBound;
                if (t != null && !string.IsNullOrEmpty(t.text) && wb.xMin >= chart.xMax - 2 && wb.width > 100) best = e;
            }
            for (int i = 0; i < e.hierarchy.childCount; i++) stack.Push((e.hierarchy[i], d + 1));
        }
        return best;
    }

    private static void PlacePizzas()
    {
        if (Pizzas.Count == 0) return;
        float now = Time.unscaledTime;
        if (now < _placeAt) return;
        _placeAt = now + 0.25f;
        List<IntPtr> dead = null;
        foreach (var kv in Pizzas)
        {
            var pz = kv.Value;
            try
            {
                if (pz.Ch == null || pz.Ch.panel == null || pz.Tile == null || pz.Tile.panel == null) { (dead ??= new()).Add(kv.Key); continue; }
                Place(pz);
            }
            catch (Exception e) { if (_notes++ < 12) Out.Line("perftable: pizza: " + e.Message); (dead ??= new()).Add(kv.Key); }
        }
        if (dead != null) foreach (var k in dead) { if (Pizzas.TryGetValue(k, out var pz)) { try { pz.Box?.RemoveFromHierarchy(); } catch { } } Pizzas.Remove(k); }
    }

    private static void Place(Pz pz)
    {
        var chart = pz.Ch.worldBound;
        var tile = pz.Tile.worldBound;
        if (float.IsNaN(chart.width) || chart.width < 50 || float.IsNaN(tile.width)) return;
        // 00:10 "Bugged": the old pizza (absolute in the tile) and table were drawn over Outlier's data view.
        // When the data view owns this tile, both stay hidden.
        if (ProfileFill.Owns(pz.Ch))
        {
            if (pz.Box != null && pz.Box.style.display.value != DisplayStyle.None) { pz.Box.style.display = DisplayStyle.None; if (_notes++ < 12) Out.Line("perftable: old pizza and table hidden under Outlier's data view"); }
            for (int i = 0; i < pz.Ch.hierarchy.childCount; i++)
                if (pz.Ch.hierarchy[i]?.name == TableName && pz.Ch.hierarchy[i].style.display.value != DisplayStyle.None) pz.Ch.hierarchy[i].style.display = DisplayStyle.None;
            pz.Last = default;
            return;
        }
        if (pz.Text == null || pz.Text.panel == null) pz.Text = FindText(pz.Tile, chart);
        // Nathan 13 Dec 22:52 "Needs to not be cutoff": the tile can run past what the page can show (its
        // frame or the page's scroll range ends first), which cut the table's last row and the pizza's lower
        // labels. Both now fit above the lowest point the page can show, even at full scroll.
        // 23:24 "the performance data is squashed when scrolled to the top": lifting the table to the
        // visible bottom squeezed its rows whenever the page was measured at another scroll. The table now
        // keeps its full height at any scroll; the tile's height is the layout's job (rework thread).
        float bottom = tile.yMax - 14f;
        FitTable(pz);
        float x0, y0, w;
        if (pz.Text != null)
        {
            var tb = pz.Text.worldBound;
            x0 = tb.xMin; y0 = tb.yMax + 4; w = Mathf.Min(tb.width, tile.xMax - 16 - tb.xMin);
        }
        else
        {
            x0 = chart.xMax + 24; y0 = chart.yMin + chart.height * 0.38f; w = tile.xMax - 20 - x0;
        }
        float h = bottom - y0;
        var r = new Rect(x0 - tile.xMin, y0 - tile.yMin, w, h);
        if (Mathf.Abs(r.x - pz.Last.x) < 1 && Mathf.Abs(r.y - pz.Last.y) < 1 && Mathf.Abs(r.width - pz.Last.width) < 1 && Mathf.Abs(r.height - pz.Last.height) < 1) return;
        pz.Last = r;
        var box = pz.Box;
        const float labelW = 92f;
        float R = Mathf.Min(h / 2f - 24f, (w - 2f * labelW - 16f) / 2f);
        if (R < 42f)
        {
            box.style.display = DisplayStyle.None;
            if (_notes++ < 12) Out.Line($"perftable: no room for the Overview pizza ({w:0} x {h:0} under the verdict)");
            return;
        }
        box.style.left = r.x; box.style.top = r.y; box.style.width = r.width; box.style.height = r.height;
        box.style.display = DisplayStyle.Flex;
        box.Clear();
        pz.Keep.Clear();
        // 0.7.84 (second review): a player's figures, so the tip's first row is "Value" (it named our club) and its note
        // says the score is on FM's own chart range
        KeyFindings.PizzaWithLabels(box, pz.Stats, new Vector2(w / 2f, h / 2f), R, labelW, 0, 10.5f, 0, pz.Keep, who: "Value");
        if (_notes++ < 12) Out.Line($"perftable: Overview pizza {pz.Stats.Count} slices, R {R:0}, at {r} in the tile (verdict text {(pz.Text != null ? "found" : "not found")})");
    }

    // The lowest screen y the tile can ever show: its clipping frames, and for a scroll view the viewport's
    // bottom once scrolled all the way down.
    private static float ClipBottom(VisualElement tile)
    {
        float lim = float.MaxValue;
        var a = tile.hierarchy.parent;
        for (int i = 0; i < 24 && a != null; i++, a = a.hierarchy.parent)
        {
            var sv = a.TryCast<ScrollView>();
            if (sv != null)
            {
                var vp = sv.contentViewport;
                var vb = vp.worldBound;
                float k = vp.layout.height > 1 ? vb.height / vp.layout.height : 1f;
                float more = 0;
                try { if (sv.verticalScroller != null && sv.verticalScroller.resolvedStyle.display != DisplayStyle.None) more = Mathf.Max(0, sv.verticalScroller.highValue - sv.scrollOffset.y) * k; } catch { }
                lim = Mathf.Min(lim, vb.yMax + more);
                continue;
            }
            if (a.ShouldClip())
            {
                var b = a.worldBound;
                if (!float.IsNaN(b.yMax) && b.height > 40) lim = Mathf.Min(lim, b.yMax);
            }
        }
        return lim;
    }

    // Undo any lift an earlier pass left on the table; rows keep their natural height.
    private static void FitTable(Pz pz)
    {
        VisualElement table = null;
        for (int i = 0; i < pz.Ch.hierarchy.childCount; i++)
            if (pz.Ch.hierarchy[i]?.name == TableName) { table = pz.Ch.hierarchy[i]; break; }
        if (table == null) return;
        if (table.style.bottom.keyword != StyleKeyword.Auto) table.style.bottom = StyleKeyword.Auto;
    }

    private static VisualElement Row(VisualElement table, bool header)
    {
        var r = new VisualElement();
        r.style.flexDirection = FlexDirection.Row;
        r.style.alignItems = Align.Stretch;
        r.style.flexGrow = 0;
        r.style.height = header ? 24 : 26;
        r.style.flexShrink = 0;
        r.style.minHeight = header ? 24 : 22;
        r.style.borderBottomWidth = 1;
        r.style.borderBottomColor = Line;
        if (header) r.style.backgroundColor = Head;
        r.pickingMode = PickingMode.Ignore;
        table.Add(r);
        return r;
    }

    private static Label Cell(VisualElement row, string text, float size, Color col, float width, TextAnchor align, bool header)
    {
        var l = new Label(text ?? "");
        l.style.fontSize = size;
        l.style.color = col;
        l.style.unityTextAlign = align;
        l.style.marginLeft = 0; l.style.marginRight = 0; l.style.marginTop = 0; l.style.marginBottom = 0;
        l.style.paddingLeft = 10; l.style.paddingRight = 10; l.style.paddingTop = 0; l.style.paddingBottom = 0;
        if (width > 0) { l.style.width = width; l.style.flexShrink = 0; } else l.style.flexGrow = 1;
        if (header) l.style.letterSpacing = 0.6f;
        l.pickingMode = PickingMode.Ignore;
        row.Add(l);
        return l;
    }
}
