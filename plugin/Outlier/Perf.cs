using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using BepInEx;
using UnityEngine;

namespace Outlier;

// Outlier's own cost meter, so "never cumbersome" is measured, not guessed.
// Per frame it does one float store. Once a minute it writes ONE line to
// BepInEx\outlier-probe\perf.tsv (never to the BepInEx log):
//   time, frames, fps p50, frame ms p95, frame ms max, hitches over 100 ms,
//   chart draws, chart ms total, chart ms max, plugin Update ms max.
// It writes one warning line to probe.log only when Outlier's own work breaks
// its budget (docs/performance.md), at most once per 10 minutes.
internal static class Perf
{
    // Budgets for Outlier's own work (docs/performance.md).
    public const double ChartDrawMsMax = 2.0;     // one pizza, prefix + postfix
    public const double ChartDrawMsAvg = 0.5;
    public const double UpdateMsMax = 0.25;       // Runner.Update, all of Outlier's per-frame work

    private const int Cap = 8192;                 // frames held per window (about 2 min at 60 fps)
    private static readonly float[] Frames = new float[Cap];
    private static readonly float[] Sorted = new float[Cap];
    private static int _n;
    private static float _windowStart = -1, _lastWarn = -1e9f;

    private static int _draws;
    private static long _drawTicks, _drawMaxTicks, _updMaxTicks;
    private static readonly Stopwatch Sw = new();
    private static string _file;

    public static long Now() => Stopwatch.GetTimestamp();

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
        if (d > _updMaxTicks) _updMaxTicks = d;
    }

    public static void Frame()
    {
        float t = Time.realtimeSinceStartup;
        if (_windowStart < 0) { _windowStart = t; return; }
        if (_n < Cap) Frames[_n++] = Time.unscaledDeltaTime;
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

                if (_file == null)
                {
                    _file = Path.Combine(Out.Dir, "perf.tsv");
                    File.WriteAllText(_file, $"# Outlier {Plugin.Version} {DateTime.Now:yyyy-MM-dd HH:mm}\n" +
                        "time\tframes\tfps_p50\tframe_ms_p95\tframe_ms_max\thitches_100ms\tchart_draws\tchart_ms_total\tchart_ms_max\tupdate_ms_max\n");
                }
                var c = CultureInfo.InvariantCulture;
                File.AppendAllText(_file, string.Format(c, "{0:HH:mm:ss}\t{1}\t{2:0}\t{3:0.0}\t{4:0}\t{5}\t{6}\t{7:0.00}\t{8:0.00}\t{9:0.000}\n",
                    DateTime.Now, _n, p50 > 0 ? 1f / p50 : 0, p95 * 1000, max * 1000, hitches, _draws, chartMs, chartMax, updMax));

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
        _windowStart = t;
    }
}
