using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Outlier;

// "Is It Worth It?" on the transfer and contract pages and "Can You Keep These Promises?" on the promises page (Nathan 22 Dec
// 2026 18:51: "more analysis and a better idea about whether the transfer offer is worth it. Similar with contracts"; drawings
// v6, which he picked at 19:04). The judgements without the game: each line is a fact, the word for it, and where the player
// stands among the club's own; the lines together give the verdict. DealView.cs draws them.
internal static class DealRule
{
    public enum Tone { None, Bad, Weak, Fair, Good, Great }

    public sealed class Line
    {
        public string Label = "", Fact = "", Word = "";
        public Tone Tone;
        public double Points = double.NaN, Weight = 1;   // -2 to 2; NaN: no part in the verdict
        // on a scale of 0 to 1: a range (the value, the best years), our own players, the player in question
        public double Lo = double.NaN, Hi = double.NaN, Dot = double.NaN;
        public List<double> Ticks = new();
        public List<(string Label, string Value)> Tip = new();
        public string Note = "";
    }

    public sealed class Verdict { public int Steps; public string Word = ""; public Tone Tone; }

    // ---- FM's ability stars

    // FM's star rating, the least and the most it takes a player to be worth (its MinValue and MaxValue). 11 to 20 are half stars
    // beside the first team, in gold; 1 to 10 half stars beside the youth team, in silver (FMStarRatingTemp.TryDisplayWidget takes
    // m_nonYouthConfig over 10. Until 0.15 it was read the wrong way round: a squad of silver stars, no Ability line; Nathan
    // 23 Dec 2026 16:05). The default is an unknown one.
    public readonly struct Stars
    {
        private readonly int _lo, _hi;   // one more than the value, 0: not known
        public readonly bool Youth;
        public Stars(double min, double max)
        {
            this = default;
            if (double.IsNaN(min) || double.IsNaN(max)) return;
            int lo = (int)Math.Round(min), hi = (int)Math.Round(max);
            Youth = lo <= 10 && hi <= 10;
            if (!Youth) { lo = Math.Max(lo - 10, 0); hi = Math.Max(hi - 10, 0); }
            if (lo < 0 || hi < 0 || lo > 10 || hi > 10 || (lo == 0 && hi == 0)) { Youth = false; return; }
            _lo = Math.Min(lo, hi) + 1; _hi = Math.Max(lo, hi) + 1;
        }
        // of half stars (0 to 10) worked out here, or of something else FM counts in them: in gold
        public static Stars Halves(double lo, double hi) => hi > 10 || !(hi > 0) ? new Stars(lo, hi) : new Stars(lo + 10, hi + 10);
        public bool Known => _hi > 0;
        // in stars, the middle of what it may be; NaN when unknown
        public double Value => Known ? (_lo + _hi - 2) / 4.0 : double.NaN;
        public string Key => $"*{_lo},{_hi},{Youth}";

        // FM's class for the star at a place (0 to 4): sure, perhaps, or not there, by halves
        public string Class(int at)
        {
            int sure = Math.Clamp(_lo - 1 - at * 2, 0, 2), may = Math.Clamp(_hi - 1 - at * 2, 0, 2);
            string s = sure == 2 ? "ability-max-potential-level-fullfilled"
                : sure == 1 ? (may == 2 ? "ability-half-potential-level-half" : "ability-half-potential-level-none")
                : may == 2 ? "ability-minimum-potential-level-full" : may == 1 ? "ability-minimum-potential-level-half" : "ability-minimum-potential-level-none";
            return s + (Youth ? "-youth-true" : "-youth-false");
        }
    }

    // ---- the verdict

    private static readonly string[] Worth = { "Bad Deal", "Poor Value", "Fair Deal", "Good Deal", "Great Deal" };
    private static readonly string[] Kept = { "Very Unlikely", "Unlikely", "Possible", "Likely", "Very Likely" };

