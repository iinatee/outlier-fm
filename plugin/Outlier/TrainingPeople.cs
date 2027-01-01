using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

// Training > Individual Training and Training > Development (owner 28 Dec 2026: 14:52 "Individual training needs to keep an easy way of praising/criticising the player's training",
// 14:56 "a proper development section would be nice"; drawing v2). FM's own buttons and drop-downs lie over what is drawn here (FmButton, Bare): FM's rules, choices and answers
internal static class TrainingPeople
{
    internal const float Left = 14, Top = 12, Gap = 12, RowH = 56, HeadsH = 26;

    // FM's own drop-downs, by the number of their templates
    internal static class Drop
    {
        internal const string Focus = "f1df2eefcd5970242b864a86179c4529", Role = "546f250eb26e3844592e110afeea6db5", Oop = "24bfa5ae0b69b714e814b375c7ed3a90", Intensity = "61a2f46c946446a4e831f8b0268f4dde";
    }

    // What is heard of a press on the rest of FM's own (FmButton.Chosen); FM's list of actions that its own Individual Training has behind "Actions"
    internal static class Tells { internal const string Trait = "a trait", Foot = "the weaker foot", Actions = "Actions", Groups = "the assistant's groups"; }
    private const string Actions_ = "545340c490dfbbd4bbfad3331e116039";

    // ---- the columns ------------------------------------------------------------------------------------------------------------------------------------------------------------

    // What only a list of players in training has. The two lists come with their own, and each can have those of the other, and all there are of any player (PlayerCols)
    private static ListCol C(string key, string name, float want, float least, float grows = 0, string group = PlayerCols.Training, string head = "", string sort = "", string tells = "") =>
        new() { Key = key, Name = name, Head = head, Group = group, Want = want, Least = least, Grows = grows, Sort = sort, Tells = tells };
    private static readonly ListCol Player_ = C("name", "Player", 248, 240, 1, PlayerCols.Player, sort: "name"), Position = C("position", "Position", 138, 120, 0, PlayerCols.Player), Age = C("age", "Age", 34, 30, 0, PlayerCols.Player, sort: "age"),
        RatingOf = C("rating", "Training rating", 58, 54, 0, head: "Rating", sort: "rating"), Recent = C("recent", "Recent change", 132, 98, head: "Recent Change"), Praise = C("praise", "Praise and criticise", 76, 72, head: "Praise"),
        Role = C("role", "In possession role", 214, 168, head: "IP Role"), Oop = C("oop", "Out of possession role", 196, 148, head: "OOP Role"), Intensity = C("intensity", "Intensity", 148, 122),
        Now = C("now", "Current ability", 80, 76, 0, PlayerCols.Ability, "Current"), Then = C("then", "Potential ability", 80, 76, 0, PlayerCols.Ability, "Potential"), Line__ = C("line", "Ability over time", 150, 96, 0, head: "Ability"),
        Moves = C("changes", "Attribute changes", 232, 120, 0.95f, head: "Attribute Changes", sort: "change"), Works = C("works", "Focus attributes", 108, 104, head: "Focus Attributes"), Load = C("load", "Workload", 92, 72), Mentor = C("mentor", "Mentoring group", 150, 116, head: "Mentoring");
    private static ListCol Focus(float want, float least) => C("focus", "Individual focus", want, least, head: "Individual Focus");
    private static IEnumerable<ListCol> Training_(ListCol focus) => new[] { Player_, Position, Age, RatingOf, Recent, Praise, focus, Role, Oop, Intensity, Load, Mentor, Now, Then, Line__, Moves, Works }.Concat(PlayerCols.Right);
    internal static readonly ColList OfIndividual = new("individual", new[] { "name", "position", "rating", "recent", "praise", "focus", "role", "oop" }, Training_(Focus(186, 162))),
        OfDevelopment = new("development", new[] { "name", "age", "position", "now", "then", "line", "changes", "focus", "works" }, Training_(Focus(152, 118)));
    // Training Intensity: how the players are, and the choice for each (Levels: how wide FM's words for it are; Rules: the panel of what each condition gets)
    private static readonly float LevelsW = TrainingGroups.SegmentsW(new[] { "Automatic", "No Pitch or Gym Work", "Half Intensity", "Normal Intensity", "Double Intensity" }, 12);
    private static ListCol Goes(ListCol c, int goes) { c.Goes = goes; return c; }
    internal static readonly ColList OfIntensity = new("intensity", new[] { "name", "position", "condition", "risk", "load", "intensity" }, new[]
    {
        C("name", "Player", 248, 230, 1, PlayerCols.Player, sort: "name"), C("position", "Position", 130, 120, 0, PlayerCols.Player), C("condition", "Condition", 76, 64, 0, PlayerCols.Form, sort: "condition"), Goes(C("risk", "Injury risk", 96, 84, 0, PlayerCols.Form, "Injury Risk"), 1),
        Goes(C("load", "Workload", 88, 72), 2), C("intensity", "Intensity", LevelsW, LevelsW),
    }.Concat(Training_(Focus(186, 158))));
    internal static ColList List(bool development) => development ? OfDevelopment : OfIndividual;
    // Does the list show something of a player's report on the progress, which FM is asked for player by player?
    internal static bool Reports(TrainLook l, ColList list) => l.Cols.Shown(list).Any(c => c.Key is "line" or "changes" or "works");

    internal const float ColGap = 10, ColGapDev = 12, SideW = 646, SideDev = 596;
    private static float GapOf(ColList list) => list == OfIndividual ? ColGap : ColGapDev;
    private static float ListW(TrainLook l, ColList list, float w) => w - 2 * Left - (l.Cols.Alone(list) ? 0 : Gap + (list == OfIntensity ? l.Rules : list == OfDevelopment ? SideDev : SideW));
    private static float TileX(TrainLook l, ColList list) => Left + (list == OfIntensity && !l.Cols.Alone(list) ? l.Rules + Gap : 0);
    private static float Room(TrainLook l, ColList list, float w) => ListW(l, list, w) - 2 - 8 - 14;
    internal static List<ColAt> Placed(TrainLook l, ColList list, float w) => ColumnRule.Fit(l.Cols.Shown(list).Select(c => list == OfIntensity && c.Key == "intensity" && l.Levels > 0 ? c.As_(l.Levels, l.Levels) : c), Room(l, list, w), GapOf(list), !l.Cols.Own(list));
    // The column under a place in the page
    internal static string ColumnAt(TrainLook l, ColList list, float w, float x) => ColumnRule.At(Placed(l, list, w), x - TileX(l, list) - 1);
    // Where a right click is for the columns: the headings, and the rows but for the name, where FM's own menu on a player opens
    private static Func<float, float, bool> Where(List<ColAt> c, float w, float h) => (x, y) => x > 0 && x < w && y >= HeadH && y < h && (y < HeadH + HeadsH || x > c[0].X + c[0].W + 1);

