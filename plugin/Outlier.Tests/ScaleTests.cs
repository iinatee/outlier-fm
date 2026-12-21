using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Outlier.Tests;

// The scale is one static state, as in the game: each test starts from the default.
public class ScaleTests : IDisposable
{
    public ScaleTests() => Scale.Load("classic");
    public void Dispose() => Scale.Load("classic");

    [Theory]
    [InlineData(1, 0)] [InlineData(4, 0)] [InlineData(5, 1)] [InlineData(7, 1)] [InlineData(8, 2)] [InlineData(9, 2)] [InlineData(10, 3)] [InlineData(11, 3)]
    [InlineData(12, 4)] [InlineData(13, 4)] [InlineData(14, 5)] [InlineData(15, 5)] [InlineData(16, 6)] [InlineData(19, 6)] [InlineData(20, 7)]
    public void Attributes_fall_in_their_steps(int v, int step) => Assert.Equal(step, Scale.AttrStep(v));

    [Fact]
    public void Band_edges_are_as_before()
    {
        Assert.Equal(new[] { 0, 0, 1, 1, 2, 2, 3, 3 }, new[] { 0, 34, 35, 64, 65, 89, 90, 100 }.Select(p => Scale.BandOf(p)));
        Assert.Equal(new[] { 0, 1, 2, 3 }, new[] { 0.349f, 0.35f, 0.65f, 0.9f }.Select(p => Scale.BandOf(p)));
        Assert.Equal(new uint[] { 0, Scale.Mid, Scale.Good }, new[] { 6.9f, 7.0f, 7.5f }.Select(Scale.Rating));
    }

    [Fact]
    public void Default_runs_red_amber_green()
    {
        double Hue(uint c)
        {
            double r = c >> 16 & 255, g = c >> 8 & 255, b = c & 255, mx = Math.Max(r, Math.Max(g, b)), mn = Math.Min(r, Math.Min(g, b)), d = mx - mn;
            return mx == r ? 60 * ((g - b) / d) : mx == g ? 60 * ((b - r) / d + 2) : 60 * ((r - g) / d + 4);
        }
        foreach (string key in new[] { "classic", "soft", "vivid" })
        {
            var h = Scale.Presets.First(p => p.Key == key).Rgb.Select(Hue).ToArray();
            for (int i = 1; i < h.Length; i++) Assert.True(h[i] > h[i - 1], $"{key} step {i}: {h[i]:0} after {h[i - 1]:0}");
            Assert.InRange(h[0], -5, 10); Assert.InRange(h[3], 35, 50); Assert.InRange(h[7], 110, 150);
        }
    }

    [Fact]
    public void Every_colour_reads_as_text_on_a_tile()
    {
        double Lin(uint v) { double c = v / 255.0; return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4); }
        double L(uint c) => 0.2126 * Lin(c >> 16 & 255) + 0.7152 * Lin(c >> 8 & 255) + 0.0722 * Lin(c & 255);
        double tile = L(0x161E28), ink = L(0x0B1016);
        foreach (var p in Scale.Presets)
            foreach (uint c in p.Rgb) Assert.True((L(c) + 0.05) / (tile + 0.05) >= 4.2 && (L(c) + 0.05) / (ink + 0.05) >= 4.5, $"{p.Key} {c:X6} {(L(c) + 0.05) / (tile + 0.05):0.0} {(L(c) + 0.05) / (ink + 0.05):0.0}");
        foreach (uint c in Scale.Swatches) Assert.True((L(c) + 0.05) / (tile + 0.05) >= 3.9 && (L(c) + 0.05) / (ink + 0.05) >= 4.5, $"swatch {c:X6} {(L(c) + 0.05) / (tile + 0.05):0.0}");
    }

    [Fact]
    public void Saved_choice_comes_back()
    {
        Scale.Choose("soft"); Scale.Set(7, 7); Scale.Set(0, 23);
        string line = Scale.Save();
        Assert.Equal("soft, 1=24, 20=8", line);
        var now = Enumerable.Range(0, 8).Select(Scale.Plain).ToArray();
        Scale.Choose("classic");
        Assert.Equal("classic", Scale.Save());
        Assert.True(Scale.Load(line));
        Assert.Equal(now, Enumerable.Range(0, 8).Select(Scale.Plain));
        Assert.Equal(new[] { "olr-scale-soft", "olr-a1-c23", "olr-a20-c07" }, Scale.Classes());
    }

    [Theory]
    [InlineData("nonsense", "classic")] [InlineData("soft, 3=4", "soft")] [InlineData("vivid, 20=99", "vivid")] [InlineData("cb, 20", "cb")] [InlineData("20=x, soft", "classic")]
    public void A_line_not_understood_leaves_the_preset(string line, string kept) { Assert.False(Scale.Load(line)); Assert.Equal(kept, Scale.Save()); }

    [Fact]
    public void Empty_line_is_the_default() { Assert.True(Scale.Load("")); Assert.True(Scale.Load(null)); Assert.Equal("classic", Scale.Save()); Assert.Empty(Scale.Classes()); }

    // What the recolouring in the game stands on: a colour ever shown names one step, whatever is chosen after it.
    [Fact]
    public void A_colour_shown_always_finds_its_step()
    {
        var shown = new Dictionary<uint, int>();
        void See() { for (int i = 0; i < 8; i++) { uint c = Scale.At(i); if (shown.TryGetValue(c, out int s)) Assert.Equal(s, i); shown[c] = i; } }
        var rnd = new Random(7);
        See();
        for (int k = 0; k < 3000; k++)
        {
            if (k % 40 == 0) Scale.Choose(Scale.Presets[rnd.Next(5)].Key); else Scale.Set(rnd.Next(8), rnd.Next(-1, 24));
            See();
            foreach (var (c, s) in shown) Assert.Equal(Scale.At(s), Scale.Live(c));
            for (int i = 0; i < 8; i++)
                for (int sh = 0; sh < 24; sh += 8)
                    Assert.True(Math.Abs((int)(Scale.At(i) >> sh & 255) - (int)(Scale.Plain(i) >> sh & 255)) <= 3);
        }
    }

    [Fact]
    public void Same_swatch_twice_stays_two_steps()
    {
        Scale.Set(2, 4); uint a = Scale.At(2); Scale.Set(3, 4); uint b = Scale.At(3);
        Assert.NotEqual(a, b);
        Scale.Set(2, 9);
        Assert.Equal(Scale.At(2), Scale.Live(a)); Assert.Equal(b, Scale.Live(b));
    }

    [Fact]
    public void Fixed_colours_are_left_alone()
    {
        Scale.Choose("old");   // uses the same four hues as Finance's lines
        foreach (uint c in new uint[] { 0x3CC4F5, 0x4ED67E, 0xFFD60A, 0x8478E0, 0xE3E8EE, 0x9DB9DA }) Assert.Equal(c, Scale.Live(c));
    }

    [Fact]
    public void Grade_is_read_from_the_scale_first()
    {
        foreach (var p in Scale.Presets)
        {
            Scale.Choose(p.Key);
            var g = Enumerable.Range(0, 8).Select(i => { uint c = Scale.Plain(i); return Scale.GradeOf((byte)(c >> 16), (byte)(c >> 8), (byte)c); });
            Assert.Equal(new[] { 0, 0, 1, 1, 1, 2, 2, 2 }, g);
        }
        Assert.Equal(-1, Scale.GradeOf(227, 232, 238));
    }
}
