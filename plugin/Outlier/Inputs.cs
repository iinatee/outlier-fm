using System;
using System.Text.RegularExpressions;
using UnityEngine.InputSystem;

namespace Outlier;

// 0.8.1 (WTS idea 23, Mouse 4 / Mouse 5 for Back and Continue): a look first. FM 27 reads input through
// Unity's Input System with its own rebindable actions (FM.Input.GameInputManager: AddRuntimeBinding, interactive
// rebinding), so the side buttons may already be bindable in FM's own Preferences, or already bound. Which actions are
// FM's Back and Continue can't be read offline (the action asset sits in a bundle Outlier doesn't patch). So this logs,
// twice (a minute after start, and once a career is loaded), every enabled action whose name says back, forward,
// continue, cancel or history, and any action already bound to the mouse's side buttons. The binding itself: Keep.
internal static class Inputs
{
    private static int _looks;
    private static float _at = 60f;
    private static readonly Regex Want = new("back|forward|continue|cancel|history", RegexOptions.IgnoreCase);

    public static void Tick(float now)
    {
        Keep(now);
        Watch();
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
    }

    // 0.9.3 (WTS idea 23; the owner 21 Dec 21:09, after trying 0.9.2's back = Continue: "I want the forward button to
    // continue, and the back button to go back"), for this session only (FM's key settings are not written): the mouse forward button
    // joins Continue (FM's own GameInputManager.AddRuntimeBinding), and Forward's mouse forward binding gets an empty override path (the
    // Input System's way to turn one binding off), so one press can't both continue and go forward a screen; the right arrow still does.
    //
    // After 0.50.0 (owner 29 Dec 2026: "My front mouse button doesn't continue anymore either - what happened there?"). Up to then this was
    // tried once, a minute after the start, with the actions FM had switched on in that moment. FM has Back on the mouse back button, switched
    // on only where there is a page to go back to: with any page but Home open, the back button "was taken" and both were left as they were;
    // where Continue was off in that moment (a window, a talk) it wasn't found at all. In the owner's logs of 0.36 to 0.50 it was never bound,
    // in those where nobody had left Home by then it always was. Now:
    //   - the actions are looked up in FM's own set of them (InputActionMap), on or off, as soon as a career is there, and again until they are;
    //   - the back button is FM's: it goes back by itself. Outlier puts nothing on it any more;
    //   - only something else on the forward button (SideRule) leaves it alone.
    // FM may build its bindings again (a device change, its own rebinding screen): looked at every 5 s, and put back.
    private const string FwdPath = "<Mouse>/forwardButton", Forward = "forwardButton";
    private const float Try = 1f, Again = 5f;
    private static InputAction _cont;
    private static float _keepAt;
    private static int _redone, _whys;
    private static string _why = "";

    private static bool Has(InputAction a, string control)
    {
        var b = a.bindings;
        for (int i = 0; i < b.Count; i++) if (SideRule.On(b[i].effectivePath, control)) return true;
        return false;
    }

    // Forward's own mouse forward binding (not the virtual mouse's) turned off. True if one was found.
    private static bool QuietForward(InputAction a)
    {
        var b = a.bindings;
        bool found = false;
        for (int i = 0; i < b.Count; i++)
        {
            if (!SideRule.On(b[i].path, Forward)) continue;
            found = true;
            if (b[i].effectivePath != "") a.ApplyBindingOverride(i, "");
        }
        return found;
    }

    private static void Keep(float now)
    {
        if (now < _keepAt || League.BeforeCareer) return;
        _keepAt = now + (_cont == null ? Try : Again);
        if (!Settings.On("MouseSideButtons")) return;
        try { Bind(); }
        catch (Exception e) { _keepAt = now + 30f; Why("binding it failed: " + Settings.FirstLine(e.Message)); }
    }

    private static void Bind()
    {
        var list = new Il2CppSystem.Collections.Generic.List<InputAction>();
        InputSystem.ListEnabledActions(list);
        // FM's own set of actions, by any one that is on now: Continue itself may be off
        InputActionMap map = null;
        for (int i = 0; i < list.Count && map == null; i++)
        {
            var m = list[i]?.actionMap;
            if (m == null) continue;
            var n = SideRule.Map.Equals(m.name, StringComparison.OrdinalIgnoreCase) ? m : m.asset?.FindActionMap(SideRule.Map, false);
            if (n?.FindAction(SideRule.Continue, false) != null) map = n;
        }
        if (map == null) { Why("FM's Continue wasn't found among its actions"); return; }
        for (int i = 0; i < list.Count; i++)
            if (list[i] is { } a && SideRule.Other(a.actionMap?.name, a.name) && Has(a, Forward)) { _cont = null; Why($"something else is on it ({Short(a.ToString() ?? "")})"); return; }
        var cont = map.FindAction(SideRule.Continue, false); var fwd = map.FindAction(SideRule.Forward, false);
        bool first = _cont == null, put = false, off = false;
        if (!Has(cont, Forward)) { FM.Input.GameInputManager.AddRuntimeBinding(cont, FwdPath); put = true; }
        if (fwd != null && Has(fwd, Forward)) off = QuietForward(fwd);
        _cont = cont; _why = "";
        if ((put || off || first) && _redone++ < 6)
            Out.Line($"inputs: the mouse's forward button {(first ? "presses Continue" : "was put back on Continue")}{(off ? ", and no longer goes forward a page" : "")}: {Short(cont.ToString() ?? "")}{(cont.enabled ? "" : " (off in this moment)")}");
    }
    private static void Why(string s) { if (s != _why && _whys++ < 6) Out.Line("inputs: the mouse's forward button is left as it is: " + s); _why = s; }

    // 0.9.3: every side button press Unity sees is logged (8 of each). By whether it is down, not by Unity's "pressed in this frame":
    // Outlier isn't there in every frame
    private static int _fwdSeen, _backSeen;
    private static bool _fwdDown, _backDown;
    private static void Watch()
    {
        if (_fwdSeen >= 8 && _backSeen >= 8) return;
        var m = Mouse.current;
        if (m == null) return;
        bool f = m.forwardButton.isPressed, b = m.backButton.isPressed;
        if (f && !_fwdDown && _fwdSeen++ < 8) Out.Line($"inputs: mouse FORWARD side button pressed (seen by FM's input){(_cont == null ? "" : _cont.enabled ? "; Continue is on it" : "; Continue is on it, but FM has it off now")}");
        if (b && !_backDown && _backSeen++ < 8) Out.Line("inputs: mouse BACK side button pressed (seen by FM's input)");
        _fwdDown = f; _backDown = b;
    }

    private static string Short(string s) => s.Length > 160 ? s.Substring(0, 160) + "..." : s;
}
