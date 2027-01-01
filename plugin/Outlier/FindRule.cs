using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Outlier;

// How Find Players judges: five kinds of evidence, each counting as much as the owner says, and the reasons for and against a player,
// strongest first, all from what is known. What isn't known counts as average and is said to be unknown, never "none". A player is
// held against the first choice of ours at the position. No Unity or FM types (tests: FindRuleTests).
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
    internal static readonly (Want Want, string Name)[] Wants = { (Want.Now, "First team now"), (Want.Future, "For the future"), (Want.Cover, "Cover") };
    internal static int[] Weights(Want w) => w switch { Want.Future => new[] { 1, 1, 1, 3, 2 }, Want.Cover => new[] { 2, 2, 1, 0, 3 }, _ => new[] { 3, 3, 2, 0, 1 } };
    internal static readonly (Src Of, string Name)[] Sources = { (Src.Scouts, "Your scouts"), (Src.Shortlist, "Your shortlist"), (Src.Leagues, "Leagues you picked"), (Src.Free, "Free agents") };
    internal static readonly (DealWay Of, string Name)[] Ways = { (DealWay.Any, "Buy or loan"), (DealWay.Buy, "Buy"), (DealWay.Loan, "Loan") };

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
        v.Roles.TryGetValue(n.At.Key, out var is_);
        return (One(n.With, is_.In), One(n.Without, is_.Out));
        static TacticRole One(List<TacticRole> l, long mask) => l.Find(j => mask != 0 && j.Mask == mask) ?? l.Find(j => j.Own) ?? l.FirstOrDefault();
    }
    // What the two roles need, each attribute once: FM's key attributes for them, or ours for the position where FM names none
    internal static string[] Keys(Need n, FindView v)
    {
        var (a, b) = Roles(n, v);
        var l = (a?.Keys ?? Array.Empty<string>()).Concat(b?.Keys ?? Array.Empty<string>()).Distinct().ToArray();
        return l.Length >= 4 ? l : Needs.TryGetValue(n.At.Group, out var s) ? s.Split('|') : l;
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
    // Would someone come: 1 yes, 0 perhaps, -1 no; null: nothing that says so
    internal static int? Joins(string s)
    {
        s = (s ?? "").Trim();
        if (s == "" || !Has(s, "interest", "likely", "keen", "willing", "join", "consider", "persuad", "convinc", "reluctan", "refus", "reject")) return null;
        if (Has(s, "unknown", "not known")) return null;
        if (Has(s, "not interested", "no interest", "unlikely", "uninterested", "disinterested", "not be interested", "not keen", "unwilling", "refus", "reject", "wouldn", "would not")) return -1;
        return Has(s, "might", "may ", "could", "some interest", "persuad", "convinc", "reluctan", "unsure", "slight", "consider", "limited") ? 0 : 1;
    }
    // The work permit: 1 granted or not needed, -1 unlikely, 0 neither or not known
    internal static int Allowed(bool? needed, string s)
    {
        if (needed == false) return 1;
        s = (s ?? "").Trim(); if (s == "") return 0;
        if (s.IndexOf('%') is > 0 and var at && double.TryParse(new string(s.Substring(0, at).Where(c => char.IsDigit(c) || c == '.').ToArray()), NumberStyles.Float, Inv, out double n)) return n < 40 ? -1 : n >= 60 ? 1 : 0;
        if (Has(s, "not needed", "not required", "granted", "guarantee", "no permit needed")) return 1;
        if (Has(s, "unlikely", "no chance", "not eligible", "ineligible", "impossible", "slim", "poor", "very low", "refus", "reject", "none")) return -1;
        return Has(s, "likely", "certain", "good", "excellent", "high", "eligible") && !Has(s, "uncertain") ? 1 : 0;
    }
    // Whether the club offers the player, in the two states FM has: for a transfer, and for a loan
    internal static (bool Sale, bool Loan) Offered(string status, string loan)
    {
        static bool Yes(string s) => Has(s, "listed", "available", "wanted away", "surplus") && !Has(s, "not listed", "unlisted", "not available", "unavailable", "not for");
        status ??= ""; loan ??= ""; bool both = Yes(status);
        return (both && !(Has(status, "loan") && !Has(status, "transfer", "sale")), both && Has(status, "loan") || Yes(loan));
    }
    // Which of our positions each of the eleven is in: by where they stand with the ball, without it, then whichever is nearest. -1: none
    internal static int[] Stand(List<Need> needs, IReadOnlyList<(int With, int Without)> eleven) => eleven.Select(e =>
    {
        int i = needs.FindIndex(n => (n.At.Mask & e.With) != 0); if (i < 0) i = needs.FindIndex(n => (n.At.Mask & e.Without) != 0);
        return i >= 0 ? i : Posn.Nearest(needs, e.With != 0 ? e.With : e.Without) is { } near ? needs.IndexOf(near) : -1;
    }).ToArray();
    // FM's role by the picture it has for it ("Centre-Back-BallPlaying", "OPCentralDefender-Stopping"), where it gives no name
    internal static string Plain(string file)
    {
        if (string.IsNullOrEmpty(file)) return "";
        string s = file.StartsWith("OP", StringComparison.Ordinal) ? file.Substring(2) : file;
        s = System.Text.RegularExpressions.Regex.Replace(s.Replace('-', ' '), "(?<=[a-z])(?=[A-Z])", " "); s = System.Text.RegularExpressions.Regex.Replace(s, " +", " ").Trim().ToLowerInvariant();
        return s == "" ? "" : char.ToUpperInvariant(s[0]) + s.Substring(1);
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
    // All that would leave the player out
    internal static Cut Outs(Prospect p, FindView v, Purse m, Told told)
    {
        Cut c = Cut.None; var d = p.More;
        bool lent = v.Way == DealWay.Loan || v.Way == DealWay.Any && d.ForLoan;
        if (v.Way != DealWay.Loan && !lent && !double.IsNaN(m.Transfer) && Fee(p) > Math.Max(0, m.Transfer)) c |= Cut.Price;
        if (v.Way == DealWay.Loan && !double.IsNaN(m.Wages) && p.Wage > Math.Max(0, m.Wages)) c |= Cut.Price;
        if (d.Back > LongOut || (told & Told.Back) == 0 && p.Injured) c |= Cut.Hurt;
        if (d.Allowed < 0) c |= Cut.Permit;
        if (d.Joins < 0) c |= Cut.Joins;
        if (v.No(p.Id)) c |= Cut.Turned;
        return c;
    }
    // What can be left out, as far as FM answers it
    internal static IEnumerable<(Cut Of, string Name)> Cuts(Told told, DealWay way)
    {
        yield return (Cut.Price, way == DealWay.Loan ? "Wage over what you have left" : "Over your transfer budget");
        yield return (Cut.Hurt, (told & Told.Back) != 0 ? "Out injured for over 2 months" : "Injured now");
        if ((told & Told.Permit) != 0) yield return (Cut.Permit, "Work permit unlikely");
        if ((told & Told.Joins) != 0) yield return (Cut.Joins, "Not interested in joining you");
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
    internal static List<T> Top<T>(IReadOnlyList<(T Who, int Score, double Price, double Age)> all, int[] w, Purse m, bool dear, int most, int others)
    {
        var r = new List<T>(); var on = new HashSet<int>();
        void Take(int[] by, int n)
        {
            foreach (int i in Enumerable.Range(0, all.Count).Where(i => dear || double.IsNaN(all[i].Price) || double.IsNaN(m.Transfer) || all[i].Price <= Math.Max(0, m.Transfer)).OrderByDescending(i => Quick(all[i].Score, all[i].Price, all[i].Age, by, m)).ThenBy(i => i).Take(n))
                if (on.Add(i)) r.Add(all[i].Who);
        }
        Take(w, most);
        if (others > 0) foreach (var (want, _) in Wants) Take(Weights(want), others);
        return r;
    }

    private static double Of100(double v) => Math.Clamp(v, 0, 100);

    // ---- the evidence ----------------------------------------------------------------------------------------------------------------------

    // One kind of it, 0 to 100; null: not known. best: the role average of our first choice
    internal static double? Evidence(int kind, Prospect p, double role, double best, FindView v, Purse m)
    {
        switch (kind)
        {
            case 0: return p.Now.Known ? Of100(p.Now.Value * 22 + 4) : null;
            case 1: return double.IsNaN(role) ? null : Of100(double.IsNaN(best) ? (role - 9.5) * 16 : 62 + (role - best) * 16);
            case 2: return p.HasData ? p.Score : null;
            case 3: return p.Could.Known ? Of100(p.Could.Value * 19 + 4 - Math.Max(0, (double.IsNaN(p.Age) ? 21 : p.Age) - 21) * 6) : null;
            default:
                double? wage = double.IsNaN(p.Wage) || double.IsNaN(m.Wages) ? null : m.Wages <= 0 ? 0 : Of100(100 - p.Wage / m.Wages * 52);
                if (v.Way == DealWay.Loan) return wage;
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
        public List<string> For = new(), Against = new(), Unknown = new();
        public bool Read => P.More.In || P.Ours;                     // FM has been asked
        public bool Dim => Read && Known < Little;                   // too little known to say
    }

    // One position, looked at for what is wanted: everybody's case, each worked out once
    internal sealed class Seek
    {
        public readonly Recruiting F; public readonly Need N; public readonly FindView V; public readonly string[] Keys; public readonly Prospect Best; public readonly double BestRole;
        private readonly Dictionary<Prospect, Case> _of = new(ReferenceEqualityComparer.Instance);
        public Seek(Recruiting f, Need n, FindView v) { F = f; N = n; V = v; Keys = FindRule.Keys(n, v); Best = RecruitRule.Here(n).FirstOrDefault(); BestRole = Best == null ? double.NaN : FindRule.Role(Best, Keys); }
        public Case Of(Prospect p) { if (!_of.TryGetValue(p, out var c)) _of[p] = c = Judge(this, p); return c; }
        // with a tick at one of their sources
        public IEnumerable<Case> In => N.Targets.Select(Of).Where(c => (c.From & V.From) != 0);
        public List<Case> Left => In.Where(c => (c.Out & V.Cuts) == 0).ToList();
        private Crowd Crowd => F.Crowds.TryGetValue(N.At.Key, out var c) ? c : null;
        private bool Whole => (V.From & Src.Leagues) != 0 && Crowd != null;             // the leagues' players are counted by the crowd, whoever else found them
        public int Checked => Whole ? Crowd.All + In.Count(c => (c.P.By & By.Data) == 0) : In.Count();
        public int From(Src s) => s == Src.Leagues && Crowd != null ? Math.Max(Crowd.All, N.Targets.Count(p => (p.By & By.Data) != 0)) : N.Targets.Count(p => (Of(p).From & s) != 0);
        public int Out(Cut c)
        {
            int n = In.Count(x => (x.Out & c) != 0);
            return c == Cut.Price && Whole && V.Way != DealWay.Loan ? n - In.Count(x => (x.Out & c) != 0 && (x.P.By & By.Data) != 0) + Crowd.Over : n;
        }
        public int Remain { get { var l = Left.Count; if (!Whole) return l; int known = In.Count(c => (c.P.By & By.Data) != 0), over = (V.Cuts & Cut.Price) != 0 && V.Way != DealWay.Loan ? Crowd.Over - In.Count(c => (c.P.By & By.Data) != 0 && (c.Out & Cut.Price) != 0) : 0; return l + Math.Max(0, Crowd.All - known - Math.Max(0, over)); } }
        public int Better => Left.Count(c => c.Better);
    }

    private static double Half(double v) => Math.Round(v * 2) / 2;
    private static bool Beats(double now, double ours, double role, double best) => now > ours || now == ours && role > best + 0.05;
    // How many of those left at a position are better than our first choice there, without anybody's reasons: for the pitch, at every change
    internal static int Better(Recruiting f, Need n, FindView v)
    {
        var o = RecruitRule.Here(n).FirstOrDefault(); var keys = Keys(n, v); double best = o == null ? double.NaN : Role(o, keys); int k = 0;
        foreach (var p in n.Targets) if (p.Now.Known && (o == null || o.Now.Known && Beats(Half(p.Now.Value), Half(o.Now.Value), Role(p, keys), best)) && (From(p) & v.From) != 0 && (Outs(p, v, f.Purse, f.Told) & v.Cuts) == 0) k++;
        return k;
    }
    private static string Small(string s) => s.ToLowerInvariant();
    internal static string Cash(double v, string sign) => OfferFigures.Short(v, sign);

    internal static Case Judge(Seek s, Prospect p)
    {
        var c = new Case { P = p, N = s.N, Role = Role(p, s.Keys), Known = KnownOf(p, s.Keys), From = From(p) };
        var (v, m, o) = (s.V, s.F.Purse, s.Best); var told = s.F.Told; var d = p.More;
        c.Out = p.Ours ? Cut.None : Outs(p, v, m, told);
        double sum = 0, of = 0;
        for (int k = 0; k < v.W.Length; k++) if (v.W[k] > 0) { sum += (Evidence(k, p, c.Role, s.BestRole, v, m) ?? Average) * v.W[k]; of += v.W[k]; }
        c.Total = of == 0 ? 50 : (int)Math.Round(Math.Clamp(sum / of, 1, 99));

        var good = new List<(double Much, string Words)>(); var bad = new List<(double Much, string Words)>();
        bool none = o == null || ReferenceEquals(o, p); string them = none ? "" : o.Last;
        // ability, beside our first choice
        double now = p.Now.Known ? Half(p.Now.Value) : double.NaN, ours = none || !o.Now.Known ? double.NaN : Half(o.Now.Value);
        if (double.IsNaN(now)) c.Unknown.Add("ability");
        else if (o == null) { c.Better = true; good.Add((9, "You have nobody in this position")); }
        else if (!double.IsNaN(ours))
        {
            if (now > ours) good.Add((9, $"Better than {them}, your best there"));
            else if (now == ours) good.Add((6, $"As good as {them}, your best there"));
            else bad.Add((now < ours - 0.5 ? 7 : 4, $"Not as good as {them} today"));
            c.Better = Beats(now, ours, c.Role, s.BestRole);
        }
        // the role
        var known = s.Keys.Select(k => (Key: k, At: Sure(d, k, out double a) ? Math.Round(a) : double.NaN)).Where(x => !double.IsNaN(x.At)).OrderByDescending(x => x.At).ToList();
        if (double.IsNaN(c.Role)) { if (d.In || p.Ours) c.Unknown.Add(known.Count == 0 ? "attributes" : "most attributes"); }
        else if (!none && !double.IsNaN(s.BestRole))
        {
            double by = c.Role - s.BestRole;
            if (by >= 0.8) good.Add((8, $"Suits the role better than {them}")); else if (by <= -0.8) bad.Add((6, $"Suits the role less than {them}"));
        }
        if (!double.IsNaN(c.Role) && known.Count > 1)
        {
            if (known[0].At >= 15) good.Add((3, $"{known[0].Key} {known[0].At:0}" + (known[1].At >= 15 ? $", {Small(known[1].Key)} {known[1].At:0}" : "")));
            if (known[^1].At <= 10 && known[^1].At <= c.Role - 2) bad.Add((3, $"{known[^1].Key} only {known[^1].At:0}"));
        }
        // the statistics
        if (p.HasData)
        {
            if (p.Score >= 70) good.Add((5, $"Top {Math.Max(1, 100 - p.Score)}% on statistics in that league")); else if (p.Score < 45) bad.Add((4, "Below average statistics in that league"));
        }
        else c.Unknown.Add(!double.IsNaN(p.Mins) && p.Mins is > 0 and < RecruitRule.ScoreMinutes ? $"statistics (only {(int)p.Mins} minutes)" : "statistics");
        if (p.Could.Known && p.Now.Known && p.Could.Value >= p.Now.Value + 1) good.Add((v.W[3] > 1 ? 8 : 4, $"Could become a {Half(p.Could.Value).ToString("0.#", Inv)} star player"));
        if (TransferPlan.GradeAt(p.Grade) >= 10) good.Add((4, $"Your scouts\u2019 grade is {p.Grade}"));
        if (p.Age >= 31) bad.Add((5, $"{p.Age:0} years old"));
        if (!p.Ours) Deal(s, p, c, good, bad);
        // how often there
        if (p.Injured) bad.Add((d.Back is < 0 or > 28 ? 10 : 5, d.Hurt != "" ? d.Back > 0 ? $"{d.Hurt}, out for {For(d.Back)}" : d.Hurt : d.Back > 0 ? $"Injured, out for {For(d.Back)}" : "Injured now"));
        if (d.Missed >= 20) bad.Add((6, $"Missed {d.Missed:0}% of matches through injury"));
        // what the scouts wrote
        foreach (string x in d.Pros.Take(4)) good.Add((2, x));
        foreach (string x in d.Cons.Take(4)) bad.Add((2, x));
        c.For = good.OrderByDescending(x => x.Much).Select(x => x.Words).Distinct().ToList(); c.Against = bad.OrderByDescending(x => x.Much).Select(x => x.Words).Distinct().ToList();
        return c;
    }
    // the fee, the wage, the contract, the move
    private static void Deal(Seek s, Prospect p, Case c, List<(double, string)> good, List<(double, string)> bad)
    {
        var (v, m, d) = (s.V, s.F.Purse, p.More); double fee = Fee(p);
        if (v.Way != DealWay.Loan)
        {
            if (p.Free || fee <= 0) good.Add((4, "No transfer fee"));
            else if (Unsold(p)) bad.Add((8, "Not for sale"));
            else if (!double.IsNaN(m.Transfer) && !double.IsNaN(fee))
            {
                if (fee > Math.Max(0, m.Transfer)) bad.Add((9, $"{Cash(fee - Math.Max(0, m.Transfer), m.Sign)} over your budget"));
                else if (fee <= m.Transfer * 0.55) good.Add((4, $"Uses {Math.Max(1, Math.Round(fee / m.Transfer * 100)):0}% of your budget"));
            }
            int left = RecruitRule.Gap(s.F.Today, p.End);
            if (!p.Free && left <= 14) good.Add((4, $"Contract ends in {RecruitRule.MonthYear(p.End)}"));
        }
        if (!double.IsNaN(m.Wages) && p.Wage > Math.Max(0, m.Wages)) bad.Add((v.Way == DealWay.Loan ? 9 : 5, m.Wages > 0 ? $"Wage is {Cash(p.Wage - m.Wages, m.Sign)} {m.Per}".TrimEnd() + " more than you have left" : "No wage budget left"));
        if (d.ForSale) good.Add((7, "On the transfer list"));
        if (d.ForLoan && v.Way != DealWay.Buy) good.Add((v.Way == DealWay.Loan ? 8 : 5, "Available on loan"));
        if (d.Joins > 0) good.Add((3, "Would like to join you")); else if (d.Joins < 0) bad.Add((10, "Not interested in joining you"));
        else if (d.Joins == null && d.In && (s.F.Told & Told.Joins) != 0) c.Unknown.Add("whether they\u2019d join");
        if (d.Allowed < 0) bad.Add((9, "Work permit unlikely"));
    }
    // "3 weeks", "5 months"
    internal static string For(int days) => days < 14 ? days == 1 ? "1 day" : $"{days} days" : days < 60 ? $"{(int)Math.Round(days / 7.0)} weeks" : $"{(int)Math.Round(days / 30.4)} months";

    // What a row says of them: two for and one against, or three for where nothing speaks against the player
    internal static (List<string> For, List<string> Against) Brief(Case c)
    {
        var against = c.Against.Take(1).ToList();
        return (c.For.Take(against.Count > 0 || c.Dim ? 2 : 3).ToList(), against);
    }

    // ---- the list ---------------------------------------------------------------------------------------------------------------------------

    // Best first; while the same is looked for it stays as it stands, and who comes later goes below. read: how far the reading of the
    // position is: once it is done the order is made anew
    internal static List<Case> Ordered(Seek s)
    {
        var v = s.V; var l = s.Left;
        string of = $"{s.N.At.Key}|{string.Join(",", v.W)}|{(int)v.From}|{(int)v.Cuts}|{(int)v.Way}|{string.Join(",", s.Keys)}|{s.N.Read}";
        if (v.OrderOf != of) { v.OrderOf = of; v.Order = l.OrderByDescending(c => c.Total).ThenByDescending(c => c.Known).ThenBy(c => c.P.P.Name, StringComparer.Ordinal).Select(c => c.P.Id).ToList(); }
        else { var on = new HashSet<string>(v.Order); v.Order.AddRange(l.Where(c => !on.Contains(c.P.Id)).OrderByDescending(c => c.Total).Select(c => c.P.Id)); }
        var at = new Dictionary<string, int>(); for (int i = 0; i < v.Order.Count; i++) at.TryAdd(v.Order[i], i);
        return l.OrderBy(c => at[c.P.Id]).ToList();
    }

    // ---- the scouts -------------------------------------------------------------------------------------------------------------------------

    internal const int NewFor = 30;                                // days a report waits to be decided on
    // The scouts' reports nobody has decided on, where we need someone most and best first
    internal static List<(Need N, Prospect P)> News(Recruiting f, FindView v) => f.Needs.SelectMany(n => n.Targets.Select(p => (N: n, P: p)))
        .Where(q => (q.P.By & (By.Scouts | By.Focus)) != 0 && (q.P.Grade != "" || q.P.Now.Known) && (q.P.Days is >= 0 and <= NewFor || q.P.Days < 0 && q.P.Grade != "") && !q.P.Listed && !v.Settled.Contains(q.P.Id) && !v.No(q.P.Id)).ToList();
    internal static int Free(Recruiting f) => f.Scouts.Count(s => RecruitRule.Work(f, s).State == 0);
    internal static List<(Need N, Prospect P)> Watched(Recruiting f) => f.Needs.SelectMany(n => n.Targets.Where(p => p.Scouted).Select(p => (n, p))).ToList();

    // "1 scout is free. Send them", "4 scouts are free. Send one"
    internal static string Spare(int n) => n <= 0 ? "" : n == 1 ? "1 scout is free" : $"{n} scouts are free";
}
