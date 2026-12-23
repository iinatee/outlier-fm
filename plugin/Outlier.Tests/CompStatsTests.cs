using System;
using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;
using static Outlier.CompStatsRule;

// Competition > Stats: every box inside the one it stands in and no line cut, on every page and tab, in the sizes the page can have; FM's figures known
// by their names and none of them lost; minutes, places by chances and percentiles worked out right; what a click does.
public class CompStatsTests
{
    public static IEnumerable<object[]> Sizes() => new[] { new object[] { 2061f, 889f }, new object[] { 2257.5f, 859f }, new object[] { 1980f, 760f }, new object[] { 2560f, 1000f } };

    [Theory, MemberData(nameof(Sizes))]
    public void EveryBoxIsInsideItsParentAndNoLineIsCut(float w, float h)
    {
        foreach (var (name, page) in Stats.Pages(w, h)) Inside(name, page, w, h);
        void Inside(string at, Bx b, float iw, float ih)
        {
            foreach (var k in b.Every())
            {
                bool inside = k.W > 0 && k.H > 0 && k.X >= -1.5f && k.Y >= -1.5f && k.X + k.W <= iw + 1.5f && (b.Scrolls || k.Y + k.H <= ih + 1.5f);
                if (!inside) Assert.Fail($"{at}/{k.Key ?? k.Text ?? "box"}: {k.X},{k.Y} {k.W}x{k.H} in {iw}x{ih}");
                if (k.Text != null && !k.Narrow && !k.Wrap && Sheet.Wide(k.Text, k.Size, k.Bold) / 1.04f > k.W + 1) Assert.Fail($"{at}: '{k.Text}' at {k.Size} in {k.W}");
                if (k.Text != null) Assert.True(k.H >= k.Size * 1.4f, $"{at}: '{k.Text}' is {k.H} high at {k.Size}");
                Inside(k.Key == null ? at : at + "/" + k.Key, k, k.Edge != null ? k.W - 2 : k.W, k.Edge != null ? k.H - 2 : k.H);
            }
        }
    }

    [Theory, MemberData(nameof(Sizes))]
    public void NoTwoTextsOfAHeadOrAGraphOverlap(float w, float h)
    {
        foreach (var (name, f, v) in Stats.All())
        {
            if (name.StartsWith("long")) continue;
            foreach (var t in CompStatsPlan.Build(f, v, w, h).Kids.Where(k => k.Key is "bar" or "play" or "boxes" or "graph" or "results" or "leaders" or "figures"))
            {
                var all = new List<(string, float L, float T, float R, float B)>();
                void Go(Bx b, float x, float y) { foreach (var k in b.Kids ?? new()) { if (k.Scrolls) continue; if (!string.IsNullOrEmpty(k.Text)) all.Add(Ink(k, x + k.X, y + k.Y)); Go(k, x + k.X, y + k.Y); } }
                Go(t, 0, 0);
                for (int i = 0; i < all.Count; i++) for (int j = i + 1; j < all.Count; j++)
                {
                    var (s, l, o, r, u) = all[i]; var (s2, l2, o2, r2, u2) = all[j];
                    Assert.False(l < r2 - 1 && r > l2 + 1 && o < u2 - 1 && u > o2 + 1, $"{name}/{t.Key} at {w}x{h}: '{s}' and '{s2}'");
                }
            }
        }
        static (string, float, float, float, float) Ink(Bx k, float x, float y)
        {
            float w = Math.Min(k.W, k.Wrap ? k.W : Sheet.Wide(k.Text, k.Size, k.Bold) / 1.06f), hh = k.Size * 0.9f, l = k.Align < 0 ? x : k.Align > 0 ? x + k.W - w : x + (k.W - w) / 2, m = y + k.H / 2;
            return (k.Text, l, m - hh / 2, l + w, m + hh / 2);
        }
    }

    [Theory]
    [InlineData("Goals", "goals", false)]
    [InlineData("Goals per 90", "goals", true)]
    [InlineData("Expected Goals per 90 minutes", "xg", true)]
    [InlineData("Non-Penalty xG", "npxg", false)]
    [InlineData("Shots On Target %", "sotp", false)]
    [InlineData("Average Possession", "poss", false)]
    [InlineData("Player of the Match", "pom", false)]
    [InlineData("Tackles/90", "tckall", true)]
    [InlineData("Expected Goals Against", "xga", false)]
    public void FigureIsKnownByItsName(string name, string key, bool per90)
    {
        var (fig, per) = Know(name);
        Assert.Equal((key, per90), (fig.Key, per));
    }

