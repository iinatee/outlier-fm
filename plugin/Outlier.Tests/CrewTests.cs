using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Outlier.Tests;

// Staff's pages (CrewRule, CrewPlan, CrewTeamPlan): who stands where, what is open, how the staff stand in the league, and that whatever can be pressed is listened to.
public class CrewTests
{
    private static IEnumerable<Bx> Every(Bx b) { yield return b; foreach (var k in b.Every()) foreach (var q in Every(k)) yield return q; }
    private static Bx Page(CrewFacts f, Crew.Tab t, CrewLook l = null) => CrewPlan.Build(f, l ?? new(), t, 2087, 851);
    private static IEnumerable<string> Words(Bx b) => Every(b).Select(q => q.Text ?? "").Where(s => s != "");

    [Theory]
    [InlineData("OverviewTabGridCompositionSet", 0)]
    [InlineData("CoachingTeamTabGridCompositionSet", 1)]
    [InlineData("RecruitmentTeamTabGridCompositionSet", 2)]
    [InlineData("MedicalTeamTabGridCompositionSet", 3)]
    [InlineData("AllStaffTabGridCompositionSet", 4)]
    public void Fms_tabs_are_known(string part, int tab) => Assert.Equal((Crew.Tab)tab, Crew.TabOf(part));
    [Fact] public void Another_tab_of_fms_is_left_alone() => Assert.Null(Crew.TabOf("SomethingElse"));

    [Theory]
    [InlineData("Attacking", "Att")]
    [InlineData("GK Shot Stopping", "GK")]
    [InlineData("Working With Youngsters", "Yng")]
    [InlineData("Judging Player Potential", "Potential")]
    [InlineData("Tactical Knowledge", "Tactical")]
    [InlineData("Physiotherapy", "Physio")]
    public void Fms_names_of_attributes_are_ours(string name, string brief) => Assert.Equal(brief, Crew.All[Crew.Named(name)].Short);
    [Fact] public void A_name_in_another_language_lights_nothing() => Assert.Equal(-1, Crew.Named("Angriff"));

    [Fact]
    public void An_open_place_stands_after_those_who_have_the_job()
    {
        var f = Crews.Club(); var rows = CrewRule.Rows(f, new(), f.Depts[1].Jobs, true); int at = rows.FindIndex(r => r.Man == null);
        Assert.Single(rows, r => r.Man == null); Assert.Equal("Scout", rows[at - 1].Man.Job); Assert.NotEqual("Scout", rows[at + 1].Man.Job); Assert.Equal(27, rows.Count);
        Assert.DoesNotContain(CrewRule.Rows(f, new() { Job = "Chief Scout" }, f.Depts[1].Jobs, true), r => r.Man == null);
        Assert.Null(CrewRule.Rows(f, new() { Sort = "a10" }, f.Depts[1].Jobs, true).Last().Man);
    }

    [Fact]
    public void Jobs_without_a_limit_or_without_places_are_never_open()
    {
        Assert.Equal(0, new CrewJob { Limit = Crew.NoLimit, Count = 3 }.Open); Assert.Equal(0, new CrewJob { Limit = -1, Count = 3 }.Open); Assert.Equal(0, new CrewJob { Limit = 0 }.Open); Assert.Equal(0, new CrewJob { Limit = 2, Count = 3 }.Open); Assert.Equal(1, new CrewJob { Limit = 1 }.Open);
        var d = new CrewDept { Name = "Coaching" }; d.Jobs.Add(new() { Name = "A", Limit = 2, Count = 1 }); d.Jobs.Add(new() { Name = "B", Limit = Crew.NoLimit, Count = 4 }); Assert.Equal(-1, d.Places); Assert.Equal("5 people", CrewRule.Filled(d.Count, d.Places));
    }

    [Fact]
    public void A_heading_sorts_one_way_then_the_other_then_not_at_all()
    {
        var l = new CrewLook(); CrewRule.Press(l, "a3", false); Assert.Equal(("a3", false), (l.Sort, l.Up)); CrewRule.Press(l, "a3", false); Assert.Equal(("a3", true), (l.Sort, l.Up)); CrewRule.Press(l, "a3", false); Assert.Equal(("", false), (l.Sort, l.Up));
        var f = Crews.Club(); foreach (string key in new[] { "name", "job", "team", "age", "wage", "until", "fit", "best", "a10", "nation", "type" }) { var a = CrewRule.Sorted(f, new() { Sort = key }, f.Men); Assert.Equal(f.Men.Count(), a.Count); }
        var by = CrewRule.Sorted(f, new() { Sort = "a10" }, f.Men).Where(m => m.Has(10)).Select(m => m.V[10]).ToList(); Assert.Equal(by.OrderByDescending(v => v), by);
        Assert.False(CrewRule.Sorted(f, new() { Sort = "a10", Up = true }, f.Men).Last().Has(10));          // nobody without a figure comes first
    }

