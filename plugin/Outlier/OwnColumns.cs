using System;
using System.Collections.Generic;
using System.Diagnostics;
using HarmonyLib;
using SI.Bindable;
using SI.Translation;
using SI.UI;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;

namespace Outlier;

// 0.19, the Player Database's own views (owner 23 Dec 19:49: "Implement a range of new custom views instead of the existing FM
// views to better display relevant data for each - add our own columns if ones we want aren't available"). playerviews.py makes the
// views and columns in FM's own files. What it can't: a view's name and a column's heading are numbers of FM's translated words, and
// a cell can show FM's figures but not add them up. So here:
//  * the names, in the view menu (Menus holds a menu until it is final) and on its closed field;
//  * the headings, in our views; our own columns' in any view, as FM has no words for them;
//  * how the columns of our views stand (owner 24 Dec: "Column alignment tidying (where appropriate) and formatting would be nice"):
//    figures and their headings in the middle, the value's tag as wide as its column (Stand; which column is what: playerviews.stands);
//  * what our columns say (OwnRule): each cell carries FM's figures as hidden texts beside the text that is shown.
// All of it is texts FM has already made. Nothing is asked of FM and nothing is made or bound here. Off or broken: FM's nearest
// words as names and headings, a dash or an empty cell in the five columns that are sums, the eight areas empty and the rest in plain text.
internal static class OwnColumns
{
    private enum Kind { Sum, Grow, Cost, Demand, Time, Clubs, Missed, Area, Amount, Share, Two, Fit }
    private static readonly Dictionary<string, (Kind Kind, string[] In)> Known = new()
    {
        ["olr-npxgxa"] = (Kind.Sum, new[] { "olr-in-one", "olr-in-two" }),
        ["olr-grow"] = (Kind.Grow, new[] { "olr-in-now", "olr-in-later" }),
        ["olr-cost"] = (Kind.Cost, new[] { "olr-in-range", "olr-in-high", "olr-in-wage" }),
        ["olr-demand"] = (Kind.Demand, new[] { "olr-in-low", "olr-in-high" }),
        ["olr-time-left"] = (Kind.Time, null),
        ["olr-clubs"] = (Kind.Clubs, null),
        ["injuries-percent-missed-text"] = (Kind.Missed, null),
        ["asking-price"] = (Kind.Amount, null),
        ["min-fee-release-clause"] = (Kind.Amount, null),
        ["expected-goals-overperformance"] = (Kind.Two, null),
        ["portrait-name"] = (Kind.Fit, null),
        ["club-player-search"] = (Kind.Fit, null),
        ["position"] = (Kind.Fit, null),
    };

    private static readonly string[] AreaIn = { "olr-in-number", "olr-in-said" };

    private sealed class Col { public int Index; public string Id, Head; public float Room = float.NaN, Wide; public bool Cells; public Kind Kind; public string[] In; public int Next; }
    private sealed class Slot
    {
        public VisualElement E, Host;
        public TextElement Shown;
        public TextElement[] In;
        public string Raw, Wrote;
        public int Tries, NextTry;
        public float Room, Full; public bool Small;                           // Kind.Fit: the room it was fitted to, FM's size of its letters
    }
    // A column that doesn't stand as FM puts it
    private sealed class Row
    {
        public int Index; public string Id; public OwnRule.Stand How;
        public TextElement Head; public float By = float.NaN;                 // its heading, and how far the figures stand from the column's middle
        public int Next, Count = -1; public bool Again = true;
        public readonly Dictionary<IntPtr, VisualElement> Done = new();       // the cell -> what was set in it
    }
    private sealed class T
    {
        public readonly List<Row> Rows = new();
        public int FirstRow, Fitted; public bool Other;                              // Other: a column stands in another's place now
        public StreamedTable Table;
        public readonly List<Col> Cols = new();
        public readonly Dictionary<IntPtr, Slot> Slots = new();
        public int ColCount = -1, View, Frames, ScaleVer = -1, Said;
        public readonly OwnRule.Round Round = new();
        public float Hot, NextLook, ColsAt = -100f;
        public uint LookVer;
        public bool Told, Page;
        public SIDropdown Menu; public TextElement Field; public float FieldAt;
        public ScrollView Sv; public float Sx = float.NaN, Sy = float.NaN;
        public string Sample = "";
    }

