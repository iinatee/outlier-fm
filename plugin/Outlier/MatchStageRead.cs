using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using SI.Bindable;
using SI.Core;

namespace Outlier;

// What the match page and a player's card say besides the match itself (MatchStage.cs), asked of FM: both clubs' form, place and home colours, how the
// last ones between them ended, what each man on the pitch has done this season; and, while a card is open, the rest of that man's season: the pizza of
// the pop-up outside a match (League.cs), his figures and his last five. All of it was so before the match began and is asked once.
// Log: "matchstage:".
internal sealed class StageRead
{
    private const string Part = "matchstage";
    internal readonly StageFacts F; internal int Version;                      // Version: one more with everything new
    private readonly MatchNow.Match _m; private readonly ClubAsk _a = new(Part) { Stays = true }, _men = new(Part);
    private readonly List<Game>[] _games = { new(), new() }; private readonly List<Game> _met = new(); private readonly Dictionary<string, Man> _said = new();
    private TypedValue _comp; private float _from = -1; private bool _sides; private int _heard, _heardMen; private static int _notes;
    private static void Note(string s) { if (_notes++ < 30) Out.Line($"{Part}: {s}"); }
    // a player asked for with nothing beside him, as the squad and the leagues are read (ClubPage.Average)
    private static readonly ClubAsk.Place Alone = new();

    private sealed class Man { public double Goals = double.NaN, Assists = double.NaN, All = double.NaN, Chosen = double.NaN; public readonly double[] Year = Enumerable.Repeat(double.NaN, 6).ToArray(); }

    internal StageRead(MatchNow.Match m) { _m = m; F = new StageFacts { Now = m.F }; }
    internal void End() { _a.End(); _men.End(); Shut(); }

    private static TypedValue V(bool b) => TypedValue.Create(b);
    private static TypedValue V(int n) => TypedValue.Create(n);

    // Both teams are known. True: something new has come for the page
    internal bool Tick(float now, long until)
    {
        if (_from < 0) { _from = now; _a.At = _m.At; Hues(); _a.Named(_m.V, "Competition", F.League, 2, true, null, v => _comp ??= v); }
        if (!_sides && !_m.Past && (_comp != null || now - _from > 1.5f)) { _sides = true; Sides(); }
        _a.Pump(until); if (_a.Empty) _men.Pump(until);
        foreach (bool home in new[] { true, false }) foreach (var m in F.Now.Of(home).Men) { Season(m); if (_said.TryGetValue(m.Id, out var y)) Array.Copy(y.Year, m.Year, m.Year.Length); }
        bool more = Opened(now, until);
        if (more) Version++;
        if (_a.Version == _heard && _men.Version == _heardMen) return false;
        _heard = _a.Version; _heardMen = _men.Version; Told(); Version++; return true;
    }

    // Both clubs' colours before anything else: with the rest they were asked once the competition had been told, and the headings of the page got theirs one after another (owner
    // 26 Dec 2026, of 0.36: "Should load instantly"). Asked of the match, as the pages before it do; and a club seen before has them from the first frame
    private static readonly Dictionary<string, (uint? One, uint? Two)> _hues = new(); internal bool Hued;        // Hued: one of them is new, all of the page has it at once
    private void Hues()
    {
        foreach (bool home in new[] { true, false })
        {
            string side = home ? "HomeTeam" : "AwayTeam", name = F.Now.Of(home).Team.Name; if (name != "" && _hues.TryGetValue(name, out var had)) { var s = F.Side(home); s.Team = F.Now.Of(home).Team; (s.One, s.Two) = had; Hued = true; }
            _a.Ask(_m.V, side + ".KitHome.BackgroundColour", v => Hue(home, true, ClubAsk.Colour(v)), false); _a.Ask(_m.V, side + ".KitHome.ForegroundColour", v => Hue(home, false, ClubAsk.Colour(v)), false);
        }
    }
    private void Hue(bool home, bool first, uint? c)
    {
        if (c == null) return; var s = F.Side(home); if ((first ? s.One : s.Two) == c) return; if (first) s.One = c; else s.Two = c; Hued = true; string name = F.Now.Of(home).Team.Name; if (name == "") return; if (_hues.Count > 200) _hues.Clear(); _hues[name] = (s.One, s.Two);
    }

