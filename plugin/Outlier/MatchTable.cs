using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using BepInEx;
using HarmonyLib;
using SI.Bindable;
using SI.Translation;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;

namespace Outlier;

// After 0.18, Tactics during a match (matchtactics.py, drawing 11 of "Overhaul the match day screens"). The table, its columns and the
// foot are FM's files with FM's figures. What they can't hold is done here, and only while that table is on screen in a match:
//  * our headings and the view's name, as FM has them only as numbers of its own translated words (OwnColumns.cs rests in a match);
//  * Match view picked for the player once, for each of the page's three tables. After that the choice is theirs, and FM keeps it;
//  * "Nothing to note at this time" and the bench's dashes out of sight in What stands out;
//  * who comes on and who goes off, written out where FM only shows that changes wait for Confirm.
// Texts FM has already made are read, nothing is asked of FM. Off or broken: FM's nearest words over the columns, FM's view as it was
// picked, and "Changes wait for Confirm" without names.
internal static class MatchTable
{
    private sealed class T
    {
        public StreamedTable Table; public SIDropdown Menu; public TextElement Field;
        public string Set = "";                                         // the collection its views come from: one for each of the three tables
        public List<(int Index, string Id)> Ours = new(); public int Says = -1, Man = -1, Cols;
        public bool View, Open; public float Hot, Next, ColsAt = -100f, Picked = -1f, BarAt; public int Was = -1;
        public uint Ver;
        public VisualElement Line; public TextElement Words; public readonly List<VisualElement> Names = new(); public string Said;
        public readonly MatchTableRule.Eleven Eleven = new();
        public readonly Dictionary<IntPtr, TextElement> Texts = new(), Places = new(), Mans = new(), Nos = new();      // by the cell they stand in: FM keeps its rows
    }

    private static T _t;
    private static readonly List<(StreamedListView L, float At)> New = new();      // bound just now: which one is it?
    private static HashSet<string> _done;                                // tables Match view has been picked for
    private static bool _on;
    private static int _notes, _errs;
    private static string FilePath => Path.Combine(Paths.ConfigPath, "outlier-matchview.txt");

    private static void Note(string s) { if (_notes++ < 12) Out.Line("matchtable: " + s); }

    public static void Install(Harmony h)
    {
        h.Patch(AccessTools.Method(typeof(StreamedListView), nameof(StreamedListView.BindToData)), postfix: new HarmonyMethod(typeof(MatchTable), nameof(BindPostfix)));
        _on = true;
    }

    // FM is binding a list: as little as can be
    private static void BindPostfix(StreamedListView __instance)
    {
        if (!MatchMode.Live || !_on || __instance == null) return;
        try
        {
            if (_t != null && _t.Table.Pointer == __instance.Pointer) { _t.Hot = Time.realtimeSinceStartup + 1.5f; _t.ColsAt = -100f; return; }
            if (__instance.TryCast<StreamedTable>() == null) return;
            if (New.Count < 12) New.Add((__instance, Time.realtimeSinceStartup));
        }
        catch { }
    }

    public static void Tick(float now)
    {
        if (!_on) return;
        if (!MatchMode.Live) { _t = null; if (New.Count > 0) New.Clear(); return; }
        try
        {
            for (int i = New.Count - 1; i >= 0; i--) if (Meet(New[i].L, now - New[i].At, now)) New.RemoveAt(i);
            if (_t != null && !Look(_t, now)) _t = null;
        }
        catch (Exception e) { _t = null; New.Clear(); if (_errs++ < 4) Out.Line("matchtable: " + Settings.FirstLine(e.Message)); if (_errs > 6) _on = false; }
    }

    // Is what FM bound the table of Tactics in a match? Its views' file says so.
    // True: nothing more to find out about it
    private static bool Meet(StreamedListView list, float age, float now)
    {
        var table = list.TryCast<StreamedTable>();
        string set = table?.m_streamedTableViewSettingsCollection?.name ?? "";
        if (table == null || age > 2f || set != "" && !Mine(set)) return true;
        if (set == "" || table.panel == null || (table.m_columns?.Count ?? 0) == 0) return false;
        _t = new T { Table = table, Hot = now + 1.5f };
        return true;
    }

    private static bool Mine(string set) => set.StartsWith("TacticTeamSelectionTableViewCollection", StringComparison.Ordinal) && set.EndsWith("InMatch", StringComparison.Ordinal);

