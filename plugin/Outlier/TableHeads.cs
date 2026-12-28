using System;
using System.Collections.Generic;
using SI.Bindable;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// Match day, Key Statistics table beside each formation pitch (table view
// PlayerAdaptiveFormationStatsKeyStatisticsTable: in match, half time, full time).
// The owner 13 Dec 18:40: "Column names and alignment in the full time team table".
// FM builds this header row in code, so the skin can't reach the titles. The plugin:
//  - renames the cryptic titles (Pkd -> Pos, Pas % -> Passes, Key Ps -> Key Passes, OP-KP -> Open-Play KP);
//  - aligns each header title like its column's cells (measured from the first rows: left, centre or right,
//    with the same inset), so a title sits over its figures.
// Tables are found by the census walk; this only reads and restyles header labels, never the rows.
// 0.7.63 (Gate on B60's match: "tableheads 5.1 ms, then about 1.1 ms on 7 frames; cap them under 1 ms a frame"): a
// table is set up a few columns a frame (0.6 ms at most), then left alone while it keeps its width and FM keeps the
// titles Outlier set (a 0.5 s check of those only); every 0.5 s it used to re-measure every column.
internal static class TableHeads
{
    // Readable titles, longest first; the first that fits the column (46 px for the two key-pass
    // columns at 3440, match-day thread 19:04) is used. Keyed by FM's title and by every candidate,
    // so a resize can pick again.
    private static readonly string[][] Choices =
    {
        new[] { "Pkd", "Pos" },
        new[] { "Pas %", "Passes" },
        new[] { "Key Ps", "Key Passes", "Key Pass" },
        new[] { "OP-KP", "Open-Play KP", "OP Key" },
    };
    private static readonly Dictionary<string, string[]> Titles = BuildTitles();
    private static Dictionary<string, string[]> BuildTitles()
    {
        var d = new Dictionary<string, string[]>();
        foreach (var c in Choices) foreach (var t in c) d[t] = c;
        return d;
    }

    // FM's sans at the header size: about 0.56 em a character (measured on "Sprints"/"Assists" headers).
    private static string Pick(string[] c, float width, float fontSize)
    {
        float em = fontSize > 0 ? fontSize : 12f;
        for (int i = 1; i < c.Length; i++)
            if (c[i].Length * em * 0.56f <= width) return c[i];
        return c[c.Length - 1];
    }

    private sealed class T { public StreamedTable Table; public bool Logged, Done, Retry; public int NextCol, Missing; public float Width, CheckAt; public string[] Set; public System.Text.StringBuilder Log; }
    private const double ColMs = 0.6;
    private static readonly Dictionary<IntPtr, T> Tables = new();
    private static readonly Dictionary<IntPtr, float> BaseSize = new();
    private static float _next;
    private static int _notes, _colNotes;

    private static readonly HashSet<string> Described = new();

    // Tables already looked at and not Key Statistics, with their view and column count: the census meets them on every
    // walk, and reading every header each time cost milliseconds (0.7.62). Looked at again if either changes, after
    // 20 s, and always while its headers are still unset (in a match the Key Statistics table is known by its headers).
    private static readonly Dictionary<IntPtr, (string View, int Cols, bool Comp, float At)> NotKs = new();

