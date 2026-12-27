using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// Nathan's own match of 24 Dec 2026 (FC Groningen against Roda, 2 - 0 after 31 minutes, 1 - 0 after 12) to draw the match screens with. The players, the
// score and Roda's marks are from his pictures; every other figure is made up.
internal static class MatchStages
{
    internal const float W = 2257, H = 750;
    internal static IEnumerable<(string, Bx)> Pages()
    {
        yield return ("stage-late", Page(Late())); yield return ("stage-early", Page(Early()));
        foreach (string v in new[] { "heat", "passes" }) { var f = Late(); f.View = v; yield return ("stage-late-" + v, Page(f)); }
        foreach (var c in Cards()) yield return c;
        var t = Late(); yield return ("stage-tactics", Tool(MatchShapePlan.Build(Shape(t), 1697, 668))); t = Late(); var pens = Pens(t); pens.Stage = t; yield return ("stage-penalties", Tool(MatchPensPlan.Build(pens, W, 788)));
        t = Late(); var oppo = Oppo(t); oppo.Stage = t; yield return ("stage-opposition", Tool(MatchOppoPlan.Build(oppo, W, 788)));
        static Bx Tool(Bx p) { p.Fill = 0x10171F; return p; }
    }
    private static IEnumerable<(string, Bx)> Cards()
    {
        var f = Late(); yield return ("stage-card", With(f, f.Now.Away.Man(10), false)); yield return ("stage-card-keeper", With(f, f.Now.Home.Man(1), false)); f = Early(); yield return ("stage-card-early", With(f, f.Now.Away.Man(10), true));
        static Bx With(StageFacts f, NowMan m, bool season)
        {
            var heat = f.Now.Of(m.Home).Heat; var p = Page(f); if (heat.Grids.ContainsKey(m.No)) heat.Pics[m.No] = MatchNowPlan.Picture(MatchNowPlan.Lying(heat, m), heat.Across, heat.Along, MatchNowPlan.Mark(f.Now, m.Home), m.Home, "man" + m.No);
            p.Add(MatchStage.Card(f, m, m.No == 10 ? Paul() : new StageMan { Settled = true }, season, W, H)); return p;
        }
    }
    // as his pop-up has him in Nathan's picture
    internal static StageMan Paul()
    {
        var k = new StageMan { Settled = true, Roles = "Advanced Playmaker, Attacking Midfielder", Against = "Against 50 attacking midfielders in your league, Eredivisie (300+ min), data score 85", Score = 85 };
        foreach (var s in "xG / 90|0.18|36;Shots / 90|2.4|45;xA / 90|0.60|100;Key passes / 90|4.1|95;Crosses / 90|0.87|95;Prog. passes / 90|2.7|36;Dribbles / 90|1.6|68;Passes / 90|34.3|18;Pass %|87|91;Poss. won / 90|3.8|27".Split(';')) { var p = s.Split('|'); k.Season.Add((p[0], p[1], int.Parse(p[2]))); }
        foreach (var s in "xG / 90|0.24|.33|.44|33;Shots / 90|2.5|.53|.55|28;xA / 90|0.21|1|.35|1;Key passes / 90|2.0|.93|.45|3;Crosses / 90|0.41|.62|.29|3;Prog. passes / 90|3.4|.36|.45|33;Dribbles / 90|1.2|.42|.31|17;Passes / 90|42.8|.49|.61|42;Pass %|81|.95|.88|5;Poss. won / 90|4.6|.45|.55|37".Split(';')) { var p = s.Split('|'); k.Among[p[0]] = (p[1], p[1], float.Parse(p[2], Sheet.Inv), float.Parse(p[3], Sheet.Inv), int.Parse(p[4]), 50); }
        foreach (var s in "Matches|8 (1);Goals|1;Assists|3;Player of the match|2;Average rating|7.49".Split(';')) { var p = s.Split('|'); k.Facts.Add((p[0], p[1])); }
        k.Last.Add(("FC Utrecht", "2 - 0", 6.80)); k.Last.Add(("Napoli", "2 - 0", 8.80)); k.Last.Add(("FC Barcelona", "2 - 0", 6.70)); k.Last.Add(("Cambuur", "3 - 1", 7.80)); k.Last.Add(("RKC", "2 - 0", 6.60)); Offers(k); return k;
    }
    // what FM's menu of a player offers
    private static void Offers(StageMan k)
    {
        k.Listed = true; List<(string, string)> L(string key, string all) => all.Split('|').Select((x, i) => (x, $"say:{key}:10:{i}")).ToList();
        k.Lists["role"] = L("role", "Advanced Playmaker|Attacking Midfielder|Channel Midfielder|Free Role|Second Striker"); k.Lists["oop"] = L("oop", "Attacking Midfielder|Central Outlet Attacking Midfielder|Splitting Outlet Attacking Midfielder|Tracking Attacking Midfielder");
        k.Lists["shout"] = L("shout", "Encourage|Demand More|Focus|Praise|Fire Up|Berate"); k.Lists["tweak"] = L("tweak", "Get Further Forward|Hold Position|Take More Risks|Take Fewer Risks|Shoot More Often|Shoot Less Often|Mark Tighter");
    }
    private static Bx Page(StageFacts f) { var p = MatchStage.Build(f, W, H); p.Fill = 0x10171F; return p; }

