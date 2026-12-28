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
    // A row of the table. Share: of the whole, 0 to 1. Change: of the share since the period before; NaN when that isn't known
    internal readonly record struct Row(string Name, string Total, double Share, double Change);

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
            double share = all > 0 ? Math.Abs(x.V) / all : 0, was = double.NaN;
            if (then > 0) was = before.Where(b => b.Name == x.Name).Sum(b => Math.Abs(b.V)) / then;
            rows.Add(new(x.Name, total, share, share - was));
        }
        return rows;
    }

    internal static string Percent(double x) => double.IsNaN(x) ? "-" : Tenths(x) == 0 ? "0.0%" : (Tenths(x) / 10.0).ToString("0.0", CultureInfo.InvariantCulture) + "%";
    // 1: more of the whole than before, -1: less, 0: the same as it is written
    internal static int Way(double x) => double.IsNaN(x) ? 0 : Math.Sign(Tenths(x));
    private static double Tenths(double x) => Math.Round(x * 1000, MidpointRounding.AwayFromZero);
}
