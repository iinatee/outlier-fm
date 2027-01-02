using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// How the rules of a search are compared ("Is At Least", "Is Between"), where FM's own word for it is from before a choice (EditSearchCompare).
// FM works that word out as somebody asks for it and nobody had it open, and hands the same one on for as long as anybody has. What is chosen in a
// drop-down goes to the game, and nobody who had it open is told. So what was chosen is kept here, by FM's number of the rule, and counts until the
// rule goes, another search comes, or FM says something that is neither the choice nor anything from before it. No Unity types here (ComparePicksTests).
internal sealed class ComparePicks
{
    private sealed class One { public string Fms, Chosen; public readonly HashSet<string> Before = new(StringComparer.OrdinalIgnoreCase); public bool Opened; }
    private readonly Dictionary<int, One> _all = new();

    internal int Count => _all.Values.Count(o => o.Chosen != null);

    private One Of(int rule) => _all.TryGetValue(rule, out var o) ? o : _all[rule] = new One();

    // Its list of comparisons is open: from now on what FM says of it may be from before
    internal void Opens(int rule, string shown) { var o = Of(rule); o.Opened = true; if (!string.IsNullOrEmpty(shown)) o.Before.Add(shown); }

    // True: another than what counted so far
    internal bool Chose(int rule, string words)
    {
        if (string.IsNullOrEmpty(words)) return false;
        var o = Of(rule); o.Opened = true;
        if (o.Chosen != null) o.Before.Add(o.Chosen);
        if (o.Fms != null) o.Before.Add(o.Fms);
        bool other = !Same(o.Chosen ?? o.Fms, words); o.Chosen = words;
        return other;
    }

    // What FM says to an ask. True: a choice doesn't count any more, as this is news
    internal bool Said(int rule, string words)
    {
        if (string.IsNullOrEmpty(words)) return false;
        var o = Of(rule); o.Fms = words;
        if (o.Chosen == null || Same(o.Chosen, words) || o.Before.Contains(words)) return false;
        o.Chosen = null; o.Before.Clear(); o.Opened = false; return true;
    }

    internal string Chosen(int rule) => _all.TryGetValue(rule, out var o) ? o.Chosen : null;
    internal void Undo(int rule) { if (_all.TryGetValue(rule, out var o)) o.Chosen = null; }
    internal void Clear() => _all.Clear();
    // Those that aren't in the search any more: the next one added may have their number
    internal void Keep(ICollection<int> rules) { foreach (int gone in _all.Keys.Where(k => !rules.Contains(k)).ToList()) _all.Remove(gone); }

    // What its box should say. two: whether its row has two values, which FM does tell at once; null: not known yet. between: FM's words for a comparison
    // with two values. null: nothing better is known than what stands there
    internal string Want(int rule, bool? two, string between)
    {
        var o = _all.GetValueOrDefault(rule);
        if (o?.Chosen != null && Fits(o.Chosen, two, between)) return o.Chosen;
        if (o is { Opened: false, Fms: not null } && Fits(o.Fms, two, between)) return o.Fms;
        return two == true && between != null ? between : null;
    }

    internal static bool Fits(string words, bool? two, string between) => two == null || between == null || Same(words, between) == two;
    internal static bool Same(string a, string b) => string.Equals(a?.Trim(), b?.Trim(), StringComparison.OrdinalIgnoreCase);
}
