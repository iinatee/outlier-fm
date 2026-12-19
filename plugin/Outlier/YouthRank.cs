using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Outlier;

// The Youth Setup overview's youth table (Youth.cs, 0.7.85): FM's First Team Candidates list is the staff's
// recommendations, often one or two players in a panel 570 units tall (0.7.82 run: one row, ~510 units empty). Under a
// short list, the room left shows the club's youth teams' players this season, best average rating first, with each
// team's size, age and average rating above them. Who counts: a rating and three games or more; while fewer than four
// players have three games (early in a season), everyone with a game. Pure C#, tested without Unity (Outlier.Tests).
internal static class YouthRank
{
    internal sealed class P
    {
        public string Name = "", Team = "", AppsText = "";
        public float Age = float.NaN, Apps = float.NaN, Rating = float.NaN;
    }

    internal const int MinApps = 3, MinPlayers = 4;

    private static bool Played(P p) => !float.IsNaN(p.Rating) && p.Rating > 0f && !float.IsNaN(p.Apps) && p.Apps >= 1f;

    // The fewest games a ranked player has: MinApps, or 1 while fewer than MinPlayers have MinApps.
    internal static int MinGames(IEnumerable<P> all)
        => all.Count(p => Played(p) && p.Apps >= MinApps) >= MinPlayers ? MinApps : 1;

    internal static List<P> Rank(IEnumerable<P> all)
    {
        var list = all.Where(Played).ToList();
        int min = MinGames(list);
        return list.Where(p => p.Apps >= min)
                   .OrderByDescending(p => p.Rating).ThenByDescending(p => p.Apps).ThenBy(p => p.Name, StringComparer.Ordinal)
                   .ToList();
    }

    // FM's appearances as it writes them: "12 (3)" is 12 starts and 3 as a substitute (15 games), "-" none.
    internal static float Apps(string s)
    {
        s = s?.Trim() ?? "";
        if (s == "-") return 0f;
        int i = 0, a = 0;
        while (i < s.Length && char.IsDigit(s[i])) a = a * 10 + (s[i++] - '0');
        if (i == 0) return float.NaN;
        int open = s.IndexOf('(', i), close = open < 0 ? -1 : s.IndexOf(')', open + 1);
        if (open >= 0 && close > open && int.TryParse(s.Substring(open + 1, close - open - 1).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int b))
            return a + b;
        return a;
    }

    // FM's average rating as text ("6.92"; "-" or 0 for a player who has not played).
    internal static float Rating(string s)
    {
        s = s?.Trim().Replace(',', '.') ?? "";
        if (!float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out float r) || r <= 0f) return float.NaN;
        return r;
    }

    // A youth team's name without its club's: "Roda JC Kerkrade U19s" -> "U19s" (never empty).
    internal static string Tag(string team, string club)
    {
        team = team?.Trim() ?? "";
        club = club?.Trim() ?? "";
        if (club.Length > 0 && team.Length > club.Length + 1 && team.StartsWith(club + " ", StringComparison.Ordinal))
        {
            string t = team.Substring(club.Length + 1).Trim();
            if (t.Length > 0) return t;
        }
        return team;
    }

    internal static string TeamLine(string tag, int players, float avgAge, float avgRating)
    {
        var c = CultureInfo.InvariantCulture;
        string s = $"{tag}: {players} players";
        if (!float.IsNaN(avgAge)) s += ", average age " + avgAge.ToString("0.0", c);
        if (!float.IsNaN(avgRating)) s += ", average rating " + avgRating.ToString("0.00", c);
        return s;
    }

    // The table in a box: its title, the teams' line and the column heads, then rows of RowMin to RowMax, in two even
    // columns only where one would not hold everyone and the box is wide enough for two of ColMinW.
    internal const float TitleH = 28f, TeamsH = 22f, HeadH = 20f, Pad = 6f;
    internal const float RowMin = 26f, RowMax = 34f, ColMinW = 420f, ColGap = 24f;
    internal const int MinRows = 3;
    internal const float Fixed = TitleH + TeamsH + HeadH + Pad;
    internal const float MinHeight = Fixed + MinRows * RowMin;

    internal readonly struct Layout
    {
        public readonly int Cols, Per, Shown;
        public readonly float RowH;
        public Layout(int cols, int per, int shown, float rowH) { Cols = cols; Per = per; Shown = shown; RowH = rowH; }
    }

    internal static Layout Fit(float w, float h, int n)
    {
        float avail = h - Fixed;
        int perMax = avail <= 0f ? 0 : (int)Math.Floor(avail / RowMin + 1e-4f);
        if (n <= 0 || perMax < MinRows) return new Layout(0, 0, 0, 0f);
        int cols = n > perMax && w >= 2f * ColMinW + ColGap ? 2 : 1;
        int shown = Math.Min(n, cols * perMax);
        int per = (shown + cols - 1) / cols;
        float rowH = Math.Max(RowMin, Math.Min(RowMax, avail / per));
        return new Layout(cols, per, shown, rowH);
    }

    internal static float Used(Layout f) => Fixed + f.Per * f.RowH;
}
