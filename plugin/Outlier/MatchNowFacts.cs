using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// The match page (owner 23 Dec 2026 22:34 on 0.19: "This is awful. It lacks so much polish. The menu keeps flashing when playing the match.
// Players should show game analysis when clicked, and have a hover icon by their name. It doesn't fit the style of the rest of the skin at
// all?"; 23:09 he chose "Build all as drawn": Fm Skin/screens/matchday-overhaul/v2). What the page says: MatchNowPlan puts it in its places,
// MatchNow asks FM. No Unity or FM types here (tests: MatchNowTests.cs; pictures: tools/club-preview/MatchNows.cs).

// One of the 22, or one who has gone off
internal sealed class NowMan
{
    public Named P = new(); public string Shirt = ""; public int No, Pos, Rec = -1; public int? Lies; public bool Home;    // Rec: FM's number of the player; Lies: left (-1), middle or right (1) of those in his place, as the tactic has him
    public readonly double[] V = Enumerable.Repeat(double.NaN, NowRule.Count).ToArray();     // his figures (NowRule.Paths)
    public double Rating = double.NaN; public int Goals, Assists, On = -1, Off = -1;         // On, Off: the minute he came on or went off
    public bool Yellow, Red, Hurt, Marked, Came; public int Harm; public object Who;                  // Marked: Rating is FM's mark of the squad bar; Came: he came on, and nobody says when; Who: FM's own of the player
    public double Fit = double.NaN; public string Mood = "", Doing = "", Role = "", Plays = ""; public double RoleId = double.NaN; public int MoodLevel = -1;      // RoleId: FM's number of his role with the ball; Role: short, as FM's tables have it; Plays: all his positions, as FM writes them
    public readonly double[] Year = Enumerable.Repeat(double.NaN, 6).ToArray();               // before this match: from the start, goals, assists, best man, average, as a substitute
    // Harm: FM's level of an injury, 1 a knock he can play on with, 2 one he has to come off with, 0 while FM has only said that he is hurt
    public bool Knock => Hurt && Harm == 1; public string Harmed => NowRule.Harmed(Knock);
    public string Id => (Home ? "0:" : "1:") + No.ToString(Sheet.Inv);
    public string Says => Shirt != "" ? Shirt : OfferFigures.Surname(P.Name);
}

// A player on the passing map: how far up the pitch and how far across, 0 to 1, his team attacking to the right with its left at the top
internal sealed class NowNode { public Named P = new(); public int No; public float X, Y, Big = 1; public string Name = ""; }
internal sealed class NowNet
{
    public readonly List<NowNode> Men = new();
    public IReadOnlyList<IReadOnlyList<(int To, float Scale)>> From = Array.Empty<IReadOnlyList<(int, float)>>();
    public List<LastMatchPlan.Link> Links = new(); public (int A, int B)? Most;       // Most: the two who found each other most
}

// The maps of one phase of play, for each and for all together. None: FM has none to give
internal sealed class NowPhase { public Dictionary<int, float[]> Grids = new(); public float[] Lying; public int Round; public bool None; }
internal sealed class WideMap { public Dots Pic; public int[] Thirds; public int Round; public uint Ink; }

internal sealed class NowHeat
{
    // The same match, known from an earlier look at it
    public void From(NowHeat o)
    {
        if (Pic != null || o.Pic == null) return; (Pic, Right, Thirds, Across, Along, Round, Turned, Ink, None) = (o.Pic, o.Right, o.Thirds, o.Across, o.Along, o.Round, o.Turned, o.Ink, false);
        foreach (var (no, g) in o.Grids) Grids.TryAdd(no, g); foreach (var (no, q) in o.Pics) if (q != null) Pics.TryAdd(no, q);
        for (int i = 0; i < 3; i++) if (Phases[i].Round == 0) Phases[i] = o.Phases[i]; foreach (var (k, q) in o.Big) Big.TryAdd(k, q);
    }
    public Dots Pic, Right; public int[] Thirds; public bool None;                    // Thirds: of a hundred, from their own goal; None: FM has none to give; Right: the same with the attack to the right, whichever side it is
    public readonly Dictionary<int, float[]> Grids = new();                   // each player's own as FM gives it, by shirt number: for the page of one player
    public readonly Dictionary<int, Dots> Pics = new();                       // the same drawn, for those whose page was opened
    public readonly HashSet<int> Old = new();                                 // whose drawn one is of an earlier reading
    public int Across, Along, Round; public bool Turned; public uint Ink;
    // for a side's map opened large: the match, with the ball and without it; and what was drawn of them, by whom (0: the team) and by phase
    public readonly NowPhase[] Phases = { new(), new(), new() }; public readonly Dictionary<(int No, int Phase), WideMap> Big = new();
}

