using System;
using System.Collections.Generic;
using System.Linq;
using FM.UI;
using SI.Bindable;
using SI.Bindable.Events;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;
using Panel = SI.Bindable.Panel;

namespace Outlier;

// After 0.39.1 (Nathan 26 Dec 2026, on 0.39.1: "Have every screen react how Messages>Home feels. Have it feel like home>messages if that's not possible."): a page that
// was seen before is there at once. After 0.40 (on 0.40: "FM screens are all notably slower than outlier screens. They should all feel like outlier screens.", and of
// the list on the left: "Better, but it only remembers the most recently used screen."): every page of FM's, however it is opened, and as it was left.
//
// Messages to Home is at once because Home never went away. FM makes every other page anew at each visit: 0.09 to 0.2 s until it has it and one frame of 0.05 to 0.27 s in
// which it fills it, so 0.17 s for Messages and 0.3 to 0.55 s for Squad, Tactics, Fixtures and Competitions (his log). That can't be made shorter from outside, and
// a page FM has closed can't be kept (its own navigation, the news and Continue let go of it then). So what is kept is a picture of it, as it was last seen: it comes
// in as the page is asked for, FM makes the page under it, and once that is there whole the picture fades away over it.
//  * The picture is copied out of FM's own (PageShot; 0.40 had none, for a reason told there).
//  * Taken in the press that leaves a page, as it is then; and before that once it stands still and as the mouse comes to the list, for where something lies over it then.
//  * Which page it is: FM's number of it and what FM was asked to show in it, a club, a player, a league (MarkPages.Asks). FM is asked for every page the same way, by the
//    list, the tabs along the top and the links on a page (PanelManager.OnOpenPanelEvent, HomeTurn's hook), and knows its own again on the way back
//    (PanelHistoryManager). What a page is about can't always be told; then there is no picture of it, but for the rows of the list: those are your own club's.
//  * From the list it comes as the mouse goes down. Before Back FM waits 0.2 s; it comes at once there too.
//  * The page under it is put back to the tab and the place in its lists it was left at (PageLeft).
//  * Home, Tactics, Training and Recruitment that stand open under another page need none (HomeTurn). Messages has none: its news moves on from visit to visit.
//  * As many as the graphics card has room for (PagePictureRule.Room). All of them go when another save is loaded, the colours or the size of the screen change, or a
//    match begins and the card isn't ample.
// While it is up no click reaches the page under it. Whatever fails, the pages come as without this. [Views] PagePictures. Log: "pagepicture:".
internal static class PagePicture
{
    private const string Part = "pagepicture", Home = "PortalScreen", HomeRow = "PortalButton", Messages = "PortalMessagesTool";
    private const uint HomeUid = 989379584;
    private const float LookEvery = 0.1f, Inner = 0.4f;     // Inner: parts of the page that still come on by themselves are waited for this long
    private const float Straight = 0.25f;                   // what FM is asked for so soon after a press on the list comes of that press
    // what lies over the pages, by FM's names of its layers
    internal static readonly string[] Over = { "Menu", "Card", "CardBody", "ModalDialog", "LoadingScreen", "ProcessingCard", "ProfanityLoadingScreen" };
    // and pages that are talks or go with the game: never a picture of them (PageStay leaves them alone too)
    private static readonly string[] Not = { Messages, "Match", "OnThePitch", "Preferences", "Press", "Talk", "Interview", "Meeting", "Loading", "Highlights", "TeamSelection", "Penalty", "GameCreation", "FMMenu", "Online",
        "Store", "Negotiation", "TransferOffer", "TradeOffer" };

    private sealed class Pic
    {
        public string Key, Name; public uint Uid; public RenderTexture Of; public (int X, int Y, int W, int H) At; public int ScreenW, ScreenH, Colours; public float Taken, Used;
        public byte[] Was; public PageLeft Left; public int Day;
    }
    // One of FM's pages that are open. Key: what tells it from every other, null: not known, no picture
    private sealed class Page { public string Key, Name; public uint Uid, Number; public bool Asked; public float Since; }

