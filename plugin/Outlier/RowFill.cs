using System;
using System.Collections.Generic;
using HarmonyLib;
using SI.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// 0.12: pages of tiles fill the screen from just under the top bar to its foot (Nathan 23 Dec 03:22: "the bottom 5% of the
// screen or so goes unused"). FM counts how many whole rows of its square tiles go into a page and centres them, so what is
// left over stood empty above and below. Here each grid's own cell height is made larger until the rows fill the page (RowFit);
// columns, the number of rows and which template a tile gets stay FM's, for FM counts those by its settings, not by this.
//  * Only pages beside Outlier's page list, and grids inside a tile that has grown with its page. Matches, team selection,
//    cards and pop-ups keep FM's rows.
//  * And the four pages that open over a match, Tactics, Set Pieces, Penalties and Opposition Instructions (Nathan 25 Dec 2026: "They could each use the extra
//    space at the bottom", "Fill out the bottom of the screen"): 804 of the 897 units under the match's bar were theirs, 47 stayed empty over them and 46 under.
//  * FM gives a grid its cell height when it is put up, and places tiles by it whenever it builds the grid. So the height is
//    set right before a build; when the page changes size without a build, or FM gives the height again, the tiles are placed anew.
internal static class RowFill
{
    private static bool _on;
    private static int _faults, _notes;
    private static readonly HashSet<string> Told = new();

    public static void Install(Harmony h)
    {
        var grid = typeof(GridLayoutElementBase);
        h.Patch(AccessTools.Method(grid, nameof(GridLayoutElementBase.Rebuild)),
            prefix: new HarmonyMethod(typeof(RowFill), nameof(BuildPrefix)), postfix: new HarmonyMethod(typeof(RowFill), nameof(BuildPostfix)));
        h.Patch(AccessTools.Method(grid, nameof(GridLayoutElementBase.__ctor_b__264_0)),   // the grid's own GeometryChangedEvent
            postfix: new HarmonyMethod(typeof(RowFill), nameof(Changed)));
        h.Patch(AccessTools.Method(typeof(FixedAspectGridLayoutElement), nameof(FixedAspectGridLayoutElement.UpdateCellSize)),
            postfix: new HarmonyMethod(typeof(RowFill), nameof(Given)));
        _on = true;
    }

    private static void BuildPrefix(GridLayoutElementBase __instance, ref bool __state) => __state = Set(__instance);

    // FM sizes the element that holds the tiles only when the number of rows or columns changes
    private static void BuildPostfix(GridLayoutElementBase __instance, bool __state) { if (__state) Place(__instance); HomeSite.Placed(__instance); }

    private static void Changed(GridLayoutElementBase __instance) { if (Set(__instance)) Place(__instance); HomeSite.Placed(__instance); }

    private static void Given(FixedAspectGridLayoutElement __instance) { if (Set(__instance)) Place(__instance); HomeSite.Placed(__instance); }

    // True when the grid's cell height was changed.
    private static bool Set(GridLayoutElementBase g)
    {
        if (!_on || g == null) return false;
        try
        {
            if (g.TryCast<FixedAspectGridLayoutElement>() == null) return false;
            var s = g.GridLayoutSettings;
            if (s == null || g.m_layout == null || g.m_content == null || g.ActiveGridComposition == null) return false;
            var cell = s.CellSize; var now = g.CellSize;
            int want = Want(g, s, cell);
            if (now.y == want && now.x == cell.x) return false;
            g.m_cellSize = new Vector2Int(cell.x, want);
            return true;
        }
        catch (Exception e) { Fault(e); return false; }
    }

