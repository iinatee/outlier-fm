using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// Competitions to try Competition Analytics with (also in Outlier.Tests): the league and the 36-team cup of the approved drawings (Fm Skin/screens/
// competitions/stats-v3-data-hub), a cup of rounds without a table, one with everything longer than any likely, one just begun, and the page before FM has
// answered. The teams' figures are the drawings'; the players' are made up around them, always the same ones.
internal static class Stats
{
    internal static IEnumerable<(string, Bx)> Pages(float w = 2061, float h = 889)
    {
        foreach (var (n, f, v) in All()) yield return ("stats-" + n, CompStatsPlan.Build(f, v, w, h));
    }
    internal static IEnumerable<(string, CsFacts, CsPick)> All()
    {
        var league = League(); var cup = Cup(); var ties = Knockout(); var lng = Long(); var bare = League(false); var own = League(); own.Comps.Clear();
        yield return ("league", league, new());
        foreach (string t in CompStatsRule.Tabs.Skip(1)) yield return ("league-" + t.ToLowerInvariant(), league, new() { Tab = t });
        foreach (string t in CompStatsRule.MenTabs.Skip(1)) yield return ("men-" + t.ToLowerInvariant(), league, new() { Men = t, Tab = t == CompStatsRule.Keepers ? CompStatsRule.Duels : t == CompStatsRule.Creating ? CompStatsRule.Passing : t });
        var more = new CsPick { Cols = new() }; foreach (string k in new[] { "oposs", "shots", "ppda" }) { CompStatsRule.ColumnsOf(league, more.Tab, more.Cols); more.Cols.Turn(CompStatsRule.ListOfTab(more.Tab), k); } yield return ("league-own", league, more);
        var menu = new CsPick { Cols = more.Cols }; menu.Menu.Open = true; menu.Menu.X = 700; menu.Menu.Y = 200; menu.Menu.Col = "shots"; menu.Menu.Group = "Attack"; yield return ("league-menu", league, menu);
        yield return ("league-sorted", league, new() { Sort = "ga" });
        yield return ("league-back", league, new() { Sort = "xg", Back = true });
        yield return ("league-list", league, new() { List = "goals" });
        yield return ("league-bare", bare, new());
        yield return ("own-page", own, new());
        yield return ("cup", cup, new());
        yield return ("cup-list", cup, new() { List = "rat" });
        yield return ("ties", ties, new());
        yield return ("ties-list", ties, new() { List = "ga" });
        yield return ("long", lng, new());
        yield return ("long-list", lng, new() { List = "goals" });
        yield return ("first", First(), new());
        yield return ("new", Waiting(), new());
        yield return ("few", new CsFacts { Comp = Beker(), TableIn = true, PlayersIn = true, Settled = true }, new());
        yield return ("none", new CsFacts { Comp = Beker(), TableIn = true, PlayersIn = true, Settled = true, None = true }, new());
    }

    private const string Roda = "Roda JC Kerkrade";
    private static Named W(string name, string pic, byte kind = 0, string brief = "") => new() { Name = name, Raw = name, Ref = pic, Kind = kind, Brief = brief };
    private static Named Ered() => W("Eredivisie", "b_edw", 2); private static Named Ucl() => W("Champions League", "b_ucl", 2); private static Named Beker() => W("KNVB Beker", "b_edw", 2);
    private static void Among(CsFacts f, int at) { f.Comps.AddRange(new[] { Ered(), Ucl(), Beker() }); f.At = at; f.Tint = 0xFFE252; }

