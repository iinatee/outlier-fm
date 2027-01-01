using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// Competitions to try their page with (also in Outlier.Tests): the three of the approved drawings (Fm Skin/screens/competitions/v1), a
// league with everything longer than any likely, one with nothing played yet, a cup's first and last rounds, and the page before FM has answered.
internal static class Comps
{
    internal static IEnumerable<(string, Bx)> Pages(float w = 2061, float h = 889)
    {
        foreach (var (n, f) in All()) { if (f.Settled) f.Links.UnionWith(f.League ? new[] { "stages", "awards", "stats", "fixtures", "news" } : new[] { "stages", "stats", "fixtures", "news" }); yield return ("comp-" + n, CompSitePlan.Build(f, w, h)); }
    }
    internal static IEnumerable<(string, CompFacts)> All() => new[] { ("league", League()), ("cup", Cup()), ("knockout", Knockout()), ("long", Long()), ("start", Start()), ("first", First()), ("final", Final()), ("new", new CompFacts { League = true }) };

    private static Named W(string name, string pic = null, byte kind = 0, string brief = "") => new() { Name = name, Raw = name, Ref = pic, Kind = kind, Brief = brief };
    private static Named Team(string name, string pic) => W(name, "c_" + pic, 0, name == Roda ? "Roda JC" : "");
    private const string Roda = "Roda JC Kerkrade";

