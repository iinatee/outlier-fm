using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// 0.18, Competition Analytics (Nathan 23 Dec 2026, of 0.17's three pages: "This doesn't really make sense and isn't much cleaner. UCL the same"; "Can we
// combine it with the data hub somehow."; 18:38 "Build it as drawn": Fm Skin/screens/competitions/stats-v3-data-hub): one competition on one page. What
// is known of its teams and players, the columns they are compared by, and who stands where. The page: CompStatsPlan; what is asked of FM: CompStats.
// No Unity or FM types here (tests: CompStatsTests.cs).

internal sealed class CsTeam
{
    public Named Who = new(); public bool Ours; public int Pos;        // Pos: its place in the table; 0: not in it
    public double Points = double.NaN, Games = double.NaN, For = double.NaN, Against = double.NaN;
    public readonly Dictionary<string, double> V = new();              // FM's figures of the competition, in all: xg, xga, poss, cs, yel
    public readonly Dictionary<string, double> Graph = new();          // those of the Data Hub's graphs, by FM's name for them (ClubFigures)
}

internal sealed class CsPlayer
{
    public Named Who = new(); public CsTeam Team; public bool Ours;
    public readonly Dictionary<string, double> V = new();              // goals, assists, rat, pom, cs
}

internal sealed class CsFacts
{
    public Named Comp = new() { Kind = 2 };
    public readonly List<Named> Comps = new(); public int At = -1;     // the competitions to choose from, where there are any, and which one this is
    public readonly List<CsTeam> Teams = new();                        // those in its table, in that order
    public readonly List<CsPlayer> Players = new();
    public bool Mixed;                                                 // FM's figures count other rounds than the table: only the table's are the teams'
    public bool Qualifying;                                            // and those are qualifying rounds
    public bool TableIn, PlayersIn, Settled, None;                     // None: it has not begun
    public uint Tint = 0x4A5568;                                       // the club's colour
}

// What is chosen on the page
internal sealed class CsPick { public string Tab = CompStatsRule.Overview, Sort = "", List = ""; public bool Back; }   // List: the one shown whole; Back: worst first

// A column of the comparison
internal sealed class CsCol
{
    public string Tab = "", Key = "", Name = "", Unit = ""; public bool Low;   // Low: less is better
    public byte Way;                                                   // 0 whole, 1 one decimal, 2 two, 3 per cent
    public double From;                                                // where its bars begin
    public Func<CsTeam, double> Of;
    public string Say(double v) => double.IsNaN(v) ? "-" : Way == 3 ? Math.Round(v).ToString("0", Sheet.Inv) + "%" : v.ToString(Way switch { 0 => "#,0", 1 => "0.0", _ => "0.00" }, Sheet.Inv);
}

internal static class CompStatsRule
{
    internal const string Overview = "Overview", Attack = "Attack", Passing = "Passing", Defence = "Defence";
    internal static readonly string[] Tabs = { Overview, Attack, Passing, Defence };
    internal const int Columns = 4;

    private static double Get(Dictionary<string, double> d, string k) => d.TryGetValue(k, out double v) ? v : double.NaN;
    private static double Each(CsTeam t, double v) => t.Games > 0 ? v / t.Games : double.NaN;
    private static double Share(double a, double b) => a + b > 0 ? 100 * a / (a + b) : double.NaN;
    // The first of FM's names there is a figure by
    private static double Any(CsTeam t, params string[] names) { foreach (string n in names) if (Get(t.Graph, n) is var v && !double.IsNaN(v)) return v; return double.NaN; }

    private const string Done = "Passes Completed", DoneBy = "Passes Completed Against", Third = "Final Third Passes For per game", ThirdBy = "Final Third Passes Against per game";
    // The names as FM has them on its graphs
    internal static readonly string[] Graphs =
    {
        "Shots per Game", "Shots on Target per Game", "Conversion Rate (%)", "Expected Goals per Shot", "Set piece goals scored",
        Done, DoneBy, "Pass Completion Ratio (%)", "Pass Completion (%)", "Passes Attempted per Game", Third, ThirdBy,
        "Shots Faced per Game", "Opposition Passes Per Defensive Action", "Tackles Won Ratio (%)", "Opposition Conversion Rate (%)",
    };

