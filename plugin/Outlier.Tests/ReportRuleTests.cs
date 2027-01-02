using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using static Outlier.FindPress;

namespace Outlier.Tests;

// Scout Reports: which reports wait, in what order, and what a decision does there and in Find Players' lists (ReportRule.cs), with what each press
// does (ReportPress), and what is on the page (ReportPage.cs)
[Collection("the scale")]      // compares colours of the chosen set, which ScaleTests changes
public class ReportRuleTests
{
    private static readonly string[] None = Array.Empty<string>();
    private static Recruiting Club(params (string Id, int Mask, string Grade, int Days, double Value)[] found)
    {
        var f = new Recruiting { OwnIn = true, FoundIn = true, Done = true, Today = (2034, 3, 10) }; f.Purse.Transfer = 50e6;
        var l = new List<TeamPlace> { new() { With = Posn.Named("GK").Mask }, new() { With = Posn.Named("DM").Mask | Spots.LeftOf }, new() { With = Posn.Named("DM").Mask | Spots.RightOf }, new() { With = Posn.Named("ST").Mask } };
        foreach (string s in new[] { "DR", "DL", "AMR", "AML", "AMC" }) l.Add(new() { With = Posn.Named(s).Mask }); l.Add(new() { With = Posn.Named("DC").Mask | Spots.LeftOf }); l.Add(new() { With = Posn.Named("DC").Mask | Spots.RightOf }); for (int i = 0; i < l.Count; i++) l[i].Slot = i;
        int k = 0; foreach (var (mask, now) in new[] { (1, 6), (128, 7), (128, 5), (16384, 6) }) { string n = new[] { "Kees Keeper", "Lars Left", "Rik Right", "Stan Striker" }[k]; var p = new Prospect { Ours = true, Id = "o" + k, Mask = mask, Words = Posn.Of(mask).Pill, Now = DealRule.Stars.Halves(now, now), Could = DealRule.Stars.Halves(now, now), Age = 25 }; p.P.Name = p.P.Raw = n; f.Own.Add(p); l[k].Id = p.Id; k++; }
        foreach (var q in found) { var p = new Prospect { Id = q.Id, Mask = q.Mask, Words = Posn.Of(q.Mask).Pill, By = By.Scouts, Grade = q.Grade, Days = q.Days, Lo = q.Value, Hi = q.Value, Age = 22, Now = DealRule.Stars.Halves(6, 6), Could = DealRule.Stars.Halves(8, 8), Tag = q.Id }; p.P.Name = p.P.Raw = "Player " + q.Id.ToUpperInvariant(); p.Club.Name = p.Club.Raw = "FC Somewhere"; f.Found.Add(p); }
        Assert.True(RecruitRule.FromTactic(f, l)); RecruitRule.Settle(f); RecruitRule.Share(f); IpRule.Put(f, _ => (0, 0)); return f;
    }
    private static Recruiting Five() => Club(("a", 128, "B", 3, 9e6), ("b", 128, "A", 20, 2e6), ("c", 16384, "A-", 1, 30e6), ("d", 1, "C", 8, 1e6), ("e", 128, "B+", 12, 5e6));
    private static Prospect Of(Recruiting f, string id) => f.Found.Find(p => p.Id == id);
    private static RecruitView View() { var v = new RecruitView(); v.Find.Front = true; return v; }
    private static string Ids(Recruiting f, RecruitView v) => string.Join(" ", FindPlan.Looked(f, v).Left.Select(i => i.P.Id));
    private static string Sel(Recruiting f, RecruitView v) => FindPlan.Looked(f, v).Sel?.P.Id ?? "";
    private static Did Press(Recruiting f, RecruitView v, string what) { int c = what.IndexOf(':'); var d = ReportPress.Do(f, v, c < 0 ? what : what.Substring(0, c), c < 0 ? "" : what.Substring(c + 1)); FindPlan.Looked(f, v); return d; }
    private static IEnumerable<Bx> Deep(Bx b) { yield return b; foreach (var k in b.Every()) foreach (var q in Deep(k)) yield return q; }

    // ---- which ------------------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void A_report_waits_until_it_is_decided_on()
    {
        var f = Five(); var v = View(); Assert.Equal(5, ReportRule.News(f, v.Find).Count);
        Of(f, "a").Listed = true; v.Find.Turned.Add("b"); Of(f, "c").Days = ReportRule.NewFor + 1; Of(f, "d").By = By.Data; Assert.Equal(new[] { "e" }, ReportRule.News(f, v.Find).Select(n => n.P.Id));
        // without a grade or stars there is no report; the day may be missing where there is a grade
        Of(f, "e").Grade = ""; Of(f, "e").Now = default; Assert.Empty(ReportRule.News(f, v.Find)); Of(f, "e").Grade = "B"; Of(f, "e").Days = -1; Assert.Single(ReportRule.News(f, v.Find));
    }

    [Fact]
    public void Kept_watching_it_comes_back_with_the_next_report()
    {
        var f = Five(); var v = View(); Press(f, v, "rule:w:a"); Assert.DoesNotContain("a", Ids(f, v)); var p = Of(f, "a"); Assert.True(p.Scouted);
        // days pass, the scout stays on the player: it doesn't come back; the scout is called off, still the same report: neither
        f.Today = (2034, 3, 20); p.Days = 13; Assert.DoesNotContain("a", Ids(f, v)); p.Scouted = false; Assert.DoesNotContain("a", Ids(f, v));
        // a report from after the decision
        p.Days = 2; Assert.Contains("a", Ids(f, v));
    }

    [Fact]
    public void A_player_is_beside_the_weaker_of_two_who_share_a_position()
    {
        var f = Five(); var i = FindPlan.Looked(f, View()).All.Find(q => q.P.Id == "a"); Assert.Equal("Rik Right", i.S.Best.P.Name); Assert.Equal("Better than Right", i.C.Verdict);
        // where nobody is picked there is nobody to be better than, and that place needs someone most
        f.Needs.Find(n => n.Slot == 1).Open = true; Assert.Equal(1, ReportRule.Against(f, f.Needs.Find(n => n.Slot == 2)).Slot);
    }

    // ---- in what order ------------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void The_order_is_the_grade_the_day_or_the_price()
    {
        var f = Five(); var v = View(); Assert.Equal("b c e a d", Ids(f, v)); Press(f, v, "order:1"); Assert.Equal("c a d e b", Ids(f, v)); Press(f, v, "order:2"); Assert.Equal("d b e a c", Ids(f, v)); Assert.Equal(Did.None, Press(f, v, "order:3")); Assert.Equal(Did.None, Press(f, v, "order:x"));
    }

    [Fact]
    public void Nothing_moves_under_the_mouse_while_the_page_is_open()
    {
        var f = Five(); var v = View(); Assert.Equal("b c e a d", Ids(f, v)); Of(f, "d").Grade = "A+"; Assert.Equal("b c e a d", Ids(f, v));
        // somebody new comes after those who were there; opened again, they stand in order
        Of(f, "b").Days = 99; Ids(f, v); Of(f, "b").Days = 1; Assert.Equal("b c e a d", Ids(f, v)); v.Find.Rep.Round++; Assert.Equal("d b c e a", Ids(f, v));
    }

