using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// What the match screens have in common: the marks beside a name, a pitch with its lines, a passing map, a heat map, what happened along the time line.
// MatchStage.cs puts them on its pages. In the menus' units.
internal static class MatchNowPlan
{
    internal const uint Ground = Olr.Well, Rule = Olr.Rule, Title = Olr.Accent, Grass = Olr.Tile, Chalk = Olr.EdgeStrong, Text = Olr.Text, Soft = Olr.Second, Mute = Olr.Mute, Up = Olr.Good, Down = Olr.Bad, Track = Olr.Bar, Card = Olr.Gold;

    // a heading's: in capitals, at its size
    internal static float Caps(string s) => HomePlan.Slim(s.ToUpperInvariant(), Olr.HeadSize) + 2;
    // room for words that must not be cut: FM's letters come out a little wider here and there than reckoned
    internal static float Room(string s, float size, bool bold = false) => Sheet.Wide(s, size, bold) * 1.04f + 3;

    // A club's colour, strongest in its upper corner
    internal static Dots Wash(uint c, bool left)
    {
        const int n = 48, m = 24; var o = new byte[n * m * 4];
        for (int r = 0; r < m; r++) for (int i = 0; i < n; i++)
        {
            float x = (i + 0.5f) / n, y = 1 - (r + 0.5f) / m; if (!left) x = 1 - x;
            float across = x < 0.45f ? 0.33f + (0.09f - 0.33f) * x / 0.45f : 0.09f * (1 - (x - 0.45f) / 0.55f), down = y < 0.4f ? 1 - 0.55f * y / 0.4f : 0.45f * (1 - (y - 0.4f) / 0.6f);
            Dot(o, (r * n + i) * 4, c, across * down * (left ? 1 : 0.75f));
        }
        return new Dots { W = n, H = m, Rgba = o, Key = $"wash{c:X6}{(left ? 'l' : 'r')}" };
    }
    private static void Dot(byte[] o, int i, uint c, float a) { o[i] = (byte)(c >> 16); o[i + 1] = (byte)(c >> 8); o[i + 2] = (byte)c; o[i + 3] = (byte)(Math.Clamp(a, 0, 1) * 255 + 0.5f); }

    // A part's heading, and what is said at its right end; the words at the right may change while it stands
    internal static Bx Head(Bx t, float x, float y, float w, string title, string right = null, string live = null, string go = null)
    {
        t.Add(new Bx { X = x, Y = y, W = Math.Min(w, Caps(title)), H = 22, Text = title.ToUpperInvariant(), Size = Olr.HeadSize, Ink = Title, Bold = true, Narrow = true });
        if (right == null) return null;
        float at = Caps(title) + 6;
        var r = t.Add(new Bx { X = x + at, Y = y + 1, W = w - at, H = 20, Text = right, Size = 13, Ink = Mute, Align = 1, Live = live });
        if (go != null) { float b = Room(right, 13); r.X = x + w - b; r.W = b; r.Do = go; r.Lit = true; }
        return r;
    }
    // What has happened to a player, beside the name: goals, goals made, a card, the minute he came on
    internal static List<Bx> Marks(NowMan m)
    {
        var l = new List<Bx>();
        void More(int n) { if (n > 1) l.Add(new Bx { W = Room(n.ToString(Sheet.Inv), 13, true) - 2, H = 20, Text = n.ToString(Sheet.Inv), Size = 13, Ink = Sheet.White, Bold = true }); }
        if (m.Goals > 0) { l.Add(new Bx { W = 15, H = 15, Draw = p => Ball(p, 7.5f, 7.5f, 7), Sig = "g" }); More(m.Goals); }
        if (m.Assists > 0) { var b = new Bx { W = 15, H = 15, Edge = Soft, Round = 7.5f }; b.Add(new Bx { X = -1, Y = -1, W = 15, H = 15, Text = "A", Size = 10, Ink = Text, Bold = true, Align = 0 }); l.Add(b); More(m.Assists); }
        if (m.Yellow && !m.Red) l.Add(new Bx { W = 9, H = 13, Fill = Card, Round = 2 });
        if (m.Red) l.Add(new Bx { W = 9, H = 13, Fill = Olr.Card, Round = 2 });
        if (m.Hurt) l.Add(new Bx { W = 13, H = 13, Draw = p => { p.Rect(5, 1, 3, 11, Olr.Card, 1); p.Rect(1, 5, 11, 3, Olr.Card, 1); }, Sig = "h" });
        if (m.On > 0) { string s = m.On + "'"; l.Add(new Bx { W = Room(s, 13, true), H = 20, Text = s, Size = 13, Ink = Up, Bold = true }); }
        return l;
    }

