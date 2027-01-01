using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// What Staff's pages say (CrewPages.cs; the owner 1 Jan 2027, on 0.56: "Can this screen also be overhauled to better present the given information", "Give me an ability
// overview rather than contract, and also rebuild the other screens"): Overview, Coaching, Recruitment and Medical Team, All Staff. CrewRead reads it from FM, CrewPlan and
// CrewTeamPlan draw it. No Unity or FM types here (tests: CrewTests.cs).
internal static class Crew
{
    internal enum Tab { Overview, Coaching, Recruitment, Medical, All }
    // FM's names of its five tabs, as the parts under its row of tabs are called
    private static readonly string[] Parts = { "OverviewTab", "CoachingTeamTab", "RecruitmentTeamTab", "MedicalTeamTab", "AllStaffTab" };
    internal static Tab? TabOf(string part) { for (int i = 0; i < Parts.Length; i++) if (part.StartsWith(Parts[i], StringComparison.OrdinalIgnoreCase)) return (Tab)i; return null; }
    internal static int DeptOf(Tab t) => t is Tab.Coaching or Tab.Recruitment or Tab.Medical ? (int)t - 1 : -1;
    internal static readonly string[] Depts = { "Coaching", "Recruitment", "Medical" };

    // FM's attributes of the staff: what each is asked by, its name, and the few letters over a column or beside a name
    internal sealed record At(string Prop, string Name, string Short);
    internal static readonly At[] All =
    {
        new("AttackingAttribute", "Attacking", "Att"), new("DefendingAttribute", "Defending", "Def"), new("GoalkeepingCoachingAttribute", "Goalkeeping", "GK"), new("CoachingFitnessAttribute", "Fitness", "Fit"),
        new("PossessionAttribute", "Possession", "Pos"), new("SetPiecesAttribute", "Set pieces", "Set"), new("TacticalAttribute", "Tactical", "Tac"), new("TechnicalAttribute", "Technical", "Tec"), new("WorkingWithYoungsterAttribute", "Youngsters", "Yng"),
        new("AnalysingDataAttribute", "Analysing data", "Data"), new("JudgingPlayerAbilityAttribute", "Judging ability", "Ability"), new("JudgingPlayerPotentialAttribute", "Judging potential", "Potential"), new("JudgingStaffAbilityAttribute", "Judging staff", "Staff"), new("TacticalKnowledgeAttribute", "Tactical knowledge", "Tactical"),
        new("PhysiotherapyAttribute", "Physiotherapy", "Physio"), new("SportsScienceAttribute", "Sports science", "Sports sci"),
        new("AdaptabilityAttribute", "Adaptability", "Adapt"), new("AuthorityAttribute", "Authority", "Auth"), new("DeterminationAttribute", "Determination", "Deter"), new("MotivatingAttribute", "Motivating", "Motiv"), new("PeopleManagementAttribute", "People management", "People"), new("NegotiatingAttribute", "Negotiating", "Negot"),
    };
    internal static int Of(string prop) => Array.FindIndex(All, a => a.Prop == prop);
    // What FM calls them in its lists of a person's attributes, for which of them count for a job. In another language none is found, and none is lit
    internal static int Named(string name)
    {
        string s = (name ?? "").Trim().ToLowerInvariant();
        return s switch
        {
            "" => -1, "working with youngsters" or "youngsters" => 8, "judging player ability" => 10, "judging player potential" => 11, "judging staff ability" => 12, "people management" or "man management" => 20,
            "goalkeepers" => 2, _ when s.StartsWith("gk ") => 2, "attacking coaching" => 0, "defending coaching" => 1,
            _ => Array.FindIndex(All, a => a.Name.Equals(s, StringComparison.OrdinalIgnoreCase)),
        };
    }

