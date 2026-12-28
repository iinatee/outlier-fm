using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;

// The opposition report as one page: every box inside the one it stands in and no tile over another, for a team with everything, one
// FM says nothing of and one whose words are longer than any likely, at the sizes the page can have; the names on the pitch whole; and
// what is made of FM's own words.
public class ReportPlanTests
{
    public static IEnumerable<object[]> Sizes() => new[] { new object[] { 2061.5f, 733f }, new object[] { 2061.5f, 703f }, new object[] { 2257.5f, 702.8f }, new object[] { 1900f, 620f }, new object[] { 2061f, 889f }, new object[] { 2560f, 1000f } };

    [Theory, MemberData(nameof(Sizes))]
    public void EveryBoxIsInsideItsParentAndThePageIsFull(float w, float h)
    {
        int n = 0;
        foreach (var (name, page) in Reports.Pages(w, h))
        {
            n++;
            Inside(name, page, page.W, page.H);
            Assert.InRange(page.Kids.Max(k => k.Y + k.H), h - 16, h - 8);
            Assert.InRange(page.Kids.Max(k => k.X + k.W), w - 20, w - 12);
            Assert.Equal(6, page.Kids.Select(k => k.Key).Distinct().Count());
            foreach (var a in page.Kids) foreach (var b in page.Kids)
                if (a != b) Assert.False(a.X < b.X + b.W && b.X < a.X + a.W && a.Y < b.Y + b.H && b.Y < a.Y + a.H, $"{name}: {a.Key} and {b.Key}");
        }
        Assert.Equal(6, n);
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
    public void OnThePitchEveryNameIsWholeAndNobodyLiesOverAnother(float w, float h)
    {
        foreach (var (name, page) in Reports.Pages(w, h))
        {
            var pitch = page.Kids.First(k => k.Key == "eleven").Kids.First(k => k.Fill == Olr.Pitch);
            var names = pitch.Kids.Where(k => k.Text != null && k.Bold && k.Ink == Sheet.White).ToList();
            if (names.Count == 0) continue;
            Assert.Equal(11, names.Count);
            Assert.All(names, t => Assert.True(Sheet.Wide(t.Text, t.Size, true) <= t.W + 0.5f && t.Size >= 9.5f, $"{name} {w}x{h}: {t.Text} at {t.Size} in {t.W}"));
            // pictures and grounds: what stands on the pitch for each man
            var on = pitch.Kids.Where(k => k.Face != null || k.Fill == 0x0C1818 || k.Icon != null).ToList();
            for (int i = 0; i < on.Count; i++) for (int j = 0; j < i; j++)
            {
                var (a, b) = (on[i], on[j]);
                Assert.False(a.X < b.X + b.W - 0.6f && b.X < a.X + a.W - 0.6f && a.Y < b.Y + b.H - 0.6f && b.Y < a.Y + a.H - 0.6f, $"{name} {w}x{h}: boxes {i} and {j} at {a.X:0},{a.Y:0} {a.W:0}x{a.H:0} and {b.X:0},{b.Y:0} {b.W:0}x{b.H:0}");
            }
        }
    }

    // A one-line text fits its box; one past its smallest size is said whole in a tooltip over it
    [Theory, MemberData(nameof(Sizes))]
    public void NoLineIsCutWithoutATooltip(float w, float h)
    {
        foreach (var (name, page) in Reports.Pages(w, h)) Look(name, page, page.Tip != null);
        void Look(string at, Bx b, bool told)
        {
            foreach (var k in b.Kids ?? new())
            {
                bool tip = told || k.Tip != null;
                if (k.Text != null && !k.Wrap && !k.Narrow && !tip) Assert.True(Sheet.Wide(k.Text, k.Size, k.Bold) / 1.04f <= k.W + 1, $"{at}: \"{k.Text}\" at {k.Size} in {k.W}");
                if (k.Text != null && k.Wrap) Assert.True(ReportPlan.High(ReportPlan.Lines(k.Text, k.Size, k.W, k.Bold), k.Size) <= k.H + 1.5f, $"{at}: \"{k.Text}\" wraps past {k.H}");
                Look(at + "/" + (k.Key ?? k.Text ?? "box"), k, tip);
            }
        }
    }

    [Fact]
    public void NothingIsSaidToBeMissingBeforeFmHasAnswered()
    {
        var page = ReportPlan.Build(new ReportFacts(), 2061, 733);
        var said = All(page).Where(b => b.Text != null).Select(b => b.Text).ToList();
        Assert.DoesNotContain(said, s => s.StartsWith("No ") || s.StartsWith("None") || s.StartsWith("Nobody") || s.StartsWith("FM has no"));
        said = All(ReportPlan.Build(new ReportFacts { Settled = true }, 2061, 733)).Where(b => b.Text != null).Select(b => b.Text).ToList();
        Assert.Contains("Nobody out or doubtful", said);
        Assert.Contains("FM has no expected team for them yet", said);
    }
    private static IEnumerable<Bx> All(Bx b) => (b.Kids ?? new()).SelectMany(k => All(k).Prepend(k));

    [Fact]
    public void ScreensNarrowerThanAnUltrawideKeepFmsTiles()
    {
        Assert.True(ReportPlan.Fits(2061, 733));
        Assert.True(ReportPlan.Fits(2257.5f, 702.8f));
        Assert.False(ReportPlan.Fits(1680, 733));    // 16:9
        Assert.False(ReportPlan.Fits(2061, 500));
    }

    [Theory]
    [InlineData("Nahuel L\u00f3pez out (foot stress fracture)", "Nahuel L\u00f3pez", 1, "Out, foot stress fracture")]
    [InlineData("Elmo van de Beld doubtful (partially torn groin)", "Elmo van de Beld", 2, "Doubtful, partially torn groin")]
    [InlineData("Khvicha Kvaratskhelia is suspended.", "Khvicha Kvaratskhelia", 1, "Suspended")]
    [InlineData("7 Players Suspended", "7 Players Suspended", 0, "")]
    [InlineData("Morale is high", "Morale is high", 0, "")]
    public void TeamNewsIsReadAsWhoAndWhy(string text, string who, int state, string why)
    {
        var a = ReportPlan.Read(text, "");
        Assert.Equal((who, state, why), (a.Name, a.State, a.Why));
    }

    // On Home it stood behind a red cross as if it were a player, and kept the injured from being listed (0.46.1)
    [Fact]
    public void NoTeamNewsIsNobodyAndTheInjuredTheNewsLeavesOutAreAdded()
    {
        Assert.Null(ReportPlan.Read("No team news", "")); Assert.Null(ReportPlan.Read("No news.", null));
        Assert.Equal("Noah News", ReportPlan.Read("Noah News out (cold)", "").Name);
        var hurt = new[] { new Absent { Name = "William Saliba", Why = "Out 1 - 2 days", State = 1 }, new Absent { Name = "Ben White", State = 1 }, new Absent { Name = "" } };
        var none = new List<Absent>(); ReportPlan.Add(none, hurt); Assert.Equal(new[] { "William Saliba", "Ben White" }, none.Select(a => a.Name));
        var news = new List<Absent> { new() { Name = "Saliba", State = 2, Why = "Doubt" } }; ReportPlan.Add(news, hurt);
        Assert.Equal(new[] { "Saliba", "Ben White" }, news.Select(a => a.Name));
        var many = new List<Absent> { ReportPlan.Read("2 Players Injured", "William Saliba, Ben White") }; ReportPlan.Add(many, hurt); Assert.Single(many);
    }

    [Fact]
    public void AnEmptyLineOfTeamNewsIsNobody() { Assert.Null(ReportPlan.Read("", "")); Assert.Null(ReportPlan.Read(null, null)); }

    [Theory]
    [InlineData("40% - Pld 254", "40%", "254")]
    [InlineData("38.5% - Pld 1,254", "38.5%", "1,254")]
    [InlineData("", "", "")]
    [InlineData("-", "", "")]
    public void TheManagersRecordIsAShareAndItsGames(string s, string won, string games) => Assert.Equal((won, games), ReportPlan.Ratio(s));

    [Theory]
    [InlineData("Pas %", "Pass Completion Ratio %", "Pass %")]
    [InlineData("Tck %", "Tackles Won Ratio %", "Tackles won %")]
    [InlineData("Gls/Gm", "Goals per Game", "Goals")]
    [InlineData("NP-xG/90", "Non-Penalty Expected Goals per 90 minutes", "xG, no pens")]
    [InlineData("Conc/90", "Goals Conceded per 90 minutes", "Conceded")]
    [InlineData("xGA/90", "Expected Goals Against per 90 minutes", "xG against")]
    [InlineData("Sh/90", "Shots per 90 minutes", "Shots")]
    [InlineData("SoT %", "Shots on Target Ratio %", "On target %")]
    [InlineData("Drb/90", "Dribbles per 90 minutes", "Drb")]
    public void TheWheelsNamesAreShort(string shortly, string whole, string called) => Assert.Equal(called, ReportPlan.Called(shortly, whole));

    [Fact]
    public void FmsSummaryIsAHeadingAndItsPoints()
    {
        var (head, good, points) = ReportPlan.Told("N.E.C. Nijmegen are performing below average statistically. N.E.C. Nijmegen: Takes a high number of shots per 90 minutes compared to average. Has a higher xG conceded per 90 minutes than average.", "N.E.C. Nijmegen");
        Assert.Equal("Below average", head);
        Assert.Equal(-1, good);
        Assert.Equal(new[] { "Takes a high number of shots", "Concedes more xG than average" }, points);
    }

    [Fact]
    public void ASentenceOfAnotherKindIsKeptAsItIs()
    {
        var (head, _, points) = ReportPlan.Told("There is not enough data yet.", "FC Groningen");
        Assert.Equal("", head);
        Assert.Equal(new[] { "There is not enough data yet" }, points);
        Assert.Empty(ReportPlan.Told(null, null).Points);
    }

    [Fact]
    public void TheMatchIsTheOneWithUsElseTheirNext()
    {
        var f = new ReportFacts { Us = new Named("Roda JC Kerkrade") };
        Game G(string opp, bool over) => new() { Opp = new Named(opp), Over = over };
        f.Games.AddRange(new[] { G("Roda JC Kerkrade", true), G("NAC", false), G("Roda JC Kerkrade", false) });
        Assert.Same(f.Games[2], f.Match);
        f.Games.RemoveAt(2);
        Assert.Same(f.Games[1], f.Match);
        f.Games.RemoveAt(1);
        Assert.Null(f.Match);
    }

    [Theory]
    [InlineData(1, "They won 2 - 1")]
    [InlineData(0, "Drew 2 - 1")]
    [InlineData(-1, "You won 1 - 2")]
    public void TheLastMeetingSaysWhoWon(int result, string said) => Assert.Equal(said, ReportPlan.Ended(new Game { Score = "2 - 1", Result = result }));

    [Fact]
    public void FixturesShowAboutThreePlayedAndFillTheirRows()
    {
        List<Game> L(int past, int next) => Enumerable.Range(0, past + next).Select(i => new Game { Over = i < past }).ToList();
        Assert.Equal((3, 6), Count(ReportPlan.Listed(L(6, 12), 9)));
        Assert.Equal((7, 2), Count(ReportPlan.Listed(L(10, 2), 9)));
        Assert.Equal((1, 8), Count(ReportPlan.Listed(L(1, 12), 9)));
        Assert.Equal((2, 1), Count(ReportPlan.Listed(L(2, 1), 9)));
        static (int, int) Count(List<Game> l) => (l.Count(g => g.Over), l.Count(g => !g.Over));
    }
}
