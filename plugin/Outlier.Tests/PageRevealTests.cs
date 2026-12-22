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
        Assert.InRange(p.Age, 0.11f, 0.15f);
        Assert.InRange(n, 5, 8);
    }

    [Fact]
    public void Waits_for_most_tables_and_not_for_the_last()
    {
        Assert.Equal("cap", Why(10, 5));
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
}
