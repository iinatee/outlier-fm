using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

// 0.14: what the page list down the left says about a row when the mouse is on it (Nathan 23 Dec 12:46, on 0.13: "Sidebar tooltips
// need to be clearer as to what they are, more present throughout, and actually serve a purpose."; 13:13 "A. It tells you"; drawing v6).
// Every page, bookmark, category and button has one: its name, what it is for, what there is to know about it now, and which pages
// lie behind it. RailRead.cs fills the facts from FM, RailTip.cs draws it.
//
// A fact FM hasn't given is left out, never told as "none". No Unity or FM types (tests: RailCardsTests.cs).

internal enum RailTone { None, Look, Bad, Good }                       // Look: something to look at

internal sealed class RailLine
{
    public string Label = "", Value = ""; public RailTone Tone;
    // the value under its label, over the whole width: a sentence, a headline, names
    public bool Long => Value != "" && (Label == "" || Value.Length > RailCards.Beside || Label.Length + Value.Length > RailCards.Together);
}

internal sealed class RailCard
{
    public string Name = "", Figure = "", What = "", In = "", Foot = "";   // In: the page of the list it belongs to
    public readonly List<RailLine> Lines = new();
    public string[] Also = Array.Empty<string>();                  // the pages behind it
    public string For => In == "" ? What : $"In {In}. {What}";
    public string Under => Also.Length > 0 ? "Also here: " + string.Join(", ", Also) : Foot;

    internal RailCard Say(string label, string value, RailTone tone = RailTone.None) { if (!string.IsNullOrWhiteSpace(value)) Lines.Add(new() { Label = label, Value = value.Trim(), Tone = tone }); return this; }
    internal RailCard Head(string label, RailTone tone) { Lines.Add(new() { Label = label, Tone = tone }); return this; }      // a line of its own, over what follows
}

internal sealed class RailMatch { public string Opp = "", Comp = "", Day = "", Time = "", At = "", Score = ""; public int Result = 2; }   // At: H, A or N; Day: 9/10/2033; Result: 1 won, 0 drawn, -1 lost

// What is known now. -1, "" or NaN: FM hasn't said.
internal sealed class RailFacts
{
    public int Tasks = -1, Answers = -1, Unread = -1;
    public readonly List<string> TaskNames = new();
    public string Newest = "", News = "";
    public RailMatch Next, After, Last;
    public string When = "";                                       // the next match, in FM's words: "Today", "In 3 Days"
    public readonly SortedDictionary<int, (string Name, string Status)> Comps = new();
    public string League = "", Place = ""; public double Points = double.NaN, Played = double.NaN;
    public int Players = -1, Injured = -1, Banned = -1, Unhappy = -1, OnLoan = -1;
    public string Tactic = "", Shape = "";
    public int AtRisk = -1; public string Returns = "";
    public int Pros = -1, Cons = -1;
    public int Ready = -1, IntakeDays = -1; public (int Year, int Month, int Day) Intake; public double IntakeLevel = double.NaN; public string IntakeWord = "";
    public bool FoundIn, FocusIn, ScoutsIn, DealsIn;               // the recruitment pages' own reading is in
    public int Found, ByScouts, ByFocus, ByShortlist, ByData, Focuses, Struggling, Scouts, ToAnswer;
    public int Shortlist = -1, ShortlistEnding = -1;
    public string Window = "";
    public int Ending = -1; public readonly List<string> EndingNames = new();
    public string Sign = ""; public double Transfer = double.NaN, Scouting = double.NaN, Balance = double.NaN, Forecast = double.NaN; public string WageRoom = "";
    public int Board, Fans;                                        // FeedbackRule's grades, 0: not known
    public bool? Fair;                                             // null: no such rule here, or not known
    public int Staff = -1, Vacancies = -1, Adverts = -1, Jobs = -1, Applied = -1;
    public double Security = double.NaN; public string SecurityWord = "", ContractEnd = "";