internal sealed class NowSide
{
    public Named Team = new(); public uint One = Olr.Second, Two = Olr.Well;     // the shirt he sees and what stands on it
    public readonly List<NowMan> Men = new(), Rest = new();                   // on the pitch; gone off and on the bench
    public NowNet Net; public readonly NowHeat Heat = new(); public ShotLog Log = new();      // Log: every shot by itself (MatchShots.cs)
    public readonly (int N, double Xg)[] Shots = new (int, double)[LastMatchPlan.Cells.Length]; public readonly bool[] Told = new bool[LastMatchPlan.Cells.Length];      // FM's thirteen places, in that order; Told: FM has answered for it
    public readonly double[] S = Enumerable.Repeat(double.NaN, NowRule.Stats.Length).ToArray();
    // FM's figure for the side. Its distance is in whole kilometres, the rest cut off (0.46.1, 27 Dec 2026: 52.0 beside a heat map whose players come to 52.7): what
    // the players ran together, where that is more
    public double Figure(int stat) => NowRule.Stats[stat].Path == "DistanceRan" && Ran is > 0 and var ran && !(S[stat] > ran) ? ran : S[stat];
    public double Ran => Men.Concat(Rest).Where(m => m.V[NowRule.Km] > 0).Sum(m => m.V[NowRule.Km]);
    public string Shape => NowRule.Shape(Men.Select(m => m.Pos));
    public string Short => Team.Brief != "" ? Team.Brief : Team.Name;
}

internal enum NowKind { Goal, Own, Pen, Missed, NoGoal, Yellow, Red, Hurt, Sub }
internal sealed class NowEvent { public int Minute; public bool Home; public NowKind Kind; public string Who = "", Other = "", Second = "", Assist = ""; }

internal sealed class NowRow { public Named Team = new(); public int Place, Move, Zone; public double Played = double.NaN, Won = double.NaN, Drawn = double.NaN, Lost = double.NaN, Diff = double.NaN, Points = double.NaN; public bool Ours; }
// another ground's. Final, Ahead: FM's HasFinalResult and IsFutureMatch
internal sealed class NowScore
{
    public Named Home = new(), Away = new(); public string Result = "", Time = ""; public bool Final, Ahead;
    public bool Waits => NowRule.ToCome(Final, Ahead);
    // Its score, or when it begins: FM gives a match that is still to come a result too, 0 - 0
    public string Shown => Waits ? Time != "" ? Time : "-" : Result.Replace(":", " - ").Replace("\u2013", "-") is var s && s.Contains(" - ") ? s : s.Replace("-", " - ");
}

// The live table between two of FM's own. FM works its table out afresh a good while after a goal (0.21.5: six minutes of the match, and not at all while it is
// paused), whoever asks; till then the two clubs of this match are put where the score has them. What FM's table already has of the match is read off the
// goal differences: Level is what they were before a goal had fallen, and FM's table counts the match as a draw from the start
internal static class NowTable
{
    internal static bool Scores(NowEvent e) => e.Kind is NowKind.Goal or NowKind.Own or NowKind.Pen;
    private static int Worth(int d) => d > 0 ? 3 : d == 0 ? 1 : 0;

