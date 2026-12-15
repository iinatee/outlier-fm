using System;
using System.Collections.Generic;
using SI.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// A1214-L16 timing (Look 08:38): how fast FM's Continue/Processing card fills. For the card's root (FM panel
// ProcessingCard; the skin tags it .olr-proc) and each of its 8 grid tiles, logs "proctime:" times in ms from the
// moment the card was first seen: tile element exists, tile has non-zero layout, tile shows content (first
// non-empty text other than its title). Also the card's own first layout, its close, and whether the same card
// instance comes back on the next Continue (FM keeps it alive) or is built fresh. Polls every 50 ms only while a
// card is open; finding it costs a check of FM's opened panels (Fade hook) plus a shallow look every 0.5 s.
//
// A1214-L22 attempt 2 (Nathan 23:03 "Smoothen continue transitioning properly too"; spec agreed with Look 23:05):
// a. in: the card fades 0 -> 1 over 0.18 s, eased out, paced by the clock (a stalled frame jumps the fade forward,
//    so it can never hang faint); shown at once on a frame over 50 ms;
// b. tiles: a tile's content that arrives before the card's fade is halfway (90 ms) waits until then, then fades
//    0.2 -> 1 over 0.15 s; content there at first sight fades with the card;
// c. out: when FM hides the card through its panel animator (PanelAnimator.Play Hide, hooked in MatchLoadFade), the
//    hide is animated over 0.15 s, opacity only (FM's scale or slide removed), each step at most 33 ms so a stall
//    can't turn it into a cut, and never longer than 0.5 s by the clock; when FM hides it any other way, the
//    procfade line says so;
// d. one "procfade:" line per Continue: in start/end ms, tiles faded, the out path, the longest frame meanwhile.
//
// A1214-L22 attempt 3 (Nathan 23:56 "The continue problem is the tables on the continue screen loading; they need to
// be quicker & smoother"; Look's spec, agreed 00:12):
// a. every FM streamed table or list on the card has its rows held back (opacity 0; its header and the tile stay)
//    from first sight until its rows have their text: every row with text on two frames in a row, or the same number
//    of rows with text on four frames in a row (a row can be textless), or no rows at all for 0.25 s; then the rows
//    fade 0.2 -> 1 over 0.15 s (at once on a frame over 50 ms). Never later than 0.8 s after the card appeared, and
//    never before the card's own fade is halfway. A table whose rows have their text at first sight is not held.
// b. "quicker": FM has no rows-a-frame setting (only Overprovision). What Outlier can do is stay out of FM's way:
//    while the card is up (and while FM fills the next screen) Outlier's background reads (league, squad) send FM
//    nothing new (Calm).
// c. out: FM's Play sets the hide's length (50 ms in B61, after Outlier's prefix had set 150): it is lengthened just
//    after Play, and only when FM's tick for it has no end time of its own (one that stops at a fixed time would
//    leave the card half faded); the procfade line says which.
// d. the procfade line gives each table: rows, first text, shown (ms from the card's first sight), and how.
internal static class ProcTime
{
    private static readonly string[] Tiles = { "Incoming Messages", "News Item Main", "Calendar", "OlrTopFixtures", "OlrFixtures", "OlrLeagueTable", "OlrOpposition", "OlrInjuries" };
    private static readonly HashSet<IntPtr> SeenRoots = new();
    private static VisualElement _root;
    private static float _t0, _next, _scanAt, _rootLaid = -1, _collectAt;
    private static readonly float[] Exists = new float[8], Laid = new float[8], Filled = new float[8];
    private static readonly VisualElement[] El = new VisualElement[8];
    private static int _cards, _lines;
    private static bool _summed;

    private static void Line(string s) { if (_lines++ < 12) Out.Line("proctime: " + s); }   // 0.7.63: 12 (procfade lines say the rest; log budget)

    // True for FM's processing card root (or the panel that holds it).
    internal static bool IsCard(VisualElement e)
    {
        if (e == null) return false;
        if (e.name == "ProcessingCard" || e.ClassListContains("olr-proc")) return true;
        return false;
    }

    // From Fade's OnPanelOpened hook (before any fade).
    internal static void Opened(VisualElement panel)
    {
        var c = Find(panel, 0);
        if (c != null) Track(c, "panel opened #" + panel.name, Time.realtimeSinceStartup);
    }

