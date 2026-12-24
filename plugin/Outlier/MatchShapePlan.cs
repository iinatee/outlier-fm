using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// Where everything beside the pitch stands on Tactics in a match, as drawn (Fm Skin/screens/matchday-overhaul/v2, drawing 4): who is on, who sits
// on the bench, and at the right what could be changed, what is left to change, what is at work and who stands out on the other side. In the menus'
// units; MatchShape draws it 1.434 times as large (Bx.Zoom). The pitch, the row over it and the bar under it are FM's own.
internal static class MatchShapePlan
{
    internal const float SideW = 468, MinW = 1000, NeedH = 640, Gap = 26;
    private const uint Soft = MatchNowPlan.Soft, Mute = MatchNowPlan.Mute, Text = MatchNowPlan.Text, Line = 0x24303D, Even = 0x17202B, Off = 0xEF5B57, On = 0x17CF7A, Warn = 0xF0A03A;
    internal static readonly string[] Parts = { "ground", "eleven", "bench", "worth", "left", "work", "them" };

    internal static bool Fits(float w, float h) => w >= MinW && h >= NeedH;
    internal static bool Wide(float w) => w >= 1560;
    internal static float Main(float w) => Wide(w) ? w - SideW - 2 * Gap : w;

    // How high a row is: as drawn while there is room, closer with a bench of a friendly's length
    internal static (float Eleven, float Bench) Rows(ShapeFacts f, float h)
    {
        int a = Math.Max(11, ShapeRule.Eleven(f).Count), b = Math.Max(1, ShapeRule.Bench(f).Count); float room = h - 24 - 50 - 4, top = Math.Min(34, room / (a + b * 0.93f));
        return (top, Math.Min(32, (room - top * a) / b));
    }

    internal static Bx Build(ShapeFacts f, float w, float h)
    {
        var page = new Bx { W = w, H = h };
        foreach (string k in Parts) if (Part(f, k, w, h) is { } t) page.Add(t);
        return page;
    }

    internal static Bx Part(ShapeFacts f, string key, float w, float h) => key switch
    {
        "ground" => Ground(f, w, h), "eleven" => Eleven(f, w, h), "bench" => Bench(f, w, h), _ when !Wide(w) => null,
        "worth" => Worth(f, w), "left" => Left(f, w), "work" => Work(f, w), _ => Them(f, w, h)
    };

    private static Bx Ground(ShapeFacts f, float w, float h)
    {
        var t = new Bx { Key = "ground", W = w, H = h };
        if (Wide(w)) t.Add(new Bx { X = Main(w) + Gap - 1, Y = 4, W = 1, H = h - 8, Fill = MatchNowPlan.Rule });
        return t;
    }

    // ---- the two lists ------------------------------------------------------------------------------------------------------------------------------------------

    // Where each figure ends or begins: what is spared goes to the names and to what is said at the right. Least of use goes first where there is little room
    private readonly record struct Cols(float Icon, float Name, float NameW, float Fit, float Rate, float Mood, float Pass, float Key, float Xg, float Km, float Says, float SaysW);
    private static Cols At(float w)
    {
        bool mood = w >= 1090, km = w >= 1000; float spare = Math.Max(0, w - 1213), name = 306, x = name + 150 + spare * 0.3f, fit = x + 20, rate = fit + 174, at = rate + 19, m = mood ? at : -1; if (mood) at += 106 + spare * 0.1f;
        float pass = at + 50, key = pass + 42, xg = key + 46, k = km ? xg + 46 : -1, says = (km ? k : xg) + 21;
        return new Cols(288, name, x - name, fit, rate, m, pass, key, xg, k, says, w - says - 4);
    }