    [Fact]
    public void A_contracts_end_is_sorted_by_its_date()
    {
        Assert.True(CrewRule.When("June 2034") < CrewRule.When("December 2034")); Assert.True(CrewRule.When("30/6/2034") < CrewRule.When("January 2035")); Assert.Equal(CrewRule.When("30/6/2034"), CrewRule.When("Jun 2034")); Assert.True(double.IsNaN(CrewRule.When("N/A")));
    }

    [Fact]
    public void What_counts_for_the_job_is_named_first()
    {
        var f = new CrewFacts(); f.Needs["Goalkeeping Coach"] = new() { 2 }; var m = new CrewMan { Job = "Goalkeeping Coach" }; m.V[0] = 19; m.V[2] = 12; m.V[8] = 9; Assert.Equal(new[] { 2, 0 }, CrewRule.Best(f, m, 3)); Assert.Empty(CrewRule.Best(f, new CrewMan(), 2));
    }

    [Fact]
    public void A_club_counts_by_its_best_three()
    {
        Assert.Equal(15, CrewRule.Best3(new[] { 20, 15, 10, 3, double.NaN, 0 })); Assert.True(double.IsNaN(CrewRule.Best3(new[] { double.NaN, 0 })));
        var g = new CrewLeague(); foreach (var (own, v) in new[] { (false, 12.0), (true, 14.0), (false, 16.0), (false, 14.0), (false, double.NaN) }) g.Clubs.Add(new() { Own = own, Fig = new[] { v } }); var s = CrewRule.Stands(g, 0);
        Assert.Equal((2, 4, 14.0), (s.Place, s.Of, s.Median)); Assert.True(s.Clubs[1].Club.Own); Assert.Null(CrewRule.Stands(null, 0)); Assert.Null(CrewRule.Stands(new(), 0));
    }

    [Fact]
    public void The_boards_words_are_cut_to_what_they_say()
    {
        const string calm = "The board have no concerns about the size of the coaching team at the present time."; Assert.Equal("No concerns about the size of the coaching team", CrewRule.Brief(calm)); Assert.Equal("Zu viele Trainer.", CrewRule.Brief("Zu viele Trainer."));
        var f = Crews.Club(); Assert.Equal("No concerns in any department", CrewRule.Board(f)); f.Depts[2].Board = "The board have some concerns about the size of the medical team at the present time."; Assert.Equal("Medical: Some concerns about the size of the medical team", CrewRule.Board(f));
    }

    [Fact]
    public void Someone_who_has_left_isnt_chosen_any_more()
    {
        var f = Crews.Club(); var l = new CrewLook { Man = "gone", Group = "Coaching/gone", Job = "gone" }; l.Ticked.Add("gone"); l.Ticked.Add(f.Men.First().Key); CrewRule.Settle(f, l); Assert.Equal(("", "", "", 1), (l.Man, l.Group, l.Job, l.Ticked.Count));
        l.Seg = 2; Assert.Equal(2, CrewRule.Chosen(f, l).Dept);                                   // the one in full is one of the list beside it
    }

    [Fact]
    public void A_reading_with_nothing_new_says_the_same_and_one_with_something_doesnt()
    {
        var f = Crews.Club(); string was = CrewRule.Said(f); Assert.Equal(was, CrewRule.Said(Crews.Club())); f.Men.First().V[3]++; Assert.NotEqual(was, CrewRule.Said(f));
    }

    [Fact]
    public void Overview_shows_everybody_and_what_is_open()
    {
        var f = Crews.Club(); var p = Page(f, Crew.Tab.Overview); Assert.Equal(63, Every(p).Count(b => b.Face != null && b.Face.Ref != null)); Assert.Equal(2, Words(p).Count(s => s == "1 open"));
        var advert = Every(p).Where(b => b.Act?.In == "PlaceAdvertAction").ToList(); Assert.Equal(2, advert.Count); Assert.All(advert, b => Assert.Equal((CrewPlan.Buttons, "team", true), (b.Act.Own, b.Act.For, b.Act.Bare))); Assert.Equal(3, Every(p).Count(b => b.Act?.In == "!PlaceAdvertAction"));
        Assert.DoesNotContain(Every(Page(Crews.Club(full: true), Crew.Tab.Overview)), b => b.Act?.In == "PlaceAdvertAction"); Assert.DoesNotContain("Open places", Words(Page(Crews.Club(full: true), Crew.Tab.Overview)).Skip(20));
    }

