using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// 0.14 (owner 23 Dec 2026 12:46, on 0.13: "work still needed when loading Outlier screens - the tactic screen flashes up."):
// what lies under a page while the page is out of sight.
//
// FM keeps its thirteen main screens (Tactics, Squad, Training, Recruitment ...) in one layer, #MenuBody, and lays some 240 other
// pages (Deals, Player Database, a club, a report ...) over it in #ReportBody and #Report. A page of those takes the place of the
// one before it in the same moment, but the main screen last visited stays open under both, covered by the page alone. Outlier
// holds a new page out of sight until it is filled, frame and all, and then fades it in (Fade): so from one of those pages to the
// next, whatever main screen lay beneath was on the screen for 0.1 to 0.6 s.
//
// The main screen is out of sight now for as long as the page over it is held or fading, when another page lay over it before.
// From the main screen itself nothing changes: there it is what the user was looking at, and the page fades in over it.
// Opacity only, and FM's own is never touched.
internal static class Beneath
{
    private static VisualElement _root, _menu, _last, _for;   // _last: the page lying over the main screen; _for: the one it is covered for
    private static readonly VisualElement[] Over = new VisualElement[2];
    private static readonly BeneathRule Rule = new();
    private static bool _broken;
    private static int _notes;
    private static IntPtr _was;                       // the page that lay there last
    private static int _turned = int.MaxValue;        // frames since another took its place, seen here and not announced

    // The page that lies over the main screen now, null: none
    internal static VisualElement Page => _last != null && ClubStage.Showing(_last) ? _last : _root == null ? null : Top();

    // The main screen that is up, if it is the one of that name. FM puts a page it opens last in its layer, before it is shown: another one after
    // it is on its way. coming: that one itself may be on its way
    internal static VisualElement Main(string name, bool coming = false)
    {
        for (int i = (_root == null ? 0 : _menu?.hierarchy.childCount ?? 0) - 1; i >= 0; i--)
        {
            if (_menu.hierarchy[i] is not { } e || PageKeep.Away(e)) continue;
            bool on = ClubStage.Showing(e);
            if (e.name == name) return on || coming ? e : null;
            if (on || e.TryCast<SI.Bindable.Panel>() != null) return null;
        }
        return null;
    }
    // The main screen that is up, whichever it is
    internal static VisualElement Main()
    {
        for (int i = (_root == null ? 0 : _menu?.hierarchy.childCount ?? 0) - 1; i >= 0; i--) if (_menu.hierarchy[i] is { } e && ClubStage.Showing(e)) return e;
        return null;
    }
    internal static VisualElement Root => _root;           // what holds FM's layers
    internal static bool Covered => Rule.Covered;
    // ContinueCard: the page over it is kept out of sight for a while, so the main screen is what there is to see
    internal static void Uncover() => Release("the page over it is out of sight behind the Continue pop-up");
    // The page over the main screen gives way to it: whatever opens next opens over the main screen
    internal static void Bare() => Rule.Bare();

    // A page is out of sight from now on (Fade.Hold), or FM has just opened one (announced)
    public static void Opened(VisualElement e, bool announced)
    {
        if (_broken || e == null) return;
        try
        {
            VisualElement page = null, layer = null;
            int up = 0;
            for (var a = e; a != null && up < 80; page = a, a = a.hierarchy.parent, up++)
                if (a.name is "ReportBody" or "Report" or "MenuBody") { layer = a; break; }
            if (layer == null || page == null) return;
            if (layer.name == "MenuBody") { if (announced) Release("a main screen came"); return; }     // a hold in it is no turn
            if (_root?.panel == null || _menu == null) Find(layer);
            float now = Time.realtimeSinceStartup;
            bool other = _last == null || _last.Pointer != page.Pointer || _turned <= BeneathRule.Frames;
            bool cover = Rule.Opened(other, now) && !MatchMode.Live && Fade.Under(page) && !MatchDay.Coming && !ContinueCard.Veiled;      // (a press conference or a talk comes over what is on the screen)
            _last = page; _was = page.Pointer;
            if (Rule.Covered && other) { _for = page; Rule.Cover(now); return; }     // on to the next page while one is still coming
            if (!cover || _menu == null || _menu.style.opacity.keyword != StyleKeyword.Null) return;
            _menu.style.opacity = 0f;
            _for = page;
            Rule.Cover(now);
            if (_notes++ < 12) Out.Line($"beneath: the main screen under #{page.name} is out of sight until the page is there");
        }
        catch (Exception x) { Fail(x); }
    }

    private static void Find(VisualElement layer)
    {
        Release("another screen");
        _root = _menu = null; Over[0] = Over[1] = null;
        for (var a = layer; a != null; a = a.hierarchy.parent) if (a.name == "MainUIDocument-container") { _root = a; break; }
        if (_root == null) return;
        _menu = _root.Q("MenuBody", (string)null);
        Over[0] = _root.Q("ReportBody", (string)null); Over[1] = _root.Q("Report", (string)null);
    }

    // Once a frame, after the fades
    public static void Tick(float now)
    {
        if (_broken || _root == null) return;
        try
        {
            if (_last == null || !ClubStage.Showing(_last)) _last = Top();
            if (_turned < int.MaxValue) _turned++;
            if (_last != null && _last.Pointer != _was)
            {
                if (_was != IntPtr.Zero && Rule.Opened(true, now)) _turned = 0;
                _was = _last.Pointer;
            }
            Rule.Frame(_last != null && !HomeTurn.Leaves(_last) && !PageStay.Leaves(_last), now);
            if (!Rule.Covered) return;
            bool on = _for?.panel != null && ClubStage.Showing(_for);
            if (Rule.Done(on, on && Fade.Under(_for), now) is { } why) Release(why);
        }
        catch (Exception x) { Fail(x); }
    }

    // The page over the main screen that FM shows, the last one opened first
    private static VisualElement Top()
    {
        for (int k = Over.Length - 1; k >= 0; k--)
            for (int i = (Over[k]?.hierarchy.childCount ?? 0) - 1; i >= 0; i--)
                if (Over[k].hierarchy[i] is { } e && ClubStage.Showing(e)) return e;
        return null;
    }

    private static void Release(string why)
    {
        if (!Rule.Covered) return;
        Rule.Uncover();
        _for = null;
        if (_menu != null)
        {
            var o = _menu.style.opacity;
            if (o.keyword == StyleKeyword.Undefined && o.value == 0f) _menu.style.opacity = new StyleFloat(StyleKeyword.Null);
        }
        if (why != BeneathRule.There && _notes++ < 20) Out.Line($"beneath: the main screen is back: {why}");
    }

    public static void NewSave() { try { Release("a save was loaded"); } catch { } _last = null; _was = IntPtr.Zero; }

    // whatever failed, the main screen is never left out of sight
    private static void Fail(Exception x)
    {
        _broken = true;
        try { Rule.Uncover(); if (_menu != null) _menu.style.opacity = new StyleFloat(StyleKeyword.Null); } catch { }
        Out.Line("beneath: off for this session: " + Hover.FirstLine(x.Message));
    }
}
