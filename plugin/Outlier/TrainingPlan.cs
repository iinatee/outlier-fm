using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

// Training > Overview (owner 28 Dec 2026: 14:52 "the amount of mouse movement would feel laborious", 14:55 "Tactical effectiveness should be more present"; drawing v2): the tactic
// across the top, five weeks with every session in reach of one press, and what the week looked at does. The list of sessions opens beside the slot that was pressed.
internal static class TrainingPlan
{
    internal const float MinW = 1980, MinH = 800, Left = 14, Top = 12, Gap = 12, BandH = 130, SideW = 372, WeekW = 200, HeadsH = 24;
    private static float R(float v) => (float)Math.Round(v);

    // ---- places: also for what is dragged ------------------------------------------------------------------------------------------------------------------------------------

    internal readonly struct Geo
    {
        public readonly float X, Y, W, H, DayW, RowH, SlotH; public readonly int Rows;
        public Geo(float w, float h, int rows)
        {
            Rows = Math.Max(TrainingRule.Rows, rows); X = Left; Y = Top + BandH + Gap; W = w - 2 * Left - Gap - SideW; H = h - Y - Top;
            DayW = (float)Math.Floor((W - 2 - WeekW) / 7); RowH = (float)Math.Floor((H - 2 - HeadH - HeadsH) / Rows); SlotH = (float)Math.Floor((RowH - 28) / 3);
        }
        public float RowY(int i) => Y + 1 + HeadH + HeadsH + i * RowH;
        public float DayX(int d) => X + 1 + WeekW + d * DayW;
        public (float X, float Y, float W, float H) Day(int i, int d) => (DayX(d), RowY(i), DayW, RowH);
        public (float X, float Y, float W, float H) Slot(int i, int d, int s) => (DayX(d) + 6, RowY(i) + 24 + s * SlotH, DayW - 12, SlotH - 3);
        // What lies there: the week, the day and the slot; slot -1 is the day's own line. Null: none
        public (int Week, int Day, int Slot)? At(float x, float y)
        {
            int d = (int)Math.Floor((x - DayX(0)) / DayW), i = (int)Math.Floor((y - RowY(0)) / RowH); if (x < DayX(0) || y < RowY(0) || d > 6 || i >= Rows) return null;
            float off = y - RowY(i) - 24; return (i, d, off < 0 ? -1 : Math.Min(2, (int)(off / SlotH)));
        }
    }

    internal static bool Current(TrainFacts f, TrainLook l) => l.Month < 0 || l.Month == f.ThisMonth;
    internal static List<TrainWeek> Weeks(TrainFacts f, TrainLook l) => TrainingRule.Shown(f.Weeks, Current(f, l));
    internal static TrainWeek Week(TrainFacts f, TrainLook l) { var all = Weeks(f, l); return all.Find(w => w.Key == l.Week) ?? all.Find(w => w.Now) ?? all.FirstOrDefault(); }

    internal static Bx Build(TrainFacts f, TrainLook l, float w, float h)
    {
        var page = new Bx { W = w, H = h }; var weeks = Weeks(f, l); var g = new Geo(w, h, weeks.Count); var week = Week(f, l);
        Tactic(page, f, l, week, w);
        Frame(page, f, l, g);
        for (int i = 0; i < weeks.Count; i++) { Head(page, l, weeks[i], weeks[i] == week, g, i); for (int d = 0; d < weeks[i].Days.Length; d++) Day(page, weeks[i].Days[d], g, i, d); }
        if (weeks.Count == 0) { var t = page.Add(new Bx { Key = "none", X = g.X + 1, Y = g.RowY(0), W = g.W - 2, H = 60 }); T(t, 16, 18, 600, f.WeeksIn ? "FM gave no answer here" : "Reading the calendar\u2026", 14, Mute); }
        Side(page, f, l, week, w, h, g);
        if (Menu(f, l, weeks, g, w, h) is { } menu) page.Add(menu);
        return page;
    }

    // ---- the tactic --------------------------------------------------------------------------------------------------------------------------------------------------------------

    internal static uint Ink(double v) => Scale.Band((int)Math.Clamp(Math.Round(v * 10), 1, 99));

    // Ten blocks: filled as far as it is, outlined as far as FM projects it
    internal static void Blocks(Bx p, float x, float y, float w, float h, TrainScore now, TrainScore then)
    {
        int on = TrainingRule.Blocks(now.Hi), to = then.Known ? TrainingRule.Blocks(then.Hi) : on; uint ink = now.Known ? Ink(now.Hi) : Olr.Rule, up = then.Known ? Ink(then.Hi) : ink; const float gap = 3; float b = (w - 9 * gap) / 10;
        p.Add(new Bx
        {
            X = x, Y = y, W = w, H = h, Sig = $"blocks {on} {to} {ink} {up}",
            Draw = d =>
            {
                for (int i = 0; i < 10; i++)
                {
                    float at = i * (b + gap); bool lost = i < on && i >= to, won = i >= on && i < to;
                    d.Rect(at, 0, b, h, i < on && !lost ? ink : Olr.Rule, 1);
                    if (won) { d.Rect(at, 0, b, h, up, 0.35f); d.Path(new[] { at + 0.75f, 0.75f, at + b - 0.75f, 0.75f, at + b - 0.75f, h - 0.75f, at + 0.75f, h - 0.75f }, up, 1, 1.5f, true); }
                    if (lost) { d.Rect(at, 0, b, h, ink, 0.35f); d.Path(new[] { at + 0.75f, 0.75f, at + b - 0.75f, 0.75f, at + b - 0.75f, h - 0.75f, at + 0.75f, h - 0.75f }, Olr.Bad, 1, 1.5f, true); }
                }
            },
        });
    }

