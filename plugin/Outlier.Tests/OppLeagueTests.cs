using System.Linq;
using Outlier;
using Xunit;

public class OppLeagueTests
{
    private static OppLeague.Side S(string n, int pos, int pl, int w, int d, int l, int pts, int gf = -1, int ga = -1, int gd = int.MinValue, string form = "")
    {
        var s = new OppLeague.Side { Name = n, Pos = pos, Played = pl, Won = w, Drawn = d, Lost = l, Points = pts, For = gf, Against = ga, Gd = gd };
        s.Form.AddRange(form);
        return s;
    }

    [Theory]
    [InlineData(1, "1st")] [InlineData(2, "2nd")] [InlineData(3, "3rd")] [InlineData(4, "4th")] [InlineData(9, "9th")]
    [InlineData(11, "11th")] [InlineData(12, "12th")] [InlineData(13, "13th")] [InlineData(21, "21st")] [InlineData(22, "22nd")]
    [InlineData(23, "23rd")] [InlineData(101, "101st")] [InlineData(111, "111th")] [InlineData(0, "-")] [InlineData(-1, "-")]
    public void Places_read_as_FM_writes_them(int n, string s) => Assert.Equal(s, OppLeague.Ordinal(n));

    [Theory]
    [InlineData("21:9", 21, 9)] [InlineData("21-9", 21, 9)] [InlineData("21 - 9", 21, 9)] [InlineData("0:0", 0, 0)] [InlineData(" 7 : 12 ", 7, 12)]
    public void Goals_for_and_against_read_from_FMs_text(string s, int f, int a) => Assert.Equal((f, a), OppLeague.Goals(s));

    [Theory]
    [InlineData(null)] [InlineData("")] [InlineData("99")] [InlineData("-3")] [InlineData("+12")] [InlineData("1:2:3")] [InlineData("12345:1")]
    public void Anything_else_is_not_two_figures(string s) => Assert.Null(OppLeague.Goals(s));

    [Theory]
    [InlineData(0, 'L')] [InlineData(1, 'D')] [InlineData(2, 'D')] [InlineData(3, 'W')] [InlineData(4, '?')] [InlineData(-1, '?')]
    public void Form_items_as_FMs_own_bars_switch_on_them(int v, char c) => Assert.Equal(c, OppLeague.Result(v));

    [Theory]
    [InlineData("3", 'W')] [InlineData("0", 'L')] [InlineData("1", 'D')] [InlineData("Win", 'W')] [InlineData("Draw", 'D')] [InlineData("Lost", 'L')]
    [InlineData("Loss", 'L')] [InlineData("", '?')] [InlineData(null, '?')] [InlineData("SI.Bindable.Thing", '?')]
    public void Form_items_from_text(string s, char c) => Assert.Equal(c, OppLeague.Result(s));

    [Fact]
    public void A_side_reads_as_drawn()
    {
        var roda = S("Roda JC Kerkrade", 2, 6, 6, 0, 0, 18, 21, 2, form: "WWWWW");
        Assert.Equal("W6 D0 L0", OppLeague.Record(roda));
        Assert.Equal("18 pts", OppLeague.Pts(roda));
        Assert.Equal("1 pt", OppLeague.Pts(S("x", 1, 1, 0, 1, 0, 1)));
        Assert.Equal("", OppLeague.Pts(S("x", 1, 1, 0, 1, 0, -1)));
        Assert.Equal("4 played", OppLeague.Record(S("x", 1, 4, -1, -1, -1, 3)));
    }

    [Fact]
    public void A_game_compares_points_scored_and_conceded_as_drawn()
    {
        // the drawing (the owner's pick 01:36): Roda 18 pts from 6, 21 scored, 2 conceded; Groningen 10 from 7, 9 and 11
        var us = S("Roda JC Kerkrade", 2, 6, 6, 0, 0, 18, 21, 2);
        var them = S("FC Groningen", 9, 7, 3, 1, 3, 10, 9, 11);
        var g = OppLeague.Game(us, them);
        Assert.Equal(new[] { "Points", "Scored", "Conceded" }, g.Select(x => x.Label).ToArray());
        Assert.Equal(("3.00", "1.43"), (g[0].L, g[0].R));
        Assert.Equal(("3.50", "1.29"), (g[1].L, g[1].R));
        Assert.Equal(("0.33", "1.57"), (g[2].L, g[2].R));
        Assert.Equal(-1, g[0].Better); Assert.Equal(-1, g[1].Better);
        Assert.Equal(-1, g[2].Better);   // fewer conceded is better
        Assert.True(g[2].LowerBetter);
        Assert.Equal(1.0, (double)g[0].LeftShare, 3);
        Assert.Equal(10.0 / 7.0 / 3.0, (double)g[0].RightShare, 3);
        Assert.Equal(1.0, (double)g[1].LeftShare, 3);   // the larger of 2.5 and the two figures is the bar's end
        Assert.All(g, x => Assert.InRange(x.LeftShare, 0.04f, 1f));
    }

    [Fact]
    public void Without_two_goal_figures_the_goal_difference_is_compared()
    {
        var us = S("A", 1, 4, 3, 1, 0, 10, gd: 6);
        var them = S("B", 8, 4, 0, 1, 3, 1, gd: -5);
        var g = OppLeague.Game(us, them);
        Assert.Equal(new[] { "Points", "Goal diff." }, g.Select(x => x.Label).ToArray());
        Assert.Equal(("1.50", "-1.25"), (g[1].L, g[1].R));
        Assert.Equal(-1, g[1].Better);
        Assert.True(g[1].LeftShare > g[1].RightShare);
        Assert.InRange(g[1].RightShare, 0.04f, 1f);
    }

    [Fact]
    public void Level_figures_mark_neither_side_and_no_games_give_no_lines()
    {
        var a = S("A", 1, 2, 1, 1, 0, 4, 3, 1);
        var b = S("B", 2, 2, 1, 1, 0, 4, 2, 1);
        var g = OppLeague.Game(a, b);
        Assert.Equal(0, g[0].Better);
        Assert.Equal(0, g[2].Better);
        Assert.Empty(OppLeague.Game(S("A", 1, 0, 0, 0, 0, 0), b));
        Assert.Empty(OppLeague.Game(null, b));
    }
}
