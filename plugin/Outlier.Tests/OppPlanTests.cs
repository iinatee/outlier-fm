using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;

public class OppPlanTests
{
    private static OppPlan.Shape S(string name, float min, float ccc, float starts = float.NaN) =>
        new() { Name = name, Min = min, Ccc = ccc, Starts = starts };

    [Fact]
    public void Order_sorts_by_minutes_and_gives_shares()
    {
        var l = OppPlan.Order(new[] { S("4-3-3", 300, 2), S("4-4-2", 900, 5), S("", 50, 1), S("3-5-2", 0, 0), null });
        Assert.Equal(new[] { "4-4-2", "4-3-3" }, l.Select(x => x.Name));
        Assert.Equal(0.75f, l[0].Share, 0.0001f);
        Assert.Equal(0.25f, l[1].Share, 0.0001f);
    }

    [Fact]
    public void Order_ties_go_by_name()
    {
        var l = OppPlan.Order(new[] { S("B", 100, 1), S("A", 100, 1) });
        Assert.Equal(new[] { "A", "B" }, l.Select(x => x.Name));
    }

    [Fact]
    public void Per90_and_rating_need_90_minutes()
    {
        var a = S("4-4-2", 180, 3);
        Assert.Equal(1.5f, a.Per90, 0.0001f);
        Assert.True(a.Rated);
        var b = S("5-3-2", 89, 4);
        Assert.False(b.Rated);
        var c = S("4-2-3-1", 200, float.NaN);
        Assert.False(c.Rated);
        Assert.True(float.IsNaN(c.Per90));
        Assert.Equal("-", OppPlan.Rate(c.Per90));
    }

    [Fact]
    public void Most_breaks_ties_by_minutes_then_name()
    {
        var l = new List<OppPlan.Shape> { S("B", 180, 2), S("A", 180, 2), S("C", 360, 4) };
        Assert.Equal("C", OppPlan.Most(l).Name);
        l = new List<OppPlan.Shape> { S("B", 180, 2), S("A", 180, 2) };
        Assert.Equal("A", OppPlan.Most(l).Name);
    }

    [Fact]
    public void Points_when_nothing_is_known()
    {
        var w = OppPlan.Points(new List<OppPlan.Shape>(), new List<OppPlan.Shape>());
        Assert.Equal(new[] { ("This season", "No formation figures yet") }, w);
    }

    [Fact]
    public void Points_name_the_main_shape_the_best_and_the_worst()
    {
        var with = OppPlan.Order(new[] { S("4-4-2 Diamond Narrow", 900, 6, 10), S("4-3-3 DM Wide", 360, 6, 4), S("5-3-2", 60, 2, 0) });
        var without = OppPlan.Order(new[] { S("4-4-2", 900, 3), S("4-5-1", 360, 4) });
        var w = OppPlan.Points(with, without);
        Assert.Equal(4, w.Count);
        Assert.Equal(("With the ball", "Mostly 4-4-2 Diamond Narrow (68% of minutes, 10 starts); also 4-3-3 DM Wide (27%)"), w[0]);
        Assert.Equal(("Creating", "Most in 4-3-3 DM Wide: 1.50 clear-cut chances a 90"), w[1]);
        Assert.Equal(("Without the ball", "Mostly 4-4-2 (71% of minutes)"), w[2]);
        Assert.Equal(("Conceding", "Most in 4-5-1 (1.00 a 90), least in 4-4-2 (0.30)"), w[3]);
    }

    [Fact]
    public void Points_for_one_shape_only()
    {
        var with = OppPlan.Order(new[] { S("4-2-3-1", 450, 5, 5) });
        var without = OppPlan.Order(new[] { S("4-4-1-1", 450, 2) });
        var w = OppPlan.Points(with, without);
        Assert.Equal(("With the ball", "Always 4-2-3-1 so far (5 starts)"), w[0]);
        Assert.Equal(("Creating", "1.00 clear-cut chances a 90 in 4-2-3-1"), w[1]);
        Assert.Equal(("Without the ball", "Always 4-4-1-1 so far"), w[2]);
        Assert.Equal(("Conceding", "0.40 clear-cut chances a 90 in 4-4-1-1"), w[3]);
    }

    [Fact]
    public void Points_leave_out_a_small_second_shape_and_unrated_rates()
    {
        var with = OppPlan.Order(new[] { S("4-4-2", 900, 5, 1), S("4-3-3", 80, 3, 0) });
        var w = OppPlan.Points(with, new List<OppPlan.Shape>());
        Assert.Equal(2, w.Count);
        Assert.Equal(("With the ball", "Mostly 4-4-2 (92% of minutes, 1 start)"), w[0]);
        Assert.Equal(("Creating", "0.50 clear-cut chances a 90 in 4-4-2"), w[1]);
    }

    [Fact]
    public void Points_fit_one_line_at_21_9_for_Nathans_opposition()
    {
        // FC Groningen in Nathan's 0.10.12 log: the longest point must fit the 586-unit text column at 12 px (0.6 em a
        // character, OppPlan.NameSize's regular face)
        var with = OppPlan.Order(new[] { S("4-4-2 Diamond Narrow", 1592, 20, 26), S("4-2-3-1 DM AM Wide", 172, 0, 2), S("5-2-1-2 DM AM", 125, 0, 0) });
        var without = OppPlan.Order(new[] { S("4-4-2 2DM", 1397, 31), S("4-4-2 Diamond Narrow", 195, 2), S("4-2-3-1 DM AM Wide", 172, 1), S("5-2-1-2 DM AM", 125, 1) });
        foreach (var (_, text) in OppPlan.Points(with, without)) Assert.True(text.Length * 0.6f * 12f <= 586f, text);
    }