    // Where the button of a man's role stands on the page: FM's own list of roles is opened there
    internal static (float X, float Y, float W, float H)? RoleAt(ShapeFacts f, int no, bool with, float w, float h)
    {
        int i = ShapeRule.Eleven(f).FindIndex(m => m.No == no); if (i < 0) return null;
        var (rh, _) = Rows(f, h); float high = Math.Min(25, rh - 5); return (with ? 73 : 145, 24 + i * rh + (rh - 1) / 2 - high / 2, 65, high);
    }
    // Whose row is at a place on the page: one on the pitch (Bench false) or on the bench
    internal static (ShapeMan Man, bool Bench)? RowAt(ShapeFacts f, float x, float y, float w, float h)
    {
        if (x < 0 || x > Main(w)) return null;
        var (rh, bh) = Rows(f, h); var l = ShapeRule.Eleven(f); int i = (int)MathF.Floor((y - 24) / rh); if (y >= 24 && i < l.Count) return (l[i], false);
        var b = ShapeRule.Bench(f); float top = 24 + Math.Max(11, l.Count) * rh + 14 + 36; i = (int)MathF.Floor((y - top) / bh); return y >= top && i < b.Count ? (b[i], true) : null;
    }

    private static void Head(Bx t, float y, string s, float x, sbyte align, float w = 120) => t.Add(new Bx { X = align > 0 ? x - w : x, Y = y + 2, W = w, H = 19, Text = s, Size = 12.5f, Ink = Mute, Align = align });

    private static Bx Eleven(ShapeFacts f, float w, float h)
    {
        w = Main(w); var (rh, _) = Rows(f, h); var l = ShapeRule.Eleven(f); var t = new Bx { Key = "eleven", W = w, H = 24 + Math.Max(11, l.Count) * rh }; var c = At(w); var all = ShapeRule.All(f);
        MatchNowPlan.Head(t, 4, 0, 240, "On the pitch");
        Head(t, 0, "Condition", c.Fit, -1); Head(t, 0, "Rating", c.Rate, 1); if (c.Mood > 0) Head(t, 0, "Body language", c.Mood, -1); Head(t, 0, "Passes", c.Pass, 1); Head(t, 0, "Key", c.Key, 1); Head(t, 0, "xG", c.Xg, 1); if (c.Km > 0) Head(t, 0, "Km", c.Km, 1); Head(t, 0, "What stands out", c.Says, -1, c.SaysW);
        if (l.Count == 0) { Sheet.T(t, 4, 34, w, f.Known ? "" : "Reading the team", 14, Mute); return t; }
        var going = ShapeRule.Changes(f).Where(s => s.Off != null).Select(s => s.Off.No).ToHashSet(); var picked = f.Picked >= 0 ? f.Of(f.Picked) : null;
        for (int i = 0; i < l.Count; i++) Man(t, f, l[i], i, 24 + i * rh, w, rh, c, all, going.Contains(l[i].No), picked);
        return t;
    }

    private static Bx Row(Bx t, float y, float w, float h, int i, uint? tint, string does)
    {
        var r = t.Add(new Bx { Y = y, W = w, H = h, Do = does, Lit = does != null });
        r.Add(tint is { } c ? new Bx { W = w, H = h - 1, Fill = c, FillA = 0.17f } : new Bx { W = w, H = h - 1, Fill = Even, FillA = i % 2 == 0 ? 0.85f : 0 });
        if (tint is { } e) r.Add(new Bx { W = 3, H = h - 1, Fill = e });
        return r;
    }

    // face, number, hover icon and name, at the same places in both lists
    private static float Who(Bx r, ShapeMan m, float mid, float rh, Cols c, string marks)
    {
        float face = Math.Min(27, rh - 4); r.Add(new Bx { X = 242 - face / 2, Y = mid - face / 2, W = face, H = face, Face = m.M.P });
        r.Add(new Bx { X = 256, Y = mid - 11, W = 26, H = 22, Text = m.No > 0 ? m.No.ToString(Sheet.Inv) : "", Size = 13.5f, Ink = Mute, Align = 1, Live = m.No + "n" });
        if (m.M.P.Ref != null) r.Add(new Bx { X = c.Icon, Y = mid - 11, W = Sheet.FaceIcon, H = 22, Icon = m.M.P });
        var l = marks == "" ? new List<Bx>() : MatchNowPlan.Marks(m.M); float room = c.NameW - 4 - l.Sum(q => q.W + 5) - (marks == "off" ? 34 : 0);
        string name = Sheet.Fitted(m.M.Says, room, 15, true); if (Sheet.Wide(name, 10.5f, true) > room) name = NowRule.Halved(name);
        float size = Math.Min(15, rh * 0.52f); while (size > 8.5f && Sheet.Wide(name, size, true) > room) size -= 0.5f;
        float wide = Math.Min(room, Sheet.Wide(name, size, true)); r.Add(new Bx { X = c.Name, Y = mid - 11, W = wide + 4, H = 22, Text = name, Size = size, Ink = Sheet.White, Bold = true });
        float x = c.Name + wide + 7; foreach (var q in l) { q.X = x; q.Y = mid - q.H / 2; r.Add(q); x += q.W + 5; }
        return x;
    }

