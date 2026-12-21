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
    public enum Side { Below, Inside, Above }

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

    // Per cent above (or below) an average, null without one
    public static int? Against(double offer, double avg) =>
        double.IsNaN(offer) || double.IsNaN(avg) || avg <= 0 ? null : (int)Math.Round((offer / avg - 1) * 100, MidpointRounding.AwayFromZero);

    public static Side Against(double fee, double lo, double hi) => fee < lo ? Side.Below : fee > hi ? Side.Above : Side.Inside;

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

    // The currency sign in front of the figure in one of FM's texts ("" without one)
    public static string Sign(string text)
    {
        var m = Regex.Match(Clean(text ?? ""), @"^\s*(\D{1,4}?)\s*\d");
        return m.Success ? m.Groups[1].Value : "";
    }

    // The end of an axis that holds max: the next of 1, 2, 2.5, 5 or 10 times a power of ten, in four equal steps
    public static double AxisTop(double max)
    {
        if (double.IsNaN(max) || max <= 0) return 1;
        double p = Math.Pow(10, Math.Floor(Math.Log10(max)));
        foreach (double k in new[] { 1, 2, 4, 5, 8, 10 }) if (max <= k * p * 1.0001) return k * p;
        return 10 * p;
    }

    public static string Nth(int n)
    {
        int t = n % 100;
        string end = t is >= 11 and <= 13 ? "th" : (n % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" };
        return n.ToString(CultureInfo.InvariantCulture) + end;
    }
}