    [Fact]
    public void They_can_be_looked_at_by_position_and_by_focus()
    {
        var f = Five(); var v = View(); foreach (string id in new[] { "a", "c" }) Of(f, id).Hunts.Add(new Hunt { Name = "Two in midfield" }); var all = FindPlan.Looked(f, v).All;
        Assert.Equal(5, ReportRule.Positions(all).Sum(p => p.Count)); Assert.Equal(3, ReportRule.Positions(all).Single(p => p.Name == "DM").Count); Assert.Equal(new[] { ("Two in midfield", 2), ("No focus", 3) }, ReportRule.Focuses(all).Select(q => (q.Name, q.Count)));
        Press(f, v, "pos:DM"); Assert.Equal("b e a", Ids(f, v)); Press(f, v, "focus:Two in midfield"); Assert.Equal("a", Ids(f, v)); Press(f, v, "focus:-"); Assert.Equal("b e", Ids(f, v)); Press(f, v, "all"); Assert.Equal("b c e a d", Ids(f, v));
        // the last one for a position is decided on: the page says so, and doesn't jump to other positions by itself
        Press(f, v, "pos:GK"); Press(f, v, "rule:n:d"); Assert.Equal("", Ids(f, v)); var page = FindPlan.Reports(f, v, 2061, 889); Assert.Contains(Deep(page), b => b.Text == "No reports left for GK"); Assert.Contains(Deep(page), b => b.Do == "all:"); Press(f, v, "undo"); Assert.Equal("d", Ids(f, v));
    }

    // An attribute FM only knows between two numbers reads the same beside yours as in the list of all, and isn't called better unless it is known well enough
    [Fact]
    public void An_attribute_known_from_to_says_so_beside_yours_too()
    {
        var f = Five(); var v = View(); v.Find.Rep.Sel = "b"; var it = FindPlan.Looked(f, v).Sel; Assert.Equal("b", it.P.Id); var keys = it.S.Keys; var mine = it.S.Best; foreach (var k in keys) mine.More.At[k] = (5, 5);
        it.P.More.At[keys[0]] = (8, 15); it.P.More.At[keys[1]] = (11, 13); it.P.More.At[keys[2]] = (1, 20);
        var all = Deep(FindPlan.Reports(f, v, 2061, 889)).ToList(); Assert.Equal(2, all.Count(b => b.Text == "8-15")); Assert.Equal(2, all.Count(b => b.Text == "11-13")); Assert.DoesNotContain(all, b => b.Text is "1-20" or "12");
        Assert.DoesNotContain(all, b => b.Text == "8-15" && b.Ink == Olr.GoodText); Assert.Contains(all, b => b.Text == "11-13" && b.Ink == Olr.GoodText);
    }

    // Once everything has been read the reports are put in order again. The one on the page isn't changed for another then: a press meant for it would be a decision on somebody else
    [Fact]
    public void The_report_on_the_page_stays_the_first_when_the_rest_has_been_read()
    {
        var f = Five(); f.Done = false; var v = View(); string one = Sel(f, v), other = Ids(f, v).Split(' ')[2]; Assert.Equal(one, Ids(f, v).Split(' ')[0]); Of(f, other).Grade = "A+"; f.Done = true; Assert.Equal(one, Sel(f, v)); Assert.Equal(new[] { one, other }, Ids(f, v).Split(' ').Take(2));
        // somebody who was pressed stays too, at the place the order gives
        f = Five(); f.Done = false; v = View(); FindPlan.Looked(f, v); Press(f, v, "sel:" + other); Of(f, one).Grade = "A+"; f.Done = true; Assert.Equal(other, Sel(f, v)); Assert.Equal(one, Ids(f, v).Split(' ')[0]);
        // opened again: the best first, nobody is kept at the top
        f = Five(); f.Done = false; v = View(); FindPlan.Looked(f, v); Of(f, other).Grade = "A+"; f.Done = true; v.Find.Rep.Round++; Assert.Equal(other, Ids(f, v).Split(' ')[0]); Assert.Equal(one, Sel(f, v));
    }

    // A menu says itself what puts it away: a press beside it, and Escape (EscapeKey)
    [Fact]
    public void Every_menu_of_both_pages_says_what_puts_it_away()
    {
        var f = Finds.Full(); int menus = 0;
        foreach (bool front in new[] { false, true }) foreach (string open in front ? new[] { "pos", "focus", "order", "cols" } : new[] { "place", "role", "out", "when", "fee", "age", "more", "leagues", "cols" })
        {
            var v = Finds.View(); v.Find.Front = front; v.Find.Rep.List = open == "cols"; Bx Page() => front ? FindPlan.Reports(f, v, 2061, 889) : FindPlan.Build(f, v, 2061, 889);
            void Do(string what) { if (what.StartsWith("cols:")) FindPlan.Pressed(v, what.Substring(5), 2061, out _); else if (front) Press(f, v, what); else FindPress.Do(v, what.Substring(0, what.IndexOf(':')), what.Substring(what.IndexOf(':') + 1)); }
            Assert.DoesNotContain(Page().Kids, k => k.Key == "menu"); Do(open == "cols" ? "cols:button:300:100" : "open:" + open); var menu = Page().Kids.Find(k => k.Key == "menu"); if (menu == null) { Assert.Equal("focus", open); continue; }
            menus++; Assert.False(string.IsNullOrEmpty(menu.Do), open); Do(menu.Do); Assert.DoesNotContain(Page().Kids, k => k.Key == "menu");
        }
        Assert.InRange(menus, 12, 13);
    }

    // Somebody who decides quickly has gone on by the time FM is known to have said no: that one comes back to its place, is named, and what was decided since stays as it is
    [Fact]
    public void What_FM_did_not_take_comes_back_though_more_was_decided_since()
    {
        var f = Five(); var v = View(); var m = v.Find.Rep.Marks; string before = Ids(f, v), one = Sel(f, v); Press(f, v, "rule:w:" + one); var first = m.Last; string two = Sel(f, v); Press(f, v, "rule:s:" + two); var last = m.Last; Assert.NotSame(first, last); Assert.DoesNotContain(one, Ids(f, v));
        ReportRule.Refused(f, v.Find, m, first, new[] { one }); v.Find.Rep.Stamp = -1; Assert.Contains(one, Ids(f, v).Split(' ')); Assert.Equal(before.Split(' ').Where(i => i != two), Ids(f, v).Split(' ')); Assert.False(v.Find.Done.ContainsKey(one)); Assert.False(Of(f, one).Scouted);
        Assert.Same(last, m.Last); Assert.False(last.Failed); Assert.True(Of(f, two).Listed); string says = "FM didn\u2019t take " + Of(f, one).P.Name;
        foreach (string list in new[] { "0", "1" }) { Press(f, v, "list:" + list); Assert.Contains(Deep(FindPlan.Reports(f, v, 2061, 889)), b => b.Text == says); }
        // the last can still be taken back, and the name goes once there is a decision on that one
        Press(f, v, "undo:"); Assert.False(Of(f, two).Listed); Press(f, v, "list:0"); Assert.Contains(Deep(FindPlan.Reports(f, v, 2061, 889)), b => b.Text == says); Press(f, v, "rule:n:" + one); Assert.Empty(m.Missed); Assert.DoesNotContain(Deep(FindPlan.Reports(f, v, 2061, 889)), b => b.Text == says);
    }

