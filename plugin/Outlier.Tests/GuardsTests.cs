using Outlier;
using Xunit;

// 0.8.0: the settle gate's and the failing-part stop's decisions (Guards.cs).
public class GuardsTests
{
    private const float Cap = 0.25f;
    private static readonly float[] Box = { 10, 20, 400, 300 };

    [Fact]
    public void ANewPanelWaitsOneFrameThenFadesWhenStill()
    {
        int still = 0;
        Assert.False(Guards.SettleStep(null, float.NaN, Box, 5f, ref still, 0f, Cap, out _));        // first look
        Assert.True(Guards.SettleStep(Box, 5f, Box, 5f, ref still, 0.017f, Cap, out var why));    // the same a frame later
        Assert.Equal("still", why);
    }

    [Fact]
    public void AMovingOrGrowingPanelIsHeld()
    {
        int still = 0;
        var moved = new float[] { 10, 48, 400, 300 };
        Assert.False(Guards.SettleStep(Box, 5f, moved, 5f, ref still, 0.03f, Cap, out _));
        var grown = new float[] { 10, 48, 400, 340 };
        Assert.False(Guards.SettleStep(moved, 5f, grown, 5f, ref still, 0.05f, Cap, out _));
        Assert.False(Guards.SettleStep(grown, 5f, grown, 45f, ref still, 0.07f, Cap, out _));      // its children grew
        Assert.True(Guards.SettleStep(grown, 45f, grown, 45f, ref still, 0.09f, Cap, out var why));
        Assert.Equal("still", why);
    }

    [Fact]
    public void HalfAUnitIsNotAMove()
    {
        int still = 0;
        var nudged = new float[] { 10.3f, 20.2f, 400.4f, 299.7f };
        Assert.True(Guards.SettleStep(Box, 5f, nudged, 5.3f, ref still, 0.02f, Cap, out _));
    }

    [Fact]
    public void ThePanelShowsAtTheCapEvenIfNeverStill()
    {
        int still = 0;
        var nan = new[] { float.NaN, float.NaN, float.NaN, float.NaN };
        Assert.False(Guards.SettleStep(null, float.NaN, nan, float.NaN, ref still, 0.1f, Cap, out _));
        Assert.True(Guards.SettleStep(nan, float.NaN, nan, float.NaN, ref still, 0.25f, Cap, out var why));
        Assert.Equal("cap: not laid out", why);
        still = 0;
        Assert.True(Guards.SettleStep(Box, 5f, new float[] { 10, 20, 410, 300 }, 5f, ref still, 0.3f, Cap, out why));
        Assert.Equal("cap: still moving", why);
    }

    [Fact]
    public void AZeroSizedBoxIsNotLaidOut()
    {
        int still = 0;
        var zero = new float[] { 0, 0, 0, 0 };
        Assert.False(Guards.SettleStep(zero, 0f, zero, 0f, ref still, 0.1f, Cap, out _));
    }

    [Fact]
    public void APartStopsOnlyAfterTheLimitWithinTheWindow()
    {
        var f = new Guards.FailCount(20, 30f);
        for (int i = 0; i < 19; i++) Assert.False(f.Add(i * 0.5f));
        Assert.True(f.Add(9.5f));
    }

    [Fact]
    public void IsolatedFailuresNeverStopAPart()
    {
        var f = new Guards.FailCount(20, 30f);
        for (int i = 0; i < 200; i++) Assert.False(f.Add(i * 2f));   // one every 2 s: 15 in any 30 s
    }

    // 0.8.1 (WTS idea 5): how solid a percentile is.
    [Theory]
    [InlineData(0, "too few peers")]
    [InlineData(4, "too few peers")]
    [InlineData(5, "small sample")]
    [InlineData(17, "small sample")]
    [InlineData(19, "small sample")]
    [InlineData(20, "")]
    [InlineData(450, "")]
    public void PeerGroupsUnderTwentyAreFlagged(int peers, string tag) => Assert.Equal(tag, Guards.SampleTag(peers));

    [Fact]
    public void ThePeerPhraseNamesCountLeagueMinutesAndTag()
    {
        Assert.Equal("17 goalkeeper peers in Eredivisie (300+ min) \u00b7 small sample", Guards.PeerPhrase(17, "goalkeeper", "Eredivisie", 300));
        Assert.Equal("50 centre-back peers in Eredivisie (300+ min)", Guards.PeerPhrase(50, "centre-back", "Eredivisie", 300));
        Assert.Equal("30 winger peers in the league (300+ min)", Guards.PeerPhrase(30, "winger", "", 300));
    }
}
