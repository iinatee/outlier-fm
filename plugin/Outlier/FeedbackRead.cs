using System;
using System.Collections.Generic;
using System.Linq;
using SI.Core;

namespace Outlier;

// One reading of one tab of Performance Feedback (FeedbackFacts.cs) for your own team, from FM, for FeedbackPage. Read only.
//
// All of it is what FM's own page asks for (its blocks FeedbackPerformanceBlock, FeedbackRecruitmentBlock, FeedbackMatchBlock,
// FeedbackTacticsBlock, FeedbackSquadBlock), under Team.TeamConfidence but for the two moods. What FM looks for by name beside an
// ask: `date` for one match, `tacticsfeedbackcategory` for one area of the tactics, `human` for how the players back you.
// The team's own figures on Tactics come from the league table and the competition's team statistics; the page never waits for them.
internal sealed class FeedbackRead
{
    private const int MostMatches = 24, MostRemarks = 40, MostDeals = 120, MostMen = 100, MostPosts = 40;
    private const string TC = "TeamConfidence.";

    public readonly FeedbackFacts F;
    public readonly float From;
    public bool Complete;
    private readonly ClubAsk _a = new("feedback");
    private readonly TypedValue _team;
    private readonly float _open;
    private float _doneAt, _still, _settledAt = -1f;
    private int _seen = -1;
    private bool _over;
    // the supporters' grade as FM gives it, for the log: that their scale runs from 0 (the best) to 9 has not been seen in game
    private double _fansRaw = double.NaN;

    internal FeedbackRead(Fb tab, float now)
    {
        From = _open = now;
        F = new FeedbackFacts { Tab = tab };
        _team = ClubOurs.Team;
        _a.At = With();
        _a.Text(_team, "Name", s => { if (s != "") Out.AddPrivate(new[] { s }); }, false);
        switch (tab)
        {
            case Fb.Overall: Overall(); break;
            case Fb.Recruitment: Deals(); break;
            case Fb.Match: Matches(); break;
            case Fb.Tactics: Tactics(); break;
            case Fb.Squad: Squad(); break;
        }
    }

    private static ClubAsk.Place With(params (string, TypedValue)[] more) => ClubAsk.PlaceOf(ClubOurs.Club, ClubOurs.Team, null, true, null, more);

    internal int Version => _a.Version;
    internal bool Over => _over;
    internal int Asks => _a.Count;
    internal string Missing => _a.Missing;
    internal string Scale_ => $"supporters {(double.IsNaN(_fansRaw) ? "-" : _fansRaw.ToString("0"))}: \"{F.Fans.Text}\"";
    internal void End() { _over = true; _a.End(); }

    internal void Step(float now, long until)
    {
        if (_over) return;
        _a.Pump(until);
        if (!Complete)
        {
            if (!_a.Settled(now, F.Board.Known && (F.Fans.Known || now - _open > 1f), 1.6f)) return;
            // the answers to what its lists hold come after them: the tab is changed for the new reading once those have stopped
            if (_seen != _a.Version) { _seen = _a.Version; _still = now; }
            if (_settledAt < 0) _settledAt = now;
            if (!_a.AllIn && now - _still < 0.3f && now - _settledAt < 2f) return;
            Complete = true; _doneAt = now;
        }
        // what FM had to look up comes later; then nothing of FM's is listened to any more
        else if (now - _doneAt > 8f && _a.Empty) End();
    }

    // ---- the same on every tab ---------------------------------------------------------------------------------------------------------

    private void Grade(TypedValue from, string path, Action<double> sink, bool counts = true, ClubAsk.Place at = null) =>
        _a.Ask(from, path, v =>
        {
            double d = ClubAsk.Number(v);
            if (!double.IsNaN(d)) sink(d);
        }, counts, at);

    private void Board(TypedValue from, string grade, string text, Verdict v, bool counts = true, ClubAsk.Place at = null)
    {
        Grade(from, grade, d => v.Grade = FeedbackRule.Board(d), counts, at);
        _a.Words(from, text, s => v.Text = s, counts, at);
    }
    private void Fans(TypedValue from, string grade, string text, Verdict v, bool counts = true, ClubAsk.Place at = null, bool own = false)
    {
        Grade(from, grade, d => { v.Grade = FeedbackRule.Fans(d); if (own) _fansRaw = d; }, counts, at);
        _a.Words(from, text, s => v.Text = s, counts, at);
    }

