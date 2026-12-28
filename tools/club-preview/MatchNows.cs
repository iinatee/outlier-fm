using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// Matches to try the match page with (also in Outlier.Tests): the drawings' own, Bournemouth against Burnley in the 63rd minute and in the 16th
// (the owner's match on 0.19), one with everything longer and fuller than any likely, and one FM has said nothing about yet. The figures are made up.
internal static class MatchNows
{
    internal static IEnumerable<(string, NowFacts)> All() => new[] { ("full", Full()), ("early", Early()), ("long", Long()), ("new", new NowFacts()) };
    internal static IEnumerable<(string, StageFacts)> Stages()
    {
        foreach (var (n, f) in All())
        {
            yield return (n, Stage(f)); if (n is "early" or "new") continue;
            foreach (string v in new[] { "live", "passes", "heat" }) { var s = Stage(f); s.View = v; yield return ($"{n}-{v}", s); }
        }
        // as in the 0.21.7 match: two goals close to each other, twice, with a substitution between them
        var close = Full(); close.Minute = 67; close.Events.Clear();
        foreach (var (home, min, kind, who, off) in new[] { (true, 6, NowKind.Goal, "Hoekstra", ""), (false, 8, NowKind.Goal, "Borowicz", ""), (false, 11, NowKind.Sub, "Winklaar", "Ort\u00edz"), (false, 16, NowKind.Yellow, "Spasojevi\u0107", ""), (false, 37, NowKind.Sub, "Perez", "Paul"),
            (true, 56, NowKind.Yellow, "Van der Werff", ""), (true, 59, NowKind.Goal, "Van der Werff", ""), (true, 61, NowKind.Yellow, "Hoekstra", ""), (false, 58, NowKind.Yellow, "Capobianco", ""), (false, 60, NowKind.Goal, "Perez", ""), (false, 62, NowKind.Hurt, "Renzo", "") })
            close.Events.Add(new NowEvent { Home = home, Minute = min, Kind = kind, Who = who, Other = off });
        yield return ("close", Stage(close));
        // the last minute before half-time: the line is at its end, the minute stands before it
        var end = Full(); end.Minute = 44; end.Events.RemoveAll(e => e.Minute > 44); if (end.Momentum.Count > 9) end.Momentum.RemoveRange(9, end.Momentum.Count - 9); yield return ("end", Stage(end));
        var cup = Stage(Early()); cup.Now.NoTable = true; cup.Table.Clear(); yield return ("cup", cup); var first = Stage(new NowFacts { Known = true }); first.Season.Clear(); first.Meetings.Clear(); yield return ("first", first);
    }
    // whose card is opened where: number 1 to 11 of each side, one on the bench, one who came on
    internal static IEnumerable<(string, Bx)> Cards(float w, float h)
    {
        foreach (var (n, f, no, home, season) in new[] { ("card", Full(), 12, true, false), ("card-front", Full(), 7, true, true), ("card-keeper", Full(), 1, true, false), ("card-theirs", Full(), 11, false, false), ("card-long", Long(), 24, true, false), ("card-early", Early(), 8, true, true), ("card-bench", Full(), 77, true, true) })
        {
            f.Home.Rest.Add(new NowMan { No = 77, P = W("Maximilian Papastathopoulos-Nascimento", "h3"), Shirt = "Papastathopoulos", Home = true, Fit = 96, Mood = "Motivated", MoodLevel = 18 });
            var s = Stage(f); var m = f.Of(home).Men.Concat(f.Of(home).Rest).First(q => q.No == no); if (m.No != 12) s.Now.Of(home).Heat.Pics[m.No] = MatchNowPlan.Picture(MatchNowPlan.Lying(f.Of(home).Heat, m), 65, 100, MatchNowPlan.Mark(f, home), home, "man" + no);
            var page = MatchStage.Build(s, w, h); page.Add(MatchStage.Card(s, m, n == "card-front" ? new StageMan() : MatchStages.Paul(), season, w, h)); yield return ("now-" + n, page);
        }
        var t = Stage(Full()); var p = MatchStage.Build(t, w, h); p.Add(MatchStage.Whole(t, w, h)); yield return ("now-table", p);
    }
    internal static IEnumerable<(string, Bx)> Pages(float w = 2257, float h = 750)
    {
        foreach (var (n, f) in Stages())
        {
            // FM's live pitch is seen through the page: here a plain green one
            var page = MatchStage.Build(f, w, h); if (f.View == "live") { var (x, y, a, b) = MatchStage.Hole(w, h); page.Kids.Insert(0, new Bx { X = x, Y = y, W = a, H = b, Fill = 0x0C5236 }); }
            page.Fill = 0x10171F; yield return ("now-" + n, page);
        }
        foreach (var (n, c) in Cards(w, h)) { c.Fill = 0x10171F; yield return (n, c); }
    }
    // what the dugout says in each
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<NowFacts, string[]> Said = new();
    internal static StageFacts Stage(NowFacts n)
    {
        var tip = Said.TryGetValue(n, out var said) ? said : new[] { "", "" };
        var f = new StageFacts { Now = n, League = W("Premier League", "", 2), Adviser = W("Rodrigo M\u00e9ndez", "mendez"), Advice = tip[0], Does = tip[1], AdviceAt = n.TipOn ? 2 : 1, AdviceOf = n.TipOn ? 3 : 1 };
        foreach (bool home in new[] { true, false }) { var s = f.Side(home); s.Team = n.Of(home).Team; s.One = n.Of(home).One; s.Two = n.Of(home).Two; if (n.Known) { s.Form = new() { 1, 0, -1, 1, 1 }; s.Place = home ? "2nd, 32 points" : "10th, 19 points"; } }
        foreach (var r in n.Table) f.Table.Add(new CompRow { Pos = r.Place, Team = r.Team, Played = "17", Diff = r.Diff.ToString("0", Sheet.Inv), Points = r.Points.ToString("0", Sheet.Inv), Ours = r.Ours, Zone = r.Zone });
        foreach (var m in n.Away.Men) f.Season[m.Id] = (m.No % 3 == 0 ? "" : $"{m.No} goals", 6.5 + m.No * 0.04);
        for (int i = 0; i < 5; i++) f.Meetings.Add(new Game { Day = $"{i + 3} Mar 3{i}", Score = $"{i} - 1", Result = i - 1 > 0 ? 1 : i == 1 ? 0 : -1, Home = i % 2 == 0, Over = true });
        return f;
    }

