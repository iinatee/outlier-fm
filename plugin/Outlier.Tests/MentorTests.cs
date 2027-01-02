using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Outlier.Tests;

// Training > Mentoring (MentorRule, MentorPlan in TrainingGroups): what a press makes of the groups, what FM is told for it, and what the page says
public class MentorTests
{
    private static MentorSet G(string id, params string[] who) => new() { Id = id, Name = "Mentoring Group " + id, Who = who.ToList() };
    private static string Says(List<MentorSet> all) => string.Join(" ", all.Select(g => g.Id + ":" + string.Join("", g.Who)));
    private static string Says(List<MentorRule.Step> all) => string.Join(" ", all.Select(s => $"{s.What}-{s.To.Id}:{string.Join("", s.To.Who)}"));
    private static List<MentorSet> Two() => new() { G("1", "a", "b", "c"), G("2", "d", "e") };

    [Fact]
    public void A_press_puts_someone_in_takes_him_out_of_the_other_group_and_starts_a_new_one()
    {
        Assert.Equal("1:abc 2:dex", Says(MentorRule.Put(Two(), 1, 2, "x", "new:1"))); Assert.Equal("1:axc 2:de", Says(MentorRule.Put(Two(), 0, 1, "x", "new:1"))); Assert.Equal("1:bc 2:dea", Says(MentorRule.Put(Two(), 1, 2, "a", "new:1")));
        Assert.Equal("1:abc 2:de", Says(MentorRule.Put(Two(), 1, 2, "d", "new:1")));      // already in it
        var made = MentorRule.Put(Two(), 4, 0, "x", "new:1"); Assert.Equal("1:abc 2:de new:1:x", Says(made)); Assert.Equal("Mentoring Group 3", made[2].Name); Assert.Equal("2:1", MentorRule.Next(made, 2)); Assert.Equal("", MentorRule.Next(made, 0));
        Assert.Equal("1:ac 2:de", Says(MentorRule.Out(Two(), 0, 1))); Assert.Equal("2:de", Says(MentorRule.Drop(Two(), "1"))); Assert.Equal("1:abc", Says(MentorRule.Out(MentorRule.Out(Two(), 1, 0), 1, 0)));
        // one that FM has without players stays, is counted, and is filled like any other
        var left = new List<MentorSet> { G("1", "a", "b", "c"), G("2") }; Assert.Equal("1:axc 2:", Says(MentorRule.Put(left, 0, 1, "x", "n"))); Assert.Equal("1:abc 2:x", Says(MentorRule.Put(left, 1, 0, "x", "n"))); Assert.Equal("Mentoring Group 3", MentorRule.Put(left, 2, 0, "x", "n")[2].Name); Assert.False(MentorRule.Same(left, MentorRule.Drop(left, "2")));
        var five = Enumerable.Range(1, 5).Select(i => G(i.ToString(), "p" + i)).ToList(); Assert.Equal(6, MentorRule.Put(five, 5, 0, "x", "new:1").Count);      // (FM has no limit)
        Assert.Equal("1:abc 2:de", Says(Two()));
    }

    private static string Told(List<MentorSet> has, List<MentorSet> wants) => Says(MentorRule.Steps(has, MentorRule.ForFm(has, wants)));

