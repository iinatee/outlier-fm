using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Outlier.Tests;

public class TeamFiguresRuleTests
{
    // FM's names, short and whole, as its Data Hub lists have them (KeyFindings.Names; the wheels of 21 Dec)
    static readonly (string, string)[] Attack = { ("Pas %", "Pass Completion Ratio (%)"), ("FA/Gm", "Fouls Against per Game"), ("Gl/Gm", "Goals per Game"), ("Np-xG/90", "Non Penalty Expected Goals per 90"),
        ("Sh/Gm", "Shots per Game"), ("Shot %", "Shots On Target Ratio (%)"), ("Drb/Gm", "Dribbles Per Game"), ("Cr C %", "Cross Completion (%)") };
    static readonly (string, string)[] Defence = { ("F 3rd Pas Ag/Gm", "Final Third Passes Against per Game"), ("Fls/Gm", "Fouls per Game"), ("Conc/Gm", "Conceded per Game"), ("xGA/Gm", "Expected Goals Against per Game"),
        ("Cln Sh", "Clean Sheets"), ("Tck %", "Tackles Won Ratio (%)"), ("OpPPDA", "Opposition Passes per Defensive Action"), ("Psn W/Gm", "Possession Won per Game") };

    static List<(string, Spoke)> Rows((string, string)[] names) => names.Select((n, i) => (n.Item1, new Spoke { Whole = n.Item2, Value = i + 1, Low = 0, High = 10, Mean = 5 })).ToList();

    [Fact]
    public void EveryLineFindsItsOwnFigure()
    {
        var with = TeamFiguresRule.Pick(true, Rows(Attack).Concat(Rows(Defence)));
        Assert.Equal(new[] { "Pass Completion Ratio (%)", "Cross Completion (%)", "Dribbles Per Game", "Fouls Against per Game", "Shots per Game", "Shots On Target Ratio (%)", "Non Penalty Expected Goals per 90", "Goals per Game" }, with.Select(l => l.Of.Whole));
        var without = TeamFiguresRule.Pick(false, Rows(Attack).Concat(Rows(Defence)));
        Assert.Equal(new[] { "Opposition Passes per Defensive Action", "Possession Won per Game", "Final Third Passes Against per Game", "Tackles Won Ratio (%)", "Fouls per Game", "Expected Goals Against per Game", "Conceded per Game", "Clean Sheets" }, without.Select(l => l.Of.Whole));
    }

    [Fact]
    public void ShortNamesAloneAreEnough()
    {
        Assert.Equal(8, TeamFiguresRule.Pick(false, Defence.Select(d => (d.Item1, new Spoke { Value = 1 }))).Count);
        Assert.Equal(6, TeamFiguresRule.Pick(true, Attack.Select(d => (d.Item1, new Spoke { Value = 1 }))).Count(l => l.Line.Name is not ("Crosses completed" or "Dribbles per game")));
    }

    [Fact]
    public void WhatIsMissingIsLeftOut()
    {
        Assert.Equal(new[] { "Goals per game" }, TeamFiguresRule.Pick(true, Rows(new[] { ("Gl/Gm", "Goals per Game") })).Select(l => l.Line.Name));
        Assert.Empty(TeamFiguresRule.Pick(true, new List<(string, Spoke)> { ("Gl/Gm", new Spoke { Whole = "Goals per Game" }), ("", null) }));
    }

    [Fact]
    public void FewerConcededIsALongerBar()
    {
        var l = TeamFiguresRule.Pick(false, new List<(string, Spoke)> { ("Conc/Gm", new Spoke { Whole = "Conceded per Game", Value = 0.3, Mean = 1.2, Median = 1.2, Low = 0, High = 3 }) }).Single();
        var (at, mean) = TeamFiguresRule.Bar(l.Of);
        Assert.True(at > mean && at > 0.85f);
        Assert.True(float.IsNaN(TeamFiguresRule.Bar(new Spoke { Value = 2 }).At));
    }

    [Fact]
    public void TheWorstClubIsTheMiddleAndTheBestTheRimWithTheMedianBetween()
    {
        foreach (double mean in new[] { 0.4, 1.5, 2.6 })
            foreach (bool less in new[] { false, true })
            {
                int? At(double v) => TeamFiguresRule.Slice(new Spoke { Value = v, Mean = mean, Low = 0, High = 3, Less = less });
                Assert.Equal((int)System.Math.Round(100 * (less ? 3 - mean : mean) / 3), At(mean));
                Assert.Equal(less ? 1 - mean / 3 : mean / 3, (double)TeamFiguresRule.Bar(new Spoke { Value = 1, Median = mean, Low = 0, High = 3, Less = less }).Mid, 3);
                Assert.InRange(At(3).Value, less ? 0 : 100, less ? 8 : 100);      // the worst still has a stub (Bar)
                Assert.True(less ? At(mean - 0.2) > At(mean) : At(mean - 0.2) < At(mean));
            }
        Assert.Null(TeamFiguresRule.Slice(new Spoke { Value = 2 }));
        Assert.Null(TeamFiguresRule.Slice(new Spoke { Value = 2, Low = 2, High = 2 }));
        Assert.Equal(50, TeamFiguresRule.Slice(new Spoke { Value = 2, Mean = 2, Low = 2, High = 2, League = true }));      // every club level
        Assert.Equal(67, TeamFiguresRule.Slice(new Spoke { Value = 2, Low = 0, High = 3 }));
    }

