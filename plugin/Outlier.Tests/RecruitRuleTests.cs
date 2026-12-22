using System;
using System.Linq;
using Outlier;
using Xunit;

// The rules of the recruitment pages (RecruitRule, Posn, PlanBook) on made-up clubs (tools/club-preview/Recruits.cs)
public class RecruitRuleTests
{
    [Theory]
    [InlineData("D/WB (L)", 8 | 64)] [InlineData("DM, M (RL)", 128 | 256 | 512)] [InlineData("AM (C), ST (C)", 8192 | 16384)] [InlineData("M/AM (RC)", 256 | 1024 | 2048 | 8192)]
    [InlineData("GK", 1)] [InlineData("DC", 16)] [InlineData("WBL", 64)] [InlineData("ST", 16384)] [InlineData("AMC", 8192)] [InlineData("DM", 128)] [InlineData("", 0)] [InlineData("Torwart", 0)]
    public void FmsWordsForPositionsAreRead(string words, int mask) => Assert.Equal(mask, Posn.Parse(words));

    [Fact]
    public void TheBestPositionComesFirst() { Assert.Equal(8192, Posn.First("AM (C), ST (C)")); Assert.Equal(128, Posn.First("DM, M (C)")); Assert.Equal(0, Posn.First(null)); }

    [Fact]
    public void EveryPositionFindsItsPlaceInATacticWithoutIt()
    {
        var f = Recruits.Full();
        string At(int mask) => Posn.Nearest(f.Needs, mask)?.At.Key;
        Assert.Equal("WBR", At(4)); Assert.Equal("WBR", At(256)); Assert.Equal("AMC", At(2048)); Assert.Equal("GK", At(1)); Assert.Equal("DM", At(1024));
        f.Needs.RemoveAll(n => n.At.Key == "GK");
        Assert.Null(At(1));                                // never an outfield place for a goalkeeper
    }

    [Fact]
    public void TheWeakestPlaceComesFirstAndSaysWhy()
    {
        var f = Recruits.Full();
        Assert.Equal(7, f.Needs.Count);
        Assert.Contains("weakest", f.Needs.First(n => n.At.Key is "DM").Why);
        Assert.True(f.Needs.FindIndex(n => n.At.Key == "AMC") > f.Needs.FindIndex(n => n.At.Key == "DM"));
        Assert.Contains("injured", f.Of("WBL").Why);
        Assert.All(f.Needs, n => Assert.NotEqual("", n.Why));
        Assert.True(f.Needs[0].State >= f.Needs[^1].State);
    }

    [Fact]
    public void NobodyIsLostAndNobodyOfOursIsATarget()
    {
        var f = Recruits.Full();
        Assert.Equal(f.Own.Count, f.Needs.Sum(n => n.Own.Count));
        Assert.Equal(f.Found.Count, f.Needs.Sum(n => n.Targets.Count));
        var own = f.Own[4]; var again = new Prospect { Id = own.Id, By = By.Data }; again.P.Name = own.P.Name;
        Assert.Null(RecruitRule.Join(f, again));
    }

    [Fact]
    public void AplayerFoundTwiceIsOneRow()
    {
        var f = Recruits.Full(); int n = f.Found.Count; var was = f.Found[0];
        var p = new Prospect { Id = was.Id, By = By.Scouts, Grade = "A", Now = new DealRule.Stars(6, 6), Could = new DealRule.Stars(8, 8), Days = 2 }; p.P.Name = was.P.Name;
        Assert.Same(was, RecruitRule.Join(f, p));
        Assert.Equal(n, f.Found.Count); Assert.Equal(By.Data | By.Scouts, was.By); Assert.Equal("A", was.Grade); Assert.True(was.Now.Known); Assert.Equal(76, was.Score);
        Assert.Equal("Scouts +1", RecruitRule.Source(was.By).Text);
    }

