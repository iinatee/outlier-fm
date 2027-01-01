using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// Over Time and Past Seasons in the Data Hub, worked out from the book of the career alone (SeasonBook.cs; owner 1 Jan 2027: "filter for periods of time, to for example check for how changes to
// a tactic have affected the statistics"; "Build both as drawn": Fm Skin/datahub/over-time-v1). A period is a run of the season's matches, held against another run of them.
//  * One ruler: both periods stand on the scale of the season's league, worst club to best, the median in the middle (ClubScaleRule.Score). Its figures are of the league's own matches, or the sum
//    of each club's players; the periods' are of the matches in them. Two seasons are held against each other by the league's figures alone (Past), never by a mixture.
//  * A player's figures of a period are ranked among the league's players of their part of the team (GroupRule) with 300 minutes or more, and make the data score as everywhere (ScoreRule).
//  * Whether a change means anything is said in words: eight matches are few, and most of what moves in them is chance (Welch's test over the matches of both).
// No Unity or FM types: it is tested.
internal sealed class OverPick
{
    public bool Past, Whole; public string Season = "", Comp = "", Period = "tactic", With = "before", Menu = "", Man = ""; public int A0 = -1, A1 = -1, B0 = -1, B1 = -1;      // Season "": this one. A, B: the ends as they were dragged (Period "own")
}
internal sealed class OverLine
{
    public string Key = "", Group = "", Name = "", Word = ""; public char How = '1'; public bool Low; public double Was = double.NaN, Is = double.NaN; public float WasAt = float.NaN, At = float.NaN; public int Place, Of;
    public List<(double V, float At)> Years;      // Past: a season each
}
internal sealed class OverMan
{
    public int Rec = -1; public string Name = "", Pos = ""; public double WasMins, Mins; public int? Was, Score; public int Group = 9; public List<int?> Years; public bool Came;      // Came: wasn't there in the time compared with
    public int? Change => Was is { } a && Score is { } b ? b - a : null;
}
internal sealed class OverChange { public int At; public string Name = ""; }      // At: the first match played the new way
internal sealed class OverSum { public int N, Won, Drawn, Lost, Home, Away; public double Place = double.NaN; }

internal sealed class OverFacts
{
    public List<string> Seasons = new(), Comps = new(); public int Season = -1; public string Team = "", Club = ""; public List<BookMatch> Matches = new(); public List<OverChange> Changes = new();
    public int A0, A1, B0, B1; public string Early = "Before", Late = "After"; public OverSum Was = new(), Is = new(); public bool Apart;      // [A0, A1) before, [B0, B1) after; Apart: what is compared with isn't on the line (last season)
    public List<OverLine> Lines = new(); public List<OverMan> Men = new(); public BookLeague League; public int Peers, Thin; public double[] Bars = Array.Empty<double>();
    public OverMan Man; public List<OverLine> ManLines = new(); public List<(string Name, List<OverLine> Lines, bool Ours)> Clubs = new(); public List<OverMan> Best = new();
}