    public static void Notice(VisualElement e)
    {
        if (Tables.ContainsKey(e.Pointer)) return;
        StreamedTable st;
        try { st = e.TryCast<StreamedTable>(); } catch { return; }
        if (st == null) return;
        string view = View(st);
        int ncols = -1;
        try { ncols = st.m_columns?.Count ?? -1; } catch { }
        float now = UnityEngine.Time.realtimeSinceStartup;
        if (NotKs.TryGetValue(e.Pointer, out var seen) && seen.View == view && seen.Cols == ncols && now - seen.At < 20f)
        {
            if (seen.Comp) CompColour.Track(st);
            return;
        }
        if (!IsKeyStats(st))
        {
            // What the table calls itself and its headers, once per kind (to tune the match).
            var heads = Heads(st);
            bool comp = heads.Contains("Competition") || heads.Contains("Comp");
            if (NotKs.Count > 400) NotKs.Clear();
            // cached only once its headers are set (a selection column may have none: one unset header is allowed)
            if (ncols > 0 && heads.FindAll(h => h.Length == 0 || h[0] == '#').Count <= 1) NotKs[e.Pointer] = (view, ncols, comp, now);
            if (comp) CompColour.Track(st);
            var d = $"{View(st)} [{string.Join(", ", heads)}]";
            if (Described.Count < 5 && Described.Add(d)) Out.Line($"tableheads: other table {d}");   // 0.7.64: 5 kinds (was 12; log budget)
            return;
        }
        if (Tables.Count > 8) Tables.Clear();
        Tables[e.Pointer] = new T { Table = st };
        if (_notes++ < 10) Out.Line($"tableheads: Key Statistics table found ({View(st)}), {st.layout.width:0} wide");
    }

    internal static string View(StreamedTable st)
    {
        string a = null, b = null, c = null;
        try { a = st.m_streamedTableView?.SerialisedName; } catch { }
        try { b = st.m_viewKey; } catch { }
        try { c = st.m_sourceView?.SerialisedName; } catch { }
        return $"{a ?? "-"}/{b ?? "-"}/{c ?? "-"}";
    }

    // Each column's title as shown (or pending), else its column ID.
    internal static List<string> Heads(StreamedTable st)
    {
        var list = new List<string>();
        try
        {
            var cols = st.m_columns;
            for (int i = 0; cols != null && i < cols.Count; i++)
            {
                var col = cols[i];
                string t = null;
                try { t = Label(col)?.text; } catch { }
                if (string.IsNullOrEmpty(t)) try { t = col?.Header?.m_pendingText; } catch { }
                t = Fm.Text(t ?? "");
                if (string.IsNullOrEmpty(t)) try { t = "#" + col?.ColumnID; } catch { }
                list.Add(t);
            }
        }
        catch { }
        return list;
    }

    private static bool IsKeyStats(StreamedTable st)
    {
        if (View(st).IndexOf("KeyStatistics", StringComparison.OrdinalIgnoreCase) >= 0) return true;
        // Fallback: the header set itself.
        int hits = 0;
        foreach (var t in Heads(st))
            if (t == "Sprints" || (Titles.ContainsKey(t) && t != "Pos" && t != "Passes")) hits++;
        return hits >= 3;
    }

    // 0.7.65 (B63 match: the census frame that met a Key Statistics table took 14.4 ms): in a match the census hands
    // tables over and they are looked at here, one a frame.
    private static readonly Queue<VisualElement> Handed = new();
    private static readonly HashSet<IntPtr> HandedSet = new();
    public static void Hand(VisualElement e)
    {
        if (e == null || Tables.ContainsKey(e.Pointer) || Handed.Count > 32 || !HandedSet.Add(e.Pointer)) return;
        Handed.Enqueue(e);
    }

    public static void Tick(float now)
    {
        if (Handed.Count > 0)
        {
            var e = Handed.Dequeue();
            HandedSet.Remove(e.Pointer);
            try { if (e.panel != null) Notice(e); } catch { }
        }
        if (Tables.Count == 0) return;
        bool working = false;
        foreach (var kv in Tables) if (!kv.Value.Done) { working = true; break; }
        if (!working && now < _next) return;   // all set: looked at twice a second only
        if (!working) _next = now + 0.5f;
        long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
        long cap = (long)(System.Diagnostics.Stopwatch.Frequency * ColMs / 1000.0);
        List<IntPtr> dead = null;
        foreach (var kv in Tables)
        {
            var t = kv.Value;
            try
            {
                if (t.Table.panel == null) { (dead ??= new()).Add(kv.Key); continue; }
                if (t.Table.resolvedStyle.display == DisplayStyle.None) continue;
                if (t.Done) { if (now >= t.CheckAt) { t.CheckAt = now + 0.5f; if (t.Retry || Changed(t)) { t.Done = false; t.NextCol = 0; } } continue; }
                if (System.Diagnostics.Stopwatch.GetTimestamp() - t0 > cap) break;   // the next table next frame
                Apply(t, t0, cap);
            }
            catch (Exception e) { (dead ??= new()).Add(kv.Key); if (_notes++ < 10) Out.Line("tableheads: " + e.Message); }
        }
        if (dead != null) foreach (var k in dead) Tables.Remove(k);
    }