    [Fact]
    public void TheDataPutsForwardAFewAtMost()
    {
        var f = Recruits.Full();
        for (int i = 0; i < 20; i++) { var p = new Prospect { Id = "l:x" + i, By = By.Data, Mask = 128, Score = 60 + i }; p.P.Name = "Someone " + i; f.Found.Add(p); }
        RecruitRule.Share(f);
        Assert.Equal(RecruitRule.MostData, f.Of("DM").Targets.Count(t => t.By == By.Data));
        Assert.Equal(1, f.Of("DM").Targets.Count(t => t.By == By.Shortlist));
    }

    [Fact]
    public void StandingBesideOurs()
    {
        var f = Recruits.Full(); var dm = f.Of("DM");
        var s = RecruitRule.Among(dm, dm.Targets.First(t => t.Score == 76));
        Assert.False(s.ByStars); Assert.Equal(1, s.Place); Assert.Equal(4, s.Of); Assert.Equal(65, s.Best);
        s = RecruitRule.Among(dm, dm.Targets.First(t => t.By == By.Scouts));
        Assert.True(s.ByStars); Assert.Equal(6, s.Place);
        Assert.Null(RecruitRule.Among(dm, dm.Targets.First(t => t.By == By.Shortlist)));
    }

    [Fact]
    public void WorthSaysWhatIsKnownAndNothingElse()
    {
        var f = Recruits.Full(); var dm = f.Of("DM");
        var rows = RecruitRule.Worth(dm, dm.Targets.First(t => t.Score == 76), f.Purse, f.Today);
        Assert.Equal(new[] { "Data score", "Ability", "Price", "Wage", "Contract", "Minutes", "Age" }, rows.Select(r => r.Label));
        Assert.Equal("76, best of 4", rows[0].Fact); Assert.Equal("Better", rows[0].Word);
        Assert.Equal("Scout first", rows[1].Word);
        Assert.Equal("\u00a36.8M over", rows[2].Word); Assert.Equal(DealRule.Tone.Bad, rows[2].Tone);
        Assert.Equal("To June 2035", rows[4].Fact); Assert.Equal("Some time left", rows[4].Word);
        var bare = Recruits.Sparse();
        rows = RecruitRule.Worth(bare.Of("ST"), bare.Found[0], bare.Purse, bare.Today);
        Assert.All(rows.Where(r => r.Label != "Ability"), r => Assert.Equal(DealRule.Tone.None, r.Tone));
    }

    [Fact]
    public void ContractsOverTheSeasons()
    {
        var t = (2033, 10, 6);
        Assert.Equal(2033, RecruitRule.First(t, false)); Assert.Equal(2032, RecruitRule.First((2033, 3, 1), false)); Assert.Equal("2033/34", RecruitRule.SeasonName(2033, false)); Assert.Equal("2099/00", RecruitRule.SeasonName(2099, false));
        Prospect P(int y, int m) => new() { End = (y, m, 30) };
        string B(Prospect p, bool byYear = false) => string.Concat(RecruitRule.Bars(p, 2033, byYear).Select(b => b.ToString()[0]));
        Assert.Equal("LNNNN", B(P(2034, 6))); Assert.Equal("HHLNN", B(P(2036, 6))); Assert.Equal("HHHHL", B(P(2038, 6))); Assert.Equal("HHHHH", B(P(2039, 6)));
        Assert.Equal("NNNNN", B(P(2033, 6)));                     // it has ended
        Assert.Equal("NNNNN", B(new Prospect()));                 // not known: no five full seasons
        Assert.Equal("HHLNN", B(P(2035, 12), true));
        var lent = P(2036, 6); lent.LoanOut = true; Assert.Equal(new[] { RecruitRule.Bar.Loan, RecruitRule.Bar.Here, RecruitRule.Bar.Last, RecruitRule.Bar.None, RecruitRule.Bar.None }, RecruitRule.Bars(lent, 2033, false));
        var here = P(2036, 6); here.LoanIn = true; Assert.Equal(new[] { RecruitRule.Bar.Loan, RecruitRule.Bar.None, RecruitRule.Bar.None, RecruitRule.Bar.None, RecruitRule.Bar.None }, RecruitRule.Bars(here, 2033, false));
    }

    [Fact]
    public void LentPlayersAreTwoAPositionAtMost()
    {
        var f = Recruits.Full();
        var rows = RecruitRule.Rows(f.Of("DC"), out int more);
        Assert.Equal(2, rows.Count(p => p.LoanOut)); Assert.Equal(3, more);
    }

