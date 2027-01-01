using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// Made-up clubs for Find Players (tests: FindPlanTests; pictures: Program.cs), on those of Recruits.cs: a full list, a long one, hardly
// anyone found, nobody, a reading under way, FM answering only some of it, and every one of its menus open.
internal static class Finds
{
    private static readonly string[] Attrs = { "Passing", "First Touch", "Decisions", "Composure", "Technique", "Teamwork", "Vision", "Tackling", "Positioning", "Anticipation", "Concentration", "Marking", "Work Rate", "Reflexes", "Handling", "One on Ones", "Command of Area", "Kicking", "Agility", "Heading", "Strength", "Crossing", "Stamina", "Pace", "Dribbling", "Acceleration", "Off the Ball", "Flair", "Finishing", "Aerial Reach", "Communication", "Aggression", "Bravery", "Jumping Reach", "Throwing", "Rushing Out", "Balance", "Long Shots" };
    // The role at each place with the ball and without it, by FM's numbers of them: no two alike, as in a real tactic
    private static readonly Dictionary<string, (int In, int Out)> Roles = new()
    {
        ["GK"] = (12, 1), ["DC-L"] = (54, 7), ["DC-C"] = (24, 5), ["DC-R"] = (1, 4), ["WBL"] = (38, 13), ["WBR"] = (44, 14), ["DM-L"] = (15, 18), ["DM-R"] = (46, 17), ["AMC-L"] = (17, 27), ["AMC-R"] = (41, 29), ["ST"] = (31, 45),
    };

