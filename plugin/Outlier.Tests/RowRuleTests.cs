using System;
using Xunit;

namespace Outlier.Tests;

public class RowRuleTests
{
    // what FM's loop does with what it is told: the rows that stand afterwards, and how many were made
    private static (int From, int To, int Made) Fm(int start, int end, int count, int from, int to)
    {
        int first = start > 0 ? start - 1 : 0, last = end == count ? end : end + 1;
        int keepFrom = Math.Max(first, from), keepTo = Math.Min(last, to);
        int kept = Math.Max(0, keepTo - keepFrom);
        return (first, last, last - first - kept);
    }

    private static (int Frames, int Most, int From, int To) Run(int start, int end, int count, int left, int from = 0, int to = 0)
    {
        bool going = false; int most = 0;
        for (int f = 1; f < 200; f++)
        {
            var cut = RowRule.Of(start, end, from, to, left, going);
            var (a, b, made) = Fm(start, cut.End, count, from, to);
            Assert.True(cut.End <= end && cut.End >= start);
            Assert.InRange(made, 0, cut.New);                                     // never more than was said
            most = Math.Max(most, made); from = a; to = b;
            if (cut.All) return (f, most, from, to);
            going = true;
        }
        throw new Exception("never whole");
    }

    [Theory]
    [InlineData(0, 24, 30, 2)]
    [InlineData(0, 24, 24, 2)]      // the list ends in sight
    [InlineData(0, 24, 24, 5)]
    [InlineData(7, 31, 60, 3)]      // opened further down
    [InlineData(7, 31, 31, 1)]
    public void A_list_comes_in_pieces_and_whole(int start, int end, int count, int left)
    {
        var (frames, most, from, to) = Run(start, end, count, left);
        Assert.Equal((start > 0 ? start - 1 : 0, Math.Min(count, end + 1)), (from, to));
        Assert.InRange(most, 1, Math.Max(left, 2));
        Assert.InRange(frames, (end - start) / Math.Max(left, 2), (end - start) / left + 3);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void A_short_list_is_left_alone(int rows)
    {
        var cut = RowRule.Of(0, rows, 0, 0, 0, false);
        Assert.True(cut.All); Assert.Equal(rows, cut.End);
    }

    [Fact]
    public void Scrolling_by_a_row_or_two_is_left_alone() => Assert.True(RowRule.Of(5, 20, 3, 20, 0, false).All);

    [Fact]
    public void With_no_time_left_nothing_that_stands_is_lost()
    {
        var cut = RowRule.Of(0, 24, 0, 9, 0, true);
        Assert.False(cut.All); Assert.Equal(0, cut.New);
        Assert.Equal((0, 9, 0), Fm(0, cut.End, 30, 0, 9));
        cut = RowRule.Of(4, 24, 2, 9, 0, true);                                   // the list moved: rows above go, as with FM
        Assert.Equal((3, 9, 0), Fm(4, cut.End, 30, 2, 9));
    }

    [Fact]
    public void A_list_without_a_row_has_one_whatever_the_time()
    {
        var cut = RowRule.Of(0, 24, 0, 0, 0, false);
        Assert.False(cut.All); Assert.Equal(1, Fm(0, cut.End, 30, 0, 0).Made);
    }

    [Fact]
    public void Nothing_in_sight_is_nothing_to_make() => Assert.True(RowRule.Of(0, 0, 0, 0, 0, false).All);

    [Fact]
    public void Rows_above_what_stands_count_too()
    {
        var cut = RowRule.Of(0, 24, 6, 25, 3, true);                              // FM makes the six above in any case
        Assert.Equal(6, cut.New);
        Assert.Equal((0, 25, 6), Fm(0, cut.End, 30, 6, 25));
    }

    [Theory]
    [InlineData(0, 24, 0, 36, 0, 25, 11)]
    [InlineData(20, 44, 8, 56, 19, 45, 22)]    // further down: above and below
    [InlineData(20, 44, 8, 56, 8, 45, 11)]     // those above are there
    [InlineData(30, 54, 18, 55, 29, 55, 11)]   // the list ends in sight
    [InlineData(2, 26, 0, 26, 1, 26, 0)]       // one row above: at once
    [InlineData(0, 24, 0, 36, 0, 20, 0)]       // one in sight is missing: at once
    [InlineData(20, 44, 8, 56, 24, 45, 0)]
    [InlineData(0, 24, 0, 27, 0, 25, 0)]       // two: not worth it
    [InlineData(0, 24, 0, 24, 0, 24, 0)]       // the whole list is in sight
    public void Rows_out_of_sight_are_spread(int start, int end, int first, int last, int from, int to, int want) => Assert.Equal(want, RowRule.Ahead(start, end, first, last, from, to));

    [Theory]
    [InlineData(0, 24, 0, 36, 3)]
    [InlineData(20, 44, 8, 56, 3)]
    [InlineData(20, 44, 8, 56, 12)]
    [InlineData(3, 27, 0, 39, 2)]              // near the top: less above
    [InlineData(30, 54, 18, 55, 1)]            // near the end
    public void They_come_a_few_a_frame_and_all_of_them(int start, int end, int first, int last, int rows)
    {
        var (share, step) = RowRule.Spread(start, end, first, last, rows);
        int half = Math.Max(start - first, last - end), from = Math.Max(first, start - 1), to = Math.Min(last, end + 1), frames = 0;
        for (; share < 1f; share += step)
        {
            int a = Math.Max(first, start - (int)MathF.Ceiling(half * share)), b = Math.Min(last, end + (int)MathF.Ceiling(half * share));      // as FM finds them, by the length either way
            Assert.InRange((from - a) + (b - to), 0, Math.Max(rows, 2) + 2);
            Assert.True(a <= from && b >= to); from = a; to = b; Assert.InRange(++frames, 1, 40);
        }
        Assert.InRange((from - first) + (last - to), 0, Math.Max(rows, 2) + 2);
    }

    // A list that is put back to where it stood while it is still being made: only what will be in sight is made, and never many at once
    [Theory]
    [InlineData(2, 26, 26, 5)]                 // Squad, scrolled by two rows
    [InlineData(40, 64, 200, 5)]               // the Player Database, far down: none of the first rows is of use
    public void A_list_that_is_put_back_to_its_place_comes_in_pieces_too(int start, int end, int count, int stood)
    {
        int from = 0, to = stood, made = 0;
        for (int f = 0; f < 60; f++)
        {
            var cut = RowRule.Of(start, end, from, to, 2, true); var (a, b, n) = Fm(start, cut.End, count, from, to);
            Assert.InRange(n, 0, 3); from = a; to = b; made += n;
            if (cut.All) { Assert.Equal((start - 1, Math.Min(count, end + 1)), (from, to)); Assert.InRange(made, 1, end - start + 2); return; }
        }
        throw new Exception("never whole");
    }

    // a list whose rows cost so much, on a screen drawn so often: how long its frames are and how many
    private static (float Longest, int Frames, float All) Page(int rows, float cost, float usual)
    {
        var p = new RowRule.Pace(); for (int i = 0; i < 60; i++) p.Frame(usual, 0, true);
        float longest = 0, all = 0; int frames = 0;
        while (rows > 0) { int n = Math.Min(rows, p.Rows); rows -= n; float dt = Math.Max(usual, usual * 0.5f + n * cost); p.Frame(dt, n, true); longest = Math.Max(longest, dt); all += dt; frames++; }
        return (longest, frames, all);
    }

    [Theory]
    [InlineData(24, 0.005f, 1f / 144)]     // Squad
    [InlineData(24, 0.005f, 1f / 60)]
    [InlineData(24, 0.009f, 1f / 144)]     // dear rows: two at a time at most
    [InlineData(40, 0.001f, 1f / 120)]
    public void No_frame_is_long_and_the_whole_takes_little_more(int rows, float cost, float usual)
    {
        var (longest, _, all) = Page(rows, cost, usual);
        Assert.InRange(longest, 0, 0.030f);
        Assert.InRange(all, 0, rows * cost * 1.7f + 0.06f);
    }

    [Fact]
    public void Cheap_rows_come_quickly() => Assert.InRange(Page(40, 0.0002f, 1f / 144).Frames, 1, 8);

    [Fact]
    public void What_a_frame_with_other_work_in_it_took_says_nothing_of_the_rows()
    {
        var p = new RowRule.Pace(); int was = p.Rows;
        p.Frame(0.150f, 2, false); Assert.Equal(was, p.Rows);
        p.Frame(0.150f, 0, false); Assert.InRange(p.Usual, 0, 0.017f);
    }

    // On 0.52: a page's own work fell into the frame of one of its rows, and all the rows after it came one by one, on the next visit as well
    [Fact]
    public void One_long_frame_does_not_leave_a_row_a_frame()
    {
        var p = new RowRule.Pace(); for (int i = 0; i < 60; i++) p.Frame(1f / 180, 0, true);
        for (int i = 0; i < 6; i++) p.Frame(0.003f + p.Rows * 0.005f, p.Rows, true);
        int was = p.Rows; Assert.InRange(was, 3, 5);
        p.Frame(0.122f, 1, true); Assert.InRange(p.Rows, 2, was);
        for (int i = 0; i < 2; i++) p.Frame(0.003f + p.Rows * 0.005f, p.Rows, true);
        Assert.InRange(p.Rows, 3, 5);
    }
}
