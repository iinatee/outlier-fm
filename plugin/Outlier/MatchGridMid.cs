using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

// The match itself, between the two sides (MatchGrid.cs): who has been on top, the figures, the small live pitch, what happened, the dugout, who stands out,
// the live table and the other grounds.
internal static partial class MatchGrid
{
    internal static uint Tint(NowFacts n, bool home) => MatchNowPlan.Mark(n, home);

    // ---- momentum ------------------------------------------------------------------------------------------------------------------------------------------------

    internal static string OnTop(NowFacts n)
    {
        string s = NowRule.OnTop(n.Momentum, n.Minute, n.Home.Short, n.Away.Short, n.MomentumAt).TrimEnd('.'); int cut = s.IndexOf(", ", StringComparison.Ordinal);
        return s == "" ? "" : s.StartsWith("Neither", StringComparison.Ordinal) || cut < 0 ? "Even" : $"{s[..cut]} {s[(cut + 2)..]}";
    }

    // to: how long its axis is, end: what stands at the end of it, aside: what is said of it, where not the match as it runs
    private static void Momentum(Bx page, StageFacts f, float x, float y, float w, float h, int to = 0, string end = null, string aside = null)
    {
        var n = f.Now; var t = Graph(page, "mom", x, y, w, h, "Momentum", aside != null ? aside : w < 290 ? "" : w < 400 && OnTop(n).IndexOf(" since", StringComparison.Ordinal) is > 0 and var brief ? OnTop(n)[..brief] : OnTop(n)); const float left = 32, foot = 18; float iw = w - 2 - left - 8, ih = h - 2 - GraphH - foot, top = 14; var b = t.Add(new Bx { X = left, Y = GraphH, W = iw, H = ih + foot });
        if (to == 0) to = n.Extra || n.Minute > 99 ? 120 : 90; float At(float m) => Math.Clamp(m / to, 0, 1) * iw; float mid = R(top + (ih - 2 * top) / 2), half = (ih - 2 * top) / 2;
        b.Add(new Bx { Y = top, W = iw, H = ih - 2 * top, Fill = White, FillA = 0.022f }); Crest(t, 8, GraphH + mid - half / 2 - 1, 17, n.Home.Team); Crest(t, 8, GraphH + mid + half / 2 + 1, 17, n.Away.Team);
        foreach (int m in new[] { 45, 90 }) if (m < to) b.Add(new Bx { X = At(m), W = 1, H = ih, Sig = "half", Draw = p => p.Line(0.5f, 0, 0.5f, ih, Grey, 0.6f, 1, true) });
        // one line that swells to the side that is on top. A figure is a figure all match long: the height isn't measured by the strongest spell, so a long siege isn't one block
        var mx = new List<float>(); var my = new List<float>(); if (n.Momentum.Count > 0) { mx.Add(0); my.Add(0); } for (int i = 0; i < n.Momentum.Count; i++) { float from = NowRule.Begins(n.MomentumAt, i), till = Math.Min(NowRule.Begins(n.MomentumAt, i + 1), Math.Max(n.Minute, from + 0.5f)); mx.Add(At((from + till) / 2)); my.Add((float)Math.Tanh(n.Momentum[i] * 1.25) * half); }
        if (mx.Count > 1) { mx.Add(At(Math.Max(n.Minute, 1))); my.Add(my[^1]); var (sx, sy) = Curve(mx.ToArray(), my.ToArray());
            b.Add(new Bx { W = iw, H = ih, Sig = string.Join(",", sy.Select(v => v.ToString("0", Inv))), Draw = p => { foreach (bool up in new[] { true, false }) { uint c = Tint(n, up); var run = new List<float>(); void Flush() { if (run.Count > 2) { var area = new List<float> { run[0], mid }; area.AddRange(run); area.Add(run[^2]); area.Add(mid); p.Area(area.ToArray(), c, 0.30f); p.Path(run.ToArray(), c, 1, 2f); } run.Clear(); }
                for (int i = 0; i < sx.Length; i++) { bool on = up ? sy[i] >= 0 : sy[i] <= 0; if (on) { run.Add(sx[i]); run.Add(mid - sy[i]); } else Flush(); } Flush(); } p.Disc(sx[^1], mid - sy[^1], 3.5f, Tint(n, sy[^1] >= 0), 1); } }); }
        b.Add(new Bx { Y = mid, W = iw, H = 1, Fill = Nought });
        // goals: a line down to their minute with who scored, the home side's along the top and the away side's along the foot
        var spots = new List<TipSpot>(); var sig = new System.Text.StringBuilder();
        foreach (bool home in new[] { true, false })
        {
            var goals = n.Events.Where(e => e.Home == home && NowTable.Scores(e)).OrderBy(e => e.Minute).ToList(); float free = iw + 4;
            // from the last one back: a name goes as far right as the next one lets it, whole or as the minute alone
            var put = new List<(float X, float W, string S)>();
            for (int i = goals.Count - 1; i >= 0; i--)
            {
                var e = goals[i]; float gx = At(e.Minute); string whole = $"{e.Minute}' {e.Who}{(e.Kind == NowKind.Own ? " (og)" : "")}"; bool done = false;
                foreach (string s in new[] { "Goal " + whole, whole, $"{e.Minute}' {MatchStage.Brief(e.Who)}", e.Minute + "'" }) { float sw = Wide(s, 12.5f, true) + 2; float at = gx + 5 + sw <= free ? gx + 5 : gx - 5 - sw; if (at < 0 || at + sw > free || i > 0 && at < At(goals[i - 1].Minute) + 1) continue; put.Add((at, sw, s)); free = Math.Min(gx, at) - 4; done = true; break; }
                if (!done) free = gx - 3; b.Add(new Bx { X = gx - 0.5f, Y = home ? 2 : mid, W = 1.5f, H = home ? mid - 2 : ih - 2 - mid, Fill = White });
            }
            foreach (var (gx, sw, s) in put) T(b, gx, home ? -2.5f : ih - 15.5f, sw, s, 12.5f, White, true);
        }
        foreach (var e in n.Events) { spots.Add(new TipSpot { X = At(e.Minute), Y = e.Home ? mid - half / 2 : mid + half / 2, Title = $"{NowRule.What(e.Kind)}, {e.Minute}'", Rows = new() { (n.Of(e.Home).Short, NowRule.Said(e)) } }); sig.Append((int)e.Kind).Append(e.Minute); }
        if (spots.Count > 0) b.Add(new Bx { W = iw, H = ih, Spots = spots, Sig = sig.ToString() });
        for (int m = 0; m <= to; m += to > 90 || iw < 230 ? 30 : 15) if ((m != 45 || to == 45) && (m == 0 || m == to || end == null || iw * (to - m) / to >= Wide(end, 12) + 16)) T(b, At(m) - 40 + (m == 0 ? 40 : m == to ? -40 : 0), ih - 1, 80, m == to && end != null ? end : m + "'", 12, Grey, false, (sbyte)(m == 0 ? -1 : m == to ? 1 : 0));
        if (to > 45) T(b, At(45) - (iw < 380 ? 11 : 40), ih - 1, iw < 380 ? 22 : 80, iw < 380 ? "HT" : "Half-time", 12, Grey, false, 0).Fill = Back;
    }