    // The tab's two verdicts
    private void Top(string board, string boardText, string fans, string fansText)
    {
        Board(_team, TC + "Board" + board, TC + "Board" + boardText, F.Board);
        Fans(_team, TC + "Supporter" + fans, TC + "Supporter" + fansText, F.Fans, own: true);
    }

    // FM's lists of remarks are plain words
    private void Remarks(TypedValue from, string path, Remarks into, bool good, bool counts = true, ClubAsk.Place at = null) =>
        _a.Ask(from, path, v =>
        {
            var l = Fm.AsList(v);
            if (l == null) return;
            into.In = true; into.All.Clear();
            for (int i = 0, n = Math.Min(Fm.N(l), MostRemarks); i < n; i++)
            {
                string s = ClubAsk.Whole(Fm.AsTyped(l[i]));
                if (s != "" && !into.All.Any(r => r.Text == s)) into.All.Add((s, good));
            }
        }, counts, at);

    private void Man(TypedValue row, Named p)
    {
        _a.Named(row, "Player", p);
        _a.Text(row, "Player.Name", s => { if (s != "") Out.AddPrivate(new[] { s }); }, false);
    }

    // ---- Overall Performance -------------------------------------------------------------------------------------------------------------

    private void Overall()
    {
        Top("ConfidenceOverallGrade", "ConfidenceOverallString", "ConfidenceOverallGrade", "ConfidenceOverallString");
        void Area(string name, string grade, string text)
        {
            var b = new Verdict(); var s = new Verdict();
            F.Areas.Add((name, b, s));
            Board(_team, TC + "Board" + grade, TC + "Board" + text, b); Fans(_team, TC + "Supporter" + grade, TC + "Supporter" + text, s);
        }
        Area("Club Vision", "VisionGrade", "VisionString");
        Area("Match", "MatchGrade", "MatchString");
        Area("Recruitment", "TransferConfidenceOverallGrade", "TransferConfidenceOverallSummaryText");
        Area("Tactics", "TacticsGrade", "TacticsString");
        Area("Squad", "SquadConfidenceGrade", "SquadConfidenceString");
        Remarks(_team, TC + "BoardFeedbackHighlights", F.BoardGood, true); Remarks(_team, TC + "BoardFeedbackCriticism", F.BoardBad, false);
        Remarks(_team, TC + "SupporterFeedbackHighlights", F.FansGood, true); Remarks(_team, TC + "SupporterFeedbackCriticism", F.FansBad, false);
    }

    // ---- Recruitment ---------------------------------------------------------------------------------------------------------------------

    private void Deals()
    {
        Top("TransferConfidenceOverallGrade", "TransferConfidenceOverallSummaryText", "TransferConfidenceOverallGrade", "TransferConfidenceOverallSummaryText");
        void Side(string path, List<DealSaid> into, Action known) => _a.List(_team, TC + path, rows =>
        {
            known(); into.Clear();
            foreach (var r in rows)
            {
                var d = new DealSaid();
                into.Add(d);
                Man(r, d.P);
                _a.Text(r, "Player.Nation.Name", s => d.Nation = s, false);
                _a.Num(r, "Fee", n => d.Fee = n);
                _a.Num(r, "Wage", n => d.Wage = n, false);
                _a.Ask(r, "IsOnLoan", v => d.Loan = ClubAsk.Yes(v));
                _a.Num(r, "Player.FullContract.Wage", n => d.WageNow = n, false);
                _a.Text(r, "Player.FullContract.Wage.DisplayValue", s => d.WageText = s, false);
                Board(r, "BoardTransferConfidenceFeedback.Grade", "BoardTransferConfidenceFeedback.Description", d.Board);
                Fans(r, "SupporterTransferConfidenceFeedback.Grade", "SupporterTransferConfidenceFeedback.Description", d.Fans);
            }
        }, most: MostDeals);
        Side("TransferConfidenceTransfersInList", F.In, () => F.InKnown = true);
        Side("TransferConfidenceTransfersOutList", F.Out, () => F.OutKnown = true);
    }

    // ---- Match ---------------------------------------------------------------------------------------------------------------------------

    private readonly List<object> _held = new();

    private void Matches()
    {
        Top("MatchGrade", "MatchString", "MatchGrade", "MatchString");
        ClubAsk.Colours(_a, ClubOurs.Club, c => F.OurInk = c);
        _a.List(_team, TC + "MatchConfidenceFixtureList", rows =>
        {
            F.MatchesKnown = true; F.Matches.Clear();
            foreach (var r in rows) One(r);
        }, most: MostMatches);
    }

