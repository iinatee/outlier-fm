using System;
using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;
using static Outlier.CompStatsRule;

// Competition Analytics: every box inside the one it stands in and no line cut, in the sizes the page can have; which columns and tabs there are for the
// figures FM gave; who is among the three best and who leads; what a click does.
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
    public void NoTwoTextsOverlap(float w, float h)
    {
        foreach (var (name, page) in Stats.Pages(w, h)) foreach (var t in page.Kids)
        {
            var all = new List<(string, float L, float T, float R, float B)>();
            void Go(Bx b, float x, float y) { foreach (var k in b.Kids ?? new()) { if (!string.IsNullOrEmpty(k.Text)) all.Add(Ink(k, x + k.X, y + k.Y)); Go(k, x + k.X, y + k.Y); } }
            Go(t, 0, 0);
            for (int i = 0; i < all.Count; i++) for (int j = i + 1; j < all.Count; j++)
            {
                var (s, l, o, r, u) = all[i]; var (s2, l2, o2, r2, u2) = all[j];
                Assert.False(l < r2 - 1 && r > l2 + 1 && o < u2 - 1 && u > o2 + 1, $"{name}/{t.Key} at {w}x{h}: '{s}' and '{s2}'");
            }
        }
        static (string, float, float, float, float) Ink(Bx k, float x, float y)
        {
            float w = Math.Min(k.W, Sheet.Wide(k.Text, k.Size, k.Bold) / 1.06f), hh = k.Size * 0.9f, l = k.Align < 0 ? x : k.Align > 0 ? x + k.W - w : x + (k.W - w) / 2, m = y + k.H / 2;
            return (k.Text, l, m - hh / 2, l + w, m + hh / 2);
        }
    }

    [Fact]
    public void ATabIsThereOnlyWithFiguresToCompare()
    {
        Assert.Equal(Tabs, TabsOf(Stats.League()));
        Assert.Equal(new[] { "gf", "ga", "xg", "xga", "oposs", "cs" }, ColumnsOf(Stats.League(), Overview).Select(c => c.Key));
        Assert.Equal(new[] { "share", "comp", "pass", "third" }, ColumnsOf(Stats.League(), Passing).Select(c => c.Key));
        Assert.All(new[] { Attack, Defence }, t => Assert.Equal(6, ColumnsOf(Stats.League(), t).Count));
        // before the Data Hub's graphs have been read: cards alone are no comparison of duels, nor possession alone of passing
        Assert.Equal(new[] { Overview }, TabsOf(Stats.League(false)));
        Assert.Equal(new[] { Overview }, TabsOf(Stats.Cup()));
        Assert.Equal(new[] { "gf", "ga" }, ColumnsOf(Stats.Cup(), Overview).Select(c => c.Key));
        // one team without a figure: it says so; three: the column is left out
        var f = Stats.League(); f.Teams[4].V.Remove("xg"); Assert.Equal(6, ColumnsOf(f, Overview).Count);
        f.Teams[5].V.Remove("xg"); f.Teams[6].V.Remove("xg"); Assert.Equal(5, ColumnsOf(f, Overview).Count);
        // a tab that has gone is not stood on
        Assert.Equal(Overview, CompStatsPlan.TabOf(Stats.League(false), new CsPick { Tab = Passing }));
    }

    [Fact]
    public void TheFiguresAreTheDrawings()
    {
        var f = Stats.League(); var c = ColumnsOf(f, Overview); var roda = f.Teams.Single(t => t.Ours);
        Assert.Equal(new[] { "3.5", "0.3", "2.96", "0.54", "61%", "5" }, c.Select(q => q.Say(q.Of(roda))));
        var xga = f.Teams.Select(c[3].Of).ToList();
        Assert.Equal(0, Better(xga, c[3].Of(roda), true)); Assert.True(Better(xga, c[3].Of(roda), false) > 10);
        Assert.Equal("6 or 7 games each", Caption(f));
        Assert.Equal("League phase, 2 games each. Player totals count qualifying too", Caption(Stats.Cup()));
        Assert.Equal("All its rounds this season", Caption(Stats.Knockout())); Assert.Equal("", Caption(Stats.Waiting()));
    }

    [Fact]
    public void ThePlayersTabsAreTheOwnLeaguesOnly()
    {
        var f = Stats.League(); Assert.Equal(MenTabs, MenTabsOf(f));
        Assert.Equal(new[] { Leading }, MenTabsOf(Stats.Cup())); Assert.Equal(new[] { Leading }, MenTabsOf(Stats.Knockout()));
        // before the league's players have been read
        foreach (var p in f.Players) foreach (var l in Lists.Where(l => l.Tab != Leading)) p.V.Remove(l.Key); foreach (var p in f.Players) { p.V.Remove("G"); p.V.Remove("xSv%"); }
        Assert.Equal(new[] { Leading }, MenTabsOf(f));
        var v = new CsPick { List = "goals" }; Assert.False(CompStatsPlan.Press(f, v, "men:" + Keepers));
        Assert.True(CompStatsPlan.Press(Stats.League(), v, "men:" + Keepers)); Assert.Equal((Keepers, ""), (v.Men, v.List));
        // every figure of a list is one Outlier reads
        var read = ScoreRule.Raws.Select(q => q.Key).ToHashSet();
        Assert.All(Lists.Where(l => l.Tab != Leading && l.Key is not ("G-xG" or "Sv+")), l => Assert.Contains(l.Key, read)); Assert.Superset(new HashSet<string> { "G", "xSv%" }, read);
    }

    [Fact]
    public void FewestConcededLeadAndAFigureUnderNoughtIsShown()
    {
        var f = new CsFacts();
        void P(string n, double con, double g, double xg) => f.Players.Add(new CsPlayer { Who = new Named(n), V = { ["Con"] = con, ["G"] = g, ["xG"] = xg } });
        P("a", 1.2, 0.5, 0.3); P("b", 0, 0.1, 0.3); P("c", 0.8, 0.2, 0.2);
        Assert.Equal(new[] { "b", "c", "a" }, Top(f, "Con").Select(q => q.P.Who.Name));
        var l = Lists.Single(q => q.Key == "G-xG"); Assert.Equal(new[] { "+0.20", "0.00", "\u22120.20" }, Top(f, "G-xG").Select(q => Said(q.V, l)));
        // shown as the same, placed as the same
        f.Players.Clear(); f.Players.Add(new CsPlayer { V = { ["Sh"] = 5.12 } }); f.Players.Add(new CsPlayer { V = { ["Sh"] = 5.08 } });
        Assert.Equal(new[] { 1, 1 }, Top(f, "Sh").Select(q => q.Place));
    }

    [Fact]
    public void EqualPlayersShareTheirPlaceAndOnesOwnIsFirst()
    {
        var f = new CsFacts(); var us = new CsTeam { Ours = true, Pos = 2 }; var them = new CsTeam { Pos = 1 }; var gone = new CsTeam();
        void P(string n, CsTeam t, double goals, double assists) { var p = new CsPlayer { Who = new Named(n), Team = t, Ours = t.Ours }; p.V["goals"] = goals; if (assists >= 0) p.V["assists"] = assists; f.Players.Add(p); }
        P("a", them, 7, -1); P("b", us, 7, 2); P("c", them, 5, 0); P("d", them, 0, 0); P("e", gone, 9, 9);
        f.Teams.AddRange(new[] { them, us }); f.Mixed = true;
        Assert.Equal(new[] { ("b", 1), ("a", 1), ("c", 3) }, Top(f, "goals").Select(q => (q.P.Who.Name, q.Place)));
        Assert.Equal(new[] { ("b", 9.0), ("a", 7.0), ("c", 5.0) }, Top(f, "ga").Select(q => (q.P.Who.Name, q.V)));
        f.Mixed = false; Assert.Equal("e", Top(f, "goals")[0].P.Who.Name);
        Assert.DoesNotContain(Top(Stats.Cup(), "goals"), q => q.P.Who.Name == "Gone Already");
    }

    [Fact]
    public void FmsFiguresAreTheTeamsOnlyWhereTheyCountTheTablesGames()
    {
        var f = Stats.League(); var l = f.Teams.Select(t => (t.Who.Name, t.For)).ToList();
        Assert.True(SameGames(f.Teams, l));
        Assert.False(SameGames(f.Teams, l.Append(("Another", 3.0)).ToList())); Assert.False(SameGames(f.Teams, l.Take(17).ToList()));
        l[3] = (l[3].Name, l[3].For + 2); Assert.True(SameGames(f.Teams, l)); Assert.False(SameGames(f.Teams, l.Select(q => (q.Name, q.For * 1.4)).ToList()));
        Assert.Equal((17.42, 67.0, -0.4, 1204.0), (Number("17.42"), Number("67%"), Number("\u22120.4"), Number("1,204"))); Assert.True(double.IsNaN(Number("-")) && double.IsNaN(Number("")));
    }

    [Fact]
    public void AClickDoesWhatItSays()
    {
        var f = Stats.League(); var v = new CsPick();
        Assert.True(CompStatsPlan.Press(f, v, "sort:ga")); Assert.Equal("Roda JC Kerkrade", Sorted(f, v, ColumnsOf(f, Overview))[0].Who.Name);
        Assert.True(CompStatsPlan.Press(f, v, "sort:ga")); Assert.True(v.Back); Assert.NotEqual("Roda JC Kerkrade", Sorted(f, v, ColumnsOf(f, Overview))[0].Who.Name);
        Assert.True(CompStatsPlan.Press(f, v, "sort:")); Assert.False(v.Back); Assert.Equal(1, Sorted(f, v, ColumnsOf(f, Overview))[0].Pos);
        Assert.True(CompStatsPlan.Press(f, v, "tab:Passing")); Assert.Equal(Passing, v.Tab);
        Assert.True(CompStatsPlan.Press(f, v, "list:goals")); Assert.Equal("goals", v.List); Assert.True(CompStatsPlan.Press(f, v, "list:")); Assert.Equal("", v.List);
        Assert.False(CompStatsPlan.Press(f, v, "list:nothing")); Assert.False(CompStatsPlan.Press(f, v, "comp:1")); Assert.False(CompStatsPlan.Press(f, v, "tab:Nothing"));
        foreach (var (name, page) in Stats.Pages()) foreach (string s in Dos(page)) if (!s.StartsWith("comp:") && !s.StartsWith("cols:")) Assert.True(CompStatsPlan.Press(f, new CsPick(), s), name + " " + s);
        static IEnumerable<string> Dos(Bx b) => (b.Kids ?? new()).SelectMany(k => Dos(k).Concat(k.Do == null ? Array.Empty<string>() : new[] { k.Do }));
    }

    [Fact]
    public void TheWarmUpRuns() => Assert.True(CompStatsPlan.Exercise() > 50);
}
