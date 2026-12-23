using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

// For 0.19: what Home's Boardroom says, out of what Outlier has read already for the page list's tooltips (RailFacts) and for the recruitment
// pages (Recruiting). Nothing is asked of FM for it. What isn't known is left out. No Unity types (tests: HomePlanTests.cs).
internal static class HomeFill
{
    internal static void Boardroom(HomeExtra m, RailFacts f, Recruiting r)
    {
        m.Deals.Clear(); m.Mood.Clear(); m.Ends.Clear();
        string sign = f.Sign != "" ? f.Sign : r?.Purse.Sign ?? "";
        string Cash(double v) => double.IsNaN(v) || sign == "" ? "" : RecruitRule.Money(v, sign);
        m.Balance = Cash(f.Balance); m.BalanceSaid = f.Balance < 0 ? "In debt" : "In the bank";
        m.Forecast = double.IsNaN(f.Forecast) ? "" : Cash(Math.Abs(f.Forecast)); m.ForecastSaid = f.Forecast < 0 ? "Loss by the end of the season" : "Profit by the end of the season";

        void Deal(string what, string v, string go, int good = 0) { if (v != "") m.Deals.Add(new HomeLine { What = what, Value = v, Go = go, Good = good }); }
        static string N(int n) => n < 0 ? "" : n == 0 ? "None" : n.ToString("#,0", Inv);
        if (f.DealsIn) Deal("Offers waiting for your answer", N(f.ToAnswer), "go:deals", f.ToAnswer > 0 ? -1 : 0);
        Deal("Transfer window", f.Window, "go:deals", f.Window == "Open" ? 1 : 0);
        if (f.FoundIn) Deal("Players your club has found", N(f.Found), "go:targets");
        Deal("On your shortlist", N(f.Shortlist), "go:targets");
        if (f.FocusIn) Deal("Recruitment focuses", N(f.Focuses), "go:scouting", f.Struggling > 0 ? -1 : 0);
        Deal("Left to spend on scouting", Cash(f.Scouting), "go:scouting");

        void Mood(string what, string v, int good = 0) { if (v != "") m.Mood.Add(new HomeLine { What = what, Value = v, Good = good }); }
        static int Good(int grade) => grade >= 7 ? 1 : grade is > 0 and <= 4 ? -1 : 0;
        Mood("The board", f.Board > 0 ? FeedbackRule.Feeling(f.Board) : "", Good(f.Board));
        Mood("The supporters", f.Fans > 0 ? FeedbackRule.Feeling(f.Fans) : "", Good(f.Fans));
        Mood("Job security", f.SecurityWord, RailCards.Security(f.Security) switch { RailTone.Good => 1, RailTone.Bad => -1, _ => 0 });
        if (f.Fair is { } fair) Mood("Financial Fair Play", fair ? "Compliant" : "Non-compliant", fair ? 1 : -1);
        Mood("Your contract ends", TransferPlan.DateOf(f.ContractEnd) is { Year: > 0 } d ? Month(d.Month, d.Year) : f.ContractEnd);
        Mood("Empty staff jobs", N(f.Vacancies), f.Vacancies > 0 ? -1 : 0);

        m.EndsIn = r is { OwnIn: true, Today.Year: > 0 };
        if (!m.EndsIn) return;
        int now = ContractPlan.SeasonEnd(r.Today.Year, r.Today.Month);
        static int Ends(Prospect p) => ContractPlan.SeasonEnd(p.End.Year, p.End.Month);
        foreach (var p in r.Own.Where(p => !p.LoanIn && p.Known && p.End.Year > 0 && Ends(p) <= now + 1).OrderBy(p => (p.End.Year, p.End.Month)).ThenByDescending(p => double.IsNaN(p.Wage) ? -1 : p.Wage).Take(10))
            m.Ends.Add(new HomeEnd { P = p.P, When = p.Renewed ? "New deal agreed" : Month(p.End.Month, p.End.Year), Soon = !p.Renewed && Ends(p) == now,
                Wage = double.IsNaN(p.Wage) || r.Purse.Sign == "" ? p.WageText : $"{OfferFigures.Short(p.Wage, r.Purse.Sign)} {r.Purse.Per}".Trim() });
    }

    private static readonly string[] Months = { "", "January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December" };
    private static string Month(int m, int y) => m is >= 1 and <= 12 ? $"{Months[m]} {y}" : y.ToString(Inv);

    // All of it in one line, to see whether anything is new
    internal static string Mark(HomeExtra m) => string.Join("|", m.Deals.Concat(m.Mood).Select(l => l.What + l.Value + l.Good).Concat(m.Ends.Select(e => e.P.Name + e.When + e.Wage)).Concat(m.Best.Select(b => $"{b.P.Name}{b.Score}"))
        .Concat(m.Team.Men.Select(p => $"{p.P.Name}{p.In}{p.Rating}")).Append(m.Balance).Append(m.Forecast).Append($"{m.TeamIn}{m.EndsIn}{m.BestIn}"));
}
