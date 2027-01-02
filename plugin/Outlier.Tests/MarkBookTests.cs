using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Outlier.Tests;

public class MarkBookTests
{
    private const string Portal = "2d1049f4571df444eb050b39a5b8aaec", Squad = "17dc969bb3a64ee478862f101adb1a48", Tactics = "a69d2d19d0ea8054b82d191ecfea01be", Recruitment = "fba8a55c175acc34d9b0eb9ea1eb6671", ClubTab = "92399575743a8cb4885207bb0c24e75e";
    private const uint Messages = 3199626752, First = 1381513472, Database = 3173313024, Activity = 1361953024, Competitions = 3574631936, Data = 2384599296, Fixtures = 837367296, Around = 3720559107, Shortlists = 811968000, Youth = 4045698048, Planner = 3689735168, Staff = 1204137728, Finances = 5585921;

    // The owner's own thirteen, as FM files them (0.11, 23 Dec 03:22): Competitions under Tactics, Data Hub under Portal
    private static readonly (uint, string)[] His =
    {
        (Fixtures, Portal), (Finances, ClubTab), (Messages, Portal), (First, Squad), (Planner, Recruitment), (Database, Recruitment), (Shortlists, Recruitment),
        (Youth, Squad), (Data, Portal), (Competitions, Tactics), (Staff, ClubTab), (Activity, Recruitment), (Around, Portal),
    };
    private static bool All(string _) => true;
    private static MarkBook Fresh() { var b = new MarkBook(); Assert.True(b.Sort(His)); return b; }
    private static string Names(MarkBook b) => string.Join(",", b.Groups.Select(g => g.Name));
    private static MarkBook.Page Ajax(string career = "A") { var p = new MarkBook.Page { Uid = 3146487296, Guid = "g", Title = "AFC Ajax: Overview", Career = career }; p.Args.Add(new("club", 'r', "3:648:1234")); return p; }

    [Fact]
    public void HisThirteenStartOutSortedByWhatTheyAreAbout()
    {
        var b = Fresh();
        Assert.Equal("Season,Team,Transfers,Club", Names(b));
        string In(int g) => string.Join(",", b.Groups[g].Marks);
        Assert.Equal($"{Fixtures},{Messages},{Competitions},{Around}", In(0));
        Assert.Equal($"{First},{Youth},{Data}", In(1));
        Assert.Equal($"{Planner},{Database},{Shortlists},{Activity}", In(2));
        Assert.Equal($"{Finances},{Staff}", In(3));
        Assert.False(b.Sort(His));
        Assert.Equal(4 + 13, b.Rows(All).Count);
    }

    // an update of FM may bring a bookmark that isn't known here: its main tab decides
    [Fact]
    public void ANewBookmarkGoesToItsPagesCategoryAlsoUnderAnotherName()
    {
        var b = Fresh();
        b.Rename(2, "Market");
        Assert.True(b.Sort(new (uint, string)[] { (3638344704, Recruitment), (99, Squad), (98, "unknown") }));
        Assert.Equal("3638344704", b.Groups[2].Marks[^1]);
        Assert.Equal("99", b.Groups[1].Marks[^1]);
        Assert.Equal("98", b.Groups[3].Marks[^1]);
    }

    [Fact]
    public void CategoriesAreMadeInTheirUsualOrderHoweverTheBookmarksCome()
    {
        var b = new MarkBook();
        b.Sort(new (uint, string)[] { (Finances, ClubTab), (Database, Recruitment) });
        Assert.Equal("Transfers,Club", Names(b));
        b.Sort(new (uint, string)[] { (First, Squad) });
        Assert.Equal("Team,Transfers,Club", Names(b));
        b.Keep(Ajax(), -1);
        b.Sort(new (uint, string)[] { (Messages, Portal) });
        Assert.Equal("Custom,Season,Team,Transfers,Club", Names(b));
    }

    [Fact]
    public void AShutCategoryShowsItsCountAndNoBookmarks()
    {
        var b = Fresh();
        Assert.True(b.Fold(1));
        var rows = b.Rows(All);
        Assert.Equal(4 + 10, rows.Count);
        Assert.Equal(new MarkBook.Row(1, null, 3), rows.Single(r => r.Group == 1));
        Assert.False(b.Fold(1));
    }

