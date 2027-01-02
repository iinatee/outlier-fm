using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

// The report of a match that is over, opened from Fixtures, results and the like, on one page like the full-time report (owner 29 Dec 2026 01:22: "Match report could do
// with being one screen - why not model it after the full time report screen?"). It stands under FM's top bar and beside the side list, so the score is on the page.
// A match FM keeps less of has the same page with fewer panels, and those that are left share the room. No Unity or FM types.
internal static partial class MatchGrid
{
    internal static readonly string[] PastParts = { "score", "hteam", "ateam", "mom", "race", "stats", "star", "events", "best", "zones", "hshape", "hnet", "hshots", "hheat", "ashape", "anet", "ashots", "aheat", "hwide", "awide", "menu" };
    internal const float ReportW = 2112, ReportH = 911;                           // what it is laid out in at the menus' size beside the side list
    private const float ScoreH = 104;
    internal static (float X, float Y, float W, float H) PastScore(float w, float h) { var up = At(w, h, 2, 0, 3, 3, FullRows); return (up.X, up.Y, up.W, ScoreH); }
    private static bool Mapped(PastFacts p) => PastRule.Awaited(p) || new[] { p.Report.Now.Home, p.Report.Now.Away }.Any(s => s.Net != null || s.Heat.Pic != null || s.Shots.Any(q => q.N > 0));
    // It is another one as soon as a panel comes or goes: then all of them have to be drawn again
    internal static string PastPlan(PastFacts p) => $"{(Mapped(p) ? "m" : "")}{(Lined(p) ? "l" : "")}{(Zoned(p) ? "z" : "")}";
    private static bool Zoned(PastFacts p) => PastRule.Awaited(p) && !p.Report.Settled && p.Graphs == true || !double.IsNaN(p.Zones[0]);
    // over a side's own columns, from the top to the bottom: one player, or one of its pitches opened large
    internal static (float X, float Y, float W, float H) PastMan(float w, float h, bool home) => Over(At(w, h, home ? 0 : 5, 0, 2, 5, FullRows), w, home);
    private static bool Lined(PastFacts p) => PastRule.Awaited(p) || p.Report.Now.Momentum.Count > 0 || p.Report.Chances.Count > 1;

    private static (float X, float Y, float W, float H)? PastAt(PastFacts p, string key, float w, float h)
    {
        bool maps = Mapped(p), lines = Lined(p); if (key is "hteam" or "ateam") return At(w, h, key == "hteam" ? 0 : 5, 0, 2, 3, FullRows);
        if (key.Length > 3 && key[0] is 'h' or 'a' && Views.Any(v => v.Key == key[1..]))
        {
            int c = key[0] == 'h' ? 0 : 5; if (!maps) return key[1..] == "shape" ? At(w, h, c, 3, 2, 2, FullRows) : null;
            if (Slim(w)) return key[1..] == "shape" ? At(w, h, c, 3, 1, 1, FullRows) : At(w, h, c, 4, 1, 1, FullRows);
            return key[1..] switch { "shape" => At(w, h, c, 3, 1, 1, FullRows), "net" => At(w, h, c + 1, 3, 1, 1, FullRows), "shots" => At(w, h, c, 4, 1, 1, FullRows), _ => At(w, h, c + 1, 4, 1, 1, FullRows) };
        }
        var up = At(w, h, 2, 0, 3, 3, FullRows); var low = At(w, h, 2, 3, 3, 2, FullRows); float half = R((up.W - Gap) / 2), from = up.Y + ScoreH + Gap, left = up.H - ScoreH - Gap, graph = R((left - Gap) * 0.47f);
        if (key == "score") return (up.X, up.Y, up.W, ScoreH);
        if (lines) switch (key) { case "mom": return (up.X, from, half, graph); case "race": return (up.X + up.W - half, from, half, graph); case "stats": return (up.X, from + graph + Gap, up.W, left - graph - Gap); }
        else switch (key) { case "stats": return (up.X, from, half, left); case "events": return (up.X + up.W - half, from, half, left); case "star": return (low.X, low.Y, half, low.H); case "best": return (low.X + low.W - half, low.Y, half, low.H); default: return null; }
        return key switch { "star" => At(w, h, 2, 3, 1, 2, FullRows), "events" => At(w, h, 3, 3, 1, 2, FullRows), "best" => At(w, h, 4, 3, 1, Zoned(p) ? 1 : 2, FullRows), "zones" => !Zoned(p) ? null : At(w, h, 4, 4, 1, 1, FullRows), _ => null };
    }

