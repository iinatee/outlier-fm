using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// Opposition Instructions in a match to try the page with (also in Outlier.Tests): the drawing's own, Bournemouth against Burnley in the 63rd minute;
// nothing set and FM's sentences as they are; long names, five at the back, a bench of twelve and every instruction set; ten men; nothing known yet. The figures
// are made up.
internal static class MatchOpposition
{
    internal static IEnumerable<(string, OppoFacts)> All() => new[] { ("full", Full()), ("calm", Calm()), ("long", Long()), ("ten", Ten()), ("new", new OppoFacts()) };
    internal static IEnumerable<(string, Bx)> Pages(float w = 2258, float h = 788)
    {
        foreach (var (n, f) in All()) yield return ("oppo-" + n, MatchOppoPlan.Build(f, w, h));
        yield return ("oppo-small", MatchOppoPlan.Build(Full(), 2200, 660)); yield return ("oppo-small-long", MatchOppoPlan.Build(Long(), 2200, 660));
    }

    private static Named W(string name, string pic) => new() { Name = name, Raw = name, Ref = pic };
    private static void Set(OppoFacts f, OppoMan m, string s) { var v = s.Split(','); for (int k = 0; k < 4; k++) { m.Set[k] = v[k] == "" ? 0 : v[k] is "Never" ? 1 : k == 3 ? v[k].StartsWith("Left") ? 1 : v[k].StartsWith("Right") ? 2 : 3 : k == 2 && v[k].StartsWith("Hard") ? 3 : 2; if (v[k] != "") f.Called[(k, m.Set[k])] = v[k]; } }
    private static readonly string[] Off = { "Coudert", "Rendall Correia", "Knight", "Muniz", "Iroegbunam", "Humphreys", "Igor", "Huggett", "Adewumi", "Bond", "Tresor", "Koleosho" };

    internal static OppoFacts Bare(NowFacts m, int bench)
    {
        var f = new OppoFacts { Match = m, Home = false, Known = true, Listed = true, Told = true, Adviser = "Aaron D\u2019Antino" }; int i = 0;
        foreach (var q in m.Away.Men) { q.Rec = 500 + q.No; f.Men.Add(new OppoMan { P = q.P, Shirt = q.Shirt, No = q.No, Rec = q.Rec, Pos = q.Pos }); }
        foreach (string s in Off.Take(bench)) { var q = new NowMan { P = W(s, "s" + i), Shirt = s, No = 60 + i, Rec = 600 + i++ }; m.Away.Rest.RemoveAll(x => x.No == q.No); m.Away.Rest.Add(q); f.Men.Add(new OppoMan { P = q.P, Shirt = s, No = q.No, Rec = q.Rec }); }
        foreach (var x in f.Men) Set(f, x, ",,,"); f.Best[0].AddRange(new[] { ("Muniz", "6"), ("Hannibal", "4"), ("Ramazani", "3") }); f.Best[1].AddRange(new[] { ("Ramazani", "3"), ("Hannibal", "3"), ("Sallai", "2") }); f.Best[2].AddRange(new[] { ("Sallai", "3"), ("Ramazani", "2"), ("Hannibal", "1") });
        f.BestIn[0] = f.BestIn[1] = f.BestIn[2] = true; OppoRule.Match(f); return f;
    }
    private static OppoMan Of(OppoFacts f, string name) => f.Men.First(m => m.Says == name);
    private static void Tip(OppoFacts f, string who, string said, bool did = false) { var m = Of(f, who); f.Tips.Add(new OppoTip { Said = said, Rec = m.Rec, P = m.P, Man = m, Did = did }); }

    internal static OppoFacts Full()
    {
        var f = Bare(MatchNows.Full(), 8); Set(f, Of(f, "Andersen"), ",Never,,"); Set(f, Of(f, "Greaves"), ",Always,,"); Set(f, Of(f, "Hartman"), ",Always,,Left foot"); Set(f, Of(f, "Pr\u00f6mel"), ",,Harder,"); Set(f, Of(f, "Jashari"), "Always,,,"); Set(f, Of(f, "Ramazani"), "Always,,,Right foot");
        Tip(f, "Hartman", "Triggering a press when the ball goes to Quilindschy Hartman would unsettle them.", true); Tip(f, "Greaves", "Triggering a press when the ball goes to Jacob Greaves would unsettle them.", true); Tip(f, "Ramazani", "Tight marking on Largie Ramazani would limit the space he has.", true);
        Tip(f, "Jashari", "Tight marking on Ardon Jashari would limit the space he has.", true); Tip(f, "Andersen", "We'd do our chances the world of good by never triggering a press when the ball is played to Joachim Andersen.", true); Tip(f, "Pr\u00f6mel", "Tackling Grischa Pr\u00f6mel hard could unsettle him.", true);
        Tip(f, "Sallai", "Showing Roland Sallai onto his weaker side would limit the threat he poses considerably."); Tip(f, "Hannibal", "Triggering a press when the ball goes to Hannibal would unsettle them."); Tip(f, "Henrichs", "Showing Benjamin Henrichs onto his left foot would limit the threat he poses considerably.");
        OppoRule.Match(f); return f;
    }

    internal static OppoFacts Calm()
    {
        var f = Bare(MatchNows.Early(), 5); Tip(f, "Hartman", "Nos chances seraient bien meilleures si nous montrions Quilindschy Hartman sur son mauvais pied chaque fois que possible, et surtout pr\u00e8s de la surface."); Tip(f, "Sallai", "Showing Roland Sallai onto his weaker side would limit the threat he poses considerably.");
        f.Best[2].Clear(); OppoRule.Match(f); return f;
    }

    internal static OppoFacts Long()
    {
        var f = Bare(MatchNows.Long(), 12); foreach (var m in f.Men) Set(f, m, "Always,More often,Easier,Weaker foot"); string[] spots = { "GK", "DR", "DC", "DC", "DC", "DL", "DM", "MC", "MC", "ST", "ST" }; int i = 0;
        foreach (var m in f.On.ToList()) { m.Pos = Spots.Mask(spots[Math.Min(i++, 10)]); m.M.Pos = m.Pos; m.M.Rating = 10; } foreach (var m in f.On.Take(11).ToList()) Tip(f, m.Says, "We'd do our chances the world of good by not hesitating to go in hard on Joachim Andersen whenever he is given the ball with his back to us, and by keeping it up until he is taken off.");
        f.Best[0].Clear(); f.Best[0].AddRange(new[] { ("Papastathopoulos", "26"), ("Oxlade-Chamberlain", "24"), ("van Nistelrooij", "23") }); OppoRule.Match(f); return f;
    }

    private static OppoFacts Ten() { var f = Full(); var m = Of(f, "Hannibal").M; m.Red = true; Of(f, "Coudert").M.Off = 40; f.Tips.Clear(); f.Best[0].Clear(); OppoRule.Match(f); return f; }
}
