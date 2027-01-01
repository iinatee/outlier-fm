using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Outlier.Tests;

public class OverTests
{
    private static BookMatch S(string shape, double[] set = null, long role = 1) => new() { Shape = shape, Set = set ?? Array.Empty<double>(), Men = Enumerable.Range(0, 11).Select(i => new BookMan { Began = true, Pos = 1 << i, Role = i < 3 ? role : 5 }).ToList() };
    private static string Said(params BookMatch[] m) => string.Join("; ", OverRule.Changes(m.ToList()).Select(c => $"{c.At} {c.Name}"));

    [Fact] public void A_change_is_what_stays()
    {
        Assert.Equal("2 4-4-2 to 3-5-2", Said(S("4-4-2"), S("4-4-2"), S("3-5-2"), S("3-5-2"))); Assert.Equal("", Said(S("4-4-2"), S("3-5-2"), S("4-4-2"))); Assert.Equal("1 4-4-2 to 3-5-2", Said(S("4-4-2"), S("3-5-2")));
        Assert.Equal("2 3 roles changed", Said(S("4-4-2"), S("4-4-2"), S("4-4-2", null, 9), S("4-4-2", null, 9))); Assert.Equal("", Said(S("4-4-2"), S("4-4-2", null, 9), S("4-4-2")));
        Assert.Equal("2 1 instruction changed", Said(S("4-4-2", new[] { 1.0, 2 }), S("4-4-2", new[] { 1.0, 2 }), S("4-4-2", new[] { 1.0, 3 }), S("4-4-2", new[] { 1.0, 3 }))); Assert.Equal("", Said(S("4-4-2"), S("4-4-2"), S("4-4-2", new[] { 1.0, 3 })));      // not known of matches read later
        Assert.Equal("", Said(S("4-4-2"), S(""), S("4-4-2")));
    }

    [Fact] public void Chance_as_the_tables_have_it()
    {
        Assert.Equal(0.0067, OverRule.Chance(new double[] { 1, 2, 3, 4, 5 }, new double[] { 5, 6, 7, 8, 5.5 }), 3); Assert.Equal(1, OverRule.Chance(new double[] { 1, 2, 3 }, new double[] { 1, 2, 3 }), 6); Assert.True(double.IsNaN(OverRule.Chance(new double[] { 1, 2 }, new double[] { 1, 2, 3 })));
        Assert.Equal("Clear", OverRule.Word(0.005)); Assert.Equal("Likely", OverRule.Word(0.05)); Assert.Equal("Could be chance", OverRule.Word(0.4)); Assert.Equal("Too few matches", OverRule.Word(double.NaN));
    }

    [Fact] public void The_periods()
    {
        var b = Overs.Career(); OverFacts W(string period, string with = "before") => OverRule.Work(b, new() { Period = period, With = with }, Overs.Us, Overs.Today); (int, int, int, int) Sp(OverFacts f) => (f.A0, f.A1, f.B0, f.B1);
        var f = W("tactic"); Assert.Equal(new[] { "4-3-3 to 4-4-2", "4-4-2 to 3-4-2-1" }, f.Changes.Select(c => c.Name)); Assert.Equal((8, 19, 19, 27), Sp(f)); Assert.Equal((0, 8, 8, 19), Sp(W("tactic:0"))); Assert.Equal((0, 22, 22, 27), Sp(W("5"))); Assert.Equal((17, 22, 22, 27), Sp(W("5", "same"))); Assert.Equal((0, 27, 17, 27), Sp(W("10", "season")));
        Assert.Equal(8, f.Is.N); Assert.Equal(f.Is.N, f.Is.Won + f.Is.Drawn + f.Is.Lost); var last = W("all", "last"); Assert.True(last.Apart); Assert.Equal(46, last.Was.N); Assert.Equal(new[] { "2024/25", "2025/26", "2026/27" }, f.Seasons);
        Assert.Equal(1, BookRule.Date(W("jan").Matches[W("jan").B0].Day).Month); Assert.All(OverRule.Work(b, new() { Comp = "FA Cup" }, Overs.Us, Overs.Today).Matches, m => Assert.Equal("FA Cup", m.Comp));
    }

