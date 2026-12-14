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
    private static int _cursor, _pending, _issued, _answered, _teamsPending, _notes;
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

    private static readonly string[] ListPaths =
    {
        "game.ActiveDomesticLeagues", "game.ActiveLeagues", "game.PlayableLeagues", "game.ActiveDivisions", "game.ActiveCompetitions",
    };
    private static readonly string[] RepPaths = { "Reputation", "DivisionReputation", "CurrentReputation", "CompetitionReputation", "ReputationValue", "Division.Reputation" };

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
                if (Divs.Count > 0) { _stage = Stage.Divisions; _stageAt = t; Probe.Safe("world divisions", AskDivisions); }
                else if (t - _stageAt > 15f) { _stage = Stage.Failed; Note("no list of leagues answered (" + string.Join(", ", ListPaths) + "); staying on the home league"); }
                return;
            case Stage.Divisions:
                _next = t + 0.5f;
                if (_pending > 0 && t - _stageAt < 20f) return;
                Weigh();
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
        foreach (var path in ListPaths)
        {
            var p = path;
            Fm.Once(p, v =>
            {
                var l = Fm.AsList(v);
                int n = Fm.N(l);
                Note($"{p} -> {(l != null ? n + " items" : "no list")}");
                if (n < 3 || Divs.Count > 0) return;
                for (int i = 0; i < n; i++) { var d = Fm.AsTyped(l[i]); if (d != null) Divs.Add(new Div { V = d }); }
                Note($"using {p}: {Divs.Count} leagues");
            });
        }
    }

    private static void AskDivisions()
    {
        foreach (var d in Divs)
        {
            var dv = d;
            _pending++;
            Handles.Add(Fm.Request(d.V, "Name", v => { dv.Name = Fm.Text(v?.AsString() ?? ""); }));
            bool got = false;
            foreach (var rp in RepPaths)
            {
                var r = rp;
                Handles.Add(Fm.Request(d.V, r, v =>
                {
                    var x = Fm.Num(v);
                    if (got || x == null || double.IsNaN(x.Value) || x.Value <= 0) return;
                    got = true; _pending--; dv.Rep = (float)x.Value;
                    if (_repPath == null) { _repPath = r; Note($"league reputation from '{r}'"); }
                }));
            }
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
