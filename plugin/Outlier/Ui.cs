using System;
using UnityEngine.UIElements;

namespace Outlier;

// 0.7.59 (Nathan 19:56 "the efficiency of the things loading"): cheap "did anything change?" checks, so periodic
// scans run only when FM has changed the screen. Unity counts every hierarchy change (element added/removed) and
// every visual change (style, layout, text, transform) per panel.
internal static class Ui
{
    // 0.7.80: FM's panels' wrappers held for the session. Every element.panel read goes through Il2CppInterop's weak cache
    // (one wrapper per address); with the panel's wrapper alive, those reads (many modules check a remembered element's
    // panel every frame) find it there instead of making a new finalizable wrapper each time.
    private static readonly System.Collections.Generic.List<IPanel> Panels = new();
    public static void Hold(IPanel p)
    {
        if (p == null) return;
        foreach (var x in Panels) if (x.Pointer == p.Pointer) return;
        if (Panels.Count < 8) Panels.Add(p);
    }

    private static BaseVisualElementPanel P(VisualElement e)
    {
        try { return e?.panel?.TryCast<BaseVisualElementPanel>(); } catch { return null; }
    }

    // Hierarchy version of e's panel; 0 when unknown (callers then treat it as changed).
    public static uint HierVer(VisualElement e)
    {
        try { var p = P(e); return p == null ? 0u : p.hierarchyVersion; } catch { return 0u; }
    }

    // Any-change version of e's panel; 0 when unknown.
    public static uint Ver(VisualElement e)
    {
        try { var p = P(e); return p == null ? 0u : p.version; } catch { return 0u; }
    }

    // True when the version moved since 'last' (or is unknown, or 'maxAge' seconds passed); updates 'last'/'at'.
    public static bool Changed(uint now, ref uint last, float time, ref float at, float maxAge)
    {
        if (now == 0 || now != last || time - at >= maxAge) { last = now; at = time; return true; }
        return false;
    }
}
