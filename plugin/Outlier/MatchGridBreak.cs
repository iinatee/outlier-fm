using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

// The two reports of a match on the match page's own grid (owner 24 Dec 2026 18:44, on 0.23.0: "Half time is still horrible, bloated and childish"; 18:59:
// "Build all four as drawn", Fm Skin/screens/matchday-overhaul/breaks-v2). Half-time is that page standing still: the same panels in the same places, with
// the best man where the live pitch is, the chances added up beside the momentum, and in the dugout, after the staff's own advice, the changes worth making.
// At full time nobody can come on any more: the strip's room goes to the lists, which then hold everybody who played. The score is in FM's bar.
// A panel FM has nothing for gives its place to its neighbour. MatchBreak.cs asks and puts it on the screen. No Unity or FM types (tools/club-preview/
// MatchReports.cs, pages "break-").
internal static partial class MatchGrid
{
    internal static readonly string[] BreakParts = { "hteam", "ateam", "mom", "race", "stats", "star", "table", "events", "stand", "advice", "scores", "next", "hshape", "hnet", "hshots", "hheat", "ashape", "anet", "ashots", "aheat", "line", "squad", "bench", "hwide", "awide", "menu" };
    internal const float BreakW = 2180, BreakH = 848;                         // the least it can do with at the menus' size
    private const float LineH = 30, Apart = 9;
    private static readonly float[] FullRows = { 162, 162, 132, 192, 192 };

    // ---- which panels there are, and where -----------------------------------------------------------------------------------------------------------------------

    private static bool Raced(BreakFacts r) => r.Chances.Count > 1 || !r.Settled;
    private static bool Ranked(BreakFacts r) => r.Now.Table.Count > 0 || r.Stage.Meetings.Count > 0 || !r.Now.NoTable && !r.Settled;
    private static bool Elsewhere(BreakFacts r) => (r.Over ? r.Others.Count : r.Now.Scores.Count) > 0 || !r.Settled;
    private static bool Ahead(BreakFacts r) => r.Over && (r.Next.Is || r.After.Count > 0 || !r.Settled);
    // It is another one as soon as a panel comes or goes: then all of them have to be drawn again
    internal static string Plan(BreakFacts r) => $"{(Raced(r) ? "r" : "")}{(Ranked(r) ? "t" : "")}{(Elsewhere(r) ? "s" : "")}{(Ahead(r) ? "n" : "")}";

    private static (int Col, int Row, int Cols, int Rows)? Spot(BreakFacts r, string key, bool slim = false)
    {
        bool over = r.Over, race = Raced(r), rank = Ranked(r), score = Elsewhere(r), next = Ahead(r); int low = over ? 3 : 2, rows = over ? 5 : 4;
        if (key.Length > 3 && (key[0] is 'h' or 'a') && key != "advice") { int c = key[0] == 'h' ? 0 : 5; if (slim && Seconds.Contains(key[1..])) return (c, low + 1, 1, 1); switch (key[1..]) { case "team": return (c, 0, 2, low); case "shape": return (c, low, 1, 1); case "net": return (c + 1, low, 1, 1); case "shots": return (c, low + 1, 1, 1); case "heat": return (c + 1, low + 1, 1, 1); } }
        // the column of the table: what stands under it ends where there is nothing more to say
        int under = (score ? 1 : 0) + (next ? 1 : 0), tall = over && score && next ? 3 : rows - under;
        return key switch
        {
            "mom" => (2, 0, over || !race ? 2 : 1, 1), "race" => !race ? null : over ? (2, 2, 2, 1) : (3, 0, 1, 1), "stats" => (2, 1, 2, over && !race ? 2 : 1),
            "star" => over ? (2, 3, 1, 2) : (2, 2, rank ? 1 : 2, 1), "advice" => over ? null : (2, 3, 1, 1), "stand" => over && !rank ? (3, 3, 1, 2) : (3, rows - 1, 1, 1),
            "events" => rank ? (3, low, 1, 1) : (4, 0, 1, tall), "table" => rank ? (4, 0, 1, tall) : null, "scores" => score ? (4, tall, 1, 1) : null, "next" => next ? (4, rows - 1, 1, 1) : null, _ => null
        };
    }
    internal static (float X, float Y, float W, float H)? Place(BreakFacts r, string key, float w, float h)
    {
        float strip = h - Apart - StripH, line = strip - Apart - LineH;
        if (key == "line") return r.Over ? null : (At(w, h, 2, 0, 3, 1).X, line, At(w, h, 2, 0, 3, 1).W, LineH);
        if (Spot(r, key, Slim(w)) is not { } s) return null; return r.Over ? At(w, h - Apart + Foot, s.Col, s.Row, s.Cols, s.Rows, FullRows) : At(w, line - Gap + Foot, s.Col, s.Row, s.Cols, s.Rows);
    }