    // False: the table is gone.
    private static bool Look(T t, float now)
    {
        if (t.Table.panel == null) { Plain(t); return false; }
        if (TabKeep.Aside) return true;                                      // beside the screen: Team Instructions are open
        if (MatchShape.Up)
        {
            // out of sight under Outlier's own page, which reads the roles in it and presses its lists: only its view is seen to
            if (t.Said != null) Plain(t); if (now < t.Next) return true;
            t.Next = now + 0.25f; if (t.Table.areAncestorsAndSelfDisplayed) { Columns(t, now); Pick(t, now); }
            return true;
        }
        bool open = t.Menu != null && t.Menu.panel != null && t.Menu.IsOpen;
        if (open && !t.Open) { t.Next = 0f; t.Hot = Mathf.Max(t.Hot, now + 0.4f); }      // before the list is seen
        t.Open = open;
        if (now < t.Next) return true;
        uint ver = Ui.Ver(t.Table);
        bool due = t.Picked >= 0 || t.Eleven.Settling;
        if (ver != 0 && ver == t.Ver && now >= t.Hot && !due) return true;      // nothing on the screen has changed
        t.Next = open && now < t.Hot ? 0f : now + (now < t.Hot ? 0.05f : 0.25f); t.Ver = ver;
        bool shown = t.Table.areAncestorsAndSelfDisplayed;
        if (shown)
        {
            if (now - t.ColsAt > 0.5f || (t.Table.m_columns?.Count ?? 0) != t.Cols) Columns(t, now);
            Heads(t); Names(t); Pick(t, now); Quiet(t);
        }
        if (MatchShape.Speaks) { if (t.Said != null) Plain(t); } else Bar(t, now, shown);
        return true;
    }

    private static void Columns(T t, float now)
    {
        t.ColsAt = now;
        var cols = t.Table.m_columns; int n = t.Cols = cols?.Count ?? 0;
        string set = t.Table.m_streamedTableViewSettingsCollection?.name ?? ""; if (set != t.Set) { t.Set = set; t.Hot = now + 1.5f; t.Picked = -1f; t.Was = -1; }
        var v = t.Table.m_streamedTableView; bool ours = v is not null && !v.IsCustomView && MatchTableRule.Fms.Contains(v.ViewName.GameID);
        if (ours != t.View) t.Hot = now + 1.5f;
        t.View = ours; t.Ours.Clear(); var order = Order(t.Table); t.Says = order.GetValueOrDefault(MatchTableRule.Says, -1); t.Man = order.GetValueOrDefault("name", -1);
        for (int i = 0; i < n; i++)
        {
            string id = cols[i]?.ColumnID ?? "";
            if (MatchTableRule.Heads.ContainsKey(id)) t.Ours.Add((i, id));
        }
    }

    // FM writes a heading when it makes or binds the column, and again when the view changes
    private static void Heads(T t)
    {
        var cols = t.Table.m_columns;
        foreach (var (i, id) in t.Ours)
        {
            if (i >= cols.Count || cols[i]?.Header?.TextLabel is not { } te) continue;
            string own = MatchTableRule.Heads[id], now = te.text;
            if (!string.IsNullOrEmpty(now) && now != own) te.text = own;
        }
    }

    private static string[] _fm;                                        // "Selection Info", in the game's language
    private static string[] Fms() => _fm ??= Asked();
    private static string[] Asked()
    {
        var l = new List<string>();
        foreach (int id in MatchTableRule.Fms) try { if (Dump.Plain(Fm.Text(new TranslationID { GameID = id }.GetTranslatedString() ?? "")) is { Length: > 0 } s && !l.Contains(s)) l.Add(s); } catch { }
        return l.Count > 0 ? l.ToArray() : null;
    }

    // our view's name on the field, and on its row while the list is open
    private static void Names(T t)
    {
        if (t.Menu == null || t.Menu.panel == null) { t.Field = null; t.Menu = t.Table.m_viewDropdown ?? t.Table.FindNearestViewDropdown(t.Table); }
        if (t.Menu == null || Fms() is not { } fm) return;
        if (t.Field == null || t.Field.panel == null) t.Field = t.Menu.Q("text", (string)null)?.TryCast<TextElement>();
        if (t.View && t.Field != null && Is(fm, t.Field.text)) t.Field.text = MatchTableRule.View;
        if (t.Menu.IsOpen && t.Menu.m_streamedDropdownList is { } list) First(list, fm, 0);
    }

    private static bool Is(string[] fm, string s) => !string.IsNullOrEmpty(s) && Array.IndexOf(fm, Dump.Plain(s)) >= 0;

    // FM's own views stand first in the list: a view the player saved under the same words is below and keeps them
    private static bool First(VisualElement e, string[] fm, int deep)
    {
        if (e.TryCast<TextElement>() is { } te)
        {
            if (te.text == MatchTableRule.View) return true;
            if (!Is(fm, te.text)) return false;
            te.text = MatchTableRule.View; return true;
        }
        for (int i = 0; deep < 16 && i < e.hierarchy.childCount && i < 60; i++) if (First(e.hierarchy[i], fm, deep + 1)) return true;
        return false;
    }

