using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.RecruitDraw;
using static Outlier.Sheet;

namespace Outlier;

// Scout Reports, a page of its own (the owner 1 Jan 2027, on 0.58.1: "The scout report where you got to look through each report and make a decision, or
// decide as a list was better and easier to use ... should be it's own screen"; 2 Jan 00:12 "Build it as drawn"). One at a time: at the left who is
// still to be decided on, beside them one report with all there is on it, under it the decision, which goes straight to the next. Or as a list
// (FindTable.cs), several at once. What a decision does: ReportRule.cs; what is read for it: FindRead.cs. Boxes only.
internal static partial class FindPlan
{
    private const float ReportY = Top + 54 + Gap;

    // Those that wait, as far as the filters leave them in, in the order they stand in; and the one that is looked at
    internal static (List<ReportRule.Item> All, List<ReportRule.Item> Left, ReportRule.Item Sel) Looked(Recruiting f, RecruitView v)
    {
        var r = v.Find.Rep; if (f.Needs.Count == 0) { r.Marks.Seen = new(); return (new(), new(), null); } var all = ReportRule.All(f, v.Find);
        if (r.Pos != "" && !all.Exists(i => i.N.At.Key == r.Pos) && r.Marks.Last == null) r.Pos = ""; var l = ReportRule.Left(all, r);
        if (r.List && OfReports.Of(r.Sort) is { } by && v.Cols.Has(OfReports, by.Key)) l = ColumnRule.Sorted(l, i => Of(f, v, new Line(i.S, i.C), by), by.Low, r.Turn);
        // who was looked at has gone from it (put on the shortlist on FM's own page, say): the one after them, not the first again
        var was = r.Marks.Seen; r.Marks.Seen = l.Select(i => i.P.Id).ToList(); var sel = l.Find(i => i.P.Id == r.Sel); if (sel == null && r.Sel != "" && was.Contains(r.Sel) && ReportRule.Next(was, was.Except(r.Marks.Seen).ToList(), r.Sel) is { Length: > 0 } next) { sel = l.Find(i => i.P.Id == next); r.Sel = next; }
        if (sel == null && l.Count > 0) { sel = l[0]; r.Sel = r.Auto = sel.P.Id; } return (all, l, sel);
    }

    // Every attribute there is of somebody in the position, those the role needs first
    private static readonly string[] OfKeeper = Groups("Goalkeeping"), OfField = Groups("Technical");
    private static string[] Groups(string first) => PlayerCols.Names(first).Concat(PlayerCols.Names("Mental")).Concat(PlayerCols.Names("Physical")).ToArray();
    internal static string[] Every(FindRule.Seek s) => s.Keys.Union(s.N.At.Mask == 1 ? OfKeeper : OfField).ToArray();

    internal static Bx Reports(Recruiting f, RecruitView v, float w, float h)
    {
        var page = new Bx { W = w, H = h }; var q = v.Find; var r = q.Rep; Comes(v, w); var (all, left, sel) = Looked(f, v); if (sel != null) RoleSet(sel.S); var at = new Dictionary<string, (float X, float Y, float W)>(); page.Pick = $"sel:{sel?.P.Id}";
        float y = ReportY, body = h - y - Top; bool reading = !f.Done && (!f.FoundIn || f.Needs.Count == 0); Above(page, f, v, all, left, w, at);
        if (r.List) Listed(page, f, v, all, left, w, y, body, reading);
        else if (sel == null) Done(page, f, v, all, w, y, body, reading);
        else
        {
            float qw = Roomy(w) ? 372 : 292; Queue(page, f, v, left, Left, y, qw, body); One(page, f, v, sel, left, Left + qw + Gap, y, w - Left * 2 - qw - Gap, body);
        }
        if (r.Open.StartsWith("to:", StringComparison.Ordinal)) Onto(page, f, v, r.Marks, r.Open, w, h);
        else if (r.Open != "" && at.TryGetValue(r.Open, out var o))
        {
            var rows = new List<(string, string, string, bool)>();
            switch (r.Open)
            {
                case "pos": rows.Add(("All Positions", all.Count.ToString(Inv), "pos:", r.Pos == "")); rows.AddRange(ReportRule.Positions(all).Select(k => (k.Name, k.Count.ToString(Inv), "pos:" + k.Key, r.Pos == k.Key))); break;
                case "focus": rows.Add(("All Focuses", all.Count.ToString(Inv), "focus:", r.Focus == "")); rows.AddRange(ReportRule.Focuses(all).Select(k => (k.Name, k.Count.ToString(Inv), "focus:" + k.Key, r.Focus == k.Key))); break;
                case "order": for (int i = 0; i < ReportRule.Orders.Length; i++) rows.Add((ReportRule.Orders[i], "", "order:" + i, r.Order == i)); break;
            }
            Choices(page.Add(new Bx { Key = "menu", W = w, H = h, Do = "open:" }), o, w, h, rows);
        }
        else if (r.List && q.Front && ColumnMenu.Draw(w, h, v.Cols, OfReports, v.Pick, Room(TableW(v, OfReports, w)), ColGap) is { } menu) page.Add(menu);
        return page;
    }