    private static readonly List<Pic> Pics = new();
    private static readonly PagePictureRule Rule = new();
    private static readonly VisualElement[] Panes = new VisualElement[2];       // the one that is up, and one it came over
    private static readonly Dictionary<IntPtr, Page> Open = new();
    private static readonly Dictionary<uint, string> Known = new();              // by FM's number for one opening of a page, which it keeps for Back
    private static readonly Dictionary<string, string> RowKey = new();           // what a row of the list opened
    private static readonly List<(uint Uid, string Key, float At)> Asks = new();
    private static VisualElement _root; private static VisualElement[] _layers = Array.Empty<VisualElement>();
    private static Pic _up;
    private static bool _broken, _in, _comes, _over, _tabbed, _left;      // _comes: the mouse has come to the list, and nothing was taken for that yet; _over: something lay over the pages already
    private static string _row = "", _unlike = "";
    private static float _rowAt = -100f, _pressed = -100f, _openedAt = -200f, _there, _look, _still, _fresh = -1f, _long, _by, _tookAt = -100f, _backAt = -100f, _seen, _putAt;
    private static IntPtr _top, _new; private static int _frames, _stood, _notes, _takes, _asked, _put, _room, _memory, _steps, _backTo, _faults, _day; private static bool _went;

    internal static void Note(string s) { if (_notes++ < 300) Out.Line($"{Part}: {s}"); }
    private static bool On => !_broken && Settings.On("PagePictures") && !Settings.PartOff(Part);
    private static bool Resting => Closing.Gone || MatchMode.Live || League.BeforeCareer || ContinueCard.On || !Fade.HoldsPages;
    private static float Now => Time.realtimeSinceStartup;

    // A page FM shows now needn't fade in: it lies under its picture
    internal static bool Covers => _up != null && Rule.Shields;
    internal static bool Moving => _up != null;
    // On its way out, for the log: that is to go evenly
    internal static bool Even => _up != null && Rule.At == PagePictureRule.Is.Leaves;

    // ---- a page is asked for ---------------------------------------------------------------------------------------------------------------------

    // Rail: the mouse goes down on a row of the list, before FM hears of it
    internal static void Press(string row)
    {
        if (_broken) return;
        try
        {
            float now = Now; var was = _up; _row = row; _rowAt = now;
            if (!On || Resting || !Layers()) { if (was != null) Rule.Go("another row was pressed"); return; }
            string key = row == HomeRow ? Row(row) : RowKey.TryGetValue(row, out var k) ? k : null;
            if (was != null && was.Key == key) return;                    // pressed again: it is on its way
            var top = Top();
            if (was == null && top != null && key != null && Of(top)?.Key == key) return;      // it is open: nothing comes of it
            Leave(top, now);
            var pic = Kept(key);
            if (pic == null || top == null || HomeTurn.Stands(row) || Windows()) { if (was != null) Rule.Go("another row was pressed"); return; }
            Show(pic, now, PagePictureRule.In);
        }
        catch (Exception x) { Fail(x); }
    }

