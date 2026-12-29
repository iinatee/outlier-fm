using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Outlier;

// The figures of the recruitment data list (RecruitData.cs draws it, RecruitStore.cs reads it), free of Unity and FM types so
// Outlier.Tests checks them: a player's score on a set of weights, what stands out, who is alike, the list's order, its
// columns for a width, and which rows are on screen.
internal static class RecruitPlan
{
    internal const float RowH = 31.5f;      // 48 points at 3440 wide

    // A league FM gave nothing of: asked for again soon after, then left alone
    internal const int MostTries = 3;
    internal static bool TryAgain(int fails, float since) => fails < MostTries && since >= 10f;

    internal sealed class Who
    {
        public string Name = "", Raw = "", Club = "", ClubRaw = "", League = "", Pos = "", Short = "";   // Short: the position's group (W); Pos: FM's own words
        public string Value = "", Wage = "", Ends = "", Grade = "";
        public double Age = double.NaN, Mins = double.NaN, ValueNum = double.NaN, WageNum = double.NaN;
        public (int Year, int Month, int Day) End;
        public int GradeNum;
        public bool Ours, Listed;           // Ours: in the managed club's league; Listed: on a shortlist
        public int Peers;                   // players of the position in their league with enough minutes, this one among them
        public float[] V = Array.Empty<float>();
        public int[] P = Array.Empty<int>();   // percentile a measure, -1 none
        public int[] W = Array.Empty<int>();   // the own position's weights
        public PeerPool Pool;               // their league's players
        public int[] Fig;                   // percentile in each of the data score's figures (ScoreRule)
        public int Score = -1;              // as the players are scored now; Exact puts those of one score in order
        public double Exact = double.NaN;
        public string Id = "";              // FM's link to the player, else the name
        public int No = -1;                 // FM's number of the player
        public object Tag;
        public int Ver;                     // goes up with each fact that arrives
    }

    // ---- one player ------------------------------------------------------------------------------------------------------

    // The data score by the shares of set: the own position's, or a role's (ScoreRule). -1: none
    internal static void Rate(Who w, string set)
    {
        var s = w.Pool?.Score(w.Short, w.Fig, double.IsNaN(w.Mins) ? float.NaN : (float)w.Mins, set);
        w.Score = s?.Score ?? -1; w.Exact = s?.Exact ?? double.NaN;
    }

    // The heaviest measures of a set of weights, the order of the measures breaking a tie
    internal static int[] Top(int[] w, int n) => Enumerable.Range(0, w.Length).Where(i => w[i] > 0).OrderByDescending(i => w[i]).ThenBy(i => i).Take(n).ToArray();

    // Highest percentiles first; a heavier weight, then the measures' order, break a tie
    internal static List<int> Best(int[] p, int[] w, int n) =>
        Enumerable.Range(0, Math.Min(p.Length, w.Length)).Where(i => w[i] > 0 && p[i] >= 0).OrderByDescending(i => p[i]).ThenByDescending(i => w[i]).ThenBy(i => i).Take(n).ToList();

    // The lowest percentile among the measures weighted 2 or more (as on the squad board), or of the lighter ones where those
    // are all among the best shown beside it (said: a keeper's save % was once both "Stands out" and "Weak spot"). -1: none
    internal static int Weak(int[] p, int[] w, IList<int> said = null)
    {
        for (int least = 2; least > 0; least--)
        {
            int at = -1;
            for (int i = 0; i < w.Length && i < p.Length; i++)
                if (w[i] >= least && p[i] >= 0 && (at < 0 || p[i] < p[at]) && (said == null || !said.Contains(i))) at = i;
            if (at >= 0 || said == null) return at;
        }
        return -1;
    }