    [Fact]
    public void ABookmarkFmNoLongerShowsKeepsItsPlace()
    {
        var b = Fresh();
        bool Without(string m) => m != MarkBook.Of(Messages);
        Assert.Equal(3, b.Rows(Without)[0].Count);
        Assert.Equal(MarkBook.Of(Messages), b.Rows(All)[2].Mark);
    }

    // unemployed: none of the team's bookmarks are there. A category he emptied himself stays.
    [Fact]
    public void ACategoryWhoseBookmarksAreAllAwayIsLeftOutAnEmptyOneIsNot()
    {
        var b = Fresh();
        bool NoTeam(string m) => !b.Groups[1].Marks.Contains(m);
        Assert.DoesNotContain(b.Rows(NoTeam), r => r.Group == 1);
        foreach (var m in b.Groups[1].Marks.ToList()) b.Put(m, 0);
        Assert.Contains(b.Rows(All), r => r.Group == 1 && r.Mark == null && r.Count == 0);
    }

    [Fact]
    public void ABookmarkIsPutBeforeAnotherOrLast()
    {
        var b = Fresh();
        string f = MarkBook.Of(Finances), y = MarkBook.Of(Youth), first = MarkBook.Of(First), data = MarkBook.Of(Data);
        Assert.True(b.Put(f, 1, y));
        Assert.Equal(new[] { first, f, y, data }, b.Groups[1].Marks);
        Assert.DoesNotContain(f, b.Groups[3].Marks);
        Assert.True(b.Put(first, 1));
        Assert.Equal(new[] { f, y, data, first }, b.Groups[1].Marks);
        Assert.False(b.Put(first, 1));            // where it is
        Assert.False(b.Put(f, 1, y));
        Assert.False(b.Put(f, 1, f));
        Assert.False(b.Put("nothing", 1));
        Assert.True(b.Put(data, 1, f));
        Assert.Equal(new[] { data, f, y, first }, b.Groups[1].Marks);
    }

    [Fact]
    public void ADeletedCategoryLeavesItsBookmarksAndWhatGoesInItToItsNeighbour()
    {
        var b = Fresh();
        int all = b.Groups.Sum(g => g.Marks.Count);
        Assert.True(b.Delete(1));
        Assert.Equal("Season,Transfers,Club", Names(b));
        Assert.Equal(all, b.Groups.Sum(g => g.Marks.Count));
        b.Sort(new (uint, string)[] { (305880064, Squad) });
        Assert.Equal("305880064", b.Groups[0].Marks[^1]);
        Assert.True(b.Delete(0));
        Assert.Equal(MarkBook.Of(Fixtures), b.Groups[0].Marks[0]);
        Assert.True(b.Delete(0));
        Assert.False(b.Delete(0));
        Assert.Equal(all + 1, b.Groups[0].Marks.Count);
    }

    [Fact]
    public void ACategoryMovesPastTheNextOneThatShows()
    {
        var b = Fresh();
        bool NoTeam(string m) => !b.Groups.Single(g => g.Name == "Team").Marks.Contains(m);
        Assert.Equal(2, b.Move(0, 1, NoTeam));
        Assert.Equal("Team,Transfers,Season,Club", Names(b));
        Assert.Equal(-1, b.Move(3, 1, NoTeam));
        Assert.Equal(-1, b.Move(1, -1, NoTeam));
        Assert.Equal(2, b.Move(3, -1, All));
        Assert.Equal("Team,Transfers,Club,Season", Names(b));
    }

    [Theory]
    [InlineData("  Cup run \t\n", "Cup run")]
    [InlineData("0123456789012345678901234567890123456789 and more", "0123456789012345678901234567890123456789")]
    public void ANameIsCleaned(string typed, string name) { var b = Fresh(); Assert.True(b.Rename(0, typed)); Assert.Equal(name, b.Groups[0].Name); }

    [Fact]
    public void NoNameKeepsTheOldOneAndANewCategoryNeverTakesAnothers()
    {
        var b = Fresh();
        Assert.False(b.Rename(0, "   "));
        Assert.Equal(0, b.Add("New category"));
        Assert.Equal(1, b.Add("new category", 0));
        Assert.Equal("New category,new category 2,Season,Team,Transfers,Club", Names(b));
    }

