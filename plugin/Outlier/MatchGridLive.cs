using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

// The large live match: the pitch from the side of the stand, ball and men on it as FM moves them, the move so far, who has the ball and where it has been, and a goal as it falls (owner 2 Jan 2027, of
// 0.59.1: "Can this have more life to it when expanded. Take up other graphs if you need to."; drawing v20, "Build both as drawn"). It takes the three columns in the middle down to the commentary, and
// momentum over it their whole width. Each thing that moves is a tile of its own round a middle of its own, which MatchNowLive.cs puts where it is, frame by frame: nothing is drawn again for it.
// The small panel stays as it was, FM's own pitch. No Unity or FM types (pictures: tools/club-preview/V20.cs, pages "v20-")
internal static partial class MatchGrid
{
    // What lies under it
    internal static readonly string[] UnderLive = { "mom", "stats", "table", "live", "events", "advice", "best", "scores" };
    internal static (float X, float Y, float W, float H) SceneAt(float w, float h) => On(w, h, 2, 0, 3, 4);

    // How the pitch lies in a panel of this size, and where a place on it comes to
    internal readonly struct Stand
    {
        internal const float Far = 0.74f, Foot = 54, Back = 66;       // Far: how much smaller the far side is than the near one
        public readonly float W, H, Top, X, Y, Wide, High;
        public Stand(float w, float h) { W = w - 2; H = h - 2; Top = GraphH; X = 22; Y = Top + Back; Wide = W - 44; High = H - Top - Back - Foot - 16; }
        public static float K(float v) => Far / (1 - (1 - Far) * v);
        public (float X, float Y) At(float u, float v) => (X + Wide / 2 + (u - 0.5f) * Wide * K(v), Y + High * v * K(v));
        public float[] Quad(float u0, float v0, float u1, float v1) { var o = new float[8]; int n = 0; foreach (var (u, v) in new[] { (u0, v0), (u1, v0), (u1, v1), (u0, v1) }) { var (x, y) = At(u, v); o[n++] = x; o[n++] = y; } return o; }
    }
    private static (float Y, float H) SceneLive(float w, float h) { var s = SceneAt(w, h); var m = On(w, h, 2, 0, 3, 1); return (m.H + Gap, s.H - m.H - Gap); }
    internal static (Stand S, float Y) Standing(float w, float h) { var (y, high) = SceneLive(w, h); return (new Stand(SceneAt(w, h).W, high), y); }