    // rows: FM's, in their order, all of them. Those that change come back as rows of their own. Anything that doesn't add up: FM's table as it is
    internal static List<NowRow> Now(List<NowRow> rows, string home, string away, (double Home, double Away)? level, int goals, int against)
    {
        if (level is not { } was || rows.Find(r => r.Team.Name == home) is not { } h || rows.Find(r => r.Team.Name == away) is not { } a || ReferenceEquals(h, a)) return rows;
        double has = h.Diff - was.Home; int want = goals - against; if (double.IsNaN(has + a.Diff + h.Points + a.Points) || has != was.Away - a.Diff || has == want || Math.Abs(has) > 30) return rows;
        int d = (int)has; static double Is(double n, int then, int now, int of) => n + (Math.Sign(now) == of ? 1 : 0) - (Math.Sign(then) == of ? 1 : 0);
        NowRow New(NowRow r, int side) => new() { Won = Is(r.Won, side * d, side * want, 1), Drawn = Is(r.Drawn, d, want, 0), Lost = Is(r.Lost, side * d, side * want, -1), Team = r.Team, Ours = r.Ours, Played = r.Played, Place = r.Place, Move = r.Move, Zone = r.Zone, Diff = r.Diff + side * (want - d), Points = r.Points + Worth(side * want) - Worth(side * d) };
        var l = rows.Select(r => ReferenceEquals(r, h) ? New(r, 1) : ReferenceEquals(r, a) ? New(r, -1) : r).ToList();
        // the others stay in FM's order (what decides between two that are level is FM's to know); each of the two goes where its points and its goals put it
        foreach (var x in l.Where(r => r.Team == h.Team || r.Team == a.Team).OrderByDescending(r => r.Points).ToList())
        {
            int from = l.IndexOf(x), to = from; l.RemoveAt(from);
            bool Over(NowRow p, NowRow q) => p.Points > q.Points || p.Points == q.Points && p.Diff > q.Diff;
            while (to > 0 && Over(x, l[to - 1])) to--; while (to < l.Count && Over(l[to], x)) to++;
            l.Insert(to, x);
        }
        // the places keep their colours, whoever stands on them
        return l.Select((r, i) => r.Place == rows[i].Place && r.Zone == rows[i].Zone ? r : new NowRow { Team = r.Team, Ours = r.Ours, Played = r.Played, Won = r.Won, Drawn = r.Drawn, Lost = r.Lost, Diff = r.Diff, Points = r.Points, Place = rows[i].Place, Zone = rows[i].Zone, Move = Math.Sign(r.Place - rows[i].Place) }).ToList();
    }
}

internal sealed class NowFacts
{
    public readonly NowSide Home = new(), Away = new();
    public bool OursHome = true, Known;
    public int Minute = -1, Subs = -1, Stops = -1; public bool Extra;          // Subs, Stops: how many changes and stoppages you have left
    public float[] MomentumAt = Array.Empty<float>();                       // the minute each of them begins, and the last one's end; empty: five minutes each from kick-off
    public readonly List<float> Momentum = new();                             // for every five minutes, the home side's over 0
    public readonly List<NowEvent> Events = new();
    public readonly List<NowRow> Table = new(); public bool NoTable; public readonly List<NowScore> Scores = new();
    public bool TipCan, TipHas, TipBack, TipOn, TipSet;                               // the dugout: whether what is said can be done, and what stands round it
    public NowSide Of(bool home) => home ? Home : Away;

    // FM opens its page of a match anew after the break, and every figure of it is asked for again: until each has come, what was known before the break stands there
    // (0.23.0 began with empty tables and pitches: "Graphs are slow to load coming out of the dugout"). Called with the players already taken over (NowBook.Before)
    public void Before(NowFacts was)
    {
        for (int i = 0; i < 2; i++)
        {
            var s = Of(i == 0); var o = was.Of(i == 0); s.Net ??= o.Net; s.Heat.From(o.Heat); s.Log = o.Log;
            for (int k = 0; k < s.S.Length; k++) if (double.IsNaN(s.S[k])) s.S[k] = o.S[k];
            if (s.Shots.All(q => q.N == 0)) Array.Copy(o.Shots, s.Shots, s.Shots.Length);
            if (!s.Team.Is) { (s.Team.Raw, s.Team.Name, s.Team.Brief, s.Team.Ref, s.Team.Kind) = (o.Team.Raw, o.Team.Name, o.Team.Brief, o.Team.Ref, o.Team.Kind); (s.One, s.Two) = (o.One, o.Two); }
        }
        if (Momentum.Count == 0) { Momentum.AddRange(was.Momentum); MomentumAt = was.MomentumAt; }
        if (Table.Count == 0) Table.AddRange(was.Table); if (Scores.Count == 0) Scores.AddRange(was.Scores); if (Events.Count == 0) Events.AddRange(was.Events);
        if (Subs < 0) Subs = was.Subs; if (Stops < 0) Stops = was.Stops; Known |= Home.Men.Count > 0 && Away.Men.Count > 0;
    }
    public NowMan Man(string id) => Home.Men.Concat(Home.Rest).Concat(Away.Men).Concat(Away.Rest).FirstOrDefault(m => m.Id == id);
}

