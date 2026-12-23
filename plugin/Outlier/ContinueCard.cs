using System;
using System.Collections.Generic;
using System.Linq;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;
using DateTime = System.DateTime;

namespace Outlier;

// For 0.18 (Nathan 23 Dec 18:29: "The continue menu is probably due an update and the stuttery load has to be fixed"; 18:38 on the two
// drawings: "I like all of them; can we have a few customisable options implemented?"): the Continue pop-up as one panel of Outlier's in
// place of FM's eight tiles, whole from its first frame. Those filled one by one, 15 to 949 ms after the pop-up showed and as late as 2.3 s
// (his session of 0.17, Fm Skin/screens/continue/v1/CAUSE.md), since FM asks for all they say only then.
//
//  * What it says is read in quiet moments before (Read), again after each Continue, and the panel is made out of sight in FM's own card,
//    which FM keeps between Continues. Only the first Continue of a session makes it on the spot.
//  * While it is up only the clock, the day, the messages and today's results are asked for.
//  * It stands in FM's #CardContainer, whose fade carries it; FM's #CardContent is out of sight. Its X presses FM's own.
//  * FM's tiles show as before: until the first reading is in, with "Tiles" chosen (Layouts), on a small screen, or on a fault.
// Read only. [Views] ContinuePanel. Log: "continue:".
internal static class ContinueCard
{
    internal const string HostName = "olr-continue";
    private const string Part = "continue";
    private const float Cap = 4f, Old = 300f, Every = 0.1f;
    private const int Ahead = 12;                                 // days read: two more than are shown

    private sealed class Ev { public double Type = double.NaN; public string Session = "", Title = "", Team = "", At = "", Time = "", Result = ""; public Named Opp = new(); }
    private sealed class DayRow { public (int Year, int Month, int Day) Date; public bool Asked; public TypedValue Src; public readonly List<Ev> Events = new(); }
    private sealed class Match { public Game G = new() { Result = 2, One = new(), Two = new() }; public uint? One, Two; }
    private sealed class Reading
    {
        public readonly ContinueFacts F = new();
        public readonly ClubAsk A = new(Part);
        public readonly Queue<Action> Groups = new();
        public readonly List<DayRow> Days = new();
        public readonly List<Match> Games = new(), Theirs = new();
        public readonly List<CompStory> Top = new(), Own = new();
        public string OppName = "", Now = "", Clock = "";
        public TypedValue Opp;
        public bool Table;
        public float From;
        public int BoardsOf = -1;
    }

    private static Reading _own, _next;
    private static bool _stale, _broken, _up;
    private static float _nextAt, _paintAt, _closeAt;
    private static int _faults, _notes, _said, _voids, _painted = -1;

    private static VisualElement _box, _tiles, _host, _panel;      // FM's container, its tiles; ours
    private static ClubView _view;
    private static bool _strip;
    private static (float W, float H) _size;

    private static void Note(string s) { if (_notes++ < 40) Out.Line($"{Part}: {s}"); }
    private static bool Wanted => !_broken && Layouts.Continue != Layouts.OwnTiles && Settings.On("ContinuePanel") && !Settings.PartOff(Part);

    static ContinueCard() => Layouts.Changed += () => { if (_host != null && (!Wanted || _strip != (Layouts.Continue == Layouts.Strip))) Leave(); };

    // The panel is what FM's card shows
    internal static bool On => _host != null && _host.panel != null;
    internal static bool Laid { get { if (!On) return false; var l = _host.layout; return l.width > 1 && l.height > 1; } }

    internal static void NewSave()
    {
        Down(); Leave();
        _own?.A.End(); _next?.A.End(); _own = _next = null; _stale = false; _voids = 0;
        _nextAt = Time.realtimeSinceStartup + 1.5f;
    }
    internal static void Stale() { _stale = true; _voids = 0; }

    // ---- FM's card --------------------------------------------------------------------------------------------------------------------------------

