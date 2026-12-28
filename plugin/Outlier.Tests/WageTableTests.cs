using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;

// The wages page as drawn (screens/wages/v1-*): figures from the owner's 22 Dec pictures (Roda JC, 6/10/2033).
public class WageTableTests
{
    [Theory]
    [InlineData(1025012, "£1.03M")]
    [InlineData(517474, "£517K")]
    [InlineData(125000, "£125K")]
    [InlineData(75000, "£75K")]
    [InlineData(24500, "£24.5K")]
    [InlineData(17250, "£17.25K")]
    [InlineData(1300, "£1.3K")]
    [InlineData(10250, "£10.25K")]
    [InlineData(110, "£110")]
    [InlineData(40, "£40")]
    [InlineData(-5000, "-£5K")]
    [InlineData(999700, "£1.00M")]
    public void ShortAsDrawn(double v, string want) => Assert.Equal(want, WageTable.Short(v, "£"));

    [Theory]
    [InlineData(64684.25, "£64.7K")]
    [InlineData(6000, "£6K")]
    [InlineData(18610.8, "£18.6K")]
    [InlineData(1744.7, "£1.7K")]
    [InlineData(40, "£40")]
    public void Short1AsDrawn(double v, string want) => Assert.Equal(want, WageTable.Short1(v, "£"));

    [Fact]
    public void FullAndNotKnown()
    {
        Assert.Equal("£1,186,430", WageTable.Full(1186430, "£"));
        Assert.Equal("-", WageTable.Full(double.NaN, "£"));
        Assert.Equal("-", WageTable.Short(double.NaN, "£"));
        Assert.Equal("€12,000", WageTable.Full(12000, "€"));
    }

    [Theory]
    [InlineData(0.5048, -1, "50%")]
    [InlineData(0.0526, -1, "5.3%")]
    [InlineData(0.1157, -1, "12%")]
    [InlineData(0.1948, 1, "19.5%")]
    [InlineData(0.0037, 1, "0.4%")]
    public void Shares(double x, int d, string want) => Assert.Equal(want, WageTable.Pct(x, d));

    [Fact]
    public void AdvisedMaximum()
    {
        // Star Player: highest £125K, advised £130K -> 96%, near it; £5K of room
        double r = WageTable.OfAdvised(125000, 130000);
        Assert.Equal("96%", WageTable.Pct(r, 0));
        Assert.Equal(1, WageTable.Band(r));
        Assert.Equal(5000, WageTable.Room(125000, 130000));
        Assert.Equal(0, WageTable.Band(WageTable.OfAdvised(65000, 98000)));
        Assert.Equal(2, WageTable.Band(WageTable.OfAdvised(140000, 130000)));
        Assert.Equal(-1, WageTable.Band(WageTable.OfAdvised(1000, double.NaN)));
        Assert.True(double.IsNaN(WageTable.Room(double.NaN, 1000)));
        Assert.True(double.IsNaN(WageTable.OfAdvised(1000, 0)));
    }

    [Fact]
    public void PicksFmsRowProperties()
    {
        var names = new[] { "Name", "Quantity", "TotalBasicWage", "TotalBasicWagePercentage", "LowestBasicWage", "AverageBasicWage",
                            "HighestBasicWage", "AdvisedMaxBasicWage", "IsOverWages", "AdvisedMaxBasicWageText" };
        Assert.Equal("LowestBasicWage", WageTable.PickPath(names, "lowest"));
        Assert.Equal("AverageBasicWage", WageTable.PickPath(names, "average"));
        Assert.Equal("AdvisedMaxBasicWage", WageTable.PickPath(names, "advised"));
        Assert.Equal("HighestBasicWage", WageTable.PickPath(names, "highest"));
        // FM's own spellings
        Assert.Equal("AwarageBasicWage", WageTable.PickPath(new[] { "AwarageBasicWage", "Quantity" }, "average"));
        Assert.Equal("AdviceMaxBasicWage", WageTable.PickPath(new[] { "AdviceMaxBasicWage", "IsOverWages" }, "advised"));
        Assert.Null(WageTable.PickPath(new[] { "Name", "Quantity", "TotalBasicWage" }, "advised"));
        Assert.Null(WageTable.PickPath(null, "lowest"));
    }

