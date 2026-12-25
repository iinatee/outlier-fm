using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

// The tab "Outlier" in FM's Preferences: what goes where. After 0.30 (Nathan 25 Dec 2026 13:57, on the drawing screens/colour-themes/v1); in
// boxes, with seven ready-made colour sets and a second page, after 0.32 (15:50 "Box things off a bit and explore what other options can be
// put there"; 15:58 on the drawings v2: "The lot looks good ... feels professional throughout - without feeling like a chore").
// Sorted by what a setting does before 0.33 (17:30 "you need to put the colours with the colours, display settings with the display").
//   Colours: the themes, and everything else that colours the skin: six boxes, each a picture, a line and a choice.
//   Rating colours: the ready-made sets, the limits and colours of attributes and percentiles, and a player as an example.
//   Display: how things are shown, no colours: six boxes of the same kind. Outlier screens opens a list of its own.
// PrefPage puts it into FM's window and does what is clicked. No Unity or FM types here.
//
// What a click says (Bx.Do): "page:1", "theme:pine", "bar:club", "tint:screen", "scale:pct", "look:clear", "mine", "step:5",
// "swatch:3" (from 0; -1: the set's own), "limit:5:-1", "numbers:box", "pitch:grass", "accent:blue", "rows:tall", "behind:fade", "motion:off", "menurate:144", "matchrate:60",
// "slots:save", "slot:2", "screen:HomePage", "screens", "reset".
internal static class PrefPlan
{
    internal const string Tab = "Outlier";

    internal const int Colours = 0, Rating = 1, Shown = 2, List = 3;      // the pages; the last is the list of Outlier's screens

    internal sealed class State
    {
        public int Page;                         // one of the four below
        public bool BarClub, Tint, Screen;       // the top bar in club colour; the tint, and whether it is the club's on screen
        public bool Percent;                     // which scale the third column shows
        public int Step = -1;                    // the step whose colour is being picked
        public bool Sure;                        // Reset was pressed once
        public string Slots = "load";            // what a click on a saved look does: load, save, clear
        public uint? Club;                       // your club's colour
        public Func<string, bool> Shows = _ => true; public bool Waiting;     // which screens are Outlier's from the next start; and whether that is a change
        internal Scale.Ramp Ramp => Percent ? Scale.Percentiles : Scale.Attributes;
    }

    // FM's own words for its eight bands of attributes, from the highest
    internal static readonly string[] Words = { "Elite", "Outstanding", "Very good", "Good", "Average", "Competent", "Reasonable", "Unsuited" };

    private const uint Page = Olr.Deep, Quiet = Olr.Bar, Rim = Olr.Edge, Strong = Olr.EdgeStrong, Word = Olr.Text, Second = Olr.Soft,
        On = Olr.Action, Lift = Olr.Lifted, Pure = Olr.White;
    internal const uint Mark = Olr.Accent;

    // The least room it is laid out for; with less it is drawn smaller (Zoom), down to Least
    internal const float MinW = 1240, MinH = 560, Least = 0.55f;
    internal static float Zoom(float w, float h) => Math.Min(1, Math.Min(w / MinW, h / MinH));
    private const float TopH = 32, Gap = 12, In = 12;

    internal static Bx Make(float w, float h, State s)
    {
        float k = Zoom(w, h);
        w /= k; h /= k;
        var page = new Bx { W = w, H = h };
        Top(page.Add(new Bx { Key = "top", W = w, H = TopH, Sig = Now }), w, s);
        float y = TopH + Gap, bh = h - y;
        if (s.Page == List) Screens(page, y, w, bh, s);
        else if (s.Page == Shown) Settings(page, y, w, bh, s);
        else if (s.Page == Rating) Ratings(page, y, w, bh, s);
        else Skin(page, y, w, bh, s);
        return page.Zoom(k);
    }

    private static float Whole(float v) => (float)Math.Floor(v);
    // Everything of it is made again with another theme, for its pictures are not the theme's
    private static string Now => $"{Theme.Version} {Theme.ClubSet.Key} {Scale.Version} {Display.Version}";

    private static Bx Box(Bx page, string key, float x, float y, float w, float h, string title) { var t = TileAt(page, key, x, y, w, h, title); t.Sig = Now; return t; }

    // As many lines as it needs, y is where what follows begins
    private static float Say(Bx t, float y, float w, string s, uint ink = Second)
    {
        float h = ReportPlan.High(ReportPlan.Lines(s, 13, w), 13);
        t.Add(new Bx { X = In, Y = y, W = w, H = h, Text = s, Size = 13, Ink = ink, Wrap = true });
        return y + h + 8;
    }

    private static Bx Button(Bx t, float x, float y, float w, float h, string text, string act)
    {
        var b = t.Add(new Bx { X = x, Y = y, W = w, H = h, Fill = Quiet, Edge = Strong, Round = 4, Do = act, Lit = true, Hot = Lift });
        T(b, 0, Whole((h - 2 - 19) / 2), w - 2, text, 13, Word, false, 0);
        return b;
    }

