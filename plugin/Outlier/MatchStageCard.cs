using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

// One player's match, opened by a press on him anywhere in a match: on the page, in the squad bar, during a highlight (owner 24 Dec 2026 01:57: "Player click
// doesn't work here, which is where I wanted the stat and pie chart. The same should happen mid highlight. this menu isn't bad but needs polishing"). Built like
// the player's pop-up outside a match: the pizza, and every figure with all 22 on its line. FM's own actions for him are the buttons at the foot.
internal sealed class StageMan
{
    public string Roles = "";                                               // "Advanced Playmaker, Attacking Midfielder"
    public readonly List<(string What, string Value, int Pct)> Season = new(); public string Against = ""; public int Score;       // the pop-up's pizza
    // By Season's What: where he stands among those of his position. Mean: their average, as Value is written; Part, Middle: he and the average, as parts of the most any of them has
    public readonly Dictionary<string, (string Median, string Mean, float Part, int Rank, int Of)> Among = new();
    public readonly List<(string What, string Value)> Facts = new(); public readonly List<(string Opp, string Score, double Mark)> Last = new();
    public bool Settled, Awaits;                                            // FM has said what it will of his season; Awaits: the league he is compared with isn't read yet
    public int Suits; public string Best = "";                              // the places of those he is compared with, and what one of them is called: FM's best position of his
    public bool Listed; public readonly Dictionary<string, List<(string Name, string Do)>> Lists = new();      // Listed: FM's menu of him was read; Lists: what it offers: "role" and "oop" (his roles), "shout", "tweak"
}

internal static partial class MatchStage
{
    internal const float CardW = 1560, CardH = 700, BenchW = 1180;

    internal static bool Played(NowFacts n, NowMan m) => n.Of(m.Home).Men.Contains(m) || m.On > 0 || m.Off > 0;
    // What his card shows: his season where that was chosen (StageCard.OnSeason), else this match from the first second on, for whoever plays or has played in it. It was his season for
    // the first 15 minutes (owner 28 Dec 2026: "when loading into a match, it doesn't default to the player's season comparison"). Who hasn't played has only his season
    internal static bool OnSeason(NowFacts n, NowMan m, bool asked) => !Played(n, m) || asked;

    // Whether his card can be drawn whole: his season where it is shown (its profile, or in the place of a map), and his map's picture
    internal static bool Ready(NowFacts n, NowMan m, StageMan k, bool season)
    {
        var heat = n.Of(m.Home).Heat; bool map = Played(n, m) && heat.Grids.ContainsKey(m.No);
        return (k.Settled || k.Awaits || !season && map) && (!map || heat.Pics.GetValueOrDefault(m.No) != null);
    }
    // He plays elsewhere than those his season is compared with play: "Best position: winger". "": he doesn't, or it isn't known
    internal static string Elsewhere(NowMan m, StageMan k)
    {
        int at = Spots.Line(m.Pos).Row == 6 ? Spots.Mask("ST") : Spots.Plain(m.Pos); return at == 0 || k.Suits == 0 || k.Best == "" || (at & k.Suits) != 0 ? "" : "Best position: " + k.Best;
    }

    // The men the two arrows go through: those on the pitch; then, of your own side, those beside it
    internal static NowMan Next(NowFacts n, NowMan m, int step)
    {
        var s = n.Of(m.Home); var l = s.Men.Contains(m) || m.Home != n.OursHome ? s.Men : s.Rest; int i = l.IndexOf(m); return i < 0 || l.Count == 0 ? m : l[(i + step + l.Count) % l.Count];
    }

