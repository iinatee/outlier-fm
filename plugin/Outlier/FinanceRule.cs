using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Outlier;

// 28 Dec 2026, the playtest of 0.48.2: on Finances the table beside the ring stayed on this month while the ring was on the season (£805,833 of
// gate receipts beside £330.52M), and the ring's key had "Other" twice, FM's own item of that name and the rest of the ring. FM's table is bound
// to this month for good, so Outlier has one in its place that goes with the ring. What both say, out of FM's rows. No game types: tested.
internal static class FinanceRule
{
    // An item of FM's breakdown: its name, its amount in FM's own money, and FM's short text for it ("£5.86M")
    internal readonly record struct Kind(string Name, double V, string Said);
    // A row of the table. Total: the whole amount, Short: the same as short amounts are written. Share: of the whole, 0 to 1. Change: of the share since the period before; NaN when that isn't known
    internal readonly record struct Row(string Name, string Total, string Short, double Share, double Change);

    internal const int Most = 6;      // slices of a ring

    // FM's items without a total among them: that would count everything twice
    internal static List<Kind> Items(IEnumerable<Kind> all)
    {
        var l = all.Where(x => x.Name != "" && !x.Name.StartsWith("Total", StringComparison.OrdinalIgnoreCase)).ToList();
        if (l.Count < 3) return l;
        int big = 0; for (int i = 1; i < l.Count; i++) if (Math.Abs(l[i].V) > Math.Abs(l[big].V)) big = i;
        double rest = 0; for (int i = 0; i < l.Count; i++) if (i != big) rest += Math.Abs(l[i].V);
        if (rest > 0 && Math.Abs(Math.Abs(l[big].V) - rest) <= l.Count) l.RemoveAt(big);      // to the pound; a sponsor can well be half of a year's income
        return l;
    }

    // The ring: the largest items each by its name; where there are more than it has room for, the smaller ones together
    internal static (List<Kind> Named, double Left, int Smaller) Ring(IEnumerable<Kind> items)
    {
        var l = items.Where(x => Math.Abs(x.V) > 0).OrderByDescending(x => Math.Abs(x.V)).ToList();
        if (l.Count <= Most) return (l, 0, 0);
        return (l.Take(Most - 1).ToList(), l.Skip(Most - 1).Sum(x => Math.Abs(x.V)), l.Count - (Most - 1));
    }
    // Not "Other": FM has an item of that name, and it can be in the ring as well
    internal static string Smaller(int n) => n.ToString(CultureInfo.InvariantCulture) + " smaller items";

    // The money shown for one of FM's own, from the item whose text says it closest (the largest). FM cuts its texts, so 1 where they agree
    internal static double Rate(IEnumerable<Kind> items)
    {
        double most = 0, rate = double.NaN;
        foreach (var x in items)
        {
            double v = Math.Abs(x.V), m = Math.Abs(ContractPlan.ParseMoney(x.Said).Value);
            if (!(v > most) || !(m > 0)) continue;
            most = v; rate = m / v;
        }
        if (double.IsNaN(rate)) return rate;
        foreach (double c in new[] { 1, 1e3, 1e6, 1e-3, 100, 0.01 }) if (rate / c is > 0.985 and < 1.005) return c;
        return rate;
    }

    // The table, in FM's order. In pounds the whole amount, as FM's table had it; in another currency FM's own text, since the rate read from a
    // short text isn't good for every figure of a long one
    internal static List<Row> Table(IReadOnlyList<Kind> now, IReadOnlyList<Kind> before, string sign)
    {
        double rate = Rate(now); bool plain = rate is 1 or 1e3 or 1e6 or 1e-3 or 100 or 0.01;
        double all = now.Sum(x => Math.Abs(x.V)), then = before?.Sum(x => Math.Abs(x.V)) ?? 0;
        var rows = new List<Row>();
        foreach (var x in now)
        {
            bool less = x.Said.StartsWith('-') || x.Said.StartsWith('(') || x.Said.StartsWith('\u2212');
            string total = plain ? (less ? "-" : "") + sign + (Math.Abs(x.V) * rate).ToString("#,0", CultureInfo.InvariantCulture) : x.Said != "" ? x.Said : "-";
            double money = plain ? Math.Abs(x.V) * rate : Math.Abs(ContractPlan.ParseMoney(x.Said).Value);
            double share = all > 0 ? Math.Abs(x.V) / all : 0, was = double.NaN;
            if (then > 0) was = before.Where(b => b.Name == x.Name).Sum(b => Math.Abs(b.V)) / then;
            rows.Add(new(x.Name, total, MoneyRule.Said(less ? -money : money, sign), share, share - was));
        }
        return rows;
    }

