using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// Clubs to try the pages with (also in Outlier.Tests): one with everything (the owner's own, from his screenshots), one with next to
// nothing, and one whose names, sums and lists are longer than any likely.
internal static class Clubs
{
    // His own club's page with the board in its header, and what opens over it
    internal static IEnumerable<(string, Bx)> Boards(float w = 2257.5f, float h = 859.7f)
    {
        yield return ("hd-board", ClubPlan.Build(Palace(), w, h));
        { var f = Palace(); var p = ClubPlan.Build(f, w, h); p.Add(ClubBoard.Asked(f, p)); yield return ("hd-board-asked", p);
          p = ClubPlan.Build(f, w, h); var on = p.Kids.Find(k => k.Key == ClubBoard.Key); float mx = on.X + on.W - 234; p.Add(MatchGrid.Lists(w, h, mx, 58, 220, new[] { "Facilities Requests   \u203a", "Financial Requests   \u203a", "Networking Requests   \u203a", "Personal Requests   \u203a", "Stadium Requests   \u203a", "Staff Requests   \u203a" }, 1, "x"));
          p.Add(MatchGrid.Lists(w, h, mx - 254, 58 + 28, 250, new[] { "Increase Transfer Budget", "Increase Wage Budget", "Increase Junior Coaching Budget" }, 0, "x")); yield return ("hd-board-menu", p);
          p = ClubPlan.Build(f, w, h); var c = ClubBoard.Says(f.Board); c.X = on.X + 8; c.Y = 110; p.Add(c); yield return ("hd-board-says", p);
          f = Palace(); f.Club = W("Borussia M\u00f6nchengladbach"); f.Ground = "Stadion im Borussia-Park"; f.Holds = "54,042"; yield return ("hd-board-long", ClubPlan.Build(f, w, h));
          f = Long(); f.Home = true; f.Board = Palace().Board; yield return ("hd-board-longest", ClubPlan.Build(f, w, h));
          f = Palace(); f.Board.Asked.Clear(); f.Board.Advice = -1; yield return ("hd-board-none", ClubPlan.Build(f, w, h));
          f = Palace(); f.Board = new BoardFacts(); yield return ("hd-board-empty", ClubPlan.Build(f, w, h));
          f = Palace(); f.Board.Asked[0].Name = "Increase Junior Coaching and Youth Recruitment Budget"; f.Board.Asked[0].Said = "In Progress"; p = ClubPlan.Build(f, w, h); p.Add(ClubBoard.Asked(f, p)); yield return ("hd-board-words", p); }
    }

    internal static IEnumerable<(string, Bx)> Pages(float w = 2257.5f, float h = 859.7f)
    {
        foreach (var (n, f) in new[] { ("big", Big()), ("small", Small()), ("long", Long()), ("new", new ClubFacts { GamesIn = true, TableIn = true, NewsIn = true }), ("unanswered", Unanswered()) }) { yield return ("club-" + n, ClubPlan.Build(f, w, h)); }
        yield return ("hd-liverpool", ClubPlan.Build(Liverpool(), w, h));
        var hd = Liverpool(); foreach (var k in hd.Kits) k.Pic = null; yield return ("hd-drawn", ClubPlan.Build(hd, w, h));
        hd = Big(); hd.Home = true; hd.Mood = "Very Determined"; hd.Kits[0].Pic = "k_roda_home"; hd.Kits[1].Pic = "k_roda_away"; hd.Kits[2] = null; yield return ("hd-roda", ClubPlan.Build(hd, w, h));
        hd = Long(); hd.Home = true; hd.Links = false; yield return ("hd-long", ClubPlan.Build(hd, w, h));
        hd = Liverpool(); hd.Kits = new Kit[3]; yield return ("hd-none", ClubPlan.Build(hd, w, h));
        var e = Big(); e.Chosen = true; e.ExpectedIn = true; yield return ("club-expected", ClubPlan.Build(e, w, h));
        // the same places with the ball and without, as Roda's own tactic has them
        var q = Big(); foreach (var o in q.Played11.Men) o.Out = o.In; q.Played11.OutShape = q.Played11.InShape; yield return ("club-same", ClubPlan.Build(q, w, h));
        foreach (var (n, f) in new[] { ("big", BigHistory()), ("small", SmallHistory()), ("long", LongHistory()), ("new", new HistoryFacts()) }) yield return ("history-" + n, ClubHistoryPlan.Build(f, w, h));
        var m = BigHistory(); m.Mine = true; m.BestOf = "2032/33"; m.OtherName = "Feyenoord"; m.Other.AddRange(Finish("Eredivisie", "ED", 2, 4, 3, 5, 3, 1, 1, 2, 3, 3, 1, 3, 2, 3, 4, 4, 2, 2, 1, 3)); yield return ("history-mine", ClubHistoryPlan.Build(m, w, h));
    }

