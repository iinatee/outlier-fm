using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using SI.Core;

namespace Outlier;

// One reading of everything the recruitment pages say (RecruitFacts.cs), from FM, for RecruitPages. Read only.
//
//  * What is asked once (the money, the lists, the planner, the deals) goes through one ClubAsk; each player has one of their own,
//    let go of as soon as the answers are in, so that a few hundred players never listen all at once.
//  * A player is asked about once, whoever named him or her: the scouts, a focus, the shortlist, the data.
//  * First our players and the planner (OwnIn: the pages can be drawn), then the targets (Complete).
//  * A player FM still owes answers for isn't let go of with the rest: what it has to look up (the club, the contract) comes after
//    what it has at hand, up to seconds later while it is busy, and 0.10.22 no longer listened then: no clubs, no wages, 5 reports
//    in one start and 37 in another (Nathan's picture and log, 23 Dec). After brings those in once the pages are drawn.
//
// The contexts each path needs (tools/fm-names/reference-contexts.txt) are given by name in the places made here.
internal sealed class RecruitRead
{
    private const int MostScouted = 150, MostFocus = 40, MostShort = 100, MostOpen = 24, MostOpenSeen = 60;
    private const float GiveUp = 1.6f;                 // for answers FM doesn't send
    private const float Late_ = 12f, LateLook = 0.3f;  // how long the slow ones are listened for once the pages are drawn, and how often they are drawn again for them

    public readonly Recruiting F = new();
    public bool Complete, Late, NoData;                // Late: our players came after the page was made from what there was; NoData: read without the data list
    public int Version;                                // something new to draw
    public float From, DoneAt;
    public int Asks, Men;

    private sealed class Man { public Prospect P; public TypedValue Src; public ClubAsk A; public bool Own, Away, Dropped, Asked; public By By; public Action Done; public float At; public int Seen; }

    private readonly ClubAsk _a = new("recruit");
    private readonly TypedValue _club, _team, _human;
    private readonly Queue<Man> _todo = new();
    private readonly List<Man> _open = new(), _own = new(), _found = new(), _slow = new();      // _slow: drawn with what there is, more to come
    private readonly Dictionary<string, Man> _by = new();        // who was named already
    private readonly List<string> _private = new();
    private bool _over, _ownListed, _awayListed, _planAsked, _planIn, _settled, _dataIn, _scoutsIn, _dealsNone, _dealsRead;
    private int _ownOpen, _dealLists;
    private float _ownAt = -1f, _planAt, _settledAt = -1f;
    private string _status = "";
    private double _windowLeft = double.NaN;
    private (int, int, int) _windowFrom, _windowTo;
    private static int _notes;

    private static void Note(string s) { if (_notes++ < 20) Out.Line("recruit: " + s); }

    internal RecruitRead(float now)
    {
        From = _planAt = now;
        _club = ClubOurs.Club; _team = ClubOurs.Team; _human = ClubOurs.Human;
        F.Measures = League.Measures.Select(m => m.Short).ToArray();
        F.ClubRef = _club.Get(); F.TeamRef = _team.Get();
        _a.At = ClubAsk.PlaceOf(_club, _team, null, true, null, ("isplayerrecruitment", TypedValue.Create(true)), ("boolean", TypedValue.Create(true)), ("showallpositions", TypedValue.Create(false)));
        AskMoney(); AskOwn(); AskPlanner(); AskFound(); AskFocuses(); AskScouts(); AskDeals(); AskRoom();
    }

    internal void End()
    {
        _over = true;
        _a.End();
        foreach (var m in _open.Concat(_slow)) m.A?.End();
        _open.Clear(); _slow.Clear(); _todo.Clear();
    }

    internal string Missing => _a.Missing;
    internal int Stamp => Version + _a.Version;        // grows with every answer that can change the pages

    // ---- each frame ------------------------------------------------------------------------------------------------------------------------

