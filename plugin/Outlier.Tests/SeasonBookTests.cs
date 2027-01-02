using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Outlier.Tests;

public class SeasonBookTests
{
    private readonly ITestOutputHelper _o; public SeasonBookTests(ITestOutputHelper o) => _o = o;
    private static int D(int y, int m, int d) => BookRule.Day(new DateTime(y, m, d));
    private static BookMatch M(int day, string opp, int f = 1, int a = 0, bool home = true, params string[] men) =>
        new() { Day = day, Team = "Palace", Opp = opp, Home = home, For = f, Against = a, Us = new[] { f * 1.25 }, Them = new[] { a * 0.5 }, Men = men.Select(n => new BookMan { Name = n, V = new[] { 1.0 } }).ToList() };
    private static Book B(params BookMatch[] m) { var b = new Book { Career = "c1", File = "a", TeamKeys = { "xG" }, ManKeys = { "G" } }; foreach (var x in m) b.Put(x); return b; }
    private static List<BookSeen> Fm(params BookMatch[] m) => m.Select(x => x.Seen).ToList();
    private static BookLeague L(Book b, int day, double mins, int ends = 0, string comp = "PL") => new() { Day = day, Ends = ends, Comp = comp, Men = { new BookPlayer { Name = "x", V = Book.Row(b.LeagueKeys, new[] { "min" }, new[] { mins }) } } };

    [Fact] public void A_whole_season_comes_back_as_it_was_and_is_small()
    {
        var b = Season(55, 1); var at = Stopwatch.StartNew(); var file = BookFile.Write(b); double wrote = at.Elapsed.TotalMilliseconds; at.Restart(); var c = BookFile.Read(file); double read = at.Elapsed.TotalMilliseconds;
        _o.WriteLine($"{file.Length / 1024.0:0.0} KB, written in {wrote:0.0} ms, read in {read:0.0} ms"); Assert.True(file.Length < 130_000, $"{file.Length}");
        Assert.Equal(b.Matches.Count, c.Matches.Count); Assert.Equal(b.LeagueKeys, c.LeagueKeys);
        for (int i = 0; i < b.Matches.Count; i++)
        {
            var (m, n) = (b.Matches[i], c.Matches[i]); Assert.Equal(m.Seen, n.Seen); Assert.Equal((m.Shape, m.Tactic, m.Place, m.Comp), (n.Shape, n.Tactic, n.Place, n.Comp)); Like(m.Us, n.Us); Like(m.Them, n.Them); Like(m.Set, n.Set); Assert.Equal(m.Men.Count, n.Men.Count);
            for (int j = 0; j < m.Men.Count; j++) { Assert.Equal((m.Men[j].Rec, m.Men[j].Name, m.Men[j].Pos, m.Men[j].Role, m.Men[j].Began, m.Men[j].Mins), (n.Men[j].Rec, n.Men[j].Name, n.Men[j].Pos, n.Men[j].Role, n.Men[j].Began, n.Men[j].Mins)); Like(m.Men[j].V, n.Men[j].V); }
        }
        for (int i = 0; i < b.Leagues[0].Men.Count; i++) Like(b.Leagues[0].Men[i].V, c.Leagues[0].Men[i].V); Assert.Equal(b.Leagues[0].Clubs[3].V["xg"], c.Leagues[0].Clubs[3].V["xg"], 3);
    }
    private static void Like(double[] a, double[] b) { for (int i = 0; i < a.Length; i++) if (double.IsNaN(a[i])) Assert.True(double.IsNaN(b[i])); else Assert.Equal(a[i], b[i], 0.00051); }

