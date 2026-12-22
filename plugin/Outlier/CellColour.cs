using System;
using System.Collections.Generic;
using System.Diagnostics;
using HarmonyLib;
using SI.Bindable;
using SI.UI;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;

namespace Outlier;

// 0.10.7, FM's own figures that its style classes can't colour right (Nathan 21 Dec 22:59):
//  * ratings ("they should be coloured the same as their percentile ranking when compared to other players in the league"):
//    FM picks a rating's class from its whole number, so the pill is coloured here, by Ratings. 0.10.13 (Nathan 21 Dec 23:56:
//    "Rating colours gone", "Why is average rating orange"): averages and single matches alike, in a table's rows and its
//    total row, from the first look (before, grey until the league was read);
//  * the numbers on a player comparison's Attributes tab ("Attributes should be coloured on player comparison"): FM colours
//    them by who is ahead (the bar between them still says so); here each has its own attribute colour.
//
// Table cells are found from the table: FM's columns carry names (average-rating, leftplayervalue ...) and each column its
// cells. A table is looked at from the frame after FM binds it (the bind only notes it), so its cells are coloured as they
// fill, and again whenever a cell's text changes (a scroll gives a row's cells to another player). A rating anywhere else is
// found by the census's walk; only training's are left to FM (Ratings.Training, Review).
//
// 0.10.15: RatingInk gives all of these their colour in the call in which FM fills them in. While it does (RatingInk.On)
// nothing here runs; this way, which finds a figure after FM has drawn it, is what is left should FM's call not be followed.
internal static class CellColour
{
    private sealed class Cell
    {
        public VisualElement Box;      // a rating's pill; null: an attribute, whose text has the colour
        public TextElement Te;
        public string Raw;
        public bool On = true;         // what an earlier look left on it goes with the first Paint
        public int Gone;               // a pill outside a table: checks in a row that found it off the panel
    }
    // FM's cell of a column and what was found in it
    private sealed class Slot { public VisualElement E; public readonly List<Cell> Cells = new(1); public int Tries, NextTry; public FormBars.Cell Bars; }
    private sealed class Col { public int Index; public string Id; public bool Attr, Pill, Bars; }
    private sealed class T
    {
        public StreamedTable Table;
        public readonly List<Col> Cols = new();
        public readonly Dictionary<IntPtr, Slot> Slots = new();
        public int ColCount = -1, Frames, Coloured;
        public float BoundAt, Hot, NextLook, ColsAt = -100f;
        public uint LookVer;
        public int RatVer = -1, ScaleVer = -1;
        public bool ByRow, Told, HasBars, Whole = true;
        public int BarPass; public float BarAt;                         // FormBars.Look: the pass under way, when the next may start
        public ScrollView Sv; public float Sx = float.NaN, Sy = float.NaN;
    }

    private static readonly Dictionary<IntPtr, T> Tables = new();
    private static readonly Dictionary<IntPtr, (StreamedListView L, float At)> Bound = new();
    private static readonly Dictionary<IntPtr, Cell> Loose = new();       // ratings outside tables
    private static readonly Dictionary<IntPtr, VisualElement> Not = new();  // looked at and left to FM (held: the address stays theirs)
    private const double FindMs = 0.4, CheckMs = 0.2;
    private const float Fill = 0.4f, Rim = 0.85f;                        // FM's fill for the pill, and its edge in the full colour
    private static int _tableNotes, _looseNotes, _errNotes, _looseRat = -1, _looseScale = -1;
    private static float _looseAt, _pruneAt;

    private static void Note(ref int n, int cap, string s) { if (n++ < cap) Out.Line("cellcolour: " + s); }

    public static void Install(Harmony h)
    {
        try
        {
            h.Patch(AccessTools.Method(typeof(StreamedListView), nameof(StreamedListView.BindToData)),
                postfix: new HarmonyMethod(typeof(CellColour), nameof(BindPostfix)));
        }
        catch (Exception e) { Out.Line("cellcolour: FM's table binding not watched (tables found by the census only): " + e.Message); }
    }

