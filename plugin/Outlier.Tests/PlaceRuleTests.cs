using System;
using System.Linq;
using Outlier;
using Xunit;

// Places and sizes in dots of Nathan's picture of the Roda tactic (25 Dec 2026): rows 132.2 apart, one of FM's steps 8.8
public class PlaceRuleTests
{
    private const float Step = 132.2f / 15f, W = 134f, H = 117f;
    private static PlaceRule.Mark M(float x, float y, float side, float up) => new() { X = x, Y = y, W = W, H = H, Dx = side * Step, Dy = -up * Step };
    private static PlaceRule.Mark[] Settle(params PlaceRule.Mark[] all) { PlaceRule.Settle(all, all.Length); return all; }

    [Theory]
    [InlineData(true, 1UL << 51, 1, 8f, 0f)]       // wide centre-back: out, no step forward
    [InlineData(true, 1UL << 54, 2, 8f, 4f)]       // overlapping: out and forward
    [InlineData(true, 1UL << 52, 0, -8f, 0f)]      // inside full-back
    [InlineData(true, 1UL << 27, 3, -8f, 6f)]      // inside forward
    [InlineData(true, 1UL << 38, 4, 0f, 8f)]       // advanced wing-back
    [InlineData(false, 1UL << 6, 1, 8f, 0f)]       // wide centre-back without the ball
    [InlineData(false, 1UL << 7, 3, 8f, 4f)]       // stopping
    [InlineData(false, 1UL << 8, -1, 8f, -4f)]     // covering
    [InlineData(false, 1UL << 14, -1, 0f, -2f)]    // holding wing-back
    [InlineData(false, 1UL << 13, 2, 0f, 4f)]      // pressing wing-back
    [InlineData(false, 1UL << 40, 2, -8f, 4f)]     // inside outlet winger
    [InlineData(true, 1UL << 6, 0, 0f, 0f)]        // the same bit is another role with the ball
    public void ARoleGoesWhereItsNameSays(bool with, ulong role, int fm, float side, float up) => Assert.Equal((side, up), PlaceRule.Of(with, role, fm));

    [Fact]
    public void NineteenRolesGoToASide()
        => Assert.Equal(19, Enumerable.Range(0, 60).Sum(b => (PlaceRule.Of(true, 1UL << b, 0).Side != 0 ? 1 : 0) + (PlaceRule.Of(false, 1UL << b, 0).Side != 0 ? 1 : 0)));

    [Fact]
    public void CombinedIsTheMiddleAndNotRounded() => Assert.Equal((4f, -1f), PlaceRule.Both((0f, 0f), (8f, -2f)));

    [Theory]
    [InlineData(94f, -1)] [InlineData(369f, 0)] [InlineData(372f, 0)] [InlineData(506f, 1)]
    public void OutIsAwayFromTheMiddle(float x, int half) => Assert.Equal(half, PlaceRule.Half(x, 369f, 137f));

    [Fact]
    public void TheRodaTacticWithoutTheBallIsAsDrawn()
    {
        var r = Settle(M(369, 783, 0, 0), M(232, 652, 0, 0), M(369, 652, 0, -4), M(506, 652, 8, 0), M(94, 521, 0, 4), M(277, 521, 0, 0), M(460, 521, 0, -2),
            M(644, 521, 0, 4), M(277, 257, 0, 0), M(460, 257, 0, 0), M(369, 125, 0, -4));
        Assert.Equal(new[] { 0, 0, 14, 0, -35, 0, 14, -35, 0, 0, 15 }, r.Select(m => (int)MathF.Round(m.Dy)));
        Assert.Equal(71, MathF.Round(r[3].Dx)); Assert.All(r.Where((_, i) => i != 3), m => Assert.Equal(0f, m.Dx));
    }

    [Fact]
    public void AFullBackComingInsideStopsBesideTheCentreBack()
    {
        var r = Settle(M(94, 652, 8, 0), M(277, 652, 0, 0));
        Assert.Equal(49f, r[0].Dx, 0.1f); Assert.Equal(0f, r[1].Dx);
    }

