using System;
using Xunit;

namespace Outlier.Tests;

public class NameSpotsTests
{
    // Nathan's picture of 23 Dec (an attacking corner), on the pitch as tactics.py sizes it
    static readonly float[] X = { 545, 432, 312, 89, 471, 405, 456, 533, 469, 342 }, Y = { 40, 122, 255, 255, 285, 308, 312, 323, 371, 392 };
    static readonly float[] W = { 40, 52, 76, 70, 30, 50, 86, 58, 62, 70 };

    static float[] High(int n) { var h = new float[n]; Array.Fill(h, 21f); return h; }

    static float Left(int[] side, float[] x, float[] y, float[] w, float wide = 600f, float high = 700f)
    {
        float sum = 0f; for (int i = 0; i < x.Length; i++) sum += NameSpots.Over(i, side[i], side, x, y, w, High(x.Length), wide, high); return sum;
    }

    [Fact]
    public void NoNameLiesOverAnythingInARealCorner() => Assert.True(Left(NameSpots.Place(X, Y, W, High(10), 600f, 700f), X, Y, W) < 0.5f);

    [Fact]
    public void AloneTheNameIsBelow() => Assert.Equal(new[] { NameSpots.Below }, NameSpots.Place(new[] { 100f }, new[] { 100f }, new[] { 60f }, High(1), 600f, 700f));

    [Fact]
    public void AtTheBottomEdgeItGoesAbove() => Assert.Equal(NameSpots.Above, NameSpots.Place(new[] { 100f }, new[] { 672f }, new[] { 60f }, High(1), 600f, 700f)[0]);

    [Fact]
    public void AtTheLeftEdgeItIsNotCut()
    {
        var s = NameSpots.Place(new[] { 2f }, new[] { 100f }, new[] { 80f }, High(1), 600f, 700f)[0];
        Assert.Equal(NameSpots.Right, s);
    }

    [Fact]
    public void AnEmptyNameTakesNoRoom() => Assert.Equal(NameSpots.Below, NameSpots.Place(new[] { 100f, 100f }, new[] { 100f, 130f }, new[] { 0f, 60f }, High(2), 600f, 700f)[0]);

    [Fact]
    public void ThreeInARowAreAllReadable()
    {
        float[] x = { 300, 330, 360 }, y = { 300, 300, 300 }, w = { 80, 80, 80 };
        Assert.True(Left(NameSpots.Place(x, y, w, High(3), 600f, 700f), x, y, w) < 0.5f);
    }
}
