using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.RecruitDraw;
using static Outlier.Sheet;

namespace Outlier;

// The table every list of players on Find Players and Scout Reports is (the owner 1 Jan 2027, on 0.58.1: "Can you make these lists such as found in the
// player database; more columns need to be able to be displayed, and also custom ones as in other outlier screens", 2 Jan 00:12 "Build it as drawn"):
// a tick before each player, our own on top with the same columns, headings that sort and can be dragged, and below it what can be done with those who
// are ticked. The columns are the player's own (ColumnMenu). Who is in a list: FindPlan.Chosen, ReportRule.
internal static partial class FindPlan
{
    internal const float RowH = 44, FootH = 60; private const float HeadsH = 38, TickW = 30, RowPad = 10, ColGap = 12, Slim = 8, Tick_ = 20;
    private const uint OwnFill = 0x2A2A1E, OwnEdge = 0x7A6A22;

    // ---- the columns ----------------------------------------------------------------------------------------------------------------------

    private static ListCol C(string key, string name, string head, float want, float least, sbyte align, string group, float grows = 0, bool low = false, string tells = "", float most = 0, int goes = 0) =>
        new() { Key = key, Name = name, Head = head, Group = group, Want = want, Least = least, Align = align, Grows = grows, Low = low, Tells = tells, Most = most, Goes = goes };
    private static readonly ListCol[] Pool = new[]
    {
        C("name", "Player", "", 240, 206, -1, PlayerCols.Player, 1, most: 330), C("age", "Age", "", 40, 36, 1, PlayerCols.Player, low: true), C("position", "Position", "", 66, 62, 1, PlayerCols.Player), C("club", "Club", "", 148, 120, -1, PlayerCols.Player, 0.4f, most: 230),
        C("found", "Found by", "", 158, 120, -1, PlayerCols.Player, 0.4f, tells: "The focus or the scouts that found the player, your shortlist, or the league", most: 210), C("report", "Last report", "", 108, 92, 1, PlayerCols.Player, low: true, tells: "How long ago your scouts last reported"),
        new() { Key = "scout", Name = "Scout", Group = PlayerCols.Player, Want = 138, Least = 108, As = ColAs.Text, Path = "PlayerReportForContextTeam.ScoutedReportBasicInfo.ReportProvider.Name", Tells = "Who wrote the last report" },
        C("side", "Beside yours", "", 198, 168, -1, PlayerCols.Ability, 0.5f, tells: "Beside the one of yours who plays there", most: 260), C("scouts", "Scouts\u2019 grade", "Grade", 56, 50, 1, PlayerCols.Ability), C("ability", "Ability now and in time", "Ability", 98, 84, 1, PlayerCols.Ability, tells: "What your scouts and coaches say, and in outline what the player may become"),
        C("role", "Role average", "Role", 54, 46, 1, PlayerCols.Ability, tells: "The attributes the role needs, as an average out of 20"), C("score", "Data score", "", 82, 78, 1, PlayerCols.Ability, tells: "Outlier's score out of 100, in the player's own league, from 300 minutes on"), C("known", "Known", "", 62, 56, 1, PlayerCols.Ability, tells: "How much your scouts know of the player"),
        C("value", "Transfer value", "Value", 124, 108, 1, PlayerCols.Contract), C("wage", "Wage", "", 70, 58, 1, PlayerCols.Contract), C("ends", "Contract ends, year", "Ends", 50, 44, 1, PlayerCols.Contract, low: true), C("joins", "Would join", "", 146, 134, 1, PlayerCols.Contract, tells: "How much the player would like to join you"),
    }.Concat(RecruitCols.Own).Concat(PlayerCols.Right).ToArray();
    private static readonly string[] FindStd = { "name", "age", "club", "side", "scouts", "ability", "role", "score", "value", "wage", "joins" }, UnseenStd = { "name", "age", "club", "found", "apps", "average", "score", "value", "wage", "ends", "joins" },
        ReportStd = { "name", "position", "age", "club", "side", "scouts", "ability", "role", "score", "value", "wage", "ends", "joins", "found", "report" };
    // the three lists; each keeps the columns chosen for it
    internal static readonly ColList OfFind = new("find-players", FindStd, Pool), OfUnseen = new("find-unseen", UnseenStd, Pool), OfReports = new("scout-reports", ReportStd, Pool);
    internal static readonly ColList[] Lists = { OfFind, OfUnseen, OfReports };
    internal static ColList ListOf(FindView q) => q.Show == 3 ? OfUnseen : OfFind;
    internal static bool Hidden(RecruitView v) => v.Cols.Alone(OfFind);       // who was pressed isn't shown beside the list

