using System;

namespace Outlier;

// How finely a match is drawn (after 0.40: "The game should easily run 100+ fps on my hardware, irrespective of the scene"). Measured in 0.40 at
// 3440 x 1440: High 101 to 110 frames a second, Balanced 159 to 165. With Render Scale at 2, 8 samples a dot cost about 7 ms a frame and the top shadows
// about 7 more. Two things follow, no Unity or FM types here:
//   - a picture drawn larger than the screen is smoothed by that already, so it needs fewer samples for edges as smooth as High's, and its soft
//     shadows can be worked out at half the size, which at scale 2 is the size High has;
//   - Lighter, chosen by the player: half of FM's samples, and those shadows at half the size at any scale from 1.
internal static class MatchGraphicsRule
{
    // Samples a dot. fm: what FM's setting asks for (1 none, 2, 4, 8). An edge has as many steps between two dots of the screen as samples times scale:
    // never fewer than wanted. Never more than FM's
    internal static int Samples(int fm, float scale, bool lighter)
    {
        if (fm is not (2 or 4 or 8) || float.IsNaN(scale)) return fm;
        int want = lighter ? Math.Max(2, fm / 2) : fm, n = want;
        while (n > 1 && n / 2 * Math.Max(1, scale) >= want) n /= 2;
        return n;
    }

    // Soft shadows at half the width and height, put back at full size along the edges. That needs the picture of FM's surfaces which Radiant GI has
    // made anyway: without it, making that picture could cost more than is saved
    internal static bool HalfShadows(float scale, bool gi, bool lighter) => gi && (scale >= 1.99f || lighter && scale >= 1);
}
