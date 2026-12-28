using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Outlier;

// 0.10.5 (WTS idea 18): the figures and words of "How they line up" on a team report's Overview (OppShape.cs draws it),
// from FM's own formation analysis of that team this season (the lists FM's Formation Analysis tab shows under
// "Formations Used"): their shapes with the ball (minutes, starts, clear-cut chances created) and without it (clear-cut
// chances against them). No game types here (tests).
internal static class OppPlan
{
    internal const float MinMinutes = 90f;   // as Formations.cs: a shape needs 90 minutes before its rate is judged

    internal sealed class Shape
    {
        public string Name = "";
        public float Min = float.NaN, Starts = float.NaN, Ccc = float.NaN;
        public float Share;   // of the list's minutes (0-1)
        public float Per90 => Min > 0 && !float.IsNaN(Ccc) ? Ccc * 90f / Min : float.NaN;
        public bool Rated => Min >= MinMinutes && !float.IsNaN(Ccc);
    }

    // The shapes with minutes, most minutes first, each with its share of the list's minutes.
    internal static List<Shape> Order(IEnumerable<Shape> shapes)
    {
        var l = shapes.Where(s => s != null && s.Name != "" && s.Min > 0).ToList();
        float all = l.Sum(s => s.Min);
        foreach (var s in l) s.Share = all > 0 ? s.Min / all : 0;
        l.Sort((a, b) => b.Min != a.Min ? b.Min.CompareTo(a.Min) : string.CompareOrdinal(a.Name, b.Name));
        return l;
    }

    // v2 (0.10.18, opposition.py): the free column right of every tile, from the top tile's top to the lowest tile's foot, in
    // the grid's units. It starts one of the grid's gaps (between two tiles side by side: 15.75 at 21:9) after the tiles'
    // right end and ends at the grid's width less its margin (its first tile's left), so it lines up with FM's cells.
    // Null when narrower than minWidth or lower than minHeight (16:9: FM's 20 columns are all taken).
    internal static (float X, float Y, float W, float H)? FreeColumn(List<(float X, float Y, float W, float H)> tiles, float width, float minWidth, float minHeight)
    {
        if (tiles == null || tiles.Count == 0 || float.IsNaN(width)) return null;
        float margin = Math.Max(0f, tiles.Min(t => t.X));
        float gap = float.MaxValue;
        foreach (var a in tiles)
            foreach (var b in tiles)
            {
                float g = b.X - (a.X + a.W);
                if (g > 0.5f && g < gap && b.Y < a.Y + a.H - 1f && b.Y + b.H > a.Y + 1f) gap = g;
            }
        if (gap > 60f) gap = margin;
        float x = tiles.Max(t => t.X + t.W) + gap, y = tiles.Min(t => t.Y), h = tiles.Max(t => t.Y + t.H) - y;
        float w = width - margin - x;
        if (w < minWidth || h < minHeight) return null;
        return (x, y, w, h);
    }

    // The first of FM's layers over the grid with a free column right of the tiles. layers: the grid's ancestors, nearest
    // first: where the grid stands in each, and how wide it is. FM's grid and its
    // scroll view may be only as wide as the grid's columns (0.10.20: 1648 of the page's 2061), so the nearest is not
    // always the page; one that also holds the side list starts left of the page, and its margin then takes the room away.
    internal static (int Layer, float X, float Y, float W, float H)? FreeLayer(List<(float X, float Y, float W, float H)> tiles, List<(float X, float Y, float W)> layers, float minWidth, float minHeight)
    {
        if (tiles == null || layers == null) return null;
        for (int i = 0; i < layers.Count; i++)
        {
            var l = layers[i];
            if (float.IsNaN(l.X) || float.IsNaN(l.Y) || float.IsNaN(l.W)) continue;
            var f = FreeColumn(tiles.Select(t => (t.X + l.X, t.Y + l.Y, t.W, t.H)).ToList(), l.W, minWidth, minHeight);
            if (f != null) return (i, f.Value.X, f.Value.Y, f.Value.W, f.Value.H);
        }
        return null;
    }