    // crest name games for against points, a game: xG, xG against; final third share, passes let through
    private const string Eredivisie = "ajax Ajax 7 15 3 19 1.66 .76 54.5 12.3|roda Roda_JC_Kerkrade 6 21 2 18 2.96 .54 73.7 12.2|az AZ 7 18 5 16 2.10 1.13 57.0 12.5|twente FC_Twente 7 9 5 13 1.33 1.15 60.4 13.6|sittard Fortuna_Sittard 7 12 8 12 1.15 1.28 60.0 17.9|feye Feyenoord 6 7 5 10 1.38 1.13 70.7 12.2|psv PSV_Eindhoven 7 8 7 10 1.19 .94 61.0 15.6|ado ADO_Den_Haag 7 9 9 10 1.18 1.59 29.7 18.1|gron FC_Groningen 7 9 11 10 1.59 1.74 53.7 14.6|heer sc_Heerenveen 7 4 12 10 1.04 1.49 55.5 16.8|cambuur Cambuur 7 8 13 9 1.02 1.59 42.4 17.6|nac NAC 7 7 5 8 .85 1.24 31.7 16.8|rkc RKC_Waalwijk 7 6 10 7 .99 1.41 25.0 22.7|willem Willem_II 7 6 14 6 .72 1.80 41.2 19.9|nec N.E.C. 7 6 12 5 1.22 1.33 61.9 12.0|volendam FC_Volendam 7 4 11 4 .99 1.34 35.1 15.4|gae Go_Ahead_Eagles 7 5 13 4 .50 1.83 47.1 17.8|utrecht FC_Utrecht 7 2 11 2 .91 1.19 44.1 17.7";
    private const string Europe = "athletic Athletic_Club|newcastle Newcastle|roda Roda_JC_Kerkrade|juve Juventus|benfica Benfica|arsenal Arsenal|kobenhavn FC_K\u00f8benhavn|bvb Dortmund|psv PSV_Eindhoven|lens2 Lens|shakhtar Shakhtar|lyon Lyon|rosenborg Rosenborg|mtel Maccabi_Tel_Aviv|x Real_Madrid|x Barcelona|x Bayern_M\u00fcnchen|x Inter|x Milan|x Napoli|x Paris_Saint-Germain|x Manchester_City|x Liverpool|x Chelsea|x Atl\u00e9tico_Madrid|x Sporting_CP|x Porto|x Club_Brugge|x Anderlecht|x Salzburg|x Leverkusen|x Leipzig|x Olympiacos|x Galatasaray|x Celtic|x Slavia_Praha";
    private static readonly string[] Names = ("Renzo|Mauricio Reyna|Thabiso Bartlett|Kevin de Vries|Sem van den Berg|Lars Jansen|Youssef El Khayati|Milan Kova\u010devi\u0107|Tijjani Bakker|Joost Visser|Rasmus H\u00f8jgaard|Emre Y\u0131lmaz|Noah Mulder|Daan Hendriks|Luuk Postma|Ibrahim Traor\u00e9|Finn Dijkstra|Oliver S\u00f8rensen|Cas Kuipers|Bram Willems|"
        + "Marouan Azarkan|Stijn de Groot|Ruben Vermeulen|Jesse Schouten|Thijs van Dam|Gabriel Nascimento|Teun Meijer|Alexander Lindstr\u00f6m|Koen Smit|Nikola Petrovi\u0107").Split('|');

    private static void Squad(CsFacts f, CsTeam t, Random r, int no, double games, int men)
    {
        for (int i = 0; i < men; i++)
        {
            int name = (no * 7 + i * 11) % Names.Length; bool gk = i % 11 == 0;
            var p = new CsPlayer { Who = W(t.Ours && i < 3 ? Names[i] : Names[name], "p_elmar"), Team = t, Ours = t.Ours };
            p.V["goals"] = gk ? 0 : Math.Floor(r.NextDouble() * r.NextDouble() * r.NextDouble() * (games + 2)); p.V["assists"] = gk ? 0 : Math.Floor(r.NextDouble() * r.NextDouble() * (games * 0.8 + 1));
            p.V["rat"] = 6.2 + 2 * r.NextDouble() * r.NextDouble(); p.V["pom"] = r.Next(9) == 0 ? 1 + r.Next(2) : 0; p.V["cs"] = gk ? r.Next((int)games) : 0;
            f.Players.Add(p);
            if (f.Comp.Name != "Eredivisie") continue;
            // about what the league's middle and best are (the owner's log of 0.18)
            double Z(double mid, double top) { double u = r.NextDouble(); return mid * (0.5 + u) + (top - mid) * Math.Pow(u, 6); }
            if (gk) { p.V["Con"] = Z(1.2, 2); double e = 68 + r.NextDouble() * 6; p.V["xSv%"] = e; p.V["Sv%"] = e - 8 + 16 * r.NextDouble(); p.V["xGP"] = -0.4 + 0.8 * r.NextDouble(); continue; }
            double xg = Z(0.1, 0.8); p.V["xG"] = xg; p.V["G"] = Math.Max(0, xg + (r.NextDouble() - 0.45) * 0.5);
            foreach (var (k, m, b) in new[] { ("Sh", 1.1, 4.8), ("SoT", 0.43, 2.2), ("Drb", 0.6, 4.9), ("FW", 0.67, 2.6), ("xA", 0.08, 0.5), ("CC", 0.17, 1.1), ("KP", 1.05, 3.3), ("Prog", 4, 11), ("Cr", 0.3, 2.4), ("Tck", 1.6, 4.2), ("Int", 1.9, 4.7), ("PossW", 6, 12.4), ("Press", 2, 5), ("Hdr", 1.5, 7.6), ("Clr", 0.91, 4.2) }) p.V[k] = Z(m, b);
            p.V["Pas%"] = 76 + 17 * r.NextDouble();
        }
    }
    private static CsTeam Side(CsFacts f, string crest, string name, int pos, double games, double gf, double ga, double pts)
    {
        var t = new CsTeam { Who = W(name, "c_" + crest, 0, name == Roda ? "Roda JC" : ""), Ours = name == Roda, Pos = pos, Points = pts, Games = games, For = gf, Against = ga };
        f.Teams.Add(t);
        return t;
    }

