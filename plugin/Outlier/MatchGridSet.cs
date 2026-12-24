using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// The team's instructions as the match pages show them (MatchGridShape.cs beside FM's pitch, MatchGridSide.cs during a highlight): every one of both sides of
// the game with what is set, in a field that opens its choices. What is set and what can be chosen is FM's (matchset.py puts FM's own lists on the
// screen, out of sight; MatchSet.cs reads and presses them). Only the names of the five steps are ours to write: FM's lists have marks for them, no words.
internal sealed class SetLine
{
    public int At = -1, Was = -1; public bool Can; public string Value = "", Old = ""; public string[] Words = Array.Empty<string>();      // At: which choice is set; Was, Old: the one the match is still played with, -1 where that is the same
    public bool New => Was >= 0 && Was != At;
}

internal static class SetRule
{
    internal readonly record struct Ins(string Name, string Group, bool In, string[] Steps);
    private static readonly string[] Pass = { "Much Shorter", "Shorter", "Standard", "More Direct", "Much More Direct" }, Speed = { "Much Lower", "Lower", "Standard", "Higher", "Much Higher" }, Wide = { "Much Narrower", "Narrower", "Standard", "Wider", "Much Wider" }, Often = { "Much Less Often", "Less Often", "Standard", "More Often", "Much More Often" };
    // in the order they stand, which is the order of matchset.py's lists
    internal static readonly Ins[] All = {
        new("Passing Directness", "Overview", true, Pass), new("Tempo", "Overview", true, Speed), new("Attacking Width", "Overview", true, Wide), new("Attacking Transition", "Overview", true, null), new("Creative Freedom", "Overview", true, null), new("Time Wasting", "Overview", true, null), new("Play for Set Pieces", "Overview", true, null),
        new("Build-Up Strategy", "Buildup", true, null), new("Goal Kicks", "Buildup", true, null), new("GK Distribution", "Buildup", true, null), new("GK Speed", "Buildup", true, null),
        new("Progress Through", "Progression", true, null), new("Overlaps", "Progression", true, null), new("Underlaps", "Progression", true, null), new("Pass Reception", "Progression", true, null),
        new("Patience", "Final Third", true, null), new("Shots from Distance", "Final Third", true, null), new("Crossing Style", "Final Third", true, null), new("Dribbling", "Final Third", true, null),
        new("Line of Engagement", "Where You Defend", false, null), new("Defensive Line", "Where You Defend", false, Speed), new("Line Behaviour", "Where You Defend", false, null),
        new("Trigger Press", "Pressing", false, Often), new("Pressing Trap", "Pressing", false, null), new("Defensive Transition", "Pressing", false, null),
        new("Tackling", "Defending", false, null), new("Cross Engagement", "Defending", false, null), new("Short GK Distribution", "Defending", false, null) };

    // the choices as the list under the field has them; the one that is set always in FM's own words
    internal static List<string> Choices(int i, SetLine l)
    {
        var a = All[i]; int n = l.Words.Length; var w = new List<string>(); for (int k = 0; k < n; k++) w.Add(l.Words[k] != "" ? l.Words[k] : k == l.At && l.Value != "" ? l.Value : a.Steps is { } s && s.Length == n ? s[k] : $"Step {k + 1} of {n}"); return w;
    }
    internal static string Said(int i, SetLine l) => l.Value != "" ? l.Value : l.At >= 0 && l.At < l.Words.Length ? Choices(i, l)[l.At] : "";
    // "Standard" and "Balanced" are written quietly: what stands out is what was chosen
    internal static bool Plain(string s) => s is "Standard" or "Balanced" or "Normal" or "";

    // What an instruction does to how far forward the side plays: 2 and 1 towards the other goal, -1 and -2 towards its own, 0 neither (a matter of style, as whom the goalkeeper
    // plays to). Nathan 24 Dec 2026 21:04: "Why are some team instructions green and others grey? If coloured, they should indicate offensive of defensive intent."
    internal static int Intent(int i, string said)
    {
        if (Plain(said)) return 0; bool H(params string[] w) => w.Any(x => said.Contains(x, StringComparison.OrdinalIgnoreCase)); int much = H("Much") ? 2 : 1;
        switch (All[i].Name)
        {
            case "Tempo": case "Attacking Width": case "Defensive Line": return H("Higher", "Wider") ? much : H("Lower", "Narrower") ? -much : 0;
            case "Trigger Press": return H("Less") ? -much : H("More") ? much : 0;
            case "Attacking Transition": case "Defensive Transition": return H("Counter") ? 1 : H("Hold", "Regroup") ? -1 : 0;
            case "Creative Freedom": return H("Expressive") ? 1 : H("Disciplined") ? -1 : 0;
            case "Time Wasting": return H("Less", "Never") ? 1 : H("More", "Often", "Always") ? -1 : 0;
            case "GK Speed": return H("Quick") ? 1 : H("Slow") ? -1 : 0;
            case "Overlaps": case "Underlaps": return 1;
            case "Pass Reception": return H("Space") ? 1 : 0;
            case "Patience": return H("Early") ? 1 : 0;
            case "Shots from Distance": case "Dribbling": return H("Encourage", "More") ? 1 : H("Discourage", "Less") ? -1 : 0;
            case "Line of Engagement": return H("High") ? 1 : H("Low") ? -1 : 0;
            case "Line Behaviour": return H("Step Up") ? 1 : H("Drop Off") ? -1 : 0;
            case "Tackling": return H("Stuck In", "Hard") ? 1 : H("Feet", "Ease") ? -1 : 0;
            case "Cross Engagement": return H("Stop") ? 1 : H("Invite") ? -1 : 0;
            case "Short GK Distribution": return H("Prevent", "Yes") ? 1 : 0;
            default: return 0;
        }
    }

    // Whether what FM's list shows is what the match is played with: nothing waits, and it hasn't moved for a while (FM says a moment later that a change waits). waits
    // null: FM hasn't said yet. first: nothing is known yet, so there was nothing it could have moved from
    internal static bool InForce(bool? waits, bool first, float still) => waits == false && (first || still > 4);

    // What waits to be confirmed, in words: "Tempo to Much Higher"
    internal static List<string> Waits(IReadOnlyList<SetLine> l) { var o = new List<string>(); for (int i = 0; i < l.Count && i < All.Length; i++) if (l[i].New) o.Add($"{All[i].Name} to {Said(i, l[i])}"); return o; }
}
