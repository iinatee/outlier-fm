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

// For 0.18 (owner 23 Dec 18:29: "The continue menu is probably due an update and the stuttery load has to be fixed"; 18:38 on the two
// drawings: "I like all of them; can we have a few customisable options implemented?"): the Continue pop-up as one panel of Outlier's in
// place of FM's eight tiles, whole from its first frame. Those filled one by one, 15 to 949 ms after the pop-up showed and as late as 2.3 s
// (his session of 0.17, Fm Skin/screens/continue/v1/CAUSE.md), since FM asks for all they say only then.
//
//  * What it says is read in quiet moments before (Start), again after each Continue, and the panel is made then, out of sight.
//  * While it is up only the clock, the day, the messages and today's results are asked for.
//  * It lies over everything FM has on screen, from the press to the page after it (ContinueRun.cs); FM's card is out of sight below it.
//    Its X presses FM's own.
//  * FM's tiles show as before only while your club isn't known, on a small screen, or on a fault. Before the first reading is in the panel
//    starts with what Home knows and is filled while it is up (Begin; the owner on 0.58.1: "I have low strip selected?").
// [Views] ContinuePanel. Log: "continue:".
internal static partial class ContinueCard
{
    internal const string HostName = "olr-continue";
    private const string Part = "continue";
    private const float Cap = 4f, Old = 300f, Every = 0.1f;
    private const int Ahead = 14, Gone = 2;                       // days read: four more than are shown; and how many of them may go by before they are read again

    private sealed class Ev { public double Type = double.NaN; public int Kind = -1; public string Session = "", Title = "", Team = "", At = "", Time = "", Result = ""; public Named Opp = new(); }
    private sealed class DayRow { public (int Year, int Month, int Day) Date; public bool Asked, Told; public TypedValue Src; public readonly List<Ev> Events = new(); }
    private sealed class Match { public Game G = new() { Result = 2, One = new(), Two = new() }; public uint? One, Two; }
    private sealed class Reading
    {
        public float Rest = -1f;   // since when all else is in
        public readonly ContinueFacts F;
        public Reading(ContinueFacts f = null) => F = f ?? new();
        public readonly ClubAsk A = new(Part);
        public readonly Queue<Action> Groups = new();
        public readonly List<DayRow> Days = new();
        public readonly List<Match> Games = new(), Theirs = new();
        public readonly List<CompStory> Top = new(), Own = new(), Came = new(); public readonly List<(string List, CompStory Story)> Tried = new();
        public string OppName = "", Now = "";
        public readonly List<DayRow> Training = new();
        public TypedValue Opp, Date;
        public bool Table;
        public float From;
        public int BoardsOf = -1;
        public bool Up;            // made while the panel was up
    }

    private static Reading _own, _next;
    private static bool _stale, _broken, _up;
    private static float _nextAt, _paintAt, _closeAt;
    private static int _faults, _notes, _said, _voids, _painted = -1;

    private static VisualElement _tiles, _host, _panel;            // FM's tiles; ours
    private static ClubView _view;
    private static int _look;
    private static (float W, float H) _size;

    private static void Note(string s) { if (_notes++ < 120) Out.Line($"{Part}: {s}"); }
    private static bool Wanted => !_broken && Settings.On("ContinuePanel") && !Settings.PartOff(Part);

    static ContinueCard() => Layouts.Changed += () => { if (_at == At.Off && _host != null && (!Wanted || _look != Layouts.Continue)) Leave(); };

    // The panel is what is seen of the Continue
    internal static bool On => _at != At.Off;
    // For Home below it on a holiday: the panel has stood for longer than a day takes; the day it says; what it tells as news
    internal static bool Long(float now) => _up && _at is At.Called or At.Card && now - _upAt > 5f;
    internal static (int Year, int Month, int Day) Day => _own?.F.Today ?? default;
    internal static bool Reads => _next is { Up: true };
    internal static IReadOnlyList<CompStory> Stories => _own?.F.News;
    private static float _upAt;
    internal static bool Laid { get { if (!On || _host?.panel == null) return false; var l = _host.layout; return l.width > 1 && l.height > 1; } }

    internal static void NewSave()
    {
        Cut("another save"); Leave();
        Fm.Release(Heard); _button = null; _bound = -1;
        _own?.A.End(); _next?.A.End(); _own = _next = null; _stale = _bare = _listed = false; _voids = 0; _reads = _said = _runs = _ups = 0; _againAt = 0;
        _nextAt = Time.realtimeSinceStartup + 1.5f;
    }
    internal static void Stale() { _stale = true; _voids = 0; }

