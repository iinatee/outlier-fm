using System;
using System.Linq;
using Outlier;
using Xunit;

public class TeamHeatTests
{
    // a player who was at one place (across, along: 0 to 1) and round it
    private static float[] Man(float across, float along, float reach = .08f, int a = 65, int l = 100)
    {
        var g = new float[a * l];
        for (int i = 0; i < a; i++) for (int k = 0; k < l; k++)
        {
            float x = (i + .5f) / a - across, y = (k + .5f) / l - along;
            g[i * l + k] = MathF.Max(0f, 1f - MathF.Sqrt(x * x + y * y) / reach);
        }
        return g;
    }

    [Fact]
    public void A_team_is_all_its_players_added_up_with_attack_to_the_right()
    {
        var t = new TeamHeatPlan();
        Assert.True(t.Add(Man(.5f, .06f), 65, 100)); Assert.True(t.Add(Man(.9f, .7f), 65, 100)); Assert.True(t.Add(Man(.85f, .72f), 65, 100));
        Assert.True(t.Add(new float[6500], 65, 100));                         // on the bench throughout
        Assert.False(t.Add(new float[600], 30, 20));
        Assert.Equal(3, t.Players); Assert.False(t.Turned);
        var s = t.Strength();
        Assert.Equal(6500, s.Length); Assert.All(s, v => Assert.InRange(v, 0f, 1f));
        float At(float across, float along) => s[(int)(across * 65) * 100 + (int)(along * 100)];
        Assert.True(At(.88f, .7f) > .9f && At(.5f, .06f) > .3f && At(.1f, .7f) == 0f);
        Assert.Equal("more on the right than on the left", t.Side());
    }

    [Fact]
    public void A_team_FM_gives_the_other_way_round_is_turned()
    {
        var t = new TeamHeatPlan(); t.Add(Man(.5f, .94f), 65, 100); t.Add(Man(.1f, .3f), 65, 100);
        Assert.True(t.Turned);
        var s = t.Strength();
        Assert.True(s[(int)(.5f * 65) * 100 + 6] > .5f && s[(int)(.9f * 65) * 100 + 70] > .5f);
        Assert.Equal("more on the right than on the left", t.Side());
    }

    [Fact]
    public void Nobody_on_the_pitch_is_no_map() { var t = new TeamHeatPlan(); t.Add(new float[6500], 65, 100); Assert.Null(t.Strength()); Assert.Null(new TeamHeatPlan().Strength()); }

    [Fact]
    public void The_picture_starts_with_its_lowest_row()
    {
        var d = TeamHeatPlan.Dots(new[] { 1f, 0f, 0f, 0f, 0f, 0f }, 2, 3, 0xFFDE2E, 1f);
        Assert.Equal(new byte[] { 0xFF, 0xDE, 0x2E, 255 }, d.Skip(12).Take(4)); Assert.Equal(1, Enumerable.Range(0, 6).Count(i => d[i * 4 + 3] > 0));
    }

    [Theory]
    [InlineData(10, 37, 14, 16, 61, 23)]
    [InlineData(1, 1, 1, 33, 34, 33)]
    [InlineData(0, 0, 9, 0, 0, 100)]
    public void The_thirds_are_of_a_hundred(int a, int b, int c, int x, int y, int z) { Assert.Equal(new[] { x, y, z }, TeamHeatPlan.Shares(a, b, c)); Assert.Null(TeamHeatPlan.Shares(0, 0, 0)); }

    [Fact]
    public void The_words_say_whose_map_it_is()
    {
        Assert.Equal("All our players together, more on the right than on the left. The figures: how much of our play was in each third.", TeamHeatPlan.Says(true, "more on the right than on the left"));
        Assert.StartsWith("All their players together. ", TeamHeatPlan.Says(false, ""));
        Assert.Equal("WHERE FC UTRECHT PLAYED", LastMatchPlan.WherePlayed("FC Utrecht", 300f));
        Assert.Equal("WHERE THEY PLAYED", LastMatchPlan.WherePlayed("Borussia Mönchengladbach", 300f)); Assert.Equal("WHERE THEY PLAYED", LastMatchPlan.WherePlayed("", 300f));
    }

    [Theory]
    [InlineData("DataHubLastMatchKeyFindingsGridComposition-Large", true)]
    [InlineData("DataHubTeamAnalyticsGridComposition-Large", false)]
    [InlineData("PastMatchTeamReportHumanGridComposition-Large", true)]
    public void A_saved_copy_of_the_last_layout_is_moved_aside(string file, bool moved) => Assert.Equal(moved, LayoutGuard.IsMatchLayout(file));

    [Fact]
    public void A_whole_team_takes_little_time()
    {
        var man = Man(.4f, .4f, .3f); var t = new TeamHeatPlan(); t.Add(man, 65, 100); TeamHeatPlan.Dots(t.Strength(), 65, 100, 1);
        var w = System.Diagnostics.Stopwatch.StartNew();
        for (int i = 0; i < 100; i++) t.Add(man, 65, 100);
        double add = w.Elapsed.TotalMilliseconds / 100; w.Restart();
        for (int i = 0; i < 20; i++) TeamHeatPlan.Dots(t.Strength(), 65, 100, 0xFFDE2E);
        double all = w.Elapsed.TotalMilliseconds / 20;
        System.Console.WriteLine($"teamheat: {add:0.000} ms a player, {all:0.00} ms a team's picture");
        Assert.True(add < 5 && all < 40, $"{add} {all}");
    }
}
