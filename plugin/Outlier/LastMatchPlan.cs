using System;
using System.Collections.Generic;
using System.Globalization;

namespace Outlier;

// Data Hub > Last Match as drawn (Nathan 23 Dec 2026 22:55, Fm Skin/datahub/last-match-0200): where everything on its
// graphs stands and what the one sentence under each says. Plain numbers and text only (LastMatchTests.cs); LastMatch.cs draws.
internal static class LastMatchPlan
{
    internal const uint Theirs = Olr.Second, TheirsBeside = Olr.Mute;      // the other club; the second when our own colour is near the first

    internal static uint Other(uint ours)
    {
        int d = 0;
        for (int s = 0; s < 24; s += 8) d += Math.Abs((int)(ours >> s & 255) - (int)(Theirs >> s & 255));
        return d < 110 ? TheirsBeside : Theirs;
    }

    // Are we the home side? By name; a match of neither (another club's, before a move) is told from the home side.
    internal static bool AtHome(string home, string away, string us) =>
        !Same(away, us) || Same(home, us);

    private static bool Same(string a, string b) => !string.IsNullOrWhiteSpace(a) && string.Equals(a.Trim(), (b ?? "").Trim(), StringComparison.OrdinalIgnoreCase);

    // ---- the sentence: FM's own paragraphs, as many as the room under the graph holds, never cut within a thought ----
    internal static string Sentence(string all, int room, int best = 0)
    {
        var parts = new List<string>();
        foreach (var p in (all ?? "").Replace("\r", "").Split('\n')) { var t = p.Trim(); if (t.Length > 1) parts.Add(t); }
        if (parts.Count == 0) return "";
        if (best > 0 && best < parts.Count) { var b = parts[best]; parts.RemoveAt(best); parts.Insert(0, b); }
        string s = parts[0];
        if (s.Length > room) return Shorter(s, room);
        for (int i = 1; i < parts.Count && s.Length + 1 + parts[i].Length <= room; i++) s += " " + parts[i];
        return s;
    }

    private static string Shorter(string s, int room)
    {
        int stop = s.LastIndexOf(". ", Math.Min(room, s.Length) - 1, StringComparison.Ordinal);
        if (stop > 20) return s.Substring(0, stop + 1);
        int comma = s.LastIndexOf(", ", Math.Min(room, s.Length) - 1, StringComparison.Ordinal);
        return comma > 20 ? s.Substring(0, comma) + "." : s;                 // no comma: whole, it takes a third line's place
    }

    // "Heat Map - S. Rodić": the player
    internal static string Player(string title)
    {
        int at = (title ?? "").IndexOf(" - ", StringComparison.Ordinal);
        if (at < 0) at = (title ?? "").IndexOf(" \u2013 ", StringComparison.Ordinal);
        if (at < 0) return "";
        string who = title.Substring(at + 3).Trim();
        return who.Length > 3 && who == who.ToUpperInvariant() ? CultureInfo.InvariantCulture.TextInfo.ToTitleCase(who.ToLowerInvariant()) : who;
    }

    // The heading over the other team's map, short where their name has no room
    internal static string WherePlayed(string them, float room)
    {
        // 16:9: the tile's own "less" and "more" stand close to it. A letter is up to 10.6 wide there ("HEAT MAP: NEWCASTLE" touched "less")
        if (room < 230f) return them.Trim() != "" && (them.Trim().Length + 10) * 10.6f <= room ? $"HEAT MAP: {them.Trim().ToUpperInvariant()}" : "THEIR HEAT MAP";
        string s = $"HEAT MAP: {them.Trim().ToUpperInvariant()}";
        return them.Trim() == "" || s.Length * 9.2f > room ? "HEAT MAP: OPPOSITION" : s;
    }

    // ---- pass map: one line for a pair, both ways together ----
    internal readonly record struct Link(int A, int B, int Level);

    // Who the pass map's pop-up shows, in short; FM's own words when they say something else
    internal static string Eleven(string said) => said.Contains("most minutes together", StringComparison.OrdinalIgnoreCase) ? "Attacking right. The eleven with the most minutes together." : said;

    // "A v B - League - 18/9/2033": with the result for the v when it is the match on the page, and dots between its parts
    internal static string Match(string line, string home, string away, string result)
    {
        string v = home + " v " + away;
        if (home != "" && away != "" && result != "" && line.StartsWith(v, StringComparison.OrdinalIgnoreCase))
        {
            string rest = line.Substring(v.Length).Replace(" - ", " · ");
            return home + " " + result + " " + away + rest;
        }
        return line.Replace(" - ", " · ");
    }