    // ProcTime: FM shows its card (before its fade begins)
    internal static void Shown(VisualElement card, float now)
    {
        if (_broken) return;
        try
        {
            if (!Wanted || _own == null) { Leave(); if (Wanted && _said++ < 6) Note("nothing read yet: FM's tiles shown"); return; }
            // what came with the last Continue is not new any more
            _own.F.Notes.Clear(); _own.F.NotesN = 0; _own.F.Scores.Clear();
            bool there = Mounted(card);
            if (!there && !Mount(card)) return;
            _up = true; _closeAt = 0;
            long from = System.Diagnostics.Stopwatch.GetTimestamp();
            int was = _view.Made;
            Paint();
            _view.Pump(60);                                      // whole from the first frame
            if (_said++ < 12) Note($"shown {(there ? "as made before" : "made on the spot")}: {_view.Made - was} elements in {(System.Diagnostics.Stopwatch.GetTimestamp() - from) * 1000.0 / System.Diagnostics.Stopwatch.Frequency:0.0} ms");
            Listen();
        }
        catch (Exception e) { Fault(e); }
    }

    // ProcTime: the card is gone
    internal static void Hidden() { Down(); }

    private static void Down()
    {
        if (!_up) return;
        _up = false;
        _live?.End(); _live = null; _notesAsk?.End(); _notesAsk = null; _scoresAsk?.End(); _scoresAsk = null;
        Fm.Release(Times); _place = null; _gen++;
        _nextAt = Time.realtimeSinceStartup + 0.3f;
    }

    private static void Fault(Exception e)
    {
        _broken = ++_faults >= ClubStage.MaxFaults;
        Note($"{(_broken ? "off for this session" : "this one left to FM")}: {Hover.FirstLine(e.Message)} {ClubPage.Where(e)}");
        try { Down(); } catch { }
        try { Leave(); } catch { }
    }

    private static bool Mounted(VisualElement card)
    {
        if (_host?.panel == null || _box?.panel == null || _view == null) return false;
        var root = _box.panel.visualTree.layout;
        if (Math.Abs(root.width - _size.W) > 1 || Math.Abs(root.height - _size.H) > 1) return false;
        return card == null || card.Q("CardContainer", (string)null)?.Pointer == _box.Pointer;
    }

    private static bool Mount(VisualElement card)
    {
        Leave();
        var box = card?.Q("CardContainer", (string)null);
        var tiles = box?.Q("CardContent", (string)null);
        if (tiles == null || box.panel == null) { Note("FM's card is not made as expected: its tiles shown"); return false; }
        var root = box.panel.visualTree.layout;
        if (!ContinuePlan.Fits(root.width, root.height)) { Note($"the screen is {root.width:0} x {root.height:0}, the panel needs {ContinuePlan.MinW:0} x {ContinuePlan.MinH:0}: FM's tiles shown"); return false; }
        BlackBox.Made("continue");
        _box = box; _tiles = tiles; _size = (root.width, root.height); _strip = Layouts.Continue == Layouts.Strip;
        var (x, y, w, h) = ContinuePlan.Place(_strip, root.width, root.height);
        _host = new VisualElement { name = HostName, pickingMode = PickingMode.Ignore };
        var s = _host.style;
        s.position = Position.Absolute; s.left = 0; s.top = 0; s.right = 0; s.bottom = 0;
        _panel = new VisualElement { name = HostName + "-panel" };
        s = _panel.style;
        s.position = Position.Absolute; s.left = x; s.top = y; s.width = w; s.height = h;
        _host.Add(_panel);
        _view = new ClubView(HostName + "-view", Part, Clicked);
        _panel.Add(_view.Root);
        ClubStage.Into(box, _host);
        tiles.style.display = DisplayStyle.None;
        if (_strip) box.style.backgroundColor = new Color(10 / 255f, 15 / 255f, 30 / 255f, 0.34f);      // the page behind stays in view
        _painted = -1;
        return true;
    }

    private static void Leave()
    {
        if (_host == null) return;
        try { _view?.Dispose(); } catch { }
        try { _host.RemoveFromHierarchy(); } catch { }
        try { _tiles.style.display = StyleKeyword.Null; } catch { }
        try { if (_strip) _box.style.backgroundColor = StyleKeyword.Null; } catch { }
        _host = _panel = _box = _tiles = null; _view = null;
    }

