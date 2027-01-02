using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using Xunit;

namespace Outlier.Tests;

// The tunnel behind the interview: in the home club's colours, with an opening where FM's stadium stands (owner 2 Jan 2027)
public class MatchTunnelTests
{
    private static string Here([CallerFilePath] string p = "") => Path.GetDirectoryName(p)!;
    private static byte[] File_(string mode) => File.ReadAllBytes(Path.Combine(Here(), "..", "Outlier", "art", $"tunnel-{mode}.bin"));
    // u, v: parts of the picture from its left and its top
    private static (int R, int G, int B, int A) At(Dots d, double u, double v)
    {
        int x = (int)(u * d.W), y = d.H - 1 - (int)(v * d.H); var s = new int[4]; for (int j = -4; j <= 4; j++) for (int i = -4; i <= 4; i++) for (int c = 0; c < 4; c++) s[c] += d.Rgba[((y + j) * d.W + x + i) * 4 + c]; return (s[0] / 81, s[1] / 81, s[2] / 81, s[3] / 81);
    }

    [Theory]
    [InlineData("day")]
    [InlineData("night")]
    public void The_walls_wear_the_home_clubs_two_colours(string mode)
    {
        var file = File_(mode); var d = TunnelArt.Mix(file, 0xC4122E, 0x1B458F, true); Assert.Equal((TunnelArt.W, TunnelArt.H, TunnelArt.W * TunnelArt.H * 4), (d.W, d.H, d.Rgba.Length));
        var up = At(d, 0.06, 0.3); var low = At(d, 0.05, 0.62); Assert.True(up.R > 2 * up.B && up.R > 2 * up.G, $"{up}"); Assert.True(low.B > 1.5 * low.R && low.B > 1.3 * low.G, $"{low}");
        // white as the second colour leaves the lower walls dark
        var white = TunnelArt.Mix(file, 0xC8102E, 0xFFFFFF, false); var dark = At(white, 0.05, 0.62); Assert.True(Math.Max(dark.R, Math.Max(dark.G, dark.B)) < 70, $"{dark}");
        // the opening is left out to its edges and nowhere else; with no stadium to show it is whole
        double mu = (TunnelArt.X0 + TunnelArt.X1) / 2, mv = (TunnelArt.Y0 + TunnelArt.Y1) / 2; Assert.Equal(0, At(d, mu, mv).A); Assert.Equal(0, At(d, TunnelArt.X0 + 0.004, mv).A); Assert.Equal(255, At(d, TunnelArt.X0 - 0.004, mv).A); Assert.Equal(255, At(d, mu, TunnelArt.Y1 + 0.01).A); Assert.Equal(255, At(white, mu, mv).A);
    }

    [Fact]
    public void A_club_in_black_has_its_light_colour_on_the_walls()
    {
        Assert.Equal((0xFFFFFFu, (uint?)null), TunnelArt.Walls(0x241F20, 0xFFFFFF)); Assert.Equal((0xFFFFFFu, (uint?)null), TunnelArt.Walls(0xFFFFFF, 0x241F20)); Assert.Equal((0xC4122Eu, (uint?)0x1B458Fu), TunnelArt.Walls(0xC4122E, 0x1B458F)); Assert.Equal((0xC8102Eu, (uint?)null), TunnelArt.Walls(0xC8102E, 0xFFFFFF));
    }

    [Fact]
    public void Floodlights_from_five_in_the_afternoon()
    {
        foreach (var (time, late) in new (string, bool?)[] { ("15:00", false), ("12:30", false), ("16:59", false), ("17:30", true), ("20:00", true), ("3:00 PM", false), ("8:00 pm", true), ("12:30 PM", false), ("Sat 19:45", true), ("", null), ("TBC", null), (null, null) }) Assert.Equal(late, TunnelArt.Late(time));
    }

    [Fact]
    public void A_file_that_isnt_whole_is_said()
    {
        var b = File_("day"); Assert.Throws<InvalidDataException>(() => TunnelArt.Mix(b.Take(b.Length / 2).ToArray(), 1, 2, false)); Assert.Throws<InvalidDataException>(() => TunnelArt.Mix(new byte[40], 1, 2, false));
    }

    // Of the camera's picture, which is as wide as the screen, the middle is kept in the opening's shape: nothing is stretched
    [Fact]
    public void The_stadium_isnt_stretched()
    {
        float want = (TunnelArt.X1 - TunnelArt.X0) * TunnelArt.W / ((TunnelArt.Y1 - TunnelArt.Y0) * TunnelArt.H);
        foreach (var (w, h) in new[] { (3408f, 1440f), (1888f, 1080f), (1000f, 1000f) }) { var (x, y, a, b) = TunnelArt.Part(w, h); Assert.InRange(a * w / (b * h), want - 0.001, want + 0.001); Assert.True(x >= 0 && y >= 0 && x + a <= 1.0001f && y + b <= 1.0001f); Assert.InRange(2 * x + a, 0.999, 1.001); Assert.InRange(2 * y + b, 0.999, 1.001); }
        Assert.InRange(want, 1366 / 720f - 0.02f, 1366 / 720f + 0.02f);
    }
}