    private const string Eredivisie = "u ajax Ajax 7 6 1 0 15 3 12 19|u roda Roda_JC_Kerkrade 6 6 0 0 21 2 19 18|d az AZ 7 5 1 1 18 5 13 16|u twente FC_Twente 7 4 1 2 9 5 4 13|d sittard Fortuna_Sittard 7 3 3 1 12 8 4 12|u feye Feyenoord 6 2 4 0 7 5 2 10|d psv PSV_Eindhoven 7 3 1 3 8 7 1 10|u ado ADO_Den_Haag 7 2 4 1 9 9 0 10|d gron FC_Groningen 7 3 1 3 9 11 -2 10|u heer sc_Heerenveen 7 3 1 3 4 12 -8 10|u cambuur Cambuur 7 3 0 4 8 13 -5 9|u willem Willem_II 8 3 0 5 8 14 -6 9|d nac NAC 8 2 2 4 7 7 0 8|u rkc RKC_Waalwijk 7 2 1 4 6 10 -4 7|d nec N.E.C. 7 1 2 4 6 12 -6 5|- volendam FC_Volendam 7 1 1 5 4 11 -7 4|d gae Go_Ahead_Eagles 7 1 1 5 5 13 -8 4|- utrecht FC_Utrecht 7 0 2 5 2 11 -9 2";
    private const string Champions = "u athletic Athletic_Club 2 2 0 0 7 6|u newcastle Newcastle 2 2 0 0 4 6|u roda Roda_JC_Kerkrade 2 2 0 0 4 6|d juve Juventus 2 2 0 0 3 6|u benfica Benfica 2 2 0 0 3 6|u arsenal Arsenal 2 1 1 0 4 4|u kobenhavn FC_København 2 1 1 0 3 4|u wien Austria_Wien 2 1 1 0 2 4|u olympiacos Olympiacos 2 1 1 0 1 4|u bvb Borussia_Dortmund 2 1 1 0 1 4|u lyon Lyon 2 1 1 0 1 4|u bayern FC_Bayern_München 2 1 1 0 1 4|u milan Milan 2 1 1 0 1 4|u atletico Atlético_de_Madrid 2 1 0 1 3 3|u brugge Club_Brugge 2 1 0 1 3 3|u manutd Man_Utd 2 1 0 1 1 3|d real Real_Madrid 2 1 0 1 0 3|d lens2 Lens 2 1 0 1 0 3|u inter2 Inter 2 1 0 1 0 3|d psg Paris_Saint-Germain 2 1 0 1 -1 3|d psv PSV_Eindhoven 2 1 0 1 -1 3|d betis Real_Betis 2 1 0 1 -1 3|u pana Panathinaikos 2 1 0 1 -4 3|d mancity Man_City 2 0 1 1 -1 1|d shakhtar Shakhtar 2 0 1 1 -1 1|d legia Legia_Warszawa 2 0 1 1 -1 1|u sporting Sporting_CP 2 0 1 1 -1 1|d barca2 Barcelona 2 0 1 1 -1 1|d mtel Maccabi_Tel_Aviv 2 0 1 1 -2 1|d napoli Napoli 2 0 1 1 -2 1|d rosenborg Rosenborg 2 0 1 1 -2 1|- sparta Sparta_Praha 2 0 0 2 -3 0|d gala Galatasaray 2 0 0 2 -3 0|d qarabag Qarabağ 2 0 0 2 -4 0|d lev Bayer_Leverkusen 2 0 0 2 -5 0|- kairat Kairat 2 0 0 2 -6 0";
    private const string LeagueGames = "heer;sc Heerenveen;1 - 0;volendam;FC Volendam;18/9/2033;7|ado;ADO Den Haag;2 - 1;gron;FC Groningen;18/9/2033;7|nec;N.E.C.;2 - 3;rkc;RKC Waalwijk;18/9/2033;7|feye;Feyenoord;2 - 1;psv;PSV Eindhoven;2/10/2033;7|ajax;Ajax;2 - 1;az;AZ;2/10/2033;7|roda;Roda JC Kerkrade;2 - 0;utrecht;FC Utrecht;2/10/2033;7|nac;NAC;0 - 1;twente;FC Twente;7/10/2033;7|cambuur;Cambuur;3 - 2;sittard;Fortuna Sittard;7/10/2033;7|willem;Willem II;2 - 0;nac;NAC;7/10/2033;7|utrecht;FC Utrecht;12:15;cambuur;Cambuur;9/10/2033;8|gron;FC Groningen;12:15;roda;Roda JC Kerkrade;9/10/2033;8|volendam;FC Volendam;14:30;feye;Feyenoord;9/10/2033;8|az;AZ;14:30;gae;Go Ahead Eagles;9/10/2033;8|twente;FC Twente;14:30;ajax;Ajax;9/10/2033;8|psv;PSV Eindhoven;16:45;nec;N.E.C.;9/10/2033;8|sittard;Fortuna Sittard;16:45;heer;sc Heerenveen;9/10/2033;8|rkc;RKC Waalwijk;20:00;ado;ADO Den Haag;9/10/2033;8";
    private const string CupGames = "bvb;Dortmund;2 - 1;lens2;Lens;14/9/2033;2|psv;PSV Eindhoven;1 - 3;athletic;Athletic Club;14/9/2033;2|shakhtar;Shakhtar;2 - 3;newcastle;Newcastle;14/9/2033;2|lyon;Lyon;3 - 2;rosenborg;Rosenborg;14/9/2033;2|mtel;Maccabi Tel Aviv;0 - 3;kobenhavn;FC København;14/9/2033;2|wien;Austria Wien;3 - 1;betis;Real Betis;14/9/2033;2|sporting;Sporting CP;0 - 1;pana;Panathinaikos;14/9/2033;2|brugge;Club Brugge;4 - 0;gala;Galatasaray;14/9/2033;2|manutd;Man Utd;3 - 1;psg;Paris SG;14/9/2033;2|milan;Milan;18:45;lev;Leverkusen;18/10/2033;3|roda;Roda JC;18:45;napoli;Napoli;18/10/2033;3|arsenal;Arsenal;20:00;inter2;Inter;18/10/2033;3|real;Real Madrid;20:00;benfica;Benfica;18/10/2033;3|juve;Juventus;20:00;sparta;Sparta Praha;18/10/2033;3|barca2;Barcelona;20:00;legia;Legia Warszawa;18/10/2033;3|mancity;Man City;20:00;olympiacos;Olympiacos;18/10/2033;3|kairat;Kairat;20:00;brugge;Club Brugge;18/10/2033;3|qarabag;Qarabağ;20:00;bayern;Bayern München;18/10/2033;3";
    private const string Second = "hoek;Hoek;Tweede Divisie;roda;Roda JC Kerkrade;Eredivisie|ajax;Ajax;Eredivisie;telstar;SC Telstar;Keuken Kampioen Divisie|kozak;Kozakken Boys;Tweede Divisie;az;AZ;Eredivisie|nec;N.E.C.;Eredivisie;psv;PSV Eindhoven;Eredivisie|vvv;VVV-Venlo;Keuken Kampioen Divisie;twente;FC Twente;Eredivisie|sittard;Fortuna Sittard;Eredivisie;excel;Excelsior;Keuken Kampioen Divisie|quick;Quick Boys;Tweede Divisie;feye;Feyenoord;Eredivisie|heracles;Heracles;Keuken Kampioen Divisie;willem;Willem II;Eredivisie|ado;ADO Den Haag;Eredivisie;gae;Go Ahead Eagles;Eredivisie|gron;FC Groningen;Eredivisie;vvsb;VVSB;Tweede Divisie|toposs;TOP Oss;Keuken Kampioen Divisie;heer;sc Heerenveen;Eredivisie|blauw;Blauw Geel '38;Tweede Divisie;cambuur;Cambuur;Eredivisie|nac;NAC;Eredivisie;almere;Almere City FC;Keuken Kampioen Divisie|treffers;De Treffers;Tweede Divisie;rkc;RKC Waalwijk;Eredivisie|volendam;FC Volendam;Eredivisie;vvog;VVOG;Tweede Divisie|ijssel;IJsselmeervogels;Tweede Divisie;utrecht;FC Utrecht;Eredivisie";

