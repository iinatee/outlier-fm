using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// Where everything stands on Penalties in a match, as drawn (Fm Skin/screens/matchday-overhaul/v2, drawing 5): at the left who takes it, when
// someone else does and who is in goal; at the right who could, best first. In the menus' units; MatchPens draws it 1.434 times as large
// (Bx.Zoom). The bar under it is FM's.
internal static class MatchPensPlan
{
    internal const float MinW = 1850, NeedH = 640, LeftW = 653, X0 = 14, RightX = X0 + LeftW + 37, Top = 66;
    private const uint Soft = MatchNowPlan.Soft, Mute = MatchNowPlan.Mute, Text = MatchNowPlan.Text, Line = 0x24303D, Even = 0x17202B;
    private const float RulesH = 170, KeepH = 128, Gone = 20;
    internal static readonly string[] Parts = { "ground", "takers", "rules", "keeper", "men" };

    internal static bool Fits(float w, float h) => w >= MinW && h >= NeedH;

    internal static Bx Build(PenFacts f, float w, float h)
    {
        var page = new Bx { W = w, H = h }; foreach (string k in Parts) page.Add(Part(f, k, w, h)); return page;
    }
    internal static Bx Part(PenFacts f, string key, float w, float h) => key switch { "ground" => Ground(f, w, h), "takers" => Takers(f, h), "rules" => Rules(f, h), "keeper" => Keeper(f, h), _ => Men(f, w, h) };

    // The takers' rows: as high as drawn while there is room, closer with many of them, and after that the list scrolls. One more than there are, for the next
    internal static (float Row, float Seen, bool Scrolls) Rows(PenFacts f, float h)
    {
        int n = f.Takers.Count + 1; float room = h - Top - RulesH - KeepH - Gone, row = Math.Min(70, room / n);
        return row >= 46 ? (row, row * n, false) : (46, room, true);
    }

    // Is a place on the page in the list of takers, and before which of them: something can be let go there
    internal static int? DropAt(PenFacts f, float x, float y, float h)
    {
        var (row, seen, scrolls) = Rows(f, h); if (x < 0 || x > X0 + LeftW + 10 || y < 0 || y > Top + seen + 10) return null;
        return scrolls ? f.Takers.Count : Math.Clamp((int)MathF.Round((y - Top) / row), 0, f.Takers.Count);
    }
    // Whose row it is: one of the takers, or one who could be
    internal static PenTaker TakerAt(PenFacts f, float x, float y, float h)
    {
        var (row, seen, scrolls) = Rows(f, h); if (scrolls || x < X0 || x > X0 + LeftW - 120 || y < Top || y > Top + seen) return null;
        int i = (int)((y - Top) / row); return i < f.Takers.Count ? f.Takers[i] : null;
    }
    internal static PenMan ManAt(PenFacts f, float x, float y, float w, float h)
    {
        var l = PenRule.Could(f); var (row, scrolls) = Lines(l.Count, h); if (scrolls || x < RightX || x > w - 18 - 60 || y < Top) return null;
        int i = (int)((y - Top) / row); return i < l.Count ? l[i] : null;
    }

    private static Bx Ground(PenFacts f, float w, float h)
    {
        var t = new Bx { Key = "ground", W = w, H = h, Fill = MatchNowPlan.Ground };
        t.Add(new Bx { W = w / 2, H = Math.Min(200, h), Pic = MatchNowPlan.Wash(One(f), true) }); t.Add(new Bx { X = X0 + LeftW + 16, Y = 12, W = 1, H = h - 24, Fill = MatchNowPlan.Rule });
        return t;
    }
    private static uint One(PenFacts f) => f.Match?.Of(f.Home).One ?? 0x1D2632;

    private static void Head(Bx t, float y, string s, float x, sbyte align = -1, float w = 130) => t.Add(new Bx { X = align > 0 ? x - w : x, Y = y, W = w, H = 19, Text = s, Size = 13, Ink = Mute, Align = align });
    private static float Shrunk(string s, float w, float size, bool bold = false) { while (size > 9 && Sheet.Wide(s, size, bold) * 1.03f > w) size -= 0.5f; return size; }

