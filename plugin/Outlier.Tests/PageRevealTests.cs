using Outlier;
using Xunit;

public class PageRevealTests
{
    private const float F = 1 / 60f;

    // the opening frame is long, as in the game; then 60 a second. at: what FM does in frame n. The frame it is shown in.
    private static int Shown(PageReveal p, System.Func<int, (bool Active, int Pending, int Tables, int Full, int Parts)> at, int end = 60)
    {
        for (int n = 0; n < end; n++)
        {
            var (a, pend, t, f, parts) = at(n);
            if (p.Look(n <= 1 ? 0.18f : F, a, pend, t, f, parts)) return n;
        }
        return -1;
    }

    // asks go out as the screen is built, answers come together four frames on (his log: 55 ms)
    [Fact]
    public void Shown_two_still_frames_after_the_answers()
    {
        var p = new PageReveal(100);
        int n = Shown(p, k => k < 1 ? (true, 400, 0, 0, 0) : k < 4 ? (false, 400, 0, 0, 0) : k == 4 ? (true, 110, 0, 0, 0) : (false, 110, 0, 0, 0));
        Assert.Equal(6, n);
        Assert.Equal("filled", p.Why);
        Assert.InRange(p.Age, 0.08f, 0.13f);
    }

    // the still frames between asking and the answers are not the end
    [Fact]
    public void Not_shown_while_nothing_has_been_answered()
    {
        var p = new PageReveal(0);
        for (int k = 0; k < 6; k++) Assert.False(p.Look(F, k == 0, 300, 0, 0, 0));
    }

    [Fact]
    public void A_screen_that_asks_nothing_is_not_kept()
    {
        var p = new PageReveal(50);
        int n = Shown(p, _ => (false, 50, 0, 0, 0));
        Assert.Equal("still", p.Why);
        Assert.InRange(p.Age, 0.045f, 0.09f);     // 0.13: 0.12 s and more, with nothing to come
        Assert.InRange(n, 3, 5);
    }

    // another FM version, whose asks can't be followed: nothing is known of what is still to come
    [Fact]
    public void Without_FMs_asks_a_screen_waits_as_it_did()
    {
        var p = new PageReveal(0);
        int n = 0;
        while (!p.Look(n++ < 2 ? 0.18f : F, false, 0, 0, 0, 0, false)) Assert.True(n < 60);
        Assert.InRange(p.Age, PageReveal.QuietNoAnswer, 0.16f);
    }

    // his 0.13 log: TeamSquadReport at the cap with "0 of 1 tables full": rows without a word are never full
    [Theory]
    [InlineData(100, "still", 0.08f, 0.15f)]                             // every ask answered
    [InlineData(120, "still, tables with empty rows", 0.17f, 0.25f)]     // some never are
    public void A_table_that_is_never_full_does_not_keep_a_screen_that_stands_still(int left, string why, float from, float to)
    {
        var p = new PageReveal(100);
        Shown(p, k => k < 3 ? (true, 160, 1, 0, 0) : k == 3 ? (true, left, 1, 0, 0) : (false, left, 1, 0, 0));
        Assert.Equal(why, p.Why);
        Assert.InRange(p.Age, from, to);
    }

    // 60 asks of the screen before are let go as this one's 40 go out: the count is below what it was, and says nothing
    [Fact]
    public void Asks_let_go_by_the_screen_before_do_not_pass_for_answers()
    {
        var p = new PageReveal(100);
        int n = Shown(p, k => k < 6 ? (k < 1, 80, 0, 0, 0) : (k == 6, 40, 0, 0, 0));
        Assert.True(n > 6);
    }

    // the Data Hub: Outlier's own reading asks and is answered in every frame
    [Fact]
    public void Busy_with_every_ask_answered_is_not_the_cap()
    {
        var p = new PageReveal(100);
        Shown(p, k => (true, k < 3 ? 160 : 100, 0, 0, 0));
        Assert.Equal("filled, FM busy", p.Why);
        Assert.InRange(p.Age, 0.12f, 0.2f);
    }

    // and one frame with nothing open between two rounds of asks is not the end
    [Fact]
    public void A_second_round_of_asks_is_waited_for()
    {
        var p = new PageReveal(100);
        int n = Shown(p, k => k < 3 ? (true, 160, 0, 0, 0) : k == 3 ? (true, 100, 0, 0, 0) : k == 4 ? (false, 100, 0, 0, 0) : k < 9 ? (k == 5, 300, 0, 0, 0) : (k == 9, 100, 0, 0, 0));
        Assert.True(n > 9);
        Assert.Equal("filled", p.Why);
    }

