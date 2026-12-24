using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// Where everything on the match page stands, as drawn (Fm Skin/screens/matchday-overhaul/v2, drawings 1 and 2). In the menus' units, from
// the foot of the bar down: MatchNow draws it 1.434 times as large, which is what a match's screen needs (Bx.Zoom). Each part is a tile of
// its own and is asked for by itself; what changes from minute to minute in it is Bx.Live, so a part is made again only when something
// comes or goes: a goal beside a name, a change, another pass map. FM's live pitch is FM's and stands in the middle (Pitch).
internal static class MatchNowPlan
{
    internal const float MinW = 2236, NeedH = 754, Side = 20, Col = 460, MidX = 508, MapW = 392, MapH = 254, NowW = 418, NowH = 271, HeatH = 284;
    private const float Rows = 80, RowH = 28.6f, HeatY = 402, PassY = 214, LowY = 528, ShotH = 190, TableRow = 19.7f, StatRow = 21.8f;
    internal const uint Ground = 0x10171F, Rule = 0x2A3643, Title = 0xA9C6EA, Grass = 0x17212C, Chalk = 0x51606F, Text = 0xE3E8EE, Soft = 0xC3CCD6, Mute = 0x8E9AA8, Up = 0x17CF7A, Down = 0xEF5B57, Track = 0x1B2530, Card = 0xF1C40F;
    internal const int TableRows = 9;

    internal static bool Fits(float w, float h) => w >= MinW && h >= 600;
    // what of the page there is, in this order; "ground" lies under all the others
    internal static readonly string[] Parts = { "ground", "team0", "team1", "heat0", "heat1", "mom", "pass0", "now", "pass1", "table", "shots0", "stats", "shots1", "dug" };

    private static float MidW(float w) => w - 2 * MidX;
    private static float Gap(float w) => (MidW(w) - 2 * MapW - NowW) / 2;
    // where FM's own live pitch goes
    internal static (float X, float Y, float W, float H) Pitch(float w) => (MidX + MapW + Gap(w), PassY + 26, NowW, NowH);
    private static (float X, float W) Low(float w, int at)                       // the five in the bottom row: table, shots, figures, shots, dugout
    {
        const float gap = 18; float side = (MidW(w) - NowW) / 2 - gap, table = side * 0.5735f, shot = side - table - gap;
        return at switch { 0 => (MidX, table), 1 => (MidX + table + gap, shot), 2 => (MidX + side + gap, NowW), 3 => (MidX + side + 2 * gap + NowW, shot), _ => (MidX + side + 3 * gap + NowW + shot, table) };
    }

    internal static Bx Build(NowFacts f, float w, float h)
    {
        var page = new Bx { W = w, H = h };
        foreach (string k in Parts) page.Add(Part(f, k, w, h));
        return page;
    }

    internal static Bx Part(NowFacts f, string key, float w, float h) => key switch
    {
        "ground" => Under(f, w, h), "team0" => Team(f, true, w), "team1" => Team(f, false, w), "heat0" => Heat(f, true, w), "heat1" => Heat(f, false, w), "mom" => Momentum(f, w),
        "pass0" => Passing(f, true, w), "pass1" => Passing(f, false, w), "now" => Now(f, w), "table" => Table(f, w), "shots0" => Shots(f, true, w), "shots1" => Shots(f, false, w), "stats" => Stats(f, w), _ => Dugout(f, w)
    };

    // how wide words in FM's narrow face come out in capitals, a little over (as Last Match reckons them)
    private static float Slim(string s, float size) => s.Length * size * 0.57f;
    // a heading's: in capitals, at its size
    internal static float Caps(string s) => HomePlan.Slim(s.ToUpperInvariant(), 17.5f) + 2;
    // room for words that must not be cut: FM's letters come out a little wider here and there than reckoned
    internal static float Room(string s, float size, bool bold = false) => Sheet.Wide(s, size, bold) * 1.04f + 3;

    private static Bx Tile(string key, float x, float y, float w, float h) => new() { Key = key, X = x, Y = y, W = w, H = h };

    // ---- what they all lie on: the clubs' colours from the upper corners, the lines between the parts --------------------------------------------------