    // ---- on top: how they are looked at, which of them, and the money ----------------------------------------------------------------------

    private static void Above(Bx page, Recruiting f, RecruitView v, List<ReportRule.Item> all, List<ReportRule.Item> left, float w, Dictionary<string, (float X, float Y, float W)> at)
    {
        var r = v.Find.Rep; var t = page.Add(new Bx { Key = "strip", X = Left, Y = Top, W = w - Left * 2, H = 54, Fill = Tile, Edge = Edge, Round = 8 }); const float h = 36, y = 8; float x = 10, iw = t.W - 2;
        // one at a time, or as a list
        {
            var two = new[] { ("One at a Time", !r.List, "list:0"), ("List", r.List, "list:1") }; float all_ = two.Sum(k => Wide(k.Item1, 15, k.Item2) + 38); var b = t.Add(new Bx { X = x, Y = y, W = all_ + 2, H = h, Fill = Olr.Bar, Edge = Olr.ActionEdge, Round = 5 }); float bx = 0;
            foreach (var (name, on, act) in two) { float bw = Wide(name, 15, on) + 38; var k = b.Add(new Bx { X = bx, W = bw, H = h - 2, Fill = on ? Main : null, Round = 4, Do = on ? null : act, Lit = !on }); k.Add(new Bx { W = bw, H = h - 2, Text = name, Size = 15, Ink = on ? White : Soft, Bold = on, Align = 0 }); bx += bw; }
            x += all_ + 2 + 10;
        }
        void Drop(string key, string text, bool on)
        {
            float dw = 16 + Wide(text, 15) + 3 + 10 + 12 + 14; var b = t.Add(new Bx { X = x, Y = y, W = dw, H = h, Fill = on ? Olr.Picked : Olr.Bar, Edge = on ? Olr.MainEdge : Olr.ActionEdge, Round = 5, Do = "open:" + key, Lit = true }); T(b, 15, (h - 2) / 2 - 10.5f, dw - 46, text, 15, on ? White : Txt); Arrow(b, dw - 2 - 26, (h - 2) / 2, r.Open == key); at[key] = (Left + 1 + x, Top + 1 + y + h, dw); x += dw + 10;
        }
        Drop("pos", r.Pos == "" ? "All Positions" : ReportRule.Positions(all).Find(k => k.Key == r.Pos).Name ?? Posn.All.FirstOrDefault(s => s.Key == r.Pos)?.Pill ?? "Position", r.Pos != ""); Drop("focus", r.Focus == "" ? "All Focuses" : r.Focus == ReportRule.Other ? "No focus" : TrainingPlan.Fitted(r.Focus, 200, 15), r.Focus != "");
        float right = iw - 10; if (!r.List) Drop("order", ReportRule.Orders[r.Order], false); else { right = Tools(t, v, OfReports, r.Sort != "", right, y, Left, Top, 15, 16, false) - 12; string n = left.Count.ToString(Inv); float nw = Wide(n, 15, true) + 2; T(t, x + 8, 15.5f, nw, n, 15, White, true); T(t, x + 8 + nw + 4, 15.5f, 120, "to decide on", 15, Soft); x += 140; }
        var money = Funds(f, Roomy(w)); while (money.Count > 0 && right - money.Sum(m => m.Value == "" ? 0 : Math.Max(Wide(m.Value, 15, true), Wide(m.Label, 12.5f)) + 4 + 24) < x) money.RemoveAt(money.Count - 1); Funds(t, right, 8, money, 24);
    }

