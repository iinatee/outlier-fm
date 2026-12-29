using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

// The match screens drawn anew (owner 24 Dec 2026 01:57, on 0.20: "None of this suits the style of the outlier menus we've got ... It has no life or
// character. It doesn't actually show any data"; "The scale of the UI should be the same as the out of match menus"): Home's band and tiles and Team News'
// pitch in place of the bare lists of v2. All in the menus' units; the page zooms them for a match's screen (Bx.Zoom). A tile stands only while it has
// something to say: early in a match its place goes to what is known of the season. Nothing here asks FM: MatchNow and its like do (StageRead what is
// known before a match). Each tile is asked for by itself (Part), as the match page is lived on while its parts change; FM's own live pitch lies under the
// page and is seen through a hole in it (Hole).
// No Unity or FM types (pictures: tools/club-preview/MatchStages.cs, pages "stage-").

// What the page says besides the match itself: known before it began
internal sealed class StageFacts
{
    public NowFacts Now = new(); public Named League = new() { Kind = 2 };
    public readonly HomeSide Home = new(), Away = new();                       // form, place, colours
    public readonly Dictionary<string, (string Said, double Rating)> Season = new();      // by NowMan.Id: what he has done this season ("5 goals"), his average
    public readonly List<Game> Meetings = new();
    public readonly List<CompRow> Table = new();
    public Named Adviser = new(); public string Said = ""; public uint SaidOn, SaidInk;      // the last line of the commentary, on the colour FM gives it
    public string Advice = "", Does = ""; public int AdviceAt = 1, AdviceOf = 1;
    public GridState Grid = new();                                    // what is chosen on the match page of 0.23 (MatchGrid.cs)
    public readonly List<SetLine> Set = new(); public bool Waits; public string Waiting = ""; public readonly List<(NowMan Off, NowMan On)> Coming = new();      // Coming: changes FM makes at the next break in play; the team's instructions, in the order of SetRule.All; whether anything waits to be confirmed, and what
    public string View = "ratings";                                          // the pitch: ratings, live, passes, heat
    public HomeSide Side(bool home) => home ? Home : Away;
}

internal static partial class MatchStage
{
    internal const float Side = 20, Gap = 14, Top = 10, Foot = 10, BandH = 168, PitchW = 1072;
    internal const uint Ground = Olr.Well, Dark = Olr.Deep, Amber = Olr.Amber, Track = Olr.Lifted, Yellow = Olr.Gold;
    internal static float R(float v) => MathF.Round(v);

    // the room it is drawn for, and the least it can do with at the menus' size
    internal const float FullW = 2257, FullH = 750, LeastW = 2180, LeastH = 716;
    internal static readonly string[] Parts = { "ground", "band", "pitch", "stats", "shots", "best", "watch", "table", "advice" };

    internal static Bx Build(StageFacts f, float w, float h) { var page = new Bx { W = w, H = h }; foreach (string k in Parts) page.Add(Part(f, k, w, h)); return page; }

    internal static Bx Part(StageFacts f, string key, float w, float h)
    {
        var page = new Bx { W = w, H = h }; var n = f.Now; const float under = 214;
        float y = Top + BandH + Gap, low = h - Foot - y, cw = R((w - 2 * Side - PitchW - 3 * Gap) / 3), x1 = Side + PitchW + Gap, x2 = x1 + cw + Gap, x3 = x2 + cw + Gap, w3 = w - Side - x3, over = low - under - Gap, y2 = y + over + Gap;
        switch (key)
        {
            case "ground": Below(page, w, h); break;
            case "band": Band(page, f, w - 2 * Side); break;
            case "pitch": Pitch(page, f, Side, y, PitchW, low); break;
            case "stats": Figures(page, f, x1, y, cw, over); break;
            case "shots": if (n.Home.Shots.Sum(s => s.N) + n.Away.Shots.Sum(s => s.N) > 0 || f.Meetings.Count == 0 || n.NoTable) Shots(page, f, x1, y2, cw, under); else Met(page, "shots", f, x1, y2, cw, under); break;
            case "best": Best(page, f, x2, y, cw, over); break;
            case "watch": var eye = Eye(f); if (eye.Count > 0 || Danger(f).Count == 0) Watch(page, f, eye, x2, y2, cw, under); else Threats(page, f, x2, y2, cw, under); break;
            case "table": if (n.NoTable && f.Meetings.Count > 0) Met(page, "table", f, x3, y, w3, over); else Table(page, f, x3, y, w3, over); break;
            default: Advice(page, f, x3, y2, w3, under); break;
        }
        return page.Kids[0];
    }

    // Where FM's own live pitch goes: in the middle of the pitch's tile, in the shape FM draws it
    internal static (float X, float Y, float W, float H) Hole(float w, float h)
    {
        float y = Top + BandH + Gap + 1 + HeadH, room = h - Foot - 1 - y, ph = R(room - 2 * 8), pw = Math.Min(R(ph * 418 / 271), PitchW - 2 * 196); ph = R(pw * 271 / 418);      // a name has its room on either side
        return (Side + R((PitchW - pw) / 2), y + R((room - ph) / 2), pw, ph);
    }

