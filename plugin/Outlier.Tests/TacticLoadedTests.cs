using System;
using System.Collections.Generic;
using Outlier;
using Xunit;

// Create New Tactic: when the page is left for a tactic that was loaded
public class TacticLoadedTests
{
    // The window of saved tactics is open from 1 s to `shut`; pressed: where it was pressed last, and when (true: on Load Tactic). Counts and the page as FM has them at a time
    private static List<float> Left(float shut, (bool Load, float At)? pressed, Func<float, int> count, Func<float, bool> has = null, Func<float, bool> page = null)
    {
        var rule = new TacticLoadedRule(); var left = new List<float>(); bool open = false, done = false;
        for (int f = 0; f < 200; f++)
        {
            float t = f * 0.1f, now = 50f + t;
            if (!open && t >= 1f) { rule.Opened(count(t)); open = true; }
            if (pressed is { } p && !done && t >= p.At - 0.001f) { rule.Pressed(p.Load, now); done = true; }
            if (rule.Loaded(t < shut - 0.001f, page?.Invoke(t) ?? true, count(t), has?.Invoke(t) ?? count(t) > 0, now)) left.Add(t);
        }
        return left;
    }

    // As seen in 0.46.0: two tactics, the third loaded, and FM says "two" until the set-up is left
    [Theory]
    [InlineData(1)] [InlineData(2)] [InlineData(3)]
    public void ALoadIsGoneToWhenFmSaysNothing(int had) => Assert.InRange(Assert.Single(Left(4, (true, 3.9f), _ => had)), 4.9f, 5.2f);

    [Theory]
    [InlineData(0)] [InlineData(1)] [InlineData(2)]
    public void AndSoonerWhenFmSaysThereIsOneMore(int had)
    {
        Assert.InRange(Assert.Single(Left(4, (true, 3.9f), t => t < 4 ? had : had + 1)), 4.2f, 4.5f);
        Assert.InRange(Assert.Single(Left(4, null, t => t < 4 ? had : had + 1)), 4.2f, 4.5f);          // loaded without the mouse
    }

    [Fact]
    public void AClubWithoutTacticsIsOnlyLeftOnceItHasOne()
    {
        Assert.Empty(Left(4, (true, 3.9f), _ => 0));
        Assert.Empty(Left(4, (true, 3.9f), _ => -1, _ => false));
        Assert.InRange(Assert.Single(Left(4, (true, 3.9f), _ => 0, t => t >= 6)), 5.9f, 6.2f);          // FM's other word for it
    }

    [Fact]
    public void ClosedWithoutALoadThePageStays()
    {
        Assert.Empty(Left(4, null, _ => 2));                                 // Escape
        Assert.Empty(Left(4, (false, 3.9f), _ => 2));                        // the cross, Back
        Assert.Empty(Left(12, (true, 3f), _ => 2));                          // Load Tactic pressed, nothing came of it, and closed later
        Assert.Empty(Left(100, (true, 3f), t => t < 4 ? 2 : 3));             // still open
    }

    [Fact]
    public void ThePressAfterCounts()
    {
        var rule = new TacticLoadedRule(); rule.Opened(2); rule.Pressed(true, 1f); rule.Pressed(false, 1.5f);
        for (float t = 1.6f; t < 9; t += 0.1f) Assert.False(rule.Loaded(false, true, 2, true, t));
        Assert.False(rule.Waits);
    }

    [Fact]
    public void NothingIsSentWhereFmLeftByItself() => Assert.Empty(Left(4, (true, 3.9f), _ => 2, null, t => t < 4.5f));

    [Fact]
    public void WithoutTheWindowNothingHappens()
    {
        var rule = new TacticLoadedRule();
        for (int f = 0; f < 100; f++) Assert.False(rule.Loaded(false, true, f < 50 ? 1 : 2, true, f * 0.1f));      // Create Tactic brings one more too
    }

    [Fact]
    public void ASecondLoadIsGoneToAsWell()
    {
        var rule = new TacticLoadedRule(); int n = 0;
        for (int round = 0; round < 3; round++)
        {
            float at = 10f + round * 20f; rule.Opened(2); rule.Pressed(true, at);
            for (int f = 0; f < 100; f++) if (rule.Loaded(f < 2, true, 2, true, at + f * 0.1f)) n++;
        }
        Assert.Equal(3, n);
    }
}
