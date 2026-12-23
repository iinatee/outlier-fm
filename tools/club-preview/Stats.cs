using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// Competitions to try their Stats pages with (also in Outlier.Tests): the league and the 36-team cup of the approved drawings (Fm Skin/screens/competitions/
// stats-v1), a cup of rounds without a table, one with everything longer than any likely, one just begun, and the pages before FM has answered. The teams'
// figures are the drawings'; the players' are made up around them, always the same ones.
internal static class Stats
{
    internal static IEnumerable<(string, Bx)> Pages(float w = 2061, float h = 889)
    {
        foreach (var (n, f, v) in All()) yield return ("stats-" + n, CompStatsPlan.Build(f, v, w, h));
    }
    internal static IEnumerable<(string, CsFacts, CsPick)> All()
    {
        var league = League(); var cup = Cup(); var ties = Knockout(); var lng = Long(); var first = First(); var wait = Waiting(); var few = Few();
        yield return ("teams", league, new());
        yield return ("teams-xg", league, new() { ByXg = true, Play = "Possession", Boxes = "Shots" });
        yield return ("teams-air", league, new() { Play = "In the air", Boxes = "Discipline" });
        yield return ("players", league, new() { Page = 1 });
        yield return ("players-keepers", league, new() { Page = 1, Graph = "Keepers", Total = true });
        yield return ("players-menu", league, new() { Page = 1, Graph = "Creating", Menu = "minutes" });
        foreach (string t in CompStatsRule.Tabs) yield return ("all-" + t.Replace(" ", "").ToLowerInvariant(), league, new() { Page = 2, Tab = t });
        yield return ("all-teams", league, new() { Page = 2, FigTeams = true });
        yield return ("all-teams-defending", league, new() { Page = 2, FigTeams = true, Tab = CompStatsRule.Defend });
        yield return ("cup-teams", cup, new());
        yield return ("cup-players", cup, new() { Page = 1, Pos = "ST", Minutes = 0 });
        yield return ("cup-stage", cup, new() { Menu = "stage" });
        yield return ("ties-teams", ties, new());
        yield return ("ties-players", ties, new() { Page = 1 });
        foreach (int p in new[] { 0, 1, 2 }) yield return ("long-" + p, lng, new() { Page = p, Minutes = 0 });
        foreach (int p in new[] { 0, 1, 2 }) yield return ("first-" + p, first, new() { Page = p });
        foreach (int p in new[] { 0, 1, 2 }) yield return ("new-" + p, wait, new() { Page = p });
        foreach (int p in new[] { 0, 1, 2 }) yield return ("few-" + p, few, new() { Page = p });
    }

    private const string Roda = "Roda JC Kerkrade";
    private static Named W(string name, string pic, byte kind = 0, string brief = "") => new() { Name = name, Raw = name, Ref = pic, Kind = kind, Brief = brief };