    private static readonly Dictionary<IntPtr, T> Tables = new();
    private static readonly Dictionary<IntPtr, (StreamedListView L, float At)> Bound = new();
    private const double Ms = 0.25;
    private const uint SoftInk = Olr.Mute;                          // --olr text of second rank, as FM's dash
    private static OwnRule.Book _book;
    private static List<string> _fm;                                // FM's words for each of the book's views
    private static bool _on;
    private static int _notes, _errs, _menuNotes;

    private static void Note(ref int n, int cap, string s) { if (n++ < cap) Out.Line("ownviews: " + s); }

    public static void Install(Harmony h)
    {
        using (var s = typeof(OwnColumns).Assembly.GetManifestResourceStream("Outlier.data.views.txt"))
        {
            if (s == null) { Out.Line("ownviews: the list of names is not in the plugin: FM's words stay"); return; }
            using var r = new System.IO.StreamReader(s);
            _book = OwnRule.Read(r.ReadToEnd());
        }
        h.Patch(AccessTools.Method(typeof(StreamedListView), nameof(StreamedListView.BindToData)),
            postfix: new HarmonyMethod(typeof(OwnColumns), nameof(BindPostfix)));
        _on = true;
    }

    // As cheap as can be: FM is binding a table.
    private static void BindPostfix(StreamedListView __instance)
    {
        try
        {
            if (!_on || __instance == null || MatchMode.Live) return;
            float now = Time.realtimeSinceStartup;
            if (Tables.TryGetValue(__instance.Pointer, out var t)) { t.Hot = now + 1.5f; t.ColsAt = -100f; foreach (var r in t.Rows) r.Again = true; return; }
            if (Bound.Count < 64) Bound[__instance.Pointer] = (__instance, now);
        }
        catch { }
    }

    // ---- the view menu -----------------------------------------------------------------------------------------------

    // FM's words in the game's language. Empty while FM has none: asked again then.
    private static List<string> Words()
    {
        if (_fm != null) return _fm;
        var l = new List<string>(); bool all = true;
        foreach (var v in _book.Views)
        {
            string w = "";
            try { w = Dump.Plain(Fm.Text(new TranslationID { GameID = v.Fm }.GetTranslatedString() ?? "")); } catch { }
            all &= w != ""; l.Add(w);
        }
        if (all) _fm = l;
        return l;
    }

    // From Menus, with the texts of the rows of an open menu before anything is measured: our names on our views' rows.
    // True: names[] changed.
    internal static bool Menu(IReadOnlyList<TextElement> rows, List<string> names)
    {
        if (!_on || rows.Count < 5) return false;
        bool any = false;
        try
        {
            var fm = Words();
            if (!OwnRule.IsViews(names, _book, fm)) return false;
            for (int i = 0; i < names.Count; i++)
            {
                int k = fm.IndexOf(names[i]);
                if (k < 0 || names[i] == "" || rows[i] == null) continue;
                string own = _book.Views[k].Name;
                if (own == names[i]) continue;
                // a view saved by the user under one of FM's words stands below ours: only the first of a name is ours
                if (names.IndexOf(own) >= 0) continue;
                rows[i].text = own; names[i] = own; any = true;
            }
            if (any) Note(ref _menuNotes, 2, "the view menu: " + string.Join(", ", names));
        }
        catch (Exception e) { Note(ref _errs, 4, "the view menu keeps FM's words: " + Settings.FirstLine(e.Message)); }
        return any;
    }

    // The field that shows the view picked
    private static void Field(T t, float now)
    {
        if (!t.Page || now < t.FieldAt) return;
        t.FieldAt = now + (now < t.Hot ? 0f : 0.25f);
        if (t.Menu == null || t.Menu.panel == null) { t.Field = null; t.Menu = t.Table.FindNearestViewDropdown(t.Table); }
        if (t.Menu == null) { t.FieldAt = now + 0.5f; return; }
        if (t.Field == null || t.Field.panel == null) t.Field = t.Menu.Q("text", (string)null)?.TryCast<TextElement>();
        if (t.Field == null || t.View == 0) return;
        string own = _book.View(t.View), is_ = t.Field.text ?? "";
        if (own == null || is_ == own) return;
        // only over FM's word for this very view: between two views the field may be ahead of the table
        int k = Words().IndexOf(Dump.Plain(is_));
        if (k >= 0) t.Field.text = _book.Views[k].Name;
    }

