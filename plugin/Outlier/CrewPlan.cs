using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.RecruitDraw;
using static Outlier.Sheet;

namespace Outlier;

// Staff > Overview (drawing screens/staff-overview/v2), and what its five pages are drawn with. Three departments with a face for everybody and a ring round it for how well
// their job suits them; open places; how the staff stand in the league; workload, responsibilities, advice and moves along the foot. CrewTeamPlan.cs has the other four.
internal static partial class CrewPlan
{
    internal const float MinW = 1980, MinH = 800, LeftX = 13, TopY = 8, FootY = 14, Gap = 12, TopH = 56, LowH = 106, RightW = 530, SmallH = 28;
    private const float HeadLine = HeadH, Slim = 12;
    internal const string Buttons = "770eb419894c6424c9ef189d00dba6c3";                        // FM's ClubStaffActionsButtons: a department's two buttons, Make Board Request and Place Advert

    internal static bool Fits(float w, float h) => w >= MinW && h >= MinH;

    internal static Bx Build(CrewFacts f, CrewLook l, Crew.Tab tab, float w, float h)
    {
        var page = new Bx { W = w, H = h }; l ??= new();
        if (!f.Read) { var t = Panel(page, "wait", LeftX, TopY, w - 2 * LeftX, h - TopY - FootY, null); T(t, 0, (h - 60) / 2, t.W - 2, "Reading your staff\u2026", 15, Soft, false, 0); return page; }
        float iw = w - 2 * LeftX, top = TopY + TopH + Gap, foot = h - FootY;
        if (tab == Crew.Tab.Overview) Overview(page, f, l, iw, top, foot); else if (tab == Crew.Tab.All) Everyone(page, f, l, iw, top, foot); else Team(page, f, l, tab, iw, top, foot);
        if (Menu(f, l, tab, w, h) is { } m) page.Add(m);
        return page;
    }

    // ---- small things -----------------------------------------------------------------------------------------------------------------------------------------

    private static string Cut(string s, float w, float size, bool bold = false) => StaffDutiesPlan.Cut(s, w, size, bold);
    private static string Many(double n) => double.IsNaN(n) ? "-" : N(n);
    internal static uint Fitness(double fit) => Scale.Band((int)Math.Round(fit * 100));

    // A face in its ring: round it as far as FM says their job suits them
    private static void Ring(Bx p, float x, float y, float d, Named who, double fit)
    {
        float part = double.IsNaN(fit) ? -1 : (float)Math.Clamp(fit, 0, 1), line = d >= 60 ? 4 : d >= 36 ? 3 : 2.5f, r = d / 2 - line / 2; uint ink = part < 0 ? 0 : Fitness(part);
        p.Add(new Bx { X = x, Y = y, W = d, H = d, Sig = $"ring {part:0.00} {ink}", Draw = part < 0 ? null : g =>
        {
            g.Ring(d / 2, d / 2, r, Olr.Edge, 1, line); if (part <= 0) return; int n = Math.Max(3, (int)Math.Ceiling(part * 40)); var xy = new float[(n + 1) * 2];
            for (int i = 0; i <= n; i++) { double a = 2 * Math.PI * part * i / n; xy[i * 2] = d / 2 + r * (float)Math.Sin(a); xy[i * 2 + 1] = d / 2 - r * (float)Math.Cos(a); }
            g.Path(xy, ink, 1, line);
        } });
        float z = line + 1; p.Add(new Bx { X = x + z, Y = y + z, W = d - 2 * z, H = d - 2 * z, Face = who });
    }
    // An open place
    private static void Free(Bx p, float x, float y, float d) { p.Add(new Bx { X = x, Y = y, W = d, H = d, Sig = "free", Draw = g => Dashes(g, d, Amber, 2) }); T(p, x, y + d / 2 - 12, d, "+", 17, Amber, true, 0); }
    private static void Dashes(IPen g, float d, uint ink, float line)
    {
        int n = Math.Max(8, (int)(d / 3)); float r = d / 2 - line / 2; for (int i = 0; i < n; i++) { var xy = new float[6]; for (int k = 0; k < 3; k++) { double a = 2 * Math.PI * (i + k * 0.28) / n; xy[k * 2] = d / 2 + r * (float)Math.Sin(a); xy[k * 2 + 1] = d / 2 - r * (float)Math.Cos(a); } g.Path(xy, ink, 1, line); }
    }