    internal static Named P(string name, string pic, byte kind = 0, string brief = "") => new() { Name = name, Raw = name, Ref = pic, Kind = kind, Brief = brief };

    // number, name, picture, place, mark, fitness | passes, tried, key, xG, km, tackles, tried, cut out, headers, tried, pressures, lost, shots, on target, dribbles, saves
    internal static readonly string[] Them = {
        "1|Cristian Santander|g_santander|GK|7.0 98|9 12 0 0 1.1 0 0 0 0 0 0 1 0 0 0 2", "16|Matej Strika|g_strika|DL|6.8 91|14 17 0 0 3.6 1 2 2 0 1 3 3 0 0 1 0", "15|Sem van der Laan|g_vanderlaan|DC|6.9 95|22 24 0 0 3.1 2 2 1 3 4 1 1 0 0 0 0", "5|Joris Blokzijl|g_blokzijl|DC|7.0 95|25 27 0 0.02 3.0 1 1 3 2 3 2 1 0 0 0 0",
        "17|Kevin Castillo|g_castillo|DR|6.7 90|13 18 1 0 3.7 1 3 1 1 2 4 4 0 0 1 0", "8|Sami Aankour|g_aankour|DM|7.1 92|27 30 0 0.01 3.8 3 4 2 1 1 5 2 0 0 0 0", "7|Thiago Helguera|g_thiago|MCL|7.3 91|21 25 2 0.06 3.9 1 2 1 0 1 4 3 1 0 2 0", "6|Eze Onuoha|g_onuoha|MCR|6.8 90|18 22 0 0.04 3.9 2 3 0 1 2 6 4 1 0 1 0",
        "32|Daan Koster|g_koster|AMC|7.4 92|15 19 3 0.11 3.7 0 1 0 0 0 3 4 1 1 2 0", "19|Husain Norchayev|g_norchayev|STL|7.6 93|7 10 1 0.48 3.3 0 0 0 2 4 5 4 2 2 1 0", "18|Adrian Svanbäck|g_svanback|STR|8.1 92|8 11 1 0.71 3.4 0 1 0 1 3 4 3 3 2 1 0" };
    internal static readonly string[] Us = {
        "1|Thabiso Bartlett|f_bartlett|GK|6.9 98|11 15 0 0 1.2 0 0 0 1 1 0 2 0 0 0 3", "4|Ivandro Flôr|f_flor|DCL|6.6 90|20 23 0 0.03 3.1 1 1 2 2 3 1 1 1 0 0 0", "22|Aleksandar Spasojević|f_spasojevic|DC|6.4 91|24 27 0 0 3.0 0 1 1 2 5 1 2 0 0 0 0", "5|Linson Martelo|f_martelo|DCR|6.5 90|21 25 0 0 3.2 1 3 1 1 4 2 2 0 0 0 0",
        "13|Víctor Manuel Ortíz|f_ortiz|WBR|6.4 79|10 16 0 0 3.8 1 4 0 0 1 4 6 0 0 1 0", "25|Damian Borowicz|f_borowicz|DML|6.7 88|29 33 1 0 3.8 1 2 2 0 0 3 2 0 0 0 0", "2|Nicolò Capobianco|f_capobianco|DMR|6.6 86|23 28 0 0.01 3.9 2 3 1 1 2 5 3 0 0 0 0", "14|Yuri Willems|f_willems|WBL|6.7 84|12 17 1 0.02 3.9 1 2 1 0 1 5 3 0 0 2 0",
        "7|Renzo|f_renzo|AMCR|6.5 83|13 18 0 0.05 3.8 0 1 0 0 1 6 5 2 0 1 0", "10|Moise Vlad Paul|f_paul|AMCL|6.6 85|14 19 1 0.14 3.7 0 0 0 0 0 4 4 1 1 2 0", "9|José Amorim|f_amorim|ST|6.4 88|5 11 0 0.19 3.3 0 0 0 1 5 5 5 2 1 0 0" };
    private static readonly int[] At = { NowRule.Pass, NowRule.PassOf, NowRule.Key, NowRule.Xg, NowRule.Km, NowRule.Tackle, NowRule.TackleOf, NowRule.Cut, NowRule.Air, NowRule.AirOf, NowRule.Press, NowRule.Lost, NowRule.Shot, NowRule.OnGoal, NowRule.Past, NowRule.Saves };

