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

// Data Hub Team / Player Analytics: Outlier's list of graphs above the page, in place of FM's "Choose Visuals" pop-up.
//
// 0.19, written anew (Nathan 23 Dec 2026 19:49, on 0.18: "The visuals menu takes too long to load"; "Deselecting all works visually in the
// menu but then doesn't change the graphs; visuals need a complete re-write I fear").
//  * What there is and what is selected is HubPicks'. The ticks show that, a press changes that, and the page (TileRows) follows it in the
//    same frame. Nothing here is read back from the page or from FM.
//  * The list stands as soon as the page's grid does: it waits for no answer of FM's (it waited for a copy of FM's pop-up to be made, bound
//    and read, up to 2 s, and up to 4 s before that for the grid to be looked for again).
//  * FM's own pop-up is needed for two things and is copied out of sight only for those: a graph that is selected and that FM doesn't hand
//    over is pinned with FM's own switch (nothing is ever unpinned), and the names are read from it once, or when FM lists one that isn't known.
//
// The look is 0.7.64's to 0.17's (Nathan 14 Dec: "Order them by phase of play", "General first"; 15 Dec "this selection UI is good but it
// needs tidying"): one group per kind, its count at the right, a square with a tick before each name. If the room can't hold it (a narrow
// screen), a row of buttons with a drop-down is used.
internal static class Picker
{
    private const string Guid = "0f635d6d2047db842988c048b2ac0cff";   // DataHubAnalyticsPopupWidget
    private const string Man = HubPicks.Man;                  // a player's own page (Performance > Player Analytics), 0.41
    private static readonly string[] Pages = { "team", "player", Man };
    private static VisualTreeAsset _vta;
    private static bool _loadFailed;
    private static readonly List<object> Keep = new();
    private static int _notes, _pressNotes;
    private static void Note(string s) { if (_notes++ < 40) Out.Line("picker: " + s); }

    private sealed class Chip
    {
        public string Name;
        public Sec S;
        public VisualElement Box, Mark, Tick;
        public Label Text;
        public bool On, Hot, Off;
        public int Act;            // 0 a graph, 1 Select all, 2 Deselect all
        public float H;
    }

    private sealed class Sec
    {
        public string Title;
        public bool Action;        // the Select all / Deselect all box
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
        public string Tab = "";
        public VisualElement Grid, Host, Btn, Page, Switch, BandHost;
        public readonly List<object> LineKeep = new();
        public readonly List<object> Keep = new();           // this list's callbacks
        public float FirstAt, OnAt, Next, BtnAt;
        public bool Failed, Compact, Forced;
        public float ForcedUntil;
        public int Version = -1;                             // of HubPicks, as the ticks show it
        public IReadOnlyList<HubPicks.Group> Groups;         // what the list was built from
        // the list
        public VisualElement Band, Body, Meas;
        public Label M115, M105, MHead;
        public float NoRoomAt, TryAt; public Rect Had; public int Guessed;      // when the names first didn't fit; the row of buttons measures again
        public readonly List<Sec> Secs = new();
        public readonly Dictionary<IntPtr, Chip> ChipBy = new();
        public readonly Dictionary<string, float> Widths = new();
        public bool WithAll = true;                          // Select all and Deselect all in the list itself
        public bool BandReady, BandShown;
        public float Foot;                                   // its lower edge, in its host's units
        public int On, Of;                                   // graphs selected, and all
        public string LayoutSig, PendingSig;
        public Chip Hot;
        public List<VisualElement> Tabs;
        public float RowEnd = float.NegativeInfinity, RowEndAt;
        public uint RowEndVer, PageVer, PlaceVer;            // the panel's version when that was read: the same until something on screen changes
        public bool PageVal;
        // Player Analytics: FM's position filter, shown on the head's line (HubHeader)
        public VisualElement Row;
        public List<SIButton> Places;
        public List<string> PlaceNames;
        public int Place = -1;
        public bool Grown;
        // narrow screens: the strip
        public VisualElement Strip, Chips, Panel, List;
        public Label Title;
        public int Open = -1;
        public string Sig, ListSig;
        public Rect Placed;
        // a player's own page: the line beside its title, and the room the list has
        public VisualElement Line, BtnBox;
        public Label Count;
        public Button All, None;
        public float High;
        public bool Wait, OnePlace;                          // FM's names for this kind of player aren't in yet; all of them end in one position
        public string Kind = "";
        // FM's own pop-up, out of sight
        public VisualElement Holder, Stash, Content;
        public IBindingRoot Root;
        public bool Bound, Cancelled, OutsidePages, NoCopy, Again;
        public bool Ask, Due, Read, Now;                     // wanted: at all; for a graph to be pinned; for the names; at once, for a press
        public float CopyAt, BoundAt, LookAt;
        public int FromShown, FromRaw, Unnamed;
        public Dictionary<string, SICheckBox> Boxes;         // by HubPicks.Norm(name)
    }

    private static readonly Dictionary<string, P> ByTab = new();

    // The group a graph's name belongs to, for this page's grid (Expand); null: none.
    internal static string GroupOf(VisualElement grid, string title)
    {
        string tab = TileRows.TabOf(grid);
        return tab == null ? null : HubPicks.GroupOf(tab, title);
    }

    // ---- each frame ---------------------------------------------------------------------------------------------------

    // The list sits beside FM's tab switch, not in the page: FM lays a page out itself and picks it by its place. It shows only while its own
    // page is the one shown, and not while an opened graph lies over it.
    public static void Frame()
    {
        if (!TileRows.On) { if (ByTab.Count > 0) { foreach (var q in ByTab.Values) RemoveAll(q, true); ByTab.Clear(); } return; }
        float now = Time.realtimeSinceStartup;
        foreach (string tab in Pages)
        {
            var grid = TileRows.GridOf(tab);
            ByTab.TryGetValue(tab, out var p);
            if (grid == null)
            {
                if (p != null && p.Grid.panel == null) { RemoveAll(p, false); ByTab.Remove(tab); }
                continue;
            }
            if (p == null || p.Grid.Pointer != grid.Pointer)
            {
                if (p != null) RemoveAll(p, false);
                if (tab == Man && HubPicks.ManOff) { ByTab.Remove(tab); continue; }      // it failed once: FM's own for this session
                ByTab[tab] = p = new P { Grid = grid, Tab = tab, FirstAt = now, Ask = true, Due = true, Read = TileRows.Unknown(tab) };
            }
            if (p.Failed) continue;
            try { One(p, now); }
            catch (Exception e) { Fail(p, $"{e.GetType().Name}: {Settings.FirstLine(e.Message)}"); }
        }
    }

