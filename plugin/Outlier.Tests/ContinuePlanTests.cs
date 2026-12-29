using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Xunit;

namespace Outlier.Tests;

// The Continue pop-up (ContinuePlan): both layouts on both widths of screen, with the made-up days of tools/club-preview.
public class ContinuePlanTests
{
    public static IEnumerable<object[]> Names() => Continues.Pages().Select(p => new object[] { p.Item1 });
    private static Bx Page(string name) => Continues.Pages().First(p => p.Item1 == name).Item2;
    private static IEnumerable<(Bx B, float X, float Y)> All(Bx b, float x = 0, float y = 0) =>
        new[] { (b, x + b.X, y + b.Y) }.Concat((b.Kids ?? new()).SelectMany(k => All(k, x + b.X, y + b.Y)));
    private static List<string> Words(Bx b) => All(b).Where(q => q.B.Text != null).Select(q => q.B.Text).ToList();
    private static Bx Tile(Bx p, string key) => p.Kids.First(k => k.Key == key);

    [Theory, MemberData(nameof(Names))]
    public void Nothing_leaves_its_tile_and_no_tile_lies_on_another(string name)
    {
        var p = Page(name);
        Assert.Equal(p.Kids.Count, p.Kids.Select(k => k.Key).Distinct().Count());
        foreach (var t in p.Kids)
        {
            Assert.True(t.X >= 0 && t.Y >= 0 && t.X + t.W <= p.W + 0.6f && t.Y + t.H <= p.H + 0.6f, $"{t.Key} leaves the panel");
            foreach (var (b, x, y) in (t.Kids ?? new()).SelectMany(k => All(k))) Assert.True(x >= -0.6f && y >= -1.1f && x + b.W <= t.W + 0.6f && y + b.H <= t.H + 1.1f, $"{t.Key}: '{b.Text}' {x},{y} {b.W}x{b.H} in {t.W}x{t.H}");
        }
        // a tile made again comes on top of the rest: only the ground may lie under others
        var over = p.Kids.Where(k => k.Key is not ("back" or "ground")).ToList();
        for (int i = 0; i < over.Count; i++) for (int j = i + 1; j < over.Count; j++)
        {
            var (a, b) = (over[i], over[j]);
            Assert.False(a.X + 0.6f < b.X + b.W && b.X + 0.6f < a.X + a.W && a.Y + 0.6f < b.Y + b.H && b.Y + 0.6f < a.Y + a.H, $"{a.Key} lies on {b.Key}");
        }
    }

    [Theory, MemberData(nameof(Names))]
    public void Every_line_of_text_has_room(string name)
    {
        foreach (var (b, _, _) in All(Page(name)).Where(q => q.B.Text != null && !q.B.Wrap))
            Assert.True(Sheet.Wide(b.Text, b.Size, b.Bold) * (b.Narrow ? 0.78f : 1) <= b.W * 1.04f + 1, $"'{b.Text}' at {b.Size} in {b.W}");
    }

    [Fact]
    public void Time_out_is_said_short_only_where_the_full_words_do_not_fit()
    {
        var o = new ContinueOut { Back = "between 11 weeks and 7 months", Brief = "3 mths" };
        Assert.Equal(o.Back, ContinuePlan.Away(o, 400)); Assert.Equal(o.Brief, ContinuePlan.Away(o, 100));
        Assert.Equal("3 mths", ContinuePlan.Away(new ContinueOut { Brief = "3 mths" }, 400));
        Assert.Equal("5 days", ContinuePlan.Away(new ContinueOut { Back = "5 days" }, 10));
    }

