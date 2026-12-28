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
    [InlineData(999600, "£999K")]
    [InlineData(999999.9999999, "£1M")]
    [InlineData(8.4 * 1e6, "£8.4M")] [InlineData(8399999.9999999, "£8.4M")]
    [InlineData(28190000, "£28.1M")]
    [InlineData(99960000, "£99.9M")]
    [InlineData(138000000, "£138M")]
    [InlineData(151599410, "£151M")]
    [InlineData(0, "£0")] [InlineData(-1290000, "-£1.2M")] [InlineData(double.NaN, "-")]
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

    [Theory]
    [InlineData("Mauricio Reyna", "Reyna")] [InlineData("Jan van den Berg", "van den Berg")] [InlineData("Gilberto", "Gilberto")] [InlineData("", "")] [InlineData("Ana da Silva", "da Silva")]
    public void Surnames_keep_their_small_words(string name, string want) => Assert.Equal(want, OfferFigures.Surname(name));

    [Theory]
    // ours with that very job decide, whatever the job is called; else its words; else coaching
    [InlineData("Head Performance Analyst", 0)] [InlineData("Scout", 1)] [InlineData("Head Physio", 2)] [InlineData("Sports Scientist", 2)]
    [InlineData("Director of Football", 1)] [InlineData("Goalkeeping Coach", 0)] [InlineData("", 0)]
    public void A_job_is_compared_in_its_own_department(string job, int want)
        => Assert.Equal(want, OfferFigures.Department(job, new[] { ("Coach", 0), ("Head Performance Analyst", 0), ("Scout", 1) }));

    [Theory]
    [InlineData("4711", "l:12", "Mees Huescas", "4711", "n:Huescas", "Huescas", true)]    // the number decides, whatever the names say
    [InlineData("4711", "l:12", "Huescas", "4712", "l:12", "Huescas", false)]
    [InlineData("", "l:12", "Mees Huescas", "4711", "l:12", "Huescas", true)]            // else the link
    [InlineData("", "l:12", "Huescas", "", "l:13", "Huescas", false)]
    [InlineData("", "n:Ortíz", "Ortíz", "", "l:13", "Ortiz", true)]                      // else the name
    [InlineData("", "n:El-Khannous", "El-Khannous", null, null, "El Khannous", true)]
    [InlineData("", "n:Ortíz", "Ortíz", "", "n:Reyna", "Reyna", false)]
    [InlineData("", "", "", "", "", "", false)]
    public void One_person_is_known_under_two_spellings(string u1, string i1, string n1, string u2, string i2, string n2, bool want)
    {
        Assert.Equal(want, OfferFigures.SamePerson((u1, i1, n1), (u2, i2, n2)));
        Assert.Equal(want, OfferFigures.SamePerson((u2, i2, n2), (u1, i1, n1)));
    }

    [Theory]
    [InlineData("10%", true)] [InlineData("7.5 %", true)] [InlineData("10% of the fee", false)] [InlineData("£10K", false)] [InlineData("", false)] [InlineData(null, false)]
    public void A_bare_percentage(string text, bool want) => Assert.Equal(want, OfferFigures.BarePercent(text));

    [Theory]
    [InlineData("£62K p/w", "£53K p/w", "£9K less")]
    [InlineData("£7.5K p/w", "£10K p/w", "£2.5K more")]
    [InlineData("£10K p/w", "£10,000 p/w", "The same as now")]
    [InlineData("£400K p/a", "£10K p/w", "")]
    [InlineData("", "£10K p/w", "")]
    [InlineData("-", "£10K p/w", "")]
    public void The_offer_beside_the_present_wage(string now, string offer, string want) => Assert.Equal(want, OfferFigures.Change(now, offer));

    [Theory]
    [InlineData("30/6/2036", 2036 * 12 + 5)]
    [InlineData("6/30/2036", 2036 * 12 + 5)]
    [InlineData("30.06.36", 2036 * 12 + 5)]
    [InlineData("2036-06-30", 2036 * 12 + 5)]
    [InlineData("5/6/2036", 0)]     // either could be the month
    [InlineData("6/6/2036", 2036 * 12 + 5)]
    [InlineData("Expired", 0)] [InlineData("", 0)] [InlineData(null, 0)] [InlineData("45/45/2036", 0)]
    public void The_month_a_contract_ends(string date, int want) => Assert.Equal(want, OfferFigures.EndMonth(date));

    [Theory]
    [InlineData("5 years (Oct 2033 - Jun 2038)", "30/6/2036", "2 years longer")]
    [InlineData("4 years (Oct 2033 - Jun 2037)", "30/6/2036", "1 year longer")]
    [InlineData("2 years (Oct 2033 - Jun 2035)", "30/6/2036", "1 year shorter")]
    [InlineData("3 years (Oct 2033 - Jun 2036)", "31/12/2035", "6 months longer")]
    [InlineData("5 years (Oct 2033 - Jun 2038)", "31/12/2036", "1.5 years longer")]
    [InlineData("3 years (Oct 2033 - Jun 2036)", "30/6/2036", "")]
    [InlineData("3 years (Oct 2033 - Jun 2036)", "", "")]
    [InlineData("3 years", "30/6/2036", "")]
    public void How_much_longer_the_contract_is(string length, string end, string want) => Assert.Equal(want, OfferFigures.Longer(length, end));

    // The owner's offer of 28 Dec 2026 on 0.47.2: £1.7M once 20 league games are played read "£34M in all, for 20 games"
    [Theory]
    [InlineData("Per League Appearance", "10 games", "£1K", "£10K")]
    [InlineData("Per League Appearance", "25 Appearances", "£850", "£21.2K")]
    [InlineData("<b>Per League Appearance</b>", "10 games", "£1K", "£10K")]
    [InlineData("Per League Appearance", "1 games", "£1K", "")]
    [InlineData("Per League Appearance", "Next season", "£1K", "")]
    [InlineData("Per League Appearance", "10 games", "", "")]
    [InlineData("After League Appearances", "20 games", "£1.7M", "")]
    [InlineData("After International Appearances", "10 games", "£500K", "")]
    [InlineData("After League Goals", "10 goals", "£500K", "")]
    [InlineData("Performance Fee", "10 games", "£1K", "")]     // the word itself, not letters of another
    [InlineData("Na wedstrijden in de competitie", "20 games", "£1K", "")]
    [InlineData("", "10 games", "£1K", "")] [InlineData(null, "10 games", "£1K", "")]
    public void Only_what_is_paid_for_each_game_is_added_up(string clause, string times, string amount, string want) => Assert.Equal(want, OfferFigures.InAll(clause, times, amount));

    // FM's percentages among a contract's clauses: only one of them raises the wage each year
    [Theory]
    [InlineData("Yearly Wage Rise", "10%", true)]
    [InlineData("Yearly Wage Rise", "12.5 %", true)]
    [InlineData("Yearly Wage Rise", "£5K", false)]
    [InlineData("Top Division Relegation Wage Drop", "30%", false)]
    [InlineData("Sell On Fee Percentage", "10%", false)]
    [InlineData("Top Division Promotion Wage Rise", "10%", false)]
    [InlineData("", "10%", false)] [InlineData(null, "10%", false)]
    public void Only_the_yearly_rise_raises_the_wage_each_year(string clause, string chosen, bool want) => Assert.Equal(want, OfferFigures.YearlyRise(clause, chosen));

    [Theory]
    [InlineData("The transfer will go through in the next transfer window starting on Wednesday 4th January 2034.", "4 January 2034")]
    [InlineData("The transfer will go through in the next transfer window starting on Wednesday 4 January 2034", "4 January 2034")]
    [InlineData("The transfer will go through in the next transfer window opening on 1 July 2034.", "1 July 2034")]
    [InlineData("The transfer window closes on Friday 1st September 2034.", "")]
    [InlineData("I think we would have to generate extra transfer budget", "")]
    [InlineData(null, "")]
    public void The_day_the_next_window_opens(string note, string want) => Assert.Equal(want, OfferFigures.WindowDate(note));

    [Theory]
    [InlineData("Star Player (Recommended)", "Star Player")]    // The owner's log of 22 Dec: the verdict beside it was "Not Enough Data"
    [InlineData("Squad Player", "Squad Player")]
    [InlineData("", "")]
    [InlineData(null, "")]
    public void APlayingTimeWithoutFmsRemark(string chosen, string want)
    {
        Assert.Equal(want, OfferFigures.PlayingTime(chosen));
        if (want != "") Assert.False(double.IsNaN(DealRule.Need(OfferFigures.PlayingTime(chosen))));
    }

    [Fact]
    public void A_success_rate_of_nothing_with_successes_is_unknown()
    {
        Assert.True(float.IsNaN(OfferFigures.Rate(0f, 5.1f)));
        Assert.Equal(0f, OfferFigures.Rate(0f, 0f));
        Assert.Equal(48f, OfferFigures.Rate(48f, 5.1f));
        Assert.True(float.IsNaN(OfferFigures.Rate(float.NaN, 5.1f)));
        Assert.Equal(0f, OfferFigures.Rate(0f, float.NaN));
    }

    [Theory]
    [InlineData("£17.25K p/w", "£17.25K")]
    [InlineData("£18,250 p/w", "£18.25K")]
    [InlineData("£900", "£900")]
    [InlineData("£3.6K", "£3.6K")]
    [InlineData("£104M", "£104M")]
    [InlineData("£1.25M p/a", "£1.25M")]
    public void AWageInTheTableReadsAsFmWritesIt(string fm, string shown)
    {
        Assert.True(OfferFigures.Money(fm, out double v, out _));
        Assert.Equal(shown, OfferFigures.Exact(v, OfferFigures.Sign(fm)));
    }

    // FM's own texts beside the bare figure, from its pages and the logs: it cuts, and never rounds
    [Theory]
    [InlineData(151599410, "£151M")]
    [InlineData(56986440, "£56.98M")]
    [InlineData(1803967, "£1.8M")]
    [InlineData(805833, "£805K")]
    [InlineData(17250, "£17.25K")]
    [InlineData(99999.9999999, "£100K")]
    [InlineData(-90400000, "-£90.4M")]
    public void An_amount_is_cut_as_FM_cuts_it(double v, string text) => Assert.Equal(text, OfferFigures.Exact(v, "£"));

    // FM's text, read and written again, is the same text: none of its hundredths is lost on the way
    [Fact]
    public void FMs_own_amounts_come_back_unchanged()
    {
        for (int i = 100; i < 10000; i++)
            foreach (char of in "KM")
            {
                string fm = "£" + (i / 100m).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + of;
                Assert.True(OfferFigures.Money(fm, out double v, out _));
                Assert.Equal(fm, OfferFigures.Exact(v, "£"));
            }
    }
}
