using System;
using System.Linq;
using Outlier;
using Xunit;

// The rules of the recruitment pages (RecruitRule, Posn) on made-up clubs (tools/club-preview/Recruits.cs)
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
        Assert.Equal(11, f.Needs.Count); Assert.Equal(7, f.Kinds.Count());
        Assert.Equal("DM-R", f.Needs[0].Key); Assert.Equal("Weakest in your team", f.Needs[0].Why); Assert.Single(f.Needs, n => n.Why == "Weakest in your team");
        Assert.True(f.Needs.FindIndex(n => n.At.Key == "AMC") > f.Needs.FindIndex(n => n.At.Key == "DM"));
        Assert.Equal("Injured", f.Of("WBL").Why); Assert.Equal("Well covered", f.Of("AMC-L").Why);
        Assert.All(f.Needs, n => Assert.NotEqual("", n.Why));
        Assert.True(f.Needs[0].State >= f.Needs[^1].State);
    }

    [Fact]
    public void NobodyIsLostAndNobodyOfOursIsATarget()
    {
        var f = Recruits.Full();
        Assert.Equal(f.Own.Count, f.Kinds.Sum(n => n.Own.Count));
        Assert.Equal(f.Found.Count, f.Kinds.Sum(n => n.Targets.Count));
        foreach (var n in f.Needs) { Assert.Same(f.Needs.First(q => q.At.Mask == n.At.Mask).Targets, n.Targets); Assert.Contains(n.Man, n.Own); }      // both of two places side by side have the same list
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
    public void StandingBesideOurs()
    {
        var f = Recruits.Full(); var dm = f.Of("DM-L");
        var s = RecruitRule.Among(dm, dm.Targets.First(t => t.Score == 76));
        Assert.False(s.ByStars); Assert.Equal(1, s.Place); Assert.Equal(4, s.Of); Assert.Equal(65, s.Best);
        s = RecruitRule.Among(dm, dm.Targets.First(t => t.By == By.Scouts));
        Assert.True(s.ByStars); Assert.Equal(6, s.Place);
        Assert.Null(RecruitRule.Among(dm, dm.Targets.First(t => t.By == By.Shortlist)));
    }

    [Fact]
    public void DealsGoThroughFourStages()
    {
        Assert.Equal(0, RecruitRule.Stage("Waiting for a response from the club")); Assert.Equal(1, RecruitRule.Stage("Offer accepted"));
        Assert.Equal(2, RecruitRule.Stage("Contract talks")); Assert.Equal(3, RecruitRule.Stage("Transfer confirmed")); Assert.Equal(0, RecruitRule.Stage(""));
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
        Assert.Equal(11, f.Needs.Count); Assert.Equal(8, f.Kinds.Count()); Assert.Equal(11, f.Needs.Select(n => n.Key).Distinct().Count());
        Assert.Equal(new[] { "DC-C", "DC-L", "DC-R" }, f.Needs.Where(n => n.Places == 3).Select(n => n.Key).OrderBy(k => k)); Assert.Equal(3, f.Of("DC-L").Level.Value, 2); Assert.Equal("Good", f.Of("DC-L").Title); Assert.False(f.Of("DC-R").Level.Known);      // as FM judged each
        Assert.NotNull(f.Of("ST"));
        Assert.False(RecruitRule.FromPlan(new Recruiting(), eleven.Take(10).ToList()));                 // ten are no eleven
        Assert.False(RecruitRule.FromPlan(new Recruiting(), eleven.Skip(1).Append(R(16, 1, 1)).ToList()));   // nor one without a goalkeeper
        Assert.False(RecruitRule.FromPlan(new Recruiting(), Array.Empty<(int, double, double, string, string)>()));
    }

    // Every one of the eleven is a place by itself, the left one left whatever order FM has them in (owner 1 Jan 2027, on 0.57.0: "you need to show each position in the tactic ... you're missing a position")
    [Fact]
    public void TheTacticsElevenAreElevenPlaces()
    {
        var f = new Recruiting(); var l = Recruits.Eleven(); Assert.True(RecruitRule.FromTactic(f, l)); Assert.Equal(11, f.Needs.Count); Assert.Equal(Enumerable.Range(0, 11), f.Needs.Select(n => n.Slot).OrderBy(x => x));
        (string, string) At(int slot) { var n = f.Needs.Find(q => q.Slot == slot); return (n.Key, n.Name); }
        Assert.Equal(("DC-R", "Right centre-back"), At(3)); Assert.Equal(("DC-C", "Middle centre-back"), At(4)); Assert.Equal(("DC-L", "Left centre-back"), At(5)); Assert.Equal(("DM-R", "Right defensive midfielder"), At(6)); Assert.Equal(("WBL", "Left wing-back"), At(2)); Assert.Equal(("ST", "Striker"), At(10));
        // found again by its number, or by where it is: the Squad Planner asks with either
        Assert.Equal("DM-L", RecruitRule.PlaceOf(f, 7, 0).Key); Assert.Equal("DC-R", RecruitRule.PlaceOf(f, -1, 16 | Spots.RightOf).Key); Assert.Equal("DC-C", RecruitRule.PlaceOf(f, -1, 16).Key); Assert.Equal("ST", RecruitRule.PlaceOf(f, 99, 0x8000).Key); Assert.Null(RecruitRule.PlaceOf(f, -1, 4096));
        // FM's own bits for two strikers, and two whose sides it doesn't say: in the order it has them
        l = Recruits.Eleven(); l[8].With = 0x8000; l[10].With = 0x10000; Assert.True(RecruitRule.FromTactic(f, l)); Assert.Equal("ST-R", At(8).Item1); Assert.Equal("ST-L", At(10).Item1);
        l = Recruits.Eleven(); foreach (var p in l) { p.With &= 0x1FFFF; p.Without &= 0x1FFFF; } Assert.True(RecruitRule.FromTactic(f, l)); Assert.Equal(11, f.Needs.Select(n => n.Key).Distinct().Count());
        l.RemoveAt(3); string was = f.Team; Assert.False(RecruitRule.FromTactic(f, l)); Assert.Equal(was, f.Team);
        l = Recruits.Eleven(); Assert.Equal(RecruitRule.Signed(l), RecruitRule.Signed(Recruits.Eleven())); l[5].Id = "l:9"; Assert.NotEqual(RecruitRule.Signed(l), RecruitRule.Signed(Recruits.Eleven()));
    }

    // Who is picked stands at the place, and the same player at no other; why it needs someone is said of that one
    [Fact]
    public void EachPlaceHasItsOwnPlayerAndItsOwnReason()
    {
        var f = Recruits.Full(); Prospect Man(string key) => f.Of(key).Man; foreach (var (key, id) in new[] { ("DM-L", 18), ("DM-R", 19), ("DC-L", 5), ("DC-C", 4), ("DC-R", 7), ("ST", 27) }) Assert.Equal("l:" + id, Man(key).Id);
        Assert.Equal("l:24", Man("AMC-R").Id);              // nobody is picked there: the best of those who aren't
        Man("DC-L").End = (2034, 1, 30); Man("DC-C").Renewed = true; Man("DC-C").End = (2034, 1, 30); RecruitRule.Weigh(f); Assert.Equal(("Contract ends January", 2), (f.Of("DC-L").Why, f.Of("DC-L").State)); Assert.Equal("Well covered", f.Of("DC-C").Why);
        var sold = new Dealing { P = Man("ST"), In = false, Code = 11, Fee = "x" }; sold.Club.Name = "Real Almansa"; f.Deals.Add(sold); RecruitRule.Weigh(f); Assert.Equal("ST", f.Needs[0].Key); Assert.Equal(("Joins Real Almansa", 3), (f.Needs[0].Why, f.Needs[0].State));
        f.Own.RemoveAll(p => p.Mask == 1); RecruitRule.Settle(f); Assert.Equal("Nobody for this place", f.Of("GK").Why); Assert.Null(f.Of("GK").Man);
        f = Recruits.Full(); f.Own.RemoveAll(p => p.Mask == 32 && p.Id != "l:14"); RecruitRule.Settle(f); Assert.Equal("No cover", f.Of("WBR").Why);
    }

    // Seen on 0.58.0 in a save nobody is picked in: "11 places, 11 with a player, 0 of them found among ours", and a name asked for that FM never gives
    [Theory, InlineData(1, 57516, true), InlineData(1, 0, true), InlineData(1, -1, false), InlineData(-1, -1, false)]
    public void OnlyARecordWithANumberIsAPlayer(int kind, int no, bool somebody) => Assert.Equal(somebody, RecruitRule.Somebody((kind, no)));

    // A tactic nobody is picked in yet: every place has our best for it, no player at two places, and each at the same place however often it is gone through
    [Fact]
    public void WithNobodyPickedEachPlaceKeepsItsBest()
    {
        var f = Recruits.Full(); var l = Recruits.Eleven(); foreach (var p in l) { p.Id = ""; p.Open = true; } Assert.True(RecruitRule.FromTactic(f, l)); RecruitRule.Settle(f); Assert.All(f.Needs, n => Assert.True(n.Open));
        string Who() => string.Join(" ", f.Needs.OrderBy(n => n.Slot).Select(n => $"{n.Slot}:{n.Man?.Id}")); string was = Who(); Assert.Equal(11, f.Needs.Select(n => n.Man).Where(m => m != null).Distinct().Count());
        for (int i = 0; i < 4; i++) { RecruitRule.Settle(f); Assert.Equal(was, Who()); }
    }

    // Seen on 0.58.1 (owner 1 Jan 2027: "Some positions work but not all."): with nobody picked the right one of two attacking midfielders was "Nobody yet", though another plays there whose best
    // position is a different one. Whoever can play at a place counts for it, and no place stays empty that could be filled by somebody else's moving over
    [Fact]
    public void WithNobodyPickedAPlaceTakesWhoeverCanPlayThere()
    {
        Recruiting Team(params (string Id, string Best, string Words, double Now)[] men)
        {
            var f = new Recruiting(); var at = new[] { "GK", "DC", "DC", "DC", "WBL", "DM", "DM", "MR", "AMC", "AMC", "ST" }; int i = 0;
            Assert.True(RecruitRule.FromTactic(f, at.Select(s => new TeamPlace { Slot = i++, With = Posn.Named(s).Mask | (s is "DC" or "DM" or "AMC" ? at.Take(i - 1).Contains(s) ? Spots.RightOf : Spots.LeftOf : 0), Open = true }).ToList()));
            foreach (var (id, best, words, now) in men) { var p = new Prospect { Ours = true, Id = id, Mask = Posn.Named(best).Mask, Words = words, Now = DealRule.Stars.Halves(now * 2, now * 2) }; p.P.Name = id; f.Own.Add(p); }
            RecruitRule.Settle(f); return f;
        }
        string Men(Recruiting f, string at) => string.Join(" ", f.Needs.Where(n => n.At.Key == at).Select(n => n.Man?.Id ?? "-").OrderBy(s => s, StringComparer.Ordinal));
        var f = Team(("Morley", "AMC", "AM (C)", 3.5), ("Ashdown", "ST", "AM (C), ST (C)", 3.5), ("Rook", "ST", "ST (C)", 4), ("Larch", "ST", "ST (C)", 3)); Assert.Equal("Ashdown Morley", Men(f, "AMC")); Assert.Equal("Rook", Men(f, "ST"));
        // the better striker moves back, for the other one can only play in front
        f = Team(("Morley", "AMC", "AM (C)", 3), ("Star", "ST", "AM (C), ST (C)", 4.5), ("Poacher", "ST", "ST (C)", 2)); Assert.Equal("Morley Star", Men(f, "AMC")); Assert.Equal("Poacher", Men(f, "ST"));
        // somebody else's own position isn't taken by one who is a little better and could play there, while both have a place
        f = Team(("Morley", "AMC", "AM (C)", 3), ("Kestrel", "AMC", "DM, AM (C)", 3), ("Wren", "DM", "DM, AM (C)", 3.5), ("Teal", "DM", "DM", 3)); Assert.Equal("Kestrel Morley", Men(f, "AMC")); Assert.Equal("Teal Wren", Men(f, "DM"));
        // who is lent out can't, and nobody stands in goal but a keeper
        f = Team(("Morley", "AMC", "AM (C)", 3), ("Away", "ST", "AM (C), ST (C)", 4)); f.Own[1].LoanOut = true; RecruitRule.Settle(f); Assert.Equal("- Morley", Men(f, "AMC")); Assert.Equal("-", Men(f, "GK")); Assert.Equal("-", Men(f, "ST"));
        // and the list of ours for the place has those who can play there too, the one shown first
        f = Team(("Morley", "AMC", "AM (C)", 3.5), ("Ashdown", "ST", "AM (C), ST (C)", 3.5), ("Rook", "ST", "ST (C)", 4)); foreach (var n in f.Needs.Where(n => n.At.Key == "AMC")) { var l = RecruitRule.Ours(n); Assert.Same(n.Man, l[0]); Assert.Equal(new[] { "Ashdown", "Morley" }, l.Select(p => p.Id).OrderBy(s => s)); }
    }

    [Fact]
    public void StarsFmIsUnsureOfAreNoJudgement()
    {
        Assert.False(RecruitRule.Sure(1, 9).Known); Assert.True(RecruitRule.Sure(4, 8).Known); Assert.False(RecruitRule.Sure(double.NaN, 6).Known);
    }

    [Fact]
    public void WhatFmDidntAnswerIsSaidAsThat()
    {
        var f = new Recruiting();
        Assert.Equal("Reading\u2026", RecruitDraw.Wait(f, "Reading\u2026"));
        f.Done = true;
        Assert.DoesNotContain("Reading", RecruitDraw.Wait(f, "Reading\u2026"));
        Assert.DoesNotContain("No ", RecruitDraw.Wait(f, "Reading\u2026"));
    }

    [Theory]
    [InlineData("0 days", 0), InlineData("Today", 0), InlineData("Yesterday", 1), InlineData("1 day", 1), InlineData("23 days ago", 23), InlineData("2 weeks", 14), InlineData("3 months", 90), InlineData("1 year", 365), InlineData("12", 12)]
    [InlineData("", -1), InlineData("-", -1), InlineData("Never", -1), InlineData("{days} days", -1), InlineData("65,535 days", -1), InlineData(null, -1)]
    public void HowLongAgoAReportIs(string said, int days) => Assert.Equal(days, RecruitRule.DaysOld(said));

    // 0.10.22 said "Free" of all 18 scouts while three focuses were in progress
    [Fact]
    public void AScoutIsFreeOnlyWhereFmSaysSo()
    {
        var f = new Recruiting { HuntsIn = true };
        f.Hunts.Add(new Hunt { Name = "Central Europe", Who = "Roel Wessel", State = "In Progress" });
        f.Hunts.Add(new Hunt { Name = "Netherlands", Who = "Roel Wessel, Bram Lund", State = "Not Started" });
        f.Hunts.Add(new Hunt { Name = "Belgium", Who = "Cis Novak", State = "Completed", Done = true });
        Spotter S(string name, int tasks, params string[] on) { var s = new Spotter { Tasks = tasks }; s.P.Name = s.P.Raw = name; s.On.AddRange(on); return s; }
        Assert.Equal(("Central Europe +1", 2), RecruitRule.Work(f, S("Roel Wessel", -1)));             // from the focuses, FM not answering for the scout
        Assert.Equal(("Netherlands", 1), RecruitRule.Work(f, S("Bram Lund", -1)));                      // named for one that has not begun
        Assert.Equal(("Spain", 2), RecruitRule.Work(f, S("Udo Vink", 1, "Spain")));
        Assert.Equal(("2 focuses", 2), RecruitRule.Work(f, S("Udo Vink", 2)));
        Assert.Equal(("Free", 0), RecruitRule.Work(f, S("Udo Vink", 0)));
        Assert.Equal(("Free", 0), RecruitRule.Work(f, S("Cis Novak", 0, "Belgium")));                   // what is completed is no work
        f.Hunts[0].Who = "";
        Assert.Equal(-1, RecruitRule.Work(f, S("Udo Vink", -1)).State);                                 // neither said: not known
    }

    // FM's squad list holds some of the players it also lists as out on loan
    [Fact]
    public void AnOwnPlayerIsListedOnce()
    {
        Prospect P(string id, bool loan) { var p = new Prospect { Id = id, LoanOut = loan }; p.P.Name = p.P.Raw = "Bram Lund"; return p; }
        var f = new Recruiting();
        RecruitRule.Ours(f, P("a", false)); RecruitRule.Ours(f, P("a", true)); RecruitRule.Ours(f, P("b", false));
        Assert.Equal(2, f.Own.Count); Assert.True(f.Own[0].LoanOut); Assert.False(f.Own[1].LoanOut);
        f = new Recruiting();
        RecruitRule.Ours(f, P("a", true)); RecruitRule.Ours(f, P("a", false));
        Assert.True(Assert.Single(f.Own).LoanOut);
    }

    [Fact]
    public void TheHintOnAnIconSaysWhatIsKnown()
    {
        var p = new Prospect { Age = 24, Wage = 5500, ValueText = "\u00a32.7M \u2013 \u00a35M", Grade = "B-", Days = 1, End = (2035, 6, 30) };
        p.Club.Name = "Brakel";
        var l = RecruitDraw.Facts(p, "\u00a3");
        Assert.Contains(("Club", "Brakel"), l); Assert.Contains(("Age", "24"), l); Assert.Contains(("Wage", "\u00a35.5K"), l); Assert.Contains(("Contract", "June 2035"), l);
        Assert.Contains(l, q => q.Item2 == "B-, 1 day ago");
        Assert.DoesNotContain(l, q => q.Item1 is "Data score" or "Position");
        Assert.Null(RecruitDraw.Facts(new Prospect(), "\u00a3"));
    }

    // ---- the data score of those found (1 Jan 2027: "data scores seem bugged still - some just aren't showing")

    [Theory]
    [InlineData(76, 900, "", "76", "")]
    [InlineData(-1, 140, "", "140 min", "140 league minutes this season. A data score needs 300.")]
    [InlineData(-1, 1, "", "1 min", "1 league minute this season. A data score needs 300.")]
    [InlineData(-1, 0, "", "0 min", "No league minutes this season. A data score needs 300.")]
    [InlineData(-1, 299.6, "", "299 min", "299 league minutes this season. A data score needs 300.")]      // never 300: with those there is a score
    [InlineData(-1, 900, RecruitRule.Reading, "\u2026", "The players of this league are being read.")]
    [InlineData(-1, double.NaN, RecruitRule.Reading, "\u2026", "The players of this league are being read.")]
    [InlineData(-1, double.NaN, "", "-", "FM has no match figures for this player.")]
    [InlineData(-1, 900, RecruitRule.NoLeague, "-", "FM has no match figures for this league.")]
    public void AcellWithoutAscoreSaysWhy(int score, double mins, string no, string text, string why)
    {
        var p = new Prospect { Score = score, Mins = mins, NoData = no };
        Assert.Equal((text, why), RecruitRule.ScoreCell(p));
    }

    [Fact]
    public void TheLeagueOfTheOneChosenIsReadFirst()
    {
        var f = Recruits.Full();
        var all = f.Needs.SelectMany(n => n.Targets).Distinct().ToList();
        var league = all.Select((p, i) => (p, i)).ToDictionary(q => q.p, q => "League " + q.i);
        var last = f.Needs[^1].Targets[^1]; var shown = f.Needs[1];
        string Next(string sel, string pos, Func<Prospect, string> of) => RecruitRule.NextLeague(f, sel, pos, of);
        Assert.Equal(league[last], Next(last.Id, shown.At.Key, p => league[p]));
        Assert.Equal(league[shown.Targets[0]], Next("", shown.At.Key, p => league[p]));                          // then the position on the page
        Assert.Equal(league[f.Needs[0].Targets[0]], Next("", "", p => league[p]));                               // then where we need someone most
        Assert.Equal(league[last], Next("", shown.At.Key, p => ReferenceEquals(p, last) ? league[p] : null));    // null: waits for nothing
        Assert.Null(Next(last.Id, "", _ => null));
        Assert.Equal("", Next("", "", p => ReferenceEquals(p, last) ? "" : null));                               // one FM names no league for is a turn too
    }

    [Fact]
    public void ThoseWithoutAplaceInOurTacticHaveTheirTurnLast()
    {
        var f = Recruits.Full(); var odd = new Prospect { Id = "odd" }; odd.P.Name = "Odd Man"; f.Found.Add(odd);
        Assert.Equal("X", RecruitRule.NextLeague(f, "", "", p => ReferenceEquals(p, odd) ? "X" : null));
    }
}