    private static Book Season(int matches, int seed)
    {
        var r = new Random(seed); var b = new Book { Career = "c", File = "f" }; var team = Enumerable.Range(0, 25).Select(i => "team" + i).ToList(); var man = Enumerable.Range(0, 40).Select(i => "man" + i).ToList(); var set = Enumerable.Range(0, 20).Select(i => "set" + i).ToList(); var lg = Enumerable.Range(0, 48).Select(i => "l" + i).ToList();
        double Fig(int i) => i % 9 == 8 ? double.NaN : i % 4 == 0 ? Math.Round(r.NextDouble() * 3, 3) : r.Next(0, 12);
        for (int k = 0; k < matches; k++) b.Put(new BookMatch { Day = D(2026, 8, 15) + k * 5, Team = "Palace", Opp = "Club " + k % 20, Comp = "Premier League", Shape = "3-4-2-1", Tactic = "Mine", Home = k % 2 == 0, For = r.Next(4), Against = r.Next(4), Place = 1 + k % 20, Set = Book.Row(b.SetKeys, set, set.Select(_ => (double)r.Next(5)).ToList()),
            Us = Book.Row(b.TeamKeys, team, team.Select((_, i) => Fig(i)).ToList()), Them = Book.Row(b.TeamKeys, team, team.Select((_, i) => Fig(i)).ToList()), Men = Enumerable.Range(0, 16).Select(i => new BookMan { Rec = 70000 + i * 31, Name = "Player Number " + i, Pos = 1 << i % 14, Role = 1L << i * 3, Began = i < 11, Mins = i == 15 ? double.NaN : i < 11 ? 90 : 25, V = Book.Row(b.ManKeys, man, man.Select((_, j) => Fig(j)).ToList()) }).ToList() });
        var l = new BookLeague { Day = D(2027, 5, 30), Comp = "Premier League", Clubs = Enumerable.Range(0, 20).Select(i => new BookClub { Name = "Club " + i, V = { ["xg"] = 1 + i * 0.037, ["pass"] = 80 + i } }).ToList() };
        for (int i = 0; i < 640; i++) l.Men.Add(new BookPlayer { Rec = 1000 + i * 17, Club = i / 32, Name = $"First{i * 7} Last{i * 13}", V = Book.Row(b.LeagueKeys, lg, lg.Select((_, j) => i % 3 == 0 && j > 2 ? double.NaN : Math.Round(r.NextDouble() * 5, 3)).ToList()) }); b.Leagues.Add(l); return b;
    }

    [Fact] public void A_damaged_or_later_file_is_refused()
    {
        var f = BookFile.Write(B(M(10, "A"))); foreach (int at in new[] { 0, 6, f.Length - 2 }) { var g = (byte[])f.Clone(); g[at] ^= 0x55; Assert.ThrowsAny<Exception>(() => BookFile.Read(g)); }
        Assert.ThrowsAny<Exception>(() => BookFile.Read(f[..^3])); var later = (byte[])f.Clone(); later[4] = BookFile.Version + 1; Assert.Contains("later", Assert.ThrowsAny<Exception>(() => BookFile.Read(later)).Message);
    }

    [Fact] public void Figures_keep_their_names_as_more_of_them_are_kept()
    {
        var b = B(M(10, "A", 2)); b.Put(new BookMatch { Day = 20, Team = "Palace", Opp = "B", Home = true, Us = Book.Row(b.TeamKeys, new[] { "new", "xG" }, new[] { 7.0, double.NegativeInfinity }) }); b = BookFile.Read(BookFile.Write(b));
        Assert.Equal(2.5, Book.Of(b.Matches[0].Us, b.TeamKeys, "xG")); Assert.True(double.IsNaN(Book.Of(b.Matches[0].Us, b.TeamKeys, "new"))); Assert.Equal(7, Book.Of(b.Matches[1].Us, b.TeamKeys, "new")); Assert.True(double.IsNaN(Book.Of(b.Matches[1].Us, b.TeamKeys, "xG")));
        Assert.True(double.IsNaN(Book.Of(b.Matches[1].Us, b.TeamKeys, "never")));
    }

    [Fact] public void The_same_save_and_one_played_further_agree_with_the_book()
    {
        var b = B(M(10, "A"), M(20, "B"), M(30, "C")); Assert.Equal(0, BookRule.Parts(b, "Palace", Fm(M(10, "A"), M(20, "B"), M(30, "C")), 30)); Assert.Equal(0, BookRule.Parts(b, "Palace", Fm(M(20, "B"), M(30, "C"), M(40, "D")), 41));
        Assert.Equal(new[] { 40 }, BookRule.Missing(b, "Palace", Fm(M(20, "B"), M(30, "C"), M(40, "D"))).Select(f => f.Day));
    }

