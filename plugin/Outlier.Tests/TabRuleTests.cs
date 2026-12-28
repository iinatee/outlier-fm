using Xunit;
using Outlier;
using static Outlier.TabRule;

public class TabRuleTests
{
    [Fact] public void ThePagesOwnTabsAreLeftAlone() => Assert.Equal(Do.Nothing, Next(true, true, 0f, 0, 0, true));

    [Fact] public void AnotherPagesTabsAreNotShownWhileFmFillsTheNewOnes()
    {
        Assert.Equal(Do.Hide, Next(false, false, 0.1f, 0, 0, true));
        Assert.Equal(Do.Show, Next(true, false, 0.3f, 0, 0, true));
    }

    [Fact] public void AListThatNeverGetsItsAnswersIsFilledAgainThreeTimesAtMost()
    {
        Assert.Equal(Do.AskAgain, Next(false, false, 0.6f, 0, 0, true));
        Assert.Equal(Do.Hide, Next(false, false, 0.9f, 1, 0, true));
        Assert.Equal(Do.AskAgain, Next(false, false, 2f, 1, 0, true));
        Assert.Equal(Do.AskAgain, Next(false, false, 5f, 2, 0, true));
        Assert.Equal(Do.Hide, Next(false, false, 60f, 3, 0, true));
    }

    [Fact] public void ListsOfFmsOwnAreNotTouched() => Assert.Equal(Do.Hide, Next(false, false, 9f, 0, 0, false));

    [Fact] public void ThePagesOwnTabsStayWhileTheyAreFilledAnew() => Assert.Equal(Do.Nothing, Next(false, true, 0.2f, 0, 0, true));

    [Fact] public void ABarThatIsToldApartWronglyIsNotFilledForEver()
    {
        Assert.Equal(Do.Nothing, Next(true, false, 0.1f, 0, 0, true));
        Assert.Equal(Do.Nothing, Next(true, false, 0.5f, 0, 1, true)); Assert.Equal(Do.Show, Next(true, false, 1.4f, 0, 1, true));
        Assert.Equal(Do.Nothing, Next(true, false, 60f, 0, 2, true));
    }

    // After 0.46.1: Go On Holiday, opened from Career, turned the bar and the list to Fixtures. Then the others of the kind
    [Theory]
    [InlineData("GoOnHolidayCard", "CardBody", "CardBody", true)]
    [InlineData("TeamSelectionInfoDialog", "ModalDialog", "ModalDialog", true)]       // "Set Piece routines have not been set up for the match.": the bar said "Arsenal"
    [InlineData("PreferencesFMMenuCard", "CardBody", "CardBody", true)]               // over a league's page: "Competitions"
    [InlineData("PreferencesFMMenuCard", "ReportBody", "ReportBody", false)]          // in the page's place, as FM has it
    [InlineData("OnThePitchSpiderGraphCard", "CardBody", "CardBody", true)]           // a player's large graph: "Squad"
    [InlineData("AddOnLoadBrowser", "CardBody", "CardBody", true)]                    // Load Tactic put the lit tab out
    [InlineData("PlayerInstructionRoleEditCard", "CardBody", null, true)]
    [InlineData("SomeCard", "CardBody", "ReportBody", false)]                         // a window FM puts in a page's place is a page
    [InlineData("CalendarToolFixturesTab", "ReportBody", "ReportBody", false)]
    [InlineData("MyCareerMyProfileCard", "ReportBody", "ReportBody", false)]          // FM calls full pages cards too
    [InlineData("ScoutingRangeCard", "CardBody", "CardBody", false)]                  // a tab of Scouting
    [InlineData("SquadScreen", "MenuBody", "MenuBody", false)]
    [InlineData("TeamSelectionTitleBar", "MenuTitle", "MenuTitle", false)]
    [InlineData("", null, null, false)]
    public void Only_a_window_leaves_the_bar_alone(string panel, string layer, string stands, bool window) => Assert.Equal(window, Window(panel, layer, stands));

    // Individual Training opened by its own tab: the tab before it stayed lit
    [Theory]
    [InlineData("Overview", "Individual Training", true)] [InlineData("Individual Training", "Individual Training", false)] [InlineData("Individual Training 2", "Individual Training", false)]
    [InlineData("", "Development", true)] [InlineData("Overview", "", false)]
    public void Another_tab_than_the_pages_own_is_lit(string lit, string own, bool other) => Assert.Equal(other, TabRule.Other(lit, own));

    // 0.49.0: Individual Training, a player's name, Back: the page was Training's again and the bar still the player's
    [Theory]
    [InlineData("PlayerReport", false, true)] [InlineData("PlayerReport", true, false)] [InlineData("TrainingScreen", false, false)] [InlineData("TrainingIntensityCard", false, false)] [InlineData("TeamIndividualTrainingTool", false, false)] [InlineData("", false, false)] [InlineData(null, false, false)]
    public void The_bar_of_a_players_page_is_wrong_on_Trainings_own_Individual_Training(string named, bool player, bool strayed) => Assert.Equal(strayed, TabRule.Strayed(named, player));
}
