using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// What stands at the right on Create New Tactic (Nathan 25 Dec 14:30 "Build all as drawn": Fm Skin/screens/tactics/setup-v1; 22:36 "Build it as
// drawn": setup-v4): the formation with how many each position is natural to, and in the last step which positions change. As boxes, so it is laid out and tested without FM.
internal static class TacticSetupPlan
{
    internal const uint Grass = Olr.Pitch;
    // the two sides of the game, as in tactics.uss (olr-in, olr-out): fill, edge, words
    internal static (uint Fill, uint Edge, uint Word) Side(bool with) => with ? (0x22625Fu, 0x6DB3ACu, 0x9BD8D0u) : (0x77533Au, 0xC29A78u, 0xD9B596u);
    internal static uint Dot(bool with) => with ? 0x2F8580u : 0xA8754Fu;       // on the small pitches
    private const uint Way = 0xE9C9AC;

    internal const float Most = 724, Shape = 436f / 724f, Between = 16;

    // ---- the pictures on the cards --------------------------------------------------------------------------------------------------------------

    internal static void Lines(IPen p, float w, float h, float a)
    {
        const uint c = 0x7FAE99; float e = w * 0.036f, d = h * 0.12f, x = w * 0.24f;
        p.Path(new[] { e, e, w - e, e, w - e, h - e, e, h - e }, c, a, 1, true);
        p.Line(e, h / 2, w - e, h / 2, c, a, 1); p.Ring(w / 2, h / 2, w * 0.12f, c, a, 1);
        p.Path(new[] { x, e, x, e + d, w - x, e + d, w - x, e }, c, a, 1); p.Path(new[] { x, h - e, x, h - e - d, w - x, h - e - d, w - x, h - e }, c, a, 1);
    }

    // The end of a way: a head of the size s, its point at x1, y1
    private static void Head(IPen p, float x0, float y0, float x1, float y1, float s, uint c, float a)
    {
        float dx = x1 - x0, dy = y1 - y0, n = (float)Math.Sqrt(dx * dx + dy * dy); if (n < 0.01f) return;
        dx /= n; dy /= n; float bx = x1 - dx * s, by = y1 - dy * s, k = s * 0.55f;
        p.Area(new[] { x1, y1, bx - dy * k, by + dx * k, bx + dy * k, by - dx * k }, c, a);
    }

    internal static void Draw(IPen p, TacticSetupRule.Style s, float w, float h)
    {
        float k = w / 100f, up = h / 150f; Lines(p, w, h, 0.55f);
        if (s == null) return;
        if (s.Zone is { } z) p.Rect(8 * k, z.From * up, 84 * k, (z.To - z.From) * up, Side(true).Edge, 0.2f);
        for (int i = 0; i < s.Ways.Length; i++)
        {
            var way = s.Ways[i]; char kind = s.Kinds[i]; uint c = Ink(kind);
            var xy = new float[way.Length]; for (int j = 0; j < xy.Length; j += 2) { xy[j] = way[j] * k; xy[j + 1] = way[j + 1] * up; }
            int n = xy.Length; float head = 7 * k; Trace(p, Shorter(xy, head * 0.7f), c, 1.7f * k, kind == 'r'); Head(p, xy[n - 4], xy[n - 3], xy[n - 2], xy[n - 1], head, c, 1);
        }
        for (int i = 0; i < s.Men.Length; i += 2) { p.Disc(s.Men[i] * k, s.Men[i + 1] * up, 4.2f * k, Olr.Text, 1); p.Disc(s.Men[i] * k, s.Men[i + 1] * up, 3 * k, Olr.Deep, 1); }
    }
    // the ball white, a run in the colour of the side with the ball, pressing in an orange
    private static uint Ink(char kind) => kind switch { 'r' => Side(true).Word, 'p' => 0xF0B27Au, _ => Olr.White };
    private static void Trace(IPen p, float[] xy, uint c, float wide, bool dashed)
    {
        if (!dashed) { p.Path(xy, c, 1, wide); return; }
        // the dashes go on evenly round a bend: four on, four off, whatever the corners are
        const float on = 4.5f, all = 8; float at = 0;
        for (int i = 0; i + 3 < xy.Length; i += 2)
        {
            float x = xy[i], y = xy[i + 1], dx = xy[i + 2] - x, dy = xy[i + 3] - y, n = (float)Math.Sqrt(dx * dx + dy * dy), d = 0; if (n < 0.01f) continue;
            while (d < n)
            {
                float left = at % all < on ? on - at % all : all - at % all, to = Math.Min(n, d + Math.Max(left, 0.01f));
                if (at % all < on) p.Line(x + dx * d / n, y + dy * d / n, x + dx * to / n, y + dy * to / n, c, 1, wide);
                at += to - d; d = to;
            }
        }
    }

