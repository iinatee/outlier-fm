using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;
using static Outlier.MatchGrid;

namespace Outlier;

// A side's pitch opened large, all four kinds on one frame (owner 24 Dec 2026 21:10, on 0.24.0: "These all need major work they should look much more professional.
// Players should be individually selectable on each."): the pitch upright, attack upwards, as large as the panel lets it be; every player beside it, to be chosen; one
// line of facts over it and one row of figures under it, both of whom is chosen. No Unity or FM types
internal static class MatchWide
{
    private const float Pad = 12, Head = MatchGrid.ClubH, Bar = 38, Low = 8, CapH = 20, ListGap = 14, ListW = 185; private const uint Turf = 0x15291F, Turf2 = 0x172D22, Faint = Olr.Mute;
    internal static readonly string[] Phases = { "Combined", "In Possession", "Out of Possession" };
    private static float R(float v) => MathF.Round(v);

    // Who is chosen, 0 the whole team: also where he isn't among those who played
    internal static int Who(StageFacts f, bool home) { int no = f.Grid.Pick[home ? 0 : 1]; var s = f.Now.Of(home); return no > 0 && (s.Men.Exists(m => m.No == no) || s.Rest.Exists(m => m.No == no && (m.Off > 0 || m.On > 0 || m.Came))) ? no : 0; }
    internal static Bx Build(StageFacts f, bool home, string on, float w, float h)
    {
        int who = Who(f, home), phase = f.Grid.Phase[home ? 0 : 1];
        var page = new Bx { W = w, H = h }; var s = f.Now.Of(home); IReadOnlyList<NowShot> shots = s.Log.All; string side = home ? "h:" : "a:"; var t = Panel(page, "opened", 0, 0, w, h); t.FillA = 1; t.Do = "shut:" + side;      // a press on nothing in particular closes it
        float iw = w - 2, ih = h - 2;
        // in five parts, so that a new figure in the list doesn't have the pitch made again (Parts)
        Bx Layer(string key) => t.Add(new Bx { Key = key, W = iw, H = ih, Flush = -1 }); var bar = Layer("bar"); var facts = Layer("facts"); var field = Layer("field"); var list = Layer("list"); var foot = Layer("foot");
        Tabs(bar, on, side, ih - Bar, iw); float end = ih - Bar;
        var went = s.Rest.Where(m => m.Off > 0 || m.On > 0 || m.Came).OrderBy(NowRule.Stands).ToList(); var all = s.Men.Concat(went).ToList(); var man = all.Find(m => m.No == who); uint ink = MatchNowPlan.Mark(f.Now, home);
        // figures under it: one row, or two where the panel is higher than the pitch can be
        const float cell = 50; float top = Head + 10, room = end - top - CapH - Low; float gh = room, gw = gh * 68 / 105, most = iw - 2 * Pad - ListGap - ListW; int rows = 0; if (gw > most) { gw = most; gh = gw * 105 / 68; rows = Math.Min(2, (int)((room - gh - 6) / cell)); }
        gw = R(gw); gh = R(on == "shots" ? Math.Min(gh, gw / 68 * Deep(shots.Count, gw / 68, gh)) : gh); float lx = Pad + gw + ListGap, lw = iw - Pad - lx, full = R(room - (rows > 0 ? rows * cell + 6 : 0));
        Facts(facts, f, home, s, all, man, on, side, iw, phase);
        var g = field.Add(new Bx { X = Pad, Y = top, W = gw, H = gh, Sig = "turf" + on, Fill = Turf, Round = 4 }); bool half = on == "shots"; g.Draw = p => { for (int i = 1; i < 12; i += 2) p.Rect(0, gh * i / 12, gw, gh / 12, Turf2, 1); Lines(p, gw, gh, half); };
        string cap = "";
        switch (on)
        {
            case "shape": Shape(g, s, man, gw, gh, ink); cap = man != null ? "Position in the formation and average position" : "Positions in the formation"; break;
            case "net": Net(g, s, all, man, gw, gh, ink, side); cap = "Average positions. Line width: number of passes"; break;
            case "shots": Shots(g, all, man, shots, gw, gh, ink, side); Every(foot, all, man, shots, Pad, top + gh + CapH + 8, gw, full - gh - CapH - 8, ink, side); cap = "Circle size: xG. Position: shot area, not the exact spot"; break;
            default: Heat(g, s.Heat, who, phase, gw, gh, f.Now.Minute); break;
        }
        if (on == "heat") Scale(field, Pad, top + gh + 4, gw, ink, man); else T(field, Pad, top + gh + 3, gw, cap, 12, Grey);
        List(list, f, s, went, man, on, side, lx, top, lw, rows > 0 ? full + CapH : end - top - Low, ink, all, rows == 0);
        if (rows > 0) Figures(foot, s, all, man, on, Pad, end - Low - rows * cell + 4, iw - 2 * Pad, cell, rows);
        return page;
    }

    // how much of the half the shots are drawn on, in metres: less of it where many shots have to be listed under it
    private static float Deep(int shots, float k, float room) => Math.Clamp((room - 30 - shots * 30) / k, 40, 52);

