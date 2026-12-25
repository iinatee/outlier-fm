using System;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;

namespace Outlier;

// 0.14: draws what RailCards.cs says about a row of the page list (drawing v6): a card right of the list, its name at the height of
// the row. Tip.cs shows it (one card at most, over the page, letting the mouse through) and asks Rail.cs which row the mouse is on.
internal static class RailTip
{
    internal const float Wide = 304f, Gap = 8f, Bar = 62f, Edge = 10f;       // Bar: under the top bar; Edge: free under it at the screen's lower end
    private const float Pad = 14f, Body = 13f, Letter = 7.1f, Tall = 10f, Full = Wide - 2 * Pad - 2;      // Letter, Tall: about as wide as one is at 13, and in the name, for the height before it is laid out
    private static Color Ground => Hex(Olr.Bar); private static Color Side => Hex(Olr.Action); private static Color Hair => new(0.89f, 0.91f, 0.93f, 0.13f); private static Color Quiet => Hex(Olr.Soft); private static Color Clear => Hex(Olr.Text); private static Color Figure => Hex(Olr.Second);

    internal static Color Ink(RailTone t) => t switch { RailTone.Look => Hex(Olr.Amber), RailTone.Bad => Hex(Olr.BadText), RailTone.Good => Hex(Olr.GoodText), _ => Clear };

    internal static VisualElement Make()
    {
        var box = new VisualElement { name = "olr-rail-tip", pickingMode = PickingMode.Ignore };
        var s = box.style;
        s.position = Position.Absolute; s.width = Wide; s.backgroundColor = Ground;
        s.paddingLeft = Pad; s.paddingRight = Pad; s.paddingTop = 10; s.paddingBottom = 11;
        Border(box, 1, Side); Radius(box, 7);
        return box;
    }

    internal static void Fill(VisualElement box, RailCard c)
    {
        box.Clear();
        var head = Line(box);
        head.style.alignItems = Align.Center;
        var name = Words(head, c.Name, 18f, Color.white, true);
        name.style.flexShrink = 1; name.style.flexGrow = 1; name.style.minWidth = 0;
        if (c.Figure != "") { var f = Words(Under(c) ? box : head, c.Figure, Body, Figure); if (!Under(c)) { f.style.whiteSpace = WhiteSpace.NoWrap; f.style.flexShrink = 0; f.style.marginLeft = 10; } }
        Words(box, c.For, Body, Quiet).style.marginTop = 1;
        if (c.Lines.Count > 0)
        {
            var list = Part(box);
            bool first = true;
            foreach (var l in c.Lines)
            {
                var r = l.Long || l.Value == "" ? new VisualElement { pickingMode = PickingMode.Ignore } : Line(list);
                if (r.hierarchy.parent == null) list.Add(r);
                r.style.marginTop = first || l.Label == "" ? 0 : 3; first = false;
                if (l.Label != "")
                {
                    var t = Words(r, l.Label, Body, l.Value == "" ? Ink(l.Tone) : Quiet, l.Value == "" && l.Tone != RailTone.None);
                    if (!l.Long) t.style.flexShrink = 1;
                }
                if (l.Value == "") continue;
                var v = Words(r, l.Value, Body, Ink(l.Tone), !l.Long);
                if (l.Long) continue;
                v.style.whiteSpace = WhiteSpace.NoWrap; v.style.flexShrink = 0; v.style.marginLeft = 14; v.style.unityTextAlign = TextAnchor.MiddleRight;
            }
        }
        if (c.Under != "") Words(Part(box), c.Under, Body, Quiet);
    }

    // Name and figure don't fit on one line: the figure goes under it, the name stays whole
    private static bool Under(RailCard c) => c.Figure != "" && c.Name.Length * Tall + 10f + c.Figure.Length * Letter > Full - 8f;

    private static VisualElement Line(VisualElement at)
    {
        var r = new VisualElement { pickingMode = PickingMode.Ignore };
        r.style.flexDirection = FlexDirection.Row; r.style.justifyContent = Justify.SpaceBetween;
        at.Add(r);
        return r;
    }

    // a part of the card under a hairline
    private static VisualElement Part(VisualElement at)
    {
        var p = new VisualElement { pickingMode = PickingMode.Ignore };
        p.style.marginTop = 8; p.style.paddingTop = 7; p.style.borderTopWidth = 1; p.style.borderTopColor = Hair;
        at.Add(p);
        return p;
    }

    private static Label Words(VisualElement at, string s, float size, Color c, bool bold = false)
    {
        var l = Lbl(at, s, size, c, bold);
        l.style.whiteSpace = WhiteSpace.Normal; l.pickingMode = PickingMode.Ignore;
        return l;
    }

    // About how high it will be. Only for where it goes in its first frame.
    internal static float High(RailCard c)
    {
        const float line = 19.8f, full = Full;
        static float Rows(string s, float wide, float letter)       // whole words, as they are wrapped
        {
            int most = (int)(wide / letter), rows = 1, at = 0;
            foreach (string w in s.Split(' ')) { if (at > 0 && at + 1 + w.Length > most) { rows++; at = 0; } at += (at > 0 ? 1 : 0) + w.Length; }
            return rows;
        }
        float h = 24f + Rows(c.Name, full - (c.Figure == "" || Under(c) ? 0f : 10f + c.Figure.Length * Letter), Tall) * 27.6f + (Under(c) ? line : 0f) + Rows(c.For, full, Letter) * line;
        if (c.Lines.Count > 0) h += 16f;
        foreach (var l in c.Lines) h += (l.Label == "" ? 0f : 3f) + (l.Long ? (l.Label == "" ? 0f : line) + Rows(l.Value, full, Letter) * line : line);
        if (c.Under != "") h += 16f + Rows(c.Under, full, Letter) * line;
        return h;
    }

    // Where it goes in a screen this high: from its top (row: the middle of the row), or, near the lower end, its distance from there
    internal static (float Top, bool FromBottom) Place(float row, float high, float screen)
    {
        float top = Math.Max(Bar, row - 23f);
        return top + high > screen - Edge ? (Edge, true) : (top, false);
    }

    internal static int Key(RailCard c)
    {
        var h = new HashCode();
        h.Add(c.Name); h.Add(c.Figure); h.Add(c.For); h.Add(c.Under);
        foreach (var l in c.Lines) { h.Add(l.Label); h.Add(l.Value); h.Add(l.Tone); }
        return h.ToHashCode();
    }
}
