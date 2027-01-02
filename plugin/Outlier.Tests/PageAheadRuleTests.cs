using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using Xunit;

namespace Outlier.Tests;

public class PageAheadRuleTests
{
    private const string Squad = "TeamSquadReport";
    private static string Here([CallerFilePath] string at = "") => Path.GetDirectoryName(at)!;
    private static string Source(string file) => File.ReadAllText(Path.Combine(Here(), "..", "Outlier", file));

    // ---- when ----

    [Theory]
    [InlineData(true, 1f, 2f, 3f, true)]
    [InlineData(false, 9f, 9f, 9f, false)]           // something moves
    [InlineData(true, 0.9f, 9f, 9f, false)]          // the mouse was just moved
    [InlineData(true, 9f, 1.9f, 9f, false)]          // a page was just opened
    [InlineData(true, 9f, 9f, 2.9f, false)]          // the game has just stopped: Home reads
    public void Only_while_somebody_reads(bool calm, float still, float asked, float stands, bool may) => Assert.Equal(may, PageAheadRule.Quiet(calm, still, asked, stands));

    // ---- which ----

    [Fact]
    public void A_page_nobody_has_opened_is_not_made()
    {
        var r = new PageAheadRule();
        Assert.False(r.Wants(Squad, 0, 100f));
        r.Visited(Squad, 0);
        Assert.True(r.Wants(Squad, 0, 100f));
        Assert.False(r.Wants("TacticalPlannerTool", 0, 100f));
    }

    [Fact]
    public void One_that_was_not_opened_for_ten_days_is_not_made_any_more()
    {
        var r = new PageAheadRule();
        r.Visited(Squad, 5);
        Assert.True(r.Wants(Squad, 15, 100f));
        Assert.False(r.Wants(Squad, 16, 100f));
        r.Visited(Squad, 16);
        Assert.True(r.Wants(Squad, 16, 100f));
    }

    // ---- how often ----

    [Fact]
    public void Three_times_a_day_at_most_and_after_a_change_not_at_once()
    {
        var r = new PageAheadRule(); float now = 100f;
        r.Visited(Squad, 1);
        for (int i = 0; i < PageAheadRule.ADay; i++)
        {
            Assert.True(r.Wants(Squad, 1, now));
            r.Begins(Squad, 1); r.Went(Squad, now += 5f, itself: false, day: false);
            Assert.False(r.Wants(Squad, 1, now + PageAheadRule.Again - 1f));
            now += PageAheadRule.Again;
        }
        Assert.False(r.Wants(Squad, 1, now));
        Assert.True(r.Wants(Squad, 2, now));
    }

    [Fact]
    public void A_continue_is_no_reason_to_wait()
    {
        var r = new PageAheadRule();
        r.Visited(Squad, 1); r.Begins(Squad, 1); r.Went(Squad, 100f, itself: false, day: true);
        Assert.True(r.Wants(Squad, 2, 101f));
    }

    // It would be made and thrown away for the whole session
    [Fact]
    public void One_that_lets_itself_go_is_given_up_after_twice()
    {
        var r = new PageAheadRule();
        r.Visited(Squad, 1);
        r.Begins(Squad, 1); r.Went(Squad, 100f, itself: true, day: false);
        Assert.False(r.Given(Squad)); Assert.True(r.Wants(Squad, 2, 200f));
        r.Begins(Squad, 2); r.Went(Squad, 200f, itself: true, day: false);
        Assert.True(r.Given(Squad)); Assert.False(r.Wants(Squad, 3, 900f));
    }

    // ---- what the game hears while one is made ----

    // Nothing has been pressed for a second and more: what is heard in those frames the page says itself, and no kept page has to go for it. With the next press that is over
    [Fact]
    public void What_it_says_as_it_is_made_is_its_own()
    {
        var ear = new PageKeepRule.Ear();
        ear.Asked(10, 1f, true); ear.Press(); ear.Press(); ear.Press();
        ear.Alone(500, 60f);
        Assert.False(ear.Pressed);
        Assert.False(ear.Counts("SquadPlanner.SelectedPositionMask", false, 500, 60f));
        Assert.False(ear.Counts("5A000001", true, 510, 60.2f));
        ear.Press();
        Assert.True(ear.Pressed);
        Assert.True(ear.Counts("SquadPlanner.SelectedPositionMask", false, 520, 60.4f));
    }
    [Fact]
    public void And_later_than_that_it_counts()
    {
        var ear = new PageKeepRule.Ear();
        ear.Alone(500, 60f);
        Assert.True(ear.Counts("5A000001", true, 900, 60f + PageKeepRule.Ear.Settles + 0.1f));
    }

