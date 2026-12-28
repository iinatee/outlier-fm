using System.Collections.Generic;
using System.IO;
using System.Linq;
using Outlier;
using Xunit;

public class OwnRuleTests
{
    private static OwnRule.Book Book() => OwnRule.Read(File.ReadAllText(Path.Combine(System.AppContext.BaseDirectory, "views.txt")));

    [Fact]
    public void ReadsTheViewsAndHeadings()
    {
        var b = Book();
        Assert.Equal(14, b.Views.Count);
        Assert.Equal(14, b.Views.Select(v => v.Fm).Distinct().Count());        // one of FM's words each, or two views would get one name
        Assert.Equal("Centre-backs", b.View(24883));
        Assert.Equal("Tackle %", b.Head(24883, "chalkboard-stats-tackle-completion-ratio"));
        Assert.Null(b.Head(24883, "age"));
        Assert.Null(b.Head(0, "chalkboard-stats-tackle-completion-ratio"));    // a saved view keeps FM's headings
        Assert.Equal("Time left", b.Head(0, "olr-time-left"));                 // but FM has none for ours
        Assert.Null(b.Head(0, null));
    }

    [Fact]
    public void KnowsTheMenuByItsViews()
    {
        var b = Book(); var fm = b.Views.Select(v => "fm " + v.Name).ToList();
        Assert.True(OwnRule.IsViews(fm.Append("Nate Scouting").ToList(), b, fm));
        Assert.True(OwnRule.IsViews(b.Views.Select(v => v.Name).ToList(), b, fm));
        Assert.False(OwnRule.IsViews(new List<string> { fm[0], fm[6], fm[3], "", "Contract", "Coaching" }, b, fm));
        Assert.False(OwnRule.IsViews(new List<string>(), b, fm));
        // FM's own list on the shortlist: the same words but for those only ours has
        Assert.False(OwnRule.IsViews(fm.Where(f => f is not ("fm Transfers" or "fm Prospects" or "fm Scouting")).ToList(), b, fm));
        Assert.True(OwnRule.IsViews(fm.Concat(Enumerable.Range(0, 20).Select(i => "Mine " + i)).ToList(), b, fm));
    }

    [Theory]
    [InlineData("0.34", 0.34)] [InlineData("0,34", 0.34)] [InlineData("0,345", 0.345)] [InlineData("1,234", 1234)] [InlineData("1.234.567", 1234567)]
    [InlineData("1,234.5", 1234.5)] [InlineData("1.234,5", 1234.5)] [InlineData("-0.12", -0.12)] [InlineData("7", 7)] [InlineData("1 250 000", 1250000)]
    public void ReadsFigures(string t, double v) => Assert.Equal(v, OwnRule.Figure(t), 6);

    [Theory]
    [InlineData("")] [InlineData(null)] [InlineData("-")] [InlineData("N/A")] [InlineData("[%fraction#1-1.2]")]
    public void NoFigure(string t) => Assert.True(double.IsNaN(OwnRule.Figure(t)));

    [Fact]
    public void AddsAsShown()
    {
        Assert.Equal("0.34", OwnRule.Sum("0.21", "0.13").Text);
        Assert.Equal("0.00", OwnRule.Sum("0.00", "0.00").Text);
        Assert.Equal("-", OwnRule.Sum("0.21", "").Text);
    }

    [Theory]
    [InlineData("5|5", "8|8", "+1.5 stars")] [InlineData("4|6", "8|10", "+2 stars")] [InlineData("6|6", "8|8", "+1 star")] [InlineData("6|6", "6|7", "+0.25 stars")]
    [InlineData("13|13", "18|20", "+3 stars")] [InlineData("14|14", "17|19", "+2 stars")] [InlineData("8|8", "18|20", "-")] [InlineData("9|12", "18|20", "+4 stars")]
    [InlineData("7|7", "7|7", "At peak")] [InlineData("7|7", "6|7", "At peak")] [InlineData("0|0", "8|8", "-")] [InlineData("", "8|8", "-")] [InlineData("6|6", "-1|-1", "-")]
    public void RoomToGrow(string now, string later, string says) => Assert.Equal(says, OwnRule.Grow(now, later).Text);

    [Theory]
    [InlineData("£1,250,000", 1250000, "£", "", 0)] [InlineData("£1.3K p/w", 1300, "£", "", 52)] [InlineData("€45K p/a", 45000, "€", "", 1)]
    [InlineData("£12.5M", 12500000, "£", "", 0)] [InlineData("1.250.000 kr", 1250000, "", "kr", 0)] [InlineData("£850 p/w", 850, "£", "", 52)]
    [InlineData("R$2,000 p/m", 2000, "R$", "", 12)] [InlineData("£1.2bn", 1.2e9, "£", "", 0)] [InlineData("£0", 0, "£", "", 0)]
    public void ReadsMoney(string t, double v, string before, string after, double year)
    {
        var m = OwnRule.Parse(t);
        Assert.Equal(v, m.Value, 3); Assert.Equal(before, m.Before); Assert.Equal(after, m.After); Assert.Equal(year, m.Year);
    }

