using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;

// 0.10.15: a club's page and its history: every box inside the one it stands in, for a club with everything, one with next to
// nothing and one whose names are longer than any likely; and what is made of FM's own words.
public class ClubPlanTests
{
    public static IEnumerable<object[]> Sizes() => new[] { new object[] { 2257.5f, 859.7f }, new object[] { 2061.5f, 889f }, new object[] { 2257.5f, 823.7f }, new object[] { ClubPlan.MinW, ClubPlan.MinH }, new object[] { 2400f, 1000f } };

    // What stands beside a #FirstTeam in FM's own pages (27.2.1). 0.10.15 to 0.10.23 took each of them for a club's page
    [Theory]
    [InlineData(true, "FirstTeam Divider1 About Divider2 TransferHistory Divider3 News BottomBarExpandCollapseSwitch")]   // a club's page
    [InlineData(true, "FirstTeam Divider2 TransferHistory Divider3 News")]                                                // the same on a smaller screen
    [InlineData(true, "FirstTeam Divider2 News")]
    [InlineData(false, "FirstTeam")]                          // your squad's page, Team News, offering players out: a tile by itself
    [InlineData(false, "FirstTeam SecondTeam YouthTeam")]     // Club Info
    [InlineData(false, "FirstTeam SecondTeam")]               // a youth tile
    [InlineData(false, "FirstTeam  About ")]                  // a national team's page
    public void OnlyAClubsPageIsTakenForOne(bool clubs, string row) => Assert.Equal(clubs, ClubPlan.IsClubs(row.Split(' ')));