    // 100 less the weighted distance between two players' percentiles. -1: under half of the weights can be compared
    internal static int Alike(int[] a, int[] b, int[] w)
    {
        double sum = 0, den = 0, all = 0;
        for (int i = 0; i < w.Length; i++)
        {
            if (w[i] <= 0) continue;
            all += w[i];
            if (i >= a.Length || i >= b.Length || a[i] < 0 || b[i] < 0) continue;
            double d = a[i] - b[i];
            sum += w[i] * d * d; den += w[i];
        }
        return den <= 0 || den < all / 2 ? -1 : (int)Math.Round(100 - Math.Sqrt(sum / den));
    }

    internal static List<(Who Who, int Alike)> Similar(Who me, IEnumerable<Who> all, int[] w, int n, Func<Who, bool> skip = null)
    {
        var l = new List<(Who, int)>();
        foreach (var o in all)
        {
            if (ReferenceEquals(o, me) || o.Short != me.Short || o.Id == me.Id || skip != null && skip(o)) continue;
            int k = Alike(me.P, o.P, w);
            if (k >= 0) l.Add((o, k));
        }
        return l.OrderByDescending(x => x.Item2).ThenByDescending(x => x.Item1.Score).ThenBy(x => x.Item1.Name, StringComparer.Ordinal).Take(n).ToList();
    }

    // ---- words -----------------------------------------------------------------------------------------------------------

    internal static string Figure(string key, float v)
    {
        if (float.IsNaN(v) || float.IsInfinity(v)) return "-";
        string f = key.EndsWith("%") ? "0" : key is "xG" or "xA" or "xGP" or "CS" ? "0.00" : "0.0";
        string s = v.ToString(f, CultureInfo.InvariantCulture);
        return s is "-0.0" or "-0.00" ? s.Substring(1) : s;
    }

    internal static string Whole(double v) => double.IsNaN(v) ? "-" : v.ToString("0", CultureInfo.InvariantCulture);

    // "£7.8M - £10.1M": the middle of the two, to sort by
    internal static double Money(string s)
    {
        if (string.IsNullOrWhiteSpace(s)) return double.NaN;
        var ends = s.Replace('\u2013', '-').Split(" - ", StringSplitOptions.RemoveEmptyEntries).Select(x => ContractPlan.ParseMoney(x).Value).Where(x => !double.IsNaN(x)).ToArray();
        return ends.Length == 0 ? double.NaN : ends.Average();
    }

    // FM's "£9.5K p/w": the sum alone in a column
    internal static string Sum(string s)
    {
        s = (s ?? "").Trim();
        int i = s.IndexOf(' '), d = s.IndexOfAny("0123456789".ToCharArray());
        return i > 0 && d >= 0 && d < i ? s.Substring(0, i) : s;
    }

    // ---- the list --------------------------------------------------------------------------------------------------------

    internal sealed class Filter
    {
        public readonly HashSet<string> Pos = new();   // the positions' groups; none: all
        public int MinMins = 300;
        public int Listed;                  // 0 any, 1 on a shortlist, 2 not on one
        public HashSet<int> Only;           // the players FM's own filters leave, by No; null: all
    }

    internal static bool Shows(Who w, Filter f) =>
        (f.Pos.Count == 0 || f.Pos.Contains(w.Short)) && w.Mins >= f.MinMins && (f.Listed == 0 || w.Listed == (f.Listed == 1)) && (f.Only == null || f.Only.Contains(w.No));

    // A click on a position's button adds it or takes it away; with every one in, or none, it is all of them again
    internal static void Toggle(Filter f, string pos, int all)
    {
        if (pos == "") f.Pos.Clear();
        else if (!f.Pos.Remove(pos)) { f.Pos.Add(pos); if (f.Pos.Count >= all) f.Pos.Clear(); }
    }

    // The measures in the columns: those that weigh most for the positions picked, taken together. Keepers beside outfield
    // players have too little in common: null, what each player stands out in and is weak at instead
    internal static int[] Shown(IReadOnlyList<int[]> weights, bool keepers, int n)
    {
        if (weights.Count == 0 || keepers && weights.Count > 1) return null;
        var sum = new int[weights.Max(w => w.Length)];
        foreach (var w in weights) for (int i = 0; i < w.Length; i++) sum[i] += w[i];
        return Top(sum, n);
    }