    private static SIButton Shut => _tiles?.Q("close-button", (string)null)?.Q("buttons-controls-pc-default", (string)null)?.TryCast<SIButton>();
    private static void Clicked(string what)
    {
        if (what != "close") return;
        try { if (Shut is { } b) b.Submit(); else Note("FM's own close button not found"); }
        catch (Exception e) { Note("close: " + Hover.FirstLine(e.Message)); }
    }
    // FM takes its close button away at times
    private static bool CanClose()
    {
        try { return _tiles?.Q("ShouldShowCloseButton", (string)null) is { } e && e.resolvedStyle.display != DisplayStyle.None && Shut != null; }
        catch { return false; }
    }

    // ---- each frame -------------------------------------------------------------------------------------------------------------------------------

    internal static void Tick(float now)
    {
        if (_broken) return;
        try
        {
            if (_up) Live(now); else if (Wanted) Quiet(now);
        }
        catch (Exception e) { Fault(e); if (_next != null) { _next.A.End(); _next = null; _nextAt = now + 10f; } }
    }

    private static void Paint()
    {
        var f = _own.F;
        f.CanClose = CanClose();
        f.Coming();
        var (_, _, w, h) = ContinuePlan.Place(_strip, _size.W, _size.H);
        _view.Show(ContinuePlan.Build(f, _strip, w, h));
    }

    private static void Live(float now)
    {
        if (!On || _own == null) return;
        _live?.Pump(Idle.ForPage(1)); _notesAsk?.Pump(Idle.ForPage(1)); _scoresAsk?.Pump(Idle.ForPage(1));
        if (now >= _closeAt) { _closeAt = now + 0.25f; if (CanClose() != _own.F.CanClose) _gen++; }
        int v = _gen * 100000 + (_live?.Version ?? 0) + (_notesAsk?.Version ?? 0) * 7 + (_scoresAsk?.Version ?? 0) * 13;
        if (v != _painted && now >= _paintAt && !_view.Busy) { _painted = v; _paintAt = now + Every; Sort(); Paint(); }
        _view.Pump(2);
    }

    private static void Quiet(float now)
    {
        if (_next == null)
        {
            // made out of sight in FM's card, which is there from the first Continue on
            if (_own != null && _view != null)
            {
                if (_box?.panel == null) { Leave(); return; }
                if (_painted != 0 && Calm.MayRead(Part)) { _painted = 0; Paint(); }
                if (_view.Busy && Idle.Take(now, out _)) _view.Pump(1);
            }
            else if (_own != null && _seenCard?.panel != null && Calm.MayRead(Part) && now >= _mountAt) { _mountAt = now + 5f; Mount(_seenCard); }
            if (now < _nextAt || _own != null && !_stale && now - _own.From < Old) return;
            if (League.BeforeCareer || MatchMode.Live || !Calm.MayRead(Part) || !ClubOurs.Now(now)) return;
            _stale = false;
            _next = Start(now);
            return;
        }
        var r = _next;
        if (!Calm.MayRead(Part)) { r.From += Time.unscaledDeltaTime; return; }
        if (!Idle.Take(now, out long until)) return;
        r.A.Pump(until);
        if (!r.A.Empty) return;
        if (r.F.Today.Year == 0 && now - r.From < 1.5f) return;       // which of the calendar's days are wanted goes by it
        if (r.Groups.Count > 0) { r.Groups.Dequeue()(); return; }
        bool boards = Boards(r, now);
        if (!boards || !r.A.Settled(now, false, Cap)) { if (now - r.From < Cap * 2) return; }
        Whole(r);
        if (r.F.Today.Year == 0 || r.F.Table.Count + r.Games.Count == 0)
        {
            Note($"FM says too little about your club ({r.A.Count} asks; date \"{r.Now}\"; not answered: {r.A.Missing}): asked again later");
            r.A.End(); _next = null; _nextAt = now + (_voids++ < 4 ? 8f : 300f);
            return;
        }
        if (_reads++ < 4)
        {
            var f = r.F;
            Note($"read in {(now - r.From) * 1000:0} ms, {r.A.Count} asks: date \"{r.Now}\", clock \"{r.Clock}\" ({f.Minutes}), {r.Days.Count} days of FM's calendar, {r.Days.Sum(d => d.Events.Count(e => e.Session != ""))} sessions, events of kinds {string.Join(" ", r.Days.SelectMany(d => d.Events).Select(e => e.Type).Distinct().OrderBy(x => x).Take(12))}; {r.Games.Count} matches, form {f.OurForm} against {f.NextForm}; {f.Table.Count} teams, {f.Out.Count} out, news {r.Top.Count(s => s.Title != "")} top, {r.Own.Count(s => s.Title != "")} of the leagues; not answered: {r.A.Missing}");
        }
        r.A.End();
        if (r.F.Boards.Count == 0 && _own != null) r.F.Boards.AddRange(_own.F.Boards);       // the league is still being read again
        if (r.F.News.Count == 0 && _own != null) r.F.News.AddRange(_own.F.News);
        if (_own != null && _own.F.Colour != r.F.Colour) Leave();     // the ground lies under the rest: made again with it
        _own = r; _next = null; _painted = -1;
    }
    private static int _reads;
    private static VisualElement _seenCard;
    private static float _mountAt;
    internal static void Seen(VisualElement card) => _seenCard = card;