    private void One(TypedValue r)
    {
        var m = new MatchSaid();
        F.Matches.Add(m);
        TypedValue date = null; bool? next = null; bool asked = false;
        void Rest()
        {
            if (asked || date == null || next == null) return;
            asked = true;
            if (next == true)
            {
                _a.Words(r, "UpcomingMatchOpinion.BoardExpectedResult", s => m.BoardExpect = s); _a.Words(r, "UpcomingMatchOpinion.SupporterExpectedResult", s => m.FansExpect = s);
                Remarks(r, "UpcomingMatchOpinion.BoardExpectationsList", m.BoardHopes, true); Remarks(r, "UpcomingMatchOpinion.SupporterExpectationsList", m.FansHopes, true);
                return;
            }
            // what was said of one match: FM finds it by its date
            var at = With(("date", date)); _held.Add(at);
            const string mc = TC + "MatchConfidence.";
            Board(_team, mc + "BoardMatchGrade", mc + "BoardMatchString", m.Board, true, at); Fans(_team, mc + "SupporterMatchGrade", mc + "SupporterMatchString", m.Fans, true, at);
            Remarks(_team, mc + "BoardFeedbackHighlights", m.BoardGood, true, true, at); Remarks(_team, mc + "BoardFeedbackCriticism", m.BoardBad, false, true, at);
            Remarks(_team, mc + "SupporterFeedbackHighlights", m.FansGood, true, true, at); Remarks(_team, mc + "SupporterFeedbackCriticism", m.FansBad, false, true, at);
            Figures(r, m);
        }
        _a.Ask(r, "FixtureDate", v =>
        {
            m.Day = ClubRead.Day(ClubAsk.Str(v));
            // FM takes its values back once it has told of them: a copy, of the same type
            if (date == null) { date = TypedValue.CreateCopyFrom(v); _held.Add(date); }
            Rest();
        });
        _a.Ask(r, "IsFutureMatch", v => { next = m.Next = ClubAsk.Yes(v); Rest(); });
        _a.Named(r, "TeamOpponent", m.Opp);
        _a.Named(r, "HomeTeam", m.HomeSide); _a.Named(r, "AwayTeam", m.AwaySide);
        _a.Named(r, "Competition", m.Comp, 2);
        _a.Text(r, "Stadium.Name", s => m.Ground = s, false);
        _a.Text(r, "NextMatchDaysText", s => m.When = s, false);
        _a.Ask(r, "TeamOpponent.Club", v => { if (Fm.Rewrap(v) is { } club) ClubAsk.Colours(_a, club, c => m.OppInk = c); }, false);
    }

    private void Figures(TypedValue r, MatchSaid m)
    {
        _a.Text(r, "Result", s => m.Result = s, false);
        _a.Num(r, "Attendance", n => m.Crowd = n, false);
        string[] what = { "Score", "Shots", "ShotsOnTarget", "Fouls", "Possession" };
        for (int i = 0; i < what.Length; i++)
        {
            int k = i;
            _a.Num(r, "Home" + what[k], n => m.Home[k] = n, k == 0); _a.Num(r, "Away" + what[k], n => m.Away[k] = n, k == 0);
        }
        void Goals(string path, List<string> into) => _a.List(r, path, rows =>
        {
            var l = new (string Who, string When)[rows.Count];
            void Say() { into.Clear(); into.AddRange(l.Where(x => !string.IsNullOrEmpty(x.Who)).GroupBy(x => x.Who).Select(g => $"{g.Key} {string.Join(", ", g.Select(x => x.When).Where(s => !string.IsNullOrEmpty(s)))}".Trim())); }
            for (int i = 0; i < rows.Count; i++)
            {
                int k = i;
                _a.Text(rows[k], "Player.Name", s => { l[k].Who = s; if (s != "") Out.AddPrivate(new[] { s }); Say(); }, false);
                _a.Text(rows[k], "TimeString", s => { l[k].When = s; Say(); }, false);
            }
        }, false, most: 14);
        Goals("HomeEventInfos", m.HomeGoals); Goals("AwayEventInfos", m.AwayGoals);
    }

    // ---- Tactics -------------------------------------------------------------------------------------------------------------------------

