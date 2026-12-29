using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Outlier;

// What the report of a match that is over says, worked out from what FM gives (MatchNowPast asks for it, MatchGridPast.cs draws it). No Unity or FM types here
// (tests: MatchPastTests.cs).
internal sealed class PastFacts
{
    public BreakFacts Report = new() { Over = true };
    public string HomeBoss = "", AwayBoss = "", Day = "", Ground = "", Weather = "", Crowd = "", Sum = "", Watch = "Goals"; public bool CanWatch, CanStats, CanLoad; public bool? Graphs;      // Watch: what FM's button plays; CanLoad: FM has graphs of it that aren't loaded; Graphs: FM has loaded them (its HasChalkboardData), null while it hasn't said; Sum: over two legs
    public readonly List<(string Name, double Home, double Away, char How)> Figures = new();
    public readonly double[] Zones = { double.NaN, double.NaN, double.NaN }, Theirs = { double.NaN, double.NaN, double.NaN };     // how much of a side's play was in each third, the home side attacking to the right; Theirs: only where FM's two sides differ
}

// One of the players of a finished match as FM has him: What: its PlayerStatsIncidentTypeDataCollection, At: the minute beside it
internal sealed class PastMan { public NowSaid S = new(); public double What = double.NaN, At = double.NaN; }
// A row of FM's list of what decided a match (EventInfos). It is one man's, with every minute he did it in: "23, 71". Kind: 0 a goal, 1 an own goal, 2 a penalty, 3 a red card, 4 and 5
// a penalty of a shoot-out scored and missed (FM's FixturesCardMatchEventTypeDataCollection)
internal sealed class PastRow { public int Kind = -1; public string Who = "", Second = "", When = ""; }
// One of the eleven who began, as FM's line-up of the match has him
internal sealed class PastPlace { public int No, Pos; public double Role = double.NaN, Mark = double.NaN; }

internal static class PastRule
{
    // FM's own fifteen, in the order of its page: as FM calls them, as ours does, how they are written ('1': one place, '2': two)
    internal static readonly (string Path, string Name, char How)[] Figures =
    {
        ("ExpectedGoals", "Expected goals", 'g'), ("TotalShots", "Shots", 'n'), ("ShotsOnTarget", "On target", 'n'), ("ChancesCreated", "Clear-cut chances", 'n'), ("Corners", "Corners", 'n'), ("TotalPossession", "Possession", 'p'),
        ("PassCompletionPercentage", "Passes completed", 'p'), ("ProgressivePasses", "Progressive passes", 'n'), ("CrossCompletionPercentage", "Crosses completed", 'p'), ("OppositionPassesPerDefensiveAction", "OPPDA", 'g'),
        ("FoulsMade", "Fouls", 'n'), ("YellowCards", "Yellow cards", 'n'), ("RedCards", "Red cards", 'n'), ("DistanceRan", "Distance, km", 'k'), ("AverageRatingFloat", "Average rating", '1')
    };
    // Those FM has kept for one side at least; of the other it says nothing then, and so do we
    internal static void Put(PastFacts p, double[] home, double[] away)
    {
        p.Figures.Clear(); for (int i = 0; i < Figures.Length; i++) { double a = home[i], b = away[i]; if (double.IsNaN(a) && double.IsNaN(b)) continue; if (Figures[i].How == '1') { a = NowRule.Mark(a); b = NowRule.Mark(b); if (double.IsNaN(a) && double.IsNaN(b)) continue; } p.Figures.Add((Figures[i].Name, a, b, Figures[i].How)); }
        // an old match of which FM only knows that there was one: noughts all over
        if (p.Figures.All(f => !(f.Home > 0) && !(f.Away > 0))) p.Figures.Clear();
    }

    private static bool Played(NowSaid s) => s.V[NowRule.Km] > 0 || s.V[NowRule.PassOf] > 0 || NowRule.Mark(s.Total) > 0 || NowRule.Mark(s.Rating) > 0;
    private static bool Came(PastMan m) => m.What is 1 or 6 or 7;

