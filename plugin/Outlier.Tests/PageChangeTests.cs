using System;
using System.Linq;
using Outlier;
using Xunit;

// Nathan 27 Dec 2026, on 0.41: "Still slower to FM's screens and isn't a clean animation between screens. Remnants of the prior screen flash when transitioning." and
// "There's no clean animation between screens."
public class PageChangeTests
{
    [Theory]
    [InlineData(1 / 60f)]
    [InlineData(1 / 180f)]
    public void A_page_comes_up_evenly_and_ends_whole(float f)
    {
        var a = Enumerable.Range(0, (int)Math.Ceiling(PageChange.Rise / f) + 2).Select(n => PageChange.Coming(n * f, 1f)).ToArray();
        Assert.Equal(PageChange.Low, a[0], 0.001f); Assert.Equal(1f, a[^1], 0.001f);
        for (int i = 1; i < a.Length; i++) { Assert.True(a[i] >= a[i - 1]); if (i > 1) Assert.True(a[i] - a[i - 1] <= a[i - 1] - a[i - 2] + 0.0001f, "ever slower"); }
    }

    [Fact]
    public void The_one_that_is_left_goes_down_to_where_the_next_begins()
    {
        Assert.Equal(1f, PageChange.Going(1f, 0f, 1f), 0.001f); Assert.Equal(PageChange.Low, PageChange.Going(1f, PageChange.Dip, 1f), 0.001f); Assert.Equal(PageChange.Low, PageChange.Going(1f, 9f, 1f), 0.001f);
        Assert.Equal(0.3f, PageChange.Going(0.3f, 9f, 1f), 0.001f);                    // it was less already: not up to there
        Assert.InRange(PageChange.Going(0.7f, 0.03f, 1f), PageChange.Low, 0.7f);
    }

    // FM's long frames begin 0.1 s after the press or later in his logs
    [Fact]
    public void Nothing_is_half_way_when_FM_stands_still()
    {
        Assert.True(PageChange.Dip <= 0.08f);
        Assert.True(PageChange.Coming(0.1f, 1f) > 0.97f);
    }

    [Fact]
    public void A_long_frame_is_not_the_whole_of_it_and_without_movement_there_is_none()
    {
        Assert.True(PageChange.Coming(PageChange.Step(0.25f), 1f) < 0.9f);
        Assert.Equal(0f, PageChange.Step(float.NaN)); Assert.Equal(0f, PageChange.Step(-1f));
        Assert.Equal(1f, PageChange.Coming(0f, 0f)); Assert.Equal(1f, PageChange.Going(1f, 1f, 0f));
    }
}
