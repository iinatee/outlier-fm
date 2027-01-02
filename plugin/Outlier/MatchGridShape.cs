using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

// Beside FM's pitch on Tactics in a match (owner 24 Dec 2026 15:00: "The switch between team shape and instructions is really not clean. I don't want to have to
// constantly change between windows to get a feel of what's happening"; 15:52 "Build it as drawn"): every instruction of both sides of the game, the match itself,
// your team and its pitches, and the bench to bring on from. FM's pitch, the row over it and the bar with Undo and Confirm stay FM's (MatchShape.cs, which puts
// this on the screen and does what is pressed); without room for it, or with the setting off, the page of 0.22 (MatchShapePlan.cs) stands there.
internal static partial class MatchGrid
{
    internal static readonly string[] ShapeParts = { "orders", "in", "out", "dugout", "work", "mom", "stats", "events", "own", "worth", "net", "shots", "heat", "seats", "menu" };
    internal const float BenchH = 68, ShapeW = 1180, ShapeH = 600;
    internal static bool ShapeFits(float w, float h) => w >= ShapeW && h >= ShapeH;

    // Two pitches of FM's leave less room: then the match's own column goes, the rest stays
    internal static (float X, float Y, float W, float H)? ShapeAt(ShapeFacts s, string key, float w, float h)
    {
        if (Blocks(w)) return BlocksAt(key, w, h); bool all = false; float cw = all ? R(Math.Min(330, w * 0.195f)) : R(Math.Min(320, w * 0.265f)), mw = all ? R(Math.Min(300, w * 0.18f)) : 0, up = h - BenchH - Gap, a = cw + Gap, m = 2 * a, o = m + (all ? mw + Gap : 0), ow = w - o;
        float line = RowOf(up - 2 - HeadH - 6), outH = R(2 + HeadH + 6 + 12 * line), workH = R(HeadH + 4 * 23 + 8), dugY = outH + Gap, momH = R(up * 0.215f), stH = R(up * 0.475f), wh = 62, teamH = R(up * 0.5f), py = teamH + 2 * Gap + wh, ph = up - py; int n = ow >= 620 ? 3 : 2; float pw = (ow - (n - 1) * Gap) / n;
        return key switch
        {
            "in" => (0, 0, cw, up), "out" => (a, 0, cw, outH), "dugout" => (a, dugY, cw, up - dugY - workH - Gap), "work" => (a, up - workH, cw, workH),
            "mom" when all => (m, 0, mw, momH), "stats" when all => (m, momH + Gap, mw, stH), "events" when all => (m, momH + stH + 2 * Gap, mw, up - momH - stH - 2 * Gap),
            "own" => (o, 0, ow, teamH), "worth" => (o, teamH + Gap, ow, wh), "net" => (o, py, pw, ph), "heat" => (o + pw + Gap, py, pw, ph), "shots" when n == 3 => (o + 2 * (pw + Gap), py, pw, ph),
            "seats" => (0, h - BenchH, w, BenchH), "menu" => (0, 0, w, h), _ => null
        };
    }

