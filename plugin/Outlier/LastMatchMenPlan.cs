using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

// Last Match > Player Statistics as the owner chose it on 1 Jan 2027 16:05 ("Build both as drawn", Fm Skin/datahub/deeper-v1/player-statistics.png; FM's own table there
// was a "Wildly unhelpful screen"): who led the team in what, everybody who played by part of the team with each figure beside what they usually have in as many
// minutes, and one of them in full beside the median of their part of the team in the league. No Unity or FM types (LastMatchMenTests, tools/club-preview).
internal sealed class MenMan
{
    public Named P = new(); public string Id = "", Part; public int No, Mask; public double Mins = double.NaN, Mark = double.NaN, Goals, Assists;
    public double[] V = Enumerable.Repeat(double.NaN, NowRule.Count).ToArray();      // the match's, as NowRule has them
    public float[] Season;                                                           // ScoreRule.Raws' figures of the season, all competitions; null: not read, or hardly played
}

internal sealed class MenSide
{
    public string Name = ""; public uint Ink = Olr.Accent; public bool Ranked;       // Ranked: a team of the league whose players are in Pool
    public readonly List<MenMan> Men = new(); public readonly List<string> Unused = new();
}

internal sealed class MenFacts
{
    public readonly MenSide Us = new(), Them = new(); public bool Theirs, Reading; public string Man = ""; public PeerPool Pool;      // Pool: by part of the team (GroupPeers)
    public MenSide Side => Theirs ? Them : Us;      // Reading: the league's seasons are on their way
}

internal static class LastMatchMenPlan
{
    internal readonly record struct Fg(string Name, int V, string Raw, char How, int Of = -1, float Wide = 1, float Least = 1);
    // the table's columns. Least: the least its bars run to, so that one shot in a quiet match is no full bar
    internal static readonly Fg[] Cols =
    {
        new("Passes", NowRule.Pass, "Pas", 'n', NowRule.PassOf, 1.32f, 40), new("Prog. passes", NowRule.Forward, "Prog", 'n', -1, 0.9f, 6), new("Key passes", NowRule.Key, "KP", 'n', -1, 0.85f, 3),
        new("Shots and xG", NowRule.Shot, "Sh", 'n', -1, 1.25f, 4), new("Dribbles", NowRule.Past, "Drb", 'n', -1, 0.82f, 4), new("Balls won back", NowRule.Won, "PossW", 'n', -1, 1f, 8),
        new("Headers won", NowRule.Air, "Hdr", 'n', NowRule.AirOf, 0.96f, 5), new("Pressures", NowRule.Press, "Press", 'n', -1, 0.92f, 15), new("Distance", NowRule.Km, "Dist", 'k', -1, 0.95f, 10),
    };
    internal static readonly (string Head, Fg[] All)[] Outfield =
    {
        ("Attacking", new Fg[] { new("Shots", NowRule.Shot, "Sh", 'n', Least: 3), new("Expected goals", NowRule.Xg, "xG", 'g', Least: 0.5f), new("Key passes", NowRule.Key, "KP", 'n', Least: 2), new("Dribbles", NowRule.Past, "Drb", 'n', Least: 3) }),
        ("On the ball", new Fg[] { new("Passes completed", NowRule.Pass, "Pas", 'n', Least: 30), new("Progressive passes", NowRule.Forward, "Prog", 'n', Least: 5), new("Possession lost", NowRule.Lost, "Lost", 'n', Least: 10) }),
        ("Without the ball", new Fg[] { new("Pressures", NowRule.Press, "Press", 'n', Least: 12), new("Balls won back", NowRule.Won, "PossW", 'n', Least: 6), new("Headers won", NowRule.Air, "Hdr", 'n', Least: 3), new("Distance, km", NowRule.Km, "Dist", 'k', Least: 10) }),
    };
    internal static readonly (string Head, Fg[] All)[] Keeper =
    {
        ("In goal", new Fg[] { new("Saves", NowRule.Saves, "Sav", 'n', Least: 4), new("Shots faced", NowRule.Faced, null, 'n', Least: 6), new("Clearances", NowRule.Clear, "Clr", 'n', Least: 3) }),
        ("On the ball", new Fg[] { new("Passes completed", NowRule.Pass, "Pas", 'n', Least: 20), new("Progressive passes", NowRule.Forward, "Prog", 'n', Least: 3), new("Long passes made", NowRule.Long, null, 'n', Least: 5) }),
        ("Without the ball", new Fg[] { new("Balls won back", NowRule.Won, "PossW", 'n', Least: 6), new("Interceptions", NowRule.Cut, "Int", 'n', Least: 3), new("Distance, km", NowRule.Km, null, 'k', Least: 5) }),
    };
    private static readonly (string Name, Fg F)[] Led =
    {
        ("Key passes", Cols[2]), ("Shots", Cols[3]), ("Dribbles", Cols[4]), ("Balls won back", Cols[5]), ("Progressive passes", Cols[1]), ("Distance", Cols[8]),
    };