    // Keep Watching waits for FM's button: where it can't be pressed the page does nothing either. The others are the page's own press, and go to FM as its menu sends them (FmOrder)
    [Fact]
    public void Keep_Watching_only_counts_once_FM_has_it()
    {
        var f = Five(); var v = View(); foreach (var p in f.Found) p.Tag ??= p.Id; IEnumerable<FmAct> Acts() => Deep(FindPlan.Reports(f, v, 2061, 889)).Where(b => b.Act is { Along: not "" }).Select(b => b.Act); var a = Assert.Single(Acts()); Assert.Equal(("rule:w:b", RecruitDraw.Do.Scout), (a.Along, a.Id)); Assert.True(a.Sent);
        foreach (string how in new[] { "s", "n", "w" }) { Press(f, v, $"rule:{how}:{Sel(f, v)}"); Assert.Single(Acts()); Assert.Contains(Deep(FindPlan.Reports(f, v, 2061, 889)), b => b.Do == "undo:"); }
    }

    // The page, its reading and its columns ask one after the other: for the same facts they are judged once
    [Fact]
    public void The_same_facts_are_judged_once()
    {
        var f = Five(); var v = View(); v.Find.Rep.Stamp = 7; var one = FindPlan.Looked(f, v).All; Assert.Same(one, FindPlan.Looked(f, v).All); Press(f, v, "rule:n:b"); v.Find.Rep.Stamp = 8; Assert.Equal("c e a d", Ids(f, v)); Assert.NotSame(one, FindPlan.Looked(f, v).All);
        var g = Five(); Assert.Equal(4, FindPlan.Looked(g, v).All.Count); Assert.All(FindPlan.Looked(g, v).All, i => Assert.Contains(i.P, g.Found));
    }

    // ---- a decision ---------------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void A_decision_goes_straight_to_the_next()
    {
        var f = Five(); var v = View(); Assert.Equal("b", Sel(f, v)); var did = Press(f, v, "rule:s:b"); Assert.Equal(Did.Changed | Did.Turned | Did.Ruled, did); Assert.Equal("c", Sel(f, v)); Assert.True(Of(f, "b").Listed); Assert.Equal("c e a d", Ids(f, v));
        // from the middle, the one after it; from the end, the one before
        Press(f, v, "sel:a"); Press(f, v, "rule:n:a"); Assert.Equal("d", Sel(f, v)); Press(f, v, "rule:w:d"); Assert.Equal("e", Sel(f, v)); Press(f, v, "rule:n:e"); Press(f, v, "rule:n:c"); Assert.Equal("", Sel(f, v)); Assert.Empty(FindPlan.Looked(f, v).All);
        Assert.Contains(Deep(FindPlan.Reports(f, v, 2061, 889)), b => b.Text == "No reports left to decide on");
    }

    [Theory] [InlineData("s")] [InlineData("w")] [InlineData("n")]
    public void It_can_be_taken_back(string how)
    {
        var f = Five(); var v = View(); Ids(f, v); Press(f, v, "sel:e"); Press(f, v, $"rule:{how}:e"); Assert.DoesNotContain("e", Ids(f, v)); Assert.Equal("Player E", v.Find.Rep.Marks.Last.Name);
        Assert.Equal(Did.Changed | Did.Turned | Did.Undone, Press(f, v, "undo")); Assert.Equal("b c e a d", Ids(f, v)); Assert.Equal("e", Sel(f, v)); var p = Of(f, "e"); Assert.False(p.Listed || p.Scouted || v.Find.No("e")); Assert.Null(v.Find.Rep.Marks.Last); Assert.Equal(Did.None, Press(f, v, "undo"));
    }

    // Only what the decision changed is changed back
    [Fact]
    public void Who_was_watched_before_stays_watched()
    {
        var f = Five(); var v = View(); Of(f, "a").Scouted = true; Assert.Contains("a", Ids(f, v)); Press(f, v, "rule:w:a"); Assert.Empty(v.Find.Rep.Marks.Last.New); Assert.Empty(ReportRule.ToDo(f, Fate.Watch, new[] { "a" })); Press(f, v, "undo"); Assert.True(Of(f, "a").Scouted); Assert.Contains("a", Ids(f, v));
    }

    [Fact]
    public void Several_at_once_from_the_list()
    {
        var f = Five(); var v = View(); Press(f, v, "list:1"); Assert.True(v.Find.Rep.List); Press(f, v, "tick:a"); Press(f, v, "tick:c"); Press(f, v, "tick:e"); Press(f, v, "tick:c"); Assert.Equal(new[] { "a", "e" }, v.Find.Rep.Marks.On);
        Of(f, "a").Scouted = true; Assert.Equal(new[] { "e" }, ReportRule.ToDo(f, Fate.Watch, v.Find.Rep.Marks.On).Select(p => p.Id)); Press(f, v, "rule:w:*"); Assert.Equal("b c d", Ids(f, v)); Assert.Equal("2 players", v.Find.Rep.Marks.Last.Name); Assert.Empty(v.Find.Rep.Marks.On);
        Press(f, v, "undo"); Assert.Equal("b c e a d", Ids(f, v)); Press(f, v, "tickall"); Assert.Equal(5, v.Find.Rep.Marks.On.Count); Press(f, v, "tickall"); Assert.Empty(v.Find.Rep.Marks.On); Assert.Equal(Did.None, Press(f, v, "rule:s:*")); Press(f, v, "mark:b"); Press(f, v, "tickall"); Assert.Equal(5, v.Find.Rep.Marks.On.Count);
    }

    // The page is left and opened again between the decision and Undo: the order is made anew without that player, who still goes back to the old place and not to the end (run of 0.59.0: 22 of 22)
    [Theory] [InlineData("s")] [InlineData("w")] [InlineData("n")]
    public void Taken_back_after_a_look_elsewhere_it_stands_where_it_stood(string how)
    {
        var f = Five(); var v = View(); Assert.Equal("b c e a d", Ids(f, v)); Press(f, v, "sel:c"); Press(f, v, $"rule:{how}:c"); v.Find.Rep.Round++; Assert.Equal("b e a d", Ids(f, v)); Press(f, v, "undo"); Assert.Equal("b c e a d", Ids(f, v)); Assert.Equal("c", Sel(f, v));
        // several, the first and the last among them; and those FM didn't take
        Press(f, v, "list:1"); foreach (string id in new[] { "b", "a", "d" }) Press(f, v, "tick:" + id); Press(f, v, $"rule:{how}:*"); var r = v.Find.Rep.Marks.Last; v.Find.Rep.Round++; Assert.Equal("c e", Ids(f, v)); Press(f, v, "undo"); Assert.Equal("b c e a d", Ids(f, v));
        if (how == "n") return; Press(f, v, "tick:b"); Press(f, v, $"rule:{how}:*"); r = v.Find.Rep.Marks.Last; v.Find.Rep.Round++; Ids(f, v); ReportRule.Refused(f, v.Find, v.Find.Rep.Marks, r, new[] { "b" }); Assert.Equal("b c e a d", Ids(f, v));
        // somebody new while the page is open still comes at the end
        Of(f, "e").Listed = true; v.Find.Rep.Round++; Ids(f, v); Of(f, "e").Listed = false; Assert.Equal("b c a d e", Ids(f, v));
    }

