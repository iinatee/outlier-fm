using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// A made-up plan for the Squad Planner (tests: PlannerTests; pictures: Program.cs). Full: the drawing's squad; Alike: a tactic in which places share a list; Empty: FM has said nothing yet
internal static class Planners
{
    private const string Ours = @"Thabiso Bartlett;GK;22;3.5;4;2038;£24.5K
Juan Fernando Trujillo;GK;22;2.5;4;2037;£11.5K
Illia Voloshyn;GK;26;1.5;2;2034;£10.8K
Nicolò Capobianco;D (C);22;4;4.5;2038;£125K
Ivandro Flôr;D (C);22;3.5;4.5;2038;£51K
Gilberto;D (C);22;3;3.5;2036;£45.5K
Linson Martelo;D (C), DM;22;3;3.5;2036;£45K
Aleksandar Spasojević;D (C);20;3;4;2036;£18.5K
Koffi Diaby-Traoré;D (C);22;2.5;3;2037;£16K;out
Scott McKellar;D (C);21;2.5;3.5;2037;£14K;out
Yahzion Winklaar;D/WB (R);21;3;5;2038;£17.3K
Víctor Manuel Ortíz;WB (R);21;3;4;2036;£25.5K
Mauricio Reyna;D/WB (L);22;3;4.5;2038;£65K
Yuri Willems;WB (L);21;2.5;4.5;2038;£18K;in
Maël Breant;DM, M (C);20;3;5;2036;£53K
Damian Borowicz;DM;19;2.5;4.5;2038;£13.5K
Farshad Ghorbani;DM;22;2.5;3.5;2038;£11.5K
Stefan Rodić;DM;22;2.5;3;2038;£20K
Kepa Goñi;DM;21;2.5;3.5;2036;£12K;out
Renzo;M/AM (C);21;4.5;4.5;2037;£75K
Moise Vlad Paul;AM (C);21;4.5;4.5;2037;£60K
Sergio Misffut;AM (C);18;2;4.5;2038;£10K
Eduardo Perez;AM (C);20;2;4;2037;£12K
José Amorim;ST (C);21;4;5;2037;£100K
Cristián Cáceres;ST (C);21;2.5;4;2037;£15K
Hussain Hawsawi;ST (C);22;2.5;3;2036;£18K;out
Emmanuel Rasaq;ST (C);22;2;3;2035;£15K;out";
    private const string Short = @"Andrey Kozlov;DM;18;2;5;£4.3M
Elvis van der Laan;WB (R);25;2.5;2.5;£15M
Luka Begić;D/WB (R);20;2;4;£15M
Giovanni Leoni;D (C);26;3;3;£41M – £56M
Franculino;ST (C);29;3;3;£31M – £47M
Lennart Karl;AM (C);25;3;3;£27M – £40M
Rannick Tremus;WB (L);23;;;£6M – £8M";
    private static readonly (string Pos, double Role)[] Places = { ("GK", 1), ("D (C)", 1 << 24), ("D (C)", 1 << 24), ("D (C)", 1 << 1), ("WB (L)", 1 << 3), ("DM", 1 << 15), ("DM", 1 << 4), ("WB (R)", 1 << 3), ("AM (C)", 1 << 9), ("AM (C)", 1 << 17), ("ST (C)", 1 << 10) };
    private static readonly string[] Plan =
    {
        "Bartlett,Trujillo,Voloshyn|Flôr,Spasojević|Capobianco,Spasojević|Gilberto,Martelo|Reyna,Willems|Breant,Ghorbani|Borowicz,Rodić|Winklaar,Ortíz|Renzo,Misffut|Paul,Misffut|Amorim,Cáceres",
        "Bartlett,Trujillo,Voloshyn|Flôr,McKellar|Capobianco,Spasojević|Gilberto,Martelo|Reyna,Willems|Breant,Ghorbani|Borowicz,Goñi|Winklaar|Renzo,Misffut|Paul,Perez|Amorim,Cáceres,Rasaq",
        "Bartlett,Trujillo|Flôr,Diaby-Traoré|Capobianco,Spasojević|McKellar|Reyna,Willems|Breant|Borowicz,Ghorbani|Winklaar|Renzo,Misffut|Paul,Perez|Amorim,Cáceres,Rasaq,Franculino",
    };
    private static double Half(double v) => Math.Round(v * 2) / 2;

