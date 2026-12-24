using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;
using static Outlier.MatchStage;

namespace Outlier;

// Where everything stands on Opposition Instructions in a match, as drawn (Fm Skin/screens/matchday-overhaul/v3, drawing 9): whose side it is, how it stands, each
// of theirs with what your team is told to do about him, and your staff's advice. In the menus' units; FM's own bar stands under the page.
internal static class MatchOppoPlan
{
    internal const float MinW = 2200, NeedH = 660, PitchW = 516, SideW = 420; private const float BandH = 92, Under = Top + BandH + Gap, MidX = Side + PitchW + Gap, Head = 25, SetW = 126, Between = 8, NameX = 84, MarkX = 268, SaysX = 330;
    internal static readonly string[] Parts = { "band", "pitch", "now", "bench", "tips" };

    internal static bool Fits(float w, float h) => w >= MinW && h >= NeedH;
    internal static Bx Build(OppoFacts f, float w, float h) { var page = new Bx { W = w, H = h }; foreach (string k in Parts) page.Add(Part(f, k, w, h)); return page; }
    internal static Bx Part(OppoFacts f, string key, float w, float h) => key switch { "band" => Band(f, w), "pitch" => Pitch(f, h), "now" => Now(f, w, h), "bench" => Bench(f, w, h), _ => Tips(f, w, h) };
    private static Bx Tile(string key, float x, float y, float w, float h, string title) => TileAt(new Bx { Kids = new() }, key, x, y, w, h, title);
    private static float MidW(float w) => w - Side - SideW - Gap - MidX;
    private static List<OppoMan> Eleven(OppoFacts f) => f.On.OrderBy(m => Spots.Line(OppoRule.Pos(m)).Row).ToList();

    // How high a row of either list is; the bench stands in two columns
    private static (float Now, float Bench, int Down) Rows(OppoFacts f, float h)
    {
        int a = Math.Max(11, f.On.Count()), b = Math.Max(4, (f.Bench.Count() + 1) / 2); float room = h - Gap - Under - Gap - 2 * (HeadH + 2) - Head - 12, top = Math.Min(36, room / (a + b * 0.82f)); return (top, Math.Min(36, (room - top * a) / b), b);
    }
    private static float NowH(OppoFacts f, float h) => HeadH + 2 + Head + Math.Max(11, f.On.Count()) * Rows(f, h).Now + 6;

    // One of the four fields of one of them, on the page: FM's own list is opened there
    internal static (float X, float Y, float W, float H)? FieldAt(OppoFacts f, OppoMan m, int kind, float w, float h)
    {
        var (rh, bh, down) = Rows(f, h); float iw = MidW(w) - 2; int i = Eleven(f).IndexOf(m), b = f.Bench.ToList().IndexOf(m);
        if (i >= 0) { float high = Math.Min(28, rh - 4); return (MidX + 1 + First(iw) + kind * (SetW + Between), Under + 1 + HeadH + Head + i * rh + rh / 2 - high / 2, SetW, high); }
        if (b >= 0 && b < 2 * down) { float high = Math.Min(28, bh - 4), sw = Narrow(iw); return (MidX + 1 + b / down * iw / 2 + iw / 2 - 4 * (sw + 5) - 5 + kind * (sw + 5), Under + NowH(f, h) + Gap + 1 + HeadH + 3 + b % down * bh + bh / 2 - high / 2, sw, high); }
        return null;
    }
    private static float First(float iw) => iw - 4 * (SetW + Between) - 6;
    private static float Narrow(float iw) => Math.Clamp((iw / 2 - 48 - 107 - 5) / 4 - 5, 84, 106);

    // ---- whose side it is --------------------------------------------------------------------------------------------------------------------------------------------

    private static Bx Band(OppoFacts f, float w)
    {
        var s = f.Of(); var side = s.Side(f.Home); var team = s.Now.Of(f.Home); float iw = w - 2 * Side - 2; var t = new Bx { Key = "band", X = Side, Y = Top, W = iw + 2, H = BandH, Fill = Ground, Edge = Edge, Round = 8 }; HomePlan.Blocks(t, iw, BandH - 2, 114, side, null, 7, true); if (!team.Team.Is) return t;
        t.Add(new Bx { X = 22, Y = 10, W = 70, H = 70, Badge = team.Team }); const float pw = 560; var p = t.Add(new Bx { X = 114 + HomePlan.Trim + 1, Y = 10, W = pw, H = 70 }); float z = 28; while (z > 16 && HomePlan.Slim(team.Team.Name, z) > pw - 32) z--; HomePlan.Big(p, 16, 4 + (28 - z) * 0.7f, pw - 32, team.Team.Name, z);
        float x = 16; if (side.Form.Count > 0) { HomePlan.Form(p, 16, 43, 21, side.Form); x += 10 + HomePlan.FormW(side.Form, 21); } ReportPlan.Fit(p, x, 44, pw - x - 12, string.Join(", ", new[] { side.Place, team.Shape }.Where(q => q != "")), 14, Txt);
        int all = f.On.Count(), told = f.On.Count(m => m.Any); if (all > 0) HomePlan.Big(t, iw - 780, 8, 760, told == 0 ? "No instructions yet" : $"{told} of {all} with an instruction", 26, White, 1);
        // what they did this season stands with the name
        string Best(int k) => string.Join(", ", f.Best[k].Take(3).Select(b => $"{b.Who} {b.Of}")); string goals = Best(0), ass = Best(1); string said = string.Join(". ", new[] { goals == "" ? "" : "goals " + goals, ass == "" ? "" : (goals == "" ? "assists " : "Assists ") + ass }.Where(q => q != "")); if (said != "") ReportPlan.Fit(t, iw - 1000, 50, 980, "This season: " + said, 14, Soft, false, 1);
        return t;
    }