    // What the lists come with: more on a 21:9 screen, and where nothing stands beside them
    private static void Comes(RecruitView v, float w)
    {
        bool wide = Roomy(w), hide = Hidden(v);
        v.Cols.Comes(OfFind, (wide ? hide ? "name,age,club,side,scouts,ability,role,score,average,value,wage,ends,joins,found,report" : "name,age,club,side,scouts,ability,role,score,value,wage,joins" : hide ? "name,age,club,side,scouts,ability,role,value,wage,joins" : "name,age,side,scouts,ability,role,value").Split(',').ToList());
        v.Cols.Comes(OfUnseen, (wide ? hide ? "name,age,club,found,apps,goals,assists,average,score,value,wage,ends,joins" : "name,age,club,found,apps,average,score,value,wage,ends,joins" : hide ? "name,age,club,apps,average,score,value,wage,joins" : "name,age,club,apps,score,value,wage").Split(',').ToList());
        v.Cols.Comes(OfReports, (wide ? ReportStd : new[] { "name", "position", "age", "club", "side", "scouts", "ability", "role", "value", "wage", "joins" }).ToList());
    }
    // The set that goes by the role which is looked for (ColumnSets): its seven attributes, each a column
    private static void RoleSet(FindRule.Seek s)
    {
        ColumnSets.Before[OfFind.Id] = ("What the role needs", new[] { "name", "age", "side" }.Concat(s.Keys.Take(KeysShown).Select(KeyOf)).Concat(new[] { "role", "club", "ability", "value", "joins", "wage" }).ToList());
        ColumnSets.Before[OfReports.Id] = ("What the role needs", new() { "name", "position", "age", "side", "role", "scouts", "ability", "score", "club" });
    }
    private static string KeyOf(string attribute) => "a:" + attribute.Replace(" ", "").ToLowerInvariant();

    // How wide the columns can be together in a table of a width
    private static float Room(float w) => w - RowPad - TickW - RowPad - Slim;
    private static float TableW(RecruitView v, ColList l, float w) => w - Left * 2 - 2 - (l == OfReports || Hidden(v) ? 0 : CaseW(w) + Gap);
    private static List<ColAt> Placed(RecruitView v, ColList l, float w) => ColumnRule.Fit(v.Cols.Shown(l), Room(TableW(v, l, w)), ColGap, !v.Cols.Own(l));
    private const float ColsX = RowPad + TickW;
    internal static string ColumnAt(RecruitView v, ColList l, float w, float x) => ColumnRule.At(Placed(v, l, w), x - Left - 1 - ColsX);

    // ---- above a table: back to how it comes, its columns, and who is beside it ------------------------------------------------------------

