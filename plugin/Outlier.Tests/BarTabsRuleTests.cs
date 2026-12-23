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
    [InlineData(600f, BarTabsRule.Least)]
    public void AllSevenEndBeforeSearch(float room, float side)
    {
        Assert.Equal(side, BarTabsRule.SideFor(Hub, 7, room));
        if (side > BarTabsRule.Least) Assert.True(Hub + 14 * side <= room);
    }

    [Theory]
    [InlineData(float.NaN, 900f)]
    [InlineData(Hub, float.NaN)]
    [InlineData(0f, 0f)]
    public void NothingMovesBeforeTheBarIsLaidOut(float words, float room) => Assert.Equal(BarTabsRule.Side, BarTabsRule.SideFor(words, 7, room));
}