    // A row's cells, by the column
    internal static void Cells(TrainFacts f, TrainMan m, Bx r, List<ColAt> cols, ColList list, float RowH = RowH)
    {
        float mid = RowH / 2, top = (RowH - 30) / 2; bool dev = list == OfDevelopment; foreach (var (c, x, w) in cols)
            switch (c.Key)
            {
                case "name": Faced(r, m, w, RowH); break;
                case "position": Place(r, x, mid, w, m.Position); break;
                case "age": T(r, x, mid - 9.5f, w, double.IsNaN(m.Age) ? "-" : m.Age.ToString("0", Inv), 13, Txt, false, 0); break;
                case "rating": Rating(r, x + (w - 50) / 2, mid, m.Rating); break;
                case "recent": Changes(r, x, mid, w, m.Recent, m.RecentIn); break;
                case "praise": { float jx = x + (w - 70) / 2; Judge(r, jx, top, m, true); Judge(r, jx + 38, top, m, false); } break;
                case "focus": if (dev) Said_(r, x, mid, w, m.Focus); else Choose(r, x, top, w, m, Drop.Focus, m.Focus, f); break;
                case "role": Choose(r, x, top, w, m, Drop.Role, m.Role, f); break;
                case "oop": Choose(r, x, top, w, m, Drop.Oop, m.Oop, f); break;
                case "intensity": Choose(r, x, top, w, m, Drop.Intensity, m.Intensity, f); break;
                case "load": Said_(r, x, mid, w, m.Words); break;
                case "mentor": Said_(r, x, mid, w, m.Mentor == "" && f.GroupsIn ? "None" : m.Mentor); break;
                case "now": case "then": { var s = c.Key == "now" ? m.Now : m.Then; if (s.Known) r.Add(new Bx { X = x + (w - 72) / 2, Y = mid - 8, W = 72, H = 16, Stars = s }); else T(r, x, mid - 9.5f, w, "-", 13, Mute, false, 0); break; }
                case "line": Line(r, x, 7, w, RowH - 14, m, false); break;
                case "changes": Changes(r, x, mid, w, m.Changes, m.ReportIn); break;
                case "works": { string work = TrainingRule.Working(m); T(r, x, mid - 9.5f, w, work == "" ? "-" : work, 13, TrainingRule.WorkInk(work)); break; }
                default: PlayerCols.Cell(r, c, x, mid, w, f.Of?.Invoke(m.Id, c.Key), f.Known?.Invoke(m.Id, c.Key) == true); break;
            }
    }
    private static void Said_(Bx r, float x, float mid, float w, string s) { float size = SizeFor(s, w); T(r, x, mid - 9.5f, w, s == "" ? "-" : TrainingPlan.Fitted(s, w, size), size, s is "" or "None" ? Soft : Txt); }
    // What the rows say of the columns that are shown, besides what they always say
    internal static string Says(TrainFacts f, TrainMan m, List<ColAt> cols) => Brief(m) + "|" + string.Join("|", cols.Select(c => c.C.Key switch
    {
        "age" => m.Age.ToString("0", Inv), "now" => m.Now.Key, "then" => m.Then.Key, "line" => m.Line.Count + " " + m.ReportIn, "changes" => string.Join(",", m.Changes.Select(q => q.Name + q.Up + q.Value)) + m.ReportIn, "works" => TrainingRule.Working(m), "oop" => m.Oop, "load" => m.Words, "mentor" => m.Mentor + f.GroupsIn,
        _ when c.C.As != ColAs.Page => (f.Of?.Invoke(m.Id, c.C.Key)?.Key ?? "") + (f.Known?.Invoke(m.Id, c.C.Key) == true ? "." : ""), _ => "",
    }));

    // The list's heading bar and columns, with the way to its menu; returns where the bar's free room ends
    internal static float Columns_(Bx t, TrainLook l, ColList list, List<ColAt> cols, float lw, float ph, float right)
    {
        t.Alt = "cols:open"; t.AltAt = Where(cols, lw, ph); t.Mends = true; right = ColumnMenu.Buttons(t, l.Cols, list, right, 5, TileX(l, list), Top);
        foreach (var c in cols) ColumnMenu.Heading(t, c.C.Key == list.First ? c with { W = c.W - 12 } : c, c.C.Key == list.First ? 12 : c.X, HeadH + 5, c.C.Sort != "" ? c.C.Sort : c.C.As != ColAs.Page ? ColumnRule.By + c.C.Key : null, l.Sort, stays: c.C.Key == list.First); return right;
    }
    internal static Bx ColMenu(TrainLook l, ColList list, List<ColAt> cols, float w, float h, float lw, float ph) { var at = Where(cols, lw, ph); return ColumnMenu.Draw(w, h, l.Cols, list, l.Pick, Room(l, list, w), GapOf(list), list == OfIntensity ? "intensity rules" : "player details", (x, y) => at(x - TileX(l, list), y - Top)); }

    // ---- shared with the other pages ------------------------------------------------------------------------------------------------------------------------------------------

    internal static void Rating(Bx p, float x, float mid, double r)
    {
        if (double.IsNaN(r) || r <= 0) { T(p, x, mid - 9.5f, 50, "-", 13.5f, Mute, false, 0); return; }
        uint c = Ratings.TrainingInk((float)r) ?? Soft; Pill(p, x, mid, 50, 22, r.ToString("0.00", Inv), c, 13, MatchDayPlan.Ink(c, Olr.OnFill));
    }

    private static readonly float[] Hand = { 4.6f, 8, 8, 1.8f, 9.1f, 2.2f, 9.7f, 3.2f, 9.6f, 4.4f, 9.2f, 6.6f, 13.5f, 6.6f, 14.5f, 7.1f, 14.8f, 8.3f, 13.6f, 13.6f, 13, 14.6f, 11.9f, 15, 4.6f, 15 }, Cuff = { 2, 8, 4.6f, 8, 4.6f, 15, 2, 15 };
    private static void Thumb(IPen d, bool up, uint ink) { float[] Of(float[] xy) { if (up) return xy; var o = (float[])xy.Clone(); for (int i = 1; i < o.Length; i += 2) o[i] = 17 - o[i]; return o; } d.Path(Of(Cuff), ink, 1, 1.5f, true); d.Path(Of(Hand), ink, 1, 1.5f, true); }

