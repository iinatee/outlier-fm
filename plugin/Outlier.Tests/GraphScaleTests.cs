using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Outlier.Tests;

public class GraphScaleTests
{
    private static IEnumerable<Bx> All(Bx b) { yield return b; foreach (var k in b.Kids ?? new()) foreach (var q in All(k)) yield return q; }
    [Fact]
    public void AShareEndsAtAHundredWhicheverWayFmGivesIt()
    {
        var a = GraphScale.Range(new[] { 42f, 71, 100 }, GraphScale.Kind.Percent, 0.06f); Assert.Equal(100, a.Hi); Assert.Equal(100, GraphScale.Marks(a)[^1]);
        var b = GraphScale.Range(new[] { 0.02f, 0.71f, 1 }, GraphScale.Kind.Share, 0.06f); Assert.Equal((0f, 1f), (b.Lo, b.Hi)); Assert.Equal(1f, GraphScale.Marks(b)[^1], 0.0001f);
    }
    [Fact]
    public void WhatFmCallsItsAxes()
    {
        foreach (string s in new[] { "Pass Completion Ratio (%)", "Tackle Success", "Possession", "Save Percentage" }) Assert.Equal(GraphScale.Kind.Percent, GraphScale.Of(s, 20, 90));
        Assert.Equal(GraphScale.Kind.Plain, GraphScale.Of("Possession Lost", 3, 20)); Assert.Equal(GraphScale.Kind.Plain, GraphScale.Of("Change (%)", -3, 20)); Assert.Equal(GraphScale.Kind.Plain, GraphScale.Of("Change (%)", 3, 120)); Assert.Equal(GraphScale.Kind.Rating, GraphScale.Of("Average Rating", 6, 8));
    }
    [Fact]
    public void WholeNumbersHaveWholeMarksAndNothingIsBelowNought()
    {
        foreach (var v in new[] { new[] { 0f, 1, 2 }, new[] { 3f, 12, 17 }, new[] { 1f, 1 }, new[] { 0f, 15, 90 } }) { var a = GraphScale.Range(v, GraphScale.Kind.Plain, 0.2f); Assert.True(a.Lo >= 0 && a.Lo <= v.Min() && a.Hi >= v.Max()); Assert.All(GraphScale.Marks(a), m => Assert.Equal(MathF.Round(m), m, 0.001f)); }
        Assert.True(GraphScale.Range(new[] { -3.2f, 4 }, GraphScale.Kind.Plain, 0.06f).Lo < -3.2f); Assert.Equal(10, GraphScale.Range(new[] { 6.1f, 9.9f }, GraphScale.Kind.Rating, 0.2f).Hi);
    }
    // Every statistic that has a large graph, with players from the very worst to the very best there can be
    [Fact]
    public void NoStatisticsGraphGoesWhereTheStatisticCant()
    {
        var rnd = new Random(7); for (int i = 0; i < ScoreRule.Figs.Length; i++)
        {
            char how = SquadAreaPlan.Figure[ScoreRule.Figs[i].Key].How; foreach (bool of100 in how == 'p' ? new[] { false, true } : new[] { false }) for (int t = 0; t < 300; t++)
            {
                float top = how == 'p' ? of100 ? 100 : 1 : (float)(rnd.NextDouble() * 60), from = (float)rnd.NextDouble() * top * 0.9f; bool signed = how is '+' or '%'; var v = Enumerable.Range(0, 40).Select(_ => (signed ? -from : from) + (float)rnd.NextDouble() * (top - from)).Append(t % 2 == 0 ? top : from).ToArray();
                var a = GraphScale.Range(v, StatGraphPlan.Held(how, of100), 0.06f); var m = GraphScale.Marks(a); Assert.InRange(m.Length, 2, 14); Assert.True(a.Lo <= v.Min() + 1e-3f * top && a.Hi >= v.Max() - 1e-3f * top, ScoreRule.Figs[i].Key);
                if (!signed) Assert.True(a.Lo >= 0 && m[0] >= 0); if (how == 'p') Assert.True(a.Hi <= top + 1e-4f && m[^1] <= top + 1e-4f, ScoreRule.Figs[i].Key);
            }
        }
    }
    // FM gives its shares of 100, the preview's players have theirs of 1: the page must write the same
    [Fact]
    public void TheLargeGraphNeverWritesMoreThanAHundredPercent()
    {
        foreach (string who in new[] { "Cristián Cáceres", "Gilberto", "Thabiso Bartlett" })
        {
            var g = SquadAreas.Graph(who, 0); var shares = Enumerable.Range(0, ScoreRule.Figs.Length).Where(i => SquadAreaPlan.Figure[ScoreRule.Figs[i].Key].How == 'p').ToHashSet(); int seen = 0;
            for (int k = 0; k < 2; k++) for (g.At = 0; g.At < g.Steps.Count; g.At++)
            {
                var p = g.Steps[g.At]; if (!shares.Contains(p.X) && !shares.Contains(p.Y)) continue; seen++; var plot = All(StatGraphPlan.Page(g, 2040, 860)).First(b => b.Key == "plot");
                foreach (string s in plot.Kids.Select(b => b.Text).Where(s => s != null && s.EndsWith('%') && s != "25% and 75%")) { float v = float.Parse(s[..^1], Sheet.Inv); Assert.True(v <= 100.01f, $"{StatGraphPlan.Title(p)}: {s}"); if (ScoreRule.Figs[p.X].Key != "Sv+" && ScoreRule.Figs[p.Y].Key != "Sv+") Assert.True(v >= 0); }
            }
            Assert.True(seen > 2);
        }
    }
}
