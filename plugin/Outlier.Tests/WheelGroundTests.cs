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
}
