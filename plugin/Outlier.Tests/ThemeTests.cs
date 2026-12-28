using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Outlier;
using Xunit;

// The themes (Theme.cs): every colour of Outlier's has a place in each, words stay readable, a colour on screen is told again
// after a change, and the skin's sheet of them is the one Theme writes.
[Collection("the scale")]      // the tab shows both, and both are one state
public class ThemeTests : IDisposable
{
    public ThemeTests() { Theme.Learn(Theme.Own.Neutral.Concat(Theme.Own.Accent)); Theme.Choose("outlier"); }
    public void Dispose() { Theme.Choose("outlier"); Theme.Highlight(null); Theme.Ground("green"); }

    private static string Root([System.Runtime.CompilerServices.CallerFilePath] string f = "") => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(f)!, "..", ".."));
    private static double Contrast(uint a, uint b) { double x = Theme.Light(a), y = Theme.Light(b); return (Math.Max(x, y) + .05) / (Math.Min(x, y) + .05); }

    [Fact]
    public void Nine_themes_with_Outlier_first()
    {
        Assert.Equal(new[] { "outlier", "graphite", "black", "harbour", "pine", "bordeaux", "umber", "dusk", "club" }, Theme.All.Select(s => s.Key));
        foreach (var s in Theme.Sheets) { Assert.Equal(Theme.Own.Neutral.Length, s.Neutral.Length); Assert.Equal(Theme.Own.Accent.Length, s.Accent.Length); }
    }

    [Fact]
    public void Words_are_readable_in_every_theme()
    {
        foreach (var s in Theme.Sheets.Append(Theme.Own))
        {
            Assert.True(Contrast(s.Neutral[9], s.Neutral[1]) >= 12, s.Key + " text on tiles");
            Assert.True(Contrast(s.Neutral[8], s.Neutral[2]) >= 6, s.Key + " second words");
            Assert.True(Contrast(s.Neutral[7], s.Neutral[2]) >= 4.5, s.Key + " muted words");
            Assert.True(Contrast(0xFFFFFF, s.Accent[3]) >= 4.5, s.Key + " white on the main button");
            Assert.True(Contrast(s.Accent[5], s.Neutral[1]) >= 7, s.Key + " accent words");
        }
    }

    [Fact]
    public void Each_row_runs_from_dark_to_light()
    {
        foreach (var s in Theme.Sheets.Append(Theme.Own))
            foreach (var row in new[] { s.Neutral, s.Accent })
                for (int i = 1; i < row.Length; i++) Assert.True(Theme.Light(row[i]) > Theme.Light(row[i - 1]), $"{s.Key} {row[i]:X6}");
    }

    [Fact]
    public void An_anchor_goes_to_its_counterpart()
    {
        foreach (var s in Theme.Sheets)
        {
            for (int i = 0; i < 11; i++) Assert.Equal(s.Neutral[i], Theme.On(s, Theme.Own.Neutral[i]));
            for (int i = 0; i < 7; i++) Assert.Equal(s.Accent[i], Theme.On(s, Theme.Own.Accent[i]));
        }
    }

    [Fact]
    public void A_colour_on_screen_is_told_again_through_every_change()
    {
        var own = Theme.Own.Neutral.Concat(Theme.Own.Accent).Distinct().ToArray();
        var shown = own.ToDictionary(c => c, c => c);
        foreach (string k in new[] { "graphite", "black", "club", "dusk", "pine", "outlier", "umber", "outlier" })
        {
            Assert.True(Theme.Choose(k));
            foreach (uint c in own) { uint now = Theme.Live(shown[c]); Assert.Equal(Theme.Map(c), now); shown[c] = now; }
            Assert.Equal(own.Length, shown.Values.Distinct().Count());
        }
        foreach (uint c in own) Assert.Equal(c, shown[c]);
    }

    [Fact]
    public void A_mixed_colour_follows_the_theme()
    {
        uint club = 0xE01A22, tile = Theme.Own.Neutral[1], first = Theme.Mix(tile, club, .3), seen = first, twice = Theme.Mix(first, 0xFFFFFF, .2);
        foreach (string k in new[] { "bordeaux", "pine", "black", "outlier" })
        {
            Theme.Choose(k);
            Assert.Equal(Theme.Blend(Theme.Map(tile), club, .3), seen = Theme.Live(seen));
            Assert.Equal(seen, Theme.Map(first));                                    // drawn anew from a page made before
            Assert.Equal(Theme.Blend(seen, 0xFFFFFF, .2), Theme.Live(twice));         // a mixture of a mixture
            Assert.Equal(seen, Theme.Live(seen));
        }
        Assert.Equal(first, seen);
        uint two = Theme.Mix(0xE01A22, 0x123456, .5); Theme.Choose("dusk"); Assert.Equal(two, Theme.Live(two));      // none of ours in it
        Assert.Equal(0u, Theme.Live(0));                                             // black is nobody's, after Black too
    }

    [Fact]
    public void Colours_that_are_not_Outliers_stay()
    {
        Theme.Choose("bordeaux");
        foreach (uint c in new uint[] { 0xF2C230, 0xE5484D, 0x2FB9DA, 0x123456 }) Assert.Equal(c, Theme.Map(c));
        Assert.False(Theme.Choose("no such theme"));
        Assert.Equal("outlier", Theme.Choice);
        Assert.Null(Theme.Class);
    }

    [Theory]
    [InlineData(0xF8D000u, true), InlineData(0x009640u, true), InlineData(0xD71920u, true), InlineData(0x000000u, false), InlineData(0xFFFFFFu, false), InlineData(0x808080u, false)]
    public void A_club_without_a_colour_has_Graphite(uint rgb, bool own)
    {
        Assert.Equal(own, Theme.HueOf(rgb) >= 0);
        Assert.Equal(own ? "club-" : "graphite", own ? Theme.ForClub(rgb).Key[..5] : Theme.ForClub(rgb).Key);
        Assert.Equal(Theme.OfHue(Theme.HueOf(0xD71920)), Theme.ForClub(0xFFFFFF, null, 0xD71920));
    }

    [Fact]
    public void Your_club_follows_the_club()
    {
        Theme.Choose("club"); Theme.Club(0xF8D000); int v = Theme.Version; string was = Theme.Class;
        Theme.Club(0xF8D000); Assert.Equal(v, Theme.Version);
        Theme.Club(0x009640); Assert.NotEqual(v, Theme.Version); Assert.NotEqual(was, Theme.Class);
    }

    [Fact]
    public void The_skin_has_the_same_themes()
    {
        string dir = Path.Combine(Root(), "skin", "outlier", "styles"), file = Path.Combine(dir, "themes.uss");
        string want = Theme.Sheet(File.ReadAllText(Path.Combine(dir, "theme.uss")));
        if (Environment.GetEnvironmentVariable("OLR_WRITE") == "1") File.WriteAllText(file, want);
        Assert.Equal(want, File.ReadAllText(file).Replace("\r\n", "\n"));
        Assert.Equal(31, Regex.Matches(want, @"^\.olr-theme-", RegexOptions.Multiline).Count);
        string marks = Path.Combine(dir, "accents.uss"), own = Theme.Sheet(File.ReadAllText(Path.Combine(dir, "theme.uss")), true);
        if (Environment.GetEnvironmentVariable("OLR_WRITE") == "1") File.WriteAllText(marks, own);
        Assert.Equal(own, File.ReadAllText(marks).Replace("\r\n", "\n"));
        Assert.Equal(Theme.Accents.Length + Theme.Hues, Regex.Matches(own, @"^\.olr-accent-", RegexOptions.Multiline).Count);
        Assert.DoesNotContain("--olr-base", own); Assert.Contains("--olr-accent:", own);
        Assert.Contains("themes.uss", File.ReadAllText(Path.Combine(Root(), "skin", "outlier", "main.uss")));
    }

    // The owner 25 Dec, on 0.35.0: "Can the data hub have a fixed background throughout so that all graphs are cleanly visible"
    [Fact]
    public void Words_and_marks_read_on_the_Data_Hubs_ground_in_every_theme()
    {
        foreach (var s in Theme.All)
        {
            uint ground = Theme.On(s, Olr.Deep);
            foreach (uint c in new[] { Olr.Text, Olr.Second, Olr.Soft, Olr.Mute, Olr.Accent }) Assert.True(Contrast(Theme.On(s, c), ground) >= 4.5, $"{s.Key}: word {c:X6} {Contrast(Theme.On(s, c), ground):0.00}");
            foreach (uint c in new[] { Olr.ActionEdge }) Assert.True(Contrast(Theme.On(s, c), ground) >= 3, $"{s.Key}: bar {c:X6}");
            foreach (uint c in new[] { Olr.Good, Olr.Bad, Olr.Amber, Olr.Gold, Olr.Card }) Assert.True(Contrast(c, ground) >= 4.5, $"{s.Key}: verdict {c:X6}");
            // the club's own mark, whatever its colour: reds, navies and black included
            foreach (uint c in new uint[] { 0xCE0A17, 0xEE2E24, 0x7A0019, 0x003098, 0x0A1A3A, 0x000000, 0x1B5E20, 0xFFDD00, 0xFFFFFF })
                Assert.True(ClubInk.Contrast(ClubInk.Lift(c, ClubInk.MarkRatio), ground) >= 3, $"{s.Key}: club {c:X6}");
        }
    }

    // The owner 25 Dec, on 0.34.0: "Can the role colours update to match the theme?"
    [Fact]
    public void The_positions_colours_follow_the_theme_and_stay_apart()
    {
        double Off(uint a, uint b) { var (l, x, y) = Theme.Lab(a); var (m, z, w) = Theme.Lab(b); return Math.Sqrt((l - m) * (l - m) + (x - z) * (x - z) + (y - w) * (y - w)); }
        string own = File.ReadAllText(Path.Combine(Root(), "skin", "outlier", "styles", "theme.uss"));
        var fills = new[] { "gk", "def", "mid", "am", "att" }.Select(k => Convert.ToUInt32(Regex.Match(own, $"--olr-pos-{k}-fill: #(\\w{{6}});").Groups[1].Value, 16)).ToArray();
        foreach (var s in Theme.Sheets)
            foreach (var five in new[] { fills, Theme.Positions })
            {
                var got = five.Select(c => Theme.Position(s, c)).ToArray();
                for (int i = 0; i < 5; i++)
                {
                    Assert.True(Contrast(0xFFFFFF, got[i]) >= 4.4, $"{s.Key}: white on {got[i]:X6}"); Assert.True(Off(got[i], s.Neutral[1]) > 0.2, $"{s.Key}: {got[i]:X6} on a panel");
                    for (int j = 0; j < i; j++) Assert.True(Off(got[i], got[j]) >= 0.045, $"{s.Key}: {got[i]:X6} beside {got[j]:X6} {Off(got[i], got[j]):0.000}");
                }
                Assert.True(five.Zip(got).Count(p => Off(p.First, p.Second) > 0.015) >= 3, s.Key + " looks as before");
            }
        Theme.LearnOwn();
        foreach (uint c in Theme.Positions)
        {
            Assert.Equal(c, Theme.Map(c)); Theme.Choose("pine"); uint pine = Theme.Map(c); Assert.InRange(Off(pine, Theme.Position(Theme.Now, c)), 0, 0.02);
            Theme.Highlight("rose"); Assert.Equal(pine, Theme.Map(c)); Theme.Highlight(null); Theme.Choose("outlier"); Assert.Equal(c, Theme.Live(pine));
        }
    }

    [Fact]
    public void A_highlight_colour_goes_on_any_theme()
    {
        Theme.LearnOwn();
        foreach (var a in Theme.Accents)
        {
            Assert.Equal(7, a.Accent.Length);
            foreach (string k in new[] { "outlier", "pine", "club" })
            {
                Theme.Choose(k); uint tile = Theme.Map(Olr.Tile); Assert.True(Theme.Highlight(a.Key));
                Assert.Equal(tile, Theme.Map(Olr.Tile));
                Assert.True(Contrast(Theme.Map(Olr.Accent), Theme.Map(Olr.Tile)) >= 6.5, $"{a.Key} words on {k}"); Assert.True(Contrast(0xFFFFFF, a.Accent[3]) >= 4.5, a.Key);
                uint seen = Theme.Map(Olr.Main); Theme.Highlight(null); Assert.Equal(Theme.Map(Olr.Main), Theme.Live(seen));
            }
        }
        Assert.Equal("olr-accent-blue", Theme.Highlight("blue") ? Theme.AccentClass : ""); Assert.False(Theme.Highlight("theme")); Assert.Null(Theme.AccentClass);
    }

    // The owner 26 Dec 2026, on 0.36.0: "Highlights are missing a 'custom' option"
    [Fact]
    public void A_highlight_colour_of_your_own_is_one_of_the_hues()
    {
        string css = File.ReadAllText(Path.Combine(Root(), "skin", "outlier", "styles", "accents.uss"));
        for (int i = 0; i < Theme.Hues; i++)
        {
            Assert.True(Theme.Highlight(Theme.Custom(i).Key)); Assert.Equal(i, Theme.CustomOf(Theme.Accent)); Assert.Equal(Theme.OfHue(i).Accent, Theme.Now.Accent);
            Assert.Contains("." + Theme.AccentClass + " {", css);
        }
        foreach (string bad in new[] { "hue-24", "hue--1", "hue-", "hue-x", "pink", null }) { Assert.False(Theme.Highlight(bad)); Assert.Equal(-1, Theme.CustomOf(Theme.Accent)); }
        // a club's theme has its highlight colour from the same classes, unless another is chosen
        Theme.Club(0x009640); Theme.Choose("club"); Assert.Equal("olr-accent-" + Theme.Custom(Theme.HueOf(0x009640)).Key, Theme.AccentClass);
        Theme.Highlight("rose"); Assert.Equal("olr-accent-rose", Theme.AccentClass); Theme.Highlight(null);
        Theme.Club(0xFFFFFF); Assert.Null(Theme.AccentClass); Theme.Club(0x009640); Theme.Choose("outlier"); Assert.Null(Theme.AccentClass);
    }

    [Fact]
    public void The_pitch_has_three_colours()
    {
        Theme.LearnOwn(); Theme.Choose("pine"); uint seen = Theme.Map(Olr.Pitch);
        Assert.Equal(Olr.Pitch, seen);
        foreach (string k in new[] { "grass", "theme", "green", "grass" })
        {
            Assert.True(Theme.Ground(k)); Assert.Equal(k == "green" ? null : "olr-pitch-" + k, Theme.PitchClass);
            Assert.Equal(Theme.Map(Olr.Pitch), seen = Theme.Live(seen)); Assert.NotEqual(Theme.Map(Olr.Pitch), Theme.Map(Olr.PitchMown));
        }
        Assert.False(Theme.Ground("mud")); Assert.Equal("green", Theme.Pitch);
        // the skin's sheet has the same
        string css = File.ReadAllText(Path.Combine(Root(), "skin", "outlier", "styles", "theme.uss"));
        Assert.Contains($"--olr-pitch: #{Olr.Pitch:X6}", css); Assert.Contains($".olr-pitch-grass {{ --olr-pitch: #{Theme.Lawn:X6}", css);
    }

    [Fact]
    public void A_club_fade_stays_dark()
    {
        foreach (uint c in new uint[] { 0xFFFFFF, 0xF8D000, 0xE01A22, 0x0000FF, 0x000000, 0x7CFC00 })
            foreach (var t in Theme.All) { Theme.Choose(t.Key); Assert.True(Theme.Light(Theme.Faded(c)) <= 0.1, $"{c:X6} on {t.Key}"); Assert.True(Contrast(0xFFFFFF, Theme.Faded(c)) >= 7, $"{c:X6} on {t.Key}"); }
    }

    // The owner 25 Dec 2026 18:41, on 0.33.0: "Nor does club tint that I can tell"
    [Fact]
    public void A_club_tint_is_seen_and_stays_darker_than_the_panels()
    {
        int Apart(uint a, uint b) => Enumerable.Range(0, 3).Max(i => Math.Abs((int)(a >> 8 * i & 255) - (int)(b >> 8 * i & 255)));
        foreach (var t in Theme.All)
        {
            Theme.Choose(t.Key); uint page = Theme.Now.Neutral[0], panel = Theme.Now.Neutral[2];
            foreach (uint c in new uint[] { 0xCE0A17, 0x0046C8, 0xF8D000, 0xFFFFFF, 0x009640, 0x67001A, 0x6CABDD })
            {
                uint tint = Theme.Tinted(c); string of = $"{c:X6} on {t.Key}: {page:X6} now {tint:X6}, panel {panel:X6}";
                Assert.True(Theme.Light(tint) < Theme.Light(panel), of); Assert.True(Apart(tint, page) >= 9, of);
                if (c == 0xCE0A17 && t.Key == "outlier") Assert.True(Apart(tint, page) >= 28, of);
            }
        }
    }

    // 0.46.1 in FM: the bars at Home's relegation places were green in Pine. The whole of Outlier's set is learned here, as when FM starts
    [Fact]
    public void Relegation_a_red_card_and_an_injury_are_the_same_in_every_theme()
    {
        Theme.LearnOwn(); var bad = new System.Collections.Generic.List<string>();
        foreach (var t in Theme.All) foreach (string high in Theme.Accents.Select(a => a.Key).Append(null).Append("hue-12"))
        {
            Theme.Choose(t.Key); Theme.Highlight(high);
            foreach (uint c in Enumerable.Range(1, 9).Select(i => CompSitePlan.ZoneInk(i).Value).Append(Olr.Card).Append(Olr.Still)) if (Theme.Map(c) != c) bad.Add($"{c:X6} is {Theme.Map(c):X6} in {t.Key}, {high}");
        }
        Assert.True(bad.Count == 0, string.Join("\n", bad));
    }
}
