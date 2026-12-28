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

    // the name in the top bar (BarName): 13 there, in the 140 that a picture and the arrows leave of its panel, or 160 without a picture
    [Theory]
    [InlineData(138f, 140f, 13f)]           // Wolverhampton Wanderers
    [InlineData(117f, 160f, 13f)]           // J. Rothwell-Hutchinson
    [InlineData(146f, 140f, 12.25f)]        // Saint Vincent and The Grenadines
    [InlineData(220f, 140f, 8f)]            // a competition of about 40 letters
    public void ALongNameInTheTopBarFitsItsPanel(float need, float room, float size)
    {
        Assert.Equal(size, PitchFit.Size(13f, 13f, need, room - 1f));
        Assert.True(need * size / 13f <= room);
    }

    [Fact]
    public void TheFullSizeComesBackForAShorterName() => Assert.Equal(14f, PitchFit.Size(14f, 9.75f, 40f * 9.75f / 14f));

    [Fact]
    public void NothingMeasuredChangesNothing()
    {
        Assert.Equal(14f, PitchFit.Size(14f, 0f, 50f)); Assert.Equal(14f, PitchFit.Size(14f, 14f, 0f)); Assert.Equal(14f, PitchFit.Size(14f, 14f, float.NaN));
    }

    [Theory]
    [InlineData(88f, 70f, 88f, 70f, 1.5234375f, true)]
    [InlineData(80.4f, 70.23f, 80.4f, 69.57f, 1.5234375f, true)]      // one dot at 3440x1440
    [InlineData(80f, 70f, 81f, 69f, 1f, true)]                       // one dot each way at a scale of 1
    [InlineData(80.4f, 70.23f, 80.4f, 68.9f, 1.5234375f, false)]     // two dots
    [InlineData(80.4f, 70.2f, 88f, 70.2f, 1.5234375f, false)]
    [InlineData(0f, 0f, 80f, 70f, 1.5f, false)]                      // its first size: FM has to place it
    [InlineData(80f, 70f, 0f, 0f, 1.5f, false)]
    [InlineData(80f, 70f, 80f, 70f, 0f, false)]
    [InlineData(float.NaN, float.NaN, 80f, 70f, 1.5f, false)]
    public void OnlyADotOfRoundingIsKeptFromFm(float w, float h, float now, float high, float dots, bool rounding)
        => Assert.Equal(rounding, PitchFit.OnlyRounding(w, h, now, high, dots));
}