    internal static bool Contains(VisualElement e) => Find(e, 0) != null;

    private static void Collect()
    {
        var st = new Stack<(VisualElement, int)>();
        st.Push((_root, 0));
        int n = 0;
        while (st.Count > 0 && n++ < 4000)
        {
            var (e, d) = st.Pop();
            int k = Array.IndexOf(Tiles, e.name);
            if (k >= 0) { if (El[k] == null || El[k].panel == null) El[k] = e; continue; }   // don't walk inside tiles
            if (d > 25) continue;
            for (int i = 0; i < e.hierarchy.childCount; i++) st.Push((e.hierarchy[i], d + 1));
        }
    }

    private static VisualElement Find(VisualElement e, int d)
    {
        if (e == null || d > 5) return null;
        if (IsCard(e)) return e;
        for (int i = 0; i < e.hierarchy.childCount; i++) { var r = Find(e.hierarchy[i], d + 1); if (r != null) return r; }
        return null;
    }

    private static void Track(VisualElement c, string via, float now)
    {
        if (_root != null && _root.Pointer == c.Pointer && _root.panel != null) return;
        bool reused = SeenRoots.Contains(c.Pointer);
        SeenRoots.Add(c.Pointer);
        if (_out != null && _outRoot != null && (_outRoot.Pointer == c.Pointer || Near(_outRoot, 0) && Find(_outRoot, 0)?.Pointer == c.Pointer))
        { _outPath += "; the card came back before the fade ended"; EndOut(); }
        ClearLeft();
        RevealAll();
        ReleaseTables("the card was seen again");
        Held.Clear();
        Calm.Screen("the Continue card");
        _root = c; _t0 = now; _rootLaid = -1; _summed = false; _cards++; _collectAt = 0; _walkAt = 0.1f;
        for (int i = 0; i < 8; i++) { Exists[i] = Laid[i] = Filled[i] = -1; El[i] = null; TableTile[i] = false; }
        // A1214-L22 attempt 2 (a): the card fades in from 0 over 0.18 s from the moment it is seen (never waiting for
        // data), paced by the clock (Fade), so a stall jumps it forward instead of holding it faint; not on a slow frame.
        bool slow = Time.unscaledDeltaTime > 0.05f;
        bool eased = !slow && Fade.In(c, InDur, 0f);
        _inAt = eased ? now : -1f; _inEndAt = -1f; _faded = 0; _firstFade = -1f; _maxFrame = 0f; _outPath = ""; _procLogged = false;
        _inWhy = eased ? "" : slow ? $"shown at once (slow frame {Time.unscaledDeltaTime * 1000:0} ms)" : "shown at once (opacity already set by something else)";
        if (_smoothNotes++ < 4) Out.Line($"proc: card #{_cards} {(eased ? $"fades in from 0 over {InDur:0.00} s" : _inWhy)}");
        var l = c.layout;
        Line($"card #{_cards} '{c.name}' {Fm.Cls(c)} seen via {via}; {(reused ? "SAME instance as an earlier Continue (FM keeps it alive)" : "NEW instance (built for this Continue)")}; layout {l.width:0}x{l.height:0}, opacity {c.resolvedStyle.opacity:0.00}, display {c.resolvedStyle.display}, frame {Time.frameCount}");
    }

