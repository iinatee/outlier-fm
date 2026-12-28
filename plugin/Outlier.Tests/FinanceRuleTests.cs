using System.Linq;
using Outlier;
using Xunit;
using static Outlier.FinanceRule;

namespace Outlier.Tests;

public class FinanceRuleTests
{
    private static Kind K(string name, double v, string said = null) => new(name, v, said ?? "£" + v.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture));

    // The playtest of 28 Dec: FM's own "Other" is the fourth largest of the season, so the rest may not be called that as well
    [Fact]
    public void Other_stands_once_in_the_ring()
    {
        var items = new[] { K("Player Wages", 51e6), K("Tax", 20e6), K("Bonuses", 14e6), K("Other", 9_888_411), K("Transfer Expenditure", 8e6), K("Staff Wages", 7e6), K("Loan", 0), K("Scouting", 3e6), K("Ground Maintenance", 1e6) };
        var (named, left, smaller) = Ring(Items(items));
        Assert.Equal(new[] { "Player Wages", "Tax", "Bonuses", "Other", "Transfer Expenditure" }, named.Select(x => x.Name));
        Assert.Equal(11e6, left); Assert.Equal(3, smaller);
        Assert.Equal("3 smaller items", Smaller(smaller));
    }

    [Fact]
    public void Six_items_each_have_their_own_slice()
    {
        var (named, left, smaller) = Ring(Enumerable.Range(1, 6).Select(i => K("Item " + i, i * 1000)).Append(K("Nothing", 0)));
        Assert.Equal(6, named.Count); Assert.Equal("Item 6", named[0].Name); Assert.Equal(0, left); Assert.Equal(0, smaller);
        Assert.Equal(2, Ring(Enumerable.Range(1, 7).Select(i => K("Item " + i, i * 1000))).Smaller);      // never one alone
    }

    [Fact]
    public void A_total_is_not_an_item()
    {
        Assert.Equal(2, Items(new[] { K("Wages", 10), K("Tax", 5), K("Total Expenditure", 15) }).Count);
        Assert.Equal(new[] { "Wages", "Tax", "Rent" }, Items(new[] { K("Wages", 100000), K("Tax", 50000), K("All", 170000), K("Rent", 20000) }).Select(x => x.Name));
        Assert.Equal(3, Items(new[] { K("Sponsorship", 170_000), K("Tax", 100_000), K("Rent", 60_000) }).Count);      // half of it, not the sum
        Assert.Single(Items(new[] { K("", 3), K("Wages", 10) }));      // a row whose name wasn't answered
    }

    // This month as FM's own table has it, in the picture of 28 Dec: 7.4%, 53.6%, 13.9%, 16.5%
    [Fact]
    public void The_table_says_what_FMs_says()
    {
        var now = new[] { K("Gate Receipts", 805_833), K("Season Tickets", 0), K("TV Revenue", 5_864_463), K("Merchandising", 1_522_255), K("Players Sold", 26_266), K("Prize Money", 1_803_967), K("Interest", 204_176), K("Match Day Income", 121_264), K("Further down", 593_000) };
        var rows = Table(now, null, "£");
        Assert.Equal(now.Select(x => x.Name), rows.Select(x => x.Name));
        Assert.Equal(new[] { "£805,833", "£0", "£5,864,463", "£1,522,255", "£26,266", "£1,803,967" }, rows.Take(6).Select(x => x.Total));
        Assert.Equal(new[] { "7.4%", "0.0%", "53.6%", "13.9%", "0.2%", "16.5%", "1.9%", "1.1%" }, rows.Take(8).Select(x => Percent(x.Share)));
        Assert.All(rows, x => { Assert.Equal("-", Percent(x.Change)); Assert.Equal(0, Way(x.Change)); });
    }

    [Fact]
    public void Change_is_that_of_the_share()
    {
        var rows = Table(new[] { K("Wages", 60), K("Tax", 40), K("New", 0) }, new[] { K("Wages", 100), K("Tax", 100) }, "£");
        Assert.Equal(new[] { "10.0%", "-10.0%", "0.0%" }, rows.Select(x => Percent(x.Change)));
        Assert.Equal(new[] { 1, -1, 0 }, rows.Select(x => Way(x.Change)));
        Assert.True(double.IsNaN(Table(new[] { K("Wages", 60) }, new[] { K("Wages", 0) }, "£")[0].Change));      // nothing in the period before
    }

    [Theory]
    [InlineData(0.00049, "0.0%", 0)] [InlineData(-0.00049, "0.0%", 0)] [InlineData(0.0006, "0.1%", 1)] [InlineData(-0.259, "-25.9%", -1)] [InlineData(1, "100.0%", 1)]
    public void Percents(double x, string says, int way) { Assert.Equal(says, Percent(x)); Assert.Equal(way, Way(x)); }

    [Fact]
    public void Money_of_FMs_own_and_of_another_currency()
    {
        // short texts, cut: still the pound
        Assert.Equal(1, Rate(new[] { K("a", 1_803_967, "£1.8M"), K("b", 805_833, "£805K") }));
        Assert.Equal("£1,803,967", Table(new[] { K("a", 1_803_967, "£1.8M") }, null, "£")[0].Total);
        // euros: FM's own text, since a rate read from it isn't exact
        Assert.Equal("€2.1M", Table(new[] { K("a", 1_803_967, "€2.1M") }, null, "€")[0].Total);
        Assert.Equal("-£5,000", Table(new[] { K("a", 5000, "-£5,000") }, null, "£")[0].Total);
        Assert.True(double.IsNaN(Rate(new[] { K("a", 0, "£0") })));
        Assert.Equal("£0", Table(new[] { K("a", 0, "£0") }, null, "£")[0].Total);
        Assert.Empty(Table(System.Array.Empty<Kind>(), null, "£"));
    }
}
