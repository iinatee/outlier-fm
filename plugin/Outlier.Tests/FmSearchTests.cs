using System.Collections.Generic;
using System.Linq;
using Xunit;
using static Outlier.FmSearch;

namespace Outlier.Tests;

// What FM's own filters (Clear, Quick Filters, Edit Search) leave of the recruitment data list
public class FmSearchTests
{
    private const int Many = Most;
    private static HashSet<int> Nos(int from, int n) => Enumerable.Range(from, n).ToHashSet();

    // The page's looks at FM's list, ten a second, as RecruitData makes them
    private float _now = 100f;
    private Do See(FmSearch s, bool set, int mark, int n, float looks = 3)
    {
        var d = Do.Nothing;
        for (int i = 0; i < looks && d == Do.Nothing; i++) { _now += 0.11f; d = s.Look(set, mark, n, _now); }
        return d;
    }

    // FM's list read whole
    private Do Read(FmSearch s, bool set, int mark, HashSet<int> nos) { Assert.Equal(Do.Read, See(s, set, mark, nos.Count, nos.Count == 0 ? 8 : 3)); return s.Took(mark, nos); }

    // FM's list by value
    private static void Dear(FmSearch s, int mark, HashSet<int> nos) { Assert.Equal(Do.Check, s.Took(mark, nos)); Assert.True(s.Busy); s.Checked(true); }

    [Fact] public void No_filter_in_FM_leaves_every_player()
    {
        var s = new FmSearch();
        Assert.Equal(Do.Nothing, See(s, false, 1, Many));
        Assert.Null(s.Now);
        Assert.Equal(Is.Off, s.State);
    }

    [Fact] public void A_filter_already_set_as_the_list_opens_counts()
    {
        var s = new FmSearch();
        Assert.Equal(Do.Nothing, Read(s, true, 1, Nos(0, 52)));
        Assert.Equal(Is.On, s.State);
        Assert.Equal(52, s.Now.Count);
        Assert.False(s.Busy);
    }

    [Fact] public void One_look_is_not_enough_as_FM_may_still_be_answering()
    {
        var s = new FmSearch();
        Assert.Equal(Do.Nothing, s.Look(true, 1, 52, 0));
        Assert.Equal(Do.Nothing, s.Look(true, 2, 40, 0.25f));
        Assert.True(s.Settling);
        Assert.Equal(Do.Read, s.Look(true, 2, 40, 0.5f));
        Assert.False(s.Settling);
        Assert.Equal(Do.Nothing, s.Look(true, 2, 40, 0.75f));      // being read
        Assert.True(s.Busy);
    }

    [Fact] public void Clear_gives_every_player_back()
    {
        var s = new FmSearch();
        Read(s, true, 1, Nos(0, 52));
        Assert.Equal(Do.Nothing, See(s, false, 9, Many));
        Assert.Null(s.Now);
        Assert.Equal(Is.Off, s.State);
    }

    [Fact] public void The_same_filter_stands_when_the_page_opens_again()
    {
        var s = new FmSearch();
        Read(s, true, 1, Nos(0, 52));
        s.Opened();
        Assert.Equal(52, s.Now.Count);                      // at once, before FM's list is there
        Assert.Equal(Do.Nothing, See(s, true, 1, 52, 8));
        Assert.Equal(52, s.Now.Count);
    }

    [Fact] public void Another_filter_with_as_many_players_is_seen()
    {
        var s = new FmSearch();
        Read(s, true, 1, Nos(0, 52));
        Read(s, true, 2, Nos(100, 52));
        Assert.Contains(100, s.Now);
        Assert.DoesNotContain(0, s.Now);
    }

    [Fact] public void The_old_players_stay_until_the_new_filter_is_read()
    {
        var s = new FmSearch();
        Read(s, true, 1, Nos(0, 52));
        Assert.Equal(Do.Read, See(s, true, 2, 40));
        Assert.Equal(52, s.Now.Count);
        Assert.True(s.Busy);
        s.Took(2, Nos(0, 40));
        Assert.Equal(40, s.Now.Count);
        Assert.False(s.Busy);
    }

