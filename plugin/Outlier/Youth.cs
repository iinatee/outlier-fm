using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;

namespace Outlier;

// Squad > Youth Setup > Overview (0.7.85, from the 0.7.82 and 0.7.84 runs: First Team Candidates held one player and
// about 510 of the panel's 573 units stood empty). FM's list is the staff's recommendations, short at most clubs; Nathan
// (14 Dec 15:22): sparse screens still need fixing, with layouts that work full or sparse. Under a short list the room
// left now shows the club's youth teams this season in a box (the match-up's KEY PLAYERS look): a chip per team (its
// players, average age and the average rating of those who have played), then its players ranked on average rating
// (YouthRank: three games or more; equal ratings share a place), then the rest of the youth players greyed, most games
// first, so a season with few games still fills the box. FM's list keeps the height its header and rows need; with a
// long list, or too little room for three rows, the panel stays FM's own. The youth teams are FM's own (the club's
// YouthTeams, as FM's youth block binds them; the club's other teams where that gives none); every figure is FM's: the
// players' average rating and appearances this season, all competitions (the paths Loans reads). Names are FM's links
// (a click opens the player).
//
// Code review of 0.7.85 (before any run): FM's VirtualisedList stretches its content container to the viewport (dump
// v1yth2: #unity-content-container 515.8 tall, its inline min-height 60.4 = the rows), so the rows' height is the
// container's min-height (or #View's height), never its layout; FM's switch makes only the case it shows, so the case is
// looked for again at each look; the asks go out from Tick within 1.5 ms a frame; the box is made a part a frame and its
// rows within 1 ms a frame, hidden, and shown (faded in) once filled; the figures are read again after a Continue or a
// match (FM plays the youth games then), while the panel shows only once FM has filled the screen (Calm).
internal static class Youth
{
    // ---------------------------------------------------------------- reading FM's youth teams

    private sealed class TeamRead { public string Name = ""; public int Players = -1; }
    private sealed class Read
    {
        public readonly YouthRank.P P = new();
        public TeamRead T;
        public bool Named, Aged, Counted;
        public readonly float[] Rating = { float.NaN, float.NaN, float.NaN }, Apps = { float.NaN, float.NaN, float.NaN };
        public readonly string[] AppsText = new string[3];
        public readonly bool[] GotApps = new bool[3], GotRating = new bool[3];
    }
    private sealed class TeamSum { public string Tag = ""; public int Players, OnLoan; public float Age = float.NaN, Rating = float.NaN; }
    // 0.7.86 (0.7.85 run, L4: a youth player out on loan was listed under his youth team with the loan club's games): the
    // club's players out on loan, as FM's loans tiles bind them (Club.PlayersOutOnLoan), each one's name (with FM's link,
    // which names the person) and loan club
    private sealed class LoanRead { public string Raw = "", Name = "", Club = ""; public bool Named, Clubbed, Counted; }

    // all competitions this season first (FM's combined row), as Loans asks them
    private static readonly string[] RatingPaths = { "SeasonStatsCombinedRow.AverageRating", "SeasonStatsSelectedCompetitionsData.AverageRating", "SeasonStats.AverageRating" };
    private static readonly string[] AppsPaths = { "SeasonStatsCombinedRow.Appearances", "SeasonStatsSelectedCompetitionsData.Appearances", "SeasonStats.Appearances" };
    private const string ClubTeam = "game.GameCurrentManagerClubTeam";
    private const double AskMs = 1.5, BuildMs = 1.0;
    private const float Gap = 14f, Refresh = 120f, ReadFor = 12f, FastFor = 1f;
    private const int MaxTeams = 8, MaxPlayers = 60;

    private static readonly List<TeamRead> Teams = new();
    private static readonly List<Read> Reads = new();
    private static readonly Queue<(TeamRead T, TypedValue X)> TeamAsk = new();
    private static readonly Queue<(Read R, TypedValue X)> ToAsk = new();
    private static readonly List<LoanRead> LoanReads = new();
    private static readonly Queue<(LoanRead L, TypedValue X)> LoanAsk = new();
    private static int _loansWanted = -1, _loansAnswered;   // -1: FM's loans list not answered yet
    private static string _loansNote = "";
    // the youth table waits at most this long from the read's start for the loans (else it shows without the marks)
    private const float LoanWait = 2f;
    private const int MaxLoans = 150;
    private static readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> Handles = new();
    private static string _club = "", _source = "";
    private static int _gen, _teamsWanted = -1, _teamsDone, _answered, _empty;
    private static bool _reading, _done, _stale, _fallbackAsked, _fallbackNow;
    private static float _startedAt = -999f, _lastAns, _readAt = -999f;

    // what the last read found (kept between visits, dropped with the save)
    private static List<YouthRank.Line> _lines = new();
    private static readonly List<TeamSum> Sums = new();
    private static int _ver, _ranked, _total, _min = YouthRank.MinApps;

    private static int _notes, _fails, _failNotes;
    private static void Note(string s) { if (_notes++ < 40) Out.Line("youth: " + s); }
    private static float Now => Time.realtimeSinceStartup;

    public static void NewSave()
    {
        Drop();
        _done = _stale = false;
        _lines = new List<YouthRank.Line>();
        Sums.Clear();
        _ranked = _total = 0; _min = YouthRank.MinApps;
        _club = "";
        _readAt = -999f;
        _ver++;
    }

    // A Continue or a match: FM plays the youth teams' games then, so the figures are read again (while the panel is on
    // screen: once FM has filled the screen; else at the next visit).
    public static void Stale(string why)
    {
        if (!_done && !_reading) return;
        if (!_stale) Note($"figures out of date ({why}): read again");
        _stale = true;
    }

    private static void Drop()
    {
        _gen++;   // answers to an earlier read are let go (each callback holds the read's number)
        Fm.Release(Handles);
        TeamAsk.Clear(); ToAsk.Clear(); Reads.Clear(); Teams.Clear();
        LoanAsk.Clear(); LoanReads.Clear();
        _reading = false; _fallbackAsked = _fallbackNow = false;
        _teamsWanted = -1; _teamsDone = _answered = _empty = 0;
        _loansWanted = -1; _loansAnswered = 0; _loansNote = "";
    }

    private static void Start(float now, string why)
    {
        Drop();
        int g = _gen;
        _reading = true; _stale = false; _startedAt = _lastAns = now; _source = "";
        Fm.Once(ClubTeam + ".Name", v => { if (g == _gen) { var s = NameOf(v); if (s.Length > 0) _club = s; } });
        Fm.Once(ClubTeam + ".Club.YouthTeams", v => { if (g == _gen) GotTeams(v, "YouthTeams"); });
        Fm.Once(ClubTeam + ".Club.PlayersOutOnLoan", v => { if (g == _gen) GotLoans(v); });   // 0.7.86 (L4)
        Note($"reading the youth teams ({why})");
    }

    private static string NameOf(TypedValue v)
    {
        try
        {
            var s = Fm.Text(v?.AsString() ?? "");
            return s.Length == 0 || s.StartsWith("FM.", StringComparison.Ordinal) ? "" : s;
        }
        catch { return ""; }
    }

    // FM's list of teams: each team's name and players are asked from Pump (not inside FM's answer)
    private static void GotTeams(TypedValue v, string src)
    {
        if (!_reading || _teamsWanted >= 0) return;
        var l = Fm.AsList(v);
        int n = Math.Min(Fm.N(l), MaxTeams);
        if (n == 0)
        {
            _empty++;
            if (src == "YouthTeams") _fallbackNow = true;   // the club's other teams are asked at once
            Note($"{src}: no teams ({Fm.Cls(v?.Get())})");
            return;
        }
        _source = src;
        _teamsWanted = n;
        _lastAns = Now;
        for (int i = 0; i < n; i++)
        {
            var t = Fm.AsTyped(l[i]);
            if (t == null) { _teamsDone++; continue; }
            var tr = new TeamRead();
            Teams.Add(tr);
            TeamAsk.Enqueue((tr, t));
        }
    }

