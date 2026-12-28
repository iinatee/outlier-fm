using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Outlier;

// WTS idea 20 (owner 21 Dec 22:08 "All five, in the doc's order"): the figures of the last-20 rating strip on a player's
// profile (RatingStrip.cs draws it), from FM's own form list (Player.Form.PlayerFormFixturesList: MatchRating and the
// fixture's date and teams). No game types here (tests).
internal static class RatingForm
{
    internal const int Max = 20;

    internal sealed class Match
    {
        public float Rating = float.NaN;   // NaN: no rating (an unused sub, a match not rated)
        public long DateKey;               // FM's date struct number (Data1): later is larger; 0 not known
        public int Index;                  // place in FM's list
        public string Date = "", Home = "", Away = "";
    }

    // FM's rating as a 1-10 figure: 0 or less is none; a figure over 10.5 is taken as tenths (70 -> 7.0).
    internal static float Norm(double v)
    {
        if (double.IsNaN(v) || double.IsInfinity(v) || v <= 0) return float.NaN;
        if (v > 10.5) v /= 10.0;
        if (v > 10.5) return float.NaN;
        return (float)Math.Round(v, 2);
    }

    // The number in FM's date text 'GameDate { Data1 = 266540813, ... }' (0 when not one).
    internal static long DateKey(string s)
    {
        if (string.IsNullOrEmpty(s)) return 0;
        int i = s.IndexOf("Data1", StringComparison.Ordinal);
        if (i < 0) return 0;
        i += 5;
        while (i < s.Length && (s[i] == ' ' || s[i] == '=' || s[i] == ':')) i++;
        int j = i;
        while (j < s.Length && char.IsDigit(s[j])) j++;
        return j > i && long.TryParse(s.Substring(i, j - i), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : 0;
    }

    // Oldest first, newest last, at most Max: by FM's dates where every match has one, else in FM's list order as given
    // (newestFirst: FM's list starts with the latest match).
    internal static List<Match> Order(IEnumerable<Match> matches, bool newestFirst)
    {
        var l = matches.Where(m => m != null).ToList();
        if (l.Count > 0 && l.All(m => m.DateKey > 0)) l = l.OrderBy(m => m.DateKey).ThenBy(m => m.Index).ToList();
        else { l = l.OrderBy(m => m.Index).ToList(); if (newestFirst) l.Reverse(); }
        if (l.Count > Max) l = l.Skip(l.Count - Max).ToList();
        return l;
    }

    internal static float Average(IEnumerable<Match> l)
    {
        var r = l.Where(m => !float.IsNaN(m.Rating)).Select(m => m.Rating).ToList();
        return r.Count == 0 ? float.NaN : r.Average();
    }

    // The scale, the same for every player and written beside the bars.
    internal const int Low = 5, High = 9;

    // How high a rating stands on it (h high); outside it, at its end.
    internal static float At(float rating, float h) => Math.Clamp((rating - Low) / (High - Low), 0f, 1f) * h;

    // A bar's height: as its rating stands on the scale; 5.0 and below a stub of 3, to be seen at all.
    internal static float Height(float rating, float h) => float.IsNaN(rating) ? 0 : Math.Max(3f, At(rating, h));

    // The height the bars have in a row of this height, with what stands over and under them; before FM has laid the row out, a plain one.
    internal static float Room(float row, float rest) => float.IsNaN(row) || row < rest + 30f ? 60f : row - rest;

    // No matches in FM's list. FM keeps them one by one for some players only (its own Form box says "Data not being tracked" then),
    // so a player who has played this season isn't one without a rated match (test run of 0.48.0). games: NaN when not known.
    internal static string Nothing(double games) => games > 0 ? "No match ratings kept by FM" : "No matches rated yet";

    // Appearances as FM gives them: a number, or words with the ones as a substitute apart ("9 (3)").
    internal static double Games(double? number, string words)
    {
        if (number is { } n && !double.IsNaN(n)) return n;
        var m = System.Text.RegularExpressions.Regex.Matches(words ?? "", @"\d+");
        return m.Count == 0 ? double.NaN : m.Sum(x => double.Parse(x.Value, CultureInfo.InvariantCulture));
    }

    internal static string Unrated(int n) => n == 1 ? "1 without a rating" : n + " without a rating";

    // The match in the hint's title: its teams, or its place when FM gave none.
    internal static string Title(Match m, int at) => m.Home != "" && m.Away != "" ? $"{m.Home} v {m.Away}" : m.Home != "" || m.Away != "" ? m.Home + m.Away : $"Match {at + 1}";

    // The strip's summary: rated matches, their average, the last five's against it, best and worst.
    internal static (int Rated, float Avg, float Last5, float Best, float Worst) Sum(List<Match> ordered)
    {
        var rated = ordered.Where(m => !float.IsNaN(m.Rating)).ToList();
        if (rated.Count == 0) return (0, float.NaN, float.NaN, float.NaN, float.NaN);
        var last5 = rated.Skip(Math.Max(0, rated.Count - 5)).ToList();
        return (rated.Count, rated.Average(m => m.Rating), last5.Average(m => m.Rating), rated.Max(m => m.Rating), rated.Min(m => m.Rating));
    }

    internal static string Fmt(float v) => float.IsNaN(v) ? "-" : v.ToString("0.00", CultureInfo.InvariantCulture);
}
