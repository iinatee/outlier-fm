using System;
using SI.Bindable;
using SI.UI;
using UnityEngine;

namespace Outlier;

// 0.21.3: the tabs in the top bar are those of the open page. FM puts a page's tabs up only once every one of them has its answers
// (GameWorldTabsAndBookmarksModule.SetNewSubtabsList, PanelSubtabsList.AreAllSubtabsReady); until then the page before keeps its tabs
// there, for good when an answer never comes (0.21: Finances with the tabs of Tactics, Squad with none). The cause is mended in
// navigation.py (NEVER). This is the second line: wrong tabs are not shown, the log says what is missing, and FM fills the list again.
internal static class TabLists
{
    private static IntPtr _of;
    private static float _since;
    private static int _asked, _put, _notes;
    private static bool _off, _ready, _noWindow;

    // The bar has another page's tabs (Rail.LoneTab hides them)
    internal static bool Stale { get; private set; }

    private static void Note(string s) { if (_notes++ < 20) Out.Line("tabs: " + s); }

    // FM begins on a panel (PageStay's hook). Every panel can say that FM is to leave the tabs alone for it, and sixteen of FM's do; the window for going on holiday doesn't: FM
    // has it among the calendar's pages, so opened from Career it turned the bar and the list to Fixtures (seen in 0.46.1). FM asks once the panel is there, so later than this
    internal static void Begins(Panel panel)
    {
        if (_noWindow) return;
        try
        {
            if (!TabRule.Window(panel.name) || panel.PanelID?.Description is not { } d || d.DoNotUpdateTabSelections) return;
            d.DoNotUpdateTabSelections = true;
            Note($"#{panel.name} is a window: the bar and the list stay with the page under it");
        }
        catch (Exception e) { _noWindow = true; Note("a window may change the bar: " + Settings.FirstLine(e.Message)); }
    }

    internal static void Look(GameWorldTabsAndBookmarksModule m, float now)
    {
        if (_off) return;
        try
        {
            var list = m == null ? null : m.m_currentSubtabsList;
            if (list == null || list.m_builtSubmenus == null) { Stale = false; _of = IntPtr.Zero; return; }
            if (list.Pointer != _of) { _of = list.Pointer; _since = now; _asked = _put = 0; _ready = false; }
            bool ready = list.AreAllSubtabsReady();
            if (_ready && !ready) { _since = now; _asked = 0; }          // FM fills it anew: the wait begins again
            _ready = ready;
            bool shown = m.m_currentSecondaryTabsList?.m_value is { } up && up.Pointer == list.m_builtSubmenus.Pointer;
            string name = list.m_keyName ?? "";
            var next = TabRule.Next(ready, shown, now - _since, _asked, _put, name.StartsWith("Olr", StringComparison.Ordinal));
            Stale = !shown && !ready;
            if (next == TabRule.Do.Show) { Note($"{name}: all there after {now - _since:0.0} s, not in the bar: put there"); _put++; m.OnSubtabListChanged(); }
            if (next == TabRule.Do.AskAgain)
            {
                Note($"{name}: not all there after {now - _since:0.0} s ({Missing(list)}); FM fills the list again");
                _asked++;
                list.RebuildSubtabsList();
            }
        }
        catch (Exception e) { _off = true; Stale = false; Note("not looked after any more: " + Settings.FirstLine(e.Message)); }
    }

    // Which tabs wait, and for what
    private static string Missing(PanelSubtabsList list)
    {
        string s = "";
        for (int i = 0; i < list.m_builtSubmenus.Count; i++)
        {
            var head = list.m_builtSubmenus[i];
            s += Lacks(head?.PropertyValue, $"{i + 1}");
            if (head?.ChildList == null || head.PropertyValue == null || !head.PropertyValue.Condition) continue;
            for (int k = 0; k < head.ChildList.Count; k++) s += Lacks(head.ChildList[k]?.PropertyValue, $"{i + 1}.{k + 1}");
        }
        return s == "" ? "none waits by itself" : s.Substring(2);
    }

    private static string Lacks(PanelSubtabInfo tab, string at)
    {
        if (tab == null || tab.IsReady()) return "";
        string what = !tab.AreConditionsResolved() ? "a condition" : !tab.IsObjectUniqueIDResolved() ? "its club, team or person" : !tab.m_translationCompleted ? "its name" : "its action";
        return $", tab {at} waits for {what}";
    }
}