    internal static int Pos(string s) => s switch { "MCL" or "MCR" => Spots.Mask("MC"), "STL" or "STR" => Spots.Mask("ST"), "DCL" or "DCR" => Spots.Mask("DC"), "DML" or "DMR" => Spots.Mask("DM"), "AMCL" or "AMCR" => Spots.Mask("AMC"), _ => Spots.Mask(s) };
    internal static NowMan M(string s, bool home)
    {
        var p = s.Split('|'); var a = p[4].Split(' ').Select(x => double.Parse(x, Sheet.Inv)).ToArray(); var v = p[5].Split(' ').Select(x => double.Parse(x, Sheet.Inv)).ToArray(); string full = p[1];
        var m = new NowMan { No = int.Parse(p[0]), P = P(full, p[2]), Shirt = full switch { "Víctor Manuel Ortíz" => "Ortíz", "Moise Vlad Paul" => "Paul", "Renzo" => "Renzo", "Sem van der Laan" => "Van der Laan", _ => full[(full.IndexOf(' ') + 1)..] }, Pos = Pos(p[3]), Home = home, Rating = a[0], Fit = a[1], Mood = "Normal", MoodLevel = 12 };
        for (int i = 0; i < v.Length; i++) m.V[At[i]] = v[i]; m.V[NowRule.Foul] = 0; m.V[NowRule.Forward] = Math.Round(m.V[NowRule.Pass] / 5); m.V[NowRule.Clear] = m.V[NowRule.Cut]; return m;
    }

