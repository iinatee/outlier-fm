using System;
using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;

// The report of a match that is over (MatchPastRule, MatchGridPast): what is made of what FM keeps of it, and the page with all of it and with less.
public class MatchPastTests
{
    private static IEnumerable<Bx> All(Bx b) => (b.Kids ?? new()).SelectMany(k => new[] { k }.Concat(All(k)));
    private static PastMan M(int no, double what = 0, double at = double.NaN, double km = 9) { var m = new PastMan { What = what, At = at }; m.S.No = no; m.S.V[NowRule.Km] = km; return m; }
    private static List<PastPlace> Eleven() => Enumerable.Range(1, 11).Select(i => new PastPlace { No = i, Pos = i, Mark = 7 }).ToList();
    private static NowEvent E(int at, NowKind kind, string who, bool home = true) => new() { Minute = at, Kind = kind, Who = who, Home = home };

    [Fact]
    public void WhoBeganIsWhomFMsLineUpHas()
    {
        var men = Enumerable.Range(1, 11).Select(i => M(i)).ToList(); men[3].What = 2; men[3].At = 61; men.Add(M(14, 1, 61)); men.Add(M(15, 1)); men.Add(M(16, 0, double.NaN, 0)); men.Add(M(17, 7, 80));
        var (began, unsaid) = PastRule.Sort(men, Eleven()); Assert.Equal(Enumerable.Range(1, 11), began.OrderBy(n => n)); Assert.Equal(new[] { 15 }, unsaid);
        Assert.Equal(61, men[3].S.Off); Assert.Equal(61, men[11].S.On); Assert.True(double.IsNaN(men[12].S.On)); Assert.True(men[14].S.Hurt); Assert.Equal(7, men[0].S.Rating);
    }

    // FM's line-up isn't there: those of whom it doesn't say that they came on, and never more than eleven
    [Fact]
    public void WithoutALineUpItIsThoseWhoPlayedAndDidNotComeOn()
    {
        var men = Enumerable.Range(1, 11).Select(i => M(i)).ToList(); men.Add(M(12, 1, 70)); men.Add(M(13, 0, double.NaN, 0)); Assert.Equal(Enumerable.Range(1, 11), PastRule.Sort(men, new List<PastPlace>()).Began.OrderBy(n => n));
        men.Add(M(18)); var (began, unsaid) = PastRule.Sort(men, new List<PastPlace>()); Assert.Equal(11, began.Count); Assert.Equal(new[] { 18 }, unsaid);
        Assert.Empty(PastRule.Sort(new List<PastMan>(), new List<PastPlace>()).Began);
    }

    [Fact]
    public void OfFMsListsTheFullestIsTaken()
    {
        var a = new List<NowEvent> { E(10, NowKind.Goal, "A") }; var b = new List<NowEvent> { E(10, NowKind.Goal, "A"), E(20, NowKind.Yellow, "B"), E(-1, NowKind.Goal, "C") }; var c = new List<NowEvent> { E(5, NowKind.Yellow, "A"), E(6, NowKind.Yellow, "B"), E(7, NowKind.Yellow, "C") };
        Assert.Equal(new[] { 10, 20 }, PastRule.Fullest(new[] { c, a, b }).Select(e => e.Minute)); Assert.Empty(PastRule.Fullest(Array.Empty<List<NowEvent>>()));
    }

    [Fact]
    public void OneListForBothIsPartedByTheNames()
    {
        var both = new[] { E(10, NowKind.Goal, "Here"), E(20, NowKind.Goal, "There"), E(30, NowKind.Own, "There"), E(40, NowKind.Goal, "Both"), E(50, NowKind.Goal, "Nobody") }; string[] ours = { "Here", "Both" }, theirs = { "There", "Both" };
        Assert.Equal(new[] { 10, 30 }, PastRule.Of(true, both, ours, theirs).Select(e => e.Minute)); var o = PastRule.Of(false, both, theirs, ours); Assert.Equal(new[] { 20 }, o.Select(e => e.Minute)); Assert.False(o[0].Home);
    }

    [Fact]
    public void FiguresFMHasNotKeptAreLeftOut()
    {
        var p = new PastFacts(); double[] No() => Enumerable.Repeat(double.NaN, PastRule.Figures.Length).ToArray(); var h = No(); var a = No(); PastRule.Put(p, h, a); Assert.Empty(p.Figures);
        h[1] = 12; a[1] = 7; h[4] = 3; PastRule.Put(p, h, a); Assert.Equal(new[] { "Shots", "Corners" }, p.Figures.Select(f => f.Name)); Assert.True(double.IsNaN(p.Figures[1].Away));
        for (int i = 0; i < h.Length; i++) h[i] = a[i] = 0; PastRule.Put(p, h, a); Assert.Empty(p.Figures);
    }

