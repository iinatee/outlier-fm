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

    // the score itself: ScoreRuleTests
    [Fact]
    public void No_league_no_score()
    {
        var w = Man("a", 77);
        Rate(w, "W");
        Assert.Equal(-1, w.Score);
        Assert.True(double.IsNaN(w.Exact));
    }

    [Fact]
    public void Players_of_one_score_stand_by_what_is_behind_it()
    {
        var a = Man("a", 90); a.Exact = 89.6; var b = Man("b", 90); b.Exact = 90.4; var c = Man("c", 91); c.Exact = 90.6; var none = Man("d", -1);
        Assert.Equal(new[] { "c", "b", "a", "d" }, Sorted(new[] { none, a, b, c }, Col.Score, 0, true).Select(w => w.Name).ToArray());
        Assert.Equal(new[] { "a", "b", "c", "d" }, Sorted(new[] { none, a, b, c }, Col.Score, 0, false).Select(w => w.Name).ToArray());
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

    // The owner's picture of 0.12: "Save %" under "Stands out" and under "Weak spot"
    [Fact]
    public void The_weak_spot_is_never_one_of_those_that_stand_out()
    {
        int[] keeper = { 0, 0, 0, 0, 0, 1, 0, 0, 1, 0, 0, 0, 0, 0, 0, 3, 3, 1 };
        var p = Enumerable.Repeat(-1, 18).ToArray();
        p[8] = 40; p[15] = 98; p[16] = 90; p[17] = 95; p[5] = 60;
        Assert.Equal(16, Weak(p, keeper));
        Assert.Equal(16, Weak(p, keeper, Best(p, keeper, 2)));
        Assert.Equal(8, Weak(p, keeper, Best(p, keeper, 3)));
        Assert.Equal(-1, Weak(p, keeper, Best(p, keeper, 5)));
    }

    // The owner 23 Dec 04:45: "Can I filter for multiple positions at once?"
    [Fact]
    public void Positions_are_picked_one_by_one()
    {
        var f = new Filter();
        Toggle(f, "W", 8); Toggle(f, "ST", 8);
        Assert.True(Shows(Man("a"), f)); Assert.True(Shows(Man("b", 50, "ST"), f)); Assert.False(Shows(Man("c", 50, "CB"), f));
        Toggle(f, "W", 8);
        Assert.False(Shows(Man("a"), f));
        Toggle(f, "ST", 8);
        Assert.Empty(f.Pos);                    // the last one taken away: everybody again
        foreach (var g in new[] { "GK", "CB", "FB", "DM", "CM", "W", "AM", "ST" }) Toggle(f, g, 8);
        Assert.Empty(f.Pos);                    // all eight are all of them
        Toggle(f, "CM", 8); Toggle(f, "", 8);
        Assert.Empty(f.Pos);
    }

    [Fact]
    public void Several_positions_share_their_columns()
    {
        int[] st = { 3, 3, 2, 1, 0, 0, 2, 0, 1, 2, 1, 0, 0, 2, 1, 0, 0, 0 }, gk = { 0, 0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 3, 3, 1 };
        Assert.Null(RecruitPlan.Shown(new int[0][], false, 6));
        Assert.Equal(Top(W, 6), RecruitPlan.Shown(new[] { W }, false, 6));
        Assert.Equal(new[] { 0, 1, 2, 6, 3, 4 }, RecruitPlan.Shown(new[] { W, st }, false, 6));     // xG, shots, xA and dribbles 5 each
        Assert.Equal(new[] { 15, 16, 8, 17 }, RecruitPlan.Shown(new[] { gk }, true, 6));
        Assert.Null(RecruitPlan.Shown(new[] { gk, st }, true, 6));
    }

    // every measure that can stand over a column, plain and with the order going by it
    [Fact]
    public void A_columns_name_is_never_cut()
    {
        float room = Columns(1454, Top(W, 6)).First(c => c.Col == Col.Measure).W - HeadPad - 2;
        foreach (var r in Outlier.ScoreRule.Raws.Where((r, i) => i < Outlier.ScoreRule.Shown || r.Key is "Held%" or "Con"))
            foreach (bool by in new[] { false, true })
            {
                var (t, size) = Heading_(r.Label, r.Short, room, by);
                Assert.True(Outlier.Sheet.Wide(t, size, by) + (by ? 15 : 0) <= room, t);
                Assert.True(size >= 12);
                if (!by) Assert.Equal(r.Label, t);
            }
    }

    [Theory]
    [InlineData("", 12, "players")] [InlineData("", 1, "player")] [InlineData("W", 1, "winger")] [InlineData("W", 3, "wingers")]
    [InlineData("CB FB", 40, "centre-backs and full-backs")] [InlineData("W AM ST", 40, "wingers, attacking mids and strikers")] [InlineData("CB FB DM CM", 40, "players in 4 positions")]
    public void The_title_says_who_is_listed(string pos, int n, string say) => Assert.Equal(say, Who_(pos.Split(' ', System.StringSplitOptions.RemoveEmptyEntries), n));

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

    // The owner's page with the list of pages at the left (0.11): names were cut there ("Headers wor", "xG prevented")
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
        Assert.False(Shows(w, new Filter { Pos = { "ST" } }));
        Assert.False(Shows(w, new Filter { MinMins = 900 }));
        Assert.False(Shows(w, new Filter { Listed = 1 }));
        Assert.True(Shows(w, new Filter { Listed = 2 }));
        w.No = 7;
        Assert.False(Shows(w, new Filter { Only = new HashSet<int> { 8 } }));
        Assert.True(Shows(w, new Filter { Only = new HashSet<int> { 7 } }));
    }
}
