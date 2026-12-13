using System;
using System.Collections.Generic;
using FM.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// Player profile, Performance Data tile: Nathan wants tables on the screens and graphs only in
// hover cards (13 Dec). The tile's spider chart (marked .olr-perf-chart by the skin) is shown
// as a table of FM's own figures instead: measure, value, the comparison average, and whether
// that is better or worse. FM's radar, points and labels in that chart are hidden.
internal static class PerfTable
{
    private const string Cls = "olr-perf-chart";
    private const string TableName = "olr-perf-table";
    private static readonly Dictionary<IntPtr, int> Sigs = new();
    private static int _notes;

    private static Color Hex(uint rgb, float a = 1f) => new(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, a);
    private static readonly Color Text = Hex(0xE3E8EE), Soft = Hex(0xA9B3C0), Muted = Hex(0x8A95A5), Line = Hex(0x222C38), Head = Hex(0x1A222D);
    private static readonly Color Blue = Hex(0x3B9BE8), Orange = Hex(0xE07B39), Even = Hex(0x8A95A5);

    public static bool Is(FMSpiderChart ch)
    {
        try { return ch.ClassListContains(Cls); } catch { return false; }
    }

    public static void HideLabels(FMSpiderChart ch)
    {
        var labels = ch.m_chartLabels;
        if (labels == null) return;
        for (int i = 0; i < labels.Count; i++)
        {
            var el = labels[i]?.m_element;
            if (el != null && el.style.visibility != Visibility.Hidden) el.style.visibility = Visibility.Hidden;
        }
    }

    // FM calls our chart hook while it repaints, and the hierarchy must not change then:
    // the table is built from the plugin's Update instead.
    private static readonly Dictionary<IntPtr, FMSpiderChart> Pending = new();
    public static void Queue(FMSpiderChart ch) => Pending[ch.Pointer] = ch;

    public static void Tick()
    {
        if (Pending.Count == 0) return;
        var list = new List<FMSpiderChart>(Pending.Values);
        Pending.Clear();
        foreach (var ch in list)
        {
            try { if (ch != null && ch.panel != null) Apply(ch); }
            catch (Exception e) { if (_notes++ < 12) Out.Line("perftable: " + e.Message); }
        }
    }

    private static void Apply(FMSpiderChart ch)
    {
        var stats = KeyFindings.Stats(ch);
        if (stats == null || stats.Count == 0) return;
        var hc = new HashCode();
        foreach (var s in stats) { hc.Add(s.Subj); hc.Add(s.Comp); }
        int sig = hc.ToHashCode();

        VisualElement table = null;
        for (int i = 0; i < ch.hierarchy.childCount; i++)
            if (ch.hierarchy[i]?.name == TableName) { table = ch.hierarchy[i]; break; }
        if (table != null && Sigs.TryGetValue(ch.Pointer, out var old) && old == sig) return;
        if (Sigs.Count > 200) Sigs.Clear();
        Sigs[ch.Pointer] = sig;

        if (table == null)
        {
            table = new VisualElement { name = TableName };
            table.style.position = Position.Absolute;
            table.style.left = 0; table.style.top = 0; table.style.right = 0; table.style.bottom = 0;
            table.pickingMode = PickingMode.Ignore;
            ch.hierarchy.Add(table);
        }
        table.Clear();
        HideLabels(ch);

        var head = Row(table, true);
        Cell(head, "MEASURE", 11, Muted, 0, TextAnchor.MiddleLeft, true);
        Cell(head, "VALUE", 11, Muted, 72, TextAnchor.MiddleRight, true);
        Cell(head, "AVERAGE", 11, Muted, 82, TextAnchor.MiddleRight, true);
        Cell(head, "", 11, Muted, 34, TextAnchor.MiddleCenter, true);
        foreach (var s in stats)
        {
            var r = Row(table, false);
            Cell(r, KeyFindings.Nice(s), 13, Soft, 0, TextAnchor.MiddleLeft, false);
            Cell(r, KeyFindings.Num(s.Subj), 13.5f, Text, 72, TextAnchor.MiddleRight, false).style.unityFontStyleAndWeight = FontStyle.Bold;
            Cell(r, KeyFindings.Num(s.Comp), 13, Muted, 82, TextAnchor.MiddleRight, false);
            var c = new VisualElement();
            c.style.width = 34;
            c.style.alignItems = Align.Center;
            c.style.justifyContent = Justify.Center;
            r.Add(c);
            float d = s.T - s.TC;
            var dot = new VisualElement();
            dot.style.width = 8; dot.style.height = 8;
            dot.style.borderTopLeftRadius = 4; dot.style.borderTopRightRadius = 4; dot.style.borderBottomLeftRadius = 4; dot.style.borderBottomRightRadius = 4;
            dot.style.backgroundColor = Mathf.Abs(d) < 0.02f ? Even : d > 0 ? Blue : Orange;
            c.Add(dot);
        }
        if (_notes++ < 6) Out.Line($"perftable: profile Performance Data shown as a table, {stats.Count} rows, chart {ch.contentRect}");
    }

    private static VisualElement Row(VisualElement table, bool header)
    {
        var r = new VisualElement();
        r.style.flexDirection = FlexDirection.Row;
        r.style.alignItems = Align.Stretch;
        r.style.flexGrow = header ? 0 : 1;
        r.style.height = header ? 24 : StyleKeyword.Auto;
        r.style.maxHeight = header ? 24 : 32;
        r.style.borderBottomWidth = 1;
        r.style.borderBottomColor = Line;
        if (header) r.style.backgroundColor = Head;
        r.pickingMode = PickingMode.Ignore;
        table.Add(r);
        return r;
    }

    private static Label Cell(VisualElement row, string text, float size, Color col, float width, TextAnchor align, bool header)
    {
        var l = new Label(text ?? "");
        l.style.fontSize = size;
        l.style.color = col;
        l.style.unityTextAlign = align;
        l.style.marginLeft = 0; l.style.marginRight = 0; l.style.marginTop = 0; l.style.marginBottom = 0;
        l.style.paddingLeft = 10; l.style.paddingRight = 10; l.style.paddingTop = 0; l.style.paddingBottom = 0;
        if (width > 0) { l.style.width = width; l.style.flexShrink = 0; } else l.style.flexGrow = 1;
        if (header) l.style.letterSpacing = 0.6f;
        l.pickingMode = PickingMode.Ignore;
        row.Add(l);
        return l;
    }
}
