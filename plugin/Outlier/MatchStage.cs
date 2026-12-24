using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

// The match screens drawn anew (Nathan 24 Dec 2026 01:57, on 0.20: "None of this suits the style of the outlier menus we've got ... It has no life or
// character. It doesn't actually show any data"; "The scale of the UI should be the same as the out of match menus"): Home's band and tiles and Team News'
// pitch in place of the bare lists of v2. All in the menus' units; the page zooms them for a match's screen (Bx.Zoom). A tile stands only while it has
// something to say: early in a match its place goes to what is known of the season. Nothing here asks FM: MatchNow and its like do.
// No Unity or FM types (pictures: tools/club-preview/MatchStages.cs, pages "stage-").

// What the page says besides the match itself: known before it began
internal sealed class StageFacts
{
    public NowFacts Now = new(); public Named League = new() { Kind = 2 };
    public readonly HomeSide Home = new(), Away = new();                       // form, place, colours
    public readonly Dictionary<string, (string Said, double Rating)> Season = new();      // by NowMan.Id: what he has done this season ("5 goals"), his average
    public readonly List<Game> Meetings = new();
    public readonly List<CompRow> Table = new();
    public Named Adviser = new(); public string Advice = "", Does = ""; public int AdviceAt = 1, AdviceOf = 1;
    public string View = "ratings";                                          // the pitch: ratings, live, passes, heat
    public HomeSide Side(bool home) => home ? Home : Away;
}

internal static partial class MatchStage
{
    internal const float Side = 20, Gap = 14, Top = 10, Foot = 10, BandH = 168, PitchW = 1072;
    private const uint Ground = 0x131A23, Dark = 0x0B1016, Amber = 0xF5A83A, Track = 0x2A3543, Yellow = 0xF2D43A;
    private static float R(float v) => MathF.Round(v);

    internal static Bx Build(StageFacts f, float w, float h)
    {
        var page = new Bx { W = w, H = h }; var n = f.Now;
        Band(page, f, w - 2 * Side);
        float y = Top + BandH + Gap, low = h - Foot - y, cw = R((w - 2 * Side - PitchW - 3 * Gap) / 3), x1 = Side + PitchW + Gap, x2 = x1 + cw + Gap, x3 = x2 + cw + Gap, w3 = w - Side - x3;
        Pitch(page, f, Side, y, PitchW, low);
        const float under = 214; float over = low - under - Gap, y2 = y + over + Gap;
        Figures(page, f, x1, y, cw, over);
        if (n.Home.Shots.Sum(s => s.N) + n.Away.Shots.Sum(s => s.N) > 0) Shots(page, f, x1, y2, cw, under); else Met(page, f, x1, y2, cw, under);
        Best(page, f, x2, y, cw, over);
        var eye = Eye(f); if (eye.Count > 0) Watch(page, f, eye, x2, y2, cw, under); else Threats(page, f, x2, y2, cw, under);
        Table(page, f, x3, y, w3, over);
        Advice(page, f, x3, y2, w3, under);
        return page;
    }

    // ---- both clubs across the top, and who has been on top between them ---------------------------------------------------------------------------------

    internal static uint Mark(NowFacts n, bool home) => MatchNowPlan.Mark(n, home);

    private static void Band(Bx page, StageFacts f, float w)
    {
        var n = f.Now; var t = page.Add(new Bx { Key = "band", X = Side, Y = Top, W = w, H = BandH, Fill = Ground, Edge = Edge, Round = 8 });
        float iw = w - 2, ih = BandH - 2, mid = 900, x = R((iw - mid) / 2);
        HomePlan.Sides(t, iw, ih, f.Home, f.Away, iw * 0.4f, true);
        Club(t, f, true, x - 14, iw, ih); Club(t, f, false, x - 14, iw, ih);
        // the match so far, on a dark plate
        var b = t.Add(new Bx { X = x, Y = 8, W = mid, H = ih - 16, Fill = Dark, FillA = 0.86f, Round = 8 });
        string on = NowRule.OnTop(n.Momentum, n.Minute, n.Home.Short, n.Away.Short);
        HomePlan.Big(b, 0, 5, mid, on == "" ? "Kick-off" : on.StartsWith("Neither") ? "Nobody on top at the moment" : $"{on.TrimEnd('.').Replace(", ", " on top ")}", 19, White, 0);
        Momentum(b, f, 22, 34, mid - 44, 94);
    }