    private static Named W(string name, string pic = "", byte kind = 0, string brief = "") => new() { Name = name, Raw = name, Ref = pic, Kind = kind, Brief = brief };
    private static int Bit(string s) => s switch { "WBR" or "WBL" or "GK" or "DR" or "DL" or "DC" or "DM" or "MC" or "AMR" or "AML" or "AMC" or "ST" => Spots.Mask(s), _ => 0 };

    // "12 Hill|DC|41 46 0 0.06 6.1 7.1|marks": g goal, a assist, y yellow, r red, 61 the minute he came on
    private static NowMan M(string s, bool home, int i)
    {
        var p = s.Split('|'); var q = p[0].Split(' ', 2); var v = p[2].Split(' ').Select(x => double.Parse(x, Sheet.Inv)).ToArray();
        var m = new NowMan { No = int.Parse(q[0]), Shirt = q[1], P = W(q[1], (home ? "h" : "a") + i), Pos = Bit(p[1]), Home = home, Rating = v[5] };
        for (int k = 0; k < 5; k++) m.V[k] = v[k];
        var r = new Random(i * 7 + (home ? 1 : 2)); double[] top = { 9, 14, 5, 6, 6, 6, 8, 8, 16, 3, 4, 3, 3, 4, 5 };
        for (int k = 5; k < NowRule.Count; k++) m.V[k] = Math.Round(r.NextDouble() * top[Math.Min(k - 5, 14)]);
        foreach (var x in (p.Length > 3 ? p[3] : "").Split(' ')) switch (x) { case "g": m.Goals++; break; case "a": m.Assists++; break; case "y": m.Yellow = true; break; case "r": m.Red = true; break; case "": break; default: m.On = int.Parse(x); break; }
        m.Fit = 70 + r.Next(28); m.Mood = "Motivated"; m.MoodLevel = 20; m.Doing = "Playing well";
        return m;
    }
    private static readonly string[] Ours = { "1 Vandevoordt|GK|19 23 0 0 2.9 6.9", "12 Hill|DC|41 46 0 0.06 6.1 7.1", "8 Page|DM|52 58 1 0.03 7.4 7.2|a", "18 Neil|DM|38 45 1 0.05 7.5 6.5|y", "4 Pau Navarro|DC|36 38 0 0 5.9 6.9", "13 Hajdari|DC|39 44 0 0.02 6.2 6.7",
        "7 Nico Paz|AMC|27 36 3 0.31 7.1 7.6|a", "6 Hall|WBL|31 37 2 0.18 7.8 7.8|g", "10 Mora|AMC|24 30 0 0.22 7.0 6.4", "2 Fresneda|WBR|28 34 1 0.04 7.6 6.8", "9 Kroupi Jr.|ST|9 14 0 0.73 6.6 7.9|g" };
    private static readonly string[] Theirs = { "1 Weiß|GK|21 29 0 0 2.8 6.4", "2 Henrichs|DR|30 37 0 0 6.9 6.5", "5 Andersen|DC|44 49 0 0.04 5.8 6.6", "6 Greaves|DC|39 43 0 0 5.7 6.3", "3 Hartman|DL|28 35 0 0.02 6.8 6.2", "8 Prömel|DM|35 41 0 0 7.2 6.3|y",
        "20 Jashari|DM|47 52 1 0.05 7.3 6.8", "7 Sallai|AMR|19 26 1 0.09 7.1 6.6", "10 Hannibal|AMC|26 33 1 0.12 7.2 6.7", "11 Ramazani|AML|17 22 2 0.37 7.4 7.3|g", "9 Dovbyk|ST|8 13 0 0.19 6.3 6.4|61" };
    // up the pitch, across it, how large; attacking to the right
    private const string N1 = "1 .1 .5 1|13 .31 .27 1|4 .27 .5 1.05|12 .31 .74 1.1|6 .62 .11 1.15|8 .45 .4 1.3|18 .46 .63 1.05|2 .57 .89 1|7 .68 .31 1.1|10 .66 .68 1|9 .77 .49 .85", L1 = "4 12 3,4 13 3,13 8 4,8 6 4,8 18 3,12 2 3,12 18 3,6 7 4,8 7 3,18 10 2,2 10 2,7 10 2,7 9 2,10 9 1,1 4 2,1 12 1,1 13 1,6 13 2,2 18 2,8 10 2,8 12 1,6 9 1",
        N2 = "1 .07 .5 1|2 .37 .87 1|5 .27 .64 1.15|6 .26 .36 1.05|3 .35 .12 1|8 .4 .59 1.05|20 .43 .4 1.25|7 .58 .83 .9|10 .54 .55 1|11 .6 .18 .95|9 .67 .48 .8", L2 = "5 6 4,5 8 3,6 20 4,6 3 3,5 2 3,8 20 3,20 11 3,20 10 2,2 7 2,3 11 2,10 9 2,11 9 1,7 10 1,1 5 2,1 6 2,8 10 2,7 8 1,3 20 2";
    private static NowNet Net(NowSide s, string men, string links, int least = 0)
    {
        var n = new NowNet();
        foreach (var x in men.Split('|')) { var v = x.Split(' ').Select(q => float.Parse(q, Sheet.Inv)).ToArray(); var m = s.Men.First(q => q.No == (int)v[0]); n.Men.Add(new NowNode { No = m.No, P = m.P, Name = m.Says, X = v[1], Y = v[2], Big = v[3] }); }
        foreach (var x in links.Split(',')) { var v = x.Split(' ').Select(int.Parse).ToArray(); if (v[2] > least) n.Links.Add(new LastMatchPlan.Link(n.Men.FindIndex(q => q.No == v[0]), n.Men.FindIndex(q => q.No == v[1]), v[2])); }
        n.Most = (n.Links[0].A, n.Links[0].B); foreach (var l in n.Links) if (l.Level == 4 && n.Men[l.A].No == 8) n.Most = (l.A, l.B);
        n.Links = n.Links.OrderBy(l => l.Level).ToList();
        n.From = Enumerable.Range(0, n.Men.Count).Select(i => (IReadOnlyList<(int To, float Scale)>)n.Links.Where(l => l.A == i || l.B == i).Select(l => (l.A == i ? l.B : l.A, l.Level * 0.24f)).ToList()).ToList();
        return n;
    }

