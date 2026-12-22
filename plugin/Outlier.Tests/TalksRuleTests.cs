using Outlier;
using Xunit;

namespace Outlier.Tests;

public class TalksRuleTests
{
    [Fact]
    public void TheFirstPageTurnedToIsATurnThoughFmNeverSaidWhichPageItOpenedOn()
    {
        Assert.True(TalksRule.Turn(-1, 1, held: false, onShow: false));    // the contract after the promises, 22 Dec: no table came
        Assert.True(TalksRule.Turn(0, 1, false, false));
        Assert.True(TalksRule.Turn(1, 0, false, false));
    }

    [Fact]
    public void ThePageOnShowIsNoTurn()
    {
        Assert.False(TalksRule.Turn(1, 1, false, true));      // FM says it again
        Assert.False(TalksRule.Turn(-1, 0, false, true));     // FM's first word of the page it opened on, a moment late
        Assert.False(TalksRule.Turn(-1, 0, true, false));     // the opening holds the page already
        Assert.False(TalksRule.Turn(0, -1, false, false));
    }

    [Theory]
    [InlineData(204f, 4)]    // the skin's heights (negotiation.uss): transfer, contract and staff, promises
    [InlineData(172f, 3)]
    [InlineData(267f, 6)]
    [InlineData(float.NaN, 1)]
    [InlineData(20f, 1)]
    public void RowsInThePlace(float height, int rows) => Assert.Equal(rows, TalksRule.Rows(height));

    [Fact]
    public void ThePlaceClosesUpForFewerRows()
    {
        Assert.True(float.IsNaN(TalksRule.Height(267f, 6)));
        Assert.True(float.IsNaN(TalksRule.Height(267f, 9)));
        Assert.Equal(168f, TalksRule.Height(267f, 3));
        Assert.Equal(3, TalksRule.Rows(TalksRule.Height(267f, 3)));   // and those rows still fit in it
        Assert.Equal(102f, TalksRule.Height(267f, 0));
    }

    // the verdict beside the table keeps the place high enough for its lines
    [Theory]
    [InlineData(204f, 4, 5, float.NaN)]
    [InlineData(204f, 1, 5, 202f)]
    [InlineData(172f, 1, 4, 169f)]
    [InlineData(267f, 5, 5, 234f)]
    [InlineData(267f, 2, 5, 202f)]
    public void ThePlaceKeepsRoomForTheVerdict(float room, int rows, int facts, float height)
    {
        float h = TalksRule.Height(room, rows, facts);
        Assert.Equal(height, h);
        float line = TalksRule.Fact(float.IsNaN(h) ? room : h, facts);
        Assert.InRange(line, 32.9f, 40f);
        Assert.True(TalksRule.Line + TalksRule.Head + facts * line <= (float.IsNaN(h) ? room : h) + 0.01f);
    }

    [Theory]
    [InlineData(1081f, 640f)]    // the transfer page at 21:9 (no minutes: 68 less to show)
    [InlineData(1245f, 725f)]    // the contract pages
    [InlineData(1409f, 725f)]    // and without the page list
    public void TheTableKeepsItsRoom(float width, float room) => Assert.True(width - TalksRule.Panel(width) - TalksRule.Apart > room);

    [Fact]
    public void AContractOfYourOwnPlayerDoesNotWaitForTheBuyersCard()
    {
        Assert.True(TalksRule.Waits(forBuying: true, known: false, ours: false, since: 0.1f));   // whose player it is isn't known yet
        Assert.False(TalksRule.Waits(true, true, ours: true, 0.12f));                            // 0.10.17 to 0.10.20: 2.5 s
        Assert.True(TalksRule.Waits(true, true, ours: false, 0.12f));
    }

    [Theory]
    [InlineData(true, false, false)]
    [InlineData(true, true, false)]
    [InlineData(false, true, true)]
    [InlineData(false, true, false)]
    public void NoPlaceHoldsAPageForLong(bool forBuying, bool known, bool ours) => Assert.False(TalksRule.Waits(forBuying, known, ours, 0.5f));
}
