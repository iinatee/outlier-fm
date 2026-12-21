using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;

public class WageMixTests
{
    [Theory]
    [InlineData("Star Player", 0)]
    [InlineData("Important Player", 0)]
    [InlineData("Regular Starter", 0)]
    [InlineData("First-Choice Goalkeeper", 0)]
    [InlineData("Squad Player", 1)]
    [InlineData("Impact Sub", 1)]
    [InlineData("Cup Goalkeeper", 1)]
    [InlineData("Domestic Cup Goalkeeper", 1)]
    [InlineData("Continental Cup Goalkeeper", 1)]
    [InlineData("Fringe Player", 2)]
    [InlineData("Emergency Backup", 2)]
    [InlineData("Backup", 2)]
    [InlineData("Breakthrough Prospect", 3)]
    [InlineData("Future Prospect", 3)]
    [InlineData("Youngster", 3)]
    [InlineData("Hot Prospect for the Future", 3)]
    [InlineData("Not Needed", 4)]
    [InlineData("", 4)]
    [InlineData("<b>Star Player</b>", 0)]
    public void Player_types_fall_in_their_group(string type, int group)
    {
        Assert.Equal(group, WageMix.GroupOf(type));
    }

    private static WageMix.Line L(string n, int p, double t) => new() { Name = n, Players = p, Total = t };

    [Fact]
    public void Mix_sums_groups_and_shares_from_FM_rows()
    {
        // the 0.8.1 run's Finances > Wages (6/10/2033), p/w
        var rows = new List<WageMix.Line>
        {
            L("Star Player", 2, 199674), L("Important Player", 3, 184500), L("Regular Starter", 3, 133300),
            L("Squad Player", 7, 148398), L("Impact Sub", 10, 175107), L("Fringe Player", 6, 38175),
            L("Emergency Backup", 1, 3800), L("Breakthrough Prospect", 10, 29587), L("Future Prospect", 32, 74813),
            L("Youngster", 26, 14243), L("First-Choice Goalkeeper", 0, 0), L("Cup Goalkeeper", 0, 0),
            L("Domestic Cup Goalkeeper", 1, 11490), L("Continental Cup Goalkeeper", 0, 0), L("Backup", 0, 0),
            L("Emergency Backup", 2, 11934),
        };
        var g = WageMix.Mix(rows);
        Assert.Equal(new[] { "Key players", "Rotation", "Back-ups", "Prospects" }, g.Select(x => x.Name).ToArray());
        Assert.Equal(517474, g[0].Total, 6);
        Assert.Equal(8, g[0].Players);
        Assert.Equal(334995, g[1].Total, 6);   // squad 148,398 + impact 175,107 + domestic cup GK 11,490
        Assert.Equal(18, g[1].Players);
        Assert.Equal(53909, g[2].Total, 6);
        Assert.Equal(9, g[2].Players);
        Assert.Equal(118643, g[3].Total, 6);
        Assert.Equal(68, g[3].Players);
        Assert.Equal(1.0, g.Sum(x => x.Share), 9);
        Assert.Equal(517474.0 / 1025021, g[0].Share, 9);
        Assert.Equal("Star Player", g[0].Lines[0].Name);   // largest first
        Assert.DoesNotContain(g.SelectMany(x => x.Lines), l => l.Players == 0 && l.Total == 0);
    }

    [Fact]
    public void Mix_of_nothing_is_empty_and_NaN_is_no_wage()
    {
        Assert.Empty(WageMix.Mix(new List<WageMix.Line>()));
        var g = WageMix.Mix(new[] { L("Youngster", 3, double.NaN) });
        Assert.Single(g);
        Assert.Equal(0, g[0].Total);
        Assert.Equal(0, g[0].Share);
    }

    // 0.10.6: the run of 0.10.3 counted FM's own "Overall" row (103 players, £1,025,021) as a type
    [Fact]
    public void FMs_overall_row_is_not_a_type()
    {
        var lines = new List<WageMix.Line>
        {
            new() { Name = "Star Player", Players = 8, Total = 517000 },
            new() { Name = "Squad Player", Players = 18, Total = 335000 },
            new() { Name = "Fringe Player", Players = 9, Total = 53900 },
            new() { Name = "Hot Prospect for the Future", Players = 68, Total = 119121 },
            new() { Name = "Overall", Players = 103, Total = 1025021 },
        };
        var g = WageMix.Mix(lines);
        Assert.Equal(4, g.Count);
        Assert.Equal(103, g.Sum(x => x.Players));
        Assert.Equal(1025021, g.Sum(x => x.Total), 3);
        Assert.Equal(517000 / 1025021.0, g[0].Share, 6);
        Assert.DoesNotContain(g, x => x.Name == "Others");
    }

    [Fact]
    public void A_total_row_is_found_by_its_sums_in_any_language()
    {
        var lines = new List<WageMix.Line>
        {
            new() { Name = "Star Player", Players = 2, Total = 2000 },
            new() { Name = "Squad Player", Players = 3, Total = 1500 },
            new() { Name = "Gesamt", Players = 5, Total = 3501 },
        };
        Assert.True(WageMix.IsTotal(lines[2], lines));
        Assert.False(WageMix.IsTotal(lines[0], lines));
        Assert.Equal(5, WageMix.Mix(lines).Sum(x => x.Players));
        // a real type that happens to have as many players as the rest, but not their wages, stays
        var other = new List<WageMix.Line>
        {
            new() { Name = "Star Player", Players = 2, Total = 2000 },
            new() { Name = "Squad Player", Players = 3, Total = 1500 },
            new() { Name = "Not Needed", Players = 5, Total = 900 },
        };
        Assert.False(WageMix.IsTotal(other[2], other));
        Assert.Equal(10, WageMix.Mix(other).Sum(x => x.Players));
        Assert.True(WageMix.IsTotal(new WageMix.Line { Name = "<b>Overall</b>", Players = 1, Total = 1 }, other));
    }
}