    private static void Club(Bx t, StageFacts f, bool home, float w, float iw, float ih)
    {
        var s = f.Now.Of(home); var side = f.Side(home); const float d = 126, edge = 24, tx = edge + d + 20; float tw = w - tx;
        float At(float from, float wide) => home ? from : iw - from - wide; sbyte al = home ? (sbyte)-1 : (sbyte)1;
        t.Add(new Bx { X = At(edge, d), Y = R((ih - d) / 2), W = d, H = d, Badge = s.Team });
        var (name, z) = HomePlan.Name(s.Team, tw, 40);
        HomePlan.Big(t, At(tx, tw), 24 + (56 - z * 1.4f) / 2, tw, name, z, White, al);
        // the shape, and what stands to their name: goals and cards. Before there is any, how they come into the match
        var all = f.Now.Events.Where(e => e.Home == home && e.Kind is NowKind.Goal or NowKind.Own or NowKind.Pen && e.Home == home).ToList(); float y = 86;
        if (all.Count == 0)
        {
            const float sq = 22; float fw = HomePlan.FormW(side.Form, sq), sw = Wide(side.Place, 13.5f) + 4, pw = 6 + fw + 11 + sw + 8; var p = HomePlan.Plate(t, At(tx - 2, pw), y, pw, sq + 6);
            HomePlan.Form(p, home ? 6 : pw - 6 - fw, 3, sq, side.Form); T(p, home ? fw + 17 : 8, 4.5f, sw, side.Place, 13.5f, Txt, false, al);
        }
        else
        {
            var told = all.GroupBy(e => e.Who).Select(g => (g.Key, At: string.Join(", ", g.Select(e => e.Minute + "'")))).ToList(); string said = string.Join(", ", told.Select(g => $"{g.Key} {g.At}")); float size = 14; while (size > 10 && Wide(said, size, true) > tw - 40) size -= 0.5f;
            float sw = Wide(said, size, true) + 2, pw = sw + 38; var p = HomePlan.Plate(t, At(tx - 2, pw), y, pw, 28);
            p.Add(new Bx { X = home ? 8 : pw - 23, Y = 6.5f, W = 15, H = 15, Sig = "ball", Draw = q => MatchNowPlan.Ball(q, 7.5f, 7.5f, 7.2f) });
            T(p, home ? 30 : 8, 14 - size * 0.7f, sw, said, size, White, true, al);
        }
        T(t, At(tx, tw), y + 36, tw, s.Shape, 13.5f, Txt, false, al);
    }

