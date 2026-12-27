using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// 16:9: the page list as a strip of icons at the left edge, which opens over the page while the mouse is on it (Nathan 27 Dec 2026 22:19, "Build
// all as drawn": "the side list as a strip of icons that opens over the page when you point at it"). FM's 20 columns of tiles only fit beside a strip
// this narrow. The rows are where they are in the open list, so that what was pointed at stays under the mouse.
//  * navigation.py gives the list the class olr-rail-slim at 16:9 only; without it nothing here does anything.
//  * How both look: skin/variants/16x9/styles/navigation.add.uss. Here: olr-rail-open on the list, the count of messages on its icon or at the
//    row's end, and the bar with the list drawn over the pages.
//  * The club's name leaves the top bar (olr-bar-tight) on pages whose tabs need its room: the Data Hub, and each page FM had to put tabs of under "More".
internal static class RailFold
{
    private static readonly RailFoldRule Rule = new();
    private static VisualElement _rail, _bar, _title, _more;
    private static Label _count; private static string _unread = "";
    private static int _was = -1, _errors;                    // _was: the title bar's place among FM's layers before it went over them
    private static readonly HashSet<string> Tight = new();    // pages whose tabs need the club name's room
    private static bool _tight;

    // The list is a strip here
    internal static bool On { get; private set; }
    // It is open, over the page
    internal static bool Open => On && Rule.Open;

    private static void Fail(Exception e) { if (_errors++ < 3) Out.Line("railfold: " + Settings.FirstLine(e.Message)); }

    internal static void Take(VisualElement bar, VisualElement rail, VisualElement holder)
    {
        On = rail != null && rail.ClassListContains("olr-rail-slim");
        _rail = rail; _bar = bar; _more = _title = null; _count = null; _unread = ""; _was = -1; _tight = false; Rule.Shut(); Tight.Clear();
        if (!On) return;
        try
        {
            rail.EnableInClassList("olr-rail-open", false);
            for (var e = bar; e != null && _title == null; e = e.hierarchy.parent) if (holder != null && e.hierarchy.parent?.Pointer == holder.Pointer) _title = e;
            if (rail.Q("olr-rail-book", (string)null) == null)
            {
                // the bookmarks have no icons: one stands for them all in the strip
                var book = new VisualElement { name = "olr-rail-book", pickingMode = PickingMode.Ignore }; book.AddToClassList("olr-rail-book");
                var icon = new VisualElement { pickingMode = PickingMode.Ignore }; icon.AddToClassList("olr-rail-book-icon"); book.Add(icon);
                rail.Q(null, "olr-rail-marks")?.hierarchy.Add(book);
            }
            Out.Line("railfold: the page list is a strip that opens over the page");
        }
        catch (Exception e) { Fail(e); }
    }

    // Pages stand under the bar and beside the strip now, or no longer
    internal static void Beside(bool on)
    {
        if (!On || _title == null) return;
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
        if (!On || _rail?.panel == null) return;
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
        if (!On) return false;
        _count = tag; _unread = s; Place();
        return true;
    }
    private static void Place()
    {
        if (_count == null) return;
        bool open = Rule.Open; var s = _count.style;
        string text = open ? _unread : RailFoldRule.Count(_unread);
        if (_count.text != text) _count.text = text;
        s.right = open ? 16f : RailFoldRule.List - RailFoldRule.Strip + 1f;      // the row is as wide as the open list
        s.top = open ? 5f : 0f; s.height = open ? 16f : 13f; s.minWidth = open ? 16f : 13f; s.fontSize = open ? 11f : 9f;
        s.paddingLeft = s.paddingRight = open ? 5f : 3f;
        s.display = _unread == "" ? DisplayStyle.None : DisplayStyle.Flex;
    }

    // While a page comes up, and four times a second
    internal static void Bar(string page)
    {
        if (!On || _bar?.panel == null) return;
        try
        {
            _more ??= _bar.Q("MoreButton", (string)null);
            if (page != "" && !BarTabs.On && !_tight && _more != null && Rail.Up(_more) && _more.layout.width > 1f && _more.resolvedStyle.visibility == Visibility.Visible) Tight.Add(page);
            bool tight = BarTabs.On || Tight.Contains(page);
            if (tight == _tight) return;
            _tight = tight; _bar.EnableInClassList("olr-bar-tight", tight);
        }
        catch (Exception e) { Fail(e); }
    }
}
