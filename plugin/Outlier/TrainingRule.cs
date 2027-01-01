using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// What the Training pages work out for themselves (tests: TrainingTests.cs): which of FM's days make a week, what a session trains and its colour, what is sent to FM for a
// change and to take it back, and what is said about a player's focus. The figures are all FM's
internal static class TrainingRule
{
    // A role's name where even small letters leave it no room: the position in FM's own letters ("Splitting Outlet AM"), the whole of it under the mouse
    private static readonly (string, string)[] Letters = { ("Attacking Midfielder", "AM"), ("Defensive Midfielder", "DM"), ("Central Midfielder", "CM"), ("Wide Midfielder", "WM"), ("Centre Forward", "CF"), ("Centre-Back", "CB"), ("Wing-Back", "WB"), ("Full-Back", "FB"), ("Goalkeeper", "GK") };
    internal static string Shorter(string role) { foreach (var (s, l) in Letters) if (role.Length > s.Length && role.EndsWith(s, StringComparison.Ordinal)) return role.Substring(0, role.Length - s.Length) + l; return role; }
    // The plain ones have no such way to be told from their letters: "Attacking Mid"
    internal static string Role(string role, Func<string, bool> fits) { if (fits(role)) return role; string s = Shorter(role); if (fits(s)) return s; return s.EndsWith("Outlet Winger", StringComparison.Ordinal) ? s.Substring(0, s.Length - 5) : s.Replace("Midfielder", "Mid", StringComparison.Ordinal); }

    // ---- the names of schedules -----------------------------------------------------------------------------------------------------------------------------------------

    // FM names a schedule with its group before it ("Tactical Focus - In Possession"): where the group stands beside it, once is enough
    // The schedules there are more of than before, by group and name: what FM has loaded from a file (it says nothing of it). None while it isn't known what there was
    internal static List<(string Group, string Name)> Came(List<TrainPlans> before, List<TrainPlans> now)
    {
        var o = new List<(string, string)>(); if (before == null) return o; var had = new Dictionary<(string, string), int>();
        foreach (var g in before) foreach (var p in g.All) had[(g.Name, p.Name)] = had.GetValueOrDefault((g.Name, p.Name)) + 1;
        foreach (var g in now) foreach (var p in g.All) { var k = (g.Name, p.Name); int n = had.GetValueOrDefault(k); if (n > 0) had[k] = n - 1; else if (p.Name != "" && !o.Contains(k)) o.Add(k); }
        return o;
    }
    internal static string CameWords(List<(string Group, string Name)> came) => came.Count switch { 0 => "No schedule was added", 1 => "Added. Click it to use it this week", int n => $"{n} schedules added. Click one to use it this week" };

    internal static string Short(string name, string group)
    {
        name = (name ?? "").Trim(); group = (group ?? "").Trim(); if (group == "" || name.Length <= group.Length || !name.StartsWith(group, StringComparison.OrdinalIgnoreCase)) return name;
        string rest = name.Substring(group.Length), cut = rest.TrimStart(' ', '-', '\u2013', '\u2014', ':'); return cut == "" || cut == rest || cut.Length == rest.TrimStart().Length ? name : cut;
    }
    // A name on two lines, the first as long as has room; one long word stays whole
    internal static (string, string) Two(string name, Func<string, bool> fits)
    {
        var words = (name ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries); int n = Math.Min(1, words.Length); while (n < words.Length && fits(string.Join(" ", words.Take(n + 1)))) n++;
        return (string.Join(" ", words.Take(n)), string.Join(" ", words.Skip(n)));
    }

    // ---- the eight areas ------------------------------------------------------------------------------------------------------------------------------------------------