    // Who began and who came on, with the minutes FM has. places: FM's line-up of the match; without it, those of whom FM doesn't say that they came on. unsaid: those who
    // must have come on, though FM doesn't say when
    internal static (HashSet<int> Began, HashSet<int> Unsaid) Sort(IReadOnlyList<PastMan> men, IReadOnlyList<PastPlace> places)
    {
        foreach (var m in men)
        {
            double at = m.At > 0 && m.At < 200 ? m.At : double.NaN; m.S.On = m.S.Off = double.NaN;
            if (m.What == 6) m.S.Off = at; else if (Came(m)) m.S.On = at; else if (m.What == 2 || m.What == 5) m.S.Off = at; if (m.What is 5 or 7) m.S.Hurt = true;
            if (places.FirstOrDefault(p => p.No == m.S.No) is { } his) { if (his.Pos != 0) m.S.Pos = his.Pos; if (double.IsNaN(m.S.Rating)) m.S.Rating = his.Mark; }
        }
        // on and off again: FM has only the minute he went. He came on in one in which more went off than came on (Palace 1-3 Liverpool, 0.52.0: two off at 45', one on, and one off at 58')
        var free = men.Where(m => m.S.Off > 0).Select(m => m.S.Off).ToList(); foreach (var m in men) if (m.S.On > 0) free.Remove(m.S.On);
        foreach (var m in men.Where(m => m.What == 6 && m.S.Off > 0).OrderBy(m => m.S.Off)) { bool own = free.Remove(m.S.Off); if (free.Where(q => q <= m.S.Off).DefaultIfEmpty(double.NaN).Min() is > 0 and var came) { m.S.On = came; free.Remove(came); } if (own) free.Add(m.S.Off); }
        var known = men.Where(m => m.S.No > 0).ToList(); var nos = known.Select(m => m.S.No).ToHashSet(); var began = places.Where(p => nos.Contains(p.No)).Select(p => p.No).ToHashSet();
        if (began.Count < 7) began = known.Where(m => !Came(m) && Played(m.S)).Select(m => m.S.No).ToHashSet();
        if (began.Count > 11) began = known.Where(m => began.Contains(m.S.No)).Take(11).Select(m => m.S.No).ToHashSet();
        return (began, known.Where(m => !began.Contains(m.S.No) && !(m.S.On > 0) && (Came(m) || Played(m.S))).Select(m => m.S.No).ToHashSet());
    }

    // The fullest of FM's lists of what happened to a side: the one with most goals, and of two alike the longer one
    internal static List<NowEvent> Fullest(IEnumerable<List<NowEvent>> all) =>
        all.Select(l => l.Where(e => e.Minute >= 0 && e.Who != "").ToList()).OrderByDescending(l => l.Count(NowTable.Scores)).ThenByDescending(l => l.Count).FirstOrDefault() ?? new();

    // One list for both sides: whose it is, by the man's name. An own goal counts for the others. One who isn't known, or whose name is in both: left out
    internal static List<NowEvent> Of(bool home, IEnumerable<NowEvent> both, IReadOnlyCollection<string> ours, IReadOnlyCollection<string> theirs) =>
        both.Where(e => { bool a = ours.Contains(e.Who), b = theirs.Contains(e.Who); return a != b && (e.Kind == NowKind.Own ? b : a); }).Select(e => new NowEvent { Home = home, Minute = e.Minute, Kind = e.Kind, Who = e.Who, Second = e.Second }).ToList();