    // 16:9 draws the page at its narrowest: jobs stand in full, and the kinds of coaches as whole words
    [Fact]
    public void Jobs_arent_cut_on_a_narrow_page()
    {
        var w = Words(CrewPlan.Build(Crews.Club(), new(), Crew.Tab.Overview, CrewPlan.MinW, 960)).ToList(); Assert.Contains("Head of Sports Science", w); Assert.DoesNotContain(w, s => s.EndsWith("…") || s.EndsWith("...")); Assert.Contains(w, s => s.StartsWith("Assistant, ") && s.EndsWith(" more"));
    }

    // After 0.57.0 (owner): "Some cut off attribute names. Could be cleaner I think."
    [Theory]
    [InlineData(1980, 960)]
    [InlineData(2087, 851)]
    public void Nothing_is_cut_on_all_staff(float w, float h)
    {
        foreach (var (name, page) in Crews.Pages(w, h).Where(p => p.Item1.StartsWith("crew-6")))
        {
            var words = Words(page).ToList(); Assert.Contains("Working With Youngsters", words); Assert.Contains("Judging Player Potential", words); Assert.DoesNotContain(words, s => s.Contains('\u2026'));
            var list = Every(page).Single(b => b.Scrolls && b.Rows > 0); Assert.True(list.Whole); Assert.Equal(0, Math.Abs(list.H / list.RowH - Math.Round(list.H / list.RowH)), 2); Assert.Equal(0, Math.Abs(list.To / list.RowH - Math.Round(list.To / list.RowH)), 2);
            Assert.Equal(1, Every(page).Count(b => b.Do == "sort:fit")); Assert.Contains("Suits job", words); for (int i = 0; i < list.Rows; i++) Assert.DoesNotContain(Words(list.Row(i)), s => s.Contains('\u2026'));
        }
    }

    [Fact]
    public void Longer_names_of_attributes_are_smaller_and_not_cut()
    {
        var f = Crews.Club(); var about = new StaffFacts { Own = new() { new ManagerPlan.Attr { Name = "Arbeit mit Nachwuchsspielern", Text = "12", Value = 12 } } }; Assert.Contains("Arbeit mit Nachwuchsspielern", Words(Page(f, Crew.Tab.All, new CrewLook { About = about, Man = f.Depts[0].Jobs[2].Now[0].Key })));
    }

    [Fact]
    public void A_list_comes_to_rest_at_a_row_the_way_it_was_going()
    {
        var r = new RowRest(); float now = 0, at = 0; Assert.Null(r.Look(now, 0.016f, at, 28, 280, false)); at = 40; Assert.Null(r.Look(now += 0.016f, 0.016f, at, 28, 280, false));
        for (int i = 0; i < 60; i++) { float was = at; if (r.Look(now += 0.016f, 0.016f, at, 28, 280, false) is { } to) at = to; Assert.True(at >= was); } Assert.Equal(56f, at, 0.01f); Assert.Null(r.Look(now + 1, 0.016f, at, 28, 280, false));
        at = 50; r.Look(now, 0.016f, at, 28, 280, false); Assert.Null(r.Look(now += 1, 0.016f, at, 28, 280, true)); for (int i = 0; i < 60; i++) if (r.Look(now += 0.016f, 0.016f, at, 28, 280, false) is { } to) at = to; Assert.Equal(28f, at, 0.01f);
        Assert.Equal(280, RowRest.To(279.8f, 28, 280, true)); Assert.Equal(700f / 25, RowRest.High(700, 28)); Assert.Equal(710f / 25, RowRest.High(710, 28));
    }

