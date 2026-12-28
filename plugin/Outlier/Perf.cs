using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using BepInEx;
using UnityEngine;

namespace Outlier;

// Outlier's own cost meter, so "never cumbersome" is measured, not guessed.
// Per frame it does two float stores and one small add per timed part. Once a minute it writes ONE line to
// BepInEx\outlier-probe\perf.tsv (never to the BepInEx log):
//   time, frames, fps p50, frame ms p95, frame ms max, hitches over 100 ms,
//   chart draws, chart ms total, chart ms max, plugin Update ms max,
//   and (0.7.63) Outlier's own ms per frame: average, p95, max, frames over 2 ms and over 4 ms, and its parts
//   ("top_parts": each part's total ms in the minute / its worst single frame, biggest total first, then any
//   other part that had a frame over 2 ms). The parts are Probe's (one per module) and the sub-parts some modules
//   time themselves ("hover-measure", "hover-build", "kf-build"). So a minute in game says where Outlier's time went without
//   spending the log's 50 KB budget.
//   0.7.79: then the minute's .NET collections (all, gen1 and up, gen2), the ones GcPace ran (count, total ms, longest
//   ms), the MB of .NET memory Outlier's parts allocated, and the five parts that allocated most (KB).
// It writes one warning line to probe.log only when Outlier's own work breaks
// its budget (docs/performance.md), at most once per 10 minutes.
internal static class Perf
{
    // Budgets for Outlier's own work (docs/performance.md).
    public const double ChartDrawMsMax = 2.0;     // one pizza, prefix + postfix
    public const double ChartDrawMsAvg = 0.5;
    public const double UpdateMsMax = 0.25;       // Runner.Update, all of Outlier's per-frame work

    private const int Cap = 32768;                // frames held per window (a minute at up to 500 a second)
    private static readonly float[] Frames = new float[Cap];
    private static readonly float[] Sorted = new float[Cap];
    private static int _n;
    private static float _windowStart = -1, _lastWarn = -1e9f;

    private static int _draws;
    private static long _drawTicks, _drawMaxTicks, _updMaxTicks, _updTicks;
    private static string _file;

    // 0.7.63: Outlier's own cost per frame (Runner.Update) and per part, for the minute's perf.tsv line.
    private static readonly float[] Costs = new float[Cap];
    private static readonly float[] CostSorted = new float[Cap];
    private sealed class Acc { public double Total, Max, Frame; public long Bytes; }
    private static readonly System.Collections.Generic.Dictionary<string, Acc> Parts = new();

    public static long Now() => Stopwatch.GetTimestamp();

    // Outlier's own time in the last frame, and its biggest part (0.7.64, for "screenfill:").
    private static float _lastMs, _lastPartMs;
    private static string _lastPart;
    public static float LastFrameMs => _lastMs;
    public static string LastFramePart => _lastPart != null && _lastPartMs >= 0.5f ? $"{_lastPart} {_lastPartMs:0.0}" : "";

    // A part's time in this frame (Probe.Run for each module; modules for their own sub-parts).
    public static void Part(string what, double ms)
    {
        if (!Parts.TryGetValue(what, out var a)) Parts[what] = a = new Acc();
        a.Total += ms;
        a.Frame += ms;
    }

    public static void PartSince(string what, long t0) => Part(what, Ms(Stopwatch.GetTimestamp() - t0));

    // 0.7.79: a part's time and the .NET memory it allocated (Probe.Run), for perf.tsv's alloc columns
    public static void Part(string what, double ms, long bytes)
    {
        if (!Parts.TryGetValue(what, out var a)) Parts[what] = a = new Acc();
        a.Total += ms;
        a.Frame += ms;
        a.Bytes += bytes;
    }

    public static void Chart(long start)
    {
        long d = Stopwatch.GetTimestamp() - start;
        _draws++;
        _drawTicks += d;
        if (d > _drawMaxTicks) _drawMaxTicks = d;
    }

    public static void Update(long start)
    {
        long d = Stopwatch.GetTimestamp() - start;
        _updTicks = d;
        if (d > _updMaxTicks) _updMaxTicks = d;
    }

    // beat: false for a frame in which only what moves went on
    public static void Frame(bool beat = true)
    {
        float t = Time.realtimeSinceStartup;
        // each part's worst single frame (a part may be timed more than once in a frame); the frame's biggest part kept
        // for ScreenTime (name and ms, no string made per frame)
        double best = 0; string bestName = null;
        foreach (var kv in Parts) { var a = kv.Value; if (a.Frame > a.Max) a.Max = a.Frame; if (a.Frame > best) { best = a.Frame; bestName = kv.Key; } a.Frame = 0; }
        if (beat) { _lastMs = (float)Ms(_updTicks); _lastPart = bestName; _lastPartMs = (float)best; }
        if (_windowStart < 0) { _windowStart = t; return; }
        if (_n < Cap) { Frames[_n] = Time.unscaledDeltaTime; Costs[_n] = (float)Ms(_updTicks); _n++; }
        if (t - _windowStart >= 60f) Flush(t);
    }

    private static double Ms(long ticks) => ticks * 1000.0 / Stopwatch.Frequency;

