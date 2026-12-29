using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Outlier.Tests;

// The columns of Outlier's lists as the player chooses them (ColumnRule, PlayerCols, ColumnMenu): the choice is kept, a list is never without its name, everything has room, and each press of the
// menu does what it says
public class ColumnTests
{
    private static readonly ColList Ind = TrainingPeople.OfIndividual, Dev = TrainingPeople.OfDevelopment;
    private static string Now(ColumnBook b, ColList l) => string.Join(",", b.Shown(l).Select(c => c.Key));
    private static IEnumerable<Bx> All(Bx b) { yield return b; if (b.Kids != null) foreach (var k in b.Kids) foreach (var q in All(k)) yield return q; if (b.Row != null) for (int i = 0; i < b.Rows; i++) foreach (var q in All(b.Row(i))) yield return q; }

    [Fact]
    public void A_choice_is_kept_and_read_again_as_it_was()
    {
        var b = new ColumnBook(); Assert.True(b.Turn(Ind, "wage", "rating")); Assert.True(b.Turn(Ind, "recent")); b.Side(Dev); string s = b.Write(); var c = ColumnBook.Read(s, new[] { Ind.Id, Dev.Id });
        Assert.Equal("name,position,rating,wage,praise,focus,role,intensity", Now(c, Ind)); Assert.True(c.Alone(Dev)); Assert.False(c.Own(Dev)); Assert.Equal(string.Join(",", Dev.Standard), Now(c, Dev)); Assert.Equal(s, c.Write());
        c.Reset(Ind); Assert.Equal(string.Join(",", Ind.Standard), Now(c, Ind)); Assert.DoesNotContain("individual", c.Write());
        b.Turn(Ind, "wage"); b.Turn(Ind, "recent", "rating"); Assert.False(b.Own(Ind));      // back to the standard by hand: nothing of its own is kept
    }

    [Theory]
    [InlineData("individual|nothing,of,this")] [InlineData("individual|")] [InlineData("individual")] [InlineData("individual|name")] [InlineData("individual|,,,|alone|x")] [InlineData("individual|wage,wage,name,wage")] [InlineData("\0\n|||\nindividual|rating\r\n")] [InlineData("")] [InlineData(null)]
    public void Whatever_stands_in_the_file_the_name_is_there_and_first(string text)
    {
        var b = ColumnBook.Read(text, new[] { Ind.Id }); var l = b.Shown(Ind); Assert.Equal("name", l[0].Key); Assert.Equal(l.Count, l.Distinct().Count()); Assert.False(b.Turn(Ind, "name")); Assert.False(b.Move(Ind, "name", 1)); Assert.False(b.Turn(Ind, "no such"));
        foreach (var c in l.ToList()) b.Turn(Ind, c.Key); Assert.Equal("name", Now(b, Ind)); b = ColumnBook.Read(b.Write(), new[] { Ind.Id }); Assert.Equal("name", Now(b, Ind));      // all taken away: that is kept too
        b.Reset(Ind); Assert.Equal(string.Join(",", Ind.Standard), Now(b, Ind));
    }

    [Fact]
    public void A_line_of_a_list_that_isnt_known_stays() => Assert.Contains("targets|a,b|alone\n", ColumnBook.Read("targets|a,b|alone\nindividual|name,wage", new[] { Ind.Id }).Write());

    [Fact]
    public void A_column_moves_one_place_and_never_before_the_name()
    {
        var b = new ColumnBook(); Assert.False(b.Move(Ind, "position", -1)); Assert.True(b.Move(Ind, "position", 1)); Assert.StartsWith("name,rating,position,recent", Now(b, Ind)); Assert.False(b.Move(Ind, "intensity", 1)); Assert.True(b.Move(Ind, "intensity", -1)); Assert.EndsWith("intensity,role", Now(b, Ind));
    }

    // ---- where they stand

    [Theory]
    [InlineData(2030)] [InlineData(1980)] [InlineData(2258)]
    public void The_two_lists_stand_as_they_did_until_something_is_chosen(float w)
    {
        var l = new TrainLook(); foreach (var (list, side, gap, was) in new[] { (Ind, 646f, 10f, new[] { -1, 138f, 58, 132, 76, 186, 214, 148 }), (Dev, 596f, 12f, new[] { -1, 34f, 138, 80, 80, 150, -0.95f, 152, 108 }) })
        {
            var at = TrainingPeople.Placed(l, list, w); var old = RecruitDraw.Columns(w - 28 - 12 - side - 24, gap, was); Assert.Equal(old.Length, at.Count); for (int i = 0; i < old.Length; i++) { Assert.InRange(at[i].X - old[i].X, -3, 3); Assert.InRange(at[i].W - old[i].W, -3, 3); }
        }
    }