    private void Tactics()
    {
        Top("TacticsGrade", "TacticsString", "TacticsGrade", "TacticsString");
        for (int i = 0; i < FeedbackRule.AreaNames.Length; i++)
        {
            var area = new AreaSaid { Name = FeedbackRule.AreaNames[i] };
            F.Tactics.Add(area);
            var at = With(("tacticsfeedbackcategory", TypedValue.Create(FeedbackRule.AreaOf[i]))); _held.Add(at);
            _a.List(_team, TC + "BoardTacticsFeedback", rows =>
            {
                area.Said.In = true; area.Said.All.Clear();
                var l = new (string Text, bool Good)[rows.Count];
                void Say() { area.Said.All.Clear(); foreach (var x in l) if (!string.IsNullOrEmpty(x.Text)) area.Said.All.Add(x); }
                for (int n = 0; n < rows.Count; n++)
                {
                    int k = n; l[k].Good = true;
                    _a.Words(rows[k], "DisplayString", s => { l[k].Text = s; Say(); }, true, at);
                    _a.Ask(rows[k], "IsPositive", v => { l[k].Good = ClubAsk.Yes(v); Say(); }, true, at);
                }
            }, true, at, MostRemarks);
        }
        _a.List(_team, TC + "SupporterTacticsFeedback", rows =>
        {
            F.PostsKnown = true; F.Posts.Clear();
            var all = new List<Post>();
            void Say() { F.Posts.Clear(); F.Posts.AddRange(all.Where(p => p.Text != "")); }
            foreach (var r in rows)
            {
                var p = new Post(); string real = "", made = ""; bool fake = false;
                all.Add(p);
                void Who() { p.Name = fake || real == "" ? made : real; if (p.Name != "") Out.AddPrivate(new[] { p.Name }); }
                _a.Text(r, "SocialAuthor.Name", s => { real = s; Who(); }, false);
                _a.Text(r, "SocialFakeAuthorName", s => { made = s; Who(); }, false);
                _a.Ask(r, "IsSocialAuthorFake", v => { fake = ClubAsk.Yes(v); Who(); }, false);
                _a.Text(r, "SocialFakeAuthorNameInitials", s => { if (s.Length <= 3) p.Initials = s; }, false);
                _a.Words(r, "SocialStrings", s => { p.Text = s; Say(); });
                _a.Text(r, "SocialNumberOfLikes", s => p.Likes = s, false);
            }
        }, most: MostPosts);
        Table();
        Stats();
    }

    // The team's figures: the league table's own, a game
    private List<TeamFigure> _table = new();
    private readonly List<TeamFigure> _stats = new();
    private void Figured() { F.Figures.Clear(); F.Figures.AddRange(_table); F.Figures.AddRange(_stats); }

    private void Table() => _a.List(_team, "Division.CurrentStage.LeagueTable", rows =>
    {
        var l = new (double Played, double Points, double For, double Against)[rows.Count]; int ours = -1;
        for (int i = 0; i < l.Length; i++) l[i] = (double.NaN, double.NaN, double.NaN, double.NaN);
        // a place among all of them only once all are in
        void Say() { _table = l.All(t => !double.IsNaN(t.Played) && !double.IsNaN(t.Points) && !double.IsNaN(t.For) && !double.IsNaN(t.Against)) ? FeedbackRule.FromTable(l, ours) : new(); Figured(); }
        for (int i = 0; i < rows.Count; i++)
        {
            int k = i; var r = rows[k];
            _a.Ask(r, "Team", v => { if (ClubOurs.IsTeam(Fm.Rewrap(v))) { ours = k; Say(); } }, false);
            _a.Num(r, "LeagueGamesPlayed", n => { l[k].Played = n; Say(); }, false); _a.Num(r, "LeaguePoints", n => { l[k].Points = n; Say(); }, false);
            _a.Num(r, "LeagueGoalsFor", n => { l[k].For = n; Say(); }, false); _a.Num(r, "LeagueGoalsAgainst", n => { l[k].Against = n; Say(); }, false);
        }
        _a.Text(_team, "Division.Name", s => F.League = s, false);
    }, false, most: 40);

