using System;
using System.Collections.Generic;
using System.Linq;
using SI.Bindable;
using SI.Core;

namespace Outlier;

// The pop-up of one of the staff on Responsibilities (StaffCardPlan; the owner 26 Dec, on 0.38: "design a staff outlier pop up. It not being available is fine"). FM's
// own card for them has no heading outside FM's staff tables ("Unknown Template"). What FM says of a person is asked when the mouse first comes to their icon and
// kept until the page is closed. Until it is known, and where FM knows nothing, nothing comes up. Nothing is written to FM. Log: "staffcard:"
internal static class StaffCard
{
    private const string Part = "staffcard";
    private const double Ms = 2.0; private const float Cap = 2f;
    private sealed class One { public ClubAsk Ask; public StaffFacts F = new(); public TypedValue Who, Job; public ClubAsk.Place Place; public readonly List<Role> Roles = new(); public int Step; public float From; public bool Known; public string Said, Has = "", Suits = ""; }
    private sealed class Role { public string Kind = ""; public ManagerPlan.Attr A = new(); public TypedValue Type; }
    private static readonly Dictionary<string, One> All = new();
    private static int _lines;
    private static void Say(string s) { if (_lines++ < 20) Out.Line($"{Part}: {s}"); }

    // The page is closed: what was asked is let go of
    internal static void Leave() { foreach (var o in All.Values) o.Ask?.End(); All.Clear(); }

    // FM has said all it has, and it is nothing
    internal static bool Bare(string no) => All.TryGetValue(no, out var o) && o.Known && !o.F.Any;

    // The card, or null while it isn't known (Pump then has the hint look again)
    internal static Bx Of(DutyPerson p, IEnumerable<DutyArea> areas, float now)
    {
        if (p.No == "" || p.You || p.P.Ref is not Il2CppSystem.Object who) return null;
        if (!All.TryGetValue(p.No, out var o)) All[p.No] = o = Asked(who, now); if (!o.Known || !o.F.Any) return null;
        var f = o.F; f.P = p.P; f.Job = p.Job; f.Count = p.Count; f.Areas = areas.Select(a => (a.Name, a.All.Count(d => d.Key == p.Key))).Where(a => a.Item2 > 0).ToList(); return StaffCardPlan.Card(f);
    }

    private static One Asked(Il2CppSystem.Object who, float now, bool elsewhere = false)
    {
        var o = new One { Who = Fm.AsTyped(who), From = now, Ask = new ClubAsk(Part) { Stays = true } }; var a = o.Ask; var f = o.F; var p = o.Who; At(o);
        void Text(string path, Action<string> into) => a.Text(p, path, into);
        Text("Age", s => f.Age = s); a.Ask(p, "DateOfBirth", v => f.Born = ManagerPlan.Date(TransferPlan.DateOf(ClubAsk.Str(v)))); a.Named(p, "Nation", f.Nation, 3); Text("Nation.ThreeLetterName", s => f.Code = s);
        Text("FullContract.Wage.DisplayValue", s => f.Wage = s); Text("FullContract.EndDateShortText", s => f.Until = s);
        // a figure: FM's own pages have the word for it from a table
        a.Num(p, "NonPlayerDisplayableReputation", n => { if (StaffCardPlan.Standing(n) is > 0 and var id) try { f.Reputation = Dump.Plain(Fm.Text(new SI.Translation.TranslationID { GameID = id }.GetTranslatedString() ?? "")); } catch { } });
        Text("CoachingBadges.CoachingQualificationBadgeString", s => f.Badge = s); Text("Personality", s => f.Personality = s); Text("MediaHandling", s => f.Media = s);
        if (elsewhere)
        {
            // the job they have, which on Staff offers isn't the one they are offered; without a contract the one that suits them, as on FM's card
            f.Whole = true; Text("ContextJob.JobString", s => o.Has = s); Text("PreferredJob.JobString", s => o.Suits = s);
            // the career isn't waited for where FM says nothing of it
            a.List(p, "StaffHistory", rows => { f.Career.Clear(); foreach (var r in rows) { var x = new StaffSpell(); f.Career.Add(x); a.Text(r, "Team.Name", s => x.Club = s); a.Text(r, "ContextJob.JobString", s => x.Job = s); a.Text(r, "DateYearsRange", s => x.Years = s); } }, false, most: StaffCardPlan.Spells);
        }
        Text("PreferredFormationString", s => f.Formation = s); Text("MostLikelyTacticalStyle", s => f.Style = s);
        a.List(p, "TendenciesTendsTo", rows => { f.Tends.Clear(); foreach (var r in rows) a.Text(r, "DisplayString", s => { if (s != "" && !f.Tends.Contains(s)) f.Tends.Add(s); }); }, most: 6);
        if (elsewhere) a.Named(p, "Club", f.Club, 1, false);          // not waited for: FM never answers for one without a club (0.48.1: the card came after 2 s)
        else if (ClubOurs.Club != null) a.Named(Fm.Rewrap(ClubOurs.Club), "", f.Club, 1);
        a.Ask(p, "JobType", v => { if (v.Get() != null) o.Job ??= Fm.Rewrap(v); });
        foreach (string kind in new[] { "Managerial", "Coaching", "Scouting", "Medical" }) a.List(p, $"StaffRoles.{kind}StaffRoles", rows =>
        {
            o.Roles.RemoveAll(r => r.Kind == kind);
            foreach (var row in rows) { var r = new Role { Kind = kind }; o.Roles.Add(r); a.Text(row, "JobString", s => r.A.Name = s); a.Num(row, "PropertyValue", n => r.A.Value = n); a.Ask(row, "JobType", v => { if (v.Get() != null) r.Type = Fm.Rewrap(v); }); }
        }, most: 14);
        return o;
    }

