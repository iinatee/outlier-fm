using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using Xunit;
using Given = Outlier.PageKeepRule.Given;
using Is = Outlier.PageKeepRule.Is;

namespace Outlier.Tests;

public class PageKeepRuleTests
{
    private static string Here([CallerFilePath] string at = "") => Path.GetDirectoryName(at)!;
    private static string Source(string file) => File.ReadAllText(Path.Combine(Here(), "..", "Outlier", file));

    // ---- which pages ----

    [Fact]
    public void Each_page_is_one_FM_has_and_its_row_opens_it()
    {
        var table = PageTable.Read(new StringReader(Source("data/pages.txt")));
        Assert.All(PageKeepRule.Pages, p => { Assert.True(table.ContainsKey(p.Uid), p.Name); Assert.Equal(p.Row, PagePictureRule.RowOf(p.Name)); Assert.Same(p, PageKeepRule.Of(p.Uid, true)); });
        Assert.Null(PageKeepRule.Of(989379584, true));       // Home: HomeTurn's
        Assert.Null(PageKeepRule.Of(0, true));
    }

    // To 0.53.0 no two were in one layer. One that comes back then takes the place of another that is to stay: that one must not go on being taken for one on its way out
    [Fact]
    public void Several_in_one_layer_and_each_row_and_number_once()
    {
        Assert.Contains(PageKeepRule.Pages.GroupBy(p => p.Layer), g => g.Count() > 1);
        Assert.All(PageKeepRule.Pages, p => Assert.Contains(p.Layer, new[] { "MenuBody", "ReportBody" }));
        Assert.Equal(PageKeepRule.Pages.Length, PageKeepRule.Pages.Select(p => p.Row).Distinct().Count());
        Assert.Equal(PageKeepRule.Pages.Length, PageKeepRule.Pages.Select(p => p.Uid).Distinct().Count());
        string source = Source("PageKeep.cs");
        foreach (string method in new[] { "private static bool Stays(Panel p)", "private static void Comes(One k" })
        {
            int at = source.IndexOf(method, StringComparison.Ordinal), to = source.IndexOf("\n    }\n", at, StringComparison.Ordinal);
            Assert.True(at > 0 && source[at..to].Contains("Gone.RemoveAll("), method);
        }
    }

    [Theory]
    [InlineData("SquadButton")]
    [InlineData("ClubTacticsButton")]
    [InlineData("OlrNewsButton")]            // after 0.53.0: the next slowest of the list, once the first two were seen to be kept and right
    [InlineData("OlrPlayersButton")]
    public void These_are_kept(string row) => Assert.Contains(PageKeepRule.Pages, p => p.Row == row);

    // ---- on trial ----

    // What came after 0.53.0's run has not been seen in FM. Without [Views] MorePagesKept, which starts off, nothing is other than it was in that run
    [Fact]
    public void Without_the_trial_all_is_as_it_was_seen_to_work()
    {
        Assert.Equal(new[] { "TeamSquadReport", "TacticalPlannerTool" }, PageKeepRule.Kept(false).Select(p => p.Name));
        Assert.Equal(PageKeepRule.Pages, PageKeepRule.Kept(true));
        Assert.All(PageKeepRule.Pages, p => Assert.Equal(!p.New, PageKeepRule.Of(p.Uid, false) != null));
        foreach (uint id in new uint[] { 0x526D434F, 0x55634969, 0x4D366264 }) Assert.True(PageKeepRule.Changes(id, false), $"{id:X8}");
        foreach (uint id in new uint[] { 0x6B3E1644, 0x4B, 0x19 }) Assert.False(PageKeepRule.Changes(id, false), $"{id:X8}");
        Assert.False(PageKeepRule.Nothing("report.ReportSelectedPosition", false));
        Assert.True(PageKeepRule.Nothing("continue.IdleTime", false));
        Assert.True(PageKeepRule.MayGo(false, true, 0f, 0.1f));           // the mouse may be on its way
        Assert.False(PageKeepRule.MayGo(false, false, 9f, 4f));
        Assert.True(PageKeepRule.MayGo(false, false, 0f, 4.1f));
    }

