using System;

namespace Outlier;

// Which of their layouts Home and the Continue pop-up have. Picked in Preferences > Outlier > Layouts (Nathan 27 Dec 2026, on 0.41: "Move layout into
// outlier preferences"; from 0.18 to 0.41 with a button on Home), kept in outlier.cfg ([Layouts]) with Confirm. A screen reads its value as it opens and is
// told by Changed when another is picked. LayoutRule has the names and the small pictures, PrefPlan draws them. All on the game's thread.
internal static class Layouts
{
    internal const int Matchday = 0, FrontPage = 1;            // Home

    internal static int Home, Continue;                                     // Continue: as in Look_
    internal static event Action Changed;
    internal static Action<LayoutRule.Choice, string> Store;                // Settings: writes it to outlier.cfg
    private static int _notes;

    internal static int Now(LayoutRule.Choice c) => c == LayoutRule.Home ? Home : Continue;

    internal static void Pick(LayoutRule.Choice c, int i)
    {
        if (Now(c) == i || i < 0 || i >= c.Words.Length) return;
        if (c == LayoutRule.Home) Home = i; else Continue = i;
        if (_notes++ < 12) Out.Line($"layouts: {c.Title}: {c.Names[i]}");
        try { Store?.Invoke(c, c.Words[i]); } catch (Exception e) { Out.Line("layouts: not saved to outlier.cfg: " + Settings.FirstLine(e.Message)); }
        try { Changed?.Invoke(); } catch (Exception e) { Out.Line("layouts: " + Settings.FirstLine(e.Message)); }
    }
}
