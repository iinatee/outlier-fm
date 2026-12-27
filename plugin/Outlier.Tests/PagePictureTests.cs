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
        Assert.InRange(a[0].Alpha, 0.3f, 0.45f);                                            // seen at once: a frame of FM's may stand still right after the press
        Assert.True(a.First(s => s.Alpha >= 0.5f).At <= 0.04f);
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
        float was = r.Alpha; Assert.InRange(was, 0.3f, 0.95f);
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

    // ---- after 0.40: "FM screens are all notably slower than outlier screens. They should all feel like outlier screens." ----------------------------------------

    private static readonly Dictionary<uint, PageTable.Row> Table = PageTable.Read(new System.IO.StreamReader(Find("plugin", "Outlier", "data", "pages.txt")));
    private static string Find(params string[] at)
    {
        var d = new System.IO.DirectoryInfo(AppContext.BaseDirectory); while (d != null && !System.IO.File.Exists(System.IO.Path.Combine(d.FullName, "navigation.py"))) d = d.Parent;
        return System.IO.Path.Combine(new[] { d.FullName }.Concat(at).ToArray());
    }
    private static string Id(uint uid, bool asked, params (string Name, string Said)[] given)
        => PagePictureRule.Id(uid, Table[uid].Needs.Select(n => (n.Name, n.Must)), given.ToDictionary(g => g.Name, g => g.Said), asked);
    private const uint Player = 2208093440, Club = 3146487296, Hub = 2384599296, Search = 3173313024, News = 3720559105, Squad = 1381513472;

    [Fact]
    public void A_page_is_known_by_what_it_was_asked_to_show()
    {
        Assert.Equal(Id(Player, true, ("player", "1:555"), ("team", "24:9")), Id(Player, true, ("team", "24:9"), ("player", "1:555")));      // in whatever order
        Assert.NotEqual(Id(Player, true, ("player", "1:555")), Id(Player, true, ("player", "1:556")));
        Assert.NotEqual(Id(Club, true, ("club", "3:7")), Id(Club, true, ("club", "3:8")));
        Assert.NotEqual(Id(Player, true, ("player", "1:555")), Id(Squad, true, ("team", "24:9")));
        Assert.NotNull(Id(News, true)); Assert.NotNull(Id(Hub, true));                              // pages that are about nothing but your game
    }

    [Fact]
    public void Where_it_cant_be_told_there_is_no_picture()
    {
        Assert.Null(Id(Player, true));                                                              // nobody was named
        Assert.Null(Id(Player, true, ("player", "")));
        Assert.Null(Id(Player, true, ("player", null)));                                            // something that only lives while the game runs
        Assert.Null(Id(Search, true, ("type", "i1"), ("isplayerrecruitment", "b1"), ("team", null)));
        Assert.Null(PagePictureRule.Id(9, new[] { ("team", false) }, new Dictionary<string, string> { ["team"] = "" }));      // a team is there, but not known yet
        Assert.NotNull(Id(Player, true, ("player", "1:555"), ("team", "")));                       // the player is, and that is what the page is about
        Assert.Null(Id(News, true, ("match", null)));
        Assert.Null(PagePictureRule.Id(0, Array.Empty<(string, bool)>(), new Dictionary<string, string>()));
    }

    // A main page that needs nothing by FM's files may be given a club all the same; and what FM's history has of such a page says too little
    [Fact]
    public void What_a_page_was_given_without_needing_it_counts_too()
    {
        Assert.NotEqual(Id(News, true), Id(News, true, ("club", "3:7")));
        Assert.NotEqual(Id(News, true, ("club", "3:8")), Id(News, true, ("club", "3:7")));
        Assert.Null(Id(News, false)); Assert.Null(Id(Hub, false));
        Assert.Equal(Id(Club, true, ("club", "3:7")), Id(Club, false, ("club", "3:7"), ("something", "3:9")));
        Assert.True(PagePictureRule.Anyones("ClubScreen", "3706171392")); Assert.False(PagePictureRule.Anyones("ClubScreen", "3706171392 +club=3:7")); Assert.False(PagePictureRule.Anyones("NewsHomeSite", "3720559105"));
    }

    [Fact]
    public void A_page_that_has_moved_on_to_somebody_else_is_found_out()
    {
        string id = Id(Player, true, ("player", "1:555"), ("team", "24:9"));
        Assert.False(PagePictureRule.Denies(id, "player", "1:555")); Assert.True(PagePictureRule.Denies(id, "Player", "1:556"));
        Assert.False(PagePictureRule.Denies(id, "comp", "25:3"));                                   // wasn't asked for
        Assert.False(PagePictureRule.Denies(id, "player", "")); Assert.False(PagePictureRule.Denies(id, "player", null)); Assert.False(PagePictureRule.Denies(null, "player", "1:5"));
        Assert.False(PagePictureRule.Denies("5 type=i1", "type", "i2"));                            // a setting may change while it is open
    }

    [Fact]
    public void Asked_for_with_a_tab_it_is_only_that_tab()
    {
        string id = Id(Hub, true, ("selectedtabindex", "i2"));
        Assert.NotEqual(Id(Hub, true), id);
        Assert.False(PagePictureRule.Strays(id, "selectedTabIndex", 2)); Assert.True(PagePictureRule.Strays(id, "selectedTabIndex", 3));
        Assert.False(PagePictureRule.Strays(Id(Hub, true), "selectedTabIndex", 3)); Assert.False(PagePictureRule.Strays(id, null, 3)); Assert.False(PagePictureRule.Strays(id, "selectedTabIndex", -1));
        Assert.True(PagePictureRule.TabName("selectedTabIndex")); Assert.False(PagePictureRule.TabName("tabtoopen")); Assert.False(PagePictureRule.TabName(null));
    }

    [Theory]
    [InlineData(16000, 3180, 1384, 26)]           // his: every page of an evening
    [InlineData(8000, 3180, 1384, 14)]
    [InlineData(4096, 2300, 1384, 10)]
    [InlineData(2048, 1660, 1020, 9)]             // a small card at full HD, 60 MB
    [InlineData(128, 5000, 2100, 4)]
    [InlineData(48000, 1660, 1020, 30)]
    public void As_many_are_kept_as_the_card_has_room_for(int memory, int w, int h, int most)
    {
        Assert.Equal(most, PagePictureRule.Room(memory, w, h));
        if (most > 4) Assert.True(most * (long)w * h * 4 / 1048576.0 <= Math.Max(60, Math.Min(450, memory * 0.03)) + 0.01);
    }

    private static byte[] Dots(int n, Func<int, (int R, int G, int B, int A)> of) => Enumerable.Range(0, n).SelectMany(i => { var (r, g, b, a) = of(i); return new[] { (byte)r, (byte)g, (byte)b, (byte)a }; }).ToArray();

    // On the dark ground of the pages, with a light word here and there
    [Fact]
    public void A_picture_in_other_colours_is_found_out()
    {
        (int, int, int, int) Fm(int i) => i % 9 == 0 ? (220, 220, 225, 255) : (18, 22, 30, 255);
        var fm = Dots(1536, Fm);
        Assert.True(PagePictureRule.Same(PagePictureRule.Compare(fm, fm)));
        Assert.True(PagePictureRule.Same(PagePictureRule.Compare(fm, Dots(1536, i => { var (r, g, b, a) = Fm(i); return (r + 1, g - 1, b + 2, a); }))));      // rounding
        int Lit(int v) => (int)Math.Round(255 * Math.Pow(v / 255.0, 1 / 2.2)); int Dim(int v) => (int)Math.Round(255 * Math.Pow(v / 255.0, 2.2));
        Assert.False(PagePictureRule.Same(PagePictureRule.Compare(fm, Dots(1536, i => { var (r, g, b, a) = Fm(i); return (Lit(r), Lit(g), Lit(b), a); }))));
        Assert.False(PagePictureRule.Same(PagePictureRule.Compare(fm, Dots(1536, i => { var (r, g, b, a) = Fm(i); return (Dim(r), Dim(g), Dim(b), a); }))));
        Assert.False(PagePictureRule.Same(PagePictureRule.Compare(fm, new byte[fm.Length])));
        Assert.False(PagePictureRule.Same(PagePictureRule.Compare(fm, null)));
        Assert.False(PagePictureRule.Same(PagePictureRule.Compare(fm, Dots(1536, i => Fm(i + 4)))));                                                          // another part of the page
        Assert.Equal(0, PagePictureRule.Compare(new byte[64], new byte[64]).Light);
        Assert.Equal(40, PagePictureRule.Compare(fm, Dots(1536, i => (18, 22, 30, i == 700 ? 40 : 255))).Thin);
    }

    [Fact]
    public void The_squares_lie_within_the_page()
    {
        foreach (int length in new[] { 8, 9, 100, 3180 })
            for (int i = 0; i < PagePictureRule.Cols; i++) Assert.InRange(PagePictureRule.Spot(i, PagePictureRule.Cols, length), 0, length - PagePictureRule.Side);
    }

    [Fact]
    public void A_list_is_known_again_by_where_it_stands()
    {
        var now = new[] { "/table/left", "/table/right", "/table/right", "/news" };
        Assert.Equal(new[] { 2, 0, -1, -1 }, PagePictureRule.Match(now, new[] { ("/table/right", 1), ("/table/left", 0), ("/table/right", 2), ("/gone", 0) }));
        Assert.Empty(PagePictureRule.Match(now, Array.Empty<(string, int)>()));
    }

    // Where FM has been asked for the page already, it is whole in four frames
    [Fact]
    public void After_a_tab_or_a_link_it_comes_sooner()
    {
        var r = new PagePictureRule(); r.Begin(PagePictureRule.Soon); int n = 0;
        while (r.At == Is.Comes && n < 20) { r.Look(F, false, false, false, 1f); n++; }
        Assert.InRange(n, 3, 5); Assert.Equal(1f, r.Alpha);
    }

    // The hook library must never be asked for more than the hooks there are (0.39.0): what this needs it hears from them
    [Fact]
    public void It_hooks_nothing_of_its_own()
    {
        foreach (string f in new[] { "PagePicture.cs", "PageShot.cs", "PageLeft.cs" }) Assert.DoesNotContain("HarmonyMethod", System.IO.File.ReadAllText(Find("plugin", "Outlier", f)));
        string shot = System.IO.File.ReadAllText(Find("plugin", "Outlier", "PageShot.cs"));
        Assert.DoesNotContain("targetTexture =", shot); Assert.DoesNotContain("RenderPanel", shot);            // FM's own picture is only read: put back to null, FM's screens are gone
    }
}