    // ---- his own pages

    [Fact]
    public void APageOfHisOwnGoesWhereHeAskedOrToCustom()
    {
        var b = Fresh();
        Assert.Equal("p1", b.Keep(Ajax(), 2));
        Assert.Equal("p1", b.Groups[2].Marks[^1]);
        var data = new MarkBook.Page { Uid = 7, Title = "Team Analytics" };
        Assert.Equal("p2", b.Keep(data, -1));
        Assert.Equal("Custom,Season,Team,Transfers,Club", Names(b));
        Assert.True(b.Remove("p1"));
        Assert.False(b.Remove("p1"));
        Assert.False(b.Remove(MarkBook.Of(First)));
        Assert.DoesNotContain(b.Groups, g => g.Marks.Contains("p1"));
        Assert.Equal("p1", b.Keep(Ajax(), -1));
        b.Remove("p1"); b.Remove("p2");
        Assert.Equal("Season,Team,Transfers,Club", Names(b));            // the category made for them goes with the last
        b.Keep(Ajax(), -1); b.Rename(0, "Rivals"); b.Remove("p1");
        Assert.Equal("Rivals,Season,Team,Transfers,Club", Names(b));     // not when it has a name of his
    }

    [Fact]
    public void ThePageHeIsOnIsKnownWhenItIsBookmarkedAlready()
    {
        var b = Fresh();
        b.Keep(Ajax(), -1);
        var again = Ajax(); again.Args[0] = new("Club", 'r', "3:648:"); again.Title = "other";
        Assert.NotNull(b.Find(again));
        Assert.Null(b.Find(Ajax("B")));                                 // the same number in another career is another club
        var roda = Ajax(); roda.Args[0] = new("club", 'r', "3:700:1"); Assert.Null(b.Find(roda));
        var tab = Ajax(); tab.Uid = 1; Assert.Null(b.Find(tab));
        var more = Ajax(); more.Args.Add(new("tab", 'i', "2")); Assert.Null(b.Find(more));
        Assert.True(Ajax().OfOne);
        var ours = new MarkBook.Page(); ours.Args.Add(new("team", 'm', "team")); Assert.False(ours.OfOne);
    }

    [Theory]
    [InlineData("3:648:1234", 3, 648, "1234")]
    [InlineData("24:831:", 24, 831, "")]
    [InlineData("24:831", -1, -1, "")]
    [InlineData("x:1:2", -1, -1, "")]
    public void ARecordIsReadWholeOrNotAtAll(string v, int kind, int index, string unique) => Assert.Equal((kind, index, unique), new MarkBook.Arg("a", 'r', v).Record);

    [Theory]
    [InlineData("AFC Ajax: Overview", false, "Portal", "AFC Ajax: Overview")]
    [InlineData("Roda JC Kerkrade: Overview", true, "Club", "Club: Overview")]
    [InlineData("Roda JC Kerkrade: Medical Centre", true, "Squad", "Medical Centre")]
    [InlineData("Training", true, "Training", "Training")]
    [InlineData("Wages", true, "", "Wages")]
    [InlineData("Shortlists", true, "Recruitment", "Recruitment: Shortlists")]
    [InlineData("", true, "Squad", "Squad")]
    [InlineData("Wolverhampton Wanderers Football Club Under 21s: Overview", false, "", "Wolverhampton Wanderers Footb\u2026: Overview")]
    public void ABookmarkIsCalledWhatThePageIs(string words, bool ours, string main, string title) { Assert.Equal(title, MarkBook.Title(words, ours, main)); Assert.True(title.Length <= MarkBook.LongestName); }

    [Theory]
    [InlineData("Champions League: Player Stats", 28, "Champions Lea\u2026: Player Stats")]
    [InlineData("AFC Ajax: Overview", 28, "AFC Ajax: Overview")]
    [InlineData("Injuries and everyone out until spring", 28, "Injuries and everyone out until spring")]
    [InlineData("Ajax: A page with a very long name of its own", 28, "Ajax: A page with a very long name of its own")]
    public void ALongNameLosesWhoItIsAboutNotWhichPageItIs(string words, int room, string shown) => Assert.Equal(shown, MarkBook.Fit(words, s => s.Length <= room));