    [Fact]
    public void Period()
    {
        Assert.Equal("week", WageTable.Period("All wages are expressed per week"));
        Assert.Equal("month", WageTable.Period("All wages are expressed per month"));
        Assert.Equal("", WageTable.Period("Alle Gehälter pro Woche"));
        Assert.Equal("p/w", WageTable.PerShort("week"));
        Assert.Equal("", WageTable.PerShort(""));
    }

    [Fact]
    public void BudgetAsDrawn()
    {
        var groups = new List<(string, int, double)> { ("Key players", 0, 517474), ("Rotation", 1, 334995), ("Back-ups", 2, 53900), ("Prospects", 3, 118643) };
        var parts = WageTable.Budget(groups, 1186430, 1313897);
        Assert.Equal(new[] { "Key players", "Rotation", "Back-ups", "Prospects", "Bonuses and other pay", "Left in the budget" }, parts.Select(p => p.Name));
        Assert.Equal(161418, parts[4].Value, 3);
        Assert.Equal(127467, parts[5].Value, 3);
        Assert.Equal("39.4%", WageTable.Pct(parts[0].Share, 1));
        Assert.Equal("12.3%", WageTable.Pct(parts[4].Share, 1));
        Assert.Equal("9.7%", WageTable.Pct(parts[5].Share, 1));
        // over the budget
        var over = WageTable.Budget(groups, 1400000, 1313897);
        Assert.Equal(WageTable.Over, over.Last().Index);
        Assert.Equal(86103, over.Last().Value, 3);
        Assert.Empty(WageTable.Budget(groups, double.NaN, 1313897));
    }

    [Fact]
    public void ContractSeasonsAsDrawn()
    {
        var people = new List<(string, double, string)>
        {
            ("Nicolò Capobianco", 125000, "30/6/2038"), ("José Amorim", 100000, "30/6/2038"), ("Renzo", 75000, "30/6/2037"),
            ("Mauricio Reyna", 65000, "30/6/2038"), ("Moise Vlad Paul", 60000, "30/6/2037"), ("Ivandro Flôr", 51000, "30/6/2036"),
            ("Thabiso Bartlett", 24500, "30/6/2038"), ("Yahzion Winklaar", 17300, "30/6/2038"),
        };
        var s = WageTable.Seasons(people);
        Assert.Equal(new[] { "2035/36", "2036/37", "2037/38" }, s.Select(x => x.Label));
        Assert.Equal("ends 30/6/2036", s[0].Ends);
        Assert.Equal(new[] { "Renzo", "Moise Vlad Paul" }, s[1].Names);
        Assert.Equal(135000, s[1].Wage);
        Assert.Equal(5, s[2].Count);
        // mixed ends in one season; no date
        var t = WageTable.Seasons(new List<(string, double, string)> { ("A", 1, "31/12/2036"), ("B", 2, "30/6/2037"), ("C", 3, "") });
        Assert.Equal(new[] { "2036/37", "Not known" }, t.Select(x => x.Label));
        Assert.Equal("ends by 30/6/2037", t[0].Ends);
        Assert.Equal("", t[1].Ends);
    }

    [Fact]
    public void YearsLeftAsDrawn()
    {
        var today = (2033, 10, 6);
        Assert.Equal("4.7", WageTable.YearsLeft(WageTable.Day("30/6/2038"), today).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal("2.7", WageTable.YearsLeft(WageTable.Day("30/6/2036"), today).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal((2038, 6, 30), WageTable.Day("30/6/2038"));
        Assert.Equal((2038, 6, 0), WageTable.Day("Jun 2038"));
        Assert.True(double.IsNaN(WageTable.YearsLeft(WageTable.Day(""), today)));
    }

    [Fact]
    public void TypesAndCommitted()
    {
        Assert.Equal(WageTable.TypeKey("Star Player"), WageTable.TypeKey(" star player "));
        Assert.Equal(WageTable.TypeKey("First-Choice Goalkeeper"), WageTable.TypeKey("First Choice Goalkeeper"));
        Assert.NotEqual(WageTable.TypeKey("Cup Goalkeeper"), WageTable.TypeKey("Domestic Cup Goalkeeper"));
        Assert.Equal("£16,259 a week more than now", WageTable.Committed(1202689, 1186430, "£", "week"));
        Assert.Equal("£1,000 less than now", WageTable.Committed(1000, 2000, "£", ""));
        Assert.Equal("", WageTable.Committed(double.NaN, 1, "£", "week"));
    }
}
