using System.Collections.Generic;
using System.Linq;
using Xunit;
using static Outlier.RoleShape;

namespace Outlier.Tests;

// A role's run in the user's own formation: who starts where, and what each does from there
public class RoleShapeTests
{
    private const int L = Spots.LeftOf, R = Spots.RightOf;
    private static readonly int[] Three = { 1, 16 | L, 16, 16 | R, 64, 32, 128 | L, 128 | R, 8192 | L, 8192 | R, 16384 },
        Four = { 1, 8, 16 | L, 16 | R, 4, 128 | L, 128 | R, 4096, 8192, 2048, 16384 }, TwoUp = { 1, 8, 16 | L, 16 | R, 4, 512, 1024 | L, 1024 | R, 256, 65536, 32768 };

    // a centre-back recorded on the right of a back four, who goes 0.3 up; the others all go 0.1 up; the ball goes from the keeper to him
    private static readonly (float X, float Y)[] My = Go(0.62f, 0.85f, -0.3f), Ball = { (0.5f, 0.92f), (0.55f, 0.8f), (0.62f, 0.55f) };
    private static (float X, float Y)[] Go(float x, float y, float up) => new[] { (x, y), (x, y + up / 2), (x, y + up) };
    private static readonly List<(float X, float Y)[]> Men = new[] { (0.12f, 0.8f), (0.38f, 0.85f), (0.88f, 0.8f), (0.35f, 0.65f), (0.75f, 0.65f), (0.2f, 0.5f), (0.5f, 0.5f), (0.8f, 0.5f), (0.5f, 0.4f) }
        .Select(p => Go(p.Item1, p.Item2, -0.1f)).Append(Go(0.5f, 0.93f, 0)).ToList();
    private static Scene Of(int[] eleven, int me) => Fit(My, Ball, Men, true, eleven, me);
    private static void Near(float want, float got, float by = 0.01f) => Assert.InRange(got, want - by, want + by);

    [Fact]
    public void ThreeCentreBacksStandLeftMiddleAndRight()
    {
        float l = Of(Three, 16 | L).My[0].X, m = Of(Three, 16).My[0].X, r = Of(Three, 16 | R).My[0].X;        // Mawissa's is the first (0.19.0)
        Assert.InRange(l, 0.2f, 0.35f); Near(0.5f, m, 0.036f); Assert.InRange(r, 0.65f, 0.8f); Near(1, l + r, 0.001f);
        Assert.InRange(Of(Four, 16 | L).My[0].X, l + 0.05f, 0.45f);                                          // one of two stands further in
    }

    [Fact]
    public void HisRunIsFms()
    {
        var s = Of(Three, 16 | L);
        Near(0.85f, s.My[0].Y); Near(0.55f, s.My[^1].Y);
        Assert.Equal(10, s.Men.Count); Near(0.93f, s.Men[^1][0].Y);                                          // the goalkeeper is where he was
        Assert.All(s.Men.Take(9), m => Near(-0.1f, m[^1].Y - m[0].Y, 0.03f));
    }

    [Fact]
    public void TheOthersStandInTheFormation()
    {
        var s = Of(Three, 16 | L);
        float back = s.My[0].Y;
        var line = s.Men.Take(9).Where(m => System.Math.Abs(m[0].Y - back) < 0.02f).Select(m => m[0].X).OrderBy(x => x).ToList();
        Assert.Equal(2, line.Count); Near(0.5f, line[0]); Assert.InRange(line[1], 0.65f, 0.8f);              // the other two of the three
        Assert.Equal(1, s.Men.Take(9).Count(m => m[0].Y == s.Men.Take(9).Min(q => q[0].Y)));                   // one striker
        var two = Of(TwoUp, 16 | L); Assert.Equal(2, two.Men.Take(9).Count(m => m[0].Y < two.Men.Take(9).Min(q => q[0].Y) + 0.001f));
    }

    [Fact]
    public void TheBallStaysWithWhoeverHasIt()
    {
        foreach (int me in new[] { 16 | L, 16, 16 | R })
        {
            var s = Of(Three, me);
            Near(s.My[^1].X, s.Ball[^1].X, 0.02f); Near(s.My[^1].Y, s.Ball[^1].Y, 0.02f);
            Near(0.5f, s.Ball[0].X, 0.03f);                                                                   // the keeper has it at first
        }
    }

    [Fact]
    public void NobodyLeavesThePitchWhereverHePlays()
    {
        foreach (var eleven in new[] { Three, Four, TwoUp })
            foreach (int me in eleven.Skip(1))
            {
                var s = Of(eleven, me);
                Assert.All(s.Men.Append(s.My).SelectMany(m => m), p => { Assert.InRange(p.X, 0.04f, 0.96f); Assert.InRange(p.Y, 0.03f, 0.97f); });
            }
    }

    [Fact]
    public void AGoalkeepersOwnRoleAndAManTooFew()
    {
        var s = Fit(Go(0.5f, 0.9f, -0.05f), Ball, Men.Take(9).ToList(), false, Three, 1);                       // FM's Line-Holding Keeper has nine round him
        Assert.Equal(10, s.Men.Count); Near(0.9f, s.My[0].Y); Assert.All(s.Men, m => Assert.True(m[0].Y < 0.9f));
    }

