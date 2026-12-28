using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace Outlier.Tests;

// What the page list's tooltips say (drawing v6, "A. It tells you"; the owner 23 Dec 13:13), with the facts of the drawing.
public class RailCardsTests
{
    private static RailFacts Full()
    {
        var f = new RailFacts
        {
            Tasks = 3, Answers = 2, Unread = 7, Newest = "Scouting report: three left backs", News = "López injury blow for FC Groningen", When = "Today",
            Next = new() { Opp = "FC Groningen", Comp = "Eredivisie", Time = "16:45", At = "A" }, After = new() { Opp = "Feyenoord", At = "H", Day = "12/10/2033" },
            Last = new() { Opp = "Fortuna Sittard", Score = "2 - 0", Result = 1 }, League = "Eredivisie", Place = "2nd", Points = 18, Played = 6,
            Players = 33, Injured = 5, Banned = 1, Unhappy = 1, OnLoan = 55, Tactic = "Gegenpress", Shape = "4-2-3-1", AtRisk = 10, Returns = "Rodić, Gilberto, Conesa by 12 Oct", Pros = 4, Cons = 2,
            Ready = 1, IntakeDays = 169, Intake = (2034, 3, 27), IntakeLevel = 11, IntakeWord = "Poor", FoundIn = true, FocusIn = true, ScoutsIn = true, DealsIn = true,
            Found = 76, ByScouts = 41, ByFocus = 22, ByShortlist = 9, ByData = 4, Focuses = 3, Struggling = 1, Scouts = 8, ToAnswer = 1, Shortlist = 9, ShortlistEnding = 2, Window = "Opens 4 January",
            Ending = 2, Sign = "£", Transfer = 9.17e6, Scouting = 270e3, Balance = 59.7e6, Forecast = -30.4e6, WageRoom = "£125K p/w", Board = 9, Fans = 12, Fair = false,
            Staff = 34, Vacancies = 2, Adverts = 1, Jobs = 4, Applied = 0, Security = 5, SecurityWord = "Secure", ContractEnd = "30/6/2036",
        };
        f.TaskNames.Add("Team meeting before FC Groningen"); f.EndingNames.AddRange(new[] { "Jeff Jones", "Rodrigo Huescas" });
        f.Comps[1] = ("Eredivisie", "2nd"); f.Comps[2] = ("Champions League", "League Phase"); f.Comps[3] = ("KNVB Beker", "Second Round, 30 Nov");
        return f;
    }

    private static string Told(RailCard c) => string.Join(" | ", new[] { c.Name, c.Figure, c.For }.Concat(c.Lines.Select(l => $"{l.Label}: {l.Value}{(l.Tone == RailTone.None ? "" : " " + l.Tone)}")).Append(c.Under));
    private static string PageOf(string key) => key switch { "DataHub" => "Data Hub", "Youth" => "Youth Setup", "Players" => "Player Database", "Planner" => "Squad Planner", _ => key };

