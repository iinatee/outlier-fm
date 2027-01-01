using Outlier;
using Xunit;

namespace Outlier.Tests;

public class BarTabsRuleTests
{
    // Key Findings to Set Piece Analysis: 690 wide in FM's font, by its layout engine
    private const float Hub = 690f;

    [Theory]
    [InlineData(956f, 13f)]                  // Roda JC Kerkrade
    [InlineData(888f, 13f)]                  // Borussia Mönchengladbach
    [InlineData(844f, 11f)]                  // a club name that fills its room
    [InlineData(600f, BarTabsRule.Tightest)]
    public void AllSevenEndBeforeSearch(float room, float side)
    {
        Assert.Equal(side, BarTabsRule.SideFor(Hub, 7, room));
        if (side > BarTabsRule.Tightest) Assert.True(Hub + 14 * side <= room);
    }

    [Theory]
    [InlineData(float.NaN, 900f)]
    [InlineData(Hub, float.NaN)]
    [InlineData(0f, 0f)]
    public void NothingMovesBeforeTheBarIsLaidOut(float words, float room) => Assert.Equal(BarTabsRule.Side, BarTabsRule.SideFor(words, 7, room));

    // With an eighth, "Competition Analytics|Competition": 838 wide in full
    [Theory]
    [InlineData(942f, false)]                // Roda JC Kerkrade
    [InlineData(934f, false)]                // exactly enough
    [InlineData(933f, true)]
    [InlineData(874f, true)]                 // Borussia Mönchengladbach
    [InlineData(829f, true)]                 // a club name that fills its room
    [InlineData(float.NaN, false)]           // not laid out yet
    [InlineData(0f, false)]
    public void TheShortNameOnlyWhereTheRowDoesNotFit(float room, bool brief) => Assert.Equal(brief, BarTabsRule.Brief(838f, 8, room));

    [Theory]
    [InlineData("Competition Analytics|Competition", "Competition Analytics", "Competition")]
    [InlineData("Key Findings", "Key Findings", null)]
    [InlineData("Key Findings|", "Key Findings", null)]
    [InlineData("|Key", "|Key", null)]
    [InlineData("", "", null)]
    public void ANameMayBringAShortOne(string given, string full, string brief)
    {
        var (f, b) = BarTabsRule.Forms(given);
        Assert.Equal(full, f); Assert.Equal(brief, b);
    }

    // Nine with Over Time. Their widths by Outlier's own measure, set to what FM's engine gave for eight in full (838)
    [Fact]
    public void NineFitInBothShapes()
    {
        float W(string s) => Sheet.Wide(s, 14); int[] row = BarTabsRule.HubRow(true, true); Assert.Equal(new[] { 0, 1, 2, 3, 7, 4, 5, 6, 8 }, row); Assert.Equal(new[] { 0, 1, 2, 3, 4, 5, 6 }, BarTabsRule.HubRow(false, false));
        float to = 838f / System.Linq.Enumerable.Sum(row, p => p == 8 ? 0 : W(BarTabsRule.Forms(BarTabsRule.HubClose[p]).Full)), full = System.Linq.Enumerable.Sum(row, p => W(BarTabsRule.Forms(BarTabsRule.HubClose[p]).Full)) * to, brief = System.Linq.Enumerable.Sum(row, p => W(BarTabsRule.Forms(BarTabsRule.HubClose[p]) is { Short: { } s } ? s : BarTabsRule.HubClose[p])) * to;
        Assert.False(BarTabsRule.Brief(full, 9, 1421)); Assert.True(BarTabsRule.Brief(full, 9, 839)); Assert.True(brief + 18 * BarTabsRule.SideFor(brief, 9, 730) <= 730, $"{brief}"); Assert.True(BarTabsRule.SideFor(brief, 9, 730) >= BarTabsRule.Least, $"{brief}");
    }
}