    private static void Down()
    {
        if (!_up) return;
        _up = false;
        _live?.End(); _live = null; _notesAsk?.End(); _notesAsk = null; _rowsAsk?.End(); _rowsAsk = null; _coming = null; _since = null; _newDay = false; _newAsk?.End(); _newAsk = null; _new = null; _newBeat = _dayBeat = -1; _scoresAsk?.End(); _scoresAsk = null;
        Fm.Release(Times); _place = null; _gen++;
        _nextAt = Time.realtimeSinceStartup + 0.3f;
    }

    private static void Fault(Exception e)
    {
        _broken = ++_faults >= ClubStage.MaxFaults;
        Note($"{(_broken ? "off for this session" : "this one left to FM")}: {Hover.FirstLine(e.Message)} {ClubPage.Where(e)}");
        try { Off(); } catch { _at = At.Off; }
        try { Leave(); } catch { }
        HandOn();                                                    // a press held back is never lost
    }

    // ---- the panel ----------------------------------------------------------------------------------------------------------------------------------

    private static VisualElement _seenCard;
    private static void Tiles(VisualElement card)
    {
        _seenCard = card;
        var t = card?.Q("CardContainer", (string)null)?.Q("CardContent", (string)null);
        if (t == null) throw new InvalidOperationException("FM's card is not made as expected");
        _tiles = t;
    }

    // The element that holds every screen of FM's: as its last child the panel lies over them all, and has FM's fonts
    private static VisualElement Root
    {
        get
        {
            if (Rail.Holder is { } h) return h;
            for (var e = _seenCard?.panel == null ? null : _seenCard; e != null; e = e.hierarchy.parent) if (e.name == "MainUIDocument-container") return e;
            return null;
        }
    }

    private static bool Mounted()
    {
        if (_host?.panel == null || _view == null || _look != Layouts.Continue) return false;
        var root = _host.hierarchy.parent;
        if (root == null || Root is { } r && r.Pointer != root.Pointer) return false;
        return Math.Abs(root.layout.width - _size.W) <= 1 && Math.Abs(root.layout.height - _size.H) <= 1;
    }

    private static bool Mount()
    {
        Leave();
        var root = Root;
        if (root == null) return false;
        var l = root.layout;
        if (!ContinuePlan.Fits(l.width, l.height)) { if (_small++ < 2) Note($"the screen is {l.width:0} x {l.height:0}, the panel needs {ContinuePlan.MinW:0} x {ContinuePlan.MinH:0}: FM's tiles shown"); return false; }
        BlackBox.Made("continue");
        _size = (l.width, l.height); _look = Layouts.Continue;
        var (x, y, w, h) = ContinuePlan.Place(_look, l.width, l.height);
        _host = new VisualElement { name = HostName, pickingMode = PickingMode.Ignore };
        var s = _host.style;
        s.position = Position.Absolute; s.left = 0; s.top = 0; s.right = 0; s.bottom = 0; s.display = DisplayStyle.None; s.opacity = 0;
        s.backgroundColor = new Color(10 / 255f, 15 / 255f, 30 / 255f, ContinuePlan.Low(_look) ? DimLow : Dim);      // light where the page behind stays in view
        Tip.Font(Rail.Words ?? _tiles, _host);
        _panel = new VisualElement { name = HostName + "-panel" };
        s = _panel.style;
        s.position = Position.Absolute; s.left = x; s.top = y; s.width = w; s.height = h;
        _host.Add(_panel);
        _view = new ClubView(HostName + "-view", Part, Clicked);
        _panel.Add(_view.Root);
        ClubStage.Dress(_host);
        root.hierarchy.Add(_host);
        _painted = -1;
        return true;
    }
    private static int _small;

    private static void Leave()
    {
        try { if (_tiles != null) _tiles.style.display = StyleKeyword.Null; } catch { }
        if (_host == null) return;
        try { _view?.Dispose(); } catch { }
        try { _host.RemoveFromHierarchy(); } catch { }
        _host = _panel = null; _view = null;
    }

