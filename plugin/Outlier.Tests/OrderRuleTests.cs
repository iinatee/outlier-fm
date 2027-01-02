using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Outlier.Tests;

// Which entry of one of FM's actions a decision takes (OrderRule.cs). The entries are those FM showed in the run of 0.59.0
public class OrderRuleTests
{
    private static NxgnItem Leaf(string text, uint does = 7, bool off = false) => new() { Text = text, Event = does, Off = off };
    private static NxgnItem Opens(string text, params NxgnItem[] under) { var i = new NxgnItem { Text = text }; i.Under.AddRange(under); return i; }
    private static List<NxgnItem> L(params NxgnItem[] l) => l.ToList();
    private static NxgnItem[] Lengths() => new[] { Leaf("Indefinitely"), Leaf("1 Month"), Leaf("3 Months"), Leaf("6 Months"), Leaf("1 Year") };

    // The fault of 0.59.0: the entry opens a list and does nothing of its own, so a press on it sent nothing. Taken is the first of what it opens, which has no end
    [Fact]
    public void What_opens_a_list_is_taken_by_the_first_in_it()
    {
        Assert.Equal("Indefinitely", OrderRule.Pick(L(Opens("Add To Shortlist", Lengths()))).Text);
        // on a parent that had a number all the same the list counts, as FM makes a drop-down of it
        var odd = Opens("Add To Shortlist", Lengths()); odd.Event = 9; Assert.Equal("Indefinitely", OrderRule.Pick(L(odd)).Text);
    }

    [Fact]
    public void A_plain_entry_is_taken_itself() => Assert.Equal("Cancel Scouting", OrderRule.Pick(L(Leaf("Cancel Scouting"), Leaf("Other"))).Text);

    [Fact]
    public void What_is_off_is_passed_over()
    {
        Assert.Equal("1 Month", OrderRule.Pick(L(Opens("Add To Shortlist", Leaf("Indefinitely", 7, true), Leaf("1 Month")))).Text);
        var shut = Opens("Add To Shortlist", Lengths()); shut.Off = true; Assert.Null(OrderRule.Pick(L(shut))); Assert.Null(OrderRule.Pick(L())); Assert.Null(OrderRule.Pick(L(Leaf("Nothing", 0))));
    }

    // With more than one shortlist: the one that is open in FM, else the first
    [Fact]
    public void Of_several_shortlists_it_is_the_open_one()
    {
        var l = L(Opens("Add To Shortlist", Opens("Main", Lengths()), Opens("NXGN 2037", Lengths().Skip(1).ToArray())));
        Assert.Equal("1 Month", OrderRule.Pick(l, "nxgn 2037").Text); Assert.Equal("Indefinitely", OrderRule.Pick(l).Text); Assert.Equal("Indefinitely", OrderRule.Pick(l, "Gone").Text); Assert.True(OrderRule.Asks(l)); Assert.False(OrderRule.Asks(L(Opens("Add To Shortlist", Lengths()))));
        // or the lists are the entries themselves
        l = L(Leaf("Main"), Leaf("Youth")); Assert.Equal("Youth", OrderRule.Pick(l, "Youth").Text); Assert.Equal("Main", OrderRule.Pick(l, "").Text); Assert.True(OrderRule.Asks(l));
    }

    // A shortlist that was chosen by name: its own entry, wherever it stands in FM's list. Without one it is never another list's (FmOrder opens the chosen one first)
    [Fact]
    public void A_chosen_shortlist_is_taken_by_its_name_or_not_at_all()
    {
        var l = L(Opens("Add To Shortlist", Opens("Main", Lengths()), Opens("Loan Targets", Lengths().Skip(1).ToArray()))); Assert.Equal("1 Month", OrderRule.Named(l, " loan targets").Text); Assert.Null(OrderRule.Named(l, "Gone")); Assert.Null(OrderRule.Named(l, ""));
        Assert.Null(OrderRule.Named(L(Opens("Add To Shortlist", Lengths())), "Loan Targets")); Assert.Equal("Youth", OrderRule.Named(L(Leaf("Main"), Leaf("Youth")), "Youth").Text); Assert.Null(OrderRule.Named(L(Leaf("Main"), Leaf("Youth", 7, true)), "Youth"));
    }

    // FM's entries without a shortlist's name are for the one that is open: they are only for the chosen one once that is open. Several, and none of that name: never the first of them
    [Fact]
    public void Nothing_is_sent_for_another_shortlist_than_the_chosen_one()
    {
        var lengths = L(Opens("Add To Shortlist", Lengths())); Assert.Null(OrderRule.Chosen(lengths, "Loan Targets", false)); Assert.Equal("Indefinitely", OrderRule.Chosen(lengths, "Loan Targets", true).Text); Assert.Equal("Remove From Shortlist", OrderRule.Chosen(L(Leaf("Remove From Shortlist")), "Loan Targets", true).Text);
        var named = L(Opens("Add To Shortlist", Opens("Main", Lengths()), Opens("Loan Targets (3)", Lengths()))); Assert.Null(OrderRule.Chosen(named, "Loan Targets", true)); Assert.Null(OrderRule.Chosen(L(Leaf("Main"), Leaf("Youth")), "Loan Targets", true)); Assert.Equal("Indefinitely", OrderRule.Chosen(named, "Main", false).Text);
    }

    // Did they get there: by how many there are on the list, which FM says of every list
    [Fact]
    public void A_list_that_has_grown_has_taken_them()
    {
        Assert.Equal(3, OrderRule.Moved(24, 27, false)); Assert.Equal(0, OrderRule.Moved(24, 24, false)); Assert.Equal(2, OrderRule.Moved(24, 22, true)); Assert.Equal(-1, OrderRule.Moved(-1, 22, true)); Assert.Equal(-1, OrderRule.Moved(3, -1, false)); Assert.Equal(0, OrderRule.Moved(3, 2, false));
    }

    // FM tells an entry bit by bit: until its words, and what it does or opens, are there it isn't pressed
    [Fact]
    public void It_waits_until_all_of_it_has_been_told()
    {
        Assert.True(OrderRule.Comes(L())); Assert.True(OrderRule.Comes(L(new NxgnItem()))); Assert.True(OrderRule.Comes(L(new NxgnItem { Text = "Add To Shortlist" }))); Assert.True(OrderRule.Comes(L(Opens("Add To Shortlist", Leaf("Indefinitely"), new NxgnItem()))));
        Assert.False(OrderRule.Comes(L(Opens("Add To Shortlist", Lengths())))); Assert.False(OrderRule.Comes(L(new NxgnItem { Text = "Shut", Off = true })));
    }
}
