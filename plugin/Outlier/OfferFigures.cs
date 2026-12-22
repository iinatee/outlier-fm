using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Outlier;

// The arithmetic behind the negotiation screens' figures (no Unity or FM types: tested in Outlier.Tests).
// FM hands wages and fees over as text in the player's own currency and pay period ("£7.5K p/w", "€400K p/a"). They are
// compared only with others in the same period, so nothing here depends on the period's name or the game's language.
internal static class OfferFigures
{
    private static readonly Regex Tag = new("<[^>]*>");
    // sign or letters before the digits, the digits with their separators, then a magnitude letter that ends a word
    private const string Amount = @"(?<cur>[^\d\s\-–—]{0,4})\s?(?<num>\d[\d.,]*)(?<mag>\p{L}*)";
    private static readonly Regex One = new("^" + Amount + @"(?:\s+(?<unit>\D+))?$", RegexOptions.CultureInvariant);
    private static readonly Regex Many = new(Amount, RegexOptions.CultureInvariant);

    public static bool Money(string text, out double value, out string unit)
    {
        value = double.NaN; unit = "";
        if (string.IsNullOrWhiteSpace(text)) return false;
        var m = One.Match(Clean(text));
        if (!m.Success || !Amt(m, out value)) return false;
        unit = m.Groups["unit"].Value.Trim().ToLowerInvariant();
        return true;
    }

    // "£4M - £6M", "£4M to £6M" or a single "£5M" (both ends)
    public static bool Range(string text, out double lo, out double hi)
    {
        lo = hi = double.NaN;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var ms = Many.Matches(Clean(text));
        if (ms.Count is < 1 or > 2 || !Amt(ms[0], out lo) || !Amt(ms[ms.Count - 1], out hi)) return false;
        return lo <= hi;
    }

    private static string Clean(string s) => Tag.Replace(s, "").Replace('\u00a0', ' ').Replace('\u202f', ' ').Trim();

    private static bool Amt(Match m, out double v)
    {
        v = double.NaN;
        double mul;
        switch (m.Groups["mag"].Value.ToUpperInvariant())
        {
            case "": mul = 1; break;
            case "K": mul = 1e3; break;
            case "M": mul = 1e6; break;
            case "B": case "BN": mul = 1e9; break;
            default: return false;
        }
        string n = m.Groups["num"].Value.TrimEnd('.', ',');
        int at = n.LastIndexOfAny(new[] { '.', ',' });
        // with a magnitude the last separator is the decimal point; without one, separators before three digits group thousands
        bool dec = at >= 0 && (mul > 1 || n.Length - at - 1 != 3);
        string whole = (dec ? n.Substring(0, at) : n).Replace(",", "").Replace(".", "");
        string all = dec ? whole + "." + n.Substring(at + 1) : whole;
        if (!double.TryParse(all, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var x)) return false;
        v = x * mul;
        return true;
    }

    // Each text's amount, null where it is no money or is paid over another period than most (counted in left)
    public static double?[] SamePeriod(IReadOnlyList<string> texts, out string unit, out int left)
    {
        var got = new double?[texts.Count];
        var units = new string[texts.Count];
        var count = new Dictionary<string, int>();
        for (int i = 0; i < texts.Count; i++)
            if (Money(texts[i], out var v, out var u)) { got[i] = v; units[i] = u; count[u] = count.TryGetValue(u, out var c) ? c + 1 : 1; }
        unit = ""; int best = 0; left = 0;
        foreach (var kv in count) if (kv.Value > best) { best = kv.Value; unit = kv.Key; }
        for (int i = 0; i < got.Length; i++) if (got[i] != null && units[i] != unit) { got[i] = null; left++; }
        return got;
    }

    // The offer's place among the others' wages (1 = highest) and how many there are with it
    public static (int Place, int Of) Place(IReadOnlyList<double> others, double offer)
    {
        int above = 0;
        for (int i = 0; i < others.Count; i++) if (others[i] > offer) above++;
        return (above + 1, others.Count + 1);
    }

    private static readonly Regex Term = new(@"(\p{L}{3})\p{L}*\.?\s+(\d{4})\s*[-\u2013]\s*(\p{L}{3})\p{L}*\.?\s+(\d{4})", RegexOptions.CultureInvariant);
    private const string Months = "janfebmaraprmayjunjulaugsepoctnovdec";

    // "5 years (Oct 2033 - Jun 2038)": the first and last month of the contract, counted in months from year 0
    public static bool Length(string text, out int from, out int to)
    {
        from = to = 0;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var m = Term.Match(Clean(text));
        if (!m.Success || !Month(m.Groups[1].Value, m.Groups[2].Value, out from) || !Month(m.Groups[3].Value, m.Groups[4].Value, out to)) return false;
        return to >= from;
    }

