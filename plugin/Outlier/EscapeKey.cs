using System;

namespace Outlier;

// Escape puts away the menu that hangs open on a page of ours, as it does with FM's own, and does nothing else (runs of 0.58.2). Every page drawn by ClubView has its menus in a tile of their own
// ("menu") that says what puts it away at a press beside it: Escape is that press. The player database's Data has menus of an older make. The bookmarks hear it for themselves (Marks).
// Unity says that a key was pressed in one frame only, so it is heard in every frame: in the beat and between two (Probe)
internal static class EscapeKey
{
    private static int _faults;
    internal static void Hears()
    {
        if (_faults > 3 || UnityEngine.InputSystem.Keyboard.current?.escapeKey.wasPressedThisFrame != true) return;
        try { if (!RecruitData.Away()) ClubView.Away(); }
        catch (Exception e) { _faults++; Out.Line("escape: " + Hover.FirstLine(e.Message)); }
    }
}
