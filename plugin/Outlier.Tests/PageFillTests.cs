using Outlier;
using Xunit;

public class PageFillTests
{
    [Fact]
    public void Never_while_a_name_is_missing()
    {
        var p = new PageFill();
        Assert.False(p.Look(0, 0, 0, 0, 0, 0f));
        Assert.False(p.Look(5, 0, 10, 0, 0, 0.1f));
        Assert.False(p.Look(5, 4, 10, 10, 80, 3f));
        Assert.Equal(-1f, p.NamedAt);
    }

    [Fact]
    public void Complete_after_one_still_moment()
    {
        var p = new PageFill();
        Assert.False(p.Look(5, 5, 10, 10, 80, 1.00f));
        Assert.True(p.Look(5, 5, 10, 10, 80, 1.05f));
        Assert.Equal(1f, p.NamedAt);
    }

    // his log of 22 Dec: names and one list at 1301 ms, the rest at 1436 and 1548
    [Fact]
    public void Waits_through_the_gaps_between_bursts()
    {
        var p = new PageFill();
        for (float t = 0; t < 1.3f; t += 0.05f) Assert.False(p.Look(5, 0, 10, 0, 0, t));
        for (float t = 1.30f; t < 1.43f; t += 0.05f) Assert.False(p.Look(5, 5, 10, 1, 3, t));
        for (float t = 1.44f; t < 1.54f; t += 0.05f) Assert.False(p.Look(5, 5, 10, 8, 60, t));
        Assert.False(p.Look(5, 5, 10, 10, 90, 1.55f));
        Assert.True(p.Look(5, 5, 10, 10, 90, 1.60f));
    }

    // a competition that has not started: no table, a date in its place
    [Fact]
    public void A_column_without_a_table_shows_after_standing_still()
    {
        var p = new PageFill();
        Assert.False(p.Look(5, 5, 8, 8, 60, 1f));
        Assert.False(p.Look(5, 5, 8, 8, 60, 1.3f));
        Assert.True(p.Look(5, 5, 8, 8, 60, 1.36f));
    }

    [Fact]
    public void Rows_still_coming_start_the_wait_again()
    {
        var p = new PageFill();
        Assert.False(p.Look(2, 2, 4, 3, 10, 1f));
        Assert.False(p.Look(2, 2, 4, 3, 11, 1.3f));
        Assert.False(p.Look(2, 2, 4, 3, 11, 1.5f));
        Assert.True(p.Look(2, 2, 4, 3, 11, 1.66f));
    }
}