    private static int Want(GridLayoutElementBase g, GridLayoutSettings s, Vector2Int cell)
    {
        var up = g.hierarchy.parent;
        if (up == null || g.FitHeightToContent || !g.IsRuntimeMode) return cell.y;
        bool over = !Rail.Beside && OverMatch(up); if (!Rail.Beside && !over) return cell.y;
        var box = up.resolvedStyle; var own = g.resolvedStyle; var c = g.m_content.resolvedStyle;
        float w = box.width, h = box.height;
        if (float.IsNaN(w) || float.IsNaN(h) || h <= 0f) return cell.y;       // not laid out yet: Changed comes with the first layout
        if (!RowFit.Page(w, h) && !(g.IgnoreOuterPadding && Grown(up))) return cell.y;
        int number = g.GetPotentialGridSize().y;
        if (g.IgnoreOuterPadding && (g.ActiveGridComposition.name ?? "").StartsWith("DataHubLastMatchKeyFindings", StringComparison.Ordinal) && Seen(up, out float seen))
        {
            number = Math.Max(number, 8);                                      // two rows of graphs, four of FM's high each and more where they fit
            seen -= c.marginTop + c.marginBottom + own.paddingTop + own.paddingBottom + own.marginTop + own.marginBottom;
            int fit = RowFit.Whole(cell.y, s.Spacing.y, 0, number, seen);
            if (_notes < 40 && Told.Add($"{w:0}x{seen:0}/{number}s")) { _notes++; Out.Line($"rowfill: {seen:0} seen of a scrolling part {w:0} wide, {number} rows of {cell.y}, now of {fit} = {RowFit.High(fit, s.Spacing.y, 0, number)}"); }
            return fit;
        }
        float mine = g.layout.height;                                          // never past the grid's own box, where it scrolls
        if (mine > 0f && mine < h) h = mine;
        h -= c.marginTop + c.marginBottom + own.paddingTop + own.paddingBottom;
        int rows = number, around = g.IgnoreOuterPadding ? 0 : 2 * s.Padding.y;
        int want = RowFit.Cell(cell.y, s.Spacing.y, around, rows, h);
        if ((_notes < 40 || over) && Told.Add($"{w:0}x{h:0}/{rows}{over}"))
        {
            _notes++;
            Out.Line($"rowfill: {(over ? "over a match, " : "")}{w:0} x {h:0}, {rows} rows of {cell.y} = {RowFit.High(cell.y, s.Spacing.y, around, rows)}, now of {want} = {RowFit.High(want, s.Spacing.y, around, rows)}");
        }
        return want;
    }

    // How much is seen of the scrolling part that holds this grid and nothing else (Last Match's graphs)
    private static bool Seen(VisualElement up, out float height)
    {
        height = 0f;
        for (int i = 0; up != null && i < 9; up = up.hierarchy.parent, i++)
        {
            var sv = up.TryCast<ScrollView>();
            if (sv == null) continue;
            height = sv.contentViewport.layout.height;
            if (float.IsNaN(height) || height <= 300f) return false;
            // What scrolls is only as high as what is in it, and a grid in there never gets more than its own rows: it is as high as what is
            // seen, and FM counts its rows from that (0.20: 640 of 770, with small pitches over an empty strip)
            var all = sv.contentContainer.style;
            if (all.minHeight.value.value != height) all.minHeight = height;
            return true;
        }
        return false;
    }

    // In one of the match's own four pages. Asked only when a grid is built or changes size
    private static bool OverMatch(VisualElement e)
    {
        if (!MatchMode.Live || Settings.PartOff("matchfill")) return false;
        for (; e != null; e = e.hierarchy.parent) if (MatchOutRule.Button(e.name) != "") return true;
        return false;
    }

    // Inside a tile whose own grid has been given higher rows.
    private static bool Grown(VisualElement e)
    {
        for (; e != null; e = e.hierarchy.parent)
        {
            var g = e.TryCast<GridLayoutElementBase>();
            if (g != null) return g.GridLayoutSettings != null && g.CellSize.y > g.GridLayoutSettings.CellSize.y;
        }
        return false;
    }

    internal static void Place(GridLayoutElementBase g)
    {
        try
        {
            if (g.GridElements == null) return;
            g.UpdateBounds();
            g.RefreshGridElements();
        }
        catch (Exception e) { Fault(e); }
    }

    private static void Fault(Exception e)
    {
        if (_faults++ < 3) Out.Line("rowfill: " + Settings.FirstLine(e.Message));
        if (_faults == 3) { _on = false; Out.Line("rowfill: off for this session, new pages have FM's rows"); }
    }
}