    private static void Table(CompFacts f, string rows, Func<int, int> zone)
    {
        int n = 0;
        foreach (var r in rows.Split('|'))
        {
            var q = r.Split(' '); var v = q.Skip(3).ToArray(); string name = q[2].Replace('_', ' '); bool all = v.Length == 8; n++;
            f.Table.Add(new CompRow { Pos = n, Zone = zone(n), Move = (sbyte)(q[0] == "u" ? 1 : q[0] == "d" ? -1 : 0), Team = Team(name, q[1]), Ours = name == Roda, Played = v[0], Won = v[1], Drawn = v[2], Lost = v[3], For = all ? v[4] : "", Against = all ? v[5] : "", Diff = v[^2], Points = v[^1] });
        }
    }
    private static void Games(CompFacts f, string all)
    {
        foreach (var g in all.Split('|').Select(s => s.Split(';')))
        {
            bool over = g[2].Contains('-');
            f.Games.Add(new CompGame { Home = Team(g[1], g[0]), Away = Team(g[4], g[3]), Over = over, Score = over ? g[2] : "", Time = over ? "" : g[2], Day = g[5], No = int.Parse(g[6]), Link = over ? Linked(g[2]) : new() });
        }
        f.GamesIn = true;
    }
    // "title;name,picture,value;..."
    private static CompList L(string s, bool team, string aside = "")
    {
        var p = s.Split(';'); var l = new CompList { Title = p[0], Aside = aside, In = true };
        foreach (var q in p.Skip(1).Select(x => x.Split(',')))
            l.Rows.Add(new CompLead { Who = team ? Team(q[0], q[1]) : W(q[0], q[1] == "" ? "p_elmar" : "p_" + q[1]), Value = q[2], Team = team, Ours = team ? q[0] == Roda : Mine.Contains(q[0]), Rating = p[0] == "Average rating" ? double.Parse(q[2], Sheet.Inv) : double.NaN, Label = q.Length > 3 ? q[3] : "" });
        return l;
    }
    private static readonly string[] Mine = { "Mauricio Reyna", "Renzo", "Thabiso Bartlett", "V. Manuel", "M. Reyna" };
    private static CompStory S(string title, string age, uint colour, string one = "", string two = "", string face = "") => new() { Title = title, Age = age, Opens = true, Colour = colour, One = W(one, one), Two = W(two, two), Face = W(face, face) };

    internal static CompFacts League()
    {
        var f = new CompFacts { Settled = true, League = true, Comp = W("Eredivisie", "b_edw", 2), Place = W("Netherlands", "flag", 3), Holder = Team(Roda, "roda"), Us = Team(Roda, "roda"), Colour = 0x3B2D92, Ranking = "7th in Europe", Teams = "18", Reputation = "Excellent", Today = "9/10/2033", NewsIn = true, DealsIn = true, BossesIn = true,
            DealsN = "74", Spent = "\u00a3470M", Net = "-\u00a341.5M", Window = "Closed", WindowSaid = "87 days left", Shut = true };
        Table(f, Eredivisie, i => i < 4 ? 1 : i == 4 ? 2 : i == 16 ? 8 : i > 16 ? 9 : 0);
        foreach (var (id, name) in new[] { (1, "Champions League"), (2, "Europa League"), (8, "Relegation play-off"), (9, "Relegated") }) f.Zones.Add(new CompZone { Id = id, Name = name });
        foreach (var s in new[] { "Goals;Jeff Jones,jones,7;Renzo,renzo,7;Mohamed Me\u00eft\u00e9,meite,5", "Assists;Rodrigo Huescas,huescas,5;Mauricio Reyna,reyna,4;Davel Moussiti Oko,moussiti,4", "Average rating;Mauricio Reyna,reyna,8.38;Renzo,renzo,8.20;J\u00e9r\u00e9my Lebarbier,lebarbier,8.20", "Player of the match;Tygo Land,land,3;Ricardo Ralha,ralha,2;Renzo,renzo,2", "Clean sheets;Silas Huber,huber,4;Thabiso Bartlett,bartlett,4;Plamen Andreev,andreev,4" })
            f.Players.Add(L(s, false, f.Players.Count == 0 ? "Players" : ""));
        f.Per90.Add(L("With the ball;J. Jones,jones,0.78,xG;M. Reyna,reyna,0.75,xA;V. Manuel,q3,4.92,Key passes;A. Adelgaard,q4,11.70,Prog. passes;J. Schaken,q5,7.66,Dribbles", false, "per 90"));
        f.Per90.Add(L("Without the ball;T. Bakker,q6,2.56,Tackles;M. Celi,q7,6.00,Interceptions;E. van der Berg,q8,15.29,Poss. won;D. Bouchta,q9,3.46,Pressures;A. Bibout,q10,6.84,Headers won", false, "per 90"));
        f.Best = L($"Teams;{Roda},roda,21,Goals;{Roda},roda,2,Conceded;Feyenoord,feye,67%,Possession;{Roda},roda,17.42,xG for;AZ,az,4.85,xG against", true);
        Games(f, LeagueGames);
        foreach (var q in "Feyenoord,feye,7,11,-27|Ajax,ajax,4,4,70|Roda JC Kerkrade,roda,9,58,-2.1|FC Twente,twente,10,7,-22.5|FC Groningen,gron,1,4,-0.07|Fortuna Sittard,sittard,5,4,-2.6|N.E.C.,nec,6,10,0.8|PSV Eindhoven,psv,2,5,-5.25|AZ,az,3,6,-1".Split('|').Select(s => s.Split(',')))
            f.Deals.Add(new CompDeals { Team = Team(q[0], q[1]), In = int.Parse(q[2]), Out = int.Parse(q[3]), Net = double.Parse(q[4], Sheet.Inv), NetSaid = (q[4][0] == '-' ? "-" : "") + "\u00a3" + q[4].TrimStart('-') + "M", Ours = q[0] == Roda });
        f.Bosses.Add(new CompBoss { New = W("Rick Kruys", "p_huber"), Old = W("Dick Lukkien", "p_land"), Team = Team("FC Groningen", "gron"), Day = "4 Jul" });
        f.Bosses.Add(new CompBoss { Old = W("Peter Bosz", "p_ralha"), Team = Team("PSV Eindhoven", "psv"), Day = "28 Sep" });
        f.News.AddRange(new[] { S("M\u00e9ndez confident after international break", "1d ago", 0xE9C31B, face: "p_reyna"), S("Eredivisie Preview: FC Groningen and Roda JC Kerkrade", "1d ago", 0x9AA6B5, "c_gron", "c_roda"), S("VriendenLoterij Eredivisie player analysis", "2d ago", 0x3B2D92, "b_edw"), S("Polendakov sings Renzo's praises", "1d ago", 0xE9C31B, face: "p_renzo") });
        return f;
    }