    private static SIButton Shut => _tiles?.Q("close-button", (string)null)?.Q("buttons-controls-pc-default", (string)null)?.TryCast<SIButton>();
    private static void Clicked(string what)
    {
        if (what != "close" || _at != At.Card) return;
        try { if (Shut is { } b) { _byHand = true; b.Submit(); } else Note("FM's own close button not found"); }
        catch (Exception e) { Note("close: " + Hover.FirstLine(e.Message)); }
    }
    // FM takes its close button away at times
    private static bool CanClose()
    {
        try { return _at is At.Card or At.After && _tiles?.Q("ShouldShowCloseButton", (string)null) is { } e && e.resolvedStyle.display != DisplayStyle.None && Shut != null; }
        catch { return false; }
    }

    // ---- each frame -------------------------------------------------------------------------------------------------------------------------------

    internal static void Tick(float now)
    {
        if (_broken) { if (_held != null) HandOn(); return; }
        try
        {
            if (_at != At.Off) Run(now); else if (Wanted) Quiet(now); else if (_host != null) Leave();
        }
        catch (Exception e) { Fault(e); if (_next != null) { _next.A.End(); _next = null; _nextAt = now + 10f; } }
    }

    private static void Paint()
    {
        var f = _own.F;
        f.CanClose = CanClose();
        f.Coming(); f.Tell();
        var (_, _, w, h) = ContinuePlan.Place(_look, _size.W, _size.H);
        _view.Show(ContinuePlan.Build(f, _look, w, h));
    }

    private static void Live(float now)
    {
        if (_own == null || !_up) return;
        // FM works a value out anew only once nobody has it open, and takes some frames to see that nobody has: let go first, then asked again
        if (_newDay && _live != null) { _newDay = false; _live.End(); _scoresAsk?.End(); _scoresAsk = null; Scored.Clear(); _dayBeat = Beat.Count + Apart; }
        if (_dayBeat >= 0 && Beat.Count >= _dayBeat) { _dayBeat = -1; Today(); }
        if (Menus.Ours?.Unread is { } unread && unread != _own.F.Unread) { _own.F.Unread = unread; _gen++; }
        Newest(now);
        _live?.Pump(Idle.ForPage(1)); _rowsAsk?.Pump(Idle.ForPage(1)); Come(now); _notesAsk?.Pump(Idle.ForPage(1)); _scoresAsk?.Pump(Idle.ForPage(1));
        if (now >= _closeAt) { _closeAt = now + 0.25f; if (CanClose() != _own.F.CanClose) _gen++; }
        int v = _gen * 100000 + (_live?.Version ?? 0) + (_notesAsk?.Version ?? 0) * 7 + (_scoresAsk?.Version ?? 0) * 13;
        if (v != _painted && now >= _paintAt && !_view.Busy) { _painted = v; _paintAt = now + Every; Sort(); Paint(); }
        _view.Pump(2);
        Onward(now);
    }

    // On a holiday one panel stands for weeks (a month: 126 s, about 4 s a day): once some of the days read are gone, the next are read under
    // it, a millisecond a frame. FM answers while it works (0.52's run). The lists of the league's best are left as they are till it stops
    private static void Onward(float now)
    {
        if (_bare && _next == null && now >= _againAt && ClubOurs.Team != null && ClubOurs.Human != null && !MatchMode.Live) { _next = Start(now, true); return; }
        if (_next is { Up: false } && Moved() >= Gone) { _next.A.End(); _next = null; }        // begun before the press, of a day long gone
        if (_next == null)
        {
            if (_at is not (At.Called or At.Card) || now < _againAt || Moved() < Gone || MatchMode.Live || ClubOurs.Team == null || ClubOurs.Human == null) return;
            _next = Start(now, true);
            return;
        }
        var r = _next;
        if (!r.Up || !Filled(r, now, Idle.ForPage(_bare ? 3 : 1), false)) return;
        Whole(r); r.A.End(); _next = null;
        bool good = r.F.Today.Year > 0 && (r.Games.Count > 0 || _bare && r.F.Table.Count > 0);
        if (_bare)
        {
            Note($"{(good ? "filled" : "FM says too little, asked again")} with the panel up, {(now - r.From) * 1000:0} ms after it was begun, {r.A.Count} asks: {r.Games.Count} matches, {r.F.Table.Count} teams, {r.Training.Count(d => d.Told)} days of training; not answered: {r.A.Missing}");
            if (!good) { _againAt = now + 2f; return; }
            _bare = false; _stale = true; _againAt = now + 1f; _own.F.Fill(r.F); _gen++;       // (the league's lists and the colours wait for the next, out of sight)
            return;
        }
        if (_ups++ < 6) Note($"{Moved()} days on with the panel up: {(good ? "read again" : "FM says too little, asked again later")} in {(now - r.From) * 1000:0} ms, {r.A.Count} asks: date \"{r.Now}\", {r.Training.Count(d => d.Told)} of {r.Training.Count} days of training, {r.Games.Count} matches, news {string.Join(", ", new[] { ("top", r.Top.FirstOrDefault()), ("competition", r.Own.FirstOrDefault()) }.Concat(r.Tried.Select(x => (x.List, x.Story))).Select(x => $"{x.Item1} {(x.Item2 == null ? "none" : x.Item2.Age)}"))}; {r.F.Past.Count} results, {_own.F.Unread} unread; not answered: {r.A.Missing}");
        if (!good) { _againAt = now + 8f; return; }
        _againAt = now + 1f;
        _own.F.Take(r.F); _gen++;
    }
    private static float _againAt;

