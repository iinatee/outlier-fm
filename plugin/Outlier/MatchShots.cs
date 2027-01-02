using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// One shot, as it was seen to come. Cell: FM's area (LastMatchPlan.Cells). No: who took it, 0 while that isn't certain. Minute: -1 where it had been taken before we
// looked. Mean: its xG is the mean of a few that came at once. Unsure: he had several at once and FM only says how many went in. Across, Down: its exact spot in metres,
// from their left and from the goal line, where it is known (ShotFit.cs)
internal sealed class NowShot { public int Minute, No, Cell, Step; public double Xg; public bool OnGoal, Goal, Mean, Unsure; public float Across = float.NaN, Down = float.NaN; public bool Exact => !float.IsNaN(Across); }

// Every shot of one side, put together as it happens. FM never gives them one by one: it counts them by thirteen areas (how many, and their xG together) and by player
// (the same two). Both grow by the same xG with a shot, so what an area has got more is whose figures have got the same more. The two are read a few seconds apart, so
// what doesn't fit yet waits; and what could be one man's as well as another's stays without a name. No Unity or FM types (tests: MatchShotsTests.cs)
internal sealed class ShotLog
{
    private const double Near = 0.0021;                                       // two sums that FM rounds to thousandths
    private const int Patient = 6;                                            // looks: how long a count may stand without its xG, or lower than it was
    public readonly List<NowShot> All = new();
    private readonly int[] _wait = new int[LastMatchPlan.Cells.Length], _less = new int[LastMatchPlan.Cells.Length]; private int _step; private long _sig;

    private static double Of(double v) => v > 0 ? v : 0;

    // One look at FM's figures. told: which areas FM has answered for; goals: the minutes a man scored in, as far as they are known. True: something has changed
    public bool Look(int minute, IReadOnlyList<(int N, double Xg)> areas, IReadOnlyList<bool> told, IReadOnlyList<NowMan> men, Func<NowMan, List<int>> goals = null)
    {
        _step++; bool changed = false; bool before = _step == 1 && minute > 2;
        for (int c = 0; c < areas.Count; c++)
        {
            if (!told[c]) continue; var here = All.Where(q => q.Cell == c).ToList(); int more = areas[c].N - here.Count;
            if (more == 0) { _wait[c] = _less[c] = 0; continue; }
            if (more < 0)
            {
                // taken back by FM
                _wait[c] = 0; if (++_less[c] < Patient) continue; _less[c] = 0; foreach (var q in here.OrderBy(q => q.No == 0 ? 0 : 1).ThenByDescending(q => q.Step).Take(-more)) All.Remove(q); changed = true; continue;
            }
            _less[c] = 0; double xg = Of(areas[c].Xg) - here.Sum(q => q.Xg); if (xg < 0.0005 && ++_wait[c] < Patient) continue; _wait[c] = 0;
            for (int i = 0; i < more; i++) All.Add(new NowShot { Cell = c, Minute = before ? -1 : Math.Max(1, minute), Step = _step, Xg = Of(xg) / more, Mean = more > 1 });
            changed = true;
        }
        // whose they are is only gone into again where a figure is another one than at the last look
        long sig = All.Count; foreach (var m in men) sig = sig * 31 + HashCode.Combine(m.No, m.V[NowRule.Shot], m.V[NowRule.Xg]); if (changed || sig != _sig) { _sig = sig; changed |= Named(men); } foreach (var m in men) changed |= Ended(m, goals); return changed;
    }

    private List<NowShot> His(int no) => All.Where(q => q.No == no).ToList();

