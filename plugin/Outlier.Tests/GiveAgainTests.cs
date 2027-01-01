using Xunit;

namespace Outlier.Tests;

public class GiveAgainTests
{
    [Fact]
    public void What_follows_a_press_is_never_too_often()
    {
        // "Change all" pressed for a minute, FM's list anew for each of four attributes every time (0.56.0 gave up after ten presses)
        var g = new GiveAgain(40);
        for (float t = 0; t < 60f; t += 0.17f) for (int i = 0; i < 4; i++) Assert.True(g.More(t + 0.03f * i, t));
        // and while it is held
        for (float t = 60f; t < 70f; t += 0.02f) Assert.True(g.More(t, t));
        Assert.False(g.Resting(70f));
    }

    [Fact]
    public void A_list_that_comes_all_the_time_is_left_alone_longer_each_time()
    {
        var g = new GiveAgain(40); float t = 100f;
        float Until() { int n = 0; while (g.More(t, 0f)) { n++; t += 1 / 60f; } Assert.Equal(40, n); return t; }
        Until(); Assert.True(g.Resting(t + 1.9f)); Assert.False(g.Resting(t + 2.1f)); Assert.Equal("for 2 s", g.Rest);
        t += 2.1f; Until(); Assert.True(g.Resting(t + 9.9f)); Assert.False(g.Resting(t + 10.1f)); Assert.Equal("for 10 s", g.Rest);
        t += 10.1f; Until(); Assert.True(g.Resting(t + 100000f)); Assert.Equal("until it is opened again", g.Rest);
    }

    [Fact]
    public void Now_and_then_is_no_reason()
    {
        var g = new GiveAgain(40);
        for (float t = 100f; t < 400f; t += 0.2f) Assert.True(g.More(t, 0f));      // 25 in five seconds
    }
}