    private static Named W(string name, string pic = "") => new() { Name = name, Raw = name, Ref = pic };
    private static Man M(string name, string shirt, string pic, int no, int i, int o, double r, int? score = null, string best = "", int? pct = null, int g = 0, int a = 0) =>
        new() { P = W(name, pic), Shirt = shirt, No = no, In = i, Out = o, Rating = r, Score = score, Best = best, Pct = pct, Goals = g, Assists = a, Why = "Too few minutes" };
    private const int GK = 1, DR = 4, DL = 8, DC = 16, WBR = 32, WBL = 64, DM = 128, MR = 256, ML = 512, MC = 1024, AMR = 2048, AML = 4096, AMC = 8192, ST = 16384, L = 1 << 20, R = 1 << 21;
    private static Game G(string opp, string pic, string score, bool home, string comp, string cpic, string day) => new() { Opp = W(opp, pic), Score = score, Home = home, Comp = W(comp, cpic), Day = day, Result = ClubRead.Result(score) };
    private static Move V(string n, string pic, string club, string cpic, string fee) => new() { P = W(n, pic), Club = W(club, cpic), Shown = fee };
    private static Trophy T(string n, string pic, string won, string second = "") { var a = ClubRead.Years(won); var b = ClubRead.Years(second); return new Trophy { Comp = W(n, pic), Won = a.Count, WonIn = a, Second = b.Count, SecondIn = b }; }
    private static IEnumerable<LeagueYear> Finish(string comp, string sh, params int[] at) => at.Select((p, i) => new LeagueYear { Level = 1, Place = p, Teams = 18, Comp = comp, CompShort = sh, Year = $"{2013 + i}/{(14 + i) % 100:00}" });

