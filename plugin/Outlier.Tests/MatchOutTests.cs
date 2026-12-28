using System.Collections.Generic;
using System.Linq;
using Xunit;
using Do = Outlier.MatchLeave.Do;

namespace Outlier.Tests;

// Close over the pages that aren't the match's own (MatchOutPlan.cs)
public class MatchOutTests
{
    [Theory]
    [InlineData("PlayerContractCard")] [InlineData("PlayerReportFitnessCard")] [InlineData("CareerStatsCard")] [InlineData("PlayerReportDevelopmentProgressReportCard")] [InlineData("PlayerSite")]
    public void Every_page_a_link_opens_over_a_match_gets_a_way_out(string page)
    {
        Assert.True(MatchOutRule.Needs("ReportBody", page, true, false)); Assert.True(MatchOutRule.Needs("ReportBody", page, false, true));
        Assert.False(MatchOutRule.Needs("ReportBody", page, false, false));       // outside a match FM's bar is there
        Assert.False(MatchOutRule.Needs("CardBody", page, true, false));          // a card has its cross
    }

    [Theory]
    [InlineData("MatchTactics")] [InlineData("MatchSetPiecesTool")] [InlineData("MatchPenaltiesTool")] [InlineData("MatchOppositionInstructionsTool")] [InlineData("OnThePitchComparisonCard")] [InlineData("PostMatchNewsPanel")] [InlineData("TeamTalkPanel")] [InlineData("")] [InlineData(null)]
    public void The_matchs_own_pages_and_the_ones_around_it_get_none(string page) => Assert.False(MatchOutRule.Needs("ReportBody", page, true, true));

    [Fact]
    public void Messages_after_the_matchs_news_is_no_page_over_it()
    {
        Assert.True(MatchOutRule.GoesOn("PortalMessagesTool", false, true));
        foreach (string page in new[] { "ClubSite", "PlayerSite", "PastMatchTeamReport", "PlayerContractCard" }) Assert.False(MatchOutRule.GoesOn(page, false, true));      // they lead back to the news
        Assert.False(MatchOutRule.GoesOn("PortalMessagesTool", true, true)); Assert.False(MatchOutRule.GoesOn("PortalMessagesTool", false, false));      // in a match, and at the screens before it, there is no other way out
    }

    [Fact]
    public void It_leads_back_to_the_page_of_the_match_it_took_the_place_of()
    {
        Assert.Equal("MatchTactics", MatchOutRule.From(false, "", "MatchTactics", true, 0)); Assert.Equal("MatchTactics", MatchOutRule.From(false, "", "MatchTactics", false, 0.02f));
        Assert.Equal("", MatchOutRule.From(false, "", "MatchTactics", false, 40)); Assert.Equal("", MatchOutRule.From(false, "", "", false, 0));
        // from Contract on to Fitness: still to Tactics; opened from the match page itself: there
        Assert.Equal("MatchTactics", MatchOutRule.From(true, "MatchTactics", "MatchTactics", false, 9)); Assert.Equal("", MatchOutRule.From(true, "", "MatchTactics", false, 0.1f));
    }

    private static List<(Do What, float At)> Run(bool back, System.Func<float, bool> button, float till, float gone = 99)
    {
        var l = new MatchLeave(); l.Start(back, 0); var did = new List<(Do, float)>();
        for (float t = 0; t < till && t < gone; t += 1 / 60f) if (l.Look(button(t), t) is var d && d != Do.Nothing) did.Add((d, t)); return did;
    }

    [Fact]
    public void Back_to_Tactics_is_one_press_of_FMs_button_and_FM_closes_the_page_only_if_that_doesnt_take()
    {
        var did = Run(true, _ => true, 5, 0.3f); Assert.Equal(new[] { (Do.Button, 0f) }, did);
        did = Run(true, _ => true, 1.5f); Assert.Equal(new[] { Do.Button, Do.Close }, did.Select(d => d.What)); Assert.InRange(did[1].At, 0.78f, 0.85f);
        did = Run(true, _ => false, 1); Assert.Equal(new[] { Do.Close }, did.Select(d => d.What)); Assert.InRange(did[0].At, 0.08f, 0.15f);      // the button isn't there
    }

