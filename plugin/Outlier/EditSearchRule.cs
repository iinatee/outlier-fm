using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// Edit Search, "Add Condition" (EditSearch.cs): FM's one long list of conditions sorted into the groups FM's own console version of the
// page has for them, and the columns those stand in. No Unity types here (tests).
internal static class EditSearchRule
{
    // FM's names for the groups (personsearch.Conditions<name>FiltersAndCount), which are their headings too
    internal static readonly string[] Groups = { "Overview", "Personal", "Performance", "Career", "Stats" };
    internal const string Rest = "Other";

    internal sealed class Item { public string Name; public int At; }           // At: its place in FM's list
    internal sealed class Block { public string Head; public List<Item> Items = new(); }
    internal readonly record struct Part(int Block, int From, int Count);          // a piece of a block that stands in one column

    // Every condition of FM's list once, each in the first group that names it; one that no group has stands under "Other", so none is lost
    internal static List<Block> Sort(IReadOnlyList<string> list, IReadOnlyList<IReadOnlyList<string>> groups)
    {
        var blocks = Groups.Select(g => new Block { Head = g }).Append(new Block { Head = Rest }).ToList();
        for (int i = 0; i < list.Count; i++)
        {
            string name = list[i];
            if (string.IsNullOrWhiteSpace(name)) continue;
            int at = blocks.Count - 1;
            for (int g = 0; g < groups.Count && g < Groups.Length; g++) if (groups[g] != null && groups[g].Contains(name)) { at = g; break; }
            blocks[at].Items.Add(new Item { Name = name, At = i });
        }
        foreach (var b in blocks) b.Items = b.Items.OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        return blocks.Where(b => b.Items.Count > 0).ToList();
    }

    // Worth showing in place of FM's own list: every condition has a name, and most of them have a group
    internal static bool Good(IReadOnlyList<string> list, List<Block> blocks)
    {
        int named = list.Count(s => !string.IsNullOrWhiteSpace(s)), sorted = blocks.Where(b => b.Head != Rest).Sum(b => b.Items.Count);
        return list.Count > 0 && named == list.Count && blocks.Count(b => b.Head != Rest) >= 2 && sorted * 2 >= named;
    }

    // How many rows a column needs so that all blocks, each begun in a column of its own, stand in no more than `columns` of them
    internal static int Rows(IReadOnlyList<int> counts, int columns)
    {
        if (counts.Count == 0) return 0;
        int most = counts.Max();
        if (counts.Count > columns) return most;
        for (int r = 6; r < most; r++) if (counts.Sum(c => (c + r - 1) / r) <= columns) return r;
        return most;
    }

    // How it stands on the page. Every name whole: the longest in the size of the others where that costs no height, a little smaller
    // where it does. Then closer rows, and a scroll bar only when all that is not enough.
    internal const float Head = 44f, BlockHead = 28f, Pad = 22f, Size = 14f, Small = 12.5f, Beside = 48f, Loose = 27f, Close = 24f;   // Beside: a row's edge, padding and tick
    // Flows: the groups run on from column to column, for when a column each is too much for the page
    internal readonly record struct Shape(float Col, int Columns, int Rows, float RowH, float High, bool Scrolls, bool Flows);
    internal static Shape Fit(IReadOnlyList<int> counts, float longest, float pageW, float pageH)
    {
        float whole = Math.Clamp(longest + Beside, 178f, 330f), small = Math.Clamp(longest * Small / Size + Beside, 178f, 300f);
        Shape At(float col, float rowH, bool flows)
        {
            int columns = Math.Max(1, (int)((pageW - 40f) / col)), rows = flows ? FlowRows(counts, columns) : Rows(counts, columns);
            float high = Head + (flows ? 0 : BlockHead) + rows * rowH + Pad;
            return new Shape(col, columns, rows, rowH, high, high > pageH - 8f || !flows && counts.Count > columns, flows);
        }
        foreach (bool flows in new[] { false, true })
            foreach (float rowH in new[] { Loose, Close })
                foreach (float col in new[] { whole, small }) { var s = At(col, rowH, flows); if (!s.Scrolls) return s; }
        return At(small, Close, true);
    }

    // The columns, from left to right, each with what stands in it from the top
    internal static List<List<Part>> Columns(IReadOnlyList<int> counts, Shape fit)
    {
        if (fit.Flows) return Flow(counts, fit.Rows);
        // a group's own columns are about equally long (13 in two are 7 and 6, not 12 and 1)
        var all = new List<List<Part>>();
        for (int b = 0; b < counts.Count; b++)
        {
            int n = counts[b], rows = Math.Max(1, fit.Rows), cols = Math.Max(1, (n + rows - 1) / rows), from = 0;
            for (int c = 0; c < cols; c++) { int take = (n - from + cols - c - 1) / (cols - c); all.Add(new() { new Part(b, from, take) }); from += take; }
        }
        return all;
    }

    // One group after the other. A heading takes two rows (one of them the gap above it; at the top of a column, one) and never
    // stands at the foot of a column with fewer than two of its own under it
    private static List<List<Part>> Flow(IReadOnlyList<int> counts, int rows)
    {
        var all = new List<List<Part>> { new() };
        int left = rows;
        for (int b = 0; b < counts.Count; b++)
            for (int from = 0; from < counts[b];)
            {
                bool top = all[^1].Count == 0;
                int head = from > 0 ? 0 : top ? 1 : 2;
                if (!top && left < head + Math.Min(from > 0 ? 1 : 2, counts[b] - from)) { all.Add(new()); left = rows; continue; }
                int take = Math.Max(1, Math.Min(counts[b] - from, left - head));
                all[^1].Add(new Part(b, from, take));
                left -= head + take; from += take;
            }
        return all;
    }

    private static int FlowRows(IReadOnlyList<int> counts, int columns)
    {
        int r = 6, most = counts.Sum() + 2 * counts.Count;
        while (r < most && Flow(counts, r).Count > columns) r++;
        return r;
    }

    // Did the press do it: FM's list of what is set grew
    internal enum Came { Wait, Yes, No }
    internal static Came Added(int before, int now, float since) => now > before ? Came.Yes : since > 1.2f ? Came.No : Came.Wait;
}
