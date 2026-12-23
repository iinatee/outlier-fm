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

    // the same way with fewer points: none closer than `least` to the one before, the last one kept
    internal static List<(float X, float Y)> Thinned((float X, float Y)[] way, float wide, float high, float least)
    {
        var o = new List<(float X, float Y)>();
        foreach (var p in way)
        {
            var q = (X: p.X * wide, Y: p.Y * high);
            if (o.Count == 0 || Far(o[^1], q) >= least) o.Add(q);
        }
        var end = (way[^1].X * wide, way[^1].Y * high);
        if (o.Count > 1) o[^1] = end; else if (Far(o[0], end) > 0.01f) o.Add(end);
        return o;
    }

    private static float Far((float X, float Y) a, (float X, float Y) b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    // Lines of `on` with gaps of `off`, along the way
    internal static List<((float X, float Y) A, (float X, float Y) B)> Dashes(List<(float X, float Y)> way, float on, float off)
    {
        var o = new List<((float X, float Y), (float X, float Y))>();
        float left = on; bool draw = true;
        for (int i = 0; i + 1 < way.Count; i++)
        {
            var a = way[i]; var b = way[i + 1]; float len = Far(a, b), at = 0;
            while (len - at > 1e-4f)
            {
                float step = Math.Min(left, len - at);
                if (draw) o.Add(((a.X + (b.X - a.X) * at / len, a.Y + (b.Y - a.Y) * at / len), (a.X + (b.X - a.X) * (at + step) / len, a.Y + (b.Y - a.Y) * (at + step) / len)));
                at += step; left -= step;
                if (left <= 1e-4f) { draw = !draw; left = draw ? on : off; }
            }
        }
        return o;
    }

    // Where the arrow points, in radians; null for a role that stays where it is
    internal static float? Points(List<(float X, float Y)> way, float back = 4f, float least = 9f)
    {
        if (way.Count < 2) return null;
        var end = way[^1]; float most = 0;
        foreach (var p in way) most = Math.Max(most, Far(way[0], p));
        if (most < least) return null;
        int i = way.Count - 2;
        while (i > 0 && Far(way[i], end) < back) i--;
        return MathF.Atan2(end.Y - way[i].Y, end.X - way[i].X);
    }

    internal const float Hold = 1.1f, Out = 0.35f, In = 0.3f;

    // The run, a moment at its end, and again. Run: how much of it is done; Show: how clearly the men stand there
    internal static (float Run, float Show) Clock(float since, float seconds)
    {
        float all = seconds + Hold + Out, t = since % all;
        float show = t < In ? t / In : t > all - Out ? (all - t) / Out : 1f;
        return (Math.Min(t / seconds, 1f), Math.Clamp(show, 0f, 1f));
    }
}
