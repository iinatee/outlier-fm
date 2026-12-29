using System;
using System.Collections.Generic;
using Outlier;
using Xunit;

namespace Outlier.Tests;

// After 0.50.0 (owner 29 Dec 2026: "Highlights need to follow the screen more fluidly throughout the game.", of the menus)
public class GlideRuleTests
{
    private static GlideRule.Box Row(int i) => new(0, 28 + 24 * i, 195, 24);
    private const float F = 1f / 60f;

    [Fact]
    public void TheFirstOneComesWhereItBelongs()
    {
        var g = new GlideRule(); g.To("Home", Row(0));
        Assert.Equal(Row(0), g.At); Assert.Equal(0f, g.Alpha); Assert.True(g.Moving);
        for (int i = 0; i < 6; i++) { g.Step(F, 1); Assert.Equal(Row(0), g.At); }
        Assert.Equal(1f, g.Alpha); Assert.False(g.Moving);
    }

    private static GlideRule At(int row) { var g = new GlideRule(); g.To("r" + row, Row(row), true); return g; }

    [Fact]
    public void ItGoesToTheNextOneWithoutAJumpAndWithoutTurningBack()
    {
        var g = At(1); Assert.False(g.Moving);
        g.To("r9", Row(9)); float last = Row(1).Y; int frames = 0;
        while (g.Moving && frames < 60) { g.Step(F, 1); frames++; Assert.True(g.At.Y > last && g.At.Y <= Row(9).Y); Assert.True(g.At.Y - last < 24 * 8 * 0.35f); last = g.At.Y; Assert.Equal(1f, g.Alpha); }
        Assert.Equal(Row(9), g.At); Assert.InRange(frames * F, 0.1f, 0.2f);
    }

    [Fact]
    public void MostOfTheWayIsOverBeforeAPageIsThere()
    {
        var g = At(1); g.To("r11", Row(11)); for (int i = 0; i < 4; i++) g.Step(F, 1);
        Assert.True(g.At.Y > Row(1).Y + 0.7f * 240);
    }

    // ---- after 0.51.0 (owner 29 Dec 2026: "Menu highlights when transitioning to FM screens still stutter."): FM waits for it

    private static float There(GlideRule g, float f) { int n = 0; while (!g.There && n < 200) { g.Step(f, 1); n++; } return n * f; }

    [Theory]
    [InlineData(1, 2)] [InlineData(1, 6)] [InlineData(1, 25)] [InlineData(20, 0)]
    public void WhereFmWaitsItIsThereInATenthOfASecond(int from, int to)
    {
        var g = At(from); g.To("r" + to, Row(to), false, true); Assert.False(g.There);
        Assert.InRange(There(g, 1f / 90f), 0.04f, 0.115f); Assert.True(Math.Abs(g.At.Y - Row(to).Y) <= 1f);
        for (int i = 0; i < 5; i++) g.Step(F, 1); Assert.Equal(Row(to), g.At); Assert.Equal(0f, g.Left);
    }

    // the longest wait FM is kept for holds for every way there is, at 60 frames a second
    [Fact]
    public void ItIsNeverCutShortByTheLongestWait()
    {
        var a = new GlideRule.Box(0, 0, 60, 55); var b = new GlideRule.Box(1300, 0, 140, 55);
        Assert.Equal(GlideRule.Far, GlideRule.Swift(a, b)); Assert.Equal(GlideRule.Near, GlideRule.Swift(a, a));
        var g = new GlideRule(); g.To("a", a, true); g.To("b", b, false, true); Assert.True(There(g, F) < GlideRule.Wait);
        var h = new GlideRule(); h.To("a", a, false, true); Assert.True(There(h, F) < GlideRule.Wait);                  // and where it only comes
    }

    // a tab next to it: the words are wider, so it isn't there before it is as wide
    [Fact]
    public void ItsWidthCountsToo()
    {
        var g = new GlideRule(); g.To("a", new(100, 0, 60, 55), true); g.To("b", new(100, 0, 160, 55), false, true); g.Step(F, 1);
        Assert.InRange(g.Left, 2f, 99f); Assert.False(g.There);
    }

