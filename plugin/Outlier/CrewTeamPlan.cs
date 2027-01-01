using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.RecruitDraw;
using static Outlier.Sheet;

namespace Outlier;

// Staff > Coaching, Recruitment and Medical Team, and All Staff (drawing screens/staff-overview/v2): a department's people by job with what counts for it lit, and its ability
// among the league's clubs; everybody in one list with one of them in full beside it.
internal static partial class CrewPlan
{
    private sealed record Col(string Key, string Head, float W, sbyte Align, Action<Bx, CrewMan, float, float, float> Cell);      // x, width, middle
    private const float LabelH = 26, RowLeast = 25, RowMost = 44, NameX = Pad + 15 + 10 + 26 + 10;
    // the one who is chosen: wide enough for FM's longest names of attributes; and each of the three under "Best at"
    private const float ManW = 576; private static readonly float BestW = Crew.All.Max(a => Wide(a.Short, 14)) + 7 + Wide("20", 16, true) + 12;

    // FM's own table is there for what isn't here (its columns can be changed): the last of the views
    internal static readonly string[] ViewNames = Crew.Views.Append("FM's own table").ToArray();
    internal static readonly string[] AllViews = new[] { "General" }.Concat(ViewNames).ToArray();
    internal static List<(string Text, string Job, string Team)> Filters(CrewFacts f, CrewLook l, Crew.Tab tab)
    {
        int d = tab == Crew.Tab.All ? l.Seg : Crew.DeptOf(tab); var men = f.Men.Where(m => d < 0 || m.Dept == d).ToList(); var teams = men.Select(m => m.Team).Where(s => s != "").Distinct().ToList();
        var all = new List<(string, string, string)> { ("Everybody", "", "") }; all.AddRange(men.Select(m => m.Job).Where(s => s != "").Distinct().Take(20).Select(s => (s, s, ""))); if (teams.Count > 1) all.AddRange(teams.Take(8).Select(s => (s, "", s))); return all;
    }
    private static (float X, float Y) _view, _filter;                     // where the two lists open, as last drawn
    private static Bx Menu(CrewFacts f, CrewLook l, Crew.Tab tab, float w, float h)
    {
        if (l.Menu == "view") { var names = tab == Crew.Tab.All ? AllViews : ViewNames; return MatchGrid.Lists(w, h, _view.X, _view.Y, 190, names, tab == Crew.Tab.All ? l.View[4] + 1 : l.View[(int)tab], "view:"); }
        if (l.Menu == "filter") { var all = Filters(f, l, tab); return MatchGrid.Lists(w, h, _filter.X, _filter.Y, 260, all.Select(a => a.Text).ToList(), all.FindIndex(a => a.Job == l.Job && a.Team == l.Team), "filter:"); } return null;
    }
    // View and Filter, and what is ticked; from the right edge
    private static float Choices(Bx t, CrewFacts f, CrewLook l, Crew.Tab tab, float right, float y, float h)
    {
        string on = l.Job != "" ? l.Job : l.Team != "" ? l.Team : "Filter"; float was = right; right = Drops(t, right, y, on, "menu:filter", h, null, l.Menu == "filter"); _filter = (t.X + was - 260, t.Y + y + h + 4);
        was = right; right = Drops(t, right, y, tab == Crew.Tab.All ? AllViews[l.View[4] + 1] : Crew.Views[l.View[(int)tab]], "menu:view", h, null, l.Menu == "view"); _view = (t.X + was - 190, t.Y + y + h + 4);
        var men = f.Men.Where(m => l.Ticked.Contains(m.Key) && m.Tag != null).ToList(); if (men.Count == 0) return right;
        right = Plain(t, right, y, "Clear", "tick:", h: h); right -= 92; t.Add(new Bx { X = right + 8, Y = y, W = 84, H = h, Act = new FmAct { On = men[0].Tag, Text = "Actions", More = men.Skip(1).Select(m => m.Tag).ToArray(), Key = "crew" } });
        string said = $"{men.Count} chosen"; float w = Wide(said, 14) + 4; T(t, right - w, y + h / 2 - 11, w, said, 14, Accented, false, 1); return right - w - 12;
    }