    // ---- picked once ---------------------------------------------------------------------------------------------------------------

    private static HashSet<string> Done()
    {
        if (_done != null) return _done;
        _done = new HashSet<string>(StringComparer.Ordinal);
        try { if (File.Exists(FilePath)) foreach (var l in File.ReadAllLines(FilePath)) if (l.Trim() is { Length: > 0 } s && s[0] != '#') _done.Add(s); } catch (Exception e) { Note("what was picked could not be read: " + Settings.FirstLine(e.Message)); }
        return _done;
    }

    private static void Keep(string set)
    {
        Done().Add(set);
        try { File.WriteAllLines(FilePath, new[] { "# The tables on Tactics during a match that Match view was picked for. Delete a line to have it picked again." }.Concat(_done)); }
        catch (Exception e) { Note("what was picked could not be kept: " + Settings.FirstLine(e.Message)); }
    }

    private static void Pick(T t, float now)
    {
        if (t.Picked >= 0)
        {
            if (!t.View && now - t.Picked < 1.5f) return;
            // the first in the list was not our view: what the player had, again
            if (!t.View && t.Was > 0 && t.Menu != null && t.Was < t.Menu.ChoicesCount) t.Menu.TriggerSelectionEvent(t.Was);
            Note(t.View ? $"Match view picked for {t.Set}, this once" : $"Match view could not be picked for {t.Set}: it is in the view menu");
            t.Picked = -1f; return;
        }
        if (t.Set == "" || t.Cols == 0 || t.Menu == null || t.Menu.IsOpen || t.Menu.ChoicesCount == 0 || Done().Contains(t.Set)) return;
        if (t.View) { Keep(t.Set); return; }
        t.Was = t.Menu.SelectedIndex; Keep(t.Set);                      // first of all: should FM not like it, it isn't tried again
        if (t.Was <= 0) { Note($"{t.Set}: the player's own view stands first; left as it is"); return; }
        t.Picked = now; t.Menu.TriggerSelectionEvent(0);
    }

    // ---- the rows ------------------------------------------------------------------------------------------------------------------

    // For Outlier's own page over this table (MatchShape): its rows, and which column stands where
    internal static VisualElement Seen(StreamedTable table, out Dictionary<string, int> cols)
    {
        cols = null; if (table?.panel == null || Rows(table) is not { } rows) return null;
        cols = Order(table); return rows;
    }
    // FM makes a row's cells in the order of these
    private static Dictionary<string, int> Order(StreamedTable table)
    {
        var all = table.m_columnIDs; int n = all?.Count ?? 0; var cols = new Dictionary<string, int>(n, StringComparer.Ordinal);
        for (int i = 0; i < n; i++) cols[all[i] ?? ""] = i;
        return cols;
    }

    // A row's cell. The rows of this table are made from a file of their own (TacticsTeamSelectionDraggableRowElement: what is dragged), and FM puts the cells
    // into that, not into the row (StreamedTable.OnMakeItem): to 0.21.5 they were looked for one level too high and never found, so no swap was
    // pressed, no role read, and nobody named who comes on. FM's own way to a cell counts them however deep they are
    internal static VisualElement Cell(VisualElement row, int col) => row == null || col < 0 ? null : StreamedTable.FindCellAtColumn(row, col);

    private static VisualElement Rows(StreamedTable t) => t.ListElement?.m_scrollView?.contentContainer is { } cc ? TableFill.RowsIn(cc) : null;

    private static void Quiet(T t)
    {
        if (t.Says < 0 || Rows(t.Table) is not { } rows) return;
        for (int i = 0; i < rows.hierarchy.childCount && i < 60; i++)
        {
            if (Cell(rows.hierarchy[i], t.Says) is not { } cell || Kept(t.Texts, cell, Words) is not { } te) continue;
            float to = MatchTableRule.Quiet(te.text) ? 0f : 1f; if (te.style.opacity.value != to || te.style.opacity.keyword != StyleKeyword.Undefined) te.style.opacity = to;
        }
    }

    // a cell's text, looked for once: FM keeps the cell when its row becomes another player's
    private static TextElement Kept(Dictionary<IntPtr, TextElement> kept, VisualElement cell, Func<VisualElement, TextElement> find)
    {
        if (kept.TryGetValue(cell.Pointer, out var te) && te.panel != null) return te;
        if (kept.Count > 120) kept.Clear();
        te = find(cell); if (te != null) kept[cell.Pointer] = te;
        return te;
    }