    // a map as FM gives it: 65 across by 100 along, with each of them round his place
    private static float[] Grid(NowNode m, int seed)
    {
        const int a = 65, l = 100; var g = new float[a * l]; var r = new Random(seed);
        for (int k = 0; k < 14; k++)
        {
            double x = m.X * l + (r.NextDouble() - 0.5) * 34, y = m.Y * a + (r.NextDouble() - 0.5) * 26, big = 3 + r.NextDouble() * 4;
            for (int i = 0; i < a; i++) for (int j = 0; j < l; j++) { double d = ((i - y) * (i - y) + (j - x) * (j - x)) / (2 * big * big); if (d < 6) g[i * l + j] += (float)(0.5 * Math.Exp(-d)); }
        }
        for (int i = 0; i < g.Length; i++) g[i] = Math.Min(1, g[i]);
        return g;
    }
    internal static void Heat(NowFacts f, bool home)
    {
        var s = f.Of(home); var plan = new TeamHeatPlan(); uint c = MatchNowPlan.Mark(f, home);
        foreach (var m in s.Net.Men)
        {
            var g = Grid(m, m.No); plan.Add(g, 65, 100); s.Heat.Grids[m.No] = g;
        }
        s.Heat.Pic = MatchNowPlan.Picture(plan.Lying(), 65, 100, c, home, "team" + home); s.Heat.Thirds = NowRule.Thirds(plan); s.Heat.Across = 65; s.Heat.Along = 100; s.Heat.Turned = plan.Turned;
    }

