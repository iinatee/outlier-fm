using System;
using System.Globalization;

namespace Outlier;

// Short amounts as FM writes them. FM cuts and never rounds: 151,599,410 is "£151M", 56,986,440 "£56.98M", 805,833 "£805K",
// 1,803,967 "£1.8M" (45 of 45 of its amounts that our logs hold beside their figure). An amount that Outlier rounds reads one
// higher than the same amount on FM's page: £339M in the bank on Home, £338M in Finances (28 Dec, the playtest of 0.48.2).
// So every short amount of ours is cut here. Plain figures and words, no game types: tested.
internal static class MoneyRule
{
    // An amount read from FM's text and divided comes back as 8.3999999 for 8.4: a hair more before it is cut
    private const double Hair = 1e-8;

    // Cut to so many places, towards nought
    internal static double Cut(double value, int places)
    {
        if (double.IsNaN(value) || double.IsInfinity(value)) return value;
        double p = Math.Pow(10, places);
        return Math.Truncate(value * p + Math.Sign(value) * Hair) / p;
    }

    // Cut, and with no noughts at the end: "56.98", "1.8", "151"
    internal static string Digits(double value, int places) => Cut(value, places).ToString("0." + new string('#', places), CultureInfo.InvariantCulture);

    // FM's short amount without its sign: £850, £3.5K, £17.25K, £805K, £8.78M, £56.98M, £151M. places: as many as there is room for (FM: 2)
    internal static string Short(double value, int places = 2)
    {
        double a = Math.Floor(Math.Abs(value) + 1e-3);      // whole pounds; 999,999.9999 is a million that was divided and multiplied
        return a >= 1e9 ? Digits(a / 1e9, places) + "BN"
             : a >= 1e6 ? Digits(a / 1e6, a >= 1e8 ? 0 : places) + "M"
             : a >= 1e3 ? Digits(a / 1e3, a >= 1e5 ? 0 : places) + "K"
             : Digits(a, 0);
    }

    // The same with the currency in front and a minus before it; "-" when it isn't known
    internal static string Said(double value, string sign, int places = 2) =>
        double.IsNaN(value) || double.IsInfinity(value) ? "-" : (value <= -1 ? "-" : "") + (sign ?? "") + Short(value, places);
}