    // a figure out of 20 as a bar with its number
    private static void Bar(Bx r, float x, float mid, float bar, float to, double v, float size, string live)
    {
        bool is_ = !double.IsNaN(v); uint c = is_ ? Scale.Attr((float)v) : Mute;
        r.Add(new Bx { X = x, Y = mid - 3.5f, W = bar, H = 7, Fill = MatchNowPlan.Track, Round = 3.5f }); r.Add(new Bx { X = x, Y = mid - 3.5f, W = is_ ? bar * (float)Math.Clamp(v / 20, 0.04, 1) : 0, H = 7, Fill = c, Round = 3.5f, Live = live + "b" });
        r.Add(new Bx { X = to - 40, Y = mid - 11, W = 40, H = 22, Text = is_ ? v.ToString("0", Sheet.Inv) : "", Size = size, Ink = c, Bold = true, Align = 1, Live = live });
    }

    // ---- who takes it ------------------------------------------------------------------------------------------------------------------------------------------

    private static Bx Takers(PenFacts f, float h)
    {
        var (rh, seen, scrolls) = Rows(f, h); int n = f.Takers.Count, now = PenRule.Now(f); var t = new Bx { Key = "takers", X = X0, W = LeftW, H = Top + seen };
        MatchNowPlan.Head(t, 6, 14, LeftW - 12, "Who takes it", "The first of them on the pitch"); Head(t, 44, "Penalties", 292); Head(t, 44, "Composure", 388); Head(t, 44, "This season", 480);
        if (!f.Listed) return t;
        var l = scrolls ? t.Add(new Bx { Y = Top, W = LeftW, H = seen, Scrolls = true, Sig = "takers" }) : t; float y = scrolls ? 0 : Top, wide = scrolls ? LeftW - 14 : LeftW;
        for (int i = 0; i < n; i++, y += rh) Taker(l, f, f.Takers[i], i, n, y, wide, rh - Math.Min(9, rh * 0.13f), i == now);
        float high = rh - Math.Min(9, rh * 0.13f), mid = high / 2;
        var e = l.Add(new Bx { Y = y, W = wide, H = high, Sig = $"{wide:0}x{high:0}", Draw = p => { float a = 0.7f, r = wide - a, b = high - a; p.Line(a, a, r, a, 0x3A4757, 1, 1.2f, true); p.Line(a, b, r, b, 0x3A4757, 1, 1.2f, true); p.Line(a, a, a, b, 0x3A4757, 1, 1.2f, true); p.Line(r, a, r, b, 0x3A4757, 1, 1.2f, true); } });
        e.Add(new Bx { X = 10, Y = mid - 15, W = 34, H = 30, Text = (n + 1).ToString(Sheet.Inv), Size = 21, Ink = 0x5C6875, Bold = true, Narrow = true, Align = 0 });
        e.Add(new Bx { X = 54, Y = mid - 11, W = wide - 54 - (n == 0 && f.Quick ? 124 : 8), H = 22, Text = "Drag a player here, or press + beside one", Size = 14, Ink = Mute });
        if (n == 0 && f.Quick) MatchNowPlan.Button(e, wide - 116, mid - 15, "Quick pick", "quick", false, 104);
        return t;
    }