    internal static ClubFacts Big()
    {
        var f = new ClubFacts
        {
            GamesIn = true, TableIn = true, NewsIn = true,
            Club = W("Roda JC Kerkrade", "crest"), Nation = W("Netherlands", "flag"), Founded = "1962", Status = "Professional", Reputation = "Worldwide", Finances = "Rich", Mood = "Fairly Determined",
            Ground = "Parkstad Limburg Stadion", Holds = "19,979", Colour = 0xF2CF1D, Ours = true, League = W("Eredivisie", "i_ed"), Place = "2nd", Media = "Predicted to finish 2nd", Points = 18, Played = 6, Peers = "vs Eredivisie peers",
            HonoursIn = true, SeasonOf = "2033/34", Older = true, InN = 9, InSum = "\u00a3243M", OutN = 58, OutSum = "\u00a3245M", Crowd = "19,412", Tickets = "14,870", Owner = "Enjoying life at the club", Training = "State of the art", Youth = "Superb", Business = "Extensive",
        };
        f.Kits[0] = new Kit { Back = 0xF2CF1D, Fore = 0x15181C }; f.Kits[1] = new Kit { Back = 0x23272E, Fore = 0xF2CF1D }; f.Kits[2] = new Kit { Back = 0xEDF0F4, Fore = 0x15181C };
        f.Last.AddRange(new[] { G("RKC Waalwijk", "c_rkc", "2 - 0", true, "Eredivisie", "i_ed", "3/9/2033"), G("SC Cambuur", "c_cambuur", "1 - 3", false, "Eredivisie", "i_ed", "7/9/2033"), G("Barcelona", "c_barca", "2 - 0", true, "Champions League", "i_ucl", "11/9/2033"), G("Napoli", "c_napoli", "0 - 2", false, "Champions League", "i_ucl", "14/9/2033"), G("FC Utrecht", "c_utrecht", "2 - 0", true, "Eredivisie", "i_ed", "18/9/2033") });
        f.Next.AddRange(new[] { G("FC Groningen", "c_gron", "", false, "Eredivisie", "i_ed", "9/10/2033"), G("Feyenoord", "c_feye", "", true, "Eredivisie", "i_ed", "12/10/2033"), G("PSV Eindhoven", "c_psv", "", false, "Eredivisie", "i_ed", "15/10/2033") });
        f.People.AddRange(new[] {
            new Person { Role = "Manager", P = W("Nate Hazell", "f_hazell"), Player = false, Line = "5-2-2-1", Big = "81%", Small = "win rate" }, new Person { Role = "Captain", P = W("Thabiso Bartlett", "f_bartlett"), Line = "GK, 22", Big = "\u00a358M", Small = "value" },
            new Person { Role = "Key player", P = W("Renzo", "f_renzo"), Line = "M/AM (C), 21", Big = "\u00a3112M", Small = "value" }, new Person { Role = "Hot prospect", P = W("Sergio Misffut", "f_misffut"), Line = "M/AM (C), 18", Big = "\u00a324M", Small = "value" } });
        f.Leaders.AddRange(new[] { new Leader { What = "Best average rating", P = W("Mauricio Reyna", "f_reyna"), Value = "7.94", Ink = Sheet.RatingInk(7.94) }, new Leader { What = "Top goalscorer", P = W("Renzo", "f_renzo"), Value = "8" }, new Leader { What = "Most assists", P = W("Mauricio Reyna", "f_reyna"), Value = "5" } });
        var men = new[] {
            M("Thabiso Bartlett", "Bartlett", "f_bartlett", 1, GK, GK, 7.3, 79, "Save %", 97), M("Ivandro Fl\u00f4r", "Fl\u00f4r", "f_flor", 4, DC | L, DC | L, 7.19, 71, "Intercept.", 93), M("Nicol\u00f2 Capobianco", "Capobianco", "f_capobianco", 2, DC, DC, 6.9, 54, "Aerial %", 81),
            M("Gilberto", "Gilberto", "f_gilberto", 3, DC | R, DC | R, 7.0, 63, "Prog. passes", 97), M("Damian Borowicz", "Borowicz", "f_borowicz", 25, DM | L, MC | L, 7.1, 63, "Key passes", 96), M("Louis Breant", "Breant", "f_breant", 6, DM | R, MC | R, 6.9, 56, "Pass %", 90),
            M("Jasper Willems", "Willems", "f_willems", 14, WBL, DL, 7.2, null, a: 1), M("Yahzion Winklaar", "Winklaar", "f_winklaar", 17, WBR, DR, 6.8, 67, "Prog. passes", 96), M("Moise Vlad Paul", "Paul", "f_paul", 10, AMC | R, MR, 6.8, 65, "xA", 96),
            M("Renzo", "Renzo", "f_renzo", 7, AMC | L, ML, 8.1, 76, "Key passes", 99, 2), M("Jos\u00e9 Amorim", "Amorim", "f_amorim", 9, ST, ST, 7.5, 62, "xA", 99, a: 1) };
        f.Played11 = new Eleven { Known = true, Said = "Beat FC Utrecht 2 - 0, 18 Sep", InShape = "5-2-2-1", OutShape = "5-4-1" }; f.Played11.Men.AddRange(men);
        f.Home = true; f.Links = false;
        f.Expected = new Eleven { Known = true, Average = true, Said = f.Expected.Said, InShape = "5-2-2-1", OutShape = "5-4-1" }; f.Expected.Men.AddRange(men.Select(m => { var c = M(m.P.Name, m.Shirt, (string)m.P.Ref, m.No, m.In, m.Out, m.P.Name == "Jasper Willems" ? double.NaN : 6.61 + m.No % 9 * 0.17, m.Score, m.Best, m.Pct); return c; }));
        f.News.AddRange(new[] { new Story { Title = "Roda JC Kerkrade favourites for FC Groningen clash", Age = "1d ago" }, new Story { Title = "Davidson turns heads for Roda JC Kerkrade B", Age = "19h ago" }, new Story { Title = "Sell-out expected for Roda JC Kerkrade match against the champions of last season", Age = "1d ago" } }); f.News[0].Opens = true;
        f.Honours.AddRange(Honours()); f.Seasons.AddRange(Seasons());
        f.In.AddRange(new[] { V("Nicol\u00f2 Capobianco", "t_capob", "Inter", "c_inter", "\u00a367M"), V("Cristi\u00e1n C\u00e1ceres", "t_caceres", "San Lorenzo", "c_slo", "\u00a314M"), V("Sergio Misffut", "t_misf", "CCF", "c_ccf", "\u00a35.75M") });
        f.Out.AddRange(new[] { V("Luca Santoro", "t_vargas", "Inter", "c_inter", "\u00a338.5M"), V("Cheikh Ndiaye", "t_ralen", "Lens", "c_lens", "\u00a324M"), V("Finn Halvorsen", "t_cavalcante", "PSV", "c_psv", "\u00a311M") });
        return f;
    }

