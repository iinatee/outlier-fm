using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Il2CppInterop.Runtime;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// Data Hub Team / Player Analytics: Outlier's visuals picker, in place of FM's "Choose Visuals" pop-up.
//
// 0.7.64 overhaul (Nathan 14 Dec 23:56 "Choose visuals is bugged. Implement an overhauled way of selecting the
// desired visuals using the empty space provided"; mock-up approved 00:19 "Visuals look good. Order them by phase
// of play rather than the game's own", 00:20 "General first"; design: Fm Skin/workflow/designs/visuals-picker-0.7.64.md).
// The empty band between the Data Hub tabs and the first row of tiles holds every visual, always open: one boxed
// section per FM category in the order General, Goal Keeping, Defensive, Possession, Creating, Scoring, each with
// "on / available" in its header; every visual is a chip (on: filled, with a check; off: dark, with a ring), in
// phase-of-play order within its section (open play from the back to the front, set pieces last); one click turns a
// visual on or off. The sections stretch over the band's full width. Player Analytics keeps FM's position filter on
// the left and the band fills the row to its right ("Aerial - Defenders" shows as "Aerial · DEF").
//
// The switches are FM's own: FM's pop-up content (DataHubAnalyticsPopupWidget) is instantiated out of sight and bound
// with the parameters FM's button passes it (IsTeamVisuals, pinTargetHandlerPlayer, pinTargetHandlerTeam), so a chip
// flips FM's own switch and FM adds or removes the tile. FM's button is hidden only while Outlier's picker shows.
//
// Root causes fixed in 0.7.64:
// - Names: from B59 FM's names in Outlier's copy stayed empty (B60 dump picker-stash-team: 28 switches, every SIText
//   text ""). FM sets them through its asynchronous text styling (SIText.AddStylingRequest), which never finished in
//   the copy. The name FM handed the text before styling (SIText.m_preStyledText) is read when the shown text is
//   empty, and the copy now sits on screen inside a clipped holder (it was at x -30000).
// - Giving up: FM rebuilding its list (categories gone for a moment) failed the picker for good after 5 s. It now
//   waits 8 s, copies FM's picker once more, and only then gives FM's button back.
// - Data Hub scroll glitch (Nathan 23:56, shot 2356-1): the copy (1200 x 2400 units, not clipped) sat inside the
//   page's scroll view, so the page could scroll far past the tiles (grid cut at the top, empty below). It is now
//   inside a 0 x 0 holder with overflow hidden, which adds nothing to any scroll range ("scroll:" log line).
// If the band can't hold the visuals (a narrow screen), the 0.7.30 row of category chips with a drop-down is used.
internal static class Picker
{
    private const string Guid = "0f635d6d2047db842988c048b2ac0cff";   // DataHubAnalyticsPopupWidget
    private static VisualTreeAsset _vta;
    private static bool _loadFailed;
    private static readonly List<object> Keep = new();
    private static int _notes, _layoutNotes, _scrollNotes, _toggleNotes;
    private static void Note(string s) { if (_notes++ < 30) Out.Line("picker: " + s); }   // log budget (B61 52 KB of 50; 0.7.68: 30 for the state lines)

    private sealed class Item
    {
        public SICheckBox Cb;
        public string Name, Short;
        public int Fm;
        public (int Sp, int Topic, int Pos) Key;
    }

    private sealed class Cat
    {
        public VisualElement G;
        public string Name;
        public int Fm;
        public List<Item> Items = new();
    }

    private sealed class Chip
    {
        public string Key, Name, Norm;
        public Item It;
        public Sec S;
        public VisualElement Box, Mark, Tick;
        public Label Text;
        public bool On, Hot, HoldOn, Off;
        public int Act;            // 0.7.68: 0 a visual, 1 Select all, 2 Deselect all
        public float H, HoldUntil;
    }

    private sealed class Sec
    {
        public Cat C;
        public string Title;
        public bool Action;        // 0.7.68: the Select all / Deselect all box
        public VisualElement Box;
        public Label Name, Count;
        public readonly List<Chip> Chips = new();
    }

    private sealed class Plan
    {
        public float Font, ChipH, Height, Used;
        public bool Snug;
        public int Rows;
        public List<float[]> Cols;
        public float[] SecW;
    }

    private sealed class P
    {
        public VisualElement Grid, Host, Btn, Page, Switch, BandHost, Holder, Stash, Content;
        public IBindingRoot Root;
        public string Tab = "";
        public bool Bound, Failed, Retried, Diag, Cancelled, ScrollDone, Compact, Forced, OutsidePages;
        public int HideIndex = -1;
        public float HideAt;
        public float FirstAt, BoundAt, Next, GoneAt, EmptyAt, ScrollAt, RowEndAt, BtnMissAt, BtnTryAt, CopyAt, ReadAt, ForcedUntil;
        public int Hides, FromShown, FromRaw, Unnamed;
        public int ReReads;    // 0.7.78: reads for missing names (at most 10, then the band keeps what it has)
        public float OnSince;  // 0.7.78: since when the page has been on screen with the band not ready (from the latest copy)
        // 0.7.78 (code sweep 18 Dec): this picker's callbacks, kept with it (in the shared list they held every old
        // grid's picker, and its page, for the rest of the session)
        public readonly List<object> Keep = new();
        public List<Cat> Cats;
        public string NamesSig;
        // the band
        public VisualElement Band, Body, Meas;
        public Label M115, M105, MHead;
        public readonly List<Sec> Secs = new();
        public bool WithAll = true;             // Select all and Deselect all in the list itself
        public float Foot;                      // its lower edge, in its host's units
        public int On, Of;                      // graphs selected, and all
        public readonly Dictionary<IntPtr, Chip> ChipBy = new();
        public readonly Dictionary<string, Chip> ChipKey = new();
        public string BuiltSig, LayoutSig;
        public bool BandReady, BandShown;
        public Chip Hot;
        public List<VisualElement> Tabs;
        public float Rest = float.NaN, RowEnd = float.NegativeInfinity;
        public uint RowEndVer;   // 0.7.81 (code review): the panel's version when RowEnd was read
        public readonly Dictionary<string, float> Widths = new();
        // narrow screens: the 0.7.30 strip
        public VisualElement Strip, Chips, Panel, List;
        public Label Title;
        public int Open = -1;
        public string Sig, ListSig;
        public Rect Placed;
        // 0.7.68
        public string PendingSig;                           // the band's place, measured twice alike before it first shows
        public bool DisagreeLogged, MatchLogged, PageSeen;
        public float ReadWait;                              // FM's list read at most every 0.1 s while it fills
        // 0.7.81: answers kept while nothing on screen has changed (the panel's version; 0 = not kept): whether the page is
        // the one shown (asked every frame), whether FM's switches in the copy are all there, and the version at which the
        // placed band was last measured where it is
        public uint PageVer, LiveVer, PlaceVer;
        public bool PageVal, LiveVal;
        public List<Cat> LiveCats;
    }

    private static readonly Dictionary<IntPtr, P> ByGrid = new();

    // From Sections every 0.3 s for each analytics grid on screen.
    public static void Run(VisualElement grid, string tab, float now)
    {
        if (_loadFailed || grid == null) return;
        if (!ByGrid.TryGetValue(grid.Pointer, out var p))
        {
            Sweep();
            p = new P { Grid = grid, Tab = tab, FirstAt = now };
            ByGrid[grid.Pointer] = p;
        }
        if (p.Failed || now < p.Next) return;
        Consts();
        p.Next = now + (p.BandReady ? 0.3f : 0.04f);
        try { Step(p, tab, now); }
        catch (Exception e) { Fail(p, $"{tab}: {e.GetType().Name}: {e.Message}"); }
    }

    // Every frame, cheap: the band sits beside FM's tab switch (not in the page), so it shows only while its own
    // tab page is the one shown, and hides while Outlier's opened-tile view is up (that view is pinned over the
    // switch, and the band reaches above the switch, into the space under the tabs).
    // 0.7.68 (Nathan 15 Dec 20:08 "The selection visuals are also glitchy to load"): until its band shows, a picker is
    // built from here every 0.04 s (Sections looks only every 0.3 s).
    public static void Frame()
    {
        if (ByGrid.Count == 0) return;
        bool view = Expand.ViewUp;
        float now = Time.realtimeSinceStartup;
        foreach (var p in ByGrid.Values)
        {
            if (p.HideIndex >= 0 && now - p.HideAt > 0.5f) PageBound(p);
            // 0.7.78 (code sweep 18 Dec): the band's watchdog. FM's Choose Visuals button is hidden from the copy on; a
            // band that can't be placed in 20 s on screen gives it back (it stayed hidden, with no way to choose visuals).
            // The clock starts again with each copy of FM's picker and whenever the band is ready (a band rebuilt later
            // gets its own 20 s).
            if (p.Failed || p.BandReady || p.Compact || p.CopyAt <= 0 || !PageOn(p)) p.OnSince = 0f;
            else if (p.OnSince <= 0f || p.OnSince < p.CopyAt) p.OnSince = now;
            else if (now - p.OnSince > 20f) { Fail(p, $"{p.Tab}: the band could not be placed in 20 s on screen; FM's Choose Visuals button given back"); continue; }
            if (!p.Failed && !p.BandReady && !p.Compact && now >= p.Next && p.FirstAt > 0)
            {
                bool live = false;
                try { live = p.Grid.panel != null; } catch { }
                // 0.7.78 (code sweep 18 Dec): every 0.04 s only for the page on screen (or one not found yet); a hidden
                // page's picker was stepped that often for as long as it stayed hidden
                if (live && (p.Page == null || PageOn(p)))
                {
                    p.Next = now + 0.04f;
                    try { Step(p, p.Tab, now); }
                    catch (Exception e) { Fail(p, $"{p.Tab}: {e.GetType().Name}: {e.Message}"); }
                }
            }
            if (!p.BandReady || p.Band == null) continue;
            bool want = !view && (now < p.ForcedUntil ? p.Forced : PageOn(p));
            if (want != p.BandShown) Show(p, want, true);
        }
    }

    // 0.7.65, to confirm the cause of B64's empty player copy: half a second after FM hides a tab page with a picker,
    // whether FM's switch still binds that page (BindableSwitchElement.IsBound). Twice a session.
    private static int _boundNotes;
    private static void PageBound(P p)
    {
        int i = p.HideIndex;
        p.HideIndex = -1;
        if (_boundNotes >= 2) return;
        try
        {
            var bs = p.Switch?.TryCast<BindableSwitchElement>();
            if (bs == null) return;
            _boundNotes++;
            Note($"{p.Tab}: FM's tab switch {(bs.IsBound(i) ? "still binds" : "has unbound")} the {p.Tab} page 0.5 s after hiding it (page {i}); Outlier's copy is {(p.OutsidePages ? "outside the pages" : "inside it")}");
        }
        catch { }
    }

    // From FM's tab switch as it shows or hides a page (Fade's hook on BindableSwitchElement.ElementVisibilityChanged):
    // the band follows its page in the same frame, and fades in with it.
    public static void OnSwitch(VisualElement sw, int index, bool visible)
    {
        if (ByGrid.Count == 0 || sw == null) return;
        foreach (var p in ByGrid.Values)
        {
            if (p.Switch == null || p.Page == null || p.Switch.Pointer != sw.Pointer) continue;
            int at;
            try { at = HubRule.Tab(p.Page.name, sw.hierarchy.IndexOf(p.Page)); } catch { continue; }
            if (at != index) continue;
            if (!visible && p.Bound && _boundNotes < 2) { p.HideIndex = index; p.HideAt = Time.realtimeSinceStartup; }
            if (!p.BandReady || p.Band == null) continue;
            p.Forced = visible;
            p.ForcedUntil = Time.realtimeSinceStartup + 0.2f;   // until FM's own display change has been applied
            bool want = visible && !Expand.ViewUp;
            if (want != p.BandShown) Show(p, want, true);
        }
    }

