using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using BepInEx;
using SI.Core;
using DateTime = System.DateTime;

namespace Outlier;

// Fills the book of a career (SeasonBook.cs) by itself: nothing to press, nothing to remember. After a save has loaded, after every Continue and after every match it looks at FM's list of
// your team's fixtures and reads those the book hasn't got, one match at a time, in the quiet moments the other background reads use; FM still has every figure of a match that is over.
// The league is taken over from Outlier's own reading of it (League, ClubScale), which is asked for again where it is too old, most of all before FM turns the season.
//  * The book lies in BepInEx's config folder (outlier-seasons), a file a way a career has gone. FM's own saves are never touched, and no file is ever changed in place.
//  * A save loaded again and played another way gets a book of its own from the day the two part (BookRule.Parts, Replayed).
//  * Files are read and written on another thread; what it gets is a copy of the lists.
// Read only. [Views] KeepStatistics. Log: "seasonkeep:", with counts alone.
internal static class SeasonKeep
{
    private const string Part = "seasonkeep"; private const float MatchBy = 5f, AskBy = 8f; private const int MostBooks = 12, Every = 10;
    private enum At { Idle, Who, Files, Sure, Matches }

    // ---- what is kept, under FM's own names ------------------------------------------------------------------------------------------------------------------------

    internal static readonly string[] TeamKeys =
    {
        "ExpectedGoals", "NonPenaltyExpectedGoals", "TotalShots", "ShotsOnTarget", "ChancesCreated", "TotalPossession", "PassCompleted", "PassAttempts", "ProgressivePasses", "FinalThirdPasses", "CrossesCompleted", "CrossAttempts",
        "OppositionPassesPerDefensiveAction", "TackleCompleted", "TackleAttempts", "HeaderCompleted", "HeaderAttempts", "ShotsBlockedDefending", "Corners", "FoulsMade", "Offsides", "YellowCards", "RedCards", "AverageRatingFloat",
    };
    internal static readonly string[] ManKeys =
    {
        "Goals", "Assists", "TotalRating", "TotalShots", "ShotsOnTarget", "ExpectedGoals", "NonPenaltyExpectedGoals", "ExpectedAssists", "KeyPasses", "OpenPlayKeyPasses", "ChancesCreated", "OpenPlayCrossesCompleted", "OpenPlayCrossesAttempted",
        "ProgressivePasses", "DribblesMade", "PassCompleted", "PassAttempts", "PossessionLost", "PossessionWon", "PressuresCompleted", "TackleCompleted", "TackleAttempts", "KeyTackles", "Interceptions", "HeaderCompleted", "HeaderAttempts", "KeyHeaders",
        "Clearances", "ShotsBlockedDefending", "FoulsMade", "FoulsAgainst", "GoalMistakes", "Sprints", "DistanceRan", "ShotsFaced", "TotalSaves", "SavesHeld", "Conceded", "YellowCardedInMatch", "RedCardedInMatch",
    };
    // what of a tactic can be a change: FM's own numbers of each choice
    internal static readonly string[] SetKeys =
    {
        "Mentality", "DefensiveLine", "LineOfEngagement", "PressingTrigger", "PassingDirectness", "Patience", "TacticWidth", "DefensiveTransition", "AttackingTransition", "CreativeFreedom", "Tackling", "TacticalStyle", "BuildUpStrategy", "PressingTrap", "Dribbling",
    };

    // ---- for the pages -----------------------------------------------------------------------------------------------------------------------------------------------

    internal static Book Mine { get; private set; }          // null: not known yet
    internal static int Version { get; private set; }        // something of it is new
    internal static int Today { get; private set; }
    internal static string Team { get; private set; } = "";
    internal static int Left => _queue.Count;                // matches still to be read
    internal static bool On => _faults < 4 && Settings.On("KeepStatistics") && !Settings.PartOff(Part);

    // ------------------------------------------------------------------------------------------------------------------------------------------------------------------

    private sealed class Fix { public TypedValue V, Opp; public BookSeen Seen; public string Comp = ""; public bool Neutral; }
    private sealed class Row { public TypedValue V, Home, Away; public string One = "", Two = "", Comp = "", Day = ""; public bool Over, Neutral; public double H = double.NaN, A = double.NaN; }
    private sealed class Reading { public Fix F; public BookMatch M; public readonly double[] Us = None(TeamKeys.Length), Them = None(TeamKeys.Length), Set = None(SetKeys.Length); public List<PastMan> Men = new(); public readonly List<(NowSaid Said, double[] V)> Rows = new(); public List<PastPlace> Places = new(); public bool Verify; }
    private static double[] None(int n) { var v = new double[n]; Array.Fill(v, double.NaN); return v; }

