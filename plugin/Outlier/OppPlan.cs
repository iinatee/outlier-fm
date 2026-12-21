using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Outlier;

// 0.10.5 (WTS idea 18): the figures and words of "How they line up" on a team report's Overview (OppShape.cs draws it),
// from FM's own formation analysis of that team this season (the lists FM's Formation Analysis tab shows under
// "Formations Used"): their shapes with the ball (minutes, starts, clear-cut chances created) and without it (clear-cut
// chances against them). No game types here (tests).
internal static class OppPlan
{
    internal const float MinMinutes = 90f;   // as Formations.cs: a shape needs 90 minutes before its rate is judged

    internal sealed class Shape
    {
        public string Name = "";
        public float Min = float.NaN, Starts = float.NaN, Ccc = float.NaN;
        public float Share;   // of the list's minutes (0-1)
        public float Per90 => Min > 0 && !float.IsNaN(Ccc) ? Ccc * 90f / Min : float.NaN;
        public bool Rated => Min >= MinMinutes && !float.IsNaN(Ccc);
    }

    // The shapes with minutes, most minutes first, each with its share of the list's minutes.
    internal static List<Shape> Order(IEnumerable<Shape> shapes)
    {
        var l = shapes.Where(s => s != null && s.Name != "" && s.Min > 0).ToList();
        float all = l.Sum(s => s.Min);
        foreach (var s in l) s.Share = all > 0 ? s.Min / all : 0;
        l.Sort((a, b) => b.Min != a.Min ? b.Min.CompareTo(a.Min) : string.CompareOrdinal(a.Name, b.Name));
        return l;
    }

    // The empty space right of a tile grid's lowest row, in the grid's units: from the row's right end plus the grid's own
    // margin (its first tile's left) to the grid's width less that margin, as tall as the row. Null when narrower than
    // minWidth or when another tile reaches into it.
    internal static (float X, float Y, float W, float H)? FreeRight(List<(float X, float Y, float W, float H)> tiles, float width, float minWidth)
    {
        if (tiles == null || tiles.Count == 0 || float.IsNaN(width)) return null;
        float gap = Math.Max(0f, tiles.Min(t => t.X));
        float bottom = tiles.Max(t => t.Y);
        var row = tiles.Where(t => Math.Abs(t.Y - bottom) < 2f).ToList();
        float x = row.Max(t => t.X + t.W) + gap, y = bottom, h = row.Max(t => t.H);
        float w = width - gap - x;
        if (w < minWidth || h < 60f) return null;
        foreach (var t in tiles)
            if (t.X + t.W > x + 1f && t.X < x + w - 1f && t.Y < y + h - 1f && t.Y + t.H > y + 1f) return null;
        return (x, y, w, h);
    }

    private static string Pc(float f) => Math.Round(f * 100).ToString("0", CultureInfo.InvariantCulture) + "%";
    internal static string Rate(float v) => float.IsNaN(v) ? "-" : v.ToString("0.00", CultureInfo.InvariantCulture);

    // Plain words: what they mostly play with and without the ball, where they create most, where they concede most.
    // withBall / without as from Order (the team's own in-possession and out-of-possession shapes).
    internal static List<string> Words(List<Shape> withBall, List<Shape> without)
    {
        var w = new List<string>();
        if (withBall.Count == 0 && without.Count == 0) { w.Add("No formation figures for this season yet."); return w; }
        if (withBall.Count > 0)
        {
            var top = withBall[0];
            string s = top.Share >= 0.995f ? $"Always {top.Name} with the ball so far" : $"Mostly {top.Name} with the ball: {Pc(top.Share)} of their minutes";
            if (!float.IsNaN(top.Starts) && top.Starts > 0) s += $", {top.Starts.ToString("0", CultureInfo.InvariantCulture)} start{(top.Starts == 1 ? "" : "s")}";
            if (withBall.Count > 1 && withBall[1].Share >= 0.2f) s += $". Also {withBall[1].Name} ({Pc(withBall[1].Share)})";
            w.Add(s + ".");
            var rated = withBall.Where(x => x.Rated).ToList();
            if (rated.Count >= 2)
            {
                var best = Most(rated);
                w.Add($"They create most in {best.Name}: {Rate(best.Per90)} clear-cut chances a 90.");
            }
            else if (rated.Count == 1) w.Add($"{Rate(rated[0].Per90)} clear-cut chances created a 90 in {rated[0].Name}.");
        }
        if (without.Count > 0)
        {
            var top = without[0];
            string s = top.Share >= 0.995f ? $"Always {top.Name} without the ball" : $"Without the ball mostly {top.Name} ({Pc(top.Share)})";
            var rated = without.Where(x => x.Rated).ToList();
            if (rated.Count >= 2)
            {
                var worst = Most(rated);
                var least = rated.OrderBy(x => x.Per90).ThenBy(x => x.Name, StringComparer.Ordinal).First();
                s += $"; they concede most in {worst.Name} ({Rate(worst.Per90)} clear-cut chances a 90), least in {least.Name} ({Rate(least.Per90)})";
            }
            else if (rated.Count == 1) s += $"; {Rate(rated[0].Per90)} clear-cut chances conceded a 90 in {rated[0].Name}";
            w.Add(s + ".");
        }
        return w;
    }

    // The rated shape with the most chances a 90 (ties: more minutes, then name).
    internal static Shape Most(List<Shape> rated) =>
        rated.OrderByDescending(x => x.Per90).ThenByDescending(x => x.Min).ThenBy(x => x.Name, StringComparer.Ordinal).FirstOrDefault();
}