    // ---- what other parts of Outlier's have read already ----------------------------------------------------------------------------

    // The figures beside the menus and the list. was: the reading before, while FM answers a new one
    internal void Take(MenuFacts.Club c, MenuFacts.Club was)
    {
        if (c == null) return;
        int Of(Func<MenuFacts.Club, int> get) => get(c) is >= 0 and var n ? n : was == null ? -1 : get(was);
        double Sum(Func<MenuFacts.Club, double> get) => get(c) is var v && !double.IsNaN(v) || was == null ? get(c) : get(was);
        string Say(Func<MenuFacts.Club, string> get) => get(c) is { Length: > 0 } s || was == null ? get(c) : get(was);
        Players = Of(x => x.Players); Injured = Of(x => x.Injured); OnLoan = Of(x => x.OnLoan); Ending = Of(x => x.Ending); Unread = Of(x => x.Unread);
        When = Say(x => x.When); Transfer = Sum(x => x.Transfer); Scouting = Sum(x => x.Scouting);
        Sign = Say(x => x.Symbol) == "\u00a3" ? "\u00a3" : "";                 // FM's sums are in pounds (MenuFacts.Cash)
    }

    // The recruitment pages' reading
    internal void Take(Recruiting r)
    {
        if (r == null) return;
        FoundIn = r.FoundIn; FocusIn = r.HuntsIn; ScoutsIn = r.ScoutsIn; DealsIn = r.DealsIn; Window = r.Purse.Window;
        int Of(By by) => r.Found.Count(p => (p.By & by) != 0);
        Found = r.Found.Count; ByScouts = Of(By.Scouts); ByFocus = Of(By.Focus); ByShortlist = Of(By.Shortlist); ByData = Of(By.Data);
        Focuses = r.Hunts.Count(h => !h.Done); Struggling = r.Hunts.Count(h => !h.Done && h.Struggling); Scouts = r.Scouts.Count; ToAnswer = r.Deals.Count(d => d.Answer);
        EndingNames.Clear();
        if (r.OwnIn && r.Today.Year > 0)
            EndingNames.AddRange(r.Own.Where(p => !p.LoanIn && p.Known && p.End.Year > 0 && ContractPlan.SeasonEnd(p.End.Year, p.End.Month) == ContractPlan.SeasonEnd(r.Today.Year, r.Today.Month)).Select(p => p.P.Name));
    }

    // Your own club's page, read ahead. Its matches count only while the next one is the same as FM's now.
    internal void Take(ClubFacts c)
    {
        if (c == null) return;
        League = c.League.Name; Place = c.Place; Points = c.Points; Played = c.Played;
        News = c.News.Count > 0 ? c.News[0].Title : "";
        After = Last = null;
        if (!c.GamesIn || c.Next.Count > 0 && Next is { Opp: not "" } && c.Next[0].Opp.Name != Next.Opp) return;
        static RailMatch Of(Game g) => new() { Opp = g.Opp.Name, Comp = g.Comp.Name, Day = g.Day, At = g.Place, Score = g.Score, Result = g.Result };
        if (c.Next.Count > 1) After = Of(c.Next[1]);
        if (c.Last.Count > 0) Last = Of(c.Last[^1]);
    }
}

internal static class RailCards
{
    internal const int Beside = 24, Together = 36;                 // letters that fit on one line beside a label
    private const int MostComps = 5, MostNames = 3;

    // ---- the pages ------------------------------------------------------------------------------------------------------------------

