using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Outlier.Tests;

// The scale is one static state, as in the game: each test starts from the default.
[Collection("the scale")]
public class ScaleTests : IDisposable
{
    private static Scale.Ramp A => Scale.Attributes;
    private static Scale.Ramp P => Scale.Percentiles;
    public ScaleTests() => Dispose();
    public void Dispose() { A.Load("gradient"); P.Load("gradient"); }

    [Theory]
    [InlineData(1, 0)] [InlineData(4, 0)] [InlineData(5, 1)] [InlineData(7, 1)] [InlineData(8, 2)] [InlineData(9, 2)] [InlineData(10, 3)] [InlineData(11, 3)]
    [InlineData(12, 4)] [InlineData(13, 4)] [InlineData(14, 5)] [InlineData(15, 5)] [InlineData(16, 6)] [InlineData(19, 6)] [InlineData(20, 7)]
    public void Attributes_fall_in_their_steps(int v, int step) => Assert.Equal(step, A.Step(v));

    // The owner 21 Dec 22:59: "I want them pretty even: 0-14, 15-29, 30-44, 45-59, 60-74, 75-89, 90-99, 100. With the same colours."
    [Fact]
    public void Percentiles_have_the_owners_eight_bands()
    {
        Assert.Equal(new[] { 0, 0, 1, 1, 2, 2, 3, 3, 4, 4, 5, 5, 6, 6, 7 }, new[] { 0, 14, 15, 29, 30, 44, 45, 59, 60, 74, 75, 89, 90, 99, 100 }.Select(p => P.Step(p)));
        Assert.Equal(new[] { "0\u201314", "15\u201329", "30\u201344", "45\u201359", "60\u201374", "75\u201389", "90\u201399", "100" }, P.Names);
        Assert.Equal(new uint[] { 0xEC4650, 0xF0632F, 0xF58F2A, 0xF9B52B, 0xE8CF2E, 0x94C43A, 0x43B649, 0x14CC73 }, Enumerable.Range(0, 8).Select(P.Plain));
        Assert.NotEqual(Scale.Band(99), Scale.Band(100));
    }

    // "100th percentile should stand out from 90th percentile": 100 is the best of the group and nobody else, however small
    // or large the group is (each figure's place among the others, not its share of the group: that put the best of 27 at 98).
    [Theory]
    [InlineData(17)] [InlineData(27)] [InlineData(50)] [InlineData(400)]
    public void Only_the_best_of_a_group_is_the_100th(int n)
    {
        var pct = Enumerable.Range(0, n).Select(below => Scale.Percentile(below, 1, n)).ToArray();
        Assert.Equal(0, pct[0]); Assert.Equal(100, pct[n - 1]); Assert.InRange(pct[n - 2], 90, 99); Assert.Equal(50, pct[(n - 1) / 2], 3.5);
        for (int i = 1; i < n; i++) Assert.True(pct[i] >= pct[i - 1]);
        // where less is better the order turns round
        Assert.Equal(pct.Reverse(), Enumerable.Range(0, n).Select(below => Scale.Percentile(below, 1, n, true)));
    }

    [Fact]
    public void Percentile_of_ties_of_an_outsider_and_of_one_alone()
    {
        Assert.Equal(new[] { 25, 75 }, new[] { Scale.Percentile(0, 2, 3), Scale.Percentile(1, 2, 3) });   // two level: halfway over both places
        Assert.Equal(50, Scale.Percentile(0, 20, 20));      // all level
        Assert.Equal(95, Scale.Percentile(18, 2, 20), 3.0); // two level at the top: neither is the best
        // a figure that is not one of the group's (a loan player's, the average): between its neighbours, 0 and 100 outside them
        Assert.Equal(new[] { 0, 5, 45, 95, 100 }, new[] { 0, 1, 5, 10, 11 }.Select(below => Scale.Percentile(below, 0, 11)));
        Assert.Equal(50, Scale.Percentile(0, 1, 1)); Assert.Equal(50, Scale.Percentile(0, 0, 0));
    }