    // The hover icon and the name, which opens their page
    private static void Who(Bx row, CrewLook l, CrewMan m, float x, float mid, float w, float size, bool bold = true)
    {
        if (m.You) { T(row, x, mid - (float)Math.Ceiling(size * 1.4f) / 2, w, "You", size, Txt, bold); return; }
        if (m.P.Ref != null && l.Bare?.Invoke(m) != true)
        {
            var i = row.Add(new Bx { X = x, Y = mid - 11, W = FaceIcon, H = 22, TipTitle = m.P.Name, Tip = new() { ("Job", m.Job), ("Wage", m.Wage), ("Contract to", m.Until) }, Card = () => l.Card?.Invoke(m), Hand = true });
            i.Add(new Bx { X = 2, Y = 5, W = 12, H = 12, Style = StaffDutiesPlan.HoverIcon });
        }
        x += FaceIcon + 5; w -= FaceIcon + 5; string s = Fit(m.P.Name, w, size, bold); if (Wide(s, size, bold) > w) s = Cut(s, w, size, bold);
        T(row, x, mid - (float)Math.Ceiling(size * 1.4f) / 2, Math.Min(w, Full(s, size, bold) + 2), s, size, Txt, bold, -1, As(m.P, s));
    }

    // "Pos 15  Tac 15", from the right edge; returns where it begins
    private static float Bests(Bx p, CrewFacts f, CrewMan m, float right, float mid, int most)
    {
        var all = CrewRule.Best(f, m, most); if (all.Count == 0) { if (m.Answers == 0) return right; float nw = Wide("No attributes", 14) + 4; T(p, right - nw, mid - 10, nw, "No attributes", 14, Mute, false, 1); return right - nw; }
        for (int i = all.Count - 1; i >= 0; i--) { right -= Said(p, all[i], m.V[all[i]], right, mid, true); right -= 12; }
        return right + 12;
    }
    private static float BestsWide(CrewFacts f, CrewMan m, int most) => CrewRule.Best(f, m, most).Sum(a => Wide(Crew.All[a].Short, 14) + Wide(N(m.V[a]), 16, true) + 19) - 12;
    // "Assistant, General and 2 more": only whole words, as many as there is room for
    private static string Whole(string all, float w, float size)
    {
        var each = all.Split(", "); for (int n = each.Length; n > 0; n--) { string s = string.Join(", ", each.Take(n)) + (n < each.Length ? $" and {each.Length - n} more" : ""); if (Wide(s, size) <= w) return s; }
        return all;
    }
    private static float Said(Bx p, int a, double v, float x, float mid, bool end)
    {
        string what = Crew.All[a].Short, n = N(v); float ww = Wide(what, 14) + 2, nw = Wide(n, 16, true) + 1, w = ww + 4 + nw; if (end) x -= w;
        T(p, x, mid - 10, ww, what, 14, Soft); T(p, x + ww + 4, mid - 12, nw, n, 16, Scale.Attr((float)v), true); return w;
    }

    // A button of ours that opens a list, or one of FM's with such a mark: what is seen is ours, and FM's lies over it
    private static float Drops(Bx p, float right, float y, string text, string act, float h = 34, FmAct fm = null, bool open = false)
    {
        float size = h < 30 ? 13 : 14, w = Wide(text, size) + 44; var b = p.Add(new Bx { X = right - w, Y = y, W = w, H = h, Fill = open ? Olr.Picked : Olr.Bar, Edge = open ? Olr.Accent : Olr.ActionEdge, Round = 4, Do = act, Lit = act != null });
        T(b, 12, (float)Math.Floor((h - 2 - Math.Ceiling(size * 1.4f)) / 2), w - 36, text, size); TrainingPlan.Arrow(b, w - 25, (h - 2) / 2 - 3, Olr.Second);
        if (fm != null) { fm.Bare = true; fm.Text = text; p.Add(new Bx { X = right - w, Y = y, W = w, H = h, Act = fm }); } return right - w - 8;
    }
    private static float Plain(Bx p, float right, float y, string text, string act, bool main = false, float h = 34) { float w = Wide(text, h < 30 ? 13 : 14) + 26; Button(p, right - w, y, w, text, act, main, h: h); return right - w - 8; }
    private static FmAct Fms(CrewFacts f, CrewDept d, string what) => f.Team == null || d.Tag == null ? null : new FmAct { Own = Buttons, On = f.Team, For = "team", In = what, With = new[] { ("staffsubgroup", d.Tag) }, Key = d.Name + what };
    // FM has the advert only where a place is open, and both only once it has said which department it is
    private static float Advert(Bx p, CrewFacts f, CrewDept d, float right, float y, float h) => Fms(f, d, "PlaceAdvertAction") is { } a ? Drops(p, right, y, "Place Advert", null, h, a) : right;
    private static float Ask(Bx p, CrewFacts f, CrewDept d, float right, float y, float h) => Fms(f, d, "!PlaceAdvertAction") is { } a ? Drops(p, right, y, "Make Board Request", null, h, a) : right;
    private static float Link(Bx t, float right, string text, string act) { float w = Wide(text, 13) + 6; t.Add(new Bx { X = right - w, Y = 9, W = w, H = 20, Text = text, Size = 13, Ink = Accented, Align = 1, Do = act, Lit = true }); return right - w - 10; }

