using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Outlier;

// What the pages of Create New Tactic show (TacticSetup.cs), worked out without FM: a picture for each tactical style, the places of each
// formation FM offers, the best eleven of a squad for them, and who stands elsewhere without the ball.
internal static class TacticSetupRule
{
    // ---- the styles --------------------------------------------------------------------------------------------------------------------------

    // On a pitch of 100 by 150, attacking upwards. Zone: where the style wants the game (from, to); Men; Ways: lines, and what each is by a letter
    // of Kinds: b the ball, r a run, p pressing. Good and Bad: one strength and one weakness, FM's own of the style in a few words
    internal sealed class Style { public string Name, Kinds, Good, Bad; public (float From, float To)? Zone; public float[] Men; public float[][] Ways; }

    private static Style S(string name, string good, string bad, (float, float)? zone, string kinds, float[] men, params float[][] ways) =>
        new() { Name = name, Good = good, Bad = bad, Kinds = kinds, Zone = zone, Men = men, Ways = ways };

    // by FM's number (TacticalStyles). None for a blank tactic: it has no way of playing yet
    private static readonly Dictionary<int, Style> Styles = new()
    {
        [0] = S("Control Possession", "Keeps possession and dictates play", "Risky passes out of defence", (45, 105), "bbbb", new float[] { 50, 118, 28, 104, 72, 104, 50, 84, 26, 66, 74, 66, 50, 46 },
            new float[] { 50, 118, 28, 104 }, new float[] { 28, 104, 50, 84 }, new float[] { 50, 84, 74, 66 }, new float[] { 74, 66, 50, 46 }),
        [1] = S("Gegenpress", "Wins the ball high up the pitch", "Very tiring for the players", (12, 62), "ppppp", new float[] { 50, 28, 26, 36, 74, 36, 38, 54, 62, 54, 50, 74 },
            new float[] { 50, 46, 50, 32 }, new float[] { 22, 58, 25, 41 }, new float[] { 78, 58, 75, 41 }, new float[] { 36, 72, 38, 59 }, new float[] { 64, 72, 62, 59 }),
        [2] = S("Tiki-Taka", "Dominates possession", "Needs very high technical quality", (30, 100), "bbbbb", new float[] { 50, 100, 34, 88, 66, 88, 50, 74, 32, 60, 68, 60, 50, 44 },
            new float[] { 50, 100, 66, 88 }, new float[] { 66, 88, 50, 74 }, new float[] { 50, 74, 32, 60 }, new float[] { 32, 60, 50, 44 }, new float[] { 50, 44, 68, 60 }),
        [3] = S("Vertical Tiki-Taka", "Quick combinations in the middle", "Can get congested in tight spaces", (34, 116), "bbbr", new float[] { 50, 120, 40, 96, 60, 96, 44, 70, 56, 70, 50, 42 },
            new float[] { 50, 120, 40, 96 }, new float[] { 40, 96, 56, 70 }, new float[] { 56, 70, 50, 44 }, new float[] { 50, 42, 50, 20 }),
        [4] = S("Wing Play", "Regular supply of crosses", "Weak against tall defences", null, "rrbb", new float[] { 14, 92, 86, 92, 50, 34, 38, 42 },
            new float[] { 14, 90, 14, 30 }, new float[] { 86, 90, 86, 30 }, new float[] { 16, 26, 23, 23, 30, 22, 37, 23, 44, 26 }, new float[] { 84, 26, 77, 23, 70, 22, 63, 23, 56, 26 }),
        [5] = S("Route One", "Quick pressure on the defence", "Relies on strong forwards", null, "brr", new float[] { 50, 132, 50, 38, 34, 46, 66, 46 },
            new float[] { 50, 128, 50, 46 }, new float[] { 34, 44, 30, 22 }, new float[] { 66, 44, 70, 22 }),
        [6] = S("Fluid Counter-Attack", "Unpredictable on the counter", "Weak against defensive teams", (92, 136), "rrb", new float[] { 30, 122, 50, 126, 70, 122, 38, 104, 62, 104, 50, 84 },
            new float[] { 38, 100, 29.5f, 84, 25, 68, 24, 52, 26, 36 }, new float[] { 62, 100, 70.5f, 84, 75, 68, 76, 52, 74, 36 }, new float[] { 50, 80, 53, 66, 54, 53, 53, 41, 50, 30 }),
        [7] = S("Direct Counter-Attack", "Attacks with speed and directness", "Less possession", (92, 136), "br", new float[] { 30, 122, 50, 126, 70, 122, 38, 104, 62, 104, 50, 76 },
            new float[] { 38, 100, 62, 60 }, new float[] { 50, 72, 50, 28 }),
        [8] = S("Catenaccio", "Little space for the opponent", "Creates fewer chances", (100, 140), "r", new float[] { 50, 134, 26, 120, 42, 122, 58, 122, 74, 120, 36, 104, 64, 104, 50, 70 }, new float[] { 50, 66, 50, 34 }),
        [9] = S("Park The Bus", "Hard to counter-attack", "Much less possession", (108, 143), "", new float[] { 20, 130, 35, 132, 50, 133, 65, 132, 80, 130, 22, 114, 38, 115, 54, 115, 70, 114, 50, 94 }),
    };
    internal static Style StyleOf(int id) => Styles.TryGetValue(id, out var s) ? s : null;