    internal static uint FitInk(double v) => double.IsNaN(v) ? Mute : v >= 90 ? 0x17CF7Au : v >= 80 ? 0x46B84Bu : v >= 71 ? 0x93C23Au : v >= 64 ? 0xE8C22Eu : v >= 55 ? 0xF19A2Bu : 0xE8564Eu;
    private static void Fit(Bx r, ShapeMan m, float x, float mid)
    {
        double v = m.M.Fit; const float bar = 60; r.Add(new Bx { X = x, Y = mid - 3.5f, W = bar, H = 7, Fill = MatchNowPlan.Track, Round = 3.5f });
        r.Add(new Bx { X = x, Y = mid - 3.5f, W = double.IsNaN(v) ? 0 : bar * (float)Math.Clamp(v / 100, 0.04, 1), H = 7, Fill = FitInk(v), Round = 3.5f, Live = m.No + "fb" });
        r.Add(new Bx { X = x + bar + 4, Y = mid - 11, W = 42, H = 22, Text = double.IsNaN(v) ? "" : $"{v:0}%", Size = 14, Ink = FitInk(v), Align = 1, Live = m.No + "f" });
    }

    // FM's words for how he looks, in its colours: from good to bad its numbers go down (matchdata.py; 12 and 13 are Normal and Calm)
    internal static uint MoodInk(int level) => level < 0 || level is 12 or 13 ? Soft : level > 13 ? 0x2FC47Au : level >= 8 ? 0xF0A03Au : 0xE8664Fu;
    internal static uint HappyInk(int step) => step switch { 1 or 2 => 0xE8664Fu, 3 => 0xF0A03Au, 5 => 0x7CC63Fu, 6 or 7 => 0x17CF7Au, _ => Soft };      // ShapeRule.Happy

    // a role in letters: a press opens FM's own list of roles there
    private static void Role(Bx r, float x, float mid, float h, string s, string does)
    {
        if (s == "") return;
        var b = r.Add(new Bx { X = x, Y = mid - h / 2, W = 65, H = h, Fill = does == null ? 0u : 0x1A232Fu, Edge = does == null ? 0u : 0x36434Fu, Round = 4, Do = does, Lit = does != null });
        b.Add(new Bx { X = 7, Y = h / 2 - 11, W = 42, H = 20, Text = s, Size = 13, Ink = does == null ? Soft : Text, Bold = true }); if (does != null) b.Add(new Bx { X = 48, Y = h / 2 - 5, W = 9, H = 8, Draw = p => { p.Line(1, 1.5f, 4.5f, 5, Mute, 1, 1.6f); p.Line(4.5f, 5, 8, 1.5f, Mute, 1, 1.6f); }, Sig = "v" });
    }

