using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// The breaks and the interview after the match, drawn with a match played on 0.21.1 (FC Groningen against Roda, 0 - 2): the score, the goals, the
// team's figures, everybody's marks, the table, the other scores and the question are FM's; a player's own figures and what is said at half-time are made up.
internal static class MatchReports
{
    private const float W = 2257;
    private static NowMan Man(this NowSide s, int no) => s.Men.First(m => m.No == no);
    internal static IEnumerable<(string, Bx)> Pages()
    {
        yield return ("break-full", Page(MatchStage.Report(Facts(true), W, MatchStage.ReportH))); yield return ("break-half", Page(MatchStage.Report(Facts(false), W, MatchStage.ReportH)));
        foreach (string v in new[] { "heat", "passes" }) { var f = Facts(true); f.View = v; yield return ("break-full-" + v, Page(MatchStage.Report(f, W, MatchStage.ReportH))); }
        // the room FM gives it on his screen, and at half-time a change that has been made
        { var f = Facts(false); f.Changes[1] = f.Changes[1] with { State = "Set" }; yield return ("break-half-860", Page(MatchStage.Report(f, W, 860))); }
        // nothing but what is sure: no chances minute by minute, nobody hurt, no next match, no other scores, no maps
        var g = Facts(true); g.Chances.Clear(); g.After.Clear(); g.Next = new(); g.Others.Clear(); g.Star = null; g.Now.Home.Net = null; g.Now.Home.Heat.Pic = null; yield return ("break-bare", Page(MatchStage.Report(g, W, MatchStage.ReportH)));
        // decided on penalties, and with an own goal
        { var f = Facts(true); f.Now.Minute = 120; f.Pens = (2, 4); f.Score = "1 \u2013 1"; f.Star = null; foreach (var e in f.Now.Events.Where(e => e.Kind == NowKind.Goal).Take(1)) { e.Kind = NowKind.Own; } yield return ("break-pens", Page(MatchStage.Report(f, W, MatchStage.ReportH))); }
        // as in the 0.22.0 match: goals four minutes apart, one of a man with two, long names, and one who went off in the 11th minute
        { var f = Facts(true); Close(f); yield return ("break-close", Page(MatchStage.Report(f, W, 860))); }
        yield return ("break-interview", Page(MatchDayPlan.Build(Interview(), MatchDayPlan.Interview, W, MatchStage.ReportH)));
        // the match was left to FM: only what they ask, and the score
        { var f = Interview(); f.Report = null; yield return ("break-interview-bare", Page(MatchDayPlan.Build(f, MatchDayPlan.Interview, W, MatchStage.ReportH))); }
        static Bx Page(Bx p) { p.Fill = 0x10171F; return p; }
    }

    // marks at half-time and at the end, in the order of MatchStages' elevens
    private static readonly string[] Theirs = { "1 6.8 7.2", "16 6.6 6.5", "15 6.5 6.5", "5 6.6 6.5", "17 6.5 6.4", "8 6.7 6.8", "7 6.6 6.6", "6 6.6 6.6", "32 6.4 6.1", "19 6.5 6.3", "18 6.3 6.3" },
        Ours = { "1 7.0 7.9", "4 6.5 6.7", "22 6.9 7.2", "5 6.8 7.4", "13 7.2 7.6", "25 6.8 7.0", "2 6.9 7.3", "14 6.5 7.1", "7 6.5 7.3", "10 6.7 6.7", "9 7.2 7.1" };