    [Fact] public void Both_periods_stand_on_one_ruler_and_the_better_is_further_right()
    {
        var f = OverRule.Work(Overs.Career(), new(), Overs.Us, Overs.Today); foreach (var l in f.Lines.Where(l => !float.IsNaN(l.At) && !float.IsNaN(l.WasAt) && l.At is > 0.01f and < 0.99f && l.WasAt is > 0.01f and < 0.99f)) Assert.Equal(l.Low ? l.Is < l.Was : l.Is > l.Was, l.At > l.WasAt);
        Assert.Equal(14, f.Lines.Count); Assert.True(float.IsNaN(f.Lines.Single(l => l.Key == "sha").At)); foreach (string k in new[] { "xg", "sh", "sot", "cc", "poss", "pas", "prog", "xga", "ppda", "won", "tck", "hdr", "km" }) Assert.False(float.IsNaN(f.Lines.Single(l => l.Key == k).At), k);
    }

    [Fact] public void A_player_s_row_is_as_the_league_s()
    {
        var b = new Book { ManKeys = { "TotalShots", "PassCompleted", "PassAttempts", "GoalMistakes", "TotalSaves", "Conceded", "DistanceRan" } }; var two = new[] { new BookMan { Mins = 90, V = new[] { 3.0, 30, 40, 1, 4, 1, 9.0 } }, new BookMan { Mins = 45, V = new[] { 0.0, 15, 20, 0, 0, 0, 5.0 } }, new BookMan { V = new[] { 50.0, 1, 1, 1, 1, 1, 1 } } };      // the third: minutes unknown, so not counted
        var r = OverRule.Row(b, two, 1); Assert.Equal(2.0, r[ScoreRule.At("Sh")], 4); Assert.Equal(75.0, r[ScoreRule.At("Pas%")], 4); Assert.Equal(1, r[ScoreRule.At("Mis")]); Assert.Equal(80.0, r[ScoreRule.At("Sv%")], 4); Assert.Equal(135, r[ScoreRule.Raws.Length + 1]); Assert.True(float.IsNaN(r[ScoreRule.At("xGP")])); Assert.Equal(0, r[ScoreRule.At("CS")]);
    }

    [Fact] public void Under_180_minutes_has_no_score()
    {
        var f = OverRule.Work(Overs.Career(), new() { Period = "5" }, Overs.Us, Overs.Today); Assert.All(f.Men, m => { if (m.Mins < 180) Assert.Null(m.Score); else Assert.InRange(m.Score.Value, 0, 100); }); Assert.Contains(f.Men, m => m.Mins is > 0 and < 180); Assert.Contains(f.Men, m => m.Change != null);
    }

    [Fact] public void Past_seasons_by_the_league_s_own_figures()
    {
        var f = OverRule.Work(Overs.Career(), new() { Past = true, Season = "2025/26", Whole = true }, Overs.Us, Overs.Today); Assert.Equal(1, f.Season); Assert.All(f.Lines, l => Assert.Equal(3, l.Years.Count)); var sh = f.Lines.Single(l => l.Key == "sh"); Assert.Equal(12.5, sh.Is, 2); Assert.InRange(sh.Place, 2, 19); Assert.Equal(20, f.Clubs.Count); Assert.Single(f.Clubs, c => c.Ours); Assert.NotEmpty(f.Best); Assert.Contains(f.Men, m => m.Years.Count(y => y != null) == 3);
        var b = Overs.Career(); b.Leagues.RemoveAt(0); f = OverRule.Work(b, new() { Past = true }, Overs.Us, Overs.Today); Assert.All(f.Lines, l => Assert.True(double.IsNaN(l.Years[0].V)));      // not a nought
    }

    [Fact] public void The_ends_are_dragged_and_never_cross()
    {
        var b = Overs.Career(); var p = new OverPick(); OverFacts W() => OverRule.Work(b, p, Overs.Us, Overs.Today); var f = W(); var r = new Random(3); for (int i = 0; i < 400; i++) { OverRule.Drag(p, f, r.Next(4), r.Next(-3, 32)); f = W(); Assert.True(0 <= f.A0 && f.A0 < f.A1 && f.A1 <= f.B0 && f.B0 < f.B1 && f.B1 <= 27, $"{f.A0} {f.A1} {f.B0} {f.B1}"); }
        Assert.Equal("own", p.Period); Assert.True(OverRule.Press(p, f, "period:5")); f = W(); Assert.Equal(22, f.B0); Assert.True(OverRule.Press(p, f, "from:12")); f = W(); Assert.Equal((0, 12, 12, 27), (f.A0, f.A1, f.B0, f.B1));
    }