    private static void Flush(float t)
    {
        try
        {
            if (_n > 0)
            {
                Array.Copy(Frames, Sorted, _n);
                Array.Sort(Sorted, 0, _n);
                float p50 = Sorted[_n / 2], p95 = Sorted[Math.Min(_n - 1, (int)(_n * 0.95))], max = Sorted[_n - 1];
                int hitches = 0;
                for (int i = 0; i < _n; i++) if (Frames[i] > 0.1f) hitches++;
                double chartMs = Ms(_drawTicks), chartMax = Ms(_drawMaxTicks), updMax = Ms(_updMaxTicks);

                // Outlier's own ms per frame
                double costSum = 0;
                int over2 = 0, over4 = 0;
                for (int i = 0; i < _n; i++) { float k = Costs[i]; costSum += k; if (k > 2f) over2++; if (k > 4f) over4++; }
                Array.Copy(Costs, CostSorted, _n);
                Array.Sort(CostSorted, 0, _n);
                float cP95 = CostSorted[Math.Min(_n - 1, (int)(_n * 0.95))], cMax = CostSorted[_n - 1];
                var c = CultureInfo.InvariantCulture;
                string top = TopParts(c);

                if (_file == null)
                {
                    _file = Path.Combine(Out.Dir, "perf.tsv");
                    Out.File_(_file, $"# Outlier {Plugin.Version} {DateTime.Now:yyyy-MM-dd HH:mm}\n" +
                        "time\tframes\tfps_p50\tframe_ms_p95\tframe_ms_max\thitches_100ms\tchart_draws\tchart_ms_total\tchart_ms_max\tupdate_ms_max" +
                        "\toutlier_ms_avg\toutlier_ms_p95\toutlier_ms_max\tframes_over_2ms\tframes_over_4ms\ttop_parts" +
                        "\tnet_gc\tnet_gc1\tnet_gc2\tnet_gc_paced\tnet_gc_paced_ms\tnet_gc_paced_ms_max\talloc_mb\talloc_top_kb\n");
                }
                Out.Append(_file, string.Format(c, "{0:HH:mm:ss}\t{1}\t{2:0}\t{3:0.0}\t{4:0}\t{5}\t{6}\t{7:0.00}\t{8:0.00}\t{9:0.000}\t{10:0.000}\t{11:0.00}\t{12:0.0}\t{13}\t{14}\t{15}\t{16}\t{17}\n",
                    DateTime.Now, _n, p50 > 0 ? 1f / p50 : 0, p95 * 1000, max * 1000, hitches, _draws, chartMs, chartMax, updMax,
                    costSum / _n, cP95, cMax, over2, over4, top, GcPace.Window(), Alloc(c)));

                bool over = chartMax > ChartDrawMsMax || (_draws > 0 && chartMs / _draws > ChartDrawMsAvg) || updMax > UpdateMsMax;
                if (over && t - _lastWarn > 600f)
                {
                    _lastWarn = t;
                    Out.Line(string.Format(c, "perf: OVER BUDGET: chart max {0:0.00} ms (budget {1}), chart avg {2:0.00} ms (budget {3}), update max {4:0.000} ms (budget {5})",
                        chartMax, ChartDrawMsMax, _draws > 0 ? chartMs / _draws : 0, ChartDrawMsAvg, updMax, UpdateMsMax));
                }
            }
        }
        catch { }
        _n = 0; _draws = 0; _drawTicks = 0; _drawMaxTicks = 0; _updMaxTicks = 0;
        Parts.Clear();
        _windowStart = t;
    }

    // 0.7.79: "1.9<TAB>census 812 league 410 ...": MB the parts allocated in the minute, then the five that allocated most (KB)
    private static string Alloc(CultureInfo c)
    {
        long all = 0;
        var list = new System.Collections.Generic.List<(string K, long B)>();
        foreach (var kv in Parts) { all += kv.Value.Bytes; if (kv.Value.Bytes >= 1024) list.Add((kv.Key, kv.Value.Bytes)); }
        list.Sort((x, y) => y.B.CompareTo(x.B));
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < list.Count && i < 5; i++)
        {
            if (sb.Length > 0) sb.Append(' ');
            sb.Append(list[i].K).Append(' ').Append((list[i].B / 1024).ToString(c));
        }
        return (all / 1048576.0).ToString("0.0", c) + "\t" + (sb.Length == 0 ? "-" : sb.ToString());
    }

    // "census 41.2/0.9 expand 30.5/22.1 ...": the parts with the most time in the minute (total ms / worst frame ms),
    // then any other part with a frame over 2 ms; at most 12 parts.
    private static string TopParts(CultureInfo c)
    {
        var list = new System.Collections.Generic.List<(string K, Acc A)>();
        foreach (var kv in Parts) if (kv.Value.Total >= 0.05) list.Add((kv.Key, kv.Value));
        list.Sort((x, y) => y.A.Total.CompareTo(x.A.Total));
        var sb = new System.Text.StringBuilder();
        int n = 0;
        for (int i = 0; i < list.Count && n < 12; i++)
        {
            if (i >= 8 && list[i].A.Max <= 2.0) continue;
            if (sb.Length > 0) sb.Append(' ');
            sb.Append(list[i].K).Append(' ').Append(list[i].A.Total.ToString("0.0", c)).Append('/').Append(list[i].A.Max.ToString("0.0", c));
            n++;
        }
        return sb.Length == 0 ? "-" : sb.ToString();
    }
}
