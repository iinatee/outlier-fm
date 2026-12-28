using System;
using System.Collections.Generic;

namespace Outlier;

// What a role does, as places on a pitch over time (RoleMap.cs draws it), without FM or Unity. FM keeps a moving picture for every role: each
// man and the ball with the places they pass, the time of each, and how the way between two is taken (curves of the kind web pages use).
internal static class RolePathRule
{
    // From here to the end, begun at frame Start. Out and In: the pace, as the two handles of a curve from 0,0 to 1,1.
    // Bend and Back: how far the way swings out, from its start and from its end. Moves: false for the last one, which only holds the place
    internal readonly record struct Leg(float Start, (float X, float Y) From, (float X, float Y) To, bool Moves, (float X, float Y) Out, (float X, float Y) In, (float X, float Y) Bend, (float X, float Y) Back);

    private static float Curve(float t, float a, float b) => 3 * (1 - t) * (1 - t) * t * a + 3 * (1 - t) * t * t * b + t * t * t;

    // how far along at this share of the time
    internal static float Pace(float u, (float X, float Y) a, (float X, float Y) b)
    {
        if (u <= 0) return 0;
        if (u >= 1) return 1;
        float lo = 0, hi = 1;
        for (int i = 0; i < 18; i++) { float m = (lo + hi) / 2; if (Curve(m, a.X, b.X) < u) lo = m; else hi = m; }
        return Curve((lo + hi) / 2, a.Y, b.Y);
    }

    internal static (float X, float Y) At(IReadOnlyList<Leg> legs, float frame)
    {
        if (frame <= legs[0].Start) return legs[0].From;
        int i = 0;
        while (i + 1 < legs.Count && legs[i + 1].Start <= frame) i++;
        var l = legs[i];
        if (!l.Moves) return l.From;
        if (i + 1 >= legs.Count) return l.To;
        float q = Pace((frame - l.Start) / Math.Max(1e-6f, legs[i + 1].Start - l.Start), l.Out, l.In), r = 1 - q;
        float One(float s, float e, float a, float b) => r * r * r * s + 3 * r * r * q * (s + a) + 3 * r * q * q * (e + b) + q * q * q * e;
        bool bent = l.Bend != default || l.Back != default;
        return bent ? (One(l.From.X, l.To.X, l.Bend.X, l.Back.X), One(l.From.Y, l.To.Y, l.Bend.Y, l.Back.Y))
            : (l.From.X + (l.To.X - l.From.X) * q, l.From.Y + (l.To.Y - l.From.Y) * q);
    }

    // the whole way in n even steps of time, as shares of the pitch
    internal static (float X, float Y)[] Way(IReadOnlyList<Leg> legs, float end, int n, float wide, float high)
    {
        var way = new (float X, float Y)[n + 1];
        for (int i = 0; i <= n; i++) { var p = At(legs, end * i / n); way[i] = (p.X / wide, p.Y / high); }
        return way;
    }

    internal static (float X, float Y) Along((float X, float Y)[] way, float u)
    {
        float x = Math.Clamp(u, 0, 1) * (way.Length - 1);
        int i = Math.Min((int)x, way.Length - 2);
        float f = x - i;
        return (way[i].X + (way[i + 1].X - way[i].X) * f, way[i].Y + (way[i + 1].Y - way[i].Y) * f);
    }

    // The way so far, with no two points closer than `least`, and where he is now last
    internal static List<(float X, float Y)> Behind((float X, float Y)[] way, float u, float least)
    {
        var o = new List<(float X, float Y)>();
        int n = (int)(Math.Clamp(u, 0, 1) * (way.Length - 1));
        for (int i = 0; i <= n; i++) if (o.Count == 0 || Far(o[^1], way[i]) > least) o.Add(way[i]);
        var end = Along(way, u);
        if (Far(o[^1], end) > 0.5f || o.Count > 1) o.Add(end);
        return o;
    }

    // FM draws a role on one side of the pitch, mostly the right. side: where the player plays, -1 left, 0 the middle or unknown, 1 right
    internal static bool Turned((float X, float Y)[] way, int side)
    {
        if (side == 0) return false;
        float sum = 0;
        foreach (var p in way) sum += p.X;
        float off = sum / way.Length - 0.5f;
        return Math.Abs(off) > 0.02f && Math.Sign(off) != side;
    }

