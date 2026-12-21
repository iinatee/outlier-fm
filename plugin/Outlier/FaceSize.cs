using System;
using System.Collections.Generic;

namespace Outlier;

// The sizes a player's picture goes through on its way into Outlier's own small copy (Faces). Pure, so it is tested
// without the game.
internal static class FaceSize
{
    public const float Row = 24f;     // FM's on the squad screen
    public const float Small = 20f;   // in rows under 30 high, and where a name has little room
    public const float Tiny = 14f;    // in a tile's graph (FM has a 14 of its own for tight cells)
    public const float Icon = 18f;    // the hover icon after it: 16 and 2 before the name (PlayerIcon.Room)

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
