using System;
using System.Collections.Generic;
using System.Linq;
using FM.UI;
using HarmonyLib;
using SI.Bindable.Reference.Core;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// Draws FM's data-analysis radars (Data Hub tiles, Key Findings, player
// performance data, coach report) as pizzas in the mock-up v2 style.
//
// One slice per stat, centred on FM's own axis so FM's labels stay beside
// their slice. Each slice runs from the comparison group's worst (centre)
// to its best (edge), flipped where lower is better. Blue when better than
// the comparison (the league average), orange when worse. A white arc marks
// the average.
//
// It draws inside FM's own chart element, so it scrolls and clips with the
// tile. Attribute radars and anything unexpected are left to FM.
internal static class DataHubPizza
{
    private enum Mode { Pending, Pizza, Original }

    private sealed class Chart
    {
        public string Sig;
        public Mode Mode = Mode.Pending;
        public float Since;
        public int N;
        public float[] Subj, Comp, Min, Max;
        public bool[] Neg;
        public int Answers;
        public bool Logged;
        public FMSpiderChart Element;
        public IntPtr Key;
        public IntPtr[] Refs;
        public bool Issued;
        public string Cls;
        public readonly List<(SI.Bindable.Bindings.Key, SI.Bindable.Bindings.ValueChangedCallback)> Handles = new();
    }

    private static readonly List<Chart> Queue = new();

    private static readonly Dictionary<IntPtr, Chart> Charts = new();
    private static int _logged;

    private static readonly Color Track = new(0.122f, 0.161f, 0.208f);       // #1F2935
    private static readonly Color Blue = new(0.231f, 0.608f, 0.910f);        // #3B9BE8
    private static readonly Color Orange = new(0.878f, 0.482f, 0.224f);      // #E07B39
    private static readonly Color Hub = new(0.059f, 0.082f, 0.114f);         // #0F151D
    private static readonly Color Avg = new(1f, 1f, 1f, 0.9f);
    private static readonly Color Ring = new(1f, 1f, 1f, 0.16f);

    public static void Install(Harmony h)
    {
        h.Patch(AccessTools.Method(typeof(FMSpiderChart), nameof(FMSpiderChart.DrawContent)),
            prefix: new HarmonyMethod(typeof(DataHubPizza), nameof(DrawPrefix)),
            postfix: new HarmonyMethod(typeof(DataHubPizza), nameof(DrawPostfix)));
        h.Patch(AccessTools.Method(typeof(FMSpiderChart), nameof(FMSpiderChart.ChangeVisibilityAndLocationChartPointsAndLabel)),
            postfix: new HarmonyMethod(typeof(DataHubPizza), nameof(PointsPostfix)));
        Out.Line("datahub: pizza drawing installed on FM's radar charts");
    }

    // FM's own DrawContent always runs, so everything FM works out while drawing (centre,
    // radius, label positions) stays FM's. For analysis charts its radar is drawn in
    // transparent colours, and the pizza is drawn on top in the postfix.
    private static void DrawPrefix(FMSpiderChart __instance)
    {
        try
        {
            var c = Classify(__instance);
            if (c == null || c.Mode == Mode.Original) return;
            Mute(__instance, c);
        }
        catch (Exception e) { Note("datahub: prefix failed: " + e.Message); }
    }

    private static void DrawPostfix(FMSpiderChart __instance, MeshGenerationContext context)
    {
        try
        {
            if (!Charts.TryGetValue(__instance.Pointer, out var c) || c.Mode != Mode.Pizza) return;
            HidePoints(__instance);
            Draw(__instance, context, c);
        }
        catch (Exception e) { Note("datahub: draw failed: " + e.Message); }
    }

    private sealed class Saved
    {
        public Color Outline, Axis, Ring, Fill;
        public Color[] Stroke, SeriesFill;
    }

    private static readonly Dictionary<IntPtr, Saved> SavedColours = new();