    // ---- the formations ----------------------------------------------------------------------------------------------------------------------

    // A line of a formation: "4" four in the middle, "w2" two with one on each side of them, "l1" and "r1" with one on that side alone

    private static int[] Men(string back, string deep, string mid, string high, int front)
    {
        var o = new List<int> { 1 };
        void Line(string s, int middle, int right, int left)
        {
            if (s == "") return;
            char c = s[0]; int n = int.Parse(char.IsDigit(c) ? s : s.Substring(1));
            if (c is 'w' or 'r') o.Add(right);
            for (int i = 0; i < n; i++) o.Add(middle);
            if (c is 'w' or 'l') o.Add(left);
        }
        // a back line: four and five have full backs, "5w" wing backs, two and three none
        if (back == "5w") Line("w3", 16, 32, 64); else if (back is "4" or "5") Line("w" + (int.Parse(back) - 2), 16, 4, 8); else Line(back, 16, 4, 8);
        Line(deep, 128, 0, 0); Line(mid, 1024, 256, 512); Line(high, 8192, 2048, 4096);
        for (int i = 0; i < front; i++) o.Add(16384);
        return o.ToArray();
    }

    // by FM's number (Formation), as its own names for them say; the few its names leave open are not here
    private static readonly Dictionary<int, int[]> Known = new()
    {
        [2] = Men("5w", "", "3", "", 2), [3] = Men("4", "", "w2", "", 2), [4] = Men("4", "1", "2", "w0", 1), [5] = Men("4", "", "2", "w0", 2), [6] = Men("3", "", "w3", "", 2),
        [7] = Men("4", "1", "2", "1", 2), [8] = Men("4", "", "w3", "", 1), [9] = Men("3", "", "w2", "w0", 1), [10] = Men("3", "", "w2", "1", 2), [11] = Men("3", "", "w2", "2", 1),
        [12] = Men("4", "", "3", "2", 1), [14] = Men("4", "", "3", "1", 2), [15] = Men("5w", "1", "2", "1", 1), [16] = Men("4", "", "w2", "1", 1), [18] = Men("4", "", "2", "3", 1),
        [19] = Men("4", "1", "3", "1", 1), [20] = Men("4", "1", "3", "", 2), [21] = Men("4", "", "2", "w1", 1), [22] = Men("4", "2", "w0", "", 2), [24] = Men("4", "2", "", "2", 2),
        [25] = Men("3", "1", "w1", "1", 2), [26] = Men("4", "1", "2", "", 3), [27] = Men("4", "1", "2", "2", 1), [28] = Men("4", "2", "", "w0", 2), [29] = Men("4", "2", "", "w1", 1),
        [30] = Men("5w", "1", "2", "", 2), [31] = Men("3", "2", "w0", "2", 1), [32] = Men("4", "1", "w2", "", 1), [33] = Men("4", "2", "w0", "1", 1), [34] = Men("3", "2", "w1", "", 2),
        [35] = Men("3", "2", "w0", "w0", 1), [36] = Men("4", "", "3", "", 3), [37] = Men("4", "", "2", "w0", 2), [38] = Men("5", "", "w2", "", 1), [39] = Men("4", "1", "2", "", 3),
        [40] = Men("4", "2", "", "3", 1), [41] = Men("5w", "", "2", "1", 2), [42] = Men("5", "1", "2", "", 2), [43] = Men("2", "", "w1", "w0", 3), [44] = Men("2", "", "w2", "w0", 2),
        [45] = Men("3", "", "2", "w0", 3), [46] = Men("3", "", "w1", "w0", 2), [47] = Men("5", "", "2", "", 3), [50] = Men("4", "1", "l2", "r0", 1), [51] = Men("4", "2", "", "w2", 0),
        [52] = Men("4", "1", "w1", "", 2), [53] = Men("4", "1", "r2", "l0", 1), [56] = Men("5w", "1", "3", "", 1), [57] = Men("5", "2", "w0", "", 1), [59] = Men("5w", "", "2", "2", 1),
        [60] = Men("3", "1", "w2", "", 2), [61] = Men("5w", "", "2", "w0", 1), [62] = Men("4", "", "2", "2", 2), [63] = Men("3", "2", "w0", "", 3), [64] = Men("5w", "2", "", "1", 2), [65] = Men("3", "2", "", "w2", 1),
        [66] = Men("5", "2", "", "1", 2), [67] = Men("5", "2", "", "2", 1), [68] = Men("5", "2", "", "w0", 1), [69] = Men("5", "", "3", "", 2),
    };
    internal static IEnumerable<int> Numbers => Known.Keys;