internal static class NowRule
{
    // a player's figures, as FM calls them
    internal const int Pass = 0, PassOf = 1, Key = 2, Xg = 3, Km = 4, Forward = 5, Lost = 6, Tackle = 7, TackleOf = 8, Cut = 9, Air = 10, AirOf = 11, Clear = 12, Press = 13, Foul = 14,
        Shot = 15, OnGoal = 16, Past = 17, Saves = 18, Faced = 19, Sprint = 20, OpenKey = 21, Known = 22, Xa = 22, Cross = 23, CrossOf = 24, Long = 25, LongOf = 26, Won = 27, Block = 28, Count = 29, Row = 5;       // Row: the page's own rows need this many of them; from Known on only while a table shows them (MatchGrid.Sets)
    internal static readonly string[] Paths = { "PassCompleted", "PassAttempts", "KeyPasses", "ExpectedGoals", "DistanceRan", "ProgressivePasses", "PossessionLost", "TackleCompleted", "TackleAttempts",
        "Interceptions", "HeaderCompleted", "HeaderAttempts", "Clearances", "PressuresCompleted", "FoulsMade", "TotalShots", "ShotsOnTarget", "DribblesMade", "TotalSaves", "ShotsFaced",
        "Sprints", "OpenPlayKeyPasses", "ExpectedAssists", "CrossesCompleted", "CrossAttempts", "LongPassesCompleted", "LongPassesAttempted", "PossessionWon", "ShotsBlockedDefending" };

    // the two teams' figures: as FM calls them, as the page does, how they are written ('g' goals, 'n' a number, 'p' of a hundred, 'k' kilometres)
    internal static readonly (string Path, string Name, char How)[] Stats = {
        ("ExpectedGoals", "Expected goals", 'g'), ("ShotsOnTarget", "On target", 'n'), ("TotalPossession", "Possession", 'p'), ("PassCompletionPercentage", "Pass completion", 'p'), ("Corners", "Corners", 'n'),
        ("TackleCompleted", "Tackles won", 'n'), ("HeaderCompleted", "Headers won", 'n'), ("FoulsMade", "Fouls", 'n'), ("DistanceRan", "Distance, km", 'k'),
        ("TotalShots", "Shots", 'n'), ("YellowCards", "Yellow cards", 'n') };

    internal static string Write(double v, char how) => double.IsNaN(v) ? "" : how switch { 'g' => v.ToString("0.00", Sheet.Inv), 'p' => v.ToString("0", Sheet.Inv) + "%", 'k' => v.ToString(v < 99.95 ? "0.0" : "0", Sheet.Inv), _ => v.ToString("0", Sheet.Inv) };

    // "D (C)" for "DC"
    internal static string Place(int mask)
    {
        string n = Spots.Name(mask);
        return n switch { "" or "GK" or "DM" => n, "ST" => "ST (C)", _ => $"{n[..^1]} ({n[^1]})" };
    }

    // "3-4-2-1": wing-backs beside three at the back stand with the midfield, beside two with the defence; "" unless all eleven are placed
    internal static string Shape(IEnumerable<int> masks)
    {
        var n = new int[7]; int all = 0;
        foreach (int m in masks) { int r = Spots.Line(m).Row; if (r is < 0 or > 6) return ""; n[r]++; all++; }
        if (all != 11) return "";
        n[n[1] >= 3 ? n[3] > 0 ? 3 : 4 : 1] += n[2]; n[2] = 0;
        return string.Join("-", n.Skip(1).Where(q => q > 0));
    }

    // FM's names for its thirteen places of shots, in the order of LastMatchPlan.Cells
    internal static string Cell(int i) => new[] { "LocationOutsideBoxLeftCornerFlag", "LocationPenaltyBoxLeftClose", "LocationPenaltyBoxLeftCorner", "LocationSixYardBox", "LocationPenaltyBoxNearSpot", "LocationPenaltyBoxRightClose", "LocationPenaltyBoxRightCorner",
        "LocationOutsideBoxRightCornerFlag", "LocationOutsideBoxWideLeft", "LocationOutsideBoxLeftCentral", "LocationOutsideBoxRightCentral", "LocationOutsideBoxWideRight", "LocationOutsideBoxFarFromGoal" }[i];