    // up the pitch, across it from their left
    internal const string N1 = "1 .06 .5|16 .33 .1|15 .24 .36|5 .24 .64|17 .35 .9|8 .4 .5|7 .53 .3|6 .5 .72|32 .62 .5|19 .74 .36|18 .77 .63", L1 = "8 5 4,8 7 4,5 15 3,8 15 3,7 32 3,16 7 2,17 6 3,6 8 2,32 18 3,32 19 2,7 19 2,6 18 1,5 17 2,15 16 2,1 5 1,1 15 1",
        N2 = "1 .05 .5|5 .22 .74|22 .19 .5|4 .22 .26|13 .43 .9|2 .36 .62|25 .37 .38|14 .45 .1|7 .56 .34|10 .57 .66|9 .7 .5", L2 = "25 4 4,25 2 3,2 5 3,22 4 3,22 5 2,25 14 3,2 13 2,25 10 2,14 10 2,7 2 2,7 9 1,10 9 1,1 22 2,5 13 1,22 25 2";
    internal static NowNet Net(NowSide s, string men, string links)
    {
        var n = new NowNet(); foreach (var x in men.Split('|')) { var v = x.Split(' ').Select(q => float.Parse(q, Sheet.Inv)).ToArray(); var m = s.Men.First(q => q.No == (int)v[0]); n.Men.Add(new NowNode { No = m.No, P = m.P, Name = m.Says, X = v[1], Y = v[2], Big = 1 }); }
        foreach (var x in links.Split(',')) { var v = x.Split(' ').Select(int.Parse).ToArray(); n.Links.Add(new LastMatchPlan.Link(n.Men.FindIndex(q => q.No == v[0]), n.Men.FindIndex(q => q.No == v[1]), v[2])); }
        n.Most = (n.Links[0].A, n.Links[0].B); n.Links = n.Links.OrderBy(l => l.Level).ToList();
        n.From = Enumerable.Range(0, n.Men.Count).Select(i => (IReadOnlyList<(int To, float Scale)>)n.Links.Where(l => l.A == i || l.B == i).Select(l => (l.A == i ? l.B : l.A, l.Level * 0.24f)).ToList()).ToList(); return n;
    }

    internal const string League = "Ajax 8 13 22 1|AZ 8 16 19 1|FC_Twente 8 12 18 1|Roda_JC_Kerkrade 8 9 18 1|Feyenoord 8 10 16 2|PSV_Eindhoven 8 11 15 2|FC_Groningen 8 0 13 2|ADO_Den_Haag 8 2 12 2|Cambuur 8 -1 11 0|sc_Heerenveen 8 -2 10 0|NAC 8 2 9 0|N.E.C. 8 -3 9 0|FC_Utrecht 8 -4 8 0|Willem_II 8 -5 7 0|FC_Volendam 8 -8 7 3|Go_Ahead_Eagles 8 -7 5 4";
    private static readonly Dictionary<string, string> Badge = new() { ["Ajax"] = "c_ajax", ["AZ"] = "c_az", ["FC Twente"] = "c_twente", ["Roda JC Kerkrade"] = "c_roda", ["Feyenoord"] = "c_feye", ["PSV Eindhoven"] = "c_psv", ["FC Groningen"] = "c_gron", ["ADO Den Haag"] = "c_ado", ["Cambuur"] = "c_cambuur", ["sc Heerenveen"] = "c_heer", ["NAC"] = "c_nac", ["N.E.C."] = "c_nec", ["FC Utrecht"] = "c_utrecht", ["Willem II"] = "c_willem", ["FC Volendam"] = "c_volendam", ["Go Ahead Eagles"] = "c_gae" };
    internal static NowEvent E(int m, bool h, NowKind k, string who, string other = "") => new() { Minute = m, Home = h, Kind = k, Who = who, Other = other };

