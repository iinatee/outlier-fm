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
// Percentiles then come from all of them, each player weighted by his league's reputation relative to
// the strongest league ((rep / top)^2, at least 0.03): a winger in a top league counts far more than one
// in a minor league. Until it is done, the home league is used as before. Logged as "world: ...".
internal static class World
{
    private sealed class Div { public TypedValue V; public string Name = ""; public float Rep = float.NaN; public float W = 1f; public int Teams; }

    private static readonly List<Div> Divs = new();
    private static readonly List<(TypedValue P, Div D)> Todo = new();
    private static readonly List<(float[] Row, Div D)> Rows = new();
    private static readonly List<(SI.Bindable.Bindings.Key, SI.Bindable.Bindings.ValueChangedCallback)> Handles = new();
    private static readonly Stopwatch Sw = new(), Frame = new();
    private enum Stage { Idle, Lists, Divisions, Teams, Players, Done, Failed }
    private static Stage _stage = Stage.Idle;
    private static float _next, _stageAt;
    private static int _cursor, _issued, _answered, _teamsPending, _notes;
    private static void Note(string s) { if (_notes++ < 60) Out.Line("world: " + s); }

    // Per template, per measure: values sorted with their cumulative weights.
    private sealed class WDist { public float[] V; public double[] Cum; public double Total; }
    private static readonly Dictionary<League.Template, WDist[]> Dist = new();
    private static readonly Dictionary<League.Template, int> PeerCount = new();
    public static bool Ready => Dist.Count > 0;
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

    // 0.7.27 in game: game.ActiveDomesticLeagues / ActiveLeagues / PlayableLeagues / ActiveDivisions /
    // ActiveCompetitions never answered. FM's own screens reach leagues through continents and nations
    // (continent.DivisionList, comp.Continent.DomesticDivisionsReferenceList, Nation.DivisionList), so:
    // every continent's domestic divisions if a continent list answers, else our continent's, else our nation's.
    private const string Club = "game.GameCurrentManagerClubTeam";
    private static readonly string[] ContinentLists = { "game.Continents", "game.ContinentList", "game.AllContinents", "game.World.Continents" };
    private static readonly string[] DivLists = { "DomesticDivisionsReferenceList", "DivisionList" };
    private static readonly string[] OwnPaths =
    {
        Club + ".Division.Nation.Continent", Club + ".Nation.Continent", Club + ".Club.Nation.Continent",
    };
    private static readonly string[] RepPaths = { "Reputation", "DivisionReputation", "CurrentReputation", "CompetitionReputation", "ReputationValue", "Division.Reputation" };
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
                Probe.Safe("world lists", AskLists);
                return;
            case Stage.Lists:
                _next = t + 0.5f;
                // Lists and names arrive over a few frames: settle 4 s after the last division, at most 20 s.
                if (t - _stageAt < 6f || Cands.Count > 0 && t - _lastAddAt < 4f && t - _stageAt < 20f) return;
                if (Cands.Count == 0) { _stage = Stage.Failed; Note("no continent, nation or division list answered; staying on the home league"); return; }
                Probe.Safe("world unique", Unique);
                if (Divs.Count < 2) { _stage = Stage.Failed; Note($"only {Divs.Count} named league(s) found; staying on the home league"); return; }
                _stage = Stage.Divisions; _stageAt = t;
                return;
            case Stage.Divisions:
                _next = t + 0.5f;
                if (Divs.Any(d => float.IsNaN(d.Rep)) && t - _stageAt < 8f) return;
                Weigh();
                Probe.Safe("world teams", AskTeams);
                _stage = Stage.Teams; _stageAt = t;
                return;
            case Stage.Teams:
                _next = t + 0.5f;
                if (_teamsPending > 0 && t - _stageAt < 30f) return;
                Note($"{Todo.Count} players in {Divs.Count(d => d.Teams > 0)} leagues to read ({Sw.ElapsedMilliseconds} ms so far)");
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

    private static void AskLists()
    {
        bool world = false;
        foreach (var path in ContinentLists)
        {
            var p = path;
            Fm.Once(p, v =>
            {
                var l = Fm.AsList(v);
                int n = Fm.N(l);
                Note($"{p} -> {(l != null ? n + " continents" : "no list")}");
                if (n < 2 || world) return;
                world = true;
                for (int i = 0; i < n; i++) { var c = Fm.AsTyped(l[i]); if (c != null) FromContinent(c, p + "[" + i + "]"); }
            });
        }
        foreach (var path in OwnPaths)
        {
            var p = path;
            Fm.Once(p, v => { if (v != null && v.Get() != null) { Note($"{p} answered ({Fm.Cls(v.Get())})"); FromContinent(v, "own continent"); } });
        }
        // 0.7.30 (A1214-D02: 0.7.28's continent lists never gave divisions): every playable nation's leagues
        // (game.PlayableNations, from the property catalogue), the world continent, then our nation.
        Fm.Once("game.PlayableNations", v =>
        {
            var l = Fm.AsList(v);
            int n = Fm.N(l);
            Note($"game.PlayableNations -> {(l != null ? n + " nations" : "no list (" + Fm.Cls(v?.Get()) + ")")}");
            for (int i = 0; i < n; i++) { var c = Fm.AsTyped(l[i]); if (c != null) FromNation(c, "nation[" + i + "]"); }
        });
        Fm.Once("game.WorldContinent", v => { if (v != null && v.Get() != null) FromContinent(v, "world continent"); });
        foreach (var p in new[] { Club + ".Division.Nation", Club + ".Nation" })
        {
            var pp = p;
            Fm.Once(pp, v => { if (v != null && v.Get() != null) FromNation(v, "own nation " + pp); });
        }
    }

