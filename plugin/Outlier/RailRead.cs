using System;
using System.Collections.Generic;
using SI.Core;
using SI.Translation;
using UnityEngine;

namespace Outlier;

// 0.14: the facts in the page list's tooltips (RailCards.cs), read from FM before the mouse gets there, so that a tooltip is whole when
// it appears. What other parts have read already is taken from them (the menus' figures, the recruitment pages, your club's page);
// the rest is asked here: about fifty single figures, a few a frame in quiet moments (Calm, Idle).
//  * What changes while you are at it (tasks, answers you owe, the tactic, the shortlist) stays asked for, so FM keeps it as it is.
//  * The rest FM works out for the asking (where you stand in each competition, the season's forecast): let go once it is in, and
//    asked again after a Continue, or when it is two minutes old and you have moved on to another page.
//  * 0.19 (Nathan 23 Dec 19:49: "Sidebar is slow to update."): what is new shows as soon as nothing more has come for Still. Until then it
//    waited 4 s and 4 s more for the few answers FM never gives (no such rule, no more competitions, no unread message).
// How FM names them, and what each needs beside it: tools/fm-names. Read only.
internal static class RailRead
{
    private const float Old = 120f, Still = 0.4f, Frame = 0.034f, Let = 8f;
    private const string Status = "TeamsProgressInComp.DisplayValue", Grades = "TeamConfidence.";

    private sealed class Reading
    {
        public readonly RailFacts F = new();
        public ClubAsk Kept, Once;                      // Kept: stays asked for
        public readonly List<ClubAsk> Lists = new();    // what the rows of a list that is kept say: asked again when FM gives another
        public readonly Queue<Action> Groups = new();
        public TypedValue Team;                         // whose they are
        public float From, DoneAt = -1f, Slowest, Quiet;
        public int Got = -1;
        public bool AllIn => Kept.AllIn && Once.AllIn;
        public string SlowOf = "", Group = "";
        public void End() { Kept.End(); Once.End(); foreach (var l in Lists) l.End(); Lists.Clear(); Groups.Clear(); }
    }

    private static Reading _own, _next;
    private static RailFacts _none = new();                      // before the first reading
    private static bool _stale, _moved, _let;                    // _let: what FM works out for the asking is no longer asked for
    private static float _nextAt, _whoAt;
    private static int _voids, _notes, _told;

    private static void Note(string s) { if (_notes++ < 12) Out.Line("railread: " + s); }

    internal static void NewSave() { _mail?.End(); _mail = null; _mailAt = -1; _newest = ""; _own?.End(); _next?.End(); _own = _next = null; _none = new(); _stale = _moved = false; _voids = 0; _nextAt = Time.realtimeSinceStartup + 2f; }
    internal static void Stale() { _stale = true; _voids = 0; }
    internal static void Moved() => _moved = true;

    // All that is known now
    internal static RailFacts Now()
    {
        var f = _own?.F ?? _next?.F ?? _none;
        f.Take(Menus.Ours); f.Take(RecruitPages.Ours); f.Take(ClubPage.Ours);
        f.Newest = _newest;
        return f;
    }

    // 0.19.1: the newest unread message, asked for again with every reading and whenever there is one more or fewer (Mail.cs). The ask before it
    // is let go first, a few frames ahead: FM works it out anew only then.
    private static ClubAsk _mail;
    private static int _mailAt = -1;
    private static string _newest = "";
    internal static void Mailed() { _mail?.End(); _mail = null; _mailAt = Beat.Count + 3; }
    private static void Newest()
    {
        if (_mailAt < 0 || Beat.Count < _mailAt || _own == null || ClubOurs.Human == null) return;
        _mailAt = -1;
        _mail = new ClubAsk("rail") { At = _own.Kept.At, Stays = true };
        _mail.Words(ClubOurs.Human, "HumanPortalNewestUnreadMessage.NewsTitleString", s => { if (_newest == s) return; _newest = s; Tip.Again(); }, false);
        _mail.Pump(0);
    }

