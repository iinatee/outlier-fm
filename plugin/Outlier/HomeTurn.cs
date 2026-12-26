using System;
using HarmonyLib;
using SI.Bindable;
using SI.Bindable.Events;
using UnityEngine;
using UnityEngine.UIElements;
using Panel = SI.Bindable.Panel;

namespace Outlier;

// After 0.37.0 (Nathan 26 Dec 2026, on 0.37: "The transition between home and messages needs to be completely fluid. It's too common of a jump to
// not be."): from Messages, or any other page lying over it, back to Home.
//
// Cause, from his log and FM's code: Home stays open under Messages (Beneath), but the row in the list asks FM to open it, and FM then makes it
// anew: 144 to 194 ms with nothing moving, all of Home's parts made again and faded in. Messages went off in one frame meanwhile, often with the
// new Home still out of sight: a stutter, then an empty page. By Continue or Back Home was only uncovered, in one frame.
//  * FM can keep a page that is open already (RebindMethod.MaintainPanel) and never asks for it. Here it is asked for when Home stands under another
//    page: FM closes that page, notes the visit in its history as always and tells the bar and the list, but makes nothing.
//  * A page FM closes over Home stays until Home is there whole, then fades away over it (HomeTurnRule). FM takes a page off the screen with
//    Panel.Hide, asked again every frame until it has: it is told later. Everything else of the closing is FM's own.
// Not in a match, not for Preferences (PrefReturn), not for the screens around a match. Whatever fails, FM goes on as without this.
// [Views] HomeStays. Log: "hometurn:".
internal static class HomeTurn
{
    private const string Home = "PortalScreen", HomeId = "2d1049f4571df444eb050b39a5b8aaec";
    private const uint HomeUid = 989379584;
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
    private static bool _always;                   // Home is left to FM for this session
    private static int _notes;

    public static void Install(Harmony h)
    {
        h.Patch(AccessTools.Method(typeof(PanelManager), nameof(PanelManager.OnOpenPanelEvent), new[] { typeof(OpenPanelEvent) }), prefix: new HarmonyMethod(typeof(HomeTurn), nameof(Asked)));
        h.Patch(AccessTools.Method(typeof(Panel), nameof(Panel.Hide), new[] { typeof(Panel.HideTransition), typeof(Panel.TransitionCompleteCallback) }), prefix: new HarmonyMethod(typeof(HomeTurn), nameof(Hides)));
        _on = true;
        Out.Line("hometurn: Home stays open under other pages, which fade away over it");
    }

    private static void Note(string s) { if (_notes++ < 40) Out.Line("hometurn: " + s); }
    internal static bool On => _on && !_broken;
    private static bool _on;
    private static bool Resting => _broken || Closing.Gone || MatchMode.Live || League.BeforeCareer;

    // ---- Home is asked for -----------------------------------------------------------------------------------------------------------------

    private static void Asked(OpenPanelEvent __0)
    {
        if (_broken || __0 == null) return;
        try
        {
            if (__0.PanelID?.AssetGUID != HomeId) return;
            _asked = Time.realtimeSinceStartup;
            PageStay.ForHome();
            _over = IntPtr.Zero;
            // FM leaves the page over it alone where its history says that Home is what is open (PanelHistoryManager.OnPanelOpening)
            uint open = Rail.OpenPage();
            string why = Resting ? "a match, or no career yet" : _always ? "it failed before" : __0.RebindMethod != RebindMethod.None ? "FM says how itself" : (__0.Arguments?.Count ?? 0) > 0 || !string.IsNullOrEmpty(__0.Anchor) ? "it is to show something of its own"
                : Beneath.Page == null ? "nothing lies over it" : Beneath.Main(Home) == null ? "it isn't open" : open is 0 or HomeUid ? "FM's history doesn't know the page over it" : null;
            _kept = why == null;
            if (!_kept) { Note("Home is opened as FM does: " + why); return; }
            _over = Beneath.Page.Pointer;
            __0.RebindMethod = RebindMethod.MaintainPanel;
            HomeSite.Kept();
            Note($"Home stays as it is under #{Beneath.Page?.name}");
        }
        catch (Exception x) { Fail(x); }
    }