    // ---- nobody is left ------------------------------------------------------------------------------------------------------------------

    private static (string Title, string Why, (string Text, string Act)[] Do) Nobody(Recruiting f, RecruitView v, List<ReportRule.Item> all, bool reading)
    {
        var r = v.Find.Rep; if (reading) return (Wait(f, "Reading what your scouts have found\u2026"), "", Array.Empty<(string, string)>());
        if (all.Count > 0) { string of = r.Pos == "" ? "" : Posn.All.FirstOrDefault(s => s.Key == r.Pos)?.Pill ?? ""; string where = r.Focus is "" or ReportRule.Other ? "" : r.Focus; return ($"No reports left{(of != "" ? " for " + of : "")}{(where != "" ? " from " + where : "")}", $"{all.Count} {(all.Count == 1 ? "other waits" : "others wait")} for a decision.", new[] { ("All Reports", "all:"), ("Find Players", "go:Find") }); }
        return ("No reports left to decide on", "New ones show here as your scouts send them.", new[] { ("Find Players", "go:Find") });
    }
    private static void Say(Bx t, (string Title, string Why, (string Text, string Act)[] Do) say, float y, float h)
    {
        float iw = t.W - 2, at = y + Math.Max(16, h / 2 - 66); T(t, 20, at, iw - 40, say.Title, say.Do.Length == 0 ? 16 : 22, say.Do.Length == 0 ? Soft : White, say.Do.Length > 0, 0); at += 36; if (say.Why != "") { T(t, 20, at, iw - 40, say.Why, 15, Soft, false, 0); at += 36; }
        float all = say.Do.Sum(d => Wide(d.Text, 15) + 40) + (say.Do.Length - 1) * 10, x = (iw - all) / 2; for (int i = 0; i < say.Do.Length; i++) { float bw = Wide(say.Do[i].Text, 15) + 40; Button(t, x, at, bw, say.Do[i].Text, say.Do[i].Act, i == 0, h: 38, size: 15); x += bw + 10; }
    }
    private static void Done(Bx page, Recruiting f, RecruitView v, List<ReportRule.Item> all, float w, float y, float h, bool reading)
    {
        var t = Panel(page, "none", Left, y, w - Left * 2, h, null); Say(t, Nobody(f, v, all, reading), 0, h - 2); float foot = FootOf(v.Find.Rep.Marks); if (foot > 0) Decided(page, f, v, v.Find.Rep.Marks, Left, y + h - foot, 372, foot);
    }

    // ---- as a list ------------------------------------------------------------------------------------------------------------------------

    private static void Listed(Bx page, Recruiting f, RecruitView v, List<ReportRule.Item> all, List<ReportRule.Item> left, float w, float y, float h, bool reading)
    {
        var r = v.Find.Rep; float lw = w - Left * 2; var t = Panel(page, "list", Left, y, lw, h, null);
        var g = new Grid { Of = OfReports, Rows = left.Select(i => new Line(i.S, i.C)).ToList(), Marks = r.Marks, Name = "scout reports", Sort = r.Sort, Turn = r.Turn, Nobody = (ny, nh) => { if (left.Count == 0) Say(t, Nobody(f, v, all, reading), ny, nh); } };
        Table(page, t, f, v, g, w, Left, y, 0, h - 2 - FootH); Ground(t, FootH); Foot(page, f, v, r.Marks, Left, y, lw, h, ("Shortlist", Many.Short), ("Keep Watching", Many.Watch), ("Not Interested", Many.No), ("Open Report", Many.Open));
    }

