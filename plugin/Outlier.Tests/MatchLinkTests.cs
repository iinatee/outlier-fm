using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;

// Runner 29 Dec 2026 on 0.52.0: a click on a result under Latest Results on the Premier League's overview did nothing
public class MatchLinkTests
{
    private const string Raw = "\u0001fixture:7\u00021 - 2\u0001";

    [Fact]
    public void AScoreIsReadWithItsLinkAlone()
    {
        Assert.Equal((Raw, "1 - 2"), (MatchLinkRule.Of(Raw).Raw, MatchLinkRule.Of(Raw).Name));
        Assert.Equal(Raw, MatchLinkRule.Of("a.e.t. " + Raw + " (p)").Raw);
        foreach (string none in new[] { null, "", "1 - 2", "\u0002", "\u0001x\u0002", "\u0001x\u0002\u0001" }) Assert.False(MatchLinkRule.Of(none).Is);
    }

    private static IEnumerable<Bx> All(Bx b) => new[] { b }.Concat((b.Kids ?? new List<Bx>()).SelectMany(All));
    private static int Presses(Bx page) => All(page).Count(b => b.Do?.StartsWith(MatchLinkRule.Do) == true && b.Lit);
    private static int Links(Bx page) => All(page).Count(b => b.Text != null && b.Link?.Raw.Contains("fixture:7") == true);

    [Fact]
    public void EveryResultOnAnOverviewOpensItsMatchAndNoFixtureDoes()
    {
        int seen = 0;
        foreach (var f in new[] { Comps.League(), Comps.Cup(), Comps.Knockout() })
        {
            var page = CompSitePlan.Build(f, 2061, 889);
            var said = All(page).Where(b => b.TipTitle != null && b.Tip != null && b.Tip.Any(t => t.Item1 == "Played")).ToList();
            foreach (var row in said) Assert.Equal((1, 1), (Presses(row), Links(row)));
            foreach (var row in All(page).Where(b => b.Tip != null && b.Tip.Any(t => t.Item1 == "Kick-off"))) Assert.Equal(0, Presses(row));
            seen += said.Count;
        }
        Assert.True(seen > 0);
    }

    [Fact]
    public void ATiePlayedOpensItsMatchOnBothOfACupsPages()
    {
        var f = Comps.Knockout(); int with = 0;
        foreach (var q in f.Rounds.SelectMany(r => r.Ties).Where(q => q.Over)) { q.Link = Comps.Linked(q.Main); with++; }
        if (with > 0) Assert.True(Presses(CompSitePlan.Build(f, 2061, 889)) > 0);
        var late = Comps.Rounds().Single(r => r.Item1 == "late").Item2;
        var page = CompTiesPlan.Ties(late, 1384, 800);
        Assert.Equal(late.F.Rounds[0].Ties.Count(q => q.Over), Presses(page)); Assert.Equal(Presses(page), Links(page));
        Assert.Equal(CompTiesPlan.Played(late.F).Sum(d => d.Games.Count), Presses(CompTiesPlan.Results(late, 630, 860)));
    }

    [Fact]
    public void TheTablesListsAndLastMatchOpenTheirs()
    {
        var near = Comps.Tables().Single(x => x.Item1 == "near").Item2;
        Assert.True(Presses(CompTablePlan.Table(near, 1384, 800)) >= 30);
        Assert.True(Presses(CompTablePlan.Lists(near, 630, 860)) > 0);
        foreach (var g in near.F.Games) g.Link = new Named();
        Assert.Equal(0, Presses(CompTablePlan.Table(near, 1384, 800)) + Presses(CompTablePlan.Lists(near, 630, 860)));
    }

    // FM's own link opens it at the mouse's release: pressed by its number only when nothing has come of that, and never twice
    [Fact]
    public void AMatchIsNotOpenedTwice()
    {
        var p = new MatchPress();
        Assert.True(p.Down(Raw, 10f));
        Assert.Equal(MatchPress.Turn.Wait, p.Look(10.1f, true));
        Assert.True(p.Opened(10.2f));
        Assert.Equal(MatchPress.Turn.Wait, p.Look(12f, false));
        Assert.False(p.Down(Raw, 10.3f));                     // FM's link was first to hear of the press
        Assert.True(p.Down(Raw, 20f));
        Assert.Equal(MatchPress.Turn.Wait, p.Look(22f, true));       // held down: not yet
        Assert.Equal(MatchPress.Turn.Wait, p.Look(22.2f, false));
        Assert.Equal(MatchPress.Turn.Press, p.Look(22.5f, false));
        Assert.True(p.Ours);
        Assert.False(p.Down(Raw, 22.6f));
        Assert.Equal(MatchPress.Turn.Wait, p.Look(23f, false));
        Assert.Equal(MatchPress.Turn.Over, p.Look(24.1f, false));
        Assert.False(p.On);
    }
}
