using System;
using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;
using static Outlier.AttributeGroups;

public class AttributeGroupsTests
{
    private static readonly string[] Four = { "Finishing", "Long Shots", "First Touch", "Crossing" };
    private static List<Rule> R(params string[] names) => names.Select(n => new Rule(n, Way.AtLeast, 15)).ToList();

    // the owner's example: 15 finishing, and any two of three others
    private static AttributeGroups His()
    {
        var g = new AttributeGroups(); g.Set(R(Four));
        foreach (string n in Four.Skip(1)) g.Put(n, 1);
        g.Needs(1, 2);
        return g;
    }
    private static Func<string, (double, double)> P(IReadOnlyList<string> names, params int[] v) => n => { int i = names.ToList().IndexOf(n); return (v[i], v[i]); };

    [Fact]
    public void The_owners_example()
    {
        var g = His();
        Assert.Equal(3, g.Match);                                                       // FM: three of the four
        Assert.Equal(new[] { "Finishing" }, g.ToRead().Select(r => r.Name));            // then only finishing is read
        Assert.Equal("Finishing 15+, and any 2 of Long Shots, First Touch, Crossing 15+", g.InWords());
        Assert.True(g.Fits(P(Four, 15, 16, 15, 3), End.Low));
        Assert.False(g.Fits(P(Four, 14, 16, 15, 17), End.Low));                          // three of four, without finishing
    }

    // every way a player can have or lack each attribute, every way of putting five attributes into groups: FM's count and then the groups
    // leave the same players as the groups by themselves
    [Fact]
    public void FMs_answer_and_what_is_taken_out_of_it_is_the_search_that_was_asked_for()
    {
        var names = new[] { "A", "B", "C", "D", "E" };
        int searches = 0;
        for (int way = 0; way < 243; way++)
            for (int n1 = 1; n1 <= 5; n1++)
                for (int n2 = 1; n2 <= 5; n2++)
                {
                    var g = new AttributeGroups(); g.Set(R(names));
                    int[] at = new int[5]; for (int i = 0, w = way; i < 5; i++, w /= 3) at[i] = w % 3;
                    if (n1 > Math.Max(1, at.Count(x => x == 1)) || n2 > Math.Max(1, at.Count(x => x == 2))) continue;
                    if (at.Contains(1)) { for (int i = 0; i < 5; i++) if (at[i] == 1) g.Put(names[i], 1); } else if (at.Contains(2)) continue;
                    if (at.Contains(2)) { Assert.True(g.More()); for (int i = 0; i < 5; i++) if (at[i] == 2) g.Put(names[i], 2); }
                    g.Needs(1, n1); g.Needs(2, n2); searches++;
                    for (int has = 0; has < 32; has++)
                    {
                        bool Has(int i) => (has >> i & 1) == 1;
                        int In(int k) => Enumerable.Range(0, 5).Count(i => at[i] == k && Has(i));
                        bool right = In(0) == at.Count(x => x == 0) && (!at.Contains(1) || In(1) >= n1) && (!at.Contains(2) || In(2) >= n2);
                        bool fm = Enumerable.Range(0, 5).Count(Has) >= g.Match;
                        var read = g.ToRead().Select(r => r.Name).ToHashSet();
                        bool ours = fm && g.Fits(n => read.Contains(n) ? (Has(Array.IndexOf(names, n)) ? (15, 15) : (1, 1)) : throw new Exception("read without asking"), End.Low);
                        Assert.Equal(right, ours);
                    }
                }
        Assert.True(searches > 400);
    }

    [Fact]
    public void All_must_and_one_group_of_all_are_left_to_FM()
    {
        var g = new AttributeGroups(); g.Set(R(Four));
        Assert.Equal(4, g.Match); Assert.Empty(g.ToRead());
        g.From(R(Four), 2);                                                             // FM's own "Match 2 / 4"
        Assert.Equal(2, g.Match); Assert.Equal(4, g.Count(1)); Assert.Empty(g.ToRead());
        g.From(R(Four), 4); Assert.Equal(4, g.Count(Must));
    }

    [Fact]
    public void New_attributes_are_a_must_and_gone_ones_are_forgotten()
    {
        var g = His();
        g.Set(R("Finishing", "Long Shots", "Pace"));
        Assert.Equal(Must, g.GroupOf("Pace")); Assert.Equal(1, g.GroupOf("Long Shots"));
        Assert.Equal(1, g.Need(1)); Assert.Equal(3, g.Match);                            // two of one can't be
        g.Set(R(Four)); Assert.Equal(Must, g.GroupOf("Crossing"));
    }

