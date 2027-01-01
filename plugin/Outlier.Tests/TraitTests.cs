using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;
using static Outlier.TraitRule;

// The Traits tab: FM's menu read into rows, and which traits are recommended
public class TraitTests
{
    private static NxgnItem Leaf(string s, bool off = false) => new() { Text = s, Event = 7, Off = off };
    private static NxgnItem Of(string s, params NxgnItem[] under) { var i = new NxgnItem { Text = s }; i.Under.AddRange(under); return i; }
    // As on the owner's picture of 1 Jan 2027
    private static List<NxgnItem> Menu() => new()
    {
        Of("Start New Trait Training", Of("Movement Training", Leaf("Gets Forward Whenever Possible"), Leaf("Stays Back At All Times")), Of("Passing Training", Leaf("Tries Long Range Passes"), Leaf("Plays Short Simple Passes")),
            new NxgnItem { Text = "Discipline Training", Off = true }, Of("Defending Training", Leaf("Dives Into Tackles"), Leaf("Does Not Dive Into Tackles")), Of("Technique Training", Leaf("Brings Ball Out Of Defence", true))),
        Of("Remove Trait", Leaf("Marks Opponent Tightly")),
    };
    private static TrainMan Man(string role, string position, params (string Name, double Value)[] over)
    {
        var m = new TrainMan { Role = role, Position = position }; var g = new TrainAttrs(); m.Attrs.Add(g);
        foreach (string s in new[] { "Passing", "Vision", "Dribbling", "Composure", "Anticipation", "Positioning", "Technique", "Finishing", "First Touch", "Off the Ball", "Pace", "Acceleration", "Marking", "Concentration", "Strength", "Decisions", "Teamwork", "Agility" }) g.All.Add(new TrainAttr { Name = s, Value = over.FirstOrDefault(o => o.Name == s) is { Name: not null } o ? o.Value : 12 });
        return m;
    }
    private static List<TrainTrait> Offers(params string[] names) => names.Select(n => new TrainTrait { Name = n }).ToList();
    private static string[] Best(List<TrainTrait> o) => o.Where(x => x.Score > 0).OrderByDescending(x => x.Score).Select(x => x.Name).ToArray();

    [Fact]
    public void FMs_menu_is_told_apart_by_its_shape()
    {
        var menu = Read(Menu(), new() { "Marks Opponent Tightly" }); Assert.Equal(7, menu.Offers.Count); Assert.Equal(new[] { "Movement", "Passing", "Defending", "Technique" }, menu.Offers.Select(o => o.Group).Distinct());
        Assert.Equal("Marks Opponent Tightly", Assert.Single(menu.Drops).Key); Assert.Null(menu.Stop); Assert.Same(menu.Drops["marks opponent tightly"], Read(new() { Menu()[0], Of("x", menu.Drops["Marks Opponent Tightly"]) }, new() { "Marks Opponent Tightly" }).Drops["Marks Opponent Tightly"]);
    }

    [Fact]
    public void The_groups_alone_and_a_way_to_stop_are_read_too()
    {
        var menu = Read(Menu()[0].Under.Append(Leaf("Stop")).ToList(), new()); Assert.Equal(7, menu.Offers.Count); Assert.Equal("Stop", menu.Stop.Text); Assert.Empty(menu.Drops); Assert.Empty(Read(new(), new()).Offers);
    }

    [Theory]
    [InlineData("Ball-Playing Centre-Back", Job.Stopper | Job.Builder)] [InlineData("Inside Wing-Back", Job.Inner)] [InlineData("Wing-Back", Job.Flank)] [InlineData("Deep-Lying Playmaker", Job.Maker | Job.Holder)]
    [InlineData("Poacher", Job.Front | Job.Poacher)] [InlineData("False Nine", Job.Front | Job.Link)] [InlineData("Half-Back", Job.Holder | Job.Builder)] [InlineData("Goalkeeper", Job.Keeper)] [InlineData("Channel Midfielder", Job.Runner)]
    internal void A_role_is_known_by_its_name(string role, Job job) => Assert.Equal(job, TraitRule.Of(role, ""));

    [Theory]
    [InlineData("GK", Job.Keeper)] [InlineData("D (C)", Job.Stopper)] [InlineData("D/WB (R)", Job.Flank)] [InlineData("AM (RL)", Job.Flank)] [InlineData("ST (C)", Job.Front)] [InlineData("", Job.None)]
    internal void Without_a_role_the_position_counts(string position, Job job) => Assert.Equal(job, TraitRule.Of("", position));