    // The views of FM's own table, with the same columns
    internal static readonly string[] Views = { "Coaching", "Scouting", "Medical", "Mental", "Contract" };
    private static readonly int[][] Cols = { new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8 }, new[] { 9, 10, 11, 12, 13 }, new[] { 14, 15, 16, 19 }, new[] { 16, 17, 18, 19, 20, 13, 21 }, Array.Empty<int>() };
    internal const int Contract = 4;
    internal static int[] Columns(int view) => Cols[Math.Clamp(view, 0, Cols.Length - 1)];
    // What a department is measured in
    internal static readonly int[][] Areas = { Cols[0], new[] { 9, 10, 11, 12, 13 }, new[] { 14, 15 } };
    // What a department's people are looked at for, in the order their best is taken from
    internal static readonly int[][] Looks = { Cols[0], Cols[1], Cols[2] };

    internal const int NoLimit = 200;                              // more places than any club has: no limit
}

internal sealed class CrewMan
{
    public string Key = "", Job = "", Team = "", Age = "", Wage = "", Until = "", Type = "", Nation = "", Found = ""; public Named P = new(); public object Tag; public int Dept;
    public CrewJob In; public bool You;
    public double Fit = double.NaN;                                // FM's figure for how well their job suits them, as a part of 1
    public readonly double[] V = Enumerable.Repeat(double.NaN, Crew.All.Length).ToArray();
    public int Answers;                                            // of V
    public bool Has(int a) => V[a] >= 1;                           // 0: FM says they have none
    public bool Plain => !V.Any(v => v >= 1);
}

internal sealed class CrewJob
{
    public string Name = "", Type = ""; public int Count, Limit = int.MinValue; public readonly List<CrewMan> Now = new();
    public bool Limited => Limit is >= 0 and < Crew.NoLimit;
    public int Open => Limited ? Math.Max(0, Limit - Count) : 0;
    // "Coaches (Assistant, General, Goalkeeping, Fitness)": the job, and what is in it
    public string Title => Name.IndexOf(" (", StringComparison.Ordinal) is > 0 and var i ? Name.Substring(0, i) : Name;
    public string Sub => Name.IndexOf(" (", StringComparison.Ordinal) is > 0 and var i ? Name.Substring(i + 2).TrimEnd(')') : "";
    public bool Group => Limit > 1 || !Limited && Limit != int.MinValue || Count > 1;
}

internal sealed class CrewDept
{
    public string Name = "", Board = ""; public readonly List<CrewJob> Jobs = new(); public object Tag;      // Tag: FM's own record of it, for its buttons
    public IEnumerable<CrewMan> Men => Jobs.SelectMany(j => j.Now);
    public int Count => Jobs.Sum(j => j.Count);
    public int Places => Jobs.All(j => j.Limited) ? Jobs.Sum(j => j.Limit) : -1;
    public int Open => Jobs.Sum(j => j.Open);
}

internal sealed class CrewClub { public Named P = new() { Kind = 0 }; public bool Own; public double[] Fig = Array.Empty<double>(); }
// A department of every club in the league. Fig: for each of Crew.Areas the average of its best three
internal sealed class CrewLeague { public readonly List<CrewClub> Clubs = new(); }

internal sealed class CrewFacts
{
    public readonly List<CrewDept> Depts = new(); public readonly CrewLeague[] League = new CrewLeague[3];
    public readonly Dictionary<string, HashSet<int>> Needs = new();                // what counts for a job, by the person's own job
    public object Team, ClubRef; public bool Read;
    public string Range = "";                                                       // Staff search range, FM's word
    public double Lists = double.NaN, Listed = double.NaN;
    public readonly double[] Load = { double.NaN, double.NaN, double.NaN, double.NaN };      // coaches by workload: very heavy, heavy, average, light
    public double Mine = double.NaN, Theirs = double.NaN;                          // responsibilities
    public string Targets = "", Meetings = "", Reports = ""; public double Pending = double.NaN, In = double.NaN, Out = double.NaN;
    public IEnumerable<CrewMan> Men => Depts.SelectMany(d => d.Men);
    public IEnumerable<CrewJob> Jobs => Depts.SelectMany(d => d.Jobs);
}

