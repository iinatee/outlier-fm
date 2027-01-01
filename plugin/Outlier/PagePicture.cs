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

// After 0.39.1 (owner 26 Dec 2026, on 0.39.1: "Have every screen react how Messages>Home feels. Have it feel like home>messages if that's not possible."): a page that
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
//    list and the tabs along the top (PanelManager.OnOpenPanelEvent, HomeTurn's hook; not by a name on a page: Begins), and knows its own again on the way back
//    (PanelHistoryManager). What a page is about can't always be told; then there is no picture of it, but for the rows of the list: those are your own club's.
//  * From the list it comes as the mouse goes down. Before Back FM waits 0.2 s; it comes at once there too.
//  * The page under it is put back to the tab and the place in its lists it was left at (PageLeft).
//  * Home, Tactics, Training and Recruitment that stand open under another page need none (HomeTurn). Messages has none: its news moves on from visit to visit.
//  * As many as the graphics card has room for (PagePictureRule.Room). All of them go when another save is loaded, the colours or the size of the screen change, or a
//    match begins and the card isn't ample.
// After 0.41.0 (owner 27 Dec 2026, on 0.41: "Still slower to FM's screens and isn't a clean animation between screens. Remnants of the prior screen flash when
// transitioning."). In his log the pictures were there at once, 56 times. What flashed was round them:
//  * The bar along the top kept the name and the tabs of the page that was left until FM had closed that one, 0.1 to 0.5 s. A picture is of both now: the page, and the
//    bar from its name to where the tabs end.
//  * It came in over the page that was left, so both were seen. It covers that one from its first frame on now.
//  * Where there was none, for a page not seen yet and for Messages, or where another row was pressed while one was up, the page before was what was seen. Now that is a
//    picture too, of what is on the screen in this moment (Takes): it stands still until the next page is whole, and FM closes and changes what it likes beneath.
//  * Every opening of Preferences let all of them go. They go when something is saved there.
// After 0.42.0 (owner 27 Dec 2026, on 0.42: "Screens appear slightly darker when loading", "I don't think pages need to dim."): a picture is there in one frame, as bright as
// the page, and the page that is left stays as bright as it was. And the picture has no ground under it as it fades away: UI Toolkit draws the two one after the other,
// each half through, so that the page came through less than the picture went, a quarter darker at half-way.
// After 0.44.0 (owner 27 Dec 2026, on 0.44: "Transitioning to team selection is buggy - it does progress."): Team Selection has the whole screen, without the list. FM puts its
// bar up and takes the list off at once, moves the page that is left into the room that makes, and then fades that page out for a quarter of a second, while the page that
// comes is out of sight until it is filled: what was seen was Home, half gone and in the wrong place. On the way there and back it is the whole screen that stays as it was,
// the list and the bar with it, until the next page is there, the other one is gone and the list is where it belongs (TakesScreen, Ready).
// While it is up no click reaches the page under it. Whatever fails, the pages come as without this. [Views] PagePictures. Log: "pagepicture:".
internal static class PagePicture
{
    private const string Part = "pagepicture", Home = "PortalScreen", HomeRow = "PortalButton", Messages = "PortalMessagesTool";
    private const uint HomeUid = 989379584;
    private const float LookEvery = 0.1f, Inner = 0.4f;     // Inner: parts of the page that still come on by themselves are waited for this long
    private const float Named = 0.25f;                      // FM changes the bar 0.02 to 0.05 s after it has such a page (his log): longer than this it isn't waited for
    private const float Straight = 0.25f;                   // what FM is asked for so soon after a press on the list comes of that press
    // what lies over the pages, by FM's names of its layers
    internal static readonly string[] Over = { "Menu", "Card", "CardBody", "ModalDialog", "LoadingScreen", "ProcessingCard", "ProfanityLoadingScreen" };
    // and pages that are talks or go with the game: never a picture of them (PageStay leaves them alone too)
    private static readonly string[] Not = { Messages, "Match", "OnThePitch", "Preferences", "Press", "Talk", "Interview", "Meeting", "Loading", "Highlights", "TeamSelection", "Penalty", "GameCreation", "FMMenu", "Online",
        "Store", "Negotiation", "TransferOffer", "TradeOffer" };

    private sealed class Pic
    {
        public string Key, Name; public uint Uid; public RenderTexture Of; public (int X, int Y, int W, int H) At; public int ScreenW, ScreenH, Colours; public float Taken, Used;
        public byte[] Was; public PageLeft Left; public bool Old; public int Day, Team;      // Old: the page was scrolled after it was taken
        public RenderTexture Bar; public (int X, int Y, int W, int H) BarAt; public string Title = "";      // the bar's part of it, and what it calls the page
    }
    // One of FM's pages that are open. Key: what tells it from every other, null: not known, no picture
    private sealed class Page { public string Key, Name; public uint Uid, Number; public bool Asked; public float Since; }

