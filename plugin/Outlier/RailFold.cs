using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// The page list as a strip of icons at the left edge, which opens over the page while the mouse is on it (owner 27 Dec 2026 22:19, "Build
// all as drawn": "the side list as a strip of icons that opens over the page when you point at it"). FM's 20 columns of tiles only fit beside a strip
// this narrow. The rows are where they are in the open list, so that what was pointed at stays under the mouse.
//  * Since 0.49 (owner 28 Dec 15:22) either shape can have it whole or as a strip: Preferences > Outlier > Side list (Display.Side). navigation.py gives
//    the list the class olr-rail-narrow at 16:9 only (On). Whole at 16:9 needs a wider page: SideSize.cs. Changed while FM runs, once Preferences is shut.
//  * How both look: navigation.uss. Here: olr-rail-slim on the list, olr-railed-slim on what holds the pages, olr-rail-open on the list, the count of messages on its icon or at the
//    row's end, and the bar with the list drawn over the pages.
//  * The top bar makes room on pages whose tabs need it (BarRoomRule): the club's name goes (olr-bar-tight, on the Data Hub always), then the tabs
//    stand closer (olr-bar-close), then the panel of a person's or club's name is smaller (olr-bar-narrow), then the tabs' letters
//    are smaller (olr-bar-small).
internal static class RailFold
{
    private static readonly RailFoldRule Rule = new();
    private static readonly BarRoomRule Room = new();
    private static VisualElement _rail, _holder, _bar, _title, _more, _tabs, _end, _who;
    private static Label _count; private static string _unread = "";
    private static int _was = -1, _errors;                    // _was: the title bar's place among FM's layers before it went over them
    private static int _step, _bars;

    // The screen is 16:9: less room in the bar and on the pages
    internal static bool On { get; private set; }
    // The list is a strip
    internal static bool Slim { get; private set; }
    // It is open, over the page
    internal static bool Open => Slim && Rule.Open;
    private static bool _beside;                              // the pages stand beside it

    private static void Fail(Exception e) { if (_errors++ < 3) Out.Line("railfold: " + Settings.FirstLine(e.Message)); }

    internal static void Take(VisualElement bar, VisualElement rail, VisualElement holder)
    {
        On = rail != null && rail.ClassListContains("olr-rail-narrow");
        _rail = rail; _holder = holder; _bar = bar; _more = _title = _tabs = _end = _who = null; _count = null; _unread = ""; _was = -1; _step = 0; _beside = false; Rule.Shut(); Room.Forget();
        if (rail == null || holder == null) { Slim = false; return; }
        for (var e = bar; e != null && _title == null; e = e.hierarchy.parent) if (e.hierarchy.parent?.Pointer == holder.Pointer) _title = e;
        Set(Wants);
        if (!Slim) SideSize.Look(On, holder.layout.width, Time.realtimeSinceStartup);
    }

    // At every look (Rail): what was picked in Preferences, once that window is gone, so that nothing moves under it and what isn't confirmed never shows
    internal static void Look(float now)
    {
        if (_rail?.panel == null || _holder == null) return;
        if (!PrefPage.Up)
        {
            if (_chosen != Display.Side.Now) { bool first = _chosen == ""; _chosen = Display.Side.Now; if (!first) SideSize.Again(); }      // the first look of a session has nothing new to try
            if (Slim != Wants) { Set(Wants); PagePicture.Clear("the side list is " + (Slim ? "a strip" : "whole")); }
        }
        SideSize.Look(On && !Slim, _holder.layout.width, now);
    }

    private static string _chosen = "";
    private static bool Wants => !Display.SideWhole(On) || On && SideSize.Failed;

