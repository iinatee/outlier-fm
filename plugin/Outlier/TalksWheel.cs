using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppInterop.Runtime;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// The scroll wheel over the talks' percentages, years and other numbers (owner 22 Dec 2026 18:51: "Can % and year fields be
// adjustable by scroll wheel, similar to how wage and other fees are?"). FM's money fields take the wheel themselves; these
// are its ordinary drop-downs, which don't. A notch makes the same choice as a click on the next entry of the list does
// (SIDropdown.TriggerSelectionEvent), so FM works the offer out again as always. The wheel turns them the same way round as the
// wage. FM's own step for a drop-down (IncrementSelectedIndex) goes from the last entry back to the first: not used. Which
// fields: WheelRule.cs.
internal static class TalksWheel
{
    private const string On = "olr-neg-wheel";      // the page listens (a mark on the element itself: FM's addresses are used again)
    private const float Every = 0.05f;               // one choice at most every so often: a spun wheel is counted, then made in one go
    private const float Wait = 0.6f;                 // for the list, which FM reads when it is first needed; and for a choice to arrive

    private static EventCallback<WheelEvent> _listen;
    private static Action<WheelEvent> _keep;
    private static SIDropdown _field;
    private static string _shown = "";
    private static int _notches, _aim = -1;
    private static float _from, _made = -10f, _asked;
    private static bool _bad;
    private static int _notes;
    // which way a list's numbers grow, where its entries can't be read: learnt from what a choice did
    private static readonly Dictionary<string, int> Way = new();
    private static (string Unit, double Was, int Notches) _learn;

    private static void Note(string s) { if (_notes++ < 12) Out.Line("wheel: " + s); }

    public static void Listen(VisualElement page)
    {
        if (_bad || page == null || page.ClassListContains(On)) return;
        try
        {
            if (_listen == null)
            {
                _keep = Turned;
                _listen = DelegateSupport.ConvertDelegate<EventCallback<WheelEvent>>(_keep);
            }
            page.RegisterCallback<WheelEvent>(_listen, TrickleDown.TrickleDown);
            page.AddToClassList(On);
        }
        catch (Exception e) { _bad = true; Note("off: " + e.Message); }
    }

    private static void Turned(WheelEvent e)
    {
        try
        {
            float y = e.delta.y;
            if (y == 0) return;
            var at = e.target?.TryCast<VisualElement>();
            if (FieldAt(at) is not { } f) { Shut(e, at, y); return; }
            if (_field == null || _field.Pointer != f.Pointer || Time.realtimeSinceStartup - _made > Wait) { _aim = -1; if (_field == null || _field.Pointer != f.Pointer) _notches = 0; }
            string text = Text(f);
            if (!WheelRule.Number(text, out _, out _) && !WheelRule.Takes(text, Choices(f))) return;
            _field = f; _shown = text;
            if (_notches == 0) _from = Time.realtimeSinceStartup;
            _notches += y > 0 ? 1 : -1;   // the same way round as FM's money fields (FMCombobox raises its value on a positive delta)
            e.StopPropagation();   // the page under the field stays where it is, at the ends of the list too
        }
        catch (Exception x) { _bad = true; Note("off: " + x.Message); }
    }

    // An offer that can only be read is greyed out whole, the list its terms scroll in too, and what is greyed out doesn't get the
    // wheel: clauses below the edge couldn't be reached (owner 28 Dec 2026 23:37). So the list is turned here, by the same step.
    private static void Shut(WheelEvent e, VisualElement at, float y)
    {
        for (int i = 0; at != null && i < 80 && !at.ClassListContains(On); at = at.hierarchy.parent, i++)
        {
            if (at.TryCast<ScrollView>() is not { } list) continue;
            if (list.enabledInHierarchy) return;   // FM turns it itself
            var was = list.scrollOffset;
            float to = WheelRule.Scrolled(was.y, list.contentContainer.layout.height, list.contentViewport.layout.height, y * list.mouseWheelScrollSize);
            if (Math.Abs(to - was.y) < 0.5f) continue;   // all of it is seen, or its end is: the list round it, if there is one
            list.scrollOffset = new Vector2(was.x, to);
            e.StopPropagation();
            return;
        }
    }

