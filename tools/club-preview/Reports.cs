using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// Teams to try the opposition report with (also in Outlier.Tests): the one in the owner's own shot, one FM says little of, one with everything
// longer than any likely, one that is not the next opponent, and the page before FM has answered.
internal static class Reports
{
    internal static IEnumerable<(string, Bx)> Pages(float w = 2061, float h = 733)
    {
        foreach (var (n, f) in new[] { ("big", Big()), ("small", new ReportFacts { Settled = true, Team = W("Dongen"), Us = W("Roda JC Kerkrade") }), ("long", Long()), ("other", Other()), ("five", Five()), ("new", new ReportFacts()) })
            yield return ("report-" + n, ReportPlan.Build(f, w, h));
    }

    private const int GK = 1, DR = 4, DL = 8, DC = 16, WBR = 32, WBL = 64, DM = 128, MR = 256, ML = 512, MC = 1024, AMR = 2048, AML = 4096, AMC = 8192, ST = 16384, L = 1 << 20, R = 1 << 21;
    private static Named W(string name, string pic = "") => new() { Name = name, Raw = name, Ref = pic };
    private static Game G(string day, string opp, string pic, bool home, string score, string time = "") => new() { Day = day, Opp = W(opp, pic), Home = home, Score = score, Time = time, Over = score != "", Comp = W("Eredivisie"), Ground = home ? "Euroborg" : "", Result = ClubRead.Result(score) };
    private static Likely P(string name, string shown, string pic, int pos, bool key, params string[] said) => new() { P = W(name, pic), Shown = shown, Pos = pos, Key = key, Said = said, Tip = new() { ("Expected at", Spots.Name(pos)) } };
    private static OppPlan.Shape S(string name, float min, float ccc) => new() { Name = name, Min = min, Ccc = ccc, Starts = 1 };
    private static Spoke K(string label, double v, double mean, double lo, double hi, bool less = false) => new() { Label = label, Value = v, Mean = mean, Median = mean, Low = lo, High = hi, Less = less, At = Shape(v, mean, lo, hi, less) };
    // as if the quarters lay half-way: only for the drawing
    internal static float Shape(double v, double mid, double lo, double hi, bool less) { double t = v < mid ? 0.5 * (v - lo) / (mid - lo) : 0.5 + 0.5 * (v - mid) / (hi - mid); return (float)(less ? 1 - t : t); }

