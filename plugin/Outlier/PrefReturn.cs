using System;
using FM.UI;
using SI.Bindable;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// After 0.34 (Nathan 25 Dec 2026 20:03: "Opening preferences in a save automatically brings you back to tactics.", 20:06 "Only sometimes?"):
// back to the page that was open before Preferences.
//
// FM lays its pages (a player, a club, a report ...) over the main screen last visited (Beneath), and Preferences takes such a page's place.
// So Tactics showed behind it, and was what there was when it closed. Opened over a main screen nothing is lost: hence only sometimes. The page
// is noted while it is open, by where it stands in FM's own history, and opened again from there as FM's list of recent pages does it. Not when
// the player went somewhere else from Preferences: what FM's history stands at once it is gone tells. Log: "prefreturn:".
internal static class PrefReturn
{
    private const string Panel = "PreferencesFMMenuCard";
    private static readonly PrefReturnRule Rule = new();
    private static PanelHistoryManager _history;
    private static VisualElement _panel;
    private static uint _uid, _id, _beneath, _prefs;             // the page and what FM opened it as; the main screen under it; Preferences, where FM's history has it
    private static MarkBook.Page _kept;                          // the open page as a bookmark, where it can be one: if FM's history doesn't bring it back
    private static int _at;
    private static float _noteAt = -1f, _shownAt;
    private static int _notes, _faults;

    private static bool On => _faults < 3 && !MatchMode.Live && !League.BeforeCareer && !MatchLoadFade.Loading && !StartScreen.Up && Settings.On("PreferencesTab");
    private static void Note(string s) { if (_notes++ < 60) Out.Line("prefreturn: " + s); }

    // FM's history has moved (Rail's hook)
    internal static void Turned(PanelHistoryManager history, int at)
    {
        _history = history; _at = at; _noteAt = Time.realtimeSinceStartup + PrefReturnRule.Settled;
        Rule.Moved();
    }

    // Every panel FM opens (Fade's hook)
    internal static void Opened(VisualElement e)
    {
        if (e == null) return;
        float now = Time.realtimeSinceStartup;
        if (e.name == Panel)
        {
            if (!On) { Rule.Reset(); return; }
            _panel = e; _shownAt = now; _prefs = 0; Rule.Opened(now);
            return;
        }
        // a main screen says nothing: FM may announce the one that lay beneath as Preferences closes (Stands tells)
        if (Rule.Waits && Layer(e) is "ReportBody" or "Report") { Note($"#{e.name} was opened from Preferences"); Rule.Other(); }
    }

    // A press on the side list
    internal static void Pressed() { if (Rule.Waits) Rule.Other(); }

    private static string Layer(VisualElement e)
    {
        int up = 0;
        for (var a = e; a != null && up++ < 80; a = a.hierarchy.parent)
        {
            if (_panel != null && a.Pointer == _panel.Pointer) return null;      // a part of Preferences
            if (a.name is "ReportBody" or "Report" or "MenuBody") return a.name;
        }
        return null;
    }

    internal static void Tick(float now)
    {
        if (_faults >= 3) return;
        try { Look(now); }
        catch (Exception x) { _faults++; Rule.Reset(); Note((_faults >= 3 ? "off for this session: " : "fault: ") + Settings.FirstLine(x.Message)); }
    }

    private static void Look(float now)
    {
        if (!On) { if (Rule.Waits) Rule.Reset(); return; }
        if (!Rule.Waits)
        {
            if (_noteAt >= 0f && now >= _noteAt) { _noteAt = -1f; Take(); }
            if (Rule.Page >= 0 && Beneath.Page is { } over && over.name != Panel) Rule.Seen(now);
            return;
        }
        // on the screen a moment after it is announced
        bool shown = _panel != null && (ClubStage.Showing(_panel) || now - _shownAt < 0.3f);
        if (shown && _prefs == 0 && now - _shownAt >= PrefReturnRule.Settled) _prefs = Stands(out _, out _) is { Main: false } p ? p.Uid : 0;
        bool page = !shown && Beneath.Page is { } o && o.name != Panel;
        switch (Rule.Frame(shown, page, now))
        {
            case PrefReturnRule.Do.Return:
                if (ContinueCard.On) { Rule.Other(); return; }
                var at = Stands(out _, out int i);
                if (!PrefReturnRule.Left(at, _beneath, _uid, _prefs)) { Rule.Other(); Note($"not back to page {_uid}: the player went to page {at?.Uid ?? 0}"); return; }
                if (!Back(i)) { Rule.Other(); Anew(now); }
                return;
            case PrefReturnRule.Do.Again: Anew(now); return;
        }
    }

    // The page FM's history stands at, past the pop-ups over it
    private static PrefReturnRule.Entry? Stands(out uint id, out int at)
    {
        id = 0; at = -1;
        var list = _history?.m_history; int n = list?.Count ?? 0;
        for (int i = _at >= 0 && _at < n ? _at : n - 1, most = 12; i >= 0 && most-- > 0; i--)
        {
            var node = list[i]; string layer = node.Layer?.Name;
            if (layer is not ("MenuBody" or "ReportBody" or "Report")) continue;
            id = node.Identifier; at = i;
            return new(node.PanelID, layer == "MenuBody");
        }
        return null;
    }

    private static void Take()
    {
        var here = Stands(out uint id, out int at);
        if (here is not { } e) { Rule.Noted(-1); return; }
        if (e.Main) { _beneath = e.Uid; Rule.Noted(-1); return; }          // it stays open under every page after it
        if (e.Uid == _prefs) { Rule.Noted(-1); return; }
        _uid = e.Uid; _id = id; Rule.Noted(at);
        var list = _history.m_history;                                     // gone through quickly, the main screen was never noted itself
        for (int i = at - 1; i >= 0 && i > at - 60; i--) if (list[i].Layer?.Name == "MenuBody") { _beneath = list[i].PanelID; break; }
    }

    // From FM's history, with the tab and all it was opened for
    private static bool Back(int stands)
    {
        var list = _history?.m_history; int n = list?.Count ?? 0;
        bool Is(int i) => i >= 0 && i < n && list[i].PanelID == _uid && list[i].Identifier == _id;
        int to = Rule.Page;
        if (!Is(to)) { to = -1; for (int i = n - 1; i >= 0 && i >= n - 12; i--) if (Is(i)) { to = i; break; } }
        if (to < 0) { Note($"page {_uid} is no longer in FM's history ({n} entries)"); return false; }
        Note($"back to page {_uid}, {to + 1} of {n} in FM's history (now at {stands + 1})");
        _history.ReturnToPanel(to);
        return true;
    }

    private static void Anew(float now)
    {
        if (_kept == null || _kept.Uid != _uid) { Note($"page {_uid} did not come back"); return; }
        Note($"page {_uid} opened anew");
        MarkPages.Open(_kept, why => { if (why != "") Note("it could not be opened: " + why); }, now);
    }

    // Marks knows the open page as a bookmark a moment after it is up
    internal static void Kept(MarkBook.Page p) { if (!Rule.Waits) _kept = p; }

    internal static void NewSave() { Rule.Reset(); _history = null; _panel = null; _kept = null; _uid = _id = _beneath = _prefs = 0; _noteAt = -1f; }
}