    // The strip of facts: a word over each, its number large, and what goes with it
    internal sealed record Fact(string Name, string Big, string Small = "", uint Ink = Txt, string Tip = "");
    private static Bx Strip(Bx page, float iw, out float right, bool key = true) { var t = page.Add(new Bx { Key = "facts", X = LeftX, Y = TopY, W = iw, H = TopH, Fill = Tile, Edge = Edge, Round = 8 }); right = iw - 2 - Pad; return t; }
    private static void Facts(Bx t, float right, IEnumerable<Fact> all)
    {
        const string suits = "How well they suit their job"; var l = all.Where(a => a != null && (a.Big != "" || a.Small != "")).ToList(); float kw = Wide(suits, 14) + 38;
        static float W(Fact a) => Math.Max(Wide(a.Name, 13), (a.Big == "" ? 0 : Wide(a.Big, 18, true) + 7) + Wide(a.Small, a.Big == "" ? 15 : 14, a.Big == "") * 1.01f) + 2;
        float need = l.Sum(W), room = right - Pad - 20; bool key = need + kw + 22 * l.Count <= room; if (key) { Ring(t, right - kw, 14, 26, new Named { Name = "-" }, 0.78); T(t, right - kw + 34, 17, kw - 34, suits, 14, Soft); room -= kw + 20; }
        float gap = Math.Clamp((room - need) / Math.Max(1, l.Count), 16, 44), x = Pad, over = need + gap * (l.Count - 1) - room; var longest = over > 0 ? l.OrderByDescending(W).First() : null;
        foreach (var a in l)
        {
            // the longest gives way where all of it doesn't fit
            float w = a == longest ? Math.Max(60, W(a) - over) : W(a); var b = t.Add(new Bx { X = x, Y = 6, W = w, H = 44 }); if (a.Tip != "") { b.Tip = new() { ("", a.Tip) }; b.TipTitle = a.Name; }
            T(b, 0, 0, w, a.Name, 13, Mute); float sx = 0; if (a.Big != "") { float bw = Wide(a.Big, 18, true) + 1; T(b, 0, 18, bw, a.Big, 18, a.Ink, true); sx = bw + 6; }
            if (a.Small != "") { bool lone = a.Big == ""; float z = lone ? 15 : 14; T(b, sx, lone ? 20 : 22, w - sx, Cut(lone ? a.Small : Whole(a.Small, w - sx, z), w - sx, z, lone), z, lone ? Txt : Soft, lone); } x += w + gap;
        }
    }
    private static Fact Staffed(string name, int count, int places) => new(name, count.ToString(Inv), places < 0 ? "" : $"of {places} {(places == 1 ? "place" : "places")}");
    private static Fact Opens(IEnumerable<CrewJob> jobs) { var o = CrewRule.Openings(jobs); int n = o.Sum(j => j.Open); string all = string.Join(", ", o.Select(j => j.Open == 1 ? j.Title : $"{j.Open} {j.Title}")); return new("Open places", n.ToString(Inv), all, n > 0 ? Amber : Txt, o.Count > 2 ? all : ""); }

    // ---- Overview ---------------------------------------------------------------------------------------------------------------------------------------------

