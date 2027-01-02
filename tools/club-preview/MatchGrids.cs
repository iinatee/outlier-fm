using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// The match page on one grid (MatchGrid*.cs), with the same match as MatchStages.cs and what only the grid shows made up here
internal static class MatchGrids
{
    internal const float W = 2258, H = 786;      // from FM's bar down to the squad's, since 0.39
    internal static IEnumerable<(string, Bx)> Pages()
    {
        yield return ("lopsided", Lopsided());
        yield return ("grid-late", Page(Late())); yield return ("grid-early", Page(Early())); yield return ("grid-start", Page(MatchStages.Start()));
        var f = Late(); f.Grid.Set[0] = 3; f.Grid.Set[1] = 1; f.Grid.Menu = "ateam"; yield return ("grid-sets", Page(f));
        f = Full(); yield return ("grid-full", Page(f)); yield return ("grid-narrow", Page(Late(), MatchGrid.LeastW, MatchGrid.LeastH));
    }
    internal static IEnumerable<(string, Bx)> More()
    {
        // the small formation in tight systems, side by side
        {
            var d = new Bx { W = 960, H = 450, Fill = 0x0D1218 }; int k = 0; foreach (string shape in new[] { "GK DR DC DC DL DM DM AMR AMC AML ST", "GK DC DC DC WBR DM DM WBL AMC AMC ST", "GK DR DC DC DC DL MC MC MC ST ST", "GK DR DC DC DL DM MC MC AMC ST ST", "GK DR DC DC DL DM DM AMC AMC ST ST", "GK DR DC DC DL DM MC MC AMR AML ST" })
            { var g = Late(); var p = shape.Split(' '); for (int i = 0; i < 11; i++) g.Now.Away.Men[i].Pos = Spots.Mask(p[i]); var t = MatchGrid.Part(g, "ashape", W, H); var q = t.Key != null ? t : t.Kids[0]; q.X = 10 + k % 3 * 317; q.Y = 10 + k / 3 * 222; q.Key = "s" + k++; d.Add(q); } yield return ("small-shapes", d);
        }
        var f = Late(); yield return ("gridm-strip", Whole(f, null)); f = Full(); f.Now.Away.Men[1].Goals = 2; f.Now.Away.Men[1].Assists = 1; yield return ("gridm-strip-full", Whole(f, null)); yield return ("gridm-low", Low(Late())); { var d = Whole(Roled(Late()), null); d.Fill = null; d.Kids.RemoveAll(k => k.Key == "x"); yield return ("draw-page", d); }
        { foreach (var (v, _) in MatchGrid.Views) { var g = Roled(Late()); var d = Whole(g, null); d.Fill = null; foreach (bool home in new[] { true, false }) { var (x, y, w, h) = MatchGrid.ManAt(W, H, home); var o = Wide(g, home, v, w, h).Kids[0]; o.X = x; o.Y = y + 48; o.Key = "opened" + home; d.Add(o); } yield return ("draw-open-" + v, d); } }
        foreach (bool sums in new[] { false, true }) { var g = Roled(Late()); if (sums) { g.Grid.Stats = true; g.Grid.Full = 1; } else { g.Grid.Large = true; g.Grid.On = 1; } var d = Whole(g, null); d.Fill = null; yield return (sums ? "draw-page-large-sums" : "draw-page-large", d); }
        foreach (var (n, l, r) in new[] { ("draw-side", "shape", "match"), ("draw-side-shut", "", "") }) { var g = Told(Roled(Late())); if (l == "") g.Grid.HideLeft = g.Grid.HideRight = true; else { g.Grid.HideLeft = g.Grid.HideRight = false; g.Grid.Left = l; g.Grid.Right = r; } var d = Both(g); d.Fill = null; d.H = 945; foreach (var t in d.Kids) t.Y += 48; foreach (var t in MatchGrid.Strip(g, W, MatchGrid.StripH).Kids) { t.Y += 842; d.Add(t); } { var sk = MatchStage.Skip("Goal", 40.7f).Kids[0]; sk.X = 2116.8f - 6 - sk.W; sk.Y = 2.6f; d.Add(sk); } yield return (n, d); }
        foreach (var (n, no, season) in new[] { ("draw-man", 10, false), ("draw-man-season", 10, true) }) { var g = Roled(Late()); var d = Whole(g, g.Now.Away.Men.Find(q => q.No == no), season); d.Fill = null; yield return (n, d); }
        { var g = Roled(Early()); g.Now.Minute = 0; var q = g.Now.Away.Men.Find(m => m.No == 10); foreach (var m in g.Now.Away.Men.Concat(g.Now.Home.Men)) Array.Fill(m.V, 0); g.Now.Away.Heat.Grids.Clear(); var d = Whole(g, q); d.Fill = null; yield return ("draw-man-first", d); }       // from kick-off
        foreach (string list in new[] { "sub", "role", "shout", "did:Encourage" }) { var g = Roled(Late()); g.Now.Subs = 5; Bench(g); var d = Whole(g, g.Now.Away.Men.Find(q => q.No == 10), false, list); d.Fill = null; yield return ("draw-man-" + list.Split(':')[0], d); }
        { var g = Roled(Late()); Bench(g); g.Coming.Add((g.Now.Away.Men[2], g.Now.Away.Rest[1])); var d = Whole(g, g.Now.Away.Men[2]); d.Fill = null; yield return ("draw-man-waits", d); }
        { var g = Roled(Late()); Bench(g); var d = Whole(g, g.Now.Away.Rest[1], true, "on"); d.Fill = null; yield return ("draw-man-on", d); }
        { var g = Told(Roled(Late())); var d = new Bx { W = W, H = 945 }; foreach (var t in MatchGrid.ShapePage(Tactic(g), g, 1704, 670).Kids) { t.X += 524; t.Y += 172; d.Add(t); } yield return ("draw-tac", d); }
        // goals, assists, cards and changes as small drawings, and the bars of what is left (owner 29 Dec 2026)
        foreach (string v in new[] { "", "shape", "net" })
        {
            var g = Did(Roled(Late())); var d = Whole(g, null); d.Fill = null; if (v != "") foreach (bool home in new[] { true, false }) { var (x, y, w, h) = MatchGrid.ManAt(W, H, home); var o = Wide(g, home, v, w, h).Kids[0]; o.X = x; o.Y = y + 48; o.Key = "opened" + home; d.Add(o); } yield return ("draw-man-deeds" + v, d);
        }
        { var g = Did(Roled(Late())); var p = MatchGrid.Strip(g, 1680, MatchGrid.StripH); p.Fill = 0x2E4A35; yield return ("deeds-slim", p); { var q = new Bx { W = 640, H = 190, Fill = 0x17222B }; var o = MatchGrid.BallIcon(150); o.X = 20; o.Y = 20; q.Add(o); o = MatchGrid.BootIcon(170); o.X = 200; o.Y = 20; q.Add(o); yield return ("deeds-large", q); } g = Did(Roled(Late())); p = MatchGrid.Strip(g, W, MatchGrid.LowH); p.Fill = 0x2E4A35; yield return ("deeds-low", p); }
        { var g = Did(Roled(Late())); var d = Whole(g, g.Now.Away.Men.Find(m => m.Says == "Paul")); d.Fill = null; yield return ("draw-man-deedscard", d); }
        { var g = Did(Told(Roled(Late()))); var t = Tactic(g); (t.Subs, t.SubsOf, t.Stops, t.StopsOf) = (2, 5, 1, 3); var d = new Bx { W = W, H = 945 }; foreach (var q in MatchGrid.ShapePage(t, g, 1704, 670).Kids) { q.X += 524; q.Y += 172; d.Add(q); } yield return ("draw-tac-deeds", d); }
        // one who has to come off, one with a knock (owner 29 Dec 2026), and the list of an instruction with what each choice does to the intensity
        { var g = Hurt(Told(Roled(Late()))); g.Grid.Menu = "ins:1"; var d = new Bx { W = W, H = 945 }; foreach (var t in MatchGrid.ShapePage(Tactic(g), g, 1704, 670).Kids) { t.X += 524; t.Y += 172; d.Add(t); } yield return ("draw-tac-hurt", d); }
        { var g = Roled(Late()); Bench(g); Hurt(g); var d = Whole(g, g.Now.Away.Men[9]); d.Fill = null; yield return ("draw-man-hurt", d); }
        { var g = Roled(Late()); foreach (var o in new[] { g.Now.Home, g.Now.Away }) for (int i = 0; i < 11; i++) { double[] y = { 14 - i % 4, i * 2 % 13, i % 7, i % 3, 6.55 + i * 0.13, i % 2 == 0 ? i : 0 }; Array.Copy(y, o.Men[i].Year, 6); } g.Grid.Set[0] = g.Grid.Set[1] = MatchGrid.Sets.Length - 1; var d = Whole(g, null); d.Fill = null; yield return ("draw-season", d); }
        { var g = Told(Roled(Late())); var s = Tactic(g); var q = s.Men.Find(m => m.M.Says == "Breant") ?? s.Men.Find(m => m.Sub); g.Grid.Open = "man:" + q.M.Id; var d = new Bx { W = W, H = 945 }; void Put(Bx t, float px, float py) { t.X += 524 + px; t.Y += 172 + py; d.Add(t); } foreach (var t in MatchGrid.ShapePage(s, g, 1704, 670).Kids) Put(t, 0, 0); var (x, y, w, h) = MatchGrid.ShapeCard(1704, 670, false); Put(MatchGrid.Substitute(s, g, q, MatchStages.Paul(), w, h).Kids[0], x, y); yield return ("draw-tac-sub", d); }
        foreach (bool over in new[] { false, true })
        {
            var g = Told(Roled(Late())); var s = Tactic(g); var q = s.Men.Find(m => m.M.Says == "Breant"); var to = s.Men.Find(m => m.M.Says == "Capobianco"); var d = new Bx { W = W, H = 945 }; foreach (var t in MatchGrid.ShapePage(s, g, 1704, 670).Kids) { t.X += 524; t.Y += 172; d.Add(t); }
            var all = MatchGrid.Aimed(s, g, q, true, 1704, 670).Select(t => t with { X = t.X + 524, Y = t.Y + 172 }).ToList();
            foreach (var (n, mx, my) in new[] { ("Amorim", 270f, 291f), ("Renzo", 210, 366), ("Paul", 329, 378), ("Willems", 89, 565), ("Borowicz", 209, 579), ("Capobianco", 329, 586), ("Ortíz", 449, 560), ("Martelo", 179, 678), ("Flôr", 270, 685), ("Spasojević", 361, 665), ("Bartlett", 269, 772) }) if (s.Men.Find(m => m.M.Says == n) is { } o) all.Add(new MatchGrid.Target(o.No, mx - 46, my - 35, 92, 69, ShapeRule.Fits(q, o), true));
            foreach (var t in MatchGrid.Aims(q, true, all, over ? to : null, W, 945).Kids) d.Add(t); var gh = MatchGrid.Ghost(q, true, over ? to : null); (gh.X, gh.Y) = MatchGrid.GhostAt(over ? 329 : 420, over ? 586 : 480, gh.W, gh.H, W, 945); d.Add(gh); yield return (over ? "draw-tac-drop" : "draw-tac-drag", d);
        }
        foreach (var q in MatchMenusDraw.Pages(() => Told(Roled(Late())))) yield return q;
        f = Late(); yield return ("gridm-man", Whole(f, f.Now.Away.Men[4])); f = Late(); yield return ("gridm-man-season", Whole(f, f.Now.Away.Men[9], true)); f = Late(); yield return ("gridm-man-keeper", Whole(f, f.Now.Home.Men[0])); f = Late(); Bench(f); yield return ("gridm-man-bench", Whole(f, f.Now.Away.Rest[1]));
    }
    // 84 minutes in, 2-4: three goals of one man, a goal and two assists of another, a card, a knock and two who came on
    internal static StageFacts Did(StageFacts f)
    {
        Bench(f); var n = f.Now; n.Minute = 84; var s = n.Away; NowMan M(string who) => s.Men.Find(m => m.Says == who); (n.Subs, n.SubsOf, n.Stops, n.StopsOf) = (2, 5, 1, 3); var r = new System.Random(5); n.Momentum.Clear(); for (int i = 0; i < 17; i++) n.Momentum.Add((float)(r.NextDouble() * 1.8 - 0.9));
        void Of(string who, int goals, int assists, double mark, int on = -1) { var m = M(who); (m.Goals, m.Assists, m.Rating) = (goals, assists, mark); if (on > 0) m.On = on; }
        Of("Amorim", 3, 0, 9.4); Of("Paul", 1, 2, 9.1); Of("Willems", 0, 1, 7.5, 63); Of("Borowicz", 0, 0, 6.9, 58); Of("Renzo", 0, 1, 7.4); Of("Capobianco", 0, 0, 6.6); M("Flôr").Hurt = true; M("Flôr").Harm = 1;
        n.Events.AddRange(new[] { MatchStages.E(41, false, NowKind.Goal, "Amorim"), MatchStages.E(49, false, NowKind.Goal, "Paul"), MatchStages.E(58, false, NowKind.Sub, "Misffut", "Borowicz"), MatchStages.E(66, false, NowKind.Goal, "Amorim"), MatchStages.E(79, false, NowKind.Goal, "Amorim") }); s.Rest[^1].Rating = 6.3; return f;
    }
    internal static StageFacts Hurt(StageFacts f)
    {
        var s = f.Now.Away; foreach (var (m, harm) in new[] { (s.Men[9], 2), (s.Men[5], 1), (s.Men[2], 2), (s.Rest[0], 1), (s.Rest[^1], 2) }) (m.Hurt, m.Harm) = (true, harm); s.Men[2].Yellow = true; return f;
    }
    // a side's pitch opened large, the whole team and one player on each, as at the end of a match with two changes; wide-tall: as high as the reports have it
    internal static StageFacts Over()
    {
        var f = Roled(Late()); var s = f.Now.Away; f.Now.Minute = 90; var r = new System.Random(3);
        foreach (var m in f.Now.Home.Men.Concat(s.Men)) foreach (int k in new[] { NowRule.Pass, NowRule.PassOf, NowRule.Km, NowRule.Tackle, NowRule.TackleOf, NowRule.Air, NowRule.AirOf, NowRule.Press, NowRule.Lost, NowRule.Sprint, NowRule.Cut, NowRule.Clear, NowRule.Won, NowRule.Forward }) m.V[k] = System.Math.Round(m.V[k] * 2.7, k == NowRule.Km ? 1 : 0);
        void Of(NowMan m, int shots, int on, double xg) { m.V[NowRule.Shot] = shots; m.V[NowRule.OnGoal] = on; m.V[NowRule.Xg] = xg; m.Goals = 0; }
        foreach (var m in s.Men) Of(m, 0, 0, 0); NowMan No(int n) => s.Men.Concat(s.Rest).First(q => q.No == n);
        foreach (var (line, off, at) in new[] { ("3|Gilberto|f_gilberto|DCR|6.9 99|14 16 0 0 3.2 1 1 1 1 2 3 1 0 0 0 0", 5, 61), ("18|Cristián Cáceres|t_caceres|ST|7.3 98|6 9 1 0 2.7 0 1 0 1 2 5 2 0 0 1 0", 9, 70) })
        { var m = MatchStages.M(line, false); m.On = at; m.V[NowRule.Sprint] = 7; int i = s.Men.FindIndex(q => q.No == off); s.Men[i].Off = at; m.Role = s.Men[i].Role; foreach (int k in new[] { NowRule.Pass, NowRule.PassOf, NowRule.Km }) s.Men[i].V[k] = System.Math.Round(s.Men[i].V[k] * at / 90, k == NowRule.Km ? 1 : 0); s.Rest.Add(s.Men[i]); s.Men[i] = m; }
        Of(No(7), 2, 1, .23); Of(No(10), 2, 1, .10); Of(No(9), 3, 2, .56); Of(No(18), 1, 1, .31); Of(No(13), 1, 0, .02); No(9).Goals = 1; No(18).Goals = 1; s.Log.All.AddRange(Nine); return f;
    }
    private static readonly NowShot[] Nine = { S(8, 7, 9, .04), S(19, 9, 4, .17, 1), S(27, 10, 10, .03), S(34, 9, 2, .08), S(48, 13, 11, .02), S(55, 9, 4, .31, 2), S(63, 7, 4, .19, 1), S(77, 18, 3, .31, 2), S(84, 10, 6, .07, 1) };
    private static NowShot S(int min, int no, int cell, double xg, int how = 0) => new() { Minute = min, No = no, Cell = cell, Xg = xg, OnGoal = how > 0, Goal = how == 2 };
    internal static IEnumerable<(string, Bx)> Wides()
    {
        foreach (bool tall in new[] { false, true }) foreach (var (v, who) in new[] { ("shape", 14), ("net", 25), ("shots", 9), ("heat", 7) }) foreach (int no in new[] { 0, who })
        { var f = Over(); f.Grid.Pick[1] = no; var (_, _, w, hh) = MatchGrid.ManAt(W, H, false); var p = Wide(f, false, v, w, tall ? 872 : hh); p.Fill = 0x0D131A; yield return ($"wide-{(tall ? "tall-" : "")}{v}-{(no == 0 ? "team" : "man")}", p); }
    }
    // the same nine and the four a third of the match in, each on its own spot
    private static readonly (float, float)[] Nines = { (24.5f, 21), (31, 11.5f), (45.5f, 24), (37.5f, 13.8f), (57, 19), (36.2f, 9.4f), (29.5f, 7.6f), (33, 3.4f), (48.5f, 12.2f) };
    internal static StageFacts Exact(StageFacts f) { var l = f.Now.Away.Log.All; for (int i = 0; i < l.Count; i++) { var q = l[i]; l[i] = new NowShot { Minute = q.Minute, No = q.No, Cell = q.Cell, Xg = q.Xg, OnGoal = q.OnGoal, Goal = q.Goal, Across = Nines[i].Item1, Down = Nines[i].Item2 }; } return f; }
    internal static IEnumerable<(string, Bx)> ShotMaps()
    {
        foreach (int no in new[] { 0, 9 }) foreach (bool tall in new[] { false, true }) { var f = Exact(Over()); f.Grid.Pick[1] = no; var (_, _, w, hh) = MatchGrid.ManAt(W, H, false); var p = Wide(f, false, "shots", w, tall ? 872 : hh); p.Fill = 0x0D131A; yield return ($"shots-{(no == 0 ? "team" : "man")}{(tall ? "-tall" : "")}", p); }
        yield return ("shots-page", Page(Exact(Over()))); yield return ("shots-page-area", Page(Over())); yield return ("shots-page-narrow", Page(Exact(Over()), MatchGrid.LeastW, MatchGrid.LeastH));
    }
    // opened large, its heat map drawn at once
    internal static Bx Wide(StageFacts f, bool home, string on, float w, float h)
    {
        int who = MatchWide.Who(f, home); var heat = f.Now.Of(home).Heat; if (on == "heat" && heat.Grids.Count > 0)
        { var plan = new TeamHeatPlan { Turn = heat.Turned }; foreach (var g in heat.Grids.Values) plan.Add(g, 65, 100); heat.Phases[0] = new NowPhase { Grids = new(heat.Grids), Lying = plan.Lying(), Round = 1 }; heat.Big[(who, 0)] = MatchWide.Drawn(MatchWide.Lying(heat, who, 0), MatchNowPlan.Mark(f.Now, home), 1, "wide" + who); }
        return MatchWide.Build(f, home, on, w, h);
    }
    internal static Bx ShapePage(float w, float h) { var g = Told(Roled(Late())); return MatchGrid.ShapePage(Tactic(g), g, w, h); }
    // what stands beside a highlight, one page for each tab, and Tactics (without FM's own pitch)
    internal static IEnumerable<(string, Bx)> Beside()
    {
        foreach (var (l, r) in new[] { ("shape", "match"), ("set", "us"), ("them", "maps"), ("shape", "table"), ("set", "scores") }) { var f = Told(Late()); f.Grid.Left = l; f.Grid.Right = r; f.Grid.Out = r == "scores"; if (r == "us") f.Grid.Menu = "ins:12"; yield return ("side-" + r, Both(f)); }
        { var f = Told(Late()); f.Grid.HideLeft = f.Grid.HideRight = true; yield return ("side-hid", Both(f)); } { var f = Told(Full()); yield return ("side-full", Both(f)); } yield return ("side-new", Both(new StageFacts()));
        foreach (var (n, w, h) in new[] { ("tac-wide", 1697f, 668f), ("tac-both", 1209f, 668f), ("tac-high", 1697f, 705f) }) { var f = Told(Late()); var s = Tactic(f); if (n == "tac-both") f.Grid.Roles = true; if (n == "tac-high") { f.Grid.Menu = "ins:1"; s.Picked = 20; } yield return (n, On(MatchGrid.ShapePage(s, f, w, h))); }
        { var f = Told(Late()); f.Grid.Roles = true; f.Grid.Menu = "own"; yield return ("tac-roles", On(MatchGrid.ShapePage(Tactic(f), f, 1697, 668))); } yield return ("tac-new", On(MatchGrid.ShapePage(new ShapeFacts(), new StageFacts(), 1697, 668)));
        static Bx On(Bx p) { p.Fill = 0x2E4A35; return p; }
    }
    private static Bx Both(StageFacts f)
    {
        var p = new Bx { W = W, H = H, Fill = 0x2E6A35 }; foreach (bool left in new[] { true, false }) { var (x, y, w, h) = MatchGrid.SideAt(f, left, W, H); foreach (var t in MatchGrid.SidePage(f, left, w, h).Kids) { t.X += x; t.Y += y; t.Key = (left ? "l-" : "r-") + t.Key; p.Add(t); } } return p;
    }
    private static readonly string[] Said = { "Standard", "Much Higher", "Much Wider", "Counter-Attack|Standard|Hold Shape", "More Expressive|Balanced|More Disciplined", "Less Often|Standard|More Often", "Keep Ball in Play|Balanced", "Play Through Press|Balanced|Bypass Press", "Short|Mixed|Long", "Balanced|Centre-Backs|Full-Backs|Playmaker|Flanks|Target Forward|Over Opposition Defence", "Slower|Balanced|Quickly",
        "Left|Middle|Right|Both Flanks|Balanced", "Left|Right|Both Flanks|Balanced", "Left|Right|Both Flanks|Balanced", "Pass to Feet|Balanced|Pass Into Space", "Work Ball Into Box|Standard|Hit Early Crosses", "Discourage|Balanced|Encourage", "Balanced|Floated Crosses|Whipped Crosses|Low Crosses", "Discourage|Balanced|Encourage", "High Press|Mid Block|Low Block", "Higher", "Step Up More|Balanced|Drop Off More", "More Often", "Trap Inside|Balanced|Trap Outside", "Counter-Press|Standard|Regroup", "Stay on Feet|Standard|Get Stuck In", "Stop Crosses|Balanced|Invite Crosses", "Prevent|Allow" };
    internal static StageFacts Told(StageFacts f)
    {
        Bench(f); for (int i = 0; i < Said.Length; i++) { var a = SetRule.All[i]; var l = new SetLine { Can = true }; if (a.Steps != null) { l.Words = Enumerable.Repeat("", 5).ToArray(); l.At = System.Array.IndexOf(a.Steps, Said[i]); l.Value = Said[i]; } else { l.Words = Said[i].Split('|'); l.At = i % l.Words.Length; } f.Set.Add(l); }
        f.Set[1].Was = 2; f.Waits = true; f.Waiting = "Tempo to Much Higher"; return f;
    }
    internal static ShapeFacts Tactic(StageFacts f)
    {
        var s = new ShapeFacts { Match = f.Now, Home = false, Known = true, Subs = 5, Stops = 3, Mentality = "Positive", Bolder = 1, Shout = "Encourage" }; s.Tweaks.Add("Exploit the Width"); int i = 0; string[] with = { "BGK", "OCB", "BCB", "BCB", "AWB", "DM", "DLP", "WB", "AP", "SS", "DLF" }, no = { "GK", "WCB", "CCB", "CB", "PWB", "SDM", "DM", "PWB", "AM", "AM", "TCF" };
        foreach (var m in f.Now.Away.Men) { m.Role = with[i]; s.Men.Add(new ShapeMan { M = m, Slot = i, Held = i, With = with[i], Without = no[i++] }); } foreach (var m in f.Now.Away.Rest.Where(m => !(m.Off > 0))) s.Men.Add(new ShapeMan { M = m, Sub = true, Slot = ++i, Held = i, Season = 6.9, Plays = m.Plays }); return s;
    }
    // the page with your own strip under it, as large as the screen, and one player open
    internal static Bx Whole(StageFacts f, NowMan open, bool season = false, string list = "", float wide = W)
    {
        Bench(f); if (open != null) f.Grid.Open = "man:" + open.Id; var p = MatchGrid.Build(f, wide, H); p.H = 945; p.Fill = 0x2E4A35; foreach (var t in p.Kids) t.Y += 48;
        if (open != null) { var heat = f.Now.Of(open.Home).Heat; if (heat.Grids.ContainsKey(open.No)) heat.Pics[open.No] = MatchNowPlan.Picture(MatchNowPlan.Lying(heat, open), heat.Across, heat.Along, MatchNowPlan.Mark(f.Now, open.Home), true, "man" + open.No); var (x, y, w, h) = MatchGrid.ManAt(wide, H, open.Home); foreach (var c in MatchGrid.Man(f, open, open.No == 10 ? MatchStages.Paul() : new StageMan { Settled = true }, season, w, h, true, null, list).Kids) { c.X += x; c.Y += y + 48; p.Add(c); } }
        foreach (var t in MatchGrid.Strip(f, wide, MatchGrid.StripH).Kids) { t.Y += 842; p.Add(t); } return p;
    }
    internal static StageFacts Roled(StageFacts f) { string[] a = { "BGK", "OCB", "BCB", "BCB", "AWB", "DM", "DLP", "WB", "SS", "AP", "DLF" }; int i = 0; foreach (var m in f.Now.Away.Men) m.Role = a[i++]; return f; }
    private static Bx Low(StageFacts f) { Bench(f); var one = f.Now.Away.Men[6]; if (one.Goals < 1) { one.Shirt = "Bruno G."; one.Goals = 1; } var p = MatchGrid.Strip(f, W, MatchGrid.LowH); p.Fill = 0x2E4A35; return p; }
    private static readonly (string, string)[] Seen = { ("Trujillo", "f_trujillo"), ("Gilberto", "f_gilberto"), ("Cáceres", "t_caceres"), ("Winklaar", "f_winklaar"), ("Perez", "f_perez"), ("Rodić", "f_rodic"), ("Breant", "f_breant"), ("Misffut", "f_misffut") };
    internal static void Roles(StageFacts f) { foreach (var s in new[] { f.Now.Home, f.Now.Away }) foreach (var m in s.Men.Concat(s.Rest)) if (m.Role == "") m.Role = Spots.Line(m.Pos).Row switch { 0 => "BGK", 1 => "BCB", 2 => "WB", 3 => "DLP", 4 => "AP", 5 => "AM", _ => "DLF" }; }
    internal static void Bench(StageFacts f)
    {
        var s = f.Now.Away; if (f.Now.SubsOf < 0) (f.Now.Subs, f.Now.SubsOf, f.Now.Stops, f.Now.StopsOf) = (5, 5, 3, 3); if (s.Rest.Count > 0) return; int i = 0; string[] moods = { "Normal", "Motivated", "Fired up", "Normal", "Frustrated", "Normal", "Motivated", "Looks nervous", "Normal", "Motivated", "Normal" }; int[] level = { 12, 16, 18, 12, 9, 12, 16, 8, 12, 16, 12 }; foreach (var m in s.Men) { m.Mood = moods[i]; m.MoodLevel = level[i++]; }
        foreach (string b in MatchStages.Bench) { var p = b.Split('|'); s.Rest.Add(new NowMan { No = int.Parse(p[0]), P = MatchStages.P(p[1], Seen.FirstOrDefault(q => p[1].EndsWith(q.Item1)).Item2 ?? ""), Shirt = p[1][(p[1].IndexOf(' ') + 1)..], Fit = int.Parse(p[3]), Mood = p[4], MoodLevel = int.Parse(p[5]), Plays = p[7], Hurt = p[0] is "8" or "45", Off = p[0] == "27" ? 58 : -1 }); } int[] sharp = { 91, 78, 52, 100, 66, 38, 83, 70, 12, 95, 25, 60 }; for (int k = 0; k < s.Rest.Count; k++) s.Rest[k].Sharp = sharp[k % sharp.Length];
    }
    internal static Bx Page(StageFacts f, float w = W, float h = H) { var p = MatchGrid.Build(f, w, h); p.Fill = 0x2E4A35; return p; }

