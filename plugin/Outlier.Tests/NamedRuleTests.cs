using Outlier;
using Xunit;

// 0.48.0: after "Leave Press Conference" Messages was open, and the bar and the list said Home
public class NamedRuleTests
{
    private const long Messages = 11, Home = 22, Squad = 33;

    [Fact] public void The_open_page_is_named_again_a_moment_after_a_talk_has_closed()
    {
        var r = new NamedRule();
        Assert.False(r.Look(Messages, Messages, true, false, 0f));
        Assert.False(r.Look(Messages, Home, false, true, 5f));          // the press conference still lies over it
        Assert.False(r.Look(Messages, Home, true, true, 5.10f)); Assert.True(r.Look(Messages, Home, true, true, 5.14f));
        Assert.False(r.Look(Messages, Messages, true, true, 5.16f)); Assert.False(r.Look(Messages, Messages, true, false, 60f));
    }

    [Fact] public void At_any_other_time_FM_has_a_second_to_do_it()
    {
        var r = new NamedRule();
        Assert.False(r.Look(Messages, Home, true, false, 1f)); Assert.False(r.Look(Messages, Home, true, false, 1.75f)); Assert.True(r.Look(Messages, Home, true, false, 2f));
        r = new NamedRule();
        Assert.False(r.Look(Messages, Home, true, false, 1f)); Assert.False(r.Look(Messages, Messages, true, false, 1.5f)); Assert.False(r.Look(Messages, Home, true, false, 2.5f));
    }

    [Fact] public void Twice_at_most_for_one_page_and_anew_for_the_next()
    {
        var r = new NamedRule(); int n = 0;
        for (float t = 0f; t < 30f; t += 0.25f) if (r.Look(Messages, Home, true, false, t)) n++;
        Assert.Equal(2, n);
        for (float t = 30f; t < 60f; t += 0.25f) if (r.Look(Squad, Home, true, false, t)) n++;
        Assert.Equal(4, n);
    }

    [Fact] public void Nothing_is_done_over_a_main_screen_or_where_FM_has_named_nothing()
    {
        var r = new NamedRule();
        for (float t = 0f; t < 9f; t += 0.25f) { Assert.False(r.Look(0, Home, true, true, t)); Assert.False(r.Look(Messages, 0, true, true, t)); }
    }
}