    private static void One(P p, float now)
    {
        bool on = PageOn(p);
        if (p.BandReady)
        {
            if (p.Version != HubPicks.Version) Tick(p);
            bool want = !Expand.ViewUp && !p.Wait && (now < p.ForcedUntil ? p.Forced : on);
            if (want != p.BandShown) Show(p, want);
        }
        if (!on) p.OnAt = 0f;
        else if (p.OnAt == 0f) p.OnAt = now;
        // every frame until it stands, three times a second from then on
        if (now >= p.Next || !p.BandReady && !p.Compact && (on || p.Page == null || HubKeep.Away(p.Page)))
        {
            p.Next = now + 0.3f;
            if (p.Page == null || p.Page.panel == null || p.BandHost == null || p.BandHost.panel == null)
                if (!FindPage(p) && now - p.FirstAt > 3f) { Fail(p, p.Tab == Man ? "the place for the list was not found beside the graphs" : "FM's Data Hub tab switch was not found above the grid"); return; }
            if ((p.Btn == null || p.Btn.panel == null) && now >= p.BtnAt && !FindButton(p)) p.BtnAt = now + (now - p.FirstAt < 2f ? 0f : 1f);
            HideButton(p);
            FilterRow(p);
            if (p.Host == null || p.BandHost == null)
            {
                if (on && now - p.OnAt > 6f) Fail(p, "FM's Choose Visuals button was not found in 6 s");
                return;
            }
            if (!p.Compact) Band(p, now, on);
            if (p.Compact) { Strip(p); Anew(p, now); }
            if (!p.BandReady && !p.Compact && on && now - p.OnAt > 20f) { Fail(p, "the list could not be placed in 20 s on screen"); return; }
        }
        if (p.Ask && !p.NoCopy && now >= p.LookAt) Fms(p, now, on);
    }

    // From FM's tab switch as it shows or hides a page (Fade's hook): the list follows its page in the same frame, and fades in with it.
    public static void OnSwitch(VisualElement sw, int index, bool visible)
    {
        if (ByTab.Count == 0 || sw == null) return;
        foreach (var p in ByTab.Values)
        {
            if (p.Switch == null || p.Switch.Pointer != sw.Pointer || (p.Tab == "team" ? 2 : 3) != index) continue;
            if (!p.BandReady || p.Band == null) continue;
            p.Forced = visible;
            p.ForcedUntil = Time.realtimeSinceStartup + 0.2f;   // until FM's own display change has been applied
            bool want = visible && !Expand.ViewUp;
            if (want && p.Version != HubPicks.Version) Tick(p);
            if (want != p.BandShown) Show(p, want);
        }
    }

    // FM has a list of graphs for this page, and the page has taken it (TileRows)
    internal static void Listed(string tab, bool unknown)
    {
        if (!ByTab.TryGetValue(tab, out var p)) return;
        if (unknown) p.Read = p.Ask = true;
        if (TileRows.Pinning(tab) || tab == Man) p.Due = p.Ask = true;       // FM may have changed from its own set to the pins: the others are pinned too
    }

    // Another player stands on the page now: FM's pop-up is asked again, for them.
    internal static void Another(string tab)
    {
        if (!ByTab.TryGetValue(tab, out var p) || p.Failed) return;
        Uncopy(p);
        p.NoCopy = p.Again = false;
        p.Ask = p.Due = true;
        p.LookAt = Time.realtimeSinceStartup + 0.25f;           // once FM has told the page who it is
        p.Next = 0f;
    }

    // The player whose page it is isn't in the graphs FM handed over: they may be another kind's than those on FM's own list for them, which is
    // read at once then. True: it is still being read.
    internal static bool Astray()
    {
        if (!ByTab.TryGetValue(Man, out var p) || p.Failed || p.NoCopy || p.Boxes != null) return false;
        p.Read = p.Ask = p.Due = p.Now = true;
        return true;
    }

    private static void Show(P p, bool on)
    {
        p.BandShown = on;
        p.Band.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
        if (on) { Front(p); Fade.Reveal(p.Band, 0.12f); }
        else { Fade.Cancel(p.Band); p.Band.style.opacity = StyleKeyword.Null; }
    }

    private static void Front(P p)
    {
        var par = p.Band.hierarchy.parent;
        if (par != null && par.hierarchy.IndexOf(p.Band) != par.hierarchy.childCount - 1) p.Band.BringToFront();
    }

    // Is this page the one FM shows? Its own display, FM's inline value first, as that changes at once.
    private static bool PageOn(P p)
    {
        if (p.Page == null || p.Page.panel == null || HubKeep.Away(p.Page)) { p.PageVer = 0; return false; }
        uint v = Ui.Ver(p.Page);
        if (v != 0 && v == p.PageVer) return p.PageVal;
        p.PageVer = v;
        if (p.Tab == Man) return p.PageVal = p.Page.areAncestorsAndSelfDisplayed;
        var d = p.Page.style.display;
        bool off = d.keyword == StyleKeyword.Undefined ? d.value == DisplayStyle.None : p.Page.resolvedStyle.display == DisplayStyle.None;
        return p.PageVal = !off && (p.Switch == null || p.Switch.resolvedStyle.display != DisplayStyle.None);
    }

    // ---- presses -------------------------------------------------------------------------------------------------------

    private static void Press(P p, IReadOnlyList<string> names, bool on, string what)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        if (!HubPicks.Set(p.Tab, names, on)) return;
        Tick(p);
        TileRows.Picked(p.Tab);
        if (on && names.Any(n => !TileRows.Has(p.Tab, n))) { p.Due = p.Ask = p.Now = true; p.LookAt = 0f; }
        if (_pressNotes++ < 16) Out.Line($"picker: {p.Tab}: {what} {(on ? "on" : "off")}: {HubPicks.Count(p.Tab)} selected, {clock.Elapsed.TotalMilliseconds:0.0} ms{(p.Due ? ", FM is asked for one it doesn't list" : "")}");
    }

    private static List<string> Names(P p) => HubPicks.Groups(p.Tab).SelectMany(g => g.Items).ToList();

    // Select all and Deselect all on the head's line (HubHeader)
    internal static void Everything(string tab, bool want)
    {
        if (ByTab.TryGetValue(tab, out var p) && p.BandShown && p.BandReady) Press(p, Names(p), want, "all");
    }

    // The ticks as HubPicks has them
    private static void Tick(P p)
    {
        p.Version = HubPicks.Version;
        foreach (var sec in p.Secs)
            if (!sec.Action)
                foreach (var c in sec.Chips)
                {
                    bool on = HubPicks.Has(p.Tab, c.Name);
                    if (on == c.On) continue;
                    c.On = on;
                    Paint(c);
                }
        CountAll(p);
        p.Sig = p.ListSig = null;
    }

