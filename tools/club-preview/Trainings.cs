using System;
using System.Collections.Generic;
using System.Linq;
using Outlier;

// The six Training pages (TrainingPlan, TrainingPeople, TrainingGroups). All made up
static class Trainings
{
    private static readonly string[] Names = { "Joaquim Ferrander", "Tobias Bretherton", "Kadri", "Yannick Wintersol", "Vicente Manuel Ortuño", "Josip Conesa", "Lindon Marcello", "Aleksandar Spasojevski", "Gilmar", "Ivandro Fluor", "Maurice Reynard", "Niccolò Capobianchi", "Farid Ghorbanpour",
        "Tom Ardley", "Milan Hrubesch", "Pavel Kranjc", "Ciaran Doyle", "Luis Barrientos", "Jonas Weidemann", "Sam Okaforson", "Jan-Willem van der Laan-Hoekstra", "Per Halvorsen" };
    private static readonly (string, string)[] Lands = { ("England", "en"), ("France", "fr"), ("Germany", "de"), ("Netherlands", "nl"), ("Japan", "jp"), ("Italy", "it") };
    private static readonly string[] Pos = { "GK", "GK", "GK", "D/WB (R)", "D/WB/M (R)", "D (RC)", "D (RC), DM", "D (RC), DM", "D (RC), M (C)", "D (C)", "D (LC), WB (L)", "D (C), DM, M (C)", "DM", "M (C)", "M/AM (RL)", "M (R), AM (RLC), ST (C)", "DM, M (C), AM (RLC)", "ST (C)", "ST (C)", "M (C), AM (C)", "D/WB/M/AM (RL)", "ST (C)" };
    private static readonly string[] Without = { "Centre-Back", "Covering Centre-Back", "Pressing Wing-Back", "Splitting Outlet Attacking Midfielder", "Wide Covering Defensive Midfielder", "Tracking Winger", "Central Outlet Centre Forward" };
    private static readonly string[] Status = { "Domestic Cup Goalkeeper", "Important Player", "Emergency Backup", "Regular Starter", "Squad Player", "Emergency Backup", "Impact Sub", "Impact Sub", "Impact Sub", "Regular Starter", "Regular Starter", "Star Player", "Impact Sub" };
    private static readonly string[] Focus = { "Agility and Balance", "Agility and Balance", "None", "Quickness", "Crossing", "None", "Strength", "Passing", "None", "Aerial", "None", "Defensive Positioning", "None" };
    private static readonly string[] Roles = { "Ball-Playing Goalkeeper", "Ball-Playing Goalkeeper", "Goalkeeper", "Wing-Back", "Wing-Back", "Centre-Back", "Centre-Back", "Ball-Playing Centre-Back", "Centre-Back", "Centre-Back", "Centre-Back", "Centre-Back", "Defensive Midfielder" };
    private static readonly string[][] Ups = { new[] { "Handling" }, new[] { "Agility", "Handling", "Throwing" }, new string[0], new[] { "Pace", "Acceleration" }, new[] { "Crossing", "-Stamina" }, new string[0], new[] { "Strength" }, new[] { "Passing", "Vision" }, new[] { "Marking" }, new[] { "Heading" }, new[] { "-Pace" }, new[] { "Positioning" }, new string[0] };

    private static readonly (string Name, (int, string)[] All)[] Kinds =
    {
        ("Tactical Understanding", new[] { (0, "Passing Style"), (1, "Build Up"), (2, "Chance Creation"), (3, "In Possession Shape"), (4, "Pressing Trap"), (5, "Line of Engagement"), (6, "Pressing Intensity"), (7, "Out Of Possession Shape") }),
        ("Match Preparation", new[] { (100, "Ball Progression"), (101, "Press Avoidance"), (102, "Final Third"), (103, "Defensive Block"), (104, "Defensive Positioning"), (105, "Defensive Engagement"), (106, "Corners"), (107, "Free Kicks"), (108, "Throw-Ins") }),
        ("Footballing Development", new[] { (201, "Attacking Ball Work"), (202, "Defensive Ball Work"), (203, "Possession Ball Work"), (200, "Individual Development") }),
        ("Physical and Recovery", new[] { (300, "Rest"), (301, "Recovery"), (302, "Light Conditioning"), (303, "Conditioning"), (304, "Heavy Conditioning") }), ("Extra-Curricular", new[] { (400, "Team Bonding"), (401, "Community Outreach") }),
    };
    private static string Of(int t) => t == 402 ? "Travel" : Kinds.SelectMany(k => k.All).First(k => k.Item1 == t).Item2;

