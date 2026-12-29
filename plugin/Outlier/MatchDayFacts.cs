using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// For the build after 0.18 (owner 23 Dec 18:43, on 0.17, with twelve pictures: "These menus aren't outlier throughout & could each use an
// overhaul. We can do better!"; 19:10 he chose "Build all as drawn": Fm Skin/screens/matchday-overhaul/v1): what the match day pages say.
// MatchDayPlan says what goes where, MatchDay asks FM and shows it. No Unity or FM types here (tests: MatchDayTests.cs; pictures:
// tools/club-preview/MatchDays.cs).

// One of a match day squad
internal sealed class DayMan
{
    public Named P = new();
    public string Shirt = "";                  // the name on it
    public bool Knock;                         // Hurt, but he can play on
    public int No, Pos;                        // Pos: where he plays today (Spots), 0 on the bench
    public string Plays = "";                  // FM's words for it: "D (C)"
    public double Rating = double.NaN;         // his average this season
    public bool Live;                          // Rating is his mark in this match, not his average
    public bool Captain, Hurt; public string Injury = "";
    // for the team talk
    public readonly List<double> Last = new(); // his marks in the last five, the latest last; 0: he didn't play
    public int Weight; public string Standing = "";       // his place among the players: 0 none to speak of, 3 a team leader
    public double Mood = double.NaN;           // how happy he is with his playing time, -100 to 100
    public string Took = ""; public int TookLevel = -1; public bool Doubts;   // how he took it, FM's words and its number for them; Doubts: a word that is no more than uneasy where it is said (MeetRule)
    public bool Picked, Off; public int Row = -1;         // chosen to be spoken to alone; can't be; his row in FM's list
}

internal sealed class DaySide
{
    public HomeSide H = new();                 // team, colours, place, form, who is missing
    public uint? Back, Fore;                   // the shirt he wears today and what stands on it
    public readonly List<DayMan> Eleven = new(), Bench = new();
    public string Shape = "", Boss = "", Captain = "", Scorer = "", Best = "";
}

// Something to say, as FM offers it. Path: where it stands in FM's lists ("opt:2", "opt:0/1")
internal sealed class Say
{
    public string Text = "", Sub = "", Tag = "", Hint = "", Path = "";
    public bool Best, Off, Ticked, Menu, Head;
    public readonly List<Say> In = new();
}

internal sealed class Advice { public Named Who = new(); public string Text = "", Do = "", Row = "", Said = "";     // Said: beside the tick, where it is done
    public bool Can, Done; }
// An instruction against one of theirs, or why he is worth one
internal sealed class Against { public Named P = new(); public string Said = ""; public bool Set; }

internal sealed class DayFacts
{
    public DaySide Home = new(), Away = new(); public bool ForMatch;         // ForMatch: the opposition instructions are the match's, not the team's own list
    public bool OursHome, Known;               // Known: whose match it is and which side is ours
    public bool Settled;
    public string Score = "", Stage = ""; public bool Over;                    // at a break or after the match: how it stands, and whether that is the end
    public bool Picked;                        // the box: FM has said who is picked
    public string Time = "", Day = "", Ground = "", Sky = "";
    public Named League = new() { Kind = 2 };
    public Named Ref = new(); public string Yellows = "", Reds = "";
    public double Win = double.NaN, Draw = double.NaN, Lose = double.NaN;      // for the home side, of 100
    public readonly List<CompRow> Table = new(); public readonly List<CompZone> Zones = new();
    public readonly List<Game> Meetings = new(), Last = new(), Theirs = new();       // the newest first, from our side; Theirs: their last ones, from theirs
    public readonly List<Advice> Advice = new(); public int AdviceAt;
    public readonly List<Against> Against = new();
    // the talk and the interview
    public readonly List<Say> Says = new(), More = new();                      // More: "Hand over to", "Additional actions"
    public string MoreName = ""; public Say Out;                               // Out: what ends a meeting, on a button of its own (MeetRule.WayOut)
    public bool Acts => More.Count > 0 || Out != null && !Done;
    public bool Leave;                         // it is over, and what came of it has been there long enough to be read: the button in the middle that leaves (AwayRule.Reads)
    public readonly Named You = new();         // in an interview, beside what you said
    public bool Brisk, Fresh;                  // he answers quickly; he has just answered (QuickRule)
    public string Said = "";                   // what you chose, once you have
    public string[] Groups = Array.Empty<string>(); public int Group; public string GroupKey = DayRule.Everybody; public bool Alone, Done, Turning;       // who is spoken to (Group -1: nobody chosen yet; GroupKey: FM's own name of it); Alone: one by one; Done: nothing can be said any more; Turning: others were just chosen, and what can be said to them is still to come
    public bool[] Closed = Array.Empty<bool>();
    public string Open = "";                   // the menu standing open
    public Named Asker = new(); public string Paper = "", AskerSaid = "", Question = ""; public int AskerLevel = -1, Asked, Of;

