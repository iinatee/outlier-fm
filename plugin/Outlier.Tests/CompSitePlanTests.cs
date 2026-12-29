using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;

// A competition's own page: every box inside the one it stands in and no tile over another, for the three pages of the approved drawing, one
// whose words are longer than any likely, one before a ball is kicked and one before FM has answered, at the sizes the page can have; every
// name whole; and what is chosen where there is more than fits.
public class CompSitePlanTests
{
    public static IEnumerable<object[]> Sizes() => new[] { new object[] { 2061f, 889f }, new object[] { 2061.5f, 860f }, new object[] { 2257.5f, 859f }, new object[] { 1980f, 760f }, new object[] { 2560f, 1000f } };

    [Theory, MemberData(nameof(Sizes))]
    public void EveryBoxIsInsideItsParentAndThePageIsFull(float w, float h)
    {
        int n = 0;
        foreach (var (name, page) in Comps.Pages(w, h))
        {
            n++;
            Inside(name, page, page.W, page.H);
            Assert.InRange(page.Kids.Max(k => k.Y + k.H), h - 10, h - 6);
            Assert.InRange(page.Kids.Where(k => k.Key != "banner").Max(k => k.X + k.W), w - 18, w - 14);
            foreach (var a in page.Kids) foreach (var b in page.Kids)
                if (a != b) Assert.False(a.X < b.X + b.W && b.X < a.X + a.W && a.Y < b.Y + b.H && b.Y < a.Y + a.H, $"{name}: {a.Key} and {b.Key}");
        }
        Assert.Equal(8, n);
        void Inside(string at, Bx b, float iw, float ih)
        {
            foreach (var k in b.Kids ?? new())
            {
                string here = $"{at}/{k.Key ?? k.Text ?? "box"}";
                Assert.True(k.W > 0 && k.H > 0, here + $" is {k.W} x {k.H}");
                Assert.True(k.X >= -1.5f && k.Y >= -1.5f && k.X + k.W <= iw + 1.5f && k.Y + k.H <= ih + 1.5f, $"{here}: {k.X},{k.Y} {k.W}x{k.H} in {iw}x{ih}");
                Inside(here, k, k.Edge != null ? k.W - 2 : k.W, k.Edge != null ? k.H - 2 : k.H);
            }
        }
    }

    // The owner 23 Dec 00:32: "names should never appear cut off"
    [Theory, MemberData(nameof(Sizes))]
    public void NoLineIsCut(float w, float h)
    {
        foreach (var (name, page) in Comps.Pages(w, h)) Look(name, page);
        void Look(string at, Bx b)
        {
            foreach (var k in b.Kids ?? new())
            {
                if (k.Text != null && !k.Wrap && !k.Narrow) Assert.True(Sheet.Wide(k.Text, k.Size, k.Bold) / 1.04f <= k.W + 1, $"{at}: \"{k.Text}\" at {k.Size} in {k.W}");
                if (k.Text != null && k.Wrap) Assert.True(ReportPlan.High(ReportPlan.Lines(k.Text, k.Size, k.W, k.Bold), k.Size) <= k.H + 1.5f, $"{at}: \"{k.Text}\" wraps past {k.H}");
                // cut short with dots, and said whole under the mouse: only where the words are longer than any likely
                if (k.Text != null && k.Text.EndsWith("\u2026")) { Assert.True(k.TipTitle != null || b.TipTitle != null, $"{at}: \"{k.Text}\""); Assert.True(new[] { "comp-long", "comp-first", "comp-final" }.Contains(at.Split((char)47)[0]), $"{at}: \"{k.Text}\" at {k.Size} in {k.W}"); }
                Look(at + "/" + (k.Key ?? k.Text ?? "box"), k);
            }
        }
    }

    // Words of a likely length are read without leaning forward: nothing in the drawn pages is smaller than 10.5
    [Fact]
    public void TheDrawnPagesHaveNoSmallPrint()
    {
        foreach (var (name, page) in Comps.Pages().Take(3))
            Assert.All(All(page).Where(b => b.Text != null), b => Assert.True(b.Size >= 10.5f, $"{name}: \"{b.Text}\" at {b.Size}"));
    }

