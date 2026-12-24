using System;
using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;

public class LastMatchTests
{
    private const string Passes = "The players shown on the pitch enjoyed some success at linking up.\n\nThe pass combinations were generally completed higher up the pitch, and on the left side.\n\nA. Eight was at the heart of everything good in the middle, exchanging a total of 107 passes with his team-mates, and linking up with 6 other players.";

    [Fact]
    public void The_pass_map_names_the_player_at_its_heart_and_ends_at_a_whole_thought() =>
        Assert.Equal("A. Eight was at the heart of everything good in the middle, exchanging a total of 107 passes with his team-mates.", LastMatchPlan.Sentence(Passes, 124, 2));

    [Fact]
    public void Paragraphs_are_added_while_they_fit()
    {
        const string s = "We have been shooting fairly well.\n\nCompared to expectation, we have had a high number of chances.\n\nThis one is too long to go in as well as the first two are.";
        Assert.Equal("We have been shooting fairly well. Compared to expectation, we have had a high number of chances.", LastMatchPlan.Sentence(s, 124));
        Assert.Equal("", LastMatchPlan.Sentence("-", 100)); Assert.Equal("", LastMatchPlan.Sentence(null, 100));
    }

    [Theory]
    [InlineData("Heat Map - S. Rodić", "S. Rodić")]
    [InlineData("HEAT MAP - S. RODIĆ", "S. Rodić")]
    [InlineData("Heat Map", "")]
    public void The_player_comes_from_the_title(string title, string who) => Assert.Equal(who, LastMatchPlan.Player(title));

    [Theory]
    [InlineData("Roda", "Utrecht", "Roda", true)]
    [InlineData("Utrecht", "Roda", "Roda", false)]
    [InlineData("Ajax", "Utrecht", "Roda", true)]
    public void Which_side_is_ours(string h, string a, string us, bool home) => Assert.Equal(home, LastMatchPlan.AtHome(h, a, us));

    [Fact]
    public void A_pair_gets_one_line_the_strongest_last()
    {
        var from = new List<IReadOnlyList<(int, float)>> { new[] { (1, 0.25f), (2, 1f) }, new[] { (0, 0.75f), (3, 0.5f) }, new[] { (0, 0.5f), (1, 0.2f), (11, 1f) }, null };
        var l = LastMatchPlan.Merge(from, true);
        Assert.Equal(new[] { new LastMatchPlan.Link(0, 1, 3), new LastMatchPlan.Link(0, 2, 4) }, l);
        Assert.Equal(3, LastMatchPlan.Merge(from, false).Count);
        // the same match with every figure a tenth as big, as FM may give them: the same lines
        Assert.Equal(l, LastMatchPlan.Merge(from.Select(f => (IReadOnlyList<(int, float)>)f?.Select(q => (q.Item1, q.Item2 / 10f)).ToList()).ToList(), true));
    }

    [Fact]
    public void Momentum_fits_its_room_with_ours_up()
    {
        var v = new[] { .62f, .45f, -.3f, .02f, .55f, 0f, .3f, .9f, -.1f, -.06f, .48f, .35f, .4f, .88f, .75f, .86f, .66f, .8f };
        var (bars, zero) = LastMatchPlan.Momentum(v, 978f, 272f);
        Assert.Equal(18, bars.Length);
        Assert.All(bars, b => Assert.True(b.Y >= LastMatchPlan.Over - .01f && b.Y + b.H <= 272f - LastMatchPlan.Foot + .01f && b.X >= 0 && b.X + b.W <= 978f));
        Assert.True(bars[0].Y < zero && bars[2].Y == zero && !bars[2].Ours && bars[5].H == 0f);
        // where FM itself had the goals: 0.21.4, 0.21.2 and Nathan's picture of 0.19.0
        foreach (var (chart, bar) in new[] { (62, 11), (69, 12), (74, 13), (91, 16) }) Assert.Equal(bar, LastMatchPlan.BarOf(chart, 18, 98f));
        foreach (var (chart, bar) in new[] { (5, 0), (53, 10), (72, 13), (82, 15), (95, 17) }) Assert.Equal(bar, LastMatchPlan.BarOf(chart, 18, 95f));
        foreach (float last in new[] { 92f, 95f, 98f, 104f }) Assert.Equal(.5f, LastMatchPlan.Half(18, last));
    }