    [Fact]
    public void The_trial_starts_off_and_what_is_new_asks_for_it()
    {
        string line = Assert.Single(Source("Settings.cs").Split('\n'), l => l.StartsWith("        new(\"MorePagesKept\""));
        Assert.Contains("{ Starts = false }", line);
        Assert.Contains("cfg.Bind(\"Views\", v.Key, v.Starts, v.Desc)", Source("Settings.cs"));
        // nothing else does but the other trials (PageAheadRuleTests)
        Assert.Equal(new[] { "MorePagesKept", "PagesAhead" }, Source("Settings.cs").Split('\n').Where(l => l.Contains("Starts = false")).Select(l => l.Split('"')[1]));
        string keep = Source("PageKeep.cs"); int at = keep.IndexOf("internal static void DayGoes()", StringComparison.Ordinal);
        Assert.StartsWith("if (!_more) return;", keep[(keep.IndexOf('{', at) + 1)..].TrimStart());
        Assert.All(keep.Split('\n').Where(l => l.Contains("ContinueCard.Comes") || l.Contains("Twice(l.K.P)")), l => Assert.Contains("_more &&", l));
    }

    // ---- what it is about ----

    private static readonly Given[] Tactics = { new("team", false, "24:527"), new("boolean", false, "b1"), new("tactic", true, "team.Tactic"), new("speakto", true, "game.SpeakTo") };

    [Fact]
    public void The_same_page_has_the_same_words_whatever_order_FM_gives_them_in()
    {
        string said = PageKeepRule.Asked(195478016, Tactics);
        Assert.Equal("195478016 boolean=b1 speakto~game.SpeakTo tactic~team.Tactic team=24:527", said);
        Assert.Equal(said, PageKeepRule.Asked(195478016, Tactics.Reverse().Select(g => g with { Name = g.Name.ToUpperInvariant() }).ToArray()));
    }

    [Fact]
    public void Another_club_another_way_or_one_thing_more_is_another_page()
    {
        var all = new[]
        {
            PageKeepRule.Asked(195478016, Tactics), PageKeepRule.Asked(1381513472, Tactics), PageKeepRule.Asked(195478016, Tactics.Skip(1).ToArray()),
            PageKeepRule.Asked(195478016, Tactics.Select(g => g.Name == "team" ? g with { What = "24:528" } : g).ToArray()),
            PageKeepRule.Asked(195478016, Tactics.Select(g => g.Name == "tactic" ? g with { What = "team.Other" } : g).ToArray()),
            PageKeepRule.Asked(195478016, Tactics.Select(g => g.Name == "tactic" ? g with { Other = false } : g).ToArray()),
        };
        Assert.Equal(all.Length, all.Distinct().Count());
        Assert.DoesNotContain(null, all);
    }

    [Fact]
    public void What_cannot_be_told_is_not_kept()
    {
        Assert.Null(PageKeepRule.Asked(195478016, new Given[] { new("team", false, "24:527"), new("tactic", false, null) }));
        Assert.Null(PageKeepRule.Asked(195478016, new Given[] { new("", false, "24:527") }));
        Assert.Null(PageKeepRule.Asked(0, Tactics));
        Assert.Null(PageKeepRule.Asked(195478016, null));
        Assert.Equal("1381513472", PageKeepRule.Asked(1381513472, Array.Empty<Given>()));       // given nothing at all: that can be told
    }

