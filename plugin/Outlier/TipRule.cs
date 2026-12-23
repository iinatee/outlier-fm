namespace Outlier;

// Where a tip stands that must leave something free to be read (Nathan 23 Dec 2026 14:19, on 0.14.0: the hint of a graph on the
// talks pages lay over the lines under it). It has a side, not a place that follows the mouse, and is held by the edges next to
// what stays free, so it is right in its first frame, before its size is known. All in the units of the page, from its top left.
internal static class TipRule
{
    internal enum Side { Mouse, Left, Right, Above }

    // Where a graph's hint opens (Nathan 23 Dec 2026 16:02, on 0.15.0: "You need to be right on the line - it isn't very nice to
    // use"): on the graph and a little to its sides, as high as the whole line it stands in. x: the mouse, from the line's left
    internal const float Room = 12;
    internal static bool Over(float x, float from, float to) => x >= from - Room && x <= to + Room;

    // from the page's own edges; null: that edge isn't held
    internal readonly record struct Spot(float? Left, float? Right, float? Top, float? Bottom);

    // Gap: to what stays free, past the tint its lines have at both sides. Wide, Tall: the most a tip needs
    internal const float Gap = 20, Wide = 360, Tall = 240, Edge = 8;

    // A card of w by h for something at x, y (wide, high) on a page of pw by ph: under its middle, over it where there is no room, on the page
    internal static (float X, float Y) Under(float x, float y, float wide, float high, float w, float h, float pw, float ph)
    {
        float at = System.Math.Clamp(x + (wide - w) / 2, Edge, System.Math.Max(Edge, pw - w - Edge)), low = y + high + Edge;
        if (low + h > ph - Edge) low = y - Edge - h >= Edge ? y - Edge - h : System.Math.Max(Edge, ph - h - Edge);
        return ((float)System.Math.Round(at), (float)System.Math.Round(low));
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