    internal static void Ball(IPen p, float x, float y, float r)
    {
        p.Disc(x, y, r, Olr.White, 1);
        var v = new float[10]; for (int i = 0; i < 5; i++) { double a = Math.PI * (2 * i / 5.0 - 0.5); v[2 * i] = x + r * 0.42f * (float)Math.Cos(a); v[2 * i + 1] = y + r * 0.42f * (float)Math.Sin(a); }
        p.Area(v, Olr.Well, 1);
        for (int i = 0; i < 5; i++) { double a = Math.PI * (2 * i / 5.0 - 0.5); float c = (float)Math.Cos(a), s = (float)Math.Sin(a); p.Line(x + r * 0.42f * c, y + r * 0.42f * s, x + r * 0.95f * c, y + r * 0.95f * s, Olr.Well, 1, r * 0.13f); }
    }

    // ---- where they played ------------------------------------------------------------------------------------------------------------------------------------

    // A pitch lying down: its lines
    internal static void Lines(IPen p, float w, float h, uint c = Chalk, float a = 1, float t = 1.2f)
    {
        float k = w / 105, v = h / 68, m = h / 2;
        p.Path(new[] { 0.6f, 0.6f, w - 0.6f, 0.6f, w - 0.6f, h - 0.6f, 0.6f, h - 0.6f }, c, a, t, true);
        p.Line(w / 2, 0, w / 2, h, c, a, t); p.Ring(w / 2, m, 9.15f * (k + v) / 2, c, a, t);
        foreach (int d in new[] { 1, -1 })
        {
            float e = d > 0 ? 0 : w;
            p.Path(new[] { e, m - 20.16f * v, e + d * 16.5f * k, m - 20.16f * v, e + d * 16.5f * k, m + 20.16f * v, e, m + 20.16f * v }, c, a, t);
            p.Path(new[] { e, m - 9.16f * v, e + d * 5.5f * k, m - 9.16f * v, e + d * 5.5f * k, m + 9.16f * v, e, m + 9.16f * v }, c, a, t);
            var arc = new float[18];
            for (int i = 0; i < 9; i++) { double q = (i / 8.0 - 0.5) * 2 * 0.924; arc[2 * i] = e + d * (11 + 9.15f * (float)Math.Cos(q)) * k; arc[2 * i + 1] = m + 9.15f * (float)Math.Sin(q) * v; }
            p.Path(arc, c, a, t);
        }
    }

    internal static Bx Field(Bx into, float x, float y, float w, float h, Dots heat = null)
    {
        var b = into.Add(new Bx { X = x, Y = y, W = w, H = h, Fill = Grass });
        if (heat != null) b.Add(new Bx { W = w, H = h, Pic = heat });
        b.Add(new Bx { W = w, H = h, Draw = p => Lines(p, w, h, heat == null ? Chalk : Olr.Soft, heat == null ? 1 : 0.45f), Sig = heat == null ? "l" : "h" });
        return b;
    }

    // "Direction of attack" with its arrow at the end they attack
    internal static void Way(Bx t, float x, float y, float w, bool right)
    {
        const string s = "Direction of attack"; float n = Room(s, 13);
        t.Add(new Bx { X = right ? x + w - n - 20 : x + w - n, Y = y, W = n, H = 20, Text = s, Size = 13, Ink = Mute, Align = 1 });
        t.Add(new Bx { X = right ? x + w - 15 : x + w - n - 18, Y = y + 4, W = 15, H = 12, Sig = right ? ">" : "<", Draw = p => { float a = right ? 1 : 14, b = right ? 14 : 1, d = right ? -4 : 4; p.Line(a, 6, b, 6, Mute, 1, 1.4f); p.Path(new[] { b + d, 2f, b, 6f, b + d, 10f }, Mute, 1, 1.4f); } });
    }