    [Theory]
    [InlineData("Home", "Home |  | Your main page: tasks, news and next match | Tasks waiting: 3 Look | : Team meeting before FC Groningen | ")]
    [InlineData("Messages", "Messages | 7 unread | Your inbox | To answer: 2 Look | Newest: Scouting report: three left backs | ")]
    [InlineData("Fixtures", "Fixtures | Next match today | Your matches and the calendar | FC Groningen, away: Eredivisie, 16:45 | Later match: Feyenoord, home, 12 Oct | Last match: Won 2-0 Good | Also here: Calendar, Go On Holiday")]
    [InlineData("Competitions", "Competitions |  | Your competitions and positions | Eredivisie: 2nd | Champions League: League Phase | KNVB Beker: Second Round, 30 Nov | ")]
    [InlineData("News", "News |  | Club and world football news | Latest for you: López injury blow for FC Groningen | Also here: For You, Around The World, Competitions Hub, Transfer Hub")]
    [InlineData("Squad", "Squad | 33 players | First team, youth teams, loans and fitness | Injured: 5 Bad | Suspended: 1 Bad | Unhappy: 1 Look | Out on loan: 55 | Also here: Overview, Youth teams, Loans, Dynamics, Medical Centre")]
    [InlineData("Tactics", "Tactics | 4-2-3-1 | Playing style, set pieces and penalties | Tactic in use: Gegenpress | Next opponent: FC Groningen, today | Also here: Set Pieces, Penalties, Opposition")]
    [InlineData("Training", "Training |  | The week's sessions, individual work and mentoring | At risk of injury: 10 players Look | Set to return: Rodić, Gilberto, Conesa by 12 Oct | Also here: Training Schedule, Next Match Preparation, Individual, Development, Mentoring, Intensity, Coach Assignments")]
    [InlineData("DataHub", "Data Hub |  | Team and player analytics | Strengths, last five matches: 4 Good | Weaknesses, last five matches: 2 Look | ")]
    [InlineData("Youth", "Youth Setup |  | Youth teams and this year's intake | Ready for the first team: 1 player Good | Next intake: 27 Mar, in 169 days | Intake quality: Poor Look | ")]
    [InlineData("Targets", "Targets | 76 players found | Recruitment targets | By your scouts: 41 | By recruitment focuses: 22 | Shortlisted: 9 | From the data: 4 | Also here: Shortlist, Not Interested")]
    [InlineData("Players", "Player Database |  | Search all known players | Transfer window: Opens 4 January | ")]
    [InlineData("Scouting", "Scouting | £270K left to spend | Scouts and recruitment focuses | Recruitment focuses: 3 running | Too few players found: 1 Look | Scouts: 8 | Also here: Scout Reports, Recruitment Focus, Assignments, Scouting Range, Priorities")]
    [InlineData("Planner", "Squad Planner | 2 contracts ending | Depth in every position, now and in later seasons | Contracts end this season:  Look | : Jeff Jones, Rodrigo Huescas | Also here: Best XI, Contracts, Squad Depth")]
    [InlineData("Transfers", "Transfers | £9.17M to spend | All incoming and outgoing transfer offers | To answer: 1 Look | Transfer window: Opens 4 January | Also here: Transfer History, Transfer Window, Transfer Room")]
    [InlineData("Club", "Club |  | The board, the supporters and the club's history | Board confidence: Very pleased Good | Supporter confidence: Delighted Good | Also here: Club Profile, Club History, Club Vision, Supporters")]
    [InlineData("Finances", "Finances |  | Income, expenditure and wages | Balance: £59.7M | Wage budget left: £125K a week | Forecast this season: £30.4M loss Look | Financial Fair Play: Non-compliant Bad | Also here: Wages, Income, Expenditure, Sponsorship, Budgets, Debts and Loans")]
    [InlineData("Staff", "Staff | 34 staff | Your staff, what each is in charge of, and hiring | Staff vacancies: 2 Look | Also here: Responsibilities, Staff Recruitment")]
    [InlineData("Career", "Career |  | Your profile, contract, record and other jobs | Job security: Secure Good | Contract ends: 30/6/2036 | Also here: My Contract, My Relationships, My History, Managerial Stats, Managerial Vacancies")]
    public void Each_page_tells_what_the_drawing_shows(string key, string told) => Assert.Equal(told, Told(RailCards.Page(key, PageOf(key), Full())));

    // Before FM has answered, and in a career without a club: what a page is for is always there, and nothing is "none"
    [Fact]
    public void What_is_not_known_is_left_out()
    {
        foreach (var (_, key) in RailCards.Pages)
        {
            var c = RailCards.Page(key, PageOf(key), new RailFacts());
            Assert.True(c.What != "" && c.Name != "", key);
            Assert.True(c.Lines.Count == 0 && c.Figure == "", Told(c));
        }
        foreach (uint uid in Bookmarks())
        {
            var c = RailCards.Mark(uid, "a", PageOf, new RailFacts());
            Assert.True(c.What != "" && c.In != "" && c.Lines.Count == 0 && c.Figure == "", Told(c));
        }
    }

