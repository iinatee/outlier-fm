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

    // Owner, 1 Jan 2027: five groups one under the other, each player with who influences them and how much; the players beside them. A press on a place turns that list into the choice
    internal static Bx Mentoring(TrainFacts f, TrainLook l, float w, float h)
    {
        var page = new Bx { W = w, H = h }; float gw = R((w - 2 * Left - Gap) * 0.633f), ph = h - 2 * Top; var t = page.Add(new Bx { Key = "groups", X = Left, Y = Top, W = gw, H = ph, Fill = Tile, Edge = Edge, Round = 8 }); Band(t, gw - 2, HeadH); int n = f.Groups.Count;
        float x = RecruitDraw.Head2(t, 16, 7.5f, "Mentoring Groups") + 12; const string ask = "Ask Assistant to assign groups"; float right = gw - 2 - 12, aw = Wide(ask, 13) + 20; right -= aw; Ask(t, right, 5, aw, 27, ask, TrainingPlan.Act.Groups, f.Team, TrainingPeople.Tells.Groups);
        if (l.Undo > 0) { right -= 8 + 62; RecruitDraw.Button(t, right, 5, 62, "Undo", "undo", h: 27); }
        // FM didn't save what was pressed: said until something else is pressed, and its own editor is a press away
        if (l.Refused) { const string own = "Open FM's editor"; float ow = Wide(own, 13) + 20; right -= 8 + ow; RecruitDraw.Button(t, right, 5, ow, own, "editor", h: 27); T(t, x, 9, right - x - 12, TrainingPlan.Fitted("FM did not save this group. The last change was undone.", right - x - 12), 13, Olr.Amber); }
        else if (l.Said != "") T(t, x, 9, right - x - 12, TrainingPlan.Fitted(l.Said, right - x - 12), 13, Olr.Amber);
        else
        {
            T(t, x, 9, 160, f.GroupsIn ? n == 1 ? "1 group" : $"{n} groups" : "Reading\u2026", 13.5f, Soft); float kx = right - 18; for (int k = 3; k >= 0; k--) { string s = TrainingRule.Pull(k); kx -= Wide(s, 12); T(t, kx, 10, Wide(s, 12), s, 12, Soft); kx -= BarsW + 6; Bars(t, kx, 16.5f, k); kx -= 14; }
            string word = "Influence"; kx -= Wide(word, 12) - 4; T(t, kx, 10, Wide(word, 12), word, 12, Soft);
        }
        float room = ph - 2 - HeadH, rh = (float)Math.Floor(room / (n < MentorRule.InView ? MentorRule.InView : MentorRule.InView + 0.25f)); int rows = Math.Max(MentorRule.InView, n + 1);      // (with five and more there is always an empty row after the last, and a piece of it is seen)
        var into = rows == MentorRule.InView ? t : t.Add(new Bx { Y = HeadH, W = gw - 2, H = room, Scrolls = true, Sig = "groups" }); float top = into == t ? HeadH : 0; var at = MentorRule.At(l.Place);
        for (int i = 0; i < rows; i++) Row(into, f, l, i, top + i * rh, gw - 2 - (into == t ? 0 : 8), rh, at);
        Players(page, f, l, Left + gw + Gap, w - 2 * Left - Gap - gw, ph); return page;
    }

    private const float BarsW = 37;
    // How much one influences another: up to three marks, and a colour for it; -1 is not known
    private static void Bars(Bx p, float x, float y, int k, bool lit = false) { if (k < 0) { T(p, x, y - 7, BarsW, "-", 12, Mute); return; } for (int i = 0; i < 3; i++) p.Add(new Bx { X = x + i * 13, Y = y, W = 11, H = 5, Fill = i < k ? TrainingRule.PullInk(k) : lit ? Olr.EdgeStrong : Olr.Rule, Round = 2 }); }

    private static void Row(Bx t, TrainFacts f, TrainLook l, int i, float y, float w, float h, (int Group, int Place)? at)
    {
        const float head = 150; var g = i < f.Groups.Count ? f.Groups[i] : null; int n = g?.Ids.Count(s => s != "") ?? 0; bool open = at == null && g != null && MentorRule.Open(f, l.Open) == i;
        if (open) t.Add(new Bx { Y = y + 1, W = w, H = h - 1, Fill = Olr.Picked, FillA = 0.45f }); if (g != null) t.Add(new Bx { Y = y + 1, W = head - 6, H = h - 2, Do = "group:" + g.Id, Lit = true }); if (open) t.Add(new Bx { Y = y + 1, W = 4, H = h - 1, Fill = Olr.Accent });
        if (i > 0) Hair(t, 0, y, w, 0.12f); bool next = f.GroupsIn && i == f.Groups.Count;
        T(t, 16, y + 13, head - 22, TrainingPlan.Fitted(MentorRule.Short(g?.Name ?? "", i), (head - 24) / 1.06f, 15), 15, g == null && !next ? Soft : Txt, true); T(t, 16, y + 35, head - 20, !f.GroupsIn ? "" : n >= 3 ? "3 players" : n > 0 ? $"Needs {3 - n} more" : "Empty", 12, n is > 0 and < 3 ? Olr.Amber : Soft); if (g?.Draft == true) T(t, 16, y + 53, head - 20, "Not in FM yet", 12, Mute);
        if (g != null) RecruitDraw.Button(t, 16, y + h - 38, 64, "Delete", "drop:" + g.Id, h: 25); float cw = (float)Math.Floor((w - head - 9) / 3);
        for (int k = 0; k < 3; k++)
        {
            // an empty place is always the group's next one
            bool full = g != null && g.Ids[k] != "", can = full || g != null || next; int place = full ? k : n; bool on = can && at is { } a && a.Group == i && a.Place == place && k == place; string press = can ? $"place:{i}:{place}" : null;
            var c = t.Add(new Bx { X = head + k * cw, Y = y + 9, W = cw - 9, H = h - 18, Fill = on ? Olr.Picked : full ? Olr.Well : null, Edge = on ? Olr.MainEdge : full ? Olr.Rule : Olr.EdgeStrong, EdgeA = on || full ? 1 : press == null ? 0.35f : 0.75f, Round = 6, Do = press, Lit = press != null && !on });
            if (full) Card(c, f, g, k, cw - 11, h - 20, on); else if (press != null) { const string s = "Choose player"; float sw = Wide(s, 13.5f), sx = R((cw - 11 - sw - 20) / 2), sy = R((h - 20) / 2); c.Add(new Bx { X = sx, Y = sy - 1, W = 11, H = 2, Fill = Olr.Accent }); c.Add(new Bx { X = sx + 4.5f, Y = sy - 5.5f, W = 2, H = 11, Fill = Olr.Accent }); T(c, sx + 20, sy - 10, sw, s, 13.5f, on ? White : Soft); }
        }
    }

    // Position and age, and where they stand in the squad in its own colour: at the right edge, or in the middle the two side by side. Where it gets narrow the position gives way
    internal static void About(Bx p, float x, float y, float w, string about, MentorMan m, bool middle)
    {
        int tier = m == null ? 0 : MentorRule.Tier(m.Standing, m.Weight); string word = tier > 0 ? MentorRule.TierWord(m.Standing) : ""; if (word == "") { T(p, x, y, w, TrainingPlan.Fitted(about, w, 12), 12, Soft, false, (sbyte)(middle ? 0 : -1)); return; }
        float ww = Math.Min(w, Wide(word, 12) + 4), room = Math.Max(0, w - ww - 8); string lead = TrainingPlan.Fitted(about, room, 12); uint ink = MentorRule.TierInk(tier);
        if (!middle) { T(p, x, y, room, lead, 12, Soft); T(p, x + w - ww, y, ww, word, 12, ink, false, 1); return; }
        // (each from the gap outwards, so that it is the same whatever the letters)
        float lw = Math.Min(room, Wide(lead, 12) + 4), gap = x + R((w - lw - ww - 8) / 2) + lw; T(p, gap - lw, y, lw, lead, 12, Soft, false, 1); T(p, gap + 8, y, ww, word, 12, ink);
    }

    private static void Card(Bx c, TrainFacts f, TrainGroup g, int k, float w, float h, bool lit)
    {
        string id = g.Ids[k]; var p = g.Who[k]; f.Kin.TryGetValue(id, out var m); var man = f.Men.Find(q => q.Id == id); const float face = 50; float x = 12 + face + 10, tw = w - x - 8; c.Add(new Bx { X = 12, Y = 9, W = face, H = face, Face = p }); Player(c, x, 18, tw, p, 0, 14, true, link: false);
        double age = man?.Age ?? m?.Age ?? double.NaN; string at = man?.Position is { Length: > 0 } s0 ? s0 : m?.Position ?? "", about = string.Join(", ", new[] { at, double.IsNaN(age) ? "" : age.ToString("0", Inv) }.Where(s => s != ""));
        About(c, x, 28, tw - 4, about, m, false); T(c, x, 45, tw, TrainingPlan.Fitted(m?.Nature is { Length: > 0 } s1 ? s1 : "-", tw, 12), 12, Txt); float y = 68; Hair(c, 12, y, w - 24, 0.12f); const string by = "Influenced by"; float bx = 12 + Wide(by, 12) + 10; T(c, 12, y + 8, bx - 12, by, 12, Mute);
        float each = (float)Math.Floor((w - bx - 6) / 2); int i = 0; for (int q = 0; q < 3; q++) if (q != k && g.Ids[q] != "")
        {
            float ox = bx + i++ * each; int s = MentorRule.Sway(f, g.Ids[q], id); T(c, ox, y + 8, each - 4, Fitted(OfferFigures.Surname(g.Who[q].Name), each - 6, 12), 12, Txt); Bars(c, ox, y + 32, s, lit); string word = TrainingRule.Pull(s); if (word != "") T(c, ox + BarsW + 5, y + 25.5f, each - BarsW - 5, word, 12, Soft);
        }
    }

    private static void Players(Bx page, TrainFacts f, TrainLook l, float x, float w, float h)
    {
        if (MentorRule.At(l.Place) == null && MentorRule.Open(f, l.Open) is >= 0 and var open) { TrainingGraph.Draw(page, f, open, x, Top, w, h); return; }
        var t = page.Add(new Bx { Key = "men", X = x, Y = Top, W = w, H = h, Fill = Tile, Edge = Edge, Round = 8 }); Band(t, w - 2, HeadH); float iw = w - 2, right = iw - 12; var at = MentorRule.At(l.Place); void Tab(string s, string act, bool on) { float bw = Wide(s, 13) + 20; right -= bw; RecruitDraw.Button(t, right, 5, bw, s, act, on, h: 27); right -= 8; }
        if (at is not { } a)
        {
            RecruitDraw.Head2(t, 16, 7.5f, "Players"); Tab($"{MentorRule.Young} and under", "only:young", l.Only == "young"); Tab("Not in a group", "only:free", l.Only == "free"); Tab("All", "only:", l.Only == ""); List(t, f, MentorRule.Shown(f, l.Only), iw, h, "men" + l.Only, null, f.MenIn); return;
        }
        bool full = a.Group < f.Groups.Count && f.Groups[a.Group].Ids[a.Place] != ""; Tab("Cancel", "place:", false); if (full) Tab("Remove from group", "out", false); Tab("Not in a group", "only:free", l.Only == "free"); Tab("All", "only:", l.Only == "");
        RecruitDraw.Head2(t, 16, 7.5f, $"Choose a player for {MentorRule.Short(a.Group < f.Groups.Count ? f.Groups[a.Group].Name : "", a.Group)}"); var others = MentorRule.Others(f, l.Place); var men = MentorRule.Choice(f, l.Place, l.Only);
        if (others.Count == 0 || l.Swayed && !MentorRule.Told(f, f.Men.Select(m => m.Id), others)) { List(t, f, men, iw, h, "choose" + l.Place + l.Only, "into:", f.MenIn); return; }
        float sw = 2 * 2 * 66 + 12, sx = iw - 14 - sw, px = 16 + R((sx - 16) * 0.60f), ax = px - 44, head = 46, each = 66 * 2 / (float)others.Count; T(t, 16, HeadH + 14, 100, "Player", 12, Mute); T(t, ax, HeadH + 14, 40, "Age", 12, Mute); T(t, px, HeadH + 14, sx - px, "Personality", 12, Mute); float[] half = { sx, sx + 132 + 12 };
        for (int k = 0; k < 2; k++) { T(t, half[k], HeadH + 5, 132, k == 0 ? "Influence on" : "Influenced by", 12, Mute, false, 0); for (int i = 0; i < others.Count; i++) T(t, half[k] + i * each, HeadH + 23, each - 2, Fitted(OfferFigures.Surname(f.Kin.TryGetValue(others[i], out var o) ? o.P.Name : ""), each - 3, 12), 12, Soft, false, 0); }
        Rows(t, f, men, HeadH + head, iw, h, 49, "sway" + l.Place + l.Only, "into:", m =>
        string.Join(",", others.Select(o => MentorRule.Sway(f, m.Id, o) + "/" + MentorRule.Sway(f, o, m.Id))), (m, r) =>
        {
            r.Add(new Bx { X = 16, Y = 8, W = 32, H = 32, Face = m.P }); Player(r, 58, 15, ax - 62, m.P, 0, 13.5f, true, link: false); string g = MentorRule.Group(f, m.Id) is { } q ? MentorRule.Short(q.Name, f.Groups.IndexOf(q)) : "No group"; T(r, 58 + FaceIcon + 5, 26, ax - 84, TrainingPlan.Fitted(m.Position == "" ? g : $"{g}, {m.Position}", ax - 86, 12), 12, Mute);
            T(r, ax, 15, 40, double.IsNaN(m.Age) ? "-" : m.Age.ToString("0", Inv), 13); string nature = f.Kin.TryGetValue(m.Id, out var kin) ? kin.Nature : ""; T(r, px, 15, sx - px - 4, nature == "" ? "-" : TrainingPlan.Fitted(nature, sx - px - 6), 13);
            for (int i = 0; i < others.Count; i++) { float bx = R(i * each + (each - BarsW) / 2); Bars(r, half[0] + bx, 22, MentorRule.Sway(f, m.Id, others[i])); Bars(r, half[1] + bx, 22, MentorRule.Sway(f, others[i], m.Id)); }
        });
        if (men.Count == 0) T(t, 16, HeadH + head + 14, 500, f.MenIn ? "No players here" : "Reading your players\u2026", 14, Mute);
    }

    // The players with what they are to a group: press null, nothing is chosen from it
    private static void List(Bx t, TrainFacts f, List<TrainMan> men, float w, float h, string key, string press, bool read)
    {
        float gx = w - 14 - 92, hx = gx - 140, px = hx - 146, ax = px - 44; foreach (var (x, s) in new[] { (16f, "Player"), (ax, "Age"), (px, "Personality"), (hx, "Hierarchy"), (gx, "Group") }) T(t, x, HeadH + 10, Math.Min(120, w - x - 6), s, 12, Mute);
        if (men.Count == 0) T(t, 16, HeadH + 52, 500, read ? "No players here" : "Reading your players\u2026", 14, Mute);
        Rows(t, f, men, HeadH + 38, w, h, 43, key, press, _ => "", (m, r) =>
        {
            f.Kin.TryGetValue(m.Id, out var k); r.Add(new Bx { X = 16, Y = 5, W = 32, H = 32, Face = m.P }); float pw = m.Position == "" ? 0 : Math.Min(Math.Clamp(ax - 62 - FaceIcon - 5 - 10 - Full(OfferFigures.Surname(m.P.Name), 13.5f, true), 40, 92), Wide(m.Position, 12) + 2), nw = ax - 62 - pw - 8; Player(r, 58, 21, nw, m.P, 0, 13.5f, true, link: string.IsNullOrEmpty(press)); string name = Fitted(m.P.Name, nw - FaceIcon - 5, 13.5f, true, true);
            if (pw > 0) T(r, 58 + FaceIcon + 5 + Math.Min(nw - FaceIcon - 5, Full(name, 13.5f, true)) + 6, 13, pw, TrainingPlan.Fitted(m.Position, pw, 12), 12, Mute); T(r, ax, 12, 40, double.IsNaN(m.Age) ? "-" : m.Age.ToString("0", Inv), 13); void Say(float x, float room, string s, uint ink) => T(r, x, 12, room, s == "" ? "-" : TrainingPlan.Fitted(s, room), 13, ink);
            Say(px, hx - px - 6, k?.Nature ?? "", Txt); Say(hx, gx - hx - 6, MentorRule.TierWord(k?.Standing ?? ""), k == null ? Soft : MentorRule.TierInk(MentorRule.Tier(k.Standing, k.Weight))); if (MentorRule.Group(f, m.Id) is not { } g) { Say(gx, 90, f.GroupsIn ? "None" : "", Soft); return; }
            string s = TrainingPlan.Fitted(MentorRule.Short(g.Name, f.Groups.IndexOf(g)), 74, 12); var tag = r.Add(new Bx { X = gx, Y = 10, W = Wide(s, 12) + 16, H = 22, Edge = Olr.EdgeStrong, Round = 4 }); T(tag, 0, 1.5f, tag.W - 2, s, 12, Olr.Second, false, 0);
        });
    }
    private static void Rows(Bx t, TrainFacts f, List<TrainMan> men, float y, float w, float h, float rh, string key, string press, Func<TrainMan, string> says, Action<TrainMan, Bx> fill) => t.Add(new Bx
    {
        Y = y, W = w, H = h - 2 - y, Scrolls = true, Sig = key, Rows = men.Count, RowH = rh, Holds = TrainingPeople.Said(men.Select(m => $"{m.Id}|{m.P.Name}|{m.Position}|{m.Age}|{press}|{(f.Kin.TryGetValue(m.Id, out var k) ? k.Nature + k.Standing : "")}|{MentorRule.Group(f, m.Id)?.Name}|{f.GroupsIn}|{says(m)}")),
        Row = i => { var m = men[i]; var r = new Bx { Y = i * rh, W = w - 8, H = rh, Do = string.IsNullOrEmpty(press) ? null : press + m.Id, Lit = !string.IsNullOrEmpty(press) }; Hair(r, 0, 0, w - 8, 0.1f); fill(m, r); return r; },
    });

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
    private static void Ask(Bx t, float x, float y, float w, float h, string text, uint id, object team, string told = "") { if (team == null) RecruitDraw.Button(t, x, y, w, text, "menu:stay", h: h); else t.Add(new Bx { X = x, Y = y, W = w, H = h, Act = new FmAct { Id = id, On = team, Text = text, Told = told, Key = told, With = told == "" ? null : new[] { ("human", TrainingPeople.ClubHuman) } } }); }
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
                case "condition": { int k = ConditionOf(m.Condition); if (k >= 0) T(r, c.X, mid - 9.5f, c.W, $"{m.Condition:0}%", 13, Scale.Band(new[] { 5, 25, 50, 75, 95 }[k]), true, 0); else T(r, c.X, mid - 9.5f, c.W, "-", 13, Mute, false, 0); break; }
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