    private static IEnumerable<Trophy> Honours() => new[] {
        T("Champions League", "i_ucl", "2032/33"), T("Eredivisie", "i_ed", "1956 (as Rapid JC Heerlen), 2028, 2033", "1959, 1995, 2032"), T("KNVB Beker", "i_knvb", "1997, 2000, 2031", "1976, 1988, 2030"),
        T("UEFA Super Cup", "i_sc", "2033"), T("Johan Cruijff Schaal", "i_jcs", "2028, 2033", "1997, 2000, 2031"), T("Keuken Kampioen Divisie", "i_ed", "1973, 1983, 2027", "2015, 2024") };
    private static IEnumerable<LeagueYear> Seasons()
    {
        var at = new (int L, int P, int F)[] { (1, 18, 2), (2, 3, 1), (1, 14, 0), (1, 17, 0), (1, 16, 2), (2, 12, 0), (2, 16, 0), (2, 7, 0), (2, 4, 0), (2, 14, 0), (2, 2, 0), (2, 11, 0), (2, 7, 0), (2, 1, 1), (1, 1, 0), (1, 5, 0), (1, 5, 0), (1, 5, 0), (1, 2, 0), (1, 1, 0) };
        return at.Select((q, i) => new LeagueYear { Level = q.L, Place = q.P, Fate = q.F, Teams = q.L == 1 ? 18 : 20, Year = $"{2013 + i}/{(14 + i) % 100:00}", Comp = q.L == 1 ? "Eredivisie" : "Keuken Kampioen Divisie", CompShort = q.L == 1 ? "ED" : "KKD" });
    }

    internal static ClubFacts Liverpool()
    {
        var f = Big();
        f.Club = W("Liverpool", "c_liv"); f.Nation = W("England", "f_eng"); f.Founded = "1892"; f.Mood = "Very Determined"; f.Ground = "Anfield"; f.Holds = "61,276"; f.Colour = 0xD00027; f.Home = false; f.Links = true; f.Peers = "vs Premier League peers"; f.Played11.Said = "Beat Everton 2 - 0, 18 Sep";
        f.Kits[0] = new Kit { Back = 0xA31F3D, Fore = 0xFFFFFF, Pic = "k_liv_home" }; f.Kits[1] = new Kit { Back = 0xFFFFFF, Fore = 0xA31F3D, Pic = "k_liv_away" }; f.Kits[2] = new Kit { Back = 0x050505, Fore = 0xBBBBBB, Pic = "k_liv_third" };
        return f;
    }