    [Fact] public void Every_page_keeps_its_boxes_inside_and_its_words_whole()
    {
        var bad = new HashSet<string>(); foreach (var (w, h) in new[] { (2061f, 889f), (1980f, 1013f), (1980f, 800f) }) foreach (var (name, page) in Overs.Pages(w, h))
        {
            Assert.All(page.Kids, k => Assert.False(string.IsNullOrEmpty(k.Key), name)); Assert.Equal(page.Kids.Count, page.Kids.Select(k => k.Key).Distinct().Count());
            var chips = page.Kids[0].Kids.OrderBy(k => k.X).ToList(); for (int i = 1; i < chips.Count; i++) if (chips[i].X < chips[i - 1].X + chips[i - 1].W) bad.Add($"head {name} {w}: {chips[i].X} after {chips[i - 1].X + chips[i - 1].W}");
            foreach (var k in page.Kids) { Assert.True(k.X >= 0 && k.Y >= 0 && k.X + k.W <= w + 0.5f && k.Y + k.H <= h + 0.5f, $"{name} {k.Key}"); Inside(name, k); }
        }
        Assert.True(bad.Count == 0, string.Join("\n", bad.Take(25)));
        void Inside(string name, Bx b)
        {
            if (b.Text != null && !b.Wrap && Sheet.Wide(b.Text, b.Size, b.Bold) > b.W + 1) bad.Add($"'{b.Text}' {Sheet.Wide(b.Text, b.Size, b.Bold)} in {b.W} ({name})");
            foreach (var k in b.Every()) { if (!(k.X >= -2 && k.X + k.W <= b.W + 10 && (b.Scrolls || k.Y >= -2 && k.Y + k.H <= b.H + 6))) bad.Add($"{name}: {k.Text ?? k.Do ?? "box"} at {k.X},{k.Y} {k.W}x{k.H} in {b.W}x{b.H}"); Inside(name, k); }
        }
    }

    [Fact] public void An_end_is_found_where_it_stands()
    {
        var f = OverRule.Work(Overs.Career(), new(), Overs.Us, Overs.Today); float w = 2061, one = OverPlan.Step(f, w); Assert.Equal(0, OverPlan.End(f, w, 8 * one + 3, 80)); Assert.Equal(1, OverPlan.End(f, w, 19 * one - 4, 80)); Assert.Equal(2, OverPlan.End(f, w, 19 * one + 4, 80)); Assert.Equal(3, OverPlan.End(f, w, 27 * one - 3, 80)); Assert.Equal(-1, OverPlan.End(f, w, 12.5f * one, 80)); Assert.Equal(-1, OverPlan.End(f, w, 8 * one, 5)); Assert.Equal(12, OverPlan.Gap(f, w, 12.2f * one));
    }
    [Theory] [InlineData("Man City", "MCI")] [InlineData("Man Utd", "MUT")] [InlineData("Bournemouth", "BOU")] [InlineData("B", "")] public void Three_letters_tell_a_city_s_clubs_apart(string name, string code) => Assert.Equal(code, OverPlan.Code(name));
    [Fact] public void A_name_written_in_two_ways_is_one_player()
    {
        var b = Overs.Career(1); foreach (var m in b.Matches) foreach (var p in m.Men.Where(p => p.Name == "Adam Wharton")) { p.Rec = 5; p.Name = "A. Wharton"; } Assert.Equal(1, OverRule.Work(b, new() { Past = true }, Overs.Us, Overs.Today).Men.Count(m => m.Name.EndsWith("Wharton"))); Assert.NotNull(OverRule.Work(b, new() { Period = "all" }, Overs.Us, Overs.Today).Men.Single(m => m.Name == "A. Wharton").Score);
    }
    [Fact] public void All_of_the_season_is_held_against_the_last_one() { var b = Overs.Career(); var p = new OverPick(); OverRule.Press(p, OverRule.Work(b, p, Overs.Us, Overs.Today), "period:all"); Assert.Equal("last", p.With); b = Overs.Career(1); p = new(); OverRule.Press(p, OverRule.Work(b, p, Overs.Us, Overs.Today), "period:all"); Assert.Equal("before", p.With); }
    [Fact] public void It_is_quick_enough_to_follow_the_mouse() { var b = Overs.Career(); var p = new OverPick(); OverRule.Work(b, p, Overs.Us, Overs.Today); OverPlan.Exercise(); var t = System.Diagnostics.Stopwatch.StartNew(); for (int i = 0; i < 20; i++) OverRule.Work(b, p, Overs.Us, Overs.Today); Assert.True(t.ElapsedMilliseconds / 20.0 < 40, $"{t.ElapsedMilliseconds / 20.0} ms"); }
}
