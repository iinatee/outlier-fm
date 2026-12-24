using System;
using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;

// Shots put together from FM's counts by area and by player (MatchShots.cs)
public class MatchShotsTests
{
    private sealed class Side
    {
        public readonly (int N, double Xg)[] Areas = new (int, double)[13]; public readonly bool[] Told = Enumerable.Repeat(true, 13).ToArray(); public readonly List<NowMan> Men = new(); public readonly ShotLog Log = new();
        public Side(params int[] nos) { foreach (int n in nos) { var m = new NowMan { No = n }; m.V[NowRule.Shot] = m.V[NowRule.OnGoal] = m.V[NowRule.Xg] = 0; Men.Add(m); } }
        public NowMan M(int no) => Men.First(m => m.No == no);
        public void Area(int cell, double xg) => Areas[cell] = (Areas[cell].N + 1, Math.Round(Areas[cell].Xg + xg, 3));
        public void Man(int no, double xg, int how = 0) { var m = M(no); m.V[NowRule.Shot]++; m.V[NowRule.Xg] = Math.Round(m.V[NowRule.Xg] + xg, 3); if (how > 0) m.V[NowRule.OnGoal]++; if (how == 2) m.Goals++; }
        public bool Look(int minute, Func<NowMan, List<int>> goals = null) => Log.Look(minute, Areas, Told, Men, goals);
    }

    [Fact]
    public void AShotIsHisWhoseFiguresGrowByTheSame()
    {
        var s = new Side(7, 9, 10); s.Look(1); s.Area(4, .171); s.Man(9, .171, 1); Assert.True(s.Look(12)); var q = Assert.Single(s.Log.All); Assert.Equal((9, 4, 12, true, false), (q.No, q.Cell, q.Minute, q.OnGoal, q.Goal)); Assert.Equal(.171, q.Xg, 3); Assert.False(s.Look(13));
        // the area is read before the man, and another time the man before the area
        s.Area(10, .034); s.Look(20); Assert.Equal(0, s.Log.All[^1].No); s.Man(10, .034); Assert.True(s.Look(21)); Assert.Equal((10, 20), (s.Log.All[^1].No, s.Log.All[^1].Minute));
        s.Man(9, .31, 2); s.Look(40); Assert.Equal(2, s.Log.All.Count); s.Area(3, .31); s.Look(41, m => m.No == 9 ? new() { 39 } : new()); Assert.Equal((9, 39, true), (s.Log.All[^1].No, s.Log.All[^1].Minute, s.Log.All[^1].Goal)); Assert.False(s.Log.All[0].Goal);
    }

    [Fact]
    public void WhatCouldBeEithersHasNoName()
    {
        var s = new Side(7, 9); s.Look(1); s.Area(4, .05); s.Area(6, .05); s.Man(7, .05); s.Man(9, .05); s.Look(10); Assert.Equal(2, s.Log.All.Count); Assert.All(s.Log.All, q => Assert.Equal(0, q.No));
        s.Area(3, .2); s.Man(7, .2); s.Look(11); Assert.Equal(3, s.Log.All.Count); Assert.All(s.Log.All.Take(2), q => Assert.Equal(0, q.No));
    }

    [Fact]
    public void TwoAtOnceAreToldApartByTheirXg()
    {
        var s = new Side(7, 9, 10); s.Look(1); s.Area(4, .05); s.Area(4, .3); s.Man(7, .05); s.Man(9, .3, 2); s.Look(10); Assert.Equal(new[] { (7, .05), (9, .3) }, s.Log.All.OrderBy(q => q.No).Select(q => (q.No, Math.Round(q.Xg, 3)))); Assert.All(s.Log.All, q => Assert.False(q.Mean)); Assert.True(s.Log.All.Single(q => q.No == 9).Goal);
        s.Area(1, .02); s.Area(6, .11); s.Man(10, .02); s.Man(10, .11, 1); s.Look(20); Assert.Equal(2, s.Log.All.Count(q => q.No == 10)); Assert.All(s.Log.All.Where(q => q.No == 10), q => { Assert.True(q.Unsure); Assert.False(q.OnGoal); });      // one of the two was on target: which is not said
    }

