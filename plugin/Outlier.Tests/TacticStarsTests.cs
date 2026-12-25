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

    // How it is found and taken away again is tried on TacticStars.cs itself, in tools/stars-bench
    [Theory]
    [InlineData(true, true, 1, true)]
    [InlineData(true, true, 0.1f, false)]       // just scrolled into sight
    [InlineData(false, true, 1, false)]         // FM has its own figure and is about to draw it
    [InlineData(true, false, 1, false)]
    public void AnEmptyCellIsFilledOnlyWhereFmHasNoFigure(bool missing, bool known, float empty, bool fills) => Assert.Equal(fills, TacticStarsRule.Fills(missing, known, empty));

    [Fact]
    public void AMarkersPartsAreLookedForUntilTheyAreThere()
    {
        float first = 0; for (int i = 0; i < 10; i++) first += TacticStarsRule.Wait(i);
        Assert.InRange(first, 0.5f, 1.5f); Assert.Equal(3f, TacticStarsRule.Wait(10000));
    }
}
