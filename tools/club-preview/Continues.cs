using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// The Continue pop-up to try its layouts with (also in Outlier.Tests): the day of the approved drawings (Fm Skin/screens/continue/v1),
// everything longer than any likely, the first day of a career with next to nothing to say, and a summer without matches.
internal static class Continues
{
    internal static readonly (string Size, float W, float H)[] Screens = { ("", 2257, 945), ("-169", 1680, 945) };
    private static readonly string[] Names = { "full", "strip", "side", "bar", "match", "week", "news", "league" };
    internal static IEnumerable<(string, Bx)> Pages()
    {
        foreach (var (size, w, h) in Screens)
            foreach (var (n, f) in All())
                for (int look = 0; look < Look_.Count; look++) { var p = ContinuePlan.Place(look, w, h); yield return ($"cont-{Names[look]}-{n}{size}", ContinuePlan.Build(f, look, p.W, p.H)); }
    }
    internal static IEnumerable<(string, ContinueFacts)> All() => new[] { ("day", Day()), ("long", Long()), ("first", First()), ("summer", Summer()), ("empty", new ContinueFacts()) };

    private static Named W(string name, string pic = null, byte kind = 0, string brief = "") => new() { Name = name, Raw = name, Ref = pic, Kind = kind, Brief = brief };
    private static ContinueDay D(int m, int d, params string[] s) { var o = new ContinueDay { Date = (2033, m, d) }; foreach (string x in s) o.Train(x, Types.TryGetValue(x, out int n) ? n : -1); return o; }
    private static readonly Dictionary<string, int> Types = new() { ["Tactics"] = 0, ["Attacking"] = 102, ["Defending"] = 103, ["Set pieces"] = 106, ["Gym work"] = 303, ["Rest"] = 300, ["Travel"] = 402, ["Defending Transition Restrict"] = 5, ["Attacking Shadow Play"] = 200, ["Team Building Community Day"] = 401 };
    private static ContinueGame G(string opp, string pic, string at, string time, string team = "") => new() { Opp = W(opp, "c_" + pic), Comp = W(opp == "Feyenoord" ? "KNVB Beker" : opp == "PSV Eindhoven" ? "UEFA Europa League" : "Eredivisie", null, 2), Colour = opp == "Feyenoord" ? 0xF36C21u : opp == "PSV Eindhoven" ? 0x8A9A2Fu : 0x1E1450u, At = at, Time = time, Team = team };

    internal static ContinueFacts Day()
    {
        var l = Comps.League();
        var f = new ContinueFacts { Club = l.Us, Comp = l.Comp, Colour = 0xE9C31B, Today = (2033, 10, 6), Minutes = 23 * 60, NextForm = "WLWWL", OurForm = "WWWWW", Shape = "4-4-2 Diamond Narrow", OutIn = true, NextDay = (2033, 10, 9), NotesN = 12, Unread = 93 };
        f.Table.AddRange(l.Table); f.News.AddRange(l.News);
        f.Days.Add(D(10, 5, "Rest"));
        f.Days.Add(D(10, 6, "Gym work", "Tactics", "Rest"));
        f.Days.Add(D(10, 7, "Set pieces", "Attacking", "Set pieces"));
        var d = D(10, 8, "Attacking", "Attacking", "Defending"); d.Games.Add(G("FC Volendam", "volendam", "H", "14:00", "Under-21s")); d.Games.Add(G("Ajax", "ajax", "A", "11:00", "Under-19s")); f.Days.Add(d);
        d = D(10, 9, "Travel", "Match", "Travel"); d.Games.Add(f.Next = G("FC Groningen", "gron", "A", "16:45")); f.Days.Add(d);
        f.Days.Add(D(10, 10, "Gym work", "Rest", "Attacking")); f.Days.Add(D(10, 11, "Set pieces", "Defending", "Set pieces"));
        d = D(10, 12, "Rest", "Match", "Rest"); d.Games.Add(G("Feyenoord", "feye", "H", "20:45")); f.Days.Add(d);
        f.Days.Add(D(10, 13, "Gym work", "Rest", "Rest")); f.Days.Add(D(10, 14, "Defending", "Defending", "Defending"));
        d = D(10, 15, "Travel", "Match", "Travel"); d.Games.Add(G("PSV Eindhoven", "psv", "A", "19:45")); f.Days.Add(d);
        f.Notes.Add(new ContinueNote { Title = "Staffing Advice", From = "Şahin Məmmədov, Staff Advice", Time = "08:59" });
        foreach (var (n, p, b) in new[] { ("Mauricio Reyna", "p_reyna", "12 days to 5 weeks"), ("Farshad Ghorbani", "p_renzo", "7 days to 2 weeks"), ("Stefan Rodić", "p_land", "5 to 10 days"), ("José Conesa", "p_huber", "4 to 8 days") }) f.Out.Add(new ContinueOut { Who = W(n, p), Back = b });
        var x = new ContinueBoard { Key = "xA" };
        foreach (var (n, p, v, o) in new[] { ("Mauricio Reyna", "p_reyna", 0.75, true), ("Rodrigo Huescas", "p_huescas", 0.61, false), ("Davel Moussiti Oko", "p_moussiti", 0.48, false), ("Jeff Jones", "p_jones", 0.41, false), ("Tygo Land", "p_land", 0.38, false) }) x.Rows.Add((W(n, p), v, o));
        f.Boards.Add(x);
        foreach (var (a, ap, h, hp, r) in new[] { ("Ajax", "ajax", "AZ", "az", "2 - 1"), ("PSV Eindhoven", "psv", "N.E.C.", "nec", "3 - 0"), ("Feyenoord", "feye", "NAC", "nac", "1 - 1") }) f.Scores.Add(new CompGame { Home = W(a, "c_" + ap), Away = W(h, "c_" + hp), Score = r });
        var g = new ContinueBoard { Key = "xG" };
        foreach (var (n, p, v, o) in new[] { ("Jeff Jones", "p_jones", 0.92, false), ("Renzo", "p_renzo", 0.88, true), ("Davel Moussiti Oko", "p_moussiti", 0.71, false), ("Tygo Land", "p_land", 0.55, false), ("Rodrigo Huescas", "p_huescas", 0.49, false) }) g.Rows.Add((W(n, p), v, o));
        f.Boards.Add(g);
        return f;
    }