    private static float Far((float X, float Y) a, (float X, float Y) b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    // FM draws every role off to one side, the ones in the middle of the pitch too (Nathan 23 Dec 19:49: "central positions appear to one
    // side"). For a man who plays in the middle: how far everything moves across, so that his run lies about the middle, and he starts no
    // more than `lean` from it. Shares of the pitch
    internal static float Middle((float X, float Y)[] way, float lean = 0.08f)
    {
        var (lo, hi) = Wide(way);
        return 0.5f - Math.Clamp((lo + hi) / 2, way[0].X - lean, way[0].X + lean);
    }

    internal static (float Lo, float Hi) Wide((float X, float Y)[] way)
    {
        float lo = 1, hi = 0; foreach (var p in way) { lo = Math.Min(lo, p.X); hi = Math.Max(hi, p.X); }
        return (lo, hi);
    }

    // Where a place is then: moved as far as he is anywhere he runs, less and less towards the side lines, so that nobody leaves the pitch
    // and nobody changes places
    internal static float Across(float x, float by, float lo, float hi)
    {
        if (x < lo) return lo > 0 ? x * (lo + by) / lo : x;
        if (x > hi) return hi < 1 ? 1 - (1 - x) * (1 - hi - by) / (1 - hi) : x;
        return x + by;
    }

    // Only the turns that count (Nathan 23 Dec 18:27: "can the player patch outline look less drawn in paint", 19:49: "The runs aren't all
    // clean"): FM's men wander by a step or two, and turn on the spot before and after a run, and at this size both are a tangle. Whatever
    // strays less than `least` from the straight way goes, or than an eighth of its length (a slight bend in a long run reads as a kink), and
    // so does every leg shorter than `leg`; what is left he does at his own pace
    private const float Slight = 0.125f;
    internal static (float X, float Y)[] Clean((float X, float Y)[] way, float least, float leg)
    {
        var turns = new SortedSet<int> { 0, way.Length - 1 };
        var open = new Stack<(int A, int B)>(); open.Push((0, way.Length - 1));
        while (open.Count > 0)
        {
            var (a, b) = open.Pop(); float most = Math.Max(least, Slight * Far(way[a], way[b])); int at = -1;
            for (int i = a + 1; i < b; i++) { float d = Off(way[i], way[a], way[b]).Far; if (d > most) { most = d; at = i; } }
            if (at < 0) continue;
            turns.Add(at); open.Push((a, at)); open.Push((at, b));
        }
        var keep = new List<int>(turns);
        while (keep.Count > 2)
        {
            int k = 0; float least_ = float.MaxValue;
            for (int i = 0; i + 1 < keep.Count; i++) { float d = Far(way[keep[i]], way[keep[i + 1]]); if (d < least_) { least_ = d; k = i; } }
            if (least_ >= leg) break;
            // of its two ends the one that changes the way less; where he starts and where he ends up stay
            float Lost(int i) => i == 0 || i == keep.Count - 1 ? float.MaxValue : Off(way[keep[i]], way[keep[i - 1]], way[keep[i + 1]]).Far;
            keep.RemoveAt(Lost(k) <= Lost(k + 1) ? k : k + 1);
        }
        var o = new (float X, float Y)[way.Length]; int from = 0;
        foreach (int to in keep)
        {
            float all = 0, on = 0; for (int i = from; i < to; i++) all += Far(way[i], way[i + 1]);
            for (int i = from; i <= to; i++)
            {
                if (i > from) on += Far(way[i - 1], way[i]);
                float f = all > 0 ? on / all : 0;
                o[i] = (way[from].X + (way[to].X - way[from].X) * f, way[from].Y + (way[to].Y - way[from].Y) * f);
            }
            from = to;
        }
        return o;
    }

    // The same way with its corners rounded. Line: as a line, in even steps of about `step`; Men: where he is on it at each moment
    internal static ((float X, float Y)[] Line, (float X, float Y)[] Men) Rounded((float X, float Y)[] way, float step = 1.5f, int times = 60)
    {
        var on = new float[way.Length];
        for (int i = 1; i < way.Length; i++) on[i] = on[i - 1] + Far(way[i - 1], way[i]);
        float all = on[^1]; int n = Math.Max(1, (int)MathF.Round(all / step));
        var line = new (float X, float Y)[n + 1];
        for (int i = 0, j = 0; i <= n; i++)
        {
            float w = all * i / n;
            while (j + 2 < way.Length && on[j + 1] < w) j++;
            float f = on[j + 1] > on[j] ? Math.Clamp((w - on[j]) / (on[j + 1] - on[j]), 0, 1) : 0;
            line[i] = (way[j].X + (way[j + 1].X - way[j].X) * f, way[j].Y + (way[j + 1].Y - way[j].Y) * f);
        }
        for (; times > 0; times--)
        {
            var before = line[0];
            for (int i = 1; i < n; i++) { var p = line[i]; line[i] = ((before.X + 2 * p.X + line[i + 1].X) / 4, (before.Y + 2 * p.Y + line[i + 1].Y) / 4); before = p; }
        }
        var men = new (float X, float Y)[way.Length];
        for (int i = 0; i < way.Length; i++) men[i] = Along(line, all > 0 ? on[i] / all : 0);
        return (line, men);
    }

    // How far p is from the line a to b, and where along it that is
    private static (float Far, float Along) Off((float X, float Y) p, (float X, float Y) a, (float X, float Y) b)
    {
        float x = b.X - a.X, y = b.Y - a.Y, l = x * x + y * y, t = l > 0 ? Math.Clamp(((p.X - a.X) * x + (p.Y - a.Y) * y) / l, 0, 1) : 0;
        return (Far(p, (a.X + x * t, a.Y + y * t)), t);
    }

    // The room he covers, as a picture of wide by high dots, one a unit, its lowest row first: how strong it is at each, 0 to 1. Round the
    // way by `reach`, soft over the last `soft` units, and stronger towards where he ends up (`from` to `to`)
    internal static float[] Patch((float X, float Y)[] line, int wide, int high, float reach = 16f, float soft = 3.5f, float from = 0.10f, float to = 0.30f)
    {
        var o = new float[wide * high];
        const int By = 3;                                  // the line's steps are finer than this needs
        int last = line.Length - 1;
        for (int i = 0; i < Math.Max(1, last); i += By)
        {
            var a = line[i]; var b = line[Math.Min(i + By, last)];
            int x0 = Math.Max(0, (int)(Math.Min(a.X, b.X) - reach)), x1 = Math.Min(wide - 1, (int)(Math.Max(a.X, b.X) + reach));
            int y0 = Math.Max(0, (int)(Math.Min(a.Y, b.Y) - reach)), y1 = Math.Min(high - 1, (int)(Math.Max(a.Y, b.Y) + reach));
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    var (d, t) = Off((x + 0.5f, y + 0.5f), a, b);
                    if (d >= reach) continue;
                    float e = Math.Min((reach - d) / soft, 1), s = e * e * (3 - 2 * e) * (from + (to - from) * (last > 0 ? Math.Min((i + By * t) / last, 1) : 0));
                    ref float at = ref o[(high - 1 - y) * wide + x];
                    if (s > at) at = s;
                }
        }
        return o;
    }