    // menu: FM's own menu of him can be opened from here (the squad bar is there). pick: what the page under it can do with him ("pick:<his number>")
    internal static Bx Card(StageFacts f, NowMan m, StageMan k, bool season, float w, float h, bool menu = true, string pick = null)
    {
        var page = new Bx { W = w, H = h }; Shade(page, w, h);
        var n = f.Now; var s = n.Of(m.Home); uint c = Mark(n, m.Home); bool ours = m.Home == n.OursHome, played = Played(n, m), on = s.Men.Contains(m); var all = On(n).ToList(); if (!all.Contains(m)) all.Add(m);
        float cw = played ? CardW : BenchW; season |= !played;
        var card = page.Add(new Bx { Key = "card", X = R((w - cw) / 2), Y = R((h - CardH) / 2), W = cw, H = CardH, Fill = Ground, Edge = Olr.ActionEdge, Round = 10, Do = "card" }); float iw = cw - 2;
        // who he is, in his club's colours
        const float hh = 124; float field = R(iw * 0.45f); HomePlan.Fields(card, iw, hh, field, f.Side(m.Home), null, 9, false);
        HomePlan.Ringed(card, 24, 12, 100, m.P, c, 3);
        // how he is, and his mark among all who are on; only what is known of him
        float right = iw - 24; ClubPlan.Arrow(card, right - 26, "man:next", false); ClubPlan.Arrow(card, right - 58, "man:back", true); right -= 76;
        if (m.Rating > 0)
        {
            string mark = m.Rating.ToString("0.0", Inv); float mw = HomePlan.Slim(mark, 58) + 10; HomePlan.Big(card, right - mw, 20, mw, mark, 58, RatingInk(m.Rating), 1).Live = "mark"; right -= mw + 14;
            var rated = all.Where(q => q.Rating > 0).ToList(); T(card, right - 110, 40, 110, "Rating", 13.5f, Soft, false, 1); T(card, right - 110, 60, 110, $"{NowRule.Nth(1 + rated.Count(q => q.Rating > m.Rating))} of {rated.Count}", 14.5f, White, true, 1).Live = "rank"; right -= 150;
        }
        bool fit = m.Fit > 0, mood = m.Mood != ""; float fy = mood ? 28 : 44, my = fit ? 72 : 52;
        if (fit) { float v = (float)Math.Min(100, m.Fit); T(card, right - 200, fy, 90, "Condition", 13.5f, Soft); T(card, right - 60, fy - 1, 60, $"{v:0}%", 14.5f, White, true, 1).Live = "fits"; card.Add(new Bx { X = right - 200, Y = fy + 24, W = 200, H = 7, Fill = Track, Round = 4 }); card.Add(new Bx { X = right - 200, Y = fy + 24, W = 2 * v, H = 7, Fill = MatchShapePlan.FitInk(v), Round = 4, Live = "fit" }); }
        if (mood) { uint ink = MatchShapePlan.MoodInk(m.MoodLevel) is var its && its == Soft ? White : its; bool brief = Wide(m.Mood, 14.5f, true) <= 90;
            // long ones have the whole line, and say by themselves what they are about
            if (brief) { T(card, right - 200, my, 110, "Body language", 13.5f, Soft); T(card, right - 90, my - 0.5f, 90, m.Mood, 14.5f, ink, true, 1); } else MatchShapePlan.Mood(card.Add(new Bx { X = right - 200, Y = my - 8, W = 200, H = 38 }), 0, 38, 200, 14.5f, m); }
        if (fit || mood) right -= 216;
        float x = 144, room = right - x - 16; string name = m.P.Is ? m.P.Name : m.Says, time = played ? MatchNowCard.Time(n, m) : "on the bench"; float big = 36, tw = Wide(time, 14) + 6; while (big > 20 && HomePlan.Slim(name, big) + 8 + 92 + tw + 16 > room) big--;
        float nw = HomePlan.Slim(name, big) + 8; var plate = HomePlan.Plate(card, x, 14, Math.Min(room, Math.Max(nw + 92 + tw + 16, field - x - 12)), 96);
        HomePlan.Big(plate, 16, 4 + (36 - big) * 0.7f, nw, name, big); string place = m.Pos != 0 ? NowRule.Place(m.Pos) : ""; if (place != "") Pill(plate, 16 + nw + 6, 31, 58, 23, place, Spots.Colour(m.Pos), 13); T(plate, 16 + nw + (place != "" ? 76 : 6), 21, tw, time, 14, Txt).Live = "time";
        ReportPlan.Fit(plate, 16, 61, plate.W - 32, MatchDayPlan.Joined("Number " + m.No, s.Team.Name, k.Roles), 14.5f, Txt);
        Hair(card, 0, hh, iw, 0.14f);

        const float foot = 62; float y = hh + Gap, th = CardH - 2 - y - foot;
        if (played)
        {
            const float a = 500, d = 398; float b = iw - 4 * Gap - a - d, rx = 3 * Gap + a + b;
            Pizza(card, f, m, k, season, all, Gap, y, a, th, c); Lines(card, f, m, all, 2 * Gap + a, y, b, th, c);
            if (s.Heat.Grids.ContainsKey(m.No)) Where(card, f, m, rx, y, d, th, c); else This(card, k, rx, y, d, th);
        }
        else { float a = 640; Pizza(card, f, m, k, true, all, Gap, y, a, th, c); This(card, k, 2 * Gap + a, y, iw - 3 * Gap - a, th); }

        // what FM lets you do with him
        float bx = Gap, by = CardH - 2 - foot + 14; void Do(string text, string act, bool main) { float q = Wide(text, 14, true) + 36; MatchDayPlan.Press(card, bx, by, q, 34, text, act + m.No, main); bx += q + 8; }
        if (ours && on && menu) { Do("Substitute", "say:sub:", true); Do("Roles", "say:role:", false); Do("Player instructions", "say:inst:", false); Do("Touchline shouts", "say:shout:", false); Do("Tweaks", "say:tweak:", false); }
        else if (ours && menu && !m.Red && !(m.Off > 0)) Do("Actions", "say:menu:", true);
        else if (pick != null) Do(pick, "pick:", true);
        else if (!ours && menu) Do("Opposition instructions", "say:oppo:", true);
        T(card, iw - 330, by + 7, 316, "Click outside to close", 13.5f, Soft, false, 1);
        return page;
    }

