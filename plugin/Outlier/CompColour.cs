using System;
using System.Collections.Generic;
using System.Diagnostics;
using HarmonyLib;
using SI.Bindable;
using SI.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// A1214-D14 (Gate F3 / S25, Nathan 08:20: keep the competition colour as an at-a-glance indicator). Fixture
// tables whose competition cells FM builds in code (Portal Overview Fixture Schedule tile, Portal > Fixture
// Schedule list) get a 3 px bar in the competition's own colour (comp.PrimaryColor) on the left of each
// Competition cell. Tables: any StreamedTable with a "Competition" column. Colours are read per competition from
// the table's rows; cells are matched by the competition name they show. Logged as "compcolour:".
//
// 0.7.68 (Nathan 15 Dec 20:08: "The competition colours take a half second to load on each screen they're needed -
// fix it"). Three causes, from his 0.7.67 run:
//  - a table was only found when the census walk next reached it (the Portal's fixture table 4.9 s after it was
//    built), and then painted on a 0.4 s cadence;
//  - its competition cells were found by walking the whole table (12 ms in one frame on the Competitions screen);
//  - a cell whose name had no colour yet asked its own binding for the competition, and the climb reached the
//    Competitions page's remapper: the UCL and Super Cup cells took the Eredivisie's colour first, then switched.
// Now tables are caught as FM binds them (StreamedListView.BindToData, headers checked over the next frames), each row
// is looked into once (the cell's place in a row, learned from the first row, is tried first), cells are read every
// frame while the table is filling or scrolling (and every sixth frame otherwise), and a bar is painted in the frame
// its name shows. A cell asks only bindings inside its own table, and never overrides a colour read from the rows.
// "compcolour: first bar ..." says, per table, how soon the first bar came after FM bound the table and after the
// first competition name showed (should be the same frame).
//
// 0.7.69 (Gate on Nathan's 0.7.68 run: the session's first fixture table had its first bar 224 ms after its first
// name showed, and since B60 the Portal's UCL and Super Cup cells first took the Eredivisie's colour, because that
// tile's 'competition' binding, inside the table, is the screen's league):
//  - a cell's own answer is used only when the competition it came from carries the cell's name (Name or ShortName);
//    the first three bindings the cell can see are asked, not only the first;
//  - colours read from the rows are kept in outlier-probe\compcolours.tsv and put on the tables of the next session
//    from their first frame (the rows still read them and put any change right).
internal static class CompColour
{
    private sealed class Cell { public TextElement Te; public VisualElement Host; public string Raw; public bool Barred; public Color Col; }
    private sealed class Row { public VisualElement E; public readonly List<Cell> Cells = new(1); public bool Looked; public int Tries; }
    private sealed class T
    {
        public StreamedTable Table; public StreamedListView List; public IntPtr Src; public int Count;
        // 0.7.65 (B63 compcolour 21.5 ms and B64 26.2 ms in one frame on the Portal: every row's six asks went out
        // at once): the rows are asked a few a frame, within ReadMs. Next = the next row to ask (-1: all asked).
        public int Next = -1, Rows, StageVer = -1;
        public readonly Dictionary<string, int> First = new();                  // competition name -> first row showing it
        public readonly HashSet<string> ColourAsked = new();                    // names whose colour this table asked
        public readonly HashSet<(string Name, string Stage)> StageSeen = new(); // stage names seen with their competition
        // 0.7.68: the table's rows (FM's virtualised list's scroll content) and their competition cells
        public VisualElement Box; public ScrollView Sv; public int BoxCount = -1;
        public readonly List<Row> RowList = new();
        public readonly Dictionary<IntPtr, Row> Known = new();
        public int[] Path;                 // child indices from a row to its competition text (learned from the first)
        public float Sx = float.NaN, Sy = float.NaN, Hot, BoundAt, TextAt = -1f;
        public int Frames, Painted;
        public bool Logged;
    }
    private static bool _force;
    private static readonly Dictionary<IntPtr, T> Tables = new();
    private static readonly Dictionary<string, Color> Colours = new();
    private static readonly HashSet<string> Sure = new();                    // keys whose colour came from the rows
    private static readonly Dictionary<string, Color> RowColour = new();   // competition name -> colour of a row's own competition
    private static int _rowVer, _asks, _asksSeen;
    private static float _lastAsk;
    private const double ReadMs = 0.3, PaintMs = 0.3, CheckMs = 0.2;
    private static readonly HashSet<string> Asked = new();
    private static readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> Handles = new();
    // tables FM has just bound, their headers checked from Tick (never inside FM's call)
    private static readonly Dictionary<IntPtr, (StreamedListView L, float At)> Pending = new();
    private static readonly Dictionary<IntPtr, (int Cols, bool Comp, float At)> Checked = new();
    // log budget: each kind of line has its own cap (0.7.64: the whole log stays under 50 KB)
    private static int _foundNotes, _colourNotes, _cellNotes, _barNotes, _errNotes, _missNotes, _cacheNotes;
    private const string CacheFile = "compcolours.tsv";
    private static readonly HashSet<string> Cached = new();   // keys that came from the last session's file
    // the file is read and written off the game's thread (Out's rule since 0.7.56: no disk on the game's thread)
    private static int _cacheState;   // 0 not asked, 1 being read, 2 put in
    private static volatile bool _cacheReady;   // set by the reading thread after the three below
    private static string[] _cacheLines;
    private static string _cacheErr;
    private static bool _cacheMissing;
    private static bool _cacheDirty;
    private static float _cacheSaveAt;
    private static void Line(ref int n, int cap, string s) { if (n++ < cap) Out.Line("compcolour: " + s); }
    private static void Keep((Bindings.Key, Bindings.ValueChangedCallback) h) { Handles.Add(h); _asks++; }