    // ---- what it may not do ----

    [Fact]
    public void Squad_and_Tactics_only()
        => Assert.Equal(new[] { "TeamSquadReport", "TacticalPlannerTool" }, PageKeepRule.Pages.Where(p => p.Ahead).Select(p => p.Name));

    // Nothing in FM has been seen of it: whoever installs the version gets none of it unasked
    [Fact]
    public void It_is_on_trial()
    {
        string line = Assert.Single(Source("Settings.cs").Split('\n'), l => l.StartsWith("        new(\"PagesAhead\"", StringComparison.Ordinal));
        Assert.Contains("Starts = false", line);
    }

    // Off, every part that was changed for it does what it did before
    [Fact]
    public void Off_nothing_is_planned_and_nothing_is_made()
    {
        string s = Source("PageAhead.cs");
        Assert.Contains("if (!_ahead || !own.Page.Ahead) return;", s);
        Assert.Contains("if (_ahead) try { Ahead(now); }", Source("PageKeep.cs"));
        Assert.Single(s.Split('\n'), l => l.Contains("_making = new Making"));
    }

    // Pressed while one is being made: the page that was asked for doesn't share its frames with it
    [Fact]
    public void Another_page_that_is_asked_for_goes_first()
    {
        string pace = Source("RowPace.cs"); int tick = pace.IndexOf("internal static void Tick(float now)", StringComparison.Ordinal), waits = pace.IndexOf("if (PageKeep.Waits(w.Page))", StringComparison.Ordinal), frees = pace.IndexOf("w.Free = true;", StringComparison.Ordinal);
        Assert.True(tick > 0 && tick < waits && waits < frees);
        Assert.Contains("m.K.At == page && Fade.HoldsPage", Source("PageAhead.cs"));
    }

    // FM's loader calls whoever waits for a file, and there is nobody: the file is there already, as one hold on it is taken while the page is open
    [Fact]
    public void FM_s_description_of_the_page_is_held_before_it_is_asked_for()
    {
        string s = Source("PageAhead.cs"); int planned = s.IndexOf("private static void Planned(", StringComparison.Ordinal), known = s.IndexOf("Known[name] = plan", StringComparison.Ordinal), held = s.IndexOf("Holding[name] = Loads(", StringComparison.Ordinal);
        Assert.True(planned > 0 && planned < held && held < known);
        Assert.Contains("PanelID is not { } id || id.ID != own.Page.Uid", s[planned..held]);
    }

    // What FM hears of a page that opens, it hears as the page is shown, and not before: the history, the bar and the navigation would go to a page nobody opened
    [Fact]
    public void FM_is_told_nothing_of_a_page_that_is_only_made_ready()
    {
        string s = Source("PageAhead.cs");
        foreach (string told in new[] { "m_onPanelOpening", "m_onPanelOpened", "m_onPanelReady", "OnPanelOpened", "OnBeforePanelIsAttached", "BlockAllInput(", "CloseInternal", ".Show(" }) Assert.DoesNotContain(told, s.Replace("UnblockAllInput(", ""));
    }

    // ---- before its row was ever pressed (run of 0.58.2, 2 Jan 2027: nothing was ready after the first Continue that followed a load) ----

    // Word for word what the log says the rows asked with ("stays standing (..)", 0.52.0 to 0.58.2): were it anything else, the page would be made and thrown away as the row is pressed
    [Theory]
    [InlineData("TeamSquadReport", "24:480", "1381513472 team=24:480")]
    [InlineData("TacticalPlannerTool", "24:480", "195478016 boolean=b1 speakto~human.team.Tactic.SpeakTo tactic~human.team.Tactic team=24:480")]
    public void A_row_asks_for_its_page_with_the_same_each_time(string page, string team, string logged)
    {
        var of = Assert.Single(PageKeepRule.Pages, p => p.Name == page); Assert.True(of.Ahead);
        Assert.Equal(logged, PageKeepRule.Asked(of.Uid, PageAheadRule.First(page, team)));
    }