    [Fact]
    public void Columns_never_lie_over_each_other_or_run_out_of_the_room()
    {
        var r = new Random(3); for (int n = 0; n < 4000; n++)
        {
            var list = n % 2 == 0 ? Ind : Dev; var b = new ColumnBook(); foreach (var c in b.Shown(list).ToList()) if (r.Next(2) == 0) b.Turn(list, c.Key); for (int i = r.Next(14); i > 0; i--) b.Turn(list, list.All[r.Next(list.All.Length)].Key);
            float room = r.Next(300, 2000); var on = b.Shown(list); var at = ColumnRule.Fit(on, room, 10, false); Assert.Equal("name", at[0].C.Key); Assert.Equal(on.Take(at.Count), at.Select(a => a.C)); if (ColumnRule.Fits(on, room, 10)) Assert.Equal(on.Count, at.Count);
            for (int i = 0; i < at.Count; i++) { if (at.Count > 1 || room > 300) Assert.True(at[i].W >= at[i].C.Least - 0.01f); Assert.True(at[i].X + at[i].W <= room + 0.01f); if (i > 0) Assert.True(at[i].X >= at[i - 1].X + at[i - 1].W + 9.9f); Assert.Equal(at[i].C.Key, ColumnRule.At(at, at[i].X + 1)); }
        }
    }

    [Fact]
    public void The_full_list_has_room_for_a_good_many_more()
    {
        foreach (float w in new[] { 1980f, 2030f }) { var l = new TrainLook(); int More() { var b = l.Cols; int n = 0; foreach (string k in new[] { "age", "condition", "a:pace", "expires", "wage", "average", "now", "then", "score", "sharp", "value", "goals", "assists" }) { b.Turn(Ind, k); if (TrainingPeople.Placed(l, Ind, w).Count < b.Shown(Ind).Count) { b.Turn(Ind, k); break; } n++; } return n; } Assert.True(More() >= 3, $"{w}"); l.Cols.Side(Ind); Assert.True(More() >= 0 && l.Cols.Shown(Ind).Count >= 11); }
    }

    // ---- the columns there are

    [Fact]
    public void Every_column_can_be_told_from_the_others_and_kept()
    {
        foreach (var l in new[] { Ind, Dev })
        {
            Assert.Equal(l.All.Length, l.All.Select(c => c.Key).Distinct().Count()); Assert.All(l.All, c => { Assert.DoesNotContain(c.Key, k => k is '|' or ',' or '\n' or ' '); Assert.NotEqual("", c.Name); Assert.NotEqual("", c.Group); Assert.True(c.Least <= c.Want && c.Least >= 24, c.Key); Assert.True(Sheet.Wide(c.Heading, 12) <= c.Least + 0.5f || c.Key is "recent" or "works" or "changes" or "focus", $"{c.Key}: {c.Heading}"); Assert.Equal(c.As == ColAs.Page || c.As == ColAs.Score, c.Path == ""); });
            foreach (var g in l.All.GroupBy(c => c.Group)) { Assert.Equal(g.Count(), g.Select(c => c.Name).Distinct().Count()); Assert.Contains(g.Key, PlayerCols.Groups); }
            Assert.Equal(l.All.Length, l.All.Select(c => c.Heading).Distinct().Count());
        }
        Assert.Equal(ScoreRule.Raws.Length, PlayerCols.All.Count(c => c.As == ColAs.Stat)); foreach (var c in PlayerCols.All.Where(c => c.As is ColAs.Stat or ColAs.Sum)) ScoreRule.At(c.Path);
    }