    // They end at right; returns where the room before them ends. sorted: the list stands by one of its columns
    private static float Tools(Bx t, RecruitView v, ColList l, bool sorted, float right, float y, float px, float py, float size, float pad, bool hides)
    {
        const float h = 36; float x = right; float W(string s) => Wide(s, size) + 2 * pad;
        if (hides) { string s = Hidden(v) ? "Show Details" : "Hide Details"; float w = W(s); x -= w; Button(t, x, y, w, s, "hide:", h: h, size: size); x -= 8; }
        float cw = W("Columns"); x -= cw; var c = Button(t, x, y, cw, "Columns", $"cols:button:{px + 1 + x + cw - ColumnMenu.W:0}:{py + y + h + 2:0}", v.Pick.Open, h: h, size: size); c.TipTitle = "Columns"; c.Tip = new() { ("", "Add, remove or move them, or take a ready-made set. A right click on the list does the same") };
        float rw = W("Reset"); x -= 8 + rw; if (v.Cols.Own(l) || sorted) { var r = Button(t, x, y, rw, "Reset", "cols:reset", h: h, size: size); r.TipTitle = "Reset"; r.Tip = new() { ("", "Back to the columns and the order the list comes with") }; } else Off(t, x, y, rw, h, "Reset", size); return x - 8;
    }
    // A press that begins with "cols:", on whichever of the two pages is open. True: something is another now; list: whose choice is to be kept
    internal static bool Pressed(RecruitView v, string of, float w, out ColList list)
    {
        var q = v.Find; var r = q.Rep; var l = list = q.Front ? OfReports : ListOf(q);
        if (of == "reset")
        {
            bool own = v.Cols.Own(l), alone = v.Cols.Alone(l), sorted = (q.Front ? r.Sort : q.Sort) != ""; if (!own && !sorted) return false;
            if (own) { ColumnMenu.Press(of, v.Cols, l, v.Pick); if (alone) v.Cols.Side(l); } if (q.Front) (r.Sort, r.Turn) = ("", false); else (q.Sort, q.Turn) = ("", false); return true;
        }
        if (!ColumnMenu.Press(of, v.Cols, l, v.Pick, x => ColumnAt(v, l, w, x))) return false; q.Open = r.Open = ""; return true;
    }

    // ---- a table --------------------------------------------------------------------------------------------------------------------------

    // One player of a list, looked at for a place
    internal readonly record struct Line(FindRule.Seek S, FindRule.Case C) { public Prospect P => C.P; public Need N => S.N; }
    private sealed class Grid
    {
        public ColList Of; public List<Line> Rows; public Line? Own; public Ticked Marks; public string Name = "", Press = "sel:", Sort = ""; public bool Turn;      // Name: the list's own, the same at each visit, so that it stands where it stood
        public Action<float, float> Nobody;                        // what the room says where there is nobody: from where, how high
    }
    // The headings and the rows in a panel (t, at px and py of the page), from y on, h high
    private static void Table(Bx page, Bx t, Recruiting f, RecruitView v, Grid g, float w, float px, float py, float y, float h)
    {
        float iw = t.W - 2; var cols = Placed(v, g.Of, w); var name = cols.Find(c => c.C.Key == "name"); g.Marks.On.RemoveAll(id => !g.Marks.Seen.Contains(id)); bool all = g.Rows.Count > 0 && g.Marks.On.Count == g.Rows.Count;
        // a right click for the columns: on the headings, and on the rows but for the name, where FM's own menu on a player opens
        bool Row_(float x) => x > 0 && x < iw && (x < ColsX + name.X || x > ColsX + name.X + name.W); t.Alt = "cols:open"; float top = y, end = y + h; t.AltAt = (x, at) => at >= top && at < top + HeadsH && x > 0 && x < iw || at >= top + HeadsH && at < end && Row_(x);
        var every = t.Add(new Bx { X = 0, Y = y, W = ColsX - 2, H = HeadsH - 1, Do = g.Rows.Count > 0 ? "tickall" : null, Hand = g.Rows.Count > 0 }); Box_(every, RowPad, (HeadsH - 1) / 2, all);
        foreach (var c in cols) ColumnMenu.Heading(t, c, ColsX + c.X, y + 5, c.C.Key, g.Sort, 13, c.C.Key == g.Of.First, 28, g.Turn); t.Add(new Bx { Y = y + HeadsH - 1, W = iw, H = 1, Fill = Olr.Edge }); y += HeadsH; h -= HeadsH;
        if (g.Own is { } own) { var b = t.Add(new Bx { Y = y, W = iw, H = RowH, Fill = OwnFill }); b.Add(new Bx { Y = RowH - 2, W = iw, H = 2, Fill = OwnEdge }); Cells(b, f, v, own, g.Of, cols, RowH / 2 - 1); y += RowH; h -= RowH; }
        if (g.Rows.Count == 0) { g.Nobody?.Invoke(y, h); return; }
        // the rows: made only near what is in view, and those that stay as they are aren't made again
        float lh = Math.Min((float)Math.Floor(h / RowH), g.Rows.Count) * RowH; var l = page.Add(new Bx { Key = "rows", X = px + 1, Y = py + 1 + y, W = iw, H = lh, Mends = true, Alt = "cols:open", AltAt = (x, _) => Row_(x) });
        var says = g.Rows.Select(r => $"{r.P.Id}|{g.Marks.On.Contains(r.P.Id)}|{Said(f, v, r, cols)}").ToList();
        l.Add(new Bx { W = iw, H = lh, Scrolls = true, Whole = true, Sig = g.Name, Rows = g.Rows.Count, RowH = RowH, Holds = TrainingPeople.Said(says), Row = i => Row(f, v, g, g.Rows[i], cols, i * RowH, iw - Slim) });
        if (g.Rows.Count < 5) g.Nobody?.Invoke(y + lh, h - lh);
    }
    private static Bx Row(Recruiting f, RecruitView v, Grid g, Line l, List<ColAt> cols, float y, float w)
    {
        const float m = RowH / 2 - 0.5f; var p = l.P; bool on = g.Marks.On.Contains(p.Id); var r = new Bx { Y = y, W = w, H = RowH, Do = g.Press + p.Id, Pick = "sel:" + p.Id, Lit = true, Fill = on ? Olr.Picked : null, FillA = on ? 0.7f : 1 };
        Hair(r, 0, RowH - 1, w); var t = r.Add(new Bx { W = ColsX - 2, H = RowH - 1, Do = "tick:" + p.Id, Hand = true }); Box_(t, RowPad, m, on); Cells(r, f, v, l, g.Of, cols, m); return r;
    }
    private static void Box_(Bx b, float x, float m, bool on)
    {
        var q = b.Add(new Bx { X = x, Y = m - Tick_ / 2, W = Tick_, H = Tick_, Fill = on ? Main : Olr.Well, Edge = on ? 0xB8D0EAu : Olr.ActionEdge, Round = 4 });
        if (on) q.Add(new Bx { W = Tick_ - 2, H = Tick_ - 2, Sig = "tick", Draw = d => d.Path(new[] { 4f, 9.2f, 7.6f, 12.8f, 14, 5.2f }, White, 1, 2.1f) });
    }