    // Praise or criticise a player's training: FM's own button, under ours
    internal static void Judge(Bx p, float x, float y, TrainMan m, bool praise, string words = null)
    {
        float w = words == null ? 32 : Wide(words, 13) + 44, h = 30; var b = p.Add(new Bx { X = x, Y = y, W = w, H = h, Fill = Olr.Bar, Edge = Olr.ActionEdge, Round = 4 });      // (no hover of ours: FM's button under it has its own, and there were two; owner 1 Jan 2027)
        b.Add(new Bx { X = words == null ? 6.5f : 10, Y = praise ? 5 : 6, W = 17, H = 17, Sig = praise ? "up" : "down", Draw = d => Thumb(d, praise, Txt) }); if (words != null) T(b, 34, 4.5f, w - 38, words, 13);
        if (m.Src != null) b.Add(new Bx { X = -1, Y = -1, W = w, H = h, Act = new FmAct { Id = praise ? TrainingPlan.Act.Praise : TrainingPlan.Act.Warn, On = m.Src, Text = praise ? "Praise" : "Criticise", Bare = true, Along = "man:" + m.Id } });
    }

    // One of FM's drop-downs: what is chosen, as FM says it
    private static readonly string NoWork = TrainingRule.Level(0);
    internal static void Choose(Bx p, float x, float y, float w, TrainMan m, string drop, string s, TrainFacts f, float h = 30)
    {
        string said = s; if (s == NoWork && Wide(s, 12) > w - 32) s = "No pitch or gym"; else if (drop is Drop.Role or Drop.Oop) s = TrainingRule.Role(s, q => Wide(q, 11) <= w - 32);
        var b = TrainingPlan.Field(p, x, y, w, h, s == "" ? "-" : s, null, false, s is "" or "None" ? Soft : Txt, Wide(s, 13) <= w - 34 ? 13 : Wide(s, 12) <= w - 32 ? 12 : 11); if (s != said) { b.TipTitle = said; b.Tip = new() { ("Player", m.P.Name) }; } if (m.Src == null) return;
        b.Add(new Bx { X = -1, Y = -1, W = w, H = h, Act = new FmAct { Own = drop, On = m.Src, Text = said, Key = $"{m.Id} {said}", Bare = true, With = new[] { ("team", f.Team), ("human", ClubHuman), ("judge", ClubJudge) } } });
    }
    // One of FM's actions with choices of its own, under a field that says how it stands
    private static void Choose(Bx p, float x, float y, float w, TrainMan m, uint act, string told, string s, bool on, float h = 30)
    {
        var b = TrainingPlan.Field(p, x, y, w, h, s, null, false, on ? Txt : Soft, Wide(s, 13) <= w - 34 ? 13 : 12);
        if (m.Src != null) b.Add(new Bx { X = -1, Y = -1, W = w, H = h, Act = new FmAct { Id = act, On = m.Src, Text = told, Key = $"{m.Id} {s}", Told = told, Bare = true, With = new[] { ("human", ClubHuman), ("judge", ClubJudge) } } });
    }
    internal static object ClubHuman, ClubJudge;           // FM's values of the manager and of who judges the players: set by TrainingPages

    internal static void Move(Bx p, float x, float mid, bool up) => p.Add(new Bx { X = x, Y = mid - 4, W = 9, H = 8, Sig = up ? "up" : "down", Draw = d => d.Area(up ? new[] { 4.5f, 0, 9, 7.5f, 0, 7.5f } : new[] { 0, 0.5f, 9, 0.5f, 4.5f, 8 }, up ? Olr.Good : Olr.Bad, 1) });
    // Changes one after the other, as many as there is room for; the rest as a number, all of them under the mouse
    internal static void Changes(Bx p, float x, float mid, float w, List<TrainChange> all, bool known)
    {
        if (all.Count == 0) { T(p, x, mid - 9.5f, w, known ? "No change" : "", 13, Mute); return; }
        float at = 0; for (int i = 0; i < all.Count; i++)
        {
            var c = all[i]; float nw = Wide(c.Name, 13) + 4, more = i < all.Count - 1 ? 34 : 0; if (at + 14 + nw + more > w && i > 0) { T(p, x + at, mid - 9.5f, 40, $"+{all.Count - i}", 13, Soft); break; }
            Move(p, x + at, mid, c.Up); T(p, x + at + 14, mid - 9.5f, Math.Min(nw, w - at - 14), c.Name, 13); at += 14 + nw + 12;
        }
        p.Add(new Bx { X = x, Y = mid - 14, W = w, H = 28, TipTitle = "Attribute changes", Tip = all.Select(c => (c.Name, (c.Up ? "Up" : "Down") + (double.IsNaN(c.Value) ? "" : $", now {c.Value:0}"))).ToList() });
    }

    // flag: his country's, between FM's mark of a player and the name (owner 29 Dec 2026 19:04: "Can we add nationality flags here too, next to the player's name"); its place is kept for
    // one that isn't known, so the names stay in one line
    internal static void Who(Bx r, TrainMan m, float x, float w, float h, float face = 38, bool flag = false)
    {
        float mid = m.Status == "" ? h / 2 : h / 2 - 8, by = flag ? FlagW : 0; Player(r, x, mid, w, m.P, 0, 13.5f, true, lead: by);
        if (flag && m.Nation.Is) r.Add(new Bx { X = x + FaceIcon + 5, Y = mid - 9, W = 18, H = 18, Badge = m.Nation, TipTitle = m.Nation.Name, Tip = new() { ("", "Nationality") } });
        x += by; w -= by; if (m.Status != "") T(r, x + FaceIcon + 5, h / 2 + 3, w - FaceIcon - 6, m.Status, SizeFor(m.Status, w - FaceIcon - 10) is var ss && ss > 12 ? 12 : ss, Soft);
    }
    private const float FlagW = 24;
    private static void Faced(Bx r, TrainMan m, float w, float h) { r.Add(new Bx { X = 10, Y = h / 2 - 19, W = 38, H = 38, Face = m.P }); Who(r, m, 56, w - 56, h, flag: true); }
    // Where he plays: one size in every row, and on two lines where one hasn't the room (three positions)
    internal static void Place(Bx r, float x, float mid, float w, string s)
    {
        if (Wide(s, 13) <= w) { T(r, x, mid - 9.5f, w, s, 13, Txt); return; }
        var (one, two) = TrainingRule.Two(s.Replace(" (", "\u00A0("), q => Wide(q.Replace('\u00A0', ' '), 13) <= w); one = one.Replace('\u00A0', ' '); two = two.Replace('\u00A0', ' ');
        T(r, x, mid - 18.5f, w, one, SizeFor(one, w), Txt); T(r, x, mid - 0.5f, w, two, SizeFor(two, w), Txt);
    }

