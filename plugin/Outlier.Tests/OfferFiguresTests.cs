using System.Collections.Generic;
using Xunit;

namespace Outlier.Tests;

public class OfferFiguresTests
{
    [Theory]
    [InlineData("£7,500 p/w", 7500, "p/w")]
    [InlineData("£7.5K p/w", 7500, "p/w")]
    [InlineData("€7,5K p/w", 7500, "p/w")]
    [InlineData("€7.500 p/w", 7500, "p/w")]
    [InlineData("£1,250,000 p/a", 1250000, "p/a")]
    [InlineData("£25.6M Annually", 25600000, "annually")]
    [InlineData("€1.2B", 1200000000, "")]
    [InlineData("£900", 900, "")]
    [InlineData("<b>£11K</b> p/w", 11000, "p/w")]
    public void Money_reads_as_a_number_and_its_period(string text, double want, string unit)
    {
        Assert.True(OfferFigures.Money(text, out var v, out var u));
        Assert.Equal(want, v, 3);
        Assert.Equal(unit, u);
    }

    [Theory]
    [InlineData(null)] [InlineData("")] [InlineData("Not for sale")] [InlineData("Unknown")] [InlineData("£4M - £6M")] [InlineData("£7.5Q p/w")]
    public void Anything_else_is_no_money(string text) => Assert.False(OfferFigures.Money(text, out _, out _));

    [Theory]
    [InlineData("£4M - £6M", 4e6, 6e6)]
    [InlineData("£3.4M to £4.6M", 3.4e6, 4.6e6)]
    [InlineData("£900K – £1.2M", 9e5, 1.2e6)]
    [InlineData("£5M", 5e6, 5e6)]
    public void A_value_range_reads_low_to_high(string text, double lo, double hi)
    {
        Assert.True(OfferFigures.Range(text, out var a, out var b));
        Assert.Equal((lo, hi), (a, b));
    }

    [Theory]
    [InlineData("Not for sale")] [InlineData("£6M - £4M")] [InlineData("£1M £2M £3M")]
    public void An_unclear_range_says_nothing(string text) => Assert.False(OfferFigures.Range(text, out _, out _));

    [Fact]
    public void The_offer_takes_its_place_among_the_others_wages()
    {
        var others = new List<double> { 18000, 14000, 13200, 12500, 9800, 4300 };
        Assert.Equal((5, 7), OfferFigures.Place(others, 11000));
        Assert.Equal((1, 7), OfferFigures.Place(others, 20000));
        Assert.Equal((7, 7), OfferFigures.Place(others, 100));
    }

    [Fact]
    public void Equal_wages_share_the_higher_place() => Assert.Equal((2, 4), OfferFigures.Place(new List<double> { 9000, 5000, 5000 }, 5000));

    [Fact]
    public void One_wage_paid_over_another_period_is_left_out()
    {
        var l = OfferFigures.SamePeriod(new[] { "£7K p/w", "£9K p/w", "£400K p/a", "-", null }, out var unit, out int left);
        Assert.Equal(new double?[] { 7000, 9000, null, null, null }, l);
        Assert.Equal(("p/w", 1), (unit, left));
    }

    [Theory]
    [InlineData(11000, 9400, 17)] [InlineData(9400, 9400, 0)] [InlineData(4700, 9400, -50)]
    public void Against_an_average(double offer, double avg, int want) => Assert.Equal(want, OfferFigures.Against(offer, avg));

    [Fact]
    public void Against_nothing_is_nothing() => Assert.Null(OfferFigures.Against(11000, 0));

    [Theory]
    [InlineData(4.8, 4, 6, "Inside")] [InlineData(3, 4, 6, "Below")] [InlineData(6.5, 4, 6, "Above")]
    [InlineData(4, 4, 6, "Inside")] [InlineData(6, 4, 6, "Inside")]
    public void A_fee_sits_against_the_range(double fee, double lo, double hi, string want) => Assert.Equal(want, OfferFigures.Against(fee, lo, hi).ToString());

    [Theory]
    [InlineData(1, "1st")] [InlineData(2, "2nd")] [InlineData(3, "3rd")] [InlineData(4, "4th")] [InlineData(11, "11th")] [InlineData(12, "12th")] [InlineData(13, "13th")] [InlineData(21, "21st")] [InlineData(22, "22nd")] [InlineData(111, "111th")]
    public void Places(int n, string want) => Assert.Equal(want, OfferFigures.Nth(n));
}