    internal const float MinW = 1120, MinH = 420;
    internal const int Fair = 30, Known = 180;                 // minutes of the match for a colour; of the season for a usual figure
    private const float TabsH = 38, LeadH = 66, HeadRow = 34, FootH = 28, RowMin = 32, RowMost = 42, PartH = 30;

    // One who played, from what FM has of them in the match (PastRule.Sort has been over it). last: the last minute anything is said of; pos: the position's short name
    internal static MenMan Man(PastMan m, bool began, double last, float[] season, string pos)
    {
        var s = m.S; double length = last > 90 ? 120 : 90, from = began ? 0 : s.On > 0 ? s.On : double.NaN, to = s.Off > 0 ? s.Off : length, mark = NowRule.Mark(s.Total);
        return new MenMan { P = s.P, Id = $"{s.No}-{s.P.Name}", No = s.No, Mask = s.Pos & -s.Pos, Mins = to > from ? to - from : double.NaN, Mark = double.IsNaN(mark) ? NowRule.Mark(s.Rating) : mark, Goals = Or0(s.Goals), Assists = Or0(s.Assists), V = s.V, Season = season, Part = GroupRule.Of(pos) };
    }

    // ---- the figures ----------------------------------------------------------------------------------------------------------

    // The season's distance a 90 in kilometres, as the match's is, should FM give it in metres
    internal static double Km(string raw, double v) => raw == "Dist" && v > 100 ? v / 1000 : v;
    // What they usually have in as many minutes this season
    internal static double Usual(MenMan m, string raw)
    {
        int i = raw == null ? -1 : ScoreRule.At(raw), mins = ScoreRule.Raws.Length + 1; var r = m.Season;
        if (i < 0 || r == null || r.Length <= mins || !(r[mins] >= Known) || !(m.Mins > 0) || float.IsNaN(r[i]) || float.IsInfinity(r[i])) return double.NaN;
        return Km(raw, r[i]) * m.Mins / 90;
    }
    // The middle and the mean of their part of the team in the league, in as many minutes
    internal static Guards.Mids? Middle(MenFacts f, MenMan m, string raw) =>
        raw == null || !f.Side.Ranked || m.Part == null || !(m.Mins > 0) || f.Pool?.Middle(m.Part, ScoreRule.At(raw)) is not { } q ? null : q.With(x => Km(raw, x) * m.Mins / 90);
    // Where the figure would stand among the seasons of their part of the team. Nobody is ranked on a few minutes
    internal static int? Rank(MenFacts f, MenMan m, Fg g)
    {
        if (g.Raw == null || !f.Side.Ranked || m.Part == null || !(m.Mins >= Fair) || double.IsNaN(m.V[g.V])) return null;
        int i = ScoreRule.At(g.Raw); bool metres = g.Raw == "Dist" && f.Pool?.Middle(m.Part, i) is { Mid: > 100 }; return f.Pool?.Pct(m.Part, i, (float)(m.V[g.V] * 90 / m.Mins * (metres ? 1000 : 1)), ScoreRule.Raws[i].Low);
    }

    internal static string Said(double v, char how) => double.IsNaN(v) ? "-" : how == 'g' ? v.ToString("0.00", Inv) : how == 'k' ? v.ToString("0.0", Inv) : v.ToString("0", Inv);
    internal static string About(double v, char how) => double.IsNaN(v) ? "-" : how == 'g' ? v.ToString("0.00", Inv) : v.ToString(v >= 19.95 ? "0" : "0.#", Inv);

    // The best of the team in it; of two alike the one who needed fewer minutes. Null: nobody had any
    internal static MenMan Best(MenSide s, int v) => s.Men.Where(m => m.V[v] > 0).OrderByDescending(m => Math.Round(m.V[v], 1)).ThenBy(m => m.Mins).FirstOrDefault();
    // The player the page opens with: the best rating
    internal static MenMan Chosen(MenFacts f) => f.Side.Men.Find(m => m.Id == f.Man) ?? f.Side.Men.Where(m => m.Mark > 0).OrderByDescending(m => m.Mark).FirstOrDefault() ?? f.Side.Men.FirstOrDefault();

