using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Outlier;

// The Player Database's own views and columns (OwnColumns), without the game: the names and headings from playerviews.py's list,
// and what each of our columns says for the figures FM gave its cell. No Unity types here (tests).
internal static class OwnRule
{
    // ---- names and headings ------------------------------------------------------------------------------------------

    internal sealed class Book
    {
        public readonly List<(int Fm, string Name)> Views = new();
        public readonly Dictionary<string, string> Everywhere = new(StringComparer.Ordinal);                 // our columns, in any view
        public readonly Dictionary<(int View, string Column), string> Heads = new();

        public readonly Dictionary<string, Stand> Stands = new(StringComparer.Ordinal);                      // how a column stands, in our views

        // The heading of a column in the view FM knows by this number (0: a saved view, or not known). null: FM's.
        public string Head(int view, string column)
        {
            if (column == null) return null;
            if (view != 0 && Heads.TryGetValue((view, column), out var h)) return h;
            return Everywhere.TryGetValue(column, out h) ? h : null;
        }

        public string View(int fm) { foreach (var v in Views) if (v.Fm == fm) return v.Name; return null; }
    }

    // Mid: a figure, in the middle under a heading in the middle. Tag: the value, its tag as wide as the column. Up: FM's cell writes a
    // size smaller than the rest of the row, so its letters come up to it. Gap: words that keep clear of the next column. A column that isn't in the list stands at the left, as FM has it.
    internal readonly record struct Stand(bool Mid, bool Tag, bool Up, bool Gap = false);

    // How far left of its column's middle a figure has to stand to be under the middle of its heading: FM keeps room for the sorting
    // arrow at the right of every heading. 0 where what was measured can't be right.
    internal static float Under(float colLeft, float colWidth, float headLeft, float headWidth, float unit)
    {
        if (!(colWidth > 0) || !(headWidth > 0) || !(unit > 0)) return 0;
        float by = (float)Math.Round((headLeft + headWidth / 2 - colLeft - colWidth / 2) / unit);
        return Math.Abs(by) <= 16 ? by : 0;
    }

    // Letters small enough for a text to stand whole in its room (Nathan 23 Dec 00:32: "names should never appear cut off"). need: its
    // width in letters of the size full. 0: it fits as it is. Never under 10, where letters stop being readable.
    internal static float Fit(float need, float room, float full)
    {
        if (!(need > 0) || !(room > 0) || !(full > 0) || need <= room) return 0;
        return Math.Min(full, Math.Max(10f, (float)Math.Floor(full * room / (need * 1.01f) * 2) / 2));
    }
    // So few letters that they fit whatever they are: not worth measuring
    internal static bool Short(string text, float room) => text.Length * 11f <= room;

    // One round of a table's columns and then how they stand, over as many frames as the time allowed makes it. A round that had to
    // fit in one frame never ended in a view with many columns of ours, so nothing was put in place there (Profile in 0.21.6).
    internal sealed class Round
    {
        private int _at, _of; private bool _on;
        public uint Ver;                                                      // the panel's version when the round began

        public void Drop() => _on = false;
        // part and last answer false when their time is up. True: the round is over, the next call begins another.
        public bool Go(int n, uint ver, Func<int, bool> part, Func<bool> last)
        {
            if (!_on || n != _of) { _on = true; _at = 0; _of = n; Ver = ver; }
            for (; _at < n; _at++) if (!part(_at)) return false;
            if (!last()) return false;
            _on = false;
            return true;
        }
    }

    internal static Book Read(string text)
    {
        var b = new Book();
        foreach (var raw in (text ?? "").Split('\n'))
        {
            var p = raw.TrimEnd('\r').Split('|');
            if (p[0] == "view" && p.Length == 3 && int.TryParse(p[1], NumberStyles.None, CultureInfo.InvariantCulture, out int id)) b.Views.Add((id, p[2]));
            else if (p[0] == "stand" && p.Length == 4) b.Stands[p[1]] = new(p[2] == "mid", p[2] == "tag", p[3] == "1", p[2] == "gap");
            else if (p[0] == "head" && p.Length == 4)
            {
                if (p[1] == "*") b.Everywhere[p[2]] = p[3];
                else if (int.TryParse(p[1], NumberStyles.None, CultureInfo.InvariantCulture, out int v)) b.Heads[(v, p[2])] = p[3];
            }
        }
        return b;
    }