    private static void Taker(Bx l, PenFacts f, PenTaker k, int i, int n, float y, float w, float h, bool now)
    {
        float mid = h / 2, face = Math.Min(45, h - 8); bool two = h > 44; var r = l.Add(new Bx { Y = y, W = w, H = h, Do = k.Man != null ? "man:" + k.Man.M.Id : null, Lit = k.Man != null });
        r.Add(new Bx { W = w, H = h, Fill = Even, FillA = 0.85f, Round = 3 });
        if (now) { r.Add(new Bx { W = w, H = h, Pic = Fade(One(f)) }); r.Add(new Bx { W = 3, H = h, Fill = ClubInk.Lift(One(f), ClubInk.MarkRatio) }); }
        r.Add(new Bx { X = 6, Y = mid - 15, W = 36, H = 30, Text = (i + 1).ToString(Sheet.Inv), Size = Math.Min(23, h * 0.5f), Ink = now ? Sheet.White : Mute, Bold = true, Narrow = true, Align = 0 });
        r.Add(new Bx { X = 70 - face / 2, Y = mid - face / 2, W = face, H = face, Face = k.P });
        const float name = 122, room = 164; float up = two ? mid - 22 : mid - 11; string s = Sheet.Fitted(k.Says, room, 16, true); uint ink = k.Man is { On: true } ? Sheet.White : Soft;
        if (k.P.Ref != null) r.Add(new Bx { X = 102, Y = up, W = Sheet.FaceIcon, H = 22, Icon = k.P });
        r.Add(new Bx { X = name, Y = up, W = room + 4, H = 22, Text = s, Size = Shrunk(s, room, 16, true), Ink = ink, Bold = true });
        if (two) r.Add(new Bx { X = 102, Y = mid + 1, W = room + 20, H = 20, Text = PenRule.Where(k), Size = 13.5f, Ink = Mute, Live = "at" + i });
        Bar(r, 292, mid, 46, 370, k.At.Taking, 15, "t" + i); Bar(r, 388, mid, 46, 466, k.At.Calm, 15, "c" + i);
        r.Add(new Bx { X = 480, Y = mid - 11, W = w - 108 - 480, H = 22, Text = k.At.Season == "" ? "\u2013" : k.At.Season, Size = Shrunk(k.At.Season, w - 112 - 480, 14.5f), Ink = k.At.Season == "" ? 0x5C6875u : Text, Live = "s" + i });
        float bh = Math.Min(30, h - 8); Press(r, w - 105, mid, bh, "up", i > 0 ? "up:" + i : null); Press(r, w - 75, mid, bh, "down", i < n - 1 ? "down:" + i : null); Press(r, w - 45, mid, bh, "off", "off:" + i, 28);
    }

    // a small button with a sign on it
    private static void Press(Bx t, float x, float mid, float h, string sign, string does, float w = 25)
    {
        bool can = does != null; uint c = can ? Text : 0x4A5664; var b = t.Add(new Bx { X = x, Y = mid - h / 2, W = w, H = h, Fill = 0x1D2632, Edge = can ? 0x3A4757u : 0x2A3542u, Round = 5, Do = does, Lit = can }); float m = w / 2 - 1, v = h / 2 - 1;
        b.Add(new Bx { X = m - 6, Y = v - 6, W = 12, H = 12, Sig = sign + can, Draw = p =>
        {
            if (sign == "off") { p.Line(2, 2, 10, 10, c, 1, 1.6f); p.Line(10, 2, 2, 10, c, 1, 1.6f); return; }
            if (sign == "plus") { p.Line(6, 1, 6, 11, c, 1, 1.6f); p.Line(1, 6, 11, 6, c, 1, 1.6f); return; }
            float a = sign == "up" ? 1 : 11, z = 12 - a; int d = sign == "up" ? 1 : -1; p.Line(6, a, 6, z, c, 1, 1.6f); p.Line(6, a, 2.5f, a + 4 * d, c, 1, 1.6f); p.Line(6, a, 9.5f, a + 4 * d, c, 1, 1.6f);
        } });
    }

    // a club's colour from the left, thinner to the right; a light one thinner still, for the white words on it
    private static Dots Fade(uint c)
    {
        double lum = (0.299 * (c >> 16 & 255) + 0.587 * (c >> 8 & 255) + 0.114 * (c & 255)) / 255; const int n = 32; float most = lum > 0.55 ? 0.2f : 0.5f; var o = new byte[n * 4];
        for (int i = 0; i < n; i++) { o[4 * i] = (byte)(c >> 16); o[4 * i + 1] = (byte)(c >> 8); o[4 * i + 2] = (byte)c; o[4 * i + 3] = (byte)(255 * most * (1 - 0.75f * i / (n - 1f))); }
        return new Dots { W = n, H = 1, Rgba = o, Key = $"fade{c:X6}" };
    }

    // ---- under it --------------------------------------------------------------------------------------------------------------------------------------------------

