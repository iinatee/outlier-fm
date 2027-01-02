using System;
using System.Collections.Generic;

namespace Outlier;

// A right click on a player's Pkd box on Tactics (PickStays): when the rows stay as they are, and until when. No game types: tested in Outlier.Tests.
internal static class PickStaysRule
{
    internal const float Answers = 2f;           // seconds FM has to send the table anew after the order; what comes later isn't of it
    internal const float Leaves = 0.25f;         // the mouse is off the table for so long: it didn't just slip over its edge

    // May FM sort it now? Never under a mouse button that is held: a row may be on its way to the pitch. other: something else was changed (a swap, Undo, Quick Pick), and that is to be seen
    internal static bool Sorts(float off, bool held, bool other) => !held && (other || off >= Leaves);

    // FM sends the table anew after a change. The places its rows had, for the new list: for each row from the top, its number in the new list. None: that is another list, and FM is to sort it.
    // was: the same for the old list. same: is this one of the old list that one of the new. fresh: it came right after the click
    internal const int Others = 2;               // so many may have come or gone: the one that was clicked, and one put in his place
    internal static List<int> Places(IReadOnlyList<int> was, int old, int now, Func<int, int, bool> same, bool fresh, out int found)
    {
        found = 0;
        if (old == 0 || now == 0 || was.Count != old) return null;
        var to = new int[old]; var taken = new bool[now]; Array.Fill(to, -1);
        void Is(int i, int k) { to[i] = k; taken[k] = true; }
        for (int i = 0; i < Math.Min(old, now); i++) if (same(i, i)) { Is(i, i); found++; }              // FM mostly sends them in the order they were sent in before
        for (int i = 0; i < old; i++) { if (to[i] >= 0) continue; for (int k = 0; k < now; k++) if (!taken[k] && same(i, k)) { Is(i, k); found++; break; } }
        if (found < Math.Max(old, now) - Others && !(found == 0 && old == now && fresh)) return null;
        // what is left is who was clicked, and looks another now
        for (int i = 0; i < old; i++) if (to[i] < 0 && i < now && !taken[i]) Is(i, i);
        for (int i = 0, k = 0; i < old; i++) { if (to[i] >= 0) continue; while (k < now && taken[k]) k++; if (k < now) Is(i, k); }
        var all = new List<int>(now); var on = new bool[now];
        foreach (int i in was) { if (i < 0 || i >= old) return null; int k = to[i]; if (k < 0) continue; if (on[k]) return null; on[k] = true; all.Add(k); }
        for (int k = 0; k < now; k++) if (!on[k]) all.Add(k);
        return all;
    }
}
