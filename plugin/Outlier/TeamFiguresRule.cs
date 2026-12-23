using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Outlier;

// "How It Is Working" beside the team instructions (TeamFigures.cs): which of FM's figures of the team are shown for a side of the
// game, in which order, what they are called and which instructions move them. No Unity here: it is tested.
internal static class TeamFiguresRule
{
    // Is: finds the figure by FM's short name and its whole one, in small letters, as "short|whole"
    // Share: a percentage. Less: less of it is better, also where FM doesn't say so
    internal sealed record Line(string Name, string Moves, bool Share, Func<string, bool> Is, bool Less = false);

    private static bool Any(string s, params string[] w) => w.Any(s.Contains);

    internal static readonly Line[] With =
    {
        new("Pass completion", "Passing Directness, Pass Reception", true, s => Any(s, "pas %", "pass completion", "pass %")),
        new("Crosses completed", "Crossing Style", true, s => s.Contains("cross")),
        new("Dribbles per game", "Dribbling", false, s => Any(s, "dribble", "drb")),
        new("Shots per game", "Tempo, Patience", false, s => Any(s, "sh/gm", "shots per game", "shots/")),
        new("Shots on target", "Shots from Distance", true, s => Any(s, "shot %", "on target", "sh tar %")),
        new("xG per game, no penalties", "Everything in the Final Third", false, s => Any(s, "np-xg", "npxg", "non penalty expected", "non-penalty expected")),
        new("Goals per game", "", false, s => Any(s, "gl/gm", "gls/", "|goals per game", "|goals scored")),
    };

    internal static readonly Line[] Without =
    {
        new("Their passes per defensive action", "Line of Engagement, Trigger Press", false, s => Any(s, "ppda", "passes per defensive"), true),
        new("Possession won per game", "Defensive Transition, Pressing Trap", false, s => Any(s, "psn w", "poss w", "possession won")),
        new("Passes let into your third", "Defensive Line", false, s => Any(s, "f 3rd pas ag", "final third passes against", "final third passes allowed", "final third passes conceded"), true),
        new("Tackles won", "Tackling", true, s => Any(s, "tck %", "tackles won ratio", "tackles won (%)")),
        new("Fouls per game", "Tackling, Trigger Press", false, s => Any(s, "fls/", "|fouls per", "|fouls made", "|fouls committed"), true),
        new("xG against per game", "Everything above", false, s => Any(s, "xga", "expected goals against", "expected goals conceded", "xg conceded"), true),
        new("Conceded per game", "", false, s => Any(s, "conc/", "|conceded", "|goals conceded") && !Any(s, "xg", "expected"), true),
    };

    // The lines FM has a figure for, in our order; the first of the same figure counts (FM's list for the side before its general one)
    internal static List<(Line Line, Spoke Of)> Pick(bool ball, IEnumerable<(string Short, Spoke Of)> all)
    {
        var them = all.Where(a => a.Of != null && !double.IsNaN(a.Of.Value)).Select(a => ($"{a.Short}|{a.Of.Whole}".ToLowerInvariant(), a.Of)).ToList();
        var o = new List<(Line, Spoke)>();
        foreach (var l in ball ? With : Without)
            foreach (var (name, spoke) in them)
                if (l.Is(name)) { spoke.Less |= l.Less; o.Add((l, spoke)); break; }
        return o;
    }

    internal static string Say(Line l, double v)
    {
        if (double.IsNaN(v)) return "-";
        if (l.Share) return (v <= 1.0 ? v * 100 : v).ToString("0.0", CultureInfo.InvariantCulture) + "%";
        return ReportPlan.Figure(v);
    }

    // Where a figure ends on its bar, and where the league's average stands; NaN: FM gave no scale
    internal static (float At, float Mean) Bar(Spoke s)
    {
        if (double.IsNaN(s.Low) || double.IsNaN(s.High) || Math.Abs(s.High - s.Low) < 1e-6) return (float.NaN, float.NaN);
        return (Math.Max(0.02f, ReportPlan.Along(s.Value, s)), double.IsNaN(s.Mean) ? float.NaN : ReportPlan.Along(s.Mean, s));
    }
}