    [Fact]
    public void Only_the_clock_and_the_line_change_with_the_time()
    {
        static Dictionary<string, string> Said(ContinueFacts f) => ContinuePlan.Build(f, Look_.Full, 1967, 752).Kids.ToDictionary(k => k.Key, k => string.Join("|", All(k).Select(q => $"{q.B.X},{q.B.Y},{q.B.W},{q.B.H},{q.B.Text},{q.B.Fill},{q.B.Sig}")));
        var f = Continues.Day(); var a = Said(f); f.Minutes = 15; var b = Said(f);
        Assert.Equal(new[] { "clock", "line" }, a.Keys.Where(k => a[k] != b[k]).OrderBy(k => k));
    }

    [Fact]
    public void The_week_moves_on_at_midnight_and_a_played_match_is_not_the_next()
    {
        var f = Continues.Day();
        Assert.Equal((2033, 10, 6), f.From(10)[0].Date);
        f.Coming(); Assert.Equal("FC Groningen", f.Next.Opp.Name); Assert.Equal("WLWWL", f.NextForm);
        f.Today = (2033, 10, 9); Assert.Contains("Next match today", Words(ContinuePlan.Build(f, Look_.Full, 1967, 752)));
        f.Next.Result = "2 - 1"; f.Coming();
        Assert.Equal("Feyenoord", f.Next.Opp.Name); Assert.Equal((2033, 10, 12), f.NextDay); Assert.Equal("", f.NextForm + f.Shape);
        Assert.Contains("Next match in 3 days", Words(ContinuePlan.Build(f, Look_.Full, 1967, 752)));
        Assert.Contains("Away, 2 - 1", Words(Tile(ContinuePlan.Build(f, Look_.Strip, 1967, 334), "day0")));
    }

    [Fact]
    public void What_is_worth_knowing_is_true_and_changes_by_the_day()
    {
        var f = Continues.Day(); var all = ContinuePlan.Tells(f);
        Assert.Contains(all, t => t.Title == "Most goals scored in the Eredivisie");
        Assert.Contains(all, t => t.Title == "Fewest goals conceded in the Eredivisie");
        Assert.Contains(all, t => t.Title == "Mauricio Reyna leads the Eredivisie for expected assists");
        Assert.All(all, t => Assert.True(t.Rows.Count == 5 && t.Rows.Any(r => r.Ours)));
        Assert.NotEqual(ContinuePlan.Pick(all, (2033, 10, 6)).Title, ContinuePlan.Pick(all, (2033, 10, 7)).Title);
        Assert.Empty(ContinuePlan.Tells(Continues.First()));       // nothing played yet: nothing said of it
        Assert.Contains("No data yet", Words(Tile(ContinuePlan.Build(Continues.First(), Look_.Full, 1967, 752), "know")));
    }

    [Theory]
    [InlineData("WWWWW", "A have won their last five")] [InlineData("LLLLL", "A have lost their last five")] [InlineData("WDWDW", "A have not lost in their last five")]
    [InlineData("LDLDL", "A have not won in their last five")] [InlineData("WLWWL", "A have won three of their last five")] [InlineData("LWLDL", "A have lost three of their last five")] [InlineData("WW", "")]
    public void Form_in_words(string form, string said) => Assert.Equal(said, ContinuePlan.Run("A", false, form));

    [Fact]
    public void The_gap_to_the_top()
    {
        var f = Continues.Day(); Assert.Equal("1 point behind Ajax", ContinuePlan.Gap(f));
        (f.Table[0].Pos, f.Table[1].Pos) = (2, 1); f.Table[1].Points = "21"; Assert.Equal("2 points ahead of Ajax", ContinuePlan.Gap(f));
        f.Table[1].Points = "19"; Assert.Equal("Level on points with Ajax", ContinuePlan.Gap(f));
        Assert.Equal("", ContinuePlan.Gap(Continues.First()));
    }

    [Theory]
    [InlineData("GameDate { Data1 = 266540813, Type = FmdateSiDate }", 9 * 60)] [InlineData("GameDate { Data1 = 266541612, Type = FmdateSiDate }", 16 * 60 + 45)]      // both beside FM's top bar on the owner's pictures
    [InlineData("0 Days, 3 Hours, 3 Minutes", -1)] [InlineData("", -1)] [InlineData(null, -1)] [InlineData("GameDate { Data1 = 9 }", -1)]
    public void The_time_is_in_FMs_date(string s, int minutes) => Assert.Equal(minutes, ContinuePlan.TimeIn(s));