    private static void Man(Bx t, ShapeFacts f, ShapeMan m, int i, float y, float w, float rh, Cols c, IReadOnlyCollection<NowMan> all, bool off, ShapeMan picked)
    {
        float mid = (rh - 1) / 2, h = Math.Min(25, rh - 5); bool fits = picked != null && ShapeRule.Fits(picked, m); var q = m.M;
        var r = Row(t, y, w, rh, i, off ? Off : fits ? On : null, picked != null ? $"swap:{m.No}:{picked.No}" : "man:" + q.Id);
        Sheet.Pill(r, 6, mid, 58, Math.Min(22, rh - 6), NowRule.Place(q.Pos), Spots.Colour(q.Pos), 12);
        Role(r, 73, mid, h, m.With, f.RolesWith ? "role:1:" + m.No : null); Role(r, 145, mid, h, m.Without, f.RolesWithout ? "role:0:" + m.No : null);
        Who(r, m, mid, rh, c, off ? "off" : "on"); if (off) r.Add(new Bx { X = c.Fit - 38, Y = mid - 11, W = 30, H = 22, Text = "Off", Size = 13.5f, Ink = Off, Bold = true, Align = 1 });
        Fit(r, m, c.Fit, mid);
        void Fig(float x, string s, uint ink, string k, float size = 14, bool bold = false, sbyte align = 1, float wide = 60) => r.Add(new Bx { X = align > 0 ? x - wide : x, Y = mid - 11, W = wide, H = 22, Text = s, Size = size, Ink = ink, Bold = bold, Align = align, Live = m.No + k });
        double V(int k) => q.V[k]; uint If(double v) => v > 0 ? Soft : 0x66727Fu;
        Fig(c.Rate, q.Rating > 0 ? q.Rating.ToString("0.0", Sheet.Inv) : "", Sheet.RatingInk(q.Rating), "r", 16, true); if (c.Mood > 0) Fig(c.Mood, q.Mood, MoodInk(q.MoodLevel), "m", 14, false, -1, c.Pass - c.Mood - 52);
        Fig(c.Pass, double.IsNaN(V(NowRule.Pass)) ? "" : NowRule.Write(V(NowRule.Pass), 'n') + (double.IsNaN(V(NowRule.PassOf)) ? "" : "/" + NowRule.Write(V(NowRule.PassOf), 'n')), If(V(NowRule.PassOf)), "p");
        Fig(c.Key, NowRule.Write(V(NowRule.Key), 'n'), If(V(NowRule.Key)), "k", 14, false, 1, 40); Fig(c.Xg, NowRule.Write(V(NowRule.Xg), 'g'), If(V(NowRule.Xg)), "x", 14, false, 1, 44); if (c.Km > 0) Fig(c.Km, NowRule.Write(V(NowRule.Km), 'k'), If(V(NowRule.Km)), "d", 14, false, 1, 44);
        var (says, bad) = ShapeRule.Stands(q, all); if (says == "") says = ShapeRule.Fms(m, f);
        Says(r, says, bad ? Warn : Soft, m.No + "s", c, mid);
    }

    private static void Says(Bx r, string s, uint ink, string live, Cols c, float mid)
    {
        s = ShapeRule.Within(s, c.SaysW, 12);
        r.Add(new Bx { X = c.Says, Y = mid - 11, W = c.SaysW, H = 22, Text = s == "" ? "–" : s, Size = Shrunk(s, c.SaysW, 14, false), Ink = s == "" ? 0x5C6875u : ink, Live = live });
    }