    // Boxes that hold words, pictures or icons don't lie over each other within a tile
    [Theory, MemberData(nameof(Sizes))]
    public void NothingLiesOverAnything(float w, float h)
    {
        foreach (var (name, page) in Comps.Pages(w, h)) Look(name, page);
        void Look(string at, Bx b)
        {
            var on = (b.Kids ?? new()).Where(k => k.Text is { Length: > 0 } || k.Face != null || k.Badge is { Is: true } || k.Icon != null).ToList();
            for (int i = 0; i < on.Count; i++) for (int j = 0; j < i; j++)
            {
                var (a, c) = (Ink(on[i]), Ink(on[j]));
                Assert.False(a.X < c.R - 1.5f && c.X < a.R - 1.5f && a.Y < c.B - 1.5f && c.Y < a.B - 1.5f, $"{at} {w}x{h}: \"{on[i].Text}\" and \"{on[j].Text}\"");
            }
            foreach (var k in b.Kids ?? new()) Look(at + "/" + (k.Key ?? "box"), k);
        }
        // where its words are, not the room they were given
        static (float X, float Y, float R, float B) Ink(Bx b)
        {
            if (b.Text == null || b.Wrap) return (b.X, b.Y, b.X + b.W, b.Y + b.H);
            float tw = System.Math.Min(b.W, Sheet.Wide(b.Text, b.Size, b.Bold) / 1.04f), x = b.Align < 0 ? b.X : b.Align > 0 ? b.X + b.W - tw : b.X + (b.W - tw) / 2, mid = b.Y + b.H / 2;
            return (x, mid - b.Size * 0.55f, x + tw, mid + b.Size * 0.55f);
        }
    }

    [Fact]
    public void NothingIsSaidToBeMissingBeforeFmHasAnswered()
    {
        foreach (bool ties in new[] { false, true })
        {
            var said = All(CompSitePlan.Build(new CompFacts { League = true, Knockout = ties }, 2061, 889)).Where(b => b.Text != null).Select(b => b.Text).ToList();
            Assert.DoesNotContain(said, s => s.StartsWith("No ") || s.StartsWith("Nobody") || s.EndsWith("not known"));
        }
        var after = All(CompSitePlan.Build(new CompFacts { League = true, Settled = true, NewsIn = true }, 2061, 889)).Select(b => b.Text).ToList();
        Assert.Contains("No table yet", after); Assert.Contains("No news yet", after); Assert.Contains("Transfers not known", after);
    }
    private static IEnumerable<Bx> All(Bx b) => (b.Kids ?? new()).SelectMany(k => All(k).Prepend(k));

    [Fact]
    public void EveryTeamOfTheTableIsThereAndNothingScrolls()
    {
        foreach (var (name, f) in Comps.All().Where(q => q.Item2.Table.Count > 0))
        {
            var t = CompSitePlan.Build(f, 2061, 889).Kids.First(k => k.Key == "table");
            Assert.Equal(f.Table.Count, All(t).Count(b => b.Badge != null));
            Assert.DoesNotContain(All(t), b => b.Scrolls);
        }
    }

    [Fact]
    public void ALeagueKeepsItsTransfersAndACupHasNone()
    {
        Assert.Equal(new[] { "banner", "deals", "leaders", "matches", "news", "table" }, Keys(Comps.League()));
        Assert.Equal(new[] { "banner", "leaders", "matches", "news", "table" }, Keys(Comps.Cup()));
        Assert.Equal(new[] { "banner", "leaders", "news", "ties" }, Keys(Comps.Knockout()));
        static string[] Keys(CompFacts f) => CompSitePlan.Build(f, 2061, 889).Kids.Select(k => k.Key).OrderBy(k => k).ToArray();
    }

    // Every link of the drawing is on the page, and only what the page answers to (CompSite.Clicked)
    [Fact]
    public void TheLinksAreThere()
    {
        var all = Comps.Pages().SelectMany(p => All(p.Item2)).Where(b => b.Do != null).Select(b => b.Do).Distinct().ToList();
        foreach (var go in new[] { "go:stages", "go:stats", "go:awards", "go:fixtures", "go:news", "tab:bosses", "tab:clubs", "news:0", "round:0" }) Assert.Contains(go, all);
        Assert.All(all, d => Assert.True(d.StartsWith("go:") || d.StartsWith("tab:") || d.StartsWith("news:") || d.StartsWith("round:") || d.StartsWith(MatchLinkRule.Do), d));
        Assert.All(Comps.Pages().SelectMany(p => All(p.Item2)).Where(b => b.Do != null), b => Assert.True(b.Lit, b.Do));
    }

