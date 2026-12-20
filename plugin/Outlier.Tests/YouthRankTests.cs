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
        Assert.Equal("Youth team", YouthRank.Tag("", "Ajax"));
        Assert.Equal("Youth team", YouthRank.Tag(null, "Ajax"));
    }

    [Fact]
    public void EqualShownRatings_RankedOnTheShownValue_MoreGamesFirst()
    {
        // 7.504 and 7.496 both show as 7.50: the one with more games comes first
        var all = new[] { Pl("A", 7.504f, 4), Pl("B", 7.496f, 9), Pl("C", 7.2f, 5), Pl("D", 7.1f, 3) };
        Assert.Equal(new[] { "B", "A", "C", "D" }, Names(YouthRank.Rank(all)));
    }

    [Fact]
    public void Table_PlacesFollowTheRatingAsShown()
    {
        // second review: 7.015f shows as "7.02" (the float's own digits), so it ties with 7.02 and the one with more
        // games comes first; a 7.01 with more games stays below both
        var all = new[] { Pl("A", 7.015f, 4), Pl("B", 7.02f, 5), Pl("C", 7.01f, 9), Pl("D", 6.5f, 3) };
        var t = YouthRank.Table(all);
        Assert.Equal(new[] { "B", "A", "C", "D" }, t.Select(l => l.P.Name).ToArray());
        Assert.Equal(new[] { 1, 1, 3, 4 }, t.Select(l => l.Place).ToArray());
        Assert.Equal("7.02", YouthRank.RatingText(7.015f));
        Assert.Equal("-", YouthRank.RatingText(float.NaN));
        Assert.Equal("-", YouthRank.RatingText(0f));
    }

    [Fact]
    public void Table_EqualRatingsSharePlaces()
    {
        var all = new[] { Pl("A", 7.5f, 8), Pl("B", 7.5f, 5), Pl("C", 7.2f, 6), Pl("D", 7.2f, 3), Pl("E", 6.9f, 4) };
        var t = YouthRank.Table(all);
        Assert.Equal(new[] { "A", "B", "C", "D", "E" }, t.Select(l => l.P.Name).ToArray());
        Assert.Equal(new[] { 1, 1, 3, 3, 5 }, t.Select(l => l.Place).ToArray());
    }

    [Fact]
    public void Table_UnrankedFollowGreyed_MostGamesFirst()
    {
        // four with 3+ games: the minimum is 3, so A (2 games) and the rest follow unranked
        var all = new[] { Pl("R1", 7.0f, 5), Pl("R2", 6.8f, 4), Pl("R3", 7.2f, 3), Pl("R4", 6.5f, 6),
                          Pl("A", 7.9f, 2), Pl("Nil", float.NaN, 0), Pl("Bench", 0f, 0), Pl("One", 6.1f, 1), Pl("Unknown", float.NaN, float.NaN),
                          Pl("", 7.0f, 9) };
        var t = YouthRank.Table(all);
        Assert.Equal(new[] { "R3", "R1", "R2", "R4", "A", "One", "Bench", "Nil", "Unknown" }, t.Select(l => l.P.Name).ToArray());
        Assert.Equal(new[] { 1, 2, 3, 4, 0, 0, 0, 0, 0 }, t.Select(l => l.Place).ToArray());
    }

    [Fact]
    public void Table_NoGamesYet_EveryoneUnrankedByName()
    {
        var t = YouthRank.Table(new[] { Pl("Cas", float.NaN, 0), Pl("Ali", float.NaN, 0), Pl("Bo", 0f, 0) });
        Assert.Equal(new[] { "Ali", "Bo", "Cas" }, t.Select(l => l.P.Name).ToArray());
        Assert.All(t, l => Assert.Equal(0, l.Place));
    }

    [Fact]
    public void Fit_TwoColumnsOnAWideBox_EvenForAFew()
    {
        // 430 tall: (430 - 96) / 26 = 12 rows at least; 8 players in two columns of 4 (never one column 1,334 wide)
        var f = YouthRank.Fit(1360f, 430f, 8);
        Assert.Equal(2, f.Cols); Assert.Equal(4, f.Per); Assert.Equal(8, f.Shown);
        Assert.Equal(YouthRank.RowMax, f.RowH);
        Assert.True(YouthRank.Used(f) < 430f);   // the box is as tall as its rows
        var one = YouthRank.Fit(1360f, 430f, 1);
        Assert.Equal(1, one.Cols); Assert.Equal(1, one.Per);
    }

    [Fact]
    public void Fit_TwoEvenColumnsWhenWideAndLong()
    {
        var f = YouthRank.Fit(1360f, 430f, 40);
        Assert.Equal(2, f.Cols); Assert.Equal(12, f.Per); Assert.Equal(24, f.Shown);
        Assert.InRange(f.RowH, YouthRank.RowMin, YouthRank.RowMax);
        var g = YouthRank.Fit(1360f, 430f, 20);
        Assert.Equal(2, g.Cols); Assert.Equal(10, g.Per); Assert.Equal(20, g.Shown);
        Assert.True(g.RowH > YouthRank.RowMin);   // the rows take some of the room the fewer players leave
    }

    [Fact]
    public void Fit_NarrowBoxKeepsOneColumn()
    {
        var f = YouthRank.Fit(700f, 430f, 40);
        Assert.Equal(1, f.Cols); Assert.Equal(12, f.Per); Assert.Equal(12, f.Shown);
        // two columns from a box of 2 x 420 + 24 inside its border and padding (2 x 13)
        Assert.Equal(2, YouthRank.Fit(890f, 430f, 40).Cols);
        Assert.Equal(1, YouthRank.Fit(889f, 430f, 40).Cols);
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
    public void Fit_TooShortForThreeRows_ShowsNothing_AndFitsAgrees()
    {
        Assert.Equal(96f, YouthRank.Fixed);
        Assert.Equal(YouthRank.Fixed + 3 * YouthRank.RowMin, YouthRank.MinHeight);
        Assert.Equal(0, YouthRank.Fit(1360f, 120f, 30).Cols);
        Assert.NotEqual(0, YouthRank.Fit(1360f, YouthRank.MinHeight, 30).Cols);
        Assert.Equal(0, YouthRank.Fit(1360f, YouthRank.MinHeight - 0.5f, 30).Cols);
        for (float h = 100f; h <= 300f; h += 0.25f)
            Assert.Equal(YouthRank.Fits(h), YouthRank.Fit(1360f, h, 30).Cols > 0);
    }

    [Fact]
    public void TeamFacts_ReadAsAFact()
    {
        Assert.Equal("34 players \u00b7 avg age 17.1 \u00b7 avg rating 6.95", YouthRank.TeamFacts(34, 17.06f, 6.951f));
        Assert.Equal("36 players \u00b7 avg age 19.4", YouthRank.TeamFacts(36, 19.4f, float.NaN));
        Assert.Equal("1 player", YouthRank.TeamFacts(1, float.NaN, float.NaN));
    }
}
