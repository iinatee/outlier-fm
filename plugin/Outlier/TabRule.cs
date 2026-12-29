using System;
using System.Collections.Generic;

namespace Outlier;

// 0.21.3: when the top bar still has the tabs of the page before (TabLists.cs). No FM types here.
internal static class TabRule
{
    internal enum Do { Nothing, Hide, AskAgain, Show }

    // After 0.46.1: a window over the page that is open. The page's name, its tabs and the list stay as they are while it is up. FM has two layers for windows, and marks some of
    // them itself (the heat map, a match's figures ...), but not the rest: they turned the name to a club's or a main page's, and put the lit tab out.
    // layer: the one FM has it in; stands: what it stands in now. Preferences has two layers (PrefReturn)
    internal static bool Window(string panel, string layer, string stands) =>
        stands is not ("MenuBody" or "ReportBody" or "Report") && (layer == "ModalDialog" || layer == "CardBody" && !Tabs.Contains(panel));

    // Windows that are a tab of a page in FM's lists: the tab lights up for them, as FM has it. (For going on holiday too, but it is opened from elsewhere)
    internal static readonly HashSet<string> Tabs = new()
        { "DynamicsManagerPrinciplesCard", "DynamicsSquadMindsetCard", "NonPlayerReportOverviewHistoryCard", "ScoutingRangeCard", "SquadDepthCard", "StaffReportCard" };

    // Another tab than the page's own is lit. A name in the bar may be cut short by FM, or have a count behind it
    internal static bool Other(string lit, string own) => !string.IsNullOrEmpty(own) && (string.IsNullOrEmpty(lit) || !lit.StartsWith(own, StringComparison.Ordinal) && !own.StartsWith(lit, StringComparison.Ordinal));

    // After 0.49.0: Individual Training is a tab of Training and of each player's Development, and FM leaves the bar alone for it. Going back to it from a player's page left that
    // player's name and tabs there. named: the page FM last named the bar for; player: this page was opened for a player, whose bar is then the right one
    internal static bool Strayed(string named, bool player) => !player && !string.IsNullOrEmpty(named) && Array.IndexOf(Training, named) < 0;
    private static readonly string[] Training = { "TrainingScreen", "TeamIndividualTrainingTool", "TrainingDevelopmentReport", "MentoringCard", "TrainingIntensityCard", "TrainingCoachAssignmentsTool" };

    private static readonly float[] Wait = { 0.6f, 2f, 5f };

    // ready: FM has every answer for the open page's tabs; shown: they are the ones in the bar; waited: seconds since the page's list
    // came up; asked: how often its list was filled again; put: how often it was put in the bar; ours: the list is one of navigation.py's
    internal static Do Next(bool ready, bool shown, float waited, int asked, int put, bool ours)
    {
        // FM puts it there itself in the frame it is ready; twice at most, or a bar told apart wrongly would be filled for ever
        if (ready) return shown || put >= 2 || waited < 0.3f + put ? Do.Nothing : Do.Show;
        // a page whose own tabs stand there, being filled anew: FM changes them in place
        if (ours && asked < Wait.Length && waited >= Wait[asked]) return Do.AskAgain;
        return shown ? Do.Nothing : Do.Hide;
    }
}

// After 0.48.0: whether FM has named another page than the one that is open (TabLists.Named). Of the pages by a number, 0: none that counts
internal sealed class NamedRule
{
    internal const float Soon = 0.03f, Late = 1f;      // how long it has to be so: right after a talk has closed, and at any other time
    internal const int Most = 2;                       // times for one page: FM may have its reasons

    private long _page; private float _since = -1f; private int _times;

    // open: the page over the main screen; named: the one FM last named the bar and the list for; calm: no window, talk or picture lies over it; soon: one has just closed.
    // True: FM is to be asked again
    internal bool Look(long open, long named, bool calm, bool soon, float now)
    {
        if (open != _page) { _page = open; _times = 0; _since = -1f; }
        if (open == 0 || named == 0 || named == open || !calm) { _since = -1f; return false; }
        if (_since < 0f) { _since = now; return false; }
        if (_times >= Most || now - _since < (soon ? Soon : Late)) return false;
        _times++; _since = -1f;
        return true;
    }
}