    // His page: over the instructions, right beside the bench and the pitch (owner 24 Dec 21:04: "Have it hover over team instructions next to the bench"); without
    // the three blocks at the right edge, over your team and the pitches
    internal static (float X, float Y, float W, float H) ShapeCard(float w, float h, bool home) { if (Blocks(w)) return BlocksAt("orders", w, h).Value; float o = ShapeAt(null, "own", w, h)?.X ?? w / 2, cw = Math.Min(660, w - o); return (w - cw, 0, cw, h); }
    internal static Bx ShapePage(ShapeFacts s, StageFacts f, float w, float h) { var page = new Bx { W = w, H = h }; foreach (string k in ShapeParts) if (ShapePart(s, f, k, w, h) is { } t) page.Add(t); return page; }
    internal static Bx ShapePart(ShapeFacts s, StageFacts f, string key, float w, float h)
    {
        if (ShapeAt(s, key, w, h) is not { } at) return null; var (x, y, a, b) = at; var page = new Bx { W = w, H = h, Kids = new() }; string side = s.Home ? "h" : "a"; var picked = s.Picked >= 0 ? s.Of(s.Picked) : null;
        if (Blocks(w)) switch (key)
        {
            case "orders": { var t = Panel(page, key, x, y, a, b); t.Add(new Bx { X = R(a / 2) - 1, W = 1, H = b - 2, Fill = Olr.Action }); return t; }
            case "in": case "out": Orders(page, f, key == "in", x, y, a, b, h); return page.Kids[^1];
            case "seats": Benched(page, s, f, x, y, a, b, picked); return page.Kids[^1];
            case "worth": WorthIt(page, s, x, y, a, b, picked); return page.Kids[^1];
            case "heat": Maps(page, f, side, x, y, a, b); page.Kids[^1].Key = key; return page.Kids[^1];
            case "dugout": case "work": if (key == "work") Working(page, s, f, x, y, a, b); else Advice(page, f, x, y, a, b); { var t = page.Kids[^1]; t.Key = key; t.Fill = t.Edge = null; t.Kids.Insert(0, new Bx { X = 8, W = a - 16, H = 1, Fill = Rule }); return t; }
        }
        switch (key)
        {
            case "in": case "out":
            {
                bool ball = key == "in"; var t = Panel(page, key, x, y, a, b); t.Add(new Bx { X = 7, Y = 6, W = a - 16, H = HeadH - 6, Fill = ball ? InFill : OutFill, Round = 4 }); T(t, 16, 9, a - 40, ball ? "In Possession" : "Out of Possession", 14.5f, White);
                Column(t, f, ball, HeadH + 4, a - 2, RowOf(h - BenchH - Gap - 2 - HeadH - 6)); break;
            }
            case "dugout": Advice(page, f, x, y, a, b); page.Kids[^1].Key = key; break;
            case "work": Working(page, s, f, x, y, a, b); break;
            case "mom": case "stats": case "events": Draw(page, f, key, x, y, a, b); break;
            case "net": case "shots": case "heat": Draw(page, f, side + key, x, y, a, b); page.Kids[^1].Key = key; break;
            case "own": if (f.Grid.Roles) Roles(page, s, f, x, y, a, b, picked); else Team(page, f, side + "team", s.Home, x, y, a, b, m => Act(s, picked, m), m => Hue(s, picked, m)); page.Kids[^1].Key = key; break;
            case "worth": Worth(page, s, x, y, a, b, picked); break;
            case "seats": Seated(page, s, f, x, y, a, b, picked); break;
            default: return ShapeMenu(s, f, w, h);
        }
        return page.Kids[^1];
    }

    // A press on one of the eleven: his page, or with a substitute chosen the change of the two
    private static string Act(ShapeFacts s, ShapeMan picked, NowMan m) => picked is { On: false } ? $"swap:{m.No}:{picked.No}" : "man:" + m.Id;
    private static uint? Hue(ShapeFacts s, ShapeMan picked, NowMan m) => s.Of(m.No) is not { } q ? null : ShapeRule.Changes(s).Any(c => c.Off == q) || picked == q ? Olr.Bad : picked is { On: false } && ShapeRule.Fits(picked, q) ? Olr.Good : null;

    // ---- the bench -------------------------------------------------------------------------------------------------------------------------------------------------

    private static void Seated(Bx page, ShapeFacts s, StageFacts f, float x, float y, float w, float h, ShapeMan picked)
    {
        var t = Panel(page, "seats", x, y, w, h); var l = ShapeRule.Bench(s); var swaps = ShapeRule.Changes(s); bool choose = picked is { On: true };
        Bench(t, f, w - 2, h - 2, false, l.Select(m => m.M).ToList(), m => choose ? $"swap:{picked.No}:{m.No}" : "man:" + m.Id, m => s.Of(m.No) is not { } q ? null : swaps.Any(c => c.On == q) || picked == q || choose && !q.Out && ShapeRule.Fits(q, picked) ? Olr.Good : null);
    }
    // Whose place is there: one of the eleven in your table, or one on the bench. What a drag onto FM's pitch begins with
    internal static (ShapeMan Man, bool Bench)? ShapeMan(ShapeFacts s, StageFacts f, float x, float y, float w, float h)
    {
        if (Blocks(w) && ShapeAt(s, "seats", w, h) is { } q8 && x >= q8.X && x < q8.X + q8.W) { var l = Seating(s); int i = (int)MathF.Floor((y - q8.Y - 1 - HeadH - LeftH) / SeatH(l.Count, q8.H)); return i < 0 || i >= l.Count ? null : (l[i], true); }
        if (!Blocks(w) && ShapeAt(s, "seats", w, h) is { } b && y >= b.Y && y < b.Y + b.H) { var l = ShapeRule.Bench(s); var (cols, rows, cw, rh) = Seats(l.Count, b.W - 2, b.H - 2); int c = (int)MathF.Floor((x - 1 - BenchLab) / cw), r = (int)MathF.Floor((y - b.Y - 1) / rh), i = r * cols + c; return x < 1 + BenchLab || c >= cols || r < 0 || r >= rows || i >= l.Count ? null : (l[i], true); }
        if (ShapeAt(s, "own", w, h) is { } o && x >= o.X && x < o.X + o.W && y >= o.Y + 1 + TeamTop) { int i = (int)MathF.Floor((y - o.Y - 1 - TeamTop) / TeamRow(o.H)); var men = f.Now.Of(s.Home).Men; return i < men.Count && i < 11 && s.Of(men[i].No) is { } q ? (q, false) : null; } return null;
    }

