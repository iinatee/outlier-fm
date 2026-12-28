using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;

namespace Outlier;

// 0.10.16: Club > Club History as the owner approved it (22 Dec 19:11 "Build both as drawn"): trophies, titles, records, the best
// eleven, the league places and the managers on one page. ClubHistoryPlan says what goes where; the rest works as the club's own
// page does (ClubPage): your club is read before the page is opened, another's as it opens. "All of FM's records" shows FM's
// page, with a way back. Read only. [Views] ClubHistory.
internal static class ClubHistory
{
    private const float Cap = 1.2f, HoldCap = 1.8f;

    private sealed class Option { public string Text = ""; public TypedValue Year; }

    private sealed class Reading
    {
        public readonly HistoryFacts F = new();
        public readonly ClubAsk A = new("clubhistory");
        public TypedValue Club, Team;
        public bool Void => Team == null && F.Founded == 0 && F.Honours.Count == 0;
        public bool Complete, BestTried, Clubs, Again;
        public float From;
        public int Built = -1;
        public readonly List<Option> Options = new();
        public readonly Dictionary<string, Eleven> Bests = new();
        public string Season = "";                    // the best eleven's: "" all time
        public float SeasonAt;
        public readonly List<(string What, Mark M)> Marks = new();
        public readonly List<(TypedValue Team, Named N)> Others = new();
        public TypedValue Other;                       // the club compared with
        public bool OtherIn;
    }

    private static readonly (string Path, string What, string Icon)[] Kinds =
    {
        ("HighestLeaguePosition", "Highest finish", "game-concepts-trophy_large"), ("BiggestWin", "Biggest win", "game-concepts-goal_large"),
        ("HighestAttendance", "Highest attendance", "game-concepts-stadium_large"), ("MostMatchesWonInRow", "Most wins in a row", "game-concepts-momentum_large"),
        ("MostLeagueGoalsByPlayer", "Most league goals", "game-concepts-target_large"), ("MostLeagueAppsByPlayer", "Most league games", "game-concepts-player_large"),
        ("HighestTransferFeePaid", "Highest fee paid", "game-concepts-transfer-in_large"), ("HighestTransferFeeReceived", "Highest fee received", "game-concepts-transfer-out_large"),
    };

    // #ClubHistoryCard is FM's whole page, not a part of it: #Card-frame, which Outlier's stands in, is inside (0.10.16 looked above it)
    private static VisualElement CardIn(VisualElement e) => e.name == "Card-frame" ? e : e.Q("Card-frame", (string)null);
    private static readonly ClubWatch Watch = new("ElementBindingRoot", "teamcontainer", "ClubHistoryCard");
    private static readonly ClubStage Stage = new("olr-history", "clubhistory", Clicked);
    private static Reading _r, _next, _own;
    private static int _lessNotes, _aheadTries;
    private static bool _broken, _held, _shown, _ownStale, _ours, _told;
    private static VisualElement _found, _left, _list;
    private static readonly List<object> ListKeep = new();
    private static float _openedAt, _goneAt = -1f, _look, _sizeAt;
    private static int _notes, _pages, _making, _aheadNotes;

    private static void Note(string s) { if (_notes++ < 24) Out.Line("clubhistory: " + s); }

    public static bool Opened(VisualElement element)
    {
        if (_broken || element == null || MatchMode.Live || !Settings.On("ClubHistory")) return false;
        _held = _ours = false;
        var p = Watch.Opened(element, el => { _shown = false; _held = Fade.Hold(el, Ready, HoldCap, 0.14f); });
        if (p != null) { _ours = true; Notice(p); }
        return _held;
    }
    private static bool Ready() => _broken || _shown || (_ours ? !Stage.On && _found == null : !Watch.Waiting);

    public static void Notice(VisualElement tile)
    {
        if (_broken || tile == null) return;
        if (_left != null && _left.Pointer == tile.Pointer) return;
        if (Stage.On && Stage.Found.Pointer == tile.Pointer) { _shown = _r != null && Stage.View.Any && !Stage.View.Busy; return; }
        if (_found != null && _found.Pointer == tile.Pointer) return;
        Drop();
        _found = tile; _openedAt = Time.realtimeSinceStartup; _shown = false; _look = 0;
    }

