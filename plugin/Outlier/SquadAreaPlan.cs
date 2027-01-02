using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

// Key Findings' squad by area as the owner chose it on 1 Jan 2027 16:05 ("Build both as drawn", Fm Skin/datahub/deeper-v1/squad-by-area.png): where each player stands in every
// area of the data score among the league's players of their part of the team, and beside it every figure behind one of them, with all of those players as dots.
// Two drawings, as the second moves to where the press was (SquadArea.cs). No Unity or FM types (SquadAreaTests, tools/club-preview).
internal sealed class AreaMan
{
    public Named P = new(); public string Id = "", Place = "", Set, Part; public float Mins = float.NaN; public int? Score;      // Set: League.Template's short name, whose areas count
    // Own: the short name of FM's position where another was chosen; As: what there is to choose from (PlayAsRule), Mask: what it is now
    public string Own = ""; public int Mask; public List<PlayAsRule.Choice> As = new(); public bool Can => As.Count > 1; public bool Chosen => Own != "";
    public float[] Row; public int[] Ranks; public List<(ScoreRule.Area Area, int Share, int Score)> Areas;                    // none: too few minutes, or the league isn't read
    public int At(ScoreRule.Area a) { if (Areas != null) foreach (var q in Areas) if (q.Area == a) return q.Score; return -1; }
    public readonly Dictionary<ScoreRule.Area, int> Beside = new();      // where they stand in the areas their data score leaves out
}

internal sealed class AreaFacts { public PeerPool Pool; public readonly List<AreaMan> Men = new(); public string Man = ""; public uint Ink = Olr.Gold; public int Least = 300; }

internal static class SquadAreaPlan
{
    private static readonly (ScoreRule.Area A, string Name)[] Outfield =
    {
        (ScoreRule.Area.Finishing, "Finishing"), (ScoreRule.Area.Creating, "Creating"), (ScoreRule.Area.Crossing, "Crossing"), (ScoreRule.Area.Passing, "Passing"), (ScoreRule.Area.Ball, "Ball carrying"),
        (ScoreRule.Area.Running, "Pressing"), (ScoreRule.Area.Winning, "Winning the ball"), (ScoreRule.Area.Box, "Defending the box"), (ScoreRule.Area.Air, "In the air"),
    };
    private static readonly (ScoreRule.Area A, string Name)[] Keeper =
    {
        (ScoreRule.Area.Stopping, "Shot stopping"), (ScoreRule.Area.WithBall, "Distribution"), (ScoreRule.Area.Reliable, "Reliability"), (ScoreRule.Area.Handling, "Handling"), (ScoreRule.Area.Out, "Preventing goals"), (ScoreRule.Area.Line, "Sweeping"),
    };
    // Where they stand in the areas that don't count for their position, for the list: an empty place read as a figure that was missing (the owner, 2 Jan 2027: "Why are attributes missing?")
    internal static void Rest(PeerPool pool, AreaMan m)
    {
        m.Beside.Clear(); if (m.Areas == null || m.Part == "GK") return; foreach (var (a, _) in Outfield) if (!m.Areas.Exists(q => q.Area == a) && pool.In(m.Part, m.Ranks, m.Mins, a) is >= 0 and var v) m.Beside[a] = v;
    }
    internal const string KeyScore = "Player score (0 = lowest, 50 = median, 100 = best)", KeyFaded = "Faded: doesn't count towards the data score";
    internal static string Called(ScoreRule.Area a) { foreach (var q in Outfield) if (q.A == a) return q.Name; foreach (var q in Keeper) if (q.A == a) return q.Name; return ScoreRule.Names[(int)a]; }
    internal static readonly string[] Order = { "GK", "DEF", "MID", "ATT" };      // as FM has them (owner 2 Jan 2027, on 0.59.2: "Why are goalkeepers at the end?")

