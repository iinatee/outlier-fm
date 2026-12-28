using System.Collections.Generic;
using System.Linq;
using Xunit;
using static Outlier.CancelRule;

namespace Outlier.Tests;

// Cancel on the roles and a player's instructions: every choice back as it was before the first press
public class CancelRuleTests
{
    private static Choice Whose(int at) => new("W0", Step.Whose, at, 2, true);
    private static Choice Role(int at, int of = 5) => new("R1", Step.Role, at, of, true);
    private static Choice Say(string key, int at, bool free = true, int of = 3) => new(key, Step.Instruction, at, of, free);
    private static string Text(IEnumerable<Choice> all) => string.Join(" ", all.Select(c => $"{c.Key}:{c.At}"));

    [Fact]
    public void NothingChangedNothingSet()
    {
        var rule = new CancelRule();
        rule.Look(new[] { Role(1), Say("I2", 0) });
        Assert.Empty(rule.Next(new[] { Role(1), Say("I2", 0) }));
    }

    [Fact]
    public void WhatWasSetBeforeTheFirstPressCounts()
    {
        var rule = new CancelRule();
        rule.Look(new[] { Say("I2", 0) });
        rule.Look(new[] { Say("I2", 1) });       // the press after the first change
        Assert.Equal("I2:0", Text(rule.Next(new[] { Say("I2", 2) })));
    }

    [Fact]
    public void WhoseRolesFirstThenTheRoleThenItsInstructions()
    {
        var rule = new CancelRule();
        rule.Look(new[] { Whose(1), Role(3), Say("I2", 0), Say("I3", 2) });
        Assert.Equal("W0:1", Text(rule.Next(new[] { Whose(0), Role(1), Say("I2", 1), Say("I3", 1) })));
        Assert.Equal("R1:3", Text(rule.Next(new[] { Whose(1), Role(1), Say("I2", 1), Say("I3", 1) })));
        Assert.Equal("I2:0 I3:2", Text(rule.Next(new[] { Whose(1), Role(3), Say("I2", 1), Say("I3", 1) })));
        Assert.Empty(rule.Next(new[] { Whose(1), Role(3), Say("I2", 0), Say("I3", 2) }));
    }

    [Fact]
    public void WhatTheRoleSettlesIsLeftToIt()
    {
        var rule = new CancelRule();
        rule.Look(new[] { Say("I2", 0) });
        Assert.Empty(rule.Next(new[] { Say("I2", 1, free: false) }));
    }

    [Fact]
    public void AListFilledLateIsTakenAtTheNextPress()
    {
        var rule = new CancelRule();
        rule.Look(new[] { Say("I2", -1, of: 0), Say("I3", 1) });
        rule.Look(new[] { Say("I2", 2), Say("I3", 0) });
        Assert.Equal("I2:2 I3:1", Text(rule.Next(new[] { Say("I2", 0), Say("I3", 0) })));
    }

    [Fact]
    public void NoneWasSetOrTheListIsShorterNow()
    {
        var rule = new CancelRule();
        rule.Look(new[] { Say("I2", -1), Say("I3", 4, of: 5) });
        Assert.Empty(rule.Next(new[] { Say("I2", 1), Say("I3", 1) }));     // there is no press that unsets one, and no fifth choice
    }

    [Fact]
    public void AnotherPlayerStartsAfresh()
    {
        var rule = new CancelRule();
        rule.Look(new[] { Say("I2", 0) });
        rule.Clear();
        Assert.False(rule.Known);
        Assert.Empty(rule.Next(new[] { Say("I2", 1) }));
    }

    [Fact]
    public void WhatCouldNotBePutBackIsNamed()
    {
        var rule = new CancelRule();
        rule.Look(new[] { Say("I2", -1), Say("I3", 4, of: 5), Say("I4", 0), Say("I5", 2) });
        var now = new[] { Say("I2", 1), Say("I3", 1), Say("I4", 1, free: false), Say("I5", 2) };
        Assert.Empty(rule.Next(now));
        Assert.Equal("I2:-1 I3:4 I4:0", Text(rule.Left(now)));
    }

    [Fact]
    public void NothingIsLeftWhenAllIsAsItWasOrTheListIsNotFilled()
    {
        var rule = new CancelRule();
        rule.Look(new[] { Say("I2", -1), Say("I3", 1), Say("I4", 1) });
        Assert.Empty(rule.Left(new[] { Say("I2", -1), Say("I3", 1), Say("I4", -1, of: 0), Say("I9", 2) }));
    }

    [Fact]
    public void WhatCanBeSetIsNotLeftOutOfWhatDiffers()
    {
        var rule = new CancelRule();
        rule.Look(new[] { Role(1), Say("I2", -1) });
        var now = new[] { Role(2), Say("I2", 1) };
        Assert.Equal("R1:1", Text(rule.Next(now)));
        Assert.Equal("R1:1 I2:-1", Text(rule.Left(now)));
    }

    [Fact]
    public void TheNextStepFollowsAsSoonAsFmHasTakenTheLast()
    {
        var none = new List<Choice>();
        Assert.True(May(none, new[] { Role(1) }, 0f, 1));                                       // the first step waits for nothing
        var said = new[] { Say("I2", 0), Say("I3", 2) };
        Assert.False(May(said, new[] { Say("I2", 0), Say("I3", 1) }, 0.1f, 9));                 // one of the two is still to come
        Assert.True(May(said, new[] { Say("I2", 0), Say("I3", 1) }, 0.35f, 9));                 // it isn't coming
        Assert.False(May(said, said, 0f, 1));
        Assert.True(May(said, said, 0f, 2));
    }

    [Fact]
    public void ARoleGetsAMomentToBringItsOwnInstructions()
    {
        var role = new[] { Role(3) };
        Assert.False(May(role, new[] { Role(3), Say("I2", 1) }, 0.03f, 9));
        Assert.False(May(role, new[] { Role(3), Say("I2", 1) }, 0.09f, 2));                     // one long frame isn't an answer
        Assert.True(May(role, new[] { Role(3), Say("I2", 1) }, 0.06f, 4));
    }

    [Fact]
    public void AListFmHasNotFilledYetIsNotAsItWas()
    {
        var rule = new CancelRule();
        rule.Look(new[] { Role(1), Say("I2", 0), Say("I3", -1, of: 0) });          // the third was empty before, too
        Assert.False(rule.Empty(new[] { Role(1), Say("I2", 2) }));
        Assert.True(rule.Empty(new[] { Role(1), Say("I2", -1, of: 0) }));
        Assert.True(rule.Empty(new[] { Role(1) }));
    }

    [Fact]
    public void TheCardFadesOutOnceAndWhole()
    {
        Assert.Equal(1f, CancelRule.Seen(0)); Assert.Equal(0f, CancelRule.Seen(1)); Assert.Equal(0f, CancelRule.Seen(3));
        for (float t = 0.05f; t < 1f; t += 0.05f) Assert.True(CancelRule.Seen(t) < CancelRule.Seen(t - 0.05f));
        Assert.InRange(CancelRule.FadeOut, 0.08f, 0.15f);
    }
}