    public static void Install(Harmony h)
    {
        try
        {
            h.Patch(AccessTools.Method(typeof(StreamedListView), nameof(StreamedListView.BindToData)),
                postfix: new HarmonyMethod(typeof(CompColour), nameof(BindPostfix)));
        }
        catch (Exception e) { Out.Line("compcolour: FM's table binding not watched (tables found by the census only): " + e.Message); }
    }

    // As cheap as can be: FM is binding a table. A table already tracked is read again at once (new rows); any
    // other is checked for a Competition column from the next Tick.
    private static void BindPostfix(StreamedListView __instance)
    {
        try
        {
            if (__instance == null || MatchMode.Live) return;
            float now = Time.realtimeSinceStartup;
            if (Tables.TryGetValue(__instance.Pointer, out var t)) { t.Hot = now + 1.5f; return; }
            if (Pending.Count < 64) Pending[__instance.Pointer] = (__instance, now);
        }
        catch { }
    }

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

    // sure: the colour came from the rows' own competitions. A cell's own answer (not sure) never replaces one.
    private static bool SetColour(string key, Color c, bool sure)
    {
        if (!sure && Sure.Contains(key)) return false;
        bool newlySure = sure && Sure.Add(key);
        bool changed = !Colours.TryGetValue(key, out var old) || Rgb(old) != Rgb(c);
        // a colour from the rows that the file doesn't hold yet (or holds differently): the file is written again soon
        if (sure && (changed || (newlySure && !Cached.Contains(key)))) { _cacheDirty = true; _cacheSaveAt = Time.realtimeSinceStartup + 5f; }
        if (!changed) return false;
        Colours[key] = c;
        _force = true;   // every cell is looked at again on the next frame
        return true;
    }

    private static int Rgb(Color c) => (Mathf.Clamp(Mathf.RoundToInt(c.r * 255f), 0, 255) << 16) | (Mathf.Clamp(Mathf.RoundToInt(c.g * 255f), 0, 255) << 8) | Mathf.Clamp(Mathf.RoundToInt(c.b * 255f), 0, 255);