    // The list of graphs of this page, if it is there: where it ends, from the top of the page's own frame, and what is selected
    internal static bool OnShow(string tab, out float foot, out int on, out int of)
    {
        foot = 0f; on = of = 0;
        if (tab == null || !ByTab.TryGetValue(tab, out var p) || !p.BandShown || !p.BandReady || p.WithAll || p.BandHost?.panel == null) return false;
        foot = p.BandHost.layout.y + p.Foot + 5f; on = p.On; of = p.Of;
        return !float.IsNaN(foot);
    }

    // FM's own button is out of sight from the start (FM shows it again when it binds the page anew).
    private static void HideButton(P p)
    {
        if (p.Btn == null || p.Btn.panel == null) return;
        if (p.Line != null && p.BtnBox?.panel == null)          // its room beside the title goes to the line
            for (var a = p.Btn; a?.hierarchy.parent != null; a = a.hierarchy.parent)
                if (a.hierarchy.parent.Pointer == p.Line.hierarchy.parent?.Pointer) { p.BtnBox = a; a.style.position = Position.Absolute; a.style.right = 0f; break; }
        var v = p.Btn.style.visibility;
        if (v.keyword != StyleKeyword.Undefined || v.value != Visibility.Hidden || p.Btn.resolvedStyle.visibility != Visibility.Hidden) p.Btn.style.visibility = Visibility.Hidden;
    }

    // ---- the list ------------------------------------------------------------------------------------------------------

    // units (UI Toolkit px; 1.524 screen px each at 3440 x 1440)
    private const float Bd = 1f, PadX = 6f, PadTop = 0f, PadBot = 0f, HeadH = 12f, HeadGap = 4f, RowGap = 2f, ColGap = 5f, SecGap = 6f;
    private const float ChipPadL = 5f, MarkW = 9f, MarkGap = 5f, ChipPadR = 5f, HeadFont = 9.5f;
    // Snug: beside the main page list the band is 196 narrower. The chips have no box, so their own padding and the gap between them
    // give way before the names get smaller (team: 2,041 for 2,002) or the band becomes the compact strip (player: 1,604 for 1,561).
    private const float SnugL = 3f, SnugR = 2f, SnugGap = 3f, SnugSec = 4f;
    private static readonly (float Font, int Rows, float MinH, bool Snug)[] Tries =
    {
        (11f, 2, 18f, false), (11f, 3, 15.5f, false), (11f, 3, 15.5f, true), (11f, 4, 15f, false), (10.5f, 3, 14f, false), (10.5f, 3, 14f, true), (10.5f, 4, 14f, false), (10.5f, 4, 14f, true),
        (10.5f, 3, 12.5f, true),    // 0.18: rather a little close than the strip of buttons (Player Analytics, 0.17: 60 high)
    };
    private const string AllTitle = "ALL VISUALS", SelectAll = "Select all", DeselectAll = "Deselect all";

    private static Color SecLine => KeyFindings.Hex(Olr.Rule);
    private static Color OnBg => new(0f, 0f, 0f, 0f); private static Color OnHotBg => KeyFindings.Hex(Olr.Bar);
    private static Color OffBg => new(0f, 0f, 0f, 0f); private static Color OffHotBg => KeyFindings.Hex(Olr.Bar);
    private static Color OnText => KeyFindings.Hex(Olr.Text); private static Color OffText => KeyFindings.Hex(Olr.Mute); private static Color OffHotText => KeyFindings.Hex(Olr.Second);
    private static Color DimText => KeyFindings.Hex(Olr.EdgeStrong);
    private static Color Ring => KeyFindings.Hex(Olr.EdgeStrong); private static Color HotRing => KeyFindings.Hex(Olr.Mute); private static Color DimRing => KeyFindings.Hex(Olr.Rule);
    private static Color Sky => KeyFindings.Hex(0x3CC4F5); private static Color TickCol => KeyFindings.Hex(Olr.Well);
    private static Color HeadCol => KeyFindings.Hex(Olr.Mute); private static Color CountCol => KeyFindings.Hex(Olr.Second);

    private static void Band(P p, float now, bool on)
    {
        // with the head as one block (HubHeader), Select all and Deselect all stand on its line, not in the list
        bool apart = p.Tab == Man || HubHeader.Slim;            // a player's own page has them beside its title
        if (p.WithAll == apart) { p.WithAll = !apart; p.Groups = null; p.LayoutSig = null; p.PlaceVer = 0; }
        if (p.Tab == "player" && HubHeader.Slim && p.Places == null && now - p.FirstAt < 3f) return;      // FM is still writing its filter
        if (p.Tab == Man && Unread(p)) return;
        var groups = HubPicks.Groups(p.Tab);
        if (p.BandReady && ReferenceEquals(groups, p.Groups) && p.PlaceVer != 0 && p.PlaceVer == Ui.Ver(p.BandHost)) return;
        if (p.Band == null || p.Band.panel == null || p.Band.hierarchy.parent?.Pointer != p.BandHost.Pointer)
        {
            NewBand(p);
            return;                                             // measured from the next frame, once FM's font has been applied
        }
        if (p.BandShown) Front(p);
        if (!Ready(p.M115, 11f) || !Ready(p.M105, 10.5f) || !Ready(p.MHead, HeadFont)) return;
        // from where FM's elements stand: on the screen, or beside it (HubKeep). A hidden page has no layout.
        if (!on && !HubKeep.Away(p.Page)) return;
        uint ver = Ui.Ver(p.BandHost);
        var area = Area(p, now, ver);
        if (float.IsNaN(area.x) || float.IsNaN(area.y) || float.IsNaN(area.width) || float.IsNaN(area.height) || area.width < 100f || area.height < 30f) return;
        string sig = $"{area.x:0},{area.y:0},{area.width:0},{area.height:0}";
        bool same = ReferenceEquals(groups, p.Groups);
        // the filter's edge on Player Analytics is read at most every 3 s: the place is final only once it was read at this version
        if (same && sig == p.LayoutSig) { if (p.BandReady && (p.Tab != "player" || p.Places != null || p.RowEndVer == ver)) p.PlaceVer = ver; return; }
        // before it first shows its place has to measure alike twice (FM is still laying out its tiles)
        if (!p.BandReady && sig != p.PendingSig) { p.PendingSig = sig; return; }
        if (p.Places != null && !p.Grown && area.height < Four)
        {
            p.Grown = true;                                     // room for a fourth row of names: FM's filter row, now empty, is made higher
            p.Row.style.minHeight = p.Row.layout.height + Four - area.height;
            p.PendingSig = null; p.PlaceVer = 0;
            return;
        }
        p.Groups = groups;
        p.OnePlace = p.Tab == Man && HubPicks.OnePlace(groups);
        var plan = MakePlan(p, area.width, area.height);
        if (plan == null && p.Tab == Man)
        {
            if (p.High < Four) { Room(p, Four); p.Groups = null; p.PendingSig = null; p.PlaceVer = 0; return; }
            Fail(p, $"the room ({area.width:0} x {area.height:0}) can't hold {groups.Sum(g => g.Items.Count)} names");
            return;
        }
        if (plan == null)
        {
            // Names measured before FM's font is there are too wide. That happened where Preferences made the page anew (Nathan 27 Dec 2026: four times
            // in 0.45, in the same room that had held them): measured again for a moment before it is believed, and by the row of buttons after that
            if (p.NoRoomAt <= 0f) { p.NoRoomAt = now; Note($"{p.Tab}: no room at first: {Measured(p, area)}"); }
            if (now - p.NoRoomAt < 0.4f) { Fresh(p); p.Groups = null; return; }
            Note($"{p.Tab}: the room ({area.width:0} x {area.height:0}) can't hold {groups.Sum(g => g.Items.Count)} names in 4 rows; a row of buttons instead ({Measured(p, area)})");
            p.Compact = true; p.TryAt = now + 0.5f; p.Had = area;
            p.BandHost.hierarchy.Add(p.Meas);
            p.Band.RemoveFromHierarchy();
            p.Band = null; p.BandReady = p.BandShown = false;
            p.Secs.Clear(); p.ChipBy.Clear();
            return;
        }
        if (p.NoRoomAt > 0f) { Note($"{p.Tab}: they fit after {(now - p.NoRoomAt) * 1000:0} ms: {Measured(p, area)}"); p.NoRoomAt = 0f; }
        if (p.Guessed == 0) foreach (var (what, wide) in p.Widths) Known[what] = wide;
        if (!same || p.Secs.Count == 0) Populate(p);
        Apply(p, plan, area);
        p.LayoutSig = sig;
        if (p.BandReady) return;
        p.BandReady = true;
        p.Band.style.visibility = StyleKeyword.Null;
        p.Band.style.display = DisplayStyle.None;
        Tick(p);
        if (on && !Expand.ViewUp) Show(p, true);
        Note($"{p.Tab}: {area.width:0} x {area.height:0} at {area.x:0},{area.y:0}, {plan.Rows} rows of {plan.ChipH:0.0}, {plan.Font} px: ready {(now - p.FirstAt) * 1000f:0} ms after the grid{(on ? "" : ", its page beside the screen")}");
    }

