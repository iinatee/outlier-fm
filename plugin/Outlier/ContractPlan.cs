using System;
using System.Collections.Generic;
using System.Globalization;

namespace Outlier;

// 0.10.1 (WTS idea 13, the owner 21 Dec 22:08 "All five, in the doc's order"): the figures behind the contracts timeline on
// Recruitment > Contracts (Contracts.cs draws it). Each listed player's wage in this season and the next four, the season
// their contract ends in, and per season the wage bill, players under contract and contracts ending, against the club's
// wage budget. No game types here (tests).
//
// Where a contract ends, two ways, both logged:
//  * FM's own wages by season (FullContract.Wage, WageNextSeason, WageTwoSeasonsTime ...): a season with a wage followed by
//    one with none (0) is the last.
//  * the end date FM prints (FullContract.EndDateShortText): its year (and month, when it has one) against the season now.
// 0.10.6: the date wins when it is known (FM's own figure, the one its table shows; the run of 0.10.3 had no wage numbers at
// all); otherwise the wages do. Wages are FM's numbers, or the money in FM's own text where the number does not answer
// (Contracts.cs). The season now comes from the game's date when FM gives
// one, or from the contracts themselves (a contract whose wages end in season k and whose date ends in year Y puts this
// season's end in Y - k).
internal static class ContractPlan
{
    internal const int Seasons = 5;
    internal const int Later = Seasons;   // ends after the last season shown

    internal sealed class Deal
    {
        public string Name = "";
        public float Age = float.NaN;
        public readonly double[] Wage = { double.NaN, double.NaN, double.NaN, double.NaN, double.NaN };   // FM's numbers, a season each
        public string Ends = "";       // FM's end date text
        public bool Renewed, Leaving;  // a renewal agreed; leaving at the end (or set for release)
        // worked out (Work)
        public int EndYear = -1;       // the season-end year the contract ends in (from Ends), -1 not read
        public int ByWages = -1;       // season index the wages end in (Later: none end), -1 not known
        public int EndSeason = -1;     // what is shown: 0-4, Later, or -1 not known
        public readonly double[] Shown = new double[Seasons];   // money a season (NaN: not under contract or not known)
        public readonly bool[] Carried = new bool[Seasons];     // FM gave no figure for that season: the one before is shown
    }

    // ---- reading FM's texts ----------------------------------------------------------------------------------------------

    private static readonly string[] MonthNames = { "jan", "feb", "mar", "apr", "may", "jun", "jul", "aug", "sep", "oct", "nov", "dec" };