    private static void Show(P p, bool on, bool fade)
    {
        p.BandShown = on;
        try
        {
            p.Band.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            if (on)
            {
                var par = p.Band.hierarchy.parent;
                if (par != null && par.hierarchy.IndexOf(p.Band) != par.hierarchy.childCount - 1) p.Band.BringToFront();
                if (fade) Fade.Reveal(p.Band, 0.14f);
            }
            else { Fade.Cancel(p.Band); p.Band.style.opacity = new StyleFloat(StyleKeyword.Null); }
        }
        catch { }
    }

    // The band's tab page is the one FM shows: its own display (FM's inline value first, as that changes at once).
    // 0.7.81 (asked every frame for every band): the answer is kept while nothing on screen has changed; every display
    // change, inline or resolved, and every attach or detach changes the panel's version.
    private static bool PageOn(P p)
    {
        uint v = p.Page == null ? 0u : Ui.Ver(p.Page);
        if (v != 0 && v == p.PageVer) return p.PageVal;
        bool on = PageOnNow(p);
        p.PageVer = v;
        p.PageVal = on;
        return on;
    }

    private static bool PageOnNow(P p)
    {
        try
        {
            if (p.Page == null || p.Page.panel == null) return false;
            var d = p.Page.style.display;
            if (d.keyword == StyleKeyword.Undefined) { if (d.value == DisplayStyle.None) return false; }
            else if (p.Page.resolvedStyle.display == DisplayStyle.None) return false;
            return p.Switch == null || p.Switch.resolvedStyle.display != DisplayStyle.None;
        }
        catch { return false; }
    }

    // Grids FM has thrown away: their band and copy go with them. FM's button stays hidden: a grid FM rebuilds in the
    // same block gets its band back from the next step, and FM's button is given back only if that one gives up.
    private static void Sweep()
    {
        List<IntPtr> dead = null;
        foreach (var kv in ByGrid) { bool gone; try { gone = kv.Value.Grid.panel == null; } catch { gone = true; } if (gone) (dead ??= new()).Add(kv.Key); }
        if (dead == null) return;
        foreach (var k in dead) { RemoveAll(ByGrid[k], false); ByGrid.Remove(k); }
    }

    private static void Step(P p, string tab, float now)
    {
        if (p.Btn == null || p.Btn.panel == null)
        {
            // Needed to bind FM's picker; once bound, a button FM has rebuilt is only looked for again (to hide it).
            bool found = (!p.Bound || now >= p.BtnTryAt) && FindButton(p);
            if (found) p.BtnMissAt = 0;
            else if (!p.Bound)
            {
                // FM builds the block's header a moment after the grid
                if (p.BtnMissAt <= 0) p.BtnMissAt = now;
                if (now - p.BtnMissAt > 6f) Fail(p, $"{tab}: FM's Choose Visuals button not found in 6 s; picker not built", false);
                return;
            }
            else p.BtnTryAt = now + 3f;
        }
        if (p.Stash == null || p.Stash.panel == null)
        {
            if (_vta == null && !Load()) return;
            // 0.7.65: beside FM's tab switch, outside the tab pages (FM unbinds a page it hides; see Copy)
            if (p.BandHost == null || p.BandHost.panel == null) FindPage(p);
            Copy(p);
            p.CopyAt = now;
            Note($"{tab}: FM's picker copied into #{p.Holder.hierarchy.parent?.name} {(now - p.FirstAt) * 1000f:0} ms after the grid was found ({(p.OutsidePages ? "beside FM's tab switch, outside the tab pages" : "in the block: FM's tab switch not found")}; inside a clipped 0 x 0 holder)");
            p.ScrollAt = now + 3f;
            p.ScrollDone = false;
            // 0.7.68: FM's button goes now, not when the band is ready (it showed for ~5 s, then the band popped in);
            // it comes back if the picker gives up
            HideButton(p, tab);
            return;
        }
        if (!p.Bound) { Bind(p, tab, now); return; }
        if (!p.ScrollDone && now >= p.ScrollAt) { p.ScrollDone = true; LogScroll(p); }
        // FM's list is read again when its elements change; while some names were still missing (shown without
        // them after 12 s), every 3 s too, taking a new read only when it has more names.
        bool live = Live(p);
        if (!live && now < p.ReadWait) return;   // 0.7.68: the copy is walked at most every 0.1 s (steps run every 0.04 s)
        if (!live) p.ReReads = 0;
        if (!live || p.Unnamed > 0 && now >= p.ReadAt && p.ReReads++ < 10)   // 0.7.78: at most 10 reads for missing names
        {
            p.ReadAt = now + 3f;
            p.ReadWait = now + 0.1f;
            var cats = Read(p, tab, now, live);
            if (cats == null) { if (!live) return; }   // waiting for FM (or failed); the band keeps what it shows
            else
            {
                string sig = Sig(cats);
                p.Cats = cats;
                Relink(p);
                if (sig != p.NamesSig) { p.NamesSig = sig; p.LayoutSig = null; LogList(p); }
            }
        }
        if (p.Cats == null) return;
        if (!p.Compact) Band(p, tab, now);
        if (p.Compact) Strip(p, tab);
        Sync(p, now);
        HideButton(p, tab);
    }

    // const.True / const.False as FM values, for IsTeamVisuals when the block doesn't pass it.
    // 0.7.65: const.NullRef too. FM's team block hands its pop-up pinTargetHandlerPlayer = const.NullRef (through
    // its BindingRemapper), and the pop-up's IsPlayerValid switch (Binding=player) shows the team list only once
    // that null player is there: with no player value at all it shows neither list (B63: "no categories").
    private static TypedValue _true, _false, _nullRef;
    private static bool _askedConsts;
    private static void Consts()
    {
        if (_askedConsts) return;
        _askedConsts = true;
        Fm.Once("const.True", v => _true = v);
        Fm.Once("const.False", v => _false = v);
        Fm.Once("const.NullRef", v => _nullRef = v);
    }

    // The player handler when none is found above FM's button: FM's own const.NullRef once it has answered (up to
    // 1.5 s after the copy), else FM's NullReference object in a reference value. Null while still waiting for FM's.
    private static TypedValue NullPlayer(P p, float now, out string from)
    {
        from = "const.NullRef";
        if (_nullRef != null) return _nullRef;
        if (now - p.CopyAt < 1.5f) { from = null; return null; }
        from = "FM's NullReference";
        try { return Fm.AsTyped(NullReference.GetInstance()); } catch { from = "none"; return null; }
    }

    // A boolean value as FM prints it (Describe's type prefix left out); "?" when it isn't readable.
    private static string SafeBool(TypedValue v)
    {
        try { var s = v.AsString(); return string.IsNullOrEmpty(s) ? "?" : s; } catch { return "?"; }
    }

    private static string IsNullRef(TypedValue v)
    {
        if (v == null) return "unset";
        try { return VisualBindings.IsNullReference(v) ? "FM reads it as a null reference" : "FM does NOT read it as a null reference"; }
        catch (Exception e) { return "null check failed: " + e.GetType().Name; }
    }

    // Which list FM's pop-up copy shows: its IsPlayerValid switch holds the team list (0) and the player list (1).
    private static string ListShown(P p)
    {
        try
        {
            foreach (var e in Walk(p.Content, 0, 8))
            {
                if (e.name != "BindableSwitchElement-IsPlayerValid") continue;
                var sw = e.TryCast<BindableSwitchElement>();
                if (sw == null) return "list switch is not FM's switch";
                bool t = sw.IsVisible(0), pl = sw.IsVisible(1);
                return "FM's list switch shows " + (t && pl ? "both lists" : t ? "the team list" : pl ? "the player list" : "neither list");
            }
            return "FM's list switch not found";
        }
        catch (Exception e) { return "list switch unreadable: " + e.GetType().Name; }
    }

    // ---- FM's button and FM's picker, copied out of sight ------------------------------------------------

    private static bool FindButton(P p)
    {
        int up = 0;
        for (var a = p.Grid.hierarchy.parent; a != null && up < 8; a = a.hierarchy.parent, up++)
        {
            for (int i = 0; i < a.hierarchy.childCount; i++)
            {
                var c = a.hierarchy[i];
                if (c == null || IsAncestor(c, p.Grid) || (c.name ?? "").StartsWith("olr-")) continue;
                foreach (var e in Walk(c, 0, 10))
                    if (e.TryCast<SIFloatingPopupWidget>() != null) { p.Host = a; p.Btn = e; return true; }
            }
        }
        return false;
    }

    private static bool Load()
    {
        System.Reflection.MethodInfo load = null;
        foreach (var m in typeof(SI.Core.VisualTreeAssetExtensions).GetMethods())
        {
            if (m.Name != "LoadVisualTreeAsset") continue;
            var ps = m.GetParameters();
            if (ps.Length == 2 && ps[0].ParameterType == typeof(string)) { load = m; break; }
        }
        if (load == null) { _loadFailed = true; Note("no LoadVisualTreeAsset(string, out handle)"); return false; }
        var args = new object[] { Guid, null };
        _vta = load.Invoke(null, args) as VisualTreeAsset;
        Keep.Add(args[1]);
        if (_vta == null) { _loadFailed = true; Note("FM's visuals picker template did not load"); return false; }
        Note("FM's visuals picker template loaded");
        return true;
    }

    // FM's picker content, alive and bound (so its switches are FM's own) but never seen: a 1200 x 2400 stash inside a
    // 0 x 0 holder with overflow hidden. The holder clips it (nothing drawn, nothing picked) and, clipping, adds
    // nothing to the bounding box FM's scroll views measure their range from.
    // (0.7.30: a 0-high stash gave FM's lists no room, so no switches; the stash keeps its own size.)
    // 0.7.65: the holder sits beside FM's Data Hub tab switch (#DataHubTabsContent), not in the block inside a page.
    // That switch is a BindableSwitchElement, which binds and unbinds its pages one by one (Bind/Unbind by index,
    // m_boundMask), and the copy inside a page looks to have gone unbound with it: B64 18:48:19 the player copy was
    // bound a second before Nathan switched to Team Analytics, and 4 s later its 31 names were empty with nothing ever
    // handed to them ("0 styling requested, styling key none"), where B63's player copy, left on its page, read all 31.
    // Outside the pages, with its key under the screen's scope (Bind), no page change can reach it. The "FM's tab
    // switch ... page" line says whether FM really unbinds a hidden page. Falls back to the block when the switch
    // isn't found.
    private static void Copy(P p)
    {
        try { p.Holder?.RemoveFromHierarchy(); } catch { }
        var holder = new VisualElement { name = "olr-visuals-hold" };
        var hs = holder.style;
        hs.position = Position.Absolute;
        hs.left = 0; hs.top = 0; hs.width = 0; hs.height = 0;
        hs.overflow = Overflow.Hidden;
        holder.pickingMode = PickingMode.Ignore;
        p.OutsidePages = p.BandHost != null && p.BandHost.panel != null;
        (p.OutsidePages ? p.BandHost : p.Host).hierarchy.Add(holder);
        var stash = new VisualElement { name = "olr-visuals-fm" };
        var ss = stash.style;
        ss.position = Position.Absolute;
        ss.left = 0; ss.top = 0; ss.width = 1200; ss.height = 2400;
        stash.pickingMode = PickingMode.Ignore;
        holder.Add(stash);
        var tree = _vta.Instantiate();
        var wrapped = BindingUtils.GetOrWrapInBindingRoot(tree);
        p.Content = wrapped.Item1 ?? tree;
        p.Root = wrapped.Item2;
        stash.Add(p.Content);
        p.Holder = holder;
        p.Stash = stash;
        p.Bound = false;
        p.Diag = false;
        p.Cancelled = false;
        p.GoneAt = p.EmptyAt = 0;
        p.LiveVer = 0;   // 0.7.81: the old copy's answer goes
    }

