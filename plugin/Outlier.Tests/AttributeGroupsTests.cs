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

    private static List<Says> Said(IEnumerable<Rule> rules) => rules.Select(r => new Says(r.Name, r.How, r.Value, r.To, r.On)).ToList();

    [Fact]
    public void Kept_groups_come_back_for_the_same_search_only()
    {
        var g = His(); g.More();
        var back = Read(g.Keep());
        Assert.Equal(g.InWords(), back.InWords()); Assert.Equal(2, back.Any); Assert.Equal(g.Keep(), back.Keep());
        var fm = Said(R(Four)); fm.Reverse();                                            // in another order
        Assert.True(back.Same(fm, 3)); Assert.True(back.Same(fm, null));
        Assert.False(back.Same(fm, 2));                                                  // FM asks for another number: FM's search as it is
        Assert.False(back.Same(Said(R("Finishing", "Long Shots", "First Touch")), 3)); Assert.False(back.Same(Said(R("Finishing", "Long Shots", "First Touch", "Pace")), 3));
        fm[0] = fm[0] with { Value = 14 }; Assert.False(back.Same(fm, 3));
        fm[0] = fm[0] with { Value = null, How = null, On = null }; Assert.True(back.Same(fm, 3));      // what FM hasn't said is no reason against it
        fm[0] = fm[0] with { How = Way.AtMost }; Assert.False(back.Same(fm, 3));
        fm[0] = fm[0] with { How = Way.AtLeast, On = false }; Assert.False(back.Same(fm, 3));
        foreach (string bad in new[] { null, "", "x|1|1,1,1|", "1|2|0,0,0", "1|1|0,0,0|Crossing:0:15:0:1:2", "3|1|0,0,0|Crossing:0:15:0:1:0", "0|1|0,0,0|", "1|1|0,0|Crossing:0:15:0:1:0", "1|1|0,0,0|Crossing:0:x:0:1:0" }) Assert.Null(Read(bad));
    }

    [Fact]
    public void An_attribute_whose_box_is_off_keeps_its_place_and_doesnt_count()
    {
        var g = His(); var off = R(Four); off[3] = off[3] with { On = false }; g.Set(off);
        Assert.Equal(1, g.GroupOf("Crossing")); Assert.Equal(2, g.Count(1)); Assert.Equal(3, g.Match); Assert.Equal("Finishing 15+, and Long Shots, First Touch 15+", g.InWords());
        off[2] = off[2] with { On = false }; g.Set(off); Assert.Equal(2, g.Match); Assert.Equal(3, g.Rows(1).Count());
        g.Set(R(Four)); Assert.Equal("Finishing 15+, and any 2 of Long Shots, First Touch, Crossing 15+", g.InWords());
    }

    [Fact]
    public void What_stands_below_each_other()
    {
        var g = new AttributeGroups(); Assert.Empty(g.Order());
        g.Set(R(Four)); Assert.Equal(new[] { (0, -1), (0, 0), (0, 1), (0, 2), (0, 3) }, g.Order());
        g.Put("Long Shots", 1); g.Put("Crossing", 1); Assert.Equal(new[] { (0, -1), (0, 0), (0, 2), (1, -1), (1, 1), (1, 3) }, g.Order());
        g.Put("Finishing", 1); g.Put("First Touch", 1); Assert.Equal((1, -1), g.Order()[0]);           // nothing is a must
        g.More(); Assert.Equal((2, -1), g.Order()[^1]);                                               // empty, and there to be filled
        Assert.False(g.Close(1)); Assert.True(g.Close(2)); Assert.Equal(1, g.Any); Assert.False(g.Close(1));
        g.More(); foreach (string n in Four) g.Put(n, 2); g.Needs(2, 3); Assert.True(g.Close(1)); Assert.Equal(4, g.Count(1)); Assert.Equal(3, g.Need(1));
    }

    [Theory]
    [InlineData("Is At Least", nameof(Way.AtLeast))]
    [InlineData("Is At Most", nameof(Way.AtMost))]
    [InlineData("Is Between", nameof(Way.Between))]
    [InlineData("Is", nameof(Way.Is))]
    [InlineData("Is Not", nameof(Way.IsNot))]
    [InlineData("Ist mindestens", nameof(Way.Unknown))]
    [InlineData("Is Greater Than", nameof(Way.Unknown))]
    [InlineData("Is Not More Than", nameof(Way.Unknown))]
    [InlineData("", nameof(Way.Unknown))]
    public void FMs_words_for_a_comparison(string words, string how) => Assert.Equal(Enum.Parse<Way>(how), HowOf(words));

    [Fact]
    public void A_comparison_that_isnt_known_takes_nobody_out()
    {
        var g = His(); var r = R(Four); r[0] = r[0] with { How = Way.Unknown }; g.Set(r);
        Assert.Null(g.Reading(new[] { P(Four, 15, 15, 15, 15) })); Assert.Equal("Finishing (15), and any 2 of Long Shots, First Touch, Crossing 15+", g.InWords());
    }

    [Fact]
    public void FMs_match()
    {
        Assert.Equal((2, 4), MatchOf("Match 2 / 4")); Assert.Equal((12, 0), MatchOf("12")); Assert.Null(MatchOf("All")); Assert.Null(MatchOf(null));
    }

    [Fact]
    public void Every_attribute_of_FMs_page_can_be_asked_for()
    {
        // as they stand on Edit Search (his picture of 0.55.0)
        string page = "Crossing|Dribbling|Finishing|First Touch|Heading|Long Shots|Marking|Passing|Tackling|Technique|Aggression|Anticipation|Bravery|Composure|Concentration|Decisions|Determination|Flair|Leadership|Off The Ball|Positioning|Teamwork|Vision|Work Rate|Acceleration|Agility|Balance|Jumping Reach|Natural Fitness|Pace|Stamina|Strength|Corners|Free Kick Taking|Long Throws|Penalty Taking|Aerial Reach|Command Of Area|Communication|Eccentricity|Handling|Kicking|One On Ones|Punching (Tendency)|Reflexes|Rushing Out (Tendency)|Throwing";
        var asks = page.Split('|').Select(n => Ask(n)).ToList();
        Assert.DoesNotContain(null, asks); Assert.Equal(47, asks.Distinct().Count());
        // the same names as the columns of every list of players have for them
        var columns = PlayerCols.All.Where(c => c.As == ColAs.Attribute).Select(c => c.Path).ToHashSet();
        Assert.Empty(asks.Where(a => !columns.Contains(a)));
        Assert.Null(Ask("Coaching (Attacking)")); Assert.Null(Ask("Abschluss")); Assert.Null(Ask(null));
    }

    [Fact]
    public void Only_what_FM_can_t_say_itself_is_kept()
    {
        var g = new AttributeGroups(); g.Set(R(Four)); Assert.True(g.Plain);
        g.From(R(Four), 2); Assert.True(g.Plain);
        Assert.False(His().Plain);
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

    [Fact]
    public void One_end_of_a_range_is_enough_where_it_says_all()
    {
        Rule least = new("Pace", Way.AtLeast, 14), most = new("Flair", Way.AtMost, 8), between = new("Vision", Way.Between, 10, 12);
        Assert.True(LowFirst(least)); Assert.False(LowFirst(most)); Assert.True(LowFirst(between));
        Assert.True(Enough(least, 14)); Assert.False(Enough(least, 13)); Assert.True(Enough(most, 8)); Assert.False(Enough(most, 9)); Assert.False(Enough(between, 11)); Assert.False(Enough(least, double.NaN));
    }

    [Fact]
    public void Judged_for_many_players_as_for_one()
    {
        // every search of up to five attributes in up to three groups, and players with ranges: as counted by hand
        var rnd = new Random(3); string[] names = { "Pace", "Vision", "Flair", "Stamina", "Passing" };
        for (int t = 0; t < 400; t++)
        {
            var g = new AttributeGroups(); int n = rnd.Next(1, 6); g.Set(names.Take(n).Select(x => new Rule(x, Way.AtLeast, rnd.Next(10, 16), 0, rnd.Next(6) > 0)));
            for (int i = 0; i < n; i++) { if (rnd.Next(4) == 0) g.More(); g.Put(names[i], rnd.Next(0, g.Any + 1)); }
            for (int k = 1; k <= g.Any; k++) g.Needs(k, rnd.Next(1, 4));
            var test = new Test(g, x => Array.IndexOf(names, x));
            for (int j = 0; j < 30; j++)
            {
                var low = new double[5]; var high = new double[5]; for (int i = 0; i < 5; i++) { low[i] = rnd.Next(8, 19); high[i] = low[i] + rnd.Next(0, 3); }
                foreach (var end in new[] { End.Low, End.Middle, End.High })
                {
                    bool Has(Rule r) { int i = Array.IndexOf(names, r.Name); return Meets(r, low[i], high[i], end); }
                    if (g.Rules.Count(r => r.On && Has(r)) < g.Match) continue;      // not in FM's answer
                    bool right = Enumerable.Range(0, 4).All(k => g.Of(k).Count(Has) >= g.Need(k));
                    Assert.Equal(right, test.Fits(low, high, end)); Assert.Equal(right, g.Fits(x => { int i = Array.IndexOf(names, x); return (low[i], high[i]); }, end));
                    if (test.Sure(low, high) is { } sure) Assert.Equal(sure, right);
                }
            }
        }
    }

    [Theory]
    [InlineData("Match -2 / 0", -2, 0)]
    [InlineData("-1 / 1", -1, 1)]
    [InlineData("\u22121 / 1", -1, 1)]
    [InlineData("0 / 2", 0, 2)]
    [InlineData("12-16", 12, 16)]
    [InlineData("12 - 16", 12, 16)]
    public void A_number_of_FMs_under_nothing_is_seen_as_one(string words, int need, int of) => Assert.Equal((need, of), MatchOf(words));

    [Theory]
    [InlineData(-2, 0, false, null)]      // nothing to match
    [InlineData(-1, 1, true, 1)]          // the first attribute after all were taken away
    [InlineData(-1, 3, true, 3)]          // several at once: all of them, as FM has it for a new search
    [InlineData(0, 2, false, 1)]          // "2 / 4" with two taken away
    [InlineData(1, 3, false, null)]
    [InlineData(3, 4, true, null)]
    public void FM_is_never_asked_for_none_of_the_attributes(int need, int of, bool fromNone, int? want) => Assert.Equal(want, Mended(need, of, fromNone));

    [Fact]
    public void Every_attribute_FM_offers_is_known_and_its_headings_are_not()
    {
        // as they stand on Edit Search (the picture of 0.56.0)
        foreach (string n in ("Crossing|Dribbling|Finishing|First Touch|Heading|Long Shots|Marking|Passing|Tackling|Technique|Aggression|Anticipation|Bravery|Composure|Concentration|Decisions|Determination|Flair|Leadership|Off The Ball|Positioning|Teamwork|Vision|Work Rate|"
            + "Acceleration|Agility|Balance|Jumping Reach|Natural Fitness|Pace|Stamina|Strength|Corners|Free Kick Taking|Long Throws|Penalty Taking|Aerial Reach|Command Of Area|Communication|Eccentricity|Handling|Kicking|One On Ones|Punching (Tendency)|Reflexes|Rushing Out (Tendency)|Throwing").Split('|'))
            Assert.NotNull(Ask(n));
        foreach (string n in new[] { "Technical", "Mental", "Physical", "Goalkeeping", "Set Pieces" }) Assert.Null(Ask(n));
    }

    [Fact]
    public void One_that_cant_be_read_counts_as_met()
    {
        var g = new AttributeGroups(); g.Set(new[] { new Rule("Pace", Way.AtLeast, 15), new Rule("Sprinting", Way.AtLeast, 15) });
        var test = new Test(g, n => n == "Pace" ? 0 : -1);
        g.Put("Sprinting", 1); g.More(); g.Put("Pace", 2);        // one of one, twice: FM's answer is right as it is
        Assert.Empty(g.ToRead()); Assert.True(test.Fits(new double[] { 3 }, new double[] { 3 }, End.Low));
        g.Set(new[] { new Rule("Pace", Way.AtLeast, 15), new Rule("Sprinting", Way.AtLeast, 15), new Rule("Flair", Way.AtLeast, 15), new Rule("Vision", Way.AtLeast, 15) });
        g.Put("Flair", 1); g.Put("Vision", 2); test = new Test(g, n => Array.IndexOf(new[] { "Pace", "Flair", "Vision" }, n));
        Assert.Equal(4, g.ToRead().Count);                       // Sprinting or Flair, and Pace or Vision
        Assert.True(test.Fits(new double[] { 15, 3, 3 }, new double[] { 15, 3, 3 }, End.Low)); Assert.False(test.Fits(new double[] { 3, 15, 3 }, new double[] { 3, 15, 3 }, End.Low));
    }

    // the staff's, as they stand on the page (picture of 0.60.0)
    private static readonly string[] StaffTicks = ("Attacking|Defending|Fitness|Goalkeeping|Possession|Set Pieces|Tactical|Technical|Working With Youngsters|Adaptability|Authority|Determination|Motivating|Negotiating|People Management|"
        + "Physiotherapy|Sports Science|Analysing Data|Judging Player Ability|Judging Player Potential|Judging Staff Ability|Tactical Knowledge").Split('|');

    [Fact]
    public void Every_attribute_of_the_staff_is_asked_for_as_the_staff_pages_do()
    {
        Assert.Equal(22, StaffTicks.Length);
        foreach (string n in StaffTicks)
        {
            Assert.True(Ask(n, true) is { } ask && Crew.Of(ask) >= 0, n);
            Assert.Equal(n, Called(n, true));
        }
        Assert.Equal(22, StaffTicks.Select(n => Ask(n, true)).Distinct().Count());
        Assert.Null(Ask("Finishing", true)); Assert.Null(Ask("Coaching", true)); Assert.Null(Ask("", true)); Assert.Null(Ask(null, true));
    }

    [Theory]
    [InlineData("Attack Coaching", "Attacking")]
    [InlineData("Defence Coaching", "Defending")]
    [InlineData("Fitness Coaching", "Fitness")]
    [InlineData("Technique Coaching", "Technical")]
    [InlineData("Tactical Coaching", "Tactical")]
    [InlineData("Goalkeeping Coaching", "Goalkeeping")]
    [InlineData("Set Pieces Coaching", "Set Pieces")]
    [InlineData("Working With Youngsters Coaching", "Working With Youngsters")]
    public void FM_has_two_names_for_one_of_the_staffs(string listed, string ticked)
    {
        Assert.Equal(ticked, Called(listed, true)); Assert.Equal(Ask(ticked, true), Ask(listed, true));
        Assert.Equal(listed, Called(listed, false)); Assert.Null(Ask(listed));
    }

    [Fact]
    public void One_that_players_and_staff_both_have_is_asked_for_as_theirs()
    {
        Assert.Equal("AttributeDetermination", Ask("Determination")); Assert.Equal("DeterminationAttribute", Ask("Determination", true));
        Assert.Equal("Something New", Called("Something New", true)); Assert.Null(Ask("Something New", true));
    }

    [Fact]
    public void Somebody_FM_found_has_as_many_as_it_was_asked_for_or_it_is_another_answer()
    {
        var g = His(); var test = new Test(g, n => Array.IndexOf(Four, n));       // FM is asked for three of the four
        bool Against(params double[] v) => test.Against(v, v);
        Assert.False(Against(15, 15, 15, 3)); Assert.False(Against(3, 15, 15, 15)); Assert.True(Against(15, 15, 3, 3)); Assert.True(Against(3, 3, 3, 3));
        // a range: whichever part of it FM goes by
        Assert.False(test.Against(new double[] { 12, 12, 12, 3 }, new double[] { 16, 16, 16, 5 })); Assert.True(test.Against(new double[] { 12, 12, 3, 3 }, new double[] { 16, 16, 5, 5 }));
        // one that can't be read speaks for FM's answer
        test = new Test(g, n => n == "Crossing" ? -1 : Array.IndexOf(Four, n)); Assert.False(test.Against(new double[] { 15, 15, 3, 0 }, new double[] { 15, 15, 3, 0 }));
    }
}
