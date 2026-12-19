using System;
using System.Diagnostics;

namespace Outlier;

// 0.7.79 (0.7.78 in game, 19 Dec: single Outlier frames of 8-24 ms while reading the league, painting a table, opening
// the Data Hub, and some with no part over 2 ms at all). They are .NET gen0 collections, not Outlier's own work: every
// IL2CPP wrapper (each element, value or callback Outlier touches) has a finalizer, so a collection carries every
// wrapper made since the last one, and after several MB that took 7-24 ms in whatever frame tipped it.
// Collected little and often instead: once Outlier's runtime has made 1 MB more since the last collection, a gen0
// collection runs at the start of Outlier's frame (at most every 0.1 s), with about a MB of wrappers to finish, so
// about 1-2 ms. Counted as the part "gc" in perf.tsv; the runtime's own collections are counted beside them.
internal static class GcPace
{
    private const long Step = 1L << 20;       // bytes made since the last collection before one is run
    private const float MinGap = 0.1f;        // seconds between paced collections
    private static int _count = -1;           // gen0 collections when last looked
    private static long _base;                // bytes made (whole runtime) at the last collection
    private static float _at = -1f;
    private static int _notes;

    // Collections in this window (perf.tsv): paced ones and the runtime's own, and the longest paced one.
    public static int Paced, Natural;
    public static double PacedMsMax, PacedMsTotal;

    public static void Tick(float now)
    {
        int c = GC.CollectionCount(0);
        long made = GC.GetTotalAllocatedBytes(false);
        if (_count < 0) { _count = c; _base = made; return; }
        if (c != _count)
        {
            // the runtime collected on its own (its budget ran out between two of our frames' checks)
            Natural += c - _count;
            _count = c; _base = made;
            return;
        }
        if (made - _base < Step || now - _at < MinGap) return;
        double mb = (made - _base) / 1048576.0;
        long t0 = Stopwatch.GetTimestamp();
        GC.Collect(0, GCCollectionMode.Forced, true, false);
        double ms = (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;
        _at = now;
        _count = GC.CollectionCount(0);
        _base = GC.GetTotalAllocatedBytes(false);
        Paced++;
        PacedMsTotal += ms;
        if (ms > PacedMsMax) PacedMsMax = ms;
        if (_notes < 3) { _notes++; Out.Line($"gc: paced gen0 collection after {mb:0.0} MB: {ms:0.0} ms (then one each MB, at most every {MinGap:0.0} s)"); }
    }

    // perf.tsv: the window's collections, then a new window.
    public static string Window()
    {
        string s = $"{Paced + Natural}\t{Paced}\t{PacedMsMax:0.0}";
        Paced = Natural = 0; PacedMsMax = PacedMsTotal = 0;
        return s;
    }
}
