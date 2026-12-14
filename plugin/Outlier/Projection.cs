using System;
using System.Collections.Generic;
using FM.UI;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// Nathan 14 Dec 19:30: "Can the graphs in the team and player analytics be replaced with outlier projections.
// They're cleaner and easier to interact with."
// Every FM scatter chart in the Data Hub's analytics tiles (Team Analytics, Player Analytics and the other tabs of
// the Data Hub switch; not Key Findings, which has its own Outlier screen, and not FM's opened card, which Expand
// replaces) is drawn as Outlier's scatter plot instead: the same plot as Key Findings (dots, dashed league
// averages, ours in pink and named, a hover tip on every dot with both values and their percentile among the dots).
// FM's chart stays in place for layout and data; only its own drawing is hidden (visibility), and the Outlier plot
// sits inside it at the same size. Rebuilt whenever FM gives the chart new data. Logged as "projection:".
internal static class Projection
{
    private const string Name = "olr-proj";
    private const string SwitchName = "DataHubTabsContent";
    private sealed class P { public VisualElement Chart; public FMScatterChart Scatter; public FMSpiderChart Spider; public VisualElement Plot; public float CheckAt; public bool Dirty = true; public float Since; public string Sig; public List<object> Keep = new(); }
    private static readonly Dictionary<IntPtr, P> Charts = new();
    private static readonly HashSet<IntPtr> Rejected = new();
    private static int _notes, _built;

    public static void Install(Harmony h)
    {
        try
        {
            h.Patch(AccessTools.Method(typeof(FMScatterChart), nameof(FMScatterChart.SetFMScatterChartData)),
                postfix: new HarmonyMethod(typeof(Projection), nameof(DataPostfix)));
            Out.Line("projection: Data Hub analytics scatters will be drawn as Outlier plots");
        }
        catch (Exception e) { Out.Line("projection: could not watch scatter data: " + e.Message); }
    }

    private static void DataPostfix(FMScatterChart __instance)
    {
        try
        {
            var key = __instance.Pointer;
            if (Rejected.Contains(key)) return;
            if (Charts.TryGetValue(key, out var p)) { p.Dirty = true; return; }
            if (Charts.Count > 200) Charts.Clear();
            Charts[key] = new P { Chart = __instance, Scatter = __instance, Since = Time.realtimeSinceStartup };
        }
        catch { }
    }

    // 0.7.59 (Nathan 19:56 "Make the pizza's outlier's own too"): FM's spider charts in the same tiles, from
    // Charts' labels hook (FM created or refilled the labels = new data).
    public static void Spider(FMSpiderChart ch)
    {
        try
        {
            var key = ch.Pointer;
            if (Rejected.Contains(key)) return;
            if (Charts.TryGetValue(key, out var p)) { p.Dirty = true; return; }
            if (Charts.Count > 200) Charts.Clear();
            Charts[key] = new P { Chart = ch, Spider = ch, Since = Time.realtimeSinceStartup };
        }
        catch { }
    }

    // A chart Outlier draws whole: Charts leaves its FM labels alone.
    public static bool Owns(VisualElement ch) => ch != null && Charts.TryGetValue(ch.Pointer, out var p) && p.Plot != null && p.Plot.panel != null;

    // Under the Data Hub's tab switch, and not in Key Findings, Outlier's own views, or one of FM's cards.
    private static bool Eligible(VisualElement chart, out VisualElement tile)
    {
        tile = null;
        for (var a = chart.hierarchy.parent; a != null; a = a.hierarchy.parent)
        {
            string n = a.name ?? "";
            if (n == "olr-expand" || n == "olr-keyfindings" || n.EndsWith("_KeyFindings", StringComparison.Ordinal)) return false;
            if (a.TryCast<BaseCardTemplateImpl>() != null) return false;
            if (tile == null && n == "layout-tile-base-container") tile = a;
            if (n == SwitchName) return true;
        }
        return false;
    }

    public static void Tick(float now)
    {
        if (Charts.Count == 0) return;
        int work = 0;
        List<IntPtr> dead = null;
        foreach (var kv in Charts)
        {
            var p = kv.Value;
            try
            {
                var ch = p.Chart;
                if (ch.panel == null)
                {
                    // detached: forget it after a while (FM may re-attach a recycled tile)
                    if (now - p.Since > 30f) (dead ??= new()).Add(kv.Key);
                    continue;
                }
                // FM may rebuild the chart's children: the plot must still be inside it
                if (!p.Dirty && now >= p.CheckAt)
                {
                    p.CheckAt = now + 1f;
                    if (p.Plot == null && p.Sig == $"small:{ch.layout.width:0}x{ch.layout.height:0}") { }   // too small, unchanged: FM's stays
                    else if (p.Plot == null || p.Plot.hierarchy.parent == null || p.Plot.hierarchy.parent.Pointer != ch.Pointer) p.Dirty = true;
                    else if (p.Spider != null && (Mathf.Abs(p.Plot.style.width.value.value - ch.layout.width) > 1f || Mathf.Abs(p.Plot.style.height.value.value - ch.layout.height) > 1f)) p.Dirty = true;   // resized
                    else if (ch.style.visibility.keyword != StyleKeyword.Undefined || ch.style.visibility.value != Visibility.Hidden) ch.style.visibility = Visibility.Hidden;
                }
                if (!p.Dirty || work >= 2) continue;
                var lr = ch.layout;
                if (float.IsNaN(lr.width) || lr.width < 60 || lr.height < 40) continue;   // not laid out yet
                if (!Eligible(ch, out var tile) || (p.Spider != null && PerfTable.Is(p.Spider)))
                {
                    (dead ??= new()).Add(kv.Key);
                    Rejected.Add(kv.Key);
                    if (Rejected.Count > 2000) Rejected.Clear();
                    continue;
                }
                work++;
                if (p.Spider != null) BuildPizza(p, tile); else Build(p, tile);
            }
            catch (Exception e) { (dead ??= new()).Add(kv.Key); if (_notes++ < 20) Out.Line("projection: " + e.Message); }
        }
        if (dead != null) foreach (var k in dead) Charts.Remove(k);
    }