    [Fact]
    public void The_page_is_still_about_its_club()
    {
        string Now(string n) => n == "team" ? "24:527" : n == "boolean" ? "b0" : "";
        Assert.True(PageKeepRule.Still(Tactics, Now));                                      // a view that was switched is no other page
        Assert.False(PageKeepRule.Still(Tactics, n => n == "team" ? "24:528" : ""));        // the arrows beside the name
        Assert.False(PageKeepRule.Still(Tactics, n => n == "team" ? null : ""));            // it can't be told
        Assert.True(PageKeepRule.Still(Tactics, _ => ""));                                  // the page keeps it under no such name
    }

    // ---- what the game is told ----

    [Fact]
    public void Whatever_is_not_known_to_change_nothing_changes_something()
    {
        foreach (uint id in new uint[] { 0, 1, 0x33586F70, 0x547776B8, uint.MaxValue }) Assert.True(PageKeepRule.Changes(id, true), $"{id:X8}");
        foreach (uint id in new uint[] { 0x6B3E1644, 0x4B, 0x8A, 0x62644C73 }) Assert.False(PageKeepRule.Changes(id, true), $"{id:X8}");
    }

    // On 0.53: the first visit to Premier League let Squad go. FM notes that a page it wanted seen has been seen
    [Theory]
    [InlineData(0x526D434Fu)]        // RemoveCompetitionOverviewForcedScreen
    [InlineData(0x55634969u)]        // RemoveNewsAggregatorForcedScreen
    [InlineData(0x526D5472u)]        // RemoveTrainingForcedScreen
    [InlineData(0x4D366264u)]        // RemoveFixturesForcedScreen
    public void That_a_page_was_seen_changes_nothing(uint id) => Assert.False(PageKeepRule.Changes(id, true));