    [Fact] public void An_older_save_leaves_the_book_alone_until_it_is_played_another_way()
    {
        var b = B(M(10, "A"), M(20, "B"), M(30, "C", 2, 1)); Assert.Equal(0, BookRule.Parts(b, "Palace", Fm(M(10, "A"), M(20, "B")), 25));
        Assert.Equal(30, BookRule.Parts(b, "Palace", Fm(M(10, "A"), M(20, "B"), M(30, "C", 0, 0)), 31)); Assert.Equal(25, BookRule.Parts(b, "Palace", Fm(M(10, "A"), M(20, "B"), M(25, "Cup")), 26)); Assert.Equal(30, BookRule.Parts(b, "Palace", Fm(M(10, "A"), M(20, "B"), M(40, "D")), 41));
        var own = BookRule.Part(b, 30); Assert.Equal(2, own.Matches.Count); Assert.Equal(3, b.Matches.Count); Assert.Equal(30, own.Fork); Assert.Equal("", own.File);
    }

    [Fact] public void Another_club_s_matches_are_not_missed_after_a_new_job()
    {
        var b = B(M(10, "A"), M(20, "B")); Assert.Equal(0, BookRule.Parts(b, "Forest", Fm(M(5, "X"), M(15, "Z"), M(40, "Y")), 41));
    }

    [Fact] public void Reading_broken_off_leaves_no_hole()
    {
        var all = Fm(M(5, "X"), M(10, "A"), M(20, "B"), M(30, "C"), M(40, "D")); var b = B(M(20, "B")); var l = BookRule.Missing(b, "Palace", all); Assert.Equal(new[] { 30, 40, 10, 5 }, l.Select(f => f.Day)); Assert.Equal(40, BookRule.Missing(B(), "Palace", all)[0].Day);
        foreach (var f in l) { b.Put(M(f.Day, f.Opp)); Assert.Equal(0, BookRule.Parts(b, "Palace", all, 41)); }
    }

    [Fact] public void Minutes_from_the_changes()
    {
        Assert.Equal(90, BookRule.Mins(true, false, double.NaN, double.NaN, 90)); Assert.Equal(63, BookRule.Mins(true, false, double.NaN, 63, 90)); Assert.Equal(27, BookRule.Mins(false, false, 63, double.NaN, 90)); Assert.Equal(10, BookRule.Mins(false, false, 60, 70, 90));
        Assert.True(double.IsNaN(BookRule.Mins(false, true, double.NaN, double.NaN, 90))); Assert.Equal(0, BookRule.Mins(false, false, double.NaN, double.NaN, 90)); Assert.Equal(1, BookRule.Mins(false, false, 92, double.NaN, 90));
        Assert.Equal(120, BookRule.Whole(new[] { 60, double.NaN, 105 })); Assert.Equal(90, BookRule.Whole(new[] { 92.0 }));
    }

    [Fact] public void The_season_s_end_and_how_far_back_to_ask()
    {
        Assert.Equal(D(2027, 6, 20), BookRule.Ends(D(2027, 6, 20), D(2027, 1, 1))); Assert.Equal(D(2028, 6, 20), BookRule.Ends(D(2027, 6, 20), D(2027, 8, 1))); Assert.Equal(0, BookRule.Ends(0, 100)); Assert.Equal(0, BookRule.Ends(5, D(2027, 1, 1)));
        Assert.Equal(70, BookRule.Back(0, 900)); Assert.Equal(6, BookRule.Back(900, 901)); Assert.Equal(19, BookRule.Back(900, 930)); Assert.Equal(70, BookRule.Back(900, 800));
    }

    [Fact] public void Each_save_gets_its_own_book()
    {
        var one = B(M(10, "A"), M(20, "B", 2, 1, true, "Eze", "Sarr")); one.File = "one"; one.Written = 5; var two = BookRule.Part(one, 20); two.File = "two"; two.Written = 9; two.Put(M(20, "B", 0, 0, true, "Pino", "Kamada")); var all = new[] { one, two }; var none = Array.Empty<string>();
        Assert.Equal(("one", 0), (BookRule.Pick(all, "c1", "Palace", Fm(M(10, "A"), M(20, "B", 2, 1)), 21, none) is var (x, p) ? (x.File, p) : default)); Assert.Equal("two", BookRule.Pick(all, "c1", "Palace", Fm(M(10, "A"), M(20, "B", 0, 0)), 21, none).Book.File);
        // a third way: what it shares with the longest of them
        var third = BookRule.Pick(all, "c1", "Palace", Fm(M(10, "A"), M(20, "B", 5, 0)), 21, none); Assert.Equal(20, third.Parts);
        // a new season without a match in it: the squad tells; and nothing of another career's
        Assert.Equal("one", BookRule.Pick(all, "c1", "Palace", Fm(), 200, new[] { "Eze", "Sarr" }).Book.File); Assert.Null(BookRule.Pick(all, "c2", "Palace", Fm(), 200, none).Book); Assert.Null(BookRule.Pick(new[] { new Book() }, "", "Palace", Fm(), 200, none).Book);
    }