    private static Bx Under(NowFacts f, float w, float h)
    {
        var t = Tile("ground", 0, 0, w, h);
        t.Sig = $"{w:0}x{h:0}";
        t.Draw = p =>
        {
            for (float y = 36; y < h; y += 36) p.Rect(0, y, w, 1, 0xFFFFFF, 0.014f);
            for (float x = 36; x < w; x += 36) p.Rect(x, 0, 1, h, 0xFFFFFF, 0.014f);
        };
        // all but the place of FM's live pitch, which lies under the page and is seen through it
        var (px, py, pw, ph) = Pitch(w);
        foreach (var (x, y, a, b) in new[] { (0f, 0f, w, py), (0f, py + ph, w, h - py - ph), (0f, py, px, ph), (px + pw, py, w - px - pw, ph) }) t.Add(new Bx { X = x, Y = y, W = a, H = b, Fill = Ground });
        float half = w / 2;
        t.Add(new Bx { W = half, H = 200, Pic = Wash(f.Home.One, true) }); t.Add(new Bx { X = half, W = half, H = 200, Pic = Wash(f.Away.One, false) });
        float mw = MidW(w);
        foreach (var (x, y, a, b) in new[] { (Side, HeatY, Col, 1f), (w - Side - Col, HeatY, Col, 1f), (MidX, PassY - 10, mw, 1f), (MidX, LowY - 9, mw, 1f), (MidX - 14, 14f, 1f, h - 20), (w - MidX + 13, 14f, 1f, h - 20) })
            t.Add(new Bx { X = x, Y = y, W = a, H = b, Fill = Rule });
        return t;
    }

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
        t.Add(new Bx { X = x, Y = y, W = Math.Min(w, Caps(title)), H = 22, Text = title.ToUpperInvariant(), Size = 17.5f, Ink = Title, Bold = true, Narrow = true });
        if (right == null) return null;
        float at = Caps(title) + 6;
        var r = t.Add(new Bx { X = x + at, Y = y + 1, W = w - at, H = 20, Text = right, Size = 13, Ink = Mute, Align = 1, Live = live });
        if (go != null) { float b = Room(right, 13); r.X = x + w - b; r.W = b; r.Do = go; r.Lit = true; }
        return r;
    }
    // "How Bournemouth passed", or "How we passed" where the name has no room
    private static string Of(NowFacts f, bool home, string how, string done, float room)
    {
        string s = $"{how} {f.Of(home).Short} {done}";
        return f.Of(home).Short != "" && Caps(s) <= room ? s : $"{how} {(home == f.OursHome ? "we" : "they")} {done}";
    }

    // ---- a team: who is on, and how each is doing -----------------------------------------------------------------------------------------------------------

    private static readonly (string Name, float W)[] Columns = { ("Passes", 64), ("Key", 30), ("xG", 42), ("Km", 40), ("Rating", 54) };

    private static Bx Team(NowFacts f, bool home, float w)
    {
        var s = f.Of(home); var t = Tile(home ? "team0" : "team1", home ? Side : w - Side - Col, 0, Col, HeatY - 6);
        t.Add(new Bx { Y = 12, W = 38, H = 38, Badge = s.Team });
        float room = Col - 50 - 90, big = 27; string name = s.Team.Name; if (Slim(name, big) > room && s.Team.Brief != "") name = s.Team.Brief;
        while (big > 18 && Slim(name, big) > room) big--;
        float wide = Math.Min(room, Slim(name, big));
        t.Add(new Bx { X = 50, Y = 12, W = wide + 8, H = 38, Text = name, Size = big, Ink = Sheet.White, Bold = true, Narrow = true });
        t.Add(new Bx { X = 50 + wide + 12, Y = 21, W = 90, H = 22, Text = s.Shape, Size = 15, Ink = Mute, Live = "shape" });
        float x = Col; for (int i = Columns.Length - 1; i >= 0; i--) { x -= Columns[i].W; t.Add(new Bx { X = x - 8, Y = 58, W = Columns[i].W + 8, H = 20, Text = Columns[i].Name, Size = 12.5f, Ink = Mute, Align = 1 }); }
        float first = x;
        if (s.Men.Count == 0) { Sheet.T(t, 0, Rows + 6, Col, f.Known ? "" : "Reading the match", 14, Mute); return t; }
        for (int i = 0; i < s.Men.Count && i < 11; i++) Man(t, s.Men[i], i, first);
        return t;
    }

    private static void Man(Bx t, NowMan m, int i, float first)
    {
        var r = t.Add(new Bx { X = -6, Y = Rows + i * RowH, W = Col + 12, H = RowH, Do = "man:" + m.Id, Lit = true });
        const float mid = RowH / 2, face = 24;
        Sheet.Pill(r, 6, mid, 50, 20, NowRule.Place(m.Pos), Spots.Colour(m.Pos), 11.5f);
        r.Add(new Bx { X = 62, Y = mid - face / 2, W = face, H = face, Face = m.P });
        if (m.P.Ref != null) r.Add(new Bx { X = 91, Y = mid - 11, W = Sheet.FaceIcon, H = 22, Icon = m.P });
        const float at = 110; var marks = Marks(m); float room = first + 6 - at - 4 - marks.Sum(q => q.W + 5) - (marks.Count > 0 ? 3 : 0);
        string name = Sheet.Fitted(m.Says, room, 14.5f, true); if (Sheet.Wide(name, 10.5f, true) > room) name = NowRule.Halved(name);
        float size = 14.5f; while (size > 8.5f && Sheet.Wide(name, size, true) > room) size -= 0.5f;
        float wide = Math.Min(room, Sheet.Wide(name, size, true));
        r.Add(new Bx { X = at, Y = mid - 11, W = wide + 4, H = 22, Text = name, Size = size, Ink = Sheet.White, Bold = true });
        float x = at + wide + 6; foreach (var q in marks) { q.X = x; q.Y = mid - q.H / 2; r.Add(q); x += q.W + 5; }
        // the figures
        x = first + 6;
        void Fig(int c, string s, uint ink, float size = 14, bool bold = false) { r.Add(new Bx { X = x, Y = mid - 11, W = Columns[c].W, H = 22, Text = s, Size = size, Ink = ink, Bold = bold, Align = 1, Live = m.Id + Columns[c].Name }); x += Columns[c].W; }
        double V(int k) => m.V[k]; uint If(double v) => v > 0 ? Soft : 0x66727Fu;
        Fig(0, double.IsNaN(V(NowRule.Pass)) ? "" : NowRule.Write(V(NowRule.Pass), 'n') + (double.IsNaN(V(NowRule.PassOf)) ? "" : "/" + NowRule.Write(V(NowRule.PassOf), 'n')), If(V(NowRule.PassOf)));
        Fig(1, NowRule.Write(V(NowRule.Key), 'n'), If(V(NowRule.Key))); Fig(2, NowRule.Write(V(NowRule.Xg), 'g'), If(V(NowRule.Xg))); Fig(3, NowRule.Write(V(NowRule.Km), 'k'), If(V(NowRule.Km)));
        Fig(4, m.Rating > 0 ? m.Rating.ToString("0.0", Sheet.Inv) : "", Sheet.RatingInk(m.Rating), 15.5f, true);
    }

    // What has happened to a player, beside the name: goals, goals made, a card, the minute he came on
    internal static List<Bx> Marks(NowMan m)
    {
        var l = new List<Bx>();
        void More(int n) { if (n > 1) l.Add(new Bx { W = Room(n.ToString(Sheet.Inv), 13, true) - 2, H = 20, Text = n.ToString(Sheet.Inv), Size = 13, Ink = Sheet.White, Bold = true }); }
        if (m.Goals > 0) { l.Add(new Bx { W = 15, H = 15, Draw = p => Ball(p, 7.5f, 7.5f, 7), Sig = "g" }); More(m.Goals); }
        if (m.Assists > 0) { var b = new Bx { W = 15, H = 15, Edge = Soft, Round = 7.5f }; b.Add(new Bx { X = -1, Y = -1, W = 15, H = 15, Text = "A", Size = 10, Ink = Text, Bold = true, Align = 0 }); l.Add(b); More(m.Assists); }
        if (m.Yellow && !m.Red) l.Add(new Bx { W = 9, H = 13, Fill = Card, Round = 2 });
        if (m.Red) l.Add(new Bx { W = 9, H = 13, Fill = Down, Round = 2 });
        if (m.Hurt) l.Add(new Bx { W = 13, H = 13, Draw = p => { p.Rect(5, 1, 3, 11, Down, 1); p.Rect(1, 5, 11, 3, Down, 1); }, Sig = "h" });
        if (m.On > 0) { string s = m.On + "'"; l.Add(new Bx { W = Room(s, 13, true), H = 20, Text = s, Size = 13, Ink = Up, Bold = true }); }
        return l;
    }

    internal static void Ball(IPen p, float x, float y, float r)
    {
        p.Disc(x, y, r, 0xFFFFFF, 1);
        var v = new float[10]; for (int i = 0; i < 5; i++) { double a = Math.PI * (2 * i / 5.0 - 0.5); v[2 * i] = x + r * 0.42f * (float)Math.Cos(a); v[2 * i + 1] = y + r * 0.42f * (float)Math.Sin(a); }
        p.Area(v, 0x14181D, 1);
        for (int i = 0; i < 5; i++) { double a = Math.PI * (2 * i / 5.0 - 0.5); float c = (float)Math.Cos(a), s = (float)Math.Sin(a); p.Line(x + r * 0.42f * c, y + r * 0.42f * s, x + r * 0.95f * c, y + r * 0.95f * s, 0x14181D, 1, r * 0.13f); }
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
        b.Add(new Bx { W = w, H = h, Draw = p => Lines(p, w, h, heat == null ? Chalk : 0x96A5B4, heat == null ? 1 : 0.45f), Sig = heat == null ? "l" : "h" });
        return b;
    }

    // "Attacking this way" with its arrow at the end they attack
    internal static void Way(Bx t, float x, float y, float w, bool right)
    {
        const string s = "Attacking this way"; float n = Room(s, 13);
        t.Add(new Bx { X = right ? x + w - n - 20 : x + w - n, Y = y, W = n, H = 20, Text = s, Size = 13, Ink = Mute, Align = 1 });
        t.Add(new Bx { X = right ? x + w - 15 : x + w - n - 18, Y = y + 4, W = 15, H = 12, Sig = right ? ">" : "<", Draw = p => { float a = right ? 1 : 14, b = right ? 14 : 1, d = right ? -4 : 4; p.Line(a, 6, b, 6, Mute, 1, 1.4f); p.Path(new[] { b + d, 2f, b, 6f, b + d, 10f }, Mute, 1, 1.4f); } });
    }

    private static Bx Heat(NowFacts f, bool home, float w)
    {
        var s = f.Of(home); var t = Tile(home ? "heat0" : "heat1", home ? Side : w - Side - Col, HeatY + 8, Col, 30 + HeatH + 30);
        Head(t, 0, 0, Col, Of(f, home, "Where", "played", Col - Room("Attacking this way", 13) - 32)); Way(t, 0, 2, Col, home);
        var b = Field(t, 0, 26, Col, HeatH, s.Heat.Pic);
        if (s.Heat.Pic == null) b.Add(new Bx { Y = HeatH / 2 - 34, W = Col, H = 20, Text = s.Heat.None ? "FM has no heat map of this match" : "Being drawn from every player's own", Size = 14, Ink = Mute, Align = 0 });
        var third = home ? new[] { 0, 1, 2 } : new[] { 2, 1, 0 };                 // the away side attacks to the left
        for (int i = 0; i < 3; i++)
        {
            string n = new[] { "own third", "middle", "final third" }[third[i]], v = s.Heat.Thirds is { } q ? q[third[i]] + "%" : "";
            float ww = Room("44%", 15.5f, true), nw = Room(n, 13), x = Col * i / 3 + (Col / 3 - ww - 6 - nw) / 2;
            t.Add(new Bx { X = x, Y = 26 + HeatH + 6, W = ww, H = 22, Text = v, Size = 15.5f, Ink = Sheet.White, Bold = true, Align = 1, Live = "third" + i });
            t.Add(new Bx { X = x + ww + 6, Y = 26 + HeatH + 7, W = nw, H = 20, Text = n, Size = 13, Ink = Mute });
        }
        return t;
    }

    // Strength of play (0 to 1, as TeamHeatPlan gives it: attack to the right) as a picture; the away side's turned to attack to the left
    internal static Dots Picture(float[] strength, int across, int along, uint c, bool home, string key)
    {
        if (strength == null) return null;
        var s = strength; if (!home) { s = (float[])strength.Clone(); Array.Reverse(s); }
        return new Dots { W = along, H = across, Rgba = TeamHeatPlan.Dots(s, across, along, c, 0.88f), Key = key };
    }

    // ---- who is on top, and what happened ---------------------------------------------------------------------------------------------------------------------

    private const float MomH = 150, BarsH = 132;

    private static Bx Momentum(NowFacts f, float w)
    {
        float W = MidW(w), mid = BarsH / 2; var t = Tile("mom", MidX, 12, W, 178); int to = NowRule.Length(f.Minute, f.Extra, f.Momentum.Count), n = to / 5;
        Head(t, 0, 0, W, "Who is on top");
        string says = f.Known ? NowRule.OnTop(f.Momentum, f.Minute, f.Home.Short, f.Away.Short) : "";
        t.Add(new Bx { X = 132, Y = 1, W = 460, H = 21, Text = says, Size = 14, Ink = Soft, Live = "says" });
        // whose bars go which way
        float x = W;
        foreach (bool home in new[] { false, true })
        {
            string s = $"{f.Of(home).Short} {(home ? "up" : "down")}"; float q = Room(s, 13); uint c = Mark(f, home);
            x -= q; t.Add(new Bx { X = x, Y = 2, W = q, H = 20, Text = s, Size = 13, Ink = Mute }); x -= 14; t.Add(new Bx { X = x, Y = 8, W = 8, H = 8, Fill = c, Round = 4 }); x -= 18;
        }
        float X(float m) => m / to * W; float now = f.Minute < 0 ? 0 : Math.Min(W, X(f.Minute));
        var v = Enumerable.Range(0, n).Select(i => i < f.Momentum.Count ? MathF.Round(f.Momentum[i], 2) : 0f).ToArray(); float most = Math.Max(0.5f, v.Select(Math.Abs).DefaultIfEmpty().Max());
        t.Add(new Bx { X = now, Y = 28, W = W - now, H = BarsH, Fill = Grass, FillA = 0.45f, Live = "rest" });
        for (int i = 0; i < n; i++)
        {
            float each = W / n, tall = Math.Abs(v[i]) / most * (mid - 16); bool up = v[i] > 0;
            t.Add(new Bx { X = i * each + 2.5f, Y = 28 + (up ? mid - tall : mid), W = Math.Max(0, Math.Min(each - 5, now - i * each - 2.5f)), H = tall, Fill = Mark(f, up), Round = tall > 3 ? 1.5f : 0, Live = "bar" + i });
        }
        t.Add(new Bx { Y = 28 + mid, W = W, H = 1, Fill = Chalk });
        if (to > 45) t.Add(new Bx { X = X(45), Y = 28, W = 1, H = BarsH, Draw = p => p.Line(0.5f, 0, 0.5f, BarsH, 0x7F8D9C, 1, 1, true), Sig = "half" });
        for (int m = 0; m <= to; m += 15)
        {
            string s = m == 45 && to > 45 ? "Half time" : m + "'"; float q = 70;
            t.Add(new Bx { X = m == 0 ? 0 : m == to ? W - q : X(m) - q / 2, Y = 28 + BarsH + 2, W = q, H = 18, Text = s, Size = 12, Ink = Mute, Align = (sbyte)(m == 0 ? -1 : m == to ? 1 : 0) });
        }
        t.Add(new Bx { X = Math.Max(0, now - 1), Y = 28, W = 1.5f, H = BarsH, Fill = Title, FillA = f.Minute >= 0 && f.Minute < to ? 1 : 0, Live = "now" });
        Events(t, f, X, W, mid, now);
        return t;
    }

    // The home side's along the top, the away side's along the bottom; names where they have room, all of it under the mouse
    private static void Events(Bx t, NowFacts f, Func<float, float> at, float w, float mid, float now)
    {
        var spots = new List<TipSpot>(); var sig = new System.Text.StringBuilder();
        foreach (bool home in new[] { true, false })
        {
            float y = home ? 28 + 9 : 28 + BarsH - 9;
            var all = f.Events.Where(e => e.Home == home && e.Minute >= 0).OrderBy(e => e.Minute).ToList(); var xs = new float[all.Count];
            for (int i = 0; i < all.Count; i++) xs[i] = Math.Clamp(Math.Max(at(all[i].Minute), i > 0 ? xs[i - 1] + 19 : 0), 9, w - 9);
            float free = 0;                                                      // up to here the line is taken
            for (int i = 0; i < all.Count; i++)
            {
                var e = all[i]; float x = xs[i], next = i + 1 < all.Count ? xs[i + 1] - 12 : w; string min = e.Minute + "'";
                sig.Append((int)e.Kind).Append(e.Minute);
                string said = NowRule.Said(e); float q = 0; bool right = false, put = false;
                foreach (string n in e.Other != "" && e.Kind == NowKind.Sub ? new[] { said, e.Who } : new[] { said })
                {
                    said = $"{n} {min}"; q = Room(said, 13, true); bool after = x + 13 + q <= next, before = x - 13 - q >= free;
                    if (!after && !before) continue;
                    put = true; right = after && !(before && x < now && x + 13 + q > now); break;      // not across the line of the moment where it has a choice
                }
                Mark(t, e, x, y, 28 + mid, f);
                if (put) t.Add(new Bx { X = right ? x + 13 : x - 13 - q, Y = y - 10, W = q, H = 20, Text = said, Size = 13, Ink = Text, Bold = true, Align = (sbyte)(right ? -1 : 1) });
                free = put && right ? x + 13 + q + 6 : x + 12;
                spots.Add(new TipSpot { X = x, Y = y, Title = $"{NowRule.What(e.Kind)}, {min}", Rows = new() { (f.Of(home).Short, e.Other == "" ? e.Who : e.Kind == NowKind.Sub && e.Who.EndsWith(" changes", StringComparison.Ordinal) ? e.Other : $"{e.Who} for {e.Other}") } });
            }
        }
        if (spots.Count > 0) t.Add(new Bx { W = w, H = t.H, Spots = spots, Sig = sig.ToString() });
    }

    private static void Mark(Bx t, NowEvent e, float x, float y, float line, NowFacts f)
    {
        uint c = Mark(f, e.Home); const float s = 18;
        if (e.Kind is NowKind.Goal or NowKind.Own or NowKind.Pen) t.Add(new Bx { X = x - 0.5f, Y = Math.Min(y, line), W = 1, H = Math.Abs(line - y), Fill = c, FillA = 0.5f });
        if (e.Kind is NowKind.Yellow or NowKind.Red) { t.Add(new Bx { X = x - 4.5f, Y = y - 6.5f, W = 9, H = 13, Fill = e.Kind == NowKind.Red ? Down : Card, Round = 2 }); return; }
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

    private static Bx Passing(NowFacts f, bool home, float w)
    {
        var s = f.Of(home); var t = Tile(home ? "pass0" : "pass1", home ? MidX : w - MidX - MapW, PassY, MapW, 304);
        Head(t, 0, 0, MapW, Of(f, home, "How", "passed", MapW - 170), "At their average places");
        Net(t, 0, 26, MapW, MapH, f, home, null);
        double of = s.Men.Concat(s.Rest).Sum(m => m.V[NowRule.PassOf] > 0 ? m.V[NowRule.PassOf] : 0), good = s.Men.Concat(s.Rest).Sum(m => m.V[NowRule.Pass] > 0 ? m.V[NowRule.Pass] : 0);
        string pair = NowRule.Pair(s.Net), all = of > 0 ? $"{Math.Round(good * 100 / of):0}% of {of:0} found their man." : "";
        string fact = of > 100 && pair != "" || all == "" ? pair : all, says = s.Net == null ? all : ("Thicker: more passes. " + fact).Trim();
        if (Sheet.Wide(says, 13) > MapW) says = fact;
        t.Add(new Bx { Y = 26 + MapH + 2, W = MapW, H = 20, Text = says, Size = 13, Ink = Mute, Live = "says" });
        return t;
    }

    // The passing map; only: the shirt number of the one it is about (the page of one player)
    internal static void Net(Bx t, float x, float y, float w, float h, NowFacts f, bool home, int? only, float r = 10)
    {
        var s = f.Of(home); var b = Field(t, x, y, w, h); var n = s.Net; uint c = Mark(f, home);
        if (n == null || n.Men.Count == 0) { b.Add(new Bx { Y = h / 2 - 34, W = w, H = 20, Text = "No passing map from FM yet", Size = 14, Ink = Mute, Align = 0 }); return; }
        int m = n.Men.Count; float[] px = new float[m], py = new float[m], pr = new float[m]; var on = new bool[m]; int me = only is { } no ? n.Men.FindIndex(q => q.No == no) : -1;
        for (int i = 0; i < m; i++)
        {
            var q = n.Men[i]; pr[i] = r * Math.Clamp(q.Big, 0.8f, 1.3f);
            px[i] = Math.Clamp((home ? q.X : 1 - q.X) * w, pr[i] + 2, w - pr[i] - 2); py[i] = Math.Clamp((home ? q.Y : 1 - q.Y) * h, pr[i] + 2, h - pr[i] - 2);
            on[i] = me < 0 || i == me || n.Links.Exists(l => l.A == me && l.B == i || l.B == me && l.A == i);
        }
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
                if (q.P.Ref != null) b.Add(new Bx { X = at.X, Y = at.Y - 2, W = Sheet.FaceIcon, H = 22, Icon = q.P });
                b.Add(new Bx { X = at.X + ico, Y = at.Y, W = at.W - ico, H = 18, Text = q.Name, Size = size, Ink = on[i] ? Text : 0x7B8794u, Bold = true });
            }
            if (only == null && q.No > 0) b.Add(new Bx { X = px[i] - d / 2, Y = py[i] - d / 2, W = d, H = d, Round = d / 2, Do = $"man:{(home ? 0 : 1)}:{q.No}", Lit = true });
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

    // ---- the pitch of the moment: FM's own, in this frame --------------------------------------------------------------------------------------------------------

    private static Bx Now(NowFacts f, float w)
    {
        var (x, _, nw, nh) = Pitch(w); var t = Tile("now", x, PassY, nw, 26 + nh);
        double a = f.Home.Five, b = f.Away.Five; bool both = a >= 0 && b >= 0 && a + b > 0;
        Head(t, 0, 0, nw, "The match now", both ? $"Ball, last five minutes: {a:0}% to {b:0}%" : "", "five");
        return t;
    }

    // ---- the bottom row --------------------------------------------------------------------------------------------------------------------------------------------

    private static Bx Table(NowFacts f, float w)
    {
        var (x, tw) = Low(w, 0); var t = Tile("table", x, LowY, tw, NeedH - LowY);
        Head(t, 0, 0, tw, "Live table", f.Table.Count > TableRows ? $"All {f.Table.Count} \u203a" : null, null, "table");
        if (f.Table.Count == 0) { t.Add(new Bx { Y = 32, W = tw, H = 40, Text = f.NoTable ? "This is no league match." : "", Size = 14, Ink = Mute, Wrap = true }); return t; }
        var (from, to) = NowRule.Window(f.Table, TableRows);
        TableRowsOf(t, f, from, to, 0, 24, tw, TableRow, 14);
        return t;
    }

    internal static void TableRowsOf(Bx t, NowFacts f, int from, int to, float x, float y, float w, float rh, float size)
    {
        const float gd = 32, pt = 32; float end = w - gd - pt - 3;
        t.Add(new Bx { X = x + end, Y = y - 1, W = gd, H = 17, Text = "GD", Size = 12, Ink = Mute, Align = 1 }); t.Add(new Bx { X = x + end + gd, Y = y - 1, W = pt, H = 17, Text = "Pts", Size = 12, Ink = Mute, Align = 1 });
        for (int i = from; i < to; i++)
        {
            var r = f.Table[i]; float at = y + 17 + (i - from) * rh; string k = i.ToString(Sheet.Inv);
            uint? c = r.Team.Name == f.Home.Team.Name && r.Team.Name != "" ? f.Home.One : r.Team.Name == f.Away.Team.Name && r.Team.Name != "" ? f.Away.One : null;
            var row = t.Add(new Bx { X = x, Y = at, W = w, H = rh }); if (c is { } club) { row.Fill = club; row.FillA = r.Ours ? 0.22f : 0.13f; }
            if (r.Zone is { } z) row.Add(new Bx { W = 3, H = rh, Fill = z });
            row.Add(new Bx { X = 3, W = 24, H = rh, Text = r.Place > 0 ? r.Place.ToString(Sheet.Inv) : "", Size = size, Ink = Text, Bold = true, Align = 0 });
            row.Add(new Bx { X = 29, Y = (rh - 17) / 2, W = 17, H = 17, Badge = r.Team });
            float room = end - 51 - (r.Move != 0 ? 13 : 0); string n = r.Team.Name; if (Room(n, size, c != null) > room && r.Team.Brief != "") n = r.Team.Brief;
            float fit = size; while (fit > 10 && Room(n, fit, c != null) > room) fit -= 0.5f;
            row.Add(new Bx { X = 51, W = room, H = rh, Text = n, Size = fit, Ink = c != null ? Sheet.White : Soft, Bold = c != null });
            if (r.Move != 0) { bool up = r.Move > 0; row.Add(new Bx { X = end - 12, Y = rh / 2 - 4, W = 9, H = 8, Sig = up ? "u" : "d", Draw = p => p.Area(up ? new[] { 0f, 8f, 4.5f, 0f, 9f, 8f } : new[] { 0f, 0f, 9f, 0f, 4.5f, 8f }, up ? Up : Down, 1) }); }
            row.Add(new Bx { X = end, W = gd, H = rh, Text = double.IsNaN(r.Diff) ? "" : r.Diff.ToString("+0;-0;0", Sheet.Inv), Size = size, Ink = Mute, Align = 1, Live = "gd" + k });
            row.Add(new Bx { X = end + gd, W = pt, H = rh, Text = double.IsNaN(r.Points) ? "" : r.Points.ToString("0", Sheet.Inv), Size = size, Ink = Sheet.White, Bold = true, Align = 1, Live = "pt" + k });
        }
    }

    // Before their goal, which is at the top (the middle 48 metres of the pitch: the box is 40 wide): how many shots from each place, and what they were worth
    private static Bx Shots(NowFacts f, bool home, float w)
    {
        var (x, sw) = Low(w, home ? 1 : 3); var s = f.Of(home); var t = Tile(home ? "shots0" : "shots1", x, LowY, sw, NeedH - LowY); uint c = Mark(f, home);
        var z = NowRule.Zones(s.Shots); int all = z.Sum(q => q.N); double xg = z.Sum(q => q.Xg);
        Head(t, 0, 0, sw, "Shots", $"{all}, {xg.ToString("0.00", Sheet.Inv)} xG", "sum");
        var b = t.Add(new Bx { Y = 26, W = sw, H = ShotH, Fill = Grass }); float k = sw / 48, mid = sw / 2, v = ShotH / 32; double most = Math.Max(0.3, z.Max(q => q.Xg));
        var at = new (float X, float Y, float W, float H)[] { (mid - 20.16f * k, 5.5f, 11, 11), (mid - 9.16f * k, 5.5f, 18.32f, 11), (mid + 9.16f * k, 5.5f, 11, 11), (mid - 20.16f * k, 16.5f, 20.16f, 14), (mid, 16.5f, 20.16f, 14) };
        for (int i = 0; i < 5; i++)
        {
            var q = at[i]; b.Add(new Bx { X = q.X + 1, Y = q.Y * v + 1, W = q.W * k - 2, H = q.H * v - 2, Fill = c, FillA = MathF.Round(z[i].N > 0 ? 0.07f + 0.55f * (float)(z[i].Xg / most) : 0.04f, 2), Live = "z" + i });
        }
        b.Add(new Bx { W = sw, H = ShotH, Sig = "half", Draw = p =>
        {
            p.Line(0, 0.6f, sw, 0.6f, Chalk, 1, 1.2f);
            p.Path(new[] { mid - 20.16f * k, 0, mid - 20.16f * k, 16.5f * v, mid + 20.16f * k, 16.5f * v, mid + 20.16f * k, 0 }, Chalk, 1, 1.2f);
            p.Path(new[] { mid - 9.16f * k, 0, mid - 9.16f * k, 5.5f * v, mid + 9.16f * k, 5.5f * v, mid + 9.16f * k, 0 }, Chalk, 1, 1.2f);
            p.Line(mid - 3.66f * k, 1.5f, mid + 3.66f * k, 1.5f, 0xDFE5EB, 1, 3);
        } });
        for (int i = 0; i < 5; i++)
        {
            var q = at[i]; float cy = (q.Y + q.H / 2) * v; bool some = z[i].N > 0;
            b.Add(new Bx { X = q.X, Y = cy - 21, W = q.W * k, H = 24, Text = some ? z[i].N.ToString(Sheet.Inv) : "\u2013", Size = 17, Ink = some ? Sheet.White : 0x5D6B7Au, Bold = true, Align = 0, Live = "n" + i });
            b.Add(new Bx { X = q.X, Y = cy + 2, W = q.W * k, H = 17, Text = some ? z[i].Xg.ToString("0.00", Sheet.Inv) : "", Size = 11.5f, Ink = 0xDBE2EA, Align = 0, Live = "x" + i });
        }
        // the few from far out: said, for they have no side
        b.Add(new Bx { X = 0, Y = ShotH - 1.6f * v - 9, W = sw, H = 16, Text = z[5].N > 0 ? $"{z[5].N} from far out" : "", Size = 11, Ink = Mute, Align = 0, Live = "far" });
        return t;
    }

    private static Bx Stats(NowFacts f, float w)
    {
        var (x, sw) = Low(w, 2); var t = Tile("stats", x, LowY, sw, NeedH - LowY); Head(t, 0, 0, sw, "Match stats");
        const float say = 138, val = 56, gap = 6; float bar = (sw - say) / 2 - val - gap; uint h = Mark(f, true), a = Mark(f, false);
        for (int i = 0; i < NowRule.Stats.Length; i++)
        {
            var (_, name, how) = NowRule.Stats[i]; double p = f.Home.S[i], q = f.Away.S[i]; float y = 27 + i * StatRow, mid = y + StatRow / 2; bool both = p >= 0 && q >= 0; double sum = both ? p + q : 0;
            float lp = sum > 0 ? (float)(p / sum) * bar : 0, lq = sum > 0 ? (float)(q / sum) * bar : 0; bool one = !both || p >= q, two = !both || q >= p;
            t.Add(new Bx { X = val, Y = mid - 3.5f, W = bar, H = 7, Fill = Track, Round = 3.5f }); t.Add(new Bx { X = sw - val - bar, Y = mid - 3.5f, W = bar, H = 7, Fill = Track, Round = 3.5f });
            t.Add(new Bx { X = val + bar - lp, Y = mid - 3.5f, W = lp, H = 7, Fill = h, FillA = one ? 1 : 0.55f, Round = 3.5f, Live = "a" + i });
            t.Add(new Bx { X = sw - val - bar, Y = mid - 3.5f, W = lq, H = 7, Fill = a, FillA = two ? 1 : 0.55f, Round = 3.5f, Live = "b" + i });
            t.Add(new Bx { Y = mid - 11, W = val, H = 22, Text = NowRule.Write(p, how), Size = 15.5f, Ink = one ? Sheet.White : Mute, Bold = true, Live = "h" + i });
            t.Add(new Bx { X = sw - val - 8, Y = mid - 11, W = val + 8, H = 22, Text = NowRule.Write(q, how), Size = 15.5f, Ink = two ? Sheet.White : Mute, Bold = true, Align = 1, Live = "w" + i });
            t.Add(new Bx { X = (sw - say) / 2, Y = mid - 10, W = say, H = 20, Text = name, Size = 13.5f, Ink = Soft, Align = 0 });
        }
        return t;
    }

    private static Bx Dugout(NowFacts f, float w)
    {
        var (x, tw) = Low(w, 4); var t = Tile("dug", x, LowY, tw, NeedH - LowY);
        Head(t, 0, 0, tw, "Dugout", f.TipAt, "at");
        string s = f.Tip == "" && f.Known ? "Nothing from the bench yet." : f.Tip; float size = 14;
        // whole, in smaller print where it is long (seven lines of room)
        while (size > 10 && ReportPlan.High(ReportPlan.Lines(s, size, tw), size) > 152) size -= 0.5f;
        t.Add(new Bx { Y = 27, W = tw, H = 152, Text = s, Size = size, Ink = f.Tip == "" ? Mute : Soft, Wrap = true, Sig = "tip" });
        if (!f.TipHas) return t;
        const float y = 184;
        float at = Button(t, 0, y, "Do it", f.TipCan ? "tip:do" : null, true) + 7; Button(t, at, y, "Dismiss", "tip:off");
        Button(t, tw - 64, y, "\u2039", f.TipBack ? "tip:back" : null, false, 29); Button(t, tw - 29, y, "\u203a", f.TipOn ? "tip:next" : null, false, 29);
        return t;
    }

    // A button of the page; does null: it can't be pressed now. Returns its right edge
    internal static float Button(Bx t, float x, float y, string s, string does, bool main = false, float w = 0)
    {
        bool can = does != null; if (w == 0) w = Sheet.Wide(s, 14, true) + 20;
        var b = t.Add(new Bx { X = x, Y = y, W = w, H = 30, Fill = can && main ? 0x3F6690u : 0x1D2632, Edge = can && main ? 0x55799Fu : 0x3A4757, Round = 5, Do = does, Lit = can });
        b.Add(new Bx { X = -1, Y = -1, W = w, H = 30, Text = s, Size = 14, Ink = !can ? 0x667383u : main ? Sheet.White : Text, Bold = true, Align = 0 });
        return x + w;
    }
}