    // Words as they stand on one of FM's elements, without the marks for links and colours in them
    // A sentence of FM's with a name in it that can be pressed has the name's link in the middle: "\x01<link>\x02Thiago Helguera\x01 is ...". All of the
    // sentence without the links; what else reads such words (Fm.Text) takes the first name alone, which is why the advice of 0.20 said only whom it was about
    internal static string Linked(string s)
    {
        if (string.IsNullOrEmpty(s) || s.IndexOf('\x02') < 0) return s ?? "";
        var o = new System.Text.StringBuilder(s.Length); int at = 0;
        while (at < s.Length)
        {
            int from = s.IndexOf('\x01', at), mid = from < 0 ? -1 : s.IndexOf('\x02', from + 1); if (mid < 0) { o.Append(s, at, s.Length - at); break; }
            int to = s.IndexOf('\x01', mid + 1); if (to < 0) to = s.Length; o.Append(s, at, from - at).Append(s, mid + 1, to - mid - 1); at = to + 1;
        }
        return o.ToString().Replace("\x01", "").Replace("\x02", "");
    }

    // Whether the play has the screen. FM makes its page between highlights as it is first shown: until then, and on Full Match for the whole match, the running
    // clock says so (owner 28 Dec 2026, of 0.50: "Back on key highlights, not shown on full match.")
    internal static bool Beside(bool made, bool seen, string clock) => made ? !seen : (clock ?? "").Any(c => c is >= '1' and <= '9');
    // Where he stands among the eleven: line by line from the back, each from the right to the left, the wing-backs in one line with the defensive midfielders
    // (owner 29 Dec 2026, of 0.52: "These would typically be listed from right to left, defensive to offensive").
    // By the shirt's number only where FM tells no difference (owner 29 Dec 2026, of 0.50: "These positions seem out of order?": three centre-backs stood by their numbers)
    internal static int Stands(NowMan m) => Stands(m.Pos, m.Lies);
    internal static int Stands(int pos, int? lies)
    {
        var (row, side) = Spots.Line(pos); if (row < 0) return 999; int within = side != 0 ? 0 : (pos & Spots.LeftOf) != 0 ? -1 : (pos & Spots.RightOf) != 0 ? 1 : lies ?? 0; return (row is 2 or 3 ? 2 : row) * 10 + 5 - side * 3 - within;
    }
    // Which side of his place the tactic has him on, with the ball or without: that of the phase in which he is in the line he is shown in, else with it. null: not said
    internal static int? Lies(int pos, int with, int without)
    {
        int at = with != 0 && (without == 0 || Spots.Line(with).Row == Spots.Line(pos).Row || Spots.Line(without).Row != Spots.Line(pos).Row) ? with : without; if (at == 0) return null;
        int side = Spots.Line(at).Side; return side != 0 ? side : (at & Spots.LeftOf) != 0 ? -1 : (at & Spots.RightOf) != 0 ? 1 : 0;
    }
    // Whether a match has yet to begin, as FM's own row of the latest scores tells it (LatestScoreRow)
    internal static bool ToCome(bool final, bool ahead) => ahead && !final;
    internal static string Plain(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        if (s.IndexOf('\x02') >= 0) s = Linked(s);
        var o = new System.Text.StringBuilder(s.Length); bool tag = false;
        foreach (char c in s) { if (c == '<') tag = true; else if (c == '>' && tag) tag = false; else if (!tag) o.Append(c is '\n' or '\r' or '\t' ? ' ' : c); }
        return o.ToString().Trim();
    }
    // Whose words these are: said by one of the staff in just these words, else nobody
    internal static Named Whose(string tip, IEnumerable<(Named Who, string[] Words)> all) => Plain(tip) is not { Length: > 0 } s ? null : all.FirstOrDefault(t => t.Who.Is && t.Words.Any(w => Plain(w) == s)).Who;

    // An event of FM's dugout from the words on it: what is said ("Description", or "text" in somebody's speech bubble), what a press does ("verb_text" and the
    // "text" after it: "Apply", "Play with more patience"; or a score from another ground), and whether somebody says it
    internal static (string Says, string Does, bool By) Tip(IReadOnlyList<(string Name, string Text)> l)
    {
        string says = "", does = "", verb = null; bool by = false; var rest = new List<string>();
        foreach (var (name, s) in l)
        {
            if (name == "PersonIcon") by = true;
            else if (name == "verb_text") verb = s;
            else if (verb != null && does == "") does = verb.Equals("Apply", StringComparison.OrdinalIgnoreCase) || verb == "" ? s : $"{verb} {s}";
            else if (name is "Description" or "text" && s.Length > says.Length) says = s;
            else if (s != says) rest.Add(s);
        }
        string more = string.Join(" ", rest); if (says == "") return (more, does, by);
        return (says, does == "" ? more : does, by);
    }

