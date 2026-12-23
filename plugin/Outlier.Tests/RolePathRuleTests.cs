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

    [Fact]
    public void FewerPointsButTheLastOne()
    {
        var way = Enumerable.Range(0, 101).Select(i => (0.5f, 1f - i / 100f)).ToArray();
        var few = Thinned(way, 150, 231, 10);
        Assert.InRange(few.Count, 20, 24);
        Assert.Equal((75f, 0f), few[^1]);
        Assert.Single(Thinned(new[] { (0.5f, 0.5f), (0.5f, 0.5f) }, 150, 231, 2));       // he stays: one place
    }

    [Fact]
    public void DashesGoRoundTheCorner()
    {
        var d = Dashes(new List<(float, float)> { (0, 0), (6, 0), (6, 10) }, 4, 4);
        Near(8, d.Sum(x => System.Math.Abs(x.B.X - x.A.X) + System.Math.Abs(x.B.Y - x.A.Y)));       // 0 to 4, then 8 to 12 of 16
        Assert.Equal((0f, 0f), d[0].A); Assert.Equal((4f, 0f), d[0].B); Near(2, d[1].A.Y); Near(6, d[^1].B.Y);
    }

    [Fact]
    public void AnArrowOnlyForARun()
    {
        Assert.Null(Points(new List<(float, float)> { (10, 10) }));
        Assert.Null(Points(new List<(float, float)> { (10, 10), (12, 14) }));
        Near(-1.5708f, Points(new List<(float, float)> { (10, 100), (10, 50), (10, 49) })!.Value);        // up the pitch
    }

    [Fact]
    public void RunsWaitsAndStartsAgain()
    {
        Near(0.5f, Clock(2, 4).Run); Assert.Equal(1f, Clock(2, 4).Show);
        Assert.Equal((1f, 1f), Clock(4.5f, 4));
        Assert.True(Clock(4 + Hold + Out - 0.05f, 4).Show < 0.2f);
        Near(0.025f, Clock(4 + Hold + Out + 0.1f, 4).Run);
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