    // FM's Data Hub tab switch above the grid, the page (the switch's child) the grid is in, and the switch's parent, where the list goes.
    private static bool FindPage(P p)
    {
        if (p.Tab == Man) return FindMan(p);
        var sw = Expand.DataHubSwitch;
        for (var a = p.Grid; a != null; a = a.hierarchy.parent)
        {
            var par = a.hierarchy.parent;
            if (par == null) break;
            if (sw != null ? par.Pointer != sw.Pointer : par.name != "DataHubTabsContent") continue;
            if (par.hierarchy.parent == null) return false;
            p.Page = a; p.Switch = par; p.BandHost = par.hierarchy.parent;
            p.PageVer = p.PlaceVer = 0;
            return true;
        }
        return false;
    }

    // ---- a player's own page -------------------------------------------------------------------------------------------
    // Nathan 26 Dec 2026, on 0.40.0: "I want a similar visual selection screen as in the data hub under team and player analytics." The
    // page has two places for it from playergraphs.py: a line between its title and FM's button, and the list's room under that.

    internal const string Slot = "OlrGraphList"; private const string LineName = "OlrGraphLine";
    private const float Low = 62f;                               // two rows of names at their largest
    private static readonly Dictionary<string, float> Rooms = new();             // by the kind of player: what their list took last time

    private static bool FindMan(P p)
    {
        int up = 0;
        for (var a = p.Grid.hierarchy.parent; a != null && up < 10; a = a.hierarchy.parent, up++)
            for (int i = 0; i < a.hierarchy.childCount; i++)
            {
                if (a.hierarchy[i] is not { } c || c.name != Slot) continue;
                p.Page = a; p.Switch = null; p.BandHost = c;
                p.Line = a.Q(LineName, (string)null);
                p.PageVer = p.PlaceVer = 0;
                RoomFor(p);
                return true;
            }
        return false;
    }

    private static void RoomFor(P p) { p.Kind = HubPicks.Whose; Room(p, Rooms.TryGetValue(p.Kind, out float h) ? h : Low); }

    private static void Room(P p, float h)
    {
        p.High = h;
        var s = p.BandHost.style;
        s.height = h + 11f; s.marginBottom = 14f;
        s.borderBottomWidth = 1f; s.borderBottomColor = SecLine;
    }

    // Until FM's names for this kind of player have been read once there is no list, rather than one that changes under the mouse.
    private static bool Unread(P p)
    {
        bool wait = !HubPicks.Checked(Man) && !p.NoCopy;
        if (wait) p.Ask = true;
        if (p.Kind != HubPicks.Whose) { RoomFor(p); p.PlaceVer = 0; }
        if (wait != p.Wait) { p.Wait = wait; if (wait && p.BandShown) Show(p, false); }
        return wait;
    }

    // Beside the page's title: how many are selected, Select all and Deselect all, as on the Data Hub's head
    private static void Line(P p)
    {
        if (p.Tab != Man || p.Line?.panel == null) return;
        if (p.Count == null || p.Count.panel == null)
        {
            p.Line.Clear();
            p.Count = KeyFindings.Lbl(p.Line, "", 14f, KeyFindings.Text, true);
            p.Count.style.whiteSpace = WhiteSpace.NoWrap; p.Count.style.marginRight = 16f;
            p.All = Press("Select all", true); p.None = Press("Deselect all", false);
            Tip.Font(p.Grid, p.Line);
        }
        string t = $"{p.On} of {p.Of} graphs";
        if (p.Count.text != t) p.Count.text = t;
        HubHeader.Dim(p.All, p.On == p.Of); HubHeader.Dim(p.None, p.On == 0);
        Button Press(string words, bool on)
        {
            var b = KeyFindings.ChipButton(p.Line, words, false, () => Everything(Man, on), p.LineKeep);
            b.AddToClassList("HasSIClickable");
            b.style.height = 26f; b.style.fontSize = 12f; b.style.marginLeft = 8f; b.style.paddingLeft = b.style.paddingRight = 14f;
            return b;
        }
    }

    // That line while the page is on the screen, and where what stands on it ends (the colour key goes to its other end, ScaleUi)
    internal static VisualElement ManLine(out float end)
    {
        end = 0f;
        if (!ByTab.TryGetValue(Man, out var p) || !p.BandShown || p.None?.panel == null) return null;
        end = p.None.layout.xMax;
        return float.IsNaN(end) ? null : p.Line;
    }

