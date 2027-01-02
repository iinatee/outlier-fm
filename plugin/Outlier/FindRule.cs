using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Outlier;

// How Find Players judges: five kinds of evidence, each counting as much as the owner says, and the reasons for and against a player,
// strongest first, all from what is known. What isn't known counts as average and is said to be unknown, never "none". A player is
// held against the one of ours who is picked for the place. No Unity or FM types (tests: FindRuleTests).
internal static class FindRule
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    internal const int Average = 48, LongOut = 60, MostWith = 3, MostShown = 40;       // LongOut: days; MostShown: rows of the list
    internal const double Little = 50, Enough = 85;              // of 100 known: too little to judge by; enough that nobody needs sending

    internal static readonly (string Name, string Tells)[] Kinds =
    {
        ("Ability", "What your scouts and coaches say, in stars"), ("Role", "The attributes your two roles need, as an average out of 20"), ("Statistics", "The data score, out of 100, in the player\u2019s own league"),
        ("Potential", "How good the player could become"), ("Price", "The fee and the wage against what you have"),
    };
    internal static readonly (Want Want, string Name, string Tells)[] Wants = { (Want.Now, "Start now", "Ability and how well the role suits count most"), (Want.Future, "Be one for the future", "Potential and age count most"), (Want.Cover, "Be cover", "Price and being able to step in count most") };
    internal static int[] Weights(Want w) => w switch { Want.Future => new[] { 1, 1, 1, 3, 2 }, Want.Cover => new[] { 2, 2, 1, 0, 3 }, _ => new[] { 3, 3, 2, 0, 1 } };
    internal static readonly (Src Of, string Name)[] Sources = { (Src.Scouts, "Your scouts"), (Src.Shortlist, "Your shortlist"), (Src.Leagues, "Leagues you picked"), (Src.Free, "Free agents") };

    // ---- the role ------------------------------------------------------------------------------------------------------------------------

    private static readonly Dictionary<string, string> Needs = new()
    {
        ["GK"] = "Reflexes|Handling|One on Ones|Positioning|Command of Area|Kicking|Concentration|Agility", ["CB"] = "Tackling|Marking|Positioning|Heading|Strength|Anticipation|Concentration|Passing",
        ["FB"] = "Crossing|Stamina|Pace|Dribbling|Tackling|Work Rate|Positioning|Technique", ["DM"] = "Tackling|Passing|Positioning|Anticipation|Decisions|Composure|Work Rate|Teamwork",
        ["CM"] = "Passing|First Touch|Decisions|Vision|Teamwork|Work Rate|Stamina|Technique", ["W"] = "Dribbling|Crossing|Pace|Acceleration|Technique|Off the Ball|Flair|Work Rate",
        ["AM"] = "Passing|Vision|Technique|First Touch|Flair|Decisions|Off the Ball|Dribbling", ["ST"] = "Finishing|Off the Ball|Composure|Heading|Acceleration|First Touch|Anticipation|Strength",
    };
    // The role looked for in and out of possession: the one chosen, else the tactic's
    internal static (TacticRole With, TacticRole Without) Roles(Need n, FindView v)
    {
        v.Roles.TryGetValue(n.Key, out var is_);
        return (One(n.With, is_.In), One(n.Without, is_.Out));
        static TacticRole One(List<TacticRole> l, long mask) => l.Find(j => mask != 0 && j.Mask == mask) ?? l.Find(j => j.Own) ?? l.FirstOrDefault();
    }
    internal const int MostKeys = 8;                                // (each of them is two questions to FM for every player who is read)
    // What the two roles need, each attribute once: what both need first, then of each in turn. Where neither is known, ours for the position
    internal static string[] Keys(Need n, FindView v)
    {
        var (a, b) = Roles(n, v); var with = a?.Keys ?? Array.Empty<string>(); var without = b?.Keys ?? Array.Empty<string>(); var l = with.Where(without.Contains).ToList();
        for (int i = 0; i < Math.Max(with.Length, without.Length); i++) foreach (var q in new[] { with, without }) if (i < q.Length && !l.Contains(q[i])) l.Add(q[i]);
        return l.Count >= 4 ? l.Take(MostKeys).ToArray() : Needs.TryGetValue(n.At.Group, out var s) ? s.Split('|') : l.ToArray();
    }
    private const double Unsure = 4;                              // wider than this, an attribute isn't known
    internal static bool Sure(Depth d, string key, out double v)
    {
        v = double.NaN;
        if (!d.At.TryGetValue(key, out var r) || !(r.Hi > 0) || r.Hi - r.Lo > Unsure) return false;
        v = (r.Lo + r.Hi) / 2; return true;
    }
    // Their average, where at least six in ten are known. NaN: not known
    internal static double Role(Prospect p, string[] keys)
    {
        int n = 0; double sum = 0;
        foreach (var k in keys) if (Sure(p.More, k, out double v)) { n++; sum += v; }
        return keys.Length > 0 && n * 10 >= keys.Length * 6 ? sum / n : double.NaN;
    }
    // How much of a player is known, of 100; NaN: FM has not been asked yet
    internal static double KnownOf(Prospect p, string[] keys)
    {
        if (p.Ours) return 100;
        if (!double.IsNaN(p.More.Known)) return Math.Clamp(p.More.Known, 0, 100);
        if (!p.More.In) return double.NaN;
        int n = keys.Count(k => Sure(p.More, k, out _));
        return (p.Now.Known ? 30 : 0) + (p.Could.Known ? 10 : 0) + (keys.Length == 0 ? 0 : 60.0 * n / keys.Length);
    }

    // ---- what FM's words come to -----------------------------------------------------------------------------------------------------------

    private static bool Has(string s, params string[] any) => any.Any(a => s.Contains(a, StringComparison.OrdinalIgnoreCase));
    // Would someone come: 2 very much, 1 yes, 0 with some convincing, -1 no; null: nothing that says so. First FM's own words for it (27.2.1, seen in his log of 1 Jan 2027), then what is like them
    internal static int? Joins(string s)
    {
        s = (s ?? "").Trim();
        switch (s.ToLowerInvariant())
        {
            case "extremely interested": return 2; case "interested": return 1; case "slight interest": case "dubious": return 0; case "extremely doubtful": case "none": return -1; case "unknown": return null;
        }
        if (Has(s, "no intention")) return -1;
        if (s == "" || !Has(s, "interest", "likely", "keen", "willing", "join", "consider", "persuad", "convinc", "reluctan", "refus", "reject")) return null;
        if (Has(s, "unknown", "not known")) return null;
        if (Has(s, "not interested", "no interest", "unlikely", "uninterested", "disinterested", "not be interested", "not keen", "unwilling", "refus", "reject", "wouldn", "would not")) return -1;
        return Has(s, "might", "may ", "could", "some interest", "persuad", "convinc", "reluctan", "unsure", "slight", "consider", "limited") ? 0 : 1;
    }
    // In a word, for the list
    internal static string Joining(int? joins) => joins switch { >= 2 => "Very likely", 1 => "Likely", 0 => "Needs convincing", < 0 => "Unlikely", _ => "" };
    // The work permit: 1 granted or not needed, -1 unlikely, 0 neither or not known
    internal static int Allowed(string s)
    {
        s = (s ?? "").Trim(); if (s == "") return 0;
        if (s.IndexOf('%') is > 0 and var at && double.TryParse(new string(s.Substring(0, at).Where(c => char.IsDigit(c) || c == '.').ToArray()), NumberStyles.Float, Inv, out double n)) return n < 40 ? -1 : n >= 60 ? 1 : 0;
        if (s.Equals("N/A", StringComparison.OrdinalIgnoreCase) || Has(s, "not needed", "not required", "granted", "guarantee", "no permit needed")) return 1;      // (FM says N/A of who needs none)
        if (Has(s, "unlikely", "fail to", "no chance", "not eligible", "ineligible", "impossible", "slim", "poor", "very low", "refus", "reject", "none")) return -1;
        return Has(s, "likely", "certain", "good", "excellent", "high", "eligible") && !Has(s, "uncertain") ? 1 : 0;
    }
    // Which of the eleven plays in each of our places: the one of the same number, else the nearest to it of those nobody has taken. -1: none
    internal static int[] Seated(List<Need> needs, IReadOnlyList<TeamPlace> eleven)
    {
        var at = needs.Select(n => n.Slot < 0 ? -1 : Enumerable.Range(0, eleven.Count).FirstOrDefault(i => eleven[i].Slot == n.Slot, -1)).ToArray();
        for (int k = 0; k < at.Length; k++)
        {
            if (at[k] >= 0) continue; var n = needs[k];
            double Far(TeamPlace p) => Posn.Of(RecruitRule.Base(p.With)) is not { } s ? 99 : (s.Mask == 1) != (n.At.Mask == 1) ? 99 : Math.Abs(s.Y - n.At.Y) + 2 * Math.Abs(s.X - n.At.X) + (s.Mask == n.At.Mask && RecruitRule.SideOf(p.With) != n.Side ? 0.2 : 0);
            at[k] = Enumerable.Range(0, eleven.Count).Where(i => !at.Contains(i) && Far(eleven[i]) < 99).OrderBy(i => Far(eleven[i])).ThenBy(i => i).FirstOrDefault(-1);
        }
        return at;
    }

    // ---- where from, and who is left out ------------------------------------------------------------------------------------------------

    internal static double Fee(Prospect p) => p.Free ? 0 : double.IsNaN(p.Lo) ? p.Hi : p.Lo;
    internal static bool Unsold(Prospect p) => !p.Free && double.IsNaN(p.Value) && p.ValueText.StartsWith("Not for", StringComparison.OrdinalIgnoreCase);
    internal static Src From(Prospect p) => ((p.By & (By.Scouts | By.Focus)) != 0 ? Src.Scouts : 0) | (p.Listed || (p.By & By.Shortlist) != 0 ? Src.Shortlist : 0) | ((p.By & By.Data) != 0 ? Src.Leagues : 0) | (p.Free ? Src.Free : 0);
    // Said of each player, wherever one stands
    internal static string FoundBy(Prospect p)
    {
        string where = p.Hunts.Select(h => h.Name).Where(s => s != "").Distinct().FirstOrDefault() ?? "";
        return (p.By & By.Focus) != 0 && where != "" ? $"Found by scouts, {where}" : (p.By & (By.Scouts | By.Focus)) != 0 ? "Found by your scouts"
            : p.Listed || (p.By & By.Shortlist) != 0 ? "On your shortlist" : (p.By & By.Data) != 0 ? p.League != "" ? $"From your leagues, {p.League}" : "From your leagues" : "";
    }
    // All that would leave the player out. most: the highest fee there is to be
    internal static Cut Outs(Prospect p, FindView v, double most, Told told)
    {
        Cut c = Cut.None; var d = p.More;
        if (most <= 0 ? !p.Free && !(Fee(p) <= 0) : Fee(p) > most) c |= Cut.Price;
        if (d.Back > LongOut || (told & Told.Back) == 0 && p.Injured) c |= Cut.Hurt;
        if (d.Allowed < 0) c |= Cut.Permit;
        if (d.Joins < 0) c |= Cut.Joins;
        if (v.No(p.Id)) c |= Cut.Turned;
        return c;
    }
    // The highest fee looked for; NaN: no limit is known
    internal static double Budget(Purse m) => double.IsNaN(m.Transfer) ? double.NaN : Math.Max(0, m.Transfer);
    internal static double Limit(FindView v, Purse m) => double.IsNaN(v.Most) ? Budget(m) : v.Most;
    // Of the age looked for. One whose age isn't known is
    internal static bool Young(FindView v, double age) => v.Age <= 0 || !(age > v.Age);
    private static readonly double[] Fees = { 200e6, 150e6, 100e6, 75e6, 50e6, 40e6, 30e6, 25e6, 20e6, 15e6, 10e6, 7.5e6, 5e6, 3e6, 2e6, 1e6, 500e3, 250e3, 100e3, 50e3 };
    // The fees to choose from under what there is: four, well apart
    internal static List<double> Steps(double budget)
    {
        if (double.IsNaN(budget)) budget = 101e6; var r = new List<double>(); double at = budget; foreach (double x in Fees) if (r.Count < 4 && x < budget && x <= at * 0.78) { r.Add(x); at = x; } return r;
    }
    internal static readonly int[] Ages = { 0, 21, 23, 25, 28 };
    // What can be left out, as far as FM answers it
    internal static IEnumerable<(Cut Of, string Name)> Cuts(Told told)
    {
        yield return (Cut.Price, "Over the fee you set");
        yield return (Cut.Hurt, (told & Told.Back) != 0 ? "Out injured for over 2 months" : "Injured now");
        if ((told & Told.Permit) != 0) yield return (Cut.Permit, "Work permit unlikely");
        if ((told & Told.Joins) != 0) yield return (Cut.Joins, "Unlikely to join you");
        yield return (Cut.Turned, "Players you turned down");
    }

    // ---- the picked leagues' players who are asked about ----------------------------------------------------------------------------------

    // By the little that is known of all of them without asking FM: statistics, price, age
    internal static double Quick(int score, double price, double age, int[] w, Purse m)
    {
        double s = 0, of = 0;
        void Add(double? v, double k) { if (k <= 0) return; s += (v ?? Average) * k; of += k; }
        Add(score >= 0 ? score : null, w[2] + 1 + 0.5 * (w[0] + w[1]));
        Add(double.IsNaN(price) || double.IsNaN(m.Transfer) || m.Transfer <= 0 ? null : Of100(100 - price / m.Transfer * 52), w[4]);
        Add(double.IsNaN(age) ? null : Of100(100 - Math.Max(0, age - 18) * 11), w[3]);
        return of > 0 ? s / of : Average;
    }
    // The best of them by what counts now, and some by each of the other purposes, so that a change of mind has somebody at once
    // limit: the highest fee, NaN where any will do; age: the highest, 0 for any
    internal static List<T> Top<T>(IReadOnlyList<(T Who, int Score, double Price, double Age)> all, int[] w, Purse m, double limit, int age, int most, int others)
    {
        var r = new List<T>(); var on = new HashSet<int>();
        void Take(int[] by, int n)
        {
            foreach (int i in Enumerable.Range(0, all.Count).Where(i => !(all[i].Price > limit) && (age <= 0 || !(all[i].Age > age))).OrderByDescending(i => Quick(all[i].Score, all[i].Price, all[i].Age, by, m)).ThenBy(i => i).Take(n))
                if (on.Add(i)) r.Add(all[i].Who);
        }
        Take(w, most);
        if (others > 0) foreach (var (want, _, _) in Wants) Take(Weights(want), others);
        return r;
    }

    private static double Of100(double v) => Math.Clamp(v, 0, 100);

    // ---- the evidence ----------------------------------------------------------------------------------------------------------------------

    // One kind of it, 0 to 100; null: not known. best: the role average of our first choice
    internal static double? Evidence(int kind, Prospect p, double role, double best, Purse m)
    {
        switch (kind)
        {
            case 0: return p.Now.Known ? Of100(p.Now.Value * 22 + 4) : null;
            case 1: return double.IsNaN(role) ? null : Of100(double.IsNaN(best) ? (role - 9.5) * 16 : 62 + (role - best) * 16);
            case 2: return p.HasData ? p.Score : null;
            case 3: return p.Could.Known ? Of100(p.Could.Value * 19 + 4 - Math.Max(0, (double.IsNaN(p.Age) ? 21 : p.Age) - 21) * 6) : null;
            default:
                double? wage = double.IsNaN(p.Wage) || double.IsNaN(m.Wages) ? null : m.Wages <= 0 ? 0 : Of100(100 - p.Wage / m.Wages * 52);
                if (Unsold(p)) return 5;
                double f = Fee(p);
                double? fee = double.IsNaN(f) || double.IsNaN(m.Transfer) ? null : m.Transfer <= 0 ? f <= 0 ? 100 : 0 : Of100(100 - f / m.Transfer * 52);
                return fee is { } a && wage is { } b ? a * 0.75 + b * 0.25 : fee ?? wage;
        }
    }

    // What follows for one player at one position
    internal sealed class Case
    {
        public Prospect P; public Need N;
        public int Total; public double Role = double.NaN, Known = double.NaN;
        public bool Better; public Cut Out; public Src From;
        public int Level = -1; public string Verdict = "";            // beside ours: 2 better, 1 as good, 0 not as good, -1 nobody has scouted the player yet
        public List<string> For = new(), Against = new(), Unknown = new(), Why = new();      // Why: in a few words each, for a line of the list
        public bool Read => P.More.In || P.Ours;                     // FM has been asked
        public bool Dim => Read && Known < Little;                   // too little known to say
    }

    // One position, looked at for what is wanted: everybody's case, each worked out once
    internal sealed class Seek
    {
        public readonly Recruiting F; public readonly Need N; public readonly FindView V; public readonly string[] Keys; public readonly Prospect Best; public readonly double BestRole;
        private readonly Dictionary<Prospect, Case> _of = new(ReferenceEqualityComparer.Instance);
        public Seek(Recruiting f, Need n, FindView v) { F = f; N = n; V = v; Keys = FindRule.Keys(n, v); Best = n.Man; BestRole = Best == null ? double.NaN : FindRule.Role(Best, Keys); }
        public Case Of(Prospect p) { if (!_of.TryGetValue(p, out var c)) _of[p] = c = Judge(this, p); return c; }
        // with a tick at one of their sources
        public IEnumerable<Case> In => N.Targets.Where(p => Young(V, p.Age)).Select(Of).Where(c => (c.From & V.From) != 0);
        private List<Case> _left;
        public List<Case> Left => _left ??= In.Where(c => (c.Out & V.Cuts) == 0).ToList();
        public int Count(int show) => Left.Count(c => FindRule.In(c, show));
        private Crowd Crowd => F.Crowds.TryGetValue(N.At.Key, out var c) ? c : null;
        public int From(Src s) => s == Src.Leagues && Crowd != null ? Math.Max(Crowd.All, N.Targets.Count(p => (p.By & By.Data) != 0)) : N.Targets.Count(p => (FindRule.From(p) & s) != 0);
        public int Out(Cut c) => In.Count(x => (x.Out & c) != 0);
        public int Better => Left.Count(c => c.Better);
    }

    private static double Half(double v) => Math.Round(v * 2) / 2;
    private static bool Beats(double now, double ours, double role, double best) => now > ours || now == ours && role > best + 0.05;
    // How many of those found are better than the one picked at a place, for what we have: for the team, whatever the last search was limited to
    internal static int Better(Recruiting f, Need n, FindView v)
    {
        var o = n.Man; var keys = Keys(n, v); double best = o == null ? double.NaN : Role(o, keys); int k = 0;
        foreach (var p in n.Targets) if (p.Now.Known && (o == null || o.Now.Known && Beats(Half(p.Now.Value), Half(o.Now.Value), Role(p, keys), best)) && (From(p) & v.From) != 0 && (Outs(p, v, Budget(f.Purse), f.Told) & (v.Cuts | Cut.Price)) == 0) k++;
        return k;
    }
    // Whose attributes could change that number: those with as many stars as ours, where the role decides. The others near the top are better already, or aren't
    internal static List<(Prospect P, bool Even)> Near(Recruiting f, Need n, FindView v, int most)
    {
        double ours = n.Man is { Now.Known: true } o ? Half(o.Now.Value) : double.NaN; if (n.Man != null && double.IsNaN(ours)) return new();
        return n.Targets.Where(p => p.Now.Known && (n.Man == null || Half(p.Now.Value) >= ours) && (From(p) & v.From) != 0 && (Outs(p, v, Budget(f.Purse), f.Told) & (v.Cuts | Cut.Price)) == 0)
            .OrderByDescending(p => Half(p.Now.Value)).ThenByDescending(p => p.Score).ThenBy(p => p.P.Name, StringComparer.Ordinal).Take(most).Select(p => (p, n.Man != null && Half(p.Now.Value) == ours)).ToList();
    }
    // Attributes are asked for once it is known that there is something to know: of somebody nobody has scouted FM has none
    internal static bool Telling(Prospect p) => p.Ours || p.Now.Known || p.More.In && (double.IsNaN(p.More.Known) || p.More.Known >= Little / 2);
    private static string Small(string s) => s.ToLowerInvariant();
    internal static string Cash(double v, string sign) => OfferFigures.Short(v, sign);
    private static string And(List<string> l) => l.Count < 2 ? string.Concat(l) : string.Join(", ", l.Take(l.Count - 1)) + " and " + l[^1];

    // How much each reason weighs, what it is, and the same for a line of the list ("": it isn't for that)
    private sealed class Said : List<(double Much, string Words, string Brief)> { public void Put(double much, string words, string brief = null) => Add((much, words, brief ?? words)); }

    internal static Case Judge(Seek s, Prospect p)
    {
        var c = new Case { P = p, N = s.N, Role = Role(p, s.Keys), Known = KnownOf(p, s.Keys), From = From(p) };
        var (v, m, o) = (s.V, s.F.Purse, s.Best); var told = s.F.Told; var d = p.More;
        c.Out = p.Ours ? Cut.None : Outs(p, v, Limit(v, m), told);
        double sum = 0, of = 0;
        for (int k = 0; k < v.W.Length; k++) if (v.W[k] > 0) { sum += (Evidence(k, p, c.Role, s.BestRole, m) ?? Average) * v.W[k]; of += v.W[k]; }
        c.Total = of == 0 ? 50 : (int)Math.Round(Math.Clamp(sum / of, 1, 99));

        var good = new Said(); var bad = new Said(); bool none = o == null || ReferenceEquals(o, p); string them = none ? "" : o.Last;
        // ability, beside the one of ours who is picked there
        double now = p.Now.Known ? Half(p.Now.Value) : double.NaN, ours = none || !o.Now.Known ? double.NaN : Half(o.Now.Value);
        if (double.IsNaN(now)) { c.Unknown.Add("ability"); c.Level = -1; c.Verdict = "Not scouted yet"; }
        else if (o == null) { c.Better = true; c.Level = 2; c.Verdict = "You have nobody there"; }
        else if (double.IsNaN(ours)) { c.Level = 0; c.Verdict = none ? "" : $"{RecruitRule.StarText(now)}"; }
        else
        {
            c.Better = Beats(now, ours, c.Role, s.BestRole); c.Level = c.Better ? 2 : now == ours || now == ours - 0.5 && c.Role >= s.BestRole ? 1 : 0; c.Verdict = (c.Level == 2 ? "Better than " : c.Level == 1 ? "As good as " : "Not as good as ") + them;
            if (now > ours) good.Put(6, $"More ability than {them}", ""); else if (now == ours - 0.5) bad.Put(4, $"Half a star below {them} today", ""); else if (now < ours) bad.Put(7, $"Not as good as {them} today", "");
        }
        // the role
        var known = s.Keys.Select(k => (Key: k, At: Sure(d, k, out double a) ? Math.Round(a) : double.NaN)).Where(x => !double.IsNaN(x.At)).OrderByDescending(x => x.At).ToList(); bool less = false; var up = new List<string>();
        if (double.IsNaN(c.Role)) { if (d.In || p.Ours) c.Unknown.Add(known.Count == 0 ? "attributes" : "most attributes"); }
        else if (!none && !double.IsNaN(s.BestRole))
        {
            double by = c.Role - s.BestRole; var than = known.Select(x => (x.Key, By: x.At - (Sure(o.More, x.Key, out double q) ? Math.Round(q) : double.NaN))).Where(x => !double.IsNaN(x.By)).ToList();
            up = than.Where(x => x.By >= 1).OrderByDescending(x => x.By).Take(3).Select(x => Small(x.Key)).ToList(); var down = than.Where(x => x.By <= -2).OrderBy(x => x.By).Take(2).Select(x => Small(x.Key)).ToList();
            // a line of the list names what is better; that the role suits better is for where nothing stands out
            if (by >= 0.8) good.Put(8, $"Suits the role better than {them}", up.Count > 0 ? "" : "Suits the role better"); else if (by <= -0.8) { bad.Put(6, $"Suits the role less than {them}", "Suits the role less"); less = true; }
            if (up.Count > 0) good.Put(7, $"Better at {And(up)}", less ? "" : $"Better at {And(up.Take(2).ToList())}"); if (down.Count > 0) bad.Put(5, $"Weaker at {And(down)}");
        }
        if (!double.IsNaN(c.Role) && known.Count > 1)
        {
            if (known[0].At >= 15) good.Put(3, $"{known[0].Key} {known[0].At:0}" + (known[1].At >= 15 ? $", {Small(known[1].Key)} {known[1].At:0}" : ""), !less && up.Take(2).Contains(Small(known[0].Key)) ? "" : null);
            if (known[^1].At <= 10 && known[^1].At <= c.Role - 2) bad.Put(3, $"{known[^1].Key} only {known[^1].At:0}");
        }
        // the statistics
        if (p.HasData)
        {
            int top = Math.Max(1, 100 - p.Score); if (p.Score >= 70) good.Put(5, $"Top {top}% on statistics in that league", $"Top {top}% on statistics"); else if (p.Score < 45) bad.Put(4, "Below average statistics in that league", "Below average statistics");
        }
        else c.Unknown.Add(!double.IsNaN(p.Mins) && p.Mins is > 0 and < RecruitRule.ScoreMinutes ? $"statistics (only {(int)p.Mins} minutes)" : "statistics");
        if (p.Could.Known && p.Now.Known && p.Could.Value >= p.Now.Value + 1) { string stars = Half(p.Could.Value).ToString("0.#", Inv); good.Put(v.W[3] > 1 ? 8.5 : 4, $"Could become a {stars} star player", $"Could reach {stars} stars"); }
        if (TransferPlan.GradeAt(p.Grade) >= 10) good.Put(4.5, $"Your scouts\u2019 grade is {p.Grade}", $"Scouts\u2019 grade {p.Grade}");
        if (p.Age >= 29) bad.Put(p.Age >= 31 ? 5 : 2.5, $"{p.Age:0} years old: the value will fall", "");
        if (!p.Ours) Deal(s, p, c, good, bad);
        // how often there
        if (p.Injured) bad.Put(d.Back is < 0 or > 28 ? 10 : 5, d.Hurt != "" ? d.Back > 0 ? $"{d.Hurt}, out for {For(d.Back)}" : d.Hurt : d.Back > 0 ? $"Injured, out for {For(d.Back)}" : "Injured now", "Injured");
        // what the scouts wrote
        foreach (string x in d.Pros.Where(x => Tells(x, p.P.Name)).Take(4)) good.Put(2, x, ""); foreach (string x in d.Cons.Where(x => Tells(x, p.P.Name)).Take(4)) bad.Put(2, x, "");
        static List<string> Words(Said l) => l.OrderByDescending(x => x.Much).Select(x => x.Words).Distinct().ToList(); static List<string> Briefs(Said l) => l.Where(x => x.Brief != "").OrderByDescending(x => x.Much).Select(x => x.Brief).Distinct().ToList();
        c.For = Words(good); c.Against = Words(bad); var why = Briefs(good); c.Why = why.Count > 0 ? why : Briefs(bad);
        return c;
    }
    // A sentence of the scouts', and not only the player's name, which is what FM has for some of them: its short text then
    internal static string Wrote(string sentence, string brief, string name) => Tells(sentence, name) ? sentence : Tells(brief, name) ? brief : "";
    private static bool Tells(string s, string name) => s != "" && !name.EndsWith(s, StringComparison.OrdinalIgnoreCase) && !(s.Length > 3 && s[1] == '.' && name.EndsWith(s.Substring(2).Trim(), StringComparison.OrdinalIgnoreCase));
    // the fee, the wage, the contract, the move
    private static void Deal(Seek s, Prospect p, Case c, Said good, Said bad)
    {
        var (m, d) = (s.F.Purse, p.More); double fee = Fee(p);
        if (p.Free || fee <= 0) good.Put(4, "No transfer fee");
        else if (Unsold(p)) bad.Put(8, "Not for sale");
        else if (!double.IsNaN(m.Transfer) && !double.IsNaN(fee))
        {
            double part = m.Transfer > 0 ? fee / m.Transfer * 100 : 1000; string costs = $"Costs {Math.Max(1, Math.Round(part)):0}% of your budget";
            if (part > 100) bad.Put(9, $"{Cash(fee - Math.Max(0, m.Transfer), m.Sign)} over your budget"); else if (part <= 30) good.Put(3.5, costs); else if (part >= 45) bad.Put(4, costs);
        }
        int left = RecruitRule.Gap(s.F.Today, p.End);
        if (!p.Free && left <= 14) good.Put(4, $"Contract ends in {RecruitRule.MonthYear(p.End)}", $"Contract ends {RecruitRule.MonthYear(p.End)}");
        if (!double.IsNaN(m.Wages) && p.Wage > Math.Max(0, m.Wages)) bad.Put(5, m.Wages > 0 ? $"Wage is {Cash(p.Wage - m.Wages, m.Sign)} {m.Per}".TrimEnd() + " more than you have left" : "No wage budget left", "Wage over what you have left");
        if (d.Joins >= 2) good.Put(4, "Would very much like to join you", ""); else if (d.Joins == 1) good.Put(3, "Would like to join you", ""); else if (d.Joins == 0) bad.Put(5.5, "Needs convincing to join you", "Needs convincing"); else if (d.Joins < 0) bad.Put(10, "Unlikely to join you");
        else if (d.In && (s.F.Told & Told.Joins) != 0) c.Unknown.Add("whether they\u2019d join");
        if (d.Allowed < 0) bad.Put(9, "Work permit unlikely");
    }
    // "3 weeks", "5 months"
    internal static string For(int days) => days < 14 ? days == 1 ? "1 day" : $"{days} days" : days < 60 ? $"{(int)Math.Round(days / 7.0)} weeks" : $"{(int)Math.Round(days / 30.4)} months";

    // What a line of the list says: two reasons, or the one there is
    internal static string Brief(Case c) => c.Level < 0 ? FoundBy(c.P) : string.Join(" \u00b7 ", c.Why.Take(2));
    // Which of the list's four parts someone is in besides the first: 1 better than ours, 2 as good, 3 not scouted yet
    internal static int Part(Case c) => c.Level switch { 2 => 1, 1 => 2, < 0 => 3, _ => 0 };
    internal static bool In(Case c, int show) => show == 0 ? c.Level >= 0 : Part(c) == show;

    // ---- the list ---------------------------------------------------------------------------------------------------------------------------

    // Best first; while the same is looked for it stays as it stands, and who comes later goes below. read: how far the reading of the
    // position is: once it is done the order is made anew
    internal static List<Case> Ordered(Seek s)
    {
        var v = s.V; var l = s.Left;
        string of = $"{s.N.Key}|{string.Join(",", v.W)}|{(int)v.From}|{(int)v.Cuts}|{v.Most}|{v.Age}|{string.Join(",", s.Keys)}|{s.N.Read}";
        if (v.OrderOf != of) { v.OrderOf = of; v.Order = l.OrderByDescending(c => c.Total).ThenByDescending(c => c.Known).ThenBy(c => c.P.P.Name, StringComparer.Ordinal).Select(c => c.P.Id).ToList(); }
        else { var on = new HashSet<string>(v.Order); v.Order.AddRange(l.Where(c => !on.Contains(c.P.Id)).OrderByDescending(c => c.Total).Select(c => c.P.Id)); }
        var at = new Dictionary<string, int>(); for (int i = 0; i < v.Order.Count; i++) at.TryAdd(v.Order[i], i);
        return l.OrderBy(c => at[c.P.Id]).ToList();
    }

    // ---- the scouts -------------------------------------------------------------------------------------------------------------------------

    internal const int NewFor = 30;                                // days a report waits to be decided on
    // The scouts' reports nobody has decided on, where we need someone most and best first
    internal static List<(Need N, Prospect P)> News(Recruiting f, FindView v) => f.Kinds.SelectMany(n => n.Targets.Select(p => (N: n, P: p)))
        .Where(q => (q.P.By & (By.Scouts | By.Focus)) != 0 && (q.P.Grade != "" || q.P.Now.Known) && (q.P.Days is >= 0 and <= NewFor || q.P.Days < 0 && q.P.Grade != "") && !q.P.Listed && !v.Settled.Contains(q.P.Id) && !v.No(q.P.Id)).ToList();
    internal static int Free(Recruiting f) => f.Scouts.Count(s => RecruitRule.Work(f, s).State == 0);
    internal static List<(Need N, Prospect P)> Watched(Recruiting f) => f.Kinds.SelectMany(n => n.Targets.Where(p => p.Scouted).Select(p => (n, p))).ToList();

    // "1 scout is free. Send them", "4 scouts are free. Send one"
    internal static string Spare(int n) => n <= 0 ? "" : n == 1 ? "1 scout is free" : $"{n} scouts are free";
}