    // ---- who is still to be decided on ------------------------------------------------------------------------------------------------------

    private static void Queue(Bx page, Recruiting f, RecruitView v, List<ReportRule.Item> left, float x, float y, float w, float h)
    {
        var r = v.Find.Rep; var t = Panel(page, "queue", x, y, w, h, null); const float cap = 42, rh = 58; float iw = w - 2, foot = FootOf(r.Marks); bool wide = w > 330;
        t.Add(new Bx { W = iw, H = cap, Fill = Olr.Bar, Round = Olr.InPanel }); t.Add(new Bx { Y = 12, W = iw, H = cap - 12, Fill = Olr.Bar }); t.Add(new Bx { Y = cap - 1, W = iw, H = 1, Fill = Olr.Rule }); Head2(t, 16, 9, "To Decide On"); T(t, iw - 16 - 60, 11, 60, left.Count.ToString(Inv), 15, Soft, false, 1);
        float lh = Math.Min(h - 2 - cap - foot - 4, left.Count * rh); var l = page.Add(new Bx { Key = "waiting", X = x + 1, Y = y + 1 + cap, W = iw, H = lh, Mends = true });
        l.Add(new Bx { W = iw, H = lh, Scrolls = true, Sig = "scout reports waiting", Rows = left.Count, RowH = rh, Holds = TrainingPeople.Said(left.Select(i => $"{i.P.Id}|{i.P.P.Name}|{i.C.Verdict}|{i.P.Grade}|{i.P.Age}|{i.N.At.Key}")), Row = k =>
        {
            var i = left[k]; var p = i.P; float rw = iw - Slim; var b = new Bx { Y = k * rh, W = rw, H = rh, Do = "sel:" + p.Id, Pick = "sel:" + p.Id, Lit = true }; b.Add(new Bx { X = 14, Y = 10, W = 38, H = 38, Face = p.P }); float nx = 64, gx = rw - 8 - 34, nw = gx - 10 - nx;
            string name = wide ? p.P.Name : Initial(p.P.Name); float z = 15.5f; while (z > 13 && Wide(name, z, true) * 0.96f > nw) z -= 0.5f; if (Wide(name, z, true) * 0.96f > nw) name = Initial(p.P.Name); T(b, nx, 8, nw, name, z, White, true);
            float pw = Wide(i.N.At.Pill, 12, true) * 0.75f + 15; Pos(b, nx, 40, i.N.At, pw); string say = wide ? Verdict(i.S, i.C, nw - pw - 8, 13.5f) : double.IsNaN(p.Age) ? "" : $"{p.Age:0} years"; T(b, nx + pw + 8, 30.5f, nw - pw - 8, say, 13.5f, wide ? VerdictInk(i.C) : Soft, wide); Graded(b, gx, 12, 34, p.Grade, 14);
            b.Add(new Bx { Y = rh - 1, W = rw, H = 1, Fill = Olr.Rule }); return b;
        } });
        if (foot > 0) Decided(page, f, v, r.Marks, x, y + h - foot, w, foot);
    }
    // "K. Diabaté"
    private static string Initial(string s) { int at = s.IndexOf(' '); return at > 1 && at < s.Length - 1 ? $"{s[0]}. {s.Substring(at + 1)}" : s; }
    // What was decided last, and the way back
    private static float FootOf(Ticked m) => (m.Last != null ? 62 : 0) + (m.Missed.Count > 0 ? 30 : 0);
    private static void Decided(Bx page, Recruiting f, RecruitView v, Ticked m, float x, float y, float w, float h)
    {
        var t = page.Add(new Bx { Key = "decided", X = x + 1, Y = y - 1, W = w - 2, H = h, Fill = Olr.Bar, Round = Olr.InPanel }); t.Add(new Bx { W = w - 2, H = 12, Fill = Olr.Bar }); t.Add(new Bx { W = w - 2, H = 1, Fill = Olr.Edge });
        // one before the last that FM didn't take: who, under it
        if (m.Missed.Count > 0) { float ny = h - 30; if (m.Last != null) t.Add(new Bx { X = 14, Y = ny, W = w - 30, H = 1, Fill = Olr.Rule }); string no = ReportRule.Missed(f, m); float nz = 13.5f; while (nz > 12 && Wide(no, nz) > w - 30) nz -= 0.5f; T(t, 14, ny + 15 - nz * 0.7f, w - 30, no, nz, Olr.Amber); }
        if (m.Last is not { } r) return; bool none = r.Ids.Count == 0; float bw = none ? 0 : 68, nw = w - 2 - 28 - bw - (none ? 0 : 10);
        float z = 15; while (z > 13 && Wide(r.Name, z, true) * 0.96f > nw) z -= 0.5f; T(t, 14, 10, nw, r.Name, z, White, true); string how = ReportRule.Fared(r); float hz = 13.5f; if (Wide(how, 13) > nw && r.Here.Count > 0) how = r.Here.Count < r.Ids.Count ? "Some only in Outlier" : "Only in Outlier"; while (hz > 12 && Wide(how, hz) > nw) hz -= 0.5f; string fits = TrainingPlan.Fitted(how, nw, hz); var said = T(t, 14, 32, nw, fits, hz, r.Failed ? Olr.Amber : Soft); if (fits != how) { said.TipTitle = r.Name; said.Tip = new() { ("", how) }; } if (!none) Button(t, w - 2 - 14 - bw, 13, bw, "Undo", "undo:", h: 36, size: 14);
    }

