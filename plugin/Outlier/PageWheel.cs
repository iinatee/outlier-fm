using System;
using HarmonyLib;
using SI.UI;
using UnityEngine.UIElements;

namespace Outlier;

// 0.13: the wheel scrolls a page of tiles in the gaps between its tiles too (owner 23 Dec 04:45, on the player's profile: "It's in
// between the tiles that doesn't scroll, not on them"). FM lets the mouse through every part of the page's scroll view and through
// the element that holds the tiles (a layout dump of the profile has "pick ignore" on all five), so in a gap the mouse is on the
// grid, which stands around the scroll view, and the wheel never comes to it. Here the scroll view's window takes the mouse. The
// grid still gets everything else, one step later, and FM's own code does the scrolling. (0.12 kept the wheel from the lists in the
// tiles instead: the wrong cause; it never once acted in the owner's session.)
internal static class PageWheel
{
    private static bool _on;
    private static int _faults, _told;

    public static void Install(Harmony h)
    {
        var grid = typeof(GridLayoutElementBase); var after = new HarmonyMethod(typeof(PageWheel), nameof(Built));
        h.Patch(AccessTools.Method(grid, nameof(GridLayoutElementBase.Rebuild)), postfix: after);
        h.Patch(AccessTools.Method(grid, nameof(GridLayoutElementBase.__ctor_b__264_0)), postfix: after);   // its own GeometryChangedEvent
        _on = true;
    }

    private static void Built(GridLayoutElementBase __instance)
    {
        if (!_on || __instance == null) return;
        try
        {
            if (__instance.TryCast<FixedAspectGridLayoutElement>() == null) return;
            // from what holds the tiles up to the grid: the scroll view between them
            var at = __instance.m_content;
            for (int i = 0; at != null && i < 8 && at.Pointer != __instance.Pointer; at = at.hierarchy.parent, i++)
            {
                var window = at.TryCast<ScrollView>()?.contentViewport;
                if (window == null) continue;
                if (window.pickingMode == PickingMode.Position) return;
                window.pickingMode = PickingMode.Position;
                if (_told++ == 0) Out.Line("pagewheel: pages of tiles scroll between their tiles too");
                return;
            }
        }
        catch (Exception e)
        {
            if (_faults++ < 3) Out.Line("pagewheel: " + Settings.FirstLine(e.Message));
            if (_faults == 3) { _on = false; Out.Line("pagewheel: off for this session, the gaps between tiles don't scroll"); }
        }
    }
}
