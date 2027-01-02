using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine.UIElements;

namespace Outlier;

// An amount on Edit Search is written out: Wage had "£20,000 ..." where FM has "£20,000 p/w" (the runs of 0.58.3 and 0.58.4). The box of an amount has
// one width in every row, and grows only where its words need more; the rule and its limits: EditSearchRule.Amount. Conditions at 21:9; at 16:9 the row
// has no room left. Each amount is measured once, as its words change.
internal static class EditSearchAmount
{
    private sealed class One { public VisualElement Words; public TextElement Text; public VisualElement Arrow; public readonly List<VisualElement> Boxes = new(); public float[] Base; public float Extra; public string Said; public bool Two, Plain = true; }
    private static readonly Dictionary<IntPtr, One> Known = new();
    private static float _room;                                  // for the words of an amount, in a box as the template has it
    private static int _lines; private static bool _off;

    internal static void Drop() => Known.Clear();

    // words: the part of FM's box that the amount stands in
    internal static void Fit(VisualElement words)
    {
        if (_off) return;
        try
        {
            if (!Known.TryGetValue(words.Pointer, out var a))
            {
                if (Known.Count > 60) foreach (var gone in Known.Where(x => x.Value.Words.panel == null).Select(x => x.Key).ToList()) Known.Remove(gone);
                Known[words.Pointer] = a = new One { Words = words, Text = words.Q((string)null, "si-combobox__preview-element")?.TryCast<TextElement>(), Arrow = words.Q((string)null, "si-combobox__preview-element-chevron") };
                // from FM's box up to what FM shows or hides: all of them have the width (fit in editsearch.py)
                bool box = false; var e = words.hierarchy.parent;
                for (int i = 0; e != null && i < 14 && !e.ClassListContains("olr-es-row"); i++, e = e.hierarchy.parent)
                {
                    box |= e.ClassListContains("si-combobox"); if (box) a.Boxes.Add(e);
                    if (e.name is { } n && n.EndsWith("-visible") && box) break;
                }
                if (e == null || e.ClassListContains("olr-es-row") || Row(e) is not { } row || row.ClassListContains("olr-es-slim")) a.Boxes.Clear();
            }
            if (a.Text == null || a.Boxes.Count == 0 || a.Text.text is not { Length: > 0 } t) return;
            bool two = Row(words)?.Q("and-text-visible", (string)null)?.TryCast<SI.Bindable.SIVisible>() is { Value: true };
            if (t == a.Said && two == a.Two) return;
            if (a.Base == null)
            {
                if (a.Boxes.Any(b => !(b.layout.width > 60f)) || !(words.contentRect.width > 40f)) return;      // not laid out yet
                a.Base = a.Boxes.Select(b => b.layout.width).ToArray(); if (_room == 0f) _room = words.contentRect.width - EditSearchRule.AmountArrow;
            }
            float need = a.Text.MeasureTextSize(t, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x;
            if (!(need > 0f)) return;
            var (extra, plain) = EditSearchRule.Amount(need, _room, two); a.Said = t; a.Two = two;
            if (extra == a.Extra && plain == a.Plain) return;
            a.Extra = extra; a.Plain = plain;
            for (int i = 0; i < a.Boxes.Count; i++) a.Boxes[i].style.width = a.Boxes[i].style.minWidth = a.Base[i] + extra;
            if (a.Arrow != null) a.Arrow.style.display = plain ? StyleKeyword.Null : DisplayStyle.None;
            a.Text.style.paddingRight = plain ? StyleKeyword.Null : 0f;
            if (_lines++ < 6) EditSearch.Tell($"amount: \"{t}\" needs {need:0} of {_room:0}: its box is {a.Base[^1]:0} + {extra:0}{(plain ? "" : ", without its arrow")}");
        }
        catch (Exception e) { _off = true; EditSearch.Tell("amount: the boxes keep their width: " + Settings.FirstLine(e.Message)); }
    }

    private static VisualElement Row(VisualElement e) { while (e != null && !e.ClassListContains("olr-es-row")) e = e.hierarchy.parent; return e; }
}
