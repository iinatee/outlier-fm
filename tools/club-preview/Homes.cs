using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// Days to try Home with (also in Outlier.Tests), each in both layouts: the one in the owner's own shot (0.17), the day after a match, the
// summer, everything longer than any likely, a new save with nothing played, no team news and no match, and the page before FM has answered.
internal static class Homes
{
    internal static IEnumerable<(string, Bx)> Pages(float w = 2061, float h = 889)
    {
        foreach (var (n, f) in All())
            for (int d = 0; d < LayoutRule.Home.Names.Length; d++) yield return ($"home-{"abcdef"[d]}-{n}", HomePlan.Build(f, d, w, h));
    }
    // behind the Continue pop-up on a holiday: the news is Outlier's for as long
    internal static IEnumerable<(string, Bx)> Holiday(float w = 2061, float h = 889)
    {
        for (int d = 0; d < 2; d++) yield return ($"home-{"abcdef"[d]}-holiday", HomePlan.Build(All().First().Item2, d, w, h, Continues.Day().News));
    }
    // every card the mouse can bring up on Home, on one page to look at
    internal static IEnumerable<(string, Bx)> Cards() => All().SelectMany(q => Enumerable.Range(0, LayoutRule.Home.Names.Length).SelectMany(d => Every(HomePlan.Build(q.Item2, d, 2061, 889))).Where(b => b.Card != null).Select(b => (q.Item1, b.Card()))
        .GroupBy(x => x.Item1 + Said(x.Item2)).Select(g => g.First()));
    private static IEnumerable<Bx> Every(Bx b) => (b.Kids ?? new()).SelectMany(k => Every(k).Prepend(k));
    private static string Said(Bx b) => string.Join("|", Every(b).Select(k => k.Text));
    internal static IEnumerable<(string, Bx)> CardPages()
    {
        foreach (var g in Cards().GroupBy(c => c.Item1))
        {
            var page = new Bx { W = 2061, H = 1300 }; float x = 14, y = 14, low = 0;
            foreach (var (_, c) in g)
            {
                if (x + c.W > 2047) { x = 14; y += low + 14; low = 0; }
                c.X = x; c.Y = y; c.Key += page.Kids?.Count ?? 0; x += c.W + 14; low = Math.Max(low, c.H); page.Add(c);
            }
            yield return ($"hometip-{g.Key}", page);
        }
    }
    internal static IEnumerable<(string, HomeFacts)> All() => new[] { ("days", Days()), ("after", After()), ("summer", Summer()), ("long", Long()), ("start", Start()), ("none", new HomeFacts { Settled = true, Today = (2033, 7, 1), Us = Side("Roda JC Kerkrade", "roda", 0xE9C31B, 0x15181B) }), ("new", new HomeFacts()) };

    private static Named W(string name, string pic = "", byte kind = 0, string brief = "") => new() { Name = name, Raw = name, Ref = pic, Kind = kind, Brief = brief };
    private static HomeSide Side(string name, string pic, uint a, uint b, string place = "", params int[] form) => new() { Team = W(name, pic), One = a, Two = b, Place = place, Form = form.ToList() };
    private static Game G(string day, string opp, string pic, bool home, string score, string time = "", string comp = "Eredivisie", string ground = "")
    {
        var g = new Game { Day = day, Opp = W(opp, pic), Home = home, Score = score, Over = score != "", Time = time, Comp = W(comp, "", 2), Ground = ground, Result = 2 };
        if (g.Over) g.Result = ClubRead.Result(score);
        return g;
    }
    private static HomeLead L(string what, string value, string who, string pic, uint? ink = null, string note = "") => new() { What = what, Value = value, P = W(who, pic), Ink = ink, Note = note };
    private static Spoke K(double v, double lo, double hi) => new() { Label = "x", Whole = "x", Value = v, Mean = (lo + hi) / 2, Median = (lo + hi) / 2, Low = lo, High = hi };
    private const string Eredivisie = "u ajax Ajax 7 +12 19|u roda Roda_JC_Kerkrade 6 +19 18|d az AZ 7 +13 16|u twente FC_Twente 7 +4 13|d sittard Fortuna_Sittard 7 +4 12|u feye Feyenoord 6 +2 10|d psv PSV_Eindhoven 7 +1 10|u ado ADO_Den_Haag 7 0 10|d gron FC_Groningen 7 -2 10|u heer sc_Heerenveen 7 -8 10|u cambuur Cambuur 7 -5 9|d nac NAC 7 +2 8|u rkc RKC_Waalwijk 7 -4 7|u willem Willem_II 7 -8 6|d nec N.E.C. 7 -6 5|s volendam FC_Volendam 7 -7 4|d gae Go_Ahead_Eagles 7 -8 4|s utrecht FC_Utrecht 7 -9 2";

