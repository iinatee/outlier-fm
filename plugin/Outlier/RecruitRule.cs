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
    private const int DataFrom = 65;            // a data score worth a look: better than about two in three of the position in the league (55 on the scale before 0.13)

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
    // As FM writes it, so that the club's money reads the same here as in FM's Finances
    internal static string Money(double v, string sign) => double.IsNaN(v) ? "-" : (v < 0 ? "\u2212" : "") + OfferFigures.Exact(Math.Abs(v), sign);
    // What FM says of a player's value where it is no amount ("Not for sale")
    internal static string Unpriced(Prospect p) => p.ValueText.Any(char.IsLetter) ? p.ValueText : "Value not known";
    private static readonly string[] Months = { "", "January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December" };
    internal static string MonthYear((int Year, int Month, int Day) d) => d.Year <= 0 ? "" : d.Month is >= 1 and <= 12 ? $"{Months[d.Month]} {d.Year}" : d.Year.ToString(Inv);
    internal static string Ago(int days) => days < 0 ? "" : days == 0 ? "Today" : days == 1 ? "1 day ago" : days < 60 ? $"{days} days ago" : $"{days / 30} months ago";
    // FM's words for how old a report is: "12", "12 days", "Today". -1: it says nothing of the kind
    internal static int DaysOld(string s)
    {
        s = (s ?? "").Trim().ToLowerInvariant();
        if (s == "" || s[0] == '-' || s.Contains('{')) return -1;
        if (s.Contains("today")) return 0;
        if (s.Contains("yesterday")) return 1;
        string n = new(s.SkipWhile(c => !char.IsDigit(c)).TakeWhile(c => char.IsDigit(c) || c is ',' or '.').Where(char.IsDigit).ToArray());
        if (n == "" || !int.TryParse(n, out int d)) return -1;
        d *= s.Contains("year") ? 365 : s.Contains("month") ? 30 : s.Contains("week") ? 7 : 1;
        return d < 5000 ? d : -1;
    }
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
        if (here.Count == 0) why.Add((3, "No players in this position"));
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

    // One entry a player of ours: FM's list of the squad has some who are out on loan too, and its list of those has them again
    internal static void Ours(Recruiting f, Prospect p)
    {
        int i = f.Own.FindIndex(o => o.Id != "" && p.Id != "" ? o.Id == p.Id : Same(o, p));
        if (i < 0) { f.Own.Add(p); return; }
        if (f.Own[i].LoanOut && !p.LoanOut) { p.LoanOut = true; f.Own[i] = p; }      // the squad's says more
        else f.Own[i].LoanOut |= p.LoanOut;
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
        (By.Scouts, "Scouts", 0x9DB9DA), (By.Focus, "Focus", 0x8B7AE6), (By.Shortlist, "Shortlist", 0xF6DD3B), (By.Data, "Data", 0x38C6F4),
    };
    // The word for where a player came from: the first source, "+1" for another
    internal static (string Text, uint Ink) Source(By by)
    {
        int n = 0; string s = ""; uint c = 0;
        foreach (var (b, name, ink) in Sources) if ((by & b) != 0 && n++ == 0) { s = name; c = ink; }
        return (n > 1 ? $"{s} +{n - 1}" : s, c);
    }

    // ---- beside ours ------------------------------------------------------------------------------------------------------------------

    // Why there is no data score yet (Prospect.NoData)
    internal const string Reading = "Being read", NoLeague = "No figures for the league";

    // What stands for the data score, and why where it is none. After 0.55 (owner 1 Jan 2027: "data scores seem bugged still - some
    // just aren't showing"): an empty place looks like a fault, so it has the minutes played, or says that it comes
    internal static (string Text, string Why) ScoreCell(Prospect p)
    {
        if (p.HasData) return (p.Score.ToString(Inv), "");
        if (p.NoData == Reading) return ("\u2026", "The players of this league are being read.");
        if (!double.IsNaN(p.Mins) && p.Mins >= 0 && p.Mins < ScoreMinutes)
        {
            int m = (int)p.Mins;
            return ($"{m} min", $"{(m == 0 ? "No league minutes" : m == 1 ? "1 league minute" : $"{m} league minutes")} this season. A data score needs {ScoreMinutes}.");
        }
        return ("-", p.NoData == NoLeague ? "FM has no match figures for this league." : "FM has no match figures for this player.");
    }
    internal const int ScoreMinutes = 300;      // League.MinMinutes
    private static string NoScore(Prospect p) => p.NoData == Reading ? "Being read" : !double.IsNaN(p.Mins) && p.Mins >= 0 && p.Mins < ScoreMinutes ? $"{(int)p.Mins} league minutes, {ScoreMinutes} needed" : "No match figures";

    // Whose league is read next for the scores: the one chosen, then those of the position on the page, then where we need someone most.
    // league: null for who waits for nothing, "" for who FM names no league of. Null: nobody waits
    internal static string NextLeague(Recruiting f, string sel, string pos, Func<Prospect, string> league)
    {
        var l = new List<Prospect>();
        if (sel != "" && f.Found.Find(p => p.Id == sel) is { } one) l.Add(one);
        if (f.Of(pos) is { } n) l.AddRange(n.Targets);
        foreach (var q in f.Needs) l.AddRange(q.Targets);
        return l.Concat(f.Found).Select(league).FirstOrDefault(s => s != null);
    }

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
        if (!p.HasData) Add("Data score", NoScore(p), "", Tone.None).Tip.Add(("", ScoreCell(p).Why));
        else
        {
            var x = Quality(p.Score, ours.Where(o => o.HasData).Select(o => (double)o.Score).ToList(), p.League, "", false);
            var (w, t) = Beside(x, false);
            var r = Add("Data score", data == null ? p.Score.ToString(Inv) : $"{p.Score}, {Place(data)}", data == null ? "" : w, data == null ? Tone.None : t, data);
            if (p.League != "") r.Tip.Add(("Against", $"{p.Peers} players of the position in {p.League}"));
        }
        var stars = Among(n, p, true);
        if (!p.Now.Known) Add("Ability", p.Scouted ? "Being scouted" : "Not scouted yet", p.Scouted ? "" : "Needs report", p.Scouted ? Tone.None : Tone.Fair);
        else
        {
            double room = p.Could.Known ? p.Could.Value - p.Now.Value : double.NaN;
            var (w, t) = Beside(Ability(p.Now.Value, ours.Select(o => o.Now.Value).ToList(), false), room >= 1);
            var r = Add("Ability", StarText(p.Now.Value) + (double.IsNaN(room) ? "" : room >= 0.5 ? $", could be {p.Could.Value.ToString("0.#", Inv)}" : ", no potential left"), stars == null ? "" : w, stars == null ? Tone.None : t, stars);
            if (stars != null) r.Tip.Add(("Compared with yours", Place(stars)));
        }
        if (double.IsNaN(p.Value)) Add("Price", Unpriced(p), "", Tone.None);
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
        else Add("Minutes", $"{Sheet.N(p.Mins)} this season", p.Mins >= 600 ? "Regular" : p.Mins > 0 ? "Occasional" : "No minutes", p.Mins >= 600 ? Tone.Good : p.Mins > 0 ? Tone.Fair : Tone.Weak);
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
        l.Add(("Age", $"Under {from} for the future, {from} to {to} for now", "Peak age for this position"));
        if (!double.IsNaN(purse.Transfer)) l.Add(purse.Transfer > 0 ? ("Price", $"Up to {Money(purse.Transfer, purse.Sign)}", "Your transfer budget") : ("Price", "Free transfer or loan", "No transfer budget left"));
        if (!double.IsNaN(purse.Wages)) l.Add(purse.Wages > 0 ? ("Wage", $"Up to {Money(purse.Wages, purse.Sign)} {purse.Per}".Trim(), "Wage budget left")
            : ("Wage", "None, until wages are freed", purse.Wages < 0 ? $"{Money(-purse.Wages, purse.Sign)} {purse.Per} over budget".Replace("  ", " ") : "No wage budget left"));
        return l;
    }

    // What a scout is doing: the focuses FM says the scout is on, else those that name the scout and aren't finished. Free is said only
    // where FM has answered: 2 at work, 1 on a focus that hasn't begun, 0 free, -1 not known
    internal static (string Text, int State) Work(Recruiting f, Spotter s)
    {
        var mine = f.Hunts.Where(h => !h.Done && s.P.Is && h.Who.Contains(s.P.Name, StringComparison.OrdinalIgnoreCase)).ToList();
        bool begun = mine.Exists(h => !h.State.Contains("not started", StringComparison.OrdinalIgnoreCase));
        var on = s.On.Where(x => x != "" && !f.Hunts.Exists(h => h.Done && h.Name == x)).Distinct().ToList();
        if (on.Count == 0) on = mine.OrderBy(h => h.State.Contains("not started", StringComparison.OrdinalIgnoreCase)).Select(h => h.Name).Where(x => x != "").Distinct().ToList();
        if (on.Count > 0) return (on.Count == 1 ? on[0] : $"{on[0]} +{on.Count - 1}", begun || mine.Count == 0 ? 2 : 1);
        if (s.Tasks > 0) return (s.Tasks == 1 ? "1 focus" : $"{s.Tasks} focuses", 2);
        bool named = f.HuntsIn && f.Hunts.All(h => h.Done || h.Who != "");
        return s.Tasks == 0 || named ? ("Free", 0) : ("Not known", -1);
    }

    // How long the scouting money lasts at this season's rate: a month's spending, the months left, and when that is
    internal static (double Rate, double Months, string Until) Lasts(Purse p, (int Year, int Month, int Day) today)
    {
        if (double.IsNaN(p.Scouting) || double.IsNaN(p.ScoutedThisSeason) || p.ScoutedThisSeason <= 0 || today.Year <= 0) return (double.NaN, double.NaN, "");
        double gone = Math.Max(1, (today.Month + 12 - 7) % 12 + today.Day / 30.0), rate = p.ScoutedThisSeason / gone, left = Math.Max(0, p.Scouting) / rate;
        if (left >= 24) return (rate, left, "2 years and more");
        int m = (int)Math.Floor(left); var end = today.Month - 1 + m;
        return (rate, left, m == 0 ? "Less than a month" : $"{(m == 1 ? "1 month" : $"{m} months")}, to {Months[end % 12 + 1]}");
    }
    internal static string Upper(string s) => string.IsNullOrEmpty(s) ? "" : char.ToUpperInvariant(s[0]) + s.Substring(1);
    internal static string Aone(string one) => ("aeio".IndexOf(one[0]) >= 0 ? "an " : "a ") + one;

    // ---- transfer offers -------------------------------------------------------------------------------------------------------------------

    internal static readonly string[] Stages = { "Offer", "Fee agreed", "Contract", "Joins" };

    // How far an offer is. Step: into Stages. Over: nothing more comes of it. Says: what is happening, in a sentence; Next: what is to
    // happen after that, or whose turn it is
    internal sealed class Track { public int Step; public bool Over; public string Says = "", Brief = "", Next = ""; }

    // By FM's number for it (1, 2 made and waiting, 3 accepted, 4 to 6 turned down, called off or withdrawn, 8 terms being talked, 9 work permit
    // asked for, 10 contract sent, 11 contract agreed, 12 a move to come, 13 contract turned down, 14 no work permit), whatever the game's
    // language; by its words where it gives no number
    internal static Track Where(Dealing d, string opens = "")
    {
        string c = d.Club.Is ? d.Club.Name : "the club", C = Upper(c);
        Track R(int step, string says, string brief = "", string next = "", bool over = false) => new() { Step = step, Says = says, Brief = brief == "" ? says : brief, Next = next, Over = over };
        // answered, and FM hasn't shown yet what came of it (Replies)
        switch (d.Reply)
        {
            case Reply.Accepted: return R(1, d.In ? $"You accepted the new terms from {c}" : $"You accepted the offer from {c}", "You accepted", d.In ? "Next: agree a contract with the player" : "Next: the club agrees a contract with the player");
            case Reply.Stalled: return R(0, $"You asked {c} to wait", "You stalled");
            case Reply.Rejected: return R(0, d.In ? $"You rejected the new terms from {c}" : $"You rejected the offer from {c}", "You rejected", "", d.Left);
            case Reply.Ended: return R(0, d.In ? $"You withdrew your offer to {c}" : $"You called off the deal with {c}", d.In ? "You withdrew" : "You called it off", "", d.Left);
        }
        string joins = d.In ? "The player joins" : "The player leaves", when = opens.StartsWith("Opens ", StringComparison.Ordinal) ? $"{joins} when the window opens on {opens.Substring(6)}" : $"{joins} as soon as it is signed";
        switch (d.Code)
        {
            case 1: case 2:
                if (d.Answer) return R(0, d.In ? $"{C} answered with new terms" : $"{C} made you an offer", d.In ? "Sent new terms" : "Made you an offer", d.In ? "Accept or negotiate the new terms" : "Accept, negotiate or reject");
                return R(0, $"Waiting for {c} to answer", "Waiting for the club to answer", d.In ? "Next: agree a contract with the player" : "Next: the club agrees a contract with the player");
            case 3: return d.In ? R(1, $"{C} accepted the fee", "Fee accepted", "Agree a contract with the player") : R(1, $"You accepted the offer from {c}", "Offer accepted", "The club agrees a contract with the player");
            case 8: return R(2, d.In ? "You are in contract talks with the player" : $"{C} and the player are in contract talks", "In contract talks", when);
            case 9: return R(2, "Waiting for a work permit", "Work permit asked for", when);
            case 10: return R(2, "Waiting for the player to answer the contract", "Waiting for the player", when);
            case 11: return R(3, "The player accepted the contract", "Contract accepted", when);
            case 12: return R(3, "Deal agreed", "", when);
            case 13: return R(2, "The player rejected the contract", "Contract rejected", "", true);
            case 14: return R(2, "Work permit refused", "", "", true);
            case 4: case 5: case 6: return R(0, d.Status != "" ? Upper(d.Status) : "Offer withdrawn", "", "", true);
        }
        int step = Stage(d.Status);
        return R(step, d.Answer ? (d.In ? $"{C} answered with new terms" : $"{C} made you an offer") : d.Status != "" ? Upper(d.Status) : "In progress", d.Answer ? (d.In ? "Sent new terms" : "Made you an offer") : "", "");
    }

    // From FM's words for it alone
    internal static int Stage(string status)
    {
        string s = (status ?? "").ToLowerInvariant();
        bool Has(params string[] w) => w.Any(x => s.Contains(x));
        if (Has("complete", "confirmed", "signed", "agreed to join", "will join", "future transfer")) return 3;
        if (Has("contract", "terms", "medical", "work permit", "personal")) return 2;
        return Has("accepted", "fee agreed", "agreed") ? 1 : 0;
    }

    // It still waits for our answer. What was read before one was given goes on saying so (Replies)
    internal static bool Waits(Dealing d) => d.Answer && d.Reply == Reply.None;
    // It was made to us, answered or not: its answers stay in their places
    internal static bool Asked(Dealing d) => d.Answer || d.Reply is Reply.Accepted or Reply.Stalled or Reply.Rejected;
    // What stands in place of the button once its answer is given
    internal static string Word(Reply r, bool into) => r switch { Reply.Accepted => "Accepted", Reply.Stalled => "Stalled", Reply.Rejected => "Rejected", Reply.Ended => into ? "Withdrawn" : "Called Off", _ => "" };

    // Offers as they are listed: where they stood, while the page is open; else those that need an answer first, then the furthest on, those that came to nothing last
    internal static List<Dealing> Ordered(IEnumerable<Dealing> l) => l.OrderBy(d => d.Place).ThenBy(d => Where(d).Over).ThenByDescending(Waits).ThenByDescending(d => Where(d).Step).ThenByDescending(d => double.IsNaN(d.Sum) ? 0 : d.Sum).ToList();
    // All the offers for one player together (owner 23 Dec 05:07 "I need to see all of the offers for each single player at once")
    // (Answer: one of them waits for ours; Asked: so it did when the page was opened)
    internal sealed class Batch { public string Key = ""; public bool In, Answer, Asked; public Prospect P; public List<Dealing> Offers; }
    internal static List<Batch> ByPlayer(IEnumerable<Dealing> l)
    {
        var r = new List<Batch>();
        foreach (var d in Ordered(l))
        {
            var b = r.Find(x => x.In == d.In && (ReferenceEquals(x.P, d.P) || Same(x.P, d.P)));
            if (b == null) r.Add(b = new Batch { Key = (d.In ? "in:" : "out:") + (d.P.Id != "" ? d.P.Id : d.P.Known ? d.P.P.Name : d.Id), In = d.In, P = d.P, Offers = new() });
            b.Offers.Add(d); b.Answer |= Waits(d); b.Asked |= Asked(d) || d.Kept;
        }
        return r;
    }
    internal static List<Dealing> Alive(Recruiting f) => f.Deals.Where(d => !Where(d).Over).ToList();

    // The fee beside what the player is worth: good for us or not
    internal static (string Word, Tone Tone) Fee(Dealing d)
    {
        double lo = d.P.Lo, hi = double.IsNaN(d.P.Hi) ? d.P.Lo : d.P.Hi;
        if (double.IsNaN(lo)) lo = hi;
        if (d.Loan || double.IsNaN(d.Sum) || double.IsNaN(lo)) return ("", Tone.None);
        return d.Sum < lo * 0.995 ? ("Below value", d.In ? Tone.Great : Tone.Bad) : d.Sum > hi * 1.005 ? ("Above value", d.In ? Tone.Weak : Tone.Great) : ("In line with value", Tone.None);
    }

    // What one offer does to the money, on its own. Wage: what the player is paid today, where no contract is agreed yet
    internal static (double Budget, double Wages) Does(Dealing d, Purse p)
    {
        double keeps = double.IsNaN(p.KeepsPercent) ? double.NaN : p.KeepsPercent / 100, wage = double.IsNaN(d.Wage) ? d.P.Wage : d.Wage;
        return (d.Loan ? double.NaN : d.In ? -d.Sum : d.Sum * keeps, d.In ? -wage : wage);
    }

    // The money with every offer done, each as its own panel counts it. Not known where one of them isn't, or where two are for the same player: only one of
    // those can go through. (FM's own sums were shown here until 0.48.1. They leave out what a sale brings, and for the wages said the same whichever player came or went)
    internal static (double Budget, double Wages) Through(Recruiting f)
    {
        var l = Alive(f); double budget = f.Purse.Transfer, wages = f.Purse.Wages;
        if (l.Count == 0 || ByPlayer(l).Exists(b => b.Offers.Count > 1)) return (double.NaN, double.NaN);
        foreach (var d in l) { var (cost, pay) = Does(d, f.Purse); budget += cost; wages += pay; }
        return (budget, wages);
    }

    internal static string AllThrough(int n) => n switch { 0 => "Effect of pending deals", 1 => "If completed", 2 => "If both are completed", _ => n < 10 ? $"If all {Count(n).ToLowerInvariant()} are completed" : $"If all {n} are completed" };
}
