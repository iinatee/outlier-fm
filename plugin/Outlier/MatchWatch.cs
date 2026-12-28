using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// 0.19.1. The owner on 0.19: "The menu keeps flashing when playing the match." Nothing in that session's log says what came and went, and
// Outlier's own work was 0.04 ms a frame. So, during a match: which of the page's and the bars' parts FM hides, greys out or fills again,
// and when. It only looks, at eight things a frame, and writes at most Lines lines a match and one count when the match ends.
internal static class MatchWatch
{
    private const int Lines = 60;
    private sealed class Part
    {
        public string Element, Shown, Gone; public Func<VisualElement, bool> Is;
        public VisualElement E; public bool Known, Was; public float At, Next; public int Times, Short;
    }

    private static readonly Part[] Parts =
    {
        new() { Element = "OlrPaused", Shown = "the page with both teams shown", Gone = "that page hidden", Is = e => e.areAncestorsAndSelfDisplayed },
        new() { Element = "CanModifyTacticsEnabled", Shown = "the menu bar open to him", Gone = "the menu bar greyed out", Is = e => e.enabledInHierarchy },
        new() { Element = "NoPendingChanges", Shown = "the menu bar shown", Gone = "the menu bar hidden", Is = e => e.areAncestorsAndSelfDisplayed },
        new() { Element = "stats-visible", Shown = "the figures' button shown", Gone = "the figures' button hidden", Is = e => e.areAncestorsAndSelfDisplayed },
        new() { Element = "OlrCommentary", Shown = "the commentary shown", Gone = "the commentary hidden", Is = e => e.areAncestorsAndSelfDisplayed && e.resolvedStyle.visibility == Visibility.Visible },
        new() { Element = "OlrMan", Shown = "a player's row filled", Gone = "a player's row empty", Is = Filled },
        new() { Element = "OlrClub", Shown = "a club's row filled", Gone = "a club's row empty", Is = Filled },
        new() { Element = "PlayersList", Shown = "the squad bar shown", Gone = "the squad bar hidden", Is = e => e.areAncestorsAndSelfDisplayed },
    };

    private static float _look, _since; private static int _lines, _errs, _turn; private static bool _on;

    // A row's longest word is its name: none while FM fills it again.
    private static bool Filled(VisualElement e)
    {
        var words = new Stack<VisualElement>(); words.Push(e); int n = 0;
        while (words.Count > 0 && n++ < 60)
        {
            var x = words.Pop();
            if (x.TryCast<TextElement>() is { } t && (t.text?.Length ?? 0) > 3) return true;
            for (int i = 0; i < x.hierarchy.childCount; i++) words.Push(x.hierarchy[i]);
        }
        return false;
    }

    public static void Tick(float now)
    {
        if (!MatchMode.Live) { if (_on) End(); return; }
        if (_errs > 3) return;
        try
        {
            if (!_on) { _on = true; _since = now; _lines = 0; _look = 0; foreach (var p in Parts) { p.E = null; p.Known = false; p.Times = p.Short = 0; p.Next = 0; } }
            // one of the missing is looked for at a time: that goes through all of FM's screens
            Part find = null;
            if (now >= _look) { _look = now + 0.4f; for (int i = 0; i < Parts.Length && find == null; i++) { _turn = (_turn + 1) % Parts.Length; if (Parts[_turn].E == null) find = Parts[_turn]; } }
            foreach (var p in Parts)
            {
                if (p.E != null && p.E.panel == null) { p.E = null; p.Known = false; }
                if (p.E == null) { if (find == p) p.E = Census.Find(p.Element); if (p.E == null) continue; }
                if (now < p.Next) continue;
                if (p.Is == Filled) { p.Next = now + 0.04f; if (!p.E.areAncestorsAndSelfDisplayed) continue; }
                bool here = p.Is(p.E);
                if (!p.Known) { p.Known = true; p.Was = here; p.At = now; continue; }
                if (here == p.Was) continue;
                float held = now - p.At; p.Was = here; p.At = now; p.Times++; if (held < 1f) p.Short++;
                if (_lines++ < Lines) Out.Line($"matchwatch: {(here ? p.Shown : p.Gone)} after {held:0.00} s");
            }
        }
        catch (Exception e) { _errs++; Out.Line("matchwatch: " + Settings.FirstLine(e.Message)); }
    }

    private static void End()
    {
        _on = false; var said = new List<string>();
        foreach (var p in Parts) { if (p.Times > 0) said.Add($"{p.Element} {p.Times} times, {p.Short} of them within a second"); p.E = null; }
        Out.Line($"matchwatch: in {(Time.realtimeSinceStartup - _since) / 60f:0.0} min came or went: {(said.Count > 0 ? string.Join("; ", said) : "nothing")}");
    }
}