    internal static Bx Past(PastFacts p, float w, float h) { var page = new Bx { W = w, H = h }; foreach (string k in PastParts) page.Add(PastPart(p, k, w, h)); return page; }
    internal static Bx PastPart(PastFacts p, string key, float w, float h)
    {
        var page = new Bx { W = w, H = h }; var r = p.Report; var f = r.Stage; var n = f.Now; if (Slim(w) && Unseen(f, key)) return new Bx { Key = key };
        if (key is "hwide" or "awide")
        {
            bool left = key == "hwide"; string on = f.Grid.Wide[left ? 0 : 1]; var (wx, wy, ww, wh) = PastMan(w, h, left); if (on != "" && MatchWide.Whole(f, left, on, ww, wh) is { } large) { var t = large.Kids[0]; t.X = wx; t.Y = wy; page.Add(t); } else page.Add(new Bx());
            page.Kids[0].Fade = true; page.Kids[0].Key = key; return page.Kids[0];
        }
        if (key == "menu") { var list = f.Grid.Menu is "hteam" or "ateam" && PastAt(p, f.Grid.Menu, w, h) is { } over ? SetList(f, over, w, h) : new Bx(); list.Key = key; return list; }
        if (PastAt(p, key, w, h) is not { } at) return new Bx { Key = key }; var (x, y, a, b) = at; bool home = key[0] == 'h';
        switch (key)
        {
            case "score": Ended(page, p, x, y, a, b); break;
            case "hteam": case "ateam": Team(page, f, key, home, x, y, a, b, list: Took(n, home), faces: true); break;
            case "hshape": case "ashape": Shape(page, f, key, home, x, y, a, b); break;
            case "hnet": case "anet": case "hshots": case "ashots": case "hheat": case "aheat": Draw(page, f, key, x, y, a, b); break;
            case "mom": Momentum(page, f, x, y, a, b, n.Extra ? 120 : 90, "Full time", Mostly(n, a - 130)); if (n.Momentum.Count == 0 && n.Wait != null) { var t = page.Kids[0]; Later(t, a - 2, b - 2, n.Wait); } break;
            case "race": Added(page, r, x, y, a, b); if (r.Chances.Count < 2 && !r.Settled && n.Wait != null) Later(page.Kids[0], a - 2, b - 2, n.Wait); break;
            case "stats": Counted(page, p, x, y, a, b); break;
            case "star": Star(page, r, x, y, a, b); break;
            case "events": Events(page, f, x, y, a, b, n.Events.Where(e => e.Minute >= 0).ToList(), n.Minute > 105 ? "After extra time" : "", r.Pens, 10); break;
            case "best": Best(page, f, x, y, a, b, true, r.Best, true); break;
            default: Thirds(page, p, x, y, a, b); break;
        }
        var part = page.Kids[0]; part.Key = key; if (key.Length > 3 && key[0] is 'h' or 'a' && Views.Any(v => v.Key == key[1..])) { part.Do = $"wide:{key[0]}:{key[1..]}"; if (Slim(w)) Choose(part, key); } return part;
    }

