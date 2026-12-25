using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;

// Competition > Stages: every box inside the one it stands in, no line cut and every team in view, from 10 teams to 40, in the sizes the page
// can have; which stage FM's figures are asked for and when they are not shown; the matchday beside it.
[Collection("the scale")]      // compares colours of the chosen set, which ScaleTests changes
public class CompTablePlanTests
{
    public static IEnumerable<object[]> Sizes() => new[] { new object[] { 2061f, 889f }, new object[] { 2257.5f, 859f }, new object[] { 1980f, 760f }, new object[] { 2560f, 1000f } };

    [Theory, MemberData(nameof(Sizes))]
    public void EveryBoxIsInsideItsParentAndNoLineIsCut(float w, float h)
    {
        foreach (var (name, page) in Comps.TablePages(w, h)) Inside(name, page, w, h);
        void Inside(string at, Bx b, float iw, float ih)
        {
            foreach (var k in b.Kids ?? new())
            {
                string here = $"{at}/{k.Key ?? k.Text ?? "box"}";
                Assert.True(k.W > 0 && k.H > 0 && k.X >= -1.5f && k.Y >= -1.5f && k.X + k.W <= iw + 1.5f && k.Y + k.H <= ih + 1.5f, $"{here}: {k.X},{k.Y} {k.W}x{k.H} in {iw}x{ih}");
                if (k.Text != null && !k.Narrow) Assert.True(Sheet.Wide(k.Text, k.Size, k.Bold) / 1.04f <= k.W + 1, $"{here} at {k.Size} in {k.W}");
                Inside(here, k, k.Edge != null ? k.W - 2 : k.W, k.Edge != null ? k.H - 2 : k.H);
            }
        }
    }

    [Theory, MemberData(nameof(Sizes))]
    public void NothingOverlapsAndEveryTeamIsThere(float w, float h)
    {
        foreach (var (name, t) in Comps.Tables())
        {
            var a = CompTablePlan.Tile(w, h); var b = CompTablePlan.Beside(w, h);
            Assert.True(a.X + a.W < b.X && b.W > 560, name);
            foreach (var page in new[] { CompTablePlan.Table(t, a.W - 2, a.H - 56), CompTablePlan.Lists(t, b.W, b.H) })
            {
                Clear(name, page.Kids ?? new());
                foreach (var row in (page.Kids ?? new()).Where(k => k.Key.StartsWith("row"))) Clear($"{name} {row.Key}", row.Kids.Where(k => k.Text != null || k.Badge != null || k.Kids != null).ToList());
            }
            var rows = (CompTablePlan.Table(t, a.W - 2, a.H - 56).Kids ?? new()).Count(k => k.Key.StartsWith("row"));
            Assert.Equal(t.F.Table.Count, rows);
        }
        // across only: a line of text is a little taller than the narrowest rows
        static void Clear(string at, List<Bx> all)
        {
            foreach (var x in all) foreach (var y in all)
                if (x != y) Assert.False(x.X + 0.5f < y.X + y.W && y.X + 0.5f < x.X + x.W && x.Y + 0.5f < y.Y + y.H && y.Y + 0.5f < x.Y + x.H, $"{at}: {x.Key ?? x.Text} ({x.X} {x.W}) and {y.Key ?? y.Text} ({y.X} {y.W})");
        }
    }

    // 0.14's log and FM's own statistics page: a stage's figures go by FM's number for the stage. All of a cup's would have its qualifying rounds
    [Fact]
    public void FiguresAreAskedForTheShownStageOnly()
    {
        Assert.Equal(-1, CompTablePlan.StageFor("", new (string, int)[0]));
        Assert.Equal(-1, CompTablePlan.StageFor("League", new[] { ("All Stages", -1) }));
        Assert.Equal(0, CompTablePlan.StageFor("League", new[] { ("Overall", -1), ("Regular", 0) }));
        var cup = new[] { ("All Stages", -1), ("Qualifying", 0), ("League Phase", 3), ("Final", 8) };
        Assert.Equal(3, CompTablePlan.StageFor("League Phase", cup));
        Assert.Equal(-2, CompTablePlan.StageFor("Group A", cup));
        Assert.Equal(-2, CompTablePlan.StageFor("", cup));
        Assert.True(CompTablePlan.SameTeams(new[] { "A", "B", "C" }, new[] { "A", "B" }));
        Assert.False(CompTablePlan.SameTeams(new[] { "A", "B", "C" }, new[] { "A", "B", "Q" }));
        Assert.False(CompTablePlan.SameTeams(new[] { "A", "B", "C" }, new string[0]));
    }

