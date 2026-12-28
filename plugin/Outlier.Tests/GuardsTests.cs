using System;
using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;

// 0.8.0: the settle gate's and the failing-part stop's decisions (Guards.cs).
public class GuardsTests
{
    private const float Cap = 0.25f;
    private static readonly float[] Box = { 10, 20, 400, 300 };

    [Fact]
    public void ANewPanelWaitsOneFrameThenFadesWhenStill()
    {
        int still = 0;
        Assert.False(Guards.SettleStep(null, float.NaN, Box, 5f, ref still, 0f, Cap, out _));        // first look
        Assert.True(Guards.SettleStep(Box, 5f, Box, 5f, ref still, 0.017f, Cap, out var why));    // the same a frame later
        Assert.Equal("still", why);
    }

    [Fact]
    public void AMovingOrGrowingPanelIsHeld()
    {
        int still = 0;
        var moved = new float[] { 10, 48, 400, 300 };
        Assert.False(Guards.SettleStep(Box, 5f, moved, 5f, ref still, 0.03f, Cap, out _));
        var grown = new float[] { 10, 48, 400, 340 };
        Assert.False(Guards.SettleStep(moved, 5f, grown, 5f, ref still, 0.05f, Cap, out _));
        Assert.False(Guards.SettleStep(grown, 5f, grown, 45f, ref still, 0.07f, Cap, out _));      // its children grew
        Assert.True(Guards.SettleStep(grown, 45f, grown, 45f, ref still, 0.09f, Cap, out var why));
        Assert.Equal("still", why);
    }

    [Fact]
    public void HalfAUnitIsNotAMove()
    {
        int still = 0;
        var nudged = new float[] { 10.3f, 20.2f, 400.4f, 299.7f };
        Assert.True(Guards.SettleStep(Box, 5f, nudged, 5.3f, ref still, 0.02f, Cap, out _));
    }

    [Fact]
    public void ThePanelShowsAtTheCapEvenIfNeverStill()
    {
        int still = 0;
        var nan = new[] { float.NaN, float.NaN, float.NaN, float.NaN };
        Assert.False(Guards.SettleStep(null, float.NaN, nan, float.NaN, ref still, 0.1f, Cap, out _));
        Assert.True(Guards.SettleStep(nan, float.NaN, nan, float.NaN, ref still, 0.25f, Cap, out var why));
        Assert.Equal("cap: not laid out", why);
        still = 0;
        Assert.True(Guards.SettleStep(Box, 5f, new float[] { 10, 20, 410, 300 }, 5f, ref still, 0.3f, Cap, out why));
        Assert.Equal("cap: still moving", why);
    }

    [Fact]
    public void AZeroSizedBoxIsNotLaidOut()
    {
        int still = 0;
        var zero = new float[] { 0, 0, 0, 0 };
        Assert.False(Guards.SettleStep(zero, 0f, zero, 0f, ref still, 0.1f, Cap, out _));
    }

    [Fact]
    public void APartStopsOnlyAfterTheLimitWithinTheWindow()
    {
        var f = new Guards.FailCount(20, 30f);
        for (int i = 0; i < 19; i++) Assert.False(f.Add(i * 0.5f));
        Assert.True(f.Add(9.5f));
    }

    [Fact]
    public void IsolatedFailuresNeverStopAPart()
    {
        var f = new Guards.FailCount(20, 30f);
        for (int i = 0; i < 200; i++) Assert.False(f.Add(i * 2f));   // one every 2 s: 15 in any 30 s
    }

    // 0.8.1 (WTS idea 5): how solid a percentile is.
    [Theory]
    [InlineData(0, "too few peers")]
    [InlineData(4, "too few peers")]
    [InlineData(5, "small sample")]
    [InlineData(17, "small sample")]
    [InlineData(19, "small sample")]
    [InlineData(20, "")]
    [InlineData(450, "")]
    public void PeerGroupsUnderTwentyAreFlagged(int peers, string tag) => Assert.Equal(tag, Guards.SampleTag(peers));

    [Fact]
    public void ThePeerPhraseNamesCountLeagueMinutesAndTag()
    {
        Assert.Equal("17 goalkeepers in your league, Eredivisie (300+ min) \u00b7 small sample", Guards.PeerPhrase(17, "GK", "Eredivisie", true, 300));
        Assert.Equal("48 centre-backs in their league, Premier League (300+ min)", Guards.PeerPhrase(48, "CB", "Premier League", false, 300));
        Assert.Equal("30 wingers in your league (300+ min)", Guards.PeerPhrase(30, "W", "", true, 300));
        Assert.Equal("1 striker in your league (300+ min) \u00b7 too few peers", Guards.PeerPhrase(1, "ST", null, true, 300));
    }

