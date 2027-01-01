using System;
using System.Linq;

namespace Outlier;

// What a press on Find Players changes (FindPlan.cs draws it). FM's own buttons do what they do; the leagues are RecruitStore's, and
// what goes beyond the page is said back to whoever asked (RecruitPages). No Unity or FM types.
internal static class FindPress
{
    // Keep: what is chosen is to be written down; Turned: who was turned down; League, Quick: of the leagues read, for the store
    [Flags] internal enum Did { None = 0, Changed = 1, Keep = 2, Turned = 4, League = 8, Quick = 16 }

    internal static Did Do(RecruitView v, string verb, string of)
    {
        var q = v.Find; const Did kept = Did.Changed | Did.Keep; int n = int.TryParse(of, out int i) ? i : -1;
        switch (verb)
        {
            case "tab": if (of is not ("find" or "compare" or "scouts") || q.Tab == of) return Did.None; q.Tab = of; q.Open = ""; v.Pick.Open = false; return Did.Changed;
            case "pos": if (v.Pos == of && q.Open == "") return Did.None; v.Pos = of; v.Sel = ""; q.Open = ""; return Did.Changed;
            case "sel": if (v.Sel == of) return Did.None; v.Sel = of; return Did.Changed;
            case "sort": if (q.Sort == of) return Did.None; q.Sort = of; return Did.Changed;
            case "open": if (q.Open == of) { if (of == "") return Did.None; q.Open = ""; } else q.Open = of; v.Pick.Open = false; return Did.Changed;
            case "want": if (n is < 0 or > 2) return Did.None; q.Want = (Want)n; q.W = FindRule.Weights(q.Want); return kept;
            case "weigh":
                if (of == "") { q.W = FindRule.Weights(q.Want); return kept; } if (n < 0 || n >= q.W.Length) return Did.None;
                q.W = q.W.ToArray(); q.W[n] = (q.W[n] + 1) % 4; if (q.W.Sum() == 0) q.W[n] = 1; return kept;      // something has to count
            case "src": if (n is not (1 or 2 or 4 or 8)) return Did.None; q.From ^= (Src)n; return kept;
            case "cut": if (n is not (1 or 2 or 4 or 8 or 16)) return Did.None; q.Cuts ^= (Cut)n; return kept;
            case "way": if (n is < 0 or > 2) return Did.None; q.Way = (DealWay)n; q.Open = ""; return kept;
            case "role":
            {
                int c = of.IndexOf(':'); if (c < 0 || !long.TryParse(of.Substring(c + 1), out long mask) || v.Pos == "") return Did.None; q.Roles.TryGetValue(v.Pos, out var r);
                q.Roles[v.Pos] = of.Substring(0, c) == "in" ? (mask, r.Out) : (r.In, mask); q.Open = ""; return Did.Changed;
            }
            case "with": if (q.With.Remove(of)) return Did.Changed; if (q.With.Count >= FindRule.MostWith || of == "") return Did.None; if (q.With.Count == 0) q.Mine = 0; q.With.Add(of); return Did.Changed;
            case "mine": q.Mine++; return Did.Changed;
            case "settle": return q.Settled.Add(of) ? Did.Changed : Did.None;
            case "no":
                if (of == "") return Did.None; if (q.Fms.Remove(of)) { q.Back.Add(of); q.Turned.Remove(of); return Did.Changed | Did.Turned; } if (q.Turned.Remove(of)) return Did.Changed | Did.Turned;
                // the next one in the list takes the place
                if (v.Sel == of && (q.Cuts & Cut.Turned) != 0) { int at = q.Order.IndexOf(of); v.Sel = at >= 0 && at + 1 < q.Order.Count ? q.Order[at + 1] : ""; }
                q.Turned.Add(of); q.With.Remove(of); return Did.Changed | Did.Turned;
            case "league": return Did.Changed | Did.League; case "quick": return Did.Changed | Did.Quick;
        }
        return Did.None;
    }
}