    // ---- while it is up --------------------------------------------------------------------------------------------------------------------------------

    private static ClubAsk _live, _notesAsk, _scoresAsk;
    private static readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> Times = new();
    private static ClubAsk.Place _place;
    private static int _gen, _raw, _stops;
    private static string _stop = "";
    private static readonly List<(CompGame G, double[] N)> Scored = new();

    private static void Listen()
    {
        Fm.Release(Times); _live?.End();
        _live = new ClubAsk(Part);
        _place = ClubAsk.PlaceOf(ClubOurs.Club, ClubOurs.Team, null, null);
        _live.At = _place;
        _stop = "";
        Scored.Clear();
        var f = _own.F;
        void Hear(string path, Action<TypedValue> sink) => Times.Add(Fm.Within(_place.Key, path, v => { if (_up && v != null) sink(v); }));
        Hear("game.GameTime", v =>
        {
            string s = ClubAsk.Str(v); int m = ContinuePlan.MinutesOf(s);
            if (_raw++ < 3) Note($"FM's clock says \"{s}\"");
            if (m >= 0 && m != f.Minutes) { f.Minutes = m; _gen++; }
        });
        Hear("game.CurrentGameDate", v => { var d = ContractPlan.GameDate(v.AsString() ?? ""); if (d.Year > 0 && d != f.Today) { f.Today = d; _gen++; } });
        Hear("game.LastStopDate", v => { string s = v.AsString() ?? ""; if (s == _stop || v.Get() == null) return; _stop = s; Messages(Fm.Rewrap(v), s); });
        _live.List(ClubOurs.Human, "HumanTodayFixtures", rows =>
        {
            _scoresAsk?.End(); _scoresAsk = new ClubAsk(Part) { At = _place };
            Scored.Clear(); var a = _scoresAsk;
            foreach (var row in rows)
            {
                var g = new CompGame { Home = new(), Away = new() }; var n = new[] { double.NaN, double.NaN };
                Scored.Add((g, n));
                a.Named(row, "HomeTeam", g.Home, 0, false); a.Named(row, "AwayTeam", g.Away, 0, false);
                a.Text(row, "HomeTeam.ShortName", s => g.Home.Brief = s, false); a.Text(row, "AwayTeam.ShortName", s => g.Away.Brief = s, false);
                a.Ask(row, "HasResult", v => g.Over = ClubAsk.Yes(v), false);
                a.Num(row, "HomeScore", x => n[0] = x, false); a.Num(row, "AwayScore", x => n[1] = x, false);
            }
        }, false, most: 8);
    }