    [Fact]
    public void A_group_more_only_once_the_last_one_has_something()
    {
        var g = new AttributeGroups(); g.Set(R(Four));
        Assert.False(g.More());
        g.Put("Crossing", 2); Assert.Equal(Must, g.GroupOf("Crossing"));                 // there is no second one yet
        g.Put("Crossing", 1); Assert.True(g.More()); Assert.False(g.More());
        g.Put("First Touch", 2); Assert.True(g.More()); g.Put("Long Shots", 3); Assert.False(g.More());
        Assert.Equal(3, g.Any);
    }

    [Theory]
    [InlineData(nameof(Way.AtLeast), 15, 0, 15, true)]
    [InlineData(nameof(Way.AtLeast), 15, 0, 14, false)]
    [InlineData(nameof(Way.AtMost), 8, 0, 8, true)]
    [InlineData(nameof(Way.Between), 10, 12, 12, true)]
    [InlineData(nameof(Way.Between), 10, 12, 13, false)]
    [InlineData(nameof(Way.Is), 7, 0, 7, true)]
    [InlineData(nameof(Way.IsNot), 7, 0, 7, false)]
    public void Every_way_of_comparing(string how, int value, int to, int has, bool meets) => Assert.Equal(meets, Meets(new Rule("A", Enum.Parse<Way>(how), value, to), has, has, End.Low));

    [Fact]
    public void An_attribute_FM_says_nothing_of_is_not_met() => Assert.False(Meets(new Rule("A", Way.AtMost, 20), double.NaN, double.NaN, End.High));

    [Fact]
    public void Which_end_of_a_range_FM_goes_by_shows_in_its_answer()
    {
        var g = His();                                                                   // three of four
        Func<string, (double, double)> known = P(Four, 15, 15, 15, 1), ranged = n => n == "Crossing" ? (1, 1) : (12, 16), middle = n => n == "Crossing" ? (1, 1) : (14, 16);
        Assert.Equal(End.Low, g.Reading(new[] { known }));
        Assert.Equal(End.Middle, g.Reading(new[] { known, middle }));
        Assert.Equal(End.High, g.Reading(new[] { known, middle, ranged }));
        Assert.Null(g.Reading(new[] { P(Four, 1, 1, 15, 15) }));                         // FM counts in another way: nobody is taken out
    }

    [Fact]
    public void Kept_groups_come_back_for_the_same_search_only()
    {
        var g = His(); g.More(); string kept = g.Keep();
        var back = new AttributeGroups();
        Assert.True(back.Take(R(Four), 3, kept)); Assert.Equal(g.InWords(), back.InWords()); Assert.Equal(2, back.Any);
        Assert.False(back.Take(R("Finishing", "Pace", "Stamina"), 2, kept)); Assert.Equal(3, back.Count(1));
        Assert.False(back.Take(R(Four), 2, kept)); Assert.Equal(2, back.Match);          // FM asks for another number: FM's search as it is
        foreach (string bad in new[] { null, "", "x|1,1,1|", "1|2|", "1|2,0,0|Crossing=9", "9|1,1,1|" }) Assert.False(back.Take(R(Four), 4, bad));
        Assert.Equal(4, back.Count(Must));
        Assert.Equal(Mark(R("A", "B"), 1), Mark(R("B", "A"), 1)); Assert.NotEqual(Mark(R("A", "B"), 1), Mark(R("A", "B"), 2));
    }

    [Fact]
    public void In_words()
    {
        var g = new AttributeGroups(); Assert.Equal("", g.InWords());
        g.Set(new[] { new Rule("Pace", Way.AtLeast, 14), new Rule("Flair", Way.AtMost, 8), new Rule("Vision", Way.Between, 10, 12) });
        Assert.Equal("Pace 14+, Flair 8 or less, Vision 10 to 12", g.InWords());
        g.Put("Flair", 1); Assert.Equal("Pace 14+, Vision 10 to 12, and Flair 8 or less", g.InWords());
        g.Put("Vision", 1); Assert.Equal("Pace 14+, and any 1 of Flair 8 or less, Vision 10 to 12", g.InWords());
    }
}
