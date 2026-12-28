using Outlier;
using Xunit;

// in stars, off the owner's own pictures: the roles pop-up beside the marker of the same player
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

    // The owner's eleven in 0.33, 25 Dec 2026 18:30: in and out of possession, FM's own. Ours is that or half a star less, and that wherever the two lie an odd number of halves apart
    [Theory]
    [InlineData(2, 3, 3)] [InlineData(4, 4, 4)] [InlineData(2.5, 2.5, 3)] [InlineData(2.5, 3, 3)] [InlineData(3, 3, 3)] [InlineData(3, 3.5, 3.5)] [InlineData(3, 3, 3.5)]
    public void FmsOwnIsTheAverageOrHalfAStarMore(double with, double without, double fm)
    {
        double ours = TacticStarsRule.Both(Fm(with), Fm(without)); bool odd = (int)((with + without) * 2) % 2 != 0;
        Assert.InRange(Fm(fm) - ours, 0, odd ? 0 : 1);
    }

    [Fact]
    public void FmsOwnIsRememberedForThePlayerInThoseRoles()
    {
        static string K(int who = 9, double role = 8, double at = 15) => TacticStarsRule.Key(464, who, 1, 4096, 1, role, (15, 15), (at, at));
        var r = new TacticStarsRule.Recall();
        Assert.True(r.Note(K(), 16, 16)); Assert.False(r.Note(K(), 16, 16));
        r = TacticStarsRule.Recall.Read("nonsense\n\n" + r.Write().Replace("\n", "\r\n"));
        Assert.Equal(1, r.Count); Assert.Equal(new DealRule.Stars(16, 16).Key, r.Of(K()).Key);
        foreach (string other in new[] { K(10), K(role: 16), K(at: 16), null }) Assert.False(r.Of(other).Known);
        Assert.Null(K(-1)); Assert.Null(K(role: double.NaN));
        for (int i = 0; i < 2000; i++) r.Note(K(i), 16, 16);
        Assert.InRange(r.Count, 300, 600); Assert.True(r.Of(K(1999)).Known); Assert.False(r.Of(K(3)).Known);
    }

    // How it is found and taken away again is tried on TacticStars.cs itself, in tools/stars-bench
    [Theory]
    [InlineData(true, true, 1, false, true)]
    [InlineData(true, true, 0.1f, false, false)]       // just scrolled into sight
    [InlineData(true, true, 0, true, true)]            // the player's marker says so already
    [InlineData(false, true, 1, true, false)]          // FM has its own figure and is about to draw it
    [InlineData(true, false, 1, true, false)]
    public void AnEmptyCellIsFilledOnlyWhereFmHasNoFigure(bool missing, bool known, float empty, bool told, bool fills) => Assert.Equal(fills, TacticStarsRule.Fills(missing, known, empty, told));

    [Fact]
    public void AMarkersPartsAreLookedForUntilTheyAreThere()
    {
        Assert.Equal(0f, TacticStarsRule.Wait(0)); float first = 0; for (int i = 0; i < 60; i++) first += TacticStarsRule.Wait(i);
        Assert.InRange(first, 4f, 8f); Assert.Equal(3f, TacticStarsRule.Wait(10000));
    }
}
