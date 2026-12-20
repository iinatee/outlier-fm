using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using SI.Bindable;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// FM's pop-up on a scatter graph point (the player or club card: picture, name, the two values) in the
// Outlier look (Nathan 13 Dec 22:13: "Restyle this data hub player pop up").
//
// FM shows every tooltip in one shared frame (Tooltip.s_visuals). When the tooltip being shown belongs to
// a point of an FM scatter chart, the frame gets the Outlier tip look (deep slate, soft outline, accent
// bar), the name and labels Outlier's text colours, each value its band colour with its percentile
// among the points plotted under it, and one line saying what the percentiles are against. Every other
// tooltip (the player hover card above all) gets FM's frame back untouched: the frame styles are cleared
// on every Show before anything is decided.
internal static class ScatterPop
{
    private const string Mark = "olr-pop";
    private static Tooltip _tip;
    private static FM.UI.FMScatterChart _chart;
    private static float _since;
    private static string _sig;
    private static int _notes;
    private static bool _chainLogged;
    private static readonly List<VisualElement> Styled = new();

    private static readonly Color Deep = KeyFindings.Hex(0x0F151D, 0.97f), LineC = KeyFindings.LineStrong;

    // From Hover's Tooltip.Visuals.Show postfix, for every tooltip FM shows.
    public static void Shown(Tooltip tip)
    {
        Unstyle();
        _tip = null; _chart = null; _sig = null;
        if (tip == null) return;
        VisualElement from = null;
        try { from = tip.Target; } catch { }
        from ??= tip;
        for (var a = from; a != null; a = a.hierarchy.parent)
        {
            var c = a.TryCast<FM.UI.FMScatterChart>();
            if (c == null) continue;
            _tip = tip;
            _chart = c;
            _since = Time.realtimeSinceStartup;
            if (_notes++ < 12) Out.Line("pop: scatter point pop-up shown");
            Tick(_since);
            return;
        }
        // Not under a scatter chart: log where a few tooltips live, in case FM's scatter pop-ups sit elsewhere.
        if (_misses++ < 6)
        {
            var chain = new List<string>();
            int up = 0;
            for (var a = from; a != null && up < 7; a = a.hierarchy.parent, up++) chain.Add($"#{a.name} {a.GetType().Name}");
            Out.Line("pop: tooltip not on a scatter chart: " + string.Join(" < ", chain));
        }
    }
    private static int _misses;

    public static void Tick(float now)
    {
        if (_tip == null) return;
        try
        {
            var vis = Tooltip.s_visuals;
            var content = vis?.m_contentContainer;
            if (content == null || content.panel == null) { Drop(); return; }
            bool active = false;
            try { active = vis.ActiveTooltip != null && vis.ActiveTooltip.Pointer == _tip.Pointer && vis.IsVisible; } catch { }
            if (!active)
            {
                if (now - _since > 0.5f) Drop();   // FM may flag it visible a frame after Show
                return;
            }
            var texts = Texts(content);
            var values = texts.Where(t => t.ClassListContains("body-md-strong")).ToList();
            if (values.Count < 2) { if (now - _since > 2f) Drop(); return; }
            float? x = Parse(values[0].text), y = Parse(values[1].text);
            if (x == null || y == null) { if (now - _since > 2f) Drop(); return; }
            string sig = values[0].text + "|" + values[1].text;
            if (sig == _sig) return;
            _sig = sig;
            Apply(vis, content, texts, values, x.Value, y.Value);
        }
        catch (Exception e) { if (_notes++ < 10) Out.Line("pop: " + e.Message); Drop(); }
    }

    private static void Drop()
    {
        _tip = null; _chart = null; _sig = null;
    }