internal static class OverRule
{
    internal const double Least = 180, PeerMins = 300;
    private static bool Is(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    private static bool Ok(double v) => !double.IsNaN(v) && !double.IsInfinity(v);
    internal static bool Friendly(string comp) => comp.Contains("Friendl", StringComparison.OrdinalIgnoreCase);

    // ---- the tactic -------------------------------------------------------------------------------------------------------------------------------------------------

    private static List<(int, long)> Roles(BookMatch m) => m.Men.Where(p => p.Began && p.Role > 0).Select(p => (p.Pos, p.Role)).ToList();
    private static int Others(BookMatch a, BookMatch b)
    {
        var x = Roles(a); var y = Roles(b); if (x.Count < 10 || y.Count < 10) return 0; foreach (var r in x) y.Remove(r); return y.Count;
    }
    private static int Told(BookMatch a, BookMatch b) => a.Set.Length == 0 || b.Set.Length == 0 ? 0 : Enumerable.Range(0, Math.Min(a.Set.Length, b.Set.Length)).Count(i => Ok(a.Set[i]) && Ok(b.Set[i]) && a.Set[i] != b.Set[i]);

    // Where it changed: another shape; else two roles or more; else what the players are told. Something tried in one match and dropped again is none, unless that is the last one.
    // What the players were told is only known of matches that Outlier saw being played
    internal static List<OverChange> Changes(List<BookMatch> all)
    {
        var o = new List<OverChange>(); BookMatch now = null, said = null; for (int i = 0; i < all.Count; i++)
        {
            var m = all[i]; if (m.Set.Length > 0 && said == null) said = m; if (m.Shape == "") continue; if (now == null) { now = m; continue; } var next = all.Skip(i + 1).FirstOrDefault(x => x.Shape != ""); string what = "";
            if (m.Shape != now.Shape) { if (next == null || next.Shape == m.Shape) what = $"{now.Shape} to {m.Shape}"; }
            else if (Others(now, m) is >= 2 and var n && (next == null || next.Shape == m.Shape && Others(m, next) < 2)) what = $"{n} roles changed";
            else if (m.Set.Length > 0 && said != null && Told(said, m) is > 0 and var k && (next == null || next.Set.Length == 0 || Told(m, next) == 0)) what = k == 1 ? "1 instruction changed" : $"{k} instructions changed";
            if (what == "") { if (m.Shape == now.Shape && Others(now, m) < 2) now = m; continue; }
            o.Add(new() { At = i, Name = what }); now = m; said = m.Set.Length > 0 ? m : null;
        }
        return o;
    }

    // ---- the periods ------------------------------------------------------------------------------------------------------------------------------------------------

    private static (int, int, int, int) Spans(OverFacts f, OverPick p)
    {
        int n = f.Matches.Count, b0 = 0, b1 = n, before = 0; string what = p.Period;
        if (what == "own" && p.B0 >= 0) return (Math.Clamp(p.A0, 0, n), Math.Clamp(p.A1, 0, n), Math.Clamp(p.B0, 0, n), Math.Clamp(p.B1, 0, n));
        if (what.StartsWith("tactic", StringComparison.Ordinal) && f.Changes.Count == 0) what = "10";
        if (what.StartsWith("tactic", StringComparison.Ordinal))
        {
            int k = what.Length > 7 && int.TryParse(what[7..], out int q) ? Math.Clamp(q, 0, f.Changes.Count - 1) : f.Changes.Count - 1; b0 = f.Changes[k].At; if (k + 1 < f.Changes.Count) b1 = f.Changes[k + 1].At; if (k > 0) before = f.Changes[k - 1].At;
        }
        else if (what is "5" or "10") b0 = Math.Max(0, n - int.Parse(what));
        else if (what == "jan") { int y = n > 0 ? BookRule.Date(f.Matches[^1].Day).Year : 0, d = y > 0 ? BookRule.Day(new DateTime(y, 1, 1)) : 0; b0 = f.Matches.FindIndex(m => m.Day >= d); if (b0 < 0) b0 = 0; }
        return p.With switch { "same" => (Math.Max(0, b0 - (b1 - b0)), b0, b0, b1), "season" => (0, n, b0, b1), _ => (before, b0, b0, b1) };
    }

    internal static OverSum Sum(IEnumerable<BookMatch> all)
    {
        var s = new OverSum(); var at = new List<double>(); foreach (var m in all) { s.N++; if (m.For > m.Against) s.Won++; else if (m.For < m.Against) s.Lost++; else s.Drawn++; if (!m.Neutral) { if (m.Home) s.Home++; else s.Away++; } if (m.Place > 0) at.Add(m.Place); }
        if (at.Count > 0) s.Place = at.Average(); return s;
    }

    // ---- the team's figures -----------------------------------------------------------------------------------------------------------------------------------------

    // Of: one match's. League: the club's figure in the league's reading, by words of FM's name for it (ClubScale, letters and digits alone); or Sum: the figure of its players that adds up to it
    private sealed record Def(string Key, string Group, string Name, char How, bool Low, Func<Book, BookMatch, double> Of, Func<string, bool> League, string Sum = null);
    private static double Us(Book b, BookMatch m, string k) => Book.Of(m.Us, b.TeamKeys, k);
    private static double Them(Book b, BookMatch m, string k) => Book.Of(m.Them, b.TeamKeys, k);
    private static double Share(double won, double of) => of > 0 ? won / of * 100 : double.NaN;
    private static double Men(Book b, BookMatch m, string k) { int i = b.ManKeys.IndexOf(k); if (i < 0) return double.NaN; var v = m.Men.Where(p => i < p.V.Length && Ok(p.V[i])).Select(p => p.V[i]).ToList(); return v.Count < 11 ? double.NaN : v.Sum(); }
    private static Func<Book, BookMatch, double> U(string k) => (b, m) => Us(b, m, k);
    private static Func<string, bool> Has(params string[] w) => s => w.Any(s.Contains);

    private static readonly Def[] Defs =
    {
        new("xg", "Attacking", "Expected goals", '2', false, U("ExpectedGoals"), null, "xG"),
        new("sh", "Attacking", "Shots", '1', false, U("TotalShots"), Has("shotspergame"), "Sh"),
        new("sot", "Attacking", "On target", '1', false, U("ShotsOnTarget"), null, "SoT"),
        new("cc", "Attacking", "Clear-cut chances", '1', false, U("ChancesCreated"), null, "CC"),
        new("poss", "On the ball", "Possession", 'p', false, (b, m) => Us(b, m, "TotalPossession") is > 0 and <= 1 and var v ? v * 100 : Us(b, m, "TotalPossession"), s => s == "possession"),
        new("pas", "On the ball", "Passes completed", 'p', false, (b, m) => Share(Us(b, m, "PassCompleted"), Us(b, m, "PassAttempts")), Has("passcompletion")),
        new("prog", "On the ball", "Progressive passes", '0', false, U("ProgressivePasses"), null, "Prog"),
        new("xga", "Without the ball", "Expected goals against", '2', true, (b, m) => Them(b, m, "ExpectedGoals"), Has("expectedgoalsagainst", "expectedgoalsconceded")),
        new("sha", "Without the ball", "Shots against", '1', true, (b, m) => Them(b, m, "TotalShots"), Has("shotsfaced", "shotsagainst", "shotsconceded")),
        new("ppda", "Without the ball", "Passes allowed per action", '1', true, U("OppositionPassesPerDefensiveAction"), Has("passesperdefensive")),
        new("won", "Without the ball", "Possession won", '0', false, (b, m) => Men(b, m, "PossessionWon"), Has("possessionwon"), "PossW"),
        new("tck", "Without the ball", "Tackles won", '1', false, U("TackleCompleted"), null, "Tck"),
        new("hdr", "Without the ball", "Headers won", '1', false, U("HeaderCompleted"), null, "Hdr"),
        new("km", "Without the ball", "Distance, km", '0', false, (b, m) => Km(Men(b, m, "DistanceRan")), null, "Dist"),
    };
    private static double Km(double team) => team > 1000 ? team / 1000 : team;
    internal static IEnumerable<(string Key, string Name)> Kept => Defs.Select(d => (d.Key, d.Name));

    // Each club's figure. A club's players add up to it: each one's a 90 by his minutes, eleven of them on the pitch. Only where three quarters of the clubs have it
    private static Dictionary<string, double> Ruler(Book b, BookLeague l, Def d)
    {
        var o = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase); if (l == null) return o;
        if (d.League != null) foreach (var c in l.Clubs) foreach (var (k, v) in c.V) if (d.League(k) && Ok(v)) { o[c.Name] = d.How == 'p' && v is > 0 and <= 1 ? v * 100 : v; break; }
        int teams = l.Clubs.Count; if (o.Count * 4 >= teams * 3 && o.Count >= 4) return o; o.Clear(); if (d.Sum == null) return o;
        int at = b.LeagueKeys.IndexOf(d.Sum), mi = b.LeagueKeys.IndexOf("min"), pi = b.LeagueKeys.IndexOf("pos"); if (at < 0 || mi < 0) return o;
        foreach (var g in l.Men.Where(p => p.Club >= 0 && p.Club < teams).GroupBy(p => p.Club))
        {
            double sum = 0, mins = 0, all = 0; foreach (var p in g) { double m = Get(p.V, mi), v = Get(p.V, at); if (!(m > 0)) continue; all += m; if (Ok(v)) { sum += v * m; mins += m; } else if (pi >= 0 && Get(p.V, pi) == 1) mins += m; }      // a keeper isn't asked for shots: he has none
            if (all >= 900 && mins >= all * 0.9) o[l.Clubs[g.Key].Name] = d.How == '0' && d.Key == "km" ? Km(sum / mins * 11) : sum / mins * 11;
        }
        if (o.Count * 4 < teams * 3 || o.Count < 4 || o.Values.Max() - o.Values.Min() < 1e-9) o.Clear(); return o;
    }
    private static double Get(double[] v, int i) => i >= 0 && i < v.Length ? v[i] : double.NaN;
    private static float At(Dictionary<string, double> ruler, double v, bool low) => ruler.Count == 0 || !Ok(v) ? float.NaN : ClubScaleRule.Score(v, Guards.Middle(ruler.Values).Value, ruler.Values.Min(), ruler.Values.Max(), low);

