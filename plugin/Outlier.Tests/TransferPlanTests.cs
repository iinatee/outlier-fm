using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;
using static Outlier.TransferPlan;

public class TransferPlanTests
{
    // Roda, 2033/34: the arrivals of the owner's screenshot (22 Dec 2026), with FM's own headings "£243M" and "£245M"
    private static readonly double[] Fees = { 4.6e6, 67e6, 4.1e6, 5.75e6, 14e6, 0, 12.5e6, 57e6, 78e6 };
    private static List<Deal> Roda()
    {
        var l = Fees.Select((f, i) => new Deal { In = true, Order = i, Fee = f }).ToList();
        l.Add(new Deal { Order = 0, Fee = 150e6, Profit = 100e6, Name = "A" });
        l.Add(new Deal { Order = 1, Fee = 95e6, Profit = -4e6, Name = "B" });
        l.Add(new Deal { Order = 2, Loan = true, Fee = -1, Profit = 0, Name = "C" });
        return l;
    }

    [Theory]
    [InlineData("Transfers Out (58)", 58)]
    [InlineData("Transfers In (0)", 0)]
    [InlineData("Transferts (1,204)", 1204)]
    [InlineData("Transfers In", -1)]
    [InlineData("", -1)]
    [InlineData(null, -1)]
    public void The_count_is_read_from_FMs_heading(string s, int n) => Assert.Equal(n, Count(s));

    [Theory]
    [InlineData("GameDate { Data1 = 266540813, Type = FmdateSiDate }", 2033, 10, 6)]
    [InlineData("9/7/2033", 2033, 7, 9)]
    [InlineData("31/8/33", 2033, 8, 31)]
    [InlineData("2033-08-31", 2033, 8, 31)]
    [InlineData("31/2/2033", 0, 0, 0)]
    [InlineData("soon", 0, 0, 0)]
    [InlineData("", 0, 0, 0)]
    public void A_date_is_read_as_FM_gives_it(string s, int y, int m, int d) => Assert.Equal((y, m, d), DateOf(s));

    [Fact]
    public void A_date_is_shown_short()
    {
        Assert.Equal("9/7/33", DateText(new Deal { Date = (2033, 7, 9) }));
        Assert.Equal("July", DateText(new Deal { DateText = "July" }));
    }

    [Fact]
    public void Deals_go_to_their_lists()
    {
        Assert.Equal(Part.In, new Deal { In = true, Loan = true }.Part);
        Assert.Equal(Part.Loan, new Deal { Loan = true }.Part);
        Assert.Equal(Part.Sold, new Deal().Part);
    }

    [Theory]
    [InlineData(double.NaN, double.NaN, "-")]
    [InlineData(0, 0, "-")]
    [InlineData(0, 3, "0 (3)")]
    [InlineData(7, 1, "7 (1)")]
    [InlineData(9, 0, "9")]
    [InlineData(9, double.NaN, "9")]
    public void Appearances_read_as_FMs(double a, double s, string t) => Assert.Equal(t, Apps(new Deal { Apps = a, Subs = s }));

    [Theory]
    [InlineData(5.75e6, "£5.75M")]
    [InlineData(38.5e6, "£38.5M")]
    [InlineData(67e6, "£67M")]
    [InlineData(242.95e6, "£243M")]
    [InlineData(400e3, "£400K")]
    [InlineData(999.9e3, "£1M")]
    [InlineData(1.25e9, "£1.25BN")]
    [InlineData(850, "£850")]
    [InlineData(0, "£0")]
    [InlineData(-3.5e6, "-£3.5M")]
    public void Money_has_three_figures(double v, string t) => Assert.Equal(t, Money(v, "£"));