    // ---- the table ---------------------------------------------------------------------------------------------------

    public static void Tick(float now)
    {
        if (!_on) return;
        if (Bound.Count > 0) CheckBound(now);
        if (Tables.Count == 0) return;
        List<IntPtr> dead = null;
        long until = TableFill.Budget(Ms);
        foreach (var kv in Tables)
        {
            try { if (!Look(kv.Value, now, until)) (dead ??= new()).Add(kv.Key); }
            catch (Exception e) { (dead ??= new()).Add(kv.Key); Note(ref _errs, 4, "dropped a table: " + Settings.FirstLine(e.Message)); }
        }
        if (dead != null) foreach (var d in dead) { Clear(Tables[d]); Undo(Tables[d]); Tables.Remove(d); }     // FM may show the page again with another view
    }

    private static void CheckBound(float now)
    {
        long until = TableFill.Budget(0.15);
        List<IntPtr> done = null;
        foreach (var kv in Bound)
        {
            if (Stopwatch.GetTimestamp() > until) break;
            var (l, at) = kv.Value;
            bool drop = true;
            try
            {
                if (l.panel == null) drop = now - at > 1f;                     // bound before it was put on screen: once it is
                else if (l.TryCast<StreamedTable>() is { } st)
                {
                    var t = new T { Table = st };
                    if (!Columns(t, now)) drop = now - at > 2f;
                    // a table without a column of ours is kept only where the view can change to one that has
                    else if (t.Cols.Count > 0 || t.Page) { StandList(t); if (Tables.Count >= 16) { foreach (var o in Tables.Values) Undo(o); Tables.Clear(); } t.Hot = now + 1.5f; Tables[st.Pointer] = t; }
                }
            }
            catch { }
            if (drop) (done ??= new()).Add(kv.Key);
        }
        if (done != null) foreach (var k in done) Bound.Remove(k);
    }

    // The view on show and which of its columns are ours. False: FM has not set them yet.
    private static bool Columns(T t, float now)
    {
        t.ColsAt = now;
        var cols = t.Table.m_columns;
        int n = cols?.Count ?? 0;
        if (n == 0) return false;
        t.ColCount = n;
        t.View = 0;
        t.Page = (t.Table.m_streamedTableViewSettingsCollection?.name ?? "") == "PlayerSearchResultsViewCollection";   // ours; the shortlist's views share FM's words
        if (t.Page)
        {
            var v = t.Table.m_streamedTableView;
            if (v is not null && !v.IsCustomView) { int id = v.ViewName.GameID; if (_book.View(id) != null) t.View = id; }
        }
        t.Cols.Clear();
        for (int i = 0; i < n; i++)
        {
            string id = cols[i]?.ColumnID;
            if (string.IsNullOrEmpty(id)) continue;
            var c = new Col { Index = i, Id = id, Head = _book.Head(t.View, id) };
            if (id.StartsWith("olr-area-", StringComparison.Ordinal)) { c.Cells = true; c.Kind = Kind.Area; c.In = AreaIn; }
            else if (Known.TryGetValue(id, out var k) && (k.Kind is not (Kind.Missed or Kind.Amount or Kind.Two or Kind.Fit) || t.View != 0)) { c.Cells = true; c.Kind = k.Kind; c.In = k.In; }
            else if (t.View != 0 && id.StartsWith("chalkboard-stats-", StringComparison.Ordinal) && c.Head != null && c.Head.EndsWith('%')) { c.Cells = true; c.Kind = Kind.Share; }
            if (c.Head != null || c.Cells) t.Cols.Add(c);
        }
        return true;
    }

    // The columns to put in place. Only in our own views: a saved view and FM's other tables stay as they are.
    private static void StandList(T t)
    {
        Undo(t);
        var cols = t.Table.m_columns;
        for (int i = 0; t.View != 0 && i < cols.Count; i++)
            if (cols[i]?.ColumnID is { Length: > 0 } id && _book.Stands.TryGetValue(id, out var how)) t.Rows.Add(new Row { Index = i, Id = id, How = how });
    }