    private static float RulesY(PenFacts f, float h) => Top + Rows(f, h).Seen + Gone;

    private static Bx Rules(PenFacts f, float h)
    {
        var t = new Bx { Key = "rules", X = X0, Y = RulesY(f, h), W = LeftW, H = RulesH - 8 }; t.Add(new Bx { X = 6, W = LeftW - 12, H = 1, Fill = Line }); MatchNowPlan.Head(t, 6, 13, LeftW - 12, "When someone else takes it");
        for (int i = 0; i < 3; i++)
        {
            float mid = 60 + i * 38; bool on = f.Rules[i] == true, known = f.Rules[i] != null; var r = t.Add(new Bx { Y = mid - 18, W = LeftW, H = 36, Do = known ? "rule:" + i : null, Lit = known });
            r.Add(new Bx { X = 6, Y = 6, W = 520, H = 22, Text = PenRule.Rules[i], Size = 14.5f, Ink = known ? Text : Mute });
            var b = r.Add(new Bx { X = LeftW - 44, Y = 8, W = 38, H = 20, Fill = on ? 0x3F6690u : 0x141C26u, Edge = on ? 0x55799Fu : 0x3A4757u, Round = 10 }); if (known) b.Add(new Bx { X = on ? 20 : 2, Y = 2, W = 14, H = 14, Fill = on ? Sheet.White : Mute, Round = 7 });
        }
        return t;
    }

    private static Bx Keeper(PenFacts f, float h)
    {
        var t = new Bx { Key = "keeper", X = X0, Y = RulesY(f, h) + RulesH, W = LeftW, H = KeepH - 8 }; if (PenRule.Keeper(f) is not { } k) return t;
        string team = f.Match.Of(!f.Home).Team.Name, title = "Against " + k.Says; t.Add(new Bx { X = 6, W = LeftW - 12, H = 1, Fill = Line });
        MatchNowPlan.Head(t, 6, 13, LeftW - 12, title, Sheet.Wide(team, 13) * 1.04f + 60 < LeftW - MatchNowPlan.Caps(title) - 30 ? team + ", in goal" : "In goal", "team");
        var r = t.Add(new Bx { Y = 42, W = LeftW, H = 66, Do = "man:" + k.Id, Lit = true }); r.Add(new Bx { X = 6, Y = 7, W = 52, H = 52, Face = k.P });
        if (k.P.Ref != null) r.Add(new Bx { X = 72, Y = 11, W = Sheet.FaceIcon, H = 22, Icon = k.P }); string name = k.P.Name != "" ? Sheet.Fitted(k.P.Name, 440, 16, true) : k.Says;
        r.Add(new Bx { X = 90, Y = 11, W = 460, H = 22, Text = name, Size = 16, Ink = Sheet.White, Bold = true }); string s = PenRule.Today(f, k);
        r.Add(new Bx { X = 72, Y = 34, W = LeftW - 84, H = 22, Text = s, Size = 14.5f, Ink = Soft, Live = "today" });
        return t;
    }

    // ---- who could ------------------------------------------------------------------------------------------------------------------------------------------------------

    private static (float Row, bool Scrolls) Lines(int n, float h) { float row = Math.Min(37.6f, (h - Top - 10) / Math.Max(1, n)); return row >= 25 ? (row, false) : (28, true); }

