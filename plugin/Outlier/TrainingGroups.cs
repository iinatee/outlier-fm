using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

// Training > Mentoring, Training Intensity and Coach Assignments (owner 28 Dec 2026, 15:02: "as in the first one", drawing v1): everything on the page, each choice one press
internal static class TrainingGroups
{
    private const float Left = 14, Top = 12, Gap = 12;
    private static float R(float v) => (float)Math.Round(v);

    // ---- Mentoring -------------------------------------------------------------------------------------------------------------------------------------------------------------

    internal static Bx Mentoring(TrainFacts f, TrainLook l, float w, float h)
    {
        var page = new Bx { W = w, H = h }; const float sh = 46; var t = page.Add(new Bx { Key = "bar", X = Left, Y = Top, W = w - 2 * Left, H = sh, Fill = Tile, Edge = Edge, Round = 8 }); int n = f.Groups.Count; string count = !f.GroupsIn ? "Reading the groups\u2026" : n == 1 ? "1 group" : $"{n} groups";
        T(t, 16, 12, Wide(count, 14, true) + 6, count, 14, White, true); float x = 16 + Wide(count, 14, true) + 26; if (l.Said != "") T(t, x, 12, 700, l.Said, 13, Olr.Amber);
        else { T(t, x, 12, 230, "Influence between two players", 13, Soft); x += 240; for (int k = 0; k < 4; k++) { string s = TrainingRule.Pull(k); t.Add(new Bx { X = x, Y = 20, W = 16, H = 4, Fill = TrainingRule.PullInk(k), Round = 2 }); T(t, x + 23, 12, Wide(s, 13) + 4, s, 13, Txt); x += Wide(s, 13) + 44; } }
        float right = t.W - 2 - 12; RecruitDraw.Button(t, right - 164, 7, 164, "Create New Group", "group:new", true, h: 30); right -= 172; Ask(t, right - 240, 7, 240, 30, "Ask Assistant to assign groups", TrainingPlan.Act.Groups, f.Team);
        if (n == 0) { if (f.GroupsIn) { var none = page.Add(new Bx { Key = "none", X = Left, Y = Top + sh + Gap, W = w - 2 * Left, H = 70, Fill = Tile, Edge = Edge, Round = 8 }); T(none, 20, 24, 700, "No mentoring groups yet", 14, Soft); } return page; }
        // two beside each other, three from five groups on; more rows than fit are scrolled
        int cols = n > 4 ? 3 : 2; float gw = (w - 2 * Left - (cols - 1) * Gap) / cols, room = h - Top - sh - Gap - Top; int rows = (n + cols - 1) / cols, fit = Math.Max(1, Math.Min(rows, (int)((room + Gap) / (270 + Gap)))); float gh = Math.Min(420, (float)Math.Floor((room - (fit - 1) * Gap) / fit));
        if (rows <= fit) { for (int i = 0; i < n; i++) Group(page, "g" + i, f.Groups[i], Left + i % cols * (gw + Gap), Top + sh + Gap + i / cols * (gh + Gap), gw, gh); return page; }
        var all = page.Add(new Bx { Key = "groups", X = Left, Y = Top + sh + Gap, W = w - 2 * Left + 10, H = room, Scrolls = true, Sig = "groups" }); for (int i = 0; i < n; i++) Group(all, null, f.Groups[i], i % cols * (gw + Gap), i / cols * (gh + Gap), gw, gh); return page;
    }