    // What the arrows are, in the bar over the styles; it ends at the right edge
    internal static Bx Key(float w, float h)
    {
        var page = new Bx { W = w, H = h, Kids = new() }; var t = page.Add(new Bx { Key = "key", W = w, H = h }); float x = w;
        foreach (var (kind, said) in new[] { ('z', "Main area"), ('p', "Pressing"), ('r', "Run"), ('b', "Pass") })
        {
            float words = Sheet.Wide(said, 12) + 2; x -= words; Sheet.T(t, x, h / 2 - 9, words, said, 12, Olr.Soft); x -= 24; char k = kind;
            t.Add(new Bx { X = x, Y = h / 2 - 5, W = 18, H = 10, Sig = k.ToString(), Draw = p =>
            {
                if (k == 'z') { p.Rect(0, 0, 18, 10, Grass, 1); p.Rect(0, 0, 18, 10, Side(true).Edge, 0.35f); return; }
                Trace(p, new[] { 0f, 5, 13, 5 }, Ink(k), 1.7f, k == 'r'); Head(p, 0, 5, 18, 5, 7, Ink(k), 1);
            } });
            x -= 14;
        }
        return page;
    }

    // Under a style's name: one strength and one weakness of it, at the lower edge. `on`: its card is the chosen one, on the page's blue
    internal static Bx Says(TacticSetupRule.Style s, float w, float h, bool on)
    {
        var page = new Bx { W = w, H = h, Kids = new() }; var t = page.Add(new Bx { Key = "says", W = w, H = h });
        if (s == null) return page;
        int a = FeedbackPlan.Lines(s.Good, 12, w - 14), b = FeedbackPlan.Lines(s.Bad, 12, w - 14); float y = h - (a + b) * SaysRow - 4;
        Sheet.Hair(t, 0, y - 6, w, on ? 0.3f : 0.12f);
        foreach (var (words, lines, good) in new[] { (s.Good, a, true), (s.Bad, b, false) })
        {
            Sheet.T(t, 0, y, 13, good ? "+" : "\u2013", 12, on ? Olr.White : good ? Olr.Good : Olr.Bad, true);
            t.Add(new Bx { X = 14, Y = y, W = w - 14, H = lines * SaysRow, Text = words, Size = 12, Ink = on ? Olr.White : Olr.Text, Wrap = true }); y += lines * SaysRow + 4;
        }
        return page;
    }
    private const float SaysRow = 17;

    // Beside a formation's pitch: its lines large and what kind it is under them, no more (Nathan 25 Dec 22:20: "Don't show anything in the
    // initial formation panel")
    internal static Bx Says(string name, float w, float h, bool on)
    {
        var page = new Bx { W = w, H = h, Kids = new() }; var t = page.Add(new Bx { Key = "says", W = w, H = h }); var (lines, kind) = TacticSetupRule.Halves(name);
        float size = kind == "" && TacticSetupRule.Digits(name).Length == 0 ? 15 : 23; while (size > 13 && Sheet.Wide(lines, size) * Slim > w) size--;
        bool wrap = Sheet.Wide(lines, size) * Slim > w; float high = wrap ? 40 : (float)Math.Ceiling(size * 1.35f), under = kind == "" ? 0 : FeedbackPlan.Lines(kind, 13, w) * 18, y = (float)Math.Floor((h - high - under) / 2);
        t.Add(new Bx { Y = y, W = w, H = high, Text = lines, Size = size, Ink = Olr.White, Bold = true, Narrow = true, Wrap = wrap });
        if (kind != "") t.Add(new Bx { Y = y + high - 2, W = w, H = under, Text = kind, Size = 13, Ink = on ? Olr.Text : Olr.Soft, Wrap = true });
        return page;
    }