// What is chosen on the pages
internal sealed class CrewLook
{
    public string Group = "", Man = "", Menu = "", Job = "", Team = "", Sort = ""; public bool Up; public int Seg = -1;
    public readonly int[] View = { -1, 0, 1, 2, -1 };                               // of each tab; -1: its own columns (All Staff)
    public readonly int[] Area = { -1, -1, -1 };                                    // what the clubs are ranked by; -1: the average of all
    public readonly HashSet<string> Ticked = new(); public int Turn;
    public Func<CrewMan, Bx> Card; public Func<CrewMan, bool> Bare; public StaffFacts About;      // About: of the chosen one
}

internal static class CrewRule
{
    // ---- people -----------------------------------------------------------------------------------------------------------------------------------

    internal static bool Counts(CrewFacts f, CrewMan m, int a) => f.Needs.TryGetValue(m.Job, out var n) && n.Contains(a);

    // What somebody is best at: what counts for their job first, and nothing of what doesn't below 10
    internal static List<int> Best(CrewFacts f, CrewMan m, int most)
    {
        if (m.Plain) return new();
        var all = Crew.Looks[m.Dept].Where(m.Has).OrderByDescending(a => Counts(f, m, a)).ThenByDescending(a => m.V[a]).ToList();
        return all.Where((a, i) => i == 0 || m.V[a] >= 10).Take(most).ToList();
    }

    internal static IEnumerable<CrewMan> ByFit(IEnumerable<CrewMan> men) => men.OrderByDescending(m => double.IsNaN(m.Fit) ? -1 : m.Fit);

    // The attributes a job's people are listed with: what counts for it first, then what else its department is looked at for
    internal static List<int> Cols(CrewFacts f, CrewJob j, int dept, int most)
    {
        var say = Crew.Looks[dept]; return say.OrderByDescending(a => j.Now.Count(m => Counts(f, m, a))).Take(most).ToList();
    }

    // The rows of a department's table: in FM's order of jobs, each open place after those who have the job; or by a column
    internal sealed record Row(CrewMan Man, CrewJob Open);
    internal static List<Row> Rows(CrewFacts f, CrewLook l, IEnumerable<CrewJob> jobs, bool open)
    {
        var rows = new List<Row>(); var js = jobs.ToList();
        foreach (var j in js)
        {
            foreach (var g in j.Now.GroupBy(m => m.Job)) foreach (var m in g) if (In(l, m)) rows.Add(new(m, null));
            if (open && l.Sort == "" && Free(l, j)) for (int i = 0; i < j.Open; i++) rows.Add(new(null, j));
        }
        if (l.Sort == "") return rows;
        rows = Sorted(f, l, rows.Select(r => r.Man)).Select(m => new Row(m, null)).ToList();
        if (open) foreach (var j in js) if (Free(l, j)) for (int i = 0; i < j.Open; i++) rows.Add(new(null, j));
        return rows;
    }
    // A heading: the best first, or from A to Z; pressed again the other way; a third time as it was. byFit: a list that stands by how well they suit their job until then
    internal static void Press(CrewLook l, string key, bool byFit)
    {
        if (l.Sort == key || byFit && key == "fit" && l.Sort == "") { if (!l.Up) { l.Up = true; l.Sort = key; } else { l.Up = false; l.Sort = ""; } } else { l.Sort = key; l.Up = false; }
    }
    private static bool Free(CrewLook l, CrewJob j) => l.Team == "" && (l.Job == "" || j.Title == l.Job || j.Now.Any(m => m.Job == l.Job));
    internal static bool In(CrewLook l, CrewMan m) => (l.Job == "" || m.Job == l.Job) && (l.Team == "" || m.Team == l.Team);

