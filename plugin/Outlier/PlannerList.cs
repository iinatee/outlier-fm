using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

// The Squad Planner as a list: everybody in the plan, by place and in order, and how those who are picked do in their roles. The columns are the player's own (ColumnMenu)
internal static partial class PlannerPlan
{
    private static ListCol C(string key, string name, string head, float want, float least, sbyte align, string group, float grows = 0, bool low = false, string tells = "") => new() { Key = key, Name = name, Head = head, Group = group, Want = want, Least = least, Align = align, Grows = grows, Low = low, Tells = tells, Sort = key };
    private static ListCol[] Own => new[]
    {
        C("place", "Position in the plan", "Position", 78, 64, -1, PlayerCols.Player), C("order", "Order in the position", "Order", 46, 40, 1, PlayerCols.Player, low: true), C("name", "Player", "", 270, 200, -1, PlayerCols.Player, 1), C("role", "Role in possession", "Role", 190, 130, -1, PlayerCols.Ability, 0.5f),
        C("ability", "Ability in this position", "Ability", 90, 76, 1, PlayerCols.Ability, 0.25f, tells: "In the season looked at, in this position and role"), C("potential", "Potential ability", "Potential", 90, 76, 1, PlayerCols.Ability, 0.25f), C("age", "Age", "", 44, 34, 1, PlayerCols.Player, 0.15f, true, "In the season looked at"), C("status", "Status", "", 190, 130, -1, PlayerCols.Contract, 0.6f),
        C("pkd", "Position picked", "Pkd", 74, 60, -1, PlayerCols.Player, tells: "Where the player stands in the eleven picked now"), C("oop", "Ability out of possession", "OOP Role", 90, 76, 1, PlayerCols.Ability, 0.25f, tells: "In the role the player has without the ball"), C("effect", "Effectiveness in the tactic", "Effectiveness", 100, 84, 1, PlayerCols.Form, 0.3f), C("last", "Last five ratings", "Form", 74, 62, -1, PlayerCols.Form, 0.2f), C("last5", "Average of the last five games", "Last 5 Games", 90, 80, 1, PlayerCols.Form, 0.3f),
    };
    internal static readonly ColList OfPlan = new("planner", new[] { "place", "order", "name", "role", "ability", "potential", "age", "wage", "expires", "status" }, Own.Concat(PlayerCols.Right), "name");
    internal static readonly ColList OfForm = new("plannerform", new[] { "pkd", "name", "ability", "oop", "effect", "last", "last5", "average", "apps", "goals", "s:xg", "assists", "s:xa" }, Own.Concat(PlayerCols.Right), "name");
    internal static readonly ColList[] Lists = { OfPlan, OfForm };
    internal static ColList List(PlannerView v) => Formed(v) ? OfForm : OfPlan;
    internal static bool Formed(PlannerView v) => v.Form && v.Season == 0;

    internal sealed record Line(PlanMan M, int Seat, int Nth);          // Seat -1: in no place of the plan
    private const float ListHead = 48, ListHeads = 30, ListRow = 42, ColsGap = 12; private static float ListRoom(float w) => w - 2 * Left - 2 - 8 - 24;
    private static List<ColAt> Placed(PlannerView v, float w) => ColumnRule.Fit(v.Cols.Shown(List(v)), ListRoom(w), ColsGap, !v.Cols.Own(List(v)));
    internal static string ColumnAt(PlannerView v, float w, float x) => ColumnRule.At(Placed(v, w), x - Left - 1 - 12);
    private static Func<float, float, bool> Where(List<ColAt> c, float w, float h) { var n = c.Find(q => q.C.Key == "name"); return (x, y) => x > 0 && x < w && y >= ListHead && y < h && (y < ListHead + ListHeads || x < 12 + n.X || x > 12 + n.X + n.W); }

