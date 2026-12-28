using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// Staff > Staff Recruitment > offers (owner 28 Dec 2026 04:31: "Staff should be grouped by department and allow you to see if you have enough/too many offers
// out"): what the page says, and what follows from what FM says of its offers and of its places for staff. No Unity or FM types here (StaffOffersTests.cs).
internal sealed class StaffMan
{
    public Named P = new(), Club = new() { Kind = 1 };
    public string Key = "", Job = "", Wage = "", Until = "", Age = "", Standing = "";
    public Dealing D;                                              // the offer; null: one of the staff
    public object Tag;                                             // FM's person, for its buttons
    public bool Over => D != null && (StaffOffersRule.Over(D.Code) || D.Reply is Reply.Rejected or Reply.Ended); // nothing comes of it any more
    public bool Answer => D != null && RecruitRule.Waits(D) && !Over;
    public string Given => D == null ? "" : RecruitRule.Word(D.Reply, D.In);      // what we answered: FM says nothing of it until the next Continue
}

// One of FM's groups of jobs that share their places ("Coaches": assistant managers, coaches, goalkeeping and fitness coaches)
internal sealed class StaffJob
{
    public string Name = "", Type = "";                            // Type: FM's number for the job
    public int Count, Limit = int.MinValue, Places = -1;              // Count, Limit: as FM has them; Places -1: FM gives no limit, or none is known
    public readonly List<StaffMan> Offers = new(), Now = new();
    // FM's name without what it counts among them: "Coaches (General, Goalkeeping, Fitness)"
    public string Title => Name.IndexOf(" (", StringComparison.Ordinal) is > 0 and var i ? Name.Substring(0, i) : Name;
    public string[] Kinds => Name.IndexOf('(') is >= 0 and var i ? Name.Substring(i + 1).TrimEnd(' ', ')').Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries) : Array.Empty<string>();
    public int Out => Offers.Count(o => !o.Over);
    // Whom FM counts among the staff already though there is only an offer (or a new contract for someone here): once, with the offers
    public int Staff => Math.Max(0, Count - Offers.Count(o => !o.Over && Has(o)));
    public bool Known => Places >= 0;
    public int Over => Known ? Staff + Out - Places : 0;
    internal bool Has(StaffMan o) => o.Key != "" && Now.Exists(n => n.Key == o.Key);
}
internal sealed class StaffDept { public string Name = ""; public readonly List<StaffJob> Jobs = new(); }

internal sealed class StaffOffersFacts
{
    public readonly List<StaffDept> Depts = new();
    public readonly List<(StaffMan Man, StaffJob Job)> Leaving = new();      // other clubs' offers for our staff; Job: whose place they would leave
    public string Wages = "", After = "", Cost = "", Chosen = "";
    public object ClubRef;
    public bool Read;                                              // FM has answered: until then nothing is said to be none
    public IEnumerable<StaffJob> Jobs => Depts.SelectMany(d => d.Jobs);
    public IEnumerable<StaffMan> Offers => Jobs.SelectMany(j => j.Offers);
}

internal static class StaffOffersRule
{
    internal static readonly string[] Names = { "Coaching", "Recruitment", "Medical" };
    internal const int NoLimit = 200;                              // more places than any club has: no limit

    // FM's numbers for how far an offer is (RecruitRule.Where): turned down, called off, withdrawn, contract turned down, no work permit
    internal static bool Over(int code) => code is 4 or 5 or 6 or 13 or 14;

    internal enum Tone { Many, Few, Enough, Full, None }
    internal static (string Text, Tone Tone) Says(StaffJob j, int leave = 0)
    {
        if (!j.Known) return ("", Tone.None);
        int over = j.Over - leave;
        return over > 0 ? ($"{over} too many", Tone.Many) : over < 0 ? ($"{-over} short", Tone.Few) : j.Out > 0 ? ("Enough", Tone.Enough) : ("Full", Tone.Full);
    }