    // The four kinds, at the foot: there the small pitches lie that it is opened from, so the hand needn't go up to the top and back (owner 24 Dec 2026
    // 22:22, on 0.25.0: "Graph navigation should be at the bottom, where the graph is originally pulled up."). All four equally wide, so that none moves.
    // The way out is a press on any empty part (owner 26 Dec, on 0.36.0), or the one X beside them (on 0.37.0: "The X should go at the bottom along with the navigation
    // panels."; 0.36 had two, 0.37 the one at the top right).
    // The one the mouse is on lights up a little, the chosen one has a ground of its own (26 Dec, on 0.39.1: "I just want the navigation option highlighted slightly.")
    private static void Tabs(Bx t, string on, string side, float y, float iw)
    {
        const float shut = 46; float tw = MathF.Floor((iw - shut) / Views.Length); Hr(t, 0, y, iw);
        for (int i = 0; i < Views.Length; i++)
        {
            var (k, n) = Views[i]; bool lit = k == on; float w = Wide(n, 14) + 6; var b = t.Add(new Bx { X = i * tw, Y = y, W = tw, H = Bar, Do = "wide:" + side + k, Lit = !lit, Fill = lit ? Olr.White : null, FillA = lit ? 0.06f : 1 });
            if (lit) b.Add(new Bx { X = R((tw - w) / 2) - 8, W = w + 16, H = 2, Fill = 0x9CC3EE }); T(b, 0, 9.5f, tw, n, 14, lit ? White : Soft, lit, 0);
        }
        var c = t.Add(new Bx { Key = "shut", X = iw - shut, Y = y, W = shut, H = Bar, Do = "wide:" + side, Lit = true }); c.Add(new Bx { Y = 10, W = 1, H = Bar - 20, Fill = Olr.Rule });
        c.Add(new Bx { X = 18, Y = 14, W = 11, H = 11, Sig = "x", Draw = p => { p.Line(1, 1, 10, 10, White, 1, 1.7f); p.Line(1, 10, 10, 1, White, 1, 1.7f); } });
    }

    private static double Sum(IEnumerable<NowMan> l, int at) => l.Where(m => m.V[at] > 0).Sum(m => m.V[at]);
    private static string N(double v) => v > 0 ? v.ToString("0", Inv) : "0";
    private static string Share(double a, double of) => of > 0 ? (a * 100 / of).ToString("0", Inv) + "%" : "-";
    private static string X2(double v) => (v > 0 ? v : 0).ToString("0.00", Inv);

    private const float Apart = 13;            // between two phases
    private const float Tail = 30;             // of the club's field past the name
    // one line at the top: the club, or who of it is chosen, and what the graph says in figures
    private static void Facts(Bx t, StageFacts f, bool home, NowSide s, List<NowMan> all, NowMan man, string on, string side, float iw, int phase)
    {
        var l = man != null ? new List<NowMan> { man } : all; const float mid = MatchGrid.ClubMid; float x = MatchGrid.ClubX;      // badge, name and bar exactly where the team's own panel has them, which this one opens over (owner 1 Jan 2027, of 0.55.0: "Club name move when opening a graph.")
        float phases = on == "heat" ? Phases.Sum(p => Room(p, 13)) + 2 * Apart + 12 : 0;
        string fact = on switch
        {
            "shape" => man != null ? NowRule.Place(man.Pos) + (man.Role != "" ? ", " + man.Role : "") : s.Shape,
            "net" => $"{N(Sum(l, NowRule.Pass))} of {N(Sum(l, NowRule.PassOf))} passes, {Share(Sum(l, NowRule.Pass), Sum(l, NowRule.PassOf))}",
            "shots" => $"{N(Sum(l, NowRule.Shot))} shots, {N(Sum(l, NowRule.OnGoal))} on target, {X2(Sum(l, NowRule.Xg))} xG",
            _ => ""
        };
        if (man != null && (man.On > 0 || man.Off > 0) && on != "heat") fact += (fact != "" ? ", " : "") + (man.On > 0 ? $"on {man.On}'" : $"off {man.Off}'");
        // a long name gives way to the figures, never the other way round
        float end = iw - Pad;
        float room = end - x - phases - (fact != "" ? Wide(fact, 13.5f) + 18 : 0) - (man != null ? Tail : 0); var (who, z) = HomePlan.Name(man != null ? new Named { Name = man.P.Name, Brief = man.Says } : s.Team, man != null ? room : Math.Min(room, MatchGrid.ClubRoom(iw)), MatchGrid.ClubZ); 
        float said = Math.Min(room, HomePlan.Slim(who, z)); Block(t, f, home, 58, Head, MatchGrid.ClubBadge, MatchGrid.ClubMark(iw)); HomePlan.Big(t, x, mid - z * 0.7f, room, who, z); x += said + 24;
        if (fact != "") T(t, x, mid - 9.5f, end - x, fact, 13.5f, White);
        if (on != "heat") return; float r = end;
        for (int i = 2; i >= 0; i--) { float w = Room(Phases[i], 13); r -= w; var b = t.Add(new Bx { X = r, Y = mid - 13, W = w, H = 26, Do = i == phase ? "side" : "phase:" + side + i }); T(b, 0, 3.5f, w, Phases[i], 13, i == phase ? White : Ink, i == phase); if (i == phase) b.Add(new Bx { Y = 21, W = w, H = 2, Fill = White }); r -= Apart; }
    }

