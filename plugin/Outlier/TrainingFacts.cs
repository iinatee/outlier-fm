using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// 0.49 (owner 28 Dec 2026, 14:40: "Training could use an overhaul, too. Should be much more intuitive to use and fluid"; 14:55 "The rewarding part comes from seeing training's
// effect on both the player progression and tactical effectiveness"; 15:02 "Build all as redrawn"): what the six Training pages say. TrainingRead fills it from FM, the plan files
// draw it, TrainingRule works out what is ours. No Unity or FM types here (tests: TrainingTests.cs).

// A score out of ten as FM has it: one figure, or a range where FM isn't sure
internal sealed class TrainScore { public double Lo = double.NaN, Hi = double.NaN, Move = double.NaN; public bool Known => !double.IsNaN(Hi); }

// One of the eight areas of the tactic. Type: the number of the session that trains it
internal sealed class TrainArea { public string Key = "", Name = ""; public int Type; public TrainScore Now = new(), Then = new(); }

internal sealed class TrainTactic
{
    public string Name = ""; public object Team;
    public TrainScore Overall = new(), Understanding = new(), Ability = new(), BuyIn = new(), Match = new(), Then = new();   // Then: the understanding FM projects for the week looked at
    public List<TrainArea> Areas = TrainingRule.Areas();
    public bool In => Understanding.Known || Areas.Any(a => a.Now.Known);
}

// One of a day's sessions, or the match in its place
internal sealed class TrainSlot
{
    public int Index = -1, Type = -1; public string Name = "", Category = "";
    public bool Edit, EditIn;                  // FM lets it be changed; it has said
    public object No, Of;                      // FM's own values of the two numbers: what is sent back to it
    public Named Opp = new(), Comp = new(); public string Venue = "", CompBrief = "", OppBrief = ""; public uint? Colour;
    public bool Match => Opp.Is;
}

internal sealed class TrainDay
{
    public (int Year, int Month, int Day) Date; public object Src, When;      // When: FM's value of the date
    public bool Today, Past; public double Intensity = double.NaN;
    public TrainSlot[] Slots = { new() { Index = 0 }, new() { Index = 1 }, new() { Index = 2 } }; public bool In;
    public string Key => $"{Date.Year:0000}{Date.Month:00}{Date.Day:00}";
}

internal sealed class TrainEffect { public string Name = ""; public double Bad = double.NaN, Good = double.NaN; }

internal sealed class TrainWeek
{
    public object Src, When; public (int Year, int Month, int Day) Start; public string Name = "", Category = ""; public object CategoryValue, IndexValue;
    public bool Edit, Reset, Paste; public double Intensity = double.NaN;
    public List<TrainEffect> Effects = new(); public TrainDay[] Days = Array.Empty<TrainDay>();
    public string Key => $"{Start.Year:0000}{Start.Month:00}{Start.Day:00}";
    public bool Past => Days.Length > 0 && Days.All(d => d.Past);
    public bool Now => Days.Any(d => d.Today);
}

internal sealed class TrainSession { public int Type = -1; public string Name = ""; public object Value; }
internal sealed class TrainKind { public string Name = ""; public object Value; public List<TrainSession> All = new(); public bool In; }

internal sealed class TrainPlan { public string Name = "", About = ""; public bool Recommended, Own; public object Data; public List<TrainEffect> Effects = new(); }
internal sealed class TrainPlans { public string Name = ""; public object Value; public List<TrainPlan> All = new(); public bool In; }

internal sealed class TrainAdvice { public string Text = "", Act = ""; public bool Good, KindIn, Ours; }      // Act: the change that mends it, as a press ("take:20260824:1:4"). Ours: not a line of FM's (TrainAdviceRule)

// A player as the pages about people say it. Fields that come from one of FM's own drop-downs keep only the words of what is chosen
internal sealed class TrainMan
{
    public List<TrainTrait> Offers = new(); public Dictionary<string, NxgnItem> Drops = new(); public NxgnItem Stop; public object TraitsAct; public bool OffersIn;      // the traits FM lets him start on and unlearn, how to stop, and the action of FM's they are entries of
    public Named P = new(), Nation = new() { Kind = 3 }; public bool OopOurs; public string Id = "", Status = "", Position = "", Words = "", Focus = "", Role = "", Oop = "", Intensity = "", Happiness = "", Injury = "", Tells = "";      // Words: how heavy the workload is; Tells: FM's line on who this is
    public double Age = double.NaN, Rating = double.NaN, Condition = double.NaN; public object Src, Training; public int LevelNo = -1; public bool Auto; public List<TrainLevel> Choices = new();      // Choices: the intensities FM offers for this player
    public DealRule.Stars Now, Then; public string Mentor = "";
    public List<TrainChange> Recent = new(), Changes = new(); public List<string> Trained = new();      // Trained: the attributes its individual focus works on
    public List<(double X, double Y)> Line = new(); public string Summary = ""; public bool Report, ReportIn, FocusIn, RecentIn;
    public List<TrainAttrs> Attrs = new(); public List<string> Pros = new(), Cons = new(); public bool DetailIn;
    public string Trait = ""; public List<string> Traits = new(); public bool Foot, FootCan = true;      // Trait: the one being learned, or unlearned where the player has it; Foot: the weaker foot is in training
}
internal sealed class TrainChange { public string Name = ""; public double Value = double.NaN, Level = double.NaN; public bool Up; }
internal sealed class TrainAttrs { public string Name = ""; public List<TrainAttr> All = new(); }
// Mark: what it is for the role trained for, FM's own number (AttributeHighlightType): 1 and 4 preferable, 2 and 5 key, 3 trained by the focus
internal sealed class TrainAttr { public string Name = ""; public double Value = double.NaN, Move; public int Mark, Oop;      // FM's marks for the role trained for with the ball, and for the one without it: 1 and 4 preferable, 2 and 5 key, 3 focus
    public bool Key(bool oop) => (oop ? Oop : Mark) is 2 or 5; public bool Prefers(bool oop) => (oop ? Oop : Mark) is 1 or 4; }

