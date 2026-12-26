using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using FM.UI;
using HarmonyLib;
using SI.Bindable.Reference.Core;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// Outlier's own charts. Every FM spider chart (Data Hub tiles, Key Findings,
// player performance data, attribute radars, coach reports) is drawn as an
// Outlier pizza instead of FM's radar. There is no route back to FM's radar:
// a chart only stays FM's if the plugin cannot read any data points at all.
//
// The pizza is drawn inside FM's chart element, after FM's own drawing, over a
// solid disc that covers FM's radar completely. FM's text labels are kept,
// one per slice. Everything is computed from values on hand while drawing; no
// bindings, nothing pending, nothing that can time out.
//
// Analysis charts (mock-up v2): slice length = the stat's place in its range,
// blue when better than the comparison, orange when worse, white arc at the
// comparison. Where FM's data point carries subject/comparison/min/max, those
// are used. Otherwise FM's own normalised value gives the length and FM's own
// graded label colour (the green/orange it paints the number in) gives
// better/worse.
//
// Attribute charts (max 20): slice length = value / 20, coloured with Nathan's
// attribute scale.
internal static class Charts
{
    private enum Kind { Analysis, Attribute }

    private sealed class Chart
    {
        public int Sig;
        public int N;
        public Kind Kind;
        public float[] Len;
        public float[] Avg; // NaN = no comparison arc
        public Color[] Fill;
        public string[] Src;
        public bool Logged;
        public bool Muted;        // FM's radar colours cleared (once per chart, not every repaint)
        public bool PointsHidden; // FM's point markers hidden (PointsPostfix re-hides after FM re-lays them out)
    }

    private sealed class Orient
    {
        public int Sx = 1, Sy = 1;
        public bool Known;
    }

    private static readonly Dictionary<IntPtr, Chart> Seen = new();
    private static readonly Dictionary<IntPtr, Orient> Orients = new();
    private static int _logged, _notes, _orientNotes;

    private static Color Hex(uint rgb, float a = 1f) => KeyFindings.Hex(rgb, a);

    private static Color Disc => Hex(Olr.Well);     // centre hub + gaps (--olr-deep)
    private static Color Even => Hex(Olr.Mute);     // FM grades it neither better nor worse
    private static readonly Color AvgArc = new(1f, 1f, 1f, 0.9f);

    // Data Hub colours = the percentile bands of the hover card and data panels (Nathan 13 Dec 19:54:
    // "I want these colours used for the data hub"), on the stat's place between the
    // league's lowest and highest (FM's min/max for the chart). 0.10.0: from Scale, red to green, changeable in game.
    internal static Color BandTop => Hex(Scale.Top);
    internal static Color BandGood => Hex(Scale.Good);
    internal static Color BandMid => Hex(Scale.Mid);
    internal static Color BandLow => Hex(Scale.Low);
    internal static Color Band(float t) => Hex(Scale.Band(t));

    private static Color AttrColour(float v) => Hex(Scale.Attr(v));

    public static void Install(Harmony h)
    {
        h.Patch(AccessTools.Method(typeof(FMSpiderChart), nameof(FMSpiderChart.DrawContent)),
            prefix: new HarmonyMethod(typeof(Charts), nameof(DrawPrefix)),
            postfix: new HarmonyMethod(typeof(Charts), nameof(DrawPostfix)));
        h.Patch(AccessTools.Method(typeof(FMSpiderChart), nameof(FMSpiderChart.ChangeVisibilityAndLocationChartPointsAndLabel)),
            postfix: new HarmonyMethod(typeof(Charts), nameof(PointsPostfix)));
        // 0.7.54 (Nathan 18:18 "bugged when initially loading and then the colours switch"): colour the numbers in the
        // same call where FM creates or refills its labels, so FM's grade colours never reach a frame.
        h.Patch(AccessTools.Method(typeof(FMSpiderChart), nameof(FMSpiderChart.CreateOrUpdateChartPointAndLabelVisualElements)),
            postfix: new HarmonyMethod(typeof(Charts), nameof(LabelsPostfix)));
        Out.Line("charts: Outlier pizzas installed on every FM spider chart");
    }

    // Returns false to stop FM drawing its radar at all: used where the chart is shown as a table,
    // so no FM geometry (polygon, axis lines) is left under or over the table.
    private static bool DrawPrefix(FMSpiderChart __instance)
    {
        long t0 = Perf.Now();
        bool fmDraws = true;
        try
        {
            // 0.7.63: a Data Hub analytics pizza Outlier draws (or is about to): nothing of FM's, nothing of ours here
            if (!Projection.SpiderMayDraw(__instance)) { Perf.Chart(t0); return false; }
            KeyFindings.Notice(__instance);
            var c = Build(__instance);
            if (c != null && !c.Muted) { Mute(__instance); c.Muted = true; }
            if (c != null && PerfTable.Is(__instance)) fmDraws = false;
        }
        catch (Exception e) { Note("charts: could not read chart, FM's radar stays for it: " + e.Message); }
        Perf.Chart(t0);
        return fmDraws;
    }

    private static void DrawPostfix(FMSpiderChart __instance, MeshGenerationContext context)
    {
        long t0 = Perf.Now();
        try
        {
            if (!Seen.TryGetValue(__instance.Pointer, out var c)) return;
            if (Projection.Owns(__instance)) return;   // 0.7.63: hidden, Outlier's own plot draws it
            if (!c.PointsHidden) { HidePoints(__instance); c.PointsHidden = true; }
            if (PerfTable.Is(__instance)) { PerfTable.Queue(__instance); return; }
            Draw(__instance, context, c);
            if (!Lit.ContainsKey(__instance.Pointer)) Unlit[__instance.Pointer] = __instance;      // Tick has the rest: nothing may be added or taken out here
            Log(__instance, c);
            // No hover tip here: FM's labels already print each value (Nathan 13 Dec 20:24: hover only
            // where a value isn't shown, never both). SpiderTip is kept for charts drawn without values.
        }
        catch (Exception e) { Note("charts: draw failed: " + e.Message); }
        finally { Perf.Chart(t0); }
    }

    // FM has placed its labels: check which way its axes point against where the
    // labels actually are, so each slice sits under its own label.
    private static void PointsPostfix(FMSpiderChart __instance)
    {
        try
        {
            if (!Seen.ContainsKey(__instance.Pointer)) return;
            HidePoints(__instance);
            if (PerfTable.Is(__instance)) { PerfTable.HideLabels(__instance); return; }
            // 0.7.52 (Nathan 17:58 "Colours are wrong"): attribute pizzas too, so each number takes its wedge's colour.
            Live[__instance.Pointer] = __instance;
            ColourNow(__instance);
            Hold(__instance, true);
            var o = Orients.TryGetValue(__instance.Pointer, out var known) ? known : null;
            if (o != null && o.Known) return;
            var fresh = Measure(__instance);
            if (fresh == null) return;
            Orients[__instance.Pointer] = fresh;
            if (_orientNotes++ < 6) Out.Line($"charts: label check says FM's axes point x{fresh.Sx} y{fresh.Sy} in drawing space");
            if (fresh.Sx != 1 || fresh.Sy != 1) __instance.MarkDirtyRepaint();
        }
        catch { }
    }