    // The values FM's own blocks hand their pop-up (gameworld: TeamAnalyticsBlock_20x8's BindingRemapper and
    // PlayerAnalyticsBlock_20x8's ComponentElement map): pinTargetHandlerTeam = team, pinTargetHandlerPlayer =
    // const.NullRef, IsTeamVisuals = const.True (team) or const.False (player).
    // 0.7.65: the pop-up's rows (DataHubCheckBoxDropdownRow) and items (DataHubPlayerCheckBoxGroupItemTemplate) are
    // BindingRoots that REQUIRE both handlers, and 0.7.64 gave the team copy no player handler, so FM made no rows
    // ("no categories" in B63 and again in B64). All three are now set on the copy's own key: FM's own values as found
    // above FM's button (remappers included), else FM's constants. The key hangs under the Data Hub screen's scope
    // (the tab switch's parent), so FM unbinding a hidden tab page can't take it away.
    private static void Bind(P p, string tab, float now)
    {
        if (p.Content.panel == null) return;
        bool teamTab = tab == "team";
        var team = Fm.Context(p.Btn, "pinTargetHandlerTeam", out var wt, true);
        if (team == null) { team = Fm.Context(p.Btn, "team", out wt, true); if (team != null) wt += " as 'team'"; }
        var player = Fm.Context(p.Btn, "pinTargetHandlerPlayer", out var wp, true);
        if (player == null)
        {
            player = NullPlayer(p, now, out wp);
            if (wp == null) return;   // FM's const.NullRef is on its way
        }
        var isTeam = Fm.Context(p.Btn, "IsTeamVisuals", out _, true) ?? (teamTab ? _true : _false);
        if (isTeam == null && now - p.CopyAt < 1.5f) return;   // FM's const.True / const.False are on their way
        if (team == null || player == null)
        {
            // FM binds the block a frame or two later
            if (now - p.CopyAt > 8f) Fail(p, $"{tab}: no {(team == null ? "team" : "player")} handler near FM's button in 8 s; FM's button kept");
            return;
        }
        // The view the copy's key hangs under: the Data Hub screen's (outside the tab pages, with the copy), else the
        // block's (0.7.64), the button's or the grid's.
        Bindings.Key view = default;
        string vfrom = null;
        var views = p.OutsidePages
            ? new[] { (p.BandHost, "Data Hub screen, outside the tab pages"), (p.Host, "block"), (p.Btn, "button"), (p.Grid, "grid") }
            : new[] { (p.Host, "block"), (p.Btn, "button"), (p.Grid, "grid") };
        foreach (var (el, nm) in views)
        {
            if (el == null) continue;
            try { var v = BindingUtils.GetViewKey(el); if (v.IsValid()) { view = v; vfrom = nm; break; } } catch { }
        }
        Bindings.Key key;
        if (view.IsValid()) key = Fm.Child(view, "olrvisuals");
        else { var span = Fm.Span("olrvisuals" + tab); key = Fm.B.Create(ref span); }
        void Set(string n, TypedValue v) { if (v == null) return; var sp = Fm.Span(n); Fm.B.Set(ref key, ref sp, v); }
        Set("IsTeamVisuals", isTeam);
        Set("pinTargetHandlerTeam", team);
        Set("pinTargetHandlerPlayer", player);
        p.Root?.Bind(ref key);
        p.Bound = true;
        p.BoundAt = now;
        Note($"{tab}: bound FM's picker (view of the {vfrom ?? "none: own key"}; team handler from {wt}, " +
             $"player handler from {wp} ({IsNullRef(player)}), IsTeamVisuals {(isTeam == null ? "unset" : SafeBool(isTeam))})");
    }

    // FM rebuilt or lost its list: copy FM's picker once more, then give up.
    private static void Retry(P p, string tab, float now, string why)
    {
        string shows = p.Content != null ? ListShown(p) : "no copy";   // 0.7.65: which of FM's two lists the copy shows
        if (p.Retried) { Fail(p, $"{tab}: {why} again after a second copy ({shows}); FM's button kept"); return; }
        p.Retried = true;
        Note($"{tab}: {why} ({shows}); copying FM's picker again");
        try { p.Holder?.RemoveFromHierarchy(); } catch { }
        p.Holder = p.Stash = p.Content = null;
        p.Root = null;
        p.Bound = false;
    }

    // ---- reading FM's list ------------------------------------------------------------------------------

    // The list read last time is still FM's: every category and switch attached and shown.
    // 0.7.81: kept like PageOn while nothing on screen has changed and the list read is the same one
    private static bool Live(P p)
    {
        if (p.Cats == null) return false;
        uint v = p.Content == null ? 0u : Ui.Ver(p.Content);
        if (v != 0 && v == p.LiveVer && ReferenceEquals(p.LiveCats, p.Cats)) return p.LiveVal;
        bool live = LiveNow(p);
        p.LiveVer = v;
        p.LiveCats = p.Cats;
        p.LiveVal = live;
        return live;
    }

    private static bool LiveNow(P p)
    {
        try
        {
            foreach (var c in p.Cats)
            {
                if (c.G.panel == null || c.G.resolvedStyle.display == DisplayStyle.None) return false;
                foreach (var it in c.Items) if (it.Cb.panel == null) return false;
            }
            return true;
        }
        catch { return false; }
    }

    // strict: the list shown is still FM's and some of its names were missing; a read is taken only when it is
    // complete in itself and names more (nothing waits, retries or gives up from here).
    private static List<Cat> Read(P p, string tab, float now, bool strict = false)
    {
        var groups = new List<VisualElement>();
        foreach (var e in Walk(p.Content, 0, 24))
            if (e.TryCast<SICheckBoxGroup>() != null && e.resolvedStyle.display != DisplayStyle.None) groups.Add(e);
        if (strict) return ReadStrict(p, groups);
        if (groups.Count == 0)
        {
            if (p.GoneAt <= 0) p.GoneAt = now;
            if (now - Mathf.Max(p.GoneAt, p.BoundAt) > 8f) Retry(p, tab, now, "FM's list has no categories for 8 s");
            return null;
        }
        p.GoneAt = 0;
        var cats = new List<Cat>();
        int unnamed = 0, total = 0;
        p.FromShown = p.FromRaw = 0;
        for (int gi = 0; gi < groups.Count; gi++)
        {
            var g = groups[gi];
            var c = new Cat { G = g, Fm = gi, Name = GroupName(p, g) };
            if (c.Name == null) unnamed++;
            int ii = 0;
            foreach (var cb in Switches(g))
            {
                total++;
                var name = RowName(p, cb, g);
                if (name == null) { unnamed++; continue; }
                c.Items.Add(new Item { Cb = cb, Name = name, Fm = ii++ });
            }
            cats.Add(c);
        }
        if (total == 0)
        {
            // FM builds the switches a moment after the categories
            if (p.EmptyAt <= 0) p.EmptyAt = now;
            if (now - Mathf.Max(p.EmptyAt, p.BoundAt) > 8f) Retry(p, tab, now, "FM's categories have no switches for 8 s");
            return null;
        }
        p.EmptyAt = 0;
        if (unnamed > 0)
        {
            if (!p.Diag && now - p.BoundAt > 4f)
            {
                p.Diag = true;
                // 0.7.65: texts FM never bound (nothing handed to them, no styling key) won't fill by waiting (B64
                // waited 30 s for nothing): copy FM's picker again now
                if (Diagnose(p, tab, unnamed, total + groups.Count)) { Retry(p, tab, now, "FM never bound the copy's names"); return null; }
            }
            // Wait for FM's names; after 12 s show what has a name (never a made-up name), after 30 s with none give up.
            if (now - p.BoundAt < 12f) return null;
            if (cats.All(c => c.Name == null || c.Items.Count == 0))
            {
                if (now - p.BoundAt > 30f) Fail(p, $"{tab}: FM's names did not come in 30 s ({unnamed} of {total + groups.Count} empty); FM's button kept");
                return null;
            }
            cats.RemoveAll(c => c.Name == null || c.Items.Count == 0);
        }
        p.Unnamed = unnamed;
        Order(cats);
        CancelPending(p, tab);
        return cats;
    }

    private static List<Cat> ReadStrict(P p, List<VisualElement> groups)
    {
        if (groups.Count == 0) return null;
        var cats = new List<Cat>();
        int unnamed = 0, total = 0, shown = p.FromShown, raw = p.FromRaw;
        p.FromShown = p.FromRaw = 0;
        for (int gi = 0; gi < groups.Count; gi++)
        {
            var g = groups[gi];
            var c = new Cat { G = g, Fm = gi, Name = GroupName(p, g) };
            if (c.Name == null) unnamed++;
            int ii = 0;
            foreach (var cb in Switches(g))
            {
                total++;
                var name = RowName(p, cb, g);
                if (name == null) { unnamed++; continue; }
                c.Items.Add(new Item { Cb = cb, Name = name, Fm = ii++ });
            }
            cats.Add(c);
        }
        if (total == 0 || unnamed >= p.Unnamed) { p.FromShown = shown; p.FromRaw = raw; return null; }
        cats.RemoveAll(c => c.Name == null || c.Items.Count == 0);
        if (cats.Count == 0) { p.FromShown = shown; p.FromRaw = raw; return null; }
        Note($"{p.Tab}: more of FM's names came in ({p.Unnamed} missing before, {unnamed} now)");
        p.Unnamed = unnamed;
        Order(cats);
        return cats;
    }

    // FM's switches in one category (its own header toggle is not an SICheckBox).
    private static List<SICheckBox> Switches(VisualElement g)
    {
        var list = new List<SICheckBox>();
        foreach (var e in Walk(g, 0, 14)) { var cb = e.TryCast<SICheckBox>(); if (cb != null) list.Add(cb); }
        return list;
    }

    // The category's name: the text in its header row (.sicheckboxparentcontainer), never a visual's name below it.
    private static string GroupName(P p, VisualElement g)
    {
        VisualElement head = null;
        for (int i = 0; i < g.hierarchy.childCount && head == null; i++)
        {
            var c = g.hierarchy[i];
            if (c != null && c.ClassListContains("sicheckboxparentcontainer")) head = c;
        }
        foreach (var e in Walk(head ?? g, 0, head != null ? 4 : 2))
        {
            var t = e.TryCast<TextElement>();
            if (t == null || e.TryCast<SICheckBox>() != null) continue;
            var s = TextOf(p, t);
            if (s != null && s.Length > 1) return s;
        }
        return null;
    }

    // The switch's name: first text in its own row (the checkbox's parent, then at most two levels up), never
    // climbing to the category and never reading inside another switch. (A1214-D01: FM's SICheckBox has no label;
    // its name is the SIText beside it: BindingExpect .row-direction-normal > [SICheckBox, SIText].)
    private static string RowName(P p, SICheckBox cb, VisualElement g)
    {
        var a = cb.hierarchy.parent;
        for (int up = 0; a != null && up < 3 && a.Pointer != g.Pointer; up++, a = a.hierarchy.parent)
        {
            int boxes = 0;
            foreach (var x in Walk(a, 0, 6)) if (x.TryCast<SICheckBox>() != null) boxes++;
            if (boxes > 1) break;
            foreach (var x in Walk(a, 0, 6))
            {
                var te = x.TryCast<TextElement>();
                if (te == null || x.TryCast<SICheckBox>() != null) continue;
                var s = TextOf(p, te);
                if (s != null) return s;
            }
        }
        return null;
    }

    private static readonly Regex Tags = new("<[^>]*>", RegexOptions.Compiled);

    // A text's words: what it shows, else what FM handed it before its styling (B59-B61: styling never finished).
    private static string TextOf(P p, TextElement te)
    {
        string s = null;
        try { s = te.text; } catch { }
        if (!string.IsNullOrWhiteSpace(s))
        {
            s = Fm.Text(Tags.Replace(s, "")).Trim();
            if (s.Length > 0) { p.FromShown++; return s; }
        }
        var st = te.TryCast<SIText>();
        if (st == null) return null;
        try { s = st.m_preStyledText; } catch { s = null; }
        if (string.IsNullOrWhiteSpace(s)) return null;
        s = Fm.Text(Tags.Replace(s, "")).Trim();
        if (s.Length == 0) return null;
        p.FromRaw++;
        return s;
    }

