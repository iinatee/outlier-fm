using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Outlier;

// 0.9.0: each club's own figures from FM's Team Analytics scatters, by competition and period, club and measure, so a graph
// can use another tile's measure (blocks for each shot faced) and know how many games a per-game figure rests on.
//
// Games: FM's per-game figures are whole counts over games played, so a club's games are a number that makes every one of
// its per-game counts whole. One measure alone may fit too small a number (12 shots in 6 games is also 2 in 1), so three
// measures or more are needed, and among the numbers that fit the one nearest the league's usual count is taken. 0.9.2 (its
// first run: 5 of 18 clubs unknown): with six measures or more, one or two that fit no number are left aside. No fit
// (FM rounds, or the figures are for part of a game) = unknown, and the graph then claims nothing about chance.
// No Unity or FM types (tests: ClubFiguresTests.cs).
internal static class ClubFigures
{
    private const int MaxGames = 60, MinMeasures = 3;
    private static readonly Dictionary<string, Dictionary<string, Dictionary<string, float>>> Scopes = new();   // scope -> club -> measure -> value
    private static readonly Dictionary<string, Dictionary<string, int>> GamesOf = new();   // worked out once per change
    private static readonly Regex CountRe = new(@"\bper (game|match)\b", RegexOptions.IgnoreCase), NotCountRe = new(@"Expected|%|Ratio|Rate|Average|Yards|Per Defensive Action|Distance", RegexOptions.IgnoreCase);

    internal static int Version { get; private set; }
    internal static string Odd { get; private set; } = "";   // for the log: measures left aside, and for how many clubs

    internal static bool IsCount(string label) => !string.IsNullOrEmpty(label) && CountRe.IsMatch(label) && !NotCountRe.IsMatch(label);

    // One axis: every club's value by name. True when it changed anything.
    internal static bool Feed(string scope, string label, IEnumerable<(string Club, float V)> values)
    {
        string s = LeagueFigures.Norm(scope), m = LeagueFigures.Norm(label);
        if (s.Length == 0 || m.Length == 0 || values == null) return false;
        if (!Scopes.TryGetValue(s, out var clubs)) Scopes[s] = clubs = new();
        // counts keep a mark in their key, so Games() needs no second look at the label
        string key = (IsCount(label) ? "#" : "") + m;
        bool changed = false;
        foreach (var (club, v) in values)
        {
            string c = LeagueFigures.Norm(club);
            if (c.Length == 0 || float.IsNaN(v) || float.IsInfinity(v)) continue;
            if (!clubs.TryGetValue(c, out var row)) clubs[c] = row = new();
            if (row.TryGetValue(key, out var old) && old == v) continue;
            row[key] = v;
            changed = true;
        }
        if (changed) { Version++; GamesOf.Remove(s); }
        return changed;
    }

    internal static float Get(string scope, string label, string club)
    {
        string m = LeagueFigures.Norm(label);
        return Scopes.TryGetValue(LeagueFigures.Norm(scope), out var clubs) && clubs.TryGetValue(LeagueFigures.Norm(club), out var row)
            && (row.TryGetValue(m, out var v) || row.TryGetValue("#" + m, out v)) ? v : float.NaN;
    }

    // Games the club has played in that competition and period, or NaN when the figures don't say.
    internal static float Games(string scope, string club)
    {
        string s = LeagueFigures.Norm(scope);
        if (!Scopes.TryGetValue(s, out var clubs)) return float.NaN;
        if (!GamesOf.TryGetValue(s, out var g)) GamesOf[s] = g = Work(clubs);
        return g.TryGetValue(LeagueFigures.Norm(club), out int n) ? n : float.NaN;
    }

    private static bool Whole(float v, int n) => Math.Abs((double)v * n - Math.Round((double)v * n)) < 0.0005 * n;

    private static Dictionary<string, int> Work(Dictionary<string, Dictionary<string, float>> clubs)
    {
        var fits = new Dictionary<string, List<int>>();
        Odd = "";
        var odd = new Dictionary<string, int>();
        foreach (var (club, row) in clubs)
        {
            var counts = row.Where(kv => kv.Key[0] == '#' && kv.Value > 0f).GroupBy(kv => kv.Value).Select(g => g.First()).ToList();
            if (counts.Count < MinMeasures) continue;
            var hit = Enumerable.Range(1, MaxGames).Select(n => (N: n, C: counts.Count(kv => Whole(kv.Value, n)))).ToList();
            // all of them; or, from many, all but a few that no number fits better
            int best = hit.Max(q => q.C), spare = counts.Count >= 6 ? counts.Count / 4 : 0;
            if (best < counts.Count - spare) continue;
            fits[club] = hit.Where(q => q.C == best).Select(q => q.N).ToList();
            if (best < counts.Count) foreach (var kv in counts.Where(kv => !Whole(kv.Value, fits[club][0]))) odd[kv.Key] = odd.GetValueOrDefault(kv.Key) + 1;
        }
        if (odd.Count > 0) Odd = string.Join(", ", odd.OrderByDescending(kv => kv.Value).Select(kv => kv.Key.Substring(1) + " " + kv.Value));
        var res = new Dictionary<string, int>();
        if (fits.Count == 0) return res;
        var low = fits.Values.Select(l => l[0]).OrderBy(n => n).ToList();
        int usual = low[low.Count / 2];
        foreach (var (club, l) in fits) res[club] = l.OrderBy(n => Math.Abs(n - usual)).ThenByDescending(n => n).First();
        return res;
    }

    // With LeagueFigures: another save, a match, or the game moving on.
    internal static void Clear()
    {
        if (Scopes.Count == 0) return;
        Scopes.Clear(); GamesOf.Clear();
        Version++;
    }
}
