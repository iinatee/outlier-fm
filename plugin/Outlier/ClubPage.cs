using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// 0.10.16: a club's own page, any club's (owner 22 Dec 18:58: "The WTS skin also has a great club overview and history
// screens ... All of this should be done without compromising performance"; 19:11 "Build both as drawn"; 19:13 the listed
// players on data, hover icons on every player row, cleaner transfers). ClubPlan says what goes where, ClubView draws it,
// ClubStage puts it in FM's page's place. Here: what is asked of FM, and when.
//
//  * Your own club is read once the career has loaded and again after a Continue, in quiet moments, its pictures too: its page
//    opens with everything on it. It is read again behind the page, and a tile that says something else is made again.
//  * Another club's is read as it opens, out of sight until it is complete (Cap at the most).
//  * Where Outlier's page doesn't fit (narrower than ClubPlan.Fits), for a country, or on a fault, FM's page is shown; on a
//    narrow one with the squad data over its news (ClubSite), as before.
//
// Read only. [Views] ClubOverview.
internal static class ClubPage
{
    private const float Cap = 1.2f, HoldCap = 1.8f;
    private const string Season_ = "DomesticDivision.SeasonTransferInfo.";

    // What a season option of FM's says and what it is asked by
    private sealed class Option { public string Text = ""; public TypedValue Year; }

    // One reading of one club
    private sealed class Reading
    {
        public readonly ClubFacts F = new();
        public readonly ClubAsk A = new("clubpage");
        public TypedValue Club, Team, Year;
        public ClubAsk.Place Now, Without;           // this season, the team with the ball; and without it
        public bool Asked, IsClub = true, Complete, Behind, MoreAsked;
        public float From;
        public int Built = -1;
        public List<TypedValue> Last, LastWithout, Report;
        public bool MenAsked, WithoutAsked;
        public readonly List<string> LastNames = new();
        public readonly List<Man> OutOf = new();
        public readonly List<Game> Games = new();
        public bool Again;                            // asked once more from the place of FM's own page
        public string Position = "";
        public readonly List<Option> Options = new();
        public Option Now_ = new();
        public string Season = "";                    // "": this one
        public readonly Dictionary<string, Deals> Seasons = new();
        public string Sym;
        public readonly Dictionary<Man, League.Known> Data = new();
        public OtherLeagues.Whose Whose;
        public readonly List<(SI.Bindable.Bindings.Key, SI.Bindable.Bindings.ValueChangedCallback)> LeagueAsks = new();
        public bool DataDone; public float DataFrom = -1f;      // since when the figures could come (the league read)
        public int ExpStep;                           // the expected eleven: 0 to ask, 1 asked, 2 the other way too, 3 settled
        public float ExpAsked, ExpAt;                 // asked first; asked or answered last
        public string ExpFrom = "";
        public List<Man> ExpNew, ExpOut;              // as FM gives them, until all are named; and where they stand without the ball
        public object NewsFrom; public int NewsN; public bool NewsSeen;
        public float NewsNext;
        public bool Void => Team == null && F.Founded == "" && F.Honours.Count == 0;
        public void End() { A.End(); Fm.Release(LeagueAsks); }
    }

    private sealed class Deal_ { public TypedValue Src; public double Fee = double.NaN; public bool Loan, Asked; public Move M = new(); }
    private sealed class Deals { public readonly List<Deal_> In = new(), Out = new(); public int InN = -1, OutN = -1; public double InSum = double.NaN, OutSum = double.NaN; public bool GotIn, GotOut, Names; public ClubAsk.Place At; public float Asked = Time.realtimeSinceStartup; }

    private static readonly ClubWatch Watch = new("BindingRoot", "club", "FirstTeam", ClubStage.Clubs);
    // Club > Overview (0.10.17, the owner 22 Dec 20:31 "Nothing seems different for my own"): your club's page in its place, FM's behind a button
    private const string HomeTile = "ClubScreenOverviewBlock";
    private static readonly ClubWatch HomeWatch = new("TeamAndPersonRemapper", null, HomeTile);
    private static ClubStage Stage = new("olr-club", "clubpage", Clicked);
    private static ClubStage _parked;                  // Club > Overview's, kept as drawn while another club's page is over it
    private static bool _homeFound;                    // _found is on Club > Overview
    private static Reading _r, _next, _own;            // on the page; to take its place; your own club's, read ahead
    internal static ClubFacts Ours => _own?.F;         // for the list's tooltips (RailRead)
    private static bool _broken, _held, _shown, _ownStale;
    private static VisualElement _found, _left;        // _left: a page left to FM
    private static float _openedAt, _goneAt = -1f, _look, _sizeAt, _factor = 1;
    // A reading FM left half unanswered (ClubRead.Thin, Less) is asked for again, this often and so many seconds after it
    private const int Tries = 3; private const float Wait = 5f;
    private static float _againAt = -1f; private static int _tries, _lessNotes;
    private static bool _factorKnown;
    private static string _factorSym;
    private static int _notes, _pages, _making;

    private static void Note(string s) { if (_notes++ < 24) Out.Line("clubpage: " + s); }

    // ---- FM opens the page ----------------------------------------------------------------------------------------------------------

    // Fade's hook for every screen FM opens. True: held out of sight until Outlier's page is there.
    public static bool Opened(VisualElement element)
    {
        if (_broken || element == null || MatchMode.Live || !Settings.On("ClubOverview")) return false;
        _held = _ours = false;
        void Hold(VisualElement el) { _shown = false; _held = Fade.Hold(el, Ready, HoldCap, 0.14f); }
        var p = Watch.Opened(element, Hold);
        if (p == null && !_held && Settings.On("ClubOverviewOwn")) p = HomeWatch.Opened(element, Hold);
        if (p != null) { _ours = true; Notice(p); }
        return _held;
    }
    private static bool _ours;      // the page just opened is a club's

    // Club > Overview is one of FM's standing screens: it is filled by a switch (#IsFMC) as it is shown, before it is drawn
    public static void Switched(VisualElement sw)
    {
        if (_broken || MatchMode.Live || !Settings.On("ClubOverview") || !Settings.On("ClubOverviewOwn")) return;
        if (Stage is { On: true, Home: true } && ClubStage.Showing(Stage.Card) || _parked != null || _found != null) return;
        VisualElement at = sw;
        for (int up = 0; at != null && at.name != "TeamAndPersonRemapper"; up++) at = up < 10 ? at.hierarchy.parent : null;
        if (at == null) return;
        _held = _ours = false;
        if (HomeWatch.Opened(at, el => { _shown = false; _held = Fade.Hold(el, Ready, HoldCap, 0.14f); }) is { } p) { _ours = true; Notice(p); }
    }
    private static bool Ready() => _broken || _shown || (_ours ? !Stage.On && _found == null : !Watch.Waiting && !HomeWatch.Waiting);

    // The page's first column, from the watch or the census.
    public static void Notice(VisualElement first)
    {
        if (_broken || first == null) return;
        if (_left != null && _left.Pointer == first.Pointer) return;
        if (Stage.On && Stage.Found.Pointer == first.Pointer) { _shown = _r != null && Stage.View.Any && !Stage.View.Busy; return; }
        if (_found != null && _found.Pointer == first.Pointer) return;
        bool home = first.name == HomeTile;
        if (home ? !Settings.On("ClubOverviewOwn") : !ClubStage.Clubs(first)) return;
        if (_parked != null && _parked.Found.Pointer == first.Pointer) return;   // Live brings it back
        var card = ClubStage.CardOf(first);
        if (card == null) { _left = first; if (!home) ClubSite.Notice(first); return; }
        if (home) { _parked?.Leave(); _parked = null; }
        else if (Stage is { On: true, Home: true }) { _parked = Stage; Stage = new("olr-club", "clubpage", Clicked); }
        Drop();
        _homeFound = home;
        _found = first; _openedAt = Time.realtimeSinceStartup; _shown = false; _look = 0;
    }

    private static void Drop()
    {
        Stage.Leave();
        if (_r != _own) _r?.End();
        if (_next != _own) _next?.End();
        _r = _next = null; _found = null; _goneAt = -1f;
    }

