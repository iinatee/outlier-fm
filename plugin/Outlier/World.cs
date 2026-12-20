using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using SI.Core;

namespace Outlier;

// Every league in the database (Nathan 14 Dec 00:24: "compare against every league in the database,
// with weighting based on the league reputation"; 00:27: "it's all loaded for recruitment screens").
// After the home league read, every active league's players are read in the background (minutes and
// position first; the other figures only for players with 300+ minutes), a few milliseconds per frame.
// Percentiles then come from all of them, each player weighted by their league's reputation relative to
// the strongest league ((rep / top)^2, at least 0.03): a winger in a top league counts far more than one
// in a minor league. Until it is done, the home league is used as before. Logged as "world: ...".
internal static class World
{
    private sealed class Div { public TypedValue V; public string Name = "", ScopeText = ""; public float Rep = float.NaN, ScopePct = float.NaN; public float W = 1f; public int Teams, Asked, WithMin, Answered; public bool Dropped; public readonly List<float> TeamReps = new(); }

    private static readonly List<Div> Divs = new();
    private static readonly List<(TypedValue P, Div D)> Todo = new();
    private static readonly List<(float[] Row, Div D)> Rows = new();
    private static readonly List<(SI.Bindable.Bindings.Key, SI.Bindable.Bindings.ValueChangedCallback)> Handles = new();
    private static readonly Stopwatch Sw = new(), Frame = new();
    private enum Stage { Idle, Lists, Pool, Teams, Players, Done, Failed }
    private static Stage _stage = Stage.Idle;
    private static float _next, _stageAt;
    private static int _cursor, _issued, _answered, _teamsPending, _notes;
    private static void Note(string s) { if (_notes++ < 60) Out.Line("world: " + s); }

    // Per template, per measure: values sorted with their cumulative weights.
    private sealed class WDist { public float[] V; public double[] Cum; public double Total; }
    private static readonly Dictionary<League.Template, WDist[]> Dist = new();
    private static readonly Dictionary<League.Template, int> PeerCount = new();
    // Off for v1.0 (Nathan 14 Dec 18:02: keep percentiles league-specific; wider scope later, D02).
    public const bool Enabled = false;
    public static bool Ready => Enabled && Dist.Count > 0;
    public static int Leagues;
    public static int Peers(League.Template t) => PeerCount.TryGetValue(t, out var n) ? n : 0;

    public static int? Pct(League.Template t, int measure, float v)
    {
        if (float.IsNaN(v) || !Dist.TryGetValue(t, out var d)) return null;
        var w = d[measure];
        if (w == null || w.V.Length < 20 || w.Total <= 0) return null;
        // Weight strictly below v, plus half the weight equal to v.
        int lo = LowerBound(w.V, v), hi = UpperBound(w.V, v);
        double below = lo > 0 ? w.Cum[lo - 1] : 0, upto = hi > 0 ? w.Cum[hi - 1] : 0;
        double p = (below + 0.5 * (upto - below)) / w.Total;
        if (League.Measures[measure].LowerIsBetter) p = 1 - p;
        return (int)Math.Round(100 * p);
    }

    private static int LowerBound(float[] a, float v) { int l = 0, h = a.Length; while (l < h) { int m = (l + h) >> 1; if (a[m] < v) l = m + 1; else h = m; } return l; }
    private static int UpperBound(float[] a, float v) { int l = 0, h = a.Length; while (l < h) { int m = (l + h) >> 1; if (a[m] <= v) l = m + 1; else h = m; } return l; }

    // ---- the read ------------------------------------------------------------------------------

    // A1214-D02 Reviewer (14 Dec 01:5x), attempt 3. Two causes of 0.7.28/0.7.30's empty read:
    // (1) a TypedValue handed INTO a BindOneShot callback is not a usable Request source (reads on it never
    //     call back); every working read in the plugin uses Fm.AsTyped(list item) or an Fm.Context value. So
    //     callback values are re-wrapped (Fm.Keep) before use, and the lists are ALSO asked by absolute path
    //     (League's game...Division.TeamList route works).
    // (2) game.Continents / PlayableNations / ... don't exist in a career's game context. Other continents
    //     come from game.HallOfFameContinents (FM's Hall of Fame dropdown).
    // Reputation: no RepPaths exist on a division; the mean Reputation of a league's top 6 teams (world
    // scale), else ReputationScope.ReputationScopePercentage.
    private const string Club = "game.GameCurrentManagerClubTeam";
    private static readonly string[] AbsLists =
    {
        Club + ".Division.Nation.Continent.DomesticDivisionsReferenceList",
        Club + ".Division.Nation.Continent.DivisionList",
        Club + ".Division.Nation.DivisionList",
    };
    private static readonly List<Div> Cands = new();
    private static float _lastAddAt;
    private static readonly HashSet<string> Sources = new();