    // Five minutes to a bar, the home side's up; goals, cards and changes stand at their minute
    private static void Momentum(Bx t, StageFacts f, float x, float y, float w, float h)
    {
        var n = f.Now; int to = NowRule.Length(n.Minute, n.Extra, n.Momentum.Count); float mid = h / 2, half = mid - 20, each = w * 5 / to; float At(float m) => Math.Clamp(m / to, 0, 1) * w;
        var b = t.Add(new Bx { X = x, Y = y, W = w, H = h });
        for (int m = 0; m <= to; m += 15) b.Add(new Bx { X = Math.Min(w - 1, At(m)), Y = 0, W = 1, H = h, Fill = Line, FillA = m == 45 ? 0.28f : 0.1f });
        double most = Math.Max(0.35, n.Momentum.Select(v => Math.Abs((double)v)).DefaultIfEmpty(0).Max());
        for (int i = 0; i < n.Momentum.Count; i++)
        {
            float v = n.Momentum[i], tall = Math.Max(2, (float)(Math.Abs(v) / most) * half); bool up = v >= 0;
            b.Add(new Bx { X = i * each + 2, Y = up ? mid - tall : mid + 1, W = Math.Min(each, At(n.Minute) - i * each) - 4 is > 2 and var bw ? bw : 2, H = tall, Fill = Mark(n, up), Round = 3, Live = "bar" + i });
        }
        b.Add(new Bx { Y = mid, W = w, H = 1, Fill = Line, FillA = 0.45f });
        float now = At(n.Minute); if (n.Minute >= 0 && now < w - 2) { b.Add(new Bx { X = now, Y = 0, W = 2, H = h, Fill = White, Live = "now" }); T(b, now + 8, mid - 21, 50, n.Minute + "'", 13.5f, White, true).Live = "min"; }
        foreach (var e in n.Events)
        {
            float ex = At(e.Minute), ey = e.Home ? 7 : h - 7;
            if (e.Kind is NowKind.Goal or NowKind.Pen or NowKind.Own)
            {
                b.Add(new Bx { X = ex - 0.5f, Y = e.Home ? 8 : mid, W = 1, H = mid - 8, Fill = White, FillA = 0.6f }); b.Add(new Bx { X = ex - 9, Y = ey - 9, W = 18, H = 18, Sig = "ball", Draw = p => { p.Disc(9, 9, 9, Dark, 1); MatchNowPlan.Ball(p, 9, 9, 7.6f); } });
                T(b, ex + 13, ey - 9.5f, 150, e.Who, 13, White, true);
            }
            else if (e.Kind is NowKind.Yellow or NowKind.Red) { b.Add(new Bx { X = ex - 5, Y = ey - 7, W = 10, H = 14, Fill = e.Kind == NowKind.Red ? Loss : Yellow, Round = 2 }); T(b, ex + 10, ey - 9.5f, 150, e.Who, 13, Txt); }
            else T(b, ex - 60, ey - 9.5f, 170, NowRule.Said(e), 13, Txt);
        }
        for (int m = 0; m <= to; m += 15) T(t, x + At(m) - 30, y + h + 3, 60, m == 45 && to > 45 ? "Half time" : m + "'", 12, Soft, false, 0);
    }

    // ---- both elevens on one pitch, as on Team News, with the marks of this match ----------------------------------------------------------------------------

    private static DaySide Eleven(StageFacts f, bool home)
    {
        var s = f.Now.Of(home); var d = new DaySide { H = f.Side(home), Back = s.One, Fore = s.Two };
        foreach (var m in s.Men) d.Eleven.Add(new DayMan { P = m.P, Shirt = m.Says, No = m.No, Pos = m.Pos, Hurt = m.Hurt });
        return d;
    }

