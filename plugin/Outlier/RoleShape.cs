using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// A role's run in the user's own formation (Nathan 23 Dec 22:34, on 0.19.0: "Can the role shown contextualise itself for it's position in the
// shown formation"). FM records a role once, in a formation of its own. Here everybody starts where he stands in the tactic: the player
// whose role it is, and the ten round him. What each does from there is FM's: a team mate has the movement FM recorded for whoever stood
// nearest to him, and the ball stays with whom it was with. Pure: FM's positions and shares of the pitch in, shares of the pitch out
// (x from the left, y from the opponents' goal line).
internal static class RoleShape
{
    internal sealed class Scene
    {
        public (float X, float Y)[] My, Ball; public List<(float X, float Y)[]> Men = new();
    }

    private const float Side = 0.045f, Ends = 0.04f, Lean = 0.035f, Out = 0.08f, In = 0.12f;
    // nobody nearer to a line than Side and Ends; he may start Lean from his place, and as much as In when his run would else end at the side line (Out)
    // lines from their own end: keeper, backs, wing-backs, holding, midfield, attacking midfield, strikers
    private static readonly float[] Up = { 0.93f, 0.76f, 0.66f, 0.62f, 0.50f, 0.36f, 0.22f };

    // Where an eleven stands, from FM's positions alone. Null: not a whole eleven, or two in one place
    internal static (float X, float Y)[] Places(IReadOnlyList<int> masks)
    {
        if (masks == null || masks.Count != 11 || masks.Distinct().Count() != 11) return null;
        var line = masks.Select(Spots.Line).ToArray();
        if (line.Any(l => l.Row < 0) || line.Count(l => l.Row == 0) != 1) return null;
        float Key(int i) => line[i].Side != 0 ? line[i].Side : (masks[i] & Spots.LeftOf) != 0 ? -1 : (masks[i] & Spots.RightOf) != 0 ? 1 : 0;
        var o = new (float X, float Y)[11];
        for (int row = 0; row < Up.Length; row++)
        {
            var all = Enumerable.Range(0, 11).Where(i => line[i].Row == row).ToList();
            var mid = all.Where(i => row == 6 || line[i].Side == 0).OrderBy(Key).ToList();         // FM's left and right strikers are its two of a pair
            bool wide = all.Count > mid.Count; int n = mid.Count;
            float half = n == 2 ? 0.14f : n == 3 ? (wide ? 0.2f : 0.24f) : 0.3f;
            for (int k = 0; k < n; k++) o[mid[k]] = (n == 1 ? 0.5f + Key(mid[k]) * 0.13f : 0.5f - half + k * 2 * half / (n - 1), Up[row]);
            foreach (int i in all) if (!mid.Contains(i)) o[i] = (0.5f + line[i].Side * 0.39f, Up[row]);
        }
        return o;
    }

    // my, ball, men: FM's recording. keeper: the last of the men is the goalkeeper. masks: the eleven's positions; me: the one whose role it is
    internal static Scene Fit((float X, float Y)[] my, (float X, float Y)[] ball, IReadOnlyList<(float X, float Y)[]> men, bool keeper, IReadOnlyList<int> masks, int me)
    {
        int at = masks == null ? -1 : masks.ToList().IndexOf(me);
        // FM may say more in one of the two: the same line and side is the same place, if only one stands there
        if (at < 0 && masks != null) { var same = Enumerable.Range(0, masks.Count).Where(i => Spot(masks[i]) == Spot(me)).ToList(); if (same.Count == 1 && Spots.Line(me).Row >= 0) at = same[0]; }
        if (my == null || at < 0 || men.Count is < 8 or > 10 || Places(masks) is not { } place) return null;
        bool mine = Spots.Line(me).Row == 0;                   // he is the goalkeeper himself
        if (mine == keeper) return null;
        int side = Math.Abs(place[at].X - 0.5f) < 0.02f ? 0 : Math.Sign(place[at].X - 0.5f);
        bool turn = RolePathRule.Turned(my, side);
        (float X, float Y)[] As((float X, float Y)[] w) => w == null ? null : turn ? w.Select(p => (1 - p.X, p.Y)).ToArray() : w;
        my = As(my); ball = As(ball); var was = men.Select(As).ToList();
        // FM leaves a man out here and there: he goes the way the others go on average
        while (was.Count < 10) { var all = was.Take(was.Count - (keeper ? 1 : 0)).ToList(); was.Insert(0, my.Select((_, t) => (all.Average(w => w[Math.Min(t, w.Length - 1)].X), all.Average(w => w[Math.Min(t, w.Length - 1)].Y))).ToArray()); }

        // the ten outfield men as FM has them at the start: how long the team is, and where; how wide, but never so narrow that lines close up
        var field = Enumerable.Range(0, 11).Where(i => Spots.Line(masks[i]).Row != 0).ToList();
        var had = (mine ? was : was.Take(9)).Select(w => w[0]).ToList(); if (!mine) had.Add(my[0]);
        float across = Math.Clamp(Spread(had.Select(p => p.X)) / Spread(field.Select(i => place[i].X)), 0.8f, 1f);
        float along = Math.Clamp(Spread(had.Select(p => p.Y)) / Spread(field.Select(i => place[i].Y)), 0.6f, 1.1f);
        float level = mine ? had.Average(p => p.Y) - field.Average(i => place[i].Y) * along : my[0].Y - place[at].Y * along;
        (float X, float Y) Stand(int i) => (0.5f + (place[i].X - 0.5f) * across, place[i].Y * along + level);
        // the lines nearest the goals stay on the pitch, and in front of their goalkeeper: closer together if need be
        float back = field.Max(i => Stand(i).Y), front = field.Min(i => Stand(i).Y), own = mine ? my[0].Y : was[9][0].Y, pin = mine ? had.Average(p => p.Y) : my[0].Y;
        float low = back > pin ? Math.Clamp((Math.Max(pin, own - 0.07f) - pin) / (back - pin), 0, 1) : 1, high = front < pin ? Math.Clamp((pin - 0.07f) / (pin - front), 0, 1) : 1;
        (float X, float Y) Start(int i) { var p = Stand(i); return (p.X, pin + (p.Y - pin) * (p.Y > pin ? low : high)); }

        var o = new Scene(); var by = new List<((float X, float Y)[] Was, (float X, float Y)[] Now)>();
        var (lo, hi) = RolePathRule.Wide(my); float shift = Start(at).X - Math.Clamp((lo + hi) / 2, my[0].X - Lean, my[0].X + Lean);
        if (lo + shift < Out) shift += Math.Min(In, Out - lo - shift); else if (hi + shift > 1 - Out) shift -= Math.Min(In, hi + shift - 1 + Out);
        o.My = Moved(my, shift, 0); by.Add((my, o.My));
        var free = field.Where(i => i != at).ToList(); var to = free.Select(Start).ToList(); var whose = Pair(to, was.Take(to.Count).Select(w => w[0]).ToList());
        for (int k = 0; k < to.Count; k++) { var w = was[whose[k]]; var now = Moved(w, to[k].X - w[0].X, to[k].Y - w[0].Y); o.Men.Add(now); by.Add((w, now)); }
        if (!mine) { o.Men.Add(was[9]); by.Add((was[9], was[9])); }
        if (ball != null) o.Ball = ball.Select((p, t) => With(p, t, by)).ToArray();
        return o;
    }

