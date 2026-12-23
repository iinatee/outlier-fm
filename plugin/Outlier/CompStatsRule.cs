using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Outlier;

// For the build after 0.16 (Nathan 23 Dec 16:02: "All stats should be outlier's own analysis dashboards - the in game ones are useless."; 16:44
// "Build all as drawn": Fm Skin/screens/competitions/stats-v1): what FM's figures of a competition are called, and what follows from them. The pages
// themselves: CompStatsPlan; what is asked of FM: CompStats. No Unity or FM types here (tests: CompStatsTests.cs).
//
// FM knows its figures by numbers that only it can list, so they are recognised by the names it gives them. One not recognised is shown under FM's own
// name: no figure of FM's page is lost. Everything is of this one competition: totals as FM has them, per 90 worked out from them and the minutes.

// Count: adds up over a season, so it has a per 90 (a team's: per game). Share: per cent. Mean: an average already
internal enum CsKind { Count, Share, Mean }

internal sealed class CsFig
{
    public string Key = "", Name = "", Long = "", Tab = ""; public CsKind Kind;
    public bool Low, Plain;                    // Low: less is better; Plain: neither is, so it is not coloured
    public string[] Fm = Array.Empty<string>();
}

internal sealed class CsTeam
{
    public Named Who = new(); public bool Ours; public int Pos; public double Points = double.NaN, Games = double.NaN;
    public readonly Dictionary<string, double> V = new(), P = new();   // P: figures FM has a 90 only
}
internal sealed class CsPlayer
{
    public Named Who = new(); public CsTeam Team; public string Pos = ""; public double Minutes = double.NaN;
    public bool Ours => Team?.Ours == true;
    public readonly Dictionary<string, double> V = new(), P = new();
}

// FM's numbers for the figures it has: as a total, and a 90
internal sealed class CsBook
{
    public readonly Dictionary<string, CsFig> Figs = new();
    public readonly Dictionary<string, int> Total = new(), Per90 = new();
    public readonly List<string> Strange = new();
    public bool Has(string key) => Total.ContainsKey(key) || Per90.ContainsKey(key);

    public void Add(int type, string name)
    {
        var (fig, per) = CompStatsRule.Know(name);
        if (fig == null) return;
        if (fig.Key.StartsWith("fm:")) Strange.Add(name.Trim());
        Figs.TryAdd(fig.Key, fig);
        (per ? Per90 : Total).TryAdd(fig.Key, type);
    }
}

internal static class CompStatsRule
{
    internal const string Attack = "Attacking", Passing = "Passing", Defend = "Defending", Air = "In the air", Body = "Physical", Keeping = "Goalkeeping", Record = "Record and cards", More = "More";
    internal static readonly string[] Tabs = { Attack, Passing, Defend, Air, Body, Keeping, Record, More };
    internal static readonly string[] Places = { "GK", "CB", "FB", "DM", "CM", "W", "AM", "ST" };

