using System.Collections.Generic;
using Xunit;
using Do = Outlier.MatchPass.Do;

namespace Outlier.Tests;

// The way from the match page to Set Pieces, Penalties and Opposition Instructions, and when the match page is out of sight
public class MatchPassTests
{
    [Fact]
    public void Tactics_first_then_the_page_as_soon_as_its_button_is_there()
    {
        var p = new MatchPass(); Assert.Equal(Do.Nothing, p.Look(1, true, true, false)); p.Start(1);
        Assert.Equal(Do.Tactics, p.Look(1.01f, true, false, false)); Assert.Equal(Do.Nothing, p.Look(1.02f, true, false, false));
        Assert.Equal(Do.Page, p.Look(1.05f, false, true, false)); p.Came(true, 1.12f); Assert.Equal(Do.Nothing, p.Look(1.13f, false, true, false));
        p.Came(false, 1.4f); Assert.Equal(Do.Nothing, p.Look(1.41f, false, true, false)); Assert.True(p.On);
        Assert.Equal(Do.There, p.Look(1.55f, false, true, true)); Assert.False(p.On); Assert.Equal(2, p.Presses);
    }

    [Fact]
    public void From_one_of_FMs_four_pages_it_is_one_press()
    {
        var p = new MatchPass(); p.Start(0); Assert.Equal(Do.Page, p.Look(0.01f, false, true, true)); p.Came(false, 0.2f); Assert.Equal(Do.There, p.Look(0.3f, false, true, true));
    }

    [Fact]
    public void A_press_that_FM_loses_is_made_again_three_times_at_the_most_and_then_Tactics_is_what_he_gets()
    {
        var p = new MatchPass(); p.Start(0); var did = new List<Do>(); for (float t = 0; t < 6; t += 1 / 60f) if (p.Look(t, t < 0.1f, t > 0.1f, false) is var d && d != Do.Nothing) did.Add(d);
        Assert.Equal(new[] { Do.Tactics, Do.Page, Do.Page, Do.Page, Do.Lost }, did); Assert.False(p.On);
        did.Clear(); p.Start(0); for (float t = 0; t < 6; t += 1 / 60f) if (p.Look(t, true, false, false) is var d && d != Do.Nothing) did.Add(d);
        Assert.Equal(new[] { Do.Tactics, Do.Tactics, Do.Tactics, Do.Lost }, did);
        p.Start(0); Assert.Equal(Do.Nothing, p.Look(3.9f, false, false, false)); Assert.Equal(Do.Lost, p.Look(4.1f, false, false, false));
    }

    [Fact]
    public void Once_a_page_has_come_nothing_is_pressed_any_more()
    {
        var p = new MatchPass(); p.Start(0); Assert.Equal(Do.Page, p.Look(0, false, true, false)); p.Came(false, 0.3f);
        for (float t = 0.3f; t < 2.2f; t += 0.1f) Assert.Equal(Do.Nothing, p.Look(t, true, true, false));
        Assert.Equal(Do.There, p.Look(2.4f, true, true, false)); Assert.False(p.On);        // it never stood: the way is over all the same
    }

    [Fact]
    public void The_match_page_goes_when_another_one_is_really_there()
    {
        Assert.False(MatchCover.Hides(false, false, true, true, false, 99));       // FM has opened its page, held out of sight: the match page stays (0.23.0: it went, and FM's live pitch stood alone)
        Assert.True(MatchCover.Hides(false, true, true, true, false, 0)); Assert.True(MatchCover.Hides(false, false, true, false, false, 0)); Assert.False(MatchCover.Hides(true, false, false, false, false, 0));
    }

    [Fact]
    public void Between_two_of_FMs_four_pages_it_does_not_come_back_for_a_moment()
    {
        Assert.True(MatchCover.Hides(true, false, true, true, true, 0.3f)); Assert.True(MatchCover.Hides(true, false, false, false, true, 0.1f));
        Assert.False(MatchCover.Hides(true, false, false, false, true, 1.2f)); Assert.False(MatchCover.Hides(false, false, true, true, true, 0.1f));      // nothing came: the match page is better than none; from the match page it stays
    }
}