    private static Bx Pitch(OppoFacts f, float h)
    {
        var s = f.Of(); string their = s.Now.Of(f.Home).Short, title = their == "" ? "Their side now" : their + " now"; float high = h - Gap - Under, ph = high - 2 - HeadH; var t = Tile("pitch", Side, Under, PitchW, high, title); HomePlan.Aside(t, PitchW, title, "Attacking down"); uint c = Mark(s.Now, f.Home); var who = new Dictionary<NowMan, OppoMan>();
        foreach (var m in f.On) { var q = m.M ?? new NowMan { P = m.P, Shirt = m.Shirt, No = m.No, Pos = m.Pos, Home = f.Home }; who[q] = m; }
        Standing(Grass(t, PitchW - 2, ph, HeadH), who.Keys.ToList(), PitchW - 2, ph, true, m => (Pos(m), ""), _ => c, m => Enumerable.Range(0, 4).Where(k => who[m].Set[k] > 0).Select(k => OppoRule.Tag(who[m], k).Word).ToList(), "man:"); return t;
    }

    // ---- what your team is told to do about each of them ------------------------------------------------------------------------------------------------------------

    private static void Field(Bx r, float x, float md, float w, float h, OppoFacts f, OppoMan m, int kind) => Picker(r, x, md, w, Math.Min(28, h - 4), w < SetW && OppoRule.Value(f, m, kind) is var v && v.EndsWith(" foot") ? v[..^5] : OppoRule.Value(f, m, kind), $"set:{f.Men.IndexOf(m)}:{kind}", m.Set[kind] > 0);

    private static Bx Now(OppoFacts f, float w, float h)
    {
        float tw = MidW(w), iw = tw - 2, s0 = First(iw); var (rh, _, _) = Rows(f, h); var on = Eleven(f); var t = Tile("now", MidX, Under, tw, NowH(f, h), "On the pitch"); if (on.Count == 0) { T(t, 16, HeadH + 10, 300, "Reading their side", 14, Mute); return t; }
        T(t, NameX, HeadH + 5, 100, "Player", 12.5f, Mute); T(t, MarkX, HeadH + 5, 50, "Rating", 12.5f, Mute, false, 0); T(t, SaysX, HeadH + 5, 200, "What stands out", 12.5f, Mute); for (int k = 0; k < 4; k++) T(t, s0 + k * (SetW + Between) + 2, HeadH + 5, SetW, OppoRule.Kinds[k].Head, 12.5f, Mute);
        var all = f.Match == null ? new List<NowMan>() : On(f.Match).ToList(); float md = rh / 2;
        for (int i = 0; i < on.Count; i++)
        {
            var m = on[i]; int pos = OppoRule.Pos(m); var r = Row(t, HeadH + Head + i * rh, iw, rh, i); Pill(r, 14, md, 58, Math.Min(23, rh - 5), NowRule.Place(pos), Spots.Colour(pos), 12.5f); float fd = Math.Min(28, rh - 3); r.Add(new Bx { X = NameX, Y = md - fd / 2, W = fd, H = fd, Face = m.Who }); Who(r, NameX + 36, md, 146, m, 14.5f);
            if (m.M is { } q)
            {
                T(r, MarkX, md - 11, 50, q.Rating > 0 ? q.Rating.ToString("0.0", Inv) : "-", 15.5f, q.Rating > 0 ? RatingInk(q.Rating) : Mute, true, 0).Live = q.Id + "r"; float room = s0 - SaysX - 12; string st = ShapeRule.Within(ShapeRule.Stands(q, all).Text, room, 11); ReportPlan.Fit(r, SaysX, md - 10, room, st == "" ? "-" : st, 13.5f, st == "" ? Mute : Txt);
                // only the name's part of the row opens the player's match, so a press on a field is the field's alone
                r.Add(new Bx { X = 6, W = s0 - 14, H = rh, Round = 5, Do = "man:" + q.Id, Lit = true });
            }
            for (int k = 0; k < 4; k++) Field(r, s0 + k * (SetW + Between), md, SetW, rh, f, m, k);
        }
        return t;
    }
    private static void Who(Bx r, float x, float md, float w, OppoMan m, float size) { if (m.Who.Ref != null) r.Add(new Bx { X = x, Y = md - 11, W = FaceIcon, H = 22, Icon = m.Who }); Named(r, x + FaceIcon + 5, md - size * 0.7f, w - FaceIcon - 5, m.Says, size); }

