using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Outlier.Tests;

// The NXGN message (NxgnRule, NxgnPlan): which message it is, who is scouted and shortlisted, and that no other shortlist is ever filled
public class NxgnTests
{
    private static NxgnFacts F(int n = 50, bool known = true)
    {
        var f = new NxgnFacts { List = "NXGN 2037", Known = known, Records = "x" };
        for (int i = 0; i < n; i++) f.Men.Add(new NxgnMan { Rank = i + 1, P = new Named("Player Name" + i), Club = new Named("Club " + i), Pos = "D/WB (L)", Mask = 8, Age = 18, Ours = i % 5 == 0, Scouted = false, Listed = false, Ref = "x" });
        return f;
    }

    [Theory]
    [InlineData("NXGN 2037: The 50 best wonderkids in football", true, "NXGN 2037")]
    [InlineData("NXGN Women 2027: The 25 best wonderkids in soccer", true, "NXGN Women 2027")]
    [InlineData(" nxgn 2027: de 50 beste wonderkids in het voetbal", true, "nxgn 2027")]
    [InlineData("GOAL50 2027: The best 50 players in the world", false, null)]
    [InlineData("Reaction to NXGN 2037", false, null)]
    [InlineData("", false, null)]
    [InlineData(null, false, null)]
    public void The_message_is_told_by_the_award(string title, bool it, string list)
    {
        Assert.Equal(it, NxgnRule.Is(title));
        if (it) Assert.Equal(list, NxgnRule.Name(title));
    }

    // What FM's text element holds: the award's name is a link, as tags once FM has made them and as data before. 0.60.1 looked at it as it stood and knew none of them
    [Theory]
    [InlineData("<link=\"0\"><style=\"Norml\">NXGN</style></link> 2027: The 50 best wonderkids in football", "NXGN 2027: The 50 best wonderkids in football", "NXGN 2027")]
    [InlineData("<link=\"0\"><style=\"Embed\">NXGN 2027</style></link>: The 50 best wonderkids in football", "NXGN 2027: The 50 best wonderkids in football", "NXGN 2027")]
    [InlineData("\u0001BAAAAGxpbms=\u0002NXGN\u0001 2027: The 50 best wonderkids in football", "NXGN 2027: The 50 best wonderkids in football", "NXGN 2027")]
    [InlineData("<cspace=1><b>NXGN 2027</b>: The 50 best", "NXGN 2027: The 50 best", "NXGN 2027")]
    public void The_title_is_read_without_fms_links(string shown, string reads, string list)
    {
        Assert.False(NxgnRule.Is(shown)); string t = NxgnRule.Title(shown); Assert.Equal(reads, t); Assert.True(NxgnRule.Is(t)); Assert.Equal(list, NxgnRule.Name(t));
    }

    [Fact]
    public void A_title_that_isnt_known_is_told_by_its_form_alone() { Assert.Equal("_<aaaa=\"9\">aa", NxgnRule.Form("\u0001<link=\"0\">Jo")); Assert.Equal("", NxgnRule.Form(null)); Assert.Equal("", NxgnRule.Title(null)); }

    [Fact]
    public void Ours_are_neither_scouted_nor_shortlisted_and_nobody_is_scouted_twice()
    {
        var f = F(); f.Men[1].Scouted = true; f.Men[2].Listed = true; f.Men[3].Ours = null; f.Men[4].Ref = null;
        Assert.Equal(38, NxgnRule.ToScout(f).Count);
        Assert.Equal(39, NxgnRule.ToList(f).Count);
        Assert.DoesNotContain(NxgnRule.ToScout(f), m => m.Ours == true || m.Scouted == true || m.Ref == null);
        Assert.Contains(f.Men[2], NxgnRule.ToList(f));                      // on another shortlist: on this one too
        Assert.Equal(("Scout all 38", true), NxgnRule.Scout(f)); Assert.Equal(("Create shortlist of 39", true), NxgnRule.Shortlist(f));
    }