    private static void Tactic(Bx page, TrainFacts f, TrainLook l, TrainWeek week, float w)
    {
        const float first = 470; var c = f.Tactic; var t = page.Add(new Bx { Key = "tactic", X = Left, Y = Top, W = first, H = BandH, Fill = Tile, Edge = Edge, Round = 8 });
        Band(t, first - 2, HeadH); RecruitDraw.Head2(t, 16, 7.5f, "Tactical Effectiveness");
        if (c.Team != null) t.Add(new Bx { X = first - 2 - 12 - 190, Y = 5, W = 190, H = 27, Act = new FmAct { Id = Act.Tactic, On = c.Team, Text = c.Name == "" ? "Change tactic" : Fitted(c.Name, 170), Key = c.Name } });
        else if (c.Name != "") T(t, first - 214, 9, 200, Fitted(c.Name, 200), 13, Soft, false, 1);
        if (!c.In) { T(t, 16, 62, first - 32, "Reading your tactic\u2026", 13, Mute); }
        else
        {
            T(t, 16, 48, 200, "Tactical Understanding", 14, White, true); T(t, 200, 48, 66, TrainingRule.Of10(c.Understanding), 14, White, true, 1);
            Blocks(t, 278, 51, first - 2 - 278 - 16, 14, c.Understanding, c.Then);
            var all = new[] { ("Player Ability", c.Ability), ("Player Buy-In", c.BuyIn), ("Next Match Info", c.Match) }; float used = all.Sum(q => Wide(q.Item1, 13) + 6 + Wide(TrainingRule.Of10(q.Item2), 13, true) + 4), x = 16, gap = Math.Max(4, (first - 2 - 32 - used) / 2);
            foreach (var (name, s) in all)
            {
                float nw = Wide(name, 13) + 6; T(t, x, 90, nw, name, 13, Soft); string v = TrainingRule.Of10(s); float vw = Wide(v, 13, true) + 4; T(t, x + nw, 90, vw, v, 13, Txt, true); x += nw + vw + gap;
            }
        }
        float rest = w - 2 * Left - first - 8, one = (float)Math.Floor(rest / 8); bool now = week?.Now ?? true;
        for (int i = 0; i < c.Areas.Count; i++)
        {
            var a = c.Areas[i]; float x = Left + first + 8 + i * one, bw = one - 8; if (i == c.Areas.Count - 1) bw = w - Left - x;
            var b = page.Add(new Bx { Key = "area" + i, X = x, Y = Top, W = bw, H = BandH, Fill = Tile, Edge = Edge, Round = 8 }); float iw = bw - 2 - 24;
            T(b, 12, 12, iw + 10, a.Name, FitSize(a.Name, iw + 2, 14), White, true); Blocks(b, 12, 38, iw, 11, a.Now, a.Then);
            string s = TrainingRule.Of10(a.Now); T(b, 12, 58, iw * 0.45f, a.Now.Known ? "Now " + s : "-", 12.5f, Soft);
            if (a.Then.Known && TrainingRule.Blocks(a.Then.Hi) != TrainingRule.Blocks(a.Now.Hi)) { bool up = a.Then.Hi > a.Now.Hi; string p = TrainingRule.Of10(a.Then) + " projected"; if (Wide(p, 11, true) > iw * 0.64f) p = "Then " + TrainingRule.Of10(a.Then); T(b, 12 + iw * 0.36f, 58, iw * 0.64f, p, FitSize(p, iw * 0.64f, 12.5f), up ? Olr.GoodText : Olr.BadText, true, 1); }
            if (a.Type < 0 || week == null) continue;
            int n = TrainingRule.Count(week, a.Type); T(b, 12, 86, iw + 4, TrainingRule.Sessions(n, now), 13, n == 0 ? Olr.Amber : Txt);
        }
    }
    private static float FitSize(string s, float w, float size) { while (size > 11 && Wide(s, size, true) > w) size--; return size; }
    internal static string Fitted(string s, float w, float size = 13) { if (Wide(s, size) <= w) return s; while (s.Length > 3 && Wide(s + "\u2026", size) > w) s = s.Substring(0, s.Length - 1); return s.TrimEnd() + "\u2026"; }

    internal static class Act { internal const uint Tactic = 0x20697242, Praise = 0x6B523244, Warn = 0x207A6662, Groups = 0x70315242, Levels = 0x796C6F31, Trait = 0x36544956, Foot = 0x6A50777A; }

    // ---- the calendar ------------------------------------------------------------------------------------------------------------------------------------------------------------