    // FM paints each label's number in its own grade colours (lime, green, orange, red). The number keeps FM's grade in the
    // scale's bands: better = good, worse = low, slightly either way = the steps between, level = text white. The number
    // element is found once by its graded (saturated) colour and remembered, because after the first tint its colour is ours.
    private static readonly HashSet<IntPtr> ValueTexts = new();
    private static Color TintLevel => Hex(Olr.Text);

    private static Color Tint(Color32 g)
    {
        int own = Scale.GradeOf(g.r, g.g, g.b);
        if (own >= 0) return own == 0 ? BandLow : own == 1 ? BandMid : BandGood;
        Color.RGBToHSV(g, out float h, out float sat, out float v);
        if (sat < 0.2f || v < 0.2f) return TintLevel;
        float deg = h * 360f;
        if (deg >= 90f && deg <= 200f) return BandGood;
        if (deg >= 50f && deg < 90f) return Hex(Scale.SlightlyGood);
        if (deg >= 22f && deg < 50f) return Hex(Scale.SlightlyLow);
        if (deg < 22f || deg >= 300f) return BandLow;
        return TintLevel;
    }

    // FM colours the number through a style setter bound to the point's colour, after its labels are
    // placed, so the tint runs from Update (every 0.5 s) on the analysis charts on screen, on the label's
    // #Value text itself (an inline colour on the text beats the colour it inherits).
    private static readonly Dictionary<IntPtr, FMSpiderChart> Live = new();
    private static float _tintAt;
    private static int _tintNotes, _lateNotes, _fitCursor;
    private static readonly Dictionary<IntPtr, VisualElement> ValueEls = new(); // label -> its #Value text (found once)

    // FM created or refilled the labels (first show, player switch, picker): build our slice colours from the data
    // on hand and colour the numbers in the same frame.
    private static void LabelsPostfix(FMSpiderChart __instance)
    {
        long t0 = Perf.Now();
        try
        {
            Projection.Spider(__instance);
            Expand.SpiderData(__instance);   // 0.7.83: new numbers for the Data Hub view's related measures
            if (Build(__instance) == null) return;
            Live[__instance.Pointer] = __instance;
            ColourNow(__instance);
            Hold(__instance);
        }
        catch { }
        finally { Perf.Chart(t0); }
    }

    // 0.7.56 (stutter): the every-frame colour check runs only for 1.5 s after FM (re)fills a chart's labels,
    // which is when FM sets its own colours; after that charts are checked with the 0.5 s pass.
    private static readonly Dictionary<IntPtr, float> HotUntil = new();

    private static void ColourNow(FMSpiderChart ch)
    {
        if (HotUntil.Count > 400) HotUntil.Clear();
        HotUntil[ch.Pointer] = Time.realtimeSinceStartup + 1.5f;
        try { Colour(ch); } catch { }
    }

    public static void Tick(float now)
    {
        if (Unlit.Count > 0 || Lit.Count > 0) LightTick(now);
        if (Live.Count == 0) return;
        // Every frame: colours only (a cheap compare per label), so a colour FM re-applies is replaced next frame.
        // Every 0.5 s: label fitting on analysis charts.
        bool fit = now >= _tintAt;
        if (fit) _tintAt = now + 0.5f;
        List<IntPtr> dead = null;
        // 0.7.59 (B54 charttint 8.1 ms): label fitting is spread, at most 3 charts per 0.5 s pass (round robin), plus
        // charts FM has just refilled; charts Outlier draws whole (Projection) are skipped.
        int idx = 0, fits = 0, soon = 0, count = Live.Count;
        if (fit) _fitCursor = count == 0 ? 0 : (_fitCursor + 3) % count;
        foreach (var kv in Live)
        {
            int my = idx++;
            try
            {
                if (kv.Value.panel == null) { (dead ??= new()).Add(kv.Key); continue; }
                if (Projection.Owns(kv.Value)) continue;
                bool hot = HotUntil.TryGetValue(kv.Key, out var hu) && now < hu;
                if (!hot && !fit) continue;
                if (kv.Value.resolvedStyle.display == DisplayStyle.None) continue;
                // 0.7.78 (code sweep 18 Dec): a chart shown as Outlier's table, or hidden, has no labels anyone sees
                if (PerfTable.Is(kv.Value) || kv.Value.resolvedStyle.visibility == Visibility.Hidden) continue;
                int n = Colour(kv.Value);
                if (n > 0 && hot && _lateNotes++ < 4) Out.Line($"charts: {n} label numbers were re-coloured after FM set them (one frame late)");
                bool turn = count <= 3 || ((my - _fitCursor + count) % count) < 3;
                bool early = !fit && hot && soon < 2 && Fresh.TryGetValue(kv.Key, out int left) && left > 0;
                if (early) { soon++; Fresh[kv.Key]--; TintLabels(kv.Value); }
                else if (fit && (turn || hot) && fits < 6) { fits++; TintLabels(kv.Value); }
            }
            catch { (dead ??= new()).Add(kv.Key); }
        }
        if (dead != null) foreach (var k in dead) { Live.Remove(k); Forms.Remove(k); Fresh.Remove(k); }
    }

    // Colours each label's number: the slice's own colour (attribute and analysis pizzas alike), or FM's grade in
    // Outlier's language where no slice colour is known.
    private static int Colour(FMSpiderChart ch)
    {
        var labels = ch.m_chartLabels;
        var series = ch.m_dataSeriesList;
        var dps = series != null && series.Count > 0 ? series[0]?.DataPoints : null;
        if (labels == null || dps == null) return 0;
        Seen.TryGetValue(ch.Pointer, out var sc);
        if (ValueTexts.Count > 4000) ValueTexts.Clear();
        if (ValueEls.Count > 4000) ValueEls.Clear();
        int n = Math.Min(labels.Count, dps.Count), changed = 0;
        for (int i = 0; i < n; i++)
        {
            var el = labels[i]?.m_element;
            if (el == null) continue;
            if (sc != null && sc.Kind == Kind.Attribute && Pair(el, ref changed)) continue;
            Color col;
            if (sc != null && sc.Fill != null && i < sc.Fill.Length) col = sc.Fill[i];
            else if (sc != null && sc.Kind == Kind.Attribute) continue;
            else
            {
                Color32 g;
                try { g = ch.GetLabelGradedColour(dps[i]); } catch { continue; }
                col = Tint(g);
            }
            if (!ValueEls.TryGetValue(el.Pointer, out var v) || v == null || v.parent == null) ValueEls[el.Pointer] = v = Named(el, "Value", 0);
            if (v != null)
            {
                // compare what is SET (inline) as well as what shows: FM sets the colour inline, the panel resolves it next layout.
                var cur = v.style.color;
                if (cur.keyword != StyleKeyword.Undefined || cur.value != col) { v.style.color = col; changed++; }
            }
            else TintTexts(el, col, 0);
        }
        return changed;
    }

