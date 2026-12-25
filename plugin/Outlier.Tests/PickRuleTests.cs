using System.Linq;
using Xunit;

namespace Outlier.Tests;

// Picking a player for a position: which figures a role is judged by, and when FM's Confirm may be pressed
public class PickRuleTests
{
    [Theory]
    [InlineData(41, true, "AM", "SS")]     // Second Striker
    [InlineData(19, true, "ST", "POA")]
    [InlineData(24, true, "CB", "BPD")]
    [InlineData(12, true, "GK", "GK")]
    [InlineData(41, false, "AM", "AM")]    // without the ball the position decides: the same bit is another role there
    [InlineData(62, true, "CM", "CM")]     // one FM may add
    [InlineData(0, true, "ST", "ST")]      // a goalkeeper's role is asked of no striker
    public void The_role_picks_the_figures(int bit, bool with, string position, string set) => Assert.Equal(set, PickRule.Set(1L << bit, with, position));

    [Fact]
    public void No_role_is_the_position() { Assert.Equal("DM", PickRule.Set(0, true, "DM")); Assert.Equal("DM", PickRule.Set(double.NaN, true, "DM")); Assert.Equal("DM", PickRule.Set(3, true, "DM")); }

    [Fact]
    public void Every_role_with_the_ball_that_FM_names_has_figures_and_shares()
    {
        for (int bit = 0; bit < 62; bit++)
        {
            string set = PickRule.Set(1L << bit, true, "ST");
            Assert.NotNull(ScoreRule.Share(set)); Assert.Equal(100, ScoreRule.Share(set).Sum());
        }
    }

    [Fact]
    public void Eight_different_figures_each()
    {
        Assert.Equal(ScoreRule.Sets.OrderBy(s => s), PickRule.Sets.OrderBy(s => s));
        foreach (var s in PickRule.Sets)
        {
            var m = PickRule.Measures(s); Assert.Equal(8, m.Distinct().Count()); Assert.Equal(8, m.Length);
            Assert.All(m, i => Assert.True(ScoreRule.Asked(i, s == "GK" ? 1 : 16), $"{s}: {ScoreRule.Raws[i].Key}"));
        }
    }

    [Fact]
    public void Confirm_is_found_by_its_word_alone()
    {
        Assert.Equal(1, PickRule.Confirm(new[] { "Ask again", "Confirm" })); Assert.Equal(0, PickRule.Confirm(new[] { "confirm " }));
        Assert.Equal(-1, PickRule.Confirm(new[] { "Clear Selection" }));          // what FM offers for the player who is there already: it empties the place
        Assert.Equal(-1, PickRule.Confirm(new[] { "Yes", "No" })); Assert.Equal(-1, PickRule.Confirm(new string[0]));
    }

    [Theory]
    [InlineData("NewsResponseOptionalButtons", true)]
    [InlineData("NewsResponseRequiredActions", true)]
    [InlineData("NewsResponseAdviceActions", true)]
    [InlineData("SIButton", false)]          // the button round the whole panel
    [InlineData("SenderFrame", false)]
    [InlineData(null, false)]
    public void Only_FMs_answers_count(string name, bool yes) => Assert.Equal(yes, PickRule.Answers(name));

    [Theory]
    [InlineData("GK", 0)]
    [InlineData("D (C)", 1)]
    [InlineData("WB (L)", 1)]
    [InlineData("DM", 2)]
    [InlineData("M (C)", 2)]
    [InlineData("AM (R)", 3)]
    [InlineData("ST (C)", 4)]
    [InlineData("S3", -1)]
    [InlineData("Pick", -1)]
    [InlineData("", -1)]
    [InlineData(null, -1)]
    public void A_place_has_its_positions_colour(string said, int line) => Assert.Equal(line, PickRule.Line(said));

    [Fact]
    public void The_colours_differ() => Assert.Equal(5, PickRule.Colours.Distinct().Count());

    [Fact]
    public void Confirm_waits_for_the_player_whose_Pick_it_was()
    {
        Assert.Equal(PickRule.Do.Wait, PickRule.Next(false, true, true, 0.5f, 0.5f));       // FM still has the last one
        Assert.Equal(PickRule.Do.Wait, PickRule.Next(true, false, true, 0.5f, 0.5f));       // its words are still about the last one
        Assert.Equal(PickRule.Do.Wait, PickRule.Next(true, true, true, 0.5f, 0.02f));       // it is still changing
        Assert.Equal(PickRule.Do.Confirm, PickRule.Next(true, true, true, 0.5f, 0.2f));
        Assert.Equal(PickRule.Do.Leave, PickRule.Next(false, true, true, 2.1f, 1f));        // never another
        Assert.Equal(PickRule.Do.Leave, PickRule.Next(true, true, false, 2.1f, 1f));
    }

    [Fact]
    public void Whose_words_they_are()
    {
        Assert.True(PickRule.Names("You have selected Ismaila Sarr.", "Ismaila Sarr")); Assert.True(PickRule.Names("You have selected Sarr.", "Ismaila Sarr"));
        Assert.False(PickRule.Names("You have selected Yeremy Pino.", "Ismaila Sarr")); Assert.False(PickRule.Names("", "Sarr")); Assert.False(PickRule.Names("You", ""));
    }

    [Fact]
    public void After_Confirm()
    {
        Assert.Equal(PickRule.After.Wait, PickRule.Then(0, 0.2f)); Assert.Equal(PickRule.After.Close, PickRule.Then(0, 0.7f)); Assert.Equal(PickRule.After.Stay, PickRule.Then(2, 0.7f));
    }
}