    internal static TrainFacts Facts(bool full = true)
    {
        var f = new TrainFacts { Team = "x", ThisMonth = 1 }; if (!full) return f; TrainScore S(double a, double b = double.NaN) => new() { Lo = double.IsNaN(b) ? a : a, Hi = double.IsNaN(b) ? a : b };
        var c = f.Tactic; c.Name = "Rotterdam 5-2-2-1 v4"; c.Team = "x"; c.Understanding = S(5); c.Then = S(6); c.Ability = S(7); c.BuyIn = S(3); c.Match = S(8); c.Overall = S(5);
        var now = new[] { 6, 4, 5, 6, 3, 4, 6, 3.0 }; var then = new[] { 6, 4, 4, 6, 5, 6, 8, 5.0 }; for (int i = 0; i < 8; i++) { c.Areas[i].Now = S(now[i]); c.Areas[i].Then = S(then[i]); }
        foreach (var (n, i) in new[] { "July 2026", "August 2026", "September 2026", "October 2026", "November 2026" }.Select((n, i) => (n, i))) f.Months.Add((n, i));
        foreach (var (n, all) in Kinds) f.Kinds.Add(new TrainKind { Name = n, In = true, All = all.Select(a => new TrainSession { Type = a.Item1, Name = a.Item2 }).ToList() }); TrainingRule.Match(c.Areas, f.Kinds.SelectMany(k => k.All));
        var weeks = new[] { "302 0 5|200 1 4|304 2 4|303 4 200|302 100 200|303 200 402|300 300 300", "402 m 402|300 300 300|0 4 200|5 6 200|102 107 300|402 m 402|300 300 300", "5 6 200|4 7 200|302 5 6|301 7 300|102 106 300|300 m 300|300 300 300", "303 201 200|202 203 200|303 201 200|302 6 300|100 105 300|402 m 402|300 300 300", "301 0 200|1 4 200|302 2 3|200 300 300|102 300 300|300 m 300|300 300 300" };
        var names = new[] { ("Pre-Season", "Late"), ("Tactical Focus", "Tactical Focus - In Possession"), ("Tactical Focus", "Tactical Focus - Out Of Possession"), ("Custom Schedules", "Mid-Season Week 14 - One Match High Press"), ("Tactical Focus", "Tactical Focus - In Possession") }; var opp = new[] { ("Lugano", "LUG", "FR", 0x5C6B45u, "A"), ("Evertsen", "EVE", "PL", 0x4B2E83u, "A"), ("Manchester Citadel", "MCI", "PL", 0x4B2E83u, "H"), ("Fulmar", "FUL", "PL", 0x4B2E83u, "A"), ("Brighthelm & Hove", "BHA", "PL", 0x4B2E83u, "H") }; int at = 0;
        for (int w = 0; w < 5; w++)
        {
            var week = new TrainWeek { Category = names[w].Item1, Name = names[w].Item2, Edit = w > 0, Paste = true, Intensity = 45 + 6 * w }; f.Weeks.Add(week); var from = new DateTime(2026, 8, 10).AddDays(7 * w); week.Start = (from.Year, from.Month, from.Day);
            foreach (var (n, bad, good) in new[] { ("Tactical Understanding", 0.0, 6.0), ("Injury Risk", 0, 1), ("Condition", 0.5, 0), ("Fatigue", 1.7, 0), ("Sharpness", 0, 3.5), ("Happiness", 0, 2.2) }) week.Effects.Add(new TrainEffect { Name = n, Bad = bad, Good = good });
            week.Days = weeks[w].Split('|').Select((s, d) =>
            {
                var date = from.AddDays(d); var day = new TrainDay { Date = (date.Year, date.Month, date.Day), In = true, Past = w == 0 && d < 4, Today = w == 0 && d == 4, Intensity = s.Contains("m") ? 90 : d == 6 ? 0 : 30 + 9 * d };
                day.Slots = s.Split(' ').Select((q, i) => { if (q == "m") { var (n, b, k, col, v) = opp[at++ % opp.Length]; return new TrainSlot { Index = i, Type = 500, Opp = new Named(n), OppBrief = b, Comp = new Named(k == "PL" ? "Premier League" : "Friendly"), CompBrief = k, Colour = col, Venue = v }; } int t = int.Parse(q); return new TrainSlot { Index = i, Type = t, Name = Of(t), Edit = t != 402, EditIn = true }; }).ToArray(); return day;
            }).ToArray();
        }
        foreach (var (n, all) in new[] { ("Pre-Season", "Early,Mid,Late"), ("Tactical Focus", "Tactical Focus - Balanced,Tactical Focus - In Possession,Tactical Focus - Out Of Possession,Tactical Focus - Set Pieces"), ("Development Focus", "Balanced,Attacking,Defending"), ("Physical Focus", "Light,Heavy"), ("Congested Fixtures", "One Match,Two Matches"), ("Custom Schedules", "Mid-Season Week 14 - One Match High Press,Pre-Season Week 1,Pre-Season Week 2,Two Matches - Recovery") }) f.Plans.Add(new TrainPlans { Name = n, In = true, All = all.Split(',', StringSplitOptions.RemoveEmptyEntries).Select((s, i) => new TrainPlan { Name = s, Recommended = i == 1 }).ToList() });
        foreach (string s in new[] { "We aren't working on Build Up this week, and it is one of our weaker areas in this tactic.", "Pressing Trap is still new to the players. A session a week would help.", "The players are happy with the balance of the week.", "Two matches in the week leave little time to recover." }) f.Advice.Add(new TrainAdvice { Text = s, KindIn = true, Good = s.StartsWith("The") }); f.AdviceIn = true;
        for (int i = 0; i < Names.Length; i++)
        {
            int k = i % 13; var m = new TrainMan { P = new Named(Names[i]) { Ref = "f" + i % 13 }, Id = "p" + i, Src = "x", Status = Status[k], Position = Pos[i], Focus = Focus[k], Role = Roles[k], Oop = i < 3 ? i == 1 ? "Line-Holding Goalkeeper" : "Goalkeeper" : Without[i % Without.Length], Intensity = i % 4 == 2 ? "Normal Intensity" : i % 4 == 3 ? "Double Intensity" : "Automatic", Happiness = "Delighted", Injury = i % 5 == 4 ? "Increased" : "Low", Age = 18 + i % 15, Rating = i % 4 == 2 ? double.NaN : 6.3 + i * 5 % 11 * 0.2, Condition = 99 - i * 2, ReportIn = true, RecentIn = true, Report = true, DetailIn = true, FocusIn = true, LevelNo = 3 }; f.Men.Add(m);
            { var (land, code) = Lands[i % Lands.Length]; m.Nation = new Named(land) { Kind = 3, Ref = "n_" + code }; } m.Now = DealRule.Stars.Halves(1 + 5 + i % 4, 1 + 5 + i % 4); m.Then = DealRule.Stars.Halves(8, 8); m.Changes = Ups[k].Select(s => new TrainChange { Name = s.TrimStart('-'), Up = s[0] != '-', Value = 12 + i % 6 }).ToList(); m.Recent = m.Changes.Take(1).ToList(); if (Focus[k] != "None") m.Trained = Focus[k] == "Quickness" ? new() { "Pace", "Acceleration" } : Focus[k].Split(" and ").ToList();
            for (int q = 0; q < 7; q++) m.Line.Add((q, k is 2 or 5 or 12 ? 4 : k == 10 ? 14 - q * 0.6 : 5 + Math.Floor(q * (1 + k % 3) * 0.6)));
            foreach (string s in new[] { "No Pitch or Gym Work", "Half Intensity", "Normal Intensity", "Double Intensity" }.Prepend("Automatic")) m.Choices.Add(new TrainLevel { Name = s });
            void Group(string n, string all) => m.Attrs.Add(new TrainAttrs { Name = n, All = all.Split(',').Select((a, z) => new TrainAttr { Name = a, Value = 2 + (z * 7 + i * 3) % 18, Mark = ((z * 5 + n.Length + i) % 7) switch { 0 or 3 => 2, 1 => 1, _ => 0 }, Move = m.Changes.Find(c => c.Name == a) is { } c ? c.Up ? 1 : -1 : 0 }).ToList() });
            if (i < 3) Group("Goalkeeping", "Aerial Reach,Command Of Area,Communication,Eccentricity,First Touch,Handling,Kicking,One On Ones,Passing,Punching (Tendency),Reflexes,Rushing Out (Tendency),Throwing"); else Group("Technical", "Crossing,Dribbling,Finishing,First Touch,Heading,Long Shots,Marking,Passing,Tackling,Technique");
            Group("Mental", "Aggression,Anticipation,Bravery,Composure,Concentration,Decisions,Determination,Flair,Leadership,Off The Ball,Positioning,Teamwork,Vision,Work Rate"); Group("Physical", "Acceleration,Agility,Balance,Jumping Reach,Natural Fitness,Pace,Stamina,Strength"); if (i >= 3) Group("Set Pieces", "Corners,Free Kick Taking,Long Throws,Penalty Taking"); if (i < 3) Group("Technical", "Free Kick Taking,Penalty Taking,Technique");
            m.Pros.Add("Trains well and sets an example to the younger players in the squad."); m.Pros.Add("Quick over the first few yards."); m.Cons.Add("Would need time to learn the role we want."); m.Mentor = i % 3 == 0 ? "Mentoring Group 1" : ""; m.DetailIn = true;
            m.Traits.AddRange(new[] { "Likes To Switch Ball To Other Flank", "Plays One-Twos", "Brings Ball Out Of Defence", "Shoots With Power" }.Take(i % 5)); m.Trait = i % 3 == 0 ? "Tries Killer Balls Often" : i % 5 == 4 ? "Likes To Switch Ball To Other Flank" : ""; m.Foot = i % 4 == 3;
        }
        f.MenIn = f.BestIn = f.GroupsIn = f.CoachesIn = f.WeeksIn = true; f.Best = f.Men.OrderByDescending(m => double.IsNaN(m.Rating) ? 0 : m.Rating).Take(3).ToList();
        var natures = new[] { "Model Professional", "Fairly Professional", "Balanced", "Professional", "Fairly Ambitious", "Light-Hearted", "Resolute", "Very Ambitious", "Unambitious", "Driven" }; var ranks = new[] { "Team Leader", "Influential", "Other", "Highly Influential", "Other" };
        for (int i = 0; i < f.Men.Count; i++) { var m = f.Men[i]; int k = i % 5; f.Kin[m.Id] = new MentorMan { P = m.P, Nature = natures[i % 10], Standing = ranks[k], Weight = k == 0 ? 3 : k == 3 ? 2 : k == 1 ? 1 : 0, Src = "x", No = "x", Position = m.Position, Age = m.Age }; }
        foreach (var a in f.Men) foreach (var b in f.Men) if (a != b) f.Sway[(a.Id, b.Id)] = Math.Clamp(f.Kin[a.Id].Weight - f.Kin[b.Id].Weight + (a.Age > b.Age + 5 ? 1 : 0), 0, 3);
        for (int g = 0; g < 4; g++) { var q = new TrainGroup { Name = $"Mentoring Group {g + 1}", Id = "g" + g, IdValue = "x", Src = "x", Draft = g == 3 }; for (int i = 0; i < (g == 3 ? 2 : 3); i++) { var m = f.Men[g * 3 + i]; q.Who[i] = m.P; q.Ids[i] = m.Id; } f.Groups.Add(q); }
        for (int i = 0; i < 4; i++) f.Levels.Add(new TrainLevel { No = i, Name = new[] { "No Pitch or Gym Work", "Half Intensity", "Normal Intensity", "Double Intensity" }[i] }); for (int i = 0; i < 5; i++) f.Conditions.Add(new TrainCondition { No = i, Level = new[] { 0, 1, 2, 2, 3 }[i] });
        foreach (var w in f.Weeks) foreach (var d in w.Days) foreach (var s in d.Slots) if (s.Match) f.Fixtures.Add((s, TrainingRule.When(d)));
        var jobs = new[] { "Assistant Manager", "Coach", "Coach", "Coach", "Fitness Coach", "Goalkeeping Coach", "Set Piece Coach" };
        for (int i = 0; i < 7; i++) { var q = new TrainCoach { P = new Named(new[] { "Aaron Delacroix", "Domenico Vernazza", "Markus Pilarski", "Riccardo Adami", "Milan Hruby", "Keiko Tanabe", "Teodor Lindqvist" }[i]) { Ref = "f" + i }, Job = jobs[i] }; f.Coaches.Add(q); for (int a = 0; a < 9; a++) q.Cells[a] = new TrainCell { On = a % 7 == i, Edit = true, Data = "x", Stars = DealRule.Stars.Halves(2 + (a * 3 + i * 5) % 7, 2 + (a * 3 + i * 5) % 7) }; }
        for (int a = 0; a < 9; a++) f.Lead[a] = DealRule.Stars.Halves(7 + a % 3, 7 + a % 3); return f;
    }