    // FM's eight areas of a tactic, by its name for the score, and the session that trains each (FM's session numbers 0 to 7; the names on the page are the sessions' own)
    private static readonly (string Key, string Name)[] Eight =
    {
        ("PassingStyle", "Passing Style"), ("BuildUpStrategy", "Build Up"), ("ChanceCreation", "Chance Creation"), ("InPossessionShape", "In Possession Shape"),
        ("PressingTrap", "Pressing Trap"), ("LineOfEngagement", "Line of Engagement"), ("PressingIntensity", "Pressing Intensity"), ("OutOfPossessionShape", "Out Of Possession Shape"),
    };
    // Where FM's scores stand in a tactic's effectiveness: everything but the score of the whole is a thing with a score of its own in it
    private const string Score = "OverallEffectiveness";
    internal static readonly string[] Scores = { Score, "TacticalUnderstanding." + Score, "PlayerAbility." + Score, "PlayerBuyIn." + Score, "NextMatchInformation." + Score };
    internal static string AreaNow(string key) => $"TacticalUnderstanding.{key}.{Score}";
    internal static List<TrainArea> Areas() => Eight.Select((e, i) => new TrainArea { Key = e.Key, Name = e.Name, Type = -1 }).ToList();
    private static string Plain(string s) => new((s ?? "").ToLowerInvariant().Where(char.IsLetter).ToArray());

    // Which session belongs to which area: by FM's names for both, never by their order alone. In another language the names aren't these; then no count is shown
    internal static void Match(List<TrainArea> areas, IEnumerable<TrainSession> all)
    {
        foreach (var s in all.Where(s => s.Type is >= 0 and <= 7))
            if (areas.Find(a => Plain(a.Name) == Plain(s.Name) || Plain(a.Key) == Plain(s.Name)) is { } a) { a.Type = s.Type; a.Name = s.Name; }
    }

    internal static int Blocks(double v) => double.IsNaN(v) ? 0 : (int)Math.Clamp(Math.Round(v), 0, 10);
    internal static string Of10(TrainScore s) => !s.Known ? "-" : !double.IsNaN(s.Lo) && Blocks(s.Lo) != Blocks(s.Hi) ? $"{Blocks(s.Lo)} to {Blocks(s.Hi)}/10" : $"{Blocks(s.Hi)}/10";

    // An area to work on: the weakest of the known ones, no more than three, and none that is as good as seven
    internal static HashSet<int> Weak(List<TrainArea> areas) => areas.Where(a => a.Now.Known && a.Type >= 0 && Blocks(a.Now.Hi) < 7).OrderBy(a => a.Now.Hi).Take(3).Where(a => a.Now.Hi < Average(areas) + 0.01).Select(a => a.Type).ToHashSet();
    private static double Average(List<TrainArea> areas) => areas.Where(a => a.Now.Known).Select(a => a.Now.Hi).DefaultIfEmpty(0).Average();

    internal static int Count(TrainWeek w, int type) => w == null || type < 0 ? 0 : w.Days.Sum(d => d.Slots.Count(s => s.Type == type && !s.Match));
    internal static string Sessions(int n, bool now) => n == 0 ? now ? "No session this week" : "No session that week" : n == 1 ? "1 session" : $"{n} sessions";

    // ---- sessions -------------------------------------------------------------------------------------------------------------------------------------------------------

    internal enum Kind { None, Tactics, Match, Football, Physical, Extra, Rest }
    // By FM's own table of sessions (its colours are by the same groups)
    internal static Kind KindOf(int type) => type switch
    {
        >= 0 and <= 7 => Kind.Tactics, >= 100 and <= 108 => Kind.Match, >= 200 and <= 244 => Kind.Football, 300 or 320 => Kind.Rest, > 300 and < 400 => Kind.Physical, 400 or 401 => Kind.Extra, _ => Kind.None,
    };
    internal static uint Colour(Kind k) => k switch { Kind.Tactics => Olr.Midfield, Kind.Match => Olr.Defence, Kind.Football => Olr.Keeper, Kind.Physical => Olr.Forward, Kind.Extra => Olr.Attacking, _ => Olr.EdgeStrong };
    internal static string Icon(int type) => "game-concepts-" + (type switch
    {
        0 or 1 or 2 or 3 or 100 or 101 or 102 or 201 or 203 or 220 or 221 or 222 or 223 or 230 or 231 or 232 or 237 => "in-possession_small",
        4 or 5 or 6 or 7 or 103 or 104 or 105 or 202 or (>= 224 and <= 227) or (>= 233 and <= 236) => "out-of-possession_small",
        106 or 107 or 108 or 243 or 244 => "training-set-pieces_small", 228 or 229 => "training-sessions-tactical_small", 300 or 320 => "training-rest_small",
        > 300 and < 400 => "training-physical_small", 402 => "abroad-plane_small", 200 or 400 or 401 => "miscellaneous", _ => "training-general_small",
    });