    internal static List<CrewMan> Sorted(CrewFacts f, CrewLook l, IEnumerable<CrewMan> men)
    {
        string s = l.Sort;
        IOrderedEnumerable<CrewMan> Num(Func<CrewMan, double> v) => l.Up ? men.OrderBy(m => double.IsNaN(v(m)) ? 1 : 0).ThenBy(v) : men.OrderBy(m => double.IsNaN(v(m)) ? 1 : 0).ThenByDescending(v);
        IOrderedEnumerable<CrewMan> Str(Func<CrewMan, string> v) => l.Up ? men.OrderByDescending(v, StringComparer.CurrentCultureIgnoreCase) : men.OrderBy(v, StringComparer.CurrentCultureIgnoreCase);
        if (s.StartsWith("a", StringComparison.Ordinal) && int.TryParse(s.Substring(1), out int a) && a >= 0 && a < Crew.All.Length) return Num(m => m.Has(a) ? m.V[a] : double.NaN).ToList();
        return (s switch
        {
            "name" => Str(m => RecruitRule.Last(m.P.Name)), "job" => Str(m => m.Job), "team" => Str(m => m.Team), "nation" => Str(m => m.Nation), "type" => Str(m => m.Type), "age" => Num(m => Figure(m.Age)), "wage" => Num(m => ContractPlan.ParseMoney(m.Wage).Value), "until" => Num(m => When(m.Until)),
            "best" => Num(m => Best(f, m, 1) is { Count: 1 } b ? m.V[b[0]] : double.NaN), _ => Num(m => m.Fit),
        }).ToList();
    }
    internal static double Figure(string s) => double.TryParse(s, System.Globalization.NumberStyles.Float, Sheet.Inv, out double v) ? v : double.NaN;

    // "June 2034", "30/6/2034", "Jun 2034": the year and the month as one number, NaN where there is no year
    private static readonly string[] Months = { "jan", "feb", "mar", "apr", "may", "jun", "jul", "aug", "sep", "oct", "nov", "dec" };
    internal static double When(string s)
    {
        var w = (s ?? "").Split(new[] { ' ', '/', '.', '-' }, StringSplitOptions.RemoveEmptyEntries); int year = 0, month = 0;
        for (int i = 0; i < w.Length; i++)
        {
            if (w[i].Length == 4 && int.TryParse(w[i], out int y)) { year = y; if (month == 0 && i > 0 && int.TryParse(w[i - 1], out int n) && n is > 0 and < 13) month = n; }
            else if (w[i].Length >= 3 && Array.IndexOf(Months, w[i].Substring(0, 3).ToLowerInvariant()) is >= 0 and var m) month = m + 1;
        }
        return year == 0 ? double.NaN : year * 12 + month;
    }

    // ---- the league ------------------------------------------------------------------------------------------------------------------------------------

    internal static double Average(IEnumerable<double> v) { var k = v.Where(x => !double.IsNaN(x)).ToList(); return k.Count == 0 ? double.NaN : k.Average(); }
    internal static double Figure(CrewClub c, int area) => area >= 0 && area < c.Fig.Length ? c.Fig[area] : Average(c.Fig);
    // A club's figure for one thing: the average of its best three at it
    internal static double Best3(IEnumerable<double> v) { var b = v.Where(x => x is >= 1 and <= 20).OrderByDescending(x => x).Take(3).ToList(); return b.Count == 0 ? double.NaN : b.Average(); }

    internal sealed record Standing(double Ours, int Place, int Of, double Median, List<(CrewClub Club, double V)> Clubs);
    internal static Standing Stands(CrewLeague g, int area)
    {
        if (g == null) return null; var all = g.Clubs.Select(c => (Club: c, V: Figure(c, area))).Where(c => !double.IsNaN(c.V)).OrderByDescending(c => c.V).ThenByDescending(c => c.Club.Own).ToList(); if (all.Count == 0) return null;
        var own = all.FirstOrDefault(c => c.Club.Own); var s = all.Select(c => c.V).ToList(); int n = s.Count; double mid = n % 2 == 1 ? s[n / 2] : (s[n / 2 - 1] + s[n / 2]) / 2;
        return new(own.Club == null ? double.NaN : own.V, own.Club == null ? 0 : 1 + all.Count(c => c.V > own.V + 1e-4), n, mid, all);
    }
    internal static CrewMan Top(CrewFacts f, int dept, int a) => dept < f.Depts.Count ? f.Depts[dept].Men.Where(m => m.Has(a)).OrderByDescending(m => m.V[a]).FirstOrDefault() : null;

    // ---- words ------------------------------------------------------------------------------------------------------------------------------------------