    // The owner 22 Dec: "Analysis still states eredivise; what is the comparison shown?"
    [Fact]
    public void TheDataCaptionSaysWhoThePlayerIsAgainst()
    {
        Assert.Equal("DATA \u00b7 439 MIN \u00b7 AGAINST 50 CENTRE-BACKS IN YOUR LEAGUE (EREDIVISIE)", Guards.DataCaption("CB", "", 439, 50, "Eredivisie", true));
        Assert.Equal("439 MIN \u00b7 AGAINST 50 CENTRE-BACKS IN YOUR LEAGUE (EREDIVISIE)", Guards.DataCaption("CB", "", 439, 50, "Eredivisie", true, true));   // "DATA" beside it as a title
        Assert.Equal("ST MEASURES \u00b7 900 MIN \u00b7 AGAINST 40 ATTACKING MIDS IN YOUR LEAGUE (EREDIVISIE)", Guards.DataCaption("AM", "ST", 900, 40, "Eredivisie", true, true));
        Assert.Equal("DATA \u00b7 439 MIN \u00b7 AGAINST 48 CENTRE-BACKS IN THEIR LEAGUE (PREMIER LEAGUE)", Guards.DataCaption("CB", null, 439, 48, "Premier League", false));
        Assert.Equal("DATA \u00b7 ST MEASURES \u00b7 - MIN \u00b7 AGAINST 17 ATTACKING MIDS IN YOUR LEAGUE, SMALL SAMPLE", Guards.DataCaption("AM", "ST", -1, 17, "", true));
        // a long name says which league it is by itself
        Assert.Equal("DATA \u00b7 900 MIN \u00b7 AGAINST 40 STRIKERS IN CAMPEONATO BRASILEIRO S\u00c9RIE A", Guards.DataCaption("ST", "", 900, 40, "Campeonato Brasileiro S\u00e9rie A", false));
    }

    // The owner 23 Dec chose the profile's Performance Data "as drawn": the same as a sentence.
    [Fact]
    public void TheProfileSaysItAsASentence()
    {
        Assert.Equal("664 minutes, against 22 attacking mids in your league (Eredivisie)", Guards.ProfileCaption("AM", "", 664, 22, "Eredivisie", true));
        Assert.Equal("900 minutes, against 40 attacking mids in their league (Premier League), by ST measures", Guards.ProfileCaption("AM", "ST", 900, 40, "Premier League", false));
        Assert.Equal("Minutes not known, against 17 goalkeepers in your league (small sample)", Guards.ProfileCaption("GK", null, -1, 17, "", true));
        // under the minutes a score needs, that is said at the end of the line, and the sample isn't as well
        Assert.Equal("0 minutes, against 0 attacking mids in your league (Premier League)", Guards.ProfileCaption("AM", "", 0, 0, "Premier League", true, 300));
        Assert.Equal("300 minutes, against 0 attacking mids in your league (too few peers)", Guards.ProfileCaption("AM", "", 300, 0, "", true, 300));
        Assert.Equal("1 minute, against 40 strikers in Campeonato Brasileiro S\u00e9rie A", Guards.ProfileCaption("ST", "", 1, 40, "Campeonato Brasileiro S\u00e9rie A", false));
    }

    // The header has room for the best and the weakest measure beside it (Hover.FillSteps: 1,040 units, 6.9 a character here,
    // about 510 for the rest) for our league and for most others.
    [Theory]
    [InlineData("AM", "Eredivisie", true)] [InlineData("AM", "Premier League", false)] [InlineData("CB", "Sky Bet Championship", false)]
    public void TheDataCaptionLeavesRoomForTheTakeaway(string pos, string league, bool ours) =>
        Assert.True(40f + Guards.DataCaption(pos, "", 1439, 50, league, ours, true).Length * 6.9f + 460f <= 1040f);

    // 0.8.1 (WTS idea 6): the peer strip's places.
    [Fact]
    public void TheStripPutsPeersTheirMedianAndPlayerOnTheRange()
    {
        var peers = new float[] { 0f, 1f, 2f, 3f, 4f };
        Assert.True(Guards.Strip(peers, 4f, false, out var d, out var med, out var me));
        Assert.Equal(new[] { 0f, 0.25f, 0.5f, 0.75f, 1f }, d);
        Assert.Equal(0.5f, med);
        Assert.Equal(1f, me);
    }