    // A line through all of the points that never swings past one of them
    internal static (float[] X, float[] Y) Curve(float[] x, float[] y)
    {
        int n = x.Length; var d = new float[n - 1]; var m = new float[n]; for (int i = 0; i < n - 1; i++) d[i] = (y[i + 1] - y[i]) / Math.Max(0.01f, x[i + 1] - x[i]); m[0] = d[0]; m[n - 1] = d[n - 2]; for (int i = 1; i < n - 1; i++) m[i] = d[i - 1] * d[i] <= 0 ? 0 : 2 * d[i - 1] * d[i] / (d[i - 1] + d[i]);
        var ox = new List<float>(); var oy = new List<float>(); for (int i = 0; i < n - 1; i++) { float h = x[i + 1] - x[i]; int k = Math.Max(2, (int)(h / 3)); for (int j = 0; j < k; j++) { float t = j / (float)k, a = t * t, c = a * t; ox.Add(x[i] + t * h); oy.Add((2 * c - 3 * a + 1) * y[i] + (c - 2 * a + t) * h * m[i] + (3 * a - 2 * c) * y[i + 1] + (c - a) * h * m[i + 1]); } } ox.Add(x[^1]); oy.Add(y[^1]); return (ox.ToArray(), oy.ToArray());
    }

    // ---- the figures ---------------------------------------------------------------------------------------------------------------------------------------------

    private static int Stat(string path) => Array.FindIndex(NowRule.Stats, s => s.Path == path);
    private static readonly (int At, string Name)[] Figure = { (Stat("ExpectedGoals"), "Expected goals"), (Stat("TotalShots"), "Shots"), (Stat("ShotsOnTarget"), "On target"), (Stat("TotalPossession"), "Possession"), (Stat("PassCompletionPercentage"), "Passes completed"),
        (Stat("Corners"), "Corners"), (Stat("TackleCompleted"), "Tackles won"), (Stat("FoulsMade"), "Fouls"), (Stat("YellowCards"), "Yellow cards"), (Stat("DistanceRan"), "Distance, km") };