    // The club's own colours, not the shirt's: a white shirt made white boards
    private static (uint One, uint Two) Club(StageFacts f, bool home) => f.Side(home) is { One: not null, Two: not null } s ? HomePlan.Colours(s) : (f.Now.Of(home).One, f.Now.Of(home).Two);
    // All of it but what moves, in the order it lies
    internal static Bx Scene(StageFacts f, float w, float h)
    {
        var (_, _, sw, sh) = SceneAt(w, h); var (ly, lh) = SceneLive(w, h); var page = new Bx { W = sw, H = sh, Kids = new() }; var n = f.Now; Draw(page, f, "mom", 0, 0, sw, ly - Gap);
        uint hc = Club(f, true).One; var board = Theme.Blend(Olr.Deep, hc, 0.8); var s = new Stand(sw, lh); float iw = s.W; string name = n.Home.Team.Name;
        var t = Panel(page, "scene", 0, ly, sw, lh); t.Clip = true; t.Fill = Olr.Deep; t.FillA = 1; t.Do = "live:small"; t.Solid = true;
        t.Add(new Bx { Y = s.Top, W = iw, H = Stand.Back, Pic = Crowd(hc, Club(f, false).One) }); t.Add(new Bx { W = iw, H = s.H, Sig = $"pitch {hc:X6} {iw:0} {lh:0}", Draw = p => Pitch(p, s, board, hc) });
        var (lx, _) = s.At(0, 0); var (rx, _) = s.At(1, 0); for (int i = 0; i < 4; i++) { float q = (rx - lx + 60) / 4, z = 11.5f; while (z > 8 && Wide(name, z, true) > q - 12) z -= 0.5f; T(t, lx - 30 + i * q, s.Y - 13.5f - z * 0.78f, q, name, z, MatchDayPlan.Ink(board, White), true, 0); }
        Band(t, iw, GraphH); t.Add(new Bx { X = 8, Y = 2, W = 90, H = 20, Text = "LIVE MATCH", Size = Olr.SubSize, Ink = Title, Bold = true, Narrow = true }); if (Latest(n) is { } said) ReportPlan.Fit(t, 104, 3.6f, iw - 140, said, 13, Ink); Shut(t, iw - 24, 1.5f, "live:small", 20);
        return page;
    }
    // The far stand in the dark with its lights, in both clubs' colours here and there
    private static readonly Dictionary<(uint, uint), Dots> _crowds = new();
    internal static Dots Crowd(uint one, uint two)
    {
        if (_crowds.TryGetValue((one, two), out var was)) return was; const int w = 1024, h = 66; var d = new Dots { W = w, H = h, Rgba = new byte[w * h * 4], Key = $"crowd{one:X6}{two:X6}" };
        for (int j = 0; j < h; j++) { uint c = Theme.Blend(Olr.Deep, Olr.Lifted, (h - 1 - j) / (double)(h - 1)); for (int i = 0; i < w; i++) Dot(i, j, c, 1); }
        var dice = new Random(4); for (int i = 0; i < 900; i++) { int x = 1 + dice.Next(w - 2), y = 24 + dice.Next(h - 27); uint c = i % 3 == 0 ? one : i % 7 == 0 ? two : Olr.Second; double a = 0.16 + 0.3 * dice.NextDouble(); Dot(x, y, c, a); Dot(x + 1, y, c, a * 0.5); Dot(x, y + 1, c, a * 0.5); }
        void Dot(int x, int y, uint c, double a) { int n = (y * w + x) * 4; for (int k = 0; k < 3; k++) d.Rgba[n + k] = (byte)Math.Round(d.Rgba[n + k] * (1 - a) + (c >> (16 - 8 * k) & 255) * a); d.Rgba[n + 3] = 255; }
        if (_crowds.Count > 3) _crowds.Clear(); return _crowds[(one, two)] = d;
    }
    private static void Pitch(IPen p, Stand s, uint board, uint hc)
    {
        p.Rect(0, s.Y - 6, s.W, s.H - s.Y + 4, 0x12351F, 1); var (lx, _) = s.At(0, 0); var (rx, _) = s.At(1, 0); p.Rect(lx - 30, s.Y - 21, rx - lx + 60, 15, board, 1); p.Rect(lx - 30, s.Y - 21, rx - lx + 60, 1.5f, hc, 1);
        for (int i = 0; i < 14; i++) p.Area(s.Quad(i / 14f, 0, (i + 1) / 14f + 0.001f, 1), i % 2 == 0 ? 0x2E7D45u : 0x297240u, 1);
        // light from above, darker to both ends
        for (int i = 0; i < 6; i++) { float e = 0.25f * (6 - i) / 6; p.Area(s.Quad(0, 0, e, 1), 0x06130B, 0.07f); p.Area(s.Quad(1 - e, 0, 1, 1), 0x06130B, 0.07f); }
        const uint chalk = 0xFFFFFF; const float a = 0.75f, lw = 1.3f; void L(float u0, float v0, float u1, float v1) { var (x0, y0) = s.At(u0, v0); var (x1, y1) = s.At(u1, v1); p.Line(x0, y0, x1, y1, chalk, a, lw); } void Box(float u0, float v0, float u1, float v1) => p.Path(s.Quad(u0, v0, u1, v1), chalk, a, lw, true);
        void Round(float u, float from, float to) { var q = new List<float>(); for (int k = 0; k <= 32; k++) { float g = from + (to - from) * k / 32; var (x, y) = s.At(u + 9.15f / 105 * MathF.Cos(g), 0.5f + 9.15f / 68 * MathF.Sin(g)); q.Add(x); q.Add(y); } p.Path(q.ToArray(), chalk, a, lw); }
        const float pen = 16.5f / 105, six = 5.5f / 105, spot = 11f / 105, bow = 0.926f; Box(0, 0, 1, 1); L(.5f, 0, .5f, 1); Round(.5f, 0, 6.283f); Box(0, .204f, pen, .796f); Box(1 - pen, .204f, 1, .796f); Box(0, .365f, six, .635f); Box(1 - six, .365f, 1, .635f); Round(spot, -bow, bow); Round(1 - spot, 3.1416f - bow, 3.1416f + bow);
        foreach (float u in new[] { spot, .5f, 1 - spot }) { var (x, y) = s.At(u, .5f); p.Disc(x, y, 1.8f, chalk, 0.8f); }
        // the goals stand up, with their nets
        foreach (int side in new[] { 0, 1 })
        {
            var (x0, y0) = s.At(side, .446f); var (x1, y1) = s.At(side, .554f); float g0 = 17 * Stand.K(.446f), g1 = 17 * Stand.K(.554f), dep = side == 0 ? -13 : 13; const float na = 0.4f;
            for (int k = 0; k <= 6; k++) { float e = k / 6f, x = x0 + (x1 - x0) * e, y = y0 + (y1 - y0) * e, g = g0 + (g1 - g0) * e; p.Path(new[] { x, y - g, x + dep, y - g * 0.55f, x + dep, y }, 0xFFFFFF, na, 0.8f); } for (int k = 0; k < 3; k++) { float e = k / 3f; p.Line(x0 + dep, y0 - g0 * 0.55f * e, x1 + dep, y1 - g1 * 0.55f * e, 0xFFFFFF, na, 0.8f); }
            p.Path(new[] { x0, y0, x0, y0 - g0, x1, y1 - g1, x1, y1 }, 0xFFFFFF, 1, 2.4f);
        }
    }

