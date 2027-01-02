using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using Xunit;

namespace Outlier.Tests;

// The rooms behind a team meeting and a press conference, in any club's colours (owner 2 Jan 2027: "Build both as drawn")
public class MatchRoomsTests
{
    private static string Here([CallerFilePath] string p = "") => Path.GetDirectoryName(p)!;
    private static byte[] Art(string name) => File.ReadAllBytes(Path.Combine(Here(), "..", "Outlier", "art", name));
    // How many of the picture's dots are clearly red, and clearly blue
    private static (double Red, double Blue) Worn(Dots d)
    {
        int red = 0, blue = 0, n = 0; for (int i = 0; i < d.Rgba.Length; i += 4 * 7) { int r = d.Rgba[i], g = d.Rgba[i + 1], b = d.Rgba[i + 2]; n++; if (r > 60 && r > 2 * b && r > 2.5 * g) red++; if (b > 60 && b > 1.6 * r && b > 1.3 * g) blue++; }
        return (red / (double)n, blue / (double)n);
    }

    [Theory]
    [InlineData("room-locker0")]
    [InlineData("room-locker1")]
    [InlineData("room-dress")]
    [InlineData("room-press")]
    public void A_room_wears_the_clubs_colours(string name)
    {
        var file = Art(name + ".bin"); var a = TunnelArt.Mix(file, 0xC4122E, 0x1B458F, false); var b = TunnelArt.Mix(file, 0x1B458F, 0xC4122E, false);
        Assert.Equal(a.W * a.H * 4, a.Rgba.Length); Assert.True(a.Rgba.Where((_, i) => i % 4 == 3).All(v => v == 255), "a hole in the picture");
        var (ra, ba) = Worn(a); var (rb, bb) = Worn(b); Assert.True(ra > 0.01 && bb > 0.01, $"red {ra:0.000}, blue {bb:0.000}"); Assert.True(ra > 2 * rb && bb > 2 * ba, $"red {ra:0.000} then {rb:0.000}, blue {ba:0.000} then {bb:0.000}");
    }

    // The page lays them over 2560 x 1004 (MatchRooms.Fits), whatever the screen's shape
    [Theory]
    [InlineData("room-dress")]
    [InlineData("room-press")]
    public void A_room_has_the_shape_the_page_gives_it(string name) { var d = TunnelArt.Mix(Art(name + ".bin"), 0x000000, 0xFFFFFF, false); Assert.InRange(d.W / (double)d.H, 2560 / 1004.0 - 0.01, 2560 / 1004.0 + 0.01); }
}