    [Fact] public void Turned_off_here_it_stays_off_until_the_filter_changes()
    {
        var s = new FmSearch();
        Read(s, true, 1, Nos(0, 52));
        s.Turn();
        Assert.Null(s.Now);
        Assert.True(s.Paused);
        Read(s, true, 2, Nos(0, 52));                       // the same players in another order
        Assert.True(s.Paused);
        s.Opened();
        Assert.True(s.Paused);
        Read(s, true, 3, Nos(0, 40));
        Assert.False(s.Paused);
        Assert.Equal(40, s.Now.Count);
        s.Turn(); s.Turn();
        Assert.Equal(40, s.Now.Count);
    }

    [Fact] public void Clear_forgets_that_it_was_turned_off()
    {
        var s = new FmSearch();
        Read(s, true, 1, Nos(0, 52));
        s.Turn();
        See(s, false, 9, Many);
        Read(s, true, 1, Nos(0, 52));
        Assert.Equal(52, s.Now.Count);
    }

    [Fact] public void Nobody_found_is_an_answer_too()
    {
        var s = new FmSearch();
        Read(s, true, 1, new HashSet<int>());
        Assert.Equal(Is.On, s.State);
        Assert.Empty(s.Now);
    }

    [Fact] public void A_list_of_nobody_has_to_stand_longer_as_FM_empties_its_list_first()
    {
        var s = new FmSearch();
        Read(s, true, 1, Nos(0, 52));
        Assert.Equal(Do.Nothing, See(s, true, 7, 0, 4));
        Assert.Equal(Do.Read, See(s, true, 2, 40));
    }

    // ---- more than FM hands over -----------------------------------------------------------------------------------------

    [Fact] public void A_cut_list_is_asked_for_by_value_and_not_taken_for_the_answer()
    {
        var s = new FmSearch();
        Assert.Equal(Do.Sort, Read(s, true, 1, Nos(0, Many)));
        Assert.Null(s.Now);
        Assert.True(s.Busy);
        Dear(s, 2, Nos(5000, Many));                        // by value: others
        Assert.Equal(Is.Dearest, s.State);
        Assert.Contains(14999, s.Now);
        Assert.False(s.Busy);
    }

    [Fact] public void FMs_table_putting_its_own_order_back_changes_nothing()
    {
        var s = new FmSearch();
        Read(s, true, 1, Nos(0, Many));
        Dear(s, 2, Nos(5000, Many));
        Assert.Equal(Do.Nothing, See(s, true, 1, Many, 20));
        Assert.Equal(Do.Nothing, See(s, true, 2, Many, 20));
        Assert.Equal(Is.Dearest, s.State);
        s.Opened();
        Assert.Equal(Do.Nothing, See(s, true, 1, Many, 20));
        Assert.Contains(14999, s.Now);
    }

    [Fact] public void While_it_waits_the_first_list_again_is_no_answer()
    {
        var s = new FmSearch();
        Read(s, true, 1, Nos(0, Many));
        Assert.False(s.Wants(1));
        Assert.True(s.Wants(2));
        Assert.Equal(Do.Nothing, See(s, true, 1, Many, 8));
        Assert.True(s.Busy);
    }

    [Fact] public void Sorted_only_after_the_cut_it_is_no_use_and_not_asked_again()
    {
        var s = new FmSearch();
        Read(s, true, 1, Nos(0, Many));
        s.Took(2, Nos(0, Many));                            // the same players in another order
        Assert.Equal(Is.TooMany, s.State);
        Assert.Null(s.Now);
        Assert.False(s.Busy);
        s.Pressed();
        Assert.Equal(Do.Nothing, Read(s, true, 3, Nos(100, Many)));
        Assert.Equal(Is.TooMany, s.State);
    }

    [Fact] public void No_answer_leaves_every_player_and_says_so()
    {
        var s = new FmSearch();
        Read(s, true, 1, Nos(0, Many));
        s.Late();
        Assert.Equal(Is.TooMany, s.State);
        Assert.Null(s.Now);
        Assert.Equal(Do.Nothing, See(s, true, 1, Many, 20));       // and is not asked for again and again
    }