    public static void Tick(float now)
    {
        if (_out != null) TickOut(now);   // every frame while FM's hide runs
        if (_root != null)
        {
            float f = Time.unscaledDeltaTime;
            if (f > _maxFrame) _maxFrame = f;
            if (_inAt >= 0 && _inEndAt < 0 && now - _inAt >= InDur) _inEndAt = now;
            if (Held.Count > 0) TickTables(now);   // every frame while a table is held (its "two frames in a row")
            // background reads wait while a real Continue fills (not a card FM keeps hidden: its tiles never lay out)
            if (now - _t0 < 0.5f || Array.Exists(Laid, x => x >= 0)) Calm.Hold("the Continue card");
        }
        if (_root == null)
        {
            if (now < _scanAt) return;
            _scanAt = now + 0.5f;
            try
            {
                var panels = UIElementsRuntimeUtility.GetSortedPlayerPanels();
                for (int i = 0; i < panels.Count; i++)
                {
                    var c = Find(panels[i]?.visualTree, 0);
                    if (c != null && c.resolvedStyle.display != DisplayStyle.None) { Track(c, "scan", now); break; }
                }
            }
            catch { }
            return;
        }
        if (now < _next) return;
        _next = now + 0.05f;
        int ms(float t) => (int)((t - _t0) * 1000);
        if (_root.panel == null || _root.resolvedStyle.display == DisplayStyle.None)
        {
            Summary(now, _root.panel == null ? "detached" : "hidden (display none)");
            RevealAll();
            ReleaseTables("the card closed");
            ProcLine(now);
            _root = null;
            Calm.Screen("after the Continue card");   // FM fills the screen under it next
            return;
        }
        if (_rootLaid < 0 && _root.layout.width > 1 && _root.layout.height > 1) { _rootLaid = now; Line($"card #{_cards} first layout {_root.layout.width:0}x{_root.layout.height:0} at {ms(now)} ms (frame {Time.frameCount})"); }
        bool missing = false;
        for (int i = 0; i < 8; i++) if (Filled[i] < 0 && (El[i] == null || El[i].panel == null)) missing = true;
        if (missing && now >= _collectAt) { _collectAt = now + 0.1f; Collect(); }   // one walk of the card for all missing tiles (0.7.59: at most every 0.1 s)
        for (int i = 0; i < 8; i++)
        {
            if (Filled[i] >= 0) continue;
            if (El[i] == null || El[i].panel == null) continue;
            var e = El[i];
            if (Exists[i] < 0)
            {
                Exists[i] = now;
                TableTile[i] = Tabled[i] && FindTables(i, e, now) > 0;
                if (!TableTile[i] && !HasContent(e)) HideContent(i, e, now);   // a table tile holds its rows instead
            }
            if (Laid[i] < 0 && e.layout.width > 1 && e.layout.height > 1) Laid[i] = now;
            // (b) content that arrives before the card's fade is halfway waits until then (no tile ahead of the card)
            if (Laid[i] >= 0 && HasContent(e) && (Hidden[i] == null || _inAt < 0 || now - _inAt >= InDur * 0.5f)) { Filled[i] = now; RevealContent(i, true); }
        }
        // FM may build a tile's table a moment after the tile: looked for again at 0.1, 0.25 and 0.5 s
        if (_walkAt > 0 && now - _t0 >= _walkAt)
        {
            _walkAt = _walkAt < 0.2f ? 0.25f : _walkAt < 0.4f ? 0.5f : -1f;
            for (int i = 0; i < 8; i++)
                if (Tabled[i] && !TableTile[i] && Exists[i] >= 0 && El[i] != null && El[i].panel != null && FindTables(i, El[i], now) > 0) TableTile[i] = true;
        }
        // never leave a tile's content hidden: 1.2 s at most
        for (int i = 0; i < 8; i++) if (Hidden[i] != null && now - HiddenAt[i] > 1.2f) { if (_smoothNotes++ < 8) Out.Line($"proc: {Tiles[i]} content shown after the 1.2 s limit (no content seen)"); RevealContent(i, false); }
        if (!_summed && Array.TrueForAll(Filled, f => f >= 0)) { _summed = true; Summary(now, null); }
    }

    // ---- A1214-L22 tile content fade ----
    // A tile's content = the children of its first multi-child container that do not hold its title; hidden
    // (opacity 0, layout untouched) when the tile is first seen empty, faded in over 0.15 s when its content shows.
    private static readonly List<VisualElement>[] Hidden = new List<VisualElement>[8];
    private static readonly float[] HiddenAt = new float[8];
    private static int _smoothNotes;

    private static bool HasTitle(VisualElement e, int d)
    {
        if (e == null || d > 4) return false;
        if (e.name == "title-text" || e.name == "Header" || e.name == "header") return true;
        for (int i = 0; i < e.hierarchy.childCount; i++) if (HasTitle(e.hierarchy[i], d + 1)) return true;
        return false;
    }