    private static void Pitch(Bx page, StageFacts f, float x, float y, float w, float h)
    {
        var n = f.Now; var t = TileAt(page, "pitch", x, y, w, h, "On the pitch"); float iw = w - 2, ih = h - 2 - HeadH; uint ours = Mark(n, n.OursHome);
        // only what there is can be picked: no heat maps or passes before FM has made them
        float right = iw - 6; bool heat = n.Home.Heat.Pic != null && n.Away.Heat.Pic != null, pass = n.Home.Net != null && n.Away.Net != null;
        foreach (var (key, name, there) in new[] { ("heat", "Heat maps", heat), ("passes", "Passes", pass), ("live", "Live", true), ("ratings", "Ratings", true) }) if (there) right = Tab(t, right, name, f.View == key, "view:" + key, ours);
        var b = t.Add(new Bx { Y = HeadH, W = iw, H = ih });
        if (f.View is "heat" or "passes")
        {
            float half = (iw - 42) / 2, fh = R(half * 0.66f);
            foreach (bool home in new[] { true, false })
            {
                float fx = home ? 14 : 28 + half, y1 = 38 + fh + 12, left = ih - y1 - 10; var s = n.Of(home); T(b, fx, 9, half, s.Team.Name, 15, White, true); MatchNowPlan.Way(b, fx, 9, half, home);
                if (f.View == "heat")
                {
                    MatchNowPlan.Field(b, fx, 38, half, fh, s.Heat.Pic); if (s.Heat.Thirds is not { } q) continue; float tw = half / 3; int most = q.Max();
                    // under each third of the pitch how much of the time was spent there
                    for (int i = 0; i < 3; i++) { int k = home ? i : 2 - i; HomePlan.Big(b, fx + i * tw, y1 + left / 2 - 32, tw, q[k] + "%", 28, q[k] == most ? White : Soft, 0); T(b, fx + i * tw, y1 + left / 2 + 8, tw, new[] { "Own third", "Middle third", "Final third" }[k], 13.5f, Soft, false, 0); }
                    continue;
                }
                MatchNowPlan.Net(b, fx, 38, half, fh, n, home, null); float rh = left / 3;
                // under the map the three pairs who find each other most
                var best = s.Net.Links.OrderByDescending(l => l.Level).Take(3).ToList();
                for (int i = 0; i < best.Count; i++)
                {
                    var pair = new[] { s.Net.Men[best[i].A], s.Net.Men[best[i].B] }; var r = b.Add(new Bx { X = fx, Y = y1 + i * rh, W = half, H = rh }); if (i > 0) Hair(r, 0, 0, half, 0.12f);
                    for (int k = 0; k < 2; k++) { float ax = k * 180; r.Add(new Bx { X = ax, Y = rh / 2 - 13, W = 26, H = 26, Face = pair[k].P }); r.Add(new Bx { X = ax + 32, Y = rh / 2 - 11, W = FaceIcon, H = 22, Icon = pair[k].P }); T(r, ax + 52, rh / 2 - 10, 120, pair[k].Name, 14, White, true); }
                    float bw = half - 372; r.Add(new Bx { X = 370, Y = rh / 2 - 3.5f, W = bw, H = 7, Fill = Track, Round = 3.5f }); r.Add(new Bx { X = 370, Y = rh / 2 - 3.5f, W = bw * best[i].Level / best[0].Level * 0.95f, H = 7, Fill = Mark(n, home), Round = 3.5f });
                }
            }
            return;
        }
        b.Sig = "grass"; b.Draw = p => MatchDayPlan.Grass(p, iw, ih, false);
        var a = Eleven(f, true); var c = Eleven(f, false);
        if (a.Eleven.Count + c.Eleven.Count == 0) { T(b, 0, ih / 2 - 34, iw, "Reading the match", 14, Txt, false, 0); return; }
        var one = MatchDayPlan.Try(a.Eleven, iw / 2, ih, 46, 13, false); var two = one;
        foreach (var (disc, size) in new[] { (50f, 13.5f), (46, 13), (42, 12.5f), (38, 11.5f), (34, 10.5f), (30, 9.5f), (26, 8) }) { one = MatchDayPlan.Try(a.Eleven, iw / 2, ih, disc, size, false); two = MatchDayPlan.Try(c.Eleven, iw / 2, ih, disc, size, false); if (one.Fit && two.Fit) break; }
        Men(b, f, a, one, true, iw, ih); Men(b, f, c, two, false, iw, ih);
    }

    private static void Men(Bx b, StageFacts f, DaySide d, (float Disc, float Size, bool Figures, MatchDayPlan.Put[] At, bool Fit) lay, bool home, float w, float h)
    {
        var s = f.Now.Of(home);
        for (int i = 0; i < d.Eleven.Count; i++)
        {
            var q = lay.At[i]; float x = home ? q.X : w - q.X, y = home ? q.Y : h - q.Y, top = R(y - MatchDayPlan.Tall(lay.Disc) / 2); var m = s.Men[i];
            MatchDayPlan.Man(b, d, d.Eleven[i], x, y, lay.Disc, lay.Size, false);
            // his mark at the right of his picture, what he has done at the left (how fit ours are stands in the squad bar)
            Rated(b, R(x + lay.Disc / 2 + 3), top + lay.Disc / 2 - 14, m, lay.Disc >= 42 ? 17 : 14.5f);
            float mx = R(x - lay.Disc / 2 - 4); foreach (var k in MatchNowPlan.Marks(m)) { mx -= k.W; k.X = mx; k.Y = top + lay.Disc / 2 - 3 - k.H / 2; b.Add(k); mx -= 4; }
            b.Add(new Bx { X = R(x - q.W / 2), Y = top, W = q.W, H = MatchDayPlan.Tall(lay.Disc), Round = 6, Do = "man:" + m.Id, Lit = true });
        }
    }