    // a man's page, over his own side's columns, and never over the strip: another one is pressed there
    internal static (float X, float Y, float W, float H) BreakMan(float w, float h, bool home, bool over) => Over(over ? At(w, h - Apart + Foot, home ? 0 : 5, 0, 2, 5, FullRows) : At(w, h - Apart - StripH - Apart - LineH - Gap + Foot, home ? 0 : 5, 0, 2, 4), w, home);

    internal static Bx Break(BreakFacts r, float w, float h) { var page = new Bx { W = w, H = h }; foreach (string k in BreakParts) page.Add(BreakPart(r, k, w, h)); return page; }

    // One of its panels, by a name that stays: a page that is up is changed one panel at a time. One that isn't there now is an empty box
    internal static Bx BreakPart(BreakFacts r, string key, float w, float h)
    {
        var page = new Bx { W = w, H = h }; var f = r.Stage; var n = f.Now; string league = f.League.Name;
        if (Slim(w) && Unseen(f, key)) return new Bx { Key = key };
        if (key is "squad" or "bench") { if (!r.Over && n.Of(n.OursHome).Men.Count > 0) { page.Add(StripPart(f, key, w, StripH, true)); page.Kids[0].Y += h - Apart - StripH; } }
        else if (key is "hwide" or "awide")
        {
            // one of the pitches, opened as on the match page
            bool left = key == "hwide"; string on = f.Grid.Wide[left ? 0 : 1]; if (on != "" && MatchWide.Whole(f, left, on, BreakMan(w, h, left, r.Over).W, BreakMan(w, h, left, r.Over).H) is { } large) { var (x, y, _, _) = BreakMan(w, h, left, r.Over); var t = large.Kids[0]; t.X = x; t.Y = y; page.Add(t); } else page.Add(new Bx()); page.Kids[0].Fade = true;
        }
        else if (key == "menu") { if (f.Grid.Menu is "hteam" or "ateam" && Place(r, f.Grid.Menu, w, h) is { } on) page.Add(SetList(f, on, w, h)); }
        else if (Place(r, key, w, h) is { } p)
        {
            var (x, y, a, b) = p; bool home = key[0] == 'h';
            switch (key)
            {
                case "hteam": case "ateam": Team(page, f, key, home, x, y, a, b, list: r.Over || Took(n, home).Count <= 13 ? Took(n, home) : null, faces: true); break;
                case "hshape": case "ashape": Shape(page, f, key, home, x, y, a, b); break;
                case "hnet": case "anet": case "hshots": case "ashots": case "hheat": case "aheat": Draw(page, f, key, x, y, a, b); break;
                case "mom": Momentum(page, f, x, y, a, b, r.Early ? 45 : NowRule.Length(Math.Max(n.Minute, 48), n.Extra, n.Momentum.Count), r.Over ? "Full time" : r.Early ? "Half-time" : null, Mostly(n, a - 2 - 12 - 90 - 26)); break;
                case "race": Added(page, r, x, y, a, b); break;
                case "stats": Stats(page, f, x, y, a, b); break;
                case "star": if (r.Over) Star(page, r, x, y, a, b); else BestSoFar(page, r, x, y, a, b); break;
                case "table": if (n.Table.Count == 0 && f.Meetings.Count > 0) Met(page, r, x, y, a, b); else Table(page, f, x, y, a, b, r.Over ? "League table" : "Live table"); break;
                case "events": Happened(page, r, x, y, a, b); break;
                case "stand": Best(page, f, x, y, a, b, true, r.Best, r.Over); break;
                case "advice": if (r.Tip >= 0 && r.Tip < r.Changes.Count || f.Advice == "" && r.Changes.Count > 0) Change(page, r, x, y, a, b); else Advice(page, f, x, y, a, b, r.Changes.Count); break;
                case "scores": Scores(page, f, x, y, a, b, r.Over ? "Results" : "Latest scores", r.Over ? r.Others.Select(o => new NowScore { Home = o.Home, Away = o.Away, Result = o.Score }).ToList() : null); break;
                case "next": Ahead(page, r, x, y, a, b); break;
                case "line": { var t = Panel(page, "line", x, y, a, b); ReportPlan.Fit(t, 12, (b - 2) / 2 - 11, a - 26, r.Line, 15.5f, White, false, 0); break; }
            }
        }
        if (page.Kids == null || page.Kids.Count == 0) page.Add(new Bx()); var part = page.Kids[0]; part.Key = key; if (part.W > 0 && Views.Any(v => v.Key == key[1..])) { part.Do = $"wide:{key[0]}:{key[1..]}"; if (Slim(w)) Choose(part, key); } return part;
    }
    private static Bx SetList(StageFacts f, (float X, float Y, float W, float H) at, float w, float h) => Lists(w, h, at.X + at.W - 189, at.Y + 36, 180, Sets.Select(s => s.Name).ToList(), f.Grid.Set[f.Grid.Menu == "hteam" ? 0 : 1], $"set:{(f.Grid.Menu == "hteam" ? 0 : 1)}:");