    // How far up among all: 100 the best of them, 0 the last. Equals share a place, as in the ranks beside the lines
    internal static int Place(List<NowMan> all, NowMan m, int at, bool less) => 1 + all.Count(z => less ? z.V[at] < m.V[at] : z.V[at] > m.V[at]);
    internal static int Pct(List<NowMan> all, NowMan m, int at, bool less) => double.IsNaN(m.V[at]) || !less && m.V[at] <= 0 || all.Count < 2 ? 0 : (int)Math.Round(100.0 * (all.Count - Place(all, m, at, less)) / (all.Count - 1));
    internal static string Whose(NowMan m) => m.Says + (m.Says.EndsWith("s", StringComparison.Ordinal) ? "\u2019" : "\u2019s");
    internal static string Told(NowMan m, MatchNowCard.Line l) => double.IsNaN(m.V[l.At]) ? "" : NowRule.Write(m.V[l.At], l.How) + (l.How == 'k' ? " km" : "") + (l.Of >= 0 && m.V[l.Of] > 0 ? $" of {m.V[l.Of]:0}" : "");

    private static void Pizza(Bx card, StageFacts f, NowMan m, StageMan k, bool season, List<NowMan> all, float x, float y, float w, float h, uint c)
    {
        var t = TileAt(card, "pizza", x, y, w, h, $"{Whose(m)} {(season ? "season" : "match")}"); float iw = w - 2, right = iw - 6; if (Played(f.Now, m)) { right = Tab(t, right, "This season", season, "pie:season", c); Tab(t, right, "This match", !season, "pie:match", c); }
        var l = season ? k.Season : MatchNowCard.Lines(m).Where(q => q.At is not (NowRule.Foul or NowRule.Km)).Select(q => (q.Name, Told(m, q), Pct(all, m, q.At, q.Less))).ToList();
        if (l.Count == 0) { T(t, 16, h / 2, iw - 32, k.Settled ? "No season stats yet" : "Loading", 14, Soft, false, 0); return; }
        float ih = h - 2 - HeadH - 34, d = Math.Min(ih - 96, iw - 246), cx = iw / 2, cy = HeadH + ih / 2 + 2;
        Slices(t, l, cx, cy, d, iw, HeadH + 24, HeadH + ih - 14, !season);
        Hair(t, 16, h - 36, iw - 32, 0.1f); string foot = season ? k.Against : "Compared with all players"; float fz = 13; while (fz > 10 && Wide(foot, fz) > iw - 32) fz -= 0.5f;
        // too long at any size: the score is a word on its own, over the line
        if (Wide(foot, fz) > iw - 32 && foot.LastIndexOf(", ", StringComparison.Ordinal) is > 0 and var cut) { T(t, 16, h - 34, iw - 32, foot[..cut], 11.5f, Soft, false, 0); T(t, 16, h - 19, iw - 32, char.ToUpperInvariant(foot[cut + 2]) + foot[(cut + 3)..], 11.5f, Soft, false, 0); }
        else T(t, 16, h - 23 - fz * 0.55f, iw - 32, foot, fz, Soft, false, 0);
    }