    // ---- what a page needs (0.13)

    private const uint ClubSite = 3146487296;
    private static readonly Dictionary<uint, PageTable.Row> Table = Load();
    private static Dictionary<uint, PageTable.Row> Load()
    {
        var d = new System.IO.DirectoryInfo(System.AppContext.BaseDirectory);
        while (d != null && !System.IO.File.Exists(System.IO.Path.Combine(d.FullName, "Outlier", "data", "pages.txt"))) d = d.Parent;
        using var r = new System.IO.StreamReader(System.IO.Path.Combine(d.FullName, "Outlier", "data", "pages.txt"));
        return PageTable.Read(r);
    }
    private static PageTable.Need[] Needs(string words) => PageTable.Read(new System.IO.StringReader("1 g " + words))[1].Needs;
    private static MarkBook.Taken Take(string needs, params (string Name, MarkBook.Got Got)[] page)
        => MarkBook.Take(Needs(needs), n => page.FirstOrDefault(p => p.Name.Equals(n, System.StringComparison.OrdinalIgnoreCase)).Got);
    private static MarkBook.Got Is(char kind, string v) => new(MarkBook.State.Kept, kind, v);
    private static readonly MarkBook.Got Nothing = new(MarkBook.State.Nothing), Live = new(MarkBook.State.Live);

    // The owner's "Club Site" of 0.12 (23 Dec 04:45): kept without its club, so FM opened the page of no club at all
    [Fact]
    public void AClubsPageIsNeverKeptWithoutItsClub()
    {
        Assert.Equal(new[] { new PageTable.Need("club", true) }, Table[ClubSite].Needs);
        var none = MarkBook.Take(Table[ClubSite].Needs, _ => default);
        Assert.Equal("Couldn't read which club", none.Why);
        Assert.Equal("Couldn't read which club", MarkBook.Take(Table[ClubSite].Needs, _ => Nothing).Why);
        var whole = MarkBook.Take(Table[ClubSite].Needs, _ => Is('r', "3:407:"));
        Assert.Equal("", whole.Why);
        Assert.Equal(new[] { new MarkBook.Arg("club", 'r', "3:407:") }, whole.Args);
    }

    [Fact]
    public void WhatFmCanDoWithoutIsLeftOutWhenItIsntThere()
    {
        var free = Take("player,team?,comp?", ("player", Is('r', "1:9:")), ("team", Nothing));       // a player without a club
        Assert.Equal("", free.Why); Assert.Equal("player", Assert.Single(free.Args).Name);
        Assert.Equal("player=r1:9: team=nothing comp=not there", free.Said);
        var day = Take("calendartab?,team?,highlightedday?", ("calendartab", Is('i', "1")), ("team", Is('m', "team")), ("highlightedday", Live));
        Assert.Equal("", day.Why); Assert.Equal(2, day.Args.Count); Assert.EndsWith("highlightedday=can't be kept", day.Said);
        Assert.Equal("", Take("", ("club", Nothing)).Why);
    }

    [Theory]
    [InlineData("team,tactic", "tactic", "FM can't open this from a bookmark")]          // only there while the game runs
    [InlineData("team,tactic", "team", "Couldn't read which team")]
    [InlineData("comp,award", "award", "Couldn't read all of this page")]
    [InlineData("nation", "nation", "Couldn't read which nation")]
    public void APageThatCantBeReadWholeSaysSo(string needs, string lacks, string why)
        => Assert.Equal(why, MarkBook.Take(Needs(needs), n => n != lacks ? Is('r', "3:1:") : n == "tactic" ? Live : default).Why);