    // ---- who played ------------------------------------------------------------------------------------------------------------------------------------------------

    // The eleven who began, as they stood, then those who came on, as they came
    internal static List<NowMan> Took(NowFacts n, bool home)
    {
        var s = n.Of(home); var all = s.Men.Concat(s.Rest.Where(m => m.On > 0 || m.Off > 0 || m.Came)).ToList();
        return all.Where(m => m.On <= 0 && !m.Came).OrderBy(NowRule.Stands).ThenBy(m => m.No).Concat(all.Where(m => m.On > 0 || m.Came).OrderBy(m => m.On).ThenBy(NowRule.Stands).ThenBy(m => m.No)).ToList();
    }

    // Who had the most of it, in words and whole: of the spells, those nobody had left out
    internal static string Mostly(NowFacts n, float room = 999)
    {
        int home = n.Momentum.Count(v => v > 0.05f), away = n.Momentum.Count(v => v < -0.05f), most = Math.Max(home, away); if (most == 0) return ""; var s = home > away ? n.Home : n.Away;
        var says = home == away ? new[] { "Even" } : new[] { $"{s.Short} {most} of {n.Momentum.Count} periods", $"{s.Short} {most} of {n.Momentum.Count}", s.Short, "" }; return says.First(q => Wide(q, 13) <= room || q == "");
    }

    // ---- the chances added up -----------------------------------------------------------------------------------------------------------------------------------------