    // ---- what moves -------------------------------------------------------------------------------------------------------------------------------------------------

    // The passes of the move, the older the fainter, and the light where it went last
    internal static Bx MoveTile(float w, float h, LivePlay play)
    {
        var (s, y) = Standing(w, h); var l = play.Move.ToArray(); return new Bx { Key = "move", X = 1, Y = y + 1, W = s.W, H = s.H, Kids = new() { new Bx { W = s.W, H = s.H, Live = "move", Sig = "v" + play.Version, Draw = p =>
        {
            for (int n = Math.Max(0, l.Length - 3); n < l.Length; n++) { var (x, y0) = s.At(l[n].U, l[n].V); for (int i = 0; i < 7; i++) { float r = (80 + 20 * (n - l.Length + 3)) * (1 - i / 7f); var q = new float[40]; for (int k = 0; k < 20; k++) { q[2 * k] = x + r * 1.25f * MathF.Cos(k * 6.283f / 20); q[2 * k + 1] = y0 + r * 0.62f * MathF.Sin(k * 6.283f / 20); } p.Area(q, 0xFFFFFF, 0.02f); } }
            for (int i = 0; i < l.Length; i++) { float e = (i + 1f) / l.Length; var (x0, y0) = s.At(l[i].U, l[i].V); p.Disc(x0, y0, 3, 0xFFFFFF, 0.25f + 0.5f * e); if (i + 1 == l.Length) break; var (x1, y1) = s.At(l[i + 1].U, l[i + 1].V); p.Line(x0, y0, x1, y1, 0xFFFFFF, 0.16f + 0.5f * e * e, 1.4f + 1.8f * e); }
        } } } };
    }
    internal const float Dot = 27, Close = 33;
    // a tile whose middle is where he stands: wide and high enough for all of it
    private static Bx Around(string key, float w, float h) => new() { Key = key, X = -w / 2, Y = -h / 2, W = w, H = h, Moves = true, Kids = new() };
    private static float[] Shadow(float x, float y, float a, float b) { var q = new float[40]; for (int k = 0; k < 20; k++) { q[2 * k] = x + a * MathF.Cos(k * 6.283f / 20); q[2 * k + 1] = y + b * MathF.Sin(k * 6.283f / 20); } return q; }
    // He as a disc with his number, standing over his shadow
    internal static Bx ManTile(int i, LiveMan m)
    {
        const float s = 48, c = s / 2, cy = c - Dot * 0.42f; var b = Around("m" + i, s, s); uint back = m.Back; b.Add(new Bx { W = s, H = s, Sig = back.ToString("X6"), Draw = p => { p.Area(Shadow(c, c + 1, Dot * 0.62f, Dot * 0.27f), 0x04120A, 0.5f); p.Disc(c, cy, Dot / 2 + 1, 0x0B1A12, 1); p.Disc(c, cy, Dot / 2, back, 1); } });
        T(b, 0, cy - Dot * 0.38f, s, m.No > 0 ? m.No.ToString(Inv) : "", Dot * 0.54f, MatchDayPlan.Ink(back, m.Ink), true, 0); return b;
    }
    // Where he runs to: turned round the middle of his disc
    internal static Bx WayTile(int i, LiveMan m)
    {
        const float s = 48, c = s / 2, r = Dot / 2; var b = Around("w" + i, s, s); uint back = m.Back; b.Add(new Bx { W = s, H = s, Sig = back.ToString("X6"), Draw = p => p.Area(new[] { c + r + 5, c, c + r * MathF.Cos(.6f), c + r * MathF.Sin(.6f), c + r * MathF.Cos(.6f), c - r * MathF.Sin(.6f) }, back, 1) }); return b;
    }
    // The same man with the ball at his feet: larger, his face, a ring round him and his name over him
    internal static Bx OnTile(int i, LiveMan m, NowMan man)
    {
        const float w = 200, h = 112, c = w / 2, cy = h / 2 - Close * 0.42f; var b = Around("on" + i, w, h); uint back = m.Back; string say = man?.Says ?? "";
        b.Add(new Bx { W = w, H = h, Sig = back.ToString("X6"), Draw = p => { p.Area(Shadow(c, h / 2 + 1, Close * 0.62f, Close * 0.27f), 0x04120A, 0.5f); p.Path(Shadow(c, h / 2 + 1, Close * 0.93f, Close * 0.405f), 0xFFFFFF, 0.9f, 1.8f, true); p.Disc(c, cy, Close / 2 + 1, 0x0B1A12, 1); p.Disc(c, cy, Close / 2, back, 1); } });
        if (man?.P.Ref != null) b.Add(new Bx { X = c - Close / 2 + 1, Y = cy - Close / 2 + 1, W = Close - 2, H = Close - 2, Face = man.P }); else T(b, 0, cy - Close * 0.38f, w, m.No > 0 ? m.No.ToString(Inv) : "", Close * 0.54f, MatchDayPlan.Ink(back, m.Ink), true, 0);
        if (say != "") { float pw = R(Math.Min(w - 4, HomePlan.Slim(say, 16) * 1.03f + 14)); var q = b.Add(new Bx { X = R(c - pw / 2), Y = R(cy - Close / 2 - 25), W = pw, H = 21, Fill = 0xFFFFFF, Round = 4 }); HomePlan.Big(q, 0, -1, pw, say, 16, 0x0F1A14, 0); }
        return b;
    }
    internal static float NameW(string say) => R(HomePlan.Slim(say, 13) * 1.03f + 6);
    internal static Bx NameTile(int i, NowMan man) { string say = man?.Says ?? ""; float w = Math.Max(8, NameW(say)); var b = Around("n" + i, w, 42); if (say == "") return b; var q = b.Add(new Bx { Y = 25, W = w, H = 16, Fill = 0x07120C, FillA = 0.55f, Round = 4 }); HomePlan.Big(q, 0, -1.5f, w, say, 13, 0xFFFFFF, 0); return b; }
    internal const int Trail = 8;
    internal static Bx TrailTile(int i) { float a = 0.3f * (1 - i / (float)Trail), d = 8 * (1 - i / (float)(Trail + 1)); var b = Around("t" + i, d, d); b.Fill = 0xFFFFFF; b.FillA = a; b.Round = d / 2; return b; }
    internal static Bx BallShade() { var b = Around("bs", 16, 8); b.Add(new Bx { W = 16, H = 8, Sig = "bs", Draw = p => p.Area(Shadow(8, 4, 6, 2.6f), 0x04120A, 0.55f) }); return b; }
    internal static Bx BallTile() { var b = Around("ball", 13, 13); b.Add(BallIcon(13)); return b; }