    internal static int Level(float scale) => Math.Clamp((int)MathF.Ceiling(scale * 4f - 0.01f), 1, 4);
    internal static float Thick(int level, float radius) => (level switch { 1 => 1.2f, 2 => 2.4f, 3 => 4.6f, _ => 8f }) * radius / 12f;
    internal static float Strong(int level) => level switch { 1 => 0.22f, 2 => 0.38f, 3 => 0.6f, _ => 0.9f };

    // from each player (by place in FM's list) the others and how often; the strongest are drawn last
    internal static List<Link> Merge(IReadOnlyList<IReadOnlyList<(int To, float Scale)>> from, bool hideRare)
    {
        // 0.19.1: measured by the strongest pair of the match, so that there is always one to see (0.19.0 showed none of 100 passes)
        var best = new SortedDictionary<(int, int), float>(); float most = 0f;
        for (int i = 0; i < from.Count; i++)
        {
            if (from[i] == null) continue;
            foreach (var (to, scale) in from[i])
            {
                if (to < 0 || to >= from.Count || to == i || from[to] == null || !(scale > 0f)) continue;
                var k = i < to ? (i, to) : (to, i);
                if (!best.TryGetValue(k, out float was) || scale > was) best[k] = scale;
                most = MathF.Max(most, scale);
            }
        }
        var links = new List<Link>();
        foreach (var kv in best) if (Level(kv.Value / most) is var l && (l > 1 || !hideRare)) links.Add(new Link(kv.Key.Item1, kv.Key.Item2, l));
        links.Sort((x, y) => x.Level != y.Level ? x.Level.CompareTo(y.Level) : (x.A, x.B).CompareTo((y.A, y.B)));
        return links;
    }

    // ---- axes ----
    internal static float Step(float max) => max <= 1f ? 0.25f : max <= 2.5f ? 0.5f : max <= 5f ? 1f : 2f;

    internal static List<int> Minutes(float last)
    {
        var m = new List<int>();
        for (int i = 0; i <= (last > 100f ? 120 : 90) && i <= last + 0.5f; i += 15) m.Add(i);
        return m;
    }

    // ---- xG story ----
    internal static bool Scores(int kind) => NowRule.Kind(kind) is NowKind.Goal or NowKind.Own or NowKind.Pen;
    // the same in FM's lists of matches that are over: a goal, an own goal, a penalty (then a red card and the shoot-out)
    internal static bool Ended(int kind) => kind is >= 0 and <= 2;
    // "61'", "45+2'", "12, 61"
    internal static List<int> When(string s)
    {
        var l = new List<int>();
        foreach (string part in (s ?? "").Split(',')) if (NowRule.Minute(part) is var m && m >= 0) l.Add(m);
        return l;
    }
    // What a list of FM's says of a match's goals: their minutes in order, where it knows exactly this many. Where it doesn't say what
    // anything was, all it has must be the goals.
    internal static List<int> Scored(IEnumerable<(int Kind, List<int> At)> told, Func<int, bool> scores, int goals)
    {
        var all = new List<(int Kind, List<int> At)>(told); bool kinds = all.Exists(r => r.Kind >= 0); var m = new List<int>();
        foreach (var (kind, at) in all) { if (kinds && !scores(kind)) continue; if (at == null || at.Count == 0) return null; m.AddRange(at); }
        m.Sort();
        return m.Count == goals && goals > 0 ? m : null;
    }
    // Who scored each goal, by the side it counts for and its minute; "" where the lists don't say. An own goal may stand in either side's list
    internal static List<string> Scorers(IReadOnlyList<(int Minute, bool Home)> goals, IReadOnlyList<(int Kind, List<int> At, string Name, bool Home)> told)
    {
        var used = new HashSet<(int, int)>(); var to = new List<string>();
        foreach (var (minute, home) in goals)
        {
            string who = "";
            for (int round = 0; round < 3 && who == "" && minute >= 0; round++)
                for (int i = 0; i < told.Count && who == ""; i++)
                {
                    var (kind, at, name, side) = told[i]; bool own = kind == 1; if (!Ended(kind) || at == null || string.IsNullOrWhiteSpace(name) || (round == 0 ? own || side != home : !own || side != home != (round == 2))) continue;
                    for (int k = 0; k < at.Count; k++) if (at[k] == minute && used.Add((i, k))) { who = name + (own ? " (og)" : kind == 2 ? " (pen)" : ""); break; }
                }
            to.Add(who);
        }
        return to;
    }
    // Minutes the match page kept, and the goals on the chart: of one match? the chart is some minutes ahead, never behind
    internal static bool Same(IReadOnlyList<float> at, IReadOnlyList<int> minutes)
    {
        for (int i = 0; i < at.Count; i++) if (at[i] - minutes[i] is < -1f or > 12f) return false;
        return true;
    }

