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

    [Theory]
    [InlineData("5 years (Oct 2033 - Jun 2038)", 2033 * 12 + 9, 2038 * 12 + 5)]
    [InlineData("1 year (January 2034 \u2013 December 2034)", 2034 * 12, 2034 * 12 + 11)]
    public void Length_reads_the_contracts_months(string text, int from, int to)
    {
        Assert.True(OfferFigures.Length(text, out int a, out int b));
        Assert.Equal((from, to), (a, b));
    }

    [Theory]
    [InlineData("")]
    [InlineData("5 years")]
    [InlineData("5 years (Xyz 2033 - Jun 2038)")]
    [InlineData("5 years (Jun 2038 - Oct 2033)")]
    public void Length_refuses_what_it_cannot_read(string text) => Assert.False(OfferFigures.Length(text, out _, out _));

    [Fact]
    public void Seasons_start_with_what_is_left_and_rise_each_year()
    {
        var s = OfferFigures.Seasons(12000, 10, 2033 * 12 + 9, 2038 * 12 + 5);
        Assert.Equal(new[] { "33/34", "34/35", "35/36", "36/37", "37/38" }, s.ConvertAll(x => x.Season).ToArray());
        Assert.Equal(12000 * 9 * 52 / 12.0, s[0].Cost, 3);          // October to June
        Assert.Equal(13200 * 52.0, s[1].Cost, 3);
        Assert.Equal(12000 * 1.4641, s[4].Weekly, 3);
    }

    [Fact]
    public void Seasons_follow_the_year_where_contracts_end_in_december()
    {
        var s = OfferFigures.Seasons(1000, double.NaN, 2034 * 12 + 6, 2035 * 12 + 11);
        Assert.Equal(new[] { "2034", "2035" }, s.ConvertAll(x => x.Season).ToArray());
        Assert.Equal(26000, s[0].Cost, 3);
        Assert.Equal(52000, s[1].Cost, 3);
    }

    [Theory]
    [InlineData(850, "£850")]
    [InlineData(33500, "£33.5K")]
    [InlineData(125000, "£125K")]
    [InlineData(1200000, "£1.2M")]
    [InlineData(999600, "£1M")]
    [InlineData(138000000, "£138M")]
    public void Short_writes_amounts_as_FM_does(double v, string text) => Assert.Equal(text, OfferFigures.Short(v, "£"));

    [Fact]
    public void Sign_and_percent_and_axis()
    {
        Assert.Equal("£", OfferFigures.Sign("£33,500 p/w"));
        Assert.Equal("", OfferFigures.Sign("None"));
        Assert.Equal(10, OfferFigures.Percent("10%"));
        Assert.True(double.IsNaN(OfferFigures.Percent("None")));
        Assert.Equal(100000, OfferFigures.AxisTop(88000));
        Assert.Equal(40000, OfferFigures.AxisTop(33500));
    }

    [Fact]
    public void Axis_gives_a_round_top_and_its_steps()
    {
        Assert.Equal((30e6, 3), OfferFigures.Axis(27e6));
        Assert.Equal((60e6, 6), OfferFigures.Axis(51e6));
        Assert.Equal((1.0, 4), OfferFigures.Axis(0));
    }

    [Theory]
    [InlineData("p/w", 52)] [InlineData("p/m", 12)] [InlineData("p/a", 1)] [InlineData("P/W", 52)]
    public void Pay_periods_in_a_year(string unit, double n) => Assert.Equal(n, OfferFigures.PerYear(unit));

    [Fact]
    public void An_unknown_pay_period_has_no_yearly_cost() => Assert.True(double.IsNaN(OfferFigures.PerYear("per fortnight")));

    private static (string, string, double?, double?) P(string who, string status, double? rank, double? wage) => (who, status, rank, wage);

    [Fact]
    public void Ladder_keeps_FMs_order_of_playing_times_whichever_way_it_counts()
    {
        foreach (int sign in new[] { 1, -1 })
        {
            // the Impact Subs earn more than the Squad Players: still below them
            var l = OfferFigures.Ladder(new[] { P("a", "Impact Sub", 5 * sign, 30), P("b", "Star Player", 1 * sign, 90), P("c", "Squad Player", 4 * sign, 25),
                                                P("d", "Star Player", 1 * sign, 70), P("e", "Regular Starter", 3 * sign, 45), P("f", "", null, 10), P("g", "Squad Player", 4 * sign, null) }, "Regular Starter", 9);
            Assert.Equal(new[] { "Star Player", "Regular Starter", "Squad Player", "Impact Sub" }, l.ConvertAll(r => r.Name).ToArray());
            Assert.Equal(80, l[0].Average);
            Assert.True(l[1].Mine);
            Assert.Single(l[2].Wages);
        }
    }

    [Fact]
    public void Ladder_without_FMs_order_goes_by_average_and_always_holds_the_offer()
    {
        var l = OfferFigures.Ladder(new[] { P("a", "X", null, 10), P("b", "Y", null, 30), P("c", "Z", null, 20) }, "X", 2);
        Assert.Equal(new[] { "Y", "X" }, l.ConvertAll(r => r.Name).ToArray());
        var alone = OfferFigures.Ladder(new[] { P("a", "X", null, 10) }, "Star Player", 5);
        Assert.True(alone[0].Mine && alone[0].Wages.Count == 0 && double.IsNaN(alone[0].Average));
    }

    [Fact]
    public void Labels_that_would_touch_go_up_a_row_and_stay_inside()
    {
        var at = OfferFigures.Labels(new[] { (200f, 60f), (230f, 80f), (10f, 90f), (390f, 40f) }, 400f, 8f);
        Assert.Equal((0, 170f), at[0]);
        Assert.Equal(1, at[1].Row);
        Assert.Equal((0, 0f), at[2]);
        Assert.Equal((0, 360f), at[3]);
    }

    [Theory]
    [InlineData("Mauricio Reyna", "Reyna")] [InlineData("Jan van den Berg", "van den Berg")] [InlineData("Gilberto", "Gilberto")] [InlineData("", "")] [InlineData("Ana da Silva", "da Silva")]
    public void Surnames_keep_their_small_words(string name, string want) => Assert.Equal(want, OfferFigures.Surname(name));

    [Theory]
    // ours with that very job decide, whatever the job is called; else its words; else coaching
    [InlineData("Head Performance Analyst", 0)] [InlineData("Scout", 1)] [InlineData("Head Physio", 2)] [InlineData("Sports Scientist", 2)]
    [InlineData("Director of Football", 1)] [InlineData("Goalkeeping Coach", 0)] [InlineData("", 0)]
    public void A_job_is_compared_in_its_own_department(string job, int want)
        => Assert.Equal(want, OfferFigures.Department(job, new[] { ("Coach", 0), ("Head Performance Analyst", 0), ("Scout", 1) }));

    [Fact]
    public void A_long_bonus_name_goes_on_two_lines_a_short_one_stays()
    {
        Assert.Null(OfferFigures.NameSize(120, 350, 14));           // "Appearance Fee"
        Assert.Equal(12f, OfferFigures.NameSize(400, 350, 14));     // "Winning the Champions League (Excludes Current Season)"
        Assert.Equal(12f, OfferFigures.NameSize(690, 350, 14));     // 591 of 612 at 12
        Assert.Equal(11f, OfferFigures.NameSize(770, 350, 14));     // the longest FM has, by its letters: 605 of 612 at 11
        Assert.Equal(10.5f, OfferFigures.NameSize(2000, 350, 14));
        Assert.Null(OfferFigures.NameSize(float.NaN, 350, 14));
        Assert.Null(OfferFigures.NameSize(400, 350, float.NaN));    // not laid out yet
    }
}
