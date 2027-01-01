using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// Made-up clubs for the recruitment pages (tests: RecruitRuleTests, RecruitPagesTests; pictures: Program.cs). Full: a tactic, 25
// players, lent ones, targets from every source, deals. Sparse: seven players, one target, no scouts. Empty: FM has said nothing yet.
internal static class Recruits
{
    private static readonly string[] First = { "Aldo", "Bram", "Cis", "Dario", "Emre", "Finn", "Goran", "Henk", "Ivo", "Juan Fernando", "Karel", "Luka", "Mats", "Nico", "Olivier", "Pavel", "Quim", "Rens", "Stijn", "Teun", "Udo", "Vito", "Wim", "Xander", "Yari", "Zeno" };
    private static readonly string[] Names = { "van der Heuvelen", "Brandt", "Castellanos", "Dekker", "Engels", "Fontaine", "Grabowski-Lindqvist", "Hofman", "Ito", "Janssens", "Kowalczyk", "Lund", "Moretti", "Novak", "Okafor", "Petrov", "Quiroga", "Rasmussen", "Silva", "Tanaka", "Ulmer", "Vink", "Wouters", "Yilmaz", "Zeman" };
    private static readonly string[] Clubs_ = { "FC Oosterdam", "Sportclub Weesp", "Borussia Kleve", "Union Saint-Laurent-du-Var", "Real Almansa", "Kirkford Town", "Brakel", "Slavia Brno" };
    private static readonly int[] Marks = { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14 };

    private static Prospect P(int seed, int mask, double age, double now, double could, int endYear, double wage, int score = -1, bool ours = false)
    {
        var p = new Prospect { Id = "l:" + seed, Mask = mask, Words = Posn.Of(mask).Pill, Group = Posn.Of(mask).Group, Age = age, End = endYear > 0 ? (endYear, 6, 30) : default, Wage = wage * 1000, WageText = $"\u00a3{wage}K p/w", Ours = ours, Score = score, League = "Eerste Klasse", Peers = 22 };
        p.Tag = "x";
        p.P.Name = p.P.Raw = First[seed % First.Length] + " " + Names[(seed * 7 + 3) % Names.Length]; p.P.Ref = "";
        p.Club.Name = p.Club.Raw = ours ? "Our Club" : Clubs_[seed % Clubs_.Length];
        if (now >= 0) { p.Now = DealRule.Stars.Halves(now * 2, now * 2); p.Could = DealRule.Stars.Halves(could * 2, could * 2); }
        if (score >= 0)
        {
            p.W = new int[18]; p.Pct = new int[18]; p.Vals = Enumerable.Range(0, 60).Select(i => 0.07f * ((seed + i) % 40)).ToArray(); p.Mins = 300 + seed * 37 % 900;
            for (int i = 0; i < 18; i++) { p.W[i] = Marks.Contains(i) && (i + seed) % 5 != 0 && i > 1 ? 1 + i % 3 : 0; p.Pct[i] = i == 14 ? -1 : Math.Clamp(score + (seed * 31 + i * 47) % 60 - 30, 0, 100); }
        }
        else if (seed % 4 == 3 && !ours) p.NoData = RecruitRule.Reading; else p.Mins = seed % 4 == 2 ? 0 : 20 + seed * 53 % 279;      // no score: being read, or under 300 minutes
        return p;
    }
    private static Prospect T(int seed, int mask, By by, double age, double now, double could, int end, double wage, double lo, double hi, int score = -1, string grade = "", int days = -1)
    {
        var p = P(seed, mask, age, now, could, end, wage, score);
        p.By = by; p.Lo = lo * 1e6; p.Hi = hi * 1e6; p.Grade = grade; p.Days = days;
        p.ValueText = lo == hi ? $"\u00a3{lo}M" : $"\u00a3{lo}M \u2013 \u00a3{hi}M";
        return p;
    }

    internal static void Found(Recruiting f, int seed, int mask, By by, double age, double now, double could, int end, double wage, double lo, double hi, int score, string grade, int days) => RecruitRule.Join(f, T(seed, mask, by, age, now, could, end, wage, lo, hi, score, grade, days));

