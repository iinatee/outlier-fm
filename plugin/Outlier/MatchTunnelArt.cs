using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;
namespace Outlier;

// The players' tunnel as a picture, for the interview before and after the match: its greys are concrete and rubber, not the page's (MatchGridTunnel.cs lays the page over it)
internal static partial class MatchGrid
{
    // Seen from inside towards the pitch. Everything runs to one point; at depth s (1: the mouth, more: nearer) the tunnel is a frame round it
    // cx, cy: that point; a, up, down: how far the mouth reaches from it
    private static void Tunnel(IPen p, float w, float h, float cx, float cy, float a, float up, float down, uint one, uint two, uint side, uint mid, bool late)
    {
        float L(float s) => cx - a * s; float Rt(float s) => cx + a * s; float T0(float s) => cy - up * s; float B(float s) => cy + down * s; float most = Math.Max(cx / a, Math.Max(cy / up, (h - cy) / down)) * 1.02f;
        // walls, ceiling and floor in frames from near to far: lit from the mouth
        const int n = 96; float At(int i) => MathF.Pow(most, 1 - i / (float)n); uint deep = 0x0B0F14, conc = Theme.Blend(0x3A434C, one, 0.08), dado = Theme.Blend(0x10151B, one, 0.05);
        for (int i = 0; i < n; i++)
        {
            float s = At(i), t = At(i + 1) * 0.999f; double lit = 0.08 + 0.92 * Math.Pow(i / (double)(n - 1), 1.9); uint wall = Theme.Blend(deep, Theme.Blend(mid, one, 0.06), 0.26 + 0.74 * lit), low = Theme.Blend(deep, dado, 0.5 + 0.5 * lit), top = Theme.Blend(deep, conc, 0.25 + 0.6 * lit), floor = Theme.Blend(0x0D1116, 0x46505A, 0.12 + 0.75 * lit);
            p.Area(new[] { L(s), T0(s), Rt(s), T0(s), Rt(t), T0(t), L(t), T0(t) }, top, 1); p.Area(new[] { L(s), B(s), Rt(s), B(s), Rt(t), B(t), L(t), B(t) }, floor, 1);
            foreach (bool r in new[] { false, true }) { float X(float q) => r ? Rt(q) : L(q); float M(float q, float v) => cy + v * q; float line = down * 0.34f; p.Area(new[] { X(s), T0(s), X(t), T0(t), X(t), M(t, line), X(s), M(s, line) }, wall, 1); p.Area(new[] { X(s), M(s, line), X(t), M(t, line), X(t), B(t), X(s), B(s) }, low, 1); }
        }
        // the floor: seams, a runner in the club's colour down the middle, and the daylight on it
        for (float k = -0.9f; k < 1; k += 0.3f) p.Line(cx + a * k, B(1), cx + a * k * most, B(most), 0x000000, 0.25f, 1.2f);
        p.Area(new[] { cx - a * 0.44f, B(1), cx + a * 0.44f, B(1), cx + a * 0.44f * most, B(most), cx - a * 0.44f * most, B(most) }, one, 0.08f); foreach (float k in new[] { -0.44f, 0.44f }) p.Line(cx + a * k, B(1), cx + a * k * most, B(most), one, 0.35f, 1.6f);
        for (int i = 0; i < 14; i++) { float e = 1 + i * 0.22f; p.Area(new[] { cx - a * 0.92f, B(1), cx + a * 0.92f, B(1), cx + a * 0.92f * e, B(e), cx - a * 0.92f * e, B(e) }, 0xF3F6EE, 0.022f); }
        // the walls: a rail in the club's other colour, and pillars with their shadow
        foreach (bool r in new[] { false, true })
        {
            float X(float q) => r ? Rt(q) : L(q); float v = down * 0.34f; p.Area(new[] { X(1), cy + v, X(most), cy + v * most, X(most), cy + (v + 3.2f) * most, X(1), cy + v + 3.2f }, one, 0.5f);
            foreach (float s in new[] { 1.34f, 1.82f, 2.48f, 3.38f, 4.6f }) { float t = s * 1.045f, g = s * 1.11f; p.Area(new[] { X(s), T0(s), X(t), T0(t), X(t), B(t), X(s), B(s) }, Theme.Blend(0x161B21, one, 0.07), 1); p.Area(new[] { X(t), T0(t), X(g), T0(g), X(g), B(g), X(t), B(t) }, 0x000000, 0.24f); p.Line(X(s), T0(s), X(s), B(s), White, 0.2f, 1.2f); }
        }
        // the ceiling: beams, and lights in two rows
        foreach (float s in new[] { 1.34f, 1.82f, 2.48f, 3.38f }) { float t = s * 1.045f; p.Area(new[] { L(s), T0(s), Rt(s), T0(s), Rt(t), T0(t), L(t), T0(t) }, Theme.Blend(0x161B21, one, 0.07), 1); }
        foreach (float s in new[] { 1.08f, 1.46f, 1.98f }) { float t = s * 1.17f; foreach (float k in new[] { -0.5f, 0.5f }) { float[] Q(float g) => new[] { cx + a * (k - 0.13f - g) * s, T0(s) + g * 10, cx + a * (k + 0.13f + g) * s, T0(s) + g * 10, cx + a * (k + 0.13f + g) * t, T0(t) - g * 10, cx + a * (k - 0.13f - g) * t, T0(t) - g * 10 }; p.Area(Q(0.06f), 0xFFF6DC, 0.16f); p.Area(Q(0), 0xFFF9E8, 0.95f); } }

        // what is outside: sky, a stand full of people, its roof and lights, boards, the pitch
        float x0 = L(1), y0 = T0(1), mw = 2 * a, mh = up + down, far = y0 + mh * 0.66f, roof = y0 + mh * 0.2f; uint skyTop = late ? 0x16213Bu : 0x4E7FA8u, skyLow = late ? 0x44506Fu : 0xB7CFDCu;
        for (int i = 0; i < 20; i++) p.Rect(x0, y0 + (far - y0) * i / 20, mw, (far - y0) / 20 + 0.6f, Theme.Blend(skyTop, skyLow, i / 19.0), 1);
        p.Area(new[] { x0, roof + 6, x0 + mw, roof + 6, x0 + mw, far, x0, far }, Theme.Blend(0x1C242D, one, 0.1), 1);
        // the people by colour, in four strengths each: every change of colour is a shape of its own for FM, and one by one they would be over 2,000
        var rnd = new Random(7); float rows = 16; var crowd = new Dictionary<(uint, int), List<(float, float)>>(); for (int j = 0; j < rows; j++) { float y = roof + 15 + (far - 12 - roof - 15) * j / (rows - 1); for (float x = x0 + 3 + (j % 2) * 2.5f; x < x0 + mw - 2; x += 4.1f) { double q = rnd.NextDouble(); if (q < 0.08) continue; uint c = q < 0.55 ? one : q < 0.72 ? two : q < 0.86 ? 0x9AA4ADu : 0x3B444Du; float px = x + (float)rnd.NextDouble() * 1.4f; var key = (c, (int)(rnd.NextDouble() * 4)); if (!crowd.TryGetValue(key, out var of)) crowd[key] = of = new(); of.Add((px, y)); } }
        foreach (var ((c, k), of) in crowd) foreach (var (x, y) in of) p.Rect(x, y, 2.3f, 3, c, 0.265f + 0.09f * k);
        for (int i = 1; i < 6; i++) p.Rect(x0 + mw * i / 6 - 1.5f, roof + 8, 3, far - roof - 20, 0x11161C, 0.55f); p.Rect(x0, roof + 15 + (far - 27 - roof) * 0.5f, mw, 4, 0x11161C, 0.8f);
        p.Area(new[] { x0, roof - 5, cx, roof - 12, x0 + mw, roof - 5, x0 + mw, roof + 8, x0, roof + 8 }, 0x141A21, 1); p.Path(new[] { x0, roof - 5, cx, roof - 12, x0 + mw, roof - 5 }, 0xC9D2DC, 0.5f, 1.3f);
        foreach (float k in new[] { 0.14f, 0.38f, 0.62f, 0.86f }) { float x = x0 + mw * k; for (int i = 5; i > 0; i--) p.Disc(x, roof + 3, i * (late ? 6f : 4f), 0xFFF7DF, late ? 0.1f : 0.06f); for (int i = -2; i <= 2; i++) p.Disc(x + i * 5, roof + 3, 1.9f, 0xFFFDF2, 1); }
        p.Rect(x0, far - 9, mw, 9, one, 0.95f); for (float x = x0 + 14; x < x0 + mw - 30; x += 62) p.Rect(x, far - 6.2f, 34, 3.4f, two, 0.75f);
        for (int i = 0; i < 9; i++) { float u = i / 9f, v = (i + 1) / 9f; u = u * u; v = v * v; p.Rect(x0, far + (B(1) - far) * u, mw, (B(1) - far) * (v - u) + 0.6f, i % 2 == 0 ? 0x3B7D49u : 0x34713Fu, 1); }
        p.Rect(x0, far + (B(1) - far) * 0.72f, mw, 2, White, 0.85f); p.Line(cx, far, cx, far + (B(1) - far) * 0.72f, White, 0.6f, 1.4f); p.Path(Enumerable.Range(0, 21).SelectMany(i => new[] { cx + a * 0.3f * MathF.Cos(MathF.PI * i / 20), far + (B(1) - far) * (0.72f - 0.52f * MathF.Sin(MathF.PI * i / 20)) }).ToArray(), White, 0.6f, 1.3f);
        for (int i = 0; i < 10; i++) p.Rect(x0, y0 + mh * i / 10, mw, mh / 10 + 0.5f, late ? 0xC5D3EAu : 0xFFF9E6u, 0.05f + 0.1f * MathF.Sin(MathF.PI * (i + 0.5f) / 10));
        // the mouth's frame, and its light in the air
        p.Path(new[] { x0, B(1), x0, y0, x0 + mw, y0, x0 + mw, B(1) }, 0x0F141A, 1, 7); p.Path(new[] { x0 + 4, B(1), x0 + 4, y0 + 4, x0 + mw - 4, y0 + 4, x0 + mw - 4, B(1) }, White, 0.25f, 1.2f);
        for (int i = 1; i < 30; i++) { float e = i * 5; p.Path(new[] { x0 - e, B(1) + e * 0.5f, x0 - e, y0 - e * 0.6f, x0 + mw + e, y0 - e * 0.6f, x0 + mw + e, B(1) + e * 0.5f }, late ? 0xDDE6F5u : 0xFFF6DEu, 0.045f * (30 - i) / 30, 5.5f); }

        // a television camera on its stand at one side, a lamp at the other
        {
            float s = 2.05f, x = cx - a * s * 0.8f, y = B(s), k = a / 250 * 0.86f; p.Area(new[] { x - 46 * k, y, x + 50 * k, y, x + 40 * k, y + 8 * k, x - 36 * k, y + 8 * k }, 0x000000, 0.3f); foreach (float d in new[] { -40f, 6f, 44f }) p.Line(x, y - 118 * k, x + d * k, y + 3 * k, 0x0A0D11, 1, 5 * k); p.Line(x - 20 * k, y - 50 * k, x + 22 * k, y - 50 * k, 0x0A0D11, 1, 2.5f * k); p.Area(new[] { x - 12 * k, y - 128 * k, x + 12 * k, y - 128 * k, x + 9 * k, y - 112 * k, x - 9 * k, y - 112 * k }, 0x12171D, 1);
            p.Area(new[] { x - 48 * k, y - 172 * k, x + 24 * k, y - 172 * k, x + 24 * k, y - 128 * k, x - 48 * k, y - 128 * k }, 0x12171C, 1); p.Area(new[] { x - 48 * k, y - 172 * k, x + 24 * k, y - 172 * k, x + 24 * k, y - 169 * k, x - 48 * k, y - 169 * k }, 0x3A4650, 1); p.Area(new[] { x + 24 * k, y - 163 * k, x + 50 * k, y - 168 * k, x + 50 * k, y - 133 * k, x + 24 * k, y - 138 * k }, 0x0C1014, 1); p.Area(new[] { x + 50 * k, y - 170 * k, x + 58 * k, y - 173 * k, x + 58 * k, y - 128 * k, x + 50 * k, y - 131 * k }, 0x1A2027, 1); p.Path(new[] { x - 34 * k, y - 172 * k, x - 30 * k, y - 184 * k, x + 8 * k, y - 184 * k, x + 12 * k, y - 172 * k }, 0x0C1014, 1, 4 * k); p.Area(new[] { x - 62 * k, y - 164 * k, x - 48 * k, y - 161 * k, x - 48 * k, y - 145 * k, x - 62 * k, y - 142 * k }, 0x0C1014, 1); p.Disc(x - 38 * k, y - 155 * k, 2.6f * k, Olr.Bad, 1); p.Rect(x - 28 * k, y - 152 * k, 38 * k, 10 * k, one, 0.35f);
        }
        {
            float s = 2.05f, x = cx + a * s * 0.82f, y = B(s), k = a / 250 * 0.86f; foreach (float d in new[] { -34f, 2f, 36f }) p.Line(x, y - 40 * k, x + d * k, y + 2 * k, 0x0A0D11, 1, 3.5f * k); p.Line(x, y - 160 * k, x, y - 36 * k, 0x0A0D11, 1, 4 * k); for (int i = 22; i > 0; i--) p.Disc(x - 8 * k, y - 187 * k, (28 + i * 5) * k, 0xFFF6DE, 0.007f); p.Area(new[] { x - 36 * k, y - 222 * k, x + 20 * k, y - 232 * k, x + 20 * k, y - 142 * k, x - 36 * k, y - 152 * k }, 0x10151A, 1); p.Area(new[] { x - 32 * k, y - 218 * k, x + 15 * k, y - 226 * k, x + 15 * k, y - 148 * k, x - 32 * k, y - 156 * k }, 0xFFF8E6, 0.92f); p.Line(x - 9 * k, y - 222 * k, x - 9 * k, y - 152 * k, 0x10151A, 0.35f, 1.5f * k); p.Line(x - 32 * k, y - 187 * k, x + 15 * k, y - 187 * k, 0x10151A, 0.35f, 1.5f * k);
        }
        // the dark round what is to be read
        for (int i = 0; i < 16; i++) p.Rect(0, h * (0.36f + 0.04f * i), w, h * 0.04f + 0.6f, 0x05080B, 0.05f + 0.03f * i);
    }
}
