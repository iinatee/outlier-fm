using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// 0.18, Competition Analytics (owner 23 Dec 2026, of 0.17's three pages: "This doesn't really make sense and isn't much cleaner. UCL the same"; "Can we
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
    public Named Who = new(); public CsTeam Team; public bool Ours, Extra;     // Extra: in none of FM's lists, only among those Outlier has read of the league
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
    public uint Tint = Olr.EdgeStrong;                                       // the club's colour
}

// What is chosen on the page
internal sealed class CsPick { public string Tab = CompStatsRule.Overview, Sort = "", List = "", Men = CompStatsRule.Leading; public bool Back; public ColumnBook Cols; public readonly ColPick Menu = new(); }   // Cols, Menu: the columns chosen for each tab; List: the one shown whole; Back: worst first

// A column of the comparison
internal sealed class CsCol
{
    public string Tab = "", Key = "", Name = "", Unit = ""; public bool Low, Plain;   // Low: less is better; Plain: neither is, so nobody is best at it
    public byte Way;                                                   // 0 whole, 1 one decimal, 2 two, 3 per cent
    public double From;                                                // where its bars begin
    public Func<CsTeam, double> Of;
    public string Say(double v) => double.IsNaN(v) ? "-" : Way == 3 ? Math.Round(v).ToString("0", Sheet.Inv) + "%" : v.ToString(Way switch { 0 => "#,0", 1 => "0.0", _ => "0.00" }, Sheet.Inv);
}

