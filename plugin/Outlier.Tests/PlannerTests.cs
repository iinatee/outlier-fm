using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Outlier.Tests;

// The Squad Planner (owner 1 Jan 2027: "more fluid and intuitive ... more fun and beneficial to use"; "Build it as drawn")
public class PlannerTests
{
    private static IEnumerable<Bx> In(Bx b) => (b.Kids ?? new()).Concat(b.Row == null ? Array.Empty<Bx>() : Enumerable.Range(0, b.Rows).Select(b.Row).Where(r => r != null));
    private static IEnumerable<Bx> All(Bx b) { yield return b; foreach (var k in In(b)) foreach (var q in All(k)) yield return q; }

    [Theory, InlineData(2061, 889), InlineData(1900, 880), InlineData(1649, 889), InlineData(1495, 889), InlineData(1400, 800)]
    public void Nothing_is_cut_or_stands_over_its_place(float w, float h)
    {
        var bad = new List<string>(); foreach (var (name, page) in Planners.Pages(w, h)) Look(name, page, w, h); Assert.True(bad.Count == 0, string.Join("\n", bad.Distinct().Take(40)));
        void Look(string at, Bx b, float iw, float ih)
        {
            foreach (var k in In(b))
            {
                string here = $"{at}/{k.Key ?? k.Text ?? k.Do ?? "box"}"; if (k.W < 0 || k.H < 0) bad.Add($"{here} is {k.W} x {k.H}");
                if (!b.Clip && k.H != 1 && !(k.X >= -3.5f && k.Y >= -3.5f && k.X + k.W <= iw + 1.5f && (b.Scrolls || k.Y + k.H <= ih + 1.5f))) bad.Add($"{here}: {k.X},{k.Y} {k.W}x{k.H} in {iw}x{ih}");
                if (k.Text != null && !k.Wrap && !k.Narrow && k.Act == null && Sheet.Wide(k.Text, k.Size, k.Bold) > k.W + 1) bad.Add($"{here}: \"{k.Text}\" is {Sheet.Wide(k.Text, k.Size, k.Bold):0} wide in {k.W:0}"); Look(here, k, k.Edge != null ? k.W - 2 : k.W, k.Edge != null ? k.H - 2 : k.H);
            }
        }
    }

    [Theory, InlineData(2061, 889), InlineData(1495, 889), InlineData(1400, 800)]
    public void No_card_stands_over_another(float w, float h)
    {
        foreach (var (name, page) in Planners.Pages(w, h)) { var c = page.Kids.Where(k => k.Key?.StartsWith("card") == true).ToList(); foreach (var a in c) foreach (var b in c) if (a != b) Assert.False(a.X < b.X + b.W && b.X < a.X + a.W && a.Y < b.Y + b.H && b.Y < a.Y + a.H, $"{name}: {a.Key} {a.X},{a.Y} {a.W}x{a.H} over {b.Key} {b.X},{b.Y} {b.W}x{b.H}"); }
    }

    [Fact]
    public void Every_tile_has_a_name_of_its_own() { foreach (var (name, page) in Planners.Pages()) Assert.Equal(page.Kids.Count, page.Kids.Select(k => k.Key).Where(k => k != null).Distinct().Count()); }

    [Fact]
    public void Places_stand_as_in_the_formation()
    {
        (float, float) At(PlanFacts f, string key, int n = 0) { var s = f.Seats.Where(q => q.At.Key == key).ElementAt(n); return (s.X, s.Y); } var f = Planners.Facts(); Assert.Equal(11, f.Seats.Count); Assert.All(f.Seats, s => Assert.Equal((0, 1), (s.Nth, s.Of)));
        Assert.Equal((50, 0), At(f, "GK")); Assert.Equal((10, 2), At(f, "WBL")); Assert.Equal((90, 2), At(f, "WBR")); Assert.Equal(new[] { 25f, 50f, 75f }, f.Seats.Where(s => s.At.Key == "DC").Select(s => s.X)); Assert.Equal((50, 4), At(f, "ST"));
        f = Planners.Facts(false, "wing"); Assert.Equal((90, 2.5f), At(f, "MR")); Assert.Equal((10, 2), At(f, "WBL"));           // a winger alone on his line: at his side, between the rows, never in the middle
        f = Planners.Facts(false, "six"); Assert.Equal(6, f.Seats.Select(s => s.Y).Distinct().Count()); f = Planners.Facts(false, "352"); Assert.Equal((10, 1.5f), At(f, "WBL")); Assert.Equal((90, 1.5f), At(f, "WBR"));
    }