    // must: the line there is no verdict without ("" for none)
    public static Verdict Judge(IReadOnlyList<Line> lines, bool promises, string must = "")
    {
        double sum = 0, of = 0; int n = 0;
        foreach (var l in lines) if (!double.IsNaN(l.Points)) { sum += l.Points * l.Weight; of += l.Weight; n++; }
        if (n < 2 || (must != "" && !lines.Any(l => l.Label == must && !double.IsNaN(l.Points)))) return new Verdict { Word = "Not Enough Known" };
        double m = sum / of;
        int step = m < -1.05 ? 1 : m < -0.3 ? 2 : m <= 0.3 ? 3 : m <= 1.25 ? 4 : 5;
        return new Verdict { Steps = step, Word = (promises ? Kept : Worth)[step - 1], Tone = (Tone)step };
    }

    // One word, one colour: what is said of the better or the worse half of a judgement has another word at its far end (in 0.15 a
    // lime "Good" stood over a green one). Short ones: beside a transfer the panel has 229 units for the fact and its word
    private static readonly Dictionary<string, string> Far = new()
    {
        ["Good"] = "Great", ["Low"] = "Very low", ["Fits"] = "Fits well", ["Spare"] = "Surplus", ["Good time"] = "Best time", ["Frees some"] = "Frees a lot",
        ["Poor"] = "Bad", ["High"] = "Too high", ["Late"] = "Too late", ["Early"] = "Too early",
    };
    private static Line Set(Line l, double points, string word)
    {
        l.Points = points;
        l.Tone = points >= 1.5 ? Tone.Great : points >= 0.75 ? Tone.Good : points > -0.75 ? Tone.Fair : points > -1.5 ? Tone.Weak : Tone.Bad;
        l.Word = l.Tone is Tone.Great or Tone.Bad && Far.TryGetValue(word, out var far) ? far : word;
        return l;
    }

    private static string N(double v, string f) => v.ToString(f, CultureInfo.InvariantCulture);
    private static string Years(int n) => n == 1 ? "1 year" : n + " years";

    // values laid on 0 to 1 with some room at both ends
    private static Func<double, double> Scale(IEnumerable<double> values, double from = double.NaN, double to = double.NaN)
    {
        var all = values.Where(v => !double.IsNaN(v)).ToList();
        double lo = all.Count == 0 ? 0 : all.Min(), hi = all.Count == 0 ? 1 : all.Max(), room = (hi - lo) * 0.12;
        if (hi <= lo) room = Math.Max(Math.Abs(hi) * 0.5, 1e-9);
        lo -= room; hi += room;
        if (!double.IsNaN(from)) lo = from;
        if (!double.IsNaN(to)) hi = Math.Max(to, hi - room);
        return v => double.IsNaN(v) ? double.NaN : Math.Clamp((v - lo) / (hi - lo), 0, 1);
    }

    // ---- the price of a transfer against FM's own range for the player's value

