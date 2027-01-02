using System;

namespace Outlier;

// Where a tip stands that must leave something free to be read (owner 23 Dec 2026 14:19, on 0.14.0: the hint of a graph on the
// talks pages lay over the lines under it). It has a side, not a place that follows the mouse, and is held by the edges next to
// what stays free, so it is right in its first frame, before its size is known. All in the units of the page, from its top left.
internal static class TipRule
{
    internal enum Side { Mouse, Left, Right, Above }

    // Where a graph's hint opens (owner 23 Dec 2026 16:02, on 0.15.0: "You need to be right on the line - it isn't very nice to
    // use"): on the graph and a little to its sides, as high as the whole line it stands in. x: the mouse, from the line's left
    internal const float Room = 12;
    internal static bool Over(float x, float from, float to) => x >= from - Room && x <= to + Room;

    // from the page's own edges; null: that edge isn't held
    internal readonly record struct Spot(float? Left, float? Right, float? Top, float? Bottom);

    // Gap: to what stays free, past the tint its lines have at both sides. Wide, Tall: the most a tip needs
    internal const float Gap = 20, Wide = 360, Tall = 240, Edge = 8;

    // A card of w by h for something at x, y (wide, high) on a page of pw by ph: under its middle, over it where there is no room, on the page
    internal static (float X, float Y) Under(float x, float y, float wide, float high, float w, float h, float pw, float ph, float? aside = null)
    {
        // beside a list: from there to the right, as high as what is pointed at where the page has the room
        // (what is pointed at stands there itself: under it, from the list's edge on, and not over the list)
        bool beside = aside is { } from0 && from0 + w <= pw - Edge; float from = aside ?? 0;
        if (beside && x < from) return (from, (float)System.Math.Round(System.Math.Clamp(y - Edge, Edge, System.Math.Max(Edge, ph - h - Edge))));
        float at = beside ? from : System.Math.Clamp(x + (wide - w) / 2, Edge, System.Math.Max(Edge, pw - w - Edge)), low = y + high + Edge;
        if (low + h > ph - Edge) low = y - Edge - h >= Edge ? y - Edge - h : System.Math.Max(Edge, ph - h - Edge);
        return ((float)System.Math.Round(at), (float)System.Math.Round(low));
    }

    // A card that can be pressed stays while the mouse is on it, and on the way to it: between what it was opened from and its nearest side, a strip
    // that widens to the card's own height (or width, under or over it). 0: neither, 1: on the way, 2: on the card. Boxes: left, top, right, bottom
    internal static int Reach(float x, float y, (float L, float T, float R, float B) from, (float L, float T, float R, float B) card)
    {
        if (x >= card.L && x <= card.R && y >= card.T && y <= card.B) return 2;
        if (x >= from.L && x <= from.R && y >= from.T && y <= from.B) return 1;
        static bool Between(float at, float a, float b, float side, float a1, float a2, float b1, float b2)
        {
            if (b - a is > -0.5f and < 0.5f) return false; float p = (at - a) / (b - a); return p is >= 0 and <= 1 && side >= a1 + (b1 - a1) * p - 2 && side <= a2 + (b2 - a2) * p + 2;
        }
        if (card.L >= from.R) return Between(x, from.R, card.L, y, from.T, from.B, card.T, card.B) ? 1 : 0;
        if (card.R <= from.L) return Between(x, from.L, card.R, y, from.T, from.B, card.T, card.B) ? 1 : 0;
        if (card.T >= from.B) return Between(y, from.B, card.T, x, from.L, from.R, card.L, card.R) ? 1 : 0;
        return card.B <= from.T && Between(y, from.T, card.B, x, from.L, from.R, card.L, card.R) ? 1 : 0;
    }

    // A tip about a slice of a pizza, or its row (owner 25 Dec 2026 16:08: his picture has it over the rows of the very table it belongs to). One
    // width, so that it stands still while what it says changes. Low: the most it needs in height, with a name on two lines
    internal const float Slim = 260, Low = 170, Off = 12;

