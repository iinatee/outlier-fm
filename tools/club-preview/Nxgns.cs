using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// FM's NXGN message as the page has it (NxgnPlan), with players made up here
internal static class Nxgns
{
    private static readonly string[] First = { "Ibou", "Yusuf", "Nojus", "Jorgen", "Domenico", "Jean-Yves", "Angus", "Faisal", "Francis", "Eric", "Janek", "Juan Daniel" };
    private static readonly string[] Last = { "Diarra", "Aktas", "Kazlauskas", "Olsen", "Vezzani", "Regnault", "Wilson", "Al-Shammari", "Gordillo", "Christodoulopoulos", "Recht", "Serrato Gutierrez", "Mitchell" };
    private static readonly string[] Clubs = { "Wolfsburg", "PSV Eindhoven", "Man Utd", "Stuttgart", "Barcelona Atletic", "Lens", "Chelsea", "Al-Nassr (KSA)", "Real Madrid C", "Dinamo Zagreb", "Darmstadt 98", "Borussia Monchengladbach" };
    private static readonly (string, int)[] Places = { ("GK", 1), ("D (C)", 16), ("D/WB (L)", 8), ("DM", 128), ("M (C)", 1024), ("AM (R)", 2048), ("AM (C)", 8192), ("ST (C)", 16384) };
    internal static NxgnFacts Facts(int n = 50, bool known = true, NxgnList state = NxgnList.No, bool all = false)
    {
        var f = new NxgnFacts { List = "NXGN 2037", Known = known, Records = known ? "x" : null, State = state };
        for (int i = 0; i < n; i++)
        {
            bool us = i is 0 or 1 or 3 or 4 or 9 or 12 or 13 or 14 or 17 or 21 or 31 or 34 or 35 or 41 or 46; var (pos, mask) = Places[i * 5 % 8]; string name = First[i % 12] + " " + Last[i * 7 % 13];
            f.Men.Add(new NxgnMan { Rank = i + 1, P = new Named(name) { Ref = "player" }, Club = new Named(Clubs[i * 5 % 12]) { Ref = "club" }, Nation = new Named("Senegal") { Kind = 3, Ref = "nation" }, Pos = pos, Mask = mask,
                Age = 17 + i % 3, Value = i % 4 == 1 ? "Not for sale" : "\u00a328M \u2013 \u00a342M", Ours = known ? us : null, Away = us, Scouted = known && !us && (all || i % 6 == 2), Listed = known && !us && (state == NxgnList.Done || i % 9 == 5), Ref = "x" });
        }
        f.Count = NxgnRule.ToScout(f).Count; return f;
    }
    internal static IEnumerable<(string, Bx)> Pages()
    {
        yield return ("nxgn-219", NxgnPlan.Build(Facts(), 1539, 731));
        yield return ("nxgn-done", NxgnPlan.Build(Facts(state: NxgnList.Done, all: true), 1539, 731));
        yield return ("nxgn-early", NxgnPlan.Build(Facts(known: false), 1539, 731));
        yield return ("nxgn-169", NxgnPlan.Build(Facts(), 1040, 731));
        yield return ("nxgn-small", NxgnPlan.Build(Facts(), 700, 600));
        yield return ("nxgn-few", NxgnPlan.Build(Facts(10), 1539, 731));
    }
}