    private static readonly string[] Figures = { "xG", "Shots", "xA", "Key passes", "Crosses", "Prog. passes", "Dribbles", "Passes", "Pass %", "Pressures", "Poss. won", "Tackles", "Interceptions", "Headers won", "Header %", "xG prevented", "Save %", "Clean sheets" };

    // every page with every club, at the size of the owner's screen beside the side list, and at the least Outlier's takes
    internal static IEnumerable<(string, Bx)> Pages(float w = 2061, float h = 889)
    {
        foreach (var (n, f, v) in All()) yield return ("targets-" + n, TargetsPlan.Build(f, v, w, h));
        yield return ("data-cols", Data(w, h, false)); yield return ("data-cols-alone", Data(w, h, true));
        foreach (var (n, f, v) in All()) if (n is not ("scouted" or "nobody")) { yield return ("scouting-" + n, ScoutingPlan.Build(f, v, w, h)); yield return ("deals-" + n, DealsPlan.Build(f, v, w, h)); }
        foreach (var (n, f, v) in Offers()) yield return ("deals-" + n, DealsPlan.Build(f, v, w, h));
    }

    internal static Recruiting Full()
    {
        var f = new Recruiting { Club = "Our Club", Formation = "5-2-2-1", Today = (2033, 10, 6), OwnIn = true, FoundIn = true, HuntsIn = true, ScoutsIn = true, DealsIn = true, WantedIn = true, ListIn = true };
        var m = f.Purse; m.Sign = "\u00a3"; m.Per = "p/w"; m.Transfer = 9.17e6; m.Wages = 125e3; m.Scouting = 270e3; m.Window = "Opens 4 January"; m.WindowDays = 90; m.KeepsPercent = 25; m.ScoutedThisSeason = 126e3; m.ScoutedThisMonth = 30e3; m.Range = "World";
        m.WagesAfter = 122.7e3;
        foreach (var (mask, places) in new[] { (1, 1), (16, 3), (32, 1), (64, 1), (128, 2), (8192, 2), (16384, 1) }) f.Needs.Add(new Need { Mask = mask, At = Posn.Of(mask), Places = places });
        int s = 1;
        void O(int mask, double age, double now, double could, int end, double wage, int score = -1, Action<Prospect> more = null) { var p = P(s++, mask, age, now, could, end, wage, score, true); more?.Invoke(p); f.Own.Add(p); }
        O(1, 22, 3.5, 4, 2038, 24.5, 81); O(1, 22, 2.5, 4, 2037, 11.5, 25); O(1, 26, 1.5, 2, 2034, 10.75);
        O(16, 22, 4, 4.5, 2038, 125, 71); O(16, 22, 3.5, 4.5, 2038, 51, 58); O(16, 20, 3, 4, 2036, 18.5, 44); O(16, 22, 3, 3.5, 2036, 45.5, 62); O(16, 22, 3, 3.5, 2036, 45);
        O(16, 22, 2.5, 3, 2037, 16, -1, p => p.LoanOut = true); O(16, 21, 2.5, 3.5, 2037, 14, -1, p => p.LoanOut = true); O(16, 19, 3, 3.5, 2037, 9, -1, p => p.LoanOut = true); O(16, 19, 3, 3.5, 2037, 8, -1, p => p.LoanOut = true); O(16, 19, 3, 3, 2036, 7, -1, p => p.LoanOut = true);
        O(32, 21, 3, 5, 2038, 17.25, 55); O(32, 21, 3, 4, 2036, 25.5, 49);
        O(64, 22, 3, 4.5, 2038, 65, 52, p => p.Injured = true); O(64, 21, 2.5, 4.5, 2038, 18);
        O(128, 20, 3, 5, 2036, 53, 43); O(128, 19, 2.5, 4.5, 2038, 13.5, 65); O(128, 22, 2.5, 3.5, 2038, 11.5, 44); O(128, 22, 2.5, 3, 2038, 20); O(128, 21, 2.5, 3.5, 2036, 12, -1, p => p.LoanOut = true);
        O(8192, 21, 4.5, 4.5, 2037, 75, 88); O(8192, 21, 4.5, 4.5, 2037, 60, 79); O(8192, 18, 2, 4.5, 2038, 10); O(8192, 20, 2, 4, 2037, 12);
        O(16384, 21, 4, 5, 2037, 100, 91); O(16384, 21, 2.5, 4, 2037, 15, 30); O(16384, 22, 2.5, 3, 2036, 18, -1, p => p.LoanOut = true); O(16384, 22, 2.5, 3, 2035, 15, -1, p => p.LoanOut = true);
        for (int i = 0; i < 6; i++) f.Own[i * 3 + 3].Suitors = i < 1 ? 3 : i < 3 ? 2 : 1;
        foreach (var o in f.Own) { o.Lo = 40e6 + o.Age * 1e6; o.Hi = o.Lo + 16e6; o.ValueText = $"\u00a3{o.Lo / 1e6:0}M \u2013 \u00a3{o.Hi / 1e6:0}M"; }
        void F(Prospect p) => RecruitRule.Join(f, p);
        s = 60;
        F(T(s++, 128, By.Data, 20, -1, -1, 2035, 25.7, 16, 21, 76)); F(T(s++, 128, By.Data, 27, -1, -1, 2035, 13.1, 12, 15, 75)); F(T(s++, 128, By.Data | By.Shortlist, 32, -1, -1, 2034, 16.4, 10, 13, 73)); F(T(s++, 128, By.Data, 29, -1, -1, 2036, 20.1, 16, 21, 70));
        F(T(s++, 128, By.Scouts, 18, 2, 5, 2037, 10.7, 4.3, 4.3, -1, "A-", 0)); F(T(s++, 128, By.Data, 30, -1, -1, 2037, 7.4, 3.4, 4.5, 65)); F(T(s++, 128, By.Focus, 22, 2.5, 3, 2036, 60, 41, 41, -1, "C+", 1)); F(T(s++, 128, By.Shortlist, 18, -1, -1, 2036, 4.2, 70, 84));
        F(T(s++, 64, By.Data, 24, -1, -1, 2036, 11, 6, 8, 71));
        F(T(s++, 4, By.Scouts, 25, 2.5, 2.5, 2038, 27.5, 15, 15, 72, "A-", 8)); F(T(s++, 32, By.Scouts, 20, 2, 4, 2037, 14.6, 15, 15, -1, "B-", 0)); F(T(s++, 256, By.Scouts, 26, 2, 2.5, 2035, 18.9, 9.8, 9.8, -1, "A-", 3));
        F(T(s++, 16, By.Data, 24, -1, -1, 2036, 31, 22, 27, 90)); F(T(s++, 16, By.Scouts, 27, 2, 2.5, 2038, 49.7, 7.4, 7.4, -1, "B+", 3)); F(T(s++, 16, By.Scouts, 26, 3, 3, 2036, 74.5, 41, 56, -1, "B-", 4));
        F(T(s++, 16384, By.Data, 23, -1, -1, 2037, 44, 38, 45, 93)); F(T(s++, 16384, By.Scouts, 28, 3, 3, 2037, 110, 47, 47, -1, "A-", 0)); F(T(s++, 16384, By.Scouts, 29, 3, 3, 2037, 82, 31, 47, -1, "A-", 0));
        F(T(s++, 8192, By.Data, 22, -1, -1, 2038, 58, 60, 70, 94)); F(T(s++, 8192, By.Scouts, 26, 2.5, 2.5, 2036, 26.8, 19, 19, 62, "B-", 5)); F(T(s++, 8192, By.Scouts, 25, 3, 3, 2036, 88.7, 27, 40, -1, "B-", 0)); F(T(s++, 2048, By.Scouts, 18, 2, 4.5, 2036, 5.8, 9.2, 10.5, -1, "A-", 9));
        f.Hunts.Add(new Hunt { Name = "Central Europe", Where = "Any position", Who = "2 scouts", Found = 7, State = "Plenty of finds" }); f.Hunts.Add(new Hunt { Name = "Netherlands", Where = "Left wing-back", Mask = 64, Who = "1 scout", Found = 3, State = "A few finds" });
        f.Hunts.Add(new Hunt { Name = "VriendenLoterij Eredivisie and Keuken Kampioen Divisie", Where = "Any position", Who = "1 scout", Found = 2, State = "A few finds" }); f.Hunts.Add(new Hunt { Name = "Tweede Divisie", Where = "Any position", Who = "1 scout", Found = 0, State = "Nothing found yet", Struggling = true });
        for (int i = 0; i < 10; i++) { var c = new Spotter { Ability = 17 - i % 8, Potential = 16 - i % 5, Tasks = i < 5 ? 1 : 0 }; if (i < 5) c.On.Add(f.Hunts[i % 4].Name); c.P.Name = c.P.Raw = First[(i * 5 + 2) % 26] + " " + Names[(i * 3 + 1) % 25]; c.P.Ref = ""; f.Scouts.Add(c); }
        f.Us.Name = f.Us.Raw = "Our Club";
        Dealing D(Prospect p, bool into, int code, string fee, double sum, string more = "", bool answer = false, string club = "", params (string, string)[] terms)
        {
            var d = new Dealing { Id = "o" + f.Deals.Count, In = into, Code = code, Fee = fee, Sum = sum, FeeMore = more, Answer = answer, Tag = "x" };
            Copy(p, d.P); d.Club.Name = into ? p.Club.Name : club; d.Terms.Add(("Fee", fee)); d.Terms.AddRange(terms.Select(q => OfferRule.Clause(q.Item1, q.Item2))); f.Deals.Add(d); return d;
        }
        void After(Dealing d, params string[] clubs) { d.P.Clubs.Clear(); foreach (string c in clubs) d.P.Clubs.Add(new Named(c)); d.P.Suitors = clubs.Length; }
        After(D(f.Found[5], true, 1, "\u00a33.5M", 3.5e6, "\u00a31M in add-ons", false, "", ("After 20 league games", "\u00a3500K"), ("After 10 international caps", "\u00a3500K"), ("Percentage of next sale", "15%"), ("Friendly match", "Yes")), "Real Almansa", "Kirkford Town");
        // as FM says its clauses, once in the name and once in the value (the owner's pictures of 28 Dec)
        After(D(f.Found[4], true, 8, "\u00a34.3M (\u00a321.8M)", 4.3e6, "\u00a330K p/w", false, "", ("Instalments (12 monthly)", "\u00a39,000,000 over 3 Instalments"), ("After League Appearances", "\u00a32,400,000 after 20 league appearances"),
            ("After International Appearances", "\u00a32,500,000 after 1 international appearance"), ("Minimum League Goals", "\u00a33,600,000 after 10 league goals"), ("Percentage of profit", "20%")), "Slavia Brno");
        var loan = D(f.Found[9], true, 3, "40% of wages", double.NaN, "", false, "", ("Share of wages", "40%"), ("Fee for each month", "\u00a320K"), ("Option to buy", "\u00a36M"), ("Can play against own club", "No")); loan.Loan = true; loan.Length = "to 30 June 2034"; loan.Wage = 6e3;
        var sold = (("After 30 league games", "\u00a34M"), ("Percentage of next sale", "25%"), ("Paid over", "24 months"), ("Lent back until", "30 June 2034"));
        After(D(f.Own[16], false, 1, "\u00a358M", 58e6, "\u00a34M in add-ons", true, "Kirkford Town", sold.Item1, sold.Item2, sold.Item3, sold.Item4), "Kirkford Town", "Real Almansa", "Borussia Kleve");
        After(D(f.Own[16], false, 1, "\u00a361M (\u00a370.5M)", 61e6, "", true, "Real Almansa", ("Instalments (12 monthly)", "\u00a36,500,000 over 3 Instalments"), ("After International Appearances", "\u00a32,500,000 after 10 international appearances"), ("Relegation", "\u00a3500,000 if the club stays in the Premier Division")), "Kirkford Town", "Real Almansa", "Borussia Kleve");
        var lend = D(f.Own[16], false, 1, "\u00a31.2M", double.NaN, "100% of wages", true, "Borussia Kleve", ("Share of wages", "100%"), ("Fee for each month", "\u00a3150K"), ("Option to buy", "\u00a359M")); lend.Loan = true; lend.Length = "to 30 June 2034";
        var going = D(f.Own[13], false, 8, "\u00a312.5M", 12.5e6, "\u00a32M in add-ons", false, "Union Saint-Laurent-du-Var", ("After 40 league games", "\u00a32M"), ("After International Appearances", "\u00a32,500,000 after 10 international appearances"), ("Relegation", "\u00a3500,000 if the club stays in the Premier Division")); going.P.Lo = 10e6; going.P.Hi = 13e6; going.P.ValueText = "\u00a310M \u2013 \u00a313M";
        var no = D(f.Found[7], true, 4, "\u00a351M", 51e6); no.Status = "Offer rejected";
        foreach (var o in f.Own) { for (int i = 0; i < o.Suitors; i++) o.Clubs.Add(new Named(Clubs_[(i * 3 + (int)o.Age) % 8])); }
        for (int i = 0; i < 9; i++) { var w = new Wanted { Words = Posn.All[i + 1].Pill, Mask = Posn.All[i + 1].Mask, As = i % 2 == 0 ? "Regular Starter" : "Squad Player", Count = 12 - i }; w.Club.Name = Clubs_[i % 8]; f.Wanted.Add(w); }
        f.WantedAll = 38; f.LeagueDeals = 74; f.LeagueSpent = 470e6;
        f.ClubRef = f.TeamRef = "x"; f.Measures = Figures;
        RecruitRule.Settle(f); RecruitRule.Share(f);
        return f;
    }
    private static void Copy(Prospect a, Prospect b)
    {
        b.Id = a.Id; b.Tag = a.Tag; b.P.Name = a.P.Name; b.P.Raw = a.P.Raw; b.P.Ref = ""; b.Mask = a.Mask; b.Words = a.Words; b.Age = a.Age; b.Wage = a.Wage; b.WageText = a.WageText; b.ValueText = a.ValueText; b.Lo = a.Lo; b.Hi = a.Hi; b.Club.Name = a.Club.Name; b.Group = a.Group; b.End = a.End; b.Now = a.Now; b.Could = a.Could; b.Score = a.Score; b.Pct = a.Pct; b.W = a.W; b.Mins = a.Mins; b.League = a.League; b.Peers = a.Peers; b.Grade = a.Grade;
    }