    internal static StageFacts Start()
    {
        var f = new StageFacts(); var n = f.Now; n.Known = true; n.OursHome = false; f.League = P("Eredivisie", "i_ed", 2);
        n.Home.Team = P("FC Groningen", "gron", 0, "Groningen"); n.Away.Team = P("Roda JC Kerkrade", "roda", 0, "Roda JC"); n.Home.One = 0xFFFFFF; n.Home.Two = 0x0A8A4E; n.Away.One = 0xF7D90A; n.Away.Two = 0x15181C;
        f.Home.Team = n.Home.Team; f.Home.One = 0x0E8A4F; f.Home.Two = 0xC9CDD2; f.Home.Form = new() { 1, -1, 1, 1, -1 }; f.Home.Place = "10th, 10 points";
        f.Away.Team = n.Away.Team; f.Away.One = 0xF7D90A; f.Away.Two = 0x15181C; f.Away.Form = new() { 1, 1, 1, 0, 1 }; f.Away.Place = "3rd, 18 points";
        foreach (var s in Them) n.Home.Men.Add(M(s, true)); foreach (var s in Us) n.Away.Men.Add(M(s, false));
        int i = 0; foreach (var x in League.Split('|')) { var p = x.Split(' '); string name = p[0].Replace('_', ' '); f.Table.Add(new CompRow { Pos = ++i, Team = P(name, Badge[name]), Played = p[1], Diff = p[2], Points = p[3], Zone = int.Parse(p[4]) switch { 1 => 1, 2 => 2, 3 => 5, 4 => 6, _ => 0 }, Ours = name.StartsWith("Roda") }); }
        f.Adviser = P("Rodrigo Méndez", "mendez");
        void S(int no, string said, double r) => f.Season["0:" + no] = (said, r); S(18, "5 goals", 7.18); S(6, "2 goals", 7.23); S(32, "3 assists", 7.06); S(19, "1 goal", 6.94);
        foreach (var (d, s, r, h) in new[] { ("1 May 33", "2 - 1", 1, true), ("4 Feb 32", "3 - 0", 1, true), ("23 Nov 31", "0 - 3", 1, false), ("22 May 31", "2 - 0", 1, true), ("23 Mar 31", "2 - 1", -1, false) }) f.Meetings.Add(new Game { Day = d, Score = s, Result = r, Home = h, Over = true });
        return f;
    }
    internal static void Shot(NowSide s, params (int At, int N, double Xg)[] z) { foreach (var (at, k, x) in z) s.Shots[at] = (k, x); }

    // 30:58
    internal static StageFacts Late()
    {
        var f = Start(); var n = f.Now; n.Minute = 31; n.Momentum.AddRange(new[] { -.35f, .6f, .3f, -.55f, .45f, .95f, .4f });
        n.Events.AddRange(new[] { E(9, true, NowKind.Goal, "Svanbäck"), E(17, false, NowKind.Yellow, "Capobianco"), E(26, true, NowKind.Goal, "Norchayev") });
        n.Home.Man(18).Goals = 1; n.Home.Man(19).Goals = 1; n.Home.Man(32).Assists = 1; n.Home.Man(18).Assists = 1; n.Away.Man(2).Yellow = true; n.Away.Man(2).V[NowRule.Foul] = 2;
        n.Home.S[0] = 1.43; n.Away.S[0] = .44; void St(NowSide s, params double[] v) => v.CopyTo(s.S, 0); St(n.Home, 1.43, 5, 48, 86, 3, 12, 11, 2, 36.5); St(n.Away, .44, 2, 52, 81, 1, 7, 8, 5, 36.7);
        Shot(n.Home, (3, 2, .82), (4, 2, .43), (1, 1, .07), (9, 2, .08), (10, 1, .03)); Shot(n.Away, (4, 1, .19), (5, 2, .16), (9, 2, .07), (12, 1, .02));
        n.Home.Net = Net(n.Home, N1, L1); n.Away.Net = Net(n.Away, N2, L2); MatchNows.Heat(n, true); MatchNows.Heat(n, false);
        // as it stands: Groningen three points up
        f.Advice = "We've been wasteful with our shot selection so far. I suggest we tell the team to be more patient in the final third."; f.Does = "Play with more patience"; f.AdviceOf = 2; f.AdviceAt = 2; n.TipCan = n.TipHas = n.TipBack = true;
        return f;
    }

    // 12:27
    internal static StageFacts Early()
    {
        var f = Start(); var n = f.Now; n.Minute = 12; n.Momentum.AddRange(new[] { -.35f, .6f, .3f }); n.Events.Add(E(9, true, NowKind.Goal, "Svanbäck"));
        foreach (var m in n.Home.Men.Concat(n.Away.Men))
        {
            for (int k = 0; k < NowRule.Count; k++) m.V[k] = k == NowRule.Xg ? 0 : k == NowRule.Km ? Math.Round(m.V[k] * 0.38, 1) : Math.Floor(m.V[k] * 0.36); m.Fit = 98; m.Rating = Math.Round(6.7 + (m.Rating - 6.7) * 0.25, 1);
        }
        n.Home.Man(18).Goals = 1; n.Home.Man(18).Rating = 7.4; n.Home.Man(18).V[NowRule.Xg] = .38; n.Home.Man(32).Assists = 1; n.Home.Man(32).Rating = 7.1; n.Home.Man(32).V[NowRule.Key] = 1; n.Home.Man(7).V[NowRule.Key] = 0; n.Away.Man(9).V[NowRule.Xg] = 0;
        void St(NowSide s, params double[] v) => v.CopyTo(s.S, 0); St(n.Home, .38, 1, 46, 84, 1, 3, 2, 0, 13.4); St(n.Away, 0, 0, 54, 82, 0, 2, 3, 1, 13.6); Shot(n.Home, (4, 1, .38));
        f.Advice = "Koster is finding room between our lines. Ask Borowicz to stay closer to them."; f.Does = "Mark tightly"; n.TipCan = n.TipHas = true;
        return f;
    }

