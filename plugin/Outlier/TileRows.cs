using System;
using System.Collections.Generic;
using System.Diagnostics;
using HarmonyLib;
using SI.Bindable;
using SI.Core;
using UnityEngine.UIElements;

namespace Outlier;

// 0.16: Team and Player Analytics keep one arrangement whatever is selected: TileOrder's order, one width, equal rows.
//  * FM hands its grid the pinned visuals (GridSelector.SetList: copied into m_items, then BuildGrid makes the rows from those).
//    The list alone doesn't say what a visual is, so it is held back for the frame or two FM takes to answer with the titles
//    (at most Wait), while the page keeps what it shows. BuildGrid then finds the grid's own copy in our order. FM's list and
//    what it has saved are never touched.
//  * No answer in time: FM's order, and the page is put in order once its tiles show their titles.
//  * Rows get their look in ultrawide.uss: olr-dh-short4 to 6 (a last row that ends early, by the graphs a full row has: its
//    graphs keep the width of the others), olr-dh-tall (a row with a pizza). Fewer graphs than a row holds share its width.
internal static class TileRows
{
    private const double Wait = 0.5;
    private const string Item = "datahubvisualisation";
    private static readonly string[] Early = { "olr-dh-short4", "olr-dh-short5", "olr-dh-short6" };

    private sealed class Grid
    {
        public GridSelector G;
        public Il2CppSystem.Collections.IList Held;             // FM's list, not handed on yet
        public double Until;
        public int Turn, Left;                                  // which list the answers are for
        public readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> Asks = new();
        public readonly Dictionary<IntPtr, (TypedValue Of, string Title)> Titles = new();
    }

    private static readonly Dictionary<IntPtr, Grid> Grids = new();
    private static readonly List<IntPtr> Gone = new();
    private static bool _on, _passing;
    private static int _faults, _notes;

    private static double Now => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;
    private static void Note(string s) { if (_notes++ < 40) Out.Line("tilerows: " + s); }

    public static void Install(Harmony h)
    {
        h.Patch(AccessTools.Method(typeof(GridSelector), nameof(GridSelector.SetList)), prefix: new HarmonyMethod(typeof(TileRows), nameof(ListPrefix)));
        h.Patch(AccessTools.Method(typeof(GridSelector), nameof(GridSelector.BuildGrid)),
            prefix: new HarmonyMethod(typeof(TileRows), nameof(BuildPrefix)), postfix: new HarmonyMethod(typeof(TileRows), nameof(BuildPostfix)));
        _on = true;
    }

    private static bool Ours(GridSelector g) => g != null && g.ItemParamName == Item && g.ClassListContains("olr-dh-rows");

    private static bool ListPrefix(GridSelector __instance, Il2CppSystem.Collections.IList items)
    {
        if (_passing) return true;
        if (!_on)
        {
            if (Grids.Count > 0 && __instance != null && Grids.TryGetValue(__instance.Pointer, out var old)) old.Held = null;   // this one is newer
            return true;
        }
        try
        {
            if (!Ours(__instance)) return true;
            if (!Grids.TryGetValue(__instance.Pointer, out var s)) Grids[__instance.Pointer] = s = new Grid { G = __instance };
            Fm.Release(s.Asks);                                 // whatever comes now, a list still held is out of date
            s.Asks.Clear();
            s.Titles.Clear();
            s.Held = null;
            int turn = ++s.Turn, n = items == null ? 0 : Fm.N(items);
            if (n < 2) return true;
            s.Left = n;
            s.Held = items;
            s.Until = Now + Wait;
            for (int i = 0; i < n; i++)
            {
                var v = items[i]?.TryCast<TypedValue>();
                if (v?.Get() == null) { s.Left--; continue; }
                var at = v.Pointer;
                bool told = false;
                s.Titles[at] = (v, null);
                s.Asks.Add(Fm.Request(Fm.Rewrap(v), "ObservationData.GraphType", x =>
                {
                    if (turn != s.Turn) return;
                    var t = Fm.Text(x?.AsString() ?? "");
                    if (string.IsNullOrWhiteSpace(t)) return;
                    s.Titles[at] = (v, t);
                    if (!told) { told = true; s.Left--; }
                }));
            }
            return false;
        }
        catch (Exception e)
        {
            Fault(e);
            if (__instance != null && Grids.TryGetValue(__instance.Pointer, out var s)) { s.Turn++; s.Held = null; }
            return true;
        }
    }