    [Theory]
    [InlineData("£1M - £2M")] [InlineData("Not for sale")] [InlineData("")] [InlineData(null)] [InlineData("-")]
    public void NoMoney(string t) => Assert.False(OwnRule.Parse(t).Known);

    [Theory]
    [InlineData(850, "£850")] [InlineData(1250, "£1.25K")] [InlineData(12500, "£12.5K")] [InlineData(112_400, "£112K")] [InlineData(999_600, "£999K")]
    [InlineData(1_750_000, "£1.75M")] [InlineData(12_540_000, "£12.5M")] [InlineData(1_200_000_000, "£1.2BN")]
    public void WritesMoneyShort(double v, string says) => Assert.Equal(says, OwnRule.Short(v, OwnRule.Parse("£1")));

    [Fact]
    public void WageDemand()
    {
        Assert.Equal("£1.3K - £1.9K", OwnRule.Demand("£1.3K p/w", "£1.9K p/w").Text);
        Assert.Equal("£1.9K", OwnRule.Demand("£1.9K p/w", "£1.9K p/w").Text);
        Assert.Equal("£1.9K", OwnRule.Demand("", "£1.9K p/w").Text);
        Assert.Equal("-", OwnRule.Demand("", "").Text);
        Assert.Equal("-", OwnRule.Demand("£0 p/w", "£0 p/w").Text);
    }

    [Fact]
    public void FirstYearCost()
    {
        Assert.Equal("£1.59M", OwnRule.Cost("£1,500,000|£1,400,000", "£1.9K p/w", "£1K p/w").Text);              // 1,500,000 + 52 x 1,900
        Assert.Equal("£1.49M", OwnRule.Cost("£0|£1,400,000", "£1.9K p/w", "£1K p/w").Text);                      // no price: the top of the range
        Assert.Equal("£1.55M", OwnRule.Cost("£1,500,000|£1,400,000", "", "£1K p/w").Text);                      // no demand: what he has now
        Assert.Equal("£1.52M", OwnRule.Cost("£1,500,000|£1,400,000", "£23,000 p/a", "£19,000 p/a").Text);       // wages shown by the year
        Assert.Equal("£1.01M", OwnRule.Cost("(£1)|£1.01M", "-", "£55 p/w").Text);                                // no price, as FM writes it (0.21.0: "(£2.86K )")
        Assert.Equal("-", OwnRule.Cost("(£1)|(£1)", "-", "£55 p/w").Text);
        Assert.Equal("-", OwnRule.Cost("£0|£0", "£1.9K p/w", "").Text);
        Assert.Equal("-", OwnRule.Cost("£1,500,000|£1,400,000", "", "").Text);
        Assert.Equal("-", OwnRule.Cost("", "£1.9K p/w", "").Text);
    }

    [Theory]
    [InlineData("2 years, 3 months", "2 yrs 3 mths", "Plain")] [InlineData("1 year", "1 year", "Warn")] [InlineData("11 months", "11 months", "Warn")]
    [InlineData("6 months", "6 months", "Bad")] [InlineData("1 year 1 month", "1 yr 1 mth", "Plain")] [InlineData("12 days", "12 days", "Bad")]
    [InlineData("3 weeks, 2 days", "3 weeks", "Bad")] [InlineData("Dos temporadas", "Dos temporadas", "Plain")] [InlineData("", "-", "Soft")] [InlineData("N/A", "-", "Soft")]
    [InlineData("2 yrs 3 mths", "2 yrs 3 mths", "Plain")]
    [InlineData("3 years, 83 days", "3 yrs 2 mths", "Plain")] [InlineData("1 year, 264 days", "1 yr 8 mths", "Plain")] [InlineData("264 days", "8 months", "Warn")]
    [InlineData("1 year, 5 days", "1 year", "Warn")] [InlineData("200 days", "6 months", "Bad")] [InlineData("1 month, 3 days", "1 month", "Bad")]
    public void TimeLeft(string t, string says, string tone)
    {
        var s = OwnRule.TimeLeft(t); Assert.Equal(says, s.Text); Assert.Equal(tone, s.Tone.ToString());
        if (says != "-") Assert.Equal(s, OwnRule.TimeLeft(s.Text));                                           // what it wrote is read again after a change of view
    }

    [Theory]
    [InlineData("£5,750,000", "£5.75M")] [InlineData("£19,500,000", "£19.5M")] [InlineData("£5.75M", "£5.75M")] [InlineData("N/A", "-")] [InlineData("-", "-")]
    [InlineData("Not for sale", "Not for sale")] [InlineData("£1.5K p/w", "£1.5K p/w")]
    public void Amounts(string t, string says) => Assert.Equal(says, OwnRule.Amount(t).Text);

