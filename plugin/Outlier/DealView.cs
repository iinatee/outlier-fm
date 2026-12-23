using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;

namespace Outlier;

// What Outlier draws on the talks pages (drawings v6, Nathan's pick of 22 Dec 2026 19:04): the player beside ours of the
// position with FM's own ability stars, the verdict with the facts it comes from, the key figures over them, and what the deal
// does to the budgets. Negotiation.cs says what stands in them and where; DealRule.cs judges. The lines are the player header's
// (drawings v8, after Nathan's "in the player header style" of 23 Dec): a name at the left, its figure at the right, every
// other line tinted, ratings in FM's pill.
//
// Every text is in FM's own font (its class "sitext" on the box: what is in it inherits it).
internal static class DealView
{
    internal static readonly Color Range = Hex(0x6F93BD), Hair = Hex(0xE3E8EE, 0.055f);
    private static readonly Color Tinted = Hex(0x9DB9DA, 0.075f);   // the player header's (.olr-neg-odd, .olr-ov-band)
    private const float Side = 12;                                  // how far it reaches past the text on both sides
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
        Line(e, text, 13, Color.white, true);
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

        // cols: a label and a width in percent; 0 for as wide as what is in it, below 0 for the same as long as there is room for it
        // beside the names: down to that many units it is what gives way. The names get what is left, and what they need up to
        // NamesMost of the table.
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
            var head = Head(all, HeadH);
            _title = Lbl(head, "", 16, Text, true); Clip(_title);
            _right = Line(head, "", 13, Muted); _right.style.marginLeft = 16;
            var body = Row(all);
            void Under(float x, float y, float h, Color c, float r) { var e = Bit(body, x, y, 0, h, c, r); e.style.width = StyleKeyword.Auto; e.style.right = x; }
            Under(0, LabelsH, 1, Hair, 0);
            for (int i = 1; i < rows.Count + (none == "" ? 0 : 1); i += 2) Under(-Side, LabelsH + i * RowH, RowH, Tinted, 4);
            VisualElement Column(float w)
            {
                var c = new VisualElement();
                body.Add(c);
                if (w > 0) { c.style.width = new StyleLength(new Length(w, LengthUnit.Percent)); c.style.paddingLeft = 10; }
                else c.style.marginLeft = Gap;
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
            if (cols.Any(c => c.W < 0)) { names.style.flexShrink = 0; names.style.maxWidth = new StyleLength(new Length(NamesMost, LengthUnit.Percent)); }
            else { names.style.flexBasis = 0; names.style.minWidth = 0; }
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
                Clip(Lbl(c, rows[i].Name, 14, i == 0 ? Color.white : Text, true));   // (not Fill: its width has to count)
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

    // width: of the panel. height: of a line. also: said after the verdict, in red
    internal static void Verdict(VisualElement box, string title, DealRule.Verdict v, string also, IReadOnlyList<DealRule.Line> lines, float width, float height)
    {
        var all = Sheet(box);
        var head = Head(all, HeadH);
        Clip(Lbl(head, title, 16, Text, true));
        var right = Row(head);
        right.style.alignItems = Align.Center; right.style.flexShrink = 0; right.style.marginLeft = 12;
        // with both beside the title a narrow panel (a transfer's, 389 on Nathan's screen) has room for smaller ones only; so has the
        // promises' (448) beside its long title, which was cut in 0.11
        bool both = also != "" && v.Word != "", small = width < (both ? 436 : title.Length > 20 ? 480 : 0);
        float size = v.Steps > 0 && !small ? 16 : 14;
        if (v.Steps > 0)
            for (int i = 0; i < 5; i++)
            {
                var s = new VisualElement { pickingMode = PickingMode.Ignore };
                s.style.width = small ? 8 : width < 460 ? 12 : 16; s.style.height = 5; s.style.marginRight = i == 4 ? (small ? 8 : 10) : small ? 2 : 3; s.style.backgroundColor = i < v.Steps ? Tint(v.Tone) : Step;
                Radius(s, 2.5f);
                right.Add(s);
            }
        if (v.Word != "") Line(right, both ? v.Word + "," : v.Word, size, Tint(v.Tone), v.Steps > 0);
        if (both) Line(right, also, size, Tint(DealRule.Tone.Bad), true).style.marginLeft = 4;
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
            Tip.Add(graph, (mouse, area) =>
            {
                var i = new Tip.Info { Title = line.Label, Accent = Tint(line.Tone), Note = line.Note == "" ? null : line.Note, Side = TipRule.Side.Left, Free = all };
                foreach (var (label, value) in line.Tip) i.Row(label, value);
                return i;
            });
        }
    }

