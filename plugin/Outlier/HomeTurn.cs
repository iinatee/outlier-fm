using System;
using System.Collections.Generic;
using HarmonyLib;
using SI.Bindable;
using SI.Bindable.Events;
using UnityEngine;
using UnityEngine.UIElements;
using Panel = SI.Bindable.Panel;

namespace Outlier;

// After 0.37.0 (owner 26 Dec 2026, on 0.37: "The transition between home and messages needs to be completely fluid. It's too common of a jump to
// not be."): from Messages, or any other page lying over it, back to Home.
//
// Cause, from his log and FM's code: Home stays open under Messages (Beneath), but the row in the list asks FM to open it, and FM then makes it
// anew: 144 to 194 ms with nothing moving, all of Home's parts made again and faded in. Messages went off in one frame meanwhile, often with the
// new Home still out of sight: a stutter, then an empty page. By Continue or Back Home was only uncovered, in one frame.
//  * FM can keep a page that is open already (RebindMethod.MaintainPanel) and never asks for it. Here it is asked for when Home stands under another
//    page: FM closes that page, notes the visit in its history as always and tells the bar and the list, but makes nothing.
//  * A page FM closes over Home stays until Home is there whole, then fades away over it (HomeTurnRule). FM takes a page off the screen with
//    Panel.Hide, asked again every frame until it has: it is told later. Everything else of the closing is FM's own.
// After 0.39.1 (owner 26 Dec 2026, on 0.39.1: "Messages to home is great, almost instant", and "Have every screen react how Messages>Home feels."): the same for
// Tactics, Training and Recruitment, which stay open under other pages as Home does. In his log FM made Tactics anew three times out of four while it stood under the
// Data Hub or Squad, 0.37 to 0.55 s each. Only for their own rows in the list: a link may open one to show something of its own. And whichever main screen a page is
// closed over (Back), the page fades away over it, where it went in one frame.
// After 0.41.0 (owner 27 Dec 2026, on 0.41: "Remnants of the prior screen flash when transitioning."): the page doesn't fade away any more. It is gone in the frame in which
// the main screen is whole.
// Not in a match, not for Preferences (PrefReturn), not for the screens around a match. Whatever fails, FM goes on as without this.
// [Views] HomeStays. Log: "hometurn:".
internal static class HomeTurn
{
    private const string Home = "PortalScreen";
    // The main screens that are kept for their row of the list: its button, FM's name for the page, its GUID in FM's files (navigation.py, PANELS) and its number.
    // Not Club: what stands there may be another club's
    private sealed record Main(string Row, string Name, string Id, uint Uid);
    private static readonly Main[] Mains =
    {
        new("PortalButton", Home, "2d1049f4571df444eb050b39a5b8aaec", 989379584), new("ClubTacticsButton", "TacticalPlannerTool", "a69d2d19d0ea8054b82d191ecfea01be", 195478016),
        new("TrainingButton", "TrainingScreen", "ceb0e5333c8c69c448f04279129fdb38", 305880064), new("RecruitmentButton", "RecruitmentScreen", "fba8a55c175acc34d9b0eb9ea1eb6671", 445212160),
    };
    // and those a page closed over them makes way for
    private static readonly string[] Under = { Home, "TacticalPlannerTool", "TrainingScreen", "RecruitmentScreen", "ClubScreen", "SquadScreen", "NationScreen" };
    // not the page of a match or one of the talks around it, which FM closes to go on
    private static readonly string[] Others = { "Match", "Preferences", "Press", "Talk", "Interview", "Loading", "Highlights" };
    private const float Late = 2f;                 // a page still kept after this long is let go, whoever failed to look after it

    private static readonly HomeTurnRule Rule = new();
    private static VisualElement _page;            // the page giving way
    private static IntPtr _at;
    private static float _since, _last, _asked = -100f;
    private static int _asks;                      // how often FM has come for it
    private static bool _broken, _kept;            // _kept: Home stayed at the last ask for it
    private static IntPtr _over;                   // the page that lay over it then, until it is seen to go
    private const float Closes = 0.8f;             // it is closed by then
    private static readonly HashSet<string> Always = new();       // left to FM for this session
    private static Main _for = Mains[0];           // the main screen that was asked for
    private static string _main = Home;            // the one the page gives way to
    private static string _row = ""; private static float _rowAt = -100f;      // the row of the list pressed last
    private static int _notes;