    private static void Set(bool slim)
    {
        try
        {
            bool beside = _beside; if (beside) Beside(false);
            Rule.Shut(); Slim = slim; Room.Forget();
            _rail.EnableInClassList("olr-rail-open", false); _rail.EnableInClassList("olr-rail-slim", slim); _holder.EnableInClassList("olr-railed-slim", slim);
            if (slim && _rail.Q("olr-rail-book", (string)null) == null)
            {
                // the bookmarks have no icons: one stands for them all in the strip
                var book = new VisualElement { name = "olr-rail-book", pickingMode = PickingMode.Ignore }; book.AddToClassList("olr-rail-book");
                var icon = new VisualElement { pickingMode = PickingMode.Ignore }; icon.AddToClassList("olr-rail-book-icon"); book.Add(icon);
                _rail.Q(null, "olr-rail-marks")?.hierarchy.Add(book);
            }
            if (beside) Beside(true);
            Place();
            Out.Line(slim ? "railfold: the page list is a strip that opens over the page" : "railfold: the page list is whole, the pages stand beside it");
        }
        catch (Exception e) { Fail(e); }
    }

    // Pages stand under the bar and beside the strip now, or no longer
    internal static void Beside(bool on)
    {
        _beside = on;
        if (!Slim || _title == null) return;
        try
        {
            if (!on && Rule.Open) { Rule.Shut(); Show(); }
            var all = _title.hierarchy.parent; if (all == null) return;
            if (on)
            {
                VisualElement last = null; int at = all.hierarchy.IndexOf(_title);
                for (int i = 0; i < all.hierarchy.childCount; i++) if (i > at && all.hierarchy[i] is { name: "MenuBody" or "ReportBody" or "Report" } e) last = e;
                if (last == null) return;
                if (_was < 0) _was = at;
                _title.PlaceInFront(last);
            }
            else if (_was >= 0 && _was < all.hierarchy.childCount - 1)
            {
                _title.PlaceBehind(all.hierarchy[_was]); _was = -1;
            }
        }
        catch (Exception e) { Fail(e); }
    }

    // Every frame while the pages stand beside it
    internal static void Tick(float now, Vector2 mouse)
    {
        if (!Slim || _rail?.panel == null) return;
        try
        {
            bool over = _rail.worldBound.Contains(mouse);
            bool free = over && !Rule.Open && !Fade.Floats && UnityEngine.InputSystem.Mouse.current?.leftButton.isPressed != true && Under(mouse);
            if (Rule.Look(over, free, !over && Rule.Open && (Marks.Busy || Fade.Floats || PagePicture.Covers), now)) Show();
            if (Rule.Waits) Beat.Wake();
        }
        catch (Exception e) { Fail(e); }
    }

    // Is it the list that a press there would reach, and not a window that lies over it?
    private static bool Under(Vector2 mouse)
    {
        for (var e = _rail.panel.Pick(mouse); e != null; e = e.hierarchy.parent) if (e.Pointer == _rail.Pointer) return true;
        return false;
    }

    private static void Show()
    {
        _rail.EnableInClassList("olr-rail-open", Rule.Open);
        Place();
    }

    // The messages' count: at its row's end in the open list, on its icon in the strip. False: this list has no strip
    internal static bool Unread(Label tag, string s)
    {
        _count = tag; _unread = s;
        if (!Slim) return false;
        Place();
        return true;
    }
    private static void Place()
    {
        if (_count == null) return;
        bool open = Rule.Open || !Slim; var s = _count.style;
        string text = open ? _unread : RailFoldRule.Count(_unread);
        if (_count.text != text) _count.text = text;
        s.right = open ? 16f : RailFoldRule.List - RailFoldRule.Strip + 1f;      // the row is as wide as the open list
        s.top = !open ? 0f : On ? 5f : 4f; s.height = open ? 16f : 13f; s.minWidth = open ? 16f : 13f; s.fontSize = open ? 11f : 9f;
        s.paddingLeft = s.paddingRight = open ? 5f : 3f;
        s.display = _unread == "" ? DisplayStyle.None : DisplayStyle.Flex;
    }

