using System;

namespace Outlier;

// 0.18: which of the Data Hub's seven tabs a part belongs to. FM adds a part to its tab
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
}
