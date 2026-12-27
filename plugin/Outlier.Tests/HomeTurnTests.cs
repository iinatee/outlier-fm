using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;
using Is = Outlier.HomeTurnRule.Is;

// Nathan 26 Dec 2026, on 0.37: "The transition between home and messages needs to be completely fluid. It's too common of a jump to not be." And 27 Dec, on 0.41:
// "Remnants of the prior screen flash when transitioning."
public class HomeTurnTests
{
    private const float F = 1 / 60f;

    // The page's opacity frame by frame until FM may take it; the first frame is the long one FM closed it in
    private static List<float> Run(HomeTurnRule r, System.Func<int, bool> whole, float from = 1f, System.Func<int, bool> home = null)
    {
        var seen = new List<float>();
        r.Begin(from);
        for (int n = 0; r.Keeps; n++)
        {
            Assert.True(n < 200, "the page never gave way");
            r.Look(n == 0 ? 0.19f : F, home?.Invoke(n) ?? true, whole(n));
            seen.Add(r.Alpha);
        }
        return seen;
    }

    [Fact]
    public void Where_Home_stands_the_page_is_gone_in_the_frame_FM_closes_it()
    {
        var r = new HomeTurnRule();
        Assert.Equal(new[] { 0f }, Run(r, _ => true));
        Assert.True(r.Swapped);
        Assert.Equal(0f, r.Waited);
        Assert.Equal("", r.Why);
    }

    // never less of it than was seen, and never both
    [Fact]
    public void The_page_stays_whole_until_Home_is_there()
    {
        var r = new HomeTurnRule();
        var a = Run(r, n => n >= 12);
        Assert.All(a.Take(12), x => Assert.Equal(1f, x));
        Assert.Equal(0f, a[12]);
        Assert.Equal(13, a.Count);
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
        Assert.False(r.Keeps || r.Swapped);
    }

    // pressed while Messages was still coming in
    [Fact]
    public void It_is_never_more_than_was_seen_of_it() => Assert.All(Run(new HomeTurnRule(), n => n >= 5, from: 0.4f), x => Assert.InRange(x, 0f, 0.4f));

    [Fact]
    public void A_page_FM_leaves_there_is_given_back_in_the_end()
    {
        var r = new HomeTurnRule();
        Run(r, _ => true);
        for (int i = 0; i < 100; i++) r.Look(F, true, true);
        Assert.False(r.Stuck);
        for (int i = 0; i < 100; i++) r.Look(F, true, true);
        Assert.True(r.Stuck);
        r.End();
        Assert.False(r.Stuck);
        Assert.Equal(Is.Off, r.At);
    }

    [Fact]
    public void Broken_frame_lengths_change_nothing()
    {
        var r = new HomeTurnRule(); r.Begin(1f);
        r.Look(F, true, false); r.Look(float.NaN, true, false); r.Look(-1f, true, false);
        Assert.Equal(0f, r.Waited);
        Assert.True(r.Keeps);
    }
}
