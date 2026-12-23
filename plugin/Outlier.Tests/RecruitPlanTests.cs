using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;
using static Outlier.RecruitPlan;

public class RecruitPlanTests
{
    // the winger's weights of the position board: xG Sh xA KP Cr Prog Drb Pas Pas% Press PossW Tck Int Hdr Hdr% xGP Sv% CS
    private static readonly int[] W = { 2, 2, 3, 2, 3, 1, 3, 0, 1, 1, 1, 1, 0, 0, 0, 0, 0, 0 };
    private static int[] P(params int[] first) => first.Concat(Enumerable.Repeat(-1, 18 - first.Length)).ToArray();
    private static Who Man(string name, int score = 50, string pos = "W") => new() { Name = name, Id = name, Short = pos, Score = score, Mins = 500 };

    [Fact]
    public void A_score_is_the_weighted_mean_of_the_percentiles_there_are()
    {
        Assert.Equal(74, Score(P(40, 100, 80), W));       // (2*40 + 2*100 + 3*80) / 7
    }

    [Fact]
    public void No_percentile_no_score()
    {
        Assert.Equal(-1, Score(P(), W));
        Assert.Equal(-1, Score(P(50), new int[18]));
        Assert.Equal(-1, Score(P(100, 100, -1), W));    // 4 of the 20 in weight
    }

    [Fact]
    public void The_columns_are_the_heaviest_measures() => Assert.Equal(new[] { 2, 4, 6, 0, 1, 3 }, Top(W, 6));   // xA, crosses, dribbles, xG, shots, key passes

    [Fact]
    public void What_stands_out_and_the_weak_spot()
    {
        var p = P(53, 84, 97, 93, 79, 88, 64, 10, 31, 41, 62, 52);
        Assert.Equal(new[] { 2, 3, 5 }, Best(p, W, 3).ToArray());
        Assert.Equal(0, Weak(p, W));        // pass % (31) weighs 1 only
        Assert.Equal(-1, Weak(P(), W));
    }

    [Fact]
    public void The_same_shape_is_100_alike_and_the_far_ends_0()
    {
        var a = P(50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50);
        Assert.Equal(100, Alike(a, a, W));
        Assert.Equal(0, Alike(P(0, 0, 0, 0, 0, 0, 0), P(100, 100, 100, 100, 100, 100, 100), W));
        Assert.Equal(-1, Alike(a, P(50), W));   // two of twenty in weight
    }

    [Fact]
    public void Similar_players_are_of_the_position_and_never_the_player()
    {
        Who M(string n, int all, string pos = "W") { var w = Man(n, all, pos); w.P = Enumerable.Repeat(all, 18).ToArray(); return w; }
        var me = M("me", 60);
        var l = Similar(me, new[] { me, M("far", 20), M("near", 58), M("keeper", 60, "GK"), M("skipped", 60) }, W, 4, o => o.Name == "skipped");
        Assert.Equal(new[] { ("near", 98), ("far", 60) }, l.Select(x => (x.Who.Name, x.Alike)).ToArray());
    }

    [Theory]
    [InlineData("xA", 0.514f, "0.51")]
    [InlineData("Pas%", 81.6f, "82")]
    [InlineData("Drb", 3.25f, "3.3")]
    [InlineData("xGP", -0.001f, "0.00")]
    [InlineData("Sh", float.NaN, "-")]
    [InlineData("Sh", float.NegativeInfinity, "-")]
    public void Figures(string key, float v, string s) => Assert.Equal(s, Figure(key, v));

    [Theory]
    [InlineData("\u00a37.8M - \u00a310.2M", 9e6)]
    [InlineData("\u00a312M \u2013 \u00a316M", 14e6)]
    [InlineData("\u00a3950K", 950e3)]
    [InlineData("Not for Sale", double.NaN)]
    [InlineData("", double.NaN)]
    public void Values_are_sorted_by_their_middle(string s, double v) => Assert.Equal(v, Money(s), 0);

    [Theory]
    [InlineData("\u00a39.5K p/w", "\u00a39.5K")]
    [InlineData("\u00a39.5K", "\u00a39.5K")]
    [InlineData("No wage", "No wage")]
    [InlineData(null, "")]
    public void The_wage_column_has_the_sum_alone(string s, string t) => Assert.Equal(t, Sum(s));