    private static void Apply(Tooltip.Visuals vis, VisualElement content, List<TextElement> texts, List<TextElement> values, float x, float y)
    {
        // The points under the pop-up, and which one it is.
        var pts = _chart.ChartData?.DataPoints;
        int n = pts?.Count ?? 0;
        var xs = new List<float>(); var ys = new List<float>();
        var els = new List<VisualElement>();
        int me = -1; bool own = false;
        float best = float.MaxValue;
        for (int i = 0; i < n; i++)
        {
            var p = pts[i];
            if (p == null) continue;
            xs.Add(p.Value.x); ys.Add(p.Value.y);
            VisualElement el = null;
            try { el = p.ChartPoint?.m_element; } catch { }
            els.Add(el);
            if (el != null && IsAncestor(el, _tip)) { me = xs.Count - 1; best = -1; }
            else if (best >= 0)
            {
                float d = Math.Abs(p.Value.x - x) + Math.Abs(p.Value.y - y);
                if (d < best) { best = d; me = xs.Count - 1; }
            }
        }
        if (me >= 0) try { own = HasClass(els[me], "scattergraph_simple_geometry_highlighted", 0); } catch { }
        // 0.7.78 (code sweep 18 Dec): the point's own values, not the pop-up's rounded text ("0.34" for 0.335 put the
        // player above their own value and a point or two too high)
        float vx = me >= 0 ? xs[me] : x, vy = me >= 0 ? ys[me] : y;
        int px = Pct(xs, vx), py = Pct(ys, vy);

        // The frame: FM's element that paints the pop-up's background, else the content itself.
        VisualElement frame = content;
        int up = 0;
        for (var a = content; a != null && up < 6; a = a.hierarchy.parent, up++)
        {
            if (a.resolvedStyle.backgroundColor.a > 0.1f) { frame = a; break; }
        }
        if (!_chainLogged)
        {
            _chainLogged = true;
            var chain = new List<string>();
            up = 0;
            for (var a = content; a != null && up < 7; a = a.hierarchy.parent, up++)
                chain.Add($"#{a.name} {a.GetType().Name} bg {a.resolvedStyle.backgroundColor.a:0.00} [{string.Join(".", a.GetClasses())}]");
            Out.Line("pop: frame chain " + string.Join(" < ", chain) + $"; styling #{frame.name}");
        }
        Style(frame, s =>
        {
            s.backgroundColor = Deep;
            s.borderTopWidth = 1; s.borderBottomWidth = 1; s.borderLeftWidth = 1; s.borderRightWidth = 1;
            s.borderTopColor = LineC; s.borderBottomColor = LineC; s.borderLeftColor = LineC; s.borderRightColor = LineC;
            s.borderTopLeftRadius = 6; s.borderTopRightRadius = 6; s.borderBottomLeftRadius = 6; s.borderBottomRightRadius = 6;
        });
        if (frame.Pointer != content.Pointer)
            Style(content, s => { s.backgroundColor = new StyleColor(StyleKeyword.Null); });
        Style(content, s => { s.paddingLeft = 24; s.paddingRight = 14; s.paddingTop = 10; s.paddingBottom = 10; });

        // Clear what an earlier showing of this pop-up added (FM keeps the content between showings).
        foreach (var old in Walk(content).Where(e => e.name != null && e.name.StartsWith(Mark)).ToList()) old.RemoveFromHierarchy();

        // Accent bar down the left, as on every Outlier tip: pink for one of ours, else the better band.
        var bar = new VisualElement { name = Mark + "-bar" };
        bar.pickingMode = PickingMode.Ignore;
        bar.style.position = Position.Absolute;
        bar.style.left = 9; bar.style.top = 10; bar.style.bottom = 10; bar.style.width = 3;
        KeyFindings.Radius(bar, 2);
        bar.style.backgroundColor = own ? KeyFindings.Hex(0xFF4FA3) : Charts.Band(Mathf.Max(px, py) / 100f);
        content.hierarchy.Insert(0, bar);

        foreach (var t in texts)
        {
            if (t.ClassListContains("heading-md")) { t.style.color = KeyFindings.Text; t.style.unityFontStyleAndWeight = FontStyle.Bold; t.style.fontSize = 15; }
            else if (!t.ClassListContains("body-md-strong")) { t.style.color = KeyFindings.Soft; }
        }
        // FM's divider under the name: Outlier's line colour.
        foreach (var e in Walk(content))
        {
            var r = e.layout;
            if (e.hierarchy.childCount == 0 && !float.IsNaN(r.height) && r.height <= 2f && r.width > 40f && e.resolvedStyle.backgroundColor.a > 0.05f)
                e.style.backgroundColor = KeyFindings.Line;
        }

        Value(values[0], px);
        Value(values[1], py);

        var note = new Label(own
            ? $"One of yours. Percentiles against the {xs.Count} plotted."
            : $"Percentiles against the {xs.Count} plotted.") { name = Mark + "-note" };
        note.pickingMode = PickingMode.Ignore;
        note.style.fontSize = 11;
        note.style.color = KeyFindings.Muted;
        note.style.marginTop = 8;
        note.style.whiteSpace = WhiteSpace.Normal;
        content.Add(note);
        if (_notes++ < 12) Out.Line($"pop: scatter pop-up restyled ({x}, {y}: {Tip.Ord(px)} / {Tip.Ord(py)} of {xs.Count}{(own ? ", ours" : "")})");
    }

