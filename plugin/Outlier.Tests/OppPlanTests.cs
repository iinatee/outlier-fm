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
    public void Words_when_nothing_is_known()
    {
        var w = OppPlan.Words(new List<OppPlan.Shape>(), new List<OppPlan.Shape>());
        Assert.Equal(new[] { "No formation figures for this season yet." }, w);
    }

    [Fact]
    public void Words_name_the_main_shape_the_best_and_the_worst()
    {
        var with = OppPlan.Order(new[] { S("4-4-2 Diamond Narrow", 900, 6, 10), S("4-3-3 DM Wide", 360, 6, 4), S("5-3-2", 60, 2, 0) });
        var without = OppPlan.Order(new[] { S("4-4-2", 900, 3), S("4-5-1", 360, 4) });
        var w = OppPlan.Words(with, without);
        Assert.Equal(3, w.Count);
        Assert.Equal("Mostly 4-4-2 Diamond Narrow with the ball: 68% of their minutes, 10 starts. Also 4-3-3 DM Wide (27%).", w[0]);
        Assert.Equal("They create most in 4-3-3 DM Wide: 1.50 clear-cut chances a 90.", w[1]);
        Assert.Equal("Without the ball mostly 4-4-2 (71%); they concede most in 4-5-1 (1.00 clear-cut chances a 90), least in 4-4-2 (0.30).", w[2]);
    }

    [Fact]
    public void Words_for_one_shape_only()
    {
        var with = OppPlan.Order(new[] { S("4-2-3-1", 450, 5, 5) });
        var without = OppPlan.Order(new[] { S("4-4-1-1", 450, 2) });
        var w = OppPlan.Words(with, without);
        Assert.Equal("Always 4-2-3-1 with the ball so far, 5 starts.", w[0]);
        Assert.Equal("1.00 clear-cut chances created a 90 in 4-2-3-1.", w[1]);
        Assert.Equal("Always 4-4-1-1 without the ball; 0.40 clear-cut chances conceded a 90 in 4-4-1-1.", w[2]);
    }

    [Fact]
    public void Words_leave_out_a_small_second_shape_and_unrated_rates()
    {
        var with = OppPlan.Order(new[] { S("4-4-2", 900, 5, 1), S("4-3-3", 80, 3, 0) });
        var w = OppPlan.Words(with, new List<OppPlan.Shape>());
        Assert.Equal(2, w.Count);
        Assert.Equal("Mostly 4-4-2 with the ball: 92% of their minutes, 1 start.", w[0]);
        Assert.Equal("0.50 clear-cut chances created a 90 in 4-4-2.", w[1]);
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