    [Theory]
    [InlineData(true, false, true)] [InlineData(false, true, true)] [InlineData(null, true, true)] [InlineData(true, null, true)]      // ours at another club, another's at ours
    [InlineData(false, false, false)] [InlineData(null, false, null)] [InlineData(false, null, null)]
    public void Someone_on_loan_to_us_is_ours_as_well(bool? deal, bool? club, bool? ours) => Assert.Equal(ours, NxgnRule.Mine(new NxgnMan { OurDeal = deal, OurClub = club }));

    [Fact]
    public void Nothing_can_be_pressed_before_fm_has_said_whose_they_are_or_when_there_is_nobody_left()
    {
        var f = F(known: false); Assert.False(NxgnRule.Scout(f).Can); Assert.False(NxgnRule.Shortlist(f).Can);
        f = F(); foreach (var m in f.Men) m.Scouted = true; Assert.Equal(("All being scouted", false), NxgnRule.Scout(f));
        foreach (var m in f.Men) m.Ours = true; Assert.False(NxgnRule.Scout(f).Can); Assert.False(NxgnRule.Shortlist(f).Can);
        foreach (var s in new[] { NxgnList.Working, NxgnList.Done, NxgnList.Failed }) { f = F(); f.State = s; Assert.False(NxgnRule.Shortlist(f).Can); }
    }

    private static NxgnItem I(string text, uint ev = 7, bool off = false, params NxgnItem[] under) { var i = new NxgnItem { Text = text, Event = ev, Off = off }; i.Under.AddRange(under); return i; }

    [Fact]
    public void The_entry_with_the_new_lists_name_is_the_one_pressed()
    {
        var mine = I("NXGN 2037"); var all = new List<NxgnItem> { I("Add To Shortlist", 0, false, I("Shortlist"), I("Targets"), mine, I("New Shortlist")) };
        Assert.Equal((mine, true), NxgnRule.Entry(all, "NXGN 2037"));
        Assert.Equal((mine, true), NxgnRule.Entry(new List<NxgnItem> { I("Targets"), mine }, "NXGN 2037"));
    }

    [Fact]
    public void A_single_entry_without_a_name_needs_the_new_list_open_and_another_list_is_never_guessed()
    {
        var one = I("Add Players To Shortlist");
        Assert.Equal((one, false), NxgnRule.Entry(new List<NxgnItem> { one }, "NXGN 2037"));
        Assert.Null(NxgnRule.Entry(new List<NxgnItem> { I("Add", 0, false, I("Shortlist"), I("Targets")) }, "NXGN 2037").Item);
        Assert.Null(NxgnRule.Entry(new List<NxgnItem> { I("Shortlist"), I("Targets") }, "NXGN 2037").Item);
        Assert.Null(NxgnRule.Entry(new List<NxgnItem> { I("Add", 7, true) }, "NXGN 2037").Item);
        Assert.Null(NxgnRule.Entry(new List<NxgnItem> { I("Add", 7, false, I("NXGN 2037", 7, true)) }, "NXGN 2037").Item);
        Assert.Null(NxgnRule.Entry(new List<NxgnItem>(), "NXGN 2037").Item);
    }

    [Theory]
    [InlineData("35", 35)] [InlineData("35 players", 35)] [InlineData("(1,204)", 1204)] [InlineData("0", 0)] [InlineData("", -1)] [InlineData("Empty", -1)] [InlineData("12 of 40", 12)]
    public void How_many_are_on_a_shortlist(string s, int n) => Assert.Equal(n, NxgnRule.Number(s));

    [Fact]
    public void It_is_done_when_fms_count_has_gone_up_or_is_full()
    {
        Assert.False(NxgnRule.Added(0, 0, 35)); Assert.True(NxgnRule.Added(0, 35, 35)); Assert.True(NxgnRule.Added(0, 33, 35)); Assert.True(NxgnRule.Added(35, 35, 35)); Assert.False(NxgnRule.Added(10, 10, 35)); Assert.False(NxgnRule.Added(0, -1, 35));
    }

