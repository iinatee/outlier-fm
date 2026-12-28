using Outlier;
using Xunit;

namespace Outlier.Tests;

public class FacePaceTests
{
    [Theory]
    [InlineData("person_28122642")]      // his log, 22 Dec 22:06: 284 ms, 250 of them a wait
    [InlineData("newgen_2002183582")]
    public void APlayersOwnPictureIsTakenAtOnce(string name) => Assert.Equal(FacePace.Same, FacePace.Settled(name, true));

    [Theory]
    [InlineData("")]                     // an image FM gives no name for
    [InlineData(null)]
    [InlineData("club_1033")]
    [InlineData("silhouette_person_1")]
    public void AnyOtherImageMustHaveSettled(string? name) => Assert.Equal(FacePace.Settle, FacePace.Settled(name!, true));

    [Fact]
    public void WhereFmCantBeAskedForACopyItsImageMustHaveSettled() => Assert.Equal(FacePace.Settle, FacePace.Settled("person_28122642", false));

    [Fact]
    public void APageWhoseNamesBringNothingIsSoonAskedAgainWithYours()
    {
        Assert.True(FacePace.GiveUp(1, true) >= 1f);                   // longer than any picture took (583 ms)
        Assert.True(FacePace.GiveUp(1, true) + FacePace.Again(1, true) <= 2f);   // it was 26 s in 0.10.20
        Assert.True(FacePace.GiveUp(2, true) >= 6f && FacePace.Again(2, true) > 0f);
    }

    [Fact]
    public void WithNoNamesOnThePageASecondTryWouldBeTheSameSoItWaits()
    {
        Assert.True(FacePace.GiveUp(1, false) >= 6f);
        Assert.True(FacePace.Again(1, false) >= 5f);
    }

    [Fact]
    public void YourOwnSquadGoesFirst() => Assert.True(FacePace.Ahead(true) > FacePace.Ahead(false) && FacePace.Ahead(false) >= 1);
}
