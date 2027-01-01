using System;

namespace Outlier;

// 0.9.4 (owner 21 Dec 21:09: "Can the highlighted dot reflect the team's colours - Roda should be yellow, Liverpool would
// be red, etc."): which of a club's colours marks it on Outlier's graphs, and the two shades drawn. Plain numbers, no
// Unity or FM types (tests: plugin/Outlier.Tests/ClubInkTests.cs); ClubTint asks FM for the colours.
internal static class ClubInk
{
    internal const uint None = 0xFF5FAE;        // no club colour known: Outlier's own highlight
    internal const uint Light = 0xE8EDF2;       // a black, white or grey club
    private const uint Panel = 0x1A222D;        // what the graphs are drawn on
    internal const double MarkRatio = 2.6, InkRatio = 4.5;   // dots and columns (a white ring helps the dots); text

    // The first colour with a hue of its own; a club with none (black and white) is marked near white; none known: null.
    internal static uint? Pick(params uint?[] colours)
    {
        bool any = false;
        foreach (var c in colours)
        {
            if (c is not { } x) continue;
            any = true;
            var (_, s, v) = Hsv(x);
            if (s >= 0.28 && v >= 0.16) return x;
        }
        return any ? Light : null;
    }

    // Of two colours with a hue the one seen best on the panel (a competition's dark purple beside its orange: the orange)
    internal static uint? Seen(uint? a, uint? b)
    {
        bool Hue(uint? c) => c is { } x && Hsv(x) is var (_, s, v) && s >= 0.28 && v >= 0.16;
        return Hue(a) && Hue(b) ? Contrast(a.Value, Panel) >= Contrast(b.Value, Panel) ? a : b : Pick(a, b);
    }

    // The colour as it is where it stands out enough on the panel; else brighter, then paler, only as far as needed.
    internal static uint Lift(uint c, double ratio)
    {
        if (Contrast(c, Panel) >= ratio) return c;
        var (h, s, v) = Hsv(c);
        for (; v < 1; v = Math.Min(1, v + 0.01)) { uint x = Rgb(h, s, v); if (Contrast(x, Panel) >= ratio) return x; }
        for (; s > 0; s = Math.Max(0, s - 0.01)) { uint x = Rgb(h, s, 1); if (Contrast(x, Panel) >= ratio) return x; }
        return 0xFFFFFF;
    }

    internal static double Contrast(uint a, uint b)
    {
        double x = Lum(a), y = Lum(b);
        return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
    }

    private static double Lum(uint c)
    {
        static double L(uint v) { double x = v / 255.0; return x <= 0.04045 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4); }
        return 0.2126 * L((c >> 16) & 255) + 0.7152 * L((c >> 8) & 255) + 0.0722 * L(c & 255);
    }

    private static (double H, double S, double V) Hsv(uint c)
    {
        double r = ((c >> 16) & 255) / 255.0, g = ((c >> 8) & 255) / 255.0, b = (c & 255) / 255.0;
        double hi = Math.Max(r, Math.Max(g, b)), lo = Math.Min(r, Math.Min(g, b)), d = hi - lo;
        double h = d < 1e-9 ? 0 : hi == r ? ((g - b) / d + 6) % 6 : hi == g ? (b - r) / d + 2 : (r - g) / d + 4;
        return (h, hi <= 0 ? 0 : d / hi, hi);
    }

    private static uint Rgb(double h, double s, double v)
    {
        double F(double n) { double k = (n + h) % 6; return v - v * s * Math.Max(0, Math.Min(1, Math.Min(k, 4 - k))); }
        static uint B(double x) => (uint)Math.Clamp((int)Math.Round(x * 255), 0, 255);
        return B(F(5)) << 16 | B(F(3)) << 8 | B(F(1));
    }
}