    // As cheap as can be: FM is binding a table.
    private static void BindPostfix(StreamedListView __instance)
    {
        try
        {
            if (RatingInk.On || __instance == null || MatchMode.Live) return;
            float now = Time.realtimeSinceStartup;
            if (Tables.TryGetValue(__instance.Pointer, out var t)) { t.Hot = now + 1.5f; t.ColsAt = -100f; return; }
            if (Bound.Count < 64) Bound[__instance.Pointer] = (__instance, now);
        }
        catch { }
    }

    // From the census's walk: a table the bind missed, or one whose view was changed since.
    public static void Track(StreamedTable st)
    {
        if (RatingInk.On || st == null || Settings.PartOff("cellcolour")) return;
        if (!Tables.ContainsKey(st.Pointer)) Add(st, Time.realtimeSinceStartup);
    }

    // True once FM has given the table its columns.
    private static bool Add(StreamedTable st, float boundAt)
    {
        var t = new T { Table = st, BoundAt = boundAt };
        if (!Columns(t, Time.realtimeSinceStartup)) return false;
        if (t.Cols.Count == 0) return true;
        if (Tables.Count >= 24)
        {
            List<IntPtr> dead = null;
            foreach (var kv in Tables) if (kv.Value.Table.panel == null) (dead ??= new()).Add(kv.Key);
            if (dead != null) foreach (var d in dead) Drop(d);
            if (Tables.Count >= 24) foreach (var d in new List<IntPtr>(Tables.Keys)) Drop(d);
        }
        t.Hot = Time.realtimeSinceStartup + 1.5f;
        Tables[st.Pointer] = t;
        return true;
    }

    private static void Drop(IntPtr table)
    {
        if (Tables.Remove(table, out var t)) foreach (var s in t.Slots.Values) if (s.Bars != null) FormBars.Forget(s.Bars, false);
    }

    // Which of the table's columns are ours. False: FM has not set them yet.
    private static bool Columns(T t, float now)
    {
        t.ColsAt = now;
        var cols = t.Table.m_columns;
        int n = cols?.Count ?? 0;
        if (n == 0) return false;
        t.ColCount = n;
        t.Cols.Clear();
        for (int i = 0; i < n; i++)
        {
            string id = cols[i]?.ColumnID;
            if (string.IsNullOrEmpty(id)) continue;
            bool attr = id == "leftplayervalue" || id == "rightplayervalue";
            bool pill = Ratings.Column(id), bars = Ratings.BarColumn(id);
            if (attr || pill || bars) t.Cols.Add(new Col { Index = i, Id = id, Attr = attr, Pill = pill, Bars = bars });
        }
        return true;
    }

    public static void Tick(float now)
    {
        if (RatingInk.On) { RatingInk.Tick(now); return; }
        if (Bound.Count > 0) CheckBound(now);
        if (Tables.Count > 0)
        {
            List<IntPtr> dead = null;
            long until = TableFill.Budget(FindMs);
            foreach (var kv in Tables)
            {
                try { if (!Look(kv.Value, now, until)) (dead ??= new()).Add(kv.Key); }
                catch (Exception e) { (dead ??= new()).Add(kv.Key); Note(ref _errNotes, 3, "dropped a table: " + Settings.FirstLine(e.Message)); }
            }
            if (dead != null) foreach (var d in dead) Drop(d);
        }
        if (Loose.Count > 0) LookLoose(now);
    }

    private static void CheckBound(float now)
    {
        long until = TableFill.Budget(CheckMs);
        List<IntPtr> done = null;
        foreach (var kv in Bound)
        {
            if (Stopwatch.GetTimestamp() > until) break;
            var (l, at) = kv.Value;
            bool drop = true;
            try
            {
                if (l.panel == null) drop = now - at > 1f;   // bound before it was put on screen: once it is
                else
                {
                    var st = l.TryCast<StreamedTable>();
                    if (st != null && !Add(st, at)) drop = now - at > 2f;
                }
            }
            catch { }
            if (drop) (done ??= new()).Add(kv.Key);
        }
        if (done != null) foreach (var k in done) Bound.Remove(k);
    }

