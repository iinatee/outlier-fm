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

// Team and Player Analytics' graphs: which of FM's stand on the page, in what order (TileOrder, 0.16) and where: together always as large
// as the page (TileLayout, 0.17), moving to their new places when one is switched on or off.
//  * FM hands its grid the pinned visuals (GridSelector.SetList: copied into m_items, then BuildGrid makes rows of lists from those).
//    The list alone doesn't say what a visual is, so it is held back for the frame or two FM takes to answer with the titles
//    (at most Wait), while the page keeps what it shows. FM's list and what it has saved are never touched.
//  * 0.19: FM's list is only where the graphs come from. Which of them stand on the page is what HubPicks says, and nothing else: FM gets
//    those alone to make, the others are kept by as they were handed over, and a graph that is picked is made from there at once.
//    One that is picked and isn't in FM's list is pinned by Picker, and comes with FM's next list.
//  * FM is told that a row holds one graph (CalculateNumberOfColumns), so each stands in a list and a holder of its own, which
//    Outlier places outright: any row can hold any number, and nothing is made again when one graph moves.
//  * A graph switched off is parked beside the page as it is and comes back at once; one switched on is added to the others
//    (FM's own CreateHorizontalList). FM's grid is made again only when what the page shows is really another list.
//  * A move is made with the holder's translate and scale alone: laid out and drawn once, at its new size.
//  * 0.19: a page that is made is not seen before all its graphs are drawn; then it comes in once, whole. A graph that is added keeps its
//    place empty until it is drawn.
internal static class TileRows
{
    private const double Wait = 0.5;
    private const float Move = 0.26f, Away = -20000f;
    private const float PageCap = 1.4f, GraphCap = 1.2f;        // the longest a page, or one graph, is kept out of sight
    private const int MakeAtOnce = 4;                           // graphs made in one frame when many are picked
    private const double Press = 3.0;                           // how long a graph Outlier pinned is waited for
    private const string Item = "datahubvisualisation", CardClass = "olr-dh-card", ListClass = "olr-dh-list";

    private sealed class Card
    {
        public TypedValue Of;
        public string Title;
        public VirtualisedList List;
        public VisualElement Wrap;
        public bool On, Placed;                                  // Placed: it stood on the page before this arrangement
        public TileLayout.Cell At, From;                        // From: where the running move began
        public bool Moves, Fades, Leaves;
        public bool Fresh;                                      // made for a page that stands already: seen once it is drawn
        public float Alpha;                                     // how far in it was when it began to come or to go
        public bool Old;                                        // switched off while FM's figures became others: filled again when it comes back
        public float Width = -1f;                                // the item width its list was last told
    }

    private sealed class Grid
    {
        public GridSelector G;
        public string Tab;
        public TypedValue Who;                                  // a player's own page: whose
        public double At;                                       // when FM last gave it a list
        public Il2CppSystem.Collections.IList Held;             // FM's list, not handed on yet
        public double Until;
        public int Turn, Left;                                  // which list the answers are for
        public readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> Asks = new();
        public readonly List<(TypedValue Of, string Title)> Asked = new();       // FM's list with what is known of it
        public readonly List<(TypedValue Of, string Title)> Making = new();      // the part of it FM is given to make
        public List<(TypedValue Of, string Title)> Before;      // the list before this one, for as long as the page stands
        public readonly List<Card> Cards = new();               // one for each of the grid's lists, in its order
        public ScrollView Scroll;
        public Label None;
        public readonly List<VisualElement> Lines = new();       // between two rows
        public int Rows, NewRows;                               // how many show; those from NewRows on are still coming
        public float W, H;
        public double Lost;
        public float High;                                      // the room's height where it can't be read, 0: it can
        public float Moved = -1f;                               // how much of the running move's time is over, -1: none runs
        public double Step = -1;                                // when that was last counted
        public float Total; public bool Range;                  // how high all its graphs are together; the scroll bar is to be told
        public bool Fresh, Blank;                               // FM has our list and hasn't built from it yet; it was given none
        public bool Due, Named;                                 // picked graphs are still to be made; a title came late
        public double Again;                                    // when the picks are looked at once more (a pinned graph that never came)
        public readonly List<(TypedValue Of, string Title, bool On)> Made = new();   // what the grid is being built from
    }

