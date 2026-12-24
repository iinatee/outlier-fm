using System;
using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;

// Last Match's graphs when opened: every box stands in what holds it, whatever the match was, and its figures say what FM's say
public class LastMatchCardTests
{
    public static IEnumerable<object[]> Names() => LastMatches.Pages().Select(p => new object[] { p.Item1 });
    private static Bx Page(string name) => LastMatches.Pages().First(p => p.Item1 == name).Item2;
    private static IEnumerable<Bx> Deep(Bx b) { yield return b; foreach (var k in b.Every()) foreach (var q in Deep(k)) yield return q; }
    private static List<string> Words(Bx b) => Deep(b).Where(q => q.Text != null).Select(q => q.Text).ToList();

    [Theory]
    [MemberData(nameof(Names))]
    public void Boxes_stand_in_what_holds_them(string name)
    {
        void In(Bx p)
        {
            foreach (var k in p.Every())
            {
                bool rolls = p.Scrolls; const float e = 3.5f;                   // a word's box may be a little over its row
                Assert.True(k.X >= -e && k.X + k.W <= p.W + e && k.Y >= -14 && (rolls || k.Y + k.H <= p.H + e), $"{name}: {k.Key} '{k.Text}' {k.X:0},{k.Y:0} {k.W:0}x{k.H:0} in {p.W:0}x{p.H:0}");
                In(k);
            }
        }
        var page = Page(name); In(page); Assert.Equal(page.Kids.Count, page.Kids.Select(k => k.Key).Distinct().Count()); Assert.All(page.Kids, k => Assert.NotNull(k.Key));
        for (int i = 0; i < page.Kids.Count; i++) for (int j = i + 1; j < page.Kids.Count; j++) { var a = page.Kids[i]; var b = page.Kids[j]; Assert.False(a.X + 1 < b.X + b.W && b.X + 1 < a.X + a.W && a.Y + 1 < b.Y + b.H && b.Y + 1 < a.Y + a.H, $"{name}: {a.Key} on {b.Key}"); }
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void No_word_is_cut(string name)
    {
        foreach (var b in Deep(Page(name))) if (b.Text != null) { Assert.DoesNotContain("\u2026", b.Text); if (!b.Wrap) Assert.True(Sheet.Wide(b.Text, b.Size, b.Bold) <= b.W + 1, $"{name}: '{b.Text}' {Sheet.Wide(b.Text, b.Size, b.Bold)} in {b.W}"); }
    }

    [Fact]
    public void Nothing_lights_up_under_the_mouse() { foreach (var (_, p) in LastMatches.Pages()) Assert.DoesNotContain(Deep(p), b => b.Lit); }

    [Fact]
    public void A_heat_map_offers_both_teams_three_phases_the_team_and_each_man()
    {
        var acts = Deep(Page("opened-heat-man")).Where(b => b.Do != null).Select(b => b.Do).ToList();
        Assert.Contains("side:them", acts); Assert.DoesNotContain("side:us", acts); Assert.Contains("phase:1", acts); Assert.Contains("phase:2", acts); Assert.Contains("man:", acts); Assert.Equal(12, acts.Count(a => a.StartsWith("man:") && a != "man:"));
        Assert.Contains("side:us", Deep(Page("opened-heat-theirs")).Select(b => b.Do));
    }

    [Fact]
    public void Another_man_leaves_the_tabs_as_they_are()
    {
        Bx Tab(string p) => Page(p).Kids.First(k => k.Key == "tabs"); Assert.Equal(Words(Tab("opened-heat-man")), Words(Tab("opened-heat-team")));
    }

    [Fact]
    public void The_story_counts_the_score_and_the_halves()
    {
        var w = Words(Page("opened-story")); foreach (string s in new[] { "0 - 1", "0 - 2", "1 - 2", "1 - 3", "1 - 4", "1 - 5", "9'", "Renzo (pen)", "xG to 45'", "1.48", "2.45", "40'", "5'", "Groningen" }) Assert.Contains(s, w);
        Assert.Contains("On top, extra time", Words(Page("opened-story-many")));
        var (rows, us, them) = LastMatchCard.Halves(new OpenedStory { Length = 98, Bars = new[] { 1f, 1, 1, 1, 1, 0, -1, -1, -1, 1, 1, 1, 1, 1, 1, 1, 1, 1 } });
        Assert.Equal(new[] { "On top, first half", "On top, second half" }, rows); Assert.Equal(new[] { "25'", "45'" }, us); Assert.Equal(new[] { "15'", "0'" }, them);
    }

    [Fact]
    public void What_FM_does_not_say_is_not_shown_as_nought()
    {
        var f = new OpenedFacts { Kind = "shots" }; f.Us.Name = "Us"; f.Them.Name = "Them"; f.Us.Shots.All = 4; var w = Words(LastMatchCard.Build(f, 968, 640));
        Assert.Contains("-", w); Assert.DoesNotContain("What came of them", w); Assert.DoesNotContain("0", w);
    }

    [Fact]
    public void One_mans_map_lies_as_his_teams_does()
    {
        var g = new byte[65 * 100]; for (int a = 25; a < 40; a++) for (int l = 80; l < 95; l++) g[a * 100 + l] = 200;      // a striker, far ahead
        var near = new byte[65 * 100]; for (int a = 25; a < 40; a++) for (int l = 2; l < 12; l++) near[a * 100 + l] = 200;
        var all = new[] { near, g, null };
        var m = LastMatchCard.MapOf(all, 1, 65, 100, false, 0xFFDF2B, true, "k"); Assert.Equal(100, m.Thirds[2]); Assert.NotNull(m.Pic); Assert.Equal("", m.Says);
        Assert.Equal(100, LastMatchCard.MapOf(all, 1, 65, 100, true, 0xFFDF2B, true, "k").Thirds[0]);
        Assert.Null(LastMatchCard.MapOf(all, 2, 65, 100, false, 0xFFDF2B, true, "k").Pic); Assert.NotEqual("", LastMatchCard.MapOf(all, -1, 65, 100, false, 0xFFDF2B, true, "k").Says);
    }

    [Fact]
    public void Scorers_go_with_their_minutes()
    {
        List<int> At(params int[] m) => m.ToList();
        var told = new List<(int, List<int>, string, bool)> { (0, At(12, 61), "A", true), (2, At(61), "B", false), (1, At(70), "C", false), (3, At(80), "Red", true), (0, At(90), "", true) };
        Assert.Equal(new[] { "A", "A", "B (pen)", "C (og)", "", "", "" }, LastMatchPlan.Scorers(new[] { (12, true), (61, true), (61, false), (70, true), (80, true), (90, true), (-1, true) }, told));
    }
}
