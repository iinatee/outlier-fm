using System;

namespace Outlier;

// After 0.50.0 (owner 29 Dec 2026: "My front mouse button doesn't continue anymore either - what happened there?"): which of FM's actions the mouse's side
// buttons may be on without keeping Outlier from putting Continue on the forward one (Inputs). Free of Unity and FM types, so Outlier.Tests checks it.
internal static class SideRule
{
    public const string Map = "Navigation", Continue = "Continue", Forward = "Forward";

    // Is this binding on that button of the mouse? (Not the virtual mouse's, which a gamepad moves.) An empty path is one that was turned off
    public static bool On(string path, string control) => !string.IsNullOrEmpty(path) && path.Contains(control, StringComparison.OrdinalIgnoreCase)
        && (path.StartsWith("<Mouse>", StringComparison.OrdinalIgnoreCase) || path.StartsWith("/Mouse", StringComparison.OrdinalIgnoreCase));

    // An action that has the forward button for something else: the player's own choice. FM has Forward on it, which gives way, and Continue is where it goes
    public static bool Other(string map, string action) => !(string.Equals(map, Map, StringComparison.OrdinalIgnoreCase)
        && (string.Equals(action, Continue, StringComparison.OrdinalIgnoreCase) || string.Equals(action, Forward, StringComparison.OrdinalIgnoreCase)));
}