    private void Sides()
    {
        bool oursHome = F.Now.OursHome; var ours = _m.Of(oursHome).Team;
        foreach (bool home in new[] { true, false })
        {
            var t = _m.Of(home).Team; var side = F.Side(home); var other = _m.Of(!home).Team; var games = _games[home ? 0 : 1]; side.Team = F.Now.Of(home).Team; bool mine = home == oursHome;
            // the names FM's own page before a match gives (MatchDay.Teams)
            var at = ClubAsk.PlaceOf(null, t, null, true, null, ("ishometeam", V(home)), ("showingsubs", V(false)), ("oppoteam", other), ("competition", _comp), ("teamrequestingreport", ours), ("match", _m.V), ("previousamount", V(6)), ("futureamount", V(0)));
            _a.Text(t, "LeaguePositionString", x => side.Place = x, true, at);
            _a.Ask(t, "KitHome.BackgroundColour", v => Hue(home, true, ClubAsk.Colour(v)), true, at); _a.Ask(t, "KitHome.ForegroundColour", v => Hue(home, false, ClubAsk.Colour(v)), true, at);
            _a.List(t, "FixtureList", rows => { games.Clear(); foreach (var row in rows) games.Add(mine ? HomeSite.Row(_a, row) : HomeSite.Result(_a, row, at)); }, true, at, 10);
            if (!mine) _a.List(t, "PreviousMeetings.PreviousMeetingsTeamFixtureList", rows => { _met.Clear(); foreach (var row in rows) _met.Add(HomeSite.Row(_a, row)); }, true, at, 12);
        }
    }

    // What a man on the pitch has done so far this season, once
    private void Season(NowMan m)
    {
        if (m.Who is not TypedValue who || _said.ContainsKey(m.Id)) return;
        var q = _said[m.Id] = new Man();
        _men.Num(who, "SeasonStatsCombinedRow.Goals", n => q.Goals = q.Year[1] = n, false, Alone); _men.Num(who, "SeasonStatsCombinedRow.Assists", n => q.Assists = q.Year[2] = n, false, Alone);
        _men.Num(who, "SeasonStatsCombinedRow.StartingAppearances", n => q.Year[0] = n, false, Alone); _men.Num(who, "SeasonStatsCombinedRow.SubAppearances", n => q.Year[5] = n, false, Alone); _men.Num(who, "SeasonStatsCombinedRow.PlayerOfTheMatchAwards", n => q.Year[3] = n, false, Alone);
        _men.Num(who, "SeasonStatsCombinedRow.AverageRating", n => q.All = q.Year[4] = NowRule.Mark(n), false, Alone); _men.Num(who, "SeasonStatsSelectedCompetitionsData.AverageRating", n => q.Chosen = NowRule.Mark(n), false, Alone);
    }

    // Both his roles, as FM's menu of him says them
    internal void Plays(NowMan m, string with, string without)
    {
        string says = MatchDayPlan.Joined(with, without == with ? "" : without); var k = Of(m); if (says == "" || k.Roles == says) return; k.Roles = says; Version++;
    }

    // What FM's menu of him offers, for the lists on his card. Nothing: the buttons open FM's own
    internal void Offers(NowMan m, Dictionary<string, List<(string Name, string Do)>> lists)
    {
        var k = Of(m); if (k.Listed && k.Lists.Count == lists.Count && lists.All(q => k.Lists.TryGetValue(q.Key, out var was) && was.SequenceEqual(q.Value))) return;
        k.Listed = true; k.Lists.Clear(); foreach (var (key, l) in lists) k.Lists[key] = l; Version++;
    }

    private bool _toldGames;
    private void Told()
    {
        foreach (bool home in new[] { true, false })
        {
            string name = F.Side(home).Team.Name; if (name == "") continue;
            foreach (var g in _games[home ? 0 : 1]) g.Side(s => s == name);
            F.Side(home).Form = Form(_games[home ? 0 : 1].Where(g => g.Opp.Is));
        }
        string us = F.Side(F.Now.OursHome).Team.Name;
        if (us != "")
        {
            foreach (var g in _met) g.Side(s => s == us);
            F.Meetings.Clear(); F.Meetings.AddRange(_met.Where(g => g.Over && g.Result != 2 && g.Opp.Is).OrderByDescending(g => ClubRead.DayNumber(g.Day)).Take(5));
        }
        foreach (var (id, q) in _said) F.Season[id] = (Did(q.Goals, q.Assists), double.IsNaN(q.All) ? q.Chosen : q.All);
        if (!_toldGames && _a.AllIn && _men.Empty) { _toldGames = true; Note($"known before the match: form of {F.Home.Form.Count} and {F.Away.Form.Count} games, places \"{F.Home.Place}\" and \"{F.Away.Place}\", {F.Meetings.Count} meetings, the season of {F.Season.Values.Count(s => s.Rating > 0)} men, {F.Season.Values.Count(s => s.Said != "")} with goals or assists"); }
    }
    private static List<int> Form(IEnumerable<Game> games) => games.Where(g => g.Over && g.Result != 2).OrderBy(g => ClubRead.DayNumber(g.Day)).Select(g => g.Result).TakeLast(5).ToList();