    private static void HideContent(int i, VisualElement tile, float now)
    {
        var box = tile;
        for (int d = 0; d < 5 && box.hierarchy.childCount == 1; d++) box = box.hierarchy[0];
        if (box.hierarchy.childCount < 2) return;   // no title/content split found: the tile shows as FM draws it
        var parts = new List<VisualElement>();
        for (int k = 0; k < box.hierarchy.childCount; k++)
        {
            var c = box.hierarchy[k];
            if (HasTitle(c, 0)) continue;
            if (c.style.opacity.keyword != StyleKeyword.Null) continue;   // someone else's opacity: leave it
            parts.Add(c);
        }
        if (parts.Count == 0 || parts.Count == box.hierarchy.childCount) return;   // only hide when a title stays visible
        foreach (var c in parts) c.style.opacity = 0f;
        Hidden[i] = parts; HiddenAt[i] = now;
    }

    private static void RevealContent(int i, bool fade)
    {
        var parts = Hidden[i];
        if (parts == null) return;
        Hidden[i] = null;
        bool slow = Time.unscaledDeltaTime > 0.05f;
        int faded = 0;
        foreach (var c in parts)
        {
            try
            {
                c.style.opacity = new StyleFloat(StyleKeyword.Null);
                if (fade && !slow && c.panel != null && Fade.In(c, 0.15f, 0.2f)) faded++;
            }
            catch { }
        }
        if (faded > 0) { _faded++; if (_firstFade < 0 && _root != null) _firstFade = Time.realtimeSinceStartup - _t0; }
        if (_smoothNotes++ < 8) Out.Line($"proc: {Tiles[i]} content {(faded > 0 ? "fades in over 0.15 s" : "shown at once")} ({parts.Count} part(s))");
    }

    private static void RevealAll() { for (int i = 0; i < 8; i++) RevealContent(i, false); }

    // A tile's content: text below its title row. (B61: a text in the title row, which FM fills at once, counted as
    // content, so no tile ever waited and none faded.) The title row is the box child that holds the title; when the
    // tile has no such split, any text other than an element named as a title counts.
    private static bool HasContent(VisualElement tile)
    {
        var box = tile;
        for (int d = 0; d < 5 && box.hierarchy.childCount == 1; d++) box = box.hierarchy[0];
        int n = box.hierarchy.childCount, titled = 0;
        if (n >= 2)
            for (int k = 0; k < n; k++) if (HasTitle(box.hierarchy[k], 0)) titled++;
        if (titled == 0 || titled == n) return HasText(tile);
        for (int k = 0; k < n; k++)
        {
            var c = box.hierarchy[k];
            if (!HasTitle(c, 0) && HasText(c)) return true;
        }
        return false;
    }

    private static bool HasText(VisualElement root)
    {
        var st = new Stack<VisualElement>();
        st.Push(root);
        int n = 0;
        while (st.Count > 0 && n++ < 800)
        {
            var e = st.Pop();
            if (e.resolvedStyle.display == DisplayStyle.None) continue;
            if (e.name == "title-text" || e.name == "Header" || e.name == "header") continue;
            var te = e.TryCast<TextElement>();
            if (te != null && Dump.Plain(te.text).Length > 0 && te.layout.width > 1) return true;
            for (int i = 0; i < e.hierarchy.childCount; i++) st.Push(e.hierarchy[i]);
        }
        return false;
    }

    // ---- A1214-L22 attempt 3: each table's rows held until they have their text ----
    private sealed class HeldTable
    {
        public TableFill F;
        public int Tile;
        public VisualElement Area;
        public float Seen, FirstText = -1f, Shown = -1f;
        public int Last = -1, Same, Rows;
        public bool Holding, Done;
        public string How = "";
    }
    private static readonly List<HeldTable> Held = new();
    private static readonly bool[] TableTile = new bool[8];
    // the card's tiles that hold FM tables (menus.py: TopFixtures, SquadFixtureSchedule, CompetitionLeagueTableStages,
    // SquadCurrentInjuries tile descriptions); only these are looked through for tables, the others never are
    private static readonly bool[] Tabled = { false, false, false, true, true, true, false, true };
    private static float _walkAt;
    private static int _turn;
    private const float TableCap = 0.8f;
    private const double WalkMs = 0.5, CountMs = 0.3;   // a tile's walk; all held tables' counts in one frame

