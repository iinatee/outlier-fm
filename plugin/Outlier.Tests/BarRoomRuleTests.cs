using Outlier;
using Xunit;

namespace Outlier.Tests;

// 16:9: what the top bar gives up for a page's tabs
public class BarRoomRuleTests
{
    // Four looks a second for so long; how many of them took a step
    private static int Run(BarRoomRule r, ref float now, float seconds, string page, bool over)
    {
        int steps = 0;
        for (float t = 0; t < seconds; t += 0.25f) { now += 0.25f; if (r.Look(page, over, now)) steps++; }
        return steps;
    }

    [Fact]
    public void APageGivesUpNoMoreThanItsTabsNeedAndKeepsThat()
    {
        var r = new BarRoomRule(); float now = 5f;
        Assert.Equal(0, Run(r, ref now, 2f, "Club", false)); Assert.Equal(0, r.Step("Club"));
        while (r.Step("League") < 2) Assert.True(now < 10f && Run(r, ref now, 0.25f, "League", true) <= 1);
        Assert.Equal(0, Run(r, ref now, 2f, "League", false)); Assert.Equal(2, r.Step("League"));
        Assert.Equal(0, r.Step("Club"));                                             // each page for itself
        r.Forget(); Assert.Equal(0, r.Step("League"));
    }

    [Fact]
    public void OneLookIsNotEnough()
    {
        var r = new BarRoomRule();
        Assert.False(r.Look("A", true, 1f)); Assert.False(r.Look("A", true, 1.05f));     // the bar is still being laid out
        Assert.False(r.Look("A", false, 1.1f)); Assert.False(r.Look("A", true, 1.2f));
        Assert.False(r.Look("B", true, 9f)); Assert.False(r.Look("A", true, 9.02f));     // another page: from the start
        Assert.True(r.Look("A", true, 9.2f)); Assert.False(r.Look("", true, 20f));
    }

    [Fact]
    public void ThereIsALastStep()
    {
        var r = new BarRoomRule(); float now = 0f;
        Assert.Equal(BarRoomRule.Most, Run(r, ref now, 10f, "A", true)); Assert.Equal(BarRoomRule.Most, r.Step("A"));
    }

    // After 0.48.2: an own player has eight tabs, the bar showed seven up to 1002 of 1063 and no "More"
    [Theory]
    [InlineData(8, 7, 1002f, true)]
    [InlineData(8, 8, 988f, false)]                    // all there
    [InlineData(5, 4, 375f, false)]                    // room enough: FM keeps that one away itself
    [InlineData(0, 7, 1002f, false)]                   // FM hasn't said how many yet
    [InlineData(8, 0, 1002f, false)]                   // none drawn yet
    public void ATabThatIsLeftOutWithoutMore(int due, int shown, float last, bool lacks) => Assert.Equal(lacks, BarRoomRule.Lacks(due, shown, last, 1063f));
}