    private static readonly HashSet<string> _contAsked = new();
    private static void FromContinent(TypedValue c, string from)
    {
        foreach (var dl in DivLists)
        {
            var d = dl;
            Handles.Add(Fm.Request(c, d, v => AddDivs(v, from + "." + d)));
        }
    }

    private static readonly string[] NationLists = { "PlayableLeagues", "DivisionList", "CompetitionTierList" };
    private static void FromNation(TypedValue nation, string from)
    {
        foreach (var dl in NationLists)
        {
            var d = dl;
            Handles.Add(Fm.Request(nation, d, v => AddDivs(v, from + "." + d)));
        }
    }

    private static readonly HashSet<string> Empty = new();
    private static void AddDivs(TypedValue v, string from)
    {
        if (_stage != Stage.Lists) return;
        var l = Fm.AsList(v);
        int n = Fm.N(l);
        if (n == 0)
        {
            // 0.7.28 dropped these silently; say what came back, a few times per kind of source.
            string kind = from.Contains('.') ? from.Substring(from.LastIndexOf('.') + 1) : from;
            if (Empty.Add(kind) && Empty.Count <= 12) Note($"{from}: answered {(v?.Get() == null ? "nothing" : Fm.Cls(v.Get()) + (l != null ? " (empty list)" : ", not a list"))}");
            return;
        }
        if (!Sources.Add(from)) return;
        if (Sources.Count <= 12) Note($"{from} -> {n} divisions");
        for (int i = 0; i < n; i++)
        {
            var d = Fm.AsTyped(l[i]);
            if (d == null) continue;
            var dv = new Div { V = d };
            Cands.Add(dv);
            _lastAddAt = UnityEngine.Time.realtimeSinceStartup;
            foreach (var np in new[] { "Name", "Division.Name" })
                Handles.Add(Fm.Request(d, np, x => { var s = Fm.Text(x?.AsString() ?? ""); if (string.IsNullOrEmpty(dv.Name) && !string.IsNullOrWhiteSpace(s) && !s.StartsWith("FM.")) dv.Name = s; }));
            foreach (var rp in RepPaths)
            {
                var r = rp;
                Handles.Add(Fm.Request(d, r, x =>
                {
                    var num = Fm.Num(x);
                    if (!float.IsNaN(dv.Rep) || num == null || double.IsNaN(num.Value) || num.Value <= 0) return;
                    dv.Rep = (float)num.Value;
                    if (_repPath == null) { _repPath = r; Note($"league reputation from '{r}'"); }
                }));
            }
        }
    }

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
    private static string _repPath;

    // Weights once the reputations are in. Players queued before this get their league's weight at Finish.
    private static void Weigh()
    {
        float top = Divs.Where(d => !float.IsNaN(d.Rep)).Select(d => d.Rep).DefaultIfEmpty(0).Max();
        foreach (var d in Divs) d.W = top > 0 && !float.IsNaN(d.Rep) ? Math.Max(0.03f, (float)Math.Pow(d.Rep / top, 2)) : 0.03f;
        if (top <= 0) foreach (var d in Divs) d.W = 1f;
        Note($"{Divs.Count} leagues, {Divs.Count(d => !float.IsNaN(d.Rep))} with a reputation (top {top:0}); weights e.g. " +
             string.Join(", ", Divs.OrderByDescending(d => d.W).Take(6).Concat(Divs.OrderBy(d => d.W).Take(2)).Select(d => $"{d.Name} {d.W:0.00}")));
    }

    private static float _lastAnswerAt;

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
                for (int f = 0; f < fields.Length; f++)
                {
                    if (f == minI) continue;
                    int fi = f;
                    _issued++;
                    try
                    {
                        Handles.Add(Fm.Request(pl, fields[f], x =>
                        {
                            if (!float.IsNaN(row[fi])) return;
                            _answered++;
                            _lastAnswerAt = UnityEngine.Time.realtimeSinceStartup;
                            row[fi] = (float)(Fm.Num(x) ?? double.NaN);
                            if (float.IsNaN(row[fi])) row[fi] = float.NegativeInfinity;
                        }));
                    }
                    catch { _answered++; }
                }
                continue;
            }
            if (_cursor >= Todo.Count) break;
            var (p, dv) = Todo[_cursor++];
            bool asked = false;
            _issued++;
            try
            {
                Handles.Add(Fm.Request(p, League.MinutesField, v =>
                {
                    if (asked) return;
                    asked = true;
                    _answered++;
                    _lastAnswerAt = UnityEngine.Time.realtimeSinceStartup;
                    var m = Fm.Num(v);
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
    private static int _progressNoted;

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
        Leagues = Divs.Count(dv => dv.Teams > 0);
        Fm.Release(Handles);
        Todo.Clear();
        League.WorldChanged();
        Note($"done: {Rows.Count} players with {League.MinMinutes}+ min from {Leagues} leagues ({_answered}/{_issued} answers) in {Sw.ElapsedMilliseconds / 1000.0:0.0} s; peers " +
             string.Join(", ", League.Templates.Select(t => $"{t.Short} {Peers(t)}")));
    }
}