    private static void Drop()
    {
        CloseList();
        Stage.Leave();
        if (_r != _own) _r?.A.End();
        if (_next != _own) _next?.A.End();
        _r = _next = null; _found = null; _goneAt = -1f;
    }

    private static void LeaveToFm(string why)
    {
        var f = _found ?? Stage.Found;
        Drop();
        _left = f;
        Note(why);
    }

    public static void NewSave() { Drop(); Watch.Drop(); _own?.A.End(); _own = null; _ownStale = false; _left = null; _raw = _itsClub = null; Fm.Release(RawAsks); }
    public static void Stale() => _ownStale = true;

    // ---- each frame --------------------------------------------------------------------------------------------------------------------

    public static void Tick(float now)
    {
        if (_broken) return;
        try
        {
            if (Watch.Look(now) is { } p) { if (_pages == 0) Note(Watch.Said); _ours = true; Notice(p); }
            if (_found != null) Page(now);
            else if (Stage.On) Live(now);
            if (!Stage.On && _found == null && !Watch.Waiting) Ahead(now);
        }
        catch (Exception e)
        {
            // as ClubPage.Fail: that page is left to FM, the next tried again
            _broken = ++_faults > ClubStage.MaxFaults;
            try
            {
                var f = _found ?? Stage.Found;
                Drop();
                _own?.A.End(); _own = null; _aheadNext = now + 30f;
                if (f != null) _left = f;
            }
            catch { }
            Out.Line($"clubhistory: {(_broken ? "off for this session" : "this page left to FM")}: {Hover.FirstLine(e.Message)} {ClubPage.Where(e)}");
        }
    }

    private static int _faults;
    private static float _aheadNext;

    // Whose page it is: the club behind FM's teamcontainer, or null while that isn't known. Never something that is no club: 0.10.22
    // was handed the manager (the plugin's own doing, see Fm.Place), asked the person for a club's records and waited for nothing.
    private static TypedValue _raw, _itsClub;
    private static bool _rawIsClub;
    private static float _rawAt;
    private static Behind _behind;
    private static readonly List<(SI.Bindable.Bindings.Key, SI.Bindable.Bindings.ValueChangedCallback)> RawAsks = new();
    private static TypedValue ClubOf(TypedValue raw, float now)
    {
        if (ClubOurs.Is(raw)) return raw;
        if (ClubOurs.IsTeam(raw)) return ClubOurs.Club;
        if (_raw == null || !Same(_raw, raw))
        {
            Fm.Release(RawAsks);
            _raw = raw; _itsClub = null; _rawIsClub = false; _rawAt = now;
            int kind = ClubAsk.RecordKind(raw);
            _behind = ClubRead.Record(kind, ClubOurs.IsYou(raw));
            if (_behind != Behind.Club) Note($"the page was opened for {_behind} (FM's record {kind}, {Fm.Cls(raw.Get())}): its club looked for");
            void Ask(string path, Action<TypedValue> sink) { try { RawAsks.Add(Fm.Request(raw, path, v => { if (_raw == raw && v?.Get() != null) sink(v); })); } catch { } }
            if (_behind is not (Behind.Club or Behind.You)) Ask("Club", v => _itsClub = Fm.Rewrap(v));
            if (_behind == Behind.Unknown) Ask("MainTeam", _ => _rawIsClub = true);
        }
        if (_behind == Behind.You && ClubOurs.Club == null) ClubOurs.Now(now);
        return ClubRead.Whose(_behind, raw, _itsClub, ClubOurs.Club, _rawIsClub);
    }

