using Xunit;

namespace Outlier.Tests;

// What FM calls when it answers an ask can never be given back (Spares), so it is used again. 0.57.0, 1 Jan 2027: 716,000 asks left
// 716,000 of them behind in 18 minutes, and FM goes through all of it at every Continue.
public class SparesTests
{
    private sealed class One { }
    private readonly Spares<One> _s = new();
    private One Take(double now) => _s.Take(now, () => new One());

    [Fact]
    public void AnAskTakesOneThatHasRestedInPlaceOfANewOne()
    {
        var a = Take(0); _s.Back(a, 1);
        Assert.Same(a, Take(1 + Spares<One>.Rest)); Assert.Equal((2, 1), (_s.Asked, _s.Made));
    }

    [Fact]
    public void OneThatWasJustAnsweredIsLeftAlone()
    {
        var a = Take(0); _s.Back(a, 1);
        Assert.NotSame(a, Take(1 + Spares<One>.Rest - 0.1)); Assert.Equal(2, _s.Made);
    }

    [Fact]
    public void OneStillWithFmIsNeverHandedOutAgain()
    {
        var a = Take(0); var b = Take(0); _s.Back(b, 0);
        Assert.Same(b, Take(100)); Assert.NotSame(a, Take(100));
    }

    [Fact]
    public void ASessionNeedsAsManyAsAreAskedForInTheTimeOneRests()
    {
        // 700 a second for 18 minutes, answered at once
        for (double t = 0; t < 1080; t += 1 / 700.0) _s.Back(Take(t), t);
        Assert.InRange(_s.Made, 3000, 3600); Assert.InRange(_s.Asked, 750_000, 760_000);
    }

    [Fact]
    public void CalledWhileItRestsNoneIsUsedAgainInThisSession()
    {
        var a = Take(0); _s.Back(a, 0); var b = Take(0);
        Assert.True(_s.Stray()); Assert.False(_s.Stray());      // said once
        _s.Back(b, 0);
        Assert.NotSame(a, Take(100)); Assert.NotSame(b, Take(200)); Assert.Equal(4, _s.Made);
    }
}
