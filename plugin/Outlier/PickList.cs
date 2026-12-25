using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using Il2CppInterop.Runtime;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// The players' list in the pop-up for picking one (Nathan 25 Dec 2026 20:13: "Add data score to the columns. Highlight when a player is picked in
// another position, coloured per position"). playerselect.py leaves a place for the score in each row, OlrPickScore; the box at the row's end,
// OlrPickThis, says "Pick", or where the player is picked, in FM's words, and takes that position's colour here. FM uses its rows again for
// other players as the list is scrolled or sorted, so each row's name and place are read at every frame, and written only when they change.
internal static class PickList
{
    private sealed class Row { public VisualElement El, Player, Score, This; public TextElement Name; public Label Out; public string Was, Place; public int For = -1; public bool Open; }

    private const string ScoreColumn = "olr-pick-score";
    private static VisualElement _top; private static TextElement _head; private static float _headAt; private static StreamedTable _table; private static readonly List<Row> Rows = new();
    private static League.Template _t; private static string _set = ""; private static int _what, _errors, _notes; private static float _next, _said;

    internal static void Opened(VisualElement card) { Close(); _top = card; _said = Time.realtimeSinceStartup; }
    internal static void Close() { Unsorted(); _top = null; _table = null; _head = null; Rows.Clear(); _t = null; _set = ""; }

    // the position and role being filled, from the graph (PickData)
    internal static void For(League.Template t, string set) { if (t == _t && set == _set) return; _t = t; _set = set; _what++; }

    internal static void Tick(float now)
    {
        if (_top == null || _errors > 3) return;
        try { Look(now); } catch (Exception e) { if (_errors++ < 3) Out.Line("picklist: " + Settings.FirstLine(e.Message)); Rows.Clear(); }
    }

    private static void Look(float now)
    {
        if (_top.panel == null) return;
        if (_table == null || _table.panel == null)
        {
            if (now < _next) return; _next = now + 0.05f; Rows.Clear();
            _table = Find(_top.Q("OlrPickTable", (string)null), 0); if (_table == null) return;
        }
        var box = _table.ListElement?.m_scrollView?.contentContainer; if (box == null) return;
        var rows = TableFill.RowsIn(box); int n = rows.hierarchy.childCount;
        bool all = n == Rows.Count; for (int i = 0; all && i < n; i++) all = rows.hierarchy[i].Pointer == Rows[i].El.Pointer && Rows[i].Name != null && Rows[i].Name.panel != null;
        if (!all && now >= _next)
        {
            _next = now + 0.05f; Rows.Clear();
            for (int i = 0; i < n; i++)
            {
                var e = rows.hierarchy[i]; var player = e.Q("OlrPickPlayer", (string)null);
                Rows.Add(new Row { El = e, Player = player, Score = e.Q("OlrPickScore", (string)null), This = e.Q("OlrPickThis", (string)null), Name = player == null ? null : Words(player, 0) });
            }
        }
        if (_head == null || _head.panel == null) { if (now >= _headAt) { _headAt = now + 0.2f; Head(); } }
        if (_head != null && _head.text != "Data score") _head.text = "Data score";
        Sort(now);
        int scored = 0, elsewhere = 0;
        foreach (var r in Rows)
        {
            if (r.Name == null || r.Name.panel == null) continue;
            string name = Fm.Text(r.Name.text ?? "").Trim();
            if (name != r.Was || r.For != _what) { r.Was = name; r.For = _what; r.Open = true; }
            if (r.Open && r.Score != null) Score(r, name, now);
            if (r.This != null) Place(r);
            if (!r.Open) scored++; if (r.Place != null && PickRule.Line(r.Place) >= 0) elsewhere++;
        }
        if (_said > 0 && now - _said > 3f) { _said = 0; if (_notes++ < 6) Out.Line($"picklist: {Rows.Count} rows, {scored} with their data score settled as {_set}, {elsewhere} picked in a position"); }
    }

