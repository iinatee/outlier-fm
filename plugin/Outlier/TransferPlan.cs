using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Outlier;

// The transfer history page (TransferHistory.cs draws it): which list a deal is in, the order of a list, which columns have
// room, how high the lists are, and the sums at the top. No game types here (tests).
internal static class TransferPlan
{
    internal enum Part { In, Sold, Loan }
    internal enum Col { Date, Player, Age, Position, Club, Apps, Goals, Assists, Rating, Fee }

    // FM's fee where there is no figure (its fee cell: ActualFee from 0 up, NominalFee at -3, UndisclosedFee at -2)
    internal const double Undisclosed = -2, Nominal = -3;

    internal sealed class Deal
    {
        public bool In, Loan;
        public int Order;                    // FM's place in its own list
        public (int Year, int Month, int Day) Date;
        public string DateText = "", Name = "", Pos = "", Club = "";
        public double Age = double.NaN, Apps = double.NaN, Subs = double.NaN, Goals = double.NaN, Assists = double.NaN, Rating = double.NaN;
        public double Fee = double.NaN, Potential = double.NaN, Profit = double.NaN;
        public object Tag;                   // what the page keeps with it
        public Part Part => In ? Part.In : Loan ? Part.Loan : Part.Sold;   // a loan in stays among the arrivals
    }

    // ---- texts -------------------------------------------------------------------------------------------------------

    // The count in FM's own heading: "Transfers Out (58)" -> 58; -1 where there is none yet.
    internal static int Count(string heading)
    {
        if (string.IsNullOrEmpty(heading)) return -1;
        int b = heading.LastIndexOf(')'), a = b < 0 ? -1 : heading.LastIndexOf('(', b);
        if (a < 0) return -1;
        string n = new string(heading.Substring(a + 1, b - a - 1).Where(char.IsDigit).ToArray());
        return int.TryParse(n, NumberStyles.None, CultureInfo.InvariantCulture, out var v) ? v : -1;
    }

    // A date as FM hands it over: its date struct, or a text of three numbers in the day's order ("9/7/2033").
    internal static (int Year, int Month, int Day) DateOf(string s)
    {
        var d = ContractPlan.GameDate(s);
        if (d.Year > 0 || string.IsNullOrEmpty(s) || s.Contains("Data1")) return d;
        var p = new string(s.Select(c => char.IsDigit(c) ? c : ' ').ToArray()).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (p.Length != 3 || p.Any(x => x.Length > 4)) return default;
        var n = p.Select(x => int.Parse(x, CultureInfo.InvariantCulture)).ToArray();
        var (y, m, day) = p[0].Length == 4 ? (n[0], n[1], n[2]) : (n[2], n[1], n[0]);
        if (y < 100) y += 2000;
        return y is >= 1900 and <= 2300 && m is >= 1 and <= 12 && day >= 1 && day <= DateTime.DaysInMonth(y, m) ? (y, m, day) : default;
    }

    // 9/7/33
    internal static string DateText(Deal d) => d.Date.Year > 0 ? $"{d.Date.Day}/{d.Date.Month}/{d.Date.Year % 100:00}" : d.DateText;

    // Matches started, and those as a substitute after them: "3 (2)"; none at all: "-".
    internal static string Apps(Deal d)
    {
        if (double.IsNaN(d.Apps) && double.IsNaN(d.Subs)) return "-";
        int a = double.IsNaN(d.Apps) ? 0 : (int)d.Apps, s = double.IsNaN(d.Subs) ? 0 : (int)d.Subs;
        return s > 0 ? $"{a} ({s})" : a > 0 ? a.ToString(CultureInfo.InvariantCulture) : "-";
    }

    internal static string Whole(double v) => double.IsNaN(v) || v <= 0 ? "-" : Math.Round(v).ToString("0", CultureInfo.InvariantCulture);
    internal static string RatingText(double v) => double.IsNaN(v) || v <= 0 ? "-" : v.ToString("0.00", CultureInfo.InvariantCulture);

