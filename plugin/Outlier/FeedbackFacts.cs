using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// 0.12 (Nathan 23 Dec 03:22 "Feedback needs work throughout", 03:32 "Build as drawn"): what Performance Feedback's five tabs say,
// as FeedbackPage reads it from FM and FeedbackPlan draws it. No Unity or FM types here (tests: FeedbackTests.cs; pictures:
// tools/club-preview).
internal enum Fb { Overall, Recruitment, Match, Tactics, Squad }

// One side's verdict: FM's grade from 1 (F) to 12 (A+), 0 where FM has none, -1 not answered; and its sentence.
internal sealed class Verdict
{
    public int Grade = -1;
    public string Text = "";
    public bool Known => Grade > 0 || Text != "";
}

// FM's lists of remarks. In: FM has answered, be it with none.
internal sealed class Remarks
{
    public readonly List<(string Text, bool Good)> All = new();
    public bool In;
    public int Good => All.Count(r => r.Good);
}

internal sealed class DealSaid
{
    public Named P = new();
    public string Nation = "", WageText = "";
    public double Fee = double.NaN, Wage = double.NaN, WageNow = double.NaN;
    public bool Loan;
    public readonly Verdict Board = new(), Fans = new();
}

internal sealed class MatchSaid
{
    public string Day = "", When = "", Result = "", Ground = "";
    public Named Opp = new(), HomeSide = new(), AwaySide = new(), Comp = new() { Kind = 2 };
    public bool Next;                                  // still to be played
    public double Crowd = double.NaN;
    public readonly double[] Home = { double.NaN, double.NaN, double.NaN, double.NaN, double.NaN }, Away = { double.NaN, double.NaN, double.NaN, double.NaN, double.NaN };   // goals, shots, on target, fouls, possession
    public readonly List<string> HomeGoals = new(), AwayGoals = new();
    public uint? OppInk;
    public readonly Verdict Board = new(), Fans = new();
    public readonly Remarks BoardGood = new(), BoardBad = new(), FansGood = new(), FansBad = new(), BoardHopes = new(), FansHopes = new();
    public string BoardExpect = "", FansExpect = "";
    public int Order => ClubRead.DayNumber(Day);
    public string Key => Day + "/" + Opp.Name;
    // are we at home; null while FM hasn't said who plays where
    public bool? AtHome => !Opp.Is ? null : AwaySide.Is && AwaySide.Name == Opp.Name ? true : HomeSide.Is && HomeSide.Name == Opp.Name ? false : null;
    // 1 won, 0 drawn, -1 lost, 2 not known
    public int Went => AtHome is not { } at || double.IsNaN(Home[0]) || double.IsNaN(Away[0]) ? 2 : Math.Sign((Home[0] - Away[0]) * (at ? 1 : -1));
    public string Score => double.IsNaN(Home[0]) || double.IsNaN(Away[0]) ? Result : $"{Home[0]:0} - {Away[0]:0}";
}

internal sealed class AreaSaid { public string Name = ""; public readonly Remarks Said = new(); }
internal sealed class Post { public string Name = "", Initials = "", Text = "", Likes = ""; }

// A figure of the team's in its league. Area: which row of the Tactics tab it stands beside.
internal sealed class TeamFigure { public int Area, Order; public string What = "", Value = "", MeanText = "", MedianText = ""; public int Place, Of; public float At = float.NaN, Mid = float.NaN; public bool League; }      // Mid: where the median of the league's clubs stands on the bar

internal sealed class Mood
{
    public string Name = "", Level = "", Text = "";
    public double Of100 = double.NaN; public int Step = -1;       // FM's eight steps, 0 to 7
    public readonly Remarks Said = new();
    public bool Known => Level != "" || Text != "" || !double.IsNaN(Of100);
}

internal sealed class ManSaid
{
    public Named P = new();
    public readonly Verdict Fans = new();
    public readonly List<double> Last = new();         // the oldest first
    public double Rating = double.NaN;
    public double Average => Last.Any(r => r > 0) ? Last.Where(r => r > 0).Average() : Rating;
}