    // total: the fee with what the offer adds to it. selling: the bid is for a player of ours, so more is better.
    public static Line Price(double fee, double total, double lo, double hi, string sign, bool selling)
    {
        var l = new Line { Label = "Price", Weight = 3 };
        bool extras = !double.IsNaN(total) && total > (double.IsNaN(fee) ? 0 : fee) + 0.5;
        double t = extras ? total : fee;
        if (double.IsNaN(t) || t <= 0) { l.Fact = "No fee yet"; return l; }
        l.Fact = OfferFigures.Short(t, sign) + (extras ? " with add-ons" : "");
        l.Tip.Add(("Fee", OfferFigures.Short(fee, sign)));
        if (extras) l.Tip.Add(("With add-ons", OfferFigures.Short(total, sign)));
        if (double.IsNaN(lo) || double.IsNaN(hi) || hi <= 0) return l;
        double span = hi - lo, room = Math.Max(span * 0.8, hi * 0.15);
        var x = Scale(new[] { t }, Math.Max(0, Math.Min(lo - room, t * 0.96)), Math.Max(hi + room, t * 1.04));
        l.Lo = Math.Min(x(lo), 0.98); l.Hi = Math.Max(x(hi), l.Lo + 0.02); l.Dot = x(t);
        l.Tip.Add(("Transfer value", lo == hi ? OfferFigures.Short(lo, sign) : $"{OfferFigures.Short(lo, sign)} to {OfferFigures.Short(hi, sign)}"));
        double at = span > 0 ? (t - lo) / span : t < lo ? -1 : t > hi ? 2 : 0.5;
        if (selling)
            return t > hi * 1.15 ? Set(l, 2, "Good") : t > hi ? Set(l, 1, "Good") : at >= 0.35 ? Set(l, 0, "Fair") : t >= lo ? Set(l, -1, "Low") : Set(l, -2, "Too low");
        return t < lo * 0.9 ? Set(l, 2, "Bargain") : at <= 0.35 ? Set(l, 1, "Good") : t <= hi ? Set(l, 0, "Fair") : t <= hi * 1.25 ? Set(l, -1, "High") : Set(l, -2, "Too high");
    }

    // ---- among our own players of the position

    // mine and ours: data scores or star ratings, the more the better. steps: from where on the figure itself is weak, fair, good
    // and very good. It counts first, and the place among ours the more the more of them there are, up to half: second of two is
    // no poor player (a score of 88 was, in 0.13). But a figure that is very weak itself is never more than Poor, whoever else plays
    // there: a data score of 12, in red, was Fair beside three as low (0.14, Nathan's session of 23 Dec 2026).
    // The scores' steps are where their colours turn (Scale.PctFrom): red under 30, yellow from 60, green from 75.
    private static readonly double[] Scores = { 30, 40, 60, 75 }, StarSteps = { 1.5, 2.5, 3, 4 };
    private static Line Among(string label, double mine, IReadOnlyList<double> ours, double from, double to, double[] steps, bool selling)
    {
        var l = new Line { Label = label, Weight = 2 };
        if (double.IsNaN(mine)) return l;
        var with = ours.Where(v => !double.IsNaN(v)).ToList();
        var x = Scale(with.Append(mine), from, to);
        l.Dot = x(mine); l.Ticks = with.Select(x).ToList();
        double own = steps.Count(s => mine >= s - 1e-6) - 2;
        int above = with.Count(v => v > mine + 1e-6);
        double beats = with.Count == 0 ? 0 : (with.Count - above) / (double)with.Count;
        double p = above == 0 ? 2 : beats >= 0.6 ? 1 : beats >= 0.4 ? 0 : beats > 0 ? -1 : -2;
        if (with.Count == 1 && Math.Abs(p) > 1) p /= 2;   // one other to go by
        double share = with.Count switch { 0 => 0, 1 => 0.25, 2 => 0.35, _ => 0.5 };
        p = own * (1 - share) + p * share;
        // (the best of ours is missed whatever the figure: there is nobody better)
        if (own <= -2 && !(selling && above == 0)) p = Math.Min(p, -0.75);
        // for one of ours that is asked for, the best is the hardest to do without
        return selling ? Set(l, -p, p >= 1.5 ? "Key" : p >= 0.75 ? "Missed" : p > -0.75 ? "Fair" : "Spare")
            : Set(l, p, p >= 0.75 ? "Good" : p > -0.75 ? "Fair" : "Poor");
    }

    private static string Place(double mine, IReadOnlyList<double> ours)
    {
        var with = ours.Where(v => !double.IsNaN(v)).ToList();
        int at = with.Count(v => v > mine + 1e-6) + 1, of = with.Count + 1;
        return at == 1 ? $"Best of {of}" : $"{OfferFigures.Nth(at)} of {of}";
    }