    internal static List<Line> Lines(PlanFacts f, PlannerView v)
    {
        var l = new List<Line>(); if (Formed(v)) foreach (var (_, _, id) in f.Eleven) { if (f.Man(id) is { } m) { int at = f.Seats.FindIndex(s => PlannerRule.Of(f, 0, s).Contains(id)); l.Add(new(m, at, 0)); } }
        else for (int i = 0; i < f.Seats.Count; i++) { int n = 0; foreach (string id in PlannerRule.Of(f, v.Season, f.Seats[i])) { if (f.Man(id) is { } m) l.Add(new(m, i, n)); n++; } }
        if (v.Sort == "" || List(v).Of(v.Sort.Replace(ColumnRule.By, "")) is not { } c) return l; return ColumnRule.Sorted(l, q => Val(f, v, q, c), c.Low);
    }
    private static ColVal Val(PlanFacts f, PlannerView v, Line q, ListCol c)
    {
        static ColVal S(string s, double n = double.NaN) => new() { Text = s ?? "", Num = n }; static ColVal St(DealRule.Stars s) => s.Known ? new() { Stars = s, Num = s.Value + (s.Youth ? 0 : 100) } : new(); var m = q.M; var s = q.Seat >= 0 && q.Seat < f.Seats.Count ? f.Seats[q.Seat] : null;
        switch (c.Key)
        {
            case "place": return S(s?.At.Pill ?? "", s == null ? double.NaN : 100 - q.Seat); case "order": return S(s == null ? "" : (q.Nth + 1).ToString(Inv), q.Nth); case "name": return S(m.P.Name); case "role": return S(s == null ? "" : PlannerRule.Role(s.Role)); case "ability": return s == null ? new() : St(f.At(m.Id, v.Season, s.List)); case "potential": return St(m.Could);
            case "age": return double.IsNaN(m.Age) ? new() : S((m.Age + v.Season).ToString("0", Inv), m.Age); case "pkd": return S(m.Pkd); case "oop": return St(m.Oop); case "effect": return f.Effect.TryGetValue(m.Id, out double e) ? S(e.ToString("0", Inv), e) : new(); case "last": case "last5": return f.Last.TryGetValue(m.Id, out var g) && g.Length > 0 ? S(g.Average().ToString("0.00", Inv), g.Average()) : new();
            case "status": { var (w, t) = PlannerRule.Word(f, m, v.Season); return w.StartsWith("Age ", StringComparison.Ordinal) ? new() : new() { Text = w, Ink = Ink(t) }; } default: return v.Of?.Invoke(m.Id, c.Key) ?? new();
        }
    }

