using Outlier;
using Xunit;

public class MatchGraphicsRuleTests
{
    [Theory]
    [InlineData(8, 1f, 8), InlineData(4, 1f, 4), InlineData(8, 0.25f, 8), InlineData(8, 1.5f, 8), InlineData(8, 1.75f, 8), InlineData(1, 2f, 1), InlineData(1, 1f, 1)]
    public void Full_leaves_FMs_choice_where_nothing_is_too_much(int fm, float scale, int n) => Assert.Equal(n, MatchGraphicsRule.Samples(fm, scale, false));

    // the picture of 0.40: Render Scale 2 and 8 samples, 38 frames a second
    [Fact]
    public void A_picture_twice_as_large_needs_half_the_samples() => Assert.Equal((4, 2, 1), (MatchGraphicsRule.Samples(8, 2, false), MatchGraphicsRule.Samples(4, 2, false), MatchGraphicsRule.Samples(2, 2, false)));

    [Fact]
    public void Edges_are_never_rougher_than_asked_for_and_never_more_than_FMs()
    {
        foreach (int fm in new[] { 2, 4, 8 })
            for (float s = 0.25f; s <= 2; s += 0.05f)
            {
                int n = MatchGraphicsRule.Samples(fm, s, false), l = MatchGraphicsRule.Samples(fm, s, true);
                Assert.True(n <= fm && l <= n && n is 1 or 2 or 4 or 8);
                Assert.True(n * System.Math.Max(1, s) >= fm);
            }
    }

    [Theory]
    [InlineData(8, 1f, 4), InlineData(4, 1f, 2), InlineData(2, 1f, 2), InlineData(1, 1f, 1), InlineData(8, 2f, 2)]
    public void Lighter_halves_the_samples(int fm, float scale, int n) => Assert.Equal(n, MatchGraphicsRule.Samples(fm, scale, true));

    [Theory]
    [InlineData(1f, true, false, false), InlineData(1.9f, true, false, false), InlineData(2f, true, false, true), InlineData(1f, true, true, true)]
    [InlineData(0.8f, true, true, false), InlineData(1f, false, true, false), InlineData(2f, false, false, false)]
    public void Soft_shadows_are_never_smaller_than_Highs_unless_asked_for(float scale, bool gi, bool lighter, bool half) => Assert.Equal(half, MatchGraphicsRule.HalfShadows(scale, gi, lighter));
}