    [Fact]
    public void WhatToSortOutIsSaidOnceAndShort()
    {
        var f = Recruits.Full(); var l = RecruitRule.Issues(f, 4);
        Assert.Equal(4, l.Count);
        Assert.Contains(l, i => i.Title == "Your weakest position" && i.At.At.Key == "DM");
        Assert.Contains(l, i => i.Title == "Only two left wing-backs");
        Assert.All(l, i => Assert.False(i.Why == "" || i.Why.Contains("  ")));
        Assert.Equal(l.Count, l.Select(i => i.Title).Distinct().Count());
        Assert.Empty(RecruitRule.Issues(Recruits.Empty(), 4));
    }

    [Fact]
    public void DealsGoThroughFourStages()
    {
        Assert.Equal(0, RecruitRule.Stage("Waiting for a response from the club", false)); Assert.Equal(1, RecruitRule.Stage("Offer accepted", false));
        Assert.Equal(2, RecruitRule.Stage("Offer accepted", true)); Assert.Equal(2, RecruitRule.Stage("Contract talks", false)); Assert.Equal(3, RecruitRule.Stage("Transfer confirmed", true)); Assert.Equal(0, RecruitRule.Stage("", false));
        var e = RecruitRule.Effect(Recruits.Full()).Value;
        Assert.Equal("DM", e.At.At.Key); Assert.Equal(4, e.Now); Assert.Equal(5, e.After);
        Assert.Null(RecruitRule.Effect(Recruits.Sparse()));
    }

    [Fact]
    public void NoTacticMeansThePositionsOfOurOwnPlayers()
    {
        var f = Recruits.Sparse();
        Assert.Equal(6, f.Needs.Count);
        Assert.Single(f.Of("ST").Targets);
        f = Recruits.Empty(); RecruitRule.Settle(f); RecruitRule.Share(f);
        Assert.Empty(f.Needs);
    }

    [Fact]
    public void ThePlanIsKeptForEachCareer()
    {
        var e = new PlanBook.Entry { Id = "l:7", Name = "A\tB", Club = "C", Wage = "\u00a31K", Mask = 128, Season = 2034, Born = 2013.5, EndYear = 2035 };
        string text = PlanBook.Write(new[] { PlanBook.Line("other", e) }, "me|club", new[] { e });
        var (mine, others) = PlanBook.Read(text.Split('\n'), "me|club");
        Assert.Single(mine); Assert.Single(others); Assert.Equal("A B", mine[0].Name); Assert.Equal(2013.5, mine[0].Born); Assert.Equal(2034, mine[0].Season); Assert.Equal(2035, mine[0].EndYear);
        Assert.Empty(PlanBook.Read(new[] { "nonsense", "me|club\tx" }, "me|club").Mine);
        Assert.Empty(PlanBook.Read(null, "x").Mine);
    }

    [Theory]
    [InlineData("Elvis van der Laan", "van der Laan")] [InlineData("Renzo", "Renzo")] [InlineData("Jacob Peter H\u00f6dl", "H\u00f6dl")] [InlineData("", "")]
    public void LastNames(string name, string last) => Assert.Equal(last, RecruitRule.Last(name));

    [Fact]
    public void TheWindowIsReadFromItsDatesBeforeAnythingElse()
    {
        Assert.Equal("Open", RecruitRule.Window((2033, 8, 31), (2033, 7, 1), (2033, 8, 31), 0, "2"));             // the last day
        Assert.Equal("Closed", RecruitRule.Window((2033, 9, 1), (2033, 7, 1), (2033, 8, 31), 5, "Open"));
        Assert.Equal("Opens 1 January", RecruitRule.Window((2033, 12, 30), (2034, 1, 1), (2034, 1, 31), double.NaN, ""));
        Assert.Equal(2, RecruitRule.Days((2033, 12, 30), (2034, 1, 1), (2034, 1, 31), 99)); Assert.Equal(30, RecruitRule.Days((2034, 1, 1), (2034, 1, 1), (2034, 1, 31), 99));
        Assert.True(double.IsNaN(RecruitRule.Days((2034, 2, 1), (2034, 1, 1), (2034, 1, 31), 99))); Assert.Equal(99, RecruitRule.Days(default, (2034, 1, 1), (2034, 1, 31), 99));
        Assert.Equal("Closing soon", RecruitRule.Window((2033, 9, 1), default, default, 3, "Closing soon"));
        Assert.Equal("Open", RecruitRule.Window(default, default, default, 3, "2"));                               // a bare number is no word
        Assert.Equal("", RecruitRule.Window(default, default, default, double.NaN, ""));
    }

