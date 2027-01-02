using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

// A mentoring group as a picture (owner, 1 Jan 2027: "can the right hand side change to a graph of the group displaying the influence upon one another once a mentoring group is selected", and of
// the drawing: "Add a bit more life into it, then it's good"): its players with an arrow each way between every two. An arrow's colour and width say how much, and light runs along it from the
// one who has the influence, more of it and faster the greater it is. Who influences the others most stands at the top, and a player's picture is larger the more influence they have. They come
// on one after the other. All in the club's colour, its badge behind them.
internal static class TrainingGraph
{
    private static float R(float v) => (float)Math.Round(v);
    private const float Pop = 0.16f, Step = 0.03f, Head = HeadH;      // all of it stands a third of a second after the press (0.58.1: 1.3 s, "Influence graphs should load quicker")
    internal readonly record struct Node(float X, float Y, float Rad);

    // Where they stand in a panel of w by h: the first at the top, the others below, the left one second
    internal static Node[] Nodes(float w, float h, int[] gives)
    {
        float Rad(int k) => 50 + 3 * Math.Clamp(gives[k], 0, 6); float foot = h - 96 - 68; return new Node[] { new(R(w / 2), Head + 84 + 68, Rad(0)), new(R(w * 0.19f), foot, Rad(1)), new(R(w * 0.81f), foot, Rad(2)) };
    }

    // From one to the other in a bow, from edge to edge: the two between the same two players bow away from each other
    internal const int Parts = 28;
    internal static float[] Bow(Node a, Node b, float room)
    {
        float dx = b.X - a.X, dy = b.Y - a.Y, d = MathF.Sqrt(dx * dx + dy * dy), cx = (a.X + b.X) / 2 + dy / d * room, cy = (a.Y + b.Y) / 2 - dx / d * room; (float X, float Y) At(float t) { float u = 1 - t; return (u * u * a.X + 2 * u * t * cx + t * t * b.X, u * u * a.Y + 2 * u * t * cy + t * t * b.Y); }
        static float Far((float X, float Y) p, Node n) => MathF.Sqrt((p.X - n.X) * (p.X - n.X) + (p.Y - n.Y) * (p.Y - n.Y)); float from = 0, to = 1; while (from < 0.45f && Far(At(from), a) < a.Rad + 12) from += 0.005f; while (to > 0.55f && Far(At(to), b) < b.Rad + 12) to -= 0.005f;
        var o = new float[2 * (Parts + 1)]; for (int i = 0; i <= Parts; i++) (o[2 * i], o[2 * i + 1]) = At(from + (to - from) * i / Parts); return o;
    }

    internal static readonly float[] Width = { 1.5f, 3.5f, 6, 9 };
    internal static void Arrow(IPen p, float[] way, int k)
    {
        uint ink = k > 0 ? TrainingRule.PullInk(k) : Olr.Dim; int n = way.Length / 2; float w = Width[k], tip = 11 + w * 1.5f, half = tip * 0.6f, ex = way[^2], ey = way[^1]; int neck = n - 1; while (neck > 1 && MathF.Sqrt((way[2 * neck] - ex) * (way[2 * neck] - ex) + (way[2 * neck + 1] - ey) * (way[2 * neck + 1] - ey)) < tip) neck--;
        if (k == 0) for (int i = 0; i < neck; i += 2) p.Line(way[2 * i], way[2 * i + 1], way[2 * i + 2], way[2 * i + 3], ink, 0.55f, w);
        else { p.Path(way.Take(2 * (neck + 1)).ToArray(), ink, 0.13f, w + 10); for (int i = 0; i < neck; i++) p.Line(way[2 * i], way[2 * i + 1], way[2 * i + 2], way[2 * i + 3], Theme.Blend(Olr.Tile, ink, 0.4 + 0.6 * i / neck), 1, w); }
        float bx = way[2 * neck], by = way[2 * neck + 1], l = MathF.Max(1, MathF.Sqrt((ex - bx) * (ex - bx) + (ey - by) * (ey - by))), ux = (ex - bx) / l, uy = (ey - by) / l; p.Area(new[] { ex, ey, bx - uy * half, by + ux * half, bx + uy * half, by - ux * half }, ink, k == 0 ? 0.55f : 1);
    }