    // "4-2-3-1 DM AM Wide": 4, 2, 3, 1; empty for a name without them
    internal static int[] Digits(string name)
    {
        var m = Regex.Match(name ?? "", @"\d(\s?[-\u2010-\u2013]\s?\d)+");
        return m.Success ? m.Value.Where(char.IsDigit).Select(c => c - '0').ToArray() : Array.Empty<int>();
    }

    // Whether the places can be what the name counts: its lines are ours, or two of ours beside each other as one ("4-4-2" of a team with two
    // holding midfielders). A diamond's are counted by some as one line of four
    internal static bool Fits(int[] masks, int[] digits)
    {
        if (masks == null || masks.Length != 11) return false;
        if (digits.Length == 0) return true;
        var lines = Spots.Shape(masks).Split('-').Select(int.Parse).ToArray();
        int at = 0;
        foreach (int d in digits)
        {
            int n = 0;
            while (at < lines.Length && n < d) n += lines[at++];
            if (n != d) return false;
        }
        return at == lines.Length;
    }

    // The eleven positions of a formation; null where its name counts otherwise, or none are known
    internal static int[] Places(int id, string name) => Known.TryGetValue(id, out var m) && Fits(m, Digits(name)) ? m : null;

    // For its card: across and down (0 to 1, attacking upwards), by the positions, else by the name's own lines, evenly spread; null: neither says
    internal static (float X, float Y)[] Dots(int id, string name)
    {
        if (Places(id, name) is { } m) return Spots.Place(m).Select(p => (p.X, p.Y)).ToArray();
        var d = Digits(name);
        if (d.Sum() != 10) return null;
        var o = new List<(float, float)> { (0.5f, 0.915f) };
        for (int r = 0; r < d.Length; r++)
            for (int i = 0; i < d[r]; i++)
                o.Add((d[r] == 1 ? 0.5f : 0.5f + (i / (d[r] - 1f) - 0.5f) * Math.Min(0.77f, 0.26f * (d[r] - 1)), 0.72f - r * (0.59f / Math.Max(1, d.Length - 1))));
        return o.ToArray();
    }

    // ---- the squad ---------------------------------------------------------------------------------------------------------------------------