    // "centre-backs and full-backs", "wingers, attacking mids and strikers"; more than room for: "players in 5 positions"
    internal static string Who_(IReadOnlyList<string> pos, int n, int most = 3)
    {
        if (pos.Count == 0) return n == 1 ? "player" : "players";
        if (pos.Count > most) return $"{(n == 1 ? "player" : "players")} in {pos.Count} positions";
        var g = pos.Select(p => Guards.Group(p)).ToList();
        return pos.Count == 1 ? Guards.Group(pos[0], n) : string.Join(", ", g.Take(g.Count - 1)) + " and " + g[^1];
    }

    internal enum Col { Player, Club, Age, Mins, Pos, Score, Measure, Best, Weak, Scouts, Value, Wage, Ends, Extra }

    internal readonly struct Column
    {
        public readonly Col Col; public readonly int At; public readonly float X, W; public readonly ListCol Of;   // At: the measure, or the place among the best
        public Column(Col c, int at, float x, float w, ListCol of = null) { Col = c; At = at; X = x; W = w; Of = of; }      // Of: a column of any player's (Col.Extra, DataCols)
    }

    internal static bool Right(Col c) => c is Col.Age or Col.Mins or Col.Pos or Col.Score or Col.Value or Col.Wage or Col.Ends;
    internal static bool Sorts(Col c) => c is not (Col.Best or Col.Weak or Col.Extra);
    internal static bool DownFirst(Col c) => c is not (Col.Player or Col.Club or Col.Age or Col.Pos or Col.Ends);

    // "100 xG prevented": the gap before it, the percentile, and the longest of the measures' names at 15 (101)
    internal const float SaidPad = 16f, SaidNum = 35f, SaidW = 154f;
    // A measure's column: its name begins at HeadPad; its number is FigW wide from FigPad ("-0.25" of a keeper), then the bar
    internal const float HeadPad = 8f, FigPad = 15f, FigW = 45f;
    // The name over a measure's column: in full, smaller where that is what it takes, else in short. by: the order goes by it,
    // so it stands bold with an arrow beside it.
    internal static (string Text, float Size) Heading_(string label, string brief, float room, bool by)
    {
        for (float size = 13.5f; size >= 12f; size -= 0.5f)
            if (Sheet.Wide(label, size, by) + (by ? 15f : 0f) <= room) return (label, size);
        return (brief, 13.5f);
    }

    // The columns for a width. Too narrow for all: measures go first (three stay), then the least asked for of the rest;
    // what is left over goes to the names.
    internal static List<Column> Columns(float width, int[] measures)
    {
        bool all = measures == null;
        var l = new List<(Col C, int At, float W)> { (Col.Player, 0, 242), (Col.Club, 0, 196), (Col.Age, 0, 46), (Col.Mins, 0, 50), (Col.Pos, 0, all ? 88 : 78), (Col.Score, 0, 80) };
        if (all) { for (int i = 0; i < 3; i++) l.Add((Col.Best, i, SaidW)); l.Add((Col.Weak, 0, SaidW)); }
        else foreach (var m in measures) l.Add((Col.Measure, m, 99));
        l.Add((Col.Scouts, 0, 58)); l.Add((Col.Value, 0, 134)); l.Add((Col.Wage, 0, 72)); l.Add((Col.Ends, 0, 62));
        float Sum() => l.Sum(x => x.W);
        void Cut(Col c, int keep) { while (Sum() > width && l.Count(x => x.C == c) > keep) l.RemoveAt(l.FindLastIndex(x => x.C == c)); }
        Cut(Col.Measure, 4); Cut(Col.Best, 2); Cut(Col.Scouts, 0); Cut(Col.Wage, 0); Cut(Col.Measure, 3); Cut(Col.Mins, 0); Cut(Col.Ends, 0); Cut(Col.Best, 1); Cut(Col.Pos, 0); Cut(Col.Value, 0); Cut(Col.Measure, 0); Cut(Col.Best, 0); Cut(Col.Weak, 0); Cut(Col.Club, 0);
        float over = Math.Max(0, width - Sum());
        var r = new List<Column>();
        float at = 0;
        foreach (var (c, i, w) in l)
        {
            float mine = w + (c == Col.Player ? over * (l.Exists(x => x.C == Col.Club) ? 0.6f : 1f) : c == Col.Club ? over * 0.4f : 0);
            r.Add(new Column(c, i, at, mine));
            at += mine;
        }
        return r;
    }