    // true: the copy's texts were never bound by FM (none shown, none handed text, none asked for styling, no
    // styling key), as when FM unbinds the copy with a hidden tab page
    private static bool Diagnose(P p, string tab, int unnamed, int all)
    {
        int n = 0, shown = 0, raw = 0, req = 0, fin = 0;
        string sample = null;
        bool keyOk = false;
        foreach (var e in Walk(p.Content, 0, 30))
        {
            var st = e.TryCast<SIText>();
            if (st == null) continue;
            n++;
            try { if (!string.IsNullOrEmpty(st.text)) shown++; } catch { }
            try { var r = st.m_preStyledText; if (!string.IsNullOrEmpty(r)) { raw++; sample ??= r; } } catch { }
            try { if (st.m_requestedStyling) req++; } catch { }
            try { if (st.m_finalTextSet) fin++; } catch { }
            try { if (st.StylingKey.IsValid()) keyOk = true; } catch { }
        }
        Note($"{tab}: {unnamed} of {all} names empty 4 s after binding: {n} texts in the copy, {shown} shown, {raw} with FM's unstyled text{(sample != null ? $" (e.g. '{Clip(sample, 40)}')" : "")}, {req} styling requested, {fin} styled, styling key {(keyOk ? "valid" : "none")}");
        return n > 0 && shown == 0 && raw == 0 && req == 0 && fin == 0 && !keyOk;
    }

    // Styling requests the copy still has open with FM (the copy is never shown): handed back, and counted, once.
    private static void CancelPending(P p, string tab)
    {
        if (p.Cancelled) return;
        p.Cancelled = true;
        int k = 0;
        foreach (var e in Walk(p.Content, 0, 30))
        {
            var st = e.TryCast<SIText>();
            if (st == null) continue;
            try { if (st.m_requestedStyling && !st.m_finalTextSet) { st.CancelStylingRequest(); k++; } } catch { }
        }
        Note($"{tab}: names read ({p.FromShown} shown by FM, {p.FromRaw} from FM's unstyled text{(p.Unnamed > 0 ? $", {p.Unnamed} unnamed left out" : "")}); {k} unfinished FM text stylings in the copy cancelled");
    }

    private static string Sig(List<Cat> cats) => string.Join("|", cats.Select(c => c.Name + ":" + string.Join(",", c.Items.Select(i => i.Name))));

    private static void LogList(P p)
    {
        Note($"{p.Tab}: {p.Cats.Count} categories, {p.Cats.Sum(c => c.Items.Count)} visuals: " +
             string.Join(", ", p.Cats.Select(c => $"{c.Name} {c.Items.Count(i => Val(i.Cb))}/{c.Items.Count}")));
    }

    // ---- phase-of-play order (Nathan 00:19 / 00:20) ------------------------------------------------------

    private static int SecRank(string name)
    {
        var n = (name ?? "").ToLowerInvariant();
        if (n.Contains("general")) return 0;
        if (n.Contains("goal keeping") || n.Contains("goalkeeping") || n.Contains("keeper")) return 1;
        if (n.Contains("defen")) return 2;
        if (n.Contains("possession")) return 3;
        if (n.Contains("creat")) return 4;
        if (n.Contains("scor") || n.Contains("attack") || n.Contains("finish") || n.Contains("shoot")) return 5;
        return 6;
    }

    private static void Order(List<Cat> cats)
    {
        foreach (var c in cats)
        {
            bool general = SecRank(c.Name) == 0;   // phase of play doesn't apply there: FM's order
            foreach (var it in c.Items)
            {
                var (topic, pos, abbr) = TileOrder.SplitPos(it.Name);
                it.Short = abbr != null ? topic + " · " + abbr : it.Name;
                string t = topic.ToLowerInvariant();
                if (general) it.Key = (0, 0, 0);
                else if (t.Contains("set piece")) it.Key = (1, 0, pos);   // set pieces last, in FM's order
                else it.Key = (0, TileOrder.Topic(t), pos);
            }
            c.Items = c.Items.OrderBy(i => i.Key.Sp).ThenBy(i => i.Key.Topic).ThenBy(i => i.Key.Pos).ThenBy(i => i.Fm).ToList();
        }
        cats.Sort((a, b) => { int r = SecRank(a.Name).CompareTo(SecRank(b.Name)); return r != 0 ? r : a.Fm.CompareTo(b.Fm); });
    }

    // ---- the band ----------------------------------------------------------------------------------------

    // units (UI Toolkit px; 1.524 screen px each at 3440 x 1440)
    // 0.7.68 (Nathan 15 Dec 20:08 "this selection UI is good but it needs tidying"): a checklist look. A visual that
    // is off has no box of its own (muted name, an empty square); one that is on is a filled row with a filled square
    // and a tick. Chips line up in columns (the order Nathan approved, left to right then down, as before), the room
    // left over widens every column alike, each section's count sits at its right edge, and a last box holds Select
    // all / Deselect all with the count over every visual. Chip padding as 0.7.67's, so the names keep 11.5 px.
    private const float Bd = 1f, PadX = 6f, PadTop = 0f, PadBot = 0f, HeadH = 12f, HeadGap = 4f, RowGap = 2f, ColGap = 5f, SecGap = 6f;
    private const float ChipPadL = 5f, MarkW = 9f, MarkGap = 5f, ChipPadR = 5f, HeadFont = 9.5f;
    // Snug: beside the main page list the band is 196 narrower. The chips have no box, so their own padding and the gap between them
    // give way before the names get smaller (team: 2,041 for 2,002) or the band becomes the compact strip (player: 1,604 for 1,561).
    private const float SnugL = 3f, SnugR = 2f, SnugGap = 3f, SnugSec = 4f;
    private static readonly (float Font, int Rows, float MinH, bool Snug)[] Tries =
    {
        (11.5f, 2, 18f, false), (11.5f, 3, 15.5f, false), (11.5f, 3, 15.5f, true), (10.5f, 3, 14f, false), (10.5f, 3, 14f, true), (11.5f, 4, 15f, false), (10.5f, 4, 14f, false), (10.5f, 4, 14f, true),
        (10.5f, 3, 12.5f, true),    // 0.18: rather a little close than the strip of buttons (Player Analytics, 0.17: 60 high)
    };
    private const string AllTitle = "ALL VISUALS", SelectAll = "Select all", DeselectAll = "Deselect all";

    private static readonly Color SecLine = KeyFindings.Hex(0x2B3644);
    private static readonly Color OnBg = new(0f, 0f, 0f, 0f), OnHotBg = KeyFindings.Hex(0x1A2430);
    private static readonly Color OffBg = new(0f, 0f, 0f, 0f), OffHotBg = KeyFindings.Hex(0x1A2430);
    private static readonly Color OnText = KeyFindings.Hex(0xE3E8EE), OffText = KeyFindings.Hex(0x8A95A5), OffHotText = KeyFindings.Hex(0xBAC3CF), DimText = KeyFindings.Hex(0x4F5A68);
    private static readonly Color Ring = KeyFindings.Hex(0x4A5568), HotRing = KeyFindings.Hex(0x7A8899), DimRing = KeyFindings.Hex(0x323C49);
    private static readonly Color Sky = KeyFindings.Hex(0x3CC4F5), TickCol = KeyFindings.Hex(0x0F151D);
    private static readonly Color HeadCol = KeyFindings.Hex(0x8A95A5), CountCol = KeyFindings.Hex(0xC9D1DB);

    private static void Band(P p, string tab, float now)
    {
        // 0.7.81 (0.7.80 run: ~18 KB of garbage every 0.3 s on a still page, mostly the walk to the first row of tiles in
        // Area): a placed band is measured again only once something on screen has changed since it was last measured
        // where it is (the panel's version: every layout, style and hierarchy change); until then each step below would
        // find what that one did.
        // 0.17: with the head as one block (HubHeader), Select all and Deselect all stand on its line, not in the list
        if (p.WithAll == HubHeader.Slim) { p.WithAll = !HubHeader.Slim; p.BuiltSig = p.LayoutSig = null; p.PlaceVer = 0; }
        if (p.BandReady && p.LayoutSig != null && p.PlaceVer != 0 && p.PlaceVer == Ui.Ver(p.BandHost)) return;
        if (p.Page == null || p.Page.panel == null || p.BandHost == null || p.BandHost.panel == null)
        {
            if (!FindPage(p)) { ToCompact(p, tab, "FM's Data Hub tab switch was not found above the grid"); return; }
        }
        if (p.Band == null || p.Band.panel == null || p.Band.hierarchy.parent == null || p.Band.hierarchy.parent.Pointer != p.BandHost.Pointer)
        {
            NewBand(p);
            return;   // measured from the next step, once FM's font has been applied
        }
        if (p.BandShown)
        {
            var par = p.Band.hierarchy.parent;
            if (par.hierarchy.IndexOf(p.Band) != par.hierarchy.childCount - 1) p.Band.BringToFront();
        }
        if (!Ready(p.M115, 11.5f) || !Ready(p.M105, 10.5f) || !Ready(p.MHead, HeadFont)) return;
        // laid out from where FM's elements are: only while the page is shown (a hidden page has no layout)
        if (p.BandReady ? !p.BandShown : !PageOn(p)) return;
        uint ver = Ui.Ver(p.BandHost);   // 0.7.81: read before measuring (Area changes nothing)
        var area = Area(p, tab, now, ver);
        if (float.IsNaN(area.x) || float.IsNaN(area.y) || float.IsNaN(area.width) || float.IsNaN(area.height) || area.width < 100f || area.height < 30f) return;
        string sig = $"{p.NamesSig}|{area.x:0},{area.y:0},{area.width:0},{area.height:0}";
        // 0.7.81 (code review): on Player Analytics the filter row's edge is read at most every 3 s, so the place counts as
        // final only once that edge was read at this version (else a move within those 3 s would be kept)
        if (sig == p.LayoutSig) { if (p.BandReady && (tab != "player" || p.RowEndVer == ver)) p.PlaceVer = ver; return; }
        // 0.7.68: before it first shows, the band waits until its place measures the same twice in a row (FM still
        // laying out its tabs and tiles moved it right after it appeared)
        if (!p.BandReady && sig != p.PendingSig) { p.PendingSig = sig; return; }
        var plan = MakePlan(p, area.width, area.height);
        if (plan == null)
        {
            ToCompact(p, tab, $"the band ({area.width:0} x {area.height:0} units) can't hold {p.Cats.Sum(c => c.Items.Count)} visuals in 4 rows");
            return;
        }
        if (p.BuiltSig != p.NamesSig) Populate(p);
        Apply(p, plan, area);
        p.LayoutSig = sig;
        if (_layoutNotes++ < 6)
            Note($"{tab}: band {area.width:0} x {area.height:0} units at {area.x:0},{area.y:0} in #{p.BandHost.name}: {plan.Rows} rows of {plan.ChipH:0.0}, {plan.Font} px, sections {plan.Used:0} units + {area.width - plan.Used:0} spread");
        if (!p.BandReady)
        {
            p.BandReady = true;
            p.Band.style.visibility = StyleKeyword.Null;
            Sync(p, now);   // the ticks are right in the first frame it shows
            Show(p, !Expand.ViewUp && PageOn(p), true);
            if (_layoutNotes < 8) { _layoutNotes++; Note($"{tab}: band shown {(now - p.FirstAt) * 1000f:0} ms after the grid was found ({(now - p.CopyAt) * 1000f:0} ms after the copy)"); }
        }
    }

    private static bool Ready(Label l, float size)
    {
        try { return l != null && l.panel != null && Mathf.Abs(l.resolvedStyle.fontSize - size) < 0.05f; } catch { return false; }
    }

    // FM's Data Hub tab switch above the grid, the page (the switch's child) the grid is in, and the switch's parent,
    // where the band goes. The band is not put in the page: FM lays out the page's grid itself and picks the page by
    // child index (as KeyFindings found for its own screen); it sits beside the switch, in the switch's parent.
    private static bool FindPage(P p)
    {
        var sw = Expand.DataHubSwitch;
        for (var a = p.Grid; a != null; a = a.hierarchy.parent)
        {
            var par = a.hierarchy.parent;
            if (par == null) break;
            if (sw != null ? par.Pointer == sw.Pointer : par.name == "DataHubTabsContent")
            {
                var host = par.hierarchy.parent;
                if (host == null) return false;
                p.Page = a; p.Switch = par; p.BandHost = host;
                p.PageVer = 0; p.PlaceVer = 0;   // 0.7.81: answers about the old page go
                return true;
            }
        }
        return false;
    }

