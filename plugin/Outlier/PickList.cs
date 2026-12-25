using System;
using System.Collections.Generic;
using SI.Bindable;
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

    private static VisualElement _top; private static StreamedTable _table; private static readonly List<Row> Rows = new();
    private static League.Template _t; private static string _set = ""; private static int _what, _errors, _notes; private static float _next, _said;

    internal static void Opened(VisualElement card) { Close(); _top = card; _said = Time.realtimeSinceStartup; }
    internal static void Close() { _top = null; _table = null; Rows.Clear(); _t = null; _set = ""; }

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
            Head();
        }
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

    // FM has no word of its own for the column
    private static void Head()
    {
        var cols = _table.m_columns; if (cols == null) return;
        for (int i = 0; i < cols.Count; i++)
            if (cols[i]?.ColumnID == "olr-pick-score" && cols[i].Header?.TextLabel is { } l && l.text != "Data score") l.text = "Data score";
    }
}
