using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// Which line of FM's menu of a player is which, in any language (MatchNowBar.cs). FM's own numbers for them: 4 and 5 his roles, 6 his instructions, 7 the change, 8 the
// shouts, 9 the tweaks. The lines with a list of their own come without a number
internal static class MatchTellRule
{
    internal const int RoleWith = 4, RoleWithout = 5, Instructions = 6, Off = 7, Shout = 8, Tweak = 9;

// What shows that FM took a shout or a tweak: an answer that is another one than before the press, or a shout of that name where there was no answer before. null: nothing
    internal static string Proof(string what, string pick, IReadOnlyDictionary<string, string> was, IReadOnlyDictionary<string, string> now)
    {
        foreach (var (k, v) in now)
            if (was != null && was.TryGetValue(k, out string before)) { if (before != v) return $"{k} went from {(before == "" ? "nothing" : before)} to {(v == "" ? "nothing" : v)}"; }
            else if (what == "shout" && pick != "" && k.EndsWith(".Title", StringComparison.Ordinal) && v.Equals(pick, StringComparison.OrdinalIgnoreCase)) return $"{k} is {v}";
        return null;
    }

    internal static int[] Kinds(int[] types, Func<int, List<string>> under, List<string> bench)
    {
        var t = (int[])types.Clone(); int at = Array.IndexOf(t, Instructions); if (at < 0) return t;
        int first = at; while (first > 0 && t[first - 1] == 0) first--;
        if (at - first is 1 or 2) { t[first] = RoleWith; if (at - first == 2) t[at - 1] = RoleWithout; }
        var after = Enumerable.Range(at + 1, t.Length - at - 1).Where(i => t[i] == 0).ToList(); if (after.Count == 0) return t;
        int off = after.FindIndex(i => { var l = under(i); return bench.Any(b => l.Any(x => Is(x, b))); }); if (off < 0 && after.Count == 3) off = 2;
        if (off >= 0) { if (t.Contains(Off)) return t; t[after[off]] = Off; after.RemoveAt(off); }
        if (after.Count == 2) { t[after[0]] = Shout; t[after[1]] = Tweak; }
        return t;
    }

    // Where what was picked stands in the list as it is now: where it stood, else the only one of that name. full: the whole name of a man, FM may write that one
    internal static int Found(List<string> names, int at, string pick, string full = null)
    {
        if (full == null) return at >= 0 && at < names.Count && names[at] == pick ? at : names.Count(x => x == pick) == 1 ? names.IndexOf(pick) : -1;
        foreach (string who in new[] { full, pick }) if (!string.IsNullOrEmpty(who)) { var l = Enumerable.Range(0, names.Count).Where(i => Is(names[i], who)).ToList(); if (l.Count == 1) return l[0]; }
        return -1;
    }

    // Who comes on for whom, by the numbers: the eleven on the pitch, FM's squad bar as it was with those in it, and as it is with a change waiting. He who comes on stands in the
    // place of the one who goes; where that can't be told the first who goes is paired with the first who comes. The bar may go on with the bench after the eleven
    internal static List<(int Off, int On)> Coming(IReadOnlyList<int> eleven, IReadOnlyList<int> was, IReadOnlyList<int> bar)
    {
        var l = new List<(int, int)>(); var first = bar.Take(eleven.Count).ToList(); var off = eleven.Where(n => !first.Contains(n)).ToList(); var on = first.Where(n => !eleven.Contains(n)).ToList(); if (off.Count == 0 || off.Count != on.Count || off.Count > 5) return l;
        foreach (int o in off.ToList()) { int at = -1; for (int i = 0; i < was.Count && at < 0; i++) if (was[i] == o) at = i; if (at < 0 || at >= first.Count || !on.Contains(first[at])) continue; l.Add((o, first[at])); off.Remove(o); on.Remove(first[at]); }
        for (int i = 0; i < off.Count; i++) l.Add((off[i], on[i])); return l;
    }

    // "Number 9, J. Silva (ST)" names Silva; "Silvano" doesn't
    private static bool Is(string line, string who)
    {
        for (int i = line.IndexOf(who, StringComparison.OrdinalIgnoreCase); i >= 0; i = line.IndexOf(who, i + 1, StringComparison.OrdinalIgnoreCase)) if ((i == 0 || !char.IsLetter(line[i - 1])) && (i + who.Length == line.Length || !char.IsLetter(line[i + who.Length]))) return true;
        return false;
    }
}