    internal static void Tick(float now)
    {
        Newest();
        if (_next == null)
        {
            if (_own != null && now >= _whoAt) { _whoAt = now + 2f; if (ClubAsk.Differ(ClubOurs.Team, _own.Team)) _stale = true; }      // another job
            if (!_let && _own != null && now - _own.DoneAt > Let) { _own.Once.End(); _let = true; }
            if (now < _nextAt || _own != null && !_stale && !(_moved && now - _own.From > Old)) return;
            // after a Continue the club as it is known will do: whether it is another now is found out with the club's page (5 s later)
            if (_own != null && _stale && ClubOurs.Club != null ? ProcTime.Up || MatchMode.Live || !Calm.MayRead("rail") : !ClubOurs.Ready(now, "rail")) return;
            if (ClubOurs.Team == null || ClubOurs.Human == null) return;
            _stale = _moved = false;
            _next = Start(now);
            return;
        }
        var r = _next;
        float frame = Time.unscaledDeltaTime * 1000f;
        if (r.Group != "" && frame > r.Slowest) { r.Slowest = frame; r.SlowOf = r.Group; }
        if (!Calm.MayRead("rail")) { r.From += Beat.Delta; return; }
        if (!Idle.Take(now, out long until)) return;
        r.Kept.Pump(until); r.Once.Pump(until);
        if (!r.Once.Empty || !r.Kept.Empty) return;
        if (r.Groups.Count > 0) { r.Groups.Dequeue()(); return; }
        int got = r.Kept.Version + r.Once.Version;
        if (got != r.Got) { r.Got = got; r.Quiet = 0f; } else r.Quiet += Math.Min(Beat.Delta, Frame);      // a frame FM was busy in counts as one: answers come between frames
        if (!r.AllIn && r.Quiet < (got == 0 ? 10f * Still : Still)) return;
        if (r.Kept.Version + r.Once.Version == 0)
        {
            r.End(); _next = null; _nextAt = now + 10f;
            if (_voids++ >= 3) { _nextAt = now + 300f; Note("FM says nothing about your club: the tooltips tell what a page is for"); }
            return;
        }
        r.DoneAt = now;
        _own?.End();
        _own = r; _next = null; _let = false; Mailed();
        Tip.Again();
        if (_told++ < 3) Note($"{r.Kept.Count + r.Once.Count} asks in {(now - r.From) * 1000:0} ms, the longest frame {r.Slowest:0} ms ({r.SlowOf}); job security {r.F.Security:0} is \"{r.F.SecurityWord}\", the intake {r.F.IntakeLevel:0} \"{r.F.IntakeWord}\"; not answered: {r.Once.Missing} {r.Kept.Missing}");
    }

    // ---- the asks ----------------------------------------------------------------------------------------------------------------------

