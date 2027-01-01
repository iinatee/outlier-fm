using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// Last Match > Player Statistics (LastMatchMenPlan) with the match and the seasons of the drawing the owner chose, made up where that had nothing
internal static class MatchMen
{
    internal static readonly Dictionary<string, (double Mid, double Wide)> Usual = new()
    {
        ["Pas"] = (40, 12), ["Prog"] = (4.4, 1.6), ["KP"] = (1.1, 0.7), ["Sh"] = (1.2, 0.9), ["xG"] = (0.14, 0.12), ["Drb"] = (1.3, 0.8), ["PossW"] = (5.8, 1.7), ["Hdr"] = (1.6, 1.1), ["Press"] = (15.5, 3.4), ["Dist"] = (11.8, 0.8), ["Lost"] = (11.2, 2.4),
    };
    internal static float[] Row(Random dice, int minutes, double bias = 0)
    {
        var r = new float[ScoreRule.Raws.Length + 2]; r[^1] = minutes; double N() => (dice.NextDouble() + dice.NextDouble() + dice.NextDouble() - 1.5) / 0.75;
        for (int i = 0; i < ScoreRule.Raws.Length; i++) { var (mid, wide) = Usual.TryGetValue(ScoreRule.Raws[i].Key, out var q) ? q : ScoreRule.Raws[i].Key.EndsWith('%') ? (60, 15) : (1.2, 0.5); r[i] = (float)Math.Max(0, mid + wide * (N() + bias)); }
        return r;
    }
    internal static PeerPool Pool()
    {
        var p = new PeerPool("Eredivisie", true); var dice = new Random(3); foreach (var (k, n) in new[] { ("GK", 18), ("DEF", 82), ("MID", 65), ("ATT", 62) }) p.Set(k, Enumerable.Range(0, n).Select(_ => Row(dice, 300 + dice.Next(700))).ToList(), ScoreRule.Raws.Length); return p;
    }
    internal static MenFacts Facts()
    {
        var f = new MenFacts { Pool = Pool() }; f.Us.Name = "Roda JC Kerkrade"; f.Us.Ink = 0xFFDF2B; f.Us.Ranked = true; f.Them.Name = "NAC"; f.Them.Ink = Olr.Second; f.Them.Ranked = true; var dice = new Random(5);
        // no, name, part, mask, minutes, rating, passes, of, forward, key, shots, xg, dribbles, won, air, of, press, km, goals
        foreach (string line in new[]
        {
            "1|Thabiso Bartlett|GK|1|90|7.4|19|20|0|0|0|0|0|7|1|1|0|7.3|0", "3|Gilberto|DEF|16|90|7.3|60|66|5|0|0|0|0|8|4|6|6|12.8|0", "4|Ivandro Flôr|DEF|16|90|7.6|68|73|7|0|0|0|1|11|6|7|5|11.1|0", "6|Maël Breant|DEF|16|90|7.5|48|49|6|1|0|0|1|9|3|4|8|12.6|0",
            "17|Yahzion Winklaar|DEF|64|69|7.9|33|44|6|5|2|0.22|4|5|1|2|11|11|0", "2|Nicolò Capobianco|DEF|32|85|6.7|50|58|3|0|0|0|1|4|0|3|12|9.7|0", "25|Damian Borowicz|MID|128|85|7.0|59|60|8|1|1|0.2|0|7|2|3|14|12|0", "15|Mauricio Reyna|MID|1024|57|7.8|22|25|4|3|0|0|2|3|0|1|10|8.3|0",
            "10|Moise Vlad Paul|MID|8192|90|8.5|31|39|4|1|5|1.67|3|4|1|2|19|12.9|2", "14|Yuri Willems|MID|1024|33|7.3|27|30|3|2|1|0.06|1|2|0|0|6|5.5|0", "7|Renzo|ATT|2048|90|7.1|34|42|3|2|2|0.16|5|3|0|1|17|13.4|0", "18|Cristián Cáceres|ATT|16384|69|7.9|10|12|1|2|4|1.23|1|1|3|6|15|9.3|1", "11|Edimar|ATT|16384|21|6.6|2|3|0|0|1|0.12|0|0|1|2|5|2.9|0",
        })
        {
            var c = line.Split('|'); double D(int i) => double.Parse(c[i], Sheet.Inv); var m = new MenMan { No = int.Parse(c[0]), Id = c[0], P = new Named { Name = c[1], Ref = "p" }, Part = c[2], Mask = int.Parse(c[3]), Mins = D(4), Mark = D(5), Goals = D(18), Season = Row(dice, 781) };
            foreach (var (at, i) in new[] { (NowRule.Pass, 6), (NowRule.PassOf, 7), (NowRule.Forward, 8), (NowRule.Key, 9), (NowRule.Shot, 10), (NowRule.Xg, 11), (NowRule.Past, 12), (NowRule.Won, 13), (NowRule.Air, 14), (NowRule.AirOf, 15), (NowRule.Press, 16), (NowRule.Km, 17) }) m.V[at] = D(i);
            m.V[NowRule.Lost] = 14; m.V[NowRule.Saves] = 3; m.V[NowRule.Faced] = 3; m.V[NowRule.Clear] = 1; m.V[NowRule.Long] = 4; m.V[NowRule.Cut] = 1; f.Us.Men.Add(m);
        }
        f.Us.Unused.AddRange(new[] { "Trujillo", "Perez", "Misffut", "Schakel", "Martelo", "Rodić", "Convertino" }); return f;
    }
    internal static IEnumerable<(string, Bx)> Pages()
    {
        yield return ("men-219", LastMatchMenPlan.Build(Facts(), 2040, 800));
        yield return ("men-169", LastMatchMenPlan.Build(Facts(), 1440, 760));
        { var f = Facts(); f.Man = "1"; yield return ("men-keeper", LastMatchMenPlan.Build(f, 2040, 800)); }
        { var f = Facts(); f.Theirs = true; f.Them.Ranked = false; foreach (var m in f.Us.Men) { m.Season = null; f.Them.Men.Add(m); } yield return ("men-cup", LastMatchMenPlan.Build(f, 1440, 560)); }
        { var f = Facts(); f.Man = "11"; yield return ("men-sub", LastMatchMenPlan.Build(f, 1440, 760)); }
    }
}