    internal static void Rated(Bx b, float x, float y, NowMan m, float size)
    {
        if (!(m.Rating > 0)) return; string s = m.Rating.ToString("0.0", Inv); float w = Wide(s, size, true) + 8;
        var p = b.Add(new Bx { X = x, Y = y, W = w, H = R(size * 1.35f), Fill = Dark, FillA = 0.72f, Round = 4 }); T(p, 0, (p.H - size * 1.4f) / 2, w, s, size, RatingInk(m.Rating), true, 0).Live = m.Id + "mark";
    }

    // ---- the figures -------------------------------------------------------------------------------------------------------------------------------------------

    // Both sides' figures in their colours. A figure nobody has yet isn't listed: no rows of noughts
    private static void Figures(Bx page, StageFacts f, float x, float y, float w, float h)
    {
        var n = f.Now; var t = TileAt(page, "stats", x, y, w, h, "Match stats"); float iw = w - 2;
        var rows = NowRule.Stats.Select((s, i) => (s.Name, s.How, A: n.Home.S[i], B: n.Away.S[i])).Where(r => (r.A > 0 || r.B > 0) && r.Name is not ("Headers won" or "Distance, km")).Take(7).ToList();
        float top = HeadH + 6, rh = Math.Min(46, (h - 2 - top - 6) / Math.Max(1, rows.Count)); const float val = 58, pad = 16;
        for (int i = 0; i < rows.Count; i++)
        {
            var r = rows[i]; var b = t.Add(new Bx { Y = top + i * rh, W = iw, H = rh }); double sum = r.A + r.B; float bw = iw - 2 * pad - 2 * val, a = (float)(r.A / sum) * (bw - 4), mid = rh / 2;
            if (i > 0) Hair(b, pad, 0, iw - 2 * pad, 0.08f);
            float ty = mid - 18;
            T(b, pad + val, ty, bw, r.Name, 13.5f, Soft, false, 0);
            b.Add(new Bx { X = pad + val, Y = ty + 23, W = a, H = 7, Fill = Mark(n, true), FillA = r.A >= r.B ? 1 : 0.5f, Round = 3, Live = "a" + i }); b.Add(new Bx { X = pad + val + a + 4, Y = ty + 23, W = bw - 4 - a, H = 7, Fill = Mark(n, false), FillA = r.B >= r.A ? 1 : 0.5f, Round = 3, Live = "b" + i });
            HomePlan.Big(b, pad, mid - 15, val, NowRule.Write(r.A, r.How), 21, r.A >= r.B ? White : Soft).Live = "x" + i; HomePlan.Big(b, iw - pad - val, mid - 15, val, NowRule.Write(r.B, r.How), 21, r.B >= r.A ? White : Soft, 1).Live = "y" + i;
        }
        if (rows.Count == 0) T(t, 16, h / 2, iw - 32, "The first figures come after a few minutes", 14, Soft, false, 0);
    }

