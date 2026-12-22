using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;

namespace Outlier;

// What Outlier draws on the talks pages (drawings v6, Nathan's pick of 22 Dec 2026 19:04): the player beside ours of the
// position with FM's own ability stars, the verdict with the facts it comes from, the key figures over them, and the wage budget
// after the deal. Negotiation.cs says what stands in them and where; DealRule.cs judges.
//
// Every text is in FM's own font (its class "sitext" on the box: what is in it inherits it).
internal static class DealView
{
    internal static readonly Color Range = Hex(0x6F93BD), Hair = Hex(0xE3E8EE, 0.055f);
    private static readonly Color Rail = Hex(0x2B3644), Mark = Hex(0xAEB9C6), Step = Hex(0x2F3A48);

    // the verdicts' colours are the data's own scale, so they follow the colours picked in the Data Hub
    internal static Color Tint(DealRule.Tone t) => t switch
    {
        DealRule.Tone.Bad => Band(5), DealRule.Tone.Weak => Band(35), DealRule.Tone.Fair => Band(65), DealRule.Tone.Good => Band(80), DealRule.Tone.Great => Band(93), _ => Muted,
    };

    internal static VisualElement Sheet(VisualElement parent)
    {
        var e = new VisualElement();
        e.AddToClassList("sitext");
        parent.Add(e);
        return e;
    }

    private static Label Line(VisualElement parent, string text, float size, Color col, bool bold = false)
    {
        var l = Lbl(parent, text, size, col, bold);
        l.style.whiteSpace = WhiteSpace.NoWrap; l.style.flexShrink = 0;
        return l;
    }

    private static VisualElement Head(VisualElement parent, float h)
    {
        var r = Row(parent);
        r.style.height = h; r.style.flexShrink = 0; r.style.alignItems = Align.Center; r.style.justifyContent = Justify.SpaceBetween;
        return r;
    }

    private static VisualElement Bit(VisualElement parent, float x, float y, float w, float h, Color c, float r)
    {
        var e = new VisualElement { pickingMode = PickingMode.Ignore };
        var s = e.style;
        s.position = Position.Absolute; s.left = x; s.top = y; s.width = w; s.height = h; s.backgroundColor = c;
        Radius(e, r);
        parent.Add(e);
        return e;
    }

    // ---- FM's ability stars ---------------------------------------------------------------------------------------------------

    // FM's own pictures, by its own classes. stars: half stars from 0 to 10, the least and the most the player is thought to be
    // worth; what lies between them is drawn as FM draws it.
    internal static VisualElement Stars(VisualElement parent, DealRule.Stars stars)
    {
        var row = Row(parent);
        row.AddToClassList("fm-star-rating-container"); row.style.flexShrink = 0; row.pickingMode = PickingMode.Ignore;
        for (int i = 0; i < 5; i++)
        {
            var e = new VisualElement { pickingMode = PickingMode.Ignore };
            e.AddToClassList(i == 4 ? "fm-star-rating-star-no-margin" : "fm-star-rating-star");
            e.AddToClassList(stars.Class(i));
            row.Add(e);
        }
        return row;
    }

    // ---- a table --------------------------------------------------------------------------------------------------------------

    internal const float HeadH = TalksRule.Head, LabelsH = TalksRule.Labels, RowH = TalksRule.Row;

    internal struct Cell
    {
        public string Text; public Color Col; public bool Bold; public DealRule.Stars Stars;
        public Cell(string text, Color? col = null, bool bold = false) { Text = string.IsNullOrEmpty(text) ? "-" : text; Col = Text == "-" ? Muted : col ?? KeyFindings.Text; Bold = bold; Stars = default; }
        public Cell(DealRule.Stars stars) : this("") { Stars = stars; }
        public string Key => Stars.Known ? Stars.Key : Text + Col.GetHashCode();
    }

    internal sealed class Entry { public Action<VisualElement> Picture; public string Name; public Cell[] Cells; }

    // A table on the page. What changes while an offer is worked out (a wage, a score) is written into the cells that are there:
    // drawn anew, the pictures would blink.
    internal sealed class Table
    {
        private string _shape = "";
        private Label _title, _right;
        private VisualElement[][] _cells;
        private string[][] _shown;

        private static string Shape(string first, (string Label, float W)[] cols, List<Entry> rows, string none) =>
            $"{first}|{string.Join(",", cols.Select(c => c.Label))}|{string.Join("|", rows.Select(r => r.Name))}|{none}";