    // Something to show, whatever has been read. After a load the reading out of sight waited for a quiet moment, and whoever pressed Continue
    // or opened a page every few seconds never gave it one: FM's card came at every Continue of a career (0.58.1). False: your club isn't known
    private static bool _bare, _listed;
    private static bool Begin(float now)
    {
        if (_own != null) return true;
        if (ClubOurs.Club == null || ClubOurs.Team == null || ClubOurs.Human == null) { ClubOurs.Now(now); return false; }
        var h = HomeSite.Told; _own = new Reading(ContinueFacts.FromHome(h)) { From = now }; _bare = true;
        if (_next == null) _next = Start(now, true); else _next.Up = true;
        if (h == null) { _own.F.Club = _next.F.Club; _own.F.Comp = _next.F.Comp; _own.F.Colour = _next.F.Colour; _own.F.Today = _own.F.Of = _next.F.Today; _own.F.Minutes = _next.F.Minutes; }
        Note($"nothing read yet: up with {(h == null ? "the days" : "what Home knows")}, the rest is read under it");
        return true;
    }
    private static int _ups;
    private static int Moved()
    {
        var (a, b) = (_own.F.Of, _own.F.Today);
        return a.Year <= 0 || b.Year <= 0 ? 0 : (new DateTime(b.Year, b.Month, b.Day) - new DateTime(a.Year, a.Month, a.Day)).Days;
    }

    private static void Quiet(float now)
    {
        if (_next == null)
        {
            // made out of sight, for the next Continue
            if (_own != null && _view != null)
            {
                if (_host?.panel == null) { Leave(); return; }
                if (_painted != 0 && Calm.MayRead(Part)) { _painted = 0; Paint(); }
                if (_view.Busy && Idle.Take(now, out _)) _view.Pump(1);
            }
            else if (_own != null && now >= _mountAt && Calm.MayRead(Part)) { _mountAt = now + 5f; Mount(); }
            // read before the league was: once more for its lists
            bool lists = League.Ready && _own is { BoardsOf: < 0 } && !_listed && now - _own.From > 10f;
            if (now < _nextAt || !First && !_stale && !lists && now - _own.From < Old) return;
            if (League.BeforeCareer || MatchMode.Live || !First && !Calm.MayRead(Part) || !ClubOurs.Now(now)) return;
            _stale = false; _listed |= lists;
            _next = Start(now);
            return;
        }
        var r = _next;
        bool first = First; long until;
        if (first) until = Idle.ForPage(2);                         // not put off: the next Continue may come at any moment
        else
        {
            if (!Calm.MayRead(Part)) { r.From += Beat.Delta; return; }
            if (!Idle.Take(now, out until)) return;
        }
        if (!Filled(r, now, until, !first)) return;
        Whole(r);
        if (r.F.Today.Year == 0 || r.F.Table.Count + r.Games.Count == 0)
        {
            Note($"FM says too little about your club ({r.A.Count} asks; date \"{r.Now}\"; not answered: {r.A.Missing}): asked again later");
            r.A.End(); _next = null; _nextAt = now + (_voids++ < 4 ? first ? 2f : 8f : first ? 20f : 300f);
            return;
        }
        if (_reads++ < 4)
        {
            var f = r.F;
            Note($"read in {(now - r.From) * 1000:0} ms, {r.A.Count} asks: date \"{r.Now}\", {ContinuePlan.Clock(f.Minutes)}, {r.Days.Count} days of FM's calendar and {r.Training.Count(d => d.Told)} of {r.Training.Count} of its training with {r.Training.Sum(d => d.Events.Count(e => e.Session != ""))} sessions, events of kinds {string.Join(" ", r.Days.SelectMany(d => d.Events).Select(e => e.Type).Distinct().OrderBy(x => x).Take(12))}; {r.Games.Count} matches, form {f.OurForm} against {f.NextForm}; {f.Table.Count} teams, {f.Out.Count} out, news {r.Top.Count(s => s.Title != "")} top, {r.Own.Count(s => s.Title != "")} of the leagues; not answered: {r.A.Missing}");
        }
        r.A.End();
        if (r.F.Boards.Count == 0 && _own != null) r.F.Boards.AddRange(_own.F.Boards);       // the league is still being read again
        if (r.F.Fm.Count == 0 && _own != null) r.F.Fm.AddRange(_own.F.Fm);
        if (_own != null && _own.F.Colour != r.F.Colour) Leave();     // the ground lies under the rest: made again with it
        _own = r; _next = null; _painted = -1; _bare = false;
    }
    private static bool First => _own == null || _bare;
    private static int _reads;

