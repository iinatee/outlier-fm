using Outlier;
using Xunit;

// The owner 23 Dec 2026, on 0.13: "the tactic screen flashes up" from one of FM's pages to the next
public class BeneathTests
{
    private static BeneathRule After(bool over, float now)
    {
        var r = new BeneathRule();
        for (int i = 10; i >= 1; i--) r.Frame(over, now - i / 60f);
        return r;
    }

    [Fact]
    public void From_one_page_to_another_the_main_screen_is_covered_until_the_page_is_there()
    {
        var r = After(true, 5f);
        Assert.True(r.Opened(true, 5f));
        r.Cover(5f);
        Assert.Null(r.Done(true, true, 5.1f));
        Assert.Null(r.Done(true, true, 5.4f));
        Assert.Equal(BeneathRule.There, r.Done(true, false, 5.5f));
        r.Uncover();
        Assert.Null(r.Done(true, false, 5.6f));
    }

    // from Tactics itself: it is what was looked at, the page fades in over it
    [Fact]
    public void From_the_main_screen_nothing_is_covered() => Assert.False(After(false, 5f).Opened(true, 5f));

    [Fact]
    public void The_page_that_lay_there_already_covers_nothing() => Assert.False(After(true, 5f).Opened(false, 5f));

    // FM takes the page before off, then a frame of a second makes the new one
    [Fact]
    public void A_long_frame_between_the_two_is_not_a_visit_to_the_main_screen()
    {
        var r = After(true, 5f);
        r.Frame(false, 5f);
        Assert.True(r.Opened(true, 6f));
        for (int i = 0; i < 40; i++) r.Frame(false, 5f + i / 60f);
        Assert.False(r.Opened(true, 6f));
    }

    [Fact]
    public void It_always_comes_back()
    {
        var r = After(true, 5f);
        r.Cover(5f);
        Assert.Null(r.Done(false, false, 5.1f));                 // announced a moment before it is on
        Assert.NotNull(r.Done(false, false, 5.5f));              // it never came
        r.Cover(6f);
        Assert.Null(r.Done(true, true, 6.05f));
        Assert.NotNull(r.Done(false, false, 6.1f));              // closed again at once
        r.Cover(7f);
        Assert.NotNull(r.Done(true, true, 7f + BeneathRule.Longest));
    }

    // after 0.37: Home, with Messages fading away over it, and Messages opened again at once: Home stays in sight
    [Fact]
    public void After_a_page_has_given_way_the_main_screen_is_what_was_looked_at()
    {
        var r = After(true, 5f);
        r.Bare();
        Assert.False(r.Opened(true, 5.02f));
        r.Frame(true, 5.2f);
        Assert.True(r.Opened(true, 5.21f));
    }
}