    [Theory]
    [InlineData("LDDW", 1, 1, 0, "DW")]      // two qualifying matches before the two of the table
    [InlineData("WWLL", 2, 0, 0, "WW")]      // the newest first
    [InlineData("WLWDL", 3, 2, 2, "WLWDL")]
    [InlineData("WLWDLW", 3, 2, 2, "LWDLW")]
    [InlineData("WW", 0, 0, 0, "")]
    [InlineData("", 1, 1, 0, "")]
    public void FormIsTheTablesOwn(string all, int w, int d, int l, string said) => Assert.Equal(said, CompTablePlan.Last(all, w, d, l));

    [Fact]
    public void FiguresAreReadAndColouredByRank()
    {
        Assert.Equal(12.4, CompTablePlan.Figure("12,4")); Assert.Equal(57, CompTablePlan.Figure("57%")); Assert.True(double.IsNaN(CompTablePlan.Figure("-")));
        Assert.Equal("+4.7", CompTablePlan.One(4.7, true)); Assert.Equal("0.0", CompTablePlan.One(-0.01, true)); Assert.Equal("-", CompTablePlan.One(double.NaN));
        var v = new double[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10 };
        Assert.Equal(Scale.Attributes.At(7), CompTablePlan.Heat(10, v, false)); Assert.Equal(0xF08A8Du, CompTablePlan.Heat(10, v, true)); Assert.Equal(CompTablePlan.Heat(double.NaN, v, true), CompTablePlan.Heat(5.5, v, false));
    }

    [Fact]
    public void TheMatchdayIsWholeAndNoMore()
    {
        CompGame G(string day, int no, bool over = false, string time = "20:00") => new() { Home = new Named("A" + day + time), Away = new Named("B"), Day = day, No = no, Over = over, Time = time, Score = over ? "1 - 0" : "" };
        var games = new[] { G("9/10/2033", 8), G("7/10/2033", 8), G("9/10/2033", 8, false, "14:30"), G("16/10/2033", 9), G("20/11/2033", 8), G("18/9/2033", 7, true), G("16/9/2033", 7, true), G("4/9/2033", 6, true) };
        var next = CompTablePlan.Round(games, false); var last = CompTablePlan.Round(games, true);
        Assert.Equal(3, next.Count); Assert.Equal("Matchday 8, 7 to 9 Oct", CompTablePlan.When(next)); Assert.Equal("14:30", next[1].Time);
        Assert.Equal(2, last.Count); Assert.Equal("16/9/2033", last[0].Day);
        // over the end of a month, and one day alone
        Assert.Equal(2, CompTablePlan.Round(new[] { G("30/9/2033", 0), G("1/10/2033", 0) }, false).Count);
        Assert.Equal("30 Sep to 1 Oct", CompTablePlan.When(new[] { G("30/9/2033", 0), G("1/10/2033", 0) }));
        Assert.Equal("Tue 18 Oct", CompTablePlan.When(new[] { G("18/10/2033", 0) }));
        Assert.Equal("", CompTablePlan.When(new CompGame[0]));
    }

    // ---- a round of ties (Nathan 23 Dec 16:02: the domestic cups) --------------------------------------------------------------------------------

    [Theory, MemberData(nameof(Sizes))]
    public void EveryTieIsInViewAndNoneLiesOverAnother(float w, float h)
    {
        foreach (var (name, t) in Comps.Rounds())
        {
            var a = CompTablePlan.Tile(w, h);
            var page = CompTiesPlan.Ties(t, a.W - 2, a.H - 56);
            Assert.Equal(t.F.Rounds[0].Ties.Count, page.Kids.Count(k => k.Key.StartsWith("tie")));
            foreach (var x in page.Kids) foreach (var y in page.Kids)
                if (x != y) Assert.False(x.X + 0.5f < y.X + y.W && y.X + 0.5f < x.X + x.W && x.Y + 0.5f < y.Y + y.H && y.Y + 0.5f < x.Y + x.H, $"{name}: {x.Key} and {y.Key}");
        }
    }

