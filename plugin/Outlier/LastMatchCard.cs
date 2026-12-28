using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

// Last Match's graphs when opened, as the owner chose them ("Build it as drawn", 24 Dec 2026 18:54, Fm Skin/datahub/last-match-opened): one pop-up in three
// kinds. "heat": where a whole team or one of its players was, in FM's three phases. "story": xG added up and who was on top on one clock, the goals through
// both. "shots": where either side shot from and what came of it. The match itself is named in the pop-up's own bar (LastMatchOpen.cs, which asks FM and puts
// this on the screen). No Unity or FM types (tests: LastMatchCardTests.cs; pictures: tools/club-preview/LastMatches.cs, pages "opened-").
internal sealed class OpenedMan { public Named P = new(); public int No; public bool Sub; public string Id = ""; }

internal sealed class OpenedShots
{
    public readonly double[] N = Blank(13), Xg = Blank(13);                   // by FM's areas (LastMatchPlan.Cells)
    public double Goals = double.NaN, All = double.NaN, Total = double.NaN, Saved = double.NaN, Blocked = double.NaN, Missed = double.NaN, Feet = double.NaN, Head = double.NaN, Direct = double.NaN;
    public string Says = "";
    public bool Any => !double.IsNaN(All) || N.Any(v => !double.IsNaN(v));
    private static double[] Blank(int n) { var o = new double[n]; Array.Fill(o, double.NaN); return o; }
}

internal sealed class OpenedSide
{
    public string Name = "", Short = ""; public uint Ink;
    public readonly List<OpenedMan> Men = new();
    public OpenedShots Shots = new();
}

internal readonly record struct OpenedGoal(float At, float Xg, int Minute, bool Ours, string Who);      // At: on FM's chart; Minute below 0: not known

// Both graphs on the numbers of FM's own axis (0 to Length), which run a little ahead of the clock: Tick says where a minute stands on it
internal sealed class OpenedStory
{
    public float Length, Most; public bool OursHome = true;
    public List<(float At, float Xg)> Ours = new(), Theirs = new();
    public float[] Bars = Array.Empty<float>();                               // up: ours
    public List<OpenedGoal> Goals = new();
    public List<float> Scored = new(); public List<int> When;                 // the goals on the chart and on the clock
    public string Says = "";
    public bool Any => Length > 1 && (Ours.Count + Theirs.Count > 0 || Bars.Length > 0);
    public float Half => Length * (Bars.Length > 0 ? LastMatchPlan.Half(Bars.Length, Length) : LastMatchPlan.Half(Length > 110 ? 24 : 18, Length));
    public float Tick(int minute) => LastMatchPlan.Chart(minute, Scored, When);
}

internal sealed record OpenedMap(Dots Pic, int[] Thirds, string Says);

internal sealed class OpenedFacts
{
    public string Kind = "heat"; public float Pad = 8;                       // Pad: from the edge to where the bar's title begins
    public readonly OpenedSide Us = new(), Them = new();
    public bool Theirs; public int Phase; public string Man = "";             // what is chosen: whose, 0 the match, 1 with the ball, 2 without it, who ("": the whole team)
    public Dots Pic; public int[] Thirds; public string Says = "", Empty = ""; // of what is chosen; Empty: why there is no map
    public OpenedStory Story = new();
    public OpenedSide Side => Theirs ? Them : Us;
}

internal static class LastMatchCard
{
    internal const float List = 262, Gap = 28, Top = 14, TabH = 30; private static float Pad = 8;
    private const uint Ground = Olr.Tile, Field = Olr.Tile, Chalk = Olr.Mute, Edge = Olr.EdgeStrong, Rule = Olr.Lifted, Split = Olr.Rule, Ink = Olr.Text, Words = Olr.Second, Quiet = Olr.Soft, Grey = Olr.Mute, Chosen = Olr.Accent, Dark = Olr.Well;
    internal static readonly string[] Phases = { "Combined", "In Possession", "Out of Possession" };
    private static float R(float v) => MathF.Round(v);