    // Two or three words of which one is chosen
    private static float Choice(Bx t, float x, float y, float w, float h, int on, params (string Text, string Do)[] of)
    {
        var box = t.Add(new Bx { X = x, Y = y, W = w, H = h, Fill = Olr.Tile, Edge = Strong, Round = 4 });
        float one = Whole((w - 2) / of.Length);
        for (int i = 0; i < of.Length; i++)
        {
            float cw = i < of.Length - 1 ? one : w - 2 - one * i;
            var c = box.Add(new Bx { X = i * one, W = cw, H = h - 2, Fill = i == on ? On : null, Round = 3 });
            if (i != on) { c.Do = of[i].Do; c.Lit = true; c.Hot = Lift; }
            T(c, 0, Whole((h - 2 - 19) / 2), cw, of[i].Text, 13, i == on ? Pure : Second, i == on, 0);
        }
        return y + h;
    }
    private static float Choice(Bx t, float x, float y, float w, float h, Display.Setting s, string act) =>
        Choice(t, x, y, w, h, Array.FindIndex(s.Of, o => o.Key == s.Now), s.Of.Select(o => (o.Name, act + ":" + o.Key)).ToArray());

    private static void Top(Bx t, float w, State s)
    {
        const float tabs = 360;
        Choice(t, 0, 0, tabs, TopH, Math.Min(s.Page, Shown), ("Colours", "page:0"), ("Rating colours", "page:1"), ("Display", "page:2"));
        if (s.Page == List)
        {
            Button(t, tabs + 12, 0, 80, TopH, "Back", "page:2");
            T(t, tabs + 108, 7, 420, "Changes apply when FM is next started.", 13, s.Waiting ? Pure : Second, s.Waiting);
        }
        const float bw = 170;
        Button(t, w - bw, 0, bw, TopH, s.Sure ? "Press again to reset" : s.Page == List ? "Outlier everywhere" : "Reset this page", "reset");
    }

    // ---- the themes ----------------------------------------------------------------------------------------------------------------

    private static void Themes(Bx t, float w, float h)
    {
        const int across = 3; const float gap = 8, foot = 30;
        float iw = w - 2 * In, y = Say(t, HeadH + 8, iw, "Panels, buttons and menus");
        int rows = (Theme.All.Length + across - 1) / across;
        float cw = Whole((iw - (across - 1) * gap) / across), ch = Math.Min(176, Whole((h - y - In - (rows - 1) * gap) / rows));
        for (int i = 0; i < Theme.All.Length; i++)
        {
            var set = Theme.All[i]; bool on = Theme.Choice == set.Key;
            var card = t.Add(new Bx { X = In + i % across * (cw + gap), Y = y + i / across * (ch + gap), W = cw, H = ch, Fill = on ? On : Quiet, Edge = on ? Mark : Rim, Round = 6 });
            if (!on) { card.Do = "theme:" + set.Key; card.Lit = true; card.Hot = Lift; }
            var of = set.Neutral == null ? Theme.ClubSet : set;
            float pw = cw - 12, ph = ch - 2 - 5 - foot;
            card.Add(new Bx { X = 5, Y = 5, W = pw, H = ph, Draw = p => Small(p, pw, ph, of), Sig = of.Key });
            T(card, 8, ch - foot + 4, cw - 14, set.Name, 13, on ? Pure : Word, on);
        }
    }

    // A page in the theme's colours: the bar, the list down the left, two panels
    private static void Small(IPen p, float w, float h, Theme.Set s)
    {
        uint N(int i) => Theme.Raw(s.Neutral[i]); uint A(int i) => Theme.Raw(s.Accent[i]);
        float u = h / 60, bar = 8 * u, left = 0.17f * w;
        p.Rect(0, 0, w, h, N(0), 1); p.Rect(0, 0, w, bar, N(2), 1); p.Rect(w - 28 * u, 2 * u, 25 * u, 4 * u, A(3), 1);
        p.Rect(0, bar, left, h - bar, N(1), 1); p.Rect(0, bar + 5 * u, left, 5 * u, A(1), 1);
        for (int i = 0; i < 5; i++) p.Rect(4 * u, bar + (6.2f + i * 7.5f) * u, left * (i == 0 ? 0.62f : 0.5f - i % 2 * 0.1f), 2.2f * u, i == 0 ? N(9) : N(7), 1);
        float x = left + 6 * u, pw = (w - x - 12 * u) / 2, y = bar + 6 * u, ph = h - y - 6 * u;
        for (int i = 0; i < 2; i++, x += pw + 6 * u)
        {
            p.Rect(x, y, pw, ph, N(5), 1); p.Rect(x + 1, y + 1, pw - 2, ph - 2, N(1), 1); p.Rect(x + 1, y + 1, pw - 2, 8 * u, N(2), 1);
            p.Rect(x + 4 * u, y + 3.6f * u, pw * 0.4f, 2.6f * u, A(5), 1);
            p.Rect(x + 4 * u, y + 13.5f * u, pw * (i == 0 ? 0.76f : 0.6f), 2.6f * u, N(9), 1);
            if (i == 0) { p.Rect(x + 4 * u, y + 20 * u, pw * 0.6f, 2.4f * u, N(8), 1); p.Rect(x + 4 * u, y + 26 * u, pw * 0.42f, 2.4f * u, N(7), 1); }
            else p.Rect(x + 1, y + 20 * u, pw - 2, 7 * u, A(2), 1);
        }
    }

