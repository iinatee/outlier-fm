using System;
using UnityEngine.UIElements;

namespace Outlier;

// 0.7.59 (Nathan 19:56 "the efficiency of the things loading"): cheap "did anything change?" checks, so periodic
// scans run only when FM has changed the screen. Unity counts every hierarchy change (element added/removed) and
// every visual change (style, layout, text, transform) per panel.
// 0.7.81: Unity's inline style setters change nothing (and count nothing) when given the value already set, so a
// screen where nothing moves keeps its version: a check that would find what the last one found is skipped on it.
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

    // 0.7.81: a held panel's cast, made once. TryCast never goes through Il2CppInterop's cache: every version check made a
    // new finalizable wrapper, and the checks below run several times a frame on the Data Hub. Only a held panel's cast is
    // kept: the held wrapper keeps that panel (and so its address) for the session, so a pointer here never names another.
    private static readonly System.Collections.Generic.List<(IntPtr Ptr, BaseVisualElementPanel B)> Casts = new();

    private static BaseVisualElementPanel P(IPanel ip)
    {
        if (ip == null) return null;
        var ptr = ip.Pointer;
        for (int i = 0; i < Casts.Count; i++) if (Casts[i].Ptr == ptr) return Casts[i].B;
        var b = ip.TryCast<BaseVisualElementPanel>();
        if (b != null && Casts.Count < 8)
            foreach (var x in Panels) if (x.Pointer == ptr) { Casts.Add((ptr, b)); break; }
        return b;
    }

    private static BaseVisualElementPanel P(VisualElement e)
    {
        try { return P(e?.panel); } catch { return null; }
    }

    // Hierarchy version of e's panel; 0 when unknown (callers then treat it as changed).
    public static uint HierVer(VisualElement e)
    {
        try { var p = P(e); return p == null ? 0u : p.hierarchyVersion; } catch { return 0u; }
    }

    // Any-change version of e's panel; 0 when unknown (detached, or not a panel Unity counts).
    public static uint Ver(VisualElement e)
    {
        try { var p = P(e); return p == null ? 0u : p.version; } catch { return 0u; }
    }

    // 0.7.81: the same for a panel in hand (the one under the mouse).
    public static uint Ver(IPanel ip)
    {
        try { var p = P(ip); return p == null ? 0u : p.version; } catch { return 0u; }
    }

    // True when the version moved since 'last' (or is unknown, or 'maxAge' seconds passed); updates 'last'/'at'.
    public static bool Changed(uint now, ref uint last, float time, ref float at, float maxAge)
    {
        if (now == 0 || now != last || time - at >= maxAge) { last = now; at = time; return true; }
        return false;
    }
}
