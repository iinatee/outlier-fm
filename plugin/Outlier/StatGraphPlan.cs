using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

// A statistic of Key Findings' squad by area opened large (the owner, 2 Jan 2027: "Can clicking each graph bring you to the relevant larger graph, in a click-through format like when team/player
// analytics are enlarged."). It is the graph Team and Player Analytics open to, in the same places (Expand.cs): Back, Previous and Next at the top left, what is said of our players, every player
// of the league's same part of the team as a dot over two figures that belong together, and all of them in order. The figures are those of the row that was pressed (per 90, all competitions,
// 300+ minutes), and never FM's own of the Data Hub, which are of league games alone. No Unity or FM types (StatGraphTests, tools/club-preview).
internal sealed class GraphDot { public Named P = new(); public string Club = ""; public float[] Row; public bool Ours, Him; public float X, Y; public int RankX, RankY; public Func<object> Ref; }

internal sealed class GraphFacts
{
    public AreaFacts Of; public AreaMan Man; public List<GraphDot> Dots = new(); public string League = ""; public bool ByX; public int At;
    public List<StatGraphPlan.Pair> Steps = new(); public int Turn;      // Turn: the list goes to its top with another graph or order
}

internal static class StatGraphPlan
{
    // Two figures of an area on one graph: Y upward, X to the right. By their place in ScoreRule.Figs
    internal readonly record struct Pair(ScoreRule.Area In, int Y, int X) { public bool Has(int i) => Y == i || X == i; }

    private static readonly (ScoreRule.Area In, string Y, string X)[] Together =
    {
        (ScoreRule.Area.Finishing, "G", "npxG"), (ScoreRule.Area.Finishing, "SoT%", "Sh"), (ScoreRule.Area.Finishing, "G-xG", "xG/Sh"), (ScoreRule.Area.Creating, "Ast", "xA"), (ScoreRule.Area.Creating, "CC", "OKP"),
        (ScoreRule.Area.Crossing, "Cr%", "Cr"), (ScoreRule.Area.Passing, "Prog", "Pas"), (ScoreRule.Area.Passing, "Pas%", "Pas"), (ScoreRule.Area.Ball, "Lost", "Drb"), (ScoreRule.Area.Ball, "FW", "Drb"),
        (ScoreRule.Area.Running, "Press%", "Press"), (ScoreRule.Area.Running, "Spr", "Dist"), (ScoreRule.Area.Winning, "Tck%", "Tck"), (ScoreRule.Area.Winning, "Int", "PossW"), (ScoreRule.Area.Winning, "KTck", "Tck"),
        (ScoreRule.Area.Box, "Blk", "Clr"), (ScoreRule.Area.Air, "Hdr%", "Hdr"), (ScoreRule.Area.Air, "KHdr", "Hdr"), (ScoreRule.Area.Discipline, "Mis", "Fls"), (ScoreRule.Area.Discipline, "Cards", "Fls"),
        (ScoreRule.Area.Stopping, "Sv+", "xGP"), (ScoreRule.Area.Stopping, "Sv%", "xGP"), (ScoreRule.Area.WithBall, "Prog", "Pas"), (ScoreRule.Area.WithBall, "Pas%", "Pas"), (ScoreRule.Area.Out, "CS", "Con"),
        (ScoreRule.Area.Line, "Int", "PossW"), (ScoreRule.Area.Line, "Clr", "PossW"),
    };
    private static int Fig(ScoreRule.Area a, string key) => Array.FindIndex(ScoreRule.Figs, q => q.In == a && q.Key == key);