    private static void LeaveToFm(string why, bool data)
    {
        var f = _found ?? Stage.Found;
        Drop();
        _left = f;
        Note(why);
        if (data && f != null && f.name != HomeTile) ClubSite.Notice(f);
    }

    // A fault costs the page it came on; the next is tried again (0.10.20: one fault kept FM's pages for the whole session)
    private static int _faults;
    private static void Fail(Exception e, float now)
    {
        _broken = ++_faults > ClubStage.MaxFaults;
        try
        {
            var f = _found ?? Stage.Found;
            Drop();
            if (_broken) { _parked?.Leave(); _parked = null; }
            _own?.End(); _own = null; _aheadNext = now + 30f;   // what was read may be what it fell over
            if (f != null) { _left = f; if (f.name != HomeTile) ClubSite.Notice(f); }
        }
        catch { }
        Out.Line($"clubpage: {(_broken ? "off for this session" : "this page left to FM")}: {Hover.FirstLine(e.Message)} {Where(e)}");
    }

    // Which of Outlier's code a fault came through, and which of the game's
    internal static string Where(Exception e)
    {
        var at = ((e.StackTrace ?? "") + "\n").Split('\n').Select(l => l.Trim()).Where(l => l.StartsWith("at Outlier.")).Take(4).Select(l => Cut(l.Substring(11)));
        var game = (e.Message ?? "").Split('\n').Skip(1).Select(l => l.Trim()).Where(l => l.StartsWith("at ")).Take(5).Select(l => Cut(l.Substring(3)));
        return "[" + string.Join(" < ", at) + "] game [" + string.Join(" < ", game) + "]";
        static string Cut(string l) { int i = l.IndexOf('('); return (i > 0 ? l.Substring(0, i) : l).Trim(); }
    }
    private static float _aheadNext;

    public static void NewSave()
    {
        Drop(); Watch.Drop(); HomeWatch.Drop(); _parked?.Leave(); _parked = null;
        _own?.End(); _own = null; _ownStale = false; _left = null;
        _factorKnown = false; _factor = 1; _factorSym = null; ClubBoardRead.NewSave(); _requests = false;
    }
    public static void Stale() { _ownStale = true; _tries = 0; ClubBoardRead.Want(); }

    // What the board says and is asked stands in the header of Club > Overview (ClubBoard): drawn again when it says something new. True: the page waits for the first of it
    private static int _board, _choices; private static bool _requests;      // _requests: the list of those made is open
    private static bool Board(float now)
    {
        if (!Stage.Home) return false;
        FmButton.Choosing(now); if (FmButton.Choices != _choices) { _choices = FmButton.Choices; if (FmButton.Chosen.Key?.StartsWith("board ", StringComparison.Ordinal) == true) ClubBoardRead.Used(now); }
        ClubBoardRead.Live(now); if (_board != ClubBoardRead.Version) { _board = ClubBoardRead.Version; _r.Built = -1; }
        return !_shown && ClubBoardRead.Waits(_openedAt, now);
    }

    // ---- each frame --------------------------------------------------------------------------------------------------------------------

    public static void Tick(float now)
    {
        if (_broken) return;
        try
        {
            if (Watch.Look(now) is { } p) { if (Watch.Said != "" && _pages == 0) Note(Watch.Said); _ours = true; Notice(p); }
            if (HomeWatch.Look(now) is { } q) { _ours = true; Notice(q); }
            if (_parked != null && _found == null && now >= _parkLook)
            {
                _parkLook = now + 0.1f;
                if (!ClubStage.Showing(Stage.Card) && ClubStage.Showing(_parked.Card)) Unpark(now);
            }
            if (_found != null) Page(now);
            else if (Stage.On) Live(now);
            if ((!Stage.On || _goneAt >= 0) && _found == null && !Watch.Waiting && !HomeWatch.Waiting) Ahead(now);
        }
        catch (Exception e) { Fail(e, now); }
    }

    private static float _parkLook;
    private static void Unpark(float now)
    {
        var to = _parked; _parked = null;
        Drop();
        Stage = to;
        Renew(now);
    }
    // Club > Overview stands where it was drawn: read again, and only what changed is made again
    private static void Renew(float now)
    {
        _openedAt = now;
        if ((ClubOurs.Club ?? HomeClub()) is not { } club || club.Get() == null) return;
        Begin(club, now);
        _shown = true;
    }
    private static TypedValue HomeClub() => Fm.Rewrap(Fm.Context(Stage.Found ?? _found, "club", out _, true));

    // FM's page is there: whose it is, and whether Outlier's fits
    private static void Page(float now)
    {
        if (_found.panel == null) { if (now - _openedAt > 2f) Drop(); return; }
        var card = ClubStage.CardOf(_found);
        if (card == null) { Drop(); return; }
        if (!ClubStage.Room(card, ClubPlan.MinW, ClubPlan.MinH, out float w, out float h, out float k)) { if (now - _openedAt > 3f) Drop(); return; }
        if (!ClubPlan.Fits(w, h)) { LeaveToFm($"the page is {w:0} x {h:0}, Outlier's needs {ClubPlan.MinW:0} x {ClubPlan.MinH:0}: FM's shown with the squad data", true); return; }
        var club = _homeFound ? ClubOurs.Club ?? HomeClub() : Fm.Rewrap(Fm.Context(_found, "club", out _));
        if (club?.Get() == null) { if (now - _openedAt > 1f) LeaveToFm("no club behind the page: FM's shown", false); return; }
        var found = _found;
        Stage.Leave(); Stage.Home = _homeFound;
        if (!Stage.Mount(found, card, w, h, k)) { LeaveToFm("FM's page is not made as expected: left as it is", true); return; }
        _found = null;
        Begin(club, now);
        Live(now);
    }

    private static void Begin(TypedValue club, float now)
    {
        if (_r != null && _r != _own) _r.End();
        if (_next != null && _next != _own) _next.End();
        _next = null; _shown = false; _againAt = -1f; _tries = 0; _requests = false; if (Stage.Home) ClubBoardRead.Want();
        bool ours = ClubOurs.Is(club);
        if (ours && _own is { Complete: true } && !_ownStale)
        {
            _r = _own; _r.Built = -1; _r.Season = ""; _r.F.Chosen = null;
            _next = Start(club, now, true);           // the same again behind it: FM may say something new
            _next.Behind = true;
        }
        else _r = Start(club, now, ours);
        foreach (var x in new[] { _r, _next }) if (x != null) { x.F.Home = Stage.Home; x.F.Links = !Stage.Home; }
    }

    private static Reading Start(TypedValue club, float now, bool ours)
    {
        var r = new Reading { Club = club, From = now };
        r.F.Ours = ours;
        SaveCheck.Club(club);
        First(r);
        return r;
    }

