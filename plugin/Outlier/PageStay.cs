using System;
using System.Collections.Generic;
using HarmonyLib;
using SI.Bindable;
using UnityEngine;
using UnityEngine.UIElements;
using Panel = SI.Bindable.Panel;

namespace Outlier;

// After 0.38.1 (owner 26 Dec 2026, on 0.38: "Opening to home is nice and smooth, going back to messages is a tiny pause - all of FM's screens seem to
// have this. Can it be resolved please."): from one of FM's pages to the next.
//
// Where the time goes, from his log (twelve times Messages, 0.28 to 0.34 s from the click until it is seen): 0.1 s until FM has made the page, 0.07 s until
// its 149 questions are answered, 0.1 to 0.15 s in one frame in which FM fills the message; Outlier 1 to 6 ms. That work is FM's own. But nothing on
// the screen moved in all that time, and from one page to another it was worse: FM takes the old one off as soon as it has made the next, 0.04 to 0.24 s
// before that one is filled, and the screen stood empty meanwhile.
//  * The page that is left goes only when the next one is there whole (PageStayRule).
//  * FM takes a page off with PanelManager.PanelClosed (the next one is in the same layer) or Panel.Hide (it is in a lower one), and asks again in every
//    frame until it has: it is told later. FM lets nothing be clicked while a page is closing; that is lifted at once, as it was when the page went at once.
//  * What lies under the page is out of sight as long as the page is half seen.
// After 0.41.0 (owner 27 Dec 2026, on 0.41: "There's no clean animation between screens."): the two pages are never seen together any more, and the next one
// is waited for until its large parts are there too, Outlier's among them: Targets and Scouting were an empty frame for 0.05 to 0.13 s. Where a picture of what is on the
// screen can be had, that is what stays (PagePicture.Takes), and FM closes its page as it always did; this is the way without one.
// Not in a match or around one, not while the game continues, not for Preferences and the talks, not for Home under a page (HomeTurn has that), and not
// between two pages of the same kind: Outlier's parts of a page are looked for by its name. Whatever fails, FM goes on as without this.
// [Views] PageStays. Log: "pagestay:".
internal static class PageStay
{
    private const string Home = "PortalScreen";
    private static readonly string[] Others = { "Match", "OnThePitch", "Preferences", "Press", "Talk", "Interview", "Meeting", "Loading", "Highlights", "TeamSelection", "Penalty", "GameCreation", "FMMenu", "Online", "Store",
        "Negotiation", "TransferOffer", "TradeOffer" };      // the last three are held in parts (Negotiation)
    private const int Binding = 2, Active = 3;     // Panel.State
    private const float Late = 4f;                 // a page still kept after this long is let go, whoever failed to look after it

    private static readonly PageStayRule Rule = new();
    private static VisualElement _page, _next;     // the page giving way, the one that is coming
    private static IntPtr _at, _nextAt;
    private static readonly List<VisualElement> Under = new();     // out of sight while it is half seen
    private static bool _broken, _above, _shown, _free;            // _above: it lies over the one that is coming; _shown: FM has announced that one; _free: clicks count again
    private static VisualElement _menu, _body, _report, _root;
    private static int _notes, _asks;
    private static float _since, _off;
    // for the log
    private static float _press = -1f, _had, _whole, _long, _longAt;

    public static void Install(Harmony h)
    {
        h.Patch(AccessTools.Method(typeof(Panel), nameof(Panel.SetState), new[] { typeof(Panel.State), typeof(bool) }), prefix: new HarmonyMethod(typeof(PageStay), nameof(Begins)));
        h.Patch(AccessTools.Method(typeof(PanelManager), nameof(PanelManager.PanelClosed), new[] { typeof(Panel), typeof(bool) }), prefix: new HarmonyMethod(typeof(PageStay), nameof(Shuts)));
        h.Patch(AccessTools.Method(typeof(Panel), nameof(Panel.Hide), new[] { typeof(Panel.HideTransition), typeof(Panel.TransitionCompleteCallback) }), prefix: new HarmonyMethod(typeof(PageStay), nameof(Hides)));
        // Never Panel.OnForcedActivation (it was hooked here in 0.39.0, only for a word in the log): it begins with a short jump, which the hook library moves
        // wrongly, and FM closed at its first screen. tools/hook-check has every function Outlier hooks.
        Out.Line("pagestay: a page gives way to the next one, and goes when that one is there");
    }

