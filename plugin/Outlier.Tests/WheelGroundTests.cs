using System;
using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;

// A pizza's whole disc is seen on every panel, in every theme, without the mouse on it (Nathan 25 Dec 2026, on 0.32)
[Collection("the scale")]
public class WheelGroundTests
{
    private static double Contrast(uint a, uint b) { double x = Theme.Light(a), y = Theme.Light(b); return (Math.Max(x, y) + .05) / (Math.Min(x, y) + .05); }

    // the page, a panel, a panel of FM's at rest (its heading's colour) and under the mouse
    private static readonly uint[] Panels = { Olr.Deep, Olr.Well, Olr.Tile, Olr.Bar, Olr.Lifted };

    [Fact]
    public void Its_edge_shows_on_every_panel_in_every_theme()
    {
        foreach (var s in Theme.Sheets.Append(Theme.Own))
            foreach (uint panel in Panels)
            {
                uint P(uint c) => Theme.On(s, c);
                Assert.True(Contrast(P(WheelGround.Rim), P(panel)) >= 1.6, $"{s.Key}: edge on {panel:X6} {Contrast(P(WheelGround.Rim), P(panel)):0.00}");
                Assert.True(Contrast(P(WheelGround.Split), P(WheelGround.Ground)) >= 1.5, $"{s.Key}: lines between slices {Contrast(P(WheelGround.Split), P(WheelGround.Ground)):0.00}");
            }
        // the fault of 0.31 and 0.32: the ground was the panel's own colour
        Assert.NotEqual(Olr.Bar, WheelGround.Ground);
    }

    private sealed class Pen : IPen
    {
        public readonly List<string> Said = new(); public readonly List<float[]> Lines = new(); public float Disc_, Ring_;
        public void Disc(float x, float y, float r, uint c, float a) { Disc_ = r; Said.Add("disc"); }
        public void Ring(float x, float y, float r, uint c, float a, float w) { Ring_ = r; Said.Add("ring"); }
        public void Line(float x0, float y0, float x1, float y1, uint c, float a, float w, bool dashed = false) => Lines.Add(new[] { x0, y0, x1, y1 });
        public void Rect(float x, float y, float w, float h, uint c, float a) { }
        public void Area(float[] xy, uint c, float a) { }
        public void Path(float[] xy, uint c, float a, float w, bool closed = false) { }
        public void End() { }
    }

    [Fact]
    public void The_disc_reaches_a_hundred_and_a_line_stands_where_each_slice_begins()
    {
        var p = new Pen(); WheelGround.Draw(p, 100, 100, 50, 4, 0, 10);
        Assert.Equal(new[] { "disc", "ring" }, p.Said); Assert.Equal(50, p.Disc_); Assert.True(p.Ring_ >= 50);
        Assert.Equal(4, p.Lines.Count);
        Assert.Equal(new[] { 100f, 90f, 100f, 50f }, p.Lines[0].Select(v => MathF.Round(v, 3)));       // up
        Assert.Equal(new[] { 110f, 100f, 150f, 100f }, p.Lines[1].Select(v => MathF.Round(v, 3)));     // to the right
    }

    private static Pie Of(int n, float first) => new() { X = 100, Y = 80, Core = 8, R = 60, First = first, Keys = Enumerable.Range(0, n).Select(i => "k" + i).ToArray(), Ink = new uint[n], Reach = Enumerable.Repeat(40f, n).ToArray() };

    // the slice under the mouse is the one that is drawn there, wherever the first begins
    [Theory]
    [InlineData(8, 0f)]
    [InlineData(7, -25.7f)]
    [InlineData(12, 15f)]
    [InlineData(3, 300f)]
    public void The_mouse_finds_the_slice_it_is_on(int n, float first)
    {
        var pie = Of(n, first);
        for (int i = 0; i < n; i++)
            foreach (double part in new[] { 0.05, 0.5, 0.95 })
            {
                double a = (first + (i + part) * 360 / n) * Math.PI / 180;
                Assert.Equal(i, pie.At(100 + 45 * (float)Math.Sin(a), 80 - 45 * (float)Math.Cos(a)));
            }
        Assert.Equal(-1, pie.At(100, 80));
        Assert.Equal(-1, pie.At(100, 80 - 70));
    }

    private sealed class Shapes : IPen
    {
        public readonly List<float[]> Areas = new(), Paths = new();
        public void Disc(float x, float y, float r, uint c, float a) { }
        public void Ring(float x, float y, float r, uint c, float a, float w) { }
        public void Line(float x0, float y0, float x1, float y1, uint c, float a, float w, bool dashed = false) { }
        public void Rect(float x, float y, float w, float h, uint c, float a) { }
        public void Area(float[] xy, uint c, float a) => Areas.Add(xy);
        public void Path(float[] xy, uint c, float a, float w, bool closed = false) => Paths.Add(xy);
    }

    // the light lies on its own slice, out to what it reaches and no further, and a slice without a figure is lit too
    [Fact]
    public void The_light_stays_on_its_slice()
    {
        var pie = Of(9, 0); pie.Reach[4] = 0;
        for (int i = 0; i < 9; i++)
        {
            var p = new Shapes(); pie.Light(p, i);
            Assert.Single(p.Paths);
            foreach (var v in p.Areas.Concat(p.Paths))
                for (int j = 0; j < v.Length; j += 2)
                {
                    double x = v[j] - 100, y = v[j + 1] - 80, d = Math.Sqrt(x * x + y * y);
                    Assert.InRange(d, 7.9, 60.1);
                    if (d > 20) Assert.Equal(i, pie.At(v[j], v[j + 1]));
                }
            if (i != 4) Assert.True(Enumerable.Range(0, p.Paths[0].Length / 2).Max(j => Math.Sqrt(Math.Pow(p.Paths[0][j * 2] - 100, 2) + Math.Pow(p.Paths[0][j * 2 + 1] - 80, 2))) < 40.1);
        }
        var none = new Shapes(); pie.Light(none, -1); pie.Light(none, 9);
        Assert.Empty(none.Areas);
    }

    // its outline is told from the slice, from its neighbours and from the ground in every colour of the scale
    [Fact]
    public void The_outline_shows_on_every_band()
    {
        foreach (int pct in new[] { 5, 25, 45, 60, 75, 95 })
        {
            uint ink = Scale.Band(pct);
            Assert.True(Contrast(Pie.Edge(ink), ink) >= 1.35, $"{pct}: {Contrast(Pie.Edge(ink), ink):0.00}");
            Assert.True(Contrast(Pie.Edge(ink), WheelGround.Ground) >= 4.5);
        }
    }

    // Unity refuses to add or take out an element while it draws: a wheel of FM's only asks for its light there, and Tick gives it
    [Fact]
    public void NothingIsAddedToAWheelWhileItIsDrawn()
    {
        string s = System.IO.File.ReadAllText(System.IO.Path.Combine(Source(), "Charts.cs"));
        int a = s.IndexOf("void DrawPostfix("), b = s.IndexOf("private static void PointsPostfix(");
        Assert.True(a > 0 && b > a);
        string drawn = s.Substring(a, b - a);
        Assert.Contains("Unlit[", drawn);
        foreach (string no in new[] { "Lights(", ".Slices(", "Tip.Add(", "new Glow(", ".Out(" }) Assert.DoesNotContain(no, drawn);
    }
    private static string Source([System.Runtime.CompilerServices.CallerFilePath] string here = "") => System.IO.Path.Combine(System.IO.Path.GetDirectoryName(here), "..", "Outlier");
}