    internal static ClubFacts Palace()
    {
        var f = Big(); f.Club = W("Crystal Palace"); f.Nation = W("England", "f_eng"); f.Founded = "1861"; f.Colour = 0x8A1E24; f.Status = "Professional"; f.Reputation = "National"; f.Finances = "Secure"; f.Mood = "Highly Ambitious"; f.Ground = "Selhurst Park"; f.Holds = "25,486"; f.Home = true;
        f.Board = new BoardFacts { Grade = 12, Says = "A sentence of the board's about the season so far, as long as one of theirs may be when they are pleased", Budget = "\u00a336.5M", Wages = "\u00a329K p/w", AskedIn = true, Advice = 7, Ask = new FmAct(), Advise = new FmAct(), Adjust = new FmAct { Text = "Adjust" } };
        f.Board.Points.AddRange(new[] { ("Something the board is pleased with", true), ("Another thing it is pleased with, which takes a few more words to say than there are in one line", true), ("Something it is not pleased with", false) });
        foreach (var (n, m, r, s) in new[] { ("Improve Training Facilities", (2027, 3, 1), 0, "Waiting for an answer"), ("Improve Youth Facilities", (2027, 1, 12), 1, "Agreed"), ("Increase Transfer Budget", (2026, 12, 4), -1, "Refused") }) f.Board.Asked.Add(new BoardAsk { Name = n, Made = m, Result = r, Said = s, Came = "What came of it" });
        return f;
    }

    internal static ClubFacts Small()
    {
        var f = new ClubFacts { GamesIn = true, TableIn = true, NewsIn = true, HonoursIn = true, Club = W("Marske"), Nation = W("England"), Founded = "1956", Status = "Amateur", Reputation = "Local", Finances = "Insecure", Ground = "GER Stadium", Holds = "2,500", League = W("Northern Premier League Division One East"), Place = "14th", Points = 1, Played = 1, SeasonOf = "2026/27", InN = 1, InSum = "\u00a30", OutN = 4, OutSum = "\u00a312.5K", Peers = "" };
        f.Kits[0] = new Kit { Back = 0x111111, Fore = 0x2F7FD6 };
        f.Last.Add(new Game { Opp = W("Stocksbridge Park Steels"), Score = "1 - 1", Comp = W("Northern Premier League"), Result = 0 });
        f.People.Add(new Person { Role = "Manager", P = W("Carl Jarrett"), Player = false, Line = "4-4-2" });
        f.People.Add(new Person { Role = "Captain" });
        f.Leaders.Add(new Leader { What = "Best average rating" });
        int[] p = { GK, DR, DC | R, DC | L, DL, MR, MC | R, MC | L, ML, ST, ST };
        f.Played11 = new Eleven { Known = true, Said = "Drew with Stocksbridge Park Steels 1 - 1, 15 Aug", InShape = "4-4-2" };
        for (int i = 0; i < p.Length; i++) f.Played11.Men.Add(M("Player " + (i + 1), "Player " + (i + 1), "", i + 1, p[i], 0, 6.4 + i * 0.1));
        // most deals of a small club have no fee (0.10.23)
        Move D(string n, string club, double fee, bool loan = false) => new() { P = W(n), Club = new Named(club), Fee = fee, Loan = loan, Shown = ClubPlan.DealSaid(fee, loan, v => TransferPlan.Money(v, "\u00a3")) };
        f.In.Add(D("Ben Hollis", "", 0));
        f.Out.AddRange(new[] { D("Tom Ashworth", "Gateshead", 12500), D("Lewis Marr", "Spennymoor Town", TransferPlan.Undisclosed), D("Jamie Oduya", "Whitby Town", double.NaN, true), D("Callum Reay", "", 0) });
        return f;
    }

    // Roda on their match day in 0.13.0: FM answered what is asked of the club alone, nothing that needs its team or season by name
    internal static ClubFacts Unanswered()
    {
        var f = Big();
        f.GamesIn = f.TableIn = f.NewsIn = false; f.Media = "Predicted to finish 1st";
        f.Points = f.Played = double.NaN; f.Last.Clear(); f.Next.Clear(); f.News.Clear(); f.Seasons.Clear(); f.In.Clear(); f.Out.Clear();
        f.InN = f.OutN = -1; f.InSum = f.OutSum = ""; f.Played11 = new Eleven(); f.Expected = new Eleven { Average = true };
        return f;
    }

