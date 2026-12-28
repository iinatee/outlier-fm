using System;
using System.Collections.Generic;
using FM.UI;
using HarmonyLib;
using Il2CppInterop.Runtime;
using SI.Bindable;
using SI.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// After 0.34 (owner 25 Dec 2026 20:03: "Opening preferences in a save automatically brings you back to tactics.", 20:06 "Only sometimes?"):
// back to the page that was open before Preferences.
//
// FM lays its pages (a player, a club, a report ...) over the main screen last visited (Beneath), and Preferences takes such a page's place.
// So Tactics showed behind it, and was what there was when it closed. Opened over a main screen nothing is lost: hence only sometimes. The page
// is noted while it is open, by where it stands in FM's own history, and opened again from there as FM's list of recent pages does it. Not when
// the player went somewhere else from Preferences: what FM's history stands at once it is gone tells. Log: "prefreturn:".
//
// After 0.35 (owner 25 Dec 2026, check 12: "It still shows the tactic screen lol. Brings you back when you close but it should never bring you to
// tactics in the first place."): FM has Preferences in the layer of those pages (ReportBody), which holds one page at a time, so the page is closed
// for it. FM's pop-up cards are in a layer above (CardBody) and leave the page alone. While a page lies over the main screen, Preferences is
// one of those (Lay): the page stays where it is, and there is nothing to bring back. What stands above is for when that can't be done.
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

    private const string Guid = "dc59fd18e1eeb6f45ae85c1a3ee5900e", Own = "ReportBody", Above = "CardBody";     // Preferences among FM's pages, and its two layers
    private static PanelID _card;
    private static bool _above, _noCard, _told;
    private static float _seenAt = -10f;                         // when Preferences was last on the screen

    private static bool On => _faults < 3 && !MatchMode.Live && !League.BeforeCareer && !MatchLoadFade.Loading && !StartScreen.Up && Settings.On("PreferencesTab");
    private static void Note(string s) { if (_notes++ < 60) Out.Line("prefreturn: " + s); }

    // After 0.48.0 (seen once: Confirm over the Data Hub ended on Home): FM's Continue button hears of every Confirm that changed a setting, and unless Home is open somewhere below it
    // closes everything and opens Home (ContinueManagerModule.OnPreferencesApplied). FM does so because Preferences took the page's place. Here the page is still there, or comes back.
    // Where nothing is open any more it is FM's way.
    public static void Install(Harmony h) => h.Patch(AccessTools.Method(typeof(ContinueManagerModule), nameof(ContinueManagerModule.OnPreferencesApplied), new[] { typeof(PreferencesAppliedEvent) }), prefix: new HarmonyMethod(typeof(PrefReturn), nameof(AppliedPrefix)));

    private static bool AppliedPrefix(PreferencesAppliedEvent __0)
    {
        try
        {
            if (!On || __0 == null) return true;
            string over = Beneath.Page is { } p && p.name != Panel ? p.name : "", main = Beneath.Main()?.name ?? "";
            if (!PrefReturnRule.Stays(__0.HasChanges, over, main)) return true;
            Note($"a setting was changed and FM would open Home: #{(over != "" ? over : main)} stays");
            return false;
        }
        catch (Exception x) { _faults++; Note("fault at Confirm: " + Settings.FirstLine(x.Message)); return true; }
    }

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
            _panel = e; _shownAt = _seenAt = now; _prefs = 0; _told = false; Rule.Opened(now);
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
        if (_panel != null && ClubStage.Showing(_panel)) _seenAt = now;
        if (!On) { if (Rule.Waits) Rule.Reset(); Under(false, now); return; }
        if (!Rule.Waits)
        {
            if (_noteAt >= 0f && now >= _noteAt) { _noteAt = -1f; Take(); }
            if (Rule.Page >= 0 && Beneath.Page is { } over && over.name != Panel) Rule.Seen(now);
            Under(Rule.Page >= 0, now);
            return;
        }
        // on the screen a moment after it is announced
        bool shown = _panel != null && (ClubStage.Showing(_panel) || now - _shownAt < 0.3f);
        if (shown && _prefs == 0 && now - _shownAt >= PrefReturnRule.Settled) _prefs = Stands(out _, out _) is { Main: false } p && p.Uid != _uid ? p.Uid : 0;
        if (shown && _above && !_told && now - _shownAt > 1f) { _told = true; Note(Beneath.Page is { } b && b.name != Panel ? $"Preferences lies over #{b.name}, which stays" : "Preferences is up, but the page under it is gone"); }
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

    // Preferences as a card over the page (above) or in the page's place, as FM has it. FM reads it as it opens and again as it closes, so never
    // between the two
    private static void Under(bool page, float now)
    {
        try { Lay(page, now); }
        catch (Exception x)
        {
            _noCard = true; Note("Preferences is opened as FM does: " + Settings.FirstLine(x.Message));
            // FM reads what stands there the next time it opens Preferences: its own layer again, whatever was found
            if (_card != null) try { Put(false); } catch (Exception y) { Note("FM's own layer could not be put back: " + Settings.FirstLine(y.Message)); }
        }
    }

    private static void Lay(bool above, float now)
    {
        if (above == _above && (!above || _card != null) || _noCard || !PrefReturnRule.MayLay(_seenAt, now)) return;
        if (_card == null)
        {
            if (!above) { _above = false; return; }
            _card = Card(now, out bool wait);
            if (wait) return;
            if (_card == null) { _noCard = true; Note("Preferences is not among FM's pages as expected: opened as FM does"); return; }
            Note($"FM's entry for Preferences is there after {(now - _askedAt) * 1000:0} ms");
        }
        if (_card.Description.layer?.Name is not (Own or Above)) { _noCard = true; Note($"Preferences is in FM's layer {_card.Description.layer?.Name}: left there"); return; }
        Put(above);
        if (_card.Description.layer?.Name != (above ? Above : Own)) { _noCard = true; Note("the layer of Preferences can't be changed"); }
    }

    // A layer of FM's is a text and nothing else, and GetLayer hands back the very one it is given: ours. Written as FM's collector wants it (Fm.SetValue),
    // and both are kept for the session besides. Until 0.38.0 neither was so: FM cleared the text away and closed on opening Preferences.
    private static PanelLayerSettings.Layer _ownLayer, _aboveLayer;
    private static void Put(bool above)
    {
        _ownLayer ??= PanelLayerSettings.GetLayer(Own); _aboveLayer ??= PanelLayerSettings.GetLayer(Above);
        Fm.SetValue(_card.Description, nameof(PanelID.PanelDescription.layer), above ? _aboveLayer : _ownLayer); _above = above;
    }

    // FM's own entry for Preferences, from the bundle it is in: the same object FM gets when it opens it. Asked for in the way FM itself does, which takes
    // a moment: AssetBundle.Contains and LoadAsset are not in FM's copy of Unity, and the ones made up for the plugin fail (0.36.0, "Method not found")
    private static readonly List<AssetBundleRequest> Asked = new();
    private static float _askedAt = -1f;
    private static PanelID Card(float now, out bool wait)
    {
        wait = false;
        if (_askedAt < 0f)
        {
            _askedAt = now;
            var all = new List<AssetBundle>(); foreach (var b in AssetBundle.GetAllLoadedAssetBundles_Native()) if (b != null) all.Add(b);
            var named = all.FindAll(b => b.name.Contains("panelid", StringComparison.OrdinalIgnoreCase));
            foreach (var b in named.Count > 0 ? named : all) try { if (b.LoadAssetAsync(Guid, Il2CppType.Of<PanelID>()) is { } r) Asked.Add(r); } catch { }      // one of scenes has no assets
            wait = Asked.Count > 0; return null;
        }
        PanelID card = null;
        foreach (var r in Asked)
        {
            if (!r.isDone) { wait = now - _askedAt < 5f; continue; }
            if (r.asset?.TryCast<PanelID>() is { } c && c.name == Panel) { card = c; break; }
        }
        if (card != null) { wait = false; card.hideFlags |= HideFlags.DontUnloadUnusedAsset; }            // or FM may load it anew, in its own layer
        if (!wait) Asked.Clear();
        return card;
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