    private static void Stats(Bx page, StageFacts f, float x, float y, float w, float h)
    {
        var n = f.Now; var t = Panel(page, "stats", x, y, w, h, "Match stats"); bool two = w > 520; float iw = w - 2, cw = two ? (iw - 24 - 28) / 2 : iw - 24; int rows = two ? 5 : 10; float rh = (h - 2 - HeadH - 6) / rows;
        for (int i = 0; i < Figure.Length; i++)
        {
            var (k, name) = Figure[i]; var how = NowRule.Stats[k].How; double a = n.Home.Figure(k) is > 0 and var a_ ? a_ : 0, b = n.Away.Figure(k) is > 0 and var b_ ? b_ : 0; bool said = !double.IsNaN(n.Home.S[k] + n.Away.S[k]); float bx = 12 + (two ? i / 5 * (cw + 28) : 0), by = HeadH + (two ? i % 5 : i) * rh, ty = by + Math.Max(0, (rh - 24) / 2) - 1, line = ty + 20;
            T(t, bx, ty, 44, said ? NowRule.Write(a, how) : "", 13.5f, a >= b ? White : Soft).Live = "x" + i; T(t, bx + 37, ty, cw - 74, name, 13, Soft, false, 0); T(t, bx + cw - 44, ty, 44, said ? NowRule.Write(b, how) : "", 13.5f, b >= a ? White : Soft, false, 1).Live = "y" + i;
            double sum = a + b; float q = sum > 0 ? (float)(a / sum) * (cw - 3) : cw / 2;      // one quiet line while neither has any
            t.Add(new Bx { X = bx, Y = line, W = q, H = 3, Fill = sum > 0 ? Tint(n, true) : Rule, Live = "a" + i }); float gap = sum > 0 ? 3 : 0; t.Add(new Bx { X = bx + q + gap, Y = line, W = cw - gap - q, H = 3, Fill = sum > 0 ? Tint(n, false) : Rule, Live = "b" + i });
        }
    }

    // ---- the small live pitch ------------------------------------------------------------------------------------------------------------------------------------

    private static void Live(Bx page, StageFacts f, float x, float y, float w, float h)
    {
        var t = Graph(page, "live", x, y, w, h, "Live match", f.Grid.On >= 1 ? Latest(f.Now) : null); if (f.Grid.On >= 1 && t.Kids[^1].Live != null) t.Kids[^1].W = w - 150; var (hx, hy, hw, hh) = Hole(x, y, w, h); hx -= x + 1; hy -= y + 1; float jw = w - 2, jh = h - 2; t.Fill = null; if (f.Grid.Large) Shut(t, w - 26, 1.5f, "live:small", 20);
        t.Kids.InsertRange(0, new[] { new Bx { W = jw, H = hy, Fill = Back, FillA = BackA, Round = 6 }, new Bx { Y = hy, W = hx, H = jh - hy, Fill = Back, FillA = BackA, Round = 6 }, new Bx { X = hx + hw, Y = hy, W = jw - hx - hw, H = jh - hy, Fill = Back, FillA = BackA, Round = 6 }, new Bx { X = hx, Y = hy + hh, W = hw, H = jh - hy - hh, Fill = Back, FillA = BackA } });
    }
    // The X at the upper right of what has been opened large
    private static void Shut(Bx t, float x, float y, string act, float size)
    {
        float in_ = (size - 11) / 2; var b = t.Add(new Bx { X = x, Y = y, W = size, H = size, Do = act, Lit = true, Round = 4, TipTitle = "Close", Tip = new() }); b.Add(new Bx { X = in_, Y = in_, W = 11, H = 11, Sig = "x", Draw = p => { p.Line(1, 1, 10, 10, Ink, 1, 1.6f); p.Line(1, 10, 10, 1, Ink, 1, 1.6f); } });
    }

    // ---- all of the figures, over the four panels under them -------------------------------------------------------------------------------------------------------