    private static void Page(float now)
    {
        if (_found.panel == null) { if (now - _openedAt > 2f) Drop(); return; }
        var card = CardIn(_found);
        if (card == null) { if (now - _openedAt > 2f) LeaveToFm("FM's page has no #Card-frame: left as it is"); return; }
        if (!ClubStage.Room(card, ClubPlan.MinW, ClubPlan.MinH, out float w, out float h, out float k)) { if (now - _openedAt > 3f) LeaveToFm("FM never laid its page out: left as it is"); return; }
        if (!ClubHistoryPlan.Fits(w, h)) { LeaveToFm($"the page is {w:0} x {h:0}, Outlier's needs {ClubPlan.MinW:0} x {ClubPlan.MinH:0}: FM's shown"); return; }
        var club = Fm.Rewrap(Fm.Context(card, "teamcontainer", out _));
        if (club?.Get() == null) { if (now - _openedAt > 1f) LeaveToFm("no club behind the page: FM's shown"); return; }
        if ((club = ClubOf(club, now)) == null)
        {
            if (now - Math.Max(_rawAt, _openedAt) > 0.6f) LeaveToFm($"no club found behind the page ({_behind}): FM's shown");
            return;   // else a frame or two
        }
        var found = _found;
        if (!Stage.Mount(found, card, w, h, k)) { LeaveToFm("FM's page is not made as expected: left as it is"); return; }
        _found = null;
        Begin(club, now);
        Live(now);
    }

    private static void Begin(TypedValue club, float now)
    {
        CloseList();
        if (_r != null && _r != _own) _r.A.End();
        if (_next != null && _next != _own) _next.A.End();
        _next = null; _shown = false;
        bool ours = ClubOurs.Is(club);
        if (ours && _own is { Complete: true } && !_ownStale)
        {
            _r = _own; _r.Built = -1; _r.Season = ""; _r.F.Mine = false;
            _next = Start(club, now, true);
        }
        else _r = Start(club, now, ours);
    }

    private static bool Same(TypedValue a, TypedValue b) { try { return a.Equals(b); } catch { return true; } }

    private static void Live(float now)
    {
        if (Stage.Card.panel == null)
        {
            if (_goneAt < 0) { _goneAt = now; CloseList(); } else if (now - _goneAt > 20f) Drop();
            return;
        }
        if (_goneAt >= 0) { _goneAt = -1f; _look = 0; Stage.Return(); }
        if (now >= _look)
        {
            _look = now + 0.3f;
            var club = Fm.Rewrap(Fm.Context(Stage.Card, "teamcontainer", out _));
            if (club?.Get() != null && (club = ClubOf(club, now)) == null) _look = now + 0.03f;
            if (club?.Get() != null && _r != null && !Same(club, _r.Club)) { Stage.Return(); Begin(club, now); }
        }
        if (_r == null) return;
        // as ClubPage.Live
        if (!Stage.Away && (!_shown || now >= _sizeAt))
        {
            _sizeAt = now + 0.1f;
            if (ClubStage.Room(Stage.Card, ClubPlan.MinW, ClubPlan.MinH, out float w, out float h, out float k) && Stage.Other(w, h, k, 2))
            {
                if (!ClubHistoryPlan.Fits(w, h)) { LeaveToFm($"the page became {w:0} x {h:0}, Outlier's needs {ClubPlan.MinW:0} x {ClubPlan.MinH:0}: FM's shown"); return; }
                Stage.W = w; Stage.H = h; Stage.K = k; _r.Built = -1; CloseList();
            }
        }
        Again(_r, now);
        Step(_r, now, !_r.Complete);
        if (_r.Complete && _r.Void) { LeaveToFm($"FM said nothing about this club: its page shown (not answered: {_r.A.Missing})"); return; }
        if (_next != null && Step(_next, now, false) && _next.A.AllInOr(now - _next.From > 3f) && !_next.Void && ClubRead.Less(_next.F, _r.F))
        {
            // what is on show stays: FM left out what it had said before. Read again the next time the page opens
            if (_lessNotes++ < 4) Note($"read again, but with less in it: not shown (not answered: {_next.A.Missing})");
            _next.A.End(); _next = null;
        }
        if (_next != null && Step(_next, now, false) && _next.A.AllInOr(now - _next.From > 3f) && !_next.Void && !Stage.View.Busy)
        {
            _next.F.Mine = _r.F.Mine; _next.Other = _r.Other; _next.OtherIn = _r.OtherIn; _next.F.OtherName = _r.F.OtherName; _next.F.Other.AddRange(_r.F.Other);
            if (_r.Season != "") { _next.Season = _r.Season; _next.Bests[_r.Season] = _r.Bests[_r.Season]; }
            if (_r != _own) _r.A.End();
            _own?.A.End();
            _own = _r = _next; _next = null; _ownStale = false;
        }
        if (!_r.Complete || Stage.Away) return;
        // another season's eleven, or another club's places: what is shown stays until they are in
        if (_shown && now - _r.SeasonAt < 0.8f && !_r.A.AllIn) return;
        if (_r.Built != _r.A.Version && (!_shown || !Stage.View.Busy) && (_r.Built < 0 || _r.A.Empty))
        {
            _r.Built = _r.A.Version;
            Derive(_r);
            Stage.View.Show(ClubHistoryPlan.Build(_r.F, Stage.W, Stage.H));
        }
        long t0 = Stopwatch.GetTimestamp();
        bool done = Stage.View.Pump(_shown ? 1.5 : 12);
        if (!_shown) _making += (int)((Stopwatch.GetTimestamp() - t0) * 1_000_000 / Stopwatch.Frequency);
        if (!done || _shown) return;
        _shown = true; _faults = 0;
        if (_pages++ < 8)
            Note($"shown {(now - _openedAt) * 1000:0} ms after FM's page ({(_r == _own && _next != null ? "read ahead" : $"{_r.A.Count} asks")}, {Stage.View.Made} elements in {_making / 1000f:0.0} ms{(_held ? "" : ", in view")}; not answered: {_r.A.Missing})");
        _making = 0;
        if (_r.F.Ours && _r != _own) { _own?.A.End(); _own = _r; _ownStale = false; }
    }