    [Fact]
    public void Players_without_the_figure_stand_last_both_ways()
    {
        var a = Man("a"); a.WageNum = 5; var b = Man("b"); b.WageNum = 9; var none = Man("none");
        Assert.Equal("b a none", string.Join(" ", Sorted(new[] { none, a, b }, Col.Wage, 0, true).Select(w => w.Name)));
        Assert.Equal("a b none", string.Join(" ", Sorted(new[] { none, a, b }, Col.Wage, 0, false).Select(w => w.Name)));
    }

    [Fact]
    public void Names_sort_whatever_their_accents()
    {
        var l = Sorted(new[] { Man("Zed"), Man("\u00c9mile"), Man("Eric"), Man("anna") }, Col.Player, 0, false);
        Assert.Equal("anna \u00c9mile Eric Zed", string.Join(" ", l.Select(w => w.Name)));
    }

    [Fact]
    public void A_measure_sorts_by_the_percentile_then_the_figure()
    {
        Who M(string n, int p, float v) { var w = Man(n); w.P = P(p); w.V = new[] { v }; return w; }
        var l = Sorted(new[] { M("x", 80, 0.2f), M("y", 80, 0.4f), M("z", 90, 0.1f) }, Col.Measure, 0, true);
        Assert.Equal("z y x", string.Join(" ", l.Select(w => w.Name)));
    }

    [Theory]
    [InlineData(1614)]
    [InlineData(1700)]
    [InlineData(1100)]
    [InlineData(700)]
    [InlineData(420)]
    public void The_columns_fill_the_width_exactly(float width)
    {
        foreach (var m in new[] { Top(W, 6), new[] { 15, 16, 17, 8 }, null })
        {
            var c = Columns(width, m);
            Assert.Equal((double)width, c[^1].X + c[^1].W, 1.0);
            for (int i = 1; i < c.Count; i++) Assert.Equal((double)c[i - 1].X + c[i - 1].W, c[i].X, 1.0);
            Assert.Contains(c, x => x.Col == Col.Score);
        }
    }

    [Fact]
    public void At_21_9_every_column_is_there()
    {
        Assert.Equal(16, Columns(1615, Top(W, 6)).Count);
        Assert.Equal(14, Columns(1650, null).Count);
    }

    // Nathan's page with the list of pages at the left (0.11): names were cut there ("Headers wor", "xG prevented")
    [Fact]
    public void On_the_page_beside_the_side_list_what_stands_out_keeps_its_words()
    {
        var c = Columns(1454, null);
        Assert.Equal(new[] { Col.Player, Col.Club, Col.Age, Col.Mins, Col.Pos, Col.Score, Col.Best, Col.Best, Col.Weak, Col.Value, Col.Wage, Col.Ends }, c.Select(x => x.Col).ToArray());
        foreach (var x in c.Where(x => x.Col is Col.Best or Col.Weak)) Assert.True(x.W - SaidPad - SaidNum >= 101);
    }

    // Northeast (PPP) Division, which FM has no teams for, was asked for every minute for as long as it was ticked (0.11)
    [Fact]
    public void A_league_without_data_is_given_up_after_a_few_tries()
    {
        Assert.True(TryAgain(0, 1000)); Assert.False(TryAgain(1, 5)); Assert.True(TryAgain(1, 10)); Assert.True(TryAgain(2, 10));
        Assert.False(TryAgain(3, 10)); Assert.False(TryAgain(3, 100000));
    }

    [Theory]
    [InlineData(0, 700, 300, 0, 24)]
    [InlineData(315, 700, 300, 9, 34)]
    [InlineData(0, 700, 5, 0, 5)]
    [InlineData(9000, 700, 5, 4, 5)]
    [InlineData(0, 700, 0, 0, 0)]
    public void Only_the_rows_on_screen_are_drawn(float at, float h, int n, int a, int b) => Assert.Equal((a, b), Window(at, h, n));

    [Fact]
    public void The_filters_go_together()
    {
        var w = Man("a");
        Assert.True(Shows(w, new Filter()));
        Assert.False(Shows(w, new Filter { Pos = "ST" }));
        Assert.False(Shows(w, new Filter { MinMins = 900 }));
        Assert.False(Shows(w, new Filter { Listed = 1 }));
        Assert.True(Shows(w, new Filter { Listed = 2 }));
        Assert.False(Shows(w, new Filter { Only = new HashSet<string> { "b" } }));
        Assert.True(Shows(w, new Filter { Only = new HashSet<string> { "a" } }));
    }
}