    // Where a team or one man played (as TeamHeatPlan.Lying gives it: attack to the right) as Last Match draws it, in five clear steps; the away side's
    // turned to attack to the left. 0.4 million dots: off the game's thread
    internal static Dots Picture(float[] lying, int across, int along, uint c, bool home, string key)
    {
        if (lying == null) return null;
        var s = lying; if (!home) { s = (float[])lying.Clone(); Array.Reverse(s); }
        return TeamHeatPlan.Picture(s, across, along, c) is { } o ? new Dots { W = along * TeamHeatPlan.Fine, H = across * TeamHeatPlan.Fine, Rgba = o, Key = key } : null;
    }
    // One man's of his team's: a team that FM gives turned round is turned as a whole. The keeper says so, and one man alone can't
    internal static float[] Lying(NowHeat heat, NowMan m)
    {
        if (!heat.Grids.TryGetValue(m.No, out var grid)) return null;
        var one = new TeamHeatPlan(); one.Add(grid, heat.Across, heat.Along, false); var at = one.Lying(); if (at != null && one.Turned != heat.Turned) Array.Reverse(at); return at;
    }

    // ---- what happened ----------------------------------------------------------------------------------------------------------------------------------------

    // The home side's along the top, the away side's along the bottom; names where they have room, all of it under the mouse. True: some stand a line further in
    internal static bool Events(Bx t, NowFacts f, Func<float, float> at, float w, float h, float now)
    {
        bool further = false; var spots = new List<TipSpot>(); var sig = new System.Text.StringBuilder();
        foreach (bool home in new[] { true, false })
        {
            float y = home ? 9 : h - 9;
            var all = f.Events.Where(e => e.Home == home && e.Minute >= 0).OrderBy(e => e.Minute).ToList(); var xs = new float[all.Count];
            for (int i = 0; i < all.Count; i++) xs[i] = Math.Clamp(Math.Max(at(all[i].Minute), i > 0 ? xs[i - 1] + 19 : 0), 9, w - 9);
            for (int i = all.Count - 2; i >= 0; i--) xs[i] = Math.Min(xs[i], xs[i + 1] - 19);      // late in the match they move up from the end
            // the names of who scored come first, then the others from the left; one there is no room for is told on hover
            var taken = xs.Select(x => (From: x - 12, To: x + 12)).ToList(); bool Free(int but, float a, float b) { if (a < 0 || b > w) return false; for (int k = 0; k < taken.Count; k++) if (k != but && a < taken[k].To && b > taken[k].From) return false; return true; }
            var under = new List<(float From, float To)>(); var last = new List<Bx>();
            foreach (int i in Enumerable.Range(0, all.Count).OrderBy(i => all[i].Kind is NowKind.Goal or NowKind.Own or NowKind.Pen ? 0 : 1).ThenBy(i => i))
            {
                var e = all[i]; float x = xs[i];
                string said = NowRule.Said(e); bool bold = e.Kind is NowKind.Goal or NowKind.Own or NowKind.Pen, there = false;
                foreach (string name in e.Other != "" && e.Kind == NowKind.Sub ? new[] { said, e.Who } : new[] { said })
                {
                    float q = Room(name, 13, bold); bool after = Free(i, x + 13, x + 13 + q); if (!after && !Free(i, x - 13 - q, x - 13)) continue;
                    float from = after ? x + 13 : x - 13 - q; t.Add(new Bx { X = from, Y = y - 10, W = q, H = 20, Text = name, Size = 13, Ink = bold ? Olr.White : Text, Bold = bold, Align = (sbyte)(after ? -1 : 1) }); taken.Add((from - 6, from + q + 6)); there = true; break;
                }
                // who scored is never left out: with others close beside him his name goes a line further in, where the bars make room (0.21.7: two goals of three without a name)
                if (there || !bold || e.Who == "") continue;
                float u = Room(said, 12, true) + 8, left = Math.Clamp(x - u / 2, 0, w - u); if (now > left - 4 && now < left + u + 4) left = now > x ? now - u - 4 : now + 4;
                if (left < 0 || left + u > w || under.Any(k => left < k.To && left + u > k.From)) continue;
                under.Add((left - 4, left + u + 4)); further = true;
                last.Add(new Bx { X = left, Y = home ? y + 8.5f : y - 24.5f, W = u, H = 16, Fill = Ground, FillA = 0.88f, Round = 4 }); last.Add(new Bx { X = left, Y = home ? y + 8.5f : y - 24.5f, W = u, H = 16, Text = said, Size = 12, Ink = Olr.White, Bold = true, Align = 0 });
            }
            for (int i = 0; i < all.Count; i++)
            {
                var e = all[i]; float x = xs[i]; sig.Append((int)e.Kind).Append(e.Minute); Mark(t, e, x, y, h / 2);
                spots.Add(new TipSpot { X = x, Y = y, Title = $"{NowRule.What(e.Kind)}, {e.Minute}'", Rows = new() { (f.Of(home).Short, e.Other == "" ? e.Who : e.Kind == NowKind.Sub && e.Who.EndsWith(" changes", StringComparison.Ordinal) ? e.Other : $"{e.Who} for {e.Other}") } });
            }
            foreach (var b in last) t.Add(b);
        }
        if (spots.Count > 0) t.Add(new Bx { W = w, H = h, Spots = spots, Sig = sig.ToString() });
        return further;
    }

