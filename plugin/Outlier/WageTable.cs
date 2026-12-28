using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Outlier;

// 0.10.14 (Nathan 22 Dec 01:36 on 0.10.13: "Add more information to the wages screen & replace the whole table with an
// outlier version"; 02:13 he picked "Build it as drawn": screens/wages/v1-wages-*-before-and-after.png). The figures and
// words of Outlier's wages page (FinanceWages draws it), with no game types, so they are tested.
internal static class WageTable
{
    // ---- money and shares, as drawn ----------------------------------------------------------------------------------

    // £1.03M, £517K, £17.25K, £24.5K, £75K, £1.3K, £110; "-" when not known.
    internal static string Short(double v, string sym)
    {
        if (double.IsNaN(v) || double.IsInfinity(v)) return "-";
        string sign = v < 0 ? "-" : "";
        double a = Math.Abs(v);
        string body;
        if (a >= 1e6) body = (a / 1e6).ToString("0.00", CultureInfo.InvariantCulture) + "M";
        else if (a >= 1e5) body = (a / 1e3).ToString("0", CultureInfo.InvariantCulture) + "K";
        else if (a >= 1e3) body = (a / 1e3).ToString("0.##", CultureInfo.InvariantCulture) + "K";
        else body = a.ToString("0", CultureInfo.InvariantCulture);
        if (body == "1000K") body = "1.00M";   // 999,600 and up
        return sign + (sym ?? "") + body;
    }

    // One figure after the point at most: £64.7K, £6K, £18.6K, £1.7K, £40.
    internal static string Short1(double v, string sym)
    {
        if (double.IsNaN(v) || double.IsInfinity(v)) return "-";
        string sign = v < 0 ? "-" : "";
        double a = Math.Abs(v);
        string body = a >= 1e6 ? (a / 1e6).ToString("0.##", CultureInfo.InvariantCulture) + "M"
            : a >= 1e3 ? (a / 1e3).ToString("0.#", CultureInfo.InvariantCulture) + "K"
            : a.ToString("0", CultureInfo.InvariantCulture);
        if (body == "1000K") body = "1M";
        return sign + (sym ?? "") + body;
    }

    // £1,186,430
    internal static string Full(double v, string sym)
    {
        if (double.IsNaN(v) || double.IsInfinity(v)) return "-";
        return (v < 0 ? "-" : "") + (sym ?? "") + Math.Abs(v).ToString("#,0", CultureInfo.InvariantCulture);
    }

    // 50%, 5.3% (one figure after the point under 10%), or as many as asked.
    internal static string Pct(double x, int digits = -1)
    {
        if (double.IsNaN(x) || double.IsInfinity(x)) return "-";
        int d = digits >= 0 ? digits : Math.Abs(x) < 0.1 ? 1 : 0;
        return (x * 100).ToString(d == 0 ? "0" : "0." + new string('0', d), CultureInfo.InvariantCulture) + "%";
    }

    // ---- the advised maximum ------------------------------------------------------------------------------------------

    // The highest (or a player's) wage as a share of the advised maximum; NaN when either is not known.
    internal static double OfAdvised(double wage, double advised) =>
        double.IsNaN(wage) || double.IsNaN(advised) || advised <= 0 || wage < 0 ? double.NaN : wage / advised;

    // 2 over the advised maximum, 1 at 90% of it or more, 0 under, -1 not known.
    internal static int Band(double ofAdvised) => double.IsNaN(ofAdvised) ? -1 : ofAdvised > 1.0005 ? 2 : ofAdvised >= 0.9 ? 1 : 0;

    // What a type's best paid could still rise by before the advised maximum (negative: over it).
    internal static double Room(double highest, double advised) =>
        double.IsNaN(highest) || double.IsNaN(advised) || advised <= 0 ? double.NaN : advised - highest;

    // ---- FM's wage table row: which of its properties hold lowest, average and advised maximum -----------------------