    // 0.55.0: FM was told of a group of one, refused it, and had an empty group left over each time
    [Fact]
    public void FM_is_only_told_of_groups_of_three()
    {
        var has = new List<MentorSet> { G("1", "a", "b", "c"), G("2") };
        Assert.Equal("", Told(has, MentorRule.Put(has, 2, 0, "x", "new:1"))); Assert.Equal("", Told(has, MentorRule.Put(has, 1, 0, "x", "n"))); Assert.Equal("Set-2:xyz", Told(has, new() { G("1", "a", "b", "c"), G("2", "x", "y", "z") }));
        Assert.Equal("Make-new:1:xyz", Told(has, new() { has[0], has[1], G("new:1", "x", "y", "z") })); Assert.Equal("Set-1:axc", Told(has, MentorRule.Put(has, 0, 1, "x", "n"))); Assert.Equal("Drop-2:", Told(has, MentorRule.Drop(has, "2")));
        // one who is taken out leaves two, which FM can't have; as they are back at three the group is made anew
        var two = MentorRule.Out(has, 0, 1); Assert.Equal("Drop-1:abc", Told(has, two)); var rest = MentorRule.ForFm(has, two); Assert.Equal("2:", Says(rest)); var drafts = MentorRule.Drafts(rest, two); Assert.Equal("1:ac", Says(drafts));
        Assert.Equal("1:ac 2:", Says(MentorRule.With(rest, drafts, new() { "1", "2" }))); Assert.Equal("Make-1:acx", Told(rest, MentorRule.Put(two, 0, 2, "x", "n")));
        // whoever FM has put into a full group is in no other
        Assert.Equal("3:axy 1:c", Says(MentorRule.With(new() { G("3", "a", "x", "y") }, drafts, null)));
    }

    // The owner on 0.58.1: "You should be able to add more than 5 groups; FM allows for more"
    [Theory]
    [InlineData(2030, 867)] [InlineData(1980, 800)]
    public void There_is_always_room_for_another_group(float w, float h)
    {
        var all = new List<MentorSet>(); for (int i = 0; i < 24; i++) all = MentorRule.Put(all, i / 3, i % 3, "p" + i, "new:" + i / 3); Assert.Equal(8, all.Count); Assert.All(all, g => Assert.True(MentorRule.Full(g))); Assert.Equal((8, 0), MentorRule.At("8:0")); Assert.Equal(8, MentorRule.With(new(), all, null).Count);
        foreach (int n in new[] { 4, 5, 9 })
        {
            var f = Trainings.Facts(); while (f.Groups.Count < n) f.Groups.Add(new TrainGroup { Id = "x" + f.Groups.Count, Name = "Mentoring Group " + (f.Groups.Count + 1) }); while (f.Groups.Count > n) f.Groups.RemoveAt(n);
            var page = TrainingGroups.Mentoring(f, new TrainLook(), w, h); static IEnumerable<Bx> Under(Bx b) => (b.Kids ?? new()).SelectMany(k => Under(k).Prepend(k)); var every = Under(page).ToList(); Assert.Contains(every, b => b.Do == $"place:{n}:0"); Assert.Equal(n >= 5, every.Any(b => b.Scrolls && b.Sig == "groups")); Assert.Contains(every, b => b.Text == $"{n} groups");
        }
    }

    // 0.58.4 in FM: three presses on Undo for one group made by hand
    [Fact]
    public void One_undo_takes_back_a_group_made_by_hand()
    {
        var back = new Stack<string>(); string making = ""; var now = Two();
        void Want(List<MentorSet> wants) { var (m, goes) = MentorRule.Making(now, wants, making); if (!goes) back.Push(Says(now)); making = m; now = wants; }
        foreach (var s in new[] { "x", "y", "z" }) Want(MentorRule.Put(now, 2, now.Skip(2).Sum(g => g.Who.Count), s, "new:1")); Assert.Equal("1:abc 2:de new:1:xyz", Says(now)); Assert.Equal(new[] { "1:abc 2:de" }, back);
        Want(MentorRule.Put(now, 2, 0, "q", "new:2")); Assert.Equal(2, back.Count);                                   // someone else in a full group is a change of its own
        Want(MentorRule.Put(now, 3, 0, "a", "new:2")); Want(MentorRule.Put(now, 3, 0, "b", "new:2")); Want(MentorRule.Put(now, 3, 1, "c", "new:2")); Assert.Equal(3, back.Count); Assert.Equal("1:abc 2:de new:1:qyz", back.Peek());      // also with those of another group, and one chosen anew
        Want(MentorRule.Out(now, 3, 1)); Assert.Equal(4, back.Count); Want(MentorRule.Drop(now, "2")); Assert.Equal(5, back.Count);
        now = Two(); making = ""; back.Clear(); Want(MentorRule.Put(now, 1, 2, "x", "new:3")); Assert.Equal("1:abc 2:de", Assert.Single(back)); Assert.Equal("", making);      // one more in a group that was there
        now = new() { G("1") }; Want(MentorRule.Put(now, 0, 0, "x", "")); Want(MentorRule.Put(now, 0, 1, "y", "")); Assert.Equal(2, back.Count);      // an empty one of FM's, filled by hand
    }

