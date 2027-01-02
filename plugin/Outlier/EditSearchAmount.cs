using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine.UIElements;

namespace Outlier;

// An amount on Edit Search is written out: Wage had "£20,000 ..." where FM has "£20,000 p/w" (the runs of 0.58.3 and 0.58.4). The box of an amount has
// one width in every row, and grows where its words need more; what gives way for it: EditSearchRule.Amounts.
//
// How much room the words have is NOT measured: FM's own box is as wide as its words until ours has been laid out, so the first look gave back the width
// of whatever amount came first. In 0.59.0 that was "£100M" (53, every box too wide, nothing cut), in 0.59.1 "£20,000 p/w" itself (99, and its end cut).
// The room follows from the template. What is measured is the row's free space, from one and the same layout, and afterwards whether the words have
// what they need: if not, they get the rest.
internal static class EditSearchAmount
{
    private sealed class One { public VisualElement Words, Arrow; public TextElement Text; public readonly List<VisualElement> Boxes = new(); public float Extra, Size = 1f; }
    private sealed class Line { public VisualElement Of, End, Name; public TextElement Called; public readonly List<One> All = new(); public bool Slim, Seen; public string Said, Key; public float Free, Given, Short; public int Tries, At; }
    private static readonly Dictionary<IntPtr, Line> Lines = new();
    private static readonly Dictionary<IntPtr, VisualElement> Known = new();      // the amounts that are in one of them, or can't be
    private static int _lines, _bad, _full = 300;

    internal static void Drop() { Lines.Clear(); Known.Clear(); _full = 300; }

    // words: the part of FM's box that an amount of a condition stands in
    internal static void Add(VisualElement words)
    {
        if (_bad > 2 || Known.ContainsKey(words.Pointer)) return;
        if (Known.Count > _full)                                 // FM made others in their place
        {
            foreach (var gone in Lines.Where(x => x.Value.Of.panel == null).Select(x => x.Key).ToList()) Lines.Remove(gone);
            foreach (var gone in Known.Where(x => x.Value.panel == null).Select(x => x.Key).ToList()) Known.Remove(gone);
            _full = Math.Max(300, Known.Count * 2);
        }
        Known[words.Pointer] = words;
        var a = new One { Words = words, Text = words.Q((string)null, "si-combobox__preview-element")?.TryCast<TextElement>(), Arrow = words.Q((string)null, "si-combobox__preview-element-chevron") };
        // from FM's box up to what FM shows or hides: all of them have the width (fit in editsearch.py), those within the outline two less
        bool box = false, whole = false; var e = words.hierarchy.parent;
        for (int i = 0; e != null && i < 14 && !whole && !e.ClassListContains("olr-es-row"); i++, e = e.hierarchy.parent)
        {
            box |= e.ClassListContains("si-combobox"); if (!box) continue;
            a.Boxes.Add(e); whole = e.name is { } n && n.EndsWith("-visible");
        }
        if (a.Text == null || !whole) return;
        var row = e; while (row != null && !row.ClassListContains("olr-es-row")) row = row.hierarchy.parent;
        if (row == null) return;
        if (!Lines.TryGetValue(row.Pointer, out var l))
        {
            var called = row.Q("condition-name-text", (string)null)?.TryCast<TextElement>();
            Lines[row.Pointer] = l = new Line { Of = row, End = row.Q("divider-delete-container", (string)null), Called = called, Name = called?.hierarchy.parent, Slim = row.ClassListContains("olr-es-slim") };
        }
        l.All.Add(a);
    }

    internal static void Fit()
    {
        if (_bad > 2) return;
        foreach (var l in Lines.Values)
            try { if (l.Of.panel != null && l.End != null) Fit(l); }
            catch (Exception e) { l.End = null; _bad++; EditSearch.Tell("amount: a row keeps its widths: " + Settings.FirstLine(e.Message)); }
    }

    // the name's column as the template has it, where it has given way to an amount; else 0
    internal static float NameRoom(VisualElement row) => Lines.TryGetValue(row.Pointer, out var l) && l.Given > 0f ? l.Slim ? EditSearchRule.NameWideSlim : EditSearchRule.NameWide : 0f;

    // not by what FM's SIVisible says: whether that is turned round stands in each one's binding
    private static bool Shows(One o) { var of = o.Boxes[^1]; return of.layout.width > 60f && of.resolvedStyle.display != DisplayStyle.None; }