    private static void Mark(Bx t, NowEvent e, float x, float y, float line)
    {
        const float s = 18;
        if (e.Kind is NowKind.Goal or NowKind.Own or NowKind.Pen) t.Add(new Bx { X = x - 0.5f, Y = Math.Min(y, line), W = 1, H = Math.Abs(line - y), Fill = Olr.White, FillA = 0.6f });
        if (e.Kind is NowKind.Yellow or NowKind.Red) { t.Add(new Bx { X = x - 4.5f, Y = y - 6.5f, W = 9, H = 13, Fill = e.Kind == NowKind.Red ? Olr.Card : Card, Round = 2 }); return; }
        t.Add(new Bx { X = x - s / 2, Y = y - s / 2, W = s, H = s, Sig = e.Kind.ToString(), Draw = p =>
        {
            const float m = s / 2;
            switch (e.Kind)
            {
                case NowKind.Goal: case NowKind.Own: case NowKind.Pen: p.Disc(m, m, 9, Ground, 1); Ball(p, m, m, 7.5f); if (e.Kind == NowKind.Own) p.Ring(m, m, 8, Down, 1, 1.6f); break;
                case NowKind.Missed: case NowKind.NoGoal: p.Disc(m, m, 9, Ground, 1); Ball(p, m, m, 7.5f); p.Line(3, 3, s - 3, s - 3, Down, 1, 2.2f); break;
                case NowKind.Hurt: p.Rect(m - 2, 3, 4, 12, Down, 1); p.Rect(3, m - 2, 12, 4, Down, 1); break;
                default: Arrow(p, m - 3.5f, m, true); Arrow(p, m + 3.5f, m, false); break;
            }
        } });
    }
    private static void Arrow(IPen p, float x, float y, bool up)
    {
        float d = up ? -1 : 1; uint c = up ? Up : Down;
        p.Line(x, y - d * 5, x, y + d * 5, c, 1, 1.7f); p.Path(new[] { x - 3, y + d * 2, x, y + d * 5, x + 3, y + d * 2 }, c, 1, 1.7f);
    }

    // a club's colour as a mark on the dark page: lifted where it would not be seen
    internal static uint Mark(NowFacts f, bool home) => ClubInk.Lift(f.Of(home).One, ClubInk.MarkRatio);

    // ---- how they passed ----------------------------------------------------------------------------------------------------------------------------------------

