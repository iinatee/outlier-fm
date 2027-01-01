using System;
using System.Collections.Generic;
using System.Linq;
using SI.Bindable;
using SI.Core;

namespace Outlier;

// What Staff's pages say (CrewFacts), read from FM in parts, each there as soon as it is whole: who has which job and where a place is open (Base); how good everybody is, and how
// well their job suits them (People); what counts for each job (Marks); and the three departments of every club in the league (League), as the comparison on FM's own page is made
// (Staff.cs: each club's best three). Nothing is written to FM. CrewPages.cs says when. Log: "crew:".
internal static class CrewRead
{
    private const string Part = "crew";
    private static readonly string[] Groups = { "StaffCoachingSubGroup", "StaffRecruitmentSubGroup", "StaffMedicalSubGroup" };
    // FM's lists of the jobs somebody could have, by the department that has them
    private static readonly string[][] Kinds = { new[] { "Coaching", "Managerial" }, new[] { "Scouting", "Managerial", "Coaching" }, new[] { "Medical" } };

    internal static string KeyOf(TypedValue v) => ClubAsk.Record(v) is { Kind: >= 0 } n ? $"{n.Kind}/{n.No}" : "";
    private static ClubAsk.Place Names() => ClubAsk.PlaceOf(ClubOurs.Club, ClubOurs.Team, null, true, null, ("isplayerrecruitment", TypedValue.Create(false)));
    private static bool Word(string s) => s != "" && !s.All(c => char.IsDigit(c) || c is '-' or '.');

    // ---- who is there ----------------------------------------------------------------------------------------------------------------------------------------

    internal sealed class Base
    {
        internal readonly ClubAsk A = new(Part) { Stays = true }; internal readonly CrewFacts F = new(); internal readonly float From;
        private readonly HashSet<int> _depts = new();
        internal bool Whole => _depts.Count == Groups.Length && F.Depts.All(d => d.Jobs.Count > 0 && d.Jobs.All(j => j.Name != "" && j.Limit != int.MinValue && j.Now.All(m => m.P.Is && m.Job != "")));
        internal bool Some => F.Jobs.Any(j => j.Name != "" && j.Now.Any(m => m.P.Is));

        internal Base(float now)
        {
            From = now; var a = A; a.At = Names(); var team = ClubOurs.Team; var club = ClubOurs.Club; var you = ClubOurs.Human; var f = F; f.Team = team.Get(); f.ClubRef = club.Get();
            for (int i = 0; i < Groups.Length; i++)
            {
                int at = i; var d = new CrewDept { Name = Crew.Depts[i] }; f.Depts.Add(d); string g = Groups[i];
                a.Ask(team, g, v => d.Tag = v.Get()); a.Text(team, g + ".StaffSubGroupCountFeedbackString", s => d.Board = s, false);
                a.List(team, g + ".StaffSubGroupJobsData", rows => { if (!_depts.Add(at)) return; foreach (var row in rows) Job(d, at, row); }, most: 30);
            }
            a.Num(you, "HumanShortlistsCount", n => f.Lists = n, false); a.Num(you, "HumanShortlistPersonCount", n => f.Listed = n, false);
            string[] loads = { "VeryHeavy", "Heavy", "Average", "Light" }; for (int i = 0; i < 4; i++) { int k = i; a.Num(team, $"TeamTraining.CoachAssignments.CoachWorkload{loads[i]}Count", n => f.Load[k] = n, false); }
            a.Num(team, "TeamSettingsEditSession.ResponsibilitiesAssignedToHumanCount", n => f.Mine = n, false); a.Num(team, "TeamSettingsEditSession.ResponsibilitiesAssignedToStaffCount", n => f.Theirs = n, false);
            const string advice = "TeamSettingsEditSession.AdviceAndReports."; a.Text(club, advice + "PlayerTargetUpdateFrequency.DisplayValue", s => f.Targets = s, false); a.Text(club, advice + "StaffMeetingFrequency.DisplayValue", s => f.Meetings = s, false); a.Text(club, advice + "AnalystReportFrequency.DisplayValue", s => f.Reports = s, false);
            const string moves = "TransferActivity.TransferOffersStaffCount"; a.Num(club, moves + "All", n => f.Pending = n, false); a.Num(club, moves + "In", n => f.In = n, false); a.Num(club, moves + "Out", n => f.Out = n, false);
        }