    // What each figure of the data score is called, and how it is written: 'n' one place, 'g' two, 'p' a share of a hundred, '+' over or under
    internal static readonly Dictionary<string, (string Name, char How)> Figure = new()
    {
        ["npxG"] = ("Expected goals, no penalties", 'g'), ["G"] = ("Goals", 'g'), ["Sh"] = ("Shots", 'n'), ["SoT%"] = ("Shots on target", 'p'), ["xG/Sh"] = ("Expected goals a shot", 'g'), ["G-xG"] = ("Goals over expected", '+'),
        ["xA"] = ("Expected assists", 'g'), ["OKP"] = ("Key passes, open play", 'n'), ["CC"] = ("Chances created", 'g'), ["Ast"] = ("Assists", 'g'), ["Cr"] = ("Crosses completed", 'n'), ["Cr%"] = ("Cross completion", 'p'),
        ["Prog"] = ("Progressive passes", 'n'), ["Pas%"] = ("Pass completion", 'p'), ["Pas"] = ("Passes completed", 'n'), ["Drb"] = ("Dribbles", 'n'), ["Lost"] = ("Possession lost", 'n'), ["FW"] = ("Fouls won", 'n'),
        ["Press"] = ("Pressures", 'n'), ["Press%"] = ("Pressing success", 'p'), ["Spr"] = ("Sprints", 'n'), ["Dist"] = ("Distance, km", 'n'), ["Tck"] = ("Tackles won", 'n'), ["Tck%"] = ("Tackle success", 'p'), ["Int"] = ("Interceptions", 'n'),
        ["PossW"] = ("Balls won back", 'n'), ["KTck"] = ("Key tackles", 'g'), ["Clr"] = ("Clearances", 'n'), ["Blk"] = ("Blocks", 'g'), ["Hdr"] = ("Headers won", 'n'), ["Hdr%"] = ("Header success", 'p'), ["KHdr"] = ("Key headers", 'g'),
        ["Mis"] = ("Mistakes for goals", 'g'), ["Fls"] = ("Fouls", 'n'), ["Cards"] = ("Cards, a red as three", 'g'), ["xGP"] = ("Goals prevented", '+'), ["Sv+"] = ("Saves over expected", '%'), ["Sv%"] = ("Shots saved", 'p'),
        ["Held%"] = ("Saves held", 'p'), ["Con"] = ("Goals conceded", 'g'), ["CS"] = ("Clean sheets", 'g'),
    };
    internal static string Said(double v, char how)
    {
        if (double.IsNaN(v) || double.IsInfinity(v)) return "-";
        string s = how switch { 'g' => v.ToString("0.00", Inv), 'p' => (v is > 0 and <= 1 ? v * 100 : v).ToString("0", Inv) + "%", '%' => v.ToString("+0.0;-0.0;0.0", Inv) + "%", '+' => v.ToString("+0.00;-0.00;0.00", Inv), _ => v.ToString("0.0", Inv) };
        return s;
    }

    internal static List<(string Part, List<AreaMan> Men)> Parts(AreaFacts f)
    {
        var l = Order.Select(k => (k, f.Men.Where(m => m.Part == k).OrderBy(m => Array.IndexOf(Sets, m.Set)).ThenByDescending(m => m.Score ?? -1).ToList())).Where(p => p.Item2.Count > 0).ToList();
        var rest = f.Men.Where(m => m.Part == null).ToList(); if (rest.Count > 0) l.Add((null, rest)); return l;
    }
    private static readonly string[] Sets = { "GK", "CB", "FB", "DM", "CM", "AM", "W", "ST" };
    // Who is looked at first: the best data score
    internal static AreaMan Chosen(AreaFacts f) => f.Men.Find(m => m.Id == f.Man && m.Areas != null) ?? f.Men.Where(m => m.Areas != null).OrderByDescending(m => m.Score ?? -1).FirstOrDefault();

    // ---- where things stand ---------------------------------------------------------------------------------------------------

    internal const float HeadRow = 34; private const float PartH = 34, RowH = 38, FootH = 10; internal const float LineH = RowH;
    // Where a player's position stands in the list, for the menu under it
    internal static float PlaceAt(AreaMan m, float w) { var c = new Cols_(w); float pw = Wide(m.Place, 12) + 6 + (w >= 1180 ? 12 : 0), room = c.Name - 12 - pw; return 2 + 26 + 8 + FaceIcon + 5 + Math.Min(room - 55, Full(Fitted(m.P.Name, room - 55, 13, true, true), 13, true)) + 2; }
    internal static (float Table, float Man) Widths(float w) { float man = Math.Clamp((float)Math.Floor(w * 0.3f), 400, 600); return (w - man - 52, man); }

