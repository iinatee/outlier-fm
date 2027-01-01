using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.RecruitDraw;
using static Outlier.Sheet;

namespace Outlier;

// Find Players (the owner 1 Jan 2027 16:31 "Build it as drawn", in place of Scouting and Targets): what is needed and where the players
// come from at the left, the best of them for the position in the middle, and the case for and against one of them at the right.
// FindCompare.cs has the Compare tab, FindScouts.cs the Scouts tab. Boxes only; FindRule.cs says what follows from what is known.
internal static partial class FindPlan
{
    internal const float RowH = 88; private const float BodyY = Top + StripH + Space, ColGap = 14, RowPad = 10, RingW = 58;
    private static bool Roomy(float w) => w > 1990;               // 21:9; else 16:9, higher and not as wide
    private static float LeftOf(float w) => Roomy(w) ? 430 : 412;
    private static float CaseOf(float w) => Roomy(w) ? 470 : 440;
    private static float MidX(float w) => Left + LeftOf(w) + Space;
    private static float MidW(float w) => w - Left * 2 - LeftOf(w) - CaseOf(w) - Space * 2;

    // tab: the one to draw; "": as chosen
    internal static Bx Build(Recruiting f, RecruitView v, float w, float h)
    {
        var page = new Bx { W = w, H = h };
        float y = BodyY, body = h - y - Top;
        Strip(page, f, v, w);
        if (v.Find.Tab == "compare") Compare(page, f, v, w, y, body);
        else if (v.Find.Tab == "scouts") ScoutsTab(page, f, v, w, y, body);
        else Find(page, f, v, w, h, y, body);
        return page;
    }

    // ---- the strip on top: the three parts of it, and the money --------------------------------------------------------------------------

    private static void Strip(Bx page, Recruiting f, RecruitView v, float w)
    {
        var t = page.Add(new Bx { Key = "strip", X = Left, Y = Top, W = w - Left * 2, H = StripH, Fill = Tile, Edge = Edge, Round = 8 }); float x = 6, ih = StripH - 2;
        int fresh = f.FoundIn ? FindRule.News(f, v.Find).Count : 0, with = With(f, v.Find).Count;
        foreach (var (key, name, badge) in new[] { ("find", "Find Players", ""), ("compare", "Compare", with > 0 ? with.ToString(Inv) : ""), ("scouts", "Scouts", fresh > 0 ? $"{fresh} new" : "") })
        {
            bool on = v.Find.Tab == key; float tw = Wide(name, 16, true) + 4, bw = badge == "" ? 0 : Wide(badge, 12.5f, true) + 18, all = 40 + tw + (bw > 0 ? bw + 10 : 0);
            var b = t.Add(new Bx { X = x, W = all, H = ih, Do = on ? null : "tab:" + key, Lit = !on });
            T(b, 20, 16, tw, name, 16, on ? White : Soft, true);
            if (bw > 0) { var n = b.Add(new Bx { X = 20 + tw + 8, Y = ih / 2 - 10, W = bw, H = 20, Fill = Main, Round = 10 }); n.Add(new Bx { W = bw, H = 20, Text = badge, Size = 12.5f, Ink = White, Bold = true, Align = 0 }); }
            if (on) b.Add(new Bx { X = 6, Y = ih - 3, W = all - 12, H = 3, Fill = Olr.Accent });
            x += all;
        }
        float right = t.W - 2 - 14;
        if (f.ClubRef != null) { Fm(t, right - 150, 11, 150, Do.Budgets, f.ClubRef, "Adjust Budgets"); right -= 150 + 44; }
        var p = f.Purse; string M(double d) => double.IsNaN(d) ? "" : Money(d, p.Sign);
        string window = p.Window == "" ? "" : p.Window.StartsWith("Opens", StringComparison.Ordinal) && p.WindowDays > 0 ? $"Opens in {p.WindowDays:0} {(p.WindowDays == 1 ? "day" : "days")}" : p.WindowDays > 0 ? $"Open, {p.WindowDays:0} {(p.WindowDays == 1 ? "day" : "days")} left" : p.Window;
        foreach (var (label, value, low) in new[] { ("Transfer window", window, false), ("Wages left", M(p.Wages) is { Length: > 0 } a ? $"{a} {p.Per}".Trim() : "", p.Wages < 0), ("Transfer budget", M(p.Transfer), p.Transfer < 0) })
        {
            if (value == "") continue; float vw = Math.Max(Wide(value, 16, true), Wide(label, 13)) + 4; right -= vw;
            T(t, right, 7, vw, label, 13, Soft); T(t, right, 26, vw, value, 16, low ? Olr.BadText : White, true); right -= 44;
        }
    }
    private static string Money(double v, string sign) => RecruitRule.Money(v, sign);