    [Fact]
    public void NoFigureOfFmsIsLost()
    {
        foreach (var (name, f, _) in Stats.All()) foreach (bool teams in new[] { false, true })
        {
            var v = new CsPick { Page = 2, FigTeams = teams };
            var shown = new HashSet<string>();
            foreach (string t in CompStatsPlan.TabsOf(f, v)) { v.Tab = t; shown.UnionWith(CompStatsPlan.Columns(f, v).Select(c => c.F.Key)); }
            Assert.Empty(f.Book(teams).Figs.Keys.Except(shown).Select(k => name + " " + k));
        }
        var (strange, _) = Know("Shots From Outside The Box");
        Assert.StartsWith("fm:", strange.Key); Assert.Equal(Attack, strange.Tab); Assert.True(strange.Plain);
        Assert.Null(Know("").Fig); Assert.Null(Know("Expected Goals Underperformance").Fig);
    }

    [Fact]
    public void MinutesFollowFromATotalAndAPer90()
    {
        Assert.Equal(404, Minutes(7, 7 * 90 / 404.0));
        Assert.True(double.IsNaN(Minutes(0, 0)) && double.IsNaN(Minutes(double.NaN, 1)));
        var p = new CsPlayer { Minutes = 404 }; p.V["xg"] = 2.86;
        Assert.Equal("0.64", Say(Value(p, Of("xg"), true), Of("xg"), true)); Assert.Equal("2.86", Say(Value(p, Of("xg"), false), Of("xg"), false));
        Assert.Equal(7, Games(Enumerable.Repeat(630.0, 11))); Assert.True(double.IsNaN(Games(new double[0])));
    }

    [Fact]
    public void PlacesByChancesAreTheDrawings()
    {
        var f = Stats.League(); var place = ByChances(f.Teams);
        Assert.Equal(new[] { 3, 1, 2, 6, 8, 4 }, f.Teams.Take(6).Select(t => place[t]));
        Assert.Equal(("2 above", "as expected", "8 below"), (Gap(2), Gap(-1), Gap(-8)));
        Assert.Equal(("+0.90", "\u22120.13", "0.00"), (Signed(0.9, 2), Signed(-0.13, 2), Signed(-0.001, 2)));
    }

    [Fact]
    public void PercentileIsAmongEnoughOfTheSameAndTheRightWayRound()
    {
        var g = Enumerable.Range(1, 21).Select(i => (double)i).ToArray();
        Assert.True(Percentile(21, g, false) > 95 && Percentile(21, g, true) < 5 && Percentile(11, g, false) == 50);
        Assert.Null(Percentile(3, g.Take(4).ToArray(), false)); Assert.Null(Percentile(double.NaN, g, false));
    }

    [Fact]
    public void FmsPlainNumbersAreCheckedAgainstWhatItWrites()
    {
        Assert.Equal(1, CompStatsPlan.Unit(new[] { (17.42, 17.4201), (3.0, 3.0) }));
        Assert.Equal(100, CompStatsPlan.Unit(new[] { (67.0, 0.6712), (44.0, 0.44) }));
        Assert.True(double.IsNaN(CompStatsPlan.Unit(new[] { (67.0, 5.0) })));
        Assert.Equal(1, CompStatsPlan.Unit(new[] { (0.0, 0.0) }));
        Assert.Equal((1204.0, 67.0, -0.4, 10.4), (CompStatsPlan.Number("1,204"), CompStatsPlan.Number("67%"), CompStatsPlan.Number("\u22120.4"), CompStatsPlan.Number("10.4km")));
        Assert.True(double.IsNaN(CompStatsPlan.Number("-")) && double.IsNaN(CompStatsPlan.Number("")));
    }