    internal static ClubFacts Long()
    {
        var f = Big();
        f.Club = W("Club Social y Deportivo Defensa y Justicia de Florencio Varela"); f.Nation = W("Bosnia and Herzegovina"); f.Ground = "Estadio Norberto \"Tito\" Tomaghello"; f.Mood = "Fairly Professional"; f.Media = "Mid-table";
        f.Home = true; f.Place = "18th"; f.Media = "Predicted to finish 18th"; f.Colour = 0x0A1A4A; f.League = W("Liga Profesional de F\u00fatbol Argentino"); f.Owner = "Looking to sell"; f.Business = "Above average"; f.Training = "Below average"; f.Youth = "Below average"; f.OutSum = "\u00a31.25BN";
        foreach (var m in f.Played11.Men) { m.P = W("Maximiliano Schwarzenbacher", (string)m.P.Ref); m.Shirt = "Schwarzenbacher"; m.Best = "Prog. passes"; m.Goals = 3; m.Assists = 1; }
        foreach (var l in f.Leaders) l.P = W("Maximiliano Schwarzenbacher"); foreach (var q in f.People) { q.P = W("Maximiliano Schwarzenbacher"); q.Line = "D/WB/M/AM (RLC), 23"; q.Big = "\u00a3112.5M"; }
        foreach (var q in f.In.Concat(f.Out)) { q.P = W("Maximiliano Schwarzenbacher"); q.Shown = "\u00a3105.75M"; }
        foreach (var q in f.Next) q.Opp = W("Borussia M\u00f6nchengladbach");
        foreach (var q in f.Honours) { q.Comp = W("Scottish Professional Football League Trophy"); q.Won = 28; }
        foreach (var s in f.Seasons) s.CompShort = s.Level == 1 ? "Championship" : "League One";
        f.Played11.Said = "Beat Borussia M\u00f6nchengladbach 10 - 0, 18 Sep";
        return f;
    }

    internal static HistoryFacts BigHistory()
    {
        var f = new HistoryFacts { HonoursIn = true, Club = W("Roda JC Kerkrade", "crest"), Colour = 0xF2CF1D, Ours = true, Founded = 1962, Now = 2034, Began = 2027, CanCompare = true, Since = "28/11/2026", SeasonsKnown = true, Older = true };
        f.Honours.AddRange(Honours()); f.Seasons.AddRange(Seasons());
        Mark K(string i, string w, string v, string n, string who = null, string pic = "") => new() { Icon = i, What = w, Value = v, Note = n, P = who == null ? null : W(who, pic) };
        f.Marks.AddRange(new[] {
            K("game-concepts-trophy_large", "Highest finish", "1st", "Eredivisie, 2032/33"), K("game-concepts-goal_large", "Biggest win", "12-2", "v LONGA '30, Tweede Divisie, 18th May 1958"), K("game-concepts-stadium_large", "Highest attendance", "29,968", "v Barcelona (H), UEFA Champions League, 11th September 2033"), K("game-concepts-momentum_large", "Most wins in a row", "12", "13th March 2033 to 11th May 2033"),
            K("game-concepts-target_large", "Most league goals", "61", "61 goals, 2028 to now", "Renzo", "f_renzo"), K("game-concepts-player_large", "Most league games", "407", "407 games, 1989 to 2007", "Ger Senden", "x"), K("game-concepts-transfer-in_large", "Highest fee paid", "\u00a3135,000,000", "Jos\u00e9 Amorim from Porto, 1st July 2033"), K("game-concepts-transfer-out_large", "Highest fee received", "\u00a388,188,000", "Tatsuya Kimura to Liverpool, 1st July 2032") });
        f.Bosses.Add(new Boss { P = W("Nate Hazell", "f_hazell"), From = "6/7/2026", W = 285, D = 38, L = 29, Won = 8 });
        f.Bosses.Add(new Boss { P = W("Rob Penders"), From = "1/7/2026", To = "6/7/2026", W = 0, D = 0, L = 0, Won = 0 });
        Man B(string n, string sh, string pic, int pos, double r, int g, int s) => new() { P = W(n, pic), Shirt = sh, In = pos, Rating = r, Games = g, Scored = s };
        f.Best = new Eleven { Known = true };
        f.Best.Men.AddRange(new[] { B("Thabiso Bartlett", "Bartlett", "f_bartlett", GK, 7.12, 96, 0), B("Ivandro Fl\u00f4r", "Fl\u00f4r", "f_flor", DC | L, 7.18, 84, 6), B("Danilo Cavalcante", "Cavalcante", "f_cav", DC, 7.05, 92, 4), B("Gilberto", "Gilberto", "f_gilberto", DC | R, 7.21, 71, 7), B("Christopher Bonsu Baah", "Bonsu Baah", "f_reyna", WBL, 7.46, 88, 12),
            B("Damian Borowicz", "Borowicz", "f_borowicz", DM | L, 7.09, 43, 5), B("Louis Breant", "Breant", "f_breant", DM | R, 7.02, 38, 2), B("Yahzion Winklaar", "Winklaar", "f_winklaar", WBR, 7.14, 79, 6), B("Moise Vlad Paul", "Vlad Paul", "f_paul", AMC | L, 7.51, 87, 31), B("Renzo", "Renzo", "f_renzo", AMC | R, 7.64, 112, 69), B("Th\u00e9o Lebarbier", "Lebarbier", "f_leb", ST, 7.58, 98, 64) });
        return f;
    }