    private static ColVal V(string key, string s, double n = double.NaN) => PlayerCols.Value(PlayerCols.All.First(c => c.Key == key), s, n);
    [Fact]
    public void Values_are_written_short_and_sorted_by_what_they_mean()
    {
        Assert.Equal(("£105M", 105750000d), (V("release", "£105,750,000").Text, V("release", "£105,750,000").Num)); Assert.False(V("release", "N/A").Any); Assert.True(V("wage", "£150,000 p/w").Num > V("wage", "£9.5K p/w").Num); Assert.Equal("£9.5K p/w", V("wage", "£9.5K p/w").Text);
        Assert.True(V("wage", "£520K p/a").Num < V("wage", "£11K p/w").Num); Assert.True(V("value", "£78M - £101M").Num > V("value", "£700K - £2.1M").Num); Assert.True(double.IsNaN(V("value", "Not for Sale").Num)); Assert.Equal("Not for Sale", V("value", "Not for Sale").Text);
        Assert.True(V("expires", "30/6/2029").Num > V("expires", "31/12/2027").Num); Assert.True(V("expires", "31/5/2028").Num < V("expires", "1/6/2028").Num); Assert.True(V("expires", "5/31/2028").Num < V("expires", "6/30/2028").Num); Assert.True(V("expires", "2028-05-31").Num < V("expires", "2028-06-30").Num);
        Assert.True(V("left", "2 years, 183 days").Num > V("left", "264 days").Num); Assert.Equal("2 yrs 6 mths", V("left", "2 years, 183 days").Text); Assert.Equal("40%", V("missed", "40% missed").Text); Assert.Equal(17, V("apps", "14 (3)").Num);
        Assert.False(V("condition", "", -1).Any); Assert.Equal("93%", V("condition", "", 0.93).Text); Assert.Equal("100%", V("condition", "", 1).Text); Assert.Equal("90%", V("sharp", "", 9000).Text); Assert.Equal("188 cm", V("height", "188", 188).Text); Assert.True(V("height", "6'11\"").Num > V("height", "6'2\"").Num); Assert.Equal("0", V("goals", "0", 0).Text); Assert.False(V("average", "0", 0).Any);
        Assert.Equal("12", PlayerCols.Attribute(12, 12).Text); Assert.Equal("12", PlayerCols.Attribute(12, double.NaN).Text); Assert.Equal("9-14", PlayerCols.Attribute(9, 14).Text); Assert.False(PlayerCols.Attribute(double.NaN, double.NaN).Any); Assert.Equal("+1.5 stars", PlayerCols.Grow(14, 14, 17, 17).Text); Assert.Equal("41%", PlayerCols.Stat("Pas%", 0.41f, null).Text); Assert.False(PlayerCols.Stat("G", float.NegativeInfinity, 3).Any);
    }

    [Fact]
    public void A_list_sorts_by_any_column_and_those_without_a_value_come_last()
    {
        var f = Trainings.Facts(); f.Of = Trainings.Says; var l = new TrainLook { Sort = "col:wage" }; Assert.Equal(f.Men, TrainingPeople.Men(f, l, Ind)); l.Cols.Turn(Ind, "wage");      // not while it doesn't show it
        var men = TrainingPeople.Men(f, l, Ind); Assert.Equal(f.Men.Count, men.Count); Assert.Equal("p5", men[^1].Id); var n = men.SkipLast(1).Select(m => f.Of(m.Id, "wage").Num).ToList(); Assert.Equal(n.OrderByDescending(x => x), n);
        l.Sort = "col:expires"; l.Cols.Turn(Ind, "expires"); n = TrainingPeople.Men(f, l, Ind).SkipLast(1).Select(m => f.Of(m.Id, "expires").Num).ToList(); Assert.Equal(n.OrderBy(x => x), n); l.Sort = "col:foot"; l.Cols.Turn(Ind, "foot"); Assert.Equal("p5", TrainingPeople.Men(f, l, Ind)[^1].Id);
    }

    // ---- the menu

    [Fact]
    public void A_right_click_opens_the_menu_for_the_column_under_it_but_not_over_a_players_name()
    {
        foreach (bool dev in new[] { false, true })
        {
            var f = Trainings.Facts(); var l = new TrainLook(); var list = TrainingPeople.List(dev); var page = dev ? TrainingPeople.Development(f, l, 2030, 867) : TrainingPeople.Individual(f, l, 2030, 867); var t = page.Kids.Find(k => k.Key == "people"); Assert.Equal("cols:open", t.Alt);
            foreach (var c in TrainingPeople.Placed(l, list, 2030))
            {
                float x = c.X + c.W / 2 + 1; Assert.True(t.AltAt(x, 45)); Assert.Equal(c.C.Key != "name", t.AltAt(x, 300)); Assert.False(t.AltAt(x, 20)); Assert.True(ColumnMenu.Press($"open:{t.X + x:0}:300", l.Cols, list, l.Pick, q => TrainingPeople.ColumnAt(l, list, 2030, q))); Assert.Equal(c.C.Key, l.Pick.Col); Assert.True(l.Pick.Open);
            }
        }
    }

    [Fact]
    public void Each_press_of_the_menu_does_what_it_says()
    {
        var b = new ColumnBook(); var p = new ColPick(); bool Do(string s) => ColumnMenu.Press(s, b, Ind, p, _ => "rating"); Assert.True(Do("open:600:90")); Assert.True(Do("turn:wage")); Assert.True(Do("turn:age")); Assert.StartsWith("name,position,rating,wage,age,recent", Now(b, Ind)); Assert.True(p.Open);      // one after the other, beside the column
        Assert.True(Do("left:wage")); Assert.StartsWith("name,position,wage,rating,age", Now(b, Ind)); Assert.True(Do("drop:rating")); Assert.False(p.Open); Assert.False(b.Has(Ind, "rating")); Assert.True(Do("button:900:40")); Assert.Equal("", p.Col); Assert.True(Do("side")); Assert.True(b.Alone(Ind)); Assert.True(Do("reset")); Assert.False(b.Own(Ind) || b.Alone(Ind)); Assert.False(Do("stay")); Assert.True(Do("close")); Assert.False(p.Open);
        Assert.False(Do("open:x:y")); Assert.False(Do("open")); Assert.False(Do("")); Assert.False(Do("turn:")); Assert.False(Do("turn:name"));
    }