    private static void Overview(Bx page, CrewFacts f, CrewLook l, float iw, float top, float foot)
    {
        var s = Strip(page, iw, out float right); right = Plain(s, right, 10, "Find Staff", "go:find", true); right = Plain(s, right, 10, "Shortlists", "go:lists");
        int all = f.Depts.Sum(d => d.Count), places = f.Depts.All(d => d.Places >= 0) ? f.Depts.Sum(d => d.Places) : -1; string board = CrewRule.Board(f);
        Facts(s, right, new[] { Staffed("Staff", all, places), Opens(f.Jobs), board == "" ? null : new Fact("Board on staff numbers", "", board, Tip: string.Join("\n", f.Depts.Where(d => d.Board != "").Select(d => d.Board))), new Fact("Staff search range", "", f.Range),
            double.IsNaN(f.Lists) ? null : new Fact("Shortlists", N(f.Lists), $"{(f.Lists == 1 ? "list" : "lists")}, {Many(f.Listed)} staff") });

        float low = foot - LowH, mh = low - Gap - top, dw = (iw - RightW - Gap - 2 * Gap) / 3;
        for (int i = 0; i < f.Depts.Count && i < 3; i++) Dept(page, f, l, f.Depts[i], i, LeftX + i * (dw + Gap), top, dw, mh);
        float rx = LeftX + iw - RightW; var picked = f.Depts.SelectMany(d => d.Jobs.Select(j => (d, j))).FirstOrDefault(q => CrewRule.Key(q.d, q.j) == l.Group);
        if (l.Group != "" && picked.j != null) Group(page, f, l, picked.d, picked.j, rx, top, RightW, mh); else { float used = Places(page, f, rx, top, RightW, mh); League(page, f, rx, top + used, RightW, mh - used); }
        Low(page, f, LeftX, low, dw, rx);
    }

    private const float One = 54, Head1 = 20, FaceGap = 4;
    private static void Dept(Bx page, CrewFacts f, CrewLook l, CrewDept d, int at, float x, float y, float w, float h)
    {
        var t = Panel(page, "dept" + at, x, y, w, h, d.Name, CrewRule.Filled(d.Count, d.Places)); Ask(t, f, d, w - 2 - 8, 5, SmallH);
        var jobs = d.Jobs; if (jobs.Count == 0) return; float room = h - 2 - HeadLine, iw = w - 2;
        // as large as all of it has room for, each job with its share of what is left over
        float face = 32; float Need(CrewJob j, float d1) { if (!j.Group) return One; int per = Per(iw, d1), rows = Math.Max(1, (int)Math.Ceiling((j.Now.Count + j.Open) / (float)per)); return 12 + Head1 + 7 + rows * (d1 + FaceGap) - FaceGap + 10; }
        while (face > 20 && jobs.Sum(j => Need(j, face)) > room) face -= 2;
        float need = jobs.Sum(j => Need(j, face)), more = Math.Max(0, room - need), share = jobs.Sum(j => j.Group ? 1.5f : 1); Bx to = t; float cy = HeadLine, rw = iw;
        if (need > room + 0.5f) { to = t.Add(new Bx { X = 0, Y = HeadLine, W = iw, H = room - 1, Scrolls = true, Sig = "jobs " + d.Name }); cy = 0; rw -= Slim; }
        for (int i = 0; i < jobs.Count; i++)
        {
            var j = jobs[i]; float jh = (float)Math.Floor(Need(j, face) + more * (j.Group ? 1.5f : 1) / share); Job(to, f, l, d, j, cy, rw, jh, face); cy += jh; if (i < jobs.Count - 1) Hair(to, 0, cy - 1, rw, 0.09f);
        }
    }
    private static int Per(float iw, float d) => Math.Max(1, (int)((iw - 2 * Pad - Slim + FaceGap) / (d + FaceGap)));