    private static void Value(TextElement v, int pct)
    {
        var col = Charts.Band(pct / 100f);
        v.style.color = col;
        v.style.fontSize = 17;
        var sub = new Label(Tip.Ord(pct) + " percentile") { name = Mark + "-pct" };
        sub.pickingMode = PickingMode.Ignore;
        sub.style.fontSize = 11.5f;
        sub.style.color = col;
        sub.style.marginTop = 1;
        sub.style.paddingLeft = 0; sub.style.marginLeft = 0;
        var parent = v.hierarchy.parent;
        if (parent == null) return;
        int at = parent.hierarchy.IndexOf(v);
        parent.hierarchy.Insert(at + 1, sub);
    }

    // Percentile of v among all: below + half of the ties, over n.
    private static int Pct(List<float> all, float v)
    {
        if (all.Count == 0) return 50;
        int below = 0, ties = 0;
        foreach (var a in all) { if (a < v - 1e-5f) below++; else if (Math.Abs(a - v) <= 1e-5f) ties++; }
        return Mathf.Clamp(Mathf.RoundToInt((below + ties * 0.5f) / all.Count * 100f), 0, 100);
    }

    private static float? Parse(string s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        s = s.Trim().Replace(",", "").TrimEnd('%');
        return float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var f) ? f : null;
    }

    private static void Style(VisualElement e, Action<IStyle> set)
    {
        set(e.style);
        if (!Styled.Any(x => x.Pointer == e.Pointer)) Styled.Add(e);
    }

    // FM's frame back as FM draws it (only the properties set above; FM sets none of these inline).
    private static void Unstyle()
    {
        foreach (var e in Styled)
        {
            try
            {
                var s = e.style;
                var nc = new StyleColor(StyleKeyword.Null);
                var nf = new StyleFloat(StyleKeyword.Null);
                var nl = new StyleLength(StyleKeyword.Null);
                s.backgroundColor = nc;
                s.borderTopWidth = nf; s.borderBottomWidth = nf; s.borderLeftWidth = nf; s.borderRightWidth = nf;
                s.borderTopColor = nc; s.borderBottomColor = nc; s.borderLeftColor = nc; s.borderRightColor = nc;
                s.borderTopLeftRadius = nl; s.borderTopRightRadius = nl; s.borderBottomLeftRadius = nl; s.borderBottomRightRadius = nl;
                s.paddingLeft = nl; s.paddingRight = nl; s.paddingTop = nl; s.paddingBottom = nl;
            }
            catch { }
        }
        Styled.Clear();
    }

    private static List<TextElement> Texts(VisualElement root)
    {
        var list = new List<TextElement>();
        foreach (var e in Walk(root))
        {
            if (e.name != null && e.name.StartsWith(Mark)) continue;
            if (e.resolvedStyle.display == DisplayStyle.None) continue;
            var t = e.TryCast<TextElement>();
            if (t != null) list.Add(t);
        }
        return list;
    }

    private static IEnumerable<VisualElement> Walk(VisualElement e, int depth = 0)
    {
        if (e == null || depth > 24) yield break;
        yield return e;
        int n = e.hierarchy.childCount;
        for (int i = 0; i < n; i++)
            foreach (var c in Walk(e.hierarchy[i], depth + 1)) yield return c;
    }

    private static bool IsAncestor(VisualElement a, VisualElement of)
    {
        for (var e = of; e != null; e = e.hierarchy.parent) if (e.Pointer == a.Pointer) return true;
        return false;
    }

    private static bool HasClass(VisualElement e, string cls, int depth)
    {
        if (e == null || depth > 6) return false;
        if (e.ClassListContains(cls)) return true;
        for (int i = 0; i < e.hierarchy.childCount; i++) if (HasClass(e.hierarchy[i], cls, depth + 1)) return true;
        return false;
    }
}