    private const string BandName = "olr-visuals-band";

    private static void NewBand(P p)
    {
        try { p.Band?.RemoveFromHierarchy(); } catch { }
        // a band left by a grid FM has thrown away goes (another live grid's band stays)
        for (int i = p.BandHost.hierarchy.childCount - 1; i >= 0; i--)
        {
            var c = p.BandHost.hierarchy[i];
            if (c == null || c.name != BandName) continue;
            bool live = false;
            foreach (var q in ByGrid.Values)
            {
                if (q == p || q.Band == null || q.Band.Pointer != c.Pointer) continue;
                try { live = q.Grid.panel != null; } catch { }
                break;
            }
            if (!live) c.RemoveFromHierarchy();
        }
        var band = new VisualElement { name = BandName };
        var s = band.style;
        s.position = Position.Absolute;
        s.visibility = Visibility.Hidden;   // until laid out (still styled, so FM's font can be measured)
        band.pickingMode = PickingMode.Ignore;
        p.BandHost.hierarchy.Add(band);
        Tip.Font(p.Grid, band);
        p.Meas = new VisualElement();
        p.Meas.style.position = Position.Absolute;
        p.Meas.style.visibility = Visibility.Hidden;
        p.Meas.pickingMode = PickingMode.Ignore;
        band.Add(p.Meas);
        p.M115 = MeasLabel(p.Meas, 11.5f, 0f, false);
        p.M105 = MeasLabel(p.Meas, 10.5f, 0f, false);
        p.MHead = MeasLabel(p.Meas, HeadFont, 0.6f, true);
        p.Body = new VisualElement();
        p.Body.style.position = Position.Absolute;
        p.Body.style.left = 0; p.Body.style.top = 0; p.Body.style.right = 0; p.Body.style.bottom = 0;
        p.Body.pickingMode = PickingMode.Ignore;
        band.Add(p.Body);
        p.Band = band;
        p.BuiltSig = p.LayoutSig = null;
        p.PlaceVer = 0;
        p.BandReady = p.BandShown = false;
        p.ForcedUntil = 0;
        p.Widths.Clear();
        Action<PointerMoveEvent> move = e => { try { SetHot(p, ChipOf(p, e.target)); } catch { } };
        Action<PointerLeaveEvent> leave = e => { try { SetHot(p, null); } catch { } };
        Action<ClickEvent> click = e =>
        {
            try
            {
                var c = ChipOf(p, e.target);
                if (c == null) return;
                float t = Time.realtimeSinceStartup;
                if (c.Act > 0) Bulk(p, c.Act == 1, t);
                else Toggle(p, c, t);
                e.StopPropagation();
            }
            catch (Exception ex) { Note("click: " + ex.Message); }
        };
        var md = DelegateSupport.ConvertDelegate<EventCallback<PointerMoveEvent>>(move);
        var ld = DelegateSupport.ConvertDelegate<EventCallback<PointerLeaveEvent>>(leave);
        var cd = DelegateSupport.ConvertDelegate<EventCallback<ClickEvent>>(click);
        p.Keep.Add(move); p.Keep.Add(leave); p.Keep.Add(click); p.Keep.Add(md); p.Keep.Add(ld); p.Keep.Add(cd);
        band.RegisterCallback<PointerMoveEvent>(md);
        band.RegisterCallback<PointerLeaveEvent>(ld);
        band.RegisterCallback<ClickEvent>(cd);
    }

    private static Label MeasLabel(VisualElement parent, float size, float spacing, bool bold)
    {
        var l = KeyFindings.Lbl(parent, "", size, OnText, bold);
        l.style.whiteSpace = WhiteSpace.NoWrap;
        if (spacing > 0) l.style.letterSpacing = spacing;
        return l;
    }

    // The band's rectangle in its host's units (#content-container, the switch's parent): from just under FM's tab
    // buttons (their bottom border is the selected tab's underline) to 6 units above the first row of tiles as it
    // sits scrolled to the top; across the block (Player Analytics: from 16 units after FM's position filter).
    // Worked out in screen space, then brought into the host's space as Expand pins its view.
    private static Rect Area(P p, string tab, float now, uint ver = 0)
    {
        var host = p.BandHost;
        var cb = host.worldBound;
        if (float.IsNaN(cb.width) || cb.width < 10) return new Rect(0, 0, float.NaN, 0);
        float k = host.layout.width > 1 ? cb.width / host.layout.width : 1f;
        var sb = p.Switch.worldBound;
        if (float.IsNaN(sb.yMin) || sb.height < 10) return new Rect(0, 0, float.NaN, 0);
        // top: under the tabs, never more than 30 units above the switch's top or below it
        float top = TabsBottom(p);
        top = float.IsNaN(top) ? sb.yMin + 2f * k : top + 4f * k;
        top = Mathf.Clamp(top, sb.yMin - 30f * k, sb.yMin + 2f * k);
        // 0.9.8: and never over the page's header, whose fill ends at the host's top (0.9.5's run: the groups, without a
        // box round them now, had their titles against its edge)
        top = Mathf.Max(top, cb.yMin + 4f * k);
        float rest = RestTop(p);
        if (float.IsNaN(rest)) return new Rect(0, 0, float.NaN, 0);
        float bottom = rest - (HubHeader.Slim ? 14f : 6f) * k;     // the block ends between the list and the graphs
        var hb = p.Host.worldBound;
        if (float.IsNaN(hb.width) || hb.width < 10) return new Rect(0, 0, float.NaN, 0);
        float left = hb.xMin, right = hb.xMax;
        if (tab == "player")
        {
            if (now >= p.RowEndAt || p.LayoutSig == null) { p.RowEndAt = now + 3f; p.RowEnd = RowEnd(p); p.RowEndVer = ver; }
            if (p.RowEnd > left && p.RowEnd < right - 200f * k) left = p.RowEnd + 16f * k;
        }
        var a = host.WorldToLocal(new Vector2(left, top));
        var b = host.WorldToLocal(new Vector2(right, bottom));
        return new Rect(a.x, a.y, b.x - a.x, b.y - a.y);
    }

    private static float TabsBottom(P p)
    {
        if (HubHeader.Slim) return float.NaN;    // in the top bar: the list starts under the head's line
        bool stale = p.Tabs == null || p.Tabs.Count == 0;
        if (!stale) foreach (var t in p.Tabs) if (t.panel == null) { stale = true; break; }
        if (stale) p.Tabs = HubTabs(p.BandHost);
        float y = float.NaN;
        foreach (var t in p.Tabs)
        {
            Rect r;
            try { if (t.resolvedStyle.display == DisplayStyle.None) continue; r = t.worldBound; } catch { continue; }
            if (float.IsNaN(r.yMax) || r.height < 4f || r.width < 4f) continue;
            if (float.IsNaN(y) || r.yMax > y) y = r.yMax;
        }
        return y;
    }

    // FM's Data Hub tab buttons (TeamReportHeader #DataHub > ButtonGroup #TabButtons > SIButton .buttongroup__button),
    // the ones shown (the report header's other ButtonGroup is hidden on the Data Hub).
    // host: the tab switch's parent, #content-container (also for the colour key beside the tabs, ScaleUi)
    internal static List<VisualElement> HubTabs(VisualElement host)
    {
        var list = new List<VisualElement>();
        VisualElement header = null;
        int up = 0;
        // #ReportHeader is the band host's sibling (GridSafeArea > #ReportHeader, #content-container): looked for
        // among the children of the host's ancestors only (a query down from the page would walk every tile)
        for (var a = host; a != null && up < 4 && header == null; a = a.hierarchy.parent, up++)
            for (int i = 0; i < a.hierarchy.childCount; i++)
            {
                var c = a.hierarchy[i];
                if (c != null && c.name == "ReportHeader") { header = c; break; }
            }
        if (header == null) return list;
        var stack = new Stack<(VisualElement, int)>();
        stack.Push((header, 0));
        while (stack.Count > 0)
        {
            var (e, d) = stack.Pop();
            if (e == null || d > 30) continue;
            try { if (e.resolvedStyle.display == DisplayStyle.None) continue; } catch { continue; }
            if (e.ClassListContains("buttongroup__button")) { list.Add(e); continue; }
            for (int i = e.hierarchy.childCount - 1; i >= 0; i--) stack.Push((e.hierarchy[i], d + 1));
        }
        return list;
    }

    // Where the first row of tiles sits with the tiles scrolled to the top. Tiles come and go as visuals are
    // switched on and off, so the band keeps its bottom unless that moved by more than 2 units.
    private static float RestTop(P p)
    {
        float off = 0f;
        bool placed = TileRows.Places(p.Grid);   // 0.17: its first graph stands at the grid's top, and others may be on their way
        var sv = ScrollOf(p.Grid);
        try { if (sv != null) off = sv.scrollOffset.y * Scale(sv); } catch { }
        float top = float.NaN;
        int n = 0;
        var stack = new Stack<(VisualElement, int)>();
        stack.Push((p.Grid, 0));
        if (placed) try { top = p.Grid.worldBound.yMin; } catch { }
        while (!placed && stack.Count > 0 && n < 12)
        {
            var (e, d) = stack.Pop();
            if (e == null || d > 30 || (e.name ?? "").StartsWith("olr-")) continue;
            if (e.name == "layout-tile-base-container")
            {
                n++;
                var r = e.worldBound;
                if (!float.IsNaN(r.yMin) && r.height > 10f && (float.IsNaN(top) || r.yMin < top)) top = r.yMin;
                continue;
            }
            for (int i = e.hierarchy.childCount - 1; i >= 0; i--) stack.Push((e.hierarchy[i], d + 1));
        }
        if (float.IsNaN(top))
        {
            // no tiles on (every visual off: FM shows its "no visuals" message): the band keeps its bottom
            if (!float.IsNaN(p.Rest)) return p.Rest;
            // 0.7.78 (code sweep 18 Dec): the grid's top whatever its height (with every visual off it is nearly empty;
            // the 10-unit minimum left the band unplaced and FM's button hidden, so no visual could be turned back on)
            try { var g = p.Grid.worldBound; if (!float.IsNaN(g.yMin)) top = g.yMin; } catch { }
            if (float.IsNaN(top)) return float.NaN;
        }
        top += off;
        if (!float.IsNaN(p.Rest) && Mathf.Abs(top - p.Rest) <= 2f) return p.Rest;
        p.Rest = top;
        return top;
    }

    private static float Scale(VisualElement e)
    {
        try { var w = e.worldBound.width; var l = e.layout.width; return l > 1 && !float.IsNaN(w) ? w / l : 1f; } catch { return 1f; }
    }

    private static ScrollView ScrollOf(VisualElement e)
    {
        for (var a = e?.hierarchy.parent; a != null; a = a.hierarchy.parent)
        {
            var sv = a.TryCast<ScrollView>();
            if (sv != null) return sv;
        }
        return null;
    }

    // "scroll:" once per copy, 3 s after it is made: the page's own scroll range (0 when nothing pushes it; B61 the
    // copy let it scroll ~1700 units past the tiles) and the tiles' range inside the block.
    private static void LogScroll(P p)
    {
        if (_scrollNotes++ >= 4) return;
        string R(ScrollView sv) { try { return sv == null ? "none" : $"{Mathf.Max(0f, sv.verticalScroller.highValue):0}"; } catch { return "?"; } }
        Out.Line($"scroll: {p.Tab}: page range {R(ScrollOf(p.Host))} units (should be 0), tiles range {R(ScrollOf(p.Grid))} units");
    }

