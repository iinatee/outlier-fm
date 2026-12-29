using System;
using System.Globalization;

namespace Outlier;

// 0.10.15, RatingInk's rules: which of FM's style classes are a rating's, a form bar's or a compared attribute's, and what
// the figure FM chose the class from says. No Unity types here (tests).
internal static class InkRule
{
    internal enum Kind { None, Pill, Bar, Attribute }

    private const string PillClass = "data_display-average_rating-", BarClass = "form_bar_range_", AttrClass = "attribute-text-player-";

    // Asked for every class FM's style setters set, so the first letters decide.
    internal static Kind Of(string c)
    {
        if (c == null || c.Length < 16) return Kind.None;
        return c[0] switch
        {
            'd' => c.StartsWith(PillClass, StringComparison.Ordinal) ? Kind.Pill : Kind.None,
            'f' => c.StartsWith(BarClass, StringComparison.Ordinal) ? Kind.Bar : Kind.None,
            'a' => c.StartsWith(AttrClass, StringComparison.Ordinal) ? Kind.Attribute : Kind.None,
            _ => Kind.None,
        };
    }

    // The class FM gives an element without a figure ("...-rating-null", "form_bar_range_none")
    internal static bool Empty(Kind k, string c) => k == Kind.Pill ? c.EndsWith("null", StringComparison.Ordinal) : k == Kind.Bar && c.EndsWith("none", StringComparison.Ordinal);

    // The figure as it is shown: a rating of 1 to 10 with two decimals (a bar's comes as 0 to 100), an attribute of 1 to 20.
    // NaN: none.
    internal static float Figure(Kind k, double v)
    {
        if (double.IsNaN(v) || double.IsInfinity(v)) return float.NaN;
        switch (k)
        {
            case Kind.Pill: return RatingForm.Norm(v);
            case Kind.Bar: return v is > 0 and <= 100 ? (float)Math.Round(v / 10.0, 2) : float.NaN;
            case Kind.Attribute: { double a = Math.Round(v); return a is >= 1 and <= 20 ? (float)a : float.NaN; }
            default: return float.NaN;
        }
    }

    // Can FM have chosen this class from this figure? It goes by the whole number (a class of its own under 6 and from 9 up).
    // Asked before the figure is trusted: a wrong one read from FM would be coloured with confidence. An attribute's class
    // says who is ahead, nothing about the figure.
    internal static bool Fits(Kind k, string c, float figure)
    {
        if (float.IsNaN(figure)) return true;
        float lo, hi;
        if (k == Kind.Pill)
        {
            if (c.EndsWith("less-than-6", StringComparison.Ordinal)) { lo = 0f; hi = 6f; }
            else if (c.Length > 2 && c[^2] == '-' && c[^1] is >= '6' and <= '9') { lo = c[^1] - '0'; hi = lo == 9f ? 10f : lo + 1f; }
            else return true;
        }
        else if (k == Kind.Bar)
        {
            // form_bar_range_60_to_70
            string r = c.Substring(BarClass.Length);
            int to = r.IndexOf("_to_", StringComparison.Ordinal);
            if (to <= 0 || !int.TryParse(r.AsSpan(0, to), NumberStyles.None, CultureInfo.InvariantCulture, out int a) || !int.TryParse(r.AsSpan(to + 4), NumberStyles.None, CultureInfo.InvariantCulture, out int b)) return true;
            lo = a / 10f; hi = b / 10f;
        }
        else return true;
        return figure >= lo - 0.51f && figure <= hi + 0.51f;   // whether FM cuts or rounds to the whole number
    }

    // The figure a cell shows, as Figure gives it: a rating, or an attribute, a range of one ("12-15", not fully known) by its
    // low end, as FM colours it everywhere else. NaN: none.
    internal static float Shown(Kind k, string text)
    {
        text = (text ?? "").Trim();
        if (k == Kind.Attribute)
        {
            int n = 0;
            while (n < text.Length && n < 3 && char.IsDigit(text[n])) n++;
            return n > 0 && int.TryParse(text.AsSpan(0, n), NumberStyles.None, CultureInfo.InvariantCulture, out int a) && a is >= 1 and <= 20 ? a : float.NaN;
        }
        return Ratings.Parse(text);
    }

    // The colour a figure has. null: FM's own.
    internal static uint? Rgb(Kind k, float figure, bool training = false)
    {
        if (float.IsNaN(figure)) return null;
        if (k == Kind.Attribute) return Scale.Attr(figure);
        if (training) return Ratings.TrainingInk(figure);
        return Ratings.Step(figure) is int s ? Scale.Percentiles.At(s) : null;
    }
}
