using Outlier;
using Xunit;

namespace Outlier.Tests;

// 16:9: the strip of icons that opens over the page
public class RailFoldRuleTests
{
    private const float Frame = 1f / 60f;

    // Frames of a mouse that is on it (or not) for so long; true when it opened or closed in one of them
    private static bool Run(RailFoldRule r, ref float now, float seconds, bool over, bool free = true, bool held = false)
    {
        bool changed = false;
        for (float t = 0; t < seconds; t += Frame) { now += Frame; changed |= r.Look(over, free, held, now); }
        return changed;
    }

    [Fact]
    public void ItOpensForAMouseThatStaysAndClosesOnceItHasGone()
    {
        var r = new RailFoldRule(); float now = 10f;
        Assert.False(Run(r, ref now, 0.08f, true)); Assert.True(r.Waits);
        Assert.False(Run(r, ref now, 0.5f, false)); Assert.False(r.Open); Assert.False(r.Waits);      // only crossed
        Assert.True(Run(r, ref now, 0.2f, true)); Assert.True(r.Open);
        Assert.False(Run(r, ref now, 5f, true)); Assert.True(r.Open);
        Assert.False(Run(r, ref now, 0.1f, false)); Assert.False(Run(r, ref now, 0.1f, true));         // slipped off for a moment
        Assert.True(Run(r, ref now, 0.3f, false)); Assert.False(r.Open); Assert.False(r.Waits);
    }

    [Fact]
    public void ItStaysOpenWhileSomethingOfItIsGoingOn()
    {
        var r = new RailFoldRule(); float now = 0f;
        Run(r, ref now, 0.3f, true);
        Assert.False(Run(r, ref now, 9f, false, held: true)); Assert.True(r.Open);
        Assert.True(Run(r, ref now, 0.3f, false)); Assert.False(r.Open);                               // its time starts when that is over
    }

    [Fact]
    public void ItStaysShutUnderSomethingElse()
    {
        var r = new RailFoldRule(); float now = 0f;
        Assert.False(Run(r, ref now, 3f, true, free: false)); Assert.False(r.Open);
        Assert.True(Run(r, ref now, 0.3f, true)); Assert.True(r.Open);
        r.Shut(); Assert.False(r.Open); Assert.False(r.Waits);
    }

    [Theory]
    [InlineData("", "")]
    [InlineData("7", "7")]
    [InlineData("31", "31")]
    [InlineData("128", "99+")]
    public void TheCountFitsOnItsIcon(string all, string shown) => Assert.Equal(shown, RailFoldRule.Count(all));
}
