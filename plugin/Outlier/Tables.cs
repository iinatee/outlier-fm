using System;
using System.Collections.Generic;
using System.Diagnostics;
using SI.Bindable;
using SI.UI;
using UnityEngine.UIElements;

namespace Outlier;

// 0.7.64: what one of FM's streamed tables (or lists) shows: its rows (the elements in its virtualised list's scroll
// content) and how many of them have text yet. FM builds a table's rows at once and fills their text over the next
// frames (each cell's text comes through FM's text styling, SIText.AddStylingRequest), which is the row-by-row fill
// Nathan saw on the Continue card (B61, 23:56).
// Cost: every call into FM's UI is a native call, so a count is kept within the time its caller gives it (until, a
// Stopwatch timestamp) and picks up where it stopped on the next call. Each row is looked into once (its first three
// texts kept, found again only for a row FM has not built yet) and a row with text is not read again, so a table
// that has filled costs a few reads a call.
internal sealed class TableFill
{
    public readonly StreamedListView T;
    public VirtualisedList List;
    private VisualElement _box;        // the rows' parent
    private int _boxCount = -1, _next;
    private sealed class Row { public VisualElement E; public readonly List<TextElement> Texts = new(3); public bool Looked, Has; public int Tries, Calls; }
    private readonly List<Row> _rows = new();
    private readonly Dictionary<IntPtr, Row> _known = new();
    public int Rows, WithText;
    public bool Whole;                 // the last count saw every row (false: the time ran out, the rest come next call)

    public TableFill(StreamedListView t) { T = t; }

    // The element that holds the rows (FM's list), to hold back while the rows fill; null until FM has built it.
    public VisualElement RowArea
    {
        get { try { if (List == null || List.panel == null) List = T.ListElement; } catch { List = null; } return List; }
    }

    public static long Budget(double ms) => Stopwatch.GetTimestamp() + (long)(Stopwatch.Frequency * ms / 1000.0);

    // Rows and rows with text, looking at rows until the time runs out. False when FM has not built the list yet.
    public bool Count(long until)
    {
        try
        {
            var list = RowArea;
            if (list == null) { Rows = WithText = 0; Whole = false; return false; }
            if (_box == null || _box.panel == null)
            {
                _box = null;
                try { _box = List?.m_scrollView?.contentContainer; } catch { }
                _box ??= list;
                _boxCount = -1;
            }
            int n = _box.hierarchy.childCount;
            if (n != _boxCount) { Relist(n); _boxCount = n; }
            int rows = 0, with = 0, total = _rows.Count;
            bool whole = true;
            // from where the last call stopped, round the list once
            for (int k = 0; k < total; k++)
            {
                var r = _rows[(_next + k) % total];
                if (r.Has) { rows++; with++; continue; }   // text once seen stays (nothing scrolls a filling table)
                if (Stopwatch.GetTimestamp() > until) { whole = false; _next = (_next + k) % total; break; }
                r.Calls++;
                // a row FM has not built yet (no texts) is looked into again every third call, four times at most
                if (!r.Looked || r.Texts.Count == 0 && r.Tries < 4 && r.Calls % 3 == 0)
                {
                    r.Texts.Clear();
                    Texts(r.E, 0, r.Texts);
                    r.Looked = true;
                    r.Tries++;
                }
                // a child with no text (a spacer FM keeps for the scroll position) or hidden (a spare row) is not a row
                if (r.Texts.Count == 0 || r.E.resolvedStyle.display == DisplayStyle.None) continue;
                rows++;
                foreach (var t in r.Texts)
                {
                    string s = t.text;
                    if (!string.IsNullOrWhiteSpace(s)) { r.Has = true; with++; break; }
                }
            }
            if (whole) _next = 0;
            // a count that ran out of time has partial numbers (Whole false): callers wait for a whole one
            Rows = rows; WithText = with; Whole = whole;
            return true;
        }
        catch { Whole = false; return false; }
    }

    // The rows in order; a row already looked into (same element) keeps what was found.
    private void Relist(int n)
    {
        _rows.Clear();
        _next = 0;
        for (int i = 0; i < n && i < 120; i++)
        {
            var e = _box.hierarchy[i];
            if (e == null) continue;
            if (!_known.TryGetValue(e.Pointer, out var r)) { r = new Row { E = e }; if (_known.Count < 400) _known[e.Pointer] = r; }
            _rows.Add(r);
        }
    }

    // The first three texts of a row (depth first), not counting anything Outlier added.
    private static void Texts(VisualElement e, int d, List<TextElement> into)
    {
        if (e == null || d > 10 || into.Count >= 3) return;
        if (d > 0 && e.name != null && e.name.StartsWith("olr-", StringComparison.Ordinal)) return;
        var te = e.TryCast<TextElement>();
        if (te != null) { into.Add(te); return; }
        var h = e.hierarchy;
        int n = h.childCount;
        for (int i = 0; i < n && into.Count < 3; i++) Texts(h[i], d + 1, into);
    }

    // FM's streamed tables and lists under an element (bounded walk, in nodes and time; not inside Outlier's own
    // elements, not inside a table).
    public static void Find(VisualElement root, List<StreamedListView> into, int maxNodes, long until)
    {
        if (root == null) return;
        var st = new Stack<(VisualElement, int)>();
        st.Push((root, 0));
        int n = 0;
        while (st.Count > 0 && n++ < maxNodes)
        {
            if ((n & 15) == 0 && Stopwatch.GetTimestamp() > until) break;
            var (e, d) = st.Pop();
            if (e == null || d > 40) continue;
            if (d > 0 && e.name != null && e.name.StartsWith("olr-", StringComparison.Ordinal)) continue;
            var sl = e.TryCast<StreamedListView>();
            if (sl != null) { into.Add(sl); continue; }   // a table's rows are its own
            var h = e.hierarchy;
            for (int i = h.childCount - 1; i >= 0; i--) st.Push((h[i], d + 1));
        }
    }
}
