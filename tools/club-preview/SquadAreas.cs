using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// Key Findings' squad by area (SquadAreaPlan), with a squad made up here
internal static class SquadAreas
{
    internal static AreaFacts Facts()
    {
        var f = new AreaFacts { Pool = MatchMen.Pool(), Ink = 0xFFDF2B }; var dice = new Random(11); int k = 0;
        foreach (string s in new[] { "Thabiso Bartlett|GK|GK", "Gilberto|D (C)|CB", "Ivandro Flôr|D (C)|CB", "Maël Breant|D (C)|CB", "Yahzion Winklaar|WB (L)|FB", "Nicolò Capobianco|WB (R)|FB", "Damian Borowicz|DM|DM", "Mauricio Reyna|M (C)|CM", "Moise Vlad Paul|AM (C)|AM", "Yuri Willems|M (C)|CM", "Renzo|AM (R)|W", "Cristián Cáceres|ST|ST", "José Amorim|ST|ST", "Aleksandar Spasojević|D (C)|CB" })
        {
            var c = s.Split('|'); int mins = ++k == 14 ? 120 : 400 + dice.Next(900); var m = new AreaMan { P = new Named { Name = c[0], Ref = "p" }, Id = k.ToString(), Place = c[1], Set = c[2], Part = GroupRule.Of(c[2]), Mins = mins, Row = MatchMen.Row(dice, mins, (dice.NextDouble() - 0.4) * 1.2) };
            m.Mask = Posn.Parse(c[1]) is var bits ? bits & -bits : 0; int can = c[2] == "ST" ? 16384 | 8192 : c[2] == "FB" ? m.Mask | 16 : 0; m.As = PlayAsRule.Of(m.Mask, can); m.Place = Posn.Of(m.Mask)?.Key ?? m.Place;
            if (c[2] == "ST" && !f.Men.Exists(q => q.Chosen)) { m.Own = "ST"; m.Mask = 8192; m.Place = "AMC"; m.Set = "AM"; m.Part = "MID"; }
            if (mins >= 300) { m.Ranks = f.Pool.ForScore(m.Part, m.Row); m.Areas = f.Pool.Areas(m.Part, m.Ranks, mins, m.Set); SquadAreaPlan.Rest(f.Pool, m); m.Score = f.Pool.Score(m.Part, m.Row, m.Set)?.Score; } f.Men.Add(m);
        }
        return f;
    }
    private static readonly string[] Some = { "Van den Berg", "Okafor", "Sørensen", "Lindqvist", "Duarte", "Kovačević", "El Amrani", "Hendriks", "Boateng", "Ferreira", "Maas", "Tadić", "Nowak", "Cissé", "Iversen" };
    internal static GraphFacts Graph(string who, int at)
    {
        var f = Facts(); var man = f.Men.Find(m => m.P.Name == who); var g = new GraphFacts { Of = f, Man = man, League = "Eredivisie", Steps = StatGraphPlan.Steps(man), At = at, Turn = 1 }; int k = 0;
        foreach (var row in f.Pool.Rows(man.Part)) g.Dots.Add(new GraphDot { P = new Named { Name = "ABCDEFGHIJKLM"[k % 13] + "an " + Some[k++ % Some.Length], Ref = "p" }, Club = "NAC", Row = row });
        foreach (var m in f.Men.Where(m => m.Part == man.Part && m.Areas != null)) g.Dots.Add(new GraphDot { P = m.P, Row = m.Row, Ours = true, Him = m == man }); return g;
    }
    internal static IEnumerable<(string, Bx)> Pages()
    {
        yield return ("area-graph-219", StatGraphPlan.Page(Graph("Cristián Cáceres", 0), 2040, 860)); yield return ("area-graph-2", StatGraphPlan.Page(Graph("Gilberto", 1), 2040, 860)); yield return ("area-graph-169", StatGraphPlan.Page(Graph("Gilberto", 4), 1440, 760)); yield return ("area-graph-gk", StatGraphPlan.Page(Graph("Thabiso Bartlett", 0), 2040, 860));
        foreach (float w in new[] { 2010f, 1400f }) foreach (string who in new[] { "", "1" })
        {
            if (w < 2000 && who != "") continue; var f = Facts(); f.Man = who != "" ? who : f.Men.Find(q => q.Chosen)?.Id ?? ""; var (tw, mw) = SquadAreaPlan.Widths(w); var a = SquadAreaPlan.Table(f, tw); var b = SquadAreaPlan.Man(f, SquadAreaPlan.Chosen(f), mw);
            var page = new Bx { W = w, H = Math.Max(a.H, b.H), Pick = a.Pick }; a.Key = "a"; a.Pick = null; b.Key = "b"; b.X = tw + 52; page.Add(a); page.Add(b); yield return ($"area-{w:0}{who}", page);
            if (who == "" && w > 2000) { var man = f.Men.Find(q => q.Chosen); var row = a.Kids.Find(q => q.Key == "man" + man.Id); var open = new Bx { W = w, H = page.H }; open.Add(a); open.Add(b); open.Add(SquadAreaPlan.Menu(man, w, page.H, SquadAreaPlan.PlaceAt(man, tw), row.Y + SquadAreaPlan.LineH - 4)); yield return ("area-menu", open); }
            var bar = new Bx { W = w, H = SquadAreaPlan.HeadRow }; bar.Add(SquadAreaPlan.Heads(tw)); var n = SquadAreaPlan.ManBar(SquadAreaPlan.Chosen(f), mw); n.X = tw + 52; bar.Add(n); yield return ($"area-bar-{w:0}{who}", bar);
        }
    }
}