    // open: the group's place on the page
    internal static void Draw(Bx page, TrainFacts f, int open, float x, float y, float w, float h)
    {
        var g = f.Groups[open]; var t = page.Add(new Bx { Key = "men", X = x, Y = y, W = w, H = h, Fill = Tile, Edge = Edge, Round = 8, Clip = true }); Band(t, w - 2, HeadH); RecruitDraw.Head2(t, 16, 7.5f, MentorRule.Short(g.Name, open) + " Influence"); float bw = Wide("Players", 13) + 20; RecruitDraw.Button(t, w - 14 - bw, 5, bw, "Players", "group:", h: 27);
        var on = Enumerable.Range(0, MentorRule.Size).Where(k => g.Ids[k] != "").ToList(); int[] gives = Enumerable.Range(0, MentorRule.Size).Select(k => g.Ids[k] == "" ? 0 : on.Sum(q => q == k ? 0 : Math.Max(0, MentorRule.Sway(f, g.Ids[k], g.Ids[q])))).ToArray(); var at = Nodes(w, h, gives); uint club = Accent(f.Colour); string id = "graph " + g.Id + " ";
        // the club's badge, large and hardly there, in the middle of them
        if (f.Club.Is) { const float b = 210; t.Add(new Bx { X = R((w - b) / 2), Y = R((at[0].Y + 2 * at[1].Y) / 3 - b / 2), W = b, H = b, Badge = f.Club, Faint = 0.09f }); }
        t.Add(new Bx { Y = HeadH, W = w - 2, H = h - 2 - HeadH, Sig = $"{club}{string.Join(",", gives)}{on.Count}", Draw = p => { foreach (int k in on) for (int i = 0; i < 12; i++) p.Disc(at[k].X, at[k].Y - HeadH, at[k].Rad + 4 + i * (3 + gives[k]), club, 0.013f); } });
        // the arrows, the least of them first so that the greatest lies on top
        int nth = 0; foreach (var (a, b, k) in on.SelectMany(a => on.Where(b => b != a).Select(b => (a, b, k: MentorRule.Sway(f, g.Ids[a], g.Ids[b])))).OrderBy(q => q.k).ToList())
        {
            if (k < 0) continue; var way = Bow(at[a], at[b], 62); string word = TrainingRule.Pull(k); var q = page.Add(new Bx { Key = $"{id}{a}>{b}", X = x, Y = y, W = w, H = h, Fade = true, Slow = 0.14f, Late = 0.06f + 0.02f * nth++ }); q.Add(new Bx { W = w, H = h, Sig = $"{k}|{string.Join(",", way.Select(R))}", Draw = p => Arrow(p, way, k) });
            // the light that runs along it
            for (int i = 0; i < k; i++) { float d = 5 + k; q.Add(new Bx { W = d, H = d, Round = d / 2, Fill = White, Way = way, Takes = 3.6f - 0.6f * k, Ahead = i / (float)k }); }
            float ww = Wide(word, 12.5f, k > 0) + 14; int m = (int)(Parts * 0.44f); var tag = q.Add(new Bx { X = R(way[2 * m] - ww / 2), Y = R(way[2 * m + 1] - 11), W = ww, H = 22, Fill = Tile, Edge = k > 0 ? TrainingRule.PullInk(k) : null, EdgeA = 0.6f, Round = 11 }); float line = k > 0 ? 2 : 0; tag.Add(new Bx { W = ww - line, H = 22 - line, Text = word, Size = 12.5f, Bold = k > 0, Ink = k > 0 ? TrainingRule.PullInk(k) : Mute, Align = 0 });
        }
        for (int k = 0; k < MentorRule.Size; k++)
        {
            var n = at[k]; bool full = g.Ids[k] != ""; if (!full && k != on.Count) continue; float d = 2 * n.Rad, tw = k == 0 ? 320 : Math.Min(R(w * 0.37f), 290), top = k == 0 ? n.Y - 68 - 74 : n.Y + n.Rad + 9; var c = page.Add(new Bx { Key = id + k, X = x + R(n.X - n.Rad), Y = y + R(n.Y - n.Rad), W = d, H = d, Fade = true, Pop = true, Slow = Pop, Late = k * Step, Round = n.Rad, Do = $"place:{open}:{k}", Lit = true });
            if (!full) { c.Edge = Olr.EdgeStrong; c.Fill = Olr.Well; const string s = "Choose"; c.Add(new Bx { X = d / 2 - 9, Y = d / 2 - 18, W = 16, H = 2, Fill = Olr.Accent }); c.Add(new Bx { X = d / 2 - 2, Y = d / 2 - 25, W = 2, H = 16, Fill = Olr.Accent }); c.Add(new Bx { Y = d / 2, W = d - 2, H = 18, Text = s, Size = 12, Ink = Soft, Align = 0 }); continue; }
            string man = g.Ids[k]; f.Kin.TryGetValue(man, out var m); var of = f.Men.Find(q => q.Id == man); double age = of?.Age ?? m?.Age ?? double.NaN; string pos = of?.Position is { Length: > 0 } s0 ? s0 : m?.Position ?? "", about = string.Join(", ", new[] { pos, double.IsNaN(age) ? "" : age.ToString("0", Inv) }.Where(s => s != ""));
            HomePlan.Ringed(c, 0, 0, d, g.Who[k], club, gives[k] > 0 && k == 0 ? 4 : 2.5f); var say = page.Add(new Bx { Key = id + "name " + k, X = x + R(Math.Clamp(n.X - tw / 2, 8, w - tw - 8)), Y = y + R(top), W = tw, H = 62, Fade = true, Slow = 0.14f, Late = k * Step + 0.03f });
            void Say(float sy, string s, float size, uint ink, bool bold) => say.Add(new Bx { Y = sy, W = tw, H = size + 7, Text = bold ? Fitted(s, tw - 4, size, true) : TrainingPlan.Fitted(s, tw - 4, size), Size = size, Ink = ink, Bold = bold, Align = 0 }); Say(0, g.Who[k].Name, 15, Txt, true); TrainingGroups.About(say, 0, 23, tw, about, m, true); Say(40, m?.Nature is { Length: > 0 } s1 ? s1 : "-", 12, Txt, false);
        }
    }
}

// Something that goes along a line of points again and again (Bx.Way): where it is, and how much of it shows: it comes on at the start and goes at the end
internal static class WayRule
{
    internal static (float X, float Y, float A) At(float[] way, double clock, float every, float ahead)
    {
        int n = way.Length / 2 - 1; double t = clock / Math.Max(0.1f, every) + ahead; t -= Math.Floor(t); double d = t * n; int i = Math.Min(n - 1, (int)d); float q = (float)(d - i);
        return (way[2 * i] + (way[2 * i + 2] - way[2 * i]) * q, way[2 * i + 1] + (way[2 * i + 3] - way[2 * i + 1]) * q, (float)Math.Clamp(Math.Min(t, 1 - t) * 6, 0, 1) * 0.85f);
    }
}