    internal static Recruiting Sparse()
    {
        var f = new Recruiting { Club = "Our Club", Today = (2026, 7, 3), OwnIn = true, FoundIn = true, HuntsIn = true, ScoutsIn = true, DealsIn = true, WantedIn = true, ListIn = true };
        f.Purse.Sign = "\u20ac"; f.Purse.Per = "p/w"; f.Purse.Transfer = 0; f.Purse.Wages = -1200;
        int s = 5;
        foreach (int m in new[] { 1, 16, 16, 128, 1024, 4096, 16384 }) f.Own.Add(P(s++, m, 31, s % 2 == 0 ? 2 : -1, 2, s % 3 == 0 ? 0 : 2027, 0.45, -1, true));
        RecruitRule.Join(f, T(90, 16384, By.Shortlist, double.NaN, -1, -1, 0, double.NaN, double.NaN, double.NaN));
        f.Found[0].ValueText = ""; f.Found[0].WageText = "";
        f.ClubRef = f.TeamRef = "x"; f.Measures = Figures;
        RecruitRule.Settle(f); RecruitRule.Share(f);
        return f;
    }
    // As the career of the 0.10.22 test: every position with many reports, some players found without one, 18 scouts, seven focuses,
    // two of them dated repeats, and FM saying nothing about the reports' days
    internal static Recruiting Many(int reports)
    {
        var f = Full();
        f.Found.Clear(); foreach (var n in f.Needs) n.Targets.Clear();
        f.Deals.Clear(); f.Hunts.Clear(); f.Scouts.Clear();
        int[] masks = { 1, 16, 32, 64, 128, 8192, 16384, 4, 256, 2048 };
        string[] grades = { "A", "A-", "B+", "B", "B-", "C+", "C", "C-", "D", "E" };
        for (int i = 0; i < reports + (reports > 9 ? 10 : 0); i++)
        {
            bool graded = i < reports; double lo = 3 + i * 7 % 60, hi = i % 3 == 0 ? lo : lo + 6;
            RecruitRule.Join(f, T(300 + i, masks[i * 3 % masks.Length], i % 2 == 0 ? By.Scouts : By.Focus, 18 + i * 5 % 15, graded ? 1.5 + i % 6 * 0.5 : -1, 2 + i % 7 * 0.5, 2034 + i % 5, 4.5 + i * 13 % 90, lo, hi, i % 4 == 0 ? 40 + i : -1, graded ? grades[i * 3 % 10] : ""));
        }
        if (reports < 10) for (int i = 0; i < 9; i++) RecruitRule.Join(f, T(400 + i, masks[i * 3 % masks.Length], i % 3 == 0 ? By.Shortlist : By.Data, 19 + i, -1, -1, 2034 + i % 4, 6 + i * 4, 4 + i * 3, 4 + i * 5, i % 3 == 0 ? -1 : 60 + i * 3));
        foreach (var (name, where, who, n, state) in new[] { ("Central Europe", "Central Europe", "Roel Wessel", 15, "In Progress"), ("Netherlands", "Netherlands", "Roel Wessel", 3, "In Progress"), ("VriendenLoterij Eredivisie", "Eredivisie", "Daan Ashford", 2, "In Progress"), ("Keuken Kampioen Divisie", "Keuken Kampioen Divisie", "Daan Ashford", 0, "In Progress"), ("Tweede Divisie", "Tweede Divisie", "Daan Ashford", 0, "Not Started"), ("VriendenLoterij Eredivisie (4/10/2033)", "Eredivisie", "Daan Ashford", 1, "Completed"), ("Tweede Divisie (4/10/2033)", "Tweede Divisie", "Daan Ashford", 0, "Completed") })
            f.Hunts.Add(new Hunt { Name = name, Where = where, Who = who, Found = n, State = state, Struggling = n == 0 && state == "In Progress", Done = state == "Completed" });
        for (int i = 0; i < 18; i++)
        {
            var c = new Spotter { Ability = 19 - i * 3 % 9, Potential = 20 - i * 5 % 8, Tasks = i == 4 ? 2 : i == 9 ? 1 : 0 };
            c.P.Name = c.P.Raw = i == 4 ? "Roel Wessel" : i == 9 ? "Daan Ashford" : First[(i * 5 + 2) % 26] + " " + Names[(i * 3 + 1) % 25]; c.P.Ref = "";
            if (i == 4) { c.On.Add("Central Europe"); c.On.Add("Netherlands"); } else if (i == 9) c.On.Add("VriendenLoterij Eredivisie");
            f.Scouts.Add(c);
        }
        RecruitRule.Settle(f); RecruitRule.Share(f);
        return f;
    }
    internal static Recruiting Empty() => new();

