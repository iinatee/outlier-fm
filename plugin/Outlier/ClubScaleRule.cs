using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// Outlier's own scale for a team's figures (owner 25 Dec 2026: "We should be using our own scale throughout. It's cleaner."):
// 0 is the league's worst club, 100 its best, and since 0.44 the median club always 50, with 25 and 75 for the quarters: one even ring in every
// slice (owner 27 Dec 2026: "should the median not be in the same position on the graph for each stat?"). This is what one league's clubs said of themselves
// (ClubScale.cs asks), and what a graph gets from it: all of its figures on that scale, or none, so that one graph never has two.
//  * A graph is known by its figures: they must be those of one club of the reading, each as printed. Figures of another
//    competition, another period or an older day match no club, and get nothing.
//  * A figure needs three quarters of the league's clubs. No Unity or FM types here: it is tested.
internal sealed class ClubScaleRule
{
    internal readonly struct Figure
    {
        public readonly string Name; public readonly double Value; public readonly bool Less;   // Less: less of it is better
        public Figure(string name, double value, bool less) { Name = name; Value = value; Less = less; }
    }
    internal readonly struct Place
    {
        public readonly Guards.Mids All; public readonly double Low, High; public readonly int Rank, Of; public readonly float At;      // At: 0 to 1 on the scale (Score)
        public Place(Guards.Mids all, double low, double high, int rank, int of, float at) { At = at; All = all; Low = low; High = high; Rank = rank; Of = of; }
    }

    private const int Least = 4;
    private readonly Dictionary<string, double>[] _clubs;
    internal ClubScaleRule(int clubs) { _clubs = new Dictionary<string, double>[Math.Max(0, clubs)]; for (int i = 0; i < _clubs.Length; i++) _clubs[i] = new(); }

    internal int Clubs => _clubs.Length;
    internal IReadOnlyDictionary<string, double> Of(int club) => _clubs[club];
    internal int Known => _clubs.Count(c => c.Count > 0);
    internal IEnumerable<string> Measures => _clubs.SelectMany(c => c.Keys).Distinct();
    internal int Has(string measure) => _clubs.Count(c => c.ContainsKey(measure));
    private int Need => Math.Max(Least, (int)Math.Ceiling(_clubs.Length * 0.75));

    internal void Add(int club, string name, double value)
    {
        string k = LeagueFigures.Norm(name);
        if (k == "" || club < 0 || club >= _clubs.Length || double.IsNaN(value) || double.IsInfinity(value)) return;
        _clubs[club][k] = value;
    }
    internal void Leave(int club) { if (club >= 0 && club < _clubs.Length) _clubs[club].Clear(); }

    // Why the reading can't be used; "" where it can. Two clubs with the very same figures: FM answered one club's for another
    internal string Fault()
    {
        if (Known < Need) return $"only {Known} of {Clubs} clubs have figures";
        var played = _clubs.Where(c => c.Values.Count(v => v != 0) >= 6).ToList();
        for (int i = 0; i < played.Count; i++)
            for (int j = i + 1; j < played.Count; j++)
                if (played[i].Count == played[j].Count && played[i].All(p => played[j].TryGetValue(p.Key, out double v) && Math.Abs(v - p.Value) < 1e-6)) return "two clubs have the very same figures";
        return "";
    }

    // Where each of a graph's figures stands among the clubs; null: not one of them is to be drawn on this scale, and why
    internal Place[] Fit(IReadOnlyList<Figure> all, out string why, bool any = false)
    {
        why = "";
        if (all == null || all.Count == 0) { why = "no figures"; return null; }
        var keys = all.Select(f => LeagueFigures.Norm(f.Name)).ToArray();
        var o = new Place[all.Count];
        for (int i = 0; i < keys.Length; i++) if (Has(keys[i]) < Need) { why = $"'{all[i].Name}' known of {Has(keys[i])} of {Clubs} clubs"; return null; }
        var us = Array.Find(_clubs, c => Enumerable.Range(0, keys.Length).All(i => c.TryGetValue(keys[i], out double v) && Math.Abs(v - all[i].Value) <= LeagueFigures.Tol((float)all[i].Value)));
        if (us == null && !any) { why = "no club has these figures"; return null; }
        for (int i = 0; i < keys.Length; i++)
        {
            double own = us == null ? all[i].Value : us[keys[i]], lo = double.MaxValue, hi = double.MinValue; int better = 0; var clubs = new List<double>();
            foreach (var c in _clubs)
            {
                if (!c.TryGetValue(keys[i], out double v)) continue;
                clubs.Add(v); lo = Math.Min(lo, v); hi = Math.Max(hi, v);
                if (all[i].Less ? v < own - 1e-6 : v > own + 1e-6) better++;
            }
            o[i] = new Place(Guards.Middle(clubs).Value, lo, hi, 1 + better, clubs.Count, Score(own, Guards.Middle(clubs).Value, lo, hi, all[i].Less));
        }
        return o;
    }