    // ---- "How they might line up": FM's expected eleven on a pitch, attacking upwards ---------------------------------------
    // Each man is a disc (Disc across) with his name under it and his position under that: the block reaches DiscUp above
    // the disc's centre and DiscDown below it. The lines stand one Step apart from the strikers at the top (Top) to the
    // keeper, so no two blocks of neighbouring lines meet; the wide men of a line stand a little higher (Lift), wing-backs
    // with the defensive midfielders. Across: one in the middle of a line where FM has him (left or right of it, or in it),
    // two or three spread, the wide men near the touchlines.
    // 0.10.23 (owner 23 Dec 00:17 on 0.10.22: "Cleaner, player hovers needed, key players highlighted"): a man is his
    // picture, Disc across (a key man's ring Ring outside it), with FM's hover icon beside it and his name under it; a key
    // man has what he leads their side in under his name. No position letters: the pitch says it, and the tooltip.
    // In FM's font (tools/page-sim/tiles opp_check.py "lineup") the name at 12 bold is 18.4 high and the figure at 11 is
    // 17.7, tucked Tuck up into the name's line (FM's lines are half as high again as the letters).
    internal const float Disc = 28f, Ring = 2f, DiscUp = Disc / 2 + Ring, WordsGap = 1f, Tuck = 6f, DiscDown = 45f, Top = 24f, Foot = 2f, MaxRoom = 108f;
    internal static float Block => DiscUp + DiscDown;
    // the lowest pitch whose lines are a block apart (no man's words meet the disc of the line under him)
    internal static float PitchNeed => Top + DiscDown + Foot + 5 * Block;

    // "How they might line up" as OppShape draws it, in UI units: the column's padding; the heights of the caption, the
    // shape line, the gap over the pitch, the doubts line, the rule, a table's heading row and rows, the gap between the
    // tables; the pitch's highest; the figures' columns (minutes, chances a 90); the shapes a table shows, fewer where the
    // pitch would be lower than PitchNeed
    internal static class Col
    {
        internal const float PadX = 14f, PadY = 12f, CapH = 20f, ShapeH = 22f, PitchTop = 8f, KeyH = 22f, RuleH = 15f,
            HeadH = 20f, RowH = 20f, TableGap = 8f, MaxPitch = 420f, MinCol = 66f, ChanceCol = 84f;
        internal const int Shown = 3;

        // the pitch's height in a column `height` high, and the shapes each table shows
        internal static (float Pitch, int Shown) Pitch(float height, bool doubts, int with, int without)
        {
            float inner = height - 2 * PadY - 2f;   // the border's 1 a side
            float above = CapH + ShapeH + PitchTop + (doubts ? KeyH : 0) + RuleH;
            int shown = Shown;
            float Of() => inner - above - (2 * HeadH + RowH * (Math.Clamp(with, 1, shown) + Math.Clamp(without, 1, shown)) + TableGap);
            float ph = Of();
            while (ph < PitchNeed && shown > 1) { shown--; ph = Of(); }
            return (Math.Min(MaxPitch, ph), shown);
        }
    }

    // What a side's key men lead it in: FM's top scorer, most assists and best average rating (its Notable Players tile's
    // three), each only where there is a figure yet. Is: the man of the eleven it is (-1: not in it, and not marked).
    internal enum Lead { Goals, Assists, Rating }

    // Under a key man's name, in one line of `width`: all he leads in, else shorter words, else the first of them (his
    // tooltip has all); at 11, or 10 before words are lost.
    internal static (string Text, float Size) Leads(IReadOnlyList<(Lead What, double Value)> of, float width)
    {
        if (of == null || of.Count == 0) return ("", 11f);
        string One((Lead What, double Value) l, bool brief) => l.What switch
        {
            Lead.Goals => $"{l.Value:0} {(brief ? "gls" : l.Value == 1 ? "goal" : "goals")}",
            Lead.Assists => $"{l.Value:0} {(brief ? "ast" : l.Value == 1 ? "assist" : "assists")}",
            _ => l.Value.ToString("0.00", CultureInfo.InvariantCulture) + (brief ? "" : " rating"),
        };
        string All(bool brief) => string.Join(", ", of.Select(l => One(l, brief)));
        return Fit(width, All(false), All(true), One(of[0], false), One(of[0], true));
    }

