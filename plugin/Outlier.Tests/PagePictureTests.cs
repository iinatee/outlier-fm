using System;
using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;
using Is = Outlier.PagePictureRule.Is;

// Nathan 26 Dec 2026, on 0.39.1: "Have every screen react how Messages>Home feels. Have it feel like home>messages if that's not possible." and, of the list on
// the left: "Better, but it's still not smooth when FM menus are opened."
public class PagePictureTests
{
    private const float F = 1 / 60f;

    // Squad, Tactics or Fixtures in his log: FM opens the page some 90 ms after the press, in one frame of 0.18 s, and has it whole after 0.4 s
    private static readonly float[] Long = { F, F, F, F, F, F, 0.18f, F, F, F, F, F, F, F };
    private static float Step(int n) => n < Long.Length ? Long[n] : F;

    private sealed record Seen(float At, float Alpha, bool Shields);
    private static List<Seen> Run(PagePictureRule r, Func<float, bool> opened, Func<float, bool> whole, Func<float, bool> other = null, float pace = 1f, Func<int, float> step = null)
    {
        var seen = new List<Seen>(); float t = 0f;
        r.Begin();
        for (int n = 0; r.At != Is.Off; n++)
        {
            Assert.True(n < 2000, "it never ended");
            float dt = (step ?? Step)(n); if (n > 0) t += dt;
            r.Look(dt, opened(t), other?.Invoke(t) ?? false, whole(t), pace);
            seen.Add(new(t, r.Alpha, r.Shields));
        }
        return seen;
    }

    [Fact]
    public void The_page_is_seen_whole_before_FM_begins_on_it()
    {
        var a = Run(new PagePictureRule(), t => t > 0.1f, t => t > 0.4f);
        Assert.True(a.First(s => s.Alpha >= 0.5f).At <= 0.04f);                             // seen at once
        Assert.True(a.First(s => s.Alpha >= 1f).At <= 0.09f, "a page half seen would stand through FM's long frame");
        for (int i = 1; i < 6; i++) Assert.InRange(a[i].Alpha - a[i - 1].Alpha, 0f, 0.45f);  // it comes, it doesn't pop up
    }

    [Fact]
    public void It_stays_until_the_page_itself_is_whole_and_then_fades_evenly()
    {
        var r = new PagePictureRule();
        var a = Run(r, t => t > 0.1f, t => t > 0.4f);
        Assert.All(a.Where(s => s.At is > 0.1f and <= 0.4f), s => Assert.True(s.Alpha >= 1f && s.Shields));
        var outs = a.Where(s => s.At > 0.4f && s.Alpha < 1f).ToList();
        Assert.InRange(outs[0].At - 0.4f, PagePictureRule.Rest, PagePictureRule.Rest + 3 * F);
        Assert.InRange(outs.Count, 7, 9);
        for (int i = 1; i < outs.Count; i++) Assert.InRange(outs[i - 1].Alpha - outs[i].Alpha, 0f, 0.27f);
        Assert.All(outs, s => Assert.False(s.Shields));                                      // the page can be used from here on
        Assert.Equal(0f, outs[^1].Alpha);
        Assert.Equal("", r.Why);
    }

    [Fact]
    public void A_long_frame_on_the_way_out_is_not_a_jump()
    {
        var r = new PagePictureRule();
        var a = Run(r, t => true, t => t > 0.2f, step: n => n == 18 ? 0.09f : F);
        for (int i = 1; i < a.Count; i++) if (a[i - 1].Alpha > a[i].Alpha) Assert.True(a[i - 1].Alpha - a[i].Alpha < 0.62f, $"{a[i - 1].Alpha:0.00} to {a[i].Alpha:0.00}");
    }

    // a page that is whole for one look only, with more of it still to come
    [Fact]
    public void Whole_for_a_moment_is_not_enough()
    {
        var a = Run(new PagePictureRule(), t => true, t => t is > 0.2f and < 0.23f || t > 0.5f);
        Assert.All(a.Where(s => s.At is > 0.12f and <= 0.5f), s => Assert.True(s.Alpha >= 1f));
    }

    [Theory]
    [InlineData(false, false, false, "no page came", PagePictureRule.Start)]                 // the press opened nothing
    [InlineData(true, false, false, "the page was not whole in time", PagePictureRule.Longest)]
    [InlineData(true, true, false, "another page came", 0f)]                                 // the picture is of another page than FM opened
    public void It_never_stays_for_nothing(bool opened, bool other, bool whole, string why, float at)
    {
        var r = new PagePictureRule();
        var a = Run(r, _ => opened, _ => whole, _ => other);
        Assert.Equal(why, r.Why);
        Assert.InRange(a[^1].At, at, at + 0.35f);
        Assert.Equal(0f, a[^1].Alpha);
    }