    // What the men of a side have done taken together stands beside what FM counts for the side
    private static readonly (string Head, (int Stat, int Sum, string Name)[] L)[] Every = {
        ("Attack", new[] { (Stat("ExpectedGoals"), -1, "Expected goals"), (Stat("TotalShots"), -1, "Shots"), (Stat("ShotsOnTarget"), -1, "On target"), (Stat("Corners"), -1, "Corners"), (-1, NowRule.Past, "Dribbles") }),
        ("Passing", new[] { (Stat("TotalPossession"), -1, "Possession"), (Stat("PassCompletionPercentage"), -1, "Passes completed"), (-1, NowRule.Forward, "Progressive passes"), (-1, NowRule.Key, "Key passes") }),
        ("Defence and discipline", new[] { (Stat("TackleCompleted"), -1, "Tackles won"), (-1, NowRule.Cut, "Interceptions"), (-1, NowRule.Air, "Headers won"), (-1, NowRule.Press, "Pressures"), (Stat("FoulsMade"), -1, "Fouls"), (Stat("YellowCards"), -1, "Yellow cards"), (Stat("DistanceRan"), -1, "Distance, km") }) };
    internal static IEnumerable<string> FullNames => Every.SelectMany(g => g.L).Select(l => l.Name);
    // It is laid out as large as it will be from the start and uncovered from above: nothing in it moves while it grows
    private static Bx Full(StageFacts f, float w, float h)
    {
        var (x, y, a, b) = StatsAt(w, h, f.Grid.Full); float to = StatsAt(w, h, 1).H; var n = f.Now; var page = new Bx { W = w, H = h }; var t = Panel(page, "full", x, y, a, b, "Match stats"); t.FillA = 1; t.Clip = true; t.Do = "stats:small"; float iw = a - 2, ih = to - 2; Shut(t, a - 33, 4, "stats:small", 24);
        // whose figures stand on which side. Of each figure one line: its name in the middle, each side's share of it from there outwards, the numbers at the ends, and
        // no bar while neither has any (owner 26 Dec 2026, of 0.37: "I'd like it cleaner")
        const float names = 40, head = 26, pad = 16, num = 48, mid = 164; t.Add(new Bx { Y = HeadH, W = iw, H = names, Fill = Olr.Bar, FillA = 0.45f }); Crest(t, pad, HeadH + names / 2, 22, n.Home.Team); Club(t, pad + 30, HeadH + names / 2, iw / 2 - pad - 42, n.Home.Team, 15, White); Crest(t, iw - pad - 22, HeadH + names / 2, 22, n.Away.Team); Club(t, iw / 2 + 12, HeadH + names / 2, iw / 2 - pad - 42, n.Away.Team, 15, White, 1);
        int rows = Every.Sum(g => g.L.Length), k = 0; const float air = 0; float rh = (ih - HeadH - names - Every.Length * (head + 2 * air)) / rows, at = HeadH + names, side = pad + num + 12, long_ = (iw - mid) / 2 - side - 20;
        foreach (var (group, l) in Every)
        {
            t.Add(new Bx { Y = at, W = iw, H = head, Fill = Olr.Bar }); Hr(t, 0, at, iw); Hr(t, 0, at + head - 1, iw); T(t, 0, at + head / 2 - 9.5f, iw, group, 13, Title, true, 0); at += head + air; float from = at; int row = 0;
            foreach (var (stat, sum, name) in l)
            {
                double Of(bool home) { var s = n.Of(home); return stat >= 0 ? s.Figure(stat) : s.Men.Concat(s.Rest).Where(m => m.V[sum] > 0).Sum(m => m.V[sum]); } double p = Of(true), q = Of(false); bool said = !double.IsNaN(p + q); if (!(p > 0)) p = 0; if (!(q > 0)) q = 0; char how = stat >= 0 ? NowRule.Stats[stat].How : 'n'; float c = at + rh / 2, ty = c - 10; if (row % 2 == 1) t.Add(new Bx { Y = at, W = iw, H = rh, Fill = Olr.Bar, FillA = 0.35f }); if (row++ > 0) Hr(t, 0, at, iw); double all = p + q; float part = all > 0 ? (float)(p / all) : 0;
                T(t, pad, ty, num, said ? NowRule.Write(p, how) : "", 14.5f, all > 0 && p >= q ? White : all > 0 ? Soft : Grey).Live = "fx" + k; T(t, iw / 2 - mid / 2, ty + 0.5f, mid, name, 13.5f, all > 0 ? Ink : Soft, false, 0).Live = "fn" + k; T(t, iw - pad - num, ty, num, said ? NowRule.Write(q, how) : "", 14.5f, all > 0 && q >= p ? White : all > 0 ? Soft : Grey, false, 1).Live = "fy" + k;
                float a1 = part * long_, a2 = all > 0 ? long_ - a1 : 0; foreach (float tx in new[] { side + 10, iw / 2 + mid / 2 + 10 }) t.Add(new Bx { X = tx, Y = c - 3, W = long_, H = 6, Fill = MatchStage.Track }); t.Add(new Bx { X = iw / 2 - mid / 2 - 10 - a1, Y = c - 3, W = a1, H = 6, Fill = Tint(n, true), Live = "fa" + k }); t.Add(new Bx { X = iw / 2 + mid / 2 + 10, Y = c - 3, W = a2, H = 6, Fill = Tint(n, false), Live = "fb" + k }); k++; at += rh;
            }
            // the columns: a number, its bar, the name, the other bar, the other number (owner 26 Dec 2026, of 0.39: "Needs more framing / a table like format")
            foreach (float cx in new[] { side, iw / 2 - mid / 2, iw / 2 + mid / 2, iw - side }) t.Add(new Bx { X = cx, Y = from, W = 1, H = at - from, Fill = Olr.Edge }); at += air;
        }
        return t;
    }

