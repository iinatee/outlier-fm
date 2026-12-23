using Outlier;
using Xunit;

public class ZoneTextTests
{
    // the Set Piece page's tile, the other tiles, and FM's own picture (its competition line shown)
    [Theory]
    [InlineData(464f, 168f)]
    [InlineData(290f, 168f)]
    [InlineData(216f, 188f)]
    public void The_penalty_area_and_its_D_stay_inside_the_picture_under_the_key(float w, float h)
    {
        var b = ZoneText.BoxPlan(w, h, 22f);
        Assert.True(b.Y0 >= 22f && b.X0 >= 0f && b.X1 <= w);
        Assert.True(b.Y1 + 3.65f * b.Metre <= h);
        Assert.Equal(40.32f / 16.5f, (b.X1 - b.X0) / (b.Y1 - b.Y0), 0.01f);
        Assert.Equal(w, b.X0 + b.X1, 0.01f);
    }

    [Fact]
    public void Each_zone_has_room_for_its_figure_and_its_name()
    {
        var b = ZoneText.BoxPlan(290f, 168f, 22f);
        Assert.True((b.X1 - b.X0) / 3f >= 80f && b.Y1 - b.Y0 >= 90f);
    }

    [Fact]
    public void Zones_are_named_only_when_there_are_three()
    {
        Assert.Equal("Near post", ZoneText.BoxZone(0, 3));
        Assert.Equal("Far post", ZoneText.BoxZone(2, 3));
        Assert.Null(ZoneText.BoxZone(0, 4));
    }
}
