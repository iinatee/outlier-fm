using System;

namespace Outlier;

// After 0.43.0: how a page comes to its place (PageMove). Free of Unity and FM types, so Outlier.Tests checks it.
//
// Nathan 27 Dec 2026, on 0.43, of going from page to page: "I think it's as good as we'll get. Could feel more fluid." A page is there in one frame, whole and as bright as it
// is, and nothing moved. It still is, but stands a little higher in that frame, and comes down to its place from under the bar: fast at first, then ever slower.
//  * From above, because many pages begin with a wide field in a club's or a league's colours, right under the bar: from below, a dark band stood over that for a moment.
//    At the foot of a page there is nothing but its ground.
//  * Short, so that it is over before FM's one long frame, which begins 0.1 s or more after the press (his log of 0.43): by then it has 0.3 of its 12 units left.
//  * Nothing waits for it. It is the same page, on the screen in the same frame as without it.
internal sealed class PageMoveRule
{
    public const float Far = 12f;           // units: 18 dots on a screen of 3440 x 1440
    public const float Takes = 0.14f;
    public const float Frame = PageReveal.Frame, Most = 0.3f;     // a longer frame counts as this much; and all of it by the clock

    public bool On { get; private set; }
    public float Off { get; private set; }      // how much higher than its place it stands
    private float _t, _up;
    private bool _looked;

    public void Begin(float pace) { On = pace > 0f; Off = On ? Far : 0f; _t = _up = 0f; _looked = false; }
    public void End() { On = false; Off = 0f; }

    // One frame. The first is the one it comes in: there it is seen where it begins
    public void Look(float dt, float pace)
    {
        if (!On) return;
        if (!_looked) { _looked = true; return; }
        if (float.IsNaN(dt) || dt < 0f) dt = 0f;
        _t += Math.Min(dt, Frame); _up += dt;
        float t = pace <= 0f ? 1f : _t / (Takes * pace);
        if (t >= 1f || _up >= Most) End(); else Off = Far * (1f - PageReveal.Ease(t));
    }

    // In whole dots of the screen (k to a unit), so that letters stay as sharp on their way as they are in their place
    public static float Whole(float off, float k) => k > 0f ? (float)Math.Round(off * k) / k : off;
}