    // The page on screen (or on its way to it)
    private static void Live(float now)
    {
        if (Stage.Card.panel == null)
        {
            // FM may bring the same page back: kept for a while
            if (_goneAt < 0) { _goneAt = now; if (Stage.Home) Stage.Return(); }
            else if (now - _goneAt > 20f && !Stage.Home) Drop();
            return;
        }
        if (_goneAt >= 0) { _goneAt = -1f; _look = 0; if (Stage.Home) Renew(now); }
        if (now >= _look)
        {
            _look = now + 0.3f;
            if (Stage.Home && _ownStale && _next == null && _againAt < 0 && _tries < Tries && _r is { Complete: true } && ClubStage.Showing(Stage.Card)) Renew(now);
            // the same page for another club, or another size
            var club = Stage.Home ? ClubOurs.Club : Fm.Rewrap(Fm.Context(Stage.Found, "club", out _));
            if (club?.Get() != null && _r != null && !Same(club, _r.Club)) { Stage.Return(); Begin(club, now); }
        }
        if (_r == null) return;
        // another size: looked at every frame until the page is up, so that it is drawn once, under the line with Close that comes in over it (MatchOut)
        if (!Stage.Away && (!_shown || now >= _sizeAt))
        {
            _sizeAt = now + 0.1f;
            if (ClubStage.Room(Stage.Card, ClubPlan.MinW, ClubPlan.MinH, out float w, out float h, out float k) && Stage.Other(w, h, k, 2))
            {
                if (!ClubPlan.Fits(w, h)) { LeaveToFm($"the page became {w:0} x {h:0}, Outlier's needs {ClubPlan.MinW:0} x {ClubPlan.MinH:0}: FM's shown", true); return; }
                Stage.W = w; Stage.H = h; Stage.K = k; _r.Built = -1;
            }
        }
        Again(_r, now);
        Step(_r, now, !_r.Complete);
        if (!_r.IsClub) { LeaveToFm("not a club: FM's page shown", false); return; }
        if (_r.Complete && _r.Void) { LeaveToFm($"FM said nothing about this club: its page shown (not answered: {_r.A.Missing})", true); return; }
        if (_r.Complete && _r.F.Ours && _r != _own && _own is { Complete: true } && ClubRead.Thin(_r.F) && !ClubRead.Thin(_own.F))
        {
            // read anew after a Continue, and FM gave next to nothing: the last full reading of your club, not an empty page
            if (_lessNotes++ < 6) Note($"FM gave no matches, table or team: the reading before it shown, asked once more in {Wait:0} s (not answered: {_r.A.Missing})");
            _r.End(); _r = _own; _r.Built = -1; _r.Season = ""; _r.F.Chosen = null; _r.F.Home = Stage.Home; _r.F.Links = !Stage.Home;
            _againAt = now + Wait;
        }
        if (_next == null && _againAt >= 0 && now >= _againAt && !Stage.Away && ClubStage.Showing(Stage.Card))
        {
            _againAt = -1f; _tries++;
            _next = Start(_r.Club, now, _r.F.Ours);
            _next.Behind = true; _next.F.Home = _r.F.Home; _next.F.Links = _r.F.Links;
        }
        bool ready = _next != null && Step(_next, now, false) && _next.DataDone;
        if (ready && (_next.Void || ClubRead.Keep(_next.F, _r.F, _tries >= Tries)))
        {
            if (_lessNotes++ < 6) Note($"read again, but with less in it: not shown{(_tries < Tries ? $", asked once more in {Wait:0} s" : "")} (not answered: {_next.A.Missing})");
            _next.End(); _next = null; ready = false;
            if (_tries < Tries) _againAt = now + Wait;
        }
        if (ready && Stage.View is { Busy: false })
        {
            if (_r != _own) _r.End();
            if (_next.F.Ours) _own?.End();
            _next.Season = _r.Season; _next.F.Chosen = _r.F.Chosen;
            if (_next.Season != "") Deal(_next, _next.Season);
            if (!Stage.Home) _next.F.News.AddRange(_r.F.News); _next.NewsFrom = _r.NewsFrom; _next.NewsN = _r.NewsN; _next.NewsSeen = _r.NewsSeen; _next.F.NewsIn |= _r.F.NewsIn;
            _r = _next; _next = null; _r.Behind = false;
            if (_r.F.Ours) { _own = _r; _ownStale = false; }
        }
        if (Board(now) || !_r.Complete || Stage.Away) return;
        if (!_shown && !_r.NewsSeen && !Stage.Home && now - _openedAt < 0.2f) return;   // FM's list of stories comes a moment after its page
        // another season chosen: the one shown stays until its names are in
        if (_r.Season != "" && _r.Seasons.TryGetValue(_r.Season, out var ds) && now - ds.Asked < 0.8f && (!ds.Names || Listed(ds).Any(x => !x.M.P.Is))) return;
        if (_r.Built != _r.A.Version && (_shown == false || !Stage.View.Busy) && !(_shown && FmButton.Choosing(now)) && (_r.Built < 0 || _r.A.Empty))
        {
            _r.Built = _r.A.Version;
            Derive(_r);
            var page = ClubPlan.Build(_r.F, Stage.W, Stage.H); if (_requests && ClubBoard.Asked(_r.F, page) is { } list) page.Add(list);
            Stage.View.Show(page);
            _shirtsAt = now + ShirtBy;
        }
        long t0 = Stopwatch.GetTimestamp();
        bool done = Stage.View.Pump(_shown ? 1.5 : 12);
        if (!_shown) _making += (int)((Stopwatch.GetTimestamp() - t0) * 1_000_000 / Stopwatch.Frequency);
        if (done && _r.F.Ours && _r != _own) { _own?.End(); _own = _r; _ownStale = false; }
        if (done && _r.DataDone && _next == null && _againAt < 0 && _tries < Tries && ClubRead.Thin(_r.F))
        {
            if (_lessNotes++ < 6) Note($"FM gave no matches, table or team: asked once more in {Wait:0} s (not answered: {_r.A.Missing})");
            _againAt = now + Wait;
        }
        if (done && _shown) ShirtsIn(_r, now);
        if (!done || _shown) return;
        _shirtsAt = now + ShirtBy;
        _shown = true; _faults = 0;
        if (_pages++ < 8)
            Note($"shown {(now - _openedAt) * 1000:0} ms after FM's page ({(_r == _own && _r.Complete && _next != null ? "read ahead" : $"{_r.A.Count} asks")}, {Stage.View.Made} elements in {_making / 1000f:0.0} ms{(_held ? "" : ", in view")}; not answered: {_r.A.Missing})");
        _making = 0;
    }

    // What FM didn't answer from a place of Outlier's making is asked once more from FM's own page, which has all it needs by then
    private static void Again(Reading r, float now)
    {
        if (r.Again || Stage.Home || !r.Asked || !r.A.Empty || now - r.From < 0.35f) return;
        r.Again = true;
        var page = Stage.Found.hierarchy.parent;
        if (r.Seasons.TryGetValue("", out var d) && !d.GotIn && !d.GotOut && ClubAsk.PlaceIn(page?.Q("TransferHistory", (string)null)?.Q("In", (string)null)) is { } at)
        {
            Note("transfers asked again from FM's page");
            r.Seasons[""] = Transfers(r, at);
        }
        if (r.F.Seasons.Count == 0 && ClubAsk.PlaceIn(page?.Q((string)null, "fm-league-history-chart")) is { } chart)
            ClubAsk.Seasons(r.A, r.Club, r.F.Seasons, true, chart, how: "from FM's page");
    }

    private static bool Same(TypedValue a, TypedValue b) { try { return a.Equals(b); } catch { return true; } }

    // Some of a reading's asks sent, what follows from the answers asked in turn. True once the page can be drawn from it.
    private static bool Step(Reading r, float now, bool waited)
    {
        if (!r.A.Empty)
        {
            if (waited) r.A.Pump(Idle.ForPage());
            else if (Idle.Take(now, out long until)) r.A.Pump(until);
        }
        Second(r); Men(r); Names(r); News(r, now);
        if (!r.Complete)
        {
            bool enough = r.F.Club.Is && r.Asked && (r.Team != null);
            if (!r.IsClub) return false;
            bool late = now - r.From > Cap + 0.3f && waited;
            if (!late && !r.A.Settled(now, enough, Cap)) return false;
            // what waited for an answer FM didn't send is asked with what there is
            Men(r, true); Names(r, true);
            if (!late && !r.A.Empty) return false;
            r.Complete = true; r.A.Version++;
        }
        if (!r.MoreAsked && r.A.Empty) { r.MoreAsked = true; Later(r); }
        Expected(r, now);
        Data(r, now, waited || r == _r && !Stage.Away);
        return true;
    }

    // ---- what is asked ---------------------------------------------------------------------------------------------------------------------

