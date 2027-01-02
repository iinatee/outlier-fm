using System;
using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;

// Last Match > Player Statistics (LastMatchMenPlan) and the squad by area (SquadAreaPlan), on the players the previews have
public class LastMatchMenTests
{
    private static IEnumerable<(Bx B, float X, float Y)> All(Bx b, float x = 0, float y = 0)
    {
        x += b.X; y += b.Y; yield return (b, x, y); foreach (var k in b.Kids ?? new()) foreach (var q in All(k, x, y)) yield return q;
    }
    public static IEnumerable<object[]> Pages() => MatchMen.Pages().Concat(SquadAreas.Pages()).Select(p => new object[] { p.Item1, p.Item2 });

    [Theory, MemberData(nameof(Pages))]
    public void EveryWordHasItsRoomInsideThePage(string name, object page)
    {
        var p = (Bx)page; bool scrolls = All(p).Any(q => q.B.Scrolls);
        foreach (var (b, x, y) in All(p))
        {
            Assert.True(x >= -0.5f && x + b.W <= p.W + 12.5f && (scrolls || y + b.H <= p.H + 0.5f), $"{name}: {b.Text} at {x}, {y} is {b.W} x {b.H} in {p.W} x {p.H}");
            if (!string.IsNullOrEmpty(b.Text) && !b.Wrap) Assert.True(Sheet.Wide(b.Text, b.Size, b.Bold) <= b.W + 4, $"{name}: '{b.Text}' needs {Sheet.Wide(b.Text, b.Size, b.Bold)}, has {b.W}");
        }
        // no two words of a row over each other
        foreach (var (row, _, _) in All(p).Where(q => q.B.Kids != null))
        {
            var words = row.Kids.Where(k => !string.IsNullOrEmpty(k.Text) && !k.Wrap).Select(k => { float w = Sheet.Wide(k.Text, k.Size, k.Bold) * 0.86f, l = k.Align < 0 ? k.X : k.Align > 0 ? k.X + k.W - w : k.X + (k.W - w) / 2; return (k.Text, L: l, R: l + w, k.Y, B: k.Y + k.Size); }).ToList();
            for (int i = 0; i < words.Count; i++) for (int j = i + 1; j < words.Count; j++)
                Assert.False(words[i].L < words[j].R && words[j].L < words[i].R && words[i].Y < words[j].B && words[j].Y < words[i].B, $"{name}: '{words[i].Text}' lies on '{words[j].Text}'");
        }
    }

    [Fact]
    public void UsualAndMedianAreForAsManyMinutes()
    {
        var f = MatchMen.Facts(); var m = f.Us.Men.Find(q => q.No == 14); int i = ScoreRule.At("Pas");
        Assert.Equal(m.Season[i] * 33 / 90, LastMatchMenPlan.Usual(m, "Pas"), 3); Assert.Equal(f.Pool.Middle("MID", i).Value.Mid * 33 / 90, LastMatchMenPlan.Middle(f, m, "Pas").Value.Mid, 3);
        m.Season[^1] = 100; Assert.True(double.IsNaN(LastMatchMenPlan.Usual(m, "Pas")));      // hardly played this season
        m.Season = null; Assert.True(double.IsNaN(LastMatchMenPlan.Usual(m, "Pas")));
    }

    [Fact]
    public void NobodyIsRankedOnAFewMinutesOrAgainstAnotherLeague()
    {
        var f = MatchMen.Facts(); var shots = LastMatchMenPlan.Outfield[0].All[0]; var sub = f.Us.Men.Find(m => m.No == 11); var full = f.Us.Men.Find(m => m.No == 10);
        Assert.Null(LastMatchMenPlan.Rank(f, sub, shots)); Assert.True(LastMatchMenPlan.Rank(f, full, shots) > 90); f.Us.Ranked = false; Assert.Null(LastMatchMenPlan.Rank(f, full, shots)); Assert.Null(LastMatchMenPlan.Middle(f, full, "Sh"));
    }

    [Fact]
    public void LosingTheBallOftenRanksLow()
    {
        var f = MatchMen.Facts(); var m = f.Us.Men.Find(q => q.No == 10); var lost = LastMatchMenPlan.Outfield[1].All[2]; m.V[NowRule.Lost] = 30; int? many = LastMatchMenPlan.Rank(f, m, lost); m.V[NowRule.Lost] = 1; Assert.True(many < 10 && LastMatchMenPlan.Rank(f, m, lost) > 90);
    }

