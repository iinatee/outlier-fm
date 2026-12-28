using System;
using System.Collections.Generic;
using Outlier;
using Xunit;
using Facts = Outlier.TacticLoadedRule.Facts;

// Create New Tactic: when the page is left for a tactic that was loaded
public class TacticLoadedTests
{
    private static Facts Club(int tactics, bool making = true, int step = 0)
    {
        var f = new Facts { Count = tactics, Has = tactics > 0, InUse = tactics - 1, Making = making, Step = step };
        for (int i = 0; i < 3; i++) { f.Taken[i] = i < tactics; f.Names[i] = i < tactics ? $"Tactic {i}" : ""; }
        return f;
    }
    private static Facts With(Facts f, Action<Facts> but) { but(f); return f; }

    // FM's window of saved tactics opens at 0 and closes at `shut`; it is pressed at `press`, on Load Tactic or not. Asked every 0.3 s after it closed. When the page was left
    private static List<float> Left(Facts before, Func<float, Facts> after, (bool Load, float At)? press = null, float shut = 6.8f, Func<float, bool> page = null)
    {
        var rule = new TacticLoadedRule(); var left = new List<float>(); rule.Opened(); if (before != null) rule.Before(before);
        Facts said = null; bool pressed = false; float next = shut + 0.2f;
        for (int f = 0; f < 200; f++)
        {
            float t = f * 0.1f;
            if (press is { } p && !pressed && t >= p.At - 0.001f) { rule.Pressed(p.Load, 50f + t); pressed = true; }
            if (t >= shut - 0.001f) rule.Closed(50f + t);
            if (t >= next) { said = after(t); next += 0.3f; }
            if (rule.Loaded(said, page?.Invoke(t) ?? true, 50f + t)) left.Add(t - shut);
        }
        return left;
    }

    // The run of 0.46.1: two tactics, the window open for 6.8 s, no press heard, the third tactic there
    [Theory]
    [InlineData(0)] [InlineData(1)] [InlineData(2)]
    public void WhatFmSaysAfterwardsIsEnough(int had) => Assert.InRange(Assert.Single(Left(Club(had), _ => Club(had + 1))), 0.3f, 0.9f);

    // Any one of its answers tells, for one may be an old one that a page of FM's holds open
    [Fact]
    public void OneNewAnswerIsEnough()
    {
        foreach (var one in new Action<Facts>[] { f => f.Count = 3, f => f.Taken[2] = true, f => f.Names[2] = "4-3-3 Holding", f => f.InUse = 2 })
            Assert.InRange(Assert.Single(Left(Club(2), _ => With(Club(2), one))), 0.3f, 0.9f);
        Assert.Single(Left(Club(3), _ => With(Club(3), f => f.Names[2] = "4-3-3 Holding")));        // three already: one was replaced
        Assert.InRange(Assert.Single(Left(Club(2), t => t < 9 ? Club(2) : Club(3))), 2.3f, 3f);      // FM takes its time
    }

    [Fact]
    public void ClosedWithoutALoadThePageStays()
    {
        Assert.Empty(Left(Club(2), _ => Club(2)));
        Assert.Empty(Left(Club(2), _ => Club(2), (false, 6.7f)));              // the cross
        Assert.Empty(Left(Club(2), _ => Club(2), (true, 2f)));                 // Load Tactic pressed, nothing came of it, closed 4.8 s later
        Assert.Empty(Left(Club(2), _ => Club(1)));
        Assert.Empty(Left(Club(2), t => t < 13 ? Club(2) : Club(3)));          // too late to be of this window
    }

    [Fact]
    public void AnAnswerThatWasMissingTellsNothing()
    {
        Assert.Empty(Left(new Facts(), _ => Club(2)));                         // nothing to compare with
        Assert.Empty(Left(null, _ => Club(3)));
        Assert.Empty(Left(Club(2), _ => new Facts()));
        Assert.Empty(Left(Club(2), _ => null));
        Assert.Single(Left(With(Club(2), f => { f.Count = null; f.Names[2] = null; }), _ => Club(3)));
    }

    [Fact]
    public void ThePressIsTheSecondWay()
    {
        Assert.InRange(Assert.Single(Left(Club(2), _ => Club(2), (true, 6.7f))), 1.4f, 1.8f);
        Assert.InRange(Assert.Single(Left(Club(2), _ => Club(3), (true, 6.7f))), 0.3f, 0.9f);
        Assert.Empty(Left(Club(0), _ => Club(0), (true, 6.7f)));               // never for a club that has none
    }

    [Fact]
    public void NothingIsSentOnceFmHasLeftByItself() => Assert.Empty(Left(Club(2), _ => Club(3), null, 6.8f, t => t < 6.9f));

    // The load is over before FM has closed its window: what it says then is not how things stood before
    [Fact]
    public void OnlyTheFirstAnswersAreHowItWas()
    {
        var rule = new TacticLoadedRule(); rule.Opened(); rule.Before(Club(2)); rule.Before(Club(3)); rule.Closed(5f);
        Assert.NotEmpty(rule.New(Club(3)));
    }

    [Fact]
    public void WithoutTheWindowNothingHappens()
    {
        var rule = new TacticLoadedRule(); rule.Closed(0f);
        for (int f = 0; f < 100; f++) Assert.False(rule.Loaded(Club(f < 50 ? 1 : 2), true, f * 0.1f));      // Create Tactic brings one more too
    }

    [Fact]
    public void TheLogHasNoNames()
    {
        var was = Club(2); var now = With(Club(3), f => f.Names[2] = "Route One Nathan");
        Assert.DoesNotContain("Route", now.Said() + string.Join(" ", TacticLoadedRule.New(was, now)));
        Assert.Contains("3 tactics", now.Said());
    }
}
