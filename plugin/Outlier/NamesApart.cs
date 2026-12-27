using System;
using System.Collections.Generic;

namespace Outlier;

// Where the names of our own players stand on a large scatter graph: chosen together, so that none lies over another one or over one of our own dots while there is a
// way round it. One after another, a name took the best place left by those before it and could cover the dot of a team-mate (0.46.1, 27 Dec 2026: Zubimendi's over
// Rice's). Pure: no Unity, no FM.
internal static class NamesApart
{
    // a place a name could have; Cost: what it covers there
    internal readonly record struct Spot(float X, float Y, float W, float H, float Cost)
    {
        internal bool Meets(Spot o) => X < o.X + o.W && o.X < X + W && Y < o.Y + o.H && o.Y < Y + H;
    }

    internal const float Cross = 300f;      // two names over each other
    private const int Tries = 20000;        // so many looks at the most, however many of ours there are

    // Of each name the number of its place, -1 where it has none
    internal static int[] Best(IReadOnlyList<Spot[]> names)
    {
        int n = names.Count; var now = new int[n]; var best = new int[n]; Array.Fill(best, -1);
        // what those still to come cost at least
        var rest = new float[n + 1];
        for (int i = n - 1; i >= 0; i--) { float least = names[i].Length == 0 ? 0f : float.MaxValue; foreach (var s in names[i]) least = Math.Min(least, s.Cost); rest[i] = rest[i + 1] + least; }
        // each one's cheapest place first: the first way through is a good one already, and stands if the tries run out
        var order = new int[n][];
        for (int i = 0; i < n; i++) { order[i] = new int[names[i].Length]; for (int k = 0; k < order[i].Length; k++) order[i][k] = k; var of = names[i]; Array.Sort(order[i], (a, b) => of[a].Cost != of[b].Cost ? of[a].Cost.CompareTo(of[b].Cost) : a.CompareTo(b)); }
        float most = float.MaxValue; int tries = 0;
        void Go(int i, float cost)
        {
            if (cost + rest[i] >= most || most < float.MaxValue && tries > Tries) return;
            if (i == n) { most = cost; Array.Copy(now, best, n); return; }
            if (names[i].Length == 0) { now[i] = -1; Go(i + 1, cost); return; }
            foreach (int k in order[i])
            {
                tries++; float c = names[i][k].Cost;
                for (int j = 0; j < i; j++) if (now[j] >= 0 && names[j][now[j]].Meets(names[i][k])) c += Cross;
                now[i] = k; Go(i + 1, cost + c);
            }
        }
        Go(0, 0f); return best;
    }
}
