using System;
using System.Collections.Generic;

namespace Outlier;

// Where a player's marker stands on a tactics pitch for the role he has (PitchPlaces.cs), without FM or Unity.
//
// The owner 25 Dec 2026: "the way each role positions itself just doesn't really make sense. Wouldn't a wide CB drift out, not step
// forward...?" FM moves a marker up or down only, by a number of steps for each role. Its own descriptions and labels say which roles go
// out or come inside as well; none says how far. He chose the "Dramatic" drawing (screens/tactics-pitch-positions/v2): FM's steps
// twice as long, and the way out or in as long for every role, about half a marker.
internal static class PlaceRule
{
    internal const float Up = 2f, Side = 8f;       // FM's step (a fifteenth of a row) times this; steps to the side
    internal const float Tight = 0.95f;            // FM's height of a marker has some air in it: 123 dots where 115 are drawn

    private const int Out = 1, In = -1;

    // FM.UI.InPossessionRole, one bit each
    private static readonly Dictionary<ulong, int> With = new()
    {
        [1UL << 51] = Out, [1UL << 54] = Out,                       // wide, overlapping centre-back
        [1UL << 52] = In, [1UL << 44] = In, [1UL << 55] = In,       // inside full-back, inside and playmaking wing-back
        [1UL << 48] = Out, [1UL << 56] = Out, [1UL << 31] = Out,    // wide central midfielder, channel midfielder, channel forward
        [1UL << 49] = In, [1UL << 43] = In, [1UL << 27] = In,       // inside and playmaking winger, inside forward
    };

    // FM.UI.OutOfPossessionRole
    private static readonly Dictionary<ulong, int> Without = new()
    {
        [1UL << 6] = Out, [1UL << 7] = Out, [1UL << 8] = Out,       // wide centre-back, and the stopping and the covering one
        [1UL << 19] = Out, [1UL << 29] = Out,                       // wide covering defensive and central midfielder
        [1UL << 33] = Out, [1UL << 45] = Out,                       // splitting outlets
        [1UL << 40] = In,                                           // inside outlet winger
    };

    // Steps out towards the touchline (less than none: inside) and up the pitch. fm: FM's own steps for this role
    internal static (float Side, float Up) Of(bool with, ulong role, int fm)
    {
        int side = (with ? With : Without).TryGetValue(role, out int s) ? s : 0;
        // the one step up FM has all wide centre-backs take is their way out here. The overlapping one does go forward
        if (with ? role == 1UL << 51 : role is 1UL << 6 or 1UL << 7 or 1UL << 8) fm--;
        return (side * Side, fm * Up);
    }

    // Combined: the middle of the two, not rounded as FM has it
    internal static (float Side, float Up) Both((float Side, float Up) with, (float Side, float Up) without)
        => ((with.Side + without.Side) / 2f, (with.Up + without.Up) / 2f);

    // -1 left, 1 right, 0 in the middle, where there is no way out
    internal static int Half(float x, float middle, float slot) => Math.Abs(x - middle) < slot * 0.1f ? 0 : x < middle ? -1 : 1;

    // One marker: the middle of its place, how large it is, and how far it wants to go (dots, right and down are more)
    internal struct Mark { public float X, Y, W, H, Dx, Dy; }

    // A marker stays on the pitch: a move over its edge ends there, or at spare (FM's own step) where the place itself is that near
    internal static float Within(float at, float half, float move, float from, float to, float spare)
    {
        if (move < 0f) return Math.Min(0f, Math.Max(move, Math.Min(-spare, from - (at - half))));
        return Math.Max(0f, Math.Min(move, Math.Max(spare, to - (at + half))));
    }

    // Two markers that would lie over each other both stop short, by the same amount as far as each moves towards the other. So a move
    // only ever gets shorter, never turns round, and none is pushed by another. Places that lie over each other to begin with stay so.
    internal static void Settle(Mark[] all, int n)
    {
        const float dot = 0.05f;
        for (int round = 0; round < 60; round++)
        {
            bool still = true;
            for (int i = 0; i < n; i++)
                for (int j = i + 1; j < n; j++)
                {
                    float w = (all[i].W + all[j].W) / 2f, h = (all[i].H + all[j].H) / 2f;
                    float x = all[j].X - all[i].X, y = all[j].Y - all[i].Y;
                    float overX = w - Math.Abs(x + all[j].Dx - all[i].Dx), overY = h - Math.Abs(y + all[j].Dy - all[i].Dy);
                    if (overX <= dot || overY <= dot) continue;
                    if (Math.Abs(y) >= h) still &= !Shorten(ref all[i].Dy, ref all[j].Dy, Math.Sign(y), overY);
                    else if (Math.Abs(x) >= w) still &= !Shorten(ref all[i].Dx, ref all[j].Dx, Math.Sign(x), overX);
                }
            if (still) return;
        }
    }

    // way: where b lies from a. What a goes that way and b comes the other is what there is to take from
    private static bool Shorten(ref float a, ref float b, int way, float over)
    {
        float ga = Math.Max(0f, a * way), gb = Math.Max(0f, -b * way);
        float ta = Math.Min(ga, Math.Max(over / 2f, over - gb)), tb = Math.Min(gb, over - ta);
        if (ta + tb <= 0f) return false;
        a -= way * ta; b += way * tb;
        return true;
    }

    // How high the markers of a pitch are counted: once known it stays, though a role's small arrow or a longer word makes one of them a
    // little higher. Otherwise a new role would move the men around it by a dot, and again when its words are there
    internal static float Steady(float known, float[] seen, int n)
    {
        if (n == 0) return known;
        var by = new float[n]; Array.Copy(seen, by, n); Array.Sort(by); float mid = by[n / 2];
        return known > 0f && Math.Abs(mid - known) <= known * 0.06f ? known : mid;
    }

    // May they glide to where they go now? Where a role was changed (other), and where the pitch is as it was: then somebody came, left or was moved, and the others make room. Not for FM's
    // layout: as it opens the page it lays the pitch out two or three times, and men moved by 2 to 6 dots on a page that had just come (log of 0.55.0)
    internal static bool Glides((float W, float H, float Tall) was, (float W, float H, float Tall) now, bool other)
        => was.W > 0f && (other || Math.Abs(was.W - now.W) < 0.5f && Math.Abs(was.H - now.H) < 0.5f && Math.Abs(was.Tall - now.Tall) < 0.05f);

    // The glide to a new place: a spring that doesn't swing. It starts from rest, slows down before it is there, and where a second role is
    // picked on the way it bends towards the new place at the speed it has. off is how far the marker still is from its place, speed in
    // dots a second. The seconds are those of frames that were drawn: FM takes 0.1 to 0.25 s over the frame in which a role changes, and
    // no frame counts for more than Frame, so a long one doesn't show as a leap (0.34.0 and 0.35.0: a cubic ease at full speed from its
    // first frame, which counted for 1/30 s, so the first step was 30% of the way)
    internal const float Stiff = 15f, Frame = 1f / 50f;
    internal static void Glide(ref float off, ref float speed, float frame)
    {
        float t = Math.Max(0f, Math.Min(Frame, frame)), e = MathF.Exp(-Stiff * t), a = speed + Stiff * off;
        speed = (speed - Stiff * a * t) * e; off = (off + a * t) * e;
    }
    internal static bool There(float off, float speed) => Math.Abs(off) < 0.05f && Math.Abs(speed) < 1f;
}