    // to: how long its axis is, where that isn't as long as the match has been
    private static void Added(Bx page, BreakFacts r, float x, float y, float w, float h, int to = 0)
    {
        var n = r.Now; var l = r.Chances; var t = Graph(page, "race", x, y, w, h, "Expected goals", "Cumulative xG"); if (l.Count < 2) { if (r.Settled) Nothing(t, w, h, "No chance data for this match"); return; }
        const float left = 14, end = 58, foot = 20; float gw = w - 2 - left - end, gh = h - 2 - GraphH - foot - 6; if (to == 0) to = r.Early ? 45 : NowRule.Length(Math.Max(n.Minute, 48), n.Extra, n.Momentum.Count); double most = Math.Max(0.5, l.Max(q => Math.Max(q.Home, q.Away)) * 1.06);
        float X(float m) => Math.Clamp(m / to, 0, 1) * gw; float Y(double v) => gh - (float)(v / most) * gh; float last = Math.Max(l[^1].Minute, Math.Min(n.Minute, to)); uint hc = Tint(n, true), ac = Tint(n, false); double hv = l[^1].Home, av = l[^1].Away;
        float[] Steps(Func<(float Minute, double Home, double Away), double> v) { var o = new List<float> { 0, gh }; double was = 0; foreach (var q in l) { float at = X(q.Minute); o.Add(at); o.Add(Y(was)); was = v(q); o.Add(at); o.Add(Y(was)); } o.Add(X(last)); o.Add(Y(was)); return o.ToArray(); }
        var home = Steps(q => q.Home); var away = Steps(q => q.Away); var dots = n.Events.Where(NowTable.Scores).Select(e => (X: X(e.Minute), Y: Y(l.Where(q => q.Minute <= e.Minute + 0.5f).Select(q => e.Home ? q.Home : q.Away).DefaultIfEmpty(0).Last()), e.Home)).ToList();
        var b = t.Add(new Bx { X = left, Y = GraphH + 3, W = gw, H = gh + 3, Sig = string.Join(";", l) + "|" + string.Join(";", dots) + $"|{to}{hc}{ac}" });
        b.Draw = p =>
        {
            for (int i = 0; i <= 2; i++) p.Line(0, gh * i / 2, gw, gh * i / 2, Rule, 1, 1); foreach (int m in new[] { 45, 90 }) if (m < to) p.Line(X(m), 0, X(m), gh, Grey, 0.6f, 1, true);
            // whoever had more is filled to the ground, a strip a step
            var big = hv >= av ? home : away; for (int i = 0; i + 3 < big.Length; i += 2) if (big[i + 2] > big[i]) p.Rect(big[i], big[i + 1], big[i + 2] - big[i], gh - big[i + 1], hv >= av ? hc : ac, 0.12f);
            p.Path(home, hc, 1, 2); p.Path(away, ac, 1, 2); foreach (var d in dots) { p.Disc(d.X, d.Y, 5.5f, d.Home ? hc : ac, 1); p.Disc(d.X, d.Y, 3.2f, White, 1); }
        };
        b.Spots = n.Events.Where(NowTable.Scores).Zip(dots, (e, d) => new TipSpot { X = d.X, Y = d.Y, Title = $"{NowRule.What(e.Kind)}, {e.Minute}'", Rows = new() { (n.Of(e.Home).Short, NowRule.Said(e)) } }).ToList();
        // what they come to, beside the ends, and never on each other
        float hy = Y(hv), ay = Y(av); if (Math.Abs(hy - ay) < 19) { float m = (hy + ay) / 2; (hy, ay) = hy <= ay ? (m - 9.5f, m + 9.5f) : (m + 9.5f, m - 9.5f); } float up = Math.Max(0, 5 - Math.Min(hy, ay)), down = Math.Max(0, Math.Max(hy, ay) - gh + 4);
        // (FM's own total, as Match Stats has it: the shots of its graph are rounded before they are added up)
        double Total(NowSide s, double graph) { double own = s.S[Stat("ExpectedGoals")]; return double.IsNaN(own) ? graph : own; }
        foreach (var (v, at, c, k) in new[] { (Total(n.Home, hv), hy, hc, "xh"), (Total(n.Away, av), ay, ac, "xa") }) T(t, left + gw + 6, GraphH + 3 + at + up - down - 10.5f, end - 14, NowRule.Write(v, 'g'), 15, c, true, 1).Live = k;
        Minutes(t, left, GraphH + gh + 8, gw, to, r.Over);
    }
    // Under a graph of the match: every quarter of an hour, the breaks by their name
    private static void Minutes(Bx t, float x, float y, float w, int to, bool over)
    {
        for (int m = 0; m <= to; m += to > 90 ? 30 : 15) { string s = m == to && (over || to == 45) ? over ? "Full time" : "Half-time" : m == 45 ? "Half-time" : m + "'"; if (m > 0 && m < to && w * (to - m) / to < Wide(over ? "Full time" : to == 45 ? "Half-time" : to + "'", 12) + Wide(s, 12) / 2 + 2) continue; T(t, x + w * m / to - (m == 0 ? 0 : m == to ? 80 : 40), y, 80, s, 12, Grey, false, (sbyte)(m == 0 ? -1 : m == to ? 1 : 0)); }
        if (to > 90) T(t, x + w * 45 / to - 40, y, 80, "Half-time", 12, Grey, false, 0);
    }