internal sealed class FeedbackFacts
{
    public Fb Tab;
    public readonly Verdict Board = new(), Fans = new();           // the tab's own
    // Overall: Club Vision, Match, Recruitment, Tactics, Squad
    public readonly List<(string Name, Verdict Board, Verdict Fans)> Areas = new();
    public readonly Remarks BoardGood = new(), BoardBad = new(), FansGood = new(), FansBad = new();
    // Recruitment
    public readonly List<DealSaid> In = new(), Out = new();
    public bool InKnown, OutKnown;
    // Match
    public readonly List<MatchSaid> Matches = new();
    public bool MatchesKnown;
    public uint? OurInk;
    // Tactics
    public readonly List<AreaSaid> Tactics = new();
    public readonly List<Post> Posts = new();
    public bool PostsKnown;
    public readonly List<TeamFigure> Figures = new();
    public readonly List<OppPlan.Shape>[] Shapes = { new(), new() };      // used out of possession, in possession
    public bool ShapesKnown;
    public string League = "";
    // Squad
    public readonly Mood Backing = new(), Air = new();
    public readonly List<ManSaid> Men = new();
    public bool MenKnown;

    public bool Void => !Board.Known && !Fans.Known;
}

// What Nathan has chosen on the page: kept while the page is away
internal sealed class FeedbackView
{
    public bool Out;                                    // Recruitment: the players who left
    public int Kind;                                    // 0 every deal, 1 bought or sold, 2 free, 3 loans
    public string Match = "";                           // Match: MatchSaid.Key, "" the last one played
}

internal static class FeedbackRule
{
    internal static readonly string[] AreaNames = { "Formation", "Build-up Play", "Entertainment", "Attacking", "Defending" };
    // FM's tacticsfeedbackcategory of each, as its own page has it (FeedbackTacticsBlock: 5, 0, 3, 1, 2)
    internal static readonly int[] AreaOf = { 5, 0, 3, 1, 2 };

    // FM's tabs in its own order (FeedbackCard's composition sets); Competition is a nation's
    private static readonly string[] Sets = { "Performance", "Competition", "Recruitment", "Match", "Tactics", "Squad" };
    internal static Fb? TabOf(string set)
    {
        const string a = "FeedbackCard", z = "GridCompositionSet";
        if (set == null || !set.StartsWith(a, StringComparison.Ordinal)) return null;
        string n = set.Substring(a.Length);
        int cut = n.IndexOf(z, StringComparison.Ordinal);
        return (cut < 0 ? n : n.Substring(0, cut)) switch { "Performance" => Fb.Overall, "Recruitment" => Fb.Recruitment, "Match" => Fb.Match, "Tactics" => Fb.Tactics, "Squad" => Fb.Squad, _ => null };
    }
    internal static Fb? TabAt(int index) => index >= 0 && index < Sets.Length ? TabOf("FeedbackCard" + Sets[index]) : null;

    // The board's grade: 0 none, 1 F to 12 A+ (GradesDataCollection)
    internal static int Board(double n) => double.IsNaN(n) || n < 0 || n > 12 ? 0 : (int)Math.Round(n);
    // The supporters' runs the other way, in ten steps (PerformanceFeedbackSupportersDataCollection: 0 the best, 9 undecided)
    private static readonly int[] FansTo = { 12, 9, 8, 7, 5, 4, 3, 2, 1, 0 };
    internal static int Fans(double n) => double.IsNaN(n) || n < 0 || n > 9 ? 0 : FansTo[(int)Math.Round(n)];

    // The face FM shows for it, 1 to 5, 0 none
    internal static int Smile(int grade) => grade switch { 12 => 5, >= 7 => 4, >= 4 => 3, 3 => 2, > 0 => 1, _ => 0 };
    internal static string Feeling(int grade) => grade switch { 12 => "Delighted", 9 or 10 or 11 => "Very pleased", 7 or 8 => "Pleased", 5 or 6 => "Content", 4 => "Unsure", 3 => "Unhappy", > 0 => "Angry", _ => "No data yet" };
    // "Pleased with the manager." reads "Pleased"
    internal static string Word(Verdict v)
    {
        string s = v.Text.Trim().TrimEnd('.');
        foreach (string w in new[] { " with ", " by ", " about ", " at " }) { int at = s.IndexOf(w, StringComparison.OrdinalIgnoreCase); if (at > 0) s = s.Substring(0, at); }
        return s != "" && s.Length <= 14 ? s : Feeling(v.Grade);
    }
    // In the colours Nathan has chosen for percentages: F and E the lowest, B's the first of the good ones, A and A+ the highest
    private static readonly int[] StepOf = { 0, 0, 0, 1, 2, 3, 3, 5, 5, 5, 6, 7, 7 };
    internal static uint Ink(int grade) => grade is > 0 and < 13 ? Scale.Percentiles.At(StepOf[grade]) : Olr.Dim;