    private static void Note(string s) { if (_notes++ < 200) Out.Line("pagestay: " + s); }
    private static bool Resting => _broken || Closing.Gone || MatchMode.Live || League.BeforeCareer || ContinueCard.On || !Fade.HoldsPages;

    private static bool Other(string name)
    {
        if (string.IsNullOrEmpty(name)) return true;
        foreach (string o in Others) if (name.Contains(o)) return true;
        return false;
    }

    // From one to the other goes the game, or a talk: not the one after Team Selection either
    internal static bool Strange(string from, string to) => from != PagePictureRule.Selection && Other(from) || to != PagePictureRule.Selection && Other(to);

    // The mouse went down on a row of the list (Rail), for the log
    internal static void Pressed() { float now = Time.realtimeSinceStartup; if (now - _press > 0.2f) _press = now; }

    // ---- FM begins on a page ---------------------------------------------------------------------------------------------------------------

    // PanelManager.Open: the new page is in its layer and out of sight, and is about to be filled. (A page that is filled anew was active before.)
    private static void Begins(Panel __instance, Panel.State __0)
    {
        if ((int)__0 != Binding || __instance == null || PageKeep.Readies(__instance)) return;      // after 0.55.0: one made ready beside the screen (PageAhead), which Comes tells of once it is opened
        TabLists.Begins(__instance);
        if ((int)__instance.CurrentState != Active && (__instance.hierarchy.parent?.name is "MenuBody" or "ReportBody" or "Report" || MatchDay.Whole(__instance.name))) PagePicture.Begins(__instance);      // after 0.56.0
        try { if (MatchDay.Whole(__instance.name) && (int)__instance.CurrentState != Active) { HomeTurn.Talks(); if (MatchDay.Comes(__instance.name) && PagePicture.Enters(__instance)) { Let(); return; } } }
        catch (Exception x) { Note("a talk's way in: " + Hover.FirstLine(x.Message)); }
        if (_broken) return;
        try
        {
            if (__instance.hierarchy.parent is not { } layer || layer.name is not ("MenuBody" or "ReportBody" or "Report") || (int)__instance.CurrentState == Active) return;
            if (_page != null && __instance.Pointer == _nextAt) return;
            Coming(__instance, layer);
        }
        catch (Exception x) { Fail(x); }
    }

    // PageAhead, after 0.55.0: a page that is ready is opened now
    internal static void Comes(Panel next, VisualElement layer)
    {
        TabLists.Begins(next);
        if (!_broken) try { Coming(next, layer); } catch (Exception x) { Fail(x); }
    }

    private static void Coming(Panel next, VisualElement layer)
    {
        bool rests = Resting;
        if (!rests && PagePicture.TakesScreen(next)) { Let(); return; }            // after 0.44.0: Team Selection, there and back
        if (rests || Other(next.name)) { PagePicture.Strange(); Let(); return; }
        if (PagePicture.Takes(next, false) || layer.name == "Report" || !Layers(layer)) { Let(); return; }
        // what is seen now: the uppermost page that isn't out of sight itself
        VisualElement top = null; float seen = 0f; bool main = false;
        for (int i = (_report?.hierarchy.childCount ?? 0) - 1; i >= 0; i--) if (_report.hierarchy[i] is { } e && ClubStage.Showing(e) && Seen(e) > 0f) { Let(); return; }
        var under = new List<VisualElement>();
        foreach (var l in new[] { _body, _menu })
            for (int i = (l?.hierarchy.childCount ?? 0) - 1; i >= 0; i--)
            {
                if (l.hierarchy[i] is not { } e || e.Pointer == next.Pointer || e.TryCast<Panel>() == null || !ClubStage.Showing(e)) continue;
                float s = Seen(e);
                if (top != null) under.Add(e);
                else if (s >= 0.05f) { top = e; seen = s; main = l == _menu; }
            }
        if (main && _menu.style.opacity is { keyword: StyleKeyword.Undefined, value: 0f }) top = null;      // Beneath has it out of sight
        bool above = !main && layer.name == "MenuBody", closes = above || !main || layer.name == "MenuBody";
        if (top == null || Other(top.name) || PagePicture.Takes(next, true) || top.name == next.name || above && next.name == Home && HomeTurn.On) { Let(); return; }
        bool same = _page != null && top.Pointer == _at;
        if (!same)
        {
            Let();
            // a page under it that something else keeps out of sight would come through
            foreach (var u in under) if (u.style.opacity is { keyword: not StyleKeyword.Null } o && o.value > 0f) return;
            Fade.Cancel(top);
            _page = top; _at = top.Pointer; _free = false; _asks = 0;
            top.style.opacity = seen;
            Rule.Begin(seen, closes);
        }
        else Rule.Next(closes);
        foreach (var u in under) if (u.style.opacity.keyword == StyleKeyword.Null) { u.style.opacity = 0f; Under.Add(u); }
        _next = next; _nextAt = next.Pointer; _above = above; _shown = false; _off = 0f;
        _since = Time.realtimeSinceStartup; _had = _whole = _long = _longAt = 0f;
        if (above) Beneath.Bare();
        Beat.Wake();
    }