    private static bool Month(string name, string year, out int at)
    {
        int i = Months.IndexOf(name.ToLowerInvariant(), StringComparison.Ordinal);
        at = i < 0 || i % 3 != 0 ? 0 : int.Parse(year, CultureInfo.InvariantCulture) * 12 + i / 3;
        return at > 0;
    }

    // What the wage costs in each season of the contract. A season is the twelve months up to the month the contract ends
    // in (June, or December where seasons follow the year); the first one is only what is left of it. The yearly rise is
    // paid from the second season on.
    public static List<(string Season, double Cost, double Weekly)> Seasons(double weekly, double risePct, int from, int to)
    {
        var all = new List<(string, double, double)>();
        if (double.IsNaN(weekly) || weekly < 0 || to < from || to - from > 12 * 12) return all;
        int n = (to - from) / 12 + 1, endMonth = to % 12;
        double w = weekly, rise = double.IsNaN(risePct) ? 0 : risePct / 100;
        for (int i = 0; i < n; i++)
        {
            int last = to - 12 * (n - 1 - i), first = Math.Max(from, last - 11);
            int y = last / 12;
            string name = endMonth == 11 ? y.ToString(CultureInfo.InvariantCulture) : $"{(y - 1) % 100:00}/{y % 100:00}";
            all.Add((name, w * (last - first + 1) * 52 / 12, w));
            w *= 1 + rise;
        }
        return all;
    }

    // "10%" (NaN without a figure)
    public static double Percent(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return double.NaN;
        var m = Regex.Match(Clean(text), @"(\d+(?:[.,]\d+)?)\s*%");
        return m.Success && double.TryParse(m.Groups[1].Value.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var v) ? v : double.NaN;
    }

    // An amount as FM writes it: £850, £33.5K, £1.2M (the currency sign is the one in FM's own texts)
    public static string Short(double v, string sign)
    {
        if (double.IsNaN(v)) return "-";
        double a = Math.Abs(v);
        string n = a >= 999.5e3 ? (a / 1e6).ToString(a >= 99.5e6 ? "0" : "0.#", CultureInfo.InvariantCulture) + "M"
                 : a >= 1e3 ? (a / 1e3).ToString(a >= 99.5e3 ? "0" : "0.#", CultureInfo.InvariantCulture) + "K"
                 : a.ToString("0", CultureInfo.InvariantCulture);
        return (v < 0 ? "-" : "") + sign + n;
    }

    // The same as FM itself writes it: £17.25K, £3.6K, £104M
    public static string Exact(double v, string sign)
    {
        if (double.IsNaN(v)) return "-";
        double a = Math.Abs(v);
        string n = a >= 999.995e3 ? (a / 1e6).ToString("0.##", CultureInfo.InvariantCulture) + "M"
                 : a >= 1e3 ? (a / 1e3).ToString("0.##", CultureInfo.InvariantCulture) + "K"
                 : a.ToString("0", CultureInfo.InvariantCulture);
        return (v < 0 ? "-" : "") + sign + n;
    }

    // The currency sign in front of the figure in one of FM's texts ("" without one)
    public static string Sign(string text)
    {
        var m = Regex.Match(Clean(text ?? ""), @"^\s*(\D{1,4}?)\s*\d");
        return m.Success ? m.Groups[1].Value : "";
    }

    // The end of an axis that holds max, a round figure, and the equal steps it is cut into (3 to 6)
    public static double AxisTop(double max) => Axis(max).Top;
    public static (double Top, int Steps) Axis(double max)
    {
        if (double.IsNaN(max) || max <= 0) return (1, 4);
        double p = Math.Pow(10, Math.Floor(Math.Log10(max)));
        foreach (var (k, n) in new[] { (1.0, 4), (2.0, 4), (3.0, 3), (4.0, 4), (5.0, 5), (6.0, 6), (8.0, 4), (10.0, 5) }) if (max <= k * p * 1.0001) return (k * p, n);
        return (10 * p, 5);
    }

    // Weeks, months or years paid for in a year, from the period in FM's text ("p/w"); NaN for one Outlier doesn't know
    public static double PerYear(string unit)
    {
        string u = (unit ?? "").Replace(" ", "").Replace(".", "").ToLowerInvariant();
        return u switch { "p/w" or "pw" or "/w" => 52, "p/m" or "pm" or "/m" => 12, "p/a" or "pa" or "p/y" or "/y" => 1, _ => double.NaN };
    }