    private static void AskTeam(TeamRead tr, TypedValue t)
    {
        int g = _gen;
        bool gotName = false, gotPlayers = false;
        Handles.Add(Fm.Request(t, "Name", v =>
        {
            if (g != _gen || gotName) return;
            var s = NameOf(v);
            if (s.Length == 0) return;
            gotName = true; tr.Name = s; _lastAns = Now;
        }));
        Handles.Add(Fm.Request(t, "Players", v =>
        {
            if (g != _gen || gotPlayers) return;   // a team's list counted once (FM may answer again)
            gotPlayers = true;
            var pl = Fm.AsList(v);
            int np = Math.Min(Fm.N(pl), MaxPlayers);
            for (int j = 0; j < np; j++)
            {
                var x = Fm.AsTyped(pl[j]);
                if (x == null) continue;
                var r = new Read { T = tr };
                Reads.Add(r);
                ToAsk.Enqueue((r, x));   // asked from Pump, within its time a frame
            }
            tr.Players = np;
            _teamsDone++;
            _lastAns = Now;
        }));
    }

    // 0.7.86 (L4): FM's list of the club's players out on loan: each one's name and loan club asked from Pump
    private static void GotLoans(TypedValue v)
    {
        if (!_reading || _loansWanted >= 0) return;
        var l = Fm.AsList(v);
        int n = Math.Min(Fm.N(l), MaxLoans);
        _loansWanted = n;
        if (l == null) _loansNote = $"FM's loans list read as {Fm.Cls(v?.Get())}";
        for (int i = 0; i < n; i++)
        {
            var x = Fm.AsTyped(l[i]);
            if (x == null) { _loansWanted--; continue; }
            var lr = new LoanRead();
            LoanReads.Add(lr);
            LoanAsk.Enqueue((lr, x));
        }
        _lastAns = Now;
    }

    private static void AskLoan(LoanRead lr, TypedValue x)
    {
        int g = _gen;
        Handles.Add(Fm.Request(x, "Name", v =>
        {
            if (g != _gen || lr.Named) return;
            string raw;
            try { raw = v?.AsString() ?? ""; } catch { return; }
            var s = Fm.Text(raw);
            if (s.Length == 0 || s.StartsWith("FM.", StringComparison.Ordinal)) return;
            lr.Named = true; lr.Raw = raw; lr.Name = s;
            LoanCheck(lr);
        }));
        Handles.Add(Fm.Request(x, "LoanReport.LoanClub.Name", v =>
        {
            if (g != _gen || lr.Clubbed) return;
            var s = NameOf(v);
            if (s.Length == 0) return;   // not answered yet, as names (review of 0.7.86); LoanWait bounds the wait
            lr.Clubbed = true; lr.Club = s;
            LoanCheck(lr);
        }));
    }

    private static void LoanCheck(LoanRead lr)
    {
        _lastAns = Now;
        if (!lr.Counted && lr.Named && lr.Clubbed) { lr.Counted = true; _loansAnswered++; }
    }

    private static void Pump(float now)
    {
        // ".Club.Teams" (every team of the club) where YouthTeams gives nothing; the first team is left out by name
        if (_teamsWanted < 0 && !_fallbackAsked && (_fallbackNow || now - _startedAt > 2f))
        {
            _fallbackAsked = true;
            int g = _gen;
            Fm.Once(ClubTeam + ".Club.Teams", v => { if (g == _gen) GotTeams(v, "Teams"); });
        }
        if (TeamAsk.Count + ToAsk.Count + LoanAsk.Count > 0)
        {
            long t0 = Stopwatch.GetTimestamp(), until = t0 + (long)(Stopwatch.Frequency * AskMs / 1000.0);
            bool first = true;
            while (TeamAsk.Count > 0 && (first || Stopwatch.GetTimestamp() < until)) { first = false; var (tr, t) = TeamAsk.Dequeue(); AskTeam(tr, t); }
            // 0.7.86 (L4): the club's loanees before the youth players (two asks each, against eight): LoanWait counts
            // from the start of the read, so they are asked first
            while (LoanAsk.Count > 0 && (first || Stopwatch.GetTimestamp() < until)) { first = false; var (lr, x) = LoanAsk.Dequeue(); AskLoan(lr, x); }
            while (ToAsk.Count > 0 && (first || Stopwatch.GetTimestamp() < until)) { first = false; var (r, x) = ToAsk.Dequeue(); Ask(r, x); }
            Step("asking FM", t0);
        }
        bool listed = _teamsWanted >= 0 && _teamsDone >= _teamsWanted && TeamAsk.Count == 0 && ToAsk.Count == 0;
        bool answered = listed && _answered >= Reads.Count;
        bool none = _teamsWanted < 0 && _fallbackAsked && _empty >= 2;   // neither list has a team
        // 0.7.86 (L4): and the loans in (every loanee named, with a club or FM's word that there is none), or LoanWait over
        bool loans = _loansWanted >= 0 && LoanAsk.Count == 0 && _loansAnswered >= _loansWanted || now - _startedAt > LoanWait;
        if ((answered && now - _lastAns > 0.3f || listed && now - _lastAns > 1.5f) && loans || none || now - _startedAt > ReadFor)
        {
            long t1 = Stopwatch.GetTimestamp();
            Finish(now);
            Step("the read's end", t1);
        }
    }

    private static void Ask(Read r, TypedValue x)
    {
        int g = _gen;
        Handles.Add(Fm.Request(x, "Name", v =>
        {
            if (g != _gen || r.Named) return;
            string raw;
            try { raw = v?.AsString() ?? ""; } catch { return; }
            var s = Fm.Text(raw);
            if (s.Length == 0 || s.StartsWith("FM.", StringComparison.Ordinal)) return;
            r.Named = true; r.P.Name = s; r.P.Raw = raw; r.P.Who = x;
            Check(r);
        }));
        Handles.Add(Fm.Request(x, "Age", v =>
        {
            if (g != _gen || r.Aged) return;
            var a = Fm.Num(v);
            if (a == null || double.IsNaN(a.Value)) return;
            r.Aged = true; r.P.Age = (float)a.Value;
            _lastAns = Now;
        }));
        for (int i = 0; i < RatingPaths.Length; i++)
        {
            int k = i;
            Handles.Add(Fm.Request(x, RatingPaths[k], v =>
            {
                if (g != _gen || v == null || r.GotRating[k]) return;
                var n = Fm.Num(v);
                float f = n != null && !double.IsNaN(n.Value) ? (n.Value > 0 ? (float)n.Value : float.NaN) : YouthRank.Rating(TextOf(v));
                r.GotRating[k] = true; r.Rating[k] = f;   // answered, rated or not ("-" for a player with no game)
                Check(r);
            }));
            Handles.Add(Fm.Request(x, AppsPaths[k], v =>
            {
                if (g != _gen || v == null || r.GotApps[k]) return;
                var n = Fm.Num(v);
                string s = TextOf(v);
                bool num = n != null && !double.IsNaN(n.Value);
                float f = num ? (float)n.Value : YouthRank.Apps(s);
                if (float.IsNaN(f)) return;
                r.GotApps[k] = true; r.Apps[k] = f; r.AppsText[k] = num ? f.ToString("0", CultureInfo.InvariantCulture) : s;
                Check(r);
            }));
        }
    }

    // A player counts as answered once named with a source's appearances and rating (a counter: never a walk of every
    // read each frame)
    private static void Check(Read r)
    {
        _lastAns = Now;
        if (r.Counted || !r.Named) return;
        for (int k = 0; k < 3; k++)
            if (r.GotApps[k] && r.GotRating[k]) { r.Counted = true; _answered++; return; }
    }