    [Fact]
    public void TheNextMatchesAreOneRoundAndYoursIsAmongThem()
    {
        var f = new CompFacts { Us = new Named("Roda") };
        for (int i = 0; i < 12; i++) f.Games.Add(new CompGame { Home = new Named(i == 11 ? "Roda" : "A" + i), Away = new Named("B" + i), No = 4, Day = "9/10/2033", Time = $"{12 + i:00}:00" });
        f.Games.Add(new CompGame { Home = new Named("X"), Away = new Named("Y"), No = 5, Day = "16/10/2033" });
        var some = CompSitePlan.Some(f, false, 9);
        Assert.Equal(9, some.Count);
        Assert.Contains(some, g => g.Home.Name == "Roda");
        Assert.DoesNotContain(some, g => g.No == 5);
        Assert.Empty(CompSitePlan.Some(f, true, 9));
    }

    [Fact]
    public void YourOwnClubIsAlwaysAmongTheTransfers()
    {
        var f = new CompFacts();
        for (int i = 0; i < 18; i++) f.Deals.Add(new CompDeals { Team = new Named("T" + i), Ours = i == 15 });
        var some = CompSitePlan.Bought(f, 7);
        Assert.Equal(7, some.Count); Assert.True(some[^1].Ours);
        Assert.Empty(CompSitePlan.Bought(new CompFacts(), 7));
    }

    [Theory]
    [InlineData(6, 1, 0, 6)]
    [InlineData(9, 0, 0, 7)]
    [InlineData(9, 8, 2, 7)]
    [InlineData(9, 4, 1, 7)]
    [InlineData(1, 0, 0, 1)]
    public void TheStripHasTheRoundsAroundTheChosenOne(int all, int chosen, int from, int n) => Assert.Equal((from, n), CompSitePlan.OnStrip(all, chosen));

    [Fact]
    public void ANameWithoutRoomIsTheShortOneOfFms()
    {
        var n = new Named("Wolverhampton Wanderers") { Brief = "Wolves" };
        Assert.Equal(("Wolves", 13f), CompSitePlan.NameFor(n, 90, 13, false));
        Assert.Equal(("Wolverhampton Wanderers", 13f), CompSitePlan.NameFor(n, 300, 13, false));
        n.Brief = "";
        var (s, z) = CompSitePlan.NameFor(n, 120, 13, false);
        Assert.Equal("Wolverhampton Wanderers", s); Assert.True(Sheet.Wide(s, z) <= 120);
    }

    [Theory]
    [InlineData("9/10/2033", "9/10/2033", "9/10/2033", "Today, 9 Oct")]
    [InlineData("18/9/2033", "7/10/2033", "9/10/2033", "18 Sep to 7 Oct")]
    [InlineData("14/9/2033", "14/9/2033", "", "14 Sep")]
    public void DaysAreSaidShortly(string a, string b, string today, string said) =>
        Assert.Equal(said, CompSitePlan.Span(new[] { new CompGame { Day = a }, new CompGame { Day = b } }, today));

    [Fact]
    public void NarrowerScreensAndOtherStagesKeepFmsPage()
    {
        Assert.True(CompSitePlan.Fits(2061, 889)); Assert.False(CompSitePlan.Fits(1680, 889)); Assert.False(CompSitePlan.Fits(2061, 700));
        Assert.True(CompSitePlan.Can(Comps.League())); Assert.True(CompSitePlan.Can(Comps.Cup())); Assert.True(CompSitePlan.Can(Comps.Knockout()));
        Assert.False(CompSitePlan.Can(new CompFacts())); Assert.False(CompSitePlan.Can(new CompFacts { Knockout = true }));
    }

    // FM's own link is not there: no word on the page that does nothing
    [Fact]
    public void ALinkFmDoesNotHaveIsNotShown() =>
        Assert.DoesNotContain(All(CompSitePlan.Build(Comps.League(), 2061, 889)), b => b.Do?.StartsWith("go:") == true);