    private static void Mute(FMSpiderChart ch, Chart c)
    {
        if (!SavedColours.ContainsKey(c.Key))
        {
            SavedColours[c.Key] = new Saved
            {
                Outline = ch.m_chartOutlineColour, Axis = ch.m_chartAxisColour, Ring = ch.m_chartInnerRingColour, Fill = ch.m_chartFillColour,
                Stroke = ToArray(ch.m_seriesStrokeColours), SeriesFill = ToArray(ch.m_seriesFillColours),
            };
        }
        ch.m_chartOutlineColour = Color.clear;
        ch.m_chartAxisColour = Color.clear;
        ch.m_chartInnerRingColour = Color.clear;
        ch.m_chartFillColour = Color.clear;
        Clear(ch.m_seriesStrokeColours);
        Clear(ch.m_seriesFillColours);
    }

    private static void Unmute(FMSpiderChart ch, IntPtr key)
    {
        if (!SavedColours.TryGetValue(key, out var s)) return;
        ch.m_chartOutlineColour = s.Outline;
        ch.m_chartAxisColour = s.Axis;
        ch.m_chartInnerRingColour = s.Ring;
        ch.m_chartFillColour = s.Fill;
        Restore(ch.m_seriesStrokeColours, s.Stroke);
        Restore(ch.m_seriesFillColours, s.SeriesFill);
        SavedColours.Remove(key);
    }

    private static Color[] ToArray(Il2CppSystem.Collections.Generic.List<Color> l)
    {
        if (l == null) return null;
        var a = new Color[l.Count];
        for (int i = 0; i < a.Length; i++) a[i] = l[i];
        return a;
    }

    private static void Clear(Il2CppSystem.Collections.Generic.List<Color> l)
    {
        if (l == null) return;
        for (int i = 0; i < l.Count; i++) l[i] = Color.clear;
    }

    private static void Restore(Il2CppSystem.Collections.Generic.List<Color> l, Color[] a)
    {
        if (l == null || a == null) return;
        for (int i = 0; i < l.Count && i < a.Length; i++) l[i] = a[i];
    }