    // In the order they are wanted: a tab has the first four there are figures for
    internal static readonly CsCol[] All =
    {
        new() { Tab = Overview, Key = "gf", Name = "Goals scored", Unit = "a game", Way = 1, Of = t => Each(t, t.For) },
        new() { Tab = Overview, Key = "ga", Name = "Goals conceded", Unit = "a game", Way = 1, Low = true, Of = t => Each(t, t.Against) },
        new() { Tab = Overview, Key = "xg", Name = "Chances created", Unit = "xG a game", Way = 2, Of = t => Each(t, Get(t.V, "xg")) },
        new() { Tab = Overview, Key = "xga", Name = "Chances allowed", Unit = "xG a game", Way = 2, Low = true, Of = t => Each(t, Get(t.V, "xga")) },
        new() { Tab = Attack, Key = "shots", Name = "Shots", Unit = "a game", Way = 1, Of = t => Any(t, "Shots per Game") },
        new() { Tab = Attack, Key = "sot", Name = "Shots on target", Unit = "a game", Way = 1, Of = t => Any(t, "Shots on Target per Game") },
        new() { Tab = Attack, Key = "xgs", Name = "Chance quality", Unit = "xG a shot", Way = 2, Of = t => Any(t, "Expected Goals per Shot") },
        new() { Tab = Attack, Key = "conv", Name = "Shots scored", Unit = "of all shots", Way = 3, Of = t => Any(t, "Conversion Rate (%)") },
        new() { Tab = Attack, Key = "sp", Name = "Set piece goals", Unit = "in all", Of = t => Any(t, "Set piece goals scored") },
        new() { Tab = Passing, Key = "share", Name = "Share of the passes", Unit = "in their games", Way = 3, Of = t => Share(Any(t, Done), Any(t, DoneBy)) },
        new() { Tab = Passing, Key = "comp", Name = "Pass completion", Unit = "bars from 60%", Way = 3, From = 60, Of = t => Any(t, "Pass Completion Ratio (%)", "Pass Completion (%)") },
        new() { Tab = Passing, Key = "pass", Name = "Passes", Unit = "a game", Of = t => Any(t, "Passes Attempted per Game") },
        new() { Tab = Passing, Key = "third", Name = "Final third share", Unit = "in their games", Way = 3, Of = t => Share(Any(t, Third), Any(t, ThirdBy)) },
        new() { Tab = Passing, Key = "poss", Name = "Possession", Unit = "average", Way = 3, Of = t => Get(t.V, "poss") },
        new() { Tab = Defence, Key = "faced", Name = "Shots faced", Unit = "a game", Way = 1, Low = true, Of = t => Any(t, "Shots Faced per Game") },
        new() { Tab = Defence, Key = "ppda", Name = "Passes let through", Unit = "per challenge", Way = 1, Low = true, Of = t => Any(t, "Opposition Passes Per Defensive Action") },
        new() { Tab = Defence, Key = "tck", Name = "Tackles won", Unit = "of all tackles", Way = 3, Of = t => Any(t, "Tackles Won Ratio (%)") },
        new() { Tab = Defence, Key = "cs", Name = "Clean sheets", Unit = "in all", Of = t => Get(t.V, "cs") },
        new() { Tab = Defence, Key = "oconv", Name = "Shots let in", Unit = "of those faced", Way = 3, Low = true, Of = t => Any(t, "Opposition Conversion Rate (%)") },
        new() { Tab = Defence, Key = "yel", Name = "Yellow cards", Unit = "in all", Low = true, Of = t => Get(t.V, "yel") },
    };
    private static readonly CsCol[] Totals =
    {
        new() { Tab = Overview, Key = "gf", Name = "Goals scored", Of = t => t.For }, new() { Tab = Overview, Key = "ga", Name = "Goals conceded", Low = true, Of = t => t.Against },
    };

    // A cup's table of many teams after a few games: goals in all, and nothing FM counts other rounds in
    internal static bool Halves(CsFacts f) => f.Teams.Count > 24;

    // A figure some of the teams are without says nothing of who is best. Those that have not played yet have none of any
    private static bool There(CsFacts f, CsCol c)
    {
        int of = 0, has = 0;
        foreach (var t in f.Teams) if (t.Games > 0) { of++; if (!double.IsNaN(c.Of(t))) has++; }
        return of > 1 && has >= of - (of >= 10 ? 1 : 0);
    }
    internal static List<CsCol> ColumnsOf(CsFacts f, string tab)
    {
        if (Halves(f)) return tab == Overview ? Totals.ToList() : new();
        var l = All.Where(c => c.Tab == tab && There(f, c)).ToList();
        // the share of the passes says what possession does
        if (l.Any(c => c.Key == "share")) l.RemoveAll(c => c.Key == "poss");
        if (tab == Overview && l.Count == 0) l.AddRange(All.Where(c => c.Key is "gf" or "ga"));
        return l.Take(Columns).ToList();
    }
    // A tab with one column would be no comparison: it is left out until there is more
    internal static List<string> TabsOf(CsFacts f) => Tabs.Where(t => t == Overview || ColumnsOf(f, t).Count > 1).ToList();

    // How many are better: the three best are those with less than three before them
    internal static int Better(IReadOnlyList<double> all, double v, bool low) { int n = 0; foreach (double x in all) if (!double.IsNaN(x) && (low ? x < v - 1e-9 : x > v + 1e-9)) n++; return n; }