    // A formation that isn't the same on both sides: the small one, both teams
    private static Bx Lopsided()
    {
        var f = MatchStages.Start(); var page = new Bx { W = 672, H = 210, Fill = 0x16202A }; var l = new (int At, string Name, string Pos)[] { (1, "Keller", "GK"), (32, "Chilwell", "WBL"), (128 | Spots.LeftOf, "Massengo", "DM"), (128 | Spots.RightOf, "Timber", "DM"), (16 | Spots.LeftOf, "Ahanor", "DC"), (16, "Chaloupek", "DC"), (16 | Spots.RightOf, "Mingueza", "DC"), (256, "Osorio", "MR"), (8192 | Spots.LeftOf, "Mora", "AMC"), (8192 | Spots.RightOf, "Kamada", "AMC"), (Spots.Mask("ST"), "Larsen", "ST") };
        foreach (bool home in new[] { true, false }) { var s = f.Now.Of(home); s.Men.Clear(); int no = 1; foreach (var (at, name, pos) in l) s.Men.Add(new NowMan { No = no++, Pos = pos is "WBL" or "MR" or "ST" or "GK" ? Spots.Mask(pos) : at, Home = home, Shirt = name, Rating = 6.8, P = new Named { Name = name } }); MatchGrid.Shape(page, f, home ? "hshape" : "ashape", home, home ? 16 : 344, 16, 312, 178); }
        return page;
    }
    internal static StageFacts Late() { var f = MatchStages.Late(); More(f); return f; }
    internal static StageFacts Early() { var f = MatchStages.Early(); More(f); return f; }

