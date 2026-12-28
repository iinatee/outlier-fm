using System;
using System.Collections.Generic;
using System.Numerics;
using FM.UI;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;

namespace Outlier;

// The pitch of positions on Edit Search (owner 23 Dec 2026, on 0.15: "Position selection needs to be cleaner. It doesn't load
// properly when "Clear all" is selected and then another position is chosen; the previously picked positions return").
//  * FM's pitch keeps what was pressed in a list of its own and writes all of it to the search with every press. Nothing in FM tells it
//    when the search changed by another way: here its list is made to say what the search says (EditSearchRule.Memory).
//  * How many are picked, and "Clear" for the positions alone, in place of FM's names, which are cut after two of them.
//  * The same names in the condition's field below in short, as FM has them on a player: "D (LC), WB (RL)".
internal static class EditSearchPitch
{
    private const float Again = 0.5f;                            // how often the rows are looked through for the field
    private static Color Plain => Hex(Olr.Text); private static Color Edge => Hex(Olr.EdgeStrong); private static Color EdgeHot => Hex(Olr.Accent);

    private static FMTacticsPanel _panel;
    private static VisualElement _head, _clear;
    private static TextElement _fm;                              // FM's own names of them, unseen
    private static Label _said;
    private static EditSearchRule.Memory _memory;
    private static readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> Handles = new();
    private static readonly List<object> Keep = new();
    private static readonly List<TextElement> Fields = new();
    private static int[] _bits;                                  // FM's bit for each place on the pitch, by its number there
    private static int _mask, _shown, _errors, _lines;            // both for as long as the page is open
    private static bool _heard, _told;
    private static float _soon, _looked, _again;
    private static VisualElement _page;

    // the search has just changed: look at once, and for a moment at every frame
    internal static bool Changed => _soon > 0;

    private static void Log(string s) { if (_lines++ < 12) Out.Line("editsearch: " + s); }

    internal static void Drop() { Clear(); _page = null; _errors = _lines = 0; }

    private static void Clear()
    {
        Fm.Release(Handles);
        try { _head?.Clear(); } catch { }
        Keep.Clear(); Fields.Clear();
        _panel = null; _head = _clear = null; _fm = null; _said = null; _memory = null;
        _mask = 0; _shown = -1; _heard = false; _soon = _looked = 0;
    }

    internal static void Find(VisualElement page)
    {
        _page = page;
        try
        {
            _panel = page.Q("TacticsPanel", (string)null)?.TryCast<FMTacticsPanel>();
            if (_panel == null) return;                          // a search of staff
            _memory = new EditSearchRule.Memory();
            _fm = page.Q("position-text", (string)null)?.TryCast<TextElement>();
            _head = page.Q("OlrPicked", (string)null);
            if (_head != null) Head();
            Handles.Add(Fm.Within(Fm.Scope(_panel, out string found, "Filter"), "Filter.FilterRulePlayerPosition.FilterValuePitchPosition", v =>
            {
                int was = _mask;
                _mask = Mask(v); _heard = true;
                _panel?.EnableInClassList("olr-es-any", None);       // at once: FM lights every place when any will do
                _soon = Time.realtimeSinceStartup + 0.5f;
                if (_mask != 0 && !_told) { _told = true; Log($"positions of the search read: {Fm.Describe(v)} = {(None ? "any" : EditSearchRule.Short(_mask))}"); }
                else if (None && was != 0 && !EditSearchRule.Any(was)) Log($"the search has no position any more ({_mask}), it had {Count(was)}");
            }));
            if (found == "none") Log("the pitch has no search to follow");
        }
        catch (Exception e) { Fail(e); }
    }

    // begun anew a second later, three times at most while the page is open
    private static void Fail(Exception e) { _errors++; Out.Line("editsearch: the pitch: " + Settings.FirstLine(e.Message)); Clear(); _again = Time.realtimeSinceStartup + 1f; }

    private static bool None => EditSearchRule.Any(_mask);       // no position picked: any will do
    private static int Count(int mask) => BitOperations.PopCount((uint)(mask & EditSearchRule.OnPitch));

    private static int Mask(TypedValue v)
    {
        if (v == null) return 0;
        if (Fm.Num(v) is { } n) return (int)(long)n;
        try { var o = v.Get(); return o != null && o.GetIl2CppType().IsEnum ? o.Unbox<int>() : 0; } catch { return 0; }
    }

    internal static void Look(StreamedListView conditions, float now)
    {
        if (_panel == null && _errors is > 0 and < 4 && _page != null && now > _again) Find(_page);
        if (_panel == null) return;
        try
        {
            Follow(now);
            if (_heard && _shown != _mask) { _shown = _mask; Say(); }
            Shorten(conditions, now);
            if (now > _soon) _soon = 0;
        }
        catch (Exception e) { Fail(e); }
    }