    // ---- what each of the others leads them in, or his own best (owner 23 Dec 00:29: "Show what each player leads in, with
    // the key players highlighted for note") -------------------------------------------------------------------------------
    // From Outlier's own measures (League.Measures, a 90 minutes): "Most tackles" where nobody in the team with enough
    // minutes does more of it; a man who leads them in nothing has the measure he stands highest in among his position's
    // players in the league ("Tackles 91st", the percentile); one with too few minutes has his minutes.

    // a man of the team: his figures (one a measure), what his position weighs (League.Template.W; null: no position), his minutes
    internal sealed class Rated { public float[] V; public int[] W; public bool Keeper; public int Mins; }
    internal const int LeadMinutes = 300, LeadOthers = 3;   // League.MinMinutes; how many he must be ahead of

    // The measures man `who` is first of the team in: what his position weighs most first, then the clearer lead. volume: for
    // a success rate the measure that says of how many (-1: not a rate): a rate of under one a 90 leads nobody. What only
    // keepers are judged by is left out: a team has two or three of them.
    internal static List<int> Tops(int who, IReadOnlyList<Rated> team, IReadOnlyList<int> volume)
    {
        static bool Is(float x) => !float.IsNaN(x) && !float.IsInfinity(x);
        bool Counts(Rated r, int i) => r.W != null && r.Mins >= LeadMinutes && Is(r.V[i]) && (volume[i] < 0 || Is(r.V[volume[i]]) && r.V[volume[i]] >= 1f);
        var me = team[who];
        var o = new List<(int I, float By)>();
        for (int i = 0; i < volume.Count; i++)
        {
            if (!Counts(me, i) || !(me.V[i] > 0)) continue;
            bool outfield = false; int others = 0; float next = 0;
            for (int j = 0; j < team.Count; j++)
            {
                var r = team[j];
                outfield |= !r.Keeper && r.W != null && r.W[i] > 0;
                if (j == who || !Counts(r, i)) continue;
                others++;
                next = Math.Max(next, r.V[i]);
            }
            if (outfield && others >= LeadOthers && me.V[i] > next) o.Add((i, next > 0 ? me.V[i] / next : float.MaxValue));
        }
        return o.OrderByDescending(x => me.W[x.I]).ThenByDescending(x => x.By).ThenBy(x => x.I).Select(x => x.I).ToList();
    }

    // The measure he stands highest in among his position's (-1: no percentile in any); level ones: what the position weighs
    // more. As the club page's "Best at".
    internal static (int I, int Pct) Best(IReadOnlyList<int> w, IReadOnlyList<int?> pct)
    {
        int best = -1, bp = 0;
        for (int i = 0; i < w.Count; i++)
            if (w[i] > 0 && pct[i] is { } p && (best < 0 || p > bp || p == bp && w[i] > w[best])) { best = i; bp = p; }
        return (best, bp);
    }