    // £5.75M, £38.5M, £243M, £400K: three figures at most, as FM's own.
    internal static string Money(double v, string sym)
    {
        if (double.IsNaN(v)) return "-";
        double a = Math.Abs(v);
        string F(double x) => x.ToString(x >= 99.95 ? "0" : x >= 9.995 ? "0.#" : "0.##", CultureInfo.InvariantCulture);
        string n = a >= 999.5e6 ? F(a / 1e9) + "BN" : a >= 999.5e3 ? F(a / 1e6) + "M" : a >= 999.5 ? F(a / 1e3) + "K" : a.ToString("0", CultureInfo.InvariantCulture);
        return (v < 0 ? "-" : "") + sym + n;
    }
    internal static string Signed(double v, string sym) => (v > 0 ? "+" : "") + Money(v, sym);

    internal static string Fee(Deal d, double factor, string sym) =>
        d.Loan ? "On loan" : d.Fee == Undisclosed ? "Undisclosed" : d.Fee == Nominal ? "Nominal" : double.IsNaN(d.Fee) || d.Fee < 0 ? "-" : Money(d.Fee * factor, sym);

    // FM's grade by its number (GradesDataCollection: 0 unknown, 1 F to 12 A+), or as it writes it; "" for none.
    private static readonly string[] Letters = { "", "F", "E", "D", "C-", "C", "C+", "B-", "B", "B+", "A-", "A", "A+" };
    internal static int GradeAt(string letters) => Math.Max(0, Array.IndexOf(Letters, letters ?? ""));