    private static int FindTables(int tile, VisualElement e, float now)
    {
        var found = new List<SI.Bindable.StreamedListView>();
        try { TableFill.Find(e, found, 600, TableFill.Budget(WalkMs)); } catch { }
        int added = 0;
        long until = TableFill.Budget(CountMs);
        foreach (var t in found)
        {
            bool known = false;
            foreach (var h in Held) if (h.F.T.Pointer == t.Pointer) { known = true; break; }
            if (known || Held.Count >= 12) continue;
            var ht = new HeldTable { F = new TableFill(t), Tile = tile, Seen = now };
            Held.Add(ht);
            added++;
            StepTable(ht, now, true, until);
        }
        return added;
    }

    // every frame while a table is held: all held tables' counts share 0.3 ms, starting with a different table each frame
    private static void TickTables(float now)
    {
        long until = TableFill.Budget(CountMs);
        int n = Held.Count;
        _turn = (_turn + 1) % Math.Max(1, n);
        for (int k = 0; k < n; k++)
        {
            var h = Held[(_turn + k) % n];
            if (!h.Done) { try { StepTable(h, now, false, until); } catch { h.Done = true; } }
        }
    }

    private static void StepTable(HeldTable h, float now, bool first, long until)
    {
        var f = h.F;
        bool counted = f.Count(until);
        int with = f.WithText, rows = f.Rows;
        if (with > 0 && h.FirstText < 0) h.FirstText = now;
        if (first && counted && f.Whole && rows > 0 && with >= rows)
        {
            // rows there with their text at first sight: nothing held, they show with the card
            h.Done = true; h.Rows = rows; h.Shown = now; h.How = "there at first sight";
            return;
        }
        if (!h.Holding)
        {
            var area = f.RowArea;
            if (area != null && area.style.opacity.keyword == StyleKeyword.Null)
            {
                Fade.Cancel(area);
                area.style.opacity = 0f;
                h.Area = area;
                h.Holding = true;
            }
            else if (area != null) { h.Done = true; h.How = "not held (opacity set by something else)"; return; }
        }
        // only a whole count (every row seen this frame) moves a table towards showing
        bool whole = counted && f.Whole;
        if (!whole) h.Same = 0;
        else if (with == h.Last) h.Same++;
        else { h.Same = 0; h.Last = with; }
        string why = null;
        if (now - _t0 >= TableCap) why = $"at the {TableCap:0.0} s limit ({with} of {rows} rows with text{(whole ? "" : ", count not whole")})";
        else if (whole && rows > 0 && with >= rows && h.Same >= 1) why = "every row with text";
        else if (whole && with > 0 && h.Same >= 3) why = $"{with} of {rows} rows with text, unchanged 4 frames";
        else if (whole && rows == 0 && h.Same >= 3 && now - h.Seen >= 0.25f) why = "no rows";
        if (why == null) return;
        // never ahead of the card's own fade (its halfway point)
        if (_inAt >= 0 && now - _inAt < InDur * 0.5f && now - _t0 < TableCap) return;
        Show(h, now, why, true);
    }

    private static void Show(HeldTable h, float now, string why, bool fade)
    {
        h.Done = true;
        h.Rows = h.F.Rows;
        h.Shown = now;
        h.How = why;
        if (!h.Holding || h.Area == null) return;
        h.Holding = false;
        try
        {
            h.Area.style.opacity = new StyleFloat(StyleKeyword.Null);
            bool slow = Time.unscaledDeltaTime > 0.05f;
            if (fade && !slow && h.Area.panel != null && Fade.In(h.Area, 0.15f, 0.2f)) h.How += ", faded";
            else h.How += slow ? ", shown at once (slow frame)" : ", shown at once";
        }
        catch { }
    }

    private static void ReleaseTables(string why)
    {
        float now = Time.realtimeSinceStartup;
        foreach (var h in Held) if (!h.Done || h.Holding) Show(h, now, why, false);
    }

    private static string TablesPart()
    {
        if (Held.Count == 0) return "no tables found";
        int ms(float t) => t < 0 ? -1 : (int)((t - _t0) * 1000);
        var parts = new List<string>();
        foreach (var h in Held)
        {
            string tile = h.Tile >= 0 && h.Tile < Tiles.Length ? Tiles[h.Tile].Replace("Olr", "") : "?";
            parts.Add($"{tile} {h.Rows} rows: text {Fmt(ms(h.FirstText))}, shown {Fmt(ms(h.Shown))} ({h.How})");
        }
        return $"{Held.Count} tables (ms): " + string.Join(" | ", parts);
    }