    [Fact]
    public void Nothing_to_do_is_told_too()
    {
        var f = new RailFacts { Tasks = 0, Answers = 0, Unread = 0, Injured = 0, Banned = 0, Unhappy = 0, OnLoan = 0, Players = 24, AtRisk = 0, Pros = 0, Cons = 0, Ready = 0, IntakeDays = 0, FoundIn = true, FocusIn = true, ScoutsIn = true, DealsIn = true, Ending = 0, Vacancies = 0 };
        Assert.Equal("Home |  | Your main page: tasks, news and next match | Tasks waiting: None | ", Told(RailCards.Page("Home", "Home", f)));
        Assert.Equal("Messages | None unread | Your inbox | ", Told(RailCards.Page("Messages", "Messages", f)));
        Assert.Equal("Injured: None", string.Join(" ", RailCards.Page("Squad", "Squad", f).Lines.Select(l => $"{l.Label}: {l.Value}")));
        Assert.Empty(RailCards.Page("DataHub", "Data Hub", f).Lines);
        Assert.Equal("Next intake: today", RailCards.Page("Youth", "Youth Setup", f).Lines.Select(l => $"{l.Label}: {l.Value}").Last());
        Assert.Equal("None found", RailCards.Page("Targets", "Targets", f).Figure);
        Assert.Equal(RailTone.Look, RailCards.Page("Scouting", "Scouting", f).Lines[0].Tone);
        Assert.Equal("Contracts ending this season: None", RailCards.Page("Planner", "Squad Planner", f).Lines.Select(l => $"{l.Label}: {l.Value}").Single());
        Assert.Empty(RailCards.Page("Transfers", "Transfers", f).Lines);
    }

    private static IEnumerable<uint> Bookmarks()
    {
        string d = Directory.GetCurrentDirectory();
        while (!File.Exists(Path.Combine(d, "builder", "navigation.py"))) d = Path.GetDirectoryName(d);
        return Regex.Matches(File.ReadAllText(Path.Combine(d, "plugin/Outlier/MarkBook.cs")).Split("<uint, int> Kinds = new()")[1].Split("};")[0], @"\[(\d+)\]").Select(m => uint.Parse(m.Groups[1].Value)).Where(u => !NotForAClub.Contains(u));
    }
    // the bookmarks of a national team's manager, and of one without a job
    private static readonly uint[] NotForAClub = { 1504632576, 761096192, 1407063808, 4253857792, 2286250752, 3254644224, 300058171, 1331635968 };

    [Fact]
    public void Every_bookmark_of_a_club_manager_has_one()
    {
        var all = Bookmarks().ToList();
        Assert.Equal(32, all.Count);
        Assert.All(all, u => Assert.True(RailCards.Knows(u), u.ToString()));
        Assert.Null(RailCards.Mark(300058171, "Player Database", PageOf, Full()));
    }

    [Theory]
    [InlineData(1381513472u, "First Team", "First Team | 33 players | In Squad. First team, youth teams, loans and fitness | Injured: 5 Bad | Suspended: 1 Bad | Unhappy: 1 Look | Out on loan: 55 | ")]
    [InlineData(3199626752u, "Messages", "Messages | 7 unread | Your inbox | To answer: 2 Look | Newest: Scouting report: three left backs | ")]
    [InlineData(3954349056u, "Competition Stages", "Competition Stages |  | In Competitions. League stages | Eredivisie: 2nd, 18 points from 6 | ")]
    [InlineData(811968000u, "Shortlists", "Shortlists |  | In Targets. Shortlisted players and staff | Players on it: 9 | Contract ends within 6 months: 2 Look | ")]
    [InlineData(1208069888u, "Calendar", "Calendar | Next match today | In Fixtures. Matches, training and deadlines by day | FC Groningen, away: Eredivisie, 16:45 | ")]
    [InlineData(3638344704u, "Player Recommendations", "Player Recommendations | 41 players | In Scouting. Players your scouts have reported on | ")]
    [InlineData(3145537024u, "Recruitment Budgets", "Recruitment Budgets |  | In Finances. Transfer, wage and scouting budgets | For transfers: £9.17M | For wages: £125K a week | For scouting: £270K | ")]
    [InlineData(3932303360u, "Managerial Vacancies", "Managerial Vacancies |  | In Career. Clubs with a manager vacancy | Jobs open: 4 | You applied for: None | ")]
    public void A_bookmark_tells_what_its_page_does(uint uid, string name, string told) => Assert.Equal(told, Told(RailCards.Mark(uid, name, PageOf, Full())));