    // ---- the best of them ------------------------------------------------------------------------------------------------------------------------------------------------

    private static List<NowMan> Rated(NowFacts n) => MatchStage.On(n).Concat(n.Home.Rest).Concat(n.Away.Rest).Where(m => m.Rating > 0).ToList();
    private static double MarkOf(BreakFacts r, NowMan m) => r.Star == m && r.StarMark > 0 ? r.StarMark : m.Rating;

    private static void BestSoFar(Bx page, BreakFacts r, float x, float y, float w, float h)
    {
        var n = r.Now; var m = r.Best; var t = Panel(page, "star", x, y, w, h, "Highest rating", m == null ? "" : "Match rank"); float iw = w - 2; if (m == null) { Nothing(t, w, h, "No ratings yet"); return; }
        const float bh = 58; Who(t, r, m, 0, HeadH, w > 400 ? iw / 2 : iw, bh, 44); var all = Rated(n); bool wide = w > 400; if (!wide) Hr(t, 12, HeadH + bh, iw - 24);
        // what he is highest in: four of his figures, in their usual order
        var l = MatchNowCard.Lines(m).Where(q => q.At is not (NowRule.Foul or NowRule.Km or NowRule.Lost) && m.V[q.At] > 0).OrderBy(q => MatchStage.Place(all, m, q.At, q.Less)).Take(wide ? 5 : 4).ToList(); l = MatchNowCard.Lines(m).Where(l.Contains).ToList();
        float top = wide ? HeadH : HeadH + bh, left = wide ? iw / 2 : 0, lw = iw - left, rh = (h - 2 - top - 3) / Math.Max(wide ? 5 : 4, l.Count);
        for (int i = 0; i < l.Count; i++)
        {
            var q = l[i]; var b = t.Add(new Bx { X = left, Y = top + i * rh, W = lw, H = rh }); if (i > 0) Hr(b, 12, 0, lw - 24); float mid = rh / 2; int at = MatchStage.Place(all, m, q.At, q.Less);
            float z = Body; while (z > 11 && Wide(q.Name, z) > lw - 160) z -= 0.5f; T(b, 12, mid - z * 0.7f, lw - 160, q.Name, z, Soft); T(b, lw - 146, mid - 9.5f, 84, MatchStage.Told(m, q).Replace(" of ", "/"), Body, White, false, 1).Live = "v" + i; T(b, lw - 56, mid - 9.5f, 44, NowRule.Nth(at), Body, Scale.Band(MatchStage.Pct(all, m, q.At, q.Less)), false, 1).Live = "r" + i;
        }
    }
    // Why he is the best: only what speaks for him, the two that count most
    private static string Why(NowMan m)
    {
        string N(double v, string one, string many) => v == 1 ? one : $"{v:0} {many}"; var l = new List<string>();
        if (m.Goals > 0) l.Add(N(m.Goals, "goal", "goals")); if (m.Assists > 0) l.Add(N(m.Assists, "assist", "assists"));
        foreach (var (at, least, one, many) in new[] { (NowRule.Saves, 2, "save", "saves"), (NowRule.Key, 2, "key pass", "key passes"), (NowRule.Tackle, 3, "tackle won", "tackles won"), (NowRule.Cut, 3, "interception", "interceptions"), (NowRule.Past, 3, "dribble", "dribbles") }) if (m.V[at] >= least) l.Add(N(m.V[at], one, many));
        string s = string.Join(", ", l.Take(2)); return s == "" ? "" : char.ToUpperInvariant(s[0]) + s[1..];
    }
    // Face, name, why, mark: a row of the panel, to be pressed
    private static void Who(Bx t, BreakFacts r, NowMan m, float x, float y, float w, float h, float face)
    {
        var b = t.Add(new Bx { X = x, Y = y, W = w, H = h, Do = "man:" + m.Id, Lit = true }); Hr(b, 12, 0, w - 24); float mid = h / 2, nx = 12 + face + 11; Faced(b, 12, mid - face / 2, face, m, r.Now, 2); Rating(b, w - 12, mid, MarkOf(r, m), "mark");
        Icon(b, nx, mid - 10, m.P); float room = w - 12 - 42 - 8 - nx; Called(b, nx + FaceIcon + 5, mid - 10, room - FaceIcon - 5, m.P.Is ? m.P.Name : m.Says, 15, White); string did = Why(m); ReportPlan.Fit(b, nx, mid + 1, room, ShapeRule.Within(did == "" ? r.Now.Of(m.Home).Short : did, room, 11.5f), 13, Soft);
    }