    internal static Bx Build(OpenedFacts f, float w, float h)
    {
        Pad = f.Pad; var page = new Bx { W = w, H = h, Fill = Ground }; Hr(Tile(page, "rule", Pad, 0, w - 2 * Pad, 1), 0, 0, w - 2 * Pad);
        float mw = w - 2 * Pad - List - Gap, x = w - Pad - List;
        switch (f.Kind)
        {
            case "story": Story(page, f, mw, h); Goals(page, f, x, h); break;
            case "shots": Tabs(page, f, mw, false); Area(page, f, mw, h); Counts(page, f, x, h); break;
            default: Tabs(page, f, mw, true); Map(page, f, mw, h); Men(page, f, x, h); break;
        }
        return page;
    }

    // ---- what they share ------------------------------------------------------------------------------------------------------------------------------------

    private static Bx Tile(Bx page, string key, float x, float y, float w, float h) => page.Add(new Bx { Key = key, X = x, Y = y, W = w, H = h });
    private static void Hr(Bx t, float x, float y, float w, uint c = Split) => t.Add(new Bx { X = x, Y = y, W = w, H = 1, Fill = c });

    // One word to choose by, a line under the chosen one; returns where the next begins
    private static float Tab(Bx t, float x, string s, bool on, string act, uint line, float z = 14, float gap = 18)
    {
        float tw = Wide(s, z, true); var b = t.Add(new Bx { X = x, W = tw, H = TabH, Do = on ? null : act });
        T(b, 0, z < 14 ? 4 : 3, tw, s, z, on ? Ink : Grey, on); if (on) b.Add(new Bx { Y = TabH - 3, W = tw, H = 2, Fill = line }); return x + tw + gap;
    }
    private static void Tabs(Bx page, OpenedFacts f, float w, bool phases)
    {
        var t = Tile(page, "tabs", Pad, Top, w, TabH); float x = 0, all = 0, right = 0;
        if (phases) { foreach (string s in Phases) all += Wide(s, 13, true) + 14; right = w - all + 14; }
        // both names whole where there is room, else shorter ones
        float room = (phases ? right - 14 : w) - 18; bool full = Wide(f.Us.Name, 14, true) + Wide(f.Them.Name, 14, true) <= room;
        foreach (var s in new[] { f.Us, f.Them }) x = Tab(t, x, full || s.Short == "" ? s.Name : s.Short, s == f.Side, s == f.Them ? "side:them" : "side:us", s.Ink);
        if (phases) for (int i = 0; i < 3; i++) right = Tab(t, right, Phases[i], i == f.Phase, "phase:" + i, Chosen, 13, 14);
    }

    // FM's words on it, under a soft line at the foot
    private const float SaysH = 72;
    private static void Says(Bx page, float w, float h, string s)
    {
        var t = Tile(page, "says", Pad, h - SaysH, w, SaysH); if (string.IsNullOrWhiteSpace(s)) return;
        Hr(t, 0, 0, w); t.Add(new Bx { Y = 10, W = w, H = SaysH - 12, Text = ReportPlan.Within(s, 14, w, 3), Size = 14, Ink = Words, Wrap = true });
    }

    // One map: a whole team's (only < 0) or one man's, of the grids FM gave for its players (a byte to a cell). Beside the game: 0.4 million dots
    internal static OpenedMap MapOf(byte[][] grids, int only, int across, int along, bool turned, uint rgb, bool ours, string key, bool[] keepers = null)
    {
        var p = new TeamHeatPlan { Turn = turned }; var cells = new float[across * along];
        for (int i = 0; i < grids.Length; i++) { if (only >= 0 && i != only || grids[i] is not { } g || g.Length != cells.Length) continue; for (int k = 0; k < g.Length; k++) cells[k] = g[k] / 255f; p.Add(cells, across, along, only >= 0 ? false : keepers != null && i < keepers.Length ? keepers[i] : null); }
        var lying = p.Lying(); var rgba = lying == null ? null : TeamHeatPlan.Picture(lying, across, along, rgb); if (rgba == null) return new OpenedMap(null, null, "");
        return new OpenedMap(new Dots { W = along * TeamHeatPlan.Fine, H = across * TeamHeatPlan.Fine, Rgba = rgba, Key = key }, p.Thirds(), only < 0 ? p.Says() : "");
    }

    // ---- where they were ------------------------------------------------------------------------------------------------------------------------------------

    internal static (float X, float Y, float W, float H) Grass(float w, float h)
    {
        float room = h - SaysH - (Top + TabH + 8) - 70, ph = Math.Min(room, w * 68 / 105), pw = ph * 105 / 68; return (R((w - pw) / 2), Top + TabH + 8, R(pw), R(ph));
    }