    private static string TablesBrief()
    {
        if (Held.Count == 0) return "no tables found";
        HeldTable last = null;
        foreach (var h in Held) if (last == null || h.Shown > last.Shown) last = h;
        string tile = last.Tile >= 0 && last.Tile < Tiles.Length ? Tiles[last.Tile].Replace("Olr", "") : "?";
        return $"{Held.Count} tables, last shown {tile} at {Fmt(last.Shown < 0 ? -1 : (int)((last.Shown - _t0) * 1000))} ms ({last.How})";
    }

    private static void Summary(float now, string closed)
    {
        int ms(float t) => t < 0 ? -1 : (int)((t - _t0) * 1000);
        if (!_summed || closed == null)
        {
            var parts = new List<string>();
            for (int i = 0; i < 8; i++) parts.Add($"{Tiles[i]} exists {Fmt(ms(Exists[i]))} laid {Fmt(ms(Laid[i]))} content {Fmt(ms(Filled[i]))}");
            Line($"card #{_cards} tiles (ms from first sight): " + string.Join(" | ", parts));
        }
        if (closed != null) Line($"card #{_cards} closed ({closed}) after {ms(now)} ms; card layout at {Fmt(ms(_rootLaid))} ms");
    }

    private static string Fmt(int v) => v < 0 ? "never" : v.ToString();

    // ---- A1214-L22 attempt 2: timing of the card's fades, and its fade-out through FM's panel animator ----
    private const float InDur = 0.18f, OutWall = 0.5f;
    private const int OutMs = 150;
    private const long OutStepMs = 33;
    private static float _inAt = -1f, _inEndAt = -1f, _firstFade = -1f, _maxFrame;
    private static int _faded, _procNotes, _procCount, _outNotes, _phantomNotes;
    private static string _outPath = "", _inWhy = "";
    private static bool _procLogged;

    // FM's hide of the card, while it runs
    private static PanelAnimator _out;
    private static VisualElement _outRoot;
    private static float _outAt;
    private static int _outWas = -1, _outSteps, _outClamped;
    private static long _outMaxDelta;
    private static bool _outOwn, _outReenter, _outDone;
    private static PanelAnimator _durFixed;   // FM's animator whose length Outlier changed (put back at its next show)

    // An animator's root is the card's when it is the card or holds it within 2 levels (never a whole screen that
    // happens to hold FM's ProcessingCard layer deeper down: its hide must stay FM's).
    private static bool IsCardRoot(VisualElement root) => root != null && (IsCard(root) || Near(root, 0));

    private static bool Near(VisualElement e, int d)
    {
        if (e == null || d > 2) return false;
        if (d > 0 && IsCard(e)) return true;
        for (int i = 0; i < e.hierarchy.childCount; i++) if (Near(e.hierarchy[i], d + 1)) return true;
        return false;
    }

    // From MatchLoadFade's PanelAnimator.Play prefix, for every panel that is not the match loading box.
    internal static bool PlayPrefix(PanelAnimator a, PanelAnimationDirection direction, bool animate)
    {
        if (_outReenter) return true;
        try
        {
            var root = a.m_root;
            if (!IsCardRoot(root)) return true;
            if (_outNotes++ < 4) Out.Line($"procfade: FM plays {direction} on the Continue card #{root.name} [{Fm.Cls(root)}] (animate {animate}, {a.m_durationMs} ms)");
            if (direction == PanelAnimationDirection.Show)
            {
                // FM's own length back for its show (Outlier's fade-in does the show), and any fade-out of ours ended
                if (_durFixed != null && _durFixed.Pointer == a.Pointer && _outWas >= 0) { a.m_durationMs = _outWas; _durFixed = null; }
                if (_out != null && _out.Pointer == a.Pointer) { _outPath += "; FM showed the card again before the fade ended"; EndOut(); }
                ClearLeft();
                return true;
            }
            if (root.panel == null || root.resolvedStyle.display == DisplayStyle.None || root.resolvedStyle.opacity < 0.05f) return true;   // no card on screen to fade
            // (c) the hide, opacity only; its length is set after FM's Play (Play sets its own: B61)
            if (!animate)
            {
                _outReenter = true;
                try { a.Play(direction, true); }
                finally { _outReenter = false; }
                StartOut(a, "FM's instant hide replayed as a fade" + Lengthen(a));
                return false;
            }
        }
        catch (Exception e) { _outReenter = false; if (_outNotes++ < 4) Out.Line("procfade: " + e.Message); }
        return true;
    }