    [Fact] public void A_match_played_again_with_the_same_score_is_known_by_its_figures()
    {
        var m = M(10, "A", 1, 1); Assert.False(BookRule.Replayed(m, new[] { 1.25 }, new[] { double.NaN })); Assert.True(BookRule.Replayed(m, new[] { 1.31 }, new[] { 0.5 }));
    }

    [Fact] public void Of_too_many_ways_the_shortest_goes_and_never_the_one_in_use()
    {
        var mine = B(M(10, "A")); mine.File = "mine"; var old = B(M(10, "A"), M(20, "B"), M(30, "C")); old.File = "long"; var shorty = BookRule.Part(old, 30); shorty.File = "short"; var other = B(); other.File = "other"; other.Career = "c2";
        Assert.Empty(BookRule.Spare(new[] { mine, old, shorty, other }, mine, 3)); Assert.Equal(new[] { "short" }, BookRule.Spare(new[] { mine, old, shorty, other }, mine, 2).Select(b => b.File));
    }

    [Fact] public void One_reading_of_the_league_a_season()
    {
        var b = B(); Assert.True(BookRule.Take(b, L(b, 100, 900, 300))); Assert.True(BookRule.Take(b, L(b, 290, 2000, 300))); Assert.Single(b.Leagues); Assert.Equal(290, b.Leagues[0].Day);
        Assert.False(BookRule.Take(b, L(b, 200, 1500, 300))); Assert.True(BookRule.Take(b, L(b, 310, 0, 665))); Assert.Equal(2, b.Leagues.Count); Assert.False(BookRule.Take(b, new BookLeague { Day = 400 }));
        // where FM doesn't say when the season turns, the minutes that begin again do
        b = B(); BookRule.Take(b, L(b, 290, 2000)); BookRule.Take(b, L(b, 330, 60)); Assert.Equal(2, b.Leagues.Count); BookRule.Take(b, L(b, 340, 120)); Assert.Equal(2, b.Leagues.Count);
        // a new job in another league: both stay, of one season
        BookRule.Take(b, L(b, 350, 150, 0, "Serie A")); Assert.Equal(3, b.Leagues.Count); Assert.True(b.Leagues[2].Same);
    }

    [Fact] public void The_league_is_read_more_often_as_the_season_ends()
    {
Assert.True(BookRule.Due(100, 0, -1)); Assert.False(BookRule.Due(100, 75, -1)); Assert.True(BookRule.Due(103, 75, -1)); Assert.False(BookRule.Due(110, 75, 200)); Assert.True(BookRule.Due(120, 75, 200)); Assert.False(BookRule.Due(104, 103, 5)); Assert.True(BookRule.Due(106, 103, 5)); Assert.False(BookRule.Due(90, 103, 5));
    }

    [Fact] public void Seasons_have_their_names_and_matches()
    {
        int end = D(2027, 6, 20); var b = B(M(D(2026, 2, 1), "Old"), M(D(2026, 8, 20), "A"), M(D(2027, 5, 20), "B")); BookRule.Take(b, L(b, D(2027, 6, 15), 2000, end)); b.Put(M(D(2027, 8, 14), "C")); BookRule.Take(b, L(b, D(2027, 8, 20), 50, end + 366));
        var s = BookRule.Seasons(b, D(2027, 9, 1)); Assert.Equal(new[] { "2025/26", "2026/27", "2027/28" }, s.Select(x => x.Name)); Assert.Equal(new[] { 1, 2, 1 }, s.Select(x => x.Matches.Count)); Assert.Null(s[0].League); Assert.Equal(D(2027, 6, 15), s[1].League.Day);
        Assert.Equal(new[] { "2025/26", "2026/27" }, BookRule.Seasons(b, D(2026, 12, 1)).Select(x => x.Name));      // an older save doesn't see what comes
        // without FM's day: the longest time without a match is the summer
        b = B(M(D(2027, 5, 1), "A"), M(D(2027, 5, 20), "B")); BookRule.Take(b, L(b, D(2027, 5, 21), 2000)); b.Put(M(D(2027, 7, 20), "C")); BookRule.Take(b, L(b, D(2027, 8, 1), 20)); s = BookRule.Seasons(b, D(2027, 9, 1)); Assert.Equal(new[] { 2, 1 }, s.Select(x => x.Matches.Count)); Assert.Equal("2026/27", s[0].Name);
        // a season within one year
        b = B(M(D(2026, 3, 20), "A"), M(D(2026, 11, 1), "B")); BookRule.Take(b, L(b, D(2026, 11, 20), 2000, D(2026, 12, 20))); Assert.Equal("2026", Assert.Single(BookRule.Seasons(b, D(2026, 12, 1))).Name);
    }