    public static Line Quality(double score, IReadOnlyList<double> ours, string league, string group, bool selling)
    {
        var l = Among("Quality", score, ours, 0, 100, Scores, selling);
        bool any = ours.Any(v => !double.IsNaN(v));
        l.Fact = double.IsNaN(score) ? "Too few minutes to tell" : $"Data score {N(score, "0")}" + (any ? ", " + Lower(Place(score, ours)) : "");
        if (!double.IsNaN(score)) l.Tip.Add(("Data score", N(score, "0")));
        if (any) l.Tip.Add(("Yours", string.Join(", ", ours.Where(v => !double.IsNaN(v)).OrderByDescending(v => v).Select(v => N(v, "0")))));
        if (!double.IsNaN(score) && league != "") l.Note = $"Against {league} {group}.";
        return l;
    }

    // FM's own star rating, what our coaches and scouts make of the player beside our squad
    public static Line Ability(Stars s, IReadOnlyList<Stars> ours, bool selling)
    {
        // stars beside the youth team are no measure for the first team's
        if (s.Youth) return new Line { Label = "Ability", Fact = $"{N(s.Value, "0.#")}{(s.Value == 1 ? " star" : " stars")}, youth scale", Note = "FM rates this player beside your youth team, so these stars can't be set against the first team's." };
        return Ability(s.Value, ours.Select(o => o.Youth ? double.NaN : o.Value).ToList(), selling);
    }
    // how far a player may still come, in stars; NaN where the two aren't on one scale
    public static double Room(Stars now, Stars oneDay) => now.Youth == oneDay.Youth ? oneDay.Value - now.Value : double.NaN;

    public static Line Ability(double stars, IReadOnlyList<double> ours, bool selling)
    {
        var l = Among("Ability", stars, ours, 0, 5, StarSteps, selling);
        bool any = ours.Any(v => !double.IsNaN(v));
        string much = double.IsNaN(stars) ? "" : N(stars, "0.#") + (stars == 1 ? " star" : " stars");
        l.Fact = double.IsNaN(stars) ? "Not scouted enough" : any ? $"{much}, {Lower(Place(stars, ours))}" : much;
        if (any && !double.IsNaN(stars)) l.Tip.Add(("Yours", string.Join(", ", ours.Where(v => !double.IsNaN(v)).OrderByDescending(v => v).Select(v => N(v, "0.#")))));
        if (!double.IsNaN(stars)) l.Note = "FM's star rating, as your staff see it.";
        return l;
    }

    private static string Lower(string s) => s.Length == 0 ? s : char.ToLowerInvariant(s[0]) + s.Substring(1);

    // ---- age

    // the ages a position is played best at
    public static (int From, int To) Peak(string pos) => pos switch
    {
        "GK" => (27, 34), "CB" => (25, 31), "FB" => (24, 30), "DM" => (24, 31), "CM" => (24, 31), "AM" => (23, 29), "W" => (23, 29), "ST" => (24, 30), _ => (24, 30),
    };

    // room: how many stars the potential is over the present ability (NaN: not known)
    public static Line Age(double age, string pos, double room, bool selling)
    {
        var l = new Line { Label = "Age" };
        if (double.IsNaN(age) || age < 14) { l.Fact = "Not known"; return l; }
        var (from, to) = Peak(pos);
        int a = (int)age;
        var x = Scale(new[] { age }, 15, 40);
        l.Lo = x(from); l.Hi = x(to); l.Dot = x(age);
        l.Tip.Add(("Best years", $"{from} to {to}"));
        if (!double.IsNaN(room)) l.Tip.Add(("Room to grow", room >= 0.5 ? N(room, "0.#") + (room == 1 ? " star" : " stars") : "None"));
        double p;
        if (a < from) { l.Fact = $"{a}, best years from {from}"; p = room >= 1 ? 2 : 1; }
        else if (a <= to - 2) { l.Fact = $"{a}, at the peak until {to}"; p = 1; }
        else if (a <= to) { l.Fact = a == to ? $"{a}, last year at the peak" : $"{a}, at the peak until {to}"; p = 0; }
        else { l.Fact = $"{a}, past the peak"; p = a - to <= 2 ? -1 : -2; }
        if (selling) return Set(l, -p, p >= 1 ? "Early" : p >= 0 ? "Fair" : "Good time");
        return Set(l, p, p >= 1 ? "Good" : p >= 0 ? "Fair" : "Late");
    }

    // ---- wages

    // what a player earns now beside ours of the position (all in one currency and period)
    public static Line WageNow(double wage, IReadOnlyList<double> ours, string sign, bool selling)
    {
        var l = new Line { Label = "Wage" };
        if (double.IsNaN(wage) || wage <= 0) { l.Fact = "Not known"; return l; }
        l.Tip.Add(("Wage now", OfferFigures.Exact(wage, sign)));
        var x = Scale(ours.Append(wage), 0);
        l.Dot = x(wage); l.Ticks = ours.Select(x).ToList();
        if (ours.Count == 0) { l.Fact = OfferFigures.Exact(wage, sign) + " now"; return l; }
        double top = ours.Max(), mid = ours.OrderBy(v => v).ElementAt(ours.Count / 2);
        l.Tip.Add(("Your highest", OfferFigures.Exact(top, sign)));
        int above = ours.Count(v => v > wage + 0.5);
        l.Fact = above > 0 ? $"{OfferFigures.Nth(above + 1)} highest of {ours.Count + 1}" : wage <= top + 0.5 ? "The same as your highest" : $"{OfferFigures.Short(wage - top, sign)} above yours";
        double p = wage > top * 2 ? -2 : wage > top * 1.15 ? -1 : wage > mid ? 0 : 1;
        if (selling) return Set(l, -p, p <= -1 ? "Frees some" : p <= 0 ? "Fair" : "Small");
        return Set(l, p, p <= -1 ? "High" : p <= 0 ? "Fair" : "Low");
    }

    // the wage on offer among the whole squad's, judged by what FM says a player with that playing time earns (avg)
    public static Line WageOffer(double wage, IReadOnlyList<double> squad, IReadOnlyList<double> position, double avg, string sign, string status, bool offered)
    {
        var l = new Line { Label = "Wage", Weight = 2 };
        if (double.IsNaN(wage) || wage <= 0) { l.Fact = "No wage yet"; return l; }
        l.Tip.Add((offered ? "Wage on offer" : "Wage now", OfferFigures.Exact(wage, sign)));
        if (!double.IsNaN(avg) && avg > 0) l.Tip.Add((status == "" ? "Average for the playing time" : $"Average {Lower(status)}", OfferFigures.Exact(avg, sign)));
        var x = Scale(position.Append(wage), 0);
        l.Dot = x(wage); l.Ticks = position.Select(x).ToList();
        if (squad.Count == 0) { l.Fact = OfferFigures.Exact(wage, sign); return l; }
        var (place, of) = OfferFigures.Place(squad, wage);
        l.Fact = $"{(place == 1 ? "The highest" : OfferFigures.Nth(place) + " highest")} of {of}";
        double p;
        if (!double.IsNaN(avg) && avg > 0) { double r = wage / avg; p = r <= 0.6 ? 2 : r <= 0.9 ? 1 : r <= 1.15 ? 0 : r <= 1.5 ? -1 : -2; }
        else { double r = (place - 1) / (double)Math.Max(of - 1, 1); p = r < 0.06 ? -2 : r < 0.2 ? -1 : r < 0.5 ? 0 : r < 0.8 ? 1 : 2; }
        return Set(l, p, p >= 1 ? "Low" : p >= 0 ? "Fair" : "High");
    }

    // ---- a contract's length and what it comes to

    private static readonly string[] Month = { "January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December" };

    // now, was, to: months from year 0 (was 0: no contract with us)
    public static Line Length(int now, int was, int to, double age, string pos)
    {
        var l = new Line { Label = "Length" };
        if (to <= 0 || now <= 0 || to < now) { l.Fact = "No length yet"; return l; }
        string end = $"{Month[to % 12]} {to / 12}";
        double then = double.IsNaN(age) ? double.NaN : Math.Floor(age + (to - now) / 12.0);
        var x = Scale(new double[] { to }, now, Math.Max(to, now + 66));
        l.Dot = x(to);
        if (was > now) l.Ticks.Add(x(was));
        l.Tip.Add(("Ends", end));
        if (was > 0) l.Tip.Add(("Present contract ends", $"{Month[was % 12]} {was / 12}"));
        var (_, last) = Peak(pos);
        if (!double.IsNaN(then)) { l.Tip.Add(("Age then", N(then, "0"))); l.Tip.Add(("Best years until", last.ToString(CultureInfo.InvariantCulture))); }
        double over = double.IsNaN(then) ? 0 : then - last;   // years past the best ones when it ends
        int more = was > 0 ? to - was : 0;
        if (was > 0 && more == 0) { l.Fact = $"{end}, as it is now"; return over > 2 ? Set(l, -1, "Long") : Set(l, 0, "No gain"); }
        if (was > 0)
        {
            string much = Math.Abs(more) % 12 == 0 ? Years(Math.Abs(more) / 12) : Math.Abs(more) < 12 ? Months(Math.Abs(more)) : N(Math.Abs(more) / 12.0, "0.#") + " years";
            l.Fact = $"{much} {(more > 0 ? "more" : "less")}, to {to / 12}";
            if (more < 0) return over > 0 ? Set(l, 0, "Fair") : Set(l, -1, "Shorter");
        }
        else l.Fact = double.IsNaN(then) ? end : $"{end}, at {N(then, "0")}";
        return over <= 0 ? Set(l, 2, "Good") : over <= 1 ? Set(l, 1, "Good") : over <= 3 ? Set(l, -1, "Long") : Set(l, -2, "Too long");
    }

    private static string Months(int n) => n == 1 ? "1 month" : n + " months";

    // wages over the whole contract and what is paid at once, against what the player is worth
    public static Line Cost(double wages, double atOnce, double lo, double hi, string sign)
    {
        var l = new Line { Label = "Cost", Weight = 2 };
        if (double.IsNaN(wages) || wages <= 0) { l.Fact = "No wage yet"; return l; }
        double all = wages + (double.IsNaN(atOnce) ? 0 : atOnce);
        l.Tip.Add(("Wages in all", OfferFigures.Short(wages, sign)));
        if (atOnce > 0) l.Tip.Add(("Bonus and agent's fee", OfferFigures.Short(atOnce, sign)));
        l.Note = "Without what is paid for games, goals and trophies.";
        if (double.IsNaN(lo) || lo <= 0) { l.Fact = $"{OfferFigures.Short(all, sign)} in all"; return l; }
        l.Fact = $"{OfferFigures.Short(all, sign)} for a {OfferFigures.Short(lo, sign)} player";
        l.Tip.Add(("Transfer value", lo == hi || double.IsNaN(hi) ? OfferFigures.Short(lo, sign) : $"{OfferFigures.Short(lo, sign)} to {OfferFigures.Short(hi, sign)}"));
        double top = double.IsNaN(hi) ? lo : hi;
        var x = Scale(new[] { all, top }, 0);
        l.Lo = x(lo); l.Hi = Math.Max(x(top), l.Lo + 0.02); l.Dot = x(all);
        double r = all / lo;
        double p = r <= 0.25 ? 2 : r <= 0.6 ? 1 : r <= 1 ? 0 : r <= 2 ? -1 : -2;
        return Set(l, p, p >= 1 ? "Low" : p >= 0 ? "Fair" : "High");
    }

    // ---- promises of playing time

    // FM's playing times and the share of the minutes each expects at the least (its names in English; NaN for one not known)
    private static readonly Dictionary<string, double> Needs = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Star Player"] = 0.8, ["Important Player"] = 0.7, ["Regular Starter"] = 0.55, ["First-Choice Goalkeeper"] = 0.8, ["First Choice Goalkeeper"] = 0.8,
        ["Squad Player"] = 0.3, ["Impact Sub"] = 0.15, ["Cup Goalkeeper"] = 0.08, ["Backup Goalkeeper"] = 0, ["Fringe Player"] = 0.08, ["Backup"] = 0.05, ["Emergency Backup"] = 0,
        ["Breakthrough Prospect"] = 0.15, ["Hot Prospect"] = 0.05, ["Future Prospect"] = 0, ["Youngster"] = 0, ["Surplus To Requirements"] = 0,
    };
    public static double Need(string status) => Needs.TryGetValue((status ?? "").Trim(), out double v) ? v : double.NaN;