    internal static string Grade(string s)
    {
        s = (s ?? "").Trim();
        if (int.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out var n)) return n < Letters.Length ? Letters[n] : "";
        return s != "" && Array.IndexOf(Letters, s) > 0 ? s : "";
    }

    // ---- sums --------------------------------------------------------------------------------------------------------

    // What FM's numbers are in the money its headings show: the fees of a list against its heading's sum. 1 when that says
    // nothing. Checked: at least one list agreed.
    internal static (double Factor, string Sym, bool Checked) Scale(IReadOnlyList<Deal> all, string inText, string outText)
    {
        string sym = null;
        double factor = 1;
        bool ok = false;
        foreach (var (text, side) in new[] { (inText, true), (outText, false) })
        {
            var (s, shown, _) = ContractPlan.ParseMoney(text);
            sym ??= s;
            double f = ContractPlan.Factor(all.Where(d => d.In == side && !d.Loan && d.Fee > 0).Sum(d => d.Fee), shown);
            if (ok || double.IsNaN(f)) continue;
            factor = f; ok = true;
        }
        return (factor, sym ?? "\u00a3", ok);
    }

    // Received less spent, from FM's own headings as they are shown beside it; "" when either isn't known.
    internal static string Balance(string inText, string outText, string sym)
    {
        double a = ContractPlan.ParseMoney(inText).Value, b = ContractPlan.ParseMoney(outText).Value;
        return double.IsNaN(a) || double.IsNaN(b) ? "" : Signed(b - a, sym);
    }

    // The profits FM gives for the players sold, added up; "" when it gives none.
    internal static string Profit(IEnumerable<Deal> all, double factor, string sym)
    {
        var p = all.Where(d => d.Part == Part.Sold && !double.IsNaN(d.Profit) && d.Profit != 0).Select(d => d.Profit).ToList();
        return p.Count == 0 ? "" : Signed(p.Sum() * factor, sym);
    }

    // ---- order -------------------------------------------------------------------------------------------------------

    // The way a heading sorts on its first click: words and dates from the first up, figures from the highest down.
    internal static bool DownFirst(Col c) => c is Col.Apps or Col.Goals or Col.Assists or Col.Rating or Col.Fee;

    // A list by a column. What has no value is last either way; equals keep FM's order.
    internal static List<Deal> Sorted(IEnumerable<Deal> list, Col col, bool down)
    {
        double Num(Deal d) => col switch
        {
            Col.Date => d.Date.Year > 0 ? d.Date.Year * 10000 + d.Date.Month * 100 + d.Date.Day : double.NaN,
            Col.Age => d.Age,
            Col.Apps => double.IsNaN(d.Apps) && double.IsNaN(d.Subs) ? double.NaN : (double.IsNaN(d.Apps) ? 0 : d.Apps) + (double.IsNaN(d.Subs) ? 0 : d.Subs) / 1000,
            Col.Goals => d.Goals,
            Col.Assists => d.Assists,
            Col.Rating => d.Rating > 0 ? d.Rating : double.NaN,
            _ => d.Loan || d.Fee < 0 ? double.NaN : d.Fee,
        };
        string Word(Deal d) => col == Col.Player ? LastName(d.Name) : col == Col.Position ? d.Pos : d.Club;
        var all = list.OrderBy(d => d.Order).ToList();
        if (col is Col.Player or Col.Position or Col.Club)
        {
            var words = StringComparer.Create(CultureInfo.InvariantCulture, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace);
            var some = all.OrderBy(d => string.IsNullOrEmpty(Word(d)));
            return (down ? some.ThenByDescending(Word, words) : some.ThenBy(Word, words)).ToList();
        }
        var by = all.OrderBy(d => double.IsNaN(Num(d)));
        return (down ? by.ThenByDescending(Num) : by.ThenBy(Num)).ToList();
    }

    // FM sorts players by their last name.
    private static string LastName(string n)
    {
        int i = (n ?? "").IndexOf(' ');
        return i < 0 ? n ?? "" : n.Substring(i + 1) + " " + n.Substring(0, i);
    }

    // ---- room --------------------------------------------------------------------------------------------------------

    internal const float RowH = 34, TitleH = 38, HeadH = 28, Gap = 36;
    internal const float PadL = 4, PadR = 14;      // a row's own space at its ends (the scroll bar is in the right one)
    private const float NameMin = 165, ClubMin = 130;   // every column fits both lists beside the main page list (1,656 wide)

    // A list's columns and their widths in width units; player and club share what the rest leaves. Where they'd be cut, the
    // least needed columns go first. stats: FM shows this season's figures for the players.
    internal static List<(Col Col, float Width)> Columns(float width, bool fee, bool stats)
    {
        var w = new Dictionary<Col, float>
        {
            [Col.Date] = 70, [Col.Player] = 0, [Col.Age] = 34, [Col.Position] = 104, [Col.Club] = 0,
            [Col.Apps] = 50, [Col.Goals] = 50, [Col.Assists] = 56, [Col.Rating] = 58, [Col.Fee] = 92,
        };
        if (!fee) w.Remove(Col.Fee);
        if (!stats) foreach (var c in new[] { Col.Apps, Col.Goals, Col.Assists, Col.Rating }) w.Remove(c);
        float Free() => width - PadL - PadR - w.Values.Sum();
        foreach (var c in new[] { Col.Age, Col.Position, Col.Assists, Col.Goals, Col.Date, Col.Apps })
        {
            if (Free() >= NameMin + ClubMin) break;
            w.Remove(c);
        }
        float free = Math.Max(Free(), NameMin + ClubMin), extra = free - NameMin - ClubMin;
        w[Col.Player] = NameMin + extra * 0.5f;
        w[Col.Club] = ClubMin + extra * 0.5f;
        return w.OrderBy(k => k.Key).Select(k => (k.Key, k.Value)).ToList();
    }

    // The left column's share of the page: more beside the loans, which have no fee.
    internal static (float Left, float Right) Sides(float width, float divider, bool loans)
    {
        float left = (width - divider) * (loans ? 0.53f : 0.5f);
        return (left, width - divider - left);
    }

    // Two lists one above the other: the height of each one's rows, always whole rows. Both whole where they fit; else a
    // short one is whole and the other has the rest, and of two long ones each has about half.
    internal static (float Top, float Bottom) Heights(float height, int top, int bottom)
    {
        int rows = Math.Max(2, (int)((height - 2 * (TitleH + HeadH) - Gap) / RowH));
        top = Math.Max(1, top); bottom = Math.Max(1, bottom);   // an empty list has one line that says so
        if (top + bottom > rows)
        {
            top = Math.Min(top, rows - Math.Min(bottom, Math.Max(1, rows * 45 / 100)));
            bottom = Math.Min(bottom, rows - top);
        }
        return (top * RowH, bottom * RowH);
    }

    // The row at a height in a list's window, scrolled by that much; -1 for none.
    internal static int RowAt(float y, float scrolled, int rows)
    {
        if (float.IsNaN(y) || float.IsNaN(scrolled) || y < 0) return -1;
        int i = (int)((y + scrolled) / RowH);
        return i < rows ? i : -1;
    }

    // One list by itself.
    internal static float Height(float height, int n) => Math.Max(1, Math.Min(Math.Max(1, n), (int)((height - TitleH - HeadH) / RowH))) * RowH;
}