    // waited: a page is open and has nothing to show yet
    internal void Step(float now, bool waited)
    {
        if (_over || Complete) return;
        long until = 0;
        if (waited) until = Idle.ForPage(4.0);
        if (waited || Idle.Take(now, out until))
        {
            if (!_a.Empty) _a.Pump(until);
            for (int i = 0; i < _open.Count && Stopwatch.GetTimestamp() < until; i++) if (!_open[i].A.Empty) _open[i].A.Pump(until);
            while (_todo.Count > 0 && _open.Count < (waited ? MostOpenSeen : MostOpen) && Stopwatch.GetTimestamp() < until) Begin(_todo.Dequeue(), until);
        }
        for (int i = _open.Count - 1; i >= 0; i--)
        {
            var m = _open[i];
            if (!m.Dropped && !m.A.Settled(now, m.P.P.Is, GiveUp)) continue;
            _open.RemoveAt(i);
            Asks += m.A.Count;
            if (m.Dropped || m.A.AllIn) m.A.End(); else { m.At = now; m.Seen = m.A.Version; _slow.Add(m); }
            if (m.Own) _ownOpen--;
            m.Done?.Invoke();
        }
        if (!_planAsked && now - _planAt > 0.5f && _a.Empty) Plan();
        bool lists = _a.Settled(now, _ownListed && _awayListed, GiveUp);
        if (!_settled && _ownOpen == 0 && (_ownListed && (_awayListed || now - _ownAt > GiveUp) || lists) && (_planIn || lists)) Settle(now);
        if (_settled && !_dataIn) Data(now, waited);
        if (_settled && _dataIn && lists && _todo.Count == 0 && _open.Count == 0) Finish(now);
    }

    // Once a frame after the reading is on the pages: what FM took longer over
    private float _lateLook;
    private int _lateOnes;
    internal void After(float now)
    {
        if (_slow.Count == 0 || !Complete || _over) return;
        // an answer that came late may bring asks of its own (a club, then its name)
        long until = 0;
        foreach (var m in _slow)
        {
            if (m.A.Empty) continue;
            if (until == 0) until = Idle.ForPage(1);
            m.A.Pump(until);
            if (Stopwatch.GetTimestamp() >= until) break;
        }
        bool all = true;
        foreach (var m in _slow) if (!m.A.AllIn && now - Math.Max(m.At, DoneAt) < Late_) { all = false; break; }
        if (!all && now < _lateLook) return;
        _lateLook = now + LateLook;
        bool some = false;
        foreach (var m in _slow) if (m.A.Version != m.Seen) { m.Seen = m.A.Version; some = true; _lateOnes++; }
        if (some)
        {
            if (_slow.Any(m => m.Own)) RecruitRule.Settle(F);
            RecruitRule.Share(F);
            Version++;
        }
        if (!all) return;
        int n = _slow.Count;
        foreach (var m in _slow) m.A.End();
        _slow.Clear();
        var f = F.Found;
        Note($"{n} players had more to come, {_lateOnes} times something did, {now - DoneAt:0.0} s after the rest; of {f.Count} found, without a club {f.Count(p => !p.Club.Is)}, a wage {f.Count(p => double.IsNaN(p.Wage))}, a value {f.Count(p => p.ValueText == "")}, "
            + $"stars {f.Count(p => !p.Now.Known)}, a grade {f.Count(p => p.Grade == "")}, the days since the report {f.Count(p => p.Days < 0)}; of {F.Own.Count} ours, without stars {F.Own.Count(p => !p.Now.Known)}, a contract {F.Own.Count(p => p.End.Year == 0)}");
    }

    private void Begin(Man m, long until)
    {
        m.A = new ClubAsk("recruit player") { At = _a.At };
        _open.Add(m); Men++;
        m.A.Ask(m.Src, "Name", v =>
        {
            string raw = v.AsString() ?? "", name = ClubRead.Said(Fm.Text(raw));
            if (name == "" || m.P.P.Raw == raw && m.P.Id.StartsWith("l:")) return;
            m.P.P.Raw = raw; m.P.P.Name = name; m.P.Id = Faces.Id(raw, name) ?? "";
            _private.Add(name);
            if (m.Own || m.Done != null) return;                 // ours, and those of a deal, are asked everything from the start
            if (_by.TryGetValue(m.P.Id, out var was) && !ReferenceEquals(was, m)) { was.By |= m.By; was.P.By |= m.By; was.P.Listed |= m.P.Listed; m.Dropped = true; return; }
            _by[m.P.Id] = m;
            Facts(m);
        });
        if (m.Own || m.Done != null) Facts(m);
        m.A.Pump(until);
    }

    // ---- a player ------------------------------------------------------------------------------------------------------------------------------