    // 0.10.7 (Nathan 21 Dec 22:59 "Attributes should be coloured on player comparison"): a comparison's label holds two
    // numbers, #subject_Value and #comparison_Value: each in its own attribute's colour (they shared the slice's).
    private static readonly Dictionary<IntPtr, (TextElement A, TextElement B)> Pairs = new();

    private static bool Pair(VisualElement el, ref int changed)
    {
        if (!Pairs.TryGetValue(el.Pointer, out var p) || p.A != null && p.A.panel == null)
        {
            if (Pairs.Count > 400) Pairs.Clear();
            p = (Named(el, "subject_Value", 0)?.TryCast<TextElement>(), Named(el, "comparison_Value", 0)?.TryCast<TextElement>());
            if (p.A == null && el.hierarchy.childCount == 0) return false;   // FM fills the label later: looked for again
            Pairs[el.Pointer] = p;
        }
        if (p.A == null || p.B == null) return false;
        Own(p.A, ref changed); Own(p.B, ref changed);
        return true;
    }

    private static void Own(TextElement t, ref int changed)
    {
        float v = Ratings.Parse(t.text);
        if (!(v >= 1f && v <= 20f)) return;
        var col = AttrColour(v);
        var cur = t.style.color;
        if (cur.keyword != StyleKeyword.Undefined || cur.value != col) { t.style.color = col; changed++; }
    }

    // Every 0.5 s on analysis pizzas: keep labels whole (Unclip) and inside the chart (FitLabels).
    // Attribute pizzas (profile) were never fitted and are laid out fine by FM: their labels keep FM's placement.
    private static void TintLabels(FMSpiderChart ch)
    {
        if (Seen.TryGetValue(ch.Pointer, out var k) && k.Kind == Kind.Attribute) return;
        var labels = ch.m_chartLabels;
        if (labels == null) return;
        for (int i = 0; i < labels.Count; i++)
        {
            var el = labels[i]?.m_element;
            if (el != null && el.hierarchy.childCount > 0 && Unclipped.Add(el.Pointer)) Unclip(el, 0);
        }
        FitLabels(ch);
    }

    private static readonly Dictionary<IntPtr, LabelForm> Forms = new();
    // Pizzas new on the page or of a new size, and how many looks they still get in the next frames, not half a second apart: short names and smaller
    // letters are settled while the page is still coming in
    private static readonly Dictionary<IntPtr, int> Fresh = new();
    private static LabelForm FormOf(FMSpiderChart ch)
    {
        if (Forms.Count > 400) Forms.Clear();
        return Forms.TryGetValue(ch.Pointer, out var f) ? f : Forms[ch.Pointer] = new LabelForm();
    }

    // FM has just placed the labels, as it does each time it draws the pizza: SIChartPoint.ChangeFlexDirection has put every one at a side back in a row
    // (Row on the right, RowReverse on the left), and may have written its name anew. They get this pizza's own form and words again before
    // anything of it is seen (LabelForm).
    private static void Hold(FMSpiderChart ch, bool placed = false)
    {
        if (!Seen.TryGetValue(ch.Pointer, out var c) || c.Kind == Kind.Attribute) return;
        var labels = ch.m_chartLabels; var places = ch.m_labelPositions;
        if (labels == null || places == null) return;
        int n = Math.Min(labels.Count, places.Count);
        float wide = ch.contentRect.width, room = float.MaxValue;
        var sides = new List<(VisualElement Root, Fit F)>(n);
        for (int i = 0; i < n; i++)
        {
            var el = labels[i]?.m_element;
            if (el == null || el.hierarchy.childCount == 0) continue;
            if (Unclipped.Add(el.Pointer)) Unclip(el, 0);
            var root = el.hierarchy[0];
            var way = root.style.flexDirection;
            if (way.keyword != StyleKeyword.Undefined) continue;
            Fits.TryGetValue(root.Pointer, out var f);
            // a row is FM's own word on which side it stands; under one another is FM's for the top and bottom, or Outlier's where FM hasn't placed it just now
            int side = way.value == FlexDirection.RowReverse ? -1 : way.value == FlexDirection.Row ? 1 : !placed && f != null && f.Stacked ? f.Side : 0;
            if (f == null) Fits[root.Pointer] = f = new Fit { X = el.layout.x, Y = el.layout.y };
            f.Side = side;
            if (f.Short != null && Named(root, "Label", 0)?.TryCast<TextElement>() is { } name && name.text == f.Full) name.text = f.Short;
            if (side == 0) { f.Stacked = false; continue; }
            float x = places[i].x;
            room = Mathf.Min(room, side < 0 ? x : wide - x);
            sides.Add((root, f));
        }
        if (sides.Count == 0) return;
        var form = FormOf(ch); bool under = form.For(room);
        if (form.Fresh) Fresh[ch.Pointer] = 4;
        foreach (var (root, f) in sides)
        {
            f.Stacked = under;
            var want = under ? FlexDirection.Column : f.Side < 0 ? FlexDirection.RowReverse : FlexDirection.Row;
            if (root.style.flexDirection.value != want) root.style.flexDirection = want;
        }
    }

    // ---- A1214-D03 (Reviewer): keep every label whole AND inside the chart ---------------------------------------
    // How FM places a label (dump B4-spider-label, template SpiderChartColourGradedLabel): each label is an absolute
    // TemplateContainer inside the FMSpiderChart, left/top = an anchor just outside the radar. Side labels are
    // translated so the edge nearest the radar sits on the anchor (left side: translate -100%, BindingRoot
    // RowReverse; right side: translate 0, BindingRoot Row); top/bottom labels are centred (ColumnReverse/Column).
    // FM then caps the BindingRoot's maxWidth inline at exactly the room left between the anchor and the chart's edge
    // (left label at x 137.2 -> maxWidth 137.1; right label at x 236.9 in a 374.1 chart -> 137.1), and fits the row
    // into it by ELLIPSIS on the name. 0.7.32 removed the ellipsis/cap (name flexShrink 0, maxWidth none, overflow
    // visible) but kept the "value + name in one row" layout, so wherever value + name is wider than that room the
    // row overflows the BindingRoot: leftwards on the left side (RowReverse, right edge pinned to the anchor) and
    // rightwards on the right side, past the chart edge and the tile's 11.8 px padding, where the tile clips it
    // ("Psn W/Gm", "OpPPDA" lose their first letter; "Conc/Gm" its last). Square tiles hit it: the radar leaves
    // ~110-125 px per side, "82.5 Psn W/Gm" needs ~150.
    // Fix: measure each label against that room every tick (FM re-lays labels on data/picker/tab changes):
    //   1. all fit in one row -> leave FM's rows;
    //   2. one too wide -> stack every label at a side (after 0.39.1: the whole pizza at once, LabelForm) (BindingRoot Column: value over name, both centred; the pinned edge stays on the
    //      anchor, so the label grows away from the chart edge, never towards it);
    //   3. name alone still too wide -> scale the name's font down to fit (never below 11 px), never wrap, never cut.
    // Top/bottom labels are checked the same way against twice the distance to the nearer edge.
    // 0.10.13 (Nathan's 0.10.12 shot of the next opposition's Overview, FM's General Performance pizza in a 292-unit
    // chart: names still 4-5 px too wide at 11 px, centred under their figure, so they spilled out of their room on both
    // sides: cut at the tile's edge, over the bottom label): between 2 and 3, the name in FM's short terms
    // (StatShort: "Expected Goals Against per Game" -> "xGA/Game"); FM's own words come back if FM puts them back with
    // other data. A label that fits stacked keeps FM's words, as before.
    private const float FitPad = 4f;      // keep labels this far inside the chart rect
    private const float MinFont = 11f;
    private sealed class Fit { public int Side; public float X, Y; public bool Stacked; public float Font; public string Full, Short; }
    private static readonly Dictionary<IntPtr, Fit> Fits = new();
    // 0.10.14 (the next opposition's Overview as drawn, Nathan's pick 22 Dec 01:36): the charts where a label took the short
    // form; every other label of such a chart takes it too, so one pizza reads in one set of terms (StatShort).
    private static readonly HashSet<IntPtr> ShortCharts = new();
    private static readonly HashSet<string> FitWarned = new();
    private static int _fitNotes;