    [Fact]
    public void EveryPageOpensWithAllItNeedsOrNotAtAll()
    {
        Assert.Equal(221, Table.Count);
        foreach (var (uid, row) in Table)
        {
            Assert.Equal(32, row.Guid.Length);
            var whole = new MarkBook.Page { Uid = uid };
            whole.Args.AddRange(MarkBook.Take(row.Needs, _ => Is('i', "1")).Args);
            Assert.Null(MarkBook.Lacks(whole, row.Needs));
            foreach (var n in row.Needs)
            {
                var t = MarkBook.Take(row.Needs, x => x == n.Name ? default : Is('i', "1"));
                Assert.Equal(n.Must, t.Why != ""); Assert.True(t.Why.Length <= 34, t.Why);
                var p = new MarkBook.Page { Uid = uid }; p.Args.AddRange(t.Args);
                Assert.Equal(n.Must ? n.Name : null, MarkBook.Lacks(p, row.Needs));
                Assert.True(MarkBook.Without(n.Name).Length <= 30, MarkBook.Without(n.Name));
            }
        }
        // the ones that are about somebody need them
        foreach (var (uid, name) in new[] { (ClubSite, "club"), (356773888u, "teamcontainer"), (242408448u, "team"), (420575744u, "comp"), (2208093440u, "player"), (3302208512u, "person"), (1504632576u, "nation"), (3238225408u, "NTContainer"), (3576095232u, "continent") }) Assert.Contains(new PageTable.Need(name, true), Table[uid].Needs);
    }

    // a file of 0.12 with such a page
    private const string Old = "outlier bookmarks 1\ncategory\tCustom\topen\t4\tp1\ncategory\tSeason\topen\t0\t837367296\npage\tp1\t3146487296\t0138dc731d8bd504d972f7a3168ce643\tClub Site\t01/07/2026\t\n";

    [Fact]
    public void ABookmarkKeptWithoutItsClubIsKnownAndMendedWhereItStands()
    {
        var b = MarkBook.Read(Old, out int bad); Assert.Equal(0, bad);
        b.Check(u => Table.TryGetValue(u, out var r) ? r.Needs : null);
        Assert.Equal("club", b.Pages["p1"].Lacks);
        Assert.Equal("Saved without its club", MarkBook.Without("club"));
        Assert.Equal(Old, b.Write());                                   // still there, whatever is wrong with it
        Assert.Null(b.Find(Ajax()));
        b.Keep(new MarkBook.Page { Uid = 7, Title = "Wages" }, -1);        // another page: it stays as it is
        Assert.Equal("club", b.Pages["p1"].Lacks);
        Assert.Equal("p1", b.Keep(Ajax(), -1));
        Assert.Null(b.Pages["p1"].Lacks); Assert.Equal("AFC Ajax: Overview", b.Pages["p1"].Title); Assert.Equal("p1,p2", string.Join(",", b.Groups[0].Marks));
        Assert.Equal("p3", b.Keep(Ajax("B"), -1));                         // whole ones are never taken over
        b = MarkBook.Read(Old, out _); b.Check(u => Table.TryGetValue(u, out var r) ? r.Needs : null);
        Assert.Equal("p1", b.Keep(Ajax(), 1)); Assert.Equal("837367296,p1", string.Join(",", b.Groups.First(g => g.Name == "Season").Marks));
        b.Check(_ => null); Assert.Null(b.Pages["p1"].Lacks);              // a page this build doesn't know: nothing to say about it
    }

    // ---- the file

    [Fact]
    public void WhatIsWrittenIsReadBackTheSame()
    {
        var b = Fresh();
        b.Rename(0, "50% = a|b"); b.Fold(2);
        var p = Ajax("2026-12-01\t|=%"); p.Title = "Ajax | 100% = über"; p.Args.Add(new("text", 's', "a=b|c%\t\n")); p.Args.Add(new("tab", 'i', "-2")); p.Args.Add(new("none", 's', ""));
        b.Keep(p, -1); b.Trying = "p1";
        string text = b.Write();
        var r = MarkBook.Read(text, out int bad);
        Assert.Equal(0, bad);
        Assert.Equal(text, r.Write());
        Assert.Equal("a=b|c%\t\n", r.Pages["p1"].Args[1].Value);
        Assert.Equal("50% = a|b", r.Groups[1].Name);
        Assert.True(r.Groups[3].Shut);
        Assert.Equal("p1", r.Trying);
        Assert.True(r.Find(p) != null);
        Assert.Equal(text, MarkBook.Read("\uFEFF" + text.Replace("\n", "\r\n"), out _).Write());
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("something else\ncategory\tA\topen\t\t1")]
    public void AnotherFileIsNotOurs(string text) => Assert.Null(MarkBook.Read(text, out _));