    private static void Star(Bx page, BreakFacts r, float x, float y, float w, float h)
    {
        var n = r.Now; var m = r.Best; var t = Panel(page, "star", x, y, w, h, r.Star == m && m != null || !r.Settled ? "Player of the match" : "Highest rating"); float iw = w - 2; if (m == null) { Nothing(t, w, h, r.Settled ? "No ratings" : ""); return; }
        const float bh = 98, pw = 72, ph = 80; var b = t.Add(new Bx { Y = HeadH, W = iw, H = bh, Do = "man:" + m.Id, Lit = true }); Hr(b, 12, 0, iw - 24); b.Add(new Bx { X = 12, Y = 9, W = pw, H = ph, Fill = Olr.Lifted, Edge = Olr.Edge, Round = 6 }); b.Add(new Bx { X = 14, Y = 11 + (ph - pw) / 2, W = pw - 4, H = pw - 4, Face = m.P });
        float nx = 12 + pw + 14, room = iw - 12 - nx; Icon(b, nx, 25, m.P); Called(b, nx + FaceIcon + 5, 25, room - FaceIcon - 5, m.P.Is && (m.Shirt == "" || Room(m.P.Name, 14) <= room - FaceIcon - 5) ? m.P.Name : m.Says, 16, White); string did = Why(m); var deeds = Deeds(m, 20, room - 50); if (deeds.Count > 0) { did = Rest(did); foreach (var q in deeds) { q.X += nx + 50; q.Y += 62; b.Add(q); } } ReportPlan.Fit(b, nx, 36, room, ShapeRule.Within(did == "" ? n.Of(m.Home).Short : did, room, 11.5f), Body, Soft); Rating(b, nx + 42, 72, MarkOf(r, m), "mark");
        Hr(t, 12, HeadH + bh, iw - 24); Pie(t, r.Stage, m, new StageMan { Settled = true }, false, Rated(n), 0, HeadH + bh + 2, iw, h - 2 - HeadH - bh - 4, 8);
    }

    // ---- what happened ------------------------------------------------------------------------------------------------------------------------------------------------------

    // As it came. After the match the goals and what turned it, with the rest where there is room; a shoot-out is its last line
    private static void Happened(Bx page, BreakFacts r, float x, float y, float w, float h)
    {
        var n = r.Now; var all = n.Events.Where(e => e.Minute >= 0).ToList(); int room = (int)((h - 2 - HeadH - 4) / 25) - (r.Pens != null ? 1 : 0); bool some = r.Over && all.Count > room; if (some) all = all.Where(e => e.Kind is not (NowKind.Yellow or NowKind.Sub or NowKind.Hurt)).ToList();
        string aside = r.Over ? some ? "Goals and red cards" : r.Called == "Full time" ? "" : r.Called : r.Early ? "First half" : r.Called; if (r.Pens is { } p && p.Home != p.Away) aside = "After extra time"; Events(page, r.Stage, x, y, w, h, all, aside, r.Pens);
    }

    // ---- the dugout: a change worth making -------------------------------------------------------------------------------------------------------------------------------------