    // ---- Colours -------------------------------------------------------------------------------------------------------------------

    private static void Skin(Bx page, float y, float w, float h, State s)
    {
        float a = Whole(w * 0.31f), left = a + Gap;
        Themes(Box(page, "themes", 0, y, a, h, "Colour theme"), a - 2, h - 2);
        var g = new Grid(page, left, y, w - left, h, 3);
        var b = g.Next("accent", "Highlight colour", "Headings, buttons and picked rows, on any theme"); Highlights(b.Pic, b.W, b.H);
        Choice(b.T, In, b.Foot, b.W, 34, Theme.Accent == null ? 0 : 1, ("Theme", "accent:theme"), ("Own colour", "accent:blue"));
        b = g.Next("bar", "Top bar", "The bar at the top of every screen"); Bars(b.Pic, b.W, b.H, s);
        Choice(b.T, In, b.Foot, b.W, 34, s.BarClub ? 1 : 0, ("Theme", "bar:theme"), ("Your club", "bar:club"));
        b = g.Next("pitch", "Pitch colour", "Tactics, roles and line-ups"); Pitches(b.Pic, b.W, b.H);
        Choice(b.T, In, b.Foot, b.W, 34, Array.FindIndex(Theme.Pitches, p => p.Key == Theme.Pitch), Theme.Pitches.Select(p => (p.Name, "pitch:" + p.Key)).ToArray());
        b = g.Next("behind", "Page background", "The page behind the panels"); Behind(b.Pic, b.W, b.H, s); Choice(b.T, In, b.Foot, b.W, 34, Display.Behind, "behind");
        b = g.Next("tint", "Club tint", "A little of your club's colour, or of the club on screen"); Tints(b.Pic, b.W, b.H, s);
        Choice(b.T, In, b.Foot, b.W, 34, !s.Tint ? 0 : s.Screen ? 2 : 1, ("Off", "tint:off"), ("Your club", "tint:yours"), ("On screen", "tint:screen"));
        b = g.Next("looks", "Saved looks", "Everything on this page, and the rating colours"); Looks(b.Pic, b.W, b.H, s);
        Choice(b.T, In, b.Foot, b.W, 34, Array.IndexOf(Modes, s.Slots), ("Load", "slots:load"), ("Save", "slots:save"), ("Clear", "slots:clear"));
    }

    // Boxes in two rows, each with a picture, a line and a choice at the foot
    private sealed class Grid
    {
        private readonly Bx _page; private readonly float _x, _y, _w, _h; private readonly int _across; private int _n;
        public Grid(Bx page, float x, float y, float w, float h, int across) { _page = page; _x = x; _y = y; _across = across; _w = Whole((w - (across - 1) * Gap) / across); _h = Whole((h - Gap) / 2); }
        public (Bx T, Bx Pic, float W, float H, float Foot) Next(string key, string title, string about)
        {
            var t = Box(_page, key, _x + _n % _across * (_w + Gap), _y + _n / _across * (_h + Gap), _w, _h, title); _n++;
            float iw = _w - 2 - 2 * In, foot = _h - 2 - In - 34, ph = Math.Min(230, foot - 6 - ReportPlan.High(2, 13) - 8 - HeadH - 10);
            var pic = t.Add(new Bx { X = In, Y = HeadH + 10, W = iw, H = ph, Fill = Page, Round = 5, Clip = true });
            Say(t, HeadH + 10 + ph + 8, iw, about);
            return (t, pic, iw, ph, foot);
        }
    }

    // Two screens, the bar in the theme's colour and in the club's
    private static void Bars(Bx t, float w, float h, State s) => Draw(t, w, h, p =>
    {
        float cw = (w - 40) / 2, ch = h - 16;
        for (int c = 0; c < 2; c++)
        {
            float x = 10 + c * (cw + 20), bar = Whole(ch * 0.2f), y = 8;
            p.Rect(x, y, cw, ch, Olr.Edge, 1); p.Rect(x + 1, y + 1, cw - 2, ch - 2, Olr.Tile, 1);
            p.Rect(x + 1, y + 1, cw - 2, bar, c == 0 ? Olr.Lifted : Theme.Raw(s.Club ?? Theme.ClubSet.Accent[3]), 1);
            for (int i = 0; i < 3; i++) p.Rect(x + 8 + i * cw * 0.2f, y + bar / 2, cw * 0.13f, 2, Olr.White, 0.9f);
            p.Rect(x + 1, y + 1 + bar, cw * 0.2f, ch - 2 - bar, Olr.Deep, 1);
            for (int i = 0; i < 3; i++) p.Rect(x + cw * 0.28f, y + bar + 10 + i * 9, cw * (0.6f - 0.12f * i), 3, Olr.Soft, 0.7f);
        }
    }, "bars" + s.Club);

