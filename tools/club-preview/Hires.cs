using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// Staff offers as the page has them, for clubs made up here (StaffOffersPlan): some out with too many, none at all, more than fit, and before FM has answered.
internal static class Hires
{
    internal const string Coaches = "Coaches (General, Goalkeeping, Fitness)";      // as FM writes it (0.48.1)
    private static int _no;
    private static StaffMan One(string name, string job, string wage, string until = "")
    {
        string id = "9/" + ++_no; return new StaffMan { P = new Named { Name = name, Raw = name, Ref = "staff" }, Key = id, Tag = "x", Job = job, Wage = wage, Until = until };
    }
    internal static StaffMan Offer(string name, string job, string wage, string age = "44", string standing = "National", int code = 8, bool answer = false, string status = "In contract talks", string club = "")
    {
        var m = One(name, job, wage); m.Age = age; m.Standing = standing; m.Club = new Named(club) { Kind = 1, Ref = club == "" ? null : "club" };
        m.D = new Dealing { In = true, Id = "" + _no, Ref = "40/" + _no, Tag = "x", Code = code, Answer = answer, Status = status, Fee = "\u00a30", CanTalk = true, CanEnd = true };
        return m;
    }
    internal static StaffJob Job(string name, int staff, int places, params StaffMan[] offers)
    {
        var j = new StaffJob { Name = name, Type = name, Count = staff, Limit = places, Places = places }; j.Offers.AddRange(offers);
        string[] first = { "Tomas", "Erik", "Marta", "Luis", "Anders", "Pavel", "Ines", "Jonas" }, last = { "Verhoeven", "Lindqvist", "Okafor", "Marchetti", "Dufresne", "Kowalczyk", "Baines" };
        string[] coaches = { "Assistant Manager", "Coach", "Coach", "Goalkeeping Coach", "Fitness Coach", "Under 21s Manager", "Coach" };
        for (int i = 0; i < staff; i++) j.Now.Add(One($"{first[(i + _no) % 8]} {last[i % 7]}", name == Coaches ? coaches[i % 7] : name, $"\u00a3{12 - i * 0.5}K p/w", "June " + (2027 + i % 3)));
        return j;
    }

    // leaving: other clubs' offers for our staff; many: more offers than a department has room for
    internal static StaffOffersFacts Facts(int leaving = 0, bool none = false, bool many = false)
    {
        _no = 0; var f = new StaffOffersFacts { Read = true, Wages = "\u00a3125K p/w", Cost = "\u00a30", ClubRef = "x" };
        StaffMan[] O(params StaffMan[] o) => none ? System.Array.Empty<StaffMan>() : o;
        StaffDept D(string name, params StaffJob[] jobs) { var d = new StaffDept { Name = name }; d.Jobs.AddRange(jobs); f.Depts.Add(d); return d; }
        var coaches = Job(Coaches, 14, 15, O(Offer("Mateo Villacorta", "Assistant Manager", "\u00a315K p/w", "47", "Regional"), Offer("Dries Holm", "Coach", "\u00a36K p/w", "37")));
        if (many) for (int i = 0; i < 7; i++) coaches.Offers.Add(Offer(i == 2 ? "Aleksander Christodoulopoulos" : "Coach Number" + (char)('A' + i), i % 2 == 0 ? "Goalkeeping Coach" : "Coach", "\u00a34.25K p/w", code: i == 6 ? 13 : 8, status: i == 6 ? "Contract rejected" : "In contract talks", answer: i == 3));
        D("Coaching", Job("Manager", 1, 1), Job("Head of Youth Development", 1, 1), coaches, Job("Set Piece Coach", 0, 1), Job("Head Performance Analyst", 1, 1), Job("Performance Analyst", 2, 4, O(Offer("Colm Ardery", "Performance Analyst", "\u00a32.5K p/w", "41", club: "Kirkford Town"))));
        D("Recruitment", Job("Director of Football", 1, 1), Job("Chief Scout", 0, 1, O(Offer("Rui Valadares", "Chief Scout", "\u00a34.5K p/w"))), Job("Technical Director", 1, 1), Job("Scout", 11, 12), Job("Recruitment Analyst", 3, 3), Job("Loan Manager", 1, 1));
        D("Medical", Job("Head Physio", 1, 1), Job("Chief Doctor", 1, 1), Job("Head of Sports Science", 1, 1), Job("Physio", 3, 4, O(Offer("Benno Ostermann", "Physio", "\u00a33.5K p/w", "39"))), Job("Doctor", 1, 1), Job("Sports Scientist", 3, 3));
        // one whose job is none of FM's groups
        if (many) f.Depts[1].Jobs.Add(new StaffJob { Name = "Under 18s Coach", Offers = { Offer("Ada Fenwick", "Under 18s Coach", "\u00a33K p/w") } });
        for (int i = 0; i < leaving; i++)
        {
            var j = i % 2 == 0 ? f.Depts[1].Jobs[3] : f.Depts[0].Jobs[5]; var m = j.Now[i % j.Now.Count];
            var l = new StaffMan { P = m.P, Key = m.Key, Tag = "x", Job = m.Job }; bool ask = i % 2 == 0;
            l.D = new Dealing { Id = "l" + i, Ref = "41/" + i, Tag = "x", Code = ask ? 1 : 8, Answer = ask, Status = ask ? "Awaiting your response" : "In contract talks", Fee = "\u00a375K", CanAccept = ask, CanEnd = ask, CanTalk = ask, Club = new Named("Kirkford Town") { Kind = 1, Ref = "club" } };
            f.Leaving.Add((l, j));
        }
        f.After = StaffOffersRule.After(f.Wages, "", f.Offers.Where(o => !o.Over).Select(o => o.Wage)); StaffOffersRule.Order(f);
        return f;
    }

    // the longest job there is, of the chosen one and of who has it now
    internal static StaffOffersFacts LongJob()
    {
        const string job = "Head of Youth Development"; var f = Facts();
        var j = Job(job, 1, 1, Offer("Gert Aandewiel", job, "\u00a32.2K p/w", standing: "Obscure")); f.Depts[0].Jobs.Insert(1, j); f.Chosen = j.Offers[0].Key; return f;
    }

    internal static IEnumerable<(string, Bx)> Pages() => Pages(2061, 889);
    internal static IEnumerable<(string, Bx)> Pages(float w, float h)
    {
        yield return ("hires-out", StaffOffersPlan.Build(Facts(), null, w, h));
        yield return ("hires-long-job", StaffOffersPlan.Build(LongJob(), null, w, h));
        yield return ("hires-leaving", StaffOffersPlan.Build(Facts(2), null, w, h));
        yield return ("hires-many", StaffOffersPlan.Build(Facts(5, many: true), null, w, h));
        yield return ("hires-none", StaffOffersPlan.Build(Facts(none: true), null, w, h));
        yield return ("hires-reading", StaffOffersPlan.Build(new StaffOffersFacts { ClubRef = "x" }, null, w, h));
    }
}
