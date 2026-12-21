using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Outlier.Tests;

// The scale is one static state, as in the game: each test starts from the default.
public class ScaleTests : IDisposable
{
    private static Scale.Ramp A => Scale.Attributes;
    private static Scale.Ramp P => Scale.Percentiles;
    public ScaleTests() => Dispose();
    public void Dispose() { A.Load("clear"); P.Load("gradient"); }

    [Theory]
    [InlineData(1, 0)] [InlineData(4, 0)] [InlineData(5, 1)] [InlineData(7, 1)] [InlineData(8, 2)] [InlineData(9, 2)] [InlineData(10, 3)] [InlineData(11, 3)]
    [InlineData(12, 4)] [InlineData(13, 4)] [InlineData(14, 5)] [InlineData(15, 5)] [InlineData(16, 6)] [InlineData(19, 6)] [InlineData(20, 7)]
    public void Attributes_fall_in_their_steps(int v, int step) => Assert.Equal(step, A.Step(v));

    // Nathan 21 Dec 22:28: "split the percentiles into 8. This will be particularly useful for player comparisons"
    [Fact]
    public void Percentiles_have_eight_bands_even_about_50()
    {
        Assert.Equal(new[] { 0, 0, 1, 1, 2, 2, 3, 3, 4, 4, 5, 5, 6, 6, 7, 7 }, new[] { 0, 9, 10, 24, 25, 39, 40, 49, 50, 59, 60, 74, 75, 89, 90, 100 }.Select(p => P.Step(p)));
        Assert.Equal(8, Enumerable.Range(0, 8).Select(i => Scale.Band(P.From[i])).Distinct().Count());
        for (int i = 1; i < 8; i++) Assert.Equal(100, P.From[i] + P.From[8 - i]);
    }

    [Fact]
    public void A_score_has_the_colour_of_the_figure_shown()
    {
        for (int k = 0; k <= 1000; k++)
        {
            float t = k / 1000f;
            Assert.Equal(Scale.Band((int)MathF.Round(t * 100, MidpointRounding.ToEven)), Scale.Band(t));
        }
        Assert.Equal(Scale.Band(0), Scale.Band(float.NaN));
        Assert.Equal(Scale.Band(100), Scale.Band(float.PositiveInfinity));
    }

    [Fact]
    public void Verdicts_come_from_the_percentiles()
    {
        foreach (var p in Scale.Presets)
        {
            P.Choose(p.Key);
            Assert.Equal(4, new[] { Scale.Low, Scale.Mid, Scale.Good, Scale.Top }.Distinct().Count());
            Assert.Equal(new uint[] { 0, Scale.Mid, Scale.Good }, new[] { 6.9f, 7.0f, 7.5f }.Select(Scale.Rating));
        }
    }

    [Fact]
    public void The_two_scales_are_changed_apart()
    {
        uint attr = Scale.Attr(20), pct = Scale.Band(95);
        P.Choose("cb"); P.Set(7, 3);
        Assert.Equal(attr, Scale.Attr(20)); Assert.NotEqual(pct, Scale.Band(95)); Assert.Equal(Scale.Band(95), Scale.Live(pct));
        A.Choose("old");
        Assert.Equal(Scale.Attr(20), Scale.Live(attr)); Assert.Equal(Scale.Band(95), Scale.Live(pct));
        Assert.Equal("old", A.Save()); Assert.Equal("cb, 90=4", P.Save());
        Assert.Equal(new[] { "olr-scale-old", "olr-data-cb", "olr-b3-c03" }, Scale.Classes());
    }

