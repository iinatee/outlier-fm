using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Outlier.Tests;

public class InsightTests
{
    // 18 clubs; ours (index 0) has the figures given
    private static List<Insight.Pt> Clubs(float x, float y, Func<int, float> fx, Func<int, float> fy, float played = 6, Func<int, float> joined = null) =>
        Enumerable.Range(0, 18).Select(i => new Insight.Pt { X = i == 0 ? x : fx(i), Y = i == 0 ? y : fy(i), Own = i == 0, Name = i == 0 ? "Roda" : "Club " + i, Played = played, Joined = joined?.Invoke(i) ?? float.NaN }).ToList();

    private static Insight.Plan Tackles(float rate, float played) =>
        Insight.Choose("Tackling", "Tackles Attempted per Game", "Tackles Won Ratio (%)", true, Clubs(17, rate, i => 14 + i * 0.4f, i => 70 + i % 5, played));

    [Fact]
    public void A_rate_and_its_tries_make_a_funnel_that_separates_chance_from_skill()
    {
        var early = Tackles(79.5f, 6);
        Assert.Equal(Insight.Kind.Funnel, early.Kind);
        Assert.True(early.Limits);
        Assert.Equal("In line with the league", early.Chip);
        Assert.Equal("Clearly better than the league", Tackles(79.5f, 30).Chip);   // the same rate over five times the games
        Assert.Equal("Clearly worse than the league", Tackles(60f, 30).Chip);
    }

    [Fact]
    public void Without_games_played_the_funnel_draws_no_limits_and_claims_none()
    {
        var p = Tackles(79.5f, float.NaN);
        Assert.False(p.Limits);
        Assert.Equal("1st of 18", p.Chip);
        Assert.DoesNotContain("chance", p.Take);
    }

    [Fact]
    public void A_lower_is_better_rate_reads_the_right_way_round()
    {
        var p = Insight.Choose("Defensive Efficiency", "Shots Faced per Game", "Opposition Conversion Rate (%)", true, Clubs(12, 2, i => 12, i => 12, 30));
        Assert.Equal("Clearly better than the league", p.Chip);
        Assert.Contains("1st of 18", p.Take);
    }

    [Fact]
    public void A_rate_is_not_paired_with_tries_it_does_not_come_from()
    {
        var p = Insight.Choose("Goalkeeping", "Shots Faced per 90", "Pass Completion Ratio (%)", false, Clubs(4, 70, i => i, i => 60 + i));
        Assert.Equal(Insight.Kind.Strips, p.Kind);
        Assert.NotEqual(Insight.Kind.Funnel, Insight.Choose("x", "Shots Faced per Game", "Conversion Rate (%)", true, Clubs(4, 9, i => i, i => 8 + i)).Kind);
    }

