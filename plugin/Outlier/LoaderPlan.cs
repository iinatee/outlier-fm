using System;

namespace Outlier;

// 0.10.18 (Nathan 22 Dec 2026: "have an uber efficient little football animation play whilst these screens are loading";
// he chose the passing move): where everything in it is at a moment of its loop. No Unity types, so Outlier.Tests checks it.
// Drawn on 140 x 84: three passes from left to right, the shot, a ring in the goal, then all of it fades and starts again.
// 0.12.1 (Nathan 23 Dec 2026: "looks like a battery because it has one goal ... better reflect a pitch"): a whole pitch in
// a pitch's own proportions (105 x 68 m = 124 x 80 here), a goal at each end; it was 176 x 84 with a goal at the right.
internal static class LoaderPlan
{
    public const float W = 140f, H = 84f, Loop = 3.1f;
    public static readonly float[] X = { 32, 54, 82, 106, 134 }, Y = { 60, 24, 58, 27, 42 };   // four players, then the net
    public const int Passes = 4;
    private const float First = 0.15f, Pass = 0.44f, Rest = 0.12f, Shot = 0.34f, RingFor = 0.6f;
    public const float Goal = First + 3 * (Pass + Rest) + Shot;

    public struct At { public float X, Y, Turn, Show, Ring; public int Leg; public float Along; }

    public static float Length(int leg) => MathF.Sqrt((X[leg + 1] - X[leg]) * (X[leg + 1] - X[leg]) + (Y[leg + 1] - Y[leg]) * (Y[leg + 1] - Y[leg]));
    public static float Angle(int leg) => MathF.Atan2(Y[leg + 1] - Y[leg], X[leg + 1] - X[leg]) * 180f / MathF.PI;

    // Leg: the pass being played, or played last; the ones before it are whole, the ones after it not begun
    public static At Of(float t)
    {
        t = float.IsNaN(t) || float.IsInfinity(t) || t < 0f ? 0f : t % Loop;
        var a = new At { X = X[0], Y = Y[0] };
        float s = t - First;
        for (int i = 0; i < Passes && (i == 0 || s > 0f); i++)
        {
            float d = i < 3 ? Pass : Shot, u = Clamp(s / d);
            u = 1f - (1f - u) * (1f - u);
            a.Leg = i; a.Along = u;
            a.X = X[i] + (X[i + 1] - X[i]) * u; a.Y = Y[i] + (Y[i + 1] - Y[i]) * u;
            a.Turn += u * Length(i) * 7f;
            s -= d + Rest;
        }
        a.Ring = Clamp((t - Goal) / RingFor);
        a.Show = Clamp(t / 0.12f) * (1f - Clamp((t - Loop + 0.4f) / 0.3f));
        return a;
    }

    // One frame further. A long frame (FM loading on the game's thread) counts as a short one: the move goes on from where
    // it stopped, it doesn't jump.
    public static float Step(float clock, float dt) => (clock + (float.IsNaN(dt) || dt <= 0f ? 0f : MathF.Min(dt, 0.034f))) % Loop;

    private static float Clamp(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
}