    [Fact] public void Already_by_value_the_list_is_the_answer()
    {
        var s = new FmSearch();
        Read(s, true, 1, Nos(0, Many));
        s.Already();
        Assert.True(s.Busy);
        s.Checked(true);
        Assert.Equal(Is.Dearest, s.State);
        Assert.Contains(0, s.Now);
    }

    [Fact] public void A_narrower_filter_set_meanwhile_wins()
    {
        var s = new FmSearch();
        Read(s, true, 1, Nos(0, Many));
        Assert.Equal(Do.Read, See(s, true, 4, 70));
        s.Took(4, Nos(0, 70));
        Assert.Equal(Is.On, s.State);
        Assert.Equal(70, s.Now.Count);
        Assert.False(s.Busy);
    }

    [Fact] public void Clear_meanwhile_ends_it()
    {
        var s = new FmSearch();
        Read(s, true, 1, Nos(0, Many));
        See(s, false, 1, Many);
        Assert.Equal(Is.Off, s.State);
        Assert.False(s.Busy);
        Assert.Equal(Do.Nothing, s.Took(2, Nos(5000, Many)));      // it came after all
        Assert.Null(s.Now);
    }

    // FM's lists change without a press: two tries, then never again until one
    [Fact] public void It_can_never_go_round_in_circles()
    {
        var s = new FmSearch();
        int sorts = 0;
        for (int i = 1; i < 900; i++)
        {
            int no = i / 6;
            var d = See(s, true, no, Many, 1);
            if (d == Do.Read) d = s.Took(no, Nos(no * 3000, Many));
            if (d == Do.Check) s.Checked(i % 2 == 0);
            if (d == Do.Sort) sorts++;
        }
        Assert.Equal(2, sorts);
        Assert.Null(s.Now);                                 // and no list of another filter is left standing
        s.Pressed();
        Assert.Equal(Do.Sort, Read(s, true, 9999, Nos(9000000, Many)));
    }

    [Fact] public void FMs_own_order_with_a_few_others_in_it_is_not_another_filter()
    {
        var s = new FmSearch();
        Read(s, true, 1, Nos(0, Many)); Dear(s, 2, Nos(5000, Many));
        Assert.Equal(Do.Nothing, Read(s, true, 3, Nos(20, Many)));
        Assert.Equal(Is.Dearest, s.State);
        Assert.Contains(14999, s.Now);
        s.Pressed();                                        // after a press it may be
        Assert.Equal(Do.Sort, Read(s, true, 4, Nos(40, Many)));
    }

    [Fact] public void With_no_tries_left_the_last_filters_players_do_not_stand_for_the_next()
    {
        var s = new FmSearch();
        Read(s, true, 1, Nos(0, Many)); Dear(s, 2, Nos(5000, Many));
        Read(s, true, 3, Nos(30000, Many)); Dear(s, 4, Nos(35000, Many));
        Assert.Equal(Do.Nothing, Read(s, true, 5, Nos(60000, Many)));
        Assert.Equal(Is.TooMany, s.State);
        Assert.Null(s.Now);
    }

    // The filter is set, and FM's list is still the one from before
    [Fact] public void The_list_from_before_the_filter_is_given_time_to_go()
    {
        var s = new FmSearch();
        See(s, false, 1, Many);
        Assert.Equal(Do.Nothing, See(s, true, 1, Many, 20));
        Assert.Equal(Do.Read, See(s, true, 2, 340));
        s.Took(2, Nos(0, 340));
        Assert.Equal(340, s.Now.Count);
    }

    [Fact] public void If_it_stays_it_is_the_filters_after_all()
    {
        var s = new FmSearch();
        See(s, false, 1, Many);
        Assert.Equal(Do.Read, See(s, true, 1, Many, 40));
    }

