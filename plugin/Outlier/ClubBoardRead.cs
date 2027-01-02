using System;
using System.Collections.Generic;
using System.Linq;
using SI.Core;
using SI.Translation;
using static Outlier.Sheet;

namespace Outlier;

// What the board of the club you manage says and has been asked, for the header of Club > Overview (ClubBoard), and FM's own buttons behind it. Read ahead with the club,
// again behind the page each time it opens, and for a while after one of the buttons was used, so that a request just made stands there. Read only: a request, a move
// between the budgets or an answer to the staff goes through FM's own button and window.
//
//  * The grade, its sentence, the praise and the blame: what FM's Club Vision block shows (TeamConfidence.BoardVision...).
//  * The requests made: FM's list by year. How one stands is a number there, its words are FM's (BoardRule).
//  * FM's list of what can be asked for: the entry "Make Board Request" of the bar on FM's own Club overview (human.ControlPanelActions, asked from a place with that page's
//    team and section), in the template FM shows it with; if that gives no button to press, the same list as FM's Club Vision page has it (Club.BoardRequestSpeakTo, which
//    needs viewid beside it), then FM's whole block. If none does, the button goes to FM's page as it did up to 0.58. The log says which way was taken.
internal static class ClubBoardRead
{
    private const int Most = 12, MostYears = 40;
    private const float Cap = 1.5f, CapLast = 1f;
    private const string TC = "TeamConfidence.";
    private const string Bar = "83c6eb2e8dd41ff4e8a0e13dd265d752", SpeakTo = "b5d76ee672760cc44849a8c8078a38dc", Vision = "5dc1064628f90da48b44fe670f741acc";      // ControlBarButton, SpeakToActionsDropdownWidgetWithDisable, ClubVisionBlock_20x8
    private const uint MakeRequest = 1297567845, ViewAdvice = 1667395916;                  // FM's ActionID

    private sealed class Row { public TypedValue Src; public (int Year, int Month, int Day) Made; public int At; }
    private sealed class Reading
    {
        public readonly BoardFacts F = new(); public readonly ClubAsk A = new("clubboard"); public float From, Since; public bool Last; public readonly List<Row> Rows = new();
        public double Cash = double.NaN; public string Sign = ""; public object Ask, Advise, Speak; public int Bar; public TypedValue Club; public readonly List<double> States = new();      // Bar: how many things FM's bar has
    }
    private static Reading _now, _next;
    private static bool _due = true; private static int _turn, _faults, _notes; private static float _dueAt = -1f; private static int _looks;
    internal static int Version;
    internal static BoardFacts Facts => _now != null && ClubOurs.Is(_now.Club) ? _now.F : null;      // (another job: not the last club's)
    internal static bool Broken => _faults > 3;
    private static void Note(string s) { if (_notes++ < 12) Out.Line("clubboard: " + s); }

    internal static void NewSave() { _now?.A.End(); _next?.A.End(); _now = _next = null; _due = true; _dueAt = -1f; _looks = 0; Version++; }
    // To be read again: the page opens, or FM has gone on a day
    internal static void Want() => _due = true;
    // One of the buttons was used: what it changes is there once FM's window is closed, whenever that is. So it is looked at again, less and less often
    internal static void Used(float now) { _looks = 1; _dueAt = now + 1.5f; }
    // The page waits for the first reading, but not for long
    internal static bool Waits(float since, float now) => !Broken && _now == null && now - since < 1f;

    // While the page is up
    internal static void Live(float now)
    {
        if (_looks > 0 && _next == null && now >= _dueAt) { _due = true; _looks = _looks >= 40 ? 0 : _looks + 1; _dueAt = now + Math.Min(10f, 1.5f + _looks * 0.5f); }
        Step(now, _now == null);
    }
    // Before it is opened. True: something is being read
    internal static bool Ahead(float now) { if (Broken || _next == null && !_due) return false; Step(now, false); return _next != null; }

