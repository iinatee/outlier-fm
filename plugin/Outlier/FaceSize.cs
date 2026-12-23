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
    public static float At(int kind) => kind < All.Length ? All[kind] : More[kind - All.Length];
    // 0.14 (Nathan 23 Dec 12:46, on 0.13: "Match badges need some sharpening"): what is shown clearly larger than Row and has no size of its
    // own takes the next larger. It had Row's, 37 points drawn out over up to 85.
    public static int Kind(float size) => Array.IndexOf(More, size) is >= 0 and var i ? All.Length + i : size > Row + 1f ? All.Length + Above(size) : size >= (Row + Small) / 2f ? 0 : size >= (Small + Tiny) / 2f ? 1 : 2;

    private static int Above(float size)
    {
        int best = -1;
        for (int i = 0; i < More.Length; i++) if (More[i] >= size && (best < 0 || More[i] < More[best])) best = i;
        return best >= 0 ? best : Array.IndexOf(More, 88f);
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

    // Halved until at most twice the copy's size, then to it: a card's own shrinking looks at four points of the picture for
    // each of the copy's, so in one large step most of it would be skipped and the face come out rough.
    public static List<(int W, int H)> Steps(float w, float h, int tw, int th)
    {
        var steps = new List<(int, int)>();
        while (w > tw * 2f || h > th * 2f)
        {
            w = Math.Max(tw, w / 2f); h = Math.Max(th, h / 2f);
            steps.Add(((int)Math.Ceiling(w), (int)Math.Ceiling(h)));
        }
        if (steps.Count == 0 || steps[^1] != (tw, th)) steps.Add((tw, th));
        return steps;
    }
}
