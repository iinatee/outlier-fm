using System.Linq;
using Outlier;
using Xunit;

public class SwarmTests
{
    [Fact]
    public void ApartDotsStayOnTheLine()
    {
        var offs = Swarm.Offsets(new[] { 10f, 30f, 50f }, 18f, null);
        Assert.All(offs, o => Assert.Equal(0f, o));
    }

    [Fact]
    public void SameFigureStacksUpThenDown()
    {
        var offs = Swarm.Offsets(new[] { 100f, 100f, 100f, 100f, 100f }, 18f, null);
        Assert.Equal(new[] { 0f, -9f, 9f, -18f, 18f }, offs);
    }

    [Fact]
    public void NoFreeSpotTakesTheLeastOverlap()
    {
        // reach 18 holds five dots at one x; a sixth overlaps one of them whichever spot it takes, so it stays on the
        // line (the first of equal spots), never beyond the reach
        var offs = Swarm.Offsets(Enumerable.Repeat(100f, 6).ToArray(), 18f, null);
        Assert.Equal(0f, offs[5]);
        // a dot 3 units from a stack of two (spots 0 and -9 taken) finds the free spot below
        Assert.Equal(new[] { 0f, -9f, 9f }, Swarm.Offsets(new[] { 100f, 100f, 103f }, 9f, null));
    }

    [Fact]
    public void ShortStripStepsByItsReach()
    {
        // a 24-unit strip: reach 7, so dots step 7 apart (overlapping a little) rather than all on the line
        var offs = Swarm.Offsets(new[] { 100f, 100f, 100f }, 7f, null);
        Assert.Equal(new[] { 0f, -7f, 7f }, offs);
    }

    [Fact]
    public void NoRoomKeepsEveryDotOnTheLine()
    {
        var offs = Swarm.Offsets(new[] { 100f, 100f, 101f }, 4f, null);
        Assert.All(offs, o => Assert.Equal(0f, o));
    }

    [Fact]
    public void OursKeepsTheLineAndOthersMoveAside()
    {
        // ours at x 100 (radius 9): a club on the same figure goes up or down at least 13.5 from it
        var offs = Swarm.Offsets(new[] { 100f, 100f }, 18f, 100f);
        Assert.Equal(-18f, offs[0]);
        Assert.Equal(18f, offs[1]);
        // a club well clear of ours stays on the line
        Assert.Equal(0f, Swarm.Offsets(new[] { 130f }, 18f, 100f)[0]);
    }

    [Fact]
    public void NeighboursNudgeOnlyWhenTheyTouch()
    {
        // 9 units apart is clear (dots of 4.5); 5 apart is not
        Assert.Equal(new[] { 0f, 0f }, Swarm.Offsets(new[] { 100f, 109f }, 18f, null));
        Assert.Equal(new[] { 0f, -9f }, Swarm.Offsets(new[] { 100f, 105f }, 18f, null));
    }

    [Fact]
    public void CrowdedShortStripSpreadsUpAndDown()
    {
        // second review: on a short row (32 units: a 28-unit strip, reach 9) the clubs on our figure all went to the
        // same spot above the line; by least overlap in all they take turns above and below, and one goes under ours
        // once both sides are full
        var offs = Swarm.Offsets(Enumerable.Repeat(100f, 6).ToArray(), 9f, 100f);
        Assert.Equal(new[] { -9f, 9f, -9f, 9f, 0f, -9f }, offs);
    }

    [Fact]
    public void EmptyIsEmpty() => Assert.Empty(Swarm.Offsets(new float[0], 18f, null));
}