    // "30/6/2035" -> (2035, 6); "Jun 2035" -> (2035, 6); "2035" -> (2035, 0); "30/6/35" -> (2035, 6). (0, 0): no year.
    internal static (int Year, int Month) ParseDate(string s)
    {
        if (string.IsNullOrWhiteSpace(s)) return (0, 0);
        var gd = GameDate(s);
        if (gd.Year > 0) return (gd.Year, gd.Month);
        var nums = new List<string>();
        var cur = new System.Text.StringBuilder();
        foreach (char ch in s)
        {
            if (char.IsDigit(ch)) cur.Append(ch);
            else if (cur.Length > 0) { nums.Add(cur.ToString()); cur.Clear(); }
        }
        if (cur.Length > 0) nums.Add(cur.ToString());
        int year = 0, month = 0;
        int yi = -1;
        for (int i = nums.Count - 1; i >= 0; i--)
            if (nums[i].Length == 4) { year = int.Parse(nums[i], CultureInfo.InvariantCulture); yi = i; break; }
        if (yi < 0 && nums.Count >= 3 && nums[^1].Length == 2) { year = 2000 + int.Parse(nums[^1], CultureInfo.InvariantCulture); yi = nums.Count - 1; }
        if (year < 1900 || year > 2300) return (0, 0);
        // day/month/year (FM's UK order): the number before the year is the month
        if (yi >= 2 && int.TryParse(nums[yi - 1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var m) && m >= 1 && m <= 12) month = m;
        if (month == 0)
        {
            string low = s.ToLowerInvariant();
            for (int i = 0; i < 12; i++) if (low.Contains(MonthNames[i], StringComparison.Ordinal)) { month = i + 1; break; }
        }
        return (year, month);
    }

    // 0.10.6 (run 0.10.3: game.CurrentGameDate answered 'GameDate { Data1 = 266540813, Type = FmdateSiDate }' on Thu 6/10/2033):
    // FM's date struct as its text. Data1 holds the year from bit 17 and the day of the year (1-366) in bits 8-16
    // (266540813 = 2033 << 17 | 279 << 8 | 13, and 6 October is day 279 of 2033). (0, 0, 0) when the text is not one,
    // or the figures are not a real date.
    internal static (int Year, int Month, int Day) GameDate(string s)
    {
        if (string.IsNullOrEmpty(s)) return (0, 0, 0);
        int i = s.IndexOf("Data1", StringComparison.Ordinal);
        if (i < 0) return (0, 0, 0);
        i += 5;
        while (i < s.Length && (s[i] == ' ' || s[i] == '=' || s[i] == ':')) i++;
        int j = i;
        while (j < s.Length && char.IsDigit(s[j])) j++;
        if (j == i || !long.TryParse(s.Substring(i, j - i), NumberStyles.Integer, CultureInfo.InvariantCulture, out long v) || v <= 0) return (0, 0, 0);
        int year = (int)(v >> 17), doy = (int)((v >> 8) & 0x1FF);
        if (year < 1900 || year > 2300 || doy < 1 || doy > (DateTime.IsLeapYear(year) ? 366 : 365)) return (0, 0, 0);
        var d = new DateTime(year, 1, 1).AddDays(doy - 1);
        return (d.Year, d.Month, d.Day);
    }

    // The year a season ends in for a date in it: from July on, the season that ends next year (contracts run to 30 June).
    internal static int SeasonEnd(int year, int month) => month >= 7 ? year + 1 : year;

    // Money in FM's text: "£12.5K p/w" -> ("£", 12500, "p/w"); "(£1.2M)" -> ("£", -1.2e6, ""). Value NaN: none, and then no currency
    // either: what stands there are words ("Not for Sale").
    internal static (string Sym, double Value, string Unit) ParseMoney(string s)
    {
        if (string.IsNullOrWhiteSpace(s)) return (null, double.NaN, "");
        s = s.Trim();
        bool neg = s.StartsWith("(") || s.StartsWith("-") || s.StartsWith("\u2212");
        s = s.Trim('(', ')', '-', '\u2212', ' ');
        int i = 0;
        while (i < s.Length && !char.IsDigit(s[i])) i++;
        string sym = i > 0 ? s.Substring(0, i).Trim() : null;
        int j = i;
        while (j < s.Length && (char.IsDigit(s[j]) || s[j] == ',' || s[j] == '.')) j++;
        if (j == i) return (null, double.NaN, "");
        if (!double.TryParse(s.Substring(i, j - i).Replace(",", ""), NumberStyles.Float, CultureInfo.InvariantCulture, out var v)) return (null, double.NaN, "");
        string rest = s.Substring(j).Trim();
        string up = rest.ToUpperInvariant();
        int k = 0;
        if (up.StartsWith("BN")) { v *= 1e9; k = 2; }
        else if (up.StartsWith("K")) { v *= 1e3; k = 1; }
        else if (up.StartsWith("M")) { v *= 1e6; k = 1; }
        else if (up.StartsWith("B")) { v *= 1e9; k = 1; }
        return (string.IsNullOrEmpty(sym) ? null : sym, neg ? -v : v, rest.Substring(k).Trim());
    }

    // How many of a unit make a year: "p/w" 52, "p/m" 12, "p/a" 1; 0 when not known.
    internal static double PerYear(string unit)
    {
        if (string.IsNullOrWhiteSpace(unit)) return 0;
        string u = unit.ToLowerInvariant().Replace(" ", "");
        if (u.Contains("/w") || u.Contains("pw") || u.Contains("week")) return 52;
        if (u.Contains("/m") || u.Contains("pm") || u.Contains("month")) return 12;
        if (u.Contains("/a") || u.Contains("/y") || u.Contains("pa") || u.Contains("year") || u.Contains("annum")) return 1;
        return 0;
    }

    // FM's number times this is the money its text shows (texts are rounded: the nearest of the usual factors).
    internal static double Factor(double number, double shown)
    {
        if (double.IsNaN(number) || double.IsNaN(shown) || Math.Abs(number) < 1e-9 || Math.Abs(shown) < 1e-9) return double.NaN;
        double r = shown / number;
        if (r <= 0) return double.NaN;
        double[] c = { 1, 1000, 1e6, 0.001, 1.0 / 52, 52, 1.0 / 12, 12, 12.0 / 52, 52.0 / 12 };
        double best = double.NaN, bd = double.MaxValue;
        foreach (var x in c) { double d = Math.Abs(Math.Log(r / x)); if (d < bd) { bd = d; best = x; } }
        return bd < 0.08 ? best : double.NaN;   // within 8%: texts carry three figures
    }

    // £850, £12.5K, £450K, £1.25M
    internal static string Money(double v, string sym)
    {
        if (double.IsNaN(v)) return "-";
        string sign = v < 0 ? "-" : "";
        double a = Math.Abs(v);
        string body = a >= 1e6 ? (a / 1e6).ToString("0.00", CultureInfo.InvariantCulture) + "M"
            : a >= 1e5 ? (a / 1e3).ToString("0", CultureInfo.InvariantCulture) + "K"
            : a >= 1e3 ? (a / 1e3).ToString("0.0", CultureInfo.InvariantCulture) + "K"
            : a.ToString("#,0", CultureInfo.InvariantCulture);
        return sign + (sym ?? "") + body;
    }

    // "2033/34" for the season ending in 2034; without a year, words.
    internal static string SeasonName(int k, int thisEnd)
    {
        if (thisEnd > 0) { int end = thisEnd + k; return $"{end - 1}/{end % 100:00}"; }
        return k switch { 0 => "This season", 1 => "Next season", _ => $"In {k} seasons" };
    }

    // ---- the season a contract ends in -------------------------------------------------------------------------------

    // From the wages: the last season with a wage before one with none. -1: not known (no wage now, or a season not answered
    // before any end); Later: a wage in every season.
    internal static int EndByWages(double[] w)
    {
        if (w == null || w.Length < Seasons || double.IsNaN(w[0]) || w[0] <= 0) return -1;
        for (int k = 1; k < Seasons; k++)
        {
            if (double.IsNaN(w[k])) return -1;
            if (w[k] <= 0) return k - 1;
        }
        return Later;
    }

    // This season's end year from the contracts: the most common EndYear - ByWages over contracts whose wages end in the
    // seasons shown. 0: none.
    internal static int ThisEndFromDeals(IEnumerable<Deal> deals)
    {
        var votes = new Dictionary<int, int>();
        foreach (var d in deals)
            if (d.EndYear > 0 && d.ByWages >= 0 && d.ByWages < Later)
            {
                int c = d.EndYear - d.ByWages;
                votes[c] = votes.TryGetValue(c, out var n) ? n + 1 : 1;
            }
        int best = 0, bn = 0;
        foreach (var kv in votes) if (kv.Value > bn || (kv.Value == bn && kv.Key < best)) { best = kv.Key; bn = kv.Value; }
        return best;
    }

    internal sealed class Result
    {
        public int ThisEnd;                        // this season's end year (0: not known)
        public string ThisEndFrom = "";            // "game date", "contracts" or ""
        public readonly double[] Bill = new double[Seasons];
        public readonly int[] Under = new int[Seasons], Ending = new int[Seasons];
        public int Agree, Disagree, ByWage, ByDate, Unknown, Carried;
    }

    // Works out every deal's end season and shown wages, and the totals. thisEndFromGame: this season's end year from the
    // game's date (0: none). factor: FM's number to money.
    internal static Result Work(List<Deal> deals, int thisEndFromGame, double factor)
    {
        var r = new Result();
        foreach (var d in deals)
        {
            var (y, m) = ParseDate(d.Ends);
            d.EndYear = y > 0 ? SeasonEnd(y, m == 0 ? 6 : m) : -1;
            d.ByWages = EndByWages(d.Wage);
        }
        int fromDeals = ThisEndFromDeals(deals);
        r.ThisEnd = thisEndFromGame > 0 ? thisEndFromGame : fromDeals;
        r.ThisEndFrom = thisEndFromGame > 0 ? "game date" : fromDeals > 0 ? "contracts" : "";
        if (double.IsNaN(factor) || factor <= 0) factor = 1;
        foreach (var d in deals)
        {
            int byDate = -1;
            if (d.EndYear > 0 && r.ThisEnd > 0) byDate = Math.Clamp(d.EndYear - r.ThisEnd, 0, Later);
            bool wagesEnd = d.ByWages >= 0 && d.ByWages < Later;
            // 0.10.6: the contract's own end date first (FM's figure, as in its table); the wages only where it is not known
            if (byDate >= 0) { d.EndSeason = byDate; r.ByDate++; }
            else if (wagesEnd) { d.EndSeason = d.ByWages; r.ByWage++; }
            else if (d.ByWages == Later) { d.EndSeason = Later; r.ByWage++; }
            else { d.EndSeason = -1; r.Unknown++; }
            if (wagesEnd && byDate >= 0) { if (byDate == d.ByWages) r.Agree++; else r.Disagree++; }
            double last = double.NaN;
            for (int k = 0; k < Seasons; k++)
            {
                d.Carried[k] = false;
                bool under = d.EndSeason == -1 ? k == 0 : k <= d.EndSeason;
                double w = d.Wage[k];
                if (!under) { d.Shown[k] = double.NaN; continue; }
                if (double.IsNaN(w) || w <= 0)
                {
                    if (double.IsNaN(last)) { d.Shown[k] = double.NaN; continue; }
                    d.Shown[k] = last; d.Carried[k] = true; r.Carried++;
                }
                else d.Shown[k] = w * factor;
                last = d.Shown[k];
                r.Bill[k] += d.Shown[k];
                r.Under[k]++;
            }
            if (d.EndSeason >= 0 && d.EndSeason < Later) r.Ending[d.EndSeason]++;
        }
        return r;
    }

    // The timeline's order: soonest end first (not known last), then the larger wage now, then the name.
    internal static int Order(Deal a, Deal b)
    {
        int ea = a.EndSeason < 0 ? 99 : a.EndSeason, eb = b.EndSeason < 0 ? 99 : b.EndSeason;
        if (ea != eb) return ea.CompareTo(eb);
        double wa = double.IsNaN(a.Shown[0]) ? -1 : a.Shown[0], wb = double.IsNaN(b.Shown[0]) ? -1 : b.Shown[0];
        if (wa != wb) return wb.CompareTo(wa);
        return string.CompareOrdinal(a.Name, b.Name);
    }
}