    private static readonly List<Pic> Pics = new();
    private static readonly PagePictureRule Rule = new();
    private static VisualElement _pane, _strip;                                  // the picture that covers the pages, and the one of the bar
    private static Pic _now;                                                     // what was on the screen as a page was left, where that is none of the pages kept
    private static readonly Dictionary<IntPtr, Page> Open = new();
    private static readonly Dictionary<uint, string> Known = new();              // by FM's number for one opening of a page, which it keeps for Back
    private static readonly Dictionary<string, string> RowKey = new();           // what a row of the list opened
    private static readonly List<(uint Uid, string Key, float At)> Asks = new();
    private static VisualElement _root; private static VisualElement[] _layers = Array.Empty<VisualElement>();
    private static Pic _up;
    private static bool _broken, _in, _comes, _over, _tabbed, _left;      // _comes: the mouse has come to the list, and nothing was taken for that yet; _over: something lay over the pages already
    private static string _row = "", _unlike = "";
    private static float _rowAt = -100f, _pressed = -100f, _openedAt = -200f, _there, _look, _still, _fresh = -1f, _long, _by, _tookAt = -100f, _backAt = -100f, _seen, _putAt;
    private static float _barAt;                                                 // when the bar had another name than at the press
    private static bool _all; private static VisualElement _coming; private static readonly List<VisualElement> _leaving = new();      // the picture up is of the whole screen; for that one: the page that comes, those that go
    private static IntPtr _top, _new; private static int _frames, _notes, _takes, _asked, _put, _room, _memory, _steps, _backTo, _faults, _day; private static bool _went;

    internal static void Note(string s) { if (_notes++ < 300) Out.Line($"{Part}: {s}"); }
    private static bool On => !_broken && Settings.On("PagePictures") && !Settings.PartOff(Part);
    private static bool Resting => Closing.Gone || MatchMode.Live || League.BeforeCareer || ContinueCard.On || !Fade.HoldsPages;
    private static float Now => Time.realtimeSinceStartup;

    // A page FM shows now needn't fade in: it lies under its picture
    internal static bool Covers => _up != null && Rule.Shields;
    // The page that is coming is seen already
    internal static bool Shows => Covers && !Rule.Held;
    internal static bool Moving => _up != null;
    internal static int Day => _day;                                             // counts how often the game went on
    private static int _team; private static bool _played;                       // and this one how often the team may have been changed
    // PageKeep: a page that stood beside the screen had to go, for something that may have changed what it shows
    internal static void Changed(string page) { if (page == "TacticalPlannerTool" && Pics.Find(p => p.Name == page) is { } pic && pic != _up) Free(pic); }
    // The bar lies under a picture: 0 no, 1 with the tabs of the page that is left, 2 with those of the page that comes (Glide)
    internal static int BarCovered => _up == null ? 0 : _all ? 1 : _strip == null || _strip.style.display == DisplayStyle.None ? 0 : Rule.Held ? 1 : 2;
    // On its way out, for the log: that is to go evenly
    internal static bool Even => _up != null && Rule.At == PagePictureRule.Is.Leaves;

    // ---- a page is asked for ---------------------------------------------------------------------------------------------------------------------

    // Rail: the mouse goes down on a row of the list, before FM hears of it
    internal static void Press(string row)
    {
        if (_broken) return;
        try
        {
            float now = Now; var was = _up; bool again = row == _row && now - _rowAt < 2f; _row = row; _rowAt = now;
            if (!On || Resting || !Layers()) { if (was != null) Rule.Go("another row was pressed"); return; }
            if (was != null && Rule.Held && again) return;                 // it is on its way
            string key = row == HomeRow ? Row(row) : RowKey.TryGetValue(row, out var k) ? k : null;
            if (was != null && !Rule.Held && was.Key == key) return;      // pressed again: it is on its way
            var top = Top();
            if (was == null && top != null && key != null && Of(top)?.Key == key) return;      // it is open: nothing comes of it
            Places(top); Leave(top, now);
            var pic = Coming(key);
            if (pic == null || top == null || HomeTurn.Stands(row) || Windows()) { if (was != null) Stay(now); return; }
            Show(pic, now);
        }
        catch (Exception x) { Fail(x); }
    }

    // Rail: FM is told of that press now
    internal static void Goes(string row) { if (row == _row) _rowAt = Now; }