    private const string BandName = "olr-visuals-band";

    private static void NewBand(P p)
    {
        p.Band?.RemoveFromHierarchy(); p.Meas?.RemoveFromHierarchy();
        // one left behind by a page FM has thrown away
        for (int i = p.BandHost.hierarchy.childCount - 1; i >= 0; i--)
        {
            var c = p.BandHost.hierarchy[i];
            if (c?.name == BandName && !ByTab.Values.Any(q => q.Band != null && q.Band.Pointer == c.Pointer)) c.RemoveFromHierarchy();
        }
        var band = new VisualElement { name = BandName, pickingMode = PickingMode.Ignore };
        band.style.position = Position.Absolute;
        band.style.visibility = Visibility.Hidden;              // until laid out (still styled, so FM's font can be measured)
        p.BandHost.hierarchy.Add(band);
        Tip.Font(p.Grid, band);
        p.Meas = new VisualElement { pickingMode = PickingMode.Ignore };
        p.Meas.style.position = Position.Absolute;
        p.Meas.style.visibility = Visibility.Hidden;
        band.Add(p.Meas);
        p.M115 = MeasLabel(p.Meas, 11f, 0f, false);
        p.M105 = MeasLabel(p.Meas, 10.5f, 0f, false);
        p.MHead = MeasLabel(p.Meas, HeadFont, 0f, false);
        p.Body = new VisualElement { pickingMode = PickingMode.Ignore };
        var s = p.Body.style;
        s.position = Position.Absolute; s.left = 0; s.top = 0; s.right = 0; s.bottom = 0;
        band.Add(p.Body);
        p.Band = band;
        p.Secs.Clear(); p.ChipBy.Clear(); p.Widths.Clear(); p.Guessed = 0;
        p.LayoutSig = p.PendingSig = null;
        p.PlaceVer = 0;
        p.BandReady = p.BandShown = false;
        p.ForcedUntil = 0;
        Action<PointerMoveEvent> move = e => { try { SetHot(p, ChipOf(p, e.target)); } catch { } };
        Action<PointerLeaveEvent> leave = e => { try { SetHot(p, null); } catch { } };
        Action<ClickEvent> click = e =>
        {
            try
            {
                var c = ChipOf(p, e.target);
                if (c == null) return;
                if (c.Act > 0) Press(p, Names(p), c.Act == 1, "all");
                else Press(p, new[] { c.Name }, !c.On, $"'{c.Name}'");
                e.StopPropagation();
            }
            catch (Exception ex) { Note("press: " + Settings.FirstLine(ex.Message)); }
        };
        var md = DelegateSupport.ConvertDelegate<EventCallback<PointerMoveEvent>>(move);
        var ld = DelegateSupport.ConvertDelegate<EventCallback<PointerLeaveEvent>>(leave);
        var cd = DelegateSupport.ConvertDelegate<EventCallback<ClickEvent>>(click);
        p.Keep.Clear();
        p.Keep.Add(move); p.Keep.Add(leave); p.Keep.Add(click); p.Keep.Add(md); p.Keep.Add(ld); p.Keep.Add(cd);
        band.RegisterCallback<PointerMoveEvent>(md);
        band.RegisterCallback<PointerLeaveEvent>(ld);
        band.RegisterCallback<ClickEvent>(cd);
    }

    private static bool Ready(Label l, float size)
    {
        try { return l != null && l.panel != null && Mathf.Abs(l.resolvedStyle.fontSize - size) < 0.05f; } catch { return false; }
    }

    private static Label MeasLabel(VisualElement parent, float size, float spacing, bool bold)
    {
        var l = KeyFindings.Lbl(parent, "", size, OnText, bold);
        l.style.whiteSpace = WhiteSpace.NoWrap;
        if (spacing > 0) l.style.letterSpacing = spacing;
        return l;
    }

    // The list's place in its host's units (#content-container, the switch's parent): from just under the head to the grid as it stands
    // scrolled to the top; across the page (with FM's own header, Player Analytics: from 16 units after FM's position filter). Worked out in screen space.
    private const float Four = 83f;                              // four rows of names at Team Analytics' size

    // 0.19.1 (Nathan 23 Dec 2026 22:34: "The menus should share the Team Analytics layout, I like that one"): the list has the page's whole
    // width on Player Analytics too. FM's position filter stood beside it, so that 35 names had no room and a row of buttons came instead.
    // FM's buttons stay where they are, unseen; the head's line has them for the eye and the mouse, and presses FM's.
    private static void FilterRow(P p)
    {
        if (p.Tab != "player" || p.Page == null) return;
        if (!HubHeader.Slim)
        {
            if (p.Places == null) return;
            if (p.Row?.panel != null) { p.Row.style.visibility = StyleKeyword.Null; p.Row.style.minHeight = StyleKeyword.Null; }
            p.Row = null; p.Places = null; p.PlaceNames = null; p.Grown = false; p.LayoutSig = null; p.PlaceVer = 0;
            return;
        }
        if (p.Places == null || p.Row?.panel == null || p.Places[0].panel == null)      // (FM may make its buttons again in the same row)
        {
            p.Places = null; p.Grown = false;
            var row = p.Page.Q("TabButtons", (string)null);
            if (row == null) return;
            var all = new List<SIButton>(); var names = new List<string>();
            foreach (var e in Walk(row, 0, 8))
            {
                if (!e.ClassListContains("buttongroup__button") || e.TryCast<SIButton>() is not { } b) continue;
                string text = "";
                foreach (var t in Walk(b, 0, 5)) if (t.TryCast<TextElement>()?.text is { Length: > 0 } s) { text = Dump.Plain(s); break; }
                if (text == "") return;                         // FM hasn't written them yet
                all.Add(b); names.Add(text);
            }
            if (all.Count < 2) return;
            p.Row = row; p.Places = all; p.PlaceNames = names; p.LayoutSig = null; p.PlaceVer = 0;
            if (p.Compact) { p.Compact = false; p.Strip?.RemoveFromHierarchy(); p.Panel?.RemoveFromHierarchy(); p.Strip = p.Panel = null; }
        }
        if (p.Row.style.visibility.keyword != StyleKeyword.Undefined || p.Row.style.visibility.value != Visibility.Hidden) p.Row.style.visibility = Visibility.Hidden;
        p.Place = p.Places.FindIndex(b => b.ClassListContains("buttongroup__button--active"));
    }

    // The position filter for the head's line: its names, and which is chosen
    internal static IReadOnlyList<string> Filter(string tab, out int chosen)
    {
        chosen = -1;
        if (tab == null || !ByTab.TryGetValue(tab, out var p) || p.Places == null) return null;
        chosen = p.Place;
        return p.PlaceNames;
    }