    [Fact]
    public void WhatWasTakenBeforeWeLookedHasNoMinute()
    {
        var s = new Side(7, 9); s.Area(4, .3); s.Man(9, .3, 2); s.Look(35); Assert.Equal((-1, 9), (s.Log.All[0].Minute, s.Log.All[0].No)); s.Look(36, _ => new() { 21 }); Assert.Equal(21, s.Log.All[0].Minute);
    }

    [Fact]
    public void AreasThatHaventAnsweredSayNothingAndACountWaitsForItsXg()
    {
        var s = new Side(9); s.Told[4] = false; s.Areas[4] = (3, .3); s.Look(1); Assert.Empty(s.Log.All); s.Told[4] = true; s.Areas[4] = (0, 0); s.Look(2);
        s.Areas[4] = (1, 0); s.Look(3); Assert.Empty(s.Log.All); s.Areas[4] = (1, .12); s.Look(4); Assert.Equal(.12, Assert.Single(s.Log.All).Xg, 3);
        s.Areas[4] = (0, 0); for (int i = 0; i < 5; i++) s.Look(5); Assert.Single(s.Log.All); s.Look(6); Assert.Empty(s.Log.All);      // taken back, not only not there for a moment
    }

    [Fact]
    public void AWholeMatchAddsUpAndNobodyHasAShotThatIsntHis()
    {
        int named = 0, all = 0;
        for (int seed = 0; seed < 60; seed++)
        {
            var r = new Random(seed); var s = new Side(1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11); s.Look(1); var truth = new List<(int No, int Cell, double Xg, bool Goal)>(); var late = new Queue<Action>();
            for (int minute = 2; minute <= 90; minute++)
            {
                while (late.Count > 0) late.Dequeue()();
                if (r.NextDouble() < .2) for (int k = r.Next(8) == 0 ? 2 : 1; k > 0; k--) { int no = r.Next(5, 12), cell = r.Next(13), how = r.Next(8) switch { 0 => 2, < 4 => 1, _ => 0 }; double xg = Math.Round(.005 + r.NextDouble() * r.NextDouble() * .6, 3); truth.Add((no, cell, xg, how == 2)); if (r.Next(2) == 0) { s.Area(cell, xg); late.Enqueue(() => s.Man(no, xg, how)); } else { s.Man(no, xg, how); late.Enqueue(() => s.Area(cell, xg)); } }
                s.Look(minute);
            }
            while (late.Count > 0) late.Dequeue()(); s.Look(90); s.Look(90); Assert.Equal(truth.Count, s.Log.All.Count); Assert.Equal(truth.Sum(q => q.Xg), s.Log.All.Sum(q => q.Xg), 2);
            foreach (var g in s.Log.All.Where(q => q.No > 0).GroupBy(q => (q.No, q.Cell))) { int real = truth.Count(q => (q.No, q.Cell) == g.Key); if (g.Count() > real) wrong++; }
            foreach (var m in s.Men) Assert.True(s.Log.All.Count(q => q.No == m.No && q.Goal) <= m.Goals); named += s.Log.All.Count(q => q.No > 0); all += truth.Count;
        }
        Assert.True(named > all * .95, $"{named} of {all} have a name"); Assert.True(wrong <= all * .005, $"{wrong} of {all} are another man's");
    }
    [Fact]
    public void AMatchHalfOverAsWeComeIsReadInAMoment()
    {
        var r = new Random(5); var s = new Side(1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14); for (int i = 0; i < 26; i++) { double xg = Math.Round(.005 + r.NextDouble() * .2, 3); s.Area(r.Next(13), xg); s.Man(r.Next(4, 14), xg, r.Next(3)); }
        var t = System.Diagnostics.Stopwatch.StartNew(); s.Look(70); Assert.True(t.ElapsedMilliseconds < 400, t.ElapsedMilliseconds + " ms"); Assert.Equal(26, s.Log.All.Count); t.Restart(); for (int i = 0; i < 200; i++) s.Look(70); Assert.True(t.ElapsedMilliseconds < 200, t.ElapsedMilliseconds + " ms for 200 looks at the same");
    }
    private int wrong;
}