    // crest name games for against points, a game: xG, xG against; final third share, passes let through
    private const string Eredivisie = "ajax Ajax 7 15 3 19 1.66 .76 54.5 12.3|roda Roda_JC_Kerkrade 6 21 2 18 2.96 .54 73.7 12.2|az AZ 7 18 5 16 2.10 1.13 57.0 12.5|twente FC_Twente 7 9 5 13 1.33 1.15 60.4 13.6|sittard Fortuna_Sittard 7 12 8 12 1.15 1.28 60.0 17.9|feye Feyenoord 6 7 5 10 1.38 1.13 70.7 12.2|psv PSV_Eindhoven 7 8 7 10 1.19 .94 61.0 15.6|ado ADO_Den_Haag 7 9 9 10 1.18 1.59 29.7 18.1|gron FC_Groningen 7 9 11 10 1.59 1.74 53.7 14.6|heer sc_Heerenveen 7 4 12 10 1.04 1.49 55.5 16.8|cambuur Cambuur 7 8 13 9 1.02 1.59 42.4 17.6|nac NAC 7 7 5 8 .85 1.24 31.7 16.8|rkc RKC_Waalwijk 7 6 10 7 .99 1.41 25.0 22.7|willem Willem_II 7 6 14 6 .72 1.80 41.2 19.9|nec N.E.C. 7 6 12 5 1.22 1.33 61.9 12.0|volendam FC_Volendam 7 4 11 4 .99 1.34 35.1 15.4|gae Go_Ahead_Eagles 7 5 13 4 .50 1.83 47.1 17.8|utrecht FC_Utrecht 7 2 11 2 .91 1.19 44.1 17.7";
    private const string Europe = "athletic Athletic_Club|newcastle Newcastle|roda Roda_JC_Kerkrade|juve Juventus|benfica Benfica|arsenal Arsenal|kobenhavn FC_K\u00f8benhavn|bvb Dortmund|psv PSV_Eindhoven|lens2 Lens|shakhtar Shakhtar|lyon Lyon|rosenborg Rosenborg|mtel Maccabi_Tel_Aviv|x Real_Madrid|x Barcelona|x Bayern_M\u00fcnchen|x Inter|x Milan|x Napoli|x Paris_Saint-Germain|x Manchester_City|x Liverpool|x Chelsea|x Atl\u00e9tico_Madrid|x Sporting_CP|x Porto|x Club_Brugge|x Anderlecht|x Salzburg|x Leverkusen|x Leipzig|x Olympiacos|x Galatasaray|x Celtic|x Slavia_Praha";
    private static readonly string[] Names = ("Renzo|Mauricio Reyna|Thabiso Bartlett|Kevin de Vries|Sem van den Berg|Lars Jansen|Youssef El Khayati|Milan Kova\u010devi\u0107|Tijjani Bakker|Joost Visser|Rasmus H\u00f8jgaard|Emre Y\u0131lmaz|Noah Mulder|Daan Hendriks|Luuk Postma|Ibrahim Traor\u00e9|Finn Dijkstra|Oliver S\u00f8rensen|Cas Kuipers|Bram Willems|"
        + "Marouan Azarkan|Stijn de Groot|Ruben Vermeulen|Jesse Schouten|Thijs van Dam|Gabriel Nascimento|Teun Meijer|Alexander Lindstr\u00f6m|Koen Smit|Nikola Petrovi\u0107").Split('|');
    private static readonly string[] Spots_ = { "GK", "CB", "CB", "FB", "FB", "DM", "CM", "CM", "W", "W", "ST", "GK", "CB", "FB", "CM", "AM", "W", "ST" };

    private const string ManFigures = "Goals|Expected Goals|Non-Penalty xG|Shots|Shots on Target|Shots On Target %|Conversion Rate %|Penalties|Free Kick Goals|Offside|Dribbles Made|Average Minutes Per Goal|Fouled|Expected Goals Overperformance|Expected Goals Underperformance|Assists|Expected Assists|Open Play Expected Assists|Key Passes|Open Play Key Passes|Chances Created|"
        + "Progressive Passes|Passes Attempted|Passes Completed|Pass Completion %|Crosses Attempted|Crosses Completed|Crosses Completed %|Possession Won|Possession Lost|Tackles Won|Tackles Attempted|Tackles Won %|Key Tackles|Interceptions Made|Blocks|Clearances|Pressures Attempted|Pressures Completed|Fouls Made|Mistakes Leading to Goals|"
        + "Headers Won|Headers Lost|Headers Won %|Key Headers|Distance Covered|High Intensity Sprints|Clean Sheets|Conceded|Saves|Expected Goals Prevented|Save %|Expected Save %|Penalties Saved|Appearances|Starting Appearances|Average Rating|Player of the Match|Games Won|Games Lost|Yellow Cards|Red Cards|Shots From Outside The Box|Goals From Outside The Box";
    private const string TeamFigures = "Goals|Conceded|Expected Goals For|Expected Goals Against|Shots|Shots on Target|Conversion Rate %|Average Possession|Clean Sheets|Yellow Cards|Red Cards|Final Third Passes|Passes Per Defensive Action|Passes Attempted|Pass Completion %|Tackles Won|Fouls Made|Headers Won|Headers Won %|Corners|Average Attendance";