    // A pizza with what each slice stands for written round it: name, value, how it compares (0 to 100)
    private static void Slices(Bx t, List<(string, string, int)> l, float cx, float cy, float d, float iw, float top, float bottom, bool live)
    {
        HomePlan.Wheel(t, l.Select(q => new Spoke { Label = q.Item1, Value = q.Item3, Low = 0, High = 100 }).ToList(), cx - d / 2, cy - d / 2, d, "man");
        for (int i = 0; i < l.Count; i++)
        {
            double a = i * 2 * Math.PI / l.Count; float sx = (float)Math.Sin(a), sy = -(float)Math.Cos(a), px = cx + (d / 2 + 14) * sx, py = cy + (d / 2 + 14) * sy; sbyte al = Math.Abs(sx) < 0.2f ? (sbyte)0 : sx > 0 ? (sbyte)-1 : (sbyte)1; if (al == 0) py += sy < 0 ? -12 : 10;
            float room = al == 0 ? 200 : al < 0 ? iw - px - 8 : px - 8, lx = al == 0 ? px - 100 : al < 0 ? px : 8; py = Math.Clamp(py, top, bottom);
            T(t, lx, py - 19, room, l[i].Item2, 15, White, true, al).Live = live ? "pv" + i : null; ReportPlan.Fit(t, lx, py, room, l[i].Item1, 12.5f, Soft, false, al).About("man", l[i].Item1);
        }
    }

    // Every figure with all 22 on a line, he large and in his colour: how the pop-up's Data shows them
    private static void Lines(Bx card, StageFacts f, NowMan m, List<NowMan> all, float x, float y, float w, float h, uint c)
    {
        var t = TileAt(card, "lines", x, y, w, h, "Compared with all players"); float iw = w - 2; var l = MatchNowCard.Lines(m); const float head = 25; float rh = (h - 2 - HeadH - head - 4) / l.Length; const float nameW = 152, valW = 82, pctW = 52; float sx = 16 + nameW, sw = iw - sx - valW - pctW - 30;
        T(t, sx, HeadH + 5, sw, "Fewer", 12, Mute); T(t, sx, HeadH + 5, sw, "More", 12, Mute, false, 1); T(t, iw - 16 - pctW - 8 - valW, HeadH + 5, valW, "Value", 12, Mute, false, 1); T(t, iw - 12 - pctW, HeadH + 5, pctW, "Rank", 12, Mute, false, 0);
        for (int i = 0; i < l.Length; i++)
        {
            var q = l[i]; var r = t.Add(new Bx { Y = HeadH + head + i * rh, W = iw, H = rh }).About("man", q.Name); if (i % 2 == 0) { r.Fill = White; r.FillA = 0.022f; } float mid = rh / 2; double v = m.V[q.At], most = Math.Max(all.Max(z => z.V[q.At] > 0 ? z.V[q.At] : 0), 1e-6); int pct = Pct(all, m, q.At, q.Less), rank = Place(all, m, q.At, q.Less); bool told = v > 0; uint ink = told ? Scale.Band(pct) : Mute;
            T(r, 16, mid - 10, nameW, q.Name, 14, Txt);
            var others = all.Where(z => z != m && !double.IsNaN(z.V[q.At])).Select(z => (float)(z.V[q.At] / most)).Distinct().ToArray(); float at = (float)(v / most);
            r.Add(new Bx { X = sx, W = sw, H = rh, Sig = string.Join(",", others) + at, Draw = p => { p.Line(6, mid, sw - 6, mid, Olr.Edge, 1, 1.5f); foreach (float o in others) p.Disc(6 + o * (sw - 12), mid, 3, Olr.Mute, 0.75f); if (told) { p.Line(6, mid, 6 + at * (sw - 12), mid, ink, 1, 3); p.Disc(6 + at * (sw - 12), mid, 6.5f, White, 1); } } });
            ReportPlan.Fit(r, iw - 16 - pctW - 8 - valW, mid - 10.5f, valW, Told(m, q), 14.5f, v > 0 ? White : Soft, true, 1);
            if (told) { var b = r.Add(new Bx { X = iw - 12 - pctW + 4, Y = mid - 11, W = pctW - 8, H = 22, Fill = ink, Round = 4 }); T(b, 0, 2, pctW - 8, NowRule.Nth(rank), 13, Dark, true, 0); } else T(r, iw - 12 - pctW, mid - 10, pctW, "-", 14, Mute, false, 0);
        }
    }