    // What the rows of a list say, as one number: only then are they made again
    internal static ulong Said(IEnumerable<string> all) { ulong n = 14695981039346656037; foreach (string s in all) foreach (char c in s + "\n") n = (n ^ c) * 1099511628211; return n; }
    internal static string Row(TrainMan m) => string.Join("|", m.Id, m.Src != null, m.P.Name, m.Status, m.Position, m.Nation.Name, m.Rating.ToString("0.00", Inv), Ratings.TrainingInk((float)m.Rating), m.Focus, m.Role, m.Intensity, string.Join(",", m.Recent.Select(c => c.Name + c.Up)), m.RecentIn, m.Age, m.Now.Key, m.Then.Key, string.Join(",", m.Changes.Select(c => c.Name + c.Up + c.Value)), m.Line.Count, m.ReportIn, m.Report, TrainingRule.Working(m), m.Happiness, m.Injury, m.LevelNo, m.Auto, m.Words, m.Condition, m.Choices.Count);

    // In the order of one of the columns it shows, else as FM has them
    internal static List<TrainMan> InOrder(TrainFacts f, TrainLook l, ColList list) => l.Cols.Shown(list).Find(c => l.Sort != "" && (c.Sort == l.Sort || c.As != ColAs.Page && l.Sort == ColumnRule.By + c.Key)) is not { } by ? f.Men : by.Sort != "" ? TrainingRule.Sorted(f.Men, l.Sort) : f.Of == null ? f.Men : ColumnRule.Sorted(f.Men, m => f.Of(m.Id, by.Key), by.Low);
    // list: by one of its columns only while it shows it
    internal static List<TrainMan> Men(TrainFacts f, TrainLook l, ColList list = null)
    {
        var men = f.Men.Where(m => TrainingRule.In(m, l.Filter)); if (!l.Sort.StartsWith(ColumnRule.By, StringComparison.Ordinal)) return TrainingRule.Sorted(men, l.Sort);
        string key = l.Sort.Substring(ColumnRule.By.Length); return (list ?? OfIndividual).Of(key) is { } c && f.Of != null && (list == null || l.Cols.Has(list, key)) ? ColumnRule.Sorted(men, m => f.Of(m.Id, key), c.Low) : men.ToList();
    }
    internal static TrainMan Chosen(List<TrainMan> men, string id) => men.Find(m => m.Id == id) ?? men.FirstOrDefault();

    // What the rows of Individual Training say of it: a player's details come with the press on his row, and his row hasn't changed for that
    private static string Brief(TrainMan m) => string.Join("|", m.Id, m.Src != null, m.P.Name, m.Status, m.Position, m.Nation.Name, m.Rating.ToString("0.00", Inv), Ratings.TrainingInk((float)m.Rating), m.Focus, m.Role, m.Intensity, string.Join(",", m.Recent.Select(c => c.Name + c.Up + c.Value)), m.RecentIn);

    internal static void Rows(Bx t, string key, float y, float w, float h, float rh, List<TrainMan> men, Func<TrainMan, Bx, bool> fill, bool pick, Func<TrainMan, string> says = null, int turn = 0, TrainMan to = null)
    {
        t.Add(new Bx
        {
            X = 0, Y = y, W = w, H = h, Scrolls = true, Sig = key, Rows = men.Count, RowH = rh, Holds = Said(men.Select(says ?? Row)), Turn = turn, To = to == null ? 0 : TrainingRule.Into(men.IndexOf(to), men.Count, rh, h),
            Row = i => { var m = men[i]; var r = new Bx { X = 0, Y = i * rh, W = w - 8, H = rh, Pick = pick ? "man:" + m.Id : null, Do = pick ? "man:" + m.Id : null }; Hair(r, 0, rh - 1, w - 8); fill(m, r); return r; },
        });
    }

    private static float Filters(Bx t, float right, TrainFacts f, TrainLook l)
    {
        string s = TrainingRule.Lines.First(z => z.Key == l.Filter).Name; TrainingPlan.Field(t, right - 140, 5, 140, 27, s, "filter", l.Menu == "filter"); return right - 148;
    }
    private static Bx Menu(TrainFacts f, TrainLook l, float w, float h, float right) =>
        l.Menu == "filter" ? MatchGrid.Lists(w, h, right - 140, Top + 35, 160, TrainingRule.Lines.Select(z => z.Name).ToList(), Array.FindIndex(TrainingRule.Lines, z => z.Key == l.Filter), "filter:") : null;

    // ---- Individual Training ---------------------------------------------------------------------------------------------------------------------------------------------------

    internal static Bx Individual(TrainFacts f, TrainLook l, float w, float h)
    {
        var list = OfIndividual; const float side = SideW; bool alone = l.Cols.Alone(list); float lw = ListW(l, list, w), ph = h - 2 * Top; var page = new Bx { W = w, H = h }; var men = Men(f, l, list); var on = Chosen(men, l.Man); page.Pick = on == null ? "" : "man:" + on.Id;
        var t = page.Add(new Bx { Key = "people", X = Left, Y = Top, W = lw, H = ph, Fill = Tile, Edge = Edge, Round = 8 }); Band(t, lw - 2, HeadH); RecruitDraw.Head2(t, 16, 7.5f, "Individual Training"); var c = Placed(l, list, w);
        float right = Columns_(t, l, list, c, lw, ph, Filters(t, lw - 2 - 12, f, l)); RecruitDraw.Button(t, right - 206, 5, 206, "Ask Assistant to assign all", "assign", h: 27); if (l.Said != "") T(t, 230, 9, right - 206 - 242, TrainingPlan.Fitted(l.Said, right - 206 - 246), 13, Olr.Amber);
        if (men.Count == 0) { T(t, 16, HeadH + HeadsH + 16, 500, f.MenIn ? "No players here" : "Reading your players\u2026", 14, Mute); }
        else Rows(t, "individual " + l.Filter + l.Sort, HeadH + HeadsH, lw - 2, ph - 2 - HeadH - HeadsH, RowH, men, (m, r) => { Cells(f, m, r, c, list); return true; }, true, m => Says(f, m, c), l.Turns, on);
        if (on != null && !alone) Detail(page, f, l, on, w - Left - side, side, ph);
        if (ColMenu(l, list, c, w, h, lw, ph) is { } cols) page.Add(cols); else if (Menu(f, l, w, h, Left + lw - 2 - 12) is { } menu) page.Add(menu); return page;
    }
    private static float SizeFor(string s, float w) => Wide(s, 13) <= w ? 13 : Wide(s, 12) <= w ? 12 : Wide(s, 11) <= w ? 11 : 10;

