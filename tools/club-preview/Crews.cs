using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// Staff's five pages as they are drawn (CrewPlan, CrewTeamPlan), with people made up here: a large club's staff, a small one's without attributes yet, many more than fit, and FM not having answered.
internal static class Crews
{
    private static readonly string[] First = "Tomas Erik Marta Luis Anders Pavel Ines Jonas Ruud Sanne Hakan Nils Bram Pieter Oskar Lotte Mikel Davor".Split(' '), Last = "Verhoeven Lindqvist Okafor Marchetti Dufresne Kowalczyk Baines Hoekstra Vermeer Sandoval Brandt Keizer Moreau Petrov Aaltonen Drost Silva Jansen Overschelde-Smith".Split(' ');
    private static readonly string[] Ages = { "44", "51", "38", "62", "33" };
    private static readonly Dictionary<string, int[]> Key = new() { ["Manager"] = new[] { 0, 1, 4, 6, 7 }, ["Assistant Manager"] = new[] { 0, 1, 4, 6, 7 }, ["Coach"] = new[] { 0, 1, 4, 6, 7 }, ["Goalkeeping Coach"] = new[] { 2 }, ["Fitness Coach"] = new[] { 3 }, ["Set Piece Coach"] = new[] { 5 }, ["Head of Youth Development"] = new[] { 8 }, ["Head Performance Analyst"] = new[] { 6 }, ["Performance Analyst"] = new[] { 6 },
        ["Scout"] = new[] { 10, 11 }, ["Chief Scout"] = new[] { 10, 11 }, ["Recruitment Analyst"] = new[] { 9 }, ["Director of Football"] = new[] { 10, 11, 12 }, ["Technical Director"] = new[] { 12 }, ["Loan Manager"] = new[] { 10 }, ["Head Physio"] = new[] { 14 }, ["Physio"] = new[] { 14 }, ["Sports Scientist"] = new[] { 15 }, ["Head of Sports Science"] = new[] { 15 } };
    [ThreadStatic] private static Random _r; [ThreadStatic] private static int _n;       // each thread its own: tests draw the pages side by side

    private static CrewMan One(int dept, string job, bool known, bool you)
    {
        int n = _n++; string name = you ? "Alex Example" : First[n * 7 % 18] + " " + Last[(n * 5 + 3) % 19]; var m = new CrewMan { Key = "9/" + n, Job = job, Dept = dept, You = you, Tag = "x", P = new Named { Name = name, Raw = name, Ref = "staff" }, Team = n % 7 == 5 ? "Under 21s" : n % 11 == 8 ? "Under 19s" : "First Team", Age = Ages[n % 5], Wage = $"\u00a3{2 + n * 7 % 13}.{n % 10}K p/w", Until = $"{(n % 2 == 0 ? "June" : "December")} {2034 + n % 3}", Type = "Full Time", Nation = n % 3 == 0 ? "Dutch" : "German" };
        if (!known) return m; m.Answers = Crew.All.Length; for (int i = 0; i < m.V.Length; i++) m.V[i] = 0; if (job is "Chief Doctor" or "Doctor") return m;
        for (int i = 0; i < m.V.Length; i++) { bool key = Key.TryGetValue(job, out var k) && k.Contains(i); m.V[i] = key ? _r.Next(13, 21) : i >= 14 && i < 16 && dept != 2 ? _r.Next(1, 6) : _r.Next(3, 18); }
        m.Fit = Math.Clamp((Key.TryGetValue(job, out var q) ? q.Average(i => m.V[i]) : 10) / 20 - _r.NextDouble() * 0.1, 0.1, 1); return m;
    }
    private static CrewDept Dept(int at, bool known, params (string Name, int Count, int Limit, string[] Jobs)[] jobs)
    {
        var d = new CrewDept { Name = Crew.Depts[at], Tag = "x", Board = $"The board have no concerns about the size of the {Crew.Depts[at].ToLowerInvariant()} team at the present time." };
        foreach (var (name, count, limit, kinds) in jobs) { var j = new CrewJob { Name = name, Count = count, Limit = limit }; for (int i = 0; i < count; i++) j.Now.Add(One(at, kinds == null ? name : kinds[i * kinds.Length / count], known, name == "Manager")); foreach (var m in j.Now) m.In = j; d.Jobs.Add(j); } return d;
    }
    internal static CrewFacts Club(bool known = true, int more = 0, bool full = false)
    {
        _r = new Random(7); _n = 0; var f = new CrewFacts { Read = true, Team = "x", Range = "Worldwide", Lists = 1, Listed = 9, Mine = 45, Theirs = 73, Targets = "Monthly", Meetings = "Every two weeks", Reports = "Weekly", Pending = 0, In = 2, Out = 1 }; f.Load[0] = 0; f.Load[1] = 0; f.Load[2] = 1; f.Load[3] = 8;
        string[] coach = { "Assistant Manager", "Coach", "Coach", "Coach", "Goalkeeping Coach", "Fitness Coach" }; int s = full ? 18 : 17, c = full ? 4 : 3;
        f.Depts.Add(Dept(0, known, ("Manager", 1, 1, null), ("Head of Youth Development", 1, 1, null), ("Coaches (Assistant, General, Goalkeeping, Fitness)", 15 + more, 15 + more, coach), ("Set Piece Coach", 1, 1, null), ("Head Performance Analyst", 1, 1, null), ("Performance Analyst", 4, 4, null)));
        f.Depts.Add(Dept(1, known, ("Director of Football", 1, 1, null), ("Chief Scout", 1, 1, null), ("Technical Director", 1, 1, null), ("Scout", s + more, 18 + more, null), ("Recruitment Analyst", 5, 5, null), ("Loan Manager", 1, 1, null)));
        f.Depts.Add(Dept(2, known, ("Head Physio", 1, 1, null), ("Chief Doctor", 1, 1, null), ("Head of Sports Science", 1, 1, null), ("Physio", 8, 8 + more, null), ("Doctor", 0, 0, null), ("Sports Scientist", c, 4, null)));
        foreach (var (k, v) in Key) f.Needs[k] = v.ToHashSet(); if (!known) return f;
        string[] clubs = { "Example Athletic", "Example Rovers", "Example City", "Example Town", "Example United", "Sparta Example", "Example Wanderers", "FC Example", "Example 04", "Example Albion", "Borussia Example", "Example County", "Example Olympic", "Racing Example", "Example Stars", "Example Park", "Example North" };
        for (int i = 0; i < 3; i++)
        {
            var g = f.League[i] = new CrewLeague(); g.Clubs.Add(new CrewClub { Own = true, P = new("Roda JC Kerkrade") { Ref = "badge" }, Fig = Crew.Areas[i].Select(a => CrewRule.Best3(f.Depts[i].Men.Select(m => m.V[a]))).ToArray() });
            foreach (var n in clubs) g.Clubs.Add(new CrewClub { P = new(n) { Ref = "badge" }, Fig = Crew.Areas[i].Select(_ => Math.Round(7 + _r.NextDouble() * 11, 1)).ToArray() });
        }
        return f;
    }
    private static StaffFacts About()
    {
        static List<ManagerPlan.Attr> A(string s) => s.Split(',').Select(q => { var p = q.TrimStart('*').Split(':'); return new ManagerPlan.Attr { Name = p[0], Text = p[1], Value = double.Parse(p[1]), Key = q[0] == '*' }; }).ToList();
        return new() { Own = A("*Attacking:15,*Defending:13,Fitness:8,GK Distribution:4,GK Handling:3,GK Shot Stopping:3,*Possession:14,Set Pieces:11,*Tactical:16,*Technical:15,Working With Youngsters:12"), Mental = A("Adaptability:11,*Authority:14,*Determination:16,*Motivating:15,*People Management:17"),
            Knowledge = A("*Judging Player Ability:15,Judging Player Potential:13,Judging Staff Ability:10,Negotiating:6,*Tactical Knowledge:16"), Analysis = A("Analysing Data:7"), Medical = A("Physiotherapy:2,Sports Science:5"), Reputation = "Continental", Badge = "Continental Pro", Personality = "Professional", Style = "Gegenpress",
            Jobs = "Coach:18,Assistant Manager:17,Head of Youth Development:14,Manager:13,Chief Scout:12,Scout:11,Set Piece Coach:8".Split(',').Select(s => { var p = s.Split(':'); return new ManagerPlan.Attr { Name = p[0], Value = double.Parse(p[1]) }; }).ToList() };
    }