    [Fact]
    public void A_fee_says_what_it_is()
    {
        Assert.Equal("On loan", Fee(new Deal { Loan = true, Fee = 5e6 }, 1, "£"));
        Assert.Equal("Undisclosed", Fee(new Deal { Fee = Undisclosed }, 1, "£"));
        Assert.Equal("Nominal", Fee(new Deal { Fee = Nominal }, 1, "£"));
        Assert.Equal("£0", Fee(new Deal { Fee = 0 }, 1, "£"));
        Assert.Equal("€4M", Fee(new Deal { Fee = 4 }, 1e6, "€"));
        Assert.Equal("-", Fee(new Deal(), 1, "£"));
    }

    [Theory]
    [InlineData("0", "")]
    [InlineData("1", "F")]
    [InlineData("6", "C+")]
    [InlineData("12", "A+")]
    [InlineData("13", "")]
    [InlineData("B-", "B-")]
    [InlineData("SI.Core.Thing", "")]
    [InlineData(null, "")]
    public void Grades_are_FMs(string s, string g) => Assert.Equal(g, Grade(s));

    [Fact]
    public void The_sums_come_from_FMs_headings()
    {
        var all = Roda();
        Assert.Equal((1.0, "£", true), Scale(all, "£243M", "£245M"));
        foreach (var d in all) if (d.Fee > 0) d.Fee /= 1000;   // were FM's numbers in thousands
        Assert.Equal((1000.0, "£", true), Scale(all, "£243M", "£245M"));
        Assert.Equal((1.0, "£", false), Scale(new List<Deal>(), "", ""));
        Assert.Equal("+£2M", Balance("£243M", "£245M", "£"));
        Assert.Equal("-£7.9M", Balance("£12.5M", "£4.6M", "£"));
        Assert.Equal("£0", Balance("£0", "£0", "£"));
        Assert.Equal("", Balance("", "£245M", "£"));
        Assert.Equal("+£96M", Profit(all, 1, "£"));
        Assert.Equal("", Profit(all.Where(d => d.In), 1, "£"));
    }

    private static string Names(IEnumerable<Deal> l) => string.Join(" ", l.Select(d => d.Name.Split(' ')[0]));

    [Fact]
    public void A_list_sorts_by_any_column()
    {
        var l = new List<Deal>
        {
            new() { Order = 0, Name = "Ann Zed", Club = "Örebro", Date = (2033, 8, 1), Rating = 6.9, Fee = 5, Apps = 2, Subs = 1, Age = 20 },
            new() { Order = 1, Name = "Bob Yard", Club = "", Date = (2033, 7, 9), Rating = double.NaN, Fee = Undisclosed, Apps = 2, Age = 18 },
            new() { Order = 2, Name = "Cy Ålund", Club = "Oldham", Date = (2033, 7, 9), Rating = 7.2, Fee = 9, Apps = 1, Subs = 9 },
        };
        Assert.Equal("Bob Cy Ann", Names(Sorted(l, Col.Date, false)));   // the same day: FM's order
        Assert.Equal("Ann Bob Cy", Names(Sorted(l, Col.Date, true)));
        Assert.Equal("Cy Bob Ann", Names(Sorted(l, Col.Player, false)));
        Assert.Equal("Cy Ann Bob", Names(Sorted(l, Col.Club, false)));   // no club: last
        Assert.Equal("Ann Cy Bob", Names(Sorted(l, Col.Club, true)));
        Assert.Equal("Cy Ann Bob", Names(Sorted(l, Col.Rating, true)));
        Assert.Equal("Ann Cy Bob", Names(Sorted(l, Col.Rating, false)));
        Assert.Equal("Cy Ann Bob", Names(Sorted(l, Col.Fee, true)));
        Assert.Equal("Ann Bob Cy", Names(Sorted(l, Col.Apps, true)));
        Assert.Equal("Bob Ann Cy", Names(Sorted(l, Col.Age, false)));
        Assert.True(DownFirst(Col.Goals));
        Assert.False(DownFirst(Col.Date));
    }