    [Theory]
    [InlineData("6.04", "6.04")] [InlineData("1.1", "1.10")] [InlineData("0", "0.00")] [InlineData("-1.89", "-1.89")] [InlineData("-0.001", "0.00")] [InlineData("-", "-")]
    public void TwoDecimals(string t, string says) => Assert.Equal(says, OwnRule.Two(t));

    [Theory]
    [InlineData("37", "37%")] [InlineData("37%", "37%")] [InlineData("0", "0%")] [InlineData("-", "-")] [InlineData("0.71", "0.71")] [InlineData("", "")]
    public void Shares(string t, string says) => Assert.Equal(says, OwnRule.Share(t));

    [Fact]
    public void CountsAndAreas()
    {
        Assert.Equal("None", OwnRule.Clubs("0").Text); Assert.Equal("3", OwnRule.Clubs("3").Text); Assert.Equal("None", OwnRule.Clubs("None").Text);
        Assert.Equal(OwnRule.Tone.Bad, OwnRule.Missed("22%").Tone); Assert.Equal(OwnRule.Tone.Plain, OwnRule.Missed("20%").Tone); Assert.Equal(OwnRule.Tone.Plain, OwnRule.Missed("").Tone);
        Assert.Equal(new OwnRule.Said("40%", OwnRule.Tone.Bad), OwnRule.Missed("40% missed")); Assert.Equal(new OwnRule.Said("0%", OwnRule.Tone.Plain), OwnRule.Missed("0% missed"));
        Assert.Equal(13, OwnRule.Area("13", "Defending")); Assert.Equal(14, OwnRule.Area("13.5", "")); Assert.Equal(13, OwnRule.Area("13,458", "")); Assert.Equal(20, OwnRule.Area("20", "20"));
        Assert.Equal(9, OwnRule.Area("", "9")); Assert.Equal(9, OwnRule.Area("9000", "9"));
        foreach (var no in new[] { "", null, "-", "0", "Defending", "fraction#1", "21", "13458" }) Assert.Equal(0, OwnRule.Area(no, no));
    }

    [Fact]
    public void The_list_says_how_a_column_stands()
    {
        var b = Book();
        Assert.Equal(new OwnRule.Stand(true, false, false), b.Stands["age"]);
        Assert.Equal(new OwnRule.Stand(true, false, true), b.Stands["expected-assists-per90"]);
        Assert.Equal(new OwnRule.Stand(false, false, true), b.Stands["scouted-best-role-ip"]);
        Assert.Equal(new OwnRule.Stand(false, true, false), b.Stands["transfer-value"]);
        Assert.Equal(new OwnRule.Stand(false, false, false, true), b.Stands["position"]);
        Assert.False(b.Stands.ContainsKey("personality"));
    }

    [Theory]
    [InlineData(100, 76, 104, 50, 1, -9)]              // FM's heading: 4 in, and room for the arrow at its right
    [InlineData(150, 114, 156, 75, 1.5, -9)]           // the same on a larger screen
    [InlineData(100, 76, 104, 68, 1, 0)]               // the whole column
    [InlineData(100, 76, 300, 50, 1, 0)]               // measured while the table moved: nothing is done
    [InlineData(100, 0, 104, 50, 1, 0)]
    [InlineData(100, 76, 104, float.NaN, 1, 0)]
    public void Figures_stand_under_the_middle_of_their_heading(float left, float width, float head, float headWidth, float unit, float by) =>
        Assert.Equal(by, OwnRule.Under(left, width, head, headWidth, unit));

    [Theory]
    [InlineData(150, 155, 14, 0)] [InlineData(183, 155, 14, 11.5)] [InlineData(156, 155, 14, 13.5)] [InlineData(400, 155, 14, 10)] [InlineData(0, 155, 14, 0)]
    [InlineData(183, float.NaN, 14, 0)] [InlineData(183, 155, 0, 0)]
    public void LongNamesStandWhole(float need, float room, float full, float size) => Assert.Equal(size, OwnRule.Fit(need, room, full));

    [Fact]
    public void A_round_ends_however_little_time_a_frame_has()
    {
        var r = new OwnRule.Round();
        int parts = 0, stood = 0, frames = 0;
        for (bool done = false; !done; frames++)
        {
            Assert.True(frames < 50);
            int time = 3;                                  // three columns a frame, of nineteen
            done = r.Go(19, (uint)(7 + frames), _ => { if (time-- == 0) return false; parts++; return true; }, () => { if (time <= 0) return false; stood++; return true; });
        }
        Assert.Equal((19, 1, 7u), (parts, stood, r.Ver));  // each once, and what changed since the first frame is looked at again
        Assert.False(r.Go(19, 80, i => i < 5, () => true));
        r.Drop();
        int from = -1;
        Assert.False(r.Go(19, 81, i => { from = i; return false; }, () => true));
        Assert.Equal((0, 81u), (from, r.Ver));
    }
}