    private static void Map(Bx page, OpenedFacts f, float w, float h)
    {
        var (gx, gy, gw, gh) = Grass(w, h); var t = Tile(page, "map", Pad + gx, gy, gw, gh); t.Fill = Field;
        if (f.Pic != null) t.Add(new Bx { W = gw, H = gh, Pic = f.Pic });
        t.Add(new Bx { W = gw, H = gh, Sig = "lines", Draw = p => Pitch(p, gw, gh, Chalk, f.Pic != null ? 0.55f : 0.45f) });
        if (f.Pic == null && f.Empty != "") { float ew = Wide(f.Empty, 14) + 24; t.Add(new Bx { X = R((gw - ew) / 2), Y = R(gh / 2) - 13, W = ew, H = 26, Fill = Field }); T(t, 0, gh / 2 - 10, gw, f.Empty, 14, Words, false, 0); }
        var u = Tile(page, "shares", Pad + gx, gy + gh + 8, gw, 56);
        if (f.Thirds is { Length: 3 } s) for (int i = 0; i < 3; i++)
        {
            string of = i == 1 ? "middle" : (i == 0 == !f.Theirs ? "our" : "their") + " third", n = s[i] + "%"; float a = Wide(n, 17, true), b = Wide(of, 13), x = gw * (i + 0.5f) / 3 - (a + 7 + b) / 2;
            T(u, R(x), 0, a, n, 17, Ink, true); T(u, R(x + a + 7), 3, b, of, 13, Grey);
        }
        T(u, 0, 33, 300, "Direction of attack  \u2192" + (f.Man == "" ? "   Outfield players" : ""), 13, Grey);
        float at = gw - Wide("more", 13); T(u, at, 33, Wide("more", 13), "more", 13, Grey); at -= 7 + 5 * 20 - 2; uint c = f.Side.Ink;
        for (int i = 1; i <= 5; i++) u.Add(new Bx { X = at + (i - 1) * 20, Y = 38, W = 18, H = 9, Fill = i == 5 ? TeamHeatPlan.Top(c) : c, FillA = TeamHeatPlan.Alphas[i] });
        float less = Wide("less", 13); T(u, at - 7 - less, 33, less, "less", 13, Grey);
        Says(page, w, h, f.Says);
    }

    // The whole team, the eleven, who came on. Rows give way until all are there, then the list scrolls
    internal const float RowH = 31, LeastRow = 25;
    private static void Men(Bx page, OpenedFacts f, float x, float h)
    {
        var t = Tile(page, "men", x, Top, List, h - Top - 8); var s = f.Side; float ih = t.H;
        Pick(t, 0, 30, null, f.Man == "", "man:", s.Ink); Hr(t, 0, 34, List);
        var first = s.Men.Where(m => !m.Sub).ToList(); var later = s.Men.Where(m => m.Sub).ToList(); if (s.Men.Count == 0) return;
        const float head = 26; float from = 39, rest = later.Count > 0 ? head : 0, rh = Math.Clamp((ih - from - rest) / s.Men.Count, LeastRow, RowH), all = s.Men.Count * rh + rest; var into = t;
        if (all > ih - from + 0.5f) { into = t.Add(new Bx { Y = from, W = List, H = ih - from, Scrolls = true, Sig = "men" + f.Theirs }); from = 0; }
        foreach (var m in first) { Pick(into, from, rh, m, f.Man == m.Id, "man:" + m.Id, s.Ink); from += rh; }
        if (later.Count == 0) return;
        T(into, 0, from + 5, List, "Substitutes", 13, Grey); from += head;
        foreach (var m in later) { Pick(into, from, rh, m, f.Man == m.Id, "man:" + m.Id, s.Ink); from += rh; }
    }
    private static void Pick(Bx t, float y, float rh, OpenedMan m, bool on, string act, uint ink)
    {
        var r = t.Add(new Bx { Y = y, W = List - 8, H = rh, Do = on ? null : act }); float mid = rh / 2; uint c = on ? Ink : Quiet;
        var n = r.Add(new Bx { Y = mid - 11, W = 22, H = 22, Round = 11, Fill = on ? ink : null, Edge = on ? ink : Olr.Dim });
        uint dark = ClubInk.Contrast(ink, Dark) >= 4.5 ? Dark : White;
        if (m == null) { if (on) n.Add(new Bx { X = 4, Y = 5, W = 12, H = 10, Sig = "on" + dark, Draw = p => p.Path(new[] { 1f, 5f, 4.5f, 8.5f, 11f, 1.5f }, dark, 1, 1.8f) }); T(r, 32, mid - 9.5f, 200, "Whole team", 13.5f, c, on); return; }
        if (m.No > 0) T(n, -3, 2, 26, m.No.ToString(Inv), 11, on ? dark : Quiet, true, 0);
        float face = Math.Min(26, rh - 2); r.Add(new Bx { X = 31, Y = mid - face / 2, W = face, H = face, Face = m.P }); float x = 31 + 26 + 7;
        if (m.P.Ref != null) { r.Add(new Bx { X = x, Y = mid - 11, W = FaceIcon, H = 22, Icon = m.P }); x += FaceIcon + 5; }
        float w = List - 8 - x, z = 13.5f; while (z > 12 && Wide(m.P.Name, z, on) > w) z -= 0.5f;
        T(r, x, mid - z * 0.7f, w, Fitted(m.P.Name, w, z, on), z, c, on);
    }