    [Theory]
    [InlineData(true, double.NaN, double.NaN, 90, 90)] [InlineData(true, double.NaN, 57d, 90, 57)] [InlineData(false, 57d, double.NaN, 90, 33)] [InlineData(false, 57d, 80d, 90, 23)] [InlineData(true, double.NaN, double.NaN, 104, 120)] [InlineData(false, double.NaN, double.NaN, 90, double.NaN)]
    public void MinutesPlayed(bool began, double on, double off, double last, double mins)
    {
        var m = new PastMan(); m.S.On = on; m.S.Off = off; m.S.No = 4; m.S.Pos = 1024; m.S.Total = 78; var q = LastMatchMenPlan.Man(m, began, last, null, "CM"); Assert.Equal(mins, q.Mins); Assert.Equal("MID", q.Part); Assert.Equal(7.8, q.Mark, 3);
    }

    [Fact]
    public void ThePartsGoFromTheBackAndThePageOpensWithTheBestRated()
    {
        var f = MatchMen.Facts(); Assert.Equal(new[] { "GK", "DEF", "MID", "ATT" }, LastMatchMenPlan.Parts(f.Us).Select(p => p.Part)); Assert.Equal(10, LastMatchMenPlan.Chosen(f).No);
        Assert.Equal("AM (C), 90 minutes, two goals", LastMatchMenPlan.Line(f.Us.Men.Find(m => m.No == 10))); f.Man = "11"; Assert.Equal(11, LastMatchMenPlan.Chosen(f).No);
    }

    [Fact]
    public void BeforeAnybodyHasPlayedEnoughThereIsAPageToo()
    {
        var f = SquadAreas.Facts(); foreach (var m in f.Men) m.Areas = null; Assert.Null(SquadAreaPlan.Chosen(f)); Assert.NotEmpty(SquadAreaPlan.Table(f, 1300).Kids); Assert.NotEmpty(SquadAreaPlan.Man(f, null, 500).Kids);
    }

    [Theory] [InlineData("Dist", 11800, 11.8)] [InlineData("Dist", 11.8, 11.8)] [InlineData("Pas", 120, 120)]
    public void DistanceIsInKilometres(string raw, double v, double km) => Assert.Equal(km, LastMatchMenPlan.Km(raw, v), 6);

