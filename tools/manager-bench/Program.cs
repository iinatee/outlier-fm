// A manager's profile when FM answers, when it leaves what needs names unanswered, and when it comes back. Prints what each check found;
// ends with 1 if one failed.
using System;
using System.Collections.Generic;
using System.Linq;
using Outlier;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.ManagerPlan;

static class Bench
{
static int Main(string[] args)
{
int bad = 0;
float now = 100;
void Check(bool ok, string what) { Console.WriteLine((ok ? "  ok    " : "  FAILED ") + what); if (!ok) bad++; }
List<string> Log(string with = "") => Out.Lines.Where(l => l.Contains(with)).ToList();

FmRec Row(params (string, object)[] at) { var r = new FmRec(at); r.At["(row)"] = 1; return r; }
RowList Many(int n, Func<int, FmRec> each) => new(Enumerable.Range(0, n).Select(i => (Il2CppSystem.Object)each(i)));

// FM's roles for staff, and which attributes count for one: a made-up rule, another set for each
var kinds = new (string Kind, string[] Roles)[] { ("Managerial", new[] { "Manager", "Director of Football" }), ("Coaching", new[] { "Assistant Manager", "Coach" }), ("Scouting", new[] { "Scout", "Chief Scout" }), ("Medical", new[] { "Physio" }) };
var lists = new (string List, int N)[] { ("AttributesCoaching", 9), ("AttributesCoachingMental", 5), ("AttributesCoachingKnowledge", 3), ("AttributesScouting", 1), ("AttributesMedical", 2) };
bool Counts(string role, string list, int i) => (role.Sum(c => c) + list.Length * 7 + i * 5) % 4 == 0;
HashSet<string> For(string role) => lists.SelectMany(l => Enumerable.Range(0, l.N).Where(i => Counts(role, l.List, i)).Select(i => $"{l.List} {i}")).ToHashSet();
FmRec JobOf_(string role) => new(("role", role));
bool marks = true;   // FM says which attributes count
RowList Roles((string Kind, string[] Roles) k) => Many(k.Roles.Length, i => Row(("JobString", k.Roles[i]), ("PropertyValue", 20.0 - i), ("JobType", JobOf_(k.Roles[i]))));

// A manager as FM has one. games: played in all, and so many milestones more, so that a new reading can be told from an old one.
FmRec Manager(string id, bool you, Func<int> games)
{
    var players = Enumerable.Range(0, 11).Select(i => new FmRec(("Name", $"Player {i}"), ("BestXIRating", 7.1 + i / 100.0), ("BestXIAppearances", 90.0 + i), ("BestXIGoals", (double)i))).ToList();
    var spots = new[] { 1, 4, 8, 16, 16, 128, 128, 2048, 4096, 8192, 16384 };
    var club = new FmRec(("Name", "Club " + id), ("AllTimeBestXI.AllTimeBestXITeam", Many(11, i => Row(("BestPlayer", players[i]), ("BestPlayer.Name", $"Player {i}"), ("Position", (double)spots[i]), ("BestPlayer.BestXIRating", 7.1), ("BestPlayer.BestXIAppearances", 90.0), ("BestPlayer.BestXIGoals", 3.0)))));
    var team = new FmRec(("Name", "Club " + id), ("Club", club), ("Division.Name", "League"), ("LeaguePosition", 2.0), ("Division.CurrentStage.LeagueTable", Many(18, i => Row(("Team.Name", i == 1 ? "Club " + id : "Other " + i), ("TablePosition", i + 1.0), ("LeaguePoints", 40.0 - i), ("LeagueGoalDifference", 9.0), ("LeagueGamesPlayed", 12.0)))));
    var r = new FmRec(("UniqueId", id), ("IsClubManager", true), ("IsManagingClub", true), ("IsManagingNationalTeam", false), ("IsCurrentHuman", you), ("Name", "Manager " + id), ("JobType", JobOf_("Manager")), ("JobString", "Manager"),
        ("Age", 40.0), ("Personality", "Fair"), ("FullContract.MainTeam", team), ("FullContract.MainTeam.Name", "Club " + id), ("CurrentClubTotalGamesPlayed", (Func<object>)(() => (double)games())),
        ("StaffHistory", Many(1, _ => Row(("DateYearsRangeShort", "2026-"), ("StartDate", "1/7/2026"), ("Team", team), ("Team.Name", "Club " + id), ("ContextJob", "Manager")))),
        ("JobHistory", Many(8, i => Row(("ManagerHistoryYear", $"{2026 + i}/{27 + i}"), ("ManagerHistoryPosition", "2"), ("ManagerHistoryTeam", "Club " + id)))),
        ("CareerMilestones.MilestoneList", (Func<object>)(() => Many(100 + games(), i => Row(("MilestoneString", "Milestone " + i), ("MilestoneCategory", 1.0), ("MilestoneDate", "1/1/2030"))))),
        ("HumanRelationshipPeopleCombinedList", Many(60, i => Row(("Name", "Friend " + i), ("RelationshipWithHuman.RelationshipString", "Good"), ("RelationshipWithHuman.RelationshipValue", 60.0 - i)))),
        ("HumanTotalGameDays", "3000"), ("PlayerBiographyDescriptionBody", "Words."), ("LongestTimeAtClub", "7 years"), ("ShortTermPlanListCount", 0.0), ("LongTermPlanListCount", 0.0), ("NumberOfPlayersBought", 5.0), ("NumberOfPlayersSold", 5.0), ("NumberOfPlayersReleased", 5.0));
    foreach (var k in kinds) r.At[$"StaffRoles.{k.Kind}StaffRoles"] = Roles(k);
    foreach (var (list, n) in lists) r.At[list] = (Func<SI.Core.TypedValue, object>)(job => Many(n, i => Row(("Name", $"{list} {i}"), ("PropertyValue", 15.0), ("DisplayString", "Good"), ("AttributeHighlightCategory", !marks ? null : Counts((string)((FmRec)job.V).At["role"], list, i) ? 2.0 : 1.0))));
    foreach (var p in "TotalTransferFeesIn TotalTransferFeesOut TotalAgentFees HighestFeeSpent HighestFeeReceived".Split(' ')) r.At[p] = "£10M";
    foreach (var p in "NumberOfClubsManaged TotalGamesWon TotalGamesDrawn TotalGamesLost TotalGoalsFor TotalGoalsAgainst".Split(' ')) r.At[p] = 3.0;
    r.At["TotalGamesPlayed"] = (Func<object>)(() => (double)games());
    return r;
}

int played = 22;
var you = Manager("1", true, () => played);
Fake.You = you; Fake.YourTeam = (FmRec)you.At["FullContract.MainTeam"];

// FM's page of a manager: its header, and the grid of its tiles
VisualElement root = null, head = null, tile = null; Panel screen = null;
void Open(FmRec who, bool own)
{
    Close();
    root = new VisualElement { name = "root", worldBound = new Rect(0, 0, 2257, 945), layout = new Rect(0, 0, 2257, 945) }; screen = new Panel { visualTree = root }; root.On = screen;
    head = new VisualElement { name = "report-non-player-full-header-max-type-player", worldBound = new Rect(196, 56, 2061, 181), layout = new Rect(0, 0, 2061, 181) };
    var body = new VisualElement { name = "report-player-full-header-max-body", worldBound = head.worldBound }; var actions = new VisualElement(); actions.Add(new VisualElement { name = "FrameActions", layout = new Rect(0, 0, 112, 32) }); body.Add(new VisualElement()); body.Add(actions); head.Add(body);
    var holder = new VisualElement { worldBound = new Rect(196, 237, 2061, 700) }; var grid = new VisualElement { name = "GridLayoutElementContent", worldBound = new Rect(197, 264, 2058, 664), layout = new Rect(0, 0, 2058, 664) };
    tile = new VisualElement { name = own ? "MyProfileAttributesBlock" : "NonPlayerAttributes" };
    grid.Add(tile); holder.Add(grid); root.Add(head); root.Add(holder);
    Fm.Person = new(who); ManagerDraw.On.Clear(); ManagerDraw.Fills = 0; ManagerDraw.HeadOf = null;
    ManagerPage.Notice(head); ManagerPage.Notice(tile);
}
void Close() { if (root == null) return; tile.RemoveFromHierarchy(); head.RemoveFromHierarchy(); root = null; Step(21); }

Func<bool> always = null; int broken = 0;
void Step(float seconds)
{
    for (float end = now + seconds; now < end;)
    {
        now += 1 / 60f; Time.realtimeSinceStartup = now;
        Fake.Frame(); ManagerPage.Tick(now);
        if (always != null && !always()) broken++;
    }
}
float Until(Func<bool> what, float most) { float from = now; while (!what() && now - from < most) Step(1 / 60f); return now - from; }
void Continue(int games) { played = games; ManagerPage.Stale(); }
void New(bool quiet = false, bool dead = false) { always = null; Close(); Fake.Quiet = Fake.Dead = Fake.NoEleven = false; Fake.Slow = 1; ManagerPage.NewSave(); Answers.Forget(); played = 22; Step(3); Fake.Quiet = quiet; Fake.Dead = dead; Out.Lines.Clear(); }

IEnumerable<Bit> Bits(IEnumerable<Bit> l) => l.SelectMany(b => new[] { b }.Concat(b.Left == null ? Enumerable.Empty<Bit>() : Bits(b.Left)).Concat(b.Right == null ? Enumerable.Empty<Bit>() : Bits(b.Right)));
List<Bit> Shown() => ManagerDraw.On.Values.SelectMany(Bits).ToList();
string Words() => string.Join(" ", Shown().SelectMany(b => new[] { b.A, b.B }.Concat(b.Rows.SelectMany(r => r)))) + " " + string.Join(" ", new[] { ManagerDraw.Head_?.Place, ManagerDraw.Head_?.Points });
int Attributes() => Shown().Sum(b => b.Attrs?.Count ?? 0);
bool Milestones() => Shown().Any(b => b.Kind == K.Feats && b.Rows.Any(r => r[1].StartsWith("Milestone")));
bool Complete() => ManagerDraw.On.Count == 4 && Attributes() >= 9 && Milestones() && ManagerDraw.HeadOf != null;
void Turn() => Shown().First(b => b.Do != null && b.For == null).Do();   // tactics or best eleven
double Games() => ManagerDraw.HeadOf?.Num("CurrentClubTotalGamesPlayed") ?? double.NaN;

Console.WriteLine("1. FM answers: read ahead, there when it is opened, and new after a Continue");
ManagerPage.NewSave(); Step(5);
Check(Log("150 milestones").Count == 0 && Log("122 milestones").Count == 1 && Log("best eleven: 11 men").Count == 1 && Log("FM left").Count == 0, "read ahead in full, with the best eleven");
Open(you, true); Check(Until(Complete, 5) < 0.25f, "opened: whole within a quarter of a second");
int fills = ManagerDraw.Fills; always = Complete;
Continue(23); Step(2);
Check(Games() == 23 && broken == 0, "a Continue with it open: the new figures, and never a part of them");

Console.WriteLine("2. A Continue after which FM finds no names, and nobody opens the page");
New(quiet: true); Continue(23); Step(10);
Check(Log("FM left 3").Count == 1 && Log("the reading before it is kept").Count == 1 && Log("read again in 20 s (1 of 3)").Count == 1, "said in the log: " + Log("FM left").FirstOrDefault());
Step(150);
Check(Log("FM left").Count == 4 && Log("(3 of 3)").Count == 1 && Log("not read again").Count == 1, $"read again three times, then no more ({Log("FM left").Count} readings)");
int asked = Fake.Asked; Step(60); Check(Fake.Asked == asked, "and nothing is asked after that");

Console.WriteLine("3. The page is opened while FM finds no names");
New(quiet: true); Continue(23); Step(12);
Open(you, true); broken = 0; always = () => ManagerDraw.On.Count == 0 || Complete();
float took = Until(Complete, 5); Check(took < 0.8f && Games() == 22, $"the profile from before the Continue, after {took:0.00} s");
Step(10); Check(broken == 0 && Complete(), "never a blank one");
Fake.Quiet = false; took = Until(() => Games() == 23, 40);
Check(took < 20 && Complete() && broken == 0 && Log("full this time (1 of 3)").Count == 1, $"FM is back: the new figures {took + 10:0} s after it was opened");
Step(60); Check(Log("FM left").Count == 2 && Games() == 23, "and then it is left alone");

Console.WriteLine("4. The page is open through the Continue");
New(); Open(you, true); Until(Complete, 5); Step(1); fills = ManagerDraw.Fills; broken = 0; always = Complete;
Fake.Quiet = true; Continue(23); Step(150);
Check(broken == 0 && ManagerDraw.Fills == fills && Games() == 22, "it stays as it was, not drawn anew");
Check(Log("FM left").Count == 4, "four readings in all");
Fake.Quiet = false; Continue(24); Step(2); Check(Games() == 24 && Complete() && broken == 0, "the next Continue starts afresh");

Console.WriteLine("5. Another manager, never read before");
New(quiet: true); var other = Manager("2", false, () => 202);
Open(other, false); Step(3);
Check(ManagerDraw.On.Count == 4 && Games() == 202 && !Milestones() && !Words().Contains("No data"), "what came is shown, and what did not is not said to be none");
Fake.Quiet = false; took = Until(Complete, 40); Check(took < 20 && Attributes() >= 9, $"whole {took + 3:0} s after it was opened");
New(quiet: true); Open(other, false); Step(100); asked = Fake.Asked; Step(60);
Check(Log("FM left").Count == 4 && Fake.Asked == asked && Words().Contains("No data"), "never answered: three more readings, then what is missing is said to be");

Console.WriteLine("6. Answers that are only late");
foreach (int frames in new[] { 4, 25, 60, 200 })
{
    New(); Open(you, true); Until(Complete, 5); Step(1); broken = 0; always = Complete; Fake.Slow = frames; Continue(23);
    took = Until(() => Games() == 23, 120); Step(5);
    Check(took < 100 && broken == 0 && Complete(), $"answers {frames / 60f:0.0} s late: new after {took:0.0} s ({Log("FM left").Count} not kept, {Log("after all").Count} kept after all, {Log("full this time").Count} read again)");
}

Console.WriteLine("7. FM says nothing at all");
New(dead: true); Continue(23); Step(30); Open(you, true); Step(3);
Check(!Complete(), "nothing to show, for FM doesn't say who it is (FM's own page stays)");
New(); Open(you, true); Until(Complete, 5); Step(1); broken = 0; always = Complete; Fake.Dead = true; Continue(23); Step(30);
Check(broken == 0 && Games() == 22, "an open page stays as it was"); Fake.Dead = false; Step(30); Check(Games() == 23 && broken == 0, "and is read once FM is back");

Console.WriteLine("8. A scout");
New(quiet: true); var scout = Manager("3", false, () => 0); foreach (var f in new[] { "IsClubManager", "IsManagingClub" }) scout.At[f] = false;
Open(scout, false); Step(60); Check(ManagerDraw.On.Values.All(c => c.Count == 0) && Log("FM left").Count == 0, "FM's page, and no more readings");

Console.WriteLine("9. Only the best eleven stays away");
New(); Fake.NoEleven = true; Continue(23); Step(20);
Check(Log("the one read before is kept").Count == 1 && Log("FM left").Count == 0, "read ahead: " + Log("best eleven: FM").FirstOrDefault());
ManagerPage.NewSave(); Out.Lines.Clear(); Open(other, false); Step(2); Turn(); Step(15);
Check(Words().Contains("hasn't answered about the best eleven yet") && Log("asked again in 20 s (1 of 3)").Count == 1, "never read before: said so, not that there is none");
Fake.NoEleven = false; Step(20); Check(Shown().Any(b => b.Kind == K.Eleven && b.Rows.Count == 11), "and there once FM answers");
Turn(); Step(1);

string Role() => Shown().FirstOrDefault(b => b.For != null)?.For.Name;
HashSet<string> Lit() => Shown().Where(b => b.Attrs != null).SelectMany(b => b.Attrs).Where(a => a.Key).Select(a => a.Name).ToHashSet();
bool Right() => Role() is not { } role || Lit().SetEquals(For(role));      // the role on the button and what is lit belong together
bool Ours() => ManagerDraw.On.Values.Any(c => c.Count > 0);
void Press() => Shown().First(b => b.For != null).Do();
bool ListUp() => ManagerDraw.List?.panel != null;

Console.WriteLine("10. Another role");
New(); Open(other, false); Until(Complete, 5); Step(2); broken = 0; always = Right;
Check(Role() == "Manager" && Right() && Attributes() == 20 && Log("role ").Count == 0, "their job at first, every attribute, and FM is not asked about the others");
Press(); Check(ListUp() && ManagerDraw.Offered.Count == 7, "the list opens: " + string.Join(", ", ManagerDraw.Offered));
Press(); Check(!ListUp(), "a second press closes it"); Press(); ManagerDraw.Shut(); Check(!ListUp(), "so does one beside it");
Press(); Step(1); Check(Log("needs").Count == 7 && Log("but FM marks").Count == 0, "what each role needs is there a moment later");
ManagerDraw.Pick("Scout"); Step(1 / 60f); Check(!ListUp() && Role() == "Scout" && Right(), "Scout picked: lit in the next frame");
Press(); ManagerDraw.Pick("Coach"); Step(1 / 60f); Check(Role() == "Coach" && Right(), "and Coach");
asked = Fake.Asked; Step(5); Check(Fake.Asked == asked, "nothing more is asked");
ManagerPage.Stale(); Step(3); Check(Role() == "Coach" && Right(), "a Continue leaves the role picked");
Press(); ManagerDraw.Pick("Manager"); Step(1 / 60f); Check(Role() == "Manager" && Right() && broken == 0, "back to their job, and never a role with another's attributes");
Press(); ManagerDraw.Pick("Scout"); Step(.5f); Press(); Fm.Person = new(Manager("4", false, () => 50)); Step(2); Check(!ListUp() && Role() == "Manager" && Right(), "the next manager: their job, and the list is closed");

Console.WriteLine("11. Picked before FM was asked");
foreach (int frames in new[] { 1, 6, 20 })
{
    New(); Fake.Slow = frames; Open(other, false); Until(Complete, 9); Step(1); broken = 0; always = Right;
    Press(); ManagerDraw.Pick("Physio"); took = Until(() => Role() == "Physio", 5);
    Check(Right() && broken == 0 && took < 3 * (frames + 3) / 60f, $"answers {frames} frames late: the role and its attributes together after {took:0.00} s");
}
New(); Open(other, false); Until(Complete, 5); Step(1); marks = false; Press(); ManagerDraw.Pick("Physio"); Step(30); asked = Fake.Asked; Step(10);
Check(Role() == "Physio" && Lit().Count == 0 && Fake.Asked == asked && Log("FM doesn't say").Count == 7, "FM doesn't say: the role is there, nothing lit, and it isn't asked for ever"); marks = true;

Console.WriteLine("12. You, for whom FM has no roles");
foreach (var k in kinds) { you.At[$"StaffRoles.{k.Kind}StaffRoles"] = null; Fake.YourTeam.At[$"AssistantManagerOrBestCoach.StaffRoles.{k.Kind}StaffRoles"] = Roles(k); }
New(); Open(you, true); Until(Complete, 5); Step(1); Check(Role() == "Manager" && Right(), "the button is there, with your job");
Press(); Step(1); ManagerDraw.Pick("Assistant Manager"); Step(1 / 60f); Check(ManagerDraw.Offered.Count == 7 && Role() == "Assistant Manager" && Right(), "the roles are your coach's");
always = null; Close(); ManagerPage.NewSave(); Fake.YourTeam.At.Keys.Where(k => k.StartsWith("Assistant")).ToList().ForEach(k => Fake.YourTeam.At.Remove(k)); Step(3);
Open(you, true); Until(Complete, 5); Step(1); Check(Complete() && Role() == null, "none at all: the page as before, without the button");
Close(); Open(other, false); Until(Complete, 5); Step(1); Continue(24); Open(you, true); Until(() => Games() == 24, 5); Step(1); Check(Role() == "Manager" && Right(), "after another manager was read: theirs");

Console.WriteLine("13. Who a national team's are");
FmRec Nations(string job) { var n = Manager("N" + job, false, () => 9); n.At["IsClubManager"] = n.At["IsManagingClub"] = false; n.At["IsManagingNationalTeam"] = true; n.At["JobString"] = job; n.At["JobType"] = JobOf_(job); return n; }
foreach (var (job, ours) in new[] { ("Scout", false), ("Chief Scout", false), ("Assistant Manager", false), ("Physio", false), ("Manager", true), ("", true) })
{
    New(); always = null; broken = 0; if (!ours) always = () => !Ours();
    Open(Nations(job), false); took = Until(Ours, 3);
    Check(Ours() == ours && broken == 0, $"{(job == "" ? "no job" : job)}: {(ours ? $"Outlier's page after {took:0.00} s" : "FM's page, never Outlier's")}");
}
Check(Role() == "Manager" && Lit().Count == 0, "without a job: looked at as a manager, nothing lit that isn't a manager's"); Step(.2f); Check(Right() && Lit().Count > 0, "and lit a moment later");

Console.WriteLine(bad == 0 ? "all as it should be" : bad + " FAILED");
if (args.Contains("-v")) Out.Lines.ForEach(Console.WriteLine);
return bad == 0 ? 0 : 1;
}
}