    // The page without it, with your club's, with another's
    private static void Tints(Bx t, float w, float h, State s) => Draw(t, w, h, p =>
    {
        float cw = (w - 40) / 3; uint club = s.Club ?? Theme.ClubSet.Accent[3], other = club >> 16 > (club & 0xFF) ? 0x1E5AD6u : 0xD6251Eu;
        for (int c = 0; c < 3; c++) Screen(p, 10 + c * (cw + 10), 8, cw, h - 16, c == 0 ? Olr.Deep : Theme.Raw(Theme.Tinted(c == 1 ? club : other)));
    }, "tints" + s.Club);

    // A panel on its page, with an edge round both
    private static void Screen(IPen p, float x, float y, float cw, float ch, uint? ground)
    {
        if (ground is { } g) p.Rect(x, y, cw, ch, g, 1);
        float px = x + cw * 0.22f, pw = cw * 0.56f, py = y + ch * 0.28f, ph = ch * 0.44f;
        p.Rect(px, py, pw, ph, Olr.Edge, 1); p.Rect(px + 1, py + 1, pw - 2, ph - 2, Olr.Tile, 1);
        foreach (var (a, b, d, e) in new[] { (x, y, cw, 1f), (x, y + ch - 1, cw, 1f), (x, y, 1f, ch), (x + cw - 1, y, 1f, ch) }) p.Rect(a, b, d, e, Olr.Edge, 1);
    }

    // ---- the ratings' colours ------------------------------------------------------------------------------------------------------

    private static readonly int[] Marks = { 3, 8, 11, 14, 17, 20 }, Shares = { 8, 35, 52, 82, 95 };

    private static void Ratings(Bx page, float y, float w, float h, State s)
    {
        float a = Whole(w * 0.31f), b = Whole(w * 0.38f), c = w - 2 * Gap - a - b; var r = s.Ramp;
        Sets(Box(page, "sets", 0, y, a, h, "Colour sets"), a - 2, h - 2, s, r);
        var t = Box(page, "limits", a + Gap, y, b, h, "Limits and colours");
        Choice(t, b - 2 - 220 - 6, 5, 220, HeadH - 10, s.Percent ? 1 : 0, ("Attributes", "scale:attr"), ("Percentiles", "scale:pct"));
        Limits(t, b - 2, h - 2, s, r);
        float x = w - c;
        if (s.Step >= 0) Swatches(Box(page, "pick", x, y, c, h, "Colour for " + r.Names[s.Step]), c - 2, s, r);
        else Example(Box(page, "example", x, y, c, h, s.Percent ? "Example player, percentiles" : "Example player"), c - 2, h - 2, s, r);
    }

    private static void Sets(Bx t, float w, float h, State s, Scale.Ramp r)
    {
        const float gap = 8; const int across = 2;
        float iw = w - 2 * In, y = Say(t, HeadH + 8, iw, "Attributes, percentiles, match ratings, form and condition"), cw = Whole((iw - gap) / across);
        int rows = (Scale.Presets.Length + across) / across; float ch = Math.Min(130, Whole((h - y - In - (rows - 1) * gap) / rows)), more = Math.Max(0, Whole((ch - 76) / 4));
        for (int n = 0; n <= Scale.Presets.Length; n++)
        {
            var set = n < Scale.Presets.Length ? Scale.Presets[n] : null;
            bool on = set == null ? r.Edited : r.Base == set && !r.Edited;
            var rgb = set?.Rgb ?? (r.Edited ? Enumerable.Range(0, Scale.Steps).Select(r.Plain).ToArray() : r.MineRgb());
            var c = t.Add(new Bx { X = In + n % across * (cw + gap), Y = y + n / across * (ch + gap), W = cw, H = ch, Fill = on ? On : rgb == null ? null : Quiet, Edge = on ? Mark : rgb == null ? Strong : Rim, Round = 6 });
            T(c, 9, 6 + more, cw - 14, set?.Name ?? "My own", 13, on ? Pure : Word, on);
            if (rgb == null) { c.Add(new Bx { X = 9, Y = 27 + more, W = cw - 18, H = 41, Text = "Change a colour in the list", Size = 12, Ink = Second, Wrap = true }); continue; }
            if (!on) { c.Do = set == null ? "mine" : "look:" + set.Key; c.Lit = true; c.Hot = Lift; }
            Strip(c, 9, 29 + 1.5f * more, cw - 20, 8, rgb);
            var plate = c.Add(new Bx { X = 9, Y = 43 + 2 * more, W = cw - 20, H = 24 + more, Fill = Page, Round = 4 });
            var nums = s.Percent ? Shares : Marks; float one = (cw - 20) / nums.Length;
            for (int i = 0; i < nums.Length; i++) plate.Add(new Bx { X = i * one, Y = 2 + more / 2, W = one, H = 20, Text = nums[i].ToString(Inv), Size = 14, Bold = true, Align = 0, Ink = Theme.Raw(rgb[r.Step(nums[i])]) });
        }
    }