    // ---- the calendar ---------------------------------------------------------------------------------------------------------------------------------------------------

    internal const int Rows = 5;

    // FM gives a month's weeks and, on their own, its days in one row, seven to a week. Days that don't fill the weeks belong to no week for sure: then none
    internal static List<TrainWeek> Pair(List<TrainWeek> weeks, List<TrainDay> days)
    {
        if (weeks.Count == 0 || days.Count != weeks.Count * 7) return new();
        for (int i = 0; i < weeks.Count; i++) { weeks[i].Days = days.GetRange(i * 7, 7).ToArray(); if (weeks[i].Start.Year == 0) weeks[i].Start = weeks[i].Days[0].Date; }
        return weeks;
    }

    // Two months one after the other: a week that belongs to both stands once, as the first has it
    internal static List<TrainWeek> Join(IEnumerable<TrainWeek> a, IEnumerable<TrainWeek> b)
    {
        var seen = new HashSet<string>(); return a.Concat(b).Where(w => w.Start.Year > 0 && seen.Add(w.Key)).OrderBy(w => w.Key, StringComparer.Ordinal).ToList();
    }

    // The weeks the page shows: from the one with today on, or all of a month looked at
    internal static List<TrainWeek> Shown(List<TrainWeek> all, bool today) { int at = today ? all.FindIndex(w => w.Now) : 0; return all.Skip(Math.Max(0, at)).Take(today ? Rows : 6).ToList(); }

    // FM's sessions of a day to their places: by the number FM gives each, else in order; a match that has none goes in a free place, the middle first
    internal static TrainSlot[] Places(List<TrainSlot> all)
    {
        var o = new TrainSlot[3]; var rest = new List<TrainSlot>();
        foreach (var s in all) if (s.Index is >= 0 and <= 2 && o[s.Index] == null) o[s.Index] = s; else rest.Add(s);
        foreach (var s in rest) foreach (int i in s.Match ? new[] { 1, 0, 2 } : new[] { 0, 1, 2 }) if (o[i] == null) { o[i] = s; if (s.Index < 0) s.Index = i; break; }
        for (int i = 0; i < 3; i++) o[i] ??= new TrainSlot { Index = i };
        return o;
    }

    internal static TrainSlot Slot(List<TrainWeek> weeks, string at, out TrainDay day, out TrainWeek week)
    {
        day = null; week = null; var p = (at ?? "").Split(':'); if (p.Length != 2 || !int.TryParse(p[1], out int i) || i is < 0 or > 2) return null;
        foreach (var w in weeks) foreach (var d in w.Days) if (d.Key == p[0]) { day = d; week = w; return d.Slots[i]; }
        return null;
    }
    internal static bool Free(TrainDay d, TrainSlot s) => d != null && s != null && !d.Past && s.Edit && !s.Match && s.Type >= 0;

    // ---- a change ---------------------------------------------------------------------------------------------------------------------------------------------------------

    // One slot from one session to another; Was and To are FM's own numbers, the values with them are what FM is sent
    internal readonly record struct Change(string Day, int Slot, int Was, int To, string WasName, string ToName);

    internal static List<Change> Put(List<TrainWeek> weeks, string at, int type, string name) =>
        Slot(weeks, at, out var d, out _) is { } s && Free(d, s) && s.Type != type ? new() { new(d.Key, s.Index, s.Type, type, s.Name, name) } : new();