    // What the tiles lie on, all but the place of FM's pitch
    private static void Below(Bx page, float w, float h)
    {
        var (x, y, a, b) = Hole(w, h); var t = page.Add(new Bx { Key = "ground", W = w, H = h });
        foreach (var (gx, gy, gw, gh) in new[] { (0f, 0f, w, y), (0f, y + b, w, h - y - b), (0f, y, x, b), (x + a, y, w - x - a, b) }) t.Add(new Bx { X = gx, Y = gy, W = gw, H = gh, Fill = Behind });
    }
    private const uint Behind = Olr.Well;

    // ---- both clubs across the top, and who has been on top between them ---------------------------------------------------------------------------------

    internal static uint Mark(NowFacts n, bool home) => MatchNowPlan.Mark(n, home);

    private static void Band(Bx page, StageFacts f, float w)
    {
        var n = f.Now; var t = page.Add(new Bx { Key = "band", X = Side, Y = Top, W = w, H = BandH, Fill = Ground, Edge = Edge, Round = 8 });
        float iw = w - 2, ih = BandH - 2, mid = 900, x = R((iw - mid) / 2);
        HomePlan.Fields(t, iw, ih, x - 16, f.Home, f.Away, 7, true);
        Club(t, f, true, x - 28, iw, ih); Club(t, f, false, x - 28, iw, ih);
        // the match so far, on a dark plate
        var b = t.Add(new Bx { X = x, Y = 8, W = mid, H = ih - 16, Fill = Dark, FillA = 0.86f, Round = 8 });
        string on = NowRule.OnTop(n.Momentum, n.Minute, n.Home.Short, n.Away.Short, n.MomentumAt);
        HomePlan.Big(b, 0, 5, mid, on == "" ? "Kick-off" : on.StartsWith("Neither") ? "Momentum: even" : $"Momentum: {on.TrimEnd('.').Replace(", ", " ")}", 19, White, 0);
        Momentum(b, f, 22, 34, mid - 44, 94);
    }