    [Theory, MemberData(nameof(Sizes))]
    public void EveryBoxIsInsideItsParent(float w, float h)
    {
        int n = 0;
        foreach (var (name, page) in Clubs.Pages(w, h)) { Inside(name, page, page.W, page.H); n++; }
        Assert.Equal(17, n);
        void Inside(string at, Bx b, float iw, float ih)
        {
            foreach (var k in (b.Clip ? null : b.Kids) ?? new())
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

    // 0.43: "Keuken Kampioen Divi..." under its cup (owner 23 Dec 00:32: "names should never appear cut off")
    [Theory]
    [InlineData("Eredivisie", 13, 1)] [InlineData("Johan Cruijff Schaal", 13, 2)] [InlineData("Keuken Kampioen Divisie", 12, 2)] [InlineData("Campeonato Brasileiro S\u00e9rie A", 11, 2)]
    [InlineData("Scottish Professional Football League Trophy", 10, 3)]
    public void ACupsNameIsWholeUnderIt(string name, float size, int lines) => Assert.Equal((size, lines), ClubPlan.Engraved(name, 102.5f));      // four cups beside each other, 2,258 wide

    [Fact]
    public void ScreensNarrowerThanAnUltrawideKeepFmsPage()
    {
        Assert.True(ClubPlan.Fits(2257.5f, 859.7f));
        // opened over Breaking News, under the line with Close (0.43.0 went back to FM's page there)
        Assert.True(ClubPlan.Fits(2257.5f, 859.7f - MatchOutRule.Own)); Assert.True(ClubHistoryPlan.Fits(2257.5f, 859.7f - MatchOutRule.Own));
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
    // as FM 27.2.1 writes them for a club abroad (0.11): a remark inside the remark, and the sum in the currency shown after that of the deal
    [InlineData("29,968 (vs Barcelona (H), UEFA Champions League, 11/9/2033)", "29,968", "v Barcelona (H), UEFA Champions League, 11/9/2033")]
    [InlineData("\u20ac157,154,000 (\u00a3135,000,000), Jos\u00e9 Amorim from Porto, 1/7/2033", "\u00a3135,000,000", "Jos\u00e9 Amorim from Porto, 1/7/2033")]
    [InlineData("\u20ac157,154,000 (\u00a3135M)", "\u00a3135M", "")]
    [InlineData("12-2 v LONGA '30, Tweede Divisie, 18th May 1958", "12-2", "v LONGA '30, Tweede Divisie, 18th May 1958")]
    public void Records(string s, string value, string note) => Assert.Equal((value, note), ClubRead.Record(s));

    // FM's own: the words between its links count too (0.10.20 showed "Sunderland" for the attendance and "Paul" for a headline)
    [Fact]
    public void ASentenceWithLinksKeepsAllItsWords()
    {
        const string s = "60,161 vs \u0001AgAAAB\u0002Sunderland\u0001, 3/11/2007";
        Assert.Equal(("60,161", "v Sunderland, 3/11/2007"), ClubRead.Record(ManagerPlan.Prose(s)));
    }

    // 0.11 cut them: "v LONGA '30, Tweede Divisie, 18th May 1..." (owner 23 Dec 00:32: "names should never appear cut off")
    [Theory]
    [InlineData("v Ajax, 7/5/2028", 240, "v Ajax, 7/5/2028")]
    [InlineData("v LONGA '30, Tweede Divisie, 18th May 1958", 290, "v LONGA '30, Tweede Divisie, 18 May 1958")]
    [InlineData("v LONGA '30, Tweede Divisie, 18th May 1958", 240, "v LONGA '30, 18 May 1958")]
    [InlineData("v Barcelona (H), UEFA Champions League, 11th September 2033", 240, "v Barcelona (H), 11 Sep 2033")]
    [InlineData("13th March 2033 to 11th May 2033", 192, "13 Mar 2033 to 11 May 2033")]
    [InlineData("Jos\u00e9 Amorim from Porto, 1/7/2033", 180, "Jos\u00e9 Amorim from Porto")]
    [InlineData("v Barcelona (H), UEFA Champions League", 200, "v Barcelona (H)")]
    public void ARecordsNoteIsMadeShorterNeverCut(string note, float w, string want)
    {
        Assert.Equal(want, ClubHistoryPlan.Noted(note, w, 12));
        Assert.True(Sheet.Wide(want, 12) <= w, $"{Sheet.Wide(want, 12)} of {w}");
    }

    // FM draws a linked name from its own text, so the shorter name has to be put into that (0.11: "Aleksandar Spas...")
    [Theory]
    [InlineData("\u0001AgAAAB\u0002Aleksandar Spasojevi\u0107\u0001", "Aleksandar Spasojevi\u0107", "A. Spasojevi\u0107", "\u0001AgAAAB\u0002A. Spasojevi\u0107\u0001")]
    [InlineData("\u0001AgAAAB\u0002Renzo\u0001", "Renzo", "Renzo", "\u0001AgAAAB\u0002Renzo\u0001")]
    [InlineData("Renzo", "Renzo", "R.", "Renzo")]
    [InlineData("\u0001AgAAAB\u0002Renzo", "Renzo", "R.", "\u0001AgAAAB\u0002Renzo")]
    [InlineData("", "", "R.", "")]
    public void ALinkedNameSaysTheWordsThatFit(string raw, string name, string words, string want) => Assert.Equal(want, Sheet.Linked(raw, name, words));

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
    [InlineData(1, true, null, "Roda", false, "Roda")]          // you: your club, at once (the owner's 0.10.22 session)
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

    [Fact]
    public void AKitHasFmsPictureOnlyWithItsColoursAndOnlyIfItLoads()
    {
        var none = new HashSet<string>();
        Assert.Null(Kit.Of(1, null, null, "liv", false, null, none));                                 // no colours yet: nothing to fall back on
        var k = Kit.Of(1, 2, null, "liv", false, null, none);
        Assert.Equal(("liv", 1u, 2u), (k.Pic, k.Back, k.Fore)); Assert.Null(k.Dye);
        Assert.Equal(new uint[] { 1, 2, 3 }, Kit.Of(1, 2, 3, "g", true, null, none).Dye);
        Assert.Equal(new uint[] { 1, 2, 2 }, Kit.Of(1, 2, null, "g", true, null, none).Dye);          // FM didn't say its outline
        foreach (var pic in new[] { null, "", "gone" }) Assert.Null(Kit.Of(1, 2, 3, pic, true, new object(), new HashSet<string> { "gone" }).Pic);
        Assert.NotNull(Kit.Of(1, 2, 3, "g", true, new object(), none).Made);
    }

    // ---- the page's header (after 0.29.0) ------------------------------------------------------------------------------------------------

    public static IEnumerable<object[]> Headers() =>
        from who in new[] { "big", "small", "long", "liverpool", "new", "unanswered" } from w in new[] { 1980f, 2061.5f, 2257.5f, 2400f } from home in new[] { true, false } from kits in new[] { 0, 1, 2, 3 } select new object[] { who, w, home, kits };

    [Theory, MemberData(nameof(Headers))]
    public void TheHeadersFramesFillItsWidthWithoutTouching(string who, float w, bool home, int kits)
    {
        var f = who switch { "big" => Clubs.Big(), "small" => Clubs.Small(), "long" => Clubs.Long(), "liverpool" => Clubs.Liverpool(), "new" => new ClubFacts(), _ => Clubs.Unanswered() };
        f.Home = home; f.Links = !home;
        for (int i = 0; i < 3; i++) f.Kits[i] = i < kits ? new Kit { Back = 1, Fore = 2 } : null;
        var page = ClubPlan.Build(f, w, 889f); var b = page.Kids.Single(k => k.Key == "banner"); var deals = page.Kids.Single(k => k.Key == "transfers");
        var frames = b.Kids.Where(k => k.Y == 8 && k.H == 96).OrderBy(k => k.X).ToList();
        Assert.Equal(1 + (home ? 1 : 0) + kits, frames.Count);
        for (int i = 1; i < frames.Count; i++) Assert.InRange(frames[i].X - frames[i - 1].X - frames[i - 1].W, 7.5f, 12.5f);        // no empty stretch between two of them
        Assert.Equal(deals.X + deals.W, frames[^1].X + frames[^1].W, 0.6f);                                                             // up to the page's right edge
        if (kits > 1) Assert.Equal(deals.X, frames[^kits].X, 0.6f);                                                                     // the kits over the page's last column
        var facts = frames[0];
        Assert.True(facts.W > 200, $"facts {facts.W}");
        var said = b.Kids.Where(k => k.Text != null && k.X > facts.X).ToList();
        Assert.NotEmpty(said);
        foreach (var t in said)
        {
            Assert.True(t.W >= Sheet.Wide(t.Text, t.Size), t.Text);                                                                  // never cut
            Assert.True(t.X >= facts.X + 10 && t.X + t.W <= facts.X + facts.W - 10, $"{t.Text}: {t.X}..{t.X + t.W} in {facts.X}..{facts.X + facts.W}");
        }
        foreach (var row in said.GroupBy(t => t.Y)) { var l = row.OrderBy(t => t.X).ToList(); for (int i = 1; i < l.Count; i++) Assert.True(l[i].X - l[i - 1].X - l[i - 1].W > 20, l[i].Text); }
        if (home) Assert.Single(b.Kids, k => k.Do == "fm");
    }

    // ---- the first team (0.10.23) ------------------------------------------------------------------------------------------------

    private static IEnumerable<Bx> All(Bx b) => (b.Kids ?? new()).SelectMany(k => new[] { k }.Concat(All(k)));
    private static Bx Tile(ClubFacts f, string key, float w = 2061.5f, float h = 889f) => ClubPlan.Build(f, w, h).Kids.Single(k => k.Key == key);
    private static List<string> Words(Bx b) => All(b).Where(k => k.Text != null).Select(k => k.Text).ToList();

    [Fact]
    public void ThePitchShowsThePlayersFacesWithTheirNamesAndRatings()
    {
        var f = Clubs.Big(); var t = Tile(f, "team");
        Assert.DoesNotContain(All(t), b => b.Shirt != null);
        foreach (var m in f.Played11.Men.Where(m => f.Played11.Men.Count(o => o.Rating == m.Rating) == 1))
        {
            Assert.Equal(2, All(t).Count(b => ReferenceEquals(b.Face, m.P) && b.W >= 28));     // with the ball and without
            Assert.Equal(2, All(t).Count(b => b.Text == m.Rating.ToString("0.00", Sheet.Inv) && b.W == 34));
        }
        Assert.Contains(All(t), b => b.Tip != null && b.Tip.Contains(("Shirt number", "14")));
    }

    // The pitches at the widths and heights of the page: two standing up, or one lying down; and Club History's, with no ratings on it
    public static IEnumerable<object[]> Pitches() => new[] { new object[] { 339f, 468f, false, 18f }, new object[] { 398f, 438f, false, 18f }, new object[] { 299f, 419f, false, 18f }, new object[] { 693f, 468f, true, 18f }, new object[] { 611f, 419f, true, 18f }, new object[] { 811f, 438f, true, 18f },
        new object[] { 339f, 468f, false, 0f }, new object[] { 299f, 419f, false, 0f }, new object[] { 378f, 288f, true, 0f }, new object[] { 345f, 270f, true, 0f } };

    [Theory, MemberData(nameof(Pitches))]
    public void AnyFormationStandsClearAndNoNameIsCut(float w, float h, bool side, float figures)
    {
        var usual = "Donnarumma,Timber,Calafiori,van den Berg,Spasojevi\u0107,Szoboszlai,Capobianco,Gabriel,Lewandowski,Gy\u00f6keres,Paul".Split(',');
        var longer = "Donnarumma,Alexander-Arnold,Bonsu Baah,van den Berg,van Hecke,Kvaratskhelia,Szoboszlai,Schwarzenbacher,Lewandowski,Gy\u00f6keres,Vlad Paul".Split(',');
        var bad = new List<string>();
        void Check(bool ok, string what) { if (!ok) bad.Add(what); }
        foreach (var row in ManagerPlanTests.Formations)
        {
            string shape = (string)((object[])row)[0]; var spots = (int[])((object[])row)[1];
            foreach (var names in new[] { usual, longer })
            {
                var (d, at) = ClubPlan.Lay(spots, names, w, h, side, figures);
                float words = ClubPlan.NameLine + figures;
                float Half(int k) => System.Math.Max(figures > 0 ? 34 : 0, ClubPlan.NameWide(names[k]) * at[k].Fit) / 2;
                for (int i = 0; i < 11; i++)
                {
                    string who = $"{shape} {w}x{h}: {names[i]}, picture {d}, size {ClubPlan.NameSize * at[i].Fit:0.0}";
                    float top = at[i].Y + d + 2;
                    // (five across with "Alexander-Arnold" among them: 7.5, since a hyphen counts as wide as FM's font has it; at 7.9 his last letter was cut)
                    Check(at[i].Fit * ClubPlan.NameSize >= (names == usual ? side && w < 360 ? 8.9f : 9.4f : w > 300 ? 7.4f : 6.2f), who + " is too small");
                    Check(at[i].At - Half(i) >= 2 && at[i].At + Half(i) <= w - 2 && at[i].Y >= 2 && top + words <= h + 0.5f, who + " is off the pitch");
                    Check(System.Math.Abs(at[i].At - at[i].X) < Half(i), who + " is not under his picture");
                    for (int j = 0; j < 11; j++)
                    {
                        if (i == j) continue;
                        float dx = System.Math.Abs(at[i].X - at[j].X), dt = System.Math.Abs(at[i].At - at[j].At);
                        Check(!(dx < d - 1 && System.Math.Abs(at[i].Y - at[j].Y) < d - 1), who + " picture over " + names[j]);
                        Check(!(dt < Half(i) + Half(j) - 0.5f && System.Math.Abs(at[i].Y - at[j].Y) < words - 1.5f), who + " words over those of " + names[j]);
                        Check(!(System.Math.Abs(at[i].At - at[j].X) < Half(i) + d / 2 - 0.5f && top < at[j].Y + d - 1.5f && at[j].Y < top + words - 1.5f), who + " words over the picture of " + names[j]);
                    }
                }
            }
        }
        Assert.True(bad.Count == 0, string.Join("\n", bad));
    }

    // The owner 23 Dec 03:22, on 0.11: "Expected under club overview should show similar to last played, with an in and out of position"
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void BothSidesOfTheBallAreShown(bool expected)
    {
        var f = Clubs.Big(); f.ExpectedIn = true; f.Chosen = expected;
        Eleven e = expected ? f.Expected : f.Played11;
        int Named(IEnumerable<string> w) => w.Count(s => s == "Capobianco");
        var words = Words(Tile(f, "team")).ToList();
        Assert.Contains("In possession \u00b7 5-2-2-1", words); Assert.Contains("Out of possession \u00b7 5-4-1", words);
        Assert.Equal(2, Named(words));
        // the same places on both sides, as Roda's own tactic has them
        foreach (var m in e.Men) m.Out = m.In;
        e.OutShape = e.InShape;
        words = Words(Tile(f, "team")).ToList();
        Assert.Contains("In possession \u00b7 5-2-2-1", words); Assert.Contains("Out of possession \u00b7 5-2-2-1, unchanged", words);
        Assert.Equal(2, Named(words));
        // one side not known: one shape
        foreach (var m in e.Men) m.Out = 0;
        e.OutShape = "";
        words = Words(Tile(f, "team")).ToList();
        Assert.Contains("5-2-2-1", words); Assert.DoesNotContain(words, s => s.StartsWith("Out of"));
        Assert.Equal(1, Named(words));
    }

    [Theory]
    [InlineData("Predicted to finish 2nd", "2nd")]
    [InlineData("Predicted to finish 21st", "21st")]
    [InlineData("Predicted to win the league", "Predicted to win the league")]
    [InlineData("3rd", "3rd")]
    [InlineData("", "")]
    public void ThePredictionIsAPlace(string said, string want) => Assert.Equal(want, ClubRead.Foretold(said));

    // 0.13, Liverpool: "Premier Leag..." beside the media's prediction
    [Theory, MemberData(nameof(Sizes))]
    public void TheLeaguesNameIsWholeAndNothingLiesOverIt(float w, float h)
    {
        var bad = new List<string>();
        foreach (var league in new[] { "Eredivisie", "Premier League", "Sky Bet Championship", "Keuken Kampioen Divisie", "Vanarama National League North", "Liga Profesional de F\u00fatbol Argentino", "Northern Premier League Division One East", "Campeonato Brasileiro S\u00e9rie A Betano de Futebol", "" })
            foreach (var place in new[] { "1st", "2nd", "18th", "24th", "" })
                foreach (var media in new[] { "Predicted to finish 2nd", "Predicted to finish 18th", "Predicted to win the league", "" })
                    foreach (var (points, played) in new[] { (15.0, 6.0), (102.0, 46.0), (1.0, 1.0), (double.NaN, double.NaN) })
                    {
                        var f = Clubs.Big(); f.League = new Named(league); f.Place = place; f.Media = media; f.Points = points; f.Played = played;
                        string who = $"{league}|{place}|{media}|{points} at {w}: ";
                        var top = Tile(f, "season", w, h).Kids.Where(b => b.Text != null && b.Y > 40 && b.Y < 104).ToList();
                        // where the letters are, not the boxes
                        (float X0, float X1, float Y0, float Y1) Ink(Bx b)
                        {
                            float wide = b.Narrow ? b.W : b.Wrap ? b.W : Sheet.Wide(b.Text, b.Size, b.Bold);
                            if (wide > b.W + 0.5f) bad.Add($"{who}'{b.Text}' needs {wide} of {b.W}");
                            return b.Align > 0 ? (b.X + b.W - wide, b.X + b.W, b.Y, b.Y + b.H) : (b.X, b.X + wide, b.Y, b.Y + b.H);
                        }
                        var name = top.Single(b => b.Text == (league == "" ? "No league" : league));
                        if (name.Wrap && Sheet.Wide(name.Text, name.Size) > 1.75f * name.W) bad.Add(who + "more than two lines");
                        var at = top.Select(b => (b.Text, I: Ink(b))).ToList();
                        for (int i = 0; i < at.Count; i++)
                            for (int j = i + 1; j < at.Count; j++)
                                if (at[i].I.X0 < at[j].I.X1 + 4 && at[j].I.X0 < at[i].I.X1 + 4 && at[i].I.Y0 < at[j].I.Y1 - 3 && at[j].I.Y0 < at[i].I.Y1 - 3) bad.Add($"{who}'{at[i].Text}' over '{at[j].Text}'");
                        if (top.Any(b => b.Y + b.H > 104)) bad.Add(who + "runs into the last five");
                    }
        Assert.True(bad.Count == 0, bad.Count + "\n" + string.Join("\n", bad.Take(30)));
    }

    // The owner 23 Dec 04:45, on 0.12: "Expected should show avg rating"
    [Fact]
    public void TheExpectedElevenShowsTheirAverages()
    {
        var f = Clubs.Big(); f.ExpectedIn = true; f.Chosen = true;
        var t = Tile(f, "team");
        Assert.Contains("Average ratings this season", Words(t));
        Assert.Equal("Average ratings this season", new ClubFacts().Expected.Said);
        foreach (var m in f.Expected.Men.Where(m => m.Rating > 0))
        {
            string said = m.Rating.ToString("0.00", Sheet.Inv);
            Assert.True(All(t).Count(b => b.Text == said && b.W == 34) >= 2, m.P.Name);
            Assert.Contains(All(t), b => b.TipTitle == m.P.Name && b.Tip.Contains(("Average rating", said)));
        }
        // nobody moves when the averages come after the names
        List<(float, float)> Faces() => All(Tile(f, "team")).Where(b => b.Face != null && b.TipTitle == null && b.W is 40 or 34 or 28).Select(b => (b.X, b.Y)).ToList();
        var with = Faces();
        foreach (var m in f.Expected.Men) m.Rating = double.NaN;
        Assert.Equal(with, Faces());
        // no team, no averages
        f.Expected.Men.Clear();
        Assert.DoesNotContain("Average ratings this season", Words(Tile(f, "team")));
        // a match's mark is no average
        f.Chosen = false;
        Assert.DoesNotContain(All(Tile(f, "team")), b => b.Tip != null && b.Tip.Any(q => q.Item1 == "Average rating"));
    }

    [Theory]
    [InlineData(7.15, 7.08, 7.15)]
    [InlineData(double.NaN, 7.08, 7.08)]
    [InlineData(0, 7.08, 7.08)]
    [InlineData(0, double.NaN, double.NaN)]
    [InlineData(-1, 0, double.NaN)]
    public void AnAverageIsOfAllTheirMatches(double all, double chosen, double want)
    {
        var m = new Man(); ClubRead.Rate(m, all, chosen);
        Assert.Equal(want, m.Rating);
    }

    [Fact]
    public void PlacesWithoutTheBallGoToTheirMan()
    {
        Man M(string n, int i, int o) => new() { P = new(n), In = i, Out = o };
        var men = new List<Man> { M("Silva", 16, 0), M("Silva", 1024, 0), M("Renzo", 8192, 0), M("Paul", 16384, 0) };
        ClubRead.Turn(men, new[] { M("Renzo", 0, 512), M("Silva", 0, 16), M("Silva", 0, 128), M("Nobody", 0, 4), M("Paul", 0, 0), M("", 0, 8) });
        Assert.Equal(new[] { 16, 128, 512, 0 }, men.Select(m => m.Out));
        ClubRead.Turn(men, new[] { M("Paul", 0, 16384) });
        Assert.Equal(new[] { 16, 128, 512, 16384 }, men.Select(m => m.Out));
    }

    [Fact]
    public void AClubWithNoTeamYetSaysWhatIsKnown()
    {
        var f = Clubs.Big(); f.Expected = new Eleven(); f.Chosen = true;
        Assert.Contains("Reading the expected team\u2026", Words(Tile(f, "team")));
        Assert.Contains("Reading the expected team\u2026", Words(Tile(f, "data")));
        f.ExpectedIn = true;
        Assert.Contains("FM has no expected team for this club yet", Words(Tile(f, "team")));
        // where only the expected team is known, that is the one shown until another is chosen
        f = Clubs.Big(); f.Played11 = new Eleven(); f.Chosen = null;
        Assert.True(f.ShowExpected);
        Assert.Contains("Bartlett", Words(Tile(f, "team")));
        f.Chosen = false;
        Assert.False(f.ShowExpected);
        Assert.Contains("FM gives no team for their last match", Words(Tile(f, "team")));
        f.Last.Clear();
        Assert.Contains("No match played yet", Words(Tile(f, "team")));
        f.GamesIn = false;
        Assert.Contains("Last match not known", Words(Tile(f, "team")));
    }

    // The owner 23 Dec 12:46, on 0.13.0: "Something has gone wrong with the first team display": Roda and FC Groningen had played six matches,
    // and the page said "No match played yet", "Not started" and "No match arranged"
    [Theory, MemberData(nameof(Sizes))]
    public void WhatFmHasNotAnsweredIsNotCalledNone(float w, float h)
    {
        var said = Words(ClubPlan.Build(Clubs.Unanswered(), w, h));
        foreach (var none in new[] { "No match played yet", "Not started", "No fixture scheduled", "No news about this club", "No signings", "No sales" }) Assert.DoesNotContain(none, said);
        foreach (var not in new[] { "Points not known", "Results not known", "Next matches not known", "Last match not known", "News not known" }) Assert.Contains(not, said);
        said = Words(ClubPlan.Build(new ClubFacts { GamesIn = true, TableIn = true, NewsIn = true }, w, h));
        foreach (var none in new[] { "No match played yet", "Not started", "No fixture scheduled", "No news about this club" }) Assert.Contains(none, said);
    }

    [Fact]
    public void AnEmptyReadingNeverTakesThePlaceOfAFullOne()
    {
        var full = Clubs.Big(); var none = Clubs.Unanswered();
        Assert.True(ClubRead.Thin(none)); Assert.False(ClubRead.Thin(full));
        Assert.True(ClubRead.Keep(none, full, false)); Assert.True(ClubRead.Keep(none, full, true));       // however often it was asked
        Assert.False(ClubRead.Keep(full, none, false)); Assert.False(ClubRead.Keep(full, Clubs.Big(), false));
        // another match played, and no team given for it: that is news, and shown
        var later = Clubs.Big(); later.Played11 = new Eleven(); later.Last.RemoveAt(0);
        Assert.False(ClubRead.Less(later, full));
        // a club new to the save: nothing played, but FM has said so
        var start = new ClubFacts { GamesIn = true, TableIn = true };
        Assert.False(ClubRead.Thin(start));
        // between two seasons there is no table: believed once it has been asked for again
        var between = Clubs.Big(); between.TableIn = false; between.Points = between.Played = double.NaN;
        Assert.True(ClubRead.Keep(between, full, false)); Assert.False(ClubRead.Keep(between, full, true));
        foreach (var part in new System.Action<ClubFacts>[] { f => f.GamesIn = false, f => f.HonoursIn = false, f => f.Seasons.Clear(), f => f.Played11 = new Eleven() })
        {
            var f = Clubs.Big(); part(f);
            Assert.True(ClubRead.Less(f, full)); Assert.False(ClubRead.Less(full, f));
        }
    }

    [Fact]
    public void AnEmptyHistoryNeverTakesThePlaceOfAFullOne()
    {
        static HistoryFacts H(bool won, int seasons, int bosses)
        {
            var f = new HistoryFacts { HonoursIn = won };
            for (int i = 0; i < seasons; i++) f.Seasons.Add(new LeagueYear());
            for (int i = 0; i < bosses; i++) f.Bosses.Add(new Boss());
            return f;
        }
        Assert.False(ClubRead.Less(H(true, 8, 5), H(true, 8, 5))); Assert.False(ClubRead.Less(H(true, 9, 6), H(false, 0, 0)));
        Assert.True(ClubRead.Less(H(true, 0, 5), H(true, 8, 5))); Assert.True(ClubRead.Less(H(true, 8, 0), H(true, 8, 5))); Assert.True(ClubRead.Less(H(false, 8, 5), H(true, 8, 5)));
    }

    // ---- transfers (0.10.23) -----------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(9, 58, 7, 3, 3)]
    [InlineData(1, 4, 7, 1, 4)]
    [InlineData(0, 9, 7, 0, 6)]
    [InlineData(12, 2, 7, 5, 2)]
    [InlineData(0, 0, 7, 0, 0)]
    [InlineData(5, 5, 6, 3, 3)]
    public void ASideWithFewDealsLeavesItsRoomToTheOther(int ins, int outs, int rows, int a, int b) => Assert.Equal((a, b), ClubPlan.Share(ins, outs, rows));

    [Fact]
    public void EveryKindOfDealIsListedNotOnlyThoseWithAFee()
    {
        string Said(double fee, bool loan = false) => ClubPlan.DealSaid(fee, loan, v => TransferPlan.Money(v, "\u00a3"));
        Assert.Equal(new[] { "\u00a31.5M", "Undisclosed", "Nominal", "On loan", "Free", "-" }, new[] { Said(1.5e6), Said(-2), Said(-3), Said(0, true), Said(0), Said(double.NaN) });
        Assert.Equal(new[] { 0, 1, 2, 3, 4, 5 }, new[] { ClubPlan.DealOrder(1, false), ClubPlan.DealOrder(-2, false), ClubPlan.DealOrder(-3, false), ClubPlan.DealOrder(5, true), ClubPlan.DealOrder(0, false), ClubPlan.DealOrder(double.NaN, false) });
        // one in, four out, one of them with a fee: all five are there
        var f = Clubs.Big(); f.In.Clear(); f.Out.Clear(); f.InN = 1; f.OutN = 4;
        Move M(string n, double fee, bool loan = false) => new() { P = new Named(n), Fee = fee, Loan = loan, Shown = Said(fee, loan) };
        f.In.Add(M("Anton One", 0)); f.Out.AddRange(new[] { M("Bert Two", 2e6), M("Carl Three", -2), M("Dirk Four", 0, true), M("Emil Five", 0) });
        foreach (var h in new[] { 840f, 889f })
        {
            var words = Words(Tile(f, "transfers", 2061.5f, h));
            foreach (var n in new[] { "Anton One", "Bert Two", "Carl Three", "Dirk Four", "Emil Five" }) Assert.Contains(n, words);
            Assert.Equal(2, words.Count(x => x == "Free"));
            Assert.All(All(Tile(f, "transfers", 2061.5f, h)).Where(b => b.Text != null && b.W == 84), b => Assert.True(Sheet.Wide(b.Text, b.Size, b.Bold) <= b.W, b.Text + " is cut"));
        }
    }

    [Fact]
    public void ALongNameHasAnInitialAndIsNeverCutInTheMiddle()
    {
        Assert.Equal("Aleksandar Spasojevi\u0107", Sheet.Fitted("Aleksandar Spasojevi\u0107", 400, 13));
        Assert.Equal("A. Spasojevi\u0107", Sheet.Fitted("Aleksandar Spasojevi\u0107", 120, 13));
    }

    // Widths of linked names on the picture of 0.46.0 (27 Dec 2026, shots/43), size 14: read off to about a unit
    [Theory]
    [InlineData("Martin \u00d8degaard", 136.7f)] [InlineData("Bruno Guimar\u00e3es", 136.7f)] [InlineData("Ethan Nwaneri", 116.6f)] [InlineData("Declan Rice", 93.5f)] [InlineData("Kai Havertz", 91.4f)]
    public void ALinkedNamesWidthIsKnown(string name, float seen) => Assert.InRange(Sheet.Drawn(name, 14), seen - 2.5f, seen + 3.5f);

    // "Martin \u00d8degaa..." under Key people
    [Theory]
    [InlineData("\u00a3111M - \u00a3121M", "Martin \u00d8degaard")]
    [InlineData("\u00a3132M - \u00a3146M", "Martin \u00d8degaard")]
    [InlineData("\u20ac260M - \u20ac280M", "M. \u00d8degaard")]
    public void AKeyPersonsNameIsWholeOrHasAnInitialAndIsNotCut(string value, string shown)
    {
        var f = Clubs.Big(); f.People.Clear();
        f.People.Add(new Person { Role = "Captain", P = new Named("Martin \u00d8degaard"), Player = true, Line = "M/AM (C), 27", Big = value, Small = "value" });
        var all = All(Tile(f, "people", 2061.5f, 889f)).ToList(); var name = all.Single(b => b.Text != null && b.Text.EndsWith("\u00d8degaard")); var worth = all.Single(b => b.Text == value);
        Assert.Equal(shown, name.Text);
        Assert.True(Sheet.Drawn(name.Text, name.Size) <= name.W && name.X + name.W <= worth.X && worth.W >= value[1..4] switch { "111" => 90, "132" => 116, _ => 129 });      // the first two as wide as on the picture, the third by the font
    }

    [Fact]
    public void WhileTheLeagueIsReadTheRowsOfTeamDataSaySo()
    {
        var f = Clubs.Big(); int men = 0;
        foreach (var m in f.Played11.Men) { m.Score = null; m.Pct = null; m.Best = ""; m.Why = "Reading\u2026"; men++; }
        Assert.Equal(men, Words(Tile(f, "data")).Count(w => w == "Reading\u2026"));
    }
}