    // ---- chance -----------------------------------------------------------------------------------------------------------------------------------------------------

    // Could two runs of matches this far apart be of the same team? 1: yes, easily. NaN: too few to say
    internal static double Chance(IReadOnlyCollection<double> a, IReadOnlyCollection<double> b)
    {
        if (a.Count < 3 || b.Count < 3) return double.NaN; double ma = a.Average(), mb = b.Average(), va = a.Sum(x => (x - ma) * (x - ma)) / (a.Count - 1) / a.Count, vb = b.Sum(x => (x - mb) * (x - mb)) / (b.Count - 1) / b.Count, v = va + vb;
        if (v <= 1e-12) return Math.Abs(ma - mb) < 1e-9 ? 1 : 0; double t = (ma - mb) / Math.Sqrt(v), df = v * v / (va * va / (a.Count - 1) + vb * vb / (b.Count - 1)); return Beta(df / (df + t * t), df / 2, 0.5);
    }
    internal static string Word(double p) => double.IsNaN(p) ? "Too few matches" : p < 0.01 ? "Clear" : p < 0.10 ? "Likely" : "Could be chance";

    // The regularised incomplete beta function, by its continued fraction
    private static double Beta(double x, double a, double b)
    {
        if (x <= 0) return 0; if (x >= 1) return 1; if (x > (a + 1) / (a + b + 2)) return 1 - Beta(1 - x, b, a); double front = Math.Exp(Gamma(a + b) - Gamma(a) - Gamma(b) + a * Math.Log(x) + b * Math.Log(1 - x)) / a, f = 1, c = 1, d = 0;
        for (int i = 0; i <= 200; i++)
        {
            int m = i / 2; double q = i == 0 ? 1 : i % 2 == 0 ? m * (b - m) * x / ((a + 2 * m - 1) * (a + 2 * m)) : -(a + m) * (a + b + m) * x / ((a + 2 * m) * (a + 2 * m + 1));
            d = 1 + q * d; if (Math.Abs(d) < 1e-30) d = 1e-30; d = 1 / d; c = 1 + q / c; if (Math.Abs(c) < 1e-30) c = 1e-30; f *= c * d; if (Math.Abs(1 - c * d) < 1e-10) break;
        }
        return front * (f - 1);
    }
    private static double Gamma(double x)
    {
        double[] g = { 76.18009172947146, -86.50532032941677, 24.01409824083091, -1.231739572450155, 0.1208650973866179e-2, -0.5395239384953e-5 }; double y = x, t = x + 5.5; t -= (x + 0.5) * Math.Log(t); double s = 1.000000000190015; foreach (double k in g) s += k / ++y; return -t + Math.Log(2.5066282746310005 * s / x);
    }