    // Two places that are alike share one of FM's lists: it is dealt out to them, and what is put at one of them doesn't change who comes first at the other
    [Fact]
    public void Places_that_share_a_list_deal_it_out()
    {
        var f = Planners.Facts(true); Assert.Equal(10, f.Lists.Count); Assert.Equal(11, f.Seats.Count); var two = f.Seats.Where(s => s.Of == 2).ToList(); Assert.Equal(2, two.Count);
        Assert.Equal(new[] { "Flôr", "Capobianco" }, PlannerRule.Of(f, 0, two[0])); Assert.Equal(new[] { "Spasojević" }, PlannerRule.Of(f, 0, two[1]));
        f.Plans = PlannerRule.Put(f.Plans, "Capobianco", 0, two[0], 0, two[1], 0); Assert.Equal("Flôr", PlannerRule.Of(f, 0, two[0])[0]); Assert.Equal("Capobianco", PlannerRule.Of(f, 0, two[1])[0]);
    }
    // FM keeps a list for a position, not for a role in it: two holding midfielders with other roles share one too, and each keeps its own role
    [Fact]
    public void Two_roles_in_one_position_share_a_list()
    {
        var f = Planners.Facts(true); int dm = f.Lists.FindLastIndex(l => l.Mask == 128); f.Lists.RemoveAt(dm); f.Plans = f.Plans.Select(p => p.Where((_, i) => i != dm).ToArray()).ToArray(); PlannerRule.Seat(f); var two = f.Seats.Where(s => s.At.Key == "DM").ToList();
        Assert.Equal(11, f.Seats.Count); Assert.Equal(2, two.Count); Assert.Equal(two[0].List, two[1].List); Assert.Equal(new[] { 1 << 4, 1 << 15 }, two.Select(s => (int)s.Role).OrderBy(x => x)); Assert.Equal(new[] { 0, 1 }, two.Select(s => s.Nth).OrderBy(x => x));
    }
    // Find Players for one of two that are alike: FM's own number of that very place, and the left one of them stands left whatever order FM names them in
    [Fact]
    public void A_place_knows_which_of_the_eleven_it_is()
    {
        var f = Planners.Facts(true); var l = f.Eleven.ToList(); int cb = Posn.Parse("D (C)"); f.Slots.AddRange(Enumerable.Range(0, 11).Select(i => 10 - i)); int a = l.FindIndex(e => e.Mask == cb), b = l.FindIndex(a + 1, e => e.Mask == cb); Assert.Equal(l[a].Role, l[b].Role);
        f.Eleven[a] = (cb | Spots.RightOf, l[a].Role, l[a].Man); f.Eleven[b] = (cb | Spots.LeftOf, l[b].Role, l[b].Man); PlannerRule.Seat(f); var of = f.Seats.Where(s => s.Of == 2).ToList(); Assert.Equal(2, of.Count); Assert.True(of[0].X < of[1].X);
        Assert.Equal((10 - b, cb | Spots.LeftOf), PlannerRule.Stands(f, of[0])); Assert.Equal((10 - a, cb | Spots.RightOf), PlannerRule.Stands(f, of[1])); Assert.Equal(11, f.Seats.Select(s => PlannerRule.Stands(f, s).Place).Distinct().Count());
        // FM keeps eleven lists, or the plan is for another tactic: by the position, and where that isn't in the team no number
        f = Planners.Facts(); f.Slots.AddRange(Enumerable.Range(0, 11)); Assert.Equal(0, PlannerRule.Stands(f, f.Seats[0]).Place); f.Eleven.Clear(); Assert.Equal((-1, 1), PlannerRule.Stands(f, f.Seats[0]));
    }
    [Fact]
    public void A_tactic_that_is_not_the_one_in_use_shows_what_FM_lists() { var f = Planners.Facts(true); f.Eleven.Clear(); f.Eleven.AddRange(Enumerable.Range(0, 11).Select(i => (1024, 32.0, "x"))); PlannerRule.Seat(f); Assert.Equal(10, f.Seats.Count); Assert.All(f.Seats, s => Assert.Equal(1, s.Of)); }