    [Fact]
    public void BrokenLinesAreLeftOutAndNothingIsLostOrTwice()
    {
        var b = MarkBook.Read(MarkBook.Head + "\ncategory\tA\topen\t0,0,9,x\t1,2,1,p7\ncategory\tB\tshut\t0\t2,3\nnonsense\ncategory\t\topen\t\t5\n" +
            "page\tp3\t12\tg\tMine\t\tclub=r3:1:2\npage\tp4\t12\tg\tBad\t\tclub\npage\tp5\tx\tg\tBad\t\t\ntrying\tp9\n", out int bad);
        Assert.Equal(4, bad);
        Assert.Equal(new[] { "1", "2" }, b.Groups.Single(g => g.Name == "A").Marks);          // p7 has no page
        Assert.Equal(new[] { "3" }, b.Groups.Single(g => g.Name == "B").Marks);
        Assert.Equal(new[] { 0 }, b.Groups.Single(g => g.Name == "A").Kinds);
        Assert.Empty(b.Groups.Single(g => g.Name == "B").Kinds);
        Assert.Equal(new[] { "p3" }, b.Groups.Single(g => g.Name == "Custom").Marks);         // a page in no category
        Assert.Equal("", b.Trying);
    }

    // ---- dragging: Season 22 high, its four bookmarks of 20, 3 between categories

    [Fact]
    public void ADraggedBookmarkLandsBetweenTheTwoItIsHeldOver()
    {
        var b = Fresh(); var rows = b.Rows(All);
        string M(uint u) => MarkBook.Of(u);
        Assert.Equal(22 + 4 * 20 + 3, MarkBook.Top(rows, 5));
        Assert.Equal((0, M(Fixtures), 22f), b.Spot(rows, 5));                // on the heading: first
        Assert.Equal((0, M(Fixtures), 22f), b.Spot(rows, 25));
        Assert.Equal((0, M(Messages), 42f), b.Spot(rows, 35));
        Assert.Equal((0, (string)null, 102f), b.Spot(rows, 100));            // the lower half of the last one
        Assert.Equal((1, M(First), 127f), b.Spot(rows, 106));
        Assert.Equal((3, (string)null, MarkBook.Top(rows, rows.Count - 1) + 20), b.Spot(rows, 5000));
        Assert.Equal((0, M(Fixtures), 22f), b.Spot(rows, -40));
    }

    [Fact]
    public void OnAShutCategoryItGoesInAtTheEndOnAnEmptyOneToo()
    {
        var b = Fresh(); b.Fold(0); b.Add("Empty", 0);
        var rows = b.Rows(All);
        Assert.Equal((0, (string)null, -1f), b.Spot(rows, 10));
        Assert.Equal((1, (string)null, 22 + 3 + 22f), b.Spot(rows, 30));
        Assert.Equal(-1, b.Spot(new List<MarkBook.Row>(), 10).Group);
    }

    // everywhere on the list, the place it says is the place it then has
    [Fact]
    public void WhereTheLineIsDrawnIsWhereItGoes()
    {
        for (float y = 0; y < 400; y += 3)
        {
            var b = Fresh(); var rows = b.Rows(All); string who = MarkBook.Of(Staff);
            var (g, before, _) = b.Spot(rows, y);
            b.Put(who, g, before);
            Assert.Contains(who, b.Groups[g].Marks);
            Assert.Equal(13, b.Groups.Sum(x => x.Marks.Count));
            if (before != null && before != who) Assert.Equal(b.Groups[g].Marks.IndexOf(before) - 1, b.Groups[g].Marks.IndexOf(who));
        }
    }

