using System.Collections.Generic;
using System.Linq;
using Outlier;

// Staff > Responsibilities (StaffDutiesPlan.cs): everyone, and what one person has. All made up
static class Duties
{
    private static readonly (string Name, string Job)[] Who = { ("Alex Marlow", "Manager"), ("Teodor Lindqvist", "Technical Director"), ("Ivo Marchetti", "Under 18s Manager"), ("Keiko Tanabe", "Chairperson"), ("Per Halvorsen", "Director of Football"),
        ("Tom Ardley", "Under 21s Assistant Manager"), ("Aaron Delacroix", "Assistant Manager"), ("Domenico Vernazza", "Head Performance Analyst"), ("Markus Pilarski", "Chief Scout"), ("Riccardo Adami", "Scout"), ("Milan Mustic", "Under 21s Manager"),
        ("Sam Okafor", "Head Physio"), ("Luis Barrientos", "Set Piece Coach"), ("Jonas Weide", "Loan Manager"), ("Pavel Hruby", "Goalkeeping Coach"), ("Ciaran Doyle", "Fitness Coach") };
    // group: who has each of its responsibilities, a letter each
    private static readonly (string Area, string[] Groups)[] All =
    {
        ("Board", new[] { "Club Business:DDDDE", "Budgets:AD", "Club Friendlies:AC" }),
        ("Staff", new[] { "Manage Team Selections:AKC", "Recruit Directors:AA", "First Team Staff Recruitment:AAAAAAA", "Youth Staff Recruitment:BBBBB", "Staff Contracts:BBB" }),
        ("Scouting", new[] { "Scouting Assignments:IIJ", "Scout Reports:AJ", "Scouting Budget:EEE" }),
        ("Transfers & Contracts", new[] { "Transfers In:AAEE", "Transfers Out:AEEN", "First Team Contracts:AAAA", "Youth Contracts:BBBBBB", "Squad Registration:AA" }),
        ("Media", new[] { "Press Conferences:AAG", "Interviews:AG", "Club Statements:DDD" }),
        ("Training", new[] { "First Team Training:AAAOP", "Under 21s Training:FFF", "Under 18s Training:CCC", "Medical:LLL", "Player Development:BBBBBB" }),
        ("Tactics", new[] { "First Team Tactics:AAAAA", "Opposition:HHG", "Youth Tactics:KCF", "Playing Style:B" }),
        ("Match Day", new[] { "First Team Matches:AAAAA", "Under 21s Matches:FFF", "Under 18s Matches:CC" }),
        ("Set Pieces", new[] { "Routines:AAAAA", "Takers:AAA", "Set Piece Training:MM" }),
    };

    internal static StaffDutiesPlan.Look Look(string chosen = StaffDutiesPlan.Everyone, bool longer = false, bool areas = true)
    {
        var l = new StaffDutiesPlan.Look { Chosen = chosen };
        Named Man(int i) => new(longer && i == 1 ? "Aleksandar Papastathopoulos-Hudson" : Who[i].Name) { Ref = "x" };
        foreach (var (name, groups) in All)
        {
            var a = new DutyArea { Name = name }; l.Areas.Add(a);
            foreach (string s in groups)
            {
                var p = s.Split(':'); var g = new DutyGroup { Name = p[0] }; a.Groups.Add(g); int n = 0;
                foreach (char c in p[1]) { int i = c - 'A'; n++; g.All.Add(new Duty { Name = p[1].Length < 2 ? p[0] : $"{p[0]} {n}", About = longer || p[0].Contains("Recruitment") ? "Finds suitable Head of Youth Development candidates, brings them to the club and evaluates their performance." : "Negotiates with the player and agent.", Who = Man(i), You = i == 0, Can = !(p[0] == "Manage Team Selections" && i > 0) }); }
            }
        }
        for (int i = 0; i < Who.Length; i++) l.Staff.Add(new DutyPerson { P = Man(i), Job = Who[i].Job, You = i == 0, Count = l.Areas.Sum(a => a.All.Count(d => d.Who.Name == Man(i).Name)) });
        if (!areas) l.Areas = new() { new DutyArea { Name = "Responsibilities", Groups = { new DutyGroup { All = l.Areas.SelectMany(a => a.All).Where(d => d.You).ToList() } } } };
        return l;
    }