    // "9/11" and under it eleven parts, nine of them full
    private static void Score(Bx t, float y, float w, int n, bool with)
    {
        const float size = 28, high = 38, gap = 2; t.Add(new Bx { Y = y, W = w, H = high, Text = $"{n}/11", Size = size, Ink = Olr.White, Bold = true, Narrow = true });
        float one = (w - 10 * gap) / 11;
        for (int i = 0; i < 11; i++) t.Add(new Bx { X = i * (one + gap), Y = y + high, W = one, H = 5, Round = 1.5f, Fill = i < n ? Side(with).Edge : Olr.Edge });
    }

    // the same way ending `by` before its end, so no line shows beside the head's point
    private static float[] Shorter(float[] xy, float by)
    {
        var o = (float[])xy.Clone(); int n = o.Length; float dx = o[n - 2] - o[n - 4], dy = o[n - 1] - o[n - 3], len = (float)Math.Sqrt(dx * dx + dy * dy);
        if (len > by) { o[n - 2] -= dx / len * by; o[n - 1] -= dy / len * by; }
        return o;
    }

    internal static void Draw(IPen p, (float X, float Y)[] dots, bool with, float w, float h)
    {
        Lines(p, w, h, 0.4f);
        if (dots == null) return;
        foreach (var (x, y) in dots) { float cx = w * (0.02f + x * 0.96f), cy = h * y; p.Disc(cx, cy, w * 0.052f, Olr.White, 1); p.Disc(cx, cy, w * 0.04f, Dot(with), 1); }
    }

    // ---- the box at the right --------------------------------------------------------------------------------------------------------------------

    internal sealed class Look
    {
        public bool With;                                   // in possession, or the step after it
        public int[] In, Out;                               // each man's position; Out only without the ball
        public IReadOnlyList<TacticSetupRule.Person> Squad = Array.Empty<TacticSetupRule.Person>();
        public string InName = "", OutName = "";
    }

    internal const float List = 262, KeyHigh = 32;
    internal static Bx Page(Look l, float w, float h)
    {
        var page = new Bx { W = w, H = h, Kids = new() }; h = Math.Min(h, Most + KeyHigh); var covers = TacticSetupRule.Covers(l.In, l.With ? null : l.Out, l.Squad);
        float ph = (float)Math.Floor(Math.Min(h - KeyHigh, (w - List - Between) / Shape)), pw = (float)Math.Floor(ph * Shape);
        Pitch(page.Add(new Bx { Key = "pitch", W = pw, H = ph, Fill = Grass, Round = Olr.Box }), l, covers, pw, ph);
        Marks(page.Add(new Bx { Key = "marks", Y = ph + 10, W = pw, H = KeyHigh - 10 }), l.With, pw);
        var side = page.Add(new Bx { Key = "side", X = pw + Between, W = w - pw - Between, H = h }); Table(side, l, covers, side.W, h);
        return page;
    }

    // The same before a formation is chosen, in the whole box: its name in the bar, and that it is only recommended
    internal const float Bar = 38;
    internal static Bx First(Look l, float w, float h)
    {
        var page = Page(l, w - 32, h - Bar - 28); foreach (var k in page.Kids) { k.X += 16; k.Y += Bar + 14; }
        page.W = w; page.H = h; const string said = "Recommended, not selected"; float wide = Sheet.Wide(said, 12) + 14;
        var top = page.Add(new Bx { Key = "name", X = 16, W = w - 32, H = Bar - 2 });
        top.Add(new Bx { Y = 7, W = w - 32 - wide - 10, H = 23, Text = l.With ? l.InName : l.OutName, Size = 16, Ink = Side(l.With).Word, Bold = true, Narrow = true });
        Sheet.T(top, w - 32 - wide, 10, wide, said, 12, Olr.Soft, false, 1);
        return page;
    }

    private static Bx Heading(Bx p, float y, float w, string s, bool with)
    {
        var t = Sheet.T(p, 0, y, w, s, Olr.SubSize + 2, Side(with).Word, true); t.Narrow = true; return t;
    }

    internal const float Slim = 0.81f;                     // how wide FM's condensed face is of the other, at the most (measured in the game: 0.74 to 0.81)

    // A player in a list, w wide: FM's hover icon and the name, smaller where even the last name alone has no room
    private static void Row(Bx r, float x, float mid, float w, Named p)
    {
        float room = w - Sheet.FaceIcon - 5, wide = Sheet.Wide(Sheet.Fitted(p.Name, room, 13), 13);
        Sheet.Player(r, x, mid, w, p, 0, wide <= room ? 13 : Math.Max(9, 13 * room / wide));
    }

