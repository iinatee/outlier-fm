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