    // Names of those near the ball, not one over another and not over who stands in front: who of them is named
    internal static List<int> Named(Stand s, IReadOnlyList<LiveMan> men, IReadOnlyList<NowMan> who, float u, float v, int on)
    {
        var o = new List<int>(); var said = new List<(float X, float Y, float W)>(); var at = men.Select(m => s.At(m.U, m.V)).ToArray(); if (on >= 0) said.Add((at[on].X, at[on].Y, 60));
        foreach (int i in Enumerable.Range(0, men.Count).OrderBy(i => LivePlay.Metres(men[i].U, men[i].V, u, v)))
        {
            if (i == on || men[i].Keeper || who[i] == null) continue; if (LivePlay.Metres(men[i].U, men[i].V, u, v) > 17) break; var (x, y) = at[i]; float w = NameW(who[i].Says) * Stand.K(men[i].V);
            if (Enumerable.Range(0, men.Count).Any(j => j != i && MathF.Abs(at[j].X - x) < (w + 24) / 2 && at[j].Y - y is > 2 and < 42)) continue; if (said.Any(q => MathF.Abs(q.X - x) < (q.W + w) / 2 + 6 && MathF.Abs(q.Y - y) < 22)) continue; said.Add((x, y, w)); o.Add(i); if (o.Count == 6) break;
        }
        return o;
    }