    internal static CompFacts Cup()
    {
        var f = new CompFacts { Settled = true, TableTitle = "League phase", Comp = W("Champions League", "b_clw", 2), Place = W("Europe"), Holder = Team(Roda, "roda"), Us = Team(Roda, "roda"), Colour = 0x173CC4, Teams = "82", Reputation = "Elite", Final = "Principality Stadium", Hosts = "Wales", Today = "9/10/2033", NewsIn = true };
        Table(f, Champions, i => i < 9 ? 6 : i < 25 ? 7 : 0);
        f.Zones.Add(new CompZone { Id = 6, Name = "Last 16" }); f.Zones.Add(new CompZone { Id = 7, Name = "Knockout play-off" });
        foreach (var s in new[] { "Goals;Christian Kofane,kofane,4;Birkir \u00deorsteinsson,thor,4;Pedro Neto,neto,4", "Assists;Malomo Taofeeq,taofeeq,4;Nick Twisk,twisk,4;Adam Karabec,karabec,4", "Average rating;Bukayo Saka,saka,8.50;Nico Williams,nico,8.30;Kenan Y\u0131ld\u0131z,yildiz,8.30", "Player of the match;Conor Bradley,bradley,2;Jack Lee,lee,2;Mikey Moore,moore,2", "Clean sheets;Elmar Halld\u00f3rsson,elmar,4;Brian Maher,maher,3;Kaique,kaique,3" })
            f.Players.Add(L(s, false, f.Players.Count == 0 ? "Players" : ""));
        foreach (var s in new[] { "Goals;Shakhtar,shakhtar,15;Qaraba\u011f,qarabag,15;Panathinaikos,pana,13", "Average possession;Newcastle,newcastle,64%;Real Betis,betis,63%;Panathinaikos,pana,62%", "Expected goals for;Shakhtar,shakhtar,15.02;Qaraba\u011f,qarabag,12.05;Sparta Praha,sparta,11.81", "Expected goals against;Panathinaikos,pana,11.40;Maccabi Tel Aviv,mtel,9.79;Shakhtar,shakhtar,8.60", "Yellow cards;Qaraba\u011f,qarabag,16;Kairat,kairat,12;Sparta Praha,sparta,11" })
            f.Clubs.Add(L(s, true, f.Clubs.Count == 0 ? "Teams" : ""));
        Games(f, CupGames);
        f.News.AddRange(new[] { S("Deadline for 2037 Champions League bids approaches", "4d ago", 0x9AA6B5, "b_clw"), S("Allegri disappointed at humbling defeat", "4w ago", 0x3F78E0, face: "p_neto"), S("Paul 'well suited' for Napoli clash", "4w ago", 0xE9C31B, face: "p_lee"), S("Napoli gripped by Champions League fever", "4w ago", 0x3F78E0, "c_napoli", "c_roda") });
        return f;
    }