    private static readonly Dictionary<IntPtr, Grid> Grids = new();
    private static readonly List<IntPtr> Gone = new();
    private static readonly Dictionary<string, double> Pinned = new();           // tab + name: when Outlier asked FM to pin it
    private static bool _on, _passing, _undo;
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

    internal static bool On => _on;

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

    // ---- for Picker ------------------------------------------------------------------------------------------------

    // The page's grid, from the moment FM has given it its first list; null: that tab isn't there.
    internal static GridSelector GridOf(string tab)
    {
        if (!_on) return null;
        Grid last = null;                                       // (a page that is on its way out may still stand under the next)
        foreach (var s in Grids.Values) try { if (s.G.panel != null && TabOf(s) == tab && (last == null || s.At > last.At)) last = s; } catch { }
        return last?.G;
    }

    // What FM lists for this page
    internal static List<string> Titles(string tab)
    {
        var g = GridOf(tab);
        return g != null && Grids.TryGetValue(g.Pointer, out var s) && !s.Asked.Exists(q => q.Title == null) ? s.Asked.ConvertAll(q => q.Title) : new();
    }

    // Has FM handed this graph over (it can be made without asking FM)?
    internal static bool Has(string tab, string name)
    {
        string n = HubPicks.Norm(name);
        foreach (var s in Grids.Values) if (TabOf(s) == tab && s.Asked.Exists(q => HubPicks.Norm(q.Title) == n)) return true;
        return false;
    }

    internal static void Pin(string tab, string name)
    {
        double now = Now;
        Pinned[tab + "|" + HubPicks.Norm(name)] = now;
        foreach (var s in Grids.Values) if (TabOf(s) == tab) s.Again = now + Press + 0.1;
    }

    // Did Outlier pin any graph of this page a moment ago?
    internal static bool Pinning(string tab)
    {
        foreach (var (k, at) in Pinned) if (Now - at < Press && k.StartsWith(tab + "|", StringComparison.Ordinal)) return true;
        return false;
    }

    // Does FM list a graph that Outlier has no name for?
    internal static bool Unknown(string tab)
    {
        foreach (var s in Grids.Values) if (TabOf(s) == tab && Unknown(s, tab)) return true;
        return false;
    }

    private static bool Unknown(Grid s, string tab) => tab != null && s.Asked.Exists(q => q.Title != null && !HubPicks.Known(tab, q.Title));

    private static bool Pinning(string tab, string name) => Pinned.TryGetValue(tab + "|" + HubPicks.Norm(name), out double at) && Now - at < Press;

    // What is selected has changed (HubPicks): the page follows in this frame.
    internal static void Picked(string tab)
    {
        if (!_on) return;
        foreach (var s in Grids.Values)
        {
            if (TabOf(s) != tab || s.Held != null) continue;    // a list that is on its way is taken by the picks as they are then
            try { if (s.G.panel != null) Follow(s); } catch (Exception e) { Fault(e); }
            if (_undo) return;
        }
    }

    // The graphs that are picked on, the rest off; those FM has handed over and that don't stand yet are made, a few a frame.
    private static void Follow(Grid s)
    {
        s.Again = 0;
        string tab = TabOf(s);
        if (tab == null) return;
        if (Down(s)) return;                                    // FM has taken the page down: its next list comes with the page
        if (s.Cards.Count == 0)
        {
            if (s.Asked.Exists(q => q.Title != null && HubPicks.Has(tab, q.Title))) Give(s);
            return;
        }
        bool changed = false;
        foreach (var c in s.Cards)
        {
            bool on = Wanted(s, tab, c.Title);
            if (on && !c.On && c.Old && c.Of != null) { c.Old = false; Give(s, s.Cards.IndexOf(c), c.Of, true); }
            changed |= on != c.On;
            c.On = on;
        }
        int made = 0;
        s.Due = false;
        foreach (var (of, title) in s.Asked)
        {
            if (of == null || title == null || !HubPicks.Has(tab, title) || s.Cards.Exists(c => Same(c.Title, title))) continue;
            if (made == MakeAtOnce) { s.Due = true; break; }
            Make(s, of, title);
            made++;
        }
        if (s.Due) return;                                      // laid out once, with the last of them
        if (changed || made > 0 || s.Cards.Exists(c => c.On && !c.Placed)) Arrange(s, true);
    }