    // other formations, with the same players in the order of Places
    private static readonly Dictionary<string, string> Shapes = new()
    {
        ["wing"] = "GK|D (C)|D (C)|D (C)|WB (L)|DM|DM|M (R)|AM (C)|AM (C)|ST (C)", ["433"] = "GK|D (C)|D (C)|D (R)|D (L)|DM|M (C)|M (C)|AM (R)|AM (L)|ST (C)", ["six"] = "GK|D (C)|D (C)|D (R)|D (L)|DM|M (C)|M (C)|AM (C)|ST (C)|ST (C)",
        ["352"] = "GK|D (C)|D (C)|D (C)|WB (L)|M (C)|M (C)|WB (R)|M (C)|ST (C)|ST (C)", ["442"] = "GK|D (C)|D (C)|D (R)|D (L)|M (C)|M (C)|M (R)|M (L)|ST (C)|ST (C)",
    };
    internal static PlanFacts Facts(bool alike = false, string shape = null)
    {
        var Places = shape == null ? Planners.Places : Planners.Places.Zip(Shapes[shape].Split('|')).Select(q => (Pos: q.Second, Role: q.Second == "M (R)" ? 1 << 7 : q.First.Role)).ToArray();
        var f = new PlanFacts { PlansIn = true, MenIn = true, ShortIn = true, AsksIn = true, Today = (2033, 10, 9), Tactic = 1, Team = new object() }; f.Tactics.Add(("Roda 5-2-2-1 Europe", 1, null)); f.Tactics.Add(("5-2-2-1 DM AM Gegenpress", 2, null)); foreach (string s in new[] { "Fill the gaps in this plan", "Order players by ability" }) f.Asks.Add((s, null));
        void Man(string l, bool own)
        {
            var p = l.Trim().Split(';'); var m = new PlanMan { Id = p[0].Split(' ')[^1], Own = own, Listed = !own, Words = p[1], Masks = Posn.Parse(p[1]), Age = double.Parse(p[2]), Src = new object() }; m.P.Name = m.P.Raw = p[0]; m.P.Ref = own ? "" : null; if (p[3] != "") { double a = double.Parse(p[3]), b = double.Parse(p[4]); m.Now = DealRule.Stars.Halves(a * 2, a * 2); m.Could = DealRule.Stars.Halves(b * 2, b * 2); }
            if (own) { m.End = (int.Parse(p[5]), 6, 30); m.WageText = p[6] + " p/w"; m.Out = p.Length > 7 && p[7] == "out"; m.In = p.Length > 7 && p[7] == "in"; m.Playing = m.Id is "Amorim" ? "Important Player" : m.Id is "Cáceres" ? "Impact Sub" : ""; } else m.Value = p[5]; f.Men[m.Id] = m;
        }
        foreach (string l in Ours.Split('\n')) Man(shape == "wing" ? l.Replace("D/WB (R)", "WB/M (R)").Replace(";WB (R)", ";WB/M (R)") : l, true); foreach (string l in Short.Split('\n')) Man(l, false);
        if (!alike) foreach (var (pos, role) in Places) f.Lists.Add(new PlanList { Mask = Posn.Parse(pos), Role = role }); else foreach (var g in Places.GroupBy(p => p)) f.Lists.Add(new PlanList { Mask = Posn.Parse(g.Key.Pos), Role = g.Key.Role });
        f.Plans = PlannerRule.None(f.Lists.Count); for (int s = 0; s < 3; s++) { var all = Plan[s].Split('|'); for (int i = 0; i < 11; i++) { int l = alike ? f.Lists.FindIndex(q => q.Mask == Posn.Parse(Places[i].Pos) && q.Role == Places[i].Role) : i; foreach (string id in all[i].Split(',')) if (!f.Plans[s][l].Contains(id)) f.Plans[s][l].Add(id); } }
        for (int i = 0; i < 11; i++) { string id = Plan[0].Split('|')[i].Split(',')[0]; f.Eleven.Add((Posn.Parse(Places[i].Pos), Places[i].Role, id)); f.Man(id).Pkd = Places[i].Pos; f.Man(id).Oop = f.Man(id).Now; f.Last[id] = new[] { 6.4, 7.1, 6.8, 7.6, 6.1 + i * 0.2 }; f.Effect[id] = 30 + i * 6; }
        foreach (var m in f.Men.Values) if (m.Now.Known) for (int s = 0; s < 3; s++) for (int l = 0; l < f.Lists.Count; l++) { double v = m.Now.Value + (m.Age <= 23 ? (m.Could.Value - m.Now.Value) * new[] { 0, 0.3, 0.55 }[s] : 0); if ((m.Masks & f.Lists[l].Mask) == 0) v = (m.Masks & (128 | 16 | 8192)) != 0 && (f.Lists[l].Mask & (128 | 16 | 8192)) != 0 ? v - 1.5 : 0.5; v = Math.Max(0.5, Half(v)); f.Stars[(m.Id, s, l)] = DealRule.Stars.Halves(v * 2, v * 2); }
        PlannerRule.Seat(f); return f;
    }