    public static void Install(Harmony h)
    {
        h.Patch(AccessTools.Method(typeof(PanelManager), nameof(PanelManager.OnOpenPanelEvent), new[] { typeof(OpenPanelEvent) }), prefix: new HarmonyMethod(typeof(HomeTurn), nameof(Asked)));
        h.Patch(AccessTools.Method(typeof(Panel), nameof(Panel.Hide), new[] { typeof(Panel.HideTransition), typeof(Panel.TransitionCompleteCallback) }), prefix: new HarmonyMethod(typeof(HomeTurn), nameof(Hides)));
        _on = true;
        Out.Line("hometurn: Home and the other main screens stay open under other pages, which give way to them");
    }

    private static void Note(string s) { if (_notes++ < 60) Out.Line("hometurn: " + s); }
    internal static bool On => _on && !_broken;
    private static bool _on;
    private static bool Resting => _broken || Closing.Gone || MatchMode.Live || League.BeforeCareer;

    // Rail: a row of the list is pressed
    internal static void Pressed(string row) { _row = row; _rowAt = Time.realtimeSinceStartup; }
    // PagePicture: this row's page will be there by itself
    internal static bool Stands(string row)
    {
        if (PageKeep.Stands(row)) return true;               // after 0.51.0
        try { foreach (var m in Mains) if (m.Row == row) return On && Settings.On("HomeStays") && Why(m) == null; } catch { }
        return false;
    }
    internal static bool Holds => _page != null;
    // PageStay: FM has begun on a press conference or a meeting
    internal static void Talks() => _talk = Time.realtimeSinceStartup;
    private static float _talk = -100f;

    // PageKeep, after 0.51.0: this page is still to be seen, whatever FM wants of it; it is out of FM's hands now; another page comes over all of this
    internal static bool Holding(VisualElement page) => _page != null && page != null && page.Pointer == _at && Rule.Keeps;
    internal static void Gone(VisualElement page) { if (_page != null && page != null && page.Pointer == _at) Done(Time.realtimeSinceStartup); }
    internal static void Let()
    {
        _over = IntPtr.Zero;
        if (_page is not { } p) return;
        bool off = !Rule.Keeps; Back();
        if (off) p.style.opacity = 0f;                       // FM takes it in this frame or the next
    }

    // ---- one of them is asked for ------------------------------------------------------------------------------------------------------------

    // Why it can't be kept, null: it can
    private static string Why(Main m)
    {
        // FM leaves the page over it alone where its history says that this one is what is open (PanelHistoryManager.OnPanelOpening)
        uint open = Rail.OpenPage();
        return Resting ? "a match, or no career yet" : Always.Contains(m.Name) ? "it failed before" : Beneath.Page == null ? "nothing lies over it" : Beneath.Main(m.Name) == null ? "it isn't open"
            : open == 0 || open == m.Uid ? "FM's history doesn't know the page over it" : null;
    }

    private static void Asked(OpenPanelEvent __0)
    {
        if (__0 == null) return;
        if (!_broken && !PageKeep.Took(__0)) Keeps(__0);
        StaffBid.Asked(__0);             // after 0.52
        PagePicture.Asked(__0);          // after 0.40: every page FM is asked for comes by here, but for what a name on a page leads to (PagePicture.Begins)
        RowPace.Asked();                 // after 0.51.0
        if (__0.RebindMethod != RebindMethod.MaintainPanel && !PagePicture.Shows) OpenWait.Begin();
    }

