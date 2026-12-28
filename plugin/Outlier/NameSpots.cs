using System;
using System.Collections.Generic;

namespace Outlier;

// Where the names go on the Set Pieces pitch (SetPieceNames), so that none lies over another or over a player's letter. No game
// types: tested in Outlier.Tests. Players of one routine stand as close as 20 units, a letter is 28 wide and a name up to 90. Where they
// stand on top of each other (a defending corner: nine in 65 units) not every name has room: one that would lie over something is left
// out. The lists beside the pitch say who has which letter.
internal static class NameSpots
{
    public const int Below = 0, Above = 1, Right = 2, Left = 3, Sides = 8, None = -2;       // 4 to 7: at a corner of the letter
    public const float Mark = 28f;            // a letter (tactics.py SPOT_SIZE)

    private const float Touch = 0.05f;         // so much of a name may lie over something
    private const float Corner = 5f;           // a letter is round: a name at its corner comes this far in

    // a name's upper left corner, from its letter's
    public static (float X, float Y) At(int side, float w, float h, float mark = Mark) => side switch
    {
        Above => ((mark - w) / 2f, -h),
        Right => (mark + 1f, (mark - h) / 2f),
        Left => (-w - 1f, (mark - h) / 2f),
        4 => (mark - Corner, Corner - h),
        5 => (mark - Corner, mark - Corner),
        6 => (Corner - w, Corner - h),
        7 => (Corner - w, mark - Corner),
        8 or 9 => (mark, (mark - h) / 2f + (side == 8 ? -mark : mark) / 4f),             // 8 to 11: beside it, a little up or down, between two lines
        10 or 11 => (-w, (mark - h) / 2f + (side == 10 ? -mark : mark) / 4f),
        _ => ((mark - w) / 2f, mark)
    };

    // A line drawn on the pitch (a pass map's: LastMatch): a name goes where it lies across none, or the least of them. Never at the cost of
    // lying over a name or a letter, and never left out for it.
    public readonly record struct Line(float X0, float Y0, float X1, float Y1, float Thick);
    private const float Hard = 40f;            // one unit over a name or letter weighs as much as so many of a line

    // how much of a name at l, t lies across lines: the length of each inside it, a thick one counting for more
    public static float Across(float l, float t, float w, float h, IReadOnlyList<Line> lines)
    {
        float sum = 0f;
        for (int i = 0; lines != null && i < lines.Count; i++)
        {
            var q = lines[i]; float half = q.Thick / 2f + 1f, dx = q.X1 - q.X0, dy = q.Y1 - q.Y0, from = 0f, to = 1f;
            if (Cut(q.X0, dx, l - half, l + w + half, ref from, ref to) && Cut(q.Y0, dy, t - half, t + h + half, ref from, ref to))
                sum += (to - from) * MathF.Sqrt(dx * dx + dy * dy) * (1f + q.Thick * q.Thick);
        }
        return sum;
    }

    // the part of a line, from..to of it, between two bounds
    private static bool Cut(float at, float d, float low, float high, ref float from, ref float to)
    {
        if (MathF.Abs(d) < 1e-6f) return at > low && at < high;
        float a = (low - at) / d, b = (high - at) / d;
        from = Math.Max(from, Math.Min(a, b)); to = Math.Min(to, Math.Max(a, b));
        return to > from;
    }

    // x, y: the letters' upper left corners; w, h: the names' sizes; wide, high: the room, from 0. The name that lies most over
    // anything is left out until none does.
    public static int[] Place(float[] x, float[] y, float[] w, float[] h, float wide, float high, IReadOnlyList<Line> lines = null, float mark = Mark)
    {
        int n = x.Length; var side = new int[n];
        for (int left = n; ; left--)
        {
            Settle(side, x, y, w, h, wide, high, lines, mark);
            int worst = -1; float most = Touch;
            for (int i = 0; i < n; i++)
            {
                if (side[i] == None || !(w[i] > 0f)) continue;
                float part = Over(i, side[i], side, x, y, w, h, wide, high, mark) / (w[i] * h[i]);
                if (part > most) { most = part; worst = i; }
            }
            if (worst < 0 || left <= 0) return side;
            side[worst] = None;
        }
    }

    // Each name takes the side with the least lying over anything, the earlier side at a tie; then all look again, now that the others
    // have a place.
    private static void Settle(int[] side, float[] x, float[] y, float[] w, float[] h, float wide, float high, IReadOnlyList<Line> lines, float mark)
    {
        int n = x.Length;
        for (int i = 0; i < n; i++) if (side[i] != None) side[i] = -1;
        for (int round = 0; round < 6; round++)
        {
            bool moved = false;
            for (int i = 0; i < n; i++)
            {
                if (side[i] == None) continue;
                if (!(w[i] > 0f)) { side[i] = Below; continue; }
                int best = Below; float least = float.MaxValue;
                for (int s = 0; s < (lines == null ? Sides : Sides + 4); s++)
                {
                    float over = Over(i, s, side, x, y, w, h, wide, high, mark);
                    if (lines != null) { var at = At(s, w[i], h[i], mark); over = Hard * over + Across(x[i] + at.X, y[i] + at.Y, w[i], h[i], lines); }
                    if (over < least - 0.5f) { least = over; best = s; }
                }
                if (best != side[i]) { side[i] = best; moved = true; }
            }
            if (!moved) break;
        }
    }

    // how much of name i, at this side, lies over letters, over other names, or outside
    public static float Over(int i, int s, int[] side, float[] x, float[] y, float[] w, float[] h, float wide, float high, float mark = Mark)
    {
        var at = At(s, w[i], h[i], mark); float l = x[i] + at.X, t = y[i] + at.Y, sum = 0f;
        float inside = Common(l, t, w[i], h[i], 0f, 0f, wide, high);
        sum += 3f * (w[i] * h[i] - inside);                                              // cut at the edge is the worst
        for (int j = 0; j < x.Length; j++)
        {
            if (j == i) continue;
            sum += 2f * Common(l, t, w[i], h[i], x[j], y[j], mark, mark);
            if (side[j] < 0 || !(w[j] > 0f)) continue;
            var b = At(side[j], w[j], h[j], mark);
            sum += Common(l, t, w[i], h[i], x[j] + b.X, y[j] + b.Y, w[j], h[j]);
        }
        return sum;
    }

    private static float Common(float l, float t, float w, float h, float l2, float t2, float w2, float h2)
    {
        float a = Math.Min(l + w, l2 + w2) - Math.Max(l, l2), b = Math.Min(t + h, t2 + h2) - Math.Max(t, t2);
        return a > 0f && b > 0f ? a * b : 0f;
    }
}