    private static void Strip(Bx t, float x, float y, float w, float h, uint[] rgb)
    {
        float one = w / rgb.Length;
        t.Add(new Bx { X = x, Y = y, W = w, H = h, Draw = p => { for (int i = 0; i < rgb.Length; i++) p.Rect(i * one, 0, one - 1, h, Theme.Raw(rgb[i]), 1); }, Sig = string.Join(",", rgb) });
    }

    private static void Limits(Bx t, float w, float h, State s, Scale.Ramp r)
    {
        bool attr = !s.Percent; const float chip = 40, sign = 26, top = HeadH + 5, num = 62; float row = Math.Min(60, Whole((h - top - 5) / Scale.Steps)), iw = w - 22;
        for (int n = 0; n < Scale.Steps; n++)
        {
            int step = Scale.Steps - 1 - n; float y = top + n * row, mid = Whole((row - 19) / 2);
            if (n > 0) t.Add(new Bx { X = 11, Y = y, W = iw, H = 1, Fill = Rim, FillA = 0.6f });
            float right = 11 + iw - chip - 12, left = right - 2 * sign - num;
            if (attr)
            {
                T(t, 11, y + mid, left - 15, Words[n], 13, Word);
                T(t, left + sign, y + mid, num, r.Names[step], 13, Word, true, 0);
                if (step > 0) foreach (int by in new[] { -1, 1 })
                {
                    bool can = r.CanLimit(step, by);
                    var b = t.Add(new Bx { X = by < 0 ? left : right - sign, Y = y + Whole((row - 26) / 2) + 1, W = sign, H = 26, Round = 4 });
                    if (can) { b.Do = $"limit:{step}:{by}"; b.Lit = true; b.Hot = Lift; }
                    b.Add(new Bx { W = sign, H = 26, Draw = p => { p.Rect(8, 12, 10, 2, can ? Word : Strong, 1); if (by > 0) p.Rect(12, 8, 2, 10, can ? Word : Strong, 1); }, Sig = can ? "1" : "0" });
                }
            }
            else T(t, 11, y + mid, w - 80, r.Names[step], 13, Word);
            bool open = s.Step == step; uint c = Theme.Raw(r.Plain(step));
            t.Add(new Bx { X = 11 + iw - chip, Y = y + Whole((row - 20) / 2) + 1, W = chip, H = 20, Fill = c, Edge = open ? Pure : Page, Round = 4, Do = "step:" + step, Lit = true, Hot = c, HotEdge = Pure });
        }
    }

    // Six across, in the example's place, while a step's own colour is picked
    private static void Swatches(Bx t, float w, State s, Scale.Ramp r)
    {
        const int across = 6; const float gap = 6, h = 40; float iw = w - 22, one = Whole((iw - (across - 1) * gap) / across), y = HeadH + In;
        for (int k = 0; k < Scale.Swatches.Length; k++)
        {
            bool on = r.Own(s.Step) == k; uint c = Theme.Raw(Scale.Swatches[k]);
            t.Add(new Bx { X = 11 + k % across * (one + gap), Y = y + k / across * (h + gap), W = one, H = h, Fill = c, Edge = on ? Pure : Page, Round = 4, Do = "swatch:" + k, Lit = true, Hot = c, HotEdge = Pure });
        }
        y += 4 * (h + gap) + 8; float half = Whole((iw - 8) / 2);
        if (r.Own(s.Step) >= 0) Button(t, 11, y, half, 32, "Undo colour", "swatch:-1");
        Button(t, 11 + iw - half, y, half, 32, "Done", "step:" + s.Step);
    }

    private static readonly (string Name, int V)[] Player =
    {
        ("Finishing", 17), ("Dribbling", 15), ("First touch", 14), ("Passing", 13), ("Tackling", 8), ("Heading", 6), ("Composure", 16),
        ("Vision", 12), ("Work rate", 20), ("Pace", 18), ("Strength", 10), ("Stamina", 11), ("Marking", 4), ("Teamwork", 9),
    };
    private static readonly (string Name, int V)[] Figures =
    {
        ("Goals", 100), ("Shots", 92), ("Assists", 78), ("Passes", 64), ("Tackles", 48), ("Headers", 33), ("Crosses", 12),
        ("xG", 95), ("xA", 81), ("Dribbles", 70), ("Pressures", 55), ("Blocks", 41), ("Clearances", 22), ("Fouls", 8),
    };