    private static void Fit(Line l)
    {
        One a = null, b = null;
        for (int i = 0; i < l.All.Count && b == null; i++) if (Shows(l.All[i])) { if (a == null) a = l.All[i]; else b = l.All[i]; }
        if (a == null) { Name(l, 0f); l.Said = l.Key = null; return; }
        string ta = a.Text.text, tb = b?.Text.text, name = l.Called?.text;
        if (string.IsNullOrEmpty(ta) || b != null && string.IsNullOrEmpty(tb)) return;
        float wide = l.Slim ? EditSearchRule.AmountWideSlim : EditSearchRule.AmountWide, free = Free(l, a, b, wide);
        if (float.IsNaN(free)) return;                           // not laid out yet
        string said = name + "\n" + ta + "\n" + tb, key = name + "\n" + (b != null);
        bool other = said != l.Said;
        if (!other && Math.Abs(free - l.Free) < 4f && (l.Seen || Whole(l, a, ta, b, tb, wide))) return;
        if (other) { l.Short = 0f; l.Tries = 0; }
        l.Said = said; l.Free = free; l.Seen = false; l.At = Beat.Count;
        float na = Need(a.Text, ta) / a.Size, nb = b == null ? 0f : Need(b.Text, tb) / b.Size;
        if (!(na > 0f) || b != null && !(nb > 0f)) { l.Said = null; return; }
        // a name in one line can do with less than its column
        float column = l.Slim ? EditSearchRule.NameWideSlim : EditSearchRule.NameWide, called = l.Name == null || string.IsNullOrEmpty(name) ? 0f : Need(l.Called, name);
        float slack = called > 0f && called < column - 1f ? column - called - 8f : 0f;
        bool same = key == l.Key; l.Key = key;
        var r = EditSearchRule.Amounts(na + l.Short, b == null ? 0f : nb + l.Short, l.Slim, free, slack, same ? a.Extra : 0f, same && b != null ? b.Extra : 0f);
        Box(a, r.A, r.Arrow, r.Size, wide, l.Slim); if (b != null) Box(b, r.B, r.Arrow, r.Size, wide, l.Slim);
        Name(l, r.Name);
        if (r.A + r.B + r.Name > 0f && _lines++ < 12)
            EditSearch.Tell($"amount: \"{ta}\" needs {na:0}{(b == null ? "" : $", \"{tb}\" {nb:0}")}: + {r.A:0}{(b == null ? "" : $" and {r.B:0}")} of {free:0} free{(r.Arrow ? "" : ", without the arrows")}{(r.Name > 0f ? $", {r.Name:0} from the name's column" : "")}{(r.Size < 1f ? $", letters at {r.Size:0.00}" : "")}");
    }

    // What the row has left at its end with the boxes and the name as the template has them. Everything in it is from one layout, so it doesn't matter
    // whether the boxes have their new widths already
    private static float Free(Line l, One a, One b, float wide)
    {
        float gap = float.NaN, at = a.Boxes[^1].layout.width, bt = b == null ? wide : b.Boxes[^1].layout.width, row = l.Of.layout.width;
        if (!(at > 60f && bt > 60f && row > 60f)) return float.NaN;
        for (int i = 0; i < l.End.hierarchy.childCount; i++) { var p = l.End.hierarchy[i].layout; if (p.width > 1f && !(p.x >= gap)) gap = p.x; }
        float over = Math.Max(0f, l.End.layout.xMax - row), given = l.Name == null ? 0f : Math.Max(0f, (l.Slim ? EditSearchRule.NameWideSlim : EditSearchRule.NameWide) - l.Name.layout.width);
        return gap - over + (at - wide) + (bt - wide) - (given > 3f ? given : 0f) - 4f;
    }

    private static float Need(TextElement of, string t) => of.MeasureTextSize(t, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x;

    // Whether the words have what they need, once the boxes stand as we want them. If not, the boxes get the rest
    private static bool Whole(Line l, One a, string ta, One b, string tb, float wide)
    {
        if (Beat.Count < l.At + 2) return true;             // what is laid out is still from before
        bool Stands(One o) => Math.Abs(o.Boxes[^1].layout.width - wide - o.Extra) <= 2f && o.Text.contentRect.width > 0f;
        float Lack(One o, string t) => Need(o.Text, t) - o.Text.contentRect.width;
        if (!Stands(a) || b != null && !Stands(b)) return true;  // not laid out yet: in the next look
        float lack = b == null ? Lack(a, ta) : Math.Max(Lack(a, ta), Lack(b, tb));
        l.Seen = true;
        if (lack <= 0.6f || l.Tries++ > 2) return true;
        l.Short += lack + 1f;
        if (_lines++ < 12) EditSearch.Tell($"amount: \"{ta}\"{(b == null ? "" : $" or \"{tb}\"")} is {lack:0} short in its box: it gets the rest");
        return false;
    }

    private static void Box(One o, float extra, bool arrow, float size, float wide, bool slim)
    {
        if (extra != o.Extra || Math.Abs(o.Boxes[^1].layout.width - wide - extra) > 2f)
        {
            int edge = o.Boxes.FindIndex(b => b.resolvedStyle.borderLeftWidth > 0f);
            for (int i = 0; i < o.Boxes.Count; i++) o.Boxes[i].style.width = o.Boxes[i].style.minWidth = wide + extra - (i < edge ? 2f : 0f);
        }
        o.Extra = extra;
        if (size != o.Size) o.Text.style.fontSize = size < 1f ? (float)Math.Floor(o.Text.resolvedStyle.fontSize / o.Size * size * 2f) / 2f : StyleKeyword.Null;
        o.Size = size;
        if (slim) return;                                        // no arrow there
        if (o.Arrow != null) o.Arrow.style.display = arrow ? StyleKeyword.Null : DisplayStyle.None;
        if (arrow) o.Text.style.paddingRight = StyleKeyword.Null; else o.Text.style.paddingRight = 0f;      // not in one: C# takes 0f for a keyword there
    }

    private static void Name(Line l, float less)
    {
        if (l.Name == null || less == l.Given) return;
        l.Given = less; l.Name.style.width = (l.Slim ? EditSearchRule.NameWideSlim : EditSearchRule.NameWide) - less;
    }
}
