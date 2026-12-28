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

    // ---- the columns at the widths the table really has ----

    // Everything FM lists, with the season's sums as on the picture of 28 Dec at 16:9 and the largest of them in a single month as well
    private static readonly string[] Names = { "Gate Receipts", "Season Tickets", "TV Revenue", "Merchandising", "Players Sold", "Prize Money", "Investments", "Interest", "Sponsorship", "Match Day Income", "Grants", "Fund Raising",
        "Affiliate Club", "Other", "Corporate Facilities Income", "Player Wages", "Bonuses", "Loyalty Bonuses", "Staff Wages", "Non-Football Costs", "Director Emoluments", "Transfer Expenditure", "Agent and Intermediary Fees",
        "Match Day Expenses", "Ground Maintenance", "League Fines", "Youth Setup", "Scouting Costs", "Dividends", "Tax" };
    private static readonly double[] Sums = { 7_514_816, 56_986_440, 58_491_050, 6_068_591, 12_979_382, 22_551_636, 29_441, 888_170, 155_000_000, 1_058_130, 194_232, 4_790_000, 0, 362_985, 805_833, 52_147_934, 15_068_673 };
    private static Kind[] Season => Names.Select((n, i) => K(n, Sums[i % Sums.Length])).ToArray();
    private static Kind[] Month => Names.Select((n, i) => K(n, i % 3 == 0 ? Sums[(i + 8) % Sums.Length] : Sums[i % Sums.Length] / 11)).ToArray();

    private static void WholeAndApart(System.Collections.Generic.List<Row> rows, float inside)
    {
        var c = Lay(inside); float room = inside - Clear;
        Assert.InRange(c.Stacked ? c.Total + c.Share + c.Change : c.Name + c.Total + c.Share + c.Change, 1, room + 0.01f);
        Assert.True(c.Name <= room + 0.01f && c.Name > 0 && c.Total > 0);
        void In(string text, float cell, float size, string what) => Assert.True(Wide(text, size) <= cell, $"{what} \"{text}\" at {size} is {Wide(text, size):0.0}, its place {cell:0.0} (table {inside})");
        foreach (var (h, w) in new[] { ("Total", c.Total), ("Share", c.Share), ("Change", c.Change) }) In(h, (w - c.Pad) / 1.06f, 12, "heading");
        if (!c.Stacked) In("Breakdown", (c.Name - c.Pad) / 1.06f, 12, "heading");
        foreach (var r in rows)
        {
            string total = c.Stacked ? r.Short : r.Total;
            In(r.Name, c.Name - c.Pad, Fit(r.Name, c.Name - c.Pad, c.NameSize), "name");
            In(total, c.Total - c.Pad, Fit(total, c.Total - c.Pad, c.Size), "total");
            In(Percent(r.Share), c.Share - c.Pad, Fit(Percent(r.Share), c.Share - c.Pad, c.Size), "share");
            In(Percent(r.Change), c.Change - c.Arrow - 2, Fit(Percent(r.Change), c.Change - c.Arrow - 2, c.Size), "change");
        }
    }

    // 161 inside at 16:9, 368 at 21:9 (pictures of 28 Dec). Month and Season have a period before to compare with, Last month and Last season have none
    [Theory]
    [InlineData(161, true)] [InlineData(368, false)]
    public void Nothing_lies_on_anything_else(float inside, bool stacked)
    {
        Assert.Equal(stacked, Lay(inside).Stacked);
        foreach (var (now, before) in new[] { (Month, Season), (Season, null), (Season, Month), (Month, null) }) WholeAndApart(Table(now, before, "£"), inside);
        WholeAndApart(Table(new[] { K("Agent and Intermediary Fees", 155_846_269) }, new[] { K("Tax", 5) }, "£"), inside);      // 100.0%, and 100.0% more
    }

    [Fact]
    public void Nor_at_any_other_width() { for (float w = 155; w < 700; w++) { WholeAndApart(Table(Month, Season, "£"), w); WholeAndApart(Table(Season, Month, "£"), w); } }

    [Fact]
    public void At_16_9_the_letters_stay_large_enough()
    {
        var c = Lay(161);
        Assert.All(Names, n => Assert.True(Fit(n, c.Name - c.Pad, c.NameSize) >= 11, n));
        Assert.All(Table(Season, Month, "£"), r => { Assert.Equal(11, Fit(r.Short, c.Total - c.Pad, c.Size)); Assert.Equal(11, Fit(Percent(r.Share), c.Share - c.Pad, c.Size)); Assert.Equal(11, Fit(Percent(r.Change), c.Change - c.Arrow - 2, c.Size)); });
    }

    // 21:9 keeps what was seen in FM: a line a row, 162 for the name
    [Fact]
    public void At_21_9_nothing_moved()
    {
        var c = Lay(368);
        Assert.Equal((162f, 92f, 46f, 56f, 13f, 4f, 13f, 13f, 20f), (c.Name, c.Total, c.Share, c.Change, c.Arrow, c.Pad, c.NameSize, c.Size, c.High));
    }

    [Fact]
    public void Short_amounts_under_the_name()
    {
        Assert.Equal(new[] { "£56.98M", "£805K", "£0", "£155M" }, Table(new[] { K("a", 56_986_440), K("b", 805_833), K("c", 0), K("d", 155_000_000) }, null, "£").Select(x => x.Short));
        Assert.Equal("€2.1M", Table(new[] { K("a", 1_803_967, "€2.1M") }, null, "€")[0].Short);
        Assert.Equal("-£5K", Table(new[] { K("a", 5000, "-£5,000") }, null, "£")[0].Short);
    }

    // In every period and at both shapes a heading begins where its figures begin, and no column moves when the period has none to compare with
    [Theory]
    [InlineData(161, true)] [InlineData(161, false)] [InlineData(368, true)] [InlineData(368, false)]
    public void Headings_stand_over_their_figures(float inside, bool since)
    {
        float[] Starts(System.Collections.Generic.List<(string Text, float Width)> l) => l.Select((_, i) => l.Take(i).Sum(x => x.Width)).ToArray();
        var c = Lay(inside); var heads = Heads(c, "Breakdown", since); var at = Starts(heads);
        Assert.Equal(c.Stacked ? new[] { "Total", "Share" } : new[] { "Breakdown", "Total", "Share" }, heads.Select(x => x.Text).Take(c.Stacked ? 2 : 3));
        Assert.Equal(since, heads.Any(x => x.Text == "Change"));
        foreach (var r in Table(Season, since ? Month : null, "£"))
        {
            var f = Figures(c, r, since);
            Assert.Equal(at, Starts(f));
            Assert.Equal(c.Stacked ? r.Short : r.Total, f[heads.FindIndex(x => x.Text == "Total")].Text);
            Assert.Equal(Percent(r.Share), f[heads.FindIndex(x => x.Text == "Share")].Text);
        }
        int same = c.Stacked ? 2 : 3;
        Assert.Equal(at.Take(same), Starts(Heads(c, "Breakdown", !since)).Take(same));
    }

    // How wide our labels come out on the pictures of 28 Dec at 16:9 (1.142 px a unit)
    [Theory]
    [InlineData("£155,000,000", 13, 84)] [InlineData("£56,986,440", 13, 79)] [InlineData("46.9%", 13, 38)] [InlineData("Agent and Intermediary Fees", 10, 131)]
    public void Widths_are_those_of_the_picture(string s, float size, float seen) => Assert.InRange(Wide(s, size), seen - 1, seen + 3);
}