    private static void Example(Bx t, float w, float h, State s, Scale.Ramp r)
    {
        const float top = HeadH + 5, col = 18; float num = s.Percent ? 34 : 28; var of = s.Percent ? Figures : Player; float iw = w - 22, cw = Whole((iw - col) / 2), foot = s.Percent ? 30 : 54, row = Math.Min(54, Whole((h - top - foot - 12) / 7));
        for (int i = 0; i < of.Length; i++)
        {
            float x = 11 + i / 7 * (cw + col), y = top + i % 7 * row, mid = Whole((row - 19) / 2);
            if (i % 7 > 0) t.Add(new Bx { X = x, Y = y, W = cw, H = 1, Fill = Rim, FillA = 0.6f });
            T(t, x, y + mid, cw - num, of[i].Name, 13, Word);
            T(t, x + cw - num, y + mid - 1, num, of[i].V.ToString(Inv), 14, Theme.Raw(r.Plain(r.Step(of[i].V))), true, 1);
        }
        float ry = h - foot - 4;
        if (s.Percent)
        {
            // each step as long as what it covers
            var plain = Enumerable.Range(0, Scale.Steps).Select(r.Plain).ToArray(); var from = r.From.ToArray();
            t.Add(new Bx { X = 11, Y = ry + 6, W = iw, H = 14, Sig = string.Join(",", plain), Draw = p => { for (int i = 0; i < plain.Length; i++) { float a = from[i] * 0.95f / 100 * iw, b = i < 7 ? from[i + 1] * 0.95f / 100 * iw : iw; p.Rect(a, 0, b - a - 1, 14, Theme.Raw(plain[i]), 1); } } });
            return;
        }
        float one = Whole((iw - 9 * 2) / 10);
        for (int v = 1; v <= 20; v++)
        {
            var b = t.Add(new Bx { X = 11 + (v - 1) % 10 * (one + 2), Y = ry + 2 + (v - 1) / 10 * 23, W = one, H = 21, Fill = Theme.Raw(r.Plain(r.Step(v))), Round = 3 });
            T(b, 0, 2, one, v.ToString(Inv), 12, Olr.OnFill, true, 0);
        }
    }

    // ---- Display -------------------------------------------------------------------------------------------------------------------

    private static void Settings(Bx page, float y, float w, float h, State s)
    {
        var g = new Grid(page, 0, y, w, h, 3);
        var a = g.Next("numbers", "Attribute numbers", "How an attribute is shown in lists and on the player page"); Numbers(a.Pic, a.W, a.H); Choice(a.T, In, a.Foot, a.W, 34, Display.Numbers, "numbers");
        a = g.Next("rows", "Table rows", "Row height in large tables"); Rows(a.Pic, a.W, a.H); Choice(a.T, In, a.Foot, a.W, 34, Display.Rows, "rows");
        a = g.Next("motion", "Movement", "Fades and small animations between screens"); Motion(a.Pic, a.W, a.H); Choice(a.T, In, a.Foot, a.W, 34, Display.Motion, "motion");
        a = g.Next("screens", "Outlier screens", "Outlier or FM version, screen by screen"); Groups(a.Pic, a.W, a.H, s); Button(a.T, In, a.Foot, a.W, 34, "Choose screens", "screens");
        a = g.Next("menurate", "Menu frame rate", "Frames a second in menus, in place of FM's own setting"); Rates(a.Pic, a.W, a.H, Display.MenuRate); Choice(a.T, In, a.Foot, a.W, 34, Display.MenuRate, "menurate");
        a = g.Next("matchrate", "Match frame rate", "Frames a second in matches, in place of FM's own setting"); Rates(a.Pic, a.W, a.H, Display.MatchRate); Choice(a.T, In, a.Foot, a.W, 34, Display.MatchRate, "matchrate");
    }

    // The same move at each rate: a ball drawn once for every frame, the chosen one lit
    private static void Rates(Bx t, float w, float h, Display.Setting s) => Draw(t, w, h, p =>
    {
        float row = h / s.Of.Length, x0 = w * 0.08f, x1 = w * 0.92f;
        for (int i = 0; i < s.Of.Length; i++)
        {
            bool on = s.Is(s.Of[i].Key); int n = int.Parse(s.Of[i].Key) / 6; float r = Math.Min(row * 0.24f, 5), y = row * (i + 0.5f);
            for (int k = 0; k <= n; k++) p.Disc(x0 + (x1 - x0) * k / n, y, k == n ? r : r * 0.45f, on ? Mark : Strong, on || k == n ? 1 : 0.8f);
        }
    }, s.Key + s.Now);
    internal static readonly string[] Modes = { "load", "save", "clear" };

    private static void Draw(Bx t, float w, float h, Action<IPen> d, string sig) => t.Add(new Bx { W = w, H = h, Draw = d, Sig = Now + sig });

