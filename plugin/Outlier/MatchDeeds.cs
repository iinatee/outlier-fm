using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

// What a man did in the match as small drawings, as football sites have them (owner 29 Dec 2026 04:32: "Goals/assists could be more prevalent along the bottom. Little icons
// would be good, like you'd find in football site displays"; 04:33 "You could apply the same to the formation graphs when expanded."), and the changes and stoppages left as
// bars (04:35 "I need to see how many breaks in play I'm allowed, too. Put nice bars in."). All drawn by us
internal static partial class MatchGrid
{
    // One ball for each goal, one boot for each assist (04:53, on a first drawing of 17 units: "More detailed/recognisable icons"): the ball with its dark panels and seams within a
    // white rim, the boot with laces, heel, sole and studs, each within a dark outline of its own, so that it stands out on the panel, on grass and on a face
    internal static Bx BallIcon(float d) => new() { W = d, H = d, Sig = "goal", Draw = p => Football(p, 0, 0, d) };
    internal static Bx BootIcon(float d) { float w = BootW(d), h = w * 78 / 106; return new Bx { W = w, H = h, Sig = "assist", Draw = p => Boot(p, w / 106) }; }
    private static float BootW(float d) => R(d * 1.22f);
    private const uint Lines_ = Olr.Deep, Sole = 0x8FB8EA;
    internal static void Football(IPen p, float x, float y, float d)
    {
        float m = x + d / 2, my = y + d / 2, k = d / 100; (float X, float Y) At(float r, double a) => (m + r * k * (float)Math.Cos(a), my + r * k * (float)Math.Sin(a)); float[] Of(params (float X, float Y)[] l) => l.SelectMany(q => new[] { q.X, q.Y }).ToArray();
        p.Disc(m, my, d / 2, Lines_, 1); p.Disc(m, my, 47 * k, White, 1); double Turn(double deg) => deg * Math.PI / 180; p.Area(Of(Enumerable.Range(0, 5).Select(i => At(17, Turn(72 * i - 90))).ToArray()), Lines_, 1);
        for (int i = 0; i < 5; i++)
        {
            double a = Turn(72 * i - 90), w = Turn(20), v = Turn(15); p.Path(Of(At(16, a), At(32, a)), Lines_, 1, 5 * k); p.Area(Of(At(30, a), At(35.5f, a + w), At(43, a + v), At(43.5f, a), At(43, a - v), At(35.5f, a - w)), Lines_, 1);
            p.Path(Of(At(35.5f, a + w), At(34, a + Turn(36)), At(35.5f, a + Turn(72) - w)), Lines_, 1, 3.6f * k);
        }
    }
    // in a field of 106 by 78
    private static readonly float[] Upper = Curved(9, 10, new[] { 15f, 25, 30, 25, 38, 7,  41, 7, 45, 8, 48, 8,  53, 21, 64, 29, 78, 33,  92, 37, 98, 44, 98, 54,  70, 54, 36, 54, 6, 54,  2, 42, 9, 28, 9, 10 }), Heel = Curved(8, 38, new[] { 18f, 38, 24, 44, 25, 53 }), SoleOf = Curved(4, 54, new[] { 35f, 54, 67, 54, 98, 54,  98, 60, 95, 62, 90, 62,  63, 62, 37, 62, 10, 62,  6, 62, 4, 59, 4, 54 });
    private static readonly float[] Studs = { 9, 25, 56, 70, 84 };
    private static float[] Curved(float x, float y, float[] c)
    {
        var o = new List<float> { x, y }; for (int i = 0; i < c.Length; i += 6) { for (int n = 1; n <= 8; n++) { float t = n / 8f, u = 1 - t; o.Add(u * u * u * x + 3 * u * u * t * c[i] + 3 * u * t * t * c[i + 2] + t * t * t * c[i + 4]); o.Add(u * u * u * y + 3 * u * u * t * c[i + 1] + 3 * u * t * t * c[i + 3] + t * t * t * c[i + 5]); } (x, y) = (c[i + 4], c[i + 5]); } return o.ToArray();
    }
    private static void Boot(IPen p, float k)
    {
        float[] At(params float[] v) { var o = new float[v.Length]; for (int i = 0; i < v.Length; i++) o[i] = (v[i] + (i % 2 == 0 ? 3 : 0)) * k; return o; } float[] Stud(float x) => At(x, 61, x + 10, 61, x + 8, 72, x + 2, 72);
        p.Path(At(Upper), Lines_, 1, 10 * k, true); p.Path(At(SoleOf), Lines_, 1, 10 * k, true); foreach (float x in Studs) p.Path(Stud(x), Lines_, 1, 8 * k, true);
        p.Area(At(Upper), White, 1); p.Area(At(SoleOf), Sole, 1); foreach (float x in Studs) p.Area(Stud(x), Sole, 1);
        foreach (var (x, y) in new[] { (41f, 21f), (48, 29), (57, 36) }) p.Path(At(x, y, x + 12, y - 8), Lines_, 1, 4.6f * k); p.Path(At(Heel), Lines_, 1, 3.6f * k);
    }
    // came: up and green, else down and red
    internal static Bx SwapIcon(bool came, float d)
    {
        float k = d / 14; return new Bx { W = d, H = d, Sig = "swap" + came, Draw = p => { p.Disc(d / 2, d / 2, d / 2, came ? 0x1E8A55u : 0xB5443Bu, 1); float a = came ? 1 : -1, m = d / 2; p.Line(m, m + 3.4f * k * a, m, m - 3 * k * a, White, 1, 1.6f * k); p.Path(new[] { m - 2.8f * k, m - 0.4f * k * a, m, m - 3.4f * k * a, m + 2.8f * k, m - 0.4f * k * a }, White, 1, 1.6f * k); } };
    }
    // The drawings in one line within the room: each goal and assist its own, else one of a kind with its number behind it; none where not even that has room
    internal static List<Bx> Deeds(NowMan m, float d, float room)
    {
        const float gap = 2; var l = new List<Bx>(); int n = m.Goals + m.Assists; if (n <= 0) return l; float bw = BootW(d); bool each = m.Goals * (d + gap) + m.Assists * (bw + gap) - gap + (m.Goals > 0 && m.Assists > 0 ? 3 : 0) <= room; float x = 0;
        foreach (var (count, ball) in new[] { (m.Goals, true), (m.Assists, false) })
        {
            if (count <= 0) continue; if (x > 0) x += 3; Bx One() => ball ? BallIcon(d) : BootIcon(d);
            for (int i = 0; i < (each ? count : 1); i++) { var b = One(); b.X = x; b.Y = (d - b.H) / 2; l.Add(b); x += b.W + gap; }
            if (!each && count > 1) { string s = count.ToString(Inv); float w = Wide(s, 12.5f, true) + 1; l.Add(new Bx { X = x, Y = d / 2 - 9, W = w, H = 18, Text = s, Size = 12.5f, Ink = White, Bold = true }); x += w + gap; }
        }
        return x - gap <= room + 0.5f ? l : new();
    }
    internal static float Long(List<Bx> l) => l.Count == 0 ? 0 : l.Max(b => b.X + b.W);
    // what is said of him without his goals and assists, where the drawings stand beside it
    internal static string Rest(string why) { var l = why.Split(", ").Where(q => !System.Text.RegularExpressions.Regex.IsMatch(q, @"^(\d+ )?(goals?|assists?)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase)).ToList(); string s = string.Join(", ", l); return s == "" ? "" : char.ToUpperInvariant(s[0]) + s[1..]; }
    internal static string Did(NowMan m)
    {
        var l = new List<string>(); if (m.Goals > 0) l.Add(m.Goals > 1 ? m.Goals + " goals" : "Goal"); if (m.Assists > 0) l.Add(m.Assists > 1 ? m.Assists + " assists" : "Assist"); return string.Join(", ", l);
    }

    // So many are left of so many: a segment for each, the used ones faded. of: FM's own number, more in extra time; not known: only the figure
    internal static void Allowed(Bx p, float x, float y, float w, string what, int left, int of)
    {
        if (left < 0) return; const float gap = 3; T(p, x, y, w - 14, what, 11.5f, Soft); T(p, x + w - 20, y - 1, 20, left.ToString(Inv), 13, White, true, 1); if (of <= 0) return; of = Math.Max(of, left); float s = (w - gap * (of - 1)) / of;
        for (int i = 0; i < of; i++) p.Add(new Bx { X = x + i * (s + gap), Y = y + 17, W = s, H = 5, Round = 2, Fill = i < left ? Title : White, FillA = i < left ? 1 : 0.14f });
    }
}