    internal static void Filter(int i)
    {
        if (!ByTab.TryGetValue("player", out var p) || p.Places == null || i < 0 || i >= p.Places.Count || p.Places[i].panel == null) return;
        p.Places[i].SimulateButtonClick(false);
        p.Place = i;
        p.Next = Time.realtimeSinceStartup + 0.3f;              // FM lights its own in a moment
    }

    private static Rect Area(P p, float now, uint ver)
    {
        var none = new Rect(0, 0, float.NaN, 0);
        if (p.Tab == Man) return new Rect(0f, 0f, p.BandHost.layout.width, p.High);
        var host = p.BandHost;
        Rect cb = host.worldBound, sb = p.Switch.worldBound, hb = p.Host.worldBound, gb = p.Grid.worldBound;
        if (float.IsNaN(cb.width) || cb.width < 10 || float.IsNaN(sb.yMin) || sb.height < 10 || float.IsNaN(hb.width) || hb.width < 10 || float.IsNaN(gb.yMin) || gb.width < 10) return none;
        float k = host.layout.width > 1 ? cb.width / host.layout.width : 1f;
        // under the tabs, never more than 30 units above the switch's top or below it, and never over the page's head
        float top = TabsBottom(p);
        top = float.IsNaN(top) ? sb.yMin + 2f * k : top + 4f * k;
        top = Mathf.Max(Mathf.Clamp(top, sb.yMin - 30f * k, sb.yMin + 2f * k), cb.yMin + 4f * k);
        float off = 0f;
        var sv = ScrollOf(p.Grid);
        if (sv != null) off = sv.scrollOffset.y * k;
        float bottom = gb.yMin + off - (HubHeader.Slim ? 14f : 6f) * k;     // the head's block ends between the list and the graphs
        float left = hb.xMin, right = hb.xMax;
        if (p.Tab == "player" && p.Places == null)
        {
            if (now >= p.RowEndAt || p.LayoutSig == null) { p.RowEndAt = now + 3f; p.RowEnd = RowEnd(p); p.RowEndVer = ver; }
            if (p.RowEnd > left && p.RowEnd < right - 200f * k) left = p.RowEnd + 16f * k;
        }
        float beside = HubKeep.Shift(p.Page) * k;                          // where it will stand
        var a = host.WorldToLocal(new Vector2(left - beside, top));
        var b = host.WorldToLocal(new Vector2(right - beside, bottom));
        return new Rect(a.x, a.y, b.x - a.x, b.y - a.y);
    }

    // The name as the list shows it: "Aerial - Defenders" is "Aerial · DEF"
    private static string Short(P p, string name)
    {
        var (topic, _, abbr) = TileOrder.SplitPos(name);
        return abbr != null && p.OnePlace ? topic : abbr != null ? topic + " · " + abbr : name;
    }