    internal static IEnumerable<(string, Bx)> Pages()
    {
        foreach (var (w, h) in new[] { (2027f, 820f), (2027f, 863f), (1900f, 760f) })
        {
            yield return ($"duties-all{h}", StaffDutiesPlan.Page(Look(), w, h)); yield return ($"duties-one{h}", StaffDutiesPlan.Page(Look("Teodor Lindqvist|Technical Director"), w, h));
        }
        yield return ("duties-you", StaffDutiesPlan.Page(Look("Alex Marlow|Manager"), 2027, 820)); yield return ("duties-long", StaffDutiesPlan.Page(Look("Aleksandar Papastathopoulos-Hudson|Technical Director", true), 2027, 820));
        // two given away since the page was opened: they keep their places
        var kept = new StaffDutiesPlan.Kept(); var was = Look(); kept.Take(was.Areas, was.Staff); var now = Look("Alex Marlow|"); foreach (var d in now.Areas.SelectMany(a => a.All).Where(d => d.You).Skip(3).Take(2)) { d.You = false; d.Who = new Named("Ivo Marchetti") { Ref = "x" }; }
        kept.Take(now.Areas, now.Staff); now.Kept = kept; foreach (var p in now.Staff) p.Count = now.Areas.Sum(a => a.All.Count(d => d.Who.Name == p.P.Name)); yield return ("duties-kept", StaffDutiesPlan.Page(now, 2027, 820));
        yield return ("duties-few", StaffDutiesPlan.Page(Look("Markus Pilarski|Chief Scout"), 2027, 820));
        yield return ("staffcard-coach", Behind(StaffCardPlan.Card(Coach()))); yield return ("staffcard-board", Behind(StaffCardPlan.Card(Board()))); yield return ("staffcard-director", Behind(StaffCardPlan.Card(Director())));
        yield return ("staffcard-whole", Behind(StaffCardPlan.Card(Whole(Coach())))); yield return ("staffcard-whole-free", Behind(StaffCardPlan.Card(Free()))); yield return ("staffcard-whole-director", Behind(StaffCardPlan.Card(Whole(Board()))));
        // a job pressed in the card: what counts for it is lit in place of what counts for the one they have
        var pressed = Whole(Coach()); pressed.Role = "Chief Scout"; pressed.Kind = "Scouting"; pressed.Needs = new() { "Judging Player Ability", "Judging Player Potential", "Adaptability", "Determination", "Authority", "People Management" }; yield return ("staffcard-role", Behind(StaffCardPlan.Card(pressed)));
        yield return ("duties-tab", StaffDutiesPlan.Tab(Look().Areas[3], 260));
    }