    public static void Tick(float t)
    {
        if (t < _next) return;
        switch (_stage)
        {
            case Stage.Idle:
                _next = t + 5f;
                if (League.Reads == 0) return;
                _stage = Stage.Lists; _stageAt = t; Sw.Restart();
                Note($"start (home league read done): asking {AbsLists.Length} absolute lists, own continent/nation (re-wrapped), game.HallOfFameContinents");
                Probe.Safe("world lists", AskLists);
                return;
            case Stage.Lists:
                _next = t + 0.5f;
                // Lists and names arrive over a few frames: settle 4 s after the last division, at most 25 s.
                // Coordinator 01:55 / B5: 0.7.28-0.7.34 gave up 6 s after asking, and an answer after that was dropped
                // without a word. FM may answer these lists late (it builds league rankings), so wait up to 90 s for
                // the first one, and log every answer and anything late.
                // Coordinator 02:04 (D02 parked after 4 fails, B6: the league lists never answer even by absolute
                // path): the recruitment screens' player pool, game.GameCurrentManager.HumanPersonSearch.PersonList
                // (Player Search / Player Database). If it answers with enough players, read leagues from the players.
                if (_poolCopy.Count >= 2000 && Cands.Count == 0) { Probe.Safe("world pool", StartPool); _stage = Stage.Pool; _stageAt = t; return; }
                if (Cands.Count == 0 && t - _stageAt < 90f) return;
                if (Cands.Count > 0 && t - _lastAddAt < 4f && t - _stageAt < 120f) return;
                if (Cands.Count == 0) { _stage = Stage.Failed; Note($"no continent, nation or division list answered in 90 s ({_answers} answers, all empty or not lists); staying on the home league"); return; }
                Probe.Safe("world unique", Unique);
                if (Divs.Count < 2) { _stage = Stage.Failed; Note($"only {Divs.Count} named league(s) found; staying on the home league"); return; }
                Probe.Safe("world teams", AskTeams);
                _stage = Stage.Teams; _stageAt = t;
                return;
            case Stage.Pool:
                Probe.Safe("world pool meta", PoolSome);
                if (_poolCursor < _poolPlayers.Count) return;
                _next = t + 0.5f;
                if (_poolAnswered < _poolPlayers.Count && t - _stageAt < 300f && t - _lastAnswerAt < 8f) return;
                Probe.Safe("world pool leagues", PoolLeagues);
                if (Divs.Count < 2) { _stage = Stage.Failed; Note($"pool: only {Divs.Count} league(s) among its players; staying on the home league"); return; }
                Weigh();
                Cap();
                Note($"pool: {Todo.Count} players in {Divs.Count(d => !d.Dropped)} leagues to read ({Sw.ElapsedMilliseconds} ms so far)");
                if (Todo.Count < 1000) { _stage = Stage.Failed; Note("pool: too few players; staying on the home league"); Fm.Release(Handles); return; }
                _stage = Stage.Players; _stageAt = t; _cursor = 0;
                return;
            case Stage.Teams:
                _next = t + 0.5f;
                if (_teamsPending > 0 && t - _stageAt < 30f) return;
                Weigh();
                Cap();
                Note($"{Todo.Count} players in {Divs.Count(d => d.Teams > 0 && !d.Dropped)} leagues to read ({Sw.ElapsedMilliseconds} ms so far)");
                if (Todo.Count < 1000) { _stage = Stage.Failed; Note("too few players found; staying on the home league"); Fm.Release(Handles); return; }
                _stage = Stage.Players; _stageAt = t; _cursor = 0;
                return;
            case Stage.Players:
                Probe.Safe("world players", IssueSome);
                if (_cursor < Todo.Count || Second.Count > 0) return;
                _next = t + 1f;
                if (_answered < _issued && t - _stageAt < 600f && t - _lastAnswerAt < 8f) return;
                Probe.Safe("world finish", Finish);
                _stage = Stage.Done;
                return;
        }
    }

    private static readonly List<TypedValue> _poolCopy = new();
    private const string PoolPath = "game.GameCurrentManager.HumanPersonSearch";
    private sealed class PoolMeta { public TypedValue P; public string Div = "", Club = ""; public float Rep = float.NaN; public int Got; }
    private static readonly List<PoolMeta> _poolPlayers = new();
    private static int _poolCursor, _poolAnswered;