    // the lines of a pitch that stands upright, the goal they attack at the top; half: from there to a little short of the middle
    private static void Lines(IPen p, float w, float h, bool half)
    {
        const uint c = 0xC9D6D0; const float a = 0.42f, t = 1.2f; float k = w / 68, v = half ? k : h / 105, m = w / 2; var arc = new float[26]; float turn = MathF.Acos(5.5f / 9.15f);
        if (half) p.Path(new[] { 0.6f, h, 0.6f, 0.6f, w - 0.6f, 0.6f, w - 0.6f, h }, c, a, t); else { p.Path(new[] { 0.6f, 0.6f, w - 0.6f, 0.6f, w - 0.6f, h - 0.6f, 0.6f, h - 0.6f }, c, a, t, true); p.Line(0, h / 2, w, h / 2, c, a, t); p.Ring(m, h / 2, 9.15f * k, c, a, t); }
        for (int s = 0; s < (half ? 1 : 2); s++)
        {
            float Y(float d) => s == 0 ? d * v : h - d * v; foreach (var (b, d) in new[] { (20.16f, 16.5f), (9.16f, 5.5f) }) p.Path(new[] { m - b * k, Y(0), m - b * k, Y(d), m + b * k, Y(d), m + b * k, Y(0) }, c, a, t);
            var o = new float[26]; for (int i = 0; i < 13; i++) { float g = -turn + 2 * turn * i / 12; o[i * 2] = m + 9.15f * k * MathF.Sin(g); o[i * 2 + 1] = Y(11 + 9.15f * MathF.Cos(g)); } p.Path(o, c, a, t); p.Disc(m, Y(11), 1.6f, c, a);
        }
    }

    private const uint White_ = 0xFFFFFF;
    // a player on the pitch: his face, his name on a dark plate under it
    private static void Stand(Bx g, NowMan m, float x, float y, float d, uint rim, bool lit, bool dim, string act, float gw, bool mark = true)
    {
        float a = dim ? 0.35f : 1; var c = g.Add(new Bx { X = R(x - d / 2), Y = R(y - d / 2), W = d, H = d, Round = d / 2, Do = act });
        if (lit) g.Add(new Bx { X = R(x - d / 2) - 4, Y = R(y - d / 2) - 4, W = d + 8, H = d + 8, Round = d / 2 + 4, Edge = White_ });
        c.Fill = dim ? 0x1B2822u : Olr.Rule; c.Edge = dim ? 0x3D4C46u : rim; c.Add(new Bx { W = d - 2, H = d - 2, Face = m.P }); if (dim) c.Add(new Bx { X = -1, Y = -1, W = d, H = d, Round = d / 2, Fill = Turf, FillA = 0.62f });
        string n = m.Says; float z = 14; if (HomePlan.Slim(n, 12) > 96) n = MatchStage.Brief(n); while (z > 10 && HomePlan.Slim(n, z) > 98) z -= 0.5f; float nw = HomePlan.Slim(n, z) * 1.03f + 8, nx = Math.Clamp(x - nw / 2, 1, gw - nw - 1);
        var b = g.Add(new Bx { X = R(nx), Y = R(y + d / 2) - 1, W = nw, H = 17, Fill = Olr.Deep, FillA = dim ? 0.4f : 0.86f, Round = 4, Do = act }); b.Add(new Bx { Y = -1, W = nw, H = 19, Text = n, Size = z, Ink = dim ? 0x7C8A85u : White, Bold = true, Narrow = true, Align = 0 });
        if (!dim) Round(g, m, x, y, d, mark, act);
    }
    // What he did, round his face as football sites have it: goals at the lower right, assists at the lower left, a card or an injury at the left, the minute he came on or
    // went off over it, his rating at the upper right
    private static void Round(Bx g, NowMan m, float x, float y, float d, bool mark, string act)
    {
        float r = d / 2; void Put(Bx b, float cx, float cy) { b.X = R(cx - b.W / 2); b.Y = R(cy - b.H / 2); b.Do = act; g.Add(b); }
        const float i = 20; for (int k = Math.Min(m.Goals, 4) - 1; k >= 0; k--) Put(BallIcon(i), x + r - 1 + k * 18, y + r - 10); for (int k = Math.Min(m.Assists, 4) - 1; k >= 0; k--) Put(BootIcon(i), x - r - 1 - k * 21, y + r - 10);
        if (m.Red || m.Yellow) Put(new Bx { W = 10, H = 14, Fill = m.Red ? Olr.Card : Olr.Gold, Edge = Olr.Deep, Round = 2 }, x - r - 1, y - 5); if (m.Hurt) Put(Inj(m), x - r - (m.Red || m.Yellow ? 15 : 3), y - 5);
        if (m.On > 0 || m.Off > 0) { bool came = !(m.Off > 0); string at = (came ? m.On : m.Off) + "'"; float w = Wide(at, 12, true) + 1; float ax = Math.Max(x - r + 5, w + 6 + 10); Put(SwapIcon(came, 15), ax, y - r + 1); var t = new Bx { W = w + 6, H = 16, Fill = Olr.Deep, FillA = 0.8f, Round = 4 }; t.Add(new Bx { Y = -0.5f, W = w + 6, H = 17, Text = at, Size = 12, Ink = White, Bold = true, Align = 0 }); Put(t, ax - 11 - w / 2, y - r + 1); }
        if (mark && m.Rating > 0) { uint c = MarkInk(m.Rating); var b = new Bx { W = 31, H = 18, Fill = Olr.Deep, Edge = c, Round = 9 }; b.Add(new Bx { X = -1, Y = -0.5f, W = 31, H = 17, Text = Mark(m.Rating), Size = 12.5f, Ink = c, Bold = true, Align = 0 }); Put(b, x + r + 4, y - r + 3); }
    }

