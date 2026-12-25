using System;
using System.Collections.Generic;
using static Outlier.Sheet;

namespace Outlier;

// The tab "Outlier" in FM's Preferences (Nathan 25 Dec 2026 13:57, on the drawing screens/colour-themes/v1: "Build it, dark themes
// first"): what goes where. Three columns: the colour themes; the top bar and the club tint; the colours of attributes and
// percentiles with the attributes' limits. PrefPage puts it into FM's window and does what is clicked. No Unity or FM types here.
//
// What a click says (Bx.Do): "theme:pine", "bar:club", "tint:on", "from:screen", "scale:pct", "look:clear", "step:5",
// "swatch:3" (from 0; -1: the look's own), "limit:5:-1", "reset".
internal static class PrefPlan
{
    internal const string Tab = "Outlier";

    internal sealed class State
    {
        public bool BarClub, Tint, Screen;       // the top bar in club colour; the tint, and whether it is the club's on screen
        public bool Percent;                     // which scale the third column shows
        public int Step = -1;                    // the step whose colour is being picked
        internal Scale.Ramp Ramp => Percent ? Scale.Percentiles : Scale.Attributes;
    }

    // FM's own words for its eight bands of attributes, from the highest
    internal static readonly string[] Words = { "Elite", "Outstanding", "Very good", "Good", "Average", "Competent", "Reasonable", "Unsuited" };

    private const uint Page = Olr.Deep, Quiet = Olr.Tile, Rim = Olr.Edge, Strong = Olr.EdgeStrong, Word = Olr.Text, Second = Olr.Soft,
        On = Olr.Action, Lift = Olr.Lifted, Pure = Olr.White;
    internal const uint Mark = Olr.Accent;

    // The least room it is laid out for; with less it is drawn smaller (Zoom), down to Least
    internal const float MinW = 1120, MinH = 540, Least = 0.62f;
    internal static float Zoom(float w, float h) => Math.Min(1, Math.Min(w / MinW, h / MinH));

    internal static Bx Make(float w, float h, State s)
    {
        float k = Zoom(w, h);
        w /= k; h /= k;
        var page = new Bx { W = w, H = h };
        float gap = 44, a = (float)Math.Floor((w - 2 * gap) * 0.46f), b = (float)Math.Floor((w - 2 * gap) * 0.24f), c = w - 2 * gap - a - b;
        Themes(page.Add(new Bx { Key = "themes", W = a, H = h, Sig = Now }), a, h);
        Bars(page.Add(new Bx { Key = "bars", X = a + gap, W = b, H = h, Sig = Now }), b, s);
        Ratings(page.Add(new Bx { Key = "ratings", X = w - c, W = c, H = h, Sig = Now }), c, s);
        foreach (float x in new[] { a + gap / 2, a + gap + b + gap / 2 }) page.Add(new Bx { Key = "line" + (x < w / 2 ? 1 : 2), X = (float)Math.Floor(x), Y = 4, W = 1, H = h - 8, Fill = Rim, FillA = 0.6f, Sig = Now });
        return page.Zoom(k);
    }

    // Everything of it is made again with another theme, for its pictures are not the theme's
    private static string Now => Theme.Version + " " + Theme.ClubSet.Key;

    private static float Head(Bx t, float w, float y, string title, string about, int lines)
    {
        t.Add(new Bx { Y = y, W = w, H = 26, Text = title.ToUpperInvariant(), Size = 18, Ink = Mark, Bold = true, Narrow = true });
        float h = ReportPlan.High(lines, 13.5f);
        t.Add(new Bx { Y = y + 28, W = w, H = h, Text = about, Size = 13.5f, Ink = Second, Wrap = true });
        return y + 28 + h + 9;
    }

    // ---- the themes ----------------------------------------------------------------------------------------------------------------