    [Fact]
    public void At_21_9_every_column_is_shown_with_room_for_the_names()
    {
        var (left, right) = Sides(1845, 51, true);
        var a = Columns(left, true, true);
        var b = Columns(right, false, true);
        Assert.Equal(10, a.Count);
        Assert.Equal(9, b.Count);
        Assert.True(a.First(c => c.Col == Col.Player).Width >= 210);
        Assert.True(a.First(c => c.Col == Col.Club).Width >= 175);
        Assert.True(b.First(c => c.Col == Col.Player).Width >= 205);
        Assert.True(b.First(c => c.Col == Col.Club).Width >= 160);
        Assert.Equal((double)(left - PadL - PadR), a.Sum(c => c.Width), 1);
        Assert.Equal((double)(right - PadL - PadR), b.Sum(c => c.Width), 1);
        Assert.Equal(new[] { Col.Date, Col.Player, Col.Age, Col.Position, Col.Club, Col.Apps, Col.Goals, Col.Assists, Col.Rating, Col.Fee }, a.Select(c => c.Col));
    }

    [Fact]
    public void Beside_the_main_page_list_nothing_is_lost_with_loans_and_only_the_age_without()
    {
        var (left, right) = Sides(1656, 51, true);
        Assert.Equal(10, Columns(left, true, true).Count);
        Assert.Equal(9, Columns(right, false, true).Count);
        (left, _) = Sides(1656, 51, false);
        var n = Columns(left, true, true).Select(c => c.Col).ToList();
        Assert.Equal(9, n.Count);
        Assert.DoesNotContain(Col.Age, n);
    }

    [Fact]
    public void Without_loans_both_sides_have_a_fee_and_every_column()
    {
        var (left, right) = Sides(1845, 51, false);
        Assert.Equal(left, right);
        Assert.Equal(10, Columns(left, true, true).Count);
    }

    [Fact]
    public void Narrow_lists_lose_the_least_needed_columns_and_old_seasons_the_figures()
    {
        var n = Columns(640, true, true).Select(c => c.Col).ToList();
        Assert.DoesNotContain(Col.Age, n);
        Assert.Contains(Col.Player, n);
        Assert.Contains(Col.Fee, n);
        Assert.Contains(Col.Rating, n);
        Assert.Equal(new[] { Col.Date, Col.Player, Col.Age, Col.Position, Col.Club, Col.Fee }, Columns(969, true, false).Select(c => c.Col));
    }

    [Theory]
    [InlineData(712, 9, 15, 9, 7)]     // Roda now: every arrival, and seven sales to scroll
    [InlineData(712, 3, 4, 3, 4)]      // a quiet season: both whole
    [InlineData(712, 0, 40, 1, 15)]    // no arrivals: one line that says so
    [InlineData(712, 30, 30, 9, 7)]
    [InlineData(712, 30, 2, 14, 2)]
    [InlineData(100, 5, 5, 1, 1)]
    public void Two_lists_share_the_height_in_whole_rows(float h, int top, int bottom, int t, int b) =>
        Assert.Equal((t * RowH, b * RowH), Heights(h, top, bottom));

    [Fact]
    public void One_list_takes_whole_rows()
    {
        Assert.Equal(19 * RowH, Height(712, 43));
        Assert.Equal(4 * RowH, Height(712, 4));
        Assert.Equal(RowH, Height(712, 0));
    }

    [Theory]
    [InlineData(0f, 0f, 0)]
    [InlineData(33.9f, 0f, 0)]
    [InlineData(34f, 0f, 1)]
    [InlineData(10f, 340f, 10)]
    [InlineData(150f, 0f, -1)]     // under the last of four rows
    [InlineData(-1f, 0f, -1)]
    [InlineData(float.NaN, 0f, -1)]
    public void The_row_under_the_mouse(float y, float scrolled, int row) => Assert.Equal(row, RowAt(y, scrolled, scrolled > 0 ? 43 : 4));
}