    [Fact]
    public void Nothing_is_laid_down_where_it_is_not_known_what_to_ask()
    {
        foreach (string team in new[] { null, "", "3:648", "9:12" }) Assert.Null(PageAheadRule.First(Squad, team));
        foreach (var p in PageKeepRule.Pages) Assert.Equal(p.Ahead, PageAheadRule.First(p.Name, "24:480") != null);
    }

    // FM closes some time later if its loader is asked for a file that isn't there yet, in the form that doesn't ask whether there is anybody to call
    [Fact]
    public void A_file_that_is_not_there_yet_is_asked_for_in_the_form_that_needs_nobody()
    {
        string s = Source("PageAhead.cs"); string fetch = s[s.IndexOf("private static bool Fetch(", StringComparison.Ordinal)..]; fetch = fetch[..fetch.IndexOf("\n    }\n", StringComparison.Ordinal)];
        int asks = fetch.IndexOf("LoadAssetAsync<PanelID, Panel.TransitionCompleteCallback>(ref handle, c.From, null, null)", StringComparison.Ordinal), there = fetch.IndexOf("if (c.Info.PanelID is not { } id) return false;", StringComparison.Ordinal),
            holds = fetch.IndexOf("= Loads(c.From)", StringComparison.Ordinal), lets = fetch.IndexOf("Unregister(c.Info)", StringComparison.Ordinal);
        Assert.True(asks > 0 && asks < there && there < holds && holds < lets);
        Assert.Equal(3, System.Text.RegularExpressions.Regex.Matches(s, @"(?<!> )\bLoads\(").Count);      // once it is through, as a page is open, and for the page that is made
    }

    // FM's Tactics page begins on a new tactic where a club has none. And a fault here leaves the pages that are made after a visit alone
    [Fact]
    public void Only_for_a_club_with_a_tactic_and_by_itself()
    {
        string s = Source("PageAhead.cs"); string first = s[s.IndexOf("private static bool First(", StringComparison.Ordinal)..s.IndexOf("private static AssetReferenceT<PanelID> From(", StringComparison.Ordinal)];
        Assert.Contains("if (_has == false) { _tries = Tries;", first); Assert.Contains("if (!has || ours is not { } team", first); Assert.Contains("catch (Exception x) { _noFirst = true;", first); Assert.DoesNotContain("NotAhead(", first);
        Assert.Contains("!Restful(now) || First(now)) return;", s);
    }

    // Run of 0.58.3, 2 Jan 2027: asked by its path alone, FM never said whether there is a tactic. An ask for a team's tactic is only sent with "boolean" beside it, and one for its formation with
    // "inpossession" (PlaceOf's fourth). What FM leaves unanswered is asked anew, and nothing of it stays open with FM
    [Fact]
    public void The_tactic_is_asked_for_with_what_FM_needs_beside_it()
    {
        string s = Source("PageAhead.cs"), ask = s[s.IndexOf("private static void AskTactic(", StringComparison.Ordinal)..]; ask = ask[..ask.IndexOf("\n    }\n", StringComparison.Ordinal)];
        Assert.Contains("ClubAsk.PlaceOf(ClubOurs.Club, team, null, true, null, (\"boolean\", TypedValue.Create(true)))", ask); Assert.Contains("a.Ask(team, \"Tactic.HasTactic\",", ask); Assert.Contains("a.Pump(long.MaxValue);", ask);
        string first = s[s.IndexOf("private static bool First(", StringComparison.Ordinal)..]; Assert.Contains("if (!has && ours is { } us) AskTactic(us.Value);", first);
        Assert.Equal(5, System.Text.RegularExpressions.Regex.Matches(s, @"(?<!void )\bNoAsks\(\);").Count);      // before each new ask, both pages known, no tactic, given up, another save
    }

    // Run of 0.58.4, 2 Jan 2027: Squad and Tactics were made three times while a search was put together in FM's window, and thrown away with each condition
    [Fact]
    public void Nothing_is_begun_while_a_window_of_FM_s_is_open()
    {
        string s = Source("PageAhead.cs"), each = s[s.IndexOf("private static void Ahead(float now)", StringComparison.Ordinal)..]; int asks = each.IndexOf("if (PagePicture.Windows(Beneath.Root)) return;", StringComparison.Ordinal);
        Assert.InRange(asks, each.IndexOf("|| First(now)) return;", StringComparison.Ordinal), each.IndexOf("_making = new Making", StringComparison.Ordinal));
    }
}
