using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// Tactics in a match to try the page with (also in Outlier.Tests): the drawing's own, Bournemouth against Burnley in the 63rd minute with a change
// waiting; the same with a substitute pressed; a friendly's bench with long names; nothing known yet. The figures are made up.
internal static class MatchShapes
{
    internal static IEnumerable<(string, ShapeFacts)> All()
    {
        var picked = Full(); picked.Waits = false; picked.Of(10).Slot = 7; picked.Of(5).Slot = 13; picked.Picked = 16;
        return new[] { ("full", Full()), ("picked", picked), ("long", Long()), ("calm", Calm()), ("new", new ShapeFacts()) };
    }
    internal static IEnumerable<(string, Bx)> Pages(float w = 1697, float h = 668)
    {
        foreach (var (n, f) in All()) yield return ("shape-" + n, On(MatchShapePlan.Build(f, w, h)));
        yield return ("shape-both", On(MatchShapePlan.Build(Full(), 1209, h)));
        static Bx On(Bx page) { page.Kids.Insert(0, new Bx { W = page.W, H = page.H, Fill = MatchNowPlan.Ground }); return page; }
    }

    // number: slot, roles, fitness, mood | number, name, slot, fitness, season, playing time, places
    private static readonly string[] Ours = { "1 0 BGK GK 91 Normal 12", "12 1 BCB CB 81 Motivated 16", "4 2 BCB CB 83 Normal 12", "13 3 BCB CB 80 Motivated 16", "2 4 WB FB 74 Normal 12", "18 5 BBM DM 72 Nervous 9", "8 6 DLP DM 76 Normal 12",
        "6 7 WB FB 73 Motivated 16", "7 8 FR TAM 78 Motivated 16", "10 14 CHM TAM 61 Normal 12", "9 10 CHF TCF 70 Motivated 16" };
    private static readonly string[] Bench = { "20|Araki|11|97|6.70|Content|4|GK", "44|Vušković|12|96|7.34|Delighted|7|D (C)", "5|Scott|9|95|6.72|Happy|5|DM, M/AM (C)", "14|Konaté|13|94|6.58|Very Happy|6|AM (C), ST (C)", "15|Bartesaghi|15|93|7.16|Delighted|7|D (LC), WB (L)",
        "16|Weinhandl|16|96|6.86|Delighted|7|DM, M (RLC), AM (C)", "19|Lankshear|17|95|6.78|Very Happy|6|ST (C)", "3|Mawissa|18|71|7.08|Very Happy|6|D (LC)", "59|Pašalić|19|94|6.65|Content|4|DM, M/AM (C)" };

    internal static ShapeFacts Full()
    {
        var n = MatchNows.Full(); var f = new ShapeFacts { Match = n, Known = true, Waits = true, Subs = 5, SubsOf = 5, Stops = 3, StopsOf = 3, Mentality = "Balanced", Compared = true, Shout = "Encourage" }; f.Tweaks.Add("Exploit the Width"); f.TweakN = 1;
        foreach (var s in Ours)
        {
            var p = s.Split(' '); int no = int.Parse(p[0]); var m = n.Home.Men.First(x => x.No == no); m.Fit = int.Parse(p[4]); m.Mood = p[5]; m.MoodLevel = int.Parse(p[6]); m.Doing = "Playing okay.";
            foreach (int k in new[] { NowRule.Air, NowRule.AirOf, NowRule.Foul, NowRule.Lost, NowRule.Shot, NowRule.OnGoal, NowRule.TackleOf, NowRule.Tackle, NowRule.Past, NowRule.Cut, NowRule.Saves }) m.V[k] = 0;
            f.Men.Add(new ShapeMan { M = m, Slot = int.Parse(p[1]), Held = no == 10 ? 9 : int.Parse(p[1]), With = p[2], Without = p[3] });
        }
        void V(int no, params (int K, double X)[] v) { foreach (var (k, x) in v) f.Of(no).M.V[k] = x; }
        V(1, (NowRule.Saves, 2)); V(12, (NowRule.Cut, 5)); V(13, (NowRule.AirOf, 7), (NowRule.Air, 2)); V(18, (NowRule.Foul, 2)); V(10, (NowRule.Shot, 2)); V(9, (NowRule.OnGoal, 3), (NowRule.Shot, 4));
        foreach (var s in Bench)
        {
            var p = s.Split('|'); f.Men.Add(new ShapeMan { Sub = true, Slot = int.Parse(p[2]), Held = p[1] == "Scott" ? 14 : int.Parse(p[2]), Season = double.Parse(p[4], Sheet.Inv), Happy = p[5], HappyLevel = int.Parse(p[6]), Plays = p[7],
                M = new NowMan { No = int.Parse(p[0]), Shirt = p[1], Home = true, P = new Named { Name = p[1], Raw = p[1], Ref = "s" + p[0] }, Fit = int.Parse(p[3]), Hurt = p[1] == "Mawissa" } });
        }
        return f;
    }

    private static ShapeFacts Calm()
    {
        var f = Full(); f.Match = MatchNows.Early(); f.Waits = false; f.Subs = 5; f.Tweaks.Clear(); f.TweakN = 0; f.Shout = ""; f.Compared = false; f.Of(10).Slot = 9; f.Of(5).Slot = 13;
        foreach (var m in f.Men) { m.M.Fit = 97; m.M.Yellow = false; m.M.Goals = m.M.Assists = 0; if (m.On) m.M.Rating = 6.7; for (int k = 0; k < NowRule.Count; k++) if (!double.IsNaN(m.M.V[k])) m.M.V[k] = 0; }
        return f;
    }

    internal static ShapeFacts Long()
    {
        var f = Full(); f.Match = MatchNows.Long(); f.Subs = 2; f.SubsOf = 12; string[] names = "Papastathopoulos,Alexander-Arnold,Oxlade-Chamberlain,van Nistelrooij,Schweinsteiger,Kvaratskhelia,Mkhitaryan,Azpilicueta,Papadopoulos,Aubameyang,Hudson-Odoi".Split(',');
        for (int i = 0; i < 12; i++) f.Men.Add(new ShapeMan { Sub = true, Slot = 20 + i, Held = 20 + i, Season = 7.01, Happy = "Slightly Happy", HappyLevel = 5, Plays = "D/WB/M (RL), AM (RLC), ST (C)", M = new NowMan { No = 60 + i, Shirt = "x", Home = true, P = new Named { Name = "x", Ref = "l" + i }, Fit = 100 } });
        int n = 0; foreach (var m in f.Men) { m.M.Shirt = names[n++ % names.Length]; if (m.On) { m.M.Goals = 2; m.M.Yellow = true; m.M.V[NowRule.Foul] = 3; } }
        f.Mentality = "Very Attacking"; f.Bolder = 1; f.Tweaks.AddRange(new[] { "Overload the Left Flank", "Hold a Higher Line", "Swap the Wide Men Over" }); f.TweakN = 4; f.Shout = "Demand More Creativity";
        f.Of(12).M.Mood = "Seemed calm coming onto the pitch"; f.Of(4).M.Mood = "Struggling to meet personal expectations"; return f;
    }
}