    private void Facts(Man m)
    {
        if (m.Asked) return;
        m.Asked = true;
        var a = m.A; var p = m.P; var src = m.Src;
        a.Num(src, "Age", n => p.Age = n);
        a.Num(src, "BestSinglePositionMask", n => { int b = RecruitRule.Base((int)n); if (b != 0) p.Mask = b & -b; });
        a.Words(src, "PositionCombinedString", s => { if (s == "") return; p.Words = s; if (p.Mask == 0) p.Mask = Posn.First(s); });
        // FM's scouts' stars for the others: what is known of a player here; the coaches' where the scouts have none
        if (!m.Own) Stars(a, src, "Scout", p);
        Stars(a, src, "", p);
        a.Text(src, "FullContract.Wage.DisplayValue", s =>
        {
            double w = ContractPlan.ParseMoney(s).Value;
            if (double.IsNaN(w)) return;
            p.WageText = s; p.Wage = w; Sign(s);
        });
        a.Text(src, "FullContract.EndDateShortText", s => { if (TransferPlan.DateOf(s) is { Year: > 0 } d) p.End = d; });
        if (m.Away) { a.Named(src, "Team", p.Club); return; }
        a.Text(src, "TransferValueRange.TransferValueRangeString", s =>
        {
            if (s.Contains('{')) return;
            p.ValueText = s.Replace(" - ", " \u2013 ");
            if (OfferFigures.Range(s, out double lo, out double hi)) { p.Lo = lo; p.Hi = hi; }
        });
        a.Num(src, "ActiveInterestedClubsCount", n => p.Suitors = (int)n);
        a.Ask(src, "IsInjured", v => p.Injured = ClubAsk.Yes(v));
        if (m.Own)
        {
            a.Ask(src, "IsLoanIn", v => p.LoanIn = ClubAsk.Yes(v));
            a.Ask(src, "FullContract.HasAgreedRenewal", v => p.Renewed = ClubAsk.Yes(v));
            a.Ask(src, "FullContract.WillLeaveAtEndOfContract", v => p.Leaving = ClubAsk.Yes(v));
            return;
        }
        a.Named(src, "Team", p.Club);
        a.Text(src, "ScoutRecommendationGrade", s => p.Grade = TransferPlan.Grade(s));
        a.Text(src, "DaysSinceLastScouted.DisplayValue", s => p.Days = RecruitRule.DaysOld(s));     // a figure with words of its own, like the wage: no number by itself (0.10.22)
        Live(a, src, p);
    }

    // What a button of FM's may change while the page is open
    internal static void Live(ClubAsk a, TypedValue src, Prospect p)
    {
        a.Ask(src, "IsBeingScouted", v => p.Scouted = ClubAsk.Yes(v));
        a.Ask(src, "IsShortlisted", v => p.Listed = ClubAsk.Yes(v));
    }

    private static void Stars(ClubAsk a, TypedValue src, string by, Prospect p)
    {
        var v = new[] { double.NaN, double.NaN, double.NaN, double.NaN };
        void Set()
        {
            var now = RecruitRule.Sure(v[0], v[1]); var could = RecruitRule.Sure(v[2], v[3]);
            if (now.Known && (by != "" || !p.Now.Known)) p.Now = now;
            if (could.Known && (by != "" || !p.Could.Known)) p.Could = could;
        }
        void One(int i, string path) => a.Num(src, path, n => { v[i] = n; Set(); });
        One(0, by + "CurrentAbilityStarRange.MinValue"); One(1, by + "CurrentAbilityStarRange.MaxValue");
        One(2, by + "PotentialAbilityStarRange.MinValue"); One(3, by + "PotentialAbilityStarRange.MaxValue");
    }

    // ---- the money, the date, the window -------------------------------------------------------------------------------------------------------

    private static double Amount(TypedValue v) { double d = ClubAsk.Number(v); return double.IsNaN(d) ? ContractPlan.ParseMoney(ClubAsk.Str(v)).Value : d; }
    private void Cash(TypedValue from, string path, Action<double> sink) => _a.Ask(from, path, v => { double d = Amount(v); if (!double.IsNaN(d)) sink(d); });
    private void Date(TypedValue from, string path, Action<(int, int, int)> sink) => _a.Ask(from, path, v => { var d = ContractPlan.GameDate(v?.AsString() ?? ""); if (d.Year > 0) sink(d); });

    private void Sign(string text)
    {
        var (sym, _, unit) = ContractPlan.ParseMoney(text);
        if (F.Purse.Sign == "" && sym != null) F.Purse.Sign = sym;
        if (F.Purse.Per == "" && ContractPlan.PerYear(unit) > 0) F.Purse.Per = unit;
    }

