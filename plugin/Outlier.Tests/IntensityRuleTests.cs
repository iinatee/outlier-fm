using System.Linq;
using Xunit;

namespace Outlier.Tests;

// What each team instruction does to the tactic's Intensity (owner 29 Dec 2026)
public class IntensityRuleTests
{
    private static readonly string[] Blank = { "", "", "", "", "" }, Often = { "Much Less Often", "Less Often", "Standard", "More Often", "Much More Often" };

    [Fact]
    public void Steps_without_words_go_from_low_to_high() => Assert.Equal(new[] { -2, -1, 0, 1, 2 }, IntensityRule.Loads("Tempo", Blank));

    [Fact]
    public void Every_choice_has_its_arrow_in_whatever_order_FM_lists_them()
    {
        Assert.Equal(new[] { -2, -1, 0, 1, 2 }, IntensityRule.Loads("Trigger Press", Often));
        Assert.Equal(new[] { 2, 1, 0, -1, -2 }, IntensityRule.Loads("Trigger Press", Often.Reverse().ToArray()));
        Assert.Equal(new[] { 1, 0, -1 }, IntensityRule.Loads("Defensive Transition", new[] { "Counter-Press", "Standard", "Regroup" }));
        Assert.Equal(new[] { 1, 0, -1 }, IntensityRule.Loads("Tackling", new[] { "Get Stuck In", "Standard", "Stay on Feet" }));
    }

    [Fact]
    public void A_sides_instructions_are_counted_by_what_is_set()
    {
        int[] press = { -2, -1, 0, 1, 2 }, change = { 1, 0, -1 }, tackling = { 1, 0, -1 };
        Assert.Equal((2, 0), IntensityRule.Count(new[] { (press, 3), (change, 0), (tackling, 1) }));
        Assert.Equal((1, 1), IntensityRule.Count(new[] { (press, 4), (change, 1), (tackling, 2) }));
        Assert.Equal((0, 0), IntensityRule.Count(new[] { (press, 2) }));
    }

    [Fact]
    public void What_can_not_all_be_read_is_not_counted()
    {
        int[] press = { -2, -1, 0, 1, 2 };
        Assert.Null(IntensityRule.Count(System.Array.Empty<(int[], int)>()));
        Assert.Null(IntensityRule.Count(new[] { (press, 3), (System.Array.Empty<int>(), -1) }));      // not filled yet
        Assert.Null(IntensityRule.Count(new[] { (press, 3), (new[] { 0, 0, 0 }, 1) }));               // another language: it would count as nothing
    }

    [Fact]
    public void Two_points_for_much_inside_their_room()
    {
        foreach (int load in new[] { -2, -1, 1, 2 })
        {
            var all = IntensityRule.Points(load).ToList(); Assert.Equal(System.Math.Abs(load), all.Count);
            foreach (var v in all) for (int i = 0; i < v.Length; i += 2) { Assert.InRange(v[i], 0, 10); Assert.InRange(v[i + 1], 0, IntensityRule.High(load)); }
        }
    }

    [Fact]
    public void The_four_are_instructions_of_their_side() => Assert.All(IntensityRule.All, a => Assert.Contains(SetRule.All, s => s.Name == a.Name && s.In == a.Ball));

    // on the colour of its side: teal in possession, brown out of it (tactics.uss)
    [Theory]
    [InlineData(1, 0x77533A)] [InlineData(-1, 0x77533A)] [InlineData(1, 0x22625F)] [InlineData(-1, 0x22625F)]
    public void The_word_of_the_choice_that_is_set_can_be_read(int load, int ground)
    {
        static double Light(uint c) { double L(uint v) { double x = v / 255.0; return x <= 0.03928 ? x / 12.92 : System.Math.Pow((x + 0.055) / 1.055, 2.4); } return 0.2126 * L(c >> 16 & 255) + 0.7152 * L(c >> 8 & 255) + 0.0722 * L(c & 255); }
        double r = (Light(IntensityRule.Ink(load, true)) + 0.05) / (Light((uint)ground) + 0.05); Assert.True(r >= 4.5, $"{r:0.00}");
    }
}