    // One pitch: the home side's shots at the right end, the away side's at the left, a circle for each place, as large as the chances were good
    private static void Shots(Bx page, StageFacts f, float x, float y, float w, float h)
    {
        var n = f.Now; var t = TileAt(page, "shots", x, y, w, h, "Shots"); float iw = w - 2, ih = h - 2 - HeadH, ph = ih - 48;
        HomePlan.Aside(t, w, "Shots", "Circle: how good the chances were");
        var b = t.Add(new Bx { X = 14, Y = HeadH + 36, W = iw - 28, H = ph }); float pw = iw - 28;
        foreach (bool home in new[] { true, false })
        {
            var s = n.Of(home); int all = s.Shots.Sum(q => q.N); double xg = s.Shots.Sum(q => q.Xg); string said = $"{all} {(all == 1 ? "shot" : "shots")}, {xg.ToString("0.00", Inv)} xG";
            // his own words over the goal he shoots at
            T(t, home ? iw / 2 : 14, HeadH + 8, iw / 2 - 14, said, 13.5f, White, true, home ? (sbyte)1 : (sbyte)-1);
        }
        b.Add(new Bx { W = pw, H = ph, Fill = 0x1D4838, Round = 4 }); b.Add(new Bx { W = pw, H = ph, Sig = "lines", Draw = p => MatchNowPlan.Lines(p, pw, ph, 0xFFFFFF, 0.3f, 1.3f) });
        // left, middle and right of the box, outside it left and right, far out: metres from the goal line and across from their left
        var at = new (float Out, float In)[] { (12, 21), (8, 34), (12, 47), (24, 22), (24, 46), (33, 34) }; float k = pw / 105, v = ph / 68;
        foreach (bool home in new[] { true, false })
        {
            var z = NowRule.Zones(n.Of(home).Shots); uint c = Mark(n, home);
            for (int i = 0; i < z.Length; i++)
            {
                if (z[i].N == 0) continue;
                float d = 22 + 22 * (float)Math.Min(1, z[i].Xg / 0.8), cx = home ? pw - at[i].Out * k : at[i].Out * k, cy = home ? at[i].In * v : ph - at[i].In * v;
                b.Add(new Bx { X = cx - d / 2, Y = cy - d / 2, W = d, H = d, Fill = c, Edge = Dark, Round = d / 2, FillA = 0.95f, TipTitle = $"{z[i].N} from here", Tip = new() { ("Expected goals", z[i].Xg.ToString("0.00", Inv)) } });
                T(b, cx - 20, cy - 10, 40, z[i].N.ToString(Inv), 14, MatchDayPlan.Ink(c, n.Of(home).Two), true, 0);
            }
        }
    }

    // ---- who stands out ----------------------------------------------------------------------------------------------------------------------------------------

    private static IEnumerable<NowMan> On(NowFacts n) => n.Home.Men.Concat(n.Away.Men);

    // The best of the 22 large, as Home shows your best; under him who leads in what, each named once. Only what somebody has really done
    private static void Best(Bx page, StageFacts f, float x, float y, float w, float h)
    {
        var n = f.Now; var t = TileAt(page, "best", x, y, w, h, "Standing out"); float iw = w - 2; var all = On(n).Where(m => m.Rating > 0).OrderByDescending(m => m.Rating).ToList();
        HomePlan.Aside(t, w, "Standing out", "Both sides"); if (all.Count == 0) return;
        var top = all[0]; uint c = Mark(n, top.Home); const float bh = 118, d = 84; var b = t.Add(new Bx { Y = HeadH, W = iw, H = bh, Fill = Tint(f.Side(top.Home).One, 0.3) });
        HomePlan.Ringed(b, 18, (bh - d) / 2, d, top.P, c, 3);
        string mark = top.Rating.ToString("0.0", Inv); float mw = HomePlan.Slim(mark, 44) + 8, tw = iw - 118 - mw - 20;
        MatchDayPlan.Who(b, 118, 40, tw, top.P, 0, 16); var said = ShapeRule.Stands(top, all).Text; ReportPlan.Fit(b, 118, 56, tw, said == "" ? "Best on the pitch" : said, 14, Soft);
        HomePlan.Big(b, iw - 16 - mw, 28, mw, mark, 44, RatingInk(top.Rating), 1).Live = "mark";
        b.Add(new Bx { W = iw, H = bh, Do = "man:" + top.Id, Lit = true });
        // what is led in, the rarest first
        var used = new HashSet<string> { top.Id }; var rows = new List<(NowMan M, string What, string V)>();
        foreach (var (at, what, how, least) in new[] { (NowRule.Xg, "Expected goals", 'g', 0.1), (NowRule.Key, "Key passes", 'n', 1), (NowRule.Saves, "Saves", 'n', 1), (NowRule.Past, "Dribbles", 'n', 2), (NowRule.Tackle, "Tackles won", 'n', 2), (NowRule.Cut, "Interceptions", 'n', 2), (NowRule.Pass, "Passes", 'n', 5) })
            if (On(n).Where(m => !used.Contains(m.Id) && m.V[at] >= least).OrderByDescending(m => m.V[at]).ThenByDescending(m => m.Rating).FirstOrDefault() is { } m) { used.Add(m.Id); rows.Add((m, what, NowRule.Write(m.V[at], how))); }
        float y0 = HeadH + bh, room = h - 2 - y0; int fit = Math.Min(rows.Count, 4); float rh = room / 4;
        for (int i = 0; i < fit; i++)
        {
            var (m, what, v) = rows[i]; var r = t.Add(new Bx { Y = y0 + i * rh, W = iw, H = rh, Do = "man:" + m.Id, Lit = true }); Hair(r, 0, 0, iw, 0.09f); float face = Math.Min(36, rh - 8), vw = HomePlan.Slim(v, 24) + 6;
            HomePlan.Ringed(r, 16, (rh - face) / 2, face, m.P, Mark(n, m.Home), 2); float lw = Wide(what, 13) + 4;
            Name(r, 16 + face + 10, rh / 2 - 10.5f, iw - face - 50 - vw - lw, m, 14.5f); T(r, iw - 26 - vw - lw, rh / 2 - 9.5f, lw, what, 13, Soft, false, 1);
            HomePlan.Big(r, iw - 16 - vw, rh / 2 - 17, vw, v, 24, White, 1).Live = "v" + i;
        }
    }

