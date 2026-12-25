using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;

// The badges under Coach Report, written out (Nathan 25 Dec 2026 16:05)
[Collection("the scale")]
public class FlagRuleTests
{
    private const float Wide = 250, Narrow = 210, High = 79;       // the verdict at 21:9 and 16:9; what a verdict of two lines leaves
    private const string Rennes = "Wanted by:\n (Transfer - Rennes)\n (Transfer - Benfica)";      // as in his picture
    private static List<(string, string)> Of(params (string, string)[] all) => all.ToList();

    [Fact]
    public void His_player_is_written_out()
    {
        foreach (float w in new[] { Wide, Narrow })
        {
            var (cols, rows) = FlagRule.Lay(Of(("Wanted", Rennes), ("Asked about", "")), w, High);
            Assert.Equal(1, cols);
            Assert.Equal("Rennes, Benfica", rows[0].Text);
            Assert.True(rows[0].Whole && rows[1].Whole && rows[1].Text == "");
        }
    }

    [Theory]
    [InlineData("Wanted", Rennes, "", "Rennes,Benfica")]
    [InlineData("Wanted", "Wanted by:\n (Loan - Ajax)\n (Transfer - Paris Saint-Germain)", "", "Ajax (loan),Paris Saint-Germain")]
    [InlineData("Injured", "Injured - Twisted ankle, out for 3 weeks.", "Twisted ankle, out for 3 weeks", "")]
    [InlineData("Transfer Listed", "Transfer Listed", "", "")]
    [InlineData("Wanted", "Wanted by \u0001x\u0002Rennes\u0001", "By Rennes", "")]
    [InlineData("Wan", "Wanted man", "Wanted man", "")]
    [InlineData("On Loan", "", "", "")]
    [InlineData("Unhappy", "<b>Unhappy</b> about his contract", "About his contract", "")]
    public void The_reason_is_said_once(string title, string reason, string lead, string list)
    {
        var (a, b) = FlagRule.Parts(title, reason);
        Assert.Equal(lead, a); Assert.Equal(list, string.Join(",", b));
    }

    private static readonly string[] Clubs = { "Borussia M\u00f6nchengladbach", "Wolverhampton Wanderers", "Rennes", "Benfica", "Paris Saint-Germain", "Brighton & Hove Albion", "Ajax", "RB Leipzig", "Bayer 04 Leverkusen", "Real Sociedad" };

    // whatever there is of badges, clubs and names: nothing is wider or higher than its place, and what is left out is said to be
    [Fact]
    public void Everything_fits_or_is_said_to_be_more()
    {
        var others = Of(("Injured", "Injured - Damaged cruciate knee ligaments, out for 7 to 9 months"), ("Asked about", ""), ("Transfer Listed", "Transfer listed at \u20ac45M"), ("International", "Away on international duty until 3 October"),
            ("Yellow Card Danger", "One booking away from a suspension"), ("Unhappy", "Unhappy with the state of the squad and wants to leave"), ("Not Registered", "Not registered for the Champions League"), ("Unmatched Fitness", ""), ("Out of Contract", "His contract ends in June"));
        foreach (float w in new[] { Wide, Narrow })
            foreach (float h in new[] { 22f, 42f, 60f, 66f, High, 99f })
                for (int clubs = 0; clubs <= Clubs.Length; clubs++)
                    for (int more = 0; more <= others.Count; more++)
                    {
                        var all = others.Take(more).ToList();
                        if (clubs > 0) all.Insert(0, ("Wanted", "Wanted by:\n" + string.Join("\n", Clubs.Take(clubs).Select(c => $" (Transfer - {c})"))));
                        var (cols, rows) = FlagRule.Lay(all, w, h);
                        Assert.Equal(all.Count, rows.Count);
                        if (cols == 1 && all.Count > 0) Assert.True(rows.Sum(r => r.Lines) * FlagRule.RowH <= h + 1 || h < 2 * FlagRule.RowH);
                        if (cols == 2) Assert.True((rows.Count + 1) / 2 * FlagRule.RowH <= h + 1);
                        for (int i = 0; i < rows.Count; i++)
                        {
                            var r = rows[i]; float room = w - FlagRule.Badge - (r.Under ? 0 : Sheet.Wide(all[i].Item1, FlagRule.TitleSize) + FlagRule.Gap);
                            if (r.Text != "") { Assert.True(ReportPlan.Lines(r.Text, FlagRule.Size, room) + (r.Under ? 1 : 0) <= r.Lines, r.Text); Assert.All(r.Text.Split(' '), q => Assert.True(Sheet.Wide(q, FlagRule.Size) <= room, q)); }
                            var (lead, list) = FlagRule.Parts(all[i].Item1, all[i].Item2);
                            if (r.Whole) Assert.Equal((lead == "" ? "" : lead) + string.Join(", ", list), r.Text);
                            else Assert.True(lead != "" || list.Count > 0 || cols == 0);
                        }
                    }
    }

    [Fact]
    public void Lines_that_are_left_are_used()
    {
        var (_, rows) = FlagRule.Lay(Of(("Wanted", "Wanted by:\n" + string.Join("\n", Clubs.Take(4).Select(c => $" (Transfer - {c})")))), Wide, High);
        Assert.True(rows[0].Whole);
        Assert.Contains("Wolverhampton Wanderers, Rennes, Benfica", rows[0].Text);
        // many clubs: as many as go in, and how many more
        (_, rows) = FlagRule.Lay(Of(("Wanted", "Wanted by:\n" + string.Join("\n", Clubs.Select(c => $" (Transfer - {c})"))), ("Asked about", ""), ("Transfer Listed", "")), Wide, High);
        Assert.False(rows[0].Whole);
        Assert.Matches(@" and \d+ more$|^10 clubs$", rows[0].Text);
    }
}