    private static bool Step(Reading r, float now, bool waited)
    {
        if (!r.A.Empty)
        {
            if (waited) r.A.Pump(Idle.ForPage());
            else if (Idle.Take(now, out long until)) r.A.Pump(until);
        }
        Elevens(r);
        if (!r.Complete)
        {
            bool late = now - r.From > Cap + 0.3f && waited;
            if (!late && !r.A.Settled(now, r.F.Club.Is && r.BestTried, Cap)) return false;
            r.Complete = true; r.A.Version++;
        }
        if (!r.Clubs && r.A.Empty && r.Team != null) { r.Clubs = true; Others(r); }
        return true;
    }

    // ---- what is asked -------------------------------------------------------------------------------------------------------------------

    private static Reading Start(TypedValue club, float now, bool ours)
    {
        var r = new Reading { Club = club, From = now };
        var a = r.A; var f = r.F;
        f.Ours = ours; f.Club.Kind = 1; f.Club.Ref = club.Get();
        a.At = ClubAsk.PlaceOf(club, null, null);
        a.Ask(club, "Name", v => { string raw = v.AsString() ?? "", n = ClubRead.Said(Fm.Text(raw)); if (n != "") { f.Club.Raw = raw; f.Club.Name = n; } });
        a.Ask(club, "MainTeam", v => { if (v.Get() != null) r.Team = Fm.Rewrap(v); });
        a.Num(club, "YearFounded", n => f.Founded = (int)n);
        a.Text(club, "DomesticDivision.CurrentYear.DisplayValue", s => f.Now = ClubRead.YearOf(s));
        ClubAsk.Colours(a, club, x => f.Colour = x);
        ClubAsk.Honours(a, club, f.Honours, () => f.HonoursIn = true);
        ClubAsk.Seasons(a, club, f.Seasons);
        ClubAsk.Seasons(a, club, f.Seasons, false, ClubAsk.PlaceOf(club, null, null, other: club), how: "with itself to compare with");
        foreach (var (path, what, icon) in Kinds)
        {
            var m = new Mark { Icon = icon, What = what };
            f.Marks.Add(m);
            a.Words(club, path + ".HistoryRecordValue", s => { if (s.Contains('{')) return; (m.Value, m.Note) = ClubRead.Record(s); r.Marks.Add((path + " '" + s + "'", m)); });
        }
        a.List(club, "PastManagers", rows =>
        {
            f.Bosses.Clear();
            foreach (var row in rows)
            {
                var b = new Boss();
                f.Bosses.Add(b);
                a.Named(row, "Manager", b.P);
                a.Ask(row, "DateJoined", v => b.From = ClubRead.Day(ClubAsk.Str(v)));
                a.Ask(row, "DateLeft", v => b.To = ClubRead.Day(ClubRead.Said(ClubAsk.Str(v))));
                a.Num(row, "WinPercentage", n => b.Pct = n);
                a.Num(row, "TotalWins", n => b.W = (int)n); a.Num(row, "TotalDraws", n => b.D = (int)n); a.Num(row, "TotalLosses", n => b.L = (int)n);
                a.Num(row, "TotalHonours", n => b.Won = (int)n);
            }
        }, most: 40);
        r.Bests[""] = new Eleven();
        // the day FM's own records of managers begin: the game's first
        Fm.Once("game.GameStartDate", v => { f.Since = ClubRead.Day(ClubAsk.Str(v)); a.Version++; });
        return r;
    }