    private static void Themes(Bx t, float w, float h)
    {
        const int across = 3; const float gap = 12, foot = 32;
        float y = Head(t, w, 0, "Colour theme", "Panels, buttons and menus. Ratings, form and club colours stay.", 1);
        int rows = (Theme.All.Length + across - 1) / across;
        float cw = (float)Math.Floor((w - (across - 1) * gap) / across), ch = Math.Min(150, (float)Math.Floor((h - y - (rows - 1) * gap) / rows));
        for (int i = 0; i < Theme.All.Length; i++)
        {
            var set = Theme.All[i]; bool on = Theme.Choice == set.Key;
            var card = t.Add(new Bx { X = i % across * (cw + gap), Y = y + i / across * (ch + gap), W = cw, H = ch, Fill = on ? On : Quiet, Edge = on ? Mark : Rim, Round = 6 });
            if (!on) { card.Do = "theme:" + set.Key; card.Lit = true; card.Hot = Lift; }
            var of = set.Neutral == null ? Theme.ClubSet : set;
            float pw = cw - 14, ph = ch - 2 - 6 - foot;
            card.Add(new Bx { X = 6, Y = 6, W = pw, H = ph, Draw = p => Small(p, pw, ph, of) });
            T(card, 11, ch - foot + 5, on ? cw - 90 : cw - 20, set.Name, 14, on ? Pure : Word, on);
            if (on) T(card, cw - 82, ch - foot + 6, 70, "In use", 12.5f, Mark, false, 1);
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

    // ---- the top bar, the tint -----------------------------------------------------------------------------------------------------

    private static void Bars(Bx t, float w, State s)
    {
        float y = Head(t, w, 0, "Top bar", "Colour of the bar at the top of every screen.", 2);
        y = Pair(t, y, w, ("Theme", "bar:theme"), ("Club", "bar:club"), s.BarClub);
        y = Head(t, w, Under(t, y, w), "Club tint", "A little club colour on the page behind the panels.", 2);
        y = Pair(t, y, w, ("Off", "tint:off"), ("On", "tint:on"), s.Tint);
        y = Head(t, w, Under(t, y, w), "Tint colour", "The club the tint is taken from.", 1);
        Pair(t, y, w, ("Your club", "from:yours"), ("Club on screen", "from:screen"), s.Screen);
    }

    private static float Under(Bx t, float y, float w) { t.Add(new Bx { Y = y + 20, W = w, H = 1, Fill = Rim, FillA = 0.6f }); return y + 40; }

    private static float Pair(Bx t, float y, float w, (string Text, string Do) a, (string Text, string Do) b, bool second)
    {
        const float h = 36; float half = (float)Math.Floor((w - 2) / 2);
        var box = t.Add(new Bx { Y = y, W = w, H = h, Fill = Quiet, Edge = Strong, Round = 4 });
        for (int i = 0; i < 2; i++)
        {
            bool on = second == (i == 1); var (text, act) = i == 0 ? a : b;
            var c = box.Add(new Bx { X = i * half, W = i == 0 ? half : w - 2 - half, H = h - 2, Fill = on ? On : null, Round = 3 });
            if (!on) { c.Do = act; c.Lit = true; c.Hot = Lift; }
            T(c, 0, 8, c.W, text, 14, on ? Pure : Second, on, 0);
        }
        return y + h;
    }

    // ---- the ratings' colours ------------------------------------------------------------------------------------------------------

    private static void Ratings(Bx t, float w, State s)
    {
        var r = s.Ramp;
        float y = Head(t, w, 0, "Rating colours", "Attributes and percentiles, in every theme.", 1);
        if (r.Edited || r.Moved)
        {
            var b = t.Add(new Bx { X = w - 64, W = 64, H = 26, Fill = Quiet, Edge = Strong, Round = 4, Do = "reset", Lit = true, Hot = Lift });
            T(b, 0, 4, 62, "Reset", 13, Word, false, 0);
        }
        y = Pair(t, y, w, ("Attributes", "scale:attr"), ("Percentiles", "scale:pct"), s.Percent) + 12;
        if (s.Step >= 0) Swatches(t, y, w, s, r); else Looks(t, y, w, r);
        y += LooksH + 10;
        for (int i = Scale.Steps - 1; i >= 0; i--, y += RowH) Row(t, y, w, i, s, r);
    }

    private const float LooksH = 104, RowH = 34;

    private static void Looks(Bx t, float y, float w, Scale.Ramp r)
    {
        const float gap = 8, h = (LooksH - gap) / 2; float cw = (float)Math.Floor((w - gap) / 2);
        for (int n = 0; n < Scale.Presets.Length; n++)
        {
            var look = Scale.Presets[n]; bool on = r.Base == look;
            var c = t.Add(new Bx { X = n % 2 * (cw + gap), Y = y + n / 2 * (h + gap), W = cw, H = h, Fill = on ? On : Quiet, Edge = on ? Mark : Rim, Round = 6 });
            if (!on) { c.Do = "look:" + look.Key; c.Lit = true; c.Hot = Lift; }
            T(c, 10, 6, cw - 14, look.Name, 13, on ? Pure : Word, on);
            Strip(c, 10, h - 17, cw - 22, 8, look.Rgb);
        }
    }

    private static void Strip(Bx t, float x, float y, float w, float h, uint[] rgb)
    {
        float one = w / rgb.Length;
        t.Add(new Bx { X = x, Y = y, W = w, H = h, Draw = p => { for (int i = 0; i < rgb.Length; i++) p.Rect(i * one, 0, one - 1, h, rgb[i], 1); }, Sig = string.Join(",", rgb) });
    }

    // Two rows of twelve in the looks' place, while a step's own colour is picked
    private static void Swatches(Bx t, float y, float w, State s, Scale.Ramp r)
    {
        const int across = 12; const float gap = 5, h = 30;
        T(t, 0, y + 6, w - 150, "Colour for " + r.Names[s.Step], 14, Word, true);
        var back = t.Add(new Bx { X = w - 140, Y = y, W = 140, H = 28, Fill = Quiet, Edge = Strong, Round = 4, Do = "swatch:-1", Lit = true, Hot = Lift });
        T(back, 0, 5, 138, r.Own(s.Step) >= 0 ? "Default colour" : "Done", 13, Word, false, 0);
        float one = (float)Math.Floor((w - (across - 1) * gap) / across);
        for (int k = 0; k < Scale.Swatches.Length; k++)
        {
            bool on = r.Own(s.Step) == k;
            t.Add(new Bx { X = k % across * (one + gap), Y = y + 38 + k / across * (h + gap), W = one, H = h, Fill = Scale.Swatches[k], Edge = on ? Pure : Page, Round = 4, Do = "swatch:" + k, Lit = true, Hot = Scale.Swatches[k], HotEdge = Pure });
        }
    }

    private static void Row(Bx t, float y, float w, int step, State s, Scale.Ramp r)
    {
        bool attr = !s.Percent; const float chip = 34, sign = 26;
        if (step < Scale.Steps - 1) t.Add(new Bx { Y = y, W = w, H = 1, Fill = Rim, FillA = 0.6f });
        float right = w - chip - 14, mid = right - 2 * sign - 62;
        if (attr)
        {
            T(t, 0, y + 7, mid - 8, Words[Scale.Steps - 1 - step], 14, Word);
            T(t, mid + sign, y + 7, 62, r.Names[step], 14, Word, true, 0);
            if (step > 0) foreach (int by in new[] { -1, 1 })
            {
                bool can = r.CanLimit(step, by);
                var b = t.Add(new Bx { X = by < 0 ? mid : right - sign, Y = y + 4, W = sign, H = 26, Round = 4 });
                if (can) { b.Do = $"limit:{step}:{by}"; b.Lit = true; b.Hot = Lift; }
                b.Add(new Bx { W = sign, H = 26, Draw = p => { p.Rect(8, 12, 10, 2, can ? Word : Strong, 1); if (by > 0) p.Rect(12, 8, 2, 10, can ? Word : Strong, 1); }, Sig = can ? "1" : "0" });
            }
        }
        else T(t, 0, y + 7, w - 80, r.Names[step], 14, Word);
        bool open = s.Step == step;
        t.Add(new Bx { X = w - chip, Y = y + 6, W = chip, H = 22, Fill = r.Plain(step), Edge = open ? Pure : Page, Round = 4, Do = "step:" + step, Lit = true, Hot = r.Plain(step), HotEdge = Pure });
    }
}