    private static readonly float[] Up = { 0.935f, 0.775f, 0.66f, 0.625f, 0.46f, 0.30f, 0.13f };
    // Where each stands: across from their left (0 to 1), along from their own goal (0 to 1). The small formation has them in the same places (MatchGrid.Portraits)
    internal static (float Across, float Along)[] Places(IReadOnlyList<NowMan> men)
    {
        var at = Spots.Place(men.Select(m => m.Pos).ToList()); return men.Select((m, i) => { var (row, wide) = Spots.Line(m.Pos); return (at[i].X, 1 - (Up[row] - (wide != 0 && row == 1 ? 0.06f : 0))); }).ToArray();
    }
    private static void Shape(Bx g, NowSide s, NowMan man, float gw, float gh, uint ink)
    {
        var men = s.Men.Where(m => Spots.Line(m.Pos).Row >= 0).ToList(); var at = Places(men); string side = men.Count > 0 && men[0].Home ? "h:" : "a:";
        var px = new float[men.Count]; var py = new float[men.Count]; for (int i = 0; i < men.Count; i++) { px[i] = Math.Clamp(at[i].Across * gw, 40, gw - 40); py[i] = (1 - at[i].Along) * gh; }
        int k = man == null ? -1 : men.IndexOf(man); var node = man == null ? null : s.Net?.Men.Find(q => q.No == man.No);
        for (int i = 0; i < men.Count; i++) if (i != k) Stand(g, men[i], px[i], py[i], 42, ink, false, man != null, $"pick:{side}{men[i].No}", gw);
        if (k < 0) return;
        if (node != null)
        {
            float tx = node.Y * gw, ty = (1 - node.X) * gh, dx = tx - px[k], dy = ty - py[k], far = MathF.Sqrt(dx * dx + dy * dy);
            if (far > 40) g.Add(new Bx { W = gw, H = gh, Sig = $"went{tx:0},{ty:0}", Draw = p => { float ux = dx / far, uy = dy / far; p.Line(px[k] + ux * 25, py[k] + uy * 25, tx - ux * 9, ty - uy * 9, ink, 1, 2.2f); p.Disc(tx, ty, 9, ink, 0.25f); p.Ring(tx, ty, 9, ink, 1, 2); p.Disc(tx, ty, 3.5f, ink, 1); } });
        }
        Stand(g, man, px[k], py[k], 42, ink, true, false, $"pick:{side}0", gw);
    }

    private static void Net(Bx g, NowSide s, List<NowMan> all, NowMan man, float gw, float gh, uint ink, string side)
    {
        var net = s.Net; if (net == null || net.Men.Count == 0) { Say(g, gw, gh, "No data yet"); return; } int n = net.Men.Count; const float d = 38; var who = net.Men.Select(q => all.Find(m => m.No == q.No)).ToArray();
        var px = net.Men.Select(q => Math.Clamp(q.Y * gw, 34, gw - 34)).ToArray(); var py = net.Men.Select(q => Math.Clamp((1 - q.X) * gh, 26, gh - 42)).ToArray(); MatchNowPlan.Apart(px, py, Enumerable.Repeat(33f, n).ToArray(), gw, gh); for (int i = 0; i < n; i++) { px[i] = Math.Clamp(px[i], 34, gw - 34); py[i] = Math.Clamp(py[i], 26, gh - 42); }
        int me = man == null ? -1 : Array.FindIndex(who, m => m == man); var links = net.Links.Where(l => l.A < n && l.B < n && who[l.A] != null && who[l.B] != null).OrderByDescending(l => l.Level).ToList(); int most = links.Count > 0 ? Math.Max(1, links.Max(l => l.Level)) : 1; float Much(LastMatchPlan.Link l) => (float)l.Level / most;
        var his = links.Where(l => l.A == me || l.B == me).ToList(); var shown = man != null ? his : links.Take(16).ToList(); var with = his.SelectMany(l => new[] { l.A, l.B }).ToHashSet();
        g.Add(new Bx { W = gw, H = gh, Sig = me + string.Join(";", shown.Select(l => $"{l.A}-{l.B}-{l.Level}")) + string.Join(",", px.Concat(py).Select(v => v.ToString("0", Inv))), Draw = p => { if (man != null) foreach (var l in links) p.Line(px[l.A], py[l.A], px[l.B], py[l.B], White_, 0.07f, 1.2f); foreach (var l in Enumerable.Reverse(shown)) p.Line(px[l.A], py[l.A], px[l.B], py[l.B], ink, 0.3f + 0.65f * Much(l), 1.2f + 5.5f * Much(l)); } });
        for (int i = 0; i < n; i++) if (who[i] != null && i != me) Stand(g, who[i], px[i], py[i], d, ink, false, man != null && !with.Contains(i), $"pick:{side}{who[i].No}", gw, false);
        if (me >= 0) Stand(g, man, px[me], py[me], d, ink, true, false, $"pick:{side}0", gw, false);
    }