    private static string Names(T t) { var s = new System.Text.StringBuilder().Append(t.View).Append(' ').Append(t.ColCount); foreach (var c in t.Cols) s.Append(' ').Append(c.Index).Append(c.Id); return s.ToString(); }

    // False: the table is gone.
    private static bool Look(T t, float now, long until)
    {
        if (t.Table.panel == null) return false;
        if (!t.Table.areAncestorsAndSelfDisplayed) return true;
        uint ver = Ui.Ver(t.Table);
        bool changed = ver == 0 || ver != t.LookVer, fresh = t.ScaleVer != Scale.Version;
        if (!changed && !fresh && now >= t.Hot && (t.Told || t.Cols.Count == 0)) return true;                 // nothing on this panel has changed since the last look
        bool moved = changed && Scrolled(t, now);
        if (!fresh && !moved && now >= t.Hot && now < t.NextLook) return true;
        t.NextLook = now + 0.1f;
        t.Frames++;
        if (now - t.ColsAt > 0.5f || (t.Table.m_columns?.Count ?? 0) != t.ColCount)
        {
            string was = Names(t);
            if (!Columns(t, now)) return true;
            if (Names(t) != was || t.Other || t.Rows.Count == 0 && t.View != 0) { Clear(t); StandList(t); t.Round.Drop(); t.Said = 0; t.Fitted = 0; t.Told = false; t.Sample = ""; t.Hot = now + 1.5f; }
        }
        if (fresh) { t.ScaleVer = Scale.Version; t.Round.Drop(); foreach (var s in t.Slots.Values) s.Raw = null; }
        Heads(t);
        Field(t, now);
        // one round of them, over as many looks as it takes
        int n = t.Cols.Count;
        bool all = t.Round.Go(n, ver, i => !t.Cols[i].Cells || Column(t, t.Cols[i], until), () => Stands(t, until));
        if (all) t.LookVer = t.Round.Ver; else t.Hot = Mathf.Max(t.Hot, now + 0.1f);   // the rest next frame
        if (!t.Told && now >= t.Hot && n > 0) { t.Told = true; Note(ref _notes, 24, $"{(t.View == 0 ? "a saved view" : _book.View(t.View))}: {n} columns of ours, {t.Slots.Count} cells, {t.Said} filled in, {t.Fitted} texts made smaller to fit{Cut(t)}; {Stood(t)}; {t.Sample}"); }
        return true;
    }

    // The view changed. FM may use a cell's text again in another column: its colour goes back to FM's.
    private static void Clear(T t)
    {
        foreach (var s in t.Slots.Values)
            try { if (s.Small) s.Shown.style.fontSize = StyleKeyword.Null; if (s.In == null && s.Wrote != null && s.Shown?.panel != null) Ink(s.Shown, null); } catch { }
        t.Slots.Clear();
    }

    // ---- how the columns stand ---------------------------------------------------------------------------------------

    // False: not round yet.
    private static bool Stands(T t, long until)
    {
        int n = t.Rows.Count;
        for (int k = 0; k < n; k++)
        {
            int i = (t.FirstRow + k) % n;
            if (Stand(t, t.Rows[i], until)) continue;
            t.FirstRow = i; return false;
        }
        return true;
    }