    // ---- a department's tab ------------------------------------------------------------------------------------------------------------------------------------

    private static void Team(Bx page, CrewFacts f, CrewLook l, Crew.Tab tab, float iw, float top, float foot)
    {
        int at = Crew.DeptOf(tab); if (at >= f.Depts.Count) return; var d = f.Depts[at]; var s = Strip(page, iw, out float right); right = Plain(s, right, 10, "Find Staff", "go:find", true); if (d.Open > 0) right = Advert(s, f, d, right, 10, 34); right = Ask(s, f, d, right, 10, 34);
        string load = string.Join(", ", new[] { 3, 2, 1, 0 }.Where(i => f.Load[i] > 0).Select(i => $"{N(f.Load[i])} {Loads[i].ToLowerInvariant()}"));
        Facts(s, right, new[] { Staffed("Staff", d.Count, d.Places), Opens(d.Jobs), d.Board == "" ? null : new Fact("Board feedback", "", CrewRule.Brief(d.Board), Tip: d.Board), at == 0 && load != "" ? new Fact("Coach workload", "", load) : null, new Fact("Staff search range", "", f.Range) });

        float rw = at == 0 ? 800 : 900, lw = iw - rw - Gap, h = foot - top; var t = Panel(page, "table", LeftX, top, lw, h, d.Name + " staff"); Choices(t, f, l, tab, lw - 2 - 8, 5, SmallH);
        Table(t, f, l, CrewRule.Rows(f, l, d.Jobs, true), Shown(f, l, l.View[(int)tab], lw - 2, false), lw - 2, HeadLine, h - 2, tab.ToString(), d, false);
        Areas(page, f, l, at, LeftX + lw + Gap, top, rw, h);
    }

    private static List<Col> Shown(CrewFacts f, CrewLook l, int view, float w, bool all)
    {
        Col Words(string key, string head, float cw, Func<CrewMan, string> s, sbyte al = -1, uint ink = Soft) => new(key, head, cw, al, (r, m, x, c, mid) => T(r, x, mid - 10.5f, c - 8, Cut(Or(s(m)), c - 8, 15), 15, ink, false, al));
        float Most(Func<CrewMan, string> s, float min) => Math.Max(min, f.Men.Select(m => Wide(s(m), 15)).DefaultIfEmpty(0).Max() + 12); float wage = Most(m => m.Wage, 80) + 8, until = Most(m => m.Until, 80) + 8;
        var l2 = new List<Col>(); var figures = new List<Col>();
        // three they are best at, two where a job or a team would be cut otherwise
        const float suits = 92, age = 50, leastName = 200; int best3 = w - NameX - Pad - Slim - suits - age - wage - until - Most(m => m.Job, 90) - 4 - Most(m => m.Team, 50) - leastName >= 3 * BestW ? 3 : 2;
        if (view < 0) { figures.Add(new("fit", "Suits job", suits, 0, (r, m, x, c, mid) => T(r, x, mid - 11.5f, c, Suit(m.Fit), 16, double.IsNaN(m.Fit) ? Mute : Fitness(m.Fit), !double.IsNaN(m.Fit), 0))); figures.Add(new("best", "Best at", best3 * BestW, -1, (r, m, x, c, mid) => { var best = CrewRule.Best(f, m, best3); for (int i = 0; i < best.Count; i++) Said(r, best[i], m.V[best[i]], x + i * BestW, mid, false); if (best.Count == 0 && m.Answers > 0) T(r, x, mid - 10, c, "No attributes", 14, Mute); })); figures.Add(Words("age", "Age", age, m => m.Age, 0, Txt)); figures.Add(Words("wage", "Wage", wage, m => m.Wage, 1, Txt)); figures.Add(Words("until", "Contract to", until, m => m.Until, 1, Txt)); }
        else if (view == Crew.Contract) { figures.Add(Words("age", "Age", 50, m => m.Age, 0, Txt)); figures.Add(Words("nation", "Nationality", 130, m => m.Nation)); if (f.Men.Any(m => m.Type != "")) figures.Add(Words("type", "Contract", 110, m => m.Type)); figures.Add(Words("wage", "Wage", wage, m => m.Wage, 1, Txt)); figures.Add(Words("until", "Contract to", until, m => m.Until, 1, Txt)); }
        else { var cols = Crew.Columns(view); float cw = cols.Length > 7 ? 54 : all ? 84 : 78; foreach (int a in cols) figures.Add(new("a" + a, Crew.All[a].Short, cw, 0, (r, m, x, c, mid) => Value(r, x, 0, c, r.H, m, a, CrewRule.Counts(f, m, a)))); }
        // job and team as wide as their words, the name what is left
        float left = w - NameX - Pad - Slim - figures.Sum(c => c.W); float job = Most(m => m.Job, 90) + 4, team = Most(m => m.Team, 50), name = left - job - team, least = Math.Min(leastName, left * 0.45f); if (name > left * 0.5f) { float more = (name - left * 0.5f) / 2; job += more; team += more; name = left * 0.5f; }
        if (name < least) { float less = least - name; job -= less * 0.7f; team -= less * 0.3f; name = least; }
        l2.Add(new("name", "Name", name, -1, (r, m, x, c, mid) => Who(r, l, m, x, mid, c - 8, 15))); l2.Add(Words("job", "Job", job, m => m.Job, -1, Olr.Second)); l2.Add(Words("team", "Team", team, m => m.Team)); l2.AddRange(figures); return l2;
    }

