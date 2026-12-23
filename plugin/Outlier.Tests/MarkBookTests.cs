using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Outlier.Tests;

public class MarkBookTests
{
    private const string Portal = "2d1049f4571df444eb050b39a5b8aaec", Squad = "17dc969bb3a64ee478862f101adb1a48", Tactics = "a69d2d19d0ea8054b82d191ecfea01be", Recruitment = "fba8a55c175acc34d9b0eb9ea1eb6671", ClubTab = "92399575743a8cb4885207bb0c24e75e";
    private const uint Messages = 3199626752, First = 1381513472, Database = 3173313024, Activity = 1361953024, Competitions = 3574631936, Data = 2384599296, Fixtures = 837367296, Around = 3720559107, Shortlists = 811968000, Youth = 4045698048, Planner = 3689735168, Staff = 1204137728, Finances = 5585921;

    // Nathan's own thirteen, as FM files them (0.11, 23 Dec 03:22): Competitions under Tactics, Data Hub under Portal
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

    [Theory]
    [InlineData("selectedtabindex", true)]
    [InlineData("HighlightedDay", true)]
    [InlineData("isOnMainScreen", true)]
    [InlineData("club", false)]
    [InlineData("tactic", false)]
    [InlineData("type", false)]
    public void ATabIsNoReasonToTurnAPageDown(string name, bool loose) => Assert.Equal(loose, MarkBook.Loose(name));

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
}
