using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// 0.8.1 (WTS idea 12, squad dashboard): the squad's leader boards on Key Findings, top three a board. Pure (no Unity or
// FM types), so the ranking and the boards-a-row rule are tested without the game.
internal static class Leaders
{
    public sealed class Entry
    {
        public string Name = "";
        public float V = float.NaN, Minutes;
    }

    // The n best by value (lowest first where lowerBetter); a missing value (NaN, infinity) never ranks. Ties go to the
    // player with more minutes, then by name, so the order never changes from one build to the next.
    public static List<Entry> Top(IEnumerable<Entry> entries, int n, bool lowerBetter = false)
    {
        var ok = entries.Where(e => e != null && !float.IsNaN(e.V) && !float.IsInfinity(e.V));
        var sorted = lowerBetter ? ok.OrderBy(e => e.V) : ok.OrderByDescending(e => e.V);
        return sorted.ThenByDescending(e => e.Minutes).ThenBy(e => e.Name, StringComparer.Ordinal).Take(n).ToList();
    }

    // Boards a row for content this wide, each needing at least `need` (its longest name whole): all n where they fit,
    // else as few rows as that takes with the boards spread evenly (8 boards with room for 5: rows of 4 and 4). Width 0
    // (not known yet): one row.
    public static int PerRow(int n, float width, float need, float gap)
    {
        if (n <= 1 || width <= 0f) return Math.Max(n, 1);
        int fit = Math.Max(1, (int)((width + gap) / (need + gap)));
        if (fit >= n) return n;
        int rows = (n + fit - 1) / fit;
        return (n + rows - 1) / rows;
    }
}