    // An amount in FM's words ("£110K p/w"), which are the period and the money of the player's settings; the bare figure of the
    // same thing is finer, and taken where it says the same
    private void Wage(TypedValue from, string words, string bare, Action<double> sink)
    {
        double said = double.NaN, num = double.NaN;
        void Set() { if (!double.IsNaN(said)) sink(!double.IsNaN(num) && Math.Abs(num - said) <= Math.Abs(said) * 0.06 + 1 ? num : said); }
        _a.Text(from, words, s => { double d = ContractPlan.ParseMoney(s).Value; if (double.IsNaN(d)) return; Sign(s); said = d; Set(); });
        if (bare != null) _a.Num(from, bare, n => { num = n; Set(); });
    }

    private void AskMoney()
    {
        var p = F.Purse; var a = _a; const string deals = "TransferActivity.";
        a.Text(_club, "Name", s => F.Club = s);
        Fm.Once("game.CurrentGameDate", v => { if (_over || ContractPlan.GameDate(v?.AsString() ?? "") is not { Year: > 0 } d) return; F.Today = d; Window(); Version++; });
        Cash(_club, "TransferBudget", d => p.Transfer = d);
        Wage(_club, "RemainingWageBudgetWithText", "RemainingWageBudget", d => p.Wages = d);
        Cash(_team, "Manager.ScoutingInfo.ScoutingBudget", d => p.Scouting = d);
        Cash(_club, "ScoutingCostsThisSeason", d => p.ScoutedThisSeason = Math.Abs(d));
        Cash(_club, "ScoutingCostsThisMonth", d => p.ScoutedThisMonth = Math.Abs(d));
        a.Num(_club, "TransferIncomePercent", n => p.KeepsPercent = n > 0 && n <= 1 ? n * 100 : n);
        // the range the scouts may look in: its number, then the words for it
        a.Ask(_team, "Manager.ScoutingInfo.ScoutingRange", v =>
        {
            var at = ClubAsk.PlaceOf(_club, _team, null, true, null, ("type", v));
            a.Text(_team, "Manager.ScoutingInfo.ScoutingRangeEntry.ShortString", s => p.Range = s, true, at);
        });
        const string window = "TransferWindowData.";
        a.Num(_human, window + "TransferWindowDaysRemaining", n => { _windowLeft = n; Window(); });
        a.Text(_human, window + "TransferWindowStatus", s => { _status = s; Window(); });
        Date(_human, window + "StartDate", d => { _windowFrom = d; Window(); });
        Date(_human, window + "EndDate", d => { _windowTo = d; Window(); });
        // what the deals under way come to, as FM works it out
        Cash(_club, deals + "PendingRemainingTransferBudget", d => p.After = d);
        Wage(_club, deals + "PendingRemainingWageBudgetWithText", deals + "PendingRemainingWageBudget", d => p.WagesAfter = d);
        Cash(_club, deals + "TransfersInBudgetImpactValueString", d => p.InCost = Math.Abs(d));
        Cash(_club, deals + "TransfersOutBudgetImpactValueString", d => p.OutGain = Math.Abs(d));
        Cash(_club, deals + "TransfersInWagesValueString", d => p.InWages = Math.Abs(d));
        Cash(_club, deals + "TransfersOutWagesValueString", d => p.OutWages = Math.Abs(d));
        if (ClubOurs.Comp != null)
        {
            a.Num(ClubOurs.Comp, "TransfersTotalNumberInWindow", n => F.LeagueDeals = (int)n);
            Cash(ClubOurs.Comp, "TransfersTotalSpentInWindow", d => F.LeagueSpent = d);
        }
        a.Text(_team, "Tactic.FormationNameNoWords", s => F.Formation = s);
    }
    private void Window()
    {
        F.Purse.WindowDays = RecruitRule.Days(F.Today, _windowFrom, _windowTo, _windowLeft);
        F.Purse.Window = RecruitRule.Window(F.Today, _windowFrom, _windowTo, _windowLeft, _status);
    }

    // ---- our own -------------------------------------------------------------------------------------------------------------------------------

