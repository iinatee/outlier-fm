using System;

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
    public static (float X, float Y) At(int side, float w, float h) => side switch
    {
        Above => ((Mark - w) / 2f, -h),
        Right => (Mark + 1f, (Mark - h) / 2f),
        Left => (-w - 1f, (Mark - h) / 2f),
        4 => (Mark - Corner, Corner - h),
        5 => (Mark - Corner, Mark - Corner),
        6 => (Corner - w, Corner - h),
        7 => (Corner - w, Mark - Corner),
        _ => ((Mark - w) / 2f, Mark)
    };

    // x, y: the letters' upper left corners; w, h: the names' sizes; wide, high: the room, from 0. The name that lies most over
    // anything is left out until none does.
    public static int[] Place(float[] x, float[] y, float[] w, float[] h, float wide, float high)
    {
        int n = x.Length; var side = new int[n];
        for (int left = n; ; left--)
        {
            Settle(side, x, y, w, h, wide, high);
            int worst = -1; float most = Touch;
            for (int i = 0; i < n; i++)
            {
                if (side[i] == None || !(w[i] > 0f)) continue;
                float part = Over(i, side[i], side, x, y, w, h, wide, high) / (w[i] * h[i]);
                if (part > most) { most = part; worst = i; }
            }
            if (worst < 0 || left <= 0) return side;
            side[worst] = None;
        }
    }

    // Each name takes the side with the least lying over anything, the earlier side at a tie; then all look again, now that the others
    // have a place.
    private static void Settle(int[] side, float[] x, float[] y, float[] w, float[] h, float wide, float high)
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
                for (int s = 0; s < Sides; s++)
                {
                    float over = Over(i, s, side, x, y, w, h, wide, high);
                    if (over < least - 0.5f) { least = over; best = s; }
                }
                if (best != side[i]) { side[i] = best; moved = true; }
            }
            if (!moved) break;
        }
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