    [Theory]
    [InlineData("Roda JC Kerkrade enter the Second Round on 30/11/2033", "Enter in the Second Round, 30 Nov")]
    [InlineData("Barcelona enter the Round of 32 on 20/1/2026.", "Enter in the Round of 32, 20 Jan")]
    [InlineData("Roda JC Kerkrade enter the Third Round", "Enter in the Third Round")]
    [InlineData("Roda JC Kerkrade enter Second Round on 30/11/2033", "Enter in the Second Round, 30 Nov")]
    [InlineData("Roda were knocked out", "Roda were knocked out")]
    [InlineData(null, "")]
    public void YourPlaceIsSaidShortly(string s, string said) => Assert.Equal(said, CompSitePlan.Entry(s));

    [Theory]
    [InlineData("Goals", 0)]
    [InlineData("Average Possession", 1)]
    [InlineData("Expected Goals For", 2)]
    [InlineData("Expected Goals Against", 3)]
    [InlineData("Yellow Cards", 4)]
    [InlineData("Goals Conceded", 5)]
    [InlineData("Conceded", 5)]
    [InlineData("Red Cards", -1)]
    [InlineData("", -1)]
    public void TeamFiguresAreKnownByFmsHeading(string head, int place) => Assert.Equal(place, CompSitePlan.TeamFigure(head).Place);

    [Fact]
    public void ATieSaysWhoWentThrough()
    {
        double no = double.NaN;
        Assert.Equal(("2 - 1", "", (sbyte)1), CompSitePlan.Decided(2, 1, false, no, no, false, false));
        Assert.Equal(("2 - 1", "3 - 4 agg", (sbyte)-1), CompSitePlan.Decided(2, 1, true, 3, 4, false, false));
        Assert.Equal(("1 - 1", "on pens", (sbyte)-1), CompSitePlan.Decided(1, 1, false, no, no, false, true));
        Assert.Equal(("", "", (sbyte)0), CompSitePlan.Decided(no, no, false, no, no, false, false));
    }

    [Fact]
    public void AMatchInTwoOfFmsListsIsShownOnce()
    {
        CompGame G(string a, string b, string day) => new() { Home = new Named(a), Away = new Named(b), Day = day };
        Assert.Equal(2, CompSitePlan.Once(new[] { G("A", "B", "1/1/2030"), G("A", "B", "1/1/2030"), G("B", "A", "8/1/2030"), G("", "B", "1/1/2030") }).Count);
    }

    // The owner 23 Dec 14:19: his Champions League stayed FM's: a cup's table stands in an unnamed box
    [Fact]
    public void AnUnnamedBoxRoundTheTableIsLookedThrough()
    {
        Assert.True(CompSitePlan.Between("")); Assert.True(CompSitePlan.Between(null));
        Assert.False(CompSitePlan.Between("Container"));
        Assert.Equal("-\u00a341.5M", CompSitePlan.Minus("(\u00a341.5M)")); Assert.Equal("\u00a35M", CompSitePlan.Minus("\u00a35M"));
    }

    // 74 deals, and FM gave the clubs without their names: not "No transfers yet"
    [Fact]
    public void ClubsWithoutNamesAreNotNoTransfers()
    {
        var f = Comps.League(); f.Deals.Clear(); f.DealsIn = true; f.Deals.Add(new CompDeals());
        var all = All(CompSitePlan.Build(f, 2061, 889)).Select(b => b.Text).ToList();
        Assert.Contains("Transfers not known", all); Assert.DoesNotContain("No transfers yet", all);
    }

    // 0.14: "xG against" named the club with the most, beside lists that name the best
    [Fact]
    public void TheLeastExpectedAgainstIsNamedOnlyFromTheWholeList()
    {
        CompLead L(string n, string v) => new() { Who = new Named(n), Value = v };
        var rows = new System.Collections.Generic.List<CompLead> { L("Go Ahead Eagles", "12.79"), L("AZ", "4.85"), L("Ajax", "6.10") };
        Assert.Equal("AZ", CompSitePlan.Least(rows, 3).Who.Name);
        Assert.Null(CompSitePlan.Least(rows, 18));
    }
}