    // 0.21.2: 24, 53, 65 and 86 on FM's xG chart for goals of 20', 50', 61' and 83'
    [Fact]
    public void The_goals_stand_at_the_minutes_the_match_page_has()
    {
        static (int, List<int>) R(int kind, string at) => (kind, at == null ? null : LastMatchPlan.When(at));
        var told = new[] { R(38, "78'"), R(0, "83'"), R(1, "20'"), R(3, "61'"), R(2, "50'"), R(6, "12'"), R(41, "70'"), R(4, "33'") };          // cards, an injury, a goal ruled out, a penalty missed
        var when = LastMatchPlan.Scored(told, LastMatchPlan.Scores, 4); Assert.Equal(new[] { 20, 50, 61, 83 }, when);
        Assert.Null(LastMatchPlan.Scored(told, LastMatchPlan.Scores, 3)); Assert.Null(LastMatchPlan.Scored(told.Append(R(0, null)), LastMatchPlan.Scores, 5));      // not the goals on the chart, or one whose minute hasn't come
        Assert.Null(LastMatchPlan.Scored(Array.Empty<(int, List<int>)>(), LastMatchPlan.Scores, 2));
        // FM's list of a match that is over: a red card isn't a goal, and one man's two goals may be one row
        Assert.Equal(new[] { 45, 61, 68, 90 }, LastMatchPlan.Scored(new[] { R(0, "61', 68'"), R(3, "80'"), R(2, "45+2'"), R(1, "90+4'") }, LastMatchPlan.Ended, 4));
        Assert.Equal(new[] { 3, 91 }, LastMatchPlan.Scored(new[] { R(-1, "91"), R(-1, "3") }, LastMatchPlan.Ended, 2));      // no kinds said, as many as the goals
        Assert.True(LastMatchPlan.Same(new[] { 62f, 69f, 74f, 91f }, new[] { 61, 68, 72, 89 })); Assert.False(LastMatchPlan.Same(new[] { 24f, 53f }, new[] { 61, 68 }));
        var at = new[] { 24f, 53f, 65f, 86f };
        for (int i = 0; i < 4; i++) Assert.Equal(when[i], LastMatchPlan.Clock(at[i], at, when), .001f);
        Assert.Equal(0f, LastMatchPlan.Clock(0f, at, when)); Assert.Equal(94f, LastMatchPlan.Clock(97f, at, when), .001f);
        float was = -1f; for (float x = 0f; x <= 97f; x += .5f) { float m = LastMatchPlan.Clock(x, at, when); Assert.True(m >= was); was = m; }
        for (int m = 0; m <= 94; m++) Assert.Equal(m, LastMatchPlan.Clock(LastMatchPlan.Chart(m, at, when), at, when), .01f);
        Assert.Equal(40f, LastMatchPlan.Clock(40f, at, null)); Assert.Equal(40f, LastMatchPlan.Chart(40f, at, null));
        Assert.Equal(new[] { 5f, 5f }, new[] { 8f, 8f }.Select(x => LastMatchPlan.Clock(x, new[] { 8f, 8f }, new[] { 5, 5 })));      // two in one minute
        Assert.Equal("Goal", Assert.Single(LastMatchPlan.Tags(new[] { new LastMatchPlan.Goal(200f, 100f, -1, true) }, 0f, 800f, 0f, 250f)).Text);
    }