    // ---- the players ------------------------------------------------------------------------------------------------------------------------------------------------

    private static readonly (string Short, int Mask)[] Places = { ("GK", 1), ("CB", 16), ("FB", 4 | 8 | 32 | 64), ("DM", 128), ("CM", 1024), ("W", 256 | 512 | 2048 | 4096), ("AM", 8192), ("ST", 16384) };      // League.Templates'
    internal static string Short(int pos) { foreach (var (s, m) in Places) if ((pos & m) != 0) return s; return ""; }

    private static readonly (string Key, string From)[] A90 =
    {
        ("xG", "ExpectedGoals"), ("Sh", "TotalShots"), ("xA", "ExpectedAssists"), ("KP", "KeyPasses"), ("Cr", "OpenPlayCrossesCompleted"), ("Prog", "ProgressivePasses"), ("Drb", "DribblesMade"), ("Pas", "PassCompleted"), ("Press", "PressuresCompleted"), ("PossW", "PossessionWon"),
        ("Tck", "TackleCompleted"), ("Int", "Interceptions"), ("Hdr", "HeaderCompleted"), ("npxG", "NonPenaltyExpectedGoals"), ("G", "Goals"), ("SoT", "ShotsOnTarget"), ("Ast", "Assists"), ("CC", "ChancesCreated"), ("OKP", "OpenPlayKeyPasses"), ("CrA", "OpenPlayCrossesAttempted"),
        ("Lost", "PossessionLost"), ("FW", "FoulsAgainst"), ("Spr", "Sprints"), ("Dist", "DistanceRan"), ("KTck", "KeyTackles"), ("Clr", "Clearances"), ("Blk", "ShotsBlockedDefending"), ("KHdr", "KeyHeaders"), ("Fls", "FoulsMade"), ("Con", "Conceded"), ("Sav", "TotalSaves"),
    };
    private static readonly (string Key, string From)[] Totals = { ("Mis", "GoalMistakes"), ("YC", "YellowCardedInMatch"), ("RC", "RedCardedInMatch") };
    private static readonly (string Key, string Won, string Of)[] Shares = { ("Pas%", "PassCompleted", "PassAttempts"), ("Hdr%", "HeaderCompleted", "HeaderAttempts"), ("Tck%", "TackleCompleted", "TackleAttempts"), ("Held%", "SavesHeld", "TotalSaves") };
    private static readonly string[] ByHundred = { "Pas%", "Hdr%", "Tck%", "Held%", "Sv%" };

    // His figures of some matches, as the league's reading has them (ScoreRule.Raws, the position, the minutes, the rating). What a match doesn't say, xG prevented above all, is left out of his score
    internal static float[] Row(Book b, IEnumerable<BookMan> his, int pos)
    {
        int n = ScoreRule.Raws.Length; var o = new float[n + 3]; Array.Fill(o, float.NaN); var l = his.Where(m => m.Mins > 0).ToList(); double mins = l.Sum(m => m.Mins); o[n] = pos; o[n + 1] = (float)mins; if (mins <= 0) return o;
        double Sum(string k) { int i = b.ManKeys.IndexOf(k); double s = 0; int had = 0; foreach (var m in l) if (Get(m.V, i) is var v && Ok(v)) { s += v; had++; } return had * 2 >= l.Count && had > 0 ? s : double.NaN; }
        foreach (var (k, from) in A90) o[ScoreRule.At(k)] = (float)(Sum(from) * 90 / mins); foreach (var (k, from) in Totals) o[ScoreRule.At(k)] = (float)Sum(from);
        foreach (var (k, won, of) in Shares) o[ScoreRule.At(k)] = (float)Share(Sum(won), Sum(of)); double sav = Sum("TotalSaves"), con = Sum("Conceded"); o[ScoreRule.At("Sv%")] = (float)Share(sav, sav + con);
        int c = b.ManKeys.IndexOf("Conceded"); if (pos == 1) o[ScoreRule.At("CS")] = (float)(l.Count(m => Get(m.V, c) == 0 && m.Mins >= 60) * 90 / mins);
        int r = b.ManKeys.IndexOf("TotalRating"); var marks = l.Where(m => Ok(Get(m.V, r))).ToList(); if (marks.Count > 0) o[n + 2] = (float)marks.Average(m => m.V[r]); return o;
    }