    // 0.15's log: FM gave none of the KNVB Beker's 27 ties a day; its fixtures have them, day by day
    [Fact]
    public void ATieNotPlayedYetGetsItsDayFromTheFixtures()
    {
        var q = new CompTie { Home = new("Hoek"), Away = new("Blauw Geel '38") };
        CompGame G(string a, string b, string day, bool over = false) => new() { Home = new(a), Away = new(b), Day = day, Time = "20:00", Over = over, Round = "First Round" };
        CompSitePlan.Dated(q, new[] { G("Hoek", "HBS", "24/10/2033"), G("Hoek", "Blauw Geel '38", "1/9/2033", true), G("Hoek", "Blauw Geel '38", "25/10/2033") });
        Assert.Equal(("25/10/2033", "20:00"), (q.Day, q.Time));
        Assert.Equal("First Round", CompSitePlan.Called(new[] { q }, new[] { G("Hoek", "Blauw Geel '38", "25/10/2033") }));
        Assert.Equal("", CompSitePlan.Called(new[] { q }, new[] { G("Hoek", "HBS", "25/10/2033") }));
    }

    [Fact]
    public void YourPlaceInTheRoundIsSaid()
    {
        CompFacts F(CompTie q, string yours = "") { var f = new CompFacts { Yours = yours }; var r = new CompRound(); r.Ties.Add(q); f.Rounds.Add(r); return f; }
        CompTie Q(bool ours, bool home, bool over, int won) => new() { Home = new("A"), Away = new("B"), Ours = ours, HomeIsOurs = home, Over = over, Won = (sbyte)won };
        Assert.Equal("enter in the Second Round, 30 Nov", CompTiesPlan.Yours(F(Q(false, false, false, 0), "Enter in the Second Round, 30 Nov")));
        Assert.Equal("are through", CompTiesPlan.Yours(F(Q(true, true, true, 1))));
        Assert.Equal("are through", CompTiesPlan.Yours(F(Q(true, false, true, -1))));
        Assert.Equal("are out", CompTiesPlan.Yours(F(Q(true, false, true, 1))));
        Assert.Equal("", CompTiesPlan.Yours(F(Q(true, true, false, 0), "Enter in the First Round")));
    }

    // A tie with a side nobody can name (a replay still to be played) is FM's to show
    [Fact]
    public void ARoundWithAnUnknownSideIsLeftToFm()
    {
        var f = Comps.Rounds().First().Item2.F;
        Assert.True(CompTiesPlan.Can(f));
        f.Rounds[0].Ties[3].Away = new Named();
        Assert.False(CompTiesPlan.Can(f));
    }

    [Fact]
    public void ResultsAreTheLatestDaysFirstWithoutTheTiesShown()
    {
        var f = Comps.Rounds().Single(r => r.Item1 == "late").Item2.F;
        f.Games.Add(new CompGame { Home = new("Roda JC Kerkrade"), Away = new("FC Twente"), Score = "3 - 1", Over = true, Day = "7/2/2034" });
        Assert.Equal(new[] { "18/1/2034", "17/1/2034", "30/11/2033" }, CompTiesPlan.Played(f).Select(d => d.Day));
    }

    // Where FM has no figures of a stage alone (the Champions League in 0.15), each team's last and next match take the room
    [Fact]
    public void EachTeamsLastAndNextMatchAreFound()
    {
        var t = Comps.Tables().Single(x => x.Item1 == "near").Item2;
        Assert.True(CompTablePlan.Nears(t.F));
        var team = t.F.Table[0].Team;
        Assert.True(CompTablePlan.Match(t.F, team, true).Over);
        Assert.False(CompTablePlan.Match(t.F, team, false).Over);
        t.F.Games.Clear();
        Assert.False(CompTablePlan.Nears(t.F));
    }
}