    internal static HistoryFacts SmallHistory()
    {
        var f = new HistoryFacts { HonoursIn = true, Club = W("Marske"), Founded = 1956, Now = 2027, CanCompare = true, Since = "24/6/2026" };
        f.Honours.Add(T("North Riding Senior Cup", "", "", "2019"));
        f.Seasons.Add(new LeagueYear { Level = 7, Place = 3, Teams = 20, Year = "2024/25", Comp = "Northern Premier League Division One East", CompShort = "NPL East" }); f.Seasons.Add(new LeagueYear { Level = 7, Place = 14, Teams = 20, Year = "2025/26", Comp = "Northern Premier League Division One East", CompShort = "NPL East" });
        f.Marks.Add(new Mark { Icon = "game-concepts-trophy_large", What = "Highest finish" }); f.Bosses.Add(new Boss { P = W("Carl Jarrett"), From = "24/6/2026" });
        return f;
    }

    internal static HistoryFacts LongHistory()
    {
        var f = BigHistory();
        f.Colour = 0x0A1A4A; f.Founded = 1878; f.Honours.Clear();
        string all = string.Join(", ", Enumerable.Range(0, 28).Select(i => 1890 + i * 5));
        for (int i = 0; i < 15; i++) f.Honours.Add(T("Scottish Professional Football League Trophy", "", i % 3 == 0 ? all : "1968, 2008", "1994, 2003, 2011, 2028"));
        foreach (var s in f.Seasons) s.CompShort = s.Level == 1 ? "Championship" : "League One";
        for (int i = 0; i < 6; i++) f.Bosses.Add(new Boss { P = W("Maximiliano Schwarzenbacher"), From = "10/11/2026", To = "24/12/2028", W = 1012, D = 318, L = 229, Won = 28 });
        foreach (var m in f.Best.Men) { m.P = W("Maximiliano Schwarzenbacher", (string)m.P.Ref); m.Shirt = "Schwarzenbacher"; m.Games = 1112; }
        foreach (var m in f.Marks) { m.Note = "v Borussia M\u00f6nchengladbach, 24/12/2028"; if (m.P != null) m.P = W("Maximiliano Schwarzenbacher"); }
        f.OtherName = "Borussia M\u00f6nchengladbach"; f.Other.AddRange(Finish("Championship", "Championship", 2, 4, 3, 5, 3));
        return f;
    }
}
