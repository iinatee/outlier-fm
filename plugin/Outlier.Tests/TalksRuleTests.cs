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

    [Fact]
    public void AnAnswerThatNeverComesIsNotWaitedFor()
    {
        Assert.False(TalksRule.Answered(20, 20, 0.05f, 0.01f));   // just in: FM may correct it
        Assert.True(TalksRule.Answered(20, 20, 0.15f, 0.1f));
        Assert.False(TalksRule.Answered(20, 19, 0.3f, 0.2f));
        Assert.True(TalksRule.Answered(20, 19, 0.5f, 0.2f));      // was 2 seconds
        Assert.False(TalksRule.Answered(20, 12, 0.5f, 0.02f));    // still coming in
        Assert.True(TalksRule.Answered(20, 12, 2.1f, 0.02f));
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
}