    // The owner 2 Jan 2027, on 0.59.1: "Rows should interact like FM lists, where you can click a row to highlight it, shift+click to highlight between clicks, and ctrl+click to highlight multiple rows."
    [Fact]
    public void A_click_takes_one_row_Ctrl_adds_to_it_and_Shift_takes_those_between()
    {
        Assert.Equal(new[] { "mark", "add", "upto", "addto" }, new[] { ReportRule.Way(false, false), ReportRule.Way(true, false), ReportRule.Way(false, true), ReportRule.Way(true, true) });
        var f = Five(); var v = View(); Press(f, v, "list:1"); Assert.Equal("b c e a d", Ids(f, v)); string On(string press) { Press(f, v, press); return string.Join(" ", v.Find.Rep.Marks.On); }
        Assert.Equal("c", On("mark:c")); Assert.Equal("a", On("mark:a")); Assert.Equal("a b", On("add:b")); Assert.Equal("b", On("add:a"));
        // from the row that was pressed last, also one that was taken off with Ctrl; the next Shift begins at the same row, to either side
        Assert.Equal("c e a", On("upto:c")); Assert.Equal("a d", On("upto:d")); Assert.Equal("a", On("upto:a")); Assert.Equal("e", On("mark:e")); Assert.Equal("b c e", On("upto:b"));
        // with both what is between is added to what there is
        On("mark:b"); On("add:a"); Assert.Equal("b a d", On("addto:d")); Assert.Equal("d", On("mark:d"));
        // the tick box is the same as Ctrl, and a place to begin at
        Assert.Equal("d b", On("tick:b")); Assert.Equal("b c e", On("upto:e"));
        Assert.Equal(Did.None, Press(f, v, "mark:x")); Assert.Equal(Did.None, Press(f, v, "upto:x")); Assert.Equal("b c e", string.Join(" ", v.Find.Rep.Marks.On));
    }

    // In another order those between are the ones that stand there now; where the row it began at has gone, and before the first press, Shift is a click
    [Fact]
    public void Shift_goes_by_the_list_as_it_stands()
    {
        var f = Five(); var v = View(); Press(f, v, "list:1"); var m = v.Find.Rep.Marks; Press(f, v, "upto:a"); Assert.Equal(new[] { "a" }, m.On);
        Press(f, v, "sort:value"); Assert.Equal("c a e b d", Ids(f, v)); Assert.Equal(new[] { "a" }, m.On); Press(f, v, "upto:b"); Assert.Equal(new[] { "a", "e", "b" }, m.On);
        Press(f, v, "mark:e"); Press(f, v, "rule:n:*"); Assert.Empty(m.On); Press(f, v, "upto:d"); Assert.Equal(new[] { "d" }, m.On);
        // the other page is another list, and so is another position
        Press(f, v, "list:0"); Assert.Empty(m.On); Press(f, v, "list:1"); Press(f, v, "upto:a"); Assert.Equal(new[] { "a" }, m.On);
    }

    // A click no longer leaves the list. Twice on the same row, or the button for the one that is selected, opens its report
    [Fact]
    public void Twice_on_a_row_opens_the_report()
    {
        var m = new Ticked(); Assert.False(ReportRule.Twice(m, "a", 10f)); Assert.True(ReportRule.Twice(m, "a", 10.3f)); Assert.False(ReportRule.Twice(m, "a", 10.5f)); Assert.False(ReportRule.Twice(m, "b", 10.6f)); Assert.False(ReportRule.Twice(m, "b", 11.3f)); Assert.True(ReportRule.Twice(m, "b", 11.5f));
        var f = Five(); var v = View(); Press(f, v, "list:1"); Press(f, v, "mark:e"); Assert.True(v.Find.Rep.List); IEnumerable<Bx> All() => Deep(FindPlan.Reports(f, v, 2061, 889));
        Assert.Contains(All(), b => b.Do == "row:e" && b.Kids.Exists(k => k.Text == "Open Report")); Press(f, v, "add:a"); Assert.DoesNotContain(All(), b => b.Do?.StartsWith("row:") == true);
        Press(f, v, "mark:a"); Press(f, v, "list:0"); Assert.Equal("a", Sel(f, v));      // one at a time begins with the one that was selected
    }

    // What is selected is lit as a row, and who stands beside the list has a line at the left: two things, each to be seen without the other
    [Fact]
    public void A_selected_row_is_lit()
    {
        foreach (bool front in new[] { true, false })
        {
            var f = front ? Five() : Finds.Full(); var v = front ? View() : Finds.View(); v.Find.Rep.List = true; var m = front ? v.Find.Rep.Marks : v.Find.Marks; Bx Page() => front ? FindPlan.Reports(f, v, 2061, 889) : FindPlan.Build(f, v, 2061, 889); Page(); string id = m.Seen[1]; Bx Row() => Deep(Page()).First(b => b.Do == "mark:" + id);
            Assert.Null(Row().Fill); ReportPress.Common(f, v.Find, m, "mark", id, out _); Assert.Equal(Olr.Picked, Row().Fill); Assert.True(Row().Pick == null || Row().PickLine);
        }
    }

    // Who is beside Find Players' list is the one pressed last, whatever else is selected
    [Fact]
    public void A_click_shows_the_player_beside_the_list()
    {
        var f = Finds.Full(); var v = Finds.View(); FindPlan.Chosen(f, v); var s = v.Find.Marks.Seen.ToList(); Did P(string what) { int c = what.IndexOf(':'); var d = FindPress.Do(v, what.Substring(0, c), what.Substring(c + 1), f); FindPlan.Chosen(f, v); return d; }
        Assert.Equal(Did.Changed, P("mark:" + s[3])); Assert.Equal(s[3], v.Sel); Assert.Equal(Did.None, P("mark:" + s[3])); P("upto:" + s[1]); Assert.Equal(s[1], v.Sel); Assert.Equal(new[] { s[1], s[2], s[3] }, v.Find.Marks.On); P("add:" + s[5]); Assert.Equal(s[5], v.Sel); P("add:" + s[2]); Assert.Equal(s[5], v.Sel); Assert.Equal(new[] { s[1], s[3], s[5] }, v.Find.Marks.On);
    }

    // With clicks somebody is nearly always selected: what was decided last, its way back and what FM didn't take are still said
    [Theory] [InlineData(2061f, true)] [InlineData(1483f, true)] [InlineData(2061f, false)] [InlineData(1483f, false)]
    public void The_last_decision_stays_in_sight_with_others_selected(float w, bool front)
    {
        var f = front ? Five() : Finds.Full(); var v = front ? View() : Finds.View(); v.Find.Rep.List = true; var m = front ? v.Find.Rep.Marks : v.Find.Marks; List<Bx> Foot() => Deep((front ? FindPlan.Reports(f, v, w, 889) : FindPlan.Build(f, v, w, 889)).Kids.Find(k => k.Key == "foot")).ToList(); Assert.Contains(Foot(), b => b.Text == "None selected");
        string a = m.Seen[0], c = m.Seen[2]; ReportPress.Common(f, v.Find, m, "rule", "s:" + a, out _); ReportPress.Common(f, v.Find, m, "mark", c, out _); var l = Foot(); Assert.Contains(l, b => b.Text == "1 selected"); Assert.Contains(l, b => b.Do == "undo:"); Assert.Contains(l, b => b.Text?.Contains("hortlisted") == true);
        ReportRule.Refused(f, v.Find, m, m.Last, new[] { a }); l = Foot(); Assert.Contains(l, b => b.Text == "1 selected"); Assert.Contains(l, b => b.Text?.StartsWith("FM didn\u2019t take") == true && b.Ink == Olr.Amber); Assert.DoesNotContain(l, b => b.Do == "undo:");
    }

