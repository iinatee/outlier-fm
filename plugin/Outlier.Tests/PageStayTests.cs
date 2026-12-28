using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Outlier;
using Xunit;
using Is = Outlier.PageStayRule.Is;

// The owner 26 Dec 2026, on 0.38: "Opening to home is nice and smooth, going back to messages is a tiny pause - all of FM's screens seem to have this.
// Can it be resolved please."
public class PageStayTests
{
    private const float F = 1 / 60f;

    // Messages in his log: 100 ms until FM has the page, 130 until it is answered, then one frame of 120 ms (a step counts as 1/30 at most), then it is there
    private const int Had = 6, Whole = 11;
    private static float Next(int n) => n < Had ? -1f : n < Whole ? 0f : 1f;

    // What is seen of the page that is left, frame by frame, until nothing more is done with it. asked: the frame FM comes for it in (-1: never)
    private static List<float> Run(PageStayRule r, bool closes, int asked, Func<int, float> next = null, Func<int, bool> gone = null, float from = 1f, float step = F)
    {
        var seen = new List<float>();
        r.Begin(from, closes);
        for (int n = 0; r.At == Is.Gives; n++)
        {
            Assert.True(n < 2000, "it never ended");
            if (n == asked) r.Asked();
            r.Look(step, (next ?? Next)(n), gone?.Invoke(n) ?? false);
            seen.Add(r.Alpha);
        }
        return seen;
    }

    // The owner 27 Dec 2026, on 0.42: "Screens appear slightly darker when loading" and "I don't think pages need to dim."
    [Fact]
    public void It_is_as_bright_as_ever_until_the_next_page_is_there()
    {
        var a = Run(new PageStayRule(), true, Had);
        for (int n = 0; n < Whole; n++) Assert.Equal(1f, a[n]);
        Assert.Equal(Whole + 1, a.Count);
        Assert.Equal(0f, a[^1]);
    }

    // "Remnants of the prior screen flash when transitioning." Never both: in the frame in which the next one is there, nothing of this one is
    [Theory]
    [InlineData(true, Had)]
    [InlineData(true, -1)]
    [InlineData(false, -1)]
    public void The_two_pages_are_never_seen_together(bool closes, int asked)
    {
        var r = new PageStayRule(); r.Begin(1f, closes);
        for (int n = 0; n < Whole + 10; n++)
        {
            if (n == asked) r.Asked();
            r.Look(F, Next(n), false);
            if (Next(n) >= 1f) Assert.True(r.At == (closes ? Is.Goes : Is.Off) && (!closes || r.Alpha == 0f), $"{r.At} at frame {n}");     // or it is whole, under a page that covers it
        }
    }

    // FM changes the name and the tabs in the bar once the page is closed: it may close it in that very frame
    [Fact]
    public void FM_may_close_it_in_the_frame_the_next_one_is_there()
    {
        var r = new PageStayRule(); r.Begin(1f, true);
        for (int n = 0; n <= Whole; n++) { if (n == Had) r.Asked(); Assert.True(r.Keeps); r.Look(F, Next(n), false); }
        Assert.False(r.Keeps);
    }

    [Fact]
    public void FM_waits_for_a_page_it_closes_until_nothing_of_it_is_seen()
    {
        var r = new PageStayRule();
        r.Begin(1f, true);
        for (int n = 0; n < 60 && r.At == Is.Gives; n++)
        {
            if (n == Had) r.Asked();
            Assert.True(r.Keeps);
            r.Look(F, Next(n), false);
        }
        Assert.Equal(Is.Goes, r.At);
        Assert.False(r.Keeps);
        Assert.Equal(0f, r.Alpha);
    }

    // Home under Messages: it stays open
    [Fact]
    public void A_main_screen_that_stays_open_is_whole_all_the_time()
    {
        var r = new PageStayRule();
        var a = Run(r, false, -1);
        Assert.Equal(Is.Off, r.At);
        Assert.All(a, x => Assert.Equal(1f, x));
        Assert.Equal(Whole + 1, a.Count);
    }

    [Fact]
    public void A_page_that_is_not_held_takes_its_place_at_once()
    {
        var a = Run(new PageStayRule(), true, 2, n => n < 2 ? -1f : 1f);
        Assert.Equal(3, a.Count);
        Assert.Equal(0f, a[^1]);
    }

    // closed again before it was seen: Back pressed at once
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Where_no_page_comes_this_one_stays(bool closes)
    {
        var r = new PageStayRule();
        var a = Run(r, closes, -1, n => n < Had ? -1f : 0f, n => n >= Had);
        Assert.Equal(Is.Off, r.At);
        Assert.All(a, x => Assert.Equal(1f, x));
        Assert.Equal(Had + 1, a.Count);
        Assert.NotEqual("", r.Why);
    }