    // whatever the formation: a move gets shorter or stays, never turns, and markers that had room don't lie over each other
    [Fact]
    public void NobodyIsCoveredOrPushed()
    {
        var any = new Random(7);
        for (int t = 0; t < 3000; t++)
        {
            var at = (from c in Enumerable.Range(0, 5) from w in Enumerable.Range(0, 6) select (c, w)).OrderBy(_ => any.Next()).Take(11);
            var all = at.Select(p => M(94 + 137.5f * p.c, 125 + 132.2f * p.w, any.Next(-1, 2) * 8, any.Next(-4, 5) * 2)).ToArray();
            var was = all.ToArray(); PlaceRule.Settle(all, all.Length);
            for (int i = 0; i < 11; i++)
            {
                Assert.True(all[i].Dx * was[i].Dx >= 0 && Math.Abs(all[i].Dx) <= Math.Abs(was[i].Dx) + 0.01f);
                Assert.True(all[i].Dy * was[i].Dy >= 0 && Math.Abs(all[i].Dy) <= Math.Abs(was[i].Dy) + 0.01f);
                for (int j = 0; j < i; j++)
                {
                    float x = W - Math.Abs(all[i].X + all[i].Dx - all[j].X - all[j].Dx), y = H - Math.Abs(all[i].Y + all[i].Dy - all[j].Y - all[j].Dy);
                    Assert.True(x < 0.6f || y < 0.6f, $"try {t}: {x} by {y}");
                }
            }
        }
    }

    [Fact]
    public void PlacesTooCloseToBeginWithAreLeft()
    {
        var r = Settle(M(100, 100, 1, 1), M(150, 120, -1, -1));
        Assert.Equal(Step, r[0].Dx, 0.001f); Assert.Equal(-Step, r[1].Dx, 0.001f);
    }

    [Theory]
    [InlineData(783f, 58f, 35f, 17f, 35f)]        // room below for all of it
    [InlineData(810f, 58f, 35f, 17f, 17f)]        // near the goal line: FM's own step, not more
    [InlineData(783f, 58f, -35f, 17f, -35f)]
    [InlineData(150f, 58f, -35f, 17f, -17f)]
    public void AMoveEndsAtTheEdgeOfThePitch(float at, float half, float move, float spare, float got) => Assert.Equal(got, PlaceRule.Within(at, half, move, 87f, 879f, spare));

    [Fact]
    public void TheGlideStartsAtTheOldPlaceAndEndsAtTheNew()
    {
        Assert.Equal(1f, PlaceRule.Left(0f)); Assert.Equal(0f, PlaceRule.Left(PlaceRule.Glide)); Assert.InRange(PlaceRule.Left(0.15f), 0.1f, 0.2f);
    }

    // The frames of Nathan's 0.34 run in which a role changed took 122 to 265 ms: longer than the whole glide was
    [Theory]
    [InlineData(0.122f)] [InlineData(0.265f)] [InlineData(3f)]
    public void ALongFrameDoesNotEatTheGlide(float slow)
    {
        float t = PlaceRule.On(0f, slow); Assert.InRange(PlaceRule.Left(t), 0.6f, 0.8f);
        int frames = 1; while (PlaceRule.Left(t) > 0f) { t = PlaceRule.On(t, 1f / 60f); frames++; }
        Assert.InRange(frames, 15, 19);
    }

    [Fact]
    public void ALittleMoreHeightInOneMarkerMovesNobody()
    {
        Assert.Equal(77f, PlaceRule.Steady(0f, new[] { 77f, 77.3f, 76.7f }, 3));
        Assert.Equal(77f, PlaceRule.Steady(77f, new[] { 74.2f, 77.3f, 81f }, 3));
        Assert.Equal(77f, PlaceRule.Steady(82.5f, new[] { 77f, 77f, 82.5f }, 3));        // the first look, before the markers were laid out
        Assert.Equal(60f, PlaceRule.Steady(77f, new[] { 60f, 60f, 60f }, 3));
    }
}