    // ---- sorting by the data score (Nathan 25 Dec 2026 22:25, on 0.35: "I can't sort by rec"). FM asks a figure for every player in the list, keeps
    // them in SortData.Values (a row for each player as the list has them, a place in it for each column sorted by) and sorts once all are in
    // (PostSortingDataChanged). It is given another figure for this column (playerselect.py); the scores take their places, and it sorts again.
    private sealed class Source { public IntPtr Item; public string Name; public TypedValue P; }
    private static readonly List<Source> Sources = new();
    private static readonly List<(SI.Bindable.Bindings.Key, SI.Bindable.Bindings.ValueChangedCallback)> Asked = new();
    private static IntPtr _list, _values, _first; private static int _count, _sorted, _sortWhat; private static bool _open; private static float _sortAt; private static int[] _by;

    private static void Sort(float now)
    {
        int at = Place(_table);
        if (at < 0 || _t == null || !League.Ready) { if (_list != IntPtr.Zero) Unsorted(); return; }
        var list = _table.SourceData; int n = list == null ? 0 : Fm.N(list); if (n == 0) return;
        if (list.Pointer != _list || n != _count)
        {
            Unsorted(); _list = list.Pointer; _count = n;
            for (int i = 0; i < n; i++)
            {
                var s = new Source(); Sources.Add(s); s.Item = list[i]?.Pointer ?? IntPtr.Zero; var item = Fm.AsTyped(list[i]); if (item == null) continue;
                Asked.Add(Fm.Request(item, "Player", v => { if (v != null) s.P = v; }));
                Asked.Add(Fm.Request(item, "Player.Name", v => s.Name = Fm.Text(v?.AsString() ?? "").Trim()));
            }
            _open = true;
        }
        var data = _table.m_sortData; var values = data?.Values; int wide = data?._NumColumns_k__BackingField ?? 0;
        if (values == null || at >= wide || values.Length < n * wide || _table.m_receivedSortingData != n) return;      // FM is still asking
        bool over = values.Pointer != _values || values[at]?.Pointer != _first;      // FM has put its own figures there again
        if (!over && _sortWhat == _what && (!_open || now < _sortAt)) return;
        if (over) for (int i = 0; i < n; i++) if ((list[i]?.Pointer ?? IntPtr.Zero) != Sources[i].Item) { Unsorted(); return; }      // other players in the same list
        _sortAt = now + 0.1f; _open = false;
        var by = new int[n];
        for (int i = 0; i < n; i++)
        {
            var s = Sources[i]; if (s.Name == null || s.P == null) { _open = true; by[i] = -1; continue; }
            var m = PickMen.Of(s.Name, () => s.P); int? score = m == null ? -1 : PickMen.Score(m, _t, _set, now);
            if (score == null) _open = true; by[i] = score ?? -1;
        }
        if (!over && _by != null && _sortWhat == _what && by.SequenceEqual(_by)) return;
        for (int i = 0; i < n; i++) values[i * wide + at] = TypedValue.Create(by[i]);
        _values = values.Pointer; _first = values[at]?.Pointer ?? IntPtr.Zero; _by = by; _sortWhat = _what;
        _table.PostSortingDataChanged();
        if (_sorted++ < 6) Out.Line($"picklist: {n} players sorted by data score, {by.Count(x => x >= 0)} have one{(_open ? ", more to come" : "")}");
    }

    // Which of the columns sorted by is ours: 0 the first, 1 the second, -1 none. FM keeps (name, ascending) pairs, a kind of list the interop has no safe
    // wrapper for, so it is read where it lies: the list's array at 10h and its count at 18h, the pairs from 20h on, 16 bytes each
    private static int _sortedAt;
    private static int Place(StreamedTable table)
    {
        if (_sortedAt == 0)
        {
            var field = IL2CPP.GetIl2CppField(Il2CppClassPointerStore<StreamedTable>.NativeClassPtr, "m_sortedColumns");
            _sortedAt = field == IntPtr.Zero ? -1 : (int)IL2CPP.il2cpp_field_get_offset(field);
            if (_sortedAt <= 0) { _sortedAt = -1; Out.Line("picklist: FM's list of sorted columns isn't there, no sorting by data score"); }
        }
        if (_sortedAt < 0) return -1;
        var list = Marshal.ReadIntPtr(table.Pointer, _sortedAt); if (list == IntPtr.Zero) return -1;
        var pairs = Marshal.ReadIntPtr(list, 0x10); int n = Marshal.ReadInt32(list, 0x18); if (pairs == IntPtr.Zero) return -1;
        for (int i = 0; i < n && i < 2; i++)
        {
            var name = Marshal.ReadIntPtr(pairs, 0x20 + i * 16);
            if (name != IntPtr.Zero && IL2CPP.Il2CppStringToManaged(name) == ScoreColumn) return i;
        }
        return -1;
    }