    // where nothing waits for it, it goes as before, also after a press that did
    [Fact]
    public void TheNextOneGoesAtItsUsualPace()
    {
        var g = At(1); g.To("r9", Row(9), false, true); There(g, F); for (int i = 0; i < 6; i++) g.Step(F, 1);
        g.To("r1", Row(1)); int n = 0; while (g.Moving && n < 60) { g.Step(F, 1); n++; } Assert.InRange(n * F, 0.15f, 0.18f);
    }

    [Fact]
    public void WithoutMovementItIsThereInOneFrame() { var g = At(1); g.To("r9", Row(9), false, true); g.Step(F, 0); Assert.True(g.There); }

    // a link: FM begins at once, so the mark goes once the page is there, and never waits for longer than Most
    [Theory]
    [InlineData(0.05f, false, true)] [InlineData(0.05f, true, true)] [InlineData(0.12f, false, false)] [InlineData(0.5f, true, true)] [InlineData(0.85f, true, false)]
    public void APageNothingWasPressedFor(float since, bool busy, bool holds) => Assert.Equal(holds, GlideRule.Holds(since, busy));

    [Fact]
    public void AnotherPressOnItsWayGoesOnFromWhereItIs()
    {
        var g = At(1); g.To("r9", Row(9)); g.Step(F, 1); g.Step(F, 1); float here = g.At.Y;
        g.To("r3", Row(3)); Assert.Equal(here, g.At.Y); g.Step(F, 1); Assert.True(g.At.Y < here);
        for (int i = 0; i < 20; i++) g.Step(F, 1); Assert.Equal(Row(3), g.At);
    }

    [Fact]
    public void WordsThatMoveTakeItWithThem()
    {
        var g = new GlideRule(); g.To("Squad|Overview", new(100, 0, 80, 55), true);
        g.To("Squad|Overview", new(140, 0, 80, 55)); Assert.Equal(140, g.At.X); Assert.False(g.Moving);
        g.To("Squad|Loans", new(300, 0, 60, 55)); g.Step(F, 1); g.To("Squad|Loans", new(340, 0, 60, 55));
        for (int i = 0; i < 20; i++) g.Step(F, 1); Assert.Equal(340, g.At.X); Assert.Equal(60, g.At.W);
    }

    [Fact]
    public void APageWithoutOneTakesItAwayAndTheNextBringsItBackThere()
    {
        var g = At(4); g.None(); for (int i = 0; i < 8; i++) g.Step(F, 1);
        Assert.Equal(0f, g.Alpha); Assert.False(g.Moving);
        g.To("r8", Row(8)); Assert.Equal(Row(8), g.At); g.Step(F, 1); Assert.True(g.Alpha > 0f); Assert.Equal(Row(8), g.At);
    }

    [Fact]
    public void NoPlaceYetIsNoMark() { var g = new GlideRule(); g.To("Home", new(float.NaN, 0, 195, 24)); Assert.Equal("", g.Of); g.To("Home", new(0, 0, 0, 0)); Assert.False(g.Moving); }

    [Fact]
    public void UnderAPictureAndWithoutMovementsItIsThereAtOnce()
    {
        var g = At(1); g.To("r5", Row(5), true); Assert.Equal(Row(5), g.At); Assert.False(g.Moving);
        g.To("r7", Row(7)); g.Step(F, 0); Assert.Equal(Row(7), g.At); Assert.False(g.Moving);
    }

    // ---- whose word counts

    private const uint Squad = 11, News = 12, Player = 13;

    [Fact]
    public void TheRowOfThePageAskedForCountsUntilFmHasNamedThatPage()
    {
        var a = new GlideAim(); Assert.Equal("Squad", a.Look("Squad", Squad, 0));
        a.Aim("News", News, Squad, 1f);
        Assert.Equal("News", a.Look("Squad", Squad, 1f)); Assert.Equal("News", a.Look("Squad", Squad, 1.12f));
        Assert.Equal("News", a.Look("", News, 1.15f));                       // FM puts all of them out first
        Assert.Equal("News", a.Look("News", News, 1.2f)); Assert.True(a.On);
        Assert.Equal("News", a.Look("News", News, 1.31f)); Assert.False(a.On);
    }