    // how many of a position start a match
    public static int Starters(string pos) => pos is "CB" or "FB" or "CM" or "W" ? 2 : 1;

    // share: of the minutes most played by anyone in the squad
    public static Line Minutes(string label, double share, string status, bool next)
    {
        var l = new Line { Label = label, Weight = next ? 1 : 2 };
        double need = Need(status);
        if (double.IsNaN(share)) { l.Fact = "Not known"; return l; }
        var x = Scale(new[] { share }, 0, 1);
        l.Dot = x(share);
        string now = $"{N(share * 100, "0")}%";
        l.Tip.Add(("Minutes so far", now));
        l.Fact = $"{now} of the minutes so far";
        if (double.IsNaN(need)) return l;
        l.Lo = x(need); l.Hi = 1;
        l.Tip.Add(($"{status} expects", need == 0 ? "None" : $"{N(need * 100, "0")}% or more"));
        l.Note = "Of the most minutes any of your players has had.";
        double by = share - need;
        if (next) l.Fact = by >= 0 ? "Enough minutes already" : $"{N(-by * 100, "0")}% more minutes needed";
        return by >= 0.1 ? Set(l, 2, "Fits") : by >= 0 ? Set(l, 1, "Fits") : by >= -0.15 ? Set(l, -1, "Stretch") : Set(l, -2, "Too much");
    }

