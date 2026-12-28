using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;

// The badges under Coach Report, written out (owner 25 Dec 2026 16:05)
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
                        if (cols == 1 && all.Count > 0) { int l = rows.Sum(r => r.Lines); Assert.True(l * FlagRule.RowH + (rows.Count - 1) * FlagRule.Space(h, rows.Count, l) <= h + 1 || h < 2 * FlagRule.RowH); }
                        if (cols == 2) { int l = (rows.Count + 1) / 2; Assert.True(l * FlagRule.RowH + (l - 1) * FlagRule.Space(h, l, l) <= h + 1); }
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

    // The owner 25 Dec 2026 on 0.34, with a picture: "The icons shouldn't touch", and Injured without a word beside it while the free line went to
    // "Is taking a language course" under Language Course
    [Fact]
    public void His_injured_player_says_what_and_the_badges_stand_apart()
    {
        foreach (float w in new[] { Wide, Narrow })
            foreach (var (what, time, says) in new[] { ("a twisted ankle", "9-12 days", "Twisted ankle, 9-12 days"), ("A moderate knee ligament sprain with damage", "3 weeks - 2 months", "Out for 3 weeks - 2 months") })
            {
                var (cols, rows) = FlagRule.Lay(new List<(string, string, string[])> { ("Injured", "Is injured and is expected to be out of action for a while", FlagRule.Injury(what, time)), ("Language Course", "Is taking a language course", null) }, w, 70);
                Assert.Equal(1, cols);
                Assert.Equal(w == Narrow && time.Length > 10 ? time : says, rows[0].Text);
                if (rows[0].Under) Assert.Equal("", rows[1].Text);
                Assert.True(FlagRule.Space(70, 2, rows.Sum(q => q.Lines)) >= 3);
            }
        foreach (var (rows, lines) in new[] { (2, 2), (2, 3), (3, 3) }) Assert.True(FlagRule.Space(70, rows, lines) >= 5);
        // alone, there is room to say it
        Assert.Equal("Is taking a language course", FlagRule.Lay(Of(("Language Course", "Is taking a language course")), Wide, 70).Rows[0].Text);
        Assert.Empty(FlagRule.Injury("", ""));
        Assert.Equal(new[] { "Broken leg" }, FlagRule.Injury("broken leg", ""));
    }

    [Theory]
    [InlineData("Language Course", "Is taking a language course", true)]
    [InlineData("Rest", "Needs a rest", true)]
    [InlineData("Asking To Leave", "Wants initially agreed playing time", false)]
    [InlineData("Injured", "", false)]
    public void What_only_says_the_title_again(string title, string reason, bool again) => Assert.Equal(again, FlagRule.Again(title, FlagRule.Parts(title, reason).Lead));

    // The owner 25 Dec 2026 on 0.35, five badges side by side: "I can't hover over any other options - I'm hovering over Wnt here", under the first one's hint:
    // the first row was as wide as the card and lay over the others
    [Fact]
    public void The_badge_under_the_mouse_is_the_one_that_is_meant()
    {
        var wide = Enumerable.Range(0, 5).Select(i => (i * 44f, 0f, i * 44f + 250, 23f)).ToList();
        for (int i = 0; i < 5; i++) { Assert.Equal(i, FlagRule.At(wide, i * 44 + 1, 10)); Assert.Equal(i, FlagRule.At(wide, i * 44 + 43, 10)); }
        var badges = Enumerable.Range(0, 5).Select(i => (i * 44f, 3f, i * 44f + 40, 23f)).ToList();
        Assert.Equal(1, FlagRule.At(badges, 60, 10)); Assert.Equal(-1, FlagRule.At(badges, 42, 10)); Assert.Equal(-1, FlagRule.At(badges, 60, 40));
        var under = Enumerable.Range(0, 3).Select(i => (0f, i * 25f, 250f, i * 25f + 25)).ToList();
        for (int i = 0; i < 3; i++) Assert.Equal(i, FlagRule.At(under, 200, i * 25 + 12));
        var two = Enumerable.Range(0, 5).Select(i => (i % 2 * 125f, i / 2 * 25f, i % 2 * 125f + 250, i / 2 * 25f + 25)).ToList();
        for (int i = 0; i < 5; i++) Assert.Equal(i, FlagRule.At(two, i % 2 * 125 + 60, i / 2 * 25 + 12));
    }
}