    // ---- what your team is told besides ------------------------------------------------------------------------------------------------------------------------------

    private static void Working(Bx page, ShapeFacts s, StageFacts f, float x, float y, float w, float h)
    {
        var t = Panel(page, "work", x, y, w, h, "Active instructions"); if (!s.Known) return; const float at = 98; var (up, down) = SetRule.Leaning(f.Set); float iw = w - 2, room = iw - at - 12; int i = 0; var (tweaks, more) = MatchShapePlan.Listed(s.Tweaks, room, 12); if (more > 0) tweaks += $", {more} more"; if (tweaks == "") tweaks = s.TweakN > 0 ? $"{s.TweakN} active" : "None";
        foreach (var (what, v) in new[] { ("Mentality", s.Mentality + (s.Bolder > 0 ? ", more attacking than at kick-off" : s.Bolder < 0 ? ", more defensive than at kick-off" : "")), ("Tweaks", tweaks), ("Last shout", s.Shout == "" ? "None" : s.Shout), ("Instructions", f.Set.Count == SetRule.All.Length ? $"{up.Count} attacking, {down.Count} defensive" : "-") }) { float ry = HeadH + 1 + i++ * 23; T(t, 12, ry, at - 14, what, 13, Soft); ReportPlan.Fit(t, at, ry, room, ShapeRule.Within(v, room, 11), 13, Ink, false, 1); if (what == "Instructions" && up.Count + down.Count > 0) t.Add(new Bx { X = 6, Y = ry - 1, W = iw - 12, H = 21, Lit = true, TipTitle = "Instructions", Tip = up.Select(q => (q, "Attacking")).Concat(down.Select(q => (q, "Defensive"))).ToList() }); }
    }

    // Whom to change, as many as there is room for next to each other
    private static void Worth(Bx page, ShapeFacts s, float x, float y, float w, float h, ShapeMan picked)
    {
        var t = Panel(page, "worth", x, y, w, h); float iw = w - 2, ih = h - 2; T(t, 12, 9, 80, "Suggested", 12, Title); T(t, 12, 29, 80, "changes", 12, Title); const float lab = 82; int n = iw >= 640 ? 2 : 1; var l = ShapeRule.Worth(s, n); float cw = (iw - lab) / n;
        if (picked != null) { ReportPlan.Fit(t, lab, ih / 2 - 10, iw - lab - 12, picked.On ? $"Select who comes on for {picked.M.Says}, on the bench below" : $"Select who goes off for {picked.M.Says}, in the table above", 14, White); return; }
        if (l.Count == 0) { ReportPlan.Fit(t, lab, ih / 2 - 10, iw - lab - 12, !s.Known ? "" : s.Subs == 0 ? "No changes left" : s.Men.Find(m => m.On && m.M.Hurt) is { } hurt ? $"{hurt.M.Says} is injured, no substitutes available" : "No suggestions. Drag a player onto the bench, or from it, to substitute", 13, Soft); return; }
        for (int i = 0; i < l.Count; i++)
        {
            var q = l[i]; var r = t.Add(new Bx { X = lab + i * cw, W = cw, H = ih }); Up(r, 0, ih); float nw = cw - 78; Line(8, q.On, "On", Good, ShapeRule.Offer(q.On, q.Off)); Line(30, q.Off, "Off", Olr.BadText, ShapeRule.Why(q.Off));
            if (q.Waits) T(r, cw - 70, ih / 2 - 9.5f, 62, "Waiting", 13, Good, false, 0); else Press(r, cw - 64, ih / 2 - 14, "Swap", $"swap:{q.Off.No}:{q.On.No}", true, 28, 54);
            void Line(float ly, ShapeMan m, string how, uint c, string why) { T(r, 10, ly, 26, how, 12.5f, c); float mw = Math.Min(Room(m.M.Says, 13.5f), (nw - 36) * 0.55f); Called(r, 38, ly + 10, mw, m.M.Says, 13.5f, White); float room = nw - 36 - mw - 10; if (room > 24) ReportPlan.Fit(r, 38 + mw + 8, ly, room, ShapeRule.Within(why, room, 11), 12.5f, Grey); }
        }
    }

