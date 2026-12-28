using System;
using System.Collections.Generic;
using System.Diagnostics;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;

namespace Outlier;

// 0.10.14 (Nathan 22 Dec 01:20: "Form ratings need updating to the avg rating colours"): the small bars of a player's last
// five matches in FM's squad tables (the columns Ratings.BarColumn names, found by CellColour). FM gives a bar one of five
// colours by the whole number of its match's rating, so a 6.1 and a 6.9 looked alike; here each has its rating's colour, as
// the figures beside it have. The bar shows no figure, so its match is read from the list row FM bound it to ("playerform"),
// and read again when the row is another match's (a scroll gives a table's rows to other players).
internal static class FormBars
{
    private const string ListClass = "player-form-fixed-bars", BarClass = "data_display-graphs-bar_chart-bar";
    private const int Most = 5;                    // FM shows the last five matches

    internal sealed class Bar
    {
        public VisualElement E;
        public TypedValue Match;
        public float Rating = float.NaN;
        public Color? On;                          // the colour we gave it (null: FM's)
        public bool Set;                           // false: what an earlier look left on it goes with the first Paint
        public int Ask;                            // answers to an older match's ask are dropped
        public readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> Handles = new(1);
    }

    // The bars of one table cell
    internal sealed class Cell
    {
        public readonly List<Bar> Bars = new(Most);
        public int Tries, NextTry;
        public int Pass = -1, At;                  // the table's pass its matches were last looked at in, and the bar to go on from
    }

    private static int _notes;

    // Finds the cell's bars, reads their matches and paints them. False: no time left in this frame.
    // pass: each cell's matches are looked at once in a pass; CellColour starts one twice a second at most while the table
    // changes, and only when the last is through. some: this column has shown bars, so a cell without any may still get them
    // (a row given to a player who has played).
    internal static bool Look(Cell c, VisualElement cell, int frame, int pass, long until, bool some)
    {
        if (c.Bars.Count > 0 && c.Bars[0].E.panel == null) Forget(c, false);   // FM built the cell's content again
        if (c.Bars.Count < Most && frame >= c.NextTry && (some || c.Tries < 12))
        {
            if (Stopwatch.GetTimestamp() > until) return false;
            c.NextTry = frame + (++c.Tries < 8 ? 1 : 10);
            var list = cell.Q((string)null, ListClass);
            if (list != null)
            {
                var all = UQueryExtensions.Query(list).Class(BarClass).ToList();
                for (int i = 0; i < all.Count && c.Bars.Count < Most; i++)
                {
                    var e = all[i];
                    if (e != null && !c.Bars.Exists(b => b.E.Pointer == e.Pointer)) { c.Bars.Add(new Bar { E = e }); c.Pass = -1; }
                }
            }
        }
        if (c.Pass != pass)
        {
            if (c.At >= c.Bars.Count) c.At = 0;
            for (; c.At < c.Bars.Count; c.At++)
            {
                if (Stopwatch.GetTimestamp() > until) return false;
                Read(c.Bars[c.At], cell);
            }
            c.At = 0;
            c.Pass = pass;
        }
        return true;
    }

    private static void Read(Bar b, VisualElement cell)
    {
        var m = Fm.Context(b.E, "playerform", out _, true, cell);
        if (m == null ? b.Match == null && b.Set : b.Match != null && Same(m, b.Match)) return;
        b.Match = m;
        Fm.Release(b.Handles);
        int ask = ++b.Ask;
        if (m == null) { b.Rating = float.NaN; Paint(b); return; }   // never the last match's colour on a bar without one
        b.Handles.Add(Fm.Request(m, "MatchRating", v =>
        {
            if (ask != b.Ask) return;
            b.Rating = Fm.Num(v) is { } x ? RatingForm.Norm(x) : float.NaN;
            Fm.Release(b.Handles);
            try { Paint(b); } catch { }
            if (_notes++ < 2) Out.Line($"formbars: a match rated {RatingForm.Fmt(b.Rating)}, step {Ratings.Step(b.Rating)?.ToString() ?? "none"}");
        }));
    }

    private static bool Same(TypedValue a, TypedValue b)
    {
        try { return a.Pointer == b.Pointer || a.Equals(b); } catch { return false; }
    }

    // A match without a rating keeps FM's grey stub.
    private static void Paint(Bar b)
    {
        Color? col = Ratings.Step(b.Rating) != null ? RatingCol(b.Rating) : null;
        if (col == b.On && b.Set) return;   // nothing written: the panel doesn't change, and its tables aren't looked at again
        if (col != null) b.E.style.backgroundColor = col.Value; else b.E.style.backgroundColor = StyleKeyword.Null;
        b.On = col;
        b.Set = true;
    }

    // The league was read, or a colour changed in the panel.
    internal static void Repaint(Cell c) { foreach (var b in c.Bars) if (b.On != null) Paint(b); }

    // clear: the elements may live on in another view, as FM's classes have them
    internal static void Forget(Cell c, bool clear)
    {
        foreach (var b in c.Bars)
        {
            b.Ask++;
            Fm.Release(b.Handles);
            if (clear && b.On != null) try { b.E.style.backgroundColor = StyleKeyword.Null; } catch { }
        }
        c.Bars.Clear();
        c.Tries = c.NextTry = c.At = 0;
        c.Pass = -1;
    }
}
