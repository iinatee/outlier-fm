using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;
using Spot = Outlier.Standstill.Spot;

namespace Outlier.Tests;

public class PageTurnTests
{
    // the contract panel: promises, terms, a staff member's terms; then the two parts at the right, one for each of a player's
    private const int Promises = 0, Terms = 1, Staff = 2, SideOne = 3, SideTwo = 4;

    private readonly PageTurn _t = new(3, 2);
    private bool[] _fm = new bool[5];
    private int At(float now, params int[] shown) { _fm = Enumerable.Range(0, 5).Select(i => shown.Contains(i)).ToArray(); return _t.Look(i => _fm[i], now); }
    private bool[] Dark => Enumerable.Range(0, 5).Select(_t.Dark).ToArray();

    [Fact]
    public void ThePanelsFirstPageIsNoTurn()
    {
        Assert.Equal(-1, At(0f, Promises, SideOne));
        Assert.Equal(Promises, _t.On);
        Assert.DoesNotContain(true, Dark);      // nothing is touched while the panel opens
    }

    [Fact]
    public void NorIsOneThatComesAMomentAfterThePanel()
    {
        Assert.Equal(-1, At(0f));
        Assert.Equal(-1, At(0.02f));
        Assert.Equal(-1, At(0.04f, Promises));
        Assert.Equal(Promises, _t.On);
    }

    // 23 Dec 03:20:53 and 03:21:03: ten seconds on the promises, then the terms, which were in view from their first frame
    [Fact]
    public void TheTermsAreDarkBeforeFmShowsThem()
    {
        for (float t = 0; t < 10f; t += 0.25f)
        {
            Assert.Equal(-1, At(t, Promises, SideOne));
            Assert.Equal(t >= PageTurn.Away, _t.Dark(Terms));
        }
        Assert.Equal(new[] { false, true, true, false, true }, Dark);
        Assert.Equal(Terms, At(10.1f, Terms, SideTwo));
        Assert.True(_t.Came(Terms) && _t.Came(SideTwo));
        Assert.Equal(new[] { false, false, true, false, false }, Dark);     // nor is the page that was left, for the moment
        Assert.Equal(-1, At(10.12f, Terms, SideTwo));
        Assert.False(_t.Came(Terms));
        At(10.5f, Terms, SideTwo);
        Assert.Equal(new[] { true, false, true, true, false }, Dark);
        Assert.Equal(Promises, At(11f, Promises, SideOne));     // and back
    }

    [Fact]
    public void ATurnWithBothPagesOnForAFrameIsOneTurn()
    {
        At(0f, Promises); At(1f, Promises);
        Assert.Equal(Terms, At(1.02f, Promises, Terms));
        Assert.Equal(-1, At(1.04f, Promises, Terms));
        Assert.Equal(-1, At(1.06f, Terms));
        Assert.Equal(Terms, _t.On);
    }

    [Fact]
    public void ATurnRightAfterThePanelOpenedIsATurnToo()
    {
        At(0f, Promises);
        Assert.Equal(Terms, At(0.1f, Terms));
        Assert.False(_t.Came(Terms));       // it wasn't dark yet
    }

    // FM takes a page off for a frame or two to fill it again
    [Fact]
    public void ThePageThatBlinksIsLeftAlone()
    {
        At(0f, Terms); At(1f, Terms);
        Assert.Equal(-1, At(1.02f));
        Assert.Equal(-1, At(1.05f));
        Assert.False(_t.Dark(Terms));
        Assert.Equal(-1, At(1.08f, Terms));
        Assert.False(_t.Came(Terms));
    }

    // away while a club thinks it over, then the same page again: seen at once, nothing is made anew
    [Fact]
    public void TheSamePageAfterAWhileIsNoTurn()
    {
        At(0f, Terms); At(1f); At(2f);
        Assert.True(_t.Dark(Terms));
        Assert.Equal(-1, At(2.02f, Terms));
        Assert.False(_t.Dark(Terms));
        Assert.True(_t.Came(Terms));
    }

    [Fact]
    public void ANegotiationThatBecomesPossibleLaterIsATurn()
    {
        At(0f); At(1f);
        Assert.Equal(Terms, At(5f, Terms));
    }

    [Fact]
    public void WhateverFmShowsIsNeverDark()
    {
        var r = new System.Random(3);
        float t = 0;
        for (int n = 0; n < 5000; n++)
        {
            t += (float)r.NextDouble() * 0.4f;
            At(t, Enumerable.Range(0, 5).Where(_ => r.Next(3) == 0).ToArray());
            for (int i = 0; i < 5; i++) if (_fm[i]) Assert.False(_t.Dark(i));
        }
    }

    // ---- standing still ----

    private static List<Spot> Row(params float[] tops) => tops.Select((y, i) => new Spot(i + 1, 40, y, 300, 35)).ToList();

    [Fact]
    public void APageIsStillAfterTwoLooksWithoutAChange()
    {
        var s = new Standstill();
        Assert.False(s.Look(Row(0, 35)));
        Assert.False(s.Look(Row(0, 35)));
        Assert.True(s.Look(Row(0, 35)));
        Assert.True(s.Look(Row(0, 35.4f)));     // a dot's rounding
        Assert.False(s.Look(Row(0, 38)));       // a row made room for something
        Assert.False(s.Look(Row(0, 38)));
        Assert.True(s.Look(Row(0, 38)));
        Assert.False(s.Look(Row(0, 38, 73)));   // one more row
    }

    [Fact]
    public void APageOfNothingIsNotStill()
    {
        var s = new Standstill();
        for (int i = 0; i < 5; i++) Assert.False(s.Look(new List<Spot>()));
    }

    [Fact]
    public void AfterSomethingWasDrawnItStartsAgain()
    {
        var s = new Standstill();
        s.Look(Row(0)); s.Look(Row(0)); s.Look(Row(0));
        s.Clear();
        Assert.False(s.Look(Row(0)));
        Assert.False(s.Look(Row(0)));
        Assert.True(s.Look(Row(0)));
    }

    [Fact]
    public void WhatMovedIsNamed()
    {
        Assert.False(Standstill.Between(Row(0, 35), Row(0, 35.2f)).Any);
        var c = Standstill.Between(Row(0, 35, 70), new() { new(1, 40, 0, 300, 35), new(2, 40, 41, 300, 35), new(9, 40, 90, 300, 35) });
        Assert.Equal((1, 1, 1), (c.Moved, c.Came, c.Went));
        Assert.Equal((35f, 41f), (c.From.Y, c.To.Y));
        c = Standstill.Between(Row(0), new() { new(1, 40, 0, 300, 35), new(7, 40, 90, 300, 35) });
        Assert.Equal((0, 1, 7L), (c.Moved, c.Came, c.To.Id));
    }

    // 0.12.0's log, 23 Dec 04:41 to 04:43: "0 moved, 7 came, 0 went" at every look, on pages that stood still
    [Fact]
    public void WhatIsInTheListTwiceIsOneThing()
    {
        var twice = Row(0, 35); twice.AddRange(Row(0));
        Assert.False(Standstill.Between(twice, twice).Any);
        Assert.False(Standstill.Between(Row(0, 35), twice).Any);
    }
}