    internal static void PlayPostfix(PanelAnimator a, PanelAnimationDirection direction)
    {
        if (_outReenter || direction != PanelAnimationDirection.Hide) return;
        try
        {
            if (_out != null && _out.Pointer == a.Pointer) return;   // handled (replayed hide)
            if (!IsCardRoot(a.m_root)) return;
            StartOut(a, "FM's hide faded" + Lengthen(a));
        }
        catch { }
    }

    // Just after FM's Play(Hide): the hide made at least 150 ms long, only when FM's tick has no end time of its own
    // (UI Toolkit's scheduled item ends at endTimeMs when one is set: a longer hide would then stop part way, the
    // card left half faded). Says what it did, for the procfade line.
    private static string Lengthen(PanelAnimator a)
    {
        int was = a.m_durationMs;
        if (was >= OutMs) return "";
        UnityEngine.UIElements.ScheduledItem si = null;
        try { si = a.m_tick?.TryCast<UnityEngine.UIElements.ScheduledItem>(); } catch { }
        if (si == null) return $" (FM's {was} ms kept: its tick not found)";
        long end;
        try { end = si.endTimeMs; } catch { end = -1; }
        if (end != 0) return $" (FM's {was} ms kept: its tick ends at a set time)";
        _outWas = was;
        _durFixed = a;
        a.m_durationMs = OutMs;
        return $" (lengthened from FM's {was} ms after its Play)";
    }

    private static void StartOut(PanelAnimator a, string how)
    {
        _out = a; _outRoot = a.m_root; _outAt = Time.realtimeSinceStartup; _outDone = false;
        _outSteps = _outClamped = 0; _outMaxDelta = 0;
        int targets = 0, fading = 0;
        string ops = "";
        try
        {
            var ts = a.m_targets;
            if (ts != null)
                for (int i = 0; i < ts.Count; i++)
                {
                    var t = ts[i];
                    if (t == null) continue;
                    targets++;
                    bool op = false;
                    float fo = 1f, to = 1f;
                    try { op = t.Track != null && t.Track.Opacity.HasValue; } catch { }
                    try { fo = t.FromOpacity; to = t.ToOpacity; } catch { }
                    if (op && Math.Abs(fo - to) > 0.01f) fading++;
                    if (targets <= 3) ops += $"{(ops.Length > 0 ? ", " : "")}#{t.Element?.name} opacity {fo:0.##}-{to:0.##}{(op ? "" : " (no opacity track)")}";
                    try { t.ToScale = t.FromScale; t.ToTranslate = t.FromTranslate; } catch { }   // opacity only
                }
        }
        catch { }
        _outOwn = fading == 0;   // nothing of FM's fades: the card's own opacity follows FM's progress
        // a fade-in of ours still running (a near-instant Continue) stops where it is and the fade-out starts from
        // there (no jump back to full); whatever opacity of ours is left on the card is cleared once it is off the
        // screen, or at its next show
        _outFrom = 1f;
        try
        {
            var s = _outRoot.style.opacity;
            if (s.keyword == StyleKeyword.Undefined) _outFrom = Math.Clamp(s.value, 0f, 1f);
            Fade.Cancel(_outRoot);
            if (_outOwn || s.keyword == StyleKeyword.Undefined) _leftEl = _outRoot;
        }
        catch { }
        _outPath = $"{how}: {a.m_durationMs} ms ({targets} targets, {fading} fading{(ops.Length > 0 ? ": " + ops : "")}{(_outOwn ? "; card opacity ours" : "")}{(_outFrom < 0.999f ? $"; from {_outFrom:0.00}" : "")})";
    }

    // FM's animator steps by the time since its last tick: a step of the card's hide counts 33 ms at most (a stalled
    // frame still shows one step), until 0.5 s by the clock, after which FM's own steps finish it.
    internal static bool OwnsAnim(PanelAnimator a) => _out != null && a.Pointer == _out.Pointer;