    [Theory]
    [InlineData(1539, 731)] [InlineData(1040, 731)] [InlineData(700, 600)] [InlineData(620, 360)] [InlineData(1900, 900)]
    public void Everyone_is_on_the_page_once_inside_it_and_nothing_lies_over_anything(float w, float h)
    {
        var f = F(); var page = NxgnPlan.Build(f, w, h);
        foreach (var t in page.Kids) { Assert.True(t.X >= 0 && t.Y >= 0 && t.X + t.W <= w + 0.5f && t.Y + t.H <= h + 0.5f, $"{t.Key} {t.X} {t.Y} {t.W} {t.H}"); }
        for (int i = 0; i < page.Kids.Count; i++) for (int k = i + 1; k < page.Kids.Count; k++) { var a = page.Kids[i]; var b = page.Kids[k]; Assert.False(a.X < b.X + b.W && b.X < a.X + a.W && a.Y < b.Y + b.H && b.Y < a.Y + a.H, $"{a.Key} {b.Key}"); }
        var faces = All(page).Where(b => b.Face != null).Select(b => b.Face).ToList();
        Assert.Equal(f.Men.Select(m => m.P).OrderBy(p => p.Name), faces.OrderBy(p => p.Name));
        Assert.Single(All(page), b => b.Act != null); Assert.Single(All(page), b => b.Do == NxgnPlan.List);
        // in a row or a card, words don't run into each other
        foreach (var b in All(page).Where(b => b.Kids != null && b.Kids.Count(k => k.Text != null) > 1))
        {
            var words = b.Kids.Where(k => k.Text is { Length: > 0 }).ToList();
            for (int i = 0; i < words.Count; i++) { Assert.True(words[i].W > 0 && words[i].X + words[i].W <= b.W + 1, words[i].Text); for (int k = i + 1; k < words.Count; k++) { var p = words[i]; var q = words[k]; Assert.False(p.X < q.X + q.W - 1 && q.X < p.X + p.W - 1 && p.Y < q.Y + q.H - 6 && q.Y < p.Y + p.H - 6, $"'{p.Text}' over '{q.Text}' at {w}"); } }
        }
    }
    private static IEnumerable<Bx> All(Bx b) { yield return b; foreach (var k in b.Every()) foreach (var x in All(k)) yield return x; }

    [Fact]
    public void At_21_to_9_all_fifty_stand_in_view_and_short_lists_are_drawn_too()
    {
        Assert.DoesNotContain(All(NxgnPlan.Build(F(), 1539, 731)), b => b.Scrolls);
        foreach (int n in new[] { 1, 4, 5, 6, 7, 25, 100 }) Assert.Equal(n, All(NxgnPlan.Build(F(n), 1539, 731)).Count(b => b.Face != null));
    }
}

// Which of FM's message views is on the screen (PortalPick). FM leaves the page of the message before in its place
public class PortalPickTests
{
    private static PortalSight S(bool? up, bool shown = true, bool visible = true, bool inside = true, float opacity = 1) => new() { Up = up, Shown = shown, Visible = visible, Inside = inside, Opacity = opacity };
    private static int Of(params PortalSight[] s) => PortalPick.Of(new List<PortalSight>(s));

    [Fact]
    public void The_page_fm_has_turned_to_is_it_wherever_it_stands()
    {
        Assert.Equal(1, Of(S(false), S(true))); Assert.Equal(0, Of(S(true), S(false)));
        Assert.Equal(1, Of(S(false), S(true, opacity: 0)));                 // it is just coming in
        Assert.Equal(-1, Of());
        Assert.Equal(1, Of(S(false, opacity: 0), S(false)));                // none is said to be up: what can be seen
        Assert.Equal(-1, Of(S(true, shown: false)));                        // Messages has been put away
    }

    [Fact]
    public void Where_fm_does_not_say_what_can_be_seen_decides()
    {
        Assert.Equal(1, Of(S(null, visible: false), S(null))); Assert.Equal(1, Of(S(null, opacity: 0), S(null))); Assert.Equal(1, Of(S(null, inside: false), S(null)));
        Assert.Equal(0, Of(S(null), S(null, inside: false))); Assert.Equal(-1, Of(S(null, opacity: 0)));
        Assert.Equal(1, Of(S(true, inside: false), S(true)));               // two tools, each with a page turned to
        Assert.Equal(1, Of(S(true, inside: false), S(null)));
    }
}