    private static void Week(HomeFacts f, params string[] days)
    {
        int i = 0;
        foreach (string s in days)
        {
            var p = s.Split(':'); var q = p[0].Split(' ');
            var d = new HomeDay { Name = q[0], No = q[1], Date = $"{q[1]}/10/2033", Today = i == 3, Passed = i < 3 };
            foreach (string n in p[1].Split(',')) d.Sessions.Add(new HomeSession { Name = n.TrimStart('!'), Team = n[0] == '!' ? f.Opp.Team : null, Time = n[0] == '!' ? "16:45" : "", Kind = n[0] == '!' ? 7 : HomePlan.KindOf(n) });
            f.Week.Add(d); i++;
        }
    }

    internal static HomeFacts Days()
    {
        var f = new HomeFacts
        {
            Settled = true, Today = (2033, 10, 6), Colour = 0xE9C31B, League = W("Eredivisie", "", 2), Days = "In 3 days", Meeting = G("1/5/2033", "FC Groningen", "gron", true, "2 - 1"),
            Us = Side("Roda JC Kerkrade", "roda", 0xE9C31B, 0x15181B, "2nd, 18 points", 1, 1, 1, 1, 1), Opp = Side("FC Groningen", "gron", 0x0E8F58, 0xE6ECE9, "9th, 10 points", 1, -1, 1, 1, -1),
            KeyMan = W("Leo Svanb\u00e4ck", "svan"), KeySaid = "5 goals", Transfer = "\u00a39.17M", Spent = "\u00a3299M spent", TransferLeft = 0.03, Wages = "\u00a3125K p/w", Paid = "\u00a31.2M p/w paid", WagesUsed = 0.5,
            Summary = "Roda JC Kerkrade are performing well above average statistically. Roda JC Kerkrade: Takes a very high number of shots per 90 minutes compared to average.",
        };
        foreach (var s in new[] { "Mauricio Reyna out (torn calf)", "Marko Rodi\u0107 out (groin strain)", "Alireza Ghorbani out (broken toe)", "Diego Conesa out (sprained ankle)" }) f.Us.Out.Add(ReportPlan.Read(s, ""));
        foreach (var s in new[] { "Nahuel L\u00f3pez out (foot stress fracture)" }) f.Opp.Out.Add(ReportPlan.Read(s, ""));
        f.Games.AddRange(new[] {
            G("2/9/2033", "Willem II", "c_willem", true, "4 - 0"), G("5/9/2033", "NAC", "c_nac", false, "3 - 0"), G("8/9/2033", "Barcelona", "c_barca", true, "2 - 0"), G("13/9/2033", "Napoli", "c_napoli", false, "2 - 0"), G("18/9/2033", "FC Utrecht", "c_utrecht", true, "2 - 0"),
            G("9/10/2033", "FC Groningen", "gron", false, "", "16:45", ground: "Euroborg"), G("12/10/2033", "Feyenoord", "c_feye", true, "", "20:45"), G("15/10/2033", "PSV Eindhoven", "c_psv", false, "", "19:45"), G("18/10/2033", "Bayern M\u00fcnchen", "c_bayern", false, "", "20:00"),
            G("23/10/2033", "NAC", "c_nac", true, "", "14:30"), G("29/10/2033", "Ajax", "c_ajax", false, "", "19:45"), G("1/11/2033", "Benfica", "c_benfica", true, "", "20:00"), G("5/11/2033", "AZ", "c_az", true, "", "20:00") });
        int n = 0;
        foreach (string r in Eredivisie.Split('|')) { var q = r.Split(' '); n++; f.Table.Add(new CompRow { Pos = n, Move = (sbyte)(q[0] == "u" ? 1 : q[0] == "d" ? -1 : 0), Team = W(q[2].Replace('_', ' '), "c_" + q[1]), Played = q[3], Diff = q[4], Points = q[5], Ours = n == 2, Zone = n < 4 ? 1 : n == 4 ? 2 : n == 16 ? 8 : n > 16 ? 9 : 0 }); }
        f.Leads.AddRange(new[] { L("Best rating", "8.38", "Mauricio Reyna", "f_reyna", 0x4ED67E, "Out 12 days to 5 weeks"), L("Goals", "8", "Renzo", "f_renzo"), L("Assists", "4", "Jasper Willems", "f_willems", null, "Out 3 weeks"), L("Key passes", "14", "Damian Borowicz", "f_borowicz"), L("Clean sheets", "5", "Thabiso Bartlett", "f_bartlett") });
        Week(f, "Mon 3:Physical,Tactical,Rest", "Tue 4:Build Up,Chance Creation,In Possession", "Wed 5:Pressing Trap,Out of Possession,Line Engagement", "Thu 6:Light Recovery,Individual Focus,Rest", "Fri 7:Attacking Corners,Press Resistance,Penalties", "Sat 8:Ball Distribution,Final Third,Defensive Block", "Sun 9:Travel,!FC Groningen,Travel");
        foreach (var (l, v, x, lo, hi) in new[] { ("Goals", 2.83, 0.9, 0.5, 3.0), ("Shots", 18.2, 13, 9, 19), ("xG", 2.4, 1.5, 0.8, 2.5), ("Pass %", 84.0, 80, 72, 88), ("Tackles won %", 71.0, 72, 60, 80), ("xG against", 0.9, 1.5, 0.7, 2.3), ("Conceded", 0.3, 1.5, 0.3, 2.6), ("On target %", 38.0, 36, 28, 44) })
            f.Wheel.Add(new() { Whole = l == "xG against" ? "Expected Goals Against" : l, Label = l == "xG against" ? "xGA" : l, Value = v, Mean = x, Median = x, At = Reports.Shape(v, x, lo, hi, l is "xG against" or "Conceded"), Low = lo, High = hi, Less = l is "xG against" or "Conceded", League = true, Of = 18, Rank = l == "Crosses" ? 17 : 2 });
        double[] made = { 2.3, 2.45, 2.0, 1.6, 1.45, 1.75, 1.9, 1.2, 1.35, 1.3, 1.15, 1.4, 1.1, 1.0, 1.25, 0.9, 0.95, 0.8 }, given = { 1.0, 0.75, 0.95, 1.2, 1.3, 1.1, 1.15, 1.35, 1.5, 1.7, 1.45, 1.4, 1.6, 1.8, 1.55, 1.75, 2.0, 2.1 };
        for (int i = 0; i < f.Table.Count; i++) { double p = double.Parse(f.Table[i].Played); f.Table[i].Xg = made[i % 18] * p; f.Table[i].Xga = given[i % 18] * p; }
        var m = f.More; m.Team = Clubs.Big().Expected;
        HomeScore H(string who, string pic, string pos, int score, params (string, int)[] top) { var o = new HomeScore { P = W(who, pic), Pos = pos, Score = score }; o.Top.AddRange(top); return o; }
        m.Best.AddRange(new[] { H("Thabiso Bartlett", "f_bartlett", "Goalkeeper", 79, ("Save %", 97), ("xG prevented", 94), ("Pass %", 81), ("Clean sheets", 78)), H("Renzo", "f_renzo", "Attacking midfielder", 76, ("Key passes", 99), ("Goals", 96), ("xA", 92), ("Dribbles", 85)),
            H("Ivandro Fl\u00f4r", "f_flor", "Centre-back", 71, ("Interceptions", 93), ("Tackles won %", 88), ("Pass %", 84), ("Headers won %", 72)), H("Yahzion Winklaar", "f_winklaar", "Wing-back", 67, ("Progressive passes", 96), ("Crosses", 87), ("Key passes", 74), ("Sprints", 70)), H("Jos\u00e9 Amorim", "f_amorim", "Striker", 62, ("xA", 99), ("On target %", 83), ("xG", 76), ("Goals", 61)) });
        HomeEnd E(string who, string pic, string when, string wage, bool soon) => new() { P = W(who, pic), When = when, Wage = wage, Soon = soon };
        m.Ends.AddRange(new[] { E("Damian Borowicz", "f_borowicz", "June 2034", "\u00a318.5K p/w", true), E("Louis Breant", "f_breant", "June 2034", "\u00a324K p/w", true), E("Gilberto", "f_gilberto", "June 2034", "\u00a331K p/w", true), E("Moise Vlad Paul", "f_paul", "June 2035", "\u00a342K p/w", false), E("Jasper Willems", "f_willems", "June 2035", "\u00a312K p/w", false), E("Marko Rodi\u0107", "f_rodic", "June 2035", "\u00a39K p/w", false) });
        HomeLine Q(string what, string v, int good = 0, string go = "") => new() { What = what, Value = v, Good = good, Go = go };
        m.Deals.AddRange(new[] { Q("Offers waiting for your answer", "2", -1, "go:deals"), Q("Transfer window", "Closed", 0, "go:deals"), Q("Players your club has found", "50", 0, "go:targets"), Q("On your shortlist", "18", 0, "go:targets"), Q("Recruitment focuses", "5", 0, "go:scouting"), Q("Left to spend on scouting", "\u00a3270K", 0, "go:scouting") });
        m.Mood.AddRange(new[] { Q("The board", "Pleased", 1), Q("The supporters", "Pleased", 1), Q("Job security", "Very secure", 1), Q("Financial Fair Play", "Compliant", 1), Q("Your contract ends", "June 2036"), Q("Empty staff jobs", "3", -1) });
        m.TeamIn = m.EndsIn = m.BestIn = m.ChancesIn = true; m.Balance = "\u00a3148M"; m.BalanceSaid = "In the bank"; m.Forecast = "\u00a312.4M"; m.ForecastSaid = "Loss by the end of June";
        return f;
    }

