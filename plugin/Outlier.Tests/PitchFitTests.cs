using Outlier;
using Xunit;

// widths: FM's condensed face at 14, from its own glyph widths
public class PitchFitTests
{
    [Theory]
    [InlineData(24f)]       // Flôr
    [InlineData(61.3f)]     // Capobianco
    [InlineData(66.5f)]
    public void ANameWithRoomKeepsItsSize(float need) => Assert.Equal(14f, PitchFit.Size(14f, 14f, need));

    [Theory]
    [InlineData(73f)]       // van Nistelrooij
    [InlineData(88f)]       // Alexander-Arnold
    [InlineData(94.6f)]     // Papastathopoulos
    [InlineData(128f)]      // Vennegoor of Hesselink
    public void ALongNameFitsAtTheSizeItGets(float need)
    {
        float size = PitchFit.Size(14f, 14f, need);
        Assert.InRange(size, 7f, 13.75f);
        Assert.True(need * size / 14f <= PitchFit.Room);
        Assert.Equal(size, PitchFit.Size(14f, size, need * size / 14f));                 // measured again at that size, it stays
    }

    [Fact]
    public void TheFullSizeComesBackForAShorterName() => Assert.Equal(14f, PitchFit.Size(14f, 9.75f, 40f * 9.75f / 14f));

    [Fact]
    public void NothingMeasuredChangesNothing()
    {
        Assert.Equal(14f, PitchFit.Size(14f, 0f, 50f)); Assert.Equal(14f, PitchFit.Size(14f, 14f, 0f)); Assert.Equal(14f, PitchFit.Size(14f, 14f, float.NaN));
    }
}
