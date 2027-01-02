using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// Puts the match engine's spots (ShotMemory.cs) on the shots the maps draw (ShotLog, MatchShots.cs). The engine doesn't say which side is the home one, which way round
// its pitch is, or whether a penalty is noted as a shot too. So every way of reading it is held against FM's own count by area: a spot is only used where the shots of
// both sides lie in exactly the areas FM has counted them in, and where no other way of reading it would put one somewhere else. What doesn't fit gets no spot, and is
// drawn as a shot of its area. A shot the engine has noted before FM counts it waits, so none is shown early. A spot once given stays. No Unity or FM types
// (tests: ShotFitTests.cs)
internal sealed class ShotFit
{
    internal const float Near = 0.6f;                                         // metres a spot may lie over the edge of FM's area: where two meet, FM may have rounded another way
    internal const float Most = 42;                                            // and how far out one may be: nearer the middle it isn't certain which goal was meant
    internal readonly record struct Way(int Home, int Away, bool Turned, bool Kicks);
    private readonly List<EngineShot> _all = new(); private readonly HashSet<(int, int, float, float)> _had = new(); private readonly Dictionary<(int Side, int Man), int> _who = new();
    internal long Which; internal float Wide, Long; internal int Ways, Given; internal Way? Sure; private bool? _turned;       // _turned: as the matches before have shown it

    // What the engine has noted by now. FM may begin its notes anew in the middle of a match (a break): what was there stays
    internal void Take(long which, float wide, float @long, IEnumerable<EngineShot> shots)
    {
        if (which != Which) { Which = which; _all.Clear(); _had.Clear(); _who.Clear(); Sure = null; Ways = Given = 0; } Wide = wide; Long = @long; foreach (var s in shots) if (_had.Add((s.Side, s.Slice, s.X, s.Y))) _all.Add(s);
    }

    // True: a shot has got its spot. least: how many shots there must be for it to be believed (a page of a match that is over may be another match's)
    internal bool Place(IReadOnlyList<NowShot> home, IReadOnlyList<NowShot> away, int least = 1)
    {
        if (Long <= 0 || home.Count + away.Count < least || !home.Concat(away).Any(q => !q.Exact)) return false;
        var sides = _all.Select(s => s.Side).Distinct().OrderBy(s => s).ToList(); if (sides.Count is 0 or > 2) return false; int a = sides[0], b = sides.Count > 1 ? sides[1] : -1;
        var fits = new List<(Way W, List<(NowShot Q, EngineShot S, float Across, float Down)> L)>();
        foreach (var (h, w) in new[] { (a, b), (b, a) }) foreach (bool turned in new[] { false, true }) foreach (bool kicks in new[] { false, true })
        {
            if (_turned is { } known && known != turned || kicks && !_all.Exists(s => s.Kind == ShotMemory.Kick)) continue; var way = new Way(h, w, turned, kicks);
            if (Pairs(home, h, way) is { } x && Pairs(away, w, way) is { } y) { x.AddRange(y); fits.Add((way, x)); }
        }
        Ways = fits.Count; if (fits.Count == 0) return false; var one = fits[0].L; bool any = false;
        bool clear = fits.All(f => f.W.Turned == fits[0].W.Turned && f.W.Home == fits[0].W.Home); if (clear) { Sure = fits[0].W; if (one.Count(q => Lopsided(q.Q.Cell)) >= 3) _turned ??= fits[0].W.Turned; }
        // who the engine's men are, from the shots there is no doubt about
        if (clear) foreach (var q in one) if (q.Q.No > 0 && Same(q.Q, home, away).Count == 1) _who[(q.S.Side, q.S.Man)] = q.Q.No;
        foreach (var p in one)
        {
            if (p.Q.Exact || fits.Any(f => f.L.Find(o => o.Q == p.Q) is var o && (o.Q == null || Math.Abs(o.Across - p.Across) > 0.01f || Math.Abs(o.Down - p.Down) > 0.01f))) continue; var q = p;
            // several men's in one area that were counted together: only where the engine's man tells them apart
            var with = Same(p.Q, home, away); if (with.Count > 1 && with.Select(o => o.No).Distinct().Count() > 1) { var theirs = one.Where(o => with.Contains(o.Q)).ToList(); var his = theirs.Where(o => _who.GetValueOrDefault((o.S.Side, o.S.Man)) == p.Q.No).ToList(); if (p.Q.No == 0 || his.Count != with.Count(o => o.No == p.Q.No)) continue; q = his[with.Where(o => o.No == p.Q.No).ToList().IndexOf(p.Q)]; }
            if (q.Down > Most) continue; p.Q.Across = q.Across; p.Q.Down = q.Down; Given++; any = true;
        }
        return any;
    }

    // An area that isn't the same one seen in a mirror
    private static bool Lopsided(int cell) => cell is not (3 or 4 or 12);
    private static List<NowShot> Same(NowShot q, IReadOnlyList<NowShot> home, IReadOnlyList<NowShot> away) => (home.Contains(q) ? home : away).Where(o => o.Cell == q.Cell && o.Step == q.Step).ToList();

    // The first as many of the engine's as FM has counted, each with one of those of the area it lies in, the earlier with the earlier; null: they don't go together
    private List<(NowShot, EngineShot, float, float)> Pairs(IReadOnlyList<NowShot> shots, int side, Way way)
    {
        var l = new List<(NowShot, EngineShot, float, float)>(); if (shots.Count == 0) return l; if (side < 0) return null;
        var of = _all.Where(s => s.Side == side && (way.Kicks || s.Kind == ShotMemory.Shot)).OrderBy(s => s.Slice).ThenBy(s => s.Key).Take(shots.Count).Select(s => (S: s, At: ShotMemory.Drawn(s, Wide, Long, way.Turned))).ToList(); if (of.Count < shots.Count) return null;
        var left = shots.OrderBy(q => q.Step).ToList();
        foreach (float over in new[] { 0, Near })
            foreach (var q in left.ToList()) { int i = of.FindIndex(s => In(s.At.Across, s.At.Down, q.Cell, over)); if (i < 0) continue; l.Add((q, of[i].S, of[i].At.Across, of[i].At.Down)); of.RemoveAt(i); left.Remove(q); }
        return left.Count == 0 ? l : null;
    }
    private static bool In(float across, float down, int cell, float over)
    {
        across = Math.Clamp(across, 0, 67.99f); down = Math.Max(0, down); var c = LastMatchPlan.Cells[cell]; float end = cell == LastMatchPlan.Cells.Length - 1 ? 200 : c.Y + c.H; return across >= c.X - over && across < c.X + c.W + over && down >= c.Y - over && down < end + over;
    }
}