    // 0.58.2 in FM: a press on a name put the player in the group and opened their page
    [Theory]
    [InlineData("")] [InlineData("0:1")] [InlineData("3:2")]
    public void A_name_is_a_link_only_where_the_press_does_nothing_else(string place)
    {
        var f = Trainings.Facts(); var page = TrainingGroups.Mentoring(f, new TrainLook { Place = place, Swayed = true }, 2030, 867); var twice = new List<string>(); int links = 0;
        void Look(Bx b, bool press) { press |= b.Do != null; if (b.Link != null) { links++; if (press) twice.Add(b.Text); } foreach (var k in b.Kids ?? new()) Look(k, press); for (int i = 0; b.Row != null && i < b.Rows; i++) Look(b.Row(i), press); }
        Look(page, false); Assert.Empty(twice); Assert.Equal(place == "", links > 0);
    }

    // and the assistant who makes no groups is said to
    [Fact]
    public void An_assistant_who_makes_no_groups_is_said_to()
    {
        Assert.Equal("Your assistant made no groups", MentorRule.NoneMade(0)); Assert.Equal("Your assistant changed nothing", MentorRule.NoneMade(2));
        TrainFacts Squad(params (string At, double Age, int Weight)[] men) { var f = new TrainFacts(); int i = 0; foreach (var (at, age, weight) in men) { string id = "m" + i++; f.Men.Add(new TrainMan { Id = id, Position = at, Age = age }); f.Kin[id] = new MentorMan { Weight = weight }; } return f; }
        Assert.Equal(new[] { "defenders" }, MentorRule.Fits(Squad(("D (C)", 28, 3), ("D (R)", 21, 0), ("WB (L)", 25, 1), ("GK", 30, 2), ("GK", 22, 0))));
        Assert.Empty(MentorRule.Fits(Squad(("D (C)", 28, 3), ("D (R)", 26, 0), ("D (L)", 21, 1)))); Assert.Empty(MentorRule.Fits(Squad(("ST (C)", 20, 3), ("ST (C)", 16, 0), ("AM (L)", 17, 1))));
    }

    // "Can you colour the hierarchy based on their tier"
    [Fact]
    public void Every_tier_of_the_squad_has_a_colour_that_is_none_of_influence()
    {
        Assert.Equal(new[] { 3, 2, 1, 0, 2 }, new[] { MentorRule.Tier("Team Leader", 0), MentorRule.Tier("Highly Influential Player", 0), MentorRule.Tier("Influential Player", 0), MentorRule.Tier("Others", 0), MentorRule.Tier("Chef d'\u00e9quipe", 2) });
        var inks = Enumerable.Range(0, 4).Select(MentorRule.TierInk).ToList(); Assert.Equal(4, inks.Distinct().Count()); Assert.DoesNotContain(inks, i => Enumerable.Range(1, 3).Any(k => TrainingRule.PullInk(k) == i)); Assert.Equal("Highly Influential", MentorRule.TierWord("Highly Influential Player"));
    }