    // The last session's colours (every key with its colour, RRGGBB, one a line), read by a background thread at the
    // plugin's first frames: FM's main menu and the save's load come long before the first fixture table.
    private static void StartCacheRead()
    {
        _cacheState = 1;
        var dir = Out.Dir;
        if (dir == null) { _cacheMissing = true; _cacheReady = true; return; }
        var path = System.IO.Path.Combine(dir, CacheFile);
        try
        {
            var th = new System.Threading.Thread(() =>
            {
                try
                {
                    if (System.IO.File.Exists(path)) _cacheLines = System.IO.File.ReadAllLines(path);
                    else _cacheMissing = true;
                }
                catch (Exception e) { _cacheErr = e.Message; }
                _cacheReady = true;
            }) { IsBackground = true, Name = "Outlier colour cache", Priority = System.Threading.ThreadPriority.BelowNormal };
            th.Start();
        }
        catch (Exception e) { _cacheErr = e.Message; _cacheReady = true; }
    }

    // On the game's thread once the file has been read: its colours go in where the rows have not given one yet.
    private static void ApplyCache()
    {
        _cacheState = 2;
        var lines = _cacheLines;
        _cacheLines = null;
        if (_cacheErr != null) { Line(ref _cacheNotes, 3, "kept colours not read: " + _cacheErr); return; }
        if (_cacheMissing || lines == null) { Line(ref _cacheNotes, 3, "no colours kept from a last session yet; the first tables read them from FM"); return; }
        int n = 0;
        foreach (var line in lines)
        {
            var p = line.Split('\t');
            if (p.Length < 2 || p[0].Length == 0 || p[1].Length != 6) continue;
            if (!int.TryParse(p[1], System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out int v)) continue;
            if (Colours.ContainsKey(p[0])) continue;
            Colours[p[0]] = new Color(((v >> 16) & 255) / 255f, ((v >> 8) & 255) / 255f, (v & 255) / 255f, 1f);
            Cached.Add(p[0]);
            n++;
        }
        if (n > 0) _force = true;   // a table already up looks at its cells again
        Line(ref _cacheNotes, 3, $"{n} colours from the last session ({CacheFile}), on the tables from their first frame; the rows still read and correct them");
    }

    // Written 5 s after the rows gave a colour the file doesn't hold (small: one line per name, at most 400), by Out's
    // writer thread. Never before the last session's file has been read (it would be written over with less).
    private static void SaveCache(float now)
    {
        if (!_cacheDirty || _cacheState != 2 || now < _cacheSaveAt || Out.Dir == null) return;
        _cacheDirty = false;
        try
        {
            var sb = new System.Text.StringBuilder();
            var keys = new List<string>(Sure);
            foreach (var k in Cached) if (!Sure.Contains(k)) keys.Add(k);
            int n = 0;
            foreach (var k in keys)
            {
                if (k.Length == 0 || k.Length > 80 || k.IndexOfAny(new[] { '\t', '\n', '\r' }) >= 0) continue;
                if (!Colours.TryGetValue(k, out var c)) continue;
                sb.Append(k).Append('\t').Append(Rgb(c).ToString("X6")).Append('\n');
                if (++n >= 400) break;
            }
            Out.File_(CacheFile, sb.ToString());
            foreach (var k in Sure) Cached.Add(k);
            Line(ref _cacheNotes, 3, $"{n} colours kept for the next session ({CacheFile})");
        }
        catch (Exception e) { Line(ref _cacheNotes, 3, "colours not kept: " + e.Message); }
    }

    // From TableHeads (the census walk): a table the bind hook missed.
    public static void Track(StreamedTable st) => Track(st, Time.realtimeSinceStartup, true);

