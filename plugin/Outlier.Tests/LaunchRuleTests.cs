using Outlier;
using Xunit;

// 0.10.9: FM's start-up clips moved on by themselves, only where FM's own click would.
public class LaunchRuleTests
{
    // FM 27.2.1's list: Start, Licences (not skippable), Loading, Loading_Wait
    private static readonly bool[] Fm = { true, false, true, true };

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public void Only_the_clips_fm_marks_as_skippable_move_on(int clip, bool yes) => Assert.Equal(yes, LaunchRule.MayMoveOn(clip, Fm, true));

    [Fact] public void Nothing_moves_on_until_the_clips_have_been_seen_through_once() => Assert.False(LaunchRule.MayMoveOn(0, Fm, false));
    [Theory] [InlineData(-1)] [InlineData(4)]
    public void Outside_the_list_nothing_moves_on(int clip) => Assert.False(LaunchRule.MayMoveOn(clip, Fm, true));
    [Theory] [InlineData(0, 4, false)] [InlineData(2, 4, false)] [InlineData(3, 4, true)] [InlineData(0, 1, false)] [InlineData(-1, 0, false)]
    public void Only_the_last_film_is_the_one_fm_loads_behind(int clip, int count, bool yes) => Assert.Equal(yes, LaunchRule.Last(clip, count));
    [Fact] public void No_list_nothing_moves_on() => Assert.False(LaunchRule.MayMoveOn(0, new bool[0], true));

    [Fact]
    public void A_launch_is_one_row_under_the_header()
    {
        string row = LaunchRule.Row("2026-12-21 22:37:49", "0.10.9", true, 2, 2.9, 3.5, 14.4, 32.04, new[] { (0, 3.5), (1, 4.0), (2, 13.9), (3, 14.1) });
        Assert.Equal(LaunchRule.Header.Split('\t').Length, row.Split('\t').Length);
        Assert.EndsWith("\tyes\t2\t2.9\t3.5\t14.4\t32.0\t1: 0.5, 2: 9.9, 3: 0.2, 4: 0.3", row);
    }

    [Fact] public void A_time_not_seen_is_a_dash() => Assert.Equal("1: ?", LaunchRule.Clips(new[] { (0, 3.5) }, -1));
}