    // What a tab is drawn from before FM has said anything
    internal static FeedbackFacts Unsaid(Fb t)
    {
        var f = new FeedbackFacts { Tab = t };
        if (t == Fb.Overall) foreach (string a in new[] { "Club Vision", "Match", "Recruitment", "Tactics", "Squad" }) f.Areas.Add((a, new(), new()));
        if (t == Fb.Tactics) foreach (string a in AreaNames) f.Tactics.Add(new AreaSaid { Name = a });
        return f;
    }

    // The matches as they are listed: those to come, the nearest last, then those played, the latest first
    internal static void Arrange(FeedbackFacts f)
    {
        var l = f.Matches.OrderBy(m => m.Next ? 0 : 1).ThenByDescending(m => m.Order).ToList();
        f.Matches.Clear(); f.Matches.AddRange(l);
    }

    // For the log: how much of a tab came in
    internal static string Counts(FeedbackFacts f) => f.Tab switch
    {
        Fb.Overall => $"areas {f.Areas.Count(a => a.Board.Known)} and {f.Areas.Count(a => a.Fans.Known)} of {f.Areas.Count}, remarks {f.BoardGood.All.Count}+{f.BoardBad.All.Count} and {f.FansGood.All.Count}+{f.FansBad.All.Count}",
        Fb.Recruitment => $"deals {f.In.Count} in, {f.Out.Count} out, graded {f.In.Concat(f.Out).Count(d => d.Board.Grade > 0)} and {f.In.Concat(f.Out).Count(d => d.Fans.Grade > 0)}, without a fee {f.In.Concat(f.Out).Count(d => double.IsNaN(d.Fee))}",
        Fb.Match => $"matches {f.Matches.Count}, {f.Matches.Count(m => m.Next)} to come, graded {f.Matches.Count(m => m.Board.Grade > 0)} and {f.Matches.Count(m => m.Fans.Grade > 0)} ({string.Join(" ", f.Matches.Where(m => !m.Next).Take(8).Select(m => m.Board.Grade + "/" + m.Fans.Grade))})",
        Fb.Tactics => $"remarks {string.Join("/", f.Tactics.Select(a => a.Said.In ? a.Said.All.Count.ToString(Sheet.Inv) : "-"))}, posts {f.Posts.Count}, figures {string.Join(", ", f.Figures.Select(g => g.What))}, shapes {f.Shapes[1].Count} and {f.Shapes[0].Count}",
        _ => $"players {f.Men.Count}, graded {f.Men.Count(m => m.Fans.Grade > 0)}, with a form {f.Men.Count(m => m.Last.Count > 0)}; backing {f.Backing.Step} \"{f.Backing.Level}\", mood {f.Air.Step} \"{f.Air.Level}\"",
    };

    // The deals shown, for each of the four choices
    internal static bool Of(DealSaid d, int kind) => kind switch { 1 => !d.Loan && d.Fee > 0, 2 => !d.Loan && d.Fee == 0, 3 => d.Loan, _ => true };
    internal static string Fee(DealSaid d, double rate, string sym) => d.Loan ? "On loan" : double.IsNaN(d.Fee) ? "Not known" : d.Fee == TransferPlan.Nominal ? "Nominal" : d.Fee < 0 ? "Undisclosed" : d.Fee == 0 ? "Free" : OfferFigures.Exact(d.Fee * rate, sym);

    // What FM's bare numbers are in the money it shows, from a player whose wage it gives both ways
    internal static (double Rate, string Sym) Money(IEnumerable<DealSaid> all)
    {
        foreach (var d in all)
        {
            var (sym, shown, _) = ContractPlan.ParseMoney(d.WageText);
            if (sym == null || double.IsNaN(shown)) continue;
            return (d.WageNow > 0 ? ManagerPlan.Rate(d.WageNow, shown) : 1, sym);
        }
        return (1, "");
    }

    // The best and the worst received by one side: the first of each in FM's order. Null where all are level or nothing is graded.
    internal static (DealSaid Best, DealSaid Worst) Ends(IEnumerable<DealSaid> all, Func<DealSaid, int> of)
    {
        var l = all.Where(d => d.P.Is && of(d) > 0).ToList();
        if (l.Count == 0) return (null, null);
        var best = l.OrderByDescending(of).First(); var worst = l.OrderBy(of).First();
        return (best, of(worst) < of(best) ? worst : null);
    }

    // Which of the four rows of the graph a grade is in: A, B, C, D or worse; -1 none
    internal static int Row(int grade) => grade >= 10 ? 0 : grade >= 7 ? 1 : grade >= 4 ? 2 : grade > 0 ? 3 : -1;