    // number, name, picture, fitness, mood, its number, season, places, and from the spot: taking, composure
    internal static readonly string[] Bench = { "30|J. Trujillo|11|98|Fired up|18|6.68|GK|3 11", "3|Gilberto|12|99|Fired up|18|7.16|D (RC), M (C)|9 13", "28|Andrey Pinaev|13|99|Nervous|9|6.92|M (L), AM (RL)|12 11", "18|Cristián Cáceres|14|98|Motivated|16|6.64|ST (C)|14 13", "17|Y. Winklaar|15|99|Nervous|9|6.74|D/WB (R)|8 10", "35|Eduardo Perez|16|98|Motivated|16|6.64|AM (RC)|13 12",
        "8|Stefan Rodić|17|84|Normal|12|7.10|DM, M (C)|15 16", "45|José Conesa|18|97|Anxious|9|7.60|D (RC)|7 14", "55|R. Matsunagane|19|99|Normal|12|6.68|DM, M (RLC)|11 13", "40|Kadú|20|99|Normal|12|6.60|GK|2 10", "6|Maël Breant|21|98|Motivated|16|6.92|DM|8 14", "27|Sergio Misffut|22|99|Anxious|9|7.14|M/AM (C)|13 14" };
    // slot, with the ball, without it, mood, its number, from the spot
    private static readonly string[] Role = { "1 0 NGK GK Motivated 16 4 12", "5 1 OCB WCB Normal 12 7 13", "22 2 BCB CB Motivated 16 6 14", "4 3 NCB CCB Motivated 16 8 15", "13 4 AWB PWB Normal 12 9 12", "2 5 DM SDM Normal 12 10 13", "25 6 DLP DM Fired_up 18 12 14", "14 7 WB PWB Normal 12 10 11", "10 8 AP AM Agitated 9 15 16", "7 9 CHM SAM Motivated 16 13 15", "9 10 DLF TCF Normal 12 16 14" };

    private static ShapeFacts Shape(StageFacts t)
    {
        var f = new ShapeFacts { Match = t.Now, Home = false, Known = true, Waits = true, Subs = 5, SubsOf = 5, Stops = 3, StopsOf = 3, Mentality = "Positive", Compared = true, Shout = "Demand more" }; f.Tweaks.Add("Play with more patience"); f.TweakN = 1;
        foreach (var s in Role) { var p = s.Split(' '); var m = t.Now.Away.Man(int.Parse(p[0])); m.Mood = p[4].Replace('_', ' '); m.MoodLevel = int.Parse(p[5]); int slot = int.Parse(p[1]); f.Men.Add(new ShapeMan { M = m, Slot = m.No == 9 ? 14 : slot, Held = slot, With = p[2], Without = p[3] }); }
        foreach (var s in Bench)
        {
            var p = s.Split('|'); int i = int.Parse(p[2]); f.Men.Add(new ShapeMan { Sub = true, Slot = p[0] == "18" ? 10 : i, Held = i, Season = double.Parse(p[6], Sheet.Inv), Plays = p[7], Out = p[0] == "8",
                M = new NowMan { No = int.Parse(p[0]), P = P(p[1], "ro_" + i), Shirt = p[1][(p[1].IndexOf(' ') + 1)..], Fit = int.Parse(p[3]), Mood = p[4], MoodLevel = int.Parse(p[5]), Hurt = p[0] is "8" or "45" } });
        }
        return f;
    }

