using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// The news after a match (PressPlan.cs), also in Outlier.Tests: the day of the approved drawing (Fm Skin/screens/breaking-news/v1: FC Groningen against Roda,
// 1 - 0; the results, the stories and the table are FM's, what the report goes on to say is made up), a cup's, one with everything longer than any likely, one
// with nothing but the match, and what stands there before FM has answered.
internal static class Presses
{
    private static Named W(string name, string pic = null, byte kind = 0, string brief = "") => new() { Name = name, Raw = name, Ref = pic, Kind = kind, Brief = brief };
    private const string Clubs = "gron FC_Groningen Groningen|roda Roda_JC_Kerkrade Roda_JC|ajax Ajax Ajax|az AZ AZ|twente FC_Twente Twente|sittard Fortuna_Sittard Fortuna|ado ADO_Den_Haag ADO|nac NAC NAC|feye Feyenoord Feyenoord|psv PSV_Eindhoven PSV|heer sc_Heerenveen Heerenveen|cambuur Cambuur Cambuur|rkc RKC_Waalwijk RKC|willem Willem_II Willem_II|volendam FC_Volendam Volendam|nec N.E.C. NEC|utrecht FC_Utrecht Utrecht|gae Go_Ahead_Eagles GA_Eagles";
    private static readonly Dictionary<string, Named> Team = Clubs.Split('|').Select(c => c.Split(' ')).ToDictionary(c => c[0], c => W(c[1].Replace('_', ' '), "c_" + c[0], 0, c[2].Replace('_', ' ')));
    private const string Results = "utrecht 1 0 cambuur M._Bro_Hansen@31@2 -|az 2 0 gae L._Bergvall@4@0,Mateo_Joseph@51@0 X._Red@77@3|twente 4 0 heer K._Hlynsson@7@2,C._Gakpo@30@0,A._Manneh@48@0,O._H\u00f8jer@61@0 -|volendam 2 2 feye O._Liimatta@31@0,N._Cremers@70@0 J._Zinhagel@59@0,J._Schaken@83@0|sittard 2 0 nec Bernardes@35@0,G._De_Pieri@60@0 -|psv 1 3 ado J._Rodr\u00edguez@12@0 M._Vermeulen@36@0,F._Penot@41@0,F._Penot@88@0|rkc 0 1 ajax - D._Vermeer@77@1|nac 2 0 willem S._Janssen@22@0,R._Kuipers@68@0 -|gron 1 0 roda T._Willems@52@0 -";
    private const string Rows = "ajax 0 8 7 1 0 13 22 1|az 1 8 6 1 1 15 19 1|roda 0 7 6 0 1 18 18 1|twente 0 8 5 1 2 8 16 2|sittard 0 8 4 3 1 6 15 0|ado 1 8 3 4 1 2 13 0|gron 1 8 4 1 3 -1 13 0|nac 1 8 3 2 3 4 11 0|feye -1 7 2 5 0 2 11 0|psv -1 8 3 1 4 -1 10 0|heer 0 8 3 1 4 -12 10 0|cambuur 0 8 3 0 5 -6 9 0|rkc 0 8 2 1 5 -5 7 0|willem 0 8 2 0 6 -10 6 0|volendam 1 8 1 2 5 -7 5 0|nec -1 8 1 2 5 -8 5 8|utrecht 1 8 1 2 5 -8 5 9|gae 0 8 1 1 6 -10 4 9";
    private const string News = "Roda JC Kerkrade manager slams team;roda;;;Just now|Ridolfi makes Nijmegen Eendracht Combinatie debut;nec;sittard 2 0;;2h ago|Goalkeeper H\u00fcbel makes Feyenoord debut;feye;volendam 2 2;;2h ago|Vogels makes professional debut;rkc;rkc 0 1;ajax;2h ago|ADO Den Haag count their blessings after win;ado;psv 1 3;;2h ago|FC Twente put four past sc Heerenveen;twente;twente 4 0;heer;2h ago|AZ climb to second with win over Go Ahead Eagles;az;az 2 0;gae;2h ago|Bro Hansen penalty settles it for FC Utrecht;utrecht;utrecht 1 0;cambuur;2h ago";