    [Fact]
    public void Gaps_are_places_without_cover_and_players_whose_contract_is_over_do_not_count()
    {
        var f = Planners.Facts(); string G(int s, int i) => PlannerRule.Gap(f, s, f.Seats[i]); Assert.Equal("No cover", G(1, 7)); Assert.Equal("Low ability", G(0, 6)); Assert.Equal("", G(0, 0));
        var v = f.Man("Voloshyn"); Assert.Equal(("Contract ends in June", PlannerRule.Tone.Warn), PlannerRule.Word(f, v, 0)); Assert.Equal(("Contract ends 2034", PlannerRule.Tone.Bad), PlannerRule.Word(f, v, 1)); Assert.True(PlannerRule.Gone(f, v, 1)); Assert.False(PlannerRule.Gone(f, v, 0));
        foreach (string id in new[] { "Bartlett", "Trujillo" }) f.Plans[1][0].Remove(id); Assert.Equal("Nobody for this place", G(1, 0)); Assert.Equal("2033/34", PlannerRule.Years(f, 0)); Assert.Equal("2035/36", PlannerRule.Years(f, 2)); f.PlansIn = false; Assert.Equal(0, PlannerRule.Gaps(f, 1));
        var on = f.Man("Willems"); Assert.Equal("On loan this season", PlannerRule.Word(f, on, 1).Words); v.Renewed = true; Assert.False(PlannerRule.Gone(f, v, 1));
    }

    // What is sent to FM always ends where the page says, whatever was changed: FM puts who is added last, and a move takes a player out and puts them back
    [Fact]
    public void The_steps_lead_to_what_was_wanted()
    {
        var r = new Random(7); var men = "abcdefghij".Select(c => c.ToString()).ToArray(); List<string>[][] Any() => Enumerable.Range(0, 3).Select(_ => Enumerable.Range(0, 4).Select(_ => men.OrderBy(_ => r.Next()).Take(r.Next(8)).ToList()).ToArray()).ToArray();
        for (int i = 0; i < 400; i++) { var has = Any(); var to = Any(); var at = PlannerRule.Copy(has); foreach (var s in PlannerRule.Steps(has, to)) PlannerRule.Done(at, s); Assert.True(PlannerRule.Same(at, to)); }
        var moved = PlannerRule.None(2); moved[0][0].Add("a"); var there = PlannerRule.None(2); there[0][1].Add("a"); Assert.Equal(new[] { PlannerRule.Do.Add, PlannerRule.Do.Remove }, PlannerRule.Steps(moved, there).Select(s => s.What));      // never at no place at all
        var p = Planners.Facts().Plans; Assert.Empty(PlannerRule.Steps(p, PlannerRule.Copy(p))); var q = PlannerRule.Copy(p); q[0][0].Reverse(); var back = q[0][0]; back.Clear(); back.AddRange(new[] { "Voloshyn", "Bartlett", "Trujillo" }); Assert.Equal(new PlannerRule.Step(PlannerRule.Do.Move, 0, 0, "Voloshyn", 0), Assert.Single(PlannerRule.Steps(p, q)));
    }