    private static BreakFacts Facts(bool over)
    {
        var f = MatchStages.Start(); var n = f.Now; var r = new BreakFacts { Stage = f, Over = over, Score = over ? "0 \u2013 2" : "0 \u2013 1", When = "Eredivisie at Euroborg, Sunday 9 October" }; n.Minute = over ? 90 : 45;
        double k = over ? 2.8 : 1.4; var inv = Sheet.Inv;
        foreach (var (s, marks) in new[] { (n.Home, Theirs), (n.Away, Ours) })
        {
            foreach (string q in marks) { var p = q.Split(' '); s.Man(int.Parse(p[0])).Rating = double.Parse(p[over ? 2 : 1], inv); }
            foreach (var m in s.Men) for (int i = 0; i < m.V.Length; i++) if (!double.IsNaN(m.V[i])) m.V[i] = i == NowRule.Xg ? Math.Round(m.V[i] * 0.3, 2) : i == NowRule.Km ? m.V[i] * k : Math.Round(m.V[i] * k);
        }
        n.Home.Man(1).V[NowRule.Saves] = over ? 15 : 7; n.Away.Man(1).V[NowRule.Saves] = over ? 9 : 5; n.Away.Man(9).V[NowRule.Xg] = over ? .41 : .32; n.Away.Man(7).V[NowRule.Xg] = over ? .33 : .1; var o = n.Away.Man(13); o.V[NowRule.Pass] = over ? 52 : 26; o.V[NowRule.PassOf] = over ? 58 : 29; o.V[NowRule.Key] = over ? 4 : 3; o.V[NowRule.Tackle] = over ? 6 : 4; o.V[NowRule.TackleOf] = over ? 7 : 5; o.V[NowRule.Lost] = over ? 5 : 3; o.V[NowRule.Past] = over ? 5 : 3; o.V[NowRule.Cut] = over ? 4 : 2;
        void Swap(NowSide s, int off, int on, string name, string shirt, string pic, int minute, double mark, double was) { int i = s.Men.FindIndex(m => m.No == off); var a = s.Men[i]; var b = new NowMan { No = on, P = MatchStages.P(name, pic), Shirt = shirt, Pos = a.Pos, Home = a.Home, Rating = mark, On = minute, Fit = 96 }; for (int j = 0; j < a.V.Length; j++) b.V[j] = Math.Round(a.V[j] / 3); a.Off = minute; if (was > 0) a.Rating = was; s.Men[i] = b; s.Rest.Add(a); }
        Swap(n.Away, 10, 27, "Sergio Misffut", "Misffut", "f_misffut", 35, 6.6, 6.7); Swap(n.Away, 27, 35, "Eduardo Perez", "Perez", "ro_16", 43, over ? 6.5 : 6.6, 6.6); var hurt = n.Away.Rest[^1]; hurt.Hurt = true;
        if (over) { Swap(n.Home, 7, 30, "Isiah Adelij", "Adelij", "gb_2", 60, 6.6, 6.6); Swap(n.Home, 16, 12, "Damyan Nikolov", "Nikolov", "gb_1", 72, 6.8, 6.5); Swap(n.Home, 17, 2, "Karim Nasreddine", "Nasreddine", "gb_3", 72, 6.6, 6.4); }
        void St(NowSide s, params double[] v) => v.CopyTo(s.S, 0);
        if (over) { St(n.Home, .73, 9, 38, 78, 9, 14, 21, 6, 123); St(n.Away, 1.07, 17, 62, 88, 19, 17, 26, 8, 129); } else { St(n.Home, .29, 5, 45, 81, 7, 8, 11, 2, 60); St(n.Away, .64, 8, 55, 88, 11, 9, 14, 1, 64); }
        n.Momentum.AddRange(new[] { .5f, .4f, .06f, -.35f, -.75f, -.8f, -.85f, -.85f, .85f }); if (over) n.Momentum.AddRange(new[] { -.35f, -.12f, -.7f, .2f, -.25f, -.5f, -.9f, -.85f, -.7f });
        n.Events.Add(MatchStages.E(8, false, NowKind.Goal, "Amorim")); n.Away.Man(9).Goals = 1; n.Away.Man(13).Assists = 1; if (over) { n.Events.Add(MatchStages.E(49, false, NowKind.Goal, "Renzo")); n.Away.Man(7).Goals = 1; n.Away.Man(2).Yellow = true; }
        foreach (string s in "5 .05 0|7 .05 .03|8 .05 .12|18 .05 .2|27 .05 .29|32 .05 .46|37 .05 .64|42 .19 .64|45 .29 .64|47 .42 .64|49 .42 .8|55 .42 .87|62 .73 .87|76 .73 .97|87 .73 1.07".Split('|')) { var p = s.Split(' ').Select(x => double.Parse(x, inv)).ToArray(); if (over || p[0] <= 45) r.Chances.Add(((float)p[0], p[1], p[2])); }
        if (over) { MatchStages.Shot(n.Home, (3, 3, .22), (4, 3, .31), (1, 1, .05), (9, 3, .09), (10, 2, .04), (12, 1, .02)); MatchStages.Shot(n.Away, (3, 5, .34), (4, 6, .43), (5, 2, .08), (9, 5, .13), (10, 3, .07), (12, 1, .02)); }
        else { MatchStages.Shot(n.Home, (3, 2, .12), (4, 2, .11), (9, 3, .04), (10, 2, .02)); MatchStages.Shot(n.Away, (3, 3, .24), (4, 3, .27), (9, 4, .09), (10, 2, .04)); }
        n.Home.Net = MatchStages.Net(n.Home, over ? "1 .05 .5|12 .3 .1|15 .2 .36|5 .2 .64|2 .32 .9|8 .36 .5|30 .46 .3|6 .44 .72|32 .55 .5|19 .66 .36|18 .68 .63" : "1 .05 .5|16 .3 .1|15 .2 .36|5 .2 .64|17 .32 .9|8 .36 .5|7 .46 .3|6 .44 .72|32 .55 .5|19 .66 .36|18 .68 .63", over ? "8 5 4,15 5 4,8 30 3,8 15 3,30 32 2,12 30 3,2 6 2,6 8 2,32 18 1,30 19 1,5 2 2,1 5 2" : "8 5 4,15 5 4,8 7 3,8 15 3,7 32 2,16 7 3,17 6 2,6 8 2,32 18 1,7 19 1,5 17 2,1 5 2");
        n.Away.Net = MatchStages.Net(n.Away, "1 .06 .5|5 .3 .7|22 .3 .32|14 .5 .1|13 .52 .9|2 .46 .6|25 .5 .38|35 .64 .6|7 .7 .2|4 .7 .8|9 .78 .5", "22 5 4,22 25 3,5 13 4,13 4 3,2 5 3,25 14 3,14 7 3,25 2 2,2 35 2,35 9 2,7 9 2,13 2 2,1 22 1"); MatchNows.Heat(n, true); MatchNows.Heat(n, false);
        f.Home.Place = "10th, 10 points"; f.Away.Place = over ? "2nd, 21 points" : "2nd, 18 points"; f.Away.Form = new() { 1, 1, 1, 1, 1 }; if (over) f.Home.Form = new() { -1, 1, 1, -1, -1 }; f.Table.Clear(); int at = 0;
        foreach (string s in ("Ajax 8 7 1 0 13 22 c_ajax 1|Roda_JC_Kerkrade 7 7 0 0 21 21 c_roda 1|AZ 8 5 2 1 13 17 c_az 1|FC_Twente 8 5 1 2 8 16 c_twente 2|Fortuna_Sittard 8 3 4 1 4 13 c_sittard 0|Feyenoord 7 3 4 0 3 13 c_feye 0|PSV_Eindhoven 8 4 1 3 2 13 c_psv 0|NAC 8 3 2 3 4 11 c_nac 0|ADO_Den_Haag 8 2 4 2 -1 10 c_ado 0|FC_Groningen 8 3 1 4 -4 10 c_gron 0|sc_Heerenveen 8 3 1 4 -12 10 c_heer 0|Cambuur 8 3 0 5 -7 9 c_cambuur 0|RKC_Waalwijk 8 2 1 5 -5 7 c_rkc 0|N.E.C. 8 1 3 4 -6 6 c_nec 0|Willem_II 8 2 0 6 -10 6 c_willem 0|FC_Utrecht 8 1 2 5 -7 5 c_utrecht 3|Go_Ahead_Eagles 8 1 2 5 -8 5 c_gae 4|FC_Volendam 8 1 1 6 -8 4 c_volendam 4").Split('|'))
        { var p = s.Split(' '); f.Table.Add(new CompRow { Pos = ++at, Team = MatchStages.P(p[0].Replace('_', ' '), p[7]), Played = p[1], Won = p[2], Drawn = p[3], Lost = p[4], Diff = at == 2 && !over ? "20" : p[5], Points = p[6], Ours = at == 2, Zone = p[8] switch { "1" => 1, "2" => 2, "3" => 8, "4" => 9, _ => 0 } }); }
        if (!over)
        {
            f.Advice = "Koster is finding room between our lines. Ask Borowicz to stay closer to them after the break."; f.Does = "Mark tightly"; n.TipCan = n.TipHas = r.CanSwap = true;
            NowMan On(int no, string name, string shirt, string pic) => new() { No = no, P = MatchStages.P(name, pic), Shirt = shirt };
            r.Changes.Add((n.Away.Man(7), On(28, "Andrey Pinaev", "Pinaev", "ro_13"), "No shot on target", "99%, AM (RL)", "")); r.Changes.Add((n.Away.Man(14), On(3, "Gilberto", "Gilberto", "f_gilberto"), "78%, rated 6.5", "99%, D (RC)", "")); return r;
        }
        r.Star = n.Away.Man(1); r.StarMark = 7.9; r.After.Add((hurt, "Hurt in the 43rd minute, twisted ankle", true)); r.After.Add((n.Away.Man(25), "Tired, 61% condition", false)); r.Next = MatchStages.P("Feyenoord", "c_feye"); r.NextWhen = "In 3 days"; r.NextWhere = "Eredivisie, at home";
        foreach (string s in "FC_Utrecht c_utrecht Cambuur c_cambuur 2-0|AZ c_az Go_Ahead_Eagles c_gae 2-2|FC_Twente c_twente sc_Heerenveen c_heer 4-0|FC_Volendam c_volendam Feyenoord c_feye 1-2|Fortuna_Sittard c_sittard N.E.C. c_nec 1-1|PSV_Eindhoven c_psv ADO_Den_Haag c_ado 1-0|RKC_Waalwijk c_rkc Ajax c_ajax 1-2".Split('|')) { var p = s.Split(' '); r.Others.Add((MatchStages.P(p[0].Replace('_', ' '), p[1]), MatchStages.P(p[2].Replace('_', ' '), p[3]), p[4].Replace("-", " \u2013 "))); }
        return r;
    }

