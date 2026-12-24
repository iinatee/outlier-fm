using System.Collections.Generic;
using System.Linq;
using Xunit;
using static Outlier.RolePathRule;

namespace Outlier.Tests;

// The run of a role on the roles pop-up: from the places and times of FM's picture to what is drawn
public class RolePathRuleTests
{
    private static readonly (float, float) Early = (0.167f, 0.167f), Late = (0.833f, 0.833f);      // an even pace
    private static Leg To(float start, (float, float) from, (float, float) to) => new(start, from, to, true, Early, Late, default, default);
    private static Leg Stay(float start, (float, float) at) => new(start, at, default, false, default, default, default, default);
    private static void Near(float want, float got, float by = 0.01f) => Assert.InRange(got, want - by, want + by);

    [Fact]
    public void AnEvenPaceIsHalfwayAtHalfTheTime()
    {
        var legs = new[] { To(10, (0, 100), (50, 0)), Stay(30, (50, 0)) };
        Assert.Equal((0f, 100f), At(legs, 0));           // before he leaves
        var p = At(legs, 20); Near(25, p.X, 0.2f); Near(50, p.Y, 0.3f);
        Assert.Equal((50f, 0f), At(legs, 90));
    }

    [Fact]
    public void ASlowStartIsBehindAtHalfTheTime() => Assert.True(Pace(0.5f, (0.9f, 0f), (1f, 0.4f)) < 0.35f);

    [Fact]
    public void AWayWithHandlesSwingsOut()
    {
        var legs = new[] { new Leg(0, (0, 0), (100, 0), true, Early, Late, (0, 40), (0, 40)), Stay(10, (100, 0)) };
        Near(30, At(legs, 5).Y, 0.5f);
        Near(50, At(legs, 5).X, 0.5f);
    }

    [Fact]
    public void TheWayIsInSharesOfThePitch()
    {
        var way = Way(new[] { To(0, (0, 456), (296, 0)), Stay(60, (296, 0)) }, 60, 30, 296, 456);
        Assert.Equal(31, way.Length);
        Assert.Equal((0f, 1f), way[0]); Assert.Equal((1f, 0f), way[^1]);
        Near(0.5f, Along(way, 0.5f).X);
    }

    [Theory]
    [InlineData(0.8f, -1, true)]        // drawn on the right, plays on the left
    [InlineData(0.8f, 1, false)]
    [InlineData(0.8f, 0, false)]        // nobody knows where
    [InlineData(0.2f, 1, true)]
    [InlineData(0.51f, -1, false)]      // in the middle: no side to be on
    public void OnTheSideHePlaysOn(float x, int side, bool turned) => Assert.Equal(turned, Turned(new[] { (x, 0.9f), (x, 0.2f) }, side));

    private static float Bend((float X, float Y)[] w) => Enumerable.Range(1, w.Length - 2).Max(i =>
        System.MathF.Abs(System.MathF.IEEERemainder(System.MathF.Atan2(w[i + 1].Y - w[i].Y, w[i + 1].X - w[i].X) - System.MathF.Atan2(w[i].Y - w[i - 1].Y, w[i].X - w[i - 1].X), 2 * System.MathF.PI)));

    [Fact]
    public void AWobbleGoesAndATurnStays()
    {
        // up 80, with a wobble of 2, then 60 to the right
        var way = Enumerable.Range(0, 81).Select(i => (50f + (i % 8 < 4 ? 2f : 0f), 150f - i)).Concat(Enumerable.Range(1, 60).Select(i => (50f + i, 70f))).ToArray();
        var clean = Clean(way, 6f, 18f);
        Assert.Equal(way.Length, clean.Length);
        Assert.Equal(way[0], clean[0]); Assert.Equal(way[^1], clean[^1]);
        Assert.All(clean.Take(70), p => Assert.InRange(p.X, 49f, 53f));
        for (int i = 2; i < 70; i++) Assert.True(clean[i].Y <= clean[i - 1].Y);                // he never goes back
        Assert.Contains(clean, p => System.Math.Abs(p.X - 51) < 3 && System.Math.Abs(p.Y - 70) < 3);           // the corner is where it was
    }