    // A menu's rows are the Player Database's views when most of the rows are ours or most of ours are among them, by FM's words or
    // by our names. fm: FM's words for each of Views, in order. FM's own list of views (the shortlist's, a focus's) has ten of the
    // same words, so two of those it doesn't have must be there too.
    private static readonly HashSet<string> OnlyOurs = new() { "Transfers", "Prospects", "Scouting" };
    internal static bool IsViews(IReadOnlyList<string> rows, Book b, IReadOnlyList<string> fm)
    {
        int hits = 0, sure = 0;
        for (int i = 0; i < b.Views.Count && i < fm.Count; i++)
            foreach (var r in rows) if (r != "" && (r == fm[i] || r == b.Views[i].Name)) { hits++; if (OnlyOurs.Contains(b.Views[i].Name)) sure++; break; }
        return sure >= 2 && hits >= 5 && (hits * 4 >= b.Views.Count * 3 || hits * 10 >= rows.Count * 6);
    }

    // ---- figures -----------------------------------------------------------------------------------------------------

    internal enum Tone { Plain, Soft, Good, Better, Warn, Bad }
    internal readonly record struct Said(string Text, Tone Tone)
    {
        public static readonly Said None = new("-", Tone.Soft);
    }

    // A figure of FM's as text: "0.34", "0,34", "1,234", "7". NaN: none.
    internal static double Figure(string t)
    {
        t = (t ?? "").Trim();
        if (t.Length == 0 || t.Length > 16) return double.NaN;
        t = t.Replace('\u2212', '-').Replace("\u00a0", "").Replace("\u202f", "").Replace(" ", "");
        int dot = t.LastIndexOf('.'), comma = t.LastIndexOf(',');
        if (dot >= 0 && comma >= 0) t = dot > comma ? t.Replace(",", "") : t.Replace(".", "").Replace(',', '.');
        else if (comma >= 0) t = Grouped(t, ',') ? t.Replace(",", "") : t.Replace(',', '.');
        else if (dot >= 0 && t.IndexOf('.') != dot) t = t.Replace(".", "");
        return double.TryParse(t, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double v) ? v : double.NaN;
    }

    // 1,234 and 1,234,567, not 0,345
    private static bool Grouped(string t, char by)
    {
        var p = t.TrimStart('-').Split(by);
        if (p[0].Length is 0 or > 3 || p[0] == "0") return false;
        for (int i = 1; i < p.Length; i++) if (p[i].Length != 3) return false;
        return true;
    }

    // npxG and xA a game, as the two columns beside it show them
    internal static Said Sum(string one, string two)
    {
        double a = Figure(one), b = Figure(two);
        return double.IsNaN(a) || double.IsNaN(b) ? Said.None : new((Math.Round(a, 2) + Math.Round(b, 2)).ToString("0.00", CultureInfo.InvariantCulture), Tone.Plain);
    }

    // "13|13", "18|20": FM's range of stars, in its two scales (DealRule.Stars)
    private static DealRule.Stars Stars(string range)
    {
        var p = (range ?? "").Split('|');
        return p.Length != 2 ? default : new DealRule.Stars(Figure(p[0]), Figure(p[1]));
    }

    // How many stars a player may still gain: the middle of what FM thinks he can become less the middle of what he is.
    internal static Said Grow(string now, string later)
    {
        var a = Stars(now); var b = Stars(later);
        if (!a.Known || !b.Known || a.Youth != b.Youth) return Said.None;                          // beside two teams: no difference to give
        double stars = Math.Round((b.Value - a.Value) * 4) / 4;        // half stars; a range's middle can be a quarter
        if (stars <= 0) return new("At peak", Tone.Soft);
        return new("+" + stars.ToString("0.##", CultureInfo.InvariantCulture) + (stars == 1 ? " star" : " stars"), stars >= 1.5 ? Tone.Good : stars >= 1 ? Tone.Better : Tone.Plain);
    }