    private static void Group(Bx into, string key, TrainGroup g, float x, float y, float w, float h)
    {
        var t = into.Add(new Bx { Key = key, X = R(x), Y = R(y), W = R(w), H = R(h), Fill = Tile, Edge = Edge, Round = 8 }); Band(t, R(w) - 2, HeadH); RecruitDraw.Head2(t, 16, 7.5f, TrainingPlan.Fitted(g.Name == "" ? "Mentoring Group" : g.Name, w - 220, 14));
        RecruitDraw.Button(t, w - 14 - 72, 5, 72, "Delete", "drop:" + g.Id, h: 27); RecruitDraw.Button(t, w - 14 - 72 - 8 - 58, 5, 58, "Edit", "edit:" + g.Id, h: 27);
        // the first on top, the other two below; between each two how much they influence each other
        const float face = 54; float top = HeadH + 12, foot = h - 14 - face - 46, cx = w / 2, dx = Math.Min(280, w / 2 - 120); var at = new[] { (X: cx, Y: top + face / 2), (X: cx - dx, Y: foot + face / 2), (X: cx + dx, Y: foot + face / 2) };
        var who = new[] { 0, 1, 2 }; float below = 44; // under the first stand its name and status: the lines begin there
        (float, float) End(int i, int to) => i == 0 ? (at[0].X, at[0].Y + face / 2 + below) : to == 0 ? (at[i].X + (i == 1 ? 1 : -1) * face * 0.42f, at[i].Y - face * 0.36f) : (at[i].X + (i == 1 ? 1 : -1) * (face / 2 + 4), at[i].Y);
        var lines = new[] { (0, 1, g.Pull[0]), (1, 2, g.Pull[1]), (2, 0, g.Pull[2]) }; t.Add(new Bx
        {
            W = w - 2, H = h - 2, Sig = "pull " + string.Join(",", g.Pull) + g.Who.Count(p => p.Is), Draw = d => { foreach (var (a, b, k) in lines) { if (!g.Who[a].Is || !g.Who[b].Is) continue; var (x0, y0) = End(a, b); var (x1, y1) = End(b, a); d.Line(x0, y0, x1, y1, TrainingRule.PullInk(k), 1, 3); } },
        });
        foreach (var (a, b, k) in lines)
        {
            if (!g.Who[a].Is || !g.Who[b].Is) continue; var (x0, y0) = End(a, b); var (x1, y1) = End(b, a); string s = TrainingRule.Pull(k); if (s == "") continue; float pw = Wide(s, 12.5f) + 26, px = (x0 + x1) / 2, py = (y0 + y1) / 2;
            var q = t.Add(new Bx { X = R(px - pw / 2), Y = R(py - 12), W = pw, H = 24, Fill = Tile, Edge = TrainingRule.PullInk(k), Round = 12 }); T(q, 0, 2, pw - 2, s, 12.5f, Txt, false, 0);
        }
        foreach (int i in who)
        {
            var p = g.Who[i]; if (!p.Is) { T(t, at[i].X - 90, at[i].Y - 9, 180, "No player", 13, Mute, false, 0); continue; }
            t.Add(new Bx { X = R(at[i].X - face / 2), Y = R(at[i].Y - face / 2), W = face, H = face, Face = p }); string s = Fitted(p.Name, 210, 13.5f, true, true); float nw = Math.Min(230, Full(s, 13.5f, true) + 4), nx = at[i].X - (nw + FaceIcon + 5) / 2, ny = at[i].Y + face / 2 + 4;
            if (p.Ref != null) t.Add(new Bx { X = R(nx), Y = R(ny - 1), W = FaceIcon, H = 22, Icon = p }); T(t, R(nx + FaceIcon + 5), R(ny), nw, s, 13.5f, Txt, true, -1, p); T(t, at[i].X - 110, R(ny + 19), 220, g.Status[i], 12, Soft, false, 0);
        }
    }

    // ---- Training Intensity ----------------------------------------------------------------------------------------------------------------------------------------------------------

    // Choices in one piece, the one that holds lit; returns its right edge
    private static float Segments(Bx p, float x, float y, IReadOnlyList<string> names, int on, Func<int, string> act, float size = 12.5f, float h = 28)
    {
        float all = names.Sum(s => Wide(s, size, true) + 22); var b = p.Add(new Bx { X = x, Y = y, W = all + 2, H = h, Fill = Olr.Bar, Edge = Olr.EdgeStrong, Round = 4 }); float at = 0;
        for (int i = 0; i < names.Count; i++)
        {
            float w = Wide(names[i], size, true) + 22; var q = b.Add(new Bx { X = at, W = w, H = h - 2, Fill = i == on ? Olr.Main : null, Round = i == on ? 3 : 0, Do = i == on ? null : act(i), Lit = i != on }); if (i > 0) b.Add(new Bx { X = at, W = 1, H = h - 2, Fill = Olr.EdgeStrong });
            q.Add(new Bx { W = w, H = h - 2, Text = names[i], Size = size, Ink = i == on ? White : Soft, Bold = i == on, Align = 0 }); at += w;
        }
        return x + all + 2;
    }
    // One of FM's actions on the team: its own button under ours, with FM's word on whether it can be pressed and FM's question, where it has one
    private static void Ask(Bx t, float x, float y, float w, float h, string text, uint id, object team) { if (team == null) RecruitDraw.Button(t, x, y, w, text, "menu:stay", h: h); else t.Add(new Bx { X = x, Y = y, W = w, H = h, Act = new FmAct { Id = id, On = team, Text = text } }); }
    internal static float SegmentsW(IReadOnlyList<string> names, float size = 12.5f) => names.Sum(s => Wide(s, size, true) + 22) + 2;