    // The last thing that happened, in the heading of the large live match: the events lie under it
    private static string Latest(NowFacts n)
    {
        var e = n.Events.Where(e => e.Minute >= 0 && e.Who != "").OrderBy(e => e.Minute).LastOrDefault(); if (e == null) return null;
        string what = e.Kind switch { NowKind.Goal => "Goal", NowKind.Own => "Own goal", NowKind.Pen => "Penalty", NowKind.Missed => "Penalty missed", NowKind.NoGoal => "No goal", NowKind.Yellow => "Yellow card", NowKind.Red => "Red card", NowKind.Hurt => "Injury", _ => "Change" }; return $"{e.Minute}' {what}, {(e.Who.EndsWith(" changes", StringComparison.Ordinal) ? e.Other : e.Who)}";
    }
    // ---- what happened -------------------------------------------------------------------------------------------------------------------------------------------

    // some, aside, shot: after a half or the whole of it: which of them, in the order they came, what is said of them, and how a shoot-out ended
    private static void Events(Bx page, StageFacts f, float x, float y, float w, float h, IEnumerable<NowEvent> some = null, string aside = null, (int Home, int Away)? shot = null, float least = 11.5f)
    {
        var n = f.Now; var l = (some ?? n.Events).Where(e => e.Minute >= 0).OrderBy(e => e.Minute).ToList(); var t = Panel(page, "events", x, y, w, h, "Events", aside != null ? aside : l.Count == 0 ? "" : l.Count.ToString(Inv)); float iw = w - 2, ih = h - 2 - HeadH - 4; if (l.Count == 0 && shot == null) { Nothing(t, w, h, some != null ? "No goals, cards or changes" : "No events yet"); return; } int all = l.Count + (shot != null ? 1 : 0);
        int fit = Math.Max(1, (int)(ih / 28)); if (some != null && all > fit) fit = Math.Max(fit, (int)(ih / 25)); float rh = all > fit ? some != null ? 25 : 28 : Math.Min(32, ih / fit); var b = t.Add(new Bx { Y = HeadH, W = iw, H = ih }); int a = 0, c = 0; if (all > fit) { b.Scrolls = true; b.Sig = "events"; }
        var rows = new List<(NowEvent E, string What)>(); foreach (var e in l) { if (NowTable.Scores(e)) { if (e.Home) a++; else c++; } rows.Add((e, e.Kind switch { NowKind.Goal => $"Goal, {a}-{c}", NowKind.Own => $"Own goal, {a}-{c}", NowKind.Pen => $"Penalty, {a}-{c}", NowKind.Missed => "Penalty missed", NowKind.NoGoal => "No goal", NowKind.Yellow => w < 280 ? "Booked" : "Yellow card", NowKind.Red => "Red card", NowKind.Hurt => "Injury", _ => "Change" })); }
        if (some == null) rows.Reverse();                                                        // the latest first: it is what one looks for
        for (int i = 0; i < rows.Count; i++)
        {
            var (e, what) = rows[i]; var r = b.Add(new Bx { Y = i * rh, W = iw, H = rh }); if (i > 0) Hr(r, 12, 0, iw - 24); float mid = rh / 2; bool goal = NowTable.Scores(e); T(r, 8, mid - 9.5f, 32, e.Minute + "'", 13, Grey, false, 1); Crest(r, 48, mid, 17, n.Of(e.Home).Team); float ww = Room(what, Body); T(r, 73, mid - 9.5f, ww, what, Body, goal ? White : Ink, goal);
            string who = e.Kind == NowKind.Goal && e.Assist != "" ? $"{e.Who}, assist {e.Assist}" : e.Kind == NowKind.Sub ? e.Other == "" ? e.Who : e.Who.EndsWith(" changes", StringComparison.Ordinal) ? e.Other : $"{e.Who} for {e.Other}" : e.Who; float room = iw - 73 - ww - 24; float z = 13; string whole = who; if (least < 11.5f && e.Kind == NowKind.Goal && e.Assist != "" && Room(who, 11.5f) > room) who = $"{e.Who} ({e.Assist})"; if (e.Kind is NowKind.Goal or NowKind.Sub && Room(who, least) > room && e.Who != "" && !e.Who.EndsWith(" changes", StringComparison.Ordinal)) who = e.Who; while (z > 9.5f && Room(who, z) > room) z -= 0.5f; if (Wide(who, z) > room) who = ReportPlan.Within(who, z, room, 1); var o = T(r, 73 + ww + 12, mid - z * 0.7f, room, who, z, goal ? White : Soft, false, 1); if (whole != who) { o.TipTitle = what; o.Tip = new() { ("", whole) }; }
        }
        if (shot is { } q) { var r = b.Add(new Bx { Y = rows.Count * rh, W = iw, H = rh }); if (rows.Count > 0) Hr(r, 12, 0, iw - 24); float mid = rh / 2; bool up = q.Home > q.Away; if (q.Home != q.Away) Crest(r, 48, mid, 17, n.Of(up).Team); T(r, 73, mid - 9.5f, 110, $"Penalties, {q.Home}-{q.Away}", Body, White, true); if (q.Home != q.Away) ReportPlan.Fit(r, 190, mid - 9, iw - 202, n.Of(up).Short + " won", 13, White, false, 1); }
    }

