using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;

// 0.8.1 (WTS idea 12): the squad leader boards' ranking and layout.
public class LeadersTests
{
    private static Leaders.Entry E(string n, float v, float m = 900) => new() { Name = n, V = v, Minutes = m };

    [Fact]
    public void TopThreeByValueTiesToMoreMinutesThenName()
    {
        var list = new List<Leaders.Entry> { E("A", 0.3f, 500), E("B", 0.5f), E("C", 0.3f, 1200), E("D", float.NaN), E("E", float.PositiveInfinity), E("F", 0.3f, 1200) };
        var top = Leaders.Top(list, 3);
        Assert.Equal(new[] { "B", "C", "F" }, top.Select(e => e.Name));
    }

    [Fact]
    public void LowerIsBetterAndShortLists()
    {
        var list = new List<Leaders.Entry> { E("A", 3f), E("B", 1f) };
        Assert.Equal(new[] { "B", "A" }, Leaders.Top(list, 3, true).Select(e => e.Name));
        Assert.Empty(Leaders.Top(new List<Leaders.Entry>(), 3));
    }

    [Theory]
    [InlineData(8, 2252f, 260f, 8)]   // 21:9: all eight in one row
    [InlineData(8, 1627f, 260f, 4)]   // 16:9: five fit, so two rows of four
    [InlineData(8, 0f, 260f, 8)]
    [InlineData(8, 200f, 260f, 1)]
    public void BoardsARow(int n, float width, float need, int expected) => Assert.Equal(expected, Leaders.PerRow(n, width, need, 16f));
}