    // ---- the page over it gives way --------------------------------------------------------------------------------------------------------

    // May this page fade away over Home?
    private static bool Fits(VisualElement page)
    {
        if (page?.hierarchy.parent is not { name: "ReportBody" } layer) return false;
        string name = page.name ?? "";
        foreach (string o in Others) if (name.Contains(o)) return false;
        if (Beneath.Page is not { } top || top.Pointer != page.Pointer) return false;          // the one that is seen
        for (int i = layer.hierarchy.childCount - 1; i >= 0; i--)
        {
            if (layer.hierarchy[i] is not { } e) continue;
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
            var home = Beneath.Main(Home, true);
            if (home == null || Beneath.Covered) return true;
            var o = __instance.style.opacity;
            float seen = o.keyword == StyleKeyword.Null ? 1f : o.keyword == StyleKeyword.Undefined && Fade.Has(__instance) ? o.value : 0f;
            if (seen < 0.05f) return true;                       // it was never seen, or something else looks after it
            Fade.Cancel(__instance);
            _page = __instance; _at = __instance.Pointer; _since = _last = now; _asks = 0;
            __instance.style.opacity = seen;
            Rule.Begin(seen);
            Beneath.Bare();
            Beat.Wake();
            if (now - _asked > 1f && HomeSite.There && ClubStage.Showing(home)) Told(home);
            return false;
        }
        catch (Exception x) { Fail(x); return true; }
    }

    // By Continue or Back FM tells the bar and the list only once the page is off: they change with it now. (Asked for by its row, they have been told.)
    // FM asks again then, which changes nothing.
    private static void Told(VisualElement home)
    {
        HomeSite.Kept();
        try { if (home.TryCast<Panel>() is { } p) Marks.Module?.OnNewHighestPanelAfterClosing(p); }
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
                // never seen, and not to be waited for by anybody: Home was asked for and the page is still there. Asked again, FM's way
                _over = IntPtr.Zero; _always = true;
                Note($"#{p.name} was not closed for Home: it is opened as FM does from now on");
                Rail.Press("PortalButton");
            }
        }
        catch (Exception x) { Fail(x); }
    }

    internal static bool Moving => _page != null && Rule.At == HomeTurnRule.Is.Fades;

    private static void Step(float dt, float now)
    {
        if (_page.panel == null) { Done(now); return; }          // FM has taken it
        bool waits = Rule.At == HomeTurnRule.Is.Waits;
        var home = waits ? Beneath.Main(Home, true) : null;
        Rule.Look(dt, !waits || home != null && !Beneath.Covered, waits && home != null && HomeSite.There && ClubStage.Showing(home) && !Fade.Under(home), Fade.Enabled ? Display.Pace : 0f);
        if (Rule.Keeps || Rule.At == HomeTurnRule.Is.Goes) _page.style.opacity = Rule.Alpha;
        if (Rule.Keeps) _last = now;
        if (Rule.Stuck) { Note($"FM left #{_page.name} where it was: given back"); Back(); }
    }

    private static void Done(float now)
    {
        Note($"#{_page.name} gave way to Home: {(Rule.Waited > 0.001f ? $"kept {Rule.Waited * 1000:0} ms until Home was whole, " : "")}faded in {Rule.Faded * 1000:0} ms and {Rule.Frames} frames, off {(now - _last) * 1000:0} ms later"
            + (_since - _asked < 1f ? $"; {(now - _asked) * 1000:0} ms after Home was asked for{(_kept ? "" : ", made anew")}" : "") + (Rule.Why == "" ? "" : $" ({Rule.Why})"));
        Back();
    }

    // The page is as FM had it, on the screen or off
    private static void Back()
    {
        var p = _page;
        _page = null; _at = IntPtr.Zero; Rule.End();
        if (p != null) p.style.opacity = new StyleFloat(StyleKeyword.Null);
    }

    public static void NewSave() { try { Back(); } catch { } _asked = -100f; _over = IntPtr.Zero; }

    // Whatever failed, no page is left half seen, and FM closes its pages as without this
    private static void Fail(Exception x)
    {
        _broken = true;
        try { Back(); } catch { }
        Out.Line("hometurn: off for this session: " + Hover.FirstLine(x.Message));
    }
}