    private static Bx Bench(ShapeFacts f, float w, float h)
    {
        w = Main(w); var (rh, bh) = Rows(f, h); var l = ShapeRule.Bench(f); int n = Math.Max(11, ShapeRule.Eleven(f).Count); var t = new Bx { Key = "bench", Y = 24 + n * rh + 14, W = w, H = 36 + Math.Max(1, l.Count) * bh }; var c = At(w);
        t.Add(new Bx { W = w, H = 1, Fill = Line }); MatchNowPlan.Head(t, 4, 11, 240, "On the bench");
        float plays = c.Mood > 0 ? c.Pass - 48 + 38 : c.Rate + 19;
        var picked = f.Picked >= 0 ? f.Of(f.Picked) : null;
        if (picked != null) t.Add(new Bx { X = 146, Y = 12, W = c.Fit - 150, H = 20, Text = $"{picked.M.Says} on for whom?", Size = 13.5f, Ink = On, Bold = true });
        Head(t, 11, "Condition", c.Fit, -1); Head(t, 11, "Season", c.Rate, 1); if (c.Mood > 0) Head(t, 11, "Playing time", c.Mood, -1); Head(t, 11, "Can play", plays, -1); Head(t, 11, "Could come on for", c.Says, -1, c.SaysW);
        var on = ShapeRule.Changes(f).Where(s => s.On != null).ToDictionary(s => s.On.No, s => s.Off);
        for (int i = 0; i < l.Count; i++)
        {
            var m = l[i]; float mid = (bh - 1) / 2; bool comes = on.TryGetValue(m.No, out var off), his = f.Picked == m.No; int no = m.No;
            var r = Row(t, 36 + i * bh, w, bh, i, comes || his ? On : null, comes ? null : his ? "pick:-1" : "pick:" + no);
            Sheet.Pill(r, 6, mid, 58, Math.Min(22, bh - 6), $"S{i + 1}", 0x323E4C, 12, Soft);
            if (comes || his) r.Add(new Bx { X = 73, Y = mid - 11, W = 146, H = 22, Text = his ? "Press who goes off" : off == null ? "Comes on" : "On for " + off.M.Says, Size = Shrunk("On for " + (off?.M.Says ?? ""), 146), Ink = On, Bold = true });
            Who(r, m, mid, bh, c, ""); Fit(r, m, c.Fit, mid);
            r.Add(new Bx { X = c.Rate - 60, Y = mid - 11, W = 60, H = 22, Text = m.Season > 0 ? m.Season.ToString("0.00", Sheet.Inv) : "", Size = 14.5f, Ink = Sheet.RatingInk(m.Season), Bold = true, Align = 1, Live = no + "r" });
            if (c.Mood > 0) r.Add(new Bx { X = c.Mood, Y = mid - 11, W = plays - c.Mood - 6, H = 22, Text = m.Happy, Size = Shrunk(m.Happy, plays - c.Mood - 6, 14, false), Ink = HappyInk(m.HappyLevel), Live = no + "h" });
            r.Add(new Bx { X = plays, Y = mid - 11, W = c.Says - plays - 8, H = 22, Text = m.Plays, Size = Shrunk(m.Plays, c.Says - plays - 8, 14, false), Ink = Soft, Live = no + "c" });
            var (says, bad) = ShapeRule.For(f, m); if (!comes) Says(r, says, bad ? Warn : Soft, no + "s", c, mid);
        }
        return t;
    }
    private static float Shrunk(string s, float w, float size = 13.5f, bool bold = true) { while (size > 9 && Sheet.Wide(s, size, bold) * 1.03f > w) size -= 0.5f; return size; }

    // ---- at the right -------------------------------------------------------------------------------------------------------------------------------------------

    private const float WorthY = 0, LeftY = 266, WorkY = 340, ThemY = 474;
    private static Bx Side(string key, float w, float y, float h, string title, string right = "", string live = null)
    {
        var t = new Bx { Key = key, X = w - SideW, Y = y, W = SideW, H = h }; if (y > 0) t.Add(new Bx { W = SideW, H = 1, Fill = Line });
        MatchNowPlan.Head(t, 0, y > 0 ? 12 : 0, SideW, title, right, live); return t;
    }