    // ---- which department a staff job belongs to (0 coaching, 1 recruitment, 2 medical: Staff.Depts)

    // Where our own staff have that job; for a job nobody has, by its words in English; else coaching.
    public static int Department(string job, IEnumerable<(string Job, int Dept)> ours)
    {
        var n = new int[3];
        foreach (var (j, d) in ours) if (d >= 0 && d < n.Length && string.Equals(j, job, StringComparison.OrdinalIgnoreCase)) n[d]++;
        int best = Array.IndexOf(n, Math.Max(n[0], Math.Max(n[1], n[2])));
        if (n[best] > 0) return best;
        string s = (job ?? "").ToLowerInvariant();
        foreach (var w in new[] { "scout", "recruit", "analyst", "director", "loan" }) if (s.Contains(w)) return 1;
        foreach (var w in new[] { "physio", "doctor", "medical", "medicine", "sports scien", "sport scien" }) if (s.Contains(w)) return 2;
        return 0;
    }

    // ---- one person under two spellings

    // FM gives a player three handles, and not every screen has them all: the number it keeps them under, the link in their
    // name, and the name, in full on one screen and short on another. The first one both sides have decides. Without either,
    // the names must be the same words, whatever their accents, capitals and hyphens.
    public static bool SamePerson((string Unique, string Id, string Name) a, (string Unique, string Id, string Name) b)
    {
        if (!string.IsNullOrEmpty(a.Unique) && !string.IsNullOrEmpty(b.Unique)) return a.Unique == b.Unique;
        if (Linked(a.Id) && Linked(b.Id)) return a.Id == b.Id;
        string x = Bare(a.Name), y = Bare(b.Name);
        return x != "" && x == y;
    }

    private static bool Linked(string id) => id != null && id.StartsWith("l:", StringComparison.Ordinal);

    private static string Bare(string name)
    {
        var sb = new System.Text.StringBuilder();
        foreach (char c in (name ?? "").Normalize(System.Text.NormalizationForm.FormD))
            if (char.IsLetterOrDigit(c)) sb.Append(char.ToLowerInvariant(c));
        return sb.ToString();
    }

    // ---- the notes beside the terms

    public static string Plain(string text) => Clean(text ?? "");

    // "10%" and nothing else: among a contract's clauses only the yearly rise is one
    public static bool BarePercent(string text) => Regex.IsMatch(Clean(text ?? ""), @"^\d+(?:[.,]\d+)?\s*%$");

    // "a week" for "p/w"; "" for a period Outlier doesn't know
    public static string Period(string unit) => PerYear(unit) switch { 52 => "a week", 12 => "a month", 1 => "a year", _ => "" };

    // the offer beside the present wage: "£9K less", "£2.5K more", "The same as now"; "" when they can't be compared
    public static string Change(string now, string offer)
    {
        if (!Money(now, out double a, out string ua) || !Money(offer, out double b, out string ub) || ua != ub || a <= 0 || b <= 0) return "";
        if (Math.Abs(a - b) < 0.5) return "The same as now";
        return $"{Short(Math.Abs(b - a), Sign(offer))} {(b > a ? "more" : "less")}";
    }

    private static readonly Regex Day = new(@"^(\d{1,4})[/.\-](\d{1,2})[/.\-](\d{1,4})$", RegexOptions.CultureInvariant);