    // ---- pieces -----------------------------------------------------------------------------------------------------------------------------

    // A share of 100 as a ring, with the figure in it
    internal static Bx Ring(Bx p, float x, float y, float d, int v, float size, List<(string, string)> tip = null)
    {
        uint c = Scale.Band(v); float th = d >= 60 ? 4.5f : 4, r = d / 2 - th / 2;
        var b = p.Add(new Bx { X = x, Y = y, W = d, H = d, Sig = $"ring {v} {c}", TipTitle = tip == null ? null : $"Overall {v}", Tip = tip, Draw = q => { q.Ring(d / 2, d / 2, r, Olr.Lifted, 1, th); if (v > 0) q.Path(Arc(d / 2, d / 2, r, -90, -90 + 3.6f * Math.Min(99.9f, v)), c, 1, th); } });
        b.Add(new Bx { W = d, H = d, Text = v.ToString(Inv), Size = size, Ink = White, Bold = true, Align = 0 });
        return b;
    }
    // What the overall figure is made of
    private static List<(string, string)> Made(FindRule.Seek s, FindRule.Case c)
    {
        var l = new List<(string, string)>(); var v = s.V;
        for (int k = 0; k < v.W.Length; k++) if (v.W[k] > 0) l.Add((FindRule.Kinds[k].Name, FindRule.Evidence(k, c.P, c.Role, s.BestRole, v, s.F.Purse) is { } e ? $"{e:0} of 100, counts {v.W[k]} of 3" : $"Not known, counts as average"));
        return l;
    }

