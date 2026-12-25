using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// Which class of an attribute's step an element has (AttrInk). FM remembers the classes it gave an element and gives none a second time.
// So a class of ours is only taken off where another one goes on, and after FM's call the right one is put on if FM left it out.
// 0.33.0 (Nathan 25 Dec 2026 18:32: "Some attribute colours seem broken"): every class was taken off first, once a limit had been moved
// or reset; FM then filled some figures in twice (key and preferable attributes, the feet) and they stayed without a colour.
internal static class AttrSteps
{
    private const string Start = "olr-attr-";
    // the skin's own limits, which never move
    private static readonly string[] Names = Enumerable.Range(0, Scale.Steps).Select(i => Start + Scale.Attributes.Key(i)).ToArray();

    internal static bool Ours(string cls) => cls != null && cls.StartsWith(Start, StringComparison.Ordinal);
    internal static string Class(int step) => Names[step];

    // The step an element has the class of, or -1
    internal static int Of(Func<string, bool> has)
    {
        for (int i = 0; i < Names.Length; i++) if (has(Names[i])) return i;
        return -1;
    }

    // Before FM's call: whatever step the walk left on it goes, except the one it is about to get (null: none)
    internal static void Off(Action<string> remove, string keep) { foreach (string n in Names) if (n != keep) remove(n); }

    // After FM's call: true if FM left the class out and it had to be put on
    internal static bool On(Func<string, bool> has, Action<string> add, string cls) { if (has(cls)) return false; add(cls); return true; }

    // The number's text in FM's badges: a player's, and everyone else's
    internal static readonly string[] Words = { "badge-text", "numbers-badge" };
}