    // ---- a cell ---------------------------------------------------------------------------------------------------------------------------

    private static Posn.Spot At(Line l, ColList of) => of == OfReports ? l.N.At : Posn.Of(l.P.Mask) ?? l.N.At;
    // What stands under a column, as the list is put in order by it, and to know when a row is another
    private static ColVal Of(Recruiting f, RecruitView v, Line l, ListCol c)
    {
        static ColVal N_(double x, string t) => double.IsNaN(x) ? new() : new() { Num = x, Text = t }; var p = l.P;
        switch (c.Key)
        {
            case "side": return p.Ours ? new() : N_(l.C.Level < 0 ? double.NaN : l.C.Level * 1000 + l.C.Total, l.C.Verdict); case "role": return N_(l.C.Role, l.C.Role.ToString("0.0", Inv)); case "known": return p.Ours || double.IsNaN(l.C.Known) ? new() : N_(l.C.Known, $"{l.C.Known:0}%");
            case "joins": return p.More.Joins is { } j ? N_(j, FindRule.Joining(j)) : new(); case "found": return new() { Text = p.Ours ? "" : FoundIn(p) }; case "value": return N_(p.Free ? 0 : p.Value, Worth(p)); case "position": return new() { Text = l.N.At.Pill + p.Mask };
            case "scouts": case "report": if (p.Ours) return new(); break;
        }
        // an attribute the role needs has been asked about already (FindRead)
        if (c.As == ColAs.Attribute && p.More.At.TryGetValue(c.Name, out var a)) return PlayerCols.Attribute(a.Lo, a.Hi);
        return RecruitCols.Of(f, v, l.N, p, c);
    }
    // Who found the player, in a few words
    internal static string FoundIn(Prospect p) => ReportRule.Focus(p) is { Length: > 0 } s ? s : (p.By & (By.Scouts | By.Focus)) != 0 ? "Your scouts" : p.Listed || (p.By & By.Shortlist) != 0 ? "Your shortlist" : (p.By & By.Data) != 0 ? p.League != "" ? p.League : "Your leagues" : "";
    private static string Said(Recruiting f, RecruitView v, Line l, List<ColAt> cols)
    {
        var p = l.P; return string.Join("|", p.P.Name, p.Club.Name, p.Free, p.Now.Key, p.Could.Key, l.C.Verdict, Dear(p, f), p.Scouted && p.Grade == "") + "|" + string.Join("|", cols.Select(q => q.C.Key + Of(f, v, l, q.C)?.Key + (RecruitCols.Asked(q.C) && v.Known?.Invoke(p.Id, q.C.Key) == true ? "." : "")));
    }
    private static uint VerdictInk(FindRule.Case c) => c.Level == 2 ? Olr.GoodText : c.Level == 1 ? White : Mute;
    // How the player stands beside ours, whose name is made shorter where there is no room for it
    private static string Verdict(FindRule.Seek s, FindRule.Case c, float w, float size) => s.Best == null || Wide(c.Verdict, size, true) <= w ? c.Verdict : c.Verdict.Replace(s.Best.Last, Last(s.Best, 0, size));
    private static string Last(Prospect p, float w, float size) => Wide(p.Last, size, true) <= w ? p.Last : p.Last.Split(' ', '-').Last();

