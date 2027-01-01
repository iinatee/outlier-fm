using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// Careers to try Over Time and Past Seasons with (also in Outlier.Tests): two and a half made-up seasons with a better shape from the winter on, one just begun, and a page before anything is read
internal static class Overs
{
    internal const string Us = "Crystal Palace"; internal static readonly int Today = BookRule.Day(new DateTime(2027, 2, 20));
    private static readonly string[] Clubs = "Crystal Palace|Nottingham Forest|Brentford|Leeds|Everton|Spurs|Fulham|Wolves|Chelsea|Burnley|Aston Villa|Liverpool|Sunderland|Newcastle|Brighton|West Ham|Man Utd|Bournemouth|Arsenal|Man City".Split('|');
    private static readonly (string Name, int Pos)[] Men = { ("Dean Henderson", 1), ("Daniel Mu\u00f1oz", 32), ("Maxence Lacroix", 16), ("Chris Richards", 16), ("Tyrick Mitchell", 64), ("Adam Wharton", 128), ("Daichi Kamada", 128), ("Isma\u00efla Sarr", 256), ("Yeremy Pino", 512), ("Eberechi Eze", 8192), ("Jean-Philippe Mateta", 16384), ("Edward Nketiah", 16384), ("Jefferson Lerma", 128), ("Will Hughes", 1024) };

    internal static Book Career(int seasons = 3)
    {
        var r = new Random(7); var b = new Book { Career = "c", File = "f" }; double G(double mean, double sd) => Math.Max(0, mean + sd * Math.Sqrt(-2 * Math.Log(1 - r.NextDouble())) * Math.Cos(2 * Math.PI * r.NextDouble()));
        for (int s = 0; s < seasons; s++)
        {
            int y = 2027 - seasons + s; var from = new DateTime(y, 8, 16); int n = s == seasons - 1 ? 27 : 46;
            for (int i = 0; i < n; i++)
            {
                bool now = s == seasons - 1 && i >= 19, mid = s == seasons - 1 && i >= 8; double k = now ? 1.5 : 1, xg = G(1.1 * k + s * 0.1, 0.35), xga = G(1.5 / k, 0.4); var shape = now ? "3-4-2-1" : mid ? "4-4-2" : "4-3-3"; bool cup = i % 9 == 4, far = i % 9 == 7; var at = from.AddDays(i * (s == seasons - 1 ? 6.8 : 6));
                var m = new BookMatch { Day = BookRule.Day(at), Team = Us, Opp = Clubs[1 + (i * 7 + s) % 19], Comp = cup ? "FA Cup" : far ? "UEFA Champions League" : "Premier League", Shape = shape, Tactic = "Mine", Home = i % 2 == 0, For = (int)Math.Round(xg), Against = (int)Math.Round(xga * 0.9), Place = 1 + (i * 7 + s) % 19 }; double pa = G(460, 40), ta = G(19, 3), ha = G(32, 5);
                double[] Side(double x, double p) { var v = new double[SeasonT.Length]; Array.Fill(v, double.NaN); void Put(string key, double q) => v[Array.IndexOf(SeasonT, key)] = Math.Round(q, 3); Put("ExpectedGoals", x); Put("TotalShots", Math.Round(x * 9)); Put("ShotsOnTarget", Math.Round(x * 3)); Put("ChancesCreated", Math.Round(x)); Put("TotalPossession", p); Put("PassAttempts", Math.Round(pa)); Put("PassCompleted", Math.Round(pa * (0.8 + k * 0.02))); Put("ProgressivePasses", Math.Round(38 * k)); Put("OppositionPassesPerDefensiveAction", 13 / k); Put("TackleCompleted", Math.Round(ta * 0.75)); Put("HeaderCompleted", Math.Round(ha * 0.6)); return v; }
                m.Us = Book.Row(b.TeamKeys, SeasonT, Side(xg, 47 + (now ? 4 : 0) + r.Next(6))); m.Them = Book.Row(b.TeamKeys, SeasonT, Side(xga, 50));
                for (int q = 0; q < Men.Length; q++)
                {
                    bool first = q < 11; if (!first && (q + i) % 3 != 0) continue; double f = now ? 0.8 + (q * 5 % 7) * 0.16 : 1; double[] v = SeasonM.Select((key, j) => key == "TotalRating" ? Math.Round(6.8 * (0.9 + f * 0.1), 2) : key == "DistanceRan" ? 9.8 : key.EndsWith("Attempts") || key.EndsWith("Attempted") ? 45 : key == "PassCompleted" ? 36 : key.Contains("Expected") ? Math.Round(G(0.15 * f, 0.08), 3) : Math.Round(G(1.6 * f, 1))).ToArray();
                    m.Men.Add(new BookMan { Rec = q, Name = Men[q].Name, Pos = Men[q].Pos, Role = 1L << q, Began = first, Mins = first ? 90 - (q % 4 == 3 ? 22 : 0) : 24, V = Book.Row(b.ManKeys, SeasonM, v) });
                }
                b.Put(m);
            }
            League(b, y, s == seasons - 1 ? Today : BookRule.Day(new DateTime(y + 1, 5, 30)), r, s);
        }
        return b;
    }
    internal static void League(Book b, int y, int day, Random r, int s)
    {
        var l = new BookLeague { Day = day, Ends = BookRule.Day(new DateTime(y + 1, 6, 20)), Comp = "Premier League" }; var names = ScoreRule.Raws.Select(q => q.Key).Concat(new[] { "pos", "min", "rating" }).ToArray(); int[] at = { 1, 16, 16, 32, 64, 128, 1024, 256, 512, 8192, 16384, 16384, 128, 1024, 16, 32 };
        for (int c = 0; c < Clubs.Length; c++)
        {
            double good = c == 0 ? 0.35 + s * 0.15 : ((c * 7 + s * 3) % 20) / 20.0; l.Clubs.Add(new BookClub { Name = Clubs[c], V = { ["shotspergame"] = 8 + good * 9, ["passcompletionratio%"] = 74 + good * 15, ["expectedgoalsagainstpergame"] = 2 - good * 1.2, ["oppositionpassesperdefensiveaction"] = 17 - good * 8, ["possessionwonpergame"] = 52 + good * 14, ["possession"] = 40 + good * 20 } });
            for (int i = 0; i < 16; i++)
            {
                var v = names.Select((k, j) => k == "pos" ? at[i] : k == "min" ? 400 + r.Next(2400) : k == "rating" ? 6.4 + good + r.NextDouble() * 0.4 : k.EndsWith('%') ? 0.6 + r.NextDouble() * 0.3 : k == "Dist" ? 9.3 + r.NextDouble() * 1.2 : k is "xG" or "npxG" or "xA" ? 0.05 + good * 0.1 + r.NextDouble() * 0.12 : k == "Prog" ? 2.5 + good * 2 + r.NextDouble() : k is "Sh" ? 0.6 + good + r.NextDouble() * 0.4 : k is "SoT" or "CC" ? 0.1 + good * 0.3 + r.NextDouble() * 0.1 : 0.8 + good + r.NextDouble() * 1.2).ToArray();
                l.Men.Add(new BookPlayer { Rec = c * 100 + i, Club = c, Name = c == 0 && i < Men.Length ? Men[i].Name : $"Player {c}-{i}", V = Book.Row(b.LeagueKeys, names, v) }); if (c == 0 && i < Men.Length) l.Men[^1].V[b.LeagueKeys.IndexOf("pos")] = Men[i].Pos;
            }
        }
        b.Leagues.Add(l);
    }
    internal static readonly string[] SeasonT = { "ExpectedGoals", "TotalShots", "ShotsOnTarget", "ChancesCreated", "TotalPossession", "PassAttempts", "PassCompleted", "ProgressivePasses", "OppositionPassesPerDefensiveAction", "TackleCompleted", "HeaderCompleted" };
    internal static readonly string[] SeasonM = { "Goals", "Assists", "TotalRating", "TotalShots", "ShotsOnTarget", "ExpectedGoals", "NonPenaltyExpectedGoals", "ExpectedAssists", "KeyPasses", "OpenPlayKeyPasses", "ChancesCreated", "OpenPlayCrossesCompleted", "OpenPlayCrossesAttempted", "ProgressivePasses", "DribblesMade", "PassCompleted", "PassAttempts", "PossessionLost", "PossessionWon", "PressuresCompleted", "TackleCompleted", "TackleAttempts", "KeyTackles", "Interceptions", "HeaderCompleted", "HeaderAttempts", "KeyHeaders", "Clearances", "ShotsBlockedDefending", "FoulsMade", "FoulsAgainst", "GoalMistakes", "Sprints", "DistanceRan", "ShotsFaced", "TotalSaves", "SavesHeld", "Conceded", "YellowCardedInMatch", "RedCardedInMatch" };