    private static void StartPool()
    {
        foreach (var pl in _poolCopy) _poolPlayers.Add(new PoolMeta { P = pl });
        Note($"pool: reading the club and league of {_poolPlayers.Count} players from the recruitment pool");
    }

    // Three small reads per player (league name, club name, club reputation), ~2 ms of requests a frame.
    private static void PoolSome()
    {
        Frame.Restart();
        while (_poolCursor < _poolPlayers.Count && Frame.Elapsed.TotalMilliseconds < 2.0)
        {
            var m = _poolPlayers[_poolCursor++];
            void Done() { if (++m.Got == 3) { _poolAnswered++; } _lastAnswerAt = UnityEngine.Time.realtimeSinceStartup; }
            Handles.Add(Fm.Request(m.P, "Club.Division.Name", v => { m.Div = Fm.Text(v?.AsString() ?? ""); Done(); }));
            Handles.Add(Fm.Request(m.P, "Club.Name", v => { m.Club = Fm.Text(v?.AsString() ?? ""); Done(); }));
            Handles.Add(Fm.Request(m.P, "Club.Reputation", v => { var x = Fm.Num(v); if (x != null) m.Rep = (float)x.Value; Done(); }));
        }
    }

    private static void PoolLeagues()
    {
        var by = new Dictionary<string, Div>();
        var clubSeen = new HashSet<string>();
        foreach (var m in _poolPlayers)
        {
            if (string.IsNullOrWhiteSpace(m.Div) || m.Div.StartsWith("FM.")) continue;
            if (!by.TryGetValue(m.Div, out var d)) { d = new Div { Name = m.Div, Teams = 1 }; by[m.Div] = d; Divs.Add(d); }
            if (!float.IsNaN(m.Rep) && m.Rep > 0 && clubSeen.Add(m.Div + "|" + m.Club)) { d.TeamReps.Add(m.Rep); d.Teams = d.TeamReps.Count; }
            Todo.Add((m.P, d));
        }
        Note($"pool: {_poolAnswered}/{_poolPlayers.Count} players answered; {Todo.Count} in {Divs.Count} leagues, e.g. " +
             string.Join(", ", Divs.OrderByDescending(d => Todo.Count(x => x.D == d)).Take(6).Select(d => d.Name)));
        Fm.Release(Handles);
    }

    private static void AskLists()
    {
        Fm.Once(PoolPath + ".PersonListCount", v => Note($"pool: {PoolPath}.PersonListCount = {Fm.Describe(v)}"));
        Fm.Once(PoolPath + ".PersonList", v =>
        {
            var l = Fm.AsList(v);
            Note($"pool: {PoolPath}.PersonList -> {(l != null ? Fm.N(l) + " people" : "no list (" + Fm.Cls(v?.Get()) + ")")}");
            // Copy now: a value handed into a one-shot callback may not stay valid after it (A1214-D02 review).
            if (l != null) { int n = Math.Min(Fm.N(l), 60000); for (int i = 0; i < n; i++) { var pl = Fm.AsTyped(l[i]); if (pl != null) _poolCopy.Add(pl); } }
        });
        // B: absolute paths (the proven route).
        foreach (var path in AbsLists)
        {
            var p = path;
            Fm.Once(p, v => AddDivs(v, p.Substring(Club.Length + 1)));
        }
        // A: the same lists read from re-wrapped callback values.
        Fm.Once(Club + ".Division.Nation.Continent", v => { Note($"own continent answered: {Fm.Cls(v?.Get())}"); var c = Fm.Rewrap(v); if (c != null) FromContinent(c, "own continent (wrapped)"); });
        Fm.Once(Club + ".Division.Nation", v => { Note($"own nation answered: {Fm.Cls(v?.Get())}"); var n = Fm.Rewrap(v); if (n != null) FromNation(n, "own nation (wrapped)"); });
        Fm.Once(Club + ".Division.Nation.Name", v => Note($"own nation name: {Fm.Text(v?.AsString() ?? "-")}"));
        Fm.Once(Club + ".Division.Nation.Continent.DomesticDivisionsReferenceListCount", v => Note($"continent DomesticDivisionsReferenceListCount: {Fm.Describe(v)}"));
        // C: the other continents.
        Fm.Once("game.HallOfFameContinents", v =>
        {
            var l = Fm.AsList(v);
            int n = Fm.N(l);
            Note($"game.HallOfFameContinents -> {(l != null ? n + " items" : "no list (" + Fm.Cls(v?.Get()) + ")")}{(n > 0 ? ", first " + Fm.Cls(l[0]) : "")}");
            for (int i = 0; i < n; i++)
            {
                var item = Fm.AsTyped(l[i]);
                if (item == null) continue;
                string tag = "continent[" + i + "]";
                FromContinent(item, tag);
                Handles.Add(Fm.Request(item, "PropertyValue", pv => { var x = Fm.Rewrap(pv); if (x != null) FromContinent(x, tag + ".PropertyValue"); }));
                Handles.Add(Fm.Request(item, "PropertyValue.Continent", pv => { var x = Fm.Rewrap(pv); if (x != null) FromContinent(x, tag + ".PropertyValue.Continent"); }));
            }
        });
    }