    // The passing map; only: the shirt number of the one it is about (the page of one player)
    internal static void Net(Bx t, float x, float y, float w, float h, NowFacts f, bool home, int? only, float r = 10)
    {
        var s = f.Of(home); var b = Field(t, x, y, w, h); var n = s.Net; uint c = Mark(f, home);
        if (n == null || n.Men.Count == 0) { b.Add(new Bx { Y = h / 2 - 34, W = w, H = 20, Text = "No data yet", Size = 14, Ink = Mute, Align = 0 }); return; }
        int m = n.Men.Count; float[] px = new float[m], py = new float[m], pr = new float[m]; var on = new bool[m]; int me = only is { } no ? n.Men.FindIndex(q => q.No == no) : -1;
        for (int i = 0; i < m; i++)
        {
            var q = n.Men[i]; pr[i] = r * Math.Clamp(q.Big, 0.8f, 1.3f);
            px[i] = Math.Clamp((home ? q.X : 1 - q.X) * w, pr[i] + 2, w - pr[i] - 2); py[i] = Math.Clamp((home ? q.Y : 1 - q.Y) * h, pr[i] + 2, h - pr[i] - 2);
            on[i] = me < 0 || i == me || n.Links.Exists(l => l.A == me && l.B == i || l.B == me && l.A == i);
        }
        Apart(px, py, pr, w, h);
        b.Add(new Bx { W = w, H = h, Sig = string.Join(";", px.Select(v => v.ToString("0"))) + string.Join(";", py.Select(v => v.ToString("0"))) + string.Join(";", n.Links.Select(l => $"{l.A}-{l.B}-{l.Level}")) + c + me, Draw = p =>
        {
            foreach (var l in n.Links)
            {
                bool mine = me < 0 || l.A == me || l.B == me;
                p.Line(px[l.A], py[l.A], px[l.B], py[l.B], c, mine ? LastMatchPlan.Strong(l.Level) : 0.05f, LastMatchPlan.Thick(l.Level, r));
            }
            for (int i = 0; i < m; i++) { p.Disc(px[i], py[i], pr[i] + 1.5f, Ground, on[i] ? 1 : 0.6f); p.Disc(px[i], py[i], pr[i], c, on[i] ? 1 : 0.35f); }
        } });
        // their names: the hover icon with each
        const float size = 12, ico = 17; var side = Names(n, px, py, w, h, size, ico);
        for (int i = 0; i < m; i++)
        {
            var q = n.Men[i]; float d = pr[i] * 2 + 4;
            b.Add(new Bx { X = px[i] - 12, Y = py[i] - 9, W = 24, H = 18, Text = q.No > 0 ? q.No.ToString(Sheet.Inv) : "", Size = r * 1.02f, Ink = on[i] ? s.Two : Sheet.Mix(c, Grass, 0.4), Bold = true, Align = 0 });
            if (side[i] is { } at)
            {
                b.Add(new Bx { X = at.X - 1, Y = at.Y + 1, W = at.W + 2, H = 16, Round = 4, Fill = Ground, FillA = 0.78f });      // a line under a name doesn't run through its letters
                if (q.P.Ref != null) b.Add(new Bx { X = at.X, Y = at.Y - 2, W = Sheet.FaceIcon, H = 22, Icon = q.P });
                b.Add(new Bx { X = at.X + ico, Y = at.Y, W = at.W - ico, H = 18, Text = q.Name, Size = size, Ink = on[i] ? Text : Olr.Mute, Bold = true });
            }
            if (only == null && q.No > 0) b.Add(new Bx { X = px[i] - d / 2, Y = py[i] - d / 2, W = d, H = d, Round = d / 2, Do = $"man:{(home ? 0 : 1)}:{q.No}", Lit = true });
        }
    }

    // Two who stood on the same spot, each moved a little so that both numbers can be read
    internal static void Apart(float[] px, float[] py, float[] pr, float w, float h)
    {
        for (int round = 0; round < 40; round++)
        {
            bool moved = false;
            for (int i = 0; i < px.Length; i++) for (int j = i + 1; j < px.Length; j++)
            {
                float dx = px[j] - px[i], dy = py[j] - py[i], far = MathF.Sqrt(dx * dx + dy * dy), need = pr[i] + pr[j] + 3; if (far >= need - 0.1f) continue;
                if (far < 0.5f) { dx = i % 2 == 0 ? 0.6f : -0.6f; dy = 0.8f; far = 1; } float by = (need - far) / 2; dx = dx / far * by; dy = dy / far * by; moved = true;
                px[i] = Math.Clamp(px[i] - dx, pr[i] + 2, w - pr[i] - 2); px[j] = Math.Clamp(px[j] + dx, pr[j] + 2, w - pr[j] - 2); py[i] = Math.Clamp(py[i] - dy, pr[i] + 2, h - pr[i] - 2); py[j] = Math.Clamp(py[j] + dy, pr[j] + 2, h - pr[j] - 2);
            }
            if (!moved) return;
        }
    }