    // ---- the dugout ----------------------------------------------------------------------------------------------------------------------------------------------

    // more: how many of ours come after FM's own
    private static void Advice(Bx page, StageFacts f, float x, float y, float w, float h, int more = 0)
    {
        var n = f.Now; int count = Math.Max(1, f.AdviceOf) + more; var t = Panel(page, "advice", x, y, w, h, "Dugout", f.Advice == "" ? "" : f.Adviser.Is ? f.Adviser.Name : count > 1 ? $"{f.AdviceAt} of {count}" : ""); float iw = w - 2; if (f.Advice == "") { Nothing(t, w, h, n.Known ? "No staff advice" : ""); return; }
        float by = h - 2 - 28 - 8, does = f.Does != "" ? 19 : 0, room = by - HeadH - 6 - does; string said = f.Advice; float z = 14; float High() => ReportPlan.High(ReportPlan.Lines(said, z, iw - 24), z); while (z > 12 && High() > room) z -= 0.5f; int lines = Math.Max(1, (int)((room - 1) / (z * 1.5f))); said = ReportPlan.Within(said, z, iw - 24, lines);
        t.Add(new Bx { X = 12, Y = HeadH + 2, W = iw - 24, H = room, Text = said, Size = z, Ink = Ink, Wrap = true, TipTitle = said == f.Advice ? null : f.Advice, Tip = said == f.Advice ? null : new() });
        if (does > 0) ReportPlan.Fit(t, 12, by - 23, iw - 24, f.Does, 13, Title);
        float bx = 12; if (n.TipSet) { float q = Wide("Already set", 14) + 4; MatchDayPlan.Tick(t, bx, by + 5, 18, Good); T(t, bx + 23, by + 3, q, "Already set", 14, Good); bx += q + 34; } else bx = Press(t, bx, by, "Do it", n.TipCan ? "tip:do" : null, true); Press(t, bx, by, "Dismiss", n.TipHas ? "tip:off" : null);
        if (count <= 1 && !n.TipBack && !n.TipOn) return; float ax = iw - 12 - 24 - 28; foreach (bool back in new[] { true, false }) { Arrow(t, ax, by, back, back ? n.TipBack ? "tip:back" : null : n.TipOn || more > 0 ? "tip:next" : null); ax += 28; }
        if (count > 1 && f.Adviser.Is) T(t, iw - 12 - 24 - 28 - 60, by + 4, 54, $"{f.AdviceAt} of {count}", 12.5f, Grey, false, 1);
    }

    // ---- who stands out ------------------------------------------------------------------------------------------------------------------------------------------

    // The last line of the commentary in the place where FM shows it, as FM shows it: there while FM has none
    private static void Commented(Bx page, StageFacts f, float x, float y, float w, float h)
    {
        var t = Panel(page, "said", x, y, w, h); t.Round = h / 2; if (f.Said == "") { Nothing(t, w, h - 2, "No commentary yet"); return; }
        if (f.SaidOn != 0) { t.Fill = f.SaidOn & 0xFFFFFF; t.FillA = 1; t.Edge = null; } ReportPlan.Fit(t, 20, h / 2 - 11.5f, w - 42, f.Said, 15, f.SaidOn != 0 ? f.SaidInk & 0xFFFFFF : Ink, true, 0);
    }