    private static void Job(Bx to, CrewFacts f, CrewLook l, CrewDept d, CrewJob j, float y, float w, float h, float face)
    {
        string key = CrewRule.Key(d, j); float mid = h / 2;
        if (!j.Group)
        {
            var r = to.Add(new Bx { Y = y, W = w, H = h - 1 }); const float s = 40; var m = j.Now.FirstOrDefault(); float x = Pad + s + 12;
            if (m == null)
            {
                bool open = j.Open > 0; if (open) Free(r, Pad, mid - s / 2, s); else r.Add(new Bx { X = Pad, Y = mid - s / 2, W = s, H = s, Sig = "none", Draw = g => Dashes(g, s, Olr.EdgeStrong, 1.5f) });
                T(r, x, mid - 21, w - x - Pad, open ? "Open place" : j.Limit == 0 ? "No places" : "Nobody", 16, open ? Amber : Mute, true); T(r, x, mid + 2, w - x - Pad, Cut(j.Name, w - x - Pad, 14), 14, Soft); return;
            }
            Ring(r, Pad, mid - s / 2, s, m.P, m.Fit); string job = m.Job == "" ? j.Name : m.Job; float end = Bests(r, f, m, w - Pad, mid, w - Pad - BestsWide(f, m, 2) - 10 - x < Wide(job, 14) ? 1 : 2);   // the job in full comes before the second figure
            Who(r, l, m, x, mid - 10, end - 10 - x, 16); T(r, x, mid + 2, end - 10 - x, Cut(job, end - 10 - x, 14), 14, Soft); return;
        }
        bool on = l.Group == key; var b = to.Add(new Bx { Y = y, W = w, H = h - 1, Fill = on ? Olr.Picked : null, Do = "group:" + (on ? "" : key), Lit = !on }); if (on) b.Add(new Bx { W = 3, H = h - 1, Fill = Accented });
        var who = CrewRule.ByFit(j.Now).ToList(); int per = Per(w == 0 ? 1 : w, face), all = who.Count + j.Open, rows = Math.Max(1, (int)Math.Ceiling(all / (float)per)); float high = Head1 + 7 + rows * (face + FaceGap) - FaceGap, at = Math.Max(4, (float)Math.Floor((h - 1 - high) / 2));
        string count = j.Limited ? $"{j.Count} of {j.Limit}" : j.Count.ToString(Inv); float cw = Wide(count, 15) + 2, right = w - Pad - cw; T(b, right, at, cw, count, 15, Olr.Second, false, 1); right -= 10;
        if (j.Open > 0) { string o = $"{j.Open} open"; float ow = Wide(o, 15, true) + 2; T(b, right - ow, at, ow, o, 15, Amber, true, 1); right -= ow + 10; }
        float tw = Math.Min(Wide(j.Title, 16, true) + 2, right - Pad); T(b, Pad, at - 1, tw, Cut(j.Title, tw, 16, true), 16, Txt, true); if (j.Sub != "" && right - Pad - tw > 90) T(b, Pad + tw + 9, at + 1, right - Pad - tw - 9, Cut(Whole(j.Sub, right - Pad - tw - 9, 13), right - Pad - tw - 9, 13), 13, Mute);
        for (int i = 0; i < all; i++) { float fx = Pad + i % per * (face + FaceGap), fy = at + Head1 + 7 + i / per * (face + FaceGap); if (i < who.Count) Ring(b, fx, fy, face, who[i].P, who[i].Fit); else Free(b, fx, fy, face); }
    }

    // Who has the job that is pressed
    private static void Group(Bx page, CrewFacts f, CrewLook l, CrewDept d, CrewJob j, float x, float y, float w, float h)
    {
        var t = Panel(page, "group", x, y, w, h, j.Title, CrewRule.Filled(j.Count, j.Limited ? j.Limit : -1)); Link(t, w - 2 - Pad, "Close", "group:"); float at = HeadLine + 10, iw = w - 2 - 2 * Pad;
        if (j.Open > 0) { Opening(t, f, d, Pad, at, iw, j.Open == 1 ? "1 open place" : $"{j.Open} open places", ""); at += 50; }
        var cols = CrewRule.Cols(f, j, d == null ? 0 : f.Depts.IndexOf(d), 4); const float cw = 58, rh = 34; float cx = w - 2 - Pad - Slim - cols.Count * cw; T(t, Pad + 38, at, 100, "Name", 12, Mute); for (int i = 0; i < cols.Count; i++) T(t, cx + i * cw, at, cw, Crew.All[cols[i]].Short, 12, Mute, false, 0); at += 20;
        var men = CrewRule.ByFit(j.Now).ToList(); float room = h - 2 - at - 8, row = men.Count == 0 ? rh : Math.Clamp(room / men.Count, 30, rh); if (row * men.Count > room + 0.5f) row = RowRest.High(room, 30);
        if (men.Count == 0) { T(t, Pad, at + 8, iw, "Nobody has this job.", 14, Soft); return; }
        t.Add(new Bx { X = Pad, Y = at, W = iw, H = room, Scrolls = true, Whole = true, Sig = "group " + j.Name, Rows = men.Count, RowH = row, Holds = TrainingPeople.Said(men.Select(m => Words(f, l, m, cols) + row)), Row = i =>
        {
            var m = men[i]; var r = new Bx { Y = i * row, W = iw - Slim, H = row }; if (i > 0) Hair(r, 0, 0, r.W, 0.09f); Ring(r, 0, row / 2 - 13, 26, m.P, m.Fit); Who(r, l, m, 38, row / 2, cx - Pad - 46, 15, false);
            for (int k = 0; k < cols.Count; k++) Value(r, cx - Pad + k * cw, 0, cw, row, m, cols[k], false); return r;
        } });
    }
    private static string Words(CrewFacts f, CrewLook l, CrewMan m, IEnumerable<int> cols) => $"{m.Key}{m.P.Name}{m.Job}{m.Team}{m.Age}{m.Wage}{m.Until}{m.Type}{m.Nation}{m.Fit:0.00}{string.Join(",", cols.Select(a => m.V[a] + (CrewRule.Counts(f, m, a) ? "*" : "")))}{l.Ticked.Contains(m.Key)}{l.Bare?.Invoke(m)}{m.Answers > 0}";