    private static Bx Worth(ShapeFacts f, float w)
    {
        var t = Side("worth", w, WorthY, LeftY - 8, "Worth a change", "From condition, rating and cards"); var l = ShapeRule.Worth(f, 3);
        if (l.Count == 0) { t.Add(new Bx { Y = 34, W = SideW, H = 22, Text = f.Subs == 0 ? "No substitutions left." : f.Known ? "Nobody asks to come off at the moment." : "", Size = 14, Ink = Soft }); return t; }
        for (int i = 0; i < l.Count; i++)
        {
            var s = l[i]; float y = 28 + i * 77; const float mid = 35, face = 44; var r = t.Add(new Bx { Y = y, W = SideW, H = 74 }); if (i > 0) r.Add(new Bx { W = SideW, H = 1, Fill = Line });
            void One(float x, float wide, ShapeMan m, uint ring, string says, uint ink)
            {
                r.Add(new Bx { X = x, Y = mid - face / 2, W = face, H = face, Edge = ring, Round = face / 2 }); r.Add(new Bx { X = x + 2.5f, Y = mid - face / 2 + 2.5f, W = face - 5, H = face - 5, Face = m.M.P });
                if (m.M.P.Ref != null) r.Add(new Bx { X = x + face + 9, Y = mid - 21, W = Sheet.FaceIcon, H = 22, Icon = m.M.P });
                string n = Sheet.Fitted(m.M.Says, wide - face - 29, 15, true); r.Add(new Bx { X = x + face + 27, Y = mid - 21, W = wide - face - 27, H = 22, Text = n, Size = Shrunk(n, wide - face - 29, 15), Ink = Sheet.White, Bold = true });
                r.Add(new Bx { X = x + face + 9, Y = mid, W = wide - face - 9, H = 20, Text = says, Size = Shrunk(says, wide - face - 10, 13, false), Ink = ink, Live = $"{i}{(x > 0 ? "on" : "off")}" });
            }
            const float half = 184; One(0, half, s.Off, 0xD8504B, ShapeRule.Why(s.Off), Soft); r.Add(new Bx { X = half + 4, Y = mid - 7, W = 18, H = 14, Draw = p => { p.Line(1, 7, 16, 7, Mute, 1, 1.6f); p.Line(11, 2, 16, 7, Mute, 1, 1.6f); p.Line(11, 12, 16, 7, Mute, 1, 1.6f); }, Sig = "to" });
            float bw = s.Waits ? 72 : 58; One(half + 34, SideW - half - 34 - bw - 6, s.On, 0x1FBF74, ShapeRule.Offer(s.On, s.Off), Soft);
            if (!s.Waits) { MatchNowPlan.Button(r, SideW - bw, mid - 15, "Swap", $"swap:{s.Off.No}:{s.On.No}", true, bw); continue; }
            var b = r.Add(new Bx { X = SideW - bw, Y = mid - 15, W = bw, H = 30, Fill = 0x12291F, Edge = 0x1C6B45, Round = 5 }); b.Add(new Bx { X = -1, Y = -1, W = bw, H = 30, Text = "Waiting", Size = 13.5f, Ink = On, Bold = true, Align = 0 });
        }
        return t;
    }

    // a dot for each substitution or stoppage: full while it is there to use
    private static Bx Left(ShapeFacts f, float w)
    {
        var t = Side("left", w, LeftY, WorkY - LeftY - 6, "Left to use"); float x = 0;
        void Dots(string name, int left, int of)
        {
            if (of <= 0) return;
            float n = Sheet.Wide(name, 14) * 1.04f + 4; t.Add(new Bx { X = x, Y = 38, W = n, H = 22, Text = name, Size = 14, Ink = Soft }); x += n + 14;
            if (of > 7) { t.Add(new Bx { X = x, Y = 38, W = 70, H = 22, Text = $"{left} of {of}", Size = 15, Ink = Sheet.White, Bold = true, Live = name }); x += 92; return; }
            for (int i = 0; i < of; i++, x += 20) t.Add(i < left ? new Bx { X = x, Y = 42, W = 14, H = 14, Fill = 0x8DB5E6, Round = 7 } : new Bx { X = x, Y = 42, W = 14, H = 14, Edge = 0x4A5868, Round = 7 });
            x += 32;
        }
        Dots("Substitutions", f.Subs, f.SubsOf); Dots("Stoppages", f.Stops, f.StopsOf);
        return t;
    }

