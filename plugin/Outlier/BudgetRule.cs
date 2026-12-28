using System;
using System.Text.RegularExpressions;

namespace Outlier;

// What a deal does to a budget, for the talks pages (owner 22 Dec 2026 20:33: "a slightly clearer indication of the impact on
// the wage/transfer budget"): what is left now, what this deal takes or gives back, what is left then. From FM's own texts.
//
// A new contract for one of ours takes only what it costs over the present one. FM's own "remaining with contract" takes the
// whole new wage off and leaves the present one in (his log of 22 Dec: £110K left, a contract of £21.5K for one of £19.5K, and
// FM says £92K), so it is right for a signing only, and 0.10.14 to 0.10.16 showed it for every deal. It is worked out here.
internal static class BudgetRule
{
    public sealed class Impact
    {
        public bool Known;
        public double Now, By, Then;        // By: what the deal takes; below 0 it gives
        public string Sign = "", Per = "";
        // the parts of a bar, 0 to 1: what is left (or, over it, the budget itself), and the deal's part (over it, what goes beyond)
        public float Left, Part;

        public bool Over => Known && Then < -0.5;
        public bool Frees => Known && By < -0.5 && !Over;
        // it is this deal that can't be paid: one that takes nothing, or gives some back, doesn't put a budget over
        public bool Breaks => Over && By > 0.5;

        // as FM writes it; from ten million on a tenth is enough
        private string Bare(double v) => Math.Abs(v) < 9.995e6 ? OfferFigures.Exact(Math.Abs(v), Sign) : OfferFigures.Short(Math.Abs(v), Sign);
        private string Amount(double v) => $"{Bare(v)} {Per}".Trim();
        public string NowText => (Now < 0 ? "\u2212" : "") + Amount(Now);
        public string NowBare => (Now < 0 ? "\u2212" : "") + Bare(Now);
        public string ByText => Math.Abs(By) < 0.5 ? "No change" : (By > 0 ? "\u2212" : "+") + Amount(By);
        public string ByBare => Math.Abs(By) < 0.5 ? "None" : (By > 0 ? "\u2212" : "+") + Bare(By);
        // without a sign: the label says "left" or "over"
        public string ThenText => Amount(Then);
        public string ThenBare => Bare(Then);   // where the line says "p/w" already
        public string Key => $"{Known},{NowText},{ByText},{ThenText},{Over}";
    }

    private const float Least = 0.02f;   // the deal's part of the bar is seen, however small

    // now: what is left of the budget; cost: what the deal takes of it; back: what it gives back (the present contract)
    public static Impact Of(string now, string cost, string back = "")
    {
        var none = new Impact();
        if (!Read(now, out double n, out string per) || !Read(cost, out double c, out string pc) || pc != per) return none;
        double b = 0;
        if (back != "" && (!Read(back, out b, out string pb) || pb != per)) return none;
        var i = new Impact { Known = true, Now = n, By = c - b, Then = n - (c - b), Sign = OfferFigures.Sign(Bare(now)), Per = per };
        double have = Math.Max(n, 0);
        if (i.Over) { double all = i.By > 0 ? have - i.Then : 1; i.Left = i.By > 0 ? (float)(have / all) : 0; i.Part = 1 - i.Left; }
        else if (i.Frees) { i.Left = (float)(have / i.Then); i.Part = 1 - i.Left; }
        else if (have > 0) { i.Part = (float)(i.By / have); i.Left = 1 - i.Part; }
        if (i.Part > 0 && i.Part < Least) { i.Part = Least; i.Left = 1 - Least; }
        return i;
    }

    // The same with the deal's cost turned round: what a sale gives
    public static Impact Gain(string now, double gain)
    {
        if (double.IsNaN(gain) || !Read(now, out _, out string per)) return new Impact();
        string sign = OfferFigures.Sign(Bare(now));
        return Of(now, $"{sign}0 {per}".Trim(), $"{sign}{gain.ToString("0", System.Globalization.CultureInfo.InvariantCulture)} {per}".Trim());
    }

    // FM's own text for what is left says the same, as far as its rounding goes; without one there is nothing against it
    public static bool Same(Impact i, string left)
    {
        if (!Read(left, out double v, out string per)) return true;
        return i.Known && per == i.Per && Math.Abs(v - i.Then) <= Math.Max(Math.Max(Math.Abs(i.Now), Math.Abs(i.By)) * 0.015, 1);
    }

    private static bool Read(string text, out double value, out string per)
    {
        string s = OfferFigures.Plain(text);
        bool minus = Regex.IsMatch(s, @"^\D{0,3}[-\u2212\u2013]\D{0,3}\d");
        if (!OfferFigures.Money(Bare(text), out value, out per)) return false;
        if (minus) value = -value;
        return true;
    }

    private static string Bare(string text) => Regex.Replace(OfferFigures.Plain(text), @"^(\D{0,3})[-\u2212\u2013]", "$1");
}
