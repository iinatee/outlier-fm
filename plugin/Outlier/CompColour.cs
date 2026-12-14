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
        _next = now + 0.3f;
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
        // 0.7.50 (B3x: only 'Eredivisie' and 'KNVB Beker' resolved; UCL cells read "UEFA Champions League League
        // Phase" and the Portal tile shows short names "ED"/"UCL"): every row registers its competition's Name,
        // ShortName and the fixture's StageName (and "Name StageName") against the competition colour; cells
        // also match by prefix on a known name.
        for (int i = 0; i < Math.Min(n, 150); i++)
        {
            var row = Fm.AsTyped(src[i]);
            if (row == null) continue;
            var names = new List<string>();
            Color? col = null;
            bool logged = false;
            string nameS = null, stageS = null;
            // Called on every answer: whatever has arrived is registered once the colour is known (a path FM
            // doesn't have never answers, so nothing waits for all four).
            void Finish()
            {
                if (col == null || names.Count == 0) return;
                foreach (var nm in names) if (!Colours.ContainsKey(nm)) { Colours[nm] = col.Value; _next = 0; }
                if (nameS != null && stageS != null && stageS != nameS)
                {
                    var combo = nameS + " " + stageS;
                    if (!Colours.ContainsKey(combo)) Colours[combo] = col.Value;
                }
                if (!logged && Asked.Add(names[0])) { logged = true; Note($"{names[0]} -> #{ColorUtility.ToHtmlStringRGB(col.Value)}"); }
            }
            string Str(SI.Core.TypedValue v)
            {
                string x = null;
                try { x = v?.Get()?.ToString(); } catch { }
                if (string.IsNullOrEmpty(x)) x = Fm.Describe(v);
                x = Dump.Plain(x ?? "");
                return x == "null" ? "" : x;
            }
            Handles.Add(Fm.Request(row, "Competition.Name", v => { var x = Str(v); if (x.Length > 0) { names.Insert(0, x); nameS = x; } Finish(); }));
            Handles.Add(Fm.Request(row, "Competition.ShortName", v => { var x = Str(v); if (x.Length > 0) names.Add(x); Finish(); }));
            Handles.Add(Fm.Request(row, "StageName", v => { var x = Str(v); if (x.Length > 0) { names.Add(x); stageS = x; } Finish(); }));
            Handles.Add(Fm.Request(row, "Competition.PrimaryColor", v => { var c = Kits.Parse(v, out _); if (c != null) { var cc = c.Value; cc.a = 1f; col = cc; } Finish(); }));
        }
        if (Handles.Count > 400) Fm.Release(Handles);
    }

    private static bool Prefix(string txt, out Color col)
    {
        col = default;
        int best = 0;
        foreach (var kv in Colours)
            if (kv.Key.Length >= 6 && kv.Key.Length > best && txt.StartsWith(kv.Key, StringComparison.Ordinal)) { best = kv.Key.Length; col = kv.Value; }
        return best > 0;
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
                if (Colours.TryGetValue(txt, out var col) || txt.Length >= 6 && Prefix(txt, out col))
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
