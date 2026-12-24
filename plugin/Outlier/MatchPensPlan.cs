using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;
using static Outlier.MatchStage;

namespace Outlier;

// Where everything stands on Penalties in a match, as drawn (Fm Skin/screens/matchday-overhaul/v3, drawing 8): who takes the next one against whom, your takers in
// their order, when somebody else does, and who could. In the menus' units; FM's own bar stands under the page.
internal static class MatchPensPlan
{
    internal const float MinW = 1900, NeedH = 640, LeftW = 640, BandH = 164; private const float RulesH = HeadH + 3 * 40 + 6, Under = Top + BandH + Gap, MenHead = 25, MenX = Side + LeftW + Gap;
    internal const float RightX = MenX;
    internal static readonly string[] Parts = { "band", "takers", "rules", "men" };

    internal static bool Fits(float w, float h) => w >= MinW && h >= NeedH;
    internal static Bx Build(PenFacts f, float w, float h) { var page = new Bx { W = w, H = h }; foreach (string k in Parts) page.Add(Part(f, k, w, h)); return page; }
    internal static Bx Part(PenFacts f, string key, float w, float h) => key switch { "band" => Band(f, w), "takers" => Takers(f, h), "rules" => Rules(f, h), _ => Men(f, w, h) };
    private static Bx Tile(string key, float x, float y, float w, float h, string title) => TileAt(new Bx { Kids = new() }, key, x, y, w, h, title);

    // Your takers' rows: as high as drawn while there is room, closer with many of them, and after that the list scrolls. One more than there are, for the next
    private static float TakersH(float h) => h - Gap - RulesH - Gap - Under;
    internal static (float Row, bool Scrolls) Rows(PenFacts f, float h) { float row = Math.Min(66, (TakersH(h) - 2 - HeadH) / (f.Takers.Count + 1)); return row >= 40 ? (row, false) : (40, true); }
    // Those who could: close together with a large squad, and scrolled after that
    private static (float Row, bool Scrolls) Lines(int n, float h) { float row = Math.Min(34, (h - Gap - Under - 2 - HeadH - MenHead - 4) / Math.Max(1, n)); return row >= 20 ? (row, false) : (24, true); }

    // Is a place on the page in the list of takers, and before which of them: something can be let go there
    internal static int? DropAt(PenFacts f, float x, float y, float h)
    {
        var (row, scrolls) = Rows(f, h); float top = Under + 1 + HeadH; if (x < 0 || x > Side + LeftW + 6 || y < Under - 10 || y > Under + TakersH(h)) return null;
        return scrolls ? f.Takers.Count : Math.Clamp((int)MathF.Round((y - top) / row), 0, f.Takers.Count);
    }
    // Whose row it is: one of the takers, or one who could be
    internal static PenTaker TakerAt(PenFacts f, float x, float y, float h)
    {
        var (row, scrolls) = Rows(f, h); float top = Under + 1 + HeadH; if (scrolls || x < Side || x > Side + LeftW - 135 || y < top) return null;
        int i = (int)((y - top) / row); return i < f.Takers.Count ? f.Takers[i] : null;
    }
    internal static PenMan ManAt(PenFacts f, float x, float y, float w, float h)
    {
        var l = PenRule.Could(f); var (row, scrolls) = Lines(l.Count, h); float top = Under + 1 + HeadH + MenHead; if (scrolls || x < MenX || x > w - Side - 90 || y < top) return null;
        int i = (int)((y - top) / row); return i < l.Count ? l[i] : null;
    }

    private static uint Skill(double v) => double.IsNaN(v) ? Soft : Scale.Band((float)(v / 20));
    private static string Said(double v) => double.IsNaN(v) ? "-" : v.ToString("0", Inv);

    // ---- who would take it against whom ----------------------------------------------------------------------------------------------------------------------------