    internal static IEnumerable<(string, Bx)> Pages() => Pages(2087, 851);
    internal static IEnumerable<(string, Bx)> Pages(float w, float h)
    {
        var f = Club(); string scouts = CrewRule.Key(f.Depts[1], f.Depts[1].Jobs[3]); string z = "crew-";
        Bx P(CrewFacts q, Crew.Tab t, Action<CrewLook> with = null) { var l = new CrewLook { About = About(), Man = q.Read ? CrewRule.ByFit(q.Depts[0].Jobs[2].Now).First().Key : "" }; with?.Invoke(l); return CrewPlan.Build(q, l, t, w, h); }
        yield return (z + "1-overview", P(f, Crew.Tab.Overview)); yield return (z + "2-pressed", P(f, Crew.Tab.Overview, l => l.Group = scouts));
        yield return (z + "3-coaching", P(f, Crew.Tab.Coaching)); yield return (z + "4-recruitment", P(f, Crew.Tab.Recruitment)); yield return (z + "5-medical", P(f, Crew.Tab.Medical)); yield return (z + "6-all", P(f, Crew.Tab.All));
        yield return (z + "7-view", P(f, Crew.Tab.Coaching, l => { l.Menu = "view"; l.Sort = "a6"; l.Area[0] = 6; l.Ticked.UnionWith(f.Men.Skip(3).Take(3).Select(m => m.Key)); })); yield return (z + "7-contract", P(f, Crew.Tab.Medical, l => l.View[3] = 4));
        yield return (z + "8-filter", P(f, Crew.Tab.All, l => { l.Menu = "filter"; l.Seg = 1; l.View[4] = 1; l.Ticked.UnionWith(f.Men.Skip(30).Take(3).Select(m => m.Key)); }));
        yield return (z + "9-reading", P(Club(false), Crew.Tab.Overview)); yield return (z + "9-coaches-reading", P(Club(false), Crew.Tab.Coaching, l => l.About = null)); yield return (z + "9-wait", P(new CrewFacts(), Crew.Tab.Overview));
        var gaps = Club(); foreach (var (d, job) in new[] { (0, "Performance Analyst"), (0, "Coaches"), (1, "Technical Director"), (0, "Head of Youth Development") }) { var j = gaps.Depts[d].Jobs.First(q => q.Title == job); j.Limit = j.Count + 2; } gaps.Depts[1].Jobs[3].Limit = gaps.Depts[1].Jobs[3].Count;
        yield return (z + "9-open", P(gaps, Crew.Tab.Overview));
        yield return (z + "9-many", P(Club(more: 30), Crew.Tab.Overview)); yield return (z + "9-many-scouts", P(Club(more: 30), Crew.Tab.Recruitment)); yield return (z + "9-full", P(Club(full: true), Crew.Tab.Overview));
    }
}