    // Asks on; true once FM has said what it will. lists: the league's lists too
    private static bool Filled(Reading r, float now, long until, bool lists)
    {
        r.A.Pump(until);
        if (!r.A.Empty) return false;
        if (r.F.Today.Year == 0 && now - r.From < 1.5f) return false;       // which of the calendar's days are wanted goes by it
        if (r.Groups.Count > 0) { r.Groups.Dequeue()(); return false; }
        bool boards = !lists || Boards(r, now);
        if (!boards || !r.A.Settled(now, false, Cap)) { if (now - r.From < Cap * 2) return false; }
        // the names and kinds of the sessions hold nothing up, and came after the rest at times (logs of 0.45 to 0.48: 2 of 23 there): a little longer for them
        if (r.Rest < 0f) r.Rest = now;
        // (a row FM has no name for stays without one: where a day has others that are named, it isn't waited for)
        float most = r.Training.Any(d => d.Asked && (!d.Told || d.Events.Count > 0 && d.Events.All(e => e.Session == ""))) ? 1.5f : 0.3f;
        if (now - r.Rest < most && r.Training.Any(d => d.Asked && (!d.Told || d.Events.Any(e => e.Session == "" || e.Kind < 0)))) return false;
        return true;
    }
    private static float _mountAt;

    // ---- while it is up --------------------------------------------------------------------------------------------------------------------------------

    private static ClubAsk _live, _notesAsk, _scoresAsk;
    private static readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> Times = new();
    private static ClubAsk.Place _place;
    private static int _gen, _stops;
    private static string _stop = "";
    private static readonly List<(CompGame G, double[] N)> Scored = new();

    private static void Listen()
    {
        Fm.Release(Times); _live?.End();
        _place = ClubAsk.PlaceOf(ClubOurs.Club, ClubOurs.Team, null, null);
        _stop = ""; _since = null; _newDay = false; _heard = false;
        var f = _own.F;
        void Hear(string path, Action<TypedValue> sink) => Times.Add(Fm.Within(_place.Key, path, v => { if (_up && v != null) sink(v); }));
        Hear("game.CurrentGameDate", v =>
        {
            string s = v.AsString() ?? "";
            var d = ContractPlan.GameDate(s); int m = ContinuePlan.TimeIn(s);
            if (d.Year > 0 && d != f.Today) { f.Today = d; _gen++; _newDay = true; }
            if (m >= 0 && m != f.Minutes) { f.Minutes = m; _gen++; }
        });
        Hear("game.LastStopDate", v => { string s = v.AsString() ?? ""; if (s == _stop || v.Get() == null) return; _stop = s; _since = Fm.Rewrap(v); Messages(); });
        Today();
    }