    // A box of choices that opens: what it is called over it
    private static void Drop(Bx p, float x, float y, float w, string label, string value, string act, bool open = false)
    {
        T(p, x, y, w, label, 13, Soft);
        var b = p.Add(new Bx { X = x, Y = y + 20, W = w, H = 34, Fill = Olr.Bar, Edge = act == null ? Olr.Edge : Olr.ActionEdge, Round = 4, Do = act, Lit = act != null });
        float z = 14, room = w - 2 - 11 - (act == null ? 8 : 22); while (z > 12 && Wide(value, z) * 0.94f > room) z--; string fits = Wide(value, z) * 0.94f <= room ? value : Brief2(value, room, z); T(b, 11, 17 - (float)Math.Ceiling(z * 1.4f) / 2 - 1, room, fits, z, act == null ? Soft : Txt); if (fits != value) { b.TipTitle = label; b.Tip = new() { ("", value) }; }
        if (act != null) b.Add(new Bx { X = w - 2 - 19, Y = 12, W = 12, H = 8, Sig = open ? "up" : "down", Draw = q => q.Area(open ? new[] { 1f, 7f, 6, 1, 11, 7 } : new[] { 1f, 1f, 6, 7, 11, 1 }, Olr.Soft, 1) });
    }
    // Words as they fit, whole words only
    private static string Brief2(string s, float w, float size)
    {
        if (Wide(s, size) <= w) return s; var l = s.Split(' ').ToList();
        while (l.Count > 1) { l.RemoveAt(l.Count - 1); string q = string.Join(" ", l).TrimEnd(','); if (Wide(q, size) <= w) return q; }
        return s;
    }
    // A tick, what it is for, how many it is
    private static Bx Tick(Bx p, float x, float y, float w, float h, bool on, string text, int count, string act, bool can = true)
    {
        var b = p.Add(new Bx { X = x - 4, Y = y, W = w + 8, H = h, Round = 4, Do = can ? act : null, Lit = can }); float m = h / 2;
        TickBox(b, 4, m, on, can);
        float cw = count < 0 ? 0 : Wide(count.ToString(Inv), 14) + 2; T(b, 31, m - 10, w - 27 - cw - 4, text, 14, can ? Txt : Mute); if (count >= 0) T(b, w + 4 - cw, m - 10, cw, count.ToString(Inv), 14, count > 0 ? Txt : Mute, false, 1);
        return b;
    }
    internal static void TickBox(Bx b, float x, float m, bool on, bool can = true)
    {
        var q = b.Add(new Bx { X = x, Y = m - 8.5f, W = 17, H = 17, Fill = on ? Main : Olr.Well, Edge = on ? Olr.MainEdge : can ? Olr.ActionEdge : Olr.Rule, Round = 4 });
        if (on) q.Add(new Bx { W = 15, H = 15, Sig = "tick", Draw = d => d.Path(new[] { 3.5f, 7.8f, 6.4f, 10.6f, 11.5f, 4.4f }, White, 1, 1.8f) });
    }
    // How many lines some words take in a width
    internal static int Lines(string s, float w, float size)
    {
        int n = 1; float at = 0, space = size * 0.38f;
        foreach (string word in (s ?? "").Split(' ')) { float ww = Wide(word, size) * 0.97f; if (at > 0 && at + space + ww > w) { n++; at = ww; } else at += (at > 0 ? space : 0) + ww; }
        return n;
    }
    // A reason with its sign before it, on as many lines as it takes; returns how high it is
    private const float LineH = 19;
    private static float Reason(Bx p, float x, float y, float w, char sign, string s, float size = 14)
    {
        T(p, x, y, 12, sign == '-' ? "\u2013" : sign.ToString(), size, sign == '+' ? Olr.GoodText : sign == '-' ? Olr.BadText : Olr.Accent, true);
        int n = Lines(s, w - 16, size); if (n == 1) { T(p, x + 16, y, w - 16, s, size); return LineH + 7; }
        p.Add(new Bx { X = x + 16, Y = y, W = w - 16, H = n * LineH + 1, Text = s, Size = size, Wrap = true }); return n * LineH + 7;
    }
    private static float Needs(string s, float w, float size = 14) => Lines(s, w - 16, size) * LineH + 7;
    // Reasons on one line, as many as there is room for
    private static void Line(Bx p, float x, float y, float w, IEnumerable<(char Sign, string Words)> all)
    {
        float end = x + w;
        foreach (var (sign, words) in all)
        {
            float ww = Wide(words, 13.5f), on = ww * 0.94f; if (x + 14 + on > end) continue;      // the letters take less than the room they are given
            T(p, x, y, 12, sign == '-' ? "\u2013" : sign.ToString(), 13.5f, sign == '+' ? Olr.GoodText : sign == '-' ? Olr.BadText : Olr.Accent, true);
            T(p, x + 14, y, Math.Min(ww, end - x - 14), words, 13.5f, Olr.Second); x += 14 + on + 18;
        }
    }
    private static void Known(Bx p, float x, float y, float w, double known, float h = 7)
    {
        p.Add(new Bx { X = x, Y = y, W = w, H = h, Fill = Olr.Lifted, Round = h / 2 }); float on = (float)(Math.Clamp(known, 0, 100) / 100 * w);
        if (on > 1) p.Add(new Bx { X = x, Y = y, W = Math.Max(h, on), H = h, Fill = Olr.Accent, Round = h / 2 });
    }
    // Hover icon and name, one size
    private static void Name(Bx b, float x, float mid, float w, Prospect p, float size, Recruiting f) { while (size > 13 && Full(Fit(p.P.Name, w - FaceIcon - 5, size, true), size, true) > w - FaceIcon - 5) size--; Who(b, x, mid, w, p.P, 0, size, true, White, Facts(p, f.Purse.Sign)); }
    private static void ClubOf(Bx b, float x, float mid, float w, Prospect p) { if (p.Free || !p.Club.Is) T(b, x, mid - 9.5f, w, p.Free ? "Free agent" : "Club not known", 13.5f, Soft); else ClubAt(b, x, mid, w, p.Club, Soft); }
    private static bool Dear(Prospect p, Recruiting f, FindView v) => v.Way != DealWay.Loan && !p.Ours && !double.IsNaN(f.Purse.Transfer) && FindRule.Fee(p) > Math.Max(0, f.Purse.Transfer);
    private static string Worth(Prospect p) => p.Free ? "Free" : p.ValueText;
    private static string Pay(Prospect p, Recruiting f, bool per = false) => double.IsNaN(p.Wage) ? "" : OfferFigures.Short(p.Wage, f.Purse.Sign) + (per && f.Purse.Per != "" ? " " + f.Purse.Per : "");
    private static uint RoleInk(double v) => Scale.Attr((float)v);
    private static void Unknown(Bx b, float x, float mid, float w, sbyte align, string s = "Not known") => T(b, x, mid - 9.5f, w, s, 13, Mute, false, align);

