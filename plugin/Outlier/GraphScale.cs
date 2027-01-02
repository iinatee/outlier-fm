using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// Where the axes of a graph begin and end, and how far its marks stand apart: one rule for every graph of Outlier's that writes figures along its sides (the owner, 2 Jan 2027: "Tackle
// success going up to 120%... can any issues like this be fixed throughout the new graphs"). Nothing stands on an axis that the statistic can't be: no share over 100% or under nothing, nothing
// below nought unless somebody is there, a rating within 0 to 10, and whole numbers between whole numbers. No Unity or FM types (tests: GraphScaleTests.cs)
internal static class GraphScale
{
    internal enum Kind { Plain, Share, Percent, Rating }                       // a share of 1, one of 100, a match rating

    private static readonly string[] Shares = { "%", "percent", "completion", "success", "accuracy", "conversion" };
    // What FM's name of an axis says it is, where nobody's figure says otherwise (a change in per cent can be over 100, or under nothing)
    internal static Kind Of(string label, float lo, float hi)
    {
        string s = (label ?? "").ToLowerInvariant(); if (!(lo >= 0)) return Kind.Plain;
        if (Shares.Any(s.Contains) || s.Contains("possession") && !s.Contains("lost") && !s.Contains("won")) return hi <= 1.001f ? Kind.Share : hi <= 100.001f ? Kind.Percent : Kind.Plain;
        return s.Contains("rating") && hi <= 10.001f ? Kind.Rating : Kind.Plain;
    }

    internal static (float Lo, float Hi, float Step) Range(IEnumerable<float> values, Kind kind, float room)
    {
        float lo = float.PositiveInfinity, hi = float.NegativeInfinity; bool whole = true;
        foreach (float v in values) { if (float.IsNaN(v) || float.IsInfinity(v)) continue; if (v < lo) lo = v; if (v > hi) hi = v; whole &= Math.Abs(v - MathF.Round(v)) < 1e-4f; }
        if (lo > hi) { lo = 0; hi = 1; whole = false; } whole &= kind == Kind.Plain;
        float most = kind switch { Kind.Share => 1, Kind.Percent => 100, Kind.Rating => 10, _ => float.PositiveInfinity }, least = lo >= 0 ? 0 : float.NegativeInfinity; if (hi > most) most = float.PositiveInfinity;
        if (hi - lo < 1e-6f) { float by = kind == Kind.Share ? 0.05f : kind == Kind.Percent ? 5 : whole ? 2 : 0.5f; lo -= by; hi += by; }
        float pad = (hi - lo) * room, from = Math.Max(least, lo - pad), to = Math.Min(most, hi + pad); double raw = (to - from) / 6.0, mag = Math.Pow(10, Math.Floor(Math.Log10(raw))), k = raw / mag;
        double step = (k < 1.5 ? 1 : k < 2.25 ? 2 : k < 3.5 ? 2.5 : k < 7.5 ? 5 : 10) * mag; if (whole) step = step < 1 ? 1 : Math.Abs(step - 2.5) < 1e-6 ? 2 : step;
        return ((float)Math.Max(least, Math.Floor(from / step + 1e-4) * step), (float)Math.Min(most, Math.Ceiling(to / step - 1e-4) * step), (float)step);
    }

    // Its marks, from one end to the other
    internal static float[] Marks((float Lo, float Hi, float Step) a) { var l = new List<float>(); for (int i = 0; i < 40; i++) { float v = (float)(a.Lo + i * (double)a.Step); if (v > a.Hi + a.Step * 0.01f) break; l.Add(Math.Abs(v) < a.Step * 0.001f ? 0 : v); } return l.ToArray(); }

    // How many figures after the point its marks need
    internal static int Places(float step) { for (int d = 0; d < 4; d++) { double s = step * Math.Pow(10, d); if (Math.Abs(s - Math.Round(s)) < 1e-3) return d; } return 4; }
}