    // Every graph behind a player's own figures, in the order those stand in. A figure whose usual companion has no numbers stands with another one of its area, else with the first there is
    internal static List<Pair> Steps(AreaMan m)
    {
        var l = new List<Pair>(); if (m?.Areas == null || m.Ranks == null) return l; var p = m.Ranks; var shown = m.Areas.Where(a => a.Score >= 0).SelectMany(a => Enumerable.Range(0, p.Length).Where(i => ScoreRule.Figs[i].In == a.Area && p[i] >= 0)).ToList();
        foreach (var (a, _, at) in m.Areas)
        {
            if (at < 0) continue; var here = Enumerable.Range(0, p.Length).Where(i => ScoreRule.Figs[i].In == a && p[i] >= 0).ToList(); var got = new List<Pair>();
            foreach (var q in Together) if (q.In == a && Fig(a, q.Y) is var y && Fig(a, q.X) is var x && here.Contains(y) && here.Contains(x)) got.Add(new(a, y, x));
            foreach (int i in here) if (!got.Exists(g => g.Has(i))) { int with = here.Concat(shown).FirstOrDefault(k => k != i, -1); if (with >= 0) got.Add(new(a, i, with)); }
            l.AddRange(got.OrderBy(g => Math.Min(here.IndexOf(g.Y) is var u && u >= 0 ? u : 99, here.IndexOf(g.X) is var v && v >= 0 ? v : 99)));
        }
        return l;
    }
    // The graph a row's press opens. Less than nothing: none
    internal static int For(List<Pair> steps, int fig) { int i = steps.FindIndex(p => p.Y == fig); return i >= 0 ? i : steps.FindIndex(p => p.Has(fig)); }