    private static void Messages(TypedValue since, string said)
    {
        if (since == null) return;
        var at = ClubAsk.PlaceOf(ClubOurs.Club, ClubOurs.Team, null, null, null, ("date", since));
        _notesAsk?.End();
        var a = _notesAsk = new ClubAsk(Part) { At = at };
        ClubAsk rows_ = null;
        var f = _own.F;
        a.List(ClubOurs.Human, "HumanIncomingMessages", rows =>
        {
            if (_stops++ < 3) Note($"{rows.Count} messages since \"{said}\"");
            rows_?.End();
            f.Notes.Clear(); f.NotesN = rows.Count; _gen++;
            rows_ = new ClubAsk(Part) { At = at };
            foreach (var row in rows.Take(2))
            {
                var n = new ContinueNote();
                f.Notes.Add(n);
                rows_.Words(row, "NewsTitleString", s => { n.Title = s; _gen++; }, false);
                rows_.Text(row, "NewsPersonSender.Name", s => { n.From = s; _gen++; }, false);
                rows_.Text(row, "NewsItemTimeSent", s => { n.Time = s; _gen++; }, false);
            }
            rows_.Pump(Idle.ForPage(1));
        }, false, most: 60);
        a.Pump(Idle.ForPage(1));
    }

    // Today's matches that have a score by now
    private static void Sort()
    {
        var f = _own.F;
        f.Scores.Clear();
        foreach (var (g, n) in Scored)
            if (g.Over && g.Home.Is && g.Away.Is && !double.IsNaN(n[0]) && !double.IsNaN(n[1])) { g.Score = $"{n[0]:0} - {n[1]:0}"; f.Scores.Add(g); }
    }

    // ---- read ahead ----------------------------------------------------------------------------------------------------------------------------------------

    private static Reading Start(float now)
    {
        TypedValue club = ClubOurs.Club, team = ClubOurs.Team, human = ClubOurs.Human, comp = ClubOurs.Comp;
        var r = new Reading { From = now };
        var f = r.F; var a = r.A;
        a.At = ClubAsk.PlaceOf(club, team, null, null, null, ("previousamount", TypedValue.Create(5)), ("futureamount", TypedValue.Create(8)), ("debugsearchid", TypedValue.Create(0)), ("number", TypedValue.Create(6)), ("comp", comp), ("competition", comp));
        void In(Action asks) => r.Groups.Enqueue(asks);
        Fm.Once("game.CurrentGameDate", v => { r.Now = v?.AsString() ?? ""; f.Today = ContractPlan.GameDate(r.Now); });
        Fm.Once("game.GameTime", v => { r.Clock = ClubAsk.Str(v); f.Minutes = ContinuePlan.MinutesOf(r.Clock); });
        a.Named(team, "", f.Club);
        ClubAsk.Colours(a, club, c => f.Colour = c);
        if (comp != null) a.Named(comp, "", f.Comp, 2);
        In(() => a.List(human, "GeneralCalendar.DaysOverview", rows =>
        {
            r.Days.Clear();
            foreach (var row in rows)
            {
                var d = new DayRow { Src = row };
                r.Days.Add(d);
                a.Ask(row, "Date", v => { d.Date = TransferPlan.DateOf(v.AsString() ?? ""); if (d.Date.Year > 0 && !d.Asked && Near(d.Date, f.Today)) { d.Asked = true; Events(r, d); } });
            }
        }, most: 45));
        In(() => a.List(team, "FixtureList", rows => Matches(r, rows, r.Games, true), most: 14));
        In(() => a.List(team, "CurrentInjuryList", rows =>
        {
            f.OutIn = true; f.Out.Clear();
            foreach (var row in rows)
            {
                var o = new ContinueOut();
                f.Out.Add(o);
                a.Named(row, "Player", o.Who);
                a.Text(row, "InjuryDuration", s => { if (o.Back == "") o.Back = s; }, false);
                a.Text(row, "InjuryDurationLong", s => { if (s != "") o.Back = s; }, false);
            }
        }, most: 20));
        In(() => a.Ask(team, "NextFixture.TeamOpponent", v =>
        {
            if (v.Get() == null) return;
            var opp = r.Opp = Fm.Rewrap(v);
            a.Text(opp, "Name", s => r.OppName = s);
            a.Text(opp, "MostUsedFormation", s => f.Shape = s, false);
            a.List(opp, "FixtureList", rows => Matches(r, rows, r.Theirs, false), false, ClubAsk.PlaceOf(null, opp, null, null, null, ("previousamount", TypedValue.Create(5)), ("futureamount", TypedValue.Create(1))), 6);
        }, false));
        if (comp != null)
        {
            // FM's words for the stage its league pages show; the first that has a table
            foreach (string stage in new[] { "CurrentStageAllowGroupStage", "CurrentStage" })
                In(() => a.List(comp, stage + ".LeagueTable", rows =>
                {
                    if (r.Table || rows.Count == 0) return;
                    r.Table = true;
                    foreach (var row in rows) f.Table.Add(CompSite.Row(a, row));
                }, false, most: 40));
        }
        In(() => CompSite.Stories(a, human, "HumanTopStories", r.Top, 5));
        In(() => CompSite.Stories(a, human, "HumanCompetitionStories", r.Own, 5));
        return r;
    }

