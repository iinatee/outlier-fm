using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// Days to try Home with (also in Outlier.Tests), each in both layouts: the one in Nathan's own shot (0.17), the day after a match, the
// summer, everything longer than any likely, a new save with nothing played, no team news and no match, and the page before FM has answered.
internal static class Homes
{
    internal static IEnumerable<(string, Bx)> Pages(float w = 2061, float h = 889)
    {
        foreach (var (n, f) in All())
            for (int d = 0; d < 2; d++) yield return ($"home-{(d == 0 ? "a" : "b")}-{n}", HomePlan.Build(f, d, w, h));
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
    private static Spoke K(double v, double lo, double hi) => new() { Label = "x", Whole = "x", Value = v, Mean = (lo + hi) / 2, Low = lo, High = hi };
    private const string Eredivisie = "u ajax Ajax 7 +12 19|u roda Roda_JC_Kerkrade 6 +19 18|d az AZ 7 +13 16|u twente FC_Twente 7 +4 13|d sittard Fortuna_Sittard 7 +4 12|u feye Feyenoord 6 +2 10|d psv PSV_Eindhoven 7 +1 10|u ado ADO_Den_Haag 7 0 10|d gron FC_Groningen 7 -2 10|u heer sc_Heerenveen 7 -8 10|u cambuur Cambuur 7 -5 9|d nac NAC 7 +2 8|u rkc RKC_Waalwijk 7 -4 7|u willem Willem_II 7 -8 6|d nec N.E.C. 7 -6 5|s volendam FC_Volendam 7 -7 4|d gae Go_Ahead_Eagles 7 -8 4|s utrecht FC_Utrecht 7 -9 2";

    private static void Week(HomeFacts f, params string[] days)
    {
        int i = 0;
        foreach (string s in days)
        {
            var p = s.Split(':'); var q = p[0].Split(' ');
            var d = new HomeDay { Name = q[0], No = q[1], Today = i == 3, Passed = i < 3 };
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
        f.Leads.AddRange(new[] { L("Best rating", "8.38", "Mauricio Reyna", "f_reyna", 0x4ED67E, "Out 12 days to 5 weeks"), L("Goals", "8", "Renzo", "f_renzo"), L("Assists", "4", "Jasper Willems", "f_willems"), L("Key passes", "14", "Damian Borowicz", "f_borowicz"), L("Clean sheets", "5", "Thabiso Bartlett", "f_bartlett") });
        Week(f, "Mon 3:Physical,Tactical,Rest", "Tue 4:Attacking,Attacking,Attacking", "Wed 5:Defending,Defending,Defending", "Thu 6:Physical,Tactical,Rest", "Fri 7:Set Pieces,Attacking,Set Pieces", "Sat 8:Attacking,Attacking,Defending", "Sun 9:Travel,!FC Groningen,Travel");
        foreach (double v in new[] { 9, 8, 5.5, 9, 9.5, 8.5, 9, 7, 9 }) f.Wheel.Add(K(v, 0, 10));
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
        f.Today = (2033, 7, 1); f.Games.RemoveRange(0, 5); f.Games[0].Day = "9/7/2033"; f.Leads.Clear(); f.Wheel.Clear(); f.Summary = ""; f.Week.Clear(); f.FmWeek = true; f.Meeting = null; f.KeyMan = new(); f.KeySaid = ""; f.Us.Form.Clear(); f.Opp.Form.Clear();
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
        foreach (var l in f.Leads) { l.P = W(man, "f_reyna"); if (l.What != "Best rating") l.Value = "128"; }
        foreach (var d in f.Week) { d.Sessions.Clear(); foreach (string s in new[] { "Attacking Wings Overlap", "Ground Defence Transition", "Goalkeeping", "Set Pieces Delivery" }) d.Sessions.Add(new HomeSession { Name = s, Kind = HomePlan.KindOf(s) }); }
        f.Summary = $"{club} are performing much better than the average of the division statistically. {club}: Takes an extremely high number of shots per 90 minutes compared to average.";
        f.Transfer = "\u00a3124.75M"; f.Spent = "\u00a3299.75M spent this season"; f.Wages = "\u00a312.25M p/w"; f.Paid = "\u00a311.75M p/w paid"; f.WagesUsed = 1.3;
        return f;
    }
}
