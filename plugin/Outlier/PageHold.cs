using System;

namespace Outlier;

// Who gets the scroll wheel on a page with lists in its tiles, without the game (Nathan 23 Dec 2026 03:22 on the player's profile:
// "scrolling is funny between tiles below"). A page that is being scrolled keeps the wheel when a list comes under the pointer: the
// list takes it once the wheel has rested, or the pointer has been moved onto it. PageWheel.cs does the rest.
internal sealed class PageHold
{
    public const float Turning = 0.35f;     // turns this close together are one scroll, wherever the pointer drifts
    public const float Resting = 1.5f;      // and after this long a list under a resting pointer may have the wheel
    public const float Still = 8f;          // a pointer that moved no further than this rests
    public const float Least = 4f;          // a list that hides less than this has nothing to scroll

    private float _x, _y, _at = float.NegativeInfinity;

    // A turn of the wheel at x, y. list, page: whether each can move that way. True: the page's.
    public bool Page(bool list, bool page, float x, float y, float now)
    {
        float since = now - _at;
        bool going = since < Turning || since < Resting && Math.Abs(x - _x) <= Still && Math.Abs(y - _y) <= Still;
        if (list && !(page && going)) { _at = float.NegativeInfinity; return false; }
        _x = x; _y = y; _at = now;
        return true;
    }

    // Can something scrolled to at, between low and high, go on that way (above 0: down)?
    public static bool Moves(float at, float low, float high, float way) =>
        high - low >= Least && (way > 0 ? high - at > 0.5f : way < 0 && at - low > 0.5f);
}
