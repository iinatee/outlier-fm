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

    public static string Nth(int n)
    {
        int t = n % 100;
        string end = t is >= 11 and <= 13 ? "th" : (n % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" };
        return n.ToString(CultureInfo.InvariantCulture) + end;
    }
}
