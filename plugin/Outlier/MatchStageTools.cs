using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

// Tactics, Penalties and Opposition Instructions during a match in the style and at the size of the pages outside one (Nathan 24 Dec 2026 01:57: "Why is this
// so zoomed out, and untidy"; "The scale of the UI should be the same as the out of match menus"). What they say is ShapeFacts, PenFacts and OppoFacts, as before.
internal static partial class MatchStage
{
    private const float FootH = 58;
    private static float Under(float h) => h - Foot - FootH - Gap;            // where the tiles over the foot bar end

    // Cancel, Undo and Confirm, with what waits in words
    private static void Feet(Bx page, float w, float h, string count, string who)
    {
        float iw = w - 2 * Side - 2; var t = page.Add(new Bx { Key = "foot", X = Side, Y = h - Foot - FootH, W = iw + 2, H = FootH, Fill = Tile, Edge = Edge, Round = 8 }); bool any = count != "";
        float cw = any ? Wide(count, 15, true) + 10 : 0; if (any) { t.Add(new Bx { X = 16, Y = FootH / 2 - 6, W = 9, H = 9, Fill = Amber, Round = 4.5f }); T(t, 36, FootH / 2 - 12, cw, count, 15, White, true); }
        T(t, any ? 42 + cw : 16, FootH / 2 - 11.5f, iw - 520 - cw, any ? who : "Nothing waiting", 14, Soft); float by = (FootH - 2 - 36) / 2;
        MatchDayPlan.Press(t, iw - 12 - 170, by, 170, 36, "Confirm changes", "ok", any); MatchDayPlan.Press(t, iw - 12 - 170 - 8 - 84, by, 84, 36, "Undo", "undo", false); MatchDayPlan.Press(t, iw - 12 - 170 - 16 - 84 - 92, by, 92, 36, "Cancel", "cancel", false);
    }

    private static void Bar(Bx r, float x, float mid, float w, double v, double of, uint ink) { r.Add(new Bx { X = x, Y = mid - 3.5f, W = w, H = 7, Fill = Track, Round = 3.5f }); if (v > 0) r.Add(new Bx { X = x, Y = mid - 3.5f, W = Math.Max(7, w * (float)Math.Min(1, v / of)), H = 7, Fill = ink, Round = 3.5f }); }
    private static void Fitness(Bx r, float x, float mid, double fit) { uint ink = MatchShapePlan.FitInk(fit); Bar(r, x, mid, 70, fit, 100, ink); T(r, x + 76, mid - 10, 46, $"{fit:0}%", 14, ink, true, 1); }
    private static Bx Row(Bx t, float y, float w, float h, int i, uint? tint = null, string act = null) { var r = t.Add(new Bx { Y = y, W = w, H = h }); if (tint is { } c) { r.Fill = c; r.FillA = 0.2f; r.Add(new Bx { W = 3, H = h, Fill = c }); } else if (i % 2 == 0) { r.Fill = White; r.FillA = 0.022f; } if (act != null) { r.Do = act; r.Lit = true; } return r; }
    private static float Picker(Bx p, float x, float mid, float w, string what, string value, string act, bool set = true)
    {
        var b = p.Add(new Bx { X = x, Y = mid - 14, W = w, H = 28, Fill = set ? 0x24344Au : 0x1A222D, Edge = set ? 0x4A6788u : 0x344253, Round = 5, Do = act, Lit = true }); float q = what == "" ? 0 : Wide(what, 13) + 6;
        if (q > 0) T(b, 9, 4, q, what, 13, Soft); ReportPlan.Fit(b, 9 + q, 3.5f, w - q - 30, value, 13.5f, set ? White : Soft, set); b.Add(new Bx { X = w - 20, Y = 10, W = 10, H = 7, Sig = "v", Draw = z => z.Path(new[] { 1f, 1f, 5f, 5.5f, 9f, 1f }, Soft, 1, 1.6f) }); return x + w + 8;
    }
    private static float PickW(string what, string value) => Wide(what, 13) + (what == "" ? 0 : 6) + Wide(value, 13.5f, true) + 38;
    private static string Pos(NowMan m) => NowRule.Place(m.Pos);