        private void Job(CrewDept d, int dept, TypedValue row)
        {
            var a = A; var j = new CrewJob(); d.Jobs.Add(j); bool listed = false; a.Text(row, "JobString", s => j.Name = s); a.Num(row, "Count", n => j.Count = (int)n); a.Num(row, "MaxValue", n => j.Limit = (int)n);
            a.List(row, "PersonList", rows =>
            {
                if (listed) return; listed = true;
                foreach (var p in rows)
                {
                    if (p.Get() == null) continue;                          // an empty place
                    var m = new CrewMan { Key = KeyOf(p), Tag = p.Get(), Dept = dept, In = j, You = ClubOurs.IsYou(p) }; j.Now.Add(m); a.Named(p, "", m.P); a.Text(p, "Name", s => { if (s != "") Out.AddPrivate(new[] { s }); }, false);
                    a.Text(p, "JobString", s => m.Job = s); a.Text(p, "ContextJobTeamTypeString", s => m.Team = Word(s) ? s : "", false); a.Text(p, "Age", s => m.Age = s, false); a.Text(p, "Nation.Name", s => m.Nation = s, false);
                    a.Text(p, "FullContract.Wage.DisplayValue", s => m.Wage = s, false); a.Text(p, "FullContract.EndDateShortText", s => m.Until = s, false); a.Text(p, "ContextTeamContract.ContractStatusWithType", s => m.Type = Word(s) ? s : "", false);
                }
            }, most: 80);
        }

        // Without FM's rows for nobody; what is known of them from the last time stays until it is read again
        internal void Take(CrewFacts was)
        {
            foreach (var d in F.Depts) { d.Jobs.RemoveAll(j => j.Name == ""); foreach (var j in d.Jobs) { j.Now.RemoveAll(m => !m.P.Is); foreach (var m in j.Now) { if (m.Key == "") m.Key = m.P.Name; if (m.Job == "") m.Job = j.Title; } } }
            F.Read = true; if (was == null) return; for (int i = 0; i < 3; i++) F.League[i] = was.League[i]; foreach (var (k, v) in was.Needs) F.Needs[k] = v; F.Range = was.Range;
            var old = new Dictionary<string, CrewMan>(); foreach (var m in was.Men) old[m.Key] = m;
            foreach (var m in F.Men) if (old.TryGetValue(m.Key, out var o)) { Array.Copy(o.V, m.V, m.V.Length); m.Answers = o.Answers; if (o.Job == m.Job) m.Fit = o.Fit; }
        }
    }

    // ---- how good they are -----------------------------------------------------------------------------------------------------------------------------------

    // FM gives a person's jobs where it finds the person by name, as its own card gives them (StaffCard)
    private static ClubAsk.Place Near(TypedValue who, TypedValue job = null) => ClubAsk.PlaceOf(null, ClubOurs.Team, null, more: new[] { ("person", who), ("club", who), ("jobtype", job), ("type", TypedValue.Create(-1)), ("milestoneid", TypedValue.Create(-1)) });

    internal sealed class People
    {
        internal readonly ClubAsk A = new(Part) { Stays = true }; internal readonly float From; internal readonly int Count; internal readonly Dictionary<string, (TypedValue Who, TypedValue Type)> Types = new();     // for each job somebody who has it, and FM's own record of it
        private readonly List<CrewMan> _men = new(); internal void Take() { foreach (var m in _men) m.Answers = Math.Max(1, m.Answers); }      // asked, and nothing said: they have none
        internal double Low = double.NaN, High = double.NaN;                // of FM's figures for how a job suits

        internal People(float now, IEnumerable<CrewMan> men)
        {
            From = now; var a = A;
            foreach (var m in men)
            {
                if (m.Tag is not Il2CppSystem.Object o || Fm.AsTyped(o) is not { } who) continue; Count++; _men.Add(m);
                for (int i = 0; i < Crew.All.Length; i++) { int k = i; bool came = false; a.Num(who, Crew.All[i].Prop, n => { m.V[k] = n; if (!came) { came = true; m.Answers++; } }); }
                // the figure for the job they have, or the best of those FM calls the same
                var near = Near(who); bool found = false;
                foreach (string kind in Kinds[m.Dept]) a.List(who, $"StaffRoles.{kind}StaffRoles", rows =>
                {
                    foreach (var row in rows) a.Text(row, "JobString", s =>
                    {
                        if (found || !s.Equals(m.Job, StringComparison.OrdinalIgnoreCase)) return; found = true;
                        a.Num(row, "PropertyValue", n => { if (double.IsNaN(Low) || n < Low) Low = n; if (double.IsNaN(High) || n > High) High = n; m.Fit = n > 0 ? ManagerPlan.Ring(n) : 0; }, at: near);
                        a.Ask(row, "JobType", v => { if (v.Get() != null && !Types.ContainsKey(m.Job)) Types[m.Job] = (who, Fm.Rewrap(v)); }, at: near);
                    }, at: near);
                }, at: near, most: 16);
            }
        }
    }