    private static readonly string[] Numbers = { "none", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten" };
    internal static string IfAll(int n) => n == 1 ? "if this one signs" : n == 2 ? "if both sign" : $"if all {(n < Numbers.Length ? Numbers[n] : n.ToString(Sheet.Inv))} sign";
    internal static string Answers(int n) => n == 0 ? "" : n == 1 ? "1 needs your answer" : $"{n} need your answer";

    // ---- which of FM's groups an offer's job belongs to ------------------------------------------------------------------------------------------

    // Letters only, without a plural's ending: "Coaches" and "Coach", "Physios" and "Physio"
    internal static string Bare(string s)
    {
        s = new string((s ?? "").ToLowerInvariant().Where(char.IsLetter).ToArray());
        return s.EndsWith("ches", StringComparison.Ordinal) ? s.Substring(0, s.Length - 2) : s.EndsWith("ss", StringComparison.Ordinal) || !s.EndsWith('s') ? s : s.Substring(0, s.Length - 1);
    }

    // An offer names a job, a place belongs to a group of them. In this order: the group of that name; the group one of the staff with that job stands in; the
    // group with FM's number for the job (types: job and number, from FM's list of jobs of the person); then a coach, by the word, in the group of coaches. Where
    // FM's name says which coaches it counts ("General, Goalkeeping, Fitness"), only those: it says nothing of an under-18s coach, and neither do we (0.48.1).
    // Null: not known, and the page says no more of it than FM does
    internal static StaffJob Group(string job, IReadOnlyList<StaffDept> depts, IEnumerable<(string Job, string Type)> types = null)
    {
        string b = Bare(job); if (b == "") return null;
        var all = depts.SelectMany(d => d.Jobs).ToList();
        if (all.Find(j => Bare(j.Title) == b) is { } same) return same;
        if (all.Find(j => j.Now.Exists(m => Bare(m.Job) == b)) is { } held) return held;
        if (types != null) foreach (var (name, type) in types) if (type != "" && Bare(name) == b && all.Find(j => j.Type == type) is { } numbered) return numbered;
        var coaches = all.Find(j => Bare(j.Title) == "coach");
        if (coaches is { Kinds: { Length: > 0 } kinds }) return kinds.Any(k => Bare(k) + "coach" == b) ? coaches : null;
        string s = job.ToLowerInvariant();
        return s.Contains("coach") || s.Contains("assistant manager") || s.Contains("manager") && s.Any(char.IsDigit) ? coaches : null;
    }

    // An offer whose group isn't known stands under its own job, without places, in the department the word belongs to
    internal static StaffJob Place(StaffMan o, List<StaffDept> depts, IEnumerable<(string Job, string Type)> types = null)
    {
        var j = Group(o.Job, depts, types);
        if (j == null)
        {
            int at = OfferFigures.Department(o.Job, Array.Empty<(string, int)>());
            if (at >= depts.Count) at = 0;
            depts[at].Jobs.Add(j = new StaffJob { Name = o.Job == "" ? "Job not known" : o.Job });
        }
        j.Offers.Add(o);
        return j;
    }

    // Where they stood while the page is open (Replies); else those that need an answer first, those nothing comes of last
    internal static void Order(StaffOffersFacts f)
    {
        foreach (var j in f.Jobs) { var l = j.Offers.OrderBy(o => o.D.Place).ThenBy(o => o.Over).ThenByDescending(o => o.Answer).ToList(); j.Offers.Clear(); j.Offers.AddRange(l); }
        var m = f.Leaving.OrderBy(l => l.Man.D.Place).ThenBy(l => l.Man.Over).ThenByDescending(l => l.Man.Answer).ToList(); f.Leaving.Clear(); f.Leaving.AddRange(m);
        if (!f.Offers.Any(o => o.Key == f.Chosen)) f.Chosen = First(f)?.Key ?? "";
    }
    // Who is shown at the right before anyone is chosen: one that needs an answer, else of a job with too many, else the first
    internal static StaffMan First(StaffOffersFacts f) => f.Offers.FirstOrDefault(o => o.Answer) ?? f.Jobs.Where(j => j.Over > 0).SelectMany(j => j.Offers).FirstOrDefault(o => !o.Over) ?? f.Offers.FirstOrDefault(o => !o.Over) ?? f.Offers.FirstOrDefault();

    // What is left of the wages once all have signed: FM's own sum of the offers, else theirs one by one; "" where an amount or its period isn't known
    internal static string After(string left, string sum, IEnumerable<string> wages)
    {
        var (sym, have, unit) = ContractPlan.ParseMoney(left); double year = ContractPlan.PerYear(unit);
        if (double.IsNaN(have) || !(year > 0)) return "";
        double By(string s) { var (_, v, u) = ContractPlan.ParseMoney(s); double y = ContractPlan.PerYear(u); return double.IsNaN(v) || !(y > 0) ? double.NaN : Math.Abs(v) * y / year; }
        double all = By(sum); if (double.IsNaN(all) || all == 0) { all = 0; foreach (string s in wages) all += By(s); }
        return double.IsNaN(all) || all == 0 ? "" : RecruitRule.Money(have - all, sym ?? "");
    }

    // Where each offer stands: another, and a press may be meant for the one that stood there
    internal static string Rows(StaffOffersFacts f) => string.Join("|", f.Jobs.Select(j => j.Name + ":" + string.Join(",", j.Offers.Select(o => o.D.Id)))) + "|" + string.Join(",", f.Leaving.Select(l => l.Man.D.Id));

    // All that is drawn, as one text: read again and the same, nothing is drawn again
    internal static string Said(StaffOffersFacts f)
    {
        var s = new System.Text.StringBuilder(); void A(object x) => s.Append(x).Append('|');
        void Man(StaffMan m)
        {
            A(m.Key); A(m.P.Name); A(m.Job); A(m.Wage); A(m.Until); A(m.Age); A(m.Club.Name); A(m.Standing);
            if (m.D is { } d) { A(d.Id); A(d.Ref); A(d.Code); A(d.Status); A(d.Answer); A(d.Fee); A(d.CanAccept); A(d.CanStall); A(d.CanEnd); A(d.CanTalk); A(d.Reply); }
        }
        A(f.Read); A(f.Wages); A(f.After); A(f.Cost);
        foreach (var d in f.Depts) foreach (var j in d.Jobs) { A(j.Name); A(j.Count); A(j.Places); foreach (var m in j.Offers) Man(m); s.Append('/'); foreach (var m in j.Now) Man(m); s.Append('\n'); }
        foreach (var (m, j) in f.Leaving) { Man(m); A(j?.Name); }
        return s.ToString();
    }
}
