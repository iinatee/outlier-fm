using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Outlier;

// 0.10.9 (WTS idea 19, the owner 21 Dec 22:08 "All five, in the doc's order"): the league's per-90 leaders under the league
// table on Competitions > Overview (CompLeaders.cs draws them). Pure (no Unity or FM types), so the ranking, the rows that
// fit and the name that fits are tested without the game.
internal static class LeagueLeaders
{
    // Two tables side by side; where there is room for fewer rows the first ones stay. Keys are League.Measures keys.
    public static readonly (string Label, string Key)[] WithBall =
    {
        ("xG", "xG"), ("xA", "xA"), ("Key passes", "KP"), ("Prog. passes", "Prog"), ("Dribbles", "Drb"),
    };
    public static readonly (string Label, string Key)[] WithoutBall =
    {
        ("Tackles", "Tck"), ("Interceptions", "Int"), ("Poss. won", "PossW"), ("Pressures", "Press"), ("Headers won", "Hdr"),
    };

    public sealed class Player
    {
        public string Name = "", Team = "";
        public float[] Values;   // League.Known.Values: the measures, then position, then minutes
        public object Tag;       // the caller's own record of the player
    }

    // The n best a 90 at one measure among the players with at least minMinutes (minutes at index minI). A player
    // with no figure (NaN, infinity) or too few minutes never ranks; ties go to more minutes, then by name
    // (Leaders.Top), so the order never changes from one build to the next.
    public static List<Player> Top(IEnumerable<Player> players, int measure, int minI, float minMinutes, int n)
    {
        var who = new Dictionary<Leaders.Entry, Player>();
        foreach (var p in players)
        {
            if (p?.Values == null || measure < 0 || measure >= p.Values.Length || minI < 0 || minI >= p.Values.Length) continue;
            float mins = p.Values[minI];
            if (float.IsNaN(mins) || float.IsInfinity(mins) || mins < minMinutes) continue;
            who[new Leaders.Entry { Name = p.Name ?? "", V = p.Values[measure], Minutes = mins }] = p;
        }
        return Leaders.Top(who.Keys, n).Select(e => who[e]).ToList();
    }

    // Rows of rowH that fit in height after the fixed part (caption, headings, margins), at most max; 0 when none fit.
    public static int RowsFit(float height, float fixedH, float rowH, int max)
    {
        if (float.IsNaN(height) || rowH <= 0f || height <= fixedH) return 0;
        return Math.Max(0, Math.Min(max, (int)Math.Floor((height - fixedH) / rowH + 1e-4)));
    }

    // The page's competition is the league Outlier read (the managed club's division): the same name, case and spacing
    // aside. Only an exact match counts: "League One" must never stand for "Scottish League One".
    public static bool SameCompetition(string page, string league)
    {
        string a = Norm(page), b = Norm(league);
        return a.Length > 0 && a == b;
    }

    private static string Norm(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        var parts = s.Trim().ToLowerInvariant().Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
        return string.Join(" ", parts);
    }

    // The whole name where it fits the width (perChar: a rough width a character), else the short form ("M. Reyna").
    public static string Fit(string full, float width, float perChar)
    {
        full = (full ?? "").Trim();
        if (full.Length * perChar <= width) return full;
        int sp = full.IndexOf(' ');
        return sp <= 0 ? full : full.Substring(0, 1) + ". " + full.Substring(sp + 1);
    }

    public static string Rate(float v) => float.IsNaN(v) || float.IsInfinity(v) ? "-" : v.ToString("0.00", CultureInfo.InvariantCulture);
}