    private static Bx Band(PenFacts f, float w)
    {
        var s = f.Of(); var n = s.Now; bool us = f.Home; float iw = w - 2 * Side - 2; const float ph = BandH - 2, d = 124; int now = PenRule.Now(f); var taker = now >= 0 ? f.Takers[now].Man : null; var keeper = PenRule.Keeper(f);
        var t = new Bx { Key = "band", X = Side, Y = Top, W = iw + 2, H = BandH, Fill = Ground, Edge = Edge, Round = 8 }; HomePlan.Sides(t, iw, ph, s.Side(us), s.Side(!us), iw * 0.4f, true);
        void Man(NowMan m, bool left, string said, Action<Bx, float> more)
        {
            const float pw = 520; HomePlan.Ringed(t, left ? 28 : iw - 28 - d, (ph - d) / 2, d, m.P, Mark(n, left ? us : !us), 3); var p = HomePlan.Plate(t, left ? 28 + d + 18 : iw - 28 - d - 18 - pw, 18, pw, ph - 36); p.FillA = 0.78f; sbyte a = left ? (sbyte)-1 : (sbyte)1;
            string name = m.P.Is ? m.P.Name : m.Says; float z = 34; while (z > 18 && HomePlan.Slim(name, z) > pw - 40) z--; HomePlan.Big(p, 20, 8 + (34 - z) * 0.7f, pw - 40, name, z, White, a); T(p, 20, 59, pw - 40, said, 14, Soft, false, a); more(p, 88);
        }
        void Figure(Bx p, float x, float y, string what, double v) { float q = Wide(what, 13.5f) + 10; T(p, x, y, q, what, 13.5f, Soft); HomePlan.Big(p, x + q, y - 5, 34, Said(v), 20, Skill(v)); }
        if (taker != null) Man(taker.M, true, "Takes the next one, " + (taker.At.Season == "" ? "none taken this season" : $"{taker.At.Season} this season"), (p, y) => { Figure(p, 20, y, "Penalties", taker.At.Taking); Figure(p, 160, y, "Composure", taker.At.Calm); });
        if (keeper != null) { string their = n.Of(!us).Short; Man(keeper, false, their == "" ? "In goal" : $"In goal for {their}", (p, y) => ReportPlan.Fit(p, 20, y, 480, PenRule.Today(f, keeper), 14, White, true, 1)); }
        if (!f.Known && !f.Listed) return t; float mid = iw / 2 - 260;
        HomePlan.Big(t, mid, taker == null && f.Quick ? 30 : 44, 520, taker != null ? "Next penalty" : f.Takers.Count > 0 ? "None of your takers is on" : "Nobody chosen yet", 34, White, 0);
        if (taker != null) T(t, mid, 98, 520, "The first of your takers who is on the pitch", 14, Soft, false, 0); else if (f.Quick) MatchDayPlan.Press(t, iw / 2 - 70, 90, 140, 34, "Quick pick", "quick", true); else T(t, mid, 98, 520, "Press Add beside a player", 14, Soft, false, 0);
        return t;
    }

    // ---- your takers ------------------------------------------------------------------------------------------------------------------------------------------------

    private static Bx Takers(PenFacts f, float h)
    {
        float high = TakersH(h), iw = LeftW - 2; var (tr, scrolls) = Rows(f, h); const string title = "Your takers"; var t = Tile("takers", Side, Under, LeftW, high, title); HomePlan.Aside(t, LeftW, title, "In this order"); if (!f.Listed) return t; int now = PenRule.Now(f); uint c = Mark(f.Of().Now, f.Home);
        var into = scrolls ? t.Add(new Bx { Y = HeadH, W = iw, H = high - 2 - HeadH, Scrolls = true, Sig = "takers" }) : t; float y0 = scrolls ? 0 : HeadH, md = tr / 2, fd = Math.Min(46, tr - 8);
        for (int i = 0; i < f.Takers.Count; i++)
        {
            var k = f.Takers[i]; var r = Row(into, y0 + i * tr, iw, tr, 1, i == now ? c : null); if (i > 0) Hair(r, 0, 0, iw, 0.09f); HomePlan.Big(r, 14, md - 19, 34, (i + 1).ToString(Inv), 27, i == now ? White : Soft, 0);
            r.Add(new Bx { X = 60, Y = md - fd / 2, W = fd, H = fd, Face = k.Man?.M.P ?? k.P }); if (k.Man != null) Name(r, 118, md - 20, 160, k.Man.M, 15); else Named(r, 118, md - 20, 160, k.Says, 15); ReportPlan.Fit(r, 118, md + 1, 160, PenRule.Where(k), 13, Soft);
            foreach (var (bx, v) in new[] { (290f, k.At.Taking), (396f, k.At.Calm) }) { Bar(r, bx, md, 60, v, 20, Skill(v)); T(r, bx + 64, md - 10.5f, 28, Said(v), 15, Skill(v), true, 1); }
            // only the row up to its buttons opens his match
            if (k.Man != null) r.Add(new Bx { X = 6, Y = 2, W = iw - 135, H = tr - 4, Round = 5, Do = "man:" + k.Man.M.Id, Lit = true });
            float at = iw - 14 - 3 * 34 - 2 * 5; for (int b = 0; b < 3; b++)
            {
                int kind = b; bool can = b == 0 ? i > 0 : b == 1 ? i < f.Takers.Count - 1 : true; var q = r.Add(new Bx { X = at + b * 39, Y = md - 16, W = 34, H = 32, Fill = can ? 0x33475Eu : 0x1E2733, Edge = can ? 0x4A5A6Eu : 0x2C3744, Round = 5, Do = can ? new[] { "up:", "down:", "off:" }[b] + i : null, Lit = can }); uint ink = can ? White : 0x56636F;
                q.Add(new Bx { X = 9, Y = 8, W = 14, H = 14, Sig = "b" + b + can, Draw = z => { if (kind == 2) { z.Line(2, 2, 12, 12, ink, 1, 1.8f); z.Line(12, 2, 2, 12, ink, 1, 1.8f); } else z.Path(kind == 0 ? new[] { 2f, 10f, 7f, 4f, 12f, 10f } : new[] { 2f, 4f, 7f, 10f, 12f, 4f }, ink, 1, 1.8f); } });
            }
        }
        float ay = y0 + f.Takers.Count * tr; if (f.Takers.Count > 0) Hair(into, 0, ay, iw, 0.09f); HomePlan.Big(into, 14, ay + md - 19, 34, (f.Takers.Count + 1).ToString(Inv), 27, 0x5D6B7A, 0); T(into, 60, ay + md - 10, 500, "Press Add beside a player, or drag one here", 14, Soft); return t;
    }

