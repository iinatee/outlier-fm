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
    }

    [Fact]
    public void A_team_FM_gives_the_other_way_round_is_turned()
    {
        var t = new TeamHeatPlan(); t.Add(Man(.5f, .94f), 65, 100); t.Add(Man(.1f, .3f), 65, 100);
        Assert.True(t.Turned);
        var s = t.Strength();
        Assert.True(s[(int)(.5f * 65) * 100 + 6] > .5f && s[(int)(.9f * 65) * 100 + 70] > .5f);
    }

    [Fact]
    public void Nobody_on_the_pitch_is_no_map() { var t = new TeamHeatPlan(); t.Add(new float[6500], 65, 100); Assert.Null(t.Strength()); Assert.Null(new TeamHeatPlan().Strength()); }

    [Fact]
    public void The_picture_starts_with_its_lowest_row()
    {
        var d = TeamHeatPlan.Dots(new[] { 1f, 0f, 0f, 0f, 0f, 0f }, 2, 3, 0xFFDE2E, 1f);
        Assert.Equal(new byte[] { 0xFF, 0xDE, 0x2E, 255 }, d.Skip(12).Take(4)); Assert.Equal(1, Enumerable.Range(0, 6).Count(i => d[i * 4 + 3] > 0));
    }

    [Fact]
    public void Picture_figures_and_words_say_the_same()
    {
        foreach (bool turned in new[] { false, true })
        {
            float A(float v) => turned ? 1 - v : v;                               // the same team, as FM gives it the other way round
            var t = new TeamHeatPlan();
            t.Add(Man(A(.5f), A(.04f), .06f), 65, 100); for (int i = 0; i < 4; i++) t.Add(Man(A(.85f), A(.6f), .15f), 65, 100); t.Add(Man(A(.5f), A(.45f), .15f), 65, 100);
            Assert.Equal(turned, t.Turned);
            var share = t.Thirds(); Assert.Equal(100, share.Sum()); Assert.True(share[1] > 60 && share[0] < 10 && share[2] > 5);
            Assert.Equal("We were most often on the right, just inside their half.", t.Says(true)); Assert.Equal("They were most often on the right, just inside our half.", t.Says(false));
            var d = TeamHeatPlan.Picture(t.Lying(), 65, 100, 0xFFDE2E); int wide = 100 * TeamHeatPlan.Fine, high = 65 * TeamHeatPlan.Fine;
            Assert.Equal(wide * high * 4, d.Length);
            int At(float across, float along) => ((high - 1 - (int)(across * high)) * wide + (int)(along * wide)) * 4;
            Assert.Equal(255, d[At(.85f, .6f) + 3]); Assert.True(d[At(.85f, .6f) + 2] > 0x2E + 50);      // the busiest: solid, and lighter
            Assert.Equal(0, d[At(.1f, .9f) + 3]); Assert.Equal(0xDE, d[At(.1f, .9f) + 1]);
            // five steps and nothing between them but an edge
            var steps = TeamHeatPlan.Alphas.Select(a => (int)(a * 255 + .5f)).ToHashSet(); int on = 0; for (int i = 3; i < d.Length; i += 4) if (steps.Contains(d[i])) on++;
            Assert.True(on > wide * high * .95, $"{on} of {wide * high}");
        }
    }

    // 24 Dec 2026, the first test version of 0.21: a dot in the middle of a step, a corner of the pitch lit by one corner kick
    [Fact]
    public void No_specks_and_no_pinholes()
    {
        const int rows = 65, cols = 100; var cells = new float[rows * cols];
        for (int r = 0; r < rows; r++) for (int c = 0; c < cols; c++) cells[r * cols + c] = r is > 15 and < 50 && c is > 20 and < 70 ? 1f : 0f;
        float[] With(params (int R, int C, float V)[] spots) { var o = (float[])cells.Clone(); foreach (var (r, c, v) in spots) for (int i = 0; i < 9; i++) o[(r + i / 3) * cols + c + i % 3] = v; return o; }
        var clean = TeamHeatPlan.Picture(With(), rows, cols, 0xFFDE2E); var d = TeamHeatPlan.Picture(With((60, 96, 1f), (32, 45, .6f)), rows, cols, 0xFFDE2E); int wide = cols * TeamHeatPlan.Fine, high = rows * TeamHeatPlan.Fine;
        int At(int r, int c) => ((high - 1 - r * TeamHeatPlan.Fine) * wide + c * TeamHeatPlan.Fine) * 4 + 3;
        Assert.Equal(0, d[At(61, 97)]); Assert.True(d[At(33, 46)] >= clean[At(33, 46)] - 1, $"{d[At(33, 46)]} in the hole");
        // no patch or hole of any step under the limit is left
        foreach (var picture in new[] { d }) for (int k = 1; k < TeamHeatPlan.Alphas.Length; k++)
        {
            int cut = (int)((TeamHeatPlan.Alphas[k] + TeamHeatPlan.Alphas[k - 1]) / 2 * 255);
            foreach (bool above in new[] { true, false }) Assert.DoesNotContain(Sizes(picture, wide, high, cut, above), n => n < TeamHeatPlan.Speck * wide * high * .5f);
        }
    }

    static System.Collections.Generic.List<int> Sizes(byte[] d, int wide, int high, int cut, bool above)
    {
        var been = new bool[wide * high]; var all = new System.Collections.Generic.List<int>(); var q = new System.Collections.Generic.Stack<int>();
        bool In(int i) => !been[i] && d[i * 4 + 3] > cut == above;
        for (int s = 0; s < been.Length; s++)
        {
            if (!In(s)) continue;
            int n = 0; been[s] = true; q.Push(s);
            while (q.Count > 0)
            {
                int i = q.Pop(); n++; int c = i % wide;
                foreach (int j in new[] { c > 0 ? i - 1 : -1, c < wide - 1 ? i + 1 : -1, i - wide, i + wide }) if (j >= 0 && j < been.Length && In(j)) { been[j] = true; q.Push(j); }
            }
            all.Add(n);
        }
        return all;
    }

    [Fact]
    public void Most_in_front_of_their_goal() { var t = new TeamHeatPlan(); for (int i = 0; i < 3; i++) t.Add(Man(.5f, .2f, .2f), 65, 100); Assert.Equal("They were most often in front of their own goal.", t.Says(false)); Assert.Equal("", new TeamHeatPlan().Says(true)); }

    [Fact]
    public void The_words_say_whose_map_it_is()
    {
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
        var man = Man(.4f, .4f, .3f); var t = new TeamHeatPlan(); t.Add(man, 65, 100); TeamHeatPlan.Picture(t.Lying(), 65, 100, 1);
        var w = System.Diagnostics.Stopwatch.StartNew();
        for (int i = 0; i < 100; i++) t.Add(man, 65, 100);
        double add = w.Elapsed.TotalMilliseconds / 100; w.Restart();
        for (int i = 0; i < 20; i++) TeamHeatPlan.Picture(t.Lying(), 65, 100, 0xFFDE2E);
        double all = w.Elapsed.TotalMilliseconds / 20;
        System.Console.WriteLine($"teamheat: {add:0.000} ms a player, {all:0.00} ms a team's picture, beside the game");
        Assert.True(add < 5 && all < 200, $"{add} {all}");
    }
}