    private readonly struct Cols_
    {
        public readonly float Name, Score, From, Each, Bar;
        public Cols_(float w) { bool wide = w >= 1180; Name = wide ? 270 : 218; Score = wide ? 86 : 64; From = Name + Score; Each = (w - From) / Outfield.Length; Bar = Each - (wide ? 22 : 12); }
    }
    private static void Top(Bx t, float x, float n, string s, uint ink = Mute)
    {
        int cut = s.LastIndexOf(' '), first = s.IndexOf(' '); if (first >= 0 && Math.Abs(first - s.Length / 2f) < Math.Abs(cut - s.Length / 2f)) cut = first; if (Wide(s, 11) <= n + 4 || cut < 0) { T(t, x, 14, n + 8, s, 11, ink); return; }
        T(t, x, 1, n + 8, s[..cut], 11, ink); T(t, x, 14, n + 8, s[(cut + 1)..], 11, ink);
    }
    // The areas that have a column: those somebody of these has a figure in. FM gives nobody's mistakes or saves held (log of 0.59.2), which left two of the goalkeepers' empty
    internal static (ScoreRule.Area A, string Name)[] Columns(AreaFacts f, bool keepers)
    {
        var all = keepers ? Keeper : Outfield; var men = f?.Men.Where(m => m.Areas != null && m.Part == "GK" == keepers).ToList(); return !keepers || men == null || men.Count == 0 ? all : all.Where(a => men.Exists(m => m.At(a.A) >= 0)).ToArray();
    }
    // How far down the goalkeepers' columns are the ones in view: to where the next part's names go under the heads. Less than nothing: there are no goalkeepers
    internal static float Turn(AreaFacts f, Bx table) => Parts(f) is { Count: > 1 } p && p[0].Part == "GK" && table.Kids.Find(b => b.Key == "part" + p[1].Part) is { } next ? next.Y : Parts(f) is { Count: 1 } one && one[0].Part == "GK" ? float.MaxValue : -1;
    private static void Names(Bx t, Cols_ c, (ScoreRule.Area A, string Name)[] areas) { for (int i = 0; i < areas.Length; i++) Top(t, c.From + i * c.Each, c.Bar, areas[i].Name); }
    internal static Bx Heads(float w, string key = "heads", (ScoreRule.Area A, string Name)[] areas = null)
    {
        var c = new Cols_(w); var t = new Bx { Key = key, W = w, H = HeadRow }; Top(t, 0, 120, "Player"); bool by = c.Score >= Wide("by position", 11) + 12; T(t, c.Name, by ? 1 : 14, c.Score, "Data score", 11, Mute); if (by) T(t, c.Name, 14, c.Score, "by position", 11, Mute);
        Names(t, c, areas ?? Outfield); Hair(t, 0, HeadRow - 1, w, 0.14f); return t;
    }

    internal static Bx Table(AreaFacts f, float w)
    {
        var parts = Parts(f); var c = new Cols_(w); float y = 0; var him = Chosen(f); var page = new Bx { W = w, Pick = him == null ? "" : "man:" + him.Id }; bool keepers = parts.Count > 0 && parts[0].Part == "GK"; var theirs = Columns(f, true); page.Add(Heads(w, areas: keepers ? theirs : null)); y = HeadRow;
        foreach (var (part, men) in parts)
        {
            var g = page.Add(new Bx { Key = "part" + part, Y = y, W = w, H = PartH }); string name = part == null ? "Others" : Guards.Group(part); name = char.ToUpperInvariant(name[0]) + name[1..]; float nw = Wide(name, 13, true) + 8; T(g, 0, 10, nw, name, 13, Head, true);
            int n = part == null ? 0 : f.Pool?.Count(part) ?? 0; if (n > 0) T(g, nw + 2, 11, 220, $"against {n} {Guards.Group(part)}", 12, Mute);
            if (keepers && parts.Count > 1 && part == parts[1].Part) Names(g, c, Outfield);
            y += PartH;
            foreach (var m in men) { Line_(page, m, part == "GK" ? theirs : Outfield, c, y, w); y += RowH; }
        }
        var foot = page.Add(new Bx { Key = "foot", Y = y, W = w, H = FootH }); Hair(foot, 0, 0, w, 0.14f); page.H = y + FootH; return page;
    }