    internal static int ConditionOf(double c) => double.IsNaN(c) ? -1 : c >= 95 ? 4 : c >= 85 ? 3 : c >= 75 ? 2 : c >= 65 ? 1 : 0;        // where FM changes its own mark of a condition

    internal static Bx Intensity(TrainFacts f, TrainLook l, float w, float h)
    {
        var page = new Bx { W = w, H = h }; var levels = f.Levels.Select(v => v.Name).ToList(); var list = TrainingPeople.OfIntensity; bool alone = l.Cols.Alone(list); float lw = l.Rules = Math.Max(740, SegmentsW(levels) + 32 + 170), ph = h - 2 * Top; const float rowH = 60; float ch = HeadH + 40 + Math.Max(1, f.Conditions.Count) * rowH + 6;
        if (!alone)
        {
        var t = page.Add(new Bx { Key = "conditions", X = Left, Y = Top, W = lw, H = ch, Fill = Tile, Edge = Edge, Round = 8 }); Band(t, lw - 2, HeadH); RecruitDraw.Head2(t, 16, 7.5f, "By Condition"); T(t, 16, HeadH + 11, lw - 40, l.Said != "" ? l.Said : "For every player who is set to Automatic", 13, l.Said != "" ? Olr.Amber : Soft);
        if (f.Conditions.Count == 0) T(t, 16, HeadH + 56, lw - 40, "Reading\u2026", 13, Mute); int k = 0;
        foreach (var c in f.Conditions.OrderByDescending(c => c.No))
        {
            float y = HeadH + 40 + k++ * rowH; Hair(t, 16, y, lw - 34); t.Add(new Bx { X = 16, Y = y + rowH / 2 - 5, W = 10, H = 10, Fill = Scale.Band(new[] { 5, 25, 50, 75, 95 }[Math.Clamp(c.No, 0, 4)]), Round = 5 });
            T(t, 36, y + rowH / 2 - 10, 110, c.No is >= 0 and <= 4 ? TrainingRule.Conditions[c.No] : "-", 14, Txt, true);
            if (levels.Count > 0) Segments(t, lw - 2 - 16 - SegmentsW(levels), y + 16, levels, f.Levels.FindIndex(v => v.No == c.Level), i => $"level:{c.No}:{i}");
        }
        float fy = Top + ch + Gap, fh = h - Top - fy; t = page.Add(new Bx { Key = "fixtures", X = Left, Y = fy, W = lw, H = fh, Fill = Tile, Edge = Edge, Round = 8, Clip = true }); Band(t, lw - 2, HeadH); RecruitDraw.Head2(t, 16, 7.5f, "Upcoming Fixtures");
        if (f.Fixtures.Count == 0) T(t, 16, HeadH + 12, lw - 40, f.WeeksIn ? "No match in the next weeks" : "Reading\u2026", 13, Mute);
        for (int i = 0; i < f.Fixtures.Count && HeadH + (i + 1) * 40 <= fh; i++)
        {
            var (s, when) = f.Fixtures[i]; float y = HeadH + i * 40; if (i > 0) Hair(t, 16, y, lw - 34); T(t, 16, y + 10.5f, 110, when, 13, Soft); t.Add(new Bx { X = 132, Y = y + 10, W = 20, H = 20, Badge = s.Opp }); T(t, 160, y + 10.5f, lw - 460, s.Venue == "" ? s.Opp.Name : $"{s.Opp.Name} ({s.Venue})", 13.5f, Txt); T(t, lw - 16 - 280, y + 10.5f, 278, s.Comp.Name, 13, Soft, false, 1);
        }

        }
        float px = alone ? Left : Left + lw + Gap, pw = w - px - Left; var p = page.Add(new Bx { Key = "people", X = px, Y = Top, W = pw, H = ph, Fill = Tile, Edge = Edge, Round = 8 }); Band(p, pw - 2, HeadH); RecruitDraw.Head2(p, 16, 7.5f, "By Player"); Ask(p, pw - 14 - 180, 5, 180, 27, "Reset all to Automatic", TrainingPlan.Act.Levels, f.Team);
        if (alone && l.Said != "") T(p, 150, 9, pw - 150 - 420, TrainingPlan.Fitted(l.Said, pw - 580), 13, Olr.Amber);
        var names = f.Men.Select(m => m.Choices).FirstOrDefault(c => c.Count > 0)?.Select(c => c.Name).ToList() ?? new(); l.Levels = names.Count > 0 ? SegmentsW(names, 12) : 420;
        // what is least needed goes first where there is no room (Goes)
        var cols = TrainingPeople.Placed(l, list, w); TrainingPeople.Columns_(p, l, list, cols, pw, ph, pw - 14 - 180 - 8); var men = TrainingPeople.InOrder(f, l, list);
        if (men.Count == 0) T(p, 16, HeadH + 42, 500, f.MenIn ? "No players here" : "Reading your players\u2026", 14, Mute);
        else TrainingPeople.Rows(p, "intensity" + l.Sort, HeadH + 26, pw - 2, ph - 2 - HeadH - 26, 50, men, (m, r) =>
        {
            const float mid = 25; foreach (var c in cols) switch (c.C.Key)
            {
                case "name": r.Add(new Bx { X = 10, Y = mid - 17, W = 34, H = 34, Face = m.P }); TrainingPeople.Who(r, m, 52, c.W - 52, 50); break;
                case "condition": { int k = ConditionOf(m.Condition); if (k >= 0) T(r, c.X, mid - 9.5f, c.W, $"{m.Condition:0}%", 13, Scale.Band(new[] { 5, 25, 50, 75, 95 }[k]), true); else T(r, c.X, mid - 9.5f, 40, "-", 13, Mute); break; }
                case "risk": T(r, c.X, mid - 9.5f, c.W, m.Injury == "" ? "-" : m.Injury, 13); break;
                case "load": T(r, c.X, mid - 9.5f, c.W, m.Words == "" ? "-" : m.Words, 13); break;
                case "intensity":      // without the names of his choices FM's own list of them is there
                    if (m.Choices.Count > 0) Segments(r, c.X, 11, m.Choices.Select(q => q.Name).ToList(), m.Choices.FindIndex(q => q.Name == m.Intensity), i => $"to:{m.Id}:{i}", 12); else TrainingPeople.Choose(r, c.X, 10, Math.Min(230, c.W), m, TrainingPeople.Drop.Intensity, m.Intensity, f); break;
                default: TrainingPeople.Cells(f, m, r, new() { c }, list, 50); break;
            }
            return true;
        }, false, m => TrainingPeople.Row(m) + TrainingPeople.Says(f, m, cols));
        if (TrainingPeople.ColMenu(l, list, cols, w, h, pw, ph) is { } menu) page.Add(menu);
        return page;
    }