    // Text widths in FM's font as Outlier draws them (chips: regular in both states, so a chip never changes size;
    // section names: bold).
    private static float TextW(P p, string s, float font)
    {
        string key = font.ToString("0.0") + "|" + s;
        if (p.Widths.TryGetValue(key, out var w)) return w;
        var l = font == HeadFont ? p.MHead : font < 11f ? p.M105 : p.M115;
        try { w = l.MeasureTextSize(s, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x; }
        catch { w = float.NaN; }
        if (float.IsNaN(w) || w <= 0) w = PizzaLabels.TextW(s, font) * 1.1f;
        w = Mathf.Ceil(w + 1f);
        p.Widths[key] = w;
        return w;
    }

    private static float ChipW(P p, string s, float font, bool snug) => (snug ? SnugL + SnugR : ChipPadL + ChipPadR) + MarkW + MarkGap + TextW(p, s, font);

    // A section's header: its name, then its count at the right edge (room for "n/n" with the widest count).
    private static float HeadW(P p, string title, int n) => TextW(p, title.ToUpperInvariant(), HeadFont) + 12f + TextW(p, $"{n}/{n}", HeadFont);

    // The sections in band order: FM's categories, then the Select all / Deselect all box.
    private static List<(string Title, List<string> Names)> Layout(P p)
    {
        var l = new List<(string, List<string>)>();
        foreach (var c in p.Cats) l.Add((c.Name, c.Items.Select(i => i.Short).ToList()));
        if (p.WithAll) l.Add((AllTitle, new List<string> { SelectAll, DeselectAll }));
        return l;
    }

    // The biggest chips that fit: 11.5 px in 2 then 3 rows, 10.5 px in 3, then 4 rows; null when none fits.
    // Chips fill a section's rows left to right (chip i in column i % columns); each column is as wide as its widest
    // chip; the section is at least as wide as its header.
    private static Plan MakePlan(P p, float W, float H)
    {
        float fixedH = PadTop + HeadH + HeadGap + PadBot;
        var secs = Layout(p);
        int n = secs.Count;
        int total = p.Cats.Sum(c => c.Items.Count);
        foreach (var (font, rows, minH, snug) in Tries)
        {
            float gap = snug ? SnugGap : ColGap;
            float ch = (H - fixedH - (rows - 1) * RowGap) / rows;
            if (ch < minH) continue;
            ch = Mathf.Min(ch, 21f);
            var cols = new List<float[]>();
            var secW = new float[n];
            float used = 0;
            for (int k = 0; k < n; k++)
            {
                var names = secs[k].Names;
                int nc = Math.Max(1, (names.Count + rows - 1) / rows);
                var arr = new float[nc];
                for (int i = 0; i < names.Count; i++) arr[i % nc] = Mathf.Max(arr[i % nc], ChipW(p, names[i], font, snug));
                float w = 2 * Bd + 2 * PadX + arr.Sum() + (nc - 1) * gap;
                bool action = p.WithAll && k == n - 1;
                w = Mathf.Max(w, 2 * Bd + 2 * PadX + HeadW(p, secs[k].Title, action ? total : names.Count));
                cols.Add(arr);
                secW[k] = w;
                used += w;
            }
            used += (n - 1) * (snug ? SnugSec : SecGap);
            if (used > W) continue;
            return new Plan { Snug = snug, Font = font, Rows = rows, ChipH = ch, Cols = cols, SecW = secW, Used = used, Height = fixedH + rows * ch + (rows - 1) * RowGap };
        }
        return null;
    }

    // Sections and chips for the current list (positions come from Apply).
    private static void Populate(P p)
    {
        p.Body.Clear();
        p.Secs.Clear();
        p.ChipBy.Clear();
        p.ChipKey.Clear();
        p.Hot = null;
        foreach (var c in p.Cats)
        {
            var sec = NewSec(p, c.Name, false);
            sec.C = c;
            foreach (var it in c.Items)
            {
                var chip = NewChip(p, sec, it.Short, 0);
                chip.Key = c.Name + "|" + it.Name; chip.Name = it.Name; chip.It = it; chip.Norm = Sections.NormTitle(it.Name);
                chip.On = Val(it.Cb);   // Sync puts the page's state in before the band first shows
                p.ChipKey[chip.Key] = chip;
            }
        }
        if (p.WithAll)
        {
            var all = NewSec(p, AllTitle, true);
            NewChip(p, all, SelectAll, 1);
            NewChip(p, all, DeselectAll, 2);
        }
        p.BuiltSig = p.NamesSig;
    }

    private static Sec NewSec(P p, string title, bool action)
    {
        var sec = new Sec { Title = title, Action = action };
        var box = new VisualElement();
        box.pickingMode = PickingMode.Ignore;
        box.style.position = Position.Absolute;
        // 21 Dec (Nathan: less "tile-y"): a group is its name over its ticks, a thin rule at its left; no box, no fill
        box.style.borderLeftWidth = Bd; box.style.borderLeftColor = SecLine;
        p.Body.Add(box);
        sec.Box = box;
        sec.Name = Head(box, title.ToUpperInvariant(), HeadCol);
        sec.Count = Head(box, "", CountCol);
        sec.Count.style.unityTextAlign = TextAnchor.MiddleRight;
        p.Secs.Add(sec);
        return sec;
    }

    private static Chip NewChip(P p, Sec sec, string text, int act)
    {
        var chip = new Chip { S = sec, Act = act, Name = text, Key = act > 0 ? "|" + text : null };
        var b = new VisualElement();
        b.style.position = Position.Absolute;
        b.pickingMode = PickingMode.Position;
        b.AddToClassList("HasSIClickable");   // FM's hand cursor
        KeyFindings.Radius(b, 4);
        sec.Box.Add(b);
        // the square: empty when off, filled with a tick when on
        var mark = new VisualElement();
        mark.pickingMode = PickingMode.Ignore;
        mark.style.position = Position.Absolute;
        mark.style.width = MarkW; mark.style.height = MarkW;
        KeyFindings.Radius(mark, 2);
        b.Add(mark);
        var tick = new VisualElement();
        tick.pickingMode = PickingMode.Ignore;
        tick.style.position = Position.Absolute;
        // a tick: the right and bottom borders of a narrow box, turned 45 degrees, centred in the square
        tick.style.width = 3.2f; tick.style.height = 6f;
        tick.style.left = (MarkW - 3.2f) / 2f; tick.style.top = (MarkW - 6f) / 2f - 0.9f;
        tick.style.borderRightWidth = 1.5f; tick.style.borderBottomWidth = 1.5f;
        tick.style.borderRightColor = TickCol; tick.style.borderBottomColor = TickCol;
        tick.style.rotate = new StyleRotate(new Rotate(new Angle(45f, AngleUnit.Degree)));
        mark.Add(tick);
        // no clipping on the name: its width is measured, and a clip shorter than FM's line box would cut descenders
        var t = KeyFindings.Lbl(b, text, 11.5f, OnText, false);
        t.style.position = Position.Absolute;
        t.style.whiteSpace = WhiteSpace.NoWrap;
        t.style.unityTextAlign = TextAnchor.MiddleLeft;
        chip.Box = b; chip.Mark = mark; chip.Tick = tick; chip.Text = t;
        sec.Chips.Add(chip);
        p.ChipBy[b.Pointer] = chip;
        return chip;
    }

    private static Label Head(VisualElement box, string text, Color col)
    {
        var l = KeyFindings.Lbl(box, text, HeadFont, col, true);
        l.style.position = Position.Absolute;
        l.style.letterSpacing = 0.6f;
        l.style.whiteSpace = WhiteSpace.NoWrap;
        l.style.unityTextAlign = TextAnchor.MiddleLeft;
        l.style.height = HeadH;
        l.style.top = PadTop;
        return l;
    }

    private static void Apply(P p, Plan plan, Rect area)
    {
        var bs = p.Band.style;
        float y = area.y + Mathf.Max(0f, (area.height - plan.Height) / 2f);
        bs.left = area.x; bs.top = y; bs.width = area.width; bs.height = plan.Height;
        p.Foot = y + plan.Height;
        // the room left over goes to the visuals' columns alike (not the Select all box), so the sections fill the
        // band edge to edge with every column of a section the same width
        float colGap = plan.Snug ? SnugGap : ColGap, padL = plan.Snug ? SnugL : ChipPadL, padR = plan.Snug ? SnugR : ChipPadR;
        int ncols = 0;
        for (int k = 0; k < p.Secs.Count; k++) if (!p.Secs[k].Action) ncols += plan.Cols[k].Length;
        float add = ncols > 0 ? Mathf.Max(0f, area.width - plan.Used) / ncols : 0f;
        float x = 0;
        for (int k = 0; k < p.Secs.Count; k++)
        {
            var sec = p.Secs[k];
            var cw = plan.Cols[k];
            float w = plan.SecW[k] + (sec.Action ? 0f : add * cw.Length);
            if (k == p.Secs.Count - 1) w = Mathf.Max(w, area.width - x);   // rounding: the last one ends at the edge
            var st = sec.Box.style;
            st.left = x; st.top = 0; st.width = w; st.height = plan.Height;
            sec.Name.style.left = PadX;
            sec.Count.style.left = PadX;
            sec.Count.style.width = Mathf.Max(0f, w - 2 * Bd - 2 * PadX);
            // the columns over the section's inner width, each widened alike by what is left
            int nc = cw.Length;
            float inner = w - 2 * Bd - 2 * PadX - (nc - 1) * colGap;
            float extra = nc > 0 ? Mathf.Max(0f, inner - cw.Sum()) / nc : 0f;
            var lefts = new float[nc];
            for (int c = 1; c < nc; c++) lefts[c] = lefts[c - 1] + cw[c - 1] + extra + colGap;
            for (int i = 0; i < sec.Chips.Count; i++)
            {
                var chip = sec.Chips[i];
                // left to right, then the next row (Nathan's phase-of-play order reads as in 0.7.67); Select all /
                // Deselect all one under the other at the box's right edge
                int c = i % nc, r = i / nc;
                float colW = cw[c] + extra;
                if (sec.Action) colW = Mathf.Min(colW, cw[c] + 24f);
                var cs = chip.Box.style;
                cs.left = PadX + (sec.Action ? inner - colW : lefts[c]);
                cs.top = PadTop + HeadH + HeadGap + r * (plan.ChipH + RowGap);
                cs.width = colW;
                cs.height = plan.ChipH;
                chip.H = plan.ChipH;
                var ms = chip.Mark.style;
                var ts = chip.Text.style;
                ts.top = 0;
                ts.height = plan.ChipH;
                ts.fontSize = plan.Font;
                if (chip.Act > 0)
                {
                    // Select all / Deselect all are buttons, not switches: no square, the name centred
                    ms.display = DisplayStyle.None;
                    ts.left = 0;
                    ts.width = colW;
                    ts.unityTextAlign = TextAnchor.MiddleCenter;
                }
                else
                {
                    ms.left = padL;
                    ms.top = (plan.ChipH - MarkW) / 2f;
                    ts.left = padL + MarkW + MarkGap;
                    ts.width = Mathf.Max(0f, colW - padL - MarkW - MarkGap - padR);
                }
                Paint(chip);
            }
            x += w + (plan.Snug ? SnugSec : SecGap);
        }
        CountAll(p);
    }

    private static void Count(Sec sec)
    {
        if (sec.Action) return;
        int on = sec.Chips.Count(c => c.On);
        string t = $"{on}/{sec.Chips.Count}";
        if (sec.Count.text != t) sec.Count.text = t;
    }

    // Every section's count, the Select all box's count over every visual, and which of its two actions would do
    // anything (one that wouldn't is shown dimmed and does nothing).
    private static void CountAll(P p)
    {
        int on = 0, all = 0;
        Sec act = null;
        foreach (var sec in p.Secs)
        {
            if (sec.Action) { act = sec; continue; }
            Count(sec);
            all += sec.Chips.Count;
            on += sec.Chips.Count(c => c.On);
        }
        p.On = on; p.Of = all;
        if (act == null) return;
        string t = $"{on}/{all}";
        if (act.Count.text != t) act.Count.text = t;
        foreach (var c in act.Chips)
        {
            bool off = c.Act == 1 ? on == all : on == 0;
            if (off == c.Off) continue;
            c.Off = off;
            Paint(c);
        }
    }

    // A chip's look for its state. A visual: on = light name, filled square with a tick (no filled row since 21 Dec); off =
    // muted name, empty square. Select all / Deselect all: outlined buttons, dimmed when they would do nothing.
    // Hover lightens.
    private static void Paint(Chip c)
    {
        var s = c.Box.style;
        if (c.Act > 0)
        {
            bool dimmed = c.Off, warm = c.Hot && !dimmed;
            s.backgroundColor = warm ? OffHotBg : OffBg;
            KeyFindings.Border(c.Box, 1f, dimmed ? DimRing : warm ? HotRing : Ring);
            c.Text.style.color = dimmed ? DimText : warm ? OnText : OffHotText;
            return;
        }
        bool on = c.On, hot = c.Hot;
        s.backgroundColor = on ? (hot ? OnHotBg : OnBg) : (hot ? OffHotBg : OffBg);
        c.Text.style.color = on ? OnText : hot ? OffHotText : OffText;
        var m = c.Mark.style;
        if (on)
        {
            m.backgroundColor = Sky;
            KeyFindings.Border(c.Mark, 0f, Sky);
            c.Tick.style.visibility = Visibility.Visible;
        }
        else
        {
            m.backgroundColor = new Color(0, 0, 0, 0);
            KeyFindings.Border(c.Mark, 1.2f, hot ? HotRing : Ring);
            c.Tick.style.visibility = Visibility.Hidden;
        }
    }

    private static Chip ChipOf(P p, IEventHandler target)
    {
        var e = target?.TryCast<VisualElement>();
        for (int up = 0; e != null && up < 4; up++, e = e.hierarchy.parent)
            if (p.ChipBy.TryGetValue(e.Pointer, out var c)) return c;
        return null;
    }

    private static void SetHot(P p, Chip c)
    {
        if (c == p.Hot) return;
        if (p.Hot != null) { p.Hot.Hot = false; Paint(p.Hot); }
        p.Hot = c;
        if (c != null) { c.Hot = true; Paint(c); }
    }

    // After a fresh read: chips point at FM's current switches (same names, new elements after FM's rebuild).
    private static void Relink(P p)
    {
        if (p.ChipKey.Count == 0) return;
        foreach (var c in p.Cats)
            foreach (var it in c.Items)
                if (p.ChipKey.TryGetValue(c.Name + "|" + it.Name, out var chip)) chip.It = it;
    }

    // Which visuals are on. 0.7.68 (Nathan's 20:08 shot: every chip showed off and every count 0 while ten tiles
    // were on): the page is the truth. A visual is on when FM's grid shows its tile (by title). FM's switches in
    // Outlier's copy are used only before the page has been read, or for a visual whose tile title matches no name
    // while some tile is unmatched (0.18: and only if as many are on as FM lists, for they can all be out of date; on Team and
    // Player Analytics the page is TileRows' graphs, which go by the names FM's list has); while the page can't be read (FM rebuilding its grid) the chips keep what they
    // show. A chip just clicked keeps its new state until the page shows it (3 s at most). Logged once per tab: how
    // the page matched, and whether FM's switches in the copy disagreed with the page.
    private static void Sync(P p, float now)
    {
        var shown = TileRows.Shown(p.Tab) ?? Sections.ShownTitles(p.Grid);
        int matched = 0, visuals = 0;
        foreach (var sec in p.Secs)
            if (!sec.Action)
                foreach (var c in sec.Chips) { visuals++; if (shown != null && shown.Contains(c.Norm)) matched++; }
        bool page = shown != null && shown.Count > 0 && matched > 0;
        // 0.7.81: logged once the band has its visuals (0.7.80 logged it before: "0 of 25 tiles matched to the 0 visuals")
        if (!p.MatchLogged && shown != null && shown.Count > 0 && visuals > 0)
        {
            p.MatchLogged = true;
            Note($"{p.Tab}: {(page ? "ticks follow the page" : "the page's titles match no visual; ticks follow FM's switches")}: {matched} of {shown.Count} tiles matched to the {visuals} visuals");
        }
        // 0.17: none selected is kept away from FM's own set; should FM have pinned some after all, the page shows them again
        // (asked once the page's own presses are through: a switch may still say what it was)
        if (TileRows.IsClear(p.Tab) && now - p.BoundAt > 2f && !Held(p, now) && HubRule.Fits(Switched(p, out _), TileRows.Listed(p.Tab)))
            TileRows.Clear(p.Tab, false, true);
        bool none = TileRows.IsClear(p.Tab);   // then no switch counts
        if (none) page = false;
        if (page) p.PageSeen = true;
        else if (p.PageSeen && !none)
        {
            // FM is rebuilding its grid (or a title is still filling): keep what the chips show; holds run out here
            foreach (var sec in p.Secs) foreach (var chip in sec.Chips) if (chip.HoldUntil > 0 && now >= chip.HoldUntil) chip.HoldUntil = 0;
            return;
        }
        bool unmatched = page && matched < shown.Count;   // some tile's title is no visual's name
        bool fits = unmatched && HubRule.Fits(Switched(p, out _), TileRows.Listed(p.Tab) is var listed && listed > 0 ? listed : shown.Count);
        bool any = false, held = false;
        int differ = 0;
        foreach (var sec in p.Secs)
        {
            if (sec.Action) continue;
            bool changed = false;
            foreach (var chip in sec.Chips)
            {
                bool copy = !none && chip.It?.Cb != null && Val(chip.It.Cb);
                bool v = HubRule.Ticked(page, page && shown.Contains(chip.Norm), unmatched, copy, fits);
                if (page && copy != v) differ++;
                if (now < chip.HoldUntil)
                {
                    held = true;
                    if (page && v == chip.HoldOn) chip.HoldUntil = 0;   // the page shows it now
                    else v = chip.HoldOn;
                }
                if (v == chip.On) continue;
                chip.On = v;
                Paint(chip);
                changed = true;
            }
            if (changed) any = true;
        }
        if (any) CountAll(p);
        if (page && !held && differ > 0 && !p.DisagreeLogged)
        {
            p.DisagreeLogged = true;
            Note($"{p.Tab}: FM's switches in the copy disagree with the page on {differ} of {visuals} visuals; the page's state is shown");
        }
    }

    // One click on a visual: FM's own switch flips (FM adds or removes the tile).
    private static void Toggle(P p, Chip chip, float now)
    {
        bool want = !chip.On;
        // 0.17: with nothing pinned FM shows a set of its own. What the page shows is what the person goes by, so those are pinned first,
        // and with the last one off none is shown (TileRows.Clear)
        bool fms = Unpinned(p), last = true;
        foreach (var sec in p.Secs)
            foreach (var c in sec.Chips) if (c != chip && c.On && !sec.Action) { last = false; if (fms) Flip(p, c, true, out _); }
        TileRows.Clear(p.Tab, last && !want);
        string how = " (one of FM's own set)";
        bool ok = fms && !want || Flip(p, chip, want, out how);
        if (_toggleNotes++ < 8) Note($"{p.Tab}: '{chip.Name}' turned {(want ? "on" : "off")}{how}");
        if (!ok) return;
        Projection.PickerToggled(); TileRows.Pressed();
        Sections.Forget(p.Grid);
        Hold(chip, want, now);
        CountAll(p);
        p.ListSig = null; p.Sig = null;
    }

    // FM's switches are all off and the page shows graphs all the same: FM's own set, which it shows when nothing is pinned.
    private static bool Unpinned(P p)
    {
        if (p.Cats == null || p.Cats.Count == 0) return false;
        int on = Switched(p, out int all);
        if (on < 0 || !HubRule.Own(on, all, TileRows.Listed(p.Tab)) || on > 0 && Held(p, Time.realtimeSinceStartup)) return false;
        foreach (var sec in p.Secs) if (!sec.Action) foreach (var c in sec.Chips) if (c.On) return true;
        return false;
    }

    // How many of FM's switches are on; -1: some aren't there
    private static int Switched(P p, out int all)
    {
        int on = all = 0;
        if (p.Cats != null) foreach (var c in p.Cats) foreach (var it in c.Items) { all++; if (it.Cb == null) return -1; if (Val(it.Cb)) on++; }
        return on;
    }

    // A press whose graph hasn't come or gone yet
    private static bool Held(P p, float now)
    {
        foreach (var s in p.Secs) foreach (var c in s.Chips) if (now < c.HoldUntil) return true;
        return false;
    }

    private static void Hold(Chip chip, bool on, float now)
    {
        chip.On = on;
        chip.HoldOn = on;
        chip.HoldUntil = now + 3f;
        Paint(chip);
    }

    // FM's switch for a visual set to 'want'. The copy's switch is first put to the state the page shows (without
    // telling FM), so FM's click goes from what FM shows to what Nathan asked for, whichever of the two FM goes by.
    private static bool Flip(P p, Chip chip, bool want, out string how)
    {
        how = "";
        Item it = null;
        if (p.Cats != null)
            foreach (var c in p.Cats)
                if (c.Name == chip.S?.C?.Name) { it = c.Items.FirstOrDefault(i => i.Name == chip.Name); break; }
        if (it == null || it.Cb == null || it.Cb.panel == null)
        {
            how = ": FM's switch is being rebuilt; reading FM's list again";
            p.Cats = null;
            p.Next = 0;
            return false;
        }
        chip.It = it;
        var cb = it.Cb;
        bool was = Val(cb);
        if (was == want)
        {
            try { cb.SetValueWithoutNotify(!want); how = " (FM's switch was already " + (want ? "on" : "off") + "; set back first)"; }
            catch (Exception e) { how = " (could not set FM's switch back: " + e.GetType().Name + ")"; }
        }
        try { cb.SimulateCheckboxClick(); }
        catch (Exception e) { how += "; click failed: " + e.Message; }
        // the switch sits in FM's collapsed list: if FM's click didn't flip it, set the value (Toggle.value raises
        // the ChangeEvent FM's binding listens to)
        if (Val(cb) != want)
        {
            try { cb.value = want; how += " (value set directly)"; } catch (Exception e) { how += "; set failed: " + e.Message; }
        }
        bool ok = Val(cb) == want;
        if (!ok) how += " (FM's switch did not change)";
        return ok;
    }

    // Select all / Deselect all: FM's switch of every visual not already in that state, in the one click (FM then
    // rebuilds its grid once, as for one visual); the chips show the new state at once.
    private static int _bulkNotes;
    private static void Bulk(P p, bool want, float now)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        int asked = 0, done = 0;
        bool fms = Unpinned(p);
        TileRows.Clear(p.Tab, !want);
        foreach (var sec in p.Secs)
        {
            if (sec.Action) continue;
            foreach (var c in sec.Chips)
            {
                if (c.On == want && !(fms && want)) continue;
                asked++;
                if (fms && !want || Flip(p, c, want, out _)) { done++; Hold(c, want, now); }
                if (p.Cats == null) break;   // FM's list is being rebuilt: the rest from a new read
            }
            if (p.Cats == null) break;
        }
        if (asked == 0) return;
        CountAll(p);
        Projection.PickerToggled(); TileRows.Pressed();
        Sections.Forget(p.Grid);
        p.ListSig = null; p.Sig = null;
        if (_bulkNotes++ < 4) Note($"{p.Tab}: {(want ? "Select all" : "Deselect all")}: {done} of {asked} visuals turned {(want ? "on" : "off")} in {sw.Elapsed.TotalMilliseconds:0.0} ms");
    }