    private static readonly Func<VisualElement, TextElement> Words = c => Find(c, 0), Place = c => c.Q("StartingXI", (string)null)?.TryCast<TextElement>(), Shirt = c => c.Q("OlrManNo", (string)null)?.TryCast<TextElement>(), Man = c =>
    {
        // beside FM's hover icon, which has texts of its own
        if (c.Q("PlayerValid", (string)null) is { } man) for (int k = 0; k < man.hierarchy.childCount; k++) if (man.hierarchy[k].TryCast<TextElement>() is { } name) return name;
        return null;
    };

    private static TextElement Find(VisualElement e, int deep)
    {
        if (e.TryCast<TextElement>() is { } te) return te;
        for (int i = 0; deep < 10 && i < e.hierarchy.childCount && i < 8; i++) if (Find(e.hierarchy[i], deep + 1) is { } r) return r;
        return null;
    }

    // The players of the table, and which of them have a place on the pitch: FM shows that place in the row's first cell, and a substitute's number in the same cell otherwise
    private static List<MatchTableRule.Row> Men(T t)
    {
        var l = new List<MatchTableRule.Row>();
        if (t.Man < 1 || Rows(t.Table) is not { } rows) return l;
        for (int i = 0; i < rows.hierarchy.childCount && i < 60; i++)
        {
            var row = rows.hierarchy[i];
            if (row.resolvedStyle.display == DisplayStyle.None || Cell(row, 0) is not { } first || Cell(row, t.Man) is not { } man) continue;
            bool on = Kept(t.Places, first, Place) is { } place && place.areAncestorsAndSelfDisplayed && !string.IsNullOrWhiteSpace(place.text);
            if (Kept(t.Mans, man, Man) is not { } name || string.IsNullOrWhiteSpace(name.text)) continue;
            int no = Kept(t.Nos, man, Shirt) is { } te && int.TryParse(Dump.Plain(te.text), out int n) ? n : -1; l.Add(new(no, Dump.Plain(name.text), on));
        }
        return l;
    }

    // ---- the bar -------------------------------------------------------------------------------------------------------------------

    private static void Bar(T t, float now, bool shown)
    {
        if (t.Line == null || t.Line.panel == null)
        {
            if (now < t.BarAt) return;
            t.BarAt = now + 1f; t.Names.Clear(); t.Said = null; t.Words = null;
            VisualElement top = t.Table; while (top.hierarchy.parent is { } p) top = p;
            t.Line = top.Q("OlrWaitLine", (string)null); t.Words = t.Line?.Q("OlrWaitText", (string)null)?.TryCast<TextElement>();
            if (t.Line == null || t.Words == null) return;
        }
        bool waits = t.Line.areAncestorsAndSelfDisplayed;
        if (!shown) { if (!waits) Plain(t); return; }
        // against those who play, whom the match itself knows by their numbers; where it doesn't say, against the eleven as it stood before (which 0.21.7 went by alone, and at
        // the first change of an opening there often was none: "Changes wait for Confirm" without a name)
        var men = Men(t); var who = t.Eleven.Look(men.Where(m => m.On).Select(m => m.Name).ToList(), waits, now); if (waits && MatchNow.Playing() is { Count: > 0 } play) who = MatchTableRule.Changes(men, play) ?? who;
        if (!waits || who is not { } w) { Plain(t); return; }
        string said = string.Join("\n", w.On) + "\n\n" + string.Join("\n", w.Off);
        if (said == t.Said) return;
        Plain(t); t.Said = said; t.Words.text = MatchTableRule.Count(Math.Max(w.On.Count, w.Off.Count));
        for (int i = 0; i < Math.Max(w.On.Count, w.Off.Count); i++)
        {
            if (i < w.On.Count) Name(t, w.On[i], "on"); if (i < w.Off.Count) Name(t, w.Off[i], "off");
        }
    }

    // FM's arrow for one who comes on or goes off, and the name
    private static void Name(T t, string who, string way)
    {
        var pic = new VisualElement { pickingMode = PickingMode.Ignore }; pic.AddToClassList($"game-concepts-sub-{way}_small");
        pic.style.width = 14; pic.style.height = 14; pic.style.marginLeft = 13; pic.style.marginRight = 5; pic.style.flexShrink = 0; t.Line.Add(pic); t.Names.Add(pic);
        var name = Lbl(t.Line, who, 14f, KeyFindings.Text); name.style.whiteSpace = WhiteSpace.NoWrap; name.style.flexShrink = 0; t.Names.Add(name);
    }

    private static void Plain(T t)
    {
        if (t.Said == null) return;
        t.Said = null;
        foreach (var e in t.Names) try { e.RemoveFromHierarchy(); } catch { }
        t.Names.Clear();
        try { if (t.Words?.panel != null) t.Words.text = MatchTableRule.Waits; } catch { }
    }
}