    private static bool Stand(T t, Row r, long until)
    {
        if (Stopwatch.GetTimestamp() > until) return false;
        var cols = t.Table.m_columns;
        if (r.Index >= cols.Count) return true;
        var col = cols[r.Index];
        // moved by the user, or another in its place: all of them are looked for again
        if (col?.ColumnID != r.Id) { t.Other = true; t.ColsAt = -100f; return true; }
        if (r.How.Mid) Under(r, col);
        int n = Cells(t, r.Index, out var cells, out var rows);
        // the rows are used again for other players and keep what was set: only new ones are looked for
        if (!r.Again && n == r.Count) return true;
        if (n != r.Count) { r.Count = n; r.Again = true; r.Next = 0; }
        bool whole = true;
        for (; r.Next < n && r.Next < 400; r.Next++)
        {
            if (Stopwatch.GetTimestamp() > until) return false;
            var e = CellAt(r.Index, r.Next, cells, rows);
            if (e == null || r.Done.TryGetValue(e.Pointer, out var was) && was.parent != null) continue;
            if (e.hierarchy.childCount == 0) { whole = false; continue; }      // FM puts a cell's content in after the cell
            var c = e.hierarchy[0];
            if (r.How.Gap) e.style.paddingRight = 8f;
            else if (r.How.Tag)
            {
                c = e.Q(TagName, (string)null);
                if (c == null) { whole = false; continue; }
                c.style.flexGrow = 1f; c.style.justifyContent = Justify.FlexStart; c.style.marginRight = RailFold.On ? 3f : 8f;
                if (RailFold.On) { c.style.paddingLeft = 4f; c.style.paddingRight = 4f; }     // "£219M - £268M" whole; a wider column would cost a view one of its others
            }
            else if (r.How.Mid)
            {
                c.style.alignSelf = Align.Center; c.style.width = StyleKeyword.Auto; c.style.maxWidth = Length.Percent(100f);
                Shift(c, r.By);
            }
            if (r.How.Up) e.AddToClassList(UpClass);
            r.Done[e.Pointer] = c;
        }
        r.Next = 0; r.Again = !whole;
        return true;
    }
    private const string TagName = "data_display-cell-icon-string-transfer-value-unpacked", UpClass = "olr-cell-up";

    // The heading goes to the middle of the room FM gives it, and the figures under that
    private static void Under(Row r, StreamedTable.Column col)
    {
        var te = col?.Header?.TextLabel; var pane = col?.HeaderElement;
        if (te == null || pane == null) return;
        if (r.Head == null || r.Head.Pointer != te.Pointer) { r.Head = te; te.style.unityTextAlign = TextAnchor.MiddleCenter; }
        Rect h = te.worldBound, p = pane.worldBound;
        float scale = pane.layout.width > 0 ? p.width / pane.layout.width : 0;
        if (!(h.width > 0) || !(scale > 0)) return;
        float by = OwnRule.Under(p.x, p.width, h.x, h.width, scale);
        if (by == r.By) return;
        r.By = by;
        foreach (var c in r.Done.Values) Shift(c, by);
    }

    // What still ends in "...", for the log
    private static string Cut(T t)
    {
        int n = 0; string first = "";
        foreach (var s in t.Slots.Values)
            try { if (s.Full > 0 && s.Shown?.panel != null && s.Shown.isElided && n++ == 0) first = $" (\"{s.Shown.text}\" has {s.Shown.layout.width:0} of the {s.Room:0} measured, letters {s.Shown.resolvedStyle.fontSize:0.0} of {s.Full:0.0})"; } catch { }
        return $", {n} still cut{first}";
    }

    private static string Stood(T t)
    {
        int cells = 0, open = 0; string by = "";
        foreach (var r in t.Rows) { cells += r.Done.Count; if (r.Again) open++; if (r.How.Mid && by.Length < 60) by += " " + r.By.ToString("0", System.Globalization.CultureInfo.InvariantCulture); }
        return $"{t.Rows.Count} columns put in place, {cells} cells, {open} not whole, figures moved{by}";
    }

    private static void Shift(VisualElement c, float by) { if (!float.IsNaN(by)) c.style.translate = new StyleTranslate(new Translate(by, 0f)); }

    // Another view: FM may use the cells and headings again for other columns, so they go back to how it made them.
    private static void Undo(T t)
    {
        foreach (var r in t.Rows)
        {
            try { if (r.Head != null) r.Head.style.unityTextAlign = StyleKeyword.Null; } catch { }
            foreach (var c in r.Done.Values)
                try
                {
                    if (r.How.Gap) { if (c.parent != null) c.parent.style.paddingRight = StyleKeyword.Null; }
                    else if (r.How.Tag) { c.style.flexGrow = StyleKeyword.Null; c.style.justifyContent = StyleKeyword.Null; c.style.marginRight = StyleKeyword.Null; c.style.paddingLeft = StyleKeyword.Null; c.style.paddingRight = StyleKeyword.Null; }
                    else if (r.How.Mid) { c.style.alignSelf = StyleKeyword.Null; c.style.width = StyleKeyword.Null; c.style.maxWidth = StyleKeyword.Null; c.style.translate = StyleKeyword.Null; }
                    if (r.How.Up) c.parent?.RemoveFromClassList(UpClass);
                }
                catch { }
        }
        t.Rows.Clear(); t.FirstRow = 0; t.Other = false;
    }

