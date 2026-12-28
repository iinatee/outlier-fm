using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// What the pop-up for picking a player shows and does (PickPlayer.cs), without FM or Unity.
// The owner 25 Dec 2026 16:21: "The graph should be data analysis relevant to the position/role being chosen for". So the role picks the eight
// figures of the pizza and the shares of the data score (ScoreRule); whom the player is ranked among comes from the position.
internal static class PickRule
{
    // ---- the figures of a role. Clockwise from the top, what matters most first
    private static readonly Dictionary<string, string[]> Eight = new()
    {
        ["GK"] = K("xGP Sv% CS Con Held% Pas% Prog Clr"),
        ["CB"] = K("Tck Int PossW Clr Blk Hdr Hdr% Pas%"), ["BPD"] = K("Prog Pas Pas% Int Tck PossW Hdr% Clr"), ["STP"] = K("Tck KTck Int PossW Clr Blk Hdr Hdr%"),
        ["FB"] = K("Tck Int PossW Press Prog Cr KP Pas%"), ["WB"] = K("Cr xA KP Drb Prog Press Tck PossW"),
        ["DM"] = K("Int Tck PossW Press Prog Pas Pas% Blk"), ["DLP"] = K("Prog Pas Pas% KP xA CC Int PossW"), ["BWM"] = K("Tck KTck Tck% Int PossW Press Blk Pas%"),
        ["CM"] = K("Prog Pas Pas% KP xA Press PossW Tck"), ["B2B"] = K("npxG Sh KP Drb Prog PossW Tck Press"),
        ["W"] = K("Drb Cr xA KP CC npxG Sh Press"), ["IF"] = K("npxG Sh G Drb KP xA CC Press"),
        ["AM"] = K("xA KP CC Prog Drb Press npxG Sh"), ["AP"] = K("xA KP CC Prog Pas Pas% Drb Ast"), ["SS"] = K("npxG Sh G Drb Press Prog KP xA"),
        ["ST"] = K("npxG Sh G SoT Drb KP xA Hdr"), ["TF"] = K("npxG Sh G Hdr Hdr% FW KP xA"), ["POA"] = K("npxG Sh G SoT Drb Hdr KP xA"), ["PF"] = K("npxG Sh G Press PrsA PossW Spr xA"),
    };
    private static string[] K(string s) => s.Split(' ');
    internal static IEnumerable<string> Sets => Eight.Keys;

    internal static int[] Measures(string set) => (Eight.TryGetValue(set ?? "", out var k) ? k : Eight["CM"]).Select(ScoreRule.At).ToArray();

    // FM's roles in possession (their bits: RoleNames) by the set of figures that says most about them. One that isn't here is judged as its position
    private static readonly Dictionary<int, string> Roles = new()
    {
        [0] = "GK", [12] = "GK", [53] = "GK", [1] = "CB", [14] = "BPD", [24] = "BPD", [29] = "STP", [51] = "CB", [54] = "FB", [2] = "FB", [36] = "FB", [52] = "BPD",
        [3] = "WB", [38] = "WB", [44] = "DM", [55] = "DLP", [4] = "DM", [15] = "DLP", [16] = "B2B", [46] = "B2B", [35] = "DM", [28] = "BWM", [33] = "DM", [39] = "DLP", [50] = "B2B",
        [5] = "CM", [57] = "DLP", [47] = "CM", [48] = "CM", [6] = "W", [7] = "W", [49] = "IF", [27] = "IF", [45] = "IF", [43] = "AP", [30] = "W", [42] = "TF",
        [9] = "AM", [17] = "AP", [56] = "AM", [32] = "AM", [41] = "SS", [37] = "AP", [11] = "ST", [31] = "ST", [10] = "AM", [40] = "AM", [19] = "POA", [18] = "TF", [20] = "ST",
    };

