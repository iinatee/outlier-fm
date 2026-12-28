// A manager's profile when FM answers, when it leaves what needs names unanswered, and when it comes back. Prints what each check found;
// ends with 1 if one failed.
using System;
using System.Collections.Generic;
using System.Linq;
using Outlier;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.ManagerPlan;

int bad = 0;
float now = 100;
void Check(bool ok, string what) { Console.WriteLine((ok ? "  ok    " : "  FAILED ") + what); if (!ok) bad++; }
List<string> Log(string with = "") => Out.Lines.Where(l => l.Contains(with)).ToList();

Rec Row(params (string, object)[] at) { var r = new Rec(at); r.At["(row)"] = 1; return r; }
RowList Many(int n, Func<int, Rec> each) => new(Enumerable.Range(0, n).Select(i => (Il2CppSystem.Object)each(i)));

// A manager as FM has one. games: played in all, and so many milestones more, so that a new reading can be told from an old one.
Rec Manager(string id, bool you, Func<int> games)
{
    var players = Enumerable.Range(0, 11).Select(i => new Rec(("Name", $"Player {i}"), ("BestXIRating", 7.1 + i / 100.0), ("BestXIAppearances", 90.0 + i), ("BestXIGoals", (double)i))).ToList();
    var spots = new[] { 1, 4, 8, 16, 16, 128, 128, 2048, 4096, 8192, 16384 };
    var club = new Rec(("Name", "Club " + id), ("AllTimeBestXI.AllTimeBestXITeam", Many(11, i => Row(("BestPlayer", players[i]), ("BestPlayer.Name", $"Player {i}"), ("Position", (double)spots[i]), ("BestPlayer.BestXIRating", 7.1), ("BestPlayer.BestXIAppearances", 90.0), ("BestPlayer.BestXIGoals", 3.0)))));
    var team = new Rec(("Name", "Club " + id), ("Club", club), ("Division.Name", "League"), ("LeaguePosition", 2.0), ("Division.CurrentStage.LeagueTable", Many(18, i => Row(("Team.Name", i == 1 ? "Club " + id : "Other " + i), ("TablePosition", i + 1.0), ("LeaguePoints", 40.0 - i), ("LeagueGoalDifference", 9.0), ("LeagueGamesPlayed", 12.0)))));
    var r = new Rec(("UniqueId", id), ("IsClubManager", true), ("IsManagingClub", true), ("IsManagingNationalTeam", false), ("IsCurrentHuman", you), ("Name", "Manager " + id), ("JobType", new Rec()), ("JobString", "Manager"),
        ("Age", 40.0), ("Personality", "Fair"), ("FullContract.MainTeam", team), ("FullContract.MainTeam.Name", "Club " + id), ("CurrentClubTotalGamesPlayed", (Func<object>)(() => (double)games())),
        ("StaffRoles.ManagerialStaffRoles", Many(1, _ => Row(("JobString", "Manager"), ("PropertyValue", 20.0), ("JobType", new Rec())))),
        ("StaffHistory", Many(1, _ => Row(("DateYearsRangeShort", "2026-"), ("StartDate", "1/7/2026"), ("Team", team), ("Team.Name", "Club " + id), ("ContextJob", "Manager")))),
        ("JobHistory", Many(8, i => Row(("ManagerHistoryYear", $"{2026 + i}/{27 + i}"), ("ManagerHistoryPosition", "2"), ("ManagerHistoryTeam", "Club " + id)))),
        ("CareerMilestones.MilestoneList", (Func<object>)(() => Many(100 + games(), i => Row(("MilestoneString", "Milestone " + i), ("MilestoneCategory", 1.0), ("MilestoneDate", "1/1/2030"))))),
        ("HumanRelationshipPeopleCombinedList", Many(60, i => Row(("Name", "Friend " + i), ("RelationshipWithHuman.RelationshipString", "Good"), ("RelationshipWithHuman.RelationshipValue", 60.0 - i)))),
        ("HumanTotalGameDays", "3000"), ("PlayerBiographyDescriptionBody", "Words."), ("LongestTimeAtClub", "7 years"), ("ShortTermPlanListCount", 0.0), ("LongTermPlanListCount", 0.0), ("NumberOfPlayersBought", 5.0), ("NumberOfPlayersSold", 5.0), ("NumberOfPlayersReleased", 5.0));
    foreach (var (list, n) in new[] { ("AttributesCoaching", 9), ("AttributesCoachingMental", 5), ("AttributesCoachingKnowledge", 3) }) r.At[list] = Many(n, i => Row(("Name", "Attribute " + i), ("PropertyValue", 15.0), ("DisplayString", "Good"), ("AttributeHighlightCategory", 1.0)));
    foreach (var p in "TotalTransferFeesIn TotalTransferFeesOut TotalAgentFees HighestFeeSpent HighestFeeReceived".Split(' ')) r.At[p] = "£10M";
    foreach (var p in "NumberOfClubsManaged TotalGamesWon TotalGamesDrawn TotalGamesLost TotalGoalsFor TotalGoalsAgainst".Split(' ')) r.At[p] = 3.0;
    r.At["TotalGamesPlayed"] = (Func<object>)(() => (double)games());
    return r;
}

int played = 22;
var you = Manager("1", true, () => played);
Fake.You = you; Fake.YourTeam = (Rec)you.At["FullContract.MainTeam"];

// FM's page of a manager: its header, and the grid of its tiles
VisualElement root = null, head = null, tile = null; Panel screen = null;
void Open(Rec who, bool own)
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
void Turn() => Shown().First(b => b.Do != null).Do();   // tactics or best eleven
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
Check(ManagerDraw.On.Count == 4 && Games() == 202 && !Milestones() && !Words().Contains("None yet"), "what came is shown, and what did not is not said to be none");
Fake.Quiet = false; took = Until(Complete, 40); Check(took < 20 && Attributes() >= 9, $"whole {took + 3:0} s after it was opened");
New(quiet: true); Open(other, false); Step(100); asked = Fake.Asked; Step(60);
Check(Log("FM left").Count == 4 && Fake.Asked == asked && Words().Contains("None yet"), "never answered: three more readings, then what is missing is said to be");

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

Console.WriteLine(bad == 0 ? "all as it should be" : bad + " FAILED");
if (args.Contains("-v")) Out.Lines.ForEach(Console.WriteLine);
return bad == 0 ? 0 : 1;
