using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;

// 0.10.15: a club's page and its history: every box inside the one it stands in, for a club with everything, one with next to
// nothing and one whose names are longer than any likely; and what is made of FM's own words.
public class ClubPlanTests
{
    public static IEnumerable<object[]> Sizes() => new[] { new object[] { 2257.5f, 859.7f }, new object[] { 2061.5f, 889f }, new object[] { 1980f, 840f }, new object[] { 2400f, 1000f } };

    [Theory, MemberData(nameof(Sizes))]
    public void EveryBoxIsInsideItsParent(float w, float h)
    {
        int n = 0;
        foreach (var (name, page) in Clubs.Pages(w, h)) { Inside(name, page, page.W, page.H); n++; }
        Assert.Equal(10, n);
        void Inside(string at, Bx b, float iw, float ih)
        {
            foreach (var k in b.Kids ?? new())
            {
                string here = $"{at}/{k.Key ?? k.Text ?? k.Style ?? k.Art ?? "box"}";
                Assert.True(k.W > 0 && k.H > 0, here + $" is {k.W} x {k.H}");
                Assert.True(k.X >= -1.5f && k.Y >= -1.5f && k.X + k.W <= iw + 1.5f && (b.Scrolls || k.Y + k.H <= ih + 1.5f), $"{here}: {k.X},{k.Y} {k.W}x{k.H} in {iw}x{ih}");
                Inside(here, k, k.Edge != null ? k.W - 2 : k.W, k.Edge != null ? k.H - 2 : k.H);
            }
        }
    }

    [Fact]
    public void TilesDontLapOverEachOtherAndHaveNamesOfTheirOwn()
    {
        foreach (var (name, page) in Clubs.Pages())
        {
            Assert.Equal(page.Kids.Count, page.Kids.Select(k => k.Key).Where(k => k != null).Distinct().Count());
            foreach (var a in page.Kids) foreach (var b in page.Kids)
                if (a != b) Assert.False(a.X < b.X + b.W && b.X < a.X + a.W && a.Y < b.Y + b.H && b.Y < a.Y + a.H, $"{name}: {a.Key} and {b.Key}");
        }
    }

    [Fact]
    public void ScreensNarrowerThanAnUltrawideKeepFmsPage()
    {
        Assert.True(ClubPlan.Fits(2257.5f, 859.7f));
        Assert.False(ClubPlan.Fits(1680, 859));
    }

    [Theory]
    [InlineData("1956 (as Rapid JC Heerlen), 2027/28, 2033", new[] { 1956, 2028, 2033 })]
    [InlineData("1999/2000", new[] { 2000 })]
    [InlineData("", new int[0])]
    public void Years(string s, int[] want) => Assert.Equal(want, ClubRead.Years(s));

    [Theory]
    [InlineData("1st in Premier League (2024/25)", "1st", "Premier League, 2024/25")]
    [InlineData("12-0 vs Bristol Rovers, 12/04/1936", "12-0", "v Bristol Rovers, 12/04/1936")]
    [InlineData("2 - 0 v Ajax", "2 - 0", "v Ajax")]
    [InlineData("\u00a3135M, Jos\u00e9 Amorim", "\u00a3135M", "Jos\u00e9 Amorim")]
    [InlineData("Ger Senden (407)", "Ger Senden", "407")]
    [InlineData("60,161 vs Sunderland, 3/11/2007", "60,161", "v Sunderland, 3/11/2007")]
    [InlineData("175 by Thierry Henry", "175", "by Thierry Henry")]
    [InlineData("\u00a3105M for Declan Rice from West Ham", "\u00a3105M", "for Declan Rice from West Ham")]
    [InlineData("14 (1st February 2002 to 1st May 2002)", "14", "1st February 2002 to 1st May 2002")]
    [InlineData("17", "17", "")]
    [InlineData("-", "", "")]
    public void Records(string s, string value, string note) => Assert.Equal((value, note), ClubRead.Record(s));

    // FM's own: the words between its links count too (0.10.20 showed "Sunderland" for the attendance and "Paul" for a headline)
    [Fact]
    public void ASentenceWithLinksKeepsAllItsWords()
    {
        const string s = "60,161 vs \u0001AgAAAB\u0002Sunderland\u0001, 3/11/2007";
        Assert.Equal(("60,161", "v Sunderland, 3/11/2007"), ClubRead.Record(ManagerPlan.Prose(s)));
    }

    [Fact]
    public void WhatFmHasNotSaidIsNotCalledNothing()
    {
        IEnumerable<string> Words(Bx b) => (b.Kids ?? new()).SelectMany(Words).Append(b.Text ?? "");
        foreach (var (known, says) in new[] { (false, "Trophies not known"), (true, "No trophies yet") })
        {
            Assert.Contains(says, Words(ClubPlan.Build(new ClubFacts { HonoursIn = known }, 2061.5f, 889f)));
            Assert.Contains(says, Words(ClubHistoryPlan.Build(new HistoryFacts { HonoursIn = known }, 2061.5f, 889f)));
        }
    }

    [Fact]
    public void ThePointsAreSaidInTheRoomThereIs()
    {
        var f = new ClubFacts { Points = 18, Played = 6 };
        Assert.Equal("18 points from 6 games", ClubPlan.Sofar(f, 400));
        foreach (float w in new[] { 60f, 90f, 110f, 130f, 150f }) Assert.True(Sheet.Wide(ClubPlan.Sofar(f, w), 12) <= w, w + ": " + ClubPlan.Sofar(f, w));
    }