    // By the names of their buttons (navigation.py), in the order of the list. A page added there without a card here fails the tests.
    internal static readonly (string Button, string Key)[] Pages =
    {
        ("PortalButton", "Home"), ("OlrMessagesButton", "Messages"), ("OlrFixturesButton", "Fixtures"), ("OlrCompetitionsButton", "Competitions"), ("OlrNewsButton", "News"),
        ("SquadButton", "Squad"), ("ClubTacticsButton", "Tactics"), ("TrainingButton", "Training"), ("OlrDataHubButton", "DataHub"), ("OlrYouthButton", "Youth"),
        ("RecruitmentButton", "Targets"), ("OlrPlayersButton", "Players"), ("OlrScoutingButton", "Scouting"), ("OlrPlannerButton", "Planner"), ("OlrTransfersButton", "Transfers"),
        ("ClubButton", "Club"), ("OlrFinancesButton", "Finances"), ("OlrStaffButton", "Staff"), ("OlrCareerButton", "Career"),
    };

    // name: as it stands in the list, in the game's language
    internal static RailCard Page(string key, string name, RailFacts f)
    {
        var c = new RailCard { Name = name };
        void Is(string what, params string[] also) { c.What = what; c.Also = also; }
        switch (key)
        {
            case "Home":
                Is("What needs doing today");
                if (f.Tasks >= 0) c.Say("Tasks waiting", f.Tasks == 0 ? "None" : N(f.Tasks), f.Tasks > 0 ? RailTone.Look : RailTone.None);
                if (f.Tasks != 0) foreach (string t in f.TaskNames.Take(2)) c.Say("", t);
                break;
            case "Messages":
                Is("Your inbox");
                if (f.Unread >= 0) c.Figure = f.Unread == 0 ? "None unread" : N(f.Unread) + " unread";
                if (f.Answers > 0) c.Say("Waiting for your answer", N(f.Answers), RailTone.Look);
                if (f.Unread != 0) c.Say("Newest", f.Newest);
                break;
            case "Fixtures":
                Is("Your matches and the calendar", "Calendar", "Go On Holiday");
                if (f.When != "") c.Figure = Next(f.When);
                if (f.Next is { Opp: not "" }) c.Say(Against(f.Next), List(f.Next.Comp, f.Next.Time));
                if (f.After is { Opp: not "" } a) c.Say("After that", List(Against(a), Day(a.Day)));
                if (f.Last is { Score: not "" } l) c.Say("Last match", $"{l.Result switch { 1 => "Won", 0 => "Drew", -1 => "Lost", _ => "" }} {l.Score.Replace(" ", "")}", l.Result switch { 1 => RailTone.Good, -1 => RailTone.Bad, _ => RailTone.None });
                break;
            case "Competitions":
                Is("Where you stand in each one");
                var on = f.Comps.Values.Where(x => x.Name != "" && x.Status != "").ToList();
                foreach (var (comp, status) in on.Take(on.Count == MostComps + 1 ? MostComps + 1 : MostComps)) c.Say(comp, status);
                if (on.Count > MostComps + 1) c.Say("", $"And {on.Count - MostComps} more");
                break;
            case "News":
                Is("Stories about your club and the rest of football", "For You", "Around The World", "Competitions Hub", "Transfer Hub");
                c.Say("Newest for you", f.News);
                break;
            case "Squad":
                Is("First team, youth teams, loans and fitness", "Overview", "Youth teams", "Loans", "Dynamics", "Medical Centre");
                if (f.Players > 0) c.Figure = Many(f.Players, "player");
                if (f.Injured >= 0) c.Say("Injured", f.Injured == 0 ? "None" : N(f.Injured), f.Injured > 0 ? RailTone.Bad : RailTone.None);
                if (f.Banned > 0) c.Say("Suspended", N(f.Banned), RailTone.Bad);
                if (f.Unhappy > 0) c.Say("Unhappy", N(f.Unhappy), RailTone.Look);
                if (f.OnLoan > 0) c.Say("Out on loan", N(f.OnLoan));
                break;
            case "Tactics":
                Is("How you play, set pieces and penalties", "Set Pieces", "Penalties", "Opposition");
                c.Figure = f.Shape;
                c.Say("Tactic in use", f.Tactic);
                if (f.Next is { Opp: not "" }) c.Say("Next opponent", f.When == "" ? f.Next.Opp : $"{f.Next.Opp}, {Low(f.When)}");
                break;
            case "Training":
                Is("The week's sessions, individual work and mentoring", "Training Schedule", "Next Match Preparation", "Individual", "Mentoring", "Intensity", "Coach Assignments");
                if (f.AtRisk >= 0) c.Say("At risk of injury", f.AtRisk == 0 ? "None" : Many(f.AtRisk, "player"), f.AtRisk > 0 ? RailTone.Look : RailTone.None);
                c.Say("Set to return", f.Returns);
                break;
            case "DataHub":
                Is("What the numbers say about your team");
                if (f.Pros > 0 || f.Cons > 0)
                {
                    if (f.Pros >= 0) c.Say("Going well, last five", N(f.Pros), f.Pros > 0 ? RailTone.Good : RailTone.None);
                    if (f.Cons >= 0) c.Say("Going badly, last five", N(f.Cons), f.Cons > 0 ? RailTone.Look : RailTone.None);
                }
                break;
            case "Youth":
                Is("Youth teams and this year's intake");
                if (f.Ready >= 0) c.Say("Ready for the first team", f.Ready == 0 ? "None" : Many(f.Ready, "player"), f.Ready > 0 ? RailTone.Good : RailTone.None);
                if (f.IntakeDays >= 0) c.Say("Next intake", List(Day(f.Intake), f.IntakeDays switch { 0 => "today", 1 => "tomorrow", _ => $"in {f.IntakeDays} days" }));
                c.Say("How it looks", f.IntakeWord, Intake(f.IntakeLevel));
                break;
            case "Targets":
                Is("Everyone your club has found for you to sign", "Shortlist", "Not Interested");
                if (!f.FoundIn) { if (f.Shortlist > 0) c.Say("On your shortlist", N(f.Shortlist)); break; }
                c.Figure = f.Found == 0 ? "None found" : Many(f.Found, "player") + " found";
                if (f.ByScouts > 0) c.Say("By your scouts", N(f.ByScouts));
                if (f.ByFocus > 0) c.Say("By recruitment focuses", N(f.ByFocus));
                if (f.ByShortlist > 0) c.Say("On your shortlist", N(f.ByShortlist));
                if (f.ByData > 0) c.Say("From the data", N(f.ByData));
                break;
            case "Players":
                Is("Search every player your club knows");
                Window(c, f);
                break;
            case "Scouting":
                Is("Your scouts and what they're looking for", "Scout Reports", "Recruitment Focus", "Assignments", "Scouting Range", "Priorities");
                if (Cash(f.Scouting, f.Sign) is { Length: > 0 } left) c.Figure = left + " left to spend";
                Focuses(c, f);
                if (f.ScoutsIn) c.Say("Scouts", f.Scouts == 0 ? "None" : N(f.Scouts), f.Scouts == 0 ? RailTone.Look : RailTone.None);
                break;
            case "Planner":
                Is("Depth in every position, now and in later seasons", "Best XI", "Contracts", "Squad Depth");
                if (f.Ending == 0) c.Say("Contracts ending this season", "None");
                else if (f.Ending > 0)
                {
                    c.Figure = Many(f.Ending, "contract") + " ending";
                    if (f.EndingNames.Count == f.Ending) c.Head(f.Ending == 1 ? "Contract ends this season" : "Contracts end this season", RailTone.Look).Say("", Names(f.EndingNames));
                }
                break;
            case "Transfers":
                Is("Every offer in and out, in one place", "Transfer History", "Transfer Window", "Transfer Room");
                if (Cash(f.Transfer, f.Sign) is { Length: > 0 } spend) c.Figure = spend + " to spend";
                if (f.DealsIn && f.ToAnswer > 0) c.Say("Waiting for your answer", N(f.ToAnswer), RailTone.Look);
                Window(c, f);
                break;
            case "Club":
                Is("The board, the supporters and the club's history", "Club Profile", "Club History", "Club Vision", "Supporters");
                c.Say("The board", f.Board > 0 ? FeedbackRule.Feeling(f.Board) : "", Feeling(f.Board));
                c.Say("The supporters", f.Fans > 0 ? FeedbackRule.Feeling(f.Fans) : "", Feeling(f.Fans));
                break;
            case "Finances":
                Is("Money in, money out and wages", "Wages", "Income", "Expenditure", "Sponsorship", "Budgets", "Debts and Loans");
                c.Say("Balance", Cash(f.Balance, f.Sign), f.Balance < 0 ? RailTone.Bad : RailTone.None);
                Wages(c, "Room in the wage budget", f);
                if (Cash(Math.Abs(f.Forecast), f.Sign) is { Length: > 0 } end) c.Say("Forecast this season", end + (f.Forecast < 0 ? " loss" : " profit"), f.Forecast < 0 ? RailTone.Look : RailTone.None);
                if (f.Fair is { } fair) c.Say("Financial Fair Play", fair ? "Compliant" : "Non-compliant", fair ? RailTone.None : RailTone.Bad);
                break;
            case "Staff":
                Is("Your staff, what each is in charge of, and hiring", "Responsibilities", "Staff Recruitment");
                if (f.Staff > 0) c.Figure = N(f.Staff) + " staff";
                if (f.Vacancies >= 0) c.Say("Empty jobs", f.Vacancies == 0 ? "None" : N(f.Vacancies), f.Vacancies > 0 ? RailTone.Look : RailTone.None);
                break;
            case "Career":
                Is("Your profile, contract, record and other jobs", "My Contract", "My Relationships", "My History", "Managerial Stats", "Managerial Vacancies");
                c.Say("Job security", f.SecurityWord, Security(f.Security));
                c.Say("Contract ends", f.ContractEnd);
                break;
            default: return null;
        }
        return c;
    }

