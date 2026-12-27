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

    // After 0.46.1: Go On Holiday, opened from Career, turned the bar and the list to Fixtures
    [Theory]
    [InlineData("GoOnHolidayCard", true)]
    [InlineData("CalendarToolFixturesTab", false)]
    [InlineData("MyCareerMyProfileCard", false)]      // FM calls full pages cards too
    [InlineData("ScoutingRangeCard", false)]          // a tab of Scouting
    [InlineData("", false)]
    public void Only_a_window_leaves_the_bar_alone(string panel, bool window) => Assert.Equal(window, Window(panel));
}
