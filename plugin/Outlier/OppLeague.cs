using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Outlier;

// 0.10.14 (the owner's pick 22 Dec 01:36, "Build it as drawn": screens/opposition/v1-overview-before-and-after.png): the
// figures of "Both sides in the league", the block OppPage puts in the empty right of the next opposition's Upcoming
// Match tile: each side's place, points, wins, draws and losses from FM's league table, its last five results, and
// points, goals scored and goals conceded a game side by side. No game types here (tests).
internal static class OppLeague
{
    internal sealed class Side
    {
        public string Name = "";
        public int Pos = -1, Played = -1, Won = -1, Drawn = -1, Lost = -1, Points = -1, Gd = int.MinValue;
        public int For = -1, Against = -1;   // from FM's "goals for and against" text, when it reads as two numbers
        public readonly List<char> Form = new();   // 'W', 'D', 'L' in FM's own order (as its Form bars)
        public bool HasRow => Played >= 0 && Points >= 0;
        public bool HasGoals => For >= 0 && Against >= 0;
    }

    // "1st", "2nd", "3rd", "4th", "11th", "12th", "13th", "21st", "22nd", "101st"
    internal static string Ordinal(int n)
    {
        if (n <= 0) return "-";
        int t = n % 100;
        string suf = t is >= 11 and <= 13 ? "th" : (n % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" };
        return n.ToString(CultureInfo.InvariantCulture) + suf;
    }

    // FM's league table row text for goals for and against (row.LeagueGoalsForAgainst, the match screen's broadcast
    // table): two whole numbers with anything between them ("21:9", "21-9", "21 - 9"). Null otherwise.
    internal static (int For, int Against)? Goals(string s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        var nums = new List<int>();
        int i = 0;
        while (i < s.Length)
        {
            if (char.IsDigit(s[i]))
            {
                int j = i;
                while (j < s.Length && char.IsDigit(s[j])) j++;
                if (j - i > 4) return null;
                nums.Add(int.Parse(s.Substring(i, j - i), CultureInfo.InvariantCulture));
                i = j;
            }
            else if (s[i] == '-' && nums.Count == 0) return null;   // "-3": a goal difference, not two figures
            else i++;
        }
        return nums.Count == 2 ? (nums[0], nums[1]) : null;
    }

    // One item of FM's Team.RecentFormValues: FM's own form bars switch on it (UpcomingMatchBlock_TeamFormRow: case 0
    // lost, 1 and 2 drawn, 3 won; the points a result is worth). '?' for anything else.
    internal static char Result(int v) => v switch { 0 => 'L', 1 or 2 => 'D', 3 => 'W', _ => '?' };

    // The same from an item's text, should FM hand the value over as a name or a number in text.
    internal static char Result(string s)
    {
        if (string.IsNullOrWhiteSpace(s)) return '?';
        s = s.Trim();
        if (int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n)) return Result(n);
        string l = s.ToLowerInvariant();
        if (l.StartsWith("w")) return 'W';
        if (l.StartsWith("d")) return 'D';
        if (l.StartsWith("l")) return 'L';
        return '?';
    }

    // "2nd · 18 pts · W6 D0 L0" (the parts FM answered)
    internal static string Record(Side s) =>
        (s.Won >= 0 && s.Drawn >= 0 && s.Lost >= 0)
            ? $"W{s.Won} D{s.Drawn} L{s.Lost}"
            : (s.Played >= 0 ? $"{s.Played} played" : "");

    internal static string Pts(Side s) => s.Points < 0 ? "" : s.Points == 1 ? "1 pt" : $"{s.Points} pts";

    internal sealed class Line
    {
        public string Label = "", Tip = "";
        public float Left = float.NaN, Right = float.NaN, Max, Offset;   // bars: (value + Offset) of Max
        public bool LowerBetter;
        public int Better;   // -1 left, 1 right, 0 level or unknown
        public string L => Fmt(Left);
        public string R => Fmt(Right);
        public float LeftShare => Share(Left + Offset, Max);
        public float RightShare => Share(Right + Offset, Max);
    }

    internal static string Fmt(float v) => float.IsNaN(v) ? "-" : v.ToString("0.00", CultureInfo.InvariantCulture);
    private static float Share(float v, float max) => float.IsNaN(v) || max <= 0 ? 0f : Math.Clamp(v / max, 0.04f, 1f);

    private static float PerGame(int x, int played) => x < 0 || played <= 0 ? float.NaN : (float)x / played;

    // The rows of "A GAME": points, then goals scored and conceded (or the goal difference, when FM's goals text does
    // not read as two numbers). None until both sides have played.
    internal static List<Line> Game(Side us, Side them)
    {
        var l = new List<Line>();
        if (us == null || them == null || us.Played <= 0 || them.Played <= 0) return l;
        void Add(string label, float a, float b, float floor, bool lower, string tip)
        {
            if (float.IsNaN(a) && float.IsNaN(b)) return;
            float hi = Math.Max(floor, Math.Max(float.IsNaN(a) ? 0 : a, float.IsNaN(b) ? 0 : b));
            int better = float.IsNaN(a) || float.IsNaN(b) || Math.Abs(a - b) < 0.005f ? 0 : (a < b) == lower ? -1 : 1;
            l.Add(new Line { Label = label, Left = a, Right = b, Max = hi, LowerBetter = lower, Better = better, Tip = tip });
        }
        Add("Points", PerGame(us.Points, us.Played), PerGame(them.Points, them.Played), 3f, false, "League points a game");
        if (us.HasGoals && them.HasGoals)
        {
            Add("Scored", PerGame(us.For, us.Played), PerGame(them.For, them.Played), 2.5f, false, "League goals scored a game");
            Add("Conceded", PerGame(us.Against, us.Played), PerGame(them.Against, them.Played), 2.5f, true, "League goals conceded a game (fewer is better)");
        }
        else if (us.Gd != int.MinValue && them.Gd != int.MinValue)
        {
            // a goal difference can be below 0: the bars show it from the lowest of the two
            float a = (float)us.Gd / us.Played, b = (float)them.Gd / them.Played;   // below 0 too
            int better = Math.Abs(a - b) < 0.005f ? 0 : a > b ? -1 : 1;
            float lo = Math.Min(0f, Math.Min(a, b)) - 0.25f, hi = Math.Max(1f, Math.Max(a, b));
            l.Add(new Line { Label = "Goal diff.", Left = a, Right = b, Max = hi - lo, Offset = -lo, Better = better, Tip = "League goal difference a game" });
        }
        return l;
    }
}