    // the month a contract ends in, from FM's short date ("30/6/2036", "6/30/2036", "2036-06-30"), in months from year 0. A
    // day over 12 says which number is the month; without one the date is left alone. 0 when unknown.
    public static int EndMonth(string date)
    {
        var m = Day.Match(Clean(date ?? ""));
        if (!m.Success) return 0;
        int a = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture), b = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture), c = int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture);
        int year, month;
        if (a > 31) { year = a; month = b; }
        else if (a > 12 && b <= 12) { year = c; month = b; }
        else if (b > 12 && a <= 12) { year = c; month = a; }
        else if (a == b) { year = c; month = a; }
        else return 0;
        if (year < 100) year += 2000;
        return month is < 1 or > 12 || year < 1000 ? 0 : year * 12 + month - 1;
    }

    // how much longer the contract on offer ("5 years (Oct 2033 - Jun 2038)") is than one that ends on the date: "2 years longer",
    // "6 months shorter", "" when they end together or one of them can't be read
    public static string Longer(string length, string end)
    {
        int now = EndMonth(end);
        if (now == 0 || !Length(length, out _, out int to) || to == now) return "";
        int d = Math.Abs(to - now);
        string much = d % 12 == 0 ? Count(d / 12, "year") : d < 12 ? Count(d, "month") : (d / 12.0).ToString("0.#", CultureInfo.InvariantCulture) + " years";
        return $"{much} {(to > now ? "longer" : "shorter")}";
    }

    private static string Count(int n, string what) => $"{n} {what}{(n == 1 ? "" : "s")}";

    // what "£1K" for each of "10 games" comes to: "£10K"; "" for any other choice
    public static string InAll(string times, string amount)
    {
        var m = Regex.Match(Clean(times ?? ""), @"^(\d{1,3})\s+(?:games|appearances|matches)$", RegexOptions.IgnoreCase);
        if (!m.Success || !Money(amount, out double v, out _) || v <= 0) return "";
        int n = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
        return n > 1 ? Short(v * n, Sign(amount)) : "";
    }

    // the day the next transfer window opens, out of the director of football's note ("... in the next transfer window starting
    // on Wednesday 4th January 2034."): "4 January 2034"; "" for any other text
    public static string WindowDate(string text)
    {
        var m = Regex.Match(Clean(text ?? ""), @"transfer window (?:starting|opening|starts|opens) on (?:\p{L}+,? )?(\d{1,2})(?:st|nd|rd|th)?(?: of)? (\p{L}{3,}),? (\d{4})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        return m.Success ? $"{m.Groups[1].Value} {m.Groups[2].Value} {m.Groups[3].Value}" : "";
    }

    public enum Left { Fits, Frees, Over }

    // what a deal does to the wage budget left: frees some of it, goes over what is left, or fits
    public static (string Amount, Left State) Budget(string before, string after)
    {
        if (!Money(Minus(before, out bool under), out double b, out string ub) || !Money(Minus(after, out bool over), out double a, out string ua) || ua != ub) return ("", Left.Fits);
        if (under) b = -b;
        if (over) a = -a;
        double by = a < 0 ? -a : a - b;
        if (by < 0.5) return ("", Left.Fits);
        return ($"{Short(by, Sign(Minus(after, out _)))} {Period(ua)}".Trim(), a < 0 ? Left.Over : Left.Frees);
    }

    // The wage budget once the deal is done: the amount as FM writes it, how much of a bar it fills and where the budget stood
    // before (from 0 to 1, of the larger of the two), and the difference in words. "" as the amount when FM's texts can't be read.
    public static (string Amount, float Share, float Was, string Change, bool Over) After(string before, string after)
    {
        if (!Money(Minus(after, out bool over), out double a, out string ua)) return ("", 0, 0, "", false);
        string shown = Clean(after), sign = Sign(Minus(after, out _));
        if (over) return (shown, 0, 0, $"{Short(a, sign)} {Period(ua)}".Trim() + " over the wage budget", true);
        if (!Money(Minus(before, out bool under), out double b, out string ub) || ub != ua) return (shown, 0, 0, "", false);
        if (under) b = 0;   // the budget was overspent already: the deal frees all that is left
        double most = Math.Max(a, b);
        if (most <= 0) return (shown, 0, 0, "", false);
        string change = under ? "" : Math.Abs(a - b) < 0.5 ? "The same as before it" : $"{Short(Math.Abs(a - b), sign)} {(a < b ? "less" : "more")} than before it";
        return (shown, (float)(a / most), (float)(b / most), change, false);
    }

    private static string Minus(string text, out bool minus)
    {
        string s = Clean(text ?? "");
        minus = Regex.IsMatch(s, @"^\D{0,3}[-\u2212\u2013]\D{0,3}\d");
        return minus ? Regex.Replace(s, @"^(\D{0,3})[-\u2212\u2013]", "$1") : s;
    }

    // ---- success rates FM leaves empty

    // For players at other clubs FM answers some success rates with 0 while it counts successes ("5.1 headers won a game, 0%"):
    // such a rate is unknown, not 0.
    public static float Rate(float rate, float won) => rate <= 0f && won > 0f ? float.NaN : rate;

    // ---- names

    // The name a column is headed with: the last one, with the small words before it ("van den Berg")
    public static string Surname(string name)
    {
        var w = (name ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (w.Length < 2) return name?.Trim() ?? "";
        int i = w.Length - 1;
        while (i > 1 && char.IsLower(w[i - 1][0])) i--;
        return string.Join(' ', w, i, w.Length - i);
    }

    public static string Nth(int n)
    {
        int t = n % 100;
        string end = t is >= 11 and <= 13 ? "th" : (n % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" };
        return n.ToString(CultureInfo.InvariantCulture) + end;
    }
}