    // FM's best eleven needs the team and a year: none, 0, is all time, as its own page has it
    private static void Elevens(Reading r)
    {
        if (r.BestTried || r.Team == null) return;
        r.BestTried = true;
        var a = r.A; var all = TypedValue.Create(0);
        a.List(r.Club, "AllTimeBestXI.AllTimeBestXISeasonList", rows =>
        {
            r.Options.Clear();
            foreach (var row in rows)
            {
                var o = new Option();
                r.Options.Add(o);
                a.Text(row, "DisplayValue", s => o.Text = s);
                a.Ask(row, "PropertyValue", v => o.Year = Fm.Rewrap(v));
            }
        }, at: ClubAsk.PlaceOf(r.Club, r.Team, all));
        Best(r, "", all);
    }

    // As ClubPage.Again: the league places from FM's own chart, if FM didn't answer Outlier's ask
    private static void Again(Reading r, float now)
    {
        if (r.Again || !r.A.Empty || now - r.From < 0.35f) return;
        r.Again = true;
        if (r.F.Seasons.Count == 0 && ClubAsk.PlaceIn(Stage.Card.Q((string)null, "fm-league-history-chart")) is { } chart)
            ClubAsk.Seasons(r.A, r.Club, r.F.Seasons, true, chart, how: "from FM's page");
    }

    private static void Best(Reading r, string season, TypedValue year)
    {
        var e = r.Bests[season] = new Eleven();
        var at = ClubAsk.PlaceOf(r.Club, r.Team, year);
        var a = r.A;
        a.List(r.Club, "AllTimeBestXI.AllTimeBestXITeam", rows =>
        {
            e.Men.Clear();
            foreach (var row in rows.Take(11))
            {
                var m = new Man();
                e.Men.Add(m);
                a.Named(row, "BestPlayer", m.P, at: at);
                a.Text(row, "BestPlayer.ShirtName", s => m.Shirt = s, at: at);
                a.Ask(row, "Position", v =>
                {
                    double n = ClubAsk.Number(v);
                    m.In = (int)(double.IsNaN(n) ? Spots.Mask(ClubAsk.Str(v)) : n);
                }, at: at);
                a.Num(row, "BestPlayer.BestXIRating", n => m.Rating = n, at: at);
                a.Num(row, "BestPlayer.BestXIAppearances", n => m.Games = n, at: at);
                a.Num(row, "BestPlayer.BestXIGoals", n => m.Scored = n, at: at);
            }
            e.Known = e.Men.Count > 0;
        }, at: at);
    }

    // The clubs FM offers to compare with, behind the page
    private static void Others(Reading r) =>
        r.A.List(r.Team, "DivisionOrNextDivisionIfNone.ComparisonTeamList", rows =>
        {
            r.Others.Clear();
            foreach (var row in rows)
            {
                var n = new Named();
                r.Others.Add((row, n));
                r.A.Named(row, "", n, 0, false);
            }
        }, false, most: 60);

