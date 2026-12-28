using Xunit;

namespace Outlier.Tests;

// The lower end of the page list at 21:9: 889 high, 8 + a heading of 20 + 3 of 35 + 19 rows of 24 above, 7 over the bookmarks.
public class RailRoomTests
{
    private const float Room = 889f - 8f - (20f + 3 * 35f + 19 * 24f) - 7f, Head = 30f, Title = 35f, Row = 20f;

    private static (bool Own, float Free) With(int bookmarks)
    {
        float view = Room - Head, scroll = System.Math.Max(view, bookmarks * Row);
        int inView = System.Math.Min(bookmarks, (int)System.Math.Ceiling(view / Row));
        return RailRoom.Share(Room, Head + RailRoom.Rows(inView, scroll, view, Row), Title, Row);
    }

    [Fact]
    public void ThirteenBookmarksFitWithoutScrolling() => Assert.True(Head + 13 * Row <= Room + 0.5f, $"{Head + 13 * Row} in {Room}");

    [Theory]
    [InlineData(1, 5)]
    [InlineData(5, 5)]
    [InlineData(9, 2)]
    [InlineData(10, 0)]
    [InlineData(11, 0)]
    [InlineData(13, 0)]
    [InlineData(20, 0)]
    public void TheLastPagesTakeWhatTheBookmarksLeave(int bookmarks, int pages)
    {
        var (own, free) = With(bookmarks);
        Assert.Equal(pages, RailRoom.Recent(free, Title, Row, 5));
        Assert.Equal(pages > 0, own);
        if (own) Assert.True(Head + bookmarks * Row + Title + pages * Row <= Room);
    }

    // made as low as its rows, the list still notices one more and one fewer
    [Fact]
    public void AListAsLowAsItsRowsStillGrowsAndShrinks()
    {
        Assert.Equal(6 * Row, RailRoom.Rows(5, 6 * Row, 5 * Row, Row));
        Assert.Equal(4 * Row, RailRoom.Rows(4, 5 * Row, 5 * Row, Row));
    }
}