    private void AskOwn()
    {
        void Take(List<TypedValue> rows, bool away)
        {
            if (away) _awayListed = true; else { _ownListed = true; _ownAt = UnityEngine.Time.realtimeSinceStartup; }
            if (_settled) { Late |= rows.Count > 0; return; }
            foreach (var r in rows)
            {
                var m = new Man { Src = r, Own = true, Away = away, P = new Prospect { Ours = true, LoanOut = away } };
                m.P.Tag = m.P.P.Ref = r.Get();
                _own.Add(m); _ownOpen++; _todo.Enqueue(m);
            }
        }
        _a.List(_team, "Players", l => { if (!_ownListed) Take(l, false); }, most: 80);
        _a.List(_club, "PlayersOutOnLoan", l => { if (!_awayListed) Take(l, true); }, most: 80);
        _a.Num(_club, "PlayersOutOnLoanCount", n => { if (n == 0) _awayListed = true; });
    }

    // The positions of the tactic, as FM's Squad Planner judges them. It answers only where it finds which tactic, season,
    // position and judge by name; its own page takes them from here too (RecruitmentSquadPlannerReport)
    private readonly TypedValue[] _by4 = new TypedValue[4];
    private void AskPlanner()
    {
        void Got(int i, TypedValue v) { _by4[i] = v; if (_by4.All(x => x != null)) Plan(); }
        _a.List(_team, "SquadPlannerTacticDropdown", rows => { if (rows.Count > 0) _a.Ask(rows[0], "PropertyValue", v => Got(0, v)); });
        _a.Ask(_team, "Manager.SquadPlanner.SquadPlanType", v => Got(1, v));
        _a.Ask(_team, "Manager.SquadPlanner.SelectedPositionMask", v => Got(2, v));
        _a.Ask(_team, "AssistantManagerOrBestCoach", v => { if (v.Get() != null) Got(3, Fm.Rewrap(v)); });
    }

    private void Plan()
    {
        if (_planAsked) return;
        _planAsked = true;
        if (_by4[3] == null) { _planIn = true; Note("planner: no judge, so the positions come from the squad"); return; }
        var at = ClubAsk.PlaceOf(_club, _team, null, true, null, ("tacticindex", _by4[0] ?? TypedValue.Create(0)), ("squadplantype", _by4[1] ?? TypedValue.Create(0)),
            ("positionindex", _by4[2] ?? TypedValue.Create(1)), ("judge", _by4[3]), ("showallpositions", TypedValue.Create(false)));
        _a.List(_team, "Manager.SquadPlanner.CurrentPlan.PositionAnalyses", rows =>
        {
            if (_settled) return;
            _spots.Clear();
            foreach (var r in rows)
            {
                var s = new Spot(); _spots.Add(s);
                _a.Ask(r, "Position", v => { double n = ClubAsk.Number(v); s.Mask = double.IsNaN(n) ? Spots.Mask(ClubAsk.Str(v)) : (int)n; s.Raw = ClubAsk.Str(v); }, true, at);
                _a.Num(r, "StarRange.MinValue", n => s.Lo = n, true, at);
                _a.Num(r, "StarRange.MaxValue", n => s.Hi = n, true, at);
                _a.Words(r, "AnalysisTitleString", x => s.Title = x, true, at);
                _a.Words(r, "AnalysisBodyString", x => s.Body = x, true, at);
            }
        }, true, at, 14);
    }
    private sealed class Spot { public int Mask; public double Lo = double.NaN, Hi = double.NaN; public string Title = "", Body = "", Raw = ""; }
    private readonly List<Spot> _spots = new();

    // Our players and the positions: the pages can be drawn
    private void Settle(float now)
    {
        _settled = true; _settledAt = now;
        var data = Squad.Players.GroupBy(p => p.Name).ToDictionary(g => g.Key, g => g.First());
        foreach (var m in _own)
        {
            var p = m.P;
            if (!p.Known) continue;
            if (!m.Away && data.TryGetValue(p.P.Name, out var d))
            {
                float mins = d.Minutes;
                if (mins >= 0) p.Mins = mins;
                if (d.Template != null)
                {
                    p.Group = d.Template.Short; p.W = d.Template.W; p.League = League.Home.League; p.Peers = League.Peers(d.Template);
                    p.Pct = Enumerable.Range(0, League.Measures.Length).Select(i => League.Pct(d.Template, i, d.Values[i]) ?? -1).ToArray();
                    if (mins >= League.MinMinutes) p.Score = d.Score ?? -1;
                }
            }
            RecruitRule.Ours(F, p);
        }
        bool plan = RecruitRule.FromPlan(F, _spots.Select(s => (s.Mask, s.Lo, s.Hi, s.Title, s.Body)).ToList());
        RecruitRule.Settle(F);
        F.OwnIn = F.Own.Count > 0;
        Version++;
        Note($"{F.Own.Count(p => !p.LoanOut)} players and {F.Own.Count(p => p.LoanOut)} out on loan after {(now - From) * 1000:0} ms: {F.Own.Count(p => p.Now.Known)} with stars, {F.Own.Count(p => p.HasData)} with a score, {F.Own.Count(p => p.End.Year > 0)} contracts, {F.Own.Count(p => p.Mask != 0)} positions; "
            + (plan ? $"{F.Needs.Count} positions from FM's planner, {F.Needs.Count(n => n.Level.Known)} with stars" : $"positions from the squad (FM's planner gave {_spots.Count}: {string.Join(" ", _spots.Take(11).Select(s => s.Mask != 0 ? s.Mask.ToString() : $"'{s.Raw}'"))})"));
    }

