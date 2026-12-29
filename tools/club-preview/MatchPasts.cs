using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// A match that is over, opened from Fixtures (MatchGrid.Past): Fulham against Crystal Palace as FM has it, and one FM keeps less of
internal static class MatchPasts
{
    internal const float W = 2112, H = 911;
    internal static IEnumerable<(string, Bx)> Pages() { yield return ("past-full", MatchGrid.Past(Facts(false), W, H)); yield return ("past-less", MatchGrid.Past(Facts(true), W, H)); foreach (var q in Slim()) yield return q; }
    // beside 16:9's side list: one drawing of each side at a time; and one of them opened large
    internal static IEnumerable<(string, Bx)> Slim() { yield return ("past-slim", MatchGrid.Past(Facts(false), 1690, H)); yield return ("past-slim-less", MatchGrid.Past(Facts(true), 1690, H)); var p = Facts(false); p.CanLoad = true; p.Report.Stage.Grid.Wide[0] = "net"; yield return ("past-wide", MatchGrid.Past(p, W, H)); var q = Facts(false); q.Graphs = true; q.Report.Settled = false; var n = q.Report.Now; n.Wait = "Loading"; n.Momentum.Clear(); q.Report.Chances.Clear(); foreach (var s in new[] { n.Home, n.Away }) { s.Net = null; s.Heat.Pic = s.Heat.Right = null; for (int i = 0; i < s.Shots.Length; i++) s.Shots[i] = (0, 0); } for (int i = 0; i < 3; i++) q.Zones[i] = double.NaN; yield return ("past-wait", MatchGrid.Past(q, W, H)); }

    // number|name|shirt|picture|place|role|mark|on|off|goals assists|passes tried key open xG km sprints
    private const string Fulham = "1|Bernd Leno|Leno|u_leno|GK|BGK|6.5|0|0|0 0|24 27 0 0 0 5.4 0;33|Antonee Robinson|Robinson|u_robinson|DL|WB|6.6|0|0|0 0|44 54 1 1 .01 10.9 14;3|Calvin Bassey|Bassey|u_bassey|DC|CB|6.8|0|0|0 0|58 62 0 0 0 9.3 6;5|Joachim Andersen|Andersen|u_andersen|DC|BCB|6.4|0|0|0 0|64 66 0 0 0 9.4 5;2|Kenny Tete|Tete||DR|FB|6.9|0|46|0 0|21 24 0 0 0 5.1 6;"
        + "19|Shea Charles|S. Charles|u_charles|DM|DLP|6.5|0|0|0 0|57 63 1 1 0 11.1 7;16|Sander Berge|Berge|u_berge|DM|DM|6.5|0|0|0 0|51 56 0 0 .03 10.8 8;17|Alex Iwobi|Iwobi|u_iwobi|AML|IF|6.9|0|0|1 0|43 49 3 3 .31 11.6 11;24|Josh King|King||AMC|CHM|6.3|0|46|0 0|14 18 0 0 .04 5.7 5;14|Oscar Bobb|Bobb|u_bobb|AMR|IW|6.5|0|0|0 0|45 54 2 2 .05 11.2 13;7|Gonzalo García|Gonzalo||ST|P|6.2|0|46|0 0|6 9 0 0 .07 4.9 6;"
        + "21|Timothy Castagne|Castagne|u_castagne|DR|FB|6.6|46|0|0 0|24 28 0 0 0 5.6 7;32|Emile Smith Rowe|Smith Rowe|u_rowe|AMC|CHM|6.8|46|0|0 1|19 23 2 2 .06 5.9 6;9|Rodrigo Muniz|Muniz|u_muniz|ST|P|6.5|46|0|0 0|7 11 0 0 .10 5.3 8";
    private const string Palace = "1|Dean Henderson|Henderson|y_henderson|GK|GK|6.7|0|0|0 0|27 29 0 0 0 5.0 0;3|Jaydee Canvot|Canvot|y_canvot|DC|BCB|7.5|0|0|0 1|45 49 1 1 0 10.1 14;32|Axel Disasi|Disasi|y_disasi|DC|CB|6.7|0|0|0 0|49 53 0 0 0 9.6 7;12|Takehiro Tomiyasu|Tomiyasu|y_tomiyasu|DC|BCB|7.0|0|0|0 0|52 56 0 0 0 10.2 9;5|Tyrick Mitchell|Mitchell|y_mitchell|WBL|AWB|6.3|0|0|0 0|13 24 0 0 .22 11.6 23;42|Han-Noah Massengo|Massengo|y_massengo|DM|DLP|6.7|0|0|0 0|34 38 2 2 0 11.2 10;"
        + "6|Quinten Timber|Q. Timber|y_timber|DM|DM|7.5|0|0|1 0|33 37 1 1 .09 11.8 12;27|Dario Osorio|Osorio|y_osorio|MR|W|7.0|0|78|0 1|25 35 3 2 .06 9.7 13;7|Yeremy Pino|Yeremy|y_yeremy|AMC|AP|7.5|0|70|1 0|22 28 2 2 .71 8.8 15;14|Eddie Nketiah|Nketiah|y_nketiah|AMC|AM|6.9|0|70|0 0|25 28 2 2 .11 8.4 10;17|Jørgen Strand Larsen|Strand Larsen|y_larsen|ST|CFD|8.9|0|0|2 0|22 29 4 4 .88 11.0 9;"
        + "20|Dwight McNeil|McNeil|y_mcneil|AMC|AP|6.8|70|0|0 1|8 10 1 1 .02 3.4 5;29|Abdoulaye Doucouré|Doucouré|y_doucoure|AMC|AM|6.6|70|0|0 0|7 8 0 0 .03 3.3 4;18|Anan Khalaili|Khalaili|y_khalaili|MR|W|6.6|78|0|0 0|4 6 0 0 0 2.2 5";
    private static NowMan Man(this NowSide s, int no) => s.Men.Concat(s.Rest).First(m => m.No == no);
    private static void Men(NowSide s, string all, bool home)
    {
        foreach (string line in all.Split(';'))
        {
            var p = line.Split('|'); var v = p[10].Split(' ').Select(x => double.Parse(x, Sheet.Inv)).ToArray(); var g = p[9].Split(' ').Select(int.Parse).ToArray(); int on = int.Parse(p[7]), off = int.Parse(p[8]);
            var m = new NowMan { No = int.Parse(p[0]), P = MatchStages.P(p[1], p[3] == "" ? null : p[3]), Shirt = p[2], Pos = Spots.Mask(p[4]), Role = p[5], Rating = double.Parse(p[6], Sheet.Inv), On = on > 0 ? on : -1, Off = off > 0 ? off : -1, Goals = g[0], Assists = g[1], Home = home };
            m.P.Ref ??= ""; foreach (var (at, i) in new[] { (NowRule.Pass, 0), (NowRule.PassOf, 1), (NowRule.Key, 2), (NowRule.OpenKey, 3), (NowRule.Xg, 4), (NowRule.Km, 5), (NowRule.Sprint, 6) }) m.V[at] = v[i]; (on > 0 ? s.Rest : s.Men).Add(m);
        }
    }