    // Where a row's texts stand, for the width inside the table's box. Beside the ring there are about 368 at 21:9: name, total, share and change on one
    // line. At 16:9 there are about 161, less than the three figures alone need: they took it all, the names had no width left and lay under the totals
    // (third build of 0.48.2, 28 Dec). So where the longest of FM's names wouldn't be whole beside the figures, it has a line of its own, and the figures
    // stand under it with the amount in short.
    internal readonly record struct Columns(bool Stacked, float Name, float Total, float Share, float Change, float Arrow, float Pad, float NameSize, float Size)
    {
        internal float High => Stacked ? 34 : 20;
    }
    internal const float Clear = 12;      // kept free for the scroll bar (KeyFindings.Gutter)
    private const string Longest = "Agent and Intermediary Fees";

    internal static Columns Lay(float inside)
    {
        const float total = 92, share = 46, change = 56, least = 10;
        float room = inside - Clear, name = room - total - share - change;
        if (Wide(Longest, least) <= name - 4) return new(false, name, total, share, change, 13, 4, 13, 13);
        return new(true, room, room - 40 - 54, 40, 54, 11, 3, 13, 11);
    }

    // What stands on the line of the headings and on a row's line of figures, from the left: the same widths for both, so a heading is always over its
    // figures. (In 0.48.2 the empty "Change" kept its place in the headings but not in the rows: "Total" and "Share" stood 56 left of their figures in every
    // period without a period before.) Without a change the place at the end stays free, and nothing moves from one period to the next.
    internal static List<(string Text, float Width)> Heads(Columns c, string first, bool since) => Line(c, first, "Total", "Share", "Change", since);
    internal static List<(string Text, float Width)> Figures(Columns c, Row r, bool since) => Line(c, r.Name, c.Stacked ? r.Short : r.Total, Percent(r.Share), Percent(r.Change), since);
    private static List<(string Text, float Width)> Line(Columns c, string name, string total, string share, string change, bool since)
    {
        var l = new List<(string, float)>();
        if (!c.Stacked) l.Add((name, c.Name));
        l.Add((total, c.Total)); l.Add((share, c.Share));
        if (since) l.Add((change, c.Change));
        return l;
    }

    // Letters of the size given, or as large as the room lets the whole text be
    internal static float Fit(string s, float room, float size) { while (size > 9 && Wide(s, size) > room) size--; return size; }

    // How wide a label of ours draws a text, from the pictures of 28 Dec: "\u00a3155,000,000" at 13 is 84, "46.9%" 38, "Agent and Intermediary Fees" at 10 131.
    // Sheet.Drawn counts for a name that is a link, 1.25 times as wide, and takes a per cent sign for a letter
    internal static float Wide(string s, float size) => Sheet.Drawn(s, size) / 1.25f + (s ?? "").Count(c => c == '%') * 0.31f * size;

    internal static string Percent(double x) => double.IsNaN(x) ? "-" : Tenths(x) == 0 ? "0.0%" : (Tenths(x) / 10.0).ToString("0.0", CultureInfo.InvariantCulture) + "%";
    // 1: more of the whole than before, -1: less, 0: the same as it is written
    internal static int Way(double x) => double.IsNaN(x) ? 0 : Math.Sign(Tenths(x));
    private static double Tenths(double x) => Math.Round(x * 1000, MidpointRounding.AwayFromZero);
}