    // Deals beyond the usual: one offer and no other, each of the others chosen, one kind only, more offers than the list holds
    internal static IEnumerable<(string Name, Recruiting F, RecruitView V)> Offers()
    {
        for (int i = 0; i < 6; i++) { var a = Full(); yield return ("chosen" + i, a, new RecruitView { Offer = RecruitRule.ByPlayer(a.Deals)[i].Key }); }
        foreach (string s in new[] { "need", "in", "out" }) yield return ("only-" + s, Full(), new RecruitView { Show = s });
        var one = Full(); one.Deals.RemoveRange(1, one.Deals.Count - 1); one.Deals[0].Terms.RemoveRange(1, 4); one.Deals[0].FeeMore = "";
        yield return ("one", one, new RecruitView());
        var none = Full(); none.Deals.Clear(); yield return ("none", none, new RecruitView());
        foreach (int n in new[] { 2, 4, 6 })
        {
            var a = Full(); var mine = a.Deals.FindAll(d => d.P.Id == a.Own[16].Id); int k = 0;
            while (mine.Count > n) { a.Deals.Remove(mine[^1]); mine.RemoveAt(mine.Count - 1); }
            while (mine.Count < n) { var o = new Dealing { Id = "m" + k, Fee = $"\u00a3{50 + k}M", Sum = (50 + k) * 1e6, Code = k == 1 ? 8 : 1, Answer = k != 1, Tag = "x" }; Copy(a.Own[16], o.P); o.Club.Name = Clubs_[3 + k++]; o.Terms.Add(("Fee", o.Fee)); o.Terms.Add(("Percentage of next sale", "10%")); a.Deals.Add(o); mine.Add(o); }
            yield return ("offers" + n, a, new RecruitView { Offer = RecruitRule.ByPlayer(a.Deals).Find(b => !b.In && b.Offers.Count > 1).Key });
        }
        // answered: four offers for one player, each another way, one of them gone from FM's lists; then every other offer that can be, with each of them chosen
        {
            var a = Full(); var mine = a.Deals.FindAll(d => d.P.Id == a.Own[16].Id); int k = 0;
            while (mine.Count < 4) { var o = new Dealing { Id = "m" + k, Fee = $"\u00a3{50 + k}M", Sum = (50 + k) * 1e6, Code = 1, Answer = true, Tag = "x" }; Copy(a.Own[16], o.P); o.Club.Name = Clubs_[3 + k++]; o.Terms.Add(("Fee", o.Fee)); a.Deals.Add(o); mine.Add(o); }
            foreach (var d in mine) { d.Code = 1; d.Answer = true; }
            var its = RecruitRule.Ordered(mine);
            its[0].Reply = Reply.Accepted; its[0].CanAccept = false; its[1].Reply = Reply.Rejected; its[1].Left = true; its[2].Reply = Reply.Stalled; its[2].CanStall = false;
            for (int i = 0; i < 4; i++) its[i].Place = i + 1;
            yield return ("given-four", a, new RecruitView { Offer = RecruitRule.ByPlayer(a.Deals).Find(b => !b.In && b.Offers.Count > 1).Key });
        }
        for (int c = 0; c < 4; c++)
        {
            var a = Full(); int k = 0;
            foreach (var d in a.Deals) { d.Place = ++k; if (!RecruitRule.Where(d).Over) d.Reply = d.Answer ? (k % 2 == 0 ? Reply.Accepted : Reply.Rejected) : Reply.Ended; }
            yield return ("given-" + c, a, new RecruitView { Offer = RecruitRule.ByPlayer(a.Deals)[c].Key });
        }
        var lots = Full(); foreach (var d in lots.Deals.ToList()) for (int i = 1; i < 4; i++) { var o = new Dealing { Id = d.Id + "-" + i, In = d.In, Code = d.Code, Fee = d.Fee, Sum = d.Sum, FeeMore = d.FeeMore, Loan = d.Loan, Length = d.Length, Status = d.Status, Tag = "x" }; Copy(d.In ? lots.Found[10 + i] : lots.Own[i], o.P); o.Club.Name = d.Club.Name; for (int k = 0; k < 14; k++) o.Terms.Add(($"After {k * 5 + 5} league games", "\u00a3250K")); lots.Deals.Add(o); }
        yield return ("lots", lots, new RecruitView());
    }

