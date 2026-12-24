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
    // Short: beside its slice of the pizza. Share: a percentage. Less: less of it is better, also where FM doesn't say so
    internal sealed record Line(string Name, string Short, string Moves, bool Share, Func<string, bool> Is, bool Less = false, bool Count = false);

    private static bool Any(string s, params string[] w) => w.Any(s.Contains);

    internal static readonly Line[] With =
    {
        new("Pass completion", "Pass %", "Passing Directness, Pass Reception", true, s => Any(s, "pas %", "pass completion", "pass %")),
        new("Crosses completed", "Crosses", "Crossing Style", true, s => Any(s, "cross completion", "crosses completed", "cr c %")),
        new("Dribbles per game", "Dribbles", "Dribbling", false, s => Any(s, "dribble", "drb")),
        new("Fouls won per game", "Fouls won", "Dribbling, Play for Set Pieces", false, s => Any(s, "fa/gm", "|fouls against", "|fouls won")),
        new("Shots per game", "Shots", "Tempo, Patience", false, s => Any(s, "sh/gm", "shots per game", "shots/")),
        new("Shots on target", "On target", "Shots from Distance", true, s => Any(s, "shot %", "shots on target", "sh tar %")),
        new("xG per game, no penalties", "xG", "Everything in the Final Third", false, s => Any(s, "np-xg", "npxg", "non penalty expected", "non-penalty expected")),
        new("Goals per game", "Goals", "", false, s => Any(s, "gl/gm", "gls/", "|goals per game", "|goals scored")),
    };

    internal static readonly Line[] Without =
    {
        new("Their passes per defensive action", "Press", "Line of Engagement, Trigger Press", false, s => Any(s, "ppda", "passes per defensive"), true),
        new("Possession won per game", "Poss. won", "Defensive Transition, Pressing Trap", false, s => Any(s, "psn w", "poss w", "possession won")),
        new("Passes conceded in your defensive third", "Passes in", "Defensive Line", false, s => Any(s, "f 3rd pas ag", "final third passes against", "final third passes allowed", "final third passes conceded"), true),
        new("Tackles won", "Tackles", "Tackling", true, s => Any(s, "tck %", "tackles won ratio", "tackles won (%)")),
        new("Fouls per game", "Fouls", "Tackling, Trigger Press", false, s => Any(s, "fls/", "|fouls per", "|fouls made", "|fouls committed"), true),
        new("xG against per game", "xGA", "Everything above", false, s => Any(s, "xga", "expected goals against", "expected goals conceded", "xg conceded"), true),
        new("Conceded per game", "Conceded", "", false, s => Any(s, "conc/", "|conceded", "|goals conceded") && !Any(s, "xg", "expected"), true),
        new("Clean sheets", "Clean sheets", "", false, s => Any(s, "cln sh", "|clean sheets"), Count: true),
    };

    // FM has some figures both as a count and as a share of the attempts; only its share gets a percent sign
    private static bool Ratio(string name) => Any(name, "%", "ratio", "percentage");

    // What the panel says. Waiting: FM has not answered yet, which is not the same as having no figures
    internal enum Body { Figures, None, Waiting }
    internal const int Tries = 3;
    internal const float Apart = 20f;
    internal static Body Now(bool any, bool answered) => any ? Body.Figures : answered ? Body.None : Body.Waiting;

    // Is it asked again? asked: how often it was already asked again; since: seconds since the last time
    internal static bool Again(Body now, int asked, float since) => now == Body.Waiting && asked < Tries && since >= Apart;

    // The lines FM has a figure for, in our order; the first of the same figure counts (FM's list for the side before its general one)
    internal static List<(Line Line, Spoke Of)> Pick(bool ball, IEnumerable<(string Short, Spoke Of)> all)
    {
        var them = all.Where(a => a.Of != null && !double.IsNaN(a.Of.Value)).Select(a => ($"{a.Short}|{a.Of.Whole}".ToLowerInvariant(), a.Of)).ToList();
        var o = new List<(Line, Spoke)>();
        foreach (var l in ball ? With : Without)
            foreach (var (name, spoke) in them)
                if (l.Is(name) && (!l.Share || Ratio(name))) { spoke.Less |= l.Less; o.Add((l, spoke)); break; }
        return o;
    }

    internal static string Say(Line l, double v)
    {
        if (double.IsNaN(v)) return "-";
        if (l.Share) return (v <= 1.0 ? v * 100 : v).ToString("0.0", CultureInfo.InvariantCulture) + "%";
        if (l.Count && Math.Abs(v - Math.Round(v)) < 1e-6) return v.ToString("0", CultureInfo.InvariantCulture);
        return ReportPlan.Figure(v);
    }

    // How much of its slice of the pizza a figure fills, 0 to 100: half is the league's average for every figure, so that one ring says
    // it for all of them, the rim the best end of FM's scale and the middle its worst. Null: FM gave no scale
    internal static int? Slice(Spoke s)
    {
        var (at, mean) = Bar(s);
        if (float.IsNaN(at)) return null;
        float t = float.IsNaN(mean) || mean <= 0.001f || mean >= 0.999f ? at : at <= mean ? 0.5f * at / mean : 0.5f + 0.5f * (at - mean) / (1f - mean);
        return (int)Math.Round(Math.Clamp(t, 0f, 1f) * 100f);
    }

    // Where a figure ends on FM's scale, and where the league's average stands on it; NaN: FM gave no scale
    internal static (float At, float Mean) Bar(Spoke s)
    {
        if (double.IsNaN(s.Low) || double.IsNaN(s.High) || Math.Abs(s.High - s.Low) < 1e-6) return (float.NaN, float.NaN);
        return (Math.Max(0.02f, ReportPlan.Along(s.Value, s)), double.IsNaN(s.Mean) ? float.NaN : ReportPlan.Along(s.Mean, s));
    }
}
