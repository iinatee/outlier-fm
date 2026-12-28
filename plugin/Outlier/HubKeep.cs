using System;
using System.Collections.Generic;
using HarmonyLib;
using SI.Bindable;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Outlier;

// 0.19 (Nathan 23 Dec 2026 19:49, on 0.18: "Graphs shouldn't stutter load in when switching between screens"): the Data Hub's parts stay as
// they are when another tab is opened. FM's tab switch lets go of everything in a part as it is left and asks and makes it all again on
// return: 100 to 206 ms in one frame at every change between Team and Player Analytics, and Outlier's graphs up to half a second later.
//  * The switch keeps a bit for each part that is bound (m_boundMask), and passes over a part whose bit is already as it should be. So a
//    part that is left has its bit taken away before FM looks, and one that is opened again has it put back: FM binds and lets go of nothing,
//    and does everything else as ever.
//  * A part that is kept isn't hidden but stands beside the screen at its own size (hidden, FM's lists would lose their size, and with it
//    their graphs). It counts as hidden for everything of Outlier's that looks for the part on show (Away).
//  * When FM closes the Data Hub, the parts that are kept are let go first, the way FM would have.
//  * Team and Player Analytics are made ready beside the screen while the person looks at another part, once the mouse has been still for a
//    moment, so that the first opening is as quick as the next.
// Key Findings is Outlier's own page and goes on as it did.
internal static class HubKeep
{
    private const float Away_ = -20000f, Settle = 1.2f, Between = 0.7f, Rest = 0.35f;
    private static readonly Dictionary<int, VisualElement> Kept = new();          // by the tab's number
    private static readonly HashSet<int> Opened = new();                           // parts that were on show, or made ready, in this Data Hub
    private static VisualElement _switch;
    private static float _since, _moved;
    private static Vector2 _mouse;
    private static bool _on, _ahead;
    private static int _faults, _notes, _backs;
    private static readonly int[] Ready = { 2, 3 };

    private static void Note(string s) { if (_notes++ < 24) Out.Line("hubkeep: " + s); }

    public static void Install(Harmony h)
    {
        h.Patch(AccessTools.Method(typeof(BindableSwitchElement), nameof(BindableSwitchElement.ElementVisibilityChanged)),
            prefix: new HarmonyMethod(typeof(HubKeep), nameof(TurnPrefix)), postfix: new HarmonyMethod(typeof(HubKeep), nameof(TurnPostfix)) { priority = Priority.First });
        h.Patch(AccessTools.Method(typeof(BindableSwitchElement), nameof(BindableSwitchElement.UnbindFromData)), prefix: new HarmonyMethod(typeof(HubKeep), nameof(LeavePrefix)));
        _on = true;
    }

    private static bool Hub(BindableSwitchElement sw) => _switch != null && sw != null && sw.Pointer == _switch.Pointer;

    // A part that stands beside the screen
    internal static bool Away(VisualElement part)
    {
        if (Kept.Count == 0 || part == null) return false;
        var at = part.Pointer;
        foreach (var k in Kept.Values) if (k.Pointer == at) return true;
        return false;
    }

    // The same of anything in one
    internal static bool Within(VisualElement e)
    {
        if (Kept.Count == 0) return false;
        for (var a = e; a != null; a = a.hierarchy.parent)
        {
            if (Away(a)) return true;
            if (_switch != null && a.Pointer == _switch.Pointer) return false;
        }
        return false;
    }

    // How far to the left of its place a part stands
    internal static float Shift(VisualElement part) => Away(part) ? Away_ : 0f;

    // The part being made ready now isn't being opened (Fade's hook on the switch).
    internal static bool Quiet(BindableSwitchElement sw) => _ahead && Hub(sw);

    // The part FM has just shown was kept: it is there as it was left.
    internal static bool Back { get; private set; }

    // ---- FM's switch turns -------------------------------------------------------------------------------------------

    private static void TurnPrefix(BindableSwitchElement __instance, int index, bool isVisible, ref bool __state)
    {
        __state = false;
        if (_switch == null || Closing.Gone || !Hub(__instance)) return;
        Back = false;
        try
        {
            ulong bit = 1UL << index;
            if (isVisible)
            {
                if (!Kept.ContainsKey(index)) return;
                __instance.m_boundMask |= bit;
                __state = true;
                return;
            }
            if (!_on || index is < 1 or > 6 || (__instance.m_boundMask & bit) == 0) return;
            var part = __instance.GetElementAt(index);
            if (part == null || part.panel == null || HubRule.Tab(part.name, index) != index) return;
            if (!_ahead && !(part.layout.height > 100f)) return;    // never on show: FM may put it away
            Kept[index] = part;
            __instance.m_boundMask &= ~bit;
            __state = true;
        }
        catch (Exception e) { Fault(e); }
    }

    private static void TurnPostfix(BindableSwitchElement __instance, int index, bool isVisible, bool __state)
    {
        if (!__state) { if (isVisible && Hub(__instance)) Opened.Add(index); return; }
        try
        {
            if (!Kept.TryGetValue(index, out var part)) return;
            if (isVisible)
            {
                Kept.Remove(index);
                Opened.Add(index);
                Stand(part, false, 0f, 0f);
                Back = true;
                if (_backs++ < 6) Note($"part {index} is back as it was left");
                return;
            }
            var l = part.layout;
            float w = l.width, h = l.height;
            if (!(w > 100f && h > 100f)) { w = __instance.layout.width; h = __instance.layout.height; }
            Stand(part, true, w, h);
        }
        catch (Exception e) { Fault(e); }
    }