    // A pitch lying down, its lines alone
    internal static void Pitch(IPen p, float w, float h, uint c, float a)
    {
        float k = w / 105, v = h / 68, m = h / 2; const float t = 1.2f;
        p.Path(new[] { 0.6f, 0.6f, w - 0.6f, 0.6f, w - 0.6f, h - 0.6f, 0.6f, h - 0.6f }, c, a, t, true); p.Line(w / 2, 0, w / 2, h, c, a, t); p.Ring(w / 2, m, 9.15f * k, c, a, t);
        float turn = MathF.Acos(5.5f / 9.15f);
        for (int s = 0; s < 2; s++)
        {
            float X(float d) => s == 0 ? d * k : w - d * k;
            p.Path(new[] { X(0), m - 20.16f * v, X(16.5f), m - 20.16f * v, X(16.5f), m + 20.16f * v, X(0), m + 20.16f * v }, c, a, t); p.Path(new[] { X(0), m - 9.16f * v, X(5.5f), m - 9.16f * v, X(5.5f), m + 9.16f * v, X(0), m + 9.16f * v }, c, a, t);
            var arc = new float[26]; for (int i = 0; i < 13; i++) { float g = -turn + 2 * turn * i / 12; arc[i * 2] = X(11 + 9.15f * MathF.Cos(g)); arc[i * 2 + 1] = m + 9.15f * k * MathF.Sin(g); } p.Path(arc, c, a, t);
        }
    }

    // ---- the match, minute by minute ------------------------------------------------------------------------------------------------------------------------