    // The same for one of the staff on another page: the card FM's own pages have since 0.48 (builder/staffpopup.py), drawn: every attribute at once,
    // and the career where the responsibilities would be. Theirs is the club FM says, which may be another's or none. key: a name for them that isn't one of Responsibilities'
    internal static Bx Of(string key, Named who, string job, float now)
    {
        if (key == "" || who.Ref is not Il2CppSystem.Object man) return null;
        if (!All.TryGetValue(key, out var o)) { All[key] = o = Asked(man, now, true); o.Said = job; }
        if (!o.Known || !o.F.Any) return null;
        var f = o.F; f.P = who; f.Job = o.Said; return StaffCardPlan.Card(f);
    }

    // FM gives a person's jobs and attributes where it finds the person and the job by name, as its own card gives them
    private static void At(One o) => o.Ask.At = o.Place = ClubAsk.PlaceOf(null, ClubOurs.Team, null, more: new[] { ("person", o.Who), ("club", o.Who), ("jobtype", o.Job), ("type", TypedValue.Create(-1)), ("milestoneid", TypedValue.Create(-1)) });

    // The attributes, asked with the job they have: FM marks the ones it needs
    private static void Attributes(One o, string job)
    {
        var f = o.F; var a = o.Ask; f.Jobs = o.Roles.Select(r => r.A).ToList(); int at = StaffCardPlan.Now(o.Roles.Select(r => r.A).ToList(), job); var role = at < 0 ? null : o.Roles[at];
        f.Kind = !f.Whole && role?.Kind is ("Scouting" or "Medical") ? role.Kind : "Coaching"; if (role?.Type != null) o.Job = role.Type; At(o);
        void Of(string path, List<ManagerPlan.Attr> into) => a.List(o.Who, path, rows =>
        {
            into.Clear(); foreach (var r in rows) { var x = new ManagerPlan.Attr(); into.Add(x); a.Text(r, "Name", s => x.Name = s); a.Num(r, "PropertyValue", n => x.Value = n); a.Text(r, "DisplayString", s => x.Text = s); a.Num(r, "AttributeHighlightCategory", n => x.Key = n == 2, false); }
        }, most: 14);
        if (f.Whole) { Of("AttributesScouting", f.Analysis); Of("AttributesMedical", f.Medical); }
        Of("Attributes" + f.Kind, f.Own); Of("AttributesCoachingMental", f.Mental); Of("AttributesCoachingKnowledge", f.Knowledge);
    }

    // Every beat of the page. True while something is on its way
    internal static bool Pump(Func<string, string> job, float now)
    {
        bool busy = false;
        foreach (var (no, o) in All)
        {
            if (o.Known) continue; busy = true; if (!o.Ask.Empty) { o.Ask.Pump(Idle.ForPage()); continue; } bool cap = now - o.From > Cap; if (!o.Ask.AllIn && !cap) continue;
            if (o.Step == 0 && o.F.Whole && (StaffCardPlan.Figure(o.F.Wage) || StaffCardPlan.Figure(o.F.Until) ? o.Has : o.Suits) is { Length: > 0 } has) o.Said = has;
            if (o.Step++ == 0) { Attributes(o, o.Said ?? job(no)); if (cap) o.From = now; continue; }
            var f = o.F; if (f.Code != "") f.Nation.Name = f.Code; foreach (var l in new[] { f.Own, f.Mental, f.Knowledge, f.Analysis, f.Medical }) l.RemoveAll(x => x.Name == ""); o.Known = true; string missing = o.Ask.AllIn ? "" : $"; not answered: {o.Ask.Missing}";
            Say($"known after {(now - o.From) * 1000:0} ms: {f.Kind} {f.Own.Count}, mental {f.Mental.Count}, knowledge {f.Knowledge.Count}, lit {f.Own.Concat(f.Mental).Concat(f.Knowledge).Count(x => x.Key)}, {f.Jobs.Count} jobs, {(f.Whole ? $"analysis and medical {f.Analysis.Count + f.Medical.Count}, career {f.Career.Count}, " : "")}reputation {(f.Reputation == "" ? "none" : "given")}{missing}");
            o.Ask.End(); Tip.Again();
        }
        return busy;
    }
}
