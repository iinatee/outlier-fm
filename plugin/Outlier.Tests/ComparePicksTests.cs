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

    // Its list is open and nothing in it has been pressed, or it was put away like that: it is what it was
    [Fact]
    public void While_its_list_is_open_and_after_it_was_put_away_it_is_what_it_was()
    {
        var p = new ComparePicks();
        p.Said(8, Most); p.Opens(8, Most); p.Said(8, Least);
        Assert.Equal(Most, p.Want(8, null, Between, true)); Assert.Null(p.Want(8, false, Between));
        p.Shut(8); Assert.Equal(Most, p.Want(8, false, Between));
    }

    // "Wage" in the runs of 0.58.3 to 0.59.0: FM's box falls back to the first line of its list, and FM says that word from then on
    [Fact]
    public void The_first_line_of_the_list_takes_nothing_s_place()
    {
        var p = new ComparePicks();
        p.Said(8, Most); Assert.False(p.Said(8, Least)); Assert.Equal(Most, p.Want(8, false, Between)); Assert.Equal(Most, p.Kept(8));
        p.Said(9, Between); p.Said(9, Least); Assert.Equal(Between, p.Want(9, null, Between));
        p.Opens(8, Most); p.Chose(8, Between); Assert.False(p.Said(8, Least)); Assert.Equal(Between, p.Chosen(8));      // nor that of a choice
        p.Said(7, Least); p.Said(7, Most); Assert.Equal(Most, p.Want(7, false, Between));                               // any other word is FM's own
        p.Opens(8, Between); Assert.True(p.Chose(8, Least)); Assert.Equal(Least, p.Want(8, false, Between));            // and it can be chosen
    }

    [Fact]
    public void Another_list_has_another_first_line()
    {
        var p = new ComparePicks();
        p.Said(3, "Is Not"); p.Said(3, "Is"); Assert.Equal("Is", p.Want(3, null, null));
        p.Lines(new[] { "Is", "Is Not" }); p.Lines(System.Array.Empty<string>());
        p.Said(4, "Is Not"); p.Said(4, "Is"); Assert.Equal("Is Not", p.Want(4, null, null));
    }

    [Fact]
    public void The_page_opened_again_knows_what_was_applied()
    {
        var p = new ComparePicks();
        p.Was(8, Most); p.Was(7, Least); p.Was(9, Least);
        Assert.Null(p.Want(8, false, Between));                   // not before FM has said anything
        p.Said(8, Least); p.Said(7, Least); p.Said(9, Between);
        Assert.Equal(Most, p.Want(8, false, Between)); Assert.Equal(Least, p.Want(7, false, Between)); Assert.Equal(Between, p.Want(9, true, Between));
    }

    // Another search: for a moment FM may still say what the old one had, so its last word counts
    [Fact]
    public void Of_a_search_just_loaded_the_last_word_counts()
    {
        var p = new ComparePicks { Loaded = true };
        p.Said(8, Most); p.Said(8, Least); Assert.Equal(Least, p.Want(8, false, Between));
        p.Loaded = false; p.Said(8, Most); p.Said(8, Least); Assert.Equal(Most, p.Want(8, false, Between));
    }

    private static ComparePicks Numbered() { var p = new ComparePicks(); p.Id(Least, 4); p.Id(Most, 5); p.Id(Between, 6); return p; }

    // FM's number says it where its word doesn't, once it was right for two that differ
    [Fact]
    public void FMs_number_counts_once_it_is_proven()
    {
        var p = Numbered();
        p.Said(7, Least); p.Op(7, 4, true); p.Said(9, Most); p.Op(9, 4, false);
        Assert.False(p.Proven); Assert.Equal(Most, p.Want(9, false, Between));      // one that is right is no proof
        p.Said(8, Most); p.Op(8, 5, false);
        Assert.True(p.Proven); Assert.Equal(Least, p.Want(9, false, Between)); Assert.Equal(Most, p.Want(8, false, Between));
        Assert.Equal(Between, p.Want(9, true, Between));          // never against its values
        p.Opens(7, Least); p.Chose(7, Between); Assert.Equal(Between, p.Want(7, null, Between));
        p.Op(7, 4, false); Assert.Equal(Between, p.Want(7, null, Between));      // the game may not have done it yet
        p.Op(7, 6, true); Assert.Equal(Between, p.Want(7, null, Between));
        p.Clear(); Assert.True(p.Proven); p.Said(1, Least); p.Op(1, 5, false); Assert.Equal(Most, p.Want(1, null, Between)); p.Op(1, null, true); p.Op(1, 99, true); Assert.Equal(Least, p.Want(1, null, Between));
    }

    [Fact]
    public void A_number_that_was_wrong_for_a_choice_says_nothing()
    {
        var p = Numbered();
        p.Said(7, Least); p.Op(7, 4, true); p.Said(8, Most); p.Op(8, 5, true); Assert.True(p.Proven);
        p.Chose(7, Between); p.Op(7, 4, true);
        Assert.False(p.Proven); Assert.Equal(Between, p.Want(7, null, Between)); p.Op(7, 6, true); Assert.False(p.Proven);
    }

    [Fact]
    public void A_number_with_two_words_says_nothing()
    {
        var p = Numbered(); p.Id("is at least", 4); Assert.Equal(4, p.IdOf(Least)); p.Id("Is After", 4); p.Id("", 5); Assert.Null(p.IdOf(Least)); Assert.Equal(5, p.IdOf(Most));
        p.Said(7, Least); p.Op(7, 4, true); p.Said(8, Most); p.Op(8, 5, true); Assert.False(p.Proven);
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