    // How far past the end the arrow's tip can be and still be on the pitch: `reach` clears his disc; less where the line at the side is near
    internal static float Room((float X, float Y) end, float way, float wide, float high, float reach = 17f, float edge = 6f)
    {
        float x = MathF.Cos(way), y = MathF.Sin(way), r = reach;
        if (x > 1e-3f) r = Math.Min(r, (wide - edge - end.X) / x); else if (x < -1e-3f) r = Math.Min(r, (edge - end.X) / x);
        if (y > 1e-3f) r = Math.Min(r, (high - edge - end.Y) / y); else if (y < -1e-3f) r = Math.Min(r, (edge - end.Y) / y);
        return Math.Max(0, r);
    }

    // Where the arrow points, in radians; null for a role that stays where it is
    internal static float? Points(IReadOnlyList<(float X, float Y)> way, float back = 5f, float least = 9f)
    {
        if (way.Count < 2) return null;
        var end = way[^1]; float most = 0;
        foreach (var p in way) most = Math.Max(most, Far(way[0], p));
        if (most < least) return null;
        int i = way.Count - 2;
        while (i > 0 && Far(way[i], end) < back) i--;
        return MathF.Atan2(end.Y - way[i].Y, end.X - way[i].X);
    }

    internal const float Hold = 1.1f, Out = 0.35f, In = 0.35f, Beat = 0.25f;

    // Everybody comes in, stands a beat (that is the formation), then the run, a moment at its end, everybody goes out, and again. Run: how
    // much of it is done; Show: how clearly the men stand there. Until 0.20 they ran while they came in
    internal static (float Run, float Show) Clock(float since, float seconds)
    {
        float before = In + Beat, all = before + seconds + Hold + Out, t = since % all;
        float show = t < In ? t / In : t > all - Out ? (all - t) / Out : 1f; show = Math.Clamp(show, 0f, 1f);
        return (Math.Clamp((t - before) / seconds, 0f, 1f), show * show * (3 - 2 * show));
    }

    // The same as Along, but round from one sample to the next: a man changes his pace and his way without a jerk
    internal static (float X, float Y) Glide((float X, float Y)[] way, float u)
    {
        float x = Math.Clamp(u, 0, 1) * (way.Length - 1);
        int i = Math.Min((int)x, way.Length - 2); float f = x - i;
        var a = way[Math.Max(0, i - 1)]; var b = way[i]; var c = way[i + 1]; var d = way[Math.Min(way.Length - 1, i + 2)];
        float One(float p, float q, float r, float s) => q + 0.5f * f * (r - p + f * (2 * p - 5 * q + 4 * r - s + f * (3 * (q - r) + s - p)));
        return (One(a.X, b.X, c.X, d.X), One(a.Y, b.Y, c.Y, d.Y));
    }
}
