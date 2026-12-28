using System;
using System.Collections.Generic;
using Outlier;
using Xunit;

namespace Outlier.Tests;

public class RailRestTests
{
    // The tips over the pros and cons and the ratings' bars (Tip.Info.Rest)
    [Fact]
    public void AShorterTimeForSmallThingsCloseTogether()
    {
        var r = new RailRest(0.3f);
        for (int i = 0; i < 10; i++) Assert.False(r.On("disc" + i, i * 0.1f));      // running across them
        Assert.False(r.On("disc9", 1.15f));
        Assert.True(r.Due(1.21f)); Assert.True(r.On("disc9", 1.21f));
        Assert.False(r.On("disc8", 1.22f));
    }

    private const float Frame = 1f / 60f;

    // The list as Rail.cs and Tip.cs run it: a look when the mouse has moved, half a second after the last one, or when one is asked
    // for. at: the row under the mouse at a time (null: something lies over the list). Gives when each row's tooltip came up.
    private static (List<(string Row, float At)> Shown, int Asked) Run(float until, Func<float, string> at, Func<float, bool> moves, float start = 5000f)
    {
        var rest = new RailRest();
        var shown = new List<(string, float)>();
        string over = "", up = null; float looked = -9f; bool again = false; int asked = 0;
        for (int i = 0; i * Frame < until; i++)
        {
            float t = i * Frame, now = start + t;
            string row = at(t);
            if (over != "" && row != null && row != over) { over = ""; rest.On("", now); }                 // Rail.Mouse
            if (over != "" && rest.Due(now)) { again = true; asked++; }
            if (!moves(t) && !again && now - looked < 0.5f) continue;
            looked = now; again = false;
            if (row == null) { up = null; continue; }
            over = row;
            string now_ = rest.On(row, now) ? row : null;
            if (now_ != null && now_ != up) shown.Add((now_, t));
            up = now_;
        }
        return (shown, asked);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]                                              // a mouse that lies still brings no look by itself
    public void ShowsOnceTheMouseHasRestedOnARow(bool moves)
    {
        var (shown, _) = Run(5f, _ => "squad", _ => moves);
        var one = Assert.Single(shown);
        Assert.Equal("squad", one.Row);
        Assert.InRange(one.At, RailRest.Time - 0.01f, RailRest.Time + 0.04f);
    }

    [Theory]
    [InlineData(0.1f)]
    [InlineData(0.25f)]
    [InlineData(0.45f)]
    public void GoingOverTheListShowsNone(float each)
    {
        Assert.Empty(Run(19 * each, t => "row " + (int)(t / each), _ => true).Shown);
    }

    [Fact]
    public void TheNextRowStartsAnewAfterATooltip()
    {
        var (shown, _) = Run(4f, t => t < 2f ? "squad" : "tactics", t => t is > 1.9f and < 2.1f);
        Assert.Equal(2, shown.Count);
        Assert.InRange(shown[1].At - 2f, RailRest.Time - 0.03f, RailRest.Time + 0.04f);
    }

    [Fact]
    public void LeavingAndComingBackStartsAnew()
    {
        var (shown, _) = Run(3f, t => t is > 1.5f and < 1.6f ? "" : "squad", t => t is > 1.4f and < 1.7f);
        Assert.Equal(2, shown.Count);
        Assert.InRange(shown[1].At - 1.6f, RailRest.Time - 0.03f, RailRest.Time + 0.04f);
    }

    [Fact]
    public void WhatLiesOverTheListTakesTheTimeAway()
    {
        var (shown, asked) = Run(6f, t => t is > 0.4f and < 3f ? null : "squad", _ => false);
        var one = Assert.Single(shown);
        Assert.True(one.At > 3f + RailRest.Time - 0.03f, one.At.ToString());
        Assert.InRange(asked, 1, 2);                                 // not a look for every frame under a pop-up
    }

    [Fact]
    public void ALongSessionKeepsTheTime()
    {
        Assert.InRange(Assert.Single(Run(3f, _ => "squad", _ => false, 60000f).Shown).At, RailRest.Time - 0.02f, RailRest.Time + 0.05f);
    }
}
