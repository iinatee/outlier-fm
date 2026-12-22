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
    private sealed class Run
    {
        public VisualElement El; public float Start, Dur; public float Last, From;
        // 0.8.0 (WTS idea 1, settle gate): held at From until laid out and still, then faded
        public bool Settling; public int Still; public float[] Prev; public float Sig = float.NaN;
        // 0.10.13: held at From until Ready says so, or for Cap seconds at most
        public Func<bool> Ready; public float Cap;
    }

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
        // A1214-L17 (Nathan 14:20: the hover card's fade "applied to other suitable areas", never slowing anything):
        // FM shows every tooltip, dropdown list, cascading/context menu and small hover card through one class,
        // SI.UI.FloatingElement (Tooltip.Visuals holds one as s_floatingElement). Its Show/Hide are hooked.
        int n = 0;
        foreach (var m in typeof(SI.UI.FloatingElement).GetMethods(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.DeclaredOnly))
        {
            try
            {
                if (m.Name == "Show") { h.Patch(m, prefix: new HarmonyMethod(typeof(Fade), nameof(FloatPre)), postfix: new HarmonyMethod(typeof(Fade), nameof(FloatPost))); n++; }
                else if (m.Name == "Hide") { h.Patch(m, postfix: new HarmonyMethod(typeof(Fade), nameof(FloatHide))); n++; }
            }
            catch (Exception e) { Out.Line($"fade: could not hook FloatingElement.{m.Name}: {e.Message}"); }
        }
        Out.Line($"fade: smooth fade-in on screens, popups, cards and tab pages; floating elements hooked ({n} Show/Hide)");
    }

    // ---- floating elements (A1214-L17) ----
    private const float FloatDur = 0.11f, ReshowGap = 0.3f, MinFloatH = 40f;
    private static readonly Dictionary<IntPtr, float> FloatLast = new();   // root -> last show/hide time
    private static readonly Dictionary<string, int> Kinds = new();
    private static readonly HashSet<IntPtr> FloatRuns = new();
    private static int _floatNotes;

    private static void FloatPre(SI.UI.FloatingElement __instance, out bool __state)
    {
        __state = false;
        try { __state = __instance.IsVisible; } catch { }
    }

    private static void FloatHide(SI.UI.FloatingElement __instance)
    {
        try { var r = __instance.Root; if (r != null) { FloatLast[r.Pointer] = Time.realtimeSinceStartup; } } catch { }
    }

    private static void FloatPost(SI.UI.FloatingElement __instance, bool __state)
    {
        try
        {
            var root = __instance.Root;
            if (root == null) return;
            float now = Time.realtimeSinceStartup;
            string kind = KindOf(__instance, root);
            bool recent = FloatLast.TryGetValue(root.Pointer, out var last) && now - last < ReshowGap;
            FloatLast[root.Pointer] = now;
            if (FloatLast.Count > 300) FloatLast.Clear();
            string skip = __state ? "already shown" : recent ? "re-shown within 0.3 s" : Time.unscaledDeltaTime > 0.05f ? "frame over 50 ms"
                : kind == "excluded" ? "excluded" : null;
            if (skip == null && In(root, FloatDur)) { FloatRuns.Add(root.Pointer); Count(kind); }
            else Count(kind + " skipped (" + (skip ?? "own opacity") + ")");
        }
        catch { }
    }

    private static string KindOf(SI.UI.FloatingElement f, VisualElement root)
    {
        var sb = new System.Text.StringBuilder();
        void Add(VisualElement e, int d)
        {
            if (e == null || d > 3 || sb.Length > 600) return;
            sb.Append(' ').Append(e.name).Append(' ').Append(Fm.Cls(e));
            try { var l = new Il2CppSystem.Collections.Generic.List<string>(e.GetClasses()); for (int k = 0; k < l.Count; k++) sb.Append(' ').Append(l[k]); } catch { }
            for (int i = 0; i < e.hierarchy.childCount && i < 6; i++) Add(e.hierarchy[i], d + 1);
        }
        try { Add(root, 0); } catch { }
        string s = sb.ToString().ToLowerInvariant();
        if (s.Contains("processingcard") || s.Contains("olr-proc") || s.Contains("loading") || s.Contains("matchview") || s.Contains("match-engine")) return "excluded";
        try { var tf = Tooltip.Visuals.s_floatingElement; if (tf != null && tf.Pointer == f.Pointer) return "tooltip"; } catch { }
        if (s.Contains("tooltip")) return "tooltip";
        if (s.Contains("cascading")) return "menu";
        if (s.Contains("context")) return "context menu";
        if (s.Contains("dropdown")) return "dropdown";
        return "popup";
    }

    private static void Count(string kind)
    {
        Kinds[kind] = Kinds.TryGetValue(kind, out var k) ? k + 1 : 1;
        if (_floatNotes < 12 && Kinds[kind] == 1) { _floatNotes++; Out.Line($"fade: first floating {kind}"); }
    }

    private static void PanelPostfix(VisualElement element)
    {
        try { ProcTime.Opened(element); } catch { }
        try { ScreenTime.Opened(element, "screen"); } catch { }   // 0.7.64: background reads pause, the fill is timed
        // A1214-L16: the Continue/Processing card is shown at once (a fade from 0 there only delays the first look,
        // and FM may stall frames while it processes, holding the card faint).
        bool proc = false;
        try { proc = ProcTime.Contains(element); } catch { }
        try { if (!proc) CompPage.Opened(element); } catch { }   // 0.10.14: Portal > Competitions' columns are held until they are filled
        // 0.10.13: the contract and transfer pages are held until they are complete (Negotiation.Opened), then fade in once
        // 0.10.15: a club's page and its history: held until Outlier's is in its place
        bool club = false;
        try { club = !proc && (ClubPage.Opened(element) || ClubHistory.Opened(element)); } catch { }
        try { if (!proc && !club && (Negotiation.Opened(element) || In(element, 0.16f))) _panels++; } catch { }
        try { if (Settings.On("Finances")) Finance.Look(element); } catch { }   // 0.8.0: outlier.cfg
        try { Slots.Watch(element); } catch { }
    }

    private static void SwitchPostfix(BindableSwitchElement __instance, int index, bool isVisible)
    {
        try { Picker.OnSwitch(__instance, index, isVisible); } catch { }
        if (!isVisible) return;
        try { if (__instance.name == "IsFMC") ClubPage.Switched(__instance); } catch { }   // 0.10.17: Club > Overview
        try { TransferHistory.Turned(__instance); } catch { }   // 0.10.14: FM's transfer history, before it is drawn
        try { RecruitData.Turned(__instance); } catch { }   // 0.10.15: Player Database, its data list
        try { if (Negotiation.Turned(__instance, index)) return; } catch { }   // 0.10.13: the talks' next page is held until it is complete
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
            try { ScreenTime.Opened(__instance.hierarchy[index], "tab page"); } catch { }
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

    // The element and every ancestor: the player hover card fades itself (Hover's veil); a floating fade on its
    // frame would double it.
    public static void CancelUp(VisualElement el)
    {
        for (var a = el; a != null; a = a.hierarchy.parent)
            for (int i = Runs.Count - 1; i >= 0; i--)
                if (Runs[i].El.Pointer == a.Pointer) { Runs[i].El.style.opacity = new StyleFloat(StyleKeyword.Null); FloatRuns.Remove(a.Pointer); Runs.RemoveAt(i); }
    }

    // Something of ours is about to set this element's opacity itself: stop any fade on it first.
    public static void Cancel(VisualElement el)
    {
        if (el == null) return;
        for (int i = Runs.Count - 1; i >= 0; i--) if (Runs[i].El.Pointer == el.Pointer) Runs.RemoveAt(i);
    }

    // 0.8.0: Transitions off in outlier.cfg: no fade starts (callers then show at once, as when Fade has no room)
    public static bool Enabled = true;

    // ---- reveal when ready (0.8.0, WTS idea 1) ----
    // For Outlier's own panels: the panel stays at its starting opacity until it is laid out and has kept the same place,
    // size and children's sizes for one whole frame (measured on two frames in a row), then fades in. So a panel that
    // FM's layout or its own build is still moving or growing is never seen moving. The hold is capped at SettleCap
    // (the panel then fades in anyway, and one line says so). FM's own screens, cards and pop-ups don't wait (In).
    private const float SettleCap = 0.25f;
    private static int _settled, _capped, _capNotes;
    private static float _heldSum;

    public static bool Reveal(VisualElement el, float dur, float from = 0f) => In(el, dur, from, true);

    // ---- hold until complete (0.10.13) ----
    // A page whose parts come at different moments (FM's own, then Outlier's) stays out of sight until ready() is true, for
    // cap seconds at most, then fades in once. Its opacity always comes back: when it is ready, when ready() fails, at the
    // cap, and when FM takes the page away. With Transitions off it is held all the same (the page would build up in view)
    // and shown at once. False when the element is unsuitable: nothing is held then.
    public static bool Hold(VisualElement el, Func<bool> ready, float cap, float dur)
    {
        if (el == null || ready == null || el.style.opacity.keyword != StyleKeyword.Null || Runs.Count >= MaxRuns) return false;
        foreach (var r in Runs) if (r.El.Pointer == el.Pointer) return false;
        el.style.opacity = 0f;
        Runs.Add(new Run { El = el, Start = Time.realtimeSinceStartup, Dur = Enabled ? dur : 0.001f, Last = 0f, From = 0f, Ready = ready, Cap = cap });
        return true;
    }

    // 0.10.14: the same for a floating element FM has just shown (a menu). It may have a fade of its own by now, from this
    // showing or the last one: that run becomes the hold.
    public static bool HoldFloat(VisualElement root, Func<bool> ready, float cap, float dur)
    {
        if (root == null || ready == null) return false;
        foreach (var r in Runs)
        {
            if (r.El.Pointer != root.Pointer) continue;
            FloatRuns.Remove(root.Pointer);
            r.Start = Time.realtimeSinceStartup; r.Dur = Enabled ? dur : 0.001f; r.From = r.Last = 0f; r.Settling = false; r.Ready = ready; r.Cap = cap;
            root.style.opacity = 0f;
            return true;
        }
        return Hold(root, ready, cap, dur);
    }

    public static bool Holding(VisualElement el)
    {
        if (el != null) foreach (var r in Runs) if (r.Ready != null && r.El.Pointer == el.Pointer) return true;
        return false;
    }

    // Start a fade-in. False when the element is unsuitable or already has an opacity of its own.
    public static bool In(VisualElement el, float dur, float from = 0f) => In(el, dur, from, false);

    private static bool In(VisualElement el, float dur, float from, bool settle)
    {
        if (el == null || !Enabled) return false;
        if (el.style.opacity.keyword != StyleKeyword.Null) return false;
        if (el.name != null && (el.name == "olr-tip" || el.name.StartsWith("olr-fin-marker"))) return false;
        foreach (var r in Runs) if (r.El.Pointer == el.Pointer) return false;
        if (Runs.Count >= MaxRuns) return false;
        from = Mathf.Clamp01(from);
        el.style.opacity = from;
        Runs.Add(new Run { El = el, Start = Time.realtimeSinceStartup, Dur = dur, Last = from, From = from, Settling = settle });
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
                // A1214-L17: a floating element under 40 px tall (a hint, a badge tooltip) shows at once.
                if (FloatRuns.Contains(r.El.Pointer))
                {
                    var lh = r.El.layout.height;
                    if (!float.IsNaN(lh) && lh > 0 && lh < MinFloatH) { r.El.style.opacity = new StyleFloat(StyleKeyword.Null); FloatRuns.Remove(r.El.Pointer); Runs.RemoveAt(i); continue; }
                }
                if (r.Ready != null)
                {
                    if (r.El.panel != null && Guards.HoldStep(r.Ready, now - r.Start, r.Cap)) continue;
                    r.Ready = null; r.Start = now;
                }
                if (r.Settling)
                {
                    if (r.El.panel == null) { r.El.style.opacity = new StyleFloat(StyleKeyword.Null); Runs.RemoveAt(i); continue; }
                    if (!Settled(r, now)) continue;   // still held at From
                }
                float t = Mathf.Clamp01((now - r.Start) / r.Dur);
                if (t >= 1f || r.El.panel == null)
                {
                    FloatRuns.Remove(r.El.Pointer);
                    r.El.style.opacity = new StyleFloat(StyleKeyword.Null);
                    Runs.RemoveAt(i);
                    continue;
                }
                float e = r.From + (1f - r.From) * (1f - (1f - t) * (1f - t) * (1f - t));   // ease out
                r.El.style.opacity = e;
                r.Last = e;
            }
            catch
            {
                // whatever failed, the element is never left out of sight
                Runs.RemoveAt(i);
                try { r.El.style.opacity = new StyleFloat(StyleKeyword.Null); } catch { }
            }
        }
    }

    // One frame of the hold: true once the panel may fade (its clock then starts from now).
    private static bool Settled(Run r, float now)
    {
        var rect = r.El.worldBound;
        var box = new[] { rect.x, rect.y, rect.width, rect.height };
        // the children's sizes: a panel that keeps its box while its content still grows is not still yet (the first 8:
        // each is two calls into the game, about 4 us each, for every held panel every frame)
        float sig = r.El.hierarchy.childCount;
        int n = Math.Min(r.El.hierarchy.childCount, 8);
        for (int k = 0; k < n; k++)
        {
            var l = r.El.hierarchy[k].layout;
            if (!float.IsNaN(l.width) && !float.IsNaN(l.height)) sig += l.width * 0.001f + l.height;
        }
        float held = now - r.Start;
        bool go = Guards.SettleStep(r.Prev, r.Sig, box, sig, ref r.Still, held, SettleCap, out string why);
        r.Prev = box;
        r.Sig = sig;
        if (!go) return false;
        if (why == "still") _settled++;
        else
        {
            _capped++;
            if (_capNotes++ < 5) Out.Line($"fade: #{r.El.name} {why.Substring(5)} after {SettleCap * 1000:0} ms; faded in anyway");
        }
        _heldSum += held;
        r.Settling = false;
        r.Start = now;
        return true;
    }

    private static void Summary()
    {
        float now = Time.realtimeSinceStartup;
        if (now < _sumAt || _panels + _tabs + _cards + Kinds.Count == 0 || _notes >= 5) return;   // 0.7.64: 5 (was 12; log budget)
        _sumAt = now + 60f;
        _notes++;
        int held = _settled + _capped;
        Out.Line($"fade: {_panels} screens/popups, {_tabs} tab pages, {_cards} cards faded in so far; floating: " + (Kinds.Count == 0 ? "none" : string.Join(", ", System.Linq.Enumerable.Select(Kinds, kv => kv.Key + " " + kv.Value)))
            + (held == 0 ? "" : $"; Outlier panels held until still: {held} ({_heldSum * 1000 / held:0} ms on average, {_capped} hit the {SettleCap * 1000:0} ms cap)"));
    }
}
