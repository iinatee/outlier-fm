using System;
using Outlier;
using Xunit;

public class ClubInkTests
{
    private const uint Panel = 0x1A222D;
    private static double Hue(uint c)
    {
        double r = ((c >> 16) & 255) / 255.0, g = ((c >> 8) & 255) / 255.0, b = (c & 255) / 255.0, hi = Math.Max(r, Math.Max(g, b)), d = hi - Math.Min(r, Math.Min(g, b));
        return 60 * (d == 0 ? 0 : hi == r ? ((g - b) / d + 6) % 6 : hi == g ? (b - r) / d + 2 : (r - g) / d + 4);
    }

    [Theory]
    [InlineData(0xFFDD00u)]   // Roda yellow
    [InlineData(0xC8102Eu)]   // Liverpool red
    [InlineData(0x6CABDDu)]   // Manchester City blue
    [InlineData(0xFF6600u)]   // orange
    public void A_colour_that_stands_out_is_drawn_as_it_is(uint c) => Assert.Equal(c, ClubInk.Lift(c, ClubInk.MarkRatio));

    [Theory]
    [InlineData(0x034694u)]   // Chelsea
    [InlineData(0x132257u)]   // a navy
    [InlineData(0x7A263Au)]   // claret
    [InlineData(0x006400u)]   // dark green
    [InlineData(0x3B0A57u)]   // purple
    [InlineData(0xC8102Eu)]
    public void A_dark_colour_is_lightened_until_it_reads_and_keeps_its_hue(uint c)
    {
        uint mark = ClubInk.Lift(c, ClubInk.MarkRatio), ink = ClubInk.Lift(c, ClubInk.InkRatio);
        Assert.True(ClubInk.Contrast(mark, Panel) >= ClubInk.MarkRatio);
        Assert.True(ClubInk.Contrast(ink, Panel) >= ClubInk.InkRatio);
        foreach (var x in new[] { mark, ink }) { double d = Math.Abs(Hue(x) - Hue(c)); Assert.True(Math.Min(d, 360 - d) < 4, $"{c:X6} -> {x:X6}"); }
    }

    [Fact]
    public void The_first_colour_with_a_hue_is_the_clubs()
    {
        Assert.Equal(0xFFDD00u, ClubInk.Pick(0xFFDD00, 0x000000, 0xFFFFFF));
        Assert.Equal(0xFFDD00u, ClubInk.Pick(0x111111, 0xFFDD00, null));      // black first, yellow second
        Assert.Equal(0x132257u, ClubInk.Pick(null, 0xFFFFFF, 0x132257));      // white shirts, navy second
    }

    [Fact]
    public void Black_and_white_is_near_white_and_nothing_known_is_nothing()
    {
        Assert.Equal(ClubInk.Light, ClubInk.Pick(0x000000, 0xFFFFFF, 0x808080));
        Assert.Null(ClubInk.Pick(null, null, null));
        Assert.True(ClubInk.Contrast(ClubInk.Light, Panel) >= ClubInk.InkRatio);
    }
}