    // ---- who is looked at --------------------------------------------------------------------------------------------------------------------

    internal static List<Prospect> With(Recruiting f, FindView v) => v.With.Select(id => f.Found.Find(p => p.Id == id)).Where(p => p != null).ToList();

    // The position, its list as it stands, and the one of it that is looked at
    internal static (FindRule.Seek S, List<FindRule.Case> List, FindRule.Case Sel) Chosen(Recruiting f, RecruitView v)
    {
        if (f.Needs.Count == 0) return (null, new(), null);
        var n = f.Of(v.Pos) ?? f.Needs[0]; v.Pos = n.At.Key; var s = new FindRule.Seek(f, n, v.Find); var l = FindRule.Ordered(s);
        if (OfFind.Of(v.Find.Sort) is { } by && v.Cols.Has(OfFind, by.Key)) l = ColumnRule.Sorted(l, c => Of(f, v, s, c, by), by.Low);
        if (l.Count > FindRule.MostShown) l = l.Take(FindRule.MostShown).ToList();
        var sel = l.Find(c => c.P.Id == v.Sel) ?? l.FirstOrDefault(); v.Sel = sel?.P.Id ?? ""; return (s, l, sel);
    }

    private static void Find(Bx page, Recruiting f, RecruitView v, float w, float h, float y, float body)
    {
        var (s, list, sel) = Chosen(f, v); page.Pick = $"pos:{s?.N.At.Key}\nsel:{sel?.P.Id}"; float lw = LeftOf(w), cw = CaseOf(w), x = MidX(w), mw = MidW(w);
        var at = Ask(page, f, v, s, Left, y, lw, body);
        if (s == null)
        {
            var t = Panel(page, "list", x, y, mw + Space + cw, body, null);
            Nothing(t, f.OwnIn ? "No players yet" : Wait(f, "Reading your squad\u2026"), f.OwnIn ? "The positions come from your tactic and your players. They show here once FM has them." : "It takes a moment after a save has loaded.");
            return;
        }
        List(page, f, v, s, list, w, x, y, mw, body);
        Case(page, f, v, s, sel, x + mw + Space, y, cw, body);
        if (v.Find.Open != "") Hanging(page, f, v, s, w, h, at);
        else if (ColumnMenu.Draw(w, h, v.Cols, OfFind, v.Pick, Room(w), ColGap, "", (px, py) => Where(v, w, body)(px - x, py - y)) is { } menu) page.Add(menu);
    }
    private static void Nothing(Bx t, string title, string why)
    {
        T(t, 20, t.H / 2 - 32, t.W - 42, title, 18, White, true, 0);
        t.Add(new Bx { X = 60, Y = t.H / 2, W = t.W - 122, H = 44, Text = why, Size = 14, Ink = Soft, Wrap = true, Align = 0 });
    }

