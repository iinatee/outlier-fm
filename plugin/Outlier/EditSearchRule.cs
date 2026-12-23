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

    internal sealed class Item { public string Name, Of; public int At; }       // Of: FM's name for it; At: its place in the list
    internal sealed class Block { public string Head; public List<Item> Items = new(); }
    internal readonly record struct Part(int Block, int From, int Count);          // a piece of a block that stands in one column

    // Every condition of FM's list once, each in the first group that names it; one that no group has stands under "Other", so none is lost
    // under: the heading each has in FM's list, said beside the name where two have the same
    internal static List<Block> Sort(IReadOnlyList<string> list, IReadOnlyList<IReadOnlyList<string>> groups, IReadOnlyList<string> under = null)
    {
        var blocks = Groups.Select(g => new Block { Head = g }).Append(new Block { Head = Rest }).ToList();
        for (int i = 0; i < list.Count; i++)
        {
            string name = list[i];
            if (string.IsNullOrWhiteSpace(name)) continue;
            int at = blocks.Count - 1;
            for (int g = 0; g < groups.Count && g < Groups.Length; g++) if (groups[g] != null && groups[g].Contains(name)) { at = g; break; }
            string head = under != null && i < under.Count ? under[i] : "";
            bool twice = !string.IsNullOrWhiteSpace(head) && Enumerable.Range(0, list.Count).Any(k => k != i && list[k] == name);
            blocks[at].Items.Add(new Item { Name = twice ? $"{name} ({head})" : name, Of = name, At = i });
        }
        foreach (var b in blocks) b.Items = b.Items.OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        return blocks.Where(b => b.Items.Count > 0).ToList();
    }

    // Worth showing in place of FM's own list: nine of ten have a name, and most of them have a group. The rest are reached by a line
    // that opens FM's own list, so none is lost
    internal static bool Good(IReadOnlyList<string> list, List<Block> blocks)
    {
        int named = list.Count(s => !string.IsNullOrWhiteSpace(s)), sorted = blocks.Where(b => b.Head != Rest).Sum(b => b.Items.Count);
        return list.Count > 0 && named * 10 >= list.Count * 9 && blocks.Count(b => b.Head != Rest) >= 2 && sorted * 2 >= named;
    }

    // How it stands on the page: every name whole, a group in columns of its own while the page has the room, and else the groups on
    // from column to column. A column is as wide as its longest name, not as the longest of them all: FM has some 220 conditions on a
    // PC, 129 of them figures (his log of 0.15). Closer rows and smaller letters before a scroll bar.
    internal const float Head = 44f, BlockHead = 28f, Pad = 22f, Size = 14f, Small = 12.5f, Beside = 43f, Loose = 27f, Close = 22f, Least = 150f;   // Beside: a row's edge, padding and tick
    internal const int Low = 14;                                 // rows a column has before a group takes a second one
    internal sealed record Shape(List<List<Part>> Cols, float[] Widths, float Text, int Rows, float RowH, float High, bool Scrolls, bool Flows)
    {
        internal float Wide => Widths.Sum() + 18f + (Scrolls ? 14f : 0f);
    }

    // names: how wide each name is in letters of Size, by group
    internal static Shape Fit(IReadOnlyList<IReadOnlyList<float>> names, float pageW, float pageH)
    {
        var counts = names.Select(n => n.Count).ToList();
        int most = counts.DefaultIfEmpty(0).Max(), all = counts.Sum() + 2 * counts.Count;
        Shape At(bool flows, float rowH, float text, int rows, bool scrolls)
        {
            var cols = flows ? Flow(counts, rows) : Own(counts, rows);
            var wide = cols.Select(c => Math.Max(Least, c.Max(p => Enumerable.Range(p.From, p.Count).Max(i => names[p.Block][i])) * text / Size + Beside)).ToArray();
            return new Shape(cols, wide, text, rows, rowH, Head + (flows ? 0 : BlockHead) + rows * rowH + Pad, scrolls, flows);
        }
        bool Fits(Shape s) => s.Wide + 14f <= pageW;
        foreach (bool flows in new[] { false, true })
            foreach (float rowH in new[] { Loose, Close })
                foreach (float text in new[] { Size, Small })
                    for (int rows = Math.Min(Low, Math.Max(1, most)); rows <= (pageH - 8f - Head - (flows ? 0 : BlockHead) - Pad) / rowH && rows <= all; rows++)
                        if (At(flows, rowH, text, rows, false) is var s && Fits(s)) return s;
        for (int rows = Math.Max(1, (int)((pageH - 8f - Head - Pad) / Close)); ; rows++)
            if (At(true, Close, Small, rows, true) is var s && (Fits(s) || rows >= all)) return s;
    }

    // A group begins a column; its own are about equally long (13 in two are 7 and 6, not 12 and 1)
    private static List<List<Part>> Own(IReadOnlyList<int> counts, int rows)
    {
        var all = new List<List<Part>>();
        for (int b = 0; b < counts.Count; b++)
        {
            int n = counts[b], cols = Math.Max(1, (n + rows - 1) / rows), from = 0;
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

    // Did the press do it: FM's list of what is set grew
    internal enum Came { Wait, Yes, No }
    internal static Came Added(int before, int now, float since) => now > before ? Came.Yes : since > 1.2f ? Came.No : Came.Wait;

    // ---- the positions ----

    // FM's pitch (FMTacticsPanel, 27.2.1) keeps what was pressed in a memory of its own. A press adds to that, and all of it is
    // written to the search. The other way round nothing happens: after "Clear all" the pitch is dark and its memory is not, and the
    // next press brings every old position back. A search that was opened or loaded with positions in it has the opposite: the first
    // press writes that one alone. Here is what the memory must be, by what the search says; null: leave it.
    internal sealed class Memory
    {
        internal const float Answer = 0.6f;                      // for a press to reach the search
        private ulong _agreed, _panel;
        private float _since = -1f;
        private bool _said;

        internal ulong? Settle(ulong rule, ulong panel, float now)
        {
            if (rule != 0) _said = true;
            if (rule == panel) { _agreed = _panel = panel; _since = -1f; return null; }
            if (!_said) return null;                             // no position yet, or FM's answer can't be read: then nothing is dropped
            if (panel != _agreed)                                // a press the search hasn't answered
            {
                if (panel != _panel || _since < 0) { _panel = panel; _since = now; }
                if (now - _since < Answer) return null;
            }
            _agreed = _panel = rule; _since = -1f;
            return rule;
        }
    }

    // FM's bits for positions (PlayingDataFlags.PositionMask), in the order FM names them
    private static readonly (string Name, int R, int L, int C)[] Lines =
        { ("GK", 0, 0, 1), ("D", 4, 8, 16), ("WB", 32, 64, 0), ("DM", 0, 0, 128), ("M", 256, 512, 1024), ("AM", 2048, 4096, 8192), ("ST", 32768, 65536, 16384) };

    internal const int OnPitch = 1 | 4 | 8 | 16 | 32 | 64 | 128 | 256 | 512 | 1024 | 2048 | 4096 | 8192 | 16384 | 32768 | 65536;

    // "D (LC), WB (RL), DM", as on a player, in place of "Defender (Left, Centre), Wing-Back (Right, Left), Defensive Midfielder"
    internal static string Short(int mask)
    {
        var said = new List<string>();
        foreach (var (name, r, l, c) in Lines)
        {
            string sides = ((mask & r) != 0 ? "R" : "") + ((mask & l) != 0 ? "L" : "") + ((mask & c) != 0 ? "C" : "");
            if (sides != "") said.Add(name is "GK" or "DM" ? name : $"{name} ({sides})");
        }
        return string.Join(", ", said);
    }

    internal static string Picked(int n) => n == 0 ? "Any" : $"{n} picked";
}
