using System;

namespace Outlier;

// The ground of every pizza of ours: the whole disc out to 100, the lines between its slices, and its edge.
// The owner 25 Dec 2026 16:08, on 0.32: "The outlier graph needs to load fully without being hovered; the first looks like he's performing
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

// Where a pizza's slices lie, for the mouse. The owner 25 Dec 2026 16:10: "Highlighting the hovered stat throughout would be a nice touch, too".
// Keys: what each slice stands for, as the rows beside it are called that light up with it.
internal sealed class Pie
{
    public float X, Y, Core, R, First;         // First: where slice 0 begins, in degrees from the top, clockwise
    public string[] Keys = Array.Empty<string>();
    public float[] Reach = Array.Empty<float>();       // how far out each one comes; 0: it has no figure
    public uint[] Ink = Array.Empty<uint>();
    public Func<int, (string Title, System.Collections.Generic.List<(string, string)> Rows)> Says;     // null: its figures stand round it, no tip
    public int N => Keys.Length;

    // the slice at a place, or -1. The middle is nobody's; just outside the edge still counts
    internal int At(float x, float y)
    {
        double dx = x - X, dy = y - Y, d = Math.Sqrt(dx * dx + dy * dy);
        if (N == 0 || d < Core * 0.5 || d > R + 6) return -1;
        double a = (Math.Atan2(dx, -dy) * 180 / Math.PI - First) % 360; if (a < 0) a += 360;
        return Math.Min(N - 1, (int)(a * N / 360));
    }

    internal void Zoom(float k) { X *= k; Y *= k; Core *= k; R *= k; Reach = Array.ConvertAll(Reach, q => q * k); }

    // Drawn over the pizza: the slice's whole width a little lighter, what it reaches lighter still with a clear outline. See-through, so
    // the average on it stays to be seen.
    internal void Light(IPen p, int i)
    {
        if (i < 0 || i >= N) return;
        p.Area(Slice(i, R), Olr.White, 0.09f);
        if (Reach[i] <= Core) { p.Path(Slice(i, R), Olr.White, 0.5f, 1.5f, true); return; }
        var v = Slice(i, Reach[i]);
        p.Area(v, Olr.White, 0.2f);
        p.Path(v, Edge(Ink[i]), 1, 2.4f, true);
    }
    internal static uint Edge(uint ink) => Theme.Mix(ink, Olr.White, 0.75);

    private float[] Slice(int i, float r)
    {
        double from = First + i * 360.0 / N + 0.8, to = First + (i + 1) * 360.0 / N - 0.8;
        int k = Math.Max(2, (int)Math.Ceiling((to - from) / 5)); var v = new float[(k + 1) * 4];
        for (int j = 0; j <= k; j++)
        {
            double a = (from + (to - from) * j / k) * Math.PI / 180; float sin = (float)Math.Sin(a), cos = (float)Math.Cos(a);
            v[j * 2] = X + r * sin; v[j * 2 + 1] = Y - r * cos;
            int o = v.Length - 2 - j * 2; v[o] = X + Core * sin; v[o + 1] = Y - Core * cos;
        }
        return v;
    }
}
