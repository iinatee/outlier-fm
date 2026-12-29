using System;
using System.Collections.Generic;
using SI.Bindable;
using SI.UI;
using UnityEngine;
using UnityEngine.UIElements;
using Panel = SI.Bindable.Panel;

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

    // FM begins on a panel (PageStay's hook). Every panel can say that FM is to leave the bar and the list alone for it, and sixteen of FM's do. The other windows don't, and FM
    // took them for pages (seen in 0.46.0 and 0.46.1): going on holiday turned both to Fixtures, Preferences over a league's page gave "Competitions", a player's large graph
    // "Squad", and a notice in Team Selection "Arsenal". FM asks once the panel is there, so later than this. What was set here is taken back for a window that is a page this time
    private static readonly HashSet<string> Windows = new();
    private static int _windows;
    internal static void Begins(Panel panel)
    {
        if (_noWindow) return;
        try
        {
            if (panel.PanelID?.Description is not { } d) return;
            string name = panel.name; bool window = TabRule.Window(name, d.layer?.Name, panel.hierarchy.parent?.name);
            if (window == d.DoNotUpdateTabSelections || !window && !Windows.Contains(name)) return;
            d.DoNotUpdateTabSelections = window;
            if (window) Windows.Add(name); else Windows.Remove(name);
            if (_windows++ < 40) Out.Line($"tabs: #{name} is a {(window ? "window: the bar and the list stay with the page under it" : "page of its own this time")}");
        }
        catch (Exception e) { _noWindow = true; Note("a window may change the bar: " + Settings.FirstLine(e.Message)); }
    }

    // After 0.48.0: "Leave Press Conference" opened Messages again, and the bar and the list said Home. FM names the page anew when a panel has closed, and takes the highest one in that
    // panel's own layer or below it (PanelManager.PanelClosed). Press conferences, player talks, team and board meetings are in "Menu", which is above the main screens and below the pages
    // over them, so it found Home under the message it had just opened itself. (In FM both are one tab, "Portal", and nobody sees it.) So the page that is open is held against the one
    // FM named, and named again the way FM does it where they differ.
    private static readonly NamedRule Rule = new();
    private static bool _noName;
    private static float _soon = -1f, _nameAt;
    private static int _named;

    // FM closes a panel (PageStay's hook)
    internal static void Shuts(Panel panel)
    {
        if (_noName) return;
        try { if (panel?.hierarchy.parent is { } layer && Array.IndexOf(PagePicture.Over, layer.name) >= 0) { _soon = Time.realtimeSinceStartup + 1.5f; Beat.Wake(); } }
        catch (Exception e) { _noName = true; Note("the page's name is left to FM: " + Settings.FirstLine(e.Message)); }
    }

    // Every beat for a moment after that, else four times a second
    internal static void Named(GameWorldTabsAndBookmarksModule m, float now)
    {
        bool soon = now < _soon;
        if (_noName || m == null || !soon && now < _nameAt) return;
        _nameAt = now + 0.25f;
        try
        {
            var page = MatchMode.Live || League.BeforeCareer ? null : Beneath.Page?.TryCast<Panel>();
            if (page != null && (HomeTurn.Leaves(page) || PageStay.Has(page) || page.PanelID?.Description is not { DoNotUpdateTabSelections: false })) page = null;
            long open = page?.PanelID.Pointer.ToInt64() ?? 0, named = page == null ? 0 : m.m_currentOpenPanel?.m_value?.Pointer.ToInt64() ?? 0;
            bool calm = open == named || !PagePicture.Shows && !ContinueCard.On && !ProcTime.Up && !PagePicture.Windows(Beneath.Root);
            if (!Rule.Look(open, named, calm, soon, now)) return;
            if (_named++ < 20) Out.Line($"tabs: FM named #{m.m_currentOpenPanel?.m_value?.name} while #{page.name} is open: named again");
            m.OnNewHighestPanelAfterClosing(page);
        }
        catch (Exception e) { _noName = true; Note("the page's name is left to FM: " + Settings.FirstLine(e.Message)); }
    }

    // After 0.49.0: Individual Training, opened by its own tab, left the tab before it lit (Overview, Training Intensity). FM lights a tab when it has found out whose page it is, and
    // for that one it didn't. A page of ours that has stood for a moment gets its own tab lit, by FM's own function for it; twice at most for one opening.
    private static IntPtr _litOf;
    private static float _litAt;
    private static int _lits, _litLooks, _litNotes;
    private static bool _noLit;
    internal static void Lit(Panel page, float now)
    {
        if (_noLit) return;
        try
        {
            if (page?.panel == null || page.PanelID is not { } id) { _litOf = IntPtr.Zero; return; }
            if (page.Pointer != _litOf) { _litOf = page.Pointer; _lits = _litLooks = 0; _litAt = now + 0.35f; return; }
            if (now < _litAt || _lits > 2 || _litLooks > 8) return;
            _litAt = now + 0.35f; _litLooks++;
            var m = Marks.Module; if (Stale || !_ready || m?.m_currentSubtabsList is not { m_builtSubmenus: { } tabs }) return;
            PanelSubtabInfo own = null; int of = 0;
            for (int i = 0; i < tabs.Count; i++)
                if (tabs[i]?.PropertyValue is { } t && (uint)t.PanelUID == id.ID) { own = t; of++; }
            string name = own?.TranslationString ?? "", lit = Rail.LitTab();
            if (of != 1 || name == "" || !TabRule.Other(lit, name)) { if (_lits > 0 && _litNotes++ < 6) Note($"now \"{lit}\" is lit"); if (_lits > 0) _lits = 3; return; }
            if (_lits++ >= 2) { if (_litNotes++ < 6) Note($"\"{lit}\" stays lit on {name}"); return; }
            if (_litNotes++ < 6) Note($"\"{lit}\" is lit on {name} (left alone by FM: {id.Description?.DoNotUpdateTabSelections}, its last: #{m.m_currentOpenPanel?.m_value?.name}): lit anew");
            if (_lits == 2) m.ResetSecondaryTabSelection();
            if (!m.UpdateSecondaryTabSelection(id, own.GetObjectUniqueIDToCheck())) Note($"FM finds no tab for {name}");
        }
        catch (Exception e) { _noLit = true; Note("the lit tab is left to FM: " + Settings.FirstLine(e.Message)); }
    }

    // Individual Training with the bar of a player's page (TabRule.Strayed): Training's own screen lies under it, and FM names the bar for that one as when a page over it has closed.
    // The right tab is lit after that (Lit)
    private static bool _noBack; private static int _backs, _backNotes; private static float _backAt = -1f; private static IntPtr _backOf;
    internal static void Back(Panel page, VisualElement menu, bool player, float now)
    {
        if (_noBack) return;
        try
        {
            if (page?.panel == null) { _backOf = IntPtr.Zero; return; } if (page.Pointer != _backOf) { _backOf = page.Pointer; _backs = 0; _backAt = -1f; }
            string named = Marks.Module?.m_currentOpenPanel?.m_value?.name ?? "";
            if (!TabRule.Strayed(named, player)) { _backAt = -1f; _backs = 0; return; } if (_backs >= 2 || PagePicture.Shows || ContinueCard.On) return;
            if (_backAt < 0) { _backAt = now + 0.05f; return; } if (now < _backAt) return; _backAt = now + 0.6f; _backs++;
            Panel under = null; for (int i = (menu?.hierarchy.childCount ?? 0) - 1; i >= 0 && under == null; i--) if (menu.hierarchy[i] is { name: "TrainingScreen" } e) under = e.TryCast<Panel>();
            if (_backNotes++ < 12) Note($"the bar is #{named}'s on Individual Training: {(under == null ? "Training's screen isn't under it, left alone" : "named for Training")}"); if (under == null) { _backs = 2; return; }
            Marks.Module.OnNewHighestPanelAfterClosing(under); _litOf = IntPtr.Zero;
        }
        catch (Exception e) { _noBack = true; Note("the bar after a player's page is left to FM: " + Settings.FirstLine(e.Message)); }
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

    // How many tabs the open page has for the bar. 0: not known yet
    internal static int Due()
    {
        if (_off || Stale || !_ready || Marks.Module?.m_currentSubtabsList is not { m_builtSubmenus: { } all } list || list.Pointer != _of) return 0;
        int n = 0; for (int i = 0; i < all.Count; i++) if (all[i]?.PropertyValue is { Condition: true }) n++;
        return n;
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
