using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

// A drawing only: the team talk in the dressing room (owner 1 Jan 2027: "Player reactions need to be clearer what the reaction is and in a standardised layout.")
internal static partial class MatchGrid
{
    private static readonly string[] Ways = { "Very positive", "Positive", "No reaction", "Uneasy", "Negative" };
    private static readonly uint[] WayInk = { 0x52D17C, 0xA8D65C, 0x8E9AA6, 0xF2A93B, 0xF0625A };
    private static int Way(DayMan m)
    {
        int tone = DayRule.Tone(m.Took, m.TookLevel, true); string s = m.Took.ToLowerInvariant(); if (tone == 0) return 2; if (tone == -2) return 3; if (tone < 0) return 4; return m.TookLevel is 7 or 8 or >= 22 || s.Contains("fired") || s.Contains("inspired") ? 0 : 1;
    }
    private static void WayFace(IPen p, int way, float r)
    {
        uint c = WayInk[way]; const uint ink = 0x10161C; p.Disc(r, r, r, c, 1); float k = r / 8; void L(params float[] q) => p.Path(q.Select(v => v * k).ToArray(), ink, 1, 1.5f * k); p.Disc(5.4f * k, 6.2f * k, 1.1f * k, ink, 1); p.Disc(10.6f * k, 6.2f * k, 1.1f * k, ink, 1);
        switch (way) { case 0: p.Area(new[] { 4f, 9, 12, 9, 11, 11.6f, 9.2f, 12.8f, 6.8f, 12.8f, 5, 11.6f }.Select(v => v * k).ToArray(), ink, 1); break; case 1: L(4.6f, 9.6f, 6, 11.1f, 8, 11.7f, 10, 11.1f, 11.4f, 9.6f); break; case 2: L(5, 10.8f, 11, 10.8f); break; case 3: L(4.8f, 11.2f, 6.4f, 10, 8, 11.2f, 9.6f, 10, 11.2f, 11.2f); break; default: L(4.6f, 12, 6, 10.5f, 8, 9.9f, 10, 10.5f, 11.4f, 12); break; }
    }
    // the same place, the same width and the same five answers for everybody; FM's own words under the mouse
    private static void WayPill(Bx c, float x, float y, float w, float h, DayMan m, bool told)
    {
        if (!told) { c.Add(new Bx { X = x, Y = y, W = w, H = h, Fill = White, FillA = 0.05f, Round = h / 2 }); return; }
        int way = Way(m); uint ink = WayInk[way]; bool none = way == 2; c.Add(new Bx { X = x, Y = y, W = w, H = h, Fill = ink, FillA = none ? 0.1f : 0.24f, Edge = none ? null : ink, EdgeA = 0.7f, Round = h / 2, TipTitle = m.Shirt, Tip = new() { ("Reaction", m.Took) } });
        float d = h - 8, z = h > 26 ? 15 : 13.5f; c.Add(new Bx { X = x + 5, Y = y + 4, W = d, H = d, Sig = "way" + way, Draw = p => WayFace(p, way, d / 2) }); T(c, x + d + 8, y + h / 2 - z * 0.72f, w - d - 18, Ways[way], z, none ? 0xAEB8C2 : White, !none, 0);
    }

