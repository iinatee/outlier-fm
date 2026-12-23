using System;

namespace Outlier;

// 0.18: which of the Data Hub's seven tabs a part belongs to, and what FM's switches of the graphs are worth. FM adds a part to its tab
// switch when that is first opened, so a part's place there is the order of opening, not its tab (0.17 took it for that: after going
// back to the Data Hub the wrong tab was lit, and Team Analytics had Last Match's head). Its name says it. Free of Unity and FM types,
// so that it can be tested.
internal static class HubRule
{
    private static readonly (string End, int Tab)[] Parts =
    {
        ("_KeyFindings", 0), ("_LastMatch", 1), ("_TeamAnalysis", 2), ("_TeamAnalytics", 2), ("_PlayerAnalytics", 3), ("_PlayerAnalysis", 3),
        ("_FormationAnalysis", 4), ("_GoalAnalysis", 5), ("_SetPieceAnalysis", 6),
    };

    // The tab of a part of the switch; one with a name not known goes by its place.
    internal static int Tab(string name, int place)
    {
        if (name != null) foreach (var (end, tab) in Parts) if (name.EndsWith(end, StringComparison.Ordinal)) return tab;
        return place;
    }

    // FM's switches in a fresh copy of its list say "on" for every graph until FM has told them otherwise, so they count only where they
    // fit what FM lists for the page (some graphs that are on have nothing to show and aren't listed).
    internal static bool Fits(int on, int listed) => on > 0 && listed > 0 && Math.Abs(on - listed) <= 3;

    // The page shows FM's own set because nothing is pinned: no switch is on, or all are while FM lists only a few.
    internal static bool Own(int on, int all, int listed) => on == 0 || on == all && listed > 0 && listed * 2 < all;

    // Is a graph ticked in the list above the page? One the page shows is. FM's own switch decides only while the page hasn't been read,
    // and for a graph whose tile carries another name than the list (a zone map's reads "Team Analytics"), as long as the switches are
    // to be believed.
    internal static bool Ticked(bool read, bool shown, bool unmatched, bool fmsSwitch, bool fits) =>
        !read ? fmsSwitch : shown || unmatched && fits && fmsSwitch;
}
