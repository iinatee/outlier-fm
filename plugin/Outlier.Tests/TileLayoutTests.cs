using System;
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
        Assert.Equal((360f, 300f), TileLayout.Fit(360, 900, 1.6f, 1.2f));      // a tall tile: longer than its shape, never past 'least'
        Assert.Equal((360f, 250f), TileLayout.Fit(360, 250, 1.6f, 1.2f));
        Assert.Equal((320f, 200f), TileLayout.Fit(900, 200, 1.6f, 1.2f));
    }

    [Fact]
    public void A_slow_frame_makes_a_move_longer_and_never_a_jump()
    {
        float moved = 0f, was = 0f; int frames = 0;
        for (; moved < 0.26f; frames++)
        {
            moved = TileLayout.Run(moved, frames == 2 ? 0.2f : 1f / 60f);
            float now = TileLayout.Ease(moved / 0.26f);
            Assert.InRange(now - was, 0f, 0.26f);
            was = now;
        }
        Assert.InRange(frames, 14, 17);
        Assert.Equal(1f, TileLayout.Ease(moved / 0.26f));
        Assert.Equal(0.1f, TileLayout.Run(0.1f, -1f));
    }

    [Fact]
    public void A_press_in_the_middle_of_a_move_goes_on_from_what_is_seen()
    {
        var a = new TileLayout.Cell(0, 0, 1000, 400); var b = new TileLayout.Cell(500, 0, 500, 400); var c = new TileLayout.Cell(0, 400, 500, 400);
        var mid = TileLayout.Between(a, b, 0.5f);
        Assert.True(TileLayout.Near(mid, new TileLayout.Cell(250, 0, 750, 400)));
        Assert.True(TileLayout.Near(TileLayout.Between(mid, c, 0f), mid));
        Assert.True(TileLayout.Near(TileLayout.Between(mid, c, 1f), c));
        Assert.False(TileLayout.Near(mid, b));
        Assert.Equal(1f, TileLayout.Out(1f, 0f)); Assert.Equal(0f, TileLayout.Out(1f, 0.4f)); Assert.Equal(0f, TileLayout.Out(0.3f, 1f));
    }

    // The owner 24 Dec 2026, on 0.20: 11 of 25 graphs, and the page went on for the other 14
    [Theory]
    [InlineData(11)]
    [InlineData(25)]
    [InlineData(1)]
    [InlineData(0)]
    public void A_page_ends_at_the_foot_of_its_last_graph(int n)
    {
        var cells = TileLayout.Cells(n, 2034f, 770f, out float total); float end = TileLayout.End(total, 770f);
        float foot = n == 0 ? 0f : cells.Max(c => c.Y + c.H);
        Assert.True(MathF.Abs(end - MathF.Max(0f, foot - 770f)) < 1.01f, $"{end} {foot}"); if (n <= 1) Assert.Equal(0f, end);
    }

    // The owner 24 Dec 2026, on 0.23: the fourth graph came and General Performance stayed as large as beside two others, half of it out of its tile
    static readonly string[] Pizza = "Pass %|Tackles won %|Goals|npxG|Conceded \u2193|xGA \u2193|Shots|On target %".Split('|');
    static (float W, float H) Chart(TileLayout.Cell c) => (c.W - TileLayout.Gap - 20f, c.H - 104f);        // 28 graphs: 369 x 271 in 405 x 375
    static float Drawn(float w, float h, out bool ok) => PizzaLabels.FitNames(new(w / 2f, h / 2f), new(4f, 6f, w - 8f, h - 12f), 32f, Math.Min(w, h) / 2f - 6f, 8f, Pizza, 12f, out _, out ok, out _);

    [Fact]
    public void A_pizza_stays_whole_in_its_tile_from_any_number_of_graphs_to_any_other()
    {
        for (int n = 1; n <= 28; n++)
            for (int m = 1; m <= 28; m++)
            {
                var a = TileLayout.Cells(n, 2050f, 751f, out _)[0]; var b = TileLayout.Cells(m, 2050f, 751f, out _)[0];
                var (w0, h0) = Chart(a); var (w, h) = Chart(b);
                float R = Drawn(w0, h0, out bool ok); Assert.True(ok);
                // in the frame of the change its chart is still the old one: the new size is worked out from the tile's
                float gw = TileLayout.With(w0, a.W, b.W), gh = TileLayout.With(h0, a.H, b.H);
                Assert.Equal(w, gw, 0.1f); Assert.Equal(h, gh, 0.1f);
                var (x, y, k) = TileLayout.Held(w0, h0, gw, gh);
                float cx = w0 / 2f + x, cy = h0 / 2f + y;
                Assert.Equal(w / 2f, cx, 0.1f); Assert.Equal(h / 2f, cy, 0.1f);
                Assert.True(cx - w0 * k / 2f > -0.5f && cx + w0 * k / 2f < w + 0.5f && cy - h0 * k / 2f > -0.5f && cy + h0 * k / 2f < h + 0.5f, $"{n} to {m}");
                float R2 = Drawn(w, h, out ok); Assert.True(ok && 2f * R2 <= h);
                Assert.True(R * k <= h / 2f);
            }
        var three = Chart(TileLayout.Cells(3, 2050f, 751f, out _)[0]); var four = Chart(TileLayout.Cells(4, 2050f, 751f, out _)[0]);
        Assert.True(2f * Drawn(three.W, three.H, out _) > 1.5f * four.H);                 // what he saw: much higher than its tile
        Assert.Equal((0f, 0f, 1f), TileLayout.Held(369f, 271f, 369f, 271f));
        Assert.Equal((0f, 0f, 1f), TileLayout.Held(0f, 0f, 369f, float.NaN));
    }
}