    [Fact]
    public void His_own_and_the_buttons()
    {
        Assert.Equal("Liverpool: Club Site |  | A page you bookmarked, about one club | Right-click to rename, move or remove it", Told(RailCards.Own("Liverpool: Club Site", "club", false, null)));
        Assert.Contains("your next opponent", RailCards.Own("Next: Club Site", "", true, null).What);
        Assert.Contains("Saved without its club", Told(RailCards.Own("Club Site", "", false, "club")));
        Assert.Equal("1 bookmark", RailCards.Group("Custom", 1, false).Figure);
        Assert.StartsWith("Click to fold", RailCards.Group("Team", 3, false).What); Assert.StartsWith("Click to open", RailCards.Group("Team", 3, true).What);
        Assert.Equal("13 of 32", RailCards.Cog(13, 32).Figure); Assert.Equal("", RailCards.Cog(13, -1).Figure);
        Assert.Equal("Bookmark this page", RailCards.Plus().Name);
    }

    [Fact]
    public void Long_words_get_a_line_of_their_own()
    {
        var c = RailCards.Page("Messages", "Messages", Full());
        Assert.Equal(new[] { false, true }, c.Lines.Select(l => l.Long));
        var f = Full(); f.Next.Opp = "Borussia Mönchengladbach"; f.Next.Comp = "Europa Conference League";
        Assert.True(RailCards.Page("Fixtures", "Fixtures", f).Lines[0].Long);
        Assert.All(RailCards.Page("Fixtures", "Fixtures", Full()).Lines, l => Assert.False(l.Long, l.Label));
    }

    [Fact]
    public void Many_competitions_and_many_names_stay_short()
    {
        var f = Full(); f.Comps.Clear(); f.EndingNames.Clear(); f.Ending = 7;
        for (int i = 1; i <= 8; i++) f.Comps[i] = ("Cup " + i, "Final");
        for (int i = 1; i <= 7; i++) f.EndingNames.Add("Man " + i);
        Assert.Equal("And 3 more", RailCards.Page("Competitions", "Competitions", f).Lines.Last().Value);
        Assert.Equal("Man 1, Man 2, Man 3 and 4 more", RailCards.Page("Planner", "Squad Planner", f).Lines.Last().Value);
        f.EndingNames.RemoveAt(0);                                  // names that don't add up to the count are left out
        Assert.Empty(RailCards.Page("Planner", "Squad Planner", f).Lines);
        f.Comps.Remove(8); f.Comps.Remove(7);
        Assert.Equal(6, RailCards.Page("Competitions", "Competitions", f).Lines.Count);
    }

    [Fact]
    public void Another_currency_or_language_leaves_nothing_wrong()
    {
        var f = Full(); f.Sign = "";
        Assert.Equal("", RailCards.Page("Transfers", "Transfers", f).Figure);
        Assert.DoesNotContain(RailCards.Page("Finances", "Finances", f).Lines, l => l.Label == "Balance");
        f.When = "Vandaag";
        Assert.Equal("Vandaag", RailCards.Page("Fixtures", "Fixtures", f).Figure);
        f.When = "In 3 Days";
        Assert.Equal("Next match in 3 days", RailCards.Page("Fixtures", "Fixtures", f).Figure);
    }

