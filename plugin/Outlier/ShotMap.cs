using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;
using static Outlier.MatchGrid;

namespace Outlier;

// The two maps of a side's shots, the small one on the match page and the large one it opens (MatchWide.cs), drawn alike and from one list (owner 2 Jan 2027, of 0.59.1:
// "Can both shot maps be clearer and show exactly where the shots came from, and which shots converted to goals?", "Make it cleaner and more modern"; drawing shots-v3).
// Half a pitch in thin lines with the goal at the top, one circle for each shot: white a goal, blue on target, a ring anything else, the larger the better the chance.
// It lies on its exact spot where that is known (ShotFit.cs), otherwise beside the others of its area, and that area is shaded. No Unity or FM types
internal static class ShotMap
{
    internal const uint Saved = 0x6FA8E8; private const uint Line = Olr.Edge; internal const float Least = 36;       // metres from the goal line: all of FM's areas
    private static float R(float v) => MathF.Round(v);

    internal static float Size(double xg, float k) => k * (0.62f + 1.55f * MathF.Sqrt((float)Math.Clamp(xg, 0, 1)));
    // How many metres are drawn, so that the farthest still lies on them
    internal static float Deep(IReadOnlyList<NowShot> shots) => shots.Where(q => q.Exact).Select(q => q.Down + 2.5f).DefaultIfEmpty(0).Append(Least).Max();

    // One list for both, and for the figures over them
    internal static IReadOnlyList<NowShot> Of(NowSide s) => s.Log.All;
    // FM has counted some that aren't put together yet
    internal static string None(NowFacts f, NowSide s) => s.Shots.Any(q => q.N > 0) ? "Loading" : f.Wait ?? "No shots yet";
    // The figures over a map, the same for both: shots and xG are those that are drawn, goals and shots on target the players'
    internal static (string N, string Of)[] Told(NowSide s, bool large)
    {
        var l = Of(s); var men = s.Men.Concat(s.Rest).ToList(); int goals = Math.Min(l.Count, men.Sum(m => Math.Max(0, m.Goals))), on = Math.Min(l.Count, Math.Max(goals, (int)men.Where(m => m.V[NowRule.OnGoal] > 0).Sum(m => m.V[NowRule.OnGoal]))); return Figures(goals, on, l.Count, l.Sum(q => q.Xg), large);
    }
    internal static (string N, string Of)[] Figures(int goals, int on, int shots, double xg, bool large)
    {
        var t = new List<(string, string)> { (goals.ToString(Inv), goals == 1 ? "goal" : "goals") }; if (large) t.Add((on.ToString(Inv), "on target")); t.Add((shots.ToString(Inv), shots == 1 ? "shot" : "shots")); t.Add((Math.Max(0, xg).ToString("0.00", Inv), "xG")); return t.ToArray();
    }
    internal static float Wide((string N, string Of)[] l, float big, float small, float gap) => l.Sum(q => Sheet.Wide(q.N, big, true) + 5 + Room(q.Of, small)) + (l.Length - 1) * gap;
    // from the right edge; mid: the middle of the line
    internal static void Put(Bx t, float right, float mid, (string N, string Of)[] l, float big, float small, float gap)
    {
        float x = right - Wide(l, big, small, gap); foreach (var (n, of) in l) { float a = Sheet.Wide(n, big, true) + 1, b = Room(of, small); T(t, x, mid - big * 0.7f, a, n, big, White, true); T(t, x + a + 4, mid - small * 0.7f + (big - small) * 0.28f, b, of, small, Soft); x += a + 4 + b + gap; }
    }