    // The best first, then who leads in what, last the one who has it hardest: each named once, with why
    // without: who has a panel of his own; whole: after the match, those who went off among them
    internal static List<(NowMan M, string Why)> Standing(NowFacts n, int most, NowMan without = null, bool whole = false)
    {
        var all = (whole ? MatchStage.On(n).Concat(n.Home.Rest).Concat(n.Away.Rest).Where(m => m.Rating > 0) : MatchStage.On(n)).ToList(); var l = new List<(NowMan, string)>(); var had = new HashSet<string>(); if (without != null) had.Add(without.Id); void Add(NowMan m, string why) { if (m != null && had.Add(m.Id)) l.Add((m, why)); }
        var rated = all.Where(m => m.Rating > 0).OrderByDescending(m => m.Rating).ToList(); if (rated.Count == 0) return l;
        // with the same mark as the next and nothing done he is no better than they are
        bool Alone(int i, int by) => i + by < 0 || i + by >= rated.Count || Mark(rated[i].Rating) != Mark(rated[i + by].Rating);
        if (rated[0] != without && (Alone(0, 1) || rated[0].Goals + rated[0].Assists > 0)) { string said = ShapeRule.Stands(rated[0], all, true).Text; Add(rated[0], said == "" ? "Highest rated" : ShapeRule.Within(said, 150, Body) + (said.Contains(',') ? "" : ", highest rated")); }
        foreach (var m in rated.Where(m => m.Goals + m.Assists > 0)) Add(m, ShapeRule.Stands(m, all, true).Text);
        var worst = rated[^1]; string low = ShapeRule.Stands(worst, all).Bad ? ShapeRule.Stands(worst, all).Text : ""; bool last = rated.Count > 1 && !had.Contains(worst.Id) && (Alone(rated.Count - 1, -1) || low != "");
        foreach (var (at, what, how, least) in new[] { (NowRule.Xg, " xG, most", 'g', 0.1), (NowRule.Key, " key passes", 'n', 2.0), (NowRule.Saves, " saves", 'n', 2), (NowRule.Past, " dribbles", 'n', 2), (NowRule.Km, " km, most", 'k', 1), (NowRule.Tackle, " tackles won", 'n', 2), (NowRule.Cut, " interceptions", 'n', 2), (NowRule.Pass, " passes", 'n', 10) })
            if (l.Count < most - (last ? 1 : 0) && all.Where(m => !had.Contains(m.Id) && m != worst && m.V[at] >= least).OrderByDescending(m => m.V[at]).ThenByDescending(m => m.Rating).FirstOrDefault() is { } best && all.All(m => !(m.V[at] > best.V[at]))) Add(best, NowRule.Write(best.V[at], how) + what);
        l = l.Take(most - (last ? 1 : 0)).ToList(); if (last) l.Add((worst, (low == "" ? "Lowest rated" : low + (low.Contains(',') ? "" : ", lowest rated")))); return l;
    }
    private static void Best(Bx page, StageFacts f, float x, float y, float w, float h, bool faces = Faces, NowMan without = null, bool whole = false)
    {
        var n = f.Now; var t = Panel(page, "best", x, y, w, h, "Notable players"); float iw = w - 2, ih = h - 2 - HeadH - 4; int fit = Math.Max(1, (int)(ih / 28)); var l = Standing(n, fit, without, whole); float fx = faces ? 44 : 36; if (l.Count == 0) { Nothing(t, w, h, "No ratings yet"); return; } float rh = ih / fit;
        for (int i = 0; i < l.Count; i++)
        {
            var (m, why) = l[i]; var r = t.Add(new Bx { Y = HeadH + i * rh, W = iw, H = rh, Do = "man:" + m.Id, Lit = true }); if (i > 0) Hr(r, 12, 0, iw - 24); float mid = rh / 2; if (faces) { float d = Math.Min(25, rh - 3); Faced(r, 12, mid - d / 2, d, m, n); } else Crest(r, 12, mid, 17, n.Of(m.Home).Team); Icon(r, fx, mid, m.P); float nw = Math.Min(iw * 0.42f, Room(m.Says, Body)); Called(r, fx + 21, mid, nw, m.Says, Body, White);
            float room = iw - fx - 21 - nw - 24, z = 13; var did = Deeds(m, 18, Math.Min(room, iw * 0.4f)); if (did.Count > 0) { float dw = Long(did); foreach (var q in did) { q.X += iw - 12 - dw; q.Y += R(mid - 9); r.Add(q); } why = Rest(why); room -= dw + 7; if (why == "" || ShapeRule.Within(why, room, 11) is var kept && Wide(kept, 11) > room) continue; } while (z > 11 && Wide(why, z) > room) z -= 0.5f; T(r, fx + 21 + nw + 12, mid - z * 0.7f, room, ShapeRule.Within(why, room, z), z, Soft, false, 1);
        }
    }

    // ---- the table and the other grounds --------------------------------------------------------------------------------------------------------------------------