    internal static IEnumerable<(string Name, Recruiting F, RecruitView V)> All()
    {
        Recruiting full = Full();
        yield return ("full", full, new RecruitView { Pos = "DM", Sel = full.Found[0].Id });
        yield return ("scouted", full, new RecruitView { Pos = "ST", Sel = full.Of("ST").Targets.First(t => !t.HasData).Id, ByStars = true });
        yield return ("nobody", full, new RecruitView { Pos = "GK" });
        yield return ("many", Many(37), new RecruitView());
        yield return ("few", Many(4), new RecruitView());
        yield return ("sparse", Sparse(), new RecruitView());
        yield return ("empty", Empty(), new RecruitView());
        yield return ("cols-menu", full, Chose(false, "score", "Stats: creating", "found", "age", "club", "ability", "score", "scouts", "rank", "value", "wage", "ends"));
        yield return ("cols-alone", full, Chose(true, null, "", "found", "age", "position", "club", "ability", "score", "scouts", "rank", "value", "wage", "expires", "s:xg", "s:xa", "s:pas%", "a:pace", "a:passing", "personality", "average"));
        yield return ("cols-few", full, Chose(false, null, "", "score", "a:pace", "nation"));
        yield return ("cols-name", full, Chose(true, "", "Physical"));
    }
    // The list with other columns than its own, and the menu of them
    internal static RecruitView Chose(bool alone, string pick, string group, params string[] keys)
    {
        var l = TargetsPlan.OfTargets; var v = new RecruitView { Pos = "DM", Sort = "score", Of = (id, key) => Trainings.Says("p" + int.Parse(id.Substring(2)) % 25, key), Known = (_, _) => true };
        var o = ScoutingPlan.OfReports; v.PickOf = new ColPick { Open = pick == "score", X = 900, Y = 330, Col = "value", Group = "Contract" }; v.SortOf = "wage"; if (keys.Length > 9) { v.Cols.Turn(o, "a:pace", "age"); v.Cols.Turn(o, "rank"); v.Cols.Turn(o, "found"); v.Cols.Move(o, "for", -1); }
        foreach (var c in v.Cols.Shown(l).Skip(1).ToList()) if (!keys.Contains(c.Key)) v.Cols.Turn(l, c.Key);
        foreach (string k in keys) if (!v.Cols.Has(l, k)) v.Cols.Turn(l, k);
        if (alone) v.Cols.Side(l); if (pick != null) v.Pick = new ColPick { Open = true, X = 900, Y = 160, Col = pick, Group = group }; return v;
    }