    [Fact]
    public void FMs_words_and_colours_by_their_numbers()
    {
        Assert.Equal((19115, 19110, 19117, 0, 0), (RailCards.SecurityId(5), RailCards.SecurityId(0), RailCards.SecurityId(7), RailCards.SecurityId(8), RailCards.SecurityId(double.NaN)));
        Assert.Equal((2769, 2770, 2774, 0), (RailCards.IntakeId(10), RailCards.IntakeId(11), RailCards.IntakeId(20), RailCards.IntakeId(double.NaN)));
        Assert.Equal((RailTone.Bad, RailTone.None, RailTone.Good, RailTone.None), (RailCards.Security(2), RailCards.Security(4), RailCards.Security(6), RailCards.Security(double.NaN)));
        Assert.Equal((RailTone.Look, RailTone.None, RailTone.Good, RailTone.None), (RailCards.Intake(12), RailCards.Intake(13), RailCards.Intake(17), RailCards.Intake(double.NaN)));
    }

    [Fact]
    public void What_the_menus_have_read_is_taken_over()
    {
        var f = new RailFacts();
        f.Take((MenuFacts.Club)null); Assert.Equal(-1, f.Players);
        f.Take(new MenuFacts.Club { Players = 33, Symbol = "£", Transfer = 1e6, When = "Today", Injured = 4, Scouting = 5e4 });
        Assert.Equal((33, 4, -1, "Today", 1e6, 5e4, "£"), (f.Players, f.Injured, f.OnLoan, f.When, f.Transfer, f.Scouting, f.Sign));
        f.Take(new MenuFacts.Club { Symbol = "€", Transfer = 1e6 }); Assert.Equal("", f.Sign);      // FM's sum is in pounds: not told as euros
    }

    [Fact]
    public void What_the_recruitment_pages_have_read_is_taken_over()
    {
        var r = new Recruiting { FoundIn = true, HuntsIn = true, OwnIn = true, Today = (2033, 10, 9) };
        r.Found.Add(new() { By = By.Scouts | By.Shortlist }); r.Found.Add(new() { By = By.Data });
        r.Hunts.Add(new() { Struggling = true }); r.Hunts.Add(new() { Done = true, Struggling = true }); r.Hunts.Add(new());
        void Ours(string n, int y, bool loan = false) { var p = new Prospect { End = (y, 6, 30), LoanIn = loan }; p.P.Name = n; r.Own.Add(p); }
        Ours("A", 2034); Ours("B", 2035); Ours("C", 2034, true);
        var f = new RailFacts(); f.Take(r);
        Assert.Equal((2, 1, 0, 1, 1, 2, 1, "A"), (f.Found, f.ByScouts, f.ByFocus, f.ByShortlist, f.ByData, f.Focuses, f.Struggling, string.Join(",", f.EndingNames)));
        Assert.False(f.ScoutsIn || f.DealsIn);
    }

    [Fact]
    public void Matches_read_before_the_last_one_was_played_are_not_told()
    {
        var c = new ClubFacts { GamesIn = true, Place = "2nd" }; c.League.Name = "Eredivisie"; c.News.Add(new Story { Title = "News" });
        Game G(string opp, string score = "", int won = 2) { var g = new Game { Home = true, Score = score, Result = won, Day = "1/2/2034" }; g.Opp.Name = opp; return g; }
        c.Last.Add(G("X", "0 - 0", 0)); c.Last.Add(G("Y", "1 - 3", -1)); c.Next.Add(G("Ajax")); c.Next.Add(G("PSV"));
        var f = new RailFacts { Next = new() { Opp = "Ajax" } }; f.Take(c);
        Assert.Equal(("PSV", "Y", -1, "News", "2nd"), (f.After.Opp, f.Last.Opp, f.Last.Result, f.News, f.Place));
        f = new RailFacts { Next = new() { Opp = "PSV" } }; f.Take(c);
        Assert.True(f.After == null && f.Last == null && f.League == "Eredivisie");
    }
}
