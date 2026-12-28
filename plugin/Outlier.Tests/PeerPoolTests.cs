using System.Linq;
using Xunit;

namespace Outlier.Tests;

public class PeerPoolTests
{
    private static PeerPool With(params float[] first)
    {
        var p = new PeerPool("Premier League", false);
        p.Set("CB", first.Select(x => new[] { x, float.NaN, -x }).ToList(), 3);
        return p;
    }

    [Fact]
    public void A_figure_is_ranked_in_its_own_position_and_league()
    {
        var p = With(3f, 1f, 2f, 5f, 4f);
        Assert.Equal(100, p.Pct("CB", 0, 5f, false));
        Assert.Equal(0, p.Pct("CB", 0, 1f, false));
        Assert.Equal(50, p.Pct("CB", 0, 3f, false));
        Assert.Equal(0, p.Pct("CB", 0, 5f, true));
        Assert.Null(p.Pct("ST", 0, 3f, false));
        Assert.Equal(new[] { 1f, 2f, 3f, 4f, 5f }, p.Spread("CB", 0));
        Assert.Null(p.Spread("ST", 0));
        Assert.Null(p.Spread("CB", 3));
    }

    // Header % reads 0 for players FM knows little of, and League.Trusted makes that no figure.
    [Fact]
    public void Missing_figures_are_nobodys_rank()
    {
        var p = With(3f, 1f, 2f, 5f, 4f);
        Assert.Null(p.Pct("CB", 1, 50f, false));            // nobody has one
        Assert.Null(p.Pct("CB", 0, float.NaN, false));
        Assert.Null(p.Pct("CB", 0, float.NegativeInfinity, false));
        var few = With(3f, float.NaN, 2f, float.NegativeInfinity, 4f);
        Assert.Equal(3, few.Spread("CB", 0).Length);
        Assert.Null(few.Pct("CB", 0, 3f, false));           // three to stand among are too few
    }

    // Leoni, 22 Dec: "Tackles 0.0". Where FM gives a league's players all the same figure, nobody is the 50th for it.
    [Fact]
    public void One_figure_for_everybody_ranks_nobody()
    {
        var p = With(0f, 0f, 0f, 0f, 0f, 0f);
        Assert.Null(p.Pct("CB", 0, 0f, false));
        Assert.Equal(0, p.Count("CB"));
    }

    [Fact]
    public void Its_size_is_the_most_players_any_measure_has()
    {
        Assert.Equal(5, With(1f, 2f, 3f, 4f, float.NaN).Count("CB") + 1);
        Assert.Equal(0, With(1f).Count("ST"));
        Assert.True(With(1f).Any);
        Assert.True(With(1f).Has("CB"));
        Assert.False(new PeerPool("", true).Any);
    }

    [Theory]
    [InlineData("Eredivisie", "eredivisie ", true)] [InlineData("Premier League", "Premier League 2", false)] [InlineData("", "", false)] [InlineData(null, null, false)]
    public void Leagues_are_told_by_name(string a, string b, bool same) => Assert.Equal(same, PeerPool.Same(a, b));
}