    // The owner 23 Dec 19:49: "Sidebar is slow to update." As a page begins only its number is known
    [Fact]
    public void As_a_page_begins_its_bookmark_is_lit_where_the_number_is_enough()
    {
        string first = MarkBook.Of(First), staff = MarkBook.Of(Staff);
        uint Own(string m) => m == "p1" ? Data : 0;
        bool There(string m) => m == first || m == staff || m == "p1";
        Assert.Equal(staff, MarkBook.Guess(first, Staff, true, There, Own));      // the one before goes out, this one is lit
        Assert.Equal("", MarkBook.Guess(first, Staff, false, There, Own));        // about a club: whose is only known in a moment
        Assert.Equal("", MarkBook.Guess(first, Youth, true, There, Own));         // no bookmark of his
        Assert.Equal(first, MarkBook.Guess(first, First, false, There, Own));     // the same page again: no blink
        Assert.Equal("p1", MarkBook.Guess("p1", Data, true, There, Own));
        Assert.Equal(staff, MarkBook.Guess("", Staff, true, There, Own));
        Assert.Equal(staff, MarkBook.Guess(null, Staff, true, There, Own));
    }

    [Fact]
    public void A_page_that_comes_up_slowly_is_looked_at_again()
    {
        Assert.Equal((0.15f, 0f), (MarkBook.Again(1, true, false), MarkBook.Again(2, true, false)));          // it has no bookmark
        Assert.Equal((0.15f, 0.45f, 0f), (MarkBook.Again(1, false, false), MarkBook.Again(2, false, false), MarkBook.Again(3, false, false)));
        Assert.Equal((0.45f, 0f), (MarkBook.Again(2, true, true), MarkBook.Again(3, true, true)));            // opened by a bookmark
    }

    // The owner, 23 Dec 22:34, on 0.19: "I don't want bookmarks of screens that are already available on the left hand side." His thirteen
    [Fact]
    public void APageTheListAboveOpensIsNoBookmark()
    {
        var b = Fresh();
        string before = b.Write();
        Assert.Equal(new[] { Around, Shortlists }, His.Select(h => h.Item1).Where(u => !MarkBook.Listed(u)).OrderByDescending(u => u));
        var rows = b.Rows(m => !MarkBook.Listed(uint.Parse(m)));
        Assert.Equal($"Season 1,{Around},Transfers 1,{Shortlists}", string.Join(",", rows.Select(r => r.Mark ?? $"{b.Groups[r.Group].Name} {r.Count}")));      // Team and Club have none left to show: gone
        Assert.Equal(before, b.Write());                                      // hidden, not taken out
        Assert.True(b.Put(Around.ToString(), 1));                             // one put into a category that didn't show brings it up
        Assert.Equal("Team,Transfers", string.Join(",", b.Rows(m => !MarkBook.Listed(uint.Parse(m))).Where(r => r.Mark == null).Select(r => b.Groups[r.Group].Name)));
    }

    [Theory]
    [InlineData(First, "team", 'm', "team", true)]                  // Squad opens it
    [InlineData(First, "team", 'r', "5:1:2", false)]                // another club's, or a youth team's
    [InlineData(Data, "selectedTabIndex", 'i', "0", true)]
    [InlineData(Data, "selectedTabIndex", 'i', "6", false)]         // Set Piece Analysis: further in
    [InlineData(Fixtures, "calendartab", 'i', "1", true)]           // the page's own number says which tab it is
    [InlineData(Around, "team", 'm', "team", false)]
    public void APageOfHisOwnIsTheListsOnlyWhereItIsTheSame(uint uid, string name, char kind, string value, bool listed)
    {
        var p = new MarkBook.Page { Uid = uid }; p.Args.Add(new(name, kind, value));
        Assert.Equal(listed, MarkBook.Listed(p));
    }

    // ---- which career a page is of ---------------------------------------------------------------------------------------------

    private static string Career(string day, string start, params (string Club, string No, int From)[] jobs) => CareerName.Of(day, start, jobs.Select(j => new CareerName.Job(j.Club, j.No, j.From)));
    private const string Made = "29/10/2026", Begun = "England - 17/8/2026";