    [Theory]
    [InlineData(1, 1)] [InlineData(16, 16)] [InlineData(0x8000, 16384)] [InlineData(0x10000, 16384)] [InlineData(2, 0)] [InlineData(16384 | 0x8000, 16384)] [InlineData(0, 0)]
    public void FmsBitsForTheMiddleAreOnePosition(int fm, int ours) => Assert.Equal(ours, RecruitRule.Base(fm));

    [Fact]
    public void ThePlannersElevenGivesThePositions()
    {
        (int, double, double, string, string) R(int m, double lo, double hi, string t = "") => (m, lo, hi, t, "");
        var eleven = new[] { R(1, 6, 6), R(16, 5, 7, "Good"), R(16, 7, 9), R(16, double.NaN, double.NaN), R(32, 4, 4), R(64, 4, 4), R(128, 2, 2), R(1024, 5, 5), R(1024, 5, 5), R(8192, 8, 8), R(0x8000, 6, 6) };
        var f = new Recruiting();
        Assert.True(RecruitRule.FromPlan(f, eleven));
        Assert.Equal(8, f.Needs.Count); Assert.Equal(11, f.Needs.Sum(n => n.Places));
        Assert.Equal(3, f.Of("DC").Places); Assert.Equal(3.5, f.Of("DC").Level.Value, 2); Assert.Equal("Good", f.Of("DC").Title);   // of the two FM judged
        Assert.NotNull(f.Of("ST"));
        Assert.False(RecruitRule.FromPlan(new Recruiting(), eleven.Take(10).ToList()));                 // ten are no eleven
        Assert.False(RecruitRule.FromPlan(new Recruiting(), eleven.Skip(1).Append(R(16, 1, 1)).ToList()));   // nor one without a goalkeeper
        Assert.False(RecruitRule.FromPlan(new Recruiting(), Array.Empty<(int, double, double, string, string)>()));
    }

    [Fact]
    public void StarsFmIsUnsureOfAreNoJudgement()
    {
        Assert.False(RecruitRule.Sure(1, 9).Known); Assert.True(RecruitRule.Sure(4, 8).Known); Assert.False(RecruitRule.Sure(double.NaN, 6).Known);
    }

    [Theory]
    [InlineData(2033, 7, 20, false, "Open", 2033)] [InlineData(2033, 10, 9, false, "Closed", 2033)]       // January's window is this season's
    [InlineData(2034, 1, 5, false, "Open", 2033)] [InlineData(2034, 3, 1, false, "Closed", 2034)] [InlineData(2034, 6, 30, false, "Closed", 2034)]
    [InlineData(2034, 3, 1, true, "Closed", 2034)] [InlineData(2034, 9, 1, true, "Closed", 2035)] [InlineData(2034, 9, 1, true, "Open", 2034)]
    public void APlannedPlayerJoinsWithTheNextWindow(int y, int m, int d, bool byYear, string window, int season) => Assert.Equal(season, RecruitRule.PlanFrom((y, m, d), byYear, window));

    [Fact]
    public void WhatFmDidntAnswerIsSaidAsThat()
    {
        var f = new Recruiting();
        Assert.Equal("Reading\u2026", RecruitDraw.Wait(f, "Reading\u2026"));
        f.Done = true;
        Assert.DoesNotContain("Reading", RecruitDraw.Wait(f, "Reading\u2026"));
        Assert.DoesNotContain("No ", RecruitDraw.Wait(f, "Reading\u2026"));
    }
}