    // FM has nobody in two groups: whoever goes to another one has left the first before
    [Fact]
    public void FM_is_told_in_an_order_in_which_nobody_is_in_two_groups()
    {
        var all = "abcdefghijklmnopqr".Select(c => c.ToString()).ToArray(); var any = new Random(7);
        for (int i = 0; i < 3000; i++)
        {
            List<MentorSet> Some(bool fm, params string[] ids) { var left = all.OrderBy(_ => any.Next()).ToList(); var o = new List<MentorSet>(); foreach (string id in ids) { int n = any.Next(0, 5); if (n == 4) continue; if (fm && n < 3) n = 0; if (!fm && n == 0) continue; o.Add(G(id, left.Take(n).ToArray())); left.RemoveRange(0, n); } return o; }
            var has = Some(true, "1", "2", "3", "4"); var wants = Some(false, "1", "2", "3", "new:1", "new:2"); var target = MentorRule.ForFm(has, wants); var now = has.ToDictionary(g => g.Id, g => g.Who.ToList());
            foreach (var s in MentorRule.Steps(has, target))
            {
                if (s.What == MentorRule.Do.Drop) Assert.True(now.Remove(s.To.Id)); else { Assert.Equal(3, s.To.Who.Count); Assert.Equal(s.What == MentorRule.Do.Make, !now.ContainsKey(s.To.Id)); now[s.To.Id] = s.To.Who.ToList(); }
                var who = now.Values.SelectMany(w => w).ToList(); Assert.True(who.Count == who.Distinct().Count(), $"{Says(has)} to {Says(wants)}"); Assert.InRange(now.Count, 0, has.Count + wants.Count);
            }
            var done = now.Select(g => new MentorSet { Id = g.Key, Who = g.Value }).ToList(); Assert.True(MentorRule.Same(target, done)); Assert.Empty(MentorRule.Steps(done, MentorRule.ForFm(done, wants)));
            // and the page shows just what was wanted, with FM's empty ones
            var page = MentorRule.With(done, MentorRule.Drafts(done, wants), wants.Select(w => w.Id).ToList()); static List<MentorSet> Sorted(IEnumerable<MentorSet> l) => l.Select(g => new MentorSet { Id = g.Id, Who = g.Who.OrderBy(s => s).ToList() }).ToList(); Assert.Equal(Says(Sorted(wants)), Says(Sorted(page.Where(g => g.Who.Count > 0))));
            // put back: what was made for it goes, what was full is full again
            var back = MentorRule.ForFm(done, has); foreach (var s in MentorRule.Steps(done, back)) Assert.True(s.What == MentorRule.Do.Drop || s.To.Who.Count == 3); Assert.True(back.All(b => has.Any(h => h.Id == b.Id)));
        }
    }

    private static IEnumerable<Bx> All(Bx b) { yield return b; foreach (var k in (b.Kids ?? new()).Concat(b.Row == null ? Array.Empty<Bx>() : Enumerable.Range(0, b.Rows).Select(b.Row))) foreach (var q in All(k)) yield return q; }

    [Theory]
    [InlineData(2030, 867)] [InlineData(1980, 800)]
    public void Influence_is_said_both_ways_and_everyone_who_isnt_in_the_group_can_be_chosen(float w, float h)
    {
        var f = Trainings.Facts(); var g = f.Groups[0]; f.Sway[(g.Ids[0], g.Ids[1])] = 3; f.Sway[(g.Ids[1], g.Ids[0])] = 0; var page = TrainingGroups.Mentoring(f, new TrainLook(), w, h);
        Bx Card(int k) => All(page).Single(b => b.Do == $"place:0:{k}"); Assert.Contains(All(Card(1)), b => b.Text == "Significant"); Assert.DoesNotContain(All(Card(0)), b => b.Text == "Significant" && f.Sway[(g.Ids[2], g.Ids[0])] != 3);
        var into = All(TrainingGroups.Mentoring(f, new TrainLook { Place = "3:2", Swayed = true }, w, h)).Where(b => b.Do?.StartsWith("into:") == true).Select(b => b.Do.Substring(5)).ToList();
        Assert.Equal(f.Men.Select(m => m.Id).Except(f.Groups[3].Ids).OrderBy(s => s), into.OrderBy(s => s));
        // and at once, also while FM is still being asked how they would do together (0.56.0: the list stayed dead until something else on the page changed)
        Assert.Equal(into.Count, All(TrainingGroups.Mentoring(f, new TrainLook { Place = "3:2" }, w, h)).Count(b => b.Do?.StartsWith("into:") == true));
    }