    private static void FromContinent(TypedValue c, string from)
    {
        foreach (var dl in new[] { "DomesticDivisionsReferenceList", "DivisionList" })
        {
            var d = dl;
            Handles.Add(Fm.Request(c, d, v => AddDivs(v, from + "." + d)));
        }
    }

    private static void FromNation(TypedValue nation, string from)
    {
        var d = "DivisionList";
        Handles.Add(Fm.Request(nation, d, v => AddDivs(v, from + "." + d)));
    }

    private static readonly HashSet<string> Empty = new();
    private static int _answers, _lateNotes;
    private static void AddDivs(TypedValue v, string from)
    {
        var l = Fm.AsList(v);
        int n = Fm.N(l);
        _answers++;
        float secs = UnityEngine.Time.realtimeSinceStartup - _stageAt;
        if (_answers <= 12) Note($"answer {_answers}: {from} -> {(v?.Get() == null ? "nothing" : Fm.Cls(v.Get()))}, {n} items, {secs:0.0} s after start");
        if (_stage != Stage.Lists) { if (_lateNotes++ < 5) Note($"late answer ignored: {from} ({n} items) at stage {_stage}"); return; }
        if (n == 0)
        {
            string kind = from.Contains('.') ? from.Substring(from.LastIndexOf('.') + 1) : from;
            if (Empty.Add(kind) && Empty.Count <= 12) Note($"{from}: answered {(v?.Get() == null ? "nothing" : Fm.Cls(v.Get()) + (l != null ? " (empty list)" : ", not a list"))}");
            return;
        }
        if (!Sources.Add(from)) return;
        if (Sources.Count <= 16) Note($"{from} -> {n} divisions");
        bool lower = !from.EndsWith(".DivisionList") || from.Contains("Continent");
        for (int i = 0; i < n; i++)
        {
            var d = Fm.AsTyped(l[i]);
            if (d == null) continue;
            var dv = new Div { V = d };
            Cands.Add(dv);
            _lastAddAt = UnityEngine.Time.realtimeSinceStartup;
            Handles.Add(Fm.Request(d, "Name", x => { var s = Fm.Text(x?.AsString() ?? ""); if (string.IsNullOrEmpty(dv.Name) && !string.IsNullOrWhiteSpace(s) && !s.StartsWith("FM.")) dv.Name = s; }));
            Handles.Add(Fm.Request(d, "ReputationScope.ReputationScopePercentage", x => { var num = Fm.Num(x); if (num != null && !double.IsNaN(num.Value)) dv.ScopePct = (float)num.Value; }));
            if (_scopeNotes < 8) Handles.Add(Fm.Request(d, "ReputationScope.DisplayString", x => { if (_scopeNotes++ < 8) dv.ScopeText = Fm.Text(x?.AsString() ?? ""); }));
            // D: each ranked league's own nation's lower tiers.
            if (lower && Sources.Count <= 400) Handles.Add(Fm.Request(d, "Nation.DivisionList", x => AddDivs(x, "div.Nation.DivisionList#" + Cands.Count)));
        }
    }
    private static int _scopeNotes;

    // One entry per league name (several lists name the same league).
    private static void Unique()
    {
        var seen = new HashSet<string>();
        foreach (var d in Cands)
        {
            if (string.IsNullOrEmpty(d.Name) || !seen.Add(d.Name)) continue;
            Divs.Add(d);
        }
        Note($"{Cands.Count} divisions from {Sources.Count} lists, {Divs.Count} distinct named leagues");
    }