    // ---- what is needed, and where from ----------------------------------------------------------------------------------------------------

    private static Dictionary<string, (float X, float Y, float W)> Ask(Bx page, Recruiting f, RecruitView v, FindRule.Seek s, float x, float y, float w, float h)
    {
        var at = new Dictionary<string, (float, float, float)>(); var q = v.Find;
        var t = Panel(page, "ask", x, y, w, h, "What You Need"); float lw = Wide("Needs a player", 13) + 4; T(t, w - 2 - Pad - lw, 9.5f, lw, "Needs a player", 13, Soft); t.Add(new Bx { X = w - 2 - Pad - lw - 16, Y = HeadH / 2 - 4.5f, W = 8, H = 8, Fill = Olr.Gold, Round = 4 });
        bool tall = h > 900; float gap = tall ? 12 : 9, rh = tall ? 28 : h < 760 ? 23 : 25, lab = 21; var told = f.Told; var cuts = FindRule.Cuts(told, q.Way).ToList();
        float under = 12 + (lab - 1 + 34) + gap + (20 + 34) + gap + (lab + 2 * rh) + gap + (lab + cuts.Count * rh) + gap + 20 + 34 + 14, ph = Math.Clamp(h - 2 - HeadH - 12 - under, 190, 400);
        Pitch(page, f, v, x + 13, y + 1 + HeadH + 12, w - 26, ph);

        var b = page.Add(new Bx { Key = "want", X = x + 1, Y = y + 1 + HeadH + 12 + ph, W = w - 2, H = h - 2 - HeadH - 12 - ph }); float px = 14, iw = w - 2 - 28, half = (iw - 10) / 2, yy = 12;
        T(b, px, yy, iw, "Looking for", 13, Soft); yy += lab - 1; float sw = (float)Math.Floor(iw / 3);
        var seg = b.Add(new Bx { X = px, Y = yy, W = iw, H = 34, Edge = Olr.ActionEdge, Round = 4 });
        for (int i = 0; i < 3; i++)
        {
            var (want, name) = FindRule.Wants[i]; bool on = q.Want == want; float ww = i == 2 ? iw - 2 - 2 * sw : sw; var k = seg.Add(new Bx { X = i * sw, W = ww, H = 32, Fill = on ? Main : null, Round = on ? 3 : 0, Do = on ? null : "want:" + (int)want, Lit = !on });
            k.Add(new Bx { W = ww, H = 32, Text = name, Size = 14, Ink = on ? White : Txt, Bold = on, Align = 0 }); if (i > 0) seg.Add(new Bx { X = i * sw - 0.5f, W = 1, H = 32, Fill = Olr.ActionEdge });
        }
        yy += 34 + gap;
        void Box(string key, float bx, string label, string value, bool can) { at[key] = (x + 1 + bx, b.Y + yy + 20, half); Drop(b, bx, yy, half, label, value, can ? "open:" + key : null, q.Open == key); }
        var (with, without) = s == null ? (null, null) : FindRule.Roles(s.N, q); const string usual = "Usual for the position";
        Box("in", px, "In possession", with?.Name ?? usual, s?.N.With.Count > 1); Box("out", px + half + 10, "Out of possession", without?.Name ?? usual, s?.N.Without.Count > 1); yy += 54 + gap;
        T(b, px, yy, iw, "Where the players come from", 13, Soft); yy += lab; float one = (float)Math.Floor((iw - 12) * 0.585f);      // the second and the fourth are shorter words
        for (int i = 0; i < 4; i++) { var (src, name) = FindRule.Sources[i]; Tick(b, px + i % 2 * (one + 12), yy + i / 2 * rh, i % 2 == 0 ? one : iw - 12 - one, rh, (q.From & src) != 0, name, s == null ? 0 : s.From(src), "src:" + (int)src); }
        yy += 2 * rh + gap;
        T(b, px, yy, iw, "Leave out", 13, Soft); yy += lab; foreach (var (cut, name) in cuts) { Tick(b, px, yy, iw, rh, (q.Cuts & cut) != 0, name, s == null ? 0 : s.Out(cut), "cut:" + (int)cut); yy += rh; }
        yy = b.H - 14 - 54; int n = q.Picked.Count;
        Box("leagues", px, "Leagues", q.Leagues.Count == 0 && n == 0 ? "Not read yet" : n == 0 ? "None picked" : n == 1 ? q.Leagues.Find(l => q.Picked.Contains(l.Key))?.Name ?? "1 league" : $"{n} leagues", q.Leagues.Count > 0);
        Box("way", px + half + 10, "Kind of deal", FindRule.Ways[(int)q.Way].Name, true);
        return at;
    }