    private static void First(Reading r)
    {
        var a = r.A; var c = r.Club; var f = r.F;
        a.Ask(c, "MainTeam", v => { if (v.Get() != null) r.Team = Fm.Rewrap(v); });
        a.Ask(c, "MainTeam.IsClub", v => { if (ClubAsk.Str(v) != "" && !ClubAsk.Yes(v)) r.IsClub = false; });
        a.Ask(c, "DomesticDivision.CurrentYear.PropertyValue", v => r.Year = Fm.Rewrap(v));
        a.Text(c, "DomesticDivision.CurrentYear.DisplayValue", s => r.Now_.Text = s);
        f.Club.Kind = 1; f.Club.Ref = c.Get();
        a.Ask(c, "Name", v => { string raw = v.AsString() ?? "", n = ClubRead.Said(Fm.Text(raw)); if (n != "") { f.Club.Raw = raw; f.Club.Name = n; } });
        a.Named(c, "DisplayNation", f.Nation, 3);
        a.Num(c, "YearFounded", n => f.Founded = n > 0 ? ((int)n).ToString(Sheet.Inv) : "");
        a.Text(c, "ProfessionalStatus", s => f.Status = s);
        a.Text(c, "ReputationScope.DisplayString", s => f.Reputation = s);
        a.Text(c, "FinancialStatus.DisplayValue", s => f.Finances = s);
        a.Text(c, "SquadPersonality", s => f.Mood = s);
        a.Text(c, "MainTeam.Stadium.Name", s => f.Ground = s);
        a.Num(c, "MainTeam.Stadium.TotalCapacity", n => f.Holds = Sheet.N(n));
        ClubAsk.Colours(a, c, x => f.Colour = x);
        string[] kits = { "KitHome", "KitAway", "KitThird" };
        for (int i = 0; i < 3; i++)
        {
            int at = i; uint? back = null, fore = null, line = null; string pic = null; bool dyed = false; object made = null;
            void Set() { if (Kit.Of(back, fore, line, pic, dyed, made, NoShirt) is { } k) f.Kits[at] = k; }
            a.Ask(c, $"MainTeam.{kits[i]}.BackgroundColour", v => { back = ClubAsk.Colour(v); Set(); });
            a.Ask(c, $"MainTeam.{kits[i]}.ForegroundColour", v => { fore = ClubAsk.Colour(v); Set(); });
            a.Ask(c, $"MainTeam.{kits[i]}.OutlineColour", v => { line = ClubAsk.Colour(v); Set(); });
            a.Ask(c, "MainTeam." + kits[i], v => { (pic, dyed, made) = Shirt(v, at); Set(); });
        }
        a.Text(c, "MediaPredictionText", s => f.Media = s);
        a.Num(c, "SeasonTicketHolders", n => f.Tickets = Sheet.N(n));
        a.Text(c, "ChairmanStatusString", s => f.Owner = s);
        a.Text(c, "TrainingFacilityRating.Description", s => f.Training = ClubRead.Facility(s));
        a.Text(c, "YouthFacilityRating.Description", s => f.Youth = ClubRead.Facility(s));
        a.Text(c, "CorporateFacilityRating.Description", s => f.Business = ClubRead.Facility(s));
        ClubAsk.Honours(a, c, f.Honours, () => f.HonoursIn = true);
    }