    // The match shown: the one chosen, else the last one played, else the next
    internal static MatchSaid Shown(IReadOnlyList<MatchSaid> all, string chosen) =>
        all.FirstOrDefault(m => chosen != "" && m.Key == chosen) ?? all.FirstOrDefault(m => !m.Next) ?? all.LastOrDefault();

    // Where each of the team's own figures (TeamFiguresRule's lines) stands on Tactics: the area and its place there
    private static readonly Dictionary<string, (int Area, int Order)> Stands = new()
    {
        ["Pass completion"] = (1, 0), ["Crosses completed"] = (1, 1), ["Dribbles per game"] = (2, 1),
        ["Shots per game"] = (3, 0), ["Shots on target"] = (3, 1), ["xG per game, no penalties"] = (3, 2), ["Goals per game"] = (3, 3),
        ["Their passes per defensive action"] = (4, 0), ["Possession won per game"] = (4, 1), ["Tackles won"] = (4, 2), ["xG against per game"] = (4, 3), ["Conceded per game"] = (4, 4),
    };

    // Those, and the league table's: of a figure both have, FM's own with the table's place
    internal static List<TeamFigure> Together(IEnumerable<TeamFigure> table, IEnumerable<(TeamFiguresRule.Line Line, Spoke Of)> own)
    {
        var o = table.ToList();
        foreach (var (line, of) in own)
        {
            if (!Stands.TryGetValue(line.Name, out var at)) continue;
            var t = o.FirstOrDefault(g => g.What == line.Name);
            if (t != null) o.Remove(t);
            var (end, mid) = TeamFiguresRule.Bar(of);
            o.Add(new TeamFigure { Area = at.Area, Order = at.Order, What = line.Name, Value = TeamFiguresRule.Say(line, of.Value), MeanText = double.IsNaN(of.Mean) ? "" : TeamFiguresRule.Say(line, of.Mean), MedianText = double.IsNaN(of.Median) ? "" : TeamFiguresRule.Say(line, of.Median),
                At = end, Mid = mid, Place = of.League ? of.Rank : t?.Place ?? 0, Of = of.League ? of.Of : t?.Of ?? 0, League = of.League });
        }
        return o;
    }

    // A side's place among all: 1 and how many are strictly better
    internal static int Place(IEnumerable<double> all, double ours, bool low) => 1 + all.Count(v => !double.IsNaN(v) && (low ? v < ours - 1e-6 : v > ours + 1e-6));

    // The league table's own figures, a game
    internal static List<TeamFigure> FromTable(IReadOnlyList<(double Played, double Points, double For, double Against)> all, int ours)
    {
        var o = new List<TeamFigure>();
        if (ours < 0 || ours >= all.Count || !(all[ours].Played > 0)) return o;
        void One(int area, int order, string what, Func<(double Played, double Points, double For, double Against), double> of, bool low)
        {
            double v = of(all[ours]) / all[ours].Played;
            if (double.IsNaN(v)) return;
            var per = all.Where(t => t.Played > 0).Select(t => of(t) / t.Played).Where(x => !double.IsNaN(x)).ToList();
            var g = new TeamFigure { League = true, Area = area, Order = order, What = what, Value = v.ToString("0.0", Sheet.Inv), Place = per.Count > 1 ? Place(per, v, low) : 0, Of = per.Count };
            if (per.Count > 1 && per.Max() - per.Min() > 1e-6)
            {
                float At(double z) { double t = (z - per.Min()) / (per.Max() - per.Min()); return (float)(low ? 1 - t : t); }
                g.At = Math.Max(0.02f, At(v)); var all = Guards.Middle(per).Value; g.Mid = At(all.Mid); g.MedianText = all.Mid.ToString("0.0", Sheet.Inv); g.MeanText = all.Mean.ToString("0.0", Sheet.Inv);
            }
            o.Add(g);
        }
        One(0, 0, "Points a game", t => t.Points, false);
        One(2, 0, "Goals in your games", t => t.For + t.Against, false);
        One(3, 3, "Goals per game", t => t.For, false);
        One(4, 4, "Conceded per game", t => t.Against, true);
        return o;
    }

    internal static string Initials(string name)
    {
        var p = (name ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(w => char.IsLetter(w[0])).ToList();
        return p.Count == 0 ? "" : p.Count == 1 ? p[0].Substring(0, 1).ToUpperInvariant() : (p[0].Substring(0, 1) + p[^1].Substring(0, 1)).ToUpperInvariant();
    }
}
