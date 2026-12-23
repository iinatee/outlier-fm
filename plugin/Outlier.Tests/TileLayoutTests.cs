using System.Linq;
using Outlier;
using Xunit;

public class TileLayoutTests
{
    private const float W = 2010, H = 740;

    [Theory]
    [InlineData(1, "1")] [InlineData(2, "2")] [InlineData(3, "3")] [InlineData(4, "2,2")] [InlineData(5, "3,2")] [InlineData(6, "3,3")]
    [InlineData(7, "4,3")] [InlineData(8, "4,4")] [InlineData(9, "5,4")] [InlineData(10, "5,5")] [InlineData(11, "4,4,3")] [InlineData(28, "5,5,5,5,4,4")]
    public void Every_row_is_full_or_one_short(int n, string rows) =>
        Assert.Equal(rows, string.Join(",", TileLayout.Rows(n, TileLayout.Columns(W))));

    [Fact]
    public void They_fill_the_page_without_holes_or_overlaps()
    {
        foreach (float w in new[] { 700f, 1200f, W, 2190f })
            for (int n = 1; n <= 40; n++)
            {
                var c = TileLayout.Cells(n, w, H, out float total);
                Assert.Equal(n, c.Count);
                foreach (var row in c.GroupBy(q => q.Y))
                {
                    float x = 0;
                    foreach (var q in row.OrderBy(q => q.X)) { Assert.Equal(x, q.X); x += q.W; }
                    Assert.Equal(w, x, 0.6f);
                }
                Assert.Equal(c.Max(q => q.Y + q.H), total);
                if (n <= 2 * TileLayout.Columns(w)) Assert.InRange(total, H - 2, H);        // no scrolling, nothing left over
                else Assert.All(c, q => Assert.Equal(H / 2, q.H, 1f));
            }
    }

    [Fact]
    public void One_graph_has_the_whole_page_and_two_have_half_each()
    {
        var one = TileLayout.Cells(1, W, H, out _)[0];
        Assert.Equal((0f, 0f, W, H), (one.X, one.Y, one.W, one.H));
        Assert.All(TileLayout.Cells(2, W, H, out _), q => Assert.Equal((W / 2, H), (q.W, q.H)));
    }

    [Fact]
    public void None_is_none_and_a_low_page_scrolls_rather_than_squeezes()
    {
        Assert.Empty(TileLayout.Cells(0, W, H, out float none)); Assert.Equal(0, none);
        TileLayout.Cells(7, W, 400, out float low); Assert.Equal(580, low);
    }

    [Fact]
    public void A_pitch_keeps_its_shape()
    {
        Assert.Equal((320f, 200f), TileLayout.Fit(900, 200, 1.6f));
        Assert.Equal((320f, 200f), TileLayout.Fit(320, 900, 1.6f));
    }
}