    // HomeTurn, for everything FM is asked to open, just before it does: a row of the list, a tab along the top, a name on a page, a card
    internal static void Asked(OpenPanelEvent e)
    {
        if (_broken) return;
        try
        {
            bool rests = !On || Resting; uint uid = MarkPages.Uid(e.PanelID?.AssetGUID); if (uid == 0) return;                                  // no full page
            if (!Resting && Layers()) Places(Top());
            if (rests && !Glide.On) return;
            float now = Now; string key = null, why = null;
            try { key = MarkPages.Asks(uid, e.Arguments); } catch (Exception x) { why = Hover.FirstLine(x.Message); }      // that page as FM opens it, the others as ever
            Glide.Asked(uid, key, Glide.On && Layers() ? Of(Top())?.Key : null, e.RebindMethod == RebindMethod.MaintainPanel);
            if (rests) return;
            if (key != null && !string.IsNullOrEmpty(e.Anchor)) key += " at " + e.Anchor;
            if (key == HomeUid.ToString()) key = Row(HomeRow);
            if (Asks.Count > 8) Asks.RemoveAt(0);
            Asks.Add((uid, key, now));
            if (_asked++ < 60) Note($"FM is asked for {key ?? $"{uid}, for something that can't be told ({why ?? Given(e)})"}");
            if (e.RebindMethod == RebindMethod.MaintainPanel || !Layers()) return;                                // it stands open, nothing is made
            if (Shows && _up.Uid == uid && (key == null || _up.Key == key || _up.Key == Row(_row))) return;
            bool row = now - _rowAt < Straight; if (row && Shows && _up.Uid != uid) return;                  // one row may ask for its main page and then for the first in it
            var top = Top();
            if (top == null || key != null && _up == null && Of(top)?.Key == key) return;
            Leave(top, now);
            if (e.CheckForExistingOpenedPanel && ManualSingleton<PanelManager>.Instance.IsOpenOrOpening(e.PanelID)) return;
            var pic = PageKeep.Readied(e) ? null : Coming(key);      // one that is ready is there sooner than a picture is worth it
            if (pic == null) { if (_up != null && !Rule.Held) Stay(now); return; }
            Show(pic, now);
        }
        catch (Exception x) { Fail(x); }
    }
    private static string Given(OpenPanelEvent e)
    {
        try { var a = e.Arguments; var o = new List<string>(); for (int i = 0; a != null && i < a.Count && i < 8; i++) o.Add($"{a[i]?.name} {a[i]?.method}"); return o.Count == 0 ? "with nothing" : string.Join(", ", o); }
        catch { return "?"; }
    }

    // FM goes to a page of its history: seen in its wait before that (Tick), or as it does it (BackTo's hook)
    internal static void Returns(PanelHistoryManager history, int at, bool waits = false)
    {
        if (_broken) return;
        try
        {
            float now = Now; bool rests = !On || Resting; if (Resting && !Glide.On || at == _backTo && now - _backAt < 1f || !Layers()) return;
            _backAt = now; _backTo = at; if (!Resting) Places(Top()); if (rests && !Glide.On) return;
            var (uid, number, open) = MarkPages.Entry(history, at); open |= PageKeep.Has(number);      // after 0.51.0: one that stands by is there at once
            var top = Top();
            Glide.Asked(uid, number != 0 && Known.TryGetValue(number, out var known) ? known : null, Of(top)?.Key, waits);
            if (rests || uid == 0 || top == null) return;
            Leave(top, now);
            string key = !open && number != 0 && Known.TryGetValue(number, out var k) ? k : null; if (key != null && Shows && _up.Key == key) return;
            var pic = key == null || _up == null && Of(top)?.Key == key ? null : Kept(key);
            if (pic != null) Show(pic, now); else if (_up != null) Stay(now);
        }
        catch (Exception x) { Fail(x); }
    }

    // How its lists stand as it is left, whatever lies over it at that moment (after 0.55.0)
    private static void Places(VisualElement top)
    {
        if (top == null || Of(top) is not { } page) return;
        _placed = top.Pointer; _placedAt = Now;
        if (PagePlaces.Leaves(top, page.Key, page.Number) is not { } left) return;
        if (page.Key != null && Pics.Find(p => p.Key == page.Key) is { } pic) { pic.Old = pic.Old || !left.Same(pic.Left); pic.Left = left; }
    }
    private static IntPtr _placed; private static float _placedAt = -100f;

    // PageStay, as FM begins on a page, whoever wanted it: the one on the screen is left now. After 0.56.0 (owner 1 Jan 2027, of Back to Individual Training: "Same place highlighted, not same place
    // scrolled. Needs to be smoother."): a name on a page is a link, and FM opens what it leads to itself (PanelManager.Open), as Outlier does with MarkPages.Show. Neither comes by Asked. So how a page
    // was left by one of its own names was never noted, and it came back at its beginning, under a picture of whenever it had been taken last
    internal static void Begins(VisualElement next)
    {
        if (_broken || next == null || Resting || !Layers()) return;
        try
        {
            float now = Now; if (Top(next) is not { } top || top.Pointer == _placed && now - _placedAt < 1f) return;      // Asked was told of it
            if (top.TryCast<Panel>() is not { } left || (int)left.CurrentState != 3) return;      // a main screen that FM makes first, with this one to come over it: not one that was seen
            Places(top); if (On) Leave(top, now);
        }
        catch (Exception x) { Fail(x); }
    }
    // What is known of a page that has just come, by FM's own number for the visit
    internal static (string Key, uint Number) About(VisualElement page)
    {
        if (page?.TryCast<Panel>() is not { } p) return default;
        uint number = p.Identifier, uid = p.PanelID?.ID ?? 0;
        if (Open.TryGetValue(page.Pointer, out var o) && o.Number == number) return (o.Key, number);
        return (number != 0 && Known.TryGetValue(number, out var key) ? key : Asks.FindLast(a => a.Uid == uid && Now - a.At < 6f).Key, number);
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
    // Not of the Fixture Schedule as a match pressed on Home is to be chosen in it: it was left with another
    private static Pic Coming(string key) => Kept(key) is { } pic && !(pic.Name == FixtureOpen.Name && FixtureOpen.Afresh) ? pic : null;
    private static Pic Kept(string key)
    {
        if (key == null || Pics.Find(p => p.Key == key) is not { } pic) return null;
        if (!pic.Old && Fits(pic) && !NewsSite.Old(pic.Name, pic.Day, _day) && !PagePictureRule.Old(pic.Name, pic.Day, _day, pic.Team, _team)) return pic;
        if (pic != _up) Free(pic); return null;
    }

    // The page that is left, as it is now: what is on the screen in this moment is the last thing that was seen of it
    private static void Leave(VisualElement top, float now)
    {
        if (now - _tookAt < 0.3f) return;
        if (_up != null || !Rail.Beside || Of(top) is not { Key: not null } page || PageStay.Moving || HomeTurn.Holds || Fade.Busy || now - page.Since < 0.25f || Covered() || RailFold.Open) return;
        Take(page, top, now);
    }

    // ---- the page that is left stays, as a picture ---------------------------------------------------------------------------------------------

    // PageStay: FM has just begun on a page. True: what is on the screen is covered, so FM may take off what it likes. first: nothing was up for it yet, and what is on the
    // screen is a page that may be held
    internal static bool Takes(VisualElement next, bool first)
    {
        if (_broken || next == null) return false;
        try
        {
            float now = Now;
            if (Shows) return true;                                        // the page's own picture is up
            if (_up != null && Rule.Parts && !Rule.Shields) Down();        // a press conference was fading away: this is his own next step
            if (_up == null)
            {
                if (!first || !On || Resting || !Rail.Beside || !Layers() || Covered() || Shot(now) is not { } pic) return false;
                Show(pic, now, true);
            }
            else if (!Rule.Held || !Rule.Shields) Keep(now);              // the page's picture was fading away over it
            _new = next.Pointer; _openedAt = -200f; _seen = 0f; if (_all) _coming = next;
            return true;
        }
        catch (Exception x) { Fail(x); return false; }
    }

    // PageStay: FM has just begun on a page that has the whole screen, or on the one after it. True: all that is on the screen stays until that one is there. Whatever lies
    // over the page now is in the picture too: better for a moment than what FM does beneath
    internal static bool TakesScreen(VisualElement next)
    {
        if (_broken || next == null) return false;
        try
        {
            if (!On || Resting || !Layers() && (_root?.panel == null || _layers.Length == 0 || _layers[0].panel == null)) return false;
            var from = Top(next); if (from == null || !PagePictureRule.Whole(from.name, next.name) || PageStay.Strange(from.name, next.name)) return false;
            float now = Now; if (Shot(now, true) is not { } pic) return false;
            Show(pic, now, true, true);
            _new = next.Pointer; _coming = next; _leaving.Clear();
            foreach (var l in _layers) for (int i = 0; i < l.hierarchy.childCount; i++) if (l.hierarchy[i] is { } e && e.Pointer != next.Pointer && e.TryCast<Panel>() != null && ClubStage.Showing(e)) _leaving.Add(e);
            return true;
        }
        catch (Exception x) { Fail(x); return false; }
    }

    // MatchDayAway: a press conference or a meeting, which has the whole screen, is on its way out. True: all that is on the screen stays until the page he comes back to is
    // there, and then fades away over it. news: FM opens Messages after this one
    internal static bool Parts(bool news)
    {
        if (_broken) return false;
        try
        {
            if (!On || Resting || !Layers() && (_root?.panel == null || _layers.Length == 0 || _layers[0].panel == null)) return false;
            float now = Now; if (_up != null) Down(); if (Shot(now, true) is not { } pic) return false;
            Show(pic, now, true, true, true); _news = news; _parted = -1f; _pane.BringToFront();
            return true;
        }
        catch (Exception x) { Fail(x); return false; }
    }
    private static bool _news; private static float _parted;

    // PageStay: FM has just begun on a press conference or a meeting of ours, which has the whole screen (owner 29 Dec 2026, 04:19, on 0.52: "Messages are held on the left when
    // going into press conferences"). FM takes the list and the bar off at once, and Messages gives way to a Home that isn't to be seen: HomeTurn waited 0.6 s for that, with only
    // the list of messages left of the page. True: all that is on the screen stays until the talk is there whole, and then fades away over it
    internal static bool Enters(VisualElement talk)
    {
        if (_broken || talk == null) return false;
        if (_up != null && Entering(talk)) return true;
        try
        {
            if (!On || Resting || !Layers() && (_root?.panel == null || _layers.Length == 0 || _layers[0].panel == null)) return false;
            float now = Now; if (_up != null) { if (Rule.At == PagePictureRule.Is.Leaves) Down(); else if (_all) return false; }
            if (Shot(now, true) is not { } pic) return false;
            Show(pic, now, true, true, true); _over = true; _into = talk; _met = false; _pane.BringToFront();
            return true;
        }
        catch (Exception x) { Fail(x); return false; }
    }
    private static VisualElement _into; private static bool _met;              // the talk that is coming; MatchDay has it
    internal static bool Entering(VisualElement talk) => _up != null && _into != null && talk != null && Rule.Shields && _into.Pointer == talk.Pointer;
    private static bool Into() { var (has, there) = MatchDay.Stands(_into); bool whole = OpeningRule.Clear(has, there, _met, Now - _pressed); _met |= has; return whole; }

    // The page he comes back to: there, all of it, and none on its way? Messages may have been opened a moment before
    private static bool Back(float now)
    {
        Rail.Turned();
        var top = Top(); if (top == null) return false;
        bool there = Fade.There(top) && PagePlaces.Through(top) && (_new == IntPtr.Zero || top.Pointer == _new) && (top.name != Home || HomeSite.There || now - _pressed > 0.8f);
        bool came = _new != IntPtr.Zero || top.name == Messages && Open.TryGetValue(top.Pointer, out var page) && _pressed - page.Since < 2f;
        bool whole = AwayRule.Whole(there, came, _news, !MatchDay.Leaving, Rail.Beside || top.name == PagePictureRule.Selection, now - _pressed);
        if (whole && _parted < 0f) { _parted = now; if (_holds++ < 80) Note($"back on #{top.name} {(now - _pressed) * 1000:0} ms after the talk went: {(came ? "FM made it anew" : "it stood there all the time")}"); }
        return whole;
    }

    // Is that page there, all of it, and nothing else still on its way?
    private static (bool Whole, bool Other) Ready(float now)
    {
        Rail.Turned();                                                     // the pages get the list's room, or give it back, in the frame it goes or comes
        if (_openedAt < _pressed) return default;
        float since = now - _openedAt;
        if (!ClubStage.Showing(_coming)) return (false, since >= PagePictureRule.Else);
        if (!Fade.There(_coming) || _coming.name == Home && !HomeSite.There && since < 0.8f) return default;
        bool gone = true; foreach (var e in _leaving) gone &= !ClubStage.Showing(e);
        return (PagePictureRule.Clear(gone, Rail.Beside, _coming.name, since), false);
    }

    // HomeTurn: FM closes the page over a main screen that stays open. True: it may, nothing of that is seen
    internal static bool Main(VisualElement main)
    {
        if (_broken || main == null || !Covers) return false;
        if (Rule.Held && !_all) { _new = main.Pointer; _openedAt = Now; }
        return true;
    }

    // A page this has nothing to do with comes: a talk, Preferences
    internal static void Strange() { if (_up != null) Rule.Go("a page of another kind came"); }

    // Another page is asked for while a picture is up, and there is none of that one: what is seen now is what is left
    private static void Stay(float now)
    {
        if (_into != null && Rule.Shields) return;      // a talk is coming
        if (Rule.At == PagePictureRule.Is.Leaves) { Rule.End(); Down(); return; }      // the page itself is there: Takes holds it as FM begins on the next
        Keep(now); _new = IntPtr.Zero; _openedAt = -200f;
    }
    private static void Keep(float now)
    {
        Rule.Hold(); _pressed = now; _there = _by = _long = _barAt = 0f; _frames = 0; _title = Rail.PageName;
        _pane.pickingMode = _strip.pickingMode = PickingMode.Position;
    }

    // What is on the screen now. The press that left the page may just have taken it
    private static Pic Shot(float now, bool all = false)
    {
        if (PageShot.Screen(_root) is not { } screen) return null;
        var d = Place(all ? _root.worldBound : Rail.Pages, screen); if (d.W == 0) return null;
        if (!all && _lately != null && now - _tookAt < 0.06f && Pics.Contains(_lately) && _lately.At == d) return _lately;
        if (_now != null && (_now.At != d || _now.Of == null || !_now.Of.IsCreated())) { Free(_now); _now = null; }
        if (!PageShot.Proven) BlackBox.Made("pagepicture");
        _now ??= new Pic { Name = "", At = d, Of = PageShot.Make(_root, screen, d.W, d.H) };
        _now.Was = PageShot.Take(screen, d, _now.Of); _now.ScreenW = screen.width; _now.ScreenH = screen.height;
        if (PageShot.Off is { } why) { _broken = true; Clear("no good"); Note("off for this session: " + why); return null; }
        if (!all) Bar(_now, screen);
        return _now;
    }
    private static Pic _lately;

    // The bar's part of a page: from its name to where the tabs end
    private static void Bar(Pic pic, RenderTexture screen)
    {
        try
        {
            var d = Place(Rail.Strip, screen); if (d.W == 0) return;
            if (pic.Bar != null && (pic.BarAt.W != d.W || pic.BarAt.H != d.H)) { Loose(pic.Bar); pic.Bar = null; }
            pic.Bar ??= PageShot.Make(_root, screen, d.W, d.H);
            PageShot.Also(screen, d, pic.Bar); pic.BarAt = d; pic.Title = Rail.PageName;
        }
        catch (Exception x) { Unlike("the bar can't be kept with a page: " + Hover.FirstLine(x.Message)); }
    }
    private static (int X, int Y, int W, int H) Place(Rect a, RenderTexture screen) => PagePictureRule.Dots(a.x, a.y, a.width, a.height, PageShot.Dots(_root), screen.width, screen.height);

    private static void Show(Pic pic, float now, bool held = false, bool all = false, bool parts = false)
    {
        if (_pane == null || _root.Pointer != _pane.hierarchy.parent?.Pointer)
        {
            _pane?.RemoveFromHierarchy(); _strip?.RemoveFromHierarchy();
            _pane = Pane("olr-page-picture"); _strip = Pane("olr-page-bar");
            _root.hierarchy.Add(_pane); _root.hierarchy.Add(_strip);
        }
        // over the pages and the bar, under FM's cards and windows
        int over = 0; for (int i = _root.hierarchy.childCount - 1; i >= 0 && over == 0; i--) if (_root.hierarchy[i]?.name is { } n && (n is "MenuBody" or "ReportBody" or "Report" || all && n == "MenuTitle")) over = i + 1;
        Put(_pane, over);
        int at = 0; for (var b = Rail.Bar; b != null && at == 0; b = b.hierarchy.parent) if (b.hierarchy.parent?.Pointer == _root.Pointer) at = _root.hierarchy.IndexOf(b) + 1;
        bool bar = !all && !Glide.Stays && pic.Bar != null && at > 0 && PageShot.Screen(_root) is { } screen && Place(Rail.Strip, screen) == pic.BarAt;
        if (bar) { Put(_strip, at); Lay(_strip, pic.BarAt, pic.Bar); }
        Lay(_pane, pic.At, pic.Of); _pane.style.backgroundColor = KeyFindings.Hex(Olr.Deep);
        if (held) Rule.Hold(parts); else Rule.Begin();
        _pane.style.opacity = _strip.style.opacity = 1f;
        _pane.style.display = DisplayStyle.Flex; _strip.style.display = bar ? DisplayStyle.Flex : DisplayStyle.None;
        _pane.pickingMode = _strip.pickingMode = PickingMode.Position;
        _all = all; _coming = _into = null;
        _up = pic; pic.Used = _pressed = now; _there = _by = _long = _seen = _putAt = _barAt = 0f; _frames = _put = 0; _new = IntPtr.Zero; _tabbed = _left = false; _over = Windows();
        _title = Rail.PageName; Lengths.Clear();
        if (!held) { pic.Left?.Ahead(); Glide.With(); }
        Beat.Wake();
    }
    private static string _title = "";
    private static readonly List<int> Lengths = new();                  // of its frames, for the log: when FM stops everything, and for how long

    private static void Lay(VisualElement e, (int X, int Y, int W, int H) d, RenderTexture of)
    {
        float k = PageShot.Dots(_root); var r = _root.worldBound; var s = e.style;
        s.left = d.X / k - r.x; s.top = d.Y / k - r.y; s.width = d.W / k; s.height = d.H / k;
        s.backgroundImage = new StyleBackground(Background.FromRenderTexture(of));
    }
    // Into the root's children at that place, wherever it was before
    private static void Put(VisualElement e, int at)
    {
        if (e.hierarchy.parent is { } was)
        {
            int i = was.Pointer == _root.Pointer ? _root.hierarchy.IndexOf(e) : -1;
            if (i >= 0 && i == at) return;                             // it is there already
            e.RemoveFromHierarchy(); if (i >= 0 && i < at) at--;
        }
        _root.hierarchy.Insert(Math.Min(at, _root.hierarchy.childCount), e);
    }
    private static VisualElement Pane(string name)
    {
        var e = new VisualElement { name = name, pickingMode = PickingMode.Ignore }; var s = e.style;
        s.position = Position.Absolute; s.display = DisplayStyle.None;
        s.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100)); s.backgroundRepeat = new BackgroundRepeat(Repeat.NoRepeat, Repeat.NoRepeat);
        return e;
    }