    // What FM would say under a column of any player: its own texts, as long as they come
    internal static ColVal Says(string id, string key)
    {
        int i = int.Parse(id.Substring(1)); var c = TrainingPeople.OfIndividual.Of(key); if (c == null || c.As == ColAs.Page || i == 5) return null; string Any(params string[] all) => all[i % all.Length]; double n = double.NaN;
        switch (c.As)
        {
            case ColAs.Attribute: return PlayerCols.Attribute(1 + (i * 7 + key.Length * 3) % 20, i % 6 == 4 ? 20 : double.NaN);
            case ColAs.Stars: return PlayerCols.Star(15 + i % 5, 15 + i % 5); case ColAs.Grow: return PlayerCols.Grow(14 + i % 3, 14 + i % 3, 17, 17);
            case ColAs.Score: return new() { Text = (30 + i * 3).ToString(), Num = 30 + i * 3, Ink = Scale.Band(30 + i * 3) }; case ColAs.Sum: return new() { Text = "0.42", Num = 0.42 };
            case ColAs.Stat: return PlayerCols.Stat(c.Path, c.Path.EndsWith("%") ? 41 + i : c.Path == "Pas" ? 48.3f + i : 0.4f * i, i % 7 == 3 ? null : i * 5);
        }
        string t = key switch { "nation" => Any("England", "Bosnia and Herzegovina", "Republic of Ireland"), "foot" => Any("Right", "Left Only", "Either"), "personality" => Any("Fairly Professional", "Resolute", "Model Citizen", "Light-Hearted", "Spirited"), "homegrown" => Any("Trained at club (0-21)", "Trained in nation (15-21)", ""),
            "apps" => Any("14 (3)", "2", "21 (11)"), "missed" => Any("40% missed", "0% missed"), "morale" => Any("Superb", "Very Good", "Fairly Good", "Abysmal"), "playing" => Status[i % 13], "wage" => Any("£150,000 p/w", "£9.5K p/w", "£1,250 p/w"), "expires" => Any("30/6/2029", "31/12/2027"), "left" => Any("2 years, 183 days", "264 days", "31 days"),
            "value" => Any("£78M - £101M", "£700K - £2.1M", "Not for Sale"), "release" => Any("N/A", "£105,750,000"), "status" => Any("Not set", "Transfer listed", "Listed for loan"), "height" => Any("188", "6'1\""), _ => "" };
        n = key switch { "age" => 17 + i, "number" => 1 + i, "caps" => i * 6, "capgoals" => i, "average" => 6.2 + i * 0.1, "goals" => i, "assists" => i / 2, "best" => i % 4, "condition" => i % 4 == 0 ? -1 : 71 + i, "sharp" => 900 * (1 + i % 10), "risk" => i * 5, "clubs" => i % 4, _ => n }; return PlayerCols.Value(c, t, n);
    }
    // A list with other columns than its own, and the menu of them
    internal static TrainLook Chose(ColList list, bool alone, string pick, string group, params string[] keys) { var l = new TrainLook { Man = "p1" }; foreach (var c in l.Cols.Shown(list).Skip(1).ToList()) if (!keys.Contains(c.Key)) l.Cols.Turn(list, c.Key); foreach (string k in keys) if (!l.Cols.Has(list, k)) l.Cols.Turn(list, k); if (alone) l.Cols.Side(list); if (pick != null) l.Pick = new ColPick { Open = true, X = 620, Y = 90, Col = pick, Group = group }; return l; }