    private static void Step(float now, bool waited)
    {
        if (Broken) return;
        try
        {
            if (_next == null) { if (!_due || ClubOurs.Club == null || ClubOurs.Team == null || ClubOurs.Human == null) return; _due = false; _next = Start(now); }
            var r = _next; if (!r.A.Empty) { if (waited) r.A.Pump(Idle.ForPage(3)); else if (Idle.Take(now, out long until)) r.A.Pump(until); }
            if (!r.A.AllIn && now - r.Since < (r.Last ? CapLast : Cap)) return;
            if (!r.Last) { r.Last = true; r.Since = now; Requests(r); if (r.F.Asked.Count > 0) return; }
            Done(r, now);
        }
        catch (Exception e)
        {
            _faults++; _next?.A.End(); _next = null; Version++;
            Out.Line($"clubboard: {(Broken ? "off for this session, FM's page behind the button" : "a fault")}: {Hover.FirstLine(e.Message)} {ClubPage.Where(e)}");
        }
    }

    private static Reading Start(float now)
    {
        TypedValue club = ClubOurs.Club, team = ClubOurs.Team, human = ClubOurs.Human; var r = new Reading { From = now, Since = now, Club = club }; var a = r.A; var f = r.F;
        if (_now != null && Facts == null) { _now.A.End(); _now = null; Version++; }
        a.At = ClubAsk.PlaceOf(club, team, null, true, null, ("viewid", TypedValue.Create(0)), ("actionssection", TypedValue.Create(0)), ("isonmainscreen", TypedValue.Create(true)));
        a.Num(team, TC + "BoardVisionGrade", n => f.Grade = FeedbackRule.Board(n));
        a.Words(team, TC + "BoardVisionString", s => f.Says = s);
        Points(a, team, "BoardFeedbackHighlights", f, true); Points(a, team, "BoardFeedbackCriticism", f, false);
        RecruitRead.Cash(a, club, "TransferBudget", d => r.Cash = d);
        a.Text(club, "RemainingWageBudgetWithText", s => { f.Wages = s; r.Sign = ContractPlan.ParseMoney(s).Sym ?? r.Sign; });
        a.Ask(club, "BoardRequestSpeakTo", v => r.Speak = v.Get());
        a.List(human, "ControlPanelActions", rows =>
        {
            foreach (var row in rows) a.Ask(row, "ActionID", v =>
            {
                double n = ClubAsk.Number(v); string s = double.IsNaN(n) ? v.AsString() ?? "" : ""; r.Bar++;      // its number, or its name
                if (n == MakeRequest || s.EndsWith("MakeBoardRequest", StringComparison.Ordinal)) r.Ask = row.Get(); else if (n == ViewAdvice || s.EndsWith("ClubViewAdvice", StringComparison.Ordinal)) r.Advise = row.Get();
            });
        }, most: 24);
        // a club that has asked for nothing may have no list at all: it has asked for nothing only where FM's count says so too
        bool none = false; double count = double.NaN; void Nothing() { if (none && count == 0) f.AskedIn = true; }
        a.Num(club, "BoardRequestsCount", n => { count = n; Nothing(); });
        a.Ask(club, "BoardRequestsByYear", v =>
        {
            if (Fm.AsList(v) is not { } l) { none = true; Nothing(); return; }
            f.AskedIn = true; r.Rows.Clear();
            for (int i = 0, n = Math.Min(Fm.N(l), MostYears); i < n; i++) if (Fm.AsTyped(l[i]) is { } y) a.List(y, "BoardRequests", rows =>
            {
                foreach (var row in rows) { var q = new Row { Src = row, At = r.Rows.Count }; r.Rows.Add(q); a.Ask(row, "StartDate", v => q.Made = TransferPlan.DateOf(ClubAsk.Str(v))); }
            }, most: Most * 2);
        });
        return r;
    }

    private static void Points(ClubAsk a, TypedValue team, string path, BoardFacts f, bool good) => a.Ask(team, TC + path, v =>
    {
        var l = Fm.AsList(v); if (l == null) return; f.Points.RemoveAll(q => q.Good == good);
        for (int i = 0, n = Math.Min(Fm.N(l), 8); i < n; i++) if (ClubAsk.Whole(Fm.AsTyped(l[i])) is { Length: > 0 } s && !f.Points.Exists(q => q.Text == s)) f.Points.Add((s, good));
    });

    // The newest of the requests made, now that it is known when each was
    private static void Requests(Reading r)
    {
        var a = r.A;
        foreach (var q in r.Rows.OrderByDescending(q => BoardRule.Number(q.Made)).ThenBy(q => q.At).Take(Most))
        {
            var to = new BoardAsk { Made = q.Made }; r.F.Asked.Add(to);
            a.Text(q.Src, "Name", s => to.Name = s);
            a.Num(q.Src, "Status", n => { r.States.Add(n); to.Result = BoardRule.Result(n); if (n is >= 0 and < BoardRule.States) to.Said = Told(BoardRule.Words + (int)n); });
            a.Words(q.Src, "Outcome", s => to.Came = s);
            a.Ask(q.Src, "EndDate", v => to.Over = TransferPlan.DateOf(ClubAsk.Str(v)));
        }
    }
    private static string Told(int id) { try { return ClubRead.Said(Fm.Text(new TranslationID { GameID = id }.GetTranslatedString() ?? "")); } catch { return ""; } }

    private static void Done(Reading r, float now)
    {
        _next = null; var f = r.F;
        if (!double.IsNaN(r.Cash) && r.Sign != "") f.Budget = RecruitRule.Money(r.Cash, r.Sign);
        f.Asked.RemoveAll(q => q.Name == ""); foreach (var q in f.Asked) if (q.Said == "") q.Said = Or(q.Came); f.Points.Sort((x, y) => y.Good.CompareTo(x.Good)); Acts(r);
        bool other = _now == null || BoardRule.Sign(f) != BoardRule.Sign(_now.F), less = other && _now != null && BoardRule.Less(f, _now.F);
        if (_now == null || other && !less)
            Note($"read in {(now - r.From) * 1000:0} ms, {r.A.Count} asks: grade {f.Grade}, {f.Points.Count(q => q.Good)} praised, {f.Points.Count(q => !q.Good)} blamed, {(f.Budget == "" ? "no transfer budget" : "a transfer budget")}, {(f.Wages == "" ? "no wage budget" : "a wage budget")}, "
                + $"{(f.AskedIn ? r.Rows.Count.ToString() : "no answer on")} requests made (how the newest stand: {string.Join(" ", r.States.Select(n => n.ToString("0")))}), request list from {(r.Ask != null ? "FM's bar" : r.Speak != null ? "Club Vision" : "FM's block alone")}, {r.Bar} things in the bar, advice from {(r.Advise != null ? "FM's bar" : "FM's action alone")}; not answered: {r.A.Missing}");
        if (_looks == 0 && (less || _now == null && (f.Grade == 0 || !f.AskedIn))) { _looks = 38; _dueAt = now + 5f; }      // FM leaves asks unanswered in the first seconds after a load: asked again
        // the same again: the one on show stays, and with it what FM's buttons on the page are made from
        if (!other || less) { r.A.End(); return; }
        if (_now != null) { f.Advice = _now.F.Advice; if (_looks > 0) _looks = Math.Max(_looks, 30); }      // what was waited for is there: two or three looks more, for what comes with it
        _now?.A.End(); _now = r; Version++;
    }

    // FM's own to press
    private static void Acts(Reading r)
    {
        var f = r.F; int n = ++_turn; object club = ClubOurs.Club.Get();
        (string, object)[] With() => new (string, object)[] { ("human", ClubOurs.Human), ("team", ClubOurs.Team), ("club", ClubOurs.Club), ("teamcontainer", ClubOurs.Club), ("viewid", TypedValue.Create(0)), ("actionssection", TypedValue.Create(0)) };
        var ask = new FmAct { Own = Vision, On = club, For = "club", In = "MakeBoardRequestButton", With = With() };
        if (r.Speak != null) ask = new FmAct { Own = SpeakTo, On = r.Speak, For = "speakto", With = With(), Else = ask };
        if (r.Ask != null) ask = new FmAct { Own = Bar, On = r.Ask, For = "action", With = With(), Else = ask };
        for (var q = ask; q != null; q = q.Else) { q.Key = $"board ask {n}"; q.Instead = "fm"; } f.Ask = ask;
        var advise = new FmAct { Id = ViewAdvice, On = club, For = "club", Told = "board advice", With = With() };
        if (r.Advise != null) advise = new FmAct { Own = Bar, On = r.Advise, For = "action", With = With(), Else = advise };
        for (var q = advise; q != null; q = q.Else) { q.Key = $"board advice {n}"; q.Heard = s => { if (_now?.F == f && BoardRule.Counted(s) is >= 0 and var c && c != f.Advice) { f.Advice = c; Version++; } }; } f.Advise = advise;
        f.Adjust = new FmAct { Id = RecruitDraw.Do.Budgets, On = club, Told = "board budgets", Key = $"board budgets {n}" };
    }
}