    // How many it is natural to in one place: nobody, one, or somebody behind him too
    private static (uint Ring, uint Fill, uint Ink) Mark(bool known, int n, bool with) =>
        !known ? (Olr.Mute, Olr.Well, Olr.Soft) : n == 0 ? (Olr.Amber, Olr.Well, Olr.Amber) : n == 1 ? (Side(with).Edge, Olr.Well, Olr.White) : (Olr.White, Side(with).Fill, Olr.White);

    private static void Disc(Bx t, float cx, float cy, float d, string text, float size, (uint Ring, uint Fill, uint Ink) m)
    {
        var b = t.Add(new Bx { X = cx - d / 2, Y = cy - d / 2, W = d, H = d, Fill = m.Ring, Round = d / 2 }); float e = d > 20 ? 2 : 1.5f; b.Add(new Bx { X = e, Y = e, W = d - 2 * e, H = d - 2 * e, Fill = m.Fill, Round = d / 2 - e });
        float high = (float)Math.Ceiling(size * 1.4f); if (text != "") Sheet.T(b, 0, (d - high) / 2, d, text, size, m.Ink, true, 0).Narrow = true;
    }

    private static void Pitch(Bx t, Look l, List<TacticSetupRule.Cover> covers, float w, float h)
    {
        const float d = 42; bool known = l.Squad.Any(p => p.Known); int[] at = l.With ? l.In : l.Out;
        (float X, float Y)[] Stand(int[] masks) => Spots.Place(masks).Select(p => (w * (0.02f + p.X * 0.96f), h * (0.035f + p.Y * 0.945f) - 10)).ToArray();
        var from = l.With ? null : Stand(l.In); var to = Stand(at);
        t.Sig = string.Join(",", l.In) + "/" + (l.Out == null ? "" : string.Join(",", l.Out));
        t.Draw = p =>
        {
            Lines(p, w, h, 0.45f);
            for (int i = 0; from != null && i < to.Length; i++)
            {
                if (!Moved(l, i)) continue;
                var a = from[i]; var b = to[i]; float dx = b.X - a.X, dy = b.Y - a.Y, n = (float)Math.Sqrt(dx * dx + dy * dy);
                p.Disc(a.X, a.Y, 8, Side(true).Edge, 0.9f); p.Disc(a.X, a.Y, 6.5f, Side(true).Fill, 1);
                // up the pitch it ends below the position's name, otherwise at its circle
                float end = n - (dy < -30 && Math.Abs(dx) < 40 ? 48 : d / 2 + 4); if (end < 18) continue;
                float ex = a.X + dx / n * end, ey = a.Y + dy / n * end;
                p.Line(a.X + dx / n * 9, a.Y + dy / n * 9, ex - dx / n * 6, ey - dy / n * 6, Way, 1, 2, true); Head(p, a.X, a.Y, ex, ey, 9, Way, 1);
            }
        };
        foreach (var c in covers)
            foreach (int i in c.Places)
            {
                var (cx, cy) = to[i]; int n = TacticSetupRule.Each(c, i); string pos = Spots.Name(at[i]);
                Disc(t, cx, cy, d, known ? n.ToString() : "", 19, Mark(known, n, l.With));
                float wide = Sheet.Wide(pos, 13) + 12; var b = t.Add(new Bx { X = cx - wide / 2, Y = cy + d / 2 + 2, W = wide, H = 20, Fill = Olr.Tile, FillA = 0.94f, Round = Olr.Chip }); Sheet.T(b, 0, 1, wide, pos, 13, Olr.White, false, 0);
                if (known) t.Add(new Bx { X = cx - d / 2, Y = cy - d / 2, W = d, H = d, TipTitle = Title(c), Tip = Tips(c) });
            }
    }

    private static string Title(TacticSetupRule.Cover c) => c.In == c.Out ? $"Natural {Spots.Name(c.In)}" : $"Natural {Spots.Name(c.In)} and {Spots.Name(c.Out)}";
    private static List<(string, string)> Tips(TacticSetupRule.Cover c) => c.Men.Count == 0 ? new() { ("Players", "None") }
        : c.Men.Take(10).Select(p => (p.P.Name, double.IsNaN(p.Stars) ? "" : p.Stars.ToString("0.#", Sheet.Inv) + (p.Stars == 1 ? " star" : " stars"))).ToList();

