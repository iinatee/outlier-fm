using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using static Outlier.DealRule;

namespace Outlier;

// What follows from the facts of the recruitment pages: which positions need someone and why, who is a target, how a target
// stands beside ours, what a contract means for the seasons to come, what to sort out. No Unity or FM types (tests:
// RecruitRuleTests). Judgements of a deal are DealRule's, so that Targets and the talks page say the same of a player.
internal static class RecruitRule
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    internal const int MostData = 6;            // targets the data puts forward a position
    private const int DataFrom = 55;            // a data score worth a look

    // ---- words -----------------------------------------------------------------------------------------------------------------

    private static readonly HashSet<string> Small = new(StringComparer.OrdinalIgnoreCase) { "van", "der", "den", "de", "la", "le", "el", "da", "dos", "du", "von", "ter", "ten", "di", "del", "al" };

    // "Elvis van der Laan": van der Laan
    internal static string Last(string name)
    {
        var w = (name ?? "").Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (w.Length < 2) return (name ?? "").Trim();
        int i = w.Length - 1;
        while (i > 1 && Small.Contains(w[i - 1])) i--;
        return string.Join(" ", w.Skip(i));
    }

    internal static string Of(string name) => name.EndsWith("s", StringComparison.OrdinalIgnoreCase) ? name + "\u2019" : name + "\u2019s";
    private static readonly string[] Small_ = { "No", "One", "Two", "Three", "Four", "Five", "Six", "Seven", "Eight", "Nine" };
    internal static string Count(int n) => n >= 0 && n < Small_.Length ? Small_[n] : n.ToString(Inv);
    internal static string StarText(double v) => double.IsNaN(v) ? "" : Half(v).ToString("0.#", Inv) + (Half(v) == 1 ? " star" : " stars");
    private static double Half(double v) => Math.Round(v * 2) / 2;          // as the stars are drawn
    internal static string Money(double v, string sign) => double.IsNaN(v) ? "-" : (v < 0 ? "\u2212" : "") + OfferFigures.Short(Math.Abs(v), sign);
    private static readonly string[] Months = { "", "January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December" };
    internal static string MonthYear((int Year, int Month, int Day) d) => d.Year <= 0 ? "" : d.Month is >= 1 and <= 12 ? $"{Months[d.Month]} {d.Year}" : d.Year.ToString(Inv);
    private static string MonthOf((int Year, int Month, int Day) d) => d.Month is >= 1 and <= 12 ? Months[d.Month] : d.Year.ToString(Inv);
    internal static string Ago(int days) => days < 0 ? "" : days == 0 ? "Today" : days == 1 ? "1 day ago" : days < 60 ? $"{days} days ago" : $"{days / 30} months ago";
    // months from one date to the other
    internal static int Gap((int Year, int Month, int Day) from, (int Year, int Month, int Day) to) => from.Year <= 0 || to.Year <= 0 ? int.MaxValue : (to.Year - from.Year) * 12 + to.Month - from.Month;

    // The transfer window in a word: by its dates, or by the days left of it. status: FM's own word for it, where it is one
    internal static string Window((int Year, int Month, int Day) today, (int Year, int Month, int Day) from, (int Year, int Month, int Day) to, double left, string status)
    {
        static int N((int Year, int Month, int Day) d) => d.Year * 10000 + d.Month * 100 + d.Day;
        if (today.Year > 0 && from.Year > 0 && to.Year > 0)
            return N(today) > N(to) ? "Closed" : N(today) >= N(from) ? "Open" : from.Month is >= 1 and <= 12 ? $"Opens {from.Day} {Months[from.Month]}" : "Closed";
        if (status != "" && !status.Any(char.IsDigit)) return status;
        return double.IsNaN(left) ? "" : left > 0 ? "Open" : "Closed";
    }

    // The days beside it: to the window's end while it is open, else to its opening
    internal static double Days((int Year, int Month, int Day) today, (int Year, int Month, int Day) from, (int Year, int Month, int Day) to, double left)
    {
        static DateTime? D((int Year, int Month, int Day) d) { try { return d.Year > 0 ? new DateTime(d.Year, d.Month, d.Day) : null; } catch { return null; } }
        if (D(today) is not { } t || D(from) is not { } a || D(to) is not { } b) return left;
        return t > b ? double.NaN : (t < a ? a - t : b - t).TotalDays;
    }

    // FM's bits for the positions of an eleven, as the pages know them: left and right of the middle are the middle's
    internal static int Base(int mask)
    {
        int m = mask & 0x7FFD;
        if ((mask & (0x8000 | 0x10000)) != 0) m |= 16384;
        return m;
    }

    // The tactic from FM's planner: its eleven positions, two or three of one together. False: these are not an eleven's positions
    internal static bool FromPlan(Recruiting f, IReadOnlyList<(int Mask, double Lo, double Hi, string Title, string Body)> rows)
    {
        var l = rows.Select(r => (R: r, At: Posn.Of(Base(r.Mask)))).Where(r => r.At != null).ToList();
        if (l.Count != 11 || l.Count(r => r.At.Mask == 1) != 1) return false;
        f.Needs.Clear();
        foreach (var g in l.GroupBy(r => r.At.Mask))
        {
            var with = g.Where(r => new Stars(r.R.Lo, r.R.Hi).Known).ToList();
            var n = new Need { Mask = g.Key, At = g.First().At, Places = g.Count() };
            if (with.Count > 0) n.Level = new Stars(with.Average(r => r.R.Lo), with.Average(r => r.R.Hi));
            n.Title = g.Select(r => r.R.Title).FirstOrDefault(s => s != "") ?? ""; n.Body = g.Select(r => r.R.Body).FirstOrDefault(s => s != "") ?? "";
            f.Needs.Add(n);
        }
        return true;
    }

    // Stars FM is unsure of over more than two are no judgement yet
    internal static Stars Sure(double lo, double hi) => Math.Abs(hi - lo) > 4 ? default : new Stars(lo, hi);

    // ---- the positions we need ----------------------------------------------------------------------------------------------------

    // Best first: FM's stars, then what it may become, then the data score
    internal static int Better(Prospect a, Prospect b)
    {
        int c = Key(b.Now.Value).CompareTo(Key(a.Now.Value));
        if (c == 0) c = Key(b.Could.Value).CompareTo(Key(a.Could.Value));
        if (c == 0) c = b.Score.CompareTo(a.Score);
        return c != 0 ? c : string.CompareOrdinal(a.P.Name, b.P.Name);
        static double Key(double v) => double.IsNaN(v) ? -1 : v;
    }

    // The positions from our own players, when FM gives no tactic: each with a player whose best position it is
    internal static void FromPlayers(Recruiting f)
    {
        foreach (var g in f.Own.Where(p => !p.LoanOut && Posn.Of(p.Mask) != null).GroupBy(p => p.Mask))
            f.Needs.Add(new Need { Mask = g.Key, At = Posn.Of(g.Key), Places = g.Key == 16 && g.Count() > 3 ? 2 : 1 });
    }

    // Our players to their positions, each position's level, why it needs someone, and the order
    internal static void Settle(Recruiting f)
    {
        if (f.Needs.Count == 0) FromPlayers(f);
        foreach (var n in f.Needs) { n.Own.Clear(); n.Urgency = 0; }
        foreach (var p in f.Own) Posn.Nearest(f.Needs, p.Mask, Posn.Parse(p.Words))?.Own.Add(p);
        foreach (var n in f.Needs)
        {
            n.Own.Sort(Better);
            var here = Here(n);
            var best = here.Where(p => !double.IsNaN(p.Now.Value)).Take(n.Places).Select(p => p.Now.Value).ToList();
            n.Stars = n.Level.Known ? n.Level.Value : best.Count > 0 ? best.Average() : double.NaN;
        }
        var known = f.Needs.Where(n => !double.IsNaN(n.Stars)).Select(n => n.Stars).ToList();
        double team = known.Count > 0 ? known.Average() : double.NaN, low = known.Count > 0 ? known.Min() : double.NaN, high = known.Count > 0 ? known.Max() : double.NaN;
        foreach (var n in f.Needs) Judge(f, n, team, low, high);
        var order = f.Needs.OrderByDescending(n => n.Urgency).ThenBy(n => double.IsNaN(n.Stars) ? 9 : n.Stars).ThenBy(n => n.At.Mask).ToList();
        f.Needs.Clear(); f.Needs.AddRange(order);
        for (int i = 0; i < f.Needs.Count; i++)
        {
            var n = f.Needs[i];
            n.State = n.Urgency >= 1.2 && i == 0 ? 3 : n.Urgency >= 0.9 ? 2 : n.Urgency >= 0.15 ? 1 : 0;
        }
    }

    // Those who can play now: not lent to another club
    internal static List<Prospect> Here(Need n) => n.Own.Where(p => !p.LoanOut).ToList();

    private static void Judge(Recruiting f, Need n, double team, double low, double high)
    {
        var here = Here(n);
        int want = n.At.Mask == 1 ? 3 : n.Places * 2, miss = Math.Max(0, want - here.Count);
        var why = new List<(double Much, string Words)>();
        double top = here.Count > 0 ? here[0].Now.Value : double.NaN;
        if (here.Count == 0) why.Add((3, "Nobody plays here"));
        else if (miss > 0) why.Add((0.55 * miss, here.Count == 1 ? $"{Count(1)} player only, {here[0].Last}" : $"{Count(here.Count)} players for {(n.Places > 1 ? Count(n.Places).ToLowerInvariant() + " places" : "the place and its cover")}"));
        if (here.Count > 0 && here[0].Injured) why.Add((0.8, "First choice injured" + (here.Count == 1 ? ", and no cover" : "")));
        double below = double.IsNaN(team) || double.IsNaN(n.Stars) ? 0 : team - n.Stars;
        if (below > 0.01)
        {
            string s = n.Stars <= low + 0.01 ? "Your weakest position" : "Below the team\u2019s average";
            if (!double.IsNaN(top)) s += $". Nobody above {StarText(top)}";
            why.Add((below * 1.6, s));
        }
        // contracts among those who play
        var ends = here.Take(Math.Max(want, 3)).Where(p => !p.Renewed && Gap(f.Today, p.End) <= 21).ToList();
        if (ends.Count == 1) why.Add((n.Own.IndexOf(ends[0]) < n.Places ? 0.7 : 0.25, $"{Of(ends[0].Last)} contract ends in {MonthYear(ends[0].End)}"));
        else if (ends.Count > 1) why.Add((0.35 * ends.Count, $"{Count(ends.Count)} contracts end by {MonthYear(ends.OrderByDescending(p => p.End).First().End)}"));
        foreach (var (much, _) in why) n.Urgency += much;
        if (below < 0) n.Urgency += below * 0.5;                    // a strong position can wait
        if (why.Count > 0 && why.Max(w => w.Much) >= 0.15) { n.Why = why.OrderByDescending(w => w.Much).First().Words; return; }
        double second = here.Count > n.Places ? here[n.Places].Now.Value : double.NaN;
        var later = here.Where(p => p.End.Year > 0).GroupBy(p => p.End.Year).OrderByDescending(g => g.Count()).FirstOrDefault();
        n.Why = !double.IsNaN(n.Stars) && n.Stars >= high - 0.01 ? "Your strongest position"
            : !double.IsNaN(second) && top - second >= 1 ? $"{here[0].Last} is well ahead of the cover"
            : later != null && later.Count() >= 3 ? $"{Count(later.Count())} contracts end together in {later.Key}"
            : $"{Count(here.Count)} players, about the team\u2019s average";
    }

    // ---- who is a target ------------------------------------------------------------------------------------------------------------

    // One entry a player, whoever named him or her: what the later source knows is filled in where the first knew nothing
    internal static Prospect Join(Recruiting f, Prospect p)
    {
        if (!p.Known && p.Tag == null) return null;
        if (f.Own.Exists(o => Same(o, p))) return null;
        var was = f.Found.Find(o => Same(o, p));
        if (was == null) { f.Found.Add(p); return p; }
        was.By |= p.By;
        if (!was.HasData && p.HasData) { was.Score = p.Score; was.Pct = p.Pct; was.W = p.W; was.Peers = p.Peers; was.League = p.League; was.Mins = p.Mins; was.Group = p.Group; }
        if (was.Grade == "") { was.Grade = p.Grade; was.Days = p.Days; }
        if (double.IsNaN(was.Value)) { was.Lo = p.Lo; was.Hi = p.Hi; was.ValueText = p.ValueText; }
        if (double.IsNaN(was.Wage)) { was.Wage = p.Wage; was.WageText = p.WageText; }
        if (was.End.Year == 0) was.End = p.End;
        if (!was.Now.Known) { was.Now = p.Now; was.Could = p.Could; }
        if (was.Mask == 0) { was.Mask = p.Mask; was.Words = p.Words; }
        if (double.IsNaN(was.Age)) was.Age = p.Age;
        was.Listed |= p.Listed;
        return was;
    }

    internal static bool Same(Prospect a, Prospect b) => a.Id != "" && a.Id == b.Id || a.Known && b.Known && a.P.Name == b.P.Name && (a.Club.Name == b.Club.Name || a.Club.Name == "" || b.Club.Name == "");

    // The targets to their positions, best first: by the data score beside ours, the scouts' stars, their grade
    internal static void Share(Recruiting f)
    {
        foreach (var n in f.Needs) n.Targets.Clear();
        foreach (var p in f.Found) if (p.Known) Posn.Nearest(f.Needs, p.Mask, Posn.Parse(p.Words))?.Targets.Add(p);
        foreach (var n in f.Needs)
        {
            var order = n.Targets.Select(p => (P: p, V: Worthiness(n, p))).OrderByDescending(x => x.V).ThenBy(x => x.P.P.Name, StringComparer.Ordinal).ToList();
            n.Targets.Clear();
            int data = 0;
            foreach (var (p, _) in order) if (p.By != By.Data || ++data <= MostData) n.Targets.Add(p);
        }
    }

    // 0 to 1 and a little more: on one line however the player was found
    internal static double Worthiness(Need n, Prospect p)
    {
        double sum = 0, of = 0;
        void Add(double v, double w) { if (!double.IsNaN(v)) { sum += v * w; of += w; } }
        if (p.HasData) Add(p.Score / 100.0, 2);
        if (p.Now.Known) Add(p.Now.Value / 5, 1.5);
        if (p.Could.Known) Add(p.Could.Value / 5, 0.7);
        if (p.GradeAt() > 0) Add(p.GradeAt() / 13.0, 1);
        return of > 0 ? sum / of + (p.By.HasFlag(By.Shortlist) ? 0.05 : 0) : p.By.HasFlag(By.Shortlist) ? 0.3 : 0;
    }
    internal static int GradeAt(this Prospect p) => TransferPlan.GradeAt(p.Grade);

    // Whether the data puts someone forward: good enough, and better than the middle of ours of the position
    internal static bool Forward(Need n, Prospect p)
    {
        if (p.Score < DataFrom) return false;
        var ours = n.Own.Where(o => o.HasData && !o.LoanOut).Select(o => o.Score).OrderBy(v => v).ToList();
        return ours.Count == 0 || p.Score > ours[ours.Count / 2];
    }

    internal static readonly (By By, string Name, uint Ink)[] Sources =
    {
        (By.Scouts, "Scouts", 0x9DB9DA), (By.Focus, "Focus", 0x8B7AE6), (By.Shortlist, "Shortlist", 0xF6DD3B), (By.Data, "Data", 0x38C6F4), (By.Plan, "Plan", 0xF0479E),
    };
    // The word for where a player came from: the first source, "+1" for another
    internal static (string Text, uint Ink) Source(By by)
    {
        int n = 0; string s = ""; uint c = 0;
        foreach (var (b, name, ink) in Sources) if ((by & b) != 0 && n++ == 0) { s = name; c = ink; }
        return (n > 1 ? $"{s} +{n - 1}" : s, c);
    }

    // ---- beside ours ------------------------------------------------------------------------------------------------------------------

    internal sealed class Standing { public bool ByStars; public float At; public readonly List<float> Ours = new(); public int Place, Of; public double Best = double.NaN; }

    // stars: by FM's stars; else by the data score. null: one side has none
    internal static Standing Among(Need n, Prospect p, bool stars)
    {
        double V(Prospect x) => stars ? x.Now.Value : x.HasData ? x.Score : double.NaN;
        double mine = V(p), most = stars ? 5 : 100;
        var ours = n.Own.Where(o => !ReferenceEquals(o, p)).Select(V).Where(v => !double.IsNaN(v)).ToList();
        if (double.IsNaN(mine) || ours.Count == 0) return null;
        var s = new Standing { ByStars = stars, At = (float)(mine / most), Place = ours.Count(v => v > mine + 1e-6) + 1, Of = ours.Count + 1, Best = ours.Max() };
        foreach (var v in ours) s.Ours.Add((float)(v / most));
        return s;
    }
    internal static Standing Among(Need n, Prospect p) => Among(n, p, false) ?? Among(n, p, true);

    internal sealed class Row { public string Label = "", Fact = "", Word = ""; public Tone Tone; public Standing Strip; public List<(string, string)> Tip = new(); }

    // "Is It Worth It?"
    internal static List<Row> Worth(Need n, Prospect p, Purse purse, (int Year, int Month, int Day) today)
    {
        var l = new List<Row>();
        Row Add(string label, string fact, string word, Tone tone, Standing strip = null) { var r = new Row { Label = label, Fact = fact, Word = word, Tone = tone, Strip = strip }; l.Add(r); return r; }
        static string Place(Standing s) => s.Place == 1 ? $"best of {s.Of}" : $"{OfferFigures.Nth(s.Place)} of {s.Of}";
        static (string, Tone) Beside(Line x, bool later) => x.Tone switch
        {
            Tone.Great or Tone.Good => ("Better", x.Tone), Tone.Fair => ("Similar", Tone.Fair), Tone.None => ("", Tone.None), _ => (later ? "Worse now" : "Worse", x.Tone),
        };

        var ours = n.Own.Where(o => !o.LoanOut).ToList();
        var data = Among(n, p, false);
        if (!p.HasData) Add("Data score", p.NoData != "" ? p.NoData : "No match figures", "", Tone.None);
        else
        {
            var x = Quality(p.Score, ours.Where(o => o.HasData).Select(o => (double)o.Score).ToList(), p.League, "", false);
            var (w, t) = Beside(x, false);
            var r = Add("Data score", data == null ? p.Score.ToString(Inv) : $"{p.Score}, {Place(data)}", data == null ? "" : w, data == null ? Tone.None : t, data);
            if (p.League != "") r.Tip.Add(("Against", $"{p.Peers} players of the position in {p.League}"));
        }
        var stars = Among(n, p, true);
        if (!p.Now.Known) Add("Ability", p.Scouted ? "A scout is on it" : "Not scouted yet", p.Scouted ? "" : "Scout first", p.Scouted ? Tone.None : Tone.Fair);
        else
        {
            double room = p.Could.Known ? p.Could.Value - p.Now.Value : double.NaN;
            var (w, t) = Beside(Ability(p.Now.Value, ours.Select(o => o.Now.Value).ToList(), false), room >= 1);
            var r = Add("Ability", StarText(p.Now.Value) + (double.IsNaN(room) ? "" : room >= 0.5 ? $", could be {p.Could.Value.ToString("0.#", Inv)}" : ", fully grown"), stars == null ? "" : w, stars == null ? Tone.None : t, stars);
            if (stars != null) r.Tip.Add(("Beside yours", Place(stars)));
        }
        if (double.IsNaN(p.Value)) Add("Price", "Value not known", "", Tone.None);
        else
        {
            double low = double.IsNaN(p.Lo) ? p.Hi : p.Lo, over = low - purse.Transfer;
            string fact = p.ValueText != "" ? p.ValueText : Money(p.Value, purse.Sign);
            if (double.IsNaN(purse.Transfer)) Add("Price", fact, "", Tone.None);
            else Add("Price", fact, over <= 0 ? "In budget" : $"{Money(over, purse.Sign)} over", over <= 0 ? Tone.Good : Tone.Bad).Tip.Add(("Transfer budget", Money(purse.Transfer, purse.Sign)));
        }
        if (double.IsNaN(p.Wage)) Add("Wage", "Not known", "", Tone.None);
        else
        {
            var paid = ours.Where(o => !double.IsNaN(o.Wage)).Select(o => o.Wage).ToList();
            var x = WageNow(p.Wage, paid, purse.Sign, false);
            int at = paid.Count(v => v > p.Wage + 0.5) + 1;
            string fact = OfferFigures.Short(p.Wage, purse.Sign) + (purse.Per != "" ? " " + purse.Per : "") + (paid.Count > 0 ? $", {(at == 1 ? "highest" : OfferFigures.Nth(at) + " highest")} of {paid.Count + 1}" : "");
            bool too = !double.IsNaN(purse.Wages) && p.Wage > purse.Wages;
            Add("Wage", fact, too ? "Too high" : x.Word, too ? Tone.Bad : x.Tone).Tip.AddRange(x.Tip);
        }
        int left = Gap(today, p.End);
        if (p.End.Year == 0) Add("Contract", "Not known", "", Tone.None);
        else Add("Contract", $"To {MonthYear(p.End)}", left <= 12 ? "Ends soon" : left <= 24 ? "Some time left" : "Long", left <= 12 ? Tone.Good : left <= 24 ? Tone.Fair : Tone.Weak);
        if (double.IsNaN(p.Mins)) Add("Minutes", "Not known", "", Tone.None);
        else Add("Minutes", $"{Sheet.N(p.Mins)} this season", p.Mins >= 600 ? "Plays regularly" : p.Mins > 0 ? "Plays some" : "Hasn\u2019t played", p.Mins >= 600 ? Tone.Good : p.Mins > 0 ? Tone.Fair : Tone.Weak);
        var age = Age(p.Age, p.Group != "" ? p.Group : n.At.Group, p.Could.Known && p.Now.Known ? p.Could.Value - p.Now.Value : double.NaN, false);
        Add("Age", age.Fact, age.Word, age.Tone);
        return l;
    }

    // What would improve us at a position with nobody in sight
    internal static List<(string Label, string Fact, string Why)> Wanting(Need n, Purse purse)
    {
        var l = new List<(string, string, string)>();
        var here = Here(n);
        if (here.Count > 0 && !double.IsNaN(here[0].Now.Value)) l.Add(("Ability", $"{StarText(Math.Min(5, here[0].Now.Value + 0.5))} or more", $"{here[0].Last} has {here[0].Now.Value.ToString("0.#", Inv)}"));
        var best = here.Where(o => o.HasData).OrderByDescending(o => o.Score).FirstOrDefault();
        if (best != null) l.Add(("Data score", $"{Math.Min(99, best.Score + 1)} or more", $"{best.Last} has {best.Score}"));
        var (from, to) = Peak(n.At.Group);
        l.Add(("Age", $"Under {from} to grow, {from} to {to} to play now", "The best years here"));
        if (!double.IsNaN(purse.Transfer)) l.Add(purse.Transfer > 0 ? ("Price", $"Up to {Money(purse.Transfer, purse.Sign)}", "Your transfer budget") : ("Price", "A free transfer or a loan", "Nothing is left of the transfer budget"));
        if (!double.IsNaN(purse.Wages)) l.Add(purse.Wages > 0 ? ("Wage", $"Up to {Money(purse.Wages, purse.Sign)} {purse.Per}".Trim(), "What is left of the wages")
            : ("Wage", "None, until wages are freed", purse.Wages < 0 ? $"You pay {Money(-purse.Wages, purse.Sign)} {purse.Per} too much".Replace("  ", " ") : "Nothing is left of the wages"));
        return l;
    }

    // ---- contracts over the seasons --------------------------------------------------------------------------------------------------

    internal enum Bar { None, Here, Last, Loan, If }
    internal const int Seasons = 5;

    // Seasons go from July to June, or with the calendar where most contracts end in a year's last months
    internal static bool ByYear(IReadOnlyList<Prospect> own) { var e = own.Where(p => p.End.Year > 0).ToList(); return e.Count > 0 && e.Count(p => p.End.Month >= 10) * 2 > e.Count; }
    internal static int First((int Year, int Month, int Day) today, bool byYear) => byYear || today.Month >= 7 ? today.Year : today.Year - 1;
    internal static string SeasonName(int year, bool byYear) => byYear ? year.ToString(Inv) : $"{year}/{(year + 1) % 100:00}";

    // The first season a player planned now can be with us: this one while a window of it is still to come, else the next
    internal static int PlanFrom((int Year, int Month, int Day) today, bool byYear, string window)
    {
        int now = First(today, byYear);
        bool winter = byYear ? today.Month < 7 : today.Month >= 7 || today.Month == 1;
        return window == "Open" || winter ? now : now + 1;
    }

    // The season (its first year) someone's contract is the last of
    internal static int LastSeason((int Year, int Month, int Day) end, bool byYear) => byYear || end.Month >= 8 ? end.Year : end.Year - 1;

    internal static Bar[] Bars(Prospect p, int first, bool byYear)
    {
        var b = new Bar[Seasons];
        if (p.End.Year == 0) { if (!p.LoanIn) return b; b[0] = Bar.Loan; return b; }
        int last = LastSeason(p.End, byYear);
        for (int i = 0; i < Seasons && first + i <= last; i++) b[i] = first + i == last ? Bar.Last : Bar.Here;
        if (p.LoanOut || p.LoanIn) b[0] = Bar.Loan;
        if (p.LoanIn) for (int i = 1; i < Seasons; i++) b[i] = Bar.None;      // back to the own club after it
        return b;
    }

    // The lent-out players worth a row: those as good as the least of ours who are here, two a position at most
    internal static List<Prospect> Rows(Need n, out int more)
    {
        var here = Here(n);
        double floor = here.Where(p => p.Now.Known).Select(p => p.Now.Value).DefaultIfEmpty(0).Min();
        var away = n.Own.Where(p => p.LoanOut).OrderBy(p => p, Comparer<Prospect>.Create(Better)).ToList();
        var some = away.Where(p => p.Now.Known && p.Now.Value >= floor || here.Count == 0).Take(2).ToList();
        more = away.Count - some.Count;
        here.AddRange(some);
        return here;
    }

    // ---- what to sort out --------------------------------------------------------------------------------------------------------------

    internal sealed class Issue { public Need At; public string Title = "", Why = ""; public double Much; }

    internal static List<Issue> Issues(Recruiting f, int most)
    {
        var l = new List<Issue>();
        if (f.Needs.Count == 0) return l;
        static string Aim(Need n) => n.Targets.Count == 0 ? "nobody is lined up" : n.Targets.Count == 1 ? "there is one target" : $"there are {n.Targets.Count} targets";
        var weak = f.Needs.Where(n => !double.IsNaN(n.Stars)).OrderBy(n => n.Stars).ThenByDescending(n => n.Urgency).FirstOrDefault();
        foreach (var n in f.Needs)
        {
            var here = Here(n);
            var soon = here.Where(p => !p.Renewed && p.End.Year > 0 && Gap(f.Today, p.End) <= 9).OrderBy(p => p.End).ToList();
            var next = here.Where(p => !p.Renewed && p.End.Year > 0).GroupBy(p => p.End.Year).OrderBy(g => g.Key).FirstOrDefault(g => g.Count() >= 3 && Gap(f.Today, g.First().End) <= 36);
            if (here.Count == 0) l.Add(new Issue { At = n, Much = 5, Title = $"Nobody plays {n.At.Pill}", Why = Upper(Aim(n)) + "." });
            else if (ReferenceEquals(n, weak) && n.State > 0)
            {
                var first = here[0];
                l.Add(new Issue { At = n, Much = 4, Title = "Your weakest position", Why = $"{Upper(StarText(n.Stars))}, and " + (first.End.Year > 0 && Gap(f.Today, first.End) <= 33 ? $"{Of(first.Last)} contract ends in {first.End.Year}." : Aim(n) + ".") });
            }
            if (here.Count > 0 && here.Count < (n.At.Mask == 1 ? 2 : n.Places * 2 + (n.Places > 1 ? -1 : 0)) || here.Count > 0 && here.Count <= n.Places * 2 && here[0].Injured)
                l.Add(new Issue { At = n, Much = here[0].Injured ? 3.5 : 3, Title = $"Only {Count(here.Count).ToLowerInvariant()} {(here.Count == 1 ? n.At.One : n.At.Many)}", Why = here[0].Injured ? $"{here[0].Last} is injured, and {Aim(n)}." : Upper(Aim(n)) + "." });
            if (next != null) l.Add(new Issue { At = n, Much = 2.5, Title = $"{Count(next.Count())} {n.At.Many} finish in {next.Key}", Why = "Renew some before other clubs step in." });
            else foreach (var p in soon.Take(2))
                l.Add(new Issue { At = n, Much = here.IndexOf(p) < n.Places ? 3.8 : 2, Title = $"{p.Last} leaves in {MonthOf(p.End)}", Why = $"Your {Rank(here.IndexOf(p), n.At.One)}. {Upper(Aim(n))}." });
        }
        return l.OrderByDescending(i => i.Much).ThenByDescending(i => i.At.Urgency).Take(most).ToList();
    }
    private static string Rank(int i, string one) => i == 0 ? "first choice" : i < 5 ? $"{new[] { "", "second", "third", "fourth", "fifth" }[i]} {one}" : one;
    internal static string Upper(string s) => string.IsNullOrEmpty(s) ? "" : char.ToUpperInvariant(s[0]) + s.Substring(1);

    // How long the scouting money lasts at this season's rate: a month's spending, the months left, and when that is
    internal static (double Rate, double Months, string Until) Lasts(Purse p, (int Year, int Month, int Day) today)
    {
        if (double.IsNaN(p.Scouting) || double.IsNaN(p.ScoutedThisSeason) || p.ScoutedThisSeason <= 0 || today.Year <= 0) return (double.NaN, double.NaN, "");
        double gone = Math.Max(1, (today.Month + 12 - 7) % 12 + today.Day / 30.0), rate = p.ScoutedThisSeason / gone, left = Math.Max(0, p.Scouting) / rate;
        if (left >= 24) return (rate, left, "2 years and more");
        int m = (int)Math.Floor(left); var end = today.Month - 1 + m;
        return (rate, left, m == 0 ? "Less than a month" : $"{(m == 1 ? "1 month" : $"{m} months")}, to {Months[end % 12 + 1]}");
    }
    internal static string Aone(string one) => ("aeio".IndexOf(one[0]) >= 0 ? "an " : "a ") + one;

    // ---- deals -----------------------------------------------------------------------------------------------------------------------------

    internal static readonly string[] Stages = { "Offer", "Fee agreed", "Contract", "Done" };

    // From FM's words for it, and whether the talks with the player are open
    internal static int Stage(string status, bool talks)
    {
        string s = (status ?? "").ToLowerInvariant();
        bool Has(params string[] w) => w.Any(x => s.Contains(x));
        if (Has("complete", "confirmed", "signed", "agreed to join", "will join", "future transfer")) return 3;
        if (Has("contract", "terms", "medical", "work permit", "personal")) return 2;
        if (talks) return 2;
        return Has("accepted", "fee agreed", "agreed") ? 1 : 0;
    }

    internal static string AllThrough(int n) => n switch { 0 => "What your deals will do", 1 => "If it goes through", 2 => "If both go through", _ => n < 10 ? $"If all {Count(n).ToLowerInvariant()} go through" : $"If all {n} go through" };

    // The squad once every deal is done, at the position most of them are about
    internal static (Need At, int Now, int After, double AgeNow, double AgeAfter)? Effect(Recruiting f)
    {
        var at = f.Deals.Select(d => (D: d, N: Posn.Nearest(f.Needs, d.P.Mask, Posn.Parse(d.P.Words)))).Where(x => x.N != null).GroupBy(x => x.N).OrderByDescending(g => g.Count()).ThenByDescending(g => g.Key.Urgency).FirstOrDefault();
        if (at == null) return null;
        var here = Here(at.Key);
        var after = here.Where(p => !at.Any(x => !x.D.In && Same(x.D.P, p))).Concat(at.Where(x => x.D.In).Select(x => x.D.P)).ToList();
        static double Mean(List<Prospect> l) { var a = l.Where(p => !double.IsNaN(p.Age)).Select(p => p.Age).ToList(); return a.Count == 0 ? double.NaN : a.Average(); }
        return (at.Key, here.Count, after.Count, Mean(here), Mean(after));
    }
}