    private static TrainFacts Few(params (string Id, string Nature, int Weight)[] men)
    {
        var f = new TrainFacts { GroupsIn = true, MenIn = true }; foreach (var (id, nature, weight) in men) { f.Men.Add(new TrainMan { Id = id, P = new Named { Name = id } }); f.Kin[id] = new MentorMan { P = new Named { Name = id }, Nature = nature, Weight = weight }; } return f;
    }
    private static TrainGroup Of(params string[] who) { var g = new TrainGroup { Id = "1", Name = "Mentoring Group 1" }; for (int i = 0; i < who.Length; i++) { g.Ids[i] = who[i]; g.Who[i] = new Named { Name = who[i] }; } return g; }

    [Fact]
    public void In_a_group_the_one_with_the_most_influence_stands_first_and_who_is_being_replaced_stays_so()
    {
        var f = Few(("a", "", 0), ("b", "", 0), ("c", "", 0)); f.Groups.Add(Of("a", "b", "c")); f.Sway[("c", "a")] = 2; f.Sway[("c", "b")] = 1; f.Sway[("b", "a")] = 1; f.Sway[("a", "b")] = 0;
        Assert.Equal("1:2", MentorRule.At("1:2") is { } q ? $"{q.Group}:{q.Place}" : ""); Assert.True(MentorRule.Order(f)); Assert.Equal(new[] { "c", "b", "a" }, f.Groups[0].Ids); Assert.Equal(new[] { "c", "b", "a" }, f.Groups[0].Who.Select(p => p.Name)); Assert.False(MentorRule.Order(f));
        Assert.Equal("0:2", MentorRule.Follow(f, "0:0", "a")); Assert.Equal("", MentorRule.Follow(f, "0:0", "gone")); Assert.Equal("0:2", MentorRule.Follow(f, "0:2", "")); Assert.Equal("", MentorRule.Follow(f, "", "a"));
        // an empty place stays the last, and what is wanted stands in the same order at once
        f.Groups[0] = Of("a", "b"); Assert.True(MentorRule.Order(f)); Assert.Equal(new[] { "b", "a", "" }, f.Groups[0].Ids); Assert.Equal(new[] { "c", "b", "a" }, MentorRule.As(new() { G("1", "a", "b", "c") }, f)[0].Ids);
    }

    [Fact]
    public void The_list_begins_with_whoever_is_best_for_the_group()
    {
        // nobody in it yet: who could lead one
        var f = Few(("young", "Slack", 0), ("plain", "Balanced", 0), ("leader", "Model Citizen", 3), ("loud", "Casual", 3)); string First(string place) => string.Join(" ", MentorRule.Choice(f, place, "").Select(m => m.Id)); Assert.StartsWith("leader ", First("0:0"));
        // the good example before the same influence from a bad one, and that after someone who does nothing for it
        f.Groups.Add(Of("young")); f.Sway[("leader", "young")] = 2; f.Sway[("loud", "young")] = 2; Assert.Equal("leader plain loud", First("0:1"));
        // who would have to leave a full group comes after an equal who is free
        f = Few(("x", "", 0), ("p", "Driven", 0), ("q", "Driven", 0), ("r", "", 0), ("s", "", 0)); f.Sway[("p", "x")] = f.Sway[("q", "x")] = 2; f.Groups.Add(Of("x")); f.Groups.Add(Of("p", "r", "s")); Assert.StartsWith("q p", First("0:1")); Assert.DoesNotContain("p", MentorRule.Choice(f, "0:1", "free").Select(m => m.Id));
    }