    // Fade, for every page FM announces
    internal static void Opened(VisualElement element)
    {
        if (_broken || element == null) return;
        try
        {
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
        if (page.name == PagePictureRule.Selection) _team++;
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
        PagePlaces.Came(page, key, number);
        if (_up == null || now - _pressed > 3f) return;
        if (Rule.Held) { if (_new == IntPtr.Zero) _new = page.Pointer; if (page.Pointer == _new) _openedAt = now; return; }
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
            if (_frames > 1 && Lengths.Count < 40) Lengths.Add((int)(dt * 1000f + 0.5f));
            if (_root?.panel == null || ContinueCard.On || MatchMode.Live) Rule.Go("the game went on");
            else if (!_over && _openedAt < _pressed && _frames % 6 == 0 && Windows()) Rule.Go("FM asks something first");
            if (_barAt <= 0f && _frames % 3 == 0 && Rail.PageName is { Length: > 0 } title && title != _title) _barAt = now;
            bool parts = Rule.Parts; var (whole, other) = parts ? (_into != null ? Into() : Back(now), false) : _all ? Ready(now) : Rule.Held ? Next(now) : Whole(now);
            if (whole && _there <= 0f) _there = now;
            Rule.Look(dt, parts || _new != IntPtr.Zero, parts || _openedAt >= _pressed, other, whole, Display.Pace);
            if (Rule.At == PagePictureRule.Is.Off) { Told(now); Down(); return; }
            _pane.style.opacity = _strip.style.opacity = Rule.Alpha;
            if (!Rule.Shields && _pane.pickingMode != PickingMode.Ignore) { _pane.pickingMode = _strip.pickingMode = PickingMode.Ignore; _pane.style.backgroundColor = new StyleColor(StyleKeyword.Null); }
            if (_frames == 4 && !PageShot.Proven) Prove();
        }
        catch (Exception x) { Fail(x); }
    }