        // cols: a label and a width in percent; 0 for as wide as what is in it, below 0 for the same up to that many units. The
        // names get what is left.
        public void Show(VisualElement box, string title, string right, string first, (string Label, float W)[] cols, List<Entry> rows, string none)
        {
            string shape = Shape(first, cols, rows, none);
            if (shape != _shape || box.hierarchy.childCount == 0)
            {
                box.Clear();
                Build(box, first, cols, rows, none);
                _shape = shape;
            }
            _title.text = title; _right.text = right;
            for (int i = 0; i < rows.Count; i++) for (int k = 0; k < cols.Length; k++) if (_shown[k][i] != rows[i].Cells[k].Key) { _shown[k][i] = rows[i].Cells[k].Key; Put(_cells[k][i], rows[i].Cells[k]); }
        }

        public void Forget() { _shape = ""; _cells = null; _shown = null; _title = _right = null; }

        private static void Put(VisualElement at, Cell c)
        {
            at.Clear();
            if (c.Stars.Known) { Stars(at, c.Stars); return; }
            var l = Lbl(at, c.Text, 14, c.Col, c.Bold);
            l.style.unityTextAlign = TextAnchor.MiddleRight; l.style.whiteSpace = WhiteSpace.NoWrap;
            if (at.ClassListContains("olr-cut")) Clip(l); else l.style.flexShrink = 0;
        }

        private void Build(VisualElement box, string first, (string Label, float W)[] cols, List<Entry> rows, string none)
        {
            var all = Sheet(box);
            var head = Head(all, HeadH);
            _title = Lbl(head, "", 16, Text, true); Clip(_title);
            _right = Line(head, "", 13, Muted); _right.style.marginLeft = 16;
            var body = Row(all);
            for (int i = 0; i < rows.Count + (none == "" ? 0 : 1); i++)
            {
                var line = Bit(body, 0, LabelsH + i * RowH, 0, 1, Hair, 0);
                line.style.width = StyleKeyword.Auto; line.style.right = 0;
            }
            VisualElement Column(float w)
            {
                var c = new VisualElement();
                body.Add(c);
                if (w > 0) { c.style.width = new StyleLength(new Length(w, LengthUnit.Percent)); c.style.paddingLeft = 10; }
                else c.style.marginLeft = 18;
                if (w < 0) c.style.maxWidth = -w;
                c.style.flexShrink = 0;
                return c;
            }
            VisualElement At(VisualElement column, float h, bool right)
            {
                var c = Row(column);
                c.style.height = h; c.style.flexShrink = 0; c.style.alignItems = Align.Center; c.style.justifyContent = right ? Justify.FlexEnd : Justify.FlexStart;
                return c;
            }
            var names = new VisualElement();
            names.style.flexGrow = 1; names.style.flexBasis = 0; names.style.minWidth = 0;
            body.Add(names);
            Line(At(names, LabelsH, false), first, 12.5f, Muted);
            for (int i = 0; i < rows.Count; i++)
            {
                var c = At(names, RowH, false);
                var mark = new VisualElement();
                mark.style.width = 3; mark.style.height = 22; mark.style.marginRight = 6; mark.style.flexShrink = 0;
                if (i == 0) { mark.style.backgroundColor = Pop; Radius(mark, 2); }
                c.Add(mark);
                rows[i].Picture?.Invoke(c);
                Fill(Lbl(c, rows[i].Name, 14, i == 0 ? Color.white : Text, true));
            }
            if (none != "") { var l = Lbl(At(names, RowH, false), none, 13, Muted); l.style.marginLeft = 9; l.style.whiteSpace = WhiteSpace.NoWrap; }
            _cells = new VisualElement[cols.Length][]; _shown = new string[cols.Length][];
            for (int k = 0; k < cols.Length; k++)
            {
                var c = Column(cols[k].W);
                var label = Lbl(At(c, LabelsH, true), cols[k].Label, 12.5f, Muted);
                label.style.whiteSpace = WhiteSpace.NoWrap;
                if (cols[k].W != 0) Clip(label); else label.style.flexShrink = 0;
                _cells[k] = new VisualElement[rows.Count]; _shown[k] = new string[rows.Count];
                for (int i = 0; i < rows.Count; i++)
                {
                    var at = _cells[k][i] = At(c, RowH, true);
                    if (cols[k].W != 0) at.AddToClassList("olr-cut");
                }
            }
        }
    }

