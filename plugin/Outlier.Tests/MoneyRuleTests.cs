using System;
using Outlier;
using Xunit;

// FM cuts its short amounts, so ours are cut too: the same amount reads the same on every page
public class MoneyRuleTests
{
    // From our logs: FM's own figure and the text FM shows for it
    [Theory]
    [InlineData(151599410, "\u00a3151M")]
    [InlineData(155000000, "\u00a3155M")]
    [InlineData(136315864, "\u00a3136M")]
    [InlineData(299424374, "\u00a3299M")]
    [InlineData(333749691, "\u00a3333M")]
    [InlineData(56986440, "\u00a356.98M")]
    [InlineData(58491050, "\u00a358.49M")]
    [InlineData(52147934, "\u00a352.14M")]
    [InlineData(12979382, "\u00a312.97M")]
    [InlineData(8786749, "\u00a38.78M")]
    [InlineData(6065544, "\u00a36.06M")]
    [InlineData(1803967, "\u00a31.8M")]
    [InlineData(805833, "\u00a3805K")]
    [InlineData(422953, "\u00a3422K")]
    [InlineData(390000, "\u00a3390K")]
    [InlineData(17250, "\u00a317.25K")]
    [InlineData(13500, "\u00a313.5K")]
    [InlineData(3000, "\u00a33K")]
    [InlineData(850, "\u00a3850")]
    public void Reads_as_FM_writes_it(double v, string said) => Assert.Equal(said, MoneyRule.Said(v, "\u00a3"));

    [Theory]
    [InlineData(999999, "\u00a3999K")]
    [InlineData(1000000, "\u00a31M")]
    [InlineData(99999999, "\u00a399.99M")]
    [InlineData(100000000, "\u00a3100M")]
    [InlineData(999999999, "\u00a3999M")]
    [InlineData(1257000000, "\u00a31.25BN")]
    [InlineData(999, "\u00a3999")]
    [InlineData(1000, "\u00a31K")]
    [InlineData(0, "\u00a30")]
    [InlineData(-8786749, "-\u00a38.78M")]
    [InlineData(-0.4, "\u00a30")]
    [InlineData(double.NaN, "-")]
    [InlineData(double.PositiveInfinity, "-")]
    public void Never_rounds_up_at_an_edge(double v, string said) => Assert.Equal(said, MoneyRule.Said(v, "\u00a3"));

    // Every amount FM can show, read back from its text, says the same again
    [Fact]
    public void An_amount_read_from_FMs_text_stays_what_it_was()
    {
        foreach (var (unit, times) in new[] { ("K", 1e3), ("M", 1e6), ("BN", 1e9) })
            for (int i = 100; i < 10000; i++)
            {
                string text = "\u00a3" + (i / 100.0).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + unit;
                Assert.Equal(text, MoneyRule.Said(ContractPlan.ParseMoney(text).Value, "\u00a3"));
                Assert.Equal(text, MoneyRule.Said(ContractPlan.ParseMoney(text).Value / 1000 * 1000, "\u00a3"));
            }
    }

    [Theory]
    [InlineData(8.4, 1, 8.4)]
    [InlineData(8.49, 1, 8.4)]
    [InlineData(28.19, 1, 28.1)]
    [InlineData(28.19, 0, 28)]
    [InlineData(-28.19, 1, -28.1)]
    [InlineData(0, 2, 0)]
    public void Cuts_towards_nought(double v, int places, double cut) => Assert.Equal(cut, MoneyRule.Cut(v, places), 9);

    [Fact]
    public void Fewer_places_are_the_start_of_FMs_figure()
    {
        Assert.Equal("\u00a328.1M", MoneyRule.Said(28190000, "\u00a3", 1));
        Assert.True(double.IsNaN(MoneyRule.Cut(double.NaN, 2)));
    }
}
