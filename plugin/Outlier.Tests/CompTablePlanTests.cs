using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;

// Competition > Stages: every box inside the one it stands in, no line cut and every team in view, from 10 teams to 40, in the sizes the page
// can have; which stage FM's figures are asked for and when they are not shown; the matchday beside it.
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
        Assert.Equal(0x1FBF75u, CompTablePlan.Heat(10, v, false)); Assert.Equal(0xF08A8Du, CompTablePlan.Heat(10, v, true)); Assert.Equal(CompTablePlan.Heat(double.NaN, v, true), CompTablePlan.Heat(5.5, v, false));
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
}
