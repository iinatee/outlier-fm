using Xunit;

namespace Outlier.Tests;

public class BudgetRuleTests
{
    private const string M = "\u2212";

    [Theory]
    // Winklaar in the owner's log of 22 Dec: the new contract costs £21.5K, the present one £19.5K. FM's own figure says £92K.
    [InlineData("£110K p/w", "£21.5K p/w", "£19.5K p/w", "£110K p/w", M + "£2K p/w", "£108K p/w", false, false)]
    // Gilberto at £36,500 and at £20,500 (screens of 21 Dec)
    [InlineData("£110K p/w", "£43.5K p/w", "£50K p/w", "£110K p/w", "+£6.5K p/w", "£116.5K p/w", false, true)]
    [InlineData("£110K p/w", "£27.5K p/w", "£50K p/w", "£110K p/w", "+£22.5K p/w", "£132.5K p/w", false, true)]
    // a signing has no present contract with us
    [InlineData("£125K p/w", "£95K p/w", "", "£125K p/w", M + "£95K p/w", "£30K p/w", false, false)]
    // the transfer in his pictures, and one that fits
    [InlineData("£9.17M", "£40.5M", "", "£9.17M", M + "£40.5M", "£31.3M", true, false)]
    [InlineData("£9.17M", "£5M", "", "£9.17M", M + "£5M", "£4.17M", false, false)]
    [InlineData("£110K p/w", "£19.5K p/w", "£19.5K p/w", "£110K p/w", "No change", "£110K p/w", false, false)]
    // overspent already
    [InlineData("-£9K p/w", "£5K p/w", "£10K p/w", M + "£9K p/w", "+£5K p/w", "£4K p/w", true, false)]
    [InlineData("£-9K p/w", "£5K p/w", "£20K p/w", M + "£9K p/w", "+£15K p/w", "£6K p/w", false, true)]
    [InlineData("-£9K p/w", "£5K p/w", "", M + "£9K p/w", M + "£5K p/w", "£14K p/w", true, false)]
    public void WhatADealDoesToABudget(string now, string cost, string back, string n, string by, string then, bool over, bool frees)
    {
        var i = BudgetRule.Of(now, cost, back);
        Assert.True(i.Known);
        Assert.Equal((n, by, then, over, frees), (i.NowText, i.ByText, i.ThenText, i.Over, i.Frees));
        // the narrow card at 16:9 says the same without "p/w"
        static string Bare(string t) => t == "No change" ? "None" : t.Replace(" p/w", "");
        Assert.Equal((Bare(n), Bare(by), Bare(then)), (i.NowBare, i.ByBare, i.ThenBare));
    }

    // the verdict says "Over Budget" of a deal that takes more than there is, not of one that costs nothing or gives some back
    [Theory]
    [InlineData("£9.17M", "£70M", "", true)]
    [InlineData("£9.17M", "£5M", "", false)]
    [InlineData("£9.17M", "£9.17M", "", false)]
    [InlineData("-£9K p/w", "£5K p/w", "", true)]
    [InlineData("-£9K p/w", "£5K p/w", "£5K p/w", false)]
    [InlineData("-£9K p/w", "£5K p/w", "£10K p/w", false)]
    [InlineData("£9.17M", "N/A", "", false)]
    public void ADealIsOverBudgetOnlyByWhatItTakes(string now, string cost, string back, bool breaks) =>
        Assert.Equal(breaks, BudgetRule.Of(now, cost, back).Breaks);

    [Fact]
    public void ASaleIsNeverOverBudget() => Assert.False(BudgetRule.Gain("-£9M", 2e6).Breaks);

    [Theory]
    [InlineData("", "£5M", "")]
    [InlineData("£9.17M", "", "")]
    [InlineData("£9.17M", "N/A", "")]
    [InlineData("£110K p/w", "£5M p/a", "")]
    [InlineData("£110K p/w", "£5K p/w", "£5M p/a")]
    [InlineData("£110K p/w", "£5K p/w", "N/A")]
    [InlineData(null, null, "")]
    public void WhatFmDoesNotSayIsNotKnown(string now, string cost, string back)
    {
        var i = BudgetRule.Of(now, cost, back);
        Assert.False(i.Known || i.Over || i.Frees);
    }

    [Theory]
    [InlineData("£100K p/w", "£25K p/w", "", 0.75f, 0.25f)]          // left, then this deal's part
    [InlineData("£100K p/w", "£0 p/w", "£25K p/w", 0.8f, 0.2f)]      // of what is left then
    [InlineData("£10M", "£40M", "", 0.25f, 0.75f)]                   // the budget, then what goes beyond it
    [InlineData("-£10K p/w", "£5K p/w", "", 0f, 1f)]
    [InlineData("-£10K p/w", "£0 p/w", "£5K p/w", 0f, 1f)]
    [InlineData("£100K p/w", "£5K p/w", "£5K p/w", 1f, 0f)]
    [InlineData("£100K p/w", "£100 p/w", "", 0.98f, 0.02f)]          // seen, however small
    [InlineData("£0 p/w", "£0 p/w", "", 0f, 0f)]
    public void ThePartsOfTheBar(string now, string cost, string back, float left, float part)
    {
        var i = BudgetRule.Of(now, cost, back);
        Assert.Equal(left, i.Left, 0.001f);
        Assert.Equal(part, i.Part, 0.001f);
    }

    [Theory]
    [InlineData("£4.17M", true)]
    [InlineData("£4.2M", true)]
    [InlineData("£3.6M", false)]
    [InlineData("-£4.17M", false)]
    [InlineData("", true)]
    [InlineData("N/A", true)]
    public void FmsOwnFigureForWhatIsLeft(string fm, bool same) => Assert.Equal(same, BudgetRule.Same(BudgetRule.Of("£9.17M", "£5M"), fm));

    [Fact]
    public void ASaleGives()
    {
        var i = BudgetRule.Gain("£9.17M", 32_000_000);
        Assert.Equal(("+£32M", "£41.2M", true), (i.ByText, i.ThenText, i.Frees));
        Assert.False(BudgetRule.Gain("£9.17M", double.NaN).Known);
        Assert.False(BudgetRule.Gain("", 5).Known);
        Assert.Equal("+£65K p/w", BudgetRule.Gain("£125K p/w", 65000).ByText);
        // the line on the transfer page says "p/w" at its name
        Assert.Equal(("£190K p/w", "£190K"), (BudgetRule.Gain("£125K p/w", 65000).ThenText, BudgetRule.Gain("£125K p/w", 65000).ThenBare));
    }
}
