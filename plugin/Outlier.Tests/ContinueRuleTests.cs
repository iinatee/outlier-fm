using Xunit;

namespace Outlier.Tests;

public class ContinueRuleTests
{
    [Theory]
    [InlineData(0, 0, true)] [InlineData(0, 4294967296, true)]      // what the button says counts, not the flags under it
    [InlineData(32, 0, false)] [InlineData(33, 0, false)] [InlineData(10, 0, false)] [InlineData(8, 0, false)] [InlineData(24, 0, false)]
    [InlineData(-1, 0, true)] [InlineData(-1, 262144, false)]
    public void Only_a_press_that_lets_the_game_go_on_is_waited_with(int state, long flags, bool on) => Assert.Equal(on, ContinueRule.GoesOn(state, flags));

    [Theory]
    [InlineData(0, "", true)] [InlineData(0, "PortalMessagesTool", true)] [InlineData(33, "PortalMessagesTool", true)] [InlineData(0, "NewsHomeSite", true)] [InlineData(0, "CompetitionsOverviewTool", true)] [InlineData(20, "PortalScreen", true)]
    [InlineData(1, "PortalMessagesTool", false)] [InlineData(1, "", true)]                      // a message that has to be answered stays open
    [InlineData(24, "", false)] [InlineData(10, "", false)] [InlineData(3, "", false)] [InlineData(6, "", false)] [InlineData(13, "", false)] [InlineData(2, "", false)]
    [InlineData(0, "SomeScreenNobodyKnows", false)] [InlineData(0, "TeamSelectionScreen", false)]
    public void Home_unless_FM_asks_for_something(int state, string panel, bool home)
    {
        Assert.Equal(home, ContinueRule.Home(state, panel, out string why));
        Assert.Equal(home, why == "");
    }

    // 0.58.2's run: News came up behind the low strip for some seconds, only to go again for Home
    [Theory]
    [InlineData("NewsHomeSite", true, false, true)] [InlineData("PortalMessagesTool", true, true, true)] [InlineData("NewsCompetitionHubSite", false, true, true)]
    [InlineData("NewsHomeSite", false, false, false)]                                                         // a main screen nobody had open would come up instead
    [InlineData("PortalScreen", true, true, false)] [InlineData("TeamSelectionScreen", true, true, false)] [InlineData("", true, true, false)] [InlineData(null, true, true, false)]
    public void A_page_that_is_closed_again_for_Home_stays_out_of_sight(string panel, bool home, bool bare, bool veiled)
    {
        Assert.Equal(veiled, ContinueRule.Veils(panel, home, bare));
        if (veiled) Assert.True(ContinueRule.Home(0, panel, out _));                                          // never one that is left open
    }

    [Fact]
    public void A_question_of_FMs_is_never_covered()
    {
        Assert.True(ContinueRule.Over("GenericModalDialog")); Assert.True(ContinueRule.Over("LoadMatchProgressPanel"));
        Assert.False(ContinueRule.Over("PortalMessagesTool")); Assert.False(ContinueRule.Over("ProcessingCard")); Assert.False(ContinueRule.Over(null));
        Assert.True(ContinueRule.Passing("ProcessingCard")); Assert.True(ContinueRule.Passing("")); Assert.False(ContinueRule.Passing("NewsHomeSite"));
    }
}