    [Fact]
    public void ATangleIsOneRun()
    {
        // the Covering centre-back of 0.18: a few steps to the side, then sharply back and past where he was
        var way = Enumerable.Range(0, 14).Select(i => (100f + i, 130f)).Concat(Enumerable.Range(1, 30).Select(i => (113f - i * 0.2f, 130f + i * 0.8f))).ToArray();
        var clean = Clean(way, 6f, 18f);
        Assert.Equal(way[0], clean[0]); Assert.Equal(way[^1], clean[^1]);
        Assert.All(clean, p => Near(100f + (p.Y - 130f) * 7f / 24f, p.X, 0.05f));                                  // one straight line
        Assert.NotNull(Points(Rounded(clean).Line));
    }

    [Fact]
    public void AShortHookAtTheStartGoesAndTheRunStays()
    {
        var way = Enumerable.Range(0, 11).Select(i => (60f + i, 200f)).Concat(Enumerable.Range(1, 90).Select(i => (70f, 200f - i))).ToArray();
        var (line, _) = Rounded(Clean(way, 6f, 18f));
        Assert.Equal((60f, 200f), line[0]); Near(110, line[^1].Y); Assert.True(Bend(line) < 0.02f);
    }

    [Theory]
    [InlineData(0.60f, 0.68f)]      // the Ball-Playing centre-back of 0.18, right of the middle
    [InlineData(0.74f, 0.70f)]
    [InlineData(0.45f, 0.30f)]
    [InlineData(0.55f, 0.98f)]      // a long way out to the side: he starts near the middle
    public void OneWhoPlaysInTheMiddleStandsThere(float from, float to)
    {
        var way = Enumerable.Range(0, 21).Select(i => (from + (to - from) * i / 20, 0.8f - 0.02f * i)).ToArray();
        float by = Middle(way); var (lo, hi) = Wide(way);
        Assert.InRange(way[0].Item1 + by, 0.4199f, 0.5801f);
        if (hi - lo < 0.15f) Near(0.5f, (lo + hi) / 2 + by);
        float last = -1;
        for (int i = 0; i <= 100; i++)
        {
            float x = Across(i / 100f, by, lo, hi);                                                    // the others make room, and stay on the pitch
            Assert.InRange(x, 0f, 1f); Assert.True(x > last); last = x;
        }
        Near(from + by, Across(from, by, lo, hi)); Near(to + by, Across(to, by, lo, hi));
    }

    [Fact]
    public void CornersAreRoundAndHeIsOnTheLine()
    {
        var way = Enumerable.Range(0, 41).Select(i => (0f, 2f * i)).Concat(Enumerable.Range(1, 40).Select(i => (2f * i, 80f))).ToArray();
        var (line, men) = Rounded(way);
        Assert.Equal(way[0], line[0]); Near(80, line[^1].X); Near(80, line[^1].Y);
        Assert.True(Bend(line) < 0.2f, $"{Bend(line)}");                                       // was a right angle, 1.57
        Assert.Equal(way.Length, men.Length); Near(0, men[0].Y); Near(80, men[^1].X);
        Assert.All(men, p => Assert.True(line.Min(q => System.MathF.Abs(p.X - q.X) + System.MathF.Abs(p.Y - q.Y)) < 1.6f));
    }

    [Fact]
    public void HeWaitsWhereHeWaited()
    {
        var (_, men) = Rounded(new[] { (0f, 0f), (0f, 30f), (0f, 30f), (0f, 30f), (0f, 60f) });
        Assert.Equal(men[1], men[3]); Near(30, men[2].Y, 0.5f);
    }

    [Fact]
    public void OneWhoStaysHasALineAndAPlace()
    {
        var one = Enumerable.Repeat((40f, 50f), 20).ToArray();
        var (line, men) = Rounded(Clean(one, 6f, 18f));
        Assert.All(line, p => Assert.Equal((40f, 50f), p)); Assert.All(men, p => Assert.Equal((40f, 50f), p));
        Assert.Null(Points(line));
        var on = Patch(line, 100, 100);
        Assert.True(on[49 * 100 + 40] > 0.09f); Assert.Equal(0f, on[49 * 100 + 70]);
    }

