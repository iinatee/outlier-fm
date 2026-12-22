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
    }

    public int Count(string pos)
    {
        int n = 0;
        if (_by.TryGetValue(pos, out var d)) foreach (var a in d) n = Math.Max(n, a.Length);
        return n;
    }

    // A measure's figures, lowest first. Null: the position wasn't read.
    public float[] Spread(string pos, int measure) => _by.TryGetValue(pos, out var d) && measure >= 0 && measure < d.Length ? d[measure] : null;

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

    // Do two of FM's names mean the same league?
    public static bool Same(string a, string b) => !string.IsNullOrWhiteSpace(a) && string.Equals(a.Trim(), (b ?? "").Trim(), StringComparison.OrdinalIgnoreCase);
}
