using System;
using SI.Core;
using SI.Input;

namespace Outlier;

// Escape on Edit Search (run of 0.58.2, 2 Jan 2027: Outlier's own menus don't close on it). It puts away what is open over the page: the numbers of a
// group ("any 2"), or Add Condition. The page itself is a window of FM's, and FM closes that on Escape (its Global/Cancel), with everything that was
// set and not applied. So FM's keys are off while one of ours is open, as FM has them off while somebody types, and it gets them back once Escape is up
// again. There is one holder for the menus and the search box: whatever happens to them, the next frame sees that nothing is open and gives them back.
// Heard in every frame: Unity says a press in one only (Probe).
internal static class EditSearchKeys
{
    private static bool _held;
    private static int _notes;

    private static bool Open => EditSearch.There && (EditSearchPanel.IsOpen || EditSearchGroups.Asks);

    // false: FM has nothing there to hold them off with
    internal static bool Hold()
    {
        if (_held) return true;
        var keys = ManualSingleton<InputManager>.Instance;
        if (keys == null) return false;
        keys.OnExclusiveInputBegin();
        return _held = true;
    }

    internal static void Hears()
    {
        bool open = false;
        try
        {
            open = Open;
            if (!open && !_held) return;
            var esc = UnityEngine.InputSystem.Keyboard.current?.escapeKey;
            if (open && esc?.wasPressedThisFrame == true) { if (EditSearchGroups.Asks) EditSearchGroups.Away(); else EditSearchPanel.Away(); }
            else if (open) Hold();
            else if (esc?.isPressed != true) Give();
        }
        catch (Exception e)
        {
            if (_notes++ < 3) EditSearch.Tell("keys: " + Settings.FirstLine(e.Message));
            if (!open) Give();
        }
    }

    private static void Give()
    {
        if (!_held) return;
        _held = false;
        try { ManualSingleton<InputManager>.Instance?.OnExclusiveInputEnd(); } catch (Exception e) { if (_notes++ < 3) EditSearch.Tell("FM's keys: " + Settings.FirstLine(e.Message)); }
    }
}