    private static bool Layers(VisualElement layer)
    {
        if (_root?.panel != null) return true;
        _root = _menu = _body = _report = null;
        for (var a = layer; a != null; a = a.hierarchy.parent) if (a.name == "MainUIDocument-container") { _root = a; break; }
        if (_root == null) return false;
        _menu = _root.Q("MenuBody", (string)null); _body = _root.Q("ReportBody", (string)null); _report = _root.Q("Report", (string)null);
        return true;
    }

    // How much of a page is seen. An opacity that neither the fades nor this has given it: something else looks after it
    private static float Seen(VisualElement e)
    {
        var o = e.style.opacity;
        return o.keyword == StyleKeyword.Null ? 1f : o.keyword == StyleKeyword.Undefined && (_page != null && e.Pointer == _at || Fade.Has(e)) ? o.value : 0f;
    }

    // Fade, after everything that may hold the page: FM has announced it
    internal static void Opened(VisualElement element)
    {
        if (_page == null || _shown || element == null) return;
        try
        {
            int up = 0;
            for (var a = element; a != null && up < 4; a = a.hierarchy.parent, up++) if (a.Pointer == _nextAt) { _shown = true; _had = Time.realtimeSinceStartup; Step(0f); return; }
        }
        catch (Exception x) { Fail(x); }
    }

    // ---- FM takes a page off the screen; false: not yet --------------------------------------------------------------------------------------

    private static bool Shuts(Panel __0, bool __1)
    {
        if (__0 != null) { MatchDay.Shuts(__0); PrefPage.Goes(__0.Pointer); TabLists.Shuts(__0); }
        if (_page == null || __0 == null || __0.Pointer != _at) return true;
        if (!__1) return !Keeps();
        Let();                                         // it is to go at once
        return true;
    }

    private static bool Hides(Panel __instance, Panel.HideTransition __0)
    {
        if (__instance != null && __0 == Panel.HideTransition.Close) MatchDay.Shuts(__instance);
        if (__instance != null) PrefPage.Goes(__instance.Pointer);
        return _page == null || __instance == null || __instance.Pointer != _at || !Keeps();
    }

    private static bool Keeps()
    {
        try
        {
            Rule.Asked();
            if (!Rule.Keeps) return false;
            if (!_above) Free();
            if (Time.realtimeSinceStartup - _since < Late || ++_asks < 60) return true;      // by frames too: FM may take seconds over one
            Fail(new InvalidOperationException("a page was kept too long"));
        }
        catch (Exception x) { Fail(x); }
        return false;
    }

    // FM keeps every click back from when it closes a page until it is off
    private static void Free()
    {
        if (_free || _page?.TryCast<Panel>() is not { } p) return;
        _free = true;
        PanelManager.UnblockAllInput(p);
    }

    // ---- each frame ------------------------------------------------------------------------------------------------------------------------