    // FM's mark for a player: 6.9, or 69 or 690 where it is kept as a whole number
    internal static double Mark(double v) => double.IsNaN(v) || v <= 0 ? double.NaN : v > 100 ? v / 100 : v > 10 ? v / 10 : v;

    // What FM calls the incidents of a match (its MatchIncidentTypeDataCollection); null: not one to show
    internal static string Harmed(bool knock) => knock ? "Knock" : "Injured";
    internal static NowKind? Kind(int fm) => fm switch { 0 or 1 => NowKind.Goal, 2 => NowKind.Own, 3 => NowKind.Pen, 4 => NowKind.Missed, 5 or 14 or 15 => NowKind.Red, 6 => NowKind.Hurt, 38 => NowKind.Yellow, 41 => NowKind.NoGoal, _ => null };

    // "45+2'", "61", "61:20": the minute
    // One of ours still without a role FM has told us
    internal static bool Bare(NowSide us, IEnumerable<(int No, double Role)> told) => us.Men.Any(m => m.Role == "") && told.Any(q => RoleNames.Short(q.Role) != null && us.Men.Any(m => m.No == q.No && m.Role == ""));
    // Where the clock may stand when a match last seen in that minute goes on: the added time of a half is played before the next one begins at 45, 90 or 105
    internal static int Resumed(int last) => last switch { >= 120 => 120, >= 105 => 105, >= 90 => 90, >= 45 and < 60 => 45, _ => last };
    internal static int Minute(string s)
    {
        int n = 0, i = 0; s ??= "";
        while (i < s.Length && !char.IsDigit(s[i])) i++;
        if (i == s.Length) return -1;
        for (; i < s.Length && char.IsDigit(s[i]) && n < 1000; i++) n = n * 10 + s[i] - '0';
        return n;
    }

    // Changes of players from the minutes they came on and went off: one for one where that is plain
    internal static IEnumerable<NowEvent> Changes(NowSide s, bool home)
    {
        var all = s.Men.Concat(s.Rest).ToList();
        foreach (var at in all.Where(m => m.On > 0).GroupBy(m => m.On).OrderBy(g => g.Key))
        {
            var on = at.ToList(); var off = all.Where(m => m.Off == at.Key).ToList();
            if (off.Count == 0) off = all.Where(m => m.Off > 0 && Math.Abs(m.Off - at.Key) == 1 && !all.Any(q => q.On == m.Off)).ToList();      // one minute from FM, the other seen here
            yield return on.Count == 1 ? new NowEvent { Minute = at.Key, Home = home, Kind = NowKind.Sub, Who = on[0].Says, Other = off.Count == 1 ? off[0].Says : "" }
                : new NowEvent { Minute = at.Key, Home = home, Kind = NowKind.Sub, Who = $"{char.ToUpperInvariant(DayRule.Count(on.Count)[0])}{DayRule.Count(on.Count)[1..]} changes", Other = string.Join(", ", on.Select(m => m.Says)) };
        }
    }

    internal static string Said(NowEvent e) => e.Kind switch
    {
        NowKind.Sub when e.Who.EndsWith(" changes", StringComparison.Ordinal) || e.Other == "" => e.Who + (e.Who.EndsWith(" changes", StringComparison.Ordinal) ? "" : " on"),
        NowKind.Sub => $"{e.Who} on for {e.Other}", NowKind.Own => e.Who + ", own goal", NowKind.Pen => e.Who + ", penalty", NowKind.Missed => e.Who + " missed a penalty", NowKind.NoGoal => e.Who + ", no goal", NowKind.Hurt => e.Who + " injured", _ => e.Who
    };
    internal static string What(NowKind k) => k switch { NowKind.Goal => "Goal", NowKind.Own => "Own goal", NowKind.Pen => "Penalty scored", NowKind.Missed => "Penalty missed", NowKind.NoGoal => "Goal disallowed", NowKind.Yellow => "Yellow card", NowKind.Red => "Red card", NowKind.Hurt => "Injury", _ => "Change" };

    // how long the time line is: the half that is played, the match, or with extra time
    internal static int Length(int minute, bool extra, int bars) => extra || minute > 99 || bars > 21 ? 120 : minute > 47 || bars > 10 ? 90 : 45;