    // What the circles say, under the pitch
    private static void Marks(Bx t, bool with, float w)
    {
        var all = new[] { (2, "2+", "Two or more"), (1, "1", "One natural player"), (0, "0", "None") }; float size = 13, x = 0;
        float Wide() => all.Sum(a => 26 + Sheet.Wide(a.Item3, size) * Slim) + 24; while (size > 10 && Wide() > w) size -= 0.5f; float gap = Math.Min(28, 12 + (w - Wide()) / 2);
        foreach (var (n, s, said) in all)
        {
            Disc(t, x + 10, 11, 20, s, 11, Mark(true, n, with)); float wide = Sheet.Wide(said, size) * Slim + 1; Sheet.T(t, x + 25, 2, wide, said, size, Olr.Soft).Narrow = true; x += 25 + wide + gap;
        }
    }

    private static bool Moved(Look l, int i) => Spots.Plain(l.In[i]) != Spots.Plain(l.Out[i]);

    // Each position, who it is natural to and how many they are
    private static void Table(Bx t, Look l, List<TacticSetupRule.Cover> covers, float w, float h)
    {
        bool known = l.Squad.Any(p => p.Known); float place = l.With ? 46 : 88, count = 26, room = w - place - count;
        Heading(t, 0, w, l.With ? "Natural cover" : "Natural cover in both positions", l.With);
        if (known) Score(t, 25, w, TacticSetupRule.Filled(covers), l.With); else Sheet.T(t, 0, 28, w, "-", 13, Olr.Mute);
        float y = 84; Sheet.T(t, 0, y, place, l.With ? "Pos." : "In / Out", 12, Olr.Mute); Sheet.T(t, place, y, room, "Natural players", 12, Olr.Mute); y += 22;
        // as many names each as all have room for
        const float line = 21, pad = 9; int Rows(TacticSetupRule.Cover c, int most) => Math.Clamp(c.Men.Count + (c.Short > 0 ? 1 : 0), 1, most);
        int most = 6; while (most > 1 && covers.Sum(c => Rows(c, most) * line + pad) > h - y - 1) most--;
        foreach (var c in covers)
        {
            int rows = Rows(c, most); float high = rows * line + pad; Sheet.Hair(t, 0, y, w);
            var r = t.Add(new Bx { Y = y + 1, W = w, H = high - 1 }); const float mid = pad / 2 + line / 2 - 1; string a = Spots.Name(c.In), b = Spots.Name(c.Out);
            if (l.With) Sheet.T(r, 0, mid - 9, place, a, 13, Side(true).Word, true);
            else if (a == b) Sheet.T(r, 0, mid - 9, place, a, 13, Side(false).Word, true);
            else { float wide = Sheet.Wide(a, 13) + 5; Sheet.T(r, 0, mid - 9, wide, a, 13, Side(true).Word, true); Sheet.T(r, wide, mid - 9, 8, "/", 13, Olr.Mute); Sheet.T(r, wide + 8, mid - 9, place - wide - 8, b, 13, Side(false).Word, true); }
            if (!known) { Sheet.T(r, place, mid - 9, room, "-", 13, Olr.Mute); y += high; continue; }
            int lack = c.Short > 0 && rows > 1 || c.Men.Count == 0 ? 1 : 0, left = rows - lack, shown = c.Men.Count > left && left > 1 ? left - 1 : Math.Min(left, c.Men.Count);
            for (int i = 0; i < shown; i++) Row(r, place, mid + i * line, room - 4, c.Men[i].P);
            if (shown < c.Men.Count && left > 1) { var more = r.Add(new Bx { X = place, Y = mid + shown * line - 10, W = room, H = 20, TipTitle = Title(c), Tip = Tips(c) }); Sheet.T(more, 0, 1, room, $"{c.Men.Count - shown} more", 13, Olr.Soft); }
            if (lack > 0) Sheet.T(r, place, mid + (rows - 1) * line - 9, room, c.Men.Count == 0 ? "None" : $"{c.Short} more needed", 13, Olr.Amber);
            var n = r.Add(new Bx { X = w - count, Y = mid - 10, W = count, H = 20, TipTitle = Title(c), Tip = Tips(c) }); Sheet.T(n, 0, 0, count, c.Men.Count.ToString(), 14, c.Short > 0 ? Olr.Amber : Olr.White, true, 1);
            y += high;
        }
        Sheet.Hair(t, 0, y, w);
    }
}