    private static void List(Bx page, PlanFacts f, PlannerView v, float w, float h, float y, float pw, float bh)
    {
        var list = List(v); bool form = Formed(v); var t = page.Add(new Bx { Key = "list", X = Left, Y = y, W = pw, H = bh, Fill = Tile, Edge = Edge, Round = 8, Mends = true }); float iw = pw - 2; Band(t, iw, ListHead); var cols = Placed(v, w); var where = Where(cols, iw, bh); t.Alt = "cols:open"; t.AltAt = where;
        if (v.Season == 0) Switch(t, 12, 8, 31, 13.5f, new[] { ("plan", "Planning"), ("form", "Role Fit and Form") }, form ? "form" : "plan", "list:"); else RecruitDraw.Head2(t, 14, 11, PlannerRule.Names[v.Season]); ColumnMenu.Buttons(t, v.Cols, list, iw - 12, 9, Left, y, 30);
        foreach (var c in cols) ColumnMenu.Heading(t, c, 12 + c.X, ListHead + 5, c.C.As != ColAs.Page ? ColumnRule.By + c.C.Key : c.C.Key, v.Sort, 12.5f, c.C.Key == list.First);
        var l = Lines(f, v); float top = ListHead + ListHeads, room = bh - 2 - top - 6; if (l.Count == 0) { T(t, 0, top + room / 2 - 20, iw, !f.PlansIn || !f.MenIn ? "Reading your plans\u2026" : "Nobody in the plan yet", 14, Soft, false, 0); }
        else t.Add(new Bx { Y = top, W = iw, H = Math.Min(room, l.Count * ListRow), Scrolls = true, Sig = $"planner list {form} {v.Season}", Rows = l.Count, RowH = ListRow, Holds = TrainingPeople.Said(l.Select(q => $"{q.M.Id}|{q.M.P.Name}|{q.Seat}|{q.Nth}|{v.Man == q.M.Id}|{string.Join("|", cols.Select(c => Val(f, v, q, c.C).Key + (v.Known?.Invoke(q.M.Id, c.C.Key) == true ? "." : "")))}")), Row = i => ListRow_(f, v, l[i], i, cols, iw - 8) });
        if (ColumnMenu.Draw(w, h, v.Cols, list, v.Pick, ListRoom(w), ColsGap, "", (ax, ay) => where(ax - Left, ay - y)) is { } menu) page.Add(menu);
    }
    private static Bx ListRow_(PlanFacts f, PlannerView v, Line q, int i, List<ColAt> cols, float w)
    {
        const float mid = ListRow / 2; var m = q.M; var r = new Bx { Y = i * ListRow, W = w, H = ListRow, Lit = true, Hand = true, Do = q.Seat < 0 ? $"man:{v.Season}:-1:{m.Id}" : $"open:{q.Seat}:{v.Season}:{m.Id}" }; Hair(r, 12, ListRow - 1, w - 12, 0.08f); bool first = q.Nth == 0;
        foreach (var (c, x0, cw) in cols)
        {
            float x = 12 + x0; var val = Val(f, v, q, c);
            switch (c.Key)
            {
                case "name": { r.Add(new Bx { X = x, Y = 7, W = 28, H = 28, Face = m.P }); if (m.P.Ref != null) r.Add(new Bx { X = x + 36, Y = mid - 11, W = FaceIcon, H = 22, Icon = m.P }); float nx = x + 36 + FaceIcon + 4; T(r, nx, mid - 10, x + cw - nx, Fitted(m.P.Name, x + cw - nx, 14, first), 14, m.Out && v.Season == 0 ? OutInk : m.In ? In : first ? White : Txt, first); break; }
                case "place": if (q.Seat >= 0) RecruitDraw.Pos(r, x, mid, f.Seats[q.Seat].At, PillW(f.Seats[q.Seat].At)); break;
                case "pkd": if (Posn.Of(Posn.Parse(m.Pkd)) is { } at) RecruitDraw.Pos(r, x, mid, at, PillW(at)); else T(r, x, mid - 9.5f, cw, m.Pkd, 13, Txt); break;
                case "last": Last5(r, x, mid, f.Last.TryGetValue(m.Id, out var g) ? g : null); break;
                case "last5": TrainingPeople.Rating(r, x + (cw - 50) / 2, mid, val.Num); break;
                case "average": if (val.Any) TrainingPeople.Rating(r, x + (cw - 50) / 2, mid, val.Num); else PlayerCols.Cell(r, c, x, mid, cw, val, v.Known?.Invoke(m.Id, c.Key) == true); break;
                case "effect": if (val.Any) { float bw = Math.Min(70, cw), bx = R(x + (cw - bw) / 2); r.Add(new Bx { X = bx, Y = mid - 4, W = bw, H = 8, Fill = Olr.Rule, Round = 3, TipTitle = "Effectiveness in the tactic", Tip = new() { ("", $"{val.Text} of 100") } }); r.Add(new Bx { X = bx + R((bw - 4) * (float)Math.Clamp(val.Num / 100, 0, 1)), Y = mid - 7, W = 4, H = 14, Fill = Scale.Band((int)val.Num), Round = 1 }); } else T(r, x, mid - 9.5f, cw, "-", 13, Mute, false, 0); break;
                default: PlayerCols.Cell(r, c, x, mid, cw, val, c.As == ColAs.Page || v.Known?.Invoke(m.Id, c.Key) == true); break;
            }
        }
        return r;
    }
    // The five ratings as bars, the last one at the right
    private static void Last5(Bx r, float x, float mid, double[] g)
    {
        if (g == null || g.Length == 0) { T(r, x, mid - 9.5f, 40, "-", 13, Mute); return; } for (int i = 0; i < g.Length && i < 5; i++) { float bh = (float)Math.Clamp(Math.Round((g[i] - 5) * 5.5), 3, 22); r.Add(new Bx { X = x + i * 11, Y = mid + 11 - bh, W = 8, H = bh, Fill = Ratings.TrainingInk((float)g[i]) ?? Soft, Round = 1 }); }
        r.Add(new Bx { X = x, Y = mid - 12, W = 54, H = 24, TipTitle = "Last five ratings", Tip = new() { ("", string.Join(", ", g.Take(5).Select(q => q.ToString("0.0", Inv)))) } });
    }
}