    [Fact]
    public void LowerIsBetterTurnsTheStripRound()
    {
        var peers = new float[] { 0f, 1f, 2f, 3f, 4f };
        Assert.True(Guards.Strip(peers, 1f, true, out var d, out var med, out var me));
        Assert.Equal(1f, d[0]);
        Assert.Equal(0f, d[4]);
        Assert.Equal(0.5f, med);
        Assert.Equal(0.75f, me);    // fewer conceded than the median: right of it, the better side
    }

    [Fact]
    public void APlayerOutsideThePeersWidensTheRange()
    {
        var peers = new float[] { 2f, 2f, 3f, 4f, 4f };
        Assert.True(Guards.Strip(peers, 6f, false, out var d, out _, out var me));
        Assert.Equal(1f, me);
        Assert.Equal(0f, d[0]);
        Assert.Equal(0.5f, d[4], 0.001f);
    }

    [Fact]
    public void AMissingValueOrTooFewPeersOrOneValue()
    {
        var peers = new float[] { 1f, 1f, 1f, 1f, 1f };
        Assert.True(Guards.Strip(peers, float.NaN, false, out var d, out var med, out var me));
        Assert.Equal(-1f, me);
        Assert.All(d, x => Assert.Equal(0.5f, x));
        Assert.Equal(0.5f, med);
        Assert.False(Guards.Strip(new float[] { 1f, 2f, 3f, 4f }, 2f, false, out _, out _, out _));
        Assert.False(Guards.Strip(null, 2f, false, out _, out _, out _));
        Assert.True(Guards.Strip(new float[] { 1f, 2f, 3f, 4f, 5f }, float.NegativeInfinity, false, out _, out _, out me));
        Assert.Equal(-1f, me);
    }

    // The owner 27 Dec 2026: "Switch everything from mean to median"; "You can include both mean and median when the statistic is hovered"
    [Fact]
    public void TheMedianTheQuartersAndTheMeanOfAGraph()
    {
        var m = Guards.Middle(new float[] { 9f, 0f, 1f, 0f, 0f }).Value;      // most have little of it, one has much
        Assert.Equal((0.0, 0.0, 1.0, 2.0), (m.Low, m.Mid, m.High, m.Mean));
        m = Guards.Middle(new double[] { 4, 1, 3, 2 }).Value; Assert.Equal((1.75, 2.5, 3.25, 2.5), (m.Low, m.Mid, m.High, m.Mean));
        m = Guards.Middle(new float[] { 5f, float.NaN, float.PositiveInfinity }).Value; Assert.Equal((5.0, 5.0, 5.0, 5.0), (m.Low, m.Mid, m.High, m.Mean));
        Assert.Null(Guards.Middle(new float[0])); Assert.Null(Guards.Middle((float[])null)); Assert.Null(Guards.Middle(new[] { double.NaN }));
        // as many over the line as under it
        var all = Enumerable.Range(0, 61).Select(i => i * i * 0.01f).ToArray(); double mid = Guards.Middle(all).Value.Mid;
        Assert.Equal(all.Count(v => v > mid), all.Count(v => v < mid)); Assert.Equal(50, Scale.Percentile(all, (float)mid));
        Assert.True(Guards.Strip(new float[] { 0f, 0f, 1f, 2f, 8f }, 8f, false, out _, out var at, out _)); Assert.Equal(0.125f, at);
    }

    // 0.8.1 (WTS idea 7): best and weakest, the Squad Data view's rule.
    [Fact]
    public void BestIsTheHighestAndWeakestTheLowestWeightedTwoOrMore()
    {
        var m = new List<(string, int, int)> { ("xA", 100, 3), ("Shots", 23, 2), ("Tackles", 5, 1), ("xG", 100, 1) };
        var bw = Guards.BestWeakest(m);
        Assert.NotNull(bw);
        Assert.Equal(("xA", 100, "Shots", 23), bw.Value);   // the tie at 100 goes to the heavier weight; Tackles is weight 1
    }

    [Fact]
    public void TheLineNeverNamesOneMeasureTwiceAndNeedsTwo()
    {
        Assert.Equal(("Save %", 95, "Clean sheets", 90), Guards.BestWeakest(new List<(string, int, int)> { ("Save %", 95, 3), ("Clean sheets", 90, 1) }).Value);
        Assert.Equal(("A", 50, "B", 40), Guards.BestWeakest(new List<(string, int, int)> { ("A", 50, 1), ("B", 40, 1) }).Value);
        Assert.Null(Guards.BestWeakest(new List<(string, int, int)> { ("Save %", 90, 3) }));
        Assert.Null(Guards.BestWeakest(null));
    }