    // Set up already: still as Outlier left it? (same width, FM's titles still the ones Outlier set)
    private static bool Changed(T t)
    {
        float w = t.Table.layout.width;
        if (float.IsNaN(w) || Mathf.Abs(w - t.Width) > 1f) return true;
        var cols = t.Table.m_columns;
        if (cols == null || t.Set == null || cols.Count != t.Set.Length) return true;
        for (int i = 0; i < cols.Count; i++)
        {
            if (t.Set[i] == null) continue;
            var l = Label(cols[i]);
            if (l == null || Fm.Text(l.text ?? "") != t.Set[i]) return true;
        }
        return false;
    }

    // A few columns a frame (at most ColMs, counted from the frame's start t0), from where the last frame stopped.
    private static void Apply(T t, long t0, long cap)
    {
        var cols = t.Table.m_columns;
        if (cols == null) return;
        if (t.NextCol == 0) { t.Set = new string[cols.Count]; t.Log = !t.Logged ? new System.Text.StringBuilder() : null; t.Missing = 0; }
        var log = t.Log;
        for (int i = t.NextCol; i < cols.Count; i++)
        {
            if (i > t.NextCol && System.Diagnostics.Stopwatch.GetTimestamp() - t0 > cap) { t.NextCol = i; return; }
            var col = cols[i];
            var label = Label(col);
            if (label == null) continue;
            string raw = Fm.Text(label.text ?? "");
            bool tight = false;
            if (Titles.TryGetValue(raw, out var choices))
            {
                float w = 0;
                try { w = (col.Header?.Root ?? (VisualElement)col.HeaderPane)?.layout.width ?? 0; } catch { }
                if (float.IsNaN(w) || w <= 0) w = label.layout.width;
                float fs = BaseSize.TryGetValue(label.Pointer, out var b0) ? b0 : label.resolvedStyle.fontSize;
                if (BaseSize.Count > 500) BaseSize.Clear();
                BaseSize[label.Pointer] = fs;
                string nice = Pick(choices, w - 8f, fs);
                if (raw != nice) label.text = nice;
                raw = nice;
                // In game "Key Pass" drew as "Key Pa…" at 46 px (19:18): when the chosen form is still too
                // wide by a safer estimate (0.62 em a character), shrink this title only, to no less
                // than 85 %, and give it the whole header width (no alignment padding).
                float need = nice.Length * fs * 0.62f, avail = Mathf.Max(1f, w - 6f);
                if (need > avail)
                {
                    tight = true;
                    float size = Mathf.Max(fs * 0.85f, fs * avail / need);
                    if (Mathf.Abs(label.resolvedStyle.fontSize - size) > 0.2f) label.style.fontSize = size;
                }
            }

            if (t.Set != null && i < t.Set.Length) t.Set[i] = raw;
            // Where the column's content sits in its cells, from up to five rows.
            var cells = col.Cells;
            if (cells == null || cells.Count == 0) { t.Missing++; continue; }
            float bestDiff = -1, lg = 0, rg = 0;
            VisualElement probe = null;
            for (int r = 0; r < cells.Count && r < 5; r++)
            {
                var cell = cells[r];
                if (cell == null || cell.panel == null) continue;
                var txt = FirstText(cell, 0);
                if (txt == null) continue;
                var cb = cell.worldBound; var tb = txt.worldBound;
                if (float.IsNaN(cb.width) || float.IsNaN(tb.width) || cb.width < 4) continue;
                float l = tb.xMin - cb.xMin, rr = cb.xMax - tb.xMax;
                float d = Mathf.Abs(l - rr);
                if (d > bestDiff) { bestDiff = d; lg = l; rg = rr; probe = txt; }
            }
            if (probe == null) { t.Missing++; continue; }
            var lb = label.worldBound;
            VisualElement root = null;
            try { root = col.Header?.Root; } catch { }
            try { root ??= col.HeaderPane; } catch { }
            var hb = root?.worldBound ?? lb;
            TextAnchor a;
            if (bestDiff < 6) a = TextAnchor.MiddleCenter;
            else if (lg < rg) a = TextAnchor.MiddleLeft;
            else a = TextAnchor.MiddleRight;

            // Stretch the title across its header cell, then inset it like the cell content.
            if (label.style.flexGrow != 1) label.style.flexGrow = 1;
            label.style.alignSelf = Align.Stretch;
            label.style.unityTextAlign = a;
            var pb = probe.worldBound;
            float padL = 0, padR = 0;
            if (a == TextAnchor.MiddleLeft) padL = Mathf.Max(0, pb.xMin - hb.xMin);
            else if (a == TextAnchor.MiddleRight) padR = Mathf.Max(0, hb.xMax - pb.xMax);
            else
            {
                float shift = pb.center.x - hb.center.x;
                if (shift > 0) padL = 2 * shift; else padR = -2 * shift;
            }
            padL = Mathf.Round(padL); padR = Mathf.Round(padR);
            if (tight) padL = padR = 0;
            if (Mathf.Abs(label.resolvedStyle.paddingLeft - padL) > 0.5f) label.style.paddingLeft = padL;
            if (Mathf.Abs(label.resolvedStyle.paddingRight - padR) > 0.5f) label.style.paddingRight = padR;
            log?.Append($" | {col.ColumnID} '{raw}' {a.ToString().Replace("Middle", "")} gaps {lg:0}/{rg:0} pad {padL:0}/{padR:0} head {hb.width:0} cell-text {Fm.Text((probe as TextElement)?.text ?? "")}");
        }
        // every column done (columns with no rows yet: looked at again in 0.5 s, as before)
        t.NextCol = 0;
        t.Done = true;
        t.Retry = t.Missing > 0;
        t.Width = t.Table.layout.width;
        t.CheckAt = Time.realtimeSinceStartup + 0.5f;
        if (log != null && log.Length > 0)
        {
            t.Logged = true;
            if (_colNotes++ < 2) Out.Line("tableheads: columns" + log);   // 0.7.64: 2 of their own (~800 bytes each; log budget)
        }
        t.Log = null;
    }

    // The header title: FM's header label, else the first text in the column's header pane.
    private static TextElement Label(StreamedTable.Column col)
    {
        if (col == null) return null;
        TextElement l = null;
        try { l = col.Header?.TextLabel; } catch { }
        if (l != null) return l;
        try { return FirstText(col.HeaderPane, 0); } catch { return null; }
    }

    private static TextElement FirstText(VisualElement e, int depth)
    {
        if (e == null || depth > 8) return null;
        if (e.resolvedStyle.display == DisplayStyle.None || e.resolvedStyle.visibility == Visibility.Hidden) return null;
        var t = e.TryCast<TextElement>();
        if (t != null && !string.IsNullOrWhiteSpace(t.text)) return t;
        for (int i = 0; i < e.hierarchy.childCount; i++)
        {
            var f = FirstText(e.hierarchy[i], depth + 1);
            if (f != null) return f;
        }
        return null;
    }
}