    // The owner's Arsenal and Liverpool, 0.58.1: FM gives the day a career was made and no more, and both were made on 29/10/2026
    [Fact]
    public void TwoCareersOfOneDayHaveTheirOwnPages()
    {
        string arsenal = Career(Made, Begun, ("Arsenal", "24:12", 20260817)), liverpool = Career(Made, Begun, ("Liverpool", "24:31", 20260817));
        Assert.Equal("29/10/2026|17-8-2026|Arsenal|24:12", arsenal); Assert.False(CareerName.Same(arsenal, liverpool));
        var b = new MarkBook(); var p = Ajax(arsenal); b.Keep(p, -1); b = MarkBook.Read(b.Write(), out int bad); Assert.Equal(0, bad); p = Assert.Single(b.Pages.Values);
        Assert.Equal(arsenal, p.Career); Assert.True(p.In(arsenal)); Assert.False(p.In(liverpool)); Assert.NotNull(b.Find(Ajax(arsenal))); Assert.Null(b.Find(Ajax(liverpool)));      // so it can be kept there as well
        Assert.False(p.In(""));                                         // not before the game has said which one it is
    }

    [Fact]
    public void ANewJobIsTheSameCareer()
    {
        string first = Career(Made, Begun, ("Arsenal", "24:12", 20260817));
        Assert.Equal(first, Career(Made, Begun, ("Leeds", "24:40", 20280601), ("Arsenal", "24:12", 20260817)));
        Assert.Equal(first, Career(Made, Begun, ("Arsenal", "24:12", 20260817), ("England", "24:900", 20270101), ("Leeds", "24:40", 20280601)));
        Assert.True(CareerName.Same(first, Career(Made, Begun, ("The Arsenal", "24:12", 20260817))));      // named anew, by a file of names or another language
        Assert.True(CareerName.Same(first, Career(Made, "Inglaterra - 17/8/2026", ("arsenal", "", 20260817))));
        Assert.False(CareerName.Same(first, Career(Made, "Netherlands - 6/7/2026", ("Arsenal", "24:12", 20260706))));
        Assert.False(CareerName.Same(first, Career("28/11/2026", Begun, ("Arsenal", "24:12", 20260817))));
    }

    // Whatever was kept before stays where it showed: the day is all that is known of it
    [Fact]
    public void APageKeptBeforeShowsInEveryCareerOfItsDay()
    {
        string arsenal = Career(Made, Begun, ("Arsenal", "24:12", 20260817)), liverpool = Career(Made, Begun, ("Liverpool", "24:31", 20260817)), roda = Career("28/11/2026", "Netherlands - 6/7/2026", ("Roda JC", "24:7", 20260706));
        var b = MarkBook.Read("Outlier bookmarks 1\ncategory\tCustom\topen\t0\tp1\npage\tp1\t3146487296\tg\tAjax\t29/10/2026\tclub=r3:648:1234\n".Replace("Outlier bookmarks 1", new MarkBook().Write().Split('\n')[0]), out int bad);
        Assert.Equal(0, bad); var p = Assert.Single(b.Pages.Values); Assert.True(p.In(arsenal)); Assert.True(p.In(liverpool)); Assert.False(p.In(roda)); Assert.Equal(Made, p.Career);
        Assert.NotNull(b.Find(Ajax(liverpool)));                        // it is there already
        Assert.Contains("\t29/10/2026\t", b.Write());                  // and goes on as it is in the file
    }

    [Theory]
    [InlineData(0), InlineData(1), InlineData(2)]
    public void WhereFmDoesntSayWhoWasFirstTheDayHasToDo(int how)
    {
        string c = how switch { 0 => Career(Made, Begun), 1 => Career(Made, Begun, ("", "24:12", 20260817)), _ => Career(Made, Begun, ("Arsenal", "24:12", 20260817), ("Leeds", "24:40", 0)) };
        Assert.Equal(Made, c); Assert.True(Ajax(Career(Made, Begun, ("Arsenal", "24:12", 20260817))).In(c)); Assert.Equal("", Career("", Begun, ("Arsenal", "24:12", 20260817)));
    }

    [Fact]
    public void OurOwnPagesShowInEveryCareer()
    {
        var p = new MarkBook.Page { Uid = 5, Career = Career(Made, Begun, ("Arsenal", "24:12", 20260817)) }; p.Args.Add(new("club", 'm', "club"));
        Assert.True(p.In("")); Assert.True(p.In("28/11/2026")); Assert.True(Ajax("").In("28/11/2026"));
    }
}
