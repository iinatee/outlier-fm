using System;
using System.Diagnostics;
using System.Globalization;
using System.Runtime;

namespace Outlier;

// 0.7.79 (0.7.78 in game, 19 Dec: single Outlier frames of 8-24 ms while reading the league, painting a table, opening
// the Data Hub, and some with no part over 2 ms at all). They are .NET gen0 collections, not Outlier's own work: every
// IL2CPP wrapper (each element, value or callback Outlier touches) has a finalizer, so a collection carries every
// wrapper made since the last one, and after several MB that took 7-24 ms in whatever frame tipped it.
// Collected little and often instead: once Outlier's runtime has made 1 MB more since the last collection, a gen0
// collection runs at the start of Outlier's frame (at most every 0.1 s), with about a MB of wrappers to finish.
// The call is non-blocking (code review before shipping): a blocking one waits for a background collection that is
// already running, to its end (tens to hundreds of ms). Non-blocking, it does nothing while one runs and is tried
// again 0.1 s later; otherwise the gen0 collection runs as before (the runtime may make it a gen1 or start a
// background gen2, as it does with its own). Timed as the part "gc"; perf.tsv counts every collection by generation.
// 0.7.83 (0.7.82 in game, 19 Dec: one paced collection the runtime made a full blocking gen2 took 41.5 ms, while the
// league was read after the save loaded): the runtime is asked for sustained low latency, under which it runs gen2
// collections in the background (alongside the game) and blocks for a full one only when memory runs short. It
// covers only the plugins' .NET runtime, not the game's own collector.
internal static class GcPace
{
    private const long Step = 1L << 20;       // bytes made since the last collection before one is run
    private const float MinGap = 0.1f;        // seconds between paced collections (or tries)
    private const double SlowMs = 3.0;        // a paced collection this long is logged (5 at most)
    private static int _count = -1;           // collections (CollectionCount(0) counts every one) when last looked
    private static long _base;                // bytes made (whole runtime) at the last collection
    private static float _at = -1f;
    private static int _notes, _slowNotes, _skipNotes;
    private static int _w0 = -1, _w1, _w2;    // collections (gen0+, gen1+, gen2) at the start of the perf.tsv window

    // This window's paced collections and their time.
    public static int Paced;
    public static double PacedMsMax, PacedMsTotal;
    // The paced collection's time in this frame (0 when none ran): Probe keeps it out of the slow-frame threshold.
    public static double FrameMs;

    public static void Tick(float now)
    {
        FrameMs = 0;
        int c = GC.CollectionCount(0);
        long made = GC.GetTotalAllocatedBytes(false);
        if (_count < 0)
        {
            _count = c; _base = made;
            _w0 = c; _w1 = GC.CollectionCount(1); _w2 = GC.CollectionCount(2);
            var was = GCSettings.LatencyMode;
            try { GCSettings.LatencyMode = GCLatencyMode.SustainedLowLatency; } catch { }
            Out.Line($"gc: latency mode {GCSettings.LatencyMode} (was {was}; {(GCSettings.IsServerGC ? "server" : "workstation")} collector)");
            return;
        }
        // the runtime collected on its own (its budget ran out between two of these checks)
        if (c != _count) { _count = c; _base = made; return; }
        if (made - _base < Step || now - _at < MinGap) return;
        // not in the middle of a fade: 2 ms of a frame's 5.6 can be seen there. What has piled up by then is still short to clear
        if (Probe.Fading && made - _base < 2 * Step) return;
        _at = now;
        double mb = (made - _base) / 1048576.0;
        int c1 = GC.CollectionCount(1), c2 = GC.CollectionCount(2);
        long t0 = Stopwatch.GetTimestamp();
        GC.Collect(0, GCCollectionMode.Forced, false);
        double ms = (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;
        int after = GC.CollectionCount(0);
        if (after == c)
        {
            // a background collection is running: nothing was done; _base kept, so it is tried again after MinGap
            if (_skipNotes++ < 2) Out.Line($"gc: paced collection skipped while a background collection runs ({mb:0.0} MB waiting)");
            return;
        }
        int gen = GC.CollectionCount(2) != c2 ? 2 : GC.CollectionCount(1) != c1 ? 1 : 0;
        _count = after;
        _base = GC.GetTotalAllocatedBytes(false);
        Paced++;
        PacedMsTotal += ms;
        if (ms > PacedMsMax) PacedMsMax = ms;
        FrameMs = ms;
        if (_notes < 3) { _notes++; Out.Line($"gc: paced collection (gen{gen}) after {mb:0.0} MB: {ms:0.0} ms (then one each MB, at most every {MinGap:0.0} s)"); }
        else if (ms > SlowMs && _slowNotes < 5) { _slowNotes++; Out.Line($"gc: slow paced collection (gen{gen}) after {mb:0.0} MB: {ms:0.0} ms"); }
    }

    // perf.tsv: the window's collections (all, gen1 and up, gen2), the paced ones (count, total ms, longest ms), then a new window.
    public static string Window()
    {
        var ci = CultureInfo.InvariantCulture;
        int c0 = GC.CollectionCount(0), c1 = GC.CollectionCount(1), c2 = GC.CollectionCount(2);
        string s = (_w0 < 0 ? "-\t-\t-" : (c0 - _w0).ToString(ci) + "\t" + (c1 - _w1).ToString(ci) + "\t" + (c2 - _w2).ToString(ci))
            + "\t" + Paced.ToString(ci) + "\t" + PacedMsTotal.ToString("0.0", ci) + "\t" + PacedMsMax.ToString("0.0", ci);
        _w0 = c0; _w1 = c1; _w2 = c2;
        Paced = 0; PacedMsMax = PacedMsTotal = 0;
        return s;
    }
}
