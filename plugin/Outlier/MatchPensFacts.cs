using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// Penalties during a match (Nathan 23 Dec 2026 23:09 "Build all as drawn": Fm Skin/screens/matchday-overhaul/v2, drawing 5). What the page says:
// MatchPensPlan puts it in its places, MatchPens asks FM and presses. No Unity or FM types here (tests: MatchPensTests.cs; pictures:
// tools/club-preview/MatchPenalties.cs).

// How one of yours is from the spot: out of 20, and what he did with those he took this season
internal sealed class PenSkill
{
    public double Taking = double.NaN, Calm = double.NaN, Scored = double.NaN, Taken = double.NaN;
    // what is said of him now; what isn't, stays
    public void Take(PenSkill s) { if (!double.IsNaN(s.Taking)) Taking = s.Taking; if (!double.IsNaN(s.Calm)) Calm = s.Calm; if (!double.IsNaN(s.Scored)) Scored = s.Scored; if (!double.IsNaN(s.Taken)) Taken = s.Taken; }
    // what isn't known yet, as it was
    public void Fill(PenSkill was) { if (double.IsNaN(Taking)) Taking = was.Taking; if (double.IsNaN(Calm)) Calm = was.Calm; if (double.IsNaN(Scored)) Scored = was.Scored; if (double.IsNaN(Taken)) Taken = was.Taken; }
    public string Season => !(Taken > 0) || double.IsNaN(Scored) ? "" : $"{Scored:0} of {Taken:0}";
}

internal sealed class PenMan { public NowMan M = new(); public int Slot = -1; public bool On, Gone; public PenSkill At = new(); public int No => M.No; }

// One of FM's list of takers. It is the team's list, not the match's: he may not be here today (Man null)
internal sealed class PenTaker { public Named P = new(); public string Shirt = ""; public int No = -1, Rec = -1; public PenSkill At = new(); public PenMan Man; public string Says => Man?.M.Says is { Length: > 0 } s ? s : Shirt != "" ? Shirt : OfferFigures.Surname(P.Name); }

internal sealed class PenFacts
{
    public StageFacts Stage;                                                 // the match with what was known before it: colours, form, place
    public StageFacts Of() => Stage ??= new StageFacts { Now = Match ?? new NowFacts() };
    public readonly List<PenMan> Men = new(); public readonly List<PenTaker> Takers = new(); public NowFacts Match; public bool Home = true, Known, Listed;      // Listed: FM has said who its takers are, be it nobody
    public readonly bool?[] Rules = new bool?[3]; public bool Quick;           // Quick: FM offers to pick for you
    public PenMan Of(int no) => Men.FirstOrDefault(m => m.No == no);
}

internal static class PenRule
{
    internal static readonly string[] Rules = { "A player on two goals may take it, for a third", "Change after a penalty taken in this match", "Change after a penalty missed in this match" };
    internal static readonly string[] RulePaths = { "PenaltyAllowTwoGoalsScorers", "PenaltyChangeAlreadyTaken", "PenaltyChangeIfMissed" };

    // Best first: taking penalties and composure together, the first of the two deciding between equals, then who is on the pitch. Who can't come on again isn't among them
    internal static List<PenMan> Could(PenFacts f) => f.Men.Where(m => !m.Gone).OrderByDescending(m => N(m.At.Taking) + N(m.At.Calm)).ThenByDescending(m => N(m.At.Taking)).ThenBy(m => m.On ? 0 : 1).ThenBy(m => m.No).ToList();
    private static double N(double v) => double.IsNaN(v) ? 0 : v;

    // Which of the takers would take one now: the first of them on the pitch; -1: none of them is
    internal static int Now(PenFacts f) => f.Takers.FindIndex(t => t.Man is { On: true });
    internal static int Place(PenFacts f, PenMan m) => f.Takers.FindIndex(t => t.Man == m);

    // What stands under a taker's name
    internal static string Where(PenTaker t) => t.Man is not { } m ? "Not in today's squad" : m.M.Red ? "Sent off" : m.Gone ? "Gone off" : m.On ? NowRule.Place(m.M.Pos) : "On the bench";
    internal static string Seat(PenMan m) => m.On ? NowRule.Place(m.M.Pos) : m.Slot > 10 ? $"S{m.Slot - 10}" : "Sub";

    // Takers put to the squad's men: the number on his back and that it is he, by FM's number of the player or by name; by either alone where FM gives no shirt number
    internal static void Match(PenFacts f)
    {
        foreach (var t in f.Takers)
        {
            bool He(PenMan m) => t.Rec >= 0 && m.M.Rec == t.Rec || t.P.Name != "" && t.P.Name == m.M.P.Name;
            t.Man = f.Men.Find(m => t.No > 0 ? m.No == t.No && He(m) : He(m));
        }
    }

    // The one in goal on the other side, and what he has done today
    private static readonly int OnTarget = Array.FindIndex(NowRule.Stats, s => s.Path == "ShotsOnTarget");
    internal static NowMan Keeper(PenFacts f) => f.Match?.Of(!f.Home).Men.Find(m => Spots.Line(m.Pos).Row == 0);
    internal static string Today(PenFacts f, NowMan k)
    {
        var we = f.Match.Of(f.Home); double on = we.S[OnTarget], saves = k.V[NowRule.Saves]; if (double.IsNaN(on)) on = we.Men.Concat(we.Rest).Select(m => m.V[NowRule.OnGoal]).Where(v => v > 0).Sum();
        string rated = k.Rating > 0 ? $"Rated {k.Rating.ToString("0.0", Sheet.Inv)} today" : "", shots = double.IsNaN(saves) ? "" : on < 1 && saves < 1 ? "no shot on target to save yet" : saves <= on ? $"{saves:0} of {on:0} shots on target saved" : $"{saves:0} {(saves == 1 ? "save" : "saves")}";
        if (rated == "" || shots == "") return rated + (shots == "" ? rated == "" ? "" : "." : char.ToUpperInvariant(shots[0]) + shots[1..] + ".");
        return $"{rated}, {shots}.";
    }
}