    private static void Where(Bx card, StageFacts f, NowMan m, float x, float y, float w, float h, uint c)
    {
        var n = f.Now; var s = n.Of(m.Home); string title = "Heat map"; if (MatchNowPlan.Caps(title) > w - 32 - MatchNowPlan.Room("Attacking this way", 13) - 28) title = "On the pitch"; var t = TileAt(card, "where", x, y, w, h, title); float iw = w - 2, pw = iw - 28, ph = R(pw * 0.6f);
        s.Heat.Grids.TryGetValue(m.No, out var grid);
        MatchNowPlan.Field(t, 14, HeadH + 14, pw, ph, s.Heat.Pics.GetValueOrDefault(m.No));
        var (al, ac) = MatchNowCard.Middle(grid, s.Heat.Across, s.Heat.Along, s.Heat.Turned); T(t, 14, HeadH + 20 + ph, pw, MatchNowCard.Where(al, ac), 13.5f, Soft);
        MatchNowPlan.Way(t, 0, 9, iw - 14, m.Home);
        // whom he found: the three he passed to most
        int me = s.Net?.Men.FindIndex(q => q.No == m.No) ?? -1; if (me < 0 || me >= s.Net.From.Count || s.Net.From[me].Count == 0) return;
        float y1 = HeadH + 52 + ph, rh = (h - 2 - y1 - 30) / 3; Hair(t, 14, y1, pw, 0.11f); T(t, 14, y1 + 7, pw, "Most frequent pass target", 13.5f, Head, true);
        var to = s.Net.From[me].OrderByDescending(q => q.Scale).Take(3).ToList();
        for (int i = 0; i < to.Count; i++)
        {
            var q = s.Net.Men[to[i].To]; var r = t.Add(new Bx { X = 14, Y = y1 + 30 + i * rh, W = pw, H = rh }); r.Add(new Bx { Y = rh / 2 - 14, W = 28, H = 28, Face = q.P }); r.Add(new Bx { X = 38, Y = rh / 2 - 11, W = FaceIcon, H = 22, Icon = q.P }); Named(r, 59, rh / 2 - 10, 126, q.Name, 14);
            float bw = pw - 196; r.Add(new Bx { X = 190, Y = rh / 2 - 3.5f, W = bw, H = 7, Fill = Track, Round = 4 }); r.Add(new Bx { X = 190, Y = rh / 2 - 3.5f, W = bw * Math.Clamp(to[i].Scale / to[0].Scale * 0.95f, 0.05f, 1), H = 7, Fill = c, Round = 4 });
        }
    }

    // In the first minutes there is no map of him: his season has the room
    private static void This(Bx card, StageMan k, float x, float y, float w, float h)
    {
        var t = TileAt(card, "season", x, y, w, h, "Season stats"); float iw = w - 2, rh = 40, y0 = HeadH + 8;
        for (int i = 0; i < k.Facts.Count; i++) { var (what, v) = k.Facts[i]; if (i > 0) Hair(t, 16, y0 + i * rh, iw - 32, 0.09f); T(t, 16, y0 + i * rh + 10, 200, what, 14, Soft); T(t, iw - 176, y0 + i * rh + 9, 160, v, 15, White, true, 1); }
        float y1 = y0 + k.Facts.Count * rh + 8; Hair(t, 0, y1, iw, 0.12f); T(t, 16, y1 + 9, iw - 32, "Last five", 13.5f, Head, true); float q = Math.Min(42, (h - 2 - y1 - 38) / 5);
        for (int i = 0; i < k.Last.Count; i++) { var (o, s, r) = k.Last[i]; float yy = y1 + 34 + i * q; T(t, 16, yy + q / 2 - 10, 180, o, 14, Txt); T(t, 200, yy + q / 2 - 10, 70, s, 14, Soft, false, 1); T(t, iw - 76, yy + q / 2 - 10.5f, 60, r.ToString("0.00", Inv), 15, RatingInk(r), true, 1); }
    }
}