    // The rings of a good club's staff are all nearly full (0.57.0's log: 16 to 20), so the list says the figure too, out of 20 as FM has it
    private static string Suit(double fit) => double.IsNaN(fit) ? "-" : Math.Round(fit * 20).ToString(Inv);

    private static void Table(Bx t, CrewFacts f, CrewLook l, List<CrewRule.Row> rows, List<Col> cols, float w, float top, float foot, string name, CrewDept dept, bool pick)
    {
        float x = NameX; var xs = new List<float>(); foreach (var c in cols) { xs.Add(x); x += c.W; }
        if (!cols.Exists(c => c.Key == "fit")) Head("fit", "", Pad + 25, 26, 0); for (int i = 0; i < cols.Count; i++) Head(cols[i].Key, cols[i].Head, xs[i], cols[i].Align == 1 ? cols[i].W - 8 : cols[i].W, cols[i].Align);
        void Head(string key, string s, float hx, float hw, sbyte al)
        {
            bool on = l.Sort == key || l.Sort == "" && key == "fit" && pick; var b = t.Add(new Bx { X = hx, Y = top + 1, W = hw, H = LabelH - 2, Do = "sort:" + key, Lit = true, TipTitle = key == "fit" ? "How well they suit their job" : null, Tip = key == "fit" ? new() { ("", "FM's own figure, out of 20"), ("", "Press to sort by it") } : null });
            float sw = Wide(s, 12) + 2, ax = al < 0 ? sw + 3 : al == 0 ? (hw + sw) / 2 + 2 : hw - sw - 12; if (s != "") T(b, 0, 4, hw, s, 12, on ? Txt : Mute, false, al); if (on) { if (s == "") ax = hw / 2 - 4; bool up = l.Up; b.Add(new Bx { X = Math.Clamp(ax, 0, hw - 9), Y = 9, W = 9, H = 7, Sig = "way" + up, Draw = g => g.Path(up ? new[] { 0.5f, 5.5f, 4.5f, 1f, 8.5f, 5.5f } : new[] { 0.5f, 1f, 4.5f, 5.5f, 8.5f, 1f }, Txt, 1, 1.5f) }); }
        }
        Hair(t, 0, top + LabelH - 1, w, 0.12f); top += LabelH; float room = foot - top - 4; if (rows.Count == 0) { T(t, 0, top + 30, w, "Nobody with this filter.", 14, Soft, false, 0); return; }
        float rh = Math.Clamp(room / rows.Count, RowLeast, RowMost); bool scrolls = rh * rows.Count > room + 0.5f; if (scrolls) rh = RowRest.High(room, 28); float rw = w - (scrolls ? Slim : 0);
        t.Add(new Bx { X = 0, Y = top, W = w, H = room, Scrolls = true, Whole = true, Sig = "staff " + name, Rows = rows.Count, RowH = rh, Turn = l.Turn, To = pick && scrolls ? Math.Clamp((rows.FindIndex(q => q.Man?.Key == l.Man) - (int)(room / rh / 2)) * rh, 0, Math.Max(0, rows.Count * rh - room)) : 0,
            Holds = TrainingPeople.Said(rows.Select((r, i) => (r.Man == null ? "open " + r.Open.Name + (dept?.Tag != null) : Words(f, l, r.Man, Enumerable.Range(0, Crew.All.Length))) + New(i)).Append($"{rh}{w}{string.Join(",", cols.Select(c => c.Key + c.W))}{(pick ? l.Man : "")}")), Row = i =>
        {
            var (m, open) = rows[i]; var r = new Bx { Y = i * rh, W = rw, H = rh }; float mid = rh / 2;
            if (i > 0) { if (New(i)) r.Add(new Bx { W = rw, H = 2, Fill = Edge }); else Hair(r, 0, 0, rw, 0.07f); }
            if (m == null)
            {
                Free(r, Pad + 25, mid - 12, 24); T(r, xs[0] + FaceIcon + 5, mid - 10.5f, cols[0].W - 30, "Open place", 15, Amber, true); T(r, xs[1], mid - 10.5f, cols[1].W - 8, Cut(open.Title, cols[1].W - 8, 15), 15, Olr.Second);
                float right = Plain(r, rw - Pad, mid - 11.5f, "Find Staff", "go:find", h: 24); if (dept != null) Advert(r, f, dept, right, mid - 11.5f, 24); return r;
            }
            bool on = pick && m.Key == l.Man; if (pick) { r.Do = "man:" + m.Key; r.Lit = !on; } if (on) { r.Fill = Olr.Picked; r.Add(new Bx { W = 3, H = rh, Fill = Accented }); }
            if (m.Tag != null && !m.You) { var k = r.Add(new Bx { X = Pad - 5, Y = 0, W = 27, H = rh, Do = "tick:" + m.Key, Lit = true }); FindPlan.TickBox(k, 5, mid, l.Ticked.Contains(m.Key)); }
            float fd = Math.Min(26, rh - 1); Ring(r, Pad + 25 + (26 - fd) / 2, mid - fd / 2, fd, m.P, m.Fit); for (int k = 0; k < cols.Count; k++) cols[k].Cell(r, m, xs[k], cols[k].W, mid); return r;
        } });
        // another job begins here
        bool New(int i) => l.Sort == "" && !pick && i > 0 && (rows[i].Man?.Job ?? rows[i - 1].Man?.Job) != rows[i - 1].Man?.Job;
    }