    // ---- any shortlist ------------------------------------------------------------------------------------------------------------------------

    private static void Lists(RecruitView v) => v.Find.Lists = new() { new Listing { Name = "Main Shortlist", Count = 24, Open = true }, new Listing { Name = "Loan Targets", Count = 3 }, new Listing { Name = "Free: summer", Count = 0 } };

    // The owner 2 Jan 2027, on 0.59.1: "You should be able to add the selected player(s) to any given shortlist, not just FM's own."
    [Fact]
    public void Those_selected_go_onto_the_shortlist_that_is_chosen()
    {
        var f = Five(); var v = View(); Lists(v); Press(f, v, "list:1"); Press(f, v, "mark:b"); Press(f, v, "add:e"); var m = v.Find.Rep.Marks; Press(f, v, "open:to:*"); Assert.Equal("to:*", v.Find.Rep.Open);
        List<Bx> Menu() => Deep(FindPlan.Reports(f, v, 2061, 889).Kids.Find(k => k.Key == "menu")).ToList(); Assert.Equal(new[] { "into:*|Main Shortlist", "into:*|Loan Targets", "into:*|Free: summer", "go:Lists" }, Menu().Select(b => b.Do).Where(d => d != null && d != "open:" && d != "stay")); Assert.Contains(Menu(), b => b.Text == "Add 2 players to");
        Assert.Equal(Did.Changed | Did.Turned | Did.Ruled, Press(f, v, "into:*|Free: summer")); Assert.Equal("", v.Find.Rep.Open); Assert.Equal(("Free: summer", "2 players"), (m.Last.To, m.Last.Name)); Assert.Equal(new[] { "b", "e" }, m.Last.New); Assert.True(Of(f, "b").Listed); Assert.Equal("c a d", Ids(f, v)); Assert.Equal("Shortlisted in Free: summer", ReportRule.Fared(m.Last));
        Press(f, v, "undo"); Assert.False(Of(f, "b").Listed); Assert.Equal("b c e a d", Ids(f, v));
        // the button beside it is the one that is open in FM, as before
        Press(f, v, "rule:s:b"); Assert.Equal("", m.Last.To); Assert.Equal("Shortlisted", ReportRule.Fared(m.Last));
    }

    // Somebody who is on a shortlist can go onto another one. Taken back, or not taken by FM, they are still on the first
    [Fact]
    public void Who_is_on_a_shortlist_can_go_onto_another()
    {
        var f = Finds.Full(); var v = Finds.View(); Lists(v); FindPlan.Chosen(f, v); var m = v.Find.Marks; string id = m.Seen[1]; var p = Of(f, id); p.Listed = true; v.Sel = id; var page = FindPlan.Build(f, v, 2061, 889); Assert.Contains(Deep(page), b => b.Do == "off:s:" + id); Assert.Contains(Deep(page), b => b.Do == "open:to:" + id);
        FindPress.Do(v, "open", "to:" + id, f); Assert.Contains(Deep(FindPlan.Build(f, v, 2061, 889)), b => b.Do == $"into:{id}|Loan Targets"); FindPress.Do(v, "into", id + "|Loan Targets", f); Assert.Equal("", v.Find.Open); Assert.Equal(new[] { id }, m.Last.New); Assert.True(p.Listed); Assert.Equal(("Loan Targets", true), v.Find.Put[id]);
        FindPress.Do(v, "undo", "", f); Assert.True(p.Listed); Assert.Empty(v.Find.Put); FindPress.Do(v, "into", id + "|Loan Targets", f); ReportRule.Refused(f, v.Find, m, m.Last, new[] { id }); Assert.True(p.Listed); Assert.Empty(v.Find.Put); Assert.Equal("FM added nobody to Loan Targets", ReportRule.Fared(m.Last));
        // off it again: off the one we put them on, which needn't be the one that is open
        FindPress.Do(v, "into", id + "|Loan Targets", f); Assert.Equal("Loan Targets", ReportRule.On(v.Find, id)); FindPress.Do(v, "off", "s:" + id, f); Assert.False(p.Listed); Assert.Equal("", ReportRule.On(v.Find, id));
    }

    // FM tells how many are on the list, not who was on it before: some of them new is said as that
    [Fact]
    public void Some_of_them_were_on_it_already()
    {
        var r = new Ruling { Fate = Fate.Short, To = "Loan Targets", Ids = { "a", "b", "c" }, Rose = 2 }; Assert.Equal("Shortlisted in Loan Targets, 2 new", ReportRule.Fared(r)); r.Rose = 3; Assert.Equal("Shortlisted in Loan Targets", ReportRule.Fared(r));
    }

    // FM hasn't said yet which there are: the menu says so, and the way to FM's own page is there
    [Theory] [InlineData(2061f)] [InlineData(1483f)]
    public void The_menu_of_shortlists_stands_over_its_button(float w)
    {
        foreach (bool front in new[] { true, false }) foreach (bool list in new[] { true, false }) foreach (bool known in new[] { true, false })
        {
            var f = front ? Five() : Finds.Full(); var v = front ? View() : Finds.View(); v.Find.Rep.List = list; if (known) Lists(v); Bx Page() => front ? FindPlan.Reports(f, v, w, 889) : FindPlan.Build(f, v, w, 889); Page(); var m = front ? v.Find.Rep.Marks : v.Find.Marks; bool many = front == list; if (!front && list) continue;
            if (many || !front) ReportPress.Common(f, v.Find, m, "mark", m.Seen[0], out _); string open = Deep(Page()).Select(b => b.Do).First(d => d?.StartsWith("open:to:") == true && (d == "open:to:*") == (front && list || !front)); if (front) v.Find.Rep.Open = open.Substring(5); else v.Find.Open = open.Substring(5);
            var page = Page(); var menu = page.Kids.Find(k => k.Key == "menu"); var box = menu.Kids.Single(); Assert.True(box.Y >= 8 && box.Y + box.H <= 889 - 50 && box.X + box.W <= w, $"{front} {list} {known}: {box.X} {box.Y} {box.W} {box.H}"); Assert.Contains(Deep(menu), b => b.Do == "go:Lists"); Assert.Equal(!known, Deep(menu).Any(b => b.Text?.StartsWith("Reading") == true));
        }
    }