    private static void AskTeams()
    {
        foreach (var d in Divs)
        {
            var dv = d;
            _teamsPending++;
            bool listed = false;
            foreach (var tp in new[] { "TeamList", "Division.TeamList" })
            {
                Handles.Add(Fm.Request(d.V, tp, v =>
                {
                    var teams = Fm.AsList(v);
                    int n = Fm.N(teams);
                    if (listed || n == 0) return;
                    listed = true;
                    dv.Teams = n;
                    _teamsPending += n - 1;
                    for (int i = 0; i < n; i++)
                    {
                        var team = Fm.AsTyped(teams[i]);
                        if (team == null) { _teamsPending--; continue; }
                        Handles.Add(Fm.Request(team, "Reputation", rv => { var num = Fm.Num(rv); if (num != null && num.Value > 0 && dv.TeamReps.Count < 60) dv.TeamReps.Add((float)num.Value); }));
                        bool done = false;
                        Handles.Add(Fm.Request(team, "Players", pv =>
                        {
                            if (done) return;
                            done = true;
                            _teamsPending--;
                            var l = Fm.AsList(pv);
                            for (int j = 0; j < Fm.N(l); j++) { var pl = Fm.AsTyped(l[j]); if (pl != null) Todo.Add((pl, dv)); }
                        }));
                    }
                }));
            }
        }
    }

    // Weights once the reputations are in. Players queued before this get their league's weight at Finish.
    private static void Weigh()
    {
        // F: league reputation = mean Reputation of its top 6 teams (world scale, so continents compare);
        // fallback the division's ReputationScopePercentage (only if no league has team reputations).
        bool teams = Divs.Any(d => d.TeamReps.Count > 0);
        foreach (var d in Divs)
            d.Rep = teams ? (d.TeamReps.Count > 0 ? d.TeamReps.OrderByDescending(x => x).Take(6).Average() : float.NaN) : d.ScopePct;
        int shown = 0;
        foreach (var d in Divs.Where(x => x.Teams > 0).OrderByDescending(x => float.IsNaN(x.Rep) ? -1 : x.Rep))
            if (shown++ < 8) Note($"league reputation: {d.Name}: top-6 team mean {(float.IsNaN(d.Rep) ? "-" : d.Rep.ToString("0"))}, scope {d.ScopePct:0.#}% '{d.ScopeText}' ({d.Teams} teams)");
        float top = Divs.Where(d => !float.IsNaN(d.Rep)).Select(d => d.Rep).DefaultIfEmpty(0).Max();
        foreach (var d in Divs) d.W = top > 0 && !float.IsNaN(d.Rep) ? Math.Max(0.03f, (float)Math.Pow(d.Rep / top, 2)) : 0.03f;
        if (top <= 0) foreach (var d in Divs) d.W = 1f;
        Note($"{Divs.Count} leagues, {Divs.Count(d => !float.IsNaN(d.Rep))} with a reputation (top {top:0}); weights e.g. " +
             string.Join(", ", Divs.OrderByDescending(d => d.W).Take(6).Concat(Divs.OrderBy(d => d.W).Take(2)).Select(d => $"{d.Name} {d.W:0.00}")));
    }

    // G: a world read could hold ~250k live bindings; keep the 40 heaviest leagues plus the home league.
    private static void Cap()
    {
        var keep = new HashSet<Div>(Divs.Where(d => d.Teams > 0).OrderByDescending(d => d.W).Take(40));
        foreach (var d in Divs) if (d.Name == League.Competition) keep.Add(d);
        int before = Todo.Count;
        foreach (var d in Divs) if (!keep.Contains(d)) d.Dropped = true;
        Todo.RemoveAll(x => x.D.Dropped);
        if (Todo.Count < before) Note($"kept the 40 heaviest leagues + home: {before - Todo.Count} players in {Divs.Count(d => d.Dropped && d.Teams > 0)} lighter leagues not read");
    }

    private static float _lastAnswerAt;
    private static int _live, _peakLive;