    private static float Top_(Bx t, TrainMan m, float side, string sub, bool both)
    {
        t.Add(new Bx { W = side - 2, H = 92, Fill = Bar, Round = Olr.InPanel }); t.Add(new Bx { Y = 12, W = side - 2, H = 80, Fill = Bar }); t.Add(new Bx { X = 18, Y = 15, W = 62, H = 62, Face = m.P }); float right = side - 2 - 16;
        if (both) { float cw = Wide("Criticise", 13) + 44; Judge(t, right - cw, 31, m, false, "Criticise"); right -= cw + 8; } float pw = Wide("Praise", 13) + 44; Judge(t, right - pw, 31, m, true, "Praise"); right -= pw + 12;
        Player(t, 94, 36, right - 94, m.P, 0, 19, true, White); T(t, 94 + FaceIcon + 5, 52, right - 116, TrainingPlan.Fitted(sub, right - 120), 13, Soft); return 92;
    }
    private static float Fact(Bx t, float x, float y, string name, string s, uint ink = Txt) { float w = Math.Max(Wide(name, 12), Wide(s, 13.5f, true)) + 6; T(t, x, y, w, name, 12, Soft); T(t, x, y + 19, w, s, 13.5f, ink, true); return x + w + 22; }

    private static void Detail(Bx page, TrainFacts f, TrainLook l, TrainMan m, float x, float side, float ph)
    {
        var t = page.Add(new Bx { Key = "one", X = x, Y = Top, W = side, H = ph, Fill = Tile, Edge = Edge, Round = 8, Clip = true }); string age = double.IsNaN(m.Age) ? "" : $"{m.Age:0} years old, "; float y = Top_(t, m, side, m.Tells != "" ? m.Tells : age + m.Position, true) + 12;
        float cw = (side - 2 - 32 - 16) / 2, dy = y; int k = 0; foreach (var (name, drop, s) in new[] { ("Individual Focus", Drop.Focus, m.Focus), ("IP Role", Drop.Role, m.Role), ("OOP Role", Drop.Oop, m.Oop), ("Intensity", Drop.Intensity, m.Intensity) }) { float cx = 16 + k % 2 * (cw + 16); y = dy + k++ / 2 * 58; T(t, cx, y, cw, name, 12, Soft); Choose(t, cx, y + 20, cw, m, drop, s, f); }
        // FM's own page had these behind "Actions" (after 0.49.0, owner 28 Dec 2026 22:02: "There's also nowhere to select trait training."). The caption says whether it is learned or unlearned
        y = dy + k / 2 * 58; string learns = TrainingRule.Learns(m); const float aw = 104; float fw = cw - aw - 10;
        T(t, 16, y, cw, learns == "" ? "Trait Training" : "Trait Training: " + learns, 12, Soft); string now = m.Trait != "" ? m.Trait : m.DetailIn ? "None" : "-"; TrainingPlan.Field(t, 16, y + 20, cw, 30, now, "tab:traits", l.Tab == "traits", m.Trait != "" ? Txt : Soft, Wide(now, 13) <= cw - 34 ? 13 : 12);
        T(t, 32 + cw, y, fw, "Weaker Foot", 12, Soft); Choose(t, 32 + cw, y + 20, fw, m, TrainingPlan.Act.Foot, Tells.Foot, m.Foot ? "In training" : m.DetailIn ? "Not trained" : "-", m.Foot);
        if (m.Src != null) t.Add(new Bx { X = 32 + cw + fw + 10, Y = y + 20, W = aw, H = 30, Act = new FmAct { On = m.Src, Text = "Actions", Key = m.Id + " ", Told = Tells.Actions, Groups = Actions_ } });
        y += 64; Hair(t, 16, y, side - 34); y += 10; T(t, 16, y, 104, "Training Rating", 12, Soft); Rating(t, 16, y + 30, m.Rating); float fx = 134;
        foreach (var (name, s) in new[] { ("Current Ability", m.Now), ("Potential Ability", m.Then) }) { T(t, fx, y, 104, name, 12, Soft); if (s.Known) t.Add(new Bx { X = fx, Y = y + 22, W = 72, H = 16, Stars = s }); else T(t, fx, y + 19, 90, "-", 13, Mute); fx += 114; }
        if (m.Happiness != "") fx = Fact(t, fx, y, "Happiness", TrainingPlan.Fitted(m.Happiness, side - fx - 120, 13)); if (!double.IsNaN(m.Condition) && fx < side - 100) Fact(t, fx, y, "Condition", $"{m.Condition:0}%", Scale.Band((int)m.Condition));
        y += 50; Hair(t, 16, y, side - 34); y += 10; bool report = l.Tab == "report", traits = l.Tab == "traits"; float tx = 16;
        foreach (var (name, key) in new[] { ("Attributes", ""), ("Coach Report", "report"), ("Traits", "traits") }) tx = RecruitDraw.Choice(t, tx, y, name, l.Tab == key, "tab:" + key);
        if (!report && !traits)
        {
            // which of the two roles the lit attributes are for (owner 1 Jan 2027: "the attributes relevant to the player's selected training role, adjustable between IP/OOP")
            tx += 10; int ip = t.Kids.Count; tx = RecruitDraw.Choice(t, tx, y, "IP", !l.Oop, "lit:ip"); int oop = t.Kids.Count; RecruitDraw.Choice(t, tx, y, "OOP", l.Oop, "lit:oop");
            foreach (var (at, role, name) in new[] { (ip, m.Role, "In Possession"), (oop, m.Oop, "Out of Possession") }) { t.Kids[at].TipTitle = name; t.Kids[at].Tip = new() { ("", role == "" ? "Lights the attributes of this role" : "Lights the attributes for " + role) }; }
            Legend(t, m, l.Oop, side - 18, y);
        }
        y += 38; if (report) Report(t, m, y, side, ph); else if (traits) Traits(t, l, m, y, side, ph); else Attributes(t, m, l.Oop, y, side, ph);
    }

