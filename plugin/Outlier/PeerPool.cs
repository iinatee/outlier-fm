using System;
using System.Collections.Generic;

namespace Outlier;

// 0.10.14: the players a percentile is against: one league's, by position, those with enough minutes. The managed club's
// league is League.Home; another league is read when one of its players is looked at (OtherLeagues). No FM types here.
internal sealed class PeerPool
{
    public readonly string League;
    public readonly bool Ours;             // the managed club's league
    private readonly Dictionary<string, float[][]> _by = new();   // position -> each measure's figures, sorted
    private readonly Dictionary<string, IReadOnlyList<float[]>> _rows = new();   // position -> its players' figures, for the score

    public PeerPool(string league, bool ours) { League = league ?? ""; Ours = ours; }

    public bool Any => _by.Count > 0;
    public bool Has(string pos) => _by.ContainsKey(pos);

    // rows: the position's players, a figure for each measure (NaN or infinite: none). A measure FM has the same figure of for
    // everybody (0, where it doesn't follow a league that closely) ranks nobody, and is left out.
    public void Set(string pos, IReadOnlyList<float[]> rows, int measures)
    {
        var d = new float[measures][];
        var a = new List<float>(rows.Count);
        for (int i = 0; i < measures; i++)
        {
            a.Clear();
            foreach (var r in rows) if (!float.IsNaN(r[i]) && !float.IsInfinity(r[i])) a.Add(r[i]);
            a.Sort();
            d[i] = a.Count > 1 && a[0] == a[^1] ? Array.Empty<float>() : a.ToArray();
        }
        _by[pos] = d;
        _figs.Remove(pos);
        foreach (var k in new List<(string, string)>(_scales.Keys)) if (k.Item1 == pos) _scales.Remove(k);
        if (measures == ScoreRule.Raws.Length) _rows[pos] = rows; else _rows.Remove(pos);
    }

    public int Count(string pos)
    {
        int n = 0;
        if (_by.TryGetValue(pos, out var d)) foreach (var a in d) n = Math.Max(n, a.Length);
        return n;
    }

    // The position's players, a row of figures each (PeerScaleRule). Null: not read, or not with all the figures
    public IReadOnlyList<float[]> Rows(string pos) => pos != null && _rows.TryGetValue(pos, out var r) ? r : null;

    // A measure's figures, lowest first. Null: the position wasn't read.
    public float[] Spread(string pos, int measure) => _by.TryGetValue(pos, out var d) && measure >= 0 && measure < d.Length ? d[measure] : null;

    // The median and the mean of a measure's figures (null: too few for a percentile), and where the median stands among the percentiles: half-way
    public Guards.Mids? Middle(string pos, int measure) => Spread(pos, measure) is { } a && a.Length >= Guards.TooFewPeers ? Guards.Middle(a) : null;
    public float MedianAt(string pos, int measure) => Spread(pos, measure) is { } a && a.Length >= Guards.TooFewPeers ? 0.5f : float.NaN;

    // A figure FM gave no number for has no percentile, nor has one with under five others to stand among.
    public int? Pct(string pos, int measure, float v, bool lowerIsBetter)
    {
        if (float.IsNaN(v) || float.IsInfinity(v)) return null;
        var a = Spread(pos, measure);
        if (a == null || a.Length < Guards.TooFewPeers) return null;
        int below = 0, eq = 0;
        foreach (var x in a) { if (x < v) below++; else if (x == v) eq++; }
        return Scale.Percentile(below, eq, a.Length, lowerIsBetter);
    }

    // ---- the data score (ScoreRule) ----------------------------------------------------------------------------------------

    // Worked out when a position's first score is asked for: the score's figures sorted, and every player's rank in each
    private sealed class Ranks { public float[][] Sorted; public int[][] Of; public float[] Mins; }
    private readonly Dictionary<string, Ranks> _figs = new();
    private readonly Dictionary<(string, string), ScoreRule.Scale_> _scales = new();   // position, whose shares -> where its players stand

