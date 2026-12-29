using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Outlier;

// The scroll wheel over a drop-down field of numbers (owner 22 Dec 2026 18:51: "Can % and year fields be adjustable by scroll
// wheel, similar to how wage and other fees are?"), without the game: which fields it works on and where a notch leads.
// TalksWheel.cs does the rest.
internal static class WheelRule
{
    private static readonly Regex Lead = new(@"^(\d{1,4}(?:[.,]\d{1,2})?)\s*(%|\p{L}[\p{L}\-]*)?(?<rest>.*)$", RegexOptions.CultureInvariant | RegexOptions.Singleline);
    private static readonly Regex Dated = new(@"^\s*[/.\-\u2013]\s*\d", RegexOptions.CultureInvariant);
    private const string Months = "|jan|feb|mar|apr|may|jun|jul|aug|sep|oct|nov|dec|";
    private static readonly string[] Ordinals = { "st", "nd", "rd", "th" };

    // "10%", "0% (N/A)", "5 years (Oct 2033 - Jun 2038)", "10 games", "1 Instalment", "3": the number a choice is about. Words,
    // money, dates ("6/10/2033", "4 January") and places ("4th") are none.
    public static bool Number(string text, out double n, out string unit)
    {
        n = double.NaN; unit = "";
        var m = Lead.Match(OfferFigures.Plain(text));
        if (!m.Success) return false;
        unit = m.Groups[2].Value.ToLowerInvariant();
        string rest = m.Groups["rest"].Value;
        if (unit == "" ? rest.Trim() != "" || Dated.IsMatch(rest) : Array.IndexOf(Ordinals, unit) >= 0 || Months.Contains("|" + (unit.Length > 3 ? unit.Substring(0, 3) : unit) + "|", StringComparison.Ordinal) && unit is not ("month" or "months")) return false;
        if (unit is "k" or "m" or "bn") return false;
        if (unit.Length > 1 && unit[^1] == 's') unit = unit.Substring(0, unit.Length - 1);   // "1 year", "2 years"
        return double.TryParse(m.Groups[1].Value.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out n);
    }

    // A field takes the wheel when it shows a number, or when most of what it offers does ("None", then "10%", "20%" ...).
    // choices: their texts, as far as they can be read (null or "" where not).
    public static bool Takes(string shown, IReadOnlyList<string> choices)
    {
        if (Number(shown, out _, out _)) return true;
        int numbers = 0, read = 0;
        if (choices != null) foreach (var c in choices) if (!string.IsNullOrWhiteSpace(c)) { read++; if (Number(c, out _, out _)) numbers++; }
        return numbers >= 2 && numbers * 2 > read;
    }

    // Where a list that is scrolled to `at` stands after a turn of the wheel (above 0: down): no further than its ends, and still
    // where all of it is seen or it hasn't been laid out yet.
    public static float Scrolled(float at, float content, float seen, float turn)
    {
        float most = content - seen;
        if (!(most > 1f) || !(seen > 1f) || float.IsNaN(at + turn)) return at;
        return Math.Clamp(at + turn, 0f, most);
    }

    // Which way along the list the numbers grow: 1 or -1; 0 when that can't be told
    public static int Grows(IReadOnlyList<string> choices)
    {
        int up = 0, down = 0;
        double last = double.NaN;
        if (choices != null)
            foreach (var c in choices)
            {
                if (!Number(c, out double n, out _)) continue;
                if (n > last) up++; else if (n < last) down++;
                last = n;
            }
        return up > down ? 1 : down > up ? -1 : 0;
    }

    // The place in the list that many notches (above 0: more) from the present one, over the entries that only open a further list,
    // and no further than the ends. way: 1 where the list grows downwards, else -1.
    public static int Step(int from, int count, int notches, int way, Func<int, bool> skip)
    {
        if (from < 0 || from >= count || notches == 0) return from;
        int dir = Math.Sign(notches) * (way < 0 ? -1 : 1), at = from;
        for (int left = Math.Abs(notches), i = from + dir; left > 0 && i >= 0 && i < count; i += dir)
            if (skip == null || !skip(i)) { at = i; left--; }
        return at;
    }
}