    // A mark by itself, its middle at x, y
    internal static void Mark(Bx g, float x, float y, float r, int kind, float a = 1, string act = null, string title = null, List<(string, string)> tip = null)
    {
        if (kind == 2) { float o = r + MathF.Max(2.5f, r * 0.24f); g.Add(new Bx { X = x - o, Y = y - o, W = 2 * o, H = 2 * o, Round = o, Fill = White, FillA = 0.14f * a }); }
        var b = g.Add(new Bx { X = x - r, Y = y - r, W = 2 * r, H = 2 * r, Round = r, Do = act, TipTitle = title, Tip = tip, Fill = kind == 2 ? White : kind == 3 ? Olr.Mute : Saved, FillA = (kind is 0 or 3 ? 0.12f : 1) * a }); if (kind is 0 or 3) { b.Edge = kind == 3 ? Olr.Mute : Saved; b.EdgeA = a; }
    }
    internal static int Kind(NowShot q) => q.Goal ? 2 : q.OnGoal ? 1 : q.Unsure || q.No == 0 ? 3 : 0;      // 3: nobody knows yet what came of it, a grey ring
    internal static readonly (string Name, int Kind)[] Key = { ("Goal", 2), ("On target", 1), ("Off target or blocked", 0) };
    internal static string Came(NowShot q) => q.Goal ? "Goal" : q.OnGoal ? "On target" : q.Unsure ? "Not known" : q.No == 0 ? "-" : "Off target or blocked";
    internal static string Metres(NowShot q) => q.Exact ? MathF.Max(1, MathF.Round(MathF.Sqrt((q.Across - 34) * (q.Across - 34) + q.Down * q.Down))).ToString("0", Inv) + " m" : "";

    // The pitch and its shots. act: what a press on one does; who: the one that is chosen, the others are faint; names: who scored stands beside it
    internal static void Draw(Bx g, IReadOnlyList<NowShot> shots, Func<int, NowMan> man, float w, float h, float size, int who, bool names, Func<NowShot, string> act)
    {
        float k = w / 68; var placed = new List<(NowShot Q, float X, float Y, float R)>();
        g.Add(new Bx { W = w, H = h, Sig = $"half{w:0}x{h:0}", Draw = p => Lines(p, w, h) });
        foreach (var q in shots.Where(q => q.Exact)) placed.Add((q, Math.Clamp(q.Across, 0, 68) * k, Math.Clamp(q.Down, 0, 60) * k, Size(q.Xg, size)));
        var rest = shots.Where(q => !q.Exact).GroupBy(q => q.Cell).ToList();
        foreach (var a in rest)
        {
            var c = LastMatchPlan.Cells[a.Key]; float cx = R(c.X * k) + 1, cy = R(c.Y * k) + 1; g.Add(new Bx { X = cx, Y = cy, W = R((c.X + c.W) * k) - 1 - cx, H = MathF.Min(h, R((c.Y + c.H) * k)) - 1 - cy, Fill = Saved, FillA = 0.07f, Round = 2 });
            var l = a.OrderByDescending(q => q.Xg).ToList(); int n = l.Count, cols = Math.Min(n, Math.Max(1, (int)(c.W * k / (size * 3.1f)))), rows = (n + cols - 1) / cols;
            for (int i = 0; i < n; i++) { int row = i / cols, inRow = Math.Min(cols, n - row * cols); float r = Size(l[i].Xg, size); placed.Add((l[i], (c.X + c.W * (i % cols + 0.5f) / inRow) * k, MathF.Max(r + 2, (c.Y + c.H * (row + 0.5f) / rows) * k), r)); }
        }
        // goals over the others, a small one over a large one
        foreach (var (q, x, y, r) in placed.OrderBy(v => v.Q.Goal).ThenByDescending(v => v.R))
        {
            bool dim = who > 0 && q.No != who; var tip = new List<(string, string)> { ((q.Minute > 0 ? q.Minute + "', " : "") + (q.Minute > 0 ? Came(q).ToLowerInvariant() : Came(q)), Metres(q)) }; if (!q.Exact) tip[0] = (tip[0].Item1, MatchWide.Where[q.Cell]); if (!q.Mean) tip.Add(("Expected goals", q.Xg.ToString("0.00", Inv)));
            Mark(g, x, y, r, Kind(q), dim ? 0.22f : 1, act?.Invoke(q), man(q.No)?.Says ?? "Shot", tip);
        }
        if (!names) return; var full = placed.Select(v => (X: v.X - v.R - 2, Y: v.Y - v.R - 2, W: 2 * v.R + 4, H: 2 * v.R + 4)).ToList();
        foreach (var (q, x, y, r) in placed.Where(v => v.Q.Goal && (who == 0 || v.Q.No == who)).OrderByDescending(v => v.R))
        {
            if (man(q.No) is not { } m) continue; string n = m.Says, at = q.Minute > 0 ? q.Minute + "'" : ""; float nw = HomePlan.Slim(n, 14) * 1.03f + 2, mw = at == "" ? 0 : Room(at, 13) + 4, lw = nw + mw, o = r + MathF.Max(2.5f, r * 0.24f) + 5;
            bool first = x >= w / 2 - 20; foreach (var (bx, by) in new[] { (first ? x + o : x - o - lw, y), (first ? x - o - lw : x + o, y), (x - lw / 2, y - o - 7), (x - lw / 2, y + o + 7), (x + o - 4, y - o - 1), (x - o + 4 - lw, y - o - 1), (x + o - 4, y + o + 1), (x - o + 4 - lw, y + o + 1) })
            {
                var box = (X: bx, Y: by - 9, W: lw, H: 18f); if (box.X < 2 || box.Y < 3 || box.Y + box.H > h || box.X + lw > w - 2 || full.Exists(f => f.X < box.X + box.W && f.X + f.W > box.X && f.Y < box.Y + box.H && f.Y + f.H > box.Y)) continue; full.Add(box);
                g.Add(new Bx { X = box.X, Y = by - 10, W = nw, H = 20, Text = n, Size = 14, Ink = White, Bold = true, Narrow = true, Do = act?.Invoke(q) }); if (at != "") T(g, box.X + nw + 2, by - 9.1f, mw, at, 13, Soft).Do = act?.Invoke(q); break;
            }
        }
    }