    // ---- one report -----------------------------------------------------------------------------------------------------------------------------

    private static void One(Bx page, Recruiting f, RecruitView v, ReportRule.Item i, List<ReportRule.Item> left, float x, float y, float w, float h)
    {
        var t = Panel(page, "report", x, y, w, h, null); bool wide = w > 1500; var (s, c, p) = (i.S, i.C, i.P); var o = s.Best; var rep = p.More.Rep; float iw = w - 2, face = wide ? 112 : 92, hero = face + 32; const float foot = 72;

        // on top: who it is, beside ours, and what the scouts say
        t.Add(new Bx { W = iw, H = hero, Fill = Olr.Bar, Round = Olr.InPanel }); t.Add(new Bx { Y = 12, W = iw, H = hero - 12, Fill = Olr.Bar }); t.Add(new Bx { Y = hero, W = iw, H = 1, Fill = Olr.Edge }); t.Add(new Bx { X = 22, Y = 16, W = face, H = face, Face = p.P });
        float mid = hero / 2, gd = wide ? 70 : 58, gx = iw - 22 - 72, nx = 22 + face + 22, size = wide ? 29 : 24; string verdict = c.Verdict, nation = wide && rep is { Nation: not "" } ? ", " + rep.Nation : "";
        float nameW = Math.Min(Wide(p.P.Name, size, true) + FaceIcon + 12, iw * (wide ? 0.36f : 0.34f)), lineW = Wide($"{p.Club.Name}, {p.Age:0} years old{nation}", 15) + 34, tw = Math.Min(Math.Max(Math.Max(nameW, lineW), 56 + 12 + Wide(verdict, 16, true) + 6), gx - 22 - nx - (wide ? 260 : 190));
        Name(t, nx, mid - 28, tw, p, size, f); Home(t, nx, mid + 3, tw, p, 15, nation); Pos(t, nx, mid + 32, i.N.At); T(t, nx + 68, mid + 20.5f, tw - 68, Verdict(s, c, tw - 68, 16), 16, VerdictInk(c), true);
        Graded(t, gx + (72 - gd) / 2, mid - (gd + 24) / 2, gd, p.Grade, wide ? 29 : 24); Stars(t, gx, mid + (gd + 24) / 2 - 8, p.Now, p.Could);
        Words(t, p, nx + tw + 30, gx - 26, mid, face, wide);

        // under it: against ours, what is good and what isn't with all attributes, and the deal
        float top = hero + 1, end = h - 2 - foot, room = end - top, c1 = wide ? 430 : Math.Clamp(306 + (w - 1153) * 0.3f, 306, 356), c3 = wide ? 360 : 262, x2 = c1, x3 = iw - c3; const float px = 20; t.Add(new Bx { X = x2, Y = top, W = 1, H = room, Fill = Olr.Rule }); t.Add(new Bx { X = x3, Y = top, W = 1, H = room, Fill = Olr.Rule });
        {
            float at = top + 9, cw = c1 - 2 * px; Head2(t, px, at, "Against Your Player"); at += 28; var (side, m) = Parts(cw); t.Add(new Bx { X = px + (side - 50) / 2, Y = at, W = 50, H = 50, Face = p.P }); t.Add(new Bx { X = px + side + m + (side - 50) / 2, Y = at, W = 50, H = 50, Face = o?.P ?? new Named() }); at += 52; Names(t, px, at, cw, 26, p, o); at += 27;
            var rows = Beside(f, s, c, true, !wide); float rh = (float)Math.Clamp(Math.Floor((end - 6 - at) / rows.Count), 22, 32); foreach (var r in rows) { Pair(t, px, at, cw, rh, r); at += rh; }
        }
        Middle(t, s, c, p, x2 + px, top + 9, x3 - x2 - 2 * px, end - 8, wide);
        {
            float at = top + 9, cw = c3 - 2 * px + 4; const float gap = 10; var d = p.More; float rh = (float)Math.Clamp(Math.Floor((end - 4 - at - 3 * 26 - 2 * gap) / 14), 22, 30), z = wide ? 15 : 14; string none = d.In ? "Not known" : "Reading\u2026"; void Row(string what, string value, uint ink = White) { Fact(t, x3 + px, at, cw, rh, what, value == "" ? none : value, value == "" ? Mute : ink, z); at += rh; }
            string Figure(double n) => double.IsNaN(n) ? "-" : n.ToString("0", Inv);
            Head2(t, x3 + px, at, "The Deal"); at += 26; Row("Value", Worth(p), Dear(p, f) ? Olr.BadText : White); Row("Wage", Pay(p, f, true)); Row("Contract to", p.Free ? "No club" : p.End.Year > 0 ? RecruitRule.MonthYear(p.End) : ""); Row("Would join", FindRule.Joining(d.Joins), JoinInk(d.Joins) is var j && j == Txt ? White : j); Row("Work permit", d.Permit == "" ? "" : d.Allowed < 0 ? "Unlikely" : d.Permit, d.Allowed < 0 ? Olr.BadText : White); at += gap;
            Head2(t, x3 + px, at, "This Season"); at += 26; Row("Appearances", rep == null ? "" : rep.Apps == "" ? "-" : rep.Apps); Row("Goals", rep == null ? "" : Figure(rep.Goals)); Row("Assists", rep == null ? "" : Figure(rep.Assists)); Row("Average rating", rep == null ? "" : rep.Av > 0 ? rep.Av.ToString("0.00", Inv) : "-"); Row("Data score", p.HasData ? p.Score.ToString(Inv) : RecruitRule.ScoreCell(p).Text, p.HasData ? Scale.Band(p.Score) : Mute); at += gap;
            Head2(t, x3 + px, at, "The Report"); at += 26; Row("Scout", rep == null ? "" : rep.Scout == "" ? "-" : rep.Scout); Row("Found by", FoundIn(p)); Row("Last report", RecruitRule.Ago(p.Days)); Row("Known", double.IsNaN(c.Known) ? "" : $"{c.Known:0}%");
        }

        // the decision, always at the same place
        t.Add(new Bx { Y = end, W = iw, H = foot, Fill = Olr.Bar, Round = Olr.InPanel }); t.Add(new Bx { Y = end, W = iw, H = foot - 12, Fill = Olr.Bar }); t.Add(new Bx { Y = end, W = iw, H = 1, Fill = Olr.Edge });
        const float bh = 48; float by = (foot - bh) / 2, bz = wide ? 17 : 15.5f, pad = wide ? 30 : 16, bx = 20; float W_(string q, float k) => (float)Math.Round(Wide(q, bz) + 2 * k); int n = left.FindIndex(k => k.P.Id == p.Id);
        // the way through them in a tile of its own: how many there are changes, FM's buttons don't
        float later = W_(wide ? "Decide Later" : "Later", wide ? 22 : 12), before = W_("Previous", wide ? 22 : 12); string of = $" of {left.Count}", now = (n + 1).ToString(Inv); float ow = wide ? Wide(now, 15, true) + Wide(of, 15) + 12 : 0, sw = later + 10 + before + 10 + ow + 20; var go = page.Add(new Bx { Key = "through", X = x + 1 + iw - sw, Y = y + 1 + end + 1, W = sw - 1, H = foot - 2 }); float gz = 0;
        if (wide) { float a = Wide(now, 15, true) + 3; T(go, 0, foot / 2 - 11, a, now, 15, White, true); T(go, a + 2, foot / 2 - 11, ow - a - 2, of.Trim(), 15, Soft); gz = ow + 10; }
        void Step(string q, float bw, string act, bool can) { if (can) Button(go, gz, by - 1, bw, q, act, h: bh, size: bz); else Off(go, gz, by - 1, bw, bh, q, bz); gz += bw + 10; } Step("Previous", before, "step:-1", n > 0); Step(wide ? "Decide Later" : "Later", later, "step:1", n < left.Count - 1);
        var b = page.Add(new Bx { Key = "deeds", X = x + 1, Y = y + 1 + end + 1, W = iw - sw, H = foot - 2 }); void Put(string q, Action<float, float> put, float k, float more = 0) { float bw = W_(q, k) + more; put(bx, bw); bx += bw + 10; } var me = new[] { p.Id };
        Put("Shortlist", (a, bw) => Short(b, a, by - 1, bw, bh, v, v.Find.Rep.Open, p.Id, true, bz), wide ? 26 : 14, ArrowW); Put("Keep Watching", (a, bw) => Ruled(b, a, by - 1, bw, bh, "Keep Watching", v, ReportRule.ToDo(f, Fate.Watch, me), p.Id, false, bz), pad); Put("Not Interested", (a, bw) => Button(b, a, by - 1, bw, "Not Interested", "rule:n:" + p.Id, h: bh, size: bz), pad);
        if (p.Tag == null) return; b.Add(new Bx { X = bx + (wide ? 8 : 2), Y = foot / 2 - 18, W = 1, H = 34, Fill = Olr.Edge }); bx += wide ? 27 : 15; Put("Make Offer", (a, bw) => RecruitDraw.Fm(b, a, by - 1, bw, Do.Offer, p.Tag, "Make Offer", false, bh, size: bz), wide ? 30 : 14);
    }