// A trait FM lets a player start on: where it stands in FM's groups, why it would suit him (our reading; "" where it isn't recommended), and how well
internal sealed class TrainTrait { public string Name = "", Group = "", Why = ""; public int Score; public object Data; public bool Idle; }      // Idle: can't be started on now, as he is learning another

internal sealed class TrainGroup
{
    public string Name = "", Id = ""; public object Src, IdValue; public Named[] Who = { new(), new(), new() }; public string[] Ids = { "", "", "" }; public bool Draft;      // Ids: theirs, as in Kin. Draft: only on the page, FM has no such group
}

internal sealed class TrainLevel { public int No = -1; public string Name = ""; public object Value; }
internal sealed class TrainCondition { public int No = -1; public object Value; public int Level = -1; public List<TrainLevel> Choices = new(); }

internal sealed class TrainCell { public bool On, Edit; public object Data; public DealRule.Stars Stars; }
internal sealed class TrainCoach { public Named P = new(); public string Job = "", Workload = ""; public double Load = double.NaN; public TrainCell[] Cells = TrainingRule.Cells(); }

internal sealed class TrainFacts
{
    public TrainTactic Tactic = new();
    public List<(string Name, int No)> Months = new(); public readonly Dictionary<int, object> MonthRows = new(); public int ThisMonth = -1;
    public List<TrainWeek> Weeks = new(); public bool WeeksIn;
    public List<TrainKind> Kinds = new(); public List<TrainPlans> Plans = new();
    public List<TrainAdvice> Advice = new(); public bool AdviceIn;
    public List<TrainMan> Best = new(), Worst = new(); public bool BestIn;
    public List<TrainMan> Men = new(); public bool MenIn;
    public List<TrainGroup> Groups = new(); public bool GroupsIn;
    public readonly Dictionary<string, MentorMan> Kin = new(); public readonly Dictionary<(string From, string On), int> Sway = new();      // Sway: how much one influences another, 0 none to 3 significant. FM has it both ways
    public List<TrainLevel> Levels = new(); public List<TrainCondition> Conditions = new();
    public List<(TrainSlot Slot, string When)> Fixtures = new();
    public List<TrainCoach> Coaches = new(); public DealRule.Stars[] Lead = new DealRule.Stars[TrainingRule.CoachAreas.Length]; public bool CoachesIn;
    public object Team; public Named Club = new(); public uint? Colour;      // Club, Colour: yours, for the picture of a mentoring group
    public Func<string, string, ColVal> Of; public Func<string, string, bool> Known;      // what stands under a column of any player (PlayerCols), by the player's Id and the column's key (ColumnRead)
}

// What is open and chosen on the pages: the player's own, kept from one reading to the next
internal sealed class TrainLook
{
    public string Menu = "", Week = "", Copied = "", Man = "", Dev = "", Tab = "", Kinds = "", Said = "";      // Menu: what list is open ("slot:20260824:1", "plan:20260824", "month"); Said: what FM refused
    public int Month = -1, Undo, Turn, Still = -1, Files = -1; public int Turns => Turn == Still ? 0 : Turn;      // Turn: another one, and the list of players goes to the one chosen; Still: not for this one, it stands where it was left (PagePlaces); Files: schedule files in the folder FM loads them from, -1 not known
    public List<(string Group, string Name)> Came = new(); public string Word = "";      // the schedules FM has loaded from a file since the week's menu was last opened, and what is said of it
    public bool Refused;      // Mentoring: FM didn't save the last change
    public string Open = "";      // Mentoring: the group whose picture is open, by its Id
    public string Place = "", Held = "", Only = ""; public bool Swayed;      // Mentoring: the place someone is being chosen for ("3:2"), which players are shown ("free", "young"); Swayed: the influence of those there are to choose from has been read
    public string Shown = ""; public string Traits = "";      // which group of traits is open on the Traits tab
    public bool AllAdvice, Sending, Oop;      // Oop: the attributes lit are those of the role out of possession
    public string Sort = "", Filter = "";
    public ColumnBook Cols = new(); public ColPick Pick = new(); public float Levels = 0, Rules = 740;      // which columns the lists show; the menu of them
}
