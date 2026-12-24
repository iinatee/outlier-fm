using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

// One player's match, opened by a press on him anywhere in a match: on the page, in the squad bar, during a highlight (Nathan 24 Dec 2026 01:57: "Player click
// doesn't work here, which is where I wanted the stat and pie chart. The same should happen mid highlight. this menu isn't bad but needs polishing"). Built like
// the player's pop-up outside a match: the pizza, and every figure with all 22 on its line. FM's own actions for him are the buttons at the foot.
internal sealed class StageMan
{
    public string Roles = "";                                               // "Advanced Playmaker, Attacking Midfielder"
    public readonly List<(string What, string Value, int Pct)> Season = new(); public string Against = ""; public int Score;       // the pop-up's pizza
    public readonly List<(string What, string Value)> Facts = new(); public readonly List<(string Opp, string Score, double Mark)> Last = new();
}

internal static partial class MatchStage
{
    internal const float CardW = 1560, CardH = 700;

    internal static Bx Card(StageFacts f, NowMan m, StageMan k, bool season, float w, float h)
    {
        var page = new Bx { W = w, H = h }; page.Add(new Bx { Key = "shade", W = w, H = h, Fill = 0x070A0E, FillA = 0.66f, Do = "close" });
        var n = f.Now; var s = n.Of(m.Home); uint c = Mark(n, m.Home); bool ours = m.Home == n.OursHome; var all = On(n).ToList();
        var card = page.Add(new Bx { Key = "card", X = R((w - CardW) / 2), Y = R((h - CardH) / 2), W = CardW, H = CardH, Fill = Ground, Edge = 0x56687D, Round = 10, Do = "card" }); float iw = CardW - 2;
        // who he is, in his club's colours
        const float hh = 124; HomePlan.Sides(card, iw, hh, f.Side(m.Home), null, iw * 0.42f, false);
        HomePlan.Ringed(card, 24, 12, 100, m.P, c, 3);
        float x = 144, nw = HomePlan.Slim(m.P.Name, 36) + 8; var plate = HomePlan.Plate(card, x, 14, Math.Max(nw + 220, 560), 96); plate.FillA = 0.7f;
        HomePlan.Big(plate, 16, 4, nw, m.P.Name, 36); Pill(plate, 16 + nw + 6, 31, 58, 23, NowRule.Place(m.Pos), Spots.Colour(m.Pos), 13); T(plate, 16 + nw + 76, 21, 130, MatchNowCard.Time(n, m), 14, Txt);
        ReportPlan.Fit(plate, 16, 61, plate.W - 32, MatchDayPlan.Joined("Number " + m.No, s.Team.Name, k.Roles), 14.5f, Txt);
        // how he is, and his mark among all who are on
        float right = iw - 24; ClubPlan.Arrow(card, right - 26, "man:next", false); ClubPlan.Arrow(card, right - 58, "man:back", true); right -= 76;
        string mark = m.Rating.ToString("0.0", Inv); float mw = HomePlan.Slim(mark, 58) + 10; HomePlan.Big(card, right - mw, 20, mw, mark, 58, RatingInk(m.Rating), 1).Live = "mark"; right -= mw + 14;
        var rated = all.Where(q => q.Rating > 0).ToList(); T(card, right - 110, 40, 110, "Rating", 13.5f, Soft, false, 1); T(card, right - 110, 60, 110, $"{NowRule.Nth(1 + rated.Count(q => q.Rating > m.Rating))} of {rated.Count}", 14.5f, White, true, 1); right -= 150;
        T(card, right - 200, 28, 90, "Condition", 13.5f, Soft); T(card, right - 60, 27, 60, $"{m.Fit:0}%", 14.5f, White, true, 1); card.Add(new Bx { X = right - 200, Y = 52, W = 200, H = 7, Fill = Track, Round = 3.5f }); card.Add(new Bx { X = right - 200, Y = 52, W = 2 * (float)m.Fit, H = 7, Fill = MatchShapePlan.FitInk(m.Fit), Round = 3.5f });
        T(card, right - 200, 72, 110, "Body language", 13.5f, Soft); T(card, right - 90, 71.5f, 90, m.Mood, 14.5f, MatchShapePlan.MoodInk(m.MoodLevel) is var ink && ink == Soft ? White : ink, true, 1);
        Hair(card, 0, hh, iw, 0.14f);

        const float foot = 62; float y = hh + Gap, th = CardH - 2 - y - foot, a = 500, d = 398, b = iw - 4 * Gap - a - d;
        Pizza(card, f, m, k, season, Gap, y, a, th, c); Lines(card, f, m, all, 2 * Gap + a, y, b, th, c); float rx = 3 * Gap + a + b;
        if (s.Heat.Grids.ContainsKey(m.No)) Where(card, f, m, rx, y, d, th, c); else This(card, k, rx, y, d, th);

        // what FM lets you do with him
        float bx = Gap, by = CardH - 2 - foot + 14;
        if (ours) foreach (var (text, act) in new[] { ("Substitute", "say:sub:"), ("Roles", "say:role:"), ("Player instructions", "say:inst:"), ("Touchline shouts", "say:shout:"), ("Tweaks", "say:tweak:") }) { float q = Wide(text, 14, true) + 36; MatchDayPlan.Press(card, bx, by, q, 34, text, act + m.No, act == "say:sub:"); bx += q + 8; }
        else { MatchDayPlan.Press(card, bx, by, 210, 34, "Opposition instructions", "say:oppo:" + m.No, true); }
        T(card, iw - 330, by + 7, 316, "Click outside to close", 13.5f, Soft, false, 1);
        return page;
    }