    // ---- your team by its roles: what the page of 0.22 had in its list ------------------------------------------------------------------------------------------------

    private static float RoleW(float iw) => iw < 600 ? 58 : 70; private static float RoleGap(float iw) => iw < 600 ? 3 : 5;
    // after the columns every view has: position, player, role (MatchGrid.Team)
    private static float RoleX(float iw) => 62 + FaceIn + FaceIcon + 7 + WhoW(iw) + (iw < 600 ? 4 : 8);
    private static void Roles(Bx page, ShapeFacts s, StageFacts f, float x, float y, float w, float h, ShapeMan picked)
    {
        var side = f.Now.Of(s.Home); var t = Panel(page, "own", x, y, w, h); float iw = w - 2, rh = TeamRow(h), right = iw - 8; const float hh = 40, pw = 152; Block(t, f, s.Home, 58, hh, 31, iw - pw - 70); var (name, z) = HomePlan.Name(side.Team, iw - 58 - 24 - pw, 20); HomePlan.Big(t, 70, 18.5f - z * 0.7f, iw - 58 - 24 - pw, name, z); Pick(t, iw - pw - 8, 5.5f, pw, 26, RolesName, "menu:own");
        float nx = 62 + FaceIn, roleX = RoleX(iw), rw = RoleW(iw), rg = RoleGap(iw), at0 = roleX - (iw < 600 ? 4 : 8), cx = roleX + 2 * (rw + rg) + 4, sx = right - 48, bar = sx - cx - 92 < 96 ? 0 : 42, mx = cx + (bar > 0 ? 50 : 40) + bar; bool stands = sx - mx > 250; float mw = stands ? 104 : sx - mx - 6, wx = mx + mw + 8;
        foreach (var (hx, s1) in new[] { (roleX, "With ball"), (roleX + rw + rg, "Without") }) T(t, hx, hh + 3, 90, s1, 12, Grey); T(t, nx, hh + 3, 80, "Player", 12.5f, Grey); T(t, at0 - RoleIn, hh + 3, RoleIn, "Role", 12.5f, Grey, false, 1); T(t, cx, hh + 3, mx - cx - 4, Wide("Condition", 12.5f) <= mx - cx - 4 ? "Condition" : "Fit", 12.5f, Grey); T(t, mx, hh + 3, mw, Wide("Body language", 12.5f) <= mw ? "Body language" : "Mood", 12.5f, Grey); if (stands) T(t, wx, hh + 3, 150, "Key stats", 12.5f, Grey); T(t, right - 48, hh + 3, 54, "Rating", 12.5f, Grey, false, 0);
        var all = MatchStage.On(f.Now).ToList();
        for (int i = 0; i < side.Men.Count && i < 11; i++)
        {
            var m = side.Men[i]; var q = s.Of(m.No); uint? hue = Hue(s, picked, m); var r = t.Add(new Bx { Y = TeamTop + i * rh, W = iw, H = rh, Do = Act(s, picked, m), Lit = true, Fill = hue ?? (Bad(m) ? Olr.Harm : White), FillA = hue != null ? 0.24f : Bad(m) ? HarmA : i % 2 == 0 ? 0.022f : 0, Live = "row" + i }); float mid = rh / 2, fh = Math.Min(24, rh - 2); Spot(r, 8, mid, 48, m.Pos, Math.Min(20, rh - 4)); Portrait(r, 62, mid, Math.Min(FaceD, rh - 1), m.P);
            if (q != null) foreach (bool ball in new[] { true, false }) { string role = ball ? q.With : q.Without; if (role == "") continue; bool can = ball ? s.RolesWith : s.RolesWithout; Pick(r, roleX + (ball ? 0 : rw + rg), mid - fh / 2, rw, fh, role, can ? $"role:{(ball ? 1 : 0)}:{m.No}" : null, 12.5f); }
            Icon(r, nx, mid, m.P); var marks = Signs(m); if (m.Role != "") T(r, at0 - RoleIn, mid - 9, RoleIn, m.Role, 12.5f, Soft, false, 1); float room = at0 - RoleIn - nx - FaceIcon - 7; Leave(marks, m, 0, had => room - had >= Math.Min(60, Room(m.Says, Body))); float nw = Math.Min(room - marks.Sum(k => k.W + 4), Room(m.Says, Body)); Called(r, nx + FaceIcon + 5, mid, nw, m.Says, Body); float at = nx + FaceIcon + 9 + nw; foreach (var k in marks) { k.X = at; k.Y = mid - k.H / 2; r.Add(k); at += k.W + 4; }
            if (m.Fit > 0) { float v = (float)Math.Min(100, m.Fit); T(r, cx, mid - 9.5f, 38, $"{v:0}%", 13, Ink).Live = "ft" + i; if (bar > 0) r.Add(new Bx { X = cx + 38, Y = mid - 2, W = bar, H = 4, Fill = Olr.Rule, Round = 2 }); if (bar > 0) r.Add(new Bx { X = cx + 38, Y = mid - 2, W = bar * v / 100, H = 4, Fill = Condition(v), Round = 2, Live = "fb" + i }); }
            if (m.Mood != "") ReportPlan.Fit(r, mx, mid - 9.5f, mw, ShapeRule.Within(Wide(m.Mood, 11.5f) > mw ? MoodBrief(m.Mood) : m.Mood, mw, 11), 13, Mind(m)).Live = "md" + i;
            if (stands) { string st = ShapeRule.Stands(m, all).Text; if (st != "") ReportPlan.Fit(r, wx, mid - 9.5f, sx - wx - 6, ShapeRule.Within(st, sx - wx - 6, 11.5f), 12.5f, Soft); } Rating(r, right, mid, m.Rating, "mark" + i);
        }
        if (side.Men.Count == 0) Nothing(t, w, h, "Loading");
    }
    private static string MoodBrief(string s) => s.StartsWith("Looks ", StringComparison.Ordinal) && s.Length > 6 ? char.ToUpperInvariant(s[6]) + s[7..] : MatchShapePlan.Brief(s);
    internal const string RolesName = "Roles and condition";
    // Where the field of a man's role stands: FM's own list of roles is opened there
    internal static (float X, float Y, float W, float H)? RoleField(ShapeFacts s, StageFacts f, int no, bool ball, float w, float h)
    {
        int i = f.Now.Of(s.Home).Men.FindIndex(m => m.No == no); if (i < 0 || !f.Grid.Roles || ShapeAt(s, "own", w, h) is not { } o) return null; float rh = TeamRow(o.H), fh = Math.Min(24, rh - 2); return (o.X + 1 + RoleX(o.W - 2) + (ball ? 0 : RoleW(o.W - 2) + RoleGap(o.W - 2)), o.Y + 1 + TeamTop + i * rh + (rh - fh) / 2, RoleW(o.W - 2), fh);
    }