    // Every position of the tactic with our own players there, and how many of those found are better
    internal static List<(Need N, float X, float Y)> Spots(List<Need> needs)
    {
        // the middle of the pitch at even steps from the goalkeeper up; those at the sides between them, as far up as they play
        var mid = needs.Where(n => n.At.X == 0).Select(n => n.At.Y).Distinct().OrderBy(v => v).ToList(); const float low = 0.91f, high = 0.105f; var r = new List<(Need, float, float)>();
        float Up(float y)
        {
            if (mid.Count < 2) return low + (high - low) * y / 5; float step = (high - low) / (mid.Count - 1); int i = mid.FindLastIndex(m => m <= y); if (i < 0) return low; if (i == mid.Count - 1) return high + (mid[i] < y ? 0 : 0);
            return low + step * (i + (y - mid[i]) / (mid[i + 1] - mid[i]));
        }
        foreach (float side in new[] { -1f, 0, 1 }) { float last = 2; foreach (var n in needs.Where(n => Math.Sign(n.At.X) == Math.Sign(side)).OrderBy(n => n.At.Y)) { float y = Math.Max(0.1f, Math.Min(Up(n.At.Y), last - 0.165f)); last = y; r.Add((n, side == 0 ? 0.5f : side < 0 ? 0.155f : 0.845f, y)); } }
        return r;
    }
    private static void Pitch(Bx page, Recruiting f, RecruitView v, float x, float y, float w, float h)
    {
        var t = page.Add(new Bx { Key = "pitch", X = x, Y = y, W = w, H = h, Fill = Olr.Pitch, Round = 4, Clip = true });
        t.Add(new Bx { W = w, H = h, Draw = d =>
        {
            for (int i = 0; i < 6; i += 2) d.Rect(0, h * i / 6, w, h / 6, Olr.PitchMown, 1); const uint c = Olr.White; const float a = 0.16f, q = 1.3f; float l = 9, r = w - 9, u = 7, b = h - 7, m = w / 2, bw = w * 0.235f, bh = h * 0.13f;
            d.Path(new[] { l, u, r, u, r, b, l, b }, c, a, q, true); d.Line(l, h / 2, r, h / 2, c, a, q); d.Ring(m, h / 2, h * 0.105f, c, a, q); d.Path(new[] { m - bw, u, m - bw, u + bh, m + bw, u + bh, m + bw, u }, c, a, q); d.Path(new[] { m - bw, b, m - bw, b - bh, m + bw, b - bh, m + bw, b }, c, a, q);
        } });
        bool faces = h >= 262; float face = h >= 380 ? 34 : 30, over = face * 0.76f;
        foreach (var (n, sx, sy) in Spots(f.Needs))
        {
            bool on = n.At.Key == v.Pos, need = n.State >= 2; int k = FindRule.Better(f, n, v.Find); string say = k > 0 ? $"{k} better" : "None"; float pw = Wide(n.At.Pill, 11.5f, true) * 0.72f + 13, tw = Wide(say, 13.5f, true) * 0.94f + 3, bw = 3 + pw + 7 + tw + 9;
            var own = RecruitRule.Here(n).Where(p => p.P.Is).Take(Math.Min(3, Math.Max(1, n.Places))).ToList(); float fw = faces && own.Count > 0 ? face + (own.Count - 1) * over : 0, sw = Math.Max(bw, fw), sh = (fw > 0 ? face - 4 : 0) + 23;
            float cx = Math.Clamp(sx * w, sw / 2 + 2, w - sw / 2 - 2), cy = Math.Clamp(sy * h, sh / 2 + 1, h - sh / 2 - 1);
            var b = t.Add(new Bx { X = cx - sw / 2, Y = cy - sh / 2, W = sw, H = sh, Do = "pos:" + n.At.Key, Hand = true, TipTitle = n.At.Title, Tip = Here(n) });
            for (int i = 0; i < own.Count && fw > 0; i++) b.Add(new Bx { X = (sw - fw) / 2 + i * over, Y = 0, W = face, H = face, Face = own[i].P });
            var g = b.Add(new Bx { X = (sw - bw) / 2, Y = sh - 23, W = bw, H = 23, Fill = on ? Main : Olr.Deep, FillA = on ? 1 : 0.86f, Edge = on ? Olr.FaceRing : need ? Olr.Gold : Olr.EdgeStrong, Round = 11.5f });
            var q = g.Add(new Bx { X = 2, Y = 2, W = pw, H = 17, Fill = n.At.Ink, Round = 8.5f }); q.Add(new Bx { W = pw, H = 17, Text = n.At.Pill, Size = 11.5f, Ink = White, Bold = true, Narrow = true, Align = 0 });
            T(g, 2 + pw + 3, 1, tw + 8, say, 13.5f, on ? White : need ? Olr.Gold : White, true, 0);
        }
    }
    private static List<(string, string)> Here(Need n)
    {
        var l = RecruitRule.Here(n).Take(5).Select(p => (p.P.Name, p.Now.Known ? RecruitRule.StarText(p.Now.Value) : "")).ToList(); if (l.Count == 0) l.Add(("You have nobody here", "")); if (n.Why != "") l.Insert(0, (n.Why, "")); return l;
    }

