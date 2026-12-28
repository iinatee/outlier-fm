using System;
using System.Collections.Generic;
using Outlier;
using Xunit;

public class ContractPlanTests
{
    [Theory]
    [InlineData("30/6/2035", 2035, 6)]
    [InlineData("1/7/2034", 2034, 7)]
    [InlineData("Jun 2036", 2036, 6)]
    [InlineData("30 June 2037", 2037, 6)]
    [InlineData("2035", 2035, 0)]
    [InlineData("30/6/35", 2035, 6)]
    [InlineData("", 0, 0)]
    [InlineData("-", 0, 0)]
    [InlineData("Rolling", 0, 0)]
    public void Reads_FM_end_dates(string s, int y, int m)
    {
        Assert.Equal((y, m), ContractPlan.ParseDate(s));
    }

    [Fact]
    public void A_season_ends_in_the_year_after_a_date_from_July_on()
    {
        Assert.Equal(2034, ContractPlan.SeasonEnd(2033, 10));
        Assert.Equal(2034, ContractPlan.SeasonEnd(2034, 6));
        Assert.Equal(2035, ContractPlan.SeasonEnd(2034, 7));
    }

    [Theory]
    [InlineData("£12.5K p/w", "£", 12500, "p/w")]
    [InlineData("£850 p/w", "£", 850, "p/w")]
    [InlineData("€1.2M p/a", "€", 1200000, "p/a")]
    [InlineData("(£30.35M)", "£", -30350000, "")]
    [InlineData("£59,711,389", "£", 59711389, "")]
    public void Reads_FM_money(string s, string sym, double v, string unit)
    {
        var (a, b, c) = ContractPlan.ParseMoney(s);
        Assert.Equal(sym, a);
        Assert.Equal(v, b, 3);
        Assert.Equal(unit, c);
    }

    [Fact]
    public void Money_with_nothing_readable_is_NaN()
    {
        Assert.True(double.IsNaN(ContractPlan.ParseMoney("").Value));
        Assert.True(double.IsNaN(ContractPlan.ParseMoney("n/a").Value));
    }

    // Words are no currency: a captain who is "Not for Sale" made a club's transfers "Not for Sale156M" (28 Dec, Manchester United)
    [Theory]
    [InlineData("Not for Sale")]
    [InlineData("Unknown")]
    [InlineData("n/a")]
    [InlineData("-")]
    [InlineData("\u00a3")]
    [InlineData("")]
    [InlineData(null)]
    public void A_text_without_an_amount_names_no_currency(string s)
    {
        Assert.Null(ContractPlan.ParseMoney(s).Sym);
    }

    [Theory]
    [InlineData("\u00a37M - \u00a38.4M", "\u00a3")]
    [InlineData("\u20ac950K", "\u20ac")]
    [InlineData("CHF 5M", "CHF")]
    [InlineData("R$ 12.5M", "R$")]
    public void The_first_amount_names_the_currency(string s, string sym)
    {
        Assert.Equal(sym, ContractPlan.ParseMoney(s).Sym);
    }

    // The club page takes the sign from the first of its key people whose value has one
    [Fact]
    public void A_club_whose_captain_is_not_for_sale_has_its_transfers_in_pounds()
    {
        string sym = null;
        foreach (string s in new[] { "Not for Sale", "Not for Sale", "\u00a37M - \u00a38.4M" }) sym ??= ContractPlan.ParseMoney(s).Sym;
        Assert.Equal("\u00a3156M", TransferPlan.Money(156e6, sym ?? "\u00a3"));
        Assert.Equal("\u00a3", TransferPlan.Scale(new List<TransferPlan.Deal>(), "Not for Sale", "").Sym);
    }

    [Fact]
    public void Units_a_year()
    {
        Assert.Equal(52, ContractPlan.PerYear("p/w"));
        Assert.Equal(12, ContractPlan.PerYear("p/m"));
        Assert.Equal(1, ContractPlan.PerYear("p/a"));
        Assert.Equal(52, ContractPlan.PerYear("per week"));
        Assert.Equal(0, ContractPlan.PerYear(""));
    }

    [Fact]
    public void Factor_snaps_to_the_usual_ones_and_refuses_the_rest()
    {
        Assert.Equal(1, ContractPlan.Factor(12345, 12300));       // "£12.3K" for 12,345
        Assert.Equal(1.0 / 52, ContractPlan.Factor(52 * 12345, 12300), 9);   // a yearly number, a weekly text
        Assert.Equal(1000, ContractPlan.Factor(12.3, 12300));
        Assert.True(double.IsNaN(ContractPlan.Factor(100, 300)));   // 3: none of them
        Assert.True(double.IsNaN(ContractPlan.Factor(double.NaN, 300)));
        Assert.True(double.IsNaN(ContractPlan.Factor(0, 300)));
    }