    // How far up among all: 100 the best of them, 0 the last. Equals share a place, as in the ranks beside the lines
    internal static int Place(List<NowMan> all, NowMan m, int at, bool less) => 1 + all.Count(z => less ? z.V[at] < m.V[at] : z.V[at] > m.V[at]);
    internal static int Pct(List<NowMan> all, NowMan m, int at, bool less) => double.IsNaN(m.V[at]) || !less && m.V[at] <= 0 || all.Count < 2 ? 0 : (int)Math.Round(100.0 * (all.Count - Place(all, m, at, less)) / (all.Count - 1));
    private static string Whose(NowMan m) => m.Says + (m.Says.EndsWith("s", StringComparison.Ordinal) ? "\u2019" : "\u2019s");
    private static string Told(NowMan m, MatchNowCard.Line l) => NowRule.Write(m.V[l.At], l.How) + (l.How == 'k' ? " km" : "") + (l.Of >= 0 && m.V[l.Of] > 0 ? $" of {m.V[l.Of]:0}" : "");

    private static void Pizza(Bx card, StageFacts f, NowMan m, StageMan k, bool season, float x, float y, float w, float h, uint c)
    {
        var t = TileAt(card, "pizza", x, y, w, h, $"{Whose(m)} {(season ? "season" : "match")}"); float iw = w - 2, right = iw - 6; right = Tab(t, right, "This season", season, "pie:season", c); Tab(t, right, "This match", !season, "pie:match", c);
        var all = On(f.Now).ToList(); var l = season ? k.Season : MatchNowCard.Lines(m).Where(q => q.At is not (NowRule.Foul or NowRule.Km)).Select(q => (q.Name, Told(m, q), Pct(all, m, q.At, q.Less))).ToList();
        float ih = h - 2 - HeadH - 34, d = Math.Min(ih - 96, iw - 246), cx = iw / 2, cy = HeadH + ih / 2 + 2;
        HomePlan.Wheel(t, l.Select(q => new Spoke { Label = q.Item1, Value = q.Item3, Low = 0, High = 100 }).ToList(), cx - d / 2, cy - d / 2, d);
        for (int i = 0; i < l.Count; i++)
        {
            double a = i * 2 * Math.PI / l.Count; float sx = (float)Math.Sin(a), sy = -(float)Math.Cos(a), px = cx + (d / 2 + 14) * sx, py = cy + (d / 2 + 14) * sy; sbyte al = Math.Abs(sx) < 0.2f ? (sbyte)0 : sx > 0 ? (sbyte)-1 : (sbyte)1; if (al == 0) py += sy < 0 ? -12 : 10;
            float room = al == 0 ? 200 : al < 0 ? iw - px - 8 : px - 8, lx = al == 0 ? px - 100 : al < 0 ? px : 8; py = Math.Clamp(py, HeadH + 24, HeadH + ih - 14);
            T(t, lx, py - 19, room, l[i].Item2, 15, White, true, al); ReportPlan.Fit(t, lx, py, room, l[i].Item1, 12.5f, Soft, false, al);
        }
        Hair(t, 16, h - 36, iw - 32, 0.1f); T(t, 16, h - 30, iw - 32, season ? k.Against : $"Against the other {all.Count - 1} on the pitch", 13, Soft, false, 0);
    }

