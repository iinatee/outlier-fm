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

    private static PointNames<int> Equal(int cap = 3000) => new(cap, 1500, _ => { }, (a, b) => (string)a == (string)b);

    [Fact]
    public void A_page_shown_again_asks_nothing_though_fm_made_new_records()
    {
        // 0.10.0 run: 25 tiles, 1,400 dots, new records at every visit, 17 to 23 ms a tile for the asks
        var b = Equal();
        int id = 1, asked = 0;
        for (int visit = 0; visit < 6; visit++)
            for (int i = 0; i < 1400; i++)
            {
                string player = "p" + i % 380;
                var w = b.Of((IntPtr)id++, player, out bool isNew, () => 1 + i % 380);
                if (isNew) { asked++; w.Player = player; }
                Assert.Equal(player, w.Player);
            }
        Assert.Equal(380, asked);
        Assert.True(b.Count <= 3000);
    }

    [Fact]
    public void Records_that_only_share_a_hash_stay_apart()
    {
        var b = Equal();
        var one = b.Of((IntPtr)1, "one", out _, () => 5);
        var two = b.Of((IntPtr)2, "two", out bool isNew, () => 5);
        Assert.True(isNew);
        Assert.NotSame(one, two);
    }

    [Fact]
    public void After_forgetting_an_equal_record_is_asked_about_again()
    {
        var b = Equal();
        var one = b.Of((IntPtr)1, "one", out _, () => 5);
        b.Forget();
        Assert.NotSame(one, b.Of((IntPtr)2, "one", out bool isNew, () => 5));
        Assert.True(isNew);
        Assert.Same(one, b.Of((IntPtr)1, "one", out _, () => 5));   // the drawn graph's own record keeps its entry
    }

    [Fact]
    public void One_player_read_for_ever_does_not_fill_the_book()
    {
        var b = Equal(100);
        for (int i = 1; i < 5000; i++) Assert.Equal(i > 1, !IsNew(b, i));
        Assert.True(b.Count <= 100, b.Count.ToString());
        static bool IsNew(PointNames<int> b, int i) { b.Of((IntPtr)i, "one", out bool n, () => 5); return n; }
    }
}