    private static void Value(Bx r, float x, float y, float w, float h, CrewMan m, int a, bool key)
    {
        if (key) r.Add(new Bx { X = x + 1, Y = y + 1, W = w - 2, H = h - 1, Fill = Olr.Picked }); bool has = m.Has(a); if (!has && m.Answers == 0) return;
        T(r, x, y + h / 2 - 11.5f, w, has ? N(m.V[a]) : "-", 16, has ? Scale.Attr((float)m.V[a]) : Mute, has, 0);
    }

    // An open place, and what fills it
    private static void Opening(Bx t, CrewFacts f, CrewDept d, float x, float y, float w, string what, string sub, float size = 16)
    {
        var b = t.Add(new Bx { X = x, Y = y, W = w, H = 42, Fill = Olr.Bar, Edge = Olr.Rule, Round = 6 }); Free(b, 9, 6, 28); float right = Plain(b, w - 2 - 9, 6, "Find Staff", "go:find", h: SmallH); right = Advert(b, f, d, right, 6, SmallH);
        // a job is never cut (0.58.2's run: "Performance Anal..."): the whole list a little smaller, and the longest names in two lines
        float tw = Math.Min(Wide(what, size, true) + 2, right - 48);
        if (Wide(what, size, true) > right - 48 && Halves(what) is var (one, two)) { float z = 14; while (z > 11 && Math.Max(Wide(one, z, true), Wide(two, z, true)) > right - 48) z -= 0.5f; T(b, 48, 2, right - 48, one, z, Txt, true); T(b, 48, 19, right - 48, two, z, Txt, true); return; }
        T(b, 48, 9 + (16 - size) * 0.7f, tw, Cut(what, tw, size, true), size, Txt, true); if (sub != "" && right - 48 - tw - 9 >= Wide(sub, 13)) T(b, 48 + tw + 9, 11, right - 48 - tw - 9, sub, 13, Mute);
    }

    private static float OpeningRoom(CrewFacts f, CrewDept d, float w) => w - 2 - 9 - Wide("Find Staff", 13) - 26 - 8 - 48 - (Fms(f, d, "PlaceAdvertAction") == null ? 0 : Wide("Place Advert", 13) + 44 + 8);
    // At the blank that leaves the longer half shortest; null: one word
    internal static (string, string)? Halves(string s)
    {
        (string, string)? best = null; float least = float.MaxValue; for (int i = s.IndexOf(' '); i > 0; i = s.IndexOf(' ', i + 1)) { string a = s.Substring(0, i), b = s.Substring(i + 1); float w = Math.Max(Wide(a, 14, true), Wide(b, 14, true)); if (w < least) { least = w; best = (a, b); } } return best;
    }

