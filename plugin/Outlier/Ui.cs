using System;
using UnityEngine.UIElements;

namespace Outlier;

// 0.7.59 (Nathan 19:56 "the efficiency of the things loading"): cheap "did anything change?" checks, so periodic
// scans run only when FM has changed the screen. Unity counts every hierarchy change (element added/removed) and
// every visual change (style, layout, text, transform) per panel.
internal static class Ui
{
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
