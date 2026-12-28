using System;
using System.Collections.Generic;
using System.Diagnostics;
using HarmonyLib;
using SI.Bindable;
using SI.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// A1214-D14 (Gate F3 / S25, the owner 08:20: keep the competition colour as an at-a-glance indicator). Fixture
// tables whose competition cells FM builds in code (Portal Overview Fixture Schedule tile, Portal > Fixture
// Schedule list) get a 3 px bar in the competition's own colour (comp.PrimaryColor) on the left of each
// Competition cell. Tables: any StreamedTable with a "Competition" column. Colours are read per competition from
// the table's rows; cells are matched by the competition name they show. Logged as "compcolour:".
//
// 0.7.68 (owner 15 Dec 20:08: "The competition colours take a half second to load on each screen they're needed -
// fix it"). Three causes, from the owner's 0.7.67 run:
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
// 0.7.69 (Gate on the owner's 0.7.68 run: the session's first fixture table had its first bar 224 ms after its first
// name showed, and since B60 the Portal's UCL and Super Cup cells first took the Eredivisie's colour, because that
// tile's 'competition' binding, inside the table, is the screen's league):
//  - a cell's own answer is used only when the competition it came from carries the cell's name (Name or ShortName);
//    the first three bindings the cell can see are asked, not only the first;
//  - colours read from the rows are kept in outlier-probe\compcolours.tsv and put on the tables of the next session
//    from their first frame (the rows still read them and put any change right).
//
// 0.7.70 (owner 21:54 on 0.7.69: "Only loads 3 colours on the fixture schedule"; bars on Cambuur, FC Utrecht and FC
// Groningen only, none on the UCL rows). Two causes:
//  - FM's list rows are the children of the list's DropTarget #View (.virtualised-list__view), the scroll content's
//    only child. 0.7.68 took the scroll content's children as the rows, so a whole list was one "row", walked once
//    within 400 nodes and never looked at again: on the Fixture Schedule that walk reached five rows' cells (Cambuur,
//    Barcelona, Napoli, FC Utrecht, FC Groningen), and only those five elements ever got a bar as FM recycled them
//    (log: "5 competition cells in 1 rows"). Small tables (Portal tile, Competitions) fitted in the 400 nodes by luck.
//    Now the rows are #View's children. A row's cell is found from FM's CompButton with one UI query and a few steps
//    up (the way learned from the first row): a few calls a row, within the time each frame (0.7.69's one walk cost
//    up to 7 ms in a frame in the owner's run). A row with no cell yet keeps being looked at (less often after six
//    tries), a row whose content FM built again or whose cell left the panel is looked into again, and swapped rows
//    are listed again.
//    Offline: workflow/dumps A4-s20-title (21 rows): 0.7.69's walk found 2 cells, 0.7.70's lookup 21.
//  - the Fixture Schedule's cells read "UEFA Champions League League Phase" (the competition's long name and the
//    stage), which is neither its Name ("Champions League") nor its ShortName ("UCL"); 0.7.69's name check then
//    refused the cell's own (right) binding. A name now fits when the cell's text holds it as whole words; the rows
//    also give each competition's LongName (so "UEFA Champions League" covers the cell by prefix, and is kept for the
//    next session); a cell's colour from a binding the rows already gave the same colour for is kept like theirs.
//    StageName is an object in FM 27.2.1 (FixtureNameReference), not text: its type name is no longer taken for a
//    stage (0.7.69 kept "FM.UI.FixtureNameReference" against whichever competition came last).
internal static class CompColour
{
    private sealed class Cell { public TextElement Te; public VisualElement Host; public string Raw; public bool Barred; public Color Col; }
    private sealed class Row { public VisualElement E; public readonly List<Cell> Cells = new(1); public bool Looked, Again; public int Tries, Sig, Refinds, RefindAt; }
    private sealed class T
    {
        public StreamedTable Table; public StreamedListView List; public IntPtr Src; public int Count;
        // 0.7.65 (B63 compcolour 21.5 ms and B64 26.2 ms in one frame on the Portal: every row's six asks went out
        // at once): the rows are asked a few a frame, within ReadMs. Next = the next row to ask (-1: all asked).
        public int Next = -1, Rows, StageVer = -1;
        public readonly Dictionary<string, int> First = new();                  // competition name -> first row showing it
        public readonly HashSet<string> ColourAsked = new();                    // names whose colour this table asked
        public readonly HashSet<(string Name, string Stage)> StageSeen = new(); // stage names seen with their competition
        // the table's rows (0.7.70: the children of FM's list view, #View) and their competition cells
        public VisualElement Box; public ScrollView Sv; public int BoxCount = -1;
        public readonly List<Row> RowList = new();
        public readonly Dictionary<IntPtr, Row> Known = new();
        // 0.7.70: a row's competition cell, from FM's CompButton: Up steps up to the cell, its text the cell's child Idx
        // (learned from the first row, tried first on the others); CheckAt = the next row Recheck looks at
        public int Up, Idx, CheckAt;
        public float Sx = float.NaN, Sy = float.NaN, Hot, BoundAt, TextAt = -1f;
        public int Frames, Painted;
        public bool Logged, Done;          // Done: the "settled" line written (0.7.70)
        public int Gen;                    // 0.7.78: bumped when FM gives the table new rows (older answers are dropped)
        // 0.7.80: the source list's wrappers kept, so the frame's read finds the same wrapper (Il2CppInterop's weak cache)
        // instead of making two new ones; NextLook = when a still table's cells are next read (0.1 s apart)
        public Il2CppSystem.Collections.IList SrcObj; public Il2CppSystem.Collections.ICollection SrcCol;
        public float NextLook;
        public int ColVer;                 // 0.7.80: the colour version this table last painted with (see _colVer)
        // 0.7.81: the panel's version at the last change seen (LookVer), whether a look since then painted every cell with
        // nothing left for the next frame (Clean), how many rows Recheck has checked since then, and when cells were last read
        public uint LookVer;
        public bool Clean;
        public int Rechecked;
        public float LookedAt = -100f;
    }
    // 0.7.80 (code review): bumped when a colour is learned or changes. A table whose version is older looks at every cell
    // again the next frame it is shown, so a table under a page FM hid when the colour came is repainted when it is
    // shown again (0.7.78's one-frame flag was spent while it was skipped, and its cells kept no bar).
    private static int _colVer;
    private static readonly Dictionary<IntPtr, T> Tables = new();
    private static readonly Dictionary<string, Color> Colours = new();
    private static readonly HashSet<string> Sure = new();                    // keys whose colour came from the rows
    // 0.7.70: cell texts coloured from the cell's own binding (named as the key here) before the rows gave that
    // competition's colour; kept like the rows' once theirs agrees (Promote)
    private static readonly Dictionary<string, List<string>> Waiting = new();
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
    private static int _foundNotes, _colourNotes, _cellNotes, _barNotes, _errNotes, _missNotes, _cacheNotes, _doneNotes;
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