    private static void Books(CsFacts f, bool all = true)
    {
        int n = 1;
        foreach (string s in ManFigures.Split('|')) { f.ManBook.Add(n++, s); if (!s.Contains('%') && !s.StartsWith("Average") && !s.Contains("perf")) f.ManBook.Add(n++, s + " per 90"); }
        foreach (string s in (all ? TeamFigures : "Goals|Conceded|Expected Goals For|Expected Goals Against|Average Possession|Clean Sheets|Yellow Cards|Red Cards").Split('|')) f.TeamBook.Add(n++, s);
    }
    private static void In(CsFacts f)
    {
        f.TeamsIn = f.PlayersIn = f.Settled = true;
        foreach (string k in f.TeamBook.Figs.Keys) f.TeamGot.Add(k);
        foreach (string k in f.ManBook.Figs.Keys) f.ManGot.Add(k);
        CompStatsPlan.Sum(f);
    }

    private static void Squad(CsFacts f, CsTeam t, Random r, int no, double xg, double xga, double games, int men)
    {
        double R(double a, double b) => a + (b - a) * r.NextDouble();
        for (int i = 0; i < men; i++)
        {
            string pos = Spots_[i % Spots_.Length]; bool first = i < 11, gk = pos == "GK"; double m = Math.Round(games * 90 * (first ? R(0.6, 1) : R(0.02, 0.5))), g = m / 90;
            int name = (no * 7 + i * 11) % Names.Length;
            var p = new CsPlayer { Who = W(t.Ours && i < 3 ? Names[i] : i % 5 == 4 ? Names[name].Split(' ')[^1] : Names[name], "p_elmar"), Team = t, Pos = pos, Minutes = Math.Max(1, m) };
            double fwd = pos switch { "ST" => 1, "AM" => 0.6, "W" => 0.55, "CM" => 0.3, "DM" => 0.15, "FB" => 0.12, "CB" => 0.1, _ => 0 }, def = pos switch { "CB" => 1, "DM" => 0.9, "FB" => 0.8, "CM" => 0.5, "GK" => 0.1, _ => 0.3 };
            void V(string k, double v) { if (f.ManBook.Has(k)) p.V[k] = v; }
            double x = g * fwd * xg * R(0.2, 0.55), shots = Math.Round(x * R(5, 9)), pass = Math.Round(g * R(25, 70)), won = Math.Round(g * def * R(1, 3.4)), hd = Math.Round(g * (def + fwd) * R(1, 5));
            V("xg", x); V("npxg", x * 0.9); V("shots", shots); V("sot", Math.Round(shots * R(0.2, 0.6))); V("goals", Math.Min(shots, Math.Round(x * R(0.5, 1.6)))); V("xgo", Math.Round(p.V["goals"] - x, 2));
            if (shots > 0) { V("sotp", 100 * p.V["sot"] / shots); V("conv", 100 * p.V["goals"] / shots); }
            V("offs", Math.Round(g * fwd * R(0, 1.5))); V("drib", Math.Round(g * (0.1 + fwd) * R(0.5, 4))); V("fouled", Math.Round(g * R(0.2, 2)));
            double xa = gk ? 0 : g * (0.05 + (pos is "W" or "AM" or "FB" ? 0.2 : 0.08) * R(0.3, 1.5)); V("xa", xa); V("opxa", xa * 0.8); V("assists", Math.Round(xa * R(0.3, 1.7))); V("kp", Math.Round(xa * R(7, 12))); V("opkp", Math.Round(xa * R(5, 8))); V("ch", Math.Round(xa * R(1, 3)));
            V("prog", Math.Round(g * R(1, 9))); V("pass", pass); V("passp", R(68, 94)); V("passc", Math.Round(pass * p.V["passp"] / 100)); V("cro", Math.Round(g * (pos is "W" or "FB" ? R(2, 6) : R(0, 1)))); V("croc", Math.Round(p.V.GetValueOrDefault("cro") * 0.25)); V("crop", R(10, 40));
            V("won", Math.Round(g * R(3, 11))); V("lost", Math.Round(g * R(5, 14))); V("tck", won); V("tckall", Math.Round(won * 1.4)); V("tckp", R(50, 95)); V("ktck", Math.Round(won * 0.1)); V("int", Math.Round(g * def * R(1, 4))); V("blk", Math.Round(g * def * R(0.2, 1.5))); V("clr", Math.Round(g * def * R(0.5, 4)));
            V("press", Math.Round(g * R(5, 18))); V("pressc", Math.Round(g * R(1, 5))); V("foul", Math.Round(g * R(0.3, 2))); V("err", r.Next(12) == 0 ? 1 : 0); V("head", hd); V("headl", Math.Round(hd * R(0.4, 1.4))); V("headp", R(30, 80)); V("khead", Math.Round(hd * 0.1));
            V("dist", g * R(gk ? 4 : 9.5, gk ? 5.5 : 13)); V("spr", Math.Round(g * R(gk ? 0 : 5, gk ? 1 : 22))); V("apps", Math.Min(games, Math.Ceiling(g + 0.3))); V("starts", Math.Round(g)); V("rat", R(6.3, 7.9)); V("pom", first && r.Next(5) == 0 ? 1 : 0); V("gw", Math.Round(games * 0.4)); V("gl", Math.Round(games * 0.3));
            V("yel", r.Next(3)); V("red", r.Next(25) == 0 ? 1 : 0);
            if (gk) { double faced = Math.Round(g * R(3, 5)); V("saves", Math.Round(faced * R(0.6, 0.85))); V("conc", faced - p.V["saves"]); V("xgp", xga * g * R(-0.3, 0.35)); V("savep", R(55, 88)); V("xsavep", R(62, 80)); V("cs", Math.Round(g * R(0, 0.5))); }
            foreach (string k in f.ManBook.Figs.Keys.Where(k => k.StartsWith("fm:"))) p.V[k] = r.Next(6);
            f.Players.Add(p);
        }
    }

