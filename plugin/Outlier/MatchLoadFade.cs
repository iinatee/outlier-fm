using System;
using System.Collections.Generic;
using System.Text;
using HarmonyLib;
using SI.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// A1214-L23 (Nathan 19:56: "Have the match day loading screen fade out rather than getting smaller and disappearing
// instantly"). FM animates panels through SI.UI.PanelAnimator (tracks of opacity / translate / scale per target).
// When the match loading panel (LoadMatchProgressPanel; Look's backdrop .olr-mload-bg inside it) plays its HIDE
// animation: FM's scale steps on it are skipped (no shrink), its hide runs 0.25 s, and the panel's content fades
// 1 -> 0 over those 0.25 s (ease in-out), with picking ignored so the live match screen underneath takes input.
// FM removes the panel when its animation completes, as before. Every Play is logged (first 25) so the route is
// visible in the log: "mload:".
internal static class MatchLoadFade
{
    private static VisualElement _root;
    private static float _start;
    private const float Dur = 0.25f;
    private static readonly List<VisualElement> Parts = new();
    private static int _notes;

    public static void Install(Harmony h)
    {
        try
        {
            h.Patch(AccessTools.Method(typeof(PanelAnimator), nameof(PanelAnimator.Play)),
                postfix: new HarmonyMethod(typeof(MatchLoadFade), nameof(PlayPostfix)));
            h.Patch(AccessTools.Method(typeof(PanelAnimator), "SetScale"),
                prefix: new HarmonyMethod(typeof(MatchLoadFade), nameof(ScalePrefix)));
            Out.Line("mload: watching FM's panel animations (match loading box fades out instead of shrinking)");
        }
        catch (Exception e) { Out.Line("mload: could not hook FM's panel animator: " + e.Message); }
    }

    private static bool IsMatchLoading(VisualElement root)
    {
        if (root == null) return false;
        for (var a = root; a != null; a = a.hierarchy.parent)
            if ((a.name ?? "").Contains("LoadMatchProgress")) return true;
        try { if (root.Q("LoadMatchProgressPanel", (string)null) != null) return true; } catch { }
        try { if (root.Q(null, "olr-mload-bg") != null) return true; } catch { }
        return false;
    }

    private static void PlayPostfix(PanelAnimator __instance, PanelAnimationDirection direction)
    {
        try
        {
            var root = __instance.m_root;
            bool ml = IsMatchLoading(root);
            if (_notes < 25)
            {
                _notes++;
                var sb = new StringBuilder($"mload: play {direction} on #{root?.name} [{(root == null ? "" : Fm.Cls(root))}] {__instance.m_durationMs} ms{(ml ? " = MATCH LOADING" : "")}; tracks:");
                try
                {
                    var tr = __instance.m_animation?.m_tracks;
                    if (tr != null)
                        for (int i = 0; i < tr.Count; i++)
                        {
                            var t = tr[i];
                            sb.Append($" [{Join(t.m_targetNames)}|{Join(t.m_targetClasses)} op {t.Opacity.HasValue} tr {t.Translate.HasValue} sc {t.Scale.HasValue}]");
                        }
                }
                catch (Exception e) { sb.Append(" (tracks unreadable: " + e.Message + ")"); }
                Out.Line(sb.ToString());
            }
            if (!ml || direction != PanelAnimationDirection.Hide) return;
            if (Time.unscaledDeltaTime > 0.05f) { Out.Line("mload: hide on a slow frame: FM's own close kept"); return; }
            int ms = __instance.m_durationMs;
            if (ms < (int)(Dur * 1000)) __instance.m_durationMs = (int)(Dur * 1000);
            _root = root; _start = Time.realtimeSinceStartup;
            Parts.Clear();
            for (int i = 0; i < root.hierarchy.childCount; i++) Parts.Add(root.hierarchy[i]);
            root.pickingMode = PickingMode.Ignore;
            foreach (var p in Parts) { p.pickingMode = PickingMode.Ignore; }
            Out.Line($"mload: match loading box fades out over {Dur * 1000:0} ms (FM's hide was {ms} ms, now {__instance.m_durationMs} ms; shrink skipped)");
        }
        catch (Exception e) { Out.Line("mload: " + e.Message); }
    }

    private static string Join(Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStringArray l)
    {
        if (l == null) return "";
        var sb = new StringBuilder();
        try { for (int i = 0; i < l.Length; i++) { if (i > 0) sb.Append(','); sb.Append(l[i]); } } catch { }
        return sb.ToString();
    }

    // FM's scale step: skipped on the match loading box while it fades out (no shrink).
    private static bool ScalePrefix(VisualElement __0)
    {
        if (_root == null || __0 == null) return true;
        for (var a = __0; a != null; a = a.hierarchy.parent)
            if (a.Pointer == _root.Pointer) { try { __0.style.scale = new StyleScale(StyleKeyword.Null); } catch { } return false; }
        return true;
    }

    public static void Tick(float now)
    {
        if (_root == null) return;
        float t = Mathf.Clamp01((now - _start) / Dur);
        if (_root.panel == null || t >= 1f)
        {
            Out.Line($"mload: fade {(_root.panel == null ? "ended by FM removing the box" : "complete")} after {(now - _start) * 1000:0} ms");
            if (_root.panel != null) foreach (var p in Parts) { try { p.style.opacity = 0f; } catch { } }
            _root = null; Parts.Clear();
            return;
        }
        float e = t < 0.5f ? 2f * t * t : 1f - Mathf.Pow(-2f * t + 2f, 2f) / 2f;   // ease in-out
        foreach (var p in Parts) { try { p.style.opacity = 1f - e; } catch { } }
    }
}