    // The match's minute for a number on FM's xG chart, which runs ahead of the clock: right at every goal, in between in step, and as far
    // ahead as at the last goal from there on. at and minutes: the goals on the chart and on the clock, both in order.
    internal static float Clock(float x, IReadOnlyList<float> at, IReadOnlyList<int> minutes)
    {
        float a = 0f, m = 0f;
        for (int i = 0; minutes != null && i < at.Count && i < minutes.Count; i++)
        {
            float b = at[i], n = MathF.Max(m, minutes[i]);
            if (x <= b) return b > a ? m + (n - m) * (x - a) / (b - a) : n;
            a = b; m = n;
        }
        return m + x - a;
    }
    // The other way round: where a minute stands on the chart
    internal static float Chart(float minute, IReadOnlyList<float> at, IReadOnlyList<int> minutes)
    {
        float a = 0f, m = 0f;
        for (int i = 0; minutes != null && i < at.Count && i < minutes.Count; i++)
        {
            float b = at[i], n = MathF.Max(m, minutes[i]);
            if (minute <= n) return n > m ? a + (b - a) * (minute - m) / (n - m) : b;
            a = b; m = n;
        }
        return a + minute - m;
    }

    internal readonly record struct Goal(float X, float Y, int Minute, bool Ours);
    internal readonly record struct Tag(float X, float Y, string Text, bool Ends);      // Ends: the text ends at X

    internal const float TagH = 16f, TagSide = 11f;
    // An area's one line: shots and xG, without the letters where they are wider than the area, then the shots alone (16:9). room 0: all of it
    internal static string InCell(string lead, string shots, string xg, float room)
    {
        string all = lead + shots + (xg == "" ? "" : " \u00B7 " + xg); if (room <= 0f || xg == "" || Wide(all, 12f) <= room) return all;
        string less = lead + shots + " \u00B7 " + xg.Replace(" xG", ""); return Wide(less, 12f) <= room ? less : lead + shots;
    }
    internal static float Wide(string s, float size) => s.Length * size * 0.56f;

    // The names beside the goals, against their own dot: free of the lines, the other names and dots, and nearer to no other goal; the
    // minute alone where "Goal" has no room, and no room at all: the dot alone. (0.21.6: "Goal 7'" stood at the goals of 16' and 18'.)
    private const int Over0 = 2;                                             // above, ending over its dot: another goal is close on the right (0.21.7: "6'" beside "Goal 8'")
    private static readonly (int Side, float Down)[] Beside = { (-1, 0f), (-1, -14f), (0, -18f), (1, -14f), (1, -18f), (1, 14f), (0, 18f), (-1, 14f), (1, 0f), (Over0, -18f),
        (Over0, -22f), (Over0, -26f), (1, -22f), (1, -30f), (Over0, -32f) };      // higher, over a line that climbs right after the goal (0.22.0: "4'")
    internal static List<Tag> Tags(IReadOnlyList<Goal> goals, float x0, float x1, float y0, float y1, IReadOnlyList<(float L, float T, float R, float B)> lines = null, float size = 12f)
    {
        var taken = new List<(float L, float T, float R, float B)>();
        foreach (var g in goals) taken.Add((g.X - 8f, g.Y - 8f, g.X + 8f, g.Y + 8f));
        if (lines != null) taken.AddRange(lines);
        var tags = new List<Tag>();
        static float Off(Goal g, float l, float t, float w) { float x = MathF.Max(MathF.Max(l - g.X, g.X - l - w), 0f), y = MathF.Max(MathF.Max(t - g.Y, g.Y - t - TagH), 0f); return x * x + y * y; }
        foreach (var g in goals)
        {
            foreach (string s in g.Minute < 0 ? new[] { "Goal" } : new[] { $"Goal {g.Minute}'", $"{g.Minute}'" })      // no minute: not known
            {
                float w = Wide(s, size); bool put = false;
                foreach (var (side, dy) in Beside)
                {
                    float l = side == Over0 ? MathF.Max(x0 - 7f, g.X - w) : side < 0 ? g.X - TagSide - w : side > 0 ? g.X + TagSide : g.X - w / 2f, t = g.Y + dy - TagH / 2f;
                    if (l < (side == Over0 ? x0 - 7f : x0) || l + w > x1 || t < y0 || t + TagH > y1) continue;
                    if (taken.Exists(q => l < q.R && l + w > q.L && t < q.B && t + TagH > q.T)) continue;
                    float own = Off(g, l, t, w); bool others = false; foreach (var o in goals) others |= o != g && Off(o, l, t, w) < own * 0.64f;
                    if (others) continue;
                    taken.Add((l, t, l + w, t + TagH)); tags.Add(new Tag(side < 0 ? g.X - TagSide : l, t, s, side < 0)); put = true; break;
                }
                if (put) break;
            }
        }
        return tags;
    }