    // Every figure with all 22 on a line, he large and in his colour: how the pop-up's Data shows them
    private static void Lines(Bx card, StageFacts f, NowMan m, List<NowMan> all, float x, float y, float w, float h, uint c)
    {
        var t = TileAt(card, "lines", x, y, w, h, "Against all 22"); float iw = w - 2; var l = MatchNowCard.Lines(m); const float head = 25; float rh = (h - 2 - HeadH - head - 4) / l.Length; const float nameW = 152, valW = 82, pctW = 52; float sx = 16 + nameW, sw = iw - sx - valW - pctW - 30;
        T(t, sx, HeadH + 5, sw, "Fewer", 12, Mute); T(t, sx, HeadH + 5, sw, "More", 12, Mute, false, 1); T(t, iw - 16 - pctW - 8 - valW, HeadH + 5, valW, "Value", 12, Mute, false, 1); T(t, iw - 12 - pctW, HeadH + 5, pctW, "Rank", 12, Mute, false, 0);
        for (int i = 0; i < l.Length; i++)
        {
            var q = l[i]; var r = t.Add(new Bx { Y = HeadH + head + i * rh, W = iw, H = rh }); if (i % 2 == 0) { r.Fill = White; r.FillA = 0.022f; } float mid = rh / 2; double v = m.V[q.At], most = Math.Max(all.Max(z => z.V[q.At]), 1e-6); int pct = Pct(all, m, q.At, q.Less), rank = Place(all, m, q.At, q.Less); bool told = v > 0; uint ink = told ? Scale.Band(pct) : Mute;
            T(r, 16, mid - 10, nameW, q.Name, 14, Txt);
            var others = all.Where(z => z != m).Select(z => (float)(z.V[q.At] / most)).Distinct().ToArray(); float at = (float)(v / most);
            r.Add(new Bx { X = sx, W = sw, H = rh, Sig = string.Join(",", others) + at, Draw = p => { p.Line(6, mid, sw - 6, mid, 0x3A4757, 1, 1.5f); foreach (float o in others) p.Disc(6 + o * (sw - 12), mid, 3, 0x8592A3, 0.75f); if (told) { p.Line(6, mid, 6 + at * (sw - 12), mid, ink, 1, 3); p.Disc(6 + at * (sw - 12), mid, 6.5f, White, 1); } } });
            T(r, iw - 16 - pctW - 8 - valW, mid - 10.5f, valW, Told(m, q), 14.5f, v > 0 ? White : Soft, true, 1);
            if (told) { var b = r.Add(new Bx { X = iw - 12 - pctW + 4, Y = mid - 11, W = pctW - 8, H = 22, Fill = ink, Round = 4 }); T(b, 0, 2, pctW - 8, NowRule.Nth(rank), 13, Dark, true, 0); } else T(r, iw - 12 - pctW, mid - 10, pctW, "-", 14, Mute, false, 0);
        }
    }