    // The competition's own team statistics. Only the kinds FM's own pages name (tiles of Competitions and of a team's report); what
    // each is, FM says itself. Not seen answering yet: without an answer the page has the table's figures alone.
    private static readonly int[] Kinds = { 15, 28, 54, 55, 24, 25, 41, 16, 53 };
    private bool _staged, _kinds;
    private void Stats()
    {
        var comp = ClubOurs.Comp;
        if (comp == null) return;
        _a.List(comp, "CreatedStagesWithStats", stages =>
        {
            if (stages.Count == 0 || _staged) return;
            _staged = true;
            _a.Ask(stages[0], "StageIndex", v =>
            {
                if (_kinds) return;
                _kinds = true;
                var stage = TypedValue.CreateCopyFrom(v); _held.Add(stage);
                foreach (int kind in Kinds) Kind(comp, stage, kind);
            }, false);
        }, false, most: 4);
    }

    private void Kind(TypedValue comp, TypedValue stage, int kind)
    {
        var at = With(("type", TypedValue.Create(kind)), ("stage", stage)); _held.Add(at);
        bool asked = false;
        _a.Text(comp, "TeamStats.StatValueHeaderLong", name =>
        {
            if (asked || FeedbackRule.Figure(name) is not { } what || _stats.Any(f => f.What == what.What)) return;
            asked = true;
            _a.List(comp, "TeamStats.Teams", rows =>
            {
                foreach (var row in rows)
                {
                    var r = row;
                    _a.Ask(r, "Team", v =>
                    {
                        if (!ClubOurs.IsTeam(Fm.Rewrap(v)) || _stats.Any(f => f.What == what.What)) return;
                        var g = new TeamFigure { Area = what.Area, Order = what.Order, What = what.What, Of = rows.Count };
                        _a.Text(r, "StatValue", s => { if (s == "" || s.Length > 9) return; g.Value = s; if (!_stats.Contains(g)) _stats.Add(g); Figured(); }, false, at);
                        _a.Num(r, "Position", n => { if (n >= 1 && n <= rows.Count) g.Place = (int)n; }, false, at);
                    }, false, at);
                }
            }, false, at, 40);
        }, false, at);
    }

    // ---- Squad ---------------------------------------------------------------------------------------------------------------------------

    private void Squad()
    {
        Top("SquadConfidenceGrade", "SquadConfidenceString", "SquadConfidenceGrade", "SquadConfidenceString");
        void Feel(string path, Mood m)
        {
            _a.Text(_team, path + ".CurrentDynamicSupportStringShort", s => m.Level = s);
            _a.Num(_team, path + ".CurrentDynamicSupportLevel", n => { if (n is >= 0 and <= 7) m.Step = (int)n; });
            _a.Num(_team, path + ".CurrentDynamicSupportValue100", n => { if (n is >= 0 and <= 100) m.Of100 = n; }, false);
            _a.Words(_team, path + ".Description", s => m.Text = s);
            _a.List(_team, path + ".DynamicsProCons", rows =>
            {
                m.Said.In = true;
                var l = new (string Text, double How)[rows.Count];
                // FM's middle one (1) is neither
                void Say() { m.Said.All.Clear(); foreach (var x in l) if (!string.IsNullOrEmpty(x.Text) && x.How != 1) m.Said.All.Add((x.Text, x.How >= 2)); }
                for (int i = 0; i < rows.Count; i++)
                {
                    int k = i; l[k].How = 1;
                    _a.Words(rows[k], "ProConsLongString", s => { l[k].Text = s; Say(); });
                    _a.Num(rows[k], "DynamicsProConValue", n => { l[k].How = n; Say(); });
                }
            }, most: MostRemarks);
        }
        Feel("ManagerialSupportFeedback", F.Backing); Feel("ClubAtmosphereFeedback", F.Air);
        _a.List(_team, TC + "PlayerConfidenceArray", rows =>
        {
            F.MenKnown = true; F.Men.Clear();
            foreach (var r in rows)
            {
                var m = new ManSaid();
                F.Men.Add(m);
                Man(r, m.P);
                Fans(r, "Grade", "FanConfidenceString", m.Fans);
                _a.Num(r, "Rating", n => m.Rating = n, false);
                _a.List(r, "Player.LastFiveMatchesForm.LastFiveMatchesList", games =>
                {
                    var l = new double[games.Count];
                    Array.Fill(l, 0);
                    for (int i = 0; i < l.Length; i++) { int k = i; _a.Num(games[k], "MatchRating", n => { l[k] = n; m.Last.Clear(); m.Last.AddRange(l); }, false); }
                }, false, most: 5);
            }
        }, most: MostMen);
    }
}