    // Asked for again as each day begins (Live): on a holiday FM's first answer stood for weeks (0.53)
    private static bool _newDay;
    private static void Today()
    {
        _live?.End(); _live = new ClubAsk(Part) { Stays = true, At = _place };
        Scored.Clear();
        _live.List(ClubOurs.Human, "HumanTodayFixtures", rows =>
        {
            _scoresAsk?.End(); _scoresAsk = new ClubAsk(Part) { Stays = true, At = _place };      // Stays: Continue may be pressed again while the panel still fades out
            Scored.Clear(); var a = _scoresAsk;
            foreach (var row in rows)
            {
                var g = new CompGame { Home = new(), Away = new() }; var n = new[] { double.NaN, double.NaN };
                Scored.Add((g, n));
                a.Named(row, "HomeTeam", g.Home, 0, false); a.Named(row, "AwayTeam", g.Away, 0, false);
                a.Text(row, "HomeTeam.ShortName", s => g.Home.Brief = s, false); a.Text(row, "AwayTeam.ShortName", s => g.Away.Brief = s, false);
                a.Ask(row, "HasFinalResult", v => g.Over = ClubAsk.Yes(v), false);      // not HasResult: FM gives a match still to come the result 0 - 0
                a.Num(row, "HomeScore", x => n[0] = x, false); a.Num(row, "AwayScore", x => n[1] = x, false);
            }
        }, false, most: 8);
    }

    private const int Apart = 3;                                   // beats between letting go of a value and asking for it again (RailRead)
    private static ClubAsk _newAsk; private static ContinueNote _new; private static int _newBeat = -1, _dayBeat = -1, _news; private static float _newAt; private static bool _heard;

