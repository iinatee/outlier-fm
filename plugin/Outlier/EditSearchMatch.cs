using System;
using System.Collections.Generic;
using System.Linq;
using SI.Bindable;
using SI.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// FM's "Match 2 / 4" on Edit Search (owner 1 Jan 2027, on 0.56.0, of "Match -2 / 0": "This occurs somehow - in the base game too. Can you
// fix it."). FM's number goes down with every attribute that is taken away and up with every one that comes: of "2 / 4" with all four
// gone "-2 / 0" is left, and the next one ticked has "-1 / 1", which asks nothing of a player. Here:
//  * with no attribute there is nothing to match, and no "Match" is shown
//  * its number is never under 1. Started from nothing it is all of them, else 1. It is set as if that line of it had been pressed
// Where the attributes stand in groups (EditSearchGroups) the number is theirs to set, and FM's drop-down is out of sight. What is pressed
// in it is pressed here for both. Players and staff, in any language
internal static class EditSearchMatch
{
    private static VisualElement _box;
    private static SIDropdown _drop;
    private static StreamedListView _list;
    private static bool _hidden, _none, _gaveUp;
    private static int _tries, _lines;
    private static float _next, _odd = -1f;

    internal static VisualElement Box => _box;
    internal static bool There => _drop != null;
    private static void Log(string s) { if (_lines++ < 12) EditSearch.Tell("match: " + s); }

    internal static void Begin(VisualElement page, StreamedListView attributes)
    {
        _box = page.Q("OlrAttributes", (string)null)?.Q("match-attributes-dropdown", (string)null); _drop = _box == null ? null : EditSearch.First(_box, 0);
        _list = attributes; _hidden = _none = _gaveUp = false; _tries = _lines = 0; _next = 0; _odd = -1f;
    }

    internal static void Drop() { try { if (_hidden && _box != null) _box.style.visibility = StyleKeyword.Null; } catch { } _hidden = false; _box = null; _drop = null; _list = null; }

    // "2 / 4" as it stands there
    internal static (int Need, int Of)? Says => _drop == null ? null : AttributeGroups.MatchOf(Words(_drop));
    // or the figure of what is picked
    internal static int? Picked { get { try { return _drop?.SelectedValue is { } v ? SearchRules.Match(v) : null; } catch { return null; } } }

    internal static string Words(VisualElement e)
    {
        string s = "";
        void In(VisualElement a, int depth) { if (a.TryCast<TextElement>() is { } t && !string.IsNullOrWhiteSpace(t.text)) s += (s == "" ? "" : " ") + Fm.Text(t.text); for (int i = 0; depth < 14 && i < a.hierarchy.childCount; i++) In(a.hierarchy[i], depth + 1); }
        In(e, 0);
        return s;
    }

    // As if the line with that number had been pressed. tries: how often it was asked for before. counts: whether a line's "of 4" is how many
    // there are now. false: FM has no such line yet, it is asked for its list; null: FM is still at it
    internal static bool? Press(int want, int tries, Func<int, bool> counts)
    {
        if (_drop.ChoicesPending) return null;
        var l = _drop.ChoicesCount > 0 ? _drop.m_choices : null; int at = -1;
        for (int i = 0; l != null && i < l.Count && at < 0; i++) if (SearchRules.Match(l[i]) == want && (tries > 2 || AttributeGroups.MatchOf(SearchRules.Words(l[i])) is not { } m || counts(m.Of))) at = i;
        if (at < 0)
        {
            // FM makes the list as it is opened, and may have one from before an attribute came
            if (tries == 3) Log($"FM has no {want}: " + (l == null ? "no list" : string.Join(", ", Enumerable.Range(0, Math.Min(l.Count, 4)).Select(i => Fm.Describe(l[i])))));
            _drop.LazyBindChoices();
            return false;
        }
        if (tries < 4) { _drop.TriggerSelectionEvent(at); return true; }
        // as a line under a heading of Add Condition is pressed (EditSearch.Pick)
        _drop.UpdateDropdownSelectionBinding(SIDropdown.GetChoiceSelectionValue(l[at])); _drop.m_hasPendingSelectionEvents = true; _drop.ProcessSelectionEvents();
        return true;
    }

    // Ten times a second, where FM's own "Match" is the one that counts
    internal static void Look(float now)
    {
        if (_drop == null) return;
        if (EditSearchGroups.On) { _hidden = false; _none = Fm.N(_list.SourceData) == 0; _tries = 0; return; }
        try
        {
            if (_list.panel == null || _list.SourceData is not { } list) return;
            int n = Fm.N(list); var says = Says;
            bool none = n == 0 || says is { Of: 0, Need: <= 0 }, hide = none || says is { Need: < 1 } && !_gaveUp;      // none: there, but none of them is ticked
            if (hide != _hidden) { _hidden = hide; _box.style.visibility = hide ? Visibility.Hidden : StyleKeyword.Null; }
            if (none) { if (n == 0) _none = true; _tries = 0; _odd = -1f; _gaveUp = false; return; }
            if (says is not { } m || AttributeGroups.Mended(m.Need, m.Of, _none) is not { } want)
            {
                if (_tries > 0) Log($"FM's is {says?.Need} of {says?.Of} now");
                if (says is { Need: > 0 }) _none = false;
                _tries = 0; _odd = -1f; _gaveUp = false; return;
            }
            if (_odd < 0f) { _odd = now; Log($"FM has {m.Need} of {m.Of}: {want} is asked for"); }
            if (_gaveUp || now < _next || m.Of != n && now - _odd < 0.6f) return;      // its words come after its list
            if (_tries > 8) { _gaveUp = true; Log($"FM's stays at {m.Need} of {m.Of}"); return; }
            if (Press(want, _tries, of => of == m.Of) is not { } done) return;
            _tries++; _next = now + (done ? 0.5f : 0.25f);
        }
        catch (Exception e) { Log("left as it is: " + Settings.FirstLine(e.Message)); _drop = null; }
    }
}