    // The attacking end upright: thin lines that fade where the drawing ends, and the goal
    private static void Lines(IPen p, float w, float h)
    {
        const float t = 1.25f; float k = w / 68, m = w / 2, fade = h * 0.3f; p.Line(0, 0.6f, w, 0.6f, Line, 1, t); foreach (float x in new[] { 0.6f, w - 0.6f }) { p.Line(x, 0, x, h - fade, Line, 1, t); for (int i = 0; i < 8; i++) p.Line(x, h - fade + fade * i / 8, x, h - fade + fade * (i + 1) / 8, Line, 1 - (i + 1) / 9f, t); }
        foreach (var (b, d) in new[] { (20.16f, 16.5f), (9.16f, 5.5f) }) p.Path(new[] { m - b * k, 0, m - b * k, d * k, m + b * k, d * k, m + b * k, 0 }, Line, 1, t);
        float turn = MathF.Acos(5.5f / 9.15f); var o = new float[34]; for (int i = 0; i < 17; i++) { float a = -turn + 2 * turn * i / 16; o[i * 2] = m + 9.15f * k * MathF.Sin(a); o[i * 2 + 1] = (11 + 9.15f * MathF.Cos(a)) * k; } p.Path(o, Line, 1, t); p.Disc(m, 11 * k, 1.8f, Line, 1);
        p.Line(m - 3.66f * k, 0, m + 3.66f * k, 0, Olr.Text, 1, 4);
    }

    // The small one
    internal static void Small(Bx page, StageFacts f, string key, bool home, float x, float y, float w, float h, string title)
    {
        var s = f.Now.Of(home); var l = Of(s); var t = Graph(page, f, home, key, x, y, w, h, title); float left = 8 + HomePlan.Slim(title.ToUpperInvariant(), 14) + 14, iw = w - 2; var told = Told(s, false); if (Wide(told, 14, 12, 9) > iw - 8 - left) told = told[..2]; if (l.Count > 0 && Wide(told, 14, 12, 9) <= iw - 8 - left) Put(t, iw - 8, 11.5f, told, 14, 12, 9);
        float top = GraphH + 6, ph = h - 2 - top - 2, k = MathF.Min((iw - 16) / 68, ph / Deep(l)), pw = R(k * 68); var g = t.Add(new Bx { X = R((iw - pw) / 2), Y = top, W = pw, H = ph });
        if (l.Count == 0) { Draw(g, l, null, pw, ph, 1, 0, false, null); T(g, 0, ph / 2 - Body * 0.7f, pw, None(f.Now, s), Body, Soft, false, 0); return; }
        var men = s.Men.Concat(s.Rest).ToList(); Draw(g, l, no => no > 0 ? men.Find(m => m.No == no) : null, pw, ph, Math.Clamp(pw / 50, 5, 8), 0, false, null);
    }
}