internal static class CompStatsRule
{
    internal const string Overview = "Overview", Attack = "Attack", Passing = "Passing", Defence = "Defence", Duels = "Duels", Leading = "Leaders", Creating = "Creating", Keepers = "Keepers";
    internal static readonly string[] Tabs = { Overview, Attack, Passing, Defence, Duels };
    internal const int Columns = 6;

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
        "Non Penalty Expected Goals per 90", "Blocks per Game", "Clearances per Game", "Headers Attempted per Game", "Headers Won Ratio (%)", "Tackles Attempted per Game",
    };

    // In the order they are wanted: a tab has the first four there are figures for
    internal static readonly CsCol[] All =
    {
        new() { Tab = Overview, Key = "gf", Name = "Goals scored", Unit = "a game", Way = 1, Of = t => Each(t, t.For) },
        new() { Tab = Overview, Key = "ga", Name = "Goals conceded", Unit = "a game", Way = 1, Low = true, Of = t => Each(t, t.Against) },
        new() { Tab = Overview, Key = "xg", Name = "Chances created", Unit = "xG a game", Way = 2, Of = t => Each(t, Get(t.V, "xg")) },
        new() { Tab = Overview, Key = "xga", Name = "Chances conceded", Unit = "xG a game", Way = 2, Low = true, Of = t => Each(t, Get(t.V, "xga")) },
        new() { Tab = Overview, Key = "oposs", Name = "Possession", Unit = "average", Way = 3, Of = t => Get(t.V, "poss") },
        new() { Tab = Overview, Key = "cs", Name = "Clean sheets", Unit = "in all", Of = t => Get(t.V, "cs") },
        new() { Tab = Attack, Key = "shots", Name = "Shots", Unit = "a game", Way = 1, Of = t => Any(t, "Shots per Game") },
        new() { Tab = Attack, Key = "sot", Name = "Shots on target", Unit = "a game", Way = 1, Of = t => Any(t, "Shots on Target per Game") },
        new() { Tab = Attack, Key = "xgs", Name = "Chance quality", Unit = "xG a shot", Way = 2, Of = t => Any(t, "Expected Goals per Shot") },
        new() { Tab = Attack, Key = "conv", Name = "Conversion rate", Unit = "of all shots", Way = 3, Of = t => Any(t, "Conversion Rate (%)") },
        new() { Tab = Attack, Key = "sp", Name = "Set piece goals", Unit = "in all", Of = t => Any(t, "Set piece goals scored") },
        new() { Tab = Attack, Key = "npxg", Name = "Without penalties", Unit = "xG a game", Way = 2, Of = t => Any(t, "Non Penalty Expected Goals per 90") },
        new() { Tab = Passing, Key = "share", Name = "Pass share", Unit = "of passes in matches", Way = 3, Of = t => Share(Any(t, Done), Any(t, DoneBy)) },
        new() { Tab = Passing, Key = "comp", Name = "Pass completion", Unit = "bars from 60%", Way = 3, From = 60, Of = t => Any(t, "Pass Completion Ratio (%)", "Pass Completion (%)") },
        new() { Tab = Passing, Key = "pass", Name = "Passes", Unit = "a game", Of = t => Any(t, "Passes Attempted per Game") },
        new() { Tab = Passing, Key = "third", Name = "Final third share", Unit = "of passes in matches", Way = 3, Of = t => Share(Any(t, Third), Any(t, ThirdBy)) },
        new() { Tab = Passing, Key = "poss", Name = "Possession", Unit = "average", Way = 3, Of = t => Get(t.V, "poss") },
        new() { Tab = Defence, Key = "faced", Name = "Shots faced", Unit = "a game", Way = 1, Low = true, Of = t => Any(t, "Shots Faced per Game") },
        new() { Tab = Defence, Key = "ppda", Name = "PPDA", Unit = "passes per action", Way = 1, Low = true, Of = t => Any(t, "Opposition Passes Per Defensive Action") },
        new() { Tab = Defence, Key = "tck", Name = "Tackles won", Unit = "of all tackles", Way = 3, Of = t => Any(t, "Tackles Won Ratio (%)") },
        new() { Tab = Defence, Key = "oconv", Name = "Opp. conversion", Unit = "of shots faced", Way = 3, Low = true, Of = t => Any(t, "Opposition Conversion Rate (%)") },
        new() { Tab = Defence, Key = "blk", Plain = true, Name = "Blocks", Unit = "a game", Way = 1, Of = t => Any(t, "Blocks per Game") },
        new() { Tab = Defence, Key = "clr", Plain = true, Name = "Clearances", Unit = "a game", Way = 1, Of = t => Any(t, "Clearances per Game") },
        new() { Tab = Duels, Key = "hdrp", Name = "Headers won", Unit = "of all headers", Way = 3, Of = t => Any(t, "Headers Won Ratio (%)") },
        new() { Tab = Duels, Key = "hdr", Plain = true, Name = "Headers", Unit = "a game", Way = 1, Of = t => Any(t, "Headers Attempted per Game") },
        new() { Tab = Duels, Key = "tcka", Plain = true, Name = "Tackles", Unit = "a game", Way = 1, Of = t => Any(t, "Tackles Attempted per Game") },
        new() { Tab = Duels, Key = "yel", Name = "Yellow cards", Unit = "in all", Low = true, Of = t => Get(t.V, "yel") },
        new() { Tab = Duels, Key = "red", Name = "Red cards", Unit = "in all", Low = true, Of = t => Get(t.V, "red") },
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
    // Each tab's columns can be chosen from all there are (a right click, 1 Jan 2027). A figure a column was chosen for stands as "-" where FM has none of it in this competition
    private static readonly Dictionary<string, ColList> Lists_ = Tabs.ToDictionary(t => t, t => new ColList("teams-" + t.ToLowerInvariant(), All.Where(c => c.Tab == t).Take(1).Select(c => c.Key).Prepend("team").ToArray(),
        All.OrderBy(c => c.Tab == t ? 0 : 1).Select(c => new ListCol { Key = c.Key, Name = c.Name, Group = c.Tab, Want = LeastOf(c), Least = LeastOf(c), Grows = 1, Most = 9999 }).Prepend(new ListCol { Key = "team", Name = "Team", Group = Overview })));
    private static float LeastOf(CsCol c) => (float)Math.Ceiling(Math.Max(112, 18 + Math.Max(Sheet.Wide(c.Name, 12.5f, true) + 4, Sheet.Wide(c.Unit, 13) + 4)));
    // A ready-made set holds only what FM has for this competition
    internal static void Sets(CsFacts f) { foreach (var l in Lists_.Values) ColumnSets.Lacks[l.Id] = k => Array.Find(All, c => c.Key == k) is not { } c || !There(f, c); }
    internal static ColList ListOfTab(string tab) => Lists_[tab]; internal static IEnumerable<ColList> AllLists => Tabs.Select(t => Lists_[t]);
    internal static List<CsCol> ColumnsOf(CsFacts f, string tab, ColumnBook book)
    {
        var l = ColumnsOf(f, tab); if (book == null || Halves(f)) return l; var list = Lists_[tab]; book.Comes(list, l.Select(c => c.Key).Prepend("team").ToList());
        return book.Own(list) ? book.Shown(list).Where(c => c.Key != "team").Select(c => Array.Find(All, q => q.Key == c.Key)).ToList() : l;
    }
    internal static List<CsCol> ColumnsOf(CsFacts f, string tab)
    {
        if (Halves(f)) return tab == Overview ? Totals.ToList() : new();
        var l = All.Where(c => c.Tab == tab && There(f, c)).ToList();
        // the share of the passes says what possession does
        if (l.Any(c => c.Key == "share")) l.RemoveAll(c => c.Key == "poss");
        if (l.All(c => c.Key is "yel" or "red")) l.Clear();       // cards alone are no comparison of duels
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

    internal sealed class List_ { public string Tab = "", Key = "", Name = "", Unit = ""; public bool Two, Low, One, Per, Sign; }
    // Leaders: FM's totals of the competition. The rest: what Outlier has read of the own league's players for its scores (League), a 90, all club competitions together
    internal static readonly List_[] Lists =
    {
        new() { Tab = Leading, Key = "goals", Name = "Goals", Unit = "total" },
        new() { Tab = Leading, Key = "assists", Name = "Assists", Unit = "total" },
        new() { Tab = Leading, Key = "rat", Name = "Average rating", Unit = "of all games", Two = true },
        new() { Tab = Leading, Key = "ga", Name = "Goals and assists", Unit = "together" },
        new() { Tab = Leading, Key = "pom", Name = "Player of the match", Unit = "times" },
        new() { Tab = Leading, Key = "cs", Name = "Clean sheets", Unit = "goalkeepers" },
        new() { Tab = Attack, Key = "xG", Name = "Expected goals", Unit = "per 90", Two = true },
        new() { Tab = Attack, Key = "G-xG", Name = "Goals above expected", Unit = "per 90", Two = true, Sign = true },
        new() { Tab = Attack, Key = "Sh", Name = "Shots", Unit = "per 90", One = true },
        new() { Tab = Attack, Key = "SoT", Name = "Shots on target", Unit = "per 90", One = true },
        new() { Tab = Attack, Key = "Drb", Name = "Dribbles", Unit = "per 90", One = true },
        new() { Tab = Attack, Key = "FW", Name = "Fouls won", Unit = "per 90", One = true },
        new() { Tab = Creating, Key = "xA", Name = "Expected assists", Unit = "per 90", Two = true },
        new() { Tab = Creating, Key = "CC", Name = "Chances created", Unit = "per 90", Two = true },
        new() { Tab = Creating, Key = "KP", Name = "Key passes", Unit = "per 90", One = true },
        new() { Tab = Creating, Key = "Prog", Name = "Progressive passes", Unit = "per 90", One = true },
        new() { Tab = Creating, Key = "Cr", Name = "Crosses completed", Unit = "per 90", One = true },
        new() { Tab = Creating, Key = "Pas%", Name = "Pass completion", Unit = "of all passes", Per = true },
        new() { Tab = Defence, Key = "Tck", Name = "Tackles won", Unit = "per 90", One = true },
        new() { Tab = Defence, Key = "Int", Name = "Interceptions", Unit = "per 90", One = true },
        new() { Tab = Defence, Key = "PossW", Name = "Possession won", Unit = "per 90", One = true },
        new() { Tab = Defence, Key = "Press", Name = "Pressures won", Unit = "per 90", One = true },
        new() { Tab = Defence, Key = "Hdr", Name = "Headers won", Unit = "per 90", One = true },
        new() { Tab = Defence, Key = "Clr", Name = "Clearances", Unit = "per 90", One = true },
        new() { Tab = Keepers, Key = "xGP", Name = "Goals prevented", Unit = "xG per 90", Two = true, Sign = true },
        new() { Tab = Keepers, Key = "Sv%", Name = "Shots saved", Unit = "of those on target", Per = true },
        new() { Tab = Keepers, Key = "Sv+", Name = "Saves above expected", Unit = "% points", One = true, Sign = true },
        new() { Tab = Keepers, Key = "Con", Name = "Goals conceded", Unit = "per 90", Two = true, Low = true },
    };
    internal static readonly string[] MenTabs = { Leading, Attack, Creating, Defence, Keepers };
    internal static List<List_> ListsOf(string tab) => Lists.Where(l => l.Tab == tab).ToList();
    // A tab of the players needs figures of a fair number of them: one's own league's only
    internal static List<string> MenTabsOf(CsFacts f) => f.Mixed || f.Teams.Count < 2 ? new() { Leading } : MenTabs.Where(t => t == Leading || ListsOf(t).Count(l => f.Players.Count(p => !double.IsNaN(Value(p, l.Key))) >= 5) > 1).ToList();
    internal static double Value(CsPlayer p, string key)
    {
        if (key == "G-xG") return Get(p.V, "G") - Get(p.V, "xG");
        if (key == "Sv+") return Get(p.V, "Sv%") - Get(p.V, "xSv%");
        if (key != "ga") return Get(p.V, key);
        double g = Get(p.V, "goals"), a = Get(p.V, "assists");
        return double.IsNaN(g) ? a : double.IsNaN(a) ? g : g + a;
    }

    // Who leads, with the place: equal ones share it, one's own first. Of a cup, only players of the clubs in its table, as it is their list that stands beside it
    internal static List<(CsPlayer P, double V, int Place)> Top(CsFacts f, string key)
    {
        var of = Lists.First(q => q.Key == key); double s = of.Low ? -1 : 1;
        var l = f.Players.Where(p => !(f.Mixed && f.Teams.Count > 0) || p.Team is { Pos: > 0 }).Select(p => (P: p, V: Math.Round(Value(p, key), of.Per ? 0 : of.One ? 1 : 2))).Where(q => of.Low || of.Sign ? !double.IsNaN(q.V) : q.V > 0).OrderByDescending(q => s * q.V).ThenByDescending(q => q.P.Ours).ToList();
        var o = new List<(CsPlayer, double, int)>(l.Count); int place = 0;
        for (int i = 0; i < l.Count; i++) { if (i == 0 || s * l[i].V < s * l[i - 1].V) place = i + 1; o.Add((l[i].P, l[i].V, place)); }
        return o;
    }
    internal static string Said(double v, List_ l) => (l.Sign && v > 0 ? "+" : "") + v.ToString(l.Two ? "0.00" : l.One ? "0.0" : "#,0", Sheet.Inv).Replace('-', '\u2212') + (l.Per ? "%" : "");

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