    // The traits the player has with a way to unlearn each, those that would suit him with why, and every one FM lets him start on: all on the tab, without FM's menus (owner 1 Jan 2027: "Can we
    // make use of the empty space rather than the horrible actions pop up. I'd like a 'recommended traits' option."). What is recommended is our own reading (TraitRule), said where it is pointed at
    private static void Traits(Bx t, TrainLook l, TrainMan m, float y, float side, float ph)
    {
        l.Shown = m.Id; if (!m.DetailIn || !m.OffersIn) { T(t, 16, y + 6, side - 40, "Reading\u2026", 13, Mute); return; }
        const float rh = 29, gap = 20; float w = (side - 2 - 32 - gap) / 2, rx = 16 + w + gap; string learns = TrainingRule.Learns(m), role = m.Role;
        void Title(float x, float yy, string s) { t.Add(new Bx { X = x, Y = yy, W = w, H = 19, Text = s.ToUpperInvariant(), Size = 13.5f, Ink = Head, Narrow = true }); t.Add(new Bx { X = x, Y = yy + 22, W = w, H = 1, Fill = Edge }); }
        void Press(Bx r, float right, float mid, string s, string act, bool main = false) { float bw = Wide(s, 12.5f) + 20; RecruitDraw.Button(r, right - bw, mid - 12, bw, s, act, main: main, h: 24); }
        static bool Can(TrainTrait o) => !o.Idle && (o.Data is not NxgnItem i || i.Goes);
        void Now(Bx r, float right, float mid) { if (m.Stop != null) Press(r, right, mid, "Stop", "notrait:"); else T(r, right - 72, mid - 9.5f, 70, learns, 12.5f, Olr.GoodText, true, 1); }
        // FM gives nothing to choose from: its own list then, which says why
        if (m.Offers.Count == 0 && m.Drops.Count == 0) { Title(rx, y, "All traits"); T(t, rx, y + 32, w, m.Stop != null ? "One at a time: stop this one to train another" : "FM offers none to train now", 13, Mute); if (m.Stop == null) Choose(t, rx, y + 58, w, m, TrainingPlan.Act.Trait, Tells.Trait, "FM's own list", true); }
        // left: what would suit, then what is there
        var best = m.Offers.Where(o => o.Score > 0).OrderByDescending(o => o.Score).Take(4).ToList(); Title(16, y, role == "" ? "Recommended" : "Recommended for " + role); float yy = y + 27;
        t.Add(new Bx { X = 16, Y = y, W = w, H = 22, TipTitle = "Recommended", Tip = new() { ("", "Outlier's own reading of the role, the attributes and the traits already there") } });
        if (best.Count == 0) { T(t, 24, yy + 5, w - 16, "Nothing stands out for this role", 13, Mute); yy += rh; }
        foreach (var o in best)
        {
            bool on = o.Name == m.Trait; var r = t.Add(new Bx { X = 16, Y = yy, W = w, H = 43, Fill = on ? Olr.Picked : best.IndexOf(o) % 2 == 0 ? Bar : null }); T(r, 8, 2.5f, w - 74, o.Name, SizeFor(o.Name, w - 78), White, true); if (on && m.Stop != null) T(r, 8, 21.5f, w - 74, learns, 12, Olr.GoodText); else T(r, 8, 21.5f, w - 74, o.Why, 12, Soft);
            if (on) Now(r, w - 6, 21.5f); else if (Can(o)) Press(r, w - 6, 21.5f, "Train", "trait:" + o.Name, true); yy += 44;
        }
        yy += 14; Title(16, yy, "Current traits"); yy += 27; if (m.Traits.Count == 0 && m.Trait == "") T(t, 24, yy + 4, w - 16, "No traits yet", 13, Mute);
        var has = t.Add(new Bx { X = 16, Y = yy, W = w + 4, H = ph - 8 - yy, Scrolls = true, Sig = "traits had" }); int n = 0;
        foreach (string s in m.Trait == "" || m.Traits.Contains(m.Trait) || m.Offers.Exists(o => o.Name == m.Trait) ? m.Traits : m.Traits.Prepend(m.Trait)) { bool on = s == m.Trait; var r = has.Add(new Bx { X = 0, Y = n * rh, W = w, H = rh - 1, Fill = n++ % 2 == 0 ? Bar : null }); float tw = w - 8 - 78; T(r, 8, 4.5f, tw, s, SizeFor(s, tw - 4), Txt); if (on) Now(r, w - 6, 14); else if (m.Drops.GetValueOrDefault(s) is { Goes: true }) Press(r, w - 6, 14, "Unlearn", "untrait:" + s); }
        // right: all there are, by FM's groups
        var groups = m.Offers.Select(o => o.Group).Distinct().ToList(); if (groups.Count == 0) return; string open = groups.Contains(l.Traits) ? l.Traits : groups.FirstOrDefault() ?? ""; yy = y; Title(rx, yy, "All traits"); yy += 30; float gx = rx;
        foreach (string g in groups) { if (g == "") continue; float gw = Wide(g, 12.5f) + 22; if (gx + gw > rx + w && gx > rx) { gx = rx; yy += 31; } gx = RecruitDraw.Choice(t, gx, yy, g, g == open, "traits:" + g, h: 26); } yy += groups is [""] ? 0 : 34;
        if (m.Offers.Exists(o => o.Idle)) { T(t, rx + 8, yy, w - 8, "One at a time: stop this one to train another", 12.5f, Mute); yy += 24; }
        var list = t.Add(new Bx { X = rx, Y = yy, W = w + 4, H = ph - 8 - yy, Scrolls = true, Sig = "traits " + open }); int k = 0;
        foreach (var o in m.Offers.Where(o => o.Group == open)) { bool on = o.Name == m.Trait; var r = list.Add(new Bx { X = 0, Y = k * rh, W = w, H = rh - 1, Fill = on ? Olr.Picked : k % 2 == 0 ? Bar : null }); T(r, 8, 4.5f, w - 74, o.Name, SizeFor(o.Name, w - 78), Txt); if (on) Now(r, w - 6, 14); else if (Can(o)) Press(r, w - 6, 14, "Train", "trait:" + o.Name); k++; }
    }

    private static void Report(Bx t, TrainMan m, float y, float side, float ph)
    {
        if (m.Pros.Count + m.Cons.Count == 0) { T(t, 16, y + 6, side - 40, m.DetailIn ? "No coach report yet" : "Reading\u2026", 13, Mute); return; }
        foreach (var (name, all, good) in new[] { ("Pros", m.Pros, true), ("Cons", m.Cons, false) })
        {
            if (all.Count == 0) continue; T(t, 16, y, 200, name, Olr.SubSize, good ? Olr.GoodText : Olr.BadText, true); y += 25;
            foreach (string s in all) { float th = TrainingPlan.Lines(s, side - 66, 13) * 18.5f + 2; if (y + th > ph - 10) return; t.Add(new Bx { X = 18, Y = y + 6, W = 6, H = 6, Fill = good ? Olr.Good : Olr.Bad, Round = 3 }); t.Add(new Bx { X = 34, Y = y, W = side - 66, H = th, Text = s, Size = 13, Ink = Txt, Wrap = true }); y += th + 7; }
            y += 8;
        }
    }

    // What the marks on the attributes mean, as many as there are, from the right
    private static void Legend(Bx t, TrainMan m, bool oop, float right, float y)
    {
        void One(string s, Action<float> mark, string tells) { float w = Wide(s, 12) + 4; right -= w; T(t, right, y + 6, w, s, 12, Soft); right -= 16; mark(right); t.Add(new Bx { X = right, Y = y + 2, W = w + 16, H = 26, TipTitle = s, Tip = new() { ("", tells) } }); right -= 12; }
        var all = m.Attrs.SelectMany(a => a.All).ToList(); string role = (oop ? m.Oop : m.Role) is { Length: > 0 } r ? r : "the role trained for", ours = oop && m.OopOurs ? " (Outlier's own reading)" : "";
        if (all.Any(a => Focused(m, a))) One("Focus", x => t.Add(new Bx { X = x + 3, Y = y + 11, W = 6, H = 6, Fill = Olr.Accent, Round = 3 }), "Trained by the individual focus");
        if (all.Any(a => a.Prefers(oop))) One("Preferable", x => Marked(t, x, y + 7, 11, 14, false), "Preferable for " + role + ours);
        if (all.Any(a => a.Key(oop))) One("Key", x => Marked(t, x, y + 7, 11, 14, true), "Key for " + role + ours);
    }
    private static bool Focused(TrainMan m, TrainAttr a) => a.Mark == 3 || a.Oop == 3 || m.Trained.Contains(a.Name);
    private const uint KeyFill = Olr.Action, PrefersFill = Olr.Picked;
    private static Bx Marked(Bx p, float x, float y, float w, float h, bool key) { var r = p.Add(new Bx { X = x, Y = y, W = w, H = h, Fill = key ? KeyFill : PrefersFill }); r.Add(new Bx { W = key ? 3 : 2, H = h, Fill = key ? Olr.Accent : Olr.MainEdge }); return r; }