    // What the department is measured in, each with every club, ours, and our best at it; under it the clubs, by what is pressed or by all of it
    private static void Areas(Bx page, CrewFacts f, CrewLook l, int at, float x, float y, float w, float h)
    {
        var areas = Crew.Areas[at]; float rh = at == 0 ? 39 : 46, ah = 2 + HeadLine + LabelH + areas.Length * rh; var g = f.League[at]; var t = Panel(page, "areas", x, y, w, ah, "Ability against the league", "Average of each club\u2019s best three"); float top = HeadLine, r = w - 2 - Pad, bx = r - 205; const float dx = Pad + 164;
        T(t, Pad, top + 4, 100, "Area", 12, Mute); T(t, bx - 100, top + 4, 40, "Us", 12, Mute, false, 1); T(t, bx - 56, top + 4, 38, "Place", 12, Mute, false, 1); T(t, bx, top + 4, 200, "Our best", 12, Mute); top += LabelH;
        for (int i = 0; i < areas.Length; i++, top += rh)
        {
            bool on = l.Area[at] == i; var b = t.Add(new Bx { Y = top, W = w - 2, H = rh, Fill = on ? Olr.Picked : null, Do = $"area:{at}:{(on ? -1 : i)}", Lit = !on }); if (on) b.Add(new Bx { W = 3, H = rh, Fill = Accented }); Hair(b, 0, 0, w - 2, 0.09f);
            string name = Crew.All[areas[i]].Name; T(b, Pad, rh / 2 - 10.5f, 158, name, 15, Olr.Second); var s = CrewRule.Stands(g, i); if (s != null) { Dots(b, dx, 0, bx - 18 - 88 - dx, rh, s, name); Ours(b, bx - 18, rh / 2, s); } else if (i == 0) T(b, dx, rh / 2 - 10, 300, g == null ? "Reading the league\u2026" : "FM named no clubs", 14, Mute);
            if (CrewRule.Top(f, at, areas[i]) is { } m) { string v = N(m.V[areas[i]]); float vw = Wide(v, 16, true) + 1; Who(b, l, m, bx, rh / 2, 205 - vw - 8, 15, false); T(b, r - vw, rh / 2 - 11.5f, vw, v, 16, Scale.Attr((float)m.V[areas[i]]), true, 1); }
        }

        y += ah + Gap; h -= ah + Gap; var all = CrewRule.Stands(g, l.Area[at]); string by = l.Area[at] < 0 ? "Average of every area" : Crew.All[areas[l.Area[at]]].Name;
        var c = Panel(page, "clubs", x, y, w, h, "All clubs", Cut(by, w - 2 - 165, 13)); if (all == null) return; int half = (all.Clubs.Count + 1) / 2; float cw = (w - 2 - 2 * Pad - 28) / 2, room = h - 2 - HeadLine - 12, one = Math.Min(44, room / Math.Max(1, half)); Bx to = c; float oy = HeadLine + 6, ox = Pad;
        if (one < 24) { one = 26; to = c.Add(new Bx { X = Pad, Y = oy, W = w - 2 - Pad, H = room, Scrolls = true, Sig = "clubs " + at }); oy = ox = 0; cw -= Slim / 2; }
        for (int i = 0; i < all.Clubs.Count; i++)
        {
            var (club, v) = all.Clubs[i]; float cx = ox + i / half * (cw + 28), cy = oy + i % half * one, mid = one / 2; var b = to.Add(new Bx { X = cx, Y = cy, W = cw, H = one, Fill = club.Own ? UsMark : null, FillA = club.Own ? UsWash : 1 }); if (i % half > 0 && !club.Own) Hair(b, 0, 0, cw, 0.07f);
            int place = 1 + all.Clubs.Count(q => q.V > v + 1e-4); T(b, 2, mid - 10, 24, place.ToString(Inv), 14, Mute, false, 1); if (club.P.Ref != null) b.Add(new Bx { X = 36, Y = mid - 9, W = 18, H = 18, Badge = club.P }); string n = Cut(club.P.Name, cw - 62 - 140, 15, club.Own); T(b, 62, mid - 10.5f, cw - 62 - 138, n, 15, club.Own ? UsInk : Txt, club.Own, -1, As(club.P, n));
            uint ink = Scale.Attr((float)Math.Round(v)); b.Add(new Bx { X = cw - 132, Y = mid - 3.5f, W = 80, H = 7, Fill = Olr.Lifted, Round = 2 }); b.Add(new Bx { X = cw - 132, Y = mid - 3.5f, W = (float)(80 * Math.Clamp(v / 20, 0.02, 1)), H = 7, Fill = ink, Round = 2 }); T(b, cw - 48, mid - 10.5f, 42, v.ToString("0.0", Inv), 15, ink, true, 1);
        }
    }

