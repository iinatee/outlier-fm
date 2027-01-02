using Xunit;

namespace Outlier.Tests;

public class ComparePicksTests
{
    private const string Least = "Is At Least", Most = "Is At Most", Between = "Is Between";

    // Pace in the run of 0.58.3: FM goes on saying the word from before the choice
    [Fact]
    public void A_choice_stays_while_FM_says_what_was_there_before()
    {
        var p = new ComparePicks();
        Assert.False(p.Said(7, Least)); Assert.Equal(Least, p.Want(7, false, Between));
        p.Opens(7, Least);
        Assert.True(p.Chose(7, Between));
        for (int i = 0; i < 3; i++) { Assert.False(p.Said(7, Least)); Assert.Equal(Between, p.Want(7, true, Between)); }
        Assert.Equal(Between, p.Want(7, null, Between));          // its values aren't there yet
    }

    // Chosen twice: each of the words from before the last choice is an old one
    [Fact]
    public void Every_word_from_before_is_an_old_one()
    {
        var p = new ComparePicks();
        p.Said(7, Least); p.Opens(7, Least); p.Chose(7, Between); p.Opens(7, Between); p.Chose(7, Most);
        Assert.False(p.Said(7, Least)); Assert.False(p.Said(7, Between)); Assert.False(p.Said(7, Most));
        Assert.Equal(Most, p.Chosen(7)); Assert.Equal(Most, p.Want(7, false, Between));
    }

    [Fact]
    public void A_word_FM_never_said_before_is_news()
    {
        var p = new ComparePicks();
        p.Said(7, Least); p.Opens(7, Least); p.Chose(7, Between);
        Assert.True(p.Said(7, Most));
        Assert.Null(p.Chosen(7)); Assert.Equal(Most, p.Want(7, false, Between));
    }

    // Two values are "Is Between" and one value isn't: FM does tell that at once
    [Fact]
    public void Its_values_come_before_a_choice()
    {
        var p = new ComparePicks();
        p.Said(7, Least); p.Opens(7, Least); p.Chose(7, Between);
        Assert.NotEqual(Between, p.Want(7, false, Between));
        p.Chose(7, Most);
        Assert.Equal(Between, p.Want(7, true, Between));
    }

    // Opened and nothing heard of a choice: FM's word may be an old one, so what stands in the box isn't touched, but for two values
    [Fact]
    public void After_its_list_was_open_FMs_word_alone_is_not_enough()
    {
        var p = new ComparePicks();
        p.Said(7, Least); p.Opens(7, Least); p.Said(7, Least);
        Assert.Null(p.Want(7, false, Between)); Assert.Null(p.Want(7, null, Between)); Assert.Equal(Between, p.Want(7, true, Between));
    }

    // "Wage" added in the row that was "Transfer Value", Is At Most
    [Fact]
    public void One_nobody_has_touched_has_FMs_word()
    {
        var p = new ComparePicks();
        p.Said(7, Most); p.Opens(7, Least); p.Chose(7, Most); p.Said(8, Least);
        Assert.Equal(Least, p.Want(8, false, Between)); Assert.Equal(Most, p.Want(7, false, Between)); Assert.Null(p.Want(9, false, Between));
    }

    [Fact]
    public void One_that_is_gone_is_forgotten()
    {
        var p = new ComparePicks();
        p.Said(7, Least); p.Chose(7, Between); p.Said(8, Least); p.Chose(8, Most); Assert.Equal(2, p.Count);
        p.Keep(new[] { 8 }); Assert.Equal(1, p.Count);
        p.Said(7, Least); Assert.Equal(Least, p.Want(7, false, Between)); Assert.Equal(Most, p.Want(8, false, Between));
        p.Clear(); Assert.Equal(0, p.Count); Assert.Null(p.Want(8, false, Between));
    }

    [Fact]
    public void The_same_choice_again_is_no_other_and_nothing_is_none()
    {
        var p = new ComparePicks();
        p.Said(7, Least);
        Assert.False(p.Chose(7, "is at least ")); Assert.False(p.Chose(7, "")); Assert.False(p.Chose(7, null)); Assert.False(p.Said(7, null));
        Assert.True(p.Chose(7, Between)); Assert.False(p.Chose(7, Between)); Assert.Equal(Between, p.Chosen(7));
    }

    // Without a word for it in the list nothing can be told from the values
    [Fact]
    public void No_word_for_two_values_says_nothing_against_a_choice()
    {
        var p = new ComparePicks();
        p.Said(7, "Is"); p.Opens(7, "Is"); p.Chose(7, "Is Not");
        Assert.Equal("Is Not", p.Want(7, true, null)); Assert.Equal("Is Not", p.Want(7, false, null)); Assert.Equal("Is Not", p.Want(7, null, null));
    }
}