    private static void FitLabels(FMSpiderChart ch)
    {
        var labels = ch.m_chartLabels;
        if (labels == null) return;
        var cb = ch.worldBound;
        if (float.IsNaN(cb.width) || cb.width < 40) return;
        if (Fits.Count > 4000) Fits.Clear();
        if (ShortCharts.Count > 200) ShortCharts.Clear();
        bool allShort = ShortCharts.Contains(ch.Pointer);
        int stacked = 0, shrunk = 0, shortened = 0;
        for (int i = 0; i < labels.Count; i++)
        {
            var el = labels[i]?.m_element;
            if (el == null || el.hierarchy.childCount == 0) continue;
            var root = el.hierarchy[0];
            var name = Named(root, "Label", 0)?.TryCast<TextElement>();
            if (name == null) continue;
            var wb = el.worldBound;
            if (float.IsNaN(wb.x) || wb.width <= 0) continue;

            var dir = root.resolvedStyle.flexDirection;
            Fits.TryGetValue(root.Pointer, out var f);
            // 0.10.13: FM wrote the label's name again where Outlier had put the short form: the same stat (FM's own
            // words back) takes the short form again; another stat is measured afresh
            if (f != null && f.Short != null)
            {
                string now = name.text ?? "";
                if (now != f.Short)
                {
                    if (now == f.Full) { name.text = f.Short; continue; }
                    f.Short = f.Full = null;
                }
            }
            // FM moved this label (new data / picker / resize / hover): keep the stacked-or-row choice (0.7.54, Nathan 18:18
            // "the text bugs when hovered over": un-stacking here and re-stacking a tick later flipped labels on hover);
            // only a scaled font is undone, to be measured again on FM's size.
            if (f != null && (Mathf.Abs(el.layout.x - f.X) > 0.5f || Mathf.Abs(el.layout.y - f.Y) > 0.5f))
            {
                f.X = el.layout.x; f.Y = el.layout.y;
                if (f.Font > 0) { name.style.fontSize = new StyleLength(StyleKeyword.Null); f.Font = 0; continue; }
            }
            if (f == null)
            {
                // FM hasn't placed it since Outlier has known the pizza
                int side = dir == FlexDirection.RowReverse ? -1 : dir == FlexDirection.Row ? 1 : 0;
                f = new Fit { Side = side, X = el.layout.x, Y = el.layout.y };
                Fits[root.Pointer] = f;
            }
            // 0.10.14: another label of this chart is in the short terms: this one too (measured again next tick)
            if (allShort && f.Short == null && f.Font <= 0)
            {
                string full = name.text ?? "", sh = StatShort.Short(full);
                if (sh.Length > 0 && sh != full) { f.Full = full; f.Short = sh; name.text = sh; shortened++; continue; }
            }

            // Room between the anchor and the chart edge(s), in world px.
            float room;
            if (f.Side < 0) room = wb.xMax - cb.xMin - FitPad;               // right edge pinned on the anchor
            else if (f.Side > 0) room = cb.xMax - wb.xMin - FitPad;          // left edge pinned on the anchor
            else room = 2f * Mathf.Min(wb.center.x - cb.xMin, cb.xMax - wb.center.x) - 2f * FitPad;
            if (room < 20f) continue;

            // Widths of the row's text parts (value box, name) with their margins. FM's tooltip holder is left out: it is
            // 0 wide until the pointer is over the chart, then its name tooltip opens inside it (up to 312 px) and
            // counting it stacked labels on hover (0.7.54).
            float sum = 0f, widest = 0f;
            for (int k = 0; k < root.hierarchy.childCount; k++)
            {
                var c = root.hierarchy[k];
                if (c.resolvedStyle.display == DisplayStyle.None) continue;
                if (c.name != "Label" && c.name != "Value" && Named(c, "Value", 0) == null) continue;
                float w = c.worldBound.width + c.resolvedStyle.marginLeft + c.resolvedStyle.marginRight;
                if (float.IsNaN(w)) continue;
                sum += w; widest = Mathf.Max(widest, w);
            }

            if (f.Side != 0 && !f.Stacked && sum > room)
            {
                if (FormOf(ch).Long()) stacked++;
                Hold(ch);                // the whole pizza; its widths are measured again on the next look
                break;
            }

            // Name alone still wider than the room (stacked side label, or a top/bottom label): scale its font.
            float need = f.Side == 0 || f.Stacked ? widest : sum;
            float textW = name.worldBound.width;
            float textRoom = room - name.resolvedStyle.marginLeft - name.resolvedStyle.marginRight;
            if (need > room + 0.5f && textW > 1f)
            {
                // 0.10.13: FM's short terms first (at FM's own size), measured again next tick
                if (f.Short == null && f.Font <= 0)
                {
                    string full = name.text ?? "", sh = StatShort.Short(full);
                    if (sh.Length > 0 && sh != full) { f.Full = full; f.Short = sh; name.text = sh; shortened++; ShortCharts.Add(ch.Pointer); allShort = true; continue; }
                }
                float cur = name.resolvedStyle.fontSize;
                float target = Mathf.Max(MinFont, Mathf.Floor(cur * textRoom / textW * 2f) / 2f);
                if (target < cur - 0.01f) { name.style.fontSize = target; f.Font = target; shrunk++; continue; }
                if (need > room + FitPad + 1f && FitWarned.Add(name.text ?? "?"))   // up to FitPad over, it still stands inside the chart
                    Out.Line($"charts: label '{name.text}' still {need - room:0.0} px wider than its room {room:0.0} px at {cur:0.#} px (left whole, not cut)");
            }

            // Self-check: anything still outside the chart rect is logged once per label text.
            // (the parts, not the TemplateContainer: FM's maxWidth caps the container while an over-wide row spills out of it)
            var lb = Rect.MinMaxRect(float.MaxValue, float.MaxValue, float.MinValue, float.MinValue);
            for (int k = 0; k < root.hierarchy.childCount; k++)
            {
                var part = root.hierarchy[k];
                if (part.name != "Label" && part.name != "Value" && Named(part, "Value", 0) == null) continue;   // 0.10.23: FM's tooltip holder, up to 312 wide, is not a part (six labels that fit were reported)
                var r = part.worldBound;
                if (float.IsNaN(r.x) || r.width <= 0.5f) continue;
                lb = Rect.MinMaxRect(Mathf.Min(lb.xMin, r.xMin), Mathf.Min(lb.yMin, r.yMin), Mathf.Max(lb.xMax, r.xMax), Mathf.Max(lb.yMax, r.yMax));
            }
            if (lb.xMin > lb.xMax) continue;
            float outL = cb.xMin - lb.xMin, outR = lb.xMax - cb.xMax, outT = cb.yMin - lb.yMin, outB = lb.yMax - cb.yMax;
            // B5: top/bottom labels sit 6-10 px past the chart rect by FM's design and inside the tile (PASS on screen): only
            // horizontal spill (what the tile clips) or a large vertical one is worth a line.
            if ((outL > 0.5f || outR > 0.5f || outT > 14f || outB > 14f) && FitWarned.Add("out:" + name.text))
                Out.Line($"charts: label '{name.text}' outside its chart by L{outL:0.0} R{outR:0.0} T{outT:0.0} B{outB:0.0} px");
        }
        if ((stacked > 0 || shrunk > 0 || shortened > 0) && _fitNotes++ < 4)
            Out.Line($"charts: fit labels in a {cb.width:0}x{cb.height:0} chart: {stacked} stacked, {shortened} in FM's short terms, {shrunk} font-scaled");
    }