    // ---- pass map ----
    // Two men whose average places are nearly one: their discs moved apart, each half the way, and kept on the pitch
    internal static void Spread(float[] x, float[] y, bool[] on, float gap, float l, float t, float r, float b)
    {
        for (int round = 0; round < 40; round++)
        {
            bool moved = false;
            for (int i = 0; i < x.Length; i++) for (int j = i + 1; j < x.Length; j++)
            {
                if (!on[i] || !on[j]) continue;
                float dx = x[j] - x[i], dy = y[j] - y[i], d = MathF.Sqrt(dx * dx + dy * dy);
                if (d >= gap - 0.1f) continue;
                if (d < 0.01f) { dx = 0f; dy = 1f; } else { dx /= d; dy /= d; }
                float by = (gap - d) / 2f; moved = true;
                x[i] = Math.Clamp(x[i] - dx * by, l, r); y[i] = Math.Clamp(y[i] - dy * by, t, b); x[j] = Math.Clamp(x[j] + dx * by, l, r); y[j] = Math.Clamp(y[j] + dy * by, t, b);
            }
            if (!moved) return;
        }
    }

    // Two totals beside the ends of their lines, never on each other
    internal static (float A, float B) Apart(float a, float b, float gap, float top, float foot)
    {
        if (MathF.Abs(a - b) < gap)
        {
            float mid = (a + b) / 2f; bool aUp = a <= b;
            a = mid + (aUp ? -gap / 2f : gap / 2f); b = mid + (aUp ? gap / 2f : -gap / 2f);
        }
        float over = MathF.Max(0f, top - MathF.Min(a, b)); a += over; b += over;
        float under = MathF.Max(0f, MathF.Max(a, b) - foot); return (a - under, b - under);
    }

    // ---- momentum: ours up, theirs down, one scale for both ----
    internal readonly record struct Bar(float X, float W, float Y, float H, bool Ours);
    internal const float BarGap = 8f, Over = 28f, Foot = 26f;

    internal readonly record struct Mark(float X, float Y, bool Ours, string Text, bool Ends);      // a goal: its dot, and its name to the right of it or (Ends) to the left

    // The bars with the goals over and under them: the bars give way until every goal has its room and none is on the minutes
    // (0.21.6: a goal under their highest bar lay on "30'")
    internal static (Bar[] Bars, float Zero, List<Mark> Goals) Momentum(IReadOnlyList<float> ours, IReadOnlyList<(float X, bool Ours, string Text)> goals, float w, float h)
    {
        float over = Over, foot = Foot;
        for (int round = 0; ; round++)
        {
            var (bars, zero) = Momentum(ours, w, h, over, foot);
            var marks = new List<Mark>(); var boxes = new List<(float L, float R, float Y)>();
            foreach (var q in goals)
            {
                // over (or under) every bar its name reaches across, not only its own
                float l = Wide(q.Text, 12f) + 14f, y = zero; bool ends = q.X + l > w; float from = ends ? q.X - l : q.X - 8f, to = ends ? q.X + 8f : q.X + l;
                foreach (var b in bars) if (b.X < to && b.X + b.W > from) y = q.Ours ? MathF.Min(y, b.Ours ? b.Y : zero) : MathF.Max(y, b.Ours ? zero : b.Y + b.H);
                y += q.Ours ? -14f : 14f;
                while (boxes.Exists(o => o.L < to && o.R > from && MathF.Abs(o.Y - y) < 16f)) y += q.Ours ? -1f : 1f;
                boxes.Add((from, to, y)); marks.Add(new Mark(q.X, y, q.Ours, q.Text, ends));
            }
            float high = 0f, low = 0f; foreach (var k in marks) { high = MathF.Max(high, 8f - k.Y); low = MathF.Max(low, k.Y + 8f - (h - Foot)); }
            if (round == 6 || high < 0.5f && low < 0.5f || h - over - foot - high - low < h * 0.3f) return (bars, zero, marks);
            over += high; foot += low;
        }
    }