    internal static bool Moving => _page != null;
    internal static bool Has(VisualElement page) => _page != null && page != null && page.Pointer == _at;
    // PageKeep, after 0.51.0: this page is still to be seen, whatever FM wants of it; it is out of FM's hands now
    internal static bool Holding(VisualElement page) => Has(page) && Rule.Keeps;
    internal static void Gone(VisualElement page) { if (Has(page)) { Told(); Back(); } }
    // Beneath: this page is on its way out, and the main screen under it is the one that is coming
    internal static bool Leaves(VisualElement page) => _page != null && _above && page != null && page.Pointer == _at;

    // In every frame, after the fades
    public static void Between()
    {
        if (_page == null) return;
        try
        {
            float dt = Time.unscaledDeltaTime;
            if (_whole <= 0f && dt > _long) { _long = dt; _longAt = Time.realtimeSinceStartup; }
            Step(Beat.Step);
        }
        catch (Exception x) { Fail(x); }
    }

    private static void Step(float step)
    {
        if (_page.panel == null) { Told(); Back(); return; }          // FM has taken it
        _off = _next?.panel == null ? _off + step : 0f;                // it may be announced a moment before it is on
        float next = _shown ? Fade.There(_next) ? 1f : 0f : -1f;
        if (next > 0f && _whole <= 0f) { _whole = Time.realtimeSinceStartup; if (Rule.Closes) Free(); }
        Rule.Look(step, next, _off > 0.1f);
        if (Rule.At == PageStayRule.Is.Off) { Told(); Back(); return; }
        _page.style.opacity = Rule.Alpha;
        if (Rule.At == PageStayRule.Is.Goes) Bare();
        if (Rule.Stuck) { Note($"FM left #{_page.name} where it was: given back"); Back(); }
    }

    private static void Told()
    {
        float now = Time.realtimeSinceStartup;
        string Ms(float at) => at <= 0f ? "never" : $"{(at - _since) * 1000:0} ms";
        Note($"#{_page.name} to #{_next?.name}: FM had it after {Ms(_had)}, seen after {Ms(_whole)}, done after {(now - _since) * 1000:0} ms; longest frame {_long * 1000:0} ms, ended at {Ms(_longAt)}"
            + (_press > 0f && _since - _press is >= 0f and < 0.5f ? $"; FM began {(_since - _press) * 1000:0} ms after the press" : "") + (Rule.Why == "" ? "" : $" ({Rule.Why})"));
        _press = -1f;
    }

    // What lies under it is seen again
    private static void Bare()
    {
        foreach (var u in Under) try { if (u.style.opacity is { keyword: StyleKeyword.Undefined, value: 0f }) u.style.opacity = new StyleFloat(StyleKeyword.Null); } catch { }
        Under.Clear();
    }

    // Everything is as FM had it, on the screen or off
    private static void Back()
    {
        var p = _page;
        _page = _next = null; _at = _nextAt = IntPtr.Zero; Rule.End();
        Bare();
        if (p != null) p.style.opacity = new StyleFloat(StyleKeyword.Null);
    }

    // Another page is what this is about now, or none: the page is whole, or where FM has come for it, gone
    internal static void Let()
    {
        if (_page == null) return;
        var p = _page; bool wanted = Rule.Wanted;
        Free();
        Back();
        if (wanted) p.style.opacity = 0f;              // FM takes it in this frame or the next, and makes a page anew each time
    }

    // Outlier's page is about to be taken off this part of FM's, because the next one is drawn in its place: FM's own under it isn't to be seen
    internal static void Loses(VisualElement part)
    {
        if (_page == null || part == null || !Rule.Closes) return;
        int up = 0;
        for (var a = part; a != null && up < 40; a = a.hierarchy.parent, up++) if (a.Pointer == _at) { Let(); return; }
    }

    // Home is asked for and stays open as it is (HomeTurn): the page over it gives way by that
    internal static void ForHome() { if (_page != null && _page.name != Home) Let(); }

    public static void NewSave() { try { Back(); } catch { } _root = _menu = _body = _report = null; _press = -1f; }

    // Whatever failed, no page is left half seen, and FM closes its pages as without this
    private static void Fail(Exception x)
    {
        _broken = true;
        try { Let(); } catch { }
        Out.Line("pagestay: off for this session: " + Hover.FirstLine(x.Message));
    }
}