    // The minutes of FM's stretches of play from the number it gives with each: they needn't be five minutes each, nor stand at five times their place in the
    // list (added time, 0.21.2: a goal of 50' under a bar that later was another's). Each number is where its stretch begins, or where it ends if the first isn't 0.
    // Numbers that can't be minutes: five each
    internal static float[] Stretches(IReadOnlyList<int> at)
    {
        int n = at.Count; var e = new float[n + 1]; for (int i = 0; i <= n; i++) e[i] = i * 5; if (n < 2) return e;
        for (int i = 1; i < n; i++) if (at[i] <= at[i - 1] || at[i] - at[i - 1] > 20) return e; if (at[n - 1] < 3 * (n - 1) || at[n - 1] > 150 || at[0] < 0 || at[0] > 10) return e;
        if (at[0] <= 1) { for (int i = 1; i < n; i++) e[i] = at[i]; e[n] = at[n - 1] + (at[n - 1] - at[n - 2]); } else for (int i = 0; i < n; i++) e[i + 1] = at[i];
        return e;
    }
    // Where one begins (i = how many there are: where the last one ends)
    internal static float Begins(float[] at, int i) => i < at.Length ? at[i] : i * 5;

    // Who set a goal up. FM's list has a second man beside some of its events, and not in every one of them is he that: he counts only if FM gives him an assist. Where
    // a side has one goal and one man with one, he needn't be named to be known
    internal static void Assisted(IEnumerable<NowEvent> all, bool home, IEnumerable<NowMan> men)
    {
        var goals = all.Where(e => e.Home == home && e.Kind is (NowKind.Goal or NowKind.Pen)).ToList(); var by = men.Where(m => m.Assists > 0).ToList();
        foreach (var e in goals) e.Assist = e.Kind == NowKind.Goal && e.Second != "" && e.Second != e.Who && by.Exists(m => m.Says == e.Second) ? e.Second : "";
        if (goals.Count == 1 && goals[0].Kind == NowKind.Goal && by.Count == 1 && by[0].Says != goals[0].Who) goals[0].Assist = by[0].Says;
    }
    // Who has been on top of late, and since when; from FM's own momentum, five minutes at a time
    internal static string OnTop(IReadOnlyList<float> v, int minute, string home, string away, float[] at = null)
    {
        at ??= Array.Empty<float>(); int n = v.Count; while (n > 0 && minute >= 0 && Begins(at, n - 1) > minute) n--;
        // a stretch counts once it is over: after its first minute it said that a side was on top since that minute
        while (n > 0 && minute >= 0 && Begins(at, n) > minute) n--;
        while (n > 0 && Math.Abs(v[n - 1]) < 0.02f) n--;
        if (n == 0) return "";
        float last = v[n - 1] + (n > 1 ? v[n - 2] * 0.6f : 0);
        if (Math.Abs(last) < 0.08f) return "Neither side at the moment.";
        bool up = last > 0; int from = n;
        while (from > 0 && (up ? v[from - 1] : -v[from - 1]) > -0.06f) from--;
        if (from >= n) from = n - 1;
        while (from < n - 1 && (up ? v[from] : -v[from]) < 0.06f) from++;       // from its first five minutes that say so
        int m = (int)Begins(at, from);
        return $"{(up ? home : away)}, {(m == 0 ? "from the start" : m is 45 ? "since half time" : $"since the {Nth(m + 1)} minute")}.";
    }

    // The passing map: whether FM is to be asked (again) who stands there. there: it has a record of him; asked: when it was asked last, -1 never
    internal static bool AskWho(bool there, int no, float asked, float now) => there && no < 1 && (asked < 0 || now - asked > 5f);

    // Whether FM has put the men of its passing map where they belong: until it has laid the map out they lie on one spot, some or all of them. Nobody's average is the very
    // corner of the pitch, and no three have the same
    internal static bool Placed(List<NowNode> l)
    {
        const float same = 0.005f; bool End(float v) => v <= 0.001f || v >= 0.999f;
        foreach (var a in l) if (End(a.X) && End(a.Y) || l.Count(b => Math.Abs(a.X - b.X) < same && Math.Abs(a.Y - b.Y) < same) > 2) return false;
        return true;
    }