    internal static bool AdvancePrefix(PanelAnimator a, long deltaMs)
    {
        if (_outReenter) return true;
        try
        {
            _outSteps++;
            if (deltaMs > _outMaxDelta) _outMaxDelta = deltaMs;
            if (deltaMs <= OutStepMs || Time.realtimeSinceStartup - _outAt > OutWall) return true;
            _outClamped++;
            _outReenter = true;
            try { a.Advance(OutStepMs); }
            finally { _outReenter = false; }
            return false;
        }
        catch { _outReenter = false; return true; }
    }

    private static void TickOut(float now)
    {
        try
        {
            var a = _out;
            int dur = a.m_durationMs;
            float t = dur > 0 ? Math.Clamp(a.m_elapsedMs / (float)dur, 0f, 1f) : 1f;
            if (_outOwn && _outRoot != null && _outRoot.panel != null && a.IsActive && a.m_direction == PanelAnimationDirection.Hide) _outRoot.style.opacity = _outFrom * (1f - t * t * (3f - 2f * t));
            float f = Time.unscaledDeltaTime;
            if (f > _maxFrame) _maxFrame = f;
            if (a.IsActive && now - _outAt < 2f) return;
            // done (or FM stopped it): the card's own opacity cleared once it is off the screen
            if (!_outDone)
            {
                _outDone = true;
                // (B61: FM's ticks never came through Advance, so no step is held; the time says how long it took)
                _outPath += $"; done {(now - _outAt) * 1000:0} ms{(_outSteps > 0 ? $", {_outSteps} steps, {_outClamped} held to {OutStepMs} ms (slowest {_outMaxDelta})" : "")}";
            }
            EndOut();
        }
        catch { _out = null; _outRoot = null; }
    }

    // The fade-out ends: an opacity of ours left on the card is cleared once the card is off the screen; while the
    // card is still drawn it stays (no flash back) and is cleared at the card's next show (FM's Play Show, or the
    // card seen again), whichever element holds it.
    private static VisualElement _leftEl;
    private static float _outFrom = 1f;

    private static void EndOut()
    {
        try
        {
            if (_leftEl != null && _outRoot != null && _leftEl.Pointer == _outRoot.Pointer
                && (_leftEl.panel == null || _leftEl.resolvedStyle.display == DisplayStyle.None))
            {
                _leftEl.style.opacity = new StyleFloat(StyleKeyword.Null);
                _leftEl = null;
            }
        }
        catch { _leftEl = null; }
        _out = null; _outRoot = null;
    }

    private static void ClearLeft()
    {
        if (_leftEl == null || _out != null) return;   // a fade-out still running ends first (EndOut)
        try { _leftEl.style.opacity = new StyleFloat(StyleKeyword.Null); } catch { }
        _leftEl = null;
    }

    // (d) one line per Continue (12 a session, then every 25th as a count)
    private static void ProcLine(float now)
    {
        if (_procLogged) return;
        _procLogged = true;
        if (!Array.Exists(Laid, x => x >= 0))
        {
            // B59/B60's "card #2, seen via scan": a ProcessingCard FM keeps hidden or covered (its tiles never lay out)
            if (_phantomNotes < 2) { _phantomNotes++; Out.Line($"procfade: card #{_cards}: its tiles never laid out (a card FM keeps hidden), not a Continue"); }
            return;
        }
        _procCount++;
        int ms(float t) => t < 0 ? -1 : (int)(t * 1000);
        string inPart = _inAt >= 0 ? $"in {ms(_inAt - _t0)}-{(_inEndAt >= 0 ? ms(_inEndAt - _t0).ToString() : "?")} ms by the clock" : $"in: {_inWhy}";
        string tiles = _faded > 0 ? $"{_faded} tiles faded (first {ms(_firstFade)} ms)" : "no tile faded (content there at once)";
        string outPart = _outPath.Length > 0 ? "out: " + _outPath
            : "out: none (FM hid the card without its panel animator); next lever: fade the next screen in over the card's last frame";
        // each table in full on the first 4 Continues, then only the slowest (log budget)
        string line = $"procfade: card #{_cards}: {inPart}; {tiles}; {(_procNotes < 4 ? TablesPart() : TablesBrief())}; {outPart}; frame max {_maxFrame * 1000:0} ms";
        if (_procNotes < 8) { _procNotes++; Out.Line(line); }
        else if (_procCount % 25 == 0 && _procNotes < 12) { _procNotes++; Out.Line($"procfade: {_procCount} Continues; the last: " + line.Substring(10)); }
    }
}