    // ---- FM's bookmarks ---------------------------------------------------------------------------------------------------------------

    // By FM's number for the page (PanelID). Those that open a page of the list, on its first tab, say what that page says; for the
    // others: the page they belong to, and what is on them.
    private static readonly Dictionary<uint, (string Page, string What)> Marks = new()
    {
        [3199626752] = ("Messages", ""), [837367296] = ("Fixtures", ""), [3574631936] = ("Competitions", ""), [3720559105] = ("News", ""), [1381513472] = ("Squad", ""), [2384599296] = ("DataHub", ""),
        [4045698048] = ("Youth", ""), [305880064] = ("Training", ""), [3173313024] = ("Players", ""), [3689735168] = ("Planner", ""), [1361953024] = ("Transfers", ""), [1204137728] = ("Staff", ""),
        [5585921] = ("Finances", ""),
        [3146487296] = ("Club", "What your club's own site is reporting"), [3954349056] = ("Competitions", "Your league, stage by stage"),
        [811968000] = ("Targets", "The players and staff you keep an eye on"), [3400157696] = ("Staff", "Staff you could hire"),
        [1208069888] = ("Fixtures", "Matches, training and deadlines, day by day"), [1786106624] = ("Scouting", "The kinds of player your scouts look for"),
        [3638344704] = ("Scouting", "Players your scouts have reported on"), [2263778048] = ("Tactics", "Your routines and who takes them"),
        [3849794560] = ("Transfers", "Players other clubs are offering"), [3291442688] = ("Transfers", "Players you are offering, and who other clubs look for"),
        [2703606784] = ("Transfers", "When you can sign players"), [3128627712] = ("Staff", "What you decide and what your staff decide"), [221703168] = ("Staff", "Staff offers in and out"),
        [3145537024] = ("Finances", "What you can spend on players, wages and scouting"), [3247718912] = ("Staff", "Your job adverts and who applied"),
        [3720559107] = ("News", "The latest from the other leagues"), [2001025792] = ("News", "Stories from your competitions"), [3720559118] = ("News", "Transfer news"),
        [3932303360] = ("Career", "Clubs that look for a manager"),
    };

