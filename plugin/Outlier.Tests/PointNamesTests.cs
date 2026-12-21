using System;
using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;

// 0.9.9: the names behind a graph's dots (run 0.9.8, F: after a visual was unticked and ticked again, the first tiles called
// every one of our players "Ours").
public class PointNamesTests
{
    private static PointNames<int> Book(out List<int> released, int cap = 3000, int asks = 1500)
    {
        var r = new List<int>();
        released = r;
        return new PointNames<int>(cap, asks, l => r.AddRange(l));
    }

    [Fact]
    public void A_drawn_dot_keeps_its_name_however_many_are_read_after_it()
    {
        var b = Book(out _);
        var first = b.Of((IntPtr)1, "ref1", out bool isNew);
        Assert.True(isNew);
        first.Player = "Mauricio Reyna";
        for (int i = 2; i < 20000; i++) b.Of((IntPtr)i, "ref" + i, out _).Player = "p" + i;
        Assert.Equal("Mauricio Reyna", first.Player);
        Assert.True(b.Count <= 3000);
    }

    [Fact]
    public void The_run_that_failed_keeps_every_name()
    {
        // the 0.9.8 run's page: 324 clubs' dots, 10 tiles of 579 players, then 25, 24 and 25 tiles read again
        var b = Book(out _);
        int id = 1;
        List<PointNames<int>.Who> Fill(int n) => Enumerable.Range(0, n).Select(_ => { var w = b.Of((IntPtr)id, "r" + id, out bool _); w.Player = "n" + id++; return w; }).ToList();
        Fill(324); Fill(579); Fill(1399); Fill(1321);
        var shown = Fill(1399);
        Assert.All(shown, w => Assert.False(string.IsNullOrEmpty(w.Player)));
        // and a graph read again finds the same names, without asking again
        foreach (var w in shown) { Assert.Same(w, b.Of(w.Key, w.Ref, out bool again)); Assert.False(again); }
    }

    [Fact]
    public void The_same_dot_is_asked_for_once()
    {
        var b = Book(out _);
        var w = b.Of((IntPtr)7, "r", out bool a);
        Assert.Same(w, b.Of((IntPtr)7, "r", out bool again));
        Assert.True(a);
        Assert.False(again);
    }

    [Fact]
    public void Answered_asks_are_let_go_first_and_unanswered_ones_kept()
    {
        var b = Book(out var released, 4000, 100);
        var waiting = b.Of((IntPtr)1, "r1", out _);
        b.Asked(waiting, 1);
        b.Asked(waiting, 2);
        for (int i = 2; i <= 200; i++)
        {
            var w = b.Of((IntPtr)i, "r" + i, out _);
            b.Asked(w, i * 10); b.Asked(w, i * 10 + 1);
            w.Player = "p" + i; w.Team = "t" + i;
        }
        Assert.DoesNotContain(1, released);
        Assert.DoesNotContain(2, released);
        Assert.Contains(20, released);
        Assert.True(b.Asks <= 200, b.Asks.ToString());
        Assert.Equal(released.Count, released.Distinct().Count());
    }

    [Fact]
    public void A_name_dropped_from_the_book_lets_its_asks_go()
    {
        var b = Book(out var released, 10, 100000);
        for (int i = 1; i <= 11; i++) b.Asked(b.Of((IntPtr)i, "r" + i, out _), i);
        Assert.Contains(1, released);
        Assert.DoesNotContain(11, released);
        // its address may belong to another dot now: asked for afresh
        b.Of((IntPtr)1, "other", out bool isNew);
        Assert.True(isNew);
    }
}