    private static string TextOf(TypedValue v) { try { return Fm.Text(v?.AsString() ?? ""); } catch { return ""; } }

    private static void Finish(float now)
    {
        _reading = false; _done = true; _readAt = now;
        Fm.Release(Handles);
        TeamAsk.Clear(); ToAsk.Clear();
        // a player's appearances and rating from the same source: the first (combined row first) with a rating, else the
        // first with appearances; a player FM named but gave no figures is listed unranked
        var all = new List<YouthRank.P>();
        var byTeam = new Dictionary<TeamRead, List<YouthRank.P>>();
        // ".Club.Teams" lists the first team too, known by its name (the club's): a team whose name never came, or every
        // team when the club's name never came, is left out (second review: never the first team as a youth team)
        bool viaTeams = _source == "Teams";
        bool Skip(TeamRead t) => viaTeams && (_club.Length == 0 || t.Name.Length == 0 || t.Name == _club);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var r in Reads)
        {
            if (!r.Named || Skip(r.T)) continue;
            if (!seen.Add(r.P.Raw.Length > 0 ? r.P.Raw : r.P.Name + "\u0001" + r.T.Name)) continue;   // once, in the first team listing them
            int k = -1;
            for (int i = 0; i < 3 && k < 0; i++) if (r.GotApps[i] && !float.IsNaN(r.Rating[i])) k = i;
            for (int i = 0; i < 3 && k < 0; i++) if (r.GotApps[i]) k = i;
            r.P.Apps = k >= 0 ? r.Apps[k] : float.NaN;
            r.P.AppsText = k >= 0 ? r.AppsText[k] ?? "" : "";
            r.P.Rating = k >= 0 ? r.Rating[k] : float.NaN;
            r.P.Team = r.T.Name;
            all.Add(r.P);
            if (!byTeam.TryGetValue(r.T, out var list)) byTeam[r.T] = list = new List<YouthRank.P>();
            list.Add(r.P);
        }
        // 0.7.86 (L4): who of them is out on loan (their games and rating are the loan club's)
        var loanees = new List<YouthRank.Loanee>(LoanReads.Count);
        foreach (var lr in LoanReads) if (lr.Named) loanees.Add(new YouthRank.Loanee(lr.Raw, lr.Name, lr.Club));
        var (byLink, byName) = YouthRank.MarkLoans(all, loanees);
        int named = 0;
        foreach (var lr in LoanReads) if (lr.Named) named++;
        string how = byName > 0 ? $" ({byName} by name: no link matched)" : byLink > 0 ? " (by link)" : "";
        string loanLine = _loansWanted < 0 ? $"FM's loans list not answered in {now - _startedAt:0.0} s: nobody marked as on loan"
            : $"{byLink + byName} out on loan{how}; FM's loans list {_loansWanted}, {named} named, {_loansAnswered} with their loan club" +
              (_loansAnswered < _loansWanted ? $" (the rest not answered in {now - _startedAt:0.0} s)" : "") +
              (_loansNote.Length > 0 ? "; " + _loansNote : "");
        _lines = YouthRank.Table(all);
        _ranked = _lines.Count(l => l.Place > 0);
        _min = YouthRank.MinGames(all);
        _total = _lines.Count;
        Sums.Clear();
        foreach (var t in Teams)
        {
            if (t.Players <= 0 || Skip(t)) continue;
            var ps = byTeam.TryGetValue(t, out var l) ? l : new List<YouthRank.P>();
            var (age, rating, onLoan) = YouthRank.TeamSums(ps);   // 0.7.86: the rating of those who played for the club
            Sums.Add(new TeamSum { Tag = YouthRank.Tag(t.Name, _club), Players = t.Players, OnLoan = onLoan, Age = age, Rating = rating });
        }
        _ver++;
        _next = 0;   // the panel looks at the new read in this frame (its texts are measured from the next)
        _finishFrame = _frame;
        var first = _lines.Count > 0 && _lines[0].Place > 0 ? _lines[0].P : null;
        Note($"read {Reads.Count} players of {Teams.Count} teams from {(_source.Length > 0 ? _source : "no list")} in {now - _startedAt:0.0} s " +
             $"({_answered} answered): {_total} listed ({string.Join(", ", Sums.Select(s => $"'{s.Tag}' {s.Players}"))}), {_ranked} ranked ({_min}+ games)" +
             (first != null ? $", first {first.Name} {first.Rating:0.00} ({first.AppsText}, {YouthRank.TeamCell(first, _club)})" : "") + "; " + loanLine);
    }

    // ---------------------------------------------------------------- the panel

    private sealed class RowUi
    {
        public VisualElement Row, NameCell;
        public Label Place, Team, Age, Apps, Rating;
        public string Raw, Name;
        public bool On, Ranked;
        public float H = -1f, NameB = YouthRank.CellBasis[1], TeamB = YouthRank.CellBasis[2];
        public Color RatCol, TeamCol;
    }
    private sealed class ColUi
    {
        public VisualElement Col;
        public Label HName, HTeam;   // the heads of the name and team cells (their widths follow the fit's)
        public float NameB = YouthRank.CellBasis[1], TeamB = YouthRank.CellBasis[2];
        public readonly List<RowUi> Rows = new();
    }

    // the cells' heads and alignment (their widths and shares of a row's spare width: YouthRank.CellBasis, CellGrow)
    private static readonly (string Head, bool Right)[] Cells =
        { ("#", true), ("Player", false), ("Team", false), ("Age", true), ("Apps", true), ("Av Rat", true) };

    private static VisualElement _host, _inner, _sw, _has, _none, _vp, _view, _cc, _box, _chips;
    private static StreamedListView _list;
    private static Label _scope;
    private static readonly ColUi[] Cols = new ColUi[2];
    private static int _part, _stamp, _fillStamp = -1, _fillPass = -1, _fillIdx, _fitVer = -1, _ratVer = -1, _chipsVer = -1, _fills, _fillFrames;
    private static bool _want, _changed, _boxOn, _filledOnce, _fresh, _broken, _measured, _toldUnmeasured, _rulersMadeOnce;
    private static float _next, _fastUntil, _attachedAt, _needed, _room, _width, _swH = -1f, _boxH = -1f;
    private static double _fillMs, _makeMs;
    private static YouthRank.Layout _fit;
    private static string _why = "", _offWhy = "";

    // Slots finds FM's #recommendationsOverview (the First Team Candidates part of the youth block) as a screen opens.
    public static void Slot(VisualElement ro)
    {
        if (ro == null || _broken || (_host != null && _host.Pointer == ro.Pointer)) return;
        Detach();
        _host = ro;
        _fresh = true;
        _measured = _toldUnmeasured = false;
        _attachedAt = Now;
        _next = 0;
        _fastUntil = Now + FastFor;   // looked at every frame for a second (FM lays the list out over a few frames)
        _why = _offWhy = "";
        Note($"candidates panel found ({(_done ? $"{_total} youth players read {Now - _readAt:0} s ago{(_stale ? ", out of date" : "")}" : _reading ? "reading" : "not read yet")})");
    }

    public static void Tick(float now)
    {
        _steps = 0;
        _frame++;
        try { Steps(now); }
        finally { if (_steps > 0) SlowFrame(); }
    }

    private static void Steps(float now)
    {
        if (_reading) Pump(now);
        if (_host == null) return;
        if (_want && !_reading && Pending())   // never in a frame the read asks FM (second review: 1.5 + 1.2 ms)
        {
            _workFrame = _frame;
            try { Work(); }
            catch (Exception e) { Fail("build", e); return; }
        }
        try { Measure(now, _reading); }   // while a read asks FM: the widths kept from before only (no call into the game)
        catch (Exception e) { Fail("measure", e); return; }
        if (now < _next) return;
        _next = now < _fastUntil ? 0f : now + 0.25f;
        if (_host.panel == null) { Detach(); return; }
        long t0 = Stopwatch.GetTimestamp();
        try { Layout(now, ref t0); }
        catch (Exception e) { Fail("layout", e); }
        Step("looking at FM's panel", t0);   // 0.7.88: what is left of the look after the parts it marks itself
    }

    // 0.7.87 (0.7.86 run, Y2: the youth part took 4.0 ms in one frame at the first visit, and which step was not known): a
    // frame whose youth steps take over SlowMs is named in the log, step by step, each marked when it was that step's first
    // run this session (6 lines a session). Plain arrays: no generic code of its own to compile in a game frame.
    private const double SlowMs = 2.0;
    private const int MaxSteps = 12;   // 0.7.88: 12 (the look marks up to three parts of its own)
    private static readonly string[] StepWhat = new string[MaxSteps];
    private static readonly double[] StepMs = new double[MaxSteps];
    private static readonly bool[] StepFirst = new bool[MaxSteps];
    private static readonly HashSet<string> StepsRun = new(StringComparer.Ordinal);
    private static int _steps, _slowNotes;

    // 0.7.88 (Y2): a part of the look named on its own; the look's own step counts from here
    private static void Mark(string what, ref long t)
    {
        Step(what, t);
        t = Stopwatch.GetTimestamp();
    }

    private static void Step(string what, long t0)
    {
        if (_steps >= MaxSteps) return;
        StepWhat[_steps] = what; StepMs[_steps] = Ms(t0); StepFirst[_steps] = StepsRun.Add(what);
        _steps++;
    }

    private static void SlowFrame()
    {
        if (_slowNotes >= 6) return;
        double sum = 0;
        for (int i = 0; i < _steps; i++) sum += StepMs[i];
        if (sum <= SlowMs) return;
        _slowNotes++;
        var sb = new System.Text.StringBuilder($"youth: slow frame, {sum:0.0} ms in its steps: ");
        for (int i = 0; i < _steps; i++)
            sb.Append(i > 0 ? ", " : "").Append(StepWhat[i]).Append(' ').Append(StepMs[i].ToString("0.0", CultureInfo.InvariantCulture))
              .Append(" ms").Append(StepFirst[i] ? " (first run)" : "");
        Out.Line(sb.ToString());
    }

    // An error leaves FM's panel as FM made it; after three, the panel is off for the session.
    private static void Fail(string where, Exception e)
    {
        if (_failNotes++ < 6) Out.Line($"youth: {where}: {e.GetType().Name}: {Hover.FirstLine(e.Message)}");   // its own budget (second review)
        try { Detach(); } catch { }
        if (++_fails >= 3) { _broken = true; Note("left off for the session after three errors"); }
    }

    private static void Detach()
    {
        // FM's switch gets its own height back and the box goes, whether or not the panel is still on screen (FM may put
        // the same elements back later)
        RestoreSw();
        DropBox();
        _host = _inner = _sw = _has = _none = _vp = _view = _cc = null;
        _list = null;
    }

    // The box and what was made in it go (made again, a part a frame, where it is wanted).
    private static void DropBox()
    {
        try { _box?.RemoveFromHierarchy(); } catch { }
        _box = _chips = _grid = null; _scope = null;
        Cols[0] = Cols[1] = null;
        _part = 0; _fillStamp = _fillPass = -1; _fillIdx = 0; _fitVer = -1; _chipsVer = -1;
        _want = _boxOn = _filledOnce = false;
        _boxH = -1f;
        _fit = default;
        DropRulers();
    }

    private static void RestoreSw()
    {
        if (!_changed) return;
        _changed = false;
        _swH = -1f;
        try { if (_sw != null) { _sw.style.height = StyleKeyword.Null; _sw.style.flexShrink = StyleKeyword.Null; } } catch { }
    }

    // The panel is FM's own (said in the log when the reason, key, changes; not for each unit FM's layout moves).
    private static void Off(string key, string why)
    {
        _want = false;
        RestoreSw();
        if (_boxOn) { try { _box.style.display = DisplayStyle.None; } catch { } _boxOn = false; }
        if (key != _offWhy) { _offWhy = key; Note("FM's panel as it is: " + why); }
    }

    // Second review: a visit that cannot measure FM's panel says so once (after 2 s), naming what it found. Tell first:
    // the line is made (and FM's sizes read for it) only when it is written.
    private static bool Tell(float now) => !_measured && !_toldUnmeasured && now - _attachedAt >= 2f;

    private static void Unmeasured(float now, string what)
    {
        _toldUnmeasured = true;
        Note($"FM's panel not measured after {now - _attachedAt:0.0} s: {what}");
    }

    private static void Layout(float now, ref long t)
    {
        if (!_host.areAncestorsAndSelfDisplayed) return;   // another view of the youth block: nothing to do until it shows
        if (_inner == null || _inner.panel == null)
        {
            // FM made the panel's column again: what was sized and made in the old one is let go
            RestoreSw();
            DropBox();
            _sw = _has = _none = _vp = _view = _cc = null; _list = null;
            _inner = _host.hierarchy.childCount > 0 ? _host.hierarchy[0] : null;
            if (_inner == null) { if (Tell(now)) Unmeasured(now, "the panel has no column"); return; }
            // a box left from an earlier visit of the same elements goes (one box, ever), and its measuring labels
            try { _inner.Q("OlrYouthTeams", (string)null)?.RemoveFromHierarchy(); } catch { }
            try { for (int i = 0; i < 8; i++) { var left = _inner.Q(RulerName, (string)null); if (left == null) break; left.RemoveFromHierarchy(); } } catch { }
        }
        if (_sw == null || _sw.panel == null)
        {
            RestoreSw();
            _sw = _has = _none = _vp = _view = _cc = null; _list = null;
            for (int i = 0; i < _inner.hierarchy.childCount && _sw == null; i++)
            {
                var c = _inner.hierarchy[i];
                if (c.name == "OlrYouthTeams" || c.name == RulerName) continue;
                if (c.ClassListContains("bindable-switch-element") || c.Q("HasCandidates", (string)null) != null || c.Q("NoCandidates", (string)null) != null) _sw = c;
            }
            if (_sw == null) { if (Tell(now)) Unmeasured(now, $"no switch among the column's {_inner.hierarchy.childCount} children"); return; }
        }
        Case();
        // the box's width: the column's inside (code review: its padding and border, if FM gives it any, are not the box's)
        float innerH = _host.layout.height - _inner.layout.y, top = _sw.layout.y, width = _inner.contentRect.width;
        if (float.IsNaN(innerH) || innerH <= 0f || float.IsNaN(width) || width <= 0f || float.IsNaN(top)) { if (Tell(now)) Unmeasured(now, $"sizes {innerH} x {width}, switch at {top}"); return; }
        // the height FM's list needs: its header and rows as FM lays them out, or the no-recommendations line
        float needed, part;
        int rows = 0;
        string key;
        if (_has != null && _has.areAncestorsAndSelfDisplayed)
        {
            bool finding = _vp == null || _vp.panel == null;
            bool laidOut = Rows(out needed, out rows, out part);
            if (finding) Mark("finding FM's list rows", ref t);   // 0.7.88 (Y2): its first run meets FM's list type
            if (!laidOut)   // rows not there or not laid out yet: the next look
            {
                if (Tell(now)) Unmeasured(now, $"FM's list: viewport {(_vp != null ? _vp.layout.height.ToString("0.0") : "none")}, content {(_cc != null ? "found" : "none")}, " +
                                $"#View {(_view != null ? _view.layout.height.ToString("0.0") : "none")}, {rows} rows of {part:0.0}, table {_has.layout.height:0.0}");
                return;
            }
            key = "has " + rows;
        }
        else if (_none != null && _none.areAncestorsAndSelfDisplayed)
        {
            part = TextNeed(_none);
            if (float.IsNaN(part) || part <= 0f) { if (Tell(now)) Unmeasured(now, $"FM's no-recommendations line measures {part}"); return; }
            needed = part + 10f;
            key = "none";
        }
        else { if (Tell(now)) Unmeasured(now, $"neither case shown (list {(_has != null ? "made" : "none")}, line {(_none != null ? "made" : "none")})"); return; }   // FM has not made the case yet
        _measured = true;
        bool making = !(On(_rulerS) && On(_rulerL) && On(_rulerT));
        Rulers();   // 0.7.87: made early, so they have had UI Toolkit's style pass by the time a read is in
        if (making)
        {
            Mark("making the measuring labels", ref t);
            // 0.7.88 (Y2: the first visit's look took 3.1 / 4.5 ms in the 0.7.87 runs, the labels' first making and the
            // read's start in one frame): the session's first making has a frame of its own; the next look, in the next
            // frame, goes on from here
            if (!_rulersMadeOnce) { _rulersMadeOnce = true; _next = 0f; return; }
        }
        float room = Mathf.Floor(innerH - top - needed - Gap);
        string What() => rows > 0 ? $"{rows} recommendation{(rows == 1 ? "" : "s")} (rows {part:0.0} units)" : $"no staff recommendations (FM's line {part:0.0} units)";
        if (!YouthRank.Fits(room))
        {
            Off("few " + key, $"{What()}: {Mathf.Max(0f, room):0} units under FM's list, too few for the youth table");
            return;
        }
        _offWhy = "";
        if (_why != key)
        {
            _why = key;
            Note($"{What()}: FM's list {needed:0.0} units, {room:0} x {width:0} units under it for the youth teams");
        }
        // read now on the first visit, again on a visit 2 min after the last read, and after a Continue or a match (while
        // the panel shows: once FM has finished filling the screen)
        bool old = _done && (_stale || _fresh && now - _readAt > Refresh);
        if (!_reading && (!_done || old) && (_fresh || !_done || !Calm.Busy))
        {
            Start(now, !_done ? "first visit" : _stale ? "after a Continue or a match" : $"last read {now - _readAt:0} s ago");
            Mark("starting the read", ref t);
        }
        _fresh = false;
        // second review: the box shows only the latest figures. On a visit, FM's panel stays as it is while a read is under
        // way (never the last read's figures first, then the new ones); a box already showing keeps its figures until the
        // new read is in, then is filled again in place.
        if (!_done || _reading && !_boxOn) { _want = false; return; }
        if (_total == 0) { Off("none read", "no youth team players read"); return; }   // (a read again says if that changed)
        // 0.7.87 (Y1, S3): the widths the names and team cells of the lines the box can show need, measured before the fit (a
        // box already showing keeps its figures and sizes until then: a frame or two)
        if (!Need(now, YouthRank.MostShown(room, _lines.Count))) { if (!_boxOn) _want = false; return; }
        _want = true;
        _needed = needed; _room = room; _width = width;
        var fit = YouthRank.Fit(width, room, _lines.Count, _needN + YouthRank.NameRoom, _needT);
        if (_fitVer != _ver || _ratVer != Ratings.Version || fit.Cols != _fit.Cols || fit.Per != _fit.Per || fit.Shown != _fit.Shown || Mathf.Abs(fit.RowH - _fit.RowH) > 0.05f
            || Mathf.Abs(fit.NameW - _fit.NameW) > 0.25f || Mathf.Abs(fit.TeamW - _fit.TeamW) > 0.25f)
        {
            _fit = fit; _fitVer = _ver; _ratVer = Ratings.Version; _stamp++;
        }
        if (_boxOn || _filledOnce && _fillStamp == _stamp) Apply();   // a box coming back shows once filled for its size
    }

    // ---------------------------------------------------------------- 0.7.87: the widths the texts need (Y1, S3)

    // Every name and team cell of the lines the box can show (YouthRank.Texts, longest first) is measured on hidden labels
    // in FM's column, in the box's type sizes. Names on two, the wider counting: one made as a name with a link is shown
    // (FM's text element with its .sitext style, KeyFindings.NameLink) and a plain label (a name with no link is one);
    // team cells on a plain label, as they are shown. A label measures in its own font only once UI Toolkit's style and
    // layout pass has reached it (code review: inline values are in its style at once, the font it inherits only after
    // that pass), so a label counts as ready once its layout is no longer NaN. A few texts a frame (MeasureMs), never in
    // the frame a read ends or the box is built in, and each text once a session (its width is kept). Measured again when
    // the read or the lines change (TextMeasure: the pure part). Not measured within TextMeasure.Wait of looks waiting for
    // them: the cells' usual widths, as in 0.7.86.
    private const string RulerName = "OlrYouthRuler";
    private const float NameSize = 12.5f, TeamSize = 12f;
    private const double MeasureMs = 0.5;
    private static TextElement _rulerS, _rulerL, _rulerT;
    private static float _needN = float.NaN, _needT = float.NaN;
    private static int _needVer = -1, _needMost = -1, _needNotes, _frame, _finishFrame = -1, _workFrame = -1, _jobFrames;
    private static double _jobMs;
    private static readonly TextMeasure Texts = new();
    // the measure Texts is given (static: no new delegate each frame)
    private static bool _rulersReady;
    private static long _measureUntil;
    private static readonly Func<int, string, float> MeasureOn = (kind, s) => !_rulersReady ? TextMeasure.NotReady
        : MeasureText(kind == 0 ? _rulerS : kind == 1 ? _rulerL : _rulerT, s);
    private static readonly Func<bool> MeasureTime = () => Stopwatch.GetTimestamp() < _measureUntil;

    // True once the widths for this read and these lines are known (NaN widths: not measured, Fit's usual widths).
    private static bool Need(float now, int most)
    {
        if (_needVer == _ver && _needMost == most) return true;
        if (!Texts.For(_ver, most))
        {
            Texts.Start(_ver, most, YouthRank.Texts(_lines, most, p => p.Name), YouthRank.Texts(_lines, most, p => YouthRank.TeamCell(p, _club)), now);
            _jobFrames = 0; _jobMs = 0;
        }
        bool over = Texts.Look(now, _reading);   // a read asking FM holds the wait (the labels are not used then)
        if (Texts.Done)
        {
            (_needN, _needT) = Texts.Widths();
            _needVer = _ver; _needMost = most;
            if (_needNotes++ < 4)
                Note($"the {most} lines the box can show: names up to {Texts.NameW:0.0} units ('{Texts.NameText}'; {Texts.NameS:0.0} in FM's name " +
                     $"style, {Texts.NameL:0.0} plain), team cells up to {Texts.Team:0.0} ('{Texts.TeamText}'); {Texts.Count} texts over {_jobFrames} " +
                     $"frame(s), {_jobMs:0.00} ms{(float.IsNaN(_needN) ? ": no widths, the cells' usual ones" : "")}");
            return true;
        }
        if (!over) return false;
        _needN = _needT = float.NaN;
        _needVer = _ver; _needMost = most;
        string got = $"{Texts.At} of {Texts.Count} texts{(Texts.Bad > 0 ? $", {Texts.Bad} measured as nothing" : "")}";
        Texts.Stop();   // given up: no more measuring for this read and these lines
        if (_needNotes++ < 4)
            Note($"names and team cells not measured in {TextMeasure.Wait:0} s ({got}, " +
                 $"labels {(On(_rulerS) && On(_rulerL) && On(_rulerT) ? (_rulersReady ? "ready" : "not styled yet") : "not in FM's column")}): the cells' usual widths");
        return true;
    }

    // Each frame: a few texts of the measuring under way (MeasureMs; texts measured before are taken as they were). Once
    // done, the panel looks at the widths at once. Only while the panel's looks wait for them (not while it is away);
    // keptOnly (a read is asking FM): only the widths kept from before, no label measured.
    private static void Measure(float now, bool keptOnly)
    {
        if (!Texts.Pending || now - Texts.LastLook > TextMeasure.Gap) return;
        if (_frame == _finishFrame || _frame == _workFrame) return;   // the frame has had its work
        long t0 = Stopwatch.GetTimestamp();
        _measureUntil = t0 + (long)(Stopwatch.Frequency * MeasureMs / 1000.0);
        _rulersReady = !keptOnly && Rulers();
        if (Texts.Step(MeasureOn, MeasureTime) > 0) { _jobFrames++; _jobMs += Ms(t0); }   // the frames that measured or took kept widths
        if (Texts.Done) _next = 0;
        Step("measuring names and team cells", t0);
    }

    // A text's width on a label (NaN: measured as nothing, or the measure failed).
    private static float MeasureText(TextElement ruler, string s)
    {
        try
        {
            float w = ruler.MeasureTextSize(s, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x;
            return float.IsNaN(w) || float.IsInfinity(w) || w <= 0f ? float.NaN : w;
        }
        catch { return float.NaN; }
    }

    // True when the three labels are in FM's column and have had UI Toolkit's style and layout pass. Made when not there
    // (ready from a later frame; a wait under way starts again then).
    private static bool Rulers()
    {
        if (On(_rulerS) && On(_rulerL) && On(_rulerT)) return Ready(_rulerS) && Ready(_rulerL) && Ready(_rulerT);
        RemoveRulers();
        if (_inner == null || _inner.panel == null) return false;
        _rulerS = Ruler(NameSize, true);
        _rulerL = Ruler(NameSize, false);
        _rulerT = Ruler(TeamSize, false);
        Texts.Restart(Now);
        return false;
    }

    private static bool On(VisualElement e) => e != null && e.panel != null;

    private static bool Ready(VisualElement e)
    {
        try { return !float.IsNaN(e.layout.width); }
        catch { return false; }
    }

    // Out of the column's flow, never drawn, never under the mouse; its own text stays empty (texts are measured by value).
    // si: FM's text element with its .sitext style and the weight NameLink gives it (a plain label inherits its weight, as
    // the box's plain labels do).
    private static TextElement Ruler(float size, bool si)
    {
        TextElement t = null;
        if (si) { try { t = new SIText(); } catch { t = null; } }
        if (t == null) t = new Label("");
        if (si) { t.AddToClassList("sitext"); t.style.unityFontStyleAndWeight = FontStyle.Normal; }
        t.name = RulerName;
        t.pickingMode = PickingMode.Ignore;
        var st = t.style;
        st.fontSize = size;
        st.marginLeft = 0; st.marginRight = 0; st.marginTop = 0; st.marginBottom = 0;
        st.paddingLeft = 0; st.paddingRight = 0; st.paddingTop = 0; st.paddingBottom = 0;
        st.position = Position.Absolute; st.left = 0; st.top = 0;
        st.visibility = Visibility.Hidden;
        st.whiteSpace = WhiteSpace.NoWrap;
        _inner.Add(t);
        return t;
    }

    private static void RemoveRulers()
    {
        try { _rulerS?.RemoveFromHierarchy(); } catch { }
        try { _rulerL?.RemoveFromHierarchy(); } catch { }
        try { _rulerT?.RemoveFromHierarchy(); } catch { }
        _rulerS = _rulerL = _rulerT = null;
    }

    // With the box (a visit's end, or FM's column made again): the labels go, and what was found for this read and its
    // lines (the widths kept per text stay: a text measures the same all session).
    private static void DropRulers()
    {
        RemoveRulers();
        _needVer = _needMost = -1;
        Texts.Stop();
    }

    // FM's switch makes only the case it shows (HasCandidates or NoCandidates): looked for at each look, and what was
    // found in the other case let go.
    private static void Case()
    {
        VisualElement has = null, none = null;
        for (int i = 0; i < _sw.hierarchy.childCount; i++)
        {
            var c = _sw.hierarchy[i];
            string n = c.name;
            if (n == "HasCandidates") has = c;
            else if (n == "NoCandidates") none = c;
        }
        if (has == null && none == null)
        {
            has = _sw.Q("HasCandidates", (string)null);
            if (has == null) none = _sw.Q("NoCandidates", (string)null);
        }
        if (Same(has, _has) && Same(none, _none)) return;
        _has = has; _none = none;
        _vp = _view = _cc = null; _list = null;
    }

    private static bool Same(VisualElement a, VisualElement b) => (a == null) == (b == null) && (a == null || a.Pointer == b.Pointer);

    // FM's table: its height now, less the room its viewport has beyond its rows. The rows' height is the content
    // container's inline min-height (FM's VirtualisedList sets it to the rows' total) or #View's height; the container
    // itself is stretched to the viewport.
    private static bool Rows(out float needed, out int rows, out float rowsH)
    {
        needed = 0f; rows = 0; rowsH = 0f;
        if (_vp == null || _vp.panel == null)
        {
            var sv = _has.Q(null, "virtualised-list__scroll-view") ?? _has.Q(null, "unity-scroll-view");
            _vp = sv?.Q("unity-content-viewport", (string)null);
            _cc = sv?.Q("unity-content-container", (string)null);
            _view = _cc?.Q(null, "virtualised-list__view");
            _list = _has.TryCast<StreamedListView>();
            if (_vp == null || _cc == null) return false;
        }
        try { rows = Fm.N(_list?.SourceData); } catch { }
        rowsH = _view != null ? _view.layout.height : 0f;
        var mh = _cc.style.minHeight;
        if (mh.keyword == StyleKeyword.Undefined && mh.value.unit == LengthUnit.Pixel && !float.IsNaN(mh.value.value)) rowsH = Mathf.Max(rowsH, mh.value.value);
        float table = _has.layout.height, viewport = _vp.layout.height;
        if (rows <= 0 || float.IsNaN(rowsH) || rowsH < 10f || float.IsNaN(table) || float.IsNaN(viewport) || viewport <= 0f) return false;
        needed = table - (viewport - rowsH) + 4f;
        return needed > 0f;
    }

    // A text's own height (FM's line may be stretched by its box): measured at its width, with its padding and margins.
    private static float TextNeed(VisualElement e)
    {
        var te = (e.Q(null, "unity-text-element") ?? e).TryCast<TextElement>();
        if (te == null) return e.layout.height;
        var rs = te.resolvedStyle;
        float w = te.layout.width - rs.paddingLeft - rs.paddingRight - rs.borderLeftWidth - rs.borderRightWidth;
        var size = w > 1f
            ? te.MeasureTextSize(te.text, w, VisualElement.MeasureMode.Exactly, 0, VisualElement.MeasureMode.Undefined)
            : te.MeasureTextSize(te.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined);
        return size.y + rs.paddingTop + rs.paddingBottom + rs.borderTopWidth + rs.borderBottomWidth + rs.marginTop + rs.marginBottom;
    }

    // FM's list down to its needs and the box under it, sized; written only when a size changes.
    private static void Apply()
    {
        if (_sw == null || _box == null) return;
        if (!_changed) { _sw.style.flexShrink = 0; _changed = true; }
        if (Mathf.Abs(_swH - _needed) > 0.5f) { _sw.style.height = _needed; _swH = _needed; }
        float h = _fit.Cols > 0 ? Mathf.Min(_room, Mathf.Ceil(YouthRank.Used(_fit))) : _room;   // a few players: as tall as their rows
        if (Mathf.Abs(_boxH - h) > 0.5f) { _box.style.height = h; _boxH = h; }
        if (!_boxOn)
        {
            _box.style.display = DisplayStyle.Flex;
            _boxOn = true;
            Fade.Reveal(_box, 0.18f, 0f);
        }
    }

    // ---------------------------------------------------------------- making and filling the box, a little a frame

    private static bool Pending() => _part < Parts || !RowsMade() || _fillStamp != _stamp;

    private static bool RowsMade()
    {
        for (int c = 0; c < _fit.Cols; c++) if (Cols[c].Rows.Count < _fit.Per) return false;
        return true;
    }

    private static void Work()
    {
        long t0 = Stopwatch.GetTimestamp(), until = t0 + (long)(Stopwatch.Frequency * BuildMs / 1000.0);
        if (_part < Parts)
        {
            string what = _part == 0 ? "the box's frame" : "a column";
            if (_part == 0) Shell(); else Column(_part - 1);
            _part++;
            _makeMs += Ms(t0);
            Step(what, t0);
            return;
        }
        bool first = true;
        for (int c = 0; c < _fit.Cols; c++)
            while (Cols[c].Rows.Count < _fit.Per && (first || Stopwatch.GetTimestamp() < until))
            {
                first = false;
                Cols[c].Rows.Add(MakeRow(Cols[c]));
            }
        if (!first) { _makeMs += Ms(t0); Step("making rows", t0); return; }   // rows made in this frame: the fill starts in the next
        // a fill starts again from the top when what it fills changes part way (a read or a size)
        bool top = _fillIdx == 0 || _fillPass != _stamp;
        if (top) { _fillPass = _stamp; _fillIdx = 0; FillTop(); }
        int all = Cols[0].Rows.Count + Cols[1].Rows.Count;
        while (_fillIdx < all && (first || Stopwatch.GetTimestamp() < until))
        {
            first = false;
            FillAt(_fillIdx++);
        }
        _fillMs += Ms(t0);
        _fillFrames++;
        if (_fillIdx < all) { Step(top ? "filling (title and chips too)" : "filling", t0); return; }
        _fillStamp = _fillPass;
        _fillIdx = 0;
        if (_fills++ < 4)
            Note($"box {(_filledOnce ? "filled again" : "made and filled")}: {_fit.Shown} of {_total} players in {_fit.Cols} column(s) of {_fit.Per} rows of {_fit.RowH:0.0}, " +
                 $"names {_fit.NameW:0} and team cells {_fit.TeamW:0} units wide{(float.IsNaN(_needN) ? " (usual widths: texts not measured)" : "")}, " +
                 $"{_makeMs:0.0} ms making, {_fillMs:0.0} ms filling over {_fillFrames} frame(s)");
        _makeMs = _fillMs = 0; _fillFrames = 0;
        _filledOnce = true;
        Apply();
        Step(top ? "filling (title and chips too), shown" : "filling, shown", t0);
    }

    private static double Ms(long t0) => (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;

    // The box, hidden until filled: the title row (accent, caption, what the table shows) and the teams' chips.
    private static void Shell()
    {
        var b = new VisualElement { name = "OlrYouthTeams", pickingMode = PickingMode.Ignore };
        var st = b.style;
        st.display = DisplayStyle.None;
        st.flexShrink = 0; st.marginTop = Gap;
        // Nathan 14:55 (13 Dec): a table inside a larger tile is boxed off, with room inside the border
        Border(b, YouthRank.Border, Hex(0x2B3644));
        Radius(b, 6);
        st.backgroundColor = Hex(0x141B24);
        st.paddingLeft = YouthRank.PadH; st.paddingRight = YouthRank.PadH; st.paddingTop = YouthRank.PadV; st.paddingBottom = YouthRank.PadV;
        st.overflow = Overflow.Hidden;
        _inner.Add(b);
        _box = b;

        var top = Row(b);
        var ts = top.style;
        ts.height = 16; ts.marginBottom = YouthRank.TitleH - 16; ts.alignItems = Align.Center; ts.flexShrink = 0;
        var accent = new VisualElement();
        var acs = accent.style;
        acs.width = 3; acs.height = 12; acs.marginRight = 8; acs.flexShrink = 0;
        acs.backgroundColor = Hex(0x9DB9DA);
        top.Add(accent);
        var cap = Lbl(top, "YOUTH TEAMS THIS SEASON", 12, Muted);
        cap.style.letterSpacing = 1.2f; cap.style.flexShrink = 0; cap.style.marginRight = 10;
        var gap = new VisualElement();
        gap.style.flexGrow = 1;
        top.Add(gap);
        _scope = Lbl(top, "", 11, Muted);
        Clip(_scope);

        _chips = Row(b);
        var cs = _chips.style;
        cs.height = 22; cs.marginBottom = YouthRank.TeamsH - 22; cs.alignItems = Align.Center; cs.flexShrink = 0; cs.overflow = Overflow.Hidden;
    }

    // A column and its head, one a frame (the second shown only when the table takes two; second review: both in one
    // frame took about 1.2 ms).
    private const int Parts = 3;
    private static VisualElement _grid;

    private static void Column(int c)
    {
        if (c == 0)
        {
            _grid = Row(_box);
            _grid.style.flexGrow = 1; _grid.style.minHeight = 0;
        }
        var col = new VisualElement();
        var st = col.style;
        st.flexGrow = 1; st.flexBasis = 0; st.minWidth = 0; st.flexShrink = 1;
        st.marginLeft = c == 0 ? 0 : YouthRank.ColGap;
        _grid.Add(col);
        var head = Row(col);
        var hs = head.style;
        hs.height = YouthRank.HeadH; hs.flexShrink = 0; hs.alignItems = Align.Center;
        hs.paddingLeft = YouthRank.RowPad; hs.paddingRight = YouthRank.RowPad;
        hs.borderBottomWidth = 1; hs.borderBottomColor = new Color(1f, 1f, 1f, 0.08f);
        var heads = new Label[Cells.Length];
        for (int i = 0; i < Cells.Length; i++)
        {
            heads[i] = Lbl(head, Cells[i].Head, 11, Muted);
            Cell(heads[i], i);
        }
        Cols[c] = new ColUi { Col = col, HName = heads[1], HTeam = heads[2], NameB = Basis(1), TeamB = Basis(2) };
    }

    // A cell's width to start from: the fit's for the name and team cells (second code review: cells made at the widths
    // they will have need no second style write), else YouthRank.CellBasis.
    private static float Basis(int i) => i == 1 && _fit.NameW > 0f ? _fit.NameW : i == 2 && _fit.TeamW > 0f ? _fit.TeamW : YouthRank.CellBasis[i];

    private static void Cell(VisualElement l, int i)
    {
        bool right = Cells[i].Right;
        var st = l.style;
        // only the name and team cells give way when a row is short (code review: never the figures)
        st.flexBasis = Basis(i); st.flexGrow = YouthRank.CellGrow[i]; st.flexShrink = i == 1 || i == 2 ? 1 : 0; st.minWidth = 0;
        if (i > 0) st.marginLeft = YouthRank.CellGap;
        if (l is TextElement || l.ClassListContains("unity-text-element"))
        {
            st.overflow = Overflow.Hidden; st.whiteSpace = WhiteSpace.NoWrap; st.textOverflow = TextOverflow.Ellipsis;
            st.unityTextAlign = right ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
        }
    }

    private static RowUi MakeRow(ColUi c)
    {
        var r = new RowUi();
        var row = Row(c.Col);
        var st = row.style;
        st.height = YouthRank.RowMin; st.flexShrink = 0; st.alignItems = Align.Center;
        st.paddingLeft = YouthRank.RowPad; st.paddingRight = YouthRank.RowPad;
        st.display = DisplayStyle.None;
        if (c.Rows.Count % 2 == 1) { st.backgroundColor = new Color(1f, 1f, 1f, 0.03f); Radius(row, 3); }
        r.Row = row;
        r.Place = Lbl(row, "", 12, Muted); Cell(r.Place, 0);
        r.NameCell = new VisualElement();
        r.NameCell.style.flexDirection = FlexDirection.Row; r.NameCell.style.alignItems = Align.Center; r.NameCell.style.overflow = Overflow.Hidden;
        row.Add(r.NameCell); Cell(r.NameCell, 1);
        r.Team = Lbl(row, "", 12, Soft); Cell(r.Team, 2);
        r.NameB = Basis(1); r.TeamB = Basis(2);
        r.Age = Lbl(row, "", 12, Soft); Cell(r.Age, 3);
        r.Apps = Lbl(row, "", 12, Soft); Cell(r.Apps, 4);
        r.Rating = Lbl(row, "", 12.5f, Muted, true); Cell(r.Rating, 5);
        r.RatCol = Muted;
        r.TeamCol = Soft;
        return r;
    }

    // The title's line, the teams' chips (made again when the read changes) and the second column on or off.
    private static void FillTop()
    {
        // 0.7.86 (L4): says what a loan row's figures are, when the box shows one
        bool loanShown = false;
        for (int i = 0; i < _fit.Shown && i < _lines.Count && !loanShown; i++) loanShown = _lines[i].P.Loan;
        string scope = _ranked == 0 ? "no youth team games yet this season"
            : $"average rating, all competitions \u00b7 ranked from {_min} game{(_min == 1 ? "" : "s")}" +
              (loanShown ? " \u00b7 \u2192 out on loan: the loan club's games" : "") +
              (_ranked < _fit.Shown ? " \u00b7 greyed: fewer games" : "") +
              (_fit.Shown < _total ? $" \u00b7 {_fit.Shown} of {_total} shown" : "");
        if (_scope.text != scope) _scope.text = scope;
        if (_chipsVer != _ver)
        {
            _chipsVer = _ver;
            _chips.Clear();
            foreach (var s in Sums)
            {
                var chip = Row(_chips);
                var st = chip.style;
                st.height = 22; st.alignItems = Align.Center; st.flexShrink = 1; st.minWidth = 0; st.overflow = Overflow.Hidden;
                st.paddingLeft = 8; st.paddingRight = 8; st.marginRight = 8;
                st.backgroundColor = Hex(0x1A222D);
                Border(chip, 1, Hex(0x2B3644));
                Radius(chip, 4);
                var tag = Lbl(chip, s.Tag, 12, Text, true);
                tag.style.flexShrink = 0; tag.style.marginRight = 8;
                var facts = Lbl(chip, YouthRank.TeamFacts(s.Players, s.OnLoan, s.Age, s.Rating), 12, Soft);
                Clip(facts);
            }
        }
        var c2 = _fit.Cols == 2 ? DisplayStyle.Flex : DisplayStyle.None;
        if (Cols[1].Col.style.display.value != c2 || Cols[1].Col.style.display.keyword != StyleKeyword.Undefined) Cols[1].Col.style.display = c2;
        var c1 = _fit.Cols >= 1 ? DisplayStyle.Flex : DisplayStyle.None;
        if (Cols[0].Col.style.display.value != c1 || Cols[0].Col.style.display.keyword != StyleKeyword.Undefined) Cols[0].Col.style.display = c1;
        // 0.7.87 (Y1, S3): the name and team heads at the fit's widths; in a box filled again in place, the rows on show too,
        // in the same frame (code review: its columns stay lined up while the fill goes down the rows). A hidden box's rows
        // get theirs as they are filled (FillAt), before it shows.
        for (int c = 0; c < 2; c++)
        {
            Widths(Cols[c].HName, Cols[c].HTeam, ref Cols[c].NameB, ref Cols[c].TeamB);
            if (_boxOn) foreach (var r in Cols[c].Rows) if (r.On) Widths(r.NameCell, r.Team, ref r.NameB, ref r.TeamB);
        }
    }

    // The name and team cells at the fit's widths (written only when they change: each style write makes a game object).
    private static void Widths(VisualElement name, VisualElement team, ref float nb, ref float tb)
    {
        if (_fit.NameW > 0f && Mathf.Abs(nb - _fit.NameW) > 0.25f) { name.style.flexBasis = _fit.NameW; nb = _fit.NameW; }
        if (_fit.TeamW > 0f && Mathf.Abs(tb - _fit.TeamW) > 0.25f) { team.style.flexBasis = _fit.TeamW; tb = _fit.TeamW; }
    }

    // Row slot i of the two columns' rows: the line it shows (or hidden).
    private static void FillAt(int i)
    {
        int c = i < Cols[0].Rows.Count ? 0 : 1, s = c == 0 ? i : i - Cols[0].Rows.Count;
        var r = Cols[c].Rows[s];
        int li = c * _fit.Per + s;
        bool on = c < _fit.Cols && s < _fit.Per && li < _fit.Shown && li < _lines.Count;
        if (!on)
        {
            if (r.On) { r.Row.style.display = DisplayStyle.None; r.On = false; }
            return;
        }
        var line = _lines[li];
        var p = line.P;
        bool ranked = line.Place > 0;
        if (Mathf.Abs(r.H - _fit.RowH) > 0.05f) { r.Row.style.height = _fit.RowH; r.H = _fit.RowH; }
        Widths(r.NameCell, r.Team, ref r.NameB, ref r.TeamB);   // 0.7.87 (Y1, S3)
        Set(r.Place, ranked ? line.Place.ToString(CultureInfo.InvariantCulture) : "");
        if (r.Raw != p.Raw || r.Name != p.Name || r.Ranked != ranked)
        {
            r.NameCell.Clear();
            Il2CppSystem.Object who = null;
            try { who = (p.Who as TypedValue)?.Get(); } catch { }
            if (PlayerIcon.For(r.NameCell, who, () => new Tip.Info { Title = p.Name, Note = "FM's player card isn't available here." }, FaceSize.Small, Faces.Id(p.Raw, p.Name)) == null)
            {
                var gap = new VisualElement();   // no player to show: the names stay in line
                gap.style.width = YouthRank.NameRoom; gap.style.flexShrink = 0;
                r.NameCell.Add(gap);
            }
            var n = NameLink(r.NameCell, p.Raw, p.Name, 12.5f, ranked ? Text : Soft);
            Fill(n);
            r.Raw = p.Raw; r.Name = p.Name;
        }
        r.Ranked = ranked;
        Set(r.Team, YouthRank.TeamCell(p, _club));   // 0.7.86 (L4): "B -> SC Paderborn 07" for a player out on loan
        Color tc = p.Loan ? LoanCol : Soft;
        if (tc != r.TeamCol) { r.Team.style.color = tc; r.TeamCol = tc; }
        Set(r.Age, float.IsNaN(p.Age) ? "-" : p.Age.ToString("0", CultureInfo.InvariantCulture));
        Set(r.Apps, p.AppsText.Length > 0 ? p.AppsText : float.IsNaN(p.Apps) ? "-" : p.Apps.ToString("0", CultureInfo.InvariantCulture));
        Set(r.Rating, YouthRank.RatingText(p.Rating));   // the text the places are given on
        // ranked: as every average rating (0.10.7: it was the place among our own youth, so a figure had another colour here
        // than on the player's page); unranked: muted
        Color col = ranked ? RatingCol(p.Rating) : Muted;
        if (col != r.RatCol) { r.Rating.style.color = col; r.RatCol = col; }
        if (!r.On) { r.Row.style.display = DisplayStyle.Flex; r.On = true; }
    }

    private static void Set(Label l, string s) { if (l.text != s) l.text = s; }

    // 0.7.86 (L4): a loan row's team cell (the box's accent: apart from the grey of the other cells and from the rating bands)
    private static readonly Color LoanCol = Hex(0x9DB9DA);
}