    internal static IEnumerable<(string, Bx)> Pages(float w = 2061, float h = 889)
    {
        var f = Facts(); (string, Bx) P(string n, PlannerView v, PlanFacts g = null) => ("planner-" + n, PlannerPlan.Build(g ?? f, v, w, h));
        yield return P("pitch", new PlannerView { Seat = 7 }); yield return P("after", new PlannerView { Season = 2, Seat = 10, Man = "Rasaq", Undo = 2, From = "short", Menu = "copy" }); yield return P("drag", new PlannerView { Season = 1, Seat = 5, Drag = "Martelo", DragFrom = "card3", DragSeason = 1 });
        yield return P("all", new PlannerView { Mode = "all", Seat = 7, Undo = 1, Said = "FM did not take the change", Theirs = true }); yield return P("all-drag", new PlannerView { Mode = "all", Seat = 7, Drag = "Goñi", DragFrom = "tray-1" }); yield return P("list", new PlannerView { Mode = "list", Of = Val, Known = (_, _) => true }); yield return P("form", new PlannerView { Mode = "list", Form = true, Of = Val, Known = (_, _) => true });
        yield return P("ask", new PlannerView { Seat = 0, From = "ask", Menu = "tactic" }); yield return P("filter", new PlannerView { Seat = 3, Menu = "filter" }); yield return P("alike", new PlannerView { Seat = 2 }, Facts(true)); yield return P("empty", new PlannerView(), new PlanFacts()); yield return P("empty-list", new PlannerView { Mode = "list" }, new PlanFacts()); yield return P("empty-all", new PlannerView { Mode = "all" }, new PlanFacts());
        var full = Facts(); foreach (var s in full.Plans) for (int i = 0; i < s.Length; i++) foreach (string id in full.Men.Keys.Skip(i * 2).Take(9)) if (!s[i].Contains(id)) s[i].Add(id); yield return P("full", new PlannerView { Seat = 2 }, full); yield return P("full-all", new PlannerView { Mode = "all" }, full);
        foreach (string q in Shapes.Keys) yield return P(q, new PlannerView { Seat = q == "wing" ? 7 : 1 }, Facts(false, q)); var six = Facts(false, "six"); foreach (var s in six.Plans) for (int i = 0; i < s.Length; i++) foreach (string id in six.Men.Keys.Skip(i * 2).Take(9)) if (!s[i].Contains(id)) s[i].Add(id); yield return P("six-full", new PlannerView { Seat = 2 }, six);
        var none = Facts(); foreach (var s in none.Plans) foreach (var l in s) l.Clear(); yield return P("nobody", new PlannerView(), none);
    }
    private static ColVal Val(string id, string key) => key switch { "wage" => new() { Text = "£45.5K p/w", Num = 45500 }, "expires" => new() { Text = "30/6/2036", Num = 1 }, "average" => new() { Text = "7.15", Num = 7.15 }, "apps" => new() { Text = "8 (2)", Num = 8 }, _ => new() { Text = "2", Num = 2 } };
}
