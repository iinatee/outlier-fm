using Outlier;
using Xunit;

namespace Outlier.Tests;

public class ProConRuleTests
{
    [Fact]
    public void ANameInASentenceKeepsTheRestOfIt() =>
        Assert.Equal("Borowicz is most comfortable with our shape when we don't have the ball.",
            ProConRule.Plain("\u0001AwAAAB12\u0002Borowicz\u0001 is most comfortable with our <b>shape</b> when we don't have the ball."));

    [Fact]
    public void TheSameWordsStandOnce()
    {
        Assert.Equal(("Making acceptable progress towards developing an individual trait", (string)null), ProConRule.Words("Making acceptable progress towards developing an individual trait", "Making acceptable progress towards developing an individual trait."));
        Assert.Equal(("Speed", "He is quick."), ProConRule.Words("Speed", "He is quick."));
        Assert.Equal(("He is quick.", (string)null), ProConRule.Words("", "He is quick."));
        Assert.Equal(("", (string)null), ProConRule.Words(null, null));
    }

    [Theory]
    [InlineData(94.5f, 92f)]       // twelve icons: four rows
    [InlineData(91.8f, 92f)]       // a rounding of the layout's costs no row
    [InlineData(158.9f, 138f)]
    [InlineData(10f, 0f)]
    [InlineData(float.NaN, 0f)]
    public void OnlyWholeRows(float room, float high) => Assert.Equal(high, ProConRule.Height(room));

    [Fact]
    public void ThePlayersRowComesIntoSightAndNoFurther()
    {
        const float R = ProConRule.RowH;
        Assert.Equal(0, ProConRule.Scroll(0, 4 * R, 2 * R));
        Assert.Equal(3 * R, ProConRule.Scroll(0, 4 * R, 6 * R));
        Assert.Equal(R, ProConRule.Scroll(3 * R, 4 * R, R));
    }

    [Fact]
    public void AnEmptySquadListSaysWhatIsMissing()
    {
        Assert.Equal("Needs a scouting report", ProConRule.Nobody(false));        // França, Sosa, Guendouzi in the run of 0.48.0
        Assert.Equal("Nobody to compare with", ProConRule.Nobody(true));
        Assert.Equal("Nobody to compare with", ProConRule.Nobody(null));          // as the page has it, until FM has said
    }
}
