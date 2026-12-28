using Outlier;
using Xunit;

namespace Outlier.Tests;

// The whole page list at 16:9: how much smaller everything is drawn
public class SideSizeRuleTests
{
    [Fact]
    public void AScreenOf1680BecomesWideEnoughForTheListAndTwentyColumns()
    {
        var r = new SideSizeRule(); float k = r.Look(true, 1680f, 1f), wide = 1680f * k;
        Assert.InRange(k, 1.09f, 1.11f);
        Assert.Equal(20, (int)((wide - RailFoldRule.List - 24 + 16) / 82.03f));
        Assert.Equal(0f, r.Look(true, 1680f, 1.2f));                        // FM is still laying it out
        Assert.Equal(0f, r.Look(true, wide, 2f)); Assert.False(r.Failed);
    }

    [Fact]
    public void NothingWhereThereIsRoomOrTheListIsAStrip()
    {
        var r = new SideSizeRule();
        Assert.Equal(0f, r.Look(true, 1920f, 1f)); Assert.Equal(0f, r.Look(false, 1680f, 2f)); Assert.Equal(0f, r.Look(true, float.NaN, 3f)); Assert.False(r.Failed);
    }

    [Fact]
    public void WhatFmSetsAgainIsFollowedButNotForEver()
    {
        var r = new SideSizeRule(); float now = 0f; int times = 0;
        for (int i = 0; i < 20; i++) { now += 1f; if (r.Look(true, 1680f, now) > 1f) times++; now += 1f; if (!r.Failed) r.Look(true, 1850f, now); }
        Assert.True(r.Failed); Assert.InRange(times, 3, 8);
        r.Again(); Assert.True(r.Look(true, 1680f, now + 1f) > 1f);         // picked again
    }

    // A save loads: one frame takes seconds, and the width is read before anything was laid out for the new size (28 Dec 2026: 1,847 became 2,031 at every load)
    [Fact]
    public void TheOldWidthIsntAskedForTwiceWhileWhatWasAskedForStands()
    {
        var r = new SideSizeRule(); float k = r.Look(true, 1680f, 1f); Assert.True(k > 1f);
        Assert.Equal(0f, r.Look(true, 1680f, 9f, true)); for (int i = 1; i < 25; i++) Assert.Equal(0f, r.Look(true, 1680f, 9f + i * 0.02f, true));
        Assert.False(r.Failed); Assert.Equal(0f, r.Look(true, 1680f * k, 10f, true)); Assert.False(r.Failed);
        Assert.True(r.Look(true, 1680f, 11f) > 1f);                         // FM has set its own size again
        // the first look of a session took the setting for a new one and began anew, between the two reads: twice again (28 Dec 2026, 20:50)
        r = new SideSizeRule(); r.Look(true, 1680f, 1f); r.Again(); for (int i = 0; i < 40; i++) Assert.Equal(0f, r.Look(true, 1680f, 9f + i * 0.02f, true)); Assert.False(r.Failed); Assert.Equal(0f, r.Look(true, 1680f * k, 10f, true));
        r = new SideSizeRule(); r.Look(true, 1680f, 1f); Assert.True(r.Look(true, 1750f, 2f, true) > 1f);      // laid out, and still short
        r = new SideSizeRule(); r.Look(true, 1680f, 1f); for (int i = 0; i < 60; i++) Assert.Equal(0f, r.Look(true, 1680f, 2f + i * 0.1f, true)); Assert.True(r.Failed);     // it doesn't help: a strip
    }

    [Fact]
    public void AStripWhenItDoesntHelpOrWouldBeTooSmall()
    {
        var r = new SideSizeRule(); float now = 0f;
        for (int i = 0; i < 6; i++) r.Look(true, 1680f, now += 1f);
        Assert.True(r.Failed);
        r = new SideSizeRule(); Assert.Equal(0f, r.Look(true, 1400f, 1f)); Assert.True(r.Failed);
    }
}
