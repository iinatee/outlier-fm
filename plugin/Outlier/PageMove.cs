using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// After 0.43.0 (Nathan 27 Dec 2026, on 0.43, of going from page to page: "I think it's as good as we'll get. Could feel more fluid."): the page that comes slides
// the last bit to its place, down from under the bar, instead of standing there from its first frame on (PageMoveRule).
//  * It is moved as it is, whole and at full brightness, and only from the frame on in which it is seen anyway. The page that is left is gone in that frame, as before.
//  * A page that was seen before: its picture, within the frame of it (PagePicture). FM's own page is put under it meanwhile and never moves.
//  * Any other: FM's page itself, once what covered it goes. Only how it is drawn is moved (style.translate), so nothing in it is laid out again; it is given back after.
//  * FM's page itself only where the bar lies over the pages: what stands out above it is behind the bar then. (Which of the two lies over the other only the running game says.)
//  * What it leaves free at the foot for that moment is covered with the pages' own ground: a main screen stays open under most pages, and would be seen there.
// Not in a match, and not with the transitions off. If anything else has moved the page, it is left alone.
// [Views] PageMoves. Log: "pagemove:".
internal static class PageMove
{
    private static readonly PageMoveRule Rule = new();
    private static VisualElement _el, _edge;       // what moves; and the ground below it
    private static bool _own, _broken;             // _own: it is a page of FM's
    private static float _began, _long, _at; private static int _frames, _notes; private static string _name = "";

    private static bool Resting => _broken || MatchMode.Live || !Settings.On("PageMoves") || !Fade.HoldsPages;
    internal static bool Moving => _el != null;

    // The picture of a page has just been put up: it moves in the frame that holds it
    internal static void Picture(VisualElement picture, string name)
    {
        try { End(); if (picture == null || Resting) return; _own = false; Begin(picture, name); } catch (Exception x) { Fail(x); }
    }

    // A page of FM's is seen from this frame on
    internal static void Page(VisualElement page)
    {
        try
        {
            End();
            if (page?.hierarchy.parent is not { } layer || layer.hierarchy.parent is not { } root || Resting || page.style.translate.keyword != StyleKeyword.Null) return;
            var a = Rail.Pages; if (!(a.width > 1f) || !(a.height > PageMoveRule.Far)) return;
            int over = Over(root); if (!Behind(root, over)) return;
            Edge(root, a, over); _own = true; Begin(page, page.name);
        }
        catch (Exception x) { Fail(x); }
    }

    private static void Begin(VisualElement e, string name)
    {
        Rule.Begin(Display.Pace); if (!Rule.On) return;
        _el = e; _name = name; _began = Time.realtimeSinceStartup; _long = 0f; _at = -1f; _frames = 0;
        Put(); Beat.Wake();
    }

    // The place right over FM's layers of pages
    private static int Over(VisualElement root)
    {
        for (int i = root.hierarchy.childCount - 1; i >= 0; i--) if (root.hierarchy[i]?.name is "MenuBody" or "ReportBody" or "Report") return i + 1;
        return 0;
    }

    // Are the pages behind the bar? What is drawn later lies over what is drawn before
    private static bool Behind(VisualElement root, int over)
    {
        var b = Rail.Bar; while (b != null && b.hierarchy.parent?.Pointer != root.Pointer) b = b.hierarchy.parent;
        bool behind = b != null && over > 0 && root.hierarchy.IndexOf(b) >= over;
        if (!_told) { _told = true; Out.Line($"pagemove: the pages lie {(behind ? "behind the bar: each slides out from under it" : "over the bar: only pictures of pages move")}"); }
        return behind;
    }
    private static bool _told;

    // The ground over the place it leaves free: over the pages, under FM's windows
    private static void Edge(VisualElement root, Rect a, int over)
    {
        if (_edge == null || _edge.hierarchy.parent?.Pointer != root.Pointer)
        {
            _edge?.RemoveFromHierarchy();
            _edge = new VisualElement { name = "olr-page-edge", pickingMode = PickingMode.Ignore }; var n = _edge.style;
            n.position = Position.Absolute; n.display = DisplayStyle.None; n.height = PageMoveRule.Far; n.transformOrigin = new StyleTransformOrigin(new TransformOrigin(0, PageMoveRule.Far, 0));
        }
        if (_edge.hierarchy.parent == null || root.hierarchy.IndexOf(_edge) < over) { _edge.RemoveFromHierarchy(); root.hierarchy.Insert(Math.Min(over, root.hierarchy.childCount), _edge); }
        var r = root.worldBound; var s = _edge.style;
        s.left = a.x - r.x; s.top = a.y + a.height - PageMoveRule.Far - r.y; s.width = a.width; s.backgroundColor = KeyFindings.Ground;
    }

    private static void Put()
    {
        float off = PageMoveRule.Whole(Rule.Off, PageShot.Dots(_el)); if (off == _at) return;
        _at = off;
        _el.style.translate = new StyleTranslate(new Translate(new Length(0f), new Length(-off)));
        if (!_own) return;
        _edge.style.scale = new StyleScale(new UnityEngine.UIElements.Scale(new Vector3(1f, off / PageMoveRule.Far, 1f)));
        _edge.style.display = off > 0f ? DisplayStyle.Flex : DisplayStyle.None;
    }

    // In every frame while one moves, after the pages have been looked at
    public static void Between()
    {
        if (_el == null) return;
        try
        {
            float dt = Time.unscaledDeltaTime; if (_frames++ > 0 && dt > _long) _long = dt;
            if (_el.panel == null || MatchMode.Live) Rule.End(); else Rule.Look(dt, Display.Pace);
            if (Rule.On) { Put(); return; }
            if (_notes++ < 60) Out.Line($"pagemove: {(_own ? "#" + _name : "the picture of #" + _name)} in its place after {(Time.realtimeSinceStartup - _began) * 1000:0} ms and {_frames} frames; longest frame {_long * 1000:0} ms");
            End();
        }
        catch (Exception x) { Fail(x); }
    }

    // It stands in its place, as FM or the picture has it
    internal static void End()
    {
        var e = _el; _el = null; Rule.End();
        if (_edge != null) _edge.style.display = DisplayStyle.None;
        if (e != null) e.style.translate = StyleKeyword.Null;
    }

    public static void NewSave() { try { End(); } catch { } }

    // Whatever failed, the page is in its place, and the next ones don't move in this session
    private static void Fail(Exception x)
    {
        _broken = true;
        try { End(); } catch { }
        try { _edge?.RemoveFromHierarchy(); } catch { }
        _edge = null;
        Out.Line("pagemove: off for this session: " + Hover.FirstLine(x.Message));
    }
}