    [Fact]
    public void TheStageWithTheTableIsShownFirst()
    {
        var s = new[] { ("Third Qualifying Round", 3), ("League Phase", 6), ("All stages", -1) };
        Assert.Equal(6, CompStatsPlan.StageOf(s, "League Phase", true)); Assert.Equal(-1, CompStatsPlan.StageOf(s, "League Phase", false));
        Assert.Equal(0, CompStatsPlan.StageOf(new[] { ("Eredivisie", 0) }, "", false)); Assert.Equal(-1, CompStatsPlan.StageOf(new (string, int)[0], "", true));
    }

    [Fact]
    public void ATableOfOtherTeamsIsNotUsed()
    {
        var f = Stats.League(); foreach (var t in f.Teams) { t.Pos = 0; t.V.Clear(); }
        CompRow R(string n, int i) => new() { Pos = i, Team = new Named { Name = n }, Points = "3", Played = "6", For = "9", Against = "4" };
        Assert.True(CompStatsPlan.Join(f, f.Teams.Select((t, i) => R(t.Who.Name, i + 1)).ToList()));
        Assert.Equal((3, 6.0, 9.0, 4.0), (f.Teams[2].Pos, f.Teams[2].Games, f.Teams[2].V["goals"], f.Teams[2].V["conc"]));
        Assert.False(CompStatsPlan.Join(f, f.Teams.Skip(2).Select((t, i) => R(t.Who.Name, i + 1)).ToList()));
    }

    [Fact]
    public void ColumnsSortBestFirstAndTurnRound()
    {
        var f = Stats.League(); var v = new CsPick { Page = 2 };
        Assert.Equal("1xg", CompStatsPlan.Sorted(CompStatsPlan.Columns(f, v), v).Id);
        Assert.True(CompStatsPlan.Press(f, v, "sort:0goals")); Assert.False(v.Up);
        CompStatsPlan.Press(f, v, "sort:0goals"); Assert.True(v.Up);
        CompStatsPlan.Press(f, v, "tab:" + Defend); Assert.Equal(("", false), (v.Sort, v.Up));
        Assert.Equal(new[] { 3.0, 1, double.NaN }, CompStatsPlan.Order(new[] { 1.0, double.NaN, 3 }, x => x, x => x.ToString(), false, false));
        Assert.Equal(new[] { 1.0, 3, double.NaN }, CompStatsPlan.Order(new[] { 1.0, double.NaN, 3 }, x => x, x => x.ToString(), false, true));
    }

    [Fact]
    public void EveryClickOnEveryPageDoesSomething()
    {
        foreach (var (name, f, v) in Stats.All())
        {
            var acts = new HashSet<string>();
            void Go(Bx b) { if (b.Do != null) acts.Add(b.Do); foreach (var k in b.Kids ?? new()) if (!k.Scrolls) Go(k); }
            Go(CompStatsPlan.Build(f, v, 2061, 889));
            Assert.Contains("page:" + (v.Page + 1) % 3, acts);
            foreach (string a in acts.Where(a => !a.StartsWith("stage:")))
            {
                var w = new CsPick { Page = v.Page, FigTeams = v.FigTeams, Tab = v.Tab, Graph = v.Graph, Play = v.Play, Boxes = v.Boxes, Menu = v.Menu, Pos = v.Pos, Minutes = v.Minutes, Total = v.Total, ByXg = v.ByXg };
                string Now(CsPick q) => $"{q.Page}{q.ByXg}{q.Play}|{q.Boxes}|{q.Graph}|{q.Pos}|{q.Minutes}{q.Total}{q.FigTeams}{q.Tab}|{q.Sort}|{q.Up}{q.Menu}";
                string was = Now(w);
                Assert.True(CompStatsPlan.Press(f, w, a), name + " " + a); Assert.True(was != Now(w), $"{name}: {a} changes nothing");
                CompStatsPlan.Build(f, w, 2061, 889);
            }
        }
        Assert.False(CompStatsPlan.Press(Stats.League(), new(), "stage:1")); Assert.False(CompStatsPlan.Press(Stats.League(), new(), "page:7"));
    }

    [Fact]
    public void AHeadingOfLeadersOpensItsColumn()
    {
        var f = Stats.League();
        foreach (var (_, key) in CompStatsPlan.Lists(f).Where(l => l.Key != "tck+int"))
        {
            var v = new CsPick { Page = 1 }; Assert.True(CompStatsPlan.Press(f, v, "list:" + key));
            Assert.Equal((2, "1" + key), (v.Page, CompStatsPlan.Sorted(CompStatsPlan.Columns(f, v), v).Id));
        }
    }