    private static At _at; private static ClubAsk _a; private static float _from, _againAt; private static string _looked = "", _career = "", _created = "", _start = "", _ends = ""; private static int _gen, _short, _sure, _notes, _faults, _reads, _since, _leagueDay, _endsDay, _last;
    private static List<Row> _rows = new(); private static List<Fix> _fix = new(); private static readonly List<(BookSeen Seen, bool Verify)> _queue = new(); private static Reading _now; private static List<Book> _books; private static Task<(List<Book> Books, string Said)> _files; private static Task<string> _write; private static bool _dirty, _thinned, _told;
    private static readonly HashSet<string> Dumb = new(), Heard = new();      // what FM never answers of a past match isn't waited for with the next one
    private sealed class Post { public string Club = ""; public int From; }
    private static List<Post> _posts = new(); private static List<(Book Mine, Book Left)> _rest = new(), _sent = new();      // the jobs of who plays; what is left of a file that two careers had shared, until it is written
    private static string _days = ""; private static double _ms; private static float _began; private static int _done, _open;
    private static void Hear(string k) { Heard.Add(k); if (Dumb.Count > 0) Dumb.Remove(k); }      // it does say it: waited for again
    private static void Note(string s) { if (_notes++ < 40) Out.Line($"{Part}: {s}"); }
    private static string Folder => Path.Combine(Paths.ConfigPath, "outlier-seasons");

    internal static void NewSave()
    {
        if (_dirty) Write(); End(); _gen++; _at = At.Idle; _looked = _career = _days = _created = _start = _ends = Team = ""; _posts = new(); _rest = new(); _short = _sure = _since = _leagueDay = _endsDay = _last = Today = 0; _reads = League.Reads; _rows = new(); _fix = new(); _books = null; _files = null; Mine = null; _thinned = _told = false; Version++; _lg = null;
    }
    private static void End() { _a?.End(); _a = null; _now = null; _queue.Clear(); }

    internal static void Tick(float now)
    {
        if (_write is { IsCompleted: true }) { Note(_write.IsFaulted ? "could not be written: " + Hover.FirstLine(_write.Exception?.InnerException?.Message) : _write.Result); if (_write.IsFaulted && Mine != null) { _dirty = true; _rest.AddRange(_sent.Where(r => r.Mine == Mine)); } _sent = new(); _write = null; }
        if (!On || League.BeforeCareer || MatchMode.Live || SaveLoad.Loading) return;
        try { Step(now); } catch (Exception e) { Out.Line($"{Part}: {Hover.FirstLine(e.Message)}"); End(); _at = At.Idle; _faults++; }
    }

    private static void Drop()
    {
        if (_a == null) return; _a.End(); _a = null; _now = null; if (_at == At.Who) { _at = At.Idle; _looked = ""; }
    }

    // Continue is pressed (ContinueRun): nothing of ours is open as FM begins
    internal static void DayGoes() { if (_lg != null) { _lg.A.End(); _lg = null; } Drop(); }

    private static void Step(float now)
    {
        if (ContinueCard.Pressed) { DayGoes(); return; }
        if (_lg != null && (ProcTime.Up || Calm.Card)) { _lg.A.End(); _lg = null; }
        // a day went by or a match is over: looked at again once what is under way is done
        if (_at == At.Idle)
        {
            string look = $"{DayWatch.Date}|{MatchMode.EndedAt:0}"; if (DayWatch.Date is not { Length: > 0 }) return;
            if (look != _looked && ClubOurs.Ready(now, Part) && ClubOurs.Who(now) && ClubOurs.Team != null) { _looked = look; Who(now); return; }
            if (Mine != null && look == _looked) Season(now); return;
        }
        // FM's Continue has to wait for every question that is open: none of ours is (owner's 0.57.0 had it slower). What was under way is begun again after it
        if (ProcTime.Up || Calm.Card) { Drop(); return; }
        if (_at == At.Files) { if (_files is { IsCompleted: true }) Found(now); return; }
        if (!Calm.MayRead(Part) || !Idle.Take(now, out long until)) { _from += Beat.Delta; return; }
        long t = Stopwatch.GetTimestamp(); _a?.Pump(until);
        if (_at == At.Who && (_a.AllIn || now - _from > AskBy)) Known(now);
        else if (_at is At.Sure or At.Matches) Matches(now);
        _ms = Math.Max(_ms, (Stopwatch.GetTimestamp() - t) * 1000.0 / Stopwatch.Frequency);
    }

