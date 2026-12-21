using System;
using System.Text.RegularExpressions;
using UnityEngine.InputSystem;

namespace Outlier;

// 0.8.1 (WTS idea 23, Mouse 4 / Mouse 5 for Back and Continue): FIRST A LOOK, NO BINDING. FM 27 reads input through
// Unity's Input System with its own rebindable actions (FM.Input.GameInputManager: AddRuntimeBinding, interactive
// rebinding), so the side buttons may already be bindable in FM's own Preferences, or already bound. Which actions are
// FM's Back and Continue can't be read offline (the action asset sits in a bundle Outlier doesn't patch). So this logs,
// twice (a minute after start, and once a career is loaded), every enabled action whose name says back, forward,
// continue, cancel or history, and any action already bound to the mouse's side buttons. Binding comes after that run.
internal static class Inputs
{
    private static int _looks;
    private static float _at = 60f;
    private static readonly Regex Want = new("back|forward|continue|cancel|history", RegexOptions.IgnoreCase);

    public static void Tick(float now)
    {
        if (_looks >= 2 || now < _at) return;
        if (_looks == 1 && !League.Ready) return;   // the second look waits for a career
        _looks++;
        _at = now + 5f;
        var list = new Il2CppSystem.Collections.Generic.List<InputAction>();
        int n = InputSystem.ListEnabledActions(list);
        int shown = 0, side = 0;
        for (int i = 0; i < list.Count && shown < 30; i++)
        {
            var a = list[i];
            if (a == null) continue;
            string text = a.ToString() ?? "";
            bool sideButton = text.IndexOf("Mouse/back", StringComparison.OrdinalIgnoreCase) >= 0
                || text.IndexOf("Mouse/forward", StringComparison.OrdinalIgnoreCase) >= 0;
            if (sideButton) side++;
            if (!sideButton && !Want.IsMatch(a.name ?? "")) continue;
            shown++;
            if (text.Length > 220) text = text.Substring(0, 220) + "...";
            Out.Line($"inputs: {(sideButton ? "SIDE BUTTON " : "")}{text}");
        }
        Out.Line($"inputs: look {_looks}{(_looks == 2 ? " (career loaded)" : "")}: {n} enabled actions, {shown} shown above, {side} on the mouse's side buttons");
        if (_looks == 2) BindBack(list);
    }

    // 0.9.1 (WTS idea 23, Nathan 21 Dec 20:43: "Back button presses Continue"). The 0.8.1 run found FM's Continue is
    // Navigation/Continue [pad North, Space], the forward side button is FM's Navigation/Forward, and nothing uses the
    // back side button. So the back button joins Continue's bindings, through FM's own GameInputManager.AddRuntimeBinding:
    // in memory for this session only, never written to FM's key settings. Once, after the career look; skipped if the
    // back button is already bound to anything (FM or the player may have bound it).
    public const string BackPath = "<Mouse>/backButton";
    private static void BindBack(Il2CppSystem.Collections.Generic.List<InputAction> list)
    {
        if (!Settings.On("MouseBackContinue")) return;
        InputAction cont = null;
        for (int i = 0; i < list.Count; i++)
        {
            var a = list[i];
            if (a == null) continue;
            string text = a.ToString() ?? "";
            if (text.IndexOf("Mouse/back", StringComparison.OrdinalIgnoreCase) >= 0)
            { Out.Line($"inputs: the mouse back button is already bound ({Short(text)}): left as it is"); return; }
            if (cont == null && string.Equals(a.name, "Continue", StringComparison.OrdinalIgnoreCase)
                && string.Equals(a.actionMap?.name, "Navigation", StringComparison.OrdinalIgnoreCase)) cont = a;
        }
        if (cont == null) { Out.Line("inputs: no Navigation/Continue action found: the mouse back button is not bound"); return; }
        try
        {
            int idx = FM.Input.GameInputManager.AddRuntimeBinding(cont, BackPath);
            Out.Line($"inputs: mouse back button now presses Continue (binding {idx}): {Short(cont.ToString() ?? "")}");
        }
        catch (Exception e) { Out.Line("inputs: binding the mouse back button to Continue failed: " + e.Message); }
    }

    private static string Short(string s) => s.Length > 160 ? s.Substring(0, 160) + "..." : s;
}