    // ---- what is said under it, and a goal ------------------------------------------------------------------------------------------------------------------------------

    internal static Bx FootTile(StageFacts f, float w, float h, LivePlay play, NowMan man, NowEvent goal)
    {
        var (s, y) = Standing(w, h); var n = f.Now; const float foot = Stand.Foot; var t = new Bx { Key = "foot", X = 1, Y = y + 1 + s.H - foot, W = s.W, H = foot, Fill = Olr.Deep, FillA = 0.92f, Kids = new() }; Hr(t, 0, 0, s.W); float aw = R(Math.Min(336, s.W * 0.4f)), ax = s.W - 16 - aw;
        if (man != null)
        {
            Portrait(t, 12, foot / 2, 40, man.P); float room = ax - 62 - 60; ReportPlan.Fit(t, 62, 5, room, man.Says, 17, White); t.Kids[^1].Bold = true; string say = goal != null ? Scored(goal, true) : !play.On ? "Last on the ball" : play.Passes > 0 ? $"On the ball, {play.Passes} {(play.Passes == 1 ? "pass" : "passes")} in this move" : "On the ball";
            ReportPlan.Fit(t, 62, 28, room, say, 13.5f, Soft); Rating(t, ax - 16, foot / 2, man.Rating, "rate", 36);
        }
        T(t, ax, 6, aw, "Where the ball has been, last 5 minutes", 13, Soft, false, 0); float at = ax; if (play.Thirds() is not { } part || play.HomeLeft is not { } left) { t.Add(new Bx { X = ax, Y = 30, W = aw, H = 16, Fill = Olr.Rule, Round = 2 }); return t; }
        var whole = LivePlay.Whole(part); uint hc = Club(f, true).One, ac = Club(f, false).One; if (HomePlan.Apart(hc, ac) < 70) (hc, ac) = (Tint(n, true), Tint(n, false)); var l = new[] { (whole[0], hc), (whole[1], Olr.EdgeStrong), (whole[2], ac) }; if (!left) Array.Reverse(l);
        for (int i = 0; i < 3; i++) { var (of, c) = l[i]; float q = i == 2 ? ax + aw - at : R(aw * of / 100); if (q > 3) t.Add(new Bx { X = at, Y = 30, W = q - (i < 2 ? 2 : 0), H = 16, Fill = c, Round = 2 }); if (q > 34) T(t, at, 28.5f, q - 2, of.ToString(Inv) + "%", 12.5f, MatchDayPlan.Ink(c, White), true, 0); at += q; }
        return t;
    }
    private static string Scored(NowEvent e, bool help) => e.Kind == NowKind.Own ? "Own goal" : e.Kind == NowKind.Pen ? "Penalty" : help && e.Assist != "" ? "Goal, assisted by " + e.Assist : "Goal";
    // It comes over the near side of the pitch, in the colour of whose goal it is
    internal const float GoalH = 128;
    internal static Bx GoalTile(StageFacts f, float w, float h, NowEvent e, NowMan man)
    {
        var (s, y) = Standing(w, h); uint c = Theme.Blend(Olr.Deep, Club(f, e.Home).One, 0.8), ink = MatchDayPlan.Ink(c, White); float iw = s.W, wide = iw * 0.6f; var t = new Bx { Key = "goal", X = 1, Y = y + 1 + s.H - Stand.Foot - GoalH - 12, W = iw, H = GoalH, Clip = true, Kids = new() };
        t.Add(new Bx { W = iw, H = GoalH, Sig = c.ToString("X6"), Draw = p => { p.Rect(0, 0, wide, GoalH, c, 1); for (int i = 0; i < 40; i++) p.Rect(wide + iw * 0.3f * i / 40, 0, iw * 0.3f / 40 + 0.4f, GoalH, c, 1 - (i + 0.5f) / 40); p.Rect(0, 0, wide, 3, ink, 0.95f); } });
        float x = 30; if (man?.P.Ref != null) { t.Add(new Bx { X = 30, Y = 12, W = 104, H = 104, Face = man.P }); x = 156; } HomePlan.Big(t, x, 4, 300, e.Kind == NowKind.Own ? "OWN GOAL" : "GOAL", 64, ink); string who = (man != null && man.P.Name != "" ? man.P.Name : e.Who) + $"  {e.Minute}'"; float z = 25; while (z > 15 && HomePlan.Slim(who, z) * 1.03f > iw * 0.75f - x) z -= 1; HomePlan.Big(t, x, 78, iw * 0.78f - x, who, z, ink); return t;
    }
}
