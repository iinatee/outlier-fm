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
    private static float _t0, _next, _scanAt, _rootLaid = -1, _collectAt;
    private static readonly float[] Exists = new float[8], Laid = new float[8], Filled = new float[8];
    private static readonly VisualElement[] El = new VisualElement[8];
    private static int _cards, _lines;
    private static bool _summed;

    private static void Line(string s) { if (_lines++ < 24) Out.Line("proctime: " + s); }   // 0.7.62: 24 (was 120; L16 closed, log budget)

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
        while (st.Count > 0 && n++ < 4000)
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
        RevealAll();
        _root = c; _t0 = now; _rootLaid = -1; _summed = false; _cards++; _collectAt = 0;
        for (int i = 0; i < 8; i++) { Exists[i] = Laid[i] = Filled[i] = -1; El[i] = null; }
        // A1214-L22 (Nathan 19:56 "The continue pop up needs to be smoother, still"): the card eases in over 0.12 s
        // from the moment it is seen (never waiting for data); not on a slow frame.
        bool slow = Time.unscaledDeltaTime > 0.05f;
        // starts at 0.5, not 0: FM can stall frames right after showing the card (L16), and a stalled frame must
        // never hold the card faint
        bool eased = !slow && Fade.In(c, 0.12f, 0.5f);
        if (_smoothNotes++ < 4) Out.Line($"proc: card #{_cards} {(eased ? "eases in over 0.12 s" : slow ? "shown at once (slow frame " + (Time.unscaledDeltaTime * 1000).ToString("0") + " ms)" : "shown at once (opacity already set by something else)")}");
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
            RevealAll();
            _root = null;
            return;
        }
        if (_rootLaid < 0 && _root.layout.width > 1 && _root.layout.height > 1) { _rootLaid = now; Line($"card #{_cards} first layout {_root.layout.width:0}x{_root.layout.height:0} at {ms(now)} ms (frame {Time.frameCount})"); }
        bool missing = false;
        for (int i = 0; i < 8; i++) if (Filled[i] < 0 && (El[i] == null || El[i].panel == null)) missing = true;
        if (missing && now >= _collectAt) { _collectAt = now + 0.1f; Collect(); }   // one walk of the card for all missing tiles (0.7.59: at most every 0.1 s)
        for (int i = 0; i < 8; i++)
        {
            if (Filled[i] >= 0) continue;
            if (El[i] == null || El[i].panel == null) continue;
            var e = El[i];
            if (Exists[i] < 0) { Exists[i] = now; if (!HasContent(e)) HideContent(i, e, now); }
            if (Laid[i] < 0 && e.layout.width > 1 && e.layout.height > 1) Laid[i] = now;
            if (Laid[i] >= 0 && HasContent(e)) { Filled[i] = now; RevealContent(i, true); }
        }
        // never leave a tile's content hidden: 1.2 s at most
        for (int i = 0; i < 8; i++) if (Hidden[i] != null && now - HiddenAt[i] > 1.2f) { if (_smoothNotes++ < 8) Out.Line($"proc: {Tiles[i]} content shown after the 1.2 s limit (no content seen)"); RevealContent(i, false); }
        if (!_summed && Array.TrueForAll(Filled, f => f >= 0)) { _summed = true; Summary(now, null); }
    }

    // ---- A1214-L22 tile content fade ----
    // A tile's content = the children of its first multi-child container that do not hold its title; hidden
    // (opacity 0, layout untouched) when the tile is first seen empty, faded in over 0.15 s when its content shows.
    private static readonly List<VisualElement>[] Hidden = new List<VisualElement>[8];
    private static readonly float[] HiddenAt = new float[8];
    private static int _smoothNotes;

    private static bool HasTitle(VisualElement e, int d)
    {
        if (e == null || d > 4) return false;
        if (e.name == "title-text" || e.name == "Header" || e.name == "header") return true;
        for (int i = 0; i < e.hierarchy.childCount; i++) if (HasTitle(e.hierarchy[i], d + 1)) return true;
        return false;
    }

    private static void HideContent(int i, VisualElement tile, float now)
    {
        var box = tile;
        for (int d = 0; d < 5 && box.hierarchy.childCount == 1; d++) box = box.hierarchy[0];
        if (box.hierarchy.childCount < 2) return;   // no title/content split found: the tile shows as FM draws it
        var parts = new List<VisualElement>();
        for (int k = 0; k < box.hierarchy.childCount; k++)
        {
            var c = box.hierarchy[k];
            if (HasTitle(c, 0)) continue;
            if (c.style.opacity.keyword != StyleKeyword.Null) continue;   // someone else's opacity: leave it
            parts.Add(c);
        }
        if (parts.Count == 0 || parts.Count == box.hierarchy.childCount) return;   // only hide when a title stays visible
        foreach (var c in parts) c.style.opacity = 0f;
        Hidden[i] = parts; HiddenAt[i] = now;
    }

    private static void RevealContent(int i, bool fade)
    {
        var parts = Hidden[i];
        if (parts == null) return;
        Hidden[i] = null;
        bool slow = Time.unscaledDeltaTime > 0.05f;
        int faded = 0;
        foreach (var c in parts)
        {
            try
            {
                c.style.opacity = new StyleFloat(StyleKeyword.Null);
                if (fade && !slow && c.panel != null && Fade.In(c, 0.15f, 0.2f)) faded++;
            }
            catch { }
        }
        if (_smoothNotes++ < 8) Out.Line($"proc: {Tiles[i]} content {(faded > 0 ? "fades in over 0.15 s" : "shown at once")} ({parts.Count} part(s))");
    }

    private static void RevealAll() { for (int i = 0; i < 8; i++) RevealContent(i, false); }

    private static bool HasContent(VisualElement tile)
    {
        var st = new Stack<VisualElement>();
        st.Push(tile);
        int n = 0;
        while (st.Count > 0 && n++ < 800)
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