    // The owner 23 Dec 14:32: "Odd sliced pizza - add a statistic lol."
    [Fact]
    public void ThePizzaHasAnEvenNumberOfSlices()
    {
        foreach (bool ball in new[] { true, false }) Assert.Equal(8, TeamFiguresRule.Pick(ball, Rows(Attack).Concat(Rows(Defence))).Count);
    }

    // the panel is 290 wide with the pizza's middle in its middle (TeamFigures.Across, Round)
    [Fact]
    public void TheNamesRoundThePizzaFit()
    {
        foreach (var lines in new[] { TeamFiguresRule.With, TeamFiguresRule.Without })
        {
            int n = lines.Length;
            var mids = Enumerable.Range(0, n).Select(i => (float)((-90 + (i + 0.5) * 360 / n) * System.Math.PI / 180)).ToArray();
            var size = lines.Select(l => new UnityEngine.Vector2(PizzaLabels.TextW(l.Short, 12f), 15.6f)).ToArray();
            var c = new UnityEngine.Vector2(145f, 105f);
            var r = PizzaLabels.Place(c, 80f, 8f, mids, size, new UnityEngine.Rect(0, 0, 290f, 210f));
            for (int i = 0; i < n; i++)
            {
                float dx = System.Math.Max(0, System.Math.Max(r[i].x - c.x, c.x - r[i].x - r[i].width)), dy = System.Math.Max(0, System.Math.Max(r[i].y - c.y, c.y - r[i].y - r[i].height));
                Assert.True(r[i].x >= 0 && r[i].y >= 0 && r[i].x + r[i].width <= 290f && r[i].y + r[i].height <= 210f && dx * dx + dy * dy > 81f * 81f, $"{lines[i].Short}: {r[i].x} {r[i].y} {r[i].width}");
            }
        }
    }

    // under the pizza a figure's name and its value share the panel's width, 304 less its padding and edges (TeamFigures.Figure). 0.52.0: "Passes conceded in your defensive third" ran into 36.0
    [Fact]
    public void ANameUnderThePizzaEndsBeforeItsValue()
    {
        foreach (var l in TeamFiguresRule.With.Concat(TeamFiguresRule.Without))
        {
            float Real(string t, float size, bool bold) => Sheet.Wide(t, size, bold) * 0.9f;      // Wide is an upper bound: 239 for "Their passes per defensive action", 210 in the game
            float name = Real(l.Name, 13f, false), value = Real(l.Share ? "100.0%" : "888.8", 14f, true);
            Assert.True(name + 10 + value <= 304 - 28 - 2, $"{l.Name}: {name} and {value}");
        }
    }

    [Fact]
    public void ACountIsNeverShownAsAShare()
    {
        var both = Rows(new[] { ("Cr C/Gm", "Crosses Completed per Game"), ("Cr/Gm", "Crosses Attempted per Game"), ("ShT/Gm", "Shots on Target per Game"), ("Cr C %", "Cross Completion (%)"), ("Shot %", "Shots On Target Ratio (%)") });
        Assert.Equal(new[] { "Cross Completion (%)", "Shots On Target Ratio (%)" }, TeamFiguresRule.Pick(true, both).Select(l => l.Of.Whole));
        Assert.Empty(TeamFiguresRule.Pick(true, both.Take(3)));
    }

    [Fact]
    public void NoFiguresIsOnlySaidWhenFmAnswered()
    {
        Assert.Equal(TeamFiguresRule.Body.Waiting, TeamFiguresRule.Now(any: false, answered: false));
        Assert.Equal(TeamFiguresRule.Body.None, TeamFiguresRule.Now(any: false, answered: true));
        Assert.Equal(TeamFiguresRule.Body.Figures, TeamFiguresRule.Now(any: true, answered: false));
    }

    [Theory]
    [InlineData(0, 19f, false)]
    [InlineData(0, 20f, true)]
    [InlineData(2, 20f, true)]
    [InlineData(3, 500f, false)]
    public void AskedAgainThreeTimesAtMost(int asked, float since, bool again)
    {
        Assert.Equal(again, TeamFiguresRule.Again(TeamFiguresRule.Body.Waiting, asked, since));
        Assert.False(TeamFiguresRule.Again(TeamFiguresRule.Body.None, asked, since));
        Assert.False(TeamFiguresRule.Again(TeamFiguresRule.Body.Figures, asked, since));
    }

    [Fact]
    public void SharesHaveTheirSign()
    {
        var pass = TeamFiguresRule.With[0];
        Assert.Equal("89.9%", TeamFiguresRule.Say(pass, 89.9)); Assert.Equal("89.9%", TeamFiguresRule.Say(pass, 0.899));
        Assert.Equal("-", TeamFiguresRule.Say(pass, double.NaN)); Assert.Equal("12.2", TeamFiguresRule.Say(TeamFiguresRule.Without[0], 12.2));
    }
}