    internal static ContinueFacts Long()
    {
        var f = Day(); const string opp = "Borussia Mönchengladbach Ultraheerenveen", who = "Aleksandar Papadopoulos-Mitrovićević";
        f.Club = W("Wolverhampton Wanderers Football Club", "c_roda"); f.Today = (2033, 9, 28); f.NotesN = 128; f.Unread = 1128; f.Colour = 0xD71920;
        f.Next.Opp = W(opp, "c_gron", 0, "Mönchengladbach"); f.Next.Comp = W("UEFA Europa Conference League Qualifying Play-Off", null, 2); f.NextDay = (2033, 9, 28); f.Next.Time = "20:45";
        f.Days.Clear();
        for (int i = 0; i < 12; i++)
        {
            var d = new ContinueDay { Date = (2033, 9, 28 + i) }; if (i > 2) d.Date = (2033, 10, i - 2);
            foreach (string x in new[] { "Defending Transition Restrict", "Attacking Shadow Play", "Team Building Community Day" }) d.Train(x, Types[x]);
            if (i % 2 == 0) d.Games.Add(new ContinueGame { Opp = f.Next.Opp, Comp = f.Next.Comp, At = "A", Time = "20:45", Colour = 0x101010 });
            for (int k = 0; k < 4; k++) d.Games.Add(G("Ajax", "ajax", "A", "11:00", "Under-21s Reserves " + k));
            d.Other.Add("Transfer window closes");
            f.Days.Add(d);
        }
        f.Notes.Clear(); for (int i = 0; i < 6; i++) f.Notes.Add(new ContinueNote { Title = "Recruitment Meeting: Shortlisted Targets for the January Transfer Window and Beyond", From = who + ", Director of Football Operations", Time = "23:59" });
        f.Out.Clear(); for (int i = 0; i < 13; i++) f.Out.Add(new ContinueOut { Who = W(who, "p_land"), Back = "between 11 weeks and 7 months" });
        for (int i = 0; i < 9; i++) f.Scores.Add(new CompGame { Home = W(opp, "c_gron", 0, "Mönchengladbach"), Away = W("Brighton & Hove Albion", "c_ajax", 0, "Brighton"), Score = "10 - 10" });
        f.Shape = "4-2-3-1 Defensive Midfielders Asymmetric AM (Right)";
        f.Boards[0].Rows[0] = (W(who, "p_land"), 1.75, true);
        for (int i = 18; i < 24; i++) f.Table.Add(new CompRow { Pos = i + 1, Team = W(opp + " " + i, "c_az", 0, "Mönchengladbach"), Played = "46", Diff = "-108", Points = "104", For = "1", Against = "99", Zone = 9 });
        return f;
    }

    internal static ContinueFacts First()
    {
        var f = new ContinueFacts { Club = W("Roda JC Kerkrade", "c_roda"), Comp = W("Eredivisie", null, 2), Colour = 0xE9C31B, Today = (2026, 7, 1), Minutes = 540, OutIn = true };
        for (int i = 0; i < 11; i++) f.Days.Add(new ContinueDay { Date = (2026, 7, 1 + i) });
        f.Days[9].Games.Add(f.Next = G("Telstar", "nac", "H", "14:00")); f.NextDay = (2026, 7, 10); f.Next.Comp = W("Friendly");
        foreach (var r in Comps.League().Table) f.Table.Add(new CompRow { Pos = r.Pos, Team = r.Team, Ours = r.Ours, Zone = r.Zone, Played = "0", Diff = "0", Points = "0", For = "0", Against = "0" });
        return f;
    }

    internal static ContinueFacts Summer()
    {
        var f = Day(); f.Today = (2033, 6, 12); f.Next = null; f.NextForm = f.Shape = ""; f.Notes.Clear(); f.NotesN = 0; f.Days.Clear();
        for (int i = 0; i < 10; i++) { var d = D(6, 12 + i, "Holiday", "Holiday", "Holiday"); f.Days.Add(d); }
        return f;
    }
}