    [Theory]
    [InlineData(850, "£850")]
    [InlineData(12500, "£12.5K")]
    [InlineData(450000, "£450K")]
    [InlineData(1250000, "£1.25M")]
    [InlineData(-3000, "-£3.0K")]
    public void Money_text(double v, string s)
    {
        Assert.Equal(s, ContractPlan.Money(v, "£"));
    }

    [Fact]
    public void Season_names()
    {
        Assert.Equal("2033/34", ContractPlan.SeasonName(0, 2034));
        Assert.Equal("2037/38", ContractPlan.SeasonName(4, 2034));
        Assert.Equal("2099/00", ContractPlan.SeasonName(0, 2100));
        Assert.Equal("This season", ContractPlan.SeasonName(0, 0));
        Assert.Equal("In 3 seasons", ContractPlan.SeasonName(3, 0));
    }

    private static double[] W(params double[] w) => w;

    [Fact]
    public void End_by_wages()
    {
        Assert.Equal(0, ContractPlan.EndByWages(W(1000, 0, 0, 0, 0)));
        Assert.Equal(2, ContractPlan.EndByWages(W(1000, 1100, 1200, 0, 0)));
        Assert.Equal(ContractPlan.Later, ContractPlan.EndByWages(W(1000, 1000, 1000, 1000, 1000)));
        Assert.Equal(-1, ContractPlan.EndByWages(W(1000, double.NaN, double.NaN, double.NaN, double.NaN)));   // not answered
        Assert.Equal(-1, ContractPlan.EndByWages(W(0, 0, 0, 0, 0)));   // no wage now
        Assert.Equal(1, ContractPlan.EndByWages(W(1000, 1000, 0, double.NaN, double.NaN)));   // the end comes before the gap
    }

    private static ContractPlan.Deal D(string name, string ends, params double[] w)
    {
        var d = new ContractPlan.Deal { Name = name, Ends = ends };
        for (int k = 0; k < w.Length; k++) d.Wage[k] = w[k];
        return d;
    }

    [Fact]
    public void Work_uses_the_wages_and_finds_the_season_from_the_contracts()
    {
        var deals = new List<ContractPlan.Deal>
        {
            D("A", "30/6/2034", 1000, 0, 0, 0, 0),           // ends this season (2033/34)
            D("B", "30/6/2036", 2000, 2000, 2500, 0, 0),     // ends 2035/36
            D("C", "30/6/2040", 500, 500, 500, 500, 500),    // runs past the table
        };
        var r = ContractPlan.Work(deals, 0, 1);
        Assert.Equal(2034, r.ThisEnd);
        Assert.Equal("contracts", r.ThisEndFrom);
        Assert.Equal(0, deals[0].EndSeason);
        Assert.Equal(2, deals[1].EndSeason);
        Assert.Equal(ContractPlan.Later, deals[2].EndSeason);
        Assert.Equal(new[] { 3500.0, 2500, 3000, 500, 500 }, r.Bill);
        Assert.Equal(new[] { 3, 2, 2, 1, 1 }, r.Under);
        Assert.Equal(new[] { 1, 0, 1, 0, 0 }, r.Ending);
        Assert.Equal(2, r.Agree);
        Assert.Equal(0, r.Disagree);
        Assert.True(double.IsNaN(deals[0].Shown[1]));
    }

    [Fact]
    public void Without_future_wages_the_date_decides_and_the_wage_is_carried()
    {
        var deals = new List<ContractPlan.Deal>
        {
            D("A", "30/6/2036", 1000, double.NaN, double.NaN, double.NaN, double.NaN),
            D("B", "Jun 2034", 800, double.NaN, double.NaN, double.NaN, double.NaN),
        };
        var r = ContractPlan.Work(deals, 2034, 1);   // the game's date: 2033/34
        Assert.Equal("game date", r.ThisEndFrom);
        Assert.Equal(2, deals[0].EndSeason);
        Assert.Equal(0, deals[1].EndSeason);
        Assert.Equal(new[] { 1000.0, 1000, 1000, double.NaN, double.NaN }, deals[0].Shown);
        Assert.True(deals[0].Carried[1] && deals[0].Carried[2] && !deals[0].Carried[0]);
        Assert.Equal(2, r.Carried);
        Assert.Equal(new[] { 1800.0, 1000, 1000, 0, 0 }, r.Bill);
        Assert.Equal(2, r.ByDate);
    }