    // ---- who and what has been played ------------------------------------------------------------------------------------------------------------------------------

    private static void Who(float now)
    {
        End(); _at = At.Who; _from = now; _a = new ClubAsk(Part) { Stays = true }; var team = ClubOurs.Team; var (y, m, d) = TransferPlan.DateOf(DayWatch.Date); if (y == 0) { _at = At.Idle; return; } Today = BookRule.Day(new DateTime(y, m, d)); string was = Team;
        var place = _a.At = ClubAsk.PlaceOf(ClubOurs.Club, team, null, null, null, ("previousamount", TypedValue.Create(was == "" ? 70 : BookRule.Back(_last, Today))), ("futureamount", TypedValue.Create(0)));
        int gen = _gen; if (_career == "") { Once("game.DateCreated", s => _created = s); Once("game.GameStartDate", s => _start = s); }
        if (_career == "" && ClubOurs.Human != null) _a.List(ClubOurs.Human, "StaffHistory", rows => { _posts = new(); foreach (var v in rows) { var p = new Post(); _posts.Add(p); _a.Text(v, "Team.Name", s => p.Club = s); _a.Ask(v, "StartDate", x => { var (py, pm, pd) = TransferPlan.DateOf(ClubAsk.Str(x)); p.From = py > 0 ? BookRule.Day(new DateTime(py, pm, pd)) : 0; }); } }, most: 40);
        void Once(string path, Action<string> sink) => Fm.Once(path, v => { if (gen == _gen) sink(v?.AsString() ?? ""); });
        _a.Text(team, "Name", s => Team = s); _a.Ask(team, "SeasonUpdateDate", v => _ends = v.AsString() ?? "", false);
        _a.List(team, "FixtureList", rows =>
        {
            _rows = new(); foreach (var v in rows)
            {
                var r = new Row { V = v }; _rows.Add(r); _a.Text(v, "HomeTeam.Name", s => r.One = s); _a.Text(v, "AwayTeam.Name", s => r.Two = s); _a.Ask(v, "HomeTeam", x => r.Home = Fm.Rewrap(x)); _a.Ask(v, "AwayTeam", x => r.Away = Fm.Rewrap(x)); _a.Text(v, "Competition.Name", s => r.Comp = s, false);
                _a.Ask(v, "FixtureDate", x => r.Day = ClubRead.Day(ClubAsk.Str(x))); _a.Ask(v, "HasFinalResult", x => r.Over = ClubAsk.Yes(x)); _a.Num(v, "HomeScore", n => r.H = n); _a.Num(v, "AwayScore", n => r.A = n); _a.Text(v, "MatchVenueShort", x => r.Neutral = x.StartsWith("N", StringComparison.OrdinalIgnoreCase), false);
            }
        }, most: 80);
    }

    private static void Known(float now)
    {
        _fix = new(); foreach (var r in _rows)
        {
            if (!r.Over || double.IsNaN(r.H) || double.IsNaN(r.A) || r.One == "" || r.Two == "" || BreakRule.Date(r.Day) is not { } day) continue;
            bool home = false; try { home = r.Home != null ? ClubOurs.Team.Equals(r.Home) : r.One == Team; } catch { } if (!home && r.One == Team && r.Two != Team) home = true;
            var f = new Fix { V = r.V, Opp = home ? r.Away : r.Home, Comp = r.Comp, Neutral = r.Neutral, Seen = new(BookRule.Day(day), home ? r.Two : r.One, home, (int)(home ? r.H : r.A), (int)(home ? r.A : r.H)) }; if (f.Seen.Day <= Today && f.Opp != null) _fix.Add(f);
        }
        _open = Math.Max(_open, _a.Count); _fix = _fix.OrderBy(f => f.Seen.Day).ToList(); _endsDay = BreakRule.Date(_ends) is { } e ? BookRule.Ends(BookRule.Day(e), Today) : 0;
        if (!_told) { _told = true; Note($"FM lists {_rows.Count} fixtures, {_fix.Count} of them over, the first {(_fix.Count > 0 ? Today - _fix[0].Seen.Day : 0)} days back; the season turns {(_endsDay > 0 ? $"in {_endsDay - Today} days" : $"on a day FM doesn't say ({(_ends == "" ? "no answer" : "not read")})")}; the career {(_created != "" ? "has" : "doesn't have")} its moment; in {(now - _from) * 1000:0} ms{(_a.AllIn ? "" : ", not answered: " + _a.Missing)}"); }
        if (Team == "") { End(); _at = At.Idle; return; }      // asked again with the next day
        // a match FM hasn't told all of yet would look like one this save never had, and the career be taken for another way of it: asked again, a few times
        if (!_a.AllIn && _short++ < 3) { Note($"not all of the list was answered ({_a.Missing}): asked again"); End(); _at = At.Idle; _looked = ""; return; }
        if (_career == "") { _career = _created + "|" + _start; _posts.RemoveAll(p => p.Club == ""); if (_created == "") { string me = ""; try { me = ClubOurs.Human?.Get()?.ToString() ?? ""; } catch { } _career = $"{_start}|{me}"; } if (_career.Trim('|') == "") { Note("the career can't be told apart from another: nothing is kept"); _faults = 9; End(); return; } _days = _career; Note(_posts.Count > 0 ? $"{_posts.Count} jobs of yours, {_posts.Count(p => p.From > 0)} with their day" : "FM doesn't say your jobs: the career is told by the club you are at"); }
        _a?.End(); _a = null; _last = Today; if (_books != null) { Choose(now); return; }
        string days = _days, folder = Folder, sign = Sign(days); _files = Task.Run(() => Files(folder, sign, days)); _at = At.Files;
    }