    internal static string Nth(int n) => n.ToString(CultureInfo.InvariantCulture)
        + (n % 100 is >= 11 and <= 13 ? "th" : (n % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" });

    // a measure (League.Measure.Key) in the words under a man: who leads in it, in full and in short; his own best, in full
    // and in short. The tooltip has the whole of it.
    internal static readonly Dictionary<string, (string Lead, string LeadShort, string Own, string OwnShort)> Words = new()
    {
        ["xG"] = ("Most xG", "Most xG", "xG", "xG"), ["Sh"] = ("Most shots", "Most shots", "Shots", "Shots"), ["xA"] = ("Most xA", "Most xA", "xA", "xA"),
        ["KP"] = ("Most key passes", "Most KP", "Key passes", "KP"), ["Cr"] = ("Most crosses", "Most crs", "Crosses", "Crs"),
        ["Prog"] = ("Most prog. passes", "Most prog.", "Prog. passes", "Prog."), ["Drb"] = ("Most dribbles", "Most drb", "Dribbles", "Drb"),
        ["Pas"] = ("Most passes", "Most pass.", "Passes", "Pass."), ["Pas%"] = ("Best pass %", "Best pas%", "Pass %", "Pas%"),
        ["Press"] = ("Most pressures", "Most press", "Pressures", "Press"), ["PossW"] = ("Most poss. won", "Most poss.", "Poss. won", "Poss."),
        ["Tck"] = ("Most tackles", "Most tck", "Tackles", "Tck"), ["Int"] = ("Most interceptions", "Most int.", "Interceptions", "Int."),
        ["Hdr"] = ("Most headers", "Most hdrs", "Headers won", "Hdrs"), ["Hdr%"] = ("Best header %", "Best hdr %", "Header %", "Hdr %"),
        ["xGP"] = ("Most xG prevented", "Most xGP", "xG prevented", "xGP"), ["Sv%"] = ("Best save %", "Best sv %", "Save %", "Sv %"),
        ["CS"] = ("Most clean sheets", "Most CS", "Clean sheets", "CS"),
        ["Held%"] = ("Best save-hold rate", "Best held", "Saves held", "Held"), ["Con"] = ("Fewest conceded", "Fewest in", "Goals against", "Conc."),
    };
    // a measure without words here takes League's own label
    internal static (string Lead, string LeadShort, string Own, string OwnShort) Say(string key, string label)
    {
        if (Words.TryGetValue(key ?? "", out var w)) return w;
        string l = (label.Contains('%') ? "Best " : "Most ") + label.ToLowerInvariant();
        return (l, l, label, label);
    }

    // The same with room for every word (the report's own page, 0.12): from the fullest wording to the shortest
    private static readonly Dictionary<string, (string Lead, string Own)> Fuller = new()
    {
        ["Prog"] = ("Most progressive passes", "Progressive passes"), ["PossW"] = ("Most possession won", "Possession won"), ["Hdr"] = ("Most headers won", "Headers won"),
    };
    internal static string[] LeadSaid(string key, string label)
    {
        var w = Say(key, label);
        return new[] { Fuller.TryGetValue(key ?? "", out var f) ? f.Lead : w.Lead, w.Lead, w.LeadShort }.Distinct().ToArray();
    }
    internal static string[] BestSaid(string key, string label, int pct)
    {
        var w = Say(key, label); string nth = " " + Nth(Math.Min(99, pct));
        return new[] { (Fuller.TryGetValue(key ?? "", out var f) ? f.Own : w.Own) + nth, w.Own + nth, w.OwnShort + nth }.Distinct().ToArray();
    }
    internal static string[] KeySaid(IReadOnlyList<(Lead What, double Value)> of) =>
        new[] { 1000f, 95f, 60f, 1f }.Select(w => Leads(of, w).Text).Where(t => t != "").Distinct().ToArray();

    // The line under a man in `width`: in full at 11, else at 10, else in short words
    internal static (string Text, float Size) LeadLine(string key, string label, float width) { var w = Say(key, label); return Fit(width, w.Lead, w.LeadShort); }
    internal static (string Text, float Size) BestLine(string key, string label, int pct, float width) { var w = Say(key, label); return Fit(width, $"{w.Own} {Nth(Math.Min(99, pct))}", $"{w.OwnShort} {Nth(Math.Min(99, pct))}"); }
    internal static (string Text, float Size) Fit(float width, params string[] said)
    {
        foreach (var t in said)
            foreach (float z in new[] { 11f, 10f })
                if (Sheet.Wide(t, z) <= width) return (t, z);
        return (said[^1], 10f);
    }

    // which man of the eleven a leader is: by FM's own link in the name, else by the name (-1: none, or no telling)
    internal static int Is(string raw, string name, IReadOnlyList<(string Raw, string Name)> men)
    {
        static string Link(string r)
        {
            int a = (r ?? "").IndexOf('\x01'), b = (r ?? "").IndexOf('\x02');
            return b > a + 1 && a >= 0 ? r.Substring(a + 1, b - a - 1) : "";
        }
        string link = Link(raw);
        if (link != "") for (int i = 0; i < men.Count; i++) if (Link(men[i].Raw) == link) return i;
        if (string.IsNullOrEmpty(name)) return -1;
        int at = -1;
        for (int i = 0; i < men.Count; i++)
        {
            if (men[i].Name != name || link != "" && Link(men[i].Raw) != "") continue;
            if (at >= 0) return -1;   // two of that name
            at = i;
        }
        return at;
    }

    internal sealed class Man
    {
        public float X, Y;      // the disc's centre, in the pitch's units
        public float LabelX;    // the middle of his words: X, or beside it where his name needs the room there
        public float Room;      // the width his words have
        public float Size;      // his name's size: all of it fits in Room at that
    }

    // the step between lines for a pitch h high: the strikers' disc Top down, the keeper's block Foot above the bottom
    internal static float Step(float h) => (h - Top - DiscDown - Foot) / 5f;

    // a line's level from the top (strikers 0 ... keeper 5), from Spots' lines (0 keeper ... 6 strikers; 2 wing-backs)
    private static readonly int[] Level = { 5, 4, 3, 3, 2, 1, 0 };
    private static readonly float[] Lift = { 0, 8, 6, 0, 6, 6, 0 };

    internal static List<Man> LineUp(IReadOnlyList<int> masks, float w, float h, IReadOnlyList<string> names = null)
    {
        int n = masks.Count;
        var men = new List<Man>(n);
        var line = new (int Row, int Side)[n];
        for (int i = 0; i < n; i++) { line[i] = Spots.Line(masks[i]); men.Add(new Man()); }
        float step = Step(h);
        bool wingBacks = line.Any(l => l.Row == 2);
        for (int row = 0; row <= 6; row++)
        {
            var all = Enumerable.Range(0, n).Where(i => line[i].Row == row).ToList();
            if (all.Count == 0) continue;
            // strikers are all of the middle (FM's left and right strikers are its two of a pair)
            var mid = all.Where(i => row == 6 || line[i].Side == 0).ToList();
            var wide = all.Where(i => row != 6 && line[i].Side != 0).ToList();
            float Key(int i) => row == 6 && line[i].Side != 0 ? line[i].Side : (masks[i] & Spots.LeftOf) != 0 ? -1 : (masks[i] & Spots.RightOf) != 0 ? 1 : 0;
            mid = mid.OrderBy(Key).ThenBy(i => i).ToList();
            int m = mid.Count;
            // a pair in midfield spreads wide where nobody else is out there (no wide midfielders, no wing-backs)
            float half = m == 2 ? (row == 6 ? 0.15f : row == 4 && wide.Count == 0 && !wingBacks ? 0.25f : 0.13f) : m == 3 ? (wide.Count > 0 ? 0.2f : 0.25f) : 0f;
            for (int k = 0; k < m; k++)
            {
                float x = m == 1 ? 0.5f + Key(mid[k]) * 0.13f : m <= 3 ? 0.5f - half + k * (2 * half / (m - 1)) : 0.15f + k * 0.7f / (m - 1);
                men[mid[k]].X = x * w;
                men[mid[k]].Y = Top + Level[row] * step;
            }
            foreach (var i in wide)
            {
                men[i].X = (0.5f + line[i].Side * (m >= 3 ? 0.4f : 0.39f)) * w;   // five abreast: evenly, so each has the same room
                men[i].Y = Top + Level[row] * step - (m >= 3 ? 0f : Lift[row]);   // and on their line, so names may use the room under a neighbour's picture
            }
        }
        // anyone FM gave no position: in the middle (the page shows no pitch unless all eleven have one)
        for (int i = 0; i < n; i++) if (line[i].Row < 0) { men[i].X = w / 2; men[i].Y = h / 2; }
        foreach (var m in men) m.X = Math.Min(m.X, w - IconEnd - 1f);   // his hover icon inside the pitch
        Write(men, w, names);
        return men;
    }

    // Where each man's words go, and how large his name. A name is never cut (owner 23 Dec 00:32: "names should never appear
    // cut off"): it takes the room its neighbours leave, to either side, and only then the names of that line are a little
    // smaller, each as large as still fits. Every man has room for the line under his name (LineRoom).
    private const float WordsTop = Disc / 2 + WordsGap, Between = 3f, IconHalf = 11f, IconEnd = Disc / 2 + 22f;
    internal const float NameMost = 12f, NameStep = 0.5f, LineRoom = 62f, NameLine = 18f;   // NameLine: a name's line whatever its size, so a row's lines stand level
    private static void Write(List<Man> men, float w, IReadOnlyList<string> names)
    {
        int n = men.Count;
        var lo = new float[n]; var hi = new float[n];
        // how far his words may reach: the pitch's edges, and any picture or hover icon that stands at their height
        for (int i = 0; i < n; i++)
        {
            lo[i] = 1f; hi[i] = w - 1f;
            for (int j = 0; j < n; j++)
            {
                if (j == i) continue;
                bool At(float half) => Math.Min(men[i].Y + DiscDown, men[j].Y + half) - Math.Max(men[i].Y + WordsTop, men[j].Y - half) > 1f;
                if (men[j].X > men[i].X) { if (At(DiscUp)) hi[i] = Math.Min(hi[i], men[j].X - DiscUp - 1f); }
                else if (At(IconHalf)) lo[i] = Math.Max(lo[i], men[j].X + IconEnd + 1f);
                else if (At(DiscUp)) lo[i] = Math.Max(lo[i], men[j].X + DiscUp + 1f);
            }
        }
        var left = Enumerable.Range(0, n).ToList();
        while (left.Count > 0)
        {
            // the men whose words are side by side
            var g = new List<int> { left[0] };
            left.RemoveAt(0);
            for (int k = 0; k < g.Count; k++)
                foreach (int j in left.Where(j => Math.Abs(men[j].Y - men[g[k]].Y) < DiscDown - WordsTop).ToList()) { g.Add(j); left.Remove(j); }
            Side(men, g.OrderBy(i => men[i].X).ToList(), lo, hi, names);
        }
    }

    // One line's words, from the left
    private static void Side(List<Man> men, List<int> g, float[] lo, float[] hi, IReadOnlyList<string> names)
    {
        int n = g.Count;
        var need = new float[n]; var first = new float[n]; var last = new float[n]; var c = new float[n];
        void Need(int k, float size)
        {
            men[g[k]].Size = size;
            need[k] = Math.Max(LineRoom, names != null && g[k] < names.Count ? Sheet.Wide(names[g[k]], size, true) : 0f);
        }
        float Apart(int k) => (need[k] + need[k + 1]) / 2 + Between;   // the middles of k and the next
        // the furthest left and right each may stand with the others beside him; false: no room for all
        bool Fits()
        {
            for (int k = 0; k < n; k++) first[k] = Math.Max(lo[g[k]] + need[k] / 2, k > 0 ? first[k - 1] + Apart(k - 1) : 0f);
            for (int k = n - 1; k >= 0; k--) last[k] = Math.Min(hi[g[k]] - need[k] / 2, k < n - 1 ? last[k + 1] - Apart(k) : float.MaxValue);
            for (int k = 0; k < n; k++) if (first[k] > last[k] + 0.01f) return false;
            return true;
        }
        float size = NameMost;
        for (int k = 0; k < n; k++) Need(k, size);
        while (!Fits() && size > 5f) { size -= NameStep; for (int k = 0; k < n; k++) Need(k, size); }
        for (bool more = size < NameMost; more;)
        {
            more = false;
            for (int k = 0; k < n; k++)
            {
                float was = men[g[k]].Size;
                if (was >= NameMost) continue;
                Need(k, was + NameStep);
                if (Fits()) more = true; else Need(k, was);
            }
        }
        Fits();
        // each under his man, two that would meet moved apart evenly
        for (int k = 0; k < n; k++) c[k] = Math.Clamp(men[g[k]].X, first[k], Math.Max(first[k], last[k]));
        for (int t = 0; t < 24; t++)
            for (int k = 0; k + 1 < n; k++)
            {
                float over = Apart(k) - (c[k + 1] - c[k]);
                if (over <= 0) continue;
                c[k] = Math.Clamp(c[k] - over / 2, first[k], Math.Max(first[k], last[k]));
                c[k + 1] = Math.Clamp(c[k + 1] + over / 2, first[k + 1], Math.Max(first[k + 1], last[k + 1]));
            }
        for (int k = 0; k < n; k++) c[k] = Math.Clamp(c[k], Math.Max(first[k], k > 0 ? c[k - 1] + Apart(k - 1) : 0f), Math.Max(Math.Max(first[k], last[k]), k > 0 ? c[k - 1] + Apart(k - 1) : 0f));
        // what is still free beside them is theirs too, half each (the line under the name)
        for (int k = 0; k < n; k++)
        {
            float half = Math.Min(MaxRoom / 2, Math.Min(c[k] - lo[g[k]], hi[g[k]] - c[k]));
            if (k > 0) half = Math.Min(half, need[k] / 2 + (c[k] - c[k - 1] - Apart(k - 1)) / 2);
            if (k + 1 < n) half = Math.Min(half, need[k] / 2 + (c[k + 1] - c[k] - Apart(k)) / 2);
            men[g[k]].LabelX = c[k];
            men[g[k]].Room = Math.Max(need[k], 2 * half);
        }
    }

    // "Doubtful: van de Beld (partially torn groin)": the eleven's doubts on one line at 12 (11 where needed), with what
    // is wrong where that fits, else the names alone, else how many. Empty when none.
    internal static (string Text, float Size) Doubts(List<(string Name, string Why)> men, float width)
    {
        if (men == null || men.Count == 0) return ("", 12f);
        string all = "Doubtful: " + string.Join(", ", men.Select(m => m.Why != "" ? $"{m.Name} ({m.Why})" : m.Name));
        string names = "Doubtful: " + string.Join(", ", men.Select(m => m.Name));
        foreach (var t in new[] { all, names })
            foreach (var z in new[] { 12f, 11f })
                if (t.Length * 0.6f * z <= width) return (t, z);
        return ($"Doubtful: {men.Count} of the eleven (marked)", 12f);
    }

    private static string Pc(float f) => Math.Round(f * 100).ToString("0", CultureInfo.InvariantCulture) + "%";
    internal static string Rate(float v) => float.IsNaN(v) ? "-" : v.ToString("0.00", CultureInfo.InvariantCulture);

    // In short, under the tables: what they mostly play with and without the ball, where they create most, where they
    // concede most. 0.10.13 (owner 21 Dec 23:56 on 0.10.12, "Not bad. Could be improved I think"; the sentences wrapped
    // inside a formation name, "least in 4-\n2-3-1 DM AM Wide"): one short point a line, each with its key on the left
    // (Key, Text), short enough for one line at 21:9 (OppShape shows each on one line, never wrapped).
    internal static List<(string Key, string Text)> Points(List<Shape> withBall, List<Shape> without)
    {
        var w = new List<(string, string)>();
        if (withBall.Count == 0 && without.Count == 0) { w.Add(("This season", "No formation figures yet")); return w; }
        if (withBall.Count > 0)
        {
            var top = withBall[0];
            string starts = !float.IsNaN(top.Starts) && top.Starts > 0 ? $"{top.Starts.ToString("0", CultureInfo.InvariantCulture)} start{(top.Starts == 1 ? "" : "s")}" : "";
            string s = top.Share >= 0.995f ? $"{top.Name} (all minutes" + (starts != "" ? $", {starts})" : ")")
                : $"Mostly {top.Name} ({Pc(top.Share)} of minutes" + (starts != "" ? $", {starts})" : ")");
            if (withBall.Count > 1 && withBall[1].Share >= 0.2f) s += $"; also {withBall[1].Name} ({Pc(withBall[1].Share)})";
            w.Add(("In possession", s));
            var rated = withBall.Where(x => x.Rated).ToList();
            if (rated.Count >= 2)
            {
                var best = Most(rated);
                w.Add(("Creating", $"Most in {best.Name}: {Rate(best.Per90)} clear-cut chances a 90"));
            }
            else if (rated.Count == 1) w.Add(("Creating", $"{Rate(rated[0].Per90)} clear-cut chances a 90 in {rated[0].Name}"));
        }
        if (without.Count > 0)
        {
            var top = without[0];
            w.Add(("Out of possession", top.Share >= 0.995f ? $"{top.Name} (all minutes)" : $"Mostly {top.Name} ({Pc(top.Share)} of minutes)"));
            var rated = without.Where(x => x.Rated).ToList();
            if (rated.Count >= 2)
            {
                var worst = Most(rated);
                var least = rated.OrderBy(x => x.Per90).ThenBy(x => x.Name, StringComparer.Ordinal).First();
                w.Add(("Conceding", $"Most in {worst.Name} ({Rate(worst.Per90)} a 90), least in {least.Name} ({Rate(least.Per90)})"));
            }
            else if (rated.Count == 1) w.Add(("Conceding", $"{Rate(rated[0].Per90)} clear-cut chances a 90 in {rated[0].Name}"));
        }
        return w;
    }

    // The font size (12 or 11) a formation's name fits its cell at: FM's text face is about 0.68 em a character in bold,
    // 0.6 in regular (0.10.12 shot: "4-4-2 Diamond Nar..." bold 12.5 in a 146-unit cell). 11 when even that is too wide:
    // the cell then cuts it and the row's tip has it whole.
    internal static float NameSize(string name, float width, bool bold)
    {
        float per = bold ? 0.68f : 0.6f;
        int n = (name ?? "").Length;
        return n * per * 12f <= width ? 12f : 11f;
    }

    // 0.10.14 (the page as drawn, the owner's pick 22 Dec 01:36 "Build it as drawn": "How they line up" a size larger): the
    // first of the sizes a text fits its width at, at FM's 0.6 em a character in regular and 0.68 in bold (FM's
    // "4-4-2 Diamond Narrow" at body-md 14 measured 160 units in the owner's shot: 0.57 em), else the last size (the cell then
    // cuts it and the tip has it whole).
    internal static float TextSize(string text, float width, bool bold, params float[] sizes)
    {
        float per = bold ? 0.68f : 0.6f;
        int n = (text ?? "").Length;
        foreach (var z in sizes) if (n * per * z <= width) return z;
        return sizes.Length > 0 ? sizes[sizes.Length - 1] : 12f;
    }

    internal const float RowText = 13f;

    // A formation's name in its table: 13 regular; the top row (the shape they use most) in bold where bold fits at 13,
    // else white in regular weight at the rows' size, so the names of one table never differ in size for the weight.
    internal static (float Size, bool Bold) NameFit(string name, float width, bool top)
    {
        if (top && (name ?? "").Length * 0.68f * RowText <= width) return (RowText, true);
        return (TextSize(name, width, false, RowText, 12f, 11f), false);
    }

    // The rated shape with the most chances a 90 (ties: more minutes, then name).
    internal static Shape Most(List<Shape> rated) =>
        rated.OrderByDescending(x => x.Per90).ThenByDescending(x => x.Min).ThenBy(x => x.Name, StringComparer.Ordinal).FirstOrDefault();
}
