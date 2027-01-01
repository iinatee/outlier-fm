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
            if (mins >= 300) { m.Ranks = f.Pool.ForScore(m.Part, m.Row); m.Areas = f.Pool.Areas(m.Part, m.Ranks, mins, m.Set); m.Score = f.Pool.Score(m.Part, m.Row, m.Set)?.Score; } f.Men.Add(m);
        }
        return f;
    }
    internal static IEnumerable<(string, Bx)> Pages()
    {
        foreach (float w in new[] { 2010f, 1400f }) foreach (string who in new[] { "", "1" })
        {
            if (w < 2000 && who != "") continue; var f = Facts(); f.Man = who; var (tw, mw) = SquadAreaPlan.Widths(w); var a = SquadAreaPlan.Table(f, tw); var b = SquadAreaPlan.Man(f, SquadAreaPlan.Chosen(f), mw);
            var page = new Bx { W = w, H = Math.Max(a.H, b.H), Pick = a.Pick }; a.Key = "a"; a.Pick = null; b.Key = "b"; b.X = tw + 52; page.Add(a); page.Add(b); yield return ($"area-{w:0}{who}", page);
            var bar = new Bx { W = w, H = SquadAreaPlan.HeadRow }; bar.Add(SquadAreaPlan.Heads(tw)); var n = SquadAreaPlan.ManBar(SquadAreaPlan.Chosen(f), mw); n.X = tw + 52; bar.Add(n); yield return ($"area-bar-{w:0}{who}", bar);
        }
    }
}