    private static void Numbers(Bx t, float w, float h)
    {
        var r = Scale.Attributes; float cw = w / 3, row = Math.Min(30, Whole((h - 10) / 3)), y0 = Whole((h - 3 * row) / 2);
        for (int c = 0; c < 3; c++) for (int i = 0; i < 3; i++)
        {
            int v = new[] { 17, 12, 6 }[i]; uint ink = Theme.Raw(r.Plain(r.Step(v))); float x = Whole(c * cw + (cw - 34) / 2), y = y0 + i * row;
            var b = t.Add(new Bx { X = x, Y = y + 1, W = 34, H = row - 3, Fill = c == 1 ? ink : null, Round = 4 });
            T(b, 0, Whole((row - 3 - 20) / 2) - (c == 2 ? 2 : 0), 34, v.ToString(Inv), 14, c == 1 ? Olr.OnFill : ink, true, 0);
            if (c == 2) b.Add(new Bx { Y = row - 6, W = 34 * v / 20f, H = 3, Fill = ink });
        }
    }

    private static void Pitches(Bx t, float w, float h) => Draw(t, w, h, p =>
    {
        float ph = h - 16, pw = Math.Min(w / 3 - 14, ph * 0.8f);
        for (int i = 0; i < 3; i++)
        {
            string key = Theme.Pitches[i].Key; float x = w * (i + 0.5f) / 3 - pw / 2, y = 8; uint line = Theme.Raw(Theme.Blend(Theme.PitchOf(key), 0xFFFFFF, 0.42));
            p.Rect(x, y, pw, ph, Theme.Raw(Theme.PitchOf(key)), 1);
            void L(float a, float b, float c, float d) => p.Line(x + a * pw, y + b * ph, x + c * pw, y + d * ph, line, 1, 1);
            L(0, 0, 1, 0); L(1, 0, 1, 1); L(1, 1, 0, 1); L(0, 1, 0, 0); L(0, .5f, 1, .5f);
            foreach (int e in new[] { 0, 1 }) { float g = e == 0 ? .16f : .84f; L(.25f, e, .25f, g); L(.25f, g, .75f, g); L(.75f, g, .75f, e); }
            p.Ring(x + pw / 2, y + ph / 2, pw * 0.17f, line, 1, 1);
        }
    }, "pitch");

    private static void Highlights(Bx t, float w, float h)
    {
        const float gap = 8; float cw = Whole((w - 5 * gap) / 4), ch = Whole((h - 3 * gap) / 2);
        for (int i = 0; i < Theme.Accents.Length; i++)
        {
            var a = Theme.Accents[i]; bool on = Theme.Accent == a;
            uint C(int k) => Theme.Raw(a.Accent[k]);
            var b = t.Add(new Bx { X = gap + i % 4 * (cw + gap), Y = gap + i / 4 * (ch + gap), W = cw, H = ch, Fill = C(2), Edge = on ? Pure : C(3), Round = 5 });
            if (!on) { b.Do = "accent:" + a.Key; b.Lit = true; b.Hot = C(3); b.HotEdge = Pure; }
            T(b, 0, Whole((ch - 2 - 18) / 2), cw - 2, a.Name, 12, C(6), on, 0);
        }
    }

    private static void Rows(Bx t, float w, float h) => Draw(t, w, h, p =>
    {
        float cw = (w - 40) / 3; var size = new[] { 10f, 13f, 17f };
        for (int c = 0; c < 3; c++)
        {
            float x = 10 + c * (cw + 10), y = 8, rh = size[c];
            for (int i = 0; y + rh <= h - 6; i++, y += rh)
            {
                if (i % 2 == 1) p.Rect(x, y, cw, rh, Olr.Lifted, 1);
                p.Rect(x + 5, y + rh / 2 - 1.5f, cw * (0.5f - i % 3 * 0.09f), 3, Olr.Soft, 1); p.Rect(x + cw - 17, y + rh / 2 - 1.5f, 12, 3, Olr.Text, 1);
            }
        }
    }, "rows");

    private static void Behind(Bx t, float w, float h, State s) => Draw(t, w, h, p =>
    {
        float cw = (w - 40) / 3; uint club = s.Club ?? Theme.ClubSet.Accent[3];
        for (int c = 0; c < 3; c++)
        {
            float x = 10 + c * (cw + 10), y = 8, ch = h - 16;
            p.Rect(x, y, cw, ch, Olr.Deep, 1);
            if (c == 2) for (int i = 0; i < 16; i++) p.Rect(x, y + i * ch / 16, cw, ch / 16, Theme.Raw(club), 0.5f * (1 - i / 16f));
            if (c == 1) { for (float g = 9; g < cw; g += 10) p.Rect(x + g, y, 1, ch, Olr.Text, 0.12f); for (float g = 9; g < ch; g += 10) p.Rect(x, y + g, cw, 1, Olr.Text, 0.12f); }
            Screen(p, x, y, cw, ch, null);
        }
    }, "behind" + s.Club);