    // 0.8.1 (WTS idea 25): names out of the logs.
    [Fact]
    public void ScrubTakesOutWholeNamesLongestFirst()
    {
        var names = Guards.NameList(new[] { "Ajax", "Jong Ajax", "AZ", "N. Capobianco", "Nicola Capobianco", " ", null, "A" });
        Assert.Equal(new[] { "Nicola Capobianco", "N. Capobianco", "Jong Ajax", "Ajax", "AZ" }, names);
        Assert.Equal("hover: built for [name]: AM, 22 peers", Guards.Scrub("hover: built for Nicola Capobianco: AM, 22 peers", names));
        Assert.Equal("[name] 1-0 [name], [name] next", Guards.Scrub("Jong Ajax 1-0 Ajax, AZ next", names));
        Assert.Equal("HAZARD and Ajaxx stay", Guards.Scrub("HAZARD and Ajaxx stay", names));
        Assert.Equal("AZAjax", Guards.Scrub("AZAjax", names));   // run together: neither is a whole word
        Assert.Equal("teams [name], [name].", Guards.Scrub("teams AZ, Ajax.", names));
        Assert.Equal("nothing here", Guards.Scrub("nothing here", names));
        Assert.Equal("x", Guards.Scrub("x", null));
    }

    [Fact]
    public void StandOut_matches_the_linq_rule_it_replaced()
    {
        var rnd = new Random(7);
        for (int run = 0; run < 2000; run++)
        {
            int n = rnd.Next(0, 9);
            var lab = new string[n]; var pc = new int[n]; var w = new int[n];
            var xs = new List<(string, int, int)>();
            for (int i = 0; i < n; i++) { lab[i] = "m" + i; pc[i] = rnd.Next(0, 6) * 20; w[i] = rnd.Next(1, 4); xs.Add((lab[i], pc[i], w[i])); }
            var top = new List<(string, int)>(); var low = new List<(string, int)>();
            Guards.StandOut(lab, pc, w, n, top, low);
            var top0 = xs.OrderByDescending(x => x.Item2).ThenByDescending(x => x.Item3).Take(2).Select(x => (x.Item1, x.Item2)).ToList();
            // of the others: the heavier measures first, the lighter ones only where there is none
            var rest = xs.Where(x => !top0.Contains((x.Item1, x.Item2))).ToList();
            var low0 = (rest.Exists(x => x.Item3 >= 2) ? rest.Where(x => x.Item3 >= 2) : rest).OrderBy(x => x.Item2).Take(1).Select(x => (x.Item1, x.Item2)).ToList();
            Assert.Equal(top0, top);
            Assert.Equal(low0, low);
        }
    }

    // 0.10.13: a page held until it is complete
    [Fact]
    public void AHeldPageComesWhenReadyAtTheCapOrWhenTheQuestionFails()
    {
        Assert.True(Guards.HoldStep(() => false, 0.1f, 0.6f));
        Assert.False(Guards.HoldStep(() => true, 0.1f, 0.6f));
        Assert.False(Guards.HoldStep(() => false, 0.6f, 0.6f));
        Assert.False(Guards.HoldStep(() => throw new InvalidOperationException(), 0.1f, 0.6f));
        Assert.False(Guards.HoldStep(() => false, float.NaN, 0.6f));
    }

    // his season against his position: bars as parts of the most any of them has
    [Fact]
    public void AFigureStandsAgainstTheMedianOfTheOthers()
    {
        var l = new float[] { 1, 1, 1, 2, 10 }; var a = Guards.Among(l, 2, false).Value;
        Assert.Equal((1.0, 3.0), (a.All.Mid, a.All.Mean)); Assert.Equal(0.2, (double)a.Part, 3); Assert.Equal((2, 5), (a.Rank, a.Of));
        a = Guards.Among(l, 20, false).Value; Assert.Equal(1f, a.Part); Assert.Equal((1, 6), (a.Rank, a.Of));      // of another league, with more than any of them
        Assert.Equal(4, Guards.Among(l, 2, true).Value.Rank);
        Assert.Null(Guards.Among(l, float.NaN, false)); Assert.Null(Guards.Among(new float[] { 1, 2 }, 1, false)); Assert.Null(Guards.Among(null, 1, false)); Assert.Null(Guards.Among(new float[5], 0, false));
    }
}