    private const float Left = 34, Right = 8, Between = 32;
    private static void Story(Bx page, OpenedFacts f, float w, float h)
    {
        var s = f.Story; uint us = f.Us.Ink, them = f.Them.Ink; var top = Tile(page, "head", Pad, Top, w, 24);
        T(top, 0, 1, 276, "Cumulative xG and momentum", 14, Ink, true); float at = w;
        foreach (var (side, line) in new[] { (f.Them, s.Theirs), (f.Us, s.Ours) })
        {
            string n = line.Count > 0 ? Xg(line[^1].Xg) : ""; float nw = n == "" ? 0 : Wide(n, 14, true), ww = Wide(side.Name, 13); if (at - nw - ww - 24 < 278 && side.Short != "") ww = Wide(side.Short, 13);
            if (n != "") { at -= nw; T(top, at, 1, nw, n, 14, side.Ink, true); at -= 7; }
            at -= ww; T(top, at, 2, ww, Wide(side.Name, 13) <= ww ? side.Name : side.Short, 13, Grey); at -= 16; top.Add(new Bx { X = at, Y = 7, W = 10, H = 10, Round = 6, Fill = side.Ink }); at -= 16;
        }
        float y0 = Top + 36, room = h - SaysH - 10 - y0; var t = Tile(page, "graphs", Pad, y0, w, room);
        if (!s.Any) { T(t, 0, room / 2 - 10, w, "No minute data for this match", 14, Words, false, 0); Says(page, w, h, s.Says); return; }
        float xh = s.Bars.Length > 0 ? R((room - Between) * 0.665f) : room - Between, mt = xh + Between, mh = room - mt, wide = w - Left - Right, zero = xh - 4, most = MathF.Max(s.Most, 0.5f);
        float X(float a) => Left + Math.Clamp(a / s.Length, 0, 1) * wide; float Y(float v) => zero - v / most * (xh - 34);
        float step = LastMatchPlan.Step(most); var rules = new List<float>(); for (float v = 0; v <= most + 0.001f; v += step) rules.Add(v);
        float[] Steps(List<(float At, float Xg)> l) { var o = new List<float>(); for (int i = 0; i < l.Count; i++) { if (i > 0) { o.Add(X(l[i].At)); o.Add(Y(l[i - 1].Xg)); } o.Add(X(l[i].At)); o.Add(Y(l[i].Xg)); } return o.ToArray(); }
        var a = Steps(s.Ours); var b = Steps(s.Theirs); float half = X(s.Half), up = 1, down = 1; foreach (float v in s.Bars) { up = Math.Max(up, v); down = Math.Max(down, -v); }
        float u = mh / (up + down), mid = mt + up * u, each = s.Bars.Length > 0 ? wide / s.Bars.Length : 0, gap = Math.Min(LastMatchPlan.BarGap, each * 0.3f) / 2;
        t.Add(new Bx { W = w, H = room, Sig = Mark(s, us, them), Draw = p =>
        {
            foreach (float v in rules) p.Line(Left, Y(v), w - Right, Y(v), v == 0 ? Edge : Rule, 1, 1);
            foreach (var g in s.Goals) { uint c = g.Ours ? us : them; p.Line(X(g.At), Y(g.Xg), X(g.At), zero, c, 0.3f, 1); if (mh > 0) p.Line(X(g.At), mt, X(g.At), mt + mh, c, 0.3f, 1); }
            p.Line(half, 8, half, zero, Edge, 1, 1, true); if (mh > 0) p.Line(half, mt, half, mt + mh, Edge, 1, 1, true);
            // the wash under ours, a block for each step: a shape of many corners isn't filled right
            for (int i = 0; i < s.Ours.Count; i++) { float l = X(s.Ours[i].At), r = i + 1 < s.Ours.Count ? X(s.Ours[i + 1].At) : l; if (r > l) p.Rect(l, Y(s.Ours[i].Xg), r - l, zero - Y(s.Ours[i].Xg), us, 0.10f); }
            if (b.Length > 3) p.Path(b, them, 1, 2); if (a.Length > 3) p.Path(a, us, 1, 2.6f);
            foreach (var g in s.Goals) { p.Disc(X(g.At), Y(g.Xg), 7, g.Ours ? us : them, 1); p.Disc(X(g.At), Y(g.Xg), 4, White, 1); }
            if (mh <= 0) return;
            p.Line(Left, mid, w - Right, mid, Edge, 1, 1);
            for (int i = 0; i < s.Bars.Length; i++) { float v = s.Bars[i], q = v == 0 ? 0 : Math.Max(2, Math.Abs(v) * u); if (q > 0) p.Rect(Left + i * each + gap, v > 0 ? mid - q : mid, each - 2 * gap, q, v > 0 ? us : them, 1); }
        } });
        foreach (float v in rules) T(t, 0, Y(v) - 8.5f, Left - 8, v.ToString(step < 0.5f ? "0.00" : "0.0", Inv), 12, Grey, false, 1);
        foreach (int m in LastMatchPlan.Minutes(s.Length)) { if (m == 45) { T(t, half - 45, zero + 5, 90, "Half time", 12, Grey, false, 0); continue; } float tx = X(s.Tick(m)); if (s.Tick(m) > s.Length + 0.5f) break; bool end = tx > w - 24; T(t, m == 0 ? Left : end ? w - 60 : tx - 30, zero + 5, 60, m + "'", 12, Grey, false, (sbyte)(m == 0 ? -1 : end ? 1 : 0)); }
        var lines = new List<(float L, float T, float R, float B)>();
        foreach (var q in new[] { a, b }) for (int i = 2; i + 1 < q.Length; i += 2) lines.Add((Math.Min(q[i - 2], q[i]) - 2, Math.Min(q[i - 1], q[i + 1]) - 2, Math.Max(q[i - 2], q[i]) + 2, Math.Max(q[i - 1], q[i + 1]) + 2));
        var goals = s.Goals.Select(g => new LastMatchPlan.Goal(X(g.At), Y(g.Xg), g.Minute, g.Ours)).ToList();
        foreach (var g in LastMatchPlan.Tags(goals, Left, w - Right, 0, zero, lines)) { float tw = Wide(g.Text, 12, true); T(t, g.Ends ? g.X - tw : g.X, g.Y - 0.5f, tw, g.Text, 12, Ink, true, (sbyte)(g.Ends ? 1 : -1)); }
        Says(page, w, h, s.Says);
    }
    internal static string Xg(double v) => v.ToString("0.00", Inv);
    private static string Mark(OpenedStory s, uint us, uint them)
    {
        var o = new System.Text.StringBuilder(); o.Append(us).Append('/').Append(them).Append('/').Append(s.Length).Append('/').Append(s.Most);
        foreach (var l in new[] { s.Ours, s.Theirs }) { o.Append('|'); foreach (var (q, v) in l) o.Append(q).Append(':').Append(v).Append(' '); }
        foreach (float v in s.Bars) o.Append(v).Append(' '); foreach (var g in s.Goals) o.Append(g.At).Append(g.Ours ? '+' : '-'); return o.ToString();
    }