    // FM marks the attributes that count for the job it finds by name beside the ask
    internal sealed class Marks
    {
        internal readonly ClubAsk A = new(Part) { Stays = true }; internal readonly float From; internal readonly Dictionary<string, Dictionary<string, double>> Told = new();
        internal Marks(float now, Dictionary<string, (TypedValue Who, TypedValue Type)> jobs, IEnumerable<string> known)
        {
            From = now; var a = A; var had = known.ToHashSet();
            foreach (var (job, (who, type)) in jobs)
            {
                if (had.Contains(job)) continue; var near = Near(who, type); var told = Told[job] = new();
                foreach (string path in new[] { "AttributesScouting", "AttributesMedical", "AttributesCoaching", "AttributesCoachingMental", "AttributesCoachingKnowledge" }) a.List(who, path, rows =>
                {
                    foreach (var row in rows) { string name = ""; double mark = double.NaN; void Both() { if (name != "" && !double.IsNaN(mark)) told[name] = mark; } a.Text(row, "Name", s => { name = s; Both(); }, at: near); a.Num(row, "AttributeHighlightCategory", n => { mark = n; Both(); }, at: near); }
                }, at: near, most: 14);
            }
        }
        // the names FM used that none of ours is, for the log
        internal List<string> Into(Dictionary<string, HashSet<int>> needs)
        {
            var strange = new HashSet<string>(); foreach (var (job, told) in Told) if (told.Count > 0) { var s = needs[job] = new(); foreach (var (name, mark) in told) { int a = Crew.Named(name); if (a < 0) strange.Add(name); else if (mark == 2) s.Add(a); } } return strange.ToList();
        }
    }

    // ---- the league ------------------------------------------------------------------------------------------------------------------------------------------

    internal sealed class League
    {
        internal readonly ClubAsk A = new(Part) { Stays = true }; internal readonly int Dept; internal readonly float From; internal int Staff;
        private readonly List<(CrewClub Club, List<double[]> People)> _all = new(); private bool _clubs;
        internal League(float now, int dept)
        {
            From = now; Dept = dept; var a = A; a.At = Names(); string[] props = Crew.Areas[dept].Select(i => Crew.All[i].Prop).ToArray();
            a.List(ClubOurs.Team, "Division.TeamList", teams =>
            {
                if (_clubs) return; _clubs = true;
                foreach (var team in teams)
                {
                    var c = new CrewClub { Own = ClubOurs.IsTeam(team) || ClubAsk.Record(team) is { Kind: >= 0 } n && n == ClubAsk.Record(ClubOurs.Team) }; var people = new List<double[]>(); _all.Add((c, people)); a.Named(team, "", c.P); bool listed = false;
                    a.List(team, Groups[dept] + ".StaffSubGroupPersonList", men =>
                    {
                        if (listed) return; listed = true;
                        foreach (var man in men) { if (man.Get() == null) continue; Staff++; var v = Enumerable.Repeat(double.NaN, props.Length).ToArray(); people.Add(v); for (int i = 0; i < props.Length; i++) { int k = i; a.Num(man, props[i], n => v[k] = n); } }
                    }, most: 120);
                }
            }, most: 40);
        }
        internal CrewLeague Take()
        {
            var g = new CrewLeague();
            foreach (var (c, people) in _all) { if (!c.P.Is) continue; c.Fig = Enumerable.Range(0, Crew.Areas[Dept].Length).Select(i => CrewRule.Best3(people.Select(p => p[i]))).ToArray(); g.Clubs.Add(c); } return g;
        }
    }

    // What tells that something has moved
    internal static ClubAsk Watch(Action moved)
    {
        var w = new ClubAsk(Part + " watch") { Stays = true, At = Names() };
        void Of(TypedValue from, string path) { string was = null; w.Ask(from, path, v => { string s = v.AsString() ?? ""; if (was != null && was != s) moved(); was = s; }, false); }
        foreach (string g in Groups) { Of(ClubOurs.Team, g + ".Count"); Of(ClubOurs.Team, g + ".MaxValue"); }
        Of(ClubOurs.Human, "HumanShortlistPersonCount"); Of(ClubOurs.Club, "TransferActivity.TransferOffersStaffCountAll"); Of(ClubOurs.Team, "TeamSettingsEditSession.ResponsibilitiesAssignedToHumanCount");
        foreach (string s in new[] { "PlayerTargetUpdateFrequency", "StaffMeetingFrequency", "AnalystReportFrequency" }) Of(ClubOurs.Club, $"TeamSettingsEditSession.AdviceAndReports.{s}.DisplayValue");
        return w;
    }
}