    [Fact]
    public void What_is_recommended_suits_the_role_and_the_player()
    {
        var all = Offers("Tries Long Range Passes", "Brings Ball Out Of Defence", "Does Not Dive Into Tackles", "Dives Into Tackles", "Gets Into Opposition Area", "Places Shots");
        var m = Man("Ball-Playing Centre-Back", "D (C)", ("Passing", 16), ("Vision", 15), ("Composure", 14), ("Anticipation", 15)); Suggest(all, m);
        Assert.Equal(new[] { "Tries Long Range Passes", "Does Not Dive Into Tackles", "Brings Ball Out Of Defence" }, Best(all)); Assert.Equal("Passing 16, Vision 15", all[0].Why);
        // a weakness is no ground for it, and neither is a role it doesn't help
        m = Man("Ball-Playing Centre-Back", "D (C)", ("Passing", 6), ("Vision", 7)); Suggest(all, m); Assert.DoesNotContain("Tries Long Range Passes", Best(all)); Assert.Equal("", all[0].Why);
        m = Man("Poacher", "ST (C)", ("Finishing", 17)); Suggest(all, m); Assert.Equal(new[] { "Places Shots" }, Best(all));
    }

    [Fact]
    public void Nothing_goes_against_a_trait_already_there_or_another_recommended()
    {
        var m = Man("Ball-Playing Centre-Back", "D (C)", ("Passing", 16), ("Vision", 15)); m.Traits.Add("Plays Short Simple Passes"); var all = Offers("Tries Long Range Passes", "Brings Ball Out Of Defence"); Suggest(all, m); Assert.Equal(new[] { "Brings Ball Out Of Defence" }, Best(all));
        m = Man("Deep-Lying Playmaker", "DM", ("Passing", 16), ("Vision", 15), ("Teamwork", 15)); all = Offers("Tries Long Range Passes", "Plays Short Simple Passes", "Tries Killer Balls Often"); Suggest(all, m); Assert.DoesNotContain("Plays Short Simple Passes", Best(all));
        Assert.True(Clash("Dives Into Tackles", "Does Not Dive Into Tackles")); Assert.True(Clash("Places Shots", "Shoots With Power")); Assert.False(Clash("Marks Opponent Tightly", "Dives Into Tackles")); Assert.True(Clash("Moves Into Channels", "Does Not Move Into Channels"));
    }

    [Fact]
    public void At_most_four_and_none_that_FM_wont_take()
    {
        var m = Man("Inside Winger", "AM (L)", ("Dribbling", 17), ("Technique", 16), ("First Touch", 15), ("Passing", 15), ("Off the Ball", 15), ("Acceleration", 17), ("Pace", 17), ("Finishing", 15), ("Composure", 15), ("Agility", 16));
        var all = Offers("Cuts Inside From Left Wing", "Cuts Inside From Right Wing", "Cuts Inside From Both Wings", "Runs With Ball Often", "Plays One-Twos", "Moves Into Channels", "Places Shots", "Knocks Ball Past Opponent"); Suggest(all, m); var best = Best(all);
        Assert.Equal(Most, best.Length); Assert.Contains("Cuts Inside From Left Wing", best); Assert.DoesNotContain("Cuts Inside From Right Wing", best);
        all[0].Data = Leaf("", true); Suggest(all, m); Assert.DoesNotContain("Cuts Inside From Left Wing", Best(all)); m.Trait = all[0].Name; Suggest(all, m); Assert.Contains("Cuts Inside From Left Wing", Best(all));
        Suggest(all, new TrainMan { Role = "Inside Winger" }); Assert.Empty(Best(all));
    }

    [Fact]
    public void The_tab_has_a_press_for_each_trait_and_none_for_what_FM_refuses()
    {
        var f = new TrainFacts { MenIn = true }; var m = Man("Ball-Playing Centre-Back", "D (C)", ("Passing", 16), ("Vision", 15)); m.Id = "a"; m.P = new Named("One") { Ref = "a" }; m.Src = "x"; m.DetailIn = m.OffersIn = true; m.Traits.Add("Marks Opponent Tightly"); f.Men.Add(m);
        var menu = Read(Menu(), m.Traits); m.Offers = menu.Offers; m.Drops = menu.Drops; Suggest(m.Offers, m); var l = new TrainLook { Man = "a", Tab = "traits" };
        var does = Does(TrainingPeople.Individual(f, l, 2030, 867)); Assert.Contains("trait:Tries Long Range Passes", does); Assert.Contains("trait:Gets Forward Whenever Possible", does); Assert.Contains("untrait:Marks Opponent Tightly", does); Assert.Contains("traits:Technique", does); Assert.Contains("tab:traits", does); Assert.Equal("a", l.Shown);
        l.Traits = "Technique"; Assert.DoesNotContain("trait:Brings Ball Out Of Defence", Does(TrainingPeople.Individual(f, l, 2030, 867)));
        m.Trait = "Dives Into Tackles"; m.Stop = Leaf("Stop"); l.Traits = "Defending"; Assert.Contains("notrait:", Does(TrainingPeople.Individual(f, l, 2030, 867)));
    }
    private static List<string> Does(Bx b) => (b.Do == null ? Enumerable.Empty<string>() : new[] { b.Do }).Concat((b.Kids ?? new()).SelectMany(Does)).ToList();
}