    private static void Populate(P p)
    {
        p.Body.Clear();
        p.Secs.Clear();
        p.ChipBy.Clear();
        p.Hot = null;
        foreach (var g in p.Groups)
        {
            var sec = NewSec(p, g.Name, false);
            foreach (string n in g.Items) { var c = NewChip(p, sec, Short(p, n), 0); c.Name = n; c.On = HubPicks.Has(p.Tab, n); }
        }
        if (!p.WithAll) return;
        var all = NewSec(p, AllTitle, true);
        NewChip(p, all, SelectAll, 1);
        NewChip(p, all, DeselectAll, 2);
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

    private static ScrollView ScrollOf(VisualElement e)
    {
        for (var a = e?.hierarchy.parent; a != null; a = a.hierarchy.parent)
        {
            var sv = a.TryCast<ScrollView>();
            if (sv != null) return sv;
        }
        return null;
    }

    // The widths of names that fitted, kept for the pages FM makes anew: its font is the same all session
    private static readonly Dictionary<string, float> Known = new();

    // Measured again from nothing, in the font the page has by now
    private static void Fresh(P p) { p.Widths.Clear(); p.Guessed = 0; try { Tip.Font(p.Grid, p.Compact ? p.Meas : p.Band); } catch { } }

    // The row of buttons stands: the names are measured now and then for a while, unseen, and the list comes back once they fit
    private static void Anew(P p, float now)
    {
        if (p.TryAt <= 0f || now < p.TryAt || p.Open >= 0) return;
        p.TryAt = now - p.NoRoomAt < 10f ? now + 1f : 0f;
        if (p.Meas?.panel == null || p.Groups == null || !Ready(p.M115, 11f) || !Ready(p.M105, 10.5f) || !Ready(p.MHead, HeadFont)) return;
        Fresh(p); p.WithAll = !(p.Tab == Man || HubHeader.Slim); p.Groups = HubPicks.Groups(p.Tab);
        if (MakePlan(p, p.Had.width, p.Had.height) == null || p.Guessed > 0) return;
        Note($"{p.Tab}: the names fit after all: the list in place of the row of buttons");
        foreach (var (what, wide) in p.Widths) Known[what] = wide;
        p.Meas.RemoveFromHierarchy();
        p.Compact = false; p.Strip?.RemoveFromHierarchy(); p.Panel?.RemoveFromHierarchy(); p.Strip = p.Panel = null; p.Sig = p.ListSig = null; p.Groups = null; p.TryAt = 0f;
    }

    private static string Measured(P p, Rect area)
    {
        string font = "?"; try { var rs = p.M115.resolvedStyle; font = (rs.unityFontDefinition.fontAsset?.name ?? rs.unityFont?.name ?? "no font") + $" {rs.fontSize:0.0}"; } catch { }
        return $"room {area.width:0} x {area.height:0}, {p.Widths.Count} texts {p.Widths.Values.Sum():0} wide in all, {p.Guessed} guessed, {font}, {(p.WithAll ? "with" : "without")} the select buttons";
    }

    // Text widths in FM's font as Outlier draws them (chips: regular in both states, so a chip never changes size;
    // section names: bold).
    private static float TextW(P p, string s, float font)
    {
        string key = font.ToString("0.0") + "|" + s;
        if (p.Widths.TryGetValue(key, out var w) || Known.TryGetValue(key, out w)) return p.Widths[key] = w;
        var l = font == HeadFont ? p.MHead : font < 11f ? p.M105 : p.M115;
        try { w = l.MeasureTextSize(s, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x; }
        catch { w = float.NaN; }
        if (float.IsNaN(w) || w <= 0) { p.Guessed++; w = PizzaLabels.TextW(s, font) * 1.1f; }
        w = Mathf.Ceil(w + 1f);
        p.Widths[key] = w;
        return w;
    }

    private static float ChipW(P p, string s, float font, bool snug) => (snug ? SnugL + SnugR : ChipPadL + ChipPadR) + MarkW + MarkGap + TextW(p, s, font);

    // A section's header: its name, then its count at the right edge (room for "n/n" with the widest count).
    private static float HeadW(P p, string title, int n) => TextW(p, title, HeadFont) + 12f + TextW(p, $"{n}/{n}", HeadFont);

    // The sections in band order: FM's categories, then the Select all / Deselect all box.
    private static List<(string Title, List<string> Names)> Layout(P p)
    {
        var l = new List<(string, List<string>)>();
        foreach (var g in p.Groups) l.Add((g.Name, g.Items.Select(n => Short(p, n)).ToList()));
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
        int total = p.Groups.Sum(g => g.Items.Count);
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
        var chip = new Chip { S = sec, Act = act, Name = text };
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
        var t = KeyFindings.Lbl(b, text, 11f, OnText, false);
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
        var l = KeyFindings.Lbl(box, Olr.Words(text), HeadFont, col);
        l.style.position = Position.Absolute;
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
        if (p.Tab == Man) Rooms[p.Kind] = p.High;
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
        Line(p);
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

    // ---- FM's own pop-up, copied out of sight -----------------------------------------------------------------------------

    // Made only when it is needed, and not in the moment a page opens. Then its names are read, and what is selected and not among FM's
    // pins is pinned.
    private static void Fms(P p, float now, bool on)
    {
        p.LookAt = now + 0.1f;
        bool names = p.Read || !HubPicks.Checked(p.Tab), pin = p.Due && Missing(p).Count > 0;
        if (!names && !pin) { p.Ask = p.Due = p.Now = false; return; }
        if (!on || now - p.OnAt < (p.Wait ? 0.2f : 1.2f) && !p.Now || Fade.Busy) return;
        Consts();
        if (p.Stash == null || p.Stash.panel == null)
        {
            if (_vta == null && (_loadFailed || !Load())) { NoCopy(p, "its template did not load"); return; }
            if ((p.Btn == null || p.Btn.panel == null) && p.Tab != Man) return;
            Copy(p);
            p.CopyAt = now;
            p.Boxes = null;
            return;
        }
        if (!p.Bound) { Bind(p, p.Tab, now); return; }
        if (now - p.BoundAt < 0.15f) return;                    // its switches say "on" until FM has told them otherwise
        if (p.Read || !HubPicks.Checked(p.Tab) || p.Boxes == null || p.Boxes.Values.Any(b => b.panel == null))
        {
            var groups = ReadList(p);
            if (groups == null)
            {
                if (now - p.BoundAt < 8f) return;
                if (p.Again) { NoCopy(p, $"no names in 8 s, twice ({p.Unnamed} without)"); return; }
                p.Again = true;
                Uncopy(p);
                return;
            }
            CancelPending(p, p.Tab);
            if (p.Tab == Man)
            {
                // the names say what kind of player it is, also where the page has too few graphs to tell
                bool other = HubPicks.Kind(groups.SelectMany(g => g.Items));
                if (other) HubPicks.Likewise(TileRows.Titles(Man), groups);
                else if (!HubPicks.Started(Man)) HubPicks.Listed(Man, TileRows.Titles(Man));
                if (other) TileRows.Picked(Man);
            }
            if (HubPicks.Learn(p.Tab, groups)) Note($"{p.Tab}: FM's list is another than the one kept: {groups.Sum(g => g.Items.Count)} graphs in {groups.Count} groups");
            p.Read = false;
        }
        if (p.Due) PinMissing(p);
        p.Due = p.Ask = p.Now = false;
    }

    // Selected, and not in FM's list for this page
    private static List<string> Missing(P p) => HubPicks.Started(p.Tab) ? Names(p).Where(n => HubPicks.Has(p.Tab, n) && !TileRows.Has(p.Tab, n)).ToList() : new();

    // FM's own switch of each goes on. One that is on already is pinned: FM has nothing to show for it, or the position filter leaves it out.
    private static void PinMissing(P p)
    {
        var off = Missing(p).Where(n => p.Boxes.TryGetValue(HubPicks.Norm(n), out var b) && !Val(b)).ToList();
        if (off.Count == 0) return;
        // with nothing pinned FM shows a set of its own, which the first pin replaces: what is selected of that is pinned along
        int asked = 0;
        foreach (string n in Names(p))
        {
            if (!HubPicks.Has(p.Tab, n) || !p.Boxes.TryGetValue(HubPicks.Norm(n), out var b) || Val(b)) continue;
            TileRows.Pin(p.Tab, n);
            try { b.SimulateCheckboxClick(); } catch { }
            if (!Val(b)) try { b.value = true; } catch { }      // it stands in a closed list: the value raises the event FM listens to
            asked++;
        }
        Note($"{p.Tab}: {asked} pinned with FM's own switches, among them '{off[0]}'");
    }

    private static bool Val(SICheckBox cb) { try { return cb.value; } catch { return false; } }

    private static void NoCopy(P p, string why)
    {
        p.NoCopy = true;
        Uncopy(p);
        // a tick without a graph says something that isn't so
        var gone = p.Due ? Missing(p) : new List<string>();
        Note($"{p.Tab}: FM's own list could not be read: {why}{(gone.Count > 0 ? $"; {gone.Count} it doesn't hand over are not selected" : "")}");
        if (gone.Count > 0 && p.Tab != Man) HubPicks.Set(p.Tab, gone, false);    // a player's own page: the selection is everyone's of their kind
    }

    private static void Uncopy(P p)
    {
        try { p.Holder?.RemoveFromHierarchy(); } catch { }
        p.Holder = p.Stash = p.Content = null;
        p.Root = null; p.Boxes = null;
        p.Bound = false;
    }

    // Its groups with their names, and the switch of each; null: not all there yet.
    private static List<HubPicks.Group> ReadList(P p)
    {
        var list = new List<HubPicks.Group>();
        var boxes = new Dictionary<string, SICheckBox>();
        p.Unnamed = p.FromShown = p.FromRaw = 0;
        foreach (var g in Walk(p.Content, 0, 24).Where(e => e.TryCast<SICheckBoxGroup>() != null && e.resolvedStyle.display != DisplayStyle.None).ToList())
        {
            var group = new HubPicks.Group { Name = GroupName(p, g) };
            if (group.Name == null) p.Unnamed++;
            foreach (var cb in Switches(g))
            {
                string n = RowName(p, cb, g);
                if (n == null) { p.Unnamed++; continue; }
                group.Items.Add(n);
                boxes[HubPicks.Norm(n)] = cb;
            }
            list.Add(group);
        }
        if (p.Unnamed > 0 || boxes.Count == 0) return null;
        p.Boxes = boxes;
        return list;
    }

    // const.True / const.False as FM values, for IsTeamVisuals when the block doesn't pass it, and const.NullRef: FM's team block hands its
    // pop-up that as the player, and the pop-up shows the team's list only once it is there.
    private static TypedValue _true, _false, _nullRef;
    private static bool _askedConsts;
    private static readonly Regex Tags = new("<[^>]*>", RegexOptions.Compiled);

    private static bool FindButton(P p)
    {
        int up = 0;
        for (var a = p.Grid.hierarchy.parent; a != null && up < 8; a = a.hierarchy.parent, up++)
        {
            for (int i = 0; i < a.hierarchy.childCount; i++)
            {
                var c = a.hierarchy[i];
                if (c == null || IsAncestor(c, p.Grid) || (c.name ?? "").StartsWith("olr", StringComparison.OrdinalIgnoreCase)) continue;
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
        p.Cancelled = false;
    }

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
        bool teamTab = tab == "team", man = tab == Man;
        var from = man ? p.Grid : p.Btn;                        // what FM's button is told, the graphs are told too
        var team = Fm.Context(from, "pinTargetHandlerTeam", out var wt, true);
        if (team == null && man) { team = NullPlayer(p, now, out wt); if (wt == null) return; }     // never the club: its own pins would change
        if (team == null) { team = Fm.Context(p.Btn, "team", out wt, true); if (team != null) wt += " as 'team'"; }
        var player = Fm.Context(from, "pinTargetHandlerPlayer", out var wp, true) ?? (man ? Fm.Context(from, "player", out wp, true) : null);
        if (player == null && !man)
        {
            player = NullPlayer(p, now, out wp);
            if (wp == null) return;   // FM's const.NullRef is on its way
        }
        var isTeam = Fm.Context(from, "IsTeamVisuals", out _, true) ?? (teamTab ? _true : _false);
        if (isTeam == null && now - p.CopyAt < 1.5f) return;   // FM's const.True / const.False are on their way
        if (team == null || player == null)
        {
            // FM binds the block a frame or two later
            if (now - p.CopyAt > 8f) NoCopy(p, $"{tab}: no {(team == null ? "team" : "player")} handler near FM's button in 8 s; FM's button kept");
            return;
        }
        // The view the copy's key hangs under: the Data Hub screen's (outside the tab pages, with the copy), else the
        // block's (0.7.64), the button's or the grid's.
        Bindings.Key view = default;
        string vfrom = null;
        var views = p.OutsidePages
            ? new[] { (p.BandHost, man ? "player's page" : "Data Hub screen, outside the tab pages"), (p.Host, "block"), (p.Btn, "button"), (p.Grid, "grid") }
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
             $"player handler from {wp}, IsTeamVisuals {(isTeam == null ? "unset" : "set")})");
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

    // ---- narrow screens: one button per group, its graphs in a drop-down ---------------------------------------------------

    private static void Strip(P p)
    {
        if (p.Btn == null || p.Btn.panel == null) return;
        if (p.Strip == null || p.Strip.panel == null) BuildStrip(p);
        PlaceStrip(p);
        var groups = HubPicks.Groups(p.Tab);
        string sig = $"{p.Open}|{HubPicks.Version}";
        if (sig != p.Sig)
        {
            p.Sig = sig;
            p.Chips.Clear();
            for (int i = 0; i < groups.Count; i++)
            {
                int gi = i;
                var b = KeyFindings.ChipButton(p.Chips, $"{groups[i].Name}   {groups[i].Items.Count(n => HubPicks.Has(p.Tab, n))}/{groups[i].Items.Count}", p.Open == i, () =>
                {
                    if (p.Open == gi) CloseStrip(p);
                    else { p.Open = gi; PlaceStrip(p); }
                    p.Sig = null;
                    p.Next = 0;
                }, p.Keep);
                b.style.height = 26; b.style.fontSize = 12f; b.style.paddingLeft = 12; b.style.paddingRight = 12; b.style.marginLeft = 6;
            }
        }
        if (p.Open < 0 || p.Open >= groups.Count) return;
        p.Panel.style.display = DisplayStyle.Flex;
        if (p.ListSig == sig) return;
        p.ListSig = sig;
        p.List.Clear();
        var g = groups[p.Open];
        p.Title.text = $"{g.Name.ToUpperInvariant()}  ·  {g.Items.Count(n => HubPicks.Has(p.Tab, n))} of {g.Items.Count} selected";
        foreach (string name in g.Items)
        {
            bool v = HubPicks.Has(p.Tab, name);
            var t = KeyFindings.ChipButton(p.List, Short(p, name), v, () => { Press(p, new[] { name }, !v, $"'{name}'"); p.Next = 0; }, p.Keep);
            t.style.width = 300; t.style.height = 30; t.style.marginLeft = 0; t.style.marginRight = 8; t.style.marginBottom = 8;
            t.style.unityTextAlign = TextAnchor.MiddleLeft; t.style.paddingLeft = 12; t.style.fontSize = 12f;
        }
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
        var cap = KeyFindings.HeadLbl(strip, "VISUALS");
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
        ps.backgroundColor = KeyFindings.Hex(Olr.Well);
        KeyFindings.Border(panel, 1, KeyFindings.Hex(Olr.Edge));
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

    // ---- giving up ----------------------------------------------------------------------------------------------------------

    private static void Fail(P p, string why)
    {
        p.Failed = true;
        if (p.Tab == Man && !HubPicks.ManOff) { HubPicks.ManOff = true; TileRows.Picked(Man); }      // FM's button is the way to choose again: all it lists is shown
        Note($"{p.Tab}: {why}; FM's own button is back");
        RemoveAll(p, true);
    }

    private static void RemoveAll(P p, bool button)
    {
        try { if (p.Band != null) { Fade.Cancel(p.Band); p.Band.RemoveFromHierarchy(); } p.Meas?.RemoveFromHierarchy(); } catch { }
        try { p.Strip?.RemoveFromHierarchy(); p.Panel?.RemoveFromHierarchy(); } catch { }
        Uncopy(p);
        try { if (button && p.Btn?.panel != null) p.Btn.style.visibility = StyleKeyword.Null; } catch { }
        try { if (button && p.BtnBox?.panel != null) { p.BtnBox.style.position = StyleKeyword.Null; p.BtnBox.style.right = StyleKeyword.Null; } } catch { }
        try { if (button && p.Tab == Man && p.BandHost?.panel != null) { p.BandHost.style.height = 0f; p.BandHost.style.marginBottom = 0f; p.BandHost.style.borderBottomWidth = 0f; p.Line?.Clear(); } } catch { }
        try { if (button && p.Row?.panel != null) { p.Row.style.visibility = StyleKeyword.Null; p.Row.style.minHeight = StyleKeyword.Null; } } catch { }
        p.Band = null;
        p.BandReady = p.BandShown = false;
        p.Secs.Clear(); p.ChipBy.Clear();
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