    private static Bx Rules(PenFacts f, float h)
    {
        var t = Tile("rules", Side, h - Gap - RulesH, LeftW, RulesH, "When someone else takes it"); float iw = LeftW - 2;
        for (int i = 0; i < 3; i++)
        {
            float y = HeadH + 2 + i * 40; if (i > 0) Hair(t, 14, y, iw - 28, 0.09f); T(t, 16, y + 10, iw - 100, PenRule.Rules[i], 14, Txt); if (f.Rules[i] is not { } on) continue;
            var q = t.Add(new Bx { X = iw - 60, Y = y + 9, W = 44, H = 22, Fill = on ? 0x3F7BC0u : 0x2A3543, Edge = on ? 0x6F9FD8u : 0x4A5A6E, Round = 11, Do = "rule:" + i, Lit = true }); q.Add(new Bx { X = on ? 23 : 2, Y = 2, W = 16, H = 16, Fill = on ? White : 0x9AA6B5u, Round = 8 });
        }
        return t;
    }

    // ---- who could ----------------------------------------------------------------------------------------------------------------------------------------------------

    private static Bx Men(PenFacts f, float w, float h)
    {
        float tw = w - Side - MenX, iw = tw - 2, high = h - Gap - Under; const string title = "Who could take one"; var t = Tile("men", MenX, Under, tw, high, title); HomePlan.Aside(t, tw, title, "Best first, by taking penalties and composure"); var l = PenRule.Could(f); if (l.Count == 0) { T(t, 16, HeadH + 10, 300, "Reading the team", 14, Mute); return t; }
        var (rh, scrolls) = Lines(l.Count, h); float free = iw - 1516, bar = Math.Clamp(170 + free * 0.18f, 110, 200), pen = 400 + Math.Min(0, free * 0.12f), calm = pen + bar + 86, sea = calm + bar + 86, con = sea + 124, mood = con + 172, z = rh < 25 ? 13 : 14, md = rh / 2;
        foreach (var (hx, s) in new[] { (100f, "Player"), (pen, "Taking penalties"), (calm, "Composure"), (sea, "This season"), (con, "Condition"), (mood, "Body language") }) T(t, hx, HeadH + 5, 118, s, 12.5f, Mute);
        var into = scrolls ? t.Add(new Bx { Y = HeadH + MenHead, W = iw, H = high - 2 - HeadH - MenHead, Scrolls = true, Sig = "men" }) : t; float y0 = scrolls ? 0 : HeadH + MenHead;
        for (int i = 0; i < l.Count; i++)
        {
            var m = l[i]; var q = m.M; string id = m.No.ToString(Inv); var r = Row(into, y0 + i * rh, iw, rh, i); float fd = Math.Min(28, rh - 3); int place = PenRule.Place(f, m); Pill(r, 14, md, 58, Math.Min(22, rh - 4), m.On ? Pos(q) : "Bench", m.On ? Spots.Colour(q.Pos) : 0x33404F, 12, m.On ? White : Soft);
            r.Add(new Bx { X = 100, Y = md - fd / 2, W = fd, H = fd, Face = q.P }); r.Add(new Bx { X = 136, Y = md - 11, W = FaceIcon, H = 22, Icon = q.P }); ReportPlan.Fit(r, 157, md - z * 0.7f, pen - 170, Wide(q.P.Name, 10.5f, true) > pen - 170 ? q.Says : q.P.Name == "" ? q.Says : q.P.Name, z, White, true);
            foreach (var (bx, v) in new[] { (pen, m.At.Taking), (calm, m.At.Calm) }) { Bar(r, bx, md, bar, v, 20, Skill(v)); T(r, bx + bar + 6, md - z * 0.7f, 28, Said(v), z + 0.5f, Skill(v), true, 1); }
            T(r, sea, md - z * 0.7f, 100, m.At.Season == "" ? "-" : m.At.Season, z, m.At.Season == "" ? Mute : White); Fitness(r, con, md, q.Fit, id + "f"); ReportPlan.Fit(r, mood, md - z * 0.7f, iw - 90 - mood, q.Mood == "" ? "-" : q.Mood, z, q.Mood == "" ? Mute : MatchShapePlan.MoodInk(q.MoodLevel));
            r.Add(new Bx { X = 6, W = iw - 96, H = rh, Round = 5, Do = "man:" + q.Id, Lit = true });
            if (place >= 0) T(r, iw - 84, md - z * 0.7f, 70, NowRule.Nth(place + 1), z + 0.5f, 0x9DC3F0, true, 0); else MatchDayPlan.Press(r, iw - 80, md - (rh - 3) / 2, 62, rh - 3, "Add", "add:" + id, false);
        }
        return t;
    }
}