    [Fact]
    public void Default_runs_red_amber_green()
    {
        double Hue(uint c)
        {
            double r = c >> 16 & 255, g = c >> 8 & 255, b = c & 255, mx = Math.Max(r, Math.Max(g, b)), mn = Math.Min(r, Math.Min(g, b)), d = mx - mn;
            return mx == r ? 60 * ((g - b) / d) : mx == g ? 60 * ((b - r) / d + 2) : 60 * ((r - g) / d + 4);
        }
        foreach (string key in new[] { "clear", "gradient" })
        {
            var h = Scale.Presets.First(p => p.Key == key).Rgb.Select(Hue).ToArray();
            for (int i = 1; i < h.Length; i++) Assert.True(h[i] >= h[i - 1], $"{key} step {i}: {h[i]:0} after {h[i - 1]:0}");
            Assert.InRange(h[0], -8, 10); Assert.InRange(h[3], 35, 50); Assert.InRange(h[7], 110, 152);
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

    // 0.10.3 (Nathan: "the colours wash out"): of the default's colours, neighbours that differ at all differ clearly, each
    // is strong, and it has no pale one. OKLab, distance x100; 0.10.0's Classic had 5.5 between 12-13 and 14-15, chroma 0.15.
    [Fact]
    public void Attributes_do_not_wash_out()
    {
        double Lin(uint v) { double c = v / 255.0; return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4); }
        (double L, double A, double B) Lab(uint x)
        {
            double r = Lin(x >> 16 & 255), g = Lin(x >> 8 & 255), b = Lin(x & 255);
            double l = Math.Cbrt(.4122214708 * r + .5363325363 * g + .0514459929 * b), m = Math.Cbrt(.2119034982 * r + .6806995451 * g + .1073969566 * b), s = Math.Cbrt(.0883024619 * r + .2817188376 * g + .6299787005 * b);
            return (.2104542553 * l + .7936177850 * m - .0040720468 * s, 1.9779984951 * l - 2.4285922050 * m + .4505937099 * s, .0259040371 * l + .7827717662 * m - .8086757660 * s);
        }
        var c = A.Default.Rgb;
        foreach (uint x in c) { var q = Lab(x); Assert.True(Math.Sqrt(q.A * q.A + q.B * q.B) >= 0.155 && q.L <= 0.83, $"{x:X6}"); }
        for (int i = 1; i < 8; i++)
        {
            if (c[i] == c[i - 1]) continue;
            var (p, q) = (Lab(c[i - 1]), Lab(c[i]));
            double d = 100 * Math.Sqrt(Math.Pow(p.L - q.L, 2) + Math.Pow(p.A - q.A, 2) + Math.Pow(p.B - q.B, 2));
            Assert.True(d >= 9, $"{c[i - 1]:X6} {c[i]:X6} {d:0.0}");
        }
    }

    [Fact]
    public void Saved_choice_comes_back()
    {
        A.Choose("gradient"); A.Set(7, 7); A.Set(0, 23);
        string line = A.Save();
        Assert.Equal("gradient, 1=24, 20=8", line);
        var now = Enumerable.Range(0, 8).Select(A.Plain).ToArray();
        A.Choose("clear");
        Assert.Equal("clear", A.Save());
        Assert.True(A.Load(line));
        Assert.Equal(now, Enumerable.Range(0, 8).Select(A.Plain));
        Assert.Equal(new[] { "olr-scale-gradient", "olr-a1-c23", "olr-a20-c07" }, Scale.Classes());
    }

    [Theory]
    [InlineData("nonsense", "clear")] [InlineData("classic", "clear")] [InlineData("gradient, 3=4", "gradient")] [InlineData("old, 20=99", "old")] [InlineData("cb, 20", "cb")] [InlineData("20=x, cb", "clear")]
    public void A_line_not_understood_leaves_the_preset(string line, string kept) { Assert.False(A.Load(line)); Assert.Equal(kept, A.Save()); }

    [Fact]
    public void Empty_line_is_the_default()
    {
        foreach (var r in new[] { A, P }) { Assert.True(r.Load("")); Assert.True(r.Load(null)); }
        Assert.Equal("clear", A.Save()); Assert.Equal("gradient", P.Save()); Assert.Empty(Scale.Classes());
    }

    // What the recolouring in the game stands on: a colour ever shown names one step, whatever is chosen after it.
    [Fact]
    public void A_colour_shown_always_finds_its_step()
    {
        var shown = new Dictionary<uint, int>();
        uint At(int i) => i < 8 ? A.At(i) : P.At(i - 8);
        uint Plain(int i) => i < 8 ? A.Plain(i) : P.Plain(i - 8);
        void See() { for (int i = 0; i < 16; i++) { uint c = At(i); if (shown.TryGetValue(c, out int s)) Assert.Equal(s, i); shown[c] = i; } }
        var rnd = new Random(7);
        See();
        for (int k = 0; k < 3000; k++)
        {
            var r = rnd.Next(2) == 0 ? A : P;
            if (k % 40 == 0) r.Choose(Scale.Presets[rnd.Next(Scale.Presets.Length)].Key); else r.Set(rnd.Next(8), rnd.Next(-1, 24));
            See();
            foreach (var (c, s) in shown) Assert.Equal(At(s), Scale.Live(c));
            for (int i = 0; i < 16; i++)
                for (int sh = 0; sh < 24; sh += 8)
                    Assert.True(Math.Abs((int)(At(i) >> sh & 255) - (int)(Plain(i) >> sh & 255)) <= 3);
        }
    }

    [Fact]
    public void Same_swatch_twice_stays_two_steps()
    {
        A.Set(2, 4); uint a = A.At(2); A.Set(3, 4); uint b = A.At(3);
        Assert.NotEqual(a, b);
        A.Set(2, 9);
        Assert.Equal(A.At(2), Scale.Live(a)); Assert.Equal(b, Scale.Live(b));
    }

    [Fact]
    public void Fixed_colours_are_left_alone()
    {
        A.Choose("old"); P.Choose("old");   // uses the same four hues as Finance's lines
        foreach (uint c in new uint[] { 0x3CC4F5, 0x4ED67E, 0xFFD60A, 0x8478E0, 0xE3E8EE, 0x9DB9DA }) Assert.Equal(c, Scale.Live(c));
    }

    [Fact]
    public void Grade_is_read_from_the_scale_first()
    {
        foreach (var r in new[] { A, P })
            foreach (var p in Scale.Presets)
            {
                A.Choose(p.Key); P.Choose(p.Key);
                var g = Enumerable.Range(0, 8).Select(i => { uint c = r.Plain(i); return Scale.GradeOf((byte)(c >> 16), (byte)(c >> 8), (byte)c); });
                Assert.Equal(new[] { 0, 0, 1, 1, 1, 2, 2, 2 }, g);
            }
        Dispose();
        foreach (var r in new[] { A, P })
            Assert.Equal(new[] { 0, 0, 1, 1, 1, 2, 2, 2 }, Enumerable.Range(0, 8).Select(i => { uint c = r.Plain(i); return Scale.GradeOf((byte)(c >> 16), (byte)(c >> 8), (byte)c); }));
        Assert.Equal(-1, Scale.GradeOf(227, 232, 238));
    }
}