    private static void Deepen(Recruiting f, Func<Prospect, int, double> known)
    {
        IpRule.Put(f, n => Roles.TryGetValue(n.Key, out var r) ? (1L << r.In, 1L << r.Out) : (0, 0));
        int i = 0;
        foreach (var p in f.Own.Concat(f.Found))
        {
            i++; var d = p.More; double k = p.Ours ? 100 : known(p, i); d.Asked = d.In = true; d.Known = k; double level = (p.Now.Known ? 8.6 + p.Now.Value * 1.2 : 11.5) + i % 3 * 0.5;
            for (int a = 0; a < Attrs.Length; a++) { double v = Math.Clamp(Math.Round(level + (a * 5 + i * 3) % 7 - 3), 3, 19); bool sure = k >= 90 || (a * 7 + i) % 10 < k / 10; d.At[Attrs[a]] = sure ? (v, v) : k < 40 ? (1, 20) : (Math.Max(1, v - 4), Math.Min(20, v + 3)); }
            if (p.Injured || i % 17 == 0) { p.Injured = true; d.Hurt = "Sprained ankle ligaments"; d.Back = i % 2 == 0 ? 17 : 74; }
            d.Permit = i % 9 == 0 ? "Unlikely" : "Not needed"; d.Allowed = i % 9 == 0 ? -1 : 1; d.Joins = i % 11 == 0 ? -1 : i % 3 == 0 ? 1 : i % 3 == 1 ? 0 : i % 2 == 0 ? 2 : null; d.Person = new[] { "Professional", "Fairly Determined", "Balanced", "Model Citizen" }[i % 4];
            if (!p.Ours && p.Mins < 0) p.Mins = 400 + i * 83 % 1900;
        }
        f.Told = Told.Attributes | Told.Known | Told.Back | Told.Permit | Told.Joins | Told.Person;
        foreach (var n in f.Needs) { n.Read = true; f.Crowds[n.At.Key] = new Crowd { All = 180 + n.At.Mask % 97 * 3 }; }
        int h = 0; foreach (var p in f.Found) if ((p.By & (By.Focus | By.Scouts)) != 0 && f.Hunts.Count > 0) { p.By |= By.Focus; p.Hunts.Add(f.Hunts[h++ % Math.Min(4, f.Hunts.Count)]); if (h % 3 == 0) p.Scouted = true; }
        foreach (var p in f.Found.Where((_, j) => j % 13 == 5)) { p.Free = true; p.Club.Name = p.Club.Raw = ""; p.Lo = p.Hi = double.NaN; p.ValueText = ""; }
    }
    internal static List<LeaguePick.Entry> World()
    {
        var l = new List<LeaguePick.Entry>(); int at = 0;
        foreach (var (nation, con, names) in new[] { ("Netherlands", "Europe", "Eredivisie|Eerste Divisie"), ("England", "Europe", "Premier League|Championship|League One|League Two"), ("Spain", "Europe", "First Division|Second Division"), ("Germany", "Europe", "Bundesliga|2. Bundesliga|3. Liga"), ("Italy", "Europe", "Serie A|Serie B"), ("France", "Europe", "Ligue 1|Ligue 2"), ("Portugal", "Europe", "Primeira Liga"), ("Belgium", "Europe", "Pro League|Challenger League"), ("Brazil", "South America", "Serie A|Serie B"), ("Argentina", "South America", "Primera Divisi\u00f3n") })
            foreach (string s in names.Split('|')) l.Add(new LeaguePick.Entry { Name = s, Nation = nation, Continent = con, At = at++, Rep = 9000 - at * 137, Place = at, Ours = at == 2 });
        LeaguePick.Keys(l); return l;
    }
    internal static RecruitView View(string pos = "DM-L", string tab = "find", Action<FindView> more = null)
    {
        var v = new RecruitView { Pos = pos, Of = (id, key) => Trainings.Says("p" + int.Parse(id.Substring(2)) % 25, key), Known = (_, _) => true }; v.Find.Tab = tab; v.Find.Leagues = World(); foreach (var e in v.Find.Leagues.Take(12)) v.Find.Picked.Add(e.Key); more?.Invoke(v.Find); return v;
    }
    internal static Recruiting Full()
    {
        var f = Recruits.Full(); int s = 700;
        foreach (var (mask, by, age, now, could, lo, hi, score, grade) in new[] { (128, By.Scouts, 23, 3.5, 3.5, 6.5, 8.0, 66, "A-"), (128, By.Data, 26, 3, 3, 2.8, 3.6, 79, ""), (128, By.Shortlist, 28, 3, 3, 4, 4.8, 61, ""), (128, By.Scouts, 19, 3, 4.5, 5, 7, 58, "B+"), (128, By.Scouts, 20, 2.5, 4.5, 7, 8.5, 63, "B"), (128, By.Data, 22, 2.5, 3, 3.8, 5, 84, ""), (128, By.Data, 24, 3, 3.5, 2.1, 2.9, 71, ""),
            (64, By.Scouts, 24, 3.5, 4, 3, 4, 70, "A"), (32, By.Data, 22, 3.5, 4.5, 4, 6, 77, ""), (16384, By.Scouts, 21, 4, 4.5, 7, 9, 69, "A-") })
            Recruits.Found(f, s++, mask, by, age, now, could, 2034 + s % 3, 6 + s % 9, lo, hi, score, grade, grade == "" ? -1 : s % 6);
        RecruitRule.Settle(f); RecruitRule.Share(f); Deepen(f, (p, i) => i % 5 == 0 ? 30 : i % 4 == 0 ? 72 : 88 + i % 12); return f;
    }
    internal static Recruiting Many(int n) { var f = Recruits.Many(n); Deepen(f, (p, i) => i * 13 % 101); f.Purse.Transfer = 46e6; int k = 0; foreach (var p in f.Found) if (++k % 7 == 0) { p.Now = p.Could = default; p.Grade = ""; p.More.Known = 8; p.More.At.Clear(); } return f; }
    internal static Recruiting Sparse() { var f = Recruits.Sparse(); Deepen(f, (_, _) => 20); f.Crowds.Clear(); f.Told = Told.Attributes; return f; }