    internal static uint? Zoned(int zone) => CompSitePlan.ZoneInk(zone);
    private static void Table(Bx page, StageFacts f, float x, float y, float w, float h, string title = "Live table", float most = 28)
    {
        // the whole league as long as a row keeps 19 (twenty clubs in the team talk's); of a larger one the part with us in it
        var n = f.Now; var t = Panel(page, "table", x, y, w, h, title, f.League.Name); float iw = w - 2, ih = h - 2 - HeadH - 22 - 4; if (n.Table.Count == 0) { Nothing(t, w, h, n.NoTable ? "No table in this competition" : "Loading"); return; }
        float rh = Math.Min(most, ih / n.Table.Count); if (rh < 19) rh = 21; int fit = (int)((ih + 1) / rh); var (from, to) = NowRule.Window(n.Table, fit); bool full = n.Table.Any(r => !double.IsNaN(r.Won));
        var cols = full ? new[] { ("P", 19f), ("W", 19f), ("D", 18f), ("L", 18f), ("GD", 28f), ("Pts", 28f) } : new[] { ("P", 28f), ("GD", 36f), ("Pts", 34f) };
        // (two figures each once ten matches are played: "38" and "20" ran into one another)
        float Most(Func<NowRow, double> of) => n.Table.Max(r => Wide(double.IsNaN(of(r)) ? "" : of(r).ToString("0", Inv), 13, false)) + 5; var need = full ? new[] { Most(r => r.Played), Most(r => r.Won), Most(r => r.Drawn), Most(r => r.Lost), Most(r => r.Diff), Most(r => r.Points) + 1 } : new[] { Most(r => r.Played), Most(r => r.Diff), Most(r => r.Points) + 1 }; for (int i = 0; i < cols.Length; i++) cols[i].Item2 = Math.Max(cols[i].Item2, need[i]);
        float right = iw - 10, names = right - cols.Sum(c => c.Item2); float at = names; foreach (var (c, cw) in cols) { T(t, at, HeadH + 1, cw, c, 12.5f, Grey, false, 1); at += cw; }
        for (int i = from; i < to; i++)
        {
            var q = n.Table[i]; var r = t.Add(new Bx { Y = HeadH + 22 + (i - from) * rh, W = iw, H = rh, Fill = q.Ours ? UsMark : White, FillA = q.Ours ? UsWash : q.Team.Name == n.Home.Team.Name || q.Team.Name == n.Away.Team.Name ? 0.09f : 0 }); float mid = rh / 2; if (i > from && !q.Ours) Hr(r, 12, 0, iw - 24);
            if (Zoned(q.Zone) is { } z) r.Add(new Bx { X = 0, Y = 1, W = 3, H = rh - 2, Fill = z }); T(r, 5, mid - 9.5f, 24, q.Place.ToString(Inv), 13, Soft, false, 1).Live = "p" + i; Crest(r, 36, mid, 16, q.Team); Club(r, 58, mid, names - 58 + (full && cols[0].Item2 < 20 ? 6 : -1), q.Team, Body, q.Ours ? White : Ink);
            static string N(double v) => double.IsNaN(v) ? "" : v.ToString("0", Inv); at = names; int k = 0; foreach (string v in full ? new[] { N(q.Played), N(q.Won), N(q.Drawn), N(q.Lost), N(q.Diff), N(q.Points) } : new[] { N(q.Played), N(q.Diff), N(q.Points) }) { bool pts = k == cols.Length - 1; T(r, at, mid - 9.5f, cols[k].Item2, v, 13, pts ? White : Soft, pts, 1).Live = $"t{i}-{k}"; at += cols[k++].Item2; }
        }
    }

    private static void Scores(Bx page, StageFacts f, float x, float y, float w, float h, string title = "Latest scores", IReadOnlyList<NowScore> list = null)
    {
        var n = f.Now; var t = Panel(page, "scores", x, y, w, h, title, f.League.Name); float iw = w - 2, ih = h - 2 - HeadH - 5; var l = (list ?? n.Scores).Where(s => s.Home.Is && s.Away.Is && (list != null || s.Home.Name != n.Home.Team.Name || s.Away.Name != n.Away.Team.Name)).ToList(); if (l.Count == 0) { Nothing(t, w, h, "No other matches"); return; }
        int fit = (int)(ih / 17); float rh = l.Count > ih / 19 ? Math.Max(17, ih / l.Count) : Math.Min(24, ih / l.Count), half = iw / 2, sw = 26; var b = t.Add(new Bx { Y = HeadH, W = iw, H = ih }); if (l.Count > fit) { b.Scrolls = true; b.Sig = "scores"; }
        for (int i = 0; i < l.Count; i++)
        {
            var q = l[i]; var r = b.Add(new Bx { Y = i * rh, W = iw, H = rh }); if (i > 0) Hr(r, 12, 0, iw - 24); float mid = rh / 2, nw = half - sw - 22 - 14;
            var hc = Club(r, 12, mid, nw, q.Home, 13, Ink, 1); hc.X -= 5; hc.W += 5; Crest(r, half - sw - 17, mid, 14, q.Home); T(r, half - sw, mid - 9.5f, 2 * sw, q.Shown, q.Waits && q.Time.Length > 5 ? 11 : 13, q.Waits ? Soft : White, false, 0).Live = "s" + i; Crest(r, half + sw + 3, mid, 14, q.Away); Club(r, half + sw + 22, mid, nw, q.Away, 13).W += 5;
        }
    }
}
