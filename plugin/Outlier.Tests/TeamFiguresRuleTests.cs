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
        Assert.Equal(new[] { "Pass Completion Ratio (%)", "Cross Completion (%)", "Dribbles Per Game", "Shots per Game", "Shots On Target Ratio (%)", "Non Penalty Expected Goals per 90", "Goals per Game" }, with.Select(l => l.Of.Whole));
        var without = TeamFiguresRule.Pick(false, Rows(Attack).Concat(Rows(Defence)));
        Assert.Equal(new[] { "Opposition Passes per Defensive Action", "Possession Won per Game", "Final Third Passes Against per Game", "Tackles Won Ratio (%)", "Fouls per Game", "Expected Goals Against per Game", "Conceded per Game" }, without.Select(l => l.Of.Whole));
    }

    [Fact]
    public void ShortNamesAloneAreEnough()
    {
        Assert.Equal(7, TeamFiguresRule.Pick(false, Defence.Select(d => (d.Item1, new Spoke { Value = 1 }))).Count);
        Assert.Equal(5, TeamFiguresRule.Pick(true, Attack.Select(d => (d.Item1, new Spoke { Value = 1 }))).Count(l => l.Line.Name is not ("Crosses completed" or "Dribbles per game")));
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
        var l = TeamFiguresRule.Pick(false, new List<(string, Spoke)> { ("Conc/Gm", new Spoke { Whole = "Conceded per Game", Value = 0.3, Mean = 1.2, Low = 0, High = 3 }) }).Single();
        var (at, mean) = TeamFiguresRule.Bar(l.Of);
        Assert.True(at > mean && at > 0.85f);
        Assert.True(float.IsNaN(TeamFiguresRule.Bar(new Spoke { Value = 2 }).At));
    }

    [Fact]
    public void SharesHaveTheirSign()
    {
        var pass = TeamFiguresRule.With[0];
        Assert.Equal("89.9%", TeamFiguresRule.Say(pass, 89.9)); Assert.Equal("89.9%", TeamFiguresRule.Say(pass, 0.899));
        Assert.Equal("-", TeamFiguresRule.Say(pass, double.NaN)); Assert.Equal("12.2", TeamFiguresRule.Say(TeamFiguresRule.Without[0], 12.2));
    }
}