    private static uint Dark(uint c) => ClubInk.Contrast(c, Olr.OnFill) >= 4.5 ? Olr.OnFill : White;
    // each shot in its area, the shots of an area side by side
    private static void Shots(Bx g, List<NowMan> all, NowMan man, IReadOnlyList<NowShot> shots, float gw, float gh, uint ink, string side)
    {
        float k = gw / 68; if (shots.Count == 0) Say(g, gw, gh, "No shots yet"); var placed = new List<(NowShot S, float X, float Y, float R)>();
        foreach (var a in shots.GroupBy(q => q.Cell))
        {
            var c = LastMatchPlan.Cells[a.Key]; var l = a.OrderByDescending(q => q.Xg).ToList(); int n = l.Count, cols = Math.Min(n, Math.Max(1, (int)(c.W * k / 38))), rows = (n + cols - 1) / cols;
            for (int i = 0; i < n; i++) { int row = i / cols, inRow = Math.Min(cols, n - row * cols); float r = 9.5f + 15 * MathF.Sqrt((float)Math.Min(0.8, l[i].Xg)); placed.Add((l[i], (c.X + c.W * (i % cols + 0.5f) / inRow) * k, Math.Max(r + 3, (c.Y + c.H * (row + 0.5f) / rows) * k), r)); }
        }
        g.Add(new Bx { W = gw, H = gh, Sig = "areas" + placed.Count, Draw = p => { foreach (int c in placed.Select(q => q.S.Cell).Distinct()) { var z = LastMatchPlan.Cells[c]; p.Rect(z.X * k + 1, z.Y * k + 1, z.W * k - 2, z.H * k - 2, White_, 0.045f); } } });
        foreach (var (q, x, y, r) in placed.OrderByDescending(v => v.R))
        {
            bool dim = man != null && q.No != man.No; float a = dim ? 0.22f : 1;
            var b = g.Add(new Bx { X = R(x - r), Y = R(y - r), W = R(2 * r), H = R(2 * r), Round = r, Do = $"pick:{side}{(man?.No == q.No ? 0 : q.No)}", Fill = q.Goal ? ink : 0x0F1C16u, FillA = q.Goal ? a : 0.9f, Edge = q.OnGoal || q.Goal ? ink : 0xA9B6B0u, EdgeA = a });
            if (q.OnGoal && !q.Goal) b.Add(new Bx { X = -1, Y = -1, W = R(2 * r), H = R(2 * r), Round = r, Fill = ink, FillA = 0.28f * a });
            float z = 12.5f; b.Add(new Bx { X = -6, Y = R(r) - 1 - 9, W = R(2 * r) + 10, H = 18, Text = q.No > 0 ? q.No.ToString(Inv) : "", Size = z, Ink = dim ? 0x6D7B75u : q.Goal ? Dark(ink) : White, Bold = true, Align = 0 });
        }
        // what the marks mean
        float at = 10, ly = gh - 24; foreach (var (name, kind) in new[] { ("Goal", 2), ("On target", 1), ("Off target or blocked", 0) })
        { var b = g.Add(new Bx { X = at, Y = ly + 3, W = 12, H = 12, Round = 6, Fill = kind == 2 ? ink : 0x0F1C16u, Edge = kind > 0 ? ink : 0xA9B6B0u }); if (kind == 1) b.Add(new Bx { X = -1, Y = -1, W = 12, H = 12, Round = 6, Fill = ink, FillA = 0.28f }); float w = Room(name, 12); T(g, at + 18, ly + 0.5f, w, name, 12, Soft); at += 18 + w + 16; }
    }
    private static readonly string[] Where = { "Wide left", "Box, left", "Box, left", "Six-yard box", "Box, centre", "Box, right", "Box, right", "Wide right", "Wide left", "Edge, left", "Edge, right", "Wide right", "Long range" };
    // every shot by the minute, his or theirs
    private static void Every(Bx t, List<NowMan> all, NowMan man, IReadOnlyList<NowShot> shots, float x, float y, float w, float h, uint ink, string side)
    {
        var l = shots.OrderBy(q => q.Minute).ToList(); float rh = Math.Clamp(h / Math.Max(1, l.Count), 23, 34); var b = t.Add(new Bx { X = x, Y = y, W = w, H = h, Scrolls = l.Count * rh > h, Sig = "every", Do = "side" });      // its scroll bar is no empty part
        for (int i = 0; i < l.Count; i++)
        {
            var q = l[i]; var m = all.Find(v => v.No == q.No); var r = b.Add(new Bx { Y = i * rh, W = w, H = rh, Do = $"pick:{side}{(man?.No == q.No ? 0 : q.No)}" }); if (i > 0) Hr(r, 0, 0, w); float mid = rh / 2; bool dim = man != null && q.No != man.No; uint one = dim ? Olr.Dim : Ink, two = dim ? Olr.EdgeStrong : Soft;
            T(r, 0, mid - 9, 26, q.Minute > 0 ? q.Minute + "'" : "-", 13, dim ? two : Grey, false, 1); r.Add(new Bx { X = 36, Y = mid - 5, W = 10, H = 10, Round = 6, Fill = q.Goal ? ink : 0x0F1C16u, FillA = dim ? 0.3f : 1, Edge = q.Goal || q.OnGoal ? ink : 0xA9B6B0u, EdgeA = dim ? 0.3f : 1 });
            Called(r, 54, mid, 112, m?.Says ?? "Not known", 13.5f, m == null ? two : one); T(r, 176, mid - 9, 94, Where[q.Cell], 13, two); T(r, w - 116, mid - 9, 72, q.Goal ? "Goal" : q.OnGoal ? "On target" : q.Unsure ? "Not known" : "", 13, dim ? two : q.Goal ? White : Soft, q.Goal && !dim); T(r, w - 40, mid - 9, 38, q.Mean ? "-" : X2(q.Xg), 13, one, false, 1);
        }
    }

