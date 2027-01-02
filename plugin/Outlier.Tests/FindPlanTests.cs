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
        foreach (var (name, page) in Finds.Pages().Where(q => !q.Item1.StartsWith("reports-")))
            foreach (string what in Deep(page).SelectMany(b => new[] { b.Do, b.Act?.Along }).Where(s => !string.IsNullOrEmpty(s)).Distinct())
            {
                string verb = what.Split(':')[0]; if (verb is "cols" or "stay" or "act" or "sort" or "go" or "rule" or "undo" or "tick" or "tickall" or "mark" or "into" or "off" or "cmp") continue; all++;      // the menu of columns, what RecruitPages does itself, and what ReportRuleTests has
                var v = Finds.View("none"); v.Find.Open = v.Find.Sort = v.Find.Tab = "x"; v.Find.Show = 9; if (Press(v, what) == Did.None) bad.Add($"{name}: {what}");
            }
        Assert.True(all > 100); Assert.True(bad.Count == 0, string.Join("\n", bad));
    }

    [Fact]
    public void What_is_wanted_sets_what_counts()
    {
        var v = new RecruitView(); v.Find.Open = "when"; Assert.Equal(new[] { 3, 3, 2, 0, 1 }, v.Find.W); Assert.Equal(Did.Changed | Did.Keep, Press(v, "want:1")); Assert.Equal(new[] { 1, 1, 1, 3, 2 }, v.Find.W); Assert.Equal("", v.Find.Open); Assert.Equal(Did.None, Press(v, "want:3"));
    }

    // The team first; a place, its list; the same way back. What one search was limited to isn't carried over to another place, and is still there for the same one
    [Fact]
    public void From_the_team_to_a_place_and_back()
    {
        var f = Finds.Full(); var v = Finds.View(""); Bx Page() => FindPlan.Build(f, v, 2061, 889); string Keys() => string.Join(" ", Page().Kids.Select(k => k.Key)); Assert.Equal("strip steps team needed origins", Keys());
        Press(v, "pos:DM-R"); Assert.Equal("ask list rows foot case deeds", Keys()); Assert.Equal("Right defensive midfielder", FindPlan.At(f, v).Name); Press(v, "most:3000000"); Press(v, "age:25"); Press(v, "show:1"); string sel = FindPlan.Chosen(f, v).Sel?.P.Id;
        Press(v, "pos:"); Assert.Equal("strip steps team needed origins", Keys()); Press(v, "pos:DM-R"); Assert.Equal((3e6, 25, 1), (v.Find.Most, v.Find.Age, v.Find.Show)); Assert.Equal(sel, FindPlan.Chosen(f, v).Sel?.P.Id);
        Press(v, "pos:"); Press(v, "pos:ST"); Assert.Equal((double.NaN, 0, 0), (v.Find.Most, v.Find.Age, v.Find.Show)); Assert.Contains(FindPlan.Chosen(f, v).Sel.P, f.Of("ST").Targets);
        // the tactic has changed: a place that isn't there any more is the nearest of its position, or the team is shown
        v.Pos = "DM"; Assert.Equal(128, FindPlan.At(f, v).At.Mask); v.Pos = "DL"; Assert.Null(FindPlan.At(f, v)); Assert.Equal("", v.Pos);
    }

    [Fact]
    public void The_fee_and_the_lists()
    {
        var f = Finds.Full(); var v = Finds.View(); int Count() => FindPlan.Chosen(f, v).List.Count; int all = Count(); Press(v, "most:5000000"); Assert.InRange(Count(), 1, all - 1); Press(v, "most:0"); Assert.All(FindPlan.Chosen(f, v).List, c => Assert.True(c.P.Free)); Press(v, "most:"); Assert.Equal(all, Count());
        Press(v, "age:21"); Assert.All(FindPlan.Chosen(f, v).List, c => Assert.True(c.P.Age <= 21)); Press(v, "fresh"); Assert.Equal(all, Count());
        Press(v, "show:1"); Assert.All(FindPlan.Chosen(f, v).List, c => Assert.StartsWith("Better than", c.Verdict)); Press(v, "show:3"); Assert.All(FindPlan.Chosen(f, v).List, c => Assert.Equal("Not scouted yet", c.Verdict));
        Press(v, "show:0"); Press(v, "cut:1"); Assert.True(Count() > all);      // "Show Them": any fee
        int any = Count(); Press(v, "most:"); Assert.Equal(all, Count()); Press(v, "most:any"); Assert.Equal(any, Count()); string Words() => string.Join(" ", Deep(FindPlan.Build(f, v, 2061, 889).Kids.Find(k => k.Key == "ask")).Select(b => b.Text).Where(t => t != null)); Assert.Contains("for any fee", Words());
        Press(v, "most:5000000"); Assert.Contains("for up to \u00a35M", Words()); Press(v, "most:0"); Assert.Contains("on a free transfer", Words()); Press(v, "most:"); f.Purse.Transfer = 0; Assert.Contains("on a free transfer", Words()); f.Purse.Transfer = double.NaN; Assert.Contains("for any fee", Words());
        v.Find.Open = "fee"; foreach (double m in new[] { double.NaN, 0, 9e6 }) { f.Purse.Transfer = m; foreach (var (press, on) in new[] { ("most:", m > 0 ? "9M" : m == 0 ? "Free" : "Any fee"), ("most:0", "Free"), ("most:any", "Any fee") }) { Press(v, press); v.Find.Open = "fee"; var b = Assert.Single(Deep(FindPlan.Build(f, v, 2061, 889).Kids.Find(k => k.Key == "menu")), b => b.Fill == Olr.Picked); Assert.Contains(on, b.Kids[0].Text); } }      // one of the choices is always the one that holds
    }

    // The first of the list is beside it until somebody is pressed. The list is put in order once more when everybody at its top has been read, and the first was then the second (run of 0.58.2, ST)
    private static (Recruiting F, RecruitView V, Need N, string First, string Second) Reading()
    {
        var f = Finds.Full(); var v = Finds.View(); v.Sel = ""; var n = FindPlan.At(f, v); n.Read = false; var (_, l, sel) = FindPlan.Chosen(f, v); Assert.Equal(l[0].P.Id, sel.P.Id); return (f, v, n, l[0].P.Id, l[1].P.Id);
    }
    private static void Read(Recruiting f, Need n, string best)
    {
        foreach (var p in n.Targets) { var at = p.Id == best ? 20 : 2; foreach (string k in p.More.At.Keys.Concat(FindRule.Keys(n, new FindView())).Distinct().ToList()) p.More.At[k] = (at, at); p.More.In = true; if (p.Id == best) p.Now = p.Could = DealRule.Stars.Halves(10, 10); } n.Read = true;
    }
    [Fact]
    public void The_first_stays_the_one_beside_the_list_when_it_is_put_in_order_again()
    {
        var (f, v, n, first, second) = Reading(); Read(f, n, second); var (_, l, sel) = FindPlan.Chosen(f, v); Assert.Equal(second, l[0].P.Id); Assert.Equal(second, sel.P.Id); Assert.Equal(second, v.Sel);
        // pressed once, it is that one from then on, wherever it stands
        (f, v, n, first, second) = Reading(); Press(v, "sel:" + first); Read(f, n, second); (_, l, sel) = FindPlan.Chosen(f, v); Assert.Equal(second, l[0].P.Id); Assert.Equal(first, sel.P.Id);
        // the same after the page was left: whoever was beside the list is there again
        (f, v, n, first, second) = Reading(); FindPlan.Gone(v); Read(f, n, second); Assert.Equal(first, FindPlan.Chosen(f, v).Sel.P.Id);
        // an order of the page's own, with nobody pressed: its first. Figures that come in later move nobody
        (f, v, n, first, second) = Reading(); v.Find.OrderOf = ""; Assert.Equal(first, FindPlan.Chosen(f, v).Sel.P.Id); Press(v, "sort:age"); (_, l, sel) = FindPlan.Chosen(f, v); Assert.Equal(l[0].P.Id, sel.P.Id); sel.P.Age = 99; (_, l, _) = FindPlan.Chosen(f, v); Assert.Equal(sel.P.Id, FindPlan.Chosen(f, v).Sel.P.Id);
    }

    // Every place by itself: eleven cards, each with its own role, the two beside each other as well (owner 1 Jan 2027, on 0.57.0)
    [Fact]
    public void Eleven_places_each_with_its_own_role()
    {
        var f = Finds.Full(); var t = FindPlan.Build(f, Finds.View(""), 2061, 889).Kids.Find(k => k.Key == "team"); var cards = t.Kids.Where(k => k.Do != null).ToList(); Assert.Equal(11, cards.Count); Assert.Equal(11, cards.Select(c => c.Do).Distinct().Count());
        string Says(string place) => string.Join("|", Deep(cards.Find(c => c.Do == "pos:" + place)).Select(b => b.Text)); Assert.Contains("Deep-Lying Playmaker", Says("DM-L")); Assert.Contains("Box-to-Box Playmaker", Says("DM-R")); Assert.Contains("Overlapping", Says("DC-L")); Assert.Contains("Ball-Playing", Says("DC-C"));
        Assert.Equal(11, f.Needs.Where(n => n.Man != null).Select(n => n.Man).Distinct().Count());
        foreach (string tab in new[] { "", "DM-L" }) foreach (var (w, h) in new[] { (2061f, 889f), (1650f, 889f), (1483f, 889f), (1440f, 780f) }) Assert.DoesNotContain(Deep(FindPlan.Build(f, Finds.View(tab), w, h)), b => b.Text?.Contains("% known") == true || b.Text == "0% known");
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
        var f = Finds.Full(); var v = Finds.View(); var ids = FindPlan.Chosen(f, v).List.Select(c => c.P.Id).ToList(); var last = f.Of("DM-L").Targets.Find(p => p.Id == ids[^1]); last.Now = last.Could = DealRule.Stars.Halves(10, 10); last.Score = 99;
        Assert.Equal(ids, FindPlan.Chosen(f, v).List.Select(c => c.P.Id)); Press(v, "want:0"); Assert.Equal(ids, FindPlan.Chosen(f, v).List.Select(c => c.P.Id)); Press(v, "want:2"); FindPlan.Chosen(f, v); Press(v, "want:0"); Assert.True(FindPlan.Chosen(f, v).List.FindIndex(c => c.P.Id == ids[^1]) < ids.Count - 1);
        Press(v, "sort:age"); var ages = FindPlan.Chosen(f, v).List.Select(c => c.P.Age).ToList(); Assert.Equal(ages.OrderBy(a => a), ages);
    }

    // Any formation, each of the eleven by itself: nobody's card lies over another's, and all are on the pitch
    [Theory, InlineData("GK DR DL DC DC DM MC MC AMR AML ST"), InlineData("GK DC DC DC WBR WBL DM DM AMC AMC ST"), InlineData("GK DR DL DC DC MR ML MC MC ST ST"), InlineData("GK DR DL DC DC DM DM AMR AML AMC ST"), InlineData("GK DC DC DC WBR WBL MC MC MC ST ST"), InlineData("GK DC DC DC MR ML MC MC ST ST ST"),
     InlineData("GK DR DL DC DC MC MC MC AMR AML ST"), InlineData("GK DR DL DC DC DM MC AMC ST ST ST"), InlineData("GK DR DL DC DC DC MC MC MC MC ST")]
    public void The_places_on_the_pitch_are_clear_of_each_other(string eleven)
    {
        var f = new Recruiting { OwnIn = true }; int i = 0, k = 0; var l = eleven.Split(' ').ToList(); Assert.True(RecruitRule.FromTactic(f, l.Select(s => { int of = l.Count(x => x == s), at = l.Take(i).Count(x => x == s); return new TeamPlace { Slot = i++, With = Posn.Named(s).Mask | (of < 2 ? 0 : at * 2 < of - 1 ? Spots.LeftOf : at * 2 > of - 1 ? Spots.RightOf : 0) }; }).ToList()));
        foreach (var n in f.Needs) { var p = new Prospect { Ours = true, Id = "a" + k++, Mask = n.At.Mask, Words = n.At.Pill }; p.P.Name = p.P.Raw = "Aldo Grabowski-Lindqvist"; f.Own.Add(p); } RecruitRule.Settle(f); IpRule.Put(f, _ => (0, 0));
        foreach (var (w, h) in new[] { (2061f, 889f), (1650f, 889f), (1483f, 889f), (1440f, 780f) })
        {
            var t = FindPlan.Build(f, Finds.View(""), w, h).Kids.Find(b => b.Key == "team"); var at = t.Kids.Where(b => b.Do != null).ToList(); Assert.Equal(11, at.Count); foreach (var b in at) Assert.True(b.X >= 8 && b.Y >= 6 && b.X + b.W <= t.W - 8 && b.Y + b.H <= t.H - 6, $"{w}x{h} {b.Do} {b.X} {b.Y}");
            for (int a = 0; a < 11; a++) for (int c = a + 1; c < 11; c++) { var (p, q) = (at[a], at[c]); Assert.False(p.X < q.X + q.W + 4 && q.X < p.X + p.W + 4 && p.Y < q.Y + q.H && q.Y < p.Y + p.H, $"{w}x{h} {p.Do} and {q.Do}"); }
            // and on the small one in the choice of a place
            foreach (var mini in Deep(FindPlan.Build(f, Finds.View(f.Needs[0].Key, more: q => q.Open = "place"), w, h).Kids.Find(b => b.Key == "menu")).Where(b => b.Fill == Olr.Pitch)) { var pills = mini.Kids.Where(b => b.TipTitle != null).ToList(); Assert.Equal(11, pills.Count); for (int a = 0; a < 11; a++) for (int c = a + 1; c < 11; c++) { var (p, q) = (pills[a], pills[c]); Assert.False(p.X < q.X + q.W && q.X < p.X + p.W && p.Y < q.Y + q.H && q.Y < p.Y + p.H, $"small: {p.TipTitle} and {q.TipTitle}"); } }
        }
    }

    // Nobody is picked there: the player shown is our best for the place, and the page says so, in the words above and when pointed at
    [Fact]
    public void Where_nobody_is_picked_the_page_says_so()
    {
        string Said(Recruiting f, string key) => string.Join("|", Deep(FindPlan.Build(f, Finds.View(key), 2061, 889)).Select(b => b.Text)); const string now = "Your player", best = "Your best here", none = "Nobody is picked yet, so your best are shown";
        List<(string, string)> Tip(Recruiting f, string key) => Deep(FindPlan.Build(f, Finds.View(""), 2061, 889)).Single(b => b.Do == "pos:" + key && b.Tip != null).Tip;
        var f = Finds.Full(); Assert.Contains(now, Said(f, "DM-L")); Assert.DoesNotContain(best, Said(f, "DM-L")); Assert.Contains(best, Said(f, "AMC-R")); Assert.DoesNotContain(now, Said(f, "AMC-R"));
        Assert.DoesNotContain(none, Said(f, "")); Assert.Contains(Tip(f, "AMC-R"), t => t.Item1 == "Nobody is picked here yet"); Assert.DoesNotContain(Tip(f, "DM-L"), t => t.Item1 == "Nobody is picked here yet");
        foreach (var n in f.Needs) n.Open = true; Assert.Contains(none, Said(f, ""));
    }

    // A click that changes one thing makes few tiles again: the list keeps its rows, and the pitch and the filters stand
    [Fact]
    public void Choosing_another_player_leaves_the_rest_as_it_is()
    {
        var f = Finds.Full(); var v = Finds.View(); var a = FindPlan.Build(f, v, 2061, 889); Press(v, "sel:" + FindPlan.Chosen(f, v).List[2].P.Id); var b = FindPlan.Build(f, v, 2061, 889);
        var other = a.Kids.Zip(b.Kids).Where(q => Tree(q.First) != Tree(q.Second)).Select(q => q.First.Key).ToList(); Assert.Equal(new[] { "case", "deeds" }, other);
        static string Tree(Bx b) => string.Join(";", Deep(b).Select(q => $"{q.X},{q.Y},{q.W},{q.H},{q.Text},{q.Fill},{q.Sig},{q.Holds},{q.Do}"));
    }

    [Fact]
    public void What_is_chosen_is_kept()
    {
        var v = new FindView(); var q = new RecruitView(); Press(q, "want:2"); Press(q, "src:8"); Press(q, "cut:2"); v.Take(q.Find.Keep());
        Assert.Equal(q.Find.W, v.W); Assert.Equal((q.Find.Want, q.Find.From, q.Find.Cuts), (v.Want, v.From, v.Cuts)); v.Take("from=zz;;want=7"); Assert.Equal(Want.Cover, v.Want);
    }
}