    internal sealed class Person { public Named P = new(); public int Can, Best; public double Stars = double.NaN; public bool Known => P.Is && Can != 0; }

    private static readonly (int Bit, float Row, float Side)[] Grid =
    {
        (4, 1, 1), (8, 1, -1), (16, 1, 0), (32, 2, 1), (64, 2, -1), (128, 3, 0), (256, 4, 1), (512, 4, -1), (1024, 4, 0), (2048, 5, 1), (4096, 5, -1), (8192, 5, 0), (16384, 6, 0),
    };
    // how far two positions lie apart: 0 the same, about 1 beside each other
    private static double Apart(int a, int b)
    {
        if (a == b) return 0;
        if (a == 1 || b == 1) return 50;
        var p = Array.Find(Grid, g => g.Bit == a); var q = Array.Find(Grid, g => g.Bit == b);
        return p.Bit == 0 || q.Bit == 0 ? 9 : Math.Abs(p.Row - q.Row) + 1.6 * Math.Abs(p.Side - q.Side);
    }

    // What a player is worth in a position: their stars, less for one they don't play, by how far the nearest they do play is
    internal static double Worth(Person p, int mask)
    {
        mask = Spots.Plain(mask); double stars = double.IsNaN(p.Stars) ? 1 : p.Stars;
        if ((p.Can & mask) != 0) return 10 + stars + (p.Best == mask ? 0.3 : 0);
        double near = 50;
        foreach (var g in Grid) if ((p.Can & g.Bit) != 0) near = Math.Min(near, Apart(g.Bit, mask));
        if ((p.Can & 1) != 0 || mask == 1) near = 50;
        return stars - 2 * near;
    }

    // The best eleven for these positions, each player once: the choice with the most worth in all, not the best man for each place in turn.
    // Null in a place nobody is left for, or that only somebody of another trade could take
    internal static Person[] Eleven(IReadOnlyList<Person> squad, IReadOnlyList<int> masks)
    {
        var o = new Person[masks.Count];
        var all = squad.Where(p => p.Known).ToList();
        if (all.Count == 0) return o;
        int cols = Math.Max(all.Count, masks.Count);
        var got = Assign(masks.Count, cols, (i, j) => j < all.Count ? -Worth(all[j], masks[i]) : 40);
        for (int i = 0; i < o.Length; i++) if (got[i] < all.Count && Worth(all[got[i]], masks[i]) > -40) o[i] = all[got[i]];
        return o;
    }

    // The squad's eleven best: the best keeper and the ten best of the others, by stars. Where several share the last place all of them are in,
    // for nothing says which is better. Sure: those who are in whoever shares it
    internal static (HashSet<Person> All, List<Person> Sure) Best(IEnumerable<Person> squad)
    {
        var all = new HashSet<Person>(); var sure = new List<Person>(); static double Of(Person p) => double.IsNaN(p.Stars) ? 0 : p.Stars;
        foreach (var part in squad.Where(p => p.Known).GroupBy(p => (p.Can & 1) != 0))
        {
            var o = part.OrderByDescending(Of).ToList(); int most = part.Key ? 1 : 10; double last = Of(o[Math.Min(most, o.Count) - 1]);
            var got = o.Where(p => Of(p) >= last).ToList(); all.UnionWith(got); sure.AddRange(got.Count <= most ? got : got.Where(p => Of(p) > last));
        }
        return (all, sure);
    }
    internal static bool Natural(Person p, int mask) => p != null && (p.Can & Spots.Plain(mask)) != 0;

    // How a formation suits the squad (Nathan 25 Dec 20:06, on 0.34, where every card said "11 of 11": "doesn't really make sense. Give me an
    // /11"): how many of its places are filled by one of the eleven best in a position of his own, and which of the best have no place
    internal static (int In, List<Person> Left) Suits(IReadOnlyList<Person> men, IReadOnlyList<int> masks, IEnumerable<Person> squad)
    {
        var (all, sure) = Best(squad);
        return (Enumerable.Range(0, masks.Count).Count(i => Natural(men[i], masks[i]) && all.Contains(men[i])), sure.Where(p => !men.Contains(p)).OrderByDescending(p => p.Stars).ToList());
    }
    // Without the ball: how many of the same eleven stand in a position of their own
    internal static int Own(IReadOnlyList<Person> men, IReadOnlyList<int> masks) => Enumerable.Range(0, masks.Count).Count(i => Natural(men[i], masks[i]));