    // How high such a tip is, from what it says (Tip.Fill's sizes, rather a little more), so that it is whole on the page in its first frame
    // (owner 27 Dec 2026, of one that ran off the top: "The hover still looks cut off")
    internal static float High(string title, System.Collections.Generic.IReadOnlyList<(string Label, string Value)> rows, string note)
    {
        float h = 21 + 18 * Lines(title, 27) + 6 + (string.IsNullOrEmpty(note) ? 0 : 6 + 15 * Lines(note, 38));
        foreach (var (label, value) in rows) h += Alone(label) ? 2 + 17 * Lines(value, 34) : 2 + 16 * Math.Max(Lines(value, (value?.Length ?? 0) <= 24 ? 99 : 18), Lines(label, 30 - Math.Min(18, value?.Length ?? 0)));
        return h;
    }

    // A line that says something of its own, with no name beside it: it has the tip's whole width, from the left. As the value of an empty name it got 60% of it, at the right, and was
    // laid out as if it were lower than it is (run of 0.59.0: the last line stood outside the box)
    internal static bool Alone(string label) => string.IsNullOrEmpty(label);

    // Lines a text breaks into at its spaces with so many letters to a line
    private static int Lines(string s, int wide)
    {
        int n = 1, at = 0;
        foreach (var w in (s ?? "").Split(' ')) { if (at > 0 && at + 1 + w.Length > wide) { n++; at = w.Length; } else at += w.Length + (at > 0 ? 1 : 0); }
        return n;
    }

    // In the empty room under something (from its left edge l, below its foot b); null: not enough of it
    internal static Spot? Spare(float l, float b, float w, float h, float need) =>
        l >= Edge && l + Slim <= w - Edge && b + Off + need <= h - Edge ? new Spot(l, null, b + Off, null) : null;

    // Left of a page whose left edge is at l, as high as what the mouse is on (y its middle); null: no room there
    internal static Spot? Beside(float l, float y, float h, float need) => l - Off - Slim < Edge ? null : new Spot(l - Off - Slim, null, Math.Clamp(y - need / 2, Edge, Math.Max(Edge, h - Edge - need)), null);

    // Where nothing leaves it room beside what it is about: at the page's top, whole
    internal static Spot Top(float x, float w) => new(Math.Clamp(x - Slim / 2, Edge, Math.Max(Edge, w - Edge - Slim)), null, Edge, null);

    // Clear of a panel (l, t, r, b): under it, over it or at its side, whichever comes first with room. x, y: the middle of what the mouse is
    // on. null: no side has the room
    internal static Spot? Clear(float l, float t, float r, float b, float x, float y, float w, float h, float need = Low)
    {
        float left = Math.Clamp(x - Slim / 2, Edge, Math.Max(Edge, w - Edge - Slim)), top = Math.Clamp(y - need / 2, Edge, Math.Max(Edge, h - Edge - need));
        if (b + Edge + need <= h - Edge) return new Spot(left, null, b + Edge, null);
        if (t - Edge - need >= Edge) return new Spot(left, null, null, h - t + Edge);
        if (r + Off + Slim <= w - Edge) return new Spot(r + Off, null, top, null);
        if (l - Off - Slim >= Edge) return new Spot(null, w - l + Off, top, null);
        return null;
    }

    // Clear of a pizza that stands by itself: at its right, or its left
    internal static Spot? Beside(float x, float y, float r, float w, float h, float need = Low)
    {
        float top = Math.Clamp(y - need / 2, Edge, Math.Max(Edge, h - Edge - need));
        if (x + r + Off + Slim <= w - Edge) return new Spot(x + r + Off, null, top, null);
        if (x - r - Off - Slim >= Edge) return new Spot(null, w - x + r + Off, top, null);
        return null;
    }

    // l, t, r, b: what stays free. from, to: the line the mouse is on, from its top to its foot. w, h: the page
    internal static Spot Beside(Side side, float l, float t, float r, float b, float from, float to, float w, float h)
    {
        bool left = side == Side.Left && l - Gap - Wide >= Edge, right = side == Side.Right && r + Gap + Wide <= w - Edge;
        if (left || right)
        {
            // its foot at the line's, or where that leaves no room its top at the line's
            bool up = to - Tall >= Edge;
            return new Spot(right ? r + Gap : null, left ? w - l + Gap : null, up ? null : from, up ? h - to : null);
        }
        bool over = t - Edge - Tall >= Edge, start = l + Wide <= w - Edge;
        return new Spot(start ? l : null, start ? null : w - r, over ? null : b + Edge, over ? h - t + Edge : null);
    }
}