    [Fact]
    public void But_not_where_FM_has_come_for_it()
    {
        var r = new PageStayRule();
        Run(r, true, Had, n => n < Had ? -1f : 0f, n => n >= Whole);
        Assert.Equal(Is.Goes, r.At);
    }

    [Fact]
    public void A_page_FM_leaves_open_after_all_is_given_back()
    {
        var r = new PageStayRule(); r.Begin(1f, true); int n = 0;
        for (; r.At != Is.Off; n++) { Assert.True(n < 200); r.Look(F, Next(n), false); if (n >= Whole && r.At == Is.Goes) Assert.Equal(0f, r.Alpha); }
        Assert.Equal(1f, r.Alpha);
        Assert.Equal("FM leaves it open", r.Why);
        Assert.InRange((n - Whole) * F, PageStayRule.Leaves, PageStayRule.Leaves + 0.05f);
    }

    // a main screen under a page: FM closes the page only once nothing else is loading
    [Fact]
    public void A_page_FM_comes_for_a_little_later_goes_then()
    {
        var a = Run(new PageStayRule(), true, Had + 8);
        for (int i = 1; i < a.Count; i++) Assert.True(a[i] <= a[i - 1]);
        Assert.Equal(0f, a[^1]);
    }

    [Fact]
    public void It_does_not_wait_for_ever()
    {
        var r = new PageStayRule();
        var a = Run(r, false, -1, _ => -1f);
        Assert.InRange(a.Count * F, PageStayRule.Wait, PageStayRule.Wait + 0.2f);
        Assert.All(a, x => Assert.Equal(1f, x));
        a = Run(r, true, Had, n => n < Had ? -1f : 0f);
        Assert.InRange(a.Count * F, PageStayRule.Hold, PageStayRule.Hold + 0.2f);
        Assert.Equal(Is.Goes, r.At);
        for (float t = 0; t < PageStayRule.Longest + 0.1f; t += F) r.Look(F, 1f, false);
        Assert.True(r.Stuck);
    }

    // Squad, then Tactics before Squad was seen: Messages is still what is on the screen
    [Fact]
    public void A_second_press_goes_on_from_where_it_is()
    {
        var r = new PageStayRule();
        r.Begin(1f, true);
        for (int n = 0; n < 8; n++) { if (n == Had) r.Asked(); r.Look(F, n < Had ? -1f : 0f, false); }
        r.Next(true);
        r.Look(F, -1f, false);
        Assert.Equal(1f, r.Alpha);
        Assert.True(r.Keeps && r.Wanted);
        for (int n = 0; r.Keeps; n++) { Assert.True(n < 60); r.Look(F, Next(n), false); }
        Assert.Equal(Is.Goes, r.At);
    }

    [Theory]
    [InlineData(1 / 144f)]
    [InlineData(1 / 180f)]
    public void At_a_higher_frame_rate_it_takes_as_long(float step)
    {
        int k = (int)Math.Round(F / step);
        var a = Run(new PageStayRule(), true, Had * k, n => Next(n / k), step: F / k);
        var b = Run(new PageStayRule(), true, Had);
        Assert.InRange(a.Count / (float)k, b.Count - 2, b.Count + 2);
    }

    [Fact]
    public void Of_a_page_that_was_coming_in_itself_no_more_is_seen_than_was()
    {
        var a = Run(new PageStayRule(), true, Had, from: 0.4f);
        Assert.All(a.SkipLast(1), x => Assert.Equal(0.4f, x));
    }

    [Fact]
    public void Broken_frame_lengths_change_nothing()
    {
        var r = new PageStayRule();
        r.Begin(1f, true);
        r.Look(float.NaN, -1f, false); r.Look(-1f, -1f, false);
        Assert.Equal(1f, r.Alpha); Assert.True(r.Keeps);
    }

    // it moves between two beats too, by the clock without jumps ("Raise FM's 60 fps cap")
    [Fact]
    public void It_goes_by_the_clock_of_what_moves()
    {
        string dir = AppContext.BaseDirectory;
        while (dir != null && !File.Exists(Path.Combine(dir, "plugin", "Outlier", "PageStay.cs"))) dir = Path.GetDirectoryName(dir);
        Assert.NotNull(dir);
        string probe = File.ReadAllText(Path.Combine(dir, "plugin", "Outlier", "Probe.cs")), stay = File.ReadAllText(Path.Combine(dir, "plugin", "Outlier", "PageStay.cs"));
        int at = probe.IndexOf("private static void Moves(float t)", StringComparison.Ordinal);
        Assert.InRange(probe.IndexOf("PageStay.Moving", at, StringComparison.Ordinal), at, probe.IndexOf("internal static bool Fading", at, StringComparison.Ordinal));
        Assert.Contains("Step(Beat.Step)", stay);
    }
}
