using System.Linq;
using Outlier;
using Xunit;

public class FaceSizeTests
{
    [Theory]
    [InlineData(37f, 37f, 37, 37)]      // FM's own, already at the size it shows: kept as it is
    [InlineData(180f, 180f, 64, 64)]
    [InlineData(512f, 256f, 64, 32)]    // its shape kept
    [InlineData(0.4f, 0.4f, 1, 1)]
    public void ACopyIsNeverLargerThanAskedNorOutOfShape(float w, float h, int tw, int th) =>
        Assert.Equal((tw, th), FaceSize.Fit(w, h, 64));

    [Theory]
    [InlineData(37f, 37f)]
    [InlineData(64f, 64f)]
    [InlineData(129f, 129f)]
    [InlineData(180f, 180f)]
    [InlineData(1024f, 700f)]
    public void EachStepIsAtMostAHalving(float w, float h)
    {
        var (tw, th) = FaceSize.Fit(w, h, 64);
        var steps = FaceSize.Steps(w, h, tw, th);
        Assert.Equal((tw, th), steps[^1]);
        Assert.True(steps.Count <= 8);
        float pw = w, ph = h;
        foreach (var (sw, sh) in steps)
        {
            Assert.True(pw <= sw * 2f + 0.01f && ph <= sh * 2f + 0.01f, $"{pw}x{ph} to {sw}x{sh}");
            Assert.True(sw <= pw + 1f && sh <= ph + 1f);
            pw = sw; ph = sh;
        }
    }

    [Fact]
    public void TheRowsRoomIsThePictureItsSpaceAndTheIcon()
    {
        Assert.Equal(24f + 8f + 18f, FaceSize.RowRoom(FaceSize.Row));
        Assert.Equal(YouthRank.NameRoom, FaceSize.RowRoom(FaceSize.Small));
        Assert.Equal(FaceSize.Icon, FaceSize.RowRoom(0f));
        Assert.Equal(InsightScene.IconW, FaceSize.Icon);
    }
}
