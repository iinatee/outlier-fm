using System;
using System.Globalization;
using System.Text;

namespace Outlier;

// The zone maps' arithmetic, apart from the game (no Unity or FM calls, so it can be checked outside the game).
internal static class ZoneText
{
    // The penalty area in a picture of pw x ph under a line of text of the given height: as large as it fits with the D
    // (3.65 m) under it and 2 m each side, in the middle
    internal readonly record struct Plan(float X0, float Y0, float X1, float Y1, float Metre);
    internal static Plan BoxPlan(float pw, float ph, float key)
    {
        float top = key + 1f, m = MathF.Max(0.5f, MathF.Min((ph - top - 1f) / (16.5f + 3.65f), pw / (40.32f + 4f)));
        float w = 40.32f * m, x0 = (pw - w) / 2f;
        return new(x0, top, x0 + w, top + 16.5f * m, m);
    }

    // FM's three zones from left to right: its sentence says "far post" when the right one is the best, "near post" for the left
    internal static string BoxZone(int i, int n) => n != 3 ? null : i == 0 ? "Near post" : i == 1 ? "Centre" : "Far post";

    // FM's rich-text tags out ("<b>40%</b>"); a "<" with no ">" after it is text ("<1%")
    internal static string StripTags(string s)
    {
        if (string.IsNullOrEmpty(s) || s.IndexOf('<') < 0) return s;
        var sb = new StringBuilder(s.Length);
        int i = 0;
        while (i < s.Length)
        {
            if (s[i] == '<')
            {
                int end = s.IndexOf('>', i + 1);
                if (end > i) { i = end + 1; continue; }
            }
            sb.Append(s[i]);
            i++;
        }
        return sb.ToString();
    }

    // The first number in FM's figure ("40%" = 40, "4.5%" = 4.5, "4,5%" = 4.5, "-3" = -3)
    internal static float Number(string s)
    {
        if (string.IsNullOrEmpty(s)) return 0f;
        int i = 0;
        while (i < s.Length && !char.IsDigit(s[i])) i++;
        if (i == s.Length) return 0f;
        bool neg = i > 0 && s[i - 1] == '-';
        int j = i;
        while (j < s.Length && (char.IsDigit(s[j]) || ((s[j] == '.' || s[j] == ',') && j + 1 < s.Length && char.IsDigit(s[j + 1])))) j++;
        float.TryParse(s.Substring(i, j - i).Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v);
        return neg ? -v : v;
    }

    // Figures that add up to 100% (+/-3 for FM's rounding) are shares of one whole; so is anything over 100 (counts).
    internal static bool Shares(float[] v)
    {
        float sum = 0, max = 0;
        foreach (var x in v) { sum += x; max = MathF.Max(max, x); }
        return (v.Length > 1 && MathF.Abs(sum - 100f) <= 3f) || max > 100f;
    }

    // Each bar's height in its zone: shares against the largest (which fills the zone below its chip), anything else
    // against 100%; a figure above 0 is never shorter than minH, 0 has no bar.
    internal static float[] BarHeights(float[] v, float[] zoneH, float chipRoom, float minH)
    {
        bool shares = Shares(v);
        float max = 0;
        foreach (var x in v) max = MathF.Max(max, x);
        var h = new float[v.Length];
        for (int i = 0; i < v.Length; i++)
        {
            float room = MathF.Max(4f, zoneH[i] - chipRoom);
            float t = shares ? (max > 0 ? v[i] / max : 0f) : Math.Clamp(v[i] / 100f, 0f, 1f);
            h[i] = v[i] > 0 ? MathF.Min(room, MathF.Max(minH, room * t)) : 0f;
        }
        return h;
    }

    // A chip above its bar, or inside the bar's top when the zone has no room above it
    internal static float ChipTop(float zoneY0, float zoneY1, float barTop, float chipH, float gap)
    {
        float top = barTop - chipH - gap;
        if (top < zoneY0 + 1f) top = MathF.Min(barTop + gap, zoneY1 - chipH - 1f);
        return top;
    }

    // 0.7.70 (Screens B71: the flat pitch is made bigger where a tile's competition line is hidden, and FM's zone row
    // keeps its 47-unit items, so it no longer spans the picture). FM's row of zones is spread over the picture in
    // proportion: across its whole width (touchlines at its edges) and, when FM's list stops short of the picture's
    // foot, down to the same inset from the foot as from the head. At FM's own size (6 x 47 on the 280 x 176 picture)
    // nothing moves by more than a few units. Rects in the picture's coordinates, changed in place; true when moved.
    internal static bool Spread(float[] x0, float[] y0, float[] x1, float[] y1, float pw, float ph)
    {
        int n = x0.Length;
        if (n == 0 || y0.Length != n || x1.Length != n || y1.Length != n || !(pw >= 20f) || !(ph >= 20f)) return false;
        float ux0 = float.MaxValue, uy0 = float.MaxValue, ux1 = float.MinValue, uy1 = float.MinValue;
        for (int i = 0; i < n; i++) { ux0 = MathF.Min(ux0, x0[i]); uy0 = MathF.Min(uy0, y0[i]); ux1 = MathF.Max(ux1, x1[i]); uy1 = MathF.Max(uy1, y1[i]); }
        float uw = ux1 - ux0, uh = uy1 - uy0;
        if (!(uw >= 10f) || !(uh >= 10f)) return false;
        float tx0 = 0f, tx1 = pw;
        float ty0 = uy0, ty1 = MathF.Max(uy1, ph - MathF.Max(uy0, 0f));
        if (MathF.Abs(tx0 - ux0) < 0.05f && MathF.Abs(tx1 - ux1) < 0.05f && MathF.Abs(ty1 - uy1) < 0.05f) return false;
        float sx = (tx1 - tx0) / uw, sy = (ty1 - ty0) / uh;
        for (int i = 0; i < n; i++)
        {
            x0[i] = tx0 + (x0[i] - ux0) * sx; x1[i] = tx0 + (x1[i] - ux0) * sx;
            y0[i] = ty0 + (y0[i] - uy0) * sy; y1[i] = ty0 + (y1[i] - uy0) * sy;
        }
        return true;
    }

    // No intensity from FM: the figure's place against the largest gives the colour step
    internal static int StepByFigure(float v, float max)
    {
        float t = max > 0 ? v / max : 0f;
        return t >= 0.85f ? 8 : t >= 0.55f ? 6 : t >= 0.3f ? 4 : 2;
    }

    // A bar on the flat pitch is a zone's share of one whole, which is neither good nor bad (0.10.0's run: the biggest share
    // of Possession Lost was the best green under "Performing below an average level"): steel, lighter the larger the share.
    private static readonly uint[] Steel = { 0x43566F, 0x4C627F, 0x577091, 0x647FA3, 0x728FB6, 0x82A0C8, 0x94B2DA, 0xA8C5EC };
    internal static uint Share(int k) => Steel[Math.Clamp(k, 1, 8) - 1];

}