    private static void Name(Bx p, float x, float y, float w, NowMan m, float size) { p.Add(new Bx { X = x, Y = y + size * 0.7f - 11, W = FaceIcon, H = 22, Icon = m.P }); ReportPlan.Fit(p, x + FaceIcon + 5, y, w - FaceIcon - 5, m.Says, size, White, true); }

    // Yours who are hurt, booked, tired or failing at something, the most pressing first: why, in words. Their marks and fitness stand in the squad bar
    internal static List<(NowMan M, string Why)> Eye(StageFacts f)
    {
        var all = On(f.Now).ToList();
        return f.Now.Of(f.Now.OursHome).Men.Select(m => (M: m, S: ShapeRule.Stands(m, all))).Where(q => q.S.Bad).OrderByDescending(q => (q.M.Hurt ? 100 : 0) + (q.M.Yellow ? 50 : 0) + (100 - q.M.Fit)).Take(3).Select(q => (q.M, q.S.Text)).ToList();
    }

    private static void Watch(Bx page, StageFacts f, List<(NowMan M, string Why)> l, float x, float y, float w, float h)
    {
        const string title = "Keep an eye on"; var t = TileAt(page, "watch", x, y, w, h, title); float iw = w - 2, rh = (h - 2 - HeadH) / Math.Max(3, l.Count);
        for (int i = 0; i < l.Count; i++)
        {
            var (m, why) = l[i]; var r = t.Add(new Bx { Y = HeadH + i * rh, W = iw, H = rh, Do = "man:" + m.Id, Lit = true }); if (i > 0) Hair(r, 0, 0, iw, 0.09f); float face = Math.Min(38, rh - 6);
            HomePlan.Ringed(r, 16, (rh - face) / 2, face, m.P, Amber, 2); Name(r, 28 + face, rh / 2 - 20, iw - face - 44, m, 14.5f); ReportPlan.Fit(r, 28 + face, rh / 2 + 0.5f, iw - face - 44, why, 13, Amber);
        }
    }

    // Early on, while nobody is tired or booked: who does most for them over the season
    private static void Threats(Bx page, StageFacts f, float x, float y, float w, float h)
    {
        var n = f.Now; const string title = "Their danger men"; var t = TileAt(page, "threats", x, y, w, h, title); HomePlan.Aside(t, w, title, "This season"); float iw = w - 2, rh = (h - 2 - HeadH) / 4;
        var l = n.Of(!n.OursHome).Men.Where(m => f.Season.ContainsKey(m.Id)).Select(m => (M: m, S: f.Season[m.Id])).Where(q => q.S.Said != "").OrderByDescending(q => q.S.Rating).Take(4).ToList();
        for (int i = 0; i < l.Count; i++)
        {
            var (m, s) = l[i]; var r = t.Add(new Bx { Y = HeadH + i * rh, W = iw, H = rh, Do = "man:" + m.Id, Lit = true }); if (i > 0) Hair(r, 0, 0, iw, 0.09f); float face = Math.Min(32, rh - 8);
            r.Add(new Bx { X = 16, Y = (rh - face) / 2, W = face, H = face, Face = m.P }); Name(r, 28 + face, rh / 2 - 10.5f, 150, m, 14.5f);
            T(r, iw - 200, rh / 2 - 9.5f, 130, s.Said, 13.5f, Soft, false, 1); T(r, iw - 66, rh / 2 - 10.5f, 50, s.Rating.ToString("0.00", Inv), 15, RatingInk(s.Rating), true, 1);
        }
    }