    private static void Change(Bx page, BreakFacts r, float x, float y, float w, float h)
    {
        int i = Math.Clamp(r.Tip, 0, r.Changes.Count - 1); var (off, on, why, offer, state) = r.Changes[i]; int before = r.Stage.Advice != "" ? Math.Max(1, r.Stage.AdviceOf) : 0, count = before + r.Changes.Count; var t = Panel(page, "advice", x, y, w, h, "Suggested changes", r.Early ? "Second half" : "Extra time"); float iw = w - 2, by = h - 2 - 28 - 8, rh = Math.Min(46, (by - HeadH - 6) / 2);
        foreach (var (m, words, k, act) in new[] { (off, why, 0, "Off"), (on, offer, 1, "On") })
        {
            var b = t.Add(new Bx { Y = HeadH + k * rh, W = iw, H = rh, Do = "man:" + m.Id, Lit = true }); Hr(b, 12, 0, iw - 24); float mid = rh / 2, face = Math.Min(30, rh - 8), nx = 12 + face + 9, aw = 26; Faced(b, 12, mid - face / 2, face, m, r.Now, 1.5f, k == 0 ? Olr.Bad : Good); T(b, iw - 12 - aw, mid - 9.5f, aw, act, 13, k == 0 ? Olr.BadText : Good, false, 1);
            Icon(b, nx, mid - 8, m.P); Called(b, nx + FaceIcon + 5, mid - 8, iw - 24 - aw - nx - FaceIcon - 5, m.Says, Body, White); ReportPlan.Fit(b, nx, mid + 0.5f, iw - 24 - aw - nx, words, 12.5f, Soft);
        }
        if (state != "") T(t, 12, by + 3, 90, state, 14, state == "Set" ? Good : Olr.Amber); else Press(t, 12, by, "Swap", r.CanSwap ? $"swap:{off.No}:{on.No}" : null, true);
        if (count < 2) return; int at = before + i; float ax = iw - 12 - 25 - 28; foreach (bool back in new[] { true, false }) { Arrow(t, ax, by, back, back ? at > 0 ? "tip:back" : null : at < count - 1 ? "tip:next" : null); ax += 28; } T(t, iw - 12 - 25 - 28 - 60, by + 4, 54, $"{at + 1} of {count}", 12.5f, Grey, false, 1);
    }
    private static void Arrow(Bx t, float x, float y, bool back, string act)
    {
        var a = t.Add(new Bx { X = x, Y = y, W = 25, H = 28, Fill = Olr.Bar, FillA = act != null ? 1 : 0.5f, Edge = Olr.EdgeStrong, EdgeA = act != null ? 1 : 0.5f, Round = 4, Do = act, Lit = act != null }); a.Add(new Bx { X = 7, Y = 7, W = 9, H = 13, Sig = back ? "<" : ">", Draw = p => p.Path(back ? new[] { 7f, 1f, 2f, 6.5f, 7f, 12f } : new[] { 2f, 1f, 7f, 6.5f, 2f, 12f }, Ink, act != null ? 1 : 0.35f, 1.6f) });
    }

    // ---- what comes next ------------------------------------------------------------------------------------------------------------------------------------------------------

    private static void Ahead(Bx page, BreakFacts r, float x, float y, float w, float h)
    {
        var t = Panel(page, "next", x, y, w, h, "Next match"); float iw = w - 2, ih = h - 2 - HeadH - 3; var l = r.After.Take(3).ToList(); if (!r.Settled && !r.Next.Is && l.Count == 0) return; float top = HeadH, rh = Math.Min(44, ih / 4);
        if (r.Next.Is) { var b = t.Add(new Bx { Y = top, W = iw, H = rh }); Hr(b, 12, 0, iw - 24); Crest(b, 14, rh / 2, 26, r.Next); Club(b, 51, rh / 2 - 8, iw - 63, r.Next, Body, White); ReportPlan.Fit(b, 51, rh / 2 + 0.5f, iw - 63, MatchDayPlan.Joined(r.NextWhen, r.NextWhere), 12.5f, Soft); top += rh; }
        foreach (var (m, why, gone) in l)
        {
            uint ink = gone ? Olr.Bad : Olr.Amber; var b = t.Add(new Bx { Y = top, W = iw, H = rh, Do = "man:" + m.Id, Lit = true }); Hr(b, 12, 0, iw - 24); float mid = rh / 2; Faced(b, 12, mid - 14, 28, m, r.Now, 1.5f, ink); Icon(b, 51, mid - 8, m.P); Called(b, 51 + FaceIcon + 5, mid - 8, iw - 68 - FaceIcon, m.Says, Body, White); ReportPlan.Fit(b, 51, mid + 0.5f, iw - 63, ShapeRule.Within(why, iw - 63, 11), 12.5f, ink); top += rh;
        }
        if (l.Count == 0) { var b = t.Add(new Bx { Y = top, W = iw, H = rh }); Hr(b, 12, 0, iw - 24); T(b, 12, rh / 2 - 9.5f, iw - 24, "No injuries, suspensions or fatigue", Body, Grey); }
    }