    // As the live table beside it has them now; without one, as FM says it of before the match
    internal static string Standing(StageFacts f, Named team, string before) => f.Table.FirstOrDefault(r => r.Team.Is && r.Team.Name == team.Name) is { Pos: > 0, Points: not "" } r ? $"{NowRule.Nth(r.Pos)}, {r.Points} {(r.Points == "1" ? "point" : "points")}" : before;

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
            string place = Standing(f, s.Team, side.Place); const float sq = 22; float fw = HomePlan.FormW(side.Form, sq), sw = Wide(place, 13.5f) + 4, pw = 6 + fw + 11 + sw + 8; var p = HomePlan.Plate(t, At(tx - 2, pw), y, pw, sq + 6);
            HomePlan.Form(p, home ? 6 : pw - 6 - fw, 3, sq, side.Form); T(p, home ? fw + 17 : 8, 4.5f, sw, place, 13.5f, Txt, false, al);
        }
        else
        {
            var told = all.GroupBy(e => e.Who).Select(g => (g.Key, At: string.Join(", ", g.Select(e => e.Minute + "'" + (e.Kind == NowKind.Own ? " (own goal)" : ""))))).ToList(); string said = ""; float size = 14, most = Math.Min(tw, (iw - 900) / 2 - tx - 14) - 40;
            // all of them where they fit; else in short, and the first ones as a number
            for (int skip = 0; skip < told.Count; skip++)
            {
                size = 14; string Say(bool brief) => (skip > 0 ? $"{all.Count(e => told.Take(skip).Any(g => g.Key == e.Who))} before, " : "") + string.Join(", ", told.Skip(skip).Select(g => $"{(brief ? NowRule.Halved(g.Key) : g.Key)} {g.At}"));
                said = Say(false); if (Wide(said, 12, true) > most) said = Say(true); while (size > 12 && Wide(said, size, true) > most) size -= 0.5f;
                if (Wide(said, size, true) <= most) break;
            }
            float sw = Wide(said, size, true) + 2, pw = sw + 38; var p = HomePlan.Plate(t, At(tx - 2, pw), y, pw, 28);
            p.Add(new Bx { X = home ? 8 : pw - 23, Y = 6.5f, W = 15, H = 15, Sig = "ball", Draw = q => MatchNowPlan.Ball(q, 7.5f, 7.5f, 7.2f) });
            T(p, home ? 30 : 8, 14 - size * 0.7f, sw, said, size, White, true, al);
        }
        T(t, At(tx, tw), y + 36, tw, s.Shape, 13.5f, Txt, false, al);
    }

    // Five minutes to a bar, the home side's up; goals, cards and changes stand at their minute
    private static void Momentum(Bx t, StageFacts f, float x, float y, float w, float h)
    {
        var n = f.Now; int to = NowRule.Length(n.Minute, n.Extra, n.Momentum.Count); float mid = h / 2; float At(float m) => Math.Clamp(m / to, 0, 1) * w;
        var b = t.Add(new Bx { X = x, Y = y, W = w, H = h }); float now = At(n.Minute);
        // where a name needs a line of its own the bars are that much lower: no name lies on them
        var what = new Bx(); float half = mid - (MatchNowPlan.Events(what, n, At, w, h, now) ? 34.5f : 20);
        for (int m = 0; m <= to; m += 15) b.Add(new Bx { X = Math.Min(w - 1, At(m)), Y = 0, W = 1, H = h, Fill = Line, FillA = m == 45 ? 0.28f : 0.1f });
        double most = Math.Max(0.35, n.Momentum.Select(v => Math.Abs((double)v)).DefaultIfEmpty(0).Max());
        for (int i = 0; i < n.Momentum.Count; i++)
        {
            float v = n.Momentum[i], tall = Math.Max(2, (float)(Math.Abs(v) / most) * half); bool up = v >= 0; float from = At(NowRule.Begins(n.MomentumAt, i)), till = Math.Min(At(NowRule.Begins(n.MomentumAt, i + 1)), At(n.Minute));
            b.Add(new Bx { X = from + 2, Y = up ? mid - tall : mid + 1, W = till - from - 4 is > 2 and var bw ? bw : 2, H = tall, Fill = Mark(n, up), Round = 4, Live = "bar" + i });
        }
        b.Add(new Bx { Y = mid, W = w, H = 1, Fill = Line, FillA = 0.45f });
        // the line of the minute stands between the two lines of what happened, whose names go on past it
        if (n.Minute >= 0 && now < w - 2) { b.Add(new Bx { X = now, Y = 20, W = 2, H = h - 40, Fill = White, Live = "now" });
            // at the end of the line it stands before it, over the bars there
            bool before = now + 50 > w; float aw = Wide(n.Minute + "'", 13.5f, true) + 10;
            b.Add(new Bx { X = before ? now - 6 - aw : now + 4, Y = mid - 22, W = aw, H = 20, Fill = Ground, FillA = before ? 0.88f : 0, Round = 4, Live = "minback" });
            T(b, before ? now - 59 : now + 8, mid - 21, 48, n.Minute + "'", 13.5f, White, true, (sbyte)(before ? 1 : -1)).Live = "min";
        }
        foreach (var k in what.Kids ?? new()) b.Add(k);
        for (int m = 0; m <= to; m += 15) T(t, x + At(m) - 30, y + h + 3, 60, m == 45 && to > 45 ? "Half time" : m + "'", 12, Soft, false, 0);
    }

    // ---- both elevens on one pitch, as on Team News, with the marks of this match ----------------------------------------------------------------------------

    private static DaySide Eleven(StageFacts f, bool home)
    {
        var s = f.Now.Of(home); var d = new DaySide { H = f.Side(home), Back = s.One, Fore = s.Two };
        foreach (var m in s.Men) d.Eleven.Add(new DayMan { P = m.P, Shirt = m.Says, No = m.No, Pos = m.Pos, Hurt = m.Hurt });
        return d;
    }

    // FM's own pitch with the men moving on it, seen through the page, which number is who beside it
    private static void Live(Bx page, StageFacts f, float x, float y, float w, float h, float ph)
    {
        var t = page.Kids[^1]; var (hx, hy, hw, hh) = Hole(0, y + h + Foot); hx -= x + 1; hy -= y + 1; t.Fill = null; float iw = w - 2, ih = h - 2;
        // all of the tile but the hole; under the heading's bar, which stands already
        var sides = new[] { new Bx { Y = HeadH - 8, W = hx, H = ih - HeadH + 8, Fill = Tile, Round = 7 }, new Bx { X = hx + hw, Y = HeadH - 8, W = iw - hx - hw, H = ih - HeadH + 8, Fill = Tile, Round = 7 },
            new Bx { X = hx - 8, Y = HeadH, W = hw + 16, H = hy - HeadH, Fill = Tile }, new Bx { X = hx - 8, Y = hy + hh, W = hw + 16, H = ih - 1 - hy - hh, Fill = Tile }, new Bx { X = hx - 8, Y = HeadH, W = 8, H = ih - HeadH - 1, Fill = Tile }, new Bx { X = hx + hw, Y = HeadH, W = 8, H = ih - HeadH - 1, Fill = Tile } };
        t.Kids.InsertRange(0, sides);
        foreach (bool home in new[] { true, false })
        {
            var s = f.Now.Of(home); float lw = hx - 12, lx = home ? 6 : hx + hw + 6, rh = Math.Min(44, ph / Math.Max(11, s.Men.Count)), top = HeadH + (ph - 11 * rh) / 2;
            for (int i = 0; i < s.Men.Count && i < 11; i++)
            {
                var m = s.Men[i]; var r = t.Add(new Bx { X = lx, Y = top + i * rh, W = lw, H = rh, Round = 6, Do = "man:" + m.Id, Lit = true }); if (i > 0) Hair(r, 6, 0, lw - 12, 0.08f);
                var no = r.Add(new Bx { X = 4, Y = rh / 2 - 10, W = 24, H = 20, Fill = s.One, Round = 4 }); T(no, 0, 1, 24, m.No.ToString(Inv), 13, MatchDayPlan.Ink(s.One, s.Two), true, 0);
                string mark = m.Rating > 0 ? m.Rating.ToString("0.0", Inv) : ""; float mw = Wide("10.0", 14, true) + 4; Named(r, 34, rh / 2 - 9.5f, lw - 34 - mw - 8, m.Says, 13.5f); T(r, lw - mw - 4, rh / 2 - 10, mw, mark, 14, RatingInk(m.Rating), true, 1).Live = m.Id + "mark";
            }
        }
    }

    private static void Pitch(Bx page, StageFacts f, float x, float y, float w, float h)
    {
        var n = f.Now; var t = TileAt(page, "pitch", x, y, w, h, "On the pitch"); float iw = w - 2, ih = h - 2 - HeadH; uint ours = Mark(n, n.OursHome);
        // only what there is can be picked: no heat maps or passes before FM has made them
        float right = iw - 6; bool heat = n.Home.Heat.Pic != null && n.Away.Heat.Pic != null, pass = n.Home.Net != null && n.Away.Net != null;
        string view = f.View == "heat" && !heat || f.View == "passes" && !pass ? "ratings" : f.View;
        foreach (var (key, name, there) in new[] { ("heat", "Heat maps", heat), ("passes", "Passes", pass), ("live", "Live", true), ("ratings", "Ratings", true) }) if (!there) right = Later(t, right, name); else right = Tab(t, right, name, view == key, "view:" + key, ours);
        if (view == "live") { Live(page, f, x, y, w, h, ih); return; }
        var b = t.Add(new Bx { Y = HeadH, W = iw, H = ih });
        if (view is "heat" or "passes")
        {
            float half = (iw - 42) / 2, fh = R(half * 0.66f);
            foreach (bool home in new[] { true, false })
            {
                float fx = home ? 14 : 28 + half, y1 = 38 + fh + 12, left = ih - y1 - 10; var s = n.Of(home); T(b, fx, 9, half, s.Team.Name, 15, White, true); MatchNowPlan.Way(b, fx, 9, half, home);
                if (view == "heat")
                {
                    MatchNowPlan.Field(b, fx, 38, half, fh, s.Heat.Pic); if (s.Heat.Thirds is not { } q) continue; float tw = half / 3; int most = q.Max();
                    // under each third of the pitch how much of the time was spent there
                    for (int i = 0; i < 3; i++) { int k = home ? i : 2 - i; HomePlan.Big(b, fx + i * tw, y1 + left / 2 - 32, tw, q[k] + "%", 28, q[k] == most ? White : Soft, 0); T(b, fx + i * tw, y1 + left / 2 + 8, tw, new[] { "Own third", "Middle third", "Final third" }[k], 13.5f, Soft, false, 0); }
                    continue;
                }
                MatchNowPlan.Net(b, fx, 38, half, fh, n, home, null); float rh = left / 3;
                // under the map the three pairs who find each other most
                var best = s.Net.Links.OrderByDescending(l => l.Level).Take(3).ToList(); if (best.Count == 0) T(b, fx, y1 + left / 2 - 10, half, "No data yet", 13.5f, Soft, false, 0);
                for (int i = 0; i < best.Count; i++)
                {
                    var pair = new[] { s.Net.Men[best[i].A], s.Net.Men[best[i].B] }; var r = b.Add(new Bx { X = fx, Y = y1 + i * rh, W = half, H = rh }); if (i > 0) Hair(r, 0, 0, half, 0.12f);
                    for (int k = 0; k < 2; k++) { float ax = k * 180; r.Add(new Bx { X = ax, Y = rh / 2 - 13, W = 26, H = 26, Face = pair[k].P }); r.Add(new Bx { X = ax + 32, Y = rh / 2 - 11, W = FaceIcon, H = 22, Icon = pair[k].P }); Named(r, ax + 52, rh / 2 - 10, 122, pair[k].Name, 14); }
                    float bw = half - 372; r.Add(new Bx { X = 370, Y = rh / 2 - 3.5f, W = bw, H = 7, Fill = Track, Round = 4 }); r.Add(new Bx { X = 370, Y = rh / 2 - 3.5f, W = bw * best[i].Level / best[0].Level * 0.95f, H = 7, Fill = Mark(n, home), Round = 4 });
                }
            }
            return;
        }
        b.Sig = "grass"; b.Draw = p => MatchDayPlan.Grass(p, iw, ih, false);
        var a = Eleven(f, true); var c = Eleven(f, false);
        if (a.Eleven.Count + c.Eleven.Count == 0) { T(b, 0, ih / 2 - 34, iw, "Loading", 14, Txt, false, 0); return; }
        var one = MatchDayPlan.Try(a.Eleven, iw / 2, ih, 46, 13, false); var two = one;
        if (!MatchDayPlan.Try(a.Eleven, iw / 2, ih, 30, 9.5f, false).Fit || !MatchDayPlan.Try(c.Eleven, iw / 2, ih, 30, 9.5f, false).Fit) foreach (var q in a.Eleven.Concat(c.Eleven)) if (q.Shirt.Length > 12) q.Shirt = Brief(q.Shirt);
        foreach (var (disc, size) in new[] { (50f, 13.5f), (46, 13), (42, 12.5f), (38, 11.5f), (34, 10.5f), (30, 9.5f), (26, 8) }) { one = MatchDayPlan.Try(a.Eleven, iw / 2, ih, disc, size, false); two = MatchDayPlan.Try(c.Eleven, iw / 2, ih, disc, size, false); if (one.Fit && two.Fit) break; }
        Men(b, f, a, one, true, iw, ih); Men(b, f, c, two, false, iw, ih);
    }

    // One that can't be looked at yet: its room is kept, so that the others stay where they are when it comes
    private static float Later(Bx t, float right, string name) { float w = Wide(name, 13) + 18; T(t, right - w, 9, w, name, 13, Olr.EdgeStrong, false, 0); return right - w - 2; }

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

    // "Laan-Oosterhout" for "van der Laan-Oosterhout", "O-Chamberlain" for "Oxlade-Chamberlain": where the names don't have the room
    // without what goes before the family's name; "Bruno G." is Bruno, never "G."
    internal static string Brief(string s) { int i = s.LastIndexOf(' '); return i > 0 && s.EndsWith('.') ? s[..i] : i > 0 ? s[(i + 1)..] : NowRule.Halved(s); }

    internal static void Named(Bx p, float x, float y, float w, string name, float size) => ReportPlan.Fit(p, x, y, w, Wide(name, 11.5f, true) <= w ? name : Wide(Brief(name), 11f, true) <= w || Brief(name).LastIndexOf('-') is not (> 0 and var i) ? Brief(name) : Brief(name)[(i + 1)..], size, White, true);

    internal static void Rated(Bx b, float x, float y, NowMan m, float size)
    {
        if (!(m.Rating > 0)) return; string s = m.Rating.ToString("0.0", Inv); float w = Wide(s, size, true) + 8;
        var p = b.Add(new Bx { X = x, Y = y, W = w, H = R(size * 1.35f), Fill = Dark, FillA = 0.72f, Round = 4 }); T(p, 0, (p.H - size * 1.4f) / 2, w, s, size, RatingInk(m.Rating), true, 0).Live = m.Id + "mark";
    }

    // ---- the figures -------------------------------------------------------------------------------------------------------------------------------------------

    // Both sides' figures in their colours. A figure nobody has yet isn't listed: no rows of noughts
    private static void Figures(Bx page, StageFacts f, float x, float y, float w, float h, int most = 7)
    {
        var n = f.Now; var t = TileAt(page, "stats", x, y, w, h, "Match stats"); float iw = w - 2;
        static double Z(double v) => v > 0 ? v : 0;
        var rows = NowRule.Stats.Select((s, i) => (s.Name, s.How, A: Z(n.Home.Figure(i)), B: Z(n.Away.Figure(i)))).Where(r => (r.A > 0 || r.B > 0) && (most > 7 || r.Name is not ("Headers won" or "Distance, km" or "Shots" or "Yellow cards"))).Take(most).ToList();
        float top = HeadH + 6, rh = Math.Min(46, (h - 2 - top - 6) / Math.Max(1, rows.Count)); const float val = 58, pad = 16;
        for (int i = 0; i < rows.Count; i++)
        {
            var r = rows[i]; var b = t.Add(new Bx { Y = top + i * rh, W = iw, H = rh }); double sum = r.A + r.B; float bw = iw - 2 * pad - 2 * val, a = (float)(r.A / sum) * (bw - 4), mid = rh / 2;
            if (i > 0) Hair(b, pad, 0, iw - 2 * pad, 0.08f);
            float ty = mid - 18;
            T(b, pad + val, ty, bw, r.Name, 13.5f, Soft, false, 0);
            b.Add(new Bx { X = pad + val, Y = ty + 23, W = a, H = 7, Fill = Mark(n, true), FillA = r.A >= r.B ? 1 : 0.5f, Round = 4, Live = "a" + i }); b.Add(new Bx { X = pad + val + a + 4, Y = ty + 23, W = bw - 4 - a, H = 7, Fill = Mark(n, false), FillA = r.B >= r.A ? 1 : 0.5f, Round = 4, Live = "b" + i });
            HomePlan.Big(b, pad, mid - 15, val, NowRule.Write(r.A, r.How), 21, r.A >= r.B ? White : Soft).Live = "x" + i; HomePlan.Big(b, iw - pad - val, mid - 15, val, NowRule.Write(r.B, r.How), 21, r.B >= r.A ? White : Soft, 1).Live = "y" + i;
        }
        if (rows.Count == 0) T(t, 16, h / 2, iw - 32, "No data yet", 14, Soft, false, 0);
    }

    // One pitch: the home side's shots at the right end, the away side's at the left, a circle for each place, as large as the chances were good
    private static void Shots(Bx page, StageFacts f, float x, float y, float w, float h)
    {
        var n = f.Now; var t = TileAt(page, "shots", x, y, w, h, "Shots"); float iw = w - 2, ih = h - 2 - HeadH, ph = ih - 48;
        HomePlan.Aside(t, w, "Shots", "Circle size: xG");
        var b = t.Add(new Bx { X = 14, Y = HeadH + 36, W = iw - 28, H = ph }); float pw = iw - 28;
        foreach (bool home in new[] { true, false })
        {
            var s = n.Of(home); int all = s.Shots.Sum(q => q.N); double xg = s.Shots.Sum(q => q.Xg); string said = $"{all} {(all == 1 ? "shot" : "shots")}, {xg.ToString("0.00", Inv)} xG";
            // his own words over the goal he shoots at
            T(t, home ? iw / 2 : 14, HeadH + 8, iw / 2 - 14, said, 13.5f, White, true, home ? (sbyte)1 : (sbyte)-1);
        }
        b.Add(new Bx { W = pw, H = ph, Fill = Olr.Pitch, Round = 4 }); b.Add(new Bx { W = pw, H = ph, Sig = "lines", Draw = p => MatchNowPlan.Lines(p, pw, ph, Olr.White, 0.3f, 1.3f) });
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

    internal static IEnumerable<NowMan> On(NowFacts n) => n.Home.Men.Concat(n.Away.Men);

    // The best of the 22 large, as Home shows your best; under him who leads in what, each named once. Only what somebody has really done
    private static void Best(Bx page, StageFacts f, float x, float y, float w, float h, NowMan but = null)
    {
        var n = f.Now; var t = TileAt(page, "best", x, y, w, h, "Top ratings"); float iw = w - 2; var all = On(n).Where(m => m.Rating > 0 && m != but).OrderByDescending(m => m.Rating).ToList();
        HomePlan.Aside(t, w, "Top ratings", "Both sides"); if (all.Count == 0) { T(t, 16, h / 2, iw - 32, "The first marks come after a few minutes", 14, Soft, false, 0); return; }
        var top = all[0]; const float bh = 118, d = 84;
        // with the same mark as others and nothing done that others haven't, he is no better than they are
        bool nobody = all.Count > 1 && all[1].Rating.ToString("0.0", Inv) == top.Rating.ToString("0.0", Inv) && ShapeRule.Stands(top, all, true).Text == "" && top.Goals + top.Assists == 0;
        if (nobody) { T(t, 16, HeadH + bh / 2 - 10, iw - 32, "No ratings yet", 15, Soft, false, 0); Led(t, n, new(), iw, h, bh); return; }
        uint c = Mark(n, top.Home); var b = t.Add(new Bx { Y = HeadH, W = iw, H = bh, Fill = Tint(HomePlan.Colours(f.Side(top.Home)).Item1, 0.3) });
        HomePlan.Ringed(b, 18, (bh - d) / 2, d, top.P, c, 3);
        string mark = top.Rating.ToString("0.0", Inv); float mw = HomePlan.Slim(mark, 44) + 8, tw = iw - 118 - mw - 20;
        MatchDayPlan.Who(b, 118, 40, tw, top.P, 0, 16); var said = ShapeRule.Stands(top, all, true).Text; ReportPlan.Fit(b, 118, 56, tw, said == "" ? but == null ? "Highest rating" : f.Side(top.Home).Team.Name : ShapeRule.Within(said, tw, 11.5f), 14, Soft);
        HomePlan.Big(b, iw - 16 - mw, 28, mw, mark, 44, RatingInk(top.Rating), 1).Live = "mark";
        b.Add(new Bx { W = iw, H = bh, Do = "man:" + top.Id, Lit = true });
        Led(t, n, new() { top.Id, but?.Id ?? "" }, iw, h, bh);
    }
    // What is led in, the rarest first
    private static void Led(Bx t, NowFacts n, HashSet<string> used, float iw, float h, float bh)
    {
        var rows = new List<(NowMan M, string What, string V)>();
        foreach (var (at, what, how, least) in new[] { (NowRule.Xg, "Expected goals", 'g', 0.1), (NowRule.Key, "Key passes", 'n', 1), (NowRule.Saves, "Saves", 'n', 1), (NowRule.Past, "Dribbles", 'n', 2), (NowRule.Tackle, "Tackles won", 'n', 2), (NowRule.Cut, "Interceptions", 'n', 2), (NowRule.Pass, "Passes", 'n', 5) })
            if (On(n).Where(m => !used.Contains(m.Id) && m.V[at] >= least).OrderByDescending(m => m.V[at]).ThenByDescending(m => m.Rating).FirstOrDefault() is { } m) { used.Add(m.Id); rows.Add((m, what, NowRule.Write(m.V[at], how))); }
        float y0 = HeadH + bh, room = h - 2 - y0; int fit = Math.Min(rows.Count, 4); float rh = room / 4;
        for (int i = 0; i < fit; i++)
        {
            var (m, what, v) = rows[i]; var r = t.Add(new Bx { Y = y0 + i * rh, W = iw, H = rh, Do = "man:" + m.Id, Lit = true }); Hair(r, 0, 0, iw, 0.09f); float face = Math.Min(36, rh - 8), vw = HomePlan.Slim(v, 24) + 6; if (Wide(m.Says, 13, true) > iw - face - 55 - FaceIcon - vw - Wide(what, 13)) what = what switch { "Expected goals" => "xG", "Tackles won" => "Tackles", "Interceptions" => "Cut out", _ => what };
            HomePlan.Ringed(r, 16, (rh - face) / 2, face, m.P, Mark(n, m.Home), 2); float lw = Wide(what, 13) + 4;
            Name(r, 16 + face + 10, rh / 2 - 10.5f, iw - face - 50 - vw - lw, m, 14.5f); T(r, iw - 26 - vw - lw, rh / 2 - 9.5f, lw, what, 13, Soft, false, 1);
            HomePlan.Big(r, iw - 16 - vw, rh / 2 - 17, vw, v, 24, White, 1).Live = "v" + i;
        }
    }

    internal static void Name(Bx p, float x, float y, float w, NowMan m, float size) { p.Add(new Bx { X = x, Y = y + size * 0.7f - 11, W = FaceIcon, H = 22, Icon = m.P }); Named(p, x + FaceIcon + 5, y, w - FaceIcon - 5, m.Says, size); }

    // Yours who are hurt, booked, tired or failing at something, the most pressing first: why, in words. Their marks and fitness stand in the squad bar
    internal static List<(NowMan M, string Why)> Eye(StageFacts f)
    {
        var all = On(f.Now).ToList();
        return f.Now.Of(f.Now.OursHome).Men.Select(m => (M: m, S: ShapeRule.Stands(m, all))).Where(q => q.S.Bad).OrderByDescending(q => (q.M.Hurt ? 100 : 0) + (q.M.Yellow ? 50 : 0) + (100 - q.M.Fit)).Take(3).Select(q => (q.M, q.S.Text)).ToList();
    }

    private static void Watch(Bx page, StageFacts f, List<(NowMan M, string Why)> l, float x, float y, float w, float h)
    {
        const string title = "Player warnings"; var t = TileAt(page, "watch", x, y, w, h, title); float iw = w - 2, rh = (h - 2 - HeadH) / Math.Max(3, l.Count);
        if (l.Count == 0) T(t, 16, HeadH + 20, iw - 32, f.Now.Known ? "No injuries, bookings or fatigue" : "", 14, Soft);
        for (int i = 0; i < l.Count; i++)
        {
            var (m, why) = l[i]; var r = t.Add(new Bx { Y = HeadH + i * rh, W = iw, H = rh, Do = "man:" + m.Id, Lit = true }); if (i > 0) Hair(r, 0, 0, iw, 0.09f); float face = Math.Min(38, rh - 6);
            HomePlan.Ringed(r, 16, (rh - face) / 2, face, m.P, Amber, 2); Name(r, 28 + face, rh / 2 - 20, iw - face - 44, m, 14.5f); ReportPlan.Fit(r, 28 + face, rh / 2 + 0.5f, iw - face - 44, ShapeRule.Within(why, iw - face - 44, 12), 13, Amber);
        }
    }

    // Early on, while nobody is tired or booked: who does most for them over the season
    private static List<(NowMan M, (string Said, double Rating) S)> Danger(StageFacts f) =>
        f.Now.Of(!f.Now.OursHome).Men.Where(m => f.Season.ContainsKey(m.Id)).Select(m => (M: m, S: f.Season[m.Id])).Where(q => q.S.Said != "" && q.S.Rating > 0).OrderByDescending(q => q.S.Rating).Take(4).ToList();
    private static void Threats(Bx page, StageFacts f, float x, float y, float w, float h)
    {
        const string title = "Opposition key players"; var t = TileAt(page, "watch", x, y, w, h, title); HomePlan.Aside(t, w, title, "This season"); float iw = w - 2, rh = (h - 2 - HeadH) / 4;
        var l = Danger(f);
        for (int i = 0; i < l.Count; i++)
        {
            var (m, s) = l[i]; var r = t.Add(new Bx { Y = HeadH + i * rh, W = iw, H = rh, Do = "man:" + m.Id, Lit = true }); if (i > 0) Hair(r, 0, 0, iw, 0.09f); float face = Math.Min(32, rh - 8);
            r.Add(new Bx { X = 16, Y = (rh - face) / 2, W = face, H = face, Face = m.P }); Name(r, 28 + face, rh / 2 - 10.5f, 150, m, 14.5f);
            T(r, iw - 200, rh / 2 - 9.5f, 130, s.Said, 13.5f, Soft, false, 1); T(r, iw - 66, rh / 2 - 10.5f, 50, s.Rating.ToString("0.00", Inv), 15, RatingInk(s.Rating), true, 1);
        }
    }

    // Before the first shot, and in a cup in place of the table: how the last ones between the two ended
    private static void Met(Bx page, string key, StageFacts f, float x, float y, float w, float h)
    {
        const string title = "Last meetings"; var t = TileAt(page, key, x, y, w, h, title); float iw = w - 2, rh = Math.Min(44, (h - 2 - HeadH) / 5);
        HomePlan.Aside(t, w, title, "Your team");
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
        MatchDayPlan.LeagueRows(t, League(f), 0, HeadH, w - 2, h - 2 - HeadH, false);
    }
    // Where a side stands with this match counted: FM's own word for it is still that of before the match (0.22.0: 3rd in the band, 2nd in the table under it)
    internal static void Stood(StageFacts f) { foreach (var s in new[] { f.Home, f.Away }) s.Place = Standing(f, s.Team, s.Place); }
    private static DayFacts League(StageFacts f) { var d = new DayFacts { OursHome = f.Now.OursHome, Settled = f.Now.Known }; d.Home.H = f.Home; d.Away.H = f.Away; d.Table.AddRange(f.Table); return d; }

    // The whole of it, over the page. null: there is none (any more)
    internal static Bx Whole(StageFacts f, float w, float h)
    {
        if (f.Table.Count == 0) return null;
        const float tw = 560; float row = Math.Min(27, (h - 40 - HeadH - 40) / f.Table.Count), th = HeadH + 2 + 34 + f.Table.Count * row; const string title = "Live table";
        var page = new Bx { W = w, H = h }; Shade(page, w, h); var t = TileAt(page, "card", R((w - tw) / 2), R((h - th) / 2), tw, th, title); t.Edge = Olr.ActionEdge; t.Do = "card"; HomePlan.Aside(t, tw, title, f.League.Name);
        MatchDayPlan.LeagueRows(t, League(f), 0, HeadH, tw - 2, th - 2 - HeadH, false, 27); return page;
    }
    private static void Shade(Bx page, float w, float h) => page.Add(new Bx { Key = "shade", W = w, H = h, Fill = Olr.Deep, FillA = 0.66f, Do = "close" });

    // While FM shows a replay: what it is of, and the way out of it
    internal static Bx Skip(string of, float high = 54)
    {
        const string press = "Skip replay"; string s = of == "" ? "Replay" : "Replay: " + of; float bw = Wide(press, 15, true) + 44, tw = Wide(s, 14, true) + 4; var page = new Bx { W = 16 + tw + 14 + bw + 8, H = high };
        var t = page.Add(new Bx { Key = "skip", W = page.W, H = page.H, Fill = Dark, FillA = 0.92f, Edge = Olr.ActionEdge, Round = 8 }); T(t, 16, high / 2 - 11, tw, s, 14, White, true); float ph = high - (high < 50 ? 10 : 16); MatchDayPlan.Press(t, 30 + tw, (high - 2 - ph) / 2, bw, ph, press, "skip", true); return page;
    }

    private static void Advice(Bx page, StageFacts f, float x, float y, float w, float h)
    {
        const string title = "Staff advice"; var t = TileAt(page, "advice", x, y, w, h, title); float iw = w - 2;
        if (f.Advice == "") { T(t, 16, HeadH + 20, iw - 32, f.Now.Known ? "No staff advice" : "", 14, Soft); return; }
        if (f.AdviceOf > 1) { ClubPlan.Arrow(t, iw - 32, f.Now.TipOn ? "tip:next" : null, false); ClubPlan.Arrow(t, iw - 116, f.Now.TipBack ? "tip:back" : null, true); T(t, iw - 90, 9, 58, $"{f.AdviceAt} of {f.AdviceOf}", 13, Soft, false, 0); }
        const float face = 46; bool by = f.Adviser.Is; float tx = by ? 14 + face + 12 : 16, tw = iw - tx - 14, ty = by ? 33 : 13;
        if (by) { t.Add(new Bx { X = 14, Y = HeadH + 13, W = face, H = face, Face = f.Adviser }); T(t, tx, HeadH + 11, tw, f.Adviser.Name, 14, White, true, -1, f.Adviser); }
        const string so = "Already set"; bool set = f.Now.TipSet, can = f.Now.TipCan && !set;
        float bw = set ? 24 + Wide(so, 14, true) + 6 : Wide("Do it", 14, true) + 40, bx = 14 + (can || set ? bw + 8 : 0) + (f.Now.TipHas ? 112 : 0), beside = iw - bx - 14; bool does = f.Does != "", above = does && Wide(f.Does, 12) > beside;
        float z = 13.5f, room = h - 55 - HeadH - ty - (above ? 22 : 0); string said = f.Advice; float High() => ReportPlan.High(ReportPlan.Lines(said, z, tw), z);
        while (z > 11 && High() > room) z -= 0.5f;
        // longer than any of FM's: sentence by sentence as far as there is room, all of it under the mouse
        while (High() > room && said.TrimEnd('.', '!', '?').LastIndexOfAny(new[] { '.', '!', '?' }) is > 0 and var end) said = said[..(end + 1)];
        t.Add(new Bx { X = tx, Y = HeadH + ty, W = tw, H = room, Text = said, Size = z, Ink = Txt, Wrap = true, TipTitle = said == f.Advice ? null : f.Advice, Tip = said == f.Advice ? null : new() });
        // what can't be done from here (a score from another ground) can only be read and put away
        if (set) { MatchDayPlan.Tick(t, 14, h - 41, 18, Olr.GoodText); T(t, 38, h - 42, bw - 24, so, 14, Olr.GoodText, true); }
        if (can) MatchDayPlan.Press(t, 14, h - 49, bw, 34, "Do it", "tip:do", true);
        if (f.Now.TipHas) MatchDayPlan.Press(t, can || set ? 22 + bw : 14, h - 49, 100, 34, "Dismiss", "tip:off", false);
        if (does) { if (above) ReportPlan.Fit(t, 16, h - 74, iw - 32, f.Does, 13, Soft); else ReportPlan.Fit(t, bx, h - 42, beside, f.Does, 13, Soft); }
    }
}