    private static BookMatch Of(string team, int day, string opp) { var m = M(day, opp); m.Team = team; return m; }
    private static Book Old(params BookMatch[] m) { var b = new Book { Career = "29/10|17/8", File = "x-1.olr", TeamKeys = { "xG" }, ManKeys = { "G" } }; foreach (var x in m) b.Put(x); return b; }

    [Fact] public void Two_careers_of_one_day_have_a_book_each()
    {
        var b = Old(Of("Arsenal", 10, "A"), Of("Liverpool", 10, "A"), Of("Arsenal", 20, "B"), Of("Liverpool", 30, "C")); Assert.Equal(4, b.Matches.Count); b.Leagues.Add(new() { Day = 31, Comp = "P" }); b.Leagues.Insert(0, new() { Day = 21, Comp = "P" });
        var (career, mine, rest) = BookRule.Whose(new[] { b }, "29/10|17/8", new[] { "Liverpool" }, true, "Liverpool"); Assert.Equal("29/10|17/8|Liverpool", career); var l = Assert.Single(mine); var (half, r) = Assert.Single(rest); Assert.Same(l, half);
        Assert.Equal(new[] { 10, 30 }, l.Matches.Select(m => m.Day)); Assert.All(l.Matches, m => Assert.Equal("Liverpool", m.Team)); Assert.Equal("", l.File); Assert.Equal(31, Assert.Single(l.Leagues).Day);
        Assert.Equal(new[] { 10, 20 }, r.Matches.Select(m => m.Day)); Assert.Equal("x-1.olr", r.File); Assert.Equal("29/10|17/8", r.Career); Assert.Equal(21, Assert.Single(r.Leagues).Day); Assert.Equal(4, b.Matches.Count);
        // then the other one is loaded: what is left is theirs, in the same file
        (career, mine, rest) = BookRule.Whose(new[] { l, r }, "29/10|17/8", new[] { "Arsenal" }, true, "Arsenal"); Assert.Same(r, Assert.Single(mine)); Assert.Empty(rest); Assert.Equal("29/10|17/8|Arsenal", r.Career);
        (career, mine, rest) = BookRule.Whose(new[] { l, r }, "29/10|17/8", new[] { "Liverpool" }, true, "Liverpool"); Assert.Same(l, Assert.Single(mine));
    }
    [Fact] public void A_new_job_is_the_same_career()
    {
        var b = Old(Of("Arsenal", 10, "A")); var (career, mine, rest) = BookRule.Whose(new[] { b }, "29/10|17/8", new[] { "Arsenal", "Leeds" }, true, "Leeds"); Assert.Same(b, Assert.Single(mine)); Assert.Empty(rest); Assert.Equal("29/10|17/8|Arsenal", career);
        Assert.Same(b, Assert.Single(BookRule.Whose(new[] { b }, "29/10|17/8", new[] { "Arsenal", "Leeds", "Ajax" }, true, "Ajax").Books)); Assert.Same(b, Assert.Single(BookRule.Whose(new[] { b }, "29/10|17/8", new[] { "Leeds", "Arsenal" }, false, "Leeds").Books));      // FM didn't say which came first
        Assert.Empty(BookRule.Whose(new[] { b }, "29/10|17/8", new[] { "Leeds", "Arsenal" }, true, "Arsenal").Books);      // somebody who began at Leeds and came to Arsenal later is another
        var none = BookRule.Whose(new Book[0], "29/10|17/8", new string[0], false, "Roda"); Assert.Equal("29/10|17/8|Roda", none.Career);
    }
}