    // After 0.29.0 (owner 25 Dec 12:08, on 0.28: "we can use kits in game where available"): FM's own picture of a kit, named as FM's kit panels do
    // (KitsBlock): the shirt's front, and the word for which it is. Read at once: FM can use the value for something else later.
    private const FM.Graphics.GraphicsUtils.ResourceType Front = FM.Graphics.GraphicsUtils.ResourceType.Kit2DFront;
    private static readonly string[] KitWords = { "home", "away", "third" };
    private static readonly HashSet<string> NoShirt = new();       // pictures that did not load
    private static int _shirtNotes;
    private static (string, bool, object) Shirt(TypedValue v, int which)
    {
        try
        {
            // a club without a third kit (Roda): FM answers with nothing, and its own function throws on that (log of 0.30.0)
            var of = v?.Get() is not { } kit || kit.TryCast<SI.Bindable.NullReference>() != null ? null : SI.Bindable.BindableWidgetUtils.GetDynamicReference(v);
            if (of == null) return default;
            string id = FM.UI.DatabaseObjectImageHelpers.ConvertDynamicReferenceToAddressableID(of, Front, KitWords[which], false, out var made);
            bool dyed = FM.UI.DatabaseObjectImageHelpers.RequiresRecolouring(of);
            if (_shirtNotes++ < 9) Note($"{KitWords[which]} kit: {(string.IsNullOrEmpty(id) ? "FM names no picture" : "FM's picture " + id)}{(dyed ? ", dyed" : "")}{(made != null ? ", made by FM" : "")}");
            return (id, dyed, made);
        }
        catch (Exception e)
        {
            if (_shirtNotes++ < 9) Note($"{KitWords[which]} kit's picture: {e.GetType().Name}: {Settings.FirstLine(e.Message)}");
            return default;
        }
    }

    // A picture of FM's that did not come: Outlier's shirt in its place
    private const float ShirtBy = 2.5f;
    private static float _shirtsAt = -1f;           // when the shirts shown are looked at; under 0: they have been
    private static void ShirtsIn(Reading r, float now)
    {
        if (_shirtsAt < 0 || now < _shirtsAt) return;
        _shirtsAt = -1f;
        bool lost = false;
        var all = UQueryExtensions.Query(Stage.View.Root, ClubView.ShirtName, (string)null).ToList();
        for (int n = 0; n < all.Count; n++)
        {
            var i = all[n]?.TryCast<SI.UI.Image>();
            if (i == null || i.image != null || i.sprite != null || string.IsNullOrEmpty(i.m_imageAddressableID)) continue;
            NoShirt.Add(i.m_imageAddressableID); lost = true;
        }
        if (!lost) return;
        for (int k = 0; k < 3; k++) if (r.F.Kits[k] is { Pic: not null } x && NoShirt.Contains(x.Pic)) r.F.Kits[k] = new Kit { Back = x.Back, Fore = x.Fore };
        if (_shirtNotes++ < 12) Note("FM's picture of a kit did not load: Outlier's drawn");
        r.Built = -1;
    }

    // What needs the team and the season
    private static void Second(Reading r)
    {
        if (r.Asked || r.Team == null || !r.IsClub) return;
        // a club in no league has no season; its answer is waited for a moment
        if (r.Year == null && Time.realtimeSinceStartup - r.From < 0.25f && !r.A.AllIn) return;
        r.Asked = true;
        var a = r.A; var c = r.Club; var t = r.Team; var f = r.F;
        r.Now = a.At = ClubAsk.PlaceOf(c, t, r.Year, true);
        r.Without = ClubAsk.PlaceOf(c, t, r.Year, false);
        a.Num(t, "AverageAttendance", n => f.Crowd = Sheet.N(n));
        a.Text(t, "LeaguePositionString", s => r.Position = s);
        a.Named(t, "DivisionOrNextDivisionIfNone", f.League, 2);
        a.List(t, "Division.CurrentStage.LeagueTable", rows => Table(r, rows), most: 80);
        // the last five and the next five, of every competition
        a.List(t, "FixtureList", rows => Games(r, rows), most: 14);
        ClubAsk.Seasons(a, c, f.Seasons);
        // the same with the club itself to compare with, should FM not take "none" from here
        ClubAsk.Seasons(a, c, f.Seasons, false, ClubAsk.PlaceOf(c, t, r.Year, true, c), how: "with itself to compare with");
        People(r);
        void Lead(int i, string what, string path, bool rating)
        {
            var l = f.Leaders[i]; l.What = what;
            a.Named(t, path + ".Player", l.P);
            a.Ask(t, path + ".StatValue", v =>
            {
                double n = ClubAsk.Number(v); string s = ClubRead.Said(ClubAsk.Str(v));
                l.Value = double.IsNaN(n) ? s.Contains('{') ? "" : s : rating ? n.ToString("0.00", Sheet.Inv) : n.ToString("0", Sheet.Inv);
                if (rating && double.TryParse(l.Value, System.Globalization.NumberStyles.Float, Sheet.Inv, out n)) l.Ink = n > 0 ? Sheet.RatingInk(n) : null;
            });
        }
        for (int i = 0; i < 3; i++) f.Leaders.Add(new Leader());
        Lead(0, "Best average rating", "HighestAverageRatingPlayer", true);
        Lead(1, "Top goalscorer", "TopGoalscorerPlayer", false);
        Lead(2, "Most assists", "MostAssistsPlayer", false);
        a.List(t, "LastFixture.PastMatchPlayerTacticData", l => r.Last = l, most: 30);
        a.List(t, "LastFixture.PastMatchPlayerTacticData", l => r.LastWithout = l, at: r.Without, most: 30);
        a.List(t, "TeamReportLastTactic.Players", l => r.Report = l, most: 30);
        r.Now_.Year = r.Year;
        r.Seasons[""] = Transfers(r, r.Now);
    }

    private static void Table(Reading r, List<TypedValue> rows)
    {
        var a = r.A; var f = r.F;
        f.TableIn = true;
        // his row by his place first; the others only if it is another club's
        int guess = 0; foreach (char ch in r.Position) if (char.IsDigit(ch)) guess = guess * 10 + ch - '0'; else break;
        bool got = false;
        void One(TypedValue row, Action no) => a.Text(row, "Team.Name", s =>
        {
            if (got) return;
            if (s != f.Club.Name && !Same(s, r)) { no?.Invoke(); return; }
            got = true;
            a.Num(row, "LeaguePoints", n => f.Points = n);
            a.Num(row, "LeagueGamesPlayed", n => f.Played = n);
        });
        void Rest() { for (int i = 0; i < rows.Count; i++) if (i != guess - 1) One(rows[i], null); }
        if (guess > 0 && guess <= rows.Count) One(rows[guess - 1], Rest); else Rest();
    }
    private static bool Same(string s, Reading r) { try { return League.TeamKey(s) == League.TeamKey(r.F.Club.Name); } catch { return false; } }

    private static void Games(Reading r, List<TypedValue> rows)
    {
        var a = r.A;
        r.F.GamesIn = true;
        r.Games.Clear();
        foreach (var row in rows)
        {
            var g = new Game { Result = 2, One = new(), Two = new() };
            r.Games.Add(g);
            a.Named(row, "HomeTeam", g.One);
            a.Named(row, "AwayTeam", g.Two);
            a.Named(row, "Competition", g.Comp, 2);
            a.Ask(row, "FixtureDate", v => g.Day = ClubRead.Day(ClubAsk.Str(v)));
            a.Ask(row, "HasFinalResult", v => g.Over = ClubAsk.Yes(v));
            a.Num(row, "HomeScore", n => g.OneN = n);
            a.Num(row, "AwayScore", n => g.TwoN = n);
            a.Text(row, "MatchVenueShort", x => g.Neutral = x.StartsWith("N", StringComparison.OrdinalIgnoreCase));
        }
    }

    private static readonly string[] Roles = { "Manager", "Captain", "Key player", "Hot prospect" };
    private static void People(Reading r)
    {
        var a = r.A; var f = r.F;
        for (int i = 0; i < 4; i++)
        {
            var p = new Person { Role = Roles[i], Player = i > 0 };
            f.People.Add(p);
            var from = i < 2 ? r.Team : r.Club;
            string path = i switch { 0 => "Manager", 1 => "Captain", 2 => "KeyPlayer", _ => "HotProspect" };
            a.Named(from, path, p.P);
            if (i == 0)
            {
                a.Text(from, path + ".PreferredFormationString", s => p.Line = Plain(s));
                a.Ask(from, path + ".ClubTotalGamesWonRatio", v =>
                {
                    double n = ClubAsk.Number(v); string s = ClubRead.Said(ClubAsk.Str(v));
                    if (!double.IsNaN(n)) s = Math.Round(n > 0 && n <= 1 ? n * 100 : n).ToString("0", Sheet.Inv) + "%";
                    if (s != "" && !s.Contains('{')) { p.Big = s; p.Small = "win rate"; }
                });
                continue;
            }
            string pos = "", age = "";
            void Set() => p.Line = pos == "" ? age : age == "" ? pos : pos + ", " + age;
            a.Text(from, path + ".PositionCombinedString", s => { pos = s; Set(); });
            a.Num(from, path + ".Age", n => { age = n.ToString("0", Sheet.Inv); Set(); });
            a.Text(from, path + ".TransferValueRange.TransferValueRangeString", s => { if (s.Contains('{')) return; p.Big = s; p.Small = s.Any(char.IsDigit) ? "value" : ""; r.Sym ??= ContractPlan.ParseMoney(s).Sym; });
        }
    }
    private static string Plain(string s) => s.Replace("<br>", " ").Replace("\n", " ").Trim();

    // ---- the eleven ---------------------------------------------------------------------------------------------------------------------------

    private static double Spot(TypedValue v)
    {
        double n = ClubAsk.Number(v);
        return double.IsNaN(n) ? Spots.Mask(ClubAsk.Str(v)) : n;
    }

    // match: a row of a match played, with the number worn in it and how he did
    private static Man One(ClubAsk a, TypedValue row, string player, string position, ClubAsk.Place at, bool counts, bool match)
    {
        var m = new Man();
        bool asked = match;
        a.Named(row, player, m.P, 0, counts, at, p => { if (asked) return; asked = true; Average(a, p, m); });
        a.Text(row, player + ".ShirtName", s => m.Shirt = s, counts, at);
        a.Ask(row, position, v => m.In = (int)Spot(v), counts, at);
        a.Num(row, match ? "SquadNumber" : player + ".SquadNumber", n => m.No = (int)n, counts, at);
        if (!match) return m;
        a.Num(row, "MatchRating", n => m.Rating = n, counts, at);
        a.Ask(row, "ScoredInMatch", v => { double n = ClubAsk.Number(v); m.Goals = double.IsNaN(n) ? ClubAsk.Yes(v) ? 1 : 0 : (int)n; }, counts, at);
        return m;
    }

    // Their average this season (owner 23 Dec 04:45, on 0.12: "Expected should show avg rating"), asked of the player with nothing beside
    // him, as your squad (Squad.cs) and the leagues (League.cs) are read
    private static readonly ClubAsk.Place Alone = new();
    private static void Average(ClubAsk a, TypedValue player, Man m)
    {
        double all = double.NaN, chosen = double.NaN;
        void Row(string row, Action<double> set) => a.Ask(player, row + ".AverageRating", v => { set(ClubAsk.Number(v)); m.Rates++; ClubRead.Rate(m, all, chosen); }, false, Alone);
        Row("SeasonStatsCombinedRow", n => all = n);
        Row("SeasonStatsSelectedCompetitionsData", n => chosen = n);
    }

    private static void Men(Reading r, bool anyway = false)
    {
        if (!r.Asked) return;
        var a = r.A; var e = r.F.Played11;
        if (!r.MenAsked)
        {
            var rows = r.Last is { Count: >= 11 } ? r.Last : null;
            // the match's own list first; the report's when the match has none
            if (rows == null && r.Report is { Count: >= 11 } && (anyway || r.Last != null || a.AllIn)) rows = r.Report;
            if (rows == null) return;
            r.MenAsked = true;
            e.Known = true;
            foreach (var row in rows) e.Men.Add(One(a, row, "Player", "Position", null, true, true));
        }
        if (!r.WithoutAsked && r.LastWithout is { Count: >= 11 } && r.Last is { Count: >= 11 })
        {
            r.WithoutAsked = true;
            foreach (var row in r.LastWithout)
            {
                var m = new Man();
                r.OutOf.Add(m);
                a.Text(row, "Player.Name", s => m.P.Name = s, true, r.Without);
                a.Ask(row, "Position", v => m.Out = (int)Spot(v), true, r.Without);
            }
        }
    }

    // ---- transfers --------------------------------------------------------------------------------------------------------------------------------

    private static Deals Transfers(Reading r, ClubAsk.Place at)
    {
        var a = r.A; var c = r.Club; var d = new Deals { At = at };
        a.Num(c, Season_ + "SeasonTransfersInCount", n => d.InN = (int)n, at: at);
        a.Num(c, Season_ + "SeasonTransfersOutCount", n => d.OutN = (int)n, at: at);
        a.Num(c, Season_ + "SeasonTransfersInValue", n => d.InSum = n, at: at);
        a.Num(c, Season_ + "SeasonTransfersOutValue", n => d.OutSum = n, at: at);
        void Side(string path, List<Deal_> into, Action got) => a.List(c, Season_ + path, rows =>
        {
            into.Clear();
            foreach (var row in rows)
            {
                var x = new Deal_ { Src = row };
                into.Add(x);
                a.Num(row, "Fee", n => x.Fee = n, at: at);
                a.Ask(row, "IsOnLoan", v => x.Loan = ClubAsk.Yes(v), at: at);
            }
            got();
        }, at: at);
        Side("SeasonTransfersInPlayers", d.In, () => d.GotIn = true);
        Side("SeasonTransfersOutPlayers", d.Out, () => d.GotOut = true);
        return d;
    }

    // Those the tile lists: the largest fees first, then the deals without one, as many each way as it has rows for
    private static IEnumerable<Deal_> Listed(Deals d, bool? into = null)
    {
        var (a, b) = ClubPlan.Share(d.In.Count, d.Out.Count, ClubPlan.DealRows);
        IEnumerable<Deal_> Of(List<Deal_> all, int n) => all.OrderBy(x => ClubPlan.DealOrder(x.Fee, x.Loan)).ThenByDescending(x => x.Fee > 0 ? x.Fee : 0).Take(n);
        return into == null ? Of(d.In, a).Concat(Of(d.Out, b)) : into.Value ? Of(d.In, a) : Of(d.Out, b);
    }

    // The names of those listed, once the fees are in
    private static void Names(Reading r, bool anyway = false)
    {
        foreach (var d in r.Seasons.Values)
        {
            if (d.Names || !d.GotIn && !d.GotOut) continue;
            bool whole = d.GotIn && d.GotOut && r.A.Empty && !d.In.Concat(d.Out).Any(x => double.IsNaN(x.Fee));
            if (!whole && !anyway && !(r.Complete && Time.realtimeSinceStartup - d.Asked > 0.6f)) continue;
            d.Names = true;
            foreach (bool into in new[] { true, false })
                foreach (var x in Listed(d, into))
                {
                    r.A.Named(x.Src, "Player", x.M.P, at: d.At);
                    r.A.Named(x.Src, into ? "SellingTeam" : "BuyingTeam", x.M.Club, at: d.At);
                }
        }
    }

    // Another season's, as chosen
    private static void Deal(Reading r, string season)
    {
        r.Season = season;
        if (season == "" || r.Seasons.ContainsKey(season)) return;
        var o = r.Options.Find(x => x.Text == season);
        if (o?.Year == null) { r.Season = ""; return; }
        r.Seasons[season] = Transfers(r, ClubAsk.PlaceOf(r.Club, r.Team, o.Year));
    }

    // ---- behind the page: what only a click shows ----------------------------------------------------------------------------------------------------

    private static void Later(Reading r)
    {
        var a = r.A; var t = r.Team;
        if (t == null) return;
        a.List(r.Club, "DomesticDivision.PastTransferSeasonOptions", rows =>
        {
            r.Options.Clear();
            foreach (var row in rows)
            {
                var o = new Option();
                r.Options.Add(o);
                a.Text(row, "DisplayValue", s => o.Text = s, false);
                a.Ask(row, "PropertyValue", v => o.Year = Fm.Rewrap(v), false);
            }
        }, false);
    }

    // Who FM expects to play. 0.10.16 to 0.10.22 asked without saying whom the report is for, so FM never answered, and the page said it had
    // no expected team (Groningen, the owner 23 Dec 00:17: "Might be fine?"): FM gives its report's eleven only with your team
    // (TeamRequestingReport) and InPossession by name, as for the next opponent's line-up (OppShape). If that brings none, the team's own
    // expected eleven, which needs one thing less.
    // For the build after 0.11 (owner 23 Dec 03:22): the same report asked once more with InPossession false gives their places without the
    // ball. The team's own expected eleven takes no side of the ball, so that one is shown as one shape.
    private static void Expected(Reading r, float now)
    {
        if (r.ExpStep == 3 && r.ExpNew == null || !r.MoreAsked || !r.A.Empty) return;
        var f = r.F; var e = f.Expected;
        void Ask(string of)
        {
            ClubAsk.Place Side(bool with) => ClubAsk.PlaceOf(r.Club, r.Team, r.Year, with, null, ("teamrequestingreport", ClubOurs.Team));
            var at = Side(true);
            r.A.List(r.Team, of + ".Players", rows =>
            {
                if (rows.Count < 11 || r.ExpFrom != "" && r.ExpFrom != of) return;
                r.ExpFrom = of; r.ExpAt = Time.realtimeSinceStartup;
                r.ExpNew = rows.Take(11).Select(row => One(r.A, row, "Player", "Position", at, false, false)).ToList();
            }, false, at, 16);
            if (of != Report_) return;
            var no = Side(false);
            r.A.List(r.Team, of + ".Players", rows =>
            {
                if (rows.Count < 11 || r.ExpOut != null) return;
                r.ExpOut = rows.Take(11).Select(row =>
                {
                    var m = new Man();
                    r.A.Text(row, "Player.Name", s => m.P.Name = s, false, no);
                    r.A.Ask(row, "Position", v => m.Out = (int)Spot(v), false, no);
                    return m;
                }).ToList();
            }, false, no, 16);
        }
        switch (r.ExpStep)
        {
            case 0:
                if (r.Team != null && !ClubOurs.Who(now)) return;
                r.ExpAsked = r.ExpAt = now; r.ExpStep = r.Team == null ? 2 : 1;
                if (r.Team != null) Ask(Report_);
                return;
            case 1 when r.ExpFrom == "" && now - r.ExpAt > 0.25f: r.ExpStep = 2; Ask("ExpectedTactic"); return;
        }
        // on the page once all are named, so nobody appears without a name; a place FM leaves without a player is left out
        bool all = r.ExpNew != null && r.ExpNew.All(m => m.P.Is && m.In != 0);
        // the other side and the averages come in the same moment; what is late is put in when it is there (Sides; Average)
        bool sides = r.ExpFrom != Report_ || (r.ExpOut?.All(m => m.P.Is && m.Out != 0) ?? false);
        if (all && !(sides && r.ExpNew.All(m => m.Rates > 1)) && now - r.ExpAt < 0.3f) return;
        if (!all && now - r.ExpAt < 1.5f) return;
        if (r.ExpNew != null) { e.Men.Clear(); e.Men.AddRange(r.ExpNew.Where(m => m.P.Is && m.In != 0)); r.ExpNew = null; }
        r.ExpStep = 3; f.ExpectedIn = true; e.Known = e.Men.Count > 0; r.A.Version++;
        Sides(r);
        // Liverpool's last match in 0.13 had one pitch: how many men, and how many places without the ball, FM gave for it
        var l = f.Played11;
        string last = $"; last match: {r.Last?.Count ?? 0} men with the ball, {r.LastWithout?.Count ?? 0} without, {r.OutOf.Count(m => m.Out != 0)} of them with a place, {l.Men.Count(m => m.Out != 0)} of {l.Men.Count} found again";
        if (_expNotes++ < 8) Note($"expected team: {e.Men.Count} men{(r.ExpFrom == "" ? "" : " from " + r.ExpFrom)}, {(e.InShape == "" ? "no shape" : e.InShape)} with the ball, {(e.OutShape == "" ? $"no shape ({r.ExpOut?.Count ?? 0} men)" : e.OutShape)} without, average ratings of {e.Men.Count(m => m.Rating > 0)}, {(now - r.ExpAsked) * 1000:0} ms after asking{(ClubOurs.Team == null ? ", your team not known" : "")}" + last);
    }
    private static int _expNotes;
    private const string Report_ = "TeamReportExpectedTactic";
    private static void Sides(Reading r)
    {
        var e = r.F.Expected;
        if (r.ExpFrom == Report_ && r.ExpOut != null) ClubRead.Turn(e.Men, r.ExpOut);
        e.InShape = Spots.Shape(e.Men.Select(m => m.In)); e.OutShape = Spots.Shape(e.Men.Select(m => m.Out));
    }

    // The stories about the club: FM's list in its page, which also opens them; on Club > Overview they are asked for
    private static void News(Reading r, float now)
    {
        if (r != _r || !Stage.On || now < r.NewsNext || Stage.Away) return;
        r.NewsNext = now + (r.NewsN > 0 ? 2f : 0f);
        if (r.NewsN == 0 && now - _openedAt > 5f) r.NewsNext = now + 2f;
        if (Stage.Home)
        {
            r.NewsNext = float.MaxValue;
            if (!r.Asked) { r.NewsNext = 0; return; }
            r.A.List(ClubOurs.Human, "HumanTeamStories", rows => { r.F.NewsIn = true; r.F.News.Clear(); r.NewsN = rows.Count; for (int i = 0; i < 3 && i < rows.Count; i++) Tell(r, rows[i]); }, false, most: 3);
            return;
        }
        var list = Stories()?.TryCast<SI.Bindable.StreamedObjectList>();
        Il2CppSystem.Collections.IList l = null;
        try { l = list?.SourceData; } catch { }
        int n = Fm.N(l);
        r.NewsSeen |= l != null;
        if (l != null && !r.F.NewsIn) { r.F.NewsIn = true; r.A.Version++; }
        if (n > 0 && r.F.News.Count > 0 && !r.F.News[0].Opens && Buttons() is { } b)
        {
            for (int i = 0; i < r.F.News.Count && i < b.Count; i++) r.F.News[i].Opens = true;
            r.A.Version++;
        }
        if (n == 0 || r.NewsN == n && r.NewsFrom is Il2CppSystem.Collections.IList was && was.Pointer == l.Pointer) return;
        r.NewsFrom = l; r.NewsN = n;
        r.F.News.Clear();
        for (int i = 0; i < Math.Min(3, n); i++) Tell(r, Fm.AsTyped(l[i]));
        r.A.Version++;
    }
    private static void Tell(Reading r, TypedValue row)
    {
        var s = new Story();
        r.F.News.Add(s);
        r.A.Words(row, "NewsTitleString", x => s.Title = x, false);
        r.A.Text(row, "NewsItemAgeRoundedString", x => s.Age = x, false);
    }
    private static VisualElement Stories() => Stage.Home ? null : Stage.Found.hierarchy.parent?.Q("StoriesList", (string)null);

    // FM's own rows of that list: a click on Outlier's is one on FM's. Null while FM has not made them.
    private static List<SI.Bindable.SIButton> Buttons()
    {
        var o = new List<SI.Bindable.SIButton>();
        void In(VisualElement e, int depth)
        {
            if (e == null || depth > 9 || o.Count > 2) return;
            if (e.ClassListContains("news-button") && e.TryCast<SI.Bindable.SIButton>() is { } b) { o.Add(b); return; }
            for (int i = 0; i < e.hierarchy.childCount; i++) In(e.hierarchy[i], depth + 1);
        }
        In(Stories(), 0);
        return o.Count > 0 ? o : null;
    }

    // ---- the players on data ------------------------------------------------------------------------------------------------------------------------------

    private static float _dataAt;
    private static void Data(Reading r, float now, bool seen)
    {
        if (now < _dataAt && r == _r && r.Data.Count > 0) return;
        _dataAt = now + 0.1f;
        if (r.DataDone && r.F.Played11.Men.Concat(r.F.Expected.Men).All(m => !m.P.Is || r.Data.ContainsKey(m))) return;
        if (!(seen ? League.Want() : League.Ready))
        {
            // the league is read after a save is loaded, and every score is a place in it: the rows say so (0.46.0 left them empty)
            foreach (var m in r.F.Played11.Men.Concat(r.F.Expected.Men)) if (m.P.Is && !r.Data.ContainsKey(m)) Put(r, m, null, null, "", League.Failed ? "No figures" : "Reading\u2026");
            return;
        }
        if (!r.A.Empty) return;
        if (r.DataFrom < 0f) r.DataFrom = now;
        int nm = League.Measures.Length;
        foreach (var m in r.F.Played11.Men.Concat(r.F.Expected.Men))
        {
            if (r.Data.ContainsKey(m) || !m.P.Is) continue;
            if (League.ByName.TryGetValue(m.P.Name.ToLowerInvariant(), out var k) && League.TeamKey(k.Team ?? "") == League.TeamKey(r.F.Club.Name)) { r.Data[m] = k; continue; }
            if (r.Data.FirstOrDefault(x => x.Key.P.Name == m.P.Name).Value is { } known) { r.Data[m] = known; continue; }
            if (m.P.Ref is not Il2CppSystem.Object o) continue;
            var src = Fm.AsTyped(o);
            var row = new float[League.Fields.Length];
            Array.Fill(row, float.NaN);
            r.Data[m] = new League.Known { Name = m.P.Name, Values = row, Src = src };
            League.Asks(row, (at, what) => r.A.Ask(src, what, v => { float x = (float)ClubAsk.Number(v); row[at] = float.IsNaN(x) ? float.NegativeInfinity : x; }, false));
        }
        if (!r.A.Empty) return;
        bool all = true, some = false;
        foreach (var (m, k) in r.Data)
        {
            float pos = k.Values[nm], mins = k.Values[nm + 1];
            if (float.IsNaN(pos) || float.IsNaN(mins)) { all = false; m.Why = "Reading\u2026"; continue; }
            var v = League.ByName.TryGetValue(k.Name.ToLowerInvariant(), out var mine) && ReferenceEquals(mine, k) ? k.Values : League.Trusted(k.Values);
            var tpl = Hover.Template(v);
            if (tpl == null || !(mins >= League.MinMinutes)) { Put(r, m, null, null, "", "Too few minutes"); continue; }
            var pool = League.Home;
            if (!ReferenceEquals(mine, k))
            {
                r.Whose ??= OtherLeagues.Ask(k.Src, r.LeagueAsks);
                pool = OtherLeagues.For(r.Whose, tpl);
                if (pool == null) { all = false; Put(r, m, null, null, "", "Reading their league\u2026"); continue; }
            }
            var s = League.Score(tpl, v, null, pool);
            int best = -1, bp = -1;
            for (int i = 0; i < nm; i++)
            {
                if (tpl.W[i] == 0 || League.Pct(tpl, i, v[i], pool) is not { } p) continue;
                if (p > bp || p == bp && tpl.W[i] > tpl.W[best]) { bp = p; best = i; }
            }
            Put(r, m, s?.score, best < 0 ? null : bp, best < 0 ? "" : League.Measures[best].Short, "No figures");
            some = true;
            string peers = pool.League == "" ? "" : $"vs {pool.League} peers";
            if (r.F.Peers != peers) { r.F.Peers = peers; r.A.Version++; }
        }
        bool named = r.F.Played11.Men.Concat(r.F.Expected.Men).All(m => !m.P.Is || r.Data.ContainsKey(m));
        if (all && named && !r.DataDone) { r.DataDone = true; if (_pages < 8 && some && r == _r) Note($"players on data {(now - r.From) * 1000:0} ms after the reading began, {r.F.Peers}"); }
        // an answer FM never sends keeps nobody waiting
        if (!r.DataDone && now - r.DataFrom > 12f) { r.DataDone = true; foreach (var (m, _) in r.Data) if (m.Score == null && m.Why.EndsWith("\u2026")) Put(r, m, null, null, "", "No figures"); }
        if (r.Data.Count == 0 && r.MoreAsked) r.DataDone = true;
    }
    private static void Put(Reading r, Man m, int? score, int? pct, string best, string why)
    {
        if (m.Score == score && m.Pct == pct && m.Best == best && m.Why == why) return;
        m.Score = score; m.Pct = pct; m.Best = best; m.Why = why;
        r.A.Version++;
    }

    // ---- from the answers to what the page says --------------------------------------------------------------------------------------------------------------

    private static void Derive(Reading r)
    {
        var f = r.F;
        f.Place = r.Position; f.Board = Stage.Home && !ClubBoardRead.Broken ? ClubBoardRead.Facts ?? new BoardFacts() : null;
        foreach (var g in r.Games) g.Side(n => n == f.Club.Name || Same(n, r));
        var games = r.Games.Where(g => g.Opp.Is).OrderBy(g => ClubRead.DayNumber(g.Day)).ToList();
        f.Last.Clear(); f.Last.AddRange(games.Where(g => g.Over).TakeLast(5));
        ClubRead.InOrder(f.Seasons);
        f.Next.Clear(); f.Next.AddRange(games.Where(g => !g.Over).Take(5));

        var e = f.Played11;
        if (e.Men.Count > 11)
        {
            // those with a place on the pitch, the first eleven of them
            var on = e.Men.Where(m => Spots.Plain(m.In) != 0).Take(11).ToList();
            if (on.Count == 11) { e.Men.Clear(); e.Men.AddRange(on); }
        }
        e.Men.RemoveAll(m => !m.P.Is && m.In == 0);
        ClubRead.Turn(e.Men, r.OutOf);
        e.InShape = Spots.Shape(e.Men.Select(m => m.In)); e.OutShape = Spots.Shape(e.Men.Select(m => m.Out));
        e.Known = e.Men.Count > 0;
        e.Said = ClubRead.Told(f.Last.LastOrDefault());
        Sides(r);

        // the money: FM's numbers are pounds; its headings say what they are in the currency shown
        Money(r);
        string sym = r.Sym ?? _factorSym ?? "\u00a3";
        string Sum(double v) => double.IsNaN(v) ? "" : TransferPlan.Money(v * _factor, sym);
        if (r.Seasons.TryGetValue(r.Season, out var d))
        {
            f.InN = d.InN >= 0 ? d.InN : d.GotIn ? d.In.Count : -1; f.OutN = d.OutN >= 0 ? d.OutN : d.GotOut ? d.Out.Count : -1;
            f.InSum = Sum(d.InSum); f.OutSum = Sum(d.OutSum);
            foreach (bool into in new[] { true, false })
            {
                var l = into ? f.In : f.Out;
                l.Clear();
                foreach (var x in Listed(d, into)) { x.M.Fee = x.Fee; x.M.Loan = x.Loan; x.M.Shown = ClubPlan.DealSaid(x.Fee, x.Loan, Sum); if (x.M.P.Is) l.Add(x.M); }
            }
        }
        var years = Years(r); int at = years.IndexOf(r.Season == "" ? r.Now_.Text : r.Season);
        f.SeasonOf = r.Season == "" ? r.Now_.Text : r.Season;
        f.Older = at > 0; f.Newer = at >= 0 && at < years.Count - 1;
    }

    private static List<string> Years(Reading r) =>
        r.Options.Where(o => o.Year != null).Select(o => o.Text).Append(r.Now_.Text).Where(s => ClubRead.YearOf(s) > 0).Distinct().OrderBy(ClubRead.YearOf).ToList();

    private static void Money(Reading r)
    {
        if (_factorKnown || !Stage.On || !r.Seasons.TryGetValue("", out var d)) return;
        foreach (var (name, v) in new[] { ("InCash", d.InSum), ("OutCash", d.OutSum) })
        {
            if (!(v > 0)) continue;
            string s = null;
            try { s = Fm.Text(Stage.Found.hierarchy.parent?.Q(name, (string)null)?.TryCast<TextElement>()?.text ?? ""); } catch { }
            var (sym, shown, _) = ContractPlan.ParseMoney(s);
            double k = ContractPlan.Factor(v, shown);
            if (double.IsNaN(k) || sym == null) continue;
            _factor = (float)k; _factorSym = sym; _factorKnown = true;
            return;
        }
    }

    // ---- clicks --------------------------------------------------------------------------------------------------------------------------------------------------

    private static void Clicked(string what)
    {
        if (_r == null || !Stage.On) return;
        try
        {
            switch (what)
            {
                case "show:expected": _r.F.Chosen = true; break;
                case "show:played": _r.F.Chosen = false; break;
                case "season:1": case "season:-1":
                    var years = Years(_r); int at = years.IndexOf(_r.Season == "" ? _r.Now_.Text : _r.Season) + (what == "season:1" ? 1 : -1);
                    if (at < 0 || at >= years.Count) return;
                    Deal(_r, years[at] == _r.Now_.Text ? "" : years[at]);
                    break;
                case "fm": Stage.ToFm("Back to the club page"); ClubBoardRead.Used(Time.realtimeSinceStartup); return;
                case "news:0": case "news:1": case "news:2": Buttons()?[what[5] - '0'].Submit(); return;
                case "go:squad": Press("FirstTeam"); return;
                case "go:transfers": Press("TransferHistory"); return;
                case "go:club": Press("About"); return;
                case "go:vision": if (!Rail.PressTab("Club Vision", -1)) Note("no way to Club Vision in the tabs"); return;
                case "board:asked": _requests = !_requests; break;
                case "board:shut": if (!_requests) return; _requests = false; break;
                case "menu:stay": return;
            }
            _r.Built = -1;
        }
        catch (Exception e) { Note($"{what}: {Hover.FirstLine(e.Message)}"); }
    }

    // FM's own heading of that part, pressed for you: it opens the page behind it
    private static void Press(string part)
    {
        var b = Stage.Found.hierarchy.parent?.Q(part, (string)null)?.Q("title-link-button", (string)null)?.TryCast<SI.Bindable.SIButton>();
        if (b == null) { Note($"FM's link on {part} not found"); return; }
        b.Submit();
    }

    // ---- your own club, before its page is opened ----------------------------------------------------------------------------------------------------------------

    private static bool _pictures;
    private static int _aheadNotes, _aheadTries;
    private static void Ahead(float now)
    {
        if (_own != null && _own.Complete && !_ownStale)
        {
            if (Settings.On("ClubOverviewOwn") && Calm.MayRead("clubpage") && ClubBoardRead.Ahead(now)) return;
            if (_pictures) { if (now >= _artNext && Calm.MayRead("clubpage")) { _artNext = now + 0.2f; if (!ClubArt.Ahead()) _artNext = now + 30f; } }
            else if (_own.DataDone && _own.ExpStep == 3 && _own.ExpNew == null || now - _own.From > 15f) { _pictures = true; Pictures(_own); }
            else if (Calm.MayRead("clubpage")) Step(_own, now, false);
            return;
        }
        if (now < _aheadNext || !ClubOurs.Ready(now, "clubpage") || !Settings.On("ClubOverview")) return;
        if (_own == null || _own.Complete)
        {
            _own?.End();
            _own = Start(ClubOurs.Club, now, true);
            _ownStale = false; _pictures = false;
        }
        bool done = Step(_own, now, false);
        if (done && _own.Void)
        {
            if (_aheadNotes++ < 4) Note($"nothing about your club yet ({_own.A.Count} asks): read again later");
            _own.End(); _own = null;
            ClubOurs.Void(now); _aheadNext = now + 3f;
            return;
        }
        if (done && ClubRead.Thin(_own.F) && _aheadTries++ < Tries)
        {
            if (_lessNotes++ < 6) Note($"your club read ahead without matches, table or team: read again in 20 s (not answered: {_own.A.Missing})");
            _own.End(); _own = null; _aheadNext = now + 20f;
            return;
        }
        if (done) _aheadTries = 0;
        if (done && _aheadNotes++ < 4) Note($"your club read ahead: {_own.A.Count} asks in {(now - _own.From) * 1000:0} ms; not answered: {_own.A.Missing}");
    }
    private static float _artNext;

    private static void Pictures(Reading r)
    {
        var f = r.F;
        void Face(Named p, float size) { if (p is { Is: true, Ref: Il2CppSystem.Object o }) Faces.Fetch(p.Raw, p.Name, () => o, false, size); }
        void Badge(Named p, float size) { if (p is { Is: true, Ref: Il2CppSystem.Object o }) Faces.Fetch(p.Raw, p.Name, () => o, true, size, (Faces.Of)p.Kind); }
        Badge(f.Club, 88); Badge(f.Nation, 20);
        foreach (var p in f.People) Face(p.P, 52);
        foreach (var l in f.Leaders) Face(l.P, 40);
        // both elevens on the pitch, and in the data tile's rows
        foreach (var m in f.Played11.Men.Concat(f.Expected.Men)) { Face(m.P, 40); Face(m.P, FaceSize.Small); }
        foreach (var g in f.Last) { Badge(g.Opp, 28); Badge(g.Comp, 16); }
        foreach (var g in f.Next) { Badge(g.Opp, 20); Badge(g.Comp, 20); }
        if (r.Seasons.TryGetValue("", out var d))
            foreach (var x in Listed(d)) { Face(x.M.P, FaceSize.Row); Badge(x.M.Club, 20); }
    }
}