    // On the page: picked, and of what FM lists now. One Outlier has just pinned stays while FM changes from its own set to the pins.
    private static bool Wanted(Grid s, string tab, string title) =>
        title == null || HubPicks.Has(tab, title) && (s.Asked.Exists(q => Same(q.Title, title)) || Pinning(tab, title));

    private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private static string TabOf(Grid s)
    {
        if (s.Tab != null) return s.Tab;
        return s.Tab = TabOf(s.G);
    }

    // Which page's graphs these are: "team", "player", or "man", a player's own (playergraphs.py)
    internal static string TabOf(VisualElement g)
    {
        if (g != null && g.ClassListContains(ManPage.Class)) return HubPicks.Man;
        for (var a = g; a != null; a = a.hierarchy.parent)
        {
            string n = a.name ?? "";
            if (n.Contains("PlayerAnalytics")) return "player";
            if (n.Contains("TeamAnalysis") || n.Contains("TeamAnalytics")) return "team";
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
            if (s.Held == null && s.Asked.Count > 0) s.Before = new(s.Asked);
            s.Asked.Clear();
            s.Held = null;
            s.At = Now;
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
                string known = s.Cards.Find(c => c.Title != null && c.Of != null && Same(c.Of, v))?.Title;
                if (known == null && s.Before != null) foreach (var (of, title) in s.Before) if (title != null && of != null && Same(of, v)) { known = title; break; }
                if (known != null) { s.Asked[i] = (v, known); s.Left--; continue; }    // nothing to wait for
                bool told = false;
                s.Asks.Add(Fm.Request(Fm.Rewrap(v), "ObservationData.GraphType", x =>
                {
                    if (turn != s.Turn) return;
                    var t = Fm.Text(x?.AsString() ?? "");
                    if (string.IsNullOrWhiteSpace(t)) return;
                    s.Asked[at] = (v, t);
                    if (told) return;
                    told = true; s.Left--;
                    if (s.Held == null) s.Named = true;         // after its time: the graph stands already and gets its place now
                }));
            }
            if (s.Left <= 0 && s.Cards.Count > 0) Pass(s, Now);
            return false;
        }
        catch (Exception e)
        {
            Fault(e);
            if (__instance != null && Grids.TryGetValue(__instance.Pointer, out var s)) { s.Turn++; s.Held = null; }
            return true;
        }
    }

    private static bool Same(TypedValue a, TypedValue b) => a.Pointer == b.Pointer || a.Equals(b);

    // FM takes a tab's graphs down when the person leaves the tab (0.19: only where HubKeep doesn't keep the page)
    private static bool Down(Grid s) => s.Cards.Count > 0 && ((s.G.m_virtualisedLists?.Count ?? 0) == 0 || s.Cards[0].Wrap.hierarchy.parent == null);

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
                if (Down(s)) { s.Cards.Clear(); s.Moved = -1f; s.W = s.H = 0f; s.Due = false; }
                if (s.Named) Learn(s);
                if (s.Due || s.Again > 0 && now >= s.Again) Follow(s);
                if (s.Cards.Count == 0 && !s.Blank) continue;
                if (Size(s, out float w, out float h)) { s.Lost = 0; if (Math.Abs(w - s.W) > 0.6f || Math.Abs(h - s.H) > 0.6f) Arrange(s, false); }
                else if (s.W == 0f && w > 100f && s.Cards.Count > 0)
                {
                    // the grid stands on the page and the room round it can't be told: never a page of unplaced graphs
                    if (s.Lost == 0) s.Lost = now;
                    else if (now - s.Lost > 1.0 && TabOf(s) == HubPicks.Man) s.High = 640f;     // that page alone, not the Data Hub's too
                    else if (now - s.Lost > 1.0) { _faults = 2; throw new InvalidOperationException("the room for the graphs could not be read"); }
                }
                if (s.Moved >= 0f) Step(s, now);
                else if (s.Range) End(s);
            }
            catch (Exception e) { Fault(e); }
            if (_undo) return;
        }
        foreach (var p in Gone) { Fm.Release(Grids[p].Asks); Grids.Remove(p); }
    }

    // The graphs on their way to their places, in a frame between two beats
    internal static bool Moving { get { foreach (var s in Grids.Values) if (s.Moved >= 0f) return true; return false; } }
    internal static void Between()
    {
        if (_undo) return;
        double now = Now;
        try { foreach (var s in Grids.Values) if (s.Moved >= 0f && s.Held == null && s.G.panel != null) Step(s, now); }
        catch (Exception e) { Fault(e); }
    }

    // Titles that came after the grid was made
    private static void Learn(Grid s)
    {
        s.Named = false;
        foreach (var (of, title) in s.Asked)
            if (title != null && of != null && s.Cards.Find(c => c.Title == null && c.Of != null && Same(c.Of, of)) is { } c) c.Title = title;
        Follow(s);
        if (s.Cards.Count > 0) Arrange(s, true);
    }

    private static void Pass(Grid s, double now)
    {
        s.Held = null;
        int late = Math.Max(0, s.Left);
        if (late == 0) { s.Turn++; Fm.Release(s.Asks); s.Asks.Clear(); }        // answers from here on are for nobody
        double held = (now - (s.Until - Wait)) * 1000;
        string tab = TabOf(s);
        if (tab == HubPicks.Man) Meet(s, late);
        if (tab != null)
        {
            if (late == 0) HubPicks.Listed(tab, s.Asked.ConvertAll(q => q.Title));
            Hear(s, tab);
        }
        if (Take(s, out string why)) { Note($"{tab}: FM lists {s.Asked.Count}, held {held:0} ms: {why}"); Picker.Listed(tab, Unknown(s, tab)); return; }
        Note($"{tab}: FM lists {s.Asked.Count}, {late} without a title, held {held:0} ms: the grid is made ({why})");
        Give(s);
        Picker.Listed(tab, Unknown(s, tab));
    }

    // Whose page it is: another player may stand in the same grid, whose graphs hold other figures and are pinned for them alone.
    private static void Meet(Grid s, int late)
    {
        if (s.Asked.Count == 0) return;
        if (late == 0) HubPicks.Kind(s.Asked.ConvertAll(q => q.Title));
        var who = Fm.Context(s.G, "pinTargetHandlerPlayer", out _, true) ?? Fm.Context(s.G, "player", out _, true);
        if (who != null && s.Who != null && Same(who, s.Who) && ManPage.On(s.G)) return;
        s.Who = who;
        ManPage.Met(Fm.Context(s.G, "player", out _, true) ?? who, s.G);
        Projection.Another();
        Expand.Listen(s.G);
        Gone_.Clear();
        foreach (string k in Pinned.Keys) if (k.StartsWith(HubPicks.Man + "|", StringComparison.Ordinal)) Gone_.Add(k);
        foreach (string k in Gone_) Pinned.Remove(k);
        Picker.Another(HubPicks.Man);
    }
    private static readonly List<string> Gone_ = new();

    // A graph pinned or let go in FM itself is picked or let go here too.
    private static void Hear(Grid s, string tab)
    {
        if (tab != "team") return;                              // its position filter gives other lists too, which say nothing of the pins
        if (s.Before == null || s.Cards.Count == 0 || s.Asked.Exists(q => q.Title == null)) return;
        foreach (var (of, title) in s.Asked)
            foreach (var (was, name) in s.Before)
                if (Same(title, name) && (of == null || was == null || !Same(of, was))) return;      // other objects: another list, not a pin
        var (gone, come) = HubPicks.Changed(s.Before.ConvertAll(q => q.Title), s.Asked.ConvertAll(q => q.Title), n => Pinning(tab, n));
        if (gone.Count > 0 && HubPicks.Set(tab, gone, false)) Note($"{tab}: '{gone[0]}' was let go in FM");
        if (come.Count > 0 && HubPicks.Set(tab, come, true)) Note($"{tab}: '{come[0]}' was pinned in FM");
    }

    // FM makes the page: of its own list, the graphs that are picked.
    private static void Give(Grid s)
    {
        string tab = TabOf(s);
        s.Making.Clear();
        var list = new Il2CppSystem.Collections.Generic.List<TypedValue>();
        foreach (var q in s.Asked)
        {
            if (tab != null && q.Title != null && !HubPicks.Has(tab, q.Title)) continue;
            s.Making.Add(q);
            list.Add(q.Of);
        }
        s.Fresh = true;
        s.Due = false;
        s.Blank = s.Making.Count == 0;
        _passing = true;
        try { s.G.SetList(list.Cast<Il2CppSystem.Collections.IList>()); }
        catch (Exception e) { Fault(e); }
        finally { _passing = false; }
    }

    // What FM lists now, from the graphs that stand already and those that are new. False: the grid has to be made by FM.
    private static bool Take(Grid s, out string why)
    {
        why = "a new page";
        if (Down(s)) s.Cards.Clear();
        if (s.Cards.Count == 0) return false;
        string tab = TabOf(s);
        var found = new Card[s.Asked.Count];
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < found.Length; i++)
        {
            var (of, title) = s.Asked[i];
            if (tab == null || of == null || title == null) { why = "one without a title"; return false; }
            if (!seen.Add(title)) { why = "two of one title"; return false; }
            found[i] = s.Cards.Find(q => Same(q.Title, title));
        }
        var items = s.G.m_items;
        var lists = s.G.m_virtualisedLists;
        if (items == null || lists == null || items.Count != s.Cards.Count || lists.Count != s.Cards.Count) { why = "FM's grid is not as it was left"; return false; }
        // FM hands over new objects for the same graphs when it goes from its own set to the person's. After a pin of Outlier's they hold what
        // the old ones did, and the graphs stay as they are; otherwise the figures are others (Player Analytics' positions), and each graph
        // is filled again where it stands (as FM does it: RebuildPartial), those that are switched off when they come back.
        bool pin = false;
        foreach (var (k, at) in Pinned) pin |= k.StartsWith(tab + "|", StringComparison.Ordinal) && Now - at < Press;
        int filled = 0, kept = 0, was = s.Cards.Count;
        for (int i = 0; i < found.Length; i++)
        {
            var c = found[i];
            if (c == null) continue;
            var of = s.Asked[i].Of;
            bool on = HubPicks.Has(tab, c.Title);
            if (c.Of == null || !Same(c.Of, of) || c.Old && on)
            {
                bool old = c.Old || !pin;
                Give(s, s.Cards.IndexOf(c), of, old && on);
                if (old && on) filled++;
                c.Old = old && !on;
                c.Of = of;
            }
            if (on) kept++;
        }
        if (filled > 0) Hide(s);
        Follow(s);
        why = $"{s.Cards.Count - was} made, {kept} kept{(filled > 0 ? $", {filled} of them filled again" : "")}{(s.Due ? ", more to come" : "")}";
        return true;
    }

    private static void Make(Grid s, TypedValue of, string title)
    {
        var items = s.G.m_items;
        var lists = s.G.m_virtualisedLists;
        if (items == null || lists == null || items.Count != s.Cards.Count || lists.Count != s.Cards.Count) throw new InvalidOperationException("FM's grid is not as it was left");
        int at = items.Count;
        items.Add(of);
        s.G.CreateHorizontalList(at, Math.Max(100f, s.W));
        if (lists.Count != at + 1) throw new InvalidOperationException("FM made no list for a new graph");
        var c = CardOf(lists[at], of, title);
        c.On = c.Fresh = true;
        s.Cards.Add(c);
    }

    // Another object for a graph that stands: in FM's list, in the graph's own list of one, and (fill) on the graph itself.
    private static void Give(Grid s, int at, TypedValue of, bool fill)
    {
        s.G.m_items[at] = of;
        var list = s.G.m_virtualisedLists[at];
        var own = list.m_items?.TryCast<Il2CppSystem.Collections.Generic.List<TypedValue>>();
        if (own == null || own.Count != 1) throw new InvalidOperationException("a graph's own list is not as expected");
        own[0] = of;
        if (!fill) return;
        s.G.m_boundElements?.Remove(at);
        list.Refresh();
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
            if (n != s.Making.Count) return;
            var titles = new string[n];
            for (int i = 0; i < n; i++) titles[i] = s.Making[i].Title;
            var places = TileOrder.Places(titles);
            for (int i = 0; i < n; i++) { var (of, title) = s.Making[places[i]]; s.Made.Add((of, title, true)); items[i] = of; }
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
            if (n > 0) Hide(s);
        }
        catch (Exception e) { Fault(e); }
    }

    // ---- nothing half drawn ------------------------------------------------------------------------------------------

    // The graphs of a page together: out of sight until each is drawn. The list above them and its ticks stand meanwhile.
    private static void Hide(Grid s)
    {
        if (Fade.Holding(s.G)) return;
        double at = Now;
        Fade.Cancel(s.G);
        s.G.style.opacity = StyleKeyword.Null;
        Fade.Hold(s.G, () => Now - at > 0.05 && !s.Due && s.W > 0f && !Drawing(s.G), PageCap, 0.18f);
    }

    // Is a graph in this part of the page still to be drawn by Outlier?
    private static bool Drawing(VisualElement part) => Projection.Drawing(part) || ZoneMaps.Drawing(part);

    // A page is being made out of sight: its graphs needn't be spread over the frames so that nothing stutters.
    internal static bool Hidden
    {
        get
        {
            if (!_on) return false;
            foreach (var s in Grids.Values) if (s.Cards.Count > 0 && Fade.Holding(s.G)) return true;
            return false;
        }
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
        if (s.High > 0f && !(h > 100f)) h = s.High;
        return !float.IsNaN(w) && !float.IsNaN(h) && w > 100f && h > 100f;
    }

    // Every graph that is on to its place. move: from where it is seen now, also in the middle of an earlier move; one that wasn't
    // there appears, one that goes fades out while the others take its room.
    private static void Arrange(Grid s, bool move)
    {
        var on = s.Cards.FindAll(c => c.On);
        var places = TileOrder.Places(on.ConvertAll(c => c.Title));
        if (!Size(s, out float w, out float h)) { s.W = s.H = 0f; return; }     // not laid out yet: Frame asks again
        s.W = w; s.H = h;
        float ran = s.Moved < 0f ? 1f : Math.Min(1f, s.Moved / Move), far = TileLayout.Ease(ran);
        var cells = TileLayout.Cells(on.Count, w + TileLayout.Gap - 1f, h, out float total); s.Total = total;   // the last of a row ends at the page's edge
        var gs = s.G.style;
        gs.minHeight = Math.Max(total, MathF.Floor(h));
        gs.height = Math.Max(total, MathF.Floor(h));
        bool sized = false, moves = false;
        float from = 0f;
        try { from = s.Scroll.scrollOffset.y; } catch { }
        // The page ends where its graphs end. One that is seen further down than that goes up in this frame, and the graphs start their
        // move from where they were seen.
        float end = TileLayout.End(total, h), up = 0f;
        if (from > end + 0.5f) { up = end - from; from = end; try { s.Scroll.scrollOffset = new Vector2(0f, end); } catch { up = 0f; } }
        s.Range = true;
        for (int i = 0; i < on.Count; i++)
        {
            var c = on[places[i]];
            var to = cells[i];
            var was = c.At;
            var seenAt = c.Moves ? TileLayout.Between(c.From, was, far) : was;
            seenAt = TileLayout.Down(seenAt, up);
            float alpha = Alpha(c, ran);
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
            bool seen = to.Y < from + h && to.Y + to.H > from || stood && seenAt.Y < from + h && seenAt.Y + seenAt.H > from;
            c.From = seenAt;
            c.Moves = move && stood && seen && !TileLayout.Near(seenAt, to);
            // made just now: its place stays empty until it is drawn, then it comes in by itself
            bool alone = c.Fresh;
            c.Fresh = false;
            c.Fades = move && seen && alpha < 1f && !alone && !Fade.Holding(c.Wrap);
            c.Leaves = false;
            c.Alpha = alpha;
            Put(c, c.Moves ? 0f : 1f);
            if (alone) { st.opacity = StyleKeyword.Null; var wrap = c.Wrap; double at = Now; Fade.Hold(wrap, () => Now - at > 0.08 && !Drawing(wrap), GraphCap, 0.18f); }
            else if (!Fade.Holding(c.Wrap)) st.opacity = c.Fades ? alpha : StyleKeyword.Null;
            moves |= c.Moves || c.Fades;
        }
        foreach (var c in s.Cards)
        {
            if (c.On || !c.Placed && c.At.W != 0f && !c.Leaves) continue;
            bool seen = c.At.W != 0f && c.At.Y + up < from + h && c.At.Y + up + c.At.H > from;
            float alpha = Alpha(c, ran);
            if (Fade.Holding(c.Wrap)) { Fade.Cancel(c.Wrap); alpha = 0f; }        // it had not come in yet
            else if (c.Placed) Fade.Cancel(c.Wrap);
            if (move && seen && alpha > 0.05f)
            {
                c.From = c.Moves ? TileLayout.Between(c.From, c.At, far) : c.At;     // it stays where it is seen
                c.From = TileLayout.Down(c.From, up);
                c.Leaves = moves = true;
                c.Moves = c.Fades = c.Placed = false;
                c.Alpha = alpha;
                Put(c, 0f);
                c.Wrap.style.opacity = alpha;
            }
            else Park(c, w, h);
        }
        moves |= Divide(s, cells, move);
        Empty(s, on.Count == 0);
        s.Moved = moves ? 0f : -1f;
        s.Step = -1;
        if (sized) { ZoneMaps.Fit(); Projection.Resized(); InsightPlot.Resized(); }
    }

    // FM's scroll bar counts anew when something is laid out, not when a graph that has faded out goes away: it is told the end here.
    private static void End(Grid s)
    {
        if (s.W == 0f) return;
        s.Range = false;
        var bar = s.Scroll?.verticalScroller;
        if (bar == null) return;
        float end = TileLayout.End(s.Total, s.H);
        if (Math.Abs(bar.highValue - end) < 1f) return;
        s.Scroll.UpdateScrollers(false, end > 0f);
        bar.highValue = end;
        if (s.Scroll.scrollOffset.y > end) s.Scroll.scrollOffset = new Vector2(0f, end);
    }

    // One soft line between two rows, the whole width: no graph has a line or a box of its own. True: one of them is on its way in.
    private static bool Divide(Grid s, List<TileLayout.Cell> cells, bool move)
    {
        int rows = 0;
        for (int i = 1; i < cells.Count; i++)
        {
            if (cells[i].Y == cells[i - 1].Y) continue;
            if (rows == s.Lines.Count)
            {
                var l = new VisualElement { name = "olr-dh-line", pickingMode = PickingMode.Ignore };
                var st = l.style;
                st.position = Position.Absolute; st.left = 0f; st.right = 0f; st.height = 1f;
                st.backgroundColor = KeyFindings.Hex(Olr.Rule);
                s.Lines.Add(l);
            }
            var line = s.Lines[rows];
            if (line.hierarchy.parent == null) s.G.hierarchy.Add(line);         // new, or taken out with the rest when FM emptied its grid
            line.style.top = cells[i].Y - TileLayout.Gap / 2f;
            line.style.display = DisplayStyle.Flex;
            rows++;
        }
        for (int i = rows; i < s.Lines.Count; i++) s.Lines[i].style.display = DisplayStyle.None;
        s.NewRows = move && s.Moved < 0f ? s.Rows : move ? Math.Min(s.NewRows, rows) : rows;
        s.Rows = rows;
        for (int i = 0; i < rows; i++) s.Lines[i].style.opacity = i >= s.NewRows ? 0f : 1f;
        return s.NewRows < rows;
    }

    // How much of a graph is seen, after this part of the running move's time
    private static float Alpha(Card c, float ran) =>
        c.Leaves ? TileLayout.Out(c.Alpha, ran) : !c.Placed ? 0f : c.Fades ? c.Alpha + (1f - c.Alpha) * TileLayout.Ease(ran) : 1f;

    // As it is, out of sight: nothing in it is drawn or made again
    private static void Park(Card c, float w, float h)
    {
        c.Placed = c.Moves = c.Fades = c.Leaves = false;
        var st = c.Wrap.style;
        if (c.At.W == 0f) { st.position = Position.Absolute; st.left = 0f; st.top = 0f; st.width = Math.Max(400f, w / 5f); st.height = Math.Max(300f, h / 2f); }
        st.opacity = StyleKeyword.Null;
        st.translate = new Translate(Away, -c.At.Y);            // and up: a page scrolls as far down as anything in it lies (0.20: into an empty page)
        st.scale = new UnityEngine.UIElements.Scale(Vector3.one);
    }

    private static void Put(Card c, float k)
    {
        var st = c.Wrap.style;
        if (k >= 1f) { st.translate = StyleKeyword.Null; st.scale = StyleKeyword.Null; return; }
        var at = TileLayout.Between(c.From, c.At, k);
        st.transformOrigin = new TransformOrigin(0f, 0f, 0f);
        st.translate = new Translate(at.X - c.At.X, at.Y - c.At.Y);
        st.scale = new UnityEngine.UIElements.Scale(new Vector3(at.W / c.At.W, at.H / c.At.H, 1f));
    }

    // The frame in which everything is laid out at its new size is the slow one: the move's time starts after it, and no frame counts
    // for more than TileLayout.Longest, so that a slow one makes the move longer, never a jump.
    private static void Step(Grid s, double now)
    {
        double at = Beat.Clock;
        if (s.Step < 0) { s.Step = at; return; }
        s.Moved = TileLayout.Run(s.Moved, (float)(at - s.Step));
        s.Step = at;
        float t = Math.Min(1f, s.Moved / Move), k = TileLayout.Ease(t);
        foreach (var c in s.Cards)
        {
            if (c.Moves) Put(c, t >= 1f ? 1f : k);
            if (c.Fades) c.Wrap.style.opacity = t >= 1f ? StyleKeyword.Null : c.Alpha + (1f - c.Alpha) * k;
            if (c.Leaves) { float a = TileLayout.Out(c.Alpha, t); if (a <= 0f) Park(c, s.W, s.H); else c.Wrap.style.opacity = a; }
            if (t >= 1f) c.Moves = c.Fades = false;
        }
        for (int i = s.NewRows; i < s.Rows; i++) s.Lines[i].style.opacity = k;
        if (t >= 1f) s.Moved = -1f;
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
                foreach (var l in s.Lines) l.RemoveFromHierarchy();
                if (s.Held != null) s.G.SetList(s.Held);
                s.G.BuildGrid(true);
            }
            catch (Exception e) { Out.Line("tilerows: " + Settings.FirstLine(e.Message)); }
        }
        Grids.Clear();
    }
}
