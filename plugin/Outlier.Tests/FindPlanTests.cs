using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using static Outlier.FindPress;

namespace Outlier.Tests;

// Find Players: what a press does, and that everything that can be pressed on the page is known to it. How the boxes lie is checked with
// the other recruitment pages (RecruitPagesTests).
[Collection("the scale")]      // compares colours of the chosen set, which ScaleTests changes
public class FindPlanTests
{
    private static IEnumerable<Bx> Deep(Bx b) { yield return b; foreach (var k in b.Every()) foreach (var q in Deep(k)) yield return q; }
    private static Did Press(RecruitView v, string what) { int c = what.IndexOf(':'); return Do(v, c < 0 ? what : what.Substring(0, c), c < 0 ? "" : what.Substring(c + 1)); }

    [Fact]
    public void Every_press_on_it_does_something()
    {
        var bad = new List<string>(); int all = 0;
        foreach (var (name, page) in Finds.Pages())
            foreach (string what in Deep(page).SelectMany(b => new[] { b.Do, b.Act?.Along }).Where(s => !string.IsNullOrEmpty(s)).Distinct())
            {
                string verb = what.Split(':')[0]; if (verb is "cols" or "stay" or "act" or "sort") continue; all++;      // the menu of columns, and what RecruitPages does itself
                var v = Finds.View("none"); v.Find.Open = v.Find.Sort = v.Find.Tab = "x"; if (Press(v, what) == Did.None) bad.Add($"{name}: {what}");
            }
        Assert.True(all > 100); Assert.True(bad.Count == 0, string.Join("\n", bad));
    }

    [Fact]
    public void What_is_wanted_sets_what_counts_and_each_can_be_changed()
    {
        var v = new RecruitView(); Assert.Equal(new[] { 3, 3, 2, 0, 1 }, v.Find.W); Assert.Equal(Did.Changed | Did.Keep, Press(v, "want:1")); Assert.Equal(new[] { 1, 1, 1, 3, 2 }, v.Find.W);
        Press(v, "weigh:3"); Assert.Equal(0, v.Find.W[3]); Press(v, "weigh:0"); Assert.Equal(2, v.Find.W[0]); Press(v, "weigh:"); Assert.Equal(new[] { 1, 1, 1, 3, 2 }, v.Find.W);
        v.Find.W = new[] { 0, 3, 0, 0, 0 }; Press(v, "weigh:1"); Assert.Equal(1, v.Find.W.Sum());
    }

    [Fact]
    public void The_list_shows_what_is_ticked()
    {
        var f = Finds.Full(); var v = Finds.View(); int Count() => FindPlan.Chosen(f, v).List.Count; int all = Count(); Assert.True(all >= 4);
        Press(v, "src:4"); int some = Count(); Assert.InRange(some, 1, all - 1); Press(v, "src:4"); Assert.Equal(all, Count()); Press(v, "cut:1"); Assert.True(Count() > all);
        foreach (int s in new[] { 1, 2, 4, 8 }) Press(v, "src:" + s); Assert.Equal(0, Count()); FindPlan.Build(f, v, 2061, 889);
    }

    [Fact]
    public void Turning_one_down_moves_on_to_the_next_and_can_be_taken_back()
    {
        var f = Finds.Full(); var v = Finds.View(); var (_, l, sel) = FindPlan.Chosen(f, v); string first = l[0].P.Id, second = l[1].P.Id; Assert.Equal(first, sel.P.Id); Press(v, "with:" + first);
        Assert.Equal(Did.Changed | Did.Turned, Press(v, "no:" + first)); Assert.Empty(v.Find.With); (_, l, sel) = FindPlan.Chosen(f, v); Assert.Equal(second, sel.P.Id); Assert.DoesNotContain(l, c => c.P.Id == first);
        Press(v, "no:" + first); (_, l, _) = FindPlan.Chosen(f, v); Assert.Contains(l, c => c.P.Id == first);
    }

    [Fact]
    public void Three_can_be_compared()
    {
        var v = Finds.View(); foreach (string id in new[] { "a", "b", "c" }) Assert.Equal(Did.Changed, Press(v, "with:" + id)); Assert.Equal(Did.None, Press(v, "with:d")); Press(v, "with:b"); Assert.Equal(new[] { "a", "c" }, v.Find.With);
    }