    // ---- those found ------------------------------------------------------------------------------------------------------------------------------

    private void Find(TypedValue src, By by)
    {
        if (Complete || _over) return;
        var m = new Man { Src = src, By = by, P = new Prospect { By = by, Listed = by == By.Shortlist } };
        m.P.Tag = m.P.P.Ref = src.Get();
        _found.Add(m); _todo.Enqueue(m);
    }

    private void AskFound()
    {
        const string centre = "Manager.ScoutingCentreActions.";
        _a.List(_team, centre + "Players", l => { if (_scoutsIn && _found.Any(m => m.By == By.Scouts)) return; _scoutsIn = true; foreach (var t in l) Find(t, By.Scouts); }, most: MostScouted);
        _a.Num(_team, centre + "ScoutingCentreFilteredPlayerCount", n => { if (n == 0) _scoutsIn = true; });
        // the shortlist that is open in FM. It answers for the kind of search a shortlist is
        bool listed = false;
        _a.Ask(_human, "HumanShortlistSearchType", v =>
        {
            var at = ClubAsk.PlaceOf(_club, _team, null, true, null, ("isplayerrecruitment", TypedValue.Create(true)), ("type", v));
            _a.List(_human, "HumanPersonSearch.PersonList", l => { if (listed) return; listed = F.ListIn = true; foreach (var t in l) Find(t, By.Shortlist); }, true, at, MostShort);
        });
    }

    private void AskFocuses()
    {
        const string info = "Manager.ScoutingInfo.";
        _a.Num(_team, info + "RecruitmentFocusesListCount", n => { if (n == 0) { F.HuntsIn = true; Version++; } });
        _a.List(_team, info + "RecruitmentFocusesList", rows =>
        {
            if (F.Hunts.Count > 0) return;
            F.HuntsIn = true;
            foreach (var r in rows)
            {
                var h = new Hunt(); F.Hunts.Add(h);
                bool any = false; int at = 0;
                void Set() => h.Mask = any ? 0 : at != 0 ? at : -1;
                _a.Text(r, "Name", s => h.Name = s);
                _a.Words(r, "RecruitmentFocusAreasListString", s => h.Where = s);
                _a.Words(r, "RecruitmentFocusScoutsListString", s => h.Who = s);
                _a.Words(r, "FocusStatusString", s => h.State = s);
                _a.Num(r, "RecommendedPlayerPoolCount", n => h.Found = (int)n);
                _a.Num(r, "NearMissPlayerPoolCount", n => h.Near = (int)n);
                _a.Ask(r, "IsFocusStruggling", v => h.Struggling = ClubAsk.Yes(v));
                _a.Ask(r, "IsFocusComplete", v => h.Done = ClubAsk.Yes(v));
                _a.Ask(r, "AnyPosition", v => { any = ClubAsk.Yes(v); Set(); });
                _a.Ask(r, "SelectedPositions", v =>
                {
                    double n = ClubAsk.Number(v);
                    if (!double.IsNaN(n)) at = RecruitRule.Base((int)n);
                    else if (Fm.AsList(v) is { } l) { for (int i = 0, k = Math.Min(Fm.N(l), 14); i < k; i++) if (Fm.AsTyped(l[i]) is { } t) { double q = ClubAsk.Number(t); at |= double.IsNaN(q) ? Posn.Parse(ClubAsk.Str(t)) : RecruitRule.Base((int)q); } }
                    else at = Posn.Parse(ClubAsk.Str(v));
                    Set();
                });
                bool in_ = false;
                _a.List(r, "RecommendedPlayerPool", l => { if (in_) return; in_ = true; foreach (var t in l) Find(t, By.Focus); }, most: MostFocus);
            }
        }, most: 24);
    }

