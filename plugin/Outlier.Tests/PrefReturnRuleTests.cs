using Outlier;
using Xunit;
using static Outlier.PrefReturnRule;
using static Outlier.PrefReturnRule.Do;

// The owner 25 Dec 2026 20:03, on 0.34.0: "Opening preferences in a save automatically brings you back to tactics."
public class PrefReturnRuleTests
{
    // 0.48.0: Confirm with a changed setting over the Data Hub closed it, and Home opened
    [Theory]
    [InlineData(true, "Data Hub", "TacticalPlannerTool", true)]      // Preferences lay over it
    [InlineData(true, "", "SquadScreen", true)]                      // a main screen stays too, and one a page comes back to
    [InlineData(true, "Data Hub", "PortalScreen", false)]            // FM does nothing by itself where Home is open below
    [InlineData(true, "", "", false)]                                // nothing is open any more: FM's way
    [InlineData(false, "Data Hub", "SquadScreen", false)]            // nothing was changed: FM stays by itself
    public void A_changed_setting_doesnt_lead_to_Home(bool changed, string over, string main, bool stays) => Assert.Equal(stays, Stays(changed, over, main));

    private static PrefReturnRule Over(int page) { var r = new PrefReturnRule(); r.Noted(page); r.Seen(10f); r.Opened(10.1f); return r; }

    [Fact]
    public void The_page_before_comes_back_once()
    {
        var r = Over(4);
        Assert.Equal(Nothing, r.Frame(true, false, 11f)); Assert.Equal(Nothing, r.Frame(false, false, 20f)); Assert.Equal(Return, r.Frame(false, false, 20.3f)); Assert.Equal(4, r.Page);
        Assert.Equal(Nothing, r.Frame(false, false, 20.4f)); Assert.Equal(Nothing, r.Frame(false, true, 20.6f)); Assert.Equal(Nothing, r.Frame(false, false, 30f));
        Assert.False(r.Waits);
    }

    [Fact]
    public void Another_way_is_tried_once_and_only_where_FM_did_nothing()
    {
        var r = Over(4); r.Frame(false, false, 20f); r.Frame(false, false, 20.3f);
        Assert.Equal(Again, r.Frame(false, false, 21.3f)); Assert.Equal(Nothing, r.Frame(false, false, 23f)); Assert.False(r.Waits);
        var slow = Over(4); slow.Frame(false, false, 20f); slow.Frame(false, false, 20.3f); slow.Moved();
        Assert.Equal(Nothing, slow.Frame(false, false, 21.3f)); Assert.False(slow.Waits);
    }

    [Fact]
    public void Nothing_is_opened_over_a_main_screen_or_where_the_player_went_elsewhere()
    {
        static void Never(PrefReturnRule r) { for (float t = 20f; t < 24f; t += 0.1f) Assert.Equal(Nothing, r.Frame(false, false, t)); }
        Never(Over(-1));
        var gone = new PrefReturnRule(); gone.Noted(4); gone.Seen(5f); gone.Opened(10f); Never(gone);      // it had been closed before
        var other = Over(4); other.Other(); Never(other);
        var direct = Over(4); direct.Frame(false, true, 19f); Never(direct);                                // FM brought one itself
        var soon = Over(4); soon.Frame(false, false, 19f); soon.Frame(false, true, 19.1f); Never(soon);     // a moment after Preferences went
        var late = Over(4); late.Frame(false, false, 19f); late.Other(); Never(late);
    }

    [Fact]
    public void What_FMs_history_says_while_Preferences_is_open_does_not_count()
    {
        var r = Over(4); r.Noted(-1); r.Seen(15f); r.Frame(false, false, 20f); Assert.Equal(Return, r.Frame(false, false, 20.3f)); Assert.Equal(4, r.Page);
    }

    [Fact]
    public void Closed_and_opened_again_at_once_it_still_returns()
    {
        var r = Over(4); r.Frame(false, false, 20f); r.Opened(20.1f); Assert.Equal(Nothing, r.Frame(true, false, 21f));
        r.Frame(false, false, 22f); Assert.Equal(Return, r.Frame(false, false, 22.3f));
    }

    [Fact]
    public void Where_FMs_history_stands_tells_a_close_from_a_page_the_player_asked_for()
    {
        const uint tactics = 1, squad = 2, player = 3, club = 4, prefs = 5;
        Assert.True(Left(new(tactics, true), tactics, player, prefs)); Assert.True(Left(new(player, false), tactics, player, prefs)); Assert.True(Left(new(prefs, false), tactics, player, prefs));
        Assert.False(Left(new(squad, true), tactics, player, prefs)); Assert.False(Left(new(club, false), tactics, player, 0)); Assert.False(Left(null, tactics, player, prefs));
        Assert.False(Left(new(0, true), 0, player, prefs));
    }

    // FM reads where a page lies when it opens and once more when it closes: turned in between, it would close another
    [Fact]
    public void Where_Preferences_opens_is_only_changed_while_it_is_well_gone()
    {
        Assert.False(MayLay(10f, 10f)); Assert.False(MayLay(10f, 10.9f)); Assert.True(MayLay(10f, 11.1f)); Assert.True(MayLay(-100f, 0f));
    }
}