    private static void Looks(Bx t, float w, float h, State s)
    {
        const float gap = 6, strip = 60; float cw = w - 2 * gap, ch = Whole((h - (Display.Slots + 1) * gap) / Display.Slots), mid = Whole((ch - 2 - 17) / 2);
        for (int i = 0; i < Display.Slots; i++)
        {
            string line = Display.Looks[i]; bool empty = line == "", can = !empty || s.Slots != "clear";
            var b = t.Add(new Bx { X = gap, Y = gap + i * (ch + gap), W = cw, H = ch, Fill = empty ? null : Quiet, Edge = empty ? Rim : Strong, Round = 5 });
            if (can) { b.Do = "slot:" + i; b.Lit = true; b.Hot = Lift; b.HotEdge = Mark; }
            if (empty) { T(b, 10, mid, 80, "Empty", 12, Second); if (can) T(b, cw - 112, mid, 100, "Save here", 12, Word, false, 1); continue; }
            var (theme, set) = Display.Named(line); var d = Display.Read(line);
            var of = Theme.All.FirstOrDefault(x => x.Key == (d.TryGetValue("theme", out var k) ? k : "")) ?? Theme.Own; if (of.Neutral == null) of = Theme.ClubSet;
            var high = d.TryGetValue("accent", out var ak) ? Theme.Accents.FirstOrDefault(x => x.Key == ak) : null;
            T(b, 10, mid, cw - strip - 28, Wide($"{theme}, {set}", 12) <= cw - strip - 28 ? $"{theme}, {set}" : $"{theme}, {set.Split(' ')[0]}", 12, Word);
            var rgb = Display.Rgb(line); uint n2 = of.Neutral[2], ac = (high ?? of).Accent[3];
            b.Add(new Bx { X = cw - strip - 10, Y = Whole((ch - 2 - 14) / 2), W = strip, H = 14, Sig = line + Now, Draw = p => { var cs = new[] { n2, ac, rgb[1], rgb[4], rgb[7] }; float one = strip / cs.Length; for (int j = 0; j < cs.Length; j++) p.Rect(j * one, 0, one - 2, 14, Theme.Raw(cs[j]), 1); } });
        }
    }

    private static void Groups(Bx t, float w, float h, State s)
    {
        float row = Whole((h - 8) / Display.Screens.Length);
        for (int i = 0; i < Display.Screens.Length; i++)
        {
            var (name, of) = Display.Screens[i]; int on = of.Count(o => s.Shows(o.Key)); float y = 4 + i * row;
            if (i > 0) t.Add(new Bx { X = 10, Y = y, W = w - 20, H = 1, Fill = Rim, FillA = 0.6f });
            T(t, 10, y + Whole((row - 17) / 2), w - 130, name, 12, Word); T(t, w - 120, y + Whole((row - 17) / 2), 110, on == of.Length ? "Outlier" : on == 0 ? "FM" : $"{on} of {of.Length} Outlier", 12, on == of.Length ? Mark : Second, false, 1);
        }
    }

    private static void Motion(Bx t, float w, float h) => Draw(t, w, h, p =>
    {
        float cw = w * 0.27f, ch = h * 0.56f; int n = Display.Motion.Is("on") ? 4 : Display.Motion.Is("less") ? 2 : 1;
        for (int i = 4 - n; i < 4; i++)
        {
            float x = w * 0.12f + i * w * 0.155f, y = h * 0.28f - i * h * 0.035f, a = new[] { .18f, .4f, .7f, 1f }[i];
            p.Rect(x, y, cw, ch, Mark, a); p.Rect(x + 1, y + 1, cw - 2, ch - 2, Olr.Tile, 1);
        }
    }, "motion");

    // ---- Outlier's screens, one by one ---------------------------------------------------------------------------------------------

    private static void Screens(Bx page, float y, float w, float h, State s)
    {
        int n = Display.Screens.Length; float bw = Whole((w - (n - 1) * Gap) / n);
        for (int i = 0; i < n; i++)
        {
            var (name, of) = Display.Screens[i]; var t = Box(page, "group" + i, i * (bw + Gap), y, bw, h, name);
            float iw = bw - 2 - 2 * In, row = Math.Min(92, Whole((h - 2 - HeadH - 10) / of.Length));
            for (int j = 0; j < of.Length; j++)
            {
                float ry = HeadH + 5 + j * row;
                if (j > 0) t.Add(new Bx { X = In, Y = ry, W = iw, H = 1, Fill = Rim, FillA = 0.6f });
                T(t, In, ry + Whole((row - 54) / 2), iw, of[j].Name, 13, Word);
                Choice(t, In, ry + Whole((row - 54) / 2) + 23, iw, 28, s.Shows(of[j].Key) ? 0 : 1, ("Outlier", "screen:" + of[j].Key), ("FM", "screen:" + of[j].Key));
            }
        }
    }
}
