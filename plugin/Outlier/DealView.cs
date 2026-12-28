using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;

namespace Outlier;

// What Outlier draws on the talks pages (drawings v6, the owner's pick of 22 Dec 2026 19:04): the player beside ours of the
// position with FM's own ability stars, the verdict with the facts it comes from, the key figures over them, and what the deal
// does to the budgets. Negotiation.cs says what stands in them and where; DealRule.cs judges. The lines are the player header's
// (drawings v8, after the owner's "in the player header style" of 23 Dec): a name at the left, its figure at the right, every
// other line tinted, ratings in FM's pill.
//
// Every text is in FM's own font (its class "sitext" on the box: what is in it inherits it).
internal static class DealView
{
    internal static Color Range => Hex(Olr.MainEdge); internal static Color Hair => Hex(Olr.Text, 0.055f);
    private static Color Tinted => Hex(Olr.Accent, 0.075f);   // the player header's (.olr-neg-odd, .olr-ov-band)
    private const float Side = 12;                                  // how far it reaches past the text on both sides
    private static Color Rail => Hex(Olr.Rule); private static Color Mark => Hex(Olr.Soft); private static Color Step => Hex(Olr.Rule);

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

    // a line of its own: every other one has the tint
    private static VisualElement Banded(VisualElement parent, float h, bool tinted)
    {
        var r = Row(parent);
        var s = r.style;
        s.height = h; s.flexShrink = 0; s.alignItems = Align.Center; s.marginLeft = -Side; s.marginRight = -Side; s.paddingLeft = Side; s.paddingRight = Side;
        if (tinted) { s.backgroundColor = Tinted; Radius(r, 4); }
        return r;
    }

    // a rating as FM shows one: in a pill of its colour, with the edge in full
    private static void Pill(VisualElement parent, string text, Color col)
    {
        var e = new VisualElement { pickingMode = PickingMode.Ignore };
        var s = e.style;
        s.width = 42; s.height = 19; s.flexShrink = 0; s.alignItems = Align.Center; s.justifyContent = Justify.Center;
        s.backgroundColor = new Color(col.r, col.g, col.b, 0.4f);
        Border(e, 1, new Color(col.r, col.g, col.b, 0.85f)); Radius(e, 9.5f);
        parent.Add(e);
        Line(e, text, 13, Color.white, true).style.unityTextAlign = TextAnchor.MiddleCenter;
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
        public string Text; public Color Col; public bool Bold, Rating; public DealRule.Stars Stars;
        public Cell(string text, Color? col = null, bool bold = false) { Text = string.IsNullOrEmpty(text) ? "-" : text; Col = Text == "-" ? Muted : col ?? KeyFindings.Text; Bold = bold; Rating = false; Stars = default; }
        public Cell(DealRule.Stars stars) : this("") { Stars = stars; }
        public string Key => Stars.Known ? Stars.Key : Text + Col.GetHashCode();
    }

    internal sealed class Entry { public Action<VisualElement> Picture; public string Name, Under = ""; public Cell[] Cells; }   // Under: a second line, under the name; the lines are higher then

    // A table on the page. What changes while an offer is worked out (a wage, a score) is written into the cells that are there:
    // drawn anew, the pictures would blink.
    internal sealed class Table
    {
        private string _shape = "";
        private Label _title, _right;
        private VisualElement[][] _cells;
        private string[][] _shown;

        private static string Shape(string first, (string Label, float W)[] cols, List<Entry> rows, string none) =>
            $"{first}|{string.Join(",", cols.Select(c => c.Label))}|{string.Join("|", rows.Select(r => r.Name + "/" + r.Under))}|{none}";

        // cols: a label and a width. 0: as wide as what is in it, its label included. Above 0: the same, and that many parts of the
        // room left over, of which the names take one. Below 0: the same as 0 as long as there is room for it beside the names: down
        // to that many units it is what gives way. The names get what is left, and what they need up to NamesMost of the table.
        private const float NamesMost = 36, Gap = 10;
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
            if (c.Rating && c.Text != "-") { Pill(at, c.Text, c.Col); return; }
            var l = Lbl(at, c.Text, 14, c.Col, c.Bold);
            l.style.unityTextAlign = TextAnchor.MiddleRight; l.style.whiteSpace = WhiteSpace.NoWrap;
            if (at.ClassListContains("olr-cut")) Clip(l); else l.style.flexShrink = 0;
        }