    // Returns what it takes, its gap with it: nothing where every place is filled
    private static float Places(Bx page, CrewFacts f, float x, float y, float w, float room)
    {
        var all = f.Depts.SelectMany(d => d.Jobs.Where(j => j.Open > 0).Select(j => (d, j))).ToList(); if (all.Count == 0) return 0; const float step = 48; int show = Math.Min(all.Count, 4); float High(int n) => 2 + HeadLine + 10 + n * step - 6 + 10;
        // the rest is the league's: 18 a row, or its figures stand in one another (fewer places are seen then, the others by scrolling)
        float league = 2 + HeadLine + 12 + 18 * (Crew.Areas.Sum(a => a.Length) + 1.3f * f.Depts.Count); while (show > 2 && room - High(show) - Gap < league) show--; float h = High(show);
        var t = Panel(page, "places", x, y, w, h, "Open places", all.Sum(q => q.j.Open).ToString(Inv)); Bx to = t; float cy = HeadLine + 10, cx = Pad, cw = w - 2 - 2 * Pad;
        if (all.Count > show) { to = t.Add(new Bx { X = Pad, Y = cy, W = cw, H = show * step - 6, Scrolls = true, Sig = "open places" }); cx = cy = 0; cw -= Slim; }
        float size = 16; foreach (var (d, j) in all) for (float free = OpeningRoom(f, d, cw); size > 14 && Wide(j.Title, size, true) > free && Wide(j.Title, 14, true) <= free;) size -= 0.5f;
        foreach (var (d, j) in all) { Opening(to, f, d, cx, cy, cw, j.Title, (j.Open > 1 ? $"{j.Open} open, " : "") + $"{j.Count} of {j.Limit}", size); cy += step; } return h + Gap;
    }

    // Each department's measures, every club a dot
    private static void League(Bx page, CrewFacts f, float x, float y, float w, float h)
    {
        var t = Panel(page, "league", x, y, w, h, "Ability against the league"); var has = Enumerable.Range(0, 3).Where(i => i < f.Depts.Count).ToList(); int rows = has.Sum(i => Crew.Areas[i].Length); float room = h - 2 - HeadLine - 12, one = Math.Min(30, room / (rows + 1.3f * has.Count)), at = HeadLine + 4;
        foreach (int i in has)
        {
            float hh = one * 1.3f; Head3(t, Pad, at + hh - 21, 200, Crew.Depts[i]); string to = Crew.Depts[i] + " Team"; float lw = Wide(to, 13) + 4; t.Add(new Bx { X = w - 2 - Pad - lw, Y = at + hh - 21, W = lw, H = 19, Text = to, Size = 13, Ink = Accented, Align = 1, Do = "tab:" + (i + 1), Lit = true }); at += hh;
            for (int a = 0; a < Crew.Areas[i].Length; a++, at += one)
            {
                T(t, Pad, at + one / 2 - 10, 148, Crew.All[Crew.Areas[i][a]].Name, 14, Olr.Second); var s = CrewRule.Stands(f.League[i], a); if (s == null) { T(t, Pad + 154, at + one / 2 - 9, 160, f.League[i] != null ? "Not known" : a == 0 ? "Reading the league\u2026" : "", 13, Mute); continue; }
                Dots(t, Pad + 154, at, w - 2 - 2 * Pad - 154 - 88, one, s, Crew.All[Crew.Areas[i][a]].Name); Ours(t, w - 2 - Pad, at + one / 2, s);
            }
        }
    }
    private static void Ours(Bx t, float right, float mid, CrewRule.Standing s)
    {
        if (double.IsNaN(s.Ours)) return; T(t, right - 82, mid - 10.5f, 40, s.Ours.ToString("0.0", Inv), 15, Scale.Attr((float)Math.Round(s.Ours)), true, 1); T(t, right - 38, mid - 10, 38, OfferFigures.Nth(s.Place), 14, Soft, false, 1);
    }
    // Every club on a line from 1 to 20: ours larger, in the club's colour; the league's median a stroke
    private static void Dots(Bx t, float x, float y, float w, float h, CrewRule.Standing s, string what)
    {
        float X(double v) => (float)((Math.Clamp(v, 1, 20) - 1) / 19 * (w - 12) + 6); float m = h / 2; uint us = UsMark;
        var b = t.Add(new Bx { X = x, Y = y, W = w, H = h, Sig = $"{us} {s.Median:0.00} {string.Join(",", s.Clubs.Select(c => c.V.ToString("0.0", Inv) + (c.Club.Own ? "*" : "")))}" });
        b.Draw = g => { g.Line(0, m, w, m, Olr.Edge, 1, 1); foreach (var (c, v) in s.Clubs) if (!c.Own) g.Disc(X(v), m, 3.5f, Mute, 0.55f); g.Line(X(s.Median), m - 7, X(s.Median), m + 7, Olr.Second, 1, 2); if (!double.IsNaN(s.Ours)) { g.Disc(X(s.Ours), m, 6.5f, White, 1); g.Disc(X(s.Ours), m, 4.5f, us, 1); } };
        b.Spots = s.Clubs.Select((c, i) => new TipSpot { X = X(c.V), Y = m, Title = c.Club.P.Name == "" ? "Not named" : c.Club.P.Name, Rows = new() { (what, c.V.ToString("0.0", Inv)), ("Place", $"{OfferFigures.Nth(1 + s.Clubs.Count(q => q.V > c.V + 1e-4))} of {s.Of}"), ("Median", s.Median.ToString("0.0", Inv)) } }).ToList();
    }