    // What there is to draw of a man (0: the team) in a phase, attack to the right; null: nothing
    internal static float[] Lying(NowHeat h, int who, int phase)
    {
        var p = h.Phases[phase]; if (who == 0) return p.Lying; if (!p.Grids.TryGetValue(who, out var grid)) return null;
        var one = new TeamHeatPlan { Turn = h.Turned }; return one.Add(grid, Rows, Cols, false) ? one.Lying() : null;
    }
    private const int Rows = 65, Cols = 100;
    // The picture of it, 0.4 million dots: off the game's thread. From lying (attack to the right, their left at the top) to upright (attack upwards, their left at the
    // left); the lowest row comes first
    internal static WideMap Drawn(float[] lying, uint ink, int round, string key)
    {
        var m = new WideMap { Round = round, Ink = ink }; if (lying == null || lying.Length != Rows * Cols || TeamHeatPlan.Picture(lying, Rows, Cols, ink) is not { } rgba) return m; int lw = Cols * TeamHeatPlan.Fine, lh = Rows * TeamHeatPlan.Fine; var o = new byte[rgba.Length];
        var from = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, uint>(rgba); var to = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, uint>(o); for (int y = 0; y < lw; y++) for (int x = 0; x < lh; x++) to[y * lh + x] = from[(lh - 1 - x) * lw + y];
        m.Pic = new Dots { W = lh, H = lw, Rgba = o, Key = key }; m.Thirds = Thirds(lying); return m;
    }
    private static void Heat(Bx g, NowHeat heat, int who, int phase, float gw, float gh, int minute)
    {
        var m = heat.Big.GetValueOrDefault((who, phase)); if (m?.Pic != null) g.Add(new Bx { W = gw, H = gh, Pic = m.Pic });
        g.Add(new Bx { W = gw, H = gh, Sig = "over", Draw = p => { Lines(p, gw, gh, false); p.Line(0, gh / 3, gw, gh / 3, White_, 0.35f, 1, true); p.Line(0, gh * 2 / 3, gw, gh * 2 / 3, White_, 0.35f, 1, true); } });
        if (m?.Pic == null) { var h = heat.Phases[phase]; Say(g, gw, gh, m != null || h.None || heat.None || h.Round > 0 && Lying(heat, who, phase) == null ? "No heat map available" : minute < 2 ? "No data yet" : "Loading"); return; }
        var q = m.Thirds; for (int i = 0; i < 3; i++) { string n = q[2 - i] + "%", of = new[] { "final third", "middle third", "own third" }[i]; float a = Wide(n, 15, true) + 2, b = Room(of, 12); var c = g.Add(new Bx { X = 8, Y = R(gh * i / 3) + 8, W = a + b + 20, H = 24, Fill = Olr.Deep, FillA = 0.78f, Round = 4 }); T(c, 7, 1.5f, a, n, 15, White, true); T(c, 12 + a, 4, b, of, 12, Soft); }
    }
    private static void Say(Bx g, float gw, float gh, string what) { float w = Room(what, 14) + 24; var b = g.Add(new Bx { X = R((gw - w) / 2), Y = R(gh / 2) - 14, W = w, H = 28, Fill = Olr.Deep, FillA = 0.86f, Round = 4 }); T(b, 0, 4, w, what, 14, Soft, false, 0); }
    // A fault in it costs this view alone, never the page under it: null, and why, for the log
    internal static string Fault;
    internal static Bx Whole(StageFacts f, bool home, string on, float w, float h) { try { return Build(f, home, on, w, h); } catch (Exception e) { Fault = $"{on}: {e.GetType().Name} {e.Message} {e.StackTrace?.Split('\n')[0].Trim()}"; return null; } }
    // The parts of a page as tiles of their own, for a view that is lived on: only what has changed is made again
    // x, y: where it stands on the match page; laid out from that page's own corner, all in it is rounded as it is in the small panel
    internal static Bx Parts(Bx page, float x = 0, float y = 0) { var t = page.Kids[0]; var l = t.Kids; t.Kids = new(); t.X += x; t.Y += y; page.W += x; page.H += y; foreach (var k in l) { k.X += t.X; k.Y += t.Y; if (k.Flush != null) k.Flush = 0; else { k.X++; k.Y++; } page.Add(k); } return page; }
    internal static int[] Thirds(float[] map) { var t = new double[3]; for (int r = 0; r < 65; r++) for (int c = 0; c < 100; c++) t[Math.Min(2, c * 3 / 100)] += map[r * 100 + c]; double all = t.Sum(); if (all <= 0) return new int[3]; int x = (int)Math.Round(t[0] * 100 / all), z = (int)Math.Round(t[2] * 100 / all); return new[] { x, 100 - x - z, z }; }
    private static void Scale(Bx t, float x, float y, float w, uint ink, NowMan man)
    {
        T(t, x, y - 1, 190, man == null ? "Time spent, outfield players" : "Time spent in each area", 12, Grey); float at = x + w - Wide("more", 12); T(t, at - 3, y - 1, Wide("more", 12) + 4, "more", 12, Grey); at -= 6 + 5 * 18 - 2; for (int i = 1; i <= 5; i++) t.Add(new Bx { X = at + (i - 1) * 18, Y = y + 4, W = 16, H = 8, Fill = i == 5 ? TeamHeatPlan.Top(ink) : ink, FillA = TeamHeatPlan.Alphas[i] }); float l = Wide("less", 12); T(t, at - 6 - l, y - 1, l, "less", 12, Grey);
    }

