using System;
using System.Collections.Generic;
using System.Globalization;

namespace Outlier;

// 0.10.7 (Nathan 21 Dec 22:59: "Average rating colours need a fix - they should be coloured the same as their percentile
// ranking when compared to other players in the league"): where an average rating stands among the league's. FM colours it by
// the whole number alone (6.00 to 6.99 one colour, 7.00 to 7.99 the next), so nearly every player had one of two colours.
//
// The league read hands over every player's average and minutes. A rating is looked up by the two decimals it is shown with,
// so the same figure has the same colour wherever it stands. A single match's rating is another thing (4.0 to 10.0 in one
// afternoon; no player averages 8.5) and keeps FM's bands.
//
// No Unity types here (tests).
internal static class Ratings
{
    internal const int MinPlayers = 20;
    // who the others are: 300+ minutes, as for every percentile; in a season's first weeks, 90+
    private static readonly int[] Minutes = { 300, 90 };

    private static int[] _pct;                                  // by the rating in hundredths, 0.00 to 10.00
    internal static bool Ready => _pct != null;
    internal static int Players { get; private set; }
    internal static int MinMinutes { get; private set; }
    internal static int Version { get; private set; }

    // No league to compare with. The version moves even when there was none: what waits for the read (CellColour) stops waiting.
    internal static void Clear() { _pct = null; Players = 0; Version++; }

    internal static void Read(IReadOnlyCollection<(float Rating, float Minutes)> all)
    {
        foreach (int least in Minutes)
        {
            var at = new int[1001];                             // players on each rating
            int n = 0;
            foreach (var (r, m) in all)
            {
                int h = Hundredths(r);
                if (h <= 0 || !(m >= least)) continue;
                at[h]++; n++;
            }
            if (n < MinPlayers) continue;
            var pct = new int[1001];
            for (int h = 0, below = 0; h <= 1000; below += at[h], h++) pct[h] = Scale.Percentile(below, at[h], n);
            _pct = pct; Players = n; MinMinutes = least; Version++;
            return;
        }
        Clear();
    }

    private static int Hundredths(float r) => r > 0f && r <= 10f ? (int)Math.Round(r * 100.0, MidpointRounding.AwayFromZero) : -1;

    // null: no rating, or no league to compare it with
    internal static int? Pct(float rating) { int h = Hundredths(rating); return _pct == null || h <= 0 ? null : _pct[h]; }

    // The best and the worst average of the group, for the log
    internal static string Span()
    {
        if (_pct == null) return "none";
        string F(int h) => (h / 100f).ToString("0.00", CultureInfo.InvariantCulture);
        return $"0-14 to {F(Array.FindLastIndex(_pct, p => p < 15))}, 45 from {F(Array.FindIndex(_pct, p => p >= 45))}, 90 from {F(Array.FindIndex(_pct, p => p >= 90))}, 100 from {F(Array.FindIndex(_pct, p => p >= 100))}";
    }

    // ---- FM's own cells --------------------------------------------------------------------------------------------

    // A figure as FM writes it ("7.15", "7,15", "14", and "12-15" for an attribute not fully known: its middle). NaN: none.
    internal static float Parse(string s)
    {
        s = (s ?? "").Trim().Replace(',', '.').Replace('\u2013', '-');
        if (s.Length == 0 || s.Length > 11) return float.NaN;
        int dash = s.IndexOf('-', 1 < s.Length ? 1 : 0);
        if (dash > 0)
        {
            float a = Parse(s.Substring(0, dash)), b = Parse(s.Substring(dash + 1));
            return (a + b) / 2f;
        }
        return char.IsDigit(s[0]) && float.TryParse(s, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out float f) ? f : float.NaN;
    }

    // Does a table's column hold average ratings? FM's names for them: average-rating, international-average-rating,
    // average-club-rating, average-rating-for-scope, loan-average-rating, int-avg-rating, last-five-(club-, national-)matches-rating;
    // "rating" is one match's, but for the best elevens of a season and of all time. Not ours: training-rating,
    // stats-last-match-rating, last-int-match-avg-rating, matchrating, star and staff ratings.
    internal static bool Average(string column, string view)
    {
        column = (column ?? "").ToLowerInvariant();
        if (column == "rating") return (view ?? "").IndexOf("BestXI", StringComparison.OrdinalIgnoreCase) >= 0;
        if (!column.EndsWith("rating") && !column.EndsWith("rating-for-scope") || column.Contains("training") || column.Contains("match-")) return false;
        return column.Contains("average") || column.Contains("avg") || column.Contains("matches-rating");
    }

    // A rating's pill outside a table: is it a single match's (or training's)? Told by the names FM gives the elements around
    // it, nearest first (the pill's own container, then its parents); every template of 27.2.1 with a pill was gone through.
    private static readonly string[] Single =
    {
        "AverageRating",             // PlayerMatchRatingCell, in a line-up during a match
        "Rating",                    // a match's player lists
        "PlayerOfTheMatchValue", "BindingExpect_MatchResult", "NotablePerformance",
        "OlrFormCard", "BasicData",  // a bar of the form chart and its tip
        "in-match", "TrnRating",
    };
    internal static bool OneMatch(IReadOnlyList<string> around)
    {
        if (around.Count > 0 && around[0] == "AvgRating") return true;   // a match a scout watched
        foreach (string n in around) if (Array.IndexOf(Single, n) >= 0) return true;
        return false;
    }
}
