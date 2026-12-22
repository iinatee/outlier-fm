using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// 0.10.16: a club's own page, any club's (Nathan 22 Dec 18:58: "The WTS skin also has a great club overview and history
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
        public string Position = "";
        public readonly List<Option> Options = new();
        public Option Now_ = new();
        public string Season = "";                    // "": this one
        public readonly Dictionary<string, Deals> Seasons = new();
        public string Sym;
        public readonly Dictionary<Man, League.Known> Data = new();
        public OtherLeagues.Whose Whose;
        public readonly List<(SI.Bindable.Bindings.Key, SI.Bindable.Bindings.ValueChangedCallback)> LeagueAsks = new();
        public bool DataDone;
        public object NewsFrom; public int NewsN; public bool NewsSeen;
        public float NewsNext;
        public void End() { A.End(); Fm.Release(LeagueAsks); }
    }

    private sealed class Deal_ { public TypedValue Src; public double Fee = double.NaN; public bool Loan, Asked; public Move M = new(); }
    private sealed class Deals { public readonly List<Deal_> In = new(), Out = new(); public int InN = -1, OutN = -1; public double InSum = double.NaN, OutSum = double.NaN; public bool GotIn, GotOut, Names; public ClubAsk.Place At; public float Asked = Time.realtimeSinceStartup; }

    private static readonly ClubWatch Watch = new("BindingRoot", "club", "FirstTeam");
    private static readonly ClubStage Stage = new("olr-club", Clicked);
    private static Reading _r, _next, _own;            // on the page; to take its place; your own club's, read ahead
    private static bool _broken, _held, _shown, _ownStale;
    private static VisualElement _found, _left;        // _left: a page left to FM
    private static float _openedAt, _goneAt = -1f, _look, _factor = 1;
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
        var p = Watch.Opened(element, el => { _shown = false; _held = Fade.Hold(el, Ready, HoldCap, 0.14f); });
        if (p != null) { _ours = true; Notice(p); }
        return _held;
    }
    private static bool _ours;      // the page just opened is a club's
    private static bool Ready() => _broken || _shown || (_ours ? !Stage.On && _found == null : !Watch.Waiting);

    // The page's first column, from the watch or the census.
    public static void Notice(VisualElement first)
    {
        if (_broken || first == null) return;
        if (_left != null && _left.Pointer == first.Pointer) return;
        if (Stage.On && Stage.Found.Pointer == first.Pointer) { _shown = _r != null && Stage.View.Any && !Stage.View.Busy; return; }
        if (_found != null && _found.Pointer == first.Pointer) return;
        var card = ClubStage.CardOf(first);
        if (card == null) { _left = first; ClubSite.Notice(first); return; }
        Drop();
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
        if (data && f != null) ClubSite.Notice(f);
    }

    private static void Fail(Exception e)
    {
        _broken = true;
        try { var f = _found ?? Stage.Found; Drop(); if (f != null) ClubSite.Notice(f); } catch { }
        Out.Line("clubpage: off for this session, FM's page shown: " + Hover.FirstLine(e.Message) + " " + Where(e));
    }
    internal static string Where(Exception e) { var l = (e.StackTrace ?? "").Split('\n'); return l.Length > 0 ? l[0].Trim() : ""; }

    public static void NewSave()
    {
        Drop(); Watch.Drop();
        _own?.End(); _own = null; _ownStale = false; _left = null;
        _factorKnown = false; _factor = 1; _factorSym = null;
    }
    public static void Stale() => _ownStale = true;

    // ---- each frame --------------------------------------------------------------------------------------------------------------------

    public static void Tick(float now)
    {
        if (_broken) return;
        try
        {
            if (Watch.Look(now) is { } p) { if (Watch.Said != "" && _pages == 0) Note(Watch.Said); _ours = true; Notice(p); }
            if (_found != null) Page(now);
            else if (Stage.On) Live(now);
            if (!Stage.On && _found == null && !Watch.Waiting) Ahead(now);
        }
        catch (Exception e) { Fail(e); }
    }

    // FM's page is there: whose it is, and whether Outlier's fits
    private static void Page(float now)
    {
        if (_found.panel == null) { if (now - _openedAt > 2f) Drop(); return; }
        var card = ClubStage.CardOf(_found);
        if (card == null) { Drop(); return; }
        if (!ClubStage.Size(card, out float w, out float h)) { if (now - _openedAt > 3f) Drop(); return; }
        if (!ClubPlan.Fits(w, h)) { LeaveToFm($"the page is {w:0} x {h:0}, Outlier's needs {ClubPlan.MinW:0} x {ClubPlan.MinH:0}: FM's shown with the squad data", true); return; }
        var club = Fm.Rewrap(Fm.Context(_found, "club", out _));
        if (club?.Get() == null) { if (now - _openedAt > 1f) LeaveToFm("no club behind the page: FM's shown", false); return; }
        var found = _found;
        if (!Stage.Mount(found, card, w, h)) { LeaveToFm("FM's page is not made as expected: left as it is", true); return; }
        _found = null;
        Begin(club, now);
        Live(now);
    }

    private static void Begin(TypedValue club, float now)
    {
        if (_r != null && _r != _own) _r.End();
        if (_next != null && _next != _own) _next.End();
        _next = null; _shown = false;
        bool ours = ClubOurs.Is(club);
        if (ours && _own is { Complete: true } && !_ownStale)
        {
            _r = _own; _r.Built = -1; _r.Season = ""; _r.F.ShowExpected = false;
            _next = Start(club, now, true);           // the same again behind it: FM may say something new
            _next.Behind = true;
        }
        else _r = Start(club, now, ours);
    }

    private static Reading Start(TypedValue club, float now, bool ours)
    {
        var r = new Reading { Club = club, From = now };
        r.F.Ours = ours;
        First(r);
        return r;
    }

    // The page on screen (or on its way to it)
    private static void Live(float now)
    {
        if (Stage.Card.panel == null)
        {
            // FM may bring the same page back: kept for a while
            if (_goneAt < 0) _goneAt = now; else if (now - _goneAt > 20f) Drop();
            return;
        }
        if (_goneAt >= 0) { _goneAt = -1f; _look = 0; }
        if (now >= _look)
        {
            _look = now + 0.3f;
            // the same page for another club, or another size
            var club = Fm.Rewrap(Fm.Context(Stage.Found, "club", out _));
            if (club?.Get() != null && _r != null && !Same(club, _r.Club)) { Stage.Return(); Begin(club, now); }
            if (!Stage.Away && ClubStage.Size(Stage.Card, out float w, out float h) && (Math.Abs(w - Stage.W) > 2 || Math.Abs(h - Stage.H) > 2))
            {
                if (!ClubPlan.Fits(w, h)) { LeaveToFm($"the page became {w:0} x {h:0}: FM's shown", true); return; }
                Stage.W = w; Stage.H = h; _r.Built = -1;
            }
        }
        if (_r == null) return;
        Step(_r, now, !_r.Complete);
        if (!_r.IsClub) { LeaveToFm("not a club: FM's page shown", false); return; }
        if (_next != null && Step(_next, now, false) && _next.DataDone && Stage.View is { Busy: false })
        {
            if (_r != _own) _r.End();
            _own?.End();
            _next.Season = _r.Season; _next.F.ShowExpected = _r.F.ShowExpected;
            if (_next.Season != "") Deal(_next, _next.Season);
            _next.F.News.AddRange(_r.F.News); _next.NewsFrom = _r.NewsFrom; _next.NewsN = _r.NewsN; _next.NewsSeen = _r.NewsSeen;
            _own = _r = _next; _next = null; _r.Behind = false; _ownStale = false;
        }
        if (!_r.Complete || Stage.Away) return;
        if (!_shown && !_r.NewsSeen && now - _openedAt < 0.2f) return;   // FM's list of stories comes a moment after its page
        // another season chosen: the one shown stays until its names are in
        if (_r.Season != "" && _r.Seasons.TryGetValue(_r.Season, out var ds) && now - ds.Asked < 0.8f && (!ds.Names || Largest(ds.In).Concat(Largest(ds.Out)).Any(x => !x.M.P.Is))) return;
        if (_r.Built != _r.A.Version && (_shown == false || !Stage.View.Busy) && (_r.Built < 0 || _r.A.Empty))
        {
            _r.Built = _r.A.Version;
            Derive(_r);
            ClubPlan.Wear(_r.F.Kits[0]);
            Stage.View.Show(ClubPlan.Build(_r.F, Stage.W, Stage.H));
        }
        long t0 = Stopwatch.GetTimestamp();
        bool done = Stage.View.Pump(_shown ? 1.5 : 12);
        if (!_shown) _making += (int)((Stopwatch.GetTimestamp() - t0) * 1_000_000 / Stopwatch.Frequency);
        if (!done || _shown) return;
        _shown = true;
        if (_pages++ < 8)
            Note($"shown {(now - _openedAt) * 1000:0} ms after FM's page ({(_r == _own && _r.Complete && _next != null ? "read ahead" : $"{_r.A.Count} asks")}, {Stage.View.Made} elements in {_making / 1000f:0.0} ms{(_held ? "" : ", in view")}; not answered: {_r.A.Missing})");
        _making = 0;
        if (_r.F.Ours && _r != _own) { _own?.End(); _own = _r; _ownStale = false; }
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
        Data(r, now);
        return true;
    }

    // ---- what is asked ---------------------------------------------------------------------------------------------------------------------

    private static void First(Reading r)
    {
        var a = r.A; var c = r.Club; var f = r.F;
        a.Ask(c, "MainTeam", v => { if (v.Get() != null) r.Team = Fm.Rewrap(v); });
        a.Ask(c, "MainTeam.IsClub", v => { if (ClubAsk.Str(v) != "" && !ClubAsk.Yes(v)) r.IsClub = false; });
        a.Ask(c, "DomesticDivision.CurrentYear.PropertyValue", v => r.Year = ClubAsk.Keep(v));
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
            int at = i; uint? back = null, fore = null;
            void Set() { if (back is { } b && fore is { } g) f.Kits[at] = new Kit { Back = b, Fore = g }; }
            a.Ask(c, $"MainTeam.{kits[i]}.BackgroundColour", v => { back = ClubAsk.Colour(v); Set(); });
            a.Ask(c, $"MainTeam.{kits[i]}.ForegroundColour", v => { fore = ClubAsk.Colour(v); Set(); });
        }
        a.Text(c, "MediaPredictionText", s => f.Media = s);
        a.Num(c, "SeasonTicketHolders", n => f.Tickets = Sheet.N(n));
        a.Text(c, "ChairmanStatusString", s => f.Owner = s);
        a.Text(c, "TrainingFacilityRating.Description", s => f.Training = s);
        a.Text(c, "YouthFacilityRating.Description", s => f.Youth = s);
        a.Text(c, "YouthRecruitment", s => { if (!s.Contains('{')) f.Recruits = s; });
        a.Text(c, "YouthRecruitment.Description", s => f.Recruits = s);
        ClubAsk.Honours(a, c, f.Honours);
        ClubAsk.Seasons(a, c, f.Seasons);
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
        a.List(t, "RecentFormFixtures", rows => Games(r, rows, f.Last, true), most: 10);
        a.List(t, "Next5Fixtures", rows => Games(r, rows, f.Next, false), most: 5);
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

    private static void Games(Reading r, List<TypedValue> rows, List<Game> into, bool played)
    {
        var a = r.A;
        into.Clear();
        foreach (var row in rows)
        {
            var g = new Game { Result = played ? 2 : 0 };
            into.Add(g);
            a.Named(row, "TeamOpponent", g.Opp);
            a.Named(row, "Competition", g.Comp, 2);
            a.Ask(row, "FixtureDate", v => g.Day = ClubRead.Day(ClubAsk.Str(v)));
            a.Text(row, "MatchVenueShort", s => { g.Home = s.StartsWith("H", StringComparison.OrdinalIgnoreCase); g.Neutral = s.StartsWith("N", StringComparison.OrdinalIgnoreCase); });
            if (played) a.Text(row, "ResultLinkableNoSpaces", s => g.Score = s);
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
            a.Text(from, path + ".TransferValueRange.TransferValueRangeString", s => { if (s.Contains('{')) return; p.Big = s; p.Small = "value"; r.Sym ??= ContractPlan.ParseMoney(s).Sym; });
        }
    }
    private static string Plain(string s) => s.Replace("<br>", " ").Replace("\n", " ").Trim();

    // ---- the eleven ---------------------------------------------------------------------------------------------------------------------------

    private static double Spot(TypedValue v)
    {
        double n = ClubAsk.Number(v);
        return double.IsNaN(n) ? Spots.Mask(ClubAsk.Str(v)) : n;
    }

    private static Man One(ClubAsk a, TypedValue row, string player, string position, ClubAsk.Place at, bool counts, bool match)
    {
        var m = new Man();
        a.Named(row, player, m.P, 0, counts, at);
        a.Text(row, player + ".ShirtName", s => m.Shirt = s, counts, at);
        a.Ask(row, position, v => m.In = (int)Spot(v), counts, at);
        a.Num(row, "SquadNumber", n => m.No = (int)n, counts, at);
        if (!match) return m;
        a.Num(row, "MatchRating", n => m.Rating = n, counts, at);
        a.Ask(row, "ScoredInMatch", v => { double n = ClubAsk.Number(v); m.Goals = double.IsNaN(n) ? ClubAsk.Yes(v) ? 1 : 0 : (int)n; }, counts, at);
        return m;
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

    private static IEnumerable<Deal_> Largest(List<Deal_> all) => all.Where(d => !d.Loan && d.Fee > 0).OrderByDescending(d => d.Fee).Take(3);

    // The names of the three largest each way, once the fees are in
    private static void Names(Reading r, bool anyway = false)
    {
        foreach (var d in r.Seasons.Values)
        {
            if (d.Names || !d.GotIn && !d.GotOut) continue;
            bool whole = d.GotIn && d.GotOut && r.A.Empty && !d.In.Concat(d.Out).Any(x => double.IsNaN(x.Fee));
            if (!whole && !anyway && !(r.Complete && Time.realtimeSinceStartup - d.Asked > 0.6f)) continue;
            d.Names = true;
            foreach (var (l, team) in new[] { (d.In, "SellingTeam"), (d.Out, "BuyingTeam") })
                foreach (var x in Largest(l))
                {
                    r.A.Named(x.Src, "Player", x.M.P, at: d.At);
                    r.A.Named(x.Src, team, x.M.Club, at: d.At);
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
        a.List(t, "TeamReportExpectedTactic.Players", rows =>
        {
            if (rows.Count < 11) return;
            var e = r.F.Expected; e.Men.Clear(); e.Known = true;
            foreach (var row in rows.Take(11)) e.Men.Add(One(a, row, "Player", "Position", null, false, false));
        }, false);
        a.List(r.Club, "DomesticDivision.PastTransferSeasonOptions", rows =>
        {
            r.Options.Clear();
            foreach (var row in rows)
            {
                var o = new Option();
                r.Options.Add(o);
                a.Text(row, "DisplayValue", s => o.Text = s, false);
                a.Ask(row, "PropertyValue", v => o.Year = ClubAsk.Keep(v), false);
            }
        }, false);
    }

    // FM's own list of stories about the club is in its page: no other way to them is asked for.
    private static void News(Reading r, float now)
    {
        if (r != _r || !Stage.On || now < r.NewsNext || Stage.Away) return;
        r.NewsNext = now + (r.NewsN > 0 ? 2f : 0f);
        if (r.NewsN == 0 && now - _openedAt > 5f) r.NewsNext = now + 2f;
        var list = Stage.Found.hierarchy.parent?.Q("StoriesList", (string)null)?.TryCast<SI.Bindable.StreamedObjectList>();
        Il2CppSystem.Collections.IList l = null;
        try { l = list?.SourceData; } catch { }
        int n = Fm.N(l);
        r.NewsSeen |= l != null;
        if (n == 0 || r.NewsN == n && r.NewsFrom is Il2CppSystem.Collections.IList was && was.Pointer == l.Pointer) return;
        r.NewsFrom = l; r.NewsN = n;
        r.F.News.Clear();
        for (int i = 0; i < Math.Min(3, n); i++)
        {
            var row = Fm.AsTyped(l[i]); var s = new Story { Row = l[i] };
            r.F.News.Add(s);
            r.A.Text(row, "NewsTitleString", x => s.Title = x, false);
            r.A.Text(row, "NewsItemAgeRoundedString", x => s.Age = x, false);
        }
        r.A.Version++;
    }

    // ---- the players on data ------------------------------------------------------------------------------------------------------------------------------

    private static float _dataAt;
    private static void Data(Reading r, float now)
    {
        if (now < _dataAt && r == _r && r.Data.Count > 0) return;
        _dataAt = now + 0.1f;
        if (r.DataDone && r.F.Played11.Men.Concat(r.F.Expected.Men).All(m => !m.P.Is || r.Data.ContainsKey(m))) return;
        if (!League.Ready || !r.A.Empty) return;
        int nm = League.Measures.Length;
        foreach (var m in r.F.Played11.Men.Concat(r.F.Expected.Men))
        {
            if (r.Data.ContainsKey(m) || !m.P.Is) continue;
            if (League.ByName.TryGetValue(m.P.Name, out var k) && League.TeamKey(k.Team ?? "") == League.TeamKey(r.F.Club.Name)) { r.Data[m] = k; continue; }
            if (r.Data.FirstOrDefault(x => x.Key.P.Name == m.P.Name).Value is { } known) { r.Data[m] = known; continue; }
            if (m.P.Ref is not Il2CppSystem.Object o) continue;
            var src = Fm.AsTyped(o);
            var row = new float[League.Fields.Length];
            Array.Fill(row, float.NaN);
            r.Data[m] = new League.Known { Name = m.P.Name, Values = row, Src = src };
            for (int i = 0; i < row.Length; i++) { int at = i; r.A.Ask(src, League.Fields[i], v => { float x = (float)ClubAsk.Number(v); row[at] = float.IsNaN(x) ? float.NegativeInfinity : x; }, false); }
        }
        if (!r.A.Empty) return;
        bool all = true, some = false;
        foreach (var (m, k) in r.Data)
        {
            float pos = k.Values[nm], mins = k.Values[nm + 1];
            if (float.IsNaN(pos) || float.IsNaN(mins)) { all = false; m.Why = "Reading\u2026"; continue; }
            var v = League.ByName.TryGetValue(k.Name, out var mine) && ReferenceEquals(mine, k) ? k.Values : League.Trusted(k.Values);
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
        if (!r.DataDone && now - r.From > 12f) { r.DataDone = true; foreach (var (m, _) in r.Data) if (m.Score == null && m.Why.EndsWith("\u2026")) Put(r, m, null, null, "", "No figures"); }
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
        f.Place = r.Position;
        f.Last.RemoveAll(g => !g.Opp.Is); f.Next.RemoveAll(g => !g.Opp.Is);
        var last = f.Last.OrderBy(g => ClubRead.DayNumber(g.Day)).ToList();
        if (last.Count > 5) last = last.Skip(last.Count - 5).ToList();
        f.Last.Clear(); f.Last.AddRange(last);
        foreach (var g in f.Last)
            if (g.Result == 2 && g.Score != "") { g.Score = ClubRead.Ours(g.Score, g.Home || g.Neutral); g.Result = ClubRead.Result(g.Score); }
        var next = f.Next.OrderBy(g => ClubRead.DayNumber(g.Day)).ToList();
        f.Next.Clear(); f.Next.AddRange(next);

        var e = f.Played11;
        if (e.Men.Count > 11)
        {
            // those with a place on the pitch, the first eleven of them
            var on = e.Men.Where(m => Spots.Plain(m.In) != 0).Take(11).ToList();
            if (on.Count == 11) { e.Men.Clear(); e.Men.AddRange(on); }
        }
        e.Men.RemoveAll(m => !m.P.Is && m.In == 0);
        foreach (var o in r.OutOf) if (o.Out != 0 && e.Men.Find(m => m.P.Name == o.P.Name) is { } m) m.Out = o.Out;
        e.InShape = Spots.Shape(e.Men.Select(m => m.In)); e.OutShape = Spots.Shape(e.Men.Select(m => m.Out));
        e.Known = e.Men.Count > 0;
        e.Said = ClubRead.Told(f.Last.LastOrDefault());
        f.Expected.InShape = Spots.Shape(f.Expected.Men.Select(m => m.In));

        // the money: FM's numbers are pounds; its headings say what they are in the currency shown
        Money(r);
        string sym = r.Sym ?? _factorSym ?? "\u00a3";
        string Sum(double v) => double.IsNaN(v) ? "" : TransferPlan.Money(v * _factor, sym);
        if (r.Seasons.TryGetValue(r.Season, out var d))
        {
            f.InN = d.InN >= 0 ? d.InN : d.GotIn ? d.In.Count : -1; f.OutN = d.OutN >= 0 ? d.OutN : d.GotOut ? d.Out.Count : -1;
            f.InSum = Sum(d.InSum); f.OutSum = Sum(d.OutSum);
            foreach (var (l, into) in new[] { (d.In, f.In), (d.Out, f.Out) })
            {
                into.Clear();
                foreach (var x in Largest(l)) { x.M.Shown = Sum(x.Fee); if (x.M.P.Is) into.Add(x.M); }
            }
        }
        var years = Years(r); int at = years.IndexOf(r.Season == "" ? r.Now_.Text : r.Season);
        f.SeasonOf = r.Season == "" ? r.Now_.Text : r.Season;
        f.Older = at > 0; f.Newer = at >= 0 && at < years.Count - 1;
        if (!ClubView.NewsRows) foreach (var n in f.News) n.Row = null;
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
                case "show:expected": _r.F.ShowExpected = true; break;
                case "show:played": _r.F.ShowExpected = false; break;
                case "season:1": case "season:-1":
                    var years = Years(_r); int at = years.IndexOf(_r.Season == "" ? _r.Now_.Text : _r.Season) + (what == "season:1" ? 1 : -1);
                    if (at < 0 || at >= years.Count) return;
                    Deal(_r, years[at] == _r.Now_.Text ? "" : years[at]);
                    break;
                case "go:squad": Press("FirstTeam"); return;
                case "go:transfers": Press("TransferHistory"); return;
                case "go:club": Press("About"); return;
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
    private static int _aheadNotes;
    private static void Ahead(float now)
    {
        if (_own != null && _own.Complete && !_ownStale)
        {
            if (_pictures) { if (now >= _artNext && Calm.MayRead("clubpage")) { _artNext = now + 0.2f; if (!ClubArt.Ahead()) _artNext = now + 30f; } }
            else if (_own.DataDone || now - _own.From > 15f) { _pictures = true; Pictures(_own); }
            else if (Calm.MayRead("clubpage")) Step(_own, now, false);
            return;
        }
        if (!ClubOurs.Ready(now, "clubpage") || !Settings.On("ClubOverview")) return;
        if (_own == null || _own.Complete)
        {
            _own?.End();
            _own = Start(ClubOurs.Club, now, true);
            _ownStale = false; _pictures = false;
        }
        bool done = Step(_own, now, false);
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
        foreach (var m in f.Played11.Men) Face(m.P, FaceSize.Small);
        foreach (var g in f.Last) { Badge(g.Opp, 28); Badge(g.Comp, 16); }
        foreach (var g in f.Next) { Badge(g.Opp, 20); Badge(g.Comp, 20); }
        if (r.Seasons.TryGetValue("", out var d))
            foreach (var x in Largest(d.In).Concat(Largest(d.Out))) { Face(x.M.P, FaceSize.Row); Badge(x.M.Club, 20); }
    }
}