    // Minutes first; the other figures only for 300+ minutes. Both phases are time-sliced: at most ~2 ms
    // of requests per frame (requests made inside answers would otherwise bunch into one frame).
    private static readonly Queue<(TypedValue P, float[] Row)> Second = new();
    private static void IssueSome()
    {
        Frame.Restart();
        var fields = League.Fields;
        int minI = League.Measures.Length + 1;
        while (Frame.Elapsed.TotalMilliseconds < 2.0)
        {
            if (Second.Count > 0)
            {
                var (pl, row) = Second.Dequeue();
                var mine = new List<(SI.Bindable.Bindings.Key, SI.Bindable.Bindings.ValueChangedCallback)>();
                int left = fields.Length - 1;
                for (int f = 0; f < fields.Length; f++)
                {
                    if (f == minI) continue;
                    int fi = f;
                    _issued++;
                    try
                    {
                        mine.Add(Fm.Request(pl, fields[f], x =>
                        {
                            if (!float.IsNaN(row[fi])) return;
                            _answered++;
                            _lastAnswerAt = UnityEngine.Time.realtimeSinceStartup;
                            row[fi] = (float)(Fm.Num(x) ?? double.NaN);
                            if (float.IsNaN(row[fi])) row[fi] = float.NegativeInfinity;
                            // G: this player's row is complete: free its bindings now, not at Finish.
                            if (--left == 0) { _live -= mine.Count; Fm.Release(mine); }
                        }));
                        _live++;
                    }
                    catch { _answered++; left--; }
                }
                if (_live > _peakLive) _peakLive = _live;
                if (left > 0) Handles.AddRange(mine);
                continue;
            }
            if (_cursor >= Todo.Count) break;
            var (p, dv) = Todo[_cursor++];
            // E: a league whose first 40 answered players have no minutes has no stats (not playable): skip it.
            if (dv.Answered >= 40 && dv.WithMin == 0)
            {
                if (!dv.Dropped) { dv.Dropped = true; if (_dropNotes++ < 10) Note($"{dv.Name}: no minutes in its first 40 players; league dropped"); }
                continue;
            }
            dv.Asked++;
            bool asked = false;
            _issued++;
            try
            {
                Handles.Add(Fm.Request(p, League.MinutesField, v =>
                {
                    if (asked) return;
                    asked = true;
                    _answered++;
                    dv.Answered++;
                    _lastAnswerAt = UnityEngine.Time.realtimeSinceStartup;
                    var m = Fm.Num(v);
                    if (m != null && m.Value > 0) dv.WithMin++;
                    if (m == null || m.Value < League.MinMinutes) return;
                    var row = new float[fields.Length];
                    for (int f = 0; f < row.Length; f++) row[f] = float.NaN;
                    row[minI] = (float)m.Value;
                    Rows.Add((row, dv));
                    Second.Enqueue((p, row));
                }));
            }
            catch { _answered++; }
        }
        if (_cursor >= Todo.Count && Second.Count == 0 && _progressNoted < 1) { _progressNoted++; Note($"all {Todo.Count} players asked; {Rows.Count} with {League.MinMinutes}+ minutes ({Sw.ElapsedMilliseconds} ms)"); }
    }
    private static int _progressNoted, _dropNotes;

    private static void Finish()
    {
        if (Rows.Count < 500) { Note($"only {Rows.Count} players with {League.MinMinutes}+ min; staying on the home league"); Fm.Release(Handles); Todo.Clear(); return; }
        int nm = League.Measures.Length, posI = nm, minI = nm + 1;
        Dist.Clear(); PeerCount.Clear();
        foreach (var t in League.Templates)
        {
            var peers = Rows.Where(r => !float.IsNaN(r.Row[posI]) && !float.IsInfinity(r.Row[posI]) && ((int)r.Row[posI] & t.Mask) != 0).ToList();
            PeerCount[t] = peers.Count;
            var d = new WDist[nm];
            for (int i = 0; i < nm; i++)
            {
                var pairs = peers.Where(r => !float.IsNaN(r.Row[i]) && !float.IsInfinity(r.Row[i])).Select(r => (r.Row[i], r.D.W)).OrderBy(x => x.Item1).ToArray();
                var wd = new WDist { V = pairs.Select(x => x.Item1).ToArray(), Cum = new double[pairs.Length] };
                double c = 0;
                for (int k = 0; k < pairs.Length; k++) { c += pairs[k].Item2; wd.Cum[k] = c; }
                wd.Total = c;
                d[i] = wd;
            }
            Dist[t] = d;
        }
        Leagues = Rows.Select(r => r.D).Distinct().Count();
        Fm.Release(Handles);
        Todo.Clear();
        League.WorldChanged();
        Note($"done: {Rows.Count} players with {League.MinMinutes}+ min from {Leagues} leagues ({_answered}/{_issued} answers) in {Sw.ElapsedMilliseconds / 1000.0:0.0} s, peak live player bindings {_peakLive}; peers " +
             string.Join(", ", League.Templates.Select(t => $"{t.Short} {Peers(t)}")));
    }
}