    // ---- All Staff ----------------------------------------------------------------------------------------------------------------------------------------------

    private static void Everyone(Bx page, CrewFacts f, CrewLook l, float iw, float top, float foot)
    {
        var s = Strip(page, iw, out float right); right = Choices(s, f, l, Crew.Tab.All, right, 10, 34); var segs = new[] { "All" }.Concat(Crew.Depts).ToArray(); float sw = segs.Sum(q => Wide(q, 14) + 26); var g = s.Add(new Bx { X = right - sw, Y = 10, W = sw, H = 34, Fill = Olr.Bar, Edge = Olr.ActionEdge, Round = 4 }); float sx = 0;
        for (int i = 0; i < segs.Length; i++) { float w = Wide(segs[i], 14) + 26 - (i == segs.Length - 1 ? 2 : 0); bool on = l.Seg == i - 1; var b = g.Add(new Bx { X = sx, W = w, H = 32, Fill = on ? Main : null, Round = 3, Do = on ? null : "seg:" + (i - 1), Lit = !on }); T(b, 0, 6, w, segs[i], 14, on ? White : Olr.Second, false, 0); sx += w; } right -= sw + 12;
        int all = f.Depts.Sum(d => d.Count), places = f.Depts.All(d => d.Places >= 0) ? f.Depts.Sum(d => d.Places) : -1; Facts(s, right, new[] { Staffed("Staff", all, places) }.Concat(f.Depts.Select(d => new Fact(d.Name, d.Count.ToString(Inv), d.Places < 0 ? "" : $"of {d.Places}"))));

        float lw = iw - ManW - Gap, h = foot - top; var men = CrewRule.Listed(f, l); var one = CrewRule.Chosen(f, l, men); l.Man = one?.Key ?? "";
        var t = page.Add(new Bx { Key = "list", X = LeftX, Y = top, W = lw, H = h, Fill = Tile, Edge = Edge, Round = 8 }); Table(t, f, l, men.Select(m => new CrewRule.Row(m, null)).ToList(), Shown(f, l, l.View[4], lw - 2, true), lw - 2, 2, h - 2, "all", null, true);
        if (one != null) Man(page, f, l, one, LeftX + lw + Gap, top, ManW, h);
    }

