using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Outlier;

// 0.18 (Nathan 23 Dec 18:38, of Set Piece Analysis: "I need to know what the graphs mean?"): what stands under each of its four graphs,
// what the graph shows and what it says about the club, from the figures drawn. Every sentence has to be true for any club at any time of
// the season. Free of Unity and FM types, so that it can be tested.
internal static class SetPieceText
{
    internal readonly record struct Note(string Shows, string Says, string Name = "", string Value = "");

    private static readonly string[] Zones = { "near post", "centre", "far post" };

    private static string Pc(float v) => v.ToString("0.#", CultureInfo.InvariantCulture) + "%";

    // "at the near post", "in the centre", "at both posts", "at the near post and in the centre"
    private static string At(List<int> z) =>
        z.Count == 2 && z[0] == 0 && z[1] == 2 ? "at both posts" : string.Join(" and ", z.Select(i => i == 1 ? "in the centre" : "at the " + Zones[i]));

    // First contacts: the share won at the near post, in the centre and at the far post. own: in our box (null: not known which)
    internal static Note Contacts(bool? own, IReadOnlyList<float> v)
    {
        string shows = own == null ? "Share of first contacts won in each zone."
            : own.Value ? "Share of first contacts won by zone, opposition set pieces."
            : "Share of first contacts won by zone, your set pieces.";
        string name = own == null ? "First contacts" : own.Value ? "First contacts: own box" : "First contacts: opposition box";
        if (v == null || v.Count != 3) return new(shows, v == null || v.Count == 0 ? "No data yet." : "", name);
        float hi = v.Max(), lo = v.Min();
        List<int> best = new(), worst = new();
        for (int i = 0; i < 3; i++) { if (v[i] == hi) best.Add(i); if (v[i] == lo) worst.Add(i); }
        if (hi == lo)
            return new(shows, hi <= 0f ? "No first contacts won yet." : hi >= 99.5f ? "All first contacts won." : $"All three zones: {Pc(hi)}.", name);
        if (lo >= 85f)
            return new(shows, $"Lowest: {Pc(lo)} {At(worst)}.", name);
        string says = $"Highest: {Pc(hi)} {At(best)}. Lowest: {Pc(lo)} {At(worst)}.";
        if (hi >= 99.5f || lo <= 0f) says += " 0% and 100% can come from very few deliveries.";
        return new(shows, says, name);                       // no advice: the figures are of corners and free kicks together
    }

    // The place of ours among the clubs: "the best", "the joint 3rd best", "the worst"
    private static string Rank(int rank, int level, int n)
    {
        string joint = level > 1 ? "joint " : "";
        return rank == 1 ? $"the {joint}best" : rank + level - 1 >= n ? $"the {joint}worst" : $"the {joint}{Insight.Ord(rank)} best";
    }

    internal static Note? Of(Insight.Plan p, float games)
    {
        var o = p?.Bars.FirstOrDefault(b => b.Own);
        if (o == null) return null;
        int n = p.Bars.Count, level = p.Bars.Count(b => b.V == o.V);
        if (p.Kind == Insight.Kind.Mirror)
        {
            string says = $"{Insight.Fmt(o.Up, 0)} scored and {Insight.Fmt(o.Down, 0)} conceded, " + (level == n ? "level with all clubs." : $"{Rank(o.Rank, level, n)} difference of the {n}.");
            if (Insight.Ok(games) && games < 12f) says += " Fewer than 12 games played.";
            return new("Scored above the line, conceded below. One bar per club.", says, "Goals from set pieces", (o.Up > o.Down ? "+" : "") + Insight.Fmt(o.Up - o.Down, 0));
        }
        if (p.Kind != Insight.Kind.Columns || !p.Head.Contains("set piece crosses", StringComparison.Ordinal)) return null;
        string v = Insight.Fmt(o.V, p.Dp), median = Insight.Fmt((float)p.All.Mid, p.Dp);
        string place = level == n ? "level with all clubs" : $"{Rank(o.Rank, level, n)} of the {n}";
        string start = $"{v}, {place}. Median: {median}";
        if (p.LowerBetter)
            return new("Expected assists (xA) conceded per 100 set piece crosses. Lower is better.",
                start + ".", "Chances conceded", v);
        return new("Expected assists (xA) per 100 set piece crosses. Higher is better.",
            start + ".", "Chances created", v);
    }
}