    // FM keeps a list of its own of those you aren't interested in. Where it doesn't take somebody, the page keeps the decision all the same and says that it is only here
    [Fact]
    public void Not_Interested_stays_here_where_FM_does_not_take_it()
    {
        var f = Five(); var v = View(); var m = v.Find.Rep.Marks; Press(f, v, "rule:n:b"); ReportRule.Refused(f, v.Find, m, m.Last, new[] { "b" }); Assert.True(v.Find.No("b")); Assert.DoesNotContain("b", Ids(f, v)); Assert.Empty(m.Missed); Assert.Equal("Player B", m.Last.Name);
        foreach (string list in new[] { "0", "1" }) { Press(f, v, "list:" + list); Assert.Contains(Deep(FindPlan.Reports(f, v, 2061, 889)), b => b.Text?.EndsWith("ot interested, only in Outlier") == true); } Press(f, v, "list:0"); Assert.Contains(Deep(FindPlan.Reports(f, v, 1483, 889)), b => b.Text == "Only in Outlier"); Press(f, v, "undo"); Assert.False(v.Find.No("b"));
        // who is on FM's list already needs nothing of FM; taken back, the page looks again though FM's list was read before
        v.Find.Fms.Add("b"); Press(f, v, "rule:n:b"); Assert.Empty(m.Last.New); m.Last.New.Add("b"); Press(f, v, "undo"); Assert.False(v.Find.No("b")); Assert.Contains("b", v.Find.Back); Press(f, v, "rule:n:b"); Assert.DoesNotContain("b", v.Find.Back); Assert.True(v.Find.No("b"));
    }

    // FM's own list is the one that counts for those who are on it; ours has the rest
    [Fact]
    public void FMs_list_of_those_turned_down_counts()
    {
        var v = new FindView(); v.Turned.UnionWith(new[] { "a", "b" }); Assert.True(ReportRule.OfFms(v, new() { "a", "c" }, true, new string[0])); Assert.Equal(new[] { "b" }, v.Turned); Assert.True(v.No("a") && v.No("b") && v.No("c")); Assert.False(ReportRule.OfFms(v, new() { "a", "c" }, true, new string[0]));
        // taken off it in FM: looked at again. Only some of the names have come, or it was put there since FM was asked: it stays
        Assert.False(ReportRule.OfFms(v, new() { "c" }, false, new string[0])); Assert.True(v.No("a")); Assert.False(ReportRule.OfFms(v, new() { "c" }, true, new[] { "a", "x" })); Assert.True(ReportRule.OfFms(v, new() { "c" }, true, new string[0])); Assert.False(v.No("a") || v.No("x"));
        // taken back here and FM has it still; once FM hasn't, nothing is remembered of it
        v.Fms.Remove("c"); v.Back.Add("c"); ReportRule.OfFms(v, new() { "c" }, true, new string[0]); Assert.False(v.No("c")); Assert.Contains("c", v.Back); ReportRule.OfFms(v, new(), true, new string[0]); Assert.Empty(v.Back); Assert.True(v.No("b"));
    }

    // FM keeps somebody who was to be let go: it is as FM has it, and the page says so
    [Fact]
    public void What_FM_does_not_undo_is_as_FM_has_it()
    {
        var f = Five(); var v = View(); var m = v.Find.Rep.Marks; Press(f, v, "rule:s:b"); Press(f, v, "undo"); Assert.Contains("b", Ids(f, v)); ReportRule.Stays(f, v.Find, m, Fate.Short, new[] { "b" }); Assert.True(Of(f, "b").Listed); Assert.DoesNotContain("b", Ids(f, v));
        foreach (string list in new[] { "0", "1" }) { Press(f, v, "list:" + list); Assert.Contains(Deep(FindPlan.Reports(f, v, 2061, 889)), b => b.Text == "FM still has Player B"); }
        // another that isn't taken is named alone
        Press(f, v, "rule:s:c"); var first = m.Last; Press(f, v, "rule:n:a"); ReportRule.Refused(f, v.Find, m, first, new[] { "c" }); Assert.Equal("FM didn\u2019t take Player C", ReportRule.Missed(f, m));
    }

    // Find Players: off the shortlist, and the scout called off, by the player's own button. The last decision goes with it where it was about the same player
    [Fact]
    public void Off_the_shortlist_is_a_press_of_its_own()
    {
        var f = Five(); var v = View(); var m = v.Find.Marks; Did P(string what) { int c = what.IndexOf(':'); return FindPress.Do(v, what.Substring(0, c), what.Substring(c + 1), f); }
        P("rule:s:a"); Assert.Equal(Did.Changed | Did.Turned | Did.Off, P("off:s:a")); Assert.False(Of(f, "a").Listed); Assert.Null(m.Last); P("rule:w:b"); P("off:s:a"); Assert.Equal(Did.None, P("off:s:a")); Assert.Equal("Player B", m.Last.Name); Assert.Equal(Did.Changed | Did.Turned | Did.Off, P("off:w:b")); Assert.False(Of(f, "b").Scouted); Assert.Null(m.Last); Assert.Equal(Did.None, P("off:x")); Assert.Equal(Did.None, P("off:s:nobody"));
    }

    // FM has not done it: it is as it was, and the page says so
    [Fact]
    public void What_FM_did_not_do_is_taken_back()
    {
        var f = Five(); var v = View(); Press(f, v, "list:1"); foreach (string id in new[] { "a", "b", "c" }) Press(f, v, "tick:" + id); Press(f, v, "rule:s:*"); var r = v.Find.Rep.Marks.Last; ReportRule.Refused(f, v.Find, v.Find.Rep.Marks, r, new[] { "b", "c" });
        Assert.True(r.Failed); Assert.Equal("Player A", r.Name); Assert.Equal("b c e d", Ids(f, v)); Assert.True(Of(f, "a").Listed); ReportRule.Refused(f, v.Find, v.Find.Rep.Marks, r, new[] { "a" }); Assert.Empty(r.Ids); Assert.Equal("b c e a d", Ids(f, v)); v.Find.Rep.List = false; Assert.Contains(Deep(FindPlan.Reports(f, v, 2061, 889)), b => b.Text == "FM didn\u2019t take it");
    }

    [Fact]
    public void The_steps_and_the_way_from_the_list()
    {
        var f = Five(); var v = View(); Sel(f, v); Assert.Equal(Did.None, Press(f, v, "step:-1")); Press(f, v, "step:1"); Assert.Equal("c", Sel(f, v)); Press(f, v, "sel:d"); Assert.Equal(Did.None, Press(f, v, "step:1")); Press(f, v, "step:-1"); Assert.Equal("a", Sel(f, v));
        Press(f, v, "list:1"); Assert.Equal(Did.Changed | Did.Keep, Press(f, v, "row:e")); Assert.False(v.Find.Rep.List); Assert.Equal("e", Sel(f, v));
    }

    // A press on the name opens the player's page (run of 0.59.0: back from there the list had become One at a Time). It is the row's press no more: the list stays, and the row is the one that was pressed
    [Theory] [InlineData(2061f)] [InlineData(1483f)]
    public void The_name_in_the_list_leaves_the_list_a_list(float w)
    {
        var f = Five(); var v = View(); Press(f, v, "list:1"); var row = Deep(FindPlan.Reports(f, v, w, 889)).First(b => b.Do == "mark:a"); var name = Deep(row).Single(b => b.Text == "Player A"); var over = Deep(row).Single(b => b.Do == "sel:a"); Assert.Contains(name, Deep(over)); Assert.Contains(Deep(over), b => b.Icon != null); Assert.True(over.W < 260);
        Press(f, v, "sel:a"); Assert.True(v.Find.Rep.List); Assert.Equal("a", Sel(f, v)); v.Find.Rep.Round++; Assert.Equal("a", Sel(f, v)); Assert.True(v.Find.Rep.List);
    }