    [Fact]
    public void From_the_match_page_FM_closes_it_at_once_and_a_page_that_never_goes_is_said_and_left()
    {
        var did = Run(false, _ => true, 10); Assert.Equal(new[] { Do.Close, Do.Close, Do.Close, Do.Lost }, did.Select(d => d.What)); Assert.Equal(0, did[0].At);
        var l = new MatchLeave(); l.Start(false, 0); Assert.Equal(Do.Close, l.Look(false, 0)); l.Start(true, 0.1f); Assert.Equal(Do.Nothing, l.Look(true, 0.11f));      // a second press while it goes does nothing
        Assert.Equal(Do.Nothing, new MatchLeave().Look(true, 1));
    }

    [Fact]
    public void After_a_page_that_didnt_go_the_button_works_again()
    {
        var l = new MatchLeave(); l.Start(false, 0); for (float t = 0; l.On && t < 9; t += 0.1f) l.Look(false, t); Assert.False(l.On);
        l.Start(false, 10); Assert.Equal(Do.Close, l.Look(false, 10));
    }

    [Theory]
    [InlineData("PlayerContractCard", "", "Contract")] [InlineData("PlayerReportFitnessCard", null, "Fitness")] [InlineData("CareerStatsCard", " ", "Career stats")] [InlineData("PlayerContractCard", "Vertrag", "Vertrag")]
    [InlineData("TeamReportGoalAnalysis", "", "Team report goal analysis")] [InlineData("PlayerSite", "", "Player")] [InlineData("Card", "", "Card")] [InlineData("", "", "")]
    public void It_is_called_what_FM_calls_it_or_else_by_plain_words(string page, string fm, string called) => Assert.Equal(called, MatchOutRule.Called(page, fm));

    [Fact]
    public void The_line_stands_in_the_room_under_the_matchs_bar_or_else_at_the_pages_own_top()
    {
        Assert.Equal((37f, false), MatchOutRule.Room(37, false, 0)); Assert.Equal((24f, false), MatchOutRule.Room(24, false, 0)); Assert.Equal((48f, false), MatchOutRule.Room(55, false, 0));
        Assert.Equal((36f, true), MatchOutRule.Room(37, true, 0)); Assert.Equal((36f, true), MatchOutRule.Room(4, false, 0)); Assert.Equal((36f, true), MatchOutRule.Room(200, false, 0));
        Assert.Equal((0f, false), MatchOutRule.Room(float.NaN, false, 0.1f)); Assert.Equal((36f, true), MatchOutRule.Room(float.NaN, false, 0.4f));
        // over Breaking News there is no bar to wait for: the line comes with the page, and doesn't push it down once it is up
        Assert.Equal((36f, true), MatchOutRule.Room(float.NaN, false, 0, true)); Assert.Equal((37f, false), MatchOutRule.Room(37, false, 0, true));
        Assert.True(MatchOutRule.Barless("PostMatchNewsPanel")); Assert.False(MatchOutRule.Barless("TeamTalkPanel")); Assert.False(MatchOutRule.Barless(null));
    }

    [Theory]
    [InlineData(2527, 37)] [InlineData(1500, 24)] [InlineData(900, 36)] [InlineData(2527, 48)]
    public void Close_is_on_the_line_whole_and_nothing_lies_over_it(float w, float h)
    {
        var page = MatchOutPlan.Line("A very long name of a page that somebody at FM may one day have thought of", "Bartholomew Featherstonehaugh-Cholmondeley", w, h); var (x, y, bw, bh) = MatchOutPlan.Button(w, h);
        Assert.True(x > 0 && x + bw <= w && y >= 0 && y + bh <= h);
        var kids = page.Kids[0].Kids; var close = Assert.Single(kids, k => k.Do == "close"); Assert.Equal((x, y, bw, bh), (close.X, close.Y, close.W, close.H));
        foreach (var k in kids.Where(k => k != close)) { Assert.True(k.X >= MatchOutPlan.Side && k.X + k.W <= x, $"\"{k.Text}\" ends at {k.X + k.W}, Close begins at {x}"); Assert.True(k.Y >= 0 && k.Y + k.H <= h); }
    }
}