    // ---- the verdict ----------------------------------------------------------------------------------------------------------

    // width: of the panel. height: of a line.
    internal static void Verdict(VisualElement box, string title, DealRule.Verdict v, IReadOnlyList<DealRule.Line> lines, float width, float height)
    {
        var all = Sheet(box);
        var head = Head(all, HeadH);
        Clip(Lbl(head, title, 16, Text, true));
        var right = Row(head);
        right.style.alignItems = Align.Center; right.style.flexShrink = 0; right.style.marginLeft = 12;
        if (v.Steps > 0)
            for (int i = 0; i < 5; i++)
            {
                var s = new VisualElement { pickingMode = PickingMode.Ignore };
                s.style.width = 16; s.style.height = 5; s.style.marginRight = i == 4 ? 10 : 3; s.style.backgroundColor = i < v.Steps ? Tint(v.Tone) : Step;
                Radius(s, 2.5f);
                right.Add(s);
            }
        if (v.Word != "") Line(right, v.Word, v.Steps > 0 ? 16 : 14, Tint(v.Tone), v.Steps > 0);
        float labels = lines.Any(l => l.Label.Length > 8) ? 88 : 62, strip = Mathf.Clamp(width * 0.24f, 100, 150);
        foreach (var l in lines)
        {
            var r = Row(all);
            r.style.height = height; r.style.flexShrink = 0; r.style.alignItems = Align.Center; r.style.borderTopWidth = 1; r.style.borderTopColor = Hair;
            Line(r, l.Label, 14, Soft).style.width = labels;
            Strip(r, strip, l.Dot, l.Ticks, l.Lo, l.Hi);
            var fact = Fill(Lbl(r, l.Fact, 14, Text));
            fact.style.marginLeft = 18; fact.style.marginRight = 10;
            if (l.Word != "") Line(r, l.Word, 14, Tint(l.Tone), true);
            if (l.Tip.Count == 0 && l.Note == "") continue;
            var line = l;
            Tip.Add(r, (mouse, area) =>
            {
                var i = new Tip.Info { Title = line.Label, Accent = Tint(line.Tone), Note = line.Note == "" ? null : line.Note };
                foreach (var (label, value) in line.Tip) i.Row(label, value);
                return i;
            });
        }
    }

    // where the player stands (the dot) among our own (the ticks), or in a range (the band); all from 0 to 1, NaN for none
    private static void Strip(VisualElement parent, float w, double dot, IReadOnlyList<double> ticks, double lo, double hi)
    {
        const float h = 16;
        var e = new VisualElement { pickingMode = PickingMode.Ignore };
        e.style.width = w; e.style.height = h; e.style.flexShrink = 0;
        parent.Add(e);
        if (double.IsNaN(dot) && double.IsNaN(lo) && ticks.Count == 0) return;   // nothing to compare: no empty rail
        float X(double v) => (float)v * w;
        Bit(e, 0, h / 2 - 1.5f, w, 3, Rail, 1.5f);
        if (!double.IsNaN(lo) && !double.IsNaN(hi)) Bit(e, X(lo), h / 2 - 1.5f, Mathf.Max(X(hi) - X(lo), 3), 3, Range, 1.5f);
        foreach (var t in ticks) if (!double.IsNaN(t)) Bit(e, Mathf.Clamp(X(t) - 1, 0, w - 2), h / 2 - 5.5f, 2, 11, Mark, 1);
        if (double.IsNaN(dot)) return;
        // a ring of the page's colour keeps it apart from a tick it stands on
        var d = Bit(e, Mathf.Clamp(X(dot) - 6.5f, -1.5f, w - 11.5f), h / 2 - 6.5f, 13, 13, Pop, 6.5f);
        Border(d, 2, Base);
    }

    // ---- key figures ----------------------------------------------------------------------------------------------------------

    internal sealed class Figure
    {
        public string Label = "", Value = "";
        public int? Pct;                                                  // null: no percentile (yet)
        public List<(string Name, string Value, int? Pct)> Ours = new();
    }