    internal static HomeFacts After()
    {
        var f = Days();
        f.Today = (2033, 9, 19); f.Opp = Side("FC Utrecht", "c_utrecht", 0xC8202F, 0xE9E9EC, "18th, 2 points", -1, -1, 0, -1, -1);
        f.Made.AddRange(new[] { new HomeMan { P = W("Renzo", "f_renzo"), Said = "2 goals, 8.10" }, new HomeMan { P = W("Jasper Willems", "f_willems"), Said = "1 assist, 7.20" } });
        return f;
    }

    internal static HomeFacts Summer()
    {
        var f = Days();
        f.Today = (2033, 7, 4); f.Games.RemoveRange(0, 5); f.Games.Insert(0, G("15/5/2033", "Ajax", "c_ajax", true, "3 - 1")); f.Games[1].Day = "7/8/2033"; f.Meeting = null;
        f.Us.Place = "Finished 2nd"; f.Window = "The transfer window closes in 61 days."; f.Us.Form = new() { 1, 1, 0, 1, 1 };
        f.New.AddRange(new[] { new HomeMan { P = W("Nicol\u00f2 Capobianco", "f_capobianco"), Said = "From Inter, \u00a367M" }, new HomeMan { P = W("Cristi\u00e1n C\u00e1ceres", "f_cav"), Said = "From San Lorenzo, \u00a314M" } });
        return f;
    }