    internal sealed class Peers
    {
        public readonly PeerPool Pool; public readonly Dictionary<string, float[]> By = new(StringComparer.OrdinalIgnoreCase); private readonly Dictionary<int, (string Last, float[] Row)> _no = new(); private readonly double[] _unit; public int Count;
        internal Peers(Book b, BookLeague l)
        {
            int n = ScoreRule.Raws.Length; Pool = new PeerPool(l.Comp, true); var at = ScoreRule.Raws.Select(r => b.LeagueKeys.IndexOf(r.Key)).Concat(new[] { "pos", "min", "rating" }.Select(k => b.LeagueKeys.IndexOf(k))).ToArray(); var all = new List<float[]>();
            foreach (var p in l.Men) { var o = new float[n + 3]; for (int i = 0; i < o.Length; i++) o[i] = (float)Get(p.V, at[i]); all.Add(o); By[p.Name] = o; if (p.Rec >= 0) _no[p.Rec] = (Last(p.Name), o); }
            foreach (string g in GroupRule.Keys) { var rows = all.Where(o => o[n + 1] >= PeerMins && !float.IsNaN(o[n]) && GroupRule.Of(Short((int)o[n])) == g).ToList(); if (rows.Count > 0) { Pool.Set(g, rows, n); Count += rows.Count; } }
            // FM has some of these in other units over a season than in a match (shares of 1, metres): told by where the league's middle lies
            _unit = new double[n]; for (int i = 0; i < n; i++)
            {
                _unit[i] = 1; string k = ScoreRule.Raws[i].Key; if (Guards.Middle(all.Where(o => o[n + 1] >= PeerMins && float.IsFinite(o[i])).Select(o => (double)o[i])) is not { } mid) continue;
                if (ByHundred.Contains(k) && mid.High <= 1.0) _unit[i] = 0.01; if (k == "Dist") _unit[i] = mid.Mid > 1000 ? 1000 : 1;
            }
        }
        // FM may write a name in two ways: then the same number in its database and the same surname
        internal float[] Find(string name, int rec) => By.TryGetValue(name, out var o) ? o : rec >= 0 && _no.TryGetValue(rec, out var q) && Is(q.Last, Last(name)) ? q.Row : null;
        private static string Last(string name) => name.Split(' ', StringSplitOptions.RemoveEmptyEntries).LastOrDefault() ?? "";
        internal float[] Fit(float[] row) { var o = (float[])row.Clone(); for (int i = 0; i < _unit.Length; i++) { if (ScoreRule.Raws[i].Key == "Dist" && o[i] > 1000) o[i] /= 1000; o[i] *= (float)_unit[i]; } return o; }      // a match's distance in metres or in kilometres, whichever FM gives
        internal int? Score(float[] row) { string s = Short((int)row[ScoreRule.Raws.Length]); return GroupRule.Of(s) is { } g && Pool.Score(g, row, s) is { } o ? o.Score : null; }
    }

    private static (string, int) Id(BookMan m) => (m.Name, 0);

    // ---- all of it -------------------------------------------------------------------------------------------------------------------------------------------------