    internal static PastFacts Facts(bool less)
    {
        var p = new PastFacts { HomeBoss = "Álvaro Arbeloa", AwayBoss = Environment.GetEnvironmentVariable("OLR_BOSS") ?? "Your manager", Day = "Saturday 5 September 2026", Ground = "Craven Cottage", Weather = "Breezy", CanWatch = !less, CanStats = true }; var r = p.Report; var f = r.Stage; var n = f.Now; n.Known = true; n.OursHome = false; n.Minute = 90; f.League = MatchStages.P("Premier League", "b_pl", 2);
        n.Home.Team = MatchStages.P("Fulham", "b_ful"); n.Away.Team = MatchStages.P("Crystal Palace", "b_cry", 0, "Palace"); n.Home.One = 0xFFFFFF; n.Home.Two = 0x15181C; n.Away.One = 0x0B2FA8; n.Away.Two = 0xFFFFFF; f.Home.Team = n.Home.Team; f.Home.One = 0xFFFFFF; f.Home.Two = 0x15181C; f.Away.Team = n.Away.Team; f.Away.One = 0x0A2C8C; f.Away.Two = 0xC4122E; r.Score = "1 - 4";
        Men(n.Home, Fulham, true); Men(n.Away, Palace, false); n.Home.Man(3).Yellow = n.Home.Man(19).Yellow = true; var best = n.Away.Man(17); foreach (var (at, v) in new[] { (NowRule.Shot, 6.0), (NowRule.OnGoal, 4), (NowRule.Air, 7), (NowRule.AirOf, 11), (NowRule.Tackle, 1), (NowRule.TackleOf, 2), (NowRule.Past, 3), (NowRule.Forward, 3), (NowRule.Lost, 9), (NowRule.Cut, 1) }) best.V[at] = v;
        foreach (var m in n.Home.Men.Concat(n.Away.Men).Concat(n.Home.Rest).Concat(n.Away.Rest).Where(m => m != best)) foreach (var (at, v) in new[] { (NowRule.Shot, m.V[NowRule.Xg] > .3 ? 3.0 : m.V[NowRule.Xg] > 0 ? 1 : 0), (NowRule.OnGoal, m.V[NowRule.Xg] > .3 ? 2 : 0), (NowRule.Air, m.No % 4), (NowRule.AirOf, m.No % 4 + 1), (NowRule.Tackle, m.No % 3), (NowRule.TackleOf, m.No % 3 + 1), (NowRule.Past, m.No % 3), (NowRule.Forward, Math.Round(m.V[NowRule.Pass] / 9)), (NowRule.Lost, 6 + m.No % 5), (NowRule.Cut, m.No % 3) }) m.V[at] = v;
        n.Home.Man(1).V[NowRule.Saves] = 7; n.Away.Man(1).V[NowRule.Saves] = 3; r.Star = best; r.StarMark = 8.92;
        void E(int at, bool home, NowKind k, string who, string assist = "", string other = "") => n.Events.Add(new NowEvent { Minute = at, Home = home, Kind = k, Who = who, Assist = assist, Other = other });
        E(5, false, NowKind.Goal, "Yeremy", "Osorio"); E(9, false, NowKind.Goal, "Q. Timber", "Canvot"); E(35, true, NowKind.Yellow, "Bassey"); E(43, true, NowKind.Yellow, "S. Charles"); E(45, false, NowKind.Goal, "Strand Larsen"); E(46, true, NowKind.Sub, "Castagne", "", "Tete"); E(46, true, NowKind.Sub, "Smith Rowe", "", "King"); E(46, true, NowKind.Sub, "Muniz", "", "Gonzalo");
        E(70, false, NowKind.Sub, "McNeil", "", "Yeremy"); E(70, false, NowKind.Sub, "Doucouré", "", "Nketiah"); E(78, false, NowKind.Sub, "Khalaili", "", "Osorio"); E(80, true, NowKind.Goal, "Iwobi", "Smith Rowe"); E(88, false, NowKind.Goal, "Strand Larsen", "McNeil");
        void F(string name, double a, double b, char how = 'n') => p.Figures.Add((name, a, b, how));
        if (less) { F("Expected goals", .67, 2.12, 'g'); F("Shots", 8, 17); F("On target", 4, 11); F("Possession", 56, 44, 'p'); F("Corners", 5, 10); F("Fouls", 14, 8); F("Yellow cards", 2, 0); F("Average rating", 6.6, 7.2, '1'); return p; }
        F("Expected goals", .67, 2.12, 'g'); F("Shots", 8, 17); F("On target", 4, 11); F("Clear-cut chances", 0, 2); F("Corners", 5, 10); F("Possession", 56, 44, 'p'); F("Passes completed", 89, 85, 'p'); F("Progressive passes", 67, 32); F("Crosses completed", 6, 9, 'p'); F("OPPDA", 9.90, 19.17, 'g'); F("Fouls", 14, 8); F("Yellow cards", 2, 0); F("Red cards", 0, 0); F("Distance, km", 131, 128, 'k'); F("Average rating", 6.6, 7.2, '1');
        n.Momentum.AddRange(new[] { -.35f, -.55f, .25f, -.45f, .05f, .12f, .55f, -.3f, -.75f, .95f, .7f, .45f, .3f, .0f, .3f, .3f, -.85f, -.4f });
        foreach (string s in "4 0 .05|5 0 .31|9 0 .55|16 .01 .63|22 .02 .72|28 .06 .81|34 .1 .98|40 .14 1.1|45 .14 1.54|51 .22 1.54|58 .3 1.6|66 .36 1.66|73 .4 1.72|80 .62 1.72|84 .67 1.8|88 .67 2.12".Split('|')) { var q = s.Split(' ').Select(x => double.Parse(x, Sheet.Inv)).ToArray(); r.Chances.Add(((float)q[0], q[1], q[2])); }
        MatchStages.Shot(n.Home, (3, 1, .08), (4, 3, .46), (9, 2, .07), (10, 2, .06)); MatchStages.Shot(n.Away, (3, 8, .92), (4, 5, 1.04), (9, 2, .08), (10, 2, .08));
        n.Home.Net = MatchStages.Net(n.Home, "1 .06 .5|33 .52 .1|3 .3 .34|5 .31 .66|2 .44 .9|19 .5 .36|16 .47 .7|17 .68 .2|24 .6 .52|14 .66 .84|7 .74 .5", "3 5 4,5 2 3,3 33 3,3 19 3,33 17 3,2 14 3,16 14 2,19 17 2,5 16 2,1 3 2"); n.Away.Net = MatchStages.Net(n.Away, "1 .06 .5|3 .24 .22|32 .27 .5|12 .23 .76|5 .46 .1|42 .42 .3|6 .4 .6|27 .58 .88|7 .7 .26|14 .58 .6|17 .74 .5", "1 3 2,1 12 2,3 32 4,32 12 4,3 42 3,12 6 3,42 7 2,6 14 2,12 27 3,7 27 2,14 17 2,3 5 2"); MatchNows.Heat(n, true); MatchNows.Heat(n, false);
        foreach (bool home in new[] { true, false }) { var q = n.Of(home).Heat; var plan = new TeamHeatPlan(); foreach (var g in q.Grids.Values) plan.Add(g, 65, 100); q.Right = MatchNowPlan.Picture(plan.Lying(), 65, 100, MatchNowPlan.Mark(n, home), true, "right" + home); }
        (p.Zones[0], p.Zones[1], p.Zones[2]) = (31, 44, 25); return p;
    }
}
