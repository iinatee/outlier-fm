using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using HarmonyLib;
using SI.Bindable;
using SI.Core;
using SI.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// Team and Player Analytics' graphs: a fixed order (TileOrder, 0.16) and, from 0.17, together always as large as the page
// (TileLayout), moving to their new places when one is switched on or off.
//  * FM hands its grid the pinned visuals (GridSelector.SetList: copied into m_items, then BuildGrid makes rows of lists from those).
//    The list alone doesn't say what a visual is, so it is held back for the frame or two FM takes to answer with the titles
//    (at most Wait), while the page keeps what it shows. FM's list and what it has saved are never touched.
//  * FM is told that a row holds one graph (CalculateNumberOfColumns), so each stands in a list and a holder of its own, which
//    Outlier places outright: any row can hold any number, and nothing is made again when one graph moves.
//  * A graph switched off is parked beside the page as it is and comes back at once; one switched on is added to the others
//    (FM's own CreateHorizontalList). FM's grid is made again only when what the page shows is really another list (0.16 did it at
//    every press: 33 ms of Outlier's and 90 of FM's, then every graph anew).
//  * A move is made with the holder's translate and scale alone: laid out and drawn once, at its new size.
//  * With nothing pinned FM shows a set of its own (six for a team: "Deselecting all loads some graphs by default"). Picker says when the
//    person has switched off the last one (Clear); then none is shown, also in later sessions, until one is switched on.
internal static class TileRows
{
    private const double Wait = 0.5;
    private const float Move = 0.24f, Away = -20000f;
    private const string Item = "datahubvisualisation", CardClass = "olr-dh-card", ListClass = "olr-dh-list";

    private sealed class Card
    {
        public TypedValue Of;
        public string Title;
        public VirtualisedList List;
        public VisualElement Wrap;
        public bool On, Placed;                                  // Placed: it stood on the page before this arrangement
        public TileLayout.Cell At;
        public float Dx, Dy, Sx = 1f, Sy = 1f;                  // where the running move began
        public bool Moves, Fades;
        public float Width = -1f;                                // the item width its list was last told
    }

    private sealed class Grid
    {
        public GridSelector G;
        public string Tab;
        public Il2CppSystem.Collections.IList Held, Back;       // FM's list, not handed on yet; the one kept from the page by Clear
        public double Until;
        public int Turn, Left;                                  // which list the answers are for
        public readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> Asks = new();
        public readonly List<(TypedValue Of, string Title)> Asked = new();       // FM's list with what is known of it
        public readonly List<Card> Cards = new();               // one for each of the grid's lists, in its order
        public ScrollView Scroll;
        public Label None;
        public float W, H;
        public double MoveAt = -1, Lost;
        public bool Fresh, Blank;                               // FM has our list and hasn't built from it yet; it was given none
        public readonly List<(TypedValue Of, string Title, bool On)> Made = new();   // what the grid is being built from
    }

    private static readonly Dictionary<IntPtr, Grid> Grids = new();
    private static readonly List<IntPtr> Gone = new();
    private static readonly HashSet<string> Cleared = new();
    private static bool _on, _passing, _undo, _clearedRead;
    private static int _faults, _notes;

    private static double Now => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;
    private static void Note(string s) { if (_notes++ < 60) Out.Line("tilerows: " + s); }

    public static void Install(Harmony h)
    {
        h.Patch(AccessTools.Method(typeof(GridSelector), nameof(GridSelector.SetList)), prefix: new HarmonyMethod(typeof(TileRows), nameof(ListPrefix)));
        h.Patch(AccessTools.Method(typeof(GridSelector), nameof(GridSelector.BuildGrid)),
            prefix: new HarmonyMethod(typeof(TileRows), nameof(BuildPrefix)), postfix: new HarmonyMethod(typeof(TileRows), nameof(BuildPostfix)));
        h.Patch(AccessTools.Method(typeof(GridSelector), nameof(GridSelector.CalculateNumberOfColumns)), postfix: new HarmonyMethod(typeof(TileRows), nameof(ColumnsPostfix)));
        h.Patch(AccessTools.Method(typeof(GridSelector), nameof(GridSelector.AvailableGridSizeChanged)), prefix: new HarmonyMethod(typeof(TileRows), nameof(SizePrefix)));
        _on = true;
    }

