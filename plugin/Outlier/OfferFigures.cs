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

    // ---- wages by playing time

    public sealed class Rung
    {
        public string Name = "";
        public double Average = double.NaN, Rank = double.NaN;   // Rank: FM's own order of playing times, where it gave one
        public bool Mine;
        public readonly List<(string Who, double Wage)> Wages = new();
    }

    // The squad's wages grouped by agreed playing time, the most important first: FM's own order when it gave one for every
    // group (either way round: the end with the higher wages is the top), else by average wage. The offer's own group is
    // there even when nobody else has it. At most max groups: the lowest paid go, never the offer's.
    public static List<Rung> Ladder(IEnumerable<(string Who, string Status, double? Rank, double? Wage)> squad, string mine, int max)
    {
        var by = new Dictionary<string, Rung>();
        foreach (var (who, status, rank, wage) in squad)
        {
            if (string.IsNullOrWhiteSpace(status) || wage is not { } w || double.IsNaN(w)) continue;
            if (!by.TryGetValue(status, out var r)) by[status] = r = new Rung { Name = status };
            r.Wages.Add((who, w));
            if (rank is { } k && !double.IsNaN(k)) r.Rank = k;
        }
        foreach (var r in by.Values) { double sum = 0; foreach (var (_, w) in r.Wages) sum += w; r.Average = sum / r.Wages.Count; }
        var all = new List<Rung>(by.Values);
        all.Sort((a, b) => b.Average.CompareTo(a.Average));
        if (all.Count > 1 && all.TrueForAll(r => !double.IsNaN(r.Rank)))
        {
            int up = 0;
            for (int i = 0; i < all.Count; i++) for (int j = i + 1; j < all.Count; j++) up += all[i].Rank.CompareTo(all[j].Rank);
            int dir = up >= 0 ? -1 : 1;
            all.Sort((a, b) => dir * a.Rank.CompareTo(b.Rank));
        }
        if (!string.IsNullOrWhiteSpace(mine))
        {
            if (!by.TryGetValue(mine, out var me)) { me = new Rung { Name = mine }; all.Insert(0, me); }
            me.Mine = true;
        }
        for (int i = all.Count - 1; i >= 0 && all.Count > max; i--) if (!all[i].Mine) all.RemoveAt(i);
        return all;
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

    // ---- labels on one line of marks

    // Labels centred on their marks, kept inside the width: the row each goes to (0 next to the line) and its left edge.
    // The first ones given get the first row.
    public static (int Row, float Left)[] Labels(IReadOnlyList<(float X, float W)> marks, float width, float gap)
    {
        var at = new (int Row, float Left)[marks.Count];
        for (int i = 0; i < marks.Count; i++)
        {
            float left = Math.Max(0, Math.Min(marks[i].X - marks[i].W / 2, width - marks[i].W));
            int row = 0;
            for (bool clash = true; clash; )
            {
                clash = false;
                for (int j = 0; j < i; j++)
                    if (at[j].Row == row && left < at[j].Left + marks[j].W + gap && at[j].Left < left + marks[i].W + gap) { row++; clash = true; break; }
            }
            at[i] = (row, left);
        }
        return at;
    }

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

    // The size at which a name goes on two lines of a row 38 high, or null where it fits on one at the size it has. Its width
    // at a smaller size is in proportion; a line rarely breaks at its very end, so not all of the second counts.
    public static float? NameSize(float need, float room, float size)
    {
        if (!(need > room) || !(size > 0f) || !(room > 0f)) return null;
        foreach (float s in new[] { 12f, 11f }) if (need * s / size <= room * 1.75f) return Math.Min(s, size);
        return Math.Min(10.5f, size);
    }
}