    // The data's: the best of the leagues the Player Database list has, where they beat the middle of ours at a position in need of one
    private void Data(float now, bool waited)
    {
        var all = RecruitStore.Broken ? null : RecruitStore.Listed().ToList();
        if (all == null || all.Count == 0)
        {
            if (!RecruitStore.Broken && League.Ready && now - _settledAt < (waited ? 0.2f : 8f)) return;
            _dataIn = NoData = true;
            return;
        }
        _dataIn = true;
        var spots = new Dictionary<string, Need>();
        var per = new Dictionary<Need, List<RecruitPlan.Who>>();
        foreach (var w in all)
        {
            if (w.Score < 0) continue;
            if (!spots.TryGetValue(w.Pos, out var n)) spots[w.Pos] = n = Posn.Nearest(F.Needs, Posn.First(w.Pos));
            if (n == null) continue;
            if (!per.TryGetValue(n, out var l)) per[n] = l = new();
            l.Add(w);
        }
        foreach (var (n, l) in per)
        {
            int k = 0;
            foreach (var w in l.OrderByDescending(w => w.Score))
            {
                if (k >= RecruitRule.MostData) break;
                if (F.Own.Exists(o => w.Raw != "" ? o.P.Raw == w.Raw : o.P.Name == w.Name) || !RecruitRule.Forward(n, new Prospect { Score = w.Score })) continue;
                if ((w.Tag as RecruitStore.Man)?.Src is not { } src) continue;
                k++; Find(src, By.Data);
            }
        }
    }

    private void Finish(float now)
    {
        var who = new Dictionary<string, RecruitPlan.Who>();
        if (!RecruitStore.Broken) foreach (var w in RecruitStore.Listed()) { if (w.Raw != "") who[w.Id] = w; else who.TryAdd("n:" + w.Name.ToLowerInvariant(), w); }
        foreach (var m in _found)
        {
            var p = m.P;
            if (m.Dropped || !p.Known) continue;
            if (who.TryGetValue(p.Id, out var w) || who.TryGetValue("n:" + p.P.Name.ToLowerInvariant(), out w)) Figures(p, w);
            RecruitRule.Join(F, p);
        }
        RecruitRule.Share(F);
        F.FoundIn = _scoutsIn || F.Found.Count > 0;
        if (_dealsNone || _dealsRead) F.DealsIn = true;
        F.Done = Complete = true; DoneAt = now;
        Asks += _a.Count;
        Version++;
        Out.AddPrivate(_private.Distinct().ToList());
        Note($"read in {now - From:0.0} s, {Asks} asks, {Men} players: {F.Found.Count} found (scouts {Many(By.Scouts)}, focuses {Many(By.Focus)}, shortlist {Many(By.Shortlist)}, data {Many(By.Data)}), {F.Found.Count(p => p.Now.Known)} with stars, {F.Found.Count(p => p.Grade != "")} graded; "
            + $"{F.Hunts.Count} focuses, {F.Scouts.Count} scouts, {F.Deals.Count} deals, {F.Wanted.Count} of {F.WantedAll} clubs looking; window '{_status}' {F.Purse.WindowDays:0} days: {F.Purse.Window}; not answered: {_a.Missing}");
        _a.End();
        Pictures();
        int Many(By b) => F.Found.Count(p => (p.By & b) != 0);
    }

    internal static void Figures(Prospect p, RecruitPlan.Who w)
    {
        p.Score = w.Score; p.Pct = w.P; p.W = w.W; p.Peers = w.Peers; p.League = w.League; p.Mins = w.Mins; p.Group = w.Short;
    }

    // Faces and badges of those who'll be on the first screen, before it is opened
    private void Pictures()
    {
        int n = 0;
        foreach (var p in F.Needs.SelectMany((q, i) => q.Targets.Take(i == 0 ? 12 : 4)).Concat(F.Deals.Select(d => d.P)))
        {
            if (!p.Known || n++ >= 48) continue;
            var who = p;
            Faces.Fetch(p.P.Raw, p.P.Name, () => who.P.Ref as Il2CppSystem.Object, false);
            if (p.Club.Is) Faces.Fetch(p.Club.Raw, p.Club.Name, () => who.Club.Ref as Il2CppSystem.Object, true);
        }
    }