    // Who played whom and how it ended; under it which match it was
    private static void Ended(Bx page, PastFacts p, float x, float y, float w, float h)
    {
        var n = p.Report.Now; var t = Panel(page, "score", x, y, w, h); float iw = w - 2, mid = 38, c = iw / 2; const float gap = 52, cd = 52; t.Add(new Bx { W = iw, H = 72, Fill = Olr.Bar, FillA = 0.55f, Round = Olr.Panel }); Hr(t, 0, 72, iw);
        HomePlan.Big(t, c - 60, mid - 26, 120, p.Report.Score, 36, White, 0);
        foreach (bool home in new[] { true, false })
        {
            var s = n.Of(home); string boss = home ? p.HomeBoss : p.AwayBoss; float room = c - gap - cd - 14 - (home ? 12 : 150); room = Math.Min(room, c - gap - cd - 14 - 140); Crest(t, home ? c - gap - cd : c + gap, mid, cd, s.Team); float at = home ? c - gap - cd - 14 - room : c + gap + cd + 14; var (name, z) = HomePlan.Name(s.Team, room, 25);
            HomePlan.Big(t, at, (boss != "" ? mid - 9 : mid) - z * 0.7f, room, name, z, White, home ? (sbyte)1 : (sbyte)-1); if (boss != "") ReportPlan.Fit(t, at, mid + 10, room, boss, Body, Soft, false, home ? (sbyte)1 : (sbyte)-1);
        }
        // what FM's own button there plays, and beside it which of the match's highlights: FM's list of them
        if (p.CanWatch)
        {
            float tw = Room(p.Watch, 14.5f), bw = 32 + tw + 36; var b = t.Add(new Bx { X = iw - 12 - bw, Y = mid - 15, W = bw, H = 30, Fill = Olr.Main, Edge = Olr.MainEdge, Round = 4 });
            var play = b.Add(new Bx { W = bw - 32, H = 28, Do = "goals", Lit = true }); play.Add(new Bx { X = 12, Y = 8, W = 12, H = 13, Sig = "play", Draw = q => q.Area(new[] { 0f, 0f, 11f, 6.5f, 0f, 13f }, White, 1) }); T(play, 32, 4.5f, tw, p.Watch, 14.5f, White);
            b.Add(new Bx { X = bw - 32, Y = 6, W = 1, H = 16, Fill = Olr.MainEdge }); var which = b.Add(new Bx { X = bw - 31, W = 29, H = 28, Do = "goals:which", Lit = true }); which.Add(new Bx { X = 9, Y = 11, W = 11, H = 8, Sig = "v", Draw = q => q.Path(new[] { 1f, 1f, 5.5f, 5.5f, 10f, 1f }, White, 1, 1.6f) });
        }
        if (p.CanLoad) Pressed(t, 12, mid - 15, 112, 30, "Load Graphs", "load");
        // one line in the middle, its parts apart by a stroke
        var said = new[] { p.Report.Stage.League.Name, p.Day, p.Ground, p.Crowd, p.Weather, p.Sum }.Where(s => s != "").ToList(); bool badge = p.Report.Stage.League.Ref != null; const float between = 25; float all = said.Sum(s => Room(s, Body)) + (said.Count - 1) * between + (badge ? 22 : 0), left = c - all / 2, line = 72 + (h - 2 - 72) / 2;
        for (int i = 0; i < said.Count; i++) { if (i == 0 && badge) { Crest(t, left, line, 17, p.Report.Stage.League); left += 22; } if (i > 0) t.Add(new Bx { X = left - between / 2 - 1, Y = line - 7, W = 1, H = 14, Fill = Olr.EdgeStrong }); float sw = Room(said[i], Body); T(t, left, line - Body * 0.7f, sw, said[i], Body, i == 0 ? White : Soft); left += sw + between; }
    }