    private static void Cells(Bx r, Recruiting f, RecruitView v, Line l, ColList of, List<ColAt> cols, float m)
    {
        var p = l.P; var c = l.C;
        foreach (var q in cols)
        {
            float x = q.X + ColsX, w = q.W; const float size = 14;
            void Say(string s, uint ink, bool bold = false, sbyte? align = null) { float z = size; while (z > 11 && Wide(s, z, bold) > w) z--; string t = z <= 11 ? TrainingPlan.Fitted(s, w, z) : s; var b = T(r, x, (float)Math.Round(m - z * 0.7f), w, t, z, ink, bold, align ?? q.C.Stands); if (t != s) { b.TipTitle = q.C.Name; b.Tip = new() { ("", s) }; } }
            void Blank(string s = "-") => T(r, x, m - 9.5f, w, s, 13, Mute, false, q.C.Stands);
            switch (q.C.Key)
            {
                case "name": r.Add(new Bx { X = x, Y = m - 17, W = 34, H = 34, Face = p.P }); Title(r, x + 44, m, w - 44, p, f, of == OfReports && !p.Ours); break;
                case "position": Pos(r, x + (w - 56) / 2, m, At(l, of)); break;
                case "age": if (double.IsNaN(p.Age)) Blank(); else Say(N(p.Age), Txt); break;
                case "club": if (!p.Ours) ClubOf(r, x, m, w, p); else if (!cols.Exists(k => k.C.Key == "side")) Say(l.N.Open ? "Your best here" : "Your player", Olr.Gold, true); break;
                case "side": if (p.Ours) Say(l.N.Open ? "Your best here" : "Your player", Olr.Gold, true); else if (c.Level < 0) Say("Not scouted yet", Mute); else Say(Verdict(l.S, c, w, size), VerdictInk(c), true); break;
                case "scouts": if (!p.Ours) { if (p.Grade == "") Blank(); else Graded(r, x + (w - 31) / 2, m - 15.5f, 31, p.Grade, 13); } break;
                case "ability": if (p.Now.Known) Stars(r, x + Math.Max(0, (w - 72) / 2), m, p.Now, p.Could); else Blank(p.Ours ? "-" : "Not scouted"); break;
                case "role": if (double.IsNaN(c.Role)) Blank(); else Say(c.Role.ToString("0.0", Inv), RoleInk(c.Role), true); break;
                case "score": Score(r, x, m, w, p, 0); break;
                case "known": if (p.Ours) break; if (double.IsNaN(c.Known)) Blank(); else Say($"{c.Known:0}%", Txt); break;
                case "found": Say(p.Ours ? "" : FoundIn(p), Olr.Second); break;
                case "report": if (!p.Ours) { if (p.Days < 0) Blank(); else Say(RecruitRule.Ago(p.Days), Olr.Second); } break;
                case "value": if (Worth(p) == "") Blank(); else Say(Worth(p), Dear(p, f) ? Olr.BadText : Txt); break;
                case "wage": if (Pay(p, f) == "") Blank(); else Say(Pay(p, f), Txt); break;
                case "ends": if (p.End.Year <= 0) Blank(); else Say(p.End.Year.ToString(Inv), Txt); break;
                case "joins": { if (p.Ours) break; string j = FindRule.Joining(p.More.Joins); if (j == "") Blank(); else Say(j, JoinInk(p.More.Joins)); break; }
                default: if (q.C.As == ColAs.Page) RecruitCols.Cells(r, f, v, l.N, p, new List<ColAt> { new(q.C, x, w) }, m); else PlayerCols.Cell(r, q.C, x, m, w, Of(f, v, l, q.C), !RecruitCols.Asked(q.C) || v.Known?.Invoke(p.Id, q.C.Key) == true, size); break;
            }
        }
    }
    // The name with its icon. On Scout Reports a press on the row opens the report and leaves the list; one on the name opens the player's page, so there the name is a place of its own, no
    // wider than it is: back from that page the list is still a list (run of 0.59.0: it had become One at a Time)
    private static void Title(Bx r, float x, float m, float w, Prospect p, Recruiting f, bool own)
    {
        if (!own) { Name(r, x, m, w, p, 16, f); return; } var b = r.Add(new Bx { X = x, Y = 0, W = Math.Min(w, FaceIcon + 5 + Full(p.P.Name, 16, true) + 8), H = RowH - 1, Do = "sel:" + p.Id }); Name(b, 0, m, b.W, p, 16, f);
    }
    private static uint JoinInk(int? joins) => joins is 0 ? Olr.Gold : joins < 0 ? Olr.BadText : Txt;
    // The scouts' grade in its ring
    private static void Graded(Bx b, float x, float y, float d, string g, float size)
    {
        uint c = g == "" ? Mute : TransferPlan.GradeAt(g) is var n && n >= 10 ? Olr.GoodText : n >= 7 ? 0xE8CF2Eu : Olr.Amber; var q = b.Add(new Bx { X = x, Y = y, W = d, H = d, Sig = $"grade {c}", Draw = p => p.Ring(d / 2, d / 2, d / 2 - 1, c, 1, 2) }); q.Add(new Bx { W = d, H = d, Text = g == "" ? "-" : g, Size = size, Ink = c, Bold = true, Align = 0 });
    }

