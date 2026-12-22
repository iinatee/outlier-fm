using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// Empty slots the skin puts in FM's screens for plugin views (rework thread, 13 Dec 22:5x):
// #OlrFaIpChart / #OlrFaOopChart (Data Hub > Formation Analysis) and #OlrLoanSummary / #OlrLoanChart
// (Squad > Loans), and since 0.7.85 FM's #recommendationsOverview (Youth Setup) and the skin's #CtrlPlannerIssues
// (Squad Planner). Looked for in a screen or tab page for 3 s after it opens (Fade's panel and page hooks), so nothing
// walks the whole interface on a timer.
internal static class Slots
{
    private static readonly List<(VisualElement Root, float Until)> Roots = new();
    private static float _next;

    public static void Watch(VisualElement root)
    {
        if (root == null) return;
        for (int i = 0; i < Roots.Count; i++) if (Roots[i].Root.Pointer == root.Pointer) { Roots[i] = (root, Time.realtimeSinceStartup + 3f); return; }
        if (Roots.Count >= 10) Roots.RemoveAt(0);
        Roots.Add((root, Time.realtimeSinceStartup + 3f));
        _next = 0; _soon = Time.realtimeSinceStartup + 0.6f;
    }
    private static float _soon;

    public static void Tick(float now)
    {
        if (now < _next) return;
        _next = now + (now < _soon ? 0.04f : 0.2f);   // 0.10.15: often while a screen fills
        for (int i = Roots.Count - 1; i >= 0; i--)
        {
            var (r, until) = Roots[i];
            if (now > until || r.panel == null) { Roots.RemoveAt(i); continue; }
            if (Settings.On("FormationAnalysis")) { Find(r, "OlrFaIpChart", e => Formations.Slot(e, true)); Find(r, "OlrFaOopChart", e => Formations.Slot(e, false)); }   // 0.8.0: outlier.cfg
            if (Settings.On("Loans")) { Find(r, "OlrLoanSummary", Loans.SummarySlot); Find(r, "OlrLoanChart", Loans.ChartSlot); }
            if (Settings.On("YouthSetup")) Find(r, "recommendationsOverview", Youth.Slot);   // 0.7.85: Youth Setup's First Team Candidates (FM's own name)
            if (Settings.On("SquadPlanner")) Find(r, "CtrlPlannerIssues", Planner.Slot);       // 0.7.85: Squad Planner's issues column (the skin's)
        }
    }

    private static void Find(VisualElement root, string name, Action<VisualElement> found)
    {
        VisualElement e = null;
        try { e = root.name == name ? root : root.Q(name, (string)null); } catch { }
        if (e != null) { try { found(e); } catch (Exception ex) { if (_errNotes++ < 6) Out.Line($"slots: #{name}: {Hover.FirstLine(ex.Message)}"); } }   // 0.7.78: capped
    }
    private static int _errNotes, _clickNotes;

    // The FM table nearest above/around a slot: the first ancestor (up to 6 levels) whose subtree holds one.
    internal static StreamedListView TableNear(VisualElement slot, string name = null)
    {
        var a = slot.hierarchy.parent;
        for (int up = 0; up < 7 && a != null; up++, a = a.hierarchy.parent)
        {
            var t = FindTable(a, 0, name);
            if (t != null) return t;
        }
        return null;
    }

    private static StreamedListView FindTable(VisualElement e, int d, string name)
    {
        if (e == null || d > 14) return null;
        var t = e.TryCast<StreamedListView>();
        if (t != null && (name == null || e.name == name)) return t;
        for (int i = 0; i < e.hierarchy.childCount; i++)
        {
            var r = FindTable(e.hierarchy[i], d + 1, name);
            if (r != null) return r;
        }
        return null;
    }

    // Read several paths from one FM value: the first that answers with something usable wins.
    internal static void Text(List<(Bindings.Key, Bindings.ValueChangedCallback)> handles, TypedValue src, string[] paths, Action<string, string> sink)
    {
        bool done = false;
        foreach (var p in paths)
        {
            var path = p;
            handles.Add(Fm.Request(src, path, v =>
            {
                if (done || v == null) return;
                string s = null;
                try { s = v.AsString(); } catch { }
                s = Fm.Text(s ?? "");
                if (s.Length == 0 || s.StartsWith("FM.") || s.StartsWith("SI.")) return;
                bool letter = false;
                foreach (var ch in s) if (char.IsLetter(ch)) { letter = true; break; }
                if (!letter) return;
                done = true;
                sink(s, path);
            }));
        }
    }

    internal static void Num(List<(Bindings.Key, Bindings.ValueChangedCallback)> handles, TypedValue src, string[] paths, Action<float, string> sink)
    {
        bool done = false;
        foreach (var p in paths)
        {
            var path = p;
            handles.Add(Fm.Request(src, path, v =>
            {
                if (done || v == null) return;
                var x = Fm.Num(v);
                if (x == null || double.IsNaN(x.Value) || double.IsInfinity(x.Value)) return;
                done = true;
                sink((float)x.Value, path);
            }));
        }
    }

    internal static VisualElement Bar(VisualElement parent, float frac, Color col, float h, Color track)
    {
        var t = new VisualElement();
        t.style.height = h;
        t.style.backgroundColor = track;
        KeyFindings.Radius(t, h / 2f);
        t.style.overflow = Overflow.Hidden;
        t.pickingMode = PickingMode.Ignore;
        var f = new VisualElement();
        f.style.height = h;
        f.style.width = Length.Percent(Mathf.Clamp01(float.IsNaN(frac) ? 0 : frac) * 100f);
        f.style.backgroundColor = col;
        KeyFindings.Radius(f, h / 2f);
        f.pickingMode = PickingMode.Ignore;
        t.Add(f);
        parent.Add(t);
        return t;
    }

    internal static VisualElement Box(VisualElement parent)
    {
        var b = new VisualElement();
        b.style.backgroundColor = KeyFindings.Hex(0x141B24);
        KeyFindings.Border(b, 1, KeyFindings.Hex(0x2B3644));
        KeyFindings.Radius(b, 6);
        b.style.paddingLeft = 12; b.style.paddingRight = 12; b.style.paddingTop = 9; b.style.paddingBottom = 9;
        parent.Add(b);
        return b;
    }

    internal static void Click(VisualElement el, Action a, List<object> keep)
    {
        el.AddToClassList("HasSIClickable");
        el.pickingMode = PickingMode.Position;
        Action<PointerDownEvent> h = e => { try { if (e.button == 0) a(); } catch (Exception ex) { if (_clickNotes++ < 6) Out.Line("slots: click " + Hover.FirstLine(ex.Message)); } };
        var d = DelegateSupport.ConvertDelegate<EventCallback<PointerDownEvent>>(h);
        keep.Add(h); keep.Add(d);
        el.RegisterCallback(d);
    }
}
