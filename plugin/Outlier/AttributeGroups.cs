using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Outlier;

// The attributes of a search in groups (owner 1 Jan 2027, on 0.55.0: "I'd like to be able to say for example, "At least 15 finishing, and
// then any 2/3 of Long shots, First touch and Crossing at 15+""). Rules only, no Unity (AttributeGroupsTests).
//
// FM has one number for all the attributes of a search, "Match 2 / 4", and no groups. So FM is asked for as many as all the groups need
// together: whoever fits the groups has at least that many, and is in FM's answer. Of FM's answer those go who don't fit.
//  * One group that isn't met in full by need: a player who has every "must" and enough in all has enough of that group too. So only the
//    "must" ones are read. With two such groups, one can make up for the other in FM's count: then every attribute is read.
//  * For a player who isn't known well FM has a range (12 - 16). Which end of it FM's search goes by isn't known, but it shows: everybody
//    in FM's answer has enough by FM's own way of counting (Reading).
internal sealed class AttributeGroups
{
    internal enum Way { AtLeast, AtMost, Between, Is, IsNot }
    internal enum End { Low, Middle, High }                       // which part of a range counts
    internal sealed record Rule(string Name, Way How, int Value, int To = 0);

    internal const int Must = 0, MostAny = 3;

    private readonly List<Rule> _rules = new();                   // as FM has them, only those that count (ticked)
    private readonly Dictionary<string, int> _in = new();         // the group of each: Must, or 1, 2, 3
    private readonly int[] _need = new int[MostAny + 1];          // how many of an "any" group
    private int _open = 1;                                        // how many "any" groups can be chosen

    internal IReadOnlyList<Rule> Rules => _rules;
    internal int Any => _open;
    internal int GroupOf(string name) => _in.GetValueOrDefault(name);
    internal IEnumerable<Rule> Of(int group) => _rules.Where(r => GroupOf(r.Name) == group);
    internal int Count(int group) => Of(group).Count();
    internal int Need(int group) => group == Must ? Count(Must) : Math.Clamp(_need[group], Math.Min(1, Count(group)), Count(group));

    // ---- what the user does ----

    // FM's attributes now. New ones are a must, those that are gone are forgotten
    internal void Set(IEnumerable<Rule> rules)
    {
        _rules.Clear();
        foreach (var r in rules) if (_rules.All(x => x.Name != r.Name)) _rules.Add(r);
        foreach (string gone in _in.Keys.Where(k => _rules.All(r => r.Name != k)).ToList()) _in.Remove(gone);
        foreach (var r in _rules) _in.TryAdd(r.Name, Must);
    }

    internal void Put(string name, int group)
    {
        if (!_in.TryGetValue(name, out int was) || group < Must || group > _open || was == group) return;
        int had = group == Must ? 0 : Count(group);
        _in[name] = group;
        if (group != Must && had == 0 && _need[group] == 0) _need[group] = 1;      // the first of it: one of one
    }

    internal void Needs(int group, int n) { if (group > Must && group <= MostAny) _need[group] = Math.Clamp(n, 1, Math.Max(1, Count(group))); }

    // Another "any" group: false when there are as many as there can be, or the last one is still empty
    internal bool More()
    {
        if (_open >= MostAny || Count(_open) == 0) return false;
        _open++;
        return true;
    }

    // FM's own search as it was made without groups: "Match 2 / 4" is any two of the four
    internal void From(IEnumerable<Rule> rules, int match)
    {
        Clear(); Set(rules);
        if (match <= 0 || match >= _rules.Count) return;
        foreach (var r in _rules) _in[r.Name] = 1;
        _need[1] = match;
    }

    internal void Clear() { _rules.Clear(); _in.Clear(); Array.Clear(_need); _open = 1; }

    // ---- what FM is asked for, and what is left to do ----

    // FM's "Match"
    internal int Match => Enumerable.Range(Must, MostAny + 1).Sum(Need);

    private IEnumerable<int> Loose => Enumerable.Range(1, MostAny).Where(g => Need(g) < Count(g));      // those that can be met in more than one way

    // The attributes to read of every player of FM's answer. None: FM's answer is right as it is
    internal IReadOnlyList<Rule> ToRead()
    {
        int loose = Loose.Count();
        if (loose == 0 || loose == 1 && Count(Loose.First()) == _rules.Count) return Array.Empty<Rule>();
        return loose > 1 ? _rules : _rules.Where(r => GroupOf(r.Name) != Loose.First()).ToList();
    }