    internal static OverFacts Work(Book b, OverPick p, string team, int today)
    {
        var f = new OverFacts { Team = team }; if (b == null) return f; var all = BookRule.Seasons(b, today); f.Seasons = all.ConvertAll(s => s.Name); if (all.Count == 0) return f;
        int at = p.Season == "" ? all.Count - 1 : all.FindIndex(s => s.Name == p.Season); if (at < 0) at = all.Count - 1; f.Season = at; var me = all[at]; f.League = me.League ?? (at > 0 && !p.Past ? all[at - 1].League : null);      // a season just begun has no scale of its own yet: last season's
        var played = me.Matches.Where(m => !Friendly(m.Comp)).ToList(); f.Comps = played.Select(m => m.Comp).Where(c => c != "").Distinct().ToList(); f.Club = played.Count > 0 ? played[^1].Team : team;
        if (p.Past) { Past(b, p, f, all); return f; }
        f.Matches = played.Where(m => p.Comp == "" || Is(m.Comp, p.Comp)).ToList(); f.Changes = Changes(f.Matches); f.Thin = f.Matches.Count(m => m.Thin); f.Bars = f.Matches.Select(m => Us(b, m, "ExpectedGoals") - Them(b, m, "ExpectedGoals")).ToArray();
        (f.A0, f.A1, f.B0, f.B1) = Spans(f, p); var late = f.Matches.GetRange(f.B0, Math.Max(0, f.B1 - f.B0)); var early = f.Matches.GetRange(f.A0, Math.Max(0, f.A1 - f.A0));
        if (p.Period != "own") { if (p.With == "season") (f.Early, f.Late) = ("Season", "Period"); if (p.With == "last") { f.Apart = true; f.A0 = f.A1 = 0; (f.Early, f.Late) = ("Last season", "Period"); early = at > 0 ? all[at - 1].Matches.Where(m => !Friendly(m.Comp) && (p.Comp == "" || Is(m.Comp, p.Comp))).ToList() : new(); } }
        f.Was = Sum(early); f.Is = Sum(late);
        foreach (var d in Defs)
        {
            var x = early.Select(m => d.Of(b, m)).Where(Ok).ToList(); var y = late.Select(m => d.Of(b, m)).Where(Ok).ToList(); if (x.Count + y.Count == 0) continue; var r = Ruler(b, f.League, d); var l = new OverLine { Key = d.Key, Group = d.Group, Name = d.Name, How = d.How, Low = d.Low, Of = r.Count };
            if (x.Count > 0) l.Was = x.Average(); if (y.Count > 0) l.Is = y.Average(); l.WasAt = At(r, l.Was, d.Low); l.At = At(r, l.Is, d.Low); l.Word = x.Count == 0 || y.Count == 0 ? "" : p.With == "season" && p.Period != "own" ? "" : Word(Chance(x, y)); f.Lines.Add(l);
        }
        var peers = f.League is { Men.Count: > 0 } ? new Peers(b, f.League) : null; f.Peers = peers?.Count ?? 0; var was = early.SelectMany(m => m.Men).ToLookup(Id); var now = late.SelectMany(m => m.Men).ToLookup(Id); int n = ScoreRule.Raws.Length;
        foreach (var id in was.Select(g => g.Key).Union(now.Select(g => g.Key)))
        {
            var his = now[id].Concat(was[id]).ToList(); var o = new OverMan { Name = id.Item1, Rec = his[0].Rec }; int pos = Where(peers, his); o.Pos = Short(pos); o.Group = Order(o.Pos); var (x, y) = (Row(b, was[id], pos), Row(b, now[id], pos)); o.WasMins = x[n + 1]; o.Mins = y[n + 1]; o.Came = o.WasMins <= 0;
            if (peers != null) { x = peers.Fit(x); y = peers.Fit(y); if (o.WasMins >= Least) o.Was = peers.Score(x); if (o.Mins >= Least) o.Score = peers.Score(y); }
            if (o.WasMins + o.Mins > 0) f.Men.Add(o); if (p.Man == o.Name) { f.Man = o; f.ManLines = Of(b, peers, x, y, was[id].ToList(), now[id].ToList(), o.Pos); }
        }
        f.Men = f.Men.OrderByDescending(m => m.Change.HasValue).ThenByDescending(m => m.Change ?? 0).ThenByDescending(m => m.Mins).ThenByDescending(m => m.WasMins).ToList(); return f;
    }
    private static int Order(string pos) => Array.FindIndex(Places, q => q.Short == pos) is >= 0 and var i ? i : 9;
    private static int Where(Peers peers, List<BookMan> his)
    {
        if (peers?.Find(his[0].Name, his[0].Rec) is { } r && r[ScoreRule.Raws.Length] is > 0 and < 1e6f and var v) return (int)v; return his.Where(m => m.Pos > 0).GroupBy(m => m.Pos).OrderByDescending(g => g.Sum(m => Ok(m.Mins) ? m.Mins : 0)).FirstOrDefault()?.Key ?? 0;
    }