    // A player's position, and where there is a choice what a press on it opens: a small arrow beside it, and in the heading's colour once it isn't FM's
    private static void Spot(Bx on, float x, float mid, float w, float h, AreaMan m, float size, bool arrow, string act, uint ink)
    {
        if (m.Chosen) ink = Head; if (!m.Can) { T(on, x, mid - size * 0.7f, w, m.Place, size, ink); return; }
        var b = on.Add(new Bx { X = x - 4, Y = mid - h / 2, W = w + 8, H = h, Do = act, Hand = true }); T(b, 4, h / 2 - size * 0.7f, w, m.Place, size, ink);
        if (m.Chosen) { b.TipTitle = "Compared as " + As(m.Set); b.Tip = new() { ("Position in FM", m.Own) }; }
        if (arrow) b.Add(new Bx { X = 4 + Wide(m.Place, size) + 3, Y = h / 2 - 4, W = 10, H = 8, Sig = "arrow" + ink.ToString("X"), Draw = p => p.Path(new float[] { 1.5f, 2.5f, 5, 6, 8.5f, 2.5f }, ink, 1, 1.5f) });
    }
    private static string As(string set) => Guards.Group(set, 1) is var s && s != "" ? (s[0] is 'a' or 'e' or 'i' or 'o' ? "an " : "a ") + s : "";

    // ---- the menu of positions (the owner, 2 Jan 2027: "recategorise players where they can fit multiple positions") ------------------------------------------------

    internal const float MenuW = 268; private const float MenuRow = 30, MenuTop = 40, MenuGap = 27;
    internal static float MenuH(AreaMan m) => MenuTop + m.As.Count * MenuRow + (m.As.Exists(c => !c.Fits) && m.As.Exists(c => c.Fits) ? MenuGap : 0) + 6;
    // w, h: all that can be pressed to put it away; x, y: where it stands
    internal static Bx Menu(AreaMan m, float w, float h, float x, float y)
    {
        float mh = MenuH(m); x = Math.Clamp(x, 0, Math.Max(0, w - MenuW)); y = Math.Clamp(y, 0, Math.Max(0, h - mh));
        float all = Math.Max(h, mh); var page = new Bx { Key = "menu", W = w, H = all, Do = "asclose" }; var b = page.Add(new Bx { X = x, Y = y, W = MenuW, H = mh, Fill = Olr.Bar, Edge = Olr.EdgeStrong, Round = 6, Solid = true });
        T(b, 14, 10, MenuW - 28, "Compare as", 13, Head, true); Hair(b, 0, MenuTop - 5, MenuW - 2, 0.12f); float cy = MenuTop - 1; bool rest = false;
        foreach (var c in m.As)
        {
            if (!c.Fits && !rest) { rest = true; if (m.As.Exists(q => q.Fits)) { Hair(b, 0, cy + 3, MenuW - 2, 0.12f); T(b, 14, cy + 8, MenuW - 28, "Other positions", 11, Mute); cy += MenuGap; } }
            bool on = c.Mask == m.Mask || c.Short == m.Set; var r = b.Add(new Bx { X = 4, Y = cy, W = MenuW - 10, H = MenuRow, Round = 4, Do = on ? "asclose" : $"as:{m.Id}>{c.Mask}", Lit = true, Fill = on ? Olr.Action : null }); cy += MenuRow;
            string at = Posn.Of(c.Mask)?.Key ?? ""; bool fms = c == m.As[0]; string note = fms ? "FM's position" : ""; float nw = note == "" ? 0 : Wide(note, 11) + 4;
            T(r, 10, 6, 130, c.Name, 13, on ? White : c.Fits ? Txt : Soft, on); if (nw > 0) T(r, MenuW - 10 - 44 - nw, 7.5f, nw, note, 11, on ? Txt : Mute, false, 1); T(r, MenuW - 10 - 44, 6.5f, 34, at, 12, on ? White : Mute, false, 1);
        }
        return page;
    }