    private static CompRound R(string name, int n, string said, bool over = false) => new() { Name = name, Count = n, Said = said, Over = over, In = true };
    private static void Ties(CompRound r, bool over = false)
    {
        int i = 0;
        foreach (var q in Second.Split('|').Select(s => s.Split(';')).Take(r.Count))
        {
            r.Ties.Add(new CompTie { Home = Team(q[1], q[0]), HomeOf = W(q[2]), Away = Team(q[4], q[3]), AwayOf = W(q[5]), Main = over ? "1 - 2" : i % 2 == 0 ? "20:00" : "18:45", Under = over ? "" : i < 8 ? "30 Nov" : "1 Dec", Over = over, Won = (sbyte)(over ? -1 : 0), Ours = q[4] == Roda });
            i++;
        }
    }
    internal static CompFacts Knockout()
    {
        var f = Cup();
        f.Knockout = true; f.Table.Clear(); f.Games.Clear();
        f.Comp = W("KNVB Beker", "b_knvb", 2); f.Place = W("Netherlands", "flag", 3); f.Holder = Team("Ajax", "ajax"); f.Colour = 0x8D97A3; f.Teams = "54"; f.Reputation = "Good"; f.Final = f.Hosts = ""; f.Yours = "Enter in the second round, 30 Nov";
        f.Rounds.AddRange(new[] { R("First round", 27, "", true), R("Second round", 16, "30 Nov"), R("Third round", 8, "18 Jan"), R("Quarter-finals", -1, "8 Feb"), R("Semi-finals", -1, "1 Mar"), R("Final", -1, "23 Apr, De Kuip") });
        f.Round = 1; Ties(f.Rounds[1]);
        f.News.Clear();
        f.News.AddRange(new[] { S("Second round draw made for the KNVB Beker", "2d ago", 0x8D97A3, "b_knvb"), S("FC Groningen drawn at home to VVSB", "2d ago", 0x9AA6B5, "c_gron", "c_vvsb"), S("Hoek dream of a famous night against the holders", "2d ago", 0xE9C31B, face: "p_reyna"), S("Lower league sides line up for the second round", "3d ago", 0xE9C31B, face: "p_renzo"), S("First round: the best of the action", "4d ago", 0x3B2D92, "b_edw") });
        return f;
    }

    // the first round of a large cup, a score in some, and one of no league
    internal static CompFacts First()
    {
        var f = Knockout(); f.Round = 0; var r = f.Rounds[0]; r.Count = 27;
        for (int i = 0; i < 27; i++) r.Ties.Add(new CompTie { Home = W(i % 3 == 0 ? "Wolverhampton Wanderers" : "Hoek", "c_hoek", 0, i % 3 == 0 ? "Wolves" : ""), Away = Team(i == 9 ? Roda : "Blauw Geel '38", "blauw"), HomeOf = W("Keuken Kampioen Divisie", null, 0, i % 2 == 0 ? "KKD" : ""), AwayOf = W(i == 4 ? "" : "Tweede Divisie"), Over = i % 2 == 0, Main = i % 2 == 0 ? "3 - 3" : "20:00", Under = i % 4 == 0 ? "4 - 2 pens" : i % 2 == 0 ? "" : "14 Sep", Won = 1, Ours = i == 9 });
        return f;
    }
    // the last two, with the rounds before them under them
    internal static CompFacts Final()
    {
        var f = Knockout(); f.Rounds.Insert(2, R("Second round replays and preliminary qualifying", 12, "7 Dec", true)); f.Rounds.Add(R("Super final", -1, "")); f.Round = 6;
        f.Rounds[6].Count = 1; f.Rounds[5].Count = 2; f.Rounds[4].Count = 4;
        Ties(f.Rounds[6]); Ties(f.Rounds[5], true); Ties(f.Rounds[4], true); f.Rounds[5].Over = f.Rounds[4].Over = true;
        return f;
    }

    private static CompFacts Long()
    {
        var f = League();
        const string club = "Borussia Verein f\u00fcr Leibes\u00fcbungen M\u00f6nchengladbach", man = "Maximilian-Alexander von Schwarzenberg";
        f.Comp = W("South American Football Confederation Under-20 Championship Qualifying", "b_edw", 2); f.Place = W("Bosnia and Herzegovina", "flag", 3); f.Holder = W(club, "c_roda", 0, "M'gladbach"); f.Reputation = "Extremely Prestigious"; f.Ranking = "107th in South America"; f.Yours = "Enter in the third qualifying round, 30 November";
        f.Us = f.Holder; for (int i = 18; i < 24; i++) f.Table.Add(new CompRow { Pos = i + 1, Zone = 3 + i % 4, Move = -1, Team = W("Brighton & Hove Albion", "c_ajax", 0, "Brighton"), Played = "46", Won = "38", Drawn = "28", Lost = "38", For = "104", Against = "112", Diff = "-108", Points = "114" });
        foreach (var r in f.Table.Take(5)) { r.Team = f.Holder; r.Ours = true; r.For = "104"; r.Diff = "+104"; }
        f.Zones.Clear(); for (int i = 1; i < 10; i++) f.Zones.Add(new CompZone { Id = i, Name = i % 2 == 0 ? "Championship Play-Off Qualification" : "Conference League" });
        foreach (var l in f.Players.Concat(f.Per90)) foreach (var r in l.Rows) { r.Who = W(man, "p_jones"); r.Value = "112.55"; }
        foreach (var r in f.Best.Rows) r.Who = f.Holder;
        foreach (var g in f.Games) { g.Home = W("Wolverhampton Wanderers", "c_ajax", 0, "Wolves"); g.Away = f.Holder; if (g.Over) g.Score = "10 - 11"; else { g.No = 0; g.Round = "Championship Play-Off Quarter-Final Second Leg"; } }
        foreach (var d in f.Deals) { d.Team = f.Holder; d.In = 112; d.Out = 134; d.NetSaid = "-\u20ac1,234.5M"; }
        f.Spent = "\u20ac1,234.5M"; f.Net = "-\u20ac1,234.5M"; f.DealsN = "1,234"; f.Window = "Restricted"; f.WindowSaid = "187 days left"; f.ShowBosses = true;
        foreach (var b in f.Bosses) { b.Old = W(man); b.Team = f.Holder; b.Day = "28 September 2033"; }
        foreach (var s in f.News) s.Title = "Borussia M\u00f6nchengladbach have been told by the governing body that their appeal against the points deduction will be heard behind closed doors in December";
        return f;
    }