    // a new save: nothing played, no figures, the week not answered
    internal static HomeFacts Start()
    {
        var f = Days();
        f.Today = (2033, 7, 1); f.Games.RemoveRange(0, 5); f.Games[0].Day = "9/7/2033"; f.Leads.Clear(); f.Wheel.Clear(); f.More = new() { TeamIn = true, EndsIn = true, BestIn = true, ChancesIn = true }; foreach (var q in f.Table) q.Xg = q.Xga = double.NaN; f.Summary = ""; f.Week.Clear(); f.FmWeek = true; f.Meeting = null; f.KeyMan = new(); f.KeySaid = ""; f.Us.Form.Clear(); f.Opp.Form.Clear();
        f.Us.Out.Clear(); f.Opp.Out.Clear(); f.Us.Place = f.Opp.Place = ""; f.Spent = ""; f.TransferLeft = double.NaN;
        return f;
    }

    internal static HomeFacts Long()
    {
        var f = Days();
        const string club = "Borussia Verein f\u00fcr Leibes\u00fcbungen M\u00f6nchengladbach", other = "Wolverhampton Wanderers Football Club 1877", man = "Maximilian-Alexander Schwarzenbergerstein";
        f.Us.Team = W(club, "roda", 0, "M\u00f6nchengladbach"); f.Opp.Team = W(other, "gron"); f.Us.Place = "10th in the UEFA Conference League"; f.Opp.Place = "24th, 108 points"; f.League = W("Regionalliga S\u00fcdwest Relegation Group", "", 2);
        f.Us.One = 0xF4F4F4; f.Us.Two = 0xFFFFFF; f.Opp.One = null; f.Opp.Two = null; f.Colour = 0x101010;
        for (int i = 0; i < 6; i++) f.Us.Out.Add(ReportPlan.Read($"{man} out (damaged posterior cruciate ligaments)", ""));
        for (int i = 0; i < 3; i++) f.Opp.Out.Add(ReportPlan.Read($"{man} doubtful (partially torn groin)", ""));
        f.KeyMan = W(man, "svan"); f.KeySaid = "27 assists";
        for (int i = 0; i < f.Games.Count; i++) { var g = f.Games[i]; g.Opp = W(i % 2 == 0 ? club : other, "", 0, i % 2 == 0 ? "M\u00f6nchengladbach" : "Wolverhampton"); g.Comp = W("UEFA Europa Conference League Qualifying"); if (g.Over) g.Score = "10 - 11"; g.Ground = "Stadion im BORUSSIA-PARK M\u00f6nchengladbach"; }
        f.Meeting.Score = "10 - 11"; f.Meeting.Result = -1; f.Meeting.Day = "28/12/2032";
        foreach (var r in f.Table) { r.Team = W(r.Ours ? club : other + " " + r.Pos, "", 0, r.Ours ? "M\u00f6nchengladbach" : ""); r.Diff = "+108"; r.Points = "108"; r.Played = "38"; }
        for (int i = 19; i <= 30; i++) f.Table.Add(new CompRow { Pos = i, Team = W("Club " + i), Played = "38", Diff = "-100", Points = "1" });
        foreach (var l in f.Leads) { l.P = W(man, "f_reyna"); if (l.What != "Best rating") l.Value = "128"; l.Note = "Out 12 days to 5 weeks"; }
        foreach (var d in f.Week) { d.Sessions.Clear(); foreach (string s in new[] { "Attacking Wings Overlap", "Ground Defence Transition", "Goalkeeping", "Set Pieces Delivery" }) d.Sessions.Add(new HomeSession { Name = s, Kind = HomePlan.KindOf(s) }); }
        f.Summary = $"{club} are performing much better than the average of the division statistically. {club}: Takes an extremely high number of shots per 90 minutes compared to average.";
        foreach (var b in f.More.Best) { b.P = W(man, "f_reyna"); b.Pos = "Attacking midfielder, left or right"; }
        foreach (var e in f.More.Ends) { e.P = W(man, "f_reyna"); e.When = "September 2034"; e.Wage = "\u00a3412.75K p/w"; }
        foreach (var q in f.More.Deals.Concat(f.More.Mood)) if (q.Value.Length > 6) q.Value = "Extremely disappointed with it";
        foreach (var e in f.More.Team.Men) e.Shirt = "Schwarzenberger";
        f.Transfer = "\u00a3124.75M"; f.Spent = "\u00a3299.75M spent this season"; f.Wages = "\u00a312.25M p/w"; f.Paid = "\u00a311.75M p/w paid"; f.WagesUsed = 1.3;
        return f;
    }
}