    public uint? LeagueOne, LeagueTwo;          // the competition's own colours
    public string Title = "", Yes = "", No = "", Heading = "", Plan = "";       // the box before the match and Instant Result, FM's words; Plan: the match plan chosen, "" where there are none
    public BreakFacts Report;                  // from a break on: the match as the report just before had it
    public bool Room;                          // a press conference (PressRoomPlan.cs) or a talk with players (MeetingPlan.cs)
    public bool Meets;                          // a talk with players
    public bool Bare;                          // after a match nothing is known of: only what is asked, and the score
    public bool Ready = true;                  // enough has come for the panels to be filled; until then they stand empty in their places
    public readonly List<(string Asked, string Said)> Past = new();             // the questions already answered, and what you said
    public DaySide Us => OursHome ? Home : Away;
    public DaySide Them => OursHome ? Away : Home;
}

internal static class DayRule
{
    internal const string Everybody = "Squad";

    // What FM asks in the box before a match (TeamSelectionInfoDialog): whether to go on, with a yes and a no; to replace somebody who can't play, with "Ok"; or, where
    // the manager looks after the set pieces and has none yet, to set them up, with an "Ok" of another name (OpenWizard). Ours isn't shown before one of them is there:
    // it was, for the set pieces, with two buttons FM didn't have, and pressing one of them brought FM's box up instead (log of 0.48.0, and of 0.46.1 on).
    internal enum Asks { Wait, Goes, Gaps, Pieces, Else }
    internal static Asks Box(bool yes, bool ok, bool pieces, float since, bool expected) =>
        yes ? Asks.Goes : since <= (expected && ok ? 0.03f : 0.12f) ? Asks.Wait : ok ? Asks.Gaps : pieces ? Asks.Pieces : since > 0.6f ? Asks.Else : Asks.Wait;

    // When nothing can be said any more. For a team talk FM says "completed" as soon as the squad has been spoken to, and only then opens the talks to the defenders,
    // the midfielders, the attackers and single players; "finished" is the word for all of it (its TeamTalkBlock: a group's button is on for completed and not
    // finished). Taken for the end, "completed" left those lines dead in 0.24.0 (owner 24 Dec 2026: "Individual position team talks don't work.").
    internal static bool Over(bool talk, bool completed, bool finished) => finished || completed && !talk;
    // Which of FM's buttons stands for those who listen. FM lights none before one was pressed: then the squad listens while it can still be spoken to, and nobody
    // (-1) once it has been, until a group is chosen
    internal static int Listening(IReadOnlyList<string> keys, IReadOnlyList<bool> shut, int lit) => lit >= 0 ? lit : keys.Count > 0 && keys[0] == Everybody && !shut[0] ? 0 : -1;

    // FM's scale for happiness (its OverallHappinessDataCollection): the highest number each word stands for
    private static readonly (int Most, string Word)[] Moods = { (-81, "Devastated"), (-61, "Very unhappy"), (-41, "Unhappy"), (-21, "Slightly unhappy"), (19, "Content"), (39, "Slightly happy"), (59, "Happy"), (79, "Very happy"), (100, "Delighted") };
    internal static string Mood(double v) { if (double.IsNaN(v) || v < -100) return ""; foreach (var (most, word) in Moods) if (v <= most) return word; return Moods[^1].Word; }
    internal static uint MoodInk(double v) => double.IsNaN(v) ? Sheet.Mute : v <= -41 ? Sheet.Loss : v <= -21 ? Scale.Attributes.At(2) : v <= 19 ? Olr.Soft : v <= 39 ? Scale.Attributes.At(4) : v <= 59 ? Scale.Attributes.At(5) : Olr.Good;