    private static readonly string[] Keeper = { "Sv%", "CS", "Con", "Sav", "Held%", "Pas%", "Prog", "Pas", "PossW", "Clr", "Mis" }, Outfield = { "npxG", "Sh", "SoT", "xA", "KP", "CC", "Cr", "Drb", "Pas%", "Prog", "Lost", "Press", "PossW", "Tck", "Tck%", "Int", "Clr", "Hdr", "Hdr%", "Dist" };
    private static List<OverLine> Of(Book b, Peers peers, float[] x, float[] y, List<BookMan> was, List<BookMan> now, string pos)
    {
        var o = new List<OverLine>(); string g = GroupRule.Of(pos); foreach (string k in pos == "GK" ? Keeper : Outfield)
        {
            int i = ScoreRule.At(k); var r = ScoreRule.Raws[i]; if (float.IsNaN(x[i]) && float.IsNaN(y[i])) continue; var l = new OverLine { Key = k, Name = r.Label, Low = r.Low, How = k.EndsWith('%') ? 'p' : k is "npxG" or "xA" ? '2' : '1', Was = x[i], Is = y[i] };
            if (l.How == 'p') { if (l.Was <= 1) l.Was *= 100; if (l.Is <= 1) l.Is *= 100; } if (k == "Dist") { l.Was = Km(l.Was); l.Is = Km(l.Is); }
            if (peers != null && g != null) { if (x[ScoreRule.Raws.Length + 1] >= Least && peers.Pool.Pct(g, i, x[i], r.Low) is { } a) l.WasAt = a / 100f; if (y[ScoreRule.Raws.Length + 1] >= Least && peers.Pool.Pct(g, i, y[i], r.Low) is { } c) l.At = c / 100f; }
            List<double> Each(List<BookMan> his) => his.Where(m => m.Mins >= 30).Select(m => (double)Row(b, new[] { m }, pos == "GK" ? 1 : 0)[i]).Where(Ok).ToList(); if (was.Count > 0 && now.Count > 0) l.Word = Word(Chance(Each(was), Each(now))); o.Add(l);
        }
        return o;
    }

    // ---- past seasons -------------------------------------------------------------------------------------------------------------------------------------------------

    // Every season by the league's own reading of it: the club beside its league, a player beside that season's players. A season before the book began has none, and is left empty
    private static void Past(Book b, OverPick p, OverFacts f, List<BookRule.Season> all)
    {
        string Club(BookRule.Season s) => s.Matches.Count > 0 ? s.Matches[^1].Team : f.Team; var me = all[f.Season]; var peers = all.ConvertAll(s => s.League is { Men.Count: > 0 } ? new Peers(b, s.League) : null); f.Matches = me.Matches.Where(m => !Friendly(m.Comp)).ToList(); f.Thin = f.Matches.Count(m => m.Thin); f.Is = Sum(f.Matches); f.Peers = peers[f.Season]?.Count ?? 0;
        foreach (var d in Defs)
        {
            var l = new OverLine { Key = d.Key, Group = d.Group, Name = d.Name, How = d.How, Low = d.Low, Years = new() }; foreach (var s in all)
            {
                var r = Ruler(b, s.League, d); double v = r.TryGetValue(Club(s), out double x) ? x : double.NaN; l.Years.Add((v, At(r, v, d.Low))); if (s != me) continue; l.Is = v; l.At = l.Years[^1].At; l.Of = r.Count; if (Ok(v)) l.Place = 1 + r.Values.Count(q => d.Low ? q < v - 1e-9 : q > v + 1e-9);
            }
            if (l.Years.Any(y => Ok(y.V))) f.Lines.Add(l);
        }
        int n = ScoreRule.Raws.Length; int? Of(Peers q, float[] row) => row != null && row[n + 1] >= PeerMins ? q.Score(row) : null;
        OverMan Man(string name, int rec) { var o = new OverMan { Name = name, Rec = rec, Years = peers.ConvertAll(q => Of(q, q?.Find(name, rec))) }; o.Score = o.Years[f.Season]; if (peers[f.Season]?.Find(name, rec) is { } row) { o.Mins = Ok(row[n + 1]) ? row[n + 1] : 0; o.Pos = float.IsFinite(row[n]) ? Short((int)row[n]) : ""; } return o; }
        string our = Club(me); if (me.League is { } l0)
        {
            int c = l0.Clubs.FindIndex(q => Is(q.Name, our)); var had = new HashSet<float[]>(); foreach (var (name, rec) in l0.Men.Where(m => c >= 0 && m.Club == c).Select(m => (m.Name, m.Rec)).Concat(me.Matches.SelectMany(m => m.Men).Select(m => (m.Name, m.Rec)).Distinct()))
                if (peers[f.Season]?.Find(name, rec) is { } row && had.Add(row) && Man(name, rec) is { Mins: > 0 } o) f.Men.Add(o);
            f.Men = f.Men.OrderByDescending(m => m.Score ?? -1).ThenByDescending(m => m.Mins).ToList();
        }
        if (p.Man != "" && f.Men.Find(m => m.Name == p.Man) is { } him)
        {
            f.Man = him; string g = GroupRule.Of(him.Pos); foreach (string k in him.Pos == "GK" ? Keeper.Append("xGP") : Outfield)
            {
                int i = ScoreRule.At(k); var r = ScoreRule.Raws[i]; var l = new OverLine { Key = k, Name = r.Label, Low = r.Low, How = k.EndsWith('%') ? 'p' : k is "npxG" or "xA" or "xGP" ? '2' : '1', Years = new() };
                foreach (var q in peers) { double v = q?.Find(him.Name, him.Rec) is { } row && float.IsFinite(row[i]) ? row[i] : double.NaN; float a = Ok(v) && g != null && q.Pool.Pct(g, i, (float)v, r.Low) is { } c ? c / 100f : float.NaN; if (l.How == 'p' && v is > 0 and <= 1) v *= 100; if (k == "Dist") v = Km(v); l.Years.Add((v, a)); }
                (l.Is, l.At) = l.Years[f.Season]; if (Ok(l.Is)) f.ManLines.Add(l);
            }
        }
        if (!p.Whole || me.League == null) return;
        var rulers = Defs.Select(d => (d, r: Ruler(b, me.League, d))).Where(q => q.r.Count > 0).ToList();
        foreach (var c in me.League.Clubs) { var l = rulers.ConvertAll(q => { double v = q.r.TryGetValue(c.Name, out double x) ? x : double.NaN; return new OverLine { Key = q.d.Key, Name = q.d.Name, How = q.d.How, Is = v, At = At(q.r, v, q.d.Low) }; }); if (l.Any(x => Ok(x.Is))) f.Clubs.Add((c.Name, l, Is(c.Name, our))); }
        f.Clubs = f.Clubs.OrderByDescending(c => c.Lines.Where(l => !float.IsNaN(l.At)).Select(l => l.At).DefaultIfEmpty(0).Average()).ToList();
        var league = me.League; f.Best = league.Men.Select(m => { var row = peers[f.Season]?.Find(m.Name, m.Rec); return new OverMan { Name = m.Name, Rec = m.Rec, Score = Of(peers[f.Season], row), Mins = row != null && Ok(row[n + 1]) ? row[n + 1] : 0, Pos = row != null && float.IsFinite(row[n]) ? Short((int)row[n]) : "" }; }).Where(o => o.Score != null && o.Mins >= 900).OrderByDescending(o => o.Score).ThenByDescending(o => o.Mins).Take(40).ToList();
    }

