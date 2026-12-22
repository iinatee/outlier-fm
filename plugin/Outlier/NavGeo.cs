using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// Diagnostic for the skin thread (13 Dec 22:38: bookmarks "move up slightly on some screens"): when FM
// opens a screen, and again about a second later, one "navgeo:" line with where the secondary nav bar,
// its bookmarks slot, list, first button and popup widget sit, and the list's translate. Logged only when
// something differs from the last line. Read-only.
internal static class NavGeo
{
    private static VisualElement _top, _opened;   // _opened: the last one opened; it may join its panel only after that
    internal static VisualElement Top => _top ??= _opened?.panel?.visualTree;   // the root of the panel FM's screens are in
    private static string _screen = "?", _last;
    private static readonly List<float> Due = new();
    private static int _lines;

    public static void Opened(VisualElement screen)
    {
        if (screen == null) return;
        _opened = screen;
        _top = screen.panel?.visualTree ?? _top;
        _screen = string.IsNullOrEmpty(screen.name) ? screen.GetType().Name : screen.name;
        float now = Time.realtimeSinceStartup;
        Due.Add(now + 0.15f);
        Due.Add(now + 1.1f);
    }

    public static void Tick(float now)
    {
        if (Due.Count == 0 || _top == null || _lines >= 150) return;
        bool go = false;
        for (int i = Due.Count - 1; i >= 0; i--) if (now >= Due[i]) { Due.RemoveAt(i); go = true; }
        if (!go) return;
        try
        {
            var bar = _top.Q("SecondaryNavigationBarTabs", (string)null);
            var pad = bar?.Q(null, "secondary-navigation-padding-box");
            var slot = _top.Q(null, "olr-bookmarks-slot");
            var list = _top.Q("BookmarksList", (string)null);
            var btn = list?.Q(null, "bookmarks-button");
            var pop = _top.Q("BookmarksPopupWidget", (string)null);
            string tr = "-";
            if (list != null)
            {
                var t = list.resolvedStyle.translate;
                tr = $"{t.x.ToString("0.##", CultureInfo.InvariantCulture)},{t.y.ToString("0.##", CultureInfo.InvariantCulture)}";
            }
            string body = $"tabs {R(bar)} | pad {R(pad)} | slot {R(slot)} | list {R(list)} translate {tr} | button {R(btn)} | popup {R(pop)}";
            if (body == _last) return;
            _last = body;
            _lines++;
            Out.Line($"navgeo: [{_screen}] {body}");
        }
        catch (Exception e) { if (_lines++ < 150) Out.Line("navgeo: " + e.Message); }
    }

    private static string R(VisualElement e)
    {
        if (e == null) return "none";
        var r = e.worldBound;
        if (float.IsNaN(r.width)) return "unlaid";
        string F(float v) => v.ToString("0.#", CultureInfo.InvariantCulture);
        return $"{F(r.x)},{F(r.y)} {F(r.width)}x{F(r.height)}{(e.resolvedStyle.display == DisplayStyle.None ? " hidden" : "")}";
    }
}
