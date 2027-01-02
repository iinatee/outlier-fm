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
    internal enum Way { AtLeast, AtMost, Between, Is, IsNot, Unknown }
    internal enum End { Low, Middle, High }                       // which part of a range counts
    internal sealed record Rule(string Name, Way How, int Value, int To = 0, bool On = true);      // On: its box is ticked, else it stands in its group and doesn't count
    internal sealed record Says(string Name, Way? How, int? Value, int? To, bool? On);             // what FM says of one, null: nothing

    internal const int Must = 0, MostAny = 3;

    private readonly List<Rule> _rules = new();                   // as FM has them
    private readonly Dictionary<string, int> _in = new();         // the group of each: Must, or 1, 2, 3
    private readonly int[] _need = new int[MostAny + 1];          // how many of an "any" group
    private int _open = 1;                                        // how many "any" groups can be chosen

    internal IReadOnlyList<Rule> Rules => _rules;
    internal int Any => _open;
    internal int GroupOf(string name) => _in.GetValueOrDefault(name);
    internal IEnumerable<Rule> Rows(int group) => _rules.Where(r => GroupOf(r.Name) == group);
    internal IEnumerable<Rule> Of(int group) => Rows(group).Where(r => r.On);
    private List<Rule> Live => _rules.Where(r => r.On).ToList();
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

    // Another "any" group: not when there are as many as there can be, or the last one is still empty
    internal bool CanMore => _open < MostAny && Rows(_open).Any();
    internal bool More() { if (!CanMore) return false; _open++; return true; }

    // An empty group away again, those after it move up
    internal bool Close(int group)
    {
        if (group <= Must || group > _open || _open == 1 || Rows(group).Any()) return false;
        foreach (string n in _in.Keys.ToList()) if (_in[n] > group) _in[n]--;
        for (int g = group; g < MostAny; g++) _need[g] = _need[g + 1];
        _need[MostAny] = 0; _open--;
        return true;
    }

    // What stands below each other: a heading (Row -1) and the rows of each group, by their places in FM's list. An empty group has a
    // heading once there are more than one, to be seen at all
    internal List<(int Group, int Row)> Order() => Order(_rules.Select(r => GroupOf(r.Name)).ToArray(), _open);

    internal static List<(int Group, int Row)> Order(int[] groups, int open)
    {
        var all = new List<(int, int)>();
        for (int g = Must; g <= open && groups.Length > 0; g++)
        {
            if (!groups.Contains(g) && (g == Must || open == 1)) continue;
            all.Add((g, -1));
            for (int i = 0; i < groups.Length; i++) if (groups[i] == g) all.Add((g, i));
        }
        return all;
    }

    // FM's own search as it was made without groups: "Match 2 / 4" is any two of the four
    internal void From(IEnumerable<Rule> rules, int match)
    {
        Clear(); Set(rules);
        if (match <= 0 || match >= Live.Count) return;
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
        var live = Live;
        if (loose == 0 || loose == 1 && Count(Loose.First()) == live.Count) return Array.Empty<Rule>();
        return loose > 1 ? live : live.Where(r => GroupOf(r.Name) != Loose.First()).ToList();
    }

    internal static bool Meets(Rule r, double low, double high, End end)
    {
        if (double.IsNaN(low) && double.IsNaN(high)) return false;
        if (double.IsNaN(low)) low = high;
        if (double.IsNaN(high)) high = low;
        double v = end switch { End.Low => low, End.High => high, _ => Math.Floor((low + high) / 2) };
        return r.How switch { Way.AtLeast => v >= r.Value, Way.AtMost => v <= r.Value, Way.Between => v >= r.Value && v <= r.To, Way.Is => v == r.Value, Way.IsNot => v != r.Value, _ => false };
    }

    // Of a range its lowest is asked for first (its highest for "at most"), and the other end only if that leaves it open
    internal static bool LowFirst(Rule r) => r.How != Way.AtMost;
    internal static bool Enough(Rule r, double first) => r.How switch { Way.AtLeast => first >= r.Value, Way.AtMost => first <= r.Value, _ => false };

    // Whether a player of FM's answer fits the groups, for many of them: what is asked of each is worked out once. What a player has comes
    // as the lowest and the highest of each attribute, in the places at says
    internal sealed class Test
    {
        private readonly (Rule Of, int At, int In)[] _all; private readonly int[] _need = new int[MostAny + 1];
        private readonly (Rule Of, int At)[] _live; private readonly int _match;
        // at: where a name stands, -1 for one that can't be read: FM found the player, so it counts as met
        internal Test(AttributeGroups g, Func<string, int> at)
        {
            _live = g.Live.Select(r => (r, at(r.Name))).ToArray(); _match = g.Match;
            var read = g.ToRead(); bool all = read.Count == g.Live.Count;      // else what isn't read follows from FM's count
            _all = read.Select(r => (r, at(r.Name), g.GroupOf(r.Name))).ToArray();
            for (int i = Must; i <= MostAny && read.Count > 0; i++) _need[i] = all || g.Need(i) == g.Count(i) ? g.Need(i) : 0;
        }

        internal bool Fits(double[] low, double[] high, End end)
        {
            Span<int> has = stackalloc int[MostAny + 1]; has.Clear();
            foreach (var (r, at, g) in _all) if (at < 0 || Meets(r, low[at], high[at], end)) has[g]++;
            for (int g = Must; g <= MostAny; g++) if (has[g] < _need[g]) return false;
            return true;
        }

        // All of his read, he hasn't as many as FM was asked for, whichever part of a range counts: he isn't of FM's answer to this search, or
        // what was read isn't what FM goes by
        internal bool Against(double[] low, double[] high)
        {
            int has = 0;
            foreach (var (r, at) in _live) if (at < 0 || Meets(r, low[at], high[at], End.Low) || Meets(r, low[at], high[at], End.Middle) || Meets(r, low[at], high[at], End.High)) has++;
            return has < _match;
        }

        // The same whichever part of a range counts; null: it depends on that
        internal bool? Sure(double[] low, double[] high)
        {
            bool is_ = Fits(low, high, End.Low);
            return is_ == Fits(low, high, End.High) && is_ == Fits(low, high, End.Middle) ? is_ : null;
        }
    }

    // value: what FM says of an attribute, its lowest and highest
    internal bool Fits(Func<string, (double Low, double High)> value, End end)
    {
        var read = ToRead().Select(r => r.Name).ToList(); var has = read.Select(value).ToList();
        return new Test(this, name => read.IndexOf(name)).Fits(has.Select(x => x.Low).ToArray(), has.Select(x => x.High).ToArray(), end);
    }

    // Which part of a range FM counts by, from some players of its answer with all their attributes: the strictest by which every one of
    // them has as many as FM was asked for. null: by none, so FM counts in a way that isn't known and nobody may be taken out
    internal End? Reading(IEnumerable<Func<string, (double Low, double High)>> players)
    {
        if (Live.Any(r => r.How == Way.Unknown)) return null;
        var some = players.ToList();
        bool Has(Rule r, Func<string, (double Low, double High)> p, End end) { var (low, high) = p(r.Name); return Meets(r, low, high, end); }
        foreach (var end in new[] { End.Low, End.Middle, End.High })
            if (some.All(p => _rules.Count(r => r.On && Has(r, p, end)) >= Match)) return end;
        return null;
    }

    // ---- in words ----

    private static string Said(Rule r) => r.How switch { Way.AtLeast => $"{r.Value}+", Way.AtMost => $"{r.Value} or less", Way.Between => $"{r.Value} to {r.To}", Way.Is => $"{r.Value}", Way.IsNot => $"not {r.Value}", _ => $"({r.Value})" };

    // names with one value between them say it once: "Long Shots, First Touch, Crossing 15+"
    private static string List(IReadOnlyList<Rule> of, Func<string, string> name)
    {
        var parts = new List<string>();
        for (int i = 0; i < of.Count;)
        {
            int j = i + 1;
            while (j < of.Count && Said(of[j]) == Said(of[i])) j++;
            parts.Add(string.Join(", ", of.Skip(i).Take(j - i).Select(r => name(r.Name))) + " " + Said(of[i]));
            i = j;
        }
        return string.Join(", ", parts);
    }

    // name: how a name is written
    internal string InWords(Func<string, string> name = null)
    {
        name ??= n => n;
        var parts = new List<string>();
        if (Count(Must) > 0) parts.Add(List(Of(Must).ToList(), name));
        for (int g = 1; g <= MostAny; g++) if (Count(g) is var n && n > 0) parts.Add((n == 1 || Need(g) == n ? "" : $"any {Need(g)} of ") + List(Of(g).ToList(), name));
        return string.Join(", and ", parts);
    }

    // ---- kept from one visit to the next ----

    // nothing that FM's own "Match 2 / 4" doesn't say
    internal bool Plain => _open == 1 && (!Rows(1).Any() || !Rows(Must).Any());

    // All of it in a line: FM's search as it stands, and the groups. A search is known again by what FM has of it, so its groups are there
    // when the page opens again, after FM was started anew, and when a saved search is loaded
    internal string Keep() => string.Join("|", new[] { Said(Match), Said(_open), string.Join(",", Enumerable.Range(1, MostAny).Select(g => Said(Need(g)))),
        string.Join(";", _rules.Select(r => $"{r.Name}:{(int)r.How}:{r.Value}:{r.To}:{(r.On ? 1 : 0)}:{GroupOf(r.Name)}")) });
    private static string Said(int n) => n.ToString(CultureInfo.InvariantCulture);

    // null: not a line of ours
    internal static AttributeGroups Read(string line)
    {
        var p = (line ?? "").Split('|');
        if (p.Length != 4 || !int.TryParse(p[0], out int match) || !int.TryParse(p[1], out int open) || open < 1 || open > MostAny) return null;
        var need = p[2].Split(',').Select(x => int.TryParse(x, out int n) ? n : -1).ToArray();
        if (need.Length != MostAny || need.Any(n => n < 0)) return null;
        var g = new AttributeGroups(); var rules = new List<Rule>(); var at = new List<int>();
        foreach (string x in p[3].Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var f = x.Split(':'); var n = f.Skip(1).Select(y => int.TryParse(y, out int k) ? k : -1).ToArray();
            if (n.Length != 5 || n.Any(k => k < 0) || n[0] > (int)Way.Unknown || n[4] > open || f[0] == "") return null;
            rules.Add(new Rule(f[0], (Way)n[0], n[1], n[2], n[3] != 0)); at.Add(n[4]);
        }
        g.Set(rules); g._open = open;
        if (g._rules.Count != rules.Count || rules.Count == 0) return null;
        for (int i = 0; i < rules.Count; i++) g._in[rules[i].Name] = at[i];
        for (int k = 1; k <= MostAny; k++) g._need[k] = need[k - 1];
        return g.Match == match ? g : null;
    }

    // Whether FM's search is the one these groups were made for. What FM hasn't said is no reason against it
    internal bool Same(IReadOnlyList<Says> fm, int? match)
    {
        if (fm.Count != _rules.Count || match is { } m && m != Match) return false;
        foreach (var r in _rules)
        {
            var s = fm.FirstOrDefault(x => x.Name == r.Name);
            if (s == null || s.On is { } on && on != r.On || s.Value is { } v && v != r.Value || s.How is { } how && how != Way.Unknown && r.How != Way.Unknown && how != r.How || r.How == Way.Between && s.To is { } to && to != r.To) return false;
        }
        return true;
    }

    // ---- FM's words ----

    // What FM's comparison says. English, as the names of the attributes: in another language the groups aren't offered (Known)
    internal static Way HowOf(string words)
    {
        string s = " " + (words ?? "").Trim().ToLowerInvariant() + " ";
        bool Any(params string[] of) => of.Any(w => s.Contains(" " + w + " ", StringComparison.Ordinal));
        if (Any("between")) return Way.Between;
        if (Any("at least", "or more", "minimum", "or above")) return Way.AtLeast;
        if (Any("at most", "or less", "maximum", "or below")) return Way.AtMost;
        if (Any("not")) return Any("is not", "not") && !Any("more", "less", "greater", "fewer") ? Way.IsNot : Way.Unknown;
        return s.Trim() is "is" or "equals" or "is exactly" or "exactly" or "is equal to" ? Way.Is : Way.Unknown;
    }

    // "2 / 4": how many of how many
    internal static (int Need, int Of)? MatchOf(string words)
    {
        var n = new List<int>(); int k = -1;
        bool less = false; char last = ' ';
        foreach (char c in (words ?? "") + " ")
        {
            if (c is >= '0' and <= '9') { if (k < 0) less = last is '-' or '\u2212'; k = Math.Max(k, 0) * 10 + (c - '0'); }
            else if (k >= 0) { n.Add(less ? -k : k); k = -1; if (c is '-' or '\u2212') { last = ' '; continue; } }      // "12-16": no minus
            last = c;
        }
        return n.Count == 0 ? null : (n[0], n.Count > 1 ? n[1] : 0);
    }

    // FM's own number once attributes were taken away: under 1 it asks nothing of a player ("Match -2 / 0", "-1 / 1"). What it should be.
    // fromNone: there was no attribute before these. null: it is right, or there is nothing to match
    internal static int? Mended(int need, int of, bool fromNone) => need >= 1 || of < 1 ? null : fromNone ? of : 1;

    private static readonly Dictionary<string, string> Names = "Corners|Crossing|Dribbling|Finishing|First Touch|Free Kick Taking=FreeKicks|Free Kicks|Heading|Long Shots|Long Throws|Marking|Passing|Penalty Taking|Tackling|Technique|Aggression|Anticipation|Bravery|Composure|Concentration|Decisions|Determination|Flair|Leadership|Off The Ball=Movement|Positioning|Teamwork|Vision|Work Rate|Acceleration|Agility|Balance|Jumping Reach|Natural Fitness|Pace|Stamina|Strength|Aerial Reach|Command Of Area|Communication|Eccentricity|Handling|Kicking|One On Ones|Punching (Tendency)=TendencyToPunch|Punching=TendencyToPunch|Reflexes|Rushing Out (Tendency)=RushingOut|Rushing Out|Throwing"
        .Split('|').Select(x => x.Split('=')).ToDictionary(x => x[0], x => "Attribute" + (x.Length > 1 ? x[1] : x[0].Replace(" ", "")), StringComparer.OrdinalIgnoreCase);

    // By which a player's attribute is asked of FM; null: not one of a player's, or not in English. staff: of one of the staff's
    internal static string Ask(string name, bool staff = false) => staff ? Staff(name).Ask : Names.GetValueOrDefault(name ?? "");

    // The staff's. FM has two names for some of them: "Attacking" is ticked at the top, and "Attack Coaching" comes into the list for it.
    // The first of each here is the one at the top
    private static readonly Dictionary<string, (string Called, string Ask)> Staffs = (
        "Attacking,Attack=Attacking|Defending,Defence,Defense=Defending|Fitness=CoachingFitness|Goalkeeping,Goalkeepers,Goalkeeper=GoalkeepingCoaching|Possession|Set Pieces,Set Piece=SetPieces|Tactical,Tactics=Tactical|" +
        "Technical,Technique=Technical|Working With Youngsters,Working With Youngster,Youngsters,Youth=WorkingWithYoungster|Adaptability|Authority|Determination|Motivating|Negotiating|People Management,Man Management=PeopleManagement|" +
        "Physiotherapy|Sports Science|Analysing Data|Judging Player Ability|Judging Player Potential|Judging Staff Ability|Tactical Knowledge")
        .Split('|').Select(x => x.Split('=')).SelectMany(x => x[0].Split(',').Select(n => (Name: n, Is: (x[0].Split(',')[0], (x.Length > 1 ? x[1] : x[0].Replace(" ", "")) + "Attribute"))))
        .ToDictionary(x => x.Name, x => x.Is, StringComparer.OrdinalIgnoreCase);

    private static (string Called, string Ask) Staff(string name)
    {
        const string coaching = " Coaching"; string s = (name ?? "").Trim();
        if (s.EndsWith(coaching, StringComparison.OrdinalIgnoreCase)) s = s[..^coaching.Length];
        return Staffs.GetValueOrDefault(s);
    }

    // What one is called on the page: the name by which it is ticked
    internal static string Called(string name, bool staff) => staff && Staff(name).Called is { } s ? s : name;
}