    internal static CsFacts League(bool graphs = true)
    {
        var f = new CsFacts { Comp = Ered(), TableIn = true, PlayersIn = true, Settled = true }; var r = new Random(4); int n = 0;
        Among(f, 0);
        foreach (var q in Eredivisie.Split('|').Select(s => s.Split(' ')))
        {
            double D(int i) => double.Parse(q[i], Sheet.Inv); n++;
            double games = D(2), third = D(8);
            var t = Side(f, q[0], q[1].Replace('_', ' '), n, games, D(3), D(4), D(5));
            t.V["xg"] = D(6) * games; t.V["xga"] = D(7) * games; t.V["cs"] = Math.Max(0, Math.Round(games - D(4) * 0.7)); t.V["yel"] = r.Next(4, 18); t.V["poss"] = 30 + third * 0.42; t.V["red"] = r.Next(3);
            Squad(f, t, r, n, games, 14);
            if (!graphs) continue;
            double share = 20 + third * 0.6;
            void G(string k, double v) => t.Graph[k] = v;
            G("Shots per Game", D(6) * 9); G("Shots on Target per Game", D(6) * 3.4); G("Expected Goals per Shot", 0.08 + r.NextDouble() * 0.06); G("Conversion Rate (%)", 6 + r.NextDouble() * 12); G("Set piece goals scored", r.Next(5));
            G("Passes Completed", share * 60); G("Passes Completed Against", (100 - share) * 60); G("Pass Completion Ratio (%)", 70 + third * 0.27); G("Passes Attempted per Game", 220 + third * 4.3);
            G("Final Third Passes For per game", third); G("Final Third Passes Against per game", 100 - third); G("Shots Faced per Game", D(7) * 9.5); G("Opposition Passes Per Defensive Action", D(9)); G("Tackles Won Ratio (%)", 62 + r.NextDouble() * 18);
            G("Non Penalty Expected Goals per 90", D(6) * 0.92); G("Blocks per Game", 6 + r.NextDouble() * 7); G("Clearances per Game", 9 + r.NextDouble() * 11); G("Headers Attempted per Game", 30 + r.NextDouble() * 16); G("Headers Won Ratio (%)", 42 + r.NextDouble() * 16); G("Tackles Attempted per Game", 10 + r.NextDouble() * 8);
            G("Opposition Conversion Rate (%)", 5 + r.NextDouble() * 12);
        }
        return f;
    }

    internal static CsFacts Many(Named comp, string teams, double games, int men)
    {
        var f = new CsFacts { Comp = comp, TableIn = true, PlayersIn = true, Settled = true, Mixed = true, Qualifying = true }; var r = new Random(9); int n = 0;
        foreach (var q in teams.Split('|').Select(s => s.Split(' ')))
        {
            n++;
            Squad(f, Side(f, q[0] == "x" ? "psv" : q[0], q[1].Replace('_', ' '), n, games, Math.Max(0, 8 - n / 5 + r.Next(-2, 2)), r.Next(1 + n / 5), Math.Max(0, 6 - n / 6)), r, n, games + 2, men);
        }
        return f;
    }
    internal static CsFacts Cup()
    {
        var f = Many(Ucl(), Europe, 2, 12); Among(f, 1);
        // a player of a club that went out in qualifying: FM lists them, the page does not
        f.Players.Add(new CsPlayer { Who = W("Gone Already", "p_elmar"), Team = new CsTeam { Who = W("Qualifier", "c_ado") }, V = { ["goals"] = 30 } });
        return f;
    }
    internal static CsFacts Knockout()
    {
        var f = Many(Beker(), string.Join("|", Eredivisie.Split('|').Select(s => string.Join(" ", s.Split(' ').Take(2)))), 1, 10);
        f.Teams.Clear(); f.Mixed = false; Among(f, 2);
        return f;
    }
    internal static CsFacts Long()
    {
        var f = Many(W("Campeonato Brasileiro Assa\u00ed S\u00e9rie A Betano", "b_edw", 2), string.Join("|", Enumerable.Range(0, 40).Select(i => "ado " + (i % 2 == 0 ? "Wolverhampton_Wanderers_Football_Club_MMXXVI" : "Borussia_M\u00f6nchengladbach_Bayern_M\u00fcnchen"))), 38, 14);
        for (int i = 0; i < 9; i++) f.Comps.Add(W("Campeonato Brasileiro Assa\u00ed S\u00e9rie A Betano", "b_edw", 2)); f.At = 2;
        foreach (var t in f.Teams) { t.For = 1188; t.Against = 1099; t.Points = 118; }
        foreach (var p in f.Players) { p.Who = W("Maximiliano Wojciechowski-Mastromatteo van der Wommen", "p_elmar"); p.V["goals"] += 100; p.V["rat"] = 10; }
        return f;
    }
    // one game played by some, nothing by the rest
    internal static CsFacts First()
    {
        var f = League(false); int i = 0;
        foreach (var t in f.Teams) { bool on = i++ < 6; t.Games = on ? 1 : 0; t.For = on ? 1 : 0; t.Against = on ? 1 : 0; t.V["xg"] = on ? 0.8 : 0; t.V["xga"] = on ? 1.1 : 0; }
        f.Players.RemoveAll(p => p.Team.Games == 0);
        return f;
    }
    internal static CsFacts Waiting() { var f = new CsFacts { Comp = Ered() }; Among(f, 0); return f; }
}
