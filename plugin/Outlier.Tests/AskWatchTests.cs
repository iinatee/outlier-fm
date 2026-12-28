using System.Linq;
using Xunit;

namespace Outlier.Tests;

public class AskWatchTests
{
    private float _t = 1f;
    private readonly AskWatch _w = new();
    public AskWatchTests() => _w.Turn(_t);

    // one stretch: so many kinds asked with names, of which so many answered; and as many asks as you like that are answered as ever
    private string Stretch(int kinds, int answered, int others = 0, int dropped = 0)
    {
        for (int i = 0; i < kinds; i++) { var k = _w.Of("P" + i, true); k.Sent++; if (i < answered) k.Came++; else if (i < answered + dropped) k.Dropped++; }
        for (int i = 0; i < others; i++) { var k = _w.Of("O" + i % 200, false); k.Sent++; k.Came++; }
        return _w.Turn(_t += AskWatch.Every);
    }

    [Fact]
    public void ASilenceAmongThousandsOfAnswersIsSaidOnceAndItsEndToo()
    {
        Assert.Null(Stretch(36, 34, 5000)); Assert.Null(Stretch(36, 34, 5000)); Assert.Null(Stretch(36, 2, 5000));
        string begins = Stretch(36, 2, 5000);      // the stretch before is judged
        Assert.StartsWith("asks: FM left 32 of 234 kinds", begins); Assert.Contains("(32 of them asked with names", begins); Assert.Contains("P10", begins);
        Assert.Null(Stretch(0, 0, 5000));          // the others are answered all along: that is no end
        Assert.Null(Stretch(36, 34, 5000));
        Assert.Equal("asks: FM answers those again, after about 30 s", Stretch(0, 0));
        Assert.Null(Stretch(0, 0));
    }

    [Fact]
    public void NothingIsSaidOfWhatFmNeverAnswered() { for (int i = 0; i < 5; i++) Assert.Null(Stretch(60, 10, 100)); }

    [Fact]
    public void AnAnswerThatTakesAMomentIsNoSilence()
    {
        Stretch(30, 30);
        var late = Enumerable.Range(0, 30).Select(i => _w.Of("P" + i, true)).ToList();
        foreach (var k in late) k.Sent++;
        Assert.Null(_w.Turn(_t += AskWatch.Every));
        foreach (var k in late) k.Came++;
        Assert.Null(_w.Turn(_t += AskWatch.Every));
    }

    [Fact]
    public void WhatIsLetGoOfIsNotMissed() { Stretch(30, 30); Stretch(30, 0, 0, 30); Assert.Null(Stretch(0, 0)); }
}
