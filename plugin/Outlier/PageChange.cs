using System;

namespace Outlier;

// After 0.41.0 (Nathan 27 Dec 2026, on 0.41: "Still slower to FM's screens and isn't a clean animation between screens. Remnants of the prior screen flash when
// transitioning." and "There's no clean animation between screens."): the one way from a page to the next. Free of Unity and FM types, so Outlier.Tests checks it.
//
// Up to 0.41 there were three, by where the next page came from: its picture came in over the page that was left, the next page came in as the old one went, or the old
// one went over a page that stood under it. All three showed both pages mixed for 0.1 s and more, and FM's long frame often fell into it and let that mixture stand. The
// bar along the top, name and tabs, went on its own, up to 0.4 s after the page.
//
// Now the two are never seen together. The page that is left goes in one frame, name and tabs with it, and the next one, whole, comes up out of the ground from Low to all
// of it. Where the next one can't be there yet, the one that is left sinks to Low meanwhile, and stands still then: so the change is where both are equally light.
internal static class PageChange
{
    public const float Low = 0.45f;         // how much of a page is seen against its ground as it comes, and of the one that is left as it goes
    public const float Rise = 0.14f;        // from there to all of it
    public const float Dip = 0.07f;         // and down to there: over before FM's long frames begin (0.1 s after the press or later in his log)
    public const float Frame = 0.034f;      // a longer frame counts as this much: FM's work must not be the whole of a movement

    public static float Step(float dt) => float.IsNaN(dt) || dt <= 0f ? 0f : Math.Min(dt, Frame);

    // How much of it is seen after so long; pace: how fast (0: at once)
    public static float Coming(float t, float pace) => pace <= 0f ? 1f : Low + (1f - Low) * PageReveal.Ease(t / (Rise * pace));
    // Without movement the one that is left stays as it is until the other is there
    public static float Going(float from, float t, float pace) => pace <= 0f || from <= Low ? from : Low + (from - Low) * (1f - PageReveal.Ease(t / (Dip * pace)));
}