    [Fact] public void A_list_that_came_in_another_order_is_not_the_one_by_value()
    {
        var s = new FmSearch();
        Read(s, true, 1, Nos(0, Many));
        Assert.Equal(Do.Check, s.Took(2, Nos(5000, Many)));
        Assert.Equal(Do.Nothing, See(s, true, 3, Many, 20));       // first what they are worth
        s.Checked(false);
        Assert.Null(s.Now);
        Assert.Equal(Do.Sort, Read(s, true, 3, Nos(5000, Many)));
        Dear(s, 4, Nos(9000, Many));
        Assert.Equal(Is.Dearest, s.State);
        Assert.Contains(18999, s.Now);
    }

    [Fact] public void Twice_in_another_order_it_is_left()
    {
        var s = new FmSearch();
        Read(s, true, 1, Nos(0, Many)); s.Took(2, Nos(5000, Many)); s.Checked(false);
        Read(s, true, 3, Nos(20000, Many)); s.Took(4, Nos(25000, Many)); s.Checked(false);
        Assert.Equal(Is.TooMany, s.State);
        Assert.False(s.Busy);
        Assert.Equal(Do.Nothing, See(s, true, 3, Many, 30));
        Assert.Equal(Do.Nothing, See(s, true, 4, Many, 30));
    }

    [Fact] public void Worth_goes_down_a_list_by_value()
    {
        var down = Enumerable.Range(0, 20).Select(i => 1000.0 / (i + 1)).ToArray();
        Assert.True(GoesDown(down));
        Assert.False(GoesDown(down.Reverse().ToArray()));
        var some = down.ToArray(); some[4] = double.NaN; some[7] = 900; some[15] = double.NaN;      // a range FM isn't sure of
        Assert.True(GoesDown(some));
        Assert.False(GoesDown(Enumerable.Repeat(double.NaN, 13).Concat(down.Take(7)).ToArray()));
        Assert.False(GoesDown(Enumerable.Repeat(5.0, 20).ToArray()));
        var r = new System.Random(3);
        int yes = 0;
        for (int i = 0; i < 2000; i++) if (GoesDown(down.OrderBy(_ => r.Next()).ToArray())) yes++;
        Assert.InRange(yes, 0, 2);                          // in no order: never
    }

    [Fact] public void Turned_off_here_a_wide_filter_stays_off_in_another_order_of_FMs()
    {
        var s = new FmSearch();
        Read(s, true, 1, Nos(0, Many)); Dear(s, 2, Nos(5000, Many));
        s.Turn();
        Assert.Equal(Do.Sort, Read(s, true, 3, Nos(70000, Many)));      // sorted by the user on FM's own page: others are cut
        Dear(s, 4, Nos(5000, Many));
        Assert.True(s.Paused);
        Assert.Equal(Is.Dearest, s.State);
        Assert.Equal(Do.Nothing, See(s, true, 3, Many, 20));
    }

    [Fact] public void Turned_off_here_it_stays_off_though_a_few_players_came_or_went_by_the_next_visit()
    {
        var s = new FmSearch();
        Read(s, true, 1, Nos(0, 100));
        s.Turn();
        s.Opened();
        Read(s, true, 2, Nos(3, 100));
        Assert.True(s.Paused);
        Read(s, true, 3, Nos(5, 100));                      // on the same visit it is the user's doing
        Assert.False(s.Paused);
        Assert.Contains(104, s.Now);
        s.Turn();
        s.Opened();
        Read(s, true, 4, Nos(50, 100));                     // another filter, set elsewhere
        Assert.False(s.Paused);
    }

    // ---- a filter that doesn't light Clear -------------------------------------------------------------------------------

    [Fact] public void A_list_that_shrinks_while_the_page_is_up_counts_as_a_filter()
    {
        var s = new FmSearch();
        See(s, false, 1, Many);
        Read(s, false, 2, Nos(0, 340));
        Assert.Equal(340, s.Now.Count);
        Read(s, false, 3, Nos(0, 300));
        Assert.Equal(300, s.Now.Count);
        See(s, false, 1, Many);
        Assert.Null(s.Now);
    }

    [Fact] public void A_small_save_without_a_filter_is_left_alone()
    {
        var s = new FmSearch();
        See(s, false, 1, 4300);
        Assert.Null(s.Now);
        s.Opened();                                         // some days on: players have retired
        Assert.Equal(Do.Nothing, See(s, false, 2, 4280));
        Assert.Null(s.Now);
    }

