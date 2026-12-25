using System.Collections.Generic;

namespace Outlier;

// Preferences > Outlier (PrefPlan.cs): the room of the drawing, both scales, a colour being picked, limits moved, and little room.
internal static class Prefs
{
    internal static IEnumerable<(string, Bx)> Pages()
    {
        Theme.Club(0xF8D000);
        yield return ("prefs-tab", PrefPlan.Make(1298, 580, new()));
        yield return ("prefs-pct", PrefPlan.Make(1298, 580, new() { Percent = true, BarClub = true, Tint = true, Screen = true }));
        yield return ("prefs-pick", PrefPlan.Make(1298, 580, new() { Step = 5 }));
        yield return ("prefs-small", PrefPlan.Make(960, 470, new()));
        yield return ("prefs-wide", PrefPlan.Make(1800, 760, new()));
        var a = Scale.Attributes;
        a.Limit(7, -1); a.Limit(6, -1); a.Limit(6, -1);
        yield return ("prefs-limits", PrefPlan.Make(1298, 580, new()));
        a.Limits();
    }
}