    [Fact]
    public void A_drop_lands_where_the_line_is()
    {
        var f = Planners.Facts(); var v = new PlannerView { Seat = 0 }; PlannerPlan.Build(f, v, 2061, 889); var gk = v.Spots.Where(s => s.Kind == "man" && s.In == "card" && s.Seat == 0).OrderBy(s => s.K).ToList(); Assert.Equal(3, gk.Count);
        PlannerPlan.Landing L(float x, float y, string m) => PlannerPlan.Lands(v, x, y, m).Value; var first = L(gk[0].X + 20, gk[0].Y + 2, "Renzo"); Assert.Equal((0, 0), (first.On.Seat, first.K)); var last = L(gk[2].X + 20, gk[2].Y + gk[2].H - 1, "Renzo"); Assert.Equal(3, last.K); Assert.Equal(2, L(gk[2].X + 20, gk[2].Y + gk[2].H - 1, "Bartlett").K);
        var tray = v.Spots.Single(s => s.Kind == "tray"); Assert.Equal(("tray", -1), (L(tray.X + 5, tray.Y + 5, "Renzo").On.Kind, L(tray.X + 5, tray.Y + 5, "Renzo").K)); Assert.Null(PlannerPlan.Lands(v, 5, 5, "Renzo"));
        // in every order a drop at the end or the start of a place is what the plan says then
        var to = f.Seats[0]; var p = PlannerRule.Put(f.Plans, "Bartlett", 0, to, 0, to, 2); Assert.Equal(new[] { "Trujillo", "Voloshyn", "Bartlett" }, p[0][0]); p = PlannerRule.Put(f.Plans, "Renzo", 0, f.Seats[8], 0, to, 0); Assert.Equal("Renzo", p[0][0][0]); Assert.DoesNotContain("Renzo", p[0][f.Seats[8].List]);
        p = PlannerRule.Put(f.Plans, "Renzo", 0, null, 2, to, 9); Assert.Equal("Renzo", p[2][0][^1]); Assert.Contains("Renzo", p[0][f.Seats[8].List]); p = PlannerRule.Put(f.Plans, "Renzo", 0, f.Seats[8], 0, null, 0); Assert.DoesNotContain("Renzo", p[0][f.Seats[8].List]);
    }

    [Fact]
    public void Everything_that_can_be_pressed_is_known()
    {
        var known = new HashSet<string> { "season", "mode", "menu", "undo", "tactic", "copy", "filter", "seat", "man", "find", "tray", "side", "from", "order", "add", "drop", "ask", "open", "list", "sort", "cols", "stay", "theirs" };
        var used = Planners.Pages().Concat(Planners.Pages(1495)).SelectMany(p => All(p.Item2)).Where(b => b.Do != null).Select(b => b.Do.Split(':')[0]).ToHashSet(); Assert.Empty(used.Except(known)); Assert.Empty(known.Except(used).Except(new[] { "cols" }));
    }

    [Fact]
    public void Who_can_be_added_is_not_there_yet_and_those_without_a_place_are_ours()
    {
        var f = Planners.Facts(); var s = f.Seats[7]; var o = PlannerRule.Others(f, 1, s, true, 0); Assert.DoesNotContain(o, m => m.Id is "Winklaar" or "Voloshyn"); Assert.Equal("Ortíz", o[0].Id); Assert.DoesNotContain(PlannerRule.Others(f, 1, s, true, 1), m => m.Id == "Renzo"); Assert.Equal(new[] { "van der Laan", "Begić" }.Select(n => n.Split(' ')[^1]), PlannerRule.Others(f, 1, s, false, 0).Select(m => m.Id));
        var t = PlannerRule.Out(f, 0); Assert.Equal(new[] { "Diaby-Traoré", "Goñi", "Hawsawi", "McKellar", "Perez", "Rasaq" }, t.Select(m => m.Id).OrderBy(x => x, StringComparer.Ordinal)); Assert.True(PlannerRule.Average(f, 0).Known);
    }