    // ---- a table's cells -------------------------------------------------------------------------------------------

    // False: the table is gone.
    private static bool Look(T t, float now, long until)
    {
        if (t.Table.panel == null) return false;
        if (!t.Table.areAncestorsAndSelfDisplayed) return true;
        bool fresh = t.RatVer != Ratings.Version || t.ScaleVer != Scale.Version;
        uint ver = Ui.Ver(t.Table);
        bool changed = ver == 0 || ver != t.LookVer;
        if (!changed && !fresh && now >= t.Hot) return true;     // nothing on this panel has changed since the last look
        // a scroll gives FM's rows to other players: read in the frames it moves
        if (changed) Scrolled(t, now);
        if (!fresh && now >= t.Hot && now < t.NextLook) return true;
        t.NextLook = now + 0.1f;
        t.Frames++;
        // the view changed: other columns
        if (now - t.ColsAt > 0.5f || (t.Table.m_columns?.Count ?? 0) != t.ColCount)
        {
            string was = Names(t);
            if (!Columns(t, now)) return true;
            if (Names(t) != was) { Reset(t); t.Slots.Clear(); t.Hot = now + 1.5f; }
        }
        if (fresh) { t.RatVer = Ratings.Version; t.ScaleVer = Scale.Version; foreach (var s in t.Slots.Values) { foreach (var c in s.Cells) c.Raw = null; if (s.Bars != null) FormBars.Repaint(s.Bars); } }
        if (t.Whole && now >= t.BarAt) { t.BarPass++; t.BarAt = now + 0.5f; }
        bool all = true;
        foreach (var col in t.Cols) all &= Column(t, col, until);
        t.Whole = all;
        if (all) t.LookVer = ver; else t.Hot = Mathf.Max(t.Hot, now + 0.1f);   // the rest next frame
        if (!t.Told && now >= t.Hot && t.Slots.Count > 0) { t.Told = true; Tell(t, now); }
        return true;
    }

    private static string Names(T t) { string s = ""; foreach (var c in t.Cols) s += c.Index + c.Id + " "; return s; }

    private static void Scrolled(T t, float now)
    {
        try
        {
            t.Sv ??= t.Table.ListElement?.m_scrollView;
            if (t.Sv == null) return;
            var so = t.Sv.scrollOffset;
            if (so.x == t.Sx && so.y == t.Sy) return;
            t.Sx = so.x; t.Sy = so.y; t.Hot = Mathf.Max(t.Hot, now + 0.6f);
            t.BarAt = 0f; t.Whole = true;
        }
        catch { }
    }

    private static bool Column(T t, Col col, long until)
    {
        var column = t.Table.m_columns[col.Index];
        var cells = column?.Cells;
        int n = cells?.Count ?? 0;
        VisualElement rows = null;
        if (n == 0)
        {
            // FM keeps no list of this column's cells: they stand in its rows in the columns' order
            var cc = t.Table.ListElement?.m_scrollView?.contentContainer;
            if (cc != null)
            {
                rows = TableFill.RowsIn(cc);
                n = rows.hierarchy.childCount;
                t.ByRow = n > 0;
            }
        }
        for (int i = 0; i < n && i < 400; i++)
        {
            VisualElement e;
            if (rows == null) e = cells[i];
            else { var h = rows.hierarchy[i].hierarchy; e = col.Index < h.childCount ? h[col.Index] : null; }
            if (e != null && !One(t, col, e, i, until)) return false;
        }
        // the total under the table (a season's average under its competitions' in the hover card and on the profile)
        var foot = !col.Pill || column == null ? null : (VisualElement)column.FooterPane ?? column.FooterElement;
        return foot == null || One(t, col, foot, n, until);
    }