    internal static ReportFacts Big()
    {
        var f = new ReportFacts
        {
            Settled = true, Next = true, Team = W("FC Groningen"), Us = W("Roda JC Kerkrade"), Days = "In 3 days", Threat = "A close contest between two very evenly matched teams",
            Home = new Kit { Back = 0xF2F4F6, Fore = 0x1E8C4A }, Away = new Kit { Back = 0x1E8C4A, Fore = 0xF2F4F6 }, Meeting = new Game { Day = "1/5/2033", Score = "2 - 1", Result = 1 },
            Boss = W("Rick Kruys", "manager"), Nation = "Netherlands", Won = "40%", Managed = "254", Fame = DealRule.Stars.Halves(5, 5), Mentality = "Cautious", Pressing = "More often", Marking = "Mixed", Shape = "4-4-2 Diamond Narrow", AllNews = true,
            Summary = "FC Groningen are performing above average statistically. FC Groningen: Takes a high number of shots per 90 minutes compared to average. Has a higher xG conceded per 90 minutes than average.",
        };
        f.Games.AddRange(new[] {
            G("20/8/2033", "RKC Waalwijk", "", true, "1 - 0"), G("27/8/2033", "sc Heerenveen", "", false, "1 - 2"), G("4/9/2033", "Willem II", "fx0", true, "2 - 0"), G("11/9/2033", "PSV Eindhoven", "fx1", true, "2 - 0"), G("18/9/2033", "ADO Den Haag", "fx2", false, "1 - 2"),
            G("9/10/2033", "Roda JC Kerkrade", "fx3", true, "", "16:45"), G("14/10/2033", "Cambuur", "fx4", false, "", "20:00"), G("23/10/2033", "FC Utrecht", "fx5", false, "", "14:30"), G("26/10/2033", "Dongen", "fx6", false, "", "19:30"),
            G("30/10/2033", "NAC", "fx7", true, "", "14:30"), G("6/11/2033", "Go Ahead Eagles", "fx8", false, "", "14:30"), G("20/11/2033", "Feyenoord", "", true, "", "14:30"), G("27/11/2033", "AZ", "", false, "", "16:45") });
        foreach (var s in new[] { "Nahuel L\u00f3pez out (foot stress fracture)", "Elmo van de Beld doubtful (partially torn groin)" }) f.Absent.Add(ReportPlan.Read(s, ""));
        f.Men.AddRange(new[] {
            P("Danil Santander", "Santander", "Santander", GK, false, OppPlan.BestSaid("CS", "Clean sheets", 72)), P("Ivan Strika", "Strika", "Strika", DL, false, OppPlan.LeadSaid("Hdr%", "Header %")),
            P("Sem van der Laan", "Van der Laan", "Van der Laan", DC | L, false, OppPlan.LeadSaid("Int", "Interceptions")), P("Jan Blokzijl", "Blokzijl", "Blokzijl", DC | R, false, OppPlan.BestSaid("Prog", "Prog. passes", 92)),
            P("Luis Castillo", "Castillo", "Castillo", DR, false, OppPlan.BestSaid("Hdr", "Headers won", 94)), P("Aziz Aankour", "Aankour", "Aankour", DM, false, OppPlan.BestSaid("Prog", "Prog. passes", 96)),
            P("Thiago", "Thiago", "Thiago", MC | L, false, OppPlan.LeadSaid("Prog", "Prog. passes")), P("Chidera Onuoha", "Onuoha", "Onuoha", MC | R, true, OppPlan.KeySaid(new[] { (OppPlan.Lead.Rating, 7.23) })),
            P("Tim Koster", "Koster", "Koster", AMC, true, OppPlan.KeySaid(new[] { (OppPlan.Lead.Assists, 3.0) })), P("Timur Norchayev", "Norchayev", "Norchayev", ST | L, false, OppPlan.BestSaid("Press", "Pressures", 87)),
            P("Leo Svanb\u00e4ck", "Svanb\u00e4ck", "Svanback", ST | R, true, OppPlan.KeySaid(new[] { (OppPlan.Lead.Goals, 5.0) })) });
        f.With = OppPlan.Order(new[] { S("4-4-2 Diamond Narrow", 756, 12.3f), S("4-2-3-1 DM AM Wide", 91, 1.06f), S("5-2-1-2 DM AM", 90, 0) });
        f.Without = OppPlan.Order(new[] { S("4-4-2 2DM", 700, 15.5f), S("4-4-2 Diamond Narrow", 98, 1), S("4-2-3-1 DM AM Wide", 91, 0.52f) });
        f.Wheel.AddRange(new[] { K("Pass %", 86.5, 86.8, 72, 92), K("Tackles won %", 76.3, 74, 66, 81), K("Goals", 1.3, 1.3, 0.5, 2), K("xG, no pens", 1.6, 1.3, 0.6, 1.9), K("Conceded", 1.6, 1.5, 0.7, 2.5, true), K("xG against", 1.7, 1.4, 0.8, 2, true), K("Shots", 14.4, 12, 8, 15.5), K("On target %", 53.5, 48, 30, 65) });
        int at = 0; foreach (var q in f.Wheel) { q.League = true; q.Of = 18; q.Rank = 2 + at++ * 2; }      // on the league's own scale (ClubScale)
        f.Stories.AddRange(new[] { new Story { Title = "L\u00f3pez injury blow for FC Groningen", Age = "19h ago", Opens = true }, new Story { Title = "FC Groningen's Svanb\u00e4ck claims September Player of the Month", Age = "5d ago", Opens = true }, new Story { Title = "Kruys wary of Roda JC Kerkrade", Age = "6d ago" } });
        return f;
    }

