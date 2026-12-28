using System;

namespace Outlier;

// How large a name on the Tactics pitch is drawn so that all of it shows (PitchNames; the sizes are pitch.py's). No game types:
// tested in Outlier.Tests.
internal static class PitchFit
{
    // the name's place in the box: 88 less the hover icon's 18 and the 2.5 kept free after the name, less a unit for the place
    // in the other template, which is that much narrower, and for whole pixels
    public const float Room = 66.5f;
    public const float Least = 6f;      // reached by a name of about 27 letters; none of FM's short names is that long

    // A marker's size before and after (PitchStill), in units, and the screen's dots in one: no more than Unity rounding it to
    // whole dots another way. A marker that had no size yet has got its first one.
    public static bool OnlyRounding(float wide, float high, float wideNow, float highNow, float dots)
        => wide > 0f && high > 0f && wideNow > 0f && highNow > 0f && dots > 0f
        && Math.Abs(wideNow - wide) * dots < 1.6f && Math.Abs(highNow - high) * dots < 1.6f;

    // full: the size the name has when there is room; at, need: how wide it is (need) at some size (at).
    // Steps of a quarter, always down, so what comes out fits.
    public static float Size(float full, float at, float need, float room = Room)
    {
        if (!(full > 0f) || !(at > 0f) || !(need > 0f)) return full;
        float whole = need * full / at;                 // its width at the full size
        if (whole <= room) return full;
        return Math.Min(full, Math.Max(Least, (float)Math.Floor(full * room / whole * 4f) / 4f));
    }
}