    // ---- below it: what can be done with those who are ticked ------------------------------------------------------------------------------

    // Ground and line, in the panel; what is on it is a tile of its own, so that FM's buttons stay while the list changes
    private static void Ground(Bx t, float h) { float iw = t.W - 2, y = t.H - 2 - h; t.Add(new Bx { Y = y, W = iw, H = h, Fill = Olr.Bar, Round = Olr.InPanel }); t.Add(new Bx { Y = y, W = iw, H = h - 12, Fill = Olr.Bar }); t.Add(new Bx { Y = y, W = iw, H = 1, Fill = Olr.Edge }); }

    private enum Many { Short, Watch, No, Compare }
    private static void Foot(Bx page, Recruiting f, RecruitView v, Ticked m, float px, float py, float w, float h, params (string Text, Many Does)[] buttons)
    {
        var t = page.Add(new Bx { Key = "foot", X = px + 1, Y = py + h - 1 - FootH, W = w - 2, H = FootH }); const float bh = 36, by = (FootH - bh) / 2f; int k = m.On.Count; string n = $"{k} ticked"; float x = 14, size = 14, pad = w < 1000 ? 12 : 16;
        // the words at the left have a room of their own, whatever they say: the buttons never move under the mouse (run of 0.59.0: with a tick they went 84 to the left, and a press meant for one got another)
        float all = buttons.Sum(b => Wide(b.Text, size) + 2 * pad + 10), right = w - 2 - 14; bool undo = k == 0 && m.Last is { Ids.Count: > 0 }; string end = k > 0 ? "Clear Ticks" : undo ? "Undo" : ""; float ew = end == "" ? 0 : Wide(end, size) + 2 * pad, nw = Math.Clamp(right - Wide("Clear Ticks", size) - 2 * pad - 14 - all - x, 0, 264);
        bool no = k == 0 && (m.Missed.Count > 0 || m.Last is { Ids.Count: 0 }); var says = new List<string>(); if (k > 0 || m.Last == null && m.Missed.Count == 0) { says.Add(n); says.Add(k.ToString(Inv)); } else if (m.Missed.Count > 0) { says.Add(ReportRule.Missed(f, m)); says.Add(ReportRule.Missed(f, m, true)); says.Add(m.Still ? "FM has it still" : "FM didn\u2019t take it"); } else { string how = ReportRule.Fared(m.Last); if (!no) says.Add($"{m.Last.Name}: {char.ToLowerInvariant(how[0]) + how.Substring(1)}"); says.Add(how); if (m.Last.Here.Count > 0) says.Add("Only in Outlier"); else if (!no) says.Add(ReportRule.Said(m.Last.Fate)); }
        string said = says.Find(q => Wide(q, 15, k > 0) <= nw) ?? ""; if (said != "") { var b = T(t, x, FootH / 2 - 11, nw, said, 15, no || m.Still && k == 0 ? Olr.Amber : k > 0 || m.Last != null ? White : Soft, k > 0); if (said != says[0]) { b.TipTitle = said; b.Tip = new() { ("", says[0]) }; } } x += nw + 10;
        foreach (var (text, does) in buttons)
        {
            float bw = Wide(text, size) + 2 * pad; bool first = text == buttons[0].Text; var who = does is Many.Short or Many.Watch ? ReportRule.ToDo(f, does == Many.Short ? Fate.Short : Fate.Watch, m.On) : null;
            if (k == 0 || does == Many.Compare && k > FindRule.MostWith) { var o = Off(t, x, by, bw, bh, text, size); if (k > 0) { o.TipTitle = "Compare"; o.Tip = new() { ("", "Three players at the most") }; } }
            else if (does == Many.Compare) Button(t, x, by, bw, text, "cmp:", h: bh, size: size); else if (does == Many.No) Button(t, x, by, bw, text, "rule:n:*", h: bh, size: size);
            else Ruled(t, x, by, bw, bh, text, does == Many.Short ? Fate.Short : Fate.Watch, v, who, "*", first, size); x += bw + 10;
        }
        if (k > 0) Button(t, right - ew, by, ew, end, "untick", h: bh, size: size); else if (undo) Button(t, right - ew, by, ew, end, "undo:", h: bh, size: size);
    }
    private static Bx Off(Bx t, float x, float y, float w, float h, string text, float size) { var b = t.Add(new Bx { X = x, Y = y, W = w, H = h, Edge = Olr.Edge, Round = 4 }); b.Add(new Bx { W = w - 2, H = h - 2, Text = text, Size = size, Ink = Mute, Align = 0 }); return b; }

    // ---- the buttons of a decision -----------------------------------------------------------------------------------------------------------

    // FM's own of one player, or of several as one thing FM's button takes
    private static object On(RecruitView v, List<Prospect> who) => who.Count == 1 ? who[0].Tag : who.Count == 0 ? null : v.Many?.Invoke(who) ?? who[0].Tag;
    // A scout is FM's own button, which may have something to ask first (who goes, for how long), and the page's part comes once FM has it. The shortlist is the page's own: FM's button for it
    // only opens a list of how long, so RecruitReports sends the first in that list (FmOrder). So is a scout where there is nothing left for FM to do
    private static void Ruled(Bx t, float x, float y, float w, float h, string text, Fate fate, RecruitView v, List<Prospect> who, string ids, bool main, float size)
    {
        string act = $"rule:{(fate == Fate.Short ? 's' : 'w')}:{ids}"; if (fate == Fate.Short || who.Count == 0) { Button(t, x, y, w, text, act, main, h: h, size: size); return; }
        t.Add(new Bx { X = x, Y = y, W = w, H = h, Act = new FmAct { Id = Do.Scout, On = On(v, who), Key = string.Join(",", who.Select(p => p.Id)), Text = text, Main = main, Along = act, Sent = true, Size = size } });
    }
}
