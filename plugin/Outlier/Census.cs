using System;
using System.Collections.Generic;
using System.Text;
using FM.UI;
using SI.Bindable;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// Names what is on screen, so the next panels (squad data first) can be mounted on the right element.
// Each time the screen changes it logs one "census:" line: the tile grids shown (by composition set)
// and the large tables and lists. The walk is spread across frames, a few hundred elements a frame.
internal static class Census
{
    private static readonly List<VisualElement> Roots = new();
    private static float _tipAt;
    private static Stack<(VisualElement, int)> _walk;
    private static readonly List<string> Found = new();
    private static string _last;
    private static float _next;
    private static int _lines;
    private const int PerFrame = 60, MaxLines = 80;

    public static void Seen(VisualElement e)
    {
        if (e == null) return;
        try
        {
            var r = e.panel?.visualTree;
            if (r == null) return;
            foreach (var x in Roots) if (x.Pointer == r.Pointer) return;
            if (Roots.Count < 4) Roots.Add(r);
        }
        catch { }
    }

    public static void Tick(float now)
    {
        if (Roots.Count == 0 && now >= _tipAt)
        {
            _tipAt = now + 3f;
            try { Seen(SI.Bindable.Tooltip.s_visuals?.m_contentContainer); } catch { }
        }
        if (Roots.Count == 0) return;
        try
        {
            if (_walk == null)
            {
                if (now < _next) return;
                _next = now + 2f;
                _walk = new Stack<(VisualElement, int)>();
                foreach (var r in Roots) _walk.Push((r, 0));
                Found.Clear();
            }
            for (int n = 0; n < PerFrame && _walk.Count > 0; n++)
            {
                var (e, d) = _walk.Pop();
                if (e == null || d > 60) continue;
                if (e.resolvedStyle.display == DisplayStyle.None || e.resolvedStyle.visibility == Visibility.Hidden) continue;
                if (e.name != null && e.name.StartsWith("olr-")) continue;
                Note(e);
                for (int i = e.hierarchy.childCount - 1; i >= 0; i--) _walk.Push((e.hierarchy[i], d + 1));
            }
            if (_walk.Count > 0) return;
            _walk = null;
            Found.Sort(StringComparer.Ordinal);
            string sig = string.Join(" | ", Found);
            if (sig == _last || _lines >= MaxLines) return;
            _last = sig;
            _lines++;
            Out.Line("census: " + (sig.Length > 1500 ? sig.Substring(0, 1500) + " …" : sig));
        }
        catch (Exception ex) { _walk = null; if (_lines++ < MaxLines) Out.Line("census: " + ex.Message); }
    }

    private static void Note(VisualElement e)
    {
        if (e.name == "FirstTeam") ClubSite.Notice(e);
        else if (e.name == "SelectedRightPlayerSwitch") Compare.Notice(e);
        else if (ProfileFill.Wants(e)) ProfileFill.Notice(e);
        else if (Finance.Wants(e)) Finance.Notice(e);
        else if (Staff.Wants(e)) Staff.Notice(e);
        else if (FixtureStats.Wants(e)) FixtureStats.Notice(e);
        if (e.ClassListContains("olr-lt-list")) LtDiag.Notice(e);
        string type;
        try { type = e.GetIl2CppType().Name; } catch { type = "?"; }
        if (type == "StreamedTable") TableHeads.Notice(e);
        if (Found.Count >= 40 || _lines >= MaxLines) return;
        var g = e.TryCast<ScalableBindableGridLayoutElement>();
        if (g != null)
        {
            string set = null;
            try { set = g.m_gridCompositionSet?.name; } catch { }
            Found.Add($"grid {set ?? "?"} #{e.name} {Size(e)}");
            return;
        }
        string nm = e.name ?? "";
        bool table = type.Contains("Table") || type.Contains("ListView") || type.Contains("Grid")
                     || nm.IndexOf("table", StringComparison.OrdinalIgnoreCase) >= 0;
        if (!table) return;
        var r = e.layout;
        if (float.IsNaN(r.width) || r.width < 400 || r.height < 150) return;
        Found.Add($"{type} #{nm} {Size(e)}");
    }

    private static string Size(VisualElement e)
    {
        var r = e.worldBound;
        return float.IsNaN(r.width) ? "?" : $"{r.x:0},{r.y:0} {r.width:0}x{r.height:0}";
    }
}
