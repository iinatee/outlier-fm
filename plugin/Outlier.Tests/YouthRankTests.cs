using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;

// YouthRank (0.7.85): the Youth Setup overview's youth table under a short First Team Candidates list. Players of the
// club's youth teams, best average rating first; sizes in UI units.
public class YouthRankTests
{
    private static YouthRank.P Pl(string name, float rating, float apps, string team = "B", float age = 19f)
        => new YouthRank.P { Name = name, Rating = rating, Apps = apps, Team = team, Age = age };

    private static string[] Names(IEnumerable<YouthRank.P> ps) => ps.Select(p => p.Name).ToArray();

    [Fact]
    public void BestAverageFirst_AmongPlayersWithThreeGamesOrMore()
    {
        var all = new[] { Pl("A", 7.2f, 5), Pl("B", 7.5f, 2), Pl("C", 6.9f, 10), Pl("D", 7.5f, 8), Pl("E", float.NaN, 4),
                          Pl("F", 7.0f, 3), Pl("G", 6.5f, 3) };
        Assert.Equal(new[] { "D", "A", "F", "C", "G" }, Names(YouthRank.Rank(all)));
    }

    [Fact]
    public void EqualAverages_MoreGamesFirst_ThenName()
    {
        var all = new[] { Pl("X", 7.0f, 4), Pl("Y", 7.0f, 9), Pl("W", 7.0f, 4), Pl("Z", 6.0f, 3) };
        Assert.Equal(new[] { "Y", "W", "X", "Z" }, Names(YouthRank.Rank(all)));
    }

    [Fact]
    public void TooFewWithThreeGames_EveryoneWithAGameCounts()
    {
        var all = new[] { Pl("A", 7.1f, 2), Pl("B", 6.8f, 1), Pl("C", 7.3f, 3), Pl("D", float.NaN, 0), Pl("E", 0f, 0) };
        Assert.Equal(new[] { "C", "A", "B" }, Names(YouthRank.Rank(all)));
        Assert.Equal(1, YouthRank.MinGames(all));
        Assert.Equal(YouthRank.MinApps, YouthRank.MinGames(Enumerable.Range(0, 4).Select(i => Pl("P" + i, 7f, 3)).ToList()));
    }

    [Fact]
    public void NoGamesYet_NobodyRanked()
    {
        Assert.Empty(YouthRank.Rank(new[] { Pl("A", float.NaN, 0), Pl("B", 0f, 0) }));
    }

    [Fact]
    public void Apps_ReadAsFmWritesThem()
    {
        Assert.Equal(15f, YouthRank.Apps("12 (3)"));
        Assert.Equal(3f, YouthRank.Apps("3 (0)"));
        Assert.Equal(7f, YouthRank.Apps("7"));
        Assert.Equal(0f, YouthRank.Apps("0"));
        Assert.Equal(0f, YouthRank.Apps("-"));
        Assert.True(float.IsNaN(YouthRank.Apps("")));
        Assert.True(float.IsNaN(YouthRank.Apps(null)));
        Assert.True(float.IsNaN(YouthRank.Apps("Apps")));
    }

    [Fact]
    public void Rating_ReadAsFmWritesIt()
    {
        Assert.Equal(6.92, YouthRank.Rating("6.92"), 3);
        Assert.Equal(7.1, YouthRank.Rating("7,10"), 3);
        Assert.True(float.IsNaN(YouthRank.Rating("-")));
        Assert.True(float.IsNaN(YouthRank.Rating("")));
        Assert.True(float.IsNaN(YouthRank.Rating("0.00")));   // FM's rating of a player who has not played
    }

    [Fact]
    public void Tag_DropsTheClubsName()
    {
        Assert.Equal("U19s", YouthRank.Tag("Roda JC Kerkrade U19s", "Roda JC Kerkrade"));
        Assert.Equal("B", YouthRank.Tag("Roda JC Kerkrade B", "Roda JC Kerkrade"));
        Assert.Equal("Jong PSV", YouthRank.Tag("Jong PSV", "PSV"));
        Assert.Equal("Ajax U21", YouthRank.Tag("Ajax U21", ""));
        Assert.Equal("Ajax", YouthRank.Tag("Ajax", "Ajax"));   // never an empty tag
    }

    [Fact]
    public void Fit_OneColumnWhileItHoldsEveryone()
    {
        var f = YouthRank.Fit(1360f, 430f, 8);
        Assert.Equal(1, f.Cols); Assert.Equal(8, f.Per); Assert.Equal(8, f.Shown);
        Assert.Equal(YouthRank.RowMax, f.RowH);
    }

    [Fact]
    public void Fit_TwoEvenColumnsWhenWideAndLong()
    {
        // 430 tall: (430 - 28 title - 22 teams - 20 head - 6) / 26 = 13 rows at least
        var f = YouthRank.Fit(1360f, 430f, 40);
        Assert.Equal(2, f.Cols); Assert.Equal(13, f.Per); Assert.Equal(26, f.Shown);
        Assert.InRange(f.RowH, YouthRank.RowMin, YouthRank.RowMax);
        var g = YouthRank.Fit(1360f, 430f, 20);
        Assert.Equal(2, g.Cols); Assert.Equal(10, g.Per); Assert.Equal(20, g.Shown);
        Assert.True(g.RowH > YouthRank.RowMin);   // the rows take some of the room the fewer players leave
    }

    [Fact]
    public void Fit_NarrowBoxKeepsOneColumn()
    {
        var f = YouthRank.Fit(700f, 430f, 40);
        Assert.Equal(1, f.Cols); Assert.Equal(13, f.Per); Assert.Equal(13, f.Shown);
    }

    [Fact]
    public void Fit_RowsNeverOverflowTheBox()
    {
        for (float h = 120f; h <= 700f; h += 7f)
        for (int n = 1; n <= 60; n += 3)
        {
            var f = YouthRank.Fit(1360f, h, n);
            if (f.Cols == 0) continue;
            Assert.True(YouthRank.Used(f) <= h + 0.01f, $"h {h} n {n}: {YouthRank.Used(f)}");
            Assert.True(f.Per >= YouthRank.MinRows || f.Shown == n);
        }
    }

    [Fact]
    public void Fit_TooShortForThreeRows_ShowsNothing()
    {
        Assert.Equal(0, YouthRank.Fit(1360f, 120f, 30).Cols);
        Assert.True(YouthRank.MinHeight <= 160f);
        Assert.NotEqual(0, YouthRank.Fit(1360f, YouthRank.MinHeight, 30).Cols);
    }

    [Fact]
    public void TeamLine_ReadsAsAFact()
    {
        Assert.Equal("U19s: 34 players, average age 17.1, average rating 6.95",
                     YouthRank.TeamLine("U19s", 34, 17.06f, 6.951f));
        Assert.Equal("B: 36 players, average age 19.4", YouthRank.TeamLine("B", 36, 19.4f, float.NaN));
    }
}