    // "4-2-3-1 DM Wide" is "4-2-3-1" and "DM Wide"; a name without figures is whole
    internal static (string Lines, string Kind) Halves(string name)
    {
        var m = Regex.Match(name ?? "", @"^\s*(\d(?:\s?[-\u2010-\u2013]\s?\d)+)(?:\s+(.*))?$");
        return m.Success ? (m.Groups[1].Value.Replace(" ", ""), m.Groups[2].Value.Trim()) : ((name ?? "").Trim(), "");
    }

    // How many of the eleven change position between the two
    internal static int Moves(IReadOnlyList<int> with, IReadOnlyList<int> without) => Enumerable.Range(0, with.Count).Count(i => Spots.Name(with[i]) != Spots.Name(without[i]));

    // How many can play there, up to four
    internal const int MostDepth = 4;
    internal static int Depth(IEnumerable<Person> squad, int mask) => Math.Min(MostDepth, squad.Count(p => p.Known && (p.Can & Spots.Plain(mask)) != 0));

    // The same positions, each of two or three alike with the side it stands on: so it keeps its place when they are put in another order
    internal static int[] Sided(IReadOnlyList<int> masks)
    {
        var at = Spots.Place(masks);
        return masks.Select((m, i) => Spots.Line(m).Side != 0 ? m : Spots.Plain(m) | (at[i].X < 0.49f ? Spots.LeftOf : at[i].X > 0.51f ? Spots.RightOf : 0)).ToArray();
    }

    // Each of the eleven's position without the ball: the keeper stays, and all the others together go as short a way as can be
    internal static int[] Partner(IReadOnlyList<int> with, IReadOnlyList<int> without)
    {
        var a = Spots.Place(with); var b = Spots.Place(without); var sided = Sided(without);
        return Assign(with.Count, without.Count, (i, j) =>
        {
            if (Spots.Plain(with[i]) == 1 || Spots.Plain(without[j]) == 1) return Spots.Plain(with[i]) == Spots.Plain(without[j]) ? 0 : 1e6;
            double x = (a[i].X - b[j].X) * 1.0, y = (a[i].Y - b[j].Y) * 1.3; return x * x + y * y;
        }).Select(j => sided[j]).ToArray();
    }

    // Rows to columns at the least cost in all (the Hungarian method); no more rows than columns
    internal static int[] Assign(int rows, int cols, Func<int, int, double> cost)
    {
        var u = new double[rows + 1]; var v = new double[cols + 1]; var of = new int[cols + 1]; var way = new int[cols + 1];
        for (int i = 1; i <= rows; i++)
        {
            of[0] = i; int j0 = 0;
            var least = new double[cols + 1]; Array.Fill(least, double.PositiveInfinity); var used = new bool[cols + 1];
            do
            {
                used[j0] = true; int i0 = of[j0], j1 = 0; double delta = double.PositiveInfinity;
                for (int j = 1; j <= cols; j++)
                {
                    if (used[j]) continue;
                    double c = cost(i0 - 1, j - 1) - u[i0] - v[j];
                    if (c < least[j]) { least[j] = c; way[j] = j0; }
                    if (least[j] < delta) { delta = least[j]; j1 = j; }
                }
                for (int j = 0; j <= cols; j++) if (used[j]) { u[of[j]] += delta; v[j] -= delta; } else least[j] -= delta;
                j0 = j1;
            } while (of[j0] != 0);
            do { int j1 = way[j0]; of[j0] = of[j1]; j0 = j1; } while (j0 != 0);
        }
        var o = new int[rows];
        for (int j = 1; j <= cols; j++) if (of[j] != 0) o[of[j] - 1] = j - 1;
        return o;
    }
}