    // role: FM's number, one bit. with: it is one in possession; what a role asks for without the ball no figure of these tells apart, so there the position does
    internal static string Set(double role, bool with, string position)
    {
        if (with && role >= 1 && role < 9e18)
        {
            long r = (long)role; int bit = System.Numerics.BitOperations.TrailingZeroCount(r);
            // a goalkeeper's bit is asked of nobody else's figures, and the other way round
            if (r == 1L << bit && Roles.TryGetValue(bit, out var s) && (s == "GK") == (position == "GK")) return s;
        }
        return position;
    }

    // ---- where a player is picked already, by FM's words: "D (C)", "WB (L)", "S3", "Pick"
    internal static readonly uint[] Colours = { Olr.Keeper, Olr.Defence, Olr.Midfield, Olr.Attacking, Olr.Forward };      // as the position's colour in the squad's tables (KeyFindings.Family)
    // which of them, -1: not picked in the eleven (free, or a substitute)
    internal static int Line(string said)
    {
        string p = (said ?? "").Trim().ToUpperInvariant(); int i = 0; while (i < p.Length && char.IsLetter(p[i])) i++;
        return (i < p.Length && char.IsDigit(p[i])) ? -1 : p.Substring(0, i) switch { "GK" => 0, "D" or "WB" or "DC" or "DL" or "DR" or "WBL" or "WBR" => 1, "DM" or "M" or "MC" or "ML" or "MR" => 2, "AM" or "AMC" or "AML" or "AMR" => 3, "ST" or "STC" => 4, _ => -1 };
    }

    // ---- FM's panel of advice: its buttons by their words
    internal static bool Clears(string action) => string.Equals(action?.Trim(), "Clear Selection", StringComparison.OrdinalIgnoreCase);      // offered for whoever is in the place, so after Confirm too
    // the lists its answers stand in: advice, required, optional, exit, additional
    internal static bool Answers(string name) => name != null && (name.StartsWith("NewsResponse") || name == "AdditionalActionsFocusser");
    // which one puts the player in the team. -1: none. Never the only one there is, whatever its word: for the player who is there already FM offers
    // "Clear Selection" alone (seen in 0.35), which empties the place
    internal static int Confirm(IReadOnlyList<string> actions)
    {
        for (int i = 0; i < actions.Count; i++) if (string.Equals(actions[i]?.Trim(), "Confirm", StringComparison.OrdinalIgnoreCase)) return i;
        return -1;
    }

    // ---- "Pick" in a row: FM selects the player, then its panel is about him, then Confirm is pressed. Never for another player than the one pressed
    internal enum Do { Wait, Confirm, Leave }
    internal const float Rest = 0.1f, Last = 2f;

    // chosen: the card's player is the row's. fresh: FM's words are others than before the press, or name him. can: Confirm is there. since: the press; still: since when nothing changed
    internal static Do Next(bool chosen, bool fresh, bool can, float since, float still)
    {
        if (chosen && fresh && can && still >= Rest) return Do.Confirm;
        return since < Last ? Do.Wait : Do.Leave;
    }

    // Are these words about this player? His whole name, or the last word of it
    internal static bool Names(string words, string name)
    {
        if (string.IsNullOrWhiteSpace(words) || string.IsNullOrWhiteSpace(name)) return false;
        name = name.Trim();
        if (words.Contains(name, StringComparison.OrdinalIgnoreCase)) return true;
        string last = name.Split(' ')[^1];
        return last.Length > 2 && words.Contains(last, StringComparison.OrdinalIgnoreCase);
    }

    // after Confirm: FM closes the pop-up, or has something more to say
    internal enum After { Wait, Close, Stay }
    internal const float Closes = 0.6f;

    // left: how many buttons FM's panel still has. None: it is done, and nothing is asked. Some: nothing came of it, or something new is asked, both for the manager to see
    internal static After Then(int left, float since) => since < Closes ? After.Wait : left == 0 ? After.Close : After.Stay;
}