    private static Bx Men(PenFacts f, float w, float h)
    {
        var l = PenRule.Could(f); var (rh, scrolls) = Lines(l.Count, h); float all = w - RightX - 18, k = all / 1535f; var t = new Bx { Key = "men", X = RightX, W = all, H = h };
        // where each column begins (a bar) or ends (a number), and how long the bars are
        float name = 128, pen = 392 * k, bar = 168 * k, penTo = pen + bar + 32, calm = 641 * k, calmTo = calm + bar + 32, season = 892 * k, fit = 1021 * k, fitBar = 88 * k, fitTo = fit + fitBar + 47, mood = fitTo + 27, last = all - 6, room = pen - name - 14;
        MatchNowPlan.Head(t, 0, 14, all - 4, "Who could take one", "Best first, by taking penalties and composure"); Head(t, 44, "Taking penalties", pen); Head(t, 44, "Composure", calm); Head(t, 44, "This season", season, -1, 90); Head(t, 44, "Condition", fit, -1, 90); Head(t, 44, "Body language", mood, -1, 110);
        if (l.Count == 0) { Sheet.T(t, 0, Top, 300, f.Known ? "" : "Reading the team", 14, Mute); return t; }
        var into = scrolls ? t.Add(new Bx { Y = Top, W = all, H = h - Top - 6, Scrolls = true, Sig = "men" }) : t; if (scrolls) last -= 14;
        for (int i = 0; i < l.Count; i++)
        {
            var m = l[i]; var q = m.M; float mid = (rh - 1) / 2, face = Math.Min(29, rh - 5), size = Math.Min(15, rh * 0.46f); int place = PenRule.Place(f, m); string id = m.No.ToString(Sheet.Inv);
            var r = into.Add(new Bx { X = -6, Y = (scrolls ? 0 : Top) + i * rh, W = all + 12 - (scrolls ? 14 : 0), H = rh, Do = "man:" + q.Id, Lit = true }); r.Add(new Bx { W = r.W, H = rh - 1, Fill = Even, FillA = i % 2 == 0 ? 0.85f : 0 });
            var g = r.Add(new Bx { X = 6, W = all, H = rh - 1 });
            Sheet.Pill(g, 0, mid, 58, Math.Min(23, rh - 6), PenRule.Seat(m), m.On ? Spots.Colour(q.Pos) : 0x323E4C, Math.Min(12.5f, rh * 0.42f), m.On ? Sheet.White : Soft);
            g.Add(new Bx { X = 85 - face / 2, Y = mid - face / 2, W = face, H = face, Face = q.P }); if (q.P.Ref != null) g.Add(new Bx { X = 108, Y = mid - 11, W = Sheet.FaceIcon, H = 22, Icon = q.P });
            string n = q.P.Name != "" ? Sheet.Fitted(q.P.Name, room, size, true) : q.Says; g.Add(new Bx { X = name, Y = mid - 11, W = room + 4, H = 22, Text = n, Size = Shrunk(n, room, size, true), Ink = m.On ? Sheet.White : Text, Bold = true });
            Bar(g, pen, mid, bar, penTo, m.At.Taking, size, id + "t"); Bar(g, calm, mid, bar, calmTo, m.At.Calm, size, id + "c");
            g.Add(new Bx { X = season, Y = mid - 11, W = 90, H = 22, Text = m.At.Season == "" ? "\u2013" : m.At.Season, Size = size, Ink = m.At.Season == "" ? 0x5C6875u : Text, Live = id + "s" });
            bool fits = !double.IsNaN(q.Fit); g.Add(new Bx { X = fit, Y = mid - 3.5f, W = fitBar, H = 7, Fill = MatchNowPlan.Track, Round = 3.5f }); g.Add(new Bx { X = fit, Y = mid - 3.5f, W = fits ? fitBar * (float)Math.Clamp(q.Fit / 100, 0.04, 1) : 0, H = 7, Fill = MatchShapePlan.FitInk(q.Fit), Round = 3.5f, Live = id + "fb" });
            g.Add(new Bx { X = fitTo - 46, Y = mid - 11, W = 46, H = 22, Text = fits ? $"{q.Fit:0}%" : "", Size = size, Ink = MatchShapePlan.FitInk(q.Fit), Align = 1, Live = id + "f" });
            float free = last - 50 - mood; g.Add(new Bx { X = mood, Y = mid - 11, W = free, H = 22, Text = q.Mood, Size = Shrunk(q.Mood, free, size), Ink = MatchShapePlan.MoodInk(q.MoodLevel), Live = id + "m" });
            if (place >= 0) g.Add(new Bx { X = last - 48, Y = mid - 11, W = 44, H = 22, Text = NowRule.Nth(place + 1), Size = size, Ink = MatchNowPlan.Title, Bold = true, Align = 1 }); else Press(g, last - 42, mid, Math.Min(28, rh - 5), "plus", "add:" + m.No, 41);
        }
        return t;
    }
}