    // 0.7.84 (F2): a request to FM, timed; the slowest of a frame is named in the slow frame line (19 Dec: "rows asked
    // 24.2" in one frame though the rows are asked within 0.3 ms a frame, so one ask, or what FM does when asked, took it)
    private static void Ask(SI.Core.TypedValue row, string path, Action<SI.Core.TypedValue> sink)
    {
        long a = Stopwatch.GetTimestamp();
        Keep(Fm.Request(row, path, sink));
        long d = Stopwatch.GetTimestamp() - a;
        _frameAsks++;
        _askSum += d;
        if (d > _askMax) { _askMax = d; _askMaxPath = path; }
    }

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

    // 0.7.55 (owner 19:31 "Competition colours here": UCL and ED bars white). FM's PrimaryColor is near-white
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
        _colVer++;   // every shown cell is looked at again on the next frame (a hidden table's when it is shown)
        return true;
    }

    private static void Wait(string named, string txt)
    {
        if (!Waiting.TryGetValue(named, out var l)) { if (Waiting.Count >= 200) return; Waiting[named] = l = new List<string>(2); }
        if (l.Count < 20 && !l.Contains(txt)) l.Add(txt);
    }

    // The rows have given key's colour: cell texts a cell's binding named key coloured the same are kept like the rows'.
    private static void Promote(string key, Color c)
    {
        if (key == null || !Waiting.TryGetValue(key, out var texts)) return;
        Waiting.Remove(key);
        foreach (var txt in texts)
            if (Colours.TryGetValue(txt, out var tc) && Rgb(tc) == Rgb(c)) SetColour(txt, c, true);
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
            if (p.Length < 2 || p[0].Length == 0 || p[1].Length != 6 || Junk(p[0])) continue;
            if (!int.TryParse(p[1], System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out int v)) continue;
            if (Colours.ContainsKey(p[0])) continue;
            Colours[p[0]] = new Color(((v >> 16) & 255) / 255f, ((v >> 8) & 255) / 255f, (v & 255) / 255f, 1f);
            Cached.Add(p[0]);
            n++;
        }
        if (n > 0) _colVer++;   // a table already up looks at its cells again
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
                if (k.Length == 0 || k.Length > 80 || k.IndexOfAny(new[] { '\t', '\n', '\r' }) >= 0 || Junk(k)) continue;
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
    // 0.8.2: nothing to track (or log) while [Views] CompetitionColours is off (0.8.1 run A still logged "found").
    public static void Track(StreamedTable st) { if (!Settings.PartOff("compcolour")) Track(st, Time.realtimeSinceStartup, true); }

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

    // 0.7.73: one frame of compcolour took 28.4 ms in the owner's 0.7.72 run (20.6 ms in 0.7.71) and its log can't say
    // where: a frame over 4 ms now logs its parts (cap 3).
    private static long _tCache, _tCheck, _tRead, _tRelist, _tLook, _tPaint, _tRecheck, _tSrc, _askMax, _askSum;
    private static int _frameAsks, _gc0;
    private static string _askMaxPath;
    private static int GameGc() { try { return Il2CppSystem.GC.CollectionCount(0); } catch { return -1; } }
    private static string GcDelta() { int g = GameGc(); return g >= 0 && _gc0 >= 0 ? (g - _gc0).ToString() : "?"; }
    private static int _slowNotes;
    private static double Ms(long ticks) => ticks * 1000.0 / Stopwatch.Frequency;

    public static void Tick(float now)
    {
        long start = Stopwatch.GetTimestamp();
        _tCache = _tCheck = _tRead = _tRelist = _tLook = _tPaint = _tRecheck = _tSrc = _askMax = _askSum = 0;
        _frameAsks = 0; _askMaxPath = null; _gc0 = GameGc();
        try { Tick2(now); }
        finally
        {
            long all = Stopwatch.GetTimestamp() - start;
            if (Ms(all) > 4.0 && _slowNotes < 3)
                Line(ref _slowNotes, 3, $"slow frame {Ms(all):0.0} ms: cache {Ms(_tCache):0.0}, new tables {Ms(_tCheck):0.0}, rows asked {Ms(_tRead):0.0}, relist {Ms(_tRelist):0.0}, look {Ms(_tLook):0.0}, paint {Ms(_tPaint):0.0}, recheck {Ms(_tRecheck):0.0} ({Tables.Count} tables)"
                    + $"; in the rows asked: FM's row list {Ms(_tSrc):0.0}, {_frameAsks} asks taking {Ms(_askSum):0.0} in all (the rows' and the cells'){(_askMaxPath != null ? $", the slowest '{_askMaxPath}' {Ms(_askMax):0.0}" : "")}; game GC +{GcDelta()}");
        }
    }

    private static void Tick2(float now)
    {
        long a = Stopwatch.GetTimestamp();
        if (_cacheState == 0) StartCacheRead();
        else if (_cacheState == 1 && _cacheReady) ApplyCache();
        SaveCache(now);
        long b = Stopwatch.GetTimestamp();
        _tCache = b - a;
        if (Pending.Count > 0) Check(now);
        _tCheck = Stopwatch.GetTimestamp() - b;
        // 0.7.65: let FM's bindings go once nothing was asked for 5 s (before, they went the moment the count passed
        // 400, which could drop answers FM had not sent yet). 0.7.78: checked before the early return below, so they
        // also go once no table is on screen (they were kept until the next table came).
        if (_asks != _asksSeen) { _asksSeen = _asks; _lastAsk = now; }
        if (Handles.Count > 400 && now - _lastAsk > 5f) Fm.Release(Handles);
        if (Tables.Count == 0) return;
        List<IntPtr> dead = null;
        foreach (var kv in Tables)
        {
            var t = kv.Value;
            try
            {
                if (t.Table.panel == null) { (dead ??= new()).Add(kv.Key); continue; }
                // 0.7.80: one flag read in the game, not the resolved style (a new wrapper every frame); a table under a
                // hidden ancestor (a tab page FM hid) is skipped too: none of its cells can be seen
                if (!t.Table.areAncestorsAndSelfDisplayed) continue;
                bool force = t.ColVer != _colVer;
                t.ColVer = _colVer;
                long r0 = Stopwatch.GetTimestamp();
                Read(t, TableFill.Budget(ReadMs));
                _tRead += Stopwatch.GetTimestamp() - r0;
                Cells(t, now, force, TableFill.Budget(PaintMs));
            }
            catch (Exception e) { (dead ??= new()).Add(kv.Key); Line(ref _errNotes, 2, "dropped a table: " + e.Message); }
        }
        if (dead != null) foreach (var d in dead) Tables.Remove(d);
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

    // A value FM hands over as an object, not text (StageName is a FixtureNameReference in FM 27.2.1): its type name is
    // not a name
    private static bool Junk(string s)
    {
        if (string.IsNullOrEmpty(s)) return true;
        foreach (var w in s.Split(' '))
        {
            if (w.IndexOf('.') <= 0) continue;
            if (w.StartsWith("FM.", StringComparison.Ordinal) || w.StartsWith("SI.", StringComparison.Ordinal) || w.StartsWith("Il2Cpp", StringComparison.Ordinal)
                || w.StartsWith("System.", StringComparison.Ordinal) || w.StartsWith("UnityEngine.", StringComparison.Ordinal)) return true;
        }
        return false;
    }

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
        long s0 = Stopwatch.GetTimestamp();
        try { src = t.List?.SourceData; } catch { }
        if (src == null) { _tSrc += Stopwatch.GetTimestamp() - s0; return; }
        // 0.7.80: the count through the kept collection wrapper (Fm.N casts, a new wrapper every frame)
        if (t.SrcCol == null || src.Pointer != t.SrcObj?.Pointer) { t.SrcObj = src; t.SrcCol = src.Cast<Il2CppSystem.Collections.ICollection>(); }
        int n = t.SrcCol.Count;
        _tSrc += Stopwatch.GetTimestamp() - s0;
        if (n == 0) return;
        if (src.Pointer != t.Src || n != t.Count)
        {
            t.Src = src.Pointer; t.Count = n; t.Next = 0; t.Rows = Math.Min(n, 150);
            t.Gen++;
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
        // 0.7.78 (code sweep 18 Dec): an answer about the table's old rows came in after FM gave it new ones: its row
        // number now points at another row, whose competition's colour would have been taken (and kept) as this one's.
        int gen = t.Gen;
        void Got()
        {
            if (name == null || gen != t.Gen) return;
            if (!t.First.ContainsKey(name)) t.First[name] = i;
            if (stage != null && stage != name && t.StageSeen.Add((name, stage))) t.StageVer = -1;
        }
        Ask(row, "Competition.Name", v => { var x = Str(v); if (x.Length > 0) { name = x; Got(); } });
        Ask(row, "StageName", v => { var x = Str(v); if (x.Length > 0 && !Junk(x)) { stage = x; Got(); } });
    }

    // A competition's colour (the first of Primary, Secondary, Tertiary that shows on Outlier's rows) and short name.
    private static void AskColour(SI.Core.TypedValue row, string name)
    {
        if (row == null) return;
        var got = new Color?[3];
        Color? col = null;
        string shortS = null, longS = null;
        void Finish()
        {
            if (col == null) return;
            if (!RowColour.TryGetValue(name, out var was) || was != col.Value) { RowColour[name] = col.Value; _rowVer++; }
            SetColour(name, col.Value, true);
            if (shortS != null) SetColour(shortS, col.Value, true);
            if (longS != null) SetColour(longS, col.Value, true);   // 0.7.70: "UEFA Champions League" (cells show it, with the stage)
            Promote(name, col.Value); Promote(shortS, col.Value); Promote(longS, col.Value);
            if (Asked.Add(name)) Line(ref _colourNotes, 5, $"{name} -> #{ColorUtility.ToHtmlStringRGB(col.Value)}{(shortS != null ? $" ({shortS})" : "")}");
        }
        Ask(row, "Competition.ShortName", v => { var x = Str(v); if (x.Length > 0) shortS = x; Finish(); });
        Ask(row, "Competition.LongName", v => { var x = Str(v); if (x.Length > 0 && !Junk(x)) longS = x; Finish(); });
        for (int k = 0; k < Slots.Length; k++)
        {
            int kk = k;
            Ask(row, "Competition." + Slots[k], v => { var c = Kits.Parse(v, out _); if (c != null) { got[kk] = c; var ch = Choose(got); if (ch != null) col = ch; } Finish(); });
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

    private static readonly HashSet<string> CellAsked = new();
    private static readonly Dictionary<string, string> Plains = new();
    private static readonly string[] CtxNames = { "competition", "comp", "Competition", "value", "fixture" };

    private static void Cells(T t, float now, bool force, long until)
    {
        // the rows' parent: FM's list view in the scroll content (null until FM has built the list)
        if (t.Box == null || t.Box.panel == null)
        {
            t.Box = null; t.Sv = null; t.BoxCount = -1;
            VirtualisedList list = null;
            try { list = t.List?.ListElement; } catch { }
            if (list == null) return;
            VisualElement cc = null;
            try { t.Sv = list.m_scrollView; cc = t.Sv?.contentContainer; } catch { }
            if (cc != null)
            {
                t.Box = View(cc);
                if (t.Box == null) return;   // FM hasn't built the list's view yet: next frame
            }
            t.Box ??= list;
        }
        long t0 = Stopwatch.GetTimestamp();
        // 0.7.81 (0.7.80 run: 1.7-6.2 MB of garbage a minute on fixture screens, most of it every competition cell's text
        // read ten times a second): what a table shows changes only with its panel's version (every text, style, layout,
        // scroll and hierarchy change counts). Once a look after the last change has painted every cell and Recheck has
        // been round every row, cells and rows are read again only after the next change (or while the table is hot).
        uint ver = Ui.Ver(t.Box);
        bool changed = ver == 0 || ver != t.LookVer || t.BoxCount < 0;
        if (changed) { t.LookVer = ver; t.Clean = false; t.Rechecked = 0; }
        int n = changed ? t.Box.hierarchy.childCount : t.BoxCount;
        bool relisted = n != t.BoxCount;
        if (relisted) { Relist(t, n); t.BoxCount = n; t.Hot = now + 1.5f; }
        t.Frames++;
        long tl = Stopwatch.GetTimestamp();
        _tRelist += tl - t0;
        t0 = tl;
        bool found = LookRows(t, until);
        // a scroll recycles rows (same elements, new text): read them in the frames it moves (a scroll changes the version)
        if (changed && t.Sv != null)
        {
            try
            {
                var so = t.Sv.scrollOffset;
                if (so.x != t.Sx || so.y != t.Sy) { t.Sx = so.x; t.Sy = so.y; t.Hot = now + 0.6f; }
            }
            catch { }
        }
        long t1 = Stopwatch.GetTimestamp();
        _tLook += t1 - t0;
        // 0.7.80: while nothing moves, cells are read every 0.1 s, not every sixth frame (each look reads every competition
        // cell's text: at 180 fps 30 times a second, 2-6 MB of strings a minute on a still screen); every frame while hot
        // 0.7.81: a quiet table (nothing changed since a clean look and a full recheck) is still read every 2 s, in case
        // FM ever changes a cell in a way Unity does not count
        bool quiet = t.Clean && t.Rechecked >= t.RowList.Count && now - t.LookedAt < 2f;
        bool due = now < t.Hot || now >= t.NextLook && !quiet;
        if (due) { t.NextLook = now + 0.1f; t.LookedAt = now; }
        if (force || found || due) Paint(t, now, force, until);
        long t2 = Stopwatch.GetTimestamp();
        _tPaint += t2 - t1;
        // with the time left (never ahead of finding and painting cells): a few rows checked for a swap or a rebuild
        if (due && !relisted) Recheck(t, now, until);
        _tRecheck += Stopwatch.GetTimestamp() - t2;
        if (due && now >= t.Hot) t.Clean = true;   // 0.7.81: painted with nothing left over (Paint makes the table hot if it is cut short)
        if (!t.Done && now >= t.Hot && now - t.BoundAt > 1f) Settled(t);
    }

    // 0.7.70: once a table has settled (every row looked into, nothing moving), one line: its rows, their competition
    // cells, how many have a bar, and the texts still without a colour (Gate's check: a bar on every row's cell).
    private static void Settled(T t)
    {
        int rows = 0, cells = 0, barred = 0;
        List<string> bare = null;
        foreach (var r in t.RowList)
        {
            if (!r.Looked) return;   // not yet
            rows++;
            foreach (var c in r.Cells)
            {
                if (string.IsNullOrEmpty(c.Raw)) continue;   // 0.7.72: a cell FM shows no text in (a hidden variant) is not counted
                cells++;
                if (c.Barred) { barred++; continue; }
                var txt = Plains.TryGetValue(c.Raw, out var x) ? x : c.Raw;
                if (txt.Length > 0 && (bare ??= new()).Count < 3 && !bare.Contains(txt)) bare.Add(txt);
            }
        }
        if (rows == 0) return;
        t.Done = true;
        Line(ref _doneNotes, 4, $"table settled {(Time.realtimeSinceStartup - t.BoundAt) * 1000f:0} ms after FM bound it: {rows} rows, {cells} competition cells with text, {barred} with a bar{(bare != null ? $"; no colour yet for '{string.Join("', '", bare)}'" : "")}");
    }

    // The element that holds FM's list rows: the scroll content's DropTarget #View (.virtualised-list__view); the scroll
    // content itself if it holds the rows directly; null while it is still empty.
    private static VisualElement View(VisualElement cc)
    {
        var h = cc.hierarchy;
        int n = h.childCount;
        if (n == 0) return null;
        for (int i = 0; i < n; i++)
        {
            var c = h[i];
            if (c != null && (c.name == "View" || c.ClassListContains("virtualised-list__view"))) return c;
        }
        return cc;
    }

    // 0.7.70: up to 8 rows a frame (while the table fills or scrolls, and every sixth frame), within the time: a row
    // element FM swapped for another (same count) lists the rows again; a row whose content FM built again (another
    // first child) or whose cell FM took off the panel is looked into again.
    private static void Recheck(T t, float now, long until)
    {
        int m = t.RowList.Count;
        if (m == 0) return;
        var h = t.Box.hierarchy;
        for (int j = 0; j < 8 && j < m; j++)
        {
            if (Stopwatch.GetTimestamp() > until) return;
            if (t.CheckAt >= m) t.CheckAt = 0;
            int i = t.CheckAt++;
            t.Rechecked++;   // 0.7.81
            var r = t.RowList[i];
            VisualElement e = null;
            try { e = h[i]; } catch { }
            if (e == null || e.Pointer != r.E.Pointer) { Relist(t, t.BoxCount); t.Hot = now + 1.5f; return; }
            if (!r.Looked) continue;
            bool stale = Sig(r.E) != r.Sig;
            if (!stale && r.Cells.Count > 0) { try { stale = r.Cells[0].Host.panel == null; } catch { stale = true; } }
            if (stale) { Unbar(r); r.Cells.Clear(); r.Looked = false; r.Tries = 0; r.Refinds = 0; }
        }
    }

    // A row's content, cheaply: FM rebuilding a row's template changes its first child
    private static int Sig(VisualElement e)
    {
        try
        {
            var h = e.hierarchy;
            int n = h.childCount;
            var f = n > 0 ? h[0] : null;
            return HashCode.Combine(n, f == null ? IntPtr.Zero : f.Pointer);
        }
        catch { return 0; }
    }

    // A row's bars off (its cells are about to be found again)
    private static void Unbar(Row r)
    {
        foreach (var c in r.Cells)
        {
            if (!c.Barred) continue;
            try { var s = c.Host.style; s.borderLeftWidth = StyleKeyword.Null; s.borderLeftColor = StyleKeyword.Null; s.paddingLeft = StyleKeyword.Null; } catch { }
            c.Barred = false;
        }
    }

    private static void Relist(T t, int n)
    {
        t.RowList.Clear();
        t.CheckAt = 0;
        t.Clean = false; t.Rechecked = 0;   // 0.7.81: a new list is looked at whole again
        for (int i = 0; i < n && i < 150; i++)
        {
            var e = t.Box.hierarchy[i];
            if (e == null) break;   // (never: kept so a row's place in the list is its place under FM's view)
            if (!t.Known.TryGetValue(e.Pointer, out var r)) { r = new Row { E = e }; if (t.Known.Count < 400) t.Known[e.Pointer] = r; }
            t.RowList.Add(r);
        }
    }

    // Rows not looked into yet, within the time: a row with no competition cell yet (FM fills a cell's switch after the
    // row) is looked into again every third frame, then (after six) every thirtieth (0.7.70: before, never again, so a
    // row filled late kept no bar). True when a cell was found.
    private static bool LookRows(T t, long until)
    {
        bool found = false;
        for (int k = 0; k < t.RowList.Count; k++)
        {
            var r = t.RowList[k];
            if (r.Looked && (r.Cells.Count > 0 || (t.Frames + k) % (r.Tries < 6 ? 3 : 30) != 0)) continue;
            if (Stopwatch.GetTimestamp() > until) break;
            if (!r.Looked) r.Sig = Sig(r.E);
            r.Looked = true;
            r.Tries++;
            r.Cells.Clear();
            Find(t, r);
            if (r.Cells.Count > 0) found = true;
        }
        return found;
    }

    // A row's competition cell (0.7.70): FM's CompButton, found with one UI query (FM's own code searches the row, not
    // a call per element from here: the 0.7.69 walk cost about 7 ms for 400 elements), then up to the nearest element
    // with a "primary-text" child, at most 7 steps (0.7.68's rule: the cell's text and FM's competition button share a
    // cell within 7 levels). The way up learned from the first row is tried first on the others (a few calls a row).
    // 0.7.72: every CompButton in the row (FM's cell has variants: the first found can be one FM has hidden), one query.
    private static void Find(T t, Row r)
    {
        int buttons = 0;
        Il2CppSystem.Collections.Generic.List<VisualElement> all = null;
        if (!_noQuery)
        {
            try { all = UQueryExtensions.Query(r.E).Name("CompButton").ToList(); }
            catch (Exception e) { _noQuery = true; Line(ref _queryNotes, 1, $"the query for every competition button failed ({e.GetType().Name}); the first button only"); }
        }
        if (all != null)
        {
            int n = all.Count;
            for (int i = 0; i < n && i < 4; i++) { var b = all[i]; if (b == null) continue; buttons++; FindFrom(t, r, b); }
        }
        else
        {
            VisualElement btn = null;
            try { btn = r.E.Q("CompButton", (string)null); } catch { }
            if (btn != null) { buttons = 1; FindFrom(t, r, btn); }
        }
        if (r.Again)
        {
            r.Again = false;
            var texts = new List<string>();
            foreach (var c in r.Cells) { string x = ""; try { x = Dump.Plain(c.Te.text ?? ""); } catch { } texts.Add(x.Length > 0 ? x : "(empty)"); }
            Line(ref _againNotes, 3, $"a row's competition cells went blank; looked again: {buttons} competition buttons, cells '{string.Join("', '", texts)}'");
        }
    }

    private static bool _noQuery;
    private static int _queryNotes, _againNotes;

    // From one CompButton up to its cell (the way learned from the first row tried first).
    private static void FindFrom(T t, Row r, VisualElement btn)
    {
        if (t.Up > 0 && Take(r, Up(btn, t.Up), t.Idx)) return;
        var a = btn.hierarchy.parent;
        for (int up = 1; a != null && up <= 7; up++)
        {
            var h = a.hierarchy;
            int n = h.childCount;
            for (int i = 0; i < n; i++)
            {
                var c = h[i];
                if (c == null || c.name != "primary-text") continue;
                if (Take(r, a, i)) { t.Up = up; t.Idx = i; }
                return;
            }
            if (a.Pointer == r.E.Pointer) return;   // never above the row
            a = a.hierarchy.parent;
        }
    }

    private static VisualElement Up(VisualElement e, int k)
    {
        for (int i = 0; i < k && e != null; i++) e = e.hierarchy.parent;
        return e;
    }

    // The cell's text (host's child idx, FM's "primary-text") kept for the row.
    private static bool Take(Row r, VisualElement host, int idx)
    {
        if (host == null || idx < 0) return false;
        var h = host.hierarchy;
        if (idx >= h.childCount) return false;
        var c = h[idx];
        if (c == null || c.name != "primary-text") return false;
        var te = c.TryCast<TextElement>();
        if (te == null) return false;
        foreach (var x in r.Cells) if (x.Te.Pointer == te.Pointer) return true;
        if (r.Cells.Count >= 4) return false;
        r.Cells.Add(new Cell { Te = te, Host = host });
        return true;
    }

    // Each competition cell's text: a bar in its competition's colour, painted in the frame the name shows (a
    // recycled row's old bar goes in the same frame its new name comes).
    private static void Paint(T t, float now, bool force, long until)
    {
        // 0.7.78 (code sweep 18 Dec): a new colour repaints every cell; cells the time budget leaves for the next frame
        // are marked unread, so they are painted then (the force flag lasts one frame, and they were skipped for good).
        if (force) foreach (var r0 in t.RowList) foreach (var c0 in r0.Cells) c0.Raw = null;
        int cells = 0;
        foreach (var r in t.RowList)
        {
            bool blank = r.Cells.Count > 0;
            foreach (var c in r.Cells)
            {
                cells++;
                string raw;
                try { raw = c.Te.text ?? ""; } catch { continue; }
                if (raw.Length > 0) blank = false;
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
            // 0.7.73 (owner 22:59 on 0.7.72: "Fixtures better, they bug slightly when scrolling"). A recycled row can
            // switch FM's competition cell to a variant made only now (0.7.72 log: "2 competition buttons, cells
            // '(empty)', 'Eredivisie'"). 0.7.72 waited for three blank checks (a quarter second or more while
            // scrolling) and took the bars off before looking again. Now a row whose cells all show no text is looked
            // into again in the same pass: the cells it holds are kept (a hidden variant's bar is not seen), FM's new
            // variant is added, and its bar comes on the frame its name does. At most every third frame, 12 times running.
            if (!blank) { r.Refinds = 0; continue; }
            if (!r.Looked || r.Refinds >= 12 || t.Frames < r.RefindAt || Stopwatch.GetTimestamp() > until) continue;
            r.Refinds++;
            r.RefindAt = t.Frames + 3;
            int had = r.Cells.Count;
            r.Again = true;
            Find(t, r);
            if (r.Cells.Count > had) t.Hot = Mathf.Max(t.Hot, now + 0.3f);   // painted on the next frame
        }
        if (!t.Logged && t.Painted > 0)
        {
            t.Logged = true;
            Line(ref _barNotes, 3, $"first bar {(now - t.BoundAt) * 1000f:0} ms after FM bound the table, {(t.TextAt >= 0 ? $"{(now - t.TextAt) * 1000f:0} ms" : "?")} after its first competition name showed; {cells} competition cells in {t.RowList.Count} rows{(t.Up > 0 ? $" (each {t.Up} up from FM's CompButton, text child {t.Idx})" : "")}");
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
        bool fits = false, missLogged = false;
        int answered = 0;
        string named = null, lastNote = null, otherName = null;
        void Took()
        {
            if (!fits) return;
            var ch = Choose(got);
            if (ch == null) return;
            // 0.7.70: the rows gave this same competition the same colour: kept like theirs (and for the next session)
            bool sure = named != null && Sure.Contains(named) && Colours.TryGetValue(named, out var rc) && Rgb(rc) == Rgb(ch.Value);
            if (!sure && named != null) Wait(named, txt);
            if (!SetColour(txt, ch.Value, sure)) return;
            var line = $"cell '{txt}' -> #{ColorUtility.ToHtmlStringRGB(ch.Value)} (from the cell's '{n}'{(pre.Length > 0 ? "." + pre.TrimEnd('.') : "")} at {where}, named '{named}'; primary {Hx(got[0])} secondary {Hx(got[1])} tertiary {Hx(got[2])})";
            if (line != lastNote) { lastNote = line; Line(ref _cellNotes, 3, line); }
        }
        void Named(SI.Core.TypedValue x, int which)
        {
            if (fits) return;
            string s = Str(x);
            answered |= which;
            if (s.Length > 0 && !Junk(s) && NameFits(s, txt)) { fits = true; named = s; Took(); return; }
            if (s.Length > 0) otherName ??= s;
            if ((answered & 3) == 3 && otherName != null && !missLogged)   // ShortName and Name in (LongName may never come)
            {
                missLogged = true;
                Line(ref _missNotes, 3, $"cell '{txt}': the '{n}'{(pre.Length > 0 ? "." + pre.TrimEnd('.') : "")} binding at {where} is '{otherName}', not this cell's competition; its colour not used");
            }
        }
        Ask(v, pre + "ShortName", x => Named(x, 1));
        Ask(v, pre + "Name", x => Named(x, 2));
        Ask(v, pre + "LongName", x => Named(x, 4));
        for (int k = 0; k < Slots.Length; k++)
        {
            int kk = k;
            Ask(v, pre + Slots[k], cv => { var c = Kits.Parse(cv, out _); if (c == null) return; got[kk] = c; Took(); });
        }
    }

    // A competition's name against a cell's text: the same, or (a name of 6 or more letters) held in the text as whole
    // words: "UEFA Champions League League Phase" holds "Champions League" and "UEFA Champions League" (0.7.70; 0.7.69
    // only took a name at the start, so the Fixture Schedule's UCL cells were refused their own binding). Short names
    // (ED, UCL) fit only a cell that shows just them.
    private static bool NameFits(string name, string txt)
    {
        if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(txt)) return false;
        if (string.Equals(name, txt, StringComparison.OrdinalIgnoreCase)) return true;
        return name.Length >= 6 && (" " + txt + " ").IndexOf(" " + name + " ", StringComparison.OrdinalIgnoreCase) >= 0;
    }
}
