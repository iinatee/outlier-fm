using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Outlier;
using Xunit;

// One look for every screen of ours: its greys and blues, its corners and its letters come from Olr.cs (docs/identity.md)
public class LookTests
{
    private static string Source([CallerFilePath] string here = "") => Path.Combine(Path.GetDirectoryName(here), "..", "Outlier");
    private static IEnumerable<(string File, int No, string Line)> Lines() => Directory.GetFiles(Source(), "*.cs").Where(f => Path.GetFileName(f) != "Olr.cs")
        .SelectMany(f => File.ReadAllLines(f).Select((l, i) => (Path.GetFileName(f), i + 1, l.Split("//")[0])));

    // A slate: a grey or a blue without much colour in it, as the page's own are
    private static bool Slate(uint c)
    {
        int r = (int)(c >> 16 & 255), g = (int)(c >> 8 & 255), b = (int)(c & 255), hi = Math.Max(r, Math.Max(g, b)), lo = Math.Min(r, Math.Min(g, b));
        return hi - lo <= 48 && b >= g && g >= r - 2 && c != 0xFFFFFF && c != 0;
    }

    // Not a page's greys: pictures (a shirt, a stadium, a dressing room, a pitch's markings), scales and series that need steps of their own, the start-up screen
    // (drawn before the plugin is there), what a club's colour is measured against, and the themes themselves
    private static readonly string[] Own = { "ShirtArt.cs", "MatchGroundPlan.cs", "MatchRoomArt.cs", "MatchTunnelArt.cs", "MatchGridRooms.cs", "ZoneText.cs", "Scale.cs", "FinanceWages.cs", "Loader.cs", "ClubInk.cs", "Theme.cs" };

    [Fact]
    public void NoScreenHasAGreyOfItsOwn()
    {
        var own = Lines().Where(l => !Own.Contains(l.File)).SelectMany(l => Regex.Matches(l.Line, @"0x([0-9A-Fa-f]{6})u?\b(?![0-9A-Fa-f])").Select(m => (l.File, l.No, C: Convert.ToUInt32(m.Groups[1].Value, 16))))
            .Where(x => Slate(x.C)).Select(x => $"{x.File}:{x.No} {x.C:X6}").ToList();
        Assert.True(own.Count == 0, "take these from Olr.cs:\n" + string.Join("\n", own));
    }

    [Theory]
    [InlineData("WAGE LEFT", "Wage left")]
    [InlineData("GK", "GK")]
    [InlineData("PER 90", "Per 90")]
    [InlineData("Under contract", "Under contract")]
    [InlineData("KEY MEASURES  \u00b7  VALUE", "Key measures  \u00b7  value")]
    [InlineData("", "")]
    public void AColumnsNameIsASentence(string s, string said) => Assert.Equal(said, Olr.Words(s));

    [Fact]
    public void LettersOfElevenAndMoreAreWhole() => Assert.Equal(new[] { 12f, 16f, 10.5f }, new[] { 12.5f, 16f, 10.5f }.Select(z => new Bx { Size = z }.Size));
}
