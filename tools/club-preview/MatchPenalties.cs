using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// Penalties in a match to try the page with (also in Outlier.Tests): the drawing's own, Bournemouth against Burnley in the 63rd minute; nobody
// chosen yet; a long list of takers with long names, some of them not here; nothing known yet. The figures are made up.
internal static class MatchPenalties
{
    internal static IEnumerable<(string, PenFacts)> All() => new[] { ("full", Full()), ("nobody", Nobody()), ("long", Long()), ("new", new PenFacts()) };
    internal static IEnumerable<(string, Bx)> Pages(float w = 2258, float h = 788)
    {
        foreach (var (n, f) in All()) yield return ("pens-" + n, MatchPensPlan.Build(f, w, h));
        yield return ("pens-small", MatchPensPlan.Build(Full(), 1900, 640));
    }

    // number: taking penalties, composure, scored of taken
    private static readonly string[] From = { "9 15 17 2 2", "2 15 15 1 1", "8 14 15 0 1", "12 14 14 0 0", "10 12 16 0 0", "18 11 16 0 0", "59 14 12 0 0", "19 11 14 0 0", "16 10 14 0 0", "14 12 12 0 0", "4 9 14 0 0", "6 9 14 0 0", "13 8 15 0 0",
        "5 7 15 0 0", "3 8 14 0 0", "15 9 13 0 0", "44 7 14 0 0", "20 3 11 0 0", "1 4 14 0 0" };

    internal static PenFacts Full()
    {
        var s = MatchShapes.Full(); var f = new PenFacts { Match = s.Match, Known = true, Listed = true }; int k = 0;
        foreach (var m in s.Men)
        {
            var one = new PenMan { M = m.M, Slot = m.Slot, On = m.On, Gone = m.Went }; f.Men.Add(one); if (m.M.Mood == "") { m.M.Mood = k++ % 4 == 3 ? "Motivated" : "Normal"; m.M.MoodLevel = m.M.Mood == "Normal" ? 12 : 16; }
            var p = From.Select(x => x.Split(' ')).FirstOrDefault(x => int.Parse(x[0]) == m.No); one.At = p == null ? new PenSkill { Taking = 7, Calm = 12 } : new PenSkill { Taking = int.Parse(p[1]), Calm = int.Parse(p[2]), Scored = int.Parse(p[3]), Taken = int.Parse(p[4]) };
        }
        foreach (int no in new[] { 9, 2, 8, 18 }) f.Takers.Add(Taker(f.Of(no)));
        f.Rules[0] = f.Rules[1] = false; f.Rules[2] = true; var k2 = PenRule.Keeper(f); k2.V[NowRule.Saves] = 4; f.Of(9).M.V[NowRule.OnGoal] = 6; foreach (var m in f.Men) if (m.No != 9) m.M.V[NowRule.OnGoal] = 0;
        PenRule.Match(f); return f;
    }
    private static PenTaker Taker(PenMan m) => new() { P = m.M.P, Shirt = m.M.Shirt, No = m.No, At = m.At };

    internal static PenFacts Nobody() { var f = Full(); f.Takers.Clear(); f.Quick = true; f.Rules[0] = f.Rules[1] = f.Rules[2] = null; return f; }

    internal static PenFacts Long()
    {
        var s = MatchShapes.Long(); var f = new PenFacts { Match = s.Match, Known = true, Listed = true }; int i = 0;
        foreach (var m in s.Men) f.Men.Add(new PenMan { M = m.M, Slot = m.Slot, On = m.On, Gone = m.Went, At = new PenSkill { Taking = 1 + i % 20, Calm = 20 - i++ % 20, Scored = 11, Taken = 12 } });
        foreach (var m in f.Men.Take(9)) f.Takers.Add(Taker(m)); foreach (var m in f.Men.Skip(14).Take(5)) f.Takers.Add(Taker(m));
        f.Takers.Insert(2, new PenTaker { P = new Named { Name = "Pierre-Emerick Aubameyang", Ref = "x" }, Shirt = "Aubameyang", No = 77, At = new PenSkill { Taking = 17, Calm = 15 } }); f.Men[0].M.Red = true; f.Men[0].On = false; f.Men[0].Gone = true;
        PenRule.Match(f); return f;
    }
}