    private static bool Scrolled(T t, float now)
    {
        t.Sv ??= t.Table.ListElement?.m_scrollView;
        if (t.Sv == null) return false;
        var so = t.Sv.scrollOffset;
        if (so.x == t.Sx && so.y == t.Sy) return false;
        t.Sx = so.x; t.Sy = so.y; t.Hot = Mathf.Max(t.Hot, now + 0.6f);
        foreach (var s in t.Slots.Values) { s.Tries = 0; s.NextTry = 0; }      // the row is another player's: what was missing may be there
        return true;
    }

    // FM sets a heading when it makes or binds the column, and again when the view changes.
    private static void Heads(T t)
    {
        var cols = t.Table.m_columns;
        foreach (var c in t.Cols)
        {
            if (c.Head == null || c.Index >= cols.Count) continue;
            var te = cols[c.Index]?.Header?.TextLabel;
            if (te == null) continue;
            string is_ = te.text;
            if (is_ != c.Head) te.text = c.Head;
        }
    }

    // How many cells a column has, and where they are
    private static int Cells(T t, int col, out Il2CppSystem.Collections.Generic.List<StreamedTable.Cell> cells, out VisualElement rows)
    {
        cells = t.Table.m_columns[col]?.Cells; rows = null;
        int n = cells?.Count ?? 0;
        if (n > 0) return n;
        // FM keeps no list of this column's cells: they stand in its rows in the columns' order (as CellColour)
        var cc = t.Table.ListElement?.m_scrollView?.contentContainer;
        if (cc == null) return 0;
        rows = TableFill.RowsIn(cc);
        return rows.hierarchy.childCount;
    }

    private static VisualElement CellAt(int col, int i, Il2CppSystem.Collections.Generic.List<StreamedTable.Cell> cells, VisualElement rows)
    {
        if (rows == null) return cells[i];
        var h = rows.hierarchy[i].hierarchy;
        return col < h.childCount ? h[col] : null;
    }

    private static bool Column(T t, Col col, long until)
    {
        if (col.Index >= t.Table.m_columns.Count) return true;
        int n = Cells(t, col.Index, out var cells, out var rows);
        for (; col.Next < n && col.Next < 400; col.Next++)
        {
            if (Stopwatch.GetTimestamp() > until) return false;
            var e = CellAt(col.Index, col.Next, cells, rows);
            if (e != null) One(t, col, e, col.Next);
        }
        col.Next = 0;
        return true;
    }