    // Put on the shortlist on the player's own page: back from there the next report is looked at, not the first
    [Fact]
    public void Who_was_dealt_with_elsewhere_gives_way_to_the_next()
    {
        var f = Five(); var v = View(); Ids(f, v); Press(f, v, "sel:e"); Of(f, "e").Listed = true; v.Find.Rep.Round++; Assert.Equal("a", Sel(f, v)); Press(f, v, "sel:d"); Of(f, "d").Listed = true; v.Find.Rep.Round++; Assert.Equal("a", Sel(f, v));
        // with other reports altogether, the first
        Press(f, v, "pos:"); Assert.Equal("b", Sel(f, v));
    }

    // The buttons at the foot stay where they are, whatever the words beside them say (run of 0.59.0: a press meant for Shortlist got Keep Watching)
    [Theory] [InlineData(2061f, true)] [InlineData(1483f, true)] [InlineData(1180f, true)] [InlineData(2061f, false)] [InlineData(1483f, false)]
    public void The_buttons_at_the_foot_stay_in_their_place(float w, bool front)
    {
        var f = front ? Five() : Finds.Full(); var v = front ? View() : Finds.View(); v.Find.Rep.List = true; var m = front ? v.Find.Rep.Marks : v.Find.Marks; Bx Page() => front ? FindPlan.Reports(f, v, w, 889) : FindPlan.Build(f, v, w, 889); Page(); string who = m.Seen[1]; Of(f, who).P.Name = Of(f, who).P.Raw = "Maximilian van der Wolkenstein-Trostburg";
        string Places()
        {
            var foot = Page().Kids.Find(k => k.Key == "foot"); foreach (var b in foot.Kids.Where(b => b.Text != null)) Assert.True(Sheet.Wide(b.Text, b.Size, b.Bold) <= b.W + 1, $"{b.Text} in {b.W}");
            return string.Join(" | ", new[] { "Shortlist", "Keep Watching", "Send a Scout", "Not Interested", "Compare" }.Select(s => s + string.Concat(foot.Kids.Where(b => b.Act?.Text == s || b.Kids != null && Deep(b).Any(k => k.Text == s)).Select(b => $" {b.X:0.0} {b.W:0.0}"))));
        }
        string none = Places(); Assert.Matches(@"Shortlist \d", none); void Same() => Assert.Equal(none, Places()); foreach (string id in m.Seen.Take(3).ToList()) { ReportPress.Common(f, v.Find, m, "tick", id, out _); Same(); } m.On.Clear();
        foreach (string what in new[] { "s:", "w:", "n:" }) { ReportPress.Common(f, v.Find, m, "rule", what + who, out _); Same(); ReportRule.Refused(f, v.Find, m, m.Last, new[] { who }); Same(); m.Last = null; m.Missed.Add(who); Same(); m.Still = true; Same(); m.Missed.Clear(); m.Still = false; v.Find.Turned.Clear(); }
    }

    [Fact]
    public void A_heading_goes_one_way_the_other_and_back()
    {
        var f = Five(); var v = View(); Press(f, v, "list:1"); Press(f, v, "sort:value"); string one = Ids(f, v); Press(f, v, "sort:value"); string two = Ids(f, v); Assert.Equal("c a e b d", one); Assert.Equal("d b e a c", two); Press(f, v, "sort:value"); Assert.Equal("b c e a d", Ids(f, v)); Assert.Equal("", v.Find.Rep.Sort);
    }

    [Fact]
    public void What_was_settled_is_kept_with_its_day()
    {
        var f = Five(); var v = View(); Press(f, v, "rule:w:a"); Press(f, v, "rule:w:e"); var w = new FindView(); ReportRule.Take(w, ReportRule.Keep(v.Find).Concat(new[] { "", "x", ":4", "y:z" })); Assert.Equal(v.Find.Done.OrderBy(d => d.Key), w.Done.OrderBy(d => d.Key)); Assert.Equal(2, w.Done.Count);
        for (int i = 0; i < 900; i++) w.Done["n" + i] = i; Assert.Equal(300, ReportRule.Keep(w).Count());
    }

    [Fact]
    public void Another_career_begins_without_the_choices_of_the_last()
    {
        var f = Five(); var v = View(); Press(f, v, "pos:DM"); Press(f, v, "order:1"); Press(f, v, "rule:n:a"); v.Find.Rep.NewSave(); Assert.Null(v.Find.Rep.Marks.Last); Assert.Equal(("", 0, ""), (v.Find.Rep.Pos, v.Find.Rep.Order, v.Find.Rep.Sel));
    }

    // ---- the page -----------------------------------------------------------------------------------------------------------------------------

    // Keep Watching and Make Offer are FM's own buttons; what FM asks for how long is the page's own, for one and for several
    [Fact]
    public void What_is_pressed_is_FMs_or_the_pages()
    {
        var f = Five(); var v = View(); v.Many = l => string.Join("+", l.Select(p => p.Id)); IEnumerable<Bx> All() => Deep(FindPlan.Reports(f, v, 2061, 889)); FmAct A(string text) => All().Where(b => b.Act != null).Select(b => b.Act).Single(a => a.Text == text); bool Own(string what) => All().Any(b => b.Do == what);
        Assert.True(Own("rule:s:b")); Assert.True(Own("rule:n:b")); Assert.Equal(("rule:w:b", RecruitDraw.Do.Scout), (A("Keep Watching").Along, A("Keep Watching").Id)); Assert.True(string.IsNullOrEmpty(A("Make Offer").Along));
        Of(f, "b").Scouted = true; Assert.DoesNotContain(All(), b => b.Act?.Text == "Keep Watching"); Assert.True(Own("rule:w:b"));
        Press(f, v, "rule:s:b"); Assert.True(Own("undo:")); Press(f, v, "undo"); Press(f, v, "list:1"); Press(f, v, "tick:a"); Press(f, v, "tick:c"); Assert.True(Own("rule:s:*")); Assert.Equal(("rule:w:*", "a+c"), (A("Keep Watching").Along, A("Keep Watching").On));
    }

    // The owner 2 Jan 2027, on 0.59.1: "G/A should be listed clearer - I don't like the comma at all."
    [Theory] [InlineData(2061f, 889f)] [InlineData(1483f, 889f)] [InlineData(1483f, 760f)]
    public void Goals_and_assists_have_a_line_each(float w, float h)
    {
        var f = Five(); var v = View(); var p = Of(f, "b"); p.More.In = true; p.More.Rep = new PlayerReport { Scout = "Ilse Brandt", Apps = "18", Goals = 7, Assists = 4, Av = 7.1 }; var report = FindPlan.Reports(f, v, w, h).Kids.Find(k => k.Key == "report"); var l = Deep(report).ToList();
        string Beside(string what) { var a = l.Single(b => b.Text == what); return l.Single(b => b.Text != null && b != a && Math.Abs(b.Y + b.H / 2 - a.Y - a.H / 2) < 4 && b.X > a.X && b.X < a.X + 300).Text; } Assert.Equal("7", Beside("Goals")); Assert.Equal("4", Beside("Assists")); Assert.DoesNotContain(l, b => b.Text != null && System.Text.RegularExpressions.Regex.IsMatch(b.Text, @"^[\d-]+(\s*\(\d+\))?, [\d-]+$"));
        // the lines end above the buttons
        Assert.True(l.Where(b => b.Text is "Known" or "Last report").Max(b => b.Y + b.H) <= report.H - 2 - 72, "the last line is under the buttons");
    }