    [Theory]
    [InlineData("4-4-2 Diamond Narrow", 172f, true, 12f)]
    [InlineData("4-4-2 Diamond Narrow", 146f, true, 11f)]
    [InlineData("4-2-3-1 DM AM Wide", 172f, false, 12f)]
    [InlineData("4-1-2-1-2 DM AM Narrow", 172f, true, 11f)]
    public void A_formation_name_gets_the_size_it_fits_at(string name, float width, bool bold, float size)
    {
        Assert.Equal(size, OppPlan.NameSize(name, width, bold));
    }

    [Theory]
    // 0.10.14 at 21:9: the panel 722 wide, each table 338; name cells 160 with the ball, 174 without, less 4
    [InlineData("4-4-2 Diamond Narrow", 156f, true, 13f, false)]   // bold would be 177: white regular at 13
    [InlineData("4-4-2 Diamond Narrow", 156f, false, 13f, false)]
    [InlineData("4-4-2 2DM", 170f, true, 13f, true)]
    [InlineData("4-2-3-1 DM AM Wide", 170f, true, 13f, true)]       // 159 bold
    [InlineData("4-2-3-1 DM AM Narrow", 156f, false, 13f, false)]
    [InlineData("4-1-2-1-2 DM AM Narrow", 156f, false, 11f, false)] // 22 letters: 158 at 12, 145 at 11
    [InlineData("4-1-2-1-2 DM AM Narrow", 170f, true, 12f, false)]
    [InlineData("A very long formation name indeed", 120f, true, 11f, false)]   // the smallest; the cell cuts it, the tip has it
    public void A_formation_name_gets_its_size_and_weight(string name, float width, bool top, float size, bool bold)
    {
        Assert.Equal((size, bold), OppPlan.NameFit(name, width, top));
    }

    [Fact]
    public void Names_in_one_table_differ_in_size_only_when_one_does_not_fit()
    {
        // a top row never gets bold at a smaller size than the rows under it
        foreach (var n in new[] { "4-4-2 Diamond Narrow", "4-4-2 2DM", "4-2-3-1 DM AM Wide", "5-2-1-2 DM AM" })
            foreach (var w in new[] { 140f, 156f, 170f, 200f })
            {
                var (size, bold) = OppPlan.NameFit(n, w, true);
                var (rest, _) = OppPlan.NameFit(n, w, false);
                Assert.Equal(rest, size);
                if (bold) Assert.Equal(OppPlan.RowText, size);
            }
    }

    [Fact]
    public void TextSize_takes_the_first_size_that_fits_else_the_last()
    {
        Assert.Equal(13f, OppPlan.TextSize("Most in 4-4-2 2DM (2.00 a 90), least in 4-2-3-1 DM AM Wide (0.52)", 544f, false, 13f, 12f, 11f));
        Assert.Equal(11f, OppPlan.TextSize("Most in 4-2-3-1 DM AM Narrow (2.00 a 90), least in 4-4-2 Diamond Narrow (0.52)", 544f, false, 13f, 12f, 11f));
        Assert.Equal(11f, OppPlan.TextSize(new string('x', 200), 544f, false, 13f, 12f, 11f));
        Assert.Equal(13f, OppPlan.TextSize("", 10f, true, 13f));
    }

    [Fact]
    public void FreeRight_finds_the_space_right_of_the_lowest_row()
    {
        // the opposition Overview at 21:9 (0.8.1 run, shot wts/02): grid 2222.1 wide, General Performance at 11.8,339.9
        // 640.5x311.7 (dump w18opp); the other tiles' sizes read off the shot: top row UpcomingMatch + the stacked Manager
        // Information and Notable Players; bottom row General Performance, News, Fixture Schedule
        var tiles = new List<(float, float, float, float)>
        {
            (11.8f, 0f, 1293f, 327.9f), (1316.8f, 0f, 893.3f, 156f), (1316.8f, 168f, 893.3f, 159.9f),
            (11.8f, 339.9f, 640.5f, 311.7f), (664.3f, 339.9f, 309.6f, 311.7f), (985.9f, 339.9f, 485f, 311.7f),
        };
        var f = OppPlan.FreeRight(tiles, 2222.1f, 520f);
        Assert.NotNull(f);
        Assert.Equal(1482.7f, f.Value.X, 0.05f);
        Assert.Equal(339.9f, f.Value.Y, 0.05f);
        Assert.Equal(727.6f, f.Value.W, 0.05f);
        Assert.Equal(311.7f, f.Value.H, 0.05f);
    }

    [Fact]
    public void FreeRight_gives_nothing_when_narrow_or_taken()
    {
        var tiles = new List<(float, float, float, float)> { (12f, 0f, 600f, 300f), (624f, 0f, 600f, 300f) };
        Assert.Null(OppPlan.FreeRight(tiles, 1500f, 520f));   // 1500 - 12 - 1236 = 252
        Assert.NotNull(OppPlan.FreeRight(tiles, 1800f, 520f));
        // a taller tile from the row above reaching down into the space
        tiles.Add((1300f, -200f, 300f, 400f));
        Assert.Null(OppPlan.FreeRight(tiles, 1800f, 520f));
        Assert.Null(OppPlan.FreeRight(new List<(float, float, float, float)>(), 1800f, 520f));
        Assert.Null(OppPlan.FreeRight(tiles, float.NaN, 520f));
    }
}