    // ---- FM's pitch remembers what the search holds, not what was pressed ----

    private static void Follow(float now)
    {
        var picked = _panel.m_selection;
        var places = _panel.m_positions;
        if (picked == null || places == null) return;
        _bits ??= Bits();
        ulong has = 0, rule = 0;
        for (int i = 0, n = picked.Count; i < n && i < 32; i++) has |= 1UL << picked[i];
        bool any = _mask != 0 && None;
        for (int i = 0; i < _bits.Length && !any; i++) if (_bits[i] != 0 && (_mask & _bits[i]) != 0) rule |= 1UL << i;
        if (rule != has)
            // FM reads the data of each place it remembers: one without any must not be put there, FM closes at the next press
            for (int i = 0; i < _bits.Length; i++)
                if ((rule & ~has & 1UL << i) != 0 && (i >= places.Length || places[i]?.Data == null)) rule &= ~(1UL << i);
        if (_memory.Settle(rule, has, now, any) is not { } want) return;
        int dropped = BitOperations.PopCount(has & ~want), added = BitOperations.PopCount(want & ~has);
        for (int i = 0; i < 64; i++) if (((has ^ want) & 1UL << i) != 0) picked.ToggleWithoutNotify(i);
        if (dropped + added > 0) Log($"the pitch follows the search ({_mask}): {dropped} old positions forgotten, {added} taken over, {picked.Count} now");
    }

    private static int[] Bits()
    {
        var at = new int[32];
        for (int b = 0; b < 17; b++)
        {
            if ((EditSearchRule.OnPitch & 1 << b) == 0) continue;
            int place = (int)FMPositionHelper.PosMaskToPosID((PlayingDataFlags.PositionMask)(1 << b)) - 1;
            if (place >= 0 && place < at.Length) at[place] = 1 << b;
        }
        return at;
    }

    // ---- how many, and "Clear" ----

    private static void Head()
    {
        _head.Clear();
        _said = Lbl(_head, "", 14f, Plain);
        _said.style.whiteSpace = WhiteSpace.NoWrap; _said.style.flexGrow = 1; _said.style.flexShrink = 1;
        _clear = Row(_head);
        var s = _clear.style;
        s.height = 22; s.paddingLeft = 11; s.paddingRight = 11; s.alignItems = Align.Center; s.flexShrink = 0; s.visibility = Visibility.Hidden;
        Border(_clear, 1, Edge); Radius(_clear, 4);
        Lbl(_clear, "Clear", 13f, Plain).style.whiteSpace = WhiteSpace.NoWrap;
        Tip.Hot(_clear, new Color(0, 0, 0, 0), Hex(Olr.Picked), Edge, EdgeHot);
        Slots.Click(_clear, ClearAll, Keep);
    }

    private static void Say()
    {
        if (_said == null) return;
        int n = None ? 0 : Count(_mask);
        _said.text = EditSearchRule.Picked(n);
        _clear.style.visibility = n > 0 ? Visibility.Visible : Visibility.Hidden;
    }

    // The positions alone. All but one leave FM's list without a word and the last is pressed: FM writes "none" to the search as it
    // does when he takes the last one off himself
    private static void ClearAll()
    {
        if (_panel?.m_selection is not { } picked) return;
        Follow(Time.realtimeSinceStartup);
        int n = picked.Count;
        if (n == 0) { Log("Clear pressed, and FM's pitch holds no position"); return; }
        var all = new int[n];
        for (int i = 0; i < n; i++) all[i] = picked[i];
        for (int i = 0; i < n - 1; i++) picked.ToggleWithoutNotify(all[i]);
        _panel.HandleClick(all[n - 1]);
        Log($"Clear pressed above the pitch, {n} were picked");
    }

    // ---- the same in the condition's field ----

    private static void Shorten(StreamedListView conditions, float now)
    {
        if (conditions == null || _fm == null || None || Count(_mask) < 2) return;      // one name is never cut
        string whole = _fm.text, brief = EditSearchRule.Short(_mask);
        if (string.IsNullOrWhiteSpace(whole) || brief == "") return;
        if (now - _looked > (Changed ? 0.1f : Again))
        {
            _looked = now; Fields.Clear();
            var rows = conditions.Query<VisualElement>("dropdown-value-visible", (string)null).ToList();
            for (int i = 0; i < rows.Count; i++) if (Words(rows[i], 0) is { } t) Fields.Add(t);
        }
        foreach (var t in Fields) if (t.text == whole) t.text = brief;
    }

    private static TextElement Words(VisualElement e, int depth)
    {
        if (e.TryCast<TextElement>() is { } t && !string.IsNullOrEmpty(t.text)) return t;
        for (int i = 0; depth < 8 && i < e.hierarchy.childCount; i++) if (Words(e.hierarchy[i], depth + 1) is { } f) return f;
        return null;
    }
}
