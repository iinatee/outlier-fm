using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// A1214-L16 timing (Look 08:38): how fast FM's Continue/Processing card fills. For the card's root (FM panel
// ProcessingCard; the skin tags it .olr-proc) and each of its 8 grid tiles, logs "proctime:" times in ms from the
// moment the card was first seen: tile element exists, tile has non-zero layout, tile shows content (first
// non-empty text other than its title). Also the card's own first layout, its close, and whether the same card
// instance comes back on the next Continue (FM keeps it alive) or is built fresh. Polls every 50 ms only while a
// card is open; finding it costs a check of FM's opened panels (Fade hook) plus a shallow look every 0.5 s.
internal static class ProcTime
{
    private static readonly string[] Tiles = { "Incoming Messages", "News Item Main", "Calendar", "OlrTopFixtures", "OlrFixtures", "OlrLeagueTable", "OlrOpposition", "OlrInjuries" };
    private static readonly HashSet<IntPtr> SeenRoots = new();
    private static VisualElement _root;
    private static float _t0, _next, _scanAt, _rootLaid = -1;
    private static readonly float[] Exists = new float[8], Laid = new float[8], Filled = new float[8];
    private static readonly VisualElement[] El = new VisualElement[8];
    private static int _cards, _lines;
    private static bool _summed;

    private static void Line(string s) { if (_lines++ < 120) Out.Line("proctime: " + s); }

    // True for FM's processing card root (or the panel that holds it).
    internal static bool IsCard(VisualElement e)
    {
        if (e == null) return false;
        if (e.name == "ProcessingCard" || e.ClassListContains("olr-proc")) return true;
        return false;
    }

    // From Fade's OnPanelOpened hook (before any fade).
    internal static void Opened(VisualElement panel)
    {
        var c = Find(panel, 0);
        if (c != null) Track(c, "panel opened #" + panel.name, Time.realtimeSinceStartup);
    }

    internal static bool Contains(VisualElement e) => Find(e, 0) != null;

    private static void Collect()
    {
        var st = new Stack<(VisualElement, int)>();
        st.Push((_root, 0));
        int n = 0;
        while (st.Count > 0 && n++ < 8000)
        {
            var (e, d) = st.Pop();
            int k = Array.IndexOf(Tiles, e.name);
            if (k >= 0) { if (El[k] == null || El[k].panel == null) El[k] = e; continue; }   // don't walk inside tiles
            if (d > 25) continue;
            for (int i = 0; i < e.hierarchy.childCount; i++) st.Push((e.hierarchy[i], d + 1));
        }
    }

    private static VisualElement Find(VisualElement e, int d)
    {
        if (e == null || d > 5) return null;
        if (IsCard(e)) return e;
        for (int i = 0; i < e.hierarchy.childCount; i++) { var r = Find(e.hierarchy[i], d + 1); if (r != null) return r; }
        return null;
    }

    private static void Track(VisualElement c, string via, float now)
    {
        if (_root != null && _root.Pointer == c.Pointer && _root.panel != null) return;
        bool reused = SeenRoots.Contains(c.Pointer);
        SeenRoots.Add(c.Pointer);
        _root = c; _t0 = now; _rootLaid = -1; _summed = false; _cards++;
        for (int i = 0; i < 8; i++) { Exists[i] = Laid[i] = Filled[i] = -1; El[i] = null; }
        var l = c.layout;
        Line($"card #{_cards} '{c.name}' {Fm.Cls(c)} seen via {via}; {(reused ? "SAME instance as an earlier Continue (FM keeps it alive)" : "NEW instance (built for this Continue)")}; layout {l.width:0}x{l.height:0}, opacity {c.resolvedStyle.opacity:0.00}, display {c.resolvedStyle.display}, frame {Time.frameCount}");
    }

    public static void Tick(float now)
    {
        if (_root == null)
        {
            if (now < _scanAt) return;
            _scanAt = now + 0.5f;
            try
            {
                var panels = UIElementsRuntimeUtility.GetSortedPlayerPanels();
                for (int i = 0; i < panels.Count; i++)
                {
                    var c = Find(panels[i]?.visualTree, 0);
                    if (c != null && c.resolvedStyle.display != DisplayStyle.None) { Track(c, "scan", now); break; }
                }
            }
            catch { }
            return;
        }
        if (now < _next) return;
        _next = now + 0.05f;
        int ms(float t) => (int)((t - _t0) * 1000);
        if (_root.panel == null || _root.resolvedStyle.display == DisplayStyle.None)
        {
            Summary(now, _root.panel == null ? "detached" : "hidden (display none)");
            _root = null;
            return;
        }
        if (_rootLaid < 0 && _root.layout.width > 1 && _root.layout.height > 1) { _rootLaid = now; Line($"card #{_cards} first layout {_root.layout.width:0}x{_root.layout.height:0} at {ms(now)} ms (frame {Time.frameCount})"); }
        bool missing = false;
        for (int i = 0; i < 8; i++) if (Filled[i] < 0 && (El[i] == null || El[i].panel == null)) missing = true;
        if (missing) Collect();   // one walk of the card for all missing tiles
        for (int i = 0; i < 8; i++)
        {
            if (Filled[i] >= 0) continue;
            if (El[i] == null || El[i].panel == null) continue;
            if (Exists[i] < 0) Exists[i] = now;
            var e = El[i];
            if (Laid[i] < 0 && e.layout.width > 1 && e.layout.height > 1) Laid[i] = now;
            if (Laid[i] >= 0 && HasContent(e)) Filled[i] = now;
        }
        if (!_summed && Array.TrueForAll(Filled, f => f >= 0)) { _summed = true; Summary(now, null); }
    }

    private static bool HasContent(VisualElement tile)
    {
        var st = new Stack<VisualElement>();
        st.Push(tile);
        int n = 0;
        while (st.Count > 0 && n++ < 3000)
        {
            var e = st.Pop();
            if (e.resolvedStyle.display == DisplayStyle.None) continue;
            if (e.name == "title-text" || e.name == "Header" || e.name == "header") continue;
            var te = e.TryCast<TextElement>();
            if (te != null && Dump.Plain(te.text).Length > 0 && te.layout.width > 1) return true;
            for (int i = 0; i < e.hierarchy.childCount; i++) st.Push(e.hierarchy[i]);
        }
        return false;
    }

    private static void Summary(float now, string closed)
    {
        int ms(float t) => t < 0 ? -1 : (int)((t - _t0) * 1000);
        if (!_summed || closed == null)
        {
            var parts = new List<string>();
            for (int i = 0; i < 8; i++) parts.Add($"{Tiles[i]} exists {Fmt(ms(Exists[i]))} laid {Fmt(ms(Laid[i]))} content {Fmt(ms(Filled[i]))}");
            Line($"card #{_cards} tiles (ms from first sight): " + string.Join(" | ", parts));
        }
        if (closed != null) Line($"card #{_cards} closed ({closed}) after {ms(now)} ms; card layout at {Fmt(ms(_rootLaid))} ms");
    }

    private static string Fmt(int v) => v < 0 ? "never" : v.ToString();
}
