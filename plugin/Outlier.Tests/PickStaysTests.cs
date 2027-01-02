using R = Outlier.PickStaysRule;
using Xunit;

namespace Outlier.Tests;

public class PickStaysTests
{
    [Fact]
    public void A_rows_new_place_waits_only_after_the_click_and_only_under_the_mouse()
    {
        Assert.True(R.Waits(0.02f, true, 27, 27));
        Assert.False(R.Waits(0.02f, false, 27, 27));          // another list, or a page kept beside the screen
        Assert.False(R.Waits(R.Answers + 0.1f, true, 27, 27)); Assert.False(R.Waits(-1, true, 27, 27));
    }

    [Theory]
    [InlineData(0, 27)] [InlineData(26, 27)] [InlineData(0, 0)]
    public void While_FM_is_still_sorting_every_value_goes_through(int sorted, int rows) { Assert.False(R.Waits(0.02f, true, sorted, rows)); Assert.False(R.Whole(sorted, rows)); }

    [Fact]
    public void The_rows_stay_while_the_mouse_is_on_the_table_and_are_sorted_once_it_has_left()
    {
        Assert.False(R.Sorts(0, false, false)); Assert.False(R.Sorts(0.1f, false, false));           // slipped over the edge
        Assert.True(R.Sorts(R.Leaves, false, false));
    }

    [Fact]
    public void Another_change_is_seen_at_once_but_never_under_a_held_button()
    {
        Assert.True(R.Sorts(0, false, true));
        Assert.False(R.Sorts(0, true, true)); Assert.False(R.Sorts(5, true, false));                 // a player on his way to the pitch
    }
}
