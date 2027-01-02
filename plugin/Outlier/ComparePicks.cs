using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// How the rules of a search are compared ("Is At Least", "Is Between"), where FM's own word for it is from before a choice (EditSearchCompare).
// FM works that word out as somebody asks for it and nobody had it open, and hands the same one on for as long as anybody has. What is chosen in a
// drop-down goes to the game, and nobody who had it open is told. So what was chosen is kept here, by FM's number of the rule, and counts until the
// rule goes, another search comes, or FM says something that is neither the choice nor anything from before it. No Unity types here (ComparePicksTests).
// FM's box falls back to the first line of its list when that is filled, and writes that down for everybody: "Is At Least" (the runs of 0.58.3 to 0.59.0:
// a new "Wage" is "Is At Most", and became that as its list was opened, as another condition changed, and with the page opened again; of one that was
// "Is Between", with both its values, FM said it too). So that word alone never takes the place of another one.
internal sealed class ComparePicks
{
    private sealed class One { public string Fms, Chosen, Was; public int? Op; public readonly HashSet<string> Before = new(StringComparer.OrdinalIgnoreCase); public bool Opened; }
    private readonly Dictionary<int, One> _all = new();
    private readonly HashSet<string> _firsts = new(StringComparer.OrdinalIgnoreCase);          // what stands first in a list of FM's
    private readonly Dictionary<int, string> _ids = new();              // FM's number of each comparison: two words for one, and it says nothing

    internal bool Loaded;                                        // another search was taken: for a moment FM's words may be the old one's, so its last one counts
    internal int Count => _all.Values.Count(o => o.Chosen != null);

    private One Of(int rule) => _all.TryGetValue(rule, out var o) ? o : _all[rule] = new One();

    // The lines of a list of FM's, in its order
    internal void Lines(IReadOnlyList<string> all) { if (all.Count > 0 && !string.IsNullOrEmpty(all[0])) _firsts.Add(all[0].Trim()); }
    private bool First(string words) => AttributeGroups.HowOf(words) == AttributeGroups.Way.AtLeast || _firsts.Contains(words.Trim());

    // Its list of comparisons is open: from now on what FM says of it may be from before
    internal void Opens(int rule, string shown) { var o = Of(rule); o.Opened = true; if (!string.IsNullOrEmpty(shown)) o.Before.Add(shown); }

    // And shut, without a line of it taken: FM brings its lists for one that is
    internal void Shut(int rule) { if (_all.TryGetValue(rule, out var o)) o.Opened = false; }

    // What it was as the page was shut with "Apply", for when FM opens it again
    internal void Was(int rule, string words) { if (!string.IsNullOrEmpty(words)) Of(rule).Was = words; }

    // True: another than what counted so far
    internal bool Chose(int rule, string words)
    {
        if (string.IsNullOrEmpty(words)) return false;
        var o = Of(rule); o.Opened = true;
        if (o.Chosen != null) o.Before.Add(o.Chosen);
        if (o.Fms != null) o.Before.Add(o.Fms);
        bool other = !Same(o.Chosen ?? o.Fms, words); o.Chosen = words; o.Op = null;
        return other;
    }

    // What FM says to an ask. True: a choice doesn't count any more, as this is news
    internal bool Said(int rule, string words)
    {
        if (string.IsNullOrEmpty(words)) return false;
        var o = Of(rule); bool first = First(words);
        if (Loaded || !first || (o.Fms ?? o.Was) is not { } had || Same(had, words)) o.Fms = words; else o.Fms = had;
        if (o.Chosen == null || Same(o.Chosen, words) || first || o.Before.Contains(words)) return false;
        o.Chosen = null; o.Before.Clear(); o.Opened = false; return true;
    }

    internal string Chosen(int rule) => _all.TryGetValue(rule, out var o) ? o.Chosen : null;
    internal string Kept(int rule) => _all.TryGetValue(rule, out var o) ? o.Fms : null;      // FM's word that counts
    internal void Undo(int rule) { if (_all.TryGetValue(rule, out var o)) o.Chosen = null; }
    internal void Clear() => _all.Clear();
    // Those that aren't in the search any more: the next one added may have their number
    internal void Keep(ICollection<int> rules) { foreach (int gone in _all.Keys.Where(k => !rules.Contains(k)).ToList()) _all.Remove(gone); }

    // ---- FM's own number for it ("Operator"), which nothing on the page shows and no box of FM's writes ----

    // The number of a comparison, as FM has it beside the words
    internal void Id(string words, int id) { if (string.IsNullOrEmpty(words)) return; if (!_ids.TryGetValue(id, out string had)) _ids[id] = words.Trim(); else if (had != null && !Same(had, words)) _ids[id] = null; _proven = null; }
    internal int? IdOf(string words) { foreach (var (id, s) in _ids) if (Same(s, words)) return id; return null; }
    // settled: asked when nothing had been chosen for a while. Before that the game may not have done it yet
    internal void Op(int rule, int? op, bool settled) { if (op == null) return; var o = Of(rule); if (o.Chosen != null && !settled) return; o.Op = op; _proven = null; }
    private string ByOp(One o) => o.Op is { } n ? _ids.GetValueOrDefault(n) : null;

    // Whether that number is the one of the comparison isn't known from FM's names. It is once it was right for two that differ, and never wrong for one that was chosen
    internal bool Proven => _proven ??= Judge();
    private bool? _proven; private bool _sure, _against;
    private bool Judge()
    {
        if (_against) return false;
        var right = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var o in _all.Values)
            if (ByOp(o) is { } s) { if (Same(s, o.Chosen ?? o.Fms)) right.Add(s); else if (o.Chosen != null) { _against = true; return false; } }
        return _sure |= right.Count > 1;
    }
    internal string Numbered(int rule) => Proven && _all.TryGetValue(rule, out var o) ? ByOp(o) : null;

    // What its box should say. open: its list is open and nothing in it has been pressed. two: whether its row has two values, which FM does tell at
    // once; null: not known yet. between: FM's words for a comparison with two values. null: nothing better is known than what stands there
    internal string Want(int rule, bool? two, string between, bool open = false)
    {
        var o = _all.GetValueOrDefault(rule);
        if (Numbered(rule) is { } op && Fits(op, two, between)) return op;
        if (o?.Chosen != null && Fits(o.Chosen, two, between)) return o.Chosen;
        if (o?.Fms != null && (open || !o.Opened) && Fits(o.Fms, two, between)) return o.Fms;
        return two == true && between != null ? between : null;
    }

    internal static bool Fits(string words, bool? two, string between) => two == null || between == null || Same(words, between) == two;
    internal static bool Same(string a, string b) => string.Equals(a?.Trim(), b?.Trim(), StringComparison.OrdinalIgnoreCase);
}