    // An eleven standing on a pitch, attacking up or down: picture, mark, what stands under it and the name
    private static void Standing(Bx b, IReadOnlyList<NowMan> men, float w, float h, bool down, uint ring, Func<NowMan, (string A, string B)> roles, Func<NowMan, uint> rim, Func<NowMan, List<string>> tags, string act)
    {
        var at = Spots.Place(men.Select(m => m.Pos).ToList()); const float d = 50, lw = 116, roleH = 19, nameH = 23, tall = d - 4 + roleH + nameH;
        // the lines as far apart as they need, the men in one beside each other
        var lines = Enumerable.Range(0, men.Count).GroupBy(i => Spots.Line(men[i].Pos).Row).OrderBy(g => g.Key).ToList(); var ys = new float[lines.Count]; float lo = 14, hi = h - 14 - tall - (tags == null ? 0 : 20);
        for (int l = 0; l < lines.Count; l++) ys[l] = lo + (hi - lo) * l / Math.Max(1, lines.Count - 1);
        for (int l = 0; l < lines.Count; l++)
        {
            var row = lines[l].OrderBy(i => at[i].X).ToList(); int c = row.Count; float gap = Math.Min(c > 1 ? (w - 16 - lw) / (c - 1) : 0, c == 2 ? lw + 26 : lw + 16);
            bool wide = c >= 4 || row.Any(i => Spots.Line(men[i].Pos).Row == 2);
            for (int j = 0; j < c; j++)
            {
                var m = men[row[j]]; float x = c == 1 ? w / 2 : wide ? 8 + lw / 2 + (w - 16 - lw) * j / (c - 1) : w / 2 + (j - (c - 1) / 2f) * gap, y = R(down ? ys[l] : hi + lo - ys[l]); if (down) x = w - x;
                HomePlan.Ringed(b, R(x - d / 2), y, d, m.P, rim?.Invoke(m) ?? ring, 2); Rated(b, R(x + d / 2 + 2), y + 14, m, 16);
                float px = R(x - d / 2 - 4); foreach (var k in MatchNowPlan.Marks(m)) { px -= k.W; k.X = px; k.Y = y + 24 - k.H / 2; b.Add(k); px -= 4; }
                float ly = y + d - 4, lx = R(x - lw / 2); var (ra, rb) = roles(m); uint pos = Spots.Colour(m.Pos); var p = b.Add(new Bx { X = lx, Y = ly, W = lw, H = roleH + nameH, Fill = Dark, Round = 5 });
                p.Add(new Bx { W = lw, H = roleH, Fill = pos, Round = 5 }); p.Add(new Bx { Y = 6, W = lw, H = roleH - 6, Fill = pos });
                if (rb == "") T(p, 0, 1.5f, lw, ra, 12, White, true, 0); else { T(p, 0, 1.5f, lw / 2, ra, 12, White, true, 0); T(p, lw / 2, 1.5f, lw / 2, rb, 12, White, true, 0); p.Add(new Bx { X = lw / 2, Y = 3, W = 1, H = roleH - 6, Fill = Dark, FillA = 0.6f }); }
                float z = 13; while (z > 9 && Wide(m.Says, z, true) + FaceIcon + 12 > lw) z -= 0.5f; float nw = Wide(m.Says, z, true), nx = Math.Max(4, (lw - nw - FaceIcon - 4) / 2);
                p.Add(new Bx { X = nx, Y = roleH + 0.5f, W = FaceIcon, H = 22, Icon = m.P }); T(p, nx + FaceIcon + 4, roleH + nameH / 2 - z * 0.7f, nw + 3, m.Says, z, White, true);
                b.Add(new Bx { X = lx, Y = y, W = lw, H = tall, Round = 6, Do = act + m.Id, Lit = true });
                if (tags?.Invoke(m) is { Count: > 0 } l2) { float tw = l2.Sum(s => Wide(s, 11, true) + 10) + (l2.Count - 1) * 3, tx = x - tw / 2; foreach (string s in l2) { float q = Wide(s, 11, true) + 10; var g = b.Add(new Bx { X = tx, Y = y + tall + 3, W = q, H = 17, Fill = 0x9DC3F0, Round = 4 }); T(g, 0, 0.8f, q, s, 11, Dark, true, 0); tx += q + 3; } }
            }
        }
    }
    private static Bx Grass(Bx t, float w, float h, float top) { var b = t.Add(new Bx { Y = top, W = w, H = h, Sig = "grass" }); b.Draw = p => MatchDayPlan.Grass(p, w, h, true); return b; }

    // ---- Tactics -----------------------------------------------------------------------------------------------------------------------------------------------