    private static readonly string[] Days = { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday" };
    internal static readonly string[] Short = { "Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec" };
    private static readonly string[] Long = { "January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December" };
    internal static string MonthOf(TrainFacts f, TrainLook l) => f.Months.Find(m => m.No == (l.Month < 0 ? f.ThisMonth : l.Month)).Name ?? "";

    // A field with a list behind it: the words, and the arrow that says so
    internal static Bx Field(Bx p, float x, float y, float w, float h, string s, string act, bool open = false, uint ink = Txt, float size = 13)
    {
        var b = p.Add(new Bx { X = x, Y = y, W = w, H = h, Fill = open ? Olr.Picked : Olr.Bar, Edge = open ? Olr.Accent : Olr.EdgeStrong, Round = 4, Do = act, Lit = act != null });
        if (s != null) T(b, 9, (float)Math.Floor((h - 2 - Math.Ceiling(size * 1.4f)) / 2), w - 32, Fitted(s, w - 32, size), size, ink);
        Arrow(b, w - 21, (h - 2) / 2 - 3); return b;
    }
    internal static void Arrow(Bx b, float x, float y, uint ink = Olr.Soft) => b.Add(new Bx { X = x, Y = y, W = 11, H = 7, Sig = "down" + ink, Draw = d => d.Path(new[] { 1f, 1f, 5.5f, 5.5f, 10f, 1f }, ink, 1, 1.6f) });

    private static void Frame(Bx page, TrainFacts f, TrainLook l, Geo g)
    {
        var t = page.Add(new Bx { Key = "calendar", X = g.X, Y = g.Y, W = g.W, H = g.H, Fill = Tile, Edge = Edge, Round = 8 });
        Band(t, g.W - 2, HeadH); float x = 16 + RecruitDraw.Head2(t, 16, 7.5f, "Training Schedule") + 14;
        Field(t, x, 5, 160, 27, MonthOf(f, l), "month", l.Menu == "month"); x += 166;
        int at = f.Months.FindIndex(m => m.No == (l.Month < 0 ? f.ThisMonth : l.Month));
        foreach (var (left, act, can) in new[] { (true, "month:-", at > 0), (false, "month:+", at >= 0 && at < f.Months.Count - 1) })
        {
            var b = t.Add(new Bx { X = x, Y = 5, W = 28, H = 27, Fill = Olr.Bar, Edge = Olr.EdgeStrong, EdgeA = can ? 1 : 0.4f, Round = 4, Do = can ? act : null, Lit = can }); uint ink = can ? Txt : Olr.Dim;
            b.Add(new Bx { X = 10, Y = 7, W = 7, H = 12, Sig = $"{left}{ink}", Draw = d => d.Path(left ? new[] { 6f, 1f, 1f, 6f, 6f, 11f } : new[] { 1f, 1f, 6f, 6f, 1f, 11f }, ink, 1, 1.6f) }); x += 33;
        }
        float right = g.W - 2 - 12; const string duty = "Responsibilities"; float dw = Wide(duty, 13) + 24; RecruitDraw.Button(t, right - dw, 5, dw, duty, "duty", h: 27); right -= dw + 8;
        bool can_ = l.Undo > 0 && !l.Sending; var u = t.Add(new Bx { X = right - 66, Y = 5, W = 66, H = 27, Fill = Olr.Bar, Edge = Olr.ActionEdge, EdgeA = can_ ? 1 : 0.4f, Round = 4, Do = can_ ? "undo" : null, Lit = can_ });
        u.Add(new Bx { W = 64, H = 25, Text = "Undo", Size = 13, Ink = can_ ? Txt : Olr.Dim, Align = 0 }); right -= 66 + 18;
        if (l.Said != "") { T(t, x + 10, 9, right - x - 10, Fitted(l.Said, right - x - 14), 13, Olr.Amber, false, 1); }
        else
        {
            var kinds = f.Kinds.Count > 0 ? f.Kinds.Select(k => (k.Name, TrainingRule.KindOf(k.All.Find(s => TrainingRule.KindOf(s.Type) != TrainingRule.Kind.Rest)?.Type ?? -1))).Where(k => k.Item2 != TrainingRule.Kind.None).ToList() : new();
            float all = kinds.Sum(k => Wide(k.Name, 12) + 28); if (all < right - x - 20) { x = right - all; foreach (var (name, k) in kinds) { t.Add(new Bx { X = x, Y = 14, W = 9, H = 9, Fill = TrainingRule.Colour(k), Round = 2 }); T(t, x + 14, 10, Wide(name, 12) + 6, name, 12, Soft); x += Wide(name, 12) + 28; } }
        }
        T(t, 12, HeadH + 4, 120, "Week", 12, Mute); for (int d = 0; d < 7; d++) T(t, 1 + WeekW + d * g.DayW + 6, HeadH + 4, g.DayW - 10, Days[d], 12, Mute);
        for (int i = 0; i < g.Rows; i++) Hair(t, 0, g.RowY(i) - g.Y - 1, g.W - 2, 0.08f);
    }

    private static void Meter(Bx b, float x, float y, float w, double v)
    {
        b.Add(new Bx { X = x, Y = y, W = w, H = 4, Fill = Olr.Rule, Round = 2 }); if (double.IsNaN(v)) return; float on = (float)Math.Clamp(v / 100, 0, 1) * w;
        if (on > 1) b.Add(new Bx { X = x, Y = y, W = on, H = 4, Fill = Load(v), Round = 2 });
    }
    // Intensity: how heavy, not how good; heavy is amber and red as FM has it
    private static uint Load(double v) => v >= 75 ? Olr.Bad : v >= 50 ? Olr.Amber : v >= 25 ? Olr.Gold : Olr.Good;

    private static void Head(Bx page, TrainLook l, TrainWeek w, bool on, Geo g, int i)
    {
        var t = page.Add(new Bx { Key = "w" + i, X = g.X + 1, Y = g.RowY(i), W = WeekW, H = g.RowH - 1, Fill = on ? Olr.Picked : null, FillA = 0.45f, Do = "week:" + w.Key });
        if (on) t.Add(new Bx { W = 3, H = g.RowH - 1, Fill = Olr.Accent });
        bool open = l.Menu == "plan:" + w.Key; float ph = Math.Min(42, g.RowH - 60); var b = Field(t, 10, 6, WeekW - 20, ph, null, w.Edit ? "plan:" + w.Key : null, open);
        // the schedule's name is whole: without the group's, which stands over it, then smaller, then on both lines
        const float nw = WeekW - 52; string name = TrainingRule.Short(w.Name, w.Category); if (name == "") name = w.Category; float size = FitSize(name, nw, 13); uint ink = w.Edit ? White : Soft; if (w.Name != "") { b.TipTitle = w.Name; b.Tip = new() { ("", w.Category) }; }
        if (ph < 40) T(b, 9, (ph - 21) / 2, nw, Fitted(name, nw - 4, size), size, ink, true);
        else if (Wide(name, size, true) <= nw) { T(b, 9, 3, nw, Fitted(w.Category, nw, 11.5f), 11.5f, Soft); T(b, 9, 19, nw, name, size, ink, true); }
        else
        {
            float z = 12; string one, two; while (true) { (one, two) = TrainingRule.Two(name, q => Wide(q, z, true) <= nw); if (z <= 10.5f || Math.Max(Wide(one, z, true), Wide(two, z, true)) <= nw) break; z -= 0.5f; }
            if (Wide(one, z, true) > nw) one = Fitted(one, nw - 4, z); if (Wide(two, z, true) > nw) two = Fitted(two, nw - 4, z); T(b, 9, 3, nw, one, z, ink, true); T(b, 9, 19, nw, two, z, ink, true);
        }
        float y = 6 + ph + 6; T(t, 12, y - 2, 60, "Intensity", 11.5f, Soft); Meter(t, 72, y + 5, WeekW - 72 - 12, w.Intensity); y += 18;
        if (!w.Edit || y + 24 > g.RowH) return;
        void Small(float x, string s, string act, bool can)
        {
            var q = t.Add(new Bx { X = x, Y = y, W = 58, H = 23, Fill = Olr.Bar, Edge = Olr.ActionEdge, EdgeA = can ? 1 : 0.4f, Round = 4, Do = can ? act : null, Lit = can }); q.Add(new Bx { W = 56, H = 21, Text = s, Size = 12, Ink = can ? Txt : Olr.Dim, Align = 0 });
        }
        Small(10, l.Copied == w.Key ? "Copied" : "Copy", "copy:" + w.Key, true); Small(73, "Paste", "paste:" + w.Key, w.Paste && l.Copied != "" && l.Copied != w.Key);
    }

    private static void Day(Bx page, TrainDay d, Geo g, int i, int at)
    {
        var (x, y, w, h) = g.Day(i, at); var t = page.Add(new Bx { Key = $"d{i}.{at}", X = x, Y = y, W = w, H = h - 1, Faint = d.Past ? 0.45f : 1 });
        t.Add(new Bx { W = 1, H = h - 1, Fill = Line, FillA = 0.05f }); string no = d.Date.Day == 1 ? $"1 {Short[d.Date.Month - 1]}" : d.Date.Day.ToString(Inv);
        if (d.Today) Pill(t, 6, 13, Wide(no, 13, true) + 14, 18, no, Olr.Main, 13); else T(t, 8, 3, 70, no, 13.5f, Txt, true);
        Meter(t, w - 6 - 58, 11, 58, d.Intensity);
        if (!d.In) return;
        for (int s = 0; s < 3; s++) { var r = g.Slot(i, at, s); Slot(t, d, d.Slots[s], r.X - x, r.Y - y, r.W, r.H, s); }
    }

    private static void Slot(Bx t, TrainDay d, TrainSlot s, float x, float y, float w, float h, int i)
    {
        if (s.Match)
        {
            uint c = Mix(Tile, s.Colour ?? Olr.Main, 0.55); var m = t.Add(new Bx { X = x, Y = y, W = w, H = h, Fill = c, Round = 4, Clip = true, TipTitle = s.Opp.Name, Tip = new() { ("Competition", Or(s.Comp.Name)), ("Venue", Or(s.Venue)) } });
            m.Add(new Bx { W = 3, H = h, Fill = White, FillA = 0.8f }); string end = string.Join(" \u00b7 ", new[] { s.CompBrief, s.Venue }.Where(q => q != "")); float ew = Wide(end, 12) + 4; m.Add(new Bx { X = 9, Y = (h - 18) / 2, W = 18, H = 18, Badge = s.Opp });
            string who = s.Opp.Name; if (Wide(who, 13, true) > w - 34 - ew - 8 && s.OppBrief != "") who = s.OppBrief; T(m, 32, (h - 19) / 2, w - 34 - ew - 6, Fitted(who, w - 34 - ew - 8), 13, MatchDayPlan.Ink(c, White), true); T(m, w - ew - 7, (h - 18) / 2, ew, end, 12, MatchDayPlan.Ink(c, White), false, 1);
            return;
        }
        var k = TrainingRule.KindOf(s.Type); bool free = TrainingRule.Free(d, s); uint ink = TrainingRule.Colour(k); bool quiet = k is TrainingRule.Kind.Rest or TrainingRule.Kind.None;
        var b = t.Add(new Bx { X = x, Y = y, W = w, H = h, Fill = quiet ? Olr.Lifted : Mix(Tile, ink, 0.42), FillA = quiet ? 0.7f : 1, Round = 4, Do = free ? $"slot:{d.Key}:{i}" : null, Lit = free });
        if (s.Type < 0 && s.Name == "") return;
        b.Add(new Bx { W = 3, H = h, Fill = ink, Round = 2 }); b.Add(new Bx { X = 9, Y = (h - 16) / 2, W = 16, H = 16, Style = TrainingRule.Icon(s.Type) });
        T(b, 31, (h - 19) / 2, w - 35, s.Name, Fits(s.Name, w - 37), quiet ? Soft : Txt);
    }
    private static float Fits(string s, float w) => Wide(s, 13) <= w ? 13 : Wide(s, 12) <= w ? 12 : Wide(s, 11) <= w ? 11 : 10.5f;

    // ---- the week at the side --------------------------------------------------------------------------------------------------------------------------------------------------------

    internal static string Of(TrainWeek w) => w == null || w.Start.Month is < 1 or > 12 ? "Week" : $"Week of {w.Start.Day} {Long[w.Start.Month - 1]}";

    // What a schedule does to the team: FM's figures, each side of the middle
    internal static float Effects(Bx t, List<TrainEffect> all, float x, float y, float w, float row = 25)
    {
        double most = all.SelectMany(e => new[] { Math.Abs(e.Bad), Math.Abs(e.Good) }).Where(v => !double.IsNaN(v)).DefaultIfEmpty(0).Max(); float nw = Math.Min(170, all.Select(e => Wide(e.Name, 13)).DefaultIfEmpty(0).Max() + 8), bw = w - nw - 6, half = bw / 2;
        foreach (var e in all)
        {
            T(t, x, y + (row - 19) / 2, nw, e.Name, 13, Txt); float bx = x + nw + 6, by = y + row / 2 - 3; t.Add(new Bx { X = bx, Y = by, W = bw, H = 6, Fill = Olr.Rule, Round = 3 });
            if (most > 0)
            {
                float a = double.IsNaN(e.Bad) ? 0 : (float)(Math.Abs(e.Bad) / Math.Max(most, 1) * half), b = double.IsNaN(e.Good) ? 0 : (float)(Math.Abs(e.Good) / Math.Max(most, 1) * half);
                if (a > 0.5f) t.Add(new Bx { X = bx + half - a, Y = by, W = a, H = 6, Fill = Olr.Bad, Round = 3 }); if (b > 0.5f) t.Add(new Bx { X = bx + half, Y = by, W = b, H = 6, Fill = Olr.Good, Round = 3 });
            }
            t.Add(new Bx { X = bx + half - 0.5f, Y = by - 3, W = 1, H = 12, Fill = Olr.Soft }); y += row;
        }
        return y;
    }

    private static void Side(Bx page, TrainFacts f, TrainLook l, TrainWeek week, float w, float h, Geo g)
    {
        float x = w - Left - SideW, y = g.Y, iw = SideW - 2 - 32; int n = week?.Effects.Count ?? 0; float eh = HeadH + 12 + Math.Max(1, n) * 25 + 8;
        var t = page.Add(new Bx { Key = "week", X = x, Y = y, W = SideW, H = eh, Fill = Tile, Edge = Edge, Round = 8 }); Band(t, SideW - 2, HeadH); float hw = RecruitDraw.Head2(t, 16, 7.5f, Of(week));
        if (week != null && week.Category != "") T(t, 24 + hw, 10, iw - hw - 8, Fitted(week.Category, iw - hw - 10), 12.5f, Soft, false, 1);
        if (n > 0) Effects(t, week.Effects, 16, HeadH + 8, iw); else T(t, 16, HeadH + 12, iw, f.WeeksIn ? "FM gives no effects for this week" : "Reading\u2026", 13, Mute); y += eh + Gap;

        // the players come first in what is left: three and their buttons, then as much advice as there is room for
        int men = Math.Min(l.AllAdvice ? 0 : 3, Math.Max(f.Best.Count, f.BestIn ? 0 : 1)); float mh = l.AllAdvice ? 0 : HeadH + Math.Max(1, men) * 46 + 6; float ah = h - Top - y - (mh > 0 ? mh + Gap : 0);
        t = page.Add(new Bx { Key = "advice", X = x, Y = y, W = SideW, H = ah, Fill = Tile, Edge = Edge, Round = 8, Clip = true }); Band(t, SideW - 2, HeadH); RecruitDraw.Head2(t, 16, 7.5f, "Advice");
        var tips = f.AdviceIn ? TrainAdviceRule.Together(f.Advice, TrainAdviceRule.Of(f, week), f.Tactic.Areas) : f.Advice;
        if (tips.Count > 0) { string s = l.AllAdvice ? "Fewer" : $"All {tips.Count}"; float bw = Wide(s, 13) + 20; if (l.AllAdvice || tips.Count > 2) RecruitDraw.Button(t, SideW - 14 - bw, 5, bw, s, "advice", h: 27); }
        float at = 0; var into = l.AllAdvice ? t.Add(new Bx { X = 0, Y = HeadH, W = SideW - 2, H = ah - HeadH - 4, Scrolls = true, Sig = "advice" }) : t; float off = l.AllAdvice ? 0 : HeadH;
        if (tips.Count == 0) T(t, 16, HeadH + 12, iw, f.AdviceIn ? "Nothing to improve this week" : "Reading\u2026", 13, Mute);
        for (int i = 0; i < tips.Count; i++)
        {
            var a = tips[i]; float bw = a.Act == "" ? 0 : Wide("Swap", 12.5f) + 22, tw = iw - 14 - (bw > 0 ? bw + 12 : 0), th = Lines(a.Text, tw, 13) * 18.5f + 2; if (!l.AllAdvice && off + at + th + 16 > ah - 2) break;
            if (i > 0) Hair(into, 16, off + at, iw); into.Add(new Bx { X = 16, Y = off + at + 14, W = 6, H = 6, Fill = !a.KindIn ? Olr.Soft : a.Good ? Olr.Good : Olr.Amber, Round = 3 });
            into.Add(new Bx { X = 30, Y = off + at + 8, W = tw, H = th, Text = a.Text, Size = 13, Ink = Txt, Wrap = true, TipTitle = a.Ours ? "Suggestion" : null, Tip = a.Ours ? new() { ("", "Outlier's own reading of this week and your tactic's scores") } : null });
            if (bw > 0) RecruitDraw.Button(into, 16 + iw - bw, off + at + 8 + Math.Max(0, (th - 26) / 2), bw, "Swap", a.Act, h: 26); at += th + 16;
        }
        if (mh <= 0) return; y += ah + Gap;
        t = page.Add(new Bx { Key = "best", X = x, Y = y, W = SideW, H = mh, Fill = Tile, Edge = Edge, Round = 8 }); Band(t, SideW - 2, HeadH); RecruitDraw.Head2(t, 16, 7.5f, "Training Performances");
        if (f.Best.Count == 0) T(t, 16, HeadH + 12, iw, f.BestIn ? "No ratings yet" : "Reading\u2026", 13, Mute);
        for (int i = 0; i < men && i < f.Best.Count; i++)
        {
            var m = f.Best[i]; float ry = HeadH + 2 + i * 46; if (i > 0) Hair(t, 16, ry, iw); Player(t, 14, ry + 23, iw - 92, m.P, 32, 13.5f, true); TrainingPeople.Rating(t, SideW - 2 - 16 - 34 - 58, ry + 23, m.Rating); TrainingPeople.Judge(t, SideW - 2 - 16 - 32, ry + 8, m, true);
        }
    }

    // As many lines as a text comes to at the most
    internal static int Lines(string s, float w, float size) { int n = 1; float at = 0; foreach (string q in (s ?? "").Split(' ')) { float l = Wide(q + " ", size) * 0.93f; if (at + l > w && at > 0) { n++; at = 0; } at += l; } return n; }

    // ---- lists ------------------------------------------------------------------------------------------------------------------------------------------------------------------------

    private const float Col = 206, ItemH = 25, KindH = 25;

    private static Bx Menu(TrainFacts f, TrainLook l, List<TrainWeek> weeks, Geo g, float w, float h)
    {
        if (l.Menu == "month")
        {
            float x = 16 + Wide("TRAINING SCHEDULE", 16, true) * 0.86f + 6 + 14 + Left; int now = f.Months.FindIndex(m => m.No == (l.Month < 0 ? f.ThisMonth : l.Month)); return MatchGrid.Lists(w, h, x, g.Y + 34, 180, f.Months.Select(m => m.Name).ToList(), now, "month:");
        }
        if (l.Menu.StartsWith("slot:")) return Sessions(f, l, weeks, g, w, h, l.Menu.Substring(5));
        if (l.Menu.StartsWith("plan:")) return Plans(f, l, weeks, g, w, h, l.Menu.Substring(5));
        return null;
    }
    private static Bx Cover(float w, float h) => new() { Key = "menu", W = w, H = h, Do = "menu:" };
    private static Bx Sheet_(Bx page, float x, float y, float w, float h) => page.Add(new Bx { X = x, Y = y, W = w, H = h, Fill = Olr.Bar, Edge = Olr.EdgeStrong, Round = 8, Do = "menu:stay" });

    // Every session FM offers, by its groups, beside the slot: the one that is there now is marked, and the ones that would work on a weak area have a dot
    private static Bx Sessions(TrainFacts f, TrainLook l, List<TrainWeek> weeks, Geo g, float w, float h, string at)
    {
        if (TrainingRule.Slot(weeks, at, out var day, out var week) is not { } slot) return null;
        int i = weeks.IndexOf(week), d = Array.IndexOf(week.Days, day); var s = g.Slot(i, d, slot.Index); var page = Cover(w, h); page.Add(new Bx { X = s.X - 1, Y = s.Y - 1, W = s.W + 2, H = s.H + 2, Edge = White, Round = 5 });
        var kinds = f.Kinds.Where(k => k.All.Count > 0).ToList(); if (kinds.Count == 0) { var none = Sheet_(page, Math.Min(s.X + s.W + 6, w - 260), s.Y, 240, 44); T(none, 14, 11, 210, "Reading the sessions\u2026", 13, Mute); return page; }
        // columns as high as there is room for; a group goes on in the next where it doesn't fit whole
        var weak = TrainingRule.Weak(f.Tactic.Areas); float most = h - 2 * Top - 16 - 28, total = kinds.Sum(k => KindH + k.All.Count * ItemH + 6); int cols = Math.Clamp((int)Math.Ceiling(total / most), 2, 4); float aim = Math.Min(most, Math.Max(total / cols + 3 * ItemH, 240));
        var put = new List<(int Col, float Y, TrainKind Kind, TrainSession One)>(); int c = 0; float y = 0, deep = 0;
        foreach (var k in kinds)
        {
            if (y > 0 && y + KindH + Math.Min(3, k.All.Count) * ItemH > aim || y > 0 && c < cols - 1 && y + KindH + k.All.Count * ItemH > aim) { c++; y = 0; }
            put.Add((c, y, k, null)); y += KindH; foreach (var one in k.All) { if (y + ItemH > most) { c++; y = 0; } put.Add((c, y, null, one)); y += ItemH; deep = Math.Max(deep, y); }
            y += 6;
        }
        cols = c + 1; float mw = cols * Col + 10, mh = 8 + deep + (weak.Count > 0 ? 28 : 8); float mx = s.X + s.W + 6; if (mx + mw > w - 4) mx = s.X - 6 - mw; if (mx < 4) mx = Math.Clamp(s.X + s.W + 6, 4, Math.Max(4, w - 4 - mw)); float my = Math.Clamp(s.Y - mh / 3, 4, Math.Max(4, h - mh - 6));
        var b = Sheet_(page, R(mx), R(my), mw, mh);
        foreach (var (q, qy, k, one) in put)
        {
            float x = 6 + q * Col; if (k != null) { uint kc = TrainingRule.Colour(TrainingRule.KindOf(k.All.Find(z => TrainingRule.KindOf(z.Type) != TrainingRule.Kind.Rest)?.Type ?? k.All[0].Type)); b.Add(new Bx { X = x + 4, Y = 8 + qy + 8, W = 9, H = 9, Fill = kc, Round = 2 }); T(b, x + 18, 8 + qy + 3, Col - 24, k.Name, 12.5f, White, true); continue; }
            var kind = TrainingRule.KindOf(one.Type); uint ink = TrainingRule.Colour(kind); bool on = one.Type == slot.Type, quiet = kind is TrainingRule.Kind.Rest or TrainingRule.Kind.None;
            var r = b.Add(new Bx { X = x, Y = 8 + qy, W = Col - 6, H = ItemH - 2, Fill = quiet ? Olr.Lifted : Mix(Tile, ink, 0.42), Edge = on ? White : null, Round = 4, Do = $"set:{one.Type}", Lit = true, Hot = quiet ? Olr.Rule : Mix(Tile, ink, 0.75) }); float o = on ? -1 : 0;
            r.Add(new Bx { X = o, Y = o, W = 3, H = ItemH - 2, Fill = ink, Round = 2 }); r.Add(new Bx { X = 9 + o, Y = 3.5f + o, W = 16, H = 16, Style = TrainingRule.Icon(one.Type) }); float tw = Col - (weak.Contains(one.Type) ? 60 : 42); T(r, 31 + o, 2 + o, tw, one.Name, Fits(one.Name, tw - 6), Txt);
            if (weak.Contains(one.Type)) r.Add(new Bx { X = Col - 20 + o, Y = 8 + o, W = 7, H = 7, Fill = Olr.Amber, Round = 3.5f });
        }
        if (weak.Count > 0) { b.Add(new Bx { X = 12, Y = mh - 19, W = 7, H = 7, Fill = Olr.Amber, Round = 3.5f }); T(b, 25, mh - 25, 300, "Weak area of your tactic", 12, Soft); }
        return page;
    }

    internal static TrainPlans PlansOn(TrainFacts f, TrainLook l, TrainWeek week) => f.Plans.Find(q => q.Name == (l.Kinds != "" ? l.Kinds : week?.Category)) ?? f.Plans.FirstOrDefault();
    // The week's schedules: FM's groups at the left, the schedules of the one looked at beside them, with what each does
    private static Bx Plans(TrainFacts f, TrainLook l, List<TrainWeek> weeks, Geo g, float w, float h, string key)
    {
        int i = weeks.FindIndex(q => q.Key == key); if (i < 0) return null; var week = weeks[i]; var page = Cover(w, h); const float cw = 190, rh = 28; float fx = g.X + 1 + 10;
        var groups = f.Plans; var on = PlansOn(f, l, week); int n = Math.Max(groups.Count, on?.All.Count ?? 1); bool bare = l.Files == 0, said = !bare && l.Word != "";
        float mx = g.X + WeekW + 2, foot = bare || said ? 66 : 40, mh = Math.Min(h - 24, Math.Max(n, 3) * rh + 12 + foot);
        // as wide as the longest name of any group, so that no name is cut and going from group to group moves nothing
        float pw = groups.SelectMany(q => q.All).Select(p => Wide(p.Name, 13, true) + 30 + (p.Recommended || l.Came.Count > 0 ? 106 : 0)).Append(270).Max(); pw = (float)Math.Ceiling(Math.Min(pw, w - mx - cw - 26)); float mw = cw + pw + 14, my = Math.Clamp(g.RowY(i) + 4, 6, Math.Max(6, h - mh - 6)); page.Add(new Bx { X = fx - 1, Y = g.RowY(i) + 5, W = WeekW - 18, H = Math.Min(42, g.RowH - 60) + 2, Edge = White, Round = 5 }); var b = Sheet_(page, mx, my, mw, mh);
        if (groups.Count == 0) { T(b, 14, 12, 300, "Reading the schedules\u2026", 13, Mute); return page; }
        for (int k = 0; k < groups.Count; k++) { bool mine = groups[k] == on; var r = b.Add(new Bx { X = 5, Y = 6 + k * rh, W = cw - 6, H = rh - 2, Round = 4, Fill = mine ? Olr.Picked : null, Do = "kinds:" + groups[k].Name, Lit = !mine }); T(r, 9, 3.5f, cw - 24, Fitted(groups[k].Name, cw - 26), 13, mine ? White : Txt, mine); }
        b.Add(new Bx { X = cw + 2, Y = 6, W = 1, H = mh - foot - 12, Fill = Olr.Edge }); var list = b.Add(new Bx { X = cw + 6, Y = 6, W = pw + 2, H = mh - foot - 14, Scrolls = true, Sig = "plans " + on?.Name });
        if (on != null && on.All.Count == 0) T(list, 8, 4, pw - 16, on.In ? "No schedules here" : "Reading\u2026", 13, Mute);
        // what was just loaded comes first, and says so; each keeps the number it has with FM
        var order = on == null ? new List<int>() : Enumerable.Range(0, on.All.Count).OrderBy(k => New(k) ? 0 : 1).ToList(); bool New(int k) => l.Came.Contains((on.Name, on.All[k].Name));
        for (int at = 0; at < order.Count; at++)
        {
            int k = order[at]; var p = on.All[k]; bool fresh = New(k); bool mine = p.Name == week.Name && on.Name == week.Category; var r = list.Add(new Bx { X = 0, Y = at * rh, W = pw - 6, H = rh - 2, Round = 4, Fill = mine ? Olr.Picked : null, Do = mine ? "menu:stay" : $"use:{key}:{k}", Lit = !mine, TipTitle = p.Name, Tip = Told(p) });
            float nw = pw - 24 - (p.Recommended || fresh ? 110 : 0); T(r, 9, 3.5f, nw, Fitted(p.Name, nw), 13, mine ? White : Txt, mine); if (p.Recommended || fresh) T(r, pw - 6 - 116, 4, 108, fresh ? "New" : "Recommended", 12, Olr.GoodText, false, 1);
        }
        if (bare) { T(b, 10, mh - 63, mw - 134, "No files yet in Football Manager 27\\schedules", 12.5f, Soft); RecruitDraw.Button(b, mw - 118, mh - 65, 108, "Open Folder", "folder", h: 24); }
        if (said) T(b, 10, mh - 61, mw - 20, l.Word, 12.5f, l.Came.Count > 0 ? Olr.GoodText : Soft);
        float half = (mw - 26) / 2; var load = RecruitDraw.Button(b, 8, mh - 38, half, "Import Schedule", "import", h: 29); load.TipTitle = "Import Schedule"; load.Tip = new() { ("", "Pick a downloaded file and press Load. It joins your custom schedules, and this list opens again with it at the top.") };
        RecruitDraw.Button(b, 16 + half, mh - 38, half, "Create Custom Schedule", "own", h: 29); return page;
    }
    private static List<(string, string)> Told(TrainPlan p)
    {
        var o = p.Effects.Where(e => Math.Abs(e.Good) > 0.01 || Math.Abs(e.Bad) > 0.01).Select(e => (e.Name, Math.Abs(e.Good) > Math.Abs(e.Bad) || double.IsNaN(e.Bad) ? "Better" : "Worse")).ToList(); if (o.Count == 0) o.Add(("", p.About != "" ? p.About : "Sets every session of the week")); return o;
    }
}
