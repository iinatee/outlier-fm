using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Outlier.Tests;

// The columns of Outlier's lists as the player chooses them (ColumnRule, PlayerCols, ColumnMenu): the choice is kept, a list is never without its name, everything has room, and each press of the
// menu does what it says
[Collection("the scale")]      // the ready-made sets are told what a page shows: never beside the tests that draw those pages
public class ColumnTests
{
    private static readonly ColList Ind = TrainingPeople.OfIndividual, Dev = TrainingPeople.OfDevelopment;
    private static string Now(ColumnBook b, ColList l) => string.Join(",", b.Shown(l).Select(c => c.Key));
    private static IEnumerable<Bx> All(Bx b) { yield return b; if (b.Kids != null) foreach (var k in b.Kids) foreach (var q in All(k)) yield return q; if (b.Row != null) for (int i = 0; i < b.Rows; i++) foreach (var q in All(b.Row(i))) yield return q; }

    [Fact]
    public void A_choice_is_kept_and_read_again_as_it_was()
    {
        var b = new ColumnBook(); Assert.True(b.Turn(Ind, "wage", "rating")); Assert.True(b.Turn(Ind, "recent")); b.Side(Dev); string s = b.Write(); var c = ColumnBook.Read(s, new[] { Ind.Id, Dev.Id });
        Assert.Equal("name,position,rating,wage,praise,focus,role,oop", Now(c, Ind)); Assert.True(c.Alone(Dev)); Assert.False(c.Own(Dev)); Assert.Equal(string.Join(",", Dev.Standard), Now(c, Dev)); Assert.Equal(s, c.Write());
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

    // The owner, on 0.54.0: "Change the intensity column to OOP Role, and resize accordingly". Intensity can still be added
    [Fact]
    public void The_OOP_role_stands_where_the_intensity_stood_also_in_a_choice_from_before()
    {
        Assert.EndsWith("role,oop", string.Join(",", Ind.Standard)); Assert.DoesNotContain("intensity", Ind.Standard); Assert.NotNull(Ind.Of("intensity")); ColumnBook Was(string s) { var b = ColumnBook.Read(s, new[] { Ind.Id }); b.Swap(Ind, "intensity", "oop"); return b; }
        Assert.Equal("name,age,oop,wage", Now(Was("individual|name,age,intensity,wage"), Ind)); Assert.Equal("name,oop,intensity", Now(Was("individual|name,oop,intensity"), Ind)); Assert.Equal("name,age", Now(Was("individual|name,age"), Ind));
        var alone = Was("individual||alone"); Assert.True(alone.Alone(Ind)); Assert.Equal(string.Join(",", Ind.Standard), Now(alone, Ind)); Assert.False(Was("individual|" + string.Join(",", Ind.Standard).Replace("oop", "intensity")).Own(Ind));
        foreach (float w in new[] { 1980f, 2030f, 2061f }) { var at = TrainingPeople.Placed(new TrainLook(), Ind, w); Assert.Equal(Ind.Standard, at.Select(c => c.C.Key)); }
    }

    [Fact]
    public void A_line_of_a_list_that_isnt_known_stays() => Assert.Contains("targets|a,b|alone\n", ColumnBook.Read("targets|a,b|alone\nindividual|name,wage", new[] { Ind.Id }).Write());

    [Fact]
    public void A_column_moves_one_place_and_never_before_the_name()
    {
        var b = new ColumnBook(); Assert.False(b.Move(Ind, "position", -1)); Assert.True(b.Move(Ind, "position", 1)); Assert.StartsWith("name,rating,position,recent", Now(b, Ind)); Assert.False(b.Move(Ind, "oop", 1)); Assert.True(b.Move(Ind, "oop", -1)); Assert.EndsWith("oop,role", Now(b, Ind));
    }

    // ---- where they stand

    [Theory]
    [InlineData(2030)] [InlineData(1980)] [InlineData(2258)]
    public void The_two_lists_stand_as_they_did_until_something_is_chosen(float w)
    {
        var l = new TrainLook(); foreach (var (list, side, gap, was) in new[] { (Ind, 646f, 10f, new[] { -1, 138f, 58, 132, 76, 186, 214, 196 }), (Dev, 596f, 12f, new[] { -1, 34f, 138, 80, 80, 150, -0.95f, 152, 108 }) })
        {
            if (list == Ind && w < 2000) continue;      // (narrower than the columns would like, since the OOP role is one of them)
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
        foreach (float w in new[] { 1980f, 2030f }) { var l = new TrainLook(); int More() { var b = l.Cols; int n = 0; foreach (string k in new[] { "age", "condition", "a:pace", "expires", "wage", "average", "now", "then", "score", "sharp", "value", "goals", "assists" }) { b.Turn(Ind, k); if (TrainingPeople.Placed(l, Ind, w).Count < b.Shown(Ind).Count) { b.Turn(Ind, k); break; } n++; } return n; } int most = More(); Assert.True(most >= (w < 2000 ? 2 : 3), $"{most} more at {w}");      // (the OOP role is wider than the intensity it replaced)
            l.Cols.Side(Ind); Assert.True(More() >= 0 && l.Cols.Shown(Ind).Count >= 11); }
    }

    // ---- the columns there are

    [Fact]
    public void Every_column_can_be_told_from_the_others_and_kept()
    {
        foreach (var l in new[] { Ind, Dev, FindPlan.OfFind, TrainingPeople.OfIntensity })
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
        foreach (var list in new[] { Ind, Dev, DataCols.OfData, FindPlan.OfFind, TrainingPeople.OfIntensity }.Concat(Drawn).Append(CompTablePlan.OfTable).Concat(CompStatsRule.AllLists)) foreach (string g in ColumnMenu.Groups(list)) foreach (var (x, y, col) in new[] { (5f, 5f, ""), (w - 3, h - 3, list.Standard[^1]), (700f, 90f, list.Standard[1]) })
        {
            var b = new ColumnBook(); if (g == "Contract") for (int i = 1; i < 9; i++) b.Turn(list, list.All[^i].Key); var m = ColumnMenu.Draw(w, h, b, list, new ColPick { Open = true, X = x, Y = y, Col = col, Group = g }, 1300, 10, "player details"); var q = m.Kids[0]; Assert.True(q.X >= 0 && q.Y >= 0 && q.X + q.W <= w && q.Y + q.H <= h);
            foreach (var t in All(q).Where(t => !string.IsNullOrEmpty(t.Text))) Assert.True(t.W > 0 && (t.Narrow || Sheet.Wide(t.Text, t.Size, t.Bold) <= t.W + 1), $"{g}: {t.Text}"); var rows = All(q).Single(t => t.Scrolls); Assert.Equal(g == ColumnSets.Group ? ColumnSets.Of(list).Count : list.All.Count(c => c.Group == g && c.Key != list.First), rows.Rows);
            foreach (var t in All(q).Where(t => t.Do != null)) Assert.StartsWith("cols:", t.Do);
        }
    }

    // ---- moved by its heading, ready-made sets and the way back (owner on 0.55.0)

    [Fact]
    public void A_heading_let_go_between_two_others_puts_the_column_there()
    {
        var g = new List<Grip> { new("name", "", 0, 100, null, true), new("a", "", 100, 50, null, false), new("b", "", 150, 50, null, false), new("c", "", 200, 50, null, false) }; string To(string k, float x) => ColumnRule.Lands(g, k, x).Before;
        Assert.Equal("a", To("c", -40)); Assert.Equal("a", To("c", 110)); Assert.Equal("b", To("c", 140)); Assert.Equal("", To("a", 900)); Assert.Null(To("a", 130)); Assert.Null(To("a", 160)); Assert.Equal("c", To("a", 190)); Assert.Null(To("none", 190));
        var b = new ColumnBook(); var p = new ColPick { Open = true }; bool Do(string s) => ColumnMenu.Press(s, b, Ind, p, _ => "rating"); Assert.True(Do("put:rating>")); Assert.EndsWith("rating", Now(b, Ind)); Assert.False(p.Open); Assert.True(Do("put:rating>position")); Assert.StartsWith("name,rating,position", Now(b, Ind));
        foreach (string s in new[] { "put:rating>name", "put:name>rating", "put:rating>rating", "put:wage>rating", "put:rating>wage", "put:rating", "put:", "put:>" }) Assert.False(Do(s)); Assert.StartsWith("name,rating,position", Now(b, Ind));
    }

    [Fact]
    public void Every_list_has_ready_made_sets_that_fit_and_one_press_puts_one_in()
    {
        foreach (var l in new[] { Ind, Dev, DataCols.OfData, FindPlan.OfFind, TrainingPeople.OfIntensity }.Concat(Drawn).Append(CompTablePlan.OfTable).Concat(CompStatsRule.AllLists))
        {
            var sets = ColumnSets.Of(l); Assert.True(sets.Count >= 2, l.Id); Assert.Equal(ColumnSets.Group, ColumnMenu.Groups(l)[0]); Assert.Equal(sets.Count, sets.Select(q => q.Name).Distinct().Count());
            for (int i = 0; i < sets.Count; i++)
            {
                var k = ColumnSets.Fitting(l, sets[i].Keys, 1300, 10); Assert.Contains(l.First, k); Assert.True(k.Count > 2, l.Id + sets[i].Name); Assert.All(sets[i].Keys, q => Assert.NotNull(l.Of(q))); Assert.Equal(sets[i].Keys.Count, sets[i].Keys.Distinct().Count());
                var b = new ColumnBook(); var p = new ColPick(); ColumnMenu.Press($"set:{i}:{string.Join(",", k)}", b, l, p, _ => null); Assert.Equal(string.Join(",", k), Now(b, l)); Assert.Equal(Now(b, l), Now(ColumnBook.Read(b.Write(), new[] { l.Id }), l)); ColumnMenu.Press("reset", b, l, p, _ => null); Assert.Equal(string.Join(",", l.Standard), Now(b, l));
            }
        }
    }

    // ---- a set fits its list, and never takes away what the list is for (owner 2 Jan 2027 on Individual Training: "they changed the function of the list")

    private static IEnumerable<ColList> EveryList => new[] { Ind, Dev, DataCols.OfData, TrainingPeople.OfIntensity }.Concat(FindPlan.Lists).Concat(PlannerPlan.Lists).Concat(Drawn).Append(CompTablePlan.OfTable).Concat(CompStatsRule.AllLists);

    // The room each list has on a 21:9 screen with its panel beside it (the narrowest it gets there), and the gap between two columns
    private static (float Room, float Gap) RoomOf(ColList l) => l.Id switch { "individual" => (1320, 10), "development" => (1370, 12), "intensity" => (1200, 12), "players" => (1400, 0), "find-players" => (1390, 12), "find-unseen" => (1390, 12), "scout-reports" => (1900, 12), "planner" or "plannerform" => (1940, 12), "league-table" => (1300, 12), "contracts" or "wages" => (1250, 0), _ when l.Id.StartsWith("deals") => (950, 0), _ => (1300, 0) };

    [Fact]
    public void A_ready_made_set_keeps_what_the_list_is_for()
    {
        var seen = new System.Text.StringBuilder(); ColumnSets.Before.Clear(); ColumnSets.Places.Clear(); ColumnSets.Lacks.Clear();
        foreach (var l in EveryList)
        {
            var (room, gap) = RoomOf(l); var core = ColumnSets.Core(l); Assert.All(core, k => Assert.NotNull(l.Of(k))); Assert.Contains(l.First, core); Assert.True(ColumnRule.Fits(core.Select(l.Of), room, gap), $"{l.Id}: {ColumnRule.Least(core.Select(l.Of), gap)}");
            seen.AppendLine($"{l.Id} [{string.Join(", ", core)}] {ColumnRule.Least(core.Select(l.Of), gap)} of {room}");
            var all = ColumnSets.Of(l); var sets = ColumnSets.Offered(l, room, gap); Assert.Equal(all.Select(s => s.Name), sets.Select(s => s.Name));
            foreach (var (name, keys) in sets) { seen.AppendLine($"    {name}: {string.Join(", ", keys.Except(core))}"); Assert.All(core, k => Assert.Contains(k, keys)); Assert.True(keys.Except(core).Count() >= 2, $"{l.Id}, {name}"); Assert.True(ColumnRule.Fits(keys.Select(l.Of), room, gap)); }
            Assert.DoesNotContain(sets, s => s.Name.Contains("goalkeep"));       // nine in ten would stand there without a figure
        }
        foreach (string k in new[] { "praise", "focus", "role", "oop" }) Assert.Contains(k, ColumnSets.Core(Ind)); Assert.Contains("intensity", ColumnSets.Core(TrainingPeople.OfIntensity));
        if (Environment.GetEnvironmentVariable("OLR_SETS") is { Length: > 0 } f) System.IO.File.WriteAllText(f, seen.ToString());
    }

    [Fact]
    public void Every_column_a_set_names_is_one_of_the_lists()
    {
        foreach (var l in EveryList) foreach (string k in ColumnSets.Named(l)) Assert.True(l.Of(k) != null, $"{l.Id} has no {k}");
    }

    [Fact]
    public void What_FM_has_no_figures_for_is_in_no_set()
    {
        var l = CompTablePlan.OfTable; ColumnSets.Lacks[l.Id] = k => k.StartsWith("xg") || k == "ball";
        try { var s = ColumnSets.Offered(l, 1300, 12); Assert.DoesNotContain(s, q => q.Name == "Expected goals"); Assert.All(s, q => Assert.DoesNotContain(q.Keys, k => k.StartsWith("xg"))); Assert.Contains(s, q => q.Name == "Results"); } finally { ColumnSets.Lacks.Remove(l.Id); }
    }

    [Fact]
    public void Sets_for_a_position_come_with_the_position()
    {
        var l = DataCols.OfData; List<string> Names(params string[] at) { ColumnSets.Places[l.Id] = at.ToList(); try { return ColumnSets.Of(l).Select(s => s.Name).ToList(); } finally { ColumnSets.Places.Remove(l.Id); } }
        var gk = Names("GK"); Assert.Contains("Stats: goalkeeping", gk); Assert.Contains("Attributes: goalkeeper", gk); Assert.DoesNotContain("Stats: attacking", gk); Assert.DoesNotContain("Attributes: forward", gk);
        var st = Names("ST"); Assert.Contains("Attributes: forward", st); Assert.DoesNotContain("Stats: goalkeeping", st); Assert.DoesNotContain("Stats: defending", st); var any = Names(); Assert.DoesNotContain(any, n => n.StartsWith("Attributes")); Assert.Contains("Stats: attacking", any);
        foreach (string g in Posn.All.Select(s => s.Group).Distinct()) Assert.True(Names(g).Count(n => n.StartsWith("Attributes") || n.StartsWith("Stats")) >= 2, g);
    }

    [Fact]
    public void The_reset_button_is_there_only_while_a_list_isnt_as_it_comes()
    {
        var b = new ColumnBook(); Bx T() { var t = new Bx { W = 1000, H = 60 }; ColumnMenu.Buttons(t, b, Ind, 990, 5, 0, 0); return t; } Assert.DoesNotContain(All(T()), q => q.Do == "cols:reset"); b.Turn(Ind, "wage"); var (one, two) = (All(T()).Single(q => q.Do == "cols:reset"), All(T()).Single(q => q.Do?.StartsWith("cols:button") == true)); Assert.True(one.X + one.W <= two.X);
    }

    [Fact]
    public void Each_heading_says_that_it_can_be_pressed_or_moved_and_the_page_knows_where_it_stands()
    {
        var f = Trainings.Facts(); f.Of = Trainings.Says; f.Known = (_, _) => true; var v = Trainings.Chose(Ind, true, "", "Player", Ind.Standard.Skip(1).Append("wage").ToArray()); var tile = TrainingPeople.Individual(f, v, 2030, 867).Kids.First(q => q.Key == "people"); var shown = v.Cols.Shown(Ind);
        Assert.Equal(shown.Select(c => c.Key), tile.Grips.Select(g => g.Key)); Assert.True(tile.Grips[0].Stays); for (int i = 1; i < tile.Grips.Count; i++) Assert.True(tile.Grips[i].X >= tile.Grips[i - 1].X + tile.Grips[i - 1].W - 0.01f);
        foreach (var g in tile.Grips) { var b = tile.Kids.Find(q => q.X == g.X && q.Y == tile.GripY && q.W == g.W); Assert.NotNull(b); if (!g.Stays) Assert.True(b.Fill != null && b.Lit && b.Hand && b.Tip.Count > 0); }
    }

    // ---- Contracts, Finances > Wages and Transfer History, which draw themselves (OwnCols)

    private static readonly ColList[] Drawn = { OwnCols.OfContracts, OwnCols.OfWages, OwnCols.DealsIn, OwnCols.DealsSold, OwnCols.DealsLoan };

    [Fact]
    public void The_lists_that_draw_themselves_stand_side_by_side_and_find_each_column()
    {
        foreach (var l in Drawn) for (int from = 0; from < l.All.Length; from += 3) foreach (float w in new[] { 600f, 940f, 1320f, 1990f })
        {
            var b = new ColumnBook(); foreach (var c in l.All.Skip(from).Take(6)) b.Turn(l, c.Key); var at = OwnCols.Placed(b.Shown(l), w);
            Assert.Contains(at, c => c.C.Key == l.First); Assert.Equal(0, at[0].X); Assert.True(at[^1].X + at[^1].W <= w + 0.5f, $"{l.Id} {w}");
            for (int i = 0; i < at.Count; i++) { Assert.True(at[i].W >= at[i].C.Least - 1 && Sheet.Wide(at[i].C.Heading, 12, true) <= at[i].W, $"{l.Id} {at[i].C.Key} {at[i].W} least {at[i].C.Least} at {w}"); if (i > 0) Assert.Equal((double)(at[i - 1].X + at[i - 1].W), at[i].X, 2); Assert.Equal(at[i].C.Key, OwnCols.At(at, at[i].X + 1)); }
        }
    }

    [Fact]
    public void Each_column_of_a_deal_is_the_pages_own_or_one_added()
    {
        foreach (var c in Enum.GetValues<TransferPlan.Col>().Where(c => c != TransferPlan.Col.More)) { Assert.Equal(c, OwnCols.Plain(OwnCols.Key(c))); Assert.NotNull(OwnCols.DealsIn.Of(OwnCols.Key(c))); }
        foreach (string k in new[] { "best", "addons", "wage", "more", "" }) if (k != "more") Assert.Null(OwnCols.Plain(k));
        foreach (var (l, fee) in new[] { (OwnCols.DealsIn, true), (OwnCols.DealsSold, true), (OwnCols.DealsLoan, false) }) foreach (bool stats in new[] { false, true }) foreach (float w in new[] { 700f, 1000f, 1900f })
        {
            var b = new ColumnBook(); var now = TransferPlan.Columns(w, fee, stats).Select(c => OwnCols.Key(c.Col)).ToList(); b.Comes(l, now); Assert.Equal(now, b.Shown(l).Select(c => c.Key)); Assert.False(b.Own(l));
            b.Turn(l, "wage"); Assert.Equal(now.Append("wage"), b.Shown(l).Select(c => c.Key)); b.Turn(l, "wage"); Assert.False(b.Own(l));
        }
    }

    [Fact]
    public void Sorted_back_keeps_those_without_a_value_last()
    {
        var v = new Dictionary<string, ColVal> { ["a"] = new() { Num = 2, Text = "2" }, ["b"] = new(), ["c"] = new() { Num = 9, Text = "9" }, ["d"] = new() { Num = 2, Text = "2" } };
        Assert.Equal("c,a,d,b", string.Join(",", OwnCols.Sorted(v.Keys, k => v[k], false, false))); Assert.EndsWith(",b", string.Join(",", OwnCols.Sorted(v.Keys, k => v[k], false, true))); Assert.StartsWith("a,c", string.Join(",", OwnCols.Sorted(new[] { "b", "c", "a" }, k => v[k], true, false)));
    }

    // ---- a competition's table, and its teams compared

    [Theory]
    [InlineData(2061, 889)] [InlineData(1980, 760)] [InlineData(2560, 1000)]
    public void A_league_table_with_any_columns_has_no_cut_line_and_every_team(float w, float h)
    {
        foreach (var (name, t) in Comps.Tables()) foreach (var seven in Enumerable.Range(0, 5).Select(i => CompTablePlan.OfTable.All.Skip(1 + i * 5).Take(7).ToList()))
        {
            if (t.F.Table.Count == 0) continue; var a = CompTablePlan.Tile(w, h); float tw = a.W - 2, th = a.H - 56; var v = new TableLook(); CompTablePlan.Own(t, v, tw); foreach (string k in CompTablePlan.Comes(t).Skip(1)) v.Cols.Turn(CompTablePlan.OfTable, k); foreach (var c in seven) v.Cols.Turn(CompTablePlan.OfTable, c.Key);
            var page = CompTablePlan.Table(t, tw, th, v); Assert.Equal(t.F.Table.Count, page.Kids.Count(k => k.Key.StartsWith("row"))); Assert.NotNull(CompTablePlan.Own(t, v, tw));
            foreach (var line in page.Kids) { if (line.Key != "key") Line(name, line); foreach (var b in All(line).Skip(1)) { if (!string.IsNullOrEmpty(b.Text) && !b.Narrow) Assert.True(Sheet.Wide(b.Text, b.Size, b.Bold) / 1.04f <= b.W + 1, $"{name}: '{b.Text}' in {b.W}"); } }
            foreach (var c in CompTablePlan.Own(t, v, tw)) Assert.Equal(c.C.Key, CompTablePlan.ColumnAt(t, v, tw, c.X + c.W / 2)); var row = page.Kids.Find(k => k.Key == "row0"); var team = CompTablePlan.Own(t, v, tw).Find(c => c.C.Key == "team"); Assert.False(row.AltAt(team.X + 20, 5)); Assert.True(row.AltAt(team.X + team.W + 20, 5)); Assert.True(row.AltAt(20, 5));
        }
        static void Line(string at, Bx row) { var l = (row.Kids ?? new()).Where(k => k.Text != null || k.Badge != null || k.Kids != null).ToList(); foreach (var x in l) { Assert.True(x.X >= -1 && x.X + x.W <= row.W + 1, $"{at} {row.Key}: {x.Key ?? x.Text}"); foreach (var y in l) if (x != y) Assert.False(x.X + 0.5f < y.X + y.W && y.X + 0.5f < x.X + x.W, $"{at} {row.Key}: {x.Key ?? x.Text} ({x.X} {x.W}) and {y.Key ?? y.Text} ({y.X} {y.W})"); } }
    }

    [Fact]
    public void A_league_table_without_a_choice_stands_as_it_did()
    {
        static string Said(Bx b) => string.Join("|", All(b).Where(q => q.Text != null).Select(q => $"{q.Text} {q.W}"));
        foreach (var (name, t) in Comps.Tables()) { var a = CompTablePlan.Table(t, 1384, 815); var b = CompTablePlan.Table(t, 1384, 815, new TableLook()); if (t.F.Table.Count > 0) foreach (var k in a.Kids.Where(k => k.Key != "key")) Assert.Equal(Said(k), Said(b.Kids.Find(q => q.Key == k.Key))); Assert.Equal("points", CompTablePlan.ColumnAt(t, new TableLook(), 1384, CompTablePlan.Where(t, 1384).Pts + 10)); }
    }

    [Fact]
    public void Teams_are_compared_by_the_columns_chosen_and_a_cup_in_two_halves_by_its_own()
    {
        var f = Stats.League(); foreach (string tab in CompStatsRule.Tabs) for (int from = 0; from < 26; from += 4) foreach (float w in new[] { 1980f, 2061f, 2560f })
        {
            var list = CompStatsRule.ListOfTab(tab); var v = new CsPick { Tab = tab, Cols = new() }; var std = CompStatsRule.ColumnsOf(f, tab); Assert.Equal(std.Select(c => c.Key), CompStatsRule.ColumnsOf(f, tab, v.Cols).Select(c => c.Key));
            foreach (var c in std) v.Cols.Turn(list, c.Key); foreach (var c in CompStatsRule.All.Skip(from).Take(4)) v.Cols.Turn(list, c.Key); Assert.Equal(CompStatsRule.All.Skip(from).Take(4).Select(c => c.Key), CompStatsRule.ColumnsOf(f, tab, v.Cols).Select(c => c.Key));
            var page = CompStatsPlan.Build(f, v, w, 889); var t = page.Kids.Find(k => k.Key == "teams"); Assert.Equal("cols:open", t.Alt); Assert.False(t.AltAt(200, 300)); Assert.True(t.AltAt(600, 300));
            foreach (var b in All(t).Where(b => !string.IsNullOrEmpty(b.Text) && !b.Narrow)) Assert.True(Sheet.Wide(b.Text, b.Size, b.Bold) / 1.04f <= b.W + 1, $"{tab} {from} {w}: '{b.Text}' in {b.W}"); foreach (var b in t.Kids) Assert.True(b.X >= 0 && b.X + b.W <= t.W && b.W > 0);
            Assert.Equal(CompStatsRule.All[from].Key, CompStatsPlan.ColumnAt(f, v, w, 480));
        }
        var cup = Stats.Cup(); var q = new CsPick { Cols = new() }; q.Cols.Turn(CompStatsRule.ListOfTab("Overview"), "shots"); Assert.Equal(new[] { "gf", "ga" }, CompStatsRule.ColumnsOf(cup, "Overview", q.Cols).Select(c => c.Key)); Assert.Null(CompStatsPlan.Build(cup, q, 2061, 889).Kids.Find(k => k.Key == "teams").Alt);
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

    // ---- Recruitment > Scouting: Find Players

    private static List<string> Found(Recruiting f, RecruitView v) => All(FindPlan.Build(f, v, 2061, 889).Kids.First(k => k.Key == "rows")).Where(b => b.Do?.StartsWith("sel:") == true && b.Face == null).Select(b => b.Do.Substring(4)).Distinct().ToList();

    [Fact]
    public void Find_players_goes_by_any_column_and_back()
    {
        var f = Finds.Full(); var l = FindPlan.OfFind; RecruitView With(string sort) { var v = Recruits.Chose(true, null, "", "age", "club", "ability", "role", "score", "value", "scouts", "rank", "wage", "ends", "s:xg", "a:pace", "position"); v.Find.Sort = sort; return v; }
        var plain = Found(f, With("")); Assert.True(plain.Count > 4); Prospect P(string id) => f.Found.Find(t => t.Id == id); Assert.Equal(plain, Found(f, With("nothing")));
        foreach (var c in new[] { "age", "wage", "value", "ends", "score", "scouts", "rank", "role", "ability", "club", "name", "s:xg", "a:pace" }) { var o = Found(f, With(c)); Assert.Equal(plain.OrderBy(s => s), o.OrderBy(s => s)); Assert.NotEqual("", l.Of(c).Name); }
        var all = plain.Select(P).ToList(); Assert.Equal(all.Min(t => t.Age), P(Found(f, With("age"))[0]).Age); Assert.Equal(all.Max(t => t.Score), P(Found(f, With("score"))[0]).Score); Assert.Equal(all.Where(t => !double.IsNaN(t.Wage)).Max(t => t.Wage), P(Found(f, With("wage"))[0]).Wage);
    }

    [Fact]
    public void Every_column_of_find_players_has_something_to_say_and_none_breaks_the_page()
    {
        var f = Finds.Full(); var l = FindPlan.OfFind; foreach (var c in l.All.Skip(1)) foreach (bool known in new[] { true, false }) { var v = Recruits.Chose(false, c.Key, c.Group, c.Key); v.Find.Sort = c.Key; if (!known) { v.Of = null; v.Known = null; } var page = FindPlan.Build(f, v, 1980, 800); Assert.Contains(All(page), b => b.Do == "sort:" + c.Key || b.Do == "sort:"); }
        foreach (var e in new[] { Finds.Sparse(), new Recruiting() }) { var v = Recruits.Chose(true, "", "Player", "score"); Assert.NotNull(FindPlan.Build(e, v, 1980, 800)); }
        Assert.Contains(l.All, c => c.Key == "a:pace" && RecruitCols.Asked(c)); Assert.DoesNotContain(l.All, c => RecruitCols.Asked(c) && c.Key is "s:xg" or "value" && RecruitCols.Asked(c));
    }

    [Fact]
    public void A_right_click_on_find_players_takes_the_column_under_it_and_leaves_the_names_to_FM()
    {
        var f = Finds.Full(); var v = Finds.View(); var l = FindPlan.OfFind; var page = FindPlan.Build(f, v, 2061, 889); var t = page.Kids.First(k => k.Key == "list"); Assert.Equal("cols:open", t.Alt); var seen = new List<string>();
        for (float x = t.X + 2; x < t.X + t.W - 3; x += 4) { string c = FindPlan.ColumnAt(v, l, 2061, x); if (string.IsNullOrEmpty(c)) continue; if (!seen.Contains(c)) seen.Add(c); Assert.True(t.AltAt(x - t.X, 69)); if (c != "name") Assert.True(t.AltAt(x - t.X, 300)); }
        Assert.Equal(v.Cols.Shown(l).Select(c => c.Key), seen); float mid = Enumerable.Range(0, (int)t.W).Select(i => t.X + i).Where(x => FindPlan.ColumnAt(v, l, 2061, x) == "name").Average(); Assert.False(t.AltAt(mid - t.X, 300)); Assert.False(t.AltAt(mid - t.X, 20));
        float age = Enumerable.Range(0, (int)t.W).Select(i => t.X + i).Where(x => FindPlan.ColumnAt(v, l, 2061, x) == "age").Average(); Assert.True(ColumnMenu.Press($"open:{age}:300", v.Cols, l, v.Pick, x => FindPlan.ColumnAt(v, l, 2061, x))); Assert.Equal("age", v.Pick.Col); Assert.Contains(FindPlan.Build(f, v, 2061, 889).Kids, k => k.Key == "menu");
        ColumnMenu.Press("drop:age", v.Cols, l, v.Pick); Assert.False(v.Cols.Has(l, "age")); Assert.Equal("find-players|name,club,side,scouts,ability,role,score,value,wage,joins", v.Cols.Write().Trim().Split('\n')[0].TrimEnd('|'));
    }

    // ---- Training > Intensity

    [Theory] [InlineData(1980)] [InlineData(2061)] [InlineData(2400)]
    public void The_intensity_stands_as_it_did_until_something_is_chosen(float w)
    {
        void Same((float X, float W)[] old, List<ColAt> at) { Assert.Equal(old.Length, at.Count); for (int i = 0; i < old.Length; i++) { Assert.InRange(at[i].X - old[i].X, -1.1f, 1.1f); Assert.InRange(at[i].W - old[i].W, -1.1f, 1.1f); } }
        var l = new TrainLook(); var t = Trainings.Facts(); TrainingGroups.Intensity(t, l, w, 860); float pw = w - 28 - 12 - l.Rules, seg = l.Levels; bool load = pw - 24 - seg > 230 + 118 + 80 + 96 + 90 + 60, risk = pw - 24 - seg > 230 + 118 + 80 + 96 + 48; var now = TrainingPeople.Placed(l, TrainingPeople.OfIntensity, w);
        Assert.Equal(new[] { "name", "position", "condition" }.Concat(risk ? new[] { "risk" } : new string[0]).Concat(load ? new[] { "load" } : new string[0]).Append("intensity"), now.Select(c => c.C.Key)); if (risk && load) Same(RecruitDraw.Columns(pw - 24, 12, -1, 130, 76, 96, 88, seg), now);
    }

    [Fact]
    public void Each_column_of_the_intensity_can_be_shown_and_goes_by_a_press()
    {
        var t = Trainings.Facts(); t.Of = Trainings.Says; t.Known = (_, _) => true; var l = TrainingPeople.OfIntensity;
        foreach (bool alone in new[] { false, true }) foreach (var c in l.All.Where(c => c.Key != "name"))
        {
            var k = Trainings.Chose(l, alone, "", "Player", c.Key); k.Sort = c.Sort != "" ? c.Sort : c.As != ColAs.Page ? ColumnRule.By + c.Key : ""; var page = TrainingGroups.Intensity(t, k, 1980, 800); Assert.Contains(All(page), b => b.Text == c.Heading);
            var tile = page.Kids.First(q => q.Key == "people"); var at = TrainingPeople.Placed(k, l, 1980).Find(q => q.C.Key == c.Key); Assert.Equal(c.Key, TrainingPeople.ColumnAt(k, l, 1980, tile.X + 1 + at.X + 5)); Assert.True(tile.AltAt(at.X + 5, 200)); Assert.False(tile.AltAt(60, 200)); Assert.Equal(alone, !page.Kids.Any(q => q.Key == "conditions")); Assert.Equal(t.Men.Count, TrainingPeople.InOrder(t, k, l).Count);
        }
    }

    // ---- the data list in Player Database

    private static readonly ColList Data = DataCols.OfData;

    [Fact]
    public void The_data_list_starts_from_what_it_shows_at_that_moment()
    {
        var b = new ColumnBook(); var now = RecruitPlan.Columns(1454, new[] { 0, 1, 2, 5, 6, 7 }); b.Comes(Data, now.Select(DataCols.Key).ToList()); Assert.False(b.Own(Data)); Assert.Contains("s:xg", Now(b, Data)); Assert.DoesNotContain("best1", Now(b, Data));
        Assert.Equal(now.Count, b.Shown(Data).Count); Assert.True(b.Turn(Data, "s:xg")); Assert.True(b.Own(Data)); b.Comes(Data, new() { "name", "best1" }); Assert.DoesNotContain("s:xg", Now(b, Data)); Assert.Contains("s:sh", Now(b, Data));
        var c = ColumnBook.Read(b.Write(), new[] { Data.Id }); Assert.Equal(Now(b, Data), Now(c, Data)); b.Reset(Data); Assert.Equal("name,best1", Now(b, Data));
    }

    [Fact]
    public void Every_column_of_the_data_list_has_its_place_and_can_be_found_again()
    {
        Assert.Equal(Data.All.Length, Data.All.Select(c => c.Key).Distinct().Count()); foreach (var r in ScoreRule.Raws) Assert.NotNull(Data.Of("s:" + r.Key.ToLowerInvariant())); foreach (var g in Data.All.GroupBy(c => c.Group)) Assert.Equal(g.Count(), g.Select(c => c.Name).Distinct().Count());
        foreach (var c in Data.All.Skip(1))
        {
            var at = DataCols.Columns(new[] { Data.Of("name"), c, Data.Of("score") }.Distinct(), 900); var q = at[1]; if (!c.Key.StartsWith("best")) { Assert.Equal(c.Key, DataCols.Key(q)); Assert.Equal(c.Key, DataCols.At(at, q.X + q.W / 2)); } Assert.True(q.W >= c.Least);
            if (q.Col == RecruitPlan.Col.Measure) { float room = c.Least - RecruitPlan.HeadPad - 2; var (s, size) = RecruitPlan.Heading_(ScoreRule.Raws[q.At].Label, ScoreRule.Raws[q.At].Short, room, true); Assert.True(Sheet.Wide(s, size, true) + 15 <= room, s); }
        }
        var two = DataCols.Columns(new[] { "name", "best2", "best3" }.Select(Data.Of), 900); Assert.Equal(new[] { 0, 1 }, two.Skip(1).Select(c => c.At));      // the best the row has columns for
        var on = new[] { "name", "best2", "score", "best3" }.Select(Data.Of).ToList(); var at3 = DataCols.Columns(on, 900); foreach (int i in new[] { 0, 1, 2, 3 }) Assert.Equal(on[i].Key, DataCols.Meant(DataCols.At(at3, at3[i].X + 5), on));      // and a right click takes the one that stands there
        Assert.Equal("best3", DataCols.Meant("best3", new[] { Data.Of("name") }));
    }

    [Fact]
    public void The_columns_of_the_data_list_stand_side_by_side_in_any_width()
    {
        var r = new Random(5); for (int n = 0; n < 3000; n++)
        {
            float room = r.Next(700, 2100); var on = new List<ListCol> { Data.Of("name") }; for (int i = r.Next(12); i > 0; i--) { var c = Data.All[r.Next(Data.All.Length)]; if (!on.Contains(c)) on.Add(c); }
            var at = DataCols.Columns(on, room); float x = 0; foreach (var c in at) { Assert.Equal(x, c.X, 2f); x = c.X + c.W; } Assert.True(x <= room + 0.1f); Assert.Equal(RecruitPlan.Col.Player, at[0].Col);
        }
    }
}