    // Every player, with the figure the graph is about: whoever played, on the pitch and gone off, so the column adds up to the team's
    private static void List(Bx t, StageFacts f, NowSide s, List<NowMan> went, NowMan man, string on, string side, float x, float y, float w, float h, uint ink, List<NowMan> all, bool under)
    {
        int n = s.Men.Count + went.Count + 1; const float head = 22; float foot = under ? 5 * 21 + 14 + (man != null ? 32 : 0) : 0, rh = Math.Min(36, (h - head - foot - (went.Count > 0 ? 24 : 0)) / n), at = y; if (under && !(man != null)) rh = Math.Min(rh, (h - head - foot - 32 - (went.Count > 0 ? 24 : 0)) / n); string over = on switch { "shape" => "Rating", "net" => "Passes", "shots" => "Shots, xG", _ => "Distance, km" };
        T(t, x + 8, at - 2, 100, "Player", 12, Grey); T(t, x + w - 116, at - 2, 108, on == "net" && all.Exists(m => Wide($"{N(m.V[NowRule.Pass])}/{N(m.V[NowRule.PassOf])}", 13.5f) > 51) ? "Completed" : over, 12, Grey, false, 1); at += head;
        // the figures' room is what the longest of them takes; the names have the rest
        string Fig(NowMan m) => on switch { "shape" => Mark(m.Rating), "net" => $"{N(m.V[NowRule.Pass])}/{N(m.V[NowRule.PassOf])}", "shots" => N(m.V[NowRule.Shot]), _ => m.V[NowRule.Km].ToString("0.0", Inv).Replace("NaN", "-") };
        float vw = MathF.Ceiling(all.Select(m => Wide(Fig(m), 13.5f, on is "shape" or "shots")).DefaultIfEmpty(24).Max()) + 2; bool short_ = on == "net" && vw > 54; if (short_) vw = 30; float xw = on == "shots" ? 32 : 0; if (on == "shots") vw += xw + 6;
        void Row(NowMan m)
        {
            bool lit = m == man; var r = t.Add(new Bx { X = x, Y = at, W = w, H = rh, Do = $"pick:{side}{(lit || m == null ? 0 : m.No)}", Fill = lit ? Olr.Picked : null, Round = 4 }); if (lit) r.Add(new Bx { W = 3, H = rh, Fill = ink, Round = 1.5f }); if (!lit) Hr(r, 0, 0, w); float mid = rh / 2;
            if (m == null) { T(r, 10, mid - 9.5f, 130, "Whole team", 13.5f, lit ? White : Ink, lit); return; }
            Portrait(r, 10, mid, Math.Min(25, rh - 4), m.P); float nx = 40; if (m.P.Ref != null) { r.Add(new Bx { X = nx, Y = mid - 11, W = FaceIcon, H = 22, Icon = m.P }); nx += FaceIcon + 4; }
            string v = short_ ? N(m.V[NowRule.Pass]) : Fig(m); { string nm = m.Says; float nw = w - 8 - vw - nx - 3, z = 16; if (HomePlan.Slim(nm, 13) > nw) nm = MatchStage.Brief(nm); while (z > 9.5f && HomePlan.Slim(nm, z) * 1.03f > nw) z -= 0.5f; if (m.Off > 0) { float at = nx + HomePlan.Slim(nm, z) * 1.03f + 6; string mn = m.Off + "'"; float mw = Room(mn, 12); if (at + mw <= w - 8 - vw - 4) { T(r, at, mid - 8.5f, mw, mn, 12, Soft); at += mw + 4; } foreach (var b in Deeds(m, 16, w - 8 - vw - 4 - at)) { b.X += at; b.Y += R(mid - 8); r.Add(b); } } r.Add(new Bx { X = nx, Y = mid - z * 0.69f, W = nw, H = R(z * 1.38f), Text = nm, Size = z, Ink = lit ? White : Ink, Bold = true, Narrow = true }); }
            if (m.On > 0 || m.Off > 0) { bool came = m.On > 0; var q = r.Add(new Bx { X = 24, Y = mid + 2, W = 13, H = 13, Round = 6, Fill = came ? 0x1E7A4Eu : 0x9A3B34u, Edge = Back }); q.Add(new Bx { X = 1.5f, Y = 1.5f, W = 8, H = 8, Sig = "sub" + came, Draw = p => p.Path(came ? new[] { 1f, 5.5f, 4, 2, 7, 5.5f } : new[] { 1f, 2.5f, 4, 6, 7, 2.5f }, White, 1, 1.6f) }); }
            if (on == "shots") { bool any = m.V[NowRule.Shot] > 0; T(r, w - 8 - vw, mid - 9.5f, vw - xw - 6, v, 13.5f, any ? White : Nought, any, 1); T(r, w - 8 - xw, mid - 9.5f, xw, any ? X2(m.V[NowRule.Xg]) : "", 13, Soft, false, 1); }
            else T(r, w - 8 - vw, mid - 9.5f, vw, v, 13.5f, on == "shape" ? MarkInk(m.Rating) : White, on == "shape", 1);
        }
        Row(null); at += rh; foreach (var m in s.Men) { Row(m); at += rh; }
        if (went.Count > 0) { T(t, x + 8, at + 4, 120, "Substituted", 12, Grey); at += 24; foreach (var m in went) { Row(m); at += rh; } }
        if (!under) { if (man != null) Page(t, x + 8, y + h - 24, w - 16, man); return; } float fy = y + h - 5 * 21 - 32; Hr(t, x, fy - 8, w); var set = Told(all, man, on, s); for (int i = 0; i < 5; i++) { var (name, v) = set[i]; if (Wide(v, 13.5f, true) + Wide(name, 12.5f) > w - 24) v = v.Replace(" of ", "/"); float vw2 = Wide(v, 13.5f, true) + 1, nz = 12.5f; while (nz > 10 && Wide(name, nz) > w - 22 - vw2) nz -= 0.5f; T(t, x + 8, fy + i * 21, w - 16 - vw2, name, nz, Grey); T(t, x + w - 8 - vw2, fy - 1 + i * 21, vw2, v, 13.5f, White, true, 1); }
        if (man != null) Page(t, x + 8, y + h - 24, w - 16, man);
    }