    [Fact] public void Such_a_filter_stands_when_the_page_opens_again()
    {
        var s = new FmSearch();
        See(s, false, 1, Many);
        Read(s, false, 2, Nos(0, 340));
        s.Opened();
        Assert.Equal(Do.Nothing, See(s, false, 2, 340));
        Assert.Equal(340, s.Now.Count);
        s.Opened();
        See(s, false, 5, Many);
        Assert.Null(s.Now);
    }

    [Fact] public void Rows_that_cannot_be_read_leave_every_player()
    {
        var s = new FmSearch();
        Assert.Equal(Do.Read, See(s, true, 1, 52));
        s.Unread(1);
        Assert.Equal(Is.Unread, s.State);
        Assert.Null(s.Now);
        Assert.False(s.Busy);
        Assert.Equal(Do.Nothing, See(s, true, 1, 52, 20));
    }

    [Fact] public void Another_save_starts_with_nothing()
    {
        var s = new FmSearch();
        Read(s, true, 1, Nos(0, 52));
        s.Reset();
        Assert.Null(s.Now);
        Assert.Equal(Is.Off, s.State);
    }

    // ---- words -----------------------------------------------------------------------------------------------------------

    [Fact] public void The_button_says_what_a_click_leaves()
    {
        var s = new FmSearch();
        Assert.Equal("", s.Button);
        Read(s, true, 1, Nos(0, 52));
        Assert.Equal("FM's filters on  \u00d7", s.Button);
        s.Turn();
        Assert.Equal("Use FM's filters", s.Button);
        Read(s, true, 2, Nos(0, Many)); s.Late();
        Assert.Equal("", s.Button);                         // nothing to turn on
    }

    [Fact] public void The_line_beside_the_title_says_when_FMs_filters_do_not_count_in_full()
    {
        var s = new FmSearch();
        Assert.Equal("", s.Line);
        Assert.Equal(Do.Read, See(s, true, 1, Many));
        Assert.Equal("reading what FM's filters find", s.Line);
        s.Took(1, Nos(0, Many)); Dear(s, 2, Nos(5000, Many));
        Assert.Equal("of the 10,000 most valuable players FM's filters find", s.Line);
        s.Turn();
        Assert.Equal("", s.Line);
        See(s, false, 1, Many);
        Read(s, true, 7, Nos(0, Many)); s.Late();
        Assert.Equal("FM's filters find too many players to use here: narrow them", s.Line);
        Read(s, true, 6, Nos(0, 52));
        Assert.Equal("", s.Line);
    }

    [Theory]
    [InlineData(0, "FM's filters find nobody.")]
    [InlineData(1, "FM's filters find 1 player, who isn't in the leagues and choices above.")]
    [InlineData(1052, "FM's filters find 1,052 players, and none of them is in the leagues and choices above.")]
    public void An_empty_list_says_why(int n, string says)
    {
        var s = new FmSearch();
        Read(s, true, 1, Nos(0, n));
        Assert.Equal(says, s.Empty);
        s.Turn();
        Assert.Equal("", s.Empty);
    }

    [Fact] public void An_empty_list_of_the_dearest_says_so()
    {
        var s = new FmSearch();
        Read(s, true, 1, Nos(0, Many)); Dear(s, 2, Nos(5000, Many));
        Assert.Equal("None of the 10,000 most valuable players FM's filters find is in the leagues and choices above.", s.Empty);
    }

    [Fact] public void A_mark_tells_order_length_and_players_apart()
    {
        int M(params int[] nos) => Mark(nos.Length, i => nos[i]);
        Assert.Equal(M(1, 2, 3), M(1, 2, 3));
        Assert.NotEqual(M(1, 2, 3), M(3, 2, 1));
        Assert.NotEqual(M(1, 2, 3), M(1, 2, 3, 4));
        Assert.NotEqual(M(1, 2, 3), M(1, 2, 4));
        int asked = 0;
        Mark(Many, i => { Assert.InRange(i, 0, Many - 1); asked++; return i; });
        Assert.InRange(asked, 20, 40);                      // a look costs little
    }
}