    private static double Key(Who w, Col c, int at) => c switch
    {
        Col.Age => w.Age, Col.Mins => w.Mins, Col.Score => w.Score < 0 ? double.NaN : double.IsNaN(w.Exact) ? w.Score : w.Exact,
        // the percentile first, so that players of two leagues stand by how they do in their own
        Col.Measure => at >= 0 && at < w.P.Length && w.P[at] >= 0 ? w.P[at] + Tie(w.V[at]) : double.NaN,
        Col.Scouts => w.GradeNum <= 0 ? double.NaN : w.GradeNum, Col.Value => w.ValueNum, Col.Wage => w.WageNum,
        Col.Ends => w.End.Year == 0 ? double.NaN : w.End.Year * 10000 + w.End.Month * 100 + w.End.Day,
        _ => double.NaN,
    };
    private static double Tie(float v) => float.IsNaN(v) || float.IsInfinity(v) ? 0 : 0.5 * v / (1 + Math.Abs(v));

    private static string Words(Who w, Col c) => c switch { Col.Club => w.Club, Col.Pos => w.Pos, _ => w.Name };

    // In order; a player without the figure stands last either way
    internal static List<Who> Sorted(IEnumerable<Who> all, Col c, int at, bool down)
    {
        var l = all.ToList();
        if (c is Col.Player or Col.Club or Col.Pos)
        {
            int Cmp(Who a, Who b)
            {
                string x = Words(a, c), y = Words(b, c);
                if (x == "" || y == "") { int e = (x == "" ? 1 : 0) - (y == "" ? 1 : 0); if (e != 0) return e; }
                int k = string.Compare(x, y, CultureInfo.InvariantCulture, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace);
                return k != 0 ? down ? -k : k : Then(a, b);
            }
            l.Sort(Cmp);
            return l;
        }
        var keyed = l.Select(w => (W: w, K: Key(w, c, at))).ToList();
        keyed.Sort((a, b) =>
        {
            bool na = double.IsNaN(a.K), nb = double.IsNaN(b.K);
            if (na || nb) return na && nb ? Then(a.W, b.W) : na ? 1 : -1;
            int k = a.K.CompareTo(b.K);
            return k != 0 ? down ? -k : k : Then(a.W, b.W);
        });
        return keyed.Select(x => x.W).ToList();
    }

    private static int Then(Who a, Who b)
    {
        int k = b.Score.CompareTo(a.Score);
        if (k == 0) k = b.Exact.CompareTo(a.Exact);
        return k != 0 ? k : string.CompareOrdinal(a.Name + a.Id, b.Name + b.Id);
    }

    // The rows on screen (with one more either side), first and one past the last
    internal static (int From, int To) Window(float scrolled, float height, int n)
    {
        if (n <= 0 || height <= 0) return (0, 0);
        int a = Math.Max(0, (int)Math.Floor(scrolled / RowH) - 1), b = Math.Min(n, (int)Math.Ceiling((scrolled + height) / RowH) + 1);
        return a >= b ? (Math.Max(0, n - 1), n) : (a, b);
    }

    internal static int RowAt(float y, float scrolled, int n)
    {
        int i = (int)Math.Floor((y + scrolled) / RowH);
        return y < 0 || i < 0 || i >= n ? -1 : i;
    }
}