    // A figure on the scale, 0 to 1: the worst club 0, 25% at 0.25, the median 0.5, 75% at 0.75, the best 1, evenly between each two. Level with the
    // median is always the half, also where that is the worst or the best there is
    internal static float Score(double v, Guards.Mids all, double lo, double hi, bool less)
    {
        double a = all.Low, m = all.Mid, b = all.High;
        if (less) (v, lo, a, m, b, hi) = (-v, -hi, -b, -m, -a, -lo);
        const double eps = 1e-6;
        if (Math.Abs(v - m) <= eps) return 0.5f;
        if (v <= lo + eps) return 0f;
        if (v >= hi - eps) return 1f;
        // only the best has 100, only the worst 0, also where the next is so close that it would round to it
        return Math.Clamp((float)(v < a ? 0.25 * (v - lo) / (a - lo) : v < m ? 0.25 + 0.25 * (v - a) / (m - a) : v <= b ? 0.5 + 0.25 * (v - m) / (b - m) : 0.75 + 0.25 * (v - b) / (hi - b)), 0.01f, 0.99f);
    }

    // ---- in words -----------------------------------------------------------------------------------------------------------------------------

    // A figure as the words need it: at and median from 0 (the league's worst) to 1 (its best)
    internal readonly struct Said
    {
        public readonly string Name; public readonly float At, Mid; public readonly int Rank, Of; public readonly bool Level;      // Level: reads the same as the median, so it is neither better nor worse
        public Said(string name, float at, float mid, int rank, int of, bool level = false) { Level = level; Name = name; At = at; Mid = mid; Rank = rank; Of = of; }
    }

    // The figures together against the league's median: 2 much better ... -2 much worse
    internal static (int Good, string Words) Verdict(IReadOnlyCollection<Said> all)
    {
        if (all.Count == 0) return (0, "");
        float d = all.Average(s => s.At - s.Mid);
        return d >= 0.25f ? (2, "Much better than the median") : d >= 0.08f ? (1, "Better than the median") : d > -0.08f ? (0, "Close to the median") : d > -0.25f ? (-1, "Worse than the median") : (-2, "Much worse than the median");
    }

    // The colour those words have, 0 to 1: one for each, whichever graph they stand under
    internal static float Shade(int good) => good switch { 2 => 0.85f, 1 => 0.7f, 0 => 0.5f, -1 => 0.25f, _ => 0.08f };

    // "Better than the median in 5 of 8 measures. In the top three for shots / game and pass %."
    internal static string Summary(IReadOnlyList<Said> all)
    {
        if (all.Count == 0) return "";
        int up = all.Count(s => !s.Level && s.At > s.Mid + 1e-4f), level = all.Count(s => s.Level || Math.Abs(s.At - s.Mid) <= 1e-4f);
        string o = $"Better than the median in {up} of {all.Count} measures{(level > 0 ? $", level with it in {level}" : "")}.";
        // three by name; how many more there are is said, so that the three never read as all of them
        string List(List<Said> l) { var n = l.Select(s => s.Name).Take(3).ToList(); if (l.Count > 4) n.Add(l.Count - 3 + " more"); else if (l.Count == 4) n.Add(l[3].Name); return n.Count < 2 ? string.Concat(n) : string.Join(", ", n.Take(n.Count - 1)) + " and " + n[^1]; }
        var top = all.Where(s => s.Rank > 0 && s.Rank <= 3 && s.At > s.Mid).OrderBy(s => s.Rank).ToList();
        var low = all.Where(s => s.Of >= 8 && s.Rank > s.Of - 3 && s.At < s.Mid).OrderByDescending(s => s.Rank).ToList();
        if (top.Count > 0) o += $" In the league's top three for {List(top)}.";
        if (low.Count > 0) o += $" In its bottom three for {List(low)}.";
        return o;
    }

    // One line a figure, those furthest from the median first: "Shots: 2nd of 20"
    internal static List<string> Points(IEnumerable<Said> all) =>
        all.Where(s => s.Rank > 0).OrderByDescending(s => Math.Abs(s.At - s.Mid)).Select(s => $"{s.Name}: {OppLeague.Ordinal(s.Rank)} of {s.Of}").ToList();
}
