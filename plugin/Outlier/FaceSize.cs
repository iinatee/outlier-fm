using System;
using System.Collections.Generic;

namespace Outlier;

// The sizes of a player's picture in Outlier's rows, and the ones it goes through on its way into Outlier's own copies
// (Faces). Pure, so it is tested without the game.
internal static class FaceSize
{
    public const float Row = 24f;     // FM's on the squad screen
    public const float Small = 20f;   // in rows under 30 high, and where a name has little room
    public const float Tiny = 14f;    // in a tile's graph (FM has a 14 of its own for tight cells)
    public const float Large = 44f;   // 0.10.15: a club's badge in a manager's header (badges only: a player's picture is not kept this large)
    public const float Icon = 18f;    // the hover icon after it: 16 and 2 before the name (PlayerIcon.Room)

    // The three sizes, and which of them a picture asked for at this size is.
    public static readonly float[] All = { Row, Small, Tiny };
    // 0.10.15: the club pages' own (ClubPlan, ClubHistoryPlan), and Large. A picture is made in one of these only once a page asks for it.
    public static readonly float[] More = { 16f, 28f, 34f, 40f, 52f, 88f, Large };
    // For the build after 0.19 (Nathan 23 Dec 22:34, on 0.19.0: "Can we sharpen the badges"): any other size has a copy of its own too, once a
    // page asks for it. Until then it took the next larger of the above and none was over 88, so Home's badges of 150 units and more were 134
    // points drawn out over some 235, though FM's own picture of a badge is 512 (his log). Most: a picture notes its sizes as bits.
    private const int Most = 31;
    private static readonly List<float> Others = new();
    public static int Count => All.Length + More.Length + Others.Count;
    public static float At(int kind) => kind < All.Length ? All[kind] : kind < All.Length + More.Length ? More[kind - All.Length] : Others[kind - All.Length - More.Length];
    public static int Kind(float size)
    {
        if (size <= Tiny) return 2;
        int n = Count;
        for (int i = 0; i < n; i++) if (Math.Abs(At(i) - size) < 0.05f) return i;
        if (n < Most) { Others.Add(size); return n; }
        return Near(size, _ => true);
    }

    // Of those there are, the one to show at this size: the next larger, else the largest. -1: there is none
    public static int Near(float size, Func<int, bool> there)
    {
        int best = -1;
        for (int i = 0; i < Count; i++)
        {
            if (!there(i)) continue;
            if (best < 0) { best = i; continue; }
            float a = At(i), b = At(best);
            if (a >= size ? b < size || a < b : a > b) best = i;
        }
        return best;
    }

    // A picture is sharp only where one of its points falls on one of the screen's, so it is shown a whole number of the
    // screen's points wide (24 units at 21:9 are 36.6 points: rows would show it 36 or 37 wide by where they stand, a copy
    // of 37 squeezed in some of them). Px: how many points; Width: that in units, for the element; Pad: the space after it,
    // so that the two take the room set aside whatever the rounding. scale: points a unit (0: not known yet).
    public static int Px(float size, float scale) => scale > 0f ? Math.Max(1, (int)Math.Round(size * scale)) : 0;
    public static float Width(float size, float scale) => scale > 0f ? Px(size, scale) / scale : size;
    public static float Pad(float size, float scale) => Room(size) - Width(size, scale);

    public static float Gap(float size) => size >= Row ? 8f : size >= Small ? 6f : 4f;
    // the picture and the space after it; and with the hover icon, what a row sets aside before the name
    public static float Room(float size) => size > 0f ? size + Gap(size) : 0f;
    public static float RowRoom(float size) => Room(size) + Icon;

    // The copy's size: the picture's own where it is no larger than max a side, else scaled down to that, its shape kept.
    public static (int W, int H) Fit(float w, float h, int max)
    {
        float k = Math.Min(1f, max / Math.Max(w, h));
        return (Math.Max(1, (int)Math.Round(w * k)), Math.Max(1, (int)Math.Round(h * k)));
    }

    // To the copy's size by exact halvings, after one step to a whole number of them: a card's own shrinking looks at four points of the
    // picture for each of the copy's, so in one large step most of it would be skipped and the face come out rough, while a last step of
    // little (256 to 235) blurs all of it. Halvings last keep nine tenths of the sharpness a slow filter gives, for a badge of 512 at 235.
    public static List<(int W, int H)> Steps(float w, float h, int tw, int th)
    {
        var steps = new List<(int, int)>();
        int k = 0;
        while (tw * (2 << k) <= w + 0.5f && th * (2 << k) <= h + 0.5f) k++;
        // (a side rounded down may be left with more than a halving)
        if (w > tw * (2 << k) || h > th * (2 << k)) steps.Add((Math.Max(tw << k, (int)Math.Ceiling(w / 2f)), Math.Max(th << k, (int)Math.Ceiling(h / 2f))));
        for (; k >= 0; k--) if (steps.Count == 0 || steps[^1] != (tw << k, th << k)) steps.Add((tw << k, th << k));
        return steps;
    }
}