    private static void Keeps(OpenPanelEvent __0)
    {
        try
        {
            string id = __0.PanelID?.AssetGUID;
            Main m = null; foreach (var x in Mains) if (x.Id == id) { m = x; break; }
            if (m == null) return;
            bool home = m.Name == Home;
            if (!home && (_row != m.Row || Time.realtimeSinceStartup - _rowAt > 1f)) return;       // by a link: FM's way
            _row = "";
            _asked = Time.realtimeSinceStartup;
            if (home) PageStay.ForHome();
            _over = IntPtr.Zero;
            string why = __0.RebindMethod != RebindMethod.None ? "FM says how itself" : home && (__0.Arguments?.Count ?? 0) > 0 || !string.IsNullOrEmpty(__0.Anchor) ? "it is to show something of its own" : Why(m);
            _kept = why == null; _for = m;
            if (!_kept) { Note($"{Said(m.Name)} is opened as FM does: {why}"); return; }
            if (!home) PageStay.Let();                       // a page may be giving way to one that isn't there yet
            _over = Beneath.Page.Pointer;
            __0.RebindMethod = RebindMethod.MaintainPanel;
            if (home) HomeSite.Kept();
            Note($"{Said(m.Name)} stays as it is under #{Beneath.Page?.name}");
        }
        catch (Exception x) { Fail(x); }
    }
    private static string Said(string name) => name == Home ? "Home" : "#" + name;

    // The main screen that is up under the pages. Home may be on its way there; another one that is, is PageStay's
    private static VisualElement Up(out string name)
    {
        foreach (string n in Under) if (Beneath.Main(n, n == Home) is { } e) { name = n; return e; }
        name = ""; return null;
    }
    // Nothing of it is still to come
    private static bool Whole(VisualElement main) => (_main != Home || HomeSite.There) && ClubStage.Showing(main) && Fade.There(main);

    // ---- the page over it gives way --------------------------------------------------------------------------------------------------------

    // May this page give way to Home?
    private static bool Fits(VisualElement page)
    {
        if (page?.hierarchy.parent is not { name: "ReportBody" } layer) return false;
        string name = page.name ?? "";
        foreach (string o in Others) if (name.Contains(o)) return false;
        if (Beneath.Page is not { } top || top.Pointer != page.Pointer) return false;          // the one that is seen
        for (int i = layer.hierarchy.childCount - 1; i >= 0; i--)
        {
            if (layer.hierarchy[i] is not { } e || PageKeep.Away(e)) continue;
            if (e.Pointer == page.Pointer) return true;
            if (e.TryCast<Panel>() != null) return false;                                       // the next page of its layer is coming
        }
        return false;
    }

    // HomeSite: FM makes Home anew. True: a page lies over it that will stay until it is there, so that Home itself needn't fade in
    internal static bool Covers()
    {
        try { return !Resting && _page == null && Settings.On("HomeStays") && Beneath.Page is { } p && Fits(p); } catch { return false; }
    }

    // Beneath: this page is on its way out
    internal static bool Leaves(VisualElement page) => _page != null && page != null && page.Pointer == _at;

    // FM takes a page off the screen. False: not yet
    private static bool Hides(Panel __instance, Panel.HideTransition __0)
    {
        if (_broken || __instance == null) return true;
        try
        {
            float now = Time.realtimeSinceStartup;
            if (_page != null)
            {
                if (__instance.Pointer != _at || !Rule.Keeps) return true;
                if (now - _since < Late || ++_asks < 60) return false;       // by frames too: FM may take seconds over one
                Fail(new InvalidOperationException("a page was kept too long"));
                return true;
            }
            if (__0 != Panel.HideTransition.None || Resting || !Fits(__instance)) return true;
            var main = Up(out string name);
            if (main == null || Beneath.Covered || name != Home && PageStay.Has(__instance)) return true;
            _main = name;
            var o = __instance.style.opacity;
            float seen = o.keyword == StyleKeyword.Null ? 1f : o.keyword == StyleKeyword.Undefined && Fade.Has(__instance) ? o.value : 0f;
            bool tells = now - _asked > 1f && ClubStage.Showing(main) && (name != Home || HomeSite.There);
            if (PagePicture.Main(main)) { Beneath.Bare(); if (tells) Told(main); return true; }      // a picture of what was on the screen lies over it
            if (now - _talk < 1f) { _talk = -100f; return true; }        // a talk has the whole screen now: Home isn't to be seen, and would be waited for in vain
            if (seen < 0.05f) return true;                       // it was never seen, or something else looks after it
            Fade.Cancel(__instance);
            _page = __instance; _at = __instance.Pointer; _since = _last = now; _asks = 0;
            __instance.style.opacity = seen;
            Rule.Begin(seen);
            Beneath.Bare();
            Beat.Wake();
            if (tells) Told(main);
            Look(0f, true, Whole(main));                         // where it stands, it is there now
            return !Rule.Keeps;
        }
        catch (Exception x) { Fail(x); return true; }
    }