    [Fact]
    public void A_contract_with_no_end_known_counts_this_season_only()
    {
        var deals = new List<ContractPlan.Deal> { D("A", "", 1000, double.NaN, double.NaN, double.NaN, double.NaN) };
        var r = ContractPlan.Work(deals, 0, 1);
        Assert.Equal(-1, deals[0].EndSeason);
        Assert.Equal(1, r.Unknown);
        Assert.Equal(new[] { 1, 0, 0, 0, 0 }, r.Under);
        Assert.Equal(new[] { 0, 0, 0, 0, 0 }, r.Ending);
    }

    [Fact]
    public void The_factor_turns_FM_numbers_into_money()
    {
        var deals = new List<ContractPlan.Deal> { D("A", "30/6/2034", 52000, 0, 0, 0, 0) };
        var r = ContractPlan.Work(deals, 2034, 1.0 / 52);
        Assert.Equal(1000, deals[0].Shown[0], 6);
        Assert.Equal(1000, r.Bill[0], 6);
    }

    [Fact]
    public void An_expired_date_counts_as_this_season()
    {
        var deals = new List<ContractPlan.Deal> { D("A", "30/6/2030", 1000, double.NaN, double.NaN, double.NaN, double.NaN) };
        ContractPlan.Work(deals, 2034, 1);
        Assert.Equal(0, deals[0].EndSeason);
    }

    [Fact]
    public void Order_is_soonest_end_then_wage_then_name()
    {
        var deals = new List<ContractPlan.Deal>
        {
            D("Z", "30/6/2036", 900, 900, 900, 0, 0),
            D("Y", "30/6/2034", 500, 0, 0, 0, 0),
            D("X", "30/6/2034", 700, 0, 0, 0, 0),
            D("W", "", 300, double.NaN, double.NaN, double.NaN, double.NaN),
            D("V", "30/6/2034", 700, 0, 0, 0, 0),
        };
        ContractPlan.Work(deals, 0, 1);
        deals.Sort(ContractPlan.Order);
        Assert.Equal(new[] { "V", "X", "Y", "Z", "W" }, deals.ConvertAll(d => d.Name).ToArray());
    }

    // 0.10.6: the run of 0.10.3 (Thu 6/10/2033) answered game.CurrentGameDate as FM's date struct
    [Fact]
    public void FMs_packed_game_date_is_read()
    {
        Assert.Equal((2033, 10, 6), ContractPlan.GameDate("GameDate { Data1 = 266540813, Type = FmdateSiDate }"));
        Assert.Equal((2033, 10), ContractPlan.ParseDate("GameDate { Data1 = 266540813, Type = FmdateSiDate }"));
        Assert.Equal(2034, ContractPlan.SeasonEnd(2033, 10));
        // 1 Jan and 31 Dec, a leap year's day 366
        Assert.Equal((2034, 1, 1), ContractPlan.GameDate($"GameDate {{ Data1 = {(2034L << 17) | (1 << 8)}, Type = FmdateSiDate }}"));
        Assert.Equal((2036, 12, 31), ContractPlan.GameDate($"GameDate {{ Data1 = {(2036L << 17) | (366 << 8) | 9}, Type = FmdateSiDate }}"));
        Assert.Equal((0, 0, 0), ContractPlan.GameDate($"GameDate {{ Data1 = {(2035L << 17) | (366 << 8)} }}"));   // 2035 has 365 days
        Assert.Equal((0, 0, 0), ContractPlan.GameDate("GameDate { Data1 = 0 }"));
        Assert.Equal((0, 0, 0), ContractPlan.GameDate("30/6/2036"));
        Assert.Equal((2036, 6), ContractPlan.ParseDate("30/6/2036"));
    }

    [Fact]
    public void The_contracts_date_wins_over_the_wages()
    {
        var deals = new List<ContractPlan.Deal>
        {
            D("A", "30/6/2036", 1000, 1000, 0, 0, 0),   // wages say 2034/35, FM's date says 2035/36
            D("B", "", 900, 900, 0, 0, 0),              // no date: the wages decide (2034/35)
        };
        var r = ContractPlan.Work(deals, 2034, 1);
        Assert.Equal(2, deals[0].EndSeason);
        Assert.Equal(1, deals[1].EndSeason);
        Assert.Equal(1, r.ByDate);
        Assert.Equal(1, r.ByWage);
        Assert.Equal(1, r.Disagree);
        Assert.Equal(new[] { 1000.0, 1000, 1000, double.NaN, double.NaN }, deals[0].Shown);   // the third season carried
    }
}
