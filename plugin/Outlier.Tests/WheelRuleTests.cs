using Outlier;
using Xunit;

public class WheelRuleTests
{
    [Theory]
    [InlineData("10%", 10, "%")]
    [InlineData("0% (N/A)", 0, "%")]
    [InlineData("7.5%", 7.5, "%")]
    [InlineData("5 years (Oct 2033 - Jun 2038)", 5, "year")]
    [InlineData("1 year (Oct 2033 - Jun 2034)", 1, "year")]
    [InlineData("9 months (Oct 2033 - Jun 2034)", 9, "month")]
    [InlineData("10 games", 10, "game")]
    [InlineData("1 Instalment", 1, "instalment")]
    [InlineData("3", 3, "")]
    [InlineData("<b>25%</b>", 25, "%")]
    [InlineData("50% of wage", 50, "%")]
    public void Numbers(string text, double n, string unit)
    {
        Assert.True(WheelRule.Number(text, out double got, out string u));
        Assert.Equal(n, got);
        Assert.Equal(unit, u);
    }

    [Theory]
    [InlineData("Important Player")]
    [InlineData("Immediate - 6/10/2033")]
    [InlineData("6/10/2033")]
    [InlineData("6.10.2033")]
    [InlineData("2033-10-06")]
    [InlineData("4 January 2034")]
    [InlineData("4 May")]
    [InlineData("31 Mar 2034")]
    [InlineData("4th")]
    [InlineData("1st")]
    [InlineData("End Of Season")]
    [InlineData("None Selected")]
    [InlineData("Next Available")]
    [InlineData("£40.5M")]
    [InlineData("40.5M")]
    [InlineData("Negotiable")]
    [InlineData("Add")]
    [InlineData("")]
    [InlineData(null)]
    public void NoNumbers(string text) => Assert.False(WheelRule.Number(text, out _, out _));

    [Fact]
    public void AListOfNumbersCountsFromNone()
    {
        Assert.True(WheelRule.Takes("None", new[] { "None", "10%", "20%", "30%" }));
        Assert.True(WheelRule.Takes("20%", null));
        Assert.False(WheelRule.Takes("None", null));
        Assert.False(WheelRule.Takes("None Selected", new[] { "None Selected", "Squad Player", "Regular Starter" }));
        Assert.False(WheelRule.Takes("Next Available", new[] { "Next Available", "4 January 2034", "1 July 2034" }));
        // one number among words is no list of numbers
        Assert.False(WheelRule.Takes("End Of Season", new[] { "End Of Season", "6 months" }));
    }

    [Fact]
    public void TheWayTheNumbersGrow()
    {
        Assert.Equal(1, WheelRule.Grows(new[] { "None", "10%", "20%", "30%" }));
        Assert.Equal(-1, WheelRule.Grows(new[] { "5 years (a)", "4 years (b)", "3 years (c)" }));
        Assert.Equal(0, WheelRule.Grows(new[] { "Squad Player", "Regular Starter" }));
        Assert.Equal(0, WheelRule.Grows(null));
    }

    [Fact]
    public void Steps()
    {
        Assert.Equal(3, WheelRule.Step(2, 6, 1, 1, null));      // up: more
        Assert.Equal(1, WheelRule.Step(2, 6, -1, 1, null));
        Assert.Equal(1, WheelRule.Step(2, 6, 1, -1, null));     // a list that starts with the most
        Assert.Equal(5, WheelRule.Step(2, 6, 9, 1, null));      // no further than the end
        Assert.Equal(0, WheelRule.Step(0, 6, -2, 1, null));
        Assert.Equal(4, WheelRule.Step(2, 6, 1, 1, i => i == 3));   // over an entry that opens a list
        Assert.Equal(4, WheelRule.Step(4, 6, 1, 1, i => i == 5));   // nothing beyond it: stays
        Assert.Equal(-1, WheelRule.Step(-1, 6, 1, 1, null));    // no choice made yet: left alone
        Assert.Equal(2, WheelRule.Step(2, 6, 0, 1, null));
    }

    // an offer that can only be read, with more clauses than there is room for (owner 28 Dec 2026 23:37)
    [Theory]
    [InlineData(0f, 806f, 487f, 54f, 54f)]        // eight more terms on a transfer: down
    [InlineData(300f, 806f, 487f, 54f, 319f)]     // to the last one, no further
    [InlineData(20f, 806f, 487f, -54f, 0f)]       // and back to the first
    [InlineData(0f, 480f, 487f, 54f, 0f)]         // all of it is seen
    [InlineData(0f, float.NaN, 487f, 54f, 0f)]    // not laid out yet
    [InlineData(0f, 806f, 0f, 54f, 0f)]
    public void AListThatOnlyScrolls(float at, float content, float seen, float turn, float to) => Assert.Equal(to, WheelRule.Scrolled(at, content, seen, turn));
}
