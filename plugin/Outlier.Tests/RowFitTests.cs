using Outlier;
using Xunit;

public class RowFitTests
{
    private const int C = 66, G = 16, A = 24;   // FM's settings, read from a page of tiles in game

    [Fact]
    public void A_page_beside_the_list_is_filled()
    {
        Assert.Equal(828, RowFit.High(C, G, A, 10));
        int c = RowFit.Cell(C, G, A, 10, 889f);
        Assert.Equal(72, c);
        Assert.Equal(888, RowFit.High(c, G, A, 10));   // FM's 12 over the first tile and under the last, as on the club's page
    }

    [Fact]
    public void A_page_over_a_match_goes_to_the_foot_of_the_screen()
    {
        // 48 to 945 under the match's bar, ten of FM's rows: 804 with 46 empty over and under them, now 864 with 16
        Assert.Equal(804, RowFit.High(C, G, 0, 10));
        int c = RowFit.Cell(C, G, A, 10, 897f);
        Assert.Equal(72, c); Assert.Equal(864, RowFit.High(c, G, 0, 10));
    }

    [Theory]
    [InlineData(8, 733f)]    // a Data Hub page under its header
    [InlineData(9, 813f)]
    [InlineData(10, 859.7f)] // full width, the old bars
    [InlineData(9, 889f)]    // a layout that never takes a tenth row
    public void What_is_left_is_less_than_one_unit_a_row_and_never_negative(int rows, float height)
    {
        float left = height - RowFit.High(RowFit.Cell(C, G, A, rows, height), G, A, rows);
        Assert.InRange(left, -0.25f, rows);
    }

    [Fact]
    public void Rows_that_fill_or_overflow_the_page_stay_FMs()
    {
        Assert.Equal(C, RowFit.Cell(C, G, A, 10, 828f));
        Assert.Equal(C, RowFit.Cell(C, G, A, 14, 889f));
        Assert.Equal(C, RowFit.Cell(C, G, A, 10, 837f));
    }

    [Fact]
    public void The_new_height_never_makes_room_for_another_of_FMs_rows_or_changes_when_asked_again()
    {
        for (int h = 600; h < 1500; h++)
        {
            int rows = (h - A + G) / (C + G), c = RowFit.Cell(C, G, A, rows, h);
            Assert.True(RowFit.High(c, G, A, rows) <= h);
            Assert.Equal(c, RowFit.Cell(C, G, A, rows, h));
            // a grid inside a tile that has grown: still the same number of FM's rows
            int was = 8 * (C + G) - G, now = 8 * (c + G) - G;
            if (rows >= 8) Assert.Equal(8, (now + G) / (C + G));
        }
    }

    [Fact]
    public void Not_laid_out_or_far_too_few_rows()
    {
        Assert.Equal(C, RowFit.Cell(C, G, A, 10, float.NaN));
        Assert.Equal(C, RowFit.Cell(C, G, A, 0, 889f));
        Assert.Equal(C + RowFit.Most, RowFit.Cell(C, G, A, 3, 889f));
        Assert.True(RowFit.Page(2061f, 733f)); Assert.False(RowFit.Page(1100f, 700f)); Assert.False(RowFit.Page(2061f, 400f));
    }

    [Theory]
    [InlineData(656f, 68)]      // Last Match under the thin head
    [InlineData(606f, 61)]
    [InlineData(640f, 66)]
    [InlineData(500f, 66)]      // far too low: FM's rows, and it scrolls
    public void Last_Match_never_scrolls_by_a_hair(float seen, int cell)
    {
        Assert.Equal(cell, RowFit.Whole(66, 16, 0, 8, seen));
        if (cell != 66 || seen >= 640f) Assert.True(RowFit.High(cell, 16, 0, 8) <= seen);
    }
}