        private void Build(VisualElement box, string first, (string Label, float W)[] cols, List<Entry> rows, string none)
        {
            var all = Sheet(box);
            bool two = rows.Any(r => r.Under != "");
            float high = two ? TalksRule.Tall : RowH;
            var head = Head(all, HeadH);
            _title = Lbl(head, "", 16, Text, true); Clip(_title);
            _right = Line(head, "", 13, Muted); _right.style.marginLeft = 16;
            var body = Row(all);
            void Under(float x, float y, float h, Color c, float r) { var e = Bit(body, x, y, 0, h, c, r); e.style.width = StyleKeyword.Auto; e.style.right = x; }
            Under(0, LabelsH, 1, Hair, 0);
            for (int i = 1; i < rows.Count + (none == "" ? 0 : 1); i += 2) Under(-Side, LabelsH + i * high, high, Tinted, 4);
            VisualElement Column(float w)
            {
                var c = new VisualElement();
                body.Add(c);
                c.style.marginLeft = Gap;
                if (w > 0) c.style.flexGrow = w;
                if (w < 0) c.style.minWidth = -w;
                c.style.flexShrink = w < 0 ? 1 : 0;
                return c;
            }
            VisualElement At(VisualElement column, float h, bool right)
            {
                var c = Row(column);
                c.style.height = h; c.style.flexShrink = 0; c.style.alignItems = Align.Center; c.style.justifyContent = right ? Justify.FlexEnd : Justify.FlexStart;
                return c;
            }
            var names = new VisualElement();
            names.style.flexGrow = 1;
            if (two || cols.Any(c => c.W < 0)) { names.style.flexShrink = 0; names.style.maxWidth = new StyleLength(new Length(NamesMost, LengthUnit.Percent)); }
            else { names.style.flexBasis = 0; names.style.minWidth = 0; }
            body.Add(names);
            Line(At(names, LabelsH, false), first, 12.5f, Muted);
            for (int i = 0; i < rows.Count; i++)
            {
                var c = At(names, high, false);
                var mark = new VisualElement();
                mark.style.width = 3; mark.style.height = 22; mark.style.marginRight = 6; mark.style.flexShrink = 0;
                if (i == 0) { mark.style.backgroundColor = Pop; Radius(mark, 2); }
                c.Add(mark);
                rows[i].Picture?.Invoke(c);
                var words = c;
                if (two)
                {
                    words = new VisualElement();
                    words.style.flexShrink = 1; words.style.minWidth = 0; words.style.justifyContent = Justify.Center;
                    c.Add(words);
                }
                var name = Lbl(words, rows[i].Name, 14, i == 0 ? Color.white : Text, true);
                Clip(name);   // (not Fill: its width has to count)
                if (!two) continue;
                name.style.height = 20;
                var under = Lbl(words, rows[i].Under, 12, Muted);
                Clip(under); under.style.height = 17;
            }
            if (none != "") { var l = Lbl(At(names, high, false), none, 13, Muted); l.style.marginLeft = 9; l.style.whiteSpace = WhiteSpace.NoWrap; }
            _cells = new VisualElement[cols.Length][]; _shown = new string[cols.Length][];
            for (int k = 0; k < cols.Length; k++)
            {
                var c = Column(cols[k].W);
                var label = Lbl(At(c, LabelsH, true), cols[k].Label, 12.5f, Muted);
                label.style.whiteSpace = WhiteSpace.NoWrap;
                if (cols[k].W < 0) Clip(label); else label.style.flexShrink = 0;
                _cells[k] = new VisualElement[rows.Count]; _shown[k] = new string[rows.Count];
                for (int i = 0; i < rows.Count; i++)
                {
                    var at = _cells[k][i] = At(c, high, true);
                    if (cols[k].W < 0) at.AddToClassList("olr-cut");
                }
            }
        }
    }

    // ---- the verdict ----------------------------------------------------------------------------------------------------------

    // width: of the panel. height: of a line. also: said after the verdict, in red
    internal static void Verdict(VisualElement box, string title, DealRule.Verdict v, string also, IReadOnlyList<DealRule.Line> lines, float width, float height)
    {
        var all = Sheet(box);
        var head = Head(all, HeadH);
        Clip(Lbl(head, title, TalksRule.HeadSize, Text, true));
        var right = Row(head);
        right.style.alignItems = Align.Center; right.style.flexShrink = 0; right.style.marginLeft = TalksRule.HeadGap;
        // a narrow panel (a transfer's, 389 on the owner's screen) has no room for all of it beside the title: TalksRule says what goes
        var look = TalksRule.Heading(title, v.Word, also, v.Steps > 0, width);
        for (int i = 0; i < (look.Step > 0 ? 5 : 0); i++)
        {
            var s = new VisualElement { pickingMode = PickingMode.Ignore };
            s.style.width = look.Step; s.style.height = 5; s.style.marginRight = i == 4 ? look.After : look.Gap; s.style.backgroundColor = i < v.Steps ? Tint(v.Tone) : Step;
            Radius(s, 2);
            right.Add(s);
        }
        bool both = also != "" && v.Word != "";
        if (v.Word != "") Line(right, both ? v.Word + "," : v.Word, look.Size, Tint(v.Tone), v.Steps > 0);
        if (both) Line(right, also, look.Size, Tint(DealRule.Tone.Bad), true).style.marginLeft = TalksRule.WordGap;
        float labels = lines.Any(l => l.Label.Length > 8) ? 98 : 62, strip = width < 460 ? 80 : Mathf.Clamp(width * 0.24f, 100, 150);
        int n = 0;
        foreach (var l in lines)
        {
            var r = Banded(all, height, n++ % 2 == 1);
            Line(r, l.Label, 14, Soft).style.width = labels;
            var graph = Strip(r, strip, l.Dot, l.Ticks, l.Lo, l.Hi);
            var fact = Fill(Lbl(r, l.Fact, 14, Text));
            fact.style.marginLeft = labels > 62 ? 14 : 18; fact.style.marginRight = 10;
            if (l.Word != "") Line(r, l.Word, 14, Tint(l.Tone), true);
            if (graph == null || l.Tip.Count == 0 && l.Note == "") continue;
            var line = l;
            Tip.Add(r, (mouse, area) =>
            {
                if (!TipRule.Over(mouse.x, graph.layout.xMin, graph.layout.xMax)) return null;
                var i = new Tip.Info { Title = line.Label, Accent = Tint(line.Tone), Note = line.Note == "" ? null : line.Note, Side = TipRule.Side.Left, Free = all };
                foreach (var (label, value) in line.Tip) i.Row(label, value);
                return i;
            });
        }
    }

    // Hints (owner 23 Dec 14:19, on 0.14.0): not all of a block opens them, and they stand beside what is read there, never on it
    // (Tip.Info.Free). On the graph's 16 alone they were hard to hit (16:02, on 0.15.0), so: the graph as high as its line, with
    // what stands for it in figures where that is next to it. A line's name and the words after its graph open none.

    // where the player stands (the dot) among our own (the ticks), or in a range (the band); all from 0 to 1, NaN for none.
    // Returns the graph, null where there is nothing to draw
    private static VisualElement Strip(VisualElement parent, float w, double dot, IReadOnlyList<double> ticks, double lo, double hi)
    {
        const float h = 16;
        var e = new VisualElement { pickingMode = PickingMode.Ignore };
        e.style.width = w; e.style.height = h; e.style.flexShrink = 0;
        parent.Add(e);
        if (double.IsNaN(dot) && double.IsNaN(lo) && ticks.Count == 0) return null;   // nothing to compare: no empty rail
        float X(double v) => (float)v * w;
        Bit(e, 0, h / 2 - 1.5f, w, 3, Rail, 1.5f);
        if (!double.IsNaN(lo) && !double.IsNaN(hi)) Bit(e, X(lo), h / 2 - 1.5f, Mathf.Max(X(hi) - X(lo), 3), 3, Range, 1.5f);
        foreach (var t in ticks) if (!double.IsNaN(t)) Bit(e, Mathf.Clamp(X(t) - 1, 0, w - 2), (h - TickH) / 2, 2, TickH, Mark, 1);
        if (!double.IsNaN(dot)) Bit(e, Mathf.Clamp(X(dot) - DotD / 2, 0, w - DotD), (h - DotD) / 2, DotD, DotD, Pop, DotD / 2);
        return e;
    }
    // The dot has no ring: one of the page's colour bit a piece out of every mark beside it, which was left as a "(", and stood dark
    // on the tinted lines (0.15). The marks are higher than the dot, so one behind it shows over and under it.
    private const float DotD = 10, TickH = 14;

    // ---- key figures ----------------------------------------------------------------------------------------------------------

    internal sealed class Figure
    {
        public string Label = "", Value = "";
        public bool Per90;                                                // not a share or a rate
        public int? Pct;                                                  // null: no percentile (yet)
        public List<(string Name, string Value, int? Pct)> Ours = new();
    }

    // each: how many stand in a line
    internal static void Keys(VisualElement box, string title, string against, string who, string ours, IReadOnlyList<Figure> figures, int each)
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
        if (figures.Any(f => f.Ours.Any(o => o.Pct != null))) { Sign(2, 12, Mark, 14); Line(legend, ours, 13, Soft); }
        VisualElement row = null;
        for (int i = 0; i < (figures.Count + each - 1) / each * each; i++)
        {
            if (i % each == 0) { row = Row(all); if (i > 0) row.style.marginTop = 14; }
            var c = new VisualElement();
            c.style.flexGrow = 1; c.style.flexBasis = 0; c.style.minWidth = 0; c.style.marginRight = i % each == each - 1 ? 0 : 28;
            row.Add(c);
            if (i >= figures.Count) continue;   // the last line's places stay as wide as the others'
            var f = figures[i];
            Clip(Lbl(c, f.Label, 13, Soft));
            var hit = new VisualElement { pickingMode = PickingMode.Ignore };   // the figure with its graph: here its hint opens
            c.Add(hit);
            var v = Head(hit, 23);
            Line(v, f.Value, 17, Color.white, true);
            if (f.Pct is { } p) Line(v, p.ToString(), 15, Band(p), true);
            // (in percent of its own width, which isn't known yet)
            var s = new VisualElement { pickingMode = PickingMode.Ignore };
            s.style.height = 16;
            hit.Add(s);
            var rail = Bit(s, 0, 6.5f, 0, 3, Rail, 1.5f); rail.style.width = StyleKeyword.Auto; rail.style.right = 0;
            VisualElement At(int pct, float y, float w, float h, Color col, float r)
            {
                var e = Bit(s, 0, y, w, h, col, r);
                e.style.left = new StyleLength(new Length(Mathf.Clamp(pct, 1, 99), LengthUnit.Percent)); e.style.marginLeft = -w / 2;
                return e;
            }
            foreach (var o in f.Ours) if (o.Pct is { } q) At(q, (16 - TickH) / 2, 2, TickH, Mark, 1);
            if (f.Pct is { } me) At(me, (16 - DotD) / 2, DotD, DotD, Pop, DotD / 2);
            Explain(hit, f, who, TipRule.Side.Above, all, c);
        }
    }

    // from: where in the line it starts to open; null: all of it does
    private static void Explain(VisualElement line, Figure f, string who, TipRule.Side side, VisualElement free, VisualElement along = null, VisualElement from = null) => Tip.Add(line, (mouse, area) =>
    {
        if (from != null && !TipRule.Over(mouse.x, from.layout.xMin, area.xMax)) return null;
        var t = new Tip.Info { Side = side, Free = free, Along = along, Title = f.Per90 ? f.Label + " per 90" : f.Label, Accent = Pop, Note = f.Pct == null ? null : "The second number is the percentile: 80 is better than 80 in every 100." };
        t.Row(who, Figured(f.Value, f.Pct), f.Pct is { } x ? Band(x) : Text);
        foreach (var o in f.Ours) t.Row(o.Name, Figured(o.Value, o.Pct), o.Pct is { } y ? Band(y) : Text);
        return t;
    });

    // the same in the player's report: one a line, the figure and the percentile at its end
    internal static void Few(VisualElement box, string title, string against, string who, IReadOnlyList<Figure> figures)
    {
        const float w = 96;
        var all = Plain(box);
        all.style.flexGrow = 1; all.style.borderTopWidth = 1; all.style.borderTopColor = KeyFindings.Line;
        var head = Row(all);
        head.style.height = 34; head.style.flexShrink = 0; head.style.alignItems = Align.FlexEnd; head.style.paddingBottom = 5;
        Line(head, title, 16, Text, true);
        var a = Lbl(head, against, 13, Muted);
        Clip(a); a.style.marginLeft = 10; a.style.marginBottom = 1;
        int n = 0;
        foreach (var f in figures)
        {
            var r = Banded(all, 22, n++ % 2 == 1);
            r.style.maxHeight = 34; r.style.flexGrow = 1;   // they share what the card leaves
            Fill(Lbl(r, f.Label, 14, Soft)).style.marginRight = 12;
            var graph = Strip(r, w, f.Pct / 100.0 ?? double.NaN, f.Ours.Where(o => o.Pct != null).Select(o => o.Pct.Value / 100.0).ToList(), double.NaN, double.NaN);
            var v = Line(r, f.Value, 14, Color.white, true);
            v.style.width = 56; v.style.unityTextAlign = TextAnchor.MiddleRight;
            var p = Line(r, f.Pct?.ToString() ?? "", 14, f.Pct is { } b ? Band(b) : Muted, true);
            p.style.width = 34; p.style.unityTextAlign = TextAnchor.MiddleRight;
            if (graph != null) Explain(r, f, who, TipRule.Side.Right, all, null, graph);
        }
    }

    // a place in one of FM's cards: what is in it isn't bold as the skin's facts are, nor centred as in FM's button round the card
    private static VisualElement Plain(VisualElement box)
    {
        var all = Sheet(box);
        all.style.unityFontStyleAndWeight = FontStyle.Normal; all.style.unityTextAlign = TextAnchor.MiddleLeft;
        return all;
    }

    // a fact among FM's own in the player's report, on a line that is there (.olr-neg-fact). more: what it comes to, before it
    internal static void Fact(VisualElement box, string name, string value, Color col, string more, bool rating = false)
    {
        var all = Plain(box);
        all.style.flexGrow = 1; all.style.flexDirection = FlexDirection.Row; all.style.alignItems = Align.Center;
        all.style.minHeight = 24;   // (as high as the names FM draws beside it: with a pill alone it was 19, too low for the name's tails)
        Line(all, name, 14, Soft).style.flexGrow = 1;
        if (more != "") Line(all, more, 13, Muted).style.marginRight = 8;
        if (rating) Pill(all, value, col); else Line(all, value, 15, col, col != Text && col != Muted);
    }

    private static string Figured(string value, int? pct) => pct is { } p ? $"{value}  \u00b7  {Tip.Ord(p)}" : value;

    // ---- what the deal does to a budget -----------------------------------------------------------------------------------------

    // On a contract's card: what is left now, what this deal takes or gives, what is left after it, and the same as a bar.
    // side: the room at its sides. two: there is another budget on the card
    internal static void Budget(VisualElement box, BudgetRule.Impact i, Color bad, Color good, float side, bool two, bool narrow = false)
    {
        var all = Sheet(box);
        all.style.marginTop = two ? 0 : 4; all.style.marginLeft = side; all.style.marginRight = side; all.style.marginBottom = two ? 4 : 8; all.style.flexShrink = 0;
        var row = Row(all);
        void Col(string label, string value, Color c, Align at)
        {
            var e = new VisualElement();
            e.style.flexGrow = 1; e.style.flexBasis = 0; e.style.alignItems = at;
            row.Add(e);
            Line(e, label, 13, Soft).style.height = 19;
            Line(e, value, 16, c, true).style.height = 22;
        }
        Col("Left now", narrow ? i.NowBare : i.NowText, Text, Align.FlexStart);
        Col("This deal", narrow ? i.ByBare : i.ByText, i.Frees ? good : Text, Align.Center);
        Col(!i.Over ? "Left after" : narrow ? "Over by" : "Over budget by", narrow ? i.ThenBare : i.ThenText, i.Over ? bad : Color.white, Align.FlexEnd);
        Bar(all, i, bad, good, 6).style.marginTop = 6;
    }

    // The budgets on the transfer page, in the one panel (owner 23 Dec 16:05, on 0.15.0: "where are [...] the bars under recruitment
    // budgets"; the bars were 60 wide and 4 high, between the words): FM's name and amount, then what the deal takes and what is left
    // after it in columns under their heads, and under all of them a bar as wide as the card. The scouting budget stands beside the
    // button. Without a deal to count (a loan) they are three plain lines. Room round the words and over the bars: "Less squished
    // text, but yes" (16:45, of the drawing); the card is 36 higher for it (negotiation.uss).
    internal enum Place { First, Second, Rest }
    private const float BudgetCol = 130, BudgetH = 48, BudgetText = 30, BudgetTop = 10, BudgetPlain = 32;   // a column, a line, the words' part of it, over the first; a line without a bar
    internal static void Budget(VisualElement box, BudgetRule.Impact i, Place at, bool counted, Func<Tip.Info> tip, Color bad, Color good)
    {
        var b = box.style;
        AsItWas(box);
        b.display = counted && at != Place.Rest ? new StyleEnum<DisplayStyle>(StyleKeyword.Null) : DisplayStyle.None;   // (shown by the skin, on these pages only)
        if (box.hierarchy.parent is not { } line) return;
        var ls = line.style;
        if (!counted) { ls.height = BudgetPlain; return; }
        if (at == Place.Rest) { ls.position = Position.Absolute; ls.left = 220; ls.right = 0; ls.bottom = 0; ls.height = 30; return; }
        ls.height = BudgetH; ls.paddingRight = Side + 2 * BudgetCol; ls.paddingBottom = BudgetH - BudgetText;
        if (at == Place.First) ls.marginTop = BudgetTop;
        b.position = Position.Absolute; b.left = Side; b.right = Side; b.top = 0; b.bottom = 0;
        var all = Plain(box);
        all.style.flexGrow = 1;
        void Col(VisualElement row, int from, string text, float size, Color c, bool bold)
        {
            var l = Line(row, text, size, c, bold);
            l.style.position = Position.Absolute; l.style.right = from * BudgetCol; l.style.top = 0; l.style.bottom = 0; l.style.unityTextAlign = TextAnchor.MiddleRight;
        }
        VisualElement Row_(float top, float h)
        {
            var r = new VisualElement { pickingMode = PickingMode.Ignore };
            r.style.position = Position.Absolute; r.style.left = 0; r.style.right = 0; r.style.top = top; r.style.height = h;
            all.Add(r);
            return r;
        }
        if (at == Place.First)
        {
            var heads = Row_(-BudgetTop - 8, 20);   // under the heading
            Col(heads, 2, "Left now", 13, Muted, false); Col(heads, 1, "This deal", 13, Muted, false); Col(heads, 0, "Left after", 13, Muted, false);
        }
        bool known = i is { Known: true };
        var figures = Row_(0, BudgetText);
        Col(figures, 1, known ? i.ByBare : "-", 15, !known ? Muted : i.Frees ? good : Text, false);
        Col(figures, 0, !known ? "-" : i.Over ? i.ThenBare + " over" : i.ThenBare, 15, !known ? Muted : i.Over ? bad : Color.white, known);
        var s = Bar(all, known ? i : new BudgetRule.Impact(), bad, good, 7).style;
        s.position = Position.Absolute; s.left = 0; s.right = 0; s.top = BudgetText + 3;
        if (!known) return;
        Tip.Add(all, (mouse, area) =>
        {
            // the bar along its whole length, and the two figures
            if (mouse.y < BudgetText - 6 && mouse.x < area.xMax - 2 * BudgetCol) return null;
            var t = tip();
            if (t != null) { t.Side = TipRule.Side.Right; t.Free = box; }
            return t;
        });
    }

    // FM's line round it, as the skin has it
    internal static void AsItWas(VisualElement box)
    {
        var none = new StyleLength(StyleKeyword.Null);
        box.style.width = none; box.style.marginLeft = none;   // 16:9: on a loan FM's amount has the line
        if (box.hierarchy.parent is not { } line) return;
        var s = line.style;
        s.position = new StyleEnum<Position>(StyleKeyword.Null); s.left = none; s.right = none; s.bottom = none; s.height = none; s.marginTop = none; s.paddingRight = none; s.paddingBottom = none;
    }

    // The same where the cards aren't one panel (16:9): 312 wide, so a line has room for FM's name and amount and for one amount more:
    // what is left after the offer, or how far it goes over. A bar and words before it ("Over budget by") pushed that amount out of the
    // card (run of 0.48.2 at 16:9, 28 Dec 2026). i: null for a budget the offer has no part in. halves: false gives FM's amount the line
    private const float BudgetEnd = 122;
    internal static void Budget(VisualElement box, BudgetRule.Impact i, bool halves, Func<Tip.Info> tip, Color bad, Color good)
    {
        var b = box.style;
        b.display = halves ? new StyleEnum<DisplayStyle>(StyleKeyword.Null) : DisplayStyle.None;   // (shown by the skin, on these pages only)
        b.width = BudgetEnd; b.flexShrink = 0; b.alignSelf = Align.Stretch;
        b.flexDirection = FlexDirection.Row; b.alignItems = Align.Center; b.justifyContent = Justify.FlexEnd; b.marginLeft = Side;
        if (!halves || i is not { Known: true }) return;
        var line = Bit(box, 0, 6, 1, 0, Hex(Olr.Text, 0.2f), 0);
        line.style.height = StyleKeyword.Auto; line.style.bottom = 6;
        var all = Plain(box);
        all.style.flexDirection = FlexDirection.Row; all.style.alignItems = Align.Center; all.style.alignSelf = Align.Stretch;
        Line(all, i.ThenBare, 15, i.Over ? bad : i.Frees ? good : Color.white, true);
        Line(all, i.Over ? "over" : "left", 14, i.Over ? bad : Soft).style.marginLeft = 5;
        Tip.Add(all, (mouse, area) =>
        {
            var t = tip();
            if (t != null) { t.Side = TipRule.Side.Right; t.Free = box; }
            return t;
        });
    }

    // what is left, then this deal's part: taken from it, given back, or gone beyond the budget
    private static VisualElement Bar(VisualElement parent, BudgetRule.Impact i, Color bad, Color good, float high)
    {
        var rail = new VisualElement();
        rail.style.height = high; rail.style.flexDirection = FlexDirection.Row; rail.style.overflow = Overflow.Hidden; rail.style.backgroundColor = Step;
        Radius(rail, high / 2);
        parent.Add(rail);
        void Part(float share, Color c, float gap)
        {
            if (share <= 0) return;
            var e = new VisualElement { pickingMode = PickingMode.Ignore };
            e.style.flexGrow = share; e.style.flexBasis = 0; e.style.backgroundColor = c; e.style.marginLeft = gap;
            rail.Add(e);
        }
        Part(i.Left, Range, 0);
        Part(i.Part, i.Over ? bad : i.Frees ? good : Pop, i.Left > 0 ? 2 : 0);
        return rail;
    }
}
