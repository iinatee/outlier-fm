using System;
using System.Collections.Generic;

namespace Outlier;

// Where each club's dot goes on a staff strip (Staff.DrawStrip, 0.7.84): on the line at its figure's x, or, when that
// spot is taken, one step up or down at a time (up first), as far as the strip's height lets it. With no free spot it
// takes the one that overlaps least. Our club's dot stays on the line, drawn over the rest. Pure C# so it is tested
// without Unity (Outlier.Tests).
internal static class Swarm
{
    internal const float Dot = 4.5f, OwnDot = 9f;

    // xs: the other clubs' x positions in the order they are placed (by figure); reach: how far from the line a dot's
    // centre may go; ownX: our club's x (null when ours has no figure). Returns each dot's offset from the line.
    internal static float[] Offsets(IReadOnlyList<float> xs, float reach, float? ownX)
    {
        float step = reach >= 2 * Dot ? 2 * Dot : reach >= 5f ? reach : 0f;
        float clear = step > 0f ? step - 0.5f : 2 * Dot - 0.5f;   // centre to centre for two dots side by side
        var placed = new List<(float X, float Y)>(xs.Count);
        var outs = new float[xs.Count];
        for (int i = 0; i < xs.Count; i++)
        {
            float x = xs[i], best = 0f, bestRoom = float.NegativeInfinity;
            for (int k = 0; k == 0 || step > 0f; k++)
            {
                float off = (k + 1) / 2 * step * (k % 2 == 1 ? -1f : 1f);   // 0, up, down, two up, two down...
                if (Math.Abs(off) > reach + 0.01f) break;
                float room = float.MaxValue;   // the distance to the nearest dot so far, less what the two need
                foreach (var q in placed) room = Math.Min(room, Dist(q.X, q.Y, x, off) - clear);
                if (ownX.HasValue) room = Math.Min(room, Dist(ownX.Value, 0f, x, off) - (OwnDot + Dot));
                if (room > bestRoom) { bestRoom = room; best = off; }
                if (room >= 0f) break;
            }
            placed.Add((x, best));
            outs[i] = best;
        }
        return outs;
    }

    private static float Dist(float x0, float y0, float x1, float y1)
    {
        float dx = x1 - x0, dy = y1 - y0;
        return (float)Math.Sqrt(dx * dx + dy * dy);
    }
}