    internal static List<(string Part, List<MenMan> Men)> Parts(MenSide s)
    {
        var l = GroupRule.Keys.Select(k => (k, s.Men.Where(m => m.Part == k).OrderBy(m => Spot(m.Mask)).ThenByDescending(m => m.Mins).ToList())).Where(p => p.Item2.Count > 0).ToList();
        var rest = s.Men.Where(m => m.Part == null).ToList(); if (rest.Count > 0) l.Add((null, rest)); return l;
    }
    // From the back to the front
    private static int Spot(int mask) => mask switch { 16 => 0, 4 or 8 => 1, 32 or 64 => 2, 128 => 3, 1024 => 4, 256 or 512 => 5, 8192 => 6, 2048 or 4096 => 7, _ => 8 };
    private static string Heading(string part, int n) { if (part == null) return "Others"; string s = Guards.Group(part, n); return char.ToUpperInvariant(s[0]) + s[1..]; }

    private static readonly string[] Words = { "", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine" };
    internal static string Line(MenMan m)
    {
        var l = new List<string>(); string at = NowRule.Place(m.Mask); if (at != "") l.Add(at); if (m.Mins > 0) l.Add($"{m.Mins:0} {(m.Mins == 1 ? "minute" : "minutes")}");
        void Of(double n, string one) { if (n >= 1) l.Add($"{(n < Words.Length ? Words[(int)n] : n.ToString("0", Inv))} {one}{(n == 1 ? "" : "s")}"); }
        Of(m.Goals, "goal"); Of(m.Assists, "assist"); return string.Join(", ", l);
    }

    // ---- the page -------------------------------------------------------------------------------------------------------------

    internal static Bx Build(MenFacts f, float w, float h)
    {
        var s = f.Side; var him = Chosen(f); var page = new Bx { W = w, H = h, Pick = him == null ? "" : "man:" + him.Id };
        Tabs(page, f, w);
        if (s.Men.Count == 0) { var none = page.Add(new Bx { Key = "none", Y = TabsH + 20, W = w, H = 40 }); T(none, 0, 8, w, "No data for this match", 14, Mute, false, 0); return page; }
        float y = TabsH + 10; Leaders(page, s, y, w); y += LeadH + 10;
        float right = Math.Clamp((float)Math.Floor(w * 0.285f), 380, 580), left = w - right - 44;
        Table(page, f, y, left, h - y);
        page.Add(new Bx { Key = "rule", X = left + 22, Y = y, W = 1, H = h - y - 8, Fill = Line_, FillA = 0.12f });
        if (him != null) Man(page, f, him, left + 44, y, right, h - y);
        return page;
    }
    private const uint Line_ = Olr.Text;

    private static void Tabs(Bx page, MenFacts f, float w)
    {
        var t = page.Add(new Bx { Key = "teams", W = w, H = TabsH }); float x = 0; Hair(t, 0, TabsH - 1, w, 0.14f);
        foreach (var (s, theirs) in new[] { (f.Us, false), (f.Them, true) })
        {
            bool on = theirs == f.Theirs; float n = Wide(s.Name, 15, on) + 28; var b = t.Add(new Bx { X = x, W = n, H = TabsH - 1, Do = on ? null : theirs ? "side:them" : "side:us", Lit = !on });
            T(b, 0, 7, n, s.Name, 15, on ? White : Soft, on, 0); if (on) t.Add(new Bx { X = x, Y = TabsH - 3, W = n, H = 3, Fill = s.Ink }); x += n + 4;
        }
    }

    private static void Leaders(Bx page, MenSide s, float y, float w)
    {
        var t = page.Add(new Bx { Key = "leaders", Y = y, W = w, H = LeadH }); float cw = w / Led.Length;
        for (int i = 0; i < Led.Length; i++)
        {
            var (name, g) = Led[i]; float x = i * cw + (i == 0 ? 0 : 18), n = cw - (i == 0 ? 18 : 36); if (i > 0) t.Add(new Bx { X = i * cw, Y = 2, W = 1, H = LeadH - 6, Fill = Line_, FillA = 0.14f });
            T(t, x, 1, n, name, 12, Head); var m = Best(s, g.V); if (m == null) { T(t, x, 20, n, "None", 15, Mute); continue; }
            string v = Said(m.V[g.V], g.How) + (g.How == 'k' ? " km" : ""); float vw = Wide(v, 24, true); T(t, x + n - vw, 8, vw, v, 24, Txt, true, 1);
            T(t, x, 19, n - vw - 8, Fitted(m.P.Name, n - vw - 8, 15, true), 15, White, true);
            double usual = Usual(m, g.Raw); T(t, x, 42, n, double.IsNaN(usual) ? "" : About(usual, g.How) + " usually", 12, Mute);
        }
    }

    private static void Table(Bx page, MenFacts f, float y, float w, float h)
    {
        var s = f.Side; bool wide = w >= 1240; var parts = Parts(s);
        float name = wide ? 236 : 192, plays = wide ? 66 : 54, mins = wide ? 46 : 38, mark = wide ? 58 : 48, px = 34 + name, mx = px + plays, rx = mx + mins, fx = rx + mark, all = Cols.Sum(c => c.Wide);
        float room = w - fx - 8; var at = new float[Cols.Length]; var cw = new float[Cols.Length]; { float x = fx; for (int i = 0; i < Cols.Length; i++) { at[i] = x; float one = room * Cols[i].Wide / all; cw[i] = one - (wide ? 22 : 12); x += one; } }
        var head = page.Add(new Bx { Key = "cols", Y = y, W = w, H = HeadRow });
        void Top(float x, float n, string c)
        {
            int cut = c.LastIndexOf(' '); if (Wide(c, 11) <= n + 8 || cut < 0) { T(head, x, 15, n + 12, c, 11, Mute); return; }
            T(head, x, 1, n + 12, c[..cut], 11, Mute); T(head, x, 15, n + 12, c[(cut + 1)..], 11, Mute);
        }
        Top(34 + 55, 120, "Player"); Top(px, plays, "Plays"); Top(mx, mins - 8, "Mins"); Top(rx, mark - 8, "Rating"); for (int i = 0; i < Cols.Length; i++) Top(at[i], cw[i], Cols[i].Name);
        Hair(head, 0, HeadRow - 1, w, 0.14f);

        float top = y + HeadRow, room2 = h - HeadRow - FootH; int n = s.Men.Count; float row = Math.Clamp((float)Math.Floor((room2 - parts.Count * PartH) / Math.Max(1, n)), RowMin, RowMost), full = n * row + parts.Count * PartH;
        bool scrolls = full > room2; float high = scrolls ? room2 : full; var tile = page.Add(new Bx { Key = "men", Y = top, W = w, H = high });
        var home = scrolls ? tile.Add(new Bx { W = w, H = high, Scrolls = true, Sig = "men" + f.Theirs }) : tile;
        var most = Cols.Select(c => Math.Max(c.Least, s.Men.Max(m => Math.Max(Or0(m.V[c.V]), Or0(Usual(m, c.Raw)))))).ToArray(); float ry = 0;
        foreach (var (part, men) in parts)
        {
            T(home, 0, ry + 8, 200, Heading(part, men.Count), 12, Head, true); ry += PartH;
            foreach (var m in men)
            {
                var r = home.Add(new Bx { Y = ry, W = w - (scrolls ? 10 : 0), H = row, Pick = "man:" + m.Id, Do = "man:" + m.Id, Lit = true }); float mid = row / 2; Hair(r, 0, 0, r.W); ry += row;
                T(r, 2, mid - 9.1f, 24, m.No > 0 ? m.No.ToString(Inv) : "", 13, ClubInk.Lift(s.Ink, 4.5f), true, 1); Player(r, 34, mid, name - 8, m.P, 26, 13, true);
                T(r, px, mid - 9.1f, plays - 4, Or(NowRule.Place(m.Mask)), 13, Soft); T(r, mx, mid - 9.1f, mins - 8, double.IsNaN(m.Mins) ? "-" : m.Mins.ToString("0", Inv), 13, Soft);
                T(r, rx, mid - 9.8f, mark - 8, m.Mark > 0 ? m.Mark.ToString("0.0", Inv) : "-", 14, m.Mark > 0 ? RatingInk(m.Mark) : Mute, true);
                var bars = new (float X, float W, float On, float Mark)[Cols.Length];
                for (int i = 0; i < Cols.Length; i++)
                {
                    var c = Cols[i]; double v = m.V[c.V], of = c.Of < 0 ? double.NaN : m.V[c.Of], usual = Usual(m, c.Raw); string says = Said(v, c.How) + (double.IsNaN(of) || double.IsNaN(v) ? "" : " of " + Said(of, 'n')) + (c.How == 'k' && !double.IsNaN(v) ? " km" : "");
                    T(r, at[i], mid - 15, cw[i] + 10, says, 13, v > 0 ? Txt : Mute, v > 0);
                    if (c.V == NowRule.Shot && m.V[NowRule.Xg] is var xg && !double.IsNaN(xg) && v > 0) { float after = Wide(says, 13, true) + 5; T(r, at[i] + after, mid - 13.5f, cw[i] + 10 - after, xg.ToString("0.00", Inv) + (wide ? " xG" : ""), 12, Mute); }
                    bars[i] = (at[i], cw[i], (float)Math.Min(1, Or0(v) / most[i]), double.IsNaN(usual) ? -1 : (float)Math.Min(1, usual / most[i]));
                }
                float by = (float)Math.Round(mid + 8); var mine = bars;
                r.Add(new Bx { W = r.W, H = row, Sig = string.Join("|", mine.Select(b => $"{b.X:0},{b.W:0},{b.On:0.000},{b.Mark:0.000}")) + "/" + by, Draw = p => { foreach (var b in mine) Bar_(p, b.X, by, b.W, b.On, Head, b.Mark, -1); } });
            }
        }
        var foot = page.Add(new Bx { Key = "foot", Y = top + high, W = w, H = FootH }); Hair(foot, 0, 0, w, 0.14f); float kx = 0; const string a1 = "This match", a2 = "Their usual in the same minutes, this season"; bool any = s.Men.Exists(m => Cols.Any(c => !double.IsNaN(Usual(m, c.Raw))));
        foot.Add(new Bx { X = 0, Y = 14, W = 18, H = 3, Fill = Head, Round = 1.5f }); T(foot, 26, 7, Wide(a1, 12) + 6, a1, 12, Mute); kx = 26 + Wide(a1, 12) + 24;
        if (any) { foot.Add(new Bx { X = kx, Y = 10, W = 2, H = 11, Fill = White }); T(foot, kx + 10, 7, Wide(a2, 12) + 6, a2, 12, Mute); kx += 10 + Wide(a2, 12) + 24; }
        if (s.Unused.Count > 0) { float rest = w - kx; string u = "Not used: " + string.Join(", ", s.Unused); for (int k = s.Unused.Count - 1; k > 0 && Wide(u, 12) > rest; k--) u = $"Not used: {string.Join(", ", s.Unused.Take(k))} and {s.Unused.Count - k} more"; T(foot, kx, 7, rest, u, 12, Mute, false, 1); }
    }
    private static double Or0(double v) => double.IsNaN(v) || v < 0 ? 0 : v;

    // A figure's bar: this match, a white mark at what is usual, dots at the median. mark, mid: -1: none
    private static void Bar_(IPen p, float x, float y, float w, float on, uint ink, float mark, float mid, float h = 3)
    {
        p.Rect(x, y, w, h, Olr.Rule, 1); if (on > 0) p.Rect(x, y, Math.Max(2, w * on), h, ink, 1);
        if (mid >= 0) for (float d = -4; d < h + 4; d += 4) p.Rect(x + Math.Min(w - 2, w * mid), y + d, 2, 2, Olr.Second, 1);
        if (mark >= 0) p.Rect(x + Math.Min(w - 2, w * mark), y - 4, 2, h + 8, White, 1);
    }

    private static void Man(Bx page, MenFacts f, MenMan m, float x, float y, float w, float h)
    {
        var t = page.Add(new Bx { Key = "him", X = x, Y = y, W = w, H = h }); var sets = m.Part == "GK" ? Keeper : Outfield; bool season = ScoreRule.Raws.Any(r => !double.IsNaN(Usual(m, r.Key)));
        bool ranked = f.Side.Ranked && m.Part != null && sets.Any(q => q.All.Any(g => Middle(f, m, g.Raw) != null)); string mark = m.Mark > 0 ? m.Mark.ToString("0.0", Inv) : "-"; float mw = Wide(mark, 32, true);
        t.Add(new Bx { Y = 2, W = 48, H = 48, Face = m.P }); Player(t, 60, 15, w - 60 - mw - 12, m.P, 0, 18, true, White); T(t, 60, 29, w - 60 - mw - 12, Line(m), 13, Soft); T(t, w - mw, 4, mw, mark, 32, m.Mark > 0 ? RatingInk(m.Mark) : Mute, true, 1);
        string part = ranked ? Heading(m.Part, 2) : ""; float cm = Math.Max(66, Wide(part, 11) + 4), cu = 52, name = Math.Min(160, w * 0.34f), fig = 50, bx = name + fig + 4, bw = w - bx - (ranked ? cm : 0) - (season ? cu : 0) - 6, mx = w, ux = w - (ranked ? cm : 0);
        int rows = sets.Sum(q => q.All.Length); float top = 74, notes = 52, free = h - top - notes, row = Math.Clamp((float)Math.Floor((free - sets.Length * 30) / rows), 22, 34), yy = top;
        if (season) T(t, ux - cu, 56, cu, "Usual", 11, Mute, false, 1); if (ranked) T(t, w - cm, 56, cm, part, 11, Mute, false, 1);
        foreach (var (head, all) in sets)
        {
            T(t, 0, yy + 8, w, head, 13, Head, true); yy += 30;
            foreach (var g in all)
            {
                double v = m.V[g.V], usual = Usual(m, g.Raw); var mid = Middle(f, m, g.Raw); var rank = Rank(f, m, g); double most = Math.Max(g.Least, Math.Max(Or0(v), Math.Max(Or0(usual), mid?.Mid ?? 0))) * 1.12;
                uint ink = double.IsNaN(v) ? Mute : rank is { } k ? Scale.Band(k) : Txt; var r = t.Add(new Bx { Y = yy, W = w, H = row }); float half = row / 2; Hair(r, 0, 0, w); yy += row;
                T(r, 0, half - 9.1f, name, g.Name, 13, Second_); T(r, name, half - 9.8f, fig, Said(v, g.How), 14, ink, true);
                float on = (float)(Or0(v) / most), u = double.IsNaN(usual) ? -1 : (float)(usual / most), md = mid is { } q ? (float)(q.Mid / most) : -1; uint bar = rank == null ? Head : ink; float by = (float)Math.Round(half - 2);
                r.Add(new Bx { X = bx, W = bw, H = row, Sig = $"{on:0.000}/{u:0.000}/{md:0.000}/{bar:X}/{by}", Draw = p => Bar_(p, 0, by, bw, on, bar, u, md, 4) });
                if (season) T(r, ux - cu, half - 9.1f, cu, About(usual, g.How), 13, Soft, false, 1); if (ranked) T(r, w - cm, half - 9.1f, cm, mid is { } z ? About(z.Mid, g.How) : "-", 13, Soft, false, 1);
                if (mid is { } a)
                {
                    r.TipTitle = g.Name; r.Tip = new() { ("This match", Said(v, g.How)) }; if (!double.IsNaN(usual)) r.Tip.Add(("Usual", About(usual, g.How))); r.Tip.Add(("Median", About(a.Mid, g.How))); r.Tip.Add(("Mean", About(a.Mean, g.How)));
                    if (rank is { } b) r.Tip.Add(("Rank among " + Guards.Group(m.Part), b + "%"));
                }
            }
        }
        yy += 4; Hair(t, 0, yy, w, 0.14f); yy += 7; float at = 0;
        if (season) { t.Add(new Bx { X = 0, Y = yy + 3, W = 2, H = 11, Fill = White }); T(t, 10, yy, 90, "Their usual", 12, Mute); at = 10 + Wide("Their usual", 12) + 20; }
        if (ranked) { float dx = at; t.Add(new Bx { X = dx, Y = yy + 3, W = 4, H = 12, Sig = "dots", Draw = p => { for (int i = 0; i < 3; i++) p.Rect(0, i * 4, 2, 2, Olr.Second, 1); } }); T(t, dx + 10, yy, w - dx - 10, "Median of the league's " + Guards.Group(m.Part), 12, Mute); }
        string says = f.Reading ? "Reading the league's players" : f.Pool == null ? "No season figures of the league." : !f.Side.Ranked ? "No comparison with a league: this team isn't in yours." : !ranked ? "" : m.Mins < Fair ? $"No colours for less than {Fair} minutes." : $"Colours: how the figure would rank over a season among the league's {f.Pool.Count(m.Part)} {Guards.Group(m.Part)}.";
        if (says != "") { if (season || ranked) yy += 20; t.Add(new Bx { Y = yy, W = w, H = 34, Text = says, Size = 12, Ink = Mute, Wrap = true }); }
    }
    private const uint Second_ = Olr.Second;
}