    private static Bx Bench(OppoFacts f, float w, float h)
    {
        float tw = MidW(w), iw = tw - 2, y = Under + NowH(f, h) + Gap, cw = iw / 2, sw = Narrow(iw); var (_, br, down) = Rows(f, h); const string title = "On their bench"; var t = Tile("bench", MidX, y, tw, h - Gap - y, title); var l = f.Bench.ToList(); HomePlan.Aside(t, tw, title, l.Count == 0 ? "" : "Counts from the moment one comes on"); float md = br / 2;
        for (int i = 0; i < l.Count && i < 2 * down; i++)
        {
            var m = l[i]; var r = t.Add(new Bx { X = i / down * cw, Y = HeadH + 3 + i % down * br, W = cw, H = br }); if (i % down % 2 == 0) { r.Fill = White; r.FillA = 0.022f; } if (i >= down) r.Add(new Bx { W = 1, H = br, Fill = Line, FillA = 0.1f });
            float fd = Math.Min(26, br - 3), s0 = cw - 4 * (sw + 5) - 5; r.Add(new Bx { X = 14, Y = md - fd / 2, W = fd, H = fd, Face = m.Who }); Who(r, 48, md, s0 - 56, m, 14); if (m.M != null) r.Add(new Bx { X = 4, W = s0 - 10, H = br, Round = 5, Do = "man:" + m.M.Id, Lit = true }); for (int k = 0; k < 4; k++) Field(r, s0 + k * (sw + 5), md, sw, br, f, m, k);
        }
        return t;
    }

    // ---- the advice -------------------------------------------------------------------------------------------------------------------------------------------------

    private static Bx Tips(OppoFacts f, float w, float h)
    {
        float high = h - Gap - Under, iw = SideW - 2; const string title = "Staff advice"; var t = Tile("tips", w - Side - SideW, Under, SideW, high, title); HomePlan.Aside(t, SideW, title, f.Adviser); int n = f.Tips.Count, left = OppoRule.Open(f); const float say = 64, buttons = 100; float room = high - 2 - HeadH - buttons, qw = iw - say - 84;
        if (n == 0) T(t, 16, HeadH + 14, iw - 32, f.Told ? "No advice on these players at the moment" : "", 14, Soft);
        else
        {
            // in the largest print they all have room in; the list scrolls only where the smallest is too large
            var texts = f.Tips.Select(OppoRule.Told).ToList(); float z = 14, row = 0; for (; ; z -= 0.5f) { row = Math.Max(Math.Min(60, room / n), texts.Max(s => ReportPlan.High(ReportPlan.Lines(s, z, qw), z)) + 12); if (row * n <= room + 1 || z <= 12) break; }
            bool scrolls = row * n > room + 1; var into = scrolls ? t.Add(new Bx { Y = HeadH, W = iw, H = room, Scrolls = true, Sig = "tips" }) : t; float y0 = scrolls ? 0 : HeadH, md = row / 2, fd = Math.Min(38, row - 6);
            for (int i = 0; i < n; i++)
            {
                var q = f.Tips[i]; var r = into.Add(new Bx { Y = y0 + i * row, W = iw, H = row }); if (i > 0) Hair(r, 0, 0, iw, 0.09f); r.Add(new Bx { X = 14, Y = md - fd / 2, W = fd, H = fd, Face = q.Man?.Who ?? q.P }); float lh = ReportPlan.High(ReportPlan.Lines(texts[i], z, qw), z); r.Add(new Bx { X = say, Y = md - lh / 2, W = qw, H = lh, Text = texts[i], Size = z, Ink = q.Done ? Soft : White, Wrap = true, Mid = true });
                if (q.Man?.M is { } man) r.Add(new Bx { X = 6, W = iw - 92, H = row, Round = 5, Do = "man:" + man.Id, Lit = true }); if (q.Done) MatchDayPlan.Tick(r, iw - 52, md - 9, 18, 0x6FE0A2); else Button(r, iw - 78, md - 16, 64, 32, "Do it", q.Left ? null : "tip:" + i, true);
            }
        }
        bool some = f.Men.Exists(m => m.Any); Button(t, 14, high - 92, iw - 28, 34, n == 0 ? "Nothing to do" : left == 0 ? "All done" : left == n ? $"Do all {left}" : left == 1 ? "Do the one that is left" : $"Do the {left} that are left", left > 0 ? "tips" : null, left > 0); Button(t, 14, high - 50, iw - 28, 34, "Clear all instructions", some ? "clear" : null, false); return t;
    }
}
