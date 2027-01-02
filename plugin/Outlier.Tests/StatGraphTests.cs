using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Outlier.Tests;

public class StatGraphTests
{
    private static IEnumerable<Bx> All(Bx b) { yield return b; foreach (var k in b.Kids ?? new()) foreach (var q in All(k)) yield return q; }
    [Fact]
    public void EveryStatisticOfAPlayerOpensAGraphThatShowsIt()
    {
        var f = SquadAreas.Facts(); foreach (var m in f.Men.Where(m => m.Areas != null))
        {
            var steps = StatGraphPlan.Steps(m); var rows = All(SquadAreaPlan.Man(f, m, 560)).Where(b => b.Do?.StartsWith("stat:") == true).Select(b => int.Parse(b.Do[5..])).ToList(); Assert.NotEmpty(rows); Assert.Equal(steps.Count, steps.Distinct().Count());
            foreach (int i in rows) { int at = StatGraphPlan.For(steps, i); Assert.True(at >= 0, ScoreRule.Figs[i].Key); Assert.True(steps[at].Has(i)); }
        }
    }
    [Fact]
    public void AFigureAloneInItsAreaStandsWithAnotherOfThePlayers()
    {
        var f = SquadAreas.Facts(); var m = f.Men.Find(q => q.Part == "GK"); int held = Array.FindIndex(ScoreRule.Figs, q => q.Key == "Held%"); var s = StatGraphPlan.Steps(m); var p = s[StatGraphPlan.For(s, held)]; Assert.Equal(held, p.Y); Assert.Contains(m.Areas, a => a.Area == ScoreRule.Figs[p.X].In);
    }
    [Theory] [InlineData(2040, 860)] [InlineData(1440, 760)]
    public void NothingIsCutAndPreviousAndNextGoThroughAllOfThem(float w, float h)
    {
        foreach (string who in new[] { "Cristián Cáceres", "Gilberto", "Thabiso Bartlett" })
        {
            int n = SquadAreas.Graph(who, 0).Steps.Count; for (int i = 0; i < n; i++)
            {
                var g = SquadAreas.Graph(who, i); var page = StatGraphPlan.Page(g, w, h); var acts = All(page.Kids.Find(b => b.Key == "bar")).Where(b => b.Do != null).Select(b => b.Do).ToList(); Assert.Equal(i > 0, acts.Contains("graph:-1")); Assert.Equal(i < n - 1, acts.Contains("graph:1")); Assert.Contains("graph:back", acts);
                foreach (var b in All(page)) { if (b.Text != null && !b.Wrap && b.Link == null) Assert.True(Sheet.Wide(b.Text, b.Size, b.Bold) <= b.W + 4, $"{b.Text} needs {Sheet.Wide(b.Text, b.Size, b.Bold)} has {b.W}, size {b.Size}, at {b.X},{b.Y}"); foreach (var k in b.Kids ?? new()) if (b.Key != "plot") Assert.True(k.X + k.W <= b.W + 1 && k.Y + k.H <= b.H + 3, $"{k.Key}{k.Text} leaves {b.Key}"); }
            }
        }
    }
    [Fact]
    public void WhereLessIsBetterTheBestIsStillUpAndFirst()
    {
        var g = SquadAreas.Graph("Gilberto", 0); g.At = g.Steps.FindIndex(p => ScoreRule.Figs[p.Y].Key == "Cards" || ScoreRule.Figs[p.Y].Key == "Mis"); var dots = StatGraphPlan.Dots(g); Assert.Equal(dots.Min(d => d.Y), dots.Find(d => d.RankY == 1).Y);
        var spots = All(StatGraphPlan.Page(g, 2040, 860)).First(b => b.Spots != null).Spots; Assert.Equal(spots.Min(s => s.Y), spots.Find(s => s.Title == dots.Find(d => d.RankY == 1).P.Name && Math.Abs(s.Y - spots.Min(q => q.Y)) < 0.01f).Y);
    }
    [Fact]
    public void TheHoverStandsLeftOfTheRows() { var s = TipRule.Beside(1400, 300, 900, 120); Assert.True(s?.Left + TipRule.Slim < 1400); Assert.Equal(240, s?.Top); Assert.Null(TipRule.Beside(200, 300, 900, 120)); }
}
