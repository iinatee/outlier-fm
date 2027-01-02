using System;

namespace Outlier;

// After 0.18 (owner 23 Dec 19:49: "It needs to handle the transition between FM and outlier screens seamlessly", "I want to return to the
// home page after returning from each continue"): what a press of Continue will do, and where to go once the game has stopped. The numbers
// are those of FM.UI.ContinueFlowState (27.2.1), which FM's button says as continue.State. No Unity types here (Outlier.Tests).
internal static class ContinueRule
{
    internal const int CanContinue = 0, NeedAction = 1, Processing = 8, Waiting = 11, Saving = 12, OnHoliday = 13;

    // Does a press now let the game go on? The others open a screen: messages, a match, team selection. state: -1 not told yet
    internal static bool GoesOn(int state, long flags) => state >= 0 ? state == CanContinue : flags == 0;

    internal static bool AtWork(int state) => state is Processing or Waiting or Saving;

    // FM's button asks for this now: a person to choose, the press, a match and all around it, a holiday, squad numbers
    private static bool Needs(int state) => state is >= 2 and <= 7 or 9 or 10 or (>= OnHoliday and <= 18) or (>= 21 and <= 24) or (>= 28 and <= 31) or 34 or 35 or 45;

    // What FM opens by itself after a Continue only to be read. Everything else it opens is left where it is
    private static readonly string[] Reading = { "PortalScreen", "PortalMessagesTool", "NewsHomeSite", "NewsCompetitionHubSite", "CompetitionsOverviewTool", "CompetitionSite" };
    // One of those, but for Home itself: it comes to be closed again a moment later
    internal static bool Reads(string panel) => panel != "PortalScreen" && Array.IndexOf(Reading, panel) >= 0;
    // Kept out of sight while the pop-up stands? home: Home is what lies under it. bare: nothing lay over the main screen when Continue was pressed, so that
    // is what one was looking at. Else a screen would come up there that nobody had open
    internal static bool Veils(string panel, bool home, bool bare) => Reads(panel) && (home || bare);
    // The pop-up itself, and what stands on a page and not in its place
    internal static bool Passing(string panel) => string.IsNullOrEmpty(panel) || panel.Contains("Processing", StringComparison.Ordinal) || panel.Contains("Tooltip", StringComparison.OrdinalIgnoreCase) || panel.Contains("Tutorial", StringComparison.OrdinalIgnoreCase);
    // A question of FM's, or a match being loaded: nothing of Outlier's may lie over it
    internal static bool Over(string panel) => panel != null && (panel.Contains("Dialog", StringComparison.Ordinal) || panel.Contains("Modal", StringComparison.Ordinal) || panel.Contains("LoadMatch", StringComparison.Ordinal) || panel.Contains("Match", StringComparison.Ordinal) && panel.Contains("Load", StringComparison.Ordinal));

    // Back to Home? panel: the last screen FM opened since the press, "" none. why: for the log
    internal static bool Home(int state, string panel, out string why)
    {
        why = "";
        if (Needs(state)) { why = $"FM asks for something (state {state})"; return false; }
        if (!string.IsNullOrEmpty(panel) && Array.IndexOf(Reading, panel) < 0) { why = $"FM opened {panel}"; return false; }
        if (state == NeedAction && panel == "PortalMessagesTool") { why = "a message has to be answered"; return false; }
        return true;
    }
}