    // A session dragged on another day's place; a whole day on another day, each session to its own place. What FM keeps to itself (a match, travel) stays
    internal static List<Change> Copy(List<TrainWeek> weeks, string from, string to)
    {
        if (from == to) return new();
        if (from.Contains(':')) return Slot(weeks, from, out _, out _) is { Match: false, Type: >= 0 } s && Offered(s.Type) ? Put(weeks, to, s.Type, s.Name) : new();
        var a = Day(weeks, from); var b = Day(weeks, to); var o = new List<Change>();
        if (a == null || b == null) return o;
        for (int i = 0; i < 3; i++) if (!a.Slots[i].Match && a.Slots[i].Type >= 0 && Offered(a.Slots[i].Type)) o.AddRange(Put(weeks, $"{to}:{i}", a.Slots[i].Type, a.Slots[i].Name));
        return o;
    }
    internal static TrainDay Day(List<TrainWeek> weeks, string key) => weeks.SelectMany(w => w.Days).FirstOrDefault(d => d.Key == key);
    // Travel and matches come with the fixtures: never the player's to give
    internal static bool Offered(int type) => type is >= 0 and < 400 or 400 or 401;

    // A match FM hasn't said the other side of: no session of training, and not the travel to one
    internal static bool Awaited(TrainSlot s) => !s.Match && s.No != null && !Offered(s.Type) && s.Type != 402;

    internal static List<Change> Back(List<Change> c) => c.Select(x => new Change(x.Day, x.Slot, x.To, x.Was, x.ToName, x.WasName)).ToList();

    // What a week's new schedule changed, for taking it back
    internal static Dictionary<string, (int Type, string Name)> Shot(TrainWeek w) => w.Days.SelectMany(d => d.Slots.Where(s => !s.Match && s.Type >= 0).Select(s => ($"{d.Key}:{s.Index}", (s.Type, s.Name)))).ToDictionary(x => x.Item1, x => x.Item2);
    internal static List<Change> Since(Dictionary<string, (int Type, string Name)> was, TrainWeek now)
    {
        var o = new List<Change>();
        foreach (var d in now.Days) foreach (var s in d.Slots)
            if (Free(d, s) && was.TryGetValue($"{d.Key}:{s.Index}", out var x) && x.Type != s.Type && Offered(x.Type)) o.Add(new(d.Key, s.Index, x.Type, s.Type, x.Name, s.Name));
        return o;
    }

    // On the page at once, before FM has answered
    internal static void Guess(List<TrainWeek> weeks, List<Change> c) { foreach (var x in c) if (Slot(weeks, $"{x.Day}:{x.Slot}", out _, out _) is { } s) { s.Type = x.To; s.Name = x.ToName; s.Of = null; } }
    // Whether FM has done all of it
    internal static bool Done(List<TrainWeek> weeks, List<Change> c) => c.All(x => Slot(weeks, $"{x.Day}:{x.Slot}", out _, out _) is { } s && s.Type == x.To);

    // "Sat 22 Aug"
    internal static string When(TrainDay d) { try { var t = new DateTime(d.Date.Year, d.Date.Month, d.Date.Day); return $"{t.DayOfWeek.ToString().Substring(0, 3)} {t.Day} {TrainingPlan.Short[t.Month - 1]}"; } catch { return ""; } }

    internal static string Says(List<Change> c) => c.Count == 0 ? "" : string.Join(", ", c.Take(4).Select(x => $"{x.Day} {x.Slot + 1}: {x.WasName} ({x.Was}) to {x.ToName} ({x.To})")) + (c.Count > 4 ? $" and {c.Count - 4} more" : "");

    // ---- players ----------------------------------------------------------------------------------------------------------------------------------------------------------

    // Our reading, and said so on the page: whether what the individual focus trains has gone up in the time looked at. "" where there is no focus, or nothing is known
    internal static string Working(TrainMan m)
    {
        if (m.Trained.Count == 0 || !m.ReportIn) return "";
        bool up = m.Changes.Any(c => c.Up && m.Trained.Contains(c.Name)), down = m.Changes.Any(c => !c.Up && m.Trained.Contains(c.Name));
        return up && !down ? "Improving" : up ? "Mixed" : down ? "Declining" : m.Report ? "No change yet" : "";
    }
    internal static uint WorkInk(string s) => s switch { "Improving" => Olr.GoodText, "Declining" => Olr.BadText, "Mixed" or "No change yet" => Olr.Amber, _ => Olr.Mute };