    internal static bool Knows(uint page) => Marks.ContainsKey(page);

    // name: the bookmark's; page: what a page of the list is called there, by its key. null: a page of FM's this doesn't know (another job's)
    internal static RailCard Mark(uint uid, string name, Func<string, string> page, RailFacts f)
    {
        if (!Marks.TryGetValue(uid, out var m)) return null;
        string main = page(m.Page) ?? "";
        if (m.What == "")
        {
            var same = Page(m.Page, name, f);
            same.Also = Array.Empty<string>();
            if (main != name) same.In = main;
            return same;
        }
        var c = new RailCard { Name = name, In = main, What = m.What };
        switch (uid)
        {
            case 3146487296: c.Say("Newest", f.News); break;
            case 3954349056: c.Say(f.League, List(f.Place, double.IsNaN(f.Points) || !(f.Played > 0) ? "" : $"{N(f.Points)} points from {N(f.Played)}")); break;
            case 811968000:
                if (f.Shortlist >= 0) c.Say("Players on it", f.Shortlist == 0 ? "None" : N(f.Shortlist));
                if (f.Shortlist > 0 && f.ShortlistEnding > 0) c.Say("Contract ends within 6 months", N(f.ShortlistEnding), RailTone.Look);
                break;
            case 3400157696: if (f.Vacancies >= 0) c.Say("Empty jobs", f.Vacancies == 0 ? "None" : N(f.Vacancies), f.Vacancies > 0 ? RailTone.Look : RailTone.None); break;
            case 1208069888: if (f.When != "") c.Figure = Next(f.When); if (f.Next is { Opp: not "" }) c.Say(Against(f.Next), List(f.Next.Comp, f.Next.Time)); break;
            case 1786106624: Focuses(c, f); break;
            case 3638344704: if (f.FoundIn && f.ByScouts > 0) c.Figure = Many(f.ByScouts, "player"); break;
            case 2703606784: case 3849794560: case 3291442688: case 3720559118: Window(c, f); break;
            case 3145537024: c.Say("For transfers", Cash(f.Transfer, f.Sign)); Wages(c, "For wages", f); c.Say("For scouting", Cash(f.Scouting, f.Sign)); break;
            case 3247718912: if (f.Adverts >= 0) c.Say("Adverts running", f.Adverts == 0 ? "None" : N(f.Adverts)); break;
            case 3932303360:
                if (f.Jobs >= 0) c.Say("Jobs open", f.Jobs == 0 ? "None" : N(f.Jobs));
                if (f.Jobs > 0 && f.Applied >= 0) c.Say("You applied for", f.Applied == 0 ? "None" : N(f.Applied));
                break;
        }
        return c;
    }