    private static void One(T t, Col col, VisualElement e, int i)
    {
        if (!t.Slots.TryGetValue(e.Pointer, out var s)) t.Slots[e.Pointer] = s = new Slot { E = e, In = col.In == null ? null : new TextElement[col.In.Length] };
        if (s.Shown != null && s.Shown.panel == null || s.Host != null && s.Host.panel == null) { s.Shown = null; s.Host = null; s.Raw = null; s.Tries = 0; s.NextTry = 0; if (s.In != null) Array.Clear(s.In, 0, s.In.Length); }
        if (col.Kind == Kind.Fit) { Fit(t, col, s); return; }
        // FM's price cell has a text for a price and one for none, and shows one of them
        if (col.Kind == Kind.Amount && s.Shown != null && !s.Shown.areAncestorsAndSelfDisplayed) { s.Shown = null; s.Raw = null; s.Wrote = null; s.Tries = 0; s.NextTry = 0; }
        if (!Whole(s) && t.Frames >= s.NextTry) { s.NextTry = t.Frames + (++s.Tries < 8 ? 1 : 10); Find(col, s); }
        if (s.Shown == null) return;

        if (s.In == null)
        {
            // the text is FM's own: what stands there is either FM's or what was put over it
            string now = s.Shown.text ?? "";
            if (now == s.Wrote && s.Raw != null) return;
            string raw = s.Raw == null && now == s.Wrote ? null : now;
            s.Raw = now;
            string p = Plain(now);
            if (col.Kind == Kind.Missed && p != "") Say(t, col, s, OwnRule.Missed(p), p);      // red goes by the skin's colours: also when they change
            else if (raw == null) return;                                      // colours changed: the words are done already
            else if (p == "") { s.Wrote = now; Ink(s.Shown, null); }           // not filled in yet
            else Say(t, col, s, col.Kind switch
            {
                Kind.Time => OwnRule.TimeLeft(p), Kind.Amount => OwnRule.Amount(p), Kind.Share => new(OwnRule.Share(p), OwnRule.Tone.Plain), Kind.Two => new(OwnRule.Two(p), OwnRule.Tone.Plain), _ => OwnRule.Clubs(p),
            }, p);
            return;
        }
        string all = "";
        for (int k = 0; k < s.In.Length; k++) all += (k == 0 ? "" : "\n") + Value(s.In[k]);
        if (all == s.Raw) return;
        s.Raw = all;
        var g = all.Split('\n');
        if (col.Kind == Kind.Area)
        {
            int v = OwnRule.Area(g[0], g[1]);
            string says = v == 0 ? "-" : v.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (s.Shown.text != says) s.Shown.text = says;
            Ink(s.Shown, v == 0 ? SoftInk : Scale.Attr(v));
            if (v > 0) t.Said++;
            Tell(t, col, all, says, v > 0 || g[0] != "" || g[1] != "");
            return;
        }
        Say(t, col, s, col.Kind switch
        {
            Kind.Sum => OwnRule.Sum(g[0], g[1]),
            Kind.Grow => OwnRule.Grow(g[0], g[1]),
            Kind.Cost => OwnRule.Cost(g[0], g[1], g[2]),
            _ => OwnRule.Demand(g[0], g[1]),
        }, all);
    }

    private static readonly Dictionary<string, float> FullSize = new();     // FM's own size of a column's letters, the most ever read