    // 0.17: Select all and Deselect all on the head's line (HubHeader)
    internal static void Everything(bool want)
    {
        foreach (var p in ByGrid.Values) if (p.BandShown && p.BandReady) { Bulk(p, want, Time.realtimeSinceStartup); return; }
    }

    // The list of graphs of this page, if it is there: where it ends, from the top of the page's own frame, and what is selected
    internal static bool OnShow(string tab, out float foot, out int on, out int of)
    {
        foot = 0f; on = of = 0;
        if (tab == null) return false;
        foreach (var p in ByGrid.Values)
        {
            if (p.Tab != tab || !p.BandShown || !p.BandReady || p.WithAll || p.BandHost?.panel == null) continue;
            foot = p.BandHost.layout.y + p.Foot + 5f; on = p.On; of = p.Of;
            return !float.IsNaN(foot);
        }
        return false;
    }

    // The narrow-screen strip (0.7.30): flips FM's switch from what the switch says.
    private static void ToggleByName(P p, string catName, string name)
    {
        Item it = null;
        if (p.Cats != null)
            foreach (var c in p.Cats)
                if (c.Name == catName) { it = c.Items.FirstOrDefault(i => i.Name == name); break; }
        if (it == null || it.Cb == null || it.Cb.panel == null) { p.Cats = null; p.Next = 0; return; }
        bool was = Val(it.Cb);
        try { it.Cb.SimulateCheckboxClick(); } catch (Exception e) { Note("toggle failed: " + e.Message); }
        if (Val(it.Cb) == was) { try { it.Cb.value = !was; } catch (Exception e) { Note("toggle by value failed: " + e.Message); } }
        Projection.PickerToggled(); TileRows.Pressed();
        p.ListSig = null; p.Sig = null;
    }

