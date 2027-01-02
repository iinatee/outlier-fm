using System;
using System.Collections.Generic;
using SI.Bindable;
using SI.UI;
using UnityEngine.UIElements;

namespace Outlier;

// Which of FM's message views is the one on the screen. FM keeps the messages in a FlipView, a page beside the other, and turns from one to the next: the page of the
// message before stays where it was, with its title and its text, and nothing in its layout says that it is out of sight. Taking the first one found gave the message before, for
// good (the owner 2 Jan 2027, on 0.60.0: the NXGN page never came). So FM's own number of the page that is up decides; where FM doesn't say, what can be seen.
internal static class PortalPage
{
    internal sealed class View { public VisualElement Scroll; public TextElement Title; internal FlipView Flip; internal int At = -1; internal bool Told; }

    private static int _told; private static string _said = "";

    // Null: none is on the screen. Goes through the whole page: for when the one held is no longer it (Still)
    internal static View Find(VisualElement root)
    {
        var all = root.Query<VisualElement>("PortalMessageContentScrollView", (string)null).ToList();
        var views = new List<View>(); var seen = new List<PortalSight>();
        for (int i = 0; i < all.Count; i++)
        {
            var e = all[i]; var page = e.hierarchy.parent; var t = page?.Q("MessageTitle", (string)null)?.TryCast<TextElement>(); if (t == null) continue;
            var v = new View { Scroll = e, Title = t, Flip = FlipOf(page) };
            views.Add(v); seen.Add(Look(v, page, root));
        }
        int at = PortalPick.Of(seen); Tell(seen, views, at);
        if (at < 0) return null;
        views[at].Told = seen[at].Up == true; return views[at];
    }

    // Cheap enough for every frame: FM hasn't turned to another page, or, where it doesn't say, this one can still be seen
    internal static bool Still(View v)
    {
        if (v?.Scroll?.panel == null || v.Title?.panel == null) return false;
        if (v.Told) return v.Flip.ActivePage == v.At;
        var page = v.Scroll.hierarchy.parent; return page != null && Sight(page, page.panel.visualTree).Seen;
    }

    // What the title says; until FM has made its links, what it was given
    internal static string TitleOf(TextElement t)
    {
        string s = NxgnRule.Title(t.text); if (s != "") return s;
        try { return NxgnRule.Title(t.TryCast<SIText>()?.m_preStyledText); } catch { return ""; }
    }

    private static FlipView FlipOf(VisualElement e)
    {
        for (var a = e; a != null; a = a.hierarchy.parent) if (a.name == "PortalMessagesFlipView") return a.TryCast<FlipView>();
        return null;
    }

    private static PortalSight Sight(VisualElement page, VisualElement root)
    {
        var s = new PortalSight { Shown = ClubStage.Showing(page), Opacity = 1f };
        s.Visible = page.resolvedStyle.visibility == Visibility.Visible;
        for (var a = page; a != null; a = a.hierarchy.parent) s.Opacity *= a.resolvedStyle.opacity;
        var r = page.worldBound; var all = root.worldBound; var mid = r.center;
        s.Inside = r.width > 100 && r.height > 100 && mid.x > all.xMin && mid.x < all.xMax && mid.y > all.yMin && mid.y < all.yMax; s.X = r.x; s.Y = r.y;
        return s;
    }

    private static PortalSight Look(View v, VisualElement page, VisualElement root)
    {
        var s = Sight(page, root);
        if (v.Flip is not { } flip) return s;
        try
        {
            int up = flip.ActivePage; v.At = up; s.Pages = flip.PageCount;
            if (up < 0 || up >= s.Pages || flip.GetPage(up)?.Root is not { } top) return s;
            s.Up = false; for (var a = page; a != null && a.Pointer != flip.Pointer; a = a.hierarchy.parent) if (a.Pointer == top.Pointer) { s.Up = true; break; }
        }
        catch (Exception e) { s.Up = null; if (_told < 12) Out.Line("portal: FM's pages can't be asked: " + Hover.FirstLine(e.Message)); }
        return s;
    }

    // Without the titles: they name people
    private static void Tell(List<PortalSight> seen, List<View> views, int at)
    {
        if (_told >= 60) return;
        string s = ""; for (int i = 0; i < seen.Count; i++) s += $"{(i > 0 ? "; " : "")}{(i == at ? "this: " : "")}{(NxgnRule.Is(TitleOf(views[i].Title)) ? "NXGN, " : "")}{seen[i]}";
        s = $"{seen.Count} message views: {(s == "" ? "none" : s)}"; if (s == _said || _told >= 12 && !s.Contains("NXGN")) return;
        _said = s; _told++; Out.Line("portal: " + s);
    }
}