    // the dressing room, ours: a back wall in the club's colour, a side wall each way with the kit on its pegs, benches with towels and bottles, boots under them, a bag and balls on the floor
    private static void Dressing(IPen p, float w, float h, uint one, uint two, uint side, uint mid)
    {
        const float cx = 232, foot = 612, near = 742; const int n = 60; uint pale = Theme.Blend(0x56616B, one, 0.06), dim = 0x2B333B;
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
            float K(float x) => 1 - x / cx; float Seat(float x) => 556 + 62 * K(x); float Ground(float x) => foot + (near - foot) * K(x); float Rail(float x) => 352 - 12 * K(x);
            for (int i = 0; i < 16; i++) { float a = cx * i / 16, b = cx * (i + 1) / 16 + 0.6f; p.Area(M(a, 0, b, 0, b, Ground(b), a, Ground(a)), Theme.Blend(pale, dim, 0.15 + 0.6 * i / 16), 1); }
            for (int i = 1; i < 10; i++) { float y = foot * i / 10; p.Line(X(0), y + (y - 330) * 0.21f, X(cx), y, 0x000000, 0.18f, 1.3f); } for (int i = 0; i < 6; i++) p.Rect(right ? w - cx - i * 5 - 5 : cx + i * 5, 0, 5, foot, 0x000000, 0.2f * (6 - i) / 6);
            // pegs
            p.Area(M(0, Rail(0) - 9, cx, Rail(cx) - 6, cx, Rail(cx) + 5, 0, Rail(0) + 8), 0x9A7045, 1); p.Line(X(0), Rail(0) - 9, X(cx), Rail(cx) - 6, 0xC79A66, 0.9f, 1.6f);
            // kit, the far ones first
            foreach (var (x0, k) in new[] { (194f, 0.6f), (143f, 0.74f), (82f, 0.92f), (4f, 1.14f) })
            {
                float sw = 104 * k, sh = 128 * k, y0 = Rail(x0) + 14 * k; float[] S(params float[] q) { var o = new float[q.Length]; for (int i = 0; i < q.Length; i += 2) { o[i] = X(x0 + (q[i] - 0.5f) * sw); o[i + 1] = y0 + q[i + 1] * sh - (q[i] - 0.5f) * 5 * k; } return o; }
                p.Area(S(0.3f, 0.14f, 1.02f, 0.14f, 1.02f, 1.04f, 0.3f, 1.06f), 0x000000, 0.22f); p.Path(S(0.5f, 0, 0.5f, -0.06f, 0.44f, -0.1f), 0xD5DCE3, 0.9f, 1.8f);
                float[] torso = { 0.34f, 0, 0.42f, 0.06f, 0.58f, 0.06f, 0.66f, 0, 0.88f, 0.07f, 0.82f, 0.34f, 0.84f, 1, 0.5f, 1.03f, 0.16f, 1, 0.18f, 0.34f, 0.12f, 0.07f }; uint dark = Theme.Blend(one, 0x05080B, 0.32);
                p.Area(S(0.88f, 0.07f, 1.03f, 0.42f, 0.84f, 0.47f, 0.78f, 0.2f), dark, 1); p.Area(S(0.12f, 0.07f, -0.03f, 0.42f, 0.16f, 0.47f, 0.22f, 0.2f), dark, 1); p.Area(S(torso), Theme.Blend(one, 0x05080B, 0.12), 1);
                p.Area(S(1.0f, 0.36f, 1.03f, 0.42f, 0.84f, 0.47f, 0.825f, 0.41f), two, 1); p.Area(S(0, 0.36f, -0.03f, 0.42f, 0.16f, 0.47f, 0.175f, 0.41f), two, 1); p.Path(S(0.34f, 0, 0.42f, 0.06f, 0.58f, 0.06f, 0.66f, 0), two, 1, 3.2f * k);
                foreach (var (a, b, c, d) in new[] { (0.3f, 0.36f, 0.27f, 0.99f), (0.44f, 0.5f, 0.42f, 1f), (0.58f, 0.42f, 0.6f, 1f), (0.72f, 0.34f, 0.74f, 0.99f) }) { p.Path(S(a, b, c, d), 0x000000, 0.2f, 3 * k); p.Path(S(a + 0.035f, b, c + 0.035f, d), White, 0.12f, 1.6f * k); }
                var g = S(0.66f, 0.2f); p.Disc(g[0], g[1], 3.4f * k, two, 0.9f); p.Area(S(0.7f, 0.07f, 0.88f, 0.07f, 0.82f, 0.34f, 0.84f, 1, 0.7f, 1.02f), 0x000000, 0.14f);
            }
            // the bench: seat, front edge, legs, and boots on the floor under it
            const float deep = 52; foreach (float x in new[] { 30f, 128f, 206f }) { float kk = 0.6f + 0.5f * K(x), bx = x + deep * kk; p.Area(M(bx - 5 * kk, Seat(x) + 20 * kk, bx + 2 * kk, Seat(x) + 20 * kk, bx + 2 * kk, Ground(x) + 30 * kk, bx - 5 * kk, Ground(x) + 30 * kk), 0x171C21, 1); }
            p.Area(M(0, Seat(0), cx, Seat(cx), cx + 30, Seat(cx) + 12, 62, Seat(0) + 34, 0, Seat(0) + 60), 0xA87A4B, 1); p.Area(M(0, Seat(0) + 60, 62, Seat(0) + 34, cx + 30, Seat(cx) + 12, cx + 30, Seat(cx) + 20, 62, Seat(0) + 47, 0, Seat(0) + 73), 0x6E4C2B, 1); p.Line(X(0), Seat(0) + 22, X(cx + 14), Seat(cx) + 6, 0x6E4C2B, 0.8f, 1.5f); p.Line(X(62), Seat(0) + 34, X(cx + 30), Seat(cx) + 12, 0xD9AE79, 0.7f, 1.3f);
            foreach (var (x, k, c) in new[] { (236f, 0.6f, 0x9AA4ADu), (252f, 0.6f, 0x9AA4ADu), (150f, 0.85f, 0x3A4A5Eu), (172f, 0.82f, 0x3A4A5Eu), (70f, 1.1f, 0x8C3B32u), (100f, 1.08f, 0x8C3B32u) })
            { float y = foot + (near - foot) * Math.Max(0, 1 - (x - 20) / cx) + 6; p.Area(M(x - 3 * k, y + 3 * k, x + 31 * k, y + 3 * k, x + 28 * k, y + 7 * k, x, y + 7 * k), 0x000000, 0.4f); p.Area(M(x, y - 15 * k, x + 9 * k, y - 16 * k, x + 13 * k, y - 8 * k, x + 25 * k, y - 5 * k, x + 28 * k, y + 1 * k, x, y + 2 * k), c, 1); p.Area(M(x, y, x + 28 * k, y, x + 27 * k, y + 3.5f * k, x, y + 3.5f * k), 0x0B0F13, 1); p.Line(X(x + 11 * k), y - 12 * k, X(x + 19 * k), y - 6 * k, White, 0.8f, 1.4f * k); }
            // folded towels and drinks
            foreach (var (x, k, many) in new[] { (176f, 0.66f, 3), (40f, 1.05f, 4) }) for (int i = 0; i < many; i++) { float y = Seat(x) + 15 * k - i * 9 * k, tw = 50 * k; p.Area(M(x, y - 9 * k, x + tw, y - 11 * k, x + tw, y - 2 * k, x, y), i % 2 == 0 ? 0xB9C1C8u : 0xA5AEB6u, 1); p.Line(X(x), y, X(x + tw), y - 2 * k, 0x6B7680, 0.9f, 1.2f); p.Line(X(x), y - 4.5f * k, X(x + tw), y - 6.5f * k, 0x8D98A2, 0.5f, 0.8f); }
            foreach (var (x, k) in new[] { (112f, 0.9f), (129f, 0.86f), (146f, 0.82f) }) { float y = Seat(x) + 12 * k; p.Area(M(x, y - 32 * k, x + 13 * k, y - 32 * k, x + 13 * k, y, x, y), one, 1); p.Area(M(x + 9 * k, y - 32 * k, x + 13 * k, y - 32 * k, x + 13 * k, y, x + 9 * k, y), 0x000000, 0.25f); p.Area(M(x + 1.5f * k, y - 39 * k, x + 11.5f * k, y - 39 * k, x + 13 * k, y - 32 * k, x, y - 32 * k), 0x14191E, 1); p.Area(M(x + 4.5f * k, y - 44 * k, x + 8.5f * k, y - 44 * k, x + 8.5f * k, y - 39 * k, x + 4.5f * k, y - 39 * k), 0x14191E, 1); p.Area(M(x, y - 20 * k, x + 13 * k, y - 20 * k, x + 13 * k, y - 14 * k, x, y - 14 * k), two, 0.9f); }
        }
        // a bench along the back wall with balls in a net at one end, and the kit bag
        void Ball(float x, float y, float r) { p.Disc(x + 2, y + r * 0.9f, r * 0.9f, 0x000000, 0.28f); p.Disc(x, y, r, 0x8D969E, 1); p.Disc(x - r * 0.12f, y - r * 0.14f, r * 0.84f, 0xA9B2BA, 1); p.Disc(x - r * 0.24f, y - r * 0.28f, r * 0.58f, 0xC0C8CE, 1); float[] Pent(float a, float b, float q) => Enumerable.Range(0, 5).SelectMany(i => new[] { a + q * MathF.Sin(i * 1.2566f), b - q * MathF.Cos(i * 1.2566f) }).ToArray(); p.Area(Pent(x, y, r * 0.36f), 0x1B2127, 1); for (int i = 0; i < 5; i++) { float sx = MathF.Sin(i * 1.2566f), sy = -MathF.Cos(i * 1.2566f); p.Line(x + sx * r * 0.36f, y + sy * r * 0.36f, x + sx * r * 0.74f, y + sy * r * 0.74f, 0x1B2127, 0.8f, 1.2f); p.Disc(x + sx * r * 0.82f, y + sy * r * 0.82f, r * 0.16f, 0x1B2127, 1); } p.Ring(x, y, r, 0x000000, 0.35f, 1.2f); }
        Ball(w - 560, 668, 19); Ball(w - 520, 681, 20); Ball(w - 598, 684, 20);
        { float x = 352, y = 634; p.Area(new[] { x - 8, y + 66, x + 222, y + 66, x + 208, y + 76, x + 4, y + 76 }, 0x000000, 0.4f); p.Path(new[] { x + 62, y + 6, x + 70, y - 20, x + 142, y - 20, x + 150, y + 6 }, 0x0B0F13, 1, 6); p.Area(new[] { x + 10, y + 8, x + 24, y, x + 190, y, x + 204, y + 8, x + 212, y + 60, x + 204, y + 69, x + 8, y + 69, x, y + 60 }, 0x1B222A, 1); p.Area(new[] { x + 10, y + 8, x + 24, y, x + 190, y, x + 204, y + 8, x + 205, y + 15, x + 9, y + 15 }, 0x2C3640, 1); p.Area(new[] { x + 52, y, x + 66, y, x + 66, y + 69, x + 52, y + 69 }, one, 1); p.Area(new[] { x + 148, y, x + 162, y, x + 162, y + 69, x + 148, y + 69 }, one, 1); p.Line(x + 12, y + 15, x + 203, y + 15, 0x7B8792, 0.8f, 1.2f); p.Path(new[] { x + 66, y + 30, x + 148, y + 30 }, 0x0B0F13, 0.9f, 1.5f); }
        // ceiling light and the dark of the corners, so that what is to be read stands out
        for (int i = 0; i < 16; i++) p.Rect(0, i * 7, w, 7, White, 0.07f * (16 - i) / 16); p.Rect(0, 0, w, h, 0x05080B, 0.24f); for (int i = 0; i < 12; i++) p.Rect(0, h - (i + 1) * 14, w, 14, 0x05080B, 0.06f * (12 - i));
    }

    internal static Bx Room(DayFacts f, float w, float h, int shown = 99)
    {
        var page = new Bx { W = w, H = h, Fill = 0x0D1218 }; uint one = f.Us.H.One ?? Olr.Mute, two = f.Us.H.Two ?? White; var (side, mid) = StageRule.Wall(one); bool told = f.Us.Eleven.Concat(f.Us.Bench).Any(m => m.Took != ""); var seen = f.Us.Eleven.Concat(f.Us.Bench).Take(shown).ToHashSet(); int ng = f.Group;
        bool Heard(DayMan m) => f.Alone ? m.Picked : ng <= 0 || Spots.Line(m.Pos).Row is var r && (ng == 1 ? r is 0 or 1 or 2 : ng == 2 ? r is 3 or 4 : ng == 3 && r is 5 or 6);
        // the room: the wall in the club's colour with its badge, a bench along it, the floor, and the lamps over the lockers
        const float top = 12, high = 318;
        var wall = page.Add(new Bx { Key = "wall", W = w, H = h, Clip = true }); wall.Add(new Bx { W = w, H = h, Sig = "room", Draw = p => Dressing(p, w, h, one, two, side, mid) });
        float big = 470; wall.Add(new Bx { X = w / 2 - big / 2, Y = high - 30, W = big, H = big, Badge = f.Us.H.Team, Faint = 0.12f });

        // a locker for each of the eleven
        const float gap = 9; float cw = MathF.Floor((w - 2 * Side - 10 * gap) / 11); float left = R((w - 11 * cw - 10 * gap) / 2);
        for (int i = 0; i < f.Us.Eleven.Count && i < 11; i++)
        {
            var m = f.Us.Eleven[i]; bool on = Heard(m), keeper = Spots.Line(m.Pos).Row == 0; var c = page.Add(new Bx { Key = "m" + i, X = left + i * (cw + gap), Y = top, W = cw, H = high, Fill = 0x111920, Edge = on ? one : 0x2A3641, EdgeA = 1, Round = 7, Do = "pick:" + m.Row, Lit = f.Alone }); float iw = cw - 2; const float cab = 150;
            uint back = keeper ? 0x3E8F5A : one, fore = keeper ? 0x0D1A12 : two; var inside = c.Add(new Bx { X = 0, Y = 0, W = iw, H = cab, Clip = true });
            inside.Add(new Bx { W = iw, H = cab, Sig = "cab" + back, Draw = p => { p.Area(HomePlan.Crown(iw, cab, 6), Theme.Blend(0x0B1015, back, 0.34), 1); for (int k = 0; k < 14; k++) p.Rect(0, cab * k / 14, iw, cab / 14 + 0.5f, 0x05080B, 0.035f * k); p.Rect(0, 15, iw, 3, 0x05080B, 0.7f); p.Rect(0, 12, iw, 3, White, 0.16f); p.Path(new[] { 45f, 15, 45, 22, 41, 25 }, 0xD5DCE3, 0.9f, 2); } });
            inside.Add(new Bx { X = -12, Y = 20, W = 114, H = 114, Shirt = new Kit { Back = back, Fore = fore } }); T(inside, -12, 54, 96, m.No.ToString(Inv), 30, fore, true, 0);
            inside.Add(new Bx { X = iw - 112, Y = cab - 112, W = 112, H = 112, Face = m.P, Cut = true }); if (m.Captain) { inside.Add(new Bx { X = iw - 26, Y = 24, W = 20, H = 20, Fill = Olr.Gold, Round = 3 }); T(inside, iw - 26, 24.5f, 20, "C", 13, 0x15181B, true, 0); }
            c.Add(new Bx { Y = cab, W = iw, H = 3, Fill = on ? one : 0x2A3641 });
            float y = cab + 12; Spot(c, 9, y + 11, 62, m.Pos); Icon(c, 77, y + 11, m.P); HomePlan.Big(c, 97, y - 3, iw - 103, m.Shirt, HomePlan.Name(new Named { Name = m.Shirt }, iw - 105, 19).Size);
            float ym = y + 43; Lately(c, 12, ym, m.Last); if (m.Rating > 0) Rating(c, iw - 9, ym, m.Rating, null); uint mood = m.Mood >= 60 ? Good : m.Mood >= 30 ? Scale.Attributes.At(5) : m.Mood >= 0 ? Olr.Gold : Badly; c.Add(new Bx { X = 12, Y = y + 66, W = 8, H = 8, Fill = mood, Round = 4 }); T(c, 26, y + 60, iw - 30, DayRule.Mood(m.Mood), 13, Soft);
            if (m.Standing != "") T(c, 12, y + 78, iw - 20, m.Standing, 12.5f, Grey); WayPill(c, 8, high - 40, iw - 16, 30, m, told && seen.Contains(m));
            if (!on) c.Add(new Bx { W = iw, H = high - 2, Fill = 0x0A0F14, FillA = 0.5f, Round = 6 });
        }

        // two boards on the wall: how you line up, and how both have done lately
        const float bw0 = 372, bh0 = 228; float by = top + high + 16, mx = (w - 1000) / 2 - 14 - bw0 / 2; Bx Board(string key, float x, string head, string aside) { var b = page.Add(new Bx { Key = key, X = R(x - bw0 / 2), Y = by, W = bw0, H = bh0, Fill = 0x0F161D, FillA = 0.94f, Edge = 0x6B7680, Round = 5 }); HomePlan.Big(b, 16, 8, 140, head, 18); T(b, 150, 10, bw0 - 168, aside, 13.5f, Soft, false, 1); Hr(b, 0, 40, bw0 - 2); return b; }
        var how = Board("shape", mx, "Formation", f.Us.Shape); { float fx = 14, fy = 50, fw = bw0 - 30, fh = bh0 - 64; var g = how.Add(new Bx { X = fx, Y = fy, W = fw, H = fh, Sig = "board", Draw = p => { const uint c = 0xAEBBC6; const float a = 0.35f; void Q(float x, float y, float ww, float hh) => p.Path(new[] { x, y, x + ww, y, x + ww, y + hh, x, y + hh }, c, a, 1.3f, true); Q(1, 1, fw - 2, fh - 2); p.Line(fw / 2, 1, fw / 2, fh - 1, c, a, 1.3f); p.Ring(fw / 2, fh / 2, 30, c, a, 1.3f); Q(1, fh * 0.24f, 66, fh * 0.52f); Q(fw - 67, fh * 0.24f, 66, fh * 0.52f); } });
            var at = Spots.Place(f.Us.Eleven.Select(m => m.Pos).ToList()); for (int i = 0; i < at.Length; i++) { var m = f.Us.Eleven[i]; float px = (1 - at[i].Y) * fw * 0.96f - 2, py = at[i].X * fh, d = 22; g.Add(new Bx { X = R(px - d / 2), Y = R(Math.Clamp(py, 15, fh - 15) - d / 2), W = d, H = d, Fill = Heard(m) ? one : 0x3B4651u, Round = d / 2 }); T(g, R(px - d / 2), R(Math.Clamp(py, 15, fh - 15) - 8.7f), d, m.No.ToString(Inv), 12.5f, Heard(m) ? two : Soft, true, 0); } }
        var late = Board("late", w - mx, "Form", "Last five"); float ry = 50; foreach (var (team, l) in new[] { (f.Us.H.Team, f.Us.H.Form), (f.Them.H.Team, f.Them.H.Form), (new Named { Name = "Against each other" }, f.Meetings.Take(5).Select(m => m.Result).ToList()) })
        { if (team.Ref != null) late.Add(new Bx { X = 16, Y = ry + 6, W = 28, H = 28, Badge = team }); T(late, team.Ref != null ? 52 : 16, ry + 10, 160, team.Name, 15, Ink); for (int i = 0; i < l.Count && i < 5; i++) { int q = l[i]; float x = bw0 - 16 - (5 - i) * 29; late.Add(new Bx { X = x, Y = ry + 8, W = 25, H = 25, Fill = q > 0 ? 0x2F8F57u : q < 0 ? 0xB5453Fu : 0x55616Cu, Round = 5 }); T(late, x, ry + 10.3f, 25, q > 0 ? "W" : q < 0 ? "L" : "D", 15, White, true, 0); } ry += 42; if (team.Ref != null) Hr(late, 16, ry - 2, bw0 - 34); }
        T(late, 16, ry + 3, bw0 - 34, f.Them.Scorer != "" ? "Their top scorer: " + f.Them.Scorer : "", 13.5f, Soft); T(late, 16, ry + 22, bw0 - 34, f.Us.H.Place != "" ? $"{f.Us.H.Team.Brief} {f.Us.H.Place.Split(',')[0]}, {f.Them.H.Team.Brief} {f.Them.H.Place.Split(',')[0]}" : "", 13.5f, Soft);

        // the talk
        float tw = 1000, tx = R((w - tw) / 2), ty = top + high + 14; var t = page.Add(new Bx { Key = "talk", X = tx, Y = ty, W = tw, H = 358, Fill = 0x0C1117, FillA = 0.82f, Round = 8 }); int players = f.Us.Eleven.Concat(f.Us.Bench).Count(Heard);
        t.Add(new Bx { X = 16, Y = 10, W = 40, H = 40, Badge = f.Us.H.Team }); HomePlan.Big(t, 68, 8, 300, f.Score != "" ? f.Stage + ", " + f.Score : "Before the match", 21); T(t, 68, 33, 300, $"{players} players listening", 13, Soft); float act = Press(t, tw - 290, 15, "Match facts", "facts", false, 30, 116); Press(t, act, 15, f.MoreName, "menu:more", false, 30, 146);
        float gx = 16, gy = 62, gw = (tw - 32) / f.Groups.Length; var bar = t.Add(new Bx { X = gx, Y = gy, W = tw - 32, H = 34, Fill = Olr.Tile, Edge = Rim, Round = 6 }); for (int i = 0; i < f.Groups.Length; i++) { bool on = i == ng; var b = bar.Add(new Bx { X = i * gw, W = gw, H = 32, Fill = on ? Theme.Blend(0x0C1117, one, 0.75) : 0u, FillA = on ? 1 : 0, Round = 5, Do = "grp:" + i, Lit = !on }); T(b, 0, 5.5f, gw, f.Groups[i], 14.5f, on ? White : Olr.Soft, on, 0); if (i > 0) bar.Add(new Bx { X = i * gw, W = 1, H = 32, Fill = Rim }); }
        float ly = gy + 46; int lines = f.Says.Count; float lh = Math.Min(40, (358 - ly - 8) / Math.Max(1, lines) - 5); uint sel = Theme.Blend(0x0C1117, one, 0.5);
        for (int i = 0; i < lines; i++)
        {
            var s = f.Says[i]; bool said = f.Said == s.Text, past = f.Said != "" && !said; var b = t.Add(new Bx { X = 16, Y = ly + i * (lh + 5), W = tw - 32, H = lh, Fill = said ? sel : Olr.Bar, FillA = past ? 0.35f : 1, Edge = said ? one : past ? 0x232D36 : Rim, Round = 5, Do = past || said ? null : "say:" + s.Path, Lit = !past && !said }); T(b, 14, lh / 2 - 11.5f, tw - 220, s.Text, 15, said ? White : past ? 0x66727D : Ink, said);
            if (said) b.Add(new Bx { X = tw - 66, Y = lh / 2 - 9, W = 18, H = 16, Sig = "tick", Draw = p => p.Path(new[] { 2f, 8.5f, 7f, 13.5f, 16f, 3f }, White, 1, 2.2f) }); else if (s.Best && f.Said == "") { b.Add(new Bx { X = tw - 32 - 156, Y = lh / 2 - 12, W = 142, H = 22, Fill = Olr.Action, Round = 11 }); T(b, tw - 32 - 156, lh / 2 - 10, 142, "Assistant’s choice", 13, White, true, 0); }
        }

        // how all took it: the five always in the same order and places
        var all = f.Us.Eleven.Concat(f.Us.Bench).ToList(); float sy = h - 176, sw = 1000; const float subH = 128;
        var sum = page.Add(new Bx { Key = "sum", X = R((w - sw) / 2), Y = sy - 4, W = sw, H = 34, Fill = 0x0C1117, FillA = 0.92f, Edge = 0x2A3641, Round = 17 }); for (int i = 0; i < 5; i++) { int way = i, n = told ? all.Count(m => seen.Contains(m) && Way(m) == way) : 0; float x = i * sw / 5; var b = sum.Add(new Bx { X = x, W = sw / 5, H = 32, Faint = n > 0 ? 1 : 0.35f }); float need = Room(Ways[i], 14) + 20 + 8 + 22 + (n > 9 ? 6 : 0), bx = (sw / 5 - need) / 2; b.Add(new Bx { X = bx, Y = 7, W = 18, H = 18, Sig = "sum" + way, Draw = p => WayFace(p, way, 9) }); HomePlan.Big(b, bx + 25, 3, 26, n.ToString(Inv), 18); T(b, bx + 47 + (n > 9 ? 6 : 0), 5.8f, 130, Ways[i], 14, n > 0 ? White : Grey); if (i > 0) sum.Add(new Bx { X = x, Y = 7, W = 1, H = 18, Fill = 0x2A3641 }); }
        // the bench
        int c2 = f.Us.Bench.Count; float bw = Math.Min(200, MathF.Floor((w - 2 * Side - (c2 - 1) * 7) / Math.Max(1, c2))), bl = R((w - c2 * bw - (c2 - 1) * 7) / 2);
        for (int i = 0; i < c2; i++)
        {
            var m = f.Us.Bench[i]; bool on = Heard(m) || ng <= 0 && !f.Alone; var c = page.Add(new Bx { Key = "s" + i, X = bl + i * (bw + 7), Y = h - subH - 8, W = bw, H = subH, Fill = 0x111920, Edge = 0x2A3641, Round = 7 }); float iw = bw - 2;
            c.Add(new Bx { X = 6, Y = 6, W = 72, H = 72, Clip = true }).Add(new Bx { W = 72, H = 72, Face = m.P, Cut = true }); c.Add(new Bx { X = 0, Y = 78, W = iw, H = 1, Fill = 0x2A3641 }); HomePlan.Big(c, 84, 7, iw - 88, m.Shirt, HomePlan.Name(new Named { Name = m.Shirt }, iw - 90, 17).Size); ReportPlan.Fit(c, 84, 31, (iw - 90) * 0.86f, Room(m.Plays, 10.5f) > (iw - 90) * 0.86f && m.Plays.LastIndexOf(", ", StringComparison.Ordinal) is > 0 and var cut ? m.Plays[..cut] : m.Plays, 12, Soft); Icon(c, 82, 64, m.P); if (m.Hurt) T(c, 102, 55, iw - 104, "Injured", 12.5f, Badly); else if (m.Rating > 0) Rating(c, iw - 8, 64, m.Rating, null, 38);
            WayPill(c, 7, subH - 41, iw - 14, 28, m, told && seen.Contains(m)); if (!on) c.Add(new Bx { W = iw, H = subH - 2, Fill = 0x0A0F14, FillA = 0.5f, Round = 6 });
        }
        return page;
    }

    internal static IEnumerable<(string, Bx)> Rooms()
    {
        var f = MatchDays.Roda(); f.Away.H.One = 0xE9C31B; yield return ("room-before", Room(f, 2258, 883));
        f = MatchDays.Roda(); f.Said = f.Says[0].Text; var men = f.Us.Eleven.Concat(f.Us.Bench).ToList(); string[] how = { "Seemed motivated", "Seemed pleased", "Appeared inspired", "Looked happy", "Looked happy", "Looked nervous", "Seemed pleased", "No reaction noted", "Appeared more confident and happier", "Looked happy", "Appeared more confident and happier" }; int[] lv = { 6, 6, 7, 6, 6, 2, 6, 4, 7, 6, 7 };
        for (int i = 0; i < men.Count; i++) { men[i].Took = i < how.Length ? how[i] : i % 3 == 0 ? "Seemed pleased" : i == 16 ? "Looked frustrated and demotivated" : "No reaction noted"; men[i].TookLevel = i < lv.Length ? lv[i] : i % 3 == 0 ? 6 : i == 16 ? 1 : 4; } yield return ("room-after", Room(f, 2258, 883)); if (Environment.GetEnvironmentVariable("ROOM_CLIP") == "1") for (int i = 0; i < men.Count; i++) yield return ("room-c" + i.ToString("00"), Room(f, 2258, 883, i));
    }
}