    // ---- a cup tie has no table: how the two have done against each other -----------------------------------------------------------------------------------------------------

    private static void Met(Bx page, BreakFacts r, float x, float y, float w, float h)
    {
        var t = Panel(page, "table", x, y, w, h, "Last meetings", Record(r.Stage.Meetings, w - 2 - 12 - 118 - 26)); Games(t, r.Stage.Meetings, HeadH, w - 2, h - 2 - HeadH - 4, 37, true);
    }
    internal static string Record(IReadOnlyList<Game> l, float room = 999)
    {
        int w = l.Count(g => g.Result is > 0 and not 2), d = l.Count(g => g.Result == 0), b = l.Count(g => g.Result < 0); if (w + d + b == 0) return "";
        return new[] { $"Won {w}, drew {d}, lost {b}", $"Won {w} of {w + d + b}", "" }.First(s => Wide(s, 12) <= room || s == "");
    }
    // Matches played, the last one first: how it went for you, against whom, when, the score. same: all of them against the same one, whose name is over them
    internal static int Shown(float h) => Math.Max(1, (int)(h / 26));       // how many of them a height has room for
    internal static void Games(Bx t, IReadOnlyList<Game> l, float y, float w, float h, float most, bool same = false)
    {
        int count = Math.Min(Shown(h), l.Count); if (count == 0) return; float rh = Math.Min(most, h / count); var show = l.Take(count).ToList(); const float sw = 42; float right = w - 12 - sw; string Where(Game g) => g.Neutral ? "Neutral" : g.Home ? "Home" : "Away";
        float dw = show.Max(g => DayRule.When(g.Day, same) is { Length: > 0 } d ? Room(d, 12.5f) : 0), ww = same ? 0 : show.Max(g => Room(Where(g), 12.5f)); if (dw > 0) dw += 4; if (!same && show.Max(g => Room(g.Opp.Brief != "" ? g.Opp.Brief : g.Opp.Name, Body - 1.5f)) > right - dw - ww - 66 - 14) ww = 0;       // where they were, only if it is beside every name
        for (int i = 0; i < count; i++)
        {
            var g = show[i]; var b = t.Add(new Bx { Y = y + i * rh, W = w, H = rh }); Hr(b, 12, 0, w - 24); float mid = rh / 2; bool told = g.Result != 2;
            if (told) Result(b, 12, mid - 9, 20, g.Result, 18); else b.Add(new Bx { X = 12, Y = mid - 9, W = 20, H = 18, Fill = Nought, Round = Olr.Chip }); T(b, right, mid - 9.5f, sw, g.Score, Body, White, true, 1); if (dw > 0) T(b, right - dw, mid - 9, dw - 4, DayRule.When(g.Day, same), 12.5f, Grey, false, 1);
            Crest(b, 41, mid, 17, g.Opp); if (same) { T(b, 66, mid - 9.5f, right - dw - 72, w > 450 && g.Comp.Is ? $"{Where(g)}, {g.Comp.Name}" : Where(g), Body, Ink); continue; } if (ww > 0) T(b, right - dw - ww - 6, mid - 9, ww, Where(g), 12.5f, Grey); Club(b, 66, mid, right - dw - (ww > 0 ? ww + 12 : 6) - 66, g.Opp, Body);
        }
    }
}
