using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// The line at the foot of FM's Preferences (Nathan 25 Dec 2026 22:53, "A: Two columns, no boxes"): the setting under the mouse, and what FM says about it.
// FM's explanations stay where they are in its rows, seen through and without room of their own while this works (class olr-own-help on the window,
// tactics.uss); their words are read from there, in FM's language. Not display: none, as in 0.36.0: FM writes no words into what isn't displayed. The names, the explanations and the line itself (#OlrPrefHelp: two texts) are marked by preferences.py.
// Anything wrong: the class goes, and the explanations are in the rows again. Log: "prefhelp:".
internal static class PrefHelp
{
    private const string Own = "olr-own-help", Name = "olr-pref-name", About = "olr-pref-about", Line = "OlrPrefHelp", Row = "olr-pref-row", Item = "olr-pref-item", Chapter = "OlrPrefChapter", Chosen = "buttongroup__button--active";
    internal const string Column = "OlrMatchPrefList";                   // one of the columns of the settings during a match (matchprefs.py): they have one line between them

    private static VisualElement _panel, _at, _was;                    // FM's window; what is under the mouse, and what was when the line was last written
    private static Vector2 _mouse;
    private static int _moves, _notes, _faults, _empty;
    private static bool _off, _filled;
    private static readonly List<object> Keep = new();

    private static void Note(string s) { if (_notes++ < 10) Out.Line("prefhelp: " + s); }

    // Every time FM opens Preferences (PrefPage.Opened), or the settings during a match (MatchPrefs.Opened)
    internal static void Opened(VisualElement panel)
    {
        try
        {
            panel.EnableInClassList(Own, !_off);
            if (_panel != null && _panel.Pointer == panel.Pointer) return;
            Dark(); _panel = panel; _at = _was = null;
            Action<PointerMoveEvent> move = e => { try { _mouse = e.position; _moves++; _at = e.target?.TryCast<VisualElement>(); } catch { } };
            Action<PointerLeaveEvent> gone = _ => { try { _was = _at = null; foreach (var g in Rows) g.On = false; } catch { } };
            var dg = DelegateSupport.ConvertDelegate<EventCallback<PointerLeaveEvent>>(gone);
            var d = DelegateSupport.ConvertDelegate<EventCallback<PointerMoveEvent>>(move);
            Keep.Clear(); Keep.Add(move); Keep.Add(d); Keep.Add(gone); Keep.Add(dg);
            panel.RegisterCallback(d, TrickleDown.TrickleDown); panel.RegisterCallback(dg);
        }
        catch (Exception e) { Fault(e, true); }
    }

    // The mouse has moved since the caller last asked: where it is (PrefPage, for the Outlier tab's own line)
    internal static bool Moved(ref int seen, out Vector2 at) { at = _mouse; bool now = seen != _moves; seen = _moves; return now; }

    // The row that is lit comes and goes: in every frame
    internal static bool Moving { get { foreach (var g in Rows) if (!g.On || g.K < 1) return true; return false; } }
    internal static void Between() { try { Light(); } catch (Exception e) { Dark(); Fault(e, ++_faults >= 3); } }

    internal static void Tick()
    {
        if (_off || _at == null || _was != null && _was.Pointer == _at.Pointer) return;
        try
        {
            _was = _at;
            if (_panel.panel == null || _at.panel == null) { _at = _was = null; return; }
            Over(_at);
            // the line of this page: beside one of the elements round what is under the mouse
            VisualElement top = _at, line = null; bool row = false;
            for (; top != null; top = top.hierarchy.parent)
            {
                for (int i = top.hierarchy.childCount - 1; i >= 0 && line == null; i--) if (top.hierarchy[i].name == Line) line = top.hierarchy[i];
                row |= top.ClassListContains(Row);
                // between the settings, or on a camera or a kind of highlights: what was said last stays
                if (line == null && top.name == Column) { if (!row) return; line = _panel.Q(Line, (string)null); }
                if (line != null || top.Pointer == _panel.Pointer) break;
            }
            if (line == null) return;                                   // the tabs, the buttons under the page, the Outlier tab
            var (name, about) = PrefHelpRule.Of(new Live(), new El(_at), new El(top));
            string words = Text(about);
            // some settings have an empty one; that none ever has words means that FM doesn't fill them while they are out of sight
            if (words != "") _filled = true; else if (about != null && !_filled && ++_empty >= 12) { Note("FM's explanations have no words while they are out of sight: in the rows again"); Stop(); }
            Say(line, 0, Text(name)); Say(line, 1, words);
        }
        catch (Exception e) { Fault(e, ++_faults >= 3); }
    }