    // 00:10 "Bugged": FM's label boxes cut the stat names ("F 3rd Pa...", "Psn W/..."): no ellipsis.
    private static readonly HashSet<IntPtr> Unclipped = new();
    private static void Unclip(VisualElement e, int depth)
    {
        if (e == null || depth > 4) return;
        if (Unclipped.Count > 5000) Unclipped.Clear();
        e.style.overflow = Overflow.Visible;
        if (e.TryCast<TextElement>() != null)
        {
            // 0.7.30 (A1214-D03): running past the box made names collide with their numbers ("Psn W/Gm82.5")
            // and leave the tile ("9.7Pr Passes/90"). Names now wrap inside FM's label box; the number never
            // shrinks and keeps 4 px either side.
            e.style.textOverflow = TextOverflow.Clip;
            if (e.name == "Value")
            {
                e.style.whiteSpace = WhiteSpace.NoWrap;
                e.style.flexShrink = 0;
                e.style.marginLeft = 4; e.style.marginRight = 4;
            }
            else
            {
                // 0.7.31 (A1214-D03 attempt 2, from FM's template SpiderChartColourGradedLabel: BindingRoot row ->
                // [SIStyleSetter > #Value] + #Label .spider-chart-label-name, and the skin's 55-130 px max-width on
                // .spider-chart-comparison-label--truncate): 0.7.30's wrap inside that cap broke names mid-word
                // ("Sh/G|m") and stacked them onto the number. The name now keeps one line at its full width (cap
                // lifted inline on this label only), so the row grows and the number moves aside.
                e.style.whiteSpace = WhiteSpace.NoWrap;
                e.style.flexShrink = 0;
                e.style.maxWidth = new StyleLength(StyleKeyword.None);
            }
        }
        for (int i = 0; i < e.hierarchy.childCount; i++) Unclip(e.hierarchy[i], depth + 1);
    }

    private static VisualElement Named(VisualElement e, string name, int depth)
    {
        if (e == null || depth > 5) return null;
        if (e.name == name) return e;
        for (int i = 0; i < e.hierarchy.childCount; i++)
        {
            var f = Named(e.hierarchy[i], name, depth + 1);
            if (f != null) return f;
        }
        return null;
    }

    private static void TintTexts(VisualElement e, Color col, int depth)
    {
        if (e == null || depth > 4) return;
        var t = e.TryCast<TextElement>();
        if (t != null)
        {
            bool known = ValueTexts.Contains(t.Pointer);
            if (!known)
            {
                var rc = t.resolvedStyle.color;
                Color.RGBToHSV(rc, out _, out float sat, out float v);
                if (sat >= 0.25f && v >= 0.3f) { ValueTexts.Add(t.Pointer); known = true; }
            }
            if (known && t.resolvedStyle.color != col) t.style.color = col;
        }
        for (int i = 0; i < e.hierarchy.childCount; i++) TintTexts(e.hierarchy[i], col, depth + 1);
    }

    // ---- reading the chart ------------------------------------------------

    private static Chart Build(FMSpiderChart chart)
    {
        var series = chart.m_dataSeriesList;
        if (series == null || series.Count == 0) return null;
        var dps = series[0]?.DataPoints;
        if (dps == null || dps.Count < 3) return null;
        int n = dps.Count;

        var s2 = series.Count > 1 ? series[1]?.DataPoints : null;
        if (s2 != null && s2.Count != n) s2 = null;

        // Signature of the values on hand, without allocating: FM repaints a chart far more often than its data changes.
        var hc = new HashCode();
        hc.Add(n); hc.Add(series.Count);
        for (int i = 0; i < n; i++)
        {
            var d = dps[i];
            hc.Add(d.StatValue); hc.Add(d.NormalizedValue);
            if (s2 != null) hc.Add(s2[i].NormalizedValue);
        }
        int sig = hc.ToHashCode();
        IntPtr key = chart.Pointer;
        if (Seen.TryGetValue(key, out var c) && c.Sig == sig) return c;
        if (Seen.Count > 500) Seen.Clear();

        c = new Chart { Sig = sig, N = n, Len = new float[n], Avg = new float[n], Fill = new Color[n], Src = new string[n] };

        bool attr = true;
        for (int i = 0; i < n; i++)
        {
            var d = dps[i];
            // Attribute radars: values on FM's 1-20 scale, and FM's own scale either says max 20
            // or puts each point at value / 20.
            bool scale20 = Mathf.Abs(d._MaxValue_k__BackingField - 20f) < 0.01f || Mathf.Abs(d.NormalizedValue - d.StatValue / 20f) < 0.02f;
            if (!scale20 || d.StatValue < 0.5f || d.StatValue > 20.01f) { attr = false; break; }
        }
        c.Kind = attr ? Kind.Attribute : Kind.Analysis;

        for (int i = 0; i < n; i++)
        {
            var d = dps[i];
            c.Avg[i] = float.NaN;
            if (attr)
            {
                c.Len[i] = Mathf.Clamp01(d.StatValue / 20f);
                c.Fill[i] = AttrColour(d.StatValue);
                c.Src[i] = "attribute";
                if (s2 != null) c.Avg[i] = Mathf.Clamp01(s2[i].StatValue / 20f);
                continue;
            }

            var a = Rec(d._DataRef_k__BackingField);
            var b = Rec(d._ChartPointDataRef_k__BackingField);
            double? subj = Field(a, b, "SubjectStatValue");
            double? comp = Field(a, b, "ComparisonStatValue");
            double? lo = Field(a, b, "MinStatValue");
            double? hi = Field(a, b, "MaxStatValue");
            bool neg = d.IsNegativeField || (Field(a, b, "IsNegativeVariableType") ?? 0) != 0;

            if (subj.HasValue && comp.HasValue && lo.HasValue && hi.HasValue && hi.Value != lo.Value)
            {
                float ts = Scaled((float)subj.Value, (float)lo.Value, (float)hi.Value, neg);
                float tc = Scaled((float)comp.Value, (float)lo.Value, (float)hi.Value, neg);
                c.Len[i] = ts;
                c.Avg[i] = tc;
                c.Fill[i] = Band(ts);
                c.Src[i] = "record";
                continue;
            }

            c.Len[i] = Mathf.Clamp01(float.IsNaN(d.NormalizedValue) ? 0f : d.NormalizedValue);
            if (s2 != null)
            {
                float t2 = Mathf.Clamp01(s2[i].NormalizedValue);
                c.Avg[i] = t2;
                c.Fill[i] = Band(c.Len[i]);
                c.Src[i] = "series";
                continue;
            }
            c.Fill[i] = Graded(chart, d);
            c.Src[i] = "grade";
        }

        Seen[key] = c;
        { if (Live.Count > 200) Live.Clear(); Live[key] = chart; }   // 0.7.52: attribute pizzas too
        return c;
    }