    // As on the player pop-up (owner, on 0.54.0: "Individual training screen attributes should use the same display as the player pop-up"; FM's template PlayerAttributesTooltipBlock, skin
    // screens.uss): Technical and Set Pieces | Mental | Physical, a goalkeeper's Goalkeeping | Mental | Physical and Technical, a thin line between the columns and under each heading, every other
    // row darker, what is key or preferable for the role lit with an edge at the left, and the figure as Preferences > Outlier has it. The arrow and the dot of the focus are this page's own
    private static void Attributes(Bx t, TrainMan m, bool oop, float y, float side, float ph)
    {
        var groups = m.Attrs.Where(a => a.All.Count > 0).ToList(); if (groups.Count == 0) { T(t, 16, y + 6, side - 40, m.DetailIn ? "FM gave no attributes" : "Reading\u2026", 13, Mute); return; }
        const float gap = 24, head = 27, more = 6; float cw = (float)Math.Floor((side - 2 - 32 - 2 * gap) / 3); var cols = new[] { new List<TrainAttrs>(), new List<TrainAttrs>(), new List<TrainAttrs>() };
        foreach (var g in groups.Take(3).Select((g, i) => (g, i))) cols[g.i].Add(g.g); foreach (var g in groups.Skip(3)) (g.Name switch { "Set Pieces" => cols[0], "Technical" => cols[2], _ => cols.OrderBy(c => c.Sum(q => q.All.Count)).First() }).Add(g);
        float room = ph - 2 - y - 10, rh = cols.Where(c => c.Count > 0).Min(c => (room - c.Count * head - (c.Count - 1) * more) / c.Sum(q => q.All.Count)); rh = Math.Clamp((float)Math.Floor(rh), 17, 27); float size = rh >= 19 ? 13 : 12, foot = y; bool box = Display.Numbers.Is("box");
        for (int c = 0; c < 3; c++)
        {
            float x = 16 + c * (cw + gap), yy = y; foreach (var g in cols[c])
            {
                if (yy > y) yy += more; t.Add(new Bx { X = x, Y = yy, W = cw, H = 19, Text = g.Name.ToUpperInvariant(), Size = 13.5f, Ink = Head, Narrow = true }); t.Add(new Bx { X = x, Y = yy + 22, W = cw, H = 1, Fill = Edge }); yy += head;
                for (int i = 0; i < g.All.Count; i++, yy += rh)
                {
                    var a = g.All[i]; var r = a.Key(oop) || a.Prefers(oop) ? Marked(t, x, yy, cw, rh - 1, a.Key(oop)) : t.Add(new Bx { X = x, Y = yy, W = cw, H = rh - 1, Fill = i % 2 == 0 ? Bar : null }); float ty = (float)Math.Floor((rh - 1 - Math.Ceiling(size * 1.4f)) / 2);
                    bool moved = a.Move != 0 && !double.IsNaN(a.Move), focus = Focused(m, a), known = !double.IsNaN(a.Value); float end = cw - 32, nx = 9;
                    if (moved) { end -= 13; Move(r, end, (rh - 1) / 2, a.Move > 0); } if (focus) { end -= 11; r.Add(new Bx { X = end + 1, Y = (float)Math.Floor((rh - 7) / 2), W = 6, H = 6, Fill = Olr.Accent, Round = 3 }); }
                    float fits = SizeFor(a.Name, end - nx - 4); T(r, nx, ty + (fits < size ? 1 : 0), end - nx - 2, a.Name, Math.Min(size, fits), Txt); uint ink = known ? Scale.Attr((float)a.Value) : Mute; string said = known ? a.Value.ToString("0", Inv) : "-";
                    if (box && known) { float bh = Math.Min(20, rh - 3); var b = r.Add(new Bx { X = cw - 30, Y = (float)Math.Floor((rh - 1 - bh) / 2), W = 26, H = bh, Fill = ink, Round = 4 }); T(b, 0, (float)Math.Floor((bh - 19) / 2), 26, said, 13, Olr.OnFill, true, 0); }
                    else T(r, cw - 34, (float)Math.Floor((rh - 1 - 20) / 2), 28, said, 14, ink, true, 1);
                }
            }
            foot = Math.Max(foot, yy);
        }
        for (int c = 1; c < 3; c++) t.Add(new Bx { X = 16 + c * (cw + gap) - gap / 2, Y = y, W = 1, H = foot - y, Fill = Olr.EdgeStrong });
    }

    // ---- Development -----------------------------------------------------------------------------------------------------------------------------------------------------------

    internal static uint LineInk(TrainMan m) { if (m.Line.Count < 2) return Olr.Mute; double d = m.Line[^1].Y - m.Line[0].Y; return Math.Abs(d) < 1e-6 ? Olr.Mute : d > 0 ? Olr.Good : Olr.Bad; }
    private static void Line(Bx p, float x, float y, float w, float h, TrainMan m, bool large)
    {
        if (m.Line.Count < 2) { T(p, x, y + h / 2 - 9.5f, w, m.ReportIn ? large ? "FM has no line for this player yet" : "-" : "", 13, Mute); return; }
        double x0 = m.Line.Min(q => q.X), x1 = m.Line.Max(q => q.X), y0 = m.Line.Min(q => q.Y), y1 = m.Line.Max(q => q.Y); float pad = large ? 12 : 5; bool flat = y1 - y0 < 1e-6; var xy = new float[m.Line.Count * 2];
        for (int i = 0; i < m.Line.Count; i++) { xy[2 * i] = pad + (float)((m.Line[i].X - x0) / Math.Max(1e-6, x1 - x0)) * (w - 2 * pad); xy[2 * i + 1] = flat ? h / 2 : h - pad - (float)((m.Line[i].Y - y0) / (y1 - y0)) * (h - 2 * pad); }
        uint ink = LineInk(m); p.Add(new Bx { X = x, Y = y, W = w, H = h, Sig = "line " + string.Join(",", xy.Select(v => v.ToString("0", Inv))) + ink, Draw = d =>
        {
            if (large) { for (int i = 0; i < 5; i++) d.Rect(0, i * (h - 1) / 4, w, 1, Line_, 0.07f); var under = new List<float>(xy) { xy[^2], h, xy[0], h }; d.Area(under.ToArray(), ink, 0.14f); }
            d.Path(xy, ink, 1, large ? 3 : 2); if (large) for (int i = 0; i < xy.Length; i += 2) d.Disc(xy[i], xy[i + 1], 3.5f, White, 1); else d.Disc(xy[^2], xy[^1], 2.6f, White, 1);
        } });
    }
    private const uint Line_ = Olr.Text;