    [Theory]
    [InlineData(2030, 867)] [InlineData(1980, 800)]
    public void A_group_that_is_chosen_shows_who_influences_whom(float w, float h)
    {
        var f = Trainings.Facts(); MentorRule.Order(f); var g = f.Groups[0]; f.Sway[(g.Ids[0], g.Ids[1])] = 2; f.Sway[(g.Ids[1], g.Ids[0])] = 0; var page = TrainingGroups.Mentoring(f, new TrainLook { Open = g.Id }, w, h); var all = All(page).ToList();
        Assert.Contains(all, b => b.Text == "Group 1 Influence".ToUpperInvariant() || b.Text == "Group 1 Influence"); Assert.DoesNotContain(all, b => b.Do?.StartsWith("only:") == true); Bx Arrow(int a, int b) => page.Kids.Single(k => k.Key.EndsWith($"{a}>{b}")); Assert.Equal(6, page.Kids.Count(k => k.Key.Contains('>')));
        // as many lights run along it as it has steps, from the one who has the influence to the other
        var way = Arrow(0, 1).Kids.Where(b => b.Way != null).ToList(); Assert.Equal(2, way.Count); Assert.DoesNotContain(Arrow(1, 0).Kids, b => b.Way != null); var p = way[0].Way; Assert.True(p[1] < p[^1]); Assert.Contains(All(Arrow(0, 1)), b => b.Text == "Average"); for (int k = 0; k < 3; k++) Assert.Equal(2, all.Count(b => b.Do == $"place:0:{k}"));
        foreach (var k in page.Kids.Where(k => k.Key.StartsWith("graph"))) { Assert.InRange(k.X, 0, w - k.W); Assert.InRange(k.Y, 0, h - k.H); } Assert.Equal(page.Kids.Count, page.Kids.Select(k => k.Key).Distinct().Count());
        // the names lie clear of the pictures
        var faces = page.Kids.Where(k => k.Pop).ToList(); foreach (var n in page.Kids.Where(k => k.Key.Contains("name"))) Assert.DoesNotContain(faces, c => n.Y < c.Y + c.H && c.Y < n.Y + n.H && n.X < c.X + c.W && c.X < n.X + n.W);
        // a place that is being chosen for has the list; two players have a place left; one is nothing to draw
        Assert.DoesNotContain(TrainingGroups.Mentoring(f, new TrainLook { Open = g.Id, Place = "0:1", Swayed = true }, w, h).Kids, k => k.Key.StartsWith("graph")); Assert.Equal(2, TrainingGroups.Mentoring(f, new TrainLook { Open = "g3" }, w, h).Kids.Count(k => k.Key.Contains('>'))); f.Groups[3].Ids[1] = ""; Assert.Equal(-1, MentorRule.Open(f, "g3")); Assert.Equal(-1, MentorRule.Open(f, "gone"));
    }

    [Fact]
    public void What_runs_along_a_line_starts_again_at_its_end()
    {
        var way = new float[] { 0, 0, 10, 0, 10, 20 }; Assert.Equal((5f, 0f), (WayRule.At(way, 1, 4, 0).X, WayRule.At(way, 1, 4, 0).Y)); var q = WayRule.At(way, 1, 4, 0.5f); Assert.Equal((10f, 10f), (q.X, q.Y)); Assert.Equal(0, WayRule.At(way, 4, 4, 0).A); Assert.Equal(WayRule.At(way, 1, 4, 0), WayRule.At(way, 9, 4, 0));
        Assert.Equal(20, new Bx { Way = way }.Zoom(2).Way[2]); Assert.NotEqual(BxMend.Sign(new Bx { Way = way }), BxMend.Sign(new Bx { Way = new float[] { 0, 0, 10, 0, 10, 21 } }));
    }

    [Fact]
    public void Where_FM_says_nothing_of_players_in_no_group_together_their_standing_is_shown()
    {
        var f = Trainings.Facts(); foreach (var (a, b) in f.Sway.Keys.ToList()) if (!f.Groups.Any(g => g.Ids.Contains(a) && g.Ids.Contains(b))) f.Sway[(a, b)] = 0;
        var all = All(TrainingGroups.Mentoring(f, new TrainLook { Place = "3:2", Swayed = true }, 2030, 867)).ToList(); Assert.DoesNotContain(all, b => b.Text == "Influence on"); Assert.Contains(all, b => b.Text == "Hierarchy"); Assert.Contains(all, b => b.Do?.StartsWith("into:") == true);
    }
}