    // ---- money -------------------------------------------------------------------------------------------------------

    internal readonly record struct Money(double Value, string Before, string After, double Year)      // Year: how often a year it is paid (0: not said)
    {
        public bool Known => Value > 0;
    }
    internal static readonly Money NoMoney = new(double.NaN, "", "", 0);
    private static readonly Regex Cash = new(@"^(?<a>[^\d\-]*?)\s*(?<n>\d[\d.,\u00a0\u202f ]*?)\s*(?<m>bn|[KMB])?(?![\p{L}])\s*(?<z>[^\d]*)$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    // "£1,250,000", "£1.3K p/w", "€45K p/a", "12.5M kr". A range or words: not known.
    internal static Money Parse(string t)
    {
        var m = Cash.Match((t ?? "").Trim());
        if (!m.Success || m.Groups["a"].Value.Contains('(')) return NoMoney;      // "(£1)" is FM's "none" for a price: less than nothing
        double v = Figure(m.Groups["n"].Value.Trim());
        if (double.IsNaN(v)) return NoMoney;
        v *= m.Groups["m"].Value.ToUpperInvariant() switch { "K" => 1e3, "M" => 1e6, "B" or "BN" => 1e9, _ => 1 };
        string after = m.Groups["z"].Value.Trim(), low = after.ToLowerInvariant();
        double year = 0; int cut = -1;
        foreach (var (word, times) in Terms) { int at = low.IndexOf(word, StringComparison.Ordinal); if (at >= 0) { year = times; cut = at; break; } }
        if (cut >= 0) after = after.Substring(0, cut).Trim();
        return new(v, m.Groups["a"].Value, after, year);
    }
    private static readonly (string, double)[] Terms = { ("p/w", 52), ("pw", 52), ("per week", 52), ("p/m", 12), ("per month", 12), ("p/a", 1), ("p/y", 1), ("per year", 1), ("per annum", 1) };

    // As FM writes short amounts: £850, £1.3K, £45K, £1.75M, £12.5M
    internal static string Short(double v, Money like)
    {
        string n;
        if (v >= 999_500_000) n = Digits(v / 1e9) + "B";
        else if (v >= 999_500) n = Digits(v / 1e6) + "M";
        else if (v >= 1000) n = Digits(v / 1e3) + "K";
        else n = Math.Round(v).ToString("0", CultureInfo.InvariantCulture);
        return like.Before + n + (like.After == "" ? "" : " " + like.After);
    }
    private static string Digits(double v) => (v >= 99.95 ? Math.Round(v) : v >= 9.995 ? Math.Round(v, 1) : Math.Round(v, 2)).ToString("0.##", CultureInfo.InvariantCulture);

    // From the least to the most he would want, as his contract is paid (its "p/w" stands in the Wage column)
    internal static Said Demand(string low, string high)
    {
        Money a = Parse(low), b = Parse(high);
        if (!b.Known) return a.Known ? new(Short(a.Value, a), Tone.Plain) : Said.None;
        string most = Short(b.Value, b);
        if (!a.Known || a.Value > b.Value) return new(most, Tone.Plain);
        string least = Short(a.Value, a);
        return new(least == most ? most : least + " - " + most, Tone.Plain);
    }

    // What the first year would cost: the asking price, else the top of what FM thinks he is worth; and a year of the most he would
    // want, else of what he earns now. Nothing is said unless both are known: half a sum would look cheap.
    internal static Said Cost(string range, string high, string wage)
    {
        var p = (range ?? "").Split('|');
        Money fee = Parse(p[0]), pay = Parse(high), now = Parse(wage);
        if (!fee.Known && p.Length > 1) fee = Parse(p[1]);
        double year = pay.Year > 0 ? pay.Year : now.Year > 0 ? now.Year : 52;
        if (!pay.Known) pay = now;
        if (!fee.Known || !pay.Known) return Said.None;
        return new(Short(fee.Value + pay.Value * year, fee), Tone.Plain);
    }

    // ---- time, counts, areas -----------------------------------------------------------------------------------------

    private static readonly Regex Part = new(@"(\d+)\s*(year|yr|month|mth|week|wk|day)s?\b", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    // "2 years, 83 days" in a column's width, in whole months, red for the last six and amber for the last twelve. What is written here is
    // read again when the view changes, so it must come out the same (0.21.0 gave "1 year" for one and 264 days, amber the second time).
    // Words that aren't English
    // stay as they are.
    internal static Said TimeLeft(string t)
    {
        t = (t ?? "").Trim();
        if (t == "" || t.ToUpperInvariant() is "N/A" or "-") return Said.None;      // no club, no contract
        double months = 0; int n = 0; string small = null;
        foreach (Match m in Part.Matches(t))
        {
            int v = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture); n++;
            switch (char.ToLowerInvariant(m.Groups[2].Value[0]))
            {
                case 'y': months += 12 * v; break;
                case 'm': months += v; break;
                case 'w': months += v / 4.345; small ??= v + (v == 1 ? " week" : " weeks"); break;
                default: months += v / 30.4; small ??= v + (v == 1 ? " day" : " days"); break;
            }
        }
        if (n == 0) return new(t, Tone.Plain);
        int whole = (int)Math.Floor(months + 1e-6), years = whole / 12, rest = whole % 12;
        var tone = whole <= 6 ? Tone.Bad : whole <= 12 ? Tone.Warn : Tone.Plain;
        if (whole < 1) return new(small ?? t, tone);
        if (years == 0) return new(rest + (rest == 1 ? " month" : " months"), tone);
        return new(rest == 0 ? years + (years == 1 ? " year" : " years") : years + (years == 1 ? " yr " : " yrs ") + rest + (rest == 1 ? " mth" : " mths"), tone);
    }

    // One amount as FM writes short ones: "£5,750,000" is £5.75M. "N/A" is a dash, as in our own columns; other words stay.
    internal static Said Amount(string t)
    {
        t = (t ?? "").Trim();
        if (t.ToUpperInvariant() is "" or "N/A" or "-") return Said.None;
        var m = Parse(t);
        return new(m.Known && m.Year == 0 ? Short(m.Value, m) : t, Tone.Plain);
    }

    // Two decimals in every row: FM writes 6.04, 1.1 and 0 under one another
    internal static string Two(string t) { double v = Figure(t); return double.IsNaN(v) ? (t ?? "").Trim() : v.ToString("0.00", CultureInfo.InvariantCulture).Replace("-0.00", "0.00"); }

    // A share under a heading with "%": FM writes 51% in one column and 37 in the next
    internal static string Share(string t)
    {
        t = (t ?? "").Trim();
        return t.Length is > 0 and <= 3 && int.TryParse(t, NumberStyles.None, CultureInfo.InvariantCulture, out int v) && v <= 100 ? t + "%" : t;
    }

    // How many clubs are after him
    internal static Said Clubs(string t) { double n = Figure(t); return double.IsNaN(n) ? new((t ?? "").Trim(), Tone.Plain) : n <= 0 ? new("None", Tone.Soft) : new(n.ToString("0", CultureInfo.InvariantCulture), Tone.Plain); }

    // The part of the season missed through injury: over a fifth of it stands out
    // FM says "40% missed"; the heading has the word already
    internal static Said Missed(string t)
    {
        t = (t ?? "").Trim();
        var m = Regex.Match(t, @"\d+(?:[.,]\d+)?\s*%");
        if (!m.Success) return new(t, Tone.Plain);
        return new(m.Value, Figure(m.Value.Replace("%", "")) > 20 ? Tone.Bad : Tone.Plain);
    }

    // An area of the wheel, 1 to 20, from FM's two values for it: a whole number, one with decimals ("13.458", "13,458") or a word.
    // 0: neither is one.
    internal static int Area(string number, string said) { int a = Area(number); return a > 0 ? a : Area(said); }
    private static int Area(string t)
    {
        t = (t ?? "").Trim().Replace(',', '.');
        if (!double.TryParse(t, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double n)) return 0;
        return n is >= 0.5 and < 20.5 ? Math.Clamp((int)Math.Round(n, MidpointRounding.AwayFromZero), 1, 20) : 0;
    }
}
