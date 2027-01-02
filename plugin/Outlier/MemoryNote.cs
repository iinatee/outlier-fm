using System;

namespace Outlier;

// After 0.58.2: FM's work at a Continue follows how much it holds in memory (ContinueManagerModule.ContinueGame clears it, going through all of it). In that run it held
// 857 MB after one Continue and 1,269 after the next, a quarter of an hour and some thirty pages later, and the log couldn't say with what it came. Looked at every two
// seconds: a line each time it holds 60 MB more or less than in the last one, with the page that is open. What is no longer used counts until FM clears it. Log: "memory:".
internal static class MemoryNote
{
    internal const int Step = 60, Most = 80;
    private static long _last = -1; private static float _at; private static int _notes;

    internal static bool Tells(long was, long now) => now >= 0 && (was < 0 || Math.Abs(now - was) >= Step);

    public static void Tick(float now)
    {
        if (now < _at || _notes >= Most) return;
        _at = now + 2f; long mb = Fm.MemoryMb;
        if (!Tells(_last, mb)) return;
        string page = Beneath.Page?.name ?? Beneath.Main()?.name ?? "";
        Out.Line($"memory: FM holds {mb} MB{(_last < 0 ? "" : $", {mb - _last:+0;-0}")}, Outlier's own side {GC.GetTotalMemory(false) >> 20} MB{(page == "" ? "" : $"; #{page} is open")}");
        _last = mb; _notes++;
    }
}