    private static void Shots(NowSide s, params (int At, int N, double Xg)[] z) { foreach (var (at, n, x) in z) s.Shots[at] = (n, x); }
    private static void Stats(NowSide s, params double[] v) => v.CopyTo(s.S, 0);
    private const string League = "Arsenal 17 32 0|Bournemouth 15 32 1|Crystal_Palace 11 30 -1|Liverpool 8 29 0|Newcastle 10 26 0|Brighton 4 24 0|Brentford 6 23 0|Man_Utd 3 22 0|Burnley -5 19 0|West_Ham -2 18 0|Everton -4 17 0|Aston_Villa 0 17 0";
    private static void Table(NowFacts f, string ours)
    {
        int i = 0;
        foreach (var x in League.Split('|')) { var p = x.Split(' '); string n = p[0].Replace('_', ' '); f.Table.Add(new NowRow { Team = W(n, "c" + i), Place = ++i, Diff = int.Parse(p[1]), Points = int.Parse(p[2]), Move = int.Parse(p[3]), Zone = i <= 4 ? 1 : i == 5 ? 2 : 0, Ours = n == ours }); }
    }
    private static NowEvent E(int m, bool h, NowKind k, string who, string other = "") => new() { Minute = m, Home = h, Kind = k, Who = who, Other = other };

    private static NowFacts Start()
    {
        var f = new NowFacts { Known = true };
        f.Home.Team = W("Bournemouth", "b1", 0, "Bournemouth"); f.Away.Team = W("Burnley", "b2", 0, "Burnley"); f.Home.One = 0xD3222F; f.Home.Two = 0xFFFFFF; f.Away.One = 0xE9E5C6; f.Away.Two = 0x4B1229;
        for (int i = 0; i < 11; i++) { f.Home.Men.Add(M(Ours[i], true, i)); f.Away.Men.Add(M(Theirs[i], false, i)); }
        Table(f, "Bournemouth");
        return f;
    }

    internal static NowFacts Full()
    {
        var f = Start(); f.Minute = 63;
        f.Home.Net = Net(f.Home, N1, L1); f.Away.Net = Net(f.Away, N2, L2); Heat(f, true); Heat(f, false);
        f.Momentum.AddRange(new[] { -.32f, -.12f, .2f, .55f, .9f, .35f, -.2f, -.45f, -.8f, .15f, .5f, .95f, .42f });
        f.Events.AddRange(new[] { E(12, false, NowKind.Yellow, "Prömel"), E(23, true, NowKind.Goal, "Kroupi Jr."), E(41, false, NowKind.Goal, "Ramazani"), E(49, true, NowKind.Yellow, "Neil"), E(58, true, NowKind.Goal, "Hall"), E(61, false, NowKind.Sub, "Dovbyk", "Flemming") });
        Shots(f.Home, (1, 1, .08), (3, 2, .8), (4, 3, .41), (6, 1, .07), (9, 2, .12), (10, 3, .16)); Shots(f.Away, (2, 2, .18), (4, 1, .37), (9, 3, .24), (11, 1, .09));
        Stats(f.Home, 1.64, 5, 54, 88, 6, 11, 13, 6, 72); Stats(f.Away, .88, 3, 46, 84, 3, 8, 15, 9, 70.5); 
        Said.Add(f, new[] { "Hartman is tiring at left-back. Focus play down the right and let Fresneda run at him.", "Focus play down the right" }); f.TipCan = f.TipHas = f.TipBack = f.TipOn = true;
        return f;
    }