    private static void Compare(Reading r, TypedValue team, Named n)
    {
        r.F.Other.Clear(); r.F.OtherName = "";
        r.Other = team; r.OtherIn = false; r.Built = -1;
        if (team == null) return;
        r.SeasonAt = Time.realtimeSinceStartup;
        r.A.Ask(team, "Club", v =>
        {
            if (v.Get() == null || r.Other != team) return;
            var club = Fm.Rewrap(v);
            ClubAsk.Seasons(r.A, club, r.F.Other, true, ClubAsk.PlaceOf(club, null, null), () => r.OtherIn = true);
            r.F.OtherName = n.Name;
        });
    }

    // ---- from the answers to what the page says -------------------------------------------------------------------------------------------

    private static void Derive(Reading r)
    {
        var f = r.F;
        ClubRead.InOrder(f.Seasons); ClubRead.InOrder(f.Other);
        f.Honours.RemoveAll(t => !t.Comp.Is);
        f.Bosses.RemoveAll(b => !b.P.Is);
        f.Bosses.Sort((x, y) => x.To == "" != (y.To == "") ? (x.To == "" ? -1 : 1) : ClubRead.DayNumber(y.From).CompareTo(ClubRead.DayNumber(x.From)));
        var now = f.Bosses.Find(b => b.To == "");
        f.Began = f.Ours && now != null ? ClubRead.SeasonEnd(now.From) : 0;
        foreach (var e in r.Bests.Values) { e.Men.RemoveAll(m => !m.P.Is); e.Known = e.Men.Count > 0; }
        var years = Years(r);
        f.SeasonsKnown = years.Count > 0;
        f.BestOf = r.Season;
        int at = r.Season == "" ? years.Count : years.IndexOf(r.Season);
        f.Older = at > 0; f.Newer = at >= 0 && at < years.Count - 1;
        f.Best = r.Bests.TryGetValue(r.Season, out var b11) ? b11 : new Eleven();
        f.CanCompare = r.Others.Any(o => o.N.Is);
        if (!_told && r.Marks.Count > 0) { _told = true; Note("records as FM gives them: " + string.Join("; ", r.Marks.Select(m => m.What))); }
    }
    private static List<string> Years(Reading r) => r.Options.Where(o => o.Year != null && ClubRead.YearOf(o.Text) > 0).Select(o => o.Text).Distinct().OrderBy(ClubRead.YearOf).ToList();

    // ---- clicks ------------------------------------------------------------------------------------------------------------------------------

    private static void Clicked(string what)
    {
        if (_r == null || !Stage.On) return;
        try
        {
            bool list = _list != null;
            CloseList();
            switch (what)
            {
                case "time:mine": _r.F.Mine = true; break;
                case "time:club": _r.F.Mine = false; break;
                case "fm": Stage.ToFm("Back to the club's history"); return;
                case "best:0": Pick(""); break;
                case "best:1": case "best:-1":
                    var years = Years(_r); int at = (_r.Season == "" ? years.Count : years.IndexOf(_r.Season)) + (what == "best:1" ? 1 : -1);
                    if (at < 0 || at >= years.Count) return;
                    Pick(years[at]);
                    break;
                case "compare": if (!list) OpenList(); return;
            }
            _r.Built = -1;
        }
        catch (Exception e) { Note($"{what}: {Hover.FirstLine(e.Message)}"); }
    }

    private static void Pick(string season)
    {
        _r.Season = season;
        if (_r.Bests.ContainsKey(season)) return;
        _r.SeasonAt = Time.realtimeSinceStartup;
        Best(_r, season, _r.Options.Find(o => o.Text == season).Year);
    }

