using System;
using Xunit;

namespace Outlier.Tests;

public class NameSpotsTests
{
    // The owner's picture of 23 Dec (an attacking corner), on the pitch as tactics.py sizes it
    static readonly float[] X = { 545, 432, 312, 89, 471, 405, 456, 533, 469, 342 }, Y = { 40, 122, 255, 255, 285, 308, 312, 323, 371, 392 };
    static readonly float[] W = { 40, 52, 76, 70, 30, 50, 86, 58, 62, 70 };

    static float[] High(int n) { var h = new float[n]; Array.Fill(h, 21f); return h; }

    static float Left(int[] side, float[] x, float[] y, float[] w, float wide = 600f, float high = 700f)
    {
        float sum = 0f; for (int i = 0; i < x.Length; i++) sum += NameSpots.Over(i, side[i], side, x, y, w, High(x.Length), wide, high); return sum;
    }

    [Fact]
    public void NoNameLiesOverAnythingInARealCorner() => Assert.True(Left(NameSpots.Place(X, Y, W, High(10), 600f, 700f), X, Y, W) < 0.5f);

    // his picture of 23 Dec, 0.11.0: a defending corner, eight of them and the keeper on top of each other
    static readonly float[] DX = { 14.9f, 14.9f, 14.9f, 14.9f, 53.6f, 47f, 33.3f, 53f, -8.7f, 101f, 258f }, DY = { 180f, 202f, 246f, 224f, 204f, 237f, 213f, 219f, 224f, 229f, 112f };
    static readonly float[] DW = { 28, 43, 44, 62, 27, 36, 38, 52, 50, 50, 49 };

    [Fact]
    public void InACrowdANameIsWholeOrLeftOut()
    {
        var s = NameSpots.Place(DX, DY, DW, High(11), 600f, 700f); int shown = 0;
        for (int i = 0; i < s.Length; i++)
        {
            if (s[i] == NameSpots.None) continue;
            shown++; Assert.True(NameSpots.Over(i, s[i], s, DX, DY, DW, High(11), 600f, 700f) <= 0.05f * DW[i] * 21f);
        }
        Assert.True(shown >= 6, $"{shown} shown: {string.Join(",", s)}"); Assert.NotEqual(NameSpots.None, s[9]); Assert.NotEqual(NameSpots.None, s[10]);
    }

    [Fact]
    public void NobodyIsLeftOutWhereThereIsRoom() => Assert.DoesNotContain(NameSpots.None, NameSpots.Place(X, Y, W, High(10), 600f, 700f));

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

    // The passes of the owner's match against Utrecht (24 Dec, 0.21's first test version): "Rodić" lay across the thick line to Perez, and in the
    // pop-up most names across one. In units of the page's pitch, 452 wide: the players' middles and who passed to whom.
    static readonly (float X, float Y, string Name)[] Eleven =
    {
        (37, 147, "Bartlett"), (161, 239, "Gilberto"), (163, 130, "Martelo"), (152, 71, "Spasojević"), (276, 250, "Winklaar"), (256, 178, "Ghorbani"),
        (248, 107, "Rodić"), (276, 24, "Willems"), (293, 210, "Misffut"), (261, 56, "Perez"), (276, 149, "Cáceres")
    };
    static readonly (int A, int B, float Thick)[] Few = { (3, 7, 2.4f), (3, 6, 2.4f), (7, 9, 8f), (9, 6, 8f), (6, 2, 8f), (6, 5, 4.6f), (2, 1, 2.4f), (0, 1, 2.4f), (1, 5, 2.4f), (1, 4, 8f), (5, 4, 2.4f), (8, 4, 2.4f) };
    static readonly (int A, int B, float Thick)[] Rare = { (0, 3, 1.2f), (3, 2, 1.2f), (2, 9, 1.2f), (2, 5, 1.2f), (5, 8, 1.2f), (9, 10, 1.2f), (10, 8, 1.2f), (1, 6, 1.2f) };

    // In the pop-up, with the rare passes too, Ghorbani stands where five lines meet: a thin one is the least there is.
    [Theory]
    [InlineData(1f, 12f, false)]
    [InlineData(1.475f, 15f, true)]
    public void NoNameOnAPassMapLiesAcrossAPass(float k, float radius, bool all)
    {
        float mark = 2f * radius + 4f; int n = Eleven.Length; float[] x = new float[n], y = new float[n], w = new float[n], h = new float[n];
        for (int i = 0; i < n; i++) { x[i] = Eleven[i].X * k - mark / 2f; y[i] = Eleven[i].Y * k - mark / 2f; w[i] = LastMatchPlan.Wide(Eleven[i].Name, 12.5f) + 4f; h[i] = 16f; }
        var lines = new System.Collections.Generic.List<NameSpots.Line>();
        foreach (var set in all ? new[] { Few, Rare } : new[] { Few }) foreach (var (a, b, t) in set) lines.Add(new(Eleven[a].X * k, Eleven[a].Y * k, Eleven[b].X * k, Eleven[b].Y * k, t * radius / 12f));
        var side = NameSpots.Place(x, y, w, h, 452f * k, 293f * k, lines, mark); Assert.DoesNotContain(NameSpots.None, side);
        for (int i = 0; i < n; i++)
        {
            Assert.True(NameSpots.Over(i, side[i], side, x, y, w, h, 452f * k, 293f * k, mark) < 1f, Eleven[i].Name + " lies over another");
            var o = NameSpots.At(side[i], w[i], h[i], mark); float over = NameSpots.Across(x[i] + o.X, y[i] + o.Y, w[i], h[i], lines);
            float thick = 0f; foreach (var q in lines) if (NameSpots.Across(x[i] + o.X, y[i] + o.Y, w[i], h[i], new[] { q }) > 0f) thick = Math.Max(thick, q.Thick);
            Assert.True(all ? thick < 3.1f && over < 80f : thick == 0f, $"{Eleven[i].Name} at {side[i]} lies across a line of {thick:0.0} ({over:0})");
        }
    }

    [Fact]
    public void ALineIsMeasuredWhereItLiesInTheName()
    {
        var q = new[] { new NameSpots.Line(0f, 0f, 100f, 0f, 2f) };
        Assert.Equal(0f, NameSpots.Across(10f, 10f, 20f, 16f, q)); Assert.True(NameSpots.Across(10f, -8f, 20f, 16f, q) > 20f); Assert.Equal(0f, NameSpots.Across(110f, -8f, 20f, 16f, q));
    }
}