    [Fact]
    public void FmIsRightInTheEnd()
    {
        var a = new GlideAim(); a.Look("Squad", Squad, 0); a.Aim("News", News, Squad, 1f);
        a.Look("Club", News, 1.2f); Assert.Equal("Club", a.Look("Club", News, 1.36f));
    }

    [Fact]
    public void QuicklyThroughTheListItNeverTurnsBack()
    {
        var a = new GlideAim(); a.Look("Squad", Squad, 0);
        a.Aim("News", News, Squad, 1f); a.Look("Squad", Squad, 1.05f);
        a.Aim("", Player, Squad, 1.1f);                                      // News is ready only now
        Assert.Equal("", a.Look("News", News, 1.2f)); Assert.Equal("", a.Look("News", News, 1.3f)); Assert.Equal("", a.Look("", Player, 1.35f));
    }

    [Fact]
    public void NothingComesOfIt() { var a = new GlideAim(); a.Look("Squad", Squad, 0); a.Aim("News", News, Squad, 1f); Assert.Equal("News", a.Look("Squad", Squad, 2.4f)); Assert.Equal("Squad", a.Look("Squad", Squad, 2.6f)); }

    [Fact]
    public void TheSamePageOfAnotherIsByTheClock()
    {
        var a = new GlideAim(); a.Look("", Player, 0); a.Aim("", Player, Player, 1f);
        a.Look("", Player, 1.3f); Assert.True(a.On); a.Look("", Player, 1.6f); Assert.False(a.On);
    }

    [Fact]
    public void WhatFmPutsOutForAMomentStaysLit()
    {
        var a = new GlideAim(); a.Look("Overview", Squad, 1f);
        Assert.Equal("Overview", a.Look("", Squad, 1.1f)); Assert.Equal("Loans", a.Look("Loans", Squad, 1.2f));
        a.Look("", Squad, 1.3f); Assert.Equal("", a.Look("", Squad, 1.55f));
    }

    [Fact]
    public void APressBeforeFmIsAskedHoldsUntilItIsLitOrNothingComes()
    {
        var a = new GlideAim(); a.Look("Home", 5, 0); a.Aim("Tactics", 0, 0, 1f);
        Assert.Equal("Tactics", a.Look("Home", 5, 1.4f)); a.Look("Tactics", 5, 1.6f); Assert.False(a.On);
        a.Aim("Squad", 0, 0, 2f); Assert.Equal("Squad", a.Look("Tactics", 5, 3f)); Assert.Equal("Tactics", a.Look("Tactics", 5, 3.6f));
    }

    // ---- whose page it is

    private static readonly HashSet<string> Mine = new() { "24:527", "26:527", "30:9" };

    [Theory]
    [InlineData("989379584", true)]
    [InlineData("1381513472 team=24:527", true)]
    [InlineData("1381513472 +club=26:527 team=24:527", true)]
    [InlineData("1381513472 team=24:12", false)]
    [InlineData("2208093440 player=1:56449 team=24:527", false)]
    [InlineData("837367296 calendartab=i1", true)]
    [InlineData(null, false)]
    public void Ours(string key, bool ours) => Assert.Equal(ours, GlideWhose.Ours(key, Mine));

    [Theory]
    [InlineData("1 team=24:527", "2", true)]                                                      // Tactics and one of its tabs
    [InlineData("3720559105", "3720559106", true)]                                               // News, For You
    [InlineData("1 player=1:5 team=24:527", "2 player=1:5", true)]                               // one player's pages
    [InlineData("1 player=1:5 team=24:527", "2 player=1:6 team=24:527", false)]                 // another player's
    [InlineData("1 player=1:5 team=24:527", "2 team=24:527", false)]                             // from the player to our team
    [InlineData("1 team=24:12", "2 team=24:527", false)]                                          // another club's page, ours
    [InlineData("1 comp=7:3", "2 comp=7:3 season=i2026", true)]
    [InlineData("1", null, false)]
    public void Same(string a, string b, bool same) { Assert.Equal(same, GlideWhose.Same(a, b, Mine)); Assert.Equal(same, GlideWhose.Same(b, a, Mine)); }
}