    // FM's own row (FinancePlayerTypeWageRowReference) lists its property names; its table's columns are "lowestbasic",
    // "awaragebasic" (FM's spelling), "highestbasic" and "advicemaxbasic", so the names are looked for by those words.
    internal static string PickPath(IEnumerable<string> names, string kind)
    {
        var all = (names ?? Enumerable.Empty<string>()).Where(n => !string.IsNullOrWhiteSpace(n)).Distinct().ToList();
        bool Plain(string n)
        {
            string l = n.ToLowerInvariant();
            return !l.Contains("percent") && !l.Contains("text") && !l.Contains("string") && !l.Contains("tooltip") && !l.StartsWith("is")
                   && !l.Contains("colour") && !l.Contains("color");
        }
        bool Has(string n, params string[] w) { string l = n.ToLowerInvariant(); return w.Any(x => l.Contains(x)); }
        IEnumerable<string> found = kind switch
        {
            "lowest" => all.Where(n => Plain(n) && Has(n, "lowest", "minimum", "min")),
            "average" => all.Where(n => Plain(n) && Has(n, "average", "awarage", "avarage", "averge", "avg", "mean")),
            "advised" => all.Where(n => Plain(n) && Has(n, "advis", "advice", "recommend", "suggest")),
            "highest" => all.Where(n => Plain(n) && Has(n, "highest", "maximumbasic")),
            _ => Enumerable.Empty<string>()
        };
        // a wage before anything else, then a basic one, then the shortest name (the plain value, not a variant of it)
        return found.OrderBy(n => Has(n, "wage") ? 0 : 1).ThenBy(n => Has(n, "basic") ? 0 : 1).ThenBy(n => n.Length).ThenBy(n => n, StringComparer.Ordinal)
            .FirstOrDefault();
    }

    // "All wages are expressed per week" -> "week" (month, year); "" when the words are not English.
    internal static string Period(string description)
    {
        if (string.IsNullOrWhiteSpace(description)) return "";
        string l = description.ToLowerInvariant();
        if (l.Contains("week")) return "week";
        if (l.Contains("month")) return "month";
        if (l.Contains("year") || l.Contains("annum")) return "year";
        return "";
    }

    internal static string PerShort(string period) => period switch { "week" => "p/w", "month" => "p/m", "year" => "p/a", _ => "" };

    // ---- the budget, all of it -----------------------------------------------------------------------------------------

    internal sealed class Part
    {
        public string Name = "";
        public int Index;       // a group's (0-4), Other (-1: bonuses and other pay), Left (-2: left in the budget), Over (-3)
        public double Value;
        public double Share;    // of the budget
    }
    internal const int Other = -1, Left = -2, Over = -3;

    // The groups' basic wages, then the rest of the wage total (bonuses and other pay), then what is left of the budget, or
    // how far over it the total is. Empty when the total or the budget is not known.
    internal static List<Part> Budget(IEnumerable<(string Name, int Index, double Total)> groups, double current, double budget)
    {
        var res = new List<Part>();
        if (double.IsNaN(current) || double.IsNaN(budget) || budget <= 0 || current < 0) return res;
        double basic = 0;
        foreach (var g in groups ?? Enumerable.Empty<(string, int, double)>())
        {
            if (double.IsNaN(g.Total) || g.Total <= 0) continue;
            res.Add(new Part { Name = g.Name, Index = g.Index, Value = g.Total });
            basic += g.Total;
        }
        double other = current - basic;
        if (other > Math.Max(1, current * 0.0005)) res.Add(new Part { Name = "Bonuses and other pay", Index = Other, Value = other });
        double left = budget - current;
        if (left > 0) res.Add(new Part { Name = "Left in the budget", Index = Left, Value = left });
        else if (left < 0) res.Add(new Part { Name = "Over the budget", Index = Over, Value = -left });
        foreach (var p in res) p.Share = p.Value / budget;
        return res;
    }

    // ---- contracts ending, by season -----------------------------------------------------------------------------------

    // "30/6/2038" -> (2038, 6, 30); "Jun 2038" -> (2038, 6, 0); (0, 0, 0) when there is no year.
    internal static (int Year, int Month, int Day) Day(string s)
    {
        var (y, m) = ContractPlan.ParseDate(s);
        if (y <= 0) return (0, 0, 0);
        int d = 0;
        if (m > 0 && !string.IsNullOrEmpty(s))
        {
            var nums = new List<int>();
            var cur = new System.Text.StringBuilder();
            foreach (char ch in s + " ")
            {
                if (char.IsDigit(ch)) cur.Append(ch);
                else if (cur.Length > 0) { if (int.TryParse(cur.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var n)) nums.Add(n); cur.Clear(); }
            }
            // day/month/year: the first of three numbers, when it is a day of that month
            if (nums.Count >= 3 && nums[1] == m && nums[0] >= 1 && nums[0] <= DateTime.DaysInMonth(y, m)) d = nums[0];
        }
        return (y, m, d);
    }

