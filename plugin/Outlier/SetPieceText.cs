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
        string shows = own == null ? "Of the set pieces into each zone, how often your player reached the ball first."
            : own.Value ? "The same for the other side's set pieces into your box."
            : "How often your player reached the ball first, by zone.";
        string name = own == null ? "First to the ball" : own.Value ? "First to the ball: our box" : "First to the ball: their box";
        if (v == null || v.Count != 3) return new(shows, v == null || v.Count == 0 ? "Nothing yet: it fills up as set pieces are played." : "", name);
        float hi = v.Max(), lo = v.Min();
        List<int> best = new(), worst = new();
        for (int i = 0; i < 3; i++) { if (v[i] == hi) best.Add(i); if (v[i] == lo) worst.Add(i); }
        if (hi == lo)
            return new(shows, hi <= 0f ? "Your players haven't been first to the ball in any zone yet." : hi >= 99.5f ? "You have reached every one of them first." : $"The same in all three zones: {Pc(hi)}.", name);
        if (lo >= 85f)
            return new(shows, "You win nearly all of them. " + (worst.Count == 1 ? $"{(worst[0] == 1 ? "The centre" : "The " + Zones[worst[0]])} is the lowest, at {Pc(lo)}." : $"The lowest is {Pc(lo)}, {At(worst)}."), name);
        string says = $"Best {At(best)} ({Pc(hi)}), weakest {At(worst)} ({Pc(lo)}).";
        if (hi >= 99.5f || lo <= 0f) says += own == false ? " A zone you rarely use can read 0% or 100% by chance." : " A zone with few balls can read 0% or 100% by chance.";
        else if (hi < 50f) says += own == false ? " They reach more of your deliveries first than you do." : " In every zone they are first more often than you.";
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
            string says = $"{Insight.Fmt(o.Up, 0)} scored and {Insight.Fmt(o.Down, 0)} conceded, " + (level == n ? "level with every other club." : $"{Rank(o.Rank, level, n)} difference of the {n}.");
            if (Insight.Ok(games) && games < 12f) says += " It is still early, so one goal moves clubs a long way.";
            return new("Goals scored above the line and conceded below it, one bar per club. Yours is the bright one.", says, "Goals from set pieces", (o.Up > o.Down ? "+" : "") + Insight.Fmt(o.Up - o.Down, 0));
        }
        if (p.Kind != Insight.Kind.Columns || !p.Head.Contains("set piece crosses", StringComparison.Ordinal)) return null;
        string v = Insight.Fmt(o.V, p.Dp), mean = Insight.Fmt(p.Mean, p.Dp), zero = Insight.Fmt(0f, p.Dp);
        string place = level == n ? "level with every other club" : $"{Rank(o.Rank, level, n)} of the {n}";
        string start = $"{v} against a league average of {mean}, {place}";
        bool less = o.V < p.Mean * 0.85f, more = o.V > p.Mean * 1.15f;
        if (p.LowerBetter)
            return new("Expected assists (xA) rivals get from 100 set piece crosses. Lower is better.",
                level == n ? start + "." : v == zero ? start + ": their crosses have led to next to nothing."
                    : start + (less ? ". Rivals get less from their crosses than against an average side." : more ? ". Rivals get more from their crosses than against an average side." : ". About what an average side gives away."), "Chances we give away", v);
        return new("Expected assists (xA) you get from 100 set piece crosses. Higher is better.",
            level == n ? start + "." : v == zero ? start + ": your crosses have led to next to nothing."
                : start + (more ? ". Your crosses give better chances than an average side's." : less ? ". Your crosses give poorer chances than an average side's." : ". About what an average side gets."), "Chances we create", v);
    }
}
