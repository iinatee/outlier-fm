using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// A role's run in the user's own formation (Nathan 23 Dec 22:34, on 0.19.0: "Can the role shown contextualise itself for it's position in the
// shown formation"). FM records a role once, in a formation of its own. Here everybody starts where he stands in the tactic: the player
// whose role it is, and the ten round him. What happens from there is FM's: his run, the way the team goes, and who has the ball when. A
// team mate goes with the team and only partly his own way (Nathan 24 Dec 01:57, on 0.20.0: "the animations still need work": with all of
// a recorded man's movement the shape came apart, men ran into each other and under him, and the ball darted about between them). Pure: FM's positions and shares of the pitch in, shares of the pitch out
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

    // with: the team has the ball. my, ball, men: FM's recording. keeper: the last of the men is the goalkeeper. masks: the eleven's positions; me: the one whose role it is
    internal static Scene Fit((float X, float Y)[] my, (float X, float Y)[] ball, IReadOnlyList<(float X, float Y)[]> men, bool keeper, IReadOnlyList<int> masks, int me, bool with = true)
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
        o.My = Moved(my, shift, 0); var walk = Drawn(o.My); by.Add((my, walk));
        var free = field.Where(i => i != at).ToList(); var to = free.Select(Start).ToList(); var whose = Pair(to, was.Take(to.Count).Select(w => w[0]).ToList());
        var team = my.Select((_, t) => (X: whose.Average(j => was[j][t].X - was[j][0].X), Y: whose.Average(j => was[j][t].Y - was[j][0].Y))).ToArray();
        for (int k = 0; k < to.Count; k++)
        {
            var w = was[whose[k]];
            var goes = w.Select((p, t) => (w[0].X + team[t].X + (p.X - w[0].X - team[t].X) * Own, w[0].Y + team[t].Y + (p.Y - w[0].Y - team[t].Y) * Own)).ToArray();
            o.Men.Add(Moved(goes, to[k].X - w[0].X, to[k].Y - w[0].Y));
        }
        Apart(o.Men, mine ? new[] { walk } : new[] { walk, was[9] });
        for (int k = 0; k < to.Count; k++) by.Add((was[whose[k]], o.Men[k]));
        if (!mine) { o.Men.Add(was[9]); by.Add((was[9], was[9])); }
        if (ball != null) o.Ball = with ? Passed(ball, by) : Moved(ball, o.My[0].X - my[0].X, 0);
        return o;
    }

    // Everything a role's run needs, once, on made-up data (Warm.cs, at the start screen, on a thread of its own): .NET compiles it then, and
    // not when the roles are first opened. True: a run came out
    internal static bool Exercise()
    {
        var even = (0.2f, 0.2f); List<RolePathRule.Leg> Go(float x, float y, float a, float b) => new() { new(0, (x, y), (a, b), true, even, even, (2, 2), default), new(60, (a, b), default, false, even, even, default, default) };
        var legs = Enumerable.Range(0, 9).Select(i => Go(10 + i * 9, 80 - i * 6, 14 + i * 9, 70 - i * 6)).Append(Go(50, 93, 50, 92)).ToList();
        (float X, float Y)[] Of(List<RolePathRule.Leg> l) => RolePathRule.Way(l, 80, 20, 100, 100);
        var men = legs.Select(Of).ToList(); var my = Of(Go(40, 80, 30, 50)); var ball = Of(Go(50, 92, 30, 50));
        int[] eleven = { 1, 16 | Spots.LeftOf, 16, 16 | Spots.RightOf, 64, 32, 128 | Spots.LeftOf, 128 | Spots.RightOf, 8192 | Spots.LeftOf, 8192 | Spots.RightOf, 16384 };
        Scene s = null; foreach (bool with in new[] { true, false }) s = Fit(my, ball, men, true, eleven, 16 | Spots.LeftOf, with);
        if (s == null) return false;
        var (line, at) = RolePathRule.Rounded(RolePathRule.Clean(s.My.Select(p => (p.X * 40, p.Y * 60)).ToArray(), 2f, 5f));
        RolePathRule.Patch(line, 40, 60, 5f); if (RolePathRule.Points(line) is { } way) RolePathRule.Room(line[^1], way, 40, 60);
        float by = RolePathRule.Middle(my); RolePathRule.Across(0.5f, by, 0.4f, 0.6f); RolePathRule.Turned(my, 1); RolePathRule.Clock(1, 4);
        RolePathRule.Behind(at, 0.5f, 3f); RolePathRule.Along(at, 0.5f); RolePathRule.Glide(at, 0.5f);
        var stands = new Dictionary<IntPtr, (float X, float Y)> { [IntPtr.Zero] = at[0] }; return stands.TryGetValue(IntPtr.Zero, out _);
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

    // his way as RoleMap draws it, without the steps on the spot: the others keep clear of that, and the ball is at those feet
    private static (float X, float Y)[] Drawn((float X, float Y)[] way)
    {
        const float w = 160, h = w * High;
        return RolePathRule.Rounded(RolePathRule.Clean(way.Select(p => (p.X * w, p.Y * h)).ToArray(), 6f, 18f)).Men.Select(p => (p.X / w, p.Y / h)).ToArray();
    }

    private const float High = 1.54f;                       // the pitch's height to its width: ways are measured in widths
    private const float Own = 0.5f, Clear = 0.075f, Mine = 0.115f, Feet = 0.06f;
    private static float Far((float X, float Y) a, (float X, float Y) b) { float x = a.X - b.X, y = (a.Y - b.Y) * High; return MathF.Sqrt(x * x + y * y); }

    // Nobody runs under him or into another: they make room, a little before and a little after, so that no one jumps
    private static void Apart(List<(float X, float Y)[]> men, IReadOnlyList<(float X, float Y)[]> stay)
    {
        int n = men.Count, all = men[0].Length; var off = new (float X, float Y)[n, all];
        for (int t = 0; t < all; t++)
        {
            var e = new (float X, float Y)[n]; if (t > 0) for (int i = 0; i < n; i++) e[i] = (off[i, t - 1].X * 0.94f, off[i, t - 1].Y * 0.94f);
            (float X, float Y) P(int i) => (men[i][t].X + e[i].X, men[i][t].Y + e[i].Y);
            void Push(int i, (float X, float Y) from, float least, float share)
            {
                var p = P(i); float d = Far(p, from); if (d >= least) return;
                float x = p.X - from.X, y = (p.Y - from.Y) * High; if (d < 1e-3f) { x = i % 2 == 0 ? 1 : -1; y = 0; d = 1; }
                float by = (least - Math.Min(d, least)) * share; if (d == 1) by = least * share;
                e[i] = (e[i].X + x / d * by, e[i].Y + y / d * by / High);
            }
            for (int again = 0; again < 12; again++)
            {
                for (int i = 0; i < n; i++) for (int j = i + 1; j < n; j++) { var a = P(i); var b = P(j); Push(i, b, Clear, 0.5f); Push(j, a, Clear, 0.5f); }
                for (int i = 0; i < n; i++) for (int k = 0; k < stay.Count; k++) Push(i, stay[k][t], k == 0 ? Mine : Clear, 1);
            }
            for (int i = 0; i < n; i++) off[i, t] = e[i];
        }
        for (int i = 0; i < n; i++)
        {
            var o = new (float X, float Y)[all];
            for (int t = 0; t < all; t++)
            {
                float x = 0, y = 0, sum = 0;
                for (int d = -5; d <= 5; d++) { int u = Math.Clamp(t + d, 0, all - 1); float w = 6 - Math.Abs(d); x += off[i, u].X * w; y += off[i, u].Y * w; sum += w; }
                o[t] = (Math.Clamp(men[i][t].X + x / sum, Side, 1 - Side), Math.Clamp(men[i][t].Y + y / sum, Ends, 1 - Ends));
            }
            men[i] = o;
        }
    }

    // The ball in possession: at the feet of whoever has it in FM's picture, wherever he is now, and straight from one to the next, in FM's time
    private static (float X, float Y)[] Passed((float X, float Y)[] ball, List<((float X, float Y)[] Was, (float X, float Y)[] Now)> by)
    {
        int n = ball.Length; var who = new int[n]; var o = new (float X, float Y)[n];
        for (int t = 0; t < n; t++)
        {
            int a = Math.Max(0, t - 1), b = Math.Min(n - 1, t + 1), near = -1; float least = Feet;
            for (int i = 0; i < by.Count; i++) { float d = Far(ball[t], by[i].Was[t]); if (d < least) { least = d; near = i; } }
            who[t] = -1; if (near < 0) continue;
            // his if it goes with him, or turns, starts or ends at his feet; a ball that only runs past him is not
            var w = by[near].Was; float x = ball[b].X - ball[a].X - (w[b].X - w[a].X), y = (ball[b].Y - ball[a].Y - (w[b].Y - w[a].Y)) * High;
            bool goes = MathF.Sqrt(x * x + y * y) < 0.012f * (b - a);
            float x1 = ball[t].X - ball[a].X, y1 = (ball[t].Y - ball[a].Y) * High, x2 = ball[b].X - ball[t].X, y2 = (ball[b].Y - ball[t].Y) * High, l = MathF.Sqrt((x1 * x1 + y1 * y1) * (x2 * x2 + y2 * y2));
            bool turns = l > 1e-6f && (x1 * x2 + y1 * y2) / l < 0.8f;
            if (goes || turns || t == 0 || t == n - 1) who[t] = near;
        }
        // who has it, from when to when. The way to the next man may be longer now: it leaves a little sooner and comes a little later, and
        // whoever has it for too short a time for that is left out
        var has = new List<(int Man, int From, int To)>();
        for (int t = 0; t < n; t++)
        {
            if (who[t] < 0) continue;
            if (has.Count > 0 && has[^1].Man == who[t]) has[^1] = (who[t], has[^1].From, t); else has.Add((who[t], t, t));
        }
        if (has.Count == 0) return Moved(ball, by[0].Now[0].X - by[0].Was[0].X, 0);
        (float X, float Y) At(int man, int t) { var (was, now) = by[man]; float x = ball[t].X - was[t].X, y = ball[t].Y - was[t].Y, d = Far(ball[t], was[t]), k = d > Feet * 0.7f ? Feet * 0.7f / d : 1; return (now[t].X + x * k, now[t].Y + y * k); }
        float quick = 0; for (int t = 1; t < n; t++) quick = Math.Max(quick, Far(ball[t - 1], ball[t])); quick = Math.Max(quick * 1.25f, 0.02f);
        for (int k = 0; k + 1 < has.Count;)
        {
            var (a, b) = (has[k], has[k + 1]);
            while (Far(At(a.Man, a.To), At(b.Man, b.From)) > quick * (b.From - a.To))
            {
                if (a.To - a.From >= b.To - b.From && a.To > a.From) a.To--; else if (b.From < b.To) b.From++; else if (a.To > a.From) a.To--; else break;
            }
            if (Far(At(a.Man, a.To), At(b.Man, b.From)) <= quick * (b.From - a.To)) { has[k] = a; has[k + 1] = b; k++; continue; }
            has.RemoveAt(has[k].To - has[k].From < has[k + 1].To - has[k + 1].From ? k : k + 1);
            if (k > 0) k--;
            if (k + 1 < has.Count && has[k].Man == has[k + 1].Man) { has[k] = (has[k].Man, has[k].From, has[k + 1].To); has.RemoveAt(k + 1); }
        }
        for (int k = 0; k < has.Count; k++)
        {
            var (man, from, to) = has[k];
            for (int t = from; t <= to; t++) o[t] = At(man, t);
            if (k + 1 == has.Count) break;
            var next = has[k + 1]; var end = At(next.Man, next.From);
            for (int t = to + 1; t < next.From; t++) { float f = (float)(t - to) / (next.From - to); f = 1 - MathF.Pow(1 - f, 1.25f); o[t] = (o[to].X + (end.X - o[to].X) * f, o[to].Y + (end.Y - o[to].Y) * f); }
        }
        int first = has[0].From, last = has[^1].To;
        for (int t = 0; t < first; t++) o[t] = (ball[t].X + o[first].X - ball[first].X, ball[t].Y + o[first].Y - ball[first].Y);
        for (int t = last + 1; t < n; t++) o[t] = (ball[t].X + o[last].X - ball[last].X, ball[t].Y + o[last].Y - ball[last].Y);
        for (int t = 0; t < n; t++) o[t] = (Math.Clamp(o[t].X, 0.02f, 0.98f), Math.Clamp(o[t].Y, 0.02f, 0.98f));
        return o;
    }
}
