using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// Preferences > Outlier saves with FM's Confirm button and not before (Nathan 26 Dec 2026, on 0.39.1: "Preferences shouldn't save unless confirm is
// clicked. Make it smooth."), as FM's own settings do. What is picked is seen at once. From the first change on, what each setting was is kept here and
// nothing is written to outlier.cfg; Confirm writes it all (Keep), the window closing without it puts back what was changed (Back). If FM goes down
// in between, outlier.cfg still says what was confirmed last. PrefPage.cs begins and ends it. No Unity or FM types.
internal static class PrefHold
{
    private static readonly Dictionary<string, string> Was = new();
    private static readonly Dictionary<string, Action> Waits = new();
    private static readonly Dictionary<string, bool> Switches = new();        // the screens, which are read back from outlier.cfg

    internal static bool On { get; private set; }

    // Before the first change; nothing while it is on already
    internal static void Begin(IEnumerable<string> fields, Func<string, string> read)
    {
        if (On) return;
        End(); foreach (string f in fields) Was[f] = read(f);
        On = true;
    }

    // To outlier.cfg now, or with Confirm: the last one asked for under a name
    internal static void Write(string name, Action write) { if (On) Waits[name] = write; else write(); }
    internal static void Write(string name, bool on, Action write) { if (On) Switches[name] = on; Write("switch " + name, write); }
    internal static bool? Switch(string name) => Switches.TryGetValue(name, out bool on) ? on : null;

    // True: something is not as it was. Picked and picked back is no change
    internal static bool Changed(Func<string, string> read, Func<string, bool> saved) => On && (Was.Any(w => w.Value != read(w.Key)) || Switches.Any(s => s.Value != saved(s.Key)));

    internal static void Keep(Action<Action> once)
    {
        if (!On) return;
        var all = Waits.Values.ToArray(); End();
        once(() => { foreach (var w in all) w(); });
    }

    // use: gets what is to be as before, and only that, so that nothing on the screen is made again for a setting that never moved. How many there were
    internal static int Back(Func<string, string> read, Action<Dictionary<string, string>> use)
    {
        if (!On) return 0;
        var moved = Was.Where(w => w.Value != read(w.Key)).ToDictionary(w => w.Key, w => w.Value); int n = moved.Count + Switches.Count;
        try { if (moved.Count > 0) use(moved); }                            // still on: what this writes is not to be written
        finally { End(); }
        return n;
    }

    private static void End() { On = false; Was.Clear(); Waits.Clear(); Switches.Clear(); }
}