    // the clubs to compare with, under the box pressed
    private static void OpenList()
    {
        var page = ClubHistoryPlan.Build(_r.F, Stage.W, Stage.H);
        var tile = page.Kids.Find(k => k.Key == "league"); var box = tile?.Kids.Find(k => k.Do == "compare");
        if (box == null) return;
        const float row = 28, wide = 260;
        var clubs = _r.Others.Where(o => o.N.Is && o.N.Name != _r.F.Club.Name).OrderBy(o => o.N.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        int n = clubs.Count + (_r.F.OtherName != "" ? 1 : 0);
        float k = Stage.K, top = (tile.Y + 1 + box.Y + box.H) * k + 4, right = (tile.X + 1 + box.X + box.W) * k, high = Math.Min(n * row + 2, Stage.H * k - top - 20);
        _list = new VisualElement { name = "olr-history-clubs" };
        var s = _list.style;
        s.position = Position.Absolute; s.left = right - wide; s.top = top; s.width = wide; s.height = high;
        s.backgroundColor = Hex(Olr.Bar); s.overflow = Overflow.Hidden;
        Border(_list, 1, Hex(Olr.Edge)); Radius(_list, 6);
        var sv = new ScrollView(ScrollViewMode.Vertical);
        sv.style.flexGrow = 1;
        SlimScroll(sv);
        _list.Add(sv);
        void Item(string text, Action act, bool on)
        {
            var e = new VisualElement();
            e.style.height = row; e.style.flexShrink = 0; e.style.justifyContent = Justify.Center; e.style.paddingLeft = 12; e.style.paddingRight = 12;
            var l = Lbl(e, text, 13.5f, on ? Color.white : Hex(Olr.Second), on);
            l.style.overflow = Overflow.Hidden; l.style.textOverflow = TextOverflow.Ellipsis; l.style.whiteSpace = WhiteSpace.NoWrap;
            ClubView.Light(ListKeep, e, Hex(Olr.Lifted));
            Slots.Click(e, () => { try { CloseList(); act(); } catch (Exception x) { Note("compare: " + Hover.FirstLine(x.Message)); } }, ListKeep);
            sv.Add(e);
        }
        var r = _r;
        if (r.F.OtherName != "") Item("No comparison", () => Compare(r, null, null), false);
        foreach (var (team, name) in clubs) Item(name.Name, () => Compare(r, team, name), name.Name == r.F.OtherName);
        Stage.Host.Add(_list);
    }
    private static void CloseList()
    {
        if (_list == null) return;
        try { _list.RemoveFromHierarchy(); } catch { }
        _list = null;
    }

    // ---- your own club, before its page is opened -------------------------------------------------------------------------------------------

    private static bool _pictures;
    private static void Ahead(float now)
    {
        if (_own is { Complete: true } && !_ownStale)
        {
            if (!_pictures)
            {
                _pictures = true;
                void Face(Named p, float size) { if (p is { Is: true, Ref: Il2CppSystem.Object o }) Faces.Fetch(p.Raw, p.Name, () => o, false, size); }
                foreach (var m in _own.Bests[""].Men) Face(m.P, 40);
                foreach (var b in _own.F.Bosses.Take(4)) Face(b.P, 34);
                foreach (var t in ClubRead.Cabinet(_own.F.Honours).Take(8)) if (t.Comp.Ref is Il2CppSystem.Object o) Faces.Fetch(t.Comp.Raw, t.Comp.Name, () => o, true, 28, Faces.Of.Comp);
            }
            if (!_own.Clubs && Calm.MayRead("clubhistory")) Step(_own, now, false);
            else if (!_own.A.Empty && Calm.MayRead("clubhistory") && Idle.Take(now, out long until)) _own.A.Pump(until);
            return;
        }
        if (now < _aheadNext || !ClubOurs.Ready(now, "clubhistory") || !Settings.On("ClubHistory")) return;
        if (_own == null || _own.Complete) { _own?.A.End(); _own = Start(ClubOurs.Club, now, true); _ownStale = _pictures = false; }
        if (!Step(_own, now, false)) return;
        if (_own.Void)
        {
            if (_aheadNotes++ < 4) Note($"nothing about your club yet ({_own.A.Count} asks): read again later");
            _own.A.End(); _own = null;
            ClubOurs.Void(now); _aheadNext = now + 3f;
            return;
        }
        if (ClubRead.Thin(_own.F) && _aheadTries++ < 3)
        {
            if (_lessNotes++ < 4) Note($"your club's history read ahead without trophies, seasons or managers: read again in 20 s (not answered: {_own.A.Missing})");
            _own.A.End(); _own = null; _aheadNext = now + 20f;
            return;
        }
        _aheadTries = 0;
        if (_aheadNotes++ < 4) Note($"your club's history read ahead: {_own.A.Count} asks in {(now - _own.From) * 1000:0} ms; not answered: {_own.A.Missing}");
    }
}
