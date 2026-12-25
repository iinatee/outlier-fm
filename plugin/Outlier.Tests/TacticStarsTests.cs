using Outlier;
using Xunit;

// in stars, off Nathan's own pictures: the roles pop-up beside the marker of the same player
public class TacticStarsTests
{
    private static double Fm(double stars) => 10 + stars * 2;

    [Theory]
    [InlineData(4.5, 3, 4)]         // Renzo, Channel Midfielder and Splitting Outlet
    [InlineData(4.5, 4, 4.5)]       // Renzo, Second Striker and Attacking Midfielder
    [InlineData(4, 3, 3.5)]         // Capobianco, Ball-Playing and Covering Centre-Back
    [InlineData(3.5, 3.5, 3.5)]     // Flôr, Ball-Playing Centre-Back and Centre-Back
    [InlineData(3, 2.5, 3)]         // Reyna, Wing-Back and Pressing Wing-Back
    [InlineData(3, 3, 3)]           // Mawissa; Breant
    public void ItIsTheAverageOfTheTwoRolesRoundedUp(double with, double without, double shown) =>
        Assert.Equal(Fm(shown), TacticStarsRule.Both(Fm(with), Fm(without)));

    [Theory]
    [InlineData(double.NaN, 16)]
    [InlineData(16, 0)]             // not scouted
    [InlineData(16, -1)]
    [InlineData(8, 13)]             // one beside the youth team, one beside the first
    public void OneAloneSaysNothing(double with, double without)
    {
        Assert.True(double.IsNaN(TacticStarsRule.Both(with, without)));
        Assert.False(TacticStarsRule.Of((with, with), (without, without)).Known);
    }

    [Fact]
    public void ThePlayerIsDrawnAsFmDraws()
    {
        Assert.Equal(new DealRule.Stars(17, 17).Key, TacticStarsRule.Of((18, 18), (16, 16)).Key);
        Assert.Equal(new DealRule.Stars(15, 18).Key, TacticStarsRule.Of((14, 18), (15, 17)).Key);        // not known well: from, to
        Assert.True(TacticStarsRule.Of((6, 6), (7, 7)).Youth);
    }

    [Fact]
    public void TheLogSaysWhereFmDiffers()
    {
        Assert.Equal("the same for 1 of 2 (FM has 4 not 3.5)", TacticStarsRule.Compare(new[] { (17.0, 17.0), (18.0, 17.0), (double.NaN, 17.0) }));
        Assert.Equal("no player has both", TacticStarsRule.Compare(new[] { (double.NaN, 17.0) }));
    }
}
