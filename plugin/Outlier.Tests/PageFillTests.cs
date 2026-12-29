using Outlier;
using Xunit;

public class PageFillTests
{
    private const float F = 1 / 60f;

    // the moment the page is shown, looked at every frame from t to end; -1: not by then
    private static float Shown(PageFill p, float t, float end, int columns, int named, int lists, int full, int rows, int bare = 0)
    {
        for (; t < end; t += F) if (p.Look(columns, named, lists, full, rows, t, bare)) return t;
        return -1f;
    }

    [Fact]
    public void Never_while_a_name_is_missing()
    {
        var p = new PageFill();
        Assert.Equal(-1f, Shown(p, 0f, 1f, 0, 0, 0, 0, 0));
        Assert.Equal(-1f, Shown(p, 1f, 2f, 5, 0, 10, 0, 0));
        Assert.Equal(-1f, Shown(p, 2f, 4f, 5, 4, 10, 10, 80));
        Assert.Equal(-1f, p.NamedAt);
    }

    [Fact]
    public void Complete_is_shown_at_once()
    {
        var p = new PageFill();
        Assert.False(p.Look(5, 5, 10, 4, 40, 0.98f));
        Assert.True(p.Look(5, 5, 10, 10, 80, 1.00f));
        Assert.Equal(0.98f, p.NamedAt);
    }

    // his 0.10.14 log: names and nine tables of ten at 78 ms, the last at 280
    [Fact]
    public void One_late_list_does_not_hold_the_page()
    {
        var p = new PageFill();
        Assert.Equal(-1f, Shown(p, 0f, 0.078f, 5, 0, 10, 0, 0));
        Assert.InRange(Shown(p, 0.078f, 0.28f, 5, 5, 10, 9, 87), 0.17f, 0.21f);
    }

    // his 0.10.13 log: names and one list at 1301 ms, eight more from 1436
    [Fact]
    public void Waits_while_few_lists_are_full()
    {
        var p = new PageFill();
        Assert.Equal(-1f, Shown(p, 0f, 1.30f, 5, 0, 10, 0, 0));
        Assert.Equal(-1f, Shown(p, 1.30f, 1.436f, 5, 5, 10, 1, 3));
        Assert.InRange(Shown(p, 1.436f, 1.7f, 5, 5, 10, 8, 60), 1.52f, 1.57f);
    }

    // his 0.51 log: four columns, 7 of 27 lists with rows, all full, the other 20 without one for good: it stood ready for 0.35 s
    [Fact]
    public void Lists_that_have_no_row_are_not_waited_for()
    {
        var p = new PageFill();
        Assert.Equal(-1f, Shown(p, 0.08f, 0.37f, 4, 4, 5, 3, 30, 22));
        Assert.InRange(Shown(p, 0.37f, 1f, 4, 4, 7, 7, 65, 20), 0.46f, 0.51f);
    }

    // one list has its rows, those of the other columns are still bare: they come 0.14 s later
    [Fact]
    public void But_not_while_most_columns_have_none_with_rows()
    {
        var p = new PageFill();
        Assert.Equal(-1f, Shown(p, 1.30f, 1.436f, 5, 5, 1, 1, 3, 9));
        Assert.Equal(-1f, Shown(p, 1.436f, 1.45f, 5, 5, 9, 9, 80, 1));
    }

    // a list that got its first row is a change: the wait begins anew
    [Fact]
    public void A_bare_list_that_fills_starts_the_wait_again()
    {
        var p = new PageFill();
        Assert.Equal(-1f, Shown(p, 1f, 1.09f, 4, 4, 7, 7, 65, 20));
        Assert.InRange(Shown(p, 1.09f, 2f, 4, 4, 8, 8, 70, 19), 1.18f, 1.22f);
    }

    // a competition that has not started: no table, a date in its place
    [Fact]
    public void A_column_without_a_table_shows_after_standing_still()
    {
        Assert.InRange(Shown(new PageFill(), 1f, 2f, 5, 5, 8, 8, 60), 1.09f, 1.13f);
        Assert.InRange(Shown(new PageFill(), 1f, 2f, 5, 5, 0, 0, 0), 1.34f, 1.38f);
    }

    [Fact]
    public void Rows_still_coming_start_the_wait_again()
    {
        var p = new PageFill();
        Assert.Equal(-1f, Shown(p, 1f, 1.08f, 2, 2, 4, 3, 10));
        Assert.Equal(-1f, Shown(p, 1.08f, 1.16f, 2, 2, 4, 3, 11));
        Assert.True(Shown(p, 1.16f, 2f, 2, 2, 4, 3, 11) > 0);
    }

    // one frame of 0.3 s in which FM builds the page is not 0.3 s of standing still
    [Fact]
    public void A_long_frame_counts_as_one()
    {
        var p = new PageFill();
        Assert.False(p.Look(5, 5, 10, 8, 60, 1f));
        Assert.False(p.Look(5, 5, 10, 8, 60, 1.3f));
    }
}