    // A column's cell, the i-th. False: no time left in this frame.
    private static bool One(T t, Col col, VisualElement e, int i, long until)
    {
        if (!t.Slots.TryGetValue(e.Pointer, out var s)) t.Slots[e.Pointer] = s = new Slot { E = e };
        if (col.Bars)
        {
            if (!FormBars.Look(s.Bars ??= new FormBars.Cell(), e, t.Frames, t.BarPass, until, t.HasBars)) return false;
            t.HasBars |= s.Bars.Bars.Count > 0;
            if (!col.Pill) return true;
        }
        if (s.Cells.Count > 0 && (t.Frames + i) % 5 == 0 && s.Cells[0].Te.panel == null) { s.Cells.Clear(); s.Tries = 0; s.NextTry = 0; }   // FM built the cell's content again
        if (s.Cells.Count == 0 || col.Attr && s.Cells.Count == 1 && s.Tries < 8)   // an attribute's cell has a text for each side, one of them shown
        {
            // FM puts a cell's content in after the cell: looked for again, less and less often
            if (t.Frames >= s.NextTry)
            {
                if (Stopwatch.GetTimestamp() > until) return false;
                s.NextTry = t.Frames + (++s.Tries < 8 ? 1 : 10);
                Find(s, col.Attr);
            }
        }
        foreach (var c in s.Cells) if (Paint(c)) t.Coloured++;
        return true;
    }

    private static void Find(Slot s, bool attr)
    {
        if (!attr) { var c = Pill(s.E.Q("ValidRating", (string)null)); if (c != null) s.Cells.Add(c); return; }
        var all = UQueryExtensions.Query(s.E).Class("attributes-value-cell").ToList();
        for (int i = 0; i < all.Count; i++)
        {
            var te = all[i]?.TryCast<TextElement>();
            if (te != null && !s.Cells.Exists(x => x.Te.Pointer == te.Pointer)) s.Cells.Add(new Cell { Te = te });
        }
    }

    private static Cell Pill(VisualElement valid)
    {
        if (valid == null) return null;
        var box = valid.Q("Background", (string)null);
        var te = valid.Q("text", (string)null)?.TryCast<TextElement>();
        return box == null || te == null ? null : new Cell { Box = box, Te = te };
    }

    private static void Reset(T t)
    {
        foreach (var s in t.Slots.Values)
        {
            foreach (var c in s.Cells) try { Plain(c); } catch { }
            if (s.Bars != null) FormBars.Forget(s.Bars, true);
        }
        t.HasBars = false;
    }

    // True when the cell got a colour just now.
    private static bool Paint(Cell c)
    {
        string raw = c.Te.text ?? "";
        if (raw == c.Raw) return false;
        c.Raw = raw;
        var kind = c.Box == null ? InkRule.Kind.Attribute : InkRule.Kind.Pill;
        float v = InkRule.Shown(kind, raw);
        if (float.IsNaN(v) && raw.Length > 11) v = InkRule.Shown(kind, Dump.Plain(raw));
        if (c.Box == null)
        {
            if (!(v >= 1f && v <= 20f)) { Plain(c); return false; }
            c.Te.style.color = Hex(Scale.Attr(v));
            c.On = true;
            return true;
        }
        if (Ratings.Step(v) is not int step) { Plain(c); return false; }
        var col = Hex(Scale.Percentiles.At(step));
        var s = c.Box.style;
        s.backgroundColor = new Color(col.r, col.g, col.b, Fill);
        var rim = new Color(col.r, col.g, col.b, Rim);
        s.borderTopColor = rim; s.borderRightColor = rim; s.borderBottomColor = rim; s.borderLeftColor = rim;
        c.On = true;
        return true;
    }

    // As FM's classes have it.
    private static void Plain(Cell c)
    {
        if (!c.On) return;
        c.On = false;
        if (c.Box == null) { c.Te.style.color = StyleKeyword.Null; return; }
        var s = c.Box.style;
        s.backgroundColor = StyleKeyword.Null;
        s.borderTopColor = StyleKeyword.Null; s.borderRightColor = StyleKeyword.Null; s.borderBottomColor = StyleKeyword.Null; s.borderLeftColor = StyleKeyword.Null;
    }