    [Fact]
    public void WithoutAWholeElevenNothingIsMadeUp()
    {
        Assert.Null(Of(Three, 1024));                                                                          // he isn't in it
        Near(Of(Three, 16 | L).My[0].X, Of(Three, 16 | L | 1 << 25).My[0].X);                                  // more said of the same place
        Assert.Null(Of(Three.Take(10).ToArray(), 16)); Assert.Null(Of(Three.Select(m => m == 64 ? 32 : m).ToArray(), 16)); Assert.Null(Fit(My, Ball, Men, true, null, 16));
        Assert.Null(Fit(My, null, Men.Take(5).ToList(), true, Three, 16)); Assert.Null(Fit(My, null, Men, true, Three, 16).Ball);
    }

    // forty steps in time: he goes up the left, one of the others straight through where he runs and into a third
    private static (float X, float Y)[] Slow(float x, float y, float tx, float ty) => Enumerable.Range(0, 41).Select(i => (x + (tx - x) * i / 40, y + (ty - y) * i / 40)).ToArray();
    private static float Far((float X, float Y) a, (float X, float Y) b) => System.MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y) * 1.54f * 1.54f);
    private static readonly (float X, float Y)[] Runs = Slow(0.3f, 0.8f, 0.3f, 0.45f);
    private static readonly List<(float X, float Y)[]> Crowd = new[] { Slow(0.12f, 0.75f, 0.3f, 0.5f), Slow(0.5f, 0.8f, 0.3f, 0.6f), Slow(0.7f, 0.8f, 0.5f, 0.6f), Slow(0.35f, 0.65f, 0.35f, 0.65f), Slow(0.65f, 0.65f, 0.35f, 0.6f),
        Slow(0.88f, 0.6f, 0.8f, 0.4f), Slow(0.35f, 0.4f, 0.35f, 0.4f), Slow(0.65f, 0.4f, 0.4f, 0.4f), Slow(0.5f, 0.3f, 0.5f, 0.2f), Slow(0.5f, 0.93f, 0.5f, 0.93f) }.ToList();

    [Fact]
    public void NobodyRunsUnderHimOrIntoAnother()
    {
        foreach (var eleven in new[] { Three, Four, TwoUp })
            foreach (int me in eleven.Skip(1))
            {
                var s = Fit(Runs, null, Crowd, true, eleven, me);
                for (int t = 0; t <= 40; t++)
                    for (int i = 0; i < 9; i++)
                    {
                        Assert.True(Far(s.Men[i][t], s.My[t]) > 0.085f, $"{me} {i} {t}: {Far(s.Men[i][t], s.My[t])}");
                        for (int j = 0; j < i; j++) Assert.True(Far(s.Men[i][t], s.Men[j][t]) > 0.05f, $"{me} {i} {j} {t}: {Far(s.Men[i][t], s.Men[j][t])}");
                        if (t > 0) Assert.True(Far(s.Men[i][t], s.Men[i][t - 1]) < 0.03f);                   // and nobody jumps to make room
                    }
            }
    }

    [Fact]
    public void TheBallIsPlayedFromManToManAndNeverDarts()
    {
        // the keeper has it, plays it to him, he takes it up and plays it to the striker
        var ball = Enumerable.Range(0, 41).Select(i => i <= 6 ? (0.5f, 0.92f) : i <= 12 ? (0.5f - 0.2f * (i - 6) / 6, 0.92f + (Runs[12].Y - 0.92f) * (i - 6) / 6)
            : i <= 28 ? Runs[i] : i <= 34 ? (0.3f + 0.2f * (i - 28) / 6, Runs[28].Y + (Crowd[8][34].Y - Runs[28].Y) * (i - 28) / 6) : Crowd[8][i]).ToArray();
        float quick = Enumerable.Range(1, 40).Max(t => Far(ball[t], ball[t - 1]));
        foreach (int me in new[] { 16 | L, 16, 16 | R })
        {
            var s = Fit(Runs, ball, Crowd, true, Three, me);
            Assert.True(Enumerable.Range(1, 40).Max(t => Far(s.Ball[t], s.Ball[t - 1])) < quick * 1.7f);
            Assert.InRange(Far(s.Ball[3], s.Men[9][3]), 0, 0.045f);
            for (int t = 16; t <= 24; t++) Assert.InRange(Far(s.Ball[t], s.My[t]), 0, 0.06f);
            Assert.True(s.Men.Min(m => Far(m[40], s.Ball[40])) < 0.045f);                                    // at somebody's feet at the end
        }
    }

    [Fact]
    public void WithoutTheBallItIsWhereFmHasIt()
    {
        var s = Fit(My, Ball, Men, true, Three, 16 | R, false);                                               // recorded on his side already
        for (int t = 0; t < 3; t++) { Near(s.My[0].X - My[0].X, s.Ball[t].X - Ball[t].X); Near(Ball[t].Y, s.Ball[t].Y); }     // as far across as he is, no further
    }

    [Fact]
    public void TheWarmUpGoesAllTheWay() => Assert.True(Exercise());

    [Fact]
    public void EachHasTheMovementOfTheNearest()
    {
        Assert.Equal(new[] { 1, 0, 2 }, Pair(new[] { (0.1f, 0.5f), (0.5f, 0.5f), (0.9f, 0.5f) }, new[] { (0.55f, 0.5f), (0.2f, 0.5f), (0.8f, 0.4f) }));
    }
}