    [Fact]
    public void The_names_of_the_goals_stand_clear_of_each_other()
    {
        var goals = new[] { (20f, 200f, 3), (500f, 120f, 51), (512f, 110f, 52), (520f, 100f, 54), (790f, 20f, 91) }.Select(g => new LastMatchPlan.Goal(g.Item1, g.Item2, g.Item3, true)).ToList();
        var tags = LastMatchPlan.Tags(goals, 0f, 800f, 0f, 250f);
        Assert.Equal(5, tags.Count);
        // over neither line (0.20: "Goal 3'" lay on ours)
        var low = LastMatchPlan.Tags(goals.Take(1).ToList(), 0f, 800f, 0f, 250f, new[] { (20f, 178f, 800f, 182f), (20f, 198f, 22f, 200f) }); Assert.True(low.Count == 1 && (low[0].Y + LastMatchPlan.TagH <= 178f || low[0].Y >= 182f));
        var r = tags.Select(t => { float w = LastMatchPlan.Wide(t.Text, 12f); return t.Ends ? (t.X - w, t.X, t.Y) : (t.X, t.X + w, t.Y); }).ToList();
        for (int i = 0; i < r.Count; i++)
        {
            Assert.True(r[i].Item1 >= 0 && r[i].Item2 <= 800);
            for (int j = 0; j < i; j++) Assert.True(r[i].Item2 <= r[j].Item1 || r[j].Item2 <= r[i].Item1 || MathF.Abs(r[i].Y - r[j].Y) >= LastMatchPlan.TagH);
        }
    }

    [Theory]
    [InlineData(100f, 104f)]
    [InlineData(5f, 3f)]
    [InlineData(240f, 239f)]
    [InlineData(50f, 200f)]
    public void The_two_totals_never_meet(float a, float b)
    {
        var (x, y) = LastMatchPlan.Apart(a, b, 30f, 12f, 240f);
        Assert.True(MathF.Abs(x - y) >= 30f - .01f && MathF.Min(x, y) >= 12f - .01f && MathF.Max(x, y) <= 240.01f);
        Assert.Equal(a <= b, x <= y);
    }

    [Fact]
    public void The_zones_cover_the_half_once()
    {
        float area = LastMatchPlan.Cells.Sum(c => c.W * c.H);
        Assert.Equal(LastMatchPlan.Across * LastMatchPlan.Deep, area, 0.1f);
        Assert.Equal(13, LastMatchPlan.Cells.Length);
    }

    [Theory]
    [InlineData("1.27 xG", 1.27f)]
    [InlineData("0,13 xG", .13f)]
    [InlineData("9", 9f)]
    public void Numbers(string s, float v) => Assert.Equal(v, LastMatchPlan.Number(s).Value, 0.001f);

    [Fact]
    public void No_number() { Assert.Null(LastMatchPlan.Number("-")); Assert.Null(LastMatchPlan.Number(null)); }

    [Fact]
    public void Thirds_are_the_same_ground_for_both()
    {
        var t = LastMatchPlan.Thirds(new[] { 10, 37, 14 }, new[] { 10, 22, 6 });
        Assert.Equal(("Our third", 10, 6), t[0]); Assert.Equal(("Their third", 14, 10), t[2]);
    }

    [Fact]
    public void A_pale_club_gets_a_darker_opponent()
    {
        Assert.Equal(LastMatchPlan.Theirs, LastMatchPlan.Other(0xFFDE2E)); Assert.Equal(LastMatchPlan.TheirsBeside, LastMatchPlan.Other(0xF0F0F0));
        Assert.Equal(new[] { 0, 15, 30, 45, 60, 75, 90 }, LastMatchPlan.Minutes(94f)); Assert.Equal(120, LastMatchPlan.Minutes(121f).Last());
    }

    [Theory]
    [InlineData("A v B - League - 18/9/2033", "A", "B", "2 - 0", "A 2 - 0 B · League · 18/9/2033")]
    [InlineData("A v C - League - 18/9/2033", "A", "B", "2 - 0", "A v C · League · 18/9/2033")]
    [InlineData("A v B - League", "A", "B", "", "A v B · League")]
    [InlineData("", "", "", "", "")]
    public void The_pop_ups_match_line(string line, string home, string away, string result, string want) => Assert.Equal(want, LastMatchPlan.Match(line, home, away, result));

    [Fact]
    public void The_pop_up_says_who_it_shows()
    {
        Assert.Equal("We attack to the right. The eleven with most minutes together.", LastMatchPlan.Eleven("The team shown is the eleven players who played the most minutes together in the match."));
        Assert.Equal("Something else.", LastMatchPlan.Eleven("Something else."));
    }
}
