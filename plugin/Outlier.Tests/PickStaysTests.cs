using System.Collections.Generic;
using System.Linq;
using R = Outlier.PickStaysRule;
using Xunit;

namespace Outlier.Tests;

public class PickStaysTests
{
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

    // The table as it stood, by number in FM's list, and who is who in the old and the new list
    private static List<int> Places(int[] was, string old, string now, out int found, bool fresh = true) => R.Places(was, old.Length, now.Length, (i, k) => old[i] == now[k], fresh, out found);

    [Fact]
    public void The_same_players_sent_anew_keep_every_row()
    {
        int[] was = { 2, 0, 3, 1 };
        Assert.Equal(was, Places(was, "abcd", "abcd", out int found)); Assert.Equal(4, found);
    }

    [Fact]
    public void Sent_in_another_order_each_row_keeps_its_player()
    {
        var to = Places(new[] { 2, 0, 3, 1 }, "abcd", "dabc", out _);                                // on the table: c a d b
        Assert.Equal("cadb", string.Concat(to.Select(k => "dabc"[k])));
    }

    [Fact]
    public void Who_was_clicked_may_look_another_and_keeps_his_row()
    {
        Assert.Equal(new[] { 2, 0, 3, 1 }, Places(new[] { 2, 0, 3, 1 }, "abcd", "abXd", out int found)); Assert.Equal(3, found);
        Assert.Equal("Xadb", string.Concat(Places(new[] { 2, 0, 3, 1 }, "abcd", "dabX", out _).Select(k => "dabX"[k])));
    }

    [Fact]
    public void One_who_is_gone_leaves_his_row_and_a_new_one_comes_last()
    {
        Assert.Equal("adb", string.Concat(Places(new[] { 2, 0, 3, 1 }, "abcd", "abd", out _).Select(k => "abd"[k])));
        Assert.Equal("cadbe", string.Concat(Places(new[] { 2, 0, 3, 1 }, "abcd", "abcde", out _).Select(k => "abcde"[k])));
    }

    [Fact]
    public void Another_list_is_sorted_by_FM()
    {
        Assert.Null(Places(new[] { 0, 1, 2, 3, 4, 5 }, "abcdef", "ab", out _));                      // a filter
        Assert.Null(Places(new[] { 0, 1, 2, 3, 4, 5 }, "abcdef", "abwxyz", out _));
        Assert.Null(Places(new int[0], "", "ab", out _)); Assert.Null(Places(new[] { 0 }, "a", "", out _));
        Assert.Null(Places(new[] { 0, 1 }, "abcd", "abcd", out _));                                   // not every row had its place
        Assert.Null(Places(new[] { 0, 0, 1, 2 }, "abcd", "abcd", out _)); Assert.Null(Places(new[] { 0, 1, 2, 9 }, "abcd", "abcd", out _));
    }

    [Fact]
    public void If_FM_makes_every_row_another_the_places_still_hold_right_after_the_click()
    {
        Assert.Equal(new[] { 2, 0, 3, 1 }, Places(new[] { 2, 0, 3, 1 }, "abcd", "ABCD", out int found)); Assert.Equal(0, found);
        Assert.Null(Places(new[] { 2, 0, 3, 1 }, "abcd", "ABCD", out _, fresh: false));
        Assert.Null(Places(new[] { 2, 0, 3, 1 }, "abcd", "ABCDE", out _));
    }

    [Fact]
    public void Every_row_is_there_once_whatever_comes()
    {
        var r = new System.Random(5);
        for (int t = 0; t < 2000; t++)
        {
            int n = r.Next(1, 30); var old = Enumerable.Range(0, n).OrderBy(_ => r.Next()).ToList(); var now = old.OrderBy(_ => r.Next()).ToList();
            if (r.Next(2) == 0 && now.Count > 1) now.RemoveAt(r.Next(now.Count)); if (r.Next(2) == 0) now.Insert(r.Next(now.Count + 1), 100);
            var was = Enumerable.Range(0, n).OrderBy(_ => r.Next()).ToArray();
            var to = R.Places(was, n, now.Count, (i, k) => old[i] == now[k], true, out _);
            if (to == null) continue;
            Assert.Equal(Enumerable.Range(0, now.Count), to.OrderBy(k => k));
            var stay = was.Select(i => old[i]).Where(now.Contains).ToList();
            Assert.Equal(stay, to.Select(k => now[k]).Where(old.Contains));                           // who stays keeps the order
        }
    }
}