    internal static (Bar[] Bars, float Zero) Momentum(IReadOnlyList<float> ours, float w, float h, float over = Over, float foot = Foot)
    {
        int n = ours.Count; float up = 0.25f, down = 0.25f;
        foreach (float v in ours) { up = MathF.Max(up, v); down = MathF.Max(down, -v); }
        float u = (h - over - foot) / (up + down), zero = over + up * u, each = w / Math.Max(1, n), gap = MathF.Min(BarGap, each * 0.3f);
        var bars = new Bar[n];
        for (int i = 0; i < n; i++)
        {
            float v = ours[i], t = v == 0f ? 0f : MathF.Max(2f, MathF.Abs(v) * u);
            bars[i] = new Bar(i * each + gap / 2f, each - gap, v > 0f ? zero - t : zero, t, v > 0f);
        }
        return (bars, zero);
    }

    internal static int Length(int bars) => bars > 19 ? 120 : 90;                        // minutes the bars stand for
    // Once a match is over FM shares it out alike, added time and all, between its bars (18 for 98 minutes: goals of 61', 68', 72' and 89',
    // on its xG chart 62, 69, 74 and 91, are in the bars 11, 12, 13 and 16; while it was on they were five minutes each)
    internal static int BarOf(float chart, int bars, float last) => Math.Clamp((int)(chart * bars / last), 0, bars - 1);
    // Half time between two bars: in the middle, both halves having their added time; with extra time where it comes
    internal static float Half(int bars, float last) => bars <= 19 ? MathF.Round(bars / 2f) / bars : MathF.Round(47f * bars / last) / bars;

    // ---- shot map: FM's zones in metres, their goal at the top (its layout's order) ----
    internal static readonly (float X, float Y, float W, float H)[] Cells =
    {
        (0f, 0f, 13.84f, 16.5f), (13.84f, 0f, 11f, 5.5f), (13.84f, 5.5f, 11f, 11f), (24.84f, 0f, 18.32f, 5.5f), (24.84f, 5.5f, 18.32f, 11f),
        (43.16f, 0f, 11f, 5.5f), (43.16f, 5.5f, 11f, 11f), (54.16f, 0f, 13.84f, 16.5f), (0f, 16.5f, 13.84f, 15f), (13.84f, 16.5f, 20.16f, 15f),
        (34f, 16.5f, 20.16f, 15f), (54.16f, 16.5f, 13.84f, 15f), (0f, 31.5f, 68f, 4.5f),
    };
    internal const float Across = 68f, Deep = 36f;

    // "1.27 xG", "0,13 xG", "9", "-": the number
    internal static float? Number(string s)
    {
        if (s == null) return null;
        int i = 0; while (i < s.Length && !char.IsDigit(s[i])) i++;
        int j = i; while (j < s.Length && (char.IsDigit(s[j]) || s[j] == '.' || s[j] == ',')) j++;
        return j > i && float.TryParse(s.Substring(i, j - i).Replace(',', '.').TrimEnd('.'), NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : null;
    }

    internal static float Tint(float xg, float max) => 0.08f + 0.5f * (max > 0f ? Math.Clamp(xg / max, 0f, 1f) : 0f);

    // ---- action zones: always seen with us attacking to the right ----
    // FM counts each side's own first third as 1 and its last as 3; what we do in our last third stands where they defend theirs
    internal static (string Name, int Ours, int Theirs)[] Thirds(int[] ours, int[] theirs) => new[]
    {
        ("Our third", ours[0], theirs[2]), ("Middle", ours[1], theirs[1]), ("Their third", ours[2], theirs[0]),
    };
}
