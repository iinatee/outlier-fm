using System;
using System.Collections.Generic;
using System.Diagnostics;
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
    private sealed class T
    {
        public StreamedTable Table; public IntPtr Src; public int Count; public uint Ver, HierVer; public float CollectAt; public bool Stale;
        public List<(VisualElement Text, VisualElement Host)> Cells;
        // 0.7.65 (B63 compcolour 21.5 ms and B64 26.2 ms in one frame on the Portal: every row's six asks went out
        // at once): the rows are asked a few a frame, within ReadMs. Next = the next row to ask (-1: all asked).
        public int Next = -1, Rows, StageVer = -1;
        public readonly Dictionary<string, int> First = new();                  // competition name -> first row showing it
        public readonly HashSet<string> ColourAsked = new();                    // names whose colour this table asked
        public readonly HashSet<(string Name, string Stage)> StageSeen = new(); // stage names seen with their competition
        public bool Work;                                                       // an answer came in: look again next frame
    }
    private static bool _force, _reading;
    private static readonly Dictionary<IntPtr, T> Tables = new();
    private static readonly Dictionary<string, Color> Colours = new();
    private static readonly Dictionary<string, Color> RowColour = new();   // competition name -> colour of a row's own competition
    private static int _rowVer, _asks, _asksSeen;
    private static float _lastAsk;
    private const double ReadMs = 0.4;
    private static readonly HashSet<string> Asked = new();
    private static readonly Dictionary<IntPtr, VisualElement> Barred = new();
    private static readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> Handles = new();
    private static float _next;
    private static int _notes;
    private static void Note(string s) { if (_notes++ < 6) Out.Line("compcolour: " + s); }   // 0.7.64: 6 (was 12; log budget)
    private static void Keep((Bindings.Key, Bindings.ValueChangedCallback) h) { Handles.Add(h); _asks++; }

    // 0.7.55 (Nathan 19:31 "Competition colours here": UCL and ED bars white). FM's PrimaryColor is near-white
    // (#F8F8F8) for the Eredivisie, UCL and Super Cup (their brand mark is white); KNVB Beker's is red. So the
    // Primary, Secondary and Tertiary colours are all read and the first one that shows as a colour on Outlier's
    // dark rows is used: not near-white, not near-black. A dark but coloured one is lifted to be visible.
    private static readonly string[] Slots = { "PrimaryColor", "SecondaryColor", "TertiaryColor" };

    private static Color? Choose(Color?[] got)
    {
        for (int i = 0; i < got.Length; i++)
        {
            if (got[i] == null) { if (i == 0) return null; else continue; }
            Color.RGBToHSV(got[i].Value, out float h, out float sat, out float v);
            if (sat < 0.18f && v > 0.75f) continue;   // white / light grey
            if (v < 0.12f || (sat < 0.18f && v < 0.35f)) continue;   // black / dark grey
            if (v < 0.55f) v = 0.55f + 0.2f * v;   // dark navy etc.: lift so the bar reads on slate
            var c = Color.HSVToRGB(h, sat, v); c.a = 1f;
            return c;
        }
        // nothing coloured: Primary if all three answered, else wait for the rest
        foreach (var g in got) if (g == null) return null;
        var p = got[0].Value; p.a = 1f; return p;
    }

    private static bool SetColour(string key, Color c)
    {
        if (Colours.TryGetValue(key, out var old) && old == c) return false;
        Colours[key] = c;
        Last.Clear();   // painted cells re-read on the next pass
        _next = 0;
        _force = true;
        return true;
    }

    public static void Track(StreamedTable st)
    {
        if (st == null || Tables.ContainsKey(st.Pointer)) return;
        if (Tables.Count > 6) Tables.Clear();
        Tables[st.Pointer] = new T { Table = st };
        Note($"fixture table with a Competition column found ({st.layout.width:0} wide)");
    }

    public static void Tick(float now)
    {
        if (Tables.Count == 0) return;
        bool timed = now >= _next;
        if (!timed && !_reading) return;
        bool force = false;
        if (timed) { _next = now + 0.4f; force = _force; _force = false; }
        _reading = false;
        long until = TableFill.Budget(ReadMs);
        List<IntPtr> dead = null;
        foreach (var kv in Tables)
        {
            var t = kv.Value;
            try
            {
                if (t.Table.panel == null) { (dead ??= new()).Add(kv.Key); continue; }
                if (t.Table.resolvedStyle.display == DisplayStyle.None) continue;
                Read(t, until);
                if (t.Next >= 0 || t.Work) _reading = true;
                if (!timed) continue;
                // 0.7.59 (B54 compcolour 8.9 ms): repaint only when something on the panel changed (scroll, rows, text)
                uint v = Ui.Ver(t.Table);
                if (force || _force || v == 0 || v != t.Ver || t.Stale) { Paint(t, now); t.Ver = Ui.Ver(t.Table); }
            }
            catch (Exception e) { (dead ??= new()).Add(kv.Key); Note("dropped a table: " + e.Message); }
        }
        if (dead != null) foreach (var d in dead) Tables.Remove(d);
        if (_asks != _asksSeen) { _asksSeen = _asks; _lastAsk = now; }
        // 0.7.65: let FM's bindings go once nothing was asked for 5 s (before, they went the moment the count passed
        // 400, which could drop answers FM had not sent yet)
        if (Handles.Count > 400 && now - _lastAsk > 5f) Fm.Release(Handles);
    }

    private static string Hx(Color? c) => c == null ? "-" : "#" + ColorUtility.ToHtmlStringRGB(c.Value);

    private static string Str(SI.Core.TypedValue v)
    {
        string x = null;
        try { x = v?.Get()?.ToString(); } catch { }
        if (string.IsNullOrEmpty(x)) x = Fm.Describe(v);
        x = Dump.Plain(x ?? "");
        return x == "null" ? "" : x;
    }

    // Each competition's colour, from the table's rows.
    // 0.7.50 (B3x: only 'Eredivisie' and 'KNVB Beker' resolved; UCL cells read "UEFA Champions League League Phase"
    // and the Portal tile shows short names "ED"/"UCL"): a competition's Name, ShortName and each fixture's StageName
    // (and "Name StageName") are registered against the competition colour; cells also match by prefix on a known name.
    // 0.7.65: each row is asked only its competition's Name and its StageName (two asks, a few rows a frame within
    // until); the colour and ShortName are asked once per competition, from the first row that shows it, and not
    // again once a row has given that competition's colour. Answers only note what came in; the asks that follow
    // go out from here on a later frame, never from inside FM's answer.
    private static void Read(T t, long until)
    {
        Il2CppSystem.Collections.IList src = null;
        try { src = t.Table.TryCast<StreamedListView>()?.SourceData; } catch { }
        int n = Fm.N(src);
        if (src == null || n == 0) return;
        if (src.Pointer != t.Src || n != t.Count)
        {
            t.Src = src.Pointer; t.Count = n; t.Next = 0; t.Rows = Math.Min(n, 150);
            t.First.Clear(); t.ColourAsked.Clear(); t.StageSeen.Clear(); t.StageVer = -1;
        }
        t.Work = false;
        // stage names, once their competition's colour is known (again whenever a colour changes)
        if (t.StageVer != _rowVer && t.StageSeen.Count > 0)
        {
            t.StageVer = _rowVer;
            foreach (var (name, stage) in new List<(string, string)>(t.StageSeen))
            {
                if (!RowColour.TryGetValue(name, out var c)) { t.StageVer = -1; continue; }
                SetColour(stage, c);
                SetColour(name + " " + stage, c);
            }
        }
        // each competition's colour, asked once, from the first row that shows it
        List<(string Name, int Row)> ask = null;
        foreach (var kv in t.First)
            if (!RowColour.ContainsKey(kv.Key) && !t.ColourAsked.Contains(kv.Key)) (ask ??= new()).Add((kv.Key, kv.Value));
        if (ask != null)
            foreach (var (name, row) in ask)
            {
                if (Stopwatch.GetTimestamp() > until) { t.Work = true; return; }
                t.ColourAsked.Add(name);
                if (row < n) AskColour(Fm.AsTyped(src[row]), name);
            }
        while (t.Next >= 0 && t.Next < t.Rows)
        {
            if (Stopwatch.GetTimestamp() > until) return;   // the rest next frame
            int i = t.Next++;
            AskRow(t, Fm.AsTyped(src[i]), i);
        }
        t.Next = -1;
    }

    // A row's competition name and stage name: noted for Read.
    private static void AskRow(T t, SI.Core.TypedValue row, int i)
    {
        if (row == null) return;
        string name = null, stage = null;
        void Got()
        {
            if (name == null) return;
            if (!t.First.ContainsKey(name)) { t.First[name] = i; t.Work = true; _reading = true; }
            if (stage != null && stage != name && t.StageSeen.Add((name, stage))) { t.StageVer = -1; t.Work = true; _reading = true; }
        }
        Keep(Fm.Request(row, "Competition.Name", v => { var x = Str(v); if (x.Length > 0) { name = x; Got(); } }));
        Keep(Fm.Request(row, "StageName", v => { var x = Str(v); if (x.Length > 0) { stage = x; Got(); } }));
    }

    // A competition's colour (the first of Primary, Secondary, Tertiary that shows on Outlier's rows) and short name.
    private static void AskColour(SI.Core.TypedValue row, string name)
    {
        if (row == null) return;
        var got = new Color?[3];
        Color? col = null;
        string shortS = null;
        void Finish()
        {
            if (col == null) return;
            if (!RowColour.TryGetValue(name, out var was) || was != col.Value) { RowColour[name] = col.Value; _rowVer++; _reading = true; }
            SetColour(name, col.Value);
            if (shortS != null) SetColour(shortS, col.Value);
            if (Asked.Add(name)) Note($"{name} -> #{ColorUtility.ToHtmlStringRGB(col.Value)}{(shortS != null ? $" ({shortS})" : "")}");
        }
        Keep(Fm.Request(row, "Competition.ShortName", v => { var x = Str(v); if (x.Length > 0) shortS = x; Finish(); }));
        for (int k = 0; k < Slots.Length; k++)
        {
            int kk = k;
            Keep(Fm.Request(row, "Competition." + Slots[k], v => { var c = Kits.Parse(v, out _); if (c != null) { got[kk] = c; var ch = Choose(got); if (ch != null) col = ch; } Finish(); }));
        }
    }

    private static bool Prefix(string txt, out Color col)
    {
        col = default;
        int best = 0;
        foreach (var kv in Colours)
            if (kv.Key.Length >= 6 && kv.Key.Length > best && txt.StartsWith(kv.Key, StringComparison.Ordinal)) { best = kv.Key.Length; col = kv.Value; }
        return best > 0;
    }

    // 0.7.51 (B40: UCL and the Portal tile's short names still unmatched; update max climbing): only competition
    // cells are looked at (#primary-text whose link also holds FM's #CompButton), each text is re-read only when
    // it changes, and a name with no colour yet is asked from the cell's OWN binding (its competition), so no
    // row-to-cell matching is needed.
    private static readonly Dictionary<IntPtr, string> Last = new();          // text element -> raw text last handled
    private static readonly Dictionary<IntPtr, bool> IsComp = new();          // link host -> holds #CompButton
    private static readonly HashSet<string> CellAsked = new();
    private static readonly Dictionary<string, string> Plains = new();
    private static readonly string[] CtxNames = { "competition", "comp", "Competition", "value", "fixture" };

    // 0.7.63 (B60: "compcolour 4.3 ms" every 0.4 s): the table's competition cells are found by a walk only when its
    // elements change (hierarchy version, at most once a second), and each pass reads just those cells' texts (rows
    // FM recycles on a scroll keep their elements and change their text), instead of walking every element.
    private static void Paint(T t, float now)
    {
        uint hv = Ui.HierVer(t.Table);
        bool moved = hv == 0 || hv != t.HierVer;
        if (t.Cells == null || (moved && now >= t.CollectAt))
        {
            t.Cells = Collect(t.Table);
            t.HierVer = hv; t.CollectAt = now + 1f; t.Stale = false;
        }
        else if (moved) t.Stale = true; // rows changed inside the second: paint again next pass, after the walk
        foreach (var (e, host) in t.Cells)
        {
            if (e.panel == null || host.panel == null) continue;
            var te = e.TryCast<TextElement>();
            if (te == null) continue;
            {
                string raw = te.text ?? "";
                bool same = Last.TryGetValue(e.Pointer, out var was) && was == raw;
                if (same && Barred.ContainsKey(host.Pointer)) continue;
                Last[e.Pointer] = raw;
                if (Last.Count > 3000) Last.Clear();
                if (!Plains.TryGetValue(raw, out var txt)) { txt = Dump.Plain(raw); if (Plains.Count > 500) Plains.Clear(); Plains[raw] = txt; }
                if (Colours.TryGetValue(txt, out var col) || txt.Length >= 6 && Prefix(txt, out col))
                {
                    host.style.borderLeftWidth = 3; host.style.borderLeftColor = col; host.style.paddingLeft = 6;
                    Barred[host.Pointer] = host;
                }
                else if (!same)
                {
                    if (Barred.Remove(host.Pointer)) { host.style.borderLeftWidth = StyleKeyword.Null; host.style.borderLeftColor = StyleKeyword.Null; host.style.paddingLeft = StyleKeyword.Null; }
                    if (txt.Length > 0 && CellAsked.Add(txt)) AskCell(te, txt);
                }
            }
        }
        if (Barred.Count > 2000) Barred.Clear();
    }

    // The table's competition cells: each "primary-text" whose parent holds a CompButton.
    private static List<(VisualElement, VisualElement)> Collect(VisualElement table)
    {
        var list = new List<(VisualElement, VisualElement)>();
        var st = new Stack<(VisualElement, int)>();
        st.Push((table, 0));
        int seen = 0;
        while (st.Count > 0 && seen++ < 5000)
        {
            var (e, d) = st.Pop();
            if (d > 26) continue;
            if (e.name == "primary-text")
            {
                var host = e.hierarchy.parent;
                if (host == null) continue;
                if (!IsComp.TryGetValue(host.Pointer, out var comp)) { comp = Has(host, "CompButton", 0); IsComp[host.Pointer] = comp; if (IsComp.Count > 3000) IsComp.Clear(); }
                if (comp) list.Add((e, host));
                continue;
            }
            for (int i = 0; i < e.hierarchy.childCount; i++) st.Push((e.hierarchy[i], d + 1));
        }
        return list;
    }

    private static bool Has(VisualElement e, string name, int d)
    {
        if (e == null || d > 7) return false;
        if (e.name == name) return true;
        for (int i = 0; i < e.hierarchy.childCount; i++) if (Has(e.hierarchy[i], name, d + 1)) return true;
        return false;
    }

    // The colour of the competition a cell shows, from the cell's own binding context.
    private static void AskCell(TextElement te, string txt)
    {
        foreach (var n in CtxNames)
        {
            var v = Fm.Context(te, n, out var where, true);
            if (v == null) continue;
            // the context may be the competition itself or something holding it (a fixture): both are asked.
            var got = new Color?[3];
            var viaComp = new Color?[3];
            string lastNote = null;
            void Took(Color?[] arr, string how)
            {
                var ch = Choose(arr);
                if (ch == null) return;
                if (!SetColour(txt, ch.Value)) return;
                var line = $"cell '{txt}' -> #{ColorUtility.ToHtmlStringRGB(ch.Value)} (from the cell's '{n}'{how} at {where}; primary {Hx(arr[0])} secondary {Hx(arr[1])} tertiary {Hx(arr[2])})";
                if (line != lastNote) { lastNote = line; Note(line); }
            }
            for (int k = 0; k < Slots.Length; k++)
            {
                int kk = k;
                Keep(Fm.Request(v, Slots[k], cv => { var c = Kits.Parse(cv, out _); if (c == null) return; got[kk] = c; Took(got, ""); }));
                Keep(Fm.Request(v, "Competition." + Slots[k], cv => { var c = Kits.Parse(cv, out _); if (c == null) return; viaComp[kk] = c; Took(viaComp, ".Competition"); }));
            }
            return;
        }
        Note($"cell '{txt}': no binding context found (tried {string.Join(", ", CtxNames)})");
    }
}
