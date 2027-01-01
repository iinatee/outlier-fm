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

    // The owner 29 Dec 2026, on a month's holiday with 0.52: "the fixtures clumped and them disappeared rather than showing a displaying a
    // consistent frame of time". One reading was drawn all through it, and after its last day only days with a match were left
    private static ContinueFacts Holiday(int gone)
    {
        var f = Continues.Day(); f.Days.Clear(); var on = new DateTime(2026, 11, 21);
        for (int i = 0; i < 14; i++) { var d = new ContinueDay { Date = Of(on.AddDays(i)) }; d.Train("Attacking", 4); f.Days.Add(d); }
        foreach (int i in new[] { 0, 4, 7, 11, 14, 18, 22, 25 })
        {
            var d = f.Days.FirstOrDefault(q => q.Date == Of(on.AddDays(i)));
            if (d == null) f.Days.Add(d = new ContinueDay { Date = Of(on.AddDays(i)), Open = true });
            d.Games.Add(new ContinueGame { Opp = new Named("Club " + i), At = "H", Time = "15:00" });
        }
        f.Today = Of(on.AddDays(gone)); f.Coming();
        return f;
    }
    private static (int, int, int) Of(DateTime d) => (d.Year, d.Month, d.Day);

    [Theory, InlineData(0), InlineData(2), InlineData(5), InlineData(12), InlineData(22), InlineData(30)]
    public void The_same_stretch_of_days_shows_all_through_a_holiday(int gone)
    {
        var f = Holiday(gone); var first = new DateTime(2026, 11, 21).AddDays(gone);
        Assert.Equal(Enumerable.Range(0, 10).Select(i => Of(first.AddDays(i))), f.From(10).Select(d => d.Date));
        foreach (var (look, w, h, n) in new[] { (Look_.Full, 1967f, 752f, 10), (Look_.Strip, 1967f, 334f, 10), (Look_.Side, 0f, 0f, 7), (Look_.Week, 1967f, 574f, 7) })
        {
            var page = ContinuePlan.Build(f, look, w > 0 ? w : ContinuePlan.Place(look, 2258, 945).W, h > 0 ? h : 885);
            for (int i = 0; i < n; i++)
            {
                var on = first.AddDays(i); string said = string.Join("|", Words(Tile(page, "day" + i)));
                Assert.Contains(on.Day.ToString(), said);
                int day = (on - new DateTime(2026, 11, 21)).Days;
                Assert.Equal(day is 0 or 4 or 7 or 11 or 14 or 18 or 22 or 25, said.Contains("Club "));        // on its own day, and only there
                if (day > 13 && !said.Contains("Club ")) Assert.DoesNotContain("No events", said);              // not known isn't none
            }
        }
    }

    [Fact]
    public void A_match_past_the_days_read_is_still_the_next()
    {
        var f = Holiday(12); Assert.Equal("Club 14", f.Next.Opp.Name); Assert.Equal((2026, 12, 5), f.NextDay);
        f.Today = (2026, 12, 14); f.Coming(); Assert.Equal("Club 25", f.Next.Opp.Name);
    }

    [Fact]
    public void A_newer_reading_is_taken_over_while_the_panel_is_up()
    {
        var f = Holiday(3); var note = new ContinueNote { Title = "New" }; f.Notes.Clear(); f.Notes.Add(note); f.Minutes = 600; int boards = f.Boards.Count, news = f.News.Count;
        var r = Holiday(2); r.Days.RemoveAll(d => ContinuePlan.Number(d.Date) < ContinuePlan.Number(r.Today)); r.Days.Add(new ContinueDay { Date = (2026, 12, 8) }); r.Days[1].Sessions.Clear(); r.Days[1].Open = true;
        r.NextForm = "LLLLL"; r.Shape = "3-4-3"; r.Notes.Clear(); r.Boards.Clear(); r.News.Clear(); r.Minutes = 0; var table = r.Table.ToList();
        f.Take(r);
        Assert.Equal((2026, 11, 24), f.Today); Assert.Equal(600, f.Minutes); Assert.Same(note, f.Notes.Single());      // what is heard while it is up stays
        Assert.Contains(f.Days, d => d.Date == (2026, 12, 8)); Assert.Equal(table, f.Table); Assert.Equal(boards, f.Boards.Count); Assert.Equal(news, f.News.Count);
        Assert.Equal(new[] { "Attacking" }, f.Days.Single(d => d.Date == (2026, 11, 24)).Sessions);       // a day FM left out this time keeps what was known
        f.Coming(); Assert.Equal("Club 4", f.Next.Opp.Name); Assert.Equal("LLLLL", f.NextForm);
    }

    // 0.53, two weeks' holiday: the foot stood on one story and one message from the first day to the last
    [Theory]
    [InlineData("4h ago", 4)] [InlineData("9d ago", 216)] [InlineData("2w ago", 336)] [InlineData("23 days ago", 552)] [InlineData("5 mins ago", 5 / 60.0)] [InlineData("3 months ago", 2190)] [InlineData("Just now", 0)] [InlineData("", double.NaN)] [InlineData("once", double.NaN)]
    public void An_age_in_hours(string s, double hours) => Assert.Equal(hours, ContinueFacts.Hours(s), 6);

    [Fact]
    public void FMs_top_story_gives_way_once_it_is_old_and_something_newer_is_there()
    {
        static CompStory S(string t, string age) => new() { Title = t, Age = age };
        static string First(params CompStory[] l) => string.Join(",", ContinueFacts.Fresh(l).Select(s => s.Title));
        Assert.Equal("top,new,own", First(S("top", "1d ago"), S("new", "2h ago"), S("own", "3h ago")));       // a day like any other: as FM has it
        Assert.Equal("new,own,top", First(S("top", "9d ago"), S("", "1h ago"), S("new", "2h ago"), S("own", "3d ago"), S("new", "2h ago")));
        Assert.Equal("top,old", First(S("top", "9d ago"), S("old", "2w ago")));
        Assert.Equal("a,b", First(S("a", ""), S("b", "")));
    }

    [Fact]
    public void The_newest_messages_show_whichever_end_of_FMs_list_they_stand_at()
    {
        static ContinueNote N(string t, string age) => new() { Title = t, Age = age };
        static string Two(params ContinueNote[] l) => string.Join(",", ContinueFacts.Newest(l).Select(n => n.Title));
        Assert.Equal("d,c", Two(N("a", "2w ago"), N("b", "9d ago"), N("c", "1d ago"), N("d", "2h ago")));
        Assert.Equal("a,b", Two(N("a", "2h ago"), N("b", "1d ago"), N("c", "9d ago"), N("d", "2w ago")));
        Assert.Equal("a,b", Two(N("a", "2h ago"), N("", ""), N("b", "2h ago")));
        Assert.Equal("a", Two(N("a", ""))); Assert.Equal("", Two());
    }

    // The owner on 0.55, a holiday: "News doesn't update on the continue pop up", "continue pop up message count is wrong" (12 beside 93 in the list)
    [Fact]
    public void While_FMs_news_stands_still_your_own_results_are_the_news()
    {
        static CompStory S(string t, string age) => new() { Title = t, Age = age };
        var f = new ContinueFacts { Today = (2033, 10, 9), Of = (2033, 10, 9) }; var us = new Named("Roda JC Kerkrade"); var psv = new Named("PSV Eindhoven");
        string Said() { f.Tell(); return string.Join(",", f.News.Select(s => s.Title + " " + s.Age)); }
        f.Fm.Add(S("old", "3d ago")); f.Fm.Add(S("new", "5h ago"));
        f.Past.Add(((2033, 10, 8), ContinueFacts.Report(us, psv, false, 2, 1)));
        Assert.Equal("new 5h ago,old 3d ago", Said());                                                        // FM has news: as it was
        f.Today = (2033, 10, 12); Assert.Equal("new 5h ago,Roda JC Kerkrade beat PSV Eindhoven 2 - 1 4d ago,old 3d ago", Said());
        f.Past.Insert(0, ((2033, 10, 12), ContinueFacts.Report(us, psv, true, 0, 3))); f.Past.Add(((2033, 10, 14), ContinueFacts.Report(us, psv, true, 1, 1)));
        Assert.StartsWith("PSV Eindhoven beat Roda JC Kerkrade 3 - 0 Today,", Said()); Assert.DoesNotContain("draw", Said());      // (not one still to come)
        Assert.Same(psv, f.Past[1].Story.One); Assert.Same(us, f.Past[0].Story.One);                                  // the home side's badge first
        Assert.Equal("Yesterday", ContinueFacts.Ago(1)); Assert.Equal("2w ago", ContinueFacts.Ago(15));
    }

    [Fact]
    public void The_messages_are_counted_as_in_the_page_list_and_the_newest_is_on_top()
    {
        var f = new ContinueFacts { NotesN = 12 }; Assert.Equal("12 new messages", f.Mail);
        f.Unread = 93; Assert.Equal("93 unread messages", f.Mail); f.Unread = 1; Assert.Equal("1 unread message", f.Mail); f.Unread = 0; Assert.Equal("No unread messages", f.Mail);
        static ContinueNote N(string t, string at) => new() { Title = t, Time = at };
        Assert.True(f.Arrived(N("a", "9:00"))); Assert.False(f.Arrived(N("a", "9:00"))); Assert.False(f.Arrived(N("", "")));
        Assert.True(f.Arrived(N("b", "10:00"))); Assert.True(f.Arrived(N("b", "11:00"))); Assert.Equal("11:00,10:00", string.Join(",", f.Notes.Select(n => n.Time)));
        f = Continues.Day(); f.Unread = 93;
        foreach (int look in new[] { Look_.Full, Look_.Strip, Look_.Bar })
        {
            var said = All(ContinuePlan.Build(f, look, 1967, look == Look_.Full ? 752 : 334)).Where(k => k.B.Text != null).Select(k => k.B.Text).ToList();
            Assert.Contains("93 unread messages", said); Assert.DoesNotContain("12 new messages", said);
        }
    }

    // The owner on 0.55: "Competition colours are a little unclear."
    [Theory, InlineData(0x1E1450u), InlineData(0x0A0A0Au), InlineData(0xF36C21u), InlineData(0xFFFFFFu), InlineData(0x00308Fu)]
    public void A_match_stands_out_in_its_competitions_colour(uint colour)
    {
        Assert.Equal(0xF36C21u, ClubInk.Seen(0x1E1450, 0xF36C21)); Assert.Equal(0xF36C21u, ClubInk.Seen(0xF36C21, 0x1E1450)); Assert.Equal(0x1E1450u, ClubInk.Seen(0xFFFFFF, 0x1E1450)); Assert.Null(ClubInk.Seen(null, null));
        foreach (bool today in new[] { true, false })
        {
            var f = Continues.Day(); f.Days.Clear(); var d = new ContinueDay { Date = today ? f.Today : (2033, 10, 7) }; f.Days.Add(d);
            d.Games.Add(new ContinueGame { Opp = new Named("Ajax"), Comp = new Named("KNVB Beker"), Colour = colour, At = "H", Time = "20:00" });
            var card = All(ContinuePlan.Build(f, Look_.Full, 1967, 752)).Select(k => k.B).First(k => k.Kids?.Any(x => x.Text == "KNVB Beker") == true && k.Fill != null);
            var edge = card.Kids[0]; var name = card.Kids.First(x => x.Text == "KNVB Beker");
            Assert.True(ClubInk.Contrast(edge.Fill.Value, card.Fill.Value) >= 2, $"edge {ClubInk.Contrast(edge.Fill.Value, card.Fill.Value):0.0}");
            Assert.True(ClubInk.Contrast(name.Ink, card.Fill.Value) >= 4.5, $"name {ClubInk.Contrast(name.Ink, card.Fill.Value):0.0}");
        }
    }

    // The owner on 0.58.1, FM's large card in front: "I have low strip selected?" Nothing had been read since the load
    [Fact]
    public void Before_anything_is_read_the_pop_up_shows_what_Home_knows_and_says_nothing_is_missing()
    {
        string[] gone = { "No match in the days ahead", "Nothing yet", "No table yet", "No news yet", "No other match in the days ahead", "No other events today" };
        var h = Homes.Days();
        foreach (var bare in new[] { ContinueFacts.FromHome(null), ContinueFacts.FromHome(h) })
            for (int look = 0; look < Look_.Count; look++) foreach (var (_, w, high) in Continues.Screens)
            {
                var p = ContinuePlan.Place(look, w, high); var said = All(ContinuePlan.Build(bare, look, p.W, p.H)).Select(k => k.B.Text).Where(t => t != null).ToList();
                Assert.DoesNotContain(said, t => gone.Contains(t));
            }
        var f = ContinueFacts.FromHome(h); Assert.Equal(h.Us.Team.Name, f.Club.Name); Assert.Equal(h.Table.Count, f.Table.Count); Assert.Equal(h.Next.Opp.Name, f.Next.Opp.Name); Assert.Equal(h.Us.Form.Count, f.OurForm.Length);
        var strip = ContinuePlan.Place(Look_.Strip, 2258, 945); Assert.Contains(h.Next.Opp.Name, All(ContinuePlan.Build(f, Look_.Strip, strip.W, strip.H)).Select(k => k.B.Text));

        // then the reading comes: all of it is there, and what was heard meanwhile stays
        var r = Continues.Day(); f = ContinueFacts.FromHome(null); f.Today = (2033, 10, 7); f.Minutes = 600; f.Unread = 9; f.Fill(r);
        Assert.False(f.Filling); Assert.Equal((2033, 10, 7), f.Today); Assert.Equal(600, f.Minutes); Assert.Equal(9, f.Unread);
        Assert.Equal(r.Club.Name, f.Club.Name); Assert.Equal(r.Table.Count, f.Table.Count); Assert.Equal(r.Days.Count, f.Days.Count); Assert.Equal("No news yet", f.None("No news yet"));
        f = ContinueFacts.FromHome(null); f.Fill(r); Assert.Equal(r.Today, f.Today); Assert.Equal(r.Minutes, f.Minutes);
    }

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