    // everything there is, longer than any likely
    private static ReportFacts Long()
    {
        var f = Big();
        const string club = "Borussia Verein f\u00fcr Leibes\u00fcbungen M\u00f6nchengladbach";
        f.Team = W(club); f.Us = W("Wolverhampton Wanderers"); f.Days = "In 113 days"; f.Meeting.Score = "10 - 11"; f.Meeting.Result = -1; f.Meeting.Day = "28/12/2033";
        f.Threat = "They are considerably stronger than your side and are strong favourites to win the match, though they have struggled away from home";
        f.Boss = W("Maximilian-Alexander von Schwarzenberg", "manager"); f.Nation = "Bosnia and Herzegovina"; f.Managed = "1,254"; f.Won = "100%"; f.Mentality = "Extremely Defensive"; f.Pressing = "Much more often"; f.Marking = "Man-oriented zonal";
        f.Shape = "4-2-3-1 DM AM Wide Asymmetric (R)"; f.Fame = default;
        for (int i = 0; i < f.Games.Count; i++) { var g = f.Games[i]; g.Opp = W(i == 5 ? "Wolverhampton Wanderers" : club, ""); g.Comp = W("UEFA Europa Conference League Qualifying"); g.Ground = "Stadion im BORUSSIA-PARK M\u00f6nchengladbach"; if (g.Over) g.Score = "10 - 10"; if (i == 5) g.Day = "28/12/2033"; }
        f.Absent.Clear();
        foreach (var s in new[] { "Maximilian Schwarzenbergerstein out (damaged posterior cruciate ligaments)", "Jan-Christoph Bartholom\u00e4us doubtful (partially torn groin)", "7 Players Suspended", "Khvicha Kvaratskhelia suspended", "Elmo van de Beld doubtful (sprained ankle)", "Nahuel L\u00f3pez out (broken leg)" }) f.Absent.Add(ReportPlan.Read(s, "A, B, C"));
        string[] names = { "Papastathopoulos", "Schwarzenberger", "Oxlade-Chamberlain", "Alexander-Arnold", "Kvaratskhelia", "Van der Heijden", "Blaszczykowski", "Aubameyang", "Bartholom\u00e4us", "Lewandowska", "Calvert-Lewin" };
        for (int i = 0; i < 11; i++) { f.Men[i].Shown = names[i]; f.Men[i].Hurt = i % 3 == 0; if (!f.Men[i].Key) f.Men[i].Said = i % 2 == 0 ? OppPlan.LeadSaid("Prog", "Prog. passes") : OppPlan.BestSaid("Int", "Interceptions", 97); else f.Men[i].Said = OppPlan.KeySaid(new[] { (OppPlan.Lead.Goals, 15.0), (OppPlan.Lead.Assists, 13.0), (OppPlan.Lead.Rating, 7.53) }); }
        foreach (var l in new[] { f.With, f.Without }) foreach (var s in l) s.Name = "4-2-3-1 DM AM Wide Asymmetric (R)";
        f.Wheel[6].Value = 114.4; f.Wheel[1].Label = "Possession won"; f.Wheel[3].Label = "Shots on target";
        f.Summary = $"{club} are performing much better than average statistically. {club}: Takes an extremely high number of shots per 90 minutes compared to average. Has a much higher xG conceded per 90 minutes than average. Wins a very high percentage of tackles compared to average. Completes a low number of passes per 90 minutes compared to average.";
        for (int i = 0; i < 3; i++) f.Stories[i].Title = $"{club} confirm the signing of Maximilian Schwarzenbergerstein from Wolverhampton Wanderers for a club record fee";
        return f;
    }

    private static ReportFacts Other()
    {
        var f = Big();
        f.Next = false; f.Days = ""; f.Us = W("Feyenoord Rotterdam"); f.Absent.RemoveAt(1); f.Threat = ""; f.Wheel.Clear(); f.Stories.RemoveRange(1, 2); f.AllNews = false; f.With.RemoveRange(1, 2);
        foreach (var m in f.Men) m.Said = Array.Empty<string>();
        return f;
    }

    // a back five and a front three
    private static ReportFacts Five()
    {
        var f = Big();
        int[] at = { GK, WBL, DC | L, DC, DC | R, WBR, MC | L, MC | R, AML, AMR, ST };
        for (int i = 0; i < 11; i++) f.Men[i].Pos = at[i];
        f.Shape = "5-2-3 WB Wide";
        return f;
    }
}