    // By Continue or Back FM tells the bar and the list only once the page is off: they change with it now. (Asked for by its row, they have been told.)
    // FM asks again then, which changes nothing.
    private static void Told(VisualElement main)
    {
        if (_main == Home) HomeSite.Kept();
        try { if (main.TryCast<Panel>() is { } p) Marks.Module?.OnNewHighestPanelAfterClosing(p); }
        catch (Exception x) { Note("the bar was not told: " + Hover.FirstLine(x.Message)); }
    }

    // Once a beat, after the fades; while it fades, in the frames between two beats too
    public static void Tick(float now)
    {
        if (_page == null && _over == IntPtr.Zero) return;
        try
        {
            if (_page != null) { _over = IntPtr.Zero; Step(Time.unscaledDeltaTime, now); }
            else if (Beneath.Page is not { } p || p.Pointer != _over) _over = IntPtr.Zero;
            else if (now - _asked >= Closes)
            {
                // never seen, and not to be waited for by anybody: it was asked for and the page is still there. Asked again, FM's way
                _over = IntPtr.Zero; Always.Add(_for.Name);
                Note($"#{p.name} was not closed for {Said(_for.Name)}: it is opened as FM does from now on");
                Rail.Press(_for.Row);
            }
        }
        catch (Exception x) { Fail(x); }
    }

    // It is looked after in every frame, not only in the beats
    internal static bool Moving => _page != null;

    private static void Step(float dt, float now)
    {
        if (_page.panel == null) { Done(now); return; }          // FM has taken it
        bool waits = Rule.At == HomeTurnRule.Is.Waits;
        var main = waits ? Beneath.Main(_main, true) : null;
        Look(dt, !waits || main != null && !Beneath.Covered, waits && main != null && Whole(main));
        if (Rule.Keeps) _last = now;
        if (Rule.Stuck) { Note($"FM left #{_page.name} where it was: given back"); Back(); }
    }

    private static void Look(float dt, bool home, bool whole)
    {
        Rule.Look(dt, home, whole);
        _page.style.opacity = Rule.Alpha;
    }

    private static void Done(float now)
    {
        Note($"#{_page.name} gave way to {Said(_main)}: {(Rule.Waited > 0.001f ? $"kept {Rule.Waited * 1000:0} ms until it was whole" : "at once")}, off {(now - _last) * 1000:0} ms later"
            + (_since - _asked < 1f ? $"; {(now - _asked) * 1000:0} ms after it was asked for{(_kept ? "" : ", made anew")}" : "") + (Rule.Why == "" ? "" : $" ({Rule.Why})"));
        Back();
    }

    // The page is as FM had it, on the screen or off
    private static void Back()
    {
        var p = _page;
        _page = null; _at = IntPtr.Zero; Rule.End();
        if (p != null) p.style.opacity = new StyleFloat(StyleKeyword.Null);
    }

    public static void NewSave() { try { Back(); } catch { } _asked = _rowAt = -100f; _row = ""; _over = IntPtr.Zero; }

    // Whatever failed, no page is left half seen, and FM closes its pages as without this
    private static void Fail(Exception x)
    {
        _broken = true;
        try { Back(); } catch { }
        Out.Line("hometurn: off for this session: " + Hover.FirstLine(x.Message));
    }
}