    // FM: "The board have no concerns about the size of the coaching team at the present time."
    internal static bool Calm(string s) => s.Contains("no concerns", StringComparison.OrdinalIgnoreCase);
    internal static string Brief(string s)
    {
        s = (s ?? "").Trim(); const string from = "The board have ", at = " at the present time";
        if (!s.StartsWith(from, StringComparison.Ordinal)) return s;
        s = s.Substring(from.Length); int i = s.IndexOf(at, StringComparison.Ordinal); if (i > 0) s = s.Remove(i, at.Length);
        return (char.ToUpperInvariant(s[0]) + s.Substring(1)).TrimEnd('.');
    }
    internal static string Board(CrewFacts f)
    {
        if (f.Depts.Count == 0 || f.Depts.All(d => d.Board == "")) return ""; if (f.Depts.All(d => d.Board == "" || Calm(d.Board))) return "No concerns in any department";
        return string.Join(". ", f.Depts.Where(d => d.Board != "" && !Calm(d.Board)).Select(d => d.Name + ": " + Brief(d.Board)));
    }
    internal static string Filled(int count, int places) => places < 0 ? $"{count} {(count == 1 ? "person" : "people")}" : $"{count} of {places} filled";
    internal static List<CrewJob> Openings(IEnumerable<CrewJob> jobs) => jobs.Where(j => j.Open > 0).ToList();

    // The chosen ones, as far as they are still there
    internal static void Settle(CrewFacts f, CrewLook l)
    {
        var keys = f.Men.Select(m => m.Key).ToHashSet(); l.Ticked.RemoveWhere(k => !keys.Contains(k)); if (!keys.Contains(l.Man)) l.Man = "";
        if (l.Group != "" && !f.Depts.Any(d => d.Jobs.Any(j => Key(d, j) == l.Group))) l.Group = "";
        if (l.Job != "" && !f.Men.Any(m => m.Job == l.Job)) l.Job = ""; if (l.Team != "" && !f.Men.Any(m => m.Team == l.Team)) l.Team = "";
    }
    internal static string Key(CrewDept d, CrewJob j) => d.Name + "/" + j.Name;
    internal static CrewMan Chosen(CrewFacts f, CrewLook l, List<CrewMan> shown = null) => (shown ??= Listed(f, l)).FirstOrDefault(m => m.Key == l.Man) ?? shown.FirstOrDefault();
    // All Staff: the best suited first until a column is pressed
    internal static List<CrewMan> Listed(CrewFacts f, CrewLook l) => Sorted(f, l, f.Men.Where(m => (l.Seg < 0 || m.Dept == l.Seg) && In(l, m)));

    // All that is on show, so that a reading with nothing new draws nothing
    internal static string Said(CrewFacts f)
    {
        var b = new System.Text.StringBuilder();
        foreach (var d in f.Depts) { b.Append(d.Name).Append('|').Append(d.Board).Append(d.Tag != null); foreach (var j in d.Jobs) { b.Append('\n').Append(j.Name).Append(j.Count).Append('/').Append(j.Limit); foreach (var m in j.Now) b.Append(';').Append(m.Key).Append(m.P.Name).Append(m.Job).Append(m.Team).Append(m.Age).Append(m.Wage).Append(m.Until).Append(m.Type).Append(m.Nation).Append(m.Fit.ToString("0.00", Sheet.Inv)).Append(string.Join(",", m.V.Select(v => v.ToString("0", Sheet.Inv)))); } }
        foreach (var (k, n) in f.Needs.OrderBy(n => n.Key)) b.Append(k).Append(string.Join(",", n.OrderBy(x => x)));
        foreach (var g in f.League) if (g != null) { foreach (var c in g.Clubs) b.Append(c.P.Name).Append(c.Own).Append(string.Join(",", c.Fig.Select(x => x.ToString("0.0", Sheet.Inv)))); }
        b.Append(f.Range).Append(f.Lists).Append(f.Listed).Append(string.Join(",", f.Load)).Append(f.Mine).Append(f.Theirs).Append(f.Targets).Append(f.Meetings).Append(f.Reports).Append(f.Pending).Append(f.In).Append(f.Out); return b.ToString();
    }
}