    private static void Unsorted() { Fm.Release(Asked); Sources.Clear(); _list = _values = _first = IntPtr.Zero; _count = 0; _by = null; _open = false; }

    private static StreamedTable Find(VisualElement e, int deep)
    {
        if (e == null || deep > 24) return null;
        if (e.TryCast<StreamedTable>() is { } t) return t.resolvedStyle.display == DisplayStyle.None ? null : t;
        for (int i = 0; i < e.hierarchy.childCount; i++) if (Find(e.hierarchy[i], deep + 1) is { } hit) return hit;
        return null;
    }

    // the name is the row's own text, not one inside FM's face or icon
    private static TextElement Words(VisualElement e, int deep)
    {
        for (int i = 0; i < e.hierarchy.childCount; i++) if (e.hierarchy[i].TryCast<TextElement>() is { } t) return t;
        for (int i = 0; deep < 4 && i < e.hierarchy.childCount; i++) if (Words(e.hierarchy[i], deep + 1) is { } t) return t;
        return null;
    }

    private static void Score(Row r, string name, float now)
    {
        r.Out ??= Made(r.Score);
        if (name == "" || _t == null || !League.Ready) { r.Out.text = ""; return; }
        var m = PickMen.Of(name, () => Fm.Rewrap(Fm.Context(r.Player, "person", out _, true, r.El.hierarchy.parent)));
        int? s = m == null ? null : PickMen.Score(m, _t, _set, now);
        r.Out.text = s is null or < 0 ? "-" : s.Value.ToString(); r.Out.style.color = s is null or < 0 ? KeyFindings.Muted : KeyFindings.Hex(Scale.Band(s.Value));
        r.Open = s == null;
    }

    private static Label Made(VisualElement at) { at.Clear(); var l = KeyFindings.Lbl(at, "", 14f, KeyFindings.Muted, true); l.style.unityTextAlign = TextAnchor.MiddleCenter; return l; }

    private static void Place(Row r)
    {
        string at = Fm.Text(Shown(r.This, 0)).Trim(); if (at == r.Place) return;
        r.Place = at; var s = r.This.style;
        if (PickRule.Line(at) is var line && line < 0)
        {
            s.backgroundColor = StyleKeyword.Null; s.borderTopColor = s.borderRightColor = s.borderBottomColor = s.borderLeftColor = StyleKeyword.Null; return;
        }
        var c = KeyFindings.Hex(PickRule.Colours[line]);
        s.backgroundColor = c; s.borderTopColor = s.borderRightColor = s.borderBottomColor = s.borderLeftColor = Color.Lerp(c, Color.white, 0.35f);
    }

    private static string Shown(VisualElement e, int deep)
    {
        if (deep > 12 || e.resolvedStyle.display == DisplayStyle.None) return "";
        if (e.TryCast<TextElement>() is { } t && !string.IsNullOrEmpty(t.text)) return t.text;
        for (int i = 0; i < e.hierarchy.childCount; i++) if (Shown(e.hierarchy[i], deep + 1) is { Length: > 0 } s) return s;
        return "";
    }

    // FM has no word of its own for the column, and writes the one of the column it was made from ("Rec") again after us
    private static void Head()
    {
        _head = null; var cols = _table.m_columns; if (cols == null) return;
        for (int i = 0; i < cols.Count; i++) if (cols[i]?.ColumnID == ScoreColumn) _head = cols[i].Header?.TextLabel;
    }
}
