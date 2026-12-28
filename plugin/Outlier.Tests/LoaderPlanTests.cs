using System;
using Outlier;
using Xunit;

// 0.10.18: the passing move shown while something loads.
public class LoaderPlanTests
{
    [Fact] public void The_ball_starts_at_the_first_player_and_ends_in_the_net()
    {
        var a = LoaderPlan.Of(0f); Assert.Equal((32f, 60f, 0f), (a.X, a.Y, a.Show));
        a = LoaderPlan.Of(LoaderPlan.Goal + 0.01f); Assert.Equal(134f, a.X, 0.01f); Assert.Equal(42f, a.Y, 0.01f); Assert.Equal(3, a.Leg); Assert.Equal(1f, a.Along);
        Assert.InRange(a.Ring, 0.001f, 0.1f);
    }

    [Fact] public void It_never_jumps_while_it_can_be_seen()
    {
        var was = LoaderPlan.Of(0f);
        for (float t = 0.016f; t < LoaderPlan.Loop * 2; t += 0.016f)
        {
            var a = LoaderPlan.Of(t);
            if (was.Show > 0f && a.Show > 0f) Assert.InRange(MathF.Abs(a.X - was.X) + MathF.Abs(a.Y - was.Y), 0f, 9f);
            Assert.InRange(a.Show - was.Show, -0.15f, 0.15f);
            Assert.InRange(a.X, 0f, LoaderPlan.W); Assert.InRange(a.Y, 0f, LoaderPlan.H);
            was = a;
        }
    }

    [Fact] public void It_starts_again_out_of_sight() => Assert.Equal(0f, LoaderPlan.Of(LoaderPlan.Loop - 0.02f).Show);

    [Fact] public void A_long_frame_does_not_skip_a_pass()
    {
        Assert.Equal(1.034f, LoaderPlan.Step(1f, 0.9f), 0.001f);
        Assert.Equal(1.016f, LoaderPlan.Step(1f, 0.016f), 0.001f);
        Assert.Equal(1f, LoaderPlan.Step(1f, float.NaN)); Assert.Equal(1f, LoaderPlan.Step(1f, -1f));
        Assert.InRange(LoaderPlan.Step(3.09f, 0.03f), 0f, 0.03f);
    }

    [Theory] [InlineData(float.NaN)] [InlineData(-1f)] [InlineData(float.PositiveInfinity)]
    public void Odd_times_are_the_start(float t) => Assert.Equal(32f, LoaderPlan.Of(t).X);
}