    internal static NowFacts Early()
    {
        var f = Start(); f.Minute = 16;
        var none = new[] { "g", "a", "61" };
        foreach (var m in f.Home.Men.Concat(f.Away.Men)) { m.Goals = m.Assists = 0; m.On = -1; m.V[0] = Math.Round(m.V[0] / 5); m.V[1] = Math.Round(m.V[1] / 5); m.V[2] = 0; m.V[3] = 0; m.V[4] = Math.Round(m.V[4] / 4, 1); if (m.Shirt == "Neil") m.Yellow = false; }
        f.Away.Men[10] = M("19 Flemming|ST|4 5 0 0 1.9 6.4", false, 10);
        f.Home.Net = Net(f.Home, N1, L1, 2); f.Away.Net = Net(f.Away, N2.Replace("|9 ", "|19 "), L2.Replace(" 9 ", " 19 "), 2);
        f.Momentum.AddRange(new[] { -.32f, -.12f, -.1f, -.75f }); f.Events.Add(E(12, false, NowKind.Yellow, "Prömel"));
        Shots(f.Home, (3, 1, .85), (6, 1, .01), (9, 1, .01), (10, 1, 0)); Shots(f.Away, (6, 1, .13));
        Stats(f.Home, .86, 2, 46, 82, 4, 3, 5, 1, 20); Stats(f.Away, .13, 1, 54, 90, 2, 0, 3, 1, 19); 
        Said.Add(f, new[] { "There was not a significant change in the team's body language since receiving your communication.", "" }); f.TipHas = f.TipBack = true;
        return f;
    }

    // Long names, eleven events a side, five goals of one man, extra time
    internal static NowFacts Long()
    {
        var f = Full(); Said.Remove(f); f.Minute = 117; f.Extra = true;
        f.Home.Team = W("Wolverhampton Wanderers", "b1", 0, "Wolverhampton"); f.Away.Team = W("Borussia Mönchengladbach", "b2", 0, "Mönchengladbach"); f.Home.One = 0x101820; f.Away.One = 0x0A3B1E; f.Away.Two = 0xFFFFFF;
        string[] n = { "van der Laan-Oosterhout", "Papastathopoulos", "Alexander-Arnold", "Vestergaard Jensen", "Błaszczykowski", "Oxlade-Chamberlain", "de la Fuente Ramos", "Mkhitaryan", "Schweinsteiger", "Hennegouwen", "Nascimento Filho" };
        for (int i = 0; i < 11; i++) { f.Home.Men[i].Shirt = n[i]; f.Away.Men[i].Shirt = n[10 - i]; f.Home.Men[i].No += 20; f.Home.Men[i].V[0] = 104 + i; f.Home.Men[i].V[1] = 118 + i; f.Home.Men[i].V[4] = 13.4; f.Home.Men[i].V[2] = 10; f.Home.Men[i].Rating = i == 10 ? 10 : 5.4 + i * 0.4; }
        f.Home.Men[10].Goals = 5; f.Home.Men[10].Assists = 2; f.Home.Men[10].Yellow = true; f.Away.Men[10].Red = true; f.Home.Men[4].Hurt = true;
        foreach (var q in f.Home.Net.Men) { q.No += 20; q.Name = f.Home.Man(q.No); } foreach (var q in f.Away.Net.Men) q.Name = f.Away.Man(q.No);
        f.Home.Heat.Pic = f.Away.Heat.Pic = null; Heat(f, true); Heat(f, false);
        for (int i = 0; i < 10; i++) f.Momentum.Add(i % 3 == 0 ? -.7f : .5f);
        f.Events.Clear(); var k = (NowKind[])Enum.GetValues(typeof(NowKind));
        for (int i = 0; i < 11; i++) { f.Events.Add(E(4 + i * 10 + i % 3, true, k[i % 9], n[i], "Papastathopoulos")); f.Events.Add(E(i < 6 ? 60 + i * 2 : 70 + i * 4, false, k[(i + 3) % 9], n[10 - i], "Hennegouwen")); }
        Said.Add(f, new[] { "The opposition are getting a lot of joy down our left flank, where Papastathopoulos has been left on his own against both of their attackers. We should consider asking the winger to track back, dropping our defensive line a little deeper and closing down the crosses much sooner than we have been doing so far in this half.", "" });
        f.Table.Clear(); Table(f, "Aston Villa"); f.Home.Shots[12] = (3, .07);
        return f;
    }
    private static string Man(this NowSide s, int no) => s.Men.Find(m => m.No == no)?.Says ?? "";
}