    // The names and values, 1 to 20, of a chart of attributes, for a drawing of our own (PickData.cs). Null: none yet, or another kind of chart
    internal static List<(string Name, int V)> Attributes(FMSpiderChart chart)
    {
        var series = chart?.m_dataSeriesList; if (series == null || series.Count == 0) return null;
        var dps = series[0]?.DataPoints; if (dps == null || dps.Count < 3) return null;
        var all = new List<(string, int)>();
        for (int i = 0; i < dps.Count; i++)
        {
            var d = dps[i]; string name = Fm.Text(d.Label ?? "").Trim(); if (name == "") name = Fm.Text(d.LongLabel ?? "").Trim();
            if (name == "" || !(d.StatValue >= 0.5f && d.StatValue <= 20.01f)) return null;
            all.Add((name, Mathf.RoundToInt(d.StatValue)));
        }
        return all;
    }

    private static Record Rec(IDataReference r)
    {
        if (r == null) return null;
        try { return r.TryCast<Record>(); } catch { return null; }
    }

    private static readonly Dictionary<string, uint> Ids = new();

    internal static uint Id(string name)
    {
        if (Ids.TryGetValue(name, out var id)) return id;
        id = IdentifierSet<PropertyIdentifierSet, PropertyID, PropertyIDInfo>.Instance.GetID(Fm.Span(name));
        Ids[name] = id;
        return id;
    }

    internal static double? Field(Record a, Record b, string name)
    {
        uint id = Id(name);
        foreach (var r in new[] { a, b })
        {
            if (r == null || !r.ContainsKey(id)) continue;
            var v = r[id];
            var num = Fm.Num(v);
            if (num.HasValue && !double.IsNaN(num.Value)) return num;
            string s = null;
            try { s = v?.AsString(); } catch { }
            if (s is "True" or "true") return 1;
            if (s is "False" or "false") return 0;
        }
        return null;
    }

    // FM's own judgement of a stat, read from the colour FM paints its number in.
    private static Color Graded(FMSpiderChart chart, SpiderChartDataPoint d)
    {
        Color32 g;
        try { g = chart.GetLabelGradedColour(d); }
        catch { return Even; }
        int own = Scale.GradeOf(g.r, g.g, g.b);
        if (own >= 0) return own == 0 ? BandLow : own == 1 ? BandMid : BandGood;
        Color.RGBToHSV(g, out float h, out float s, out float v);
        if (s < 0.2f || v < 0.2f) return Even;
        float deg = h * 360f;
        if (deg >= 65f && deg <= 200f) return BandGood;
        if (deg < 45f || deg >= 300f) return BandLow;
        return BandMid;
    }

    // 0.10.0: the colours changed in game: every pizza's slices and numbers again
    internal static void Recolour()
    {
        Seen.Clear();
        foreach (var kv in Live)
            try
            {
                if (kv.Value.panel == null) continue;
                if (!Projection.Owns(kv.Value)) { Build(kv.Value); ColourNow(kv.Value); }
                kv.Value.MarkDirtyRepaint();
            }
            catch { }
    }

    private static float Scaled(float v, float lo, float hi, bool neg)
    {
        if (float.IsNaN(v) || float.IsNaN(lo) || float.IsNaN(hi)) return 0.5f;
        if (lo > hi) (lo, hi) = (hi, lo);
        float t = hi - lo > 1e-6f ? (v - lo) / (hi - lo) : 0.5f;
        t = Mathf.Clamp01(t);
        return neg ? 1f - t : t;
    }

    // ---- hiding FM's radar --------------------------------------------------

    private static void Mute(FMSpiderChart ch)
    {
        ch.m_chartOutlineColour = Color.clear;
        ch.m_chartAxisColour = Color.clear;
        ch.m_chartInnerRingColour = Color.clear;
        ch.m_chartFillColour = Color.clear;
        Clear(ch.m_seriesStrokeColours);
        Clear(ch.m_seriesFillColours);
    }

    private static void Clear(Il2CppSystem.Collections.Generic.List<Color> l)
    {
        if (l == null) return;
        for (int i = 0; i < l.Count; i++) l[i] = Color.clear;
    }

    private static void HidePoints(FMSpiderChart chart)
    {
        var lists = chart.m_chartPointsLists;
        if (lists == null) return;
        for (int i = 0; i < lists.Count; i++)
        {
            var l = lists[i];
            if (l == null) continue;
            for (int j = 0; j < l.Count; j++)
            {
                var p = l[j]?.m_element;
                if (p != null && p.style.visibility != Visibility.Hidden) p.style.visibility = Visibility.Hidden;
            }
        }
    }

    // ---- geometry -----------------------------------------------------------

    private static (Vector2 centre, float R) Frame(FMSpiderChart chart)
    {
        var rect = chart.contentRect;
        var centre = chart.Origin;
        if (!rect.Contains(centre)) centre = rect.center;
        float R = chart.Radius > 4 ? chart.Radius : Mathf.Min(rect.width, rect.height) * 0.4f;
        R = Mathf.Min(R, Mathf.Min(rect.width, rect.height) * 0.5f - 1);
        return (centre, R);
    }

