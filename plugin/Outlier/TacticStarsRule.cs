using System;
using System.Collections.Generic;

namespace Outlier;

// A player's ability in the tactic, from the abilities in their two roles (TacticStars). FM's own figure is the average of the two,
// rounded up to the half star: read off Nathan's pictures of 22 to 25 Dec 2026, where both are on show (TacticStarsTests). FM counts in
// half stars, 11 to 20 beside the first team and 1 to 10 beside the youth team (DealRule.Stars). No game types: tested in Outlier.Tests.
internal static class TacticStarsRule
{
    // NaN where one of the two isn't known, or they are counted beside different teams
    public static double Both(double with, double without)
    {
        if (!Known(with) || !Known(without) || with > 10 != without > 10) return double.NaN;
        return Math.Floor((Math.Round(with) + Math.Round(without) + 1) / 2);
    }
    public static bool Known(double figure) => figure >= 1 && figure <= 20;

    // the least and the most a player may be worth: FM gives both the same for one it knows well
    public static DealRule.Stars Of((double Lo, double Hi) with, (double Lo, double Hi) without) => new(Both(with.Lo, without.Lo), Both(with.Hi, without.Hi));

    // How long until a marker's parts are looked for again (seconds): FM makes them some frames after the marker, or, where a setting
    // hides the ability, not before that is changed
    public static float Wait(int tries) => tries < 10 ? 0.1f : tries < 20 ? 0.5f : 3f;

    // Whether our stars stand where FM draws none: only while FM has no figure for the player, and after a moment, as a cell that is
    // scrolled into sight is empty for a frame or two
    public static bool Fills(bool missing, bool known, float empty) => missing && known && empty >= 0.25f;

    // For the log: how many of FM's own figures ours agree with, and by how much the others are out (in half stars)
    public static string Compare(IReadOnlyList<(double Fm, double Ours)> all)
    {
        int both = 0, same = 0; var off = new List<string>();
        foreach (var (fm, ours) in all)
        {
            if (!Known(fm) || !Known(ours)) continue;
            both++;
            if (Math.Abs(fm - ours) < 0.01) same++; else off.Add($"{Say(fm)} not {Say(ours)}");
        }
        return both == 0 ? "no player has both" : $"the same for {same} of {both}" + (off.Count > 0 ? $" (FM has {string.Join(", ", off)})" : "");
    }
    public static string Say(double figure) => Known(figure) ? ((figure > 10 ? figure - 10 : figure) / 2).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) : "-";
}