    // FM's own total at half time, read off the line as it stands there
    internal static double Until(List<(float At, float Xg)> line, float at) { double v = 0; foreach (var (a, x) in line) if (a <= at) v = x; return v; }

    private static void Goals(Bx page, OpenedFacts f, float x, float h)
    {
        var s = f.Story; var t = Tile(page, "goals", x, Top, List, h - Top - 8); float w = List - 8; T(t, 0, 0, w, "Goals", 15, Ink, true);
        var (rows, us, them) = Halves(s); float under = rows.Count > 0 ? 66 + 28 * rows.Count : 0, y = 30, rh = Math.Clamp((t.H - under - y) / Math.Max(1, s.Goals.Count), 22, 33); int a = 0, b = 0;
        var into = t; if (s.Goals.Count * rh > t.H - under - y + 0.5f) { into = t.Add(new Bx { Y = y, W = List, H = t.H - under - y, Scrolls = true, Sig = "goals" }); y = 0; }
        if (s.Goals.Count == 0) { T(t, 0, y + 4, w, s.Any ? "None" : "No data", 13.5f, Grey); y += 33; }
        foreach (var g in s.Goals)
        {
            if (g.Ours == s.OursHome) a++; else b++; float mid = y + rh / 2; string score = $"{a} - {b}"; float sw = Wide(score, 13.5f, true);
            T(into, 0, mid - 9.5f, 36, g.Minute < 0 ? "" : g.Minute + "'", 13.5f, Grey); into.Add(new Bx { X = 38, Y = mid - 5, W = 10, H = 10, Round = 6, Fill = g.Ours ? f.Us.Ink : f.Them.Ink });
            var by = g.Ours ? f.Us : f.Them; float room = w - 58 - sw - 8, z = 13.5f; string who = Whose(g.Who, by, room, z); while (z > 11 && Wide(who, z) > room) z -= 0.5f; T(into, 58, mid - z * 0.7f, room, who, z, Ink);
            T(into, w - sw, mid - 9.5f, sw, score, 13.5f, Ink, true, 1); y += rh;
        }
        if (rows.Count == 0) return;
        y = into == t ? y + 14 : t.H - under + 14; Hr(t, 0, y, w); y += 15; T(t, 0, y, 130, "By half", 15, Ink, true);
        const float cw = 56; string Head(OpenedSide q) => q.Short != "" ? q.Short : q.Name; float free = w - Wide("By half", 15, true) - 10, taken = 0;
        // from the right: a long name may reach over the column beside it as far as that one's own name leaves room
        for (int i = 1; i >= 0; i--)
        {
            var side = i == 0 ? f.Us : f.Them; string n = Head(side); float right = w - (1 - i) * cw, room = i == 1 ? Math.Min(free, cw + cw - 8 - Math.Min(cw - 8, Wide(Head(f.Us), 12))) : free - Math.Max(cw, taken + 8), z = 12;
            if (i == 0 && taken > cw - 8) right = Math.Min(right, w - taken - 8);
            while (z > 10.5f && Wide(n, z) > room) z -= 0.5f; float nw = Wide(n, z);
            if (nw <= room) T(t, right - nw, y + 2, nw, n, z, Grey, false, 1); else { t.Add(new Bx { X = right - 11, Y = y + 6, W = 10, H = 10, Round = 6, Fill = side.Ink }); nw = 11; }
            if (i == 1) taken = nw;
        }
        y += 25;
        for (int i = 0; i < rows.Count; i++, y += 28) { T(t, 0, y + 4, w - 2 * cw + 14, rows[i], 13.5f, Quiet); T(t, w - 2 * cw, y + 4, cw, us[i], 13.5f, f.Us.Ink, true, 1); T(t, w - cw, y + 4, cw, them[i], 13.5f, f.Them.Ink, true, 1); }
    }
    // The scorer as he fits, "(og)" and "(pen)" kept; the club where the game doesn't say who
    private static string Whose(string who, OpenedSide by, float room, float z)
    {
        if (who == "") return Wide(by.Name, z) <= room || by.Short == "" ? by.Name : by.Short;
        int at = who.IndexOf(" (", StringComparison.Ordinal); string tail = at < 0 ? "" : who[at..]; return Fitted(at < 0 ? who : who[..at], room - Wide(tail, z), z) + tail;
    }