    // Which way FM's axis vectors point in drawing space, voted on by where FM put each label.
    private static Orient Measure(FMSpiderChart chart)
    {
        var axes = chart.m_axisDirections;
        var labels = chart.m_chartLabels;
        if (axes == null || labels == null || labels.Count != axes.Count || axes.Count < 3) return null;
        var (centre, _) = Frame(chart);
        int vx = 0, vy = 0;
        for (int i = 0; i < axes.Count; i++)
        {
            var el = labels[i]?.m_element;
            if (el == null) continue;
            var wb = el.worldBound;
            if (float.IsNaN(wb.x) || wb.width <= 0) continue;
            var d = chart.WorldToLocal(wb.center) - centre;
            var a = axes[i];
            if (Mathf.Abs(a.y) > 0.3f && Mathf.Abs(d.y) > 4f) vy += Mathf.Sign(a.y) == Mathf.Sign(d.y) ? 1 : -1;
            if (Mathf.Abs(a.x) > 0.3f && Mathf.Abs(d.x) > 4f) vx += Mathf.Sign(a.x) == Mathf.Sign(d.x) ? 1 : -1;
        }
        if (Mathf.Abs(vy) < 2) return null;
        return new Orient { Sx = vx < -1 ? -1 : 1, Sy = vy < 0 ? -1 : 1, Known = true };
    }