    private static void Tell(T t, float now)
    {
        int found = 0, on = 0, bars = 0, painted = 0;
        string first = null;
        foreach (var s in t.Slots.Values)
        {
            if (s.Cells.Count > 0) found++;
            if (s.Bars != null) foreach (var b in s.Bars.Bars) { bars++; if (b.On != null) painted++; }
            foreach (var c in s.Cells) if (c.On) { on++; first ??= c.Raw; }
        }
        Note(ref _tableNotes, 8, $"{Names(t).Trim()}: {t.Slots.Count} cells{(t.ByRow ? " (by row)" : "")}, {found} with a figure, {on} coloured (first {first ?? "-"}){(bars > 0 ? $", {painted} of {bars} form bars" : "")}, {(now - t.BoundAt) * 1000f:0} ms after FM bound the table");
    }

    // ---- ratings outside tables ------------------------------------------------------------------------------------

    internal static bool Wants(string name) => name == "ValidRating";

    // From the census's walk: FM's average rating pill (#Expect > #ValidRating > #Background > #text).
    internal static void Notice(VisualElement e)
    {
        if (RatingInk.On || Loose.ContainsKey(e.Pointer) || Not.ContainsKey(e.Pointer)) return;
        bool training = Training(e, out string where, out var cell), leave = false;
        // Look's, unless the column's name says nothing of a rating
        if (cell != null) foreach (var t in Tables.Values) if (t.Slots.ContainsKey(cell.Pointer)) { leave = true; break; }
        var c = leave || training ? null : Pill(e);
        if (Not.Count > 600) Not.Clear();
        if (c == null) Not[e.Pointer] = e;
        else { Loose[e.Pointer] = c; Paint(c); }
        if (!leave) Note(ref _looseNotes, 10, $"rating {(c != null ? $"{c.Raw} coloured{(Ratings.Pct(Ratings.Parse(c.Raw)) is int p ? $" as the {Insight.Ord(p)}" : "")}" : "left to FM (" + (training ? "training" : "no pill") + ")")}, in {where ?? "a table"}");
    }

    // Is a pill (its #ValidRating) training's? where: the names around it, none for one in a table (cell), which never is.
    internal static bool Training(VisualElement valid, out string where, out VisualElement cell)
    {
        var chain = new List<VisualElement>();
        var names = new List<string>();
        where = null; cell = null;
        for (var a = valid.hierarchy.parent?.hierarchy.parent; a != null && chain.Count < 14; a = a.hierarchy.parent)
        {
            if (a.ClassListContains("streamed-table__cell")) { cell = a; return false; }
            chain.Add(a); names.Add(a.name ?? "");
        }
        where = "#" + string.Join(" < #", names.FindAll(x => x != ""));
        return Ratings.Training(names) || Review(chain);
    }

    // The training review's average: a line of two, its label and the rating
    private static bool Review(List<VisualElement> chain)
    {
        for (int i = 1; i < chain.Count && i < 4; i++)
        {
            var h = chain[i].hierarchy;
            if (h.childCount == 2 && chain[i].ClassListContains("margin-bottom-global-gap-large") && h[0].ClassListContains("margin-right-global-gap-small")) return true;
        }
        return false;
    }

    private static void LookLoose(float now)
    {
        bool fresh = _looseRat != Ratings.Version || _looseScale != Scale.Version;
        if (!fresh && now < _looseAt && now - Expand.LastClickAt > 1.5f) return;
        _looseAt = now + 0.1f;
        if (fresh) { _looseRat = Ratings.Version; _looseScale = Scale.Version; }
        bool prune = now >= _pruneAt;
        if (prune) _pruneAt = now + 5f;
        List<IntPtr> dead = null;
        foreach (var kv in Loose)
        {
            var c = kv.Value;
            try
            {
                if (fresh) c.Raw = null;
                Paint(c);
                // FM takes a hidden page's elements out of the panel and puts them back: kept for a minute
                if (prune) { c.Gone = c.Te.panel == null ? c.Gone + 1 : 0; if (c.Gone > 12) (dead ??= new()).Add(kv.Key); }
            }
            catch { (dead ??= new()).Add(kv.Key); }
        }
        if (dead != null) foreach (var d in dead) Loose.Remove(d);
    }
}
