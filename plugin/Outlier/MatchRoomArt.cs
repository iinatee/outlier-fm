using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;
namespace Outlier;

// The team talk's dressing room as a picture: its greys are concrete, wood and leather, not the page's (MatchGridDressing.cs lays the page over it)
internal static partial class MatchGrid
{
    // a locker with its rail and the hanger, its middle the shirt's
    private static void Locker(IPen p, float iw, float cab, float sz, uint back)
    {
        p.Area(HomePlan.Crown(iw, cab, 6), Theme.Blend(0x0B1015, back, 0.34), 1); for (int k = 0; k < 14; k++) p.Rect(0, cab * k / 14, iw, cab / 14 + 0.5f, 0x05080B, 0.035f * k); p.Rect(0, 12, iw, 3, White, 0.16f); p.Rect(0, 15, iw, 3, 0x05080B, 0.7f); float m = sz / 2 - 12; p.Path(new[] { m, 15, m, 20 + sz * 0.07f }, 0xD5DCE3, 0.9f, 2); p.Path(new[] { m - sz * 0.19f, 20 + sz * 0.15f, m, 20 + sz * 0.07f, m + sz * 0.19f, 20 + sz * 0.15f }, 0xD5DCE3, 0.9f, 2);
    }

    // the dressing room, ours: a back wall in the club's colour, a side wall each way with the kit on its pegs, benches with towels and bottles, boots under them, a bag and balls on the floor
    private static void Dressing(IPen p, float w, float h, float cx, float rail, float foot, float near, float mid2, uint one, uint two, uint side, uint mid)
    {
        const int n = 60; float f = cx / 232, big = 0.55f + 0.45f * f; uint pale = Theme.Blend(0x56616B, one, 0.06), dim = 0x2B333B;
        for (int i = 0; i < n; i++) { float a = cx + i * (w - 2 * cx) / n; double b = Math.Sin(Math.PI * (i + 0.5) / n); p.Rect(a, 0, (w - 2 * cx) / n + 0.6f, foot, Theme.Blend(side, mid, 0.25 + 0.75 * b), 1); }
        // blockwork
        for (float y = 20; y < foot; y += 32) { p.Rect(cx, y, w - 2 * cx, 1.5f, 0x000000, 0.2f); p.Rect(cx, y + 1.5f, w - 2 * cx, 1, White, 0.04f); for (float x = cx + ((int)(y / 32) % 2 == 0 ? 0 : 36); x < w - cx; x += 72) p.Rect(x, y, 1.5f, 32, 0x000000, 0.14f); }
        // floor
        p.Area(new[] { cx, foot, w - cx, foot, w, near, w, h, 0, h, 0, near }, 0x2A3036, 1); for (int i = 1; i < 12; i++) { float y = foot + i * i * 2.2f; p.Line(Math.Max(0, cx - (y - foot) * cx / (near - foot)), y, Math.Min(w, w - cx + (y - foot) * cx / (near - foot)), y, 0x000000, 0.25f, 1.2f); } for (int i = -16; i <= 16; i++) p.Line(w / 2 + i * 58, foot, w / 2 + i * 128, h, 0x000000, 0.22f, 1.2f);
        p.Rect(cx, foot - 10, w - 2 * cx, 10, 0x14191E, 1); for (int i = 0; i < 10; i++) p.Area(new[] { cx, foot + i * 4, w - cx, foot + i * 4, w - cx, foot + i * 4 + 4, cx, foot + i * 4 + 4 }, 0x000000, 0.3f * (10 - i) / 10);
        foreach (bool right in new[] { false, true })
        {
            float X(float x) => right ? w - x : x; float[] M(params float[] q) { var o = new float[q.Length]; for (int i = 0; i < q.Length; i += 2) { o[i] = X(q[i]); o[i + 1] = q[i + 1]; } return o; }
            // at x: how near it is, where the peg rail, the seat and the floor run
            float K(float x) => 1 - x / cx; float Seat(float x) => foot - 56 + 62 * K(x); float Ground(float x) => foot + (near - foot) * K(x); float Rail(float x) => rail - 12 * K(x);
            for (int i = 0; i < 16; i++) { float a = cx * i / 16, b = cx * (i + 1) / 16 + 0.6f; p.Area(M(a, 0, b, 0, b, Ground(b), a, Ground(a)), Theme.Blend(pale, dim, 0.15 + 0.6 * i / 16), 1); }
            for (int i = 1; i < 10; i++) { float y = foot * i / 10; p.Line(X(0), y + (y - rail + 22) * 0.21f, X(cx), y, 0x000000, 0.18f, 1.3f); } for (int i = 0; i < 6; i++) p.Rect(right ? w - cx - i * 5 - 5 : cx + i * 5, 0, 5, foot, 0x000000, 0.2f * (6 - i) / 6);
            // pegs
            p.Area(M(0, Rail(0) - 9, cx, Rail(cx) - 6, cx, Rail(cx) + 5, 0, Rail(0) + 8), 0x9A7045, 1); p.Line(X(0), Rail(0) - 9, X(cx), Rail(cx) - 6, 0xC79A66, 0.9f, 1.6f);
            // kit, the far ones first
            foreach (var (at, size) in new[] { (194f, 0.6f), (143f, 0.74f), (82f, 0.92f), (4f, 1.14f) })
            {
                float x0 = at * f, k = size * big; float sw = 104 * k, sh = 128 * k, y0 = Rail(x0) + 14 * k; float[] S(params float[] q) { var o = new float[q.Length]; for (int i = 0; i < q.Length; i += 2) { o[i] = X(x0 + (q[i] - 0.5f) * sw); o[i + 1] = y0 + q[i + 1] * sh - (q[i] - 0.5f) * 5 * k; } return o; }
                p.Area(S(0.3f, 0.14f, 1.02f, 0.14f, 1.02f, 1.04f, 0.3f, 1.06f), 0x000000, 0.22f); p.Path(S(0.5f, 0, 0.5f, -0.06f, 0.44f, -0.1f), 0xD5DCE3, 0.9f, 1.8f);
                float[] torso = { 0.34f, 0, 0.42f, 0.06f, 0.58f, 0.06f, 0.66f, 0, 0.88f, 0.07f, 0.82f, 0.34f, 0.84f, 1, 0.5f, 1.03f, 0.16f, 1, 0.18f, 0.34f, 0.12f, 0.07f }; uint dark = Theme.Blend(one, 0x05080B, 0.32);
                p.Area(S(0.88f, 0.07f, 1.03f, 0.42f, 0.84f, 0.47f, 0.78f, 0.2f), dark, 1); p.Area(S(0.12f, 0.07f, -0.03f, 0.42f, 0.16f, 0.47f, 0.22f, 0.2f), dark, 1); p.Area(S(torso), Theme.Blend(one, 0x05080B, 0.12), 1);
                p.Area(S(1.0f, 0.36f, 1.03f, 0.42f, 0.84f, 0.47f, 0.825f, 0.41f), two, 1); p.Area(S(0, 0.36f, -0.03f, 0.42f, 0.16f, 0.47f, 0.175f, 0.41f), two, 1); p.Path(S(0.34f, 0, 0.42f, 0.06f, 0.58f, 0.06f, 0.66f, 0), two, 1, 3.2f * k);
                foreach (var (a, b, c, d) in new[] { (0.3f, 0.36f, 0.27f, 0.99f), (0.44f, 0.5f, 0.42f, 1f), (0.58f, 0.42f, 0.6f, 1f), (0.72f, 0.34f, 0.74f, 0.99f) }) { p.Path(S(a, b, c, d), 0x000000, 0.2f, 3 * k); p.Path(S(a + 0.035f, b, c + 0.035f, d), White, 0.12f, 1.6f * k); }
                var g = S(0.66f, 0.2f); p.Disc(g[0], g[1], 3.4f * k, two, 0.9f); p.Area(S(0.7f, 0.07f, 0.88f, 0.07f, 0.82f, 0.34f, 0.84f, 1, 0.7f, 1.02f), 0x000000, 0.14f);
            }
            // the bench: seat, front edge, legs, and boots on the floor under it
            const float deep = 52; foreach (float at in new[] { 30f, 128f, 206f }) { float x = at * f, kk = 0.6f + 0.5f * K(x), bx = x + deep * kk; p.Area(M(bx - 5 * kk, Seat(x) + 20 * kk, bx + 2 * kk, Seat(x) + 20 * kk, bx + 2 * kk, Ground(x) + 30 * kk, bx - 5 * kk, Ground(x) + 30 * kk), 0x171C21, 1); }
            p.Area(M(0, Seat(0), cx, Seat(cx), cx + 30, Seat(cx) + 12, 62, Seat(0) + 34, 0, Seat(0) + 60), 0xA87A4B, 1); p.Area(M(0, Seat(0) + 60, 62, Seat(0) + 34, cx + 30, Seat(cx) + 12, cx + 30, Seat(cx) + 20, 62, Seat(0) + 47, 0, Seat(0) + 73), 0x6E4C2B, 1); p.Line(X(0), Seat(0) + 22, X(cx + 14), Seat(cx) + 6, 0x6E4C2B, 0.8f, 1.5f); p.Line(X(62), Seat(0) + 34, X(cx + 30), Seat(cx) + 12, 0xD9AE79, 0.7f, 1.3f);
            foreach (var (at, size, c) in new[] { (236f, 0.6f, 0x9AA4ADu), (252f, 0.6f, 0x9AA4ADu), (150f, 0.85f, 0x3A4A5Eu), (172f, 0.82f, 0x3A4A5Eu), (70f, 1.1f, 0x8C3B32u), (100f, 1.08f, 0x8C3B32u) })
            { float x = at * f, k = size * big; float y = foot + (near - foot) * Math.Max(0, 1 - (x - 20) / cx) + 6; p.Area(M(x - 3 * k, y + 3 * k, x + 31 * k, y + 3 * k, x + 28 * k, y + 7 * k, x, y + 7 * k), 0x000000, 0.4f); p.Area(M(x, y - 15 * k, x + 9 * k, y - 16 * k, x + 13 * k, y - 8 * k, x + 25 * k, y - 5 * k, x + 28 * k, y + 1 * k, x, y + 2 * k), c, 1); p.Area(M(x, y, x + 28 * k, y, x + 27 * k, y + 3.5f * k, x, y + 3.5f * k), 0x0B0F13, 1); p.Line(X(x + 11 * k), y - 12 * k, X(x + 19 * k), y - 6 * k, White, 0.8f, 1.4f * k); }
            // folded towels and drinks
            foreach (var (at, size, many) in new[] { (176f, 0.66f, 3), (40f, 1.05f, 4) }) for (int i = 0; i < many; i++) { float x = at * f, k = size * big; float y = Seat(x) + 15 * k - i * 9 * k, tw = 50 * k; p.Area(M(x, y - 9 * k, x + tw, y - 11 * k, x + tw, y - 2 * k, x, y), i % 2 == 0 ? 0xB9C1C8u : 0xA5AEB6u, 1); p.Line(X(x), y, X(x + tw), y - 2 * k, 0x6B7680, 0.9f, 1.2f); p.Line(X(x), y - 4.5f * k, X(x + tw), y - 6.5f * k, 0x8D98A2, 0.5f, 0.8f); }
            foreach (var (at, size) in new[] { (112f, 0.9f), (129f, 0.86f), (146f, 0.82f) }) { float x = at * f, k = size * big; float y = Seat(x) + 12 * k; p.Area(M(x, y - 32 * k, x + 13 * k, y - 32 * k, x + 13 * k, y, x, y), one, 1); p.Area(M(x + 9 * k, y - 32 * k, x + 13 * k, y - 32 * k, x + 13 * k, y, x + 9 * k, y), 0x000000, 0.25f); p.Area(M(x + 1.5f * k, y - 39 * k, x + 11.5f * k, y - 39 * k, x + 13 * k, y - 32 * k, x, y - 32 * k), 0x14191E, 1); p.Area(M(x + 4.5f * k, y - 44 * k, x + 8.5f * k, y - 44 * k, x + 8.5f * k, y - 39 * k, x + 4.5f * k, y - 39 * k), 0x14191E, 1); p.Area(M(x, y - 20 * k, x + 13 * k, y - 20 * k, x + 13 * k, y - 14 * k, x, y - 14 * k), two, 0.9f); }
        }
        // a bench along the back wall with balls in a net at one end, and the kit bag
        void Ball(float x, float y, float r) { p.Disc(x + 2, y + r * 0.9f, r * 0.9f, 0x000000, 0.28f); p.Disc(x, y, r, 0x8D969E, 1); p.Disc(x - r * 0.12f, y - r * 0.14f, r * 0.84f, 0xA9B2BA, 1); p.Disc(x - r * 0.24f, y - r * 0.28f, r * 0.58f, 0xC0C8CE, 1); float[] Pent(float a, float b, float q) => Enumerable.Range(0, 5).SelectMany(i => new[] { a + q * MathF.Sin(i * 1.2566f), b - q * MathF.Cos(i * 1.2566f) }).ToArray(); p.Area(Pent(x, y, r * 0.36f), 0x1B2127, 1); for (int i = 0; i < 5; i++) { float sx = MathF.Sin(i * 1.2566f), sy = -MathF.Cos(i * 1.2566f); p.Line(x + sx * r * 0.36f, y + sy * r * 0.36f, x + sx * r * 0.74f, y + sy * r * 0.74f, 0x1B2127, 0.8f, 1.2f); p.Disc(x + sx * r * 0.82f, y + sy * r * 0.82f, r * 0.16f, 0x1B2127, 1); } p.Ring(x, y, r, 0x000000, 0.35f, 1.2f); }
        float ax = w - mid2, ay = foot + 56; Ball(ax + 74, ay, 19); Ball(ax + 114, ay + 13, 20); Ball(ax + 36, ay + 16, 20);
        { float x = mid2 - 106, y = foot + 22; p.Area(new[] { x - 8, y + 66, x + 222, y + 66, x + 208, y + 76, x + 4, y + 76 }, 0x000000, 0.4f); p.Path(new[] { x + 62, y + 6, x + 70, y - 20, x + 142, y - 20, x + 150, y + 6 }, 0x0B0F13, 1, 6); p.Area(new[] { x + 10, y + 8, x + 24, y, x + 190, y, x + 204, y + 8, x + 212, y + 60, x + 204, y + 69, x + 8, y + 69, x, y + 60 }, 0x1B222A, 1); p.Area(new[] { x + 10, y + 8, x + 24, y, x + 190, y, x + 204, y + 8, x + 205, y + 15, x + 9, y + 15 }, 0x2C3640, 1); p.Area(new[] { x + 52, y, x + 66, y, x + 66, y + 69, x + 52, y + 69 }, one, 1); p.Area(new[] { x + 148, y, x + 162, y, x + 162, y + 69, x + 148, y + 69 }, one, 1); p.Line(x + 12, y + 15, x + 203, y + 15, 0x7B8792, 0.8f, 1.2f); p.Path(new[] { x + 66, y + 30, x + 148, y + 30 }, 0x0B0F13, 0.9f, 1.5f); }
        // ceiling light and the dark of the corners, so that what is to be read stands out
        for (int i = 0; i < 16; i++) p.Rect(0, i * 7, w, 7, White, 0.07f * (16 - i) / 16); p.Rect(0, 0, w, h, 0x05080B, 0.24f); for (int i = 0; i < 12; i++) p.Rect(0, h - (i + 1) * 14, w, 14, 0x05080B, 0.06f * (12 - i));
    }
}