    // others of the position who were promised at least as much, for the places there are
    public static Line Rivals(string status, string pos, IReadOnlyList<(string Status, double Share)> others, double share)
    {
        var l = new Line { Label = "Rivals", Weight = 1 };
        double need = Need(status);
        var x = Scale(others.Select(o => o.Share).Append(share), 0, 1);
        l.Ticks = others.Where(o => !double.IsNaN(o.Share)).Select(o => x(o.Share)).ToList();
        l.Dot = x(share);
        if (double.IsNaN(need)) { l.Fact = others.Count == 0 ? "No one else" : $"{others.Count} other{(others.Count == 1 ? "" : "s")}"; return l; }
        bool starts = need >= 0.5;
        int n = others.Count(o => starts ? Need(o.Status) >= 0.5 : Need(o.Status) >= need);
        int places = Starters(pos);
        l.Fact = n == 0 ? (starts ? "No other regular starter" : "No one above") : starts ? $"{n} other regular starter{(n == 1 ? "" : "s")}" : $"{n} other{(n == 1 ? "" : "s")} promised as much";
        l.Tip.Add(("Places in the team", places.ToString(CultureInfo.InvariantCulture)));
        l.Tip.Add((starts ? "Others promised a start" : "Others promised as much", n.ToString(CultureInfo.InvariantCulture)));
        if (!starts) return Set(l, n <= places * 2 ? 1 : 0, n <= places * 2 ? "Fits" : "Watch");
        return n < places ? Set(l, n == 0 ? 2 : 1, "Fits") : n == places ? Set(l, 0, "Watch") : Set(l, -1, "Crowded");
    }
}