    // The scouts' own sentence, from whom and how long ago, with a line at its left
    private static void Words(Bx t, Prospect p, float x, float right, float mid, float high, bool wide)
    {
        var rep = p.More.Rep; string says = rep is { Says: not "" } ? rep.Says : p.More.Pros.FirstOrDefault(s => s != "") ?? "", who = rep is { Scout: not "" } ? rep.Scout : "Your scouts", ago = RecruitRule.Ago(p.Days); who = ago == "" ? who : $"{who}, {char.ToLowerInvariant(ago[0]) + ago.Substring(1)}";
        float w = Math.Min(wide ? 560 : 330, right - x) - 21, size = wide ? 17 : 15.5f; if (w < 120) return; int most = wide ? 3 : 3, n = 0; if (says != "") { while ((n = Lines(says, w, size)) > most && size > 13.5f) { size -= 0.5f; if (size < 15) most = 4; } }
        string whole = says; while (n > most && says.Contains(' ')) { says = says.Substring(0, says.TrimEnd('\u2026').LastIndexOf(' ')).TrimEnd(',', '.', ';') + "\u2026"; n = Lines(says, w, size); }
        float lh = (float)Math.Ceiling(size * 1.46f), h = n * lh + 22 + 4, y = mid - h / 2; var b = t.Add(new Bx { X = right - w - 21, Y = y, W = w + 21, H = h }); b.Add(new Bx { W = 3, H = h, Fill = Olr.Accent }); if (n > 0) b.Add(new Bx { X = 21, Y = 2, W = w, H = n * lh + 1, Text = says, Size = size, Ink = White, Wrap = true }); T(b, 21, 2 + n * lh + 1, w, who, 14, Soft); if (whole != says) { b.TipTitle = p.P.Name; b.Tip = new() { ("", whole) }; }
    }

