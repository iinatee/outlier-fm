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
        if (_looks == 2) BindSide(list);
    }

    // 0.9.3 (WTS idea 23; Nathan 21 Dec 21:09, after trying 0.9.2's back = Continue: "I want the forward button to
    // continue, and the back button to go back"). The 0.8.1 run's look at FM's actions: Navigation/Continue [pad North,
    // Space]; Navigation/Forward [right arrow, mouse forward, virtual mouse forward]; Global/Cancel [Escape, left arrow,
    // pad East] - FM's back (left arrow mirrors Forward's right arrow); nothing on the mouse back button. So, for this
    // session only (FM's key settings are not written):
    //   - the mouse forward button joins Continue (FM's own GameInputManager.AddRuntimeBinding), and Forward's mouse
    //     forward binding gets an empty override path (the Input System's way to turn one binding off), so one press
    //     can't both continue and go forward a screen; the right arrow still goes forward;
    //   - the mouse back button joins Cancel, FM's back.
    // FM may rebuild its bindings (a device change, its own rebinding screen): Keep re-checks every 10 s and puts back
    // whatever went (one log line each time).
    private const string FwdPath = "<Mouse>/forwardButton", BackPath = "<Mouse>/backButton";
    private static InputAction _cont, _fwd, _cancel;
    private static float _keepAt;
    private static int _redone;

    private static bool Has(InputAction a, string control, bool live)
    {
        var b = a.bindings;
        for (int i = 0; i < b.Count; i++)
        {
            var x = b[i];
            string path = live ? x.effectivePath : x.path;
            if (!string.IsNullOrEmpty(path) && path.IndexOf(control, StringComparison.OrdinalIgnoreCase) >= 0
                && (path.StartsWith("<Mouse>", StringComparison.OrdinalIgnoreCase) || path.StartsWith("/Mouse", StringComparison.OrdinalIgnoreCase))) return true;
        }
        return false;
    }

    // Forward's own mouse forward binding (not the virtual mouse's) turned off. True if one was found.
    private static bool QuietForward(InputAction a)
    {
        var b = a.bindings;
        bool found = false;
        for (int i = 0; i < b.Count; i++)
        {
            string path = b[i].path ?? "";
            if (path.IndexOf("forwardButton", StringComparison.OrdinalIgnoreCase) < 0) continue;
            if (!(path.StartsWith("<Mouse>", StringComparison.OrdinalIgnoreCase) || path.StartsWith("/Mouse", StringComparison.OrdinalIgnoreCase))) continue;
            found = true;
            if (b[i].effectivePath != "") a.ApplyBindingOverride(i, "");
        }
        return found;
    }

    private static InputAction Find(Il2CppSystem.Collections.Generic.List<InputAction> list, string map, string name)
    {
        for (int i = 0; i < list.Count; i++)
        {
            var a = list[i];
            if (a != null && string.Equals(a.name, name, StringComparison.OrdinalIgnoreCase)
                && string.Equals(a.actionMap?.name, map, StringComparison.OrdinalIgnoreCase)) return a;
        }
        return null;
    }

    private static void BindSide(Il2CppSystem.Collections.Generic.List<InputAction> list)
    {
        if (!Settings.On("MouseSideButtons")) return;
        _cont = Find(list, "Navigation", "Continue");
        _fwd = Find(list, "Navigation", "Forward");
        _cancel = Find(list, "Global", "Cancel");
        if (_cont == null || _cancel == null)
        { Out.Line($"inputs: side buttons not bound: {(_cont == null ? "no Navigation/Continue" : "")}{(_cont == null && _cancel == null ? ", " : "")}{(_cancel == null ? "no Global/Cancel" : "")}"); _cont = _cancel = null; return; }
        // anything else already on the back button (FM or the player): leave both buttons alone
        for (int i = 0; i < list.Count; i++)
        {
            var a = list[i];
            if (a == null || a.Pointer == _cancel.Pointer) continue;
            if (Has(a, "backButton", true)) { Out.Line($"inputs: the mouse back button is already bound ({Short(a.ToString() ?? "")}): side buttons left as they are"); _cont = _cancel = null; return; }
        }
        Apply("bound");
        _keepAt = UnityEngine.Time.realtimeSinceStartup + 10f;
    }

    private static void Apply(string what)
    {
        try
        {
            var done = new System.Collections.Generic.List<string>();
            if (!Has(_cont, "forwardButton", true)) { FM.Input.GameInputManager.AddRuntimeBinding(_cont, FwdPath); done.Add("forward = Continue"); }
            if (_fwd != null && Has(_fwd, "forwardButton", true) && QuietForward(_fwd)) done.Add("Forward's mouse binding off");
            if (!Has(_cancel, "backButton", true)) { FM.Input.GameInputManager.AddRuntimeBinding(_cancel, BackPath); done.Add("back = Cancel (FM's back)"); }
            if (done.Count > 0 && _redone++ < 6)
                Out.Line($"inputs: mouse side buttons {what}: {string.Join(", ", done)}; now {Short(_cont.ToString() ?? "")} | {Short(_cancel.ToString() ?? "")}");
        }
        catch (Exception e) { Out.Line("inputs: binding the mouse side buttons failed: " + Settings.FirstLine(e.Message)); _cont = _cancel = null; }
    }

    // 0.9.3: Nathan's forward side button did nothing in 0.9.2, even with FM's own Navigation/Forward binding on it. So
    // every press Unity sees is logged (a few of each): the mouse side buttons, and keyboard keys (some mouse software
    // sends a key, such as Browser Forward, in place of the button). Key names only, never typed text.
    private static int _fwdSeen, _backSeen, _keysSeen;
    private static void Watch()
    {
        if (_fwdSeen + _backSeen + _keysSeen >= 30) return;
        var m = Mouse.current;
        if (m != null)
        {
            if (m.forwardButton.wasPressedThisFrame && _fwdSeen++ < 8)
                Out.Line($"inputs: mouse FORWARD side button pressed (seen by FM's input){(_cont != null ? "; Continue is on it" : "")}");
            if (m.backButton.wasPressedThisFrame && _backSeen++ < 8)
                Out.Line($"inputs: mouse BACK side button pressed (seen by FM's input){(_cancel != null ? "; FM's back (Cancel) is on it" : "")}");
        }
        var k = Keyboard.current;
        if (k == null || !k.anyKey.wasPressedThisFrame || _keysSeen >= 14) return;
        var keys = k.allKeys;
        for (int i = 0; i < keys.Count; i++)
        {
            var key = keys[i];
            if (key == null || !key.wasPressedThisFrame) continue;
            _keysSeen++;
            Out.Line($"inputs: key pressed: {key.name}");
            break;
        }
    }

    // Every 10 s once bound: put back anything FM took away.
    private static void Keep(float now)
    {
        if (_cont == null || now < _keepAt) return;
        _keepAt = now + 10f;
        Apply("put back");
    }

    private static string Short(string s) => s.Length > 160 ? s.Substring(0, 160) + "..." : s;
}