    // xG and minutes on top before and after half time; a bar of FM's is five minutes
    internal static (List<string> Rows, List<string> Us, List<string> Them) Halves(OpenedStory s)
    {
        var r = new List<string>(); var a = new List<string>(); var b = new List<string>(); void Put(string n, string x, string y) { r.Add(n); a.Add(x); b.Add(y); }
        if (s.Ours.Count + s.Theirs.Count > 0)
        {
            // by the clock: the chart doesn't tell a shot of the first half's added time from one just after the break
            double u = Until(s.Ours, s.Tick(45)), t = Until(s.Theirs, s.Tick(45)); Put("xG to 45'", Xg(u), Xg(t));
            Put("xG after 45'", Xg((s.Ours.Count > 0 ? s.Ours[^1].Xg : 0) - u), Xg((s.Theirs.Count > 0 ? s.Theirs[^1].Xg : 0) - t));
        }
        int n = s.Bars.Length, half = Math.Clamp((int)MathF.Round(n * s.Half / s.Length), 0, n), full = n > 19 ? Math.Min(n, 2 * half) : n; if (n == 0) return (r, a, b);
        void On(string name, int from, int to) { var part = s.Bars.Skip(from).Take(to - from).ToList(); Put(name, 5 * part.Count(v => v > 0) + "'", 5 * part.Count(v => v < 0) + "'"); }
        On("Momentum, 1st half", 0, half); On("Momentum, 2nd half", half, full); if (full < n) On("Momentum, ET", full, n); return (r, a, b);
    }

    // ---- shots ----------------------------------------------------------------------------------------------------------------------------------------------