    internal static List<CsTeam> Sorted(CsFacts f, CsPick v, IReadOnlyList<CsCol> cols)
    {
        var c = cols.FirstOrDefault(q => q.Key == v.Sort);
        IEnumerable<CsTeam> l = f.Teams.OrderBy(t => t.Pos == 0 ? 999 : t.Pos);
        if (c != null) l = l.OrderBy(t => double.IsNaN(c.Of(t))).ThenBy(t => double.IsNaN(c.Of(t)) ? 0 : (c.Low != v.Back ? 1 : -1) * c.Of(t));
        else if (v.Back) l = l.Reverse();
        return l.ToList();
    }

    // ---- players ------------------------------------------------------------------------------------------------------------------------------------------------------------------

    internal sealed class List_ { public string Key = "", Name = "", Unit = ""; public bool Two; }
    internal static readonly List_[] Lists =
    {
        new() { Key = "goals", Name = "Goals", Unit = "total" }, new() { Key = "assists", Name = "Assists", Unit = "total" },
        new() { Key = "rat", Name = "Average rating", Unit = "of all games", Two = true }, new() { Key = "ga", Name = "Goals and assists", Unit = "together" },
        new() { Key = "pom", Name = "Player of the match", Unit = "times" }, new() { Key = "cs", Name = "Clean sheets", Unit = "goalkeepers" },
    };
    internal static double Value(CsPlayer p, string key)
    {
        if (key != "ga") return Get(p.V, key);
        double g = Get(p.V, "goals"), a = Get(p.V, "assists");
        return double.IsNaN(g) ? a : double.IsNaN(a) ? g : g + a;
    }

    // Who leads, with the place: equal ones share it, one's own first. Of a cup, only players of the clubs in its table, as it is their list that stands beside it
    internal static List<(CsPlayer P, double V, int Place)> Top(CsFacts f, string key)
    {
        var l = f.Players.Where(p => !(f.Mixed && f.Teams.Count > 0) || p.Team is { Pos: > 0 }).Select(p => (P: p, V: Math.Round(Value(p, key), 2))).Where(q => q.V > 0).OrderByDescending(q => q.V).ThenByDescending(q => q.P.Ours).ToList();
        var o = new List<(CsPlayer, double, int)>(l.Count); int place = 0;
        for (int i = 0; i < l.Count; i++) { if (i == 0 || l[i].V < l[i - 1].V) place = i + 1; o.Add((l[i].P, l[i].V, place)); }
        return o;
    }
    internal static string Said(double v, List_ l) => v.ToString(l.Two ? "0.00" : "#,0", Sheet.Inv);

    // ---- from FM's answers -------------------------------------------------------------------------------------------------------------------------------------------------

    // "17.42", "67%", "1,204"
    internal static double Number(string s)
    {
        var m = System.Text.RegularExpressions.Regex.Match((s ?? "").Replace('\u2212', '-').Replace(",", ""), @"^\s*(-?\d+(\.\d+)?)\s*%?\s*$");
        return m.Success ? double.Parse(m.Groups[1].Value, Sheet.Inv) : double.NaN;
    }

    // FM's figures count what the table does: they are of the same teams, and those have scored in them about what the table says (an own goal may count on
    // one side alone). A cup's count its qualifying rounds, with the teams that went out in them.
    internal static bool SameGames(IReadOnlyList<CsTeam> table, IReadOnlyCollection<(string Name, double Goals)> listed)
    {
        if (table.Count < 2 || listed.Count != table.Count) return false;
        var by = new Dictionary<string, double>();
        foreach (var (n, g) in listed) by[n] = g;
        double off = 0, all = 0;
        foreach (var t in table) { if (!by.TryGetValue(t.Who.Name, out double g) || double.IsNaN(g) || double.IsNaN(t.For)) return false; off += Math.Abs(g - t.For); all += t.For; }
        return off <= 2 + all * 0.1;
    }

    internal static string Games(CsFacts f)
    {
        var g = f.Teams.Where(t => !double.IsNaN(t.Games)).Select(t => (int)t.Games).ToList();
        if (g.Count == 0) return "";
        int lo = g.Min(), hi = g.Max();
        return lo == hi ? lo == 0 ? "No games yet" : $"{lo} {(lo == 1 ? "game" : "games")} each" : hi == lo + 1 ? $"{lo} or {hi} games each" : $"{lo} to {hi} games each";
    }
    internal static string Caption(CsFacts f)
    {
        string g = Games(f);
        if (g == "") return f.PlayersIn && f.Settled ? "All its rounds this season" : "";
        return !f.Mixed ? g : (Halves(f) ? "League phase, " + char.ToLowerInvariant(g[0]) + g.Substring(1) : g) + (f.Qualifying ? ". Player totals count qualifying too" : ". Player totals count every round");
    }
}
