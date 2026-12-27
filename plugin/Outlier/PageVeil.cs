using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// After 0.41.0: a page that has just taken the place of another comes up out of the ground (PageChange). It stands there whole; over it lies the plain colour of the
// ground, which lifts. So it needs nothing of the page, whichever of FM's or Outlier's it is, and whatever still moves in it.
// Used by all that change pages: PagePicture, PageStay, HomeTurn. It takes no clicks. Whatever fails, the page is simply there.
internal static class PageVeil
{
    private static VisualElement _e;
    private static float _t;
    private static bool _on, _first;
    private static int _faults;

    internal static bool Moving => _on;

    // The next page is there whole in this frame, and the one before is gone
    internal static void Lift()
    {
        if (_faults > 2 || !Fade.Enabled || Display.Pace <= 0f || !Rail.Beside || Rail.Holder is not { panel: not null } root) return;
        try
        {
            _e ??= new VisualElement { name = "olr-page-veil", pickingMode = PickingMode.Ignore, style = { position = Position.Absolute } };
            Put(_e, root, Above(root));
            var r = root.worldBound; var p = Rail.Pages; var s = _e.style;
            s.left = p.x - r.x; s.top = p.y - r.y; s.width = p.width; s.height = p.height;
            s.backgroundColor = KeyFindings.Hex(Olr.Deep); s.opacity = 1f - PageChange.Low; s.display = DisplayStyle.Flex;
            _t = 0f; _on = _first = true;
            Beat.Wake();
        }
        catch (Exception x) { Fail(x); }
    }

    internal static void Between()
    {
        if (!_on) return;
        try
        {
            if (_first) { _first = false; return; }                   // the frame it was laid in
            _t += PageChange.Step(Time.unscaledDeltaTime);
            float seen = PageChange.Coming(_t, Display.Pace);
            if (seen >= 0.999f || _e.panel == null) Off(); else _e.style.opacity = 1f - seen;
        }
        catch (Exception x) { Fail(x); }
    }

    internal static void Off() { _on = false; if (_e != null) _e.style.display = DisplayStyle.None; }

    // ---- where it lies: over FM's three layers of pages, under its cards, menus and windows -----------------------------------------------------------

    internal static int Above(VisualElement root)
    {
        int at = 0;
        for (int i = root.hierarchy.childCount - 1; i >= 0 && at == 0; i--) if (root.hierarchy[i]?.name is "MenuBody" or "ReportBody" or "Report") at = i + 1;
        return at;
    }

    // Into the root's children at that place, wherever it was before
    internal static void Put(VisualElement e, VisualElement root, int at)
    {
        if (e.hierarchy.parent is { } was)
        {
            int i = was.Pointer == root.Pointer ? root.hierarchy.IndexOf(e) : -1;
            if (i >= 0 && i == at) return;                             // it is there already
            e.RemoveFromHierarchy(); if (i >= 0 && i < at) at--;
        }
        root.hierarchy.Insert(Math.Min(at, root.hierarchy.childCount), e);
    }

    private static void Fail(Exception x)
    {
        _faults++; _on = false;
        try { _e?.RemoveFromHierarchy(); } catch { }
        _e = null;
        Out.Line("pageveil: a page is simply there: " + Hover.FirstLine(x.Message));
    }
}