    // before a ball is kicked: a table of noughts, nobody leading, nothing played, bought or told
    private static CompFacts Start()
    {
        var f = League();
        foreach (var r in f.Table) { r.Played = r.Won = r.Drawn = r.Lost = r.For = r.Against = r.Diff = r.Points = "0"; r.Move = 0; }
        foreach (var l in f.Players.Concat(f.Per90).Append(f.Best)) l.Rows.Clear();
        f.Games.RemoveAll(g => g.Over); f.Deals.Clear(); f.News.Clear(); f.DealsN = "0"; f.Spent = f.Net = "\u00a30";
        return f;
    }

    // ---- the table's own page (Competition > Stages; CompTablePlan), with the lists beside it: one picture of FM's part and Outlier's two ------------

    internal static IEnumerable<(string, TableFacts)> Tables()
    {
        var league = Data(League(), false);
        var cup = Data(Cup(), true);
        var plain = Data(League(), false); plain.Data = false;                                   // the home table
        var past = Data(Cup(), true); past.Data = past.Form = false; past.F.Games.Clear();       // a season gone by
        var near = Data(Cup(), true); near.Data = false; near.Near = true;                       // FM has no figures of its own for this stage
        for (int i = 0; i < near.F.Table.Count; i++) { var x = near.F.Table[i].Team; var y = near.F.Table[near.F.Table.Count - 1 - i].Team; if (i < near.F.Table.Count / 2) near.F.Games.Add(new CompGame { Home = x, Away = y, Score = "3 - 1", Over = true, Link = Linked("3 - 1"), Day = "14/9/2033", Time = "20:00", Round = "League Phase", No = 2 }); near.F.Games.Add(new CompGame { Home = y, Away = x, Day = "18/10/2033", Time = "20:00", Round = "League Phase", No = 3 }); }
        var small = Data(League(), false); small.F.Table.RemoveRange(10, 8);
        var start = Data(Start(), false); start.Data = false; foreach (var r in start.F.Table) r.Form = "";
        var most = Data(Long(), true); most.F.Table.AddRange(most.F.Table.Take(16).ToList());
        foreach (var r in most.F.Table) { r.Fate = "P/O"; r.Points = "110"; r.Diff = "-104"; r.Xg = 104.4; r.Xga = 0.2; r.Ball = 100; r.Code = "WWW"; }
        for (int i = 0; i < 14; i++) most.F.Games.Add(new CompGame { Home = most.F.Holder, Away = W("Wolverhampton Wanderers", "c_ajax", 0, "Wolves"), Day = "7/10/2033", Time = "20:00", Round = most.F.Games.Last().Round });
        return new[] { ("league", league), ("cup", cup), ("plain", plain), ("past", past), ("small", small), ("start", start), ("most", most), ("near", near), ("new", new TableFacts()) };
    }
    private static readonly string[] Lands = { "ESP", "ENG", "NED", "ITA", "POR", "ENG", "DEN", "AUT", "GRE", "GER", "FRA" };
    private static TableFacts Data(CompFacts f, bool nations)
    {
        var t = new TableFacts { Nations = nations, Form = true, Data = true, Fixtures = true };
        foreach (var l in f.Table) t.F.Table.Add(l);
        foreach (var z in f.Zones) t.F.Zones.Add(z);
        foreach (var g in f.Games) t.F.Games.Add(g);
        t.F.GamesIn = true; t.F.Us = f.Us; t.F.Comp = f.Comp; t.F.Holder = f.Holder;
        int i = 0;
        foreach (var r in t.F.Table)
        {
            int n = int.TryParse(r.Played, out int p) ? p : 0, w = int.TryParse(r.Won, out int x) ? x : 0, d = int.TryParse(r.Drawn, out x) ? x : 0, k = i++;
            r.Form = CompTablePlan.Last(new string('L', Math.Max(0, n - w - d)) + new string('D', d) + new string('W', w), w, d, n - w - d);
            r.Code = Lands[k % Lands.Length]; r.Nation = W(r.Code, k % 3 == 0 ? "flag" : null, 3);
            r.Xg = Math.Round(n * (2.4 - k * 0.05), 1); r.Xga = Math.Round(n * (0.8 + k * 7 % 11 * 0.1), 1); r.Ball = 62 - k * 5 % 23;
        }
        return t;
    }
    // A score as FM links it to its match
    internal static Named Linked(string score) => MatchLinkRule.Of("\u0001fixture:7\u0002" + score + "\u0001");