    internal static bool Meets(Rule r, double low, double high, End end)
    {
        if (double.IsNaN(low) && double.IsNaN(high)) return false;
        if (double.IsNaN(low)) low = high;
        if (double.IsNaN(high)) high = low;
        double v = end switch { End.Low => low, End.High => high, _ => Math.Floor((low + high) / 2) };
        return r.How switch { Way.AtLeast => v >= r.Value, Way.AtMost => v <= r.Value, Way.Between => v >= r.Value && v <= r.To, Way.Is => v == r.Value, _ => v != r.Value };
    }

    // Whether a player of FM's answer fits the groups. value: what FM says of an attribute, its lowest and highest
    internal bool Fits(Func<string, (double Low, double High)> value, End end)
    {
        var read = ToRead();
        if (read.Count == 0) return true;
        bool Has(Rule r) { var (low, high) = value(r.Name); return Meets(r, low, high, end); }
        bool all = read.Count == _rules.Count;                    // else what isn't read follows from FM's count
        for (int g = Must; g <= MostAny; g++)
        {
            if (Count(g) == 0 || !all && Need(g) < Count(g)) continue;
            if (Of(g).Count(Has) < Need(g)) return false;
        }
        return true;
    }

    // Which part of a range FM counts by, from some players of its answer with all their attributes: the strictest by which every one of
    // them has as many as FM was asked for. null: by none, so FM counts in a way that isn't known and nobody may be taken out
    internal End? Reading(IEnumerable<Func<string, (double Low, double High)>> players)
    {
        var some = players.ToList();
        foreach (var end in new[] { End.Low, End.Middle, End.High })
            if (some.All(p => _rules.Count(r => { var (low, high) = p(r.Name); return Meets(r, low, high, end); }) >= Match)) return end;
        return null;
    }

    // ---- in words ----

    private static string Said(Rule r) => r.How switch { Way.AtLeast => $"{r.Value}+", Way.AtMost => $"{r.Value} or less", Way.Between => $"{r.Value} to {r.To}", Way.Is => $"{r.Value}", _ => $"not {r.Value}" };

    // names with one value between them say it once: "Long Shots, First Touch, Crossing 15+"
    private static string List(IReadOnlyList<Rule> of)
    {
        var parts = new List<string>();
        for (int i = 0; i < of.Count;)
        {
            int j = i + 1;
            while (j < of.Count && Said(of[j]) == Said(of[i])) j++;
            parts.Add(string.Join(", ", of.Skip(i).Take(j - i).Select(r => r.Name)) + " " + Said(of[i]));
            i = j;
        }
        return string.Join(", ", parts);
    }

    internal string InWords()
    {
        var parts = new List<string>();
        if (Count(Must) > 0) parts.Add(List(Of(Must).ToList()));
        for (int g = 1; g <= MostAny; g++) if (Count(g) is var n && n > 0) parts.Add((n == 1 || Need(g) == n ? "" : $"any {Need(g)} of ") + List(Of(g).ToList()));
        return string.Join(", and ", parts);
    }

    // ---- kept from one visit to the next ----

    // The search by what FM has of it, in no order: the groups are kept under it, so they are there again when FM loads a saved search
    internal static string Mark(IEnumerable<Rule> rules, int match) => match.ToString(CultureInfo.InvariantCulture) + ";" + string.Join(";", rules.Select(r => $"{r.Name}:{(int)r.How}:{r.Value}:{r.To}").OrderBy(x => x, StringComparer.Ordinal));

    internal string Keep() => _open.ToString(CultureInfo.InvariantCulture) + "|" + string.Join(",", Enumerable.Range(1, MostAny).Select(Need)) + "|" + string.Join(",", _rules.Where(r => GroupOf(r.Name) != Must).Select(r => r.Name + "=" + GroupOf(r.Name)));

    // false: not for these attributes, or not readable. Then it is FM's search as it stands
    internal bool Take(IEnumerable<Rule> rules, int match, string kept)
    {
        var all = rules.ToList(); From(all, match);
        var p = (kept ?? "").Split('|');
        if (p.Length != 3 || !int.TryParse(p[0], out int open) || open < 1 || open > MostAny) return false;
        var need = p[1].Split(',').Select(x => int.TryParse(x, out int n) ? n : -1).ToArray();
        if (need.Length != MostAny || need.Any(n => n < 0)) return false;
        Clear(); Set(all); _open = open;
        foreach (string x in p[2].Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            int at = x.LastIndexOf('=');
            if (at < 1 || !int.TryParse(x[(at + 1)..], out int g) || g < 1 || g > open || !_in.ContainsKey(x[..at])) { From(all, match); return false; }
            _in[x[..at]] = g;
        }
        for (int g = 1; g <= MostAny; g++) _need[g] = need[g - 1];
        if (Match == match) return true;
        From(all, match);
        return false;
    }
}