    private static (int, int, int) Spot(int mask) { var (row, side) = Spots.Line(mask); return (row, side, mask & (Spots.LeftOf | Spots.RightOf)); }

    private static float Spread(IEnumerable<float> v) { var l = v.ToList(); float m = l.Average(); return Math.Max(0.02f, MathF.Sqrt(l.Average(x => (x - m) * (x - m)))); }

    // the same movement from another place; where it would leave the pitch it is held back a little all the way
    private static (float X, float Y)[] Moved((float X, float Y)[] w, float x, float y)
    {
        float a = w.Min(p => p.X) + x, b = w.Max(p => p.X) + x, c = w.Min(p => p.Y) + y, d = w.Max(p => p.Y) + y;
        float sx = w[0].X + x, sy = w[0].Y + y;
        float Keep(float from, float to, float end) => Math.Abs(to - from) < 1e-4f ? 1 : Math.Clamp((end - from) / (to - from), 0, 1);
        float l = a < Side ? Keep(sx, a, Side) : 1, r = b > 1 - Side ? Keep(sx, b, 1 - Side) : 1, u = c < Ends ? Keep(sy, c, Ends) : 1, n = d > 1 - Ends ? Keep(sy, d, 1 - Ends) : 1;
        return w.Select(p => { float dx = p.X - w[0].X, dy = p.Y - w[0].Y; return (sx + dx * (dx < 0 ? l : r), sy + dy * (dy < 0 ? u : n)); }).ToArray();
    }

    // which recorded man each has the movement of: the pairs with the least way between them, all together
    internal static int[] Pair(IReadOnlyList<(float X, float Y)> to, IReadOnlyList<(float X, float Y)> from)
    {
        int n = to.Count; var who = Enumerable.Range(0, n).ToArray();
        float Way(int k, int j) { float x = to[k].X - from[j].X, y = to[k].Y - from[j].Y; return x * x + y * y; }
        for (bool again = true; again;)
        {
            again = false;
            for (int a = 0; a < n; a++) for (int b = a + 1; b < n; b++)
                if (Way(a, who[b]) + Way(b, who[a]) < Way(a, who[a]) + Way(b, who[b]) - 1e-6f) { (who[a], who[b]) = (who[b], who[a]); again = true; }
        }
        return who;
    }

    // the ball: beside whoever it was beside, and between two men on its way from one to the other
    private static (float X, float Y) With((float X, float Y) p, int t, List<((float X, float Y)[] Was, (float X, float Y)[] Now)> by)
    {
        float x = 0, y = 0, all = 0;
        foreach (var (was, now) in by)
        {
            var a = was[Math.Min(t, was.Length - 1)]; var b = now[Math.Min(t, now.Length - 1)];
            float dx = p.X - a.X, dy = (p.Y - a.Y) * 1.54f, d = dx * dx + dy * dy, w = 1 / (d * d + 1e-6f);
            x += (b.X - a.X) * w; y += (b.Y - a.Y) * w; all += w;
        }
        return (Math.Clamp(p.X + x / all, 0.02f, 0.98f), Math.Clamp(p.Y + y / all, 0.02f, 0.98f));
    }
}