    // It has been up for three frames: FM's screen is to look as it did
    private static void Prove()
    {
        if (_up.Was == null || PageShot.Screen(_root) is not { } screen || screen.width != _up.ScreenW || screen.height != _up.ScreenH || Tip.Up || Fade.Floats || Windows()) return;
        if (PageShot.Shown(screen, _up.At, _up.Was)) { foreach (var p in Pics) p.Was = null; if (_now != null) _now.Was = null; return; }
        Clear("they don't look right");
        if (PageShot.Off != null) { _broken = true; Note("off for this session: " + PageShot.Off); }
    }

    // Is the page FM has begun on there, all of it? Or another one in its place
    private static (bool Whole, bool Other) Next(float now)
    {
        if (_new == IntPtr.Zero || _openedAt < _pressed || Top() is not { } top) return default;
        if (top.Pointer != _new) return (false, now - _openedAt >= PagePictureRule.Else);
        if (top.name == Home && !HomeSite.There && now - _openedAt < 0.8f) return default;
        // after 0.51.0: a page of Outlier's own is there before FM has changed the bar for it, and the old name would be seen over it
        if (now - _openedAt < Named && Fade.Ours(top) && Glide.Named is not 0 and var named && Of(top) is { Uid: not 0 } page && page.Uid != named) return default;
        return (Fade.There(top) && !FixtureOpen.Waits(top, now) && PagePlaces.Through(top), false);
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
            if (!PagePlaces.On) try { _tabbed = _up.Left?.PutTab(top) == true; } catch (Exception x) { _put = 2; Unlike("the page's tab stays as FM has it: " + Hover.FirstLine(x.Message)); }
        }
        bool there = now - _seen >= Inner || !PageStay.Moving && !HomeTurn.Holds && !Fade.Under(top);
        if (!there || _tabbed && now - _putAt < 0.15f) return default;
        if (PagePlaces.On && _put == 1) { if (!PagePlaces.Through(top)) return default; _put = 2; _left = PagePlaces.Put(top); }
        if (_put == 1)
        {
            if (_up.Left is not { Any: true } left) { _put = 2; return (true, false); }
            if (_frames % 3 != 0) return default;
            bool all; try { all = left.TabThere && (Moves(_up) || left.PutLists(top)); } catch (Exception x) { all = true; Unlike("the page's lists stay as FM has them: " + Hover.FirstLine(x.Message)); }
            if (!all && now - _seen < 0.6f) return default;
            _put = 2; _putAt = now; _left = all; return default;
        }
        // and the bar has its name again: FM changes it once the page before is closed
        return (now - _putAt >= 0.05f && (_up.Title == "" || now - _seen >= Inner || Rail.PageName == _up.Title), false);
    }

    // FM opens the fixtures at the next one: once the game has gone on, that is another one than it was
    private static bool Moves(Pic p) => p.Day != _day && p.Name.StartsWith("Calendar", StringComparison.Ordinal);

    private static void Told(float now)
    {
        string Ms(float at) => at <= 0f ? "never" : $"{(at - _pressed) * 1000:0} ms";
        if (_into != null) { if (_holds++ < 80) Note($"the whole screen stayed until #{_into.name} was there after {Ms(_there)}, gone after {(now - _pressed) * 1000:0} ms and {_frames} frames; longest frame {_long * 1000:0} ms{(Rule.Why == "" ? "" : $" ({Rule.Why})")}"); return; }
        string end = $"the bar has another name after {Ms(_barAt)}, gone after {(now - _pressed) * 1000:0} ms and {_frames} frames; longest frame {_long * 1000:0} ms, ended at {Ms(_by)}{(Rule.Why == "" ? "" : $" ({Rule.Why})")}; frames {string.Join(" ", Lengths)}";
        if (Rule.Held) { if (_holds++ < 80) Note($"{(_all ? "the whole screen" : "what was on the screen")} stayed until #{(Top() is { } t && t.Pointer == _new ? t.name : "?")} was whole after {Ms(_there)}, FM had it after {(_openedAt < _pressed ? "never" : Ms(_openedAt))}; {end}"); return; }
        Note($"{_up.Key}: up at once, #{_up.Name} whole under it after {Ms(_there)}{(_up.Left is { Any: true } l ? $" ({l.Said}: {(_left ? "as it was left" : "not all of it put back")})" : "")}; {end}");
    }

    private static int _holds;

    private static void Down()
    {
        _up = null; Rule.End(); _still = Now; _all = false; _coming = _into = null; _leaving.Clear();
        foreach (var e in new[] { _pane, _strip })
        {
            if (e == null) continue;
            e.style.display = DisplayStyle.None; e.pickingMode = PickingMode.Ignore; e.style.backgroundImage = new StyleBackground(StyleKeyword.None);
        }
    }

    // ---- taking one ------------------------------------------------------------------------------------------------------------------------------

    // Once a beat, and what it looks at ten times a second
    public static void Tick(float now)
    {
        if (_broken) return;
        try
        {
            bool goes = ContinueCard.On || MatchMode.Live; if (goes && !_went) _day++; _went = goes;
            if (MatchMode.Live && !_played) _team++; _played = MatchMode.Live;
            // Back and Forward: FM counts the steps and waits 0.2 s for more of them
            if (Rail.History is { Of: { } h, At: var here } && h.m_movementCount is var steps && steps != _steps) { _steps = steps; if (steps != 0) Returns(h, here + steps, true); }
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
            if (Of(top) is not { } page || !PagePictureRule.Due(now - _still, _fresh < 0f ? -1f : now - _fresh, _comes) && !PagePictureRule.Scrolled(_wheel, _fresh, now)) return;
            if (page.Key == null && !page.Asked) Look(page);
            if (page.Key == null || Covered() || RailFold.Open) return;     // not with the open list over it
            _comes = false; _fresh = now;
            Take(page, top, now);
        }
        catch (Exception x) { Fail(x); }
    }

    // In every frame: was something scrolled? The picture of the page is of before that then
    internal static void Frame() { try { if (UnityEngine.InputSystem.Mouse.current is { } m && m.scroll.ReadValue().y != 0f) _wheel = Now; } catch { } }
    private static float _wheel = -100f;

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
        if (Expand.ViewUp) return;            // a graph is open over the page: FM makes the page without it, so what is kept of it is from before that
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
        if (Pics.Find(p => p.Key == page.Key) is { } old) old.Old = false;      // it is taken anew
        var pic = Kept(page.Key);
        if (pic == null)
        {
            if (_memory == 0) { _memory = Math.Max(1, SystemInfo.graphicsMemorySize); _room = PagePictureRule.Room(_memory, d.W, d.H); Note($"room for {_room} pages of {d.W} x {d.H}, {_room * (long)d.W * d.H * 4 / 1048576} of the card's {_memory} MB"); }
            while (Pics.Count >= _room) Free(Pics.OrderBy(p => Math.Max(p.Used, p.Taken)).First());
            pic = new Pic { Key = page.Key, Uid = page.Uid, At = d, ScreenW = w, ScreenH = h, Colours = Looks, Of = PageShot.Make(_root, screen, d.W, d.H) };
            Pics.Add(pic);
        }
        float began = Now;
        pic.Was = PageShot.Take(screen, d, pic.Of); pic.Name = page.Name; pic.Day = _day; pic.Team = _team; pic.Taken = _tookAt = now; _lately = pic;
        if (pic.Bar == null || !Rail.MouseOnStrip) Bar(pic, screen);       // not with the tab lit that is just being pressed
        if (PageShot.Off is { } why) { _broken = true; Clear("no good"); Note("off for this session: " + why); return; }
        pic.Old = false; try { pic.Left = PageLeft.Of(element); } catch (Exception x) { pic.Left = null; Unlike("how a page was left can't be read: " + Hover.FirstLine(x.Message)); }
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

    // The uppermost page, but for one that is only coming
    private static VisualElement Top(VisualElement but = null)
    {
        for (int l = _layers.Length - 1; l >= 0; l--)
            for (int i = _layers[l].hierarchy.childCount - 1; i >= 0; i--)
                if (_layers[l].hierarchy[i] is { } e && (but == null || e.Pointer != but.Pointer) && e.TryCast<Panel>() != null && ClubStage.Showing(e)) return e;
        return null;
    }

    // Something lies over the pages: a tooltip, a menu, a card, a window. It would be in the picture
    private static bool Covered() => Tip.Up || Fade.Floats || Hover.Moving || Windows();
    private static bool Windows() => Windows(_root);
    internal static bool Windows(VisualElement root)
    {
        for (int i = (root?.hierarchy.childCount ?? 0) - 1; i >= 0; i--)
        {
            if (root.hierarchy[i] is not { } l || Array.IndexOf(Over, l.name) < 0) continue;
            for (int n = l.hierarchy.childCount - 1; n >= 0; n--) if (l.hierarchy[n] is { } e && e.TryCast<Panel>() != null && ClubStage.Showing(e)) return true;
        }
        return false;
    }

    // The colours, the scale and how figures are shown, as they are now (as PrefPage.Drawn)
    internal static int Looks => unchecked((Theme.Version * 1000 + Scale.Version) * 1000 + Display.Version);
    private static bool Fits(Pic p)
    {
        if (!Rail.Beside || p.Of == null || !p.Of.IsCreated() || p.Colours != Looks || PageShot.Screen(_root) is not { } screen || p.ScreenW != screen.width || p.ScreenH != screen.height) return false;
        var a = Rail.Pages; return PagePictureRule.Dots(a.x, a.y, a.width, a.height, PageShot.Dots(_root), p.ScreenW, p.ScreenH) == p.At;
    }

    private static void Unlike(string s) { if (_unlike != s) { _unlike = s; Note(s); } }
    private static void Free(Pic p) { Pics.Remove(p); Loose(p.Of); Loose(p.Bar); p.Of = p.Bar = null; }
    private static void Loose(RenderTexture of) { if (of != null) { of.Release(); UnityEngine.Object.Destroy(of); } }
    // Something was saved in Preferences: it may have changed how every page looks. (Opened and closed again it has not: after 0.41.0 they stay then.)
    internal static void Saved() { PageKeep.Over("something was saved in Preferences"); try { Clear("something was saved in Preferences"); } catch (Exception x) { Fail(x); } }
    internal static void Clear(string why)
    {
        if (_up != null) Down();
        if (_now != null) { Free(_now); _now = null; }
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
        try { _pane?.RemoveFromHierarchy(); _strip?.RemoveFromHierarchy(); } catch { }
        _pane = _strip = null;
        Out.Line($"{Part}: {(_broken ? "off for this session" : "a fault")}: {Hover.FirstLine(x.Message)}");
    }
}