    private static Named Who(string n) => new(n) { Ref = "p_elmar" };
    internal static IEnumerable<(string, OverFacts, OverPick)> All()
    {
        var b = Career(); IEnumerable<(string, OverPick)> L() { yield return ("tactic", new()); yield return ("first", new() { Period = "tactic:0" }); yield return ("last5", new() { Period = "5", With = "same" }); yield return ("season", new() { Period = "jan", With = "season" }); yield return ("lastyear", new() { Period = "all", With = "last" }); yield return ("cup", new() { Comp = "UEFA Champions League", Period = "all" }); yield return ("man", new() { Man = "Adam Wharton" }); yield return ("menu", new() { Menu = "comp" }); yield return ("menu-season", new() { Menu = "season", Period = "own", A0 = 2, A1 = 9, B0 = 12, B1 = 20 }); yield return ("past", new() { Past = true, Season = "2025/26" }); yield return ("past-man", new() { Past = true, Man = "Isma\u00efla Sarr" }); yield return ("league", new() { Past = true, Whole = true, Season = "2025/26" }); yield return ("old", new() { Season = "2024/25" }); }
        foreach (var (n, p) in L()) yield return (n, OverRule.Work(b, p, Us, Today), p); var few = Career(1); few.Matches.RemoveRange(2, few.Matches.Count - 2); few.Leagues.Clear(); yield return ("few", OverRule.Work(few, new(), Us, Today), new()); yield return ("few-past", OverRule.Work(few, new() { Past = true }, Us, Today), new() { Past = true }); yield return ("none", OverRule.Work(new Book(), new(), Us, Today), new());
    }
    internal static IEnumerable<(string, Bx)> Pages(float w = 2061, float h = 889) { foreach (var (n, f, p) in All()) yield return ("over-" + n, OverPlan.Build(f, p, w, h, Who, true, n == "none" ? 31 : 0)); }
    // as 16:9 has them: the same page, a sixth smaller
    internal static IEnumerable<(string, Bx)> Close() { PageScale.Fit(1680, 860, OverPlan.MinW, OverPlan.MinH, out float w, out float h, out float k); return Pages(w, h).Select(q => (q.Item1 + "-169", PageScale.Shrink(q.Item2, k))); }
}