    internal static void Close(BreakFacts r)
    {
        var n = r.Now; n.Events.Clear(); foreach (var (home, at, kind, who) in new[] { (false, 11, NowKind.Goal, "Amorim"), (false, 29, NowKind.Pen, "Capobianco"), (true, 57, NowKind.Goal, "Van der Laan"), (false, 61, NowKind.Goal, "Amorim"), (false, 63, NowKind.Goal, "Papastathopoulos"), (false, 90, NowKind.Goal, "Renzo") }) n.Events.Add(MatchStages.E(at, home, kind, who));
        foreach (var (i, name) in new[] { (2, "Van der Laan"), (5, "Echchgraoui"), (7, "Norchayev") }) n.Home.Men[i].Shirt = name; n.Home.Men[2].Goals = 1; n.Home.Men[5].On = 54; n.Home.Men[5].Assists = 1; n.Away.Man(9).Goals = 2; r.Score = "1 \u2013 5";
    }

    private static DayFacts Interview()
    {
        // FM's live table has no won, drawn and lost; its word for the place is that of before the match
        var f = MatchDays.Press(MatchDays.Roda()); var r = Facts(true); foreach (var q in r.Stage.Table) q.Won = q.Drawn = q.Lost = ""; r.Stage.Away.Place = "3rd"; MatchStage.Stood(r.Stage); f.Report = r; f.Over = true; f.Score = r.Score; f.Stage = "Full time"; f.Ground = "Euroborg"; f.Home.H = r.Stage.Home; f.Away.H = r.Stage.Away;
        f.Asker = MatchStages.P("Mike Molenaar", "molenaar"); f.Paper = "The Dutch Football Informer"; f.AskerSaid = "Pleased"; f.AskerLevel = 7; f.Asked = f.Of = 0;
        f.Question = "It would've been hard to ignore the trials and tribulations FC Groningen have experienced in recent games. Did that background give your side a psychological edge before kick-off?";
        f.Says.Clear(); f.Says.AddRange(MatchDays.Three(new[] { "The focus is always primarily on our own ability. Yes, we work on the opposition and try to exploit any struggles they're having, but the framing should be about how good we were, not about FC Groningen's woes", "It certainly helps our chances if they're struggling but we still have to do our part, and my players always believe in themselves" },
            new[] { "Ask me about that next time; I'm still processing the result!" }, new[] { "Form is temporary, class is permanent. We knew this would be a tough match and so it proved, but we deserved to win", "Expect to fail and you probably will. Fortunately, we don't adopt that mentality ahead of any game, but I am still chuffed we came through a tough test" }));
        f.Says[0].Text = "Agree"; f.Says[2].Text = "Disagree"; return f;
    }
}