    internal static Bx Tactics(ShapeFacts s, StageFacts f, float w, float h)
    {
        var page = new Bx { W = w, H = h }; var n = f.Now; bool us = n.OursHome; uint c = Mark(n, us); const float bar = 64, pw = 516, rw = 420; float iw = w - 2 * Side - 2;
        // the tactic, as over the pitch outside a match
        var t = page.Add(new Bx { Key = "bar", X = Side, Y = Top, W = iw + 2, H = bar, Fill = Ground, Edge = Edge, Round = 8 }); HomePlan.Sides(t, iw, bar - 2, f.Side(us), null, iw * 0.3f, true); float mid = (bar - 2) / 2;
        t.Add(new Bx { X = 14, Y = mid - 23, W = 46, H = 46, Badge = n.Of(us).Team }); float x = 74;
        foreach (var (what, v) in new[] { ("Tactic", "Roda 5-2-2-1 Europe"), ("Style", "Custom"), ("Mentality", s.Mentality) }) x = Picker(t, x, mid, PickW(what, v), what, v, "fm:" + what);
        x += 16; foreach (var (name, on) in new[] { ("Team shape", true), ("Team instructions", false) }) { float q = Wide(name, 15, on) + 14; T(t, x, mid - 10.5f, q, name, 15, on ? White : Soft, on).Do = "tab"; if (on) t.Add(new Bx { X = x, Y = bar - 5, W = q - 10, H = 3, Fill = c }); x += q + 10; }
        float right = iw - 16; foreach (var (what, v, ink) in new[] { ("Effectiveness", "Very good", 0x4BD07Cu), ("Understanding", "Good", 0xB9D24Bu), ("Complexity", "43%", 0xF9B52Bu), ("Intensity", "Very high", 0xF0686Bu) }) { float vw = Wide(v, 14, true) + 2, q = Wide(what, 13.5f) + 11; right -= vw; T(t, right, mid - 10, vw, v, 14, ink, true); right -= q; T(t, right, mid - 9.5f, q, what, 13.5f, Soft); right -= 20; }

        float y = Top + bar + Gap, low = Under(h) - y; var swaps = ShapeRule.Changes(s);
        var p = TileAt(page, "shape", Side, y, pw, low, "Shape"); right = pw - 8; foreach (var (name, on) in new[] { ("Both", false), ("Without the ball", false), ("With the ball", false), ("Combined", true) }) right = Tab(p, right, name, on, "phase:" + name, c);
        var eleven = ShapeRule.Eleven(s); var order = n.Of(us).Men.ToList(); /* the match has a line from left to right, the list of the tactic does not */ Standing(Grass(p, pw - 2, low - 2 - HeadH, HeadH), eleven.Select(m => m.M).OrderBy(m => order.IndexOf(m)).ToList(), pw - 2, low - 2 - HeadH, false, c, m => s.Of(m.No) is { } q ? (q.With, q.Without) : ("", ""), m => swaps.Any(q => q.Off?.M == m) ? 0xF0686Bu : c, null, "man:");

        // the eleven, then the bench
        float tx = Side + pw + Gap, tw = w - Side - rw - Gap - tx, tiw = tw - 2; const float head = 25, rh = 33.5f; float th = HeadH + head + 11 * rh + 8; var e = TileAt(page, "eleven", tx, y, tw, th, "On the pitch"); HomePlan.Aside(e, tw, "On the pitch", "Press a player to see the match behind the rating");
        float role = 74, face = 260, name1 = 296, cond = 505, mark = 655, body = 730, says = 860;
        foreach (var (hx, hw, hs) in new[] { (16f, 60f, "Position"), (role + 10, 90f, "Roles"), (face, 100f, "Player"), (cond, 90f, "Condition"), (mark, 60f, "Rating"), (body, 110f, "Body language"), (says, 200f, "What stands out") }) T(e, hx, HeadH + 5, hw, hs, 12.5f, Mute);
        var all = ShapeRule.All(s);
        for (int i = 0; i < eleven.Count; i++)
        {
            var m = eleven[i]; var sw = swaps.FirstOrDefault(q => q.Off == m); bool off = sw.Off != null; var r = Row(e, HeadH + head + i * rh, tiw, rh, i, off ? 0xF0686Bu : null, "man:" + m.M.Id); float md = rh / 2; Pill(r, 14, md, 58, 23, Pos(m.M), Spots.Colour(m.M.Pos), 12.5f);
            Picker(r, role + 10, md, 76, "", m.With, "role:with:" + m.No); Picker(r, role + 92, md, 76, "", m.Without, "role:without:" + m.No); r.Add(new Bx { X = face, Y = md - 14, W = 28, H = 28, Face = m.M.P });
            float nx = name1; r.Add(new Bx { X = nx, Y = md - 11, W = FaceIcon, H = 22, Icon = m.M.P }); float nw = Wide(m.M.Says, 14.5f, true) + 3; T(r, nx + 21, md - 10.5f, nw, m.M.Says, 14.5f, White, true); nx += 27 + nw; foreach (var k in MatchNowPlan.Marks(m.M)) { k.X = nx; k.Y = md - k.H / 2; r.Add(k); nx += k.W + 4; }
            Fitness(r, cond, md, m.M.Fit); T(r, mark, md - 11, 44, m.M.Rating.ToString("0.0", Inv), 15.5f, RatingInk(m.M.Rating), true, 0); T(r, body, md - 10, 120, m.M.Mood, 14, MatchShapePlan.MoodInk(m.M.MoodLevel));
            var (st, bad) = ShapeRule.Stands(m.M, all); if (off) { st = $"Off for {sw.On.M.Says}"; bad = true; } ReportPlan.Fit(r, says, md - 10, tiw - says - 14, st == "" ? "-" : st, 14, off ? 0xFF9A9Du : bad ? Amber : st == "" ? Mute : Txt);
        }
        float by = y + th + Gap, bh = y + low - by; var bench = ShapeRule.Bench(s); var bt = TileAt(page, "bench", tx, by, tw, bh, "On the bench"); HomePlan.Aside(bt, tw, "On the bench", $"{s.Subs} changes and {s.Stops} stoppages left"); int rows = (bench.Count + 1) / 2; float cw = tiw / 2, br = (bh - 2 - HeadH - 6) / Math.Max(rows, 5);
        for (int i = 0; i < bench.Count; i++)
        {
            var m = bench[i]; var sw = swaps.FirstOrDefault(q => q.On == m); bool on = sw.On != null; var r = bt.Add(new Bx { X = i / rows * cw, Y = HeadH + 3 + i % rows * br, W = cw, H = br, Do = "man:" + m.M.Id, Lit = true }); if (on) { r.Fill = 0x2FBF71; r.FillA = 0.2f; } else if (i % rows % 2 == 0) { r.Fill = White; r.FillA = 0.022f; } float md = br / 2;
            if (i >= rows) r.Add(new Bx { W = 1, H = br, Fill = Line, FillA = 0.1f }); float fd = Math.Min(28, br - 4);
            r.Add(new Bx { X = 14, Y = md - fd / 2, W = fd, H = fd, Face = m.M.P }); Name(r, 50, md - 10, 150, m.M, 14); if (m.M.Hurt) ReportPlan.Cross(r, 50 + 26 + Wide(m.M.Says, 14, true), md - 7, 14, Amber); Fitness(r, 200, md, m.M.Fit); T(r, 338, md - 10, 44, m.Season.ToString("0.00", Inv), 14, RatingInk(m.Season), true, 1);
            ReportPlan.Fit(r, 398, md - 9.5f, cw - 408, on ? $"On for {sw.Off?.M.Says}" : m.M.Hurt ? "Carries a knock" : m.Plays, 13.5f, on ? 0x6FE0A2u : m.M.Hurt ? Amber : Soft, on);
        }

        // at the right: whom to change, what is at work, how they are
        float rx = w - Side - rw, riw = rw - 2, ry = y; var worth = ShapeRule.Worth(s, 3); const float wh = 72; float hh = HeadH + Math.Max(1, worth.Count) * wh + 2; var v2 = TileAt(page, "worth", rx, ry, rw, hh, "Worth a change");
        for (int i = 0; i < worth.Count; i++)
        {
            var q = worth[i]; var r = v2.Add(new Bx { Y = HeadH + i * wh, W = riw, H = wh }); if (i > 0) Hair(r, 0, 0, riw, 0.09f); HomePlan.Ringed(r, 14, 13, 46, q.Off.M.P, 0xF0686B, 2); Name(r, 68, 16, 106, q.Off.M, 14); ReportPlan.Fit(r, 68, 37, 104, ShapeRule.Why(q.Off), 12.5f, Soft);
            r.Add(new Bx { X = 180, Y = wh / 2 - 6, W = 16, H = 12, Sig = ">", Draw = z => { z.Line(0, 6, 14, 6, Soft, 1, 1.6f); z.Path(new[] { 9f, 1.5f, 14f, 6f, 9f, 10.5f }, Soft, 1, 1.6f); } });
            HomePlan.Ringed(r, 204, 13, 46, q.On.M.P, 0x2FBF71, 2); Name(r, 257, 16, 88, q.On.M, 14); ReportPlan.Fit(r, 257, 37, 84, ShapeRule.Offer(q.On, q.Off), 12.5f, Soft); if (q.Waits) T(r, riw - 74, wh / 2 - 9.5f, 62, "Waiting", 13.5f, 0x6FE0A2, true, 0); else MatchDayPlan.Press(r, riw - 76, wh / 2 - 16, 62, 32, "Swap", $"swap:{q.Off.No}:{q.On.No}", true);
        }
        ry += hh + Gap; const float ah = HeadH + 3 * 36 + 6; var wk = TileAt(page, "work", rx, ry, rw, ah, "At work now"); int g = 0; foreach (var (what, v) in new[] { ("Mentality", s.Mentality + (s.Bolder > 0 ? ", bolder than at kick-off" : "")), ("Tweaks", s.Tweaks.Count == 0 ? "None" : string.Join(", ", s.Tweaks)), ("Last shout", s.Shout == "" ? "None" : s.Shout) }) { if (g > 0) Hair(wk, 14, HeadH + 2 + g * 36, riw - 28, 0.09f); T(wk, 16, HeadH + 10 + g * 36, 100, what, 14, Soft); ReportPlan.Fit(wk, 120, HeadH + 9.5f + g++ * 36, riw - 136, v, 14.5f, White, true); }
        ry += ah + Gap; float oh = y + low - ry; string their = $"{n.Of(!us).Short} now"; var o = TileAt(page, "them", rx, ry, rw, oh, their); HomePlan.Aside(o, rw, their, n.Of(!us).Shape); var l4 = ShapeRule.Theirs(s); float or = (oh - 2 - HeadH - 50) / Math.Max(1, l4.Count);
        for (int i = 0; i < l4.Count; i++) { var m = l4[i]; var r = o.Add(new Bx { Y = HeadH + i * or, W = riw, H = or, Do = "man:" + m.Id, Lit = true }); if (i > 0) Hair(r, 0, 0, riw, 0.09f); float md = or / 2; r.Add(new Bx { X = 14, Y = md - 15, W = 30, H = 30, Face = m.P }); Name(r, 54, md - 10, 140, m, 14); string st = ShapeRule.Stands(m, all).Text; ReportPlan.Fit(r, 196, md - 9.5f, riw - 254, st == "" ? Pos(m) : st, 13.5f, Soft, false, 1); T(r, riw - 52, md - 11, 40, m.Rating.ToString("0.0", Inv), 15.5f, RatingInk(m.Rating), true, 1); }
        MatchDayPlan.Press(o, 14, oh - 45, riw - 28, 32, "Opposition instructions", "tool:oppo", false);
        var (count, who) = ShapeRule.Waiting(s); Feet(page, w, h, count, who); return page;
    }