    private bool Named(IReadOnlyList<NowMan> men)
    {
        bool any = false; if (!All.Exists(q => q.No == 0)) return false;
        for (int round = 0; round < 12; round++)
        {
            var open = All.Where(q => q.No == 0).ToList(); if (open.Count == 0) break;
            var left = new List<(NowMan M, int N, double Xg)>(); foreach (var m in men) { if (m.No <= 0) continue; var his = His(m.No); int n = (int)Of(m.V[NowRule.Shot]) - his.Count; if (n > 0) left.Add((m, n, Of(m.V[NowRule.Xg]) - his.Sum(q => q.Xg))); }
            if (left.Count == 0) break;
            // every way in which the open ones can be a man's: as many as he is short of, with the xG he is short of. An area's that came at once go together
            var ways = new List<(NowMan M, List<NowShot> L)>(); var parts = open.GroupBy(q => q.Mean ? (q.Cell, q.Step) : (-1, All.IndexOf(q))).Select(g => g.ToList()).ToList(); if (parts.Count > 16) parts = parts.OrderByDescending(p => p[0].Step).Take(16).ToList();
            foreach (var (m, n, xg) in left)
            {
                var l = new List<NowShot>(); int found = 0;
                void Try(int at, int need, double sum)
                {
                    if (found > 3) return; if (need == 0) { if (Math.Abs(sum - xg) <= Near) { found++; ways.Add((m, new List<NowShot>(l))); } return; }
                    for (int i = at; i < parts.Count; i++) { var p = parts[i]; double x = p.Sum(q => q.Xg); if (p.Count > need || sum + x > xg + Near) continue; l.AddRange(p); Try(i + 1, need - p.Count, sum + x); l.RemoveRange(l.Count - p.Count, p.Count); }
                }
                if (xg > 0.0005 && n <= 6) Try(0, n, 0);
            }
            var sure = ways.Where(a => !ways.Exists(b => !ReferenceEquals(a.L, b.L) && (a.M == b.M || a.L.Intersect(b.L).Any()))).ToList(); bool did = false;
            foreach (var (m, l) in sure) { foreach (var q in l) q.No = m.No; did = true; }
            // several of one area that came at once, and only one set of men who took them
            if (!did) foreach (var p in parts.Where(p => p.Count > 1))
            {
                var sets = new List<List<(NowMan M, int N, double Xg)>>(); var s = new List<(NowMan, int, double)>(); double all = p.Sum(q => q.Xg);
                void Try(int at, int need, double sum) { if (sets.Count > 1) return; if (need == 0) { if (Math.Abs(sum - all) <= Near) sets.Add(new(s)); return; } for (int i = at; i < left.Count; i++) { if (left[i].N > need || !(left[i].Xg > 0.0005) || sum + left[i].Xg > all + Near) continue; s.Add(left[i]); Try(i + 1, need - left[i].N, sum + left[i].Xg); s.RemoveAt(s.Count - 1); } }
                Try(0, p.Count, 0); if (sets.Count != 1) continue; int k = 0; foreach (var (m, n, xg) in sets[0]) for (int i = 0; i < n; i++) { var q = p[k++]; q.No = m.No; q.Xg = xg / n; q.Mean = n > 1; } did = true; break;
            }
            // only one man is short of any, and of exactly as many as there are
            if (!did && left.Count == 1 && left[0].N == open.Count && Math.Abs(open.Sum(q => q.Xg) - left[0].Xg) <= Near * open.Count) { foreach (var q in open) q.No = left[0].M.No; did = true; }
            if (!did) break; any = true;
        }
        return any;
    }

    // What came of a man's: FM counts his goals and his shots on target, and the one that has just been counted was his last. Not while
    // one of his is still to come: the goal may be that one
    private bool Ended(NowMan m, Func<NowMan, List<int>> goals)
    {
        var his = His(m.No); if (m.No <= 0 || his.Count == 0 || his.Count != (int)Of(m.V[NowRule.Shot])) return false; bool changed = false;
        void Set(int want, Func<NowShot, bool> on, Action<NowShot, bool> set)
        {
            int more = want - his.Count(on); if (more == 0) return;
            if (more < 0) { foreach (var q in his.Where(on).OrderByDescending(q => q.Step).Take(-more)) { set(q, false); changed = true; } return; }
            var l = his.Where(q => !on(q)).OrderByDescending(q => q.Step).ToList(); if (l.Count > more && l[more - 1].Step == l[more].Step) { int at = l[more].Step; foreach (var q in l.Where(q => q.Step == at)) if (!q.Unsure) q.Unsure = changed = true; l = l.Where(q => q.Step > at).ToList(); }
            foreach (var q in l.Take(more)) { set(q, true); changed = true; }
        }
        Set(Math.Max(0, m.Goals), q => q.Goal, (q, on) => { q.Goal = on; if (on) q.OnGoal = true; });
        Set(Math.Max(his.Count(q => q.Goal), (int)Of(m.V[NowRule.OnGoal])), q => q.OnGoal, (q, on) => { if (on || !q.Goal) q.OnGoal = on; });
        // all of his that aren't certain are settled once the numbers leave no choice
        if (his.Exists(q => q.Unsure) && (int)Of(m.V[NowRule.OnGoal]) == his.Count(q => q.OnGoal) && Math.Max(0, m.Goals) == his.Count(q => q.Goal)) { foreach (var q in his) q.Unsure = false; changed = true; }
        if (goals?.Invoke(m) is { } at2 && his.Where(q => q.Goal).OrderBy(q => q.Step).ToList() is var g && g.Count == at2.Count) { at2.Sort(); for (int i = 0; i < g.Count; i++) if (at2[i] > 0 && g[i].Minute != at2[i]) { g[i].Minute = at2[i]; changed = true; } }
        return changed;
    }
}
