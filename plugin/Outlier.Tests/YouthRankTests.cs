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
        Assert.Equal("34 players \u00b7 avg age 17.1 \u00b7 avg rating 6.95", YouthRank.TeamFacts(34, 0, 17.06f, 6.951f));
        Assert.Equal("36 players \u00b7 avg age 19.4", YouthRank.TeamFacts(36, 0, 19.4f, float.NaN));
        Assert.Equal("1 player", YouthRank.TeamFacts(1, 0, float.NaN, float.NaN));
    }

    // 0.7.86 (0.7.85 run, L4): players out on loan. FM's names carry a link ("\x01<link>\x02<name>\x01") that names the
    // person; the loans list is the club's (first team too).
    private static string Link(string id, string name) => "\x01" + id + "\x02" + name + "\x01";

    private static YouthRank.P Linked(string id, string name, float rating = 7f, float apps = 5f, string team = "B", float age = 19f)
    {
        var p = Pl(name, rating, apps, team, age);
        p.Raw = Link(id, name);
        return p;
    }

    [Fact]
    public void TeamFacts_SaysHowManyAreOnLoan()
    {
        Assert.Equal("36 players \u00b7 9 on loan \u00b7 avg age 19.1 \u00b7 avg rating 6.76", YouthRank.TeamFacts(36, 9, 19.1f, 6.76f));
        Assert.Equal("1 player \u00b7 1 on loan", YouthRank.TeamFacts(1, 1, float.NaN, float.NaN));
    }

    [Fact]
    public void MarkLoans_SameLinkIsTheSamePerson()
    {
        var gee = Linked("AQAAAGVl", "Jack Gee");
        var other = Linked("AQAAAHh4", "Tom Bell");
        var youth = new List<YouthRank.P> { gee, other };
        var loans = new[] { new YouthRank.Loanee(Link("AQAAAGVl", "Jack Gee"), "Jack Gee", "SC Paderborn 07"),
                            new YouthRank.Loanee(Link("AQAAAHp6", "Ian Pike"), "Ian Pike", "Fortuna Sittard") };
        Assert.Equal((1, 0), YouthRank.MarkLoans(youth, loans));
        Assert.True(gee.Loan);
        Assert.Equal("SC Paderborn 07", gee.LoanClub);
        Assert.False(other.Loan);
        Assert.Equal("", other.LoanClub);
    }

    [Fact]
    public void MarkLoans_SameNameAnotherLink_NotOnLoanWhileAnyLinkMatches()
    {
        // a link matched, so links are read the same way in both lists: a namesake with another link is someone else
        var gee = Linked("AQAAAGVl", "Jack Gee");
        var namesake = Linked("AQAAAHh4", "Ian Pike");
        var youth = new List<YouthRank.P> { gee, namesake };
        var loans = new[] { new YouthRank.Loanee(Link("AQAAAGVl", "Jack Gee"), "Jack Gee", "SC Paderborn 07"),
                            new YouthRank.Loanee(Link("AQAAAHp6", "Ian Pike"), "Ian Pike", "Fortuna Sittard") };
        Assert.Equal((1, 0), YouthRank.MarkLoans(youth, loans));
        Assert.False(namesake.Loan);
    }

    [Fact]
    public void MarkLoans_ByName_OnlyWhenNoLinkMatched_AndTheNameIsUnique()
    {
        // the loans list gave plain names (no link to compare): the same name, where neither list has it twice
        var gee = Linked("AQAAAGVl", "Jack Gee");
        var twinA = Pl("Sam Lee", 7f, 5);
        var twinB = Pl("Sam Lee", 6f, 4);
        var youth = new List<YouthRank.P> { gee, twinA, twinB };
        var loans = new[] { new YouthRank.Loanee("Jack Gee", "Jack Gee", "SC Paderborn 07"),
                            new YouthRank.Loanee("Sam Lee", "Sam Lee", "VVV-Venlo") };
        Assert.Equal((0, 1), YouthRank.MarkLoans(youth, loans));
        Assert.True(gee.Loan);
        Assert.Equal("SC Paderborn 07", gee.LoanClub);
        Assert.False(twinA.Loan);
        Assert.False(twinB.Loan);
    }

    [Fact]
    public void MarkLoans_NamesakesWithOtherLinks_AreTwoPeople()
    {
        // review of 0.7.86: no youth player on loan, and a senior loanee shares a youth player's name. Both names carry
        // FM's link and the links differ: someone else, whether or not any link matched.
        var bell = Linked("AQAAAHh4", "Tom Bell");
        var youth = new List<YouthRank.P> { bell };
        var loans = new[] { new YouthRank.Loanee(Link("AQAAAHp6", "Tom Bell"), "Tom Bell", "Fortuna Sittard") };
        Assert.Equal((0, 0), YouthRank.MarkLoans(youth, loans));
        Assert.False(bell.Loan);
        Assert.Equal("", bell.LoanClub);
    }

    [Fact]
    public void MarkLoans_ByName_YouthPlainAndLoaneeLinked()
    {
        var gee = Pl("Jack Gee", 7.33f, 8);
        var youth = new List<YouthRank.P> { gee };
        var loans = new[] { new YouthRank.Loanee(Link("AQAAAGVl", "Jack Gee"), "Jack Gee", "SC Paderborn 07") };
        Assert.Equal((0, 1), YouthRank.MarkLoans(youth, loans));
        Assert.True(gee.Loan);
        Assert.Equal("SC Paderborn 07", gee.LoanClub);
    }

    [Fact]
    public void MarkLoans_ByName_NotWhenTheLoansListHasTheNameTwice()
    {
        var gee = Pl("Jack Gee", 7.33f, 8);
        var youth = new List<YouthRank.P> { gee };
        var loans = new[] { new YouthRank.Loanee("Jack Gee", "Jack Gee", "SC Paderborn 07"),
                            new YouthRank.Loanee("Jack Gee", "Jack Gee", "Fortuna Sittard") };
        Assert.Equal((0, 0), YouthRank.MarkLoans(youth, loans));
        Assert.False(gee.Loan);
    }

    [Fact]
    public void MarkLoans_TheLinkWrittenBeforeTheName_IsALink()
    {
        // FM's other way of carrying the link: its base64 straight before the name (Fm.Text reads both)
        string raw = "AQAAAGVlAAAA/wAAJack Gee";
        var gee = Pl("Jack Gee", 7.33f, 8);
        gee.Raw = raw;
        var other = Pl("Tom Bell", 6.9f, 6);
        other.Raw = "AQAAAHh4AAAA/wAATom Bell";
        var youth = new List<YouthRank.P> { gee, other };
        var loans = new[] { new YouthRank.Loanee(raw, "Jack Gee", "SC Paderborn 07"),
                            new YouthRank.Loanee("AQAAAHp6AAAA/wAATom Bell", "Tom Bell", "Fortuna Sittard") };
        Assert.Equal((1, 0), YouthRank.MarkLoans(youth, loans));
        Assert.True(gee.Loan);
        Assert.False(other.Loan);   // the same name with another link before it: someone else
    }

    [Fact]
    public void MarkLoans_EmptyEntries_DoNotThrow()
    {
        var gee = Linked("AQAAAGVl", "Jack Gee");
        var youth = new List<YouthRank.P> { null!, gee };
        var loans = new[] { default(YouthRank.Loanee), new YouthRank.Loanee(null!, null!, null!),
                            new YouthRank.Loanee(gee.Raw, "Jack Gee", null!) };
        Assert.Equal((1, 0), YouthRank.MarkLoans(youth, loans));
        Assert.True(gee.Loan);
        Assert.Equal("", gee.LoanClub);
        Assert.Equal("B \u2192 on loan", YouthRank.TeamCell(gee, "Roda JC Kerkrade"));
    }

    [Fact]
    public void Table_KeepsAPlayerOutOnLoanRanked()
    {
        // the table ranks every youth player's season, a loanee's at the loan club too (the team cell says where)
        var a = Pl("A", 7.0f, 5);
        var gee = Linked("AQAAAGVl", "Jack Gee", 7.33f, 8);
        var b = Pl("B", 6.8f, 6);
        var c = Pl("C", 6.5f, 4);
        YouthRank.MarkLoans(new List<YouthRank.P> { a, gee, b, c },
                            new[] { new YouthRank.Loanee(gee.Raw, "Jack Gee", "SC Paderborn 07") });
        var lines = YouthRank.Table(new[] { a, gee, b, c });
        Assert.Same(gee, lines[0].P);
        Assert.Equal(1, lines[0].Place);
        Assert.True(lines[0].P.Loan);
    }

    [Fact]
    public void MarkLoans_ReadAgain_ClearsAnEndedLoan()
    {
        var gee = Linked("AQAAAGVl", "Jack Gee");
        var youth = new List<YouthRank.P> { gee };
        YouthRank.MarkLoans(youth, new[] { new YouthRank.Loanee(gee.Raw, "Jack Gee", "SC Paderborn 07") });
        Assert.True(gee.Loan);
        Assert.Equal((0, 0), YouthRank.MarkLoans(youth, new YouthRank.Loanee[0]));
        Assert.False(gee.Loan);
        Assert.Equal("", gee.LoanClub);
    }

    [Fact]
    public void TeamCell_NamesTheLoanClub()
    {
        var gee = Linked("AQAAAGVl", "Jack Gee", team: "Roda JC Kerkrade U19s");
        Assert.Equal("U19s", YouthRank.TeamCell(gee, "Roda JC Kerkrade"));
        gee.Loan = true; gee.LoanClub = "SC Paderborn 07";
        Assert.Equal("U19s \u2192 SC Paderborn 07", YouthRank.TeamCell(gee, "Roda JC Kerkrade"));
        gee.LoanClub = "";
        Assert.Equal("U19s \u2192 on loan", YouthRank.TeamCell(gee, "Roda JC Kerkrade"));
    }

    [Fact]
    public void TeamSums_RatingOnlyOfThoseWhoPlayedForTheClub()
    {
        var a = Pl("A", 7.0f, 5, age: 18f);
        var b = Pl("B", 6.0f, 4, age: 20f);
        var loanee = Pl("L", 8.0f, 9, age: 19f);
        loanee.Loan = true;
        var none = Pl("N", float.NaN, 0, age: float.NaN);
        var (age, rating, onLoan) = YouthRank.TeamSums(new[] { a, b, loanee, none });
        Assert.Equal(19.0, (double)age, 3);
        Assert.Equal(6.5, (double)rating, 3);
        Assert.Equal(1, onLoan);
        var (_, r2, l2) = YouthRank.TeamSums(new[] { loanee });
        Assert.True(float.IsNaN(r2));
        Assert.Equal(1, l2);
    }

    [Fact]
    public void TeamSums_ALoaneeWithNoAgeIsStillCountedOnLoan()
    {
        var a = Pl("A", 7.0f, 5, age: 18f);
        var loanee = Pl("L", 8.0f, 9, age: float.NaN);
        loanee.Loan = true;
        var (age, rating, onLoan) = YouthRank.TeamSums(new[] { a, loanee, null! });
        Assert.Equal(18.0, (double)age, 3);
        Assert.Equal(7.0, (double)rating, 3);
        Assert.Equal(1, onLoan);
    }

    // 0.7.87 (0.7.86 run, Y1; 16:9 check, S3): the name and team cells take the width their longest texts need, and two
    // columns only where each holds a row at those widths.
    [Fact]
    public void RowNeed_AddsThePaddingGapsAndFigures()
    {
        // 6 + 6 padding, 5 gaps of 10, # 28, Age 36, Apps 52, Av Rat 56 = 234, then the two text cells
        Assert.Equal(234f + 150f + 80f, YouthRank.RowNeed(150f, 80f));
        Assert.Equal(234f + 161f + 190f, YouthRank.RowNeed(161f, 190f));
    }

    [Fact]
    public void Fit_Measured_TwoColumnsAt219_OneAt169()
    {
        // 21:9 (0.7.86 run: 437 x 1,360 under FM's list, 70 players): columns of (1,360 - 26 - 24) / 2 = 655 hold a row of
        // 234 + 161 + 190 = 585, so two columns, with the measured widths
        var f = YouthRank.Fit(1360f, 437f, 70, 161f, 190f);
        Assert.Equal(2, f.Cols); Assert.Equal(13, f.Per); Assert.Equal(26, f.Shown);
        Assert.Equal(161f, f.NameW); Assert.Equal(190f, f.TeamW);
        // 16:9 (16:9 check: 436 x 950): columns of 450 can't hold 585, so one column of 13 (none cut)
        var g = YouthRank.Fit(950f, 436f, 70, 161f, 190f);
        Assert.Equal(1, g.Cols); Assert.Equal(13, g.Per); Assert.Equal(13, g.Shown);
        Assert.True(950f - 26f >= YouthRank.RowNeed(g.NameW, g.TeamW));
        // the same box with short texts keeps two columns of 420 (the 0.7.86 rule stands as the least)
        Assert.Equal(2, YouthRank.Fit(950f, 436f, 70, 60f, 40f).Cols);
    }

    [Fact]
    public void Fit_Measured_TwoColumnsExactlyFromTheRowsNeed()
    {
        float need = YouthRank.RowNeed(200f, 220f);   // 654: over ColMinW, so it decides
        float box = 2f * need + YouthRank.ColGap + 2f * (YouthRank.Border + YouthRank.PadH);
        Assert.Equal(2, YouthRank.Fit(box, 430f, 40, 200f, 220f).Cols);
        Assert.Equal(1, YouthRank.Fit(box - 0.5f, 430f, 40, 200f, 220f).Cols);
        // under ColMinW, ColMinW decides (as before 0.7.87)
        Assert.Equal(2, YouthRank.Fit(890f, 430f, 40, 60f, 40f).Cols);
        Assert.Equal(1, YouthRank.Fit(889f, 430f, 40, 60f, 40f).Cols);
    }

    [Fact]
    public void Fit_NotMeasured_TheUsualWidthsAndRule()
    {
        var f = YouthRank.Fit(1360f, 430f, 40);
        Assert.Equal(YouthRank.CellBasis[1], f.NameW); Assert.Equal(YouthRank.CellBasis[2], f.TeamW);
        Assert.Equal(2, f.Cols);
        // one width missing counts as not measured
        var g = YouthRank.Fit(950f, 430f, 40, float.NaN, 190f);
        Assert.Equal(YouthRank.CellBasis[1], g.NameW); Assert.Equal(YouthRank.CellBasis[2], g.TeamW);
        Assert.Equal(2, g.Cols);
        Assert.Equal(0, YouthRank.Fit(1360f, 120f, 40, 161f, 190f).Cols);   // too short: nothing, measured or not
    }

    [Fact]
    public void Fit_Measured_RowsNeverOverflowTheBox()
    {
        for (float w = 600f; w <= 1500f; w += 37f)
        for (float h = 120f; h <= 700f; h += 23f)
        for (int n = 1; n <= 60; n += 7)
        {
            var f = YouthRank.Fit(w, h, n, 161f, 190f);
            if (f.Cols == 0) continue;
            Assert.True(YouthRank.Used(f) <= h + 0.01f, $"w {w} h {h} n {n}: {YouthRank.Used(f)}");
            if (f.Cols == 2) Assert.True((w - 26f - YouthRank.ColGap) / 2f >= YouthRank.RowNeed(161f, 190f) - 0.01f, $"w {w}");
        }
    }

    [Fact]
    public void MostShown_TwoColumnsOfTheRowsThatFit()
    {
        // 437 tall: (437 - 96) / 26 = 13 rows; two columns of them: 26
        Assert.Equal(26, YouthRank.MostShown(437f, 70));
        Assert.Equal(20, YouthRank.MostShown(437f, 20));
        Assert.Equal(0, YouthRank.MostShown(120f, 70));
        Assert.Equal(0, YouthRank.MostShown(437f, 0));
        // never fewer than Fit shows
        for (float h = 170f; h <= 700f; h += 11f)
        for (int n = 1; n <= 60; n += 5)
            Assert.True(YouthRank.MostShown(h, n) >= YouthRank.Fit(1360f, h, n).Shown);
    }

    [Fact]
    public void Longest_TheLongestTextsOfTheFirstLines_EachOnce()
    {
        var lines = YouthRank.Table(new[]
        {
            Pl("Al", 7.4f, 5), Pl("Bartholomew Smith", 7.3f, 5), Pl("Cy", 7.2f, 5), Pl("Dominic Calvert-Lewin", 7.1f, 5),
            Pl("Ed", 7.0f, 5), Pl("Fernando Llorente Torres", 6.0f, 5),
        });
        // the first five lines: the longest four, longest first (equal lengths by text)
        Assert.Equal(new[] { "Dominic Calvert-Lewin", "Bartholomew Smith", "Al", "Cy" }, YouthRank.Longest(lines, 5, p => p.Name).ToArray());
        Assert.Equal(new[] { "Fernando Llorente Torres", "Dominic Calvert-Lewin" }, YouthRank.Longest(lines, 99, p => p.Name, 2).ToArray());
        // each text once (team cells repeat), empty texts left out
        Assert.Equal(new[] { "B" }, YouthRank.Longest(lines, 6, p => p.Team).ToArray());
        Assert.Empty(YouthRank.Longest(lines, 6, p => ""));
        Assert.Empty(YouthRank.Longest(null, 6, p => p.Name));
    }

    [Fact]
    public void Longest_LoanClubsAreTheTeamCellsText()
    {
        var a = Pl("A", 7.3f, 8); a.Loan = true; a.LoanClub = "Fortuna Düsseldorf";
        var b = Pl("B", 7.0f, 8, team: "Club U19s"); b.Loan = true; b.LoanClub = "SC Paderborn 07";
        var lines = YouthRank.Table(new[] { a, b, Pl("C", 6.9f, 8) });
        Assert.Equal(new[] { "B \u2192 Fortuna Düsseldorf", "U19s \u2192 SC Paderborn 07", "B" },
                     YouthRank.Longest(lines, 3, p => YouthRank.TeamCell(p, "Club")).ToArray());
    }

    // 0.7.87 (Y2): Warm runs it at FM's start screen; it must run cleanly and give the same answer each time.
    [Fact]
    public void Exercise_RunsAndIsRepeatable()
    {
        int a = YouthRank.Exercise();
        Assert.True(a > 0);
        Assert.Equal(a, YouthRank.Exercise());
    }
}
