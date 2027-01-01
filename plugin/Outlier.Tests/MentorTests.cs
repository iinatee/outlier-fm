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
        var five = Enumerable.Range(1, 5).Select(i => G(i.ToString(), "p" + i)).ToList(); Assert.Equal(5, MentorRule.Put(five, 5, 0, "x", "new:1").Count);
        Assert.Equal("1:abc 2:de", Says(Two()));
    }

    // FM has nobody in two groups: whoever goes to another one has left the first before
    [Fact]
    public void FM_is_told_in_an_order_in_which_nobody_is_in_two_groups()
    {
        Assert.Empty(MentorRule.Steps(Two(), new() { G("2", "e", "d"), G("1", "c", "a", "b") })); Assert.Equal("Set-2:dex", Says(MentorRule.Steps(Two(), MentorRule.Put(Two(), 1, 2, "x", "n"))));
        Assert.Equal("Set-1:bc Set-2:dea", Says(MentorRule.Steps(Two(), MentorRule.Put(Two(), 1, 2, "a", "n")))); Assert.Equal("Drop-1:abc Make-new:1:a", Says(MentorRule.Steps(new() { G("1", "a", "b", "c") }, new() { G("new:1", "a") })));
        var all = new[] { "a", "b", "c", "d", "e", "f", "g" }; var any = new Random(7);
        for (int i = 0; i < 3000; i++)
        {
            List<MentorSet> Some(string more) { var left = all.OrderBy(_ => any.Next()).ToList(); var o = new List<MentorSet>(); foreach (string id in new[] { "1", "2", more }) { int n = any.Next(0, 4); var who = left.Take(n).ToList(); left.RemoveRange(0, who.Count); if (who.Count > 0) o.Add(G(id, who.ToArray())); } return o; }
            var has = Some("3"); var wants = Some("new:1"); var now = has.ToDictionary(g => g.Id, g => g.Who.ToList());
            foreach (var s in MentorRule.Steps(has, wants))
            {
                if (s.What == MentorRule.Do.Drop) Assert.True(now.Remove(s.To.Id)); else { Assert.Equal(s.What == MentorRule.Do.Make, !now.ContainsKey(s.To.Id)); now[s.To.Id] = s.To.Who.ToList(); }
                var who = now.Values.SelectMany(w => w).ToList(); Assert.True(who.Count == who.Distinct().Count(), $"{Says(has)} to {Says(wants)}: {Says(MentorRule.Steps(has, wants))}"); Assert.InRange(now.Count, 0, MentorRule.Most);
            }
            Assert.True(MentorRule.Same(wants, now.Select(g => new MentorSet { Id = g.Key, Who = g.Value }).ToList()));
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
        // nobody is pressed while the order can still change under the mouse
        Assert.DoesNotContain(All(TrainingGroups.Mentoring(f, new TrainLook { Place = "3:2" }, w, h)), b => b.Do?.StartsWith("into:") == true);
    }

    [Fact]
    public void Where_FM_says_nothing_of_players_in_no_group_together_their_standing_is_shown()
    {
        var f = Trainings.Facts(); foreach (var (a, b) in f.Sway.Keys.ToList()) if (!f.Groups.Any(g => g.Ids.Contains(a) && g.Ids.Contains(b))) f.Sway[(a, b)] = 0;
        var all = All(TrainingGroups.Mentoring(f, new TrainLook { Place = "3:2", Swayed = true }, 2030, 867)).ToList(); Assert.DoesNotContain(all, b => b.Text == "Influence on"); Assert.Contains(all, b => b.Text == "Hierarchy"); Assert.Contains(all, b => b.Do?.StartsWith("into:") == true);
    }
}