    private static void Track(StreamedTable st, float boundAt, bool census = false)
    {
        if (st == null) return;
        float now = Time.realtimeSinceStartup;
        if (Tables.TryGetValue(st.Pointer, out var old)) { old.Hot = now + 1.5f; return; }
        if (Tables.Count > 6)
        {
            var dead = new List<IntPtr>();
            foreach (var kv in Tables) { bool gone; try { gone = kv.Value.Table.panel == null; } catch { gone = true; } if (gone) dead.Add(kv.Key); }
            foreach (var d in dead) Tables.Remove(d);
            if (Tables.Count > 6) Tables.Clear();
        }
        StreamedListView list = null;
        try { list = st.TryCast<StreamedListView>(); } catch { }
        Tables[st.Pointer] = new T { Table = st, List = list, BoundAt = boundAt, Hot = now + 2f };
        float w = float.NaN;
        try { w = st.layout.width; } catch { }
        Line(ref _foundNotes, 2, $"fixture table with a Competition column found {(census ? "by the census walk" : $"{(now - boundAt) * 1000f:0} ms after FM bound it")} ({(float.IsNaN(w) ? "not laid out yet" : $"{w:0} wide")})");
    }

    public static void Tick(float now)
    {
        if (_cacheState == 0) StartCacheRead();
        else if (_cacheState == 1 && _cacheReady) ApplyCache();
        SaveCache(now);
        if (Pending.Count > 0) Check(now);
        if (Tables.Count == 0) return;
        bool force = _force;
        _force = false;
        List<IntPtr> dead = null;
        foreach (var kv in Tables)
        {
            var t = kv.Value;
            try
            {
                if (t.Table.panel == null) { (dead ??= new()).Add(kv.Key); continue; }
                if (t.Table.resolvedStyle.display == DisplayStyle.None) continue;
                Read(t, TableFill.Budget(ReadMs));
                Cells(t, now, force, TableFill.Budget(PaintMs));
            }
            catch (Exception e) { (dead ??= new()).Add(kv.Key); Line(ref _errNotes, 2, "dropped a table: " + e.Message); }
        }
        if (dead != null) foreach (var d in dead) Tables.Remove(d);
        if (_asks != _asksSeen) { _asksSeen = _asks; _lastAsk = now; }
        // 0.7.65: let FM's bindings go once nothing was asked for 5 s (before, they went the moment the count passed
        // 400, which could drop answers FM had not sent yet)
        if (Handles.Count > 400 && now - _lastAsk > 5f) Fm.Release(Handles);
    }