    private static void BuildPizza(P p, VisualElement tile)
    {
        p.Dirty = false;
        p.CheckAt = Time.realtimeSinceStartup + 1f;
        var ch = p.Spider;
        var stats = KeyFindings.Stats(ch);
        var lr = ch.layout;
        float w = lr.width, h = lr.height;
        const float vSize = 13f, nSize = 11f;
        float labelW = 0;
        if (stats != null) foreach (var s in stats) labelW = Mathf.Max(labelW, PizzaLabels.TextW(KeyFindings.ShortNice(s), nSize));
        float R = Mathf.Min(h / 2f - (vSize * 1.25f + nSize * 1.3f) - 8f, w / 2f - labelW - 14f);
        if (stats == null || stats.Count < 3 || R < 32f)
        {
            // no data, or too small for an Outlier pizza with labels: FM's chart (with Outlier's wedges) stays
            if (p.Plot != null) { p.Plot.RemoveFromHierarchy(); p.Plot = null; ch.style.visibility = StyleKeyword.Null; }
            if (stats != null && R < 32f) p.Sig = $"small:{w:0}x{h:0}";
            if (stats != null && R < 32f && _notes++ < 20) Out.Line($"projection: pizza {w:0}x{h:0} too small for Outlier labels (R {R:0}); FM's labels kept");
            return;
        }
        var sig = $"{w:0}x{h:0}|" + string.Join(",", stats.ConvertAll(s => $"{s.Subj:0.###}/{s.Comp:0.###}"));
        if (sig == p.Sig && p.Plot != null && p.Plot.hierarchy.parent != null && p.Plot.hierarchy.parent.Pointer == ch.Pointer) return;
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
        // the subject of the tip's first row: a player's tile names the player, a team tile ours
        p.Keep = new List<object>();   // the old canvas (and its draw delegate) goes with the old list
        KeyFindings.PizzaWithLabels(canvas, stats, new Vector2(w / 2f, h / 2f), R, labelW, vSize, nSize, 0f, p.Keep, new Rect(0, 0, w, h), tile ?? ch.hierarchy.parent?.hierarchy.parent);
        ch.style.visibility = Visibility.Hidden;
        p.Plot = canvas;
        _built++;
        if (_notes++ < 20) Out.Line($"projection: pizza drawn by Outlier: {stats.Count} slices, {w:0}x{h:0}, R {R:0} ({_built} so far)");
    }

    // The tile's axis titles name the tip's two rows: the skin's axis classes if present, else the nearest text
    // above the chart (y) and below it (x).
    private static void AxisNames(VisualElement ch, VisualElement tile, KeyFindings.Scatter sc)
    {
        var root = tile ?? ch.hierarchy.parent?.hierarchy.parent;
        if (root == null) return;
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
            if (te != null && !string.IsNullOrWhiteSpace(te.text) && e.resolvedStyle.display != DisplayStyle.None)
            {
                string t = Dump.Plain(te.text).Trim();
                if (e.ClassListContains("olr-scatter-axis--x")) { sc.XLabel = t; }
                else if (e.ClassListContains("olr-scatter-axis--y")) { sc.YLabel = t; }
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
    }

    private static void Build(P p, VisualElement tile)
    {
        p.Dirty = false;
        p.CheckAt = Time.realtimeSinceStartup + 1f;
        var ch = p.Scatter;
        var sc = new KeyFindings.Scatter();
        AxisNames(ch, tile, sc);
        if (!KeyFindings.ReadInto(ch, sc, out int own))
        {
            // no data yet: FM's own chart stays until it has some
            if (p.Plot != null) { p.Plot.RemoveFromHierarchy(); p.Plot = null; ch.style.visibility = StyleKeyword.Null; }
            return;
        }
        p.Plot?.RemoveFromHierarchy();
        for (int i = ch.hierarchy.childCount - 1; i >= 0; i--)
            if (ch.hierarchy[i].name == Name) ch.hierarchy[i].RemoveFromHierarchy();

        var plot = new VisualElement { name = Name };
        plot.style.position = Position.Absolute;
        plot.style.left = 0; plot.style.top = 0; plot.style.right = 0; plot.style.bottom = 0;
        plot.style.visibility = Visibility.Visible;   // FM's chart is hidden; this child shows regardless
        plot.style.backgroundColor = (Color)new Color32(0x1A, 0x22, 0x2D, 0xFF);
        plot.style.borderTopLeftRadius = 4; plot.style.borderTopRightRadius = 4; plot.style.borderBottomLeftRadius = 4; plot.style.borderBottomRightRadius = 4;
        plot.pickingMode = PickingMode.Ignore;   // clicks still reach FM's tile (it opens the tile view)
        ch.hierarchy.Add(plot);
        KeyFindings.ScatterPlot(plot, sc, tile ?? ch.hierarchy.parent?.hierarchy.parent);
        ch.style.visibility = Visibility.Hidden;
        p.Plot = plot;
        _built++;
        if (_notes++ < 12) Out.Line($"projection: scatter drawn by Outlier: '{sc.YLabel}' against '{sc.XLabel}', {sc.Points.Count} dots, {own} ours, {ch.layout.width:0}x{ch.layout.height:0} ({_built} so far)");
    }
}