    // How somebody took it: 1 well, -1 badly, -2 nervous, 0 nothing to say. FM has two scales: 0 to 8 from bad to good (3 to 5 nothing), and in
    // a match 0 to 22 (angry 0 to 3, nervous to 7, sad to 11, calm to 13, too sure of himself to 17, sure to 20, lifted 21 and 22).
    // The words tell which of the two it is; where they are of another language the numbers above 8 do.
    private static readonly string[] Lifted = { "motivated", "fired up", "confident", "assured", "convinced", "pleased", "happy", "happier", "delighted", "positive", "determined", "inspired", "relaxed", "encouraged", "enthusiastic", "gain confidence", "gained confidence", "interested", "focused", "eager", "listened passionately", "listened keenly" },
        Uneasy = { "anxious", "nervous", "apprehensive", "panicking", "complacent", "arrogant", "overconfident", "uninterested", "uncertain", "confused", "worried", "tense" },
        Low = { "angry", "furious", "frustrated", "agitated", "desperate", "despondent", "resigned", "pessimistic", "demotivated", "negative", "annoyed", "disappointed", "unhappy", "unhappier", "upset", "disinterested", "irritated", "lost confidence", "losing confidence", "lacking confidence", "lack of confidence", "low on confidence" },
        None = { "no reaction", "nothing specific", "normal", "calm", "neutral", "mixed" },
        Told = { "listened", "looked", "seemed", "appeared", "became" };
    internal static int Tone(string said, int level, bool match)
    {
        string s = (said ?? "").Trim().ToLowerInvariant();
        if (s is "" or "-") return 0;
        s = s.Replace('-', ' ');       // "Looked fired-up"
        // "unhappy" before "happy", "demotivated" before "motivated"
        foreach (string w in None) if (s.StartsWith(w)) return 0;
        foreach (string w in Low) if (s.Contains(w)) return -1;
        foreach (string w in Uneasy) if (s.Contains(w)) return -2;
        foreach (string w in Lifted) if (s.Contains(w)) return 1;
        if (level < 0) return 0;
        // a sentence ("Listened intently") says how a talk was taken, on the first scale also in a match; the second has a mood in a word ("Anxious")
        if (level > 8 || match && !Told.Any(w => s.StartsWith(w))) return level <= 3 ? -1 : level <= 7 ? -2 : level <= 11 ? -1 : level <= 13 ? 0 : level <= 17 ? -2 : 1;
        return level <= 2 ? -1 : level <= 5 ? 0 : 1;
    }

    // "3 positive, 1 mixed" of those in a list
    internal static string Sum(IEnumerable<DayMan> men, bool match = true)
    {
        int up = 0, uneasy = 0, low = 0;
        foreach (var m in men) switch (Tone(m.Took, m.TookLevel, match)) { case 1: up++; break; case -1: low++; break; case -2: uneasy++; break; }
        return string.Join(", ", new[] { up > 0 ? $"{up} positive" : "", uneasy > 0 ? $"{uneasy} mixed" : "", low > 0 ? $"{low} negative" : "" }.Where(s => s != ""));
    }