    private static void Draw(FMSpiderChart chart, MeshGenerationContext ctx, Chart c)
    {
        var rect = chart.contentRect;
        if (rect.width < 10 || rect.height < 10) return;
        var (centre, R) = Frame(chart);
        if (R < 6) return;
        float r0 = Mathf.Max(3f, R * 0.12f);
        float half = 180f / c.N;
        float gap = R > 70 ? 1.2f : 1.8f;

        var axes = chart.m_axisDirections;
        var o = Orients.TryGetValue(chart.Pointer, out var known) ? known : new Orient();
        var p = ctx.painter2D;

        // Solid disc first: covers FM's radar (frame, axes, polygon) whatever colours FM used.
        p.fillColor = Disc;
        p.BeginPath();
        p.Arc(centre, R + 2f, Angle.Degrees(0), Angle.Degrees(360));
        p.Fill();

        float Mid(int i) => axes != null && axes.Count == c.N
            ? Mathf.Atan2(o.Sy * axes[i].y, o.Sx * axes[i].x) * Mathf.Rad2Deg
            : -90f + i * 2 * half;
        WheelGround.Draw(new ClubView.Pen(p), centre.x, centre.y, R, c.N, Mid(0) + 90f - half, r0);

        for (int i = 0; i < c.N; i++)
        {
            float mid = Mid(i), a0 = mid - half + gap, a1 = mid + half - gap;

            Sector(p, centre, r0, r0 + (R - r0) * Mathf.Max(c.Len[i], 0.04f), a0, a1, c.Fill[i]);

            if (!float.IsNaN(c.Avg[i]))
            {
                p.strokeColor = AvgArc;
                p.lineWidth = R > 70 ? 2f : 1.5f;
                p.BeginPath();
                p.Arc(centre, r0 + (R - r0) * c.Avg[i], Angle.Degrees(a0), Angle.Degrees(a1));
                p.Stroke();
            }
        }

        p.fillColor = Disc;
        p.BeginPath();
        p.Arc(centre, r0, Angle.Degrees(0), Angle.Degrees(360));
        p.Fill();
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

    // ---- hover tip (Nathan 13 Dec 20:05) ---------------------------------------

    private static readonly HashSet<IntPtr> Tipped = new();

    // FM prints each value round its wheel, so there is no tip, only the light on the slice (Nathan 25 Dec 2026 16:10). A wheel asks for it when it
    // is drawn, and gets it in the next Tick: Unity lets nothing be added to a page or taken out of it while it draws. The light and what
    // draws it are held here for as long as the wheel is on a page; one that has left it loses both, and asks again when it is drawn again.
    private sealed class Wheel { public FMSpiderChart Chart; public Glow Glow; public List<object> Keep; }
    private static readonly Dictionary<IntPtr, Wheel> Lit = new();
    private static readonly Dictionary<IntPtr, FMSpiderChart> Unlit = new();
    private static float _litAt;

    private static void LightTick(float now)
    {
        if (now >= _litAt)
        {
            _litAt = now + 0.5f;
            List<IntPtr> gone = null;
            foreach (var kv in Lit) { bool on; try { on = kv.Value.Chart.panel != null; } catch { on = false; } if (!on) (gone ??= new()).Add(kv.Key); }
            if (gone != null) foreach (var k in gone) { var w = Lit[k]; Lit.Remove(k); try { Tip.Gone(w.Chart); w.Glow.Out(w.Chart); } catch { } }
        }
        if (Unlit.Count == 0) return;
        foreach (var chart in Unlit.Values) try { if (chart.panel != null) Lights(chart); } catch (Exception e) { Note("charts: no light on a wheel: " + e.Message); }
        Unlit.Clear();
    }

    private static void Lights(FMSpiderChart chart)
    {
        if (Lit.ContainsKey(chart.Pointer)) return;
        var w = Lit[chart.Pointer] = new Wheel { Chart = chart, Glow = new Glow(), Keep = new List<object>() };
        w.Glow.Slices(chart, () => PieOf(chart), w.Keep);
        Tip.Add(chart, null, (lp, _) =>
        {
            var pie = PerfTable.Is(chart) || Projection.Owns(chart) ? null : PieOf(chart);
            int i = pie?.At(lp.x, lp.y) ?? -1;
            return i < 0 ? null : w.Glow.Of(new Tip.Info { Quiet = true }, pie.Keys[i]);
        }, kept: true);
    }

    // its slices as Draw lays them out
    private static Pie PieOf(FMSpiderChart chart)
    {
        if (!Seen.TryGetValue(chart.Pointer, out var c) || c.N < 1) return null;
        var (centre, R) = Frame(chart);
        if (R < 6) return null;
        float r0 = Mathf.Max(3f, R * 0.12f), half = 180f / c.N;
        var axes = chart.m_axisDirections;
        var o = Orients.TryGetValue(chart.Pointer, out var known) ? known : new Orient();
        float Mid(int i) => axes != null && axes.Count == c.N ? Mathf.Atan2(o.Sy * axes[i].y, o.Sx * axes[i].x) * Mathf.Rad2Deg : -90f + i * 2 * half;
        // where FM's axes run the other way round, so do the slices
        bool back = c.N > 2 && Mathf.DeltaAngle(Mid(0), Mid(1)) < 0;
        int At(int k) => back ? (c.N - k) % c.N : k;
        return new Pie
        {
            X = centre.x, Y = centre.y, Core = r0, R = R, First = Mid(0) + 90f - half,
            Keys = Enumerable.Range(0, c.N).Select(k => At(k).ToString()).ToArray(), Ink = Enumerable.Range(0, c.N).Select(k => KeyFindings.Rgb(c.Fill[At(k)])).ToArray(),
            Reach = Enumerable.Range(0, c.N).Select(k => r0 + (R - r0) * Mathf.Max(c.Len[At(k)], 0.04f)).ToArray(),
        };
    }

    // The slice under the mouse, found the same way Draw lays the slices out.
    private static Tip.Info SpiderTip(FMSpiderChart chart, Vector2 lp)
    {
        if (!Seen.TryGetValue(chart.Pointer, out var c) || PerfTable.Is(chart)) return null;
        var (centre, R) = Frame(chart);
        var d = lp - centre;
        float dist = d.magnitude;
        if (dist > R + 6f || dist < Mathf.Max(3f, R * 0.12f) * 0.5f) return null;
        float ang = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
        float half = 180f / c.N;
        var axes = chart.m_axisDirections;
        var o = Orients.TryGetValue(chart.Pointer, out var known) ? known : new Orient();
        int best = -1; float bestDiff = 999f;
        for (int i = 0; i < c.N; i++)
        {
            float mid = axes != null && axes.Count == c.N ? Mathf.Atan2(o.Sy * axes[i].y, o.Sx * axes[i].x) * Mathf.Rad2Deg : -90f + i * 2 * half;
            float diff = Mathf.Abs(Mathf.DeltaAngle(ang, mid));
            if (diff < bestDiff) { bestDiff = diff; best = i; }
        }
        if (best < 0 || bestDiff > half + 0.5f) return null;

        var dps = chart.m_dataSeriesList?[0]?.DataPoints;
        if (dps == null || best >= dps.Count) return null;
        var dp = dps[best];
        var a = Rec(dp._DataRef_k__BackingField);
        var b = Rec(dp._ChartPointDataRef_k__BackingField);
        string name = "";
        try { uint id = Id("StatNameLabel"); if (a != null && a.ContainsKey(id)) name = Fm.Text(a[id]?.AsString() ?? ""); } catch { }
        if (string.IsNullOrWhiteSpace(name)) { try { name = Fm.Text(dp.Label); } catch { } }
        var info = new Tip.Info { Title = string.IsNullOrWhiteSpace(name) ? "Measure" : name.Trim(), Accent = c.Fill[best] };

        if (c.Kind == Kind.Attribute)
        {
            info.Row("Attribute", Mathf.RoundToInt(dp.StatValue).ToString());
            var s2 = chart.m_dataSeriesList.Count > 1 ? chart.m_dataSeriesList[1]?.DataPoints : null;
            if (s2 != null && best < s2.Count) info.Row("Compared with", Mathf.RoundToInt(s2[best].StatValue).ToString());
            return info;
        }

        double? subj = Field(a, b, "SubjectStatValue"), comp = Field(a, b, "ComparisonStatValue"), lo = Field(a, b, "MinStatValue"), hi = Field(a, b, "MaxStatValue");
        info.Row("Value", KeyFindings.Num(subj.HasValue ? (float)subj.Value : dp.StatValue));
        // 0.7.84: FM's comparison figure and chart scale, named as FM's (not the league's: KeyFindings.FmScoreNote)
        if (comp.HasValue) info.Row("FM's average", KeyFindings.Num((float)comp.Value));
        if (lo.HasValue && hi.HasValue) info.Row("FM's chart range", $"{KeyFindings.Num((float)Math.Min(lo.Value, hi.Value))} \u2013 {KeyFindings.Num((float)Math.Max(lo.Value, hi.Value))}");
        info.Row("Score", $"{Mathf.RoundToInt(c.Len[best] * 100)} / 100");
        bool neg = dp.IsNegativeField || (Field(a, b, "IsNegativeVariableType") ?? 0) != 0;
        if (neg) info.Note = "Lower is better: the slice is flipped.";
        return info;
    }

    // ---- log: the live data structure, for the next round -------------------

    private static void Log(FMSpiderChart chart, Chart c)
    {
        if (c.Logged || _logged >= 1) return;  // 0.7.29: 3 (was 16, 31 KB a session); 0.7.62: 1 (log budget)
        c.Logged = true;
        _logged++;
        var dps = chart.m_dataSeriesList[0].DataPoints;
        var (centre, R) = Frame(chart);
        var o = Orients.TryGetValue(chart.Pointer, out var known) ? known : null;
        var sb = new StringBuilder();
        sb.Append($"charts: pizza #{_logged} {c.Kind}, {c.N} slices, {chart.m_dataSeriesList.Count} series, centre {centre} R {R:0.#} rect {chart.contentRect}, ");
        sb.Append($"orientation {(o == null ? "not measured yet" : $"x{o.Sx} y{o.Sy}")}, axis0 {(chart.m_axisDirections?.Count > 0 ? chart.m_axisDirections[0].ToString() : "-")}");
        for (int i = 0; i < c.N; i++)
        {
            var d = dps[i];
            string g = "?";
            try { var gc = chart.GetLabelGradedColour(d); g = $"#{gc.r:X2}{gc.g:X2}{gc.b:X2}"; } catch { }
            sb.Append($"\n    {Fm.Text(d.Label)}: stat {d.StatValue:0.###} norm {d.NormalizedValue:0.###} max {d._MaxValue_k__BackingField:0.##}{(d.IsNegativeField ? " neg" : "")} grade {g} -> len {c.Len[i]:0.##}{(float.IsNaN(c.Avg[i]) ? "" : $" avg {c.Avg[i]:0.##}")} from {c.Src[i]}");
        }
        if (c.Kind == Kind.Analysis && _logged <= 1)
        {
            sb.Append("\n    first point DataRef: " + Dump(dps[0]._DataRef_k__BackingField));
            sb.Append("\n    first point ChartPointDataRef: " + Dump(dps[0]._ChartPointDataRef_k__BackingField));
        }
        if (_logged <= 1) sb.Append(Ancestors(chart));
        Out.Line(sb.ToString());
    }

    // For the skin thread: the chart's rect and its first six ancestors (name, classes, layout, min/max height).
    private static string Ancestors(VisualElement e)
    {
        var sb = new StringBuilder("\n    layout chain:");
        for (int i = 0; i <= 6 && e != null; i++, e = e.hierarchy.parent)
        {
            string cls = "";
            try { var l = new Il2CppSystem.Collections.Generic.List<string>(e.GetClasses()); var parts = new List<string>(); for (int k = 0; k < l.Count; k++) parts.Add(l[k]); cls = string.Join(".", parts); } catch { }
            var rs = e.resolvedStyle;
            sb.Append($"\n      [{i}] #{e.name} .{cls} {e.GetType().Name} layout {e.layout} minH {rs.minHeight} maxH {rs.maxHeight} h {rs.height} flexGrow {rs.flexGrow}");
        }
        return sb.ToString();
    }

    private static string Dump(IDataReference r)
    {
        if (r == null) return "none";
        var rec = Rec(r);
        if (rec == null) return "not a record (" + Fm.Cls(r.TryCast<Il2CppSystem.Object>()) + ")";
        var sb = new StringBuilder("{");
        int k = 0;
        foreach (var kv in rec)
        {
            if (k++ > 0) sb.Append(", ");
            string v;
            try { v = Fm.Describe(kv.Value, 1); } catch (Exception e) { v = "!" + e.Message; }
            sb.Append(Fm.PropName(kv.Key)).Append('=').Append(v.Length > 120 ? v.Substring(0, 120) + "…" : v);
            if (sb.Length > 2500) { sb.Append(", …"); break; }
        }
        return sb.Append('}').ToString();
    }

    private static void Note(string s)
    {
        if (_notes++ < 40) Out.Line(s);
    }
}