    // How a player has gone: by the changes of attributes FM lists. 1 up, -1 down, 0 neither or as many
    internal static int Way(TrainMan m) => Math.Sign(m.Changes.Count(c => c.Up) - m.Changes.Count(c => !c.Up));

    internal static List<TrainMan> Sorted(IEnumerable<TrainMan> all, string by) => by switch
    {
        "name" => all.OrderBy(m => m.P.Name, StringComparer.CurrentCulture).ToList(),
        "rating" => all.OrderByDescending(m => double.IsNaN(m.Rating) ? -1 : m.Rating).ToList(),
        "age" => all.OrderBy(m => double.IsNaN(m.Age) ? 99 : m.Age).ToList(),
        "condition" => all.OrderBy(m => double.IsNaN(m.Condition) ? 999 : m.Condition).ToList(),
        "change" => all.OrderByDescending(m => m.Changes.Count(c => c.Up) - m.Changes.Count(c => !c.Up)).ToList(),
        _ => all.ToList(),
    };
    // How far a list goes down for one of its rows to stand in the middle of what is seen of it
    internal static float Into(int row, int rows, float rowH, float h) => row < 0 ? 0 : Math.Clamp(row * rowH - (h - rowH) / 2, 0, Math.Max(0, rows * rowH - h));
    // What is done with the trait in training: one the player has can only be unlearned
    internal static string Learns(TrainMan m) => m.Trait == "" ? "" : m.Traits.Contains(m.Trait) ? "Unlearning" : "Learning";

    internal static readonly (string Key, string Name)[] Lines = { ("", "All players"), ("GK", "Goalkeepers"), ("D", "Defenders"), ("M", "Midfielders"), ("ST", "Forwards") };
    // FM's position: "D (RC), DM". A forward is an ST; an attacking midfielder counts as a midfielder
    internal static bool In(TrainMan m, string line) => line switch { "" => true, "GK" => m.Position.StartsWith("GK"), "D" => m.Position.StartsWith("D ") || m.Position.StartsWith("D/") || m.Position.StartsWith("WB"), "ST" => m.Position.StartsWith("ST"), _ => !In(m, "GK") && !In(m, "D") && !In(m, "ST") };

    // ---- mentoring, coaches -------------------------------------------------------------------------------------------------------------------------------------------------

    internal static string Pull(int k) => k switch { 0 => "None", 1 => "Light", 2 => "Average", 3 => "Significant", _ => "" };
    internal static uint PullInk(int k) => k switch { 1 => Olr.Accent, 2 => Olr.Gold, 3 => Olr.Good, _ => Olr.Rule };

    // FM's nine categories, by its name for each, in the order of its own page
    internal static readonly (string Key, string Name)[] CoachAreas =
    {
        ("AttackingTactical", "Attacking Tactical"), ("AttackingTechnical", "Attacking Technical"), ("DefendingTactical", "Defending Tactical"), ("DefendingTechnical", "Defending Technical"),
        ("PossessionTactical", "Possession Tactical"), ("PossessionTechnical", "Possession Technical"), ("Fitness", "Fitness"), ("Goalkeeping", "Goalkeeping"), ("SetPieces", "Set Pieces"),
    };
    internal static TrainCell[] Cells() => CoachAreas.Select(_ => new TrainCell()).ToArray();

    // FM's six steps of an injury risk: its number up to and with each limit
    private static readonly (double To, string Name)[] Risks = { (0, "None"), (94, "Low"), (149, "Normal"), (249, "Increased"), (349, "High"), (double.MaxValue, "Very High") };
    internal static string Risk(double n) => double.IsNaN(n) || n < 0 ? "" : Risks.First(r => n <= r.To).Name;

    internal static readonly string[] Conditions = { "Very poor", "Poor", "Fair", "Good", "Excellent" };
    internal static string Level(int no) => no switch { 0 => "No pitch or gym work", 1 => "Half", 2 => "Normal", 3 => "Double", _ => "" };
}