    // "5 goals", "3 assists": what there is more of. "": neither
    internal static string Did(double goals, double assists)
    {
        double g = goals > 0 ? goals : 0, a = assists > 0 ? assists : 0; if (g + a < 1) return "";
        return g >= a ? $"{g:0} {(g < 2 ? "goal" : "goals")}" : $"{a:0} {(a < 2 ? "assist" : "assists")}";
    }

    // ---- the card that is open ------------------------------------------------------------------------------------------------------------------------------------

    private sealed class One
    {
        public NowMan M; public readonly StageMan K = new(); public ClubAsk A; public float[] V; public OtherLeagues.Whose Whose; public float From; public int Asked, Got, Heard = -1, GotIn; public float GotAt; public bool Built, Waits;
        public double Starts = double.NaN, Subs = double.NaN, Goals = double.NaN, Assists = double.NaN, Best = double.NaN, Mark = double.NaN; public readonly List<(Game G, double Mark)> Last = new();
        public readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> Handles = new();
    }
    private One _one; private readonly Dictionary<string, One> _had = new();   // read once in a match

    // Whose card is open; null: none
    internal StageMan Of(NowMan m)
    {
        if (m == null) { _one = null; return null; }
        if (_one?.M == m) return _one.K;
        if (_had.TryGetValue(m.Id, out _one)) return _one.K;
        _one = new One { M = m, From = UnityEngine.Time.realtimeSinceStartup, A = new ClubAsk(Part) { At = Alone } }; if (m.Who is TypedValue) Begin(_one); return _one.K;
    }
    private void Begin(One o)
    {
        _had[o.M.Id] = o; var who = (TypedValue)o.M.Who; var a = o.A; const string row = "SeasonStatsCombinedRow.";
        a.Num(who, row + "StartingAppearances", n => o.Starts = n); a.Num(who, row + "SubAppearances", n => o.Subs = n); a.Num(who, row + "Goals", n => o.Goals = n); a.Num(who, row + "Assists", n => o.Assists = n);
        a.Num(who, row + "PlayerOfTheMatchAwards", n => o.Best = n); a.Num(who, row + "AverageRating", n => o.Mark = NowRule.Mark(n));
        a.List(who, "LastFiveMatchesForm.LastFiveMatchesList", rows =>
        {
            o.Last.Clear();
            for (int i = 0; i < rows.Count; i++)
            {
                int k = i; o.Last.Add((null, double.NaN)); a.Num(rows[k], "MatchRating", n => o.Last[k] = (o.Last[k].G, NowRule.Mark(n)));
                a.Ask(rows[k], "Fixture", v => { if (v.Get() != null && o.Last[k].G == null) o.Last[k] = (HomeSite.Result(a, Fm.Rewrap(v), Alone), o.Last[k].Mark); });
            }
        }, most: 5);
        // a match that began right after a save was loaded: the league is read now (Probe), and his season follows it
        if (!League.Ready) { o.Waits = o.K.Awaits = true; Note($"number {o.M.No}: the league isn't read yet, his season waits for it ({League.State})"); return; }
        Year(o);
    }
    private void Year(One o)
    {
        var who = (TypedValue)o.M.Who; o.Waits = o.K.Awaits = false; o.From = o.GotAt = UnityEngine.Time.realtimeSinceStartup;
        var vals = o.V = new float[League.Fields.Length]; Array.Fill(vals, float.NaN); o.Whose = OtherLeagues.Ask(who, o.Handles);
        League.Asks(vals, (i, what) =>
        {
            o.Asked++;
            try { o.Handles.Add(Fm.Request(who, what, v => { if (!float.IsNaN(vals[i])) return; o.Got++; o.GotAt = UnityEngine.Time.realtimeSinceStartup; o.GotIn = Beat.Count; vals[i] = (float)(Fm.Num(v) ?? double.NaN); if (float.IsNaN(vals[i])) vals[i] = float.NegativeInfinity; })); } catch { o.Got++; }
        });
    }

