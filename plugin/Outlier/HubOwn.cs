namespace Outlier;

// Outlier's own tabs of the Data Hub (CompStats, OverTime): one at a time lies over FM's part. Numbers after FM's seven (0 to 6)
internal static class HubOwn
{
    private static int _last;
    internal static bool Is(int tab) => tab is CompStats.HubTab or OverTime.HubTab;
    internal static bool On => CompStats.HubOn || OverTime.HubOn;
    // the one that is open; while one makes way for the other, the other
    internal static int Tab => CompStats.HubOn && OverTime.HubOn ? _last : OverTime.HubOn ? OverTime.HubTab : CompStats.HubTab;
    // The one that was open stays until this one is there, so FM's part isn't seen between
    internal static void Show(int tab)
    {
        _last = tab; if (tab == OverTime.HubTab) { CompStats.HubLeave(true); OverTime.HubShow(); } else { OverTime.HubLeave(true); CompStats.HubShow(); }
    }
    internal static void Leave(bool turns) { CompStats.HubLeave(turns); OverTime.HubLeave(turns); }
    internal static void Turned() { CompStats.HubTurned(); OverTime.HubTurned(); }
    internal static void Gone() { CompStats.HubGone(); OverTime.HubGone(); }
}