    private static PenFacts Pens(StageFacts t)
    {
        var s = Shape(t); var f = new PenFacts { Match = t.Now, Home = false, Known = true, Listed = true };
        foreach (var m in s.Men)
        {
            string at = m.Sub ? Bench.First(b => b.StartsWith(m.No + "|")).Split('|')[8] : string.Join(" ", Role.First(b => b.StartsWith(m.No + " ")).Split(' ').Skip(6)); var v = at.Split(' ').Select(double.Parse).ToArray();
            f.Men.Add(new PenMan { M = m.M, Slot = m.Held, On = m.On, At = new PenSkill { Taking = v[0], Calm = v[1], Taken = m.No == 9 ? 2 : m.No == 10 ? 1 : 0, Scored = m.No == 9 ? 2 : m.No == 10 ? 1 : 0 } });
        }
        foreach (int no in new[] { 9, 10, 7 }) { var m = f.Of(no); f.Takers.Add(new PenTaker { P = m.M.P, Shirt = m.M.Shirt, No = no, At = m.At }); }
        f.Rules[0] = f.Rules[1] = false; f.Rules[2] = true; PenRule.Match(f); return f;
    }

    private static readonly string[] Off = { "Paes", "Nikolov", "Adelij", "Nasreddine", "Wolf", "Zajko", "Martino", "Ho-A-Tham", "Echchgraoui", "Jacobs", "Ljubičić", "Taştan" };
    private static OppoFacts Oppo(StageFacts t)
    {
        var f = new OppoFacts { Match = t.Now, Home = true, Known = true, Listed = true, Told = true, Waits = true, Adviser = "Rodrigo Méndez" }; string[] words = { "Not set", "Never", "Always" };
        foreach (var q in t.Now.Home.Men) { q.Rec = 500 + q.No; f.Men.Add(new OppoMan { P = q.P, Shirt = q.Shirt, No = q.No, Rec = q.Rec, Pos = q.Pos }); }
        for (int i = 0; i < 12; i++) { var q = new NowMan { P = P(Off[i], "gb_" + i), Shirt = Off[i], No = 60 + i, Rec = 700 + i, Home = true }; t.Now.Home.Rest.Add(q); f.Men.Add(new OppoMan { P = q.P, Shirt = q.Shirt, No = q.No, Rec = q.Rec }); }
        foreach (var m in f.Men) for (int k = 0; k < 4; k++) m.Set[k] = 0;
        void Set(int no, int k, int v, string w) { var m = f.Men.First(q => q.No == no); m.Set[k] = v; f.Called[(k, v)] = w; }
        Set(18, 0, 2, "Always"); Set(18, 3, 1, "Left foot"); Set(32, 0, 2, "Always"); Set(32, 1, 2, "Always"); Set(8, 2, 3, "Harder"); Set(5, 1, 1, "Never"); Set(7, 1, 2, "Always");
        void Tip(int no, string said, bool did = false) { var m = f.Men.First(q => q.No == no); f.Tips.Add(new OppoTip { Said = said, Rec = m.Rec, P = m.P, Man = m, Did = did }); }
        Tip(18, "Tight marking on Adrian Svanbäck would limit the space he has.", true); Tip(32, "Triggering a press when the ball goes to Daan Koster would unsettle them.", true); Tip(6, "Tight marking on Eze Onuoha would limit the space he has."); Tip(19, "Triggering a press when the ball goes to Husain Norchayev would unsettle them."); Tip(17, "Showing Kevin Castillo onto his weaker side would limit the threat he poses considerably.");
        f.Best[0].AddRange(new[] { ("Svanbäck", "5"), ("Onuoha", "2"), ("Norchayev", "1") }); f.Best[1].AddRange(new[] { ("Koster", "3"), ("Castillo", "1"), ("Santander", "1") }); OppoRule.Match(f); return f;
    }
    private static NowMan Man(this NowSide s, int no) => s.Men.First(m => m.No == no);
}