    private const double Fade = 0.6;      // of a figure that doesn't count: still to be read
    private static void Line_(Bx page, AreaMan m, (ScoreRule.Area A, string Name)[] areas, Cols_ c, float y, float w)
    {
        bool can = m.Areas != null; var r = page.Add(new Bx { Key = "man" + m.Id, Y = y, W = w, H = RowH, Pick = "man:" + m.Id, Do = can ? "man:" + m.Id : null, Lit = can }); float mid = RowH / 2; Hair(r, 0, 0, w);
        bool arrow = m.Can && w >= 1180; float pw = m.Place == "" ? 0 : Wide(m.Place, 12) + 6 + (arrow ? 12 : 0), room = c.Name - 12 - pw; Player(r, 2, mid, room, m.P, 26, 13, true); float used = 2 + 26 + 8 + FaceIcon + 5 + Math.Min(room - 55, Full(Fitted(m.P.Name, room - 55, 13, true, true), 13, true));
        Spot(r, used + 6, mid, pw, RowH, m, 12, arrow, "as:" + m.Id, Mute);
        if (!can) { T(r, c.Name, mid - 8.4f, w - c.Name, float.IsNaN(m.Mins) || m.Mins < 1 ? "No minutes this season" : $"{m.Mins:0} minutes: not rated", 12, Olr.Dim); return; }
        var sc = r.Add(new Bx { X = c.Name - 6, W = 44, H = RowH, Do = "man:" + m.Id, Lit = true }); T(sc, 6, mid - 10.5f, 38, m.Score?.ToString(Inv) ?? "-", 15, m.Score is { } s ? Scale.Band(s) : Mute, true);
        if (m.Score is { } beat) { sc.TipTitle = "Data score"; sc.Tip = new() { ($"Beats, of the league's {Guards.Group(m.Set)}", "about " + beat + "%") }; } var bars = new List<(float X, float On, uint Ink)>();
        for (int i = 0; i < areas.Length; i++)
        {
            float x = c.From + i * c.Each; int v = m.At(areas[i].A); bool counts = v >= 0; if (!counts) v = m.Beside.GetValueOrDefault(areas[i].A, -1); if (v < 0) { T(r, x, mid - 9.1f, 20, "-", 13, Olr.Dim); continue; }
            uint ink = counts ? Scale.Band(v) : Theme.Mix(Scale.Band(v), Olr.Dim, Fade); T(r, x, mid - 16, c.Bar, v.ToString(Inv), 13, ink, counts); bars.Add((x, v / 100f, ink));
        }
        float bw = c.Bar; r.Add(new Bx { W = w, H = RowH, Sig = bw.ToString("0", Inv) + "|" + string.Join("|", bars.Select(b => $"{b.X:0}/{b.On:0.00}/{b.Ink:X}")), Draw = p =>
        {
            foreach (var b in bars) p.Rect(b.X, 26, bw, 3, Olr.Rule, 1); foreach (var b in bars) p.Rect(b.X, 26, Math.Max(2, bw * b.On), 3, b.Ink, 1); foreach (var b in bars) p.Rect(b.X + bw / 2 - 1, 23, 2, 9, Soft, 1);
        } });
    }

    // ---- one player -----------------------------------------------------------------------------------------------------------