    private static string Sign(string career) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(career)))[..12].ToLowerInvariant();
    private static (List<Book>, string) Files(string folder, string sign, string days)
    {
        var l = new List<Book>(); int odd = 0; long size = 0; var at = Stopwatch.StartNew(); if (!Directory.Exists(folder)) return (l, "nothing kept of this career yet");
        foreach (string f in Directory.GetFiles(folder, sign + "-*.olr")) try { var b = File.ReadAllBytes(f); size += b.Length; var k = BookFile.Read(b); if (k.Career != days && !k.Career.StartsWith(days + "|", StringComparison.Ordinal)) continue; k.File = Path.GetFileName(f); l.Add(k); } catch { odd++; }      // one that can't be read is left where it is, and never written over
        return (l, $"{l.Count} kept of careers made on this one's day, {size / 1024.0:0} KB, read in {at.ElapsedMilliseconds} ms{(odd > 0 ? $"; {odd} files could not be read and are left alone" : "")}");
    }

    private static void Found(float now) { var f = _files; _files = null; if (f.IsFaulted) { _books = new(); Note("the folder could not be read: " + Hover.FirstLine(f.Exception?.InnerException?.Message)); } else { _books = f.Result.Books; Note(f.Result.Said); }
        bool dated = _posts.Count > 0 && _posts.All(p => p.From > 0); int all = _books.Count, old = _books.Count(b => BookRule.Owner(b.Career) == ""); (_career, _books, _rest) = BookRule.Whose(_books, _days, _posts.OrderBy(p => p.From).Select(p => p.Club).ToList(), dated, Team); if (all > 0) Note($"{_books.Count} of them this career's{(_rest.Count > 0 ? $"; {_rest.Count} held another career's matches too and {(_rest.Count == 1 ? "is" : "are")} divided: {string.Join(", ", _rest.Select(b => $"{b.Mine.Matches.Count} matches are this one's, {b.Left.Matches.Count} stay in {b.Left.File}"))}" : "")}");
        Choose(now); _rest.RemoveAll(r => r.Mine != Mine); if (old > 0 && Mine.Matches.Count > 0) Write(); }

    // Whose book: the one in use as long as it agrees with what FM lists; else the best of the others, or a new way from the day they part
    private static void Choose(float now)
    {
        var fm = _fix.ConvertAll(f => f.Seen); if (Mine == null || BookRule.Parts(Mine, Team, fm, Today) > 0)
        {
            var (b, parts) = BookRule.Pick(_books, _career, Team, fm, Today, Squad.Players.Select(p => p.Name).ToHashSet()); if (b == null) Use(new Book { Career = _career }); else if (parts == 0) Use(b); else { Use(BookRule.Part(b, parts)); Note($"this save parts from what was kept {Today - parts} days back: it has its own record from there"); }
        }
        _queue.Clear(); foreach (var m in Mine.Matches.Where(m => m.Day > _sure && !m.Thin && string.Equals(m.Team, Team, StringComparison.OrdinalIgnoreCase) && fm.Any(f => BookRule.Same(m, f))).OrderByDescending(m => m.Day).Take(2)) _queue.Add((m.Seen, true));
        _at = _queue.Count > 0 ? At.Sure : At.Matches; if (_at == At.Matches) Rest(); _began = now; _done = 0; _a?.End(); _a = null;
    }
    private static void Use(Book b) { Mine = b; Version++; if (!_books.Contains(b)) _books.Add(b); }
    private static void Rest()
    {
        var fm = _fix.ConvertAll(f => f.Seen); _queue.Clear(); foreach (var f in BookRule.Missing(Mine, Team, fm)) _queue.Add((f, false)); if (!_thinned) { _thinned = true; foreach (var f in BookRule.Thin(Mine, Team, fm, 8)) _queue.Add((f, false)); } _at = At.Matches;
    }

    // ---- a match ------------------------------------------------------------------------------------------------------------------------------------------------------

    private static void Matches(float now)
    {
        if (_now == null)
        {
            if (_queue.Count == 0) { Ended(now); return; } var (seen, verify) = _queue[0]; var f = _fix.Find(x => x.Seen == seen); if (f == null) { _queue.RemoveAt(0); return; } Start(f, verify); _from = now; return;
        }
        bool all = _a.AllIn; if (!all && now - _from < MatchBy) return;
        if (!all) foreach (string k in TeamKeys.Select(k => "t:" + k).Concat(ManKeys.Select(k => "m:" + k)).Append("places").Append("men")) if (!Heard.Contains(k) && Heard.Count > 10 && (k[0] != 'm' || k == "men" || _now.Men.Count > 0)) Dumb.Add(k);      // a friendly without players says nothing of what FM knows of players
        var r = _now; _open = Math.Max(_open, _a.Count); var m = Made(r); _a.End(); _a = null; _now = null; _queue.RemoveAt(0); _done++;
        if (r.Verify) { Sure(m, now); return; }
        Mine.Put(m); _dirty = true; Version++; _sure = Math.Max(_sure, m.Day); if (++_since >= Every) Write();
        if (_queue.Count == 0) Ended(now);
    }

    private static void Ended(float now)
    {
        if (_at == At.Sure) { Rest(); return; } _at = At.Idle; if (_fix.Count > 0) _sure = Math.Max(_sure, _fix[^1].Seen.Day); if (_done > 0) Note($"{_done} matches read in {now - _began:0.0} s, longest step {_ms:0.0} ms, {_open} questions open at most and none now; {Mine.Matches.Count} kept, {Mine.Matches.Count(m => m.Thin)} of them with little more than the result{(Dumb.Count > 0 ? "; FM never says " + string.Join(", ", Dumb.Take(12)) : "")}"); if (_dirty) Write();
    }

    // The newest match of the book, asked of FM once more: the same score with other figures is another match
    private static void Sure(BookMatch m, float now)
    {
        var was = Mine.Matches.Find(q => BookRule.Same(q, m.Seen)); double[] In(double[] v) => Mine.TeamKeys.Select(k => Array.IndexOf(TeamKeys, k) is >= 0 and var i && i < v.Length ? v[i] : double.NaN).ToArray();
        if (was == null || !BookRule.Replayed(was, In(m.Us), In(m.Them))) { _sure = Math.Max(_sure, m.Day); Rest(); return; }
        // another way that has just this match?
        var fm = _fix.ConvertAll(f => f.Seen); var other = _books.Find(b => b != Mine && BookRule.Parts(b, Team, fm, Today) == 0 && b.Matches.Find(q => BookRule.Same(q, m.Seen)) is { } q && !BookRule.Replayed(q, b.TeamKeys.Select(k => Array.IndexOf(TeamKeys, k) is >= 0 and var i ? m.Us[i] : double.NaN).ToArray(), b.TeamKeys.Select(k => Array.IndexOf(TeamKeys, k) is >= 0 and var i ? m.Them[i] : double.NaN).ToArray()));
        if (other != null) { Use(other); _sure = m.Day; Rest(); return; }
        // a second one that differs too is further back: the copy is cut there
        Use(BookRule.Part(Mine, m.Day)); _dirty = true; Note("a match was played again since it was kept: this save has its own record from there"); if (_queue.Count == 0) Rest();
    }

    private static void Start(Fix f, bool verify)
    {
        var r = _now = new Reading { F = f, Verify = verify }; var a = _a = new ClubAsk(Part) { Stays = true }; var team = ClubOurs.Team; var home = TypedValue.Create(f.Seen.Home); var v = f.V;
        ClubAsk.Place Side(TypedValue whose, TypedValue other, bool at) => ClubAsk.PlaceOf(null, whose, null, null, null, ("ishometeam", TypedValue.Create(at)), ("oppoteam", other), ("fixture", v));
        var us = Side(team, f.Opp, f.Seen.Home); var them = Side(f.Opp, team, !f.Seen.Home);
        for (int i = 0; i < TeamKeys.Length; i++) { int k = i; bool counts = !Dumb.Contains("t:" + TeamKeys[k]); a.Num(v, "Stats." + TeamKeys[k], n => { r.Us[k] = n; Hear("t:" + TeamKeys[k]); }, counts, us); a.Num(v, "Stats." + TeamKeys[k], n => r.Them[k] = n, counts, them); }
        if (verify) return;
        r.M = new BookMatch { Day = f.Seen.Day, Team = Team, Opp = f.Seen.Opp, Comp = f.Comp, Home = f.Seen.Home, Neutral = f.Neutral, For = f.Seen.For, Against = f.Seen.Against };
        a.Num(v, f.Seen.Home ? "AwayLeaguePosition" : "HomeLeaguePosition", n => r.M.Place = n is > 0 and < 40 ? (int)n : 0, false, us);
        a.List(v, "PlayerMatchStats", rows =>
        {
            Hear("men"); if (rows.Count == 0 && r.Men.Count > 0) return; r.Men = new(); r.Rows.Clear(); foreach (var row in rows)
            {
                var p = new PastMan(); var s = p.S; var fig = None(ManKeys.Length); r.Men.Add(p); r.Rows.Add((s, fig)); a.Ask(row, "Player", x => s.Rec = ClubAsk.Record(x).No, false); a.Text(row, "Player.Name", x => s.P.Name = x); a.Num(row, "SquadNumber", n => s.No = (int)n); a.Ask(row, "Position", x => s.Pos = Mask(x), false);
                a.Num(row, "IncidentType", n => p.What = n, false); a.Num(row, "MatchTime", n => p.At = n, false);
                for (int i = 0; i < ManKeys.Length; i++) { int k = i; a.Num(row, ManKeys[k], n => { fig[k] = ManKeys[k] == "TotalRating" ? NowRule.Mark(n) : n; Hear("m:" + ManKeys[k]); }, !Dumb.Contains("m:" + ManKeys[k])); }
            }
        }, !Dumb.Contains("men"), us, 30);
        a.List(v, "PastMatchPlayerTacticData", rows =>
        {
            Hear("places"); if (rows.Count == 0 && r.Places.Count > 0) return; r.Places = new(); foreach (var row in rows) { var p = new PastPlace(); r.Places.Add(p); a.Num(row, "SquadNumber", n => p.No = (int)n); a.Ask(row, "Position", x => p.Pos = Mask(x)); a.Num(row, "PositionRole", n => p.Role = n, false); a.Num(row, "MatchRating", n => p.Mark = n, false); }
        }, !Dumb.Contains("places"), ClubAsk.PlaceOf(null, team, null, true, null, ("ishometeam", home), ("fixture", v)), 30);
        // what the tactic says now is what it was in a match of today or yesterday, and in no other
        if (Today - f.Seen.Day > 1 || _fix.Count == 0 || _fix[^1] != f) return; var tac = ClubAsk.PlaceOf(ClubOurs.Club, team, null, true, null, ("boolean", TypedValue.Create(true)), ("teamrequestingreport", team));
        a.Text(team, "Tactic.Name", s => r.M.Tactic = s, false, tac); for (int i = 0; i < SetKeys.Length; i++) { int k = i; a.Num(team, "Tactic." + SetKeys[k], n => r.Set[k] = n, false, tac); }
    }
    private static int Mask(TypedValue v) { double n = ClubAsk.Number(v); return double.IsNaN(n) ? Spots.Mask(ClubAsk.Str(v)) : (int)n; }

    private static BookMatch Made(Reading r)
    {
        if (r.Verify) { Blank(r.Us); Blank(r.Them); } if (r.Verify) return new BookMatch { Day = r.F.Seen.Day, Team = Team, Opp = r.F.Seen.Opp, Home = r.F.Seen.Home, For = r.F.Seen.For, Against = r.F.Seen.Against, Us = r.Us, Them = r.Them };
        // an old match FM only knows the result of has noughts all over: that is nothing said, not a match without a pass
        void Blank(double[] v) { if (!v.Any(x => x > 0)) Array.Fill(v, double.NaN); }
        var m = r.M; Blank(r.Us); Blank(r.Them); m.Us = Book.Row(Mine.TeamKeys, TeamKeys, r.Us); m.Them = Book.Row(Mine.TeamKeys, TeamKeys, r.Them); if (r.Set.Any(x => !double.IsNaN(x))) m.Set = Book.Row(Mine.SetKeys, SetKeys, r.Set);
        int km = Array.IndexOf(ManKeys, "DistanceRan"), of = Array.IndexOf(ManKeys, "PassAttempts"), mark = Array.IndexOf(ManKeys, "TotalRating");
        foreach (var (s, v) in r.Rows) { s.V[NowRule.Km] = v[km]; s.V[NowRule.PassOf] = v[of]; s.Total = v[mark]; } var (began, unsaid) = PastRule.Sort(r.Men, r.Places); double whole = BookRule.Whole(r.Men.SelectMany(p => new[] { p.S.On, p.S.Off }));
        foreach (var (s, v) in r.Rows)
        {
            bool first = began.Contains(s.No); double mins = BookRule.Mins(first, unsaid.Contains(s.No), s.On, s.Off, whole); if (s.P.Name == "" || mins == 0) continue; var place = first ? r.Places.Find(p => p.No == s.No) : null;
            m.Men.Add(new BookMan { Rec = s.Rec, Name = s.P.Name, Pos = s.Pos, Role = place is { Role: > 0 } ? (long)place.Role : 0, Began = first, Mins = mins, V = Book.Row(Mine.ManKeys, ManKeys, v) });
        }
        if (r.Places.Count >= 10) m.Shape = NowRule.Shape(r.Places.Where(p => began.Contains(p.No) || began.Count < 11).Select(p => p.Pos)); return m;
    }

    // ---- the league -----------------------------------------------------------------------------------------------------------------------------------------------------

    private sealed class Taking { public BookLeague L; public List<League.Known> Men; public int Next; public ClubAsk A; public List<(TypedValue Team, IReadOnlyDictionary<string, double> V)> Clubs; public string[] Names; public float From; }
    private static Taking _lg; private static int[] _map; private static float _waitClubs = -1f;

    private static void Season(float now)
    {
        if (_lg != null) { Taken(now); return; }
        if (League.Reads != _reads && League.Ready) { _reads = League.Reads; _leagueDay = Today; _waitClubs = now; }
        int read = Mine.Leagues.Count > 0 ? Mine.Leagues[^1].Day : 0, left = _endsDay > 0 ? _endsDay - Today : -1; if (read > Today) return;      // the book has been further than this save
        bool other = Mine.Leagues.Count > 0 && League.Competition != "" && !string.Equals(Mine.Leagues[^1].Comp, League.Competition, StringComparison.OrdinalIgnoreCase);
        if (!League.Ready || League.Competition == "" || Today == read && !other) return;
        // the reading there is, is of another day, or is in the book: a new one only where the book needs it, and not twice within five minutes (one as the season ends)
        if (_leagueDay <= read && !other || Today - _leagueDay > (left is >= 0 and <= 10 ? 1 : 6))
        {
            bool end = left is >= 0 and <= 10; if ((other || BookRule.Due(Today, read, left)) && now - _againAt > (end ? 60f : 300f)) { _againAt = now; League.Again(); } return;
        }
        var clubs = ClubScale.Clubs(); if (clubs == null && now - _waitClubs < 90f) return;
        if (!Calm.MayRead(Part) || !Idle.Take(now, out _)) return;
        var t = _lg = new Taking { L = new BookLeague { Day = _leagueDay, Ends = _endsDay, Comp = League.Competition }, Men = League.ByTeam.Values.SelectMany(l => l).ToList(), Clubs = clubs ?? new(), Names = new string[clubs?.Count ?? 0], A = new ClubAsk(Part), From = now };
        for (int i = 0; i < t.Clubs.Count; i++) { int k = i; t.A.Text(t.Clubs[i].Team, "Name", s => t.Names[k] = s); }
        var names = ScoreRule.Raws.Select(r => r.Key).Concat(new[] { "pos", "min", "rating" }).ToArray(); foreach (string n in names) if (!Mine.LeagueKeys.Contains(n)) Mine.LeagueKeys.Add(n); _map = names.Select(n => Mine.LeagueKeys.IndexOf(n)).ToArray();
    }

    private static void Taken(float now)
    {
        var t = _lg; if (!Calm.MayRead(Part) || !Idle.Take(now, out long until)) { t.From += Beat.Delta; return; } t.A.Pump(until); if (!t.A.AllIn && now - t.From < 4f) return;
        if (t.L.Clubs.Count == 0) for (int i = 0; i < t.Clubs.Count; i++) if (!string.IsNullOrEmpty(t.Names[i])) t.L.Clubs.Add(new BookClub { Name = t.Names[i], V = new(t.Clubs[i].V) });
        // FM's number of each is asked of the value itself: a few hundred small steps, over several frames
        while (t.Next < t.Men.Count && Stopwatch.GetTimestamp() < until)
        {
            var p = t.Men[t.Next++]; int club = t.L.Clubs.FindIndex(c => string.Equals(c.Name, p.Team, StringComparison.OrdinalIgnoreCase)); if (club < 0 && !string.IsNullOrEmpty(p.Team)) { club = t.L.Clubs.Count; t.L.Clubs.Add(new BookClub { Name = p.Team }); }
            var v = None(Mine.LeagueKeys.Count); for (int i = 0; i < _map.Length && i < p.Values.Length; i++) if (float.IsFinite(p.Values[i])) v[_map[i]] = Math.Round(p.Values[i], 3);
            t.L.Men.Add(new BookPlayer { Rec = p.Src == null ? -1 : ClubAsk.Record(p.Src).No, Club = club, Name = p.Name, V = v });
        }
        if (t.Next < t.Men.Count) return; t.A.End(); _lg = null; Shares(t.L, Mine.Leagues.Count > 0 ? Mine.Leagues[^1] : null); if (!BookRule.Take(Mine, t.L)) { Note("a reading of the league was not taken: the record has been further"); _againAt = now; _leagueDay = 0; return; }
        Version++; _dirty = true; Note($"the league as it stands: {t.L.Clubs.Count(c => c.V.Count > 0)} clubs, {t.L.Men.Count} players; {Mine.Leagues.Count} seasons kept"); Write();
    }

    // The share of the ball is no figure of FM's graphs: from Competition Analytics' reading, or the one before of the same season, if that isn't six weeks old
    private static bool Shares(BookLeague l, BookLeague was)
    {
        if (l.Clubs.Exists(c => c.V.ContainsKey("possession"))) return false; var all = CompStats.Shares(); bool any = false;
        foreach (var c in l.Clubs) if (all != null && all.TryGetValue(c.Name, out double v) || all == null && was != null && was.Comp == l.Comp && was.Ends == l.Ends && l.Day - was.Day < 42 && was.Clubs.Find(q => q.Name == c.Name) is { } q && q.V.TryGetValue("possession", out v)) { c.V = new(c.V) { ["possession"] = v }; any = true; } return any;      // a new one: the old may just be being written
    }
    // A page that is looked at: what has been read since (no question of its own)
    internal static void Late() { if (Mine is { Leagues.Count: > 0 } && Mine.Leagues[^1] is { } l && Today - l.Day < 8 && Shares(l, null)) { Version++; _dirty = true; } }

    // ---- the file ------------------------------------------------------------------------------------------------------------------------------------------------------

    private static void Write()
    {
        _since = 0; if (Mine == null || _write is { IsCompleted: false }) { _dirty = Mine != null; return; } _dirty = false; Mine.Written = DateTime.UtcNow.Ticks;
        string folder = Folder, sign = Sign(_days); if (Mine.File == "") { int n = 1; while (File.Exists(Path.Combine(folder, $"{sign}-{n}.olr")) || _books?.Exists(b => b.File == $"{sign}-{n}.olr") == true) n++; Mine.File = $"{sign}-{n}.olr"; }
        var gone = _books == null ? new List<Book>() : BookRule.Spare(_books.Where(b => b.File != ""), Mine, MostBooks); foreach (var b in gone) _books.Remove(b); var old = gone.ConvertAll(b => b.File); var copy = Mine.Copy(); var rest = _sent = _rest; _rest = new();
        _write = Task.Run(() =>
        {
            var at = Stopwatch.StartNew(); var bytes = BookFile.Write(copy); Directory.CreateDirectory(folder); string to = Path.Combine(folder, copy.File);
            using (var f = new FileStream(to + ".new", FileMode.Create, FileAccess.Write)) { f.Write(bytes, 0, bytes.Length); f.Flush(true); } File.Move(to + ".new", to, true);
            // the one two careers had shared: as it was, under another name, then without what has just been written for this one
            foreach (var (_, r) in rest) { string at2 = Path.Combine(folder, r.File); if (!File.Exists(at2 + ".shared")) File.Copy(at2, at2 + ".shared"); File.WriteAllBytes(at2 + ".new", BookFile.Write(r)); File.Move(at2 + ".new", at2, true); }
            foreach (string o in old) File.Delete(Path.Combine(folder, o));
            return $"written: {copy.Matches.Count} matches, {copy.Leagues.Count} seasons, {bytes.Length / 1024.0:0} KB in {at.ElapsedMilliseconds} ms{(old.Count > 0 ? $"; {old.Count} of the shortest other ways dropped" : "")}";
        });
    }
}