    // Where each name goes so that it lies over no player and no other name: beside him, at a corner of him, or over or under him, there also moved
    // along (a goalkeeper's long name by the edge). Each takes the place with the least under it, then all look again now that the others have
    // one. A name that still lies over something is left out: the list beside the map has it, with the number.
    internal static (float X, float Y, float W)?[] Names(NowNet n, float[] px, float[] py, float w, float h, float size, float ico)
    {
        const float high = 17, disc = 12; int m = n.Men.Count; var ww = new float[m]; var at = new int[m];
        for (int i = 0; i < m; i++) { ww[i] = n.Men[i].Name == "" ? 0 : ico + Room(n.Men[i].Name, size, true); at[i] = -1; }
        float[] along = { 0.5f, 0.25f, 0.75f, 0.05f, 0.95f };
        (float X, float Y) Place(int i, int k)
        {
            float a = ww[i];
            return k switch
            {
                0 => (px[i] + disc + 2, py[i] - high / 2), 1 => (px[i] - disc - 2 - a, py[i] - high / 2), 2 => (px[i] + 7, py[i] - high - 7), 3 => (px[i] + 7, py[i] + 7), 4 => (px[i] - 7 - a, py[i] - high - 7), 5 => (px[i] - 7 - a, py[i] + 7),
                _ => (Math.Clamp(px[i] - a * along[(k - 6) / 2], 0, Math.Max(0, w - a)), (k & 1) == 0 ? py[i] - disc - high : py[i] + disc)
            };
        }
        static float Common(float a, float b, float aw, float ah, float c, float d, float cw, float ch) { float x = Math.Min(a + aw, c + cw) - Math.Max(a, c), y = Math.Min(b + ah, d + ch) - Math.Max(b, d); return x > 0 && y > 0 ? x * y : 0; }
        float Over(int i, int k)
        {
            var (x, y) = Place(i, k); float sum = 3 * (ww[i] * high - Common(x, y, ww[i], high, 0, 0, w, h));
            for (int j = 0; j < m; j++)
            {
                if (j != i) sum += 2 * Common(x, y, ww[i], high, px[j] - disc + 1, py[j] - disc + 1, 2 * disc - 2, 2 * disc - 2);
                if (j == i || at[j] < 0) continue;
                var q = Place(j, at[j]); sum += Common(x, y, ww[i], high, q.X, q.Y, ww[j], high);
            }
            return sum;
        }
        for (int round = 0; round < 8; round++)
        {
            bool moved = false;
            for (int i = 0; i < m; i++)
            {
                if (!(ww[i] > 0)) continue;
                int best = 0; float least = float.MaxValue;
                for (int k = 0; k < 6 + 2 * along.Length; k++) { float o = Over(i, k) + k * 0.6f; if (o < least - 0.3f) { least = o; best = k; } }
                if (best != at[i]) { at[i] = best; moved = true; }
            }
            if (!moved) break;
        }
        for (;;)
        {
            int worst = -1; float most = 0.06f;
            for (int i = 0; i < m; i++) if (at[i] >= 0) { float part = Over(i, at[i]) / (ww[i] * high); if (part > most) { most = part; worst = i; } }
            if (worst < 0) break;
            at[worst] = -1; ww[worst] = 0;
        }
        var all = new (float, float, float)?[m];
        for (int i = 0; i < m; i++) if (at[i] >= 0 && ww[i] > 0) { var (x, y) = Place(i, at[i]); all[i] = (x, y, ww[i]); }
        return all;
    }

    // A button of the page; does null: it can't be pressed now. Returns its right edge
    internal static float Button(Bx t, float x, float y, string s, string does, bool main = false, float w = 0)
    {
        bool can = does != null; if (w == 0) w = Sheet.Wide(s, 14, true) + 20;
        var b = t.Add(new Bx { X = x, Y = y, W = w, H = 30, Fill = can && main ? Olr.Main : Olr.Bar, Edge = can && main ? Olr.MainEdge : Olr.Edge, Round = 6, Do = does, Lit = can });
        b.Add(new Bx { X = -1, Y = -1, W = w, H = 30, Text = s, Size = 14, Ink = !can ? Olr.Dim : main ? Sheet.White : Text, Bold = true, Align = 0 });
        return x + w;
    }
}