    private static CsFig C(string key, string name, string tab, string fm, string full = null) => new() { Key = key, Name = name, Tab = tab, Fm = fm.Split('|'), Long = full ?? Cap(fm.Split('|')[0]) };
    private static CsFig S(string key, string name, string tab, string fm, string full = null) { var f = C(key, name, tab, fm, full); f.Kind = CsKind.Share; return f; }
    private static CsFig M(string key, string name, string tab, string fm, string full = null) { var f = C(key, name, tab, fm, full); f.Kind = CsKind.Mean; return f; }
    private static CsFig Low(CsFig f) { f.Low = true; return f; }
    private static CsFig Plain(CsFig f) { f.Plain = true; return f; }
    private static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);

    internal static readonly CsFig[] Known =
    {
        C("goals", "Goals", Attack, "goals|goals scored|goals for"), C("xg", "xG", Attack, "expected goals|xg|expected goals for|xg for"), C("npxg", "NP xG", Attack, "non penalty xg|non penalty expected goals", "Expected goals without penalties"),
        C("shots", "Shots", Attack, "shots|shots taken|total shots"), C("sot", "On target", Attack, "shots on target"), S("sotp", "On target", Attack, "shots on target %", "Shots on target, share of all shots"),
        S("conv", "Conversion", Attack, "conversion rate %|conversion %|goal conversion %", "Goals, share of all shots"), C("pens", "Penalties", Attack, "penalties|penalties scored"), C("fk", "FK goals", Attack, "free kick goals", "Goals from free kicks"),
        Low(C("offs", "Offsides", Attack, "offside|offsides")), C("drib", "Dribbles", Attack, "dribbles made|dribbles"), Low(M("mpg", "Mins/goal", Attack, "average minutes per goal|minutes per goal")), C("fouled", "Fouled", Attack, "fouled|fouls against"),
        M("xgo", "xG +/\u2212", Attack, "expected goals overperformance|xg overperformance", "Goals above expected goals"),
        C("assists", "Assists", Passing, "assists"), C("xa", "xA", Passing, "expected assists|xa"), C("opxa", "Open xA", Passing, "open play expected assists", "Expected assists in open play"),
        C("kp", "Key passes", Passing, "key passes"), C("opkp", "Open key p.", Passing, "open play key passes", "Key passes in open play"), C("ch", "Chances", Passing, "chances created|clear cut chances created"),
        C("prog", "Prog. passes", Passing, "progressive passes"), Plain(C("pass", "Attempted", Passing, "passes attempted|passes", "Passes attempted")), Plain(C("passc", "Completed", Passing, "passes completed", "Passes completed")),
        S("passp", "Pass %", Passing, "pass completion %|passes completed %|pass %", "Passes completed, share of all passes"), Plain(C("cro", "Crosses", Passing, "crosses attempted", "Crosses attempted")), C("croc", "Cr. found", Passing, "crosses completed", "Crosses completed"),
        Plain(C("opcro", "Open cr.", Passing, "open play crosses attempted", "Crosses attempted in open play")), C("opcroc", "Open cr. found", Passing, "open play crosses completed", "Crosses completed in open play"), S("crop", "Cross %", Passing, "crosses completed %|cross completion %"),
        C("f3", "Final third", Passing, "final third passes|passes in final third|final third passes attempted|final third passes completed", "Passes in the final third"),
        C("won", "Poss. won", Defend, "possession won"), Low(C("lost", "Poss. lost", Defend, "possession lost")), C("tck", "Tackles won", Defend, "tackles won"), C("tckall", "Tackles", Defend, "tackles|tackles attempted|tackles made"),
        S("tckp", "Tackle %", Defend, "tackles won %|tackle completion %", "Tackles won, share of all tackles"), C("ktck", "Key tackles", Defend, "key tackles"), C("int", "Intercept.", Defend, "interceptions made|interceptions", "Interceptions"),
        C("blk", "Blocks", Defend, "blocks|shots blocked"), C("clr", "Clearances", Defend, "clearances"), C("press", "Pressures", Defend, "pressures attempted|pressures"), C("pressc", "Pr. won", Defend, "pressures completed", "Pressures completed"),
        Low(C("foul", "Fouls", Defend, "fouls made|fouls|fouls committed", "Fouls made")), Low(C("err", "Errors", Defend, "mistakes leading to goals|mistakes leading to goal|errors leading to goal|goal mistakes", "Mistakes that led to a goal")),
        Low(M("ppda", "PPDA", Defend, "passes per defensive action|opposition passes per defensive action|ppda", "Passes let through per defensive action")),
        C("head", "Won", Air, "headers won", "Headers won"), Low(C("headl", "Lost", Air, "headers lost", "Headers lost")), S("headp", "Won %", Air, "headers won %|header win %", "Headers won, share of all headers"), C("khead", "Key headers", Air, "key headers"), C("heada", "Contested", Air, "headers attempted|headers contested|aerial duels"),
        Plain(C("dist", "Distance", Body, "distance covered")), C("spr", "Sprints", Body, "high intensity sprints|sprints", "High-intensity sprints"),
        C("cs", "Clean sheets", Keeping, "clean sheets"), Low(C("conc", "Conceded", Keeping, "conceded|goals conceded|goals against")), Low(C("xga", "xG against", Keeping, "expected goals against|xg against|xga")), C("saves", "Saves", Keeping, "saves|saves made|total saves"),
        C("xgp", "Kept out", Keeping, "expected goals prevented|xg prevented|goals prevented", "Goals kept out, beside what the shots were worth"), S("savep", "Save %", Keeping, "save %|saves %|save percentage|saves made %", "Saves, share of the shots on target"),
        S("xsavep", "Expected %", Keeping, "expected save %|expected saves %|expected save percentage", "Saves to be expected, share of the shots on target"), C("pensv", "Pens saved", Keeping, "penalties saved", "Penalties saved"), S("pensvp", "Pens saved", Keeping, "penalties saved %", "Penalties saved, share of those faced"),
        C("apps", "Apps", Record, "appearances"), C("starts", "Starts", Record, "starting appearances|starts"), M("rat", "Rating", Record, "average rating"), C("pom", "Best player", Record, "player of the match|player of the match awards", "Player of the match"), C("gw", "Won", Record, "games won|wins", "Games won"), Low(C("gl", "Lost", Record, "games lost|losses|defeats", "Games lost")), Plain(C("gd", "Drawn", Record, "games drawn|draws", "Games drawn")),
        Low(C("yel", "Yellow", Record, "yellow cards")), Low(C("red", "Red", Record, "red cards")), C("tgoal", "Team goals", Record, "team goals", "Goals of the team with them playing"), Low(C("tconc", "Team conc.", Record, "team conceded", "Goals conceded with them playing")),
        Plain(M("poss", "Possession", Passing, "average possession|possession|average possession %|possession %")),
    };
    private static readonly Dictionary<string, CsFig> ByName = Known.SelectMany(f => f.Fm.Select(n => (n, f))).GroupBy(x => x.n).ToDictionary(g => g.Key, g => g.First().f);
    private static readonly HashSet<string> Not = new() { "expected goals underperformance", "xg underperformance" };   // the same figure as the other way round
    internal static CsFig Of(string key) => Known.FirstOrDefault(f => f.Key == key);

    internal static string Plainly(string s)
    {
        s = (s ?? "").Trim().ToLowerInvariant().Replace('-', ' ').Replace("(%)", "%").Replace("percentage", "%").Replace(" ratio", "");
        s = Regex.Replace(s, @"\s*(/|per)\s*90(\s*(minutes|mins))?", "/90");
        s = Regex.Replace(s, @"\s*(/|per)\s*(game|match)$", "/game");
        return Regex.Replace(s, @"\s+", " ").Trim();
    }

    // FM's name for a figure: which it is, and whether it is the one a 90. (null: not to be shown)
    internal static (CsFig Fig, bool Per90) Know(string name)
    {
        string s = Plainly(name); bool per = s.EndsWith("/90");
        if (per) s = s.Substring(0, s.Length - 3).Trim();
        if (s == "" || s == "-" || Not.Contains(s)) return (null, false);
        if (ByName.TryGetValue(s, out var f)) return (f, per);
        // one Outlier doesn't know: under FM's own name
        string shown = StatShort.Short(name.Trim());
        if (per) shown = Regex.Replace(shown, @"\s*/90.*$", "");
        bool Any(params string[] w) => w.Any(s.Contains);
        string tab = Any("save", "keeper", "conced", "clean sheet") ? Keeping : Any("header", "aerial") ? Air : Any("sprint", "distance") ? Body : Any("pass", "cross", "assist", "chance") ? Passing
            : Any("tackle", "intercept", "block", "clearance", "press", "foul", "possession", "defen") ? Defend : Any("goal", "shot", "xg", "dribbl", "penalt", "corner", "free kick") ? Attack : Record;
        return (new CsFig { Key = "fm:" + s, Name = shown, Long = Regex.Replace(name.Trim(), @"\s*(/|per)\s*90.*$", ""), Tab = tab, Plain = true, Kind = s.Contains('%') ? CsKind.Share : s.StartsWith("average") || s.EndsWith("/game") ? CsKind.Mean : CsKind.Count }, per);
    }

    // ---- one player's or team's figure ---------------------------------------------------------------------------------------------------------------

    internal static double Get(Dictionary<string, double> d, string key) => d.TryGetValue(key, out double v) ? v : double.NaN;

    internal static double Total(CsPlayer p, string key)
    {
        double v = Get(p.V, key);
        if (key == "conv" && double.IsNaN(v)) return Share(Get(p.V, "goals"), Get(p.V, "shots"));
        if (key == "sotp" && double.IsNaN(v)) return Share(Get(p.V, "sot"), Get(p.V, "shots"));
        if (double.IsNaN(v) && Get(p.P, key) is var q && !double.IsNaN(q) && p.Minutes > 0) return q * p.Minutes / 90;
        return v;
    }
    private static double Share(double a, double b) => b > 0 && !double.IsNaN(a) ? 100 * a / b : double.NaN;
    internal static double Per90(CsPlayer p, string key)
    {
        double v = Get(p.V, key);
        if (!double.IsNaN(v) && p.Minutes > 0) return v * 90 / p.Minutes;
        return Get(p.P, key);
    }
    internal static double Value(CsPlayer p, CsFig f, bool per90)
    {
        if (f.Key == "tck+int") return Sum(p, per90, "tck", "int");
        return f.Kind == CsKind.Count && per90 ? Per90(p, f.Key) : Total(p, f.Key);
    }
    private static double Sum(CsPlayer p, bool per90, params string[] keys) => keys.Sum(k => per90 ? Per90(p, k) : Total(p, k));
    internal static double Value(CsTeam t, CsFig f, bool each)
    {
        double v = Get(t.V, f.Key);
        if (double.IsNaN(v)) { if (f.Key == "conv") v = Share(Get(t.V, "goals"), Get(t.V, "shots")); else if (f.Key == "sotp") v = Share(Get(t.V, "sot"), Get(t.V, "shots")); }
        if (f.Kind != CsKind.Count || !each) return v;
        return !double.IsNaN(v) ? t.Games > 0 ? v / t.Games : double.NaN : Get(t.P, f.Key);
    }

    // The minutes behind a total and FM's figure a 90 of the same thing; NaN where they don't say
    internal static double Minutes(double total, double per90) => total > 0 && per90 > 0 ? Math.Round(total / per90 * 90) : double.NaN;
    // Pairs to take the minutes from, the finest first: everybody who has played has run
    internal static readonly string[] Clocks = { "dist", "pass", "passc", "won", "spr", "prog", "kp", "shots", "drib", "ch" };
    internal static string[] ClocksIn(CsBook b) => Clocks.Where(k => b.Total.ContainsKey(k) && b.Per90.ContainsKey(k)).Take(2).ToArray();

    // Games a team has played where no table says: its players' minutes over eleven's
    internal static double Games(IEnumerable<double> minutes) { double s = minutes.Where(m => !double.IsNaN(m)).Sum(); return s > 0 ? Math.Max(1, Math.Round(s / 990)) : double.NaN; }

    // Additive figures FM has for players only: the sum of a team's players
    private static readonly HashSet<string> Adds = new() { "shots", "sot", "drib", "assists", "xa", "kp", "ch", "prog", "pass", "passc", "won", "tck", "int", "blk", "clr", "ktck", "foul", "head", "headl", "khead", "dist", "spr", "saves", "offs", "press" };
    internal static bool Sums(string key) => Adds.Contains(key);

    // ---- places ---------------------------------------------------------------------------------------------------------------------------------------------

    internal static double Xgd(CsTeam t) => (Get(t.V, "xg") - Get(t.V, "xga")) / (t.Games > 0 ? t.Games : 1);
    // Each team's place by expected goal difference a game, from 1
    internal static Dictionary<CsTeam, int> ByChances(IEnumerable<CsTeam> teams)
    {
        var o = new Dictionary<CsTeam, int>(); int n = 0;
        foreach (var t in teams.Where(t => !double.IsNaN(Xgd(t))).OrderByDescending(Xgd).ThenBy(t => t.Pos)) o[t] = ++n;
        return o;
    }
    // Places in the table above (+) or below what the chances were worth
    internal static string Gap(int d) => Math.Abs(d) <= 1 ? "as expected" : $"{Math.Abs(d)} {(d > 0 ? "above" : "below")}";
    internal static string Signed(double v, int digits) { double r = Math.Round(v, digits); string s = Math.Abs(r).ToString("0." + new string('0', digits), Sheet.Inv).TrimEnd('.'); return r > 0 ? "+" + s : r < 0 ? "\u2212" + s : s; }

    // Percentile of each value among those of its group (NaN: none). Fewer than Least in the group say nothing.
    internal const int Least = 5;
    // group: from the least up
    internal static int? Percentile(double v, double[] group, bool low)
    {
        if (double.IsNaN(v) || group.Length < Least) return null;
        int below = From(v - 1e-9), level = From(v + 1e-9) - below;
        return Scale.Percentile(below, level, group.Length, low);
        int From(double x) { int a = 0, z = group.Length; while (a < z) { int m = (a + z) / 2; if (group[m] <= x) a = m + 1; else z = m; } return a; }
    }

    internal static bool Plays(CsPlayer p, int filter, double most)
    {
        if (filter == 0) return true;
        double all = p.Team?.Games > 0 ? p.Team.Games * 90 : most;
        return !double.IsNaN(p.Minutes) && p.Minutes >= all / (filter == 1 ? 3 : 2) - 0.5;
    }

    // ---- as text -----------------------------------------------------------------------------------------------------------------------------------------------

    internal static string Say(double v, CsFig f, bool each)
    {
        if (double.IsNaN(v)) return "-";
        if (f.Kind == CsKind.Share) return Math.Round(v).ToString("0", Sheet.Inv) + "%";
        if (f.Key == "poss") return Math.Round(v).ToString("0", Sheet.Inv) + "%";
        if (f.Key == "xgo") return Signed(v, 2);
        string way = each || f.Kind == CsKind.Mean ? Math.Abs(v) >= 99.95 ? "#,0" : Math.Abs(v) >= 19.995 ? "0.0" : "0.00" : f.Key is "xg" or "npxg" or "xa" or "opxa" or "xga" or "xgp" ? "0.00" : f.Key == "dist" ? "0.0" : "#,0";
        if (!each && f.Key.StartsWith("fm:") && Math.Abs(v - Math.Round(v)) > 0.004) way = "0.00";
        string s = v.ToString(way, Sheet.Inv);
        return s.StartsWith("-") ? s.Trim('-', '0', '.') == "" ? s.Substring(1) : "\u2212" + s.Substring(1) : s;
    }

    // Even marks for an axis over lo to hi: about n of them
    internal static List<double> Marks(double lo, double hi, int n)
    {
        var o = new List<double>(); double span = hi - lo;
        if (!(span > 0)) return o;
        double raw = span / n, p = Math.Pow(10, Math.Floor(Math.Log10(raw))), step = new[] { 1, 2, 2.5, 5, 10 }.Select(k => k * p).First(s => s >= raw * 0.999);
        for (double v = Math.Ceiling(lo / step - 1e-9) * step; v <= hi + step * 1e-6; v += step) o.Add(Math.Abs(v) < step * 1e-6 ? 0 : v);
        return o;
    }
}
