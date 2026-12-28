using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;

namespace Outlier;

// The shade FM draws over the page while a window is open. It is a dark blue of FM's own, whatever the theme (the owner's picture of 25 Dec 2026,
// 15:50: Pine, and navy behind the window). It is found when a window opens: an element as large as the screen, half see-through and dark, on
// the way up from the window or beside that way. Its colour becomes the theme's darkest, as see-through as FM has it. With Outlier's own
// theme FM's colour stays. Log: "shade:".
internal static class Shade
{
    private static readonly List<(VisualElement El, float A)> Known = new();
    private static VisualElement _panel;
    private static float _at;
    private static int _look, _version = 1, _notes;
    private static readonly float[] Looks = { 0, 0.06f, 0.3f };

    internal static void Opened(VisualElement panel) { if (panel == null || MatchMode.Live) return; _panel = panel; _at = Time.realtimeSinceStartup; _look = 0; }

    internal static void Tick(float now)
    {
        if (_version != Theme.Version) { _version = Theme.Version; Known.RemoveAll(k => { try { return k.El.panel == null; } catch { return true; } }); foreach (var (el, a) in Known) Paint(el, a); }
        if (_panel == null || now - _at < Looks[_look]) return;
        try { Find(_panel); } catch (Exception e) { if (_notes++ < 6) Out.Line("shade: " + Settings.FirstLine(e.Message)); _panel = null; return; }
        if (++_look >= Looks.Length) _panel = null;
    }

    private static void Find(VisualElement panel)
    {
        var root = panel.panel?.visualTree;
        if (root == null) return;
        float w = root.worldBound.width, h = root.worldBound.height; int up = 0;
        for (var e = panel; e != null && up++ < 14; e = e.hierarchy.parent)
        {
            See(e, w, h);
            var p = e.hierarchy.parent;
            if (p == null) break;
            for (int i = 0, n = Math.Min(p.hierarchy.childCount, 24); i < n; i++) { var s = p.hierarchy[i]; if (s.Pointer == e.Pointer) continue; See(s, w, h); if (s.hierarchy.childCount is > 0 and < 4) See(s.hierarchy[0], w, h); }
        }
    }

    private static void See(VisualElement e, float w, float h)
    {
        var b = e.worldBound;
        if (!(b.width >= w * 0.9f && b.height >= h * 0.8f) || (e.name ?? "").StartsWith("olr", StringComparison.Ordinal)) return;
        foreach (var (el, _) in Known) if (el.Pointer == e.Pointer) return;
        var c = e.resolvedStyle.backgroundColor;
        if (c.a is < 0.2f or > 0.97f || c.r + c.g + c.b > 0.7f) return;
        if (Known.Count > 12) Known.RemoveAt(0);
        Known.Add((e, c.a)); Paint(e, c.a);
        if (_notes++ < 12) Out.Line($"shade: #{e.name} {string.Join(" ", ClassesOf(e))}: rgba({c.r * 255:0},{c.g * 255:0},{c.b * 255:0},{c.a:0.00})");
    }

    private static List<string> ClassesOf(VisualElement e)
    {
        var o = new List<string>(); var l = new Il2CppSystem.Collections.Generic.List<string>(e.GetClasses());
        for (int i = 0; i < l.Count && i < 6; i++) o.Add("." + l[i]);
        return o;
    }

    private static void Paint(VisualElement e, float a)
    {
        try { if (Theme.Class == null) e.style.backgroundColor = StyleKeyword.Null; else e.style.backgroundColor = Plain(Theme.Now.Neutral[0], a); } catch { }
    }
}