    // All that FM counts of the two sides: in three columns, or one under the other
    private static void Counted(Bx page, PastFacts p, float x, float y, float w, float h)
    {
        var n = p.Report.Now; var t = Panel(page, "stats", x, y, w, h, "Match stats"); if (p.CanStats) { const float bw = 104; Pressed(t, w - 2 - 9 - bw, 4, bw, 24, "View Stats", "fullstats"); } int cols = w > 700 ? 3 : 1, rows = (p.Figures.Count + cols - 1) / cols; const float apart = 34; float iw = w - 2, cw = (iw - 24 - (cols - 1) * apart) / cols, rh = Math.Min(40, (h - 2 - HeadH - 8) / Math.Max(1, rows)), top = HeadH + Math.Max(1, (h - 2 - HeadH - 6 - rh * rows) / 2);
        for (int i = 0; i < p.Figures.Count; i++)
        {
            var (name, a, b, how) = p.Figures[i]; float bx = 12 + i / rows * (cw + apart), ty = top + i % rows * rh + Math.Max(0, (rh - 24) / 2) - 1, line = ty + 20; double sum = Math.Max(0, a) + Math.Max(0, b); if (double.IsNaN(a + b)) sum = 0; float q = sum > 0 ? (float)(a / sum) * (cw - 3) : cw / 2, gap = sum > 0 ? 3 : 0;
            string N(double v) => double.IsNaN(v) ? "-" : how == '1' ? v.ToString("0.0", Inv) : NowRule.Write(v, how); T(t, bx, ty, 50, N(a), 13.5f, a >= b ? White : Soft); T(t, bx + 50, ty, cw - 100, name, 13, Soft, false, 0); T(t, bx + cw - 50, ty, 50, N(b), 13.5f, b >= a ? White : Soft, false, 1);
            t.Add(new Bx { X = bx, Y = line, W = q, H = 3, Fill = sum > 0 ? Tint(n, true) : Rule }); t.Add(new Bx { X = bx + q + gap, Y = line, W = cw - gap - q, H = 3, Fill = sum > 0 ? Tint(n, false) : Rule });
        }
    }
    private static void Pressed(Bx t, float x, float y, float w, float h, string s, string act) { var b = t.Add(new Bx { X = x, Y = y, W = w, H = h, Fill = Olr.Bar, Edge = Olr.EdgeStrong, Round = 4, Do = act, Lit = true }); T(b, 0, h / 2 - 1 - 13.5f * 0.7f, w - 2, s, 13.5f, White, false, 0); }

    // One of its graphs on another page (a message's Key Findings): without the panel round it and the bar over it, w wide and h high as it is drawn
    internal static Bx Finding(PastFacts p, string key, float w, float h)
    {
        var page = new Bx { W = w, H = h, Clip = true }; var f = p.Report.Stage; float all = h + GraphH + 2;
        switch (key) { case "mom": Momentum(page, f, 0, 0, w + 2, all, f.Now.Extra ? 120 : 90, "Full time", ""); break; case "race": Added(page, p.Report, 0, 0, w + 2, all); break; default: Net(page, f, key, key == "hnet", 0, 0, w + 2, all); break; }
        var t = page.Kids[0]; page.Kids.Clear(); t.Key = null; t.Fill = t.Edge = null; t.Kids.RemoveAll(b => b.Y + b.H <= GraphH + 1); t.Y = -GraphH; page.Add(t); return page;
    }

    // Where on the pitch it was played
    private static void Thirds(Bx page, PastFacts p, float x, float y, float w, float h)
    {
        var n = p.Report.Now; var t = Graph(page, "zones", x, y, w, h, "Action zones", $"{n.Home.Short} attack to the right"); var (gx, gy, gw, gh) = Grass(w, h); var b = Lawn(t, gx, gy, gw, gh); if (double.IsNaN(p.Zones[0])) { Later(b, gw, gh, n.Wait ?? ""); return; } double most = p.Zones.Max(), least = p.Zones.Min();
        for (int i = 0; i < 3; i++) { float cw = gw / 3; b.Add(new Bx { X = i * cw, W = cw, H = gh, Fill = White, FillA = (float)(0.05 + 0.2 * (most > least ? (p.Zones[i] - least) / (most - least) : 0)) }); if (i > 0) b.Add(new Bx { X = i * cw, W = 1, H = gh, Fill = White, FillA = 0.5f }); if (double.IsNaN(p.Theirs[i])) T(b, i * cw, gh / 2 - 14, cw, $"{p.Zones[i]:0}%", 20, White, true, 0); else { T(b, i * cw, gh / 2 - 25, cw, $"{p.Zones[i]:0}%", 17, Tint(n, true), true, 0); T(b, i * cw, gh / 2 + 1, cw, $"{p.Theirs[i]:0}%", 17, Tint(n, false), true, 0); } }
    }
}
