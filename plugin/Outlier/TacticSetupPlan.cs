using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// What stands at the right on Create New Tactic (Nathan 25 Dec 14:30 "Build all as drawn": Fm Skin/screens/tactics/setup-v1): the squad in the
// formation with the ball, and in the last step who stands elsewhere without it. As boxes, so it is laid out and tested without FM.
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

    // Beside a formation's pitch: its lines large, what kind it is under them, and at the lower edge how it suits the squad out of eleven.
    // score null: the squad isn't known
    internal static Bx Says(string name, int? score, int? moves, bool with, float w, float h, bool on)
    {
        var page = new Bx { W = w, H = h, Kids = new() }; var t = page.Add(new Bx { Key = "says", W = w, H = h }); var (lines, kind) = TacticSetupRule.Halves(name); uint soft = on ? Olr.Text : Olr.Soft;
        float size = kind == "" && TacticSetupRule.Digits(name).Length == 0 ? 15 : 23; while (size > 13 && Sheet.Wide(lines, size) * Slim > w) size--;
        bool wrap = Sheet.Wide(lines, size) * Slim > w; float high = wrap ? 40 : (float)Math.Ceiling(size * 1.35f);
        t.Add(new Bx { W = w, H = high, Text = lines, Size = size, Ink = Olr.White, Bold = true, Narrow = true, Wrap = wrap });
        if (kind != "") t.Add(new Bx { Y = high - 2, W = w, H = FeedbackPlan.Lines(kind, 13, w) * 18, Text = kind, Size = 13, Ink = soft, Wrap = true });
        if (score is not { } n) return page;
        float y = h - 34; t.Add(new Bx { Y = y, W = w, H = 34, Text = with ? "Best players in position" : "Players in position", Size = 12, Ink = soft, Wrap = true });
        Score(t, 0, y - 44, w, n, with, 25, on); y -= 44;
        if (moves is { } go) { t.Add(new Bx { Y = y - 26, W = w, H = 18, Text = go == 1 ? "1 change" : $"{go} changes", Size = 13, Ink = Olr.White }); }
        return page;
    }

    // "9/11" and under it eleven parts, nine of them full
    private static void Score(Bx t, float x, float y, float w, int n, bool with, float size, bool on)
    {
        float high = (float)Math.Ceiling(size * 1.35f); var ink = Side(with); t.Add(new Bx { X = x, Y = y, W = w, H = high, Text = $"{n}/11", Size = size, Ink = Olr.White, Bold = true, Narrow = true });
        const float gap = 2; float one = (w - 10 * gap) / 11;
        for (int i = 0; i < 11; i++) t.Add(new Bx { X = x + i * (one + gap), Y = y + high, W = one, H = 5, Round = 1.5f, Fill = i < n ? on ? Olr.White : ink.Edge : on ? ink.Edge : Olr.Edge });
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
        public TacticSetupRule.Person[] Men;                // in the same order; null where nobody is there, or nothing was said of the squad yet
        public IReadOnlyList<TacticSetupRule.Person> Squad = Array.Empty<TacticSetupRule.Person>();
        public string Style = "", InName = "", OutName = "";
        public bool Only;                                   // shown before one is chosen: the first formation FM recommends
    }

    internal static Bx Page(Look l, float w, float h)
    {
        var page = new Bx { W = w, H = h, Kids = new() };
        float ph = (float)Math.Floor(Math.Min(Math.Min(h, Most), (w - 210 - Between) / Shape)), pw = (float)Math.Floor(ph * Shape);
        if (l.With) Squad(page.Add(new Bx { Key = "pitch", W = pw, H = ph, Fill = Grass, Round = Olr.Box }), l, pw, ph);
        else Moves(page.Add(new Bx { Key = "pitch", W = pw, H = ph, Fill = Grass, Round = Olr.Box }), l, pw, ph);
        var side = page.Add(new Bx { Key = "side", X = pw + Between, W = w - pw - Between, H = ph });
        if (l.With) Depth(side, l, side.W, ph); else Changes(side, l, side.W, ph);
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

    private static string Who(TacticSetupRule.Person p, int mask) => p == null ? Spots.Name(mask) : p.P.Name;

    // The words under a man: the name whole, with an initial, or the last name alone; then a little smaller; then in FM's condensed face, as on
    // its own markers. Never cut
    internal const float Slim = 0.81f;                     // how wide that face is of the other, at the most (measured in the game: 0.74 to 0.81)
    private static (string Text, float Size, float Wide, bool Slim) Plate(TacticSetupRule.Person p, int mask, float most)
    {
        string name = Who(p, mask), s = name; most -= 8;
        for (int k = 0; k < 3 && Sheet.Wide(s, 13) > most; k++) s = ManagerPlan.Short(name, k);
        float size = 13; while (size > 11 && Sheet.Wide(s, size) > most) size--;
        bool slim = Sheet.Wide(s, size) > most; float k0 = slim ? Slim : 1;
        if (slim) { size = 13; while (size > 11 && Sheet.Wide(s, size) * Slim > most) size--; if (Sheet.Wide(s, size) * Slim > most) size = Math.Max(8, 10.9f * most / (Sheet.Wide(s, 10.9f) * Slim)); }
        return (s, size, Math.Max(30, Sheet.Wide(s, size) * k0) + 8, slim);
    }

    // A player in a list, w wide: FM's hover icon and the name, smaller where even the last name alone has no room
    private static void Row(Bx r, float x, float mid, float w, Named p)
    {
        float room = w - Sheet.FaceIcon - 5, wide = Sheet.Wide(Sheet.Fitted(p.Name, room, 13), 13);
        Sheet.Player(r, x, mid, w, p, 0, wide <= room ? 13 : Math.Max(9, 13 * room / wide));
    }

    // each man's middle on the pitch, and the room his name has: up to the nearest one at his height
    private static (float X, float Y, float Room)[] Stand(int[] masks, float w, float h, float words, float disc)
    {
        var at = Spots.Place(masks); var o = new (float X, float Y, float Room)[at.Length];
        for (int i = 0; i < o.Length; i++) o[i] = (w * (0.02f + at[i].X * 0.96f), h * (0.035f + at[i].Y * 0.945f) - disc / 2, 0);
        for (int i = 0; i < o.Length; i++)
        {
            float edge = 2 * Math.Min(o[i].X, w - o[i].X), room = edge + 12;      // by the touchline the words move in a little, where nobody's are beside them
            for (int j = 0; j < o.Length; j++)
            {
                float down = Math.Abs(o[j].Y - o[i].Y), across = Math.Abs(o[j].X - o[i].X);
                if (j != i && down < words + (across < disc ? 0 : disc / 2)) room = Math.Min(room, Math.Min(across - 3, down < words + 1 ? edge - 6 : edge + 12));
            }
            o[i].Room = Math.Clamp(room, 48, 118);
        }
        return o;
    }

    private static void Name(Bx pitch, TacticSetupRule.Person p, int mask, float cx, float y, float room, float w)
    {
        var (s, size, wide, slim) = Plate(p, mask, room); float x = Math.Clamp(cx - wide / 2, 3, w - wide - 3);
        var b = pitch.Add(new Bx { X = x, Y = y, W = wide, H = 20, Fill = Olr.Tile, FillA = 0.94f, Round = Olr.Chip });
        Sheet.T(b, 0, (20 - (float)Math.Ceiling(size * 1.4f)) / 2, wide, s, size, p == null ? Olr.Second : Olr.White, false, 0).Narrow = slim;
    }

    private static List<(string, string)> About(Look l, TacticSetupRule.Person p, int mask, int? other)
    {
        var o = new List<(string, string)> { (other == null ? "Position" : "In possession", Spots.Name(mask)) };
        if (other is { } b) o.Add(("Out of possession", Spots.Name(b)));
        if (p != null) o.Add(("Natural position", TacticSetupRule.Natural(p, other ?? mask) ? "Yes" : "No"));
        if (p != null && !double.IsNaN(p.Stars)) o.Add(("Current ability", p.Stars.ToString("0.#", Sheet.Inv) + (p.Stars == 1 ? " star" : " stars")));
        return o;
    }

    private static void Squad(Bx t, Look l, float w, float h)
    {
        const float d = 40; var ink = Side(true); t.Draw = p => Lines(p, w, h, 0.45f); t.Sig = "lines";
        var at = Stand(l.In, w, h, 20, d);
        for (int i = 0; i < at.Length; i++)
        {
            var (cx, cy, room) = at[i]; var man = l.Men[i];
            t.Add(new Bx { X = cx - d / 2, Y = cy - d / 2, W = d, H = d, Fill = Off(man, l.In[i]) ? Olr.Amber : ink.Edge, Round = d / 2 });
            t.Add(new Bx { X = cx - d / 2 + 2, Y = cy - d / 2 + 2, W = d - 4, H = d - 4, Fill = Olr.Well, Round = d / 2 - 2 });
            if (man != null) t.Add(new Bx { X = cx - d / 2 + 2, Y = cy - d / 2 + 2, W = d - 4, H = d - 4, Face = man.P });
            Name(t, man, l.In[i], cx, cy + d / 2 + 2, room, w);
            if (man != null) t.Add(new Bx { X = cx - d / 2, Y = cy - d / 2, W = d, H = d, TipTitle = man.P.Name, Tip = About(l, man, l.In[i], null) });
        }
    }

    // he stands where he doesn't play
    private static bool Off(TacticSetupRule.Person p, int mask) => p != null && !TacticSetupRule.Natural(p, mask);
    // what the amber rings are, where there is one; gives the height it took
    private static float Rings(Bx t, float y, float w)
    {
        var o = t.Add(new Bx { X = 1, Y = y + 4, W = 12, H = 12, Fill = Olr.Amber, Round = 6 }); o.Add(new Bx { X = 2, Y = 2, W = 8, H = 8, Fill = Olr.Well, Round = 4 });
        Sheet.T(t, 19, y + 1, w - 19, "Not a natural position", 13, Olr.Soft).Narrow = true; return 22;
    }

    private static int[] Order(int[] masks) => Enumerable.Range(0, masks.Length).OrderBy(i => Spots.Order(masks[i])).ToArray();

    // How the formation suits the squad, which of the best have no place in it, and for each position who plays there and how many can
    private static void Depth(Bx t, Look l, float w, float h)
    {
        const float place = 35, dot = 8, apart = 11; float dots = TacticSetupRule.MostDepth * apart - (apart - dot), y = 0;
        bool known = l.Men.Any(m => m != null); var (fit, left) = TacticSetupRule.Suits(l.Men, l.In, l.Squad);
        Heading(t, 0, w, "Best players in position", true);
        if (known) Score(t, 0, 25, w, fit, true, 28, false); else Sheet.T(t, 0, 28, w, "-", 13, Olr.Mute);
        y = 82; Sheet.T(t, 0, y, w, "Best players without a place", 12, Olr.Mute); y += 21; int most = h > 700 ? 3 : 2;
        if (left.Count == 0) { Sheet.T(t, 0, y + 2, w, known ? "None" : "-", 13, Olr.White); y += 25; }
        foreach (var p in left.Take(left.Count > most ? most - 1 : most))
        {
            var r = t.Add(new Bx { Y = y, W = w, H = 25 }); Row(r, 0, 12.5f, w - 40, p.P); Sheet.T(r, w - 38, 3, 38, Spots.Name(p.Best), 13, Olr.Soft, false, 1); y += 25;
        }
        if (left.Count > most)
        {
            var more = t.Add(new Bx { Y = y, W = w, H = 22, TipTitle = "Best players without a place", Tip = left.Skip(most - 1).Take(8).Select(p => (p.P.Name, Spots.Name(p.Best))).ToList() });
            Sheet.T(more, 0, 2, w, $"{left.Count - most + 1} more", 13, Olr.Soft); y += 25;
        }
        y += 14; Heading(t, y, w, "Squad depth", true); y += 27;
        Sheet.T(t, 0, y, place, "Pos.", 12, Olr.Mute); Sheet.T(t, place, y, w - place - dots - 4, "Player", 12, Olr.Mute); Sheet.T(t, w - dots - 4, y, dots + 4, "Depth", 12, Olr.Mute, false, 1); y += 22;
        bool off = Enumerable.Range(0, l.In.Length).Any(i => Off(l.Men[i], l.In[i])); float row = Math.Min(40, (h - y - (off ? 28 : 2)) / l.In.Length);
        foreach (int i in Order(l.In))
        {
            int mask = l.In[i]; var man = l.Men[i]; int deep = TacticSetupRule.Depth(l.Squad, mask);
            Sheet.Hair(t, 0, y - 1, w);
            var r = t.Add(new Bx { Y = y, W = w, H = row - 1 });
            Sheet.T(r, 0, row / 2 - 9, place, Spots.Name(mask), 13, Olr.Soft);
            if (man != null) Row(r, place, row / 2, w - place - dots - 6, man.P);
            else Sheet.T(r, place, row / 2 - 9, w - place - dots - 8, l.Squad.Count > 0 ? "No player" : "-", 13, Olr.Mute);
            var box = r.Add(new Bx { X = w - dots, Y = row / 2 - 10, W = dots, H = 20 });
            for (int k = 0; k < TacticSetupRule.MostDepth; k++) box.Add(new Bx { X = k * apart, Y = 10 - dot / 2, W = dot, H = dot, Round = dot / 2, Fill = k < deep ? Side(true).Edge : Olr.Edge });
            var can = l.Squad.Where(p => p.Known && (p.Can & Spots.Plain(mask)) != 0).OrderByDescending(p => TacticSetupRule.Worth(p, mask)).Take(6).ToList();
            if (can.Count > 0) { box.TipTitle = $"Can play {Spots.Name(mask)}"; box.Tip = can.Select(p => (p.P.Name, double.IsNaN(p.Stars) ? "" : p.Stars.ToString("0.#", Sheet.Inv) + (p.Stars == 1 ? " star" : " stars"))).ToList(); }
            y += row;
        }
        Sheet.Hair(t, 0, y - 1, w); if (off) Rings(t, y + 4, w);
    }

    private static bool Moved(Look l, int i) => Spots.Name(l.In[i]) != Spots.Name(l.Out[i]);

    private static void Moves(Bx t, Look l, float w, float h)
    {
        const float d = 26; var with = Side(true); var none = Side(false);
        var from = Stand(l.In, w, h, 20, d); var to = Stand(l.Out, w, h, 20, d);
        var go = Enumerable.Range(0, to.Length).Where(i => Moved(l, i)).ToArray();
        t.Sig = string.Join(",", l.In) + "/" + string.Join(",", l.Out);
        t.Draw = p =>
        {
            Lines(p, w, h, 0.45f);
            foreach (int i in go)
            {
                var a = from[i]; var b = to[i]; float dx = b.X - a.X, dy = b.Y - a.Y, n = (float)Math.Sqrt(dx * dx + dy * dy);
                p.Disc(a.X, a.Y, 10, with.Edge, 0.9f); p.Disc(a.X, a.Y, 8.5f, with.Fill, 1);
                if (n < 34) continue;
                // up the pitch it ends below the man's name, otherwise at his circle
                float end = n - (dy < -30 && Math.Abs(dx) < 50 ? 42 : 17); if (end < 20) continue;
                float ex = a.X + dx / n * end, ey = a.Y + dy / n * end;
                p.Line(a.X + dx / n * 11, a.Y + dy / n * 11, ex - dx / n * 6, ey - dy / n * 6, Way, 1, 2, true); Head(p, a.X, a.Y, ex, ey, 9, Way, 1);
            }
        };
        for (int i = 0; i < to.Length; i++)
        {
            var (cx, cy, room) = to[i]; var man = l.Men[i];
            var b = t.Add(new Bx { X = cx - d / 2, Y = cy - d / 2, W = d, H = d, Fill = Off(man, l.Out[i]) ? Olr.Amber : Way, Round = d / 2 });
            b.Add(new Bx { X = 2, Y = 2, W = d - 4, H = d - 4, Fill = none.Fill, Round = d / 2 - 2 });
            Name(t, man, l.Out[i], cx, cy + d / 2 + 2, room, w);
            t.Add(new Bx { X = cx - d / 2, Y = cy - d / 2, W = d, H = d, TipTitle = Who(man, l.Out[i]), Tip = About(l, man, l.In[i], l.Out[i]) });
        }
    }

    // The key, who changes position, and the tactic as chosen
    private static void Changes(Bx t, Look l, float w, float h)
    {
        const float pos = 39, last = 158; float y = 0; bool known = l.Men.Any(m => m != null);
        Heading(t, y, w, "Players in position", false);
        if (known) Score(t, 0, 25, w, TacticSetupRule.Own(l.Men, l.Out), false, 28, false); else Sheet.T(t, 0, 28, w, "-", 13, Olr.Mute);
        y = 78; float half = w * 0.44f, key = 13; while (key > 10 && Sheet.Wide("Out of possession", key) * Slim > w - half - 18) key -= 0.5f;
        foreach (bool with in new[] { true, false })
        {
            var ink = Side(with); float x = with ? 0 : half; var o = t.Add(new Bx { X = x + 1, Y = y + 4, W = 12, H = 12, Fill = with ? ink.Edge : Way, Round = 6 });
            o.Add(new Bx { X = 1.5f, Y = 1.5f, W = 9, H = 9, Fill = ink.Fill, Round = 4.5f }); Sheet.T(t, x + 18, y + 1, (with ? half : w - half) - 18, with ? "In possession" : "Out of possession", key, Olr.Soft).Narrow = true;
        }
        y += 22; if (Enumerable.Range(0, l.Out.Length).Any(i => Off(l.Men[i], l.Out[i]))) y += Rings(t, y, w);
        y += 10; Heading(t, y, w, "Position changes", false); y += 27;
        var go = Order(l.In).Where(i => Moved(l, i)).ToArray();
        if (go.Length == 0) Sheet.T(t, 0, y, w, "None", 13, Olr.Soft);
        else
        {
            Sheet.T(t, 0, y, w - 2 * pos, "Player", 12, Olr.Mute); Sheet.T(t, w - 2 * pos, y, pos, "In", 12, Olr.Mute); Sheet.T(t, w - pos, y, pos, "Out", 12, Olr.Mute); y += 22;
            float row = Math.Clamp((h - last - 14 - y) / go.Length, 19, 38);
            foreach (int i in go)
            {
                Sheet.Hair(t, 0, y - 1, w); var r = t.Add(new Bx { Y = y, W = w, H = row - 1 });
                if (l.Men[i] != null) Row(r, 0, row / 2, w - 2 * pos - 4, l.Men[i].P); else Sheet.T(r, 0, row / 2 - 9, w - 2 * pos - 6, "-", 13, Olr.Mute);
                Sheet.T(r, w - 2 * pos, row / 2 - 9, pos, Spots.Name(l.In[i]), 13, Side(true).Word); Sheet.T(r, w - pos, row / 2 - 9, pos, Spots.Name(l.Out[i]), 13, Side(false).Word);
                y += row;
            }
        }
        y = h - last; Sheet.Hair(t, 0, y - 8, w, 0.12f); Heading(t, y, w, "New tactic", false); y += 28;
        foreach (var (what, name) in new[] { ("Tactical style", l.Style), ("In possession", l.InName), ("Out of possession", l.Only ? "Not selected" : l.OutName) })
        {
            float size = 14; while (size > 11 && Sheet.Wide(name, size) > w) size--;
            Sheet.T(t, 0, y, w, what, 12, Olr.Mute); Sheet.T(t, 0, y + 17, w, Sheet.Or(name), size, Olr.White); y += 43;
        }
    }
}
