using System;
using System.Collections.Generic;
using HarmonyLib;
using SI.Bindable;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// Tactics in a match: Team Shape and Team Instructions stay as they are when the other is opened (Nathan 24 Dec 2026 15:00 on 0.22: "The switch between team shape and
// instructions is really not clean", "In game menus are buggy and stutter when loading between them"; 172 to 206 ms in one frame at every return to Team Shape).
//  * FM's tabs (TabGroup) let go of everything in a tab as it is left, and ask and make it all again on return. FM has a switch of its own against that,
//    KeepVisitedTabsBound, which it uses nowhere on this page: it is on for as long as our page stands on FM's. When FM closes the page it lets go of every tab that
//    is still bound, whether it is on show or not (TabGroup.UnbindFromData).
//  * A tab that is left isn't hidden but stands beside the screen at its own size, as the Data Hub's parts do (HubKeep.cs): hidden, FM's table would lose its size and
//    make its rows again, and all of it would be laid out anew. What is ours over the tab goes and comes with it, in the same frame.
//  * One group of tabs at a time, and only the one it was given (Hold); all of it is taken back with the page (Release).
//  * Staff > Responsibilities is kept the same way (StaffDuties, after 0.36: "jumpy between windows").
// [Views] KeepTabs. Log: "tabkeep:".
internal static class TabKeep
{
    private const float Far = -20000f;
    private static readonly Dictionary<int, VisualElement> Kept = new();          // by the tab's number
    private static readonly HashSet<IntPtr> Path = new();                          // from what is watched up to the tabs
    private static TabGroup _group; private static Action _turned; private static bool _on; private static int _faults, _notes;

    // What is watched stands beside the screen now
    internal static bool Aside { get; private set; }
    internal static readonly StyleTranslate Beside = new(new Translate(Far, 0f)), Home = new(StyleKeyword.Null);
    private static void Note(string s) { if (_notes++ < 24) Out.Line("tabkeep: " + s); }

    public static void Install(Harmony h)
    {
        h.Patch(AccessTools.Method(typeof(TabGroup), nameof(TabGroup.RemoveClosingTab)), prefix: new HarmonyMethod(typeof(TabKeep), nameof(TurnPrefix)), postfix: new HarmonyMethod(typeof(TabKeep), nameof(TurnPostfix)));
        _on = true;
    }

    // The tabs that inside stands in are kept from now on; turned: another tab is open, and Aside says whether inside is on it
    internal static void Hold(VisualElement inside, Action turned)
    {
        if (!_on) return; TabGroup group = null; var path = new HashSet<IntPtr>();
        for (var a = inside; a != null && group == null; a = a.hierarchy.parent) { path.Add(a.Pointer); group = a.TryCast<TabGroup>(); }
        if (group == null) { Note("no tabs found over the page"); return; }
        if (_group != null && _group.Pointer != group.Pointer) Release();
        bool same = _group != null; _group = group; _turned = turned; Path.Clear(); Path.UnionWith(path); Look();
        if (same) return; group.KeepVisitedTabsBound = true; Note("the page's tabs are kept as they are left");
    }

    internal static void Release()
    {
        if (_group is not { } group) return; _group = null; _turned = null; Path.Clear(); Aside = false;
        try
        {
            group.KeepVisitedTabsBound = false; var tabs = group.Tabs;
            foreach (var (i, part) in Kept) { Stand(part, false, 0, 0); if (tabs == null || !tabs.IsVisible(i)) part.style.display = DisplayStyle.None; }      // as FM had left it
        }
        catch (Exception e) { Fault(e); }
        Kept.Clear();
    }

    private static void Look() { bool aside = false; foreach (var k in Kept.Values) aside |= Path.Contains(k.Pointer); Aside = aside; }

    // ---- FM puts the tab away that was open till now, once the other is there -----------------------------------------------------------------------------------------

    private static bool Ours(TabGroup g) => _group != null && g != null && !Closing.Gone && g.Pointer == _group.Pointer;

    private static void TurnPrefix(TabGroup __instance, ref int __state)
    {
        __state = -1; if (!Ours(__instance)) return;
        try { __state = __instance.m_closingTabIndex; } catch (Exception e) { Fault(e); }
    }

    private static void TurnPostfix(TabGroup __instance, int __state)
    {
        if (!Ours(__instance)) return;
        try
        {
            int open = __instance.m_openingTabIndex; bool back = false;
            if (Kept.Remove(open, out var part)) { Stand(part, false, 0, 0); back = true; }
            if (__state >= 0 && __state != open && open >= 0 && __instance.Tabs?.GetElementAt(__state) is { } left && Hidden(left))
            {
                var l = left.layout; float w = l.width, h = l.height; if (!(w > 100 && h > 100)) { l = __instance.Tabs.layout; w = l.width; h = l.height; }
                if (w > 100 && h > 100) { Stand(left, true, w, h); Kept[__state] = left; }
            }
            if (__state < 0 && !back) return;
            Look(); MatchSmooth.From($"tab {__state} to {open}, {(back ? "as it was left" : "made")}"); _turned?.Invoke();
        }
        catch (Exception e) { Fault(e); }
    }

    private static bool Hidden(VisualElement e) { var d = e.style.display; return d.keyword == StyleKeyword.Undefined && d.value == DisplayStyle.None; }
    private static void Stand(VisualElement part, bool away, float w, float h)
    {
        var s = part.style;
        if (!away) { s.position = StyleKeyword.Null; s.left = s.top = s.width = s.height = StyleKeyword.Null; s.translate = Home; return; }
        s.position = Position.Absolute; s.left = s.top = 0f; s.width = w; s.height = h; s.translate = Beside; s.display = DisplayStyle.Flex;       // FM has just hidden it
    }

    private static void Fault(Exception e)
    {
        Out.Line("tabkeep: " + Settings.FirstLine(e.Message)); if (++_faults < 2) return;
        _on = false; if (_faults == 2) { Out.Line("tabkeep: off for this session, FM makes the tabs anew at every change"); Release(); }
    }
}

// How smoothly a menu of the match came: the longest frame in the half second after it was opened, for the log ("smooth:")
internal static class MatchSmooth
{
    private static string _what; private static int _frame, _notes; private static Smooth _s;
    internal static void From(string what) { if (_notes >= 120) return; End(); _what = what; _frame = Beat.Count; _s = new Smooth(); }
    internal static void Tick() { if (_what != null && Beat.Count > _frame && _s.Add(Beat.Delta * 1000)) End(); }
    private static void End() { if (_what == null) return; if (_s.Frames > 0) { _notes++; Out.Line($"smooth: {_what}: {_s.Says}"); } _what = null; }
}