    // The run of 0.58.2: "Performance Anal..." under Open places, "Continental B Lice..." in the pop-up
    [Theory]
    [InlineData(1980, 960)]
    [InlineData(2087, 851)]
    public void Open_places_say_the_whole_job(float w, float h)
    {
        var f = Crews.Club(); foreach (var (d, j) in new[] { (0, "Performance Analyst"), (0, "Head of Youth Development"), (0, "Coaches"), (1, "Technical Director"), (1, "Scout"), (2, "Head of Sports Science") }) { var job = f.Depts[d].Jobs.First(q => q.Title == j); job.Limit = job.Count + 1; }
        var tile = Every(CrewPlan.Build(f, new(), Crew.Tab.Overview, w, h)).Single(b => b.Key == "places"); var words = Words(tile).ToList(); Assert.DoesNotContain(words, s => s.Contains('\u2026')); Assert.Contains("Performance Analyst", words); Assert.Contains("Technical Director", words); Assert.Contains("Head of Youth", words); Assert.Contains("Development", words);
        // the strip over it: as many as there is room for, and the others counted; nothing reaches the buttons
        foreach (var d in f.Depts) foreach (var job in d.Jobs) job.Limit = job.Count + 3;
        var strip = Every(CrewPlan.Build(f, new(), Crew.Tab.Overview, w, h)).Single(b => b.Key == "facts"); Assert.DoesNotContain(Words(strip), s => s.Contains('\u2026')); Assert.Contains(Words(strip), s => s.EndsWith(" more")); Assert.Contains("No concerns in any department", Words(strip));
    }

    [Theory]
    [InlineData("Continental B Licence")]
    [InlineData("Continental Pro Licence")]
    public void The_pop_up_says_the_whole_licence(string badge)
    {
        var said = Words(StaffCardPlan.Card(new StaffFacts { Own = new() { new ManagerPlan.Attr { Name = "Attacking", Text = "12", Value = 12 } }, Badge = badge })).ToList(); Assert.Contains(badge, said);
    }

    [Fact]
    public void Before_fm_has_said_which_department_it_is_none_of_its_buttons_stand_there()
    {
        var f = Crews.Club(); foreach (var d in f.Depts) d.Tag = null; Assert.DoesNotContain(Every(Page(f, Crew.Tab.Overview)), b => b.Act != null);
    }

    [Fact]
    public void A_pressed_job_lists_its_people_and_the_league_gives_way()
    {
        var f = Crews.Club(); var l = new CrewLook { Group = CrewRule.Key(f.Depts[1], f.Depts[1].Jobs[3]) }; var p = Page(f, Crew.Tab.Overview, l); Assert.Contains(p.Kids, k => k.Key == "group"); Assert.DoesNotContain(p.Kids, k => k.Key == "league"); Assert.Equal(17, Every(p).First(b => b.Rows > 0).Rows);
    }

    [Fact]
    public void All_ticked_ones_are_given_to_fms_menu()
    {
        var f = Crews.Club(); var l = new CrewLook(); l.Ticked.UnionWith(f.Depts[0].Men.Skip(2).Take(3).Select(m => m.Key)); var act = Every(Page(f, Crew.Tab.Coaching, l)).Single(b => b.Act is { Id: 0, Own: "" }).Act; Assert.Equal(2, act.More.Length); Assert.DoesNotContain(Every(Page(f, Crew.Tab.Coaching)), b => b.Act is { Id: 0, Own: "" });
    }

    [Fact]
    public void Whatever_can_be_pressed_is_listened_to()
    {
        string page = System.IO.File.ReadAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "Outlier", "CrewPages.cs")); var acts = new HashSet<string>();
        foreach (var (_, p) in Crews.Pages()) foreach (var b in Every(p)) { if (b.Do != null) acts.Add(b.Do); if (b.Row != null) for (int i = 0; i < b.Rows; i++) foreach (var q in Every(b.Row(i))) if (q.Do != null) acts.Add(q.Do); }
        foreach (string a in acts) { string verb = a.Split(':')[0]; Assert.Contains($"case \"{verb}\"", page); if (verb == "go") Assert.Contains($"case \"{a.Substring(3)}\"", page); }
        foreach (string v in new[] { "go", "tab", "menu", "group", "view", "filter", "sort", "seg", "area", "man", "tick" }) Assert.Contains(acts, a => a.StartsWith(v + ":"));
    }

    [Fact]
    public void Each_list_keeps_its_name_whatever_is_in_it()
    {
        var was = new Dictionary<string, string>(); void See(CrewFacts f, CrewLook l, Crew.Tab t) { foreach (var b in Every(Page(f, t, l)).Where(b => b.Scrolls && b.Rows > 0)) { if (was.TryGetValue(t.ToString(), out var s)) Assert.Equal(s, b.Sig); was[t.ToString()] = b.Sig; } }
        foreach (Crew.Tab t in new[] { Crew.Tab.Coaching, Crew.Tab.Recruitment, Crew.Tab.Medical, Crew.Tab.All }) { See(Crews.Club(), new(), t); See(Crews.Club(more: 30), new() { Sort = "name" }, t); See(Crews.Club(false), new() { Job = "Scout" }, t); } Assert.Equal(4, was.Values.Distinct().Count());
    }
}