    // ---- what hangs open ---------------------------------------------------------------------------------------------------------------------

    private static void Hanging(Bx page, Recruiting f, RecruitView v, FindRule.Seek s, float w, float h, Dictionary<string, (float X, float Y, float W)> at)
    {
        var q = v.Find; if (!at.TryGetValue(q.Open, out var o)) return;
        var back = page.Add(new Bx { Key = "menu", W = w, H = h, Do = "open:" });
        if (q.Open == "leagues") { Leagues(back, q, o.X, h); return; }
        var rows = q.Open == "way" ? FindRule.Ways.Select(x => (Text: x.Name, Note: "", Act: "way:" + (int)x.Of, On: x.Of == q.Way)).ToList()
            : (q.Open == "in" ? s.N.With : s.N.Without).Select(j => (Text: j.Name, Note: j.Own ? "In your tactic" : "", Act: $"role:{q.Open}:{j.Mask}", On: ReferenceEquals(j, q.Open == "in" ? FindRule.Roles(s.N, q).With : FindRule.Roles(s.N, q).Without))).ToList();
        const float rh = 34; float bw = Math.Max(o.W, rows.Max(r => Wide(r.Text, 14) + (r.Note == "" ? 0 : Wide(r.Note, 13) + 20)) + 36), all = rows.Count * rh + 10, most = h - 24, bh = Math.Min(all, Math.Min(most, 11 * rh + 10)), y = o.Y + 36 + bh <= h - 8 ? o.Y + 36 : Math.Max(8, o.Y - 2 - bh - (q.Open == "way" ? 20 : 0));
        var b = back.Add(new Bx { X = o.X, Y = y, W = bw, H = bh, Fill = Olr.Bar, Edge = Olr.EdgeStrong, Round = 6, Do = "stay", Solid = true }); var into = all > bh ? b.Add(new Bx { X = 0, Y = 4, W = bw - 2, H = bh - 10, Scrolls = true }) : b; float ry = all > bh ? 0 : 4;
        foreach (var r in rows)
        {
            var k = into.Add(new Bx { X = 4, Y = ry, W = bw - 10, H = rh, Round = 4, Fill = r.On ? Olr.Picked : null, Do = r.Act, Lit = !r.On }); float nw = r.Note == "" ? 0 : Wide(r.Note, 13) + 4;
            T(k, 10, 7, bw - 30 - nw, r.Text, 14, r.On ? White : Txt, r.On); if (nw > 0) T(k, bw - 20 - nw, 7.5f, nw, r.Note, 13, Soft, false, 1); ry += rh;
        }
    }
    private static void Leagues(Bx back, FindView q, float x, float h)
    {
        const float w = 470, rh = 30; float bh = Math.Min(640, h - 24);
        var b = back.Add(new Bx { X = x, Y = h - 12 - bh, W = w, H = bh, Fill = Olr.Bar, Edge = Olr.EdgeStrong, Round = 8, Do = "stay", Solid = true }); float iw = w - 2, at = 46;
        Head2(b, Pad, 11, "Leagues to Look In"); T(b, iw - Pad - 190, 13, 190, q.Busy ? "Reading their players\u2026" : $"{q.Picked.Count} of {q.Most} picked", 13.5f, Soft, false, 1);
        // the ready-made ones
        float cx = Pad; foreach (var k in LeaguePick.Quicks(q.Leagues)) { float cw = Wide(k.Text, 13) + 22; if (cx + cw > iw - Pad) { cx = Pad; at += 34; } var c = b.Add(new Bx { X = cx, Y = at, W = cw, H = 28, Fill = Olr.Action, Edge = Olr.ActionEdge, Round = 4, Do = "quick:" + k.Text, Lit = true }); c.Add(new Bx { W = cw - 2, H = 26, Text = k.Text, Size = 13, Align = 0 }); cx += cw + 7; }
        if (cx > Pad) at += 38; Hair(b, 0, at, iw, 0.12f); at += 1;
        var rows = new List<(string Nation, LeaguePick.Entry L)>(); foreach (var (nation, l) in LeaguePick.Countries(q.Leagues)) { rows.Add((nation == "" ? "Others" : nation, null)); rows.AddRange(l.Select(e => (nation, e))); }
        bool full = q.Picked.Count >= q.Most; float foot = 52;
        b.Add(new Bx { X = Pad, Y = at, W = iw - Pad - 4, H = bh - 2 - at - foot, Scrolls = true, Sig = "find leagues", Rows = rows.Count, RowH = rh, Holds = TrainingPeople.Said(rows.Select(r => r.L == null ? r.Nation : $"{r.L.Key}{q.Picked.Contains(r.L.Key)}{full}")), Row = i =>
        {
            var r = new Bx { Y = i * rh, W = iw - Pad - 20, H = rh }; var (nation, l) = rows[i];
            if (l == null) { T(r, 0, 8, r.W, nation, 13, Olr.Accent, true); return r; }
            bool on = q.Picked.Contains(l.Key); Tick(r, 4, 0, r.W - 8, rh, on, l.Name + (l.Ours ? ", your league" : ""), -1, "league:" + l.Key, on || !full); return r;
        } });
        Hair(b, 0, bh - 2 - foot, iw, 0.12f); if (full) T(b, Pad, bh - 2 - foot + 16, 300, $"{q.Most} is the most. Remove one to add another", 13, Olr.Amber); Button(b, iw - Pad - 90, bh - 2 - foot + 10, 90, "Done", "open:", true, h: 32);
    }
}