    // a part of Outlier's is waited for all the same
    [Fact]
    public void Nothing_open_does_not_pass_over_Outliers_parts()
    {
        var p = new PageReveal(0);
        Assert.Equal(14, Shown(p, k => (false, 0, 0, 0, k < 14 ? 1 : 0)));
    }

    [Fact]
    public void Waits_for_most_tables_and_not_for_the_last()
    {
        Assert.StartsWith("still, tables", Why(10, 5));   // the cap until 0.13
        Assert.Equal("filled", Why(10, 9));
        static string Why(int tables, int full)
        {
            var p = new PageReveal(0);
            Shown(p, k => (k < 3, k < 2 ? 200 : 10, tables, k < 3 ? 0 : full, 0));
            return p.Why;
        }
    }

    [Fact]
    public void Waits_for_a_part_of_Outliers_but_not_for_ever()
    {
        var p = new PageReveal(0);
        int n = Shown(p, k => (k < 3, k < 2 ? 200 : 10, 0, 0, k < 12 ? 1 : 0));
        Assert.Equal(12, n);
        p = new PageReveal(0);
        Shown(p, k => (k < 3, k < 2 ? 200 : 10, 0, 0, 1));
        Assert.StartsWith("cap", p.Why);
        Assert.InRange(p.Age, PageReveal.PartCap, PageReveal.PartCap + 0.02f);
    }

    [Fact]
    public void Never_longer_than_the_cap_however_busy_FM_is()
    {
        var p = new PageReveal(0);
        Assert.True(Shown(p, k => (true, 500 - k, 0, 0, 0)) > 0);
        Assert.InRange(p.Age, PageReveal.Cap, PageReveal.Cap + 0.02f);
    }

    // the 160 ms fade of 0.10.16 was over after one frame of 180 ms
    [Fact]
    public void A_long_frame_is_not_the_whole_fade()
    {
        Assert.Equal(PageReveal.Frame, PageReveal.Step(0.18f));
        Assert.Equal(F, PageReveal.Step(F));
        Assert.Equal(0f, PageReveal.Step(float.NaN));
        Assert.True(PageReveal.Ease(PageReveal.Step(0.18f) / 0.14f) < 0.6f);
        Assert.Equal(1f, PageReveal.Ease(2f));
    }

    // FM in a run of long frames: each counts as one short one, but the screen is not kept out of sight for a second
    [Fact]
    public void Long_frames_do_not_hold_a_screen_past_the_clocks_limit()
    {
        var p = new PageReveal(0);
        Assert.False(p.Look(0.18f, true, 50, 0, 0, 1));   // the frame that opened it
        float real = 0f;
        while (!p.Look(0.12f, true, 50, 0, 0, 1)) { real += 0.12f; Assert.True(real < 1f); }
        Assert.True(real + 0.12f <= PageReveal.RealCap + 0.121f);
        Assert.StartsWith("cap", p.Why);
    }

    // his 0.37 log, Messages: 16 of 16 tables full and 0 asks open, yet kept for 30 to 45 ms after that
    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    public void Messages_comes_as_soon_as_it_is_whole(int asks)
    {
        (bool, int, int, int, int) At(int k) => k < 4 ? (true, 50 + asks, 16, 9, 0) : (false, 50, 16, 16, 0);
        PageReveal quick = new(50) { Quick = true }, plain = new(50);
        Assert.Equal(4, Shown(quick, At));                    // the frame the last row came in
        Assert.InRange(Shown(plain, At), 4, 5);               // after 0.38.1: every other page nearly as soon (6 to 7 until then)
        Assert.Equal("filled, nothing open", quick.Why);
    }

    // his 0.38 log, FM's other pages: every table full and nothing open, but FM busy with something else in every frame: 0.11 s more
    [Fact]
    public void Every_page_that_is_filled_comes_though_FM_is_busy()
    {
        var p = new PageReveal(50);
        int n = Shown(p, k => (true, k < 4 ? 80 : 50, 3, k < 4 ? 1 : 3, 0));
        Assert.InRange(n, 5, 6);
        Assert.Equal("filled, nothing open", p.Why);
        p = new PageReveal(50);                                                       // no table says that it is filled
        Assert.InRange(Shown(p, k => (true, k < 4 ? 80 : 50, 0, 0, 0)), 9, 12);
    }

    // an ask still open, a list still filling, a part of Outlier's: it waits as every other page does
    [Theory]
    [InlineData(2, 16, 0)]
    [InlineData(0, 15, 0)]
    [InlineData(0, 16, 1)]
    public void But_not_before(int open, int full, int parts)
    {
        (bool, int, int, int, int) At(int k) => (k % 2 == 0, 50 + open, 16, full, parts);
        int plain = Shown(new PageReveal(50), At);
        Assert.Equal(plain, Shown(new PageReveal(50) { Quick = true }, At));
        Assert.True(plain > 4);              // whole, it is shown at the third
    }