    private static bool Ours(GridSelector g) => g != null && g.ItemParamName == Item && g.ClassListContains("olr-dh-rows");

    // One graph to each of FM's rows.
    private static void ColumnsPostfix(GridSelector __instance, ref int __result)
    {
        if (!_on) return;
        try { if (Ours(__instance)) __result = 1; } catch (Exception e) { Fault(e); }
    }

    // FM would give every graph the whole width again; Frame sees the page's new size.
    private static bool SizePrefix(GridSelector __instance)
    {
        if (!_on || __instance == null) return true;
        return !Grids.TryGetValue(__instance.Pointer, out var s) || s.Cards.Count == 0;
    }

    // ---- none at all -----------------------------------------------------------------------------------------------

    private static string ClearedFile => Path.Combine(Out.Dir, "datahub-none.txt");

    private static void ReadCleared()
    {
        if (_clearedRead) return;
        _clearedRead = true;
        try { if (File.Exists(ClearedFile)) foreach (var l in File.ReadAllLines(ClearedFile)) if (l is "team" or "player") Cleared.Add(l); } catch { }
    }

    internal static bool IsClear(string tab) { ReadCleared(); return _on && tab != null && Cleared.Contains(tab); }

    // Picker: the last graph of a tab was switched off (none: true) or one is about to be switched on.
    // back: FM has some pinned after all (another game's pins, say): the list it sent goes on the page.
    internal static void Clear(string tab, bool none, bool back = false)
    {
        ReadCleared();
        if (!_on || tab == null || !(none ? Cleared.Add(tab) : Cleared.Remove(tab))) return;
        Note($"{tab}: {(none ? "none selected, so none shown (FM's own choice is kept away)" : "selected again")}");
        try { File.WriteAllLines(ClearedFile, Cleared); } catch { }
        if (!none && !back) return;
        foreach (var s in Grids.Values)
        {
            if (TabOf(s) != tab) continue;
            if (!none) { if (s.Back != null && s.Held == null) try { s.G.SetList(s.Back); } catch (Exception e) { Fault(e); } s.Back = null; continue; }
            foreach (var c in s.Cards) c.On = false;
            try { Arrange(s, false); } catch (Exception e) { Fault(e); }
        }
    }

    private static string TabOf(Grid s)
    {
        if (s.Tab != null) return s.Tab;
        for (VisualElement a = s.G; a != null; a = a.hierarchy.parent)
        {
            string n = a.name ?? "";
            if (n.Contains("PlayerAnalytics")) return s.Tab = "player";
            if (n.Contains("TeamAnalysis") || n.Contains("TeamAnalytics")) return s.Tab = "team";
        }
        return null;
    }

    // ---- FM's list -------------------------------------------------------------------------------------------------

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
            s.Asked.Clear();
            s.Held = null;
            int turn = ++s.Turn, n = items == null ? 0 : Fm.N(items);
            if (items == null) return true;
            s.Left = n;
            s.Held = items;
            s.Until = Now + Wait;
            for (int i = 0; i < n; i++)
            {
                int at = i;
                var v = items[i]?.TryCast<TypedValue>();
                s.Asked.Add((v, null));
                if (v?.Get() == null) { s.Left--; continue; }
                bool told = false;
                s.Asks.Add(Fm.Request(Fm.Rewrap(v), "ObservationData.GraphType", x =>
                {
                    if (turn != s.Turn) return;
                    var t = Fm.Text(x?.AsString() ?? "");
                    if (string.IsNullOrWhiteSpace(t)) return;
                    s.Asked[at] = (v, t);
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

    // Every frame: lists whose titles are in go on, a page of another size is filled anew, moves run.
    public static void Frame()
    {
        if (Grids.Count == 0) return;
        if (_undo) { Undo(); return; }
        double now = Now;
        Gone.Clear();
        foreach (var (p, s) in Grids)
        {
            try
            {
                if (s.Held != null) { if (s.Left <= 0 || now >= s.Until) Pass(s, now); }
                else if (s.G.panel == null) { Gone.Add(p); continue; }
                if (s.Cards.Count == 0 && !s.Blank) continue;
                if (Size(s, out float w, out float h)) { s.Lost = 0; if (Math.Abs(w - s.W) > 0.6f || Math.Abs(h - s.H) > 0.6f) Arrange(s, false); }
                else if (s.W == 0f && w > 100f && s.Cards.Count > 0)
                {
                    // the grid stands on the page and the room round it can't be told: never a page of unplaced graphs
                    if (s.Lost == 0) s.Lost = now;
                    else if (now - s.Lost > 1.0) { _faults = 2; throw new InvalidOperationException("the room for the graphs could not be read"); }
                }
                if (s.MoveAt >= 0) Step(s, now);
            }
            catch (Exception e) { Fault(e); }
            if (_undo) return;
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
        int late = Math.Max(0, s.Left);
        double held = (now - (s.Until - Wait)) * 1000;
        if (IsClear(TabOf(s)))
        {
            s.Back = list;
            foreach (var c in s.Cards) c.On = false;
            if (s.Cards.Count > 0) { Arrange(s, false); return; }
            s.Asked.Clear();
            list = new Il2CppSystem.Collections.Generic.List<TypedValue>().Cast<Il2CppSystem.Collections.IList>();
        }
        else if (Take(s, out string why))
        {
            Note($"{s.Asked.Count} visuals, held {held:0} ms: {why}");
            return;
        }
        else Note($"{s.Asked.Count} visuals, {late} without a title, held {held:0} ms: the grid is made ({why})");
        s.Fresh = true;
        s.Blank = Fm.N(list) == 0;
        _passing = true;
        try { s.G.SetList(list); }
        catch (Exception e) { Fault(e); }
        finally { _passing = false; }
    }

    // What FM lists now, from the graphs that stand already and those that are new. False: the grid has to be made by FM.
    private static bool Take(Grid s, out string why)
    {
        why = "a new page";
        if (s.Cards.Count == 0) return false;
        var found = new Card[s.Asked.Count];
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int added = 0;
        for (int i = 0; i < found.Length; i++)
        {
            var (of, title) = s.Asked[i];
            if (of == null || title == null) { why = "one without a title"; return false; }
            if (!seen.Add(title)) { why = "two of one title"; return false; }
            var c = s.Cards.Find(q => string.Equals(q.Title, title, StringComparison.OrdinalIgnoreCase));
            if (c == null) { added++; continue; }
            if (c.Of == null || !(c.Of.Pointer == of.Pointer || c.Of.Equals(of))) { why = $"'{title}' is another one now, {of.GetIl2CppType()?.Name}"; return false; }
            found[i] = c;
        }
        foreach (var c in s.Cards) c.On = false;
        var items = s.G.m_items;
        var lists = s.G.m_virtualisedLists;
        if (items == null || lists == null || items.Count != s.Cards.Count || lists.Count != s.Cards.Count) { why = "FM's grid is not as it was left"; return false; }
        for (int i = 0; i < found.Length; i++)
        {
            var c = found[i];
            if (c == null)
            {
                int at = items.Count;
                items.Add(s.Asked[i].Of);
                s.G.CreateHorizontalList(at, Math.Max(100f, s.W));
                if (lists.Count != at + 1) { why = "FM made no list for a new one"; return false; }
                s.Cards.Add(c = CardOf(lists[at], s.Asked[i].Of, s.Asked[i].Title));
            }
            c.On = true;
        }
        Arrange(s, true);
        why = $"{added} made, {found.Length - added} kept";
        return true;
    }

    private static Card CardOf(VirtualisedList list, TypedValue of, string title)
    {
        var c = new Card { List = list, Of = of, Title = title, Wrap = list.hierarchy.parent };
        c.Wrap.AddToClassList(CardClass);
        c.List.AddToClassList(ListClass);
        c.Wrap.style.translate = new Translate(Away, 0f);       // out of sight until it has its place
        return c;
    }

    // The grid's own copy of the list in our order, before FM makes the graphs: the order they are walked with the keys.
    private static void BuildPrefix(GridSelector __instance)
    {
        if (!_on) return;
        try
        {
            if (__instance == null || !Grids.TryGetValue(__instance.Pointer, out var s)) return;
            s.Made.Clear();
            var items = __instance.m_items;
            int n = items?.Count ?? 0;
            // FM builds anew by itself from what stands there, the graphs that are switched off among them
            if (!s.Fresh && n == s.Cards.Count) { foreach (var c in s.Cards) s.Made.Add((c.Of, c.Title, c.On)); return; }
            if (n != s.Asked.Count) return;
            var titles = new string[n];
            for (int i = 0; i < n; i++) titles[i] = s.Asked[i].Title;
            var places = TileOrder.Places(titles);
            for (int i = 0; i < n; i++) { var (of, title) = s.Asked[places[i]]; s.Made.Add((of, title, true)); items[i] = of; }
        }
        catch (Exception e) { Fault(e); }
    }

    private static void BuildPostfix(GridSelector __instance)
    {
        if (!_on) return;
        try
        {
            if (__instance == null || !Grids.TryGetValue(__instance.Pointer, out var s)) return;
            s.Cards.Clear();
            s.Fresh = false;
            if (s.None?.hierarchy.parent == null) s.None = null;        // it went with the rest when FM emptied its grid
            var lists = __instance.m_virtualisedLists;
            int n = lists?.Count ?? 0;
            for (int i = 0; i < n; i++)
            {
                var of = i < s.Made.Count ? s.Made[i] : (null, null, true);
                var c = CardOf(lists[i], of.Of, of.Title);
                c.On = of.On;
                s.Cards.Add(c);
            }
            Arrange(s, false);
        }
        catch (Exception e) { Fault(e); }
    }

    // The titles the tiles show, from Sections' look at the page: where FM gave no answer in time, the graphs take their
    // places by these.
    internal static void Seen(VisualElement grid, List<(VisualElement Item, string Title)> tiles)
    {
        if (!_on || grid == null || !Grids.TryGetValue(grid.Pointer, out var s) || s.Held != null) return;
        try
        {
            if (!s.Cards.Exists(c => c.Title == null)) return;
            bool learnt = false;
            foreach (var (item, title) in tiles)
            {
                VisualElement a = item;
                while (a != null && !a.ClassListContains(CardClass) && a.Pointer != grid.Pointer) a = a.hierarchy.parent;
                var c = a == null ? null : s.Cards.Find(q => q.Wrap.Pointer == a.Pointer);
                if (c == null || c.Title != null) continue;
                c.Title = title;
                learnt = true;
            }
            if (!learnt) return;
            Note("put in order by the titles the page shows");
            Arrange(s, true);
        }
        catch (Exception e) { Fault(e); }
    }

    // ---- the page -------------------------------------------------------------------------------------------------

    // The room the graphs have: what the page shows of its scrolling part.
    private static bool Size(Grid s, out float w, out float h)
    {
        w = h = 0f;
        if (s.Scroll == null)
            for (VisualElement a = s.G.hierarchy.parent; a != null && s.Scroll == null; a = a.hierarchy.parent) s.Scroll = a.TryCast<ScrollView>();
        if (s.Scroll == null) return false;
        var view = s.Scroll.contentViewport;
        w = s.G.layout.width;
        h = view.layout.height;
        float k = view.worldBound.height / h, off = (s.G.worldBound.yMin - s.Scroll.contentContainer.worldBound.yMin) / k;   // what stands over the grid
        if (off > 0f) h -= off;
        return !float.IsNaN(w) && !float.IsNaN(h) && w > 100f && h > 100f;
    }

    // Every graph that is on to its place. move: from where it stands now; one that wasn't there appears.
    private static void Arrange(Grid s, bool move)
    {
        var on = s.Cards.FindAll(c => c.On);
        var places = TileOrder.Places(on.ConvertAll(c => c.Title));
        if (!Size(s, out float w, out float h)) { s.W = s.H = 0f; return; }     // not laid out yet: Frame asks again
        s.W = w; s.H = h;
        if (s.MoveAt >= 0) Step(s, double.MaxValue);
        var cells = TileLayout.Cells(on.Count, w + TileLayout.Gap - 1f, h, out float total);   // the last of a row ends at the page's edge
        var gs = s.G.style;
        gs.minHeight = Math.Max(total, MathF.Floor(h));
        gs.height = Math.Max(total, MathF.Floor(h));
        bool sized = false, moves = false;
        float from = 0f;
        try { from = s.Scroll.scrollOffset.y; } catch { }
        for (int i = 0; i < on.Count; i++)
        {
            var c = on[places[i]];
            var to = cells[i];
            var was = c.At;
            bool stood = c.Placed, size = !stood && was.W == 0f || Math.Abs(was.W - to.W) > 0.5f || Math.Abs(was.H - to.H) > 0.5f;
            c.At = to;
            c.Placed = true;
            var st = c.Wrap.style;
            if (was.W == 0f) st.position = Position.Absolute;
            st.left = to.X; st.top = to.Y;
            if (size)
            {
                st.width = to.W - TileLayout.Gap; st.height = to.H;     // the gap under it is the tile's own (FM's margin)
                sized = true;
            }
            if (Math.Abs(c.Width - to.W) > 0.5f)
            {
                c.Width = to.W;
                var ctl = c.List.Controller?.TryCast<FixedSizeVirtualisationController>();
                if (ctl != null) ctl.ItemSize = to.W - TileLayout.Gap;
            }
            bool seen = to.Y < from + h && to.Y + to.H > from || stood && was.Y < from + h && was.Y + was.H > from;
            c.Moves = move && stood && seen && (size || was.X != to.X || was.Y != to.Y);
            c.Fades = move && !stood && seen;
            if (c.Moves) { c.Dx = was.X - to.X; c.Dy = was.Y - to.Y; c.Sx = was.W / to.W; c.Sy = was.H / to.H; }
            Put(c, c.Moves ? 0f : 1f);
            st.opacity = c.Fades ? 0f : StyleKeyword.Null;
            moves |= c.Moves || c.Fades;
        }
        foreach (var c in s.Cards)
            if (!c.On && (c.Placed || c.At.W == 0f))
            {
                c.Placed = false;
                var st = c.Wrap.style;
                if (c.At.W == 0f) { st.position = Position.Absolute; st.left = 0f; st.top = 0f; st.width = Math.Max(400f, w / 5f); st.height = Math.Max(300f, h / 2f); }
                st.opacity = StyleKeyword.Null;
                st.translate = new Translate(Away, 0f);         // as it is, out of sight: nothing in it is drawn or made again
                st.scale = new UnityEngine.UIElements.Scale(Vector3.one);
            }
        Empty(s, on.Count == 0);
        s.MoveAt = moves ? Now : -1;
        Sections.Look(s.G);
        if (sized) { ZoneMaps.Fit(); Projection.Resized(); InsightPlot.Resized(); }
    }

    private static void Put(Card c, float k)
    {
        var st = c.Wrap.style;
        if (k >= 1f) { st.translate = StyleKeyword.Null; st.scale = StyleKeyword.Null; return; }
        st.transformOrigin = new TransformOrigin(0f, 0f, 0f);
        float u = 1f - k;
        st.translate = new Translate(c.Dx * u, c.Dy * u);
        st.scale = new UnityEngine.UIElements.Scale(new Vector3(1f + (c.Sx - 1f) * u, 1f + (c.Sy - 1f) * u, 1f));
    }

    private static void Step(Grid s, double now)
    {
        float t = (float)Math.Min(1.0, (now - s.MoveAt) / Move), k = TileLayout.Ease(t);
        foreach (var c in s.Cards)
        {
            if (c.Moves) Put(c, t >= 1f ? 1f : k);
            if (c.Fades) c.Wrap.style.opacity = t >= 1f ? StyleKeyword.Null : k;
            if (t >= 1f) c.Moves = c.Fades = false;
        }
        if (t >= 1f) s.MoveAt = -1;
    }

    private static void Empty(Grid s, bool none)
    {
        if (!none) { if (s.None != null) s.None.style.display = DisplayStyle.None; return; }
        if (s.None == null)
        {
            s.None = new Label("No graphs selected. Pick one from the list above.") { name = "olr-dh-none", pickingMode = PickingMode.Ignore };
            var st = s.None.style;
            st.position = Position.Absolute;
            st.left = 0f; st.right = 0f; st.top = 120f;
            st.unityTextAlign = TextAnchor.MiddleCenter;
            st.fontSize = 15f;
            st.color = KeyFindings.Muted;
            s.G.hierarchy.Add(s.None);
            Tip.Font(s.G, s.None);
        }
        s.None.style.display = DisplayStyle.Flex;
    }

    // Outlier places this grid's graphs (Picker: the first of them stands at the grid's top).
    internal static bool Places(VisualElement grid) => _on && grid != null && Grids.TryGetValue(grid.Pointer, out var s) && s.Cards.Count > 0;

    // The holder of a graph that is switched off, among the grid's children.
    internal static bool Parked(VisualElement grid, VisualElement child) =>
        _on && grid != null && child != null && Grids.TryGetValue(grid.Pointer, out var s) && s.Cards.Exists(c => !c.On && c.Wrap.Pointer == child.Pointer);

    // How large the tile round this element is, where Outlier places it.
    internal static bool Room(VisualElement e, out float w, out float h)
    {
        w = h = 0f;
        if (!_on || Grids.Count == 0) return false;
        for (var a = e; a != null; a = a.hierarchy.parent)
        {
            if (!a.ClassListContains(CardClass)) continue;
            foreach (var s in Grids.Values)
                foreach (var c in s.Cards)
                    if (c.Wrap.Pointer == a.Pointer) { w = c.At.W - TileLayout.Gap; h = c.At.H - TileLayout.Gap; return w > 50f; }
            return false;
        }
        return false;
    }

    // ---- faults --------------------------------------------------------------------------------------------------

    private static void Fault(Exception e)
    {
        if (_faults++ < 3) Out.Line("tilerows: " + Settings.FirstLine(e.Message));
        if (_faults != 3) return;
        _on = false;
        _undo = true;                                           // in Frame, not in the middle of FM's own work
        Out.Line("tilerows: off for this session, the graphs stand as FM has them");
    }

    private static void Undo()
    {
        _undo = false;
        foreach (var s in Grids.Values)
        {
            try
            {
                Fm.Release(s.Asks);
                s.G.style.minHeight = StyleKeyword.Null; s.G.style.height = StyleKeyword.Null;
                if (s.Held != null) s.G.SetList(s.Held);
                s.G.BuildGrid(true);
            }
            catch (Exception e) { Out.Line("tilerows: " + Settings.FirstLine(e.Message)); }
        }
        Grids.Clear();
    }
}