    // While a page comes up, and four times a second
    internal static void Bar(string page)
    {
        if (!On || _bar?.panel == null) return;
        try
        {
            // one kind of page has one set of tabs, whoever it is about
            if (page != "" && Kind() is { } kind) page = kind;
            if (!BarTabs.On && !TabLists.Stale && Room.Look(page, Over(page), Time.realtimeSinceStartup) && _bars++ < 20) Out.Line($"railfold: the tabs of \"{page}\" need more room: step {Room.Step(page)}");
            int step = BarTabs.On ? 1 : Room.Step(page);
            if (step == _step) return;
            _step = step; _asked = false;
            _bar.EnableInClassList("olr-bar-tight", step > 0); _bar.EnableInClassList("olr-bar-close", step > 1); _bar.EnableInClassList("olr-bar-narrow", step > 2); _bar.EnableInClassList("olr-bar-small", step > 3);
        }
        catch (Exception e) { Fail(e); }
    }

    // A player, a club, a competition ...: the row of its kind that shows in the bar. Null: a main page
    private static string Kind()
    {
        _who ??= _bar.Q("ViewedEntityTypeSwitch", (string)null);
        if (_who == null || !Rail.Up(_who)) return null;
        for (int i = 0; i < _who.hierarchy.childCount; i++)
            if (_who.hierarchy[i] is var row && row.style.display != DisplayStyle.None && row.ClassListContains("olr-nav-who")) return "olr-who-" + i;
        return null;
    }

    // FM has put tabs under "More" or left one out without it, or the last one ends past its row or under what stands at the bar's end
    private static bool Over(string page)
    {
        _more ??= _bar.Q("MoreButton", (string)null);
        if (_more != null && Rail.Up(_more) && _more.layout.width > 1f && _more.resolvedStyle.visibility == Visibility.Visible) return true;
        _tabs ??= _bar.Q("SecondaryTabsList", (string)null); _end ??= _bar.Q("RightAlignedContainer", (string)null);
        if (_tabs == null || !Rail.Up(_tabs)) return false;
        float room = _tabs.worldBound.xMax; if (_end != null && _end.worldBound.x is > 0f and var x) room = Math.Min(room, x);
        _shown = 0; float last = room > 0f ? Last(_tabs, 0) : 0f;
        // what it measured, once for a page: a cut tab with no line about it can then be explained from the log
        if (last > 0f && page != _said && _saids < 60) { _said = page; _saids++; Out.Line($"railfold: \"{page}\": the last tab ends at {last:0}, its row at {_tabs.worldBound.xMax:0}, the bar's end begins at {_end?.worldBound.x ?? 0f:0}"); }
        if (last > room + 1f) return true;
        if (page != _short) { _short = page; _asked = false; }
        int due = last > 0f ? TabLists.Due() : 0;
        if (!BarRoomRule.Lacks(due, _shown, last, room)) return false;
        // once for each page and step: FM's list looks again at what fits. If a tab is still absent after that, the bar gives up more
        if (!_asked)
        {
            _asked = true; var list = _tabs.TryCast<SI.Bindable.StreamedListView>()?.ListElement;
            if (_lacks++ < 20) Out.Line($"railfold: \"{page}\": {_shown} of {due} tabs in the bar at step {Room.Step(page)}, the last ends at {last:0} of {room:0}; FM's list has {list?.GetActiveCount() ?? -1} made: it looks again");
            list?.UpdateView();
        }
        return true;
    }
    private static string _short = ""; private static int _shown, _lacks; private static bool _asked;
    private static string _said = ""; private static int _saids;
    // The tabs' buttons lie some twelve elements down: a template, its switches and FM's list around each
    private static float Last(VisualElement e, int depth)
    {
        float at = float.MinValue;
        for (int i = 0; i < e.hierarchy.childCount; i++)
        {
            var c = e.hierarchy[i]; if (c.resolvedStyle.display == DisplayStyle.None) continue;
            if (c.ClassListContains("olr-nav-sub")) { if (c.worldBound is { width: > 1f } b && c.resolvedStyle.visibility == Visibility.Visible) { at = Math.Max(at, b.xMax); _shown++; } }
            else if (depth < 40) at = Math.Max(at, Last(c, depth + 1));
        }
        return at;
    }
}