    internal static Bx Man(AreaFacts f, AreaMan m, float w)
    {
        var page = new Bx { W = w, H = 80 }; if (m?.Areas == null) { T(page.Add(new Bx { Key = "head", W = w, H = 60 }), 0, 8, w, $"Nobody has {f.Least} minutes yet", 13, Mute); return page; } var rows = f.Pool?.Rows(m.Part); string part = Guards.Group(m.Part), one = Guards.Group(m.Part, 1);
        var t = page.Add(new Bx { Key = "head", W = w, H = 82 }); string score = m.Score?.ToString(Inv) ?? "-"; float sw = Wide(score, 32, true); t.Add(new Bx { Y = 2, W = 48, H = 48, Face = m.P });
        Player(t, 60, 15, w - 60 - sw - 12, m.P, 0, 18, true, White); float px = 60; if (m.Place != "") { float pw = Wide(m.Place, 13) + 6 + (m.Can ? 12 : 0); Spot(t, px, 38, pw, 22, m, 13, m.Can, "ashead:" + m.Id, Soft); px += pw + 4; }
        string sub = (m.Chosen ? "FM: " + m.Own + ", " : "") + $"{m.Mins:0} minutes"; T(t, px, 29, w - px - sw - 12, Wide(sub + ", all competitions", 13) <= w - px - sw - 12 ? sub + ", all competitions" : sub, 13, Soft); T(t, w - sw, 4, sw, score, 32, m.Score is { } q ? Scale.Band(q) : Mute, true, 1);
        float name = Math.Min(200, w * 0.36f), fig = 56, beat = 56, sx = name + fig + 6, sn = w - sx - beat;
        T(t, name, 62, fig, "Per 90", 11, Mute); T(t, sx, 62, sn, Wide($"Every {one} of the league", 11) > sn ? "Every " + one : $"Every {one} of the league", 11, Mute, false, 0); T(t, w - 70, 62, 70, "Beats, %", 11, Mute, false, 1);
        float y = 84, rh = 24; var p = m.Ranks;
        foreach (var (a, _, at) in m.Areas)
        {
            var figs = Enumerable.Range(0, ScoreRule.Figs.Length).Where(i => ScoreRule.Figs[i].In == a && p[i] >= 0).ToList(); if (at < 0 || figs.Count == 0) continue;
            var b = page.Add(new Bx { Key = "area" + (int)a, Y = y, W = w, H = 30 + figs.Count * rh }); T(b, 0, 8, w - 60, Called(a), 13, Head, true); T(b, w - beat, 8, beat, at.ToString(Inv), 13, Scale.Band(at), true, 1); float yy = 30;
            foreach (int i in figs)
            {
                var g = ScoreRule.Figs[i]; var (said, how) = Figure.TryGetValue(g.Key, out var z) ? z : (g.Key, 'g'); float v = g.Of(m.Row), half = rh / 2; var r = b.Add(new Bx { Y = yy, W = w, H = rh, Do = "stat:" + i, Hand = true, Left = true }); yy += rh; Hair(r, 0, 0, w, 0.05f);
                T(r, 0, half - 8.4f, name, Fits(said, name), 12, Olr.Second); T(r, name, half - 9.1f, fig, Said(LastMatchMenPlan.Km(g.Key, v), how), 13, Txt, true); T(r, w - beat, half - 9.1f, beat, p[i].ToString(Inv), 13, Scale.Band(p[i]), true, 1);
                if (rows == null) continue;
                var all = rows.Select(q_ => g.Of(q_)).Where(x => !float.IsNaN(x) && !float.IsInfinity(x)).OrderBy(x => x).ToArray(); if (all.Length < Guards.TooFewPeers) continue;
                float lo = Math.Min(all[0], v), hi = Math.Max(all[^1], v); if (!(hi > lo)) continue; var mids = Guards.Middle(all); uint ink = f.Ink; bool less = g.Low;
                // the better end always on the right, as 100 is
                float X(float x) { float k = (x - lo) / (hi - lo); if (less) k = 1 - k; return 5 + k * (sn - 14); }
                var at_ = all.Select(X).ToArray(); float mine = X(v), middle = mids is { } md ? X((float)md.Mid) : -1;
                r.Add(new Bx { X = sx, W = sn - 4, H = rh, Sig = $"{m.Part}/{g.Key}/{all.Length}/{lo:0.000}/{hi:0.000}/{middle:0.0}/{mine:0.0}/{ink:X}", Draw = pen =>
                {
                    for (int k = 0; k < at_.Length; k++) pen.Rect(at_[k] - 1.25f, half - 1.25f + (k % 3 - 1) * 3.2f, 2.5f, 2.5f, Olr.Dim, 1);
                    if (middle >= 0) for (float d = 3; d < rh - 3; d += 4) pen.Rect(middle - 1, d, 2, 2, Olr.Second, 1);
                    pen.Disc(mine, half, 4.5f, ink, 1);
                } });
                r.TipTitle = said; r.Tip = new() { (m.P.Name, Said(LastMatchMenPlan.Km(g.Key, v), how)) }; if (mids is { } mm) { r.Tip.Add(("Median", Said(LastMatchMenPlan.Km(g.Key, mm.Mid), how))); r.Tip.Add(("Mean", Said(LastMatchMenPlan.Km(g.Key, mm.Mean), how))); } r.Tip.Add(($"Beats, of the league's {part}", p[i] + "%"));
            }
            y += b.H + 2;
        }
        var foot = page.Add(new Bx { Key = "foot", Y = y + 2, W = w, H = 30 }); Hair(foot, 0, 0, w, 0.14f); string who = Fitted(m.P.Name, 160, 12); float dx = Wide(who, 12) + 36; uint dot = f.Ink;
        foot.Add(new Bx { X = 0, Y = 9, W = 12, H = 12, Sig = "dot" + dot.ToString("X"), Draw = pen => pen.Disc(6, 6, 4.5f, dot, 1) }); T(foot, 18, 7, dx, who, 12, Mute); foot.Add(new Bx { X = dx, Y = 9, W = 4, H = 12, Sig = "dots", Draw = pen => { for (int i = 0; i < 3; i++) pen.Rect(0, i * 4, 2, 2, Olr.Second, 1); } });
        float mw = Wide("Median " + one, 12) + 4; T(foot, dx + 10, 7, mw, "Median " + one, 12, Mute); T(foot, dx + 10 + mw, 7, w - dx - 10 - mw, "Better to the right", 12, Mute, false, 1); page.H = y + 34; return page;
    }
    // The player at the right while the top of their own part is above the view: who the figures are of is always said
    internal static Bx ManBar(AreaMan m, float w)
    {
        var t = new Bx { Key = "manbar", W = w, H = HeadRow }; if (m?.Areas == null) { T(t, 0, 8, w, "", 12, Mute); return t; } string score = m.Score?.ToString(Inv) ?? "-"; float sw = Wide(score, 18, true), pw = m.Place == "" ? 0 : Wide(m.Place, 12) + 6, room = w - sw - 16 - pw;
        Player(t, 0, 16, room, m.P, 24, 14, true, White); float used = 24 + 8 + FaceIcon + 5 + Math.Min(room - 53, Full(Fitted(m.P.Name, room - 53, 14, true, true), 14, true));
        T(t, used + 6, 16 - 8.4f, pw, m.Place, 12, Mute); T(t, w - sw, 4, sw, score, 18, m.Score is { } q ? Scale.Band(q) : Mute, true, 1); Hair(t, 0, HeadRow - 1, w, 0.14f); return t;
    }