    // What is good and what there is to consider, side by side; under them every attribute, those the role needs on a ground of their own
    private static void Middle(Bx t, FindRule.Seek s, FindRule.Case c, Prospect p, float x, float y, float w, float end, bool wide)
    {
        bool keeper = s.N.At.Mask == 1; var groups = new[] { (keeper ? "Goalkeeping" : "Technical", PlayerCols.Names(keeper ? "Goalkeeping" : "Technical")), ("Mental", PlayerCols.Names("Mental")), ("Physical", PlayerCols.Names("Physical")) }; int most = groups.Max(g => g.Item2.Length);
        float gap = wide ? 22 : 8, rh = wide ? 23 : 21, aw = (w - 2 * gap) / 3, high = 8 + 22 + most * rh; while (rh > 19 && end - y - high < 120) { rh--; high = 8 + 22 + most * rh; } float ay = end - high, half = (w - 20) / 2, size = 15;
        void Say(float bx, string head, uint ink, List<(char Sign, string Words)> l, int n, string none)
        {
            Head2(t, bx, y, head); t.Kids[^1].Ink = ink; float at = y + 28; int k = 0; foreach (var (sign, q) in l) { float rn = Needs(q, half, size); if (k == n || at + rn > ay - 2) break; at += Reason(t, bx, at, half, sign, q, size); k++; } if (k == 0) T(t, bx, at, half, none, 14.5f, Soft);
        }
        Say(x, "Good", Olr.GoodText, c.For.Select(q => ('+', q)).ToList(), wide ? 5 : 4, c.Read ? "Nothing stands out" : "Reading\u2026"); Say(x + half + 20, "To Consider", Olr.BadText, Doubts(c, wide ? 5 : 4), wide ? 5 : 4, c.Read ? "Nothing found" : "Reading\u2026");
        t.Add(new Bx { X = x, Y = ay, W = w, H = 1, Fill = Olr.Rule }); float gx = x; var keys = s.Keys.Take(KeysShown).ToHashSet();
        foreach (var (title, names) in groups)
        {
            T(t, gx + 8, ay + 8, aw - 8, title, 13.5f, Soft); float at = ay + 30;
            foreach (string k in names)
            {
                bool key = keys.Contains(k); var b = t.Add(new Bx { X = gx, Y = at, W = aw, H = rh - 1, Fill = key ? Olr.Picked : null, Round = 3 }); if (key) b.Add(new Bx { Y = 1, W = 3, H = rh - 3, Fill = Olr.Accent }); var a = p.More.At.TryGetValue(k, out var r) ? PlayerCols.Attribute(r.Lo, r.Hi) : null; string say = a is { Any: true } ? a.Text : "-"; float vw = Wide(say, 14, true) + 3, nw = aw - 16 - vw - 2, z = 14; while (z > 11.5f && Wide(k, z) > nw) z -= 0.5f;
                T(b, 8, (rh - 1) / 2 - z * 0.7f, nw, k, z, key ? White : Olr.Second); T(b, aw - 8 - vw, (rh - 1) / 2 - 9.8f, vw, say, 14, a is { Any: true } ? a.Ink ?? White : Mute, a is { Any: true }, 1); at += rh;
            }
            gx += aw + gap;
        }
    }
}
