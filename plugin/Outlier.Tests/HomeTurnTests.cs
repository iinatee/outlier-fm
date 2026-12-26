using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;

// Nathan 26 Dec 2026, on 0.37: "The transition between home and messages needs to be completely fluid. It's too common of a jump to not be."
public class HomeTurnTests
{
    private const float F = 1 / 60f;

    // The page's opacity frame by frame until FM may take it; the first frame is the long one FM closed it in
    private static List<float> Run(HomeTurnRule r, System.Func<int, bool> whole, System.Func<int, float> dt = null, float from = 1f, float pace = 1f, System.Func<int, bool> home = null)
    {
        var seen = new List<float>();
        r.Begin(from);
        for (int n = 0; r.Keeps; n++)
        {
            Assert.True(n < 200, "the page never gave way");
            r.Look(n == 0 ? 0.19f : dt?.Invoke(n) ?? F, home?.Invoke(n) ?? true, whole(n), pace);
            seen.Add(r.Alpha);
        }
        return seen;
    }

    [Fact]
    public void Where_Home_stands_the_page_fades_at_once_and_evenly()
    {
        var r = new HomeTurnRule();
        var a = Run(r, _ => true);
        Assert.Equal(1f, a[0]);
        Assert.Equal(0f, a[^1]);
        Assert.InRange(a.Count, 9, 11);                                   // 0.15 s at 60 a second
        for (int i = 1; i < a.Count; i++) { Assert.True(a[i] < a[i - 1]); Assert.True(a[i - 1] - a[i] < 0.25f, $"a jump of {a[i - 1] - a[i]:0.00} at frame {i}"); }
        Assert.Equal(0f, r.Waited);
        Assert.Equal("", r.Why);
    }

    [Fact]
    public void At_a_higher_frame_rate_it_takes_as_long_in_smaller_steps()
    {
        var a = Run(new HomeTurnRule(), _ => true, _ => 1 / 144f);
        Assert.InRange(a.Count / 144f, 0.14f, 0.17f);
        Assert.True(a.Zip(a.Skip(1), (x, y) => x - y).Max() < 0.1f);
    }

    [Fact]
    public void The_page_stays_whole_until_Home_is_there()
    {
        var r = new HomeTurnRule();
        var a = Run(r, n => n >= 12);
        Assert.All(a.Take(13), x => Assert.Equal(1f, x));
        Assert.True(a[13] < 1f);
        Assert.InRange(r.Waited, 0.19f, 0.21f);
    }

    [Fact]
    public void It_does_not_wait_for_ever()
    {
        var r = new HomeTurnRule();
        var a = Run(r, _ => false);
        Assert.InRange(r.Waited, HomeTurnRule.Wait - 0.001f, HomeTurnRule.Wait + 0.02f);
        Assert.Equal(0f, a[^1]);
        Assert.NotEqual("", r.Why);
    }

    // to Squad with Home under Messages: nothing is kept, and it does not blink out before FM has the other screen there
    [Fact]
    public void For_another_screen_it_is_let_go_as_it_is()
    {
        var r = new HomeTurnRule();
        var a = Run(r, _ => true, home: _ => false);
        Assert.Single(a);
        Assert.Equal(1f, a[0]);
        Assert.False(r.Keeps);
    }

    [Fact]
    public void Once_it_fades_it_goes_on_whatever_comes()
    {
        var a = Run(new HomeTurnRule(), n => n == 0, home: n => n < 3);
        Assert.Equal(0f, a[^1]);
        Assert.InRange(a.Count, 9, 11);
    }

    // FM works on after a Continue: frames of 0.12 s
    [Fact]
    public void Slow_frames_do_not_leave_it_hanging()
    {
        var r = new HomeTurnRule();
        var a = Run(r, _ => true, _ => 0.12f);
        Assert.InRange(a.Count, 3, 4);
        Assert.InRange(r.Faded, 0.2f, HomeTurnRule.Most + 0.12f);
        Assert.InRange(Run(new HomeTurnRule(), _ => true, _ => 0.26f).Count, 2, 3);
    }

    // pressed while Messages was still coming in
    [Fact]
    public void It_starts_from_what_is_seen_of_it()
    {
        var a = Run(new HomeTurnRule(), _ => true, from: 0.4f);
        Assert.Equal(0.4f, a[0]);
        Assert.All(a, x => Assert.InRange(x, 0f, 0.4f));
    }

    [Fact]
    public void Movement_less_and_off()
    {
        Assert.InRange(Run(new HomeTurnRule(), _ => true, pace: 0.5f).Count, 5, 6);
        Assert.Equal(new[] { 0f }, Run(new HomeTurnRule(), _ => true, pace: 0f));
        var a = Run(new HomeTurnRule(), n => n >= 5, pace: 0f);           // no fade, and no empty screen either
        Assert.Equal(new[] { 1f, 1f, 1f, 1f, 1f, 0f }, a);
    }

    [Fact]
    public void A_page_FM_leaves_there_is_given_back_in_the_end()
    {
        var r = new HomeTurnRule();
        Run(r, _ => true);
        for (int i = 0; i < 100; i++) r.Look(F, true, true, 1f);
        Assert.False(r.Stuck);
        for (int i = 0; i < 100; i++) r.Look(F, true, true, 1f);
        Assert.True(r.Stuck);
        r.End();
        Assert.False(r.Stuck);
        Assert.False(r.Keeps);
    }
}