    private static bool Val(SICheckBox cb) { try { return cb.value; } catch { return false; } }

    // FM's own button is made invisible while Outlier's picker shows (FM shows it again when it rebinds).
    private static void HideButton(P p, string tab)
    {
        if (p.Btn == null || p.Btn.panel == null) return;
        bool hidden = false;
        try { hidden = p.Btn.resolvedStyle.visibility == Visibility.Hidden; } catch { }
        if (hidden) return;
        p.Btn.style.visibility = Visibility.Hidden;
        if (p.Hides++ < 2) Note($"{tab}: FM's Choose Visuals button hidden{(p.Hides > 1 ? " again (FM had shown it)" : "")}");
    }

    // ---- narrow screens: the 0.7.30 strip (one chip per category, its visuals in a drop-down) -------------

    private static void ToCompact(P p, string tab, string why)
    {
        if (p.Compact) return;
        p.Compact = true;
        try { p.Band?.RemoveFromHierarchy(); } catch { }
        p.Band = null;
        p.BandReady = false;
        p.Secs.Clear(); p.ChipBy.Clear(); p.ChipKey.Clear();
        Note($"{tab}: {why}; using the compact strip");
    }

    private static void Strip(P p, string tab)
    {
        if (p.Strip == null || p.Strip.panel == null) BuildStrip(p);
        PlaceStrip(p);
        StripChips(p);
        ShowOpen(p);
    }

    private static void BuildStrip(P p)
    {
        try { p.Strip?.RemoveFromHierarchy(); p.Panel?.RemoveFromHierarchy(); } catch { }
        var strip = new VisualElement { name = "olr-visuals" };
        var s = strip.style;
        s.position = Position.Absolute;
        s.flexDirection = FlexDirection.Row;
        s.alignItems = Align.Center;
        p.Host.hierarchy.Add(strip);
        Tip.Font(p.Grid, strip);
        var cap = KeyFindings.Lbl(strip, "VISUALS", 11, KeyFindings.Muted, true);
        cap.style.letterSpacing = 1.2f;
        cap.style.marginRight = 10;
        p.Chips = new VisualElement();
        p.Chips.style.flexDirection = FlexDirection.Row;
        p.Chips.style.alignItems = Align.Center;
        p.Chips.style.flexGrow = 1;
        p.Chips.pickingMode = PickingMode.Ignore;
        strip.Add(p.Chips);
        p.Strip = strip;
        var panel = new VisualElement { name = "olr-visuals-panel" };
        var ps = panel.style;
        ps.position = Position.Absolute;
        ps.backgroundColor = KeyFindings.Hex(0x121922);
        KeyFindings.Border(panel, 1, KeyFindings.Hex(0x3E4C5E));
        KeyFindings.Radius(panel, 6);
        ps.paddingLeft = 16; ps.paddingRight = 16; ps.paddingTop = 12; ps.paddingBottom = 14;
        p.Host.hierarchy.Add(panel);
        Tip.Font(p.Grid, panel);
        p.Panel = panel;
        var head = new VisualElement();
        head.style.flexDirection = FlexDirection.Row; head.style.alignItems = Align.Center; head.style.marginBottom = 10;
        panel.Add(head);
        p.Title = KeyFindings.Lbl(head, "", 12.5f, KeyFindings.Text, true);
        p.Title.style.flexGrow = 1;
        var done = KeyFindings.ChipButton(head, "Done", false, () => { CloseStrip(p); p.Sig = null; p.Next = 0; }, p.Keep);
        done.style.height = 24; done.style.paddingLeft = 14; done.style.paddingRight = 14;
        p.List = new VisualElement();
        p.List.style.flexDirection = FlexDirection.Row; p.List.style.flexWrap = Wrap.Wrap;
        panel.Add(p.List);
        p.Sig = p.ListSig = null;
        CloseStrip(p);
    }

    private static void PlaceStrip(P p)
    {
        var hb = p.Host.worldBound;
        var bb = p.Btn.worldBound;
        var gb = p.Grid.worldBound;
        if (float.IsNaN(hb.width) || hb.width < 10) return;
        if (float.IsNaN(bb.width) || bb.width < 1) bb = p.Placed;
        float k = p.Host.layout.width > 1 ? hb.width / p.Host.layout.width : 1f;
        float end = RowEnd(p);
        float start = Mathf.Max(gb.xMin, end + 16f * k);
        var r = new Rect((start - hb.xMin) / k, (bb.yMin - hb.yMin) / k, (hb.xMax - start) / k - 12f, Mathf.Max(30f, bb.height / k));
        if (bb.width >= 1) p.Placed = bb;
        p.Strip.style.left = r.x; p.Strip.style.top = r.y; p.Strip.style.width = r.width; p.Strip.style.height = r.height;
        if (p.Open >= 0)
        {
            p.Panel.style.left = r.x; p.Panel.style.top = r.y + r.height + 6f;
            p.Panel.style.width = Mathf.Min(r.width, 1580f);
        }
    }

    private static void CloseStrip(P p)
    {
        p.Open = -1;
        if (p.Panel != null) p.Panel.style.display = DisplayStyle.None;
    }

    private static void StripChips(P p)
    {
        var counts = p.Cats.Select(c => (on: c.Items.Count(i => Val(i.Cb)), all: c.Items.Count)).ToList();
        string sig = p.Open + "|" + string.Join(",", counts.Select(c => c.on + "/" + c.all));
        if (sig == p.Sig) return;
        p.Sig = sig;
        p.Chips.Clear();
        for (int i = 0; i < p.Cats.Count; i++)
        {
            int gi = i;
            var b = KeyFindings.ChipButton(p.Chips, $"{p.Cats[i].Name}   {counts[i].on}/{counts[i].all}", p.Open == i, () =>
            {
                if (p.Open == gi) CloseStrip(p);
                else { p.Open = gi; PlaceStrip(p); }
                p.Sig = null;
                p.Next = 0;
            }, p.Keep);
            b.style.height = 26; b.style.fontSize = 12.5f; b.style.paddingLeft = 12; b.style.paddingRight = 12; b.style.marginLeft = 6;
        }
    }

    private static void ShowOpen(P p)
    {
        if (p.Open < 0 || p.Open >= p.Cats.Count) return;
        p.Panel.style.display = DisplayStyle.Flex;
        var cat = p.Cats[p.Open];
        string sig = p.Open + ":" + string.Join(",", cat.Items.Select(i => Val(i.Cb) ? "1" : "0"));
        if (p.ListSig == sig) return;
        p.ListSig = sig;
        p.List.Clear();
        int on = cat.Items.Count(i => Val(i.Cb));
        p.Title.text = $"{cat.Name.ToUpperInvariant()}  ·  {on} of {cat.Items.Count} shown";
        foreach (var it in cat.Items)
        {
            string name = it.Name, cname = cat.Name;
            bool v = Val(it.Cb);
            var t = KeyFindings.ChipButton(p.List, it.Short, v, () => { ToggleByName(p, cname, name); p.Next = 0; }, p.Keep);
            t.style.width = 300; t.style.height = 30; t.style.marginLeft = 0; t.style.marginRight = 8; t.style.marginBottom = 8;
            t.style.unityTextAlign = TextAnchor.MiddleLeft; t.style.paddingLeft = 12; t.style.fontSize = 12.5f;
        }
    }

    // The right edge of FM's visible controls in the button's row, left of the button (Player Analytics' All /
    // Goalkeepers / Defenders / Midfielders / Attackers filter). -inf when there are none (Team Analytics).
    private static float RowEnd(P p)
    {
        var bb = p.Btn.worldBound;
        if (float.IsNaN(bb.width) || bb.width < 1) bb = p.Placed;
        else p.Placed = bb;
        var gb = p.Grid.worldBound;
        float end = float.NegativeInfinity;
        var stack = new Stack<VisualElement>();
        stack.Push(p.Host);
        int n = 0;
        while (stack.Count > 0 && n++ < 4000)
        {
            var e = stack.Pop();
            if (e == null) continue;
            if (e.Pointer == p.Grid.Pointer || e.Pointer == p.Btn.Pointer || (e.name ?? "").StartsWith("olr-")) continue;
            DisplayStyle d; Visibility v;
            try { d = e.resolvedStyle.display; v = e.resolvedStyle.visibility; } catch { continue; }
            if (d == DisplayStyle.None) continue;
            var w = e.worldBound;
            if (float.IsNaN(w.width)) continue;
            bool leaf = e.hierarchy.childCount == 0 || e.TryCast<TextElement>() != null;
            if (leaf && v != Visibility.Hidden && w.width > 2 && w.height > 6 && w.height < bb.height * 1.8f
                && w.yMax > bb.yMin + 2 && w.yMin < bb.yMax - 2 && w.xMax < bb.xMin - 4 && w.xMin >= gb.xMin - 40)
            {
                if (w.xMax > end) end = w.xMax;
                continue;
            }
            if (w.yMax < bb.yMin - 2 || w.yMin > bb.yMax + 2) { if (e.Pointer != p.Host.Pointer) continue; }
            for (int i = 0; i < e.hierarchy.childCount; i++) stack.Push(e.hierarchy[i]);
        }
        return end;
    }

    // ---- giving up -----------------------------------------------------------------------------------------

    private static void Fail(P p, string why, bool restore = true)
    {
        p.Failed = true;
        Note(why);
        if (restore) RemoveAll(p);
    }

    // Everything Outlier added for this grid goes, and FM's button comes back (unless a rebuilt grid takes over).
    private static void RemoveAll(P p, bool restoreButton = true)
    {
        try { if (p.Band != null) { Fade.Cancel(p.Band); p.Band.RemoveFromHierarchy(); } } catch { }
        try { p.Strip?.RemoveFromHierarchy(); } catch { }
        try { p.Panel?.RemoveFromHierarchy(); } catch { }
        try { p.Holder?.RemoveFromHierarchy(); } catch { }
        try { if (restoreButton && p.Btn != null && p.Btn.panel != null) p.Btn.style.visibility = StyleKeyword.Null; } catch { }
        p.Band = null;
        p.BandReady = false;
        p.Secs.Clear(); p.ChipBy.Clear(); p.ChipKey.Clear();
    }

    private static string Clip(string s, int n)
    {
        var t = new string((s ?? "").Select(ch => ch < ' ' ? '·' : ch).ToArray());
        return t.Length <= n ? t : t.Substring(0, n) + "...";
    }

    private static bool IsAncestor(VisualElement a, VisualElement of)
    {
        for (var e = of; e != null; e = e.hierarchy.parent) if (e.Pointer == a.Pointer) return true;
        return false;
    }

    private static IEnumerable<VisualElement> Walk(VisualElement e, int depth, int max)
    {
        if (e == null || depth > max) yield break;
        yield return e;
        for (int i = 0; i < e.hierarchy.childCount; i++)
            foreach (var c in Walk(e.hierarchy[i], depth + 1, max)) yield return c;
    }
}
