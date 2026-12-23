using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using FM.UI;
using Il2CppInterop.Runtime;
using SI.Bindable;
using UnityEngine.UIElements;
using Cursor = UnityEngine.UIElements.Cursor;

namespace Outlier;

// 0.13 (Nathan 23 Dec 04:45: "anything clickable needs to have the mouse hover cursor").
//
// UI Toolkit shows the cursor of the one element under the mouse; nothing is passed down from the button around it. FM gives
// its hand to the button and to some of the words in it, so over a picture, a plain word or a box lying on a button the arrow
// came back. Here: when the mouse comes onto another element (one listener on each panel's root, nothing each frame), the
// nearest thing above it that takes a click is looked for, and the element gets FM's own hand class. The class sets the cursor
// and nothing else, and stays, so an element is only styled again the first time. No style rules of Outlier's.
internal static class Hand
{
    private const string FmHand = "sitext-hover-cursor", Ours = "olr-hand", TileButton = "layout-tile-interaction-button";
    private const int Up = 40;
    private const int FailLimit = 5;

    private static readonly List<object> Keep = new();
    private static readonly HashSet<IntPtr> Heard = new();
    private static int _failed;
    private static Cursor _hand;            // FM's hand itself, for Outlier's menus outside FM's styles
    private static bool _noHand;

    // From Census.Seen, once for each panel
    internal static void Watch(VisualElement root)
    {
        if (root == null || !Settings.On("HandCursor") || !Heard.Add(root.Pointer)) return;
        try
        {
            Action<PointerOverEvent> over = e =>
            {
                if (_failed >= FailLimit) return;
                long t0 = Stopwatch.GetTimestamp();
                BlackBox.In("hand");
                try { Over(e.target?.TryCast<VisualElement>()); }
                catch (Exception x) { if (++_failed is 1 or FailLimit) Out.Line($"hand: {Settings.FirstLine(x.Message)}{(_failed == FailLimit ? "; off for this session" : "")}"); }
                BlackBox.Done();
                Timed((Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency);
            };
            var d = DelegateSupport.ConvertDelegate<EventCallback<PointerOverEvent>>(over);
            Keep.Add(over); Keep.Add(d);
            root.RegisterCallback<PointerOverEvent>(d, TrickleDown.TrickleDown);
            Out.Line($"hand: watching #{root.name}");
        }
        catch (Exception e) { Out.Line("hand: not on this panel: " + Settings.FirstLine(e.Message)); }
    }

    // What it costs, twice a session: after 200 elements and after 2,000
    private static int _looks;
    private static double _ms, _worst;
    private static void Timed(double ms)
    {
        _ms += ms; if (ms > _worst) _worst = ms;
        if (++_looks is 200 or 2000) Out.Line(string.Create(CultureInfo.InvariantCulture, $"hand: {_looks} elements under the mouse, {_ms / _looks:0.000} ms each, {_worst:0.00} ms at most"));
    }

    private static void Over(VisualElement at)
    {
        if (at == null) return;
        bool ours = at.ClassListContains(Ours);
        var taker = at.enabledInHierarchy ? Taker(at) : null;
        if (taker == null)
        {
            // a row FM uses again for something else
            if (ours) { at.RemoveFromClassList(Ours); at.RemoveFromClassList(FmHand); at.style.cursor = new StyleCursor(StyleKeyword.Null); }
            return;
        }
        if (ours) return;
        if (HandRule.Outside(Top(taker)))
        {
            if (_hand == null) return;
            at.style.cursor = new StyleCursor(_hand);
            at.AddToClassList(Ours);
            return;
        }
        if (_hand == null) Learn(taker);
        if (at.ClassListContains(FmHand) || at.Pointer == taker.Pointer) return;      // FM's own rules have it
        at.AddToClassList(FmHand); at.AddToClassList(Ours);
    }

    private static VisualElement Taker(VisualElement at)
    {
        int n = 0;
        for (var a = at; a != null && n < Up; a = a.hierarchy.parent, n++)
        {
            var e = a;
            var role = HandRule.Of(e.ClassListContains, () => Idle(e));
            if (role == HandRule.Role.Clicks) return e;
            if (role == HandRule.Role.Current) return null;
        }
        return null;
    }

    // FM's tiles are one button from edge to edge, also those that open nothing; and its right-click menus listen like a button.
    private static bool Idle(VisualElement e)
    {
        if (e.name == TileButton && e.TryCast<SIButton>() is { } b)
        {
            var on = b.Events;
            return on == null || on.Count == 0 && (on.m_bytes == null || on.m_bytes.Length < 2);
        }
        return e.TryCast<PluginContextMenuBindings>() is { } m && m.MouseButton != MouseButton.LeftMouse;
    }

    private static string Top(VisualElement e)
    {
        var a = e;
        for (int n = 0; n < 200; n++)
        {
            var up = a.hierarchy.parent;
            if (up == null) return null;
            if (up.hierarchy.parent == null) return a.name;
            a = up;
        }
        return null;
    }

    // ---- FM's hand, for what lies outside FM's styles ---------------------------------------------------------------------

    // From the first button of FM's the mouse meets: the cursor its styles gave it. Read once.
    private static void Learn(VisualElement taker)
    {
        if (_noHand || !taker.ClassListContains("HasSIClickable")) return;
        _noHand = true;                      // whatever happens in here happens once
        var c = taker.m_Style?.cursor;
        if (c == null || c.texture == null) { _noHand = ++_tries >= 20; return; }
        _hand = c;
        Out.Line("hand: FM's hand read");
    }
    private static int _tries;
}
