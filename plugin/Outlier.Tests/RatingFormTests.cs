using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;

public class RatingFormTests
{
    private static RatingForm.Match M(int index, float rating, long date = 0) => new() { Index = index, Rating = rating, DateKey = date };

    [Theory]
    [InlineData(7.3, 7.3f)]
    [InlineData(73, 7.3f)]
    [InlineData(10, 10f)]
    [InlineData(100, 10f)]
    [InlineData(0, float.NaN)]
    [InlineData(-1, float.NaN)]
    [InlineData(250, float.NaN)]
    public void Ratings_are_one_to_ten(double v, float want)
    {
        var got = RatingForm.Norm(v);
        if (float.IsNaN(want)) Assert.True(float.IsNaN(got)); else Assert.Equal(want, got, 0.001f);
    }

    [Fact]
    public void Date_key_reads_FMs_date_struct()
    {
        Assert.Equal(266540813L, RatingForm.DateKey("GameDate { Data1 = 266540813, Type = FmdateSiDate }"));
        Assert.Equal(0L, RatingForm.DateKey("4/10/2033"));
        Assert.Equal(0L, RatingForm.DateKey(""));
    }

    [Fact]
    public void Order_is_oldest_first_by_date_and_keeps_the_last_twenty()
    {
        var l = Enumerable.Range(0, 25).Select(i => M(i, 6f + i * 0.1f, 1000 - i)).ToList();   // FM's list newest first
        var o = RatingForm.Order(l, false);
        Assert.Equal(20, o.Count);
        Assert.Equal(19, o[0].Index);   // the oldest of the latest twenty
        Assert.Equal(0, o[^1].Index);   // the latest last
    }

    [Fact]
    public void Without_dates_FMs_order_is_kept()
    {
        var l = new List<RatingForm.Match> { M(0, 7f, 5), M(1, 6f), M(2, 8f, 9) };
        Assert.Equal(new[] { 0, 1, 2 }, RatingForm.Order(l, false).Select(m => m.Index));
        Assert.Equal(new[] { 2, 1, 0 }, RatingForm.Order(l, true).Select(m => m.Index));
    }

    [Fact]
    public void Heights_and_summary()
    {
        Assert.Equal(3f, RatingForm.Height(4.5f, 18f));
        Assert.Equal(18f, RatingForm.Height(9.5f, 18f));
        Assert.Equal(10.5f, RatingForm.Height(7f, 18f), 0.001f);
        Assert.Equal(0f, RatingForm.Height(float.NaN, 18f));
        var o = new List<RatingForm.Match> { M(0, 6f), M(1, float.NaN), M(2, 7f), M(3, 8f), M(4, 6.5f), M(5, 7.5f), M(6, 9f) };
        var s = RatingForm.Sum(o);
        Assert.Equal(6, s.Rated);
        Assert.Equal(44f / 6f, s.Avg, 0.001f);
        Assert.Equal((7f + 8f + 6.5f + 7.5f + 9f) / 5f, s.Last5, 0.001f);
        Assert.Equal(9f, s.Best);
        Assert.Equal(6f, s.Worst);
        Assert.Equal("7.33", RatingForm.Fmt(s.Avg));
        Assert.Equal(0, RatingForm.Sum(new List<RatingForm.Match> { M(0, float.NaN) }).Rated);
    }
}