    private static readonly string[] Loads = { "Very heavy", "Heavy", "Average", "Light" };
    private static uint LoadInk(int i) => i == 0 ? Scale.Low : i == 1 ? Scale.SlightlyLow : i == 2 ? Scale.Mid : Scale.Good;
    private static void Low(Bx page, CrewFacts f, float x, float y, float w, float rx)
    {
        float mid = HeadLine + (LowH - 2 - HeadLine) / 2, iw = w - 2 - 2 * Pad; Bx P(string key, string title, int i, string link, string act) { var t = Panel(page, key, i == 3 ? rx : x + i * (w + Gap), y, i == 3 ? RightW : w, LowH, title); Link(t, (i == 3 ? RightW : w) - 2 - Pad, link, act); return t; }
        void Keys(Bx t, (string Name, double N, uint Ink)[] k)
        {
            double sum = k.Sum(q => double.IsNaN(q.N) ? 0 : q.N); int parts = k.Count(q => q.N > 0); float bx = Pad; if (sum <= 0) t.Add(new Bx { X = Pad, Y = mid - 18, W = iw, H = 10, Fill = Deep, Round = 2 });
            foreach (var q in k.Where(q => q.N > 0)) { float bw = (float)((iw - 3 * (parts - 1)) * q.N / sum); t.Add(new Bx { X = bx, Y = mid - 18, W = bw, H = 10, Fill = q.Ink, Round = 2 }); bx += bw + 3; }
            var ws = k.Select(q => 15 + Wide(Many(q.N), 16, true) + 6 + Wide(q.Name, 14)).ToArray(); float gap = k.Length < 2 ? 0 : Math.Max(4, (iw - ws.Sum()) / (k.Length - 1)), kx = Pad;
            for (int i = 0; i < k.Length; i++) { bool none = !(k[i].N > 0); float nw = Wide(Many(k[i].N), 16, true) + 1; t.Add(new Bx { X = kx, Y = mid + 7, W = 9, H = 9, Fill = k[i].Ink, FillA = none ? 0.45f : 1, Round = 2 }); T(t, kx + 15, mid, nw, Many(k[i].N), 16, none ? Mute : White, true); T(t, kx + 20 + nw, mid + 1, ws[i] - 20 - nw + 3, k[i].Name, 14, none ? Mute : Olr.Second); kx += ws[i] + gap; }
        }
        void Three(Bx t, float tw, (string Name, string V)[] k, float size) { float room = tw - 2 - 2 * Pad; var ws = k.Select(q => Math.Max(Wide(q.Name, 14), Wide(Or(q.V), size, true)) + 4).ToArray(); float gap = (room - ws.Sum()) / 3, x3 = Pad; bool even = gap < 8 || ws.Max() + 8 < room / 3; for (int i = 0; i < 3; i++) { float cw = even ? room / 3 : ws[i] + gap; T(t, x3, mid - 22, cw - 6, Cut(k[i].Name, cw - 6, 14), 14, Soft); T(t, x3, mid - 1, cw - 6, Cut(Or(k[i].V), cw - 6, size, true), size, Txt, true); x3 += cw; } }
        Keys(P("load", "Coach workload", 0, "Coach Assignments", "go:coaches"), Loads.Select((s, i) => (s, f.Load[i], LoadInk(i))).ToArray());
        Keys(P("duties", "Responsibilities", 1, "Responsibilities", "go:duties"), new[] { ("Under your control", f.Mine, Accented), ("Delegated to staff", f.Theirs, Olr.EdgeStrong) });
        Three(P("advice", "Advice and reports", 2, "Change", "go:advice"), w, new[] { ("Player Targets", f.Targets), ("Staff Meetings", f.Meetings), ("Analyst Reports", f.Reports) }, 15);
        Three(P("moves", "Staff moves", 3, "Staff offers", "go:offers"), RightW, new[] { ("Pending", Many(f.Pending)), ("Transfers in", Many(f.In)), ("Transfers out", Many(f.Out)) }, 20);
    }
}