    [Fact]
    public void ThePatchIsSoftAtItsEdgeAndStrongerAtTheEnd()
    {
        var line = Enumerable.Range(0, 61).Select(i => (20f + i, 30f)).ToArray();
        var on = Patch(line, 100, 80);
        float At(int x, int y) => on[(79 - y) * 100 + x];                                       // its lowest row is first
        Assert.InRange(At(20, 30), 0.09f, 0.16f); Assert.InRange(At(79, 30), 0.27f, 0.30f);
        for (int x = 21; x < 80; x++) Assert.InRange(At(x, 30) - At(x - 1, 30), -0.001f, 0.01f);    // no seams
        Assert.InRange(At(50, 44), 0.01f, At(50, 30) * 0.9f); Assert.Equal(0f, At(50, 47)); Assert.Equal(0f, At(98, 30));
        Assert.True(on.All(v => v is >= 0 and <= 0.3001f));
    }

    [Theory]
    [InlineData(75, 100, -1.5708f, 17)]        // room enough
    [InlineData(12, 100, 3.14159f, 6)]         // at the line on the left (0.17: the arrow stood half out)
    [InlineData(144, 100, 0f, 0)]
    [InlineData(75, 10, -1.5708f, 4)]
    public void TheArrowStaysOnThePitch(float x, float y, float way, float room) => Near(room, Room((x, y), way, 150, 231), 0.02f);

    [Fact]
    public void AnArrowOnlyForARun()
    {
        Assert.Null(Points(new List<(float, float)> { (10, 10) }));
        Assert.Null(Points(new List<(float, float)> { (10, 10), (12, 14) }));
        Near(-1.5708f, Points(new List<(float, float)> { (10, 100), (10, 50), (10, 49) })!.Value);        // up the pitch
    }

    [Fact]
    public void TheFormationStandsThenRunsWaitsAndStartsAgain()
    {
        const float Before = In + Beat;
        Assert.Equal(0f, Clock(0, 4).Show); Assert.Equal((0f, 1f), Clock(In + Beat / 2, 4));       // nobody runs before all are there
        for (float t = 0; t < In; t += 0.05f) Assert.Equal(0f, Clock(t, 4).Run);
        Near(0.5f, Clock(Before + 2, 4).Run); Assert.Equal(1f, Clock(Before + 2, 4).Show);
        Assert.Equal((1f, 1f), Clock(Before + 4.5f, 4));
        Assert.True(Clock(Before + 4 + Hold + Out - 0.05f, 4).Show < 0.2f);
        Near(0.025f, Clock(Before + 4 + Hold + Out + Before + 0.1f, 4).Run);
    }

    [Fact]
    public void AManGlidesWhereTheLineHasCorners()
    {
        var way = new[] { (0f, 0f), (10f, 0f), (20f, 0f), (20f, 10f), (20f, 20f) };
        for (int i = 0; i < way.Length; i++) { var p = Glide(way, i / 4f); Near(way[i].Item1, p.X, 0.001f); Near(way[i].Item2, p.Y, 0.001f); }      // through every place
        float Kink(System.Func<float, (float X, float Y)> at) { var a = at(0.49f); var b = at(0.5f); var c = at(0.51f); return System.MathF.Abs(c.X - 2 * b.X + a.X) + System.MathF.Abs(c.Y - 2 * b.Y + a.Y); }
        Assert.True(Kink(u => Glide(way, u)) < Kink(u => Along(way, u)) / 3);
        Assert.Equal((5f, 5f), Glide(new[] { (5f, 5f), (5f, 5f) }, 0.3f));
    }

    [Fact]
    public void TheLineBehindHimEndsWhereHeIs()
    {
        var way = new[] { (0f, 0f), (1f, 0f), (4f, 0f), (8f, 0f), (12f, 0f) };
        Assert.Single(Behind(way, 0f, 3f));                                    // he hasn't left
        Assert.Equal(new[] { (0f, 0f), (4f, 0f), (6f, 0f) }, Behind(way, 0.625f, 3f).ToArray());
        Assert.Equal((12f, 0f), Behind(way, 1f, 3f)[^1]);
    }
}