    // The pop-up of one of the staff, over the page it is opened on
    private static Bx Behind(Bx card) { var p = StaffDutiesPlan.Page(Look("Markus Pilarski|"), 2061, 841); (card.X, card.Y) = TipRule.Under(60, 440, 16, 22, card.W, card.H, 2061, 841, StaffDutiesPlan.Left + StaffDutiesPlan.Gap); p.Add(card); return p; }
    private static List<ManagerPlan.Attr> Attrs(string s) => s.Split(',').Select(a => a.Split(':')).Select(a => new ManagerPlan.Attr { Name = a[0].TrimStart('*'), Value = double.Parse(a[1]), Key = a[0][0] == '*' }).ToList();
    private static List<ManagerPlan.Attr> Jobs(string s) => s.Split(';').Select(k => k.Split('=')).SelectMany(k => { var l = Attrs(k[1]); foreach (var j in l) j.Kind = k[0]; return l; }).ToList();
    private static StaffFacts Coach() => new()
    {
        P = new("Aaron Delacroix") { Ref = "face-coach" }, Club = new("Roda JC Kerkrade") { Ref = "badge" }, Nation = new("FRA") { Ref = "fra" }, Job = "Assistant Manager", Age = "47", Born = "3/3/1985", Wage = "\u00a39.5K p/w", Until = "30/6/2034",
        Reputation = "Continental", Badge = "Continental B Licence", Personality = "Professional", Media = "Level-headed", Formation = "4-2-3-1", Style = "Gegenpress", Tends = new() { "Uses young players", "Rotates the team", "Praises in public" },
        Own = Attrs("*Attacking:15,*Defending:13,Fitness:8,GK Distribution:4,GK Handling:3,GK Shot Stopping:3,*Mental:14,Set Pieces:11,*Tactical:16,*Technical:15,Working With Youngsters:12"),
        Mental = Attrs("Adaptability:11,*Authority:14,*Determination:16,*Motivating:15,*People Management:17"), Knowledge = Attrs("*Judging Player Ability:15,Judging Player Potential:13,Judging Staff Ability:10,Negotiating:6,*Tactical Knowledge:16"), Analysis = Attrs("Analysing Data:7"), Medical = Attrs("Physiotherapy:2,Sports Science:5"),
        Jobs = Jobs("Managerial=Manager:14,Director of Football:6,Technical Director:5;Coaching=Assistant Manager:18,Coach:13,Head of Youth Development:12,Set Piece Coach:6,Fitness Coach:4,Goalkeeping Coach:1,Loan Manager:9;Scouting=Chief Scout:12,Scout:11,Recruitment Analyst:5,Performance Analyst:4,Head Performance Analyst:4;Medical=Physio:1,Head Physio:1,Sports Scientist:2,Head of Sports Science:2"), Count = 5, Areas = new() { ("Training", 3), ("Match Day", 1), ("Media", 1) }
    };
    // The card on Staff offers: the career where the responsibilities would be
    private static StaffFacts Whole(StaffFacts f)
    {
        f.Whole = true;
        f.Career = new() { new() { Club = "Roda JC Kerkrade", Job = f.Job, Years = "2024 - Now" }, new() { Club = "Borussia M\u00f6nchengladbach", Job = "Head of Youth Development", Years = "2020-2024" }, new() { Club = "Example Rovers", Job = "Coach", Years = "2016-2020" }, new() { Club = "Example Athletic", Job = "Under 19s Coach", Years = "2013-2016" } }; return f;
    }
    private static StaffFacts Free() { var f = Whole(Coach()); f.Club = new(); f.Wage = f.Until = "N/A"; f.Badge = f.Media = ""; f.Tends.Clear(); f.Career.Clear(); return f; }
    private static StaffFacts Board() { var f = Director(); f.Job = "Managing Director"; f.Wage = f.Until = "N/A"; f.Jobs.Clear(); f.Areas = new() { ("Staff", 8), ("Board", 7) }; f.Count = 15; foreach (var a in f.Own.Concat(f.Mental).Concat(f.Knowledge).Concat(f.Analysis).Concat(f.Medical)) { a.Value = 0; a.Text = "0"; } return f; }
    private static StaffFacts Director() => new()
    {
        P = new("Teodor Lindqvist") { Ref = "face-director" }, Club = new("Roda JC Kerkrade") { Ref = "badge" }, Nation = new("SWE") { Ref = "swe" }, Job = "Technical Director", Age = "54", Born = "12/11/1977", Wage = "\u00a312K p/w", Until = "30/6/2035",
        Reputation = "National", Badge = "National A", Personality = "Resolute", Media = "Reserved",
        Own = Attrs("Attacking:5,Defending:6,Fitness:3,GK Distribution:2,GK Handling:1,GK Shot Stopping:1,Mental:12,Set Pieces:4,Tactical:10,Technical:8,Working With Youngsters:14"), Analysis = Attrs("Analysing Data:3"), Medical = Attrs("Physiotherapy:1,Sports Science:2"),
        Mental = Attrs("Adaptability:11,Authority:9,Determination:15,Motivating:14,People Management:19"), Knowledge = Attrs("Judging Player Ability:18,Judging Player Potential:18,*Judging Staff Ability:19,*Negotiating:20,Tactical Knowledge:16"),
        Jobs = Attrs("Technical Director:20,Director of Football:17,Scout:6,Head of Youth Development:5"), Count = 18, Areas = new() { ("Transfers & Contracts", 8), ("Staff", 7), ("Training", 2), ("Tactics", 1) }
    };
}