    // Tables FM has just bound: a Competition column? Their headers can come a frame or two after the bind; a
    // table whose headers are still unset is looked at again on the next frame, for up to 2 s.
    private static void Check(float now)
    {
        long until = TableFill.Budget(CheckMs);
        List<IntPtr> done = null;
        foreach (var kv in Pending)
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
                    if (st != null)
                    {
                        int cols = -1;
                        try { cols = st.m_columns?.Count ?? -1; } catch { }
                        if (Checked.TryGetValue(kv.Key, out var c) && c.Cols == cols && now - c.At < 20f) { if (c.Comp) Track(st, at); }
                        else
                        {
                            var heads = TableHeads.Heads(st);
                            bool comp = heads.Contains("Competition") || heads.Contains("Comp");
                            bool set = cols > 0 && heads.FindAll(x => x.Length == 0 || x[0] == '#').Count <= 1;
                            if (comp) { Track(st, at); Checked[kv.Key] = (cols, true, now); }
                            else if (set) Checked[kv.Key] = (cols, false, now);
                            else if (now - at < 2f) drop = false;
                        }
                    }
                }
            }
            catch { }
            if (drop) (done ??= new()).Add(kv.Key);
        }
        if (done != null) foreach (var k in done) Pending.Remove(k);
        if (Checked.Count > 400) Checked.Clear();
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
        try { src = t.List?.SourceData; } catch { }
        int n = Fm.N(src);
        if (src == null || n == 0) return;
        if (src.Pointer != t.Src || n != t.Count)
        {
            t.Src = src.Pointer; t.Count = n; t.Next = 0; t.Rows = Math.Min(n, 150);
            t.First.Clear(); t.ColourAsked.Clear(); t.StageSeen.Clear(); t.StageVer = -1;
            t.Hot = Time.realtimeSinceStartup + 1.5f;
        }
        // stage names, once their competition's colour is known (again whenever a colour changes)
        if (t.StageVer != _rowVer && t.StageSeen.Count > 0)
        {
            t.StageVer = _rowVer;
            foreach (var (name, stage) in new List<(string, string)>(t.StageSeen))
            {
                if (!RowColour.TryGetValue(name, out var c)) { t.StageVer = -1; continue; }
                SetColour(stage, c, true);
                SetColour(name + " " + stage, c, true);
            }
        }
        // each competition's colour, asked once, from the first row that shows it
        List<(string Name, int Row)> ask = null;
        foreach (var kv in t.First)
            if (!RowColour.ContainsKey(kv.Key) && !t.ColourAsked.Contains(kv.Key)) (ask ??= new()).Add((kv.Key, kv.Value));
        if (ask != null)
            foreach (var (name, row) in ask)
            {
                if (Stopwatch.GetTimestamp() > until) return;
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
            if (!t.First.ContainsKey(name)) t.First[name] = i;
            if (stage != null && stage != name && t.StageSeen.Add((name, stage))) t.StageVer = -1;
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
            if (!RowColour.TryGetValue(name, out var was) || was != col.Value) { RowColour[name] = col.Value; _rowVer++; }
            SetColour(name, col.Value, true);
            if (shortS != null) SetColour(shortS, col.Value, true);
            if (Asked.Add(name)) Line(ref _colourNotes, 5, $"{name} -> #{ColorUtility.ToHtmlStringRGB(col.Value)}{(shortS != null ? $" ({shortS})" : "")}");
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

    // ---- the cells -----------------------------------------------------------------------------------------

    private static readonly Dictionary<IntPtr, bool> IsComp = new();          // cell host -> holds #CompButton
    private static readonly HashSet<string> CellAsked = new();
    private static readonly Dictionary<string, string> Plains = new();
    private static readonly string[] CtxNames = { "competition", "comp", "Competition", "value", "fixture" };

    private static void Cells(T t, float now, bool force, long until)
    {
        // the rows' parent: FM's virtualised list's scroll content (null until FM has built the list)
        if (t.Box == null || t.Box.panel == null)
        {
            t.Box = null; t.Sv = null; t.BoxCount = -1;
            VirtualisedList list = null;
            try { list = t.List?.ListElement; } catch { }
            if (list == null) return;
            try { t.Sv = list.m_scrollView; t.Box = t.Sv?.contentContainer; } catch { }
            t.Box ??= list;
        }
        int n = t.Box.hierarchy.childCount;
        if (n != t.BoxCount) { Relist(t, n); t.BoxCount = n; t.Hot = now + 1.5f; }
        t.Frames++;
        bool found = LookRows(t, until);
        // a scroll recycles rows (same elements, new text): read them in the frames it moves
        if (t.Sv != null)
        {
            try
            {
                var so = t.Sv.scrollOffset;
                if (so.x != t.Sx || so.y != t.Sy) { t.Sx = so.x; t.Sy = so.y; t.Hot = now + 0.6f; }
            }
            catch { }
        }
        if (!(force || found || now < t.Hot || t.Frames % 6 == 0)) return;
        Paint(t, now, force, until);
    }

    private static void Relist(T t, int n)
    {
        t.RowList.Clear();
        for (int i = 0; i < n && i < 150; i++)
        {
            var e = t.Box.hierarchy[i];
            if (e == null) continue;
            if (!t.Known.TryGetValue(e.Pointer, out var r)) { r = new Row { E = e }; if (t.Known.Count < 400) t.Known[e.Pointer] = r; }
            t.RowList.Add(r);
        }
    }

    // Rows not looked into yet, within the time: a row FM has not built yet (no competition cell) is looked into
    // again every third frame, six times at most. True when a cell was found.
    private static bool LookRows(T t, long until)
    {
        bool found = false;
        for (int k = 0; k < t.RowList.Count; k++)
        {
            var r = t.RowList[k];
            if (r.Looked && (r.Cells.Count > 0 || r.Tries >= 6 || (t.Frames + k) % 3 != 0)) continue;
            if (Stopwatch.GetTimestamp() > until) break;
            r.Looked = true;
            r.Tries++;
            r.Cells.Clear();
            Find(t, r);
            if (r.Cells.Count > 0) found = true;
        }
        return found;
    }

    // A row's competition cells: each "primary-text" whose parent holds FM's CompButton. The place learned from the
    // first row is tried first (a few calls); otherwise the row is walked (bounded).
    private static void Find(T t, Row r)
    {
        if (t.Path != null)
        {
            var e = r.E;
            for (int i = 0; i < t.Path.Length && e != null; i++)
            {
                var h = e.hierarchy;
                int at = t.Path[i];
                e = at < h.childCount ? h[at] : null;
            }
            if (e != null && e.name == "primary-text" && Comp(e.hierarchy.parent) && Add(r, e)) return;
        }
        var path = new List<int>();
        int seen = 0;
        Walk(t, r, r.E, 0, path, ref seen);
    }

    private static void Walk(T t, Row r, VisualElement e, int d, List<int> path, ref int seen)
    {
        if (e == null || d > 16 || seen++ > 400) return;
        if (d > 0)
        {
            var nm = e.name;
            if (nm == "primary-text")
            {
                if (Comp(e.hierarchy.parent) && Add(r, e) && t.Path == null) t.Path = path.ToArray();
                return;
            }
            if (nm != null && nm.StartsWith("olr-", StringComparison.Ordinal)) return;
        }
        var h = e.hierarchy;
        int n = h.childCount;
        for (int i = 0; i < n; i++)
        {
            path.Add(i);
            Walk(t, r, h[i], d + 1, path, ref seen);
            path.RemoveAt(path.Count - 1);
        }
    }

    private static bool Comp(VisualElement host)
    {
        if (host == null) return false;
        if (!IsComp.TryGetValue(host.Pointer, out var comp))
        {
            comp = Has(host, "CompButton", 0);
            if (IsComp.Count > 3000) IsComp.Clear();
            IsComp[host.Pointer] = comp;
        }
        return comp;
    }

    private static bool Add(Row r, VisualElement e)
    {
        var te = e.TryCast<TextElement>();
        var host = e.hierarchy.parent;
        if (te == null || host == null) return false;
        foreach (var c in r.Cells) if (c.Te.Pointer == te.Pointer) return true;
        r.Cells.Add(new Cell { Te = te, Host = host });
        return true;
    }

    private static bool Has(VisualElement e, string name, int d)
    {
        if (e == null || d > 7) return false;
        if (e.name == name) return true;
        for (int i = 0; i < e.hierarchy.childCount; i++) if (Has(e.hierarchy[i], name, d + 1)) return true;
        return false;
    }

    // Each competition cell's text: a bar in its competition's colour, painted in the frame the name shows (a
    // recycled row's old bar goes in the same frame its new name comes).
    private static void Paint(T t, float now, bool force, long until)
    {
        int cells = 0;
        foreach (var r in t.RowList)
        {
            foreach (var c in r.Cells)
            {
                cells++;
                string raw;
                try { raw = c.Te.text ?? ""; } catch { continue; }
                if (!force && raw == c.Raw) continue;
                if (Stopwatch.GetTimestamp() > until) { t.Hot = Mathf.Max(t.Hot, now + 0.1f); return; }   // the rest next frame
                c.Raw = raw;
                if (!Plains.TryGetValue(raw, out var txt)) { txt = Dump.Plain(raw); if (Plains.Count > 500) Plains.Clear(); Plains[raw] = txt; }
                if (txt.Length > 0 && t.TextAt < 0) t.TextAt = now;
                if (txt.Length > 0 && (Colours.TryGetValue(txt, out var col) || txt.Length >= 6 && Prefix(txt, out col)))
                {
                    if (!c.Barred || c.Col != col)
                    {
                        var s = c.Host.style;
                        s.borderLeftWidth = 3; s.borderLeftColor = col; s.paddingLeft = 6;
                        c.Barred = true; c.Col = col;
                        t.Painted++;
                    }
                }
                else
                {
                    if (c.Barred)
                    {
                        var s = c.Host.style;
                        s.borderLeftWidth = StyleKeyword.Null; s.borderLeftColor = StyleKeyword.Null; s.paddingLeft = StyleKeyword.Null;
                        c.Barred = false;
                    }
                    if (txt.Length > 0 && CellAsked.Add(txt)) AskCell(t, c.Te, txt);
                }
            }
        }
        if (!t.Logged && t.Painted > 0)
        {
            t.Logged = true;
            Line(ref _barNotes, 3, $"first bar {(now - t.BoundAt) * 1000f:0} ms after FM bound the table, {(t.TextAt >= 0 ? $"{(now - t.TextAt) * 1000f:0} ms" : "?")} after its first competition name showed; {cells} competition cells in {t.RowList.Count} rows{(t.Path != null ? $", place in a row {string.Join(".", t.Path)}" : "")}");
        }
    }

    // The colour of the competition a cell shows, from the cell's own binding context, inside its own table only
    // (0.7.68: the climb used to reach the page's remapper, whose competition is the page's, not the cell's).
    private static void AskCell(T t, TextElement te, string txt)
    {
        int asked = 0;
        foreach (var n in CtxNames)
        {
            var v = Fm.Context(te, n, out var where, true, t.Table);
            if (v == null) continue;
            // the context may be the competition itself or something holding it (a fixture): both are asked
            AskCtx(txt, v, n, "", where);
            AskCtx(txt, v, n, "Competition.", where);
            if (++asked >= 3) break;
        }
        if (asked == 0) Line(ref _cellNotes, 3, $"cell '{txt}': no binding inside its table (tried {string.Join(", ", CtxNames)}); the rows' own colours will fill it");
    }

    // One binding's colour for a cell, used only once its Name or ShortName is the cell's competition.
    private static void AskCtx(string txt, SI.Core.TypedValue v, string n, string pre, string where)
    {
        var got = new Color?[3];
        bool fits = false, gotShort = false, gotName = false, missLogged = false;
        string named = null, lastNote = null, otherName = null;
        void Took()
        {
            if (!fits) return;
            var ch = Choose(got);
            if (ch == null) return;
            if (!SetColour(txt, ch.Value, false)) return;
            var line = $"cell '{txt}' -> #{ColorUtility.ToHtmlStringRGB(ch.Value)} (from the cell's '{n}'{(pre.Length > 0 ? "." + pre.TrimEnd('.') : "")} at {where}, named '{named}'; primary {Hx(got[0])} secondary {Hx(got[1])} tertiary {Hx(got[2])})";
            if (line != lastNote) { lastNote = line; Line(ref _cellNotes, 3, line); }
        }
        void Named(SI.Core.TypedValue x, bool isShort)
        {
            if (fits) return;
            string s = Str(x);
            if (isShort) gotShort = true; else gotName = true;
            if (s.Length > 0 && NameFits(s, txt)) { fits = true; named = s; Took(); return; }
            if (s.Length > 0) otherName ??= s;
            if (gotShort && gotName && otherName != null && !missLogged)
            {
                missLogged = true;
                Line(ref _missNotes, 3, $"cell '{txt}': the '{n}'{(pre.Length > 0 ? "." + pre.TrimEnd('.') : "")} binding at {where} is '{otherName}', not this cell's competition; its colour not used");
            }
        }
        Keep(Fm.Request(v, pre + "ShortName", x => Named(x, true)));
        Keep(Fm.Request(v, pre + "Name", x => Named(x, false)));
        for (int k = 0; k < Slots.Length; k++)
        {
            int kk = k;
            Keep(Fm.Request(v, pre + Slots[k], cv => { var c = Kits.Parse(cv, out _); if (c == null) return; got[kk] = c; Took(); }));
        }
    }

    // A competition's name against a cell's text: the same, or the cell's text is the name with its stage after it
    // ("UEFA Champions League League Phase").
    private static bool NameFits(string name, string txt)
    {
        if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(txt)) return false;
        if (string.Equals(name, txt, StringComparison.OrdinalIgnoreCase)) return true;
        return name.Length >= 6 && txt.StartsWith(name + " ", StringComparison.OrdinalIgnoreCase);
    }
}