    internal static void Keys(VisualElement box, string title, string against, string who, string ours, IReadOnlyList<Figure> figures)
    {
        var all = Sheet(box);
        all.style.borderTopWidth = 1; all.style.borderTopColor = KeyFindings.Line;
        var head = Head(all, 34);
        var left = Row(head);
        left.style.alignItems = Align.FlexEnd; left.style.flexShrink = 1; left.style.minWidth = 0;
        Line(left, title, 16, Text, true);
        var a = Lbl(left, against, 13, Muted);
        Clip(a); a.style.marginLeft = 10; a.style.marginBottom = 1;
        var legend = Row(head);
        legend.style.alignItems = Align.Center; legend.style.flexShrink = 0; legend.style.marginLeft = 16;
        void Sign(float w, float h, Color c, float left_)
        {
            var e = new VisualElement();
            e.style.width = w; e.style.height = h; e.style.backgroundColor = c; e.style.marginLeft = left_; e.style.marginRight = 6; e.style.flexShrink = 0;
            Radius(e, w / 2);
            legend.Add(e);
        }
        Sign(8, 8, Pop, 0); Line(legend, who, 13, Soft);
        if (figures.Any(f => f.Ours.Any(o => o.Pct != null))) { Sign(2, 11, Mark, 14); Line(legend, ours, 13, Soft); }
        var row = Row(all);
        for (int i = 0; i < figures.Count; i++)
        {
            var f = figures[i];
            var c = new VisualElement();
            c.style.flexGrow = 1; c.style.flexBasis = 0; c.style.minWidth = 0; c.style.marginRight = i == figures.Count - 1 ? 0 : 28;
            row.Add(c);
            Clip(Lbl(c, f.Label, 13, Soft));
            var v = Head(c, 23);
            Line(v, f.Value, 17, Color.white, true);
            if (f.Pct is { } p) Line(v, p.ToString(), 15, Band(p), true);
            // (in percent of its own width, which isn't known yet)
            var s = new VisualElement { pickingMode = PickingMode.Ignore };
            s.style.height = 16;
            c.Add(s);
            var rail = Bit(s, 0, 6.5f, 0, 3, Rail, 1.5f); rail.style.width = StyleKeyword.Auto; rail.style.right = 0;
            VisualElement At(int pct, float y, float w, float h, Color col, float r)
            {
                var e = Bit(s, 0, y, w, h, col, r);
                e.style.left = new StyleLength(new Length(Mathf.Clamp(pct, 1, 99), LengthUnit.Percent)); e.style.marginLeft = -w / 2;
                return e;
            }
            foreach (var o in f.Ours) if (o.Pct is { } q) At(q, 2.5f, 2, 11, Mark, 1);
            if (f.Pct is { } me) Border(At(me, 1.5f, 13, 13, Pop, 6.5f), 2, Base);
            Tip.Add(c, (mouse, area) =>
            {
                var t = new Tip.Info { Title = f.Label, Accent = Pop, Note = f.Pct == null ? null : "The second number is the percentile: 80 is better than 80 in every 100." };
                t.Row(who, Figured(f.Value, f.Pct), f.Pct is { } x ? Band(x) : Text);
                foreach (var o in f.Ours) t.Row(o.Name, Figured(o.Value, o.Pct), o.Pct is { } y ? Band(y) : Text);
                return t;
            });
        }
    }

    private static string Figured(string value, int? pct) => pct is { } p ? $"{value}  \u00b7  {Tip.Ord(p)}" : value;

    // ---- the wage budget after the deal ---------------------------------------------------------------------------------------

    internal static void After(VisualElement box, string amount, float share, float before, string change, Color col, bool over)
    {
        var all = Sheet(box);
        all.style.marginTop = 8; all.style.marginLeft = 10; all.style.marginRight = 10;
        var head = Head(all, 20);
        Line(head, "After this deal", 14, Soft);
        Line(head, amount, 14, over ? col : Color.white, true);
        var rail = new VisualElement();
        rail.style.height = 5; rail.style.marginTop = 5; rail.style.marginBottom = 5; rail.style.backgroundColor = Step;
        Radius(rail, 2.5f);
        all.Add(rail);
        void Part(float at, float w, Color c, float top, float h)
        {
            var e = Bit(rail, 0, top, 0, h, c, h > 5 ? 0 : 2.5f);
            e.style.left = new StyleLength(new Length(at * 100, LengthUnit.Percent));
            e.style.width = w < 0 ? new StyleLength(2f) : new StyleLength(new Length(w * 100, LengthUnit.Percent));
        }
        if (share > 0) Part(0, share, Range, 0, 5);
        if (before is > 0 and < 0.995f) Part(before, -1, Color.white, -2, 9);
        if (change != "") Line(all, change, 13, over ? col : Muted);
    }
}