    // ---- what is his own, and the buttons -----------------------------------------------------------------------------------------------------

    // of: what the page is about ("club", "player"), "": nothing in particular; lacks: what it was kept without (MarkBook.Lacks), as a word
    internal static RailCard Own(string name, string of, bool next, string lacks)
    {
        var c = new RailCard { Name = name, What = next ? "A page you bookmarked. It shows your next opponent, whoever that is" : of == "" ? "A page you bookmarked" : $"A page you bookmarked, about one {of}", Foot = "Right-click to rename, move or remove it" };
        if (lacks != null) c.Head(lacks == "" ? "Saved without all it needs" : $"Saved without its {lacks}", RailTone.Look).Say("", "Bookmark that page again to mend it");
        return c;
    }

    internal static RailCard Group(string name, int count, bool shut) => new()
    {
        Name = name, Figure = Many(count, "bookmark"),
        What = $"Click to {(shut ? "open" : "fold")} it. Right-click to rename, move or delete it, or to bookmark the page that is open",
    };

    internal static RailCard Plus() => new() { Name = "Bookmark this page", What = "Keeps the page that is open now, or starts a new category" };

    // all: -1 while FM hasn't said
    internal static RailCard Cog(int shown, int all) => new() { Name = "Choose bookmarks", Figure = all > 0 && shown >= 0 && shown <= all ? $"{shown} of {all}" : "", What = "FM's own list of pages, to show or hide them here" };