    internal static Bx Development(TrainFacts f, TrainLook l, float w, float h)
    {
        var list = OfDevelopment; const float side = SideDev; bool alone = l.Cols.Alone(list); float lw = ListW(l, list, w), ph = h - 2 * Top; var page = new Bx { W = w, H = h }; var men = Men(f, l, list); var on = Chosen(men, l.Man); page.Pick = on == null ? "" : "man:" + on.Id;
        var t = page.Add(new Bx { Key = "people", X = Left, Y = Top, W = lw, H = ph, Fill = Tile, Edge = Edge, Round = 8 }); Band(t, lw - 2, HeadH); RecruitDraw.Head2(t, 16, 7.5f, "Development"); var c = Placed(l, list, w); float right = Columns_(t, l, list, c, lw, ph, Filters(t, lw - 2 - 12, f, l)) - 6;
        if (men.Count > 0 && men.All(m => m.ReportIn))
        {
            int up = men.Count(m => TrainingRule.Way(m) > 0), down = men.Count(m => TrainingRule.Way(m) < 0);
            foreach (var (n, s, way) in new[] { (down, "declined", -1), (men.Count - up - down, "no change", 0), (up, "improved", 1) }) { string q = $"{n} {s}"; float qw = Wide(q, 13) + 4; T(t, right - qw, 9, qw, q, 13, Txt); right -= qw; if (way != 0) { Move(t, right - 13, 19, way > 0); right -= 13; } right -= 18; }
        }
        // our reading and not a verdict of FM's: said where it is pointed at
        if (c.Find(q => q.C.Key == "works") is { C: not null } wk) t.Add(new Bx { X = wk.X, Y = HeadH, W = wk.W, H = HeadsH, TipTitle = "Focus Attributes", Tip = new() { ("Outlier's reading", "Not FM's"), ("Improving", "One the focus trains has gone up"), ("Declining", "One the focus trains has gone down"), ("No change yet", "None of them has changed") } });
        if (men.Count == 0) T(t, 16, HeadH + HeadsH + 16, 500, f.MenIn ? "No players here" : "Reading your players\u2026", 14, Mute);
        else Rows(t, "development " + l.Filter + l.Sort, HeadH + HeadsH, lw - 2, ph - 2 - HeadH - HeadsH, RowH, men, (m, r) => { Cells(f, m, r, c, list); return true; }, true, m => Says(f, m, c));
        if (on != null && !alone) Progress(page, f, l, on, w - Left - side, side, ph);
        if (ColMenu(l, list, c, w, h, lw, ph) is { } cols) page.Add(cols); else if (Menu(f, l, w, h, Left + lw - 2 - 12) is { } menu) page.Add(menu); return page;
    }

    private static void Progress(Bx page, TrainFacts f, TrainLook l, TrainMan m, float x, float side, float ph)
    {
        var t = page.Add(new Bx { Key = "one", X = x, Y = Top, W = side, H = ph, Fill = Tile, Edge = Edge, Round = 8, Clip = true }); float iw = side - 2 - 32, y = Top_(t, m, side, (double.IsNaN(m.Age) ? "" : $"{m.Age:0} years old, ") + m.Position, false);
        void Title(string s) { t.Add(new Bx { Y = y, W = side - 2, H = 34, Fill = Bar }); Hair(t, 0, y, side - 2, 0.12f); RecruitDraw.Head2(t, 16, y + 5.5f, s); }
        Title("Ability"); float sx = side - 2 - 16; foreach (var (s, name) in new[] { (m.Then, "potential"), (m.Now, "now") }) if (s.Known) { float nw = Wide(name, 12.5f) + 4; T(t, sx - nw, y + 8, nw, name, 12.5f, Soft); t.Add(new Bx { X = sx - nw - 78, Y = y + 9, W = 72, H = 16, Stars = s }); sx -= nw + 96; }
        y += 34 + 12; float gh = Math.Clamp(ph - 560, 130, 230); Line(t, 16, y, iw, gh, m, true); y += gh + 12;
        Title("Attribute Changes"); y += 34; int most = Math.Max(2, (int)((ph - y - 34 - 4 * 32 - 60) / 31));
        if (m.Changes.Count == 0) { T(t, 16, y + 8, iw, m.ReportIn ? "No change" : "Reading\u2026", 13, Mute); y += 36; }
        foreach (var c in m.Changes.Take(most))
        {
            T(t, 16, y + 6, 170, c.Name, 13.5f); Move(t, 196, y + 15.5f, c.Up); if (m.Trained.Contains(c.Name)) T(t, 214, y + 6, iw - 250, "Trained by the individual focus", 13, Soft);
            T(t, 16 + iw - 40, y + 6, 40, double.IsNaN(c.Value) ? "" : c.Value.ToString("0", Inv), 14, double.IsNaN(c.Value) ? Txt : Scale.Attr((float)c.Value), true, 1); y += 31; Hair(t, 16, y - 1, iw);
        }
        y += 6; Title("Training"); y += 34 + 2; string work = TrainingRule.Working(m);
        foreach (var (name, s, more) in new[] { ("Individual Focus", m.Focus == "" ? "-" : m.Focus, work), ("Role", m.Role == "" ? "-" : m.Role, ""), ("Mentoring", m.Mentor == "" ? "No group" : m.Mentor, "") })
        { T(t, 16, y + 6, 170, name, 13.5f, Soft); float vw = Wide(s, 13.5f) + 4; T(t, 196, y + 6, vw, s, 13.5f); if (more != "") T(t, 196 + vw + 10, y + 6, 160, more, 13.5f, TrainingRule.WorkInk(more)); y += 31; Hair(t, 16, y - 1, iw); }
        T(t, 16, y + 6, 170, "Training Rating", 13.5f, Soft); Rating(t, 196, y + 15.5f, m.Rating); y += 40; RecruitDraw.Button(t, 16, y, 150, "Change Focus", "focus:" + m.Id, h: 31); if (m.Src != null) RecruitDraw.Button(t, 176, y, 190, "Full Progress Report", "report:" + m.Id, h: 31);
    }
}
