using Xunit;

namespace Outlier.Tests;

public class LabelFormTests
{
    [Fact]
    public void TheCardOfHisTwoPicturesHasOneFormFromItsFirstFrame()
    {
        // General Performance: 288 wide, 137 beside the pizza at most
        var f = new LabelForm();
        for (int drawn = 0; drawn < 5; drawn++) { Assert.True(f.For(110f)); Assert.Equal(drawn == 0, f.Fresh); }
        Assert.False(f.Long());         // nothing changes when it is measured
        Assert.True(f.For(110f));
    }

    [Fact]
    public void AWidePizzaKeepsItsRowsHoweverOftenItIsDrawn()
    {
        var f = new LabelForm();
        for (int drawn = 0; drawn < 5; drawn++) Assert.False(f.For(240f + drawn * 0.1f));
    }

    [Fact]
    public void ANameTooLongForItsRowStaysUnderItsFigureUntilThePizzaHasAnotherSize()
    {
        var f = new LabelForm();
        Assert.False(f.For(200f)); Assert.True(f.Long()); Assert.False(f.Long());
        for (int drawn = 0; drawn < 5; drawn++) Assert.True(f.For(200f));
        Assert.False(f.For(320f));
    }

    [Fact]
    public void ARoomThatIsntKnownYetChangesNothing()
    {
        var f = new LabelForm(); f.For(110f);
        Assert.True(f.For(float.NaN)); Assert.True(f.For(0f));
    }
}