    [Fact]
    public void Percentile_of_a_value_among_a_list()
    {
        var all = new[] { 6.4f, 6.8f, 7.0f, 7.0f, 7.9f };
        Assert.Equal(new[] { 0, 25, 62, 100 }, new[] { 6.4f, 6.8f, 7.0f, 7.9f }.Select(v => Scale.Percentile(all, v)));
        Assert.Equal(new[] { 100, 75, 38, 0 }, new[] { 6.4f, 6.8f, 7.0f, 7.9f }.Select(v => Scale.Percentile(all, v, true)));
        Assert.Equal(100, Scale.Percentile(all, 7.8999996f, near: 1e-5f));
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
        }
    }

    [Fact]
    public void The_two_scales_are_changed_apart()
    {
        uint attr = Scale.Attr(20), pct = Scale.Band(100);
        P.Choose("cb"); P.Set(7, 3);
        Assert.Equal(attr, Scale.Attr(20)); Assert.NotEqual(pct, Scale.Band(100)); Assert.Equal(Scale.Band(100), Scale.Live(pct));
        A.Choose("old");
        Assert.Equal(Scale.Attr(20), Scale.Live(attr)); Assert.Equal(Scale.Band(100), Scale.Live(pct));
        Assert.Equal("old", A.Save()); Assert.Equal("cb, 100=4", P.Save());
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
            Assert.InRange(h[0], -8, 10); Assert.InRange(h[3], key == "clear" ? 20 : 35, 50); Assert.InRange(h[7], 110, 152);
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

    // 0.10.3 (owner: "the colours wash out"): of the attributes' default then, Four colours now, neighbours that differ at all differ clearly, each
    // is strong, and it has no pale one. OKLab, distance x100; 0.10.0's Classic had 5.5 between 12-13 and 14-15, chroma 0.15.
    [Fact]
    public void Four_colours_do_not_wash_out()
    {
        double Lin(uint v) { double c = v / 255.0; return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4); }
        (double L, double A, double B) Lab(uint x)
        {
            double r = Lin(x >> 16 & 255), g = Lin(x >> 8 & 255), b = Lin(x & 255);
            double l = Math.Cbrt(.4122214708 * r + .5363325363 * g + .0514459929 * b), m = Math.Cbrt(.2119034982 * r + .6806995451 * g + .1073969566 * b), s = Math.Cbrt(.0883024619 * r + .2817188376 * g + .6299787005 * b);
            return (.2104542553 * l + .7936177850 * m - .0040720468 * s, 1.9779984951 * l - 2.4285922050 * m + .4505937099 * s, .0259040371 * l + .7827717662 * m - .8086757660 * s);
        }
        var c = Scale.Presets.First(p => p.Key == "clear").Rgb;
        foreach (uint x in c) { var q = Lab(x); Assert.True(Math.Sqrt(q.A * q.A + q.B * q.B) >= 0.155 && q.L <= 0.88, $"{x:X6}"); }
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
        A.Choose("clear"); A.Set(7, 7); A.Set(0, 23);
        string line = A.Save();
        Assert.Equal("clear, 1=24, 20=8", line);
        var now = Enumerable.Range(0, 8).Select(A.Plain).ToArray();
        A.Choose("cb");
        Assert.Equal("cb", A.Save());
        Assert.True(A.Load(line));
        Assert.Equal(now, Enumerable.Range(0, 8).Select(A.Plain));
        Assert.Equal(new[] { "olr-scale-clear", "olr-a1-c23", "olr-a20-c07" }, Scale.Classes());
    }

    [Theory]
    [InlineData("nonsense", "gradient")] [InlineData("classic", "gradient")] [InlineData("gradient, 3=4", "gradient")] [InlineData("old, 20=99", "old")] [InlineData("cb, 20", "cb")] [InlineData("20=x, cb", "gradient")]
    public void A_line_not_understood_leaves_the_preset(string line, string kept) { Assert.False(A.Load(line)); Assert.Equal(kept, A.Save()); }

    // a choice saved before 0.10.7 names the steps by their old limits (0, 10, 25, 40, 50, 60, 75, 90)
    [Theory]
    [InlineData("cb, 10=4, 40=2", "cb, 15=4, 45=2")] [InlineData("gradient, 50=4, 75=2, 90=1", "gradient, 60=4, 90=2, 100=1")] [InlineData("gradient, 45=4, 90=1", "gradient, 45=4, 90=1")]
    public void An_older_saved_choice_keeps_its_steps(string line, string now) { Assert.True(P.Load(line)); Assert.Equal(now, P.Save()); }

    [Fact]
    public void Empty_line_is_the_default()
    {
        foreach (var r in new[] { A, P }) { Assert.True(r.Load("")); Assert.True(r.Load(null)); }
        Assert.Equal("gradient", A.Save()); Assert.Equal("gradient", P.Save()); Assert.Empty(Scale.Classes());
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
                // steps that share a colour share the grade of the first of them
                Assert.Equal(Enumerable.Range(0, 8).Select(i => new[] { 0, 0, 1, 1, 1, 2, 2, 2 }[Array.IndexOf(p.Rgb, p.Rgb[i])]), g);
            }
        Dispose();
        foreach (var r in new[] { A, P })
            Assert.Equal(new[] { 0, 0, 1, 1, 1, 2, 2, 2 }, Enumerable.Range(0, 8).Select(i => { uint c = r.Plain(i); return Scale.GradeOf((byte)(c >> 16), (byte)(c >> 8), (byte)c); }));
        Assert.Equal(-1, Scale.GradeOf(227, 232, 238));
    }

    // The owner 25 Dec 2026 16:04, with attributes in blue and ratings still red and green: "Shouldn't average ratings also update?"
    [Fact]
    public void A_set_is_for_attributes_and_percentiles_and_a_single_colour_for_one()
    {
        foreach (var p in Scale.Presets) { Scale.ChooseSet(p.Key); Assert.Equal(p, A.Base); Assert.Equal(p, P.Base); }
        Scale.ChooseSet("cb"); A.Set(3, 5); Assert.False(P.Edited);
        // a file from before: the attributes' set alone was chosen
        A.Load("cb"); P.Load("gradient"); Assert.True(Scale.Join()); Assert.Equal("cb", P.Save()); Assert.False(Scale.Join());
        A.Load("cb"); P.Load("gradient, 100=3"); Assert.False(Scale.Join());        // the player's own stay
        A.Load("gradient"); P.Load("old"); Assert.False(Scale.Join());
    }

    [Fact]
    public void A_set_changes_no_limit()
    {
        A.LoadLimits("8, 9, 10, 11, 15, 19, 20"); var was = A.From.ToArray();
        foreach (var p in Scale.Presets) { Scale.ChooseSet(p.Key); Assert.Equal(was, A.From); }
        A.Limits();
    }

    // Good and bad where nothing is counted follow the set, and are told again after a change
    [Fact]
    public void Good_and_bad_follow_the_set()
    {
        var marks = new uint[] { Olr.Good, Olr.GoodText, Olr.Bad, Olr.BadText, Olr.Amber }; var seen = marks.Select(Theme.Map).ToArray();
        uint wash = Theme.Mix(Olr.Tile, Olr.Good, 0.3), first = wash;
        foreach (string set in new[] { "cb", "one", "gradient", "medals" })
        {
            Scale.ChooseSet(set);
            for (int i = 0; i < marks.Length; i++) { Assert.Equal(Theme.Map(marks[i]), Scale.Live(seen[i])); seen[i] = Theme.Map(marks[i]); }
            Assert.Equal(A.At(6), Theme.Map(Olr.Good)); Assert.Equal(A.At(0), Theme.Map(Olr.Bad)); Assert.Equal(A.At(3), Theme.Map(Olr.Amber));
            wash = Theme.Live(wash); Assert.Equal(Theme.Blend(Theme.Map(Olr.Tile), A.At(6), 0.3), wash); Assert.Equal(wash, Theme.Map(first));
        }
    }

    // The sets are drawn in their own colours in the tab, so none of theirs may be one that is swapped
    [Fact]
    public void No_set_has_a_colour_of_the_judgements()
    {
        foreach (uint c in Scale.Presets.SelectMany(p => p.Rgb).Concat(Scale.Swatches)) { Assert.Equal(c, Scale.Judge(c)); Assert.Equal(c, Theme.Raw(c)); }
    }

    [Fact]
    public void Colours_of_ones_own_are_kept_beside_a_ready_made_set()
    {
        A.Load("cb"); A.Set(2, 4); A.Keep(); string mine = A.Save(); var rgb = Enumerable.Range(0, 8).Select(A.Plain).ToArray();
        Scale.ChooseSet("one"); A.Keep(); Assert.Equal(mine, A.Mine); Assert.Equal("one", A.Save()); Assert.Equal(rgb, A.MineRgb()); Assert.Equal("one", A.Save());
        A.KeepAs(""); Assert.Null(A.MineRgb()); A.KeepAs("cb"); Assert.Equal("", A.Mine); A.KeepAs(mine); Assert.Equal(mine, A.Mine); Assert.Equal("one", A.Save()); A.KeepAs("");
    }

    // The tab looks at the kept set each time it is drawn, and draws anew whenever a scale has changed
    [Fact]
    public void Looking_at_ones_own_set_changes_nothing()
    {
        A.KeepAs("cb, 20=8"); Scale.ChooseSet("medals"); int was = Scale.Version;
        Assert.Equal(Scale.Swatches[7], A.MineRgb()[7]); A.KeepAs("clear, 1=3"); Assert.Equal(was, Scale.Version); Assert.Equal("medals", A.Save()); A.KeepAs("");
    }

    // What a thing is, not how good: no set changes it
    [Fact]
    public void Cards_and_injuries_keep_their_colour()
    {
        foreach (var p in Scale.Presets) { Scale.ChooseSet(p.Key); Assert.Equal(Olr.Card, Theme.Map(Olr.Card)); Assert.Equal(Olr.Still, Theme.Map(Olr.Still)); }
    }

    // One step beside another: every set tells good from bad, and on fills the middle is not near white (the colour-blind set's was, 0.32)
    [Fact]
    public void The_colour_blind_set_has_no_pale_middle()
    {
        foreach (uint c in Scale.Presets.First(p => p.Key == "cb").Rgb) { uint hi = Math.Max(c >> 16 & 255, Math.Max(c >> 8 & 255, c & 255)), lo = Math.Min(c >> 16 & 255, Math.Min(c >> 8 & 255, c & 255)); Assert.True((hi - lo) / (double)hi >= 0.25, $"{c:X6}"); }
    }
}
