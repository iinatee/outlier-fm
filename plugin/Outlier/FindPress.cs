using System;
using System.Globalization;
using System.Linq;

namespace Outlier;

// What a press on Find Players changes (FindPlan.cs draws it). FM's own buttons do what they do; the leagues are RecruitStore's, and
// what goes beyond the page is said back to whoever asked (RecruitPages). No Unity or FM types.
internal static class FindPress
{
    // Keep: what is chosen is to be written down; Turned: who was turned down, or decided on; League, Quick: of the leagues read, for the store;
    // Ruled, Undone, Off: something was decided, or taken back, or somebody is off the shortlist or without a scout (ReportRule); Cols: the columns are to be written down
    [Flags] internal enum Did { None = 0, Changed = 1, Keep = 2, Turned = 4, League = 8, Quick = 16, Ruled = 32, Undone = 64, Cols = 128, Off = 256 }

    internal static Did Do(RecruitView v, string verb, string of, Recruiting f = null)
    {
        var q = v.Find; const Did kept = Did.Changed | Did.Keep; int n = int.TryParse(of, out int i) ? i : -1;
        switch (verb)
        {
            case "tab": if (of is not ("find" or "compare") || q.Tab == of) return Did.None; q.Tab = of; q.Open = ""; v.Pick.Open = false; return Did.Changed;
            // a place of the team; "": back to all of them. Another place than the one before begins without that search's limits
            case "pos":
                if (v.Pos == of && q.Tab == "find" && q.Open == "") return Did.None; v.Pos = of; q.Tab = "find"; q.Open = ""; v.Pick.Open = false; if (of == "" || q.Last == of) return Did.Changed;
                q.Last = of; v.Sel = ""; q.Fresh(); q.Marks.Clear(); return Did.Changed;
            case "sel": q.Auto = ""; if (v.Sel == of) return Did.None; v.Sel = of; return Did.Changed;
            case "sort": (q.Sort, q.Turn) = ReportPress.Sorted(q.Sort, q.Turn, of); return Did.Changed;
            case "hide": v.Cols.Side(FindPlan.OfFind); v.Pick.Open = false; return Did.Changed | Did.Cols;      // who was pressed, beside the list: put away, or back
            case "open": if (q.Open == of) { if (of == "") return Did.None; q.Open = ""; } else q.Open = of; v.Pick.Open = false; return Did.Changed;
            case "want": if (n is < 0 or > 2) return Did.None; q.Want = (Want)n; q.W = FindRule.Weights(q.Want); q.Open = ""; return kept;
            case "show": if (n is < 0 or > 3 || q.Show == n) return Did.None; q.Show = n; v.Sel = ""; q.Marks.None(); v.Pick.Open = false; return Did.Changed;
            // the fee: "" the whole budget, 0 none at all, any whatever it is. Choosing one means that it counts
            case "most": q.Open = ""; if (of == "any") { q.Most = double.NaN; q.Cuts &= ~Cut.Price; return Did.Changed; } if (of == "") q.Most = double.NaN; else if (double.TryParse(of, NumberStyles.Float, CultureInfo.InvariantCulture, out double most) && most >= 0) q.Most = most; else return Did.Changed; q.Cuts |= Cut.Price; return Did.Changed;
            case "fresh": q.Most = double.NaN; q.Age = 0; q.From = Src.All; q.Cuts |= Cut.Price; q.Open = ""; return kept;
            case "age": if (Array.IndexOf(FindRule.Ages, n) < 0) return Did.None; q.Age = n; q.Open = ""; return Did.Changed;
            case "src": if (n is not (1 or 2 or 4 or 8)) return Did.None; q.From ^= (Src)n; return kept;
            case "cut": if (n is not (1 or 2 or 4 or 8 or 16)) return Did.None; q.Cuts ^= (Cut)n; return kept;
            case "role":
            {
                int c = of.IndexOf(':'); if (c < 0 || !long.TryParse(of.Substring(c + 1), out long mask) || v.Pos == "") return Did.None; q.Roles.TryGetValue(v.Pos, out var r);
                q.Roles[v.Pos] = of.Substring(0, c) == "in" ? (mask, r.Out) : (r.In, mask); q.Open = ""; return Did.Changed;
            }
            case "with": if (q.With.Remove(of)) return Did.Changed; if (q.With.Count >= FindRule.MostWith || of == "") return Did.None; if (q.With.Count == 0) q.Mine = 0; q.With.Add(of); return Did.Changed;
            case "mine": q.Mine++; return Did.Changed;
            // the list's row: who was pressed stands beside the list
            case "mark": case "add": case "upto": case "addto":
            {
                bool other = ReportRule.Mark(q.Marks, verb, of), show = q.Marks.On.Contains(of) && v.Sel != of; if (show) { q.Auto = ""; v.Sel = of; } return other || show ? Did.Changed : Did.None;
            }
            // those selected, in Compare, in the place of whoever was there
            case "cmp": if (q.Marks.On.Count is 0 or > FindRule.MostWith) return Did.None; q.With.Clear(); q.With.AddRange(q.Marks.On); q.Mine = 0; q.Tab = "compare"; q.Open = ""; return Did.Changed;
            case "tick": case "tickall": case "into": case "rule": case "undo": case "off":
            {
                var gone = verb == "rule" && of.StartsWith("n:", StringComparison.Ordinal) ? of.Substring(2) == "*" ? q.Marks.On.ToList() : new() { of.Substring(2) } : null;
                if (verb == "into") q.Open = ""; var did = ReportPress.Common(f, q, q.Marks, verb, of, out string back); if (did == Did.None) return verb == "into" ? Did.Changed : did;
                if (gone != null && gone.Contains(v.Sel) && (q.Cuts & Cut.Turned) != 0) v.Sel = ReportRule.Next(q.Marks.Seen, gone, v.Sel); return did;
            }
            case "no":
                if (of == "") return Did.None; if (q.No(of)) { q.Fms.Remove(of); q.Turned.Remove(of); q.Back.Add(of); return Did.Changed | Did.Turned; }
                // the next one in the list takes the place
                if (v.Sel == of && (q.Cuts & Cut.Turned) != 0) { q.Auto = ""; v.Sel = ReportRule.Next(q.Marks.Seen, new[] { of }); }
                q.Turned.Add(of); q.With.Remove(of); return Did.Changed | Did.Turned;
            case "league": return Did.Changed | Did.League; case "quick": return Did.Changed | Did.Quick;
        }
        return Did.None;
    }
}