    // ---- the list that is open -----------------------------------------------------------------------------------------------------------------------------------------

    // Your table's: its first line is the roles, the others are those of the match page
    private static Bx ShapeMenu(ShapeFacts s, StageFacts f, float w, float h)
    {
        var g = f.Grid; string mine = s.Home ? "hteam" : "ateam"; int side = s.Home ? 0 : 1;
        if (g.Menu == "own" || g.Menu == mine) { if (ShapeAt(s, "own", w, h) is not { } o) return null; return Lists(w, h, o.X + o.W - 190, o.Y + 36, 180, Sets.Select(q => q.Name).Append(RolesName).ToList(), g.Roles ? Sets.Length : g.Set[side], $"set:{side}:"); }
        if (Ins(f) is not { } i || ShapeAt(s, SetRule.All[i].In ? "in" : "out", w, h) is not { } c) return null; if (Blocks(w)) { var (bx, by, bw, bh) = Order(i, OrderTop, c.W, OrderRow(h)); return Lists(w, h, c.X + 1 + bx, c.Y + 1 + by + bh + 2, bw, SetRule.Choices(i, f.Set[i]), f.Set[i].At, $"choose:{i}:", bh, SetRule.Loads(i, f.Set[i])); } float rh = RowOf(h - BenchH - Gap - 2 - HeadH - 6); var (x, y, fw, fh) = FieldAt(i, HeadH + 4, c.W - 2, rh);
        return Lists(w, h, c.X + 1 + x, c.Y + 1 + y + fh, fw, SetRule.Choices(i, f.Set[i]), f.Set[i].At, $"choose:{i}:", fh, SetRule.Loads(i, f.Set[i]));
    }
}