    private static Bx Work(ShapeFacts f, float w)
    {
        var t = Side("work", w, WorkY, ThemY - WorkY - 6, "At work now"); float y = 38;
        void Say(string what, string s, string right, uint ink)
        {
            t.Add(new Bx { Y = y, W = 96, H = 22, Text = what, Size = 14, Ink = Mute }); float r = right == "" ? 0 : Sheet.Wide(right, 13) * 1.04f + 6, room = SideW - 100 - r;
            t.Add(new Bx { X = 100, Y = y, W = room, H = 22, Text = s, Size = Shrunk(s, room, 14.5f), Ink = ink, Bold = ink != Mute, Live = what }); if (r > 0) t.Add(new Bx { X = SideW - r, Y = y, W = r, H = 22, Text = right, Size = 13, Ink = Mute, Align = 1, Live = what + "r" });
            y += 28;
        }
        if (f.Mentality != "") Say("Mentality", f.Mentality, !f.Compared ? "" : f.Bolder > 0 ? "bolder than at kick-off" : f.Bolder < 0 ? "more careful than at kick-off" : "as at kick-off", Text);
        var (tweaks, more) = Listed(f.Tweaks, SideW - 104, 13); Say("Tweaks", tweaks == "" ? f.TweakN > 0 ? $"{f.TweakN} active" : "None" : tweaks, more > 0 ? $"and {more} more" : "", f.TweakN + f.Tweaks.Count == 0 ? Mute : Text);
        Say("Last shout", f.Shout == "" ? "None" : f.Shout, "", f.Shout == "" ? Mute : Text);
        return t;
    }

    // The names that have the room at a size to be read, and how many are left over
    internal static (string Text, int More) Listed(IReadOnlyList<string> l, float w, float size)
    {
        for (int n = l.Count; n > 0; n--) { string s = string.Join(", ", l.Take(n)); if (n == 1 || Sheet.Wide(s, size, true) * 1.03f <= w - (n < l.Count ? 78 : 0)) return (s, l.Count - n); }
        return ("", 0);
    }

    private static Bx Them(ShapeFacts f, float w, float h)
    {
        var s = f.Match?.Of(!f.Home); string name = s?.Short ?? "", title = name == "" ? "The other side now" : name + " now"; if (MatchNowPlan.Caps(title) > SideW - 90) title = "The other side now";
        var t = Side("them", w, ThemY, h - ThemY, title, s?.Shape ?? "", "shape"); var l = ShapeRule.Theirs(f); var all = ShapeRule.All(f); float rh = 34, y = 38;
        foreach (var m in l)
        {
            var r = t.Add(new Bx { X = -6, Y = y, W = SideW + 12, H = rh, Do = "man:" + m.Id, Lit = true }); const float mid = 17; y += rh;
            Sheet.Pill(r, 6, mid, 58, 22, NowRule.Place(m.Pos), Spots.Colour(m.Pos), 12); r.Add(new Bx { X = 74, Y = mid - 13.5f, W = 27, H = 27, Face = m.P }); if (m.P.Ref != null) r.Add(new Bx { X = 108, Y = mid - 11, W = Sheet.FaceIcon, H = 22, Icon = m.P });
            string n = Sheet.Fitted(m.Says, 110, 15, true); r.Add(new Bx { X = 126, Y = mid - 11, W = 114, H = 22, Text = n, Size = Shrunk(n, 110, 15), Ink = Sheet.White, Bold = true });
            string says = ShapeRule.Within(ShapeRule.Stands(m, all).Text, SideW - 294, 12); r.Add(new Bx { X = 246, Y = mid - 11, W = SideW - 246 - 44, H = 22, Text = says == "" ? "–" : says, Size = Shrunk(says, SideW - 294, 14, false), Ink = says == "" ? 0x5C6875u : Soft, Live = m.Id + "s" });
            r.Add(new Bx { X = SideW - 42, Y = mid - 11, W = 46, H = 22, Text = m.Rating.ToString("0.0", Sheet.Inv), Size = 16, Ink = Sheet.RatingInk(m.Rating), Bold = true, Align = 1, Live = m.Id + "r" });
        }
        if (l.Count == 0) { t.Add(new Bx { Y = 38, W = SideW, H = 22, Text = "No ratings yet.", Size = 14, Ink = Soft }); y += 28; }
        if (y + 40 < h - ThemY) MatchNowPlan.Button(t, 0, y + 10, "Opposition instructions", "opp");
        return t;
    }
}
