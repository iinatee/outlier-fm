using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;

// The Data Hub compares a player with every player of the league, whatever the position (the owner, 1 Jan 2027)
public class EveryoneRuleTests
{
    private static float[] Row(int pos, float mins, params (string Key, float V)[] figs)
    {
        var r = Enumerable.Repeat(float.NaN, ScoreRule.Raws.Length + 3).ToArray();
        r[ScoreRule.Raws.Length] = pos; r[ScoreRule.Raws.Length + 1] = mins;
        foreach (var (k, v) in figs) r[ScoreRule.At(k)] = v;
        return r;
    }
    private static float At(string axis, float[] row) => EveryoneRule.At(EveryoneRule.On(axis), axis, row);

    // as FM writes them on its Player Analytics tiles (the logs of 0.23 to 0.54)
    [Theory]
    [InlineData("Expected Goals Prevented")] [InlineData("Save Percentage (%)")] [InlineData("Headers Attempted/90 Minutes")] [InlineData("Headers Won Ratio (%)")]
    [InlineData("Key Passes/90 Minutes")] [InlineData("Open Play Expected Assists/90 Minutes")] [InlineData("Crosses Attempted/90 Minutes")] [InlineData("Cross Completion %")]
    [InlineData("Blocks/90 Minutes")] [InlineData("Clearances/90 Minutes")] [InlineData("Non Penalty xG/90 Minutes")] [InlineData("Saves/90 Minutes")] [InlineData("Dribbles/90 Minutes")]
    [InlineData("Possession Lost/90 Minutes")] [InlineData("Possession Won/90 Minutes")] [InlineData("Passes Attempted/90 Minutes")] [InlineData("Pass Completion (%)")]
    [InlineData("Progressive Passes/90 Minutes")] [InlineData("Distance Covered / 90 Minutes")] [InlineData("High Intensity Sprints/90 Minutes")] [InlineData("Goals/90 Minutes")]
    [InlineData("Conversion Rate (%)")] [InlineData("Shots on Target/90 Minutes")] [InlineData("Expected Goals per Shot")] [InlineData("Tackles Attempted/90 Minutes")]
    [InlineData("Tackles Won Ratio (%)")] [InlineData("Shots/90 Minutes")] [InlineData("Shots On Target (%)")]
    [InlineData("Blocks/90")] [InlineData("Shots on Target/90")] [InlineData("Passes Attempted/90")]
    public void EveryAxisOfPlayerAnalyticsIsKnown(string axis) => Assert.NotNull(EveryoneRule.On(axis));

    [Theory] [InlineData("Set Piece Expected Assists")] [InlineData("Set Piece Crosses attempted")] [InlineData("")] [InlineData(null)]
    public void WhatIsNotReadStaysFMs(string axis) => Assert.Null(EveryoneRule.On(axis));

    [Fact]
    public void FiguresMadeOfTwo()
    {
        var r = Row(16384, 900, ("Tck", 3f), ("Tck%", 60f), ("Hdr", 2f), ("Hdr%", 0.5f), ("xG", 0.6f), ("Sh", 3f), ("G", 0.5f), ("SoT", 1.5f), ("xGP", 0.2f));
        Assert.Equal((double)(5f), (double)At("Tackles Attempted/90 Minutes", r), 2);
        Assert.Equal((double)(4f), (double)At("Headers Attempted/90 Minutes", r), 2);
        Assert.Equal((double)(50f), (double)At("Headers Won Ratio (%)", r), 2);
        Assert.Equal((double)(0.2f), (double)At("Expected Goals per Shot", r), 2);
        Assert.Equal((double)(100f / 6f), (double)At("Conversion Rate (%)", r), 2);
        Assert.Equal((double)(50f), (double)At("Shots On Target (%)", r), 2);
        Assert.Equal((double)(2f), (double)At("Expected Goals Prevented", r), 2);      // FM's is the season's sum
    }

    [Fact]
    public void OneGoalInAHundredShotsIsOnePercent() => Assert.Equal(1.0, (double)At("Conversion Rate (%)", Row(16384, 900, ("Sh", 5f), ("G", 0.05f))), 2);

    [Fact]
    public void NothingIsMadeUpWhereAFigureIsMissing()
    {
        var r = Row(16, 900, ("Sh", 0f), ("G", 0f), ("Tck", 1f), ("Tck%", 0f));
        Assert.True(float.IsNaN(At("Conversion Rate (%)", r)));
        Assert.True(float.IsNaN(At("Tackles Attempted/90 Minutes", r)));
        Assert.True(float.IsNaN(At("Dribbles/90 Minutes", r)));
    }

    [Theory]
    [InlineData("Premier League, This Season", "Premier League", true)]
    [InlineData("Premier League, This Season", "", true)]
    [InlineData("", "Premier League", true)]
    [InlineData(null, "Premier League", true)]
    [InlineData("Premier League, Last Season", "Premier League", false)]
    [InlineData("All Competitions, This Season", "Premier League", false)]
    [InlineData("UEFA Champions League, This Season", "Premier League", false)]
    public void OnlyTheLeagueAndSeasonThatWereRead(string line, string league, bool here) => Assert.Equal(here, EveryoneRule.Here(line, league));

    [Fact]
    public void TheWordsSayWhoIsCompared()
    {
        var rows = new List<float[]> { Row(1, 900, ("Pas", 20f), ("Sv%", 70f)), Row(16, 900, ("Pas", 40f), ("Tck", 2f)), Row(16384, 900, ("Pas", 15f), ("Tck", 1f)) };
        Assert.Equal("players", EveryoneRule.Who(rows, r => r[ScoreRule.At("Pas")]));
        Assert.Equal("outfield players", EveryoneRule.Who(rows, r => r[ScoreRule.At("Tck")]));
        Assert.Equal("goalkeepers", EveryoneRule.Who(rows, r => r[ScoreRule.At("Sv%")]));
        Assert.Equal("Premier League, 312 outfield players with 300+ minutes, All competitions (success rates: league games)", EveryoneRule.Line("Premier League", 312, "outfield players", 300, true));
        Assert.DoesNotContain("success", EveryoneRule.Line("Premier League", 312, "players", 300, false));
    }

    // A defender stands among the strikers too: few shots are a low percentile, not a middling one
    [Fact]
    public void ADefenderIsComparedWithStrikers()
    {
        var all = new List<float[]>();
        for (int i = 0; i < 10; i++) { all.Add(Row(16, 900, ("Sh", 0.1f * i))); all.Add(Row(16384, 900, ("Sh", 2f + 0.1f * i))); }
        var own = Row(16, 900, ("Sh", 0.5f)); var of = PeerScaleRule.For("ShT/90", "");
        Assert.Equal(50, PeerScaleRule.Place(of, own, all.Where(r => (int)r[ScoreRule.Raws.Length] == 16).ToList()).Value.Pct is int p && p > 40 && p < 65 ? 50 : -1);
        Assert.True(PeerScaleRule.Place(of, own, all).Value.Pct < 35);
    }
}