    // Every frame: lists whose titles are in go on to FM.
    public static void Frame()
    {
        if (Grids.Count == 0) return;
        double now = Now;
        Gone.Clear();
        foreach (var (p, s) in Grids)
        {
            if (s.Held != null) { if (s.Left <= 0 || now >= s.Until) Pass(s, now); }
            else if (s.G.panel == null) Gone.Add(p);
        }
        foreach (var p in Gone) { Fm.Release(Grids[p].Asks); Grids.Remove(p); }
    }

    private static void Pass(Grid s, double now)
    {
        var list = s.Held;
        s.Held = null;
        s.Turn++;                                               // answers from here on are for nobody
        Fm.Release(s.Asks);
        s.Asks.Clear();
        Note($"{s.Titles.Count} visuals, {Math.Max(0, s.Left)} without a title, held {(now - (s.Until - Wait)) * 1000:0} ms");
        _passing = true;
        try { s.G.SetList(list); }
        catch (Exception e) { Fault(e); }
        finally { _passing = false; }
    }

    private static void BuildPrefix(GridSelector __instance)
    {
        if (!_on) return;
        try
        {
            if (__instance == null || !Grids.TryGetValue(__instance.Pointer, out var s) || s.Titles.Count == 0) return;
            Sort(s);
        }
        catch (Exception e) { Fault(e); }
    }

    // True when the grid's own list was put in another order.
    private static bool Sort(Grid s)
    {
        var items = s.G.m_items;
        int n = items?.Count ?? 0;
        if (n < 2) return false;
        var had = new TypedValue[n];
        var titles = new string[n];
        for (int i = 0; i < n; i++)
        {
            had[i] = items[i];
            titles[i] = had[i] != null && s.Titles.TryGetValue(had[i].Pointer, out var t) ? t.Title : null;
        }
        var places = TileOrder.Places(titles);
        bool moved = false;
        for (int i = 0; i < n; i++) if (places[i] != i) { items[i] = had[places[i]]; moved = true; }
        return moved;
    }

    private static void BuildPostfix(GridSelector __instance)
    {
        if (!_on) return;
        try
        {
            if (__instance == null || !Grids.TryGetValue(__instance.Pointer, out var s)) return;
            var items = __instance.m_items;
            var rows = __instance.m_virtualisedLists;
            int n = items?.Count ?? 0, cols = Math.Max(1, __instance.m_columns);
            for (int r = 0; rows != null && r < rows.Count; r++)
            {
                bool tall = false;
                for (int i = r * cols; i < Math.Min(n, (r + 1) * cols) && !tall; i++)
                    tall = items[i] != null && s.Titles.TryGetValue(items[i].Pointer, out var t) && TileOrder.Pizza(t.Title);
                var row = rows[r];
                if (row == null) continue;
                row.EnableInClassList("olr-dh-tall", tall);
                bool early = n > cols && n < (r + 1) * cols;
                for (int c = 0; c < Early.Length; c++) row.EnableInClassList(Early[c], early && cols == c + 4);
            }
        }
        catch (Exception e) { Fault(e); }
    }

    // The titles the tiles show, from Sections' look at the page (left to right, then down): where FM gave no answer in time, the
    // page is put in order by these, once.
    internal static void Seen(VisualElement grid, List<(VisualElement Item, string Title)> tiles)
    {
        if (!_on || grid == null || !Grids.TryGetValue(grid.Pointer, out var s) || s.Held != null || s.Titles.Count == 0) return;
        try
        {
            var items = s.G.m_items;
            if (items == null || items.Count != tiles.Count) return;
            bool learnt = false;
            for (int i = 0; i < tiles.Count; i++)
                if (items[i] != null && s.Titles.TryGetValue(items[i].Pointer, out var t) && t.Title == null) { s.Titles[items[i].Pointer] = (t.Of, tiles[i].Title); learnt = true; }
            if (!learnt || !Sort(s)) return;
            Note("put in order by the titles the page shows");
            s.G.BuildGrid(true);
        }
        catch (Exception e) { Fault(e); }
    }

    private static void Fault(Exception e)
    {
        if (_faults++ < 3) Out.Line("tilerows: " + Settings.FirstLine(e.Message));
        if (_faults != 3) return;
        _on = false;                                            // lists still held go on in Frame, in FM's order
        Out.Line("tilerows: off for this session, the graphs stay in FM's order");
    }
}
