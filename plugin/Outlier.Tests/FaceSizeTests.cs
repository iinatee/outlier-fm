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

    // On the screen a picture is a whole number of points wide, and with its space it takes the room rows set aside.
    [Theory]
    [InlineData(24f, 1.5236f, 37)]
    [InlineData(20f, 1.5236f, 30)]
    [InlineData(14f, 1.5236f, 21)]
    [InlineData(24f, 1f, 24)]
    [InlineData(14f, 2.2854f, 32)]
    public void APictureFillsWholePointsOfTheScreen(float size, float scale, int px)
    {
        Assert.Equal(px, FaceSize.Px(size, scale));
        Assert.Equal(px, FaceSize.Width(size, scale) * scale, 0.001f);
        Assert.Equal(FaceSize.Room(size), FaceSize.Width(size, scale) + FaceSize.Pad(size, scale), 0.001f);
        Assert.InRange(FaceSize.Width(size, scale), size - 0.5f / scale - 0.001f, size + 0.5f / scale + 0.001f);
    }

    [Fact]
    public void BeforeTheScaleIsKnownAPictureHasItsOwnSize()
    {
        foreach (float size in FaceSize.All)
        {
            Assert.Equal(size, FaceSize.Width(size, 0f));
            Assert.Equal(FaceSize.Gap(size), FaceSize.Pad(size, 0f));
        }
    }

    // The owner 23 Dec 22:34, on 0.19.0: "Can we sharpen the badges": Home's stood 134 points drawn out over 235
    [Fact]
    public void UntilItsOwnCopyIsThereTheNextWiderStandsInElseTheWidest()
    {
        var there = new[] { 37, 30, 21, 134 };
        Assert.Equal(134, FaceSize.Near(259, there)); Assert.Equal(37, FaceSize.Near(34, there)); Assert.Equal(30, FaceSize.Near(30, there)); Assert.Equal(21, FaceSize.Near(8, there));
        Assert.Equal(0, FaceSize.Near(34, new int[0]));
    }

    // With a match loaded FM's screen has 1.063 points a unit and Outlier's pages are drawn 1.434 times as large
    [Theory, InlineData(24f), InlineData(20f), InlineData(122f)]
    public void ARowsPictureIsAsWideInAMatchAsOutsideIt(float size) => Assert.InRange(FaceSize.Px(size * 1.434f, 1.063f) - FaceSize.Px(size, 1.524f), -1, 1);

    [Theory, InlineData(235), InlineData(134), InlineData(259), InlineData(186)]
    public void TheLastStepOfALargePictureIsAWholeHalving(int px)
    {
        var steps = FaceSize.Steps(512, 512, px, px);
        if (px * 2 <= 512) Assert.Equal((px * 2, px * 2), steps[^2]); else Assert.Single(steps);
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