    private static void Man(Bx page, CrewFacts f, CrewLook l, CrewMan m, float x, float y, float w, float h)
    {
        var t = page.Add(new Bx { Key = "man", X = x, Y = y, W = w, H = h, Fill = Tile, Edge = Edge, Round = 8 }); float iw = w - 2; const float headH = 100; uint us = UsMark; var a = l.About;
        t.Add(new Bx { X = 1, Y = 1, W = iw - 2, H = headH - 2, Sig = "wash " + us, Draw = g => { for (int i = 0; i < 40; i++) g.Rect(i * (iw - 2) / 40, 0, (iw - 2) / 40, headH - 2, us, 0.2f * (1 - i / 40f)); } }); Hair(t, 0, headH, iw, 0.12f);
        Ring(t, Pad, 14, 72, m.P, m.Fit); float nx = Pad + 72 + 16, nw = iw - nx - Pad; string name = m.You ? "You" : Fit(m.P.Name, nw, 20, true); T(t, nx, 15, Math.Min(nw, Full(name, 20, true) + 2), name, 20, White, true, -1, m.You ? null : As(m.P, name));
        T(t, nx, 44, nw, Cut(string.Join(", ", new[] { m.Job, m.Age == "" ? "" : m.Age + " years old" }.Where(s => s != "")), nw, 14), 14, Soft); string pay = StaffCardPlan.Figure(m.Wage) ? m.Wage : "", to = StaffCardPlan.Figure(m.Until) ? "to " + m.Until : ""; T(t, nx, 64, nw, Cut(string.Join(", ", new[] { pay, to }.Where(s => s != "")), nw, 14), 14, Soft);

        float foot = h - 2 - 54, top = headH + 12, cw = (iw - 2 * Pad - 22) / 2; const float row = 26; if (m.Tag != null)
        {
            float bw = (iw - 2 * Pad - 10) / 2; if (!m.You) { var b = t.Add(new Bx { X = Pad, Y = foot + 6, W = bw, H = 34, Fill = Main, Edge = Olr.MainEdge, Round = 4 }); b.Add(new Bx { Y = 6, W = bw - 2, H = 21, Text = "Open Profile", Size = 14, Ink = White, Align = 0, Link = m.P }); t.Add(new Bx { X = Pad + bw + 10, Y = foot + 6, W = bw, H = 34, Act = new FmAct { On = m.Tag, Text = "Actions", Key = m.Key } }); }
        }
        // a name is never cut: where another language has longer ones, all of them are smaller
        float small = 15; void Room(IEnumerable<string> names, float room) { foreach (string s in names) while (small > 11 && Wide(s, small) > room) small -= 0.5f; }
        float Head(string s, float hx, float hy, float hw) { Head3(t, hx, hy, hw, s); Hair(t, hx, hy + 23, hw, 0.12f); return hy + 28; }
        void Line(float lx, float ly, float lw, string what, string v, uint ink, bool bold, bool lit) { var r = t.Add(new Bx { X = lx, Y = ly, W = lw, H = row - 1, Fill = lit ? Olr.Picked : null }); if (lit) r.Add(new Bx { W = 2, H = row - 1, Fill = Accented }); float vw = Math.Min(lw * 0.7f, Wide(v, bold ? 16 : 15, bold) + 6); T(r, 8, 2 + (15 - small) * 0.7f, lw - vw - 20, Cut(what, lw - vw - 20, small), small, Olr.Second); T(r, lw - 8 - vw, bold ? 1 : 2, vw, Cut(v, vw, bold ? 16 : 15, bold), bold ? 16 : 15, ink, bold, 1); }
        float Of(string title, List<ManagerPlan.Attr> l1, float lx, float ly) { if (l1.Count == 0) return ly; ly = Head(title, lx, ly, cw); foreach (var q in l1) { bool none = StaffFacts.None(q); Line(lx, ly, cw, q.Name, none ? "-" : q.Text != "" ? q.Text : N(q.Value), none ? Mute : Scale.Attr((float)q.Value), true, a.Key(q)); ly += row; } return ly + 10; }
        if (a == null) { T(t, Pad, top + 8, iw - 2 * Pad, m.Tag == null ? "Not known" : $"Reading about {(m.You ? "you" : "them")}\u2026", 14, Soft); return; }
        Room(new[] { a.Own, a.Analysis, a.Medical, a.Knowledge, a.Mental }.Where(q => q != null).SelectMany(q => q).Select(q => q.Name), cw - 20 - Wide("20", 16, true) - 6);
        float end = top; if (!a.Plain)
        {
            // what their job is looked at for stands first: a physio's two with their department's, a scout's with what they know
            float le = m.Dept == 0 ? Of("Coaching", a.Own, Pad, top) : m.Dept == 1 ? Of("Recruitment", a.Analysis, Pad, top) : Of("Medical", a.Medical, Pad, top); if (m.Dept != 0) le = Of("Knowledge", a.Knowledge, Pad, le); float re = Of("Mental", a.Mental, Pad + cw + 22, top); if (m.Dept == 0) re = Of("Knowledge", a.Knowledge, Pad + cw + 22, re); end = Math.Max(le, re);
        }
        else if (m.Answers > 0) { T(t, Pad, top + 4, iw - 2 * Pad, "No attributes", 14, Soft); end += 36; }
        var info = new[] { ("Reputation", a.Reputation), ("Qualification", a.Badge), ("Personality", a.Personality), ("Coaching style", a.Style) }.Where(q => q.Item2 != "").ToList(); float left = foot - end - (info.Count == 0 ? 0 : 28 + info.Count * row);
        var jobs = a.Jobs.Where(j => j.Name != "" && ManagerPlan.Ring(j.Value) > 0).GroupBy(j => j.Name).Select(q => q.First()).OrderByDescending(j => j.Value).Take(Math.Clamp((int)((left - 38) / row), 0, 6)).ToList(); float wide = iw - 2 * Pad;
        if (jobs.Count > 0) { end = Head("Suits these jobs", Pad, end, wide); foreach (var j in jobs) { float part = ManagerPlan.Ring(j.Value); T(t, Pad + 8, end + 2, wide - 180, Cut(j.Name, wide - 180, 15), 15, Olr.Second); T(t, Pad + wide - 38, end + 1, 30, Suit(part), 16, Fitness(part), true, 1); t.Add(new Bx { X = Pad + wide - 158, Y = end + 9, W = 110, H = 7, Fill = Olr.Lifted, Round = 2 }); t.Add(new Bx { X = Pad + wide - 158, Y = end + 9, W = Math.Max(3, 110 * part), H = 7, Fill = Fitness(part), Round = 2 }); end += row; } end += 10; }
        if (info.Count > 0) { end = Head("Info", Pad, end, wide); foreach (var (what, v) in info) { Line(Pad, end, wide, what, v, Olr.Second, false, false); end += row; } }
    }
}