    private Ranks Figs(string pos)
    {
        if (pos == null || !_rows.TryGetValue(pos, out var rows)) return null;
        if (_figs.TryGetValue(pos, out var r)) return r;
        var figs = ScoreRule.Figs;
        int mins = ScoreRule.Raws.Length + 1;
        r = new Ranks { Sorted = new float[figs.Length][], Of = new int[rows.Count][], Mins = new float[rows.Count] };
        var a = new List<float>(rows.Count);
        for (int f = 0; f < figs.Length; f++)
        {
            a.Clear();
            foreach (var row in rows) { float v = figs[f].Of(row); if (!float.IsNaN(v) && !float.IsInfinity(v)) a.Add(v); }
            a.Sort();
            // the same figure for everybody ranks nobody, as in Set
            r.Sorted[f] = a.Count < Guards.TooFewPeers || a[0] == a[^1] ? Array.Empty<float>() : a.ToArray();
        }
        for (int i = 0; i < rows.Count; i++) { r.Of[i] = Ranked(r, rows[i]); r.Mins[i] = rows[i].Length > mins ? rows[i][mins] : float.NaN; }
        return _figs[pos] = r;
    }

    private static int[] Ranked(Ranks r, float[] row)
    {
        var p = new int[r.Sorted.Length];
        for (int f = 0; f < p.Length; f++)
        {
            var a = r.Sorted[f];
            float v = a.Length == 0 ? float.NaN : ScoreRule.Figs[f].Of(row);
            if (float.IsNaN(v) || float.IsInfinity(v)) { p[f] = -1; continue; }
            int below = Below(a, v, false), upto = Below(a, v, true);
            p[f] = Scale.Percentile(below, upto - below, a.Length, ScoreRule.Figs[f].Low);
        }
        return p;
    }

    // How many of the sorted figures are under v (level: or as high)
    private static int Below(float[] a, float v, bool level)
    {
        int lo = 0, hi = a.Length;
        while (lo < hi) { int m = (lo + hi) >> 1; if (level ? a[m] <= v : a[m] < v) lo = m + 1; else hi = m; }
        return lo;
    }

    // A player's percentile in each of the score's figures. Null: the position wasn't read.
    public int[] ForScore(string pos, float[] row) => Figs(pos) is { } r ? Ranked(r, row) : null;

    internal readonly struct Said
    {
        public readonly int Score, Counted; public readonly double Exact;   // Exact: to put players of one score in order
        public Said(double exact, int counted) { Exact = exact; Score = ScoreRule.Whole(exact); Counted = counted; }
    }

    // The score of a player whose figures rank p, by the shares of set (a position's or a role's), among the position's players
    public Said? Score(string pos, int[] p, float minutes, string set)
    {
        if (p == null || ScoreRule.Share(set) is not { } shares || Figs(pos) is not { } r) return null;
        if (!_scales.TryGetValue((pos, set), out var scale))
        {
            var raw = new double[r.Of.Length];
            for (int i = 0; i < raw.Length; i++) raw[i] = ScoreRule.Of(r.Of[i], shares, r.Mins[i], out _);
            _scales[(pos, set)] = scale = ScoreRule.Over(raw);
        }
        double at = ScoreRule.Stands(ScoreRule.Of(p, shares, minutes, out int counted), scale);
        return double.IsNaN(at) ? null : new Said(at, counted);
    }

    public Said? Score(string pos, float[] row, string set) => Score(pos, ForScore(pos, row), row.Length > ScoreRule.Raws.Length + 1 ? row[ScoreRule.Raws.Length + 1] : float.NaN, set);

    // Each area of the shares with where the player stands in it, on the same scale; -1: FM has none of its figures
    public List<(ScoreRule.Area Area, int Share, int Score)> Areas(string pos, int[] p, float minutes, string set)
    {
        var l = new List<(ScoreRule.Area, int, int)>();
        if (p != null && Figs(pos) != null) foreach (var (a, share) in ScoreRule.Areas(set)) l.Add((a, share, In(pos, p, minutes, a)));
        return l;
    }

    // One area alone, whether or not it counts for the player's position
    public int In(string pos, int[] p, float minutes, ScoreRule.Area a)
    {
        if (p == null || Figs(pos) is not { } r) return -1;
        string key = "area " + (int)a;
        if (!_scales.TryGetValue((pos, key), out var scale))
        {
            var raw = new double[r.Of.Length];
            for (int i = 0; i < raw.Length; i++) raw[i] = ScoreRule.Of(r.Of[i], a, r.Mins[i]);
            _scales[(pos, key)] = scale = ScoreRule.Over(raw);
        }
        double at = ScoreRule.Stands(ScoreRule.Of(p, a, minutes), scale);
        return double.IsNaN(at) ? -1 : ScoreRule.Whole(at);
    }

    // Do two of FM's names mean the same league?
    public static bool Same(string a, string b) => !string.IsNullOrWhiteSpace(a) && string.Equals(a.Trim(), (b ?? "").Trim(), StringComparison.OrdinalIgnoreCase);
}