    private static List<PressEvent> By(string s) => s == "-" ? new() : s.Split(',').Select(e => e.Split('@')).Select(e => new PressEvent { Who = e[0].Replace('_', ' '), When = e[1], Kind = int.Parse(e[2]) }).ToList();
    private static PressStory Told(string title, string club, string age, Named one = null, Named two = null, double a = double.NaN, double b = double.NaN)
    {
        var s = new PressStory { One = a, Two = b, Club = new Named { Name = Team[club].Name, Raw = Team[club].Name, Ref = "c_" + club, Kind = 1, Brief = Team[club].Brief } }; s.S.Title = title; s.S.Age = age;
        if (one != null) { s.S.One = one; s.S.Two = two; } else s.S.Face = W("Nathan", "mgr"); return s;
    }

    internal static PressFacts Day()
    {
        var f = new PressFacts { Settled = true, Score = "1 \u2013 0", Day = "9/10/2033", Comp = W("Eredivisie", "i_ed", 2), Us = Team["roda"] }; f.Home.Team = Team["gron"]; f.Home.One = 0x0C7A45; f.Home.Two = 0xFFFFFF; f.Away.Team = Team["roda"]; f.Away.One = 0xF5D400; f.Away.Two = 0x15140A;
        foreach (string q in Results.Split('|')) { var p = q.Split(' '); var g = new PressGame { Home = Team[p[0]], HomeN = int.Parse(p[1]), AwayN = int.Parse(p[2]), Away = Team[p[3]] }; g.HomeBy.AddRange(By(p[4])); g.AwayBy.AddRange(By(p[5])); f.Games.Add(g); }
        int i = 0; foreach (string q in Rows.Split('|')) { var p = q.Split(' '); f.Table.Add(new CompRow { Pos = ++i, Team = Team[p[0]], Move = sbyte.Parse(p[1]), Played = p[2], Won = p[3], Drawn = p[4], Lost = p[5], Diff = p[6], Points = p[7], Zone = int.Parse(p[8]) }); }
        foreach (var (id, name) in new[] { (1, "UCL"), (2, "UEL"), (8, "Bottom P/O"), (9, "Rel.") }) f.Zones.Add(new CompZone { Id = id, Name = name });
        f.Lead = Told("FC Groningen stun Roda JC Kerkrade", "roda", "Just now"); f.Lead.Tag = "Match"; f.Lead.Body = "The match saw an intriguing clash of styles, and it was the home side who came out on top. Roda had won all six of their league matches before today and drop to third in the Eredivisie, with a match in hand on the teams above them.";
        foreach (string q in News.Split('|')) { var p = q.Split(';'); if (p[2] == "") { f.Stories.Add(Told(p[0], p[1], p[4])); continue; } var r = p[2].Split(' '); var g = f.Games.First(x => x.Home == Team[r[0]]); f.Stories.Add(Told(p[0], p[1], p[4], g.Home, g.Away, g.HomeN, g.AwayN)); }
        f.Next = new Game { One = Team["roda"], Two = Team["feye"], Opp = Team["feye"], Home = true, Day = "12/10/2033", Time = "19:45", Comp = W("Eredivisie", "i_ed", 2) }; f.Then.Team = Team["feye"]; f.Then.One = 0xC8102E; f.Then.Two = 0xFFFFFF; return f;
    }
    internal static PressFacts Cup()
    {
        var f = Day(); f.Cup = true; f.Table.Clear(); f.Zones.Clear(); f.Comp = W("KNVB Beker", null, 2); f.Pens = "Penalties 4 \u2013 3"; f.Score = "1 \u2013 1"; f.Stories.Insert(0, Told("Second Round draw: Ajax at home to Feyenoord", "ajax", "Just now", Team["ajax"], Team["feye"])); f.Games[2].Agg = "5 \u2013 1"; f.Games[6].Agg = "2 \u2013 2";
        string[] who = { "Memphis Reyna", "Troy Parrott", "Jo\u00e3o Martelo" }, pic = { "f_reyna", "f_trujillo", "f_martelo" }, set = { "Goals 4 3 3", "Assists 3 2 2", "Average_rating 8.12 7.96 7.90", "Player_of_the_match 2 1 1", "Clean_sheets 2 2 1" };
        foreach (string s in set) { var p = s.Split(' '); var l = new CompList { Title = p[0].Replace('_', ' '), In = true }; for (int i = 0; i < 3; i++) l.Rows.Add(new CompLead { Who = W(who[i], pic[i]), Value = p[i + 1] }); f.Players.Add(l); } return f;
    }
    // the longest there can be: 24 clubs, everybody scoring, eleven stories, headlines of two lines, a report of a page
    internal static PressFacts Long()
    {
        var f = Day(); var big = W("Brighton & Hove Albion Under-21s", "c_ajax", 0, "Brighton U21s"); f.Home.Team = big; f.Score = "10 \u2013 11"; f.Pens = "Penalties 14 \u2013 13"; f.Lead.S.Title = "Brighton & Hove Albion Under-21s come from behind to beat Wolverhampton Wanderers in the most remarkable match of the season so far at a packed stadium"; f.Lead.Body = string.Join(" ", Enumerable.Repeat(f.Lead.Body, 6)); f.Lead.Club = W("Brighton & Hove Albion Under-21s", "c_ajax", 1); f.Lead.Tag = "Competition news";
        for (int i = 18; i < 24; i++) f.Table.Add(new CompRow { Pos = i + 1, Team = big, Move = -1, Zone = 9, Played = "46", Won = "38", Drawn = "28", Lost = "38", Diff = "-104", Points = "110" }); foreach (var r in f.Table) { r.Diff = "+104"; r.Points = "110"; } foreach (var z in f.Zones) z.Name += " play-offs";
        foreach (var s in f.Stories) s.S.Title += " as the season reaches a stage at which nobody can say what comes next for either of them"; f.Stories.Add(f.Stories[1]); f.Stories.Add(f.Stories[2]); f.Stories.Add(f.Stories[3]);
        foreach (var g in f.Games) { g.Home = g.Home == Team["roda"] ? g.Home : big; g.HomeN = 11; for (int k = 0; k < 6; k++) { g.HomeBy.Add(new PressEvent { Who = "P. Vennegoor of Hesselink-" + k, When = "90+" + k, Kind = 0 }); g.AwayBy.Add(new PressEvent { Who = "P. Aubameyang", When = "9" + k, Kind = 2 }); } } f.Us = big; f.Next.Opp = big; f.Next.Comp = W("Johan Cruyff Schaal Cup Qualification"); return f;
    }
    internal static PressFacts Bare(bool settled) { var d = Day(); var f = new PressFacts { Settled = settled, Score = d.Score, Comp = d.Comp, Us = d.Us }; f.Home = d.Home; f.Away = d.Away; return f; }
    // what Nathan saw in 0.25.0: eleven stories, FM's number for the kind of news
    internal static PressFacts Seen()
    {
        var f = Day(); f.Lead.Tag = "9"; f.Stories.Clear(); string[] t = { "Ridolfi makes Nijmegen Eendracht Combinatie debut", "Goalkeeper H\u00fcbel makes Feyenoord debut", "Fortuna Sittard turn dominance into victory", "Feyenoord ease to victory", "Ajax hammer RKC Waalwijk", "Cambuur fortunate to beat FC Utrecht", "PSV Eindhoven coast past ADO Den Haag", "AZ secure victory at AFAS Stadion", "Mohr takes in game at FC Emmen", "FC Twente grab deserved win", "Cremers ends goal drought" };
        for (int i = 0; i < t.Length; i++) f.Stories.Add(Told(t[i], "nec", "2h ago", Team["sittard"], Team["nec"], 3, 0)); return f;
    }
    // before the season's second half of matches has been played, and of two groups; the leader, on a day without goals
    internal static PressFacts Groups()
    {
        var f = Day(); f.Us = Team["ajax"]; for (int i = 0; i < f.Games.Count; i++) { var g = f.Games[i]; g.Group = i < 4 ? "Group A" : "Group B"; if (i % 3 == 0) { g.HomeN = g.AwayN = double.NaN; g.Time = "20:00"; g.HomeBy.Clear(); g.AwayBy.Clear(); } } f.Next = null; f.Stories.RemoveRange(3, 5); return f;
    }

    internal static IEnumerable<(string, PressFacts)> All() => new[] { ("press-day", Day()), ("press-cup", Cup()), ("press-seen", Seen()), ("press-long", Long()), ("press-groups", Groups()), ("press-bare", Bare(true)), ("press-frame", Bare(false)) };
    internal static IEnumerable<(string, Bx)> Pages(float w = 2258, float h = 884) { foreach (var (n, f) in All()) { var p = PressPlan.Build(f, w, h); p.Fill = 0x1E2E26; yield return (n, p); } }
}