    [Fact]
    public void SeasonsStandInOrderWhereFmSaysWhich()
    {
        var l = new List<LeagueYear> { new() { Year = "2033/34" }, new() { Year = "2031/32" }, new() { Year = "2032/33" } };
        ClubRead.InOrder(l);
        Assert.Equal(new[] { "2031/32", "2032/33", "2033/34" }, l.Select(s => s.Year));
        l.Insert(0, new());
        ClubRead.InOrder(l);
        Assert.Equal("", l[0].Year);
    }

    [Fact]
    public void AMatchIsToldInASentence()
    {
        Assert.Equal(-1, ClubRead.Result("0 - 2"));
        Assert.Equal(2, ClubRead.Result(""));
        var g = new Game { Opp = new Named("FC Utrecht"), Score = "2 - 0", Result = 1, Day = "18/9/2033" };
        Assert.Equal("Beat FC Utrecht 2 - 0, 18 Sep", ClubRead.Told(g));
        Assert.Equal("", ClubRead.Told(null));
    }

    [Theory]
    [InlineData("Arsenal", "Chelsea", 2, 1, true, "Chelsea", true, "2 - 1", 1)]
    [InlineData("Chelsea", "Arsenal", 3, 1, true, "Chelsea", false, "1 - 3", -1)]
    [InlineData("Chelsea", "Arsenal", 0, 0, true, "Chelsea", false, "0 - 0", 0)]
    [InlineData("Chelsea", "Arsenal", 0, 0, false, "Chelsea", false, "", 2)]
    public void AMatchIsToldFromTheClubsOwnSide(string one, string two, double a, double b, bool over, string opp, bool home, string score, int result)
    {
        var g = new Game { One = new(one), Two = new(two), OneN = a, TwoN = b, Over = over, Result = 2 };
        g.Side(n => n == "Arsenal"); g.Side(n => n == "Arsenal");
        Assert.Equal((opp, home, score, result), (g.Opp.Name, g.Home, g.Score, g.Result));
    }

    [Theory]
    [InlineData("Superb training facilities", "Superb")]
    [InlineData("State of the art training facilities", "State of the art")]
    [InlineData("Excellent youth facilities", "Excellent")]
    [InlineData("Excellent", "Excellent")]
    [InlineData("", "")]
    public void AFacilityIsSaidWithoutItsOwnName(string s, string want) => Assert.Equal(want, ClubRead.Facility(s));

    [Fact]
    public void DaysAreReadFromFmsOwnDate()
    {
        const string fm = "GameDate { Data1 = 266540813, Type = FmdateSiDate }";
        Assert.Equal("6/10/2033", ClubRead.Day(fm));
        Assert.Equal(20331006, ClubRead.DayNumber(fm));
        Assert.Equal("", ClubRead.Day("GameDate { Data1 = 0, Type = FmdateSiDate }"));
        Assert.Equal(2034, ClubRead.SeasonEnd("6/7/2033"));
        Assert.Equal(2033, ClubRead.SeasonEnd("6/6/2033"));
    }

    [Fact]
    public void AShapeIsCountedFromThePositions()
    {
        var e = Clubs.Big().Played11;
        Assert.Equal("5-2-2-1", Spots.Shape(e.Men.Select(m => m.In)));
        Assert.Equal("5-4-1", Spots.Shape(e.Men.Select(m => m.Out)));
        Assert.Equal("", Spots.Shape(new[] { 1, 16 }));
        Assert.Equal(16, Spots.Mask("DC"));
        Assert.Equal(0, Spots.Mask("?"));
    }

    // Whose history the page shows, by what FM puts behind it: 3 a club, 9 a nation's sides, 24 a team, 1 a person
    [Theory]
    [InlineData(3, false, null, "Roda", false, "it")]           // a club: itself, at once
    [InlineData(9, false, null, "Roda", false, "it")]
    [InlineData(24, false, "Groningen", "Roda", false, "Groningen")]
    [InlineData(24, false, null, "Roda", false, null)]          // a team whose club isn't in yet: not taken for a club
    [InlineData(1, true, null, "Roda", false, "Roda")]          // you: your club, at once (Nathan's 0.10.22 session)
    [InlineData(1, true, null, null, false, null)]              // you, your club not in yet
    [InlineData(1, false, "Arsenal", "Roda", false, "Arsenal")] // another manager
    [InlineData(1, false, null, "Roda", false, null)]
    [InlineData(-1, false, null, "Roda", false, null)]          // nothing FM's records know, and no answer: never taken for a club
    [InlineData(-1, false, null, "Roda", true, "it")]
    [InlineData(-1, false, "Arsenal", "Roda", false, "Arsenal")]
    public void WhoseHistory(int kind, bool you, string its, string ours, bool mainTeam, string want) =>
        Assert.Equal(want, ClubRead.Whose(ClubRead.Record(kind, you), "it", its, ours, mainTeam));

    [Fact]
    public void AShirtTakesTheKitsColours()
    {
        // 2 x 2: shirt, its second colour, its outline, nothing
        var mask = new byte[] { 255, 0, 0, 255, 255, 0, 255, 0, 255, 0, 0, 0 };
        var o = ShirtArt.Colour(mask, 2, 0xF2CF1D, 0x15181C, 2);
        Assert.Equal(new byte[] { 0xF2, 0xCF, 0x1D, 255 }, o[8..12]);    // the top row is the last
        Assert.Equal(new byte[] { 0x15, 0x18, 0x1C, 255 }, o[12..16]);
        Assert.Equal(0, o[7]);
    }
}