    private static Reading Start(float now)
    {
        TypedValue club = ClubOurs.Club, team = ClubOurs.Team, human = ClubOurs.Human;
        var at = ClubAsk.PlaceOf(club, team, null, true, null, ("isplayerrecruitment", TypedValue.Create(true)), ("boolean", TypedValue.Create(true)));
        var r = new Reading { Team = team, From = now, Kept = new ClubAsk("rail") { At = at, Stays = true }, Once = new ClubAsk("rail") { At = at } };
        var f = r.F; ClubAsk k = r.Kept, o = r.Once;
        void In(string name, Action asks) => r.Groups.Enqueue(() => { r.Group = name; asks(); });
        static void Count(ClubAsk a, TypedValue from, string path, Action<int> sink) => a.Num(from, path, n => { if (n is >= 0 and < 100000) sink((int)n); });

        In("messages", () =>
        {
            Count(k, human, "ManagerOpenAgendaTaskCount", n => f.Tasks = n);
            Rows(r, human, "ManagerOpenAgendaTasks", 2, (a, row, i) => a.Words(row, "ManagerTaskTitle", s => { while (f.TaskNames.Count <= i) f.TaskNames.Add(""); f.TaskNames[i] = s; }), () => f.TaskNames.Clear());
            Count(k, human, "ManagerResponseRequiredCount", n => f.Answers = n);
        });
        In("the next match", () =>
        {
            var m = f.Next = new RailMatch();
            o.Text(team, "NextFixture.TeamOpponent.Name", s => m.Opp = s);
            o.Text(team, "NextFixture.Competition.Name", s => m.Comp = s);
            o.Text(team, "NextFixture.KickoffTime", s => m.Time = s);
            o.Text(team, "NextFixture.MatchVenueShort", s => m.At = s == "" ? "" : s.Substring(0, 1).ToUpperInvariant());
        });
        In("the squad", () =>
        {
            Count(o, team, "AllCompsActiveBansCount", n => f.Banned = n);
            Count(o, team, "HappinessIssuesPlayerCount", n => f.Unhappy = n);
            Count(o, team, "HighRiskInjuryListCount", n => f.AtRisk = n);
            o.Words(team, "InjuryExpectedReturnsNextFixtureString", s => f.Returns = s);
            k.Text(team, "Tactic.Name", s => f.Tactic = s);
            k.Text(team, "Tactic.FormationNameNoWords", s => f.Shape = s);
        });
        In("the last five matches", () =>
        {
            Count(o, team, "LastFiveMatchAnalysisProCount", n => f.Pros = n);
            Count(o, team, "LastFiveMatchAnalysisConCount", n => f.Cons = n);
        });
        In("the youth", () =>
        {
            Count(o, club, "AllFirstTeamYouthCandidatesCount", n => f.Ready = n);
            Count(o, club, "DaysUntilYouthIntake", n => f.IntakeDays = n);
            o.Ask(club, "IntakeDate", v => f.Intake = ContractPlan.GameDate(v.AsString() ?? ""));
            o.Num(club, "YouthIntakeLevel", n => { f.IntakeLevel = n; f.IntakeWord = Word(RailCards.IntakeId(n)); });
        });
        In("the shortlist and jobs", () =>
        {
            Count(k, human, "HumanShortlistPersonCount", n => f.Shortlist = n);
            Count(o, human, "HumanShortlistsContractsExpiringInSixMonthsCount", n => f.ShortlistEnding = n);
            Count(k, human, "HumanJobCentreCurrentAdvertsCount", n => f.Adverts = n);
            Count(o, human, "ManagerAvailableJobsCount", n => f.Jobs = n);
            Count(k, human, "ManagerAppliedJobsCount", n => f.Applied = n);
        });
        In("the staff and your job", () =>
        {
            Count(o, team, "StaffAllCount", n => f.Staff = n);
            Count(o, club, "StaffVacancies", n => f.Vacancies = n);
            o.Num(team, "JobSecurityStatus", n => { f.Security = n; f.SecurityWord = Word(RailCards.SecurityId(n)); });
            o.Text(human, "FullContract.EndDateShortText", s => f.ContractEnd = s);
            o.Num(team, Grades + "BoardConfidenceOverallGrade", n => f.Board = FeedbackRule.Board(n));
            o.Num(team, Grades + "SupporterConfidenceOverallGrade", n => f.Fans = FeedbackRule.Fans(n));
        });
        In("the finances", () =>
        {
            RecruitRead.Cash(o, club, "OverallBalance", n => f.Balance = n);
            k.Text(club, "RemainingWageBudgetWithText", s => f.WageRoom = s);
            bool? may = null, here = null, abroad = null;
            void Fair() => f.Fair = may != true || here == null && abroad == null ? null : here != false && abroad != false;
            o.Ask(club, "CanViewFinancesFFP", v => { may = ClubAsk.Yes(v); Fair(); });
            o.Ask(club, "FfpData.IsPassingFfp", v => { here = ClubAsk.Yes(v); Fair(); });
            o.Ask(club, "ContinentalFfpData.IsPassingFfp", v => { abroad = ClubAsk.Yes(v); Fair(); });
        });
        In("the forecast", () => RecruitRead.Cash(o, club, "ProjectionProfitLoss.ProjectionEndOfSeasonOne.PropertyValue", n => f.Forecast = n));
        for (int i = 1; i <= 8; i++)
        {
            int at_ = i;
            In("a competition", () => o.Ask(team, "CurrentComp" + at_, v =>
            {
                var comp = v.Get() == null ? null : Fm.Rewrap(v);
                if (comp == null) return;
                void Set(string name, string status) { f.Comps.TryGetValue(at_, out var was); f.Comps[at_] = (name ?? was.Name ?? "", status ?? was.Status ?? ""); }
                o.Text(comp, "Name", s => Set(s, null));
                o.Words(comp, Status, s => Set(null, s));           // a sentence for a cup not begun, with the club's name as a link: Text gave that name alone (0.46.1, "FA Cup: Arsenal")
            }));
        }
        return r;
    }

    // The first rows of a list that stays asked for. again: before the rows of a new one
    private static void Rows(Reading r, TypedValue from, string path, int most, Action<ClubAsk, TypedValue, int> each, Action again)
    {
        ClubAsk rows = null;
        r.Kept.List(from, path, l =>
        {
            if (rows != null) { rows.End(); r.Lists.Remove(rows); }
            rows = new ClubAsk("rail") { At = r.Kept.At, Stays = true }; r.Lists.Add(rows);
            again();
            for (int i = 0; i < l.Count; i++) each(rows, l[i], i);
            rows.Pump(Idle.ForPage(1.0));
        }, most: most);
    }

    // FM's own word by its number in the game's language
    private static string Word(int id)
    {
        if (id <= 0) return "";
        try { return ClubRead.Said(Fm.Text(new TranslationID { GameID = id }.GetTranslatedString() ?? "")); }
        catch (Exception e) { Note("FM's words can't be read: " + Settings.FirstLine(e.Message)); return ""; }
    }
}