    internal static IEnumerable<(string, Bx)> Pages() => Pages(2030, 867).Concat(Pages(TrainingPlan.MinW, TrainingPlan.MinH).Select(p => (p.Item1 + "-small", p.Item2)));
    internal static IEnumerable<(string, Bx)> Pages(float w, float h)
    {
        {
            var f = Facts(); const string n = ""; yield return ("training-overview" + n, TrainingPlan.Build(f, new TrainLook { Undo = 1, Copied = "20260817" }, w, h)); yield return ("training-sessions" + n, TrainingPlan.Build(f, new TrainLook { Menu = "slot:20260826:0", Week = "20260824" }, w, h));
            yield return ("training-plans-own" + n, TrainingPlan.Build(f, new TrainLook { Menu = "plan:20260831", Kinds = "Custom Schedules", Files = 0 }, w, h)); yield return ("training-plans" + n, TrainingPlan.Build(f, new TrainLook { Menu = "plan:20260831", Said = "FM did not take the change. Press again to use FM's own window." }, w, h)); yield return ("training-individual" + n, TrainingPeople.Individual(f, new TrainLook { Man = "p1" }, w, h)); yield return ("training-report" + n, TrainingPeople.Individual(f, new TrainLook { Man = "p4", Tab = "report", Menu = "filter" }, w, h)); yield return ("training-traits" + n, TrainingPeople.Individual(f, new TrainLook { Man = "p14", Tab = "traits" }, w, h));
            f.Of = Says; f.Known = (_, _) => true; var li = TrainingPeople.OfIndividual; var ld = TrainingPeople.OfDevelopment;
            yield return ("training-cols-menu", TrainingPeople.Individual(f, Chose(li, false, "position", "Contract", "position", "rating", "recent", "praise", "focus", "role", "intensity", "age", "expires"), w, h)); yield return ("training-cols-sets", TrainingPeople.Individual(f, Chose(li, false, "", ColumnSets.Group, "position", "rating", "height", "foot", "praise", "focus", "role", "oop"), w, h)); yield return ("training-cols-first", TrainingPeople.Individual(f, Chose(li, false, "", "Player", li.Standard), w, h));
            yield return ("training-cols-alone", TrainingPeople.Individual(f, Chose(li, true, null, "", "position", "age", "rating", "praise", "focus", "role", "intensity", "now", "then", "score", "average", "condition", "sharp", "wage", "expires", "value"), w, h)); yield return ("training-cols-few", TrainingPeople.Individual(f, Chose(li, false, "a:pace", "Physical", "rating", "a:pace", "a:stamina"), w, h));
            yield return ("training-cols-development", TrainingPeople.Development(f, Chose(ld, true, "changes", "Stats: attacking", "age", "position", "now", "then", "line", "changes", "focus", "works", "rating", "personality", "grow", "s:g", "s:xg"), w, h));
            var lt = TrainingPeople.OfIntensity; yield return ("training-cols-intensity", TrainingGroups.Intensity(f, Chose(lt, false, "condition", "Form and fitness", "position", "condition", "intensity", "age"), w, h));
            yield return ("training-cols-intensity-alone", TrainingGroups.Intensity(f, Chose(lt, true, null, "", "position", "condition", "risk", "load", "intensity", "age", "rating", "sharp", "a:stamina", "a:naturalfitness"), w, h));
            yield return ("training-development" + n, TrainingPeople.Development(f, new TrainLook { Man = "p3" }, w, h)); yield return ("training-individual-out", TrainingPeople.Individual(f, new TrainLook { Man = "p7" }, w, h)); yield return ("training-mentoring" + n, TrainingGroups.Mentoring(f, new TrainLook { Undo = 1 }, w, h)); yield return ("training-mentoring-choose" + n, TrainingGroups.Mentoring(f, new TrainLook { Place = "3:2", Swayed = true }, w, h)); yield return ("training-mentoring-swap" + n, TrainingGroups.Mentoring(f, new TrainLook { Place = "0:1", Swayed = true, Only = "free", Undo = 2 }, w, h)); yield return ("training-mentoring-new" + n, TrainingGroups.Mentoring(f, new TrainLook { Place = "4:0", Swayed = true, Said = "FM did not take the change. The next press opens FM's own page." }, w, h)); yield return ("training-intensity" + n, TrainingGroups.Intensity(f, new TrainLook(), w, h)); yield return ("training-coaches" + n, TrainingGroups.Coaches(f, new TrainLook(), w, h));
        }
        var e = Facts(false); yield return ("training-empty", TrainingPlan.Build(e, new TrainLook(), w, h)); yield return ("training-empty2", TrainingPeople.Individual(e, new TrainLook(), w, h)); yield return ("training-empty3", TrainingGroups.Intensity(e, new TrainLook(), w, h));
    }
}