    // his 0.39.1 log: Fixtures with 4 of 5 tables full at every visit, 0 asks open, kept 80 to 100 ms for the fifth
    [Fact]
    public void A_table_that_did_not_fill_the_last_time_is_not_waited_for_again()
    {
        (bool, int, int, int, int) At(int k) => k < 5 ? (true, 104, 5, 0, 0) : (true, 0, 5, 4, 0);         // FM stays busy with other things
        var first = new PageReveal(0); int n = Shown(first, At);
        Assert.Equal("filled, FM busy", first.Why);
        Assert.Equal(1, first.Without(0));
        var next = new PageReveal(0) { Short = first.Without(0) }; int m = Shown(next, At);
        Assert.Equal("filled, nothing open", next.Why);
        Assert.True((n - m) * F >= 0.06f, $"{n} and {m}");
    }

    [Fact]
    public void But_a_page_with_nothing_filled_yet_is()
    {
        var p = new PageReveal(0) { Short = 1 };
        Assert.True(Shown(p, k => k < 5 ? (true, 104, 1, 0, 0) : (false, 0, 1, 0, 0)) > 6);
        Assert.NotEqual("filled, nothing open", p.Why);
        var q = new PageReveal(0) { Short = 1 };
        for (int k = 0; k < 8; k++) Assert.False(q.Look(F, true, 40, 5, 4, 0), "FM hasn't answered it yet");
    }

    // ---- after 0.51.0: Outlier's own page lies over it ---------------------------------------------------------

    // his log: Transfers 109 ms, Scouting 113, Training 112, with nothing FM was asked for: 60 to 80 of it after ours was drawn
    [Fact]
    public void Outliers_own_page_does_not_wait_for_what_lies_under_it()
    {
        var p = new PageReveal(40); int k = 0;
        for (; k < 60; k++) { p.Ours = k >= 2; if (p.Look(k == 0 ? 0.05f : F, true, 60, 3, 0, k < 2 ? 1 : 0)) break; }
        Assert.Equal("Outlier's own page is there", p.Why); Assert.Equal(4, k);
        Assert.Equal(-1, p.Without(40));
    }

    [Fact]
    public void Nor_is_it_shown_while_a_part_of_it_is_being_made()
    {
        var p = new PageReveal(0) { Ours = true };
        for (int k = 0; k < 10; k++) Assert.False(p.Look(F, false, 0, 0, 0, 1));
    }

    // what a page was shown without says nothing where FM was not done
    [Fact]
    public void Nothing_is_learned_from_a_page_shown_at_the_cap()
    {
        var p = new PageReveal(0); Shown(p, _ => (true, 40, 5, 3, 0));
        Assert.StartsWith("cap", p.Why);
        Assert.Equal(-1, p.Without(40));
        var q = new PageReveal(100); Shown(q, k => k < 5 ? (true, 180, 1, 0, 0) : (true, 37, 1, 0, 0));         // Squad: "0 of 1 tables full; -63 asks open"
        Assert.Equal(-1, q.Without(37));
    }

    [Fact]
    public void And_once_every_table_fills_again_all_are_waited_for()
    {
        var p = new PageReveal(0) { Short = 1 }; Shown(p, k => k < 5 ? (true, 104, 5, 0, 0) : (true, 0, 5, 5, 0));
        Assert.Equal(0, p.Without(0));
    }

    // after 0.51.0: the rows of FM's lists come a few a frame
    [Fact]
    public void A_page_with_rows_to_come_is_not_shown_whatever_its_tables_say()
    {
        var p = new PageReveal(0); float at = 0f;
        for (int k = 0; k < 30; k++) { p.Coming = true; Assert.False(p.Look(0.018f, false, 0, 1, 1, 0), $"after {at * 1000:0} ms"); at += 0.018f; }     // half a second, two of its rows full
        p.Coming = false; int n = 0;
        while (!p.Look(0.018f, n == 0, 0, 1, 1, 0)) Assert.True(++n < 6);
        Assert.Equal("filled, nothing open", p.Why); Assert.InRange(p.Age, 0f, 0.09f);                    // and what its rows took counts towards none of the waits
    }

    [Fact]
    public void Rows_that_never_end_do_not_keep_a_page_away()
    {
        var p = new PageReveal(0) { Coming = true }; float at = 0f;
        while (!p.Look(0.03f, true, 40, 1, 0, 0)) { at += 0.03f; Assert.True(at < 1f); }
        Assert.StartsWith("cap", p.Why); Assert.InRange(at, PageReveal.RowsCap - 0.05f, PageReveal.RowsCap + 0.05f);
    }
}