    // A player's name, a club or a list of positions that is wider than its column stands whole, in smaller letters
    private static void Fit(T t, Col col, Slot s)
    {
        if (s.Shown == null)
        {
            if (t.Frames < s.NextTry) return;
            s.NextTry = t.Frames + (++s.Tries < 8 ? 1 : 10);
            s.Shown = s.E.Q(col.Id == "position" ? "text" : "primary-text", (string)null)?.TryCast<TextElement>();
            // a player on loan has a name of its own in the row (loans.py), which FM itself makes narrower. FM keeps both once each was
            // shown, so that one is never the name to look after: another player comes into the row, and it is put away
            if (s.Shown != null && col.Id == "portrait-name" && OnLoan(s.Shown, s.E)) s.Shown = null;
            if (s.Shown == null) return;
        }
        string now = s.Shown.text ?? "";
        float wide = s.E.layout.width;
        if (float.IsNaN(col.Room) || wide > 0 && Mathf.Abs(wide - col.Wide) > 0.5f)
        {
            // the same for every cell of the column, until FM gives the column another width: it does so after a view's cells are in
            Rect e = s.E.worldBound, h = s.Shown.worldBound;
            if (now == "" || !(wide > 0) || !(e.width > 0) || !(h.width > 0)) return;
            col.Room = Mathf.Floor((e.xMax - h.x) * wide / e.width) - (col.Id == "portrait-name" ? 6f : 12f);
            col.Wide = wide;
        }
        if (now == s.Raw && s.Room == col.Room)
        {
            // FM still ends it in "...", so it has less room than was measured: half a size down, once it has been drawn at this one
            if (s.Full == 0 || t.Frames < s.NextTry || !s.Shown.isElided) return;
            float less = s.Shown.resolvedStyle.fontSize - 0.5f;
            if (less < 10f) return;
            s.Shown.style.fontSize = less; s.NextTry = t.Frames + 3;
            if (!s.Small) { s.Small = true; t.Fitted++; }
            return;
        }
        float size = 0;
        if (!OwnRule.Short(now, col.Room))
        {
            float is_ = s.Shown.resolvedStyle.fontSize;
            if (!(is_ > 0)) return;
            // letters put back to FM's size still read as the smaller ones until FM has styled them again
            if (s.Full == 0) { FullSize.TryGetValue(col.Id, out float most); FullSize[col.Id] = s.Full = Mathf.Max(is_, most); }
            float need = s.Shown.MeasureTextSize(now, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x * s.Full / is_;
            size = OwnRule.Fit(need, col.Room, s.Full);
        }
        s.Raw = now; s.Room = col.Room; s.NextTry = t.Frames + 3;
        if (size > 0) { s.Shown.style.fontSize = size; s.Small = true; t.Fitted++; }
        else if (s.Small) { s.Shown.style.fontSize = StyleKeyword.Null; s.Small = false; }
    }

    private static bool OnLoan(VisualElement e, VisualElement cell)
    {
        for (e = e.hierarchy.parent; e != null && e.Pointer != cell.Pointer; e = e.hierarchy.parent) if (e.ClassListContains("olr-fin-whole")) return true;
        return false;
    }

    private static void Say(T t, Col col, Slot s, OwnRule.Said said, string from)
    {
        if (s.Shown.text != said.Text) s.Shown.text = said.Text;
        s.Wrote = said.Text;
        Ink(s.Shown, Tone(said.Tone));
        t.Said++;
        Tell(t, col, from, said.Text, said.Text != "-" || col.In != null && from.Trim('\n', '-') != "");      // also what we could make nothing of
    }

    // One line a column in the log: what FM gave and what it became
    private static void Tell(T t, Col col, string from, string says, bool worth)
    {
        if (worth && t.Sample.Length < 600 && !t.Sample.Contains(col.Id)) t.Sample += $"{col.Id} \"{from.Replace("\n", "\" \"")}\" = {says}; ";
    }

    private static bool Whole(Slot s)
    {
        if (s.Shown == null) return false;
        if (s.In != null) foreach (var x in s.In) if (x == null || x.panel == null) return false;
        return true;
    }

    // FM puts a cell's content in after the cell, and a value's side when there first is one.
    private static void Find(Col col, Slot s)
    {
        if (col.In == null) { s.Shown ??= Text(s.E, 0, col.Kind == Kind.Amount); return; }
        s.Host ??= s.E.Q("olr-own", (string)null);
        if (s.Host == null) return;
        s.Shown ??= s.Host.Q("olr-own-text", (string)null)?.TryCast<TextElement>();
        if (s.In == null) return;
        for (int k = 0; k < s.In.Length; k++)
            if (s.In[k] == null || s.In[k].panel == null) s.In[k] = s.Host.Q(col.In[k], (string)null)?.TryCast<TextElement>();
    }

    private static TextElement Text(VisualElement e, int deep, bool seen = false)
    {
        if (e == null || deep > 8 || seen && deep > 0 && e.resolvedStyle.display == DisplayStyle.None) return null;
        if (e.TryCast<TextElement>() is { } te) return te;
        for (int i = 0; i < e.hierarchy.childCount && i < 6; i++) if (Text(e.hierarchy[i], deep + 1, seen) is { } r) return r;
        return null;
    }

    // One of FM's hidden figures. Its side is put away, not taken away, when the next player has no such value.
    private static string Value(TextElement te) => te == null || te.panel == null || !te.areAncestorsAndSelfDisplayed ? "" : Plain(te.text).Replace('\n', ' ');

    private static string Plain(string s) => string.IsNullOrEmpty(s) ? "" : (s.Length > 11 || s.IndexOf('<') >= 0 || s.IndexOf('\x02') >= 0 ? Dump.Plain(Fm.Text(s)) : s).Trim();

    private static uint? Tone(OwnRule.Tone t) => t switch
    {
        OwnRule.Tone.Bad => Scale.Attr(1), OwnRule.Tone.Warn => Scale.Attr(10), OwnRule.Tone.Better => Scale.Attr(14), OwnRule.Tone.Good => Scale.Attr(16),
        OwnRule.Tone.Soft => SoftInk, _ => null,
    };

    private static void Ink(TextElement te, uint? rgb)
    {
        if (rgb is uint c) te.style.color = Hex(c); else te.style.color = StyleKeyword.Null;
    }
}