    [Fact]
    public void Both_lists_have_every_column_and_sort_by_it()
    {
        var f = Planners.Facts(); foreach (bool form in new[] { false, true }) { var v = new PlannerView { Mode = "list", Form = form }; var l = PlannerPlan.Lines(f, v); Assert.Equal(form ? 11 : 23, l.Count); foreach (string c in PlannerPlan.List(v).Standard) { v.Sort = c; Assert.Equal(l.Count, PlannerPlan.Lines(f, v).Count); } }
        var w = new PlannerView { Mode = "list", Sort = "age" }; Assert.Equal(18, PlannerPlan.Lines(f, w)[0].M.Age); w.Form = true; w.Season = 1; Assert.Same(PlannerPlan.OfPlan, PlannerPlan.List(w));
    }

    [Fact]
    public void An_ask_for_another_place_is_never_taken_for_this_one()
    {
        var f = new PlanFacts(); foreach (int m in new[] { 1, 16, 1048592, 2097168, 64, 256 }) f.Lists.Add(new PlanList { Mask = m }); const double no = double.NaN;
        Assert.True(PlannerRule.Meant(f, 0, 2, 5, 0, 2, 256)); Assert.True(PlannerRule.Meant(f, 0, 2, 5, 0, no, 256));
        Assert.False(PlannerRule.Meant(f, 0, 2, 5, 0, 2, 1));                                                                      // 0.58.1: a winger, while an ask for the goalkeeper was open
        Assert.False(PlannerRule.Meant(f, 0, 2, 5, 1, 2, 256)); Assert.False(PlannerRule.Meant(f, 0, 2, 5, 0, 1, 256)); Assert.False(PlannerRule.Meant(f, 0, 2, 5, 0, 2, 0)); Assert.False(PlannerRule.Meant(f, 0, 2, 5, no, 2, 256)); Assert.False(PlannerRule.Meant(f, 0, 2, 9, 0, 2, 256));
        Assert.True(PlannerRule.Meant(f, 0, 2, 4, 0, 2, 64 + 1048576)); Assert.False(PlannerRule.Meant(f, 0, 2, 2, 0, 2, 16)); Assert.False(PlannerRule.Meant(f, 0, 2, 2, 0, 2, 4194304 + 16));      // one of three centre-backs: only by its own number
    }

    [Fact]
    public void A_list_cut_short_is_not_taken_for_a_shorter_one()
    {
        List<string>[][] P(params string[] l) => new[] { new[] { l.ToList(), new List<string> { "x", "y", "z" } } }; var cut = new HashSet<(int, int)> { (0, 0) };
        Assert.True(PlannerRule.Same(P("a", "b", "c", "d"), PlannerRule.Beyond(P("a", "b", "c"), P("a", "b", "c", "d"), cut))); Assert.True(PlannerRule.Same(P("a", "b", "c"), PlannerRule.Beyond(P("a", "b", "c"), P("b", "a", "c", "d"), cut)));
        Assert.True(PlannerRule.Same(P("a", "b", "c"), PlannerRule.Beyond(P("a", "b", "c"), P("a", "b", "c", "d"), new HashSet<(int, int)>()))); Assert.True(PlannerRule.Same(P("a"), PlannerRule.Beyond(P("a"), null, cut)));
    }

    // 0.58.2: FM's page came back with the tactic in use, and the plan made in another one looked lost
    [Fact]
    public void The_tactic_looked_at_stays()
    {
        var l = new List<(string, int, object)> { ("4-3-3", 0, null), ("Diamond", 1, null) }; Assert.Equal(0, PlannerRule.Still("4-3-3", 0, l)); Assert.Equal(1, PlannerRule.Still("Diamond", 2, l)); Assert.Equal(1, PlannerRule.Still("Diamond", 0, l)); Assert.Equal(-1, PlannerRule.Still("5-2-3", 0, l)); Assert.Equal(1, PlannerRule.Still("", 1, l));
        Assert.Equal(0, PlannerRule.Next(new[] { 0, 1 }, new[] { 1 })); Assert.Equal(-1, PlannerRule.Next(new[] { 0, 1 }, new[] { 1, 0 }));
    }
}