    private static void Stand(VisualElement part, bool away, float w, float h)
    {
        var s = part.style;
        if (!away)
        {
            s.position = StyleKeyword.Null; s.left = StyleKeyword.Null; s.top = StyleKeyword.Null; s.width = StyleKeyword.Null; s.height = StyleKeyword.Null;
            s.translate = StyleKeyword.Null;
            return;
        }
        s.position = Position.Absolute; s.left = 0f; s.top = 0f; s.width = w; s.height = h;
        s.translate = new Translate(Away_, 0f);
        s.display = DisplayStyle.Flex;                              // FM has just hidden it
    }

    // FM lets go of the whole switch: of what it shows. What is kept is let go here, as FM would have when it was left.
    private static void LeavePrefix(BindableSwitchElement __instance)
    {
        if (Kept.Count == 0 || Closing.Gone || !Hub(__instance)) return;
        try { LetGo(__instance.TryCast<BindableSwitchElement>()); } catch (Exception e) { Fault(e); }
    }

    // The switch is off the screen, or another has come, and FM never let go of it: were it to come back, a part still kept would stand
    // beside the screen with its bit taken away, and the page would be empty.
    private static void Forget()
    {
        try { if (Kept.Count > 0 && _switch != null) LetGo(_switch.TryCast<BindableSwitchElement>()); } catch (Exception e) { Fault(e); }
        Kept.Clear();
        Opened.Clear();
    }

    // Continue was pressed: FM works everything still bound out again as the day moves, so what isn't on show is let go first
    internal static void DayGoes()
    {
        if (Kept.Count == 0) return;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        int n = Kept.Count;
        Forget();
        Note($"{n} parts let go for a Continue in {clock.Elapsed.TotalMilliseconds:0} ms");
    }

    private static void LetGo(BindableSwitchElement sw)
    {
        var all = new List<KeyValuePair<int, VisualElement>>(Kept);
        Kept.Clear();
        Opened.Clear();
        foreach (var (index, part) in all)
        {
            try
            {
                part.style.display = DisplayStyle.None;
                Stand(part, false, 0f, 0f);
                sw.m_boundMask |= 1UL << index;
                sw.Unbind(index);
            }
            catch (Exception e) { Fault(e); }
        }
    }

    // ---- each frame --------------------------------------------------------------------------------------------------

    internal static void Frame()
    {
        if (!_on) return;
        var sw = Expand.DataHubSwitch;
        if (sw == null || sw.panel == null)
        {
            // off the screen: FM lets go of it by itself, or brings it back as it is
            if (_switch != null && _switch.panel == null && sw == null) { Forget(); _switch = null; }
            _since = 0f;
            return;
        }
        if (_switch == null || _switch.Pointer != sw.Pointer) { Forget(); _switch = sw; _since = 0f; int open = Expand.TabOnScreen(); if (open >= 0) Opened.Add(open); }
        if (Opened.Contains(Ready[0]) && Opened.Contains(Ready[1]) || !Settings.On("GraphOrder")) return;
        float now = Time.realtimeSinceStartup;
        if (!sw.areAncestorsAndSelfDisplayed || Expand.TileOpen || CompStats.HubOn || MatchMode.Live || ContinueCard.On || ProcTime.Up) { _since = 0f; return; }
        if (_since == 0f) _since = now + Settle;
        var m = Mouse.current;
        if (m != null)
        {
            var at = m.position.ReadValue();
            if ((at - _mouse).sqrMagnitude > 4f || m.leftButton.isPressed || _turned || m.scroll.ReadValue().y != 0f) { _mouse = at; _moved = now; }
            _turned = false;
        }
        if (now < _since || now - _moved < Rest || Fade.Busy) return;
        _since = now + Between;
        foreach (int i in Ready) if (!Opened.Contains(i)) { Ahead(sw, i); return; }
    }

    // The wheel says a notch in one frame only: heard in the frames between two beats as well, while a part is to be made ahead
    private static bool _turned;
    internal static bool Listens => _since > 0f && !_turned;
    internal static void Listen() { if (Mouse.current is { } m && m.scroll.ReadValue().y != 0f) _turned = true; }

    private static void Ahead(VisualElement hub, int index)
    {
        Opened.Add(index);
        var sw = hub.TryCast<BindableSwitchElement>();
        if (sw == null || sw.IsVisible(index)) return;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        _ahead = true;
        try
        {
            sw.AddVisible(index);
            sw.RemoveVisible(index);
            // the height it will have: the head is another on some parts (HubHeader)
            if (Kept.TryGetValue(index, out var part) && HubHeader.Slim)
                part.style.height = hub.layout.height + HubHeader.High(Expand.TabOnScreen()) - HubHeader.High(index);
            Note($"part {index} made ready beside the screen in {clock.Elapsed.TotalMilliseconds:0} ms");
        }
        catch (Exception e) { Fault(e); }
        finally { _ahead = false; }
    }

    private static void Fault(Exception e)
    {
        if (_faults++ < 3) Out.Line("hubkeep: " + Settings.FirstLine(e.Message));
        if (_faults != 3) return;
        _on = false;                                                // nothing more is kept; what is comes back when it is opened, or goes with the page
        Out.Line("hubkeep: off for this session, FM makes the Data Hub's parts anew at every change");
    }
}