    private static void Where(Bx card, StageFacts f, NowMan m, float x, float y, float w, float h, uint c)
    {
        var n = f.Now; var s = n.Of(m.Home); var t = TileAt(card, "where", x, y, w, h, $"Where {m.Says} played"); float iw = w - 2, pw = iw - 28, ph = R(pw * 0.6f);
        s.Heat.Grids.TryGetValue(m.No, out var grid); var one = new TeamHeatPlan(); one.Add(grid, s.Heat.Across, s.Heat.Along); var strong = one.Strength(); if (one.Turned != s.Heat.Turned) Array.Reverse(strong);
        MatchNowPlan.Field(t, 14, HeadH + 14, pw, ph, MatchNowPlan.Picture(strong, s.Heat.Across, s.Heat.Along, c, m.Home, $"man{m.Id}-{s.Heat.Round}"));
        var (al, ac) = MatchNowCard.Middle(grid, s.Heat.Across, s.Heat.Along, s.Heat.Turned); T(t, 14, HeadH + 20 + ph, pw, MatchNowCard.Where(al, ac), 13.5f, Soft);
        MatchNowPlan.Way(t, 0, 9, iw - 14, m.Home);
        // whom he found: the three he passed to most
        float y1 = HeadH + 52 + ph, rh = (h - 2 - y1 - 30) / 3; Hair(t, 14, y1, pw, 0.11f); T(t, 14, y1 + 7, pw, "Passed to most", 13.5f, Head, true); int me = s.Net?.Men.FindIndex(q => q.No == m.No) ?? -1; if (me < 0) return;
        var to = s.Net.From[me].OrderByDescending(q => q.Scale).Take(3).ToList();
        for (int i = 0; i < to.Count; i++)
        {
            var q = s.Net.Men[to[i].To]; var r = t.Add(new Bx { X = 14, Y = y1 + 30 + i * rh, W = pw, H = rh }); r.Add(new Bx { Y = rh / 2 - 14, W = 28, H = 28, Face = q.P }); r.Add(new Bx { X = 38, Y = rh / 2 - 11, W = FaceIcon, H = 22, Icon = q.P }); T(r, 59, rh / 2 - 10, 130, q.Name, 14, White, true);
            float bw = pw - 196; r.Add(new Bx { X = 190, Y = rh / 2 - 3.5f, W = bw, H = 7, Fill = Track, Round = 3.5f }); r.Add(new Bx { X = 190, Y = rh / 2 - 3.5f, W = bw * Math.Clamp(to[i].Scale / to[0].Scale * 0.95f, 0.05f, 1), H = 7, Fill = c, Round = 3.5f });
        }
    }

    // In the first minutes there is no map of him: his season has the room
    private static void This(Bx card, StageMan k, float x, float y, float w, float h)
    {
        var t = TileAt(card, "season", x, y, w, h, "Coming into this match"); float iw = w - 2, rh = 40, y0 = HeadH + 8;
        for (int i = 0; i < k.Facts.Count; i++) { var (what, v) = k.Facts[i]; if (i > 0) Hair(t, 16, y0 + i * rh, iw - 32, 0.09f); T(t, 16, y0 + i * rh + 10, 200, what, 14, Soft); T(t, iw - 176, y0 + i * rh + 9, 160, v, 15, White, true, 1); }
        float y1 = y0 + k.Facts.Count * rh + 8; Hair(t, 0, y1, iw, 0.12f); T(t, 16, y1 + 9, iw - 32, "Last five", 13.5f, Head, true); float q = Math.Min(42, (h - 2 - y1 - 38) / 5);
        for (int i = 0; i < k.Last.Count; i++) { var (o, s, r) = k.Last[i]; float yy = y1 + 34 + i * q; T(t, 16, yy + q / 2 - 10, 180, o, 14, Txt); T(t, 200, yy + q / 2 - 10, 70, s, 14, Soft, false, 1); T(t, iw - 76, yy + q / 2 - 10.5f, 60, r.ToString("0.00", Inv), 15, RatingInk(r), true, 1); }
    }
}