    // On 0.52: FM's own clock of how long nobody has touched anything, written once a second, was taken for a change, and each page was let go within that second
    [Theory]
    [InlineData("continue.IdleTime", true)]
    [InlineData("continue.IdleTimeCountdown", true)]
    [InlineData("continue.idletimetimeout", false)]
    [InlineData("gameworldsubtabsandbookmarks.request12.game.records", true)]
    [InlineData("game.records", true)]
    [InlineData("a.b.Action", true)]
    [InlineData("records", true)]
    [InlineData("SquadPlanner.SelectedPositionMask", true)]   // on 0.57: which position the Squad Planner looks at, written as it opens. Player Database went for it, twice
    [InlineData("report.ReportSelectedPosition", true)]        // on 0.53: which position of a player is looked at in the coach's report, as the player's page opens
    [InlineData("report.SelectedPosition", false)]
    [InlineData("person.transferstatus", false)]
    [InlineData("records.name", false)]
    [InlineData("game.myrecords", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void A_clock_and_what_belongs_to_a_question_are_no_change(string path, bool nothing) => Assert.Equal(nothing, PageKeepRule.Nothing(path, true));

    [Theory]
    [InlineData("a.b.game.records", "game.records")]
    [InlineData("game.records", "game.records")]
    [InlineData("records", "records")]
    [InlineData("", "")]
    [InlineData(null, "")]
    public void A_value_is_named_by_whose_it_is_and_what(string path, string want) => Assert.Equal(want, PageKeepRule.Short(path));

    // presses: how many before FM is asked for the page, and after it; beats and seconds from there to what is heard
    private static bool Counts(int before, int after, int beats = 5, float since = 0.2f, bool told = false, bool way = true, string what = "report.reportselectedposition")
    {
        var e = new PageKeepRule.Ear();
        for (int i = 0; i < before; i++) e.Press();
        e.Asked(100, 50f, way);
        for (int i = 0; i < after; i++) e.Press();
        return e.Counts(what, told, 100 + beats, 50f + since);
    }

    [Fact]
    public void What_a_page_says_by_itself_as_it_opens_is_no_change()
    {
        Assert.False(Counts(1, 0)); Assert.False(Counts(0, 0)); Assert.False(Counts(1, 0, way: false));
        Assert.False(Counts(1, 0, told: true));
        Assert.False(Counts(1, 0, what: ""));
    }

    [Fact]
    public void What_follows_a_press_that_led_to_no_page_is_one()
    {
        Assert.True(Counts(1, 1));                         // pressed on the page that came
        Assert.True(Counts(2, 0));                         // something was pressed on the page before, too: it may be told only now
        Assert.True(Counts(1, 0, beats: 0));               // in the moment of the ask: whatever asks for the page may have told it
        Assert.True(Counts(1, 0, since: 3.5f));            // the page has long been open
        Assert.True(Counts(1, 0, told: true, way: false)); // a button that sends something and opens a page
        Assert.True(new PageKeepRule.Ear().Counts("a.b", false, 5, 1f));      // no page has ever been asked for
    }

    [Fact]
    public void What_a_page_has_said_by_itself_once_is_known_for_its_own()
    {
        var e = new PageKeepRule.Ear();
        e.Press(); e.Asked(10, 1f, true); Assert.False(e.Counts("a.b", false, 12, 1.1f)); Assert.False(e.Counts("", false, 12, 1.1f));
        e.Press(); e.Press(); e.Press(); e.Asked(200, 20f, true);
        Assert.False(e.Counts("a.b", false, 205, 20.1f)); Assert.True(e.Counts("a.c", false, 205, 20.1f)); Assert.True(e.Counts("", false, 205, 20.1f));
        e.Press(); Assert.True(e.Counts("a.b", false, 206, 20.2f));           // but not when it follows a press
    }

    [Fact]
    public void Asking_again_does_not_forget_what_was_pressed()
    {
        var e = new PageKeepRule.Ear();
        e.Press(); e.Press(); e.Asked(10, 1f, true); e.Asked(11, 1.01f, true); e.Asked(12, 1.02f, true);
        Assert.True(e.Counts("a.b", false, 15, 1.1f));
        e.Press(); e.Asked(20, 2f, true); e.Asked(21, 2.01f, true);
        Assert.False(e.Counts("a.b", false, 25, 2.1f));
    }

    [Fact]
    public void Everything_that_ends_it_by_itself_does()
    {
        var calm = new PageKeepRule.State(false, false, true, false, false, true);
        Assert.Null(PageKeepRule.Ends(calm));
        var ends = new[] { calm with { Quits = true }, calm with { Match = true }, calm with { Career = false }, calm with { Goes = true }, calm with { Loads = true }, calm with { Room = false } }.Select(s => PageKeepRule.Ends(s)).ToArray();
        Assert.DoesNotContain(null, ends);
        Assert.Equal(ends.Length, ends.Distinct().Count());
    }

    // ---- may it stay, may it come back ----

    [Fact]
    public void A_page_stays_only_if_everything_is_right()
    {
        var good = new PageKeepRule.Left(true, true, true, false, true, true);
        Assert.Null(PageKeepRule.Not(good));
        var not = new[] { good with { Whole = false }, good with { Same = false }, good with { Another = false }, good with { Twice = true }, good with { Seen = false }, good with { Layer = false } }.Select(l => PageKeepRule.Not(l)).ToArray();
        Assert.DoesNotContain(null, not);
        Assert.Equal(not.Length, not.Distinct().Count());
    }

    [Fact]
    public void And_comes_back_only_if_everything_is_right()
    {
        var good = new PageKeepRule.Asks(true, true, true, false, false, false);
        Assert.Null(PageKeepRule.Not(good));
        var not = new[] { good with { Straight = false }, good with { Plain = false }, good with { Same = false }, good with { Open = true }, good with { Over = true }, good with { Holds = true } }.Select(a => PageKeepRule.Not(a)).ToArray();
        Assert.DoesNotContain(null, not);
        Assert.Equal(not.Length, not.Distinct().Count());
    }

    // On 0.54.0 a press conference opened with three pages on their way out: it takes the list on the left off the screen, and all three went in one frame of 73 ms
    [Fact]
    public void Only_the_room_is_no_reason_to_hurry()
    {
        var calm = new PageKeepRule.State(false, false, true, false, false, true);
        Assert.False(PageKeepRule.Hurries(true, calm)); Assert.False(PageKeepRule.Hurries(false, calm));
        Assert.False(PageKeepRule.Hurries(true, calm with { Room = false })); Assert.True(PageKeepRule.Hurries(false, calm with { Room = false }));      // without the trial as in 0.53.0
        Assert.NotNull(PageKeepRule.Ends(calm with { Room = false }));                 // but none may stay, or come back
        foreach (var s in new[] { calm with { Quits = true }, calm with { Match = true }, calm with { Career = false }, calm with { Loads = true } })
            foreach (bool more in new[] { true, false }) Assert.True(PageKeepRule.Hurries(more, s with { Room = false }) && PageKeepRule.Hurries(more, s));
    }

    // On 0.57.0 a Continue with two pages standing had FM's answer 221 ms after the press, without them 129: they were taken apart first, 54 and 34 ms
    [Fact]
    public void A_Continue_waits_for_none_and_then_they_go_a_step_a_frame()
    {
        var goes = new PageKeepRule.State(false, false, true, true, false, true);
        Assert.False(PageKeepRule.Hurries(true, goes)); Assert.True(PageKeepRule.Steps(true, goes)); Assert.NotNull(PageKeepRule.Ends(goes));      // and none comes back
        Assert.True(PageKeepRule.Hurries(false, goes)); Assert.False(PageKeepRule.Steps(false, goes));      // without the trial as in 0.53.0
        Assert.True(PageKeepRule.Hurries(true, goes with { Loads = true })); Assert.False(PageKeepRule.Steps(true, goes with { Goes = false }));
        string run = Source("ContinueRun.cs"); int press = run.IndexOf("                HandOn();\n", StringComparison.Ordinal);
        Assert.True(press > 0 && run.IndexOf("PageKeep.DayGoes()", StringComparison.Ordinal) > press);
    }

    // On 0.59.1 FM worked 402 ms on a press, and Tactics was taken apart in the same frame: 112 ms more, and the longest frame was 606
    [Fact]
    public void None_goes_in_the_frame_in_which_FM_had_the_press()
    {
        for (int beats = 0; beats < PageKeepRule.Settled; beats++) foreach (float last in new[] { 0.004f, 0.6f }) Assert.False(PageKeepRule.Eases(beats, last));      // the frame before the press was a short one
        Assert.True(PageKeepRule.Eases(PageKeepRule.Settled, 0.008f));
        Assert.False(PageKeepRule.Eases(PageKeepRule.Settled, 0.112f));            // FM is still at it, or the page before this one was just taken apart
        Assert.True(PageKeepRule.Eases(PageKeepRule.Patience, 0.112f));            // but not for ever
        Assert.True(PageKeepRule.Eases(PageKeepRule.Settled, 1f / 60f)); Assert.False(PageKeepRule.Eases(PageKeepRule.Settled, 1f / 30f));
        // FM's card stays for three seconds at least: two pages of three steps each are long gone by then, at 30 a second too
        Assert.True((PageKeepRule.Patience + 6) / 30f < 3f);
        string keep = Source("PageKeep.cs"); int had = keep.IndexOf("_hadAt = Beat.Count;", StringComparison.Ordinal), go = keep.IndexOf("Drop(\"the game goes on\", true)", StringComparison.Ordinal);
        Assert.True(had > keep.IndexOf("internal static void DayGoes()", StringComparison.Ordinal) && had < go);
        string tick = Assert.Single(keep.Split('\n'), l => l.Contains("PageKeepRule.Steps(_more, State())"));
        Assert.Contains("if (PageKeepRule.Eases(Beat.Count - _hadAt, Time.unscaledDeltaTime)) Step(Going[0]);", tick);
        // and the press goes in the beat in which it is noted
        string probe = Source("Probe.cs"); Assert.True(probe.IndexOf("Run(\"continue\", PContinue, t)", StringComparison.Ordinal) < probe.IndexOf("Run(\"pagekeep\", PPageKeep, t)", StringComparison.Ordinal));
    }

    // FM's long frame, then FM's short ones: each page has a frame of its own, and the one after it is a short one again
    [Theory]
    [InlineData(112, 33)] [InlineData(26, 35)] [InlineData(56, 31)]
    public void Each_page_has_a_frame_of_its_own_after_FMs(int first, int second)
    {
        var frames = new List<double>(); int[] costs = { first, 1, 1, second, 1, 1 }; int at = 0; float last = 0.008f;
        for (int beat = 0; beat < 60; beat++)
        {
            double ms = beat == 0 ? 490 : beat == 1 ? 38 : 8;
            if (at < costs.Length && PageKeepRule.Eases(beat, last)) ms += costs[at++];
            frames.Add(ms); last = (float)(ms / 1000);
        }
        Assert.Equal(costs.Length, at);
        Assert.Equal(490, frames.Max());
        Assert.Equal(new[] { first + 8.0, second + 8.0 }.OrderBy(x => x), frames.Skip(2).Where(x => x > 20).OrderBy(x => x));
    }

    // On 0.54.0 News was never kept: Squad came back in its place and News was put out of sight for that, so that FM's own "is it to be seen", which looks at where a page stands, said no
    [Fact]
    public void How_a_page_was_is_noted_before_it_is_put_out_of_sight()
    {
        string source = Source("PageKeep.cs"); int at = source.IndexOf("private static void Comes(One k", StringComparison.Ordinal), to = source.IndexOf("\n    }\n", at, StringComparison.Ordinal);
        string comes = source[at..to]; int noted = comes.IndexOf("q.IsVisible", StringComparison.Ordinal);
        Assert.True(noted > 0 && noted < comes.IndexOf("Fade.Cancel(q)", StringComparison.Ordinal) && noted < comes.IndexOf("Aside(q)", StringComparison.Ordinal));
        at = source.IndexOf("private static bool Stays(Panel p)", StringComparison.Ordinal); to = source.IndexOf("\n    }\n", at, StringComparison.Ordinal);
        Assert.Contains("gave < 0 ? p.IsVisible : Gone[gave].Seen", source[at..to]);
    }

    // ---- is it there ----

    [Fact]
    public void It_is_looked_at_until_it_is_right_and_not_for_ever()
    {
        Assert.Equal(Is.Waits, PageKeepRule.Look(0f, true));             // the frame it comes in says nothing yet
        Assert.Equal(Is.Right, PageKeepRule.Look(PageKeepRule.Sure, true));
        Assert.Equal(Is.Waits, PageKeepRule.Look(PageKeepRule.Longest - 0.01f, false));
        Assert.Equal(Is.Wrong, PageKeepRule.Look(PageKeepRule.Longest, false));
        Assert.Equal(Is.Right, PageKeepRule.Look(PageKeepRule.Longest, true));      // after a stop of FM's of two seconds
    }

    // ---- when it is taken apart ----

    // On 0.53: 30 to 48 ms in one frame, 0.1 to 0.2 s after whatever had just been pressed
    [Theory]
    [InlineData(true, 0.4f, 1f, true)]
    [InlineData(true, 0.1f, 1f, false)]           // the mouse is on its way: it would be seen to stop
    [InlineData(true, 0f, 19f, false)]
    [InlineData(false, 5f, 1f, false)]            // something moves on the screen
    [InlineData(false, 0f, 21f, true)]            // but not for ever
    public void One_goes_while_nothing_moves_and_nobody_does(bool calm, float still, float since, bool goes) => Assert.Equal(goes, PageKeepRule.MayGo(true, calm, still, since));
}