    private static readonly string[] Games = { "Ajax|Willem II|2-0", "AZ|NAC|1-1", "FC Twente|FC Volendam|1-0", "Feyenoord|ADO Den Haag|0-0", "PSV Eindhoven|Cambuur|3-1", "sc Heerenveen|FC Utrecht|0-1", "N.E.C.|Go Ahead Eagles|1-2" };
    private static readonly string[] Extra = { "Fortuna Sittard|c_sittard|8 1 1 6 -9 4", "RKC Waalwijk|c_rkc|8 0 3 5 -11 3" };
    private static readonly string[] Wdl = { "7 1 0", "6 1 1", "6 0 2", "6 0 2", "5 1 2", "4 3 1", "4 1 3", "3 3 2", "3 2 3", "3 1 4", "2 3 3", "2 3 3", "2 2 4", "2 1 5", "2 1 5", "1 2 5" };
    internal static void More(StageFacts f)
    { (f.Said, f.SaidOn, f.SaidInk) = ("Onuoha plays backwards towards Van der Laan", 0xFF00763C, 0xFFFFFFFF);
        var n = f.Now; int i = 0;
        foreach (var r in f.Table)
        {
            var v = i < Wdl.Length ? Wdl[i].Split(' ').Select(double.Parse).ToArray() : new double[3]; i++; if (f.Table.Count > Wdl.Length) v = new[] { double.Parse(r.Won), double.Parse(r.Drawn), double.Parse(r.Lost) }; n.Table.Add(new NowRow { Team = r.Team, Place = r.Pos, Zone = r.Zone, Ours = r.Ours, Played = 8, Won = v[0], Drawn = v[1], Lost = v[2], Diff = double.Parse(r.Diff), Points = 3 * v[0] + v[1] });
        }
        if (f.Table.Count <= Wdl.Length) foreach (string s in Extra) { var p = s.Split('|'); var v = p[2].Split(' ').Select(double.Parse).ToArray(); n.Table.Add(new NowRow { Team = MatchStages.P(p[0], p[1]), Place = ++i, Zone = 6, Played = v[0], Won = v[1], Drawn = v[2], Lost = v[3], Diff = v[4], Points = v[5] }); }
        Named Of(string name) => n.Table.First(r => r.Team.Name == name).Team; foreach (string s in Games) { var p = s.Split('|'); n.Scores.Add(new NowScore { Home = Of(p[0]), Away = Of(p[1]), Result = p[2] }); }
        foreach (bool home in new[] { true, false })
        {
            var side = n.Of(home); foreach (var m in side.Men) { m.V[NowRule.Sprint] = System.Math.Round(m.V[NowRule.Km] * 2.1); m.V[NowRule.OpenKey] = m.V[NowRule.Key] > 1 ? m.V[NowRule.Key] - 1 : 0; m.V[NowRule.Xa] = m.V[NowRule.Key] * 0.11; m.V[NowRule.Cross] = m.No % 3; m.V[NowRule.CrossOf] = m.No % 3 + 2; m.V[NowRule.Long] = m.No % 4; m.V[NowRule.LongOf] = m.No % 4 + 1; m.V[NowRule.Won] = m.V[NowRule.Cut] + 1; m.V[NowRule.Block] = m.No % 2; }
            var h = side.Heat; if (h.Pic == null) continue; var plan = new TeamHeatPlan(); foreach (var g in h.Grids.Values) plan.Add(g, 65, 100); h.Right = MatchNowPlan.Picture(plan.Lying(), 65, 100, MatchNowPlan.Mark(n, home), true, "right" + home);
        }
        int y = System.Array.FindIndex(NowRule.Stats, s => s.Path == "YellowCards"), t = System.Array.FindIndex(NowRule.Stats, s => s.Path == "TotalShots"); n.Home.S[y] = 0; n.Away.S[y] = n.Minute > 17 ? 1 : 0; n.Home.S[t] = n.Minute > 17 ? 8 : 3; n.Away.S[t] = n.Minute > 17 ? 6 : 1;
    }