    // Before the first shot: how the last ones between the two ended
    private static void Met(Bx page, StageFacts f, float x, float y, float w, float h)
    {
        const string title = "Last meetings"; var t = TileAt(page, "met", x, y, w, h, title); float iw = w - 2, rh = (h - 2 - HeadH) / 5;
        HomePlan.Aside(t, w, title, "From your side");
        for (int i = 0; i < Math.Min(5, f.Meetings.Count); i++)
        {
            var g = f.Meetings[i]; var r = t.Add(new Bx { Y = HeadH + i * rh, W = iw, H = rh }); if (i > 0) Hair(r, 0, 0, iw, 0.09f);
            HomePlan.Form(r, 16, rh / 2 - 11, 22, new() { g.Result }); T(r, 50, rh / 2 - 9.5f, 120, g.Day, 13.5f, Soft); T(r, 170, rh / 2 - 9.5f, 90, g.Home ? "Home" : "Away", 13.5f, Soft); T(r, iw - 76, rh / 2 - 10.5f, 60, g.Score, 15, White, true, 1);
        }
    }

    // ---- the table and the dugout --------------------------------------------------------------------------------------------------------------------------------

    private static void Table(Bx page, StageFacts f, float x, float y, float w, float h)
    {
        const string title = "Live table"; var t = TileAt(page, "table", x, y, w, h, title, "table"); HomePlan.Aside(t, w, title, f.League.Name);
        var d = new DayFacts { OursHome = f.Now.OursHome, Settled = true }; d.Home.H = f.Home; d.Away.H = f.Away; d.Table.AddRange(f.Table); MatchDayPlan.LeagueRows(t, d, 0, HeadH, w - 2, h - 2 - HeadH, false);
    }

    private static void Advice(Bx page, StageFacts f, float x, float y, float w, float h)
    {
        const string title = "From the dugout"; var t = TileAt(page, "advice", x, y, w, h, title); float iw = w - 2;
        if (f.Advice == "") { T(t, 16, HeadH + 20, iw - 32, "Nothing from your staff yet", 14, Soft); return; }
        if (f.AdviceOf > 1) { ClubPlan.Arrow(t, iw - 32, f.AdviceAt < f.AdviceOf ? "tip:next" : null, false); ClubPlan.Arrow(t, iw - 116, f.AdviceAt > 1 ? "tip:back" : null, true); T(t, iw - 90, 9, 58, $"{f.AdviceAt} of {f.AdviceOf}", 13, Soft, false, 0); }
        const float face = 46; t.Add(new Bx { X = 14, Y = HeadH + 13, W = face, H = face, Face = f.Adviser }); float tx = 14 + face + 12, tw = iw - tx - 14;
        T(t, tx, HeadH + 11, tw, f.Adviser.Name, 14, White, true, -1, f.Adviser); float z = 13.5f; int lines = ReportPlan.Lines(f.Advice, z, tw); while (z > 11 && lines > 4) { z -= 0.5f; lines = ReportPlan.Lines(f.Advice, z, tw); }
        t.Add(new Bx { X = tx, Y = HeadH + 33, W = tw, H = ReportPlan.High(lines, z), Text = f.Advice, Size = z, Ink = Txt, Wrap = true });
        float bw = Wide("Do it", 14, true) + 40; MatchDayPlan.Press(t, 14, h - 49, bw, 34, "Do it", "tip:do", true); MatchDayPlan.Press(t, 22 + bw, h - 49, 100, 34, "Dismiss", "tip:off", false);
        if (f.Does != "") ReportPlan.Fit(t, 134 + bw, h - 42, iw - 148 - bw, f.Does, 13, Soft);
    }
}
