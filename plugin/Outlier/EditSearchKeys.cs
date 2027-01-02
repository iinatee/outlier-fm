using System;
using SI.Bindable;
using SI.Core;
using SI.Input;
using UnityEngine.UIElements;

namespace Outlier;

// Escape on Edit Search (run of 0.58.2, 2 Jan 2027: Outlier's own menus don't close on it). It puts away what is open over the page: the numbers of a
// group ("any 2"), or Add Condition. The page itself is a window of FM's, and FM closes that on Escape (its Global/Cancel), with everything that was
// set and not applied. So FM's keys are off while one of ours is open, as FM has them off while somebody types, and it gets them back once Escape is up
// again. FM's own lists there (how a condition is compared, its amount) stay open on Escape as well, and FM does nothing else with it then: the one that
// is open is shut as FM shuts it (run of 0.59.0). There is one holder for the menus and the search box: whatever happens to them, the next frame sees that nothing is open and gives them back.
// Heard in every frame: Unity says a press in one only (Probe).
internal static class EditSearchKeys
{
    private static bool _held;
    private static int _notes, _shut;

    private static bool Open => EditSearch.There && (EditSearchPanel.IsOpen || EditSearchGroups.Asks);

    // FM's list that is open on the page. Looked for only as Escape is pressed
    private static SIDropdown Fms(VisualElement e, int depth)
    {
        if (e == null || depth > 40 || e.resolvedStyle.display == DisplayStyle.None) return null;
        if (e.TryCast<SIDropdown>() is { IsOpen: true } d) return d;
        for (int i = 0; i < e.hierarchy.childCount; i++) if (Fms(e.hierarchy[i], depth + 1) is { } hit) return hit;
        return null;
    }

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
            var esc = UnityEngine.InputSystem.Keyboard.current?.escapeKey;
            if (!open && !_held && esc?.wasPressedThisFrame == true && EditSearch.There && Fms(EditSearch.Card, 0) is { } list)
            {
                EditSearchCompare.Away(); list.CloseSelfAndAllChildren();
                if (list.IsOpen) list.HideDropdown();
                if (_shut++ < 4) EditSearch.Tell($"Escape: FM's list {(list.IsOpen ? "stays open" : "is shut")}");
                Hold(); return;
            }
            if (!open && !_held) return;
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