    // Rounds of ties for the same page: a first round, a late one, one with everything long, one whose days nobody knows, and the most there can be
    internal static IEnumerable<(string, TableFacts)> Rounds()
    {
        CompTie Of(string a, string pa, string da, string b, string pb, string db, string day, string time, string score = null, sbyte won = 0, string under = "") => new()
        {
            Home = Team(a, pa), Away = Team(b, pb), HomeOf = W(da), AwayOf = W(db), Day = day, Time = time, Over = score != null, Link = score != null ? Linked(score) : new(), Main = score ?? "", Under = under, Won = won, Ours = a == Roda || b == Roda, HomeIsOurs = a == Roda,
        };
        CompGame G(string a, string pa, string s, string b, string pb, string day, string round) => new() { Home = Team(a, pa), Away = Team(b, pb), Score = s, Over = true, Day = day, Time = "20:00", Round = round, Link = Linked(s) };
        TableFacts T(string name, string yours, IEnumerable<CompTie> ties, IEnumerable<CompGame> games)
        {
            var t = new TableFacts { Fixtures = true }; t.F.Us = W(Roda); t.F.Yours = yours; t.F.GamesIn = true;
            var r = new CompRound { Name = name, In = true }; r.Ties.AddRange(ties); t.F.Rounds.Add(r); t.F.Games.AddRange(games);
            return t;
        }
        const string K = "Keuken Kampioen Divisie", E = "Eredivisie";
        var some = new[] { ("HBS", "hoek", ""), ("FC Den Bosch", "excel", K), ("VVSB", "vvsb", ""), ("VVOG", "vvog", ""), ("IJsselmeervogels", "ijssel", ""), ("TOP Oss", "toposs", K), ("SC Telstar", "telstar", K), ("Quick Boys", "quick", ""), ("Heracles", "heracles", K), ("Excelsior", "excel", K), ("Hoek", "hoek", ""), ("Blauw Geel '38", "blauw", ""),
            ("Fortuna Sittard", "sittard", E), ("Kozakken Boys", "kozak", ""), ("De Treffers", "treffers", ""), ("N.E.C.", "nec", E), ("Almere City FC", "almere", K), ("FC Utrecht", "utrecht", E), ("VVV-Venlo", "vvv", K), ("Feyenoord", "feye", E), ("Rijnsburgse Boys", "quick", ""), ("Go Ahead Eagles", "gae", E), ("MVV Maastricht", "vvv", K), ("De Graafschap", "hoek", K) };
        IEnumerable<CompTie> First(int n, Func<int, string> day) => Enumerable.Range(0, n).Select(i => { var a = some[i * 2 % 24]; var b = some[(i * 2 + 1) % 24]; return Of(a.Item1, a.Item2, a.Item3, b.Item1, b.Item2, b.Item3, day(i), day(i) == "" ? "" : "20:00"); });
        var before = Enumerable.Range(0, 19).Select(i => { var a = some[i % 24]; var b = some[(i + 7) % 24]; return G(a.Item1, a.Item2, i % 3 + " - " + i % 2, b.Item1, b.Item2, i < 11 ? "22/9/2033" : "21/9/2033", "Preliminary Round"); }).ToList();
        yield return ("first", T("First Round", "Enter in the Second Round, 30 Nov", First(27, i => i < 6 ? "25/10/2033" : i < 17 ? "26/10/2033" : "27/10/2033"), before));
        yield return ("late", T("Quarter Final", "", new[]
        {
            Of(Roda, "roda", E, "FC Twente", "twente", E, "7/2/2034", "20:00", "3 - 1", 1), Of("Heracles", "heracles", K, "Feyenoord", "feye", E, "7/2/2034", "20:00", "1 - 1", -1, "on pens"),
            Of("Ajax", "ajax", E, "PSV Eindhoven", "psv", E, "8/2/2034", "20:00"), Of("AZ", "az", E, "Cambuur", "cambuur", E, "8/2/2034", "18:45"),
        }, new[] { G(Roda, "roda", "2 - 0", "FC Utrecht", "utrecht", "18/1/2034", "Third Round"), G("Ajax", "ajax", "4 - 1", "VVV-Venlo", "vvv", "18/1/2034", "Third Round"), G("Feyenoord", "feye", "3 - 0", "Hoek", "hoek", "17/1/2034", "Third Round"), G(Roda, "roda", "4 - 0", "Hoek", "hoek", "30/11/2033", "Second Round") }));
        yield return ("eight", T("Round of 16", "", First(8, i => "20/12/2033").Append(Of("Hoek", "hoek", "", Roda, "roda", E, "20/12/2033", "20:00", "1 - 2", -1, "2 - 4 agg")), before));
        yield return ("nodays", T("This round", "", First(27, i => i < 6 ? "25/10/2033" : ""), new CompGame[0]));
        yield return ("bare", T("Final", "", First(1, i => ""), new CompGame[0]));
        yield return ("full", T("Second round replays and preliminary qualifying", "Enter in the Second round replays and preliminary qualifying, 30 Nov", Enumerable.Range(0, 64).Select(i => { var t = Of("Wolverhampton Wanderers", "ajax", "Keuken Kampioen Divisie", i == 5 ? Roda : "Brighton & Hove Albion", "roda", "Sky Bet Championship", "2" + i % 5 + "/10/2033", "20:00", i % 4 == 0 ? "10 - 10" : null, (sbyte)(i % 4 == 0 ? 1 : 0), i % 4 == 0 ? "12 - 11 agg, p" : ""); return t; }),
            Enumerable.Range(0, 40).Select(i => G("Wolverhampton Wanderers", "ajax", "10 - 10", "Brighton & Hove Albion " + i, "roda", "1" + i % 3 + "/10/2033", "Second round replays and preliminary qualifying"))));
    }

