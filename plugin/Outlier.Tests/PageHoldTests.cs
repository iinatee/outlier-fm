using Outlier;
using Xunit;

public class PageHoldTests
{
    [Fact]
    public void A_scrolling_page_keeps_the_wheel_over_a_list()
    {
        var h = new PageHold();
        Assert.True(h.Page(false, true, 500, 600, 1.0f));      // over a tile without a list
        Assert.True(h.Page(true, true, 500, 600, 1.1f));       // a list came under the pointer
        Assert.True(h.Page(true, true, 540, 600, 1.3f));       // the pointer drifts while the wheel turns
        Assert.True(h.Page(true, true, 543, 602, 2.6f));       // the next turn, the pointer where it was
    }

    [Fact]
    public void A_list_takes_it_once_the_wheel_rested_or_the_pointer_was_moved_onto_it()
    {
        var h = new PageHold();
        Assert.False(h.Page(true, true, 500, 600, 1f));        // the first turn of all
        h.Page(false, true, 500, 300, 2f);
        Assert.False(h.Page(true, true, 500, 600, 2.5f));      // moved
        h.Page(false, true, 500, 600, 3f);
        Assert.False(h.Page(true, true, 500, 600, 5f));        // rested
        Assert.False(h.Page(true, true, 500, 600, 5.1f));      // and keeps it
    }

    [Fact]
    public void At_the_end_of_one_the_other_goes_on()
    {
        var h = new PageHold();
        Assert.False(h.Page(true, true, 500, 600, 1f));
        Assert.True(h.Page(false, true, 500, 600, 1.1f));      // the list's end: the page
        Assert.True(h.Page(true, true, 500, 600, 1.2f));       // turned back at once: still the page
        Assert.False(h.Page(true, false, 500, 600, 1.3f));     // the page's end: the list
    }

    [Theory]
    [InlineData(0, 0, 100, 3, true)]
    [InlineData(100, 0, 100, 3, false)]
    [InlineData(100, 0, 100, -3, true)]
    [InlineData(0, 0, 100, -3, false)]
    [InlineData(0, 0, 3, 3, false)]                             // hides next to nothing
    public void What_can_move(float at, float low, float high, float way, bool moves) => Assert.Equal(moves, PageHold.Moves(at, low, high, way));
}