    // ---- presses ------------------------------------------------------------------------------------------------------------------------------------------------------

    internal static bool Press(OverPick p, OverFacts f, string what)
    {
        string menu = p.Menu; p.Menu = ""; int at = what.IndexOf(':'); string a = at < 0 ? what : what[..at], v = at < 0 ? "" : what[(at + 1)..];
        switch (a)
        {
            case "menu": p.Menu = menu == v ? "" : v; return true;
            case "shut": return menu != "";
            case "view": p.Past = v == "past"; if (!p.Past) p.Whole = false; else if (p.Season == "" && f.Season >= 0) p.Season = f.Seasons[f.Season]; p.Man = ""; return true;
            case "season": p.Season = v == f.Seasons.LastOrDefault() && !p.Past ? "" : v; if (!f.Seasons.Contains(v)) return false; if (p.Period is "own" || p.Period.StartsWith("tactic:", StringComparison.Ordinal)) p.Period = "tactic"; return true;
            case "comp": p.Comp = v; if (p.Period == "own" || p.Period.StartsWith("tactic:", StringComparison.Ordinal)) p.Period = "tactic"; return true;
            case "period": if (p.Period == "own" && p.With is not ("same" or "season" or "last")) p.With = "before"; p.Period = v; if (v == "all" && p.With is ("before" or "same") && f.Season > 0) p.With = "last"; return true;      // nothing of the season is before all of it
            case "with": p.With = v; if (p.Period == "own") p.Period = "tactic"; return true;
            case "whole": p.Whole = v == "1"; p.Man = ""; return true;
            case "man": p.Man = p.Man == v ? "" : v; return true;
            case "from": return int.TryParse(v, out int i) && Drag(p, f, 2, i);
        }
        return false;
    }

    // One of the four ends taken to another gap between two matches (0: before the first). end: 0 and 1 of the time compared with, 2 and 3 of the period. They never cross, and each keeps a match
    internal static bool Drag(OverPick p, OverFacts f, int end, int to)
    {
        int n = f.Matches.Count; if (n < 2) return false; int a0 = f.A0, a1 = f.A1, b0 = f.B0, b1 = f.B1; if (f.Apart || a1 > b0) { a0 = 0; a1 = b0; } to = Math.Clamp(to, 0, n); var was = (a0, a1, b0, b1, p.Period);
        if (end == 2) { b0 = Math.Clamp(to, 1, b1 - 1 < 1 ? n - 1 : b1 - 1); if (a1 == was.b0 || a1 > b0) a1 = b0; if (a0 >= a1) a0 = 0; } else if (end == 3) b1 = Math.Max(to, b0 + 1); else if (end == 0) a0 = Math.Min(to, Math.Max(0, a1 - 1)); else a1 = Math.Clamp(to, a0 + 1, Math.Max(a0 + 1, b0));
        if (b1 <= b0) b1 = n; if (was == (a0, a1, b0, b1, "own")) return false; (p.A0, p.A1, p.B0, p.B1, p.Period) = (a0, a1, b0, b1, "own"); return true;
    }
}