    private static void PointsPostfix(FMSpiderChart __instance)
    {
        try
        {
            if (Charts.TryGetValue(__instance.Pointer, out var c) && c.Mode != Mode.Original) HidePoints(__instance);
        }
        catch { }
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

    private static Chart Classify(FMSpiderChart chart)
    {
        var series = chart.m_dataSeriesList;
        if (series == null || series.Count == 0) return null;
        var dps = series[0]?.DataPoints;
        if (dps == null || dps.Count < 3) return null;
        int n = dps.Count;

        string sig = n + ":" + string.Join(",", Enumerable.Range(0, n).Select(i => dps[i].Label + "=" + dps[i].StatValue.ToString("R")));
        IntPtr key = chart.Pointer;
        if (Charts.TryGetValue(key, out var c) && c.Sig == sig) return c;
        if (Charts.Count > 400) Charts.Clear();

        c = new Chart { Sig = sig, N = n, Since = Time.realtimeSinceStartup, Subj = new float[n], Comp = new float[n], Min = new float[n], Max = new float[n], Neg = new bool[n] };
        Charts[key] = c;

        // Only charts whose data type offers the analysis fields (subject, comparison, min, max)
        // become pizzas. Attribute and key-attribute radars don't, and stay FM's.
        var first = dps[0]._DataRef_k__BackingField;
        string cls = AnalysisType(first);
        if (cls == null)
        {
            c.Mode = Mode.Original;
            Unmute(chart, key);
            Note($"datahub: radar with {n} points ({TypeName(first)}): left as FM's radar");
            return c;
        }

        c.Element = chart;
        c.Key = key;
        c.Cls = cls;
        c.Refs = Enumerable.Range(0, n).Select(i => dps[i]._DataRef_k__BackingField?.Pointer ?? IntPtr.Zero).ToArray();
        Queue.Add(c);
        return c;
    }

    private static PropertyID[] _need;

    private static string TypeName(IDataReference r)
    {
        if (r == null) return "no data";
        try { return IdentifierSet<ReferenceIdentifierSet, ReferenceID, ReferenceIDInfo>.Instance.GetInfo(r.ID)?.Name ?? "?"; }
        catch { return "?"; }
    }

    private static string AnalysisType(IDataReference r)
    {
        if (r == null) return null;
        var refs = IdentifierSet<ReferenceIdentifierSet, ReferenceID, ReferenceIDInfo>.Instance;
        var info = refs.GetInfo(r.ID);
        if (info == null) return null;
        if (_need == null)
        {
            var props = IdentifierSet<PropertyIdentifierSet, PropertyID, PropertyIDInfo>.Instance;
            _need = new[] { "SubjectStatValue", "ComparisonStatValue", "MinStatValue", "MaxStatValue", "IsNegativeVariableType" }
                .Select(n => props.GetID(Fm.Span(n))).ToArray();
        }
        foreach (var id in _need)
            if (!info.AcceptsProperty(id)) return null;
        return info.Name;
    }

    // Runs every frame from the plugin's Update, outside FM's drawing: asks FM for
    // each queued chart's values, and gives up on charts that never answer.
    public static void Tick(float now)
    {
        if (Queue.Count == 0) return;
        for (int q = Queue.Count - 1; q >= 0; q--)
        {
            var c = Queue[q];
            if (Charts.GetValueOrDefault(c.Key) != c) { Fm.Release(c.Handles); Queue.RemoveAt(q); continue; }
            if (!c.Issued) { c.Issued = true; Issue(c); }
            if (c.Mode != Mode.Pending) { Fm.Release(c.Handles); Queue.RemoveAt(q); continue; }
            if (now - c.Since > 3f)
            {
                c.Mode = Mode.Original;
                Note($"datahub: chart ({c.Cls}) gave {c.Answers}/{c.N * 5} values in 3 s, left as FM's radar");
                Fm.Release(c.Handles);
                Queue.RemoveAt(q);
                try { Unmute(c.Element, c.Key); c.Element.MarkDirtyRepaint(); } catch { }
            }
        }
    }

    private static void Issue(Chart c)
    {
        var got = new int[c.N];
        for (int i = 0; i < c.N; i++)
        {
            if (c.Refs[i] == IntPtr.Zero) { c.Mode = Mode.Original; Unmute(c.Element, c.Key); c.Element.MarkDirtyRepaint(); return; }
        }
        for (int i = 0; i < c.N; i++)
        {
            int idx = i;
            var src = Fm.AsTyped(new Il2CppSystem.Object(c.Refs[i]));
            void Ask(string field, Action<TypedValue> set)
            {
                c.Handles.Add(Fm.Request(src, field, v =>
                {
                    if (c != Charts.GetValueOrDefault(c.Key) || c.Mode != Mode.Pending) return; // the chart has moved on
                    set(v);
                    c.Answers++;
                    if (++got[idx] == 5 && got.All(g => g >= 5))
                    {
                        c.Mode = Mode.Pizza;
                        LogChart(c, c.Cls, c.Element);
                        c.Element.MarkDirtyRepaint();
                    }
                }));
            }
            Ask("SubjectStatValue", v => c.Subj[idx] = (float)(Fm.Num(v) ?? double.NaN));
            Ask("ComparisonStatValue", v => c.Comp[idx] = (float)(Fm.Num(v) ?? double.NaN));
            Ask("MinStatValue", v => c.Min[idx] = (float)(Fm.Num(v) ?? double.NaN));
            Ask("MaxStatValue", v => c.Max[idx] = (float)(Fm.Num(v) ?? double.NaN));
            Ask("IsNegativeVariableType", v => c.Neg[idx] = (v?.AsString() ?? "") is "True" or "true" or "1");
        }
    }

    private static void LogChart(Chart c, string cls, FMSpiderChart chart)
    {
        if (c.Logged || _logged >= 12) return;
        c.Logged = true;
        _logged++;
        var dps = chart.m_dataSeriesList[0].DataPoints;
        var parts = Enumerable.Range(0, c.N).Select(i =>
            $"{Fm.Text(dps[i].Label)}: {c.Subj[i]:0.##} avg {c.Comp[i]:0.##} [{c.Min[i]:0.##}..{c.Max[i]:0.##}]{(c.Neg[i] ? " lower-better" : "")} fm-norm {dps[i].NormalizedValue:0.##}");
        Out.Line($"datahub: pizza ({cls}, {chart.m_dataSeriesList.Count} series, r {chart.Radius:0} origin {chart.Origin} rect {chart.contentRect}, axis0 {(chart.m_axisDirections?.Count > 0 ? chart.m_axisDirections[0].ToString() : "-")}, axis1 {(chart.m_axisDirections?.Count > 1 ? chart.m_axisDirections[1].ToString() : "-")}) " + string.Join("; ", parts));
    }

    private static float Scaled(float v, float lo, float hi, bool neg)
    {
        if (float.IsNaN(v) || float.IsNaN(lo) || float.IsNaN(hi)) return 0.5f;
        if (lo > hi) (lo, hi) = (hi, lo);
        float t = hi - lo > 1e-6f ? (v - lo) / (hi - lo) : 0.5f;
        t = Mathf.Clamp01(t);
        return neg ? 1f - t : t;
    }

    private static void Draw(FMSpiderChart chart, MeshGenerationContext ctx, Chart c)
    {
        var rect = chart.contentRect;
        if (rect.width < 10 || rect.height < 10) return;
        // FM's own centre and radius for this chart (SIRadialChart), so FM's labels sit around the pizza
        // exactly as they sat around the radar. Fall back to the element's middle if FM hasn't set them.
        var centre = chart.Origin;
        if (!rect.Contains(centre)) centre = rect.center;
        float R = chart.Radius > 4 ? chart.Radius : Mathf.Min(rect.width, rect.height) * 0.4f;
        R = Mathf.Min(R, Mathf.Min(rect.width, rect.height) * 0.5f - 1);
        float r0 = Mathf.Max(3f, R * 0.12f);
        float half = 180f / c.N;
        float gap = R > 70 ? 1.2f : 1.8f;

        var axes = chart.m_axisDirections;
        var p = ctx.painter2D;

        for (int i = 0; i < c.N; i++)
        {
            float mid = axes != null && axes.Count == c.N ? Mathf.Atan2(axes[i].y, axes[i].x) * Mathf.Rad2Deg : -90f + i * 2 * half;
            float a0 = mid - half + gap, a1 = mid + half - gap;
            float ts = Scaled(c.Subj[i], c.Min[i], c.Max[i], c.Neg[i]);
            float tc = Scaled(c.Comp[i], c.Min[i], c.Max[i], c.Neg[i]);
            bool better = ts >= tc;

            Sector(p, centre, r0, R, a0, a1, Track);
            Sector(p, centre, r0, r0 + (R - r0) * Mathf.Max(ts, 0.04f), a0, a1, better ? Blue : Orange);

            float ra = r0 + (R - r0) * tc;
            p.strokeColor = Avg;
            p.lineWidth = R > 70 ? 2f : 1.5f;
            p.BeginPath();
            p.Arc(centre, ra, Angle.Degrees(a0), Angle.Degrees(a1));
            p.Stroke();
        }

        p.strokeColor = Ring;
        p.lineWidth = 1f;
        p.BeginPath();
        p.Arc(centre, R + 1.5f, Angle.Degrees(0), Angle.Degrees(360));
        p.Stroke();

        p.fillColor = Hub;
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

    private static int _notes;
    private static void Note(string s)
    {
        if (_notes++ < 40) Out.Line(s);
    }
}
