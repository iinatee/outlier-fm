using System;
using System.Collections.Generic;
using FM.UI;
using HarmonyLib;
using Il2CppInterop.Runtime;
using SI.Bindable;
using UnityEngine;

namespace Outlier;

// 0.10.4: FM's Back button and the Data Hub (run 0.10.0, 21 Dec).
//  * Leaving an opened tile through the top bar, then Back, showed the Portal with FM's pop-up: FM's card, hidden under
//    Outlier's view, was still in FM's page history between the Data Hub and the new page. It is taken out of the
//    history once FM has entered the new page, which leaves what FM has when the card was closed first.
//  * FM opens the Data Hub on Key Findings, also on Back: the tab it was left on is selected again.
internal static class BackTo
{
    private static int _left = -1, _notes;
    private static float _returnedAt = -1f;

    public static void Install(Harmony h)
    {
        void Patch(string method, string pre, string post)
        {
            try
            {
                h.Patch(AccessTools.Method(typeof(PanelHistoryManager), method),
                    prefix: pre == null ? null : new HarmonyMethod(typeof(BackTo), pre), postfix: post == null ? null : new HarmonyMethod(typeof(BackTo), post));
            }
            catch (Exception e) { Out.Line($"back: could not watch FM's page history ({method}): {Settings.FirstLine(e.Message)}"); }
        }
        Patch(nameof(PanelHistoryManager.OnPanelOpening), nameof(OpeningPrefix), nameof(OpeningPostfix));
        Patch(nameof(PanelHistoryManager.ReturnToPanel), nameof(ReturnPrefix), null);
    }

    private static void Note(string s) { if (_notes++ < 40) Out.Line("back: " + s); }

    // The tab a Data Hub that just came on is to show, or -1. Asked once a Data Hub.
    internal static int TakeTab(float now)
    {
        int t = BackRule.TabFor(_left, _returnedAt, now);
        _left = -1;
        _returnedAt = -1f;
        return t;
    }

    // Where FM's history says it is. Its field is a small FM structure that the interop reads at a wrong place (0.10.12 in
    // the owner's game: "at 539370624 of 11", so nothing was tidied), so it is read in place. Just after a page is entered the
    // number has to be the last entry's: a place in memory that holds anything else is not used.
    private static unsafe int* IndexAt(PanelHistoryManager m, int expected)
    {
        IntPtr f = IL2CPP.GetIl2CppField(Il2CppClassPointerStore<PanelHistoryManager>.NativeClassPtr, "m_current");
        if (f == IntPtr.Zero || m.Pointer == IntPtr.Zero) return null;
        int* at = (int*)(m.Pointer + (int)IL2CPP.il2cpp_field_get_offset(f));
        return *at == expected ? at : at[2] == expected ? at + 2 : null;   // the number first, or after the structure's one reference
    }

    private static void ReturnPrefix(PanelHistoryManager __instance, int __0) { _returnedAt = Time.realtimeSinceStartup; PagePicture.Returns(__instance, __0); }

    // After 0.40: a Data Hub that comes under its picture is to show the tab the picture is of
    internal static void Want(int tab) { _left = tab; _returnedAt = Time.realtimeSinceStartup; }

    private static void OpeningPrefix(PanelHistoryManager __instance, out int __state)
    {
        __state = -1;
        try
        {
            RecruitPages.Moved(); TrainingPages.Moved(); PlannerPages.Moved();
            int tab = CompStats.HubOn ? CompStats.HubTab : Expand.TabOnScreen();
            if (tab >= 0) _left = tab;
            if (Expand.TileOpen) __state = __instance.m_history.Count;
        }
        catch { }
    }

    private static unsafe void OpeningPostfix(PanelHistoryManager __instance, int __state)
    {
        if (__state < 0) return;
        try
        {
            var list = __instance.m_history;
            int n = list.Count;
            if (n != __state + 1) return;   // no page entered (a menu, a tooltip)
            int* index = IndexAt(__instance, n - 1);
            int current = index == null ? -1 : *index;
            var layers = new List<string>(n);
            for (int i = 0; i < n; i++) layers.Add(i < n - 3 ? "" : list[i].Layer.Name);
            int at = BackRule.CardAt(layers, true, current);
            if (at < 0) { Note($"a page opened over an opened tile; the history is left as it is (end: {string.Join(", ", layers.GetRange(Math.Max(0, n - 3), Math.Min(3, n)))}; at {(index == null ? "an unknown place" : current.ToString())} of {n})"); return; }
            list.RemoveAt(at);
            *index = current - 1;
            __instance.OnHistoryIndexChanged(current - 1);   // FM's own names for Back and Forward
            Note($"FM's card taken out of the page history ({n} entries to {list.Count}, now at {*index})");
        }
        catch (Exception e) { Note("the page history could not be tidied: " + Settings.FirstLine(e.Message)); }
    }
}