    // Mail: there is one more unread, or fewer. FM's list of what has come since the last stop is held open by its own card, out of sight, and
    // stood at 12 for a whole holiday while 93 came (0.55). The newest unread one is asked for by itself, as the page list's hover does
    internal static void Mailed() { if (!_up) return; _newAsk?.End(); _newAsk = null; _new = null; _newBeat = Beat.Count + Apart; }
    private static void Newest(float now)
    {
        if (_newBeat >= 0 && Beat.Count >= _newBeat)
        {
            _newBeat = -1;
            if (ClubOurs.Human == null || _place == null) return;
            const string one = "HumanPortalNewestUnreadMessage.";
            var n = _new = new ContinueNote(); _newAt = now;
            var a = _newAsk = new ClubAsk(Part) { Stays = true, At = _place };
            a.Words(ClubOurs.Human, one + "NewsTitleString", s => n.Title = s, false);
            a.Text(ClubOurs.Human, one + "NewsPersonSender.Name", s => n.From = s, false);
            a.Text(ClubOurs.Human, one + "NewsItemTimeSent", s => n.Time = s, false);
        }
        _newAsk?.Pump(Idle.ForPage(1));
        if (_new is not { } got || got.Title == "" && now - _newAt < 2f || (got.From == "" || got.Time == "") && now - _newAt < 0.4f) return;
        _new = null;
        bool came = _own.F.Arrived(got); _heard |= came; if (came) _gen++;
        if (_news++ < 8) Note($"{_own.F.Unread} unread: the newest {(got.Title == "" ? "isn't told" : came ? "is another one" : "is the same")}, sent {got.Time}");
    }

    private static TypedValue _since;                              // when the game last stood still: FM's own tile counts from there
    private static ClubAsk _rowsAsk;
    private static List<ContinueNote> _coming; private static int _comingN; private static float _comingAt;
    private static void Messages()
    {
        if (_since == null) return;
        var at = ClubAsk.PlaceOf(ClubOurs.Club, ClubOurs.Team, null, null, null, ("date", _since)); string said = _stop;
        _notesAsk?.End();
        var a = _notesAsk = new ClubAsk(Part) { Stays = true, At = at };
        a.List(ClubOurs.Human, "HumanIncomingMessages", rows =>
        {
            if (_stops++ < 3) Note($"{rows.Count} messages since \"{said}\"");
            _rowsAsk?.End(); var r = _rowsAsk = new ClubAsk(Part) { Stays = true, At = at };
            var l = _coming = new List<ContinueNote>(); _comingN = rows.Count; _comingAt = Time.realtimeSinceStartup;
            foreach (int i in new[] { 0, 1, rows.Count - 2, rows.Count - 1 }.Where(i => i >= 0 && i < rows.Count).Distinct().OrderBy(i => i))
            {
                var row = rows[i]; var n = new ContinueNote();
                l.Add(n);
                r.Words(row, "NewsTitleString", s => { n.Title = s; _gen++; }, false);
                r.Text(row, "NewsItemAgeRoundedString", s => n.Age = s, false);
                r.Text(row, "NewsPersonSender.Name", s => { n.From = s; _gen++; }, false);
                r.Text(row, "NewsItemTimeSent", s => { n.Time = s; _gen++; }, false);
            }
            r.Pump(Idle.ForPage(1));
        }, false, most: 200);
        a.Pump(Idle.ForPage(1));
    }

    // The new ones take the old ones' place whole: the line doesn't stand empty in between
    private static void Come(float now)
    {
        if (_coming == null || now - _comingAt < 0.6f && _coming.Any(n => n.Title == "" || n.Age == "" || n.Time == "")) return;
        var f = _own.F;
        f.NotesN = _comingN; if (!_heard) { f.Notes.Clear(); f.Notes.AddRange(ContinueFacts.Newest(_coming)); }
        _coming = null; _gen++;
    }

    // Today's matches that have a score by now
    private static void Sort()
    {
        var f = _own.F;
        f.Scores.Clear();
        foreach (var (g, n) in Scored)
            if (DayRule.Began(g.Over, n[0], n[1]) && g.Home.Is && g.Away.Is) { g.Score = $"{n[0]:0} - {n[1]:0}"; f.Scores.Add(g); }
    }

    // ---- read ahead ----------------------------------------------------------------------------------------------------------------------------------------

    private static Reading Start(float now, bool up = false)
    {
        TypedValue club = ClubOurs.Club, team = ClubOurs.Team, human = ClubOurs.Human, comp = ClubOurs.Comp;
        var r = new Reading { From = now, Up = up };
        var f = r.F; var a = r.A;
        a.At = ClubAsk.PlaceOf(club, team, null, null, null, ("previousamount", TypedValue.Create(5)), ("futureamount", TypedValue.Create(8)), ("debugsearchid", TypedValue.Create(0)), ("number", TypedValue.Create(6)), ("comp", comp), ("competition", comp));
        void In(Action asks) => r.Groups.Enqueue(asks);
        Fm.Once("game.CurrentGameDate", v => { r.Now = v?.AsString() ?? ""; f.Today = ContractPlan.GameDate(r.Now); f.Minutes = ContinuePlan.TimeIn(r.Now); if (v?.Get() != null) r.Date = Fm.Rewrap(v); });
        if (_button == null) { _button = ClubAsk.PlaceOf(null, null, null); Heard.Add(Fm.Within(_button.Key, "continue.State", v => { if (StateOf(v) is >= 0 and var n) _bound = n; })); }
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
        // the training of this week and the two after it, a day at a time; "days" alone is this week's, should FM not give the weeks
        In(() =>
        {
            void Day(TypedValue row)
            {
                var d = new DayRow { Src = row };
                r.Training.Add(d);
                a.Ask(row, "Date", v => { d.Date = TransferPlan.DateOf(v.AsString() ?? ""); if (d.Date.Year > 0 && !d.Asked && Near(d.Date, f.Today)) { d.Asked = true; Sessions(r, d); } }, false);
            }
            a.List(human, "TrainingCalendar.DaysOverview", rows => { foreach (var row in rows) Day(row); }, false, most: 14);
            if (r.Date == null) return;
            var on = ClubAsk.PlaceOf(club, team, null, null, null, ("date", r.Date));
            a.List(human, "TrainingCalendar.WeeksOverview", weeks =>
            {
                foreach (var week in weeks.Take(3)) foreach (string day in WeekDays) a.Ask(week, day, v => { if (v.Get() != null) Day(Fm.Rewrap(v)); }, false, on);
            }, false, on, 3);
        });
        In(() => a.List(team, "FixtureList", rows => Matches(r, rows, r.Games, true), most: 14));
        In(() => a.List(team, "CurrentInjuryList", rows =>
        {
            f.OutIn = true; f.Out.Clear();
            foreach (var row in rows)
            {
                var o = new ContinueOut();
                f.Out.Add(o);
                a.Injured(row, o.Who, s => o.Brief = s, s => o.Back = s);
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
        // on a holiday FM's two lists stand still, and its card holds "incoming news" open, empty: others that nothing on the screen has open
        // are tried besides, two stories of each. The log says how old each list's first is
        if (up) foreach (var (path, at) in new[] { ("HumanTeamStories", ClubAsk.PlaceOf(club, team, null, null, null, ("number", TypedValue.Create(4)), ("newscontextteam", team))), ("OtherStories", a.At) })
            In(() => a.List(human, path, rows => { foreach (var row in rows.Take(2)) { var s = new CompStory(); r.Came.Add(s); r.Tried.Add((path, s)); CompSite.Story(a, row, s); } }, false, at, 2));
        return r;
    }

    private static bool Near((int Year, int Month, int Day) d, (int Year, int Month, int Day) today)
    {
        if (today.Year <= 0) return true;
        int n = (new DateTime(d.Year, d.Month, d.Day) - new DateTime(today.Year, today.Month, today.Day)).Days;
        return n >= 0 && n < Ahead;
    }

    private static ClubAsk.Place _button;
    private static readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> Heard = new();
    private static int StateOf(TypedValue v)
    {
        if (Fm.Num(v) is { } n) return (int)n;
        return Enum.TryParse(v?.AsString() ?? "", out FM.UI.ContinueManagerModule.ContinueFlowState s) ? (int)s : -1;
    }

    private static readonly string[] WeekDays = { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday" };
    private static void Sessions(Reading r, DayRow d) => r.A.List(d.Src, "Events", rows =>
    {
        d.Told = true; d.Events.Clear();
        foreach (var row in rows) { var e = new Ev(); d.Events.Add(e); r.A.Text(row, "SessionName", s => e.Session = s, false); r.A.Num(row, "SessionType", n => e.Kind = (int)n, false); }
    }, false, most: 6);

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
                a.Text(row, "SessionName", s => e.Session = s, false); a.Num(row, "SessionType", n => e.Kind = (int)n, false);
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
        f.Fm.Clear(); f.Fm.AddRange(ContinueFacts.Fresh(r.Top.Concat(r.Came).Concat(r.Own)).Take(6));
        f.OurForm = Form(r.Games, Us);
        string opp = League.TeamKey(r.OppName);
        f.NextForm = r.OppName == "" ? "" : Form(r.Theirs, n => n == r.OppName || opp != "" && League.TeamKey(n) == opp);

        f.Past.Clear();
        foreach (var m in r.Games)
        {
            var g = m.G; if (!g.Over || g.One?.Is != true || !g.Two.Is || double.IsNaN(g.OneN) || double.IsNaN(g.TwoN) || TransferPlan.DateOf(g.Day) is not { Year: > 0 } on) continue;
            g.Side(Us); f.Past.Add((on, ContinueFacts.Report(f.Club, g.Opp, g.Home, g.Home ? g.OneN : g.TwoN, g.Home ? g.TwoN : g.OneN)));
        }
        f.Past.Sort((x, y) => ContinuePlan.Number(y.On).CompareTo(ContinuePlan.Number(x.On))); if (f.Past.Count > 4) f.Past.RemoveRange(4, f.Past.Count - 4);

        // the days are ours to count; FM's calendar says what is on in them
        f.Days.Clear();
        f.Of = f.Today;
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
                d.Games.Add(new ContinueGame { Opp = g.Opp, Comp = g.Comp, Colour = ClubInk.Seen(m.One, m.Two), At = g.Neutral ? "N" : g.Home ? "H" : "A", Time = g.Time, Result = g.Over ? g.Score : "" });
            }
            var trained = r.Training.Where(x => x.Date == d.Date && x.Told).OrderByDescending(x => x.Events.Count(e => e.Session != "")).FirstOrDefault();
            d.Open = trained == null; string sum = "";
            if (trained != null) foreach (var e in trained.Events.Where(e => e.Session != "")) d.Train(e.Session, e.Kind);
            foreach (var e in r.Days.Where(x => x.Date == d.Date).SelectMany(x => x.Events))
            {
                if (e.Session != "") { if (trained == null) d.Train(e.Session, e.Kind); }
                else if (e.Type == 1 && e.Opp.Is && e.Team != "") d.Games.Add(new ContinueGame { Opp = e.Opp, Team = ContinuePlan.Side(e.Team, f.Club.Name), At = e.At == "" ? "" : e.At.Substring(0, 1).ToUpperInvariant(), Result = e.Result });
                else if (e.Type > 4 && e.Title != "") { if (e.Type == ContinueDay.Summary) sum = e.Title; else d.Other.Add(e.Title); }
            }
            if (d.Sessions.Count == 0 && sum != "") d.Other.Add(sum);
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
