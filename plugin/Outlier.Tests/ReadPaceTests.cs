using System;
using System.Linq;
using Outlier;
using Xunit;

namespace Outlier.Tests;

// How soon the league is read after a save is loaded. The times of the screens and what was asked are those of the logs of the runs of 27 Dec 2026.
public class ReadPaceTests
{
    // Arsenal's league in November of the first season: 640 players, 391 of them with 300 minutes, 18,281 asks, 495 never answered
    private const int Players = 640, Asks = 18281;
    private static readonly float[] Opened = { 2.65f, 7.0f, 11.33f, 26.52f };      // the club page, Finances, the Data Hub, the club page: seconds after the read began

    // As it was up to 0.46: a step a frame, nothing for 2.5 s after a screen. It is here to show that this is what happened
    private static float Before(int steps, float[] opened, float fps)
    {
        float t = 0.5f;
        for (int n = 0; n < steps; t += 1 / fps) if (!opened.Any(o => t >= o && t < o + 2.5f)) n++;
        return t + 1.5f;
    }

    [Theory]
    [InlineData(640 + 391 + 165, false, 22.0f)]     // 0.45.1, nothing opened
    [InlineData(640 + 391 + 165, true, 32.1f)]      // 0.46.0, the four screens above
    [InlineData(450 + 231 + 100, false, 15.8f)]     // 0.46.0, the save loaded after it
    public void OneStepAFrameAndAPauseAfterEveryScreenIsWhatTookSoLong(int steps, bool screens, float log) =>
        Assert.InRange(Before(steps, screens ? Opened : Array.Empty<float>(), 60f), log - 1f, log + 1f);

    // Seconds from the read's beginning until the figures are there; ask: what one costs, in milliseconds
    private static float Read(float[] opened, float fps, double ask, Func<float, bool> wanted)
    {
        float t = 0.1f; double left = Asks;
        for (; left > 0; t += 1 / fps)
        {
            float open = opened.Where(o => t >= o).Select(o => t - o).DefaultIfEmpty(100f).Min();
            left -= Math.Ceiling(ReadPace.Ms(true, true, wanted(t), open, t, false, () => open >= 2.5f) / ask);
            if (t > 100f) break;
        }
        return t + ReadPace.Moment;
    }

    [Theory]
    [InlineData(60f, 0.05)] [InlineData(60f, 0.08)] [InlineData(180f, 0.05)] [InlineData(180f, 0.08)]
    public void APageOpenedRightAfterALoadHasItsScoresWithinSecondsAlsoOnASlowerPc(float fps, double ask)
    {
        float page = Opened[0];
        float at = Read(Opened[..1], fps, ask, t => t >= page);      // Team Data, and nothing else opened
        Assert.InRange(at - page, -3f, fps > 100 ? 2.5f : ask > 0.06 ? 7f : 4.5f);
    }

    [Fact]
    public void TheSameScreensAsInTheRun() => Assert.InRange(Read(Opened, 60f, 0.05, t => t is >= 2.65f and < 7f or >= 11.33f), 5f, 9f);      // it was 32.1

    // The owner's own way of it (0.45.1, 18:32:44): a screen every second or two for forty seconds, no page among them that waits. It took 40.4 s
    [Fact]
    public void ClickingOnFromScreenToScreenDoesNotHoldItUpForLong()
    {
        float[] opened = { 0f, 3.6f, 9.2f, 13f, 14.2f, 20f, 21.6f, 26.1f, 26.8f, 29.3f, 32.5f, 34.2f, 40f };
        Assert.InRange(Read(opened, 180f, 0.05, _ => false), 0f, 9f);
    }

    [Fact]
    public void NothingIsAskedForInTheMomentFmFillsAScreen()
    {
        Assert.Equal(0, ReadPace.Ms(true, true, true, 0.2f, 0, false, () => false));
        Assert.Equal(0, ReadPace.Ms(true, true, false, 0.8f, 0, false, () => false));
        Assert.Equal(0, ReadPace.Ms(true, false, false, 2.6f, 3f, false, () => true));       // the start page after a load takes longer
        Assert.Equal(0, ReadPace.Ms(false, true, false, 1.5f, 0, false, () => false));       // the read of every half hour: as before
    }

    [Fact]
    public void EachHasItsShareOfTheFrame()
    {
        Assert.Equal(ReadPace.WantedMs, ReadPace.Ms(true, true, true, 0.6f, 0, false, () => false));
        Assert.Equal(ReadPace.WantedMs, ReadPace.Ms(true, false, true, 0.6f, 0, false, () => false));      // not even begun, and a page waits
        Assert.Equal(ReadPace.FirstMs, ReadPace.Ms(true, true, false, 1.1f, 0, false, () => false));
        Assert.Equal(ReadPace.FirstMs, ReadPace.Ms(true, false, false, 4.1f, 0, false, () => false));
        Assert.Equal(ReadPace.LaterMs, ReadPace.Ms(false, true, false, 9f, 0, false, () => true));
        Assert.True(ReadPace.FirstMs <= 2.0 && ReadPace.WantedMs <= 6.0);     // performance.md; Idle.PageMs
    }

    [Fact]
    public void WhoeverOpensScreensAllTheTimeAfterALoadStillGetsIt()
    {
        Assert.Equal(0, ReadPace.Ms(true, false, false, 1.2f, 5f, false, () => true));
        Assert.Equal(ReadPace.FirstMs, ReadPace.Ms(true, false, false, 1.2f, 8.1f, false, () => false));
    }

    [Theory]
    [InlineData(true)] [InlineData(false)]
    public void TheContinueCardHoldsItAndCalmLetsItThroughInTheEnd(bool wanted)
    {
        Assert.Equal(0, ReadPace.Ms(true, true, wanted, 5f, 0, true, () => false));
        Assert.True(ReadPace.Ms(true, true, wanted, 5f, 0, true, () => true) > 0);           // after 45 s (Calm.Overdue)
        Assert.True(ReadPace.Ms(true, true, wanted, 0.1f, 0, false, () => true) > 0);        // the same for screens without end
    }

    [Theory]
    [InlineData(18281, 18281, 0, 0f, true)]
    [InlineData(18281, 17786, 495, 0.3f, false)]
    [InlineData(18281, 17786, 495, 0.5f, true)]       // only what FM has of nobody is out
    [InlineData(18281, 17786, 400, 0.5f, false)]
    [InlineData(18281, 17786, 400, 1.6f, true)]
    [InlineData(18281, 9000, 0, 1.6f, false)]
    [InlineData(18281, 9000, 9281, 0.5f, false)]      // half of it out, all of one kind: FM is busy
    [InlineData(18281, 9000, 0, 5.1f, true)]
    public void ItIsOverOnceNothingMoreCanCome(int issued, int answered, int open, float quiet, bool over) => Assert.Equal(over, ReadPace.Over(issued, answered, open, quiet));
}
