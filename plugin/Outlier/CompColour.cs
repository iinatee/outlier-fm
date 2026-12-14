using System;
using System.Collections.Generic;
using SI.Bindable;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// A1214-D14 (Gate F3 / S25, Nathan 08:20: keep the competition colour as an at-a-glance indicator). Fixture
// tables whose competition cells FM builds in code (Portal Overview Fixture Schedule tile, Portal > Fixture
// Schedule list) get a 3 px bar in the competition's own colour (comp.PrimaryColor) on the left of each
// Competition cell. Tables: any StreamedTable with a "Competition" column (from TableHeads). Colours are read per
// competition from the table's rows; cells are matched by the competition name they show, every 0.25 s, so
// recycled rows follow scrolling. Logged as "compcolour:".
internal static class CompColour
{
    private sealed class T { public StreamedTable Table; public IntPtr Src; public int Count; }
    private static readonly Dictionary<IntPtr, T> Tables = new();
    private static readonly Dictionary<string, Color> Colours = new();
    private static readonly HashSet<string> Asked = new();
    private static readonly Dictionary<IntPtr, VisualElement> Barred = new();
    private static readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> Handles = new();
    private static float _next;
    private static int _notes;
    private static void Note(string s) { if (_notes++ < 20) Out.Line("compcolour: " + s); }

    public static void Track(StreamedTable st)
    {
        if (st == null || Tables.ContainsKey(st.Pointer)) return;
        if (Tables.Count > 6) Tables.Clear();
        Tables[st.Pointer] = new T { Table = st };
        Note($"fixture table with a Competition column found ({st.layout.width:0} wide)");
    }

    public static void Tick(float now)
    {
        if (Tables.Count == 0 || now < _next) return;
        _next = now + 0.25f;
        List<IntPtr> dead = null;
        foreach (var kv in Tables)
        {
            var t = kv.Value;
            try
            {
                if (t.Table.panel == null) { (dead ??= new()).Add(kv.Key); continue; }
                if (t.Table.resolvedStyle.display == DisplayStyle.None) continue;
                Read(t);
                Paint(t.Table);
            }
            catch (Exception e) { (dead ??= new()).Add(kv.Key); Note("dropped a table: " + e.Message); }
        }
        if (dead != null) foreach (var d in dead) Tables.Remove(d);
    }

    // Each competition's colour, asked once per name, from the table's rows.
    private static void Read(T t)
    {
        Il2CppSystem.Collections.IList src = null;
        try { src = t.Table.TryCast<StreamedListView>()?.SourceData; } catch { }
        int n = Fm.N(src);
        if (src == null || n == 0 || (src.Pointer == t.Src && n == t.Count)) return;
        t.Src = src.Pointer; t.Count = n;
        for (int i = 0; i < Math.Min(n, 150); i++)
        {
            var row = Fm.AsTyped(src[i]);
            if (row == null) continue;
            Handles.Add(Fm.Request(row, "Competition.Name", nv =>
            {
                string name = Dump.Plain(Fm.Describe(nv));
                var o = nv?.Get();
                try { var s = o?.ToString(); if (!string.IsNullOrEmpty(s)) name = Dump.Plain(s); } catch { }
                if (string.IsNullOrEmpty(name) || !Asked.Add(name)) return;
                Handles.Add(Fm.Request(row, "Competition.PrimaryColor", cv =>
                {
                    var c = Kits.Parse(cv, out var raw);
                    if (c == null) { Note($"'{name}': colour unreadable ({raw})"); return; }
                    var col = c.Value; col.a = 1f;
                    Colours[name] = col;
                    Note($"'{name}' -> #{ColorUtility.ToHtmlStringRGB(col)}");
                    _next = 0;
                }));
            }));
        }
        if (Handles.Count > 400) Fm.Release(Handles);
    }

    private static void Paint(VisualElement table)
    {
        if (Colours.Count == 0) return;
        var st = new Stack<(VisualElement, int)>();
        st.Push((table, 0));
        int seen = 0;
        while (st.Count > 0 && seen++ < 4000)
        {
            var (e, d) = st.Pop();
            if (d > 24) continue;
            var te = e.TryCast<TextElement>();
            if (te != null && !(e is Button))
            {
                var host = e.hierarchy.parent;
                if (host == null) continue;
                string txt = Dump.Plain(te.text);
                if (Colours.TryGetValue(txt, out var col))
                {
                    var cur = host.resolvedStyle.borderLeftColor;
                    if (!Barred.ContainsKey(host.Pointer) || Mathf.Abs(cur.r - col.r) + Mathf.Abs(cur.g - col.g) + Mathf.Abs(cur.b - col.b) > 0.01f)
                    {
                        host.style.borderLeftWidth = 3; host.style.borderLeftColor = col; host.style.paddingLeft = 6;
                        Barred[host.Pointer] = host;
                    }
                }
                else if (Barred.Remove(host.Pointer))
                {
                    host.style.borderLeftWidth = StyleKeyword.Null; host.style.borderLeftColor = StyleKeyword.Null; host.style.paddingLeft = StyleKeyword.Null;
                }
                continue;
            }
            for (int i = 0; i < e.hierarchy.childCount; i++) st.Push((e.hierarchy[i], d + 1));
        }
        if (Barred.Count > 2000) Barred.Clear();
    }
}
