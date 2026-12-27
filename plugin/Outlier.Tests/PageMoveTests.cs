using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Outlier;
using Xunit;

// Nathan 27 Dec 2026, on 0.43, of going from page to page: "I think it's as good as we'll get. Could feel more fluid." The page that comes slides the last bit to its place. What he
// has turned down stays out: no page less bright than it is, no two pages mixed, nothing slower
public class PageMoveTests
{
    private static List<float> Run(PageMoveRule r, float dt, float pace = 1f, Func<int, float> of = null)
    {
        var seen = new List<float>(); r.Begin(pace);
        for (int n = 0; r.On; n++) { Assert.True(n < 200, "it never came to its place"); r.Look(of?.Invoke(n) ?? dt, pace); seen.Add(r.Off); }
        return seen;
    }

    [Theory]
    [InlineData(60)]
    [InlineData(144)]
    [InlineData(180)]
    public void It_comes_to_its_place_fast_at_first_and_never_back(int rate)
    {
        var a = Run(new PageMoveRule(), 1f / rate);
        Assert.Equal(PageMoveRule.Far, a[0]);                                          // seen where it begins, in the frame it comes in
        for (int i = 1; i < a.Count; i++) Assert.True(a[i] < a[i - 1]);
        for (int i = 2; i < a.Count - 1; i++) Assert.True(a[i - 1] - a[i] <= a[i - 2] - a[i - 1] + 0.001f || i == 2);
        Assert.Equal(0f, a[^1]);
        Assert.InRange((a.Count - 1) / (float)rate, PageMoveRule.Takes - 0.001f, PageMoveRule.Takes + 2f / rate);
    }

    // FM's long frame on a page that was seen before begins 0.1 s after the press or later (his log of 0.43): there is next to nothing left to go then, half a dot
    [Fact]
    public void It_is_as_good_as_there_before_FMs_long_frame()
    {
        var a = Run(new PageMoveRule(), 1f / 180f);
        Assert.InRange(a[18] * 1.5234f, 0f, 0.6f);
    }

    [Fact]
    public void A_long_frame_does_not_make_it_jump_nor_last()
    {
        var a = Run(new PageMoveRule(), 0, 1f, n => n == 3 ? 0.2f : 1 / 60f);
        Assert.InRange(a[2] - a[3], 0f, PageMoveRule.Far * 0.4f);
        var b = Run(new PageMoveRule(), 0.12f);                                        // eight frames a second: over by the clock
        Assert.InRange(b.Count, 2, 4);
    }

    // Preferences > Outlier > Display: less movement is half the time; none is none
    [Fact]
    public void It_follows_the_choice_of_movement()
    {
        Assert.InRange((Run(new PageMoveRule(), 1 / 180f, 0.5f).Count - 1) / 180f, 0.069f, 0.082f);
        var r = new PageMoveRule(); r.Begin(0f); Assert.False(r.On); Assert.Equal(0f, r.Off);
    }

    [Theory]
    [InlineData(1.5234375f)]
    [InlineData(1f)]
    [InlineData(0f)]
    public void It_stands_on_whole_dots_all_the_way(float k)
    {
        foreach (float off in Run(new PageMoveRule(), 1 / 144f))
        {
            float w = PageMoveRule.Whole(off, k); Assert.InRange(w - off, -0.51f, 0.51f);
            if (k > 0f) Assert.Equal(0f, MathF.Abs(w * k - MathF.Round(w * k)), 0.001f);
        }
        Assert.Equal(0f, PageMoveRule.Whole(0f, k));
    }

    private static string Find(params string[] path)
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent) { string p = Path.Combine(new[] { d.FullName }.Concat(path).ToArray()); if (File.Exists(p)) return p; }
        throw new FileNotFoundException(string.Join("/", path));
    }
    private static string Code(string file) => File.ReadAllText(Find("plugin", "Outlier", file));

    // It is only moved: no page is seen through, and none is waited for
    [Fact]
    public void Nothing_of_a_page_but_its_place_changes()
    {
        string code = Code("PageMove.cs"); code = code[code.IndexOf("internal static class PageMove", StringComparison.Ordinal)..];
        Assert.DoesNotContain("opacity", code);
        Assert.DoesNotContain("visibility", code);
        Assert.Contains("e.style.translate = StyleKeyword.Null", code);                // and it is given back
        Assert.DoesNotContain("HarmonyMethod", code);
        // what it leaves free is covered: a main screen stands open beneath
        Assert.Contains("_edge.style.scale", code); Assert.Contains("KeyFindings.Ground", code);
        // from above, so that the ground comes at the foot of a page, never over the coloured field many begin with; and only from behind the bar
        Assert.Contains("new Length(-off)", code); Assert.Contains("a.y + a.height - PageMoveRule.Far", code); Assert.Contains("if (!Behind(root, over)) return;", code);
    }

    // The page is moved in the frame in which it is first seen, not before (nothing waits) and not after (it would jump)
    [Fact]
    public void It_begins_in_the_frame_the_page_is_seen_in()
    {
        string pic = Code("PagePicture.cs");
        int off = pic.IndexOf("if (Rule.At == PagePictureRule.Is.Off)", StringComparison.Ordinal), page = pic.IndexOf("PageMove.Page(next)", StringComparison.Ordinal);
        Assert.InRange(page, off, off + 320);
        Assert.Contains("Rule.Held && Rule.Why == \"\"", pic[off..page]);              // only a page that was waited for, not whatever is there
        // the picture moves within its frame, which stands and hides what is beneath; and it isn't taken away from over the page before it stands
        Assert.Contains("PageMove.Picture(_pane.hierarchy[0]", pic); Assert.Contains("s.overflow = Overflow.Hidden", pic); Assert.Contains("whole && !PageMove.Moving", pic);
        // the first picture of a session is compared with the page itself: that one stands
        Assert.Contains("if (PageShot.Proven) PageMove.Picture", pic);
        foreach (string f in new[] { "HomeTurn.cs", "PageStay.cs" }) Assert.Matches("stood && !Rule\\.Keeps && Rule\\.Why == \"\"\\) PageMove\\.Page\\(", Code(f));
        // no picture is taken of a page on its way
        Assert.Contains("_up != null || PageMove.Moving", pic); Assert.Contains("|| Probe.Fading)", pic);
        string probe = Code("Probe.cs"); int at = probe.IndexOf("private static void Moves(float t)", StringComparison.Ordinal);
        int p = probe.IndexOf("PagePicture.Moving", at, StringComparison.Ordinal), m = probe.IndexOf("PageMove.Moving", at, StringComparison.Ordinal);
        Assert.InRange(m, p, probe.IndexOf("internal static bool Fading", at, StringComparison.Ordinal));
        Assert.Contains("PageMove.Moving", probe[probe.IndexOf("internal static bool Fading", StringComparison.Ordinal)..][..300]);
    }
}
