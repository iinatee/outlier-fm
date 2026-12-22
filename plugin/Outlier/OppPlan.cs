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

    // In short, under the tables: what they mostly play with and without the ball, where they create most, where they
    // concede most. 0.10.13 (Nathan 21 Dec 23:56 on 0.10.12, "Not bad. Could be improved I think"; the sentences wrapped
    // inside a formation name, "least in 4-\n2-3-1 DM AM Wide"): one short point a line, each with its key on the left
    // (Key, Text), short enough for one line at 21:9 (OppShape shows each on one line, never wrapped).
    internal static List<(string Key, string Text)> Points(List<Shape> withBall, List<Shape> without)
    {
        var w = new List<(string, string)>();
        if (withBall.Count == 0 && without.Count == 0) { w.Add(("This season", "No formation figures yet")); return w; }
        if (withBall.Count > 0)
        {
            var top = withBall[0];
            string starts = !float.IsNaN(top.Starts) && top.Starts > 0 ? $"{top.Starts.ToString("0", CultureInfo.InvariantCulture)} start{(top.Starts == 1 ? "" : "s")}" : "";
            string s = top.Share >= 0.995f ? $"Always {top.Name} so far" + (starts != "" ? $" ({starts})" : "")
                : $"Mostly {top.Name} ({Pc(top.Share)} of minutes" + (starts != "" ? $", {starts})" : ")");
            if (withBall.Count > 1 && withBall[1].Share >= 0.2f) s += $"; also {withBall[1].Name} ({Pc(withBall[1].Share)})";
            w.Add(("With the ball", s));
            var rated = withBall.Where(x => x.Rated).ToList();
            if (rated.Count >= 2)
            {
                var best = Most(rated);
                w.Add(("Creating", $"Most in {best.Name}: {Rate(best.Per90)} clear-cut chances a 90"));
            }
            else if (rated.Count == 1) w.Add(("Creating", $"{Rate(rated[0].Per90)} clear-cut chances a 90 in {rated[0].Name}"));
        }
        if (without.Count > 0)
        {
            var top = without[0];
            w.Add(("Without the ball", top.Share >= 0.995f ? $"Always {top.Name} so far" : $"Mostly {top.Name} ({Pc(top.Share)} of minutes)"));
            var rated = without.Where(x => x.Rated).ToList();
            if (rated.Count >= 2)
            {
                var worst = Most(rated);
                var least = rated.OrderBy(x => x.Per90).ThenBy(x => x.Name, StringComparer.Ordinal).First();
                w.Add(("Conceding", $"Most in {worst.Name} ({Rate(worst.Per90)} a 90), least in {least.Name} ({Rate(least.Per90)})"));
            }
            else if (rated.Count == 1) w.Add(("Conceding", $"{Rate(rated[0].Per90)} clear-cut chances a 90 in {rated[0].Name}"));
        }
        return w;
    }

    // The font size (12 or 11) a formation's name fits its cell at: FM's text face is about 0.68 em a character in bold,
    // 0.6 in regular (0.10.12 shot: "4-4-2 Diamond Nar..." bold 12.5 in a 146-unit cell). 11 when even that is too wide:
    // the cell then cuts it and the row's tip has it whole.
    internal static float NameSize(string name, float width, bool bold)
    {
        float per = bold ? 0.68f : 0.6f;
        int n = (name ?? "").Length;
        return n * per * 12f <= width ? 12f : 11f;
    }

    // 0.10.14 (the page as drawn, Nathan's pick 22 Dec 01:36 "Build it as drawn": "How they line up" a size larger): the
    // first of the sizes a text fits its width at, at FM's 0.6 em a character in regular and 0.68 in bold (FM's
    // "4-4-2 Diamond Narrow" at body-md 14 measured 160 units in Nathan's shot: 0.57 em), else the last size (the cell then
    // cuts it and the tip has it whole).
    internal static float TextSize(string text, float width, bool bold, params float[] sizes)
    {
        float per = bold ? 0.68f : 0.6f;
        int n = (text ?? "").Length;
        foreach (var z in sizes) if (n * per * z <= width) return z;
        return sizes.Length > 0 ? sizes[sizes.Length - 1] : 12f;
    }

    internal const float RowText = 13f;

    // A formation's name in its table: 13 regular; the top row (the shape they use most) in bold where bold fits at 13,
    // else white in regular weight at the rows' size, so the names of one table never differ in size for the weight.
    internal static (float Size, bool Bold) NameFit(string name, float width, bool top)
    {
        if (top && (name ?? "").Length * 0.68f * RowText <= width) return (RowText, true);
        return (TextSize(name, width, false, RowText, 12f, 11f), false);
    }

    // The rated shape with the most chances a 90 (ties: more minutes, then name).
    internal static Shape Most(List<Shape> rated) =>
        rated.OrderByDescending(x => x.Per90).ThenByDescending(x => x.Min).ThenBy(x => x.Name, StringComparer.Ordinal).FirstOrDefault();
}
