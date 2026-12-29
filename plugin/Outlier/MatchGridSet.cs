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
    // plays to). The owner 24 Dec 2026 21:04: "Why are some team instructions green and others grey? If coloured, they should indicate offensive of defensive intent."
    internal static int Intent(int i, string said)
    {
        // Only what really sends the team forward or holds it back (owner 25 Dec 2026, 96: "Less =/= defensive. Ie narrow"). How it plays the ball, its width, tempo, freedom,
        // dribbling, shooting, tackling or crosses, more or less of it, is a style and stays without a colour
        if (Plain(said)) return 0; bool H(params string[] w) => w.Any(x => said.Contains(x, StringComparison.OrdinalIgnoreCase)); int much = H("Much") ? 2 : 1;
        switch (All[i].Name)
        {
            case "Defensive Line": return H("Higher") ? much : H("Lower") ? -much : 0;
            case "Line of Engagement": return H("High") ? 1 : H("Low") ? -1 : 0;
            case "Line Behaviour": return H("Step Up") ? 1 : H("Drop Off") ? -1 : 0;
            case "Trigger Press": return H("More") ? much : 0;                    // less of it: they wait, where they stand is said by the lines
            case "Attacking Transition": return H("Counter") ? 1 : 0;             // holding the shape keeps the ball
            case "Defensive Transition": return H("Counter") ? 1 : H("Regroup") ? -1 : 0;
            case "Overlaps": case "Underlaps": return 1;                          // the full-backs go forward
            case "Short GK Distribution": return H("Prevent", "Yes") ? 1 : 0;     // a press up to their goal
            case "Time Wasting": return !H("Less") && H("More", "Often", "Always") ? -1 : 0;    // a result is held
            default: return 0;
        }
    }

    // What an instruction does to the Intensity of the tactic: 2 and 1 raise it, -1 and -2 lower it (owner 29 Dec 2026: "Impact on intensity needs to be clearer - like it is for
    // Trigger Press: More Often and Defensive Transition: Counter-Press"; "Build both as drawn"). FM gives only the total. The hover of its Intensity names what drives it: how
    // aggressive the press is, the tempo, the tackling style and the mentality. So these four and no others; that winning the ball back at once is pressing is our reading
    internal static int Load(string name, string said)
    {
        bool H(string w) => (said ?? "").Contains(w, StringComparison.OrdinalIgnoreCase); int much = H("Much") ? 2 : 1;
        return name switch
        {
            "Tempo" => H("Higher") ? much : H("Lower") ? -much : 0,
            "Trigger Press" => H("More") ? much : H("Less") ? -much : 0,
            "Defensive Transition" => H("Counter") ? 1 : H("Regroup") ? -1 : 0,
            "Tackling" => H("Stuck In") || H("Harder") ? 1 : H("Feet") || H("Ease") ? -1 : 0,
            _ => 0
        };
    }
    internal static int Load(int i, string said) => Load(All[i].Name, said);
    internal static int[] Loads(int i, SetLine l) => Choices(i, l).Select(w => Load(i, w)).ToArray();
    // How many send the team forward and how many hold it back, by name: in words under Active instructions, since a colour means intensity
    internal static (List<string> Up, List<string> Down) Leaning(IReadOnlyList<SetLine> l)
    {
        var up = new List<string>(); var down = new List<string>(); if (l.Count == All.Length) for (int i = 0; i < l.Count; i++) { int way = Intent(i, Said(i, l[i])); if (way != 0) (way > 0 ? up : down).Add($"{All[i].Name}: {Said(i, l[i])}"); } return (up, down);
    }

    // Whether what FM's list shows is what the match is played with: nothing waits, and it hasn't moved for a while (FM says a moment later that a change waits). waits
    // null: FM hasn't said yet. first: nothing is known yet, so there was nothing it could have moved from
    internal static bool InForce(bool? waits, bool first, float still) => waits == false && (first || still > 4);

    // What waits to be confirmed, in words: "Tempo to Much Higher"
    internal static List<string> Waits(IReadOnlyList<SetLine> l) { var o = new List<string>(); for (int i = 0; i < l.Count && i < All.Length; i++) if (l[i].New) o.Add($"{All[i].Name} to {Said(i, l[i])}"); return o; }
}