    private const float LeagueWait = 90f;                                       // it takes 4 to 14 s, more while highlights are on
    private bool Opened(float now, long until)
    {
        if (_one is not { } o) return false;
        if (o.V == null && !o.Built && !o.Waits) { if (o.M.Who is TypedValue) { Begin(o); return true; } if (now - o.From > 3) { o.Built = true; o.K.Settled = true; Note($"FM doesn't say who number {o.M.No} is"); return true; } return false; }
        o.A.Pump(until); bool other = false;
        if (o.A.Version != o.Heard) { o.Heard = o.A.Version; Facts(o); other = true; }
        if (o.Waits) { if (League.Ready) { Year(o); return true; } if (now - o.From < LeagueWait) return other; o.Waits = o.K.Awaits = false; o.Built = true; Note("no league to compare a season in"); _had.Remove(o.M.Id); }
        if (o.Built) { if (!o.K.Settled) { o.K.Settled = true; other = true; } return other; }
        // some figures FM never answers (6 of 45 for most): where he plays and for how long is known, and nothing more has come for a while (nor for some frames: one long one is no silence). To 0.52 that took 1.5 seconds each time
        bool rest = o.Got >= o.Asked * 3 / 4 && now - o.GotAt > 0.3f && Beat.Count > o.GotIn + 10 && !float.IsNaN(o.V[^1]) && !float.IsNaN(o.V[^2]);
        if (o.Got < o.Asked && !ScoreRule.Had(o.V) && !rest && now - o.From < 1.5f) return other;
        var t = Hover.Template(o.V); var pool = OtherLeagues.For(o.Whose, t); if (pool == null && now - o.From < 2.5f) return other;
        o.Built = o.K.Settled = true; Fm.Release(o.Handles); Pizza(o.K, o.V, t, pool ?? League.Home);
        Note($"the season of number {o.M.No}: {o.K.Season.Count} measures, {o.Got} of {o.Asked} answers in {(now - o.From) * 1000:0} ms, {o.K.Facts.Count} figures, {o.K.Last.Count} matches"); return true;
    }

    // as the player's instructions draw it (InstructionData.Build)
    private static void Pizza(StageMan k, float[] raw, League.Template t, PeerPool pool)
    {
        k.Season.Clear(); k.Among.Clear(); if (t == null) return; k.Suits = t.Mask; k.Best = Guards.Group(t.Short, 1);
        var v = League.Trusted(raw); var w = League.View(t); int n = League.Measures.Length;
        for (int i = 0; i < n; i++)
        {
            if (w.W[i] == 0) continue; string name = League.Measures[i].Label; bool rate = name.EndsWith("%", StringComparison.Ordinal);
            string what = name + (rate || name == "Clean sheets" ? "" : " / 90"); string Said(float x) => Hover.Num(x) + (rate && !float.IsNaN(x) && !float.IsInfinity(x) ? "%" : "");
            k.Season.Add((what, Said(v[i]), League.Pct(t, i, v[i], pool) ?? 0));
            if (Guards.Among(League.Spread(t, i, pool), v[i], League.Measures[i].LowerIsBetter) is { } s) k.Among[what] = (Said((float)s.All.Mid), Said((float)s.All.Mean), s.Part, s.Rank, s.Of);
        }
        var score = v[n + 1] >= League.MinMinutes ? League.Score(t, v, w, pool) : null; k.Score = score?.score ?? 0;
        k.Against = "Against " + Guards.PeerPhrase(League.Peers(t, pool), t.Short, pool.League, pool.Ours, League.MinMinutes) + (score != null ? $", data score {k.Score}" : "");
    }

    private void Facts(One o)
    {
        string club = F.Now.Of(o.M.Home).Team.Name;
        var l = o.K.Facts; l.Clear(); void Add(string what, double n) { if (!double.IsNaN(n)) l.Add((what, n.ToString("0", Sheet.Inv))); }
        if (!double.IsNaN(o.Starts)) l.Add(("Matches", o.Starts.ToString("0", Sheet.Inv) + (o.Subs > 0 ? $" ({o.Subs:0})" : "")));
        Add("Goals", o.Goals); Add("Assists", o.Assists); Add("Player of the match", o.Best); if (o.Mark > 0) l.Add(("Average rating", o.Mark.ToString("0.00", Sheet.Inv)));
        o.K.Last.Clear(); var with = o.Last.Where(q => q.Mark > 0).ToList();
        // the latest first, once FM has said when each was
        foreach (var (g, mark) in with.All(q => q.G is { Day: not "" }) ? with.OrderByDescending(q => ClubRead.DayNumber(q.G.Day)).ToList() : with)
        {
            string opp = "", score = "";
            if (g is { One.Is: true, Two.Is: true }) { bool one = g.One.Name == club, two = g.Two.Name == club; opp = two ? g.One.Name : one ? g.Two.Name : $"{g.One.Name} v {g.Two.Name}"; if (!double.IsNaN(g.OneN) && !double.IsNaN(g.TwoN)) score = two ? $"{g.TwoN:0} - {g.OneN:0}" : $"{g.OneN:0} - {g.TwoN:0}"; }
            o.K.Last.Add((opp, score, mark));
        }
    }

    internal void Shut() { foreach (var o in _had.Values) { o.A.End(); Fm.Release(o.Handles); } _had.Clear(); _one = null; }
}