    private static void Area(Bx page, OpenedFacts f, float w, float h)
    {
        var s = f.Side.Shots; float y0 = Top + TabH + 8, ph = R(Math.Min(h - SaysH - y0 - 34, w * 0.72f)); var t = Tile(page, "area", Pad, y0, w, ph); t.Fill = Field; uint c = f.Side.Ink;
        float k = w / LastMatchPlan.Across, v = ph / LastMatchPlan.Deep, m = w / 2, most = 0; for (int i = 0; i < 13; i++) if (s.N[i] > 0 && s.Xg[i] > most) most = (float)s.Xg[i];
        for (int i = 0; i < 13; i++) if (s.N[i] > 0) { var q = LastMatchPlan.Cells[i]; t.Add(new Bx { X = R(q.X * k) + 1, Y = R(q.Y * v) + 1, W = R((q.X + q.W) * k) - R(q.X * k) - 2, H = R((q.Y + q.H) * v) - R(q.Y * v) - 2, Fill = c, FillA = LastMatchPlan.Tint(double.IsNaN(s.Xg[i]) ? 0 : (float)s.Xg[i], most) }); }
        t.Add(new Bx { W = w, H = ph, Sig = "box", Draw = p =>
        {
            p.Path(new[] { 0.6f, 0.6f, w - 0.6f, 0.6f, w - 0.6f, ph - 0.6f, 0.6f, ph - 0.6f }, Edge, 1, 1.2f, true); p.Path(new[] { m - 20.16f * k, 0, m - 20.16f * k, 16.5f * v, m + 20.16f * k, 16.5f * v, m + 20.16f * k, 0 }, Edge, 1, 1.2f);
            p.Path(new[] { m - 9.16f * k, 0, m - 9.16f * k, 5.5f * v, m + 9.16f * k, 5.5f * v, m + 9.16f * k, 0 }, Edge, 1, 1.2f); p.Line(m - 3.66f * k, 2, m + 3.66f * k, 2, Olr.Text, 1, 4);
            var arc = new float[34]; for (int i = 0; i < 17; i++) { float g = -1 + i / 8f, d = MathF.Sqrt(Math.Max(0, 9.15f * 9.15f - 53.4f * g * g)); arc[i * 2] = m + 7.31f * g * k; arc[i * 2 + 1] = (11 + Math.Max(5.5f, d)) * v; } p.Path(arc, Edge, 1, 1.2f);
        } });
        for (int i = 0; i < 13; i++) if (s.N[i] > 0)
        {
            var q = LastMatchPlan.Cells[i]; float cx = (q.X + q.W / 2) * k, cy = (q.Y + q.H / 2) * v, cw = q.W * k; string x = double.IsNaN(s.Xg[i]) ? "" : Xg(s.Xg[i]) + " xG";
            if (i == 12) { T(t, cx - cw / 2, cy - 9, cw, $"Long range: {s.N[i]:0}" + (x == "" ? "" : " \u00B7 " + x), 13, Ink, true, 0); continue; }
            T(t, cx - cw / 2, cy - (x == "" ? 15 : 24), cw, s.N[i].ToString("0", Inv), 21, White, true, 0); if (x != "") T(t, cx - cw / 2, cy + 6, cw, x, 12.5f, Olr.Text, false, 0);
        }
        if (s.Any && s.N.All(n => !(n > 0))) T(t, 0, ph / 2 - 10, w, "No shots", 14, Words, false, 0);
        var u = Tile(page, "key", Pad, y0 + ph + 8, w, 20); T(u, 0, 0, w - 170, "Shots by area. Brighter: higher xG", 13, Grey); T(u, w - 170, 0, 170, f.Theirs ? "Our goal at the top" : "Their goal at the top", 13, Grey, false, 1);
        Says(page, w, h, s.Says);
    }

    private static void Counts(Bx page, OpenedFacts f, float x, float h)
    {
        var s = f.Side.Shots; var t = Tile(page, "counts", x, Top, List, h - Top - 8); float w = List - 8, y = 66, third = w / 3; string N(double v) => double.IsNaN(v) ? "-" : v.ToString("0", Inv);
        foreach (var (i, n, of) in new[] { (0, N(s.Goals), s.Goals == 1 ? "goal" : "goals"), (1, N(s.All), s.All == 1 ? "shot" : "shots"), (2, double.IsNaN(s.Total) ? "-" : Xg(s.Total), "xG") }) { T(t, i * third, 0, third, n, 24, Ink, true, (sbyte)(i - 1)); T(t, i * third, 33, third, of, 13, Grey, false, (sbyte)(i - 1)); }
        double all = !double.IsNaN(s.All) && s.All > 0 ? s.All : 1;
        void Part(string head, params (string, double)[] rows)
        {
            if (rows.All(r => double.IsNaN(r.Item2))) return; if (y > 70) { Hr(t, 0, y + 4, w); y += 18; } T(t, 0, y, w, head, 15, Ink, true); y += 30;
            foreach (var (n, v) in rows)
            {
                if (double.IsNaN(v)) continue; T(t, 0, y, w - 50, n, 13.5f, Quiet); T(t, w - 50, y, 50, N(v), 13.5f, Ink, true, 1); t.Add(new Bx { Y = y + 22, W = w, H = 5, Round = 2, Fill = Olr.Lifted });
                float b = R(w * (float)Math.Clamp(v / all, 0, 1)); if (b > 0) t.Add(new Bx { Y = y + 22, W = Math.Max(5, b), H = 5, Round = 2, Fill = f.Side.Ink }); y += 37;
            }
        }
        Part("Shot outcome", ("Goals", s.Goals), ("Saved", s.Saved), ("Blocked", s.Blocked), ("Missed", s.Missed)); Part("Shot type", ("Foot", s.Feet), ("Header", s.Head), ("Direct set pieces", s.Direct));
    }
}