    // A tactic nobody is picked in yet, as a new save has it
    internal static Recruiting Nobody() { var f = Full(); var l = Recruits.Eleven(); foreach (var p in l) { p.Id = ""; p.Open = true; } RecruitRule.FromTactic(f, l); RecruitRule.Settle(f); RecruitRule.Share(f); Deepen(f, (p, i) => 92); return f; }

    internal static IEnumerable<(string, Recruiting, RecruitView)> All()
    {
        var full = Full(); var many = Many(160);
        yield return ("find-team", full, View("")); yield return ("find-team-many", many, View("")); yield return ("find-team-sparse", Sparse(), View("")); yield return ("find-empty", new Recruiting(), View("")); var nobody = Nobody(); yield return ("find-team-nobody", nobody, View("")); yield return ("find-nobody", nobody, View("DC-R"));
        yield return ("find-full", full, View()); yield return ("find-many", many, View("ST")); yield return ("find-keeper", full, View("GK")); yield return ("find-left", many, View("DC-L")); yield return ("find-dear", full, View("ST"));
        for (int i = 1; i < 4; i++) { int k = i; yield return ("find-show-" + i, many, View("ST", more: q => q.Show = k)); } yield return ("find-sparse", Sparse(), View("ST", more: q => { q.Leagues.Clear(); q.Picked.Clear(); }));
        yield return ("find-all", many, View("DC-C", more: q => { q.Cuts = Cut.None; q.Want = Want.Future; q.W = new[] { 0, 1, 2, 3, 3 }; }));
        foreach (string open in new[] { "leagues", "role", "out", "when", "fee", "age", "more" }) yield return ("find-open-" + open, full, View(more: q => q.Open = open));
        var few = Full(); foreach (var n in few.Needs) { n.Read = false; n.Targets.RemoveRange(Math.Min(2, n.Targets.Count), Math.Max(0, n.Targets.Count - 2)); foreach (var p in n.Targets) { p.More.In = false; p.More.Known = double.NaN; p.More.At.Clear(); } } few.Crowds.Clear(); few.Told = Told.None; yield return ("find-few", few, View()); yield return ("find-team-few", few, View(""));
        var cols = View("DM-L"); foreach (string k in new[] { "club", "ends", "a:pace", "nation" }) cols.Cols.Turn(FindPlan.OfFind, k); cols.Pick = new ColPick { Open = true, X = 900, Y = 230, Col = "club", Group = "Contract" }; yield return ("find-cols", many, cols);
        var ids = full.Of("DM-L").Targets.Select(p => p.Id).ToList(); for (int i = 0; i < 4; i++) { int k = i; yield return ("compare-" + i, full, View("DM-L", "compare", q => q.With.AddRange(ids.Take(k)))); }
        var st = many.Of("DC-C").Targets.Select(p => p.Id).Take(3).ToList(); yield return ("compare-many", many, View("DC-C", "compare", q => { q.With.AddRange(st); q.Mine = 2; }));
        yield return ("scouts-full", full, View(tab: "scouts")); yield return ("scouts-many", many, View(tab: "scouts")); yield return ("scouts-sparse", Sparse(), View(tab: "scouts")); yield return ("scouts-empty", new Recruiting(), View(tab: "scouts"));
    }
    // as a 16:9 screen has them: with the side list as a strip of pictures, and open
    internal static IEnumerable<(string, Bx)> Wide() => Pages(1650, 889).Select(q => (q.Item1 + "-169", q.Item2)).Concat(Pages(1483, 889).Select(q => (q.Item1 + "-169open", q.Item2)));
    internal static IEnumerable<(string, Bx)> Pages(float w = 2061, float h = 889) { foreach (var (n, f, v) in All()) { var (lw, lh) = FindPlan.Least(v.Find.Tab); yield return (n, FindPlan.Build(f, v, Math.Max(w, lw), Math.Max(h, lh))); } }
}