    // The row under the mouse is lit, with a bar at its left (Nathan 26 Dec 2026, on 0.37: "slightly more apparent which setting is being selected - slight
    // hover like the start menu but not as exaggerated"). preferences.py gives each row the class and the room for it; here are only the two colours,
    // which come and go in a moment. A setting that can't be used now is not lit. The sections at the left of Detailed too (on 0.39.1: "Headers down the
    // left should also highlight"), but for the one that is open, which has its own colours from the sheet; so has a section's name in All Preferences.
    private const float Lit = 0.13f, For = 0.09f;
    private sealed class Glow { public VisualElement E; public float K; public bool On, Item; }
    private static readonly List<Glow> Rows = new();

    private static void Over(VisualElement at)
    {
        VisualElement row = null; bool item = false;
        for (var e = at; e != null && e.Pointer != _panel.Pointer; e = e.hierarchy.parent)
            if (e.ClassListContains(Row) || (item = e.ClassListContains(Item))) { if (e.enabledInHierarchy && !(item && (e.name == Chapter || e.ClassListContains(Chosen)))) row = e; break; }
        bool there = false;
        foreach (var g in Rows) { g.On = row != null && g.E.Pointer == row.Pointer; there |= g.On; }
        if (row != null && !there) Rows.Add(new Glow { E = row, On = true, Item = item });
    }

    private static void Light()
    {
        if (Rows.Count == 0) return;
        if (_panel?.panel == null) { Dark(); return; }
        float step = Fade.Enabled ? Beat.Step / For : 1;
        for (int i = Rows.Count - 1; i >= 0; i--)
        {
            var g = Rows[i];
            if (g.Item && g.E.ClassListContains(Chosen)) { Bare(g.E); Rows.RemoveAt(i); continue; }       // it was clicked
            float k = Mathf.Clamp01(g.K + (g.On ? step : -step));
            if (k == g.K && g.On) continue;
            g.K = k; Paint(g.E, k);
            if (k <= 0 && !g.On) { if (g.Item) Bare(g.E); Rows.RemoveAt(i); }
        }
    }

    private static void Paint(VisualElement e, float k) { e.style.backgroundColor = KeyFindings.Hex(Olr.Accent, Lit * k); e.style.borderLeftColor = KeyFindings.Hex(Olr.Accent, k); }
    private static void Bare(VisualElement e) { e.style.backgroundColor = StyleKeyword.Null; e.style.borderLeftColor = StyleKeyword.Null; }     // the sheet's again
    private static void Dark() { foreach (var g in Rows) try { if (g.Item) Bare(g.E); else Paint(g.E, 0); } catch { } Rows.Clear(); }

    private static string Text(El e) => e?.E.TryCast<TextElement>()?.text?.Trim() ?? "";
    private static void Say(VisualElement line, int i, string s)
    {
        if (i < line.hierarchy.childCount && line.hierarchy[i].TryCast<TextElement>() is { } t && t.text != s) t.text = s;
    }

    private static void Fault(Exception e, bool stop) { Note((stop ? "off for this session: " : "fault: ") + Settings.FirstLine(e.Message)); if (stop) Stop(); }
    private static void Stop() { _off = true; Dark(); try { _panel?.RemoveFromClassList(Own); } catch { } }

    // An element, the same one whenever FM's is
    private sealed class El
    {
        public readonly VisualElement E;
        public El(VisualElement e) => E = e;
        public override bool Equals(object o) => o is El x && x.E.Pointer == E.Pointer;
        public override int GetHashCode() => E.Pointer.GetHashCode();
    }

    private sealed class Live : PrefHelpRule.ITree<El>
    {
        public El Parent(El e) => e.E.hierarchy.parent is { } p ? new El(p) : null;
        public List<El> Names(El e) => All(e, Name);
        public List<El> Abouts(El e) => All(e, About);
        private static List<El> All(El e, string of)
        {
            var o = new List<El>(); if (e.E.ClassListContains(of)) o.Add(e);
            var l = e.E.Query<VisualElement>((string)null, of).ToList();
            for (int i = 0; i < l.Count; i++) if (l[i].Pointer != e.E.Pointer) o.Add(new El(l[i]));
            return o;
        }
    }
}