    [Fact]
    public void EveryTileHasItsOwnName()      // 0.57.0: one without emptied the squad data
    {
        var f = SquadAreas.Facts(); var him = SquadAreaPlan.Chosen(f);
        foreach (var page in new[] { SquadAreaPlan.Table(f, 1300), SquadAreaPlan.Man(f, him, 500), SquadAreaPlan.Man(f, null, 500), new Bx().With(SquadAreaPlan.Heads(1300)), new Bx().With(SquadAreaPlan.ManBar(him, 500)), new Bx().With(SquadAreaPlan.ManBar(null, 500)) })
        { Assert.DoesNotContain(page.Kids, b => b.Key == null); Assert.Equal(page.Kids.Count, page.Kids.Select(b => b.Key).Distinct().Count()); }
        foreach (var (name, page) in MatchMen.Pages()) { Assert.DoesNotContain(page.Kids, b => b.Key == null); Assert.True(page.Kids.Count == page.Kids.Select(b => b.Key).Distinct().Count(), name); }
        var bare = new Bx().With(new Bx()).With(new Bx { Key = "a" }).With(new Bx()); Assert.Equal(2, bare.Called()); Assert.Equal(3, bare.Kids.Select(b => b.Key).Distinct().Count()); Assert.Equal(0, bare.Called());
        string cs = System.IO.File.ReadAllText(System.IO.Path.Combine(Root(), "plugin", "Outlier", "SquadArea.cs")); Assert.DoesNotContain("Show(SquadAreaPlan.ManBar", cs); Assert.DoesNotContain("Show(SquadAreaPlan.Heads", cs);
    }
    [Fact]
    public void GoalkeepersAreFirstWithTheirOwnNamesOverThemAndNoEmptyColumn()
    {
        var f = SquadAreas.Facts(); var t = SquadAreaPlan.Table(f, 1300); string Words(string key) => string.Join(" ", t.Kids.Find(b => b.Key == key).Kids.Where(b => b.Text != null).Select(b => b.Text)); Assert.Contains("Shot stopping", Words("heads")); Assert.DoesNotContain("Finishing", Words("heads")); Assert.Contains("Finishing", Words("partDEF")); Assert.DoesNotContain("Finishing", Words("partMID"));
        Assert.Equal(t.Kids.Find(b => b.Key == "partDEF").Y, SquadAreaPlan.Turn(f, t)); foreach (var m in f.Men.Where(m => m.Part == "GK" && m.Areas != null)) m.Areas = m.Areas.Select(a => a.Area == ScoreRule.Area.Handling ? (a.Area, a.Share, -1) : a).ToList(); t = SquadAreaPlan.Table(f, 1300); Assert.DoesNotContain("Handling", Words("heads")); Assert.Contains("Sweeping", Words("heads"));
        f.Men.RemoveAll(m => m.Part == "GK"); t = SquadAreaPlan.Table(f, 1300); Assert.Contains("Finishing", Words("heads")); Assert.DoesNotContain("Finishing", Words("partDEF")); Assert.Equal(-1, SquadAreaPlan.Turn(f, t));
    }
    private static string Root() { var d = new System.IO.DirectoryInfo(System.AppContext.BaseDirectory); while (d != null && !System.IO.Directory.Exists(System.IO.Path.Combine(d.FullName, "builder"))) d = d.Parent; return d.FullName; }
    [Fact]
    public void TheListStopsWhereNoPlayerIsCutInHalf()
    {
        var t = SquadAreaPlan.Table(SquadAreas.Facts(), 1300); var e = SquadAreaPlan.Edges(t); Assert.True(e.Length > 10); float head = SquadAreaPlan.HeadRow, most = e[^3] - 60;
        for (float over = 1; over < most; over += 7) foreach (int way in new[] { -1, 1 })
        {
            float d = SquadAreaPlan.Settle(e, over, way); Assert.InRange(d * way, 0, 38.5f); Assert.Contains(e, q => System.Math.Abs(q - over - d - head) < 0.6f);      // a line begins there, and it never goes back
        }
        float foot = SquadAreaPlan.Foot(e, most); Assert.InRange(foot, 0, 38); Assert.Equal(0, SquadAreaPlan.Settle(e, most + foot, 1)); Assert.Equal(0, SquadAreaPlan.Settle(e, 0, 1)); Assert.Equal(0, SquadAreaPlan.Settle(e, -50, 1));
        Assert.NotEmpty(SquadAreaPlan.ManBar(null, 500).Kids);
    }
    [Fact]
    public void EveryFigureOfTheDataScoreHasItsWords() { foreach (var g in ScoreRule.Figs) Assert.True(SquadAreaPlan.Figure.ContainsKey(g.Key), g.Key); }

    [Theory] [InlineData(0.68, 'p', "68%")] [InlineData(68.2, 'p', "68%")] [InlineData(0, 'p', "0%")] [InlineData(0.12, '+', "+0.12")] [InlineData(-0.12, '+', "-0.12")] [InlineData(double.NaN, 'n', "-")]
    public void HowAFigureIsWritten(double v, char how, string s) => Assert.Equal(s, SquadAreaPlan.Said(v, how));

    [Fact]
    public void AreasAreThoseOfThePositionAmongThePartOfTheTeam()
    {
        var f = SquadAreas.Facts(); var back = f.Men.Find(m => m.P.Name == "Gilberto"); Assert.Equal(-1, back.At(ScoreRule.Area.Crossing)); Assert.InRange(back.At(ScoreRule.Area.Air), 1, 99);
        // where it doesn't count for the position the figure is there, faded; a dash only where there is none
        Assert.InRange(back.Beside[ScoreRule.Area.Crossing], 1, 99); foreach (var m in f.Men.Where(m => m.Areas != null && m.Part != "GK")) Assert.Equal(9, m.Beside.Count + m.Areas.Count(a => a.Area != ScoreRule.Area.Discipline)); Assert.All(f.Men.Where(m => m.Part == "GK"), m => Assert.Empty(m.Beside));
        var line = SquadAreaPlan.Table(f, 1300).Kids.Find(b => b.Key == "man" + back.Id); Assert.DoesNotContain(line.Kids, b => b.Text == "-"); int cr = back.Beside[ScoreRule.Area.Crossing]; Assert.Contains(line.Kids, b => b.Text == cr.ToString() && !b.Bold);
        Assert.Null(f.Men.Find(m => m.Mins < 300).Areas); Assert.NotEqual("Aleksandar Spasojevi\u0107", SquadAreaPlan.Chosen(f).P.Name); Assert.Equal(new[] { "GK", "DEF", "MID", "ATT" }, SquadAreaPlan.Parts(f).Select(p => p.Part));
    }
}