    // FM's part of it (the frame and the four drop-downs) as grey boxes: what is FM's own can't be drawn here
    internal static IEnumerable<(string, Bx)> TablePages(float w = 2061, float h = 889)
    {
        foreach (var (n, t) in Tables())
        {
            var page = new Bx { W = w, H = h };
            var a = CompTablePlan.Tile(w, h); var b = CompTablePlan.Beside(w, h);
            var tile = page.Add(new Bx { Key = "tile", X = a.X, Y = a.Y, W = a.W, H = a.H, Fill = Sheet.Tile, Edge = Sheet.Edge, Round = 6 });
            foreach (float x in new[] { 12f, 232, 402, a.W - 190 }) tile.Add(new Bx { X = x, Y = 10, W = 160, H = 34, Fill = 0x243040, Round = 4 });
            Put(tile, "table", CompTablePlan.Table(t, a.W - 2, a.H - 2 - 54), 0, 54);
            Put(page, "beside", CompTablePlan.Lists(t, b.W, b.H), b.X, b.Y);
            yield return ("stages-" + n, page);
            // the same with columns of one's own, and the menu over it
            var v = new TableLook(); CompTablePlan.Own(t, v, a.W - 2); foreach (string k in new[] { "nation", "xga", "ppg", "clean", "last" }) v.Cols.Turn(CompTablePlan.OfTable, k); v.Pick.X = 700; v.Pick.Y = 120; v.Pick.Col = "ppg"; v.Pick.Group = "Per game";
            foreach (bool open in new[] { false, true })
            {
                v.Pick.Open = open; var own = new Bx { W = w, H = h }; var into = own.Add(new Bx { Key = "tile", X = a.X, Y = a.Y, W = a.W, H = a.H, Fill = Sheet.Tile, Edge = Sheet.Edge, Round = 6 }); Put(into, "table", CompTablePlan.Table(t, a.W - 2, a.H - 2 - 54, v), 0, 54); yield return ("stages-" + n + (open ? "-menu" : "-own"), own); if (open) continue; own = new Bx { W = w, H = h }; into = own.Add(new Bx { Key = "tile", X = a.X, Y = a.Y, W = a.W, H = a.H, Fill = Sheet.Tile, Edge = Sheet.Edge, Round = 6 }); Put(into, "table", CompTablePlan.Table(t, a.W - 2, a.H - 2 - 54, new TableLook()), 0, 54); yield return ("stages-" + n + "-comes", own);
            }
        }
        foreach (var (n, t) in Rounds())
        {
            var page = new Bx { W = w, H = h };
            var a = CompTablePlan.Tile(w, h); var b = CompTablePlan.Beside(w, h);
            var tile = page.Add(new Bx { Key = "tile", X = a.X, Y = a.Y, W = a.W, H = a.H, Fill = Sheet.Tile, Edge = Sheet.Edge, Round = 6 });
            foreach (float x in new[] { 12f, 232, 402, a.W - 190 }) tile.Add(new Bx { X = x, Y = 10, W = 160, H = 34, Fill = 0x243040, Round = 4 });
            Put(tile, "ties", CompTiesPlan.Ties(t, a.W - 2, a.H - 2 - 54), 0, 54);
            Put(page, "beside", CompTiesPlan.Results(t, b.W, b.H), b.X, b.Y);
            yield return ("stages-round-" + n, page);
        }
        static void Put(Bx into, string key, Bx part, float x, float y) { part.Key = key; part.X = x; part.Y = y; into.Add(part); }
    }
}
