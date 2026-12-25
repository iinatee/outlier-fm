using System;

namespace Outlier;

// The ground of every pizza of ours: the whole disc out to 100, the lines between its slices, and its edge.
// Nathan 25 Dec 2026 16:08, on 0.32: "The outlier graph needs to load fully without being hovered; the first looks like he's performing
// brilliantly compared to the second". The slices' ground was Olr.Bar, which the tidy of 0.31 had made the very colour of FM's panel at rest
// (1D2632, measured in his picture): only the ring at the middle was left to see, and it read as the edge. The panel is lighter under
// the mouse, so there the disc showed. Now the disc is darker than any panel, and the edge, lighter than any of them, shows by itself where
// a panel is as dark. In every theme (WheelGroundTests).
internal static class WheelGround
{
    internal const uint Ground = Olr.Well, Split = Olr.Edge, Rim = Olr.EdgeStrong;

    // r: where 100 is; first: where one slice begins, in degrees from the top, clockwise; core: the middle, which has no slices
    internal static void Draw(IPen p, float x, float y, float r, int n, float first, float core)
    {
        p.Disc(x, y, r, Ground, 1);
        for (int i = 0; i < n && n > 1; i++)
        {
            double a = (first + i * 360.0 / n) * Math.PI / 180; float sin = (float)Math.Sin(a), cos = (float)Math.Cos(a);
            p.Line(x + core * sin, y - core * cos, x + r * sin, y - r * cos, Split, 1, 1);
        }
        p.Ring(x, y, r + 0.5f, Rim, 1, 1.5f);
    }
}