    // The list stands as it is while the same is looked for (no row moves under the mouse), and a column can put it in another order
    [Fact]
    public void The_order_is_steady_and_a_heading_changes_it()
    {
        var f = Finds.Full(); var v = Finds.View(); var ids = FindPlan.Chosen(f, v).List.Select(c => c.P.Id).ToList(); var last = f.Of("DM").Targets.Find(p => p.Id == ids[^1]); last.Now = last.Could = DealRule.Stars.Halves(10, 10); last.Score = 99;
        Assert.Equal(ids, FindPlan.Chosen(f, v).List.Select(c => c.P.Id)); Press(v, "want:0"); Assert.Equal(ids, FindPlan.Chosen(f, v).List.Select(c => c.P.Id)); Press(v, "want:2"); FindPlan.Chosen(f, v); Press(v, "want:0"); Assert.True(FindPlan.Chosen(f, v).List.FindIndex(c => c.P.Id == ids[^1]) < ids.Count - 1);
        Press(v, "sort:age"); var ages = FindPlan.Chosen(f, v).List.Select(c => c.P.Age).ToList(); Assert.Equal(ages.OrderBy(a => a), ages);
    }

    // Any formation: nobody's place lies over another's
    [Theory, InlineData("GK,DR,DC,DL,DM,MC,AMR,AML,ST"), InlineData("GK,DC,WBR,WBL,DM,AMC,ST"), InlineData("GK,DR,DC,DL,MR,MC,ML,ST"), InlineData("GK,DR,DC,DL,DM,MC,AMC,ST"), InlineData("GK,DC,WBR,WBL,DM,MC,AMC,AML,AMR,ST")]
    public void The_places_on_the_pitch_are_clear_of_each_other(string keys)
    {
        var f = new Recruiting { OwnIn = true }; foreach (string k in keys.Split(',')) { var n = new Need { At = Posn.Named(k), Mask = Posn.Named(k).Mask, Places = k is "DC" ? 3 : 2 }; for (int i = 0; i < 3; i++) { var p = new Prospect { Ours = true, Id = k + i }; p.P.Name = p.P.Raw = "Aldo Brandt"; n.Own.Add(p); } f.Needs.Add(n); }
        foreach (var (w, h) in new[] { (2061f, 889f), (1980f, 1067f), (1980f, 800f) })
        {
            var t = FindPlan.Build(f, Finds.View(keys.Split(',')[1]), w, h).Kids.Find(k => k.Key == "pitch"); var at = t.Kids.Where(k => k.Do != null).ToList(); Assert.Equal(f.Needs.Count, at.Count);
            // the pills: what is read. A face may reach a little behind the pill over it
            var pills = at.Select(b => (b.Do, X: b.X + b.Kids[^1].X, Y: b.Y + b.Kids[^1].Y, b.Kids[^1].W, b.Kids[^1].H)).ToList();
            for (int i = 0; i < pills.Count; i++) for (int j = i + 1; j < pills.Count; j++) { var (a, b) = (pills[i], pills[j]); Assert.False(a.X < b.X + b.W && b.X < a.X + a.W && a.Y < b.Y + b.H && b.Y < a.Y + a.H, $"{w}x{h} {a.Do} and {b.Do}"); }
        }
    }

    // A click that changes one thing makes few tiles again: the list keeps its rows, and the pitch and the filters stand
    [Fact]
    public void Choosing_another_player_leaves_the_rest_as_it_is()
    {
        var f = Finds.Full(); var v = Finds.View(); var a = FindPlan.Build(f, v, 2061, 889); Press(v, "sel:" + FindPlan.Chosen(f, v).List[2].P.Id); var b = FindPlan.Build(f, v, 2061, 889);
        var other = a.Kids.Zip(b.Kids).Where(q => Tree(q.First) != Tree(q.Second)).Select(q => q.First.Key).ToList(); Assert.Equal(new[] { "case" }, other);
        static string Tree(Bx b) => string.Join(";", Deep(b).Select(q => $"{q.X},{q.Y},{q.W},{q.H},{q.Text},{q.Fill},{q.Sig},{q.Holds},{q.Do}"));
    }

    [Fact]
    public void What_is_chosen_is_kept()
    {
        var v = new FindView(); var q = new RecruitView(); Press(q, "want:2"); Press(q, "weigh:0"); Press(q, "src:8"); Press(q, "cut:2"); Press(q, "way:1"); v.Take(q.Find.Keep());
        Assert.Equal(q.Find.W, v.W); Assert.Equal((q.Find.Want, q.Find.From, q.Find.Cuts, q.Find.Way), (v.Want, v.From, v.Cuts, v.Way)); v.Take("w=9;from=zz;;want=7"); Assert.Equal(q.Find.W, v.W); Assert.Equal(Want.Cover, v.Want);
    }
}