    // A decision leaves FM's buttons where they are, and the facts that come in don't make them again
    [Fact]
    public void Figures_that_come_in_leave_the_buttons_alone()
    {
        var f = Five(); var v = View(); string Sign(string key) => BxMend.Sign(FindPlan.Reports(f, v, 2061, 889).Kids.Find(k => k.Key == key)); string deeds = Sign("deeds"), report = Sign("report"), through = Sign("through"); Of(f, "b").More.In = true; Of(f, "b").More.Rep = new PlayerReport { Scout = "Ilse Brandt", Goals = 4 }; Assert.Equal(deeds, Sign("deeds")); Assert.Equal(through, Sign("through")); Assert.NotEqual(report, Sign("report"));
    }

    [Theory] [InlineData(2061)] [InlineData(1650)] [InlineData(1483)] [InlineData(1440)]
    public void The_keys_of_the_role_stand_out_and_the_words_fit(float w)
    {
        var f = Finds.Full(); var v = Finds.Front(); var page = FindPlan.Reports(f, v, w, 889); Assert.Equal("strip queue waiting report through deeds", string.Join(" ", page.Kids.Select(k => k.Key)));
        var i = FindPlan.Looked(f, v).Sel; var keys = Deep(page.Kids.Find(k => k.Key == "report")).Where(b => b.Fill == Olr.Picked).ToList(); Assert.Equal(7, keys.Count); foreach (var b in keys) Assert.Contains(b.Kids, k => i.S.Keys.Contains(k.Text));
        foreach (var b in Deep(page).Where(b => !string.IsNullOrEmpty(b.Text) && !b.Wrap && !b.Narrow)) Assert.True(Sheet.Wide(b.Text, b.Size, b.Bold) <= b.W * 1.05f + 3, $"'{b.Text}' {Sheet.Wide(b.Text, b.Size, b.Bold)} in {b.W}");
    }

    [Fact]
    public void Every_press_on_it_does_something()
    {
        var bad = new List<string>(); int all = 0;
        foreach (var (name, f, was) in Finds.All().Where(q => q.Item3.Find.Front)) foreach (float w in new[] { 2061f, 1483f })
            foreach (string what in Deep(FindPlan.Reports(f, was, w, 889)).SelectMany(b => new[] { b.Do, b.Act?.Along }).Where(s => !string.IsNullOrEmpty(s)).Distinct())
            {
                string verb = what.Split(':')[0]; if (verb is "cols" or "stay" or "act" or "go") continue; all++; if (verb is "rule" or "undo" or "tick" or "tickall" or "mark" or "into") continue;
                var v = Finds.Front(); var r = v.Find.Rep; r.Open = r.Sel = "x"; r.List = what == "list:0"; r.Marks.Seen = new() { "y", "x", "z" }; if (ReportPress.Do(f, v, verb, what.Substring(verb.Length + (what.Length > verb.Length ? 1 : 0))) == Did.None) bad.Add($"{name}: {what}");
            }
        Assert.True(all > 100); Assert.True(bad.Count == 0, string.Join("\n", bad));
    }

    // Nobody there, FM still reading, or a club without a tactic: the page stands, and says what it is waiting for
    [Fact]
    public void With_nothing_to_show_it_says_why()
    {
        foreach (bool list in new[] { false, true }) foreach (var (f, says) in new[] { (new Recruiting(), "Reading what your scouts have found\u2026"), (Club(), "No reports left to decide on") }) { var v = View(); v.Find.Rep.List = list; var page = FindPlan.Reports(f, v, 2061, 889); Assert.Contains(Deep(page), b => b.Text?.StartsWith(says.Substring(0, 12)) == true); }
    }

    // ---- the same decisions in Find Players' lists ------------------------------------------------------------------------------------------

    [Fact]
    public void Find_players_decides_on_several_too()
    {
        var f = Finds.Full(); var v = Finds.View(); List<string> Seen() => FindPlan.Chosen(f, v).List.Select(c => c.P.Id).ToList(); Did P(string what) { int c = what.IndexOf(':'); var d = FindPress.Do(v, what.Substring(0, c), what.Substring(c + 1), f); Seen(); return d; } var all = Seen();
        P("tick:" + all[0]); P("tick:" + all[2]); Assert.Equal(Did.Changed | Did.Turned | Did.Ruled, P("rule:n:*")); Assert.Equal(all.Where((_, i) => i is not (0 or 2)), Seen()); Assert.Equal(all[1], FindPlan.Chosen(f, v).Sel.P.Id); P("undo:"); Assert.Equal(all, Seen());
        // the shortlist takes nobody out of the list
        P("tick:" + all[1]); P("rule:s:*"); Assert.Equal(all, Seen()); Assert.True(f.Found.Find(p => p.Id == all[1]).Listed); P("undo:"); Assert.False(f.Found.Find(p => p.Id == all[1]).Listed);
        // up to three into Compare
        for (int i = 0; i < 4; i++) P("tick:" + all[i]); Assert.Equal(Did.None, P("cmp:")); P("tick:" + all[3]); Assert.Equal(Did.Changed, P("cmp:")); Assert.Equal(all.Take(3), v.Find.With); Assert.Equal("compare", v.Find.Tab);
    }

    // The details put away, and back; what was chosen of columns stays
    [Fact]
    public void The_details_can_be_put_away()
    {
        var f = Finds.Full(); var v = Finds.View(); bool Case() => FindPlan.Build(f, v, 2061, 889).Kids.Exists(k => k.Key == "case"); Assert.True(Case()); Assert.True(FindPress.Do(v, "hide", "", f).HasFlag(Did.Cols)); Assert.False(Case()); Assert.True(FindPlan.Pressed(v, "turn:nation", 2061, out var l)); Assert.Equal(FindPlan.OfFind.Id, l.Id);
        Assert.True(FindPlan.Pressed(v, "reset", 2061, out _)); Assert.False(Case()); Assert.False(v.Cols.Has(FindPlan.OfFind, "nation")); FindPress.Do(v, "hide", "", f); Assert.True(Case()); Assert.False(FindPlan.Pressed(v, "reset", 2061, out _));
        // each list keeps its own
        v.Find.Show = 3; Assert.True(FindPlan.Pressed(v, "turn:nation", 2061, out l)); Assert.Equal(FindPlan.OfUnseen.Id, l.Id); v.Find.Front = true; FindPlan.Pressed(v, "turn:nation", 2061, out l); Assert.Equal(FindPlan.OfReports.Id, l.Id);
    }
}