    private static (string Name, char How) Said(int fig) => SquadAreaPlan.Figure.TryGetValue(ScoreRule.Figs[fig].Key, out var z) ? z : (ScoreRule.Figs[fig].Key, 'g');
    private static float Val(int fig, float[] row) => (float)LastMatchMenPlan.Km(ScoreRule.Figs[fig].Key, ScoreRule.Figs[fig].Of(row));
    private static string Num(int fig, double v) => SquadAreaPlan.Said(v, Said(fig).How);
    private static bool Is(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
    internal static string Title(Pair p) => $"{Said(p.Y).Name} and {Lower(Said(p.X).Name)}";
    private static string Lower(string s) => char.ToLowerInvariant(s[0]) + s[1..];

    // The dots of the graph that is up: whoever has both figures, and where they stand in each
    internal static List<GraphDot> Dots(GraphFacts f)
    {
        var p = f.Steps[f.At]; var l = new List<GraphDot>(); foreach (var d in f.Dots) { d.X = Val(p.X, d.Row); d.Y = Val(p.Y, d.Row); if (Is(d.X) && Is(d.Y)) l.Add(d); }
        bool lx = ScoreRule.Figs[p.X].Low, ly = ScoreRule.Figs[p.Y].Low; Rank(l, d => d.X, lx, (d, n) => d.RankX = n); Rank(l, d => d.Y, ly, (d, n) => d.RankY = n); return l;
    }
    private static void Rank(List<GraphDot> l, Func<GraphDot, float> of, bool low, Action<GraphDot, int> put)
    {
        int n = 0, at = 0; float was = float.NaN; foreach (var d in low ? l.OrderBy(of) : l.OrderByDescending(of)) { n++; float v = of(d); if (v != was) { at = n; was = v; } put(d, at); }
    }

    // ---- the page -----------------------------------------------------------------------------------------------------------------------------------------------------

    internal const float BarH = 44; private const float Gap = 28, RowH = 30, Foot = 12;

    internal static Bx Page(GraphFacts f, float w, float h)
    {
        var page = new Bx { W = w, H = h }; if (f.Steps.Count == 0) return page; f.At = Math.Clamp(f.At, 0, f.Steps.Count - 1); var p = f.Steps[f.At]; var dots = Dots(f);
        float lw = Math.Clamp((float)Math.Floor(w * 0.235f), 350, 470), rw = Math.Clamp((float)Math.Floor(w * 0.225f), 340, 450), y = BarH + 12, ph = h - y - Foot;
        page.Add(Bar(f, p, w)); page.Add(Left(f, p, dots, 0, y, lw, ph)); page.Add(Rule("rule1", lw + Gap / 2, y, ph)); page.Add(Plot(f, p, dots, lw + Gap, y, w - lw - rw - 2 * Gap, ph));
        page.Add(Rule("rule2", w - rw - Gap / 2, y, ph)); page.Add(List(f, p, dots, w - rw, y, rw, ph)); return page;
    }
    private static Bx Rule(string key, float x, float y, float h) => new() { Key = key, X = x, Y = y, W = 1, H = h, Fill = Olr.Rule };

    private static Bx Bar(GraphFacts f, Pair p, float w)
    {
        var t = new Bx { Key = "bar", W = w, H = BarH }; float x = 0;
        void Go(string s, string act, bool can, float gap)
        {
            float bw = Wide(s, 13) + 28; var b = t.Add(new Bx { X = x, Y = 7, W = bw, H = 30, Fill = can ? Olr.Bar : Olr.Well, Edge = can ? Olr.EdgeStrong : Olr.Rule, Round = 5, Do = can ? act : null, Lit = can }); T(b, 0, 5.5f, bw - 2, s, 13, can ? Txt : Olr.ActionEdge, false, 0); x += bw + gap;
        }
        Go("\u2190  Squad by area", "graph:back", true, 10); Go("\u2039  Previous", "graph:-1", f.At > 0, 6); Go("Next  \u203a", "graph:1", f.At < f.Steps.Count - 1, 22);
        t.Add(new Bx { X = x, Y = 15, W = 3, H = 14, Fill = Head }); string title = Title(p), of = $"{f.At + 1} of {f.Steps.Count}"; float tw = Wide(title, 16, true) + 6; T(t, x + 13, 10.5f, tw, title, 16, Head, true); T(t, x + 13 + tw + 8, 12.5f, 80, of, 13, Mute);
        float used = x + 13 + tw + 90; string where = $"{SquadAreaPlan.Called(p.In)}, {f.League}".TrimEnd(',', ' '); if (Wide(where, 13) + 8 < w - used) T(t, used, 12.5f, w - used, where, 13, Mute, false, 1); return t;
    }
    private static float Headed(Bx t, float w, string s) { T(t, 0, 0, w, s, 14, Head, true); Hair(t, 0, 27, w, 0.14f); return 28; }

    // What the two figures of the player are, then everybody of ours in the same part of the team
    private static Bx Left(GraphFacts f, Pair p, List<GraphDot> dots, float x, float y, float w, float h)
    {
        var t = new Bx { Key = "said", X = x, Y = y, W = w, H = h }; var him = dots.Find(d => d.Him); var m = f.Man; int n = dots.Count; string part = Guards.Group(m.Part), one = Guards.Group(m.Part, 1); float cy = 0;
        t.Add(new Bx { Y = 0, W = 44, H = 44, Face = m.P }); Player(t, 56, 12, w - 56, m.P, 0, 17, true, White); T(t, 56, 25, w - 56, (m.Place == "" ? "" : m.Place + ", ") + $"{m.Mins:0} minutes", 13, Soft); cy = 58;
        float a = w - 196, b = w - 128, c = w - 62; T(t, a, cy, 60, "Per 90", 11, Mute, false, 1); T(t, b, cy, 58, "Median", 11, Mute, false, 1); T(t, c, cy, 62, "Rank", 11, Mute, false, 1); cy += 20;
        foreach (int i in new[] { p.Y, p.X })
        {
            var mid = Guards.Middle(dots.Select(d => i == p.Y ? d.Y : d.X)); int rank = him == null ? 0 : i == p.Y ? him.RankY : him.RankX; float v = Val(i, m.Row); uint ink = rank == 0 ? Txt : Ink(rank, n); Hair(t, 0, cy, w);
            string nm = Said(i).Name; T(t, 0, cy + 6, a, Wide(nm, 13) <= a ? nm : Short(i), 13, Txt); T(t, a, cy + 5, 60, Num(i, v), 14, ink, true, 1); T(t, b, cy + 6, 58, mid is { } md ? Num(i, md.Mid) : "-", 13, Mute, false, 1); T(t, c, cy + 6, 62, rank == 0 ? "-" : $"{rank} of {n}", 13, ink, false, 1); cy += 30;
        }
        cy += 18; var ours = dots.Where(d => d.Ours).OrderBy(d => f.ByX ? d.RankX : d.RankY).ToList(); float yw = Math.Max(62, Wide(Short(p.Y), 11) + 4), xw = Math.Max(62, Wide(Short(p.X), 11) + 4), nw = w - yw - xw - 8;
        const float note = 58, step = 26; int room = (int)((h - cy - 50 - note - 8 - Math.Min(f.Steps.Count, 5) * step - 44) / 28);
        if (ours.Count > 0 && room > 0)
        {
            T(t, 0, cy, nw, ours.Count == 1 ? "Our " + one : $"Our {part}", 14, Head, true); T(t, nw, cy + 4, yw, Short(p.Y), 11, f.ByX ? Mute : Soft, false, 1); T(t, w - xw, cy + 4, xw, Short(p.X), 11, f.ByX ? Soft : Mute, false, 1); cy += 26;
            foreach (var d in ours.Take(room)) { var r = t.Add(new Bx { Y = cy, W = w, H = 28, Fill = d.Him ? UsMark : null, FillA = UsWash }); Hair(r, 0, 0, w); Player(r, 2, 14, nw - 6, d.P, 20, 13, d.Him); T(r, nw, 4.5f, yw, Num(p.Y, d.Y), 13, Ink(d.RankY, n), !f.ByX, 1); T(r, w - xw, 4.5f, xw, Num(p.X, d.X), 13, Ink(d.RankX, n), f.ByX, 1); cy += 28; }
        }
        // every graph there is of this player, in the same order as Previous and Next go; the rest of the height is theirs
        cy += 18; int rows = (int)((h - note - 12 - cy - 28) / step);
        if (rows > 1)
        {
            T(t, 0, cy, w, "Graphs", 14, Head, true); cy += 27; Hair(t, 0, cy, w, 0.14f); cy += 1; bool all = rows >= f.Steps.Count; float gw = all ? w : w - Slim; int from = Math.Clamp(f.At - rows / 2, 0, Math.Max(0, f.Steps.Count - rows));
            t.Add(new Bx { Y = cy, W = w, H = Math.Min(rows, f.Steps.Count) * step, Scrolls = !all, Whole = !all, Sig = "graphs", Rows = f.Steps.Count, RowH = step, Holds = (ulong)f.At + 1, Turn = f.Turn, To = from * step, Row = all ? null : i => Step(f, i, gw, i * step, step), Kids = all ? Enumerable.Range(0, f.Steps.Count).Select(i => Step(f, i, gw, i * step, step)).ToList() : null });
        }
        string less = string.Join(" and ", new[] { p.Y, p.X }.Where(i => ScoreRule.Figs[i].Low).Select(i => Lower(Said(i).Name)));
        string said = $"Each dot is one of the league's {part} with {f.Of.Least}+ minutes, all competitions. Better is further up and to the right" + (less == "" ? "." : $": of {less}, less is better.");
        t.Add(new Bx { Y = h - note, W = w, H = note, Text = said, Size = 12, Ink = Mute, Wrap = true }); return t;
    }
    private static Bx Step(GraphFacts f, int i, float w, float y, float h)
    {
        bool on = i == f.At; var r = new Bx { Y = y, W = w, H = h, Do = on ? null : "graph:go:" + i, Lit = !on, Round = 4, Fill = on ? Olr.Bar : null }; string s = Title(f.Steps[i]), area = SquadAreaPlan.Called(f.Steps[i].In); float aw = Wide(area, 12) + 4; bool fit = f.Steps.All(q => Wide(Title(q), 13, true) + Wide(SquadAreaPlan.Called(q.In), 12) + 20 < w);
        T(r, 6, 3.5f, w - 12, s, 13, on ? White : Soft, on); if (fit) T(r, w - aw - 6, 4.5f, aw, area, 12, Mute, false, 1); return r;
    }
    private static uint Ink(int rank, int n) => Scale.Band(n <= 1 ? 1f : 1f - (rank - 1f) / (n - 1f));
    private static string Short(int fig) => Said(fig).Name switch
    {
        "Expected goals, no penalties" => "xG, no pens", "Expected goals a shot" => "xG a shot", "Goals over expected" => "Goals over xG", "Expected assists" => "xA", "Key passes, open play" => "Key passes", "Cards, a red as three" => "Cards", "Mistakes for goals" => "Mistakes", "Progressive passes" => "Progressive",
        "Passes completed" => "Completed", "Pass completion" => "Completion", "Crosses completed" => "Crosses", "Cross completion" => "Completion", "Pressing success" => "Success", "Tackle success" => "Success", "Header success" => "Success", "Saves over expected" => "Over expected", var s => s,
    };

    // ---- the graph ----------------------------------------------------------------------------------------------------------------------------------------------------

    internal static (float Lo, float Hi, float Step) Axis(float lo, float hi, bool share)
    {
        if (!(hi - lo > 1e-6f)) { lo -= 0.5f; hi += 0.5f; } float pad = (hi - lo) * 0.06f, was = lo; lo -= pad; hi += pad; if (was >= 0 && lo < 0) lo = 0; if (share && hi > 1 && hi < 1.2f) hi = 1;
        float raw = (hi - lo) / 6, mag = MathF.Pow(10, MathF.Floor(MathF.Log10(raw))), k = raw / mag, step = (k < 1.5f ? 1 : k < 2.25f ? 2 : k < 3.5f ? 2.5f : k < 7.5f ? 5 : 10) * mag; return (MathF.Floor(lo / step + 1e-3f) * step, MathF.Ceiling(hi / step - 1e-3f) * step, step);
    }
    private static string Mark(float v, float step, char how) => how == 'p' ? (v * 100).ToString("0", Inv) + "%" : (Math.Abs(v) < step / 100 ? 0 : v).ToString(step >= 0.999f ? "0" : step >= 0.0999f && Math.Abs(step * 10 - MathF.Round(step * 10)) < 0.01f ? "0.0" : "0.00", Inv) + (how == '%' ? "%" : "");

    private static Bx Plot(GraphFacts f, Pair p, List<GraphDot> dots, float x0, float y0, float w, float h)
    {
        var t = new Bx { Key = "plot", X = x0, Y = y0, W = w, H = h }; var (yn, yh) = Said(p.Y); var (xn, xh) = Said(p.X); T(t, 0, 0, w, yn, 14, Head, true); float kx = w; uint ink = f.Of.Ink; string ours = "Our " + Guards.Group(f.Man.Part);
        // the key, from the right
        void Key(string s, string sig, Action<IPen> draw) { float kw = Wide(s, 12) + 4; kx -= kw; T(t, kx, 1, kw, s, 12, Mute); kx -= 20; t.Add(new Bx { X = kx, Y = 2, W = 16, H = 16, Sig = sig, Draw = draw }); kx -= 14; }
        Key("25% and 75%", "k25", q => { for (int i = 0; i < 4; i++) q.Rect(7, 1 + i * 4, 1.5f, 1.5f, Olr.Dim, 1); }); Key("Median", "k50", q => { for (int i = 0; i < 4; i++) q.Rect(7, 1 + i * 4, 2, 2, Olr.Second, 1); });
        Key("The league", "kall", q => q.Disc(8, 8, 4, Olr.Mute, 1)); Key(ours, "kus" + ink.ToString("X"), q => q.Disc(8, 8, 5, ink, 1));
        const float left = 54, top = 30, foot = 50; float pw = w - left - 12, ph = h - top - foot; if (dots.Count == 0 || pw < 100 || ph < 80) return t; static char Of(char how, IEnumerable<float> v) => how == 'p' && v.Max() > 1.001f ? '%' : how;
        yh = Of(yh, dots.Select(d => d.Y)); xh = Of(xh, dots.Select(d => d.X)); bool lx = ScoreRule.Figs[p.X].Low, ly = ScoreRule.Figs[p.Y].Low;
        var (xa, xb, xs) = Axis(dots.Min(d => d.X), dots.Max(d => d.X), xh == 'p'); var (ya, yb, ys) = Axis(dots.Min(d => d.Y), dots.Max(d => d.Y), yh == 'p'); var mx = Guards.Middle(dots.Select(d => d.X)); var my = Guards.Middle(dots.Select(d => d.Y));
        // the better end is always right and up
        float X(double v) { float k = (float)((v - xa) / (xb - xa)); return left + pw * (lx ? 1 - k : k); } float Y(double v) { float k = (float)((v - ya) / (yb - ya)); return top + ph * (ly ? k : 1 - k); }
        var at = dots.Select(d => (D: d, X: X(d.X), Y: Y(d.Y))).OrderBy(q => q.D.Him ? 2 : q.D.Ours ? 1 : 0).ToArray(); var gx = Marks(xa, xb, xs); var gy = Marks(ya, yb, ys);
        t.Add(new Bx { W = w, H = h, Sig = $"{p.Y}/{p.X}/{dots.Count}/{f.Man.Id}/{ink:X}/{dots.Sum(d => d.X + d.Y):0.000}", Draw = q =>
        {
            q.Rect(left, top, pw, ph, Olr.Well, 1); foreach (float v in gx) q.Rect(X(v), top, 1, ph, Line, 0.06f); foreach (float v in gy) q.Rect(left, Y(v), pw, 1, Line, 0.06f);
            void Up(double v, uint c, float z) { float u = X(v) - z / 2; for (float d = top + 2; d < top + ph - 2; d += 5) q.Rect(u, d, z, z, c, 1); } void Across(double v, uint c, float z) { float u = Y(v) - z / 2; for (float d = left + 2; d < left + pw - 2; d += 5) q.Rect(d, u, z, z, c, 1); }
            if (mx is { } a) { Up(a.Low, Olr.Dim, 1.5f); Up(a.High, Olr.Dim, 1.5f); Up(a.Mid, Olr.Second, 2); } if (my is { } b) { Across(b.Low, Olr.Dim, 1.5f); Across(b.High, Olr.Dim, 1.5f); Across(b.Mid, Olr.Second, 2); }
            foreach (var (d, dx, dy) in at) { float r = d.Him ? 9 : d.Ours ? 7 : 5; q.Disc(dx, dy, r + 1.5f, Olr.Deep, 1); q.Disc(dx, dy, r, d.Ours ? ink : Olr.Mute, 1); if (d.Him) q.Ring(dx, dy, r + 3, White, 1, 2); }
        } });
        foreach (float v in gx) T(t, X(v) - 30, top + ph + 5, 60, Mark(v, xs, xh), 12, Mute, false, 0); foreach (float v in gy) T(t, 0, Y(v) - 8.4f, left - 8, Mark(v, ys, yh), 12, Mute, false, 1); T(t, left, h - 24, pw, xn, 14, Head, true, 1);
        foreach (var (d, bx, name, size) in Names(at.Select(q => (q.D, q.X, q.Y)).ToList(), left, top, pw, ph)) { var l = T(t, bx.X, bx.Y, bx.W, name, size, d.Him ? White : d.Ours ? Txt : Soft, d.Ours); if (d.Ours) { l.H = bx.H; l.Plate = bx.Over; } }
        t.Add(new Bx { X = 0, Y = 0, W = w, H = h, Spots = at.Reverse().Select(q => new TipSpot { X = q.X, Y = q.Y, Title = q.D.P.Is ? q.D.P.Name : "Player", Rows = Tip(f, p, q.D, dots.Count, mx, my) }).ToList() }); return t;
    }
    private static float[] Marks(float a, float b, float step) { var l = new List<float>(); for (int i = 0; i < 40 && a + i * step <= b + step * 0.01f; i++) l.Add(a + i * step); return l.ToArray(); }
    private static List<(string, string)> Tip(GraphFacts f, Pair p, GraphDot d, int n, Guards.Mids? mx, Guards.Mids? my)
    {
        var l = new List<(string, string)>(); if (d.Club != "") l.Add(("Club", d.Club)); l.Add((Said(p.Y).Name, $"{Num(p.Y, d.Y)}, {d.RankY} of {n}")); l.Add((Said(p.X).Name, $"{Num(p.X, d.X)}, {d.RankX} of {n}"));
        if (my is { } y && mx is { } x) { l.Add(("Median", $"{Num(p.Y, y.Mid)} and {Num(p.X, x.Mid)}")); l.Add(("Mean", $"{Num(p.Y, y.Mean)} and {Num(p.X, x.Mean)}")); } return l;
    }

    internal readonly record struct Place(float X, float Y, float W, float H, bool Over);
    // Ours are always named, placed together so that none covers another where there is a way round it; somebody else only beside their dot and where nothing is covered
    internal static List<(GraphDot D, Place At, string Name, float Size)> Names(List<(GraphDot D, float X, float Y)> at, float left, float top, float w, float h)
    {
        var got = new List<(GraphDot, Place, string, float)>(); bool In(Place q) => q.X >= left + 2 && q.X + q.W <= left + w - 2 && q.Y >= top + 2 && q.Y + q.H <= top + h - 2; static bool Meet(Place a, float x, float y, float aw, float ah) => a.X < x + aw && x < a.X + a.W && a.Y < y + ah && y < a.Y + a.H;
        float Cost(GraphDot d, Place q) { float c = 0; foreach (var (o, x, y) in at) if (o != d) { float r = o.Him ? 13 : o.Ours ? 9 : 6; if (Meet(q, x - r, y - r, 2 * r, 2 * r)) c += o.Ours ? 200 : 6; } return c; }
        List<Place> Round(GraphDot d, float x, float y, string s, float size)
        {
            float g = d.Him ? 16 : d.Ours ? 12 : 9, bw = Wide(s, size, d.Ours) + 4, bh = (float)Math.Ceiling(size * 1.4f); var l = new List<Place> { new(x + g, y - bh / 2, bw, bh, false), new(x - g - bw, y - bh / 2, bw, bh, false) };
            if (d.Ours) { l.Add(new(x - bw / 2, y - g - bh + 2, bw, bh, false)); l.Add(new(x - bw / 2, y + g - 2, bw, bh, false)); l.Add(new(x + g - 3, y - g - bh + 6, bw, bh, false)); l.Add(new(x + g - 3, y + g - 6, bw, bh, false)); l.Add(new(x - g + 3 - bw, y - g - bh + 6, bw, bh, false)); l.Add(new(x - g + 3 - bw, y + g - 6, bw, bh, false)); }
            return l.Where(In).ToList();
        }
        var ours = at.Where(q => q.D.Ours && q.D.P.Is).ToList(); if (ours.Count > 0)
        {
            var all = ours.ConvertAll(q => Round(q.D, q.X, q.Y, q.D.P.Name, q.D.Him ? 14 : 13)); var best = NamesApart.Best(ours.Select((q, i) => all[i].Select(r => new NamesApart.Spot(r.X, r.Y, r.W, r.H, Cost(q.D, r))).ToArray()).ToArray());
            for (int i = 0; i < ours.Count; i++) if (best[i] >= 0) { var r = all[i][best[i]]; got.Add((ours[i].D, r with { Over = Cost(ours[i].D, r) > 0 }, ours[i].D.P.Name, ours[i].D.Him ? 14 : 13)); }
        }
        // the ones that stand out first: farthest from the middle of them all
        float mx = at.Average(q => q.X), my = at.Average(q => q.Y); int most = 40;
        foreach (var (d, x, y) in at.Where(q => !q.D.Ours && q.D.P.Is).OrderByDescending(q => (q.X - mx) * (q.X - mx) / w / w + (q.Y - my) * (q.Y - my) / h / h))
        {
            if (most <= 0) break; string s = ManagerPlan.Short(d.P.Name, 0); foreach (var r in Round(d, x, y, s, 12)) if (Cost(d, r) == 0 && !got.Exists(g => Meet(g.Item2, r.X - 3, r.Y, r.W + 6, r.H))) { got.Add((d, r, s, 12)); most--; break; }
        }
        return got;
    }

    // ---- everybody, in order ------------------------------------------------------------------------------------------------------------------------------------------

    private static Bx List(GraphFacts f, Pair p, List<GraphDot> dots, float x, float y, float w, float h)
    {
        var t = new Bx { Key = "list", X = x, Y = y, W = w, H = h }; Headed(t, w, "The league's " + Guards.Group(f.Man.Part)); float yw = Head2(Short(p.Y)), xw = Head2(Short(p.X)), end = w - Slim, nx = 34, nw = end - nx - yw - xw - 6; int n = dots.Count;
        T(t, 0, 37, 26, "#", 11, Mute, false, 1); T(t, nx + 2, 37, nw, "Player", 11, Mute);
        void By(float bx, float bw, int fig, bool on, string act)
        {
            var b = t.Add(new Bx { X = bx, Y = 29, W = bw, H = 30, Do = on ? null : act, Hand = !on }); var l = Two(Short(fig)); uint ink = on ? White : Mute; if (l.Length == 1) T(b, 0, 9, bw, l[0], 11, ink, on, 1); else { T(b, 0, -1, bw, l[0], 11, ink, on, 1); T(b, 0, 12, bw, l[1], 11, ink, on, 1); }
            if (on) { float u = l.Max(q => Wide(q, 11, true)); b.Add(new Bx { X = bw - u, Y = 28, W = u, H = 2, Fill = Head }); }
        }
        By(end - xw - yw, yw, p.Y, !f.ByX, "graph:y"); By(end - xw, xw, p.X, f.ByX, "graph:x"); Hair(t, 0, 58, w, 0.14f); var order = (f.ByX ? dots.OrderBy(d => d.RankX).ThenBy(d => d.RankY) : dots.OrderBy(d => d.RankY).ThenBy(d => d.RankX)).ToList();
        ulong holds = 17; foreach (var d in order) holds = holds * 31 + (ulong)d.P.Name.Length * 7 + (ulong)(uint)d.X.GetHashCode() * 3 + (uint)d.Y.GetHashCode() + (d.Him ? 5ul : 0);
        int him = order.FindIndex(d => d.Him); float lh = (float)Math.Floor((h - 60) / RowH) * RowH;
        t.Add(new Bx { X = 0, Y = 60, W = w, H = lh, Scrolls = true, Whole = true, Sig = "league", Rows = n, RowH = RowH, Holds = holds, Turn = f.Turn, To = Math.Max(0, (him + 1) * RowH - lh / 2 is var to && him * RowH < lh - RowH ? 0 : (float)Math.Round(to / RowH) * RowH), Row = i =>
        {
            var d = order[i]; if (d.P.Ref == null && d.Ref != null) { try { d.P.Ref = d.Ref(); } catch { } d.Ref = null; } var r = new Bx { Y = i * RowH, W = end, H = RowH, Fill = d.Ours ? UsMark : null, FillA = d.Him ? UsWash * 1.6f : UsWash }; if (i > 0) Hair(r, 0, 0, end, 0.05f);
            T(r, 0, 6, 26, (f.ByX ? d.RankX : d.RankY).ToString(Inv), 12, Mute, false, 1); Player(r, nx, RowH / 2, nw, d.P, 22, 13, d.Ours); T(r, end - xw - yw, 5.5f, yw, Num(p.Y, d.Y), 13, Ink(d.RankY, n), !f.ByX, 1); T(r, end - xw, 5.5f, xw, Num(p.X, d.X), 13, Ink(d.RankX, n), f.ByX, 1); return r;
        } });
        return t;
    }
    // A heading on two lines, broken at the blank nearest its middle, and the width its column takes
    private static string[] Two(string s) { int at = -1; for (int i = 0; i < s.Length; i++) if (s[i] == ' ' && (at < 0 || Math.Abs(i - s.Length / 2) < Math.Abs(at - s.Length / 2))) at = i; return at < 0 ? new[] { s } : new[] { s[..at], s[(at + 1)..] }; }
    private static float Head2(string s) => Math.Max(60, Two(s).Max(q => Wide(q, 11, true)) + 12);
    private const float Slim = 12;
}