    [Fact]
    public void OnlyWhatThePageShowsIsAskedFor()
    {
        var f = Stats.League();
        Assert.Empty(CompStatsPlan.Needs(f, new() { Page = 1 }, true)); Assert.Empty(CompStatsPlan.Needs(f, new() { Page = 0 }, false));
        Assert.Contains("xg", CompStatsPlan.Needs(f, new(), true)); Assert.InRange(CompStatsPlan.Needs(f, new() { Page = 1 }, false).Count, 6, 14);
        foreach (string t in Tabs) Assert.InRange(CompStatsPlan.Needs(f, new() { Page = 2, Tab = t }, false).Count, 1, CompStatsPlan.MostCols + 3);
    }

    [Fact]
    public void AnAxisSaysItsMarksExactly()
    {
        foreach (var (name, f, v) in Stats.All().Where(q => q.Item3.Page < 2 && q.Item1.Length > 0))
            foreach (var t in CompStatsPlan.Build(f, v, 2061, 889).Kids.Where(k => k.Key is "play" or "boxes" or "graph"))
                foreach (var side in (t.Kids ?? new()).Where(k => k.Spots != null).SelectMany(s => s.Kids.Where(k => k.Size == 12 && k.Ink == Sheet.Mute).GroupBy(k => k.Align)))
                    Assert.Equal(side.Count(), side.Select(k => k.Text).Distinct().Count());
    }

    [Fact]
    public void PercentileBySearchIsTheOneByCounting()
    {
        var r = new Random(1);
        for (int n = 0; n < 60; n++)
        {
            var g = Enumerable.Range(0, r.Next(5, 90)).Select(_ => r.Next(12) / 7.0).OrderBy(x => x).ToArray();
            foreach (double v in g.Append(-1).Append(0.5).Append(9)) foreach (bool low in new[] { false, true })
                Assert.Equal(Scale.Percentile(g.Count(x => x < v - 1e-9), g.Count(x => Math.Abs(x - v) < 1e-9), g.Length, low), Percentile(v, g, low));
        }
    }

    // A list's rows are made only as they come into view, so the list itself has to say when one of them would be another
    [Fact]
    public void TheListKnowsWhenARowChanges()
    {
        static Bx L(CsFacts f, CsPick v) => CompStatsPlan.Build(f, v, 2061, 889).Kids.First(k => k.Key == "figures").Kids.Single(k => k.Row != null);
        foreach (bool teams in new[] { false, true })
        {
            var f = Stats.League(); var v = new CsPick { Page = 2, FigTeams = teams }; ulong was = L(f, v).Holds;
            Assert.Equal(was, L(f, v).Holds);
            void Other(string what, Action change) { change(); ulong now = L(f, v).Holds; Assert.True(now != was, what); was = now; }
            var p = f.Players.First(q => !q.Ours && q.Minutes > 300); var t = f.Teams[4];
            Other("a figure", () => { p.V["xg"] += 0.01; t.V["xg"] += 0.01; });
            Other("a name", () => { p.Who.Name += "x"; t.Who.Name += "x"; });
            Other("a picture", () => { p.Who.Ref = null; t.Who.Ref = null; });
            Other("time played", () => { p.Minutes += 1; t.Games += 1; });
            Other("the order", () => v.Up = true);
            Other("a figure that is not in", () => { f.ManGot.Remove("shots"); f.TeamGot.Remove("shots"); });
            if (!teams) Other("a position", () => p.Pos = p.Pos == "CB" ? "ST" : "CB");
        }
    }

    [Fact]
    public void APressMakesOnlyAFewBoxes()
    {
        foreach (var (name, f, v) in Stats.All())
        {
            int n = 0; void Go(Bx b) { n++; foreach (var k in b.Kids ?? new()) Go(k); }
            Go(CompStatsPlan.Build(f, v, 2061, 889));
            Assert.True(n < 800, $"{name}: {n} boxes before a row is asked for");
        }
    }

    [Fact]
    public void TheWarmUpGoesThroughEveryPage() => Assert.True(CompStatsPlan.Exercise() >= 12);
}