    // The same result time after time, from the newest: how many, and which
    internal static (int N, int Result) Run(IEnumerable<Game> games)
    {
        int n = 0, r = 2;
        foreach (var g in games) { if (g.Result is not (1 or 0 or -1)) break; if (n == 0) r = g.Result; else if (g.Result != r) break; n++; }
        return (n, r);
    }
    private static readonly string[] Numbers = { "", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten" };
    internal static string Count(int n) => n >= 0 && n < Numbers.Length ? Numbers[n] : n.ToString(Sheet.Inv);
    internal static string Meetings(IReadOnlyList<Game> games)
    {
        var (n, r) = Run(games);
        if (n < 2) return "";
        return r > 0 ? $"{n} wins in a row" : r < 0 ? $"{n} defeats in a row" : $"{n} draws in a row";
    }
    internal static string Lately(IReadOnlyList<int> form)
    {
        if (form.Count < 3) return "";
        int won = form.Count(r => r > 0), lost = form.Count(r => r < 0);
        string of = $"the last {form.Count}";
        return lost == 0 && won < form.Count ? $"Unbeaten in {of}" : $"Won {won} of {of}";
    }

    // FM gives a match that hasn't kicked off the score 0 - 0 (0.48.0): one counts once FM has its final result, or a goal has fallen
    internal static bool Began(bool final, double home, double away) => home >= 0 && away >= 0 && (final || home + away > 0);

    // The score as it was: the home side's first
    internal static string Score(Game g)
    {
        var p = (g.Score ?? "").Split(" - ");
        return p.Length != 2 ? g.Score ?? "" : g.Home || g.Neutral ? $"{p[0]} - {p[1]}" : $"{p[1]} - {p[0]}";
    }
    private static readonly string[] Months = { "", "Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec" };
    // "1 May 33"; of this season "18 Sep"
    internal static string When(string day, bool year = true) { var (y, m, d) = TransferPlan.DateOf(day); return y == 0 ? day ?? "" : year ? $"{d} {Months[m]} {y % 100:00}" : $"{d} {Months[m]}"; }

    // One of FM's four choices against somebody, by its number: FM's own word for marking and pressing is "Always" for both. (Marking and
    // pressing 1 never, 2 always; tackling 1 normal, 2 easy, 3 hard: OppoRule.Tag.) The foot in FM's words
    internal static string Order(int kind, int n, string word) => (kind, n) switch
    {
        (_, <= 0) => "", (0, 1) => "Don't mark tightly", (0, _) => "Mark tightly", (1, 1) => "Don't press", (1, _) => "Press", (2, 1) => "Tackle normally", (2, 2) => "Ease off tackles", (2, _) => "Tackle hard",
        _ => (word ?? "").Trim() is { Length: > 1 } w && w != "-" ? w.StartsWith("Show", StringComparison.OrdinalIgnoreCase) ? w : "Show onto " + char.ToLowerInvariant(w[0]) + w.Substring(1) : "",
    };

    // An instruction against somebody in a few words: FM's four choices, those left as they are left out
    private static readonly string[] Left = { "", "-", "none", "normal", "default", "not set", "no instruction", "no instructions", "standard", "balanced", "no" };
    internal static string Orders(IEnumerable<string> said)
    {
        var l = said.Select(s => (s ?? "").Trim()).Where(s => !Left.Contains(s.ToLowerInvariant())).Select((s, i) => i == 0 || s.Length < 2 || char.IsUpper(s[1]) ? s : char.ToLowerInvariant(s[0]) + s.Substring(1)).ToList();
        return string.Join(", ", l);
    }

    // "Reyna and Ghorbani", "Reyna, Ghorbani and 2 more"
    internal static string Names(IReadOnlyList<string> all, Func<string, bool> fits)
    {
        for (int n = all.Count; n >= 1; n--)
        {
            string s = n == all.Count ? n == 1 ? all[0] : string.Join(", ", all.Take(n - 1)) + " and " + all[n - 1] : string.Join(", ", all.Take(n)) + $" and {all.Count - n} more";
            if (fits(s)) return s;
        }
        return all.Count == 0 ? "" : $"{all.Count} players";
    }

    // Three parts of 100 that make 100, whatever FM's own rounding
    internal static int[] Parts(double win, double draw, double lose)
    {
        if (double.IsNaN(win) || double.IsNaN(draw) || double.IsNaN(lose) || win < 0 || draw < 0 || lose < 0) return null;
        double sum = win + draw + lose;
        if (sum <= 0) return null;
        int a = (int)Math.Round(win * 100 / sum), b = (int)Math.Round(draw * 100 / sum);
        return new[] { a, b, 100 - a - b };
    }
}