    // the closed drop-down field the pointer is on: not one of the buttons in the headings, a lock, or the list inside FM's own
    // money field, which takes the wheel itself
    private static SIDropdown FieldAt(VisualElement at)
    {
        SIDropdown f = null;
        for (int i = 0; at != null && i < 40; at = at.hierarchy.parent, i++)
        {
            if (at.ClassListContains(On)) break;
            if (at.ClassListContains("si-combobox")) return null;
            f ??= at.TryCast<SIDropdown>();
        }
        if (f == null || f.IsOpen || !f.enabledInHierarchy) return null;
        return f.ClassListContains("inputs-combobox-default-default-secondary") ? null : f;
    }

    private static string Text(VisualElement e)
    {
        var t = e.TryCast<TextElement>();
        if (t != null && t.worldBound.width > 1 && OfferFigures.Plain(t.text) is { Length: > 0 } s) return s;
        for (int i = 0; i < e.hierarchy.childCount; i++) if (Text(e.hierarchy[i]) is { Length: > 0 } inner) return inner;
        return "";
    }

    // the list's entries as text, "" for one that can't be read
    private static List<string> Choices(SIDropdown f)
    {
        var all = new List<string>();
        try
        {
            var l = f.m_choices;
            for (int i = 0; l != null && i < l.Count && i < 200; i++) all.Add(Entry(l[i]));
        }
        catch { all.Clear(); }
        return all;
    }

    private static string Entry(TypedValue v)
    {
        try
        {
            var r = v?.Get()?.TryCast<Record>();
            if (r == null) return OfferFigures.Plain(v?.AsString());
            foreach (var kv in r) if (Fm.PropName(kv.Key) is "DisplayValue" or "DisplayString" or "Text") return OfferFigures.Plain(kv.Value?.AsString());
        }
        catch { }
        return "";
    }

    // each frame
    public static void Tick(float now)
    {
        if (_bad || _field == null) return;
        try
        {
            if (_field.panel == null) { Drop(); return; }
            Learn(now);
            if (_notches == 0) { if (now - _made > 5f) Drop(); return; }
            if (now - _made < Every) return;
            int count = _field.ChoicesCount, at = _aim >= 0 ? _aim : _field.SelectedIndex;
            if (_field.ChoicesPending || count == 0 || at < 0 || at >= count)
            {
                if (now - _asked > Wait) { _asked = now; _field.LazyBindChoices(); }
                if (now - _from > Wait) { Note($"no list for \"{_shown}\": {count} entries, {at} chosen"); Drop(); }
                return;
            }
            var choices = Choices(_field);
            WheelRule.Number(_shown, out double was, out string unit);
            int way = WheelRule.Grows(choices);
            bool told = way != 0;
            if (!told) way = Way.TryGetValue(unit, out int w) ? w : 1;
            var f = _field;
            int to = WheelRule.Step(at, count, _notches, way, i => f.DoesChoiceAtIndexHaveASublist(i));
            if (to != at)
            {
                f.TriggerSelectionEvent(to);
                _aim = to; _learn = told ? default : (unit, was, _notches);
                if (_notes < 6) Note($"\"{_shown}\", {_notches} notches: entry {at} to {to} of {count} ({(to < choices.Count && choices[to] != "" ? choices[to] : "its text can't be read")}), {(way > 0 ? "more" : "less")} down the list");
            }
            _notches = 0; _made = now;
            Negotiation.Poke();
        }
        catch (Exception e) { _bad = true; Note("off: " + e.Message); Drop(); }
    }

    // a list whose entries can't be read: did the number go the way the wheel did?
    private static void Learn(float now)
    {
        if (_learn.Notches == 0 || _learn.Unit == null) return;
        if (now - _made > Wait) { _learn = default; return; }
        string s = Text(_field);
        if (s == _shown || !WheelRule.Number(s, out double is_, out string unit) || unit != _learn.Unit || is_ == _learn.Was) return;
        if (is_ > _learn.Was != _learn.Notches > 0) { Way[unit] = Way.TryGetValue(unit, out int w) ? -w : -1; Note($"lists of {(unit == "" ? "numbers" : unit)} start with the most"); }
        _learn = default;
    }

    public static void Drop() { _field = null; _notches = 0; _aim = -1; _learn = default; _shown = ""; }
}