    private static bool Near((int Year, int Month, int Day) d, (int Year, int Month, int Day) today)
    {
        if (today.Year <= 0) return true;
        int n = (new DateTime(d.Year, d.Month, d.Day) - new DateTime(today.Year, today.Month, today.Day)).Days;
        return n >= 0 && n < Ahead;
    }

    private static void Events(Reading r, DayRow d)
    {
        var a = r.A;
        a.List(d.Src, "Events", rows =>
        {
            d.Events.Clear();
            foreach (var row in rows)
            {
                var e = new Ev();
                d.Events.Add(e);
                a.Text(row, "SessionName", s => e.Session = s, false);
                a.Num(row, "EventType", n =>
                {
                    bool first = double.IsNaN(e.Type); e.Type = n;
                    if (!first) return;
                    if (n == 1)
                    {
                        a.Text(row, "Team.Name", s => e.Team = s, false); a.Named(row, "TeamOpponent", e.Opp, 0, false);
                        a.Text(row, "MatchVenueShort", s => e.At = s, false); a.Text(row, "Result", s => e.Result = s, false);
                    }
                    else if (n > 4) a.Text(row, "Title", s => e.Title = s, false);
                });
            }
        }, false, most: 12);
    }

    private static void Matches(Reading r, List<TypedValue> rows, List<Match> into, bool all)
    {
        var a = r.A;
        into.Clear();
        foreach (var row in rows)
        {
            var m = new Match(); var g = m.G;
            into.Add(m);
            a.Named(row, "HomeTeam", g.One); a.Named(row, "AwayTeam", g.Two);
            a.Ask(row, "FixtureDate", v => g.Day = ClubRead.Day(ClubAsk.Str(v)));
            a.Ask(row, "HasFinalResult", v => g.Over = ClubAsk.Yes(v));
            a.Num(row, "HomeScore", n => g.OneN = n, false); a.Num(row, "AwayScore", n => g.TwoN = n, false);
            if (!all) continue;
            a.Text(row, "HomeTeam.ShortName", s => g.One.Brief = s, false); a.Text(row, "AwayTeam.ShortName", s => g.Two.Brief = s, false);
            a.Named(row, "Competition", g.Comp, 2);
            a.Text(row, "KickoffTime", s => g.Time = s, false);
            a.Text(row, "MatchVenueShort", s => g.Neutral = s.StartsWith("N", StringComparison.OrdinalIgnoreCase), false);
            a.Ask(row, "Competition.SecondaryColor", v => m.One = ClubAsk.Colour(v), false); a.Ask(row, "Competition.PrimaryColor", v => m.Two = ClubAsk.Colour(v), false);
        }
    }

    // The league's lists as Outlier has them; true once there is nothing to wait for
    private static bool Boards(Reading r, float now)
    {
        if (!League.Ready || r.BoardsOf == League.Reads) return true;
        var all = CompLeaders.Tops(now);
        if (all == null) return false;
        r.BoardsOf = League.Reads;
        r.F.Boards.Clear();
        string us = League.TeamKey(r.F.Club.Name);
        foreach (var (key, rows) in all)
        {
            var b = new ContinueBoard { Key = key };
            foreach (var (who, value) in rows)
            {
                var n = new Named { Name = who.Name ?? "", Raw = who.Name ?? "" };
                try { n.Ref = who.Src?.Get(); } catch { }
                b.Rows.Add((n, value, us != "" && League.TeamKey(who.Team) == us));
            }
            if (b.Rows.Any(q => q.Ours)) r.F.Boards.Add(b);
        }
        return true;
    }