    // Years from today to a contract's end, to one place ("4.7"); NaN when either date is not known.
    internal static double YearsLeft((int Year, int Month, int Day) end, (int Year, int Month, int Day) today)
    {
        if (end.Year <= 0 || end.Month <= 0 || today.Year <= 0 || today.Month <= 0) return double.NaN;
        try
        {
            var e = new DateTime(end.Year, end.Month, end.Day > 0 ? end.Day : DateTime.DaysInMonth(end.Year, end.Month));
            var t = new DateTime(today.Year, today.Month, today.Day > 0 ? today.Day : 1);
            return Math.Max(0, (e - t).TotalDays / 365.25);
        }
        catch { return double.NaN; }
    }

    internal sealed class Season
    {
        public int End;                // the year the season ends (0: not known)
        public string Label = "";      // "2035/36", or "Not known"
        public string Ends = "";       // "ends 30/6/2036", "ends by 31/12/2036"
        public readonly List<string> Names = new();
        public double Wage;            // their wages together
        public int Count;
    }

    // A group's players by the season their contracts end in, soonest first; dates FM gave no year for last.
    internal static List<Season> Seasons(IEnumerable<(string Name, double Wage, string Ends)> people)
    {
        var by = new Dictionary<int, Season>();
        var last = new Dictionary<int, (DateTime When, string Text, bool Same)>();
        foreach (var p in people ?? Enumerable.Empty<(string, double, string)>())
        {
            var d = Day(p.Ends);
            int end = d.Year > 0 && d.Month > 0 ? ContractPlan.SeasonEnd(d.Year, d.Month) : 0;
            if (!by.TryGetValue(end, out var s)) by[end] = s = new Season { End = end, Label = end > 0 ? $"{end - 1}/{end % 100:00}" : "Not known" };
            s.Names.Add(p.Name ?? "");
            s.Count++;
            if (!double.IsNaN(p.Wage)) s.Wage += p.Wage;
            if (end > 0)
            {
                var when = new DateTime(d.Year, d.Month, d.Day > 0 ? d.Day : DateTime.DaysInMonth(d.Year, d.Month));
                string text = (p.Ends ?? "").Trim();
                if (!last.TryGetValue(end, out var l)) last[end] = (when, text, true);
                else last[end] = (when > l.When ? when : l.When, when > l.When ? text : l.Text, l.Same && text == l.Text);
            }
        }
        foreach (var kv in last) by[kv.Key].Ends = (kv.Value.Same ? "ends " : "ends by ") + kv.Value.Text;
        return by.Values.OrderBy(s => s.End == 0 ? int.MaxValue : s.End).ToList();
    }

    // ---- words ---------------------------------------------------------------------------------------------------------

    // "Star Player" and "star player " are one type (a player's contract names it as FM's table does).
    internal static string TypeKey(string type)
    {
        if (string.IsNullOrWhiteSpace(type)) return "";
        var sb = new System.Text.StringBuilder();
        bool tag = false;
        foreach (char ch in type)
        {
            if (ch == '<') { tag = true; continue; }
            if (tag) { if (ch == '>') tag = false; continue; }
            if (char.IsLetterOrDigit(ch)) sb.Append(char.ToLowerInvariant(ch));
        }
        return sb.ToString();
    }

    // "£16,259 a week more than now" / "less than now" / "the same as now".
    internal static string Committed(double committed, double current, string sym, string period)
    {
        if (double.IsNaN(committed) || double.IsNaN(current)) return "";
        double d = committed - current;
        string per = period != "" ? " a " + period : "";
        if (Math.Abs(d) < 0.5) return "The same as now";
        return Full(Math.Abs(d), sym) + per + (d > 0 ? " more than now" : " less than now");
    }
}
