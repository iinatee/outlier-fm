using System.Collections.Generic;

namespace Outlier;

// Preferences > Outlier (PrefPlan.cs): the room of the drawing, both scales, a colour being picked, limits moved, and little room.
internal static class Prefs
{
    internal static IEnumerable<(string, Bx)> Pages()
    {
        Theme.Club(0xF8D000);
        yield return ("prefs-tab", PrefPlan.Make(1320, 651, new()));
        yield return ("prefs-pct", PrefPlan.Make(1320, 651, new() { Page = 1, Percent = true, BarClub = true, Tint = true, Screen = true }));
        yield return ("prefs-pick", PrefPlan.Make(1320, 651, new() { Page = 1, Step = 5 }));
        yield return ("prefs-train", PrefPlan.Make(1320, 651, new() { Page = 1, Training = true, X = 800, Y = 90 }));
        Scale.Training.Limit(7, -1); Scale.Training.Limit(7, -1); Scale.Training.Set(7, 9); yield return ("prefs-train-set", PrefPlan.Make(1320, 651, new() { Page = 1, Training = true, Step = 7, Unsaved = true, X = 800, Y = 60 })); Scale.Training.Limits(); Scale.Training.Drop();
        Scale.ChooseSet("clear"); yield return ("prefs-train-four", PrefPlan.Make(1120, 540, new() { Page = 1, Training = true })); Scale.ChooseSet("gradient");
        yield return ("prefs-small", PrefPlan.Make(960, 470, new()));
        yield return ("prefs-wide", PrefPlan.Make(1800, 760, new()));
        Theme.Highlight("hue-19"); yield return ("prefs-custom", PrefPlan.Make(1320, 651, new() { View = 1 })); Theme.Highlight(null);
        yield return ("prefs-training", PrefPlan.Make(1320, 651, new() { View = 2 })); Display.Behind.Choose("fade");
        yield return ("prefs-fade", PrefPlan.Make(1320, 651, new() { Club = 0xD71920 })); Display.Behind.Choose("grid");
        foreach (var set in Scale.Presets) { Scale.ChooseSet(set.Key); yield return ("prefs-set-" + set.Key, PrefPlan.Make(1320, 651, new() { Page = 1 })); }
        Scale.ChooseSet("gradient");
        yield return ("prefs-display", PrefPlan.Make(1320, 651, new() { Page = 2 }));
        Display.Numbers.Choose("box"); Display.Rows.Choose("compact"); Display.Behind.Choose("fade"); Display.Motion.Choose("less"); Theme.Ground("grass"); Theme.Highlight("amber");
        Display.Looks[0] = "theme=pine; accent=theme; attributes=gradient"; Display.Looks[1] = "theme=dusk; accent=amber; attributes=cb, 20=8";
        yield return ("prefs-chosen", PrefPlan.Make(1320, 651, new() { Club = 0xE01A22, BarClub = true, Sure = true, Emptied = 1, Unsaved = true, X = 800, Y = 90 }));
        foreach (var d in Display.All) d.Choose(d.First); Theme.Ground("green"); Theme.Highlight(null);
        yield return ("prefs-screens", PrefPlan.Make(1320, 651, new() { Page = 3, Shows = k => k != "Finances" && k != "ClubHistory", Waiting = true }));
        yield return ("prefs-layouts", PrefPlan.Make(1320, 651, new() { Page = 4, Home = 0, Continue = 1, X = 700, Y = 90 }));
        yield return ("prefs-layouts-off", PrefPlan.Make(1240, 600, new() { Page = 4, Home = 3, Continue = 5, Unsaved = true, Shows = _ => false }));
        var a = Scale.Attributes;
        a.Limit(7, -1); a.Limit(6, -1); a.Limit(6, -1);
        yield return ("prefs-limits", PrefPlan.Make(1320, 651, new() { Page = 1 }));
        a.Set(4, 9); a.Keep();
        yield return ("prefs-mine", PrefPlan.Make(1320, 651, new() { Page = 1 }));
        a.Limits(); Scale.ChooseSet("gradient"); a.KeepAs("");
    }
}