    // a row of figures about whom is chosen, those that go with the graph
    private static (string, string)[] Told(List<NowMan> all, NowMan man, string on, NowSide s)
    {
        var l = man != null ? new List<NowMan> { man } : all; string Of(int a) => N(Sum(l, a)); string Pair(int a, int b) => $"{N(Sum(l, a))} of {N(Sum(l, b))}";
        var km = ("Distance", (man != null ? Sum(l, NowRule.Km) : s.Figure(Array.FindIndex(NowRule.Stats, q => q.Path == "DistanceRan")) is > 0 and var all_ ? all_ : 0).ToString("0.0", Inv) + " km"); var tack = ("Tackles won", Pair(NowRule.Tackle, NowRule.TackleOf)); var air = ("Headers won", Pair(NowRule.Air, NowRule.AirOf));
        return on switch
        {
            "shape" => new[] { ("Rating", man != null ? Mark(man.Rating) : Mark(all.Where(m => m.Rating > 0).Select(m => m.Rating).DefaultIfEmpty().Average())), ("Passes", Pair(NowRule.Pass, NowRule.PassOf)), tack, air, km, ("Shots", Of(NowRule.Shot)), ("Interceptions", Of(NowRule.Cut)), ("Dribbles", Of(NowRule.Past)), ("Pressures", Of(NowRule.Press)), ("Possession lost", Of(NowRule.Lost)) },
            "net" => new[] { ("Completed", Share(Sum(l, NowRule.Pass), Sum(l, NowRule.PassOf))), ("Key passes", Of(NowRule.Key)), ("Progressive", Of(NowRule.Forward)), ("Crosses", Pair(NowRule.Cross, NowRule.CrossOf)), ("Long passes", Pair(NowRule.Long, NowRule.LongOf)), ("Possession lost", Of(NowRule.Lost)), ("Possession won", Of(NowRule.Won)), ("Expected assists", X2(Sum(l, NowRule.Xa))), ("Dribbles", Of(NowRule.Past)), km },
            "shots" => new[] { ("Goals", N(l.Sum(m => m.Goals))), ("On target", Pair(NowRule.OnGoal, NowRule.Shot)), ("Expected goals", X2(Sum(l, NowRule.Xg))), ("xG per shot", Sum(l, NowRule.Shot) > 0 ? X2(Sum(l, NowRule.Xg) / Sum(l, NowRule.Shot)) : "-"), ("Key passes", Of(NowRule.Key)), ("Dribbles", Of(NowRule.Past)), ("Headers won", Pair(NowRule.Air, NowRule.AirOf)), ("Expected assists", X2(Sum(l, NowRule.Xa))), ("Crosses", Pair(NowRule.Cross, NowRule.CrossOf)), ("Assists", N(l.Sum(m => m.Assists))) },
            _ => new[] { km, ("Sprints", Of(NowRule.Sprint)), ("Pressures", Of(NowRule.Press)), ("Possession won", Of(NowRule.Won)), ("Possession lost", Of(NowRule.Lost)), tack, air, ("Interceptions", Of(NowRule.Cut)), ("Clearances", Of(NowRule.Clear)), ("Dribbles", Of(NowRule.Past)) }
        };
    }
    private static void Page(Bx t, float x, float y, float w, NowMan man) { var b = t.Add(new Bx { X = x, Y = y, W = w, H = 25, Do = "man:" + man.Id, Edge = Olr.EdgeStrong, Round = 4 }); T(b, 0, 2.5f, w - 2, "Open player page", 13, Ink, false, 0); }
    private static void Figures(Bx t, NowSide s, List<NowMan> all, NowMan man, string on, float x, float y, float w, float cell, int rows)
    {
        var set = Told(all, man, on, s); float cw = w / 5; Hr(t, x, y - 6, w);
        for (int i = 0; i < Math.Min(set.Length, rows * 5); i++) { var (name, v) = set[i]; float cx = x + i % 5 * cw, cy = y + i / 5 * cell; T(t, cx, cy, cw - 6, v, 17, White, true); float z = 12; while (z > 10.5f && Wide(name, z) > cw - 8) z -= 0.5f; T(t, cx, cy + 23, cw - 4, name, z, Grey); }
    }
}