    // ---- scouts, deals, who looks for players ----------------------------------------------------------------------------------------------------

    private void AskScouts() => _a.List(_team, "StaffScoutList", rows =>
    {
        if (F.Scouts.Count > 0) return;
        F.ScoutsIn = true;
        foreach (var r in rows)
        {
            var s = new Spotter(); F.Scouts.Add(s);
            _a.Named(r, "", s.P);
            _a.Num(r, "JudgingPlayerAbilityAttribute.PropertyValue", n => s.Ability = n is > 0 and <= 20 ? n : double.NaN);
            _a.Num(r, "JudgingPlayerPotentialAttribute.PropertyValue", n => s.Potential = n is > 0 and <= 20 ? n : double.NaN);
            _a.Num(r, "RecruitmentFocusAssignmentsCount", n => s.Tasks = (int)n);
            // which they are FM says of the manager, given the scout by name (its own table, ScoutAssignmentsStaffRow_4x4). What
            // nobody answers is worked out from the focuses, which name their scouts (RecruitRule.Work)
            var at = ClubAsk.PlaceOf(_club, _team, null, true, null, ("scout", r));
            bool got = false;
            _a.List(_human, "RecruitmentFocusAssignmentsList", l =>
            {
                if (got) return;
                got = true;
                foreach (var t in l) { int i = s.On.Count; s.On.Add(""); _a.Text(t, "Name", x => s.On[i] = x); }
            }, true, at, 12);
        }
    }, most: 60);

    private void AskDeals()
    {
        const string of = "TransferActivity.";
        _a.Num(_club, of + "TransferOffersPlayerCountAll", n => { if (n == 0) { _dealsNone = F.DealsIn = true; Version++; } });
        foreach (bool into in new[] { true, false })
        {
            bool got = false;
            _a.List(_club, of + (into ? "TransferActivityPlayerListIn" : "TransferActivityPlayerListOut"), rows =>
            {
                if (got) return;
                got = true;
                if (++_dealLists == 2) _dealsRead = true;
                foreach (var r in rows)
                {
                    bool had = false;
                    _a.List(r, "TransferOffers", l => { if (had || l.Count == 0) return; had = true; foreach (var o in l) Deal(o, into); }, most: 12);
                }
            }, most: 40);
        }
    }

    private void Deal(TypedValue o, bool into)
    {
        var d = new Dealing { In = into }; var a = _a;
        F.Deals.Add(d);
        a.Named(o, into ? "SellingClub" : "BuyingClub", d.Club, 1);
        a.Words(o, "TransferActivityTableFeeString1", s => d.Fee = s);
        a.Words(o, "TransferActivityTableFeeString2", s => d.FeeMore = s);
        a.Text(o, "TransferOfferTypeString", s => d.Kind = s);
        a.Words(o, "TransferOfferStatusString", s => d.Status = s);
        a.Ask(o, "OfferRequiresResponse", v => d.Answer = ClubAsk.Yes(v));
        bool who = false;
        a.Ask(o, "Person", v =>
        {
            if (who || v.Get() == null) return;
            who = true;
            var m = new Man { Src = Fm.Rewrap(v), P = d.P, Done = () => { } };
            m.P.Tag = m.P.P.Ref = v.Get();
            _todo.Enqueue(m);
        });
    }

    private void AskRoom()
    {
        const string of = "TransferRoom.";
        _a.Num(_club, of + "PitchOpportunitiesTotalCount", n => { F.WantedAll = (int)n; if (n == 0) { F.WantedIn = true; Version++; } });
        _a.List(_club, of + "PitchOpportunitiesTopOpportunitiesList", rows =>
        {
            if (F.Wanted.Count > 0) return;
            F.WantedIn = true;
            foreach (var r in rows)
            {
                var w = new Wanted(); F.Wanted.Add(w);
                _a.Named(r, "Club", w.Club, 1);
                _a.Text(r, "PositionString", s => { w.Words = s; w.Mask = Posn.First(s); });
                _a.Text(r, "PlayingTime", s => { if (!s.Any(char.IsDigit)) w.As = OfferFigures.PlayingTime(s); });
                _a.List(r, "AiAdvertHumanPlayersList", l => w.Count = l.Count, most: 60);
            }
        }, most: 40);
    }
}