    // From the answers to what the panel says
    private static void Whole(Reading r)
    {
        var f = r.F;
        string us = League.TeamKey(f.Club.Name);
        bool Us(string n) => n == f.Club.Name || us != "" && League.TeamKey(n) == us;
        foreach (var q in f.Table) q.Ours = Us(q.Team.Name);
        f.Table.RemoveAll(q => !q.Team.Is); f.Table.Sort((x, y) => x.Pos.CompareTo(y.Pos));
        f.Out.RemoveAll(o => !o.Who.Is);
        f.News.Clear(); f.News.AddRange(r.Top.Concat(r.Own).Where(s => s.Title != "").GroupBy(s => s.Title).Select(g => g.First()).Take(6));
        f.OurForm = Form(r.Games, Us);
        string opp = League.TeamKey(r.OppName);
        f.NextForm = r.OppName == "" ? "" : Form(r.Theirs, n => n == r.OppName || opp != "" && League.TeamKey(n) == opp);

        // the days are ours to count; FM's calendar says what is on in them
        f.Days.Clear();
        if (f.Today.Year == 0) return;
        var day = new DateTime(f.Today.Year, f.Today.Month, f.Today.Day);
        var games = r.Games.Where(m => m.G.One.Is && m.G.Two.Is).Select(m => (M: m, On: TransferPlan.DateOf(m.G.Day))).ToList();
        for (int i = 0; i < Ahead; i++, day = day.AddDays(1)) f.Days.Add(new ContinueDay { Date = (day.Year, day.Month, day.Day) });
        // a match after those days still is the next one
        foreach (var on in games.Select(g => g.On).Where(d => d.Year > 0 && ContinuePlan.Number(d) > ContinuePlan.Number(f.Days[Ahead - 1].Date)).Distinct().OrderBy(ContinuePlan.Number)) f.Days.Add(new ContinueDay { Date = on });
        foreach (var d in f.Days)
        {
            foreach (var (m, _) in games.Where(g => g.On == d.Date))
            {
                var g = m.G;
                g.Side(Us);
                d.Games.Add(new ContinueGame { Opp = g.Opp, Comp = g.Comp, Colour = m.One ?? m.Two, At = g.Neutral ? "N" : g.Home ? "H" : "A", Time = g.Time, Result = g.Over ? g.Score : "" });
            }
            foreach (var e in r.Days.Where(x => x.Date == d.Date).SelectMany(x => x.Events))
            {
                if (e.Session != "") d.Sessions.Add(e.Session);
                else if (e.Type == 1 && e.Opp.Is && e.Team != "") d.Games.Add(new ContinueGame { Opp = e.Opp, Team = ContinuePlan.Side(e.Team, f.Club.Name), At = e.At == "" ? "" : e.At.Substring(0, 1).ToUpperInvariant(), Result = e.Result });
                else if (e.Type > 4 && e.Title != "") d.Other.Add(e.Title);
            }
        }
        f.Coming();
        if (f.Next != null && r.OppName != "" && f.Next.Opp.Name != r.OppName) f.NextForm = f.Shape = "";
    }

    private static string Form(List<Match> games, Func<string, bool> us)
    {
        var o = new List<(int Day, char R)>();
        foreach (var m in games)
        {
            var g = m.G;
            if (!g.Over || !g.One.Is || !g.Two.Is || double.IsNaN(g.OneN) || double.IsNaN(g.TwoN)) continue;
            bool home = us(g.One.Name); if (!home && !us(g.Two.Name)) continue;
            double d = home ? g.OneN - g.TwoN : g.TwoN - g.OneN;
            o.Add((ClubRead.DayNumber(g.Day), d > 0 ? 'W' : d < 0 ? 'L' : 'D'));
        }
        return new string(o.OrderBy(x => x.Day).TakeLast(5).Select(x => x.R).ToArray());
    }
}