    // The data list draws itself in FM (RecruitData): here only its columns' places, with the longest of what stands in them
    private static Bx Data(float w, float h, bool alone)
    {
        var l = DataCols.OfData; var b = new ColumnBook(); b.Comes(l, RecruitPlan.Columns(1454, new[] { 0, 1, 2, 5, 6, 7 }).Select(DataCols.Key).ToList()); foreach (string k in new[] { "s:prog", "s:drb", "s:sh", "height", "sharpness", "morale", "s:cc", "pace" }) if (l.Of(k) != null) b.Turn(l, k); if (alone) { b.Side(l); foreach (string k in new[] { "nation", "best1", "contract", "clause" }) if (l.Of(k) != null) b.Turn(l, k); }
        float tw = alone ? w : w - 396, room = tw - 2 - 24 - 12 - 12; var page = new Bx { W = w, H = h, Fill = 0x1B1F2Bu }; var cols = DataCols.Columns(b.Shown(l), room);
        for (int i = -1; i < 14; i++) foreach (var c in cols)
        {
            var q = l.Of(DataCols.Key(c)); bool right = RecruitPlan.Right(c.Col) || c.Of is { Align: 1 }; float pad = c.Col == RecruitPlan.Col.Measure ? i < 0 ? RecruitPlan.HeadPad : RecruitPlan.FigPad : c.Of is { Align: not 1 } || c.Col == RecruitPlan.Col.Club ? DataCols.ExtraPad : 0;
            string s = i < 0 ? q.Heading : c.Col == RecruitPlan.Col.Measure ? "1.23" : c.Of != null ? "Value " + i : c.Col is RecruitPlan.Col.Player or RecruitPlan.Col.Club ? "Bournemouth" : "25";
            page.Add(new Bx { X = 13 + c.X + pad, Y = 80 + i * 40, W = c.W - pad, H = 20, Text = s, Size = i < 0 ? 13.5f : 15, Align = (sbyte)(right ? 1 : -1), Ink = i < 0 ? 0x9AA0AEu : 0xE8E8EEu });
        }
        if (ColumnMenu.Draw(w, h, b, l, new ColPick { Open = true, X = 700, Y = 300, Col = "club", Group = PlayerCols.Form }, room, 0, "player details") is { } m) page.Add(m); return page;
    }
}
