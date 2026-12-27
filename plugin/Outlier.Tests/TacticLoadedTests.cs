using System.Collections.Generic;
using Outlier;
using Xunit;

// Create New Tactic: when the page is left for a tactic that was loaded
public class TacticLoadedTests
{
    // What FM says from each time on: seconds, how many tactics, whether one is being made, the step
    private static List<float> Left(params (float At, int Count, bool Making, int Step)[] said)
    {
        var rule = new TacticLoadedRule(); var left = new List<float>(); int k = 0;
        for (int f = 0; f < 200; f++)
        {
            float now = 50f + f * 0.1f;
            while (k + 1 < said.Length && 50f + said[k + 1].At <= now + 0.001f) k++;
            if (rule.Loaded(said[k].Count, said[k].Making, said[k].Step, now)) left.Add(f * 0.1f);
        }
        return left;
    }

    [Theory]
    [InlineData(0)] [InlineData(1)] [InlineData(2)]
    public void ALoadedTacticIsGoneToOnce(int had)
    {
        var at = Assert.Single(Left((0, -1, false, -1), (0.2f, had, true, 0), (5, had + 1, true, 0)));
        Assert.InRange(at, 5.25f, 5.55f);
    }

    [Fact]
    public void NothingHappensWithoutALoad()
    {
        Assert.Empty(Left((0, 1, true, 0)));                                                     // the page stays open
        Assert.Empty(Left((0, -1, false, -1), (0.1f, 0, true, 0), (0.5f, 1, true, 0)));          // FM's first word was not yet the right one
        Assert.Empty(Left((0, -1, true, 0), (3, 1, true, 0)));                                   // FM says how many only later
        Assert.Empty(Left((0, 2, true, 0), (4, 1, true, 0)));                                    // one deleted
    }

    [Fact]
    public void CreateTacticIsLeftToFm()
    {
        Assert.Empty(Left((0, 1, true, 0), (3, 1, true, 1), (4, 1, true, 2), (6, 1, false, 0), (7, 2, false, 0)));
        Assert.Empty(Left((0, 1, true, 0), (3, 1, true, 2), (6, 2, true, 2), (6.1f, 2, false, 0)));      // its words the other way round
        Assert.Empty(Left((0, 1, true, 0), (3, 1, true, 2), (6, 2, true, 0), (6.1f, 2, false, 0)));
    }

    [Fact]
    public void TwoLoadsAreTwo() => Assert.Equal(2, Left((0, 0, true, 0), (4, 1, true, 0), (4.5f, 1, false, 0), (8, 1, true, 0), (12, 2, true, 0)).Count);
}