    // ---- Coach Assignments ---------------------------------------------------------------------------------------------------------------------------------------------------------------

    internal static Bx Coaches(TrainFacts f, TrainLook l, float w, float h)
    {
        var page = new Bx { W = w, H = h }; float iw = w - 2 * Left - 2; const float headH = 46, leadH = 62; int n = f.Coaches.Count; float room = h - 2 * Top - 2 - HeadH - headH - leadH, rh = n == 0 ? 60 : Math.Clamp((float)Math.Floor(room / n), 50, 66); bool more = n * rh > room;
        var t = page.Add(new Bx { Key = "coaches", X = Left, Y = Top, W = iw + 2, H = Math.Min(h - 2 * Top, HeadH + headH + leadH + Math.Max(1, n) * rh + 4), Fill = Tile, Edge = Edge, Round = 8 }); Band(t, iw, HeadH); RecruitDraw.Head2(t, 16, 7.5f, "Coach Assignments"); RecruitDraw.Button(t, iw - 12 - 254, 5, 254, "Ask Assistant to assign coaches", "coaches", h: 27);
        if (l.Said != "") T(t, 260, 9, 700, l.Said, 13, Olr.Amber);
        const float who = 300; int areas = TrainingRule.CoachAreas.Length; float cw = (float)Math.Floor((iw - who - 10) / areas); float X(int i) => who + i * cw; T(t, 14, HeadH + 14, 200, "Coach", 12, Mute);
        for (int i = 0; i < areas; i++) { string s = TrainingRule.CoachAreas[i].Name; int cut = s.StartsWith("Set ") ? -1 : s.IndexOf(' '); T(t, X(i), HeadH + (cut < 0 ? 13 : 5), cw - 6, cut < 0 ? s : s.Substring(0, cut), 13, Txt, true); if (cut > 0) T(t, X(i), HeadH + 23, cw - 6, s.Substring(cut + 1), 12, Soft); }
        var lead = t.Add(new Bx { Y = HeadH + headH, W = iw, H = leadH, Fill = Olr.Picked, FillA = 0.45f }); T(lead, 14, leadH / 2 - 10, who - 20, "Rating with the chosen coaches", 13.5f, White, true); for (int i = 0; i < areas; i++) if (f.Lead[i].Known) lead.Add(new Bx { X = X(i), Y = leadH / 2 - 8, W = 72, H = 16, Stars = f.Lead[i] }); else T(lead, X(i), leadH / 2 - 9, 60, "-", 13, Mute);
        float top = HeadH + headH + leadH; if (n == 0) { T(t, 16, top + 18, 500, f.CoachesIn ? "No coaches" : "Reading your coaches\u2026", 14, Mute); return page; }
        var into = more ? t.Add(new Bx { Y = top, W = iw, H = room, Scrolls = true, Sig = "coaches" }) : t; float off = more ? 0 : top;
        for (int k = 0; k < n; k++)
        {
            var c = f.Coaches[k]; float y = off + k * rh, mid = y + rh / 2; if (k > 0) Hair(into, 0, y, iw); into.Add(new Bx { X = 12, Y = mid - 19, W = 38, H = 38, Face = c.P }); Player(into, 60, c.Job == "" ? mid : mid - 8, who - 72, c.P, 0, 13.5f, true); if (c.Job != "") T(into, 60 + FaceIcon + 5, mid + 3, who - 90, TrainingPlan.Fitted(c.Job, who - 92, 12), 12, Soft);
            for (int i = 0; i < areas; i++)
            {
                var q = c.Cells[i]; if (q.Data == null && !q.Stars.Known) { T(into, X(i), mid - 9, 40, "-", 13, Mute); continue; }
                var b = into.Add(new Bx { X = X(i) - 6, Y = mid - 17, W = Math.Min(cw - 4, 126), H = 34, Round = 4, Do = q.Edit ? $"coach:{k}:{i}" : null, Lit = q.Edit }); var tick = b.Add(new Bx { X = 6, Y = 7, W = 20, H = 20, Fill = q.On ? Olr.Main : Olr.Well, Edge = q.On ? Olr.MainEdge : Olr.EdgeStrong, EdgeA = q.Edit ? 1 : 0.5f, Round = 4 });
                if (q.On) tick.Add(new Bx { X = 3, Y = 4, W = 12, H = 10, Sig = "tick", Draw = d => d.Path(new[] { 1, 5, 4.5f, 8.5f, 11, 1 }, White, 1, 2) });
                if (q.Stars.Known) { var s = b.Add(new Bx { X = 34, Y = 9, W = 72, H = 16, Faint = q.On ? 1 : 0.5f }); s.Add(new Bx { W = 72, H = 16, Stars = q.Stars }); }
            }
        }
        return page;
    }
}