    // ---- words -----------------------------------------------------------------------------------------------------------------------------

    private static string Many(int n, string one) => n == 1 ? "1 " + one : $"{N(n)} {one}s";
    private static string List(params string[] parts) => string.Join(", ", parts.Where(p => !string.IsNullOrWhiteSpace(p)));
    private static string Cash(double v, string sign) => double.IsNaN(v) || string.IsNullOrEmpty(sign) ? "" : RecruitRule.Money(v, sign);
    private static string Low(string s) => s is "" ? "" : s.StartsWith("In ", StringComparison.Ordinal) || s is "Today" or "Tomorrow" ? s.ToLowerInvariant() : s;
    private static string Next(string when) => Low(when) is var w && w != when ? "Next match " + w : when;     // another language: FM's words alone
    private static string Against(RailMatch m) => List(m.Opp, m.At switch { "H" => "home", "A" => "away", "N" => "neutral", _ => "" });

    private static readonly string[] Months = { "", "Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec" };
    private static string Day((int Year, int Month, int Day) d) => d.Year <= 0 || d.Month is < 1 or > 12 ? "" : $"{d.Day} {Months[d.Month]}";
    private static string Day(string s) => Day(TransferPlan.DateOf(s) is var (y, m, d) ? (y, m, d) : default);

    // "Jones, Huescas, Berg and 2 more"
    private static string Names(List<string> all) => all.Count <= MostNames + 1 ? string.Join(", ", all) : $"{string.Join(", ", all.Take(MostNames))} and {all.Count - MostNames} more";

    // "£125K p/w" is "£125K a week"
    private static void Wages(RailCard c, string label, RailFacts f) =>
        c.Say(label, f.WageRoom.Replace("p/w", "a week").Replace("p/m", "a month").Replace("p/a", "a year"), f.WageRoom.StartsWith('-') || f.WageRoom.StartsWith('\u2212') ? RailTone.Bad : RailTone.None);

    private static void Window(RailCard c, RailFacts f) => c.Say("Transfer window", f.Window, f.Window == "Open" ? RailTone.Good : RailTone.None);

    private static void Focuses(RailCard c, RailFacts f)
    {
        if (!f.FocusIn) return;
        c.Say("Recruitment focuses", f.Focuses == 0 ? "None" : N(f.Focuses) + " running", f.Focuses == 0 ? RailTone.Look : RailTone.None);
        if (f.Struggling > 0) c.Say("Finding too few players", N(f.Struggling), RailTone.Look);
    }

    // FM's own colours for these (CompManagerJobStatusCollection, YouthIntakeDataCollection)
    internal static RailTone Security(double n) => n is 2 or 3 ? RailTone.Bad : n >= 5 ? RailTone.Good : RailTone.None;
    internal static RailTone Intake(double n) => n <= 12 ? RailTone.Look : n > 14 ? RailTone.Good : RailTone.None;
    private static RailTone Feeling(int grade) => grade >= 7 ? RailTone.Good : grade is > 0 and <= 3 ? RailTone.Bad : grade == 4 ? RailTone.Look : RailTone.None;

    // FM's words for a manager's standing (0 to 7) and for the intake (a figure up to 20), by their numbers in its translations. 0: none
    internal static int SecurityId(double n) => n is >= 0 and <= 7 ? 19110 + (int)n : 0;
    internal static int IntakeId(double n) => double.IsNaN(n) || n <= 0 ? 0 : n <= 10 ? 2769 : n <= 12 ? 2770 : n <= 14 ? 2771 : n <= 16 ? 2772 : n <= 18 ? 2773 : 2774;
}