    [Fact]
    public void Another_teams_name_goes_without_the_clubs() { Assert.Equal("Under-21s", ContinuePlan.Side("Roda JC Kerkrade Under-21s", "Roda JC Kerkrade")); Assert.Equal("Jong Ajax", ContinuePlan.Side("Jong Ajax", "Ajax")); }

    // The owner 29 Dec 2026: "Can this show the training schedule a bit cleaner?"
    [Theory, InlineData(Look_.Full), InlineData(Look_.Strip)]
    public void A_days_three_sessions_stand_in_order_in_their_kinds_colours_and_rest_is_words(int look)
    {
        var f = Continues.Day(); f.Days.Clear(); var d = new ContinueDay { Date = f.Today }; f.Days.Add(d);
        d.Train("Pressing Trap", 4); d.Train("Rest", 300); d.Train("Light Conditioning", 302); d.Games.Add(new ContinueGame { Opp = new Named("PSG"), Team = "U21s", At = "H" });
        var day = ContinuePlan.Build(f, look, 1967, look == Look_.Full ? 752 : 334).Kids.First(k => k.Key == "day0"); var all = day.Kids;
        Bx Word(string s) => all.Single(k => k.Text == s);
        Assert.True(Word("Pressing Trap").Y < Word("Rest").Y && Word("Rest").Y < Word("Light Conditioning").Y && Word("Light Conditioning").Y < Word("U21s, home").Y);
        Assert.Equal(new[] { TrainingRule.Colour(TrainingRule.Kind.Tactics), TrainingRule.Colour(TrainingRule.Kind.Physical) }, all.Where(k => k.Kids?.Count == 1 && k.H == 26).Select(k => k.Kids[0].Fill.Value));
        d.Games.Insert(0, new ContinueGame { Opp = new Named("Ajax"), At = "H", Time = "20:00" });          // a match of yours takes their place
        var match = ContinuePlan.Build(f, look, 1967, look == Look_.Full ? 752 : 334).Kids.First(k => k.Key == "day0"); Assert.DoesNotContain(match.Kids, k => k.Text is "Rest" or "Pressing Trap"); Assert.Contains(match.Kids, k => k.Text == "U21s, home");
    }

    [Fact]
    public void Every_look_fits_the_screen_and_has_its_card_in_the_layout_panel()
    {
        Assert.Equal(Look_.Count, LayoutRule.Continue.Words.Length);
        foreach (var (_, w, h) in Continues.Screens) for (int look = 0; look < Look_.Count; look++)
        {
            var p = ContinuePlan.Place(look, w, h);
            Assert.True(p.X >= 0 && p.Y >= 0 && p.X + p.W <= w && p.Y + p.H <= h);
            if (look is Look_.Strip or Look_.Bar) Assert.True(p.Y > h / 2);
            if (look == Look_.Side) Assert.True(p.X > w / 2);
        }
        Assert.False(ContinuePlan.Fits(1200, 945));
    }

    [Fact]
    public void Its_code_runs_ahead_and_costs_little()
    {
        Assert.True(ContinuePlan.Exercise() > 20);
        var f = Continues.Long(); for (int i = 0; i < 50; i++) ContinuePlan.Build(f, Look_.Full, 1967, 752);
        var t = Stopwatch.StartNew(); for (int i = 0; i < 100; i++) ContinuePlan.Build(f, Look_.Full, 1967, 752);
        Console.WriteLine($"ContinuePlan.Build: {t.Elapsed.TotalMilliseconds / 100:0.00} ms");
        Assert.True(t.Elapsed.TotalMilliseconds / 100 < 10);
    }
}