    // ---- Penalties ---------------------------------------------------------------------------------------------------------------------------------------------

    internal static Bx Penalties(PenFacts s, StageFacts f, float w, float h)
    {
        var page = new Bx { W = w, H = h }; var n = f.Now; bool us = n.OursHome; uint c = Mark(n, us); float iw = w - 2 * Side - 2; const float bh = 164; var could = PenRule.Could(s); int now = PenRule.Now(s); var taker = now >= 0 ? s.Takers[now].Man : null; var keeper = PenRule.Keeper(s);
        // who would take it against whom
        var t = page.Add(new Bx { Key = "band", X = Side, Y = Top, W = iw + 2, H = bh, Fill = Ground, Edge = Edge, Round = 8 }); HomePlan.Sides(t, iw, bh - 2, f.Side(us), f.Side(!us), iw * 0.4f, true); const float d = 124; float ph = bh - 2;
        void Skill(Bx p, float x, float y, string what, double v) { float q = Wide(what, 13.5f) + 10; T(p, x, y, q, what, 13.5f, Soft); HomePlan.Big(p, x + q, y - 5, 34, double.IsNaN(v) ? "-" : v.ToString("0", Inv), 20, double.IsNaN(v) ? Soft : Scale.Band((float)(v / 20))); }
        void Man(NowMan m, bool left, string said, Action<Bx, float> more)
        {
            HomePlan.Ringed(t, left ? 28 : iw - 28 - d, (ph - d) / 2, d, m.P, Mark(n, left ? us : !us), 3); const float pw = 520; var p = HomePlan.Plate(t, left ? 28 + d + 18 : iw - 28 - d - 18 - pw, 18, pw, ph - 36); p.FillA = 0.78f; var (nm, z) = HomePlan.Name(m.P, pw - 40, 34); HomePlan.Big(p, 20, 8, pw - 40, nm, z, White, left ? (sbyte)-1 : (sbyte)1); T(p, 20, 59, pw - 40, said, 14, Soft, false, left ? (sbyte)-1 : (sbyte)1); more?.Invoke(p, 88);
        }
        if (taker != null) Man(taker.M, true, "Takes the next one, " + (taker.At.Season == "" ? "none taken this season" : $"{taker.At.Season} this season"), (p, y) => { Skill(p, 20, y, "Penalties", taker.At.Taking); Skill(p, 160, y, "Composure", taker.At.Calm); });
        if (keeper != null) Man(keeper, false, $"In goal for {n.Of(!us).Short}", (p, y) => T(p, 20, y, 480, PenRule.Today(s, keeper), 14, White, true, 1));
        HomePlan.Big(t, iw / 2 - 300, 44, 600, taker == null ? "Nobody chosen yet" : "Next penalty", 34, White, 0); if (taker == null) MatchDayPlan.Press(t, iw / 2 - 70, 100, 140, 34, "Quick pick", "quick", true); else T(t, iw / 2 - 300, 98, 600, "The first of your takers who is on the pitch", 14, Soft, false, 0);

        float y = Top + bh + Gap, low = Under(h) - y; const float lw = 640; float liw = lw - 2; const float rulesH = HeadH + 3 * 40 + 6; float orderH = low - rulesH - Gap; var o = TileAt(page, "takers", Side, y, lw, orderH, "Your takers"); HomePlan.Aside(o, lw, "Your takers", "In this order"); float tr = Math.Min(66, (orderH - 2 - HeadH) / Math.Max(5, s.Takers.Count + 1));
        for (int i = 0; i < s.Takers.Count; i++)
        {
            var k = s.Takers[i]; var r = Row(o, HeadH + i * tr, liw, tr, 1, i == now ? c : null); if (i > 0) Hair(r, 0, 0, liw, 0.09f); float md = tr / 2; HomePlan.Big(r, 14, md - 19, 34, (i + 1).ToString(Inv), 27, i == now ? White : Soft, 0); float fd = Math.Min(46, tr - 10); r.Add(new Bx { X = 60, Y = md - fd / 2, W = fd, H = fd, Face = k.P }); if (k.Man != null) Name(r, 118, md - 20, 160, k.Man.M, 15); T(r, 118, md + 1, 150, PenRule.Where(k), 13, Soft);
            Bar(r, 290, md, 60, k.At.Taking, 20, Scale.Band((float)(k.At.Taking / 20))); T(r, 354, md - 10.5f, 28, k.At.Taking.ToString("0"), 15, Scale.Band((float)(k.At.Taking / 20)), true, 1); Bar(r, 396, md, 60, k.At.Calm, 20, Scale.Band((float)(k.At.Calm / 20))); T(r, 460, md - 10.5f, 28, k.At.Calm.ToString("0"), 15, Scale.Band((float)(k.At.Calm / 20)), true, 1);
            float bx = liw - 14 - 3 * 34 - 2 * 5; for (int b = 0; b < 3; b++) { int kind = b; var q = r.Add(new Bx { X = bx + b * 39, Y = md - 16, W = 34, H = 32, Fill = 0x33475E, Edge = 0x4A5A6E, Round = 5, Do = new[] { "up:", "down:", "out:" }[b] + i, Lit = true }); q.Add(new Bx { X = 9, Y = 8, W = 14, H = 14, Sig = "b" + b, Draw = z => { if (kind == 2) { z.Line(2, 2, 12, 12, White, 1, 1.8f); z.Line(12, 2, 2, 12, White, 1, 1.8f); } else z.Path(kind == 0 ? new[] { 2f, 10f, 7f, 4f, 12f, 10f } : new[] { 2f, 4f, 7f, 10f, 12f, 4f }, White, 1, 1.8f); } }); }
        }
        { float ay = HeadH + s.Takers.Count * tr; Hair(o, 0, ay, liw, 0.09f); HomePlan.Big(o, 14, ay + tr / 2 - 19, 34, (s.Takers.Count + 1).ToString(Inv), 27, 0x5D6B7A, 0); T(o, 60, ay + tr / 2 - 10, 500, "Press Add beside a player", 14, Soft); }
        var ru = TileAt(page, "rules", Side, y + orderH + Gap, lw, rulesH, "When someone else takes it"); for (int i = 0; i < 3; i++) { float ry = HeadH + 2 + i * 40; if (i > 0) Hair(ru, 14, ry, liw - 28, 0.09f); T(ru, 16, ry + 10, liw - 100, PenRule.Rules[i], 14, Txt); bool on = s.Rules[i] == true; var q = ru.Add(new Bx { X = liw - 60, Y = ry + 9, W = 44, H = 22, Fill = on ? 0x3F7BC0u : 0x2A3543, Edge = on ? 0x6F9FD8u : 0x4A5A6E, Round = 11, Do = "rule:" + i, Lit = true }); q.Add(new Bx { X = on ? 23 : 2, Y = 2, W = 16, H = 16, Fill = on ? White : 0x9AA6B5u, Round = 8 }); }

        float mx = Side + lw + Gap, mw = w - Side - mx, miw = mw - 2; var men = TileAt(page, "men", mx, y, mw, low, "Who could take one"); HomePlan.Aside(men, mw, "Who could take one", "Best first, by taking penalties and composure"); const float mh = 25; float rh = Math.Min(34, (low - 2 - HeadH - mh - 4) / Math.Max(1, could.Count)); float z2 = rh < 25 ? 13 : 14; const float pen = 400, calm = 660, sea = 920, con = 1050, mood = 1230;
        foreach (var (hx, hs) in new[] { (100f, "Player"), (pen, "Taking penalties"), (calm, "Composure"), (sea, "This season"), (con, "Condition"), (mood, "Body language") }) T(men, hx, HeadH + 5, 160, hs, 12.5f, Mute);
        for (int i = 0; i < could.Count; i++)
        {
            var m = could[i]; var r = Row(men, HeadH + mh + i * rh, miw, rh, i); float md = rh / 2, fd = Math.Min(28, rh - 3); int place = PenRule.Place(s, m); if (m.On) Pill(r, 14, md, 58, Math.Min(22, rh - 4), Pos(m.M), Spots.Colour(m.M.Pos), 12); else Pill(r, 14, md, 58, Math.Min(22, rh - 4), "Bench", 0x33404F, 12, Soft);
            r.Add(new Bx { X = 100, Y = md - fd / 2, W = fd, H = fd, Face = m.M.P }); r.Add(new Bx { X = 136, Y = md - 11, W = FaceIcon, H = 22, Icon = m.M.P }); ReportPlan.Fit(r, 157, md - z2 * 0.7f, 230, m.M.P.Name, z2, White, true);
            foreach (var (bx, v) in new[] { (pen, m.At.Taking), (calm, m.At.Calm) }) { uint ink = Scale.Band((float)(v / 20)); Bar(r, bx, md, 170, v, 20, ink); T(r, bx + 176, md - z2 * 0.7f, 28, v.ToString("0"), z2 + 0.5f, ink, true, 1); }
            T(r, sea, md - z2 * 0.7f, 100, m.At.Season == "" ? "-" : m.At.Season, z2, m.At.Season == "" ? Mute : White); Fitness(r, con, md, m.M.Fit); T(r, mood, md - z2 * 0.7f, 130, m.M.Mood, z2, MatchShapePlan.MoodInk(m.M.MoodLevel));
            if (place >= 0) T(r, miw - 84, md - z2 * 0.7f, 70, NowRule.Nth(place + 1), z2 + 0.5f, 0x9DC3F0, true, 0); else MatchDayPlan.Press(r, miw - 80, md - (rh - 3) / 2, 62, rh - 3, "Add", "add:" + m.No, false);
        }
        Feet(page, w, h, "Takers changed", "The new order counts once you confirm it"); return page;
    }