    // HomeTurn, for everything FM is asked to open, just before it does: a row of the list, a tab along the top, a name on a page, a card
    internal static void Asked(OpenPanelEvent e)
    {
        if (_broken) return;
        try
        {
            if (!On || Resting) return;
            uint uid = MarkPages.Uid(e.PanelID?.AssetGUID); if (uid == 0) return;                                  // no full page
            float now = Now; string key = null, why = null;
            try { key = MarkPages.Asks(uid, e.Arguments); } catch (Exception x) { why = Hover.FirstLine(x.Message); }      // that page as FM opens it, the others as ever
            if (key != null && !string.IsNullOrEmpty(e.Anchor)) key += " at " + e.Anchor;
            if (key == HomeUid.ToString()) key = Row(HomeRow);
            if (Asks.Count > 8) Asks.RemoveAt(0);
            Asks.Add((uid, key, now));
            if (_asked++ < 60) Note($"FM is asked for {key ?? $"{uid}, for something that can't be told ({why ?? Given(e)})"}");
            if (e.RebindMethod == RebindMethod.MaintainPanel || !Layers()) return;                                // it stands open, nothing is made
            if (_up != null && _up.Uid == uid && (key == null || _up.Key == key || _up.Key == Row(_row))) return;
            bool row = now - _rowAt < Straight; if (row && _up != null && _up.Uid != uid) return;                  // one row may ask for its main page and then for the first in it
            var top = Top();
            if (top == null || key != null && _up == null && Of(top)?.Key == key) return;
            Leave(top, now);
            if (e.CheckForExistingOpenedPanel && ManualSingleton<PanelManager>.Instance.IsOpenOrOpening(e.PanelID)) return;
            var pic = Kept(key);
            if (pic == null) { if (_up != null) Rule.Go("another page was asked for"); return; }
            Show(pic, now, PagePictureRule.Soon);
        }
        catch (Exception x) { Fail(x); }
    }
    private static string Given(OpenPanelEvent e)
    {
        try { var a = e.Arguments; var o = new List<string>(); for (int i = 0; a != null && i < a.Count && i < 8; i++) o.Add($"{a[i]?.name} {a[i]?.method}"); return o.Count == 0 ? "with nothing" : string.Join(", ", o); }
        catch { return "?"; }
    }

    // FM goes to a page of its history: seen in its wait before that (Tick), or as it does it (BackTo's hook)
    internal static void Returns(PanelHistoryManager history, int at)
    {
        if (_broken) return;
        try
        {
            float now = Now; if (!On || Resting || at == _backTo && now - _backAt < 1f || !Layers()) return;
            _backAt = now; _backTo = at;
            var (uid, number, open) = MarkPages.Entry(history, at);
            var top = Top(); if (uid == 0 || top == null) return;
            Leave(top, now);
            string key = !open && number != 0 && Known.TryGetValue(number, out var k) ? k : null; if (key != null && _up?.Key == key) return;
            var pic = key == null || _up == null && Of(top)?.Key == key ? null : Kept(key);
            if (pic != null) Show(pic, now, PagePictureRule.In); else if (_up != null) Rule.Go("another page was gone back to");
        }
        catch (Exception x) { Fail(x); }
    }

    private static string Row(string row) => "row " + row;
    private static Page Of(VisualElement page)
    {
        if (page == null || Open.TryGetValue(page.Pointer, out var o) && o.Name == page.name) return page == null ? null : Open[page.Pointer];
        if (page.TryCast<Panel>() is not { } panel) return null;
        // open since before this looked, or in the place of one that is gone
        uint number = panel.Identifier; string key = page.name == Home ? Row(HomeRow) : number != 0 && Known.TryGetValue(number, out var was) ? was : null;
        return Open[page.Pointer] = new Page { Key = key, Name = page.name ?? "", Uid = panel.PanelID?.ID ?? 0, Number = number, Asked = key != null, Since = Now };
    }
    private static Pic Kept(string key)
    {
        if (key == null || Pics.Find(p => p.Key == key) is not { } pic) return null;
        if (Fits(pic)) return pic;
        Free(pic); return null;
    }

    // The page that is left, as it is now: what is on the screen in this moment is the last thing that was seen of it
    private static void Leave(VisualElement top, float now)
    {
        if (now - _tookAt < 0.3f) return;
        if (_up != null || !Rail.Beside || Of(top) is not { Key: not null } page || PageStay.Moving || HomeTurn.Holds || Fade.Busy || now - page.Since < 0.25f || Covered()) return;
        Take(page, top, now);
    }

    private static void Show(Pic pic, float now, float comes)
    {
        if (Panes[0] == null || _root.Pointer != Panes[0].hierarchy.parent?.Pointer)
            for (int i = 0; i < 2; i++) { Panes[i]?.RemoveFromHierarchy(); Panes[i] = Pane(); }
        // over the pages, under FM's cards and windows
        int at = 0; foreach (var l in _layers) at = Math.Max(at, _root.hierarchy.IndexOf(l) + 1);
        if (_up != null) { (Panes[0], Panes[1]) = (Panes[1], Panes[0]); if (Panes[1].style.opacity.value < 1f) Panes[1].style.opacity = Rule.Alpha; } else Hide(Panes[1]);
        var e = Panes[0]; e.RemoveFromHierarchy(); Panes[1].RemoveFromHierarchy();
        at = Math.Min(at, _root.hierarchy.childCount);
        _root.hierarchy.Insert(at, Panes[1]); _root.hierarchy.Insert(at + 1, e);
        float k = PageShot.Dots(_root); var r = _root.worldBound; var s = e.style;
        s.left = pic.At.X / k - r.x; s.top = pic.At.Y / k - r.y; s.width = pic.At.W / k; s.height = pic.At.H / k;
        s.backgroundImage = new StyleBackground(Background.FromRenderTexture(pic.Of)); Rule.Begin(comes); s.opacity = Display.Pace <= 0f ? 1f : Rule.Alpha; s.display = DisplayStyle.Flex; e.pickingMode = PickingMode.Position;
        _up = pic; pic.Used = _pressed = now; _there = _by = _long = _seen = _putAt = 0f; _frames = _stood = _put = 0; _new = IntPtr.Zero; _tabbed = _left = false; _over = Windows();
        pic.Left?.Ahead();
        Beat.Wake();
    }

    private static VisualElement Pane()
    {
        var e = new VisualElement { name = "olr-page-picture", pickingMode = PickingMode.Ignore }; var s = e.style;
        s.position = Position.Absolute; s.display = DisplayStyle.None; s.opacity = 0f;
        s.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100)); s.backgroundRepeat = new BackgroundRepeat(Repeat.NoRepeat, Repeat.NoRepeat);
        _root.hierarchy.Add(e);
        return e;
    }
    private static void Hide(VisualElement e)
    {
        if (e == null) return;
        e.style.display = DisplayStyle.None; e.style.opacity = 0f; e.style.backgroundImage = new StyleBackground(StyleKeyword.None); e.pickingMode = PickingMode.Ignore;
    }

    // Fade, for every page FM announces
    internal static void Opened(VisualElement element)
    {
        if (_broken || element == null) return;
        try
        {
            if (Pics.Count > 0 && element.name?.Contains("Preferences") == true) { Clear("Preferences was opened"); return; }
            int up = 0; VisualElement page = null;
            for (var a = element; a != null && up < 6; page = a, a = a.hierarchy.parent, up++)
            {
                if (a.name is not ("MenuBody" or "ReportBody" or "Report")) continue;
                if (page?.TryCast<Panel>() is { } panel) Came(page, panel);
                return;
            }
        }
        catch (Exception x) { Fail(x); }
    }

    private static void Came(VisualElement page, Panel panel)
    {
        float now = Now; string name = page.name ?? ""; uint uid = panel.PanelID?.ID ?? 0, number = panel.Identifier; string key = null; bool asked = false;
        if (number != 0 && Known.TryGetValue(number, out var was)) { key = was; asked = true; }          // FM has gone back to it
        for (int i = Asks.Count - 1; i >= 0 && !asked; i--)
            if (Asks[i].Uid == uid && now - Asks[i].At < 6f && MarkPages.Agrees(panel.Key, uid, Asks[i].Key)) { key = Asks[i].Key; asked = true; Asks.RemoveAt(i); }
        // The row's own page, by its name: quickly through the list, the page of one row comes after the next was pressed
        bool row = now - _rowAt < 3f && _row != "" && PagePictureRule.RowOf(name) == _row;
        if (PagePictureRule.Anyones(name, key)) key = null;
        if (name == Home) key = Row(HomeRow); else if (row) key ??= Row(_row);
        foreach (string n in Not) if (name.Contains(n)) key = null;
        if (row && key != null) RowKey[_row] = key;
        if (Known.Count > 300) Known.Clear(); if (key != null && number != 0) Known[number] = key;
        if (Open.Count > 60) Open.Clear();
        Open[page.Pointer] = new Page { Key = key, Name = name, Uid = uid, Number = number, Asked = asked || row, Since = now };
        if (_up == null || now - _pressed > 3f) return;
        if (name == _up.Name && (key == null || key == _up.Key)) { _openedAt = now; _new = page.Pointer; }
        else if (_openedAt < _pressed) { _openedAt = now; Unlike($"{_up.Key} was asked for, #{name} came ({key ?? "?"})"); }
    }

    // ---- in every frame while one is up ----------------------------------------------------------------------------------------------------------

    public static void Between()
    {
        if (_up == null) return;
        try
        {
            float dt = Time.unscaledDeltaTime, now = Now;
            _frames++; if (_frames > 1 && dt > _long) { _long = dt; _by = now; }
            if (_root?.panel == null || ContinueCard.On || MatchMode.Live) Rule.Go("the game went on");
            else if (!_over && _openedAt < _pressed && _frames % 6 == 0 && Windows()) Rule.Go("FM asks something first");
            var (whole, other) = Whole(now);
            if (whole && _there <= 0f) _there = now;
            Rule.Look(dt, _openedAt > _pressed, other, whole, Display.Pace);
            if (Rule.At == PagePictureRule.Is.Off) { Told(now); Down(); return; }
            Panes[0].style.opacity = Rule.Alpha;
            if (Rule.At != PagePictureRule.Is.Comes && Panes[1].style.display.value != DisplayStyle.None) Hide(Panes[1]);
            if (!Rule.Shields && Panes[0].pickingMode != PickingMode.Ignore) Panes[0].pickingMode = PickingMode.Ignore;
            if (Rule.At == PagePictureRule.Is.Stays && ++_stood == 3 && !PageShot.Proven) Prove();
        }
        catch (Exception x) { Fail(x); }
    }

    // It has been up whole for two frames: FM's screen is to look as it did
    private static void Prove()
    {
        if (_up.Was == null || PageShot.Screen(_root) is not { } screen || screen.width != _up.ScreenW || screen.height != _up.ScreenH || Tip.Up || Fade.Floats || Windows()) return;
        if (PageShot.Shown(screen, _up.At, _up.Was)) { foreach (var p in Pics) p.Was = null; return; }
        Clear("they don't look right");
        if (PageShot.Off != null) { _broken = true; Note("off for this session: " + PageShot.Off); }
    }

    // Is the page FM was asked for there, all of it, and as it was left? Or another one in its place
    private static (bool Whole, bool Other) Whole(float now)
    {
        if (_openedAt < _pressed || Top() is not { } top || Fade.Seen(top) < 1f) { _seen = 0f; return default; }
        if (top.Pointer != _new) { _seen = 0f; return (false, now - _openedAt >= PagePictureRule.Else); }      // for a while it is the page that is left
        if (top.name == Home && !HomeSite.There) { _seen = 0f; return default; }
        if (_seen <= 0f) _seen = now;
        if (_put == 0)
        {
            _put = 1; _putAt = now;
            try { _tabbed = _up.Left?.PutTab(top) == true; } catch (Exception x) { _put = 2; Unlike("the page's tab stays as FM has it: " + Hover.FirstLine(x.Message)); }
        }
        bool there = now - _seen >= Inner || !PageStay.Moving && !HomeTurn.Holds && !Fade.Under(top);
        if (!there || _tabbed && now - _putAt < 0.15f) return default;
        if (_put == 1)
        {
            if (_up.Left is not { Any: true } left) { _put = 2; return (true, false); }
            if (_frames % 3 != 0) return default;
            bool all; try { all = left.TabThere && (Moves(_up) || left.PutLists(top)); } catch (Exception x) { all = true; Unlike("the page's lists stay as FM has them: " + Hover.FirstLine(x.Message)); }
            if (!all && now - _seen < 0.6f) return default;
            _put = 2; _putAt = now; _left = all; return default;
        }
        return (now - _putAt >= 0.05f, false);
    }

    // FM opens the fixtures at the next one: once the game has gone on, that is another one than it was
    private static bool Moves(Pic p) => p.Day != _day && p.Name.StartsWith("Calendar", StringComparison.Ordinal);

    private static void Told(float now)
    {
        string Ms(float at) => at <= 0f ? "never" : $"{(at - _pressed) * 1000:0} ms";
        Note($"{_up.Key}: up at once, #{_up.Name} whole under it after {Ms(_there)}{(_up.Left is { Any: true } l ? $" ({l.Said}: {(_left ? "as it was left" : "not all of it put back")})" : "")}, gone after {(now - _pressed) * 1000:0} ms and {_frames} frames; longest frame {_long * 1000:0} ms, ended at {Ms(_by)}{(Rule.Why == "" ? "" : $" ({Rule.Why})")}");
    }

    private static void Down() { _up = null; Rule.End(); _still = Now; Hide(Panes[0]); Hide(Panes[1]); }

    // ---- taking one ------------------------------------------------------------------------------------------------------------------------------

    // Once a beat, and what it looks at ten times a second
    public static void Tick(float now)
    {
        if (_broken) return;
        try
        {
            bool goes = ContinueCard.On || MatchMode.Live; if (goes && !_went) _day++; _went = goes;
            // Back and Forward: FM counts the steps and waits 0.2 s for more of them
            if (Rail.History is { Of: { } h, At: var here } && h.m_movementCount is var steps && steps != _steps) { _steps = steps; if (steps != 0) Returns(h, here + steps); }
            if (_up != null || now < _look) return;
            _look = now + LookEvery;
            if (MatchMode.Live) { if (_memory < PagePictureRule.Ample) Clear("a match"); return; }
            bool list = Rail.MouseIn;
            if (list && !_in) _comes = true; else if (!list) _comes = false;
            _in = list;
            if (!On || Resting || !Rail.Beside || !Layers() || PageStay.Moving || HomeTurn.Holds || Fade.Busy || Probe.Fading) { _still = now; return; }
            var top = Top();
            if (top == null) { _still = now; return; }
            if (top.Pointer != _top) { _top = top.Pointer; _still = now; _fresh = -1f; _comes = false; return; }
            if (Of(top) is not { } page || !PagePictureRule.Due(now - _still, _fresh < 0f ? -1f : now - _fresh, _comes)) return;
            if (page.Key == null && !page.Asked) Look(page);
            if (page.Key == null || Covered()) return;
            _comes = false; _fresh = now;
            Take(page, top, now);
        }
        catch (Exception x) { Fail(x); }
    }

    // A page that came without being asked for as all others are, out of a bookmark: by what FM has noted of it for its Back button
    private static void Look(Page page)
    {
        page.Asked = true;
        foreach (string n in Not) if (page.Name.Contains(n)) return;
        try { page.Key = MarkPages.Held(Rail.History.Of, Rail.History.At, page.Uid, page.Number); } catch (Exception x) { Unlike("FM's history can't be read: " + Hover.FirstLine(x.Message)); }
        if (page.Key != null) Known[page.Number] = page.Key;
        if (_asked++ < 60) Note($"#{page.Name} came by itself: {page.Key ?? "what it is about can't be told"}");
    }

    private static void Take(Page page, VisualElement element, float now)
    {
        if (PageShot.Screen(_root) is not { } screen) { Unlike("FM's picture of its screens isn't there"); return; }
        int w = screen.width, h = screen.height; var a = Rail.Pages; var d = PagePictureRule.Dots(a.x, a.y, a.width, a.height, PageShot.Dots(_root), w, h);
        if (d.W == 0) { Unlike($"the pages have no size: {a.width:0} x {a.height:0}"); return; }
        // The arrows beside a name put the next player or club on the same page
        if (element.TryCast<Panel>() is { } panel && !MarkPages.Agrees(panel.Key, page.Uid, page.Key))
        {
            string key = MarkPages.Held(Rail.History.Of, Rail.History.At, page.Uid, page.Number);
            page.Key = MarkPages.Agrees(panel.Key, page.Uid, key) ? key : null;
            if (page.Key == null) { Known.Remove(page.Number); return; }
            Known[page.Number] = page.Key;
        }
        if (!PageShot.Proven) BlackBox.Made("pagepicture");          // once they are, a crash after one is something else's
        var pic = Kept(page.Key);
        if (pic == null)
        {
            if (_memory == 0) { _memory = Math.Max(1, SystemInfo.graphicsMemorySize); _room = PagePictureRule.Room(_memory, d.W, d.H); Note($"room for {_room} pages of {d.W} x {d.H}, {_room * (long)d.W * d.H * 4 / 1048576} of the card's {_memory} MB"); }
            while (Pics.Count >= _room) Free(Pics.OrderBy(p => Math.Max(p.Used, p.Taken)).First());
            pic = new Pic { Key = page.Key, Uid = page.Uid, At = d, ScreenW = w, ScreenH = h, Colours = Theme.Version, Of = PageShot.Make(_root, screen, d.W, d.H) };
            Pics.Add(pic);
        }
        float began = Now;
        pic.Was = PageShot.Take(screen, d, pic.Of); pic.Name = page.Name; pic.Day = _day; pic.Taken = _tookAt = now;
        if (PageShot.Off is { } why) { _broken = true; Clear("no good"); Note("off for this session: " + why); return; }
        try { pic.Left = PageLeft.Of(element); } catch (Exception x) { pic.Left = null; Unlike("how a page was left can't be read: " + Hover.FirstLine(x.Message)); }
        if (pic.Left?.Strays(page.Key) == true) { Free(pic); return; }
        if (_takes++ < 40) Note($"{page.Key}: a picture of #{page.Name}{(pic.Left is { Any: true } l ? $" ({l.Said})" : "")} in {(Now - began) * 1000:0.0} ms; {Pics.Count} kept");
    }

    // ---- what is on the screen -------------------------------------------------------------------------------------------------------------------

    private static bool Layers()
    {
        var root = Rail.Holder; if (root == null) return false;
        if (_root != null && _root.Pointer == root.Pointer && _layers.Length > 0 && _layers[0].panel != null) return true;
        if (_up != null) Down();
        _root = root; Open.Clear(); _top = IntPtr.Zero;
        _layers = new[] { "MenuBody", "ReportBody", "Report" }.Select(n => root.Q(n, (string)null)).Where(e => e != null && e.hierarchy.parent?.Pointer == root.Pointer).ToArray();
        if (_layers.Length == 0) Unlike("FM's layers were not found");
        return _layers.Length > 0;
    }

    // The uppermost page
    private static VisualElement Top()
    {
        for (int l = _layers.Length - 1; l >= 0; l--)
            for (int i = _layers[l].hierarchy.childCount - 1; i >= 0; i--)
                if (_layers[l].hierarchy[i] is { } e && e.TryCast<Panel>() != null && ClubStage.Showing(e)) return e;
        return null;
    }

    // Something lies over the pages: a tooltip, a menu, a card, a window. It would be in the picture
    private static bool Covered() => Tip.Up || Fade.Floats || Hover.Moving || Windows();
    private static bool Windows()
    {
        for (int i = _root.hierarchy.childCount - 1; i >= 0; i--)
        {
            if (_root.hierarchy[i] is not { } l || Array.IndexOf(Over, l.name) < 0) continue;
            for (int n = l.hierarchy.childCount - 1; n >= 0; n--) if (l.hierarchy[n] is { } e && e.TryCast<Panel>() != null && ClubStage.Showing(e)) return true;
        }
        return false;
    }

    private static bool Fits(Pic p)
    {
        if (!Rail.Beside || p.Of == null || !p.Of.IsCreated() || p.Colours != Theme.Version || PageShot.Screen(_root) is not { } screen || p.ScreenW != screen.width || p.ScreenH != screen.height) return false;
        var a = Rail.Pages; return PagePictureRule.Dots(a.x, a.y, a.width, a.height, PageShot.Dots(_root), p.ScreenW, p.ScreenH) == p.At;
    }

    private static void Unlike(string s) { if (_unlike != s) { _unlike = s; Note(s); } }
    private static void Free(Pic p) { Pics.Remove(p); if (p.Of != null) { p.Of.Release(); UnityEngine.Object.Destroy(p.Of); p.Of = null; } }
    // Their rows in Preferences may have changed how every page looks
    internal static void Clear(string why)
    {
        if (_up != null) Down();
        if (Pics.Count == 0) return;
        Note($"{Pics.Count} let go: {why}");
        while (Pics.Count > 0) Free(Pics[^1]);
    }

    public static void NewSave()
    {
        try { Clear("another save"); } catch { }
        Open.Clear(); Known.Clear(); RowKey.Clear(); Asks.Clear(); _pressed = _rowAt = _tookAt = _backAt = -100f; _steps = 0; _row = ""; _top = IntPtr.Zero; _fresh = -1f;
    }

    // Whatever failed, nothing of it stays on the screen. Off for the session only after the fourth time: 0.40 had none at all, for one thing it didn't expect
    private static void Fail(Exception x)
    {
        _broken = ++_faults > 3;
        try { Down(); } catch { }
        if (_broken) try { Clear("a fault"); } catch { }
        for (int i = 0; i < 2; i++) { try { Panes[i]?.RemoveFromHierarchy(); } catch { } Panes[i] = null; }
        Out.Line($"{Part}: {(_broken ? "off for this session" : "a fault")}: {Hover.FirstLine(x.Message)}");
    }
}
