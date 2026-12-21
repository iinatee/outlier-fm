using System;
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
        // two columns from a box of 2 x 464 + 24 inside its border and padding (2 x 13): 420, and 44 for the pictures (0.10.8)
        Assert.Equal(2, YouthRank.Fit(978f, 430f, 40).Cols);
        Assert.Equal(1, YouthRank.Fit(977f, 430f, 40).Cols);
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
        // 234 + 161 + 190 = 585, and of 629 with the picture and icon before the name (0.10.8), so two columns
        Assert.Equal(2, YouthRank.Fit(1360f, 437f, 70, 161f + YouthRank.NameRoom, 190f).Cols);
        var f = YouthRank.Fit(1360f, 437f, 70, 161f, 190f);
        Assert.Equal(2, f.Cols); Assert.Equal(13, f.Per); Assert.Equal(26, f.Shown);
        Assert.Equal(161f, f.NameW); Assert.Equal(190f, f.TeamW);
        // 16:9 (16:9 check: 436 x 950): columns of 450 can't hold 585, so one column of 13 (none cut)
        var g = YouthRank.Fit(950f, 436f, 70, 161f, 190f);
        Assert.Equal(1, g.Cols); Assert.Equal(13, g.Per); Assert.Equal(13, g.Shown);
        Assert.True(950f - 26f >= YouthRank.RowNeed(g.NameW, g.TeamW));
        // a wider box with short texts has two columns of the least width
        Assert.Equal(2, YouthRank.Fit(980f, 436f, 70, 60f, 40f).Cols);
    }

    [Fact]
    public void Fit_Measured_TwoColumnsExactlyFromTheRowsNeed()
    {
        float need = YouthRank.RowNeed(200f, 220f);   // 654: over ColMinW, so it decides
        float box = 2f * need + YouthRank.ColGap + 2f * (YouthRank.Border + YouthRank.PadH);
        Assert.Equal(2, YouthRank.Fit(box, 430f, 40, 200f, 220f).Cols);
        Assert.Equal(1, YouthRank.Fit(box - 0.5f, 430f, 40, 200f, 220f).Cols);
        // under ColMinW, ColMinW decides (as before 0.7.87)
        Assert.Equal(2, YouthRank.Fit(978f, 430f, 40, 60f, 40f).Cols);
        Assert.Equal(1, YouthRank.Fit(977f, 430f, 40, 60f, 40f).Cols);
    }

    [Fact]
    public void Fit_NotMeasured_TheUsualWidthsAndRule()
    {
        var f = YouthRank.Fit(1360f, 430f, 40);
        Assert.Equal(YouthRank.CellBasis[1], f.NameW); Assert.Equal(YouthRank.CellBasis[2], f.TeamW);
        Assert.Equal(2, f.Cols);
        // one width missing counts as not measured
        var g = YouthRank.Fit(980f, 430f, 40, float.NaN, 190f);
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
    public void Texts_EveryTextOfTheFirstLines_LongestFirst_EachOnce()
    {
        var lines = YouthRank.Table(new[]
        {
            Pl("Al", 7.4f, 5), Pl("Bartholomew Smith", 7.3f, 5), Pl("Cy", 7.2f, 5), Pl("Dominic Calvert-Lewin", 7.1f, 5),
            Pl("Ed", 7.0f, 5), Pl("Fernando Llorente Torres", 6.0f, 5),
        });
        // the first five lines: all of them, longest first (equal lengths by text); the sixth is not among them
        Assert.Equal(new[] { "Dominic Calvert-Lewin", "Bartholomew Smith", "Al", "Cy", "Ed" }, YouthRank.Texts(lines, 5, p => p.Name).ToArray());
        Assert.Equal(new[] { "Fernando Llorente Torres", "Dominic Calvert-Lewin", "Bartholomew Smith", "Al", "Cy", "Ed" },
                     YouthRank.Texts(lines, 99, p => p.Name).ToArray());
        // each text once (team cells repeat), empty texts left out
        Assert.Equal(new[] { "B" }, YouthRank.Texts(lines, 6, p => p.Team).ToArray());
        Assert.Empty(YouthRank.Texts(lines, 6, p => ""));
        Assert.Empty(YouthRank.Texts(lines, 0, p => p.Name));
        Assert.Empty(YouthRank.Texts(null, 6, p => p.Name));
    }

    [Fact]
    public void Texts_LoanClubsAreTheTeamCellsText()
    {
        var a = Pl("A", 7.3f, 8); a.Loan = true; a.LoanClub = "Fortuna Düsseldorf";
        var b = Pl("B", 7.0f, 8, team: "Club U19s"); b.Loan = true; b.LoanClub = "SC Paderborn 07";
        var lines = YouthRank.Table(new[] { a, b, Pl("C", 6.9f, 8) });
        Assert.Equal(new[] { "B \u2192 Fortuna Düsseldorf", "U19s \u2192 SC Paderborn 07", "B" },
                     YouthRank.Texts(lines, 3, p => YouthRank.TeamCell(p, "Club")).ToArray());
    }

    // 0.7.87 (code review): the youth box's text measuring (TextMeasure), with made-up measures.
    private static readonly Func<bool> Always = () => true, Never = () => false;

    private static Func<int, string, float> Rec(List<(int, string)> calls, Func<int, string, float> w) => (k, t) =>
    {
        calls.Add((k, t));
        return w(k, t);
    };

    [Fact]
    public void TextMeasure_NamesTwice_TeamCellsOnce_TheWidestOfEach()
    {
        var calls = new List<(int, string)>();
        var m = new TextMeasure();
        m.Start(1, 26, new[] { "Dominic Calvert-Lewin", "Al" }, new[] { "B \u2192 SC Paderborn 07", "B" }, 0f);
        Assert.True(m.Pending);
        Assert.False(m.Done);
        // FM's name style (kind 0) a little narrower than a plain label (kind 1) here: the wider counts
        int went = m.Step(Rec(calls, (k, t) => t.Length * (k == 0 ? 6f : k == 1 ? 6.5f : 6.2f)), Always);
        Assert.Equal(4, went);
        Assert.True(m.Done);
        Assert.False(m.Pending);
        Assert.Equal(new[] { (0, "Dominic Calvert-Lewin"), (1, "Dominic Calvert-Lewin"), (0, "Al"), (1, "Al"), (2, "B \u2192 SC Paderborn 07"), (2, "B") },
                     calls.ToArray());
        Assert.Equal(21 * 6f, m.NameS);
        Assert.Equal(21 * 6.5f, m.NameL);
        Assert.Equal(21 * 6.5f, m.NameW);
        Assert.Equal("Dominic Calvert-Lewin", m.NameText);
        const string loan = "B \u2192 SC Paderborn 07";
        Assert.Equal(loan.Length * 6.2f, m.Team);
        Assert.Equal("B \u2192 SC Paderborn 07", m.TeamText);
        // a little over the measure, whole units
        var (nw, tw) = m.Widths();
        Assert.Equal((float)Math.Ceiling(21 * 6.5f * 1.03f + 2f), nw);
        Assert.Equal((float)Math.Ceiling(loan.Length * 6.2f * 1.03f + 2f), tw);
        Assert.True(nw >= m.NameW + 2f && tw >= m.Team + 2f);
        Assert.Equal(0, m.Step(Rec(calls, (k, t) => 1f), Always));   // done: nothing more measured
    }

    [Fact]
    public void TextMeasure_EachTextMeasuredOnceASession()
    {
        var calls = new List<(int, string)>();
        var m = new TextMeasure();
        var w = Rec(calls, (k, t) => t.Length * 7f);
        m.Start(1, 26, new[] { "Ann", "Bo" }, new[] { "B" }, 0f);
        m.Step(w, Always);
        Assert.Equal(5, calls.Count);
        // a new read (or other lines): only the new texts are measured; the kept ones still count for the widest
        m.Start(2, 26, new[] { "Carla", "Ann" }, new[] { "B", "U19s" }, 5f);
        Assert.False(m.Done);
        m.Step(w, Always);
        Assert.True(m.Done);
        Assert.Equal(new[] { (0, "Carla"), (1, "Carla"), (2, "U19s") }, calls.Skip(5).ToArray());
        Assert.Equal(35f, m.NameW);
        Assert.Equal(28f, m.Team);
        // the same texts again, after the box went (Stop): nothing measured, done at once
        m.Stop();
        Assert.False(m.Pending);
        m.Start(2, 26, new[] { "Carla", "Ann" }, new[] { "B", "U19s" }, 9f);
        m.Step(w, Always);
        Assert.True(m.Done);
        Assert.Equal(8, calls.Count);
    }

    [Fact]
    public void TextMeasure_WaitsForTheLabels()
    {
        var m = new TextMeasure();
        m.Start(1, 26, new[] { "Ann" }, new[] { "B" }, 0f);
        Assert.Equal(0, m.Step((k, t) => TextMeasure.NotReady, Always));
        Assert.False(m.Done);
        Assert.Equal(0, m.At);
        // ready for names, not yet for team cells: the names are kept, the team cell waits
        Assert.Equal(1, m.Step((k, t) => k == 2 ? TextMeasure.NotReady : 30f, Always));
        Assert.False(m.Done);
        Assert.Equal(1, m.At);
        Assert.Equal(1, m.Step((k, t) => 12f, Always));
        Assert.True(m.Done);
        Assert.Equal((33f, 15f), m.Widths());   // ceil(30 x 1.03 + 2) and ceil(12 x 1.03 + 2)
    }

    [Fact]
    public void TextMeasure_ATextMeasuredAsNothingIsTriedAgain()
    {
        var calls = new List<(int, string)>();
        var m = new TextMeasure();
        m.Start(1, 26, new[] { "Ann", "Bo" }, new[] { "B" }, 0f);
        bool broken = true;
        var w = Rec(calls, (k, t) => t == "Bo" && k == 1 && broken ? float.NaN : t.Length * 7f);
        Assert.Equal(3, m.Step(w, Always));
        Assert.False(m.Done);   // one width missing: never the widest of the rest
        Assert.Equal(1, m.Bad);
        Assert.True(m.Pending);
        broken = false;
        m.Step(w, Always);   // a new pass: only the one that failed is measured again
        Assert.True(m.Done);
        Assert.Equal(0, m.Bad);
        Assert.Equal(new[] { (0, "Ann"), (1, "Ann"), (0, "Bo"), (1, "Bo"), (2, "B"), (1, "Bo") }, calls.ToArray());
        Assert.Equal(21f, m.NameW);
        // NaN, infinity, zero and less are all nothing
        foreach (var bad in new[] { float.NaN, float.PositiveInfinity, 0f, -3f })
        {
            var n = new TextMeasure();
            n.Start(1, 26, new[] { "Zed" }, new[] { "Q" }, 0f);
            n.Step((k, t) => bad, Always);
            Assert.False(n.Done);
            Assert.Equal(2, n.Bad);
        }
    }

    [Fact]
    public void TextMeasure_AFewAFrame_OneAtLeast()
    {
        var m = new TextMeasure();
        m.Start(1, 26, new[] { "A", "B", "C" }, new[] { "T" }, 0f);
        int frames = 0;
        while (!m.Done && frames < 10) { Assert.Equal(1, m.Step((k, t) => 9f, Never)); frames++; }
        Assert.Equal(4, frames);
        int calls = 0;
        var n = new TextMeasure();
        n.Start(1, 26, new[] { "A", "B", "C" }, new[] { "T" }, 0f);
        Assert.Equal(2, n.Step((k, t) => 9f, () => ++calls < 2));
    }

    [Fact]
    public void TextMeasure_TheWaitEndsAfterWaitSecondsOfLooks_ABreakStartsItAgain()
    {
        var m = new TextMeasure();
        m.Start(1, 26, new[] { "A" }, new[] { "T" }, 10f);
        Assert.False(m.Look(10f));
        Assert.False(m.Look(10.25f));
        Assert.False(m.Look(10.5f));
        Assert.False(m.Look(10.75f));
        Assert.True(m.Look(11f));
        // looks broken off for longer than Gap (a read, the panel away): the wait starts again from the next look
        var n = new TextMeasure();
        n.Start(1, 26, new[] { "A" }, new[] { "T" }, 0f);
        Assert.False(n.Look(0.25f));
        Assert.Equal(0.25f, n.LastLook);   // Youth measures only while looks wait (within Gap of the last)
        Assert.False(n.Look(5f));
        Assert.False(n.Look(5.25f));
        Assert.False(n.Look(5.5f));
        Assert.False(n.Look(5.75f));
        Assert.True(n.Look(6f));
        // a look every 0.25 s (the panel's pace) is no break; looks 0.75 s apart are
        var g = new TextMeasure();
        g.Start(1, 26, new[] { "A" }, new[] { "T" }, 0f);
        Assert.False(g.Look(0.75f));
        Assert.False(g.Look(1.5f));
        Assert.False(g.Look(2.25f));
        // the labels made again: the wait starts again then
        var r = new TextMeasure();
        r.Start(1, 26, new[] { "A" }, new[] { "T" }, 0f);
        Assert.False(r.Look(0.5f));
        r.Restart(0.75f);
        Assert.False(r.Look(1f));
        Assert.False(r.Look(1.5f));
        Assert.True(r.Look(1.75f));
        // a look held (a read asking FM): the wait starts again from it, so a read never uses the wait up
        var h = new TextMeasure();
        h.Start(1, 26, new[] { "A" }, new[] { "T" }, 0f);
        Assert.False(h.Look(0.25f));
        for (float t = 0.5f; t <= 3f; t += 0.25f) Assert.False(h.Look(t, hold: true));
        Assert.Equal(3f, h.LastLook);
        Assert.False(h.Look(3.25f));
        Assert.False(h.Look(3.75f));
        Assert.True(h.Look(4f));
        // no measuring under way: Restart changes nothing
        var s = new TextMeasure();
        s.Restart(3f);
        Assert.False(s.Pending);
    }

    [Fact]
    public void TextMeasure_NoTexts_DoneAtOnce_UsualWidths()
    {
        var m = new TextMeasure();
        m.Start(1, 26, Array.Empty<string>(), null, 0f);
        Assert.True(m.Done);
        Assert.True(float.IsNaN(m.Widths().Name) && float.IsNaN(m.Widths().Team));
        // names only (no team cell text): the usual widths too, never a team cell of nothing
        var n = new TextMeasure();
        n.Start(1, 26, new[] { "Ann" }, Array.Empty<string>(), 0f);
        n.Step((k, t) => 20f, Always);
        Assert.True(n.Done);
        Assert.True(float.IsNaN(n.Widths().Name));
        Assert.False(new TextMeasure().Pending);
        Assert.False(new TextMeasure().Done);
    }

    [Fact]
    public void TextMeasure_KeepsAtMostKeptMaxWidthsAKind()
    {
        var m = new TextMeasure();
        var names = Enumerable.Range(0, TextMeasure.KeptMax + 40).Select(i => "Name " + i).ToArray();
        m.Start(1, names.Length, names, new[] { "B" }, 0f);
        m.Step((k, t) => t.Length * 7f, Always);
        Assert.True(m.Done);
        Assert.Equal("Name 100".Length * 7f, m.NameW);   // the longest are "Name 100" to "Name 551"
        Assert.Equal("Name 100", m.NameText);
        // more texts than a kind keeps: the kept widths were let go part way, so the same texts again are measured again
        // (none would be, were they all kept); the box's lines are a few dozen texts, far under the bound
        int again = 0;
        m.Start(2, names.Length, names, new[] { "B" }, 1f);
        m.Step((k, t) => { again++; return t.Length * 7f; }, Always);
        Assert.True(m.Done);
        Assert.True(again > 0);
        Assert.Equal("Name 100".Length * 7f, m.NameW);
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