    // ---- Opposition Instructions -------------------------------------------------------------------------------------------------------------------------------

    internal static Bx Opposition(OppoFacts s, StageFacts f, float w, float h, (int No, int Kind)? open = null)
    {
        var page = new Bx { W = w, H = h }; var n = f.Now; bool they = s.Home; uint c = Mark(n, they); const float pw = 516, rw = 420, bandH = 92; float iw = w - 2 * Side - 2; var side = f.Side(they); var team = n.Of(they);
        // whose side it is
        var t = page.Add(new Bx { Key = "band", X = Side, Y = Top, W = iw + 2, H = bandH, Fill = Ground, Edge = Edge, Round = 8 }); HomePlan.Sides(t, iw, bandH - 2, side, null, iw * 0.42f, true); t.Add(new Bx { X = 22, Y = 10, W = 70, H = 70, Badge = team.Team }); var plate = HomePlan.Plate(t, 108, 10, 560, 70); plate.FillA = 0.78f; HomePlan.Big(plate, 16, 4, 420, team.Team.Name, 28); HomePlan.Form(plate, 16, 43, 21, side.Form); T(plate, 26 + HomePlan.FormW(side.Form, 21), 44, 380, $"{side.Place}, {team.Shape}", 14, Txt);
        var on = s.On.OrderBy(m => Spots.Line(m.Pos).Row).ToList(); int told = on.Count(m => m.Any); float tx0 = iw - 380; HomePlan.Big(t, tx0 - 400, 8, 760, told == 0 ? "No instructions yet" : $"{told} of {on.Count} with an instruction", 26, White, 1); 
        // what they did this season stands with the name
        string goals = string.Join(", ", s.Best[0].Take(3).Select(b => $"{b.Who} {b.Of}")), ass = string.Join(", ", s.Best[1].Take(3).Select(b => $"{b.Who} {b.Of}")); ReportPlan.Fit(t, iw - 900, 50, 880, $"This season: goals {goals}. Assists {ass}", 14, Soft, false, 1);

        float y = Top + bandH + Gap, low = Under(h) - y; string pt = $"{n.Of(they).Short} now"; var p = TileAt(page, "pitch", Side, y, pw, low, pt); HomePlan.Aside(p, pw, pt, "Attacking down"); var men = on.Where(m => m.M != null).Select(m => m.M).ToList();
        Standing(Grass(p, pw - 2, low - 2 - HeadH, HeadH), men, pw - 2, low - 2 - HeadH, true, c, m => (Pos(m), ""), null, m => s.Men.First(q => q.M == m) is var q ? Enumerable.Range(0, 4).Where(k => q.Set[k] > 0).Select(k => OppoRule.Tag(q, k).Word).ToList() : null, "man:");

        float tx = Side + pw + Gap, tw = w - Side - rw - Gap - tx, tiw = tw - 2; const float head = 25, rh = 36; float th = HeadH + head + 11 * rh + 6; var e = TileAt(page, "on", tx, y, tw, th, "On the pitch"); const float sel = 126; float s0 = tiw - 4 * (sel + 8) - 6; const float name1 = 84, mark = 268, says = 330;
        T(e, name1, HeadH + 5, 100, "Player", 12.5f, Mute); T(e, mark, HeadH + 5, 50, "Rating", 12.5f, Mute, false, 0); T(e, says, HeadH + 5, 200, "What stands out", 12.5f, Mute); for (int k = 0; k < 4; k++) T(e, s0 + k * (sel + 8) + 2, HeadH + 5, sel, OppoRule.Kinds[k].Head, 12.5f, Mute); var all = On(n).ToList(); Bx list = null;
        void Set(Bx r, float x, float md, float sw, OppoMan m, int k) => Picker(r, x, md, sw, "", OppoRule.Value(m, k), $"set:{m.No}:{k}", m.Set[k] > 0);
        for (int i = 0; i < on.Count; i++)
        {
            var m = on[i]; var r = Row(e, HeadH + head + i * rh, tiw, rh, i); float md = rh / 2; Pill(r, 14, md, 58, 23, NowRule.Place(OppoRule.Pos(m)), Spots.Colour(OppoRule.Pos(m)), 12.5f); r.Add(new Bx { X = name1, Y = md - 14, W = 28, H = 28, Face = m.Who }); if (m.M != null) { Name(r, name1 + 36, md - 10.5f, 140, m.M, 14.5f); T(r, mark, md - 11, 50, m.M.Rating.ToString("0.0", Inv), 15.5f, RatingInk(m.M.Rating), true, 0); var st = ShapeRule.Stands(m.M, all).Text; ReportPlan.Fit(r, says, md - 10, s0 - says - 12, st == "" ? "-" : st, 13.5f, st == "" ? Mute : Txt); }
            // only the name's part of the row opens the player's match, so a press on a field is the field's alone
            r.Add(new Bx { X = 8, W = s0 - 16, H = rh, Round = 5, Do = "man:" + m.M?.Id, Lit = true }); for (int k = 0; k < 4; k++) Set(r, s0 + k * (sel + 8), md, sel, m, k);
            if (open is { } q && q.No == m.No) { string[] v = q.Kind < 2 ? new[] { "Not set", "Always", "Never" } : q.Kind == 2 ? new[] { "Not set", "Normal", "Easier", "Harder" } : new[] { "Not set", "Left foot", "Right foot", "Weaker foot" }; list = new Bx { X = tx + 1 + s0 + q.Kind * (sel + 8), Y = y + 1 + HeadH + head + i * rh + md + 16, W = sel, H = v.Length * 32 + 8, Fill = 0x1D2632, Edge = 0x6F96BF, Round = 6 }; for (int k = 0; k < v.Length; k++) { bool sl = v[k] == OppoRule.Value(m, q.Kind); var z = list.Add(new Bx { X = 0, Y = 3 + k * 32, W = sel - 2, H = 32, Do = $"pick:{k}", Lit = true }); if (sl) { z.Fill = 0x2B4A6B; z.Add(new Bx { W = 3, H = 32, Fill = 0x9DC3F0 }); } T(z, 12, 6, sel - 20, v[k], 14, White, sl); } }
        }
        float by = y + th + Gap, bh = y + low - by; var bench = s.Bench.ToList(); const string bn = "On their bench"; var bt = TileAt(page, "bench", tx, by, tw, bh, bn); HomePlan.Aside(bt, tw, bn, "Counts from the moment one comes on"); int rows = Math.Max(1, (bench.Count + 1) / 2); float cw = tiw / 2, br = Math.Min(36, (bh - 2 - HeadH - 6) / rows), ss = 86;
        for (int i = 0; i < bench.Count; i++) { var m = bench[i]; var r = bt.Add(new Bx { X = i / rows * cw, Y = HeadH + 3 + i % rows * br, W = cw, H = br }); if (i % rows % 2 == 0) { r.Fill = White; r.FillA = 0.022f; } if (i >= rows) r.Add(new Bx { W = 1, H = br, Fill = Line, FillA = 0.1f }); float md = br / 2; r.Add(new Bx { X = 14, Y = md - 13, W = 26, H = 26, Face = m.Who }); r.Add(new Bx { X = 48, Y = md - 11, W = FaceIcon, H = 22, Icon = m.Who }); ReportPlan.Fit(r, 69, md - 10, cw - 69 - 4 * (ss + 5) - 10, m.Says, 14, White, true); for (int k = 0; k < 4; k++) Set(r, cw - 4 * (ss + 5) - 5 + k * (ss + 5), md, ss, m, k); }

        float rx = w - Side - rw, riw = rw - 2; const string ad = "Staff advice"; var a = TileAt(page, "tips", rx, y, rw, low, ad); HomePlan.Aside(a, rw, ad, s.Adviser); float ar = Math.Min(70, (low - 2 - HeadH - 100) / Math.Max(1, s.Tips.Count));
        for (int i = 0; i < s.Tips.Count; i++)
        {
            var q = s.Tips[i]; var r = a.Add(new Bx { Y = HeadH + i * ar, W = riw, H = ar }); if (i > 0) Hair(r, 0, 0, riw, 0.09f); float md = ar / 2; r.Add(new Bx { X = 14, Y = md - 19, W = 38, H = 38, Face = q.P }); string said = OppoRule.Short(q.Said, q.Man?.Says ?? ""); float qw = riw - 64 - 84; int ln = Math.Min(2, ReportPlan.Lines(said, 14, qw)); float lh = ReportPlan.High(ln, 14);
            r.Add(new Bx { X = 64, Y = md - lh / 2, W = qw, H = lh, Text = said, Size = 14, Ink = q.Done ? Soft : White, Wrap = true }); if (q.Done) MatchDayPlan.Tick(r, riw - 52, md - 9, 18, 0x6FE0A2); else MatchDayPlan.Press(r, riw - 78, md - 16, 64, 32, "Do it", "tip:" + i, true);
        }
        int left = OppoRule.Open(s); MatchDayPlan.Press(a, 14, low - 92, riw - 28, 34, left == 0 ? "All done" : $"Do all {left}", "all", left > 0); MatchDayPlan.Press(a, 14, low - 50, riw - 28, 34, "Clear all instructions", "clear", false);
        Feet(page, w, h, "Instructions changed", "They count from the next break in play, once you confirm them"); if (list != null) page.Add(list); return page;
    }
}
