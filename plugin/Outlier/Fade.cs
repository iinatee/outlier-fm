using System;
using System.Collections.Generic;
using FM.UI;
using HarmonyLib;
using SI.Bindable;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// Smooth transitions throughout (Nathan 13 Dec 21:53: "I like the smoothness of the player pop up - can
// that be implemented in transitions throughout").
//
// The same short fade-in the hover card uses (opacity 0 -> 1, eased out) on:
//  * every screen, popup and dialog FM opens (FMNavigationManager.OnPanelOpened),
//  * FM's cards (BaseCardTemplateImpl, via Expand's hooks),
//  * large tab and content switches when they show a new page (BindableSwitchElement.ElementVisibilityChanged),
//  * Outlier's own screens when they mount.
// Only opacity is touched, never layout. A fade never starts on an element that already has an inline
// opacity (Outlier's tile view and the hover card veil set their own), and stops at once, leaving the
// element alone, if anything else changes the opacity while it runs.
internal static class Fade
{
    private sealed class Run { public VisualElement El; public float Start, Dur; public float Last, From; }

    private static readonly List<Run> Runs = new();
    private const int MaxRuns = 16;
    private const float MinW = 560f, MinH = 180f;
    private static int _notes, _panels, _tabs, _cards;
    private static float _sumAt;

    public static void Install(Harmony h)
    {
        h.Patch(AccessTools.Method(typeof(FMNavigationManager), nameof(FMNavigationManager.OnPanelOpened)),
            postfix: new HarmonyMethod(typeof(Fade), nameof(PanelPostfix)));
        h.Patch(AccessTools.Method(typeof(BindableSwitchElement), nameof(BindableSwitchElement.ElementVisibilityChanged)),
            postfix: new HarmonyMethod(typeof(Fade), nameof(SwitchPostfix)));
        Out.Line("fade: smooth fade-in on screens, popups, cards and tab pages");
    }

    private static void PanelPostfix(VisualElement element)
    {
        try { ProcTime.Opened(element); } catch { }
        // A1214-L16: the Continue/Processing card is shown at once (a fade from 0 there only delays the first look,
        // and FM may stall frames while it processes, holding the card faint).
        bool proc = false;
        try { proc = ProcTime.Contains(element); } catch { }
        try { if (!proc && In(element, 0.16f)) _panels++; } catch { }
        try { Finance.Look(element); } catch { }
        try { NavGeo.Opened(element); } catch { }
        try { Slots.Watch(element); } catch { }
    }

    private static void SwitchPostfix(BindableSwitchElement __instance, int index, bool isVisible)
    {
        if (!isVisible) return;
        try
        {
            if (index >= 0 && index < __instance.hierarchy.childCount)
            {
                var pg = __instance.hierarchy[index];
                var pr = __instance.layout;
                if (pg != null && (float.IsNaN(pr.height) || pr.height >= 150)) Slots.Watch(pg);
            }
        }
        catch { }
        try
        {
            var r = __instance.layout;
            if (float.IsNaN(r.width) || r.width < MinW || r.height < MinH) return;   // rows, badges, small bits: no fade
            if (index < 0 || index >= __instance.hierarchy.childCount) return;
            // Only a real page change: the first page a switch shows comes with its screen's own fade, and
            // FM re-announces the visible page on rebinds, which must not flicker.
            var key = __instance.Pointer;
            bool known = Shown.TryGetValue(key, out var was);
            if (Shown.Count > 400) Shown.Clear();
            Shown[key] = index;
            if (!known || was == index) return;
            if (In(__instance.hierarchy[index], 0.14f)) _tabs++;
        }
        catch { }
    }

    private static readonly Dictionary<IntPtr, int> Shown = new();
    private static readonly HashSet<IntPtr> CardsSeen = new();

    public static void Card(VisualElement card)
    {
        try
        {
            if (card == null || !CardsSeen.Add(card.Pointer)) return;   // FM's second hook call for the same card
            if (CardsSeen.Count > 300) { CardsSeen.Clear(); CardsSeen.Add(card.Pointer); }
            if (In(card, 0.14f)) _cards++;
        }
        catch { }
    }

    // Something of ours is about to set this element's opacity itself: stop any fade on it first.
    public static void Cancel(VisualElement el)
    {
        if (el == null) return;
        for (int i = Runs.Count - 1; i >= 0; i--) if (Runs[i].El.Pointer == el.Pointer) Runs.RemoveAt(i);
    }

    // Start a fade-in. False when the element is unsuitable or already has an opacity of its own.
    public static bool In(VisualElement el, float dur, float from = 0f)
    {
        if (el == null) return false;
        if (el.style.opacity.keyword != StyleKeyword.Null) return false;
        if (el.name != null && (el.name == "olr-tip" || el.name.StartsWith("olr-fin-marker"))) return false;
        foreach (var r in Runs) if (r.El.Pointer == el.Pointer) return false;
        if (Runs.Count >= MaxRuns) return false;
        from = Mathf.Clamp01(from);
        el.style.opacity = from;
        Runs.Add(new Run { El = el, Start = Time.realtimeSinceStartup, Dur = dur, Last = from, From = from });
        return true;
    }

    public static void Tick()
    {
        if (Runs.Count == 0) { Summary(); return; }
        float now = Time.realtimeSinceStartup;
        for (int i = Runs.Count - 1; i >= 0; i--)
        {
            var r = Runs[i];
            try
            {
                var s = r.El.style.opacity;
                // Someone else set the opacity (the tile view hiding FM's card, the hover veil): hands off.
                if (s.keyword != StyleKeyword.Undefined || Mathf.Abs(s.value - r.Last) > 0.001f)
                {
                    Runs.RemoveAt(i);
                    continue;
                }
                float t = Mathf.Clamp01((now - r.Start) / r.Dur);
                if (t >= 1f || r.El.panel == null)
                {
                    r.El.style.opacity = new StyleFloat(StyleKeyword.Null);
                    Runs.RemoveAt(i);
                    continue;
                }
                float e = r.From + (1f - r.From) * (1f - (1f - t) * (1f - t) * (1f - t));   // ease out
                r.El.style.opacity = e;
                r.Last = e;
            }
            catch { Runs.RemoveAt(i); }
        }
    }

    private static void Summary()
    {
        float now = Time.realtimeSinceStartup;
        if (now < _sumAt || _panels + _tabs + _cards == 0 || _notes >= 12) return;
        _sumAt = now + 120f;
        _notes++;
        Out.Line($"fade: {_panels} screens/popups, {_tabs} tab pages, {_cards} cards faded in so far");
    }
}