    // everything there can be at once: extra time, ten events, long names, a man off and one on, every sort of card
    internal static StageFacts Full()
    {
        var f = Late(); var n = f.Now; n.Minute = 112; n.Extra = true; n.Momentum.Clear(); var r = new System.Random(4); for (int i = 0; i < 23; i++) n.Momentum.Add((float)(r.NextDouble() * 2 - 1));
        n.Events.AddRange(new[] { MatchStages.E(28, false, NowKind.Pen, "Amorim"), MatchStages.E(41, true, NowKind.Red, "Van der Laan"), MatchStages.E(45, false, NowKind.Own, "Spasojević"), MatchStages.E(58, false, NowKind.Sub, "Misffut", "Borowicz"), MatchStages.E(63, true, NowKind.Missed, "Norchayev"), MatchStages.E(71, false, NowKind.Hurt, "Moise Vlad Paul"), MatchStages.E(88, false, NowKind.Goal, "Christou-Papadopoulos"), MatchStages.E(90, false, NowKind.Goal, "Renzo") });
        foreach (var m in n.Home.Men.Concat(n.Away.Men)) foreach (int k in new[] { NowRule.Pass, NowRule.PassOf, NowRule.Km }) m.V[k] = System.Math.Round(m.V[k] * 3.4, k == NowRule.Km ? 1 : 0);
        var a = n.Away.Men[3]; a.Shirt = "Christou-Papadopoulos"; a.P = MatchStages.P("Konstantinos Christou-Papadopoulos", ""); a.Red = true; a.On = 58; a.Hurt = true; n.Away.Men[5].On = 58; n.Away.Men[6].Hurt = true; n.Away.Men[2].Yellow = true; foreach (var m in n.Away.Men) m.Role = "WCB"; return f;
    }
}
