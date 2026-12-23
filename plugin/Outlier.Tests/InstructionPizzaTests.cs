using System;
using System.Linq;
using Xunit;

namespace Outlier.Tests;

// The pizza on a player's instructions fills its card (Nathan 23 Dec 16:02): 296 wide with 12 of the card's margin at either side, what the list leaves high
public class InstructionPizzaTests
{
    static readonly string[] Holding = { "Key passes", "Prog. passes", "Passes", "Pass %", "Pressures", "Poss. won", "Tackles", "Interceptions", "Headers won", "Header %" };
    static readonly string[] Back = { "xA", "Key passes", "Prog. passes", "Dribbles", "Crosses", "Pass %", "Pressures", "Poss. won", "Tackles", "Interceptions", "Headers won", "Header %" };

    static float Round(string[] names, float high) => PizzaLabels.Round(names, 10.5f, 320f, high, s => Sheet.Wide(s, 10.5f) * 0.93f, 4f);

    [Fact]
    public void ItIsHalfAsLargeAgainAsBefore()        // 57 in 0.15.0
    {
        Assert.InRange(Round(Holding, 232f), 80f, 92f);
        Assert.InRange(Round(Back, 218f), 78f, 85f);
    }

    [Fact]
    public void ItNeverOutgrowsALowCard() => Assert.InRange(Round(Holding, 150f), 40f, 51f);
}