    // Hints (Nathan 23 Dec 14:19, on 0.14.0): they open on the graph alone, not on the whole line or figure, and stand beside what
    // is read there, never on it (Tip.Info.Free).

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
        foreach (var t in ticks) if (!double.IsNaN(t)) Bit(e, Mathf.Clamp(X(t) - 1, 0, w - 2), h / 2 - 5.5f, 2, 11, Mark, 1);
        if (double.IsNaN(dot)) return e;
        // a ring of the page's colour keeps it apart from a tick it stands on
        var d = Bit(e, Mathf.Clamp(X(dot) - 6.5f, -1.5f, w - 11.5f), h / 2 - 6.5f, 13, 13, Pop, 6.5f);
        Border(d, 2, Base);
        return e;
    }

    // ---- key figures ----------------------------------------------------------------------------------------------------------

    internal sealed class Figure
    {
        public string Label = "", Value = "";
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
        if (figures.Any(f => f.Ours.Any(o => o.Pct != null))) { Sign(2, 11, Mark, 14); Line(legend, ours, 13, Soft); }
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
            Explain(s, f, who, TipRule.Side.Above, all, c);
        }
    }

    private static void Explain(VisualElement graph, Figure f, string who, TipRule.Side side, VisualElement free, VisualElement along = null) => Tip.Add(graph, (mouse, area) =>
    {
        var t = new Tip.Info { Side = side, Free = free, Along = along, Title = f.Label, Accent = Pop, Note = f.Pct == null ? null : "The second number is the percentile: 80 is better than 80 in every 100." };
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
            if (graph != null) Explain(graph, f, who, TipRule.Side.Right, all);
        }
    }

    // a place in one of FM's cards: what is in it isn't bold as the skin's facts are, nor centred as in FM's button round the card
    private static VisualElement Plain(VisualElement box)
    {
        var all = Sheet(box);
        all.style.unityFontStyleAndWeight = FontStyle.Normal; all.style.unityTextAlign = TextAnchor.UpperLeft;
        return all;
    }

    // a fact among FM's own in the player's report, on a line that is there (.olr-neg-fact). more: what it comes to, before it
    internal static void Fact(VisualElement box, string name, string value, Color col, string more, bool rating = false)
    {
        var all = Plain(box);
        all.style.flexGrow = 1; all.style.flexDirection = FlexDirection.Row; all.style.alignItems = Align.Center;
        Line(all, name, 14, Soft).style.flexGrow = 1;
        if (more != "") Line(all, more, 13, Muted).style.marginRight = 8;
        if (rating) Pill(all, value, col); else Line(all, value, 15, col, col != Text && col != Muted);
    }

    private static string Figured(string value, int? pct) => pct is { } p ? $"{value}  \u00b7  {Tip.Ord(p)}" : value;

    // ---- what the deal does to a budget -----------------------------------------------------------------------------------------

    // On a contract's card: what is left now, what this deal takes or gives, what is left after it, and the same as a bar.
    // side: the room at its sides. two: there is another budget on the card
    internal static void Budget(VisualElement box, BudgetRule.Impact i, Color bad, Color good, float side, bool two)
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
        Col("Left now", i.NowText, Text, Align.FlexStart);
        Col("This deal", i.ByText, i.Frees ? good : Text, Align.Center);
        Col(i.Over ? "Over budget by" : "Left after", i.ThenText, i.Over ? bad : Color.white, Align.FlexEnd);
        Bar(all, i, bad, good, 6).style.marginTop = 6;
    }

    // The second half of a budget's line on the transfer page, whose first has FM's amount of what is left now: what is left after
    // the offer, with a bar of it. i: null for a budget the offer has no part in. halves: false gives FM's amount the whole line
    internal static void Budget(VisualElement box, BudgetRule.Impact i, bool halves, string words, Func<Tip.Info> tip, Color bad, Color good)
    {
        var b = box.style;
        b.display = halves ? new StyleEnum<DisplayStyle>(StyleKeyword.Null) : DisplayStyle.None;   // (shown by the skin, on these pages only)
        b.width = new StyleLength(new Length(50, LengthUnit.Percent)); b.flexShrink = 0; b.alignSelf = Align.Stretch;
        b.flexDirection = FlexDirection.Row; b.alignItems = Align.Center; b.marginLeft = Side; b.paddingLeft = Side;
        if (!halves || i is not { Known: true }) return;
        var line = Bit(box, 0, 6, 1, 0, Hex(0xE3E8EE, 0.2f), 0);
        line.style.height = StyleKeyword.Auto; line.style.bottom = 6;
        var all = Plain(box);
        all.style.flexGrow = 1; all.style.flexDirection = FlexDirection.Row; all.style.alignItems = Align.Center;
        Line(all, words, 14, Soft).style.marginRight = 12;
        // (a bar of 4 is hard to hit: its place is as high as the other graphs')
        var bar = new VisualElement { pickingMode = PickingMode.Ignore };
        bar.style.height = 16; bar.style.justifyContent = Justify.Center; bar.style.flexGrow = 1; bar.style.flexBasis = 0; bar.style.marginRight = 12;
        all.Add(bar);
        Bar(bar, i, bad, good, 4);
        Line(all, i.ThenBare, 15, i.Over ? bad : i.Frees ? good : Color.white, true);
        Tip.Add(bar, (mouse, area) =>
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