    [Fact]
    public void Standard_errors_and_limits_agree()
    {
        var (lo, hi) = Insight.LimitsAt(50, 100);
        Assert.Equal(40.2, (double)lo, 1);
        Assert.Equal(59.8, (double)hi, 1);
        Assert.Equal(1.96, (double)Insight.ZOf(hi, 50, 100), 2);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Goal_output_is_for_and_against_whichever_axis_holds_which(bool swap)
    {
        const string f = "Non Penalty Expected Goals per 90", a = "Expected Goals Against per Game";
        var pts = swap ? Clubs(3, 0.54f, i => 1, i => 1 + i * .02f) : Clubs(0.54f, 3, i => 1 + i * .02f, i => 1);
        var p = Insight.Choose("Goal Output", swap ? f : a, swap ? a : f, true, pts);
        Assert.Equal(Insight.Kind.Mirror, p.Kind);
        Assert.Equal("+2.46", p.Value);
        Assert.Equal("1st of 18", p.Chip);
        Assert.Equal(("npxG", "xGA"), (p.UpName, p.DownName));
    }

    [Fact]
    public void Defending_is_judged_for_each_shot_faced_when_the_other_tile_is_known()
    {
        Assert.Equal("Shots Faced per Game", Insight.Needs("Defending", "Blocks per Game", "Clearances per Game", true));
        var with = Insight.Choose("Defending", "Blocks per Game", "Clearances per Game", true, Clubs(2, 11, i => 3, i => 20, 6, i => i == 0 ? 4 : 12));
        Assert.Equal(Insight.Kind.Columns, with.Kind);
        Assert.Equal("1st of 18", with.Chip);      // fewest blocks, best share of the shots
        var without = Insight.Choose("Defending", "Blocks per Game", "Clearances per Game", true, Clubs(2, 11, i => 3, i => 20));
        Assert.Equal(Insight.Kind.Map, without.Kind);
        Assert.Equal("Rarely tested", without.Chip);
    }

    [Fact]
    public void Pressing_is_a_style_not_a_grade_and_fewer_passes_allowed_is_the_high_press()
    {
        var p = Insight.Choose("Pressing Intensity", "Opposition Passes Per Defensive Action", "Average Defensive Line Height per game (Yards)", true, Clubs(10, 49, i => 12 + i, i => 40));
        Assert.Equal("High press", p.Chip);
        Assert.True(float.IsNaN(p.Score));
        Assert.Contains("(lowest)", p.Take);
        Assert.Contains("(highest)", p.Take);
    }

    [Fact]
    public void Level_clubs_share_a_rank()
    {
        var p = Insight.Choose("Goals from set pieces", "Set piece goals against", "Set piece goals scored", true, Clubs(1, 3, i => 1, i => i == 1 ? 3 : 1));
        Assert.Equal("Joint 1st of 18", p.Chip);
    }

    [Fact]
    public void Players_measure_and_expected_share_one_scale()
    {
        var pts = Enumerable.Range(0, 40).Select(i => new Insight.Pt { X = .1f + i * .001f, Y = i == 3 ? .5f : .1f, Own = i is 3 or 9, Name = "Player " + i }).ToList();
        var p = Insight.Choose("Assisting", "Expected Assists per 90", "Assists per 90", false, pts);
        Assert.Equal(Insight.Kind.Pairs, p.Kind);
        Assert.True(p.SameScale);
        Assert.Equal("Assists", p.AName);
        Assert.Equal("Player 3", p.Pairs[0].Name);
    }

    [Theory]
    [InlineData(null, "Shots per Game")]
    [InlineData("", "Shots per Game")]
    public void Missing_labels_keep_the_plain_scatter(string x, string y) => Assert.Null(Insight.Choose("t", x, y, true, Clubs(1, 1, i => i, i => i)));

    [Fact]
    public void Nobody_of_ours_or_too_few_dots_keep_the_plain_scatter()
    {
        var pts = Clubs(1, 1, i => i, i => i);
        Assert.Null(Insight.Choose("Tackling", "Tackles Attempted per Game", "Tackles Won Ratio (%)", true, pts.Take(5).ToList()));
        pts[0].Own = false;
        Assert.Null(Insight.Choose("Tackling", "Tackles Attempted per Game", "Tackles Won Ratio (%)", true, pts));
    }

    [Theory]
    [InlineData("Tackles Won Ratio (%)", "Tackles won %")]
    [InlineData("Expected Goals Against per Game", "xGA")]
    [InlineData("Non Penalty Expected Goals per 90", "npxG")]
    [InlineData("Average Defensive Line Height per game (Yards)", "Average defensive line height")]
    public void Labels_are_tidied(string raw, string tidy) => Assert.Equal(tidy, Insight.Tidy(raw));

    public static IEnumerable<object[]> Every() => new[]
    {
        ("Tackling", "Tackles Attempted per Game", "Tackles Won Ratio (%)", true), ("Goal Output", "Expected Goals Against per Game", "Non Penalty Expected Goals per 90", true),
        ("Movement", "Possession Lost per Game", "Dribbles Per Game", true), ("Set Piece Attacking Efficiency", "Crosses from Set Pieces per Game", "Expected Set Piece Assists per game", true),
        ("Assisting", "Expected Assists per 90", "Key Passes per 90", false), ("Something new", "Unheard Of per Game", "Other Thing", true),
    }.SelectMany(t => new[] { (325f, 110f), (325f, 132f), (560f, 440f), (900f, 700f) }.Select(z => new object[] { t.Item1, t.Item2, t.Item3, t.Item4, z.Item1, z.Item2 }));

    [Theory]
    [MemberData(nameof(Every))]
    public void Everything_drawn_stays_inside_the_graph(string title, string x, string y, bool team, float w, float h)
    {
        var pts = Clubs(20, 95, i => 3 + i, i => 30 + 3 * i);
        for (int i = 0; i < 20; i++) pts.Add(new Insight.Pt { X = 9 + i * .3f, Y = 50 + i, Name = "Extra " + i, Played = 6 });
        var s = InsightScene.Build(Insight.Choose(title, x, y, team, pts), w, h);
        Assert.NotEmpty(s.Hits);
        void In(float v, float max) => Assert.InRange(v, -0.5f, max + 0.5f);
        foreach (var q in s.Shapes)
        {
            Assert.False(float.IsNaN(q.X + q.Y + q.W + q.H));
            if (q.Pts != null) { for (int i = 0; i < q.Pts.Length; i += 2) { In(q.Pts[i], w); In(q.Pts[i + 1], h); } continue; }
            In(q.X, w); In(q.Y, h);
            if (q.Op == InsightScene.Op.Rect) { In(q.X + q.W, w); In(q.Y + q.H, h); }
        }
        foreach (var t in s.Texts)
        {
            float tw = Math.Min(t.Max, InsightScene.WidthOf(t.S, t.Size, t.Bold)), l = t.Align < 0 ? t.X : t.Align > 0 ? t.X - tw : t.X - tw / 2;
            In(l, w); In(l + tw, w); In(t.Y, h); In(t.Y + t.Size * InsightScene.LineH, h);
        }
        Assert.All(s.Hits, q => Assert.InRange(q.Shape, 0, s.Shapes.Count - 1));
    }
}