    // ---- no line half under the heads that stay in view (the owner on 0.56.0: "Some players can end up cut off.") ----------------------------------

    // Where the lines of the table begin, a part's heading too
    internal static float[] Edges(Bx table) => table.Kids.Where(b => b.Key != null && (b.Key.StartsWith("man", StringComparison.Ordinal) || b.Key.StartsWith("part", StringComparison.Ordinal))).Select(b => b.Y).ToArray();
    // How far to go on so that a line begins just under the heads. over: how much of the table is above the view; way: where it was going, so that it never goes back
    internal static float Settle(float[] edges, float over, int way)
    {
        if (edges.Length == 0 || over <= 0 || over + HeadRow >= edges[^1]) return 0; float at = over + HeadRow, best = 0, least = float.MaxValue;
        foreach (float e in edges) { float d = e - at; if (Math.Abs(d) < 0.5f) return 0; if (way > 0 ? d > 0 : way < 0 ? d < 0 : true) if (Math.Abs(d) < least) { least = Math.Abs(d); best = d; } }
        return over + best < 0 ? 0 : best;
    }
    // What is left free under the table so that it stands so at the very end as well. most: how much of the table is above the view there
    internal static float Foot(float[] edges, float most) { if (most <= 0) return 0; foreach (float e in edges) if (e >= most + HeadRow - 0.5f) return Math.Max(0, e - most - HeadRow); return 0; }

    private static string Fits(string s, float w) => Wide(s, 12) <= w ? s : s.Replace("Expected goals, no penalties", "xG, no penalties").Replace("Expected goals a shot", "xG a shot");
}