    // The men of a passing map laid out with their attack to the right: turned by quarters until the goalkeeper (his place in the list, -1 where
    // he isn't known) stands at the left end. Turning keeps left and right as they are. upright: FM's pitch stands, for a map without him
    internal static void Lie(List<NowNode> l, int keeper, bool upright)
    {
        static (float X, float Y) By(int q, float x, float y) => q switch { 1 => (1 - y, x), 2 => (1 - x, 1 - y), 3 => (y, 1 - x), _ => (x, y) };
        int best = upright ? 1 : 0;
        if (keeper >= 0)
        {
            float least = 9;
            foreach (int q in new[] { best, 0, 1, 2, 3 }) { var (x, y) = By(q, l[keeper].X, l[keeper].Y); float d = Math.Abs(x - 0.06f) + Math.Abs(y - 0.5f); if (d < least - 0.05f) { least = d; best = q; } }
        }
        foreach (var n in l) (n.X, n.Y) = By(best, n.X, n.Y);
    }

    // A name of two halves, the first as its letter: "O-Chamberlain". For a row where the whole of it has no room even at the smallest size
    // How often each of a side scored, by his name
    internal static Dictionary<string, int> Scorers(NowSide s) => s.Men.Concat(s.Rest).Where(m => m.Goals > 0 && m.P.Name != "").GroupBy(m => m.P.Name).ToDictionary(g => g.Key, g => g.Max(m => m.Goals));
    // scorers: all who scored in the match it is asked for. Others than those seen: it is another match, or the game was started since
    internal static int? Scored(Dictionary<string, int> seen, IReadOnlyCollection<string> scorers, string name) => seen.Count == scorers.Count && scorers.All(seen.ContainsKey) && seen.TryGetValue(name, out int n) ? n : null;
    internal static string Halved(string s) { int i = s.IndexOf('-'); return i > 1 && i < s.Length - 1 ? s[..1] + s[i..] : s; }
    internal static string Nth(int n) => n + ((n % 100) is 11 or 12 or 13 ? "th" : (n % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" });

    // FM's places for shots as the page shows them: the box left, middle and right (as they attack), outside it left and right, and from far out
    internal static (int N, double Xg)[] Zones((int N, double Xg)[] s)
    {
        (int, double) Of(params int[] at) => (at.Sum(i => s[i].N), at.Sum(i => s[i].Xg));
        return new[] { Of(1, 2), Of(3, 4), Of(5, 6), Of(0, 8, 9), Of(7, 10, 11), Of(12) };
    }

    // the pair that found each other most; and in words
    internal static (int A, int B)? Most(IReadOnlyList<IReadOnlyList<(int To, float Scale)>> from)
    {
        (int, int)? best = null; float most = 0;
        for (int i = 0; i < from.Count; i++) if (from[i] != null) foreach (var (to, s) in from[i]) if (to >= 0 && to < from.Count && to != i && s > most) { most = s; best = (i, to); }
        return best;
    }
    internal static string Pair(NowNet n)
    {
        if (n?.Most is not { } l) return "";
        string a = n.Men[l.A].Name, b = n.Men[l.B].Name;
        return a == "" || b == "" ? "" : $"{a} and {b}";
    }

    // How much of their time a team spent in each third of the pitch, from its own goal up (TeamHeatPlan.Sum: attack at the far end)
    // How much of one map lies elsewhere than on the other, 0 to 1
    internal static float Apart(float[] a, float[] b)
    {
        if (a == null || b == null || a.Length != b.Length) return 1; double x = a.Sum(v => (double)v), y = b.Sum(v => (double)v), d = 0; if (!(x > 0) || !(y > 0)) return 1;
        for (int i = 0; i < a.Length; i++) d += Math.Abs(a[i] / x - b[i] / y); return (float)(d / 2);
    }
    internal static int[] Thirds(TeamHeatPlan p)
    {
        if (p?.Sum == null || p.Players == 0) return null;
        var t = new double[3];
        for (int a = 0, i = 0; a < p.Across; a++) for (int l = 0; l < p.Along; l++, i++) t[Math.Min(2, l * 3 / p.Along)] += p.Sum[i];
        if (p.Turned) (t[0], t[2]) = (t[2], t[0]);
        double all = t.Sum();
        if (all <= 0) return null;
        int x = (int)Math.Round(t[0] * 100 / all), z = (int)Math.Round(t[2] * 100 / all);
        return new[] { x, 100 - x - z, z };
    }

    // Nine clubs of the live table: from the top while ours is there, else with ours in the middle
    internal static (int From, int To) Window(IReadOnlyList<NowRow> t, int rows)
    {
        if (t.Count <= rows) return (0, t.Count);
        int ours = -1; for (int i = 0; i < t.Count; i++) if (t[i].Ours) { ours = i; break; }
        int from = ours < rows ? 0 : Math.Min(ours - rows / 2, t.Count - rows);
        return (from, from + rows);
    }
}