    private static CsTeam Side(CsFacts f, string crest, string name, int pos, double games, double gf, double ga, double pts, double xg, double xga, double third, double press, Random r)
    {
        var t = new CsTeam { Who = W(name, "c_" + crest, 0, name == Roda ? "Roda JC" : ""), Ours = name == Roda, Pos = pos, Points = pts, Games = games };
        void V(string k, double v) { if (f.TeamBook.Has(k)) t.V[k] = v; }
        V("goals", gf); V("conc", ga); V("xg", xg * games); V("xga", xga * games); V("f3", Math.Round(third * 2.4 * games)); V("ppda", press); V("poss", 30 + third * 0.42); V("shots", Math.Round(xg * games * (7 + r.NextDouble() * 4))); V("sot", Math.Round(xg * games * 3.4)); V("conv", 100 * gf / Math.Max(1, t.V.GetValueOrDefault("shots", 1)));
        V("cs", Math.Max(0, Math.Round(games - ga * 0.7))); V("yel", r.Next(4, 18)); V("red", r.Next(3)); V("pass", Math.Round(games * (260 + third * 5))); V("passp", 68 + third * 0.3); V("tck", Math.Round(games * (9 + r.NextDouble() * 9))); V("foul", Math.Round(games * (7 + r.NextDouble() * 7))); V("head", Math.Round(games * (12 + r.NextDouble() * 20))); V("headp", 38 + r.NextDouble() * 24);
        foreach (string k in f.TeamBook.Figs.Keys.Where(k => k.StartsWith("fm:"))) t.V[k] = k.Contains("attend") ? 8000 + r.Next(40000) : r.Next(20, 60);
        f.Teams.Add(t);
        return t;
    }

