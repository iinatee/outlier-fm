using System;
using System.Collections.Generic;
using System.Linq;
using SI.Bindable;
using SI.Core;
using UnityEngine;

namespace Outlier;

// Every player of the league with enough minutes, all positions together, for the Data Hub's comparisons (EveryoneRule says why): a pool of their figures
// for Key Findings, and the dots of Player Analytics' graphs. Made from the league read when first asked for, and again after the next read.
internal static class Everyone
{
    internal sealed class One
    {
        public string Name = "", Team = "", Raw;    // Raw: FM's own text of the name, with its link; asked for once an opened graph lists them
        public float[] V; public TypedValue Src; public float AskedAt = -1f;
    }

    private static PeerPool _home, _pool;
    private static readonly List<One> _all = new();
    private static int _notes, _took;

    private static void Fresh()
    {
        if (ReferenceEquals(_home, League.Home)) return;
        _home = League.Home; _all.Clear();
        var known = new Dictionary<float[], League.Known>();
        foreach (var k in League.ByName.Values) if (k.Values != null) known[k.Values] = k;
        foreach (var l in League.ByTeam.Values) foreach (var k in l) if (k.Values != null) known[k.Values] = k;     // (two of one name share a place in ByName)
        var rows = new List<float[]>();
        foreach (var t in League.Templates) if (_home.Rows(t.Short) is { } r) rows.AddRange(r);
        foreach (var v in rows) _all.Add(known.TryGetValue(v, out var k) ? new One { Name = k.Name ?? "", Team = k.Team ?? "", V = v, Src = k.Src } : new One { V = v });
        _pool = new PeerPool(_home.League, true);
        if (rows.Count > 0) _pool.Set(EveryoneRule.Key, rows, League.Measures.Length);
        if (_notes++ < 6) Out.Line($"everyone: {rows.Count} players of the league, all positions, to compare with in the Data Hub");
    }

    internal static PeerPool Pool { get { Fresh(); return _pool; } }
    internal static int Count { get { Fresh(); return _all.Count; } }
    internal static int? Pct(int measure, float v) => Pool.Pct(EveryoneRule.Key, measure, v, League.Measures[measure].LowerIsBetter);

    // A squad player's two best key measures and weakest, among everyone
    internal static (List<(string Label, int Pct)> Top, List<(string Label, int Pct)> Low) Stand(Squad.Player p)
    {
        var (top, low) = (new List<(string, int)>(), new List<(string, int)>());
        if (p.Template == null) return (top, low);
        var w = League.View(p.Template).W; int n = League.Measures.Length, k = 0;
        var (lab, pc, wt) = (new string[n], new int[n], new int[n]);
        for (int i = 0; i < n; i++) if (w[i] != 0 && Pct(i, p.Values[i]) is { } at) { lab[k] = League.Measures[i].Label; pc[k] = at; wt[k++] = w[i]; }
        Guards.StandOut(lab, pc, wt, k, top, low);
        return (top, low);
    }

    // ---- a Player Analytics graph --------------------------------------------------------------------------------------------

    internal enum Dots { Wait, All, FMs }
    internal static bool Ready => League.Ready && Squad.Players.Count > 0;
    private const float LeagueCap = 40f, NameCap = 1.5f;       // as long as Key Findings waits for the league; FM names our few players in a tenth of a second

    // The graph's dots made every player's of the league; ours stay those FM marks in it, by name. Wait: the league or a name of ours is still to come.
    // FMs: it stays as FM gives it (another competition or season, a figure Outlier doesn't read). from: since when it is asked for; ready: since when
    // the league has been there (Ready), for the dots' names are asked for anew after each read of it
    internal static Dots Take(KeyFindings.Scatter sc, string line, float from, float ready, float now)
    {
        var (fx, fy) = (EveryoneRule.On(sc.XLabel), EveryoneRule.On(sc.YLabel));
        if (fx == null || fy == null) return Keep(sc, "a figure Outlier doesn't read");
        if (!EveryoneRule.Here(line, "")) return Keep(sc, "another season");
        League.Want();
        if (!Ready) return League.Failed || now - from > LeagueCap ? Keep(sc, "the league is not read") : Dots.Wait;
        if (!EveryoneRule.Here(line, League.Competition)) return Keep(sc, "another competition");
        var marked = sc.Points.Where(p => p.Own).ToList();
        if (marked.Any(p => string.IsNullOrEmpty(p.Player)) && now - ready < NameCap) return Dots.Wait;
        Fresh();

        var ours = new Dictionary<string, KeyFindings.SPt>();
        foreach (var p in marked) if (!string.IsNullOrEmpty(p.Player)) ours[p.Player] = p;
        var dots = new List<KeyFindings.SPt>(_all.Count + 4); var said = new List<string>(); int mine = 0;
        void Dot(One m, bool own)
        {
            float x = EveryoneRule.At(fx, sc.XLabel, m.V), y = EveryoneRule.At(fy, sc.YLabel, m.V);
            if (float.IsNaN(x) || float.IsNaN(y)) return;
            dots.Add(new KeyFindings.SPt { V = new Vector2(x, y), Own = own, At = -1, Man = m });
            if (!own) return;
            mine++;
            if (said.Count < 5) said.Add($"{ours[m.Name].V.x:0.##}/{x:0.##} {ours[m.Name].V.y:0.##}/{y:0.##}");
        }
        // ours first, also those with too few minutes to be compared with: FM shows them, and the page is about them
        var placed = new HashSet<string>();
        foreach (var q in Squad.Players) if (ours.TryGetValue(q.Name, out var p) && placed.Add(q.Name)) Dot(new One { Name = q.Name, Team = p.Team ?? "", Raw = q.Raw, V = q.Values }, true);
        bool Placed(One m) => placed.Contains(m.Name) && (string.IsNullOrEmpty(ours[m.Name].Team) || League.TeamKey(m.Team) == League.TeamKey(ours[m.Name].Team));
        foreach (var m in _all) if (!Placed(m)) Dot(m, false);
        if (dots.Count < EveryoneRule.Fewest || marked.Count > 0 && mine == 0) return Keep(sc, $"{dots.Count} players have both figures, {mine} of our {marked.Count}");

        if (_took++ < 24)
            Out.Line($"everyone: '{sc.YLabel}' against '{sc.XLabel}': {dots.Count} players for FM's {sc.Points.Count}, {mine} of our {marked.Count} marked; ours, across and up, FM's/Outlier's: {string.Join(", ", said)}");
        sc.Points.Clear(); sc.Points.AddRange(dots);
        sc.XR = new(dots.Min(d => d.V.x), dots.Max(d => d.V.x)); sc.YR = new(dots.Min(d => d.V.y), dots.Max(d => d.V.y));
        sc.XM = dots.Average(d => d.V.x); sc.YM = dots.Average(d => d.V.y);
        sc.All = EveryoneRule.Line(League.Competition, dots.Count, EveryoneRule.Who(dots.ConvertAll(d => d.Man.V), _ => 0f), League.MinMinutes, fx.League || fy.League);
        return Dots.All;
    }

    private static Dots Keep(KeyFindings.Scatter sc, string why)
    {
        if (_notes++ < 30) Out.Line($"everyone: '{sc.YLabel}' against '{sc.XLabel}' stays as FM gives it: {why}");
        return Dots.FMs;
    }
}