    [Fact]
    public void Without_movement_it_is_there_and_gone_in_one_frame()
    {
        var a = Run(new PagePictureRule(), t => true, t => t > 0.4f, pace: 0f);
        Assert.Equal(1f, a[0].Alpha);
        Assert.DoesNotContain(a, s => s.Alpha is > 0f and < 1f);
    }

    [Fact]
    public void Another_row_pressed_meanwhile_lets_it_go_from_where_it_is()
    {
        var r = new PagePictureRule(); r.Begin();
        for (int n = 0; n < 3; n++) r.Look(F, false, false, false, 1f);
        float was = r.Alpha; Assert.InRange(was, 0.2f, 0.95f);
        r.Go("another row was pressed"); r.Look(F, false, false, false, 1f);
        Assert.InRange(r.Alpha, was * 0.6f, was);
        r.Go("twice"); Assert.Equal("another row was pressed", r.Why);
    }

    [Fact]
    public void One_is_taken_once_the_page_has_come_to_rest_and_again_as_the_mouse_comes_to_the_list()
    {
        Assert.False(PagePictureRule.Due(0.2f, -1f, false));
        Assert.True(PagePictureRule.Due(0.4f, -1f, false));
        Assert.True(PagePictureRule.Due(0.1f, -1f, true));                // on its way to the next row already
        Assert.False(PagePictureRule.Due(0.05f, -1f, true));              // something moves
        Assert.False(PagePictureRule.Due(5f, 5f, false));                 // it has one: nothing more is done while the page is read
        Assert.True(PagePictureRule.Due(5f, 5f, true));
        Assert.False(PagePictureRule.Due(5f, 0.5f, true));
    }

    [Theory]
    [InlineData(3440, 1440, 1f, 260f, 56f, 3180f, 1384f)]
    [InlineData(2560, 1080, 0.75f, 260f, 56f, 3153f, 1384f)]              // FM's own scale; a size that is no whole number of dots
    [InlineData(1920, 1080, 1.3333f, 72f, 56f, 1368f, 754f)]
    public void It_is_cut_out_of_the_screen_by_whole_dots(int sw, int sh, float k, float x, float y, float w, float h)
    {
        var d = PagePictureRule.Dots(x, y, w, h, k, sw, sh);
        Assert.InRange(d.X, x * k - 1, x * k + 1); Assert.InRange(d.Y, y * k - 1, y * k + 1);
        Assert.True(d.X + d.W <= sw && d.Y + d.H <= sh);
        var p = PagePictureRule.Part(d, sw, sh);
        // Unity counts rows from the foot: the cut-out's top row is the place's top row
        Assert.Equal(d.X, p.X * sw, 0.01f); Assert.Equal(d.W, p.ScaleX * sw, 0.01f);
        Assert.Equal(sh - d.Y, (p.Y + p.ScaleY) * sh, 0.01f); Assert.Equal(sh - d.Y - d.H, p.Y * sh, 0.01f);
    }

    [Fact]
    public void No_place_no_picture()
    {
        Assert.Equal(default, PagePictureRule.Dots(0f, 0f, float.NaN, 100f, 1f, 1920, 1080));
        Assert.Equal(default, PagePictureRule.Dots(0f, 0f, 100f, 100f, 0f, 1920, 1080));
        Assert.Equal(default, PagePictureRule.Dots(3000f, 0f, 100f, 100f, 1f, 1920, 1080));
    }

    // Every row of the list has a page, by the names navigation.py gives FM's files
    [Fact]
    public void Every_row_of_the_list_has_its_page()
    {
        Assert.Equal(RailCards.Pages.Select(p => p.Button), PagePictureRule.Pages.Select(p => p.Row));
        Assert.Equal(PagePictureRule.Pages.Length, PagePictureRule.Pages.Select(p => p.Page).Distinct().Count());
        var d = new System.IO.DirectoryInfo(AppContext.BaseDirectory); while (d != null && !System.IO.File.Exists(System.IO.Path.Combine(d.FullName, "navigation.py"))) d = d.Parent;
        string plan = System.IO.File.ReadAllText(System.IO.Path.Combine(d.FullName, "navigation.py"));
        foreach (var (row, page) in PagePictureRule.Pages) if (row != "SquadButton") Assert.Contains($"   # {page}\n", plan.Replace("\r", ""));      // Squad: Rail opens First Team
        Assert.Equal("OlrDataHubButton", PagePictureRule.RowOf("Data Hub")); Assert.Equal("", PagePictureRule.RowOf("PlayerReport"));
    }
}