    [Fact]
    public void TheThirdsAreOnePitch()
    {
        var p = new PastFacts(); PastRule.Thirds(p, new[] { 30, 45, 25 }, new[] { 25, 45, 30 }); Assert.Equal(new double[] { 30, 45, 25 }, p.Zones); Assert.True(p.Theirs.All(double.IsNaN));
        PastRule.Thirds(p, new[] { 30, 45, 25 }, new[] { 20, 40, 40 }); Assert.Equal(new double[] { 40, 40, 20 }, p.Theirs); PastRule.Thirds(p, null, null); Assert.True(p.Zones.All(double.IsNaN)); PastRule.Thirds(p, new int[3], new int[3]); Assert.True(p.Zones.All(double.IsNaN));
    }

    [Fact]
    public void LengthCrowdAndLegs()
    {
        Assert.Equal(90, PastRule.Length(new[] { E(NowRule.Minute("90+4"), NowKind.Goal, "A") }, 95)); Assert.Equal(120, PastRule.Length(new[] { E(104, NowKind.Goal, "A") }, 0)); Assert.Equal(120, PastRule.Length(Array.Empty<NowEvent>(), 118));
        Assert.Equal("22,384 there", PastRule.Crowd(22384)); Assert.Equal("", PastRule.Crowd(0)); Assert.Equal("", PastRule.Sum(3, 2, false)); Assert.Equal("3 - 2 over two legs", PastRule.Sum(3, 2, true)); Assert.Equal("", PastRule.Day(""));
    }

    // No panel on another, all of them on the page and every line whole: with all of it, with less and with nothing, in both shapes of screen
    [Fact]
    public void ThePageFitsWhateverFMHasKept()
    {
        var bad = new List<string>(); var pages = MatchPasts.Pages().Concat(new[] { 1690f, MatchGrid.ReportW }.SelectMany(w => new[] { ("bare", new PastFacts()), ("bare, settled", new PastFacts { Report = new BreakFacts { Over = true, Settled = true } }) }.Select(q => ($"{q.Item1} {w}", MatchGrid.Past(q.Item2, w, MatchGrid.ReportH)))));
        foreach (var (name, page) in pages)
        {
            Assert.Equal(MatchGrid.PastParts, page.Kids.Select(k => k.Key)); var up = page.Kids.Where(k => k.W > 0 && k.H > 0 && k.Key is not ("menu" or "hwide" or "awide")).ToList(); Assert.True(up.Count >= 5, name + ": " + up.Count);
            foreach (var a in up) { if (a.X < -1 || a.Y < -1 || a.X + a.W > page.W + 1 || a.Y + a.H > page.H + 1) bad.Add($"{name}: {a.Key} leaves the page"); foreach (var b in up) if (a != b && a.X + 1 < b.X + b.W && b.X + 1 < a.X + a.W && a.Y + 1 < b.Y + b.H && b.Y + 1 < a.Y + a.H) bad.Add($"{name}: {a.Key} on {b.Key}"); }
            foreach (var k in All(page).Where(k => !string.IsNullOrEmpty(k.Text) && !k.Wrap)) if ((k.Narrow ? HomePlan.Slim(k.Text, k.Size) : Sheet.Wide(k.Text, k.Size, k.Bold) / 1.04f) > k.W + 4.5f) bad.Add($"{name}: \"{k.Text}\" at {k.Size} in {k.W}");
        }
        Assert.True(bad.Count == 0, bad.Count + ":\n" + string.Join("\n", bad.Distinct().Take(20)));
    }

    [Fact]
    public void ButtonsAreThereOnlyWhereFMHasThem()
    {
        var p = MatchPasts.Facts(false); string[] Do() => All(MatchGrid.Past(p, MatchGrid.ReportW, MatchGrid.ReportH)).Select(b => b.Do).Where(d => d != null).ToArray();
        p.CanWatch = p.CanStats = p.CanLoad = true; Assert.Superset(new HashSet<string> { "goals", "goals:which", "fullstats", "load", "wide:h:net", "wide:a:heat" }, Do().ToHashSet());
        p.CanWatch = p.CanStats = p.CanLoad = false; Assert.DoesNotContain(Do(), d => d is "goals" or "goals:which" or "fullstats" or "load");
    }
}