    // FM's short list of a result, its own numbers (PastRow)
    internal static NowKind? Brief(int fm) => fm switch { 0 => NowKind.Goal, 1 => NowKind.Own, 2 => NowKind.Pen, 3 => NowKind.Red, _ => null };
    // What a side has in those lists, each time by itself: 0.52.0 took the first of a man's minutes and lost the second goal of two. An own goal counts for the side he doesn't play for,
    // whichever list it is in. Who set up which of several isn't said, so nobody is named
    internal static List<NowEvent> Each(bool home, IEnumerable<PastRow> mine, IEnumerable<PastRow> other, IReadOnlyCollection<string> ours, IReadOnlyCollection<string> theirs)
    {
        var l = new List<NowEvent>(); var seen = new HashSet<(int, string, string)>();
        foreach (var (r, here) in mine.Select(r => (r, true)).Concat(other.Select(r => (r, false))))
        {
            if (Brief(r.Kind) is not { } kind || r.Who == "") continue; bool a = ours.Contains(r.Who), b = theirs.Contains(r.Who); if (!(kind == NowKind.Own && a != b ? b : here)) continue;
            var at = LastMatchPlan.When(r.When); if (at.Count > 1 && !seen.Add((r.Kind, r.Who, r.When))) continue;      // the same man's row again, with all of them in it
            foreach (int m in at) l.Add(new NowEvent { Home = home, Minute = m, Kind = kind, Who = r.Who, Second = at.Count == 1 ? r.Second : "" });
        }
        return l;
    }
    // Yellow and red cards and injuries, which those lists don't have: from the one thing FM keeps of each player. Of one booked and taken off it keeps only that he went off
    internal static List<NowEvent> Marked(bool home, IEnumerable<PastMan> men, IReadOnlyCollection<NowEvent> told) => men.Where(m => m.What is 3 or 4 or 5 && m.At > 0 && m.At < 200)
        .Select(m => new NowEvent { Home = home, Minute = (int)m.At, Kind = m.What == 3 ? NowKind.Yellow : m.What == 4 ? NowKind.Red : NowKind.Hurt, Who = Says(m.S) }).Where(e => e.Who != "" && !told.Any(q => q.Kind == e.Kind && q.Who == e.Who)).ToList();
    internal static string Says(NowSaid s) => s.Shirt != "" ? s.Shirt : OfferFigures.Surname(s.P.Name);

    // Whether there is a place for graphs that aren't in yet: where FM has them, so that nothing moves as they come; while it hasn't said, until it has had its time
    internal static bool Awaited(PastFacts p) => p.Graphs is { } has ? has && !p.CanLoad : !p.Report.Settled && !p.CanLoad;
    // Whether the page can be shown. told: all but the graphs is in; age: seconds since it was asked for. FM's graphs aren't waited for: where there are some their places are kept
    internal static bool Ready(PastFacts p, bool told, float age) => p.Report.Settled || (told || age > 0.9f) && (p.Graphs != null || p.CanLoad);
    // Whether nothing more is to come. drawn: every graph is in
    internal static bool Over(PastFacts p, bool told, bool drawn, float age) => told && drawn || age > (p.Graphs == true ? 5f : 1.6f);

    // How long it was: 90, or 120 where something happened after that
    internal static int Length(IEnumerable<NowEvent> events, float last) => last > 100 || events.Any(e => e.Minute > 90) ? 120 : 90;

    // "Saturday 5 September 2026"
    internal static string Day(string s) => BreakRule.Date(s) is { } d ? d.ToString("dddd d MMMM yyyy", CultureInfo.InvariantCulture) : "";
    internal static string Crowd(double n) => n > 0 ? n.ToString("#,0", CultureInfo.InvariantCulture) + " there" : "";
    internal static string Sum(double home, double away, bool second) => second && home >= 0 && away >= 0 ? $"{home:0} - {away:0} over two legs" : "";

    // FM counts each side's own first third as 1 and its last as 3. Where the two say the same of the pitch it is one figure for each third
    internal static void Thirds(PastFacts p, int[] home, int[] away)
    {
        for (int i = 0; i < 3; i++) p.Zones[i] = p.Theirs[i] = double.NaN; if (home == null || away == null || home.Sum() <= 0 && away.Sum() <= 0) return;
        bool alike = Enumerable.Range(0, 3).All(i => Math.Abs(home[i] - away[2 - i]) <= 1); for (int i = 0; i < 3; i++) { p.Zones[i] = home[i]; if (!alike) p.Theirs[i] = away[2 - i]; }
    }
}