    internal static CsFacts League()
    {
        var f = new CsFacts { Comp = W("Eredivisie", "b_edw", 2), Table = true }; var r = new Random(4); int n = 0; Books(f);
        foreach (var q in Eredivisie.Split('|').Select(s => s.Split(' ')))
        {
            double D(int i) => double.Parse(q[i], Sheet.Inv); n++;
            Squad(f, Side(f, q[0], q[1].Replace('_', ' '), n, D(2), D(3), D(4), D(5), D(6), D(7), D(8), D(9), r), r, n, D(6), D(7), D(2), 24);
        }
        f.Stages.Add(("Eredivisie", 0)); In(f);
        return f;
    }

    private static CsFacts Many(string comp, string teams, double games, bool table, int men, bool all = true)
    {
        var f = new CsFacts { Comp = W(comp, "b_ucl", 2), Table = table }; var r = new Random(9); int n = 0; Books(f, all);
        foreach (var q in teams.Split('|').Select(s => s.Split(' ')))
        {
            n++; double xg = 2.4 - n * 0.035 + r.NextDouble() * 0.6, xga = 0.7 + n * 0.03 + r.NextDouble() * 0.6;
            var t = Side(f, q[0] == "x" ? "psv" : q[0], q[1].Replace('_', ' '), table ? n : 0, games, Math.Round(xg * games * 1.1), Math.Round(xga * games), Math.Max(0, 6 - n / 6), xg, xga, 40 + r.NextDouble() * 30, 9 + r.NextDouble() * 9, r);
            Squad(f, t, r, n, xg, xga, games, men);
            if (!table) t.Points = double.NaN;
        }
        In(f);
        return f;
    }
    internal static CsFacts Cup()
    {
        var f = Many("Champions League", Europe, 2, true, 16);
        f.Stages.AddRange(new[] { ("League Phase", 6), ("Third Qualifying Round", 3), ("Play-Off Round", 4), ("All stages", -1) });
        return f;
    }
    // no table, and FM without the figures of the two graphs first in line
    internal static CsFacts Knockout() => Many("KNVB Beker", string.Join("|", Europe.Split('|').Take(14)) + "|" + string.Join("|", Eredivisie.Split('|').Take(8).Select(s => string.Join(" ", s.Split(' ').Take(2)))), 1, false, 14, false);

    internal static CsFacts Long()
    {
        var f = Many("Campeonato Brasileiro Assa\u00ed S\u00e9rie A Betano", string.Join("|", Enumerable.Range(0, 40).Select(i => "ado " + (i % 2 == 0 ? "Wolverhampton_Wanderers_Football_Club_MMXXVI" : "Borussia_M\u00f6nchengladbach_Bayern_M\u00fcnchen"))), 38, true, 26);
        foreach (var p in f.Players) p.Who = W("Maximiliano Wojciechowski-Mastromatteo van der Wommen", "p_elmar");
        foreach (var p in f.Players) foreach (string k in p.V.Keys.ToList()) if (CompStatsRule.Of(k)?.Kind == CsKind.Count) p.V[k] *= 14;
        f.Stages.AddRange(Enumerable.Range(0, 30).Select(i => ("Second Qualifying Round of the Championship Group " + i, i)));
        return f;
    }
    // one game played by some, nothing by the rest
    internal static CsFacts First()
    {
        var f = Many("Eredivisie", string.Join("|", Europe.Split('|').Take(18)), 1, true, 11);
        foreach (var t in f.Teams.Skip(6)) { t.Games = 0; foreach (string k in t.V.Keys.ToList()) t.V[k] = 0; }
        f.Players.RemoveAll(p => p.Team.Games == 0);
        return f;
    }
    // figures FM names, and nobody in them
    internal static CsFacts Few() { var f = new CsFacts { Comp = W("Johan Cruijff Schaal", "b_edw", 2) }; Books(f); In(f); return f; }
    internal static CsFacts Waiting() => new() { Comp = W("Eredivisie", "b_edw", 2) };
}
