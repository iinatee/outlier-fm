using System;

namespace Outlier;

// Where the names go on the Set Pieces pitch (SetPieceNames), so that none lies over another or over a player's letter. No game
// types: tested in Outlier.Tests. Players of one routine stand as close as 20 units, a letter is 28 wide and a name up to 90.
internal static class NameSpots
{
    public const int Below = 0, Above = 1, Right = 2, Left = 3, Sides = 4;
    public const float Mark = 28f;            // a letter (tactics.py SPOT_SIZE)

    // a name's upper left corner, from its letter's
    public static (float X, float Y) At(int side, float w, float h) => side switch
    {
        Above => ((Mark - w) / 2f, -h),
        Right => (Mark + 1f, (Mark - h) / 2f),
        Left => (-w - 1f, (Mark - h) / 2f),
        _ => ((Mark - w) / 2f, Mark)
    };

    // x, y: the letters' upper left corners; w, h: the names' sizes; wide, high: the room, from 0. Each name takes the side with the
    // least lying over anything, the earlier side at a tie; then all look again, now that the others have a place.
    public static int[] Place(float[] x, float[] y, float[] w, float[] h, float wide, float high)
    {
        int n = x.Length; var side = new int[n];
        for (int i = 0; i < n; i++) side[i] = -1;
        for (int round = 0; round < 6; round++)
        {
            bool moved = false;
            for (int i = 0; i < n; i++)
            {
                if (!(w[i] > 0f)) { side[i] = Below; continue; }
                int best = Below; float least = float.MaxValue;
                for (int s = 0; s < Sides; s++)
                {
                    float over = Over(i, s, side, x, y, w, h, wide, high);
                    if (over < least - 0.5f) { least = over; best = s; }
                }
                if (best != side[i]) { side[i] = best; moved = true; }
            }
            if (!moved) break;
        }
        return side;
    }

    // how much of name i, at this side, lies over letters, over other names, or outside
    public static float Over(int i, int s, int[] side, float[] x, float[] y, float[] w, float[] h, float wide, float high)
    {
        var at = At(s, w[i], h[i]); float l = x[i] + at.X, t = y[i] + at.Y, sum = 0f;
        float inside = Common(l, t, w[i], h[i], 0f, 0f, wide, high);
        sum += 3f * (w[i] * h[i] - inside);                                              // cut at the edge is the worst
        for (int j = 0; j < x.Length; j++)
        {
            if (j == i) continue;
            sum += 2f * Common(l, t, w[i], h[i], x[j], y[j], Mark, Mark);
            if (side[j] < 0 || !(w[j] > 0f)) continue;
            var b = At(side[j], w[j], h[j]);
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