    [Theory]
    [InlineData(2030, 867)] [InlineData(1980, 800)]
    public void The_menu_is_whole_wherever_it_opens_and_every_group_of_it_has_room(float w, float h)
    {
        foreach (var list in new[] { Ind, Dev }) foreach (string g in ColumnMenu.Groups(list)) foreach (var (x, y, col) in new[] { (5f, 5f, ""), (w - 3, h - 3, "changes"), (700f, 90f, list.Standard[1]) })
        {
            var b = new ColumnBook(); if (g == "Contract") for (int i = 1; i < 9; i++) b.Turn(list, list.All[^i].Key); var m = ColumnMenu.Draw(w, h, b, list, new ColPick { Open = true, X = x, Y = y, Col = col, Group = g }, 1300, 10, "player details"); var q = m.Kids[0]; Assert.True(q.X >= 0 && q.Y >= 0 && q.X + q.W <= w && q.Y + q.H <= h);
            foreach (var t in All(q).Where(t => !string.IsNullOrEmpty(t.Text))) Assert.True(t.W > 0 && (t.Narrow || Sheet.Wide(t.Text, t.Size, t.Bold) <= t.W + 1), $"{g}: {t.Text}"); var rows = All(q).Single(t => t.Scrolls); Assert.Equal(list.All.Count(c => c.Group == g && c.Key != "name"), rows.Rows);
            foreach (var t in All(q).Where(t => t.Do != null)) Assert.StartsWith("cols:", t.Do);
        }
    }

    // ---- the pages with columns of every kind

    [Theory]
    [InlineData(2030, 867)] [InlineData(1980, 800)]
    public void With_any_columns_every_box_is_in_its_parent_and_no_line_is_cut(float w, float h)
    {
        var f = Trainings.Facts(); f.Of = Trainings.Says; f.Known = (_, _) => true; foreach (var m in f.Men) m.Src = new object();
        foreach (var list in new[] { Ind, Dev }) foreach (bool alone in new[] { false, true }) for (int from = 0; from < list.All.Length; from += 7)
        {
            var l = new TrainLook(); foreach (string k in list.Standard.Skip(1)) l.Cols.Turn(list, k); if (alone) l.Cols.Side(list); foreach (var c in list.All.Skip(from).Take(7)) l.Cols.Turn(list, c.Key);
            var page = list == Dev ? TrainingPeople.Development(f, l, w, h) : TrainingPeople.Individual(f, l, w, h); Assert.Equal(alone, !page.Kids.Exists(k => k.Key == "one"));
            void In(Bx p, bool row) { foreach (var b in p.Kids ?? new()) { Assert.True(b.X >= -1.01f && b.Y >= -1.01f && b.X + b.W <= p.W + 1.01f && b.Y + b.H <= p.H + 1.01f, $"{list.Id} from {from}: '{b.Text ?? b.Sig}' {b.X},{b.Y} {b.W}x{b.H} in {p.W}x{p.H}"); if (!string.IsNullOrEmpty(b.Text) && b.Link == null && !b.Wrap && !b.Narrow) Assert.True(Sheet.Wide(b.Text, b.Size, b.Bold) <= b.W + 6, $"{list.Id} from {from}: '{b.Text}' {Sheet.Wide(b.Text, b.Size, b.Bold)} in {b.W}"); In(b, row); } if (p.Row != null) for (int i = 0; i < p.Rows; i++) In(p.Row(i), true); }
            In(page.Kids.Find(k => k.Key == "people"), false);
        }
    }

    [Fact]
    public void The_rows_are_made_again_when_a_value_comes_and_only_then()
    {
        var f = Trainings.Facts(); ColVal v = null; bool known = false; f.Of = (id, k) => id == "p2" && k == "wage" ? v : null; f.Known = (_, _) => known; var l = new TrainLook(); l.Cols.Turn(Ind, "wage"); ulong Rows() => All(TrainingPeople.Individual(f, l, 2030, 867)).First(b => b.Rows > 0 && b.Scrolls).Holds;
        ulong a = Rows(); Assert.Equal(a, Rows()); v = new ColVal { Text = "£9K p/w" }; ulong b2 = Rows(); Assert.NotEqual(a, b2); known = true; Assert.NotEqual(b2, Rows());
    }
}
