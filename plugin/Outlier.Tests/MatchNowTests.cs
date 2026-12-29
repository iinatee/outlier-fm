using System;
using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;

// The match page and what opens over it: every box in the one it stands in, parts apart, every line whole and none over another, early and late,
// with little said and with everything; what it keeps while FM fills its lists again; and what its sentences say.
public class MatchNowTests
{
    public static IEnumerable<object[]> Sizes() => new[] { new object[] { 2257f, 750f }, new object[] { 2181f, 717f }, new object[] { 2257f, 716f }, new object[] { 2400f, 780f }, new object[] { 2900f, 754f } };
    private readonly HashSet<string> _bad = new();
    private void Check(bool ok, string what) { if (!ok) _bad.Add(what); }
    private void Said() => Assert.True(_bad.Count == 0, _bad.Count + ":\n" + string.Join("\n", _bad.Take(12)));
    private static IEnumerable<Bx> All(Bx b) => (b.Kids ?? new()).SelectMany(k => new[] { k }.Concat(All(k)));

    [Theory, MemberData(nameof(Sizes))]
    public void EveryBoxIsInsideItsParentAndPartsAreApart(float w, float h)
    {
        foreach (var (name, page) in MatchNows.Pages(w, h))
        {
            Inside(name, page, w, h);
            var parts = page.Kids.Where(k => k.Key is not null and not "ground" and not "shade" and not "card" && k.Kids != null && k.Key != null).ToList();
            Assert.Equal(MatchStage.Parts.Skip(1), parts.Select(k => k.Key));
            foreach (var a in parts) foreach (var b in parts)
                if (a != b) Check(!(a.X + 1 < b.X + b.W && b.X + 1 < a.X + a.W && a.Y + 1 < b.Y + b.H && b.Y + 1 < a.Y + a.H), $"{name}: {a.Key} and {b.Key}");
        }
        Said();
        void Inside(string at, Bx b, float iw, float ih)
        {
            foreach (var k in (b.Clip ? null : b.Kids) ?? new())
            {
                string here = $"{at}/{k.Key ?? k.Text ?? "box"}";
                Check(k.W >= 0 && k.H >= 0, here + $" is {k.W} x {k.H}");
                Check(k.X >= -8 && k.Y >= -2 && k.X + k.W <= iw + 8 && k.Y + k.H <= ih + 4, $"{here}: {k.X},{k.Y} {k.W}x{k.H} in {iw}x{ih} ({w}x{h})");
                Inside(here, k, k.W, k.H);
            }
        }
    }

    // The owner 23 Dec 00:32: "names should never appear cut off"
    [Theory, MemberData(nameof(Sizes))]
    public void EveryLineIsWhole(float w, float h)
    {
        foreach (var (name, page) in MatchNows.Pages(w, h)) foreach (var tile in page.Kids) foreach (var k in All(tile).Where(k => !string.IsNullOrEmpty(k.Text)))
        {
            if (k.Wrap) Check(ReportPlan.High(ReportPlan.Lines(k.Text, k.Size, k.W, k.Bold), k.Size) <= k.H + 2, $"{name}: \"{k.Text}\" wraps past {k.H}");
            else if (k.Narrow) Check(HomePlan.Slim(k.Text, k.Size) <= k.W + 1.5f, $"{name}: \"{k.Text}\" at {k.Size} in {k.W}");
            else Check(Sheet.Wide(k.Text, k.Size, k.Bold) / 1.04f <= k.W + 4.5f, $"{name}/{tile.Key} {w}x{h}: \"{k.Text}\" at {k.Size} in {k.W}");
        }
        Said();
    }

    // 0.21.7: with others close beside them two goals of three were a ball without a name
    [Theory, MemberData(nameof(Sizes))]
    public void WhoScoredIsAlwaysNamed(float w, float h)
    {
        var f = MatchNows.Stages().First(s => s.Item1 == "close").Item2; string line = string.Join("|", All(MatchStage.Build(f, w, h)).Where(k => k.Size is 12 or 13 && k.Bold).Select(k => k.Text));
        foreach (var e in f.Now.Events.Where(e => e.Kind == NowKind.Goal)) Check(line.Contains(NowRule.Said(e)), $"{NowRule.Said(e)} at {e.Minute} in {w}x{h}: {line}");
        // and not on the bars (0.22.0)
        foreach (var (n, s) in MatchNows.Stages()) foreach (var strip in All(MatchStage.Build(s, w, h)).Where(k => k.Kids?.Exists(q => q.Live?.StartsWith("bar") == true) == true))
            foreach (var name in strip.Kids.Where(k => k.Bold && k.Size == 12 && !string.IsNullOrEmpty(k.Text))) foreach (var bar in strip.Kids.Where(k => k.Live?.StartsWith("bar") == true))
                Check(!(name.X < bar.X + bar.W && bar.X < name.X + name.W && name.Y + 2 < bar.Y + bar.H && bar.Y + 1 < name.Y + name.H), $"{n} in {w}x{h}: {name.Text} on a bar");
        Said();
    }

    // FM's live pitch is seen through the page: nothing of it lies there but its heading and what it says
    [Theory, MemberData(nameof(Sizes))]
    public void NothingLiesOnFmsPitch(float w, float h)
    {
        var (px, py, pw, ph) = MatchStage.Hole(w, h);
        foreach (var (name, f) in MatchNows.Stages().Where(s => s.Item2.View == "live")) foreach (string part in MatchStage.Parts) Look(MatchStage.Part(f, part, w, h), 0, 0, $"{name}/{part}");
        Said();
        void Look(Bx b, float x, float y, string at)
        {
            x += b.X; y += b.Y;
            if (b.Fill != null || b.Text != null || b.Face != null || b.Pic is { Key: not null } && !at.EndsWith("ground")) Check(x + b.W <= px + 1 || x >= px + pw - 1 || y + b.H <= py + 1 || y >= py + ph - 1, $"{at}: {x},{y} {b.W}x{b.H} {b.Text}");
            foreach (var k in (b.Clip ? null : b.Kids) ?? new()) Look(k, x, y, at);
        }
    }

    // A part is made anew by its key, with nothing of another
    [Theory]
    [InlineData(true, true, "12:00", false)]
    [InlineData(true, false, "12:00", true)]
    [InlineData(false, false, "00:15", true)]          // Full Match: FM never makes its page between highlights
    [InlineData(false, false, "45:00", true)]
    [InlineData(false, false, "00:00", false)]
    [InlineData(false, false, "", false)]
    public void ThePanelsStandBesideThePlayOnFullMatchToo(bool made, bool seen, string clock, bool beside) => Assert.Equal(beside, NowRule.Beside(made, seen, clock));

    // Three centre-backs, wing-backs and two forwards behind the striker: the squad bar of 28 Dec 2026, before and after the one on the left is changed for another
    [Fact]
    public void TheElevenStandFromRightToLeftInEachLine()
    {
        const int left = Spots.LeftOf, right = Spots.RightOf; int dc = Spots.Mask("DC"), dm = Spots.Mask("DM"), amc = Spots.Mask("AMC");
        NowSaid R(int no, int pos) => new() { No = no, Pos = pos }; var f = new NowFacts { Minute = 70 }; var b = new NowBook(f);
        var rows = new List<NowSaid> { R(1, Spots.Mask("GK")), R(2, dc), R(6, dc), R(5, dc), R(17, Spots.Mask("WBR")), R(3, Spots.Mask("WBL")), R(8, dm), R(4, dm), R(10, amc), R(7, amc), R(9, Spots.Mask("ST")) };
        var tactic = new List<(int, int, int)> { (1, 1, 1), (2, dc, dc), (6, dc | left, dc | left), (5, dc | right, dc | right), (17, 32, 32), (3, 64, 64), (8, dm | left, dm | left), (4, dm | right, dm | right), (10, amc | left, amc | left), (7, amc | right, amc | right), (9, 16384, 16384) };
        string Now() => string.Join(" ", f.Home.Men.Select(m => m.No));
        Assert.True(b.Pitch(true, rows)); Assert.True(b.Lie(true, tactic)); Assert.Equal("1 5 2 6 17 4 8 3 7 10 9", Now()); Assert.False(b.Lie(true, tactic));
        b.Pitch(true, rows); Assert.Equal("1 5 2 6 17 4 8 3 7 10 9", Now());                                        // FM's list again: the same
        // on for the left one, before the tactic has said it and after
        b.Squad(true, new[] { R(21, 0) }); Assert.True(b.Made(true, 6, 21)); b.Pitch(true, rows); Assert.Equal("1 5 2 21 17 4 8 3 7 10 9", Now());
        rows[2] = R(21, dc); b.Pitch(true, rows); Assert.Equal("1 5 2 21 17 4 8 3 7 10 9", Now());
        // two midfielders change sides
        tactic[2] = (21, dc | left, dc | left); tactic[6] = (4, dm | left, dm | left); tactic[7] = (8, dm | right, dm | right); Assert.True(b.Lie(true, tactic)); Assert.Equal("1 5 2 21 17 8 4 3 7 10 9", Now());
    }
    [Fact]
    public void AnElevenIsListedFromRightToLeftOutsideAMatchToo()
    {
        var masks = new[] { "ST", "AML", "AMC", "AMR", "DM", "WBL", "WBR", "DC", "DL", "DR", "GK" }.Select(Spots.Mask).Append(Spots.Mask("DC") | Spots.LeftOf).Append(Spots.Mask("DC") | Spots.RightOf).Append(0);
        Assert.Equal("GK DR DC+ DC DC- DL WBR DM WBL AMR AMC AML ST ", string.Join(" ", masks.OrderBy(Spots.Order).Select(m => Spots.Name(m) + ((m & Spots.LeftOf) != 0 ? "-" : (m & Spots.RightOf) != 0 ? "+" : ""))));
    }
    [Fact]
    public void HisSideIsThatOfThePhaseHeIsShownIn()
    {
        int dc = Spots.Mask("DC"), dm = Spots.Mask("DM"); Assert.Null(NowRule.Lies(dc, 0, 0)); Assert.Equal(0, NowRule.Lies(dc, dc, dc)); Assert.Equal(1, NowRule.Lies(dc, dm | Spots.LeftOf, dc | Spots.RightOf));
        Assert.Equal(-1, NowRule.Lies(dc, dc | Spots.LeftOf, dc)); Assert.Equal(-1, NowRule.Lies(dc, 0, dc | Spots.LeftOf)); Assert.Equal(999, NowRule.Stands(new NowMan()));
    }

    [Fact]
    public void AnotherPlayersCardWaitsUntilItIsWhole()
    {
        var n = MatchStages.Late().Now; var s = n.Of(n.OursHome); var m = s.Men[4]; var k = new StageMan(); s.Heat.Grids.Remove(m.No); s.Heat.Pics.Remove(m.No);
        Assert.False(MatchStage.Ready(n, m, k, false)); Assert.False(MatchStage.Ready(n, m, k, true)); k.Settled = true; Assert.True(MatchStage.Ready(n, m, k, false)); Assert.True(MatchStage.Ready(n, m, k, true));      // no map of him: his season is in its place
        s.Heat.Grids[m.No] = null; Assert.False(MatchStage.Ready(n, m, k, false)); s.Heat.Pics[m.No] = new Dots { Key = "his" }; Assert.True(MatchStage.Ready(n, m, k, false));                                         // his map is being drawn
        k.Settled = false; Assert.True(MatchStage.Ready(n, m, k, false)); Assert.False(MatchStage.Ready(n, m, k, true)); k.Awaits = true; Assert.True(MatchStage.Ready(n, m, k, true));                                    // the league isn't read: that can take long
    }
    [Fact]
    public void ACardSaysWhenHeIsComparedWithAnotherPosition()
    {
        var k = new StageMan { Suits = 256 | 512 | 2048 | 4096, Best = "winger" }; NowMan M(string p) => new() { Pos = Spots.Mask(p) };
        Assert.Equal("Best position: winger", MatchStage.Elsewhere(M("ST"), k)); Assert.Equal("", MatchStage.Elsewhere(M("AMR"), k)); Assert.Equal("", MatchStage.Elsewhere(M(""), k)); Assert.Equal("", MatchStage.Elsewhere(M("ST"), new StageMan()));
        Assert.Equal("", MatchStage.Elsewhere(new NowMan { Pos = 32768 }, new StageMan { Suits = 16384, Best = "striker" }));
    }

    [Fact]
    public void APlayersCardOpensOnThisMatchFromKickOff()
    {
        var n = MatchStages.Late().Now; var s = n.Of(n.OursHome); var on = s.Men[4]; n.Minute = 0; on.On = 0; Array.Clear(on.V, 0, on.V.Length);
        Assert.False(MatchStage.OnSeason(n, on, false)); Assert.True(MatchStage.OnSeason(n, on, true)); Assert.False(MatchStage.OnSeason(n, on, false));
        var sub = new NowMan { Home = n.OursHome, No = 30 }; s.Rest.Add(sub); Assert.True(MatchStage.OnSeason(n, sub, false)); Assert.True(MatchStage.OnSeason(n, sub, false));       // hasn't played: only his season
        Assert.False(MatchStage.OnSeason(n, on, false)); sub.On = 1; Assert.False(MatchStage.OnSeason(n, sub, false));        // and nobody after him; once he is on, the match
    }

    [Fact]
    public void APartIsNamedAsItIsAskedFor()
    {
        foreach (var (name, f) in MatchNows.Stages()) foreach (string part in MatchStage.Parts) Assert.Equal(name + part, name + MatchStage.Part(f, part, 2257, 750).Key);
    }

    [Fact]
    public void EveryPlayerOpensHisCardAndOnlyYoursCanBeTold()
    {
        var f = MatchNows.Full(); f.OursHome = true; var stage = MatchNows.Stage(f);
        foreach (var s in new[] { f.Home, f.Away }) foreach (var m in s.Men)
        {
            Assert.True(All(MatchStage.Part(stage, "pitch", 2257, 750)).Single(b => b.Do == "man:" + m.Id).Lit);
            var card = MatchStage.Card(stage, m, new StageMan(), false, 2257, 750); var said = All(card).Where(b => b.Do?.StartsWith("say:") == true).Select(b => b.Do).ToList();
            Assert.Equal(m.Home ? new[] { "sub", "role", "inst", "shout", "tweak" }.Select(x => $"say:{x}:{m.No}") : new[] { "say:oppo:" + m.No }, said);
            Assert.Contains(All(card), b => b.Do == "close" && b.W == 2257);
            Assert.DoesNotContain(All(MatchStage.Card(stage, m, new StageMan(), false, 2257, 750, false)), b => b.Do?.StartsWith("say:") == true);
        }
        Assert.Null(f.Man("0:98")); stage.Table.Clear(); Assert.Null(MatchStage.Whole(stage, 2257, 750));
    }

    // The owner 24 Dec 02:15 on the drawings: early on nothing stands there without anything in it
    [Fact]
    public void WhatHasNothingToShowYetGivesItsPlaceAway()
    {
        static string Heads(StageFacts f) => string.Join("|", MatchStage.Parts.Skip(3).Select(p => All(MatchStage.Part(f, p, 2257, 750)).First(b => !string.IsNullOrEmpty(b.Text)).Text.ToUpperInvariant()));
        var early = MatchStages.Early(); Assert.Contains("OPPOSITION KEY PLAYERS", Heads(early)); early.Now.Home.Heat.Pic = null; early.Now.Home.Net = null;
        Assert.DoesNotContain(All(MatchStage.Part(early, "pitch", 2257, 750)), b => b.Do is "view:heat" or "view:passes"); Assert.Contains("PLAYER WARNINGS", Heads(MatchStages.Late()));
        Assert.Equal(3, All(MatchStage.Part(MatchStages.Late(), "pitch", 2257, 750)).Count(b => b.Do?.StartsWith("view:") == true));
        var late = MatchStages.Late().Now; var m = early.Now.Man("1:10"); Assert.False(MatchStage.OnSeason(early.Now, m, false)); Assert.False(MatchStage.OnSeason(late, late.Man("1:10"), false));
    }

    [Fact]
    public void AmongAllThatPlayTheFewestLossesAndTheMostPassesAreFirst()
    {
        var f = MatchNows.Full(); var all = f.Home.Men.Concat(f.Away.Men).ToList();
        var most = all.OrderByDescending(m => m.V[NowRule.Pass]).First(); var least = all.OrderBy(m => m.V[NowRule.Lost]).First();
        Assert.Equal((1, 100), (MatchStage.Place(all, most, NowRule.Pass, false), MatchStage.Pct(all, most, NowRule.Pass, false))); Assert.Equal(1, MatchStage.Place(all, least, NowRule.Lost, true));
        var none = all.First(m => m.V[NowRule.Key] == 0); Assert.Equal(0, MatchStage.Pct(all, none, NowRule.Key, false));
        most.V[NowRule.Pass] = double.NaN; Assert.Equal(0, MatchStage.Pct(all, most, NowRule.Pass, false));
    }

    [Theory]
    [InlineData(0.05, 0.5, "Mostly in goal.")]
    [InlineData(0.3, 0.5, "Mostly in the middle of defence.")]
    [InlineData(0.5, 0.1, "Mostly on the left of midfield.")]
    [InlineData(0.8, 0.9, "Mostly on the right of attack.")]
    public void WhereSomebodyPlayedInWords(double along, double across, string says) => Assert.Equal(says, MatchNowCard.Where(along, across));

    [Fact]
    public void TheMiddleOfAMapTurnsRoundWithIt()
    {
        var g = new float[65 * 100]; g[10 * 100 + 80] = 1;                    // ten from the top, eighty along
        var (l, a) = MatchNowCard.Middle(g, 65, 100, false); Assert.Equal(0.805, l, 3); Assert.Equal(10.5 / 65, a, 3);
        (l, a) = MatchNowCard.Middle(g, 65, 100, true); Assert.Equal(0.195, l, 3); Assert.Equal(54.5 / 65, a, 3);
    }

    // ---- what is kept (owner 23 Dec 22:34: "The menu keeps flashing when playing the match") -----------------------------------------------------------------

    private static NowSaid Row(int no, int pos, double rating = double.NaN) => new() { No = no, Pos = pos, Shirt = "Man " + no, Rating = rating };
    private static List<NowSaid> Eleven() => new[] { "GK", "DL", "DC", "DC", "DR", "DM", "MC", "MC", "AML", "AMR", "ST" }.Select((p, i) => Row(i + 1, Spots.Mask(p), 6.5)).ToList();

    [Fact]
    public void WhatFmSaidStaysWhileItsListsAreEmptyOrHalfFull()
    {
        var f = new NowFacts { Minute = 10 }; var b = new NowBook(f); var all = Eleven(); all[3].V[NowRule.Pass] = 12;
        Assert.True(b.Pitch(true, all)); Assert.Equal(11, f.Home.Men.Count); Assert.Equal("4-3-3", NowRule.Shape(f.Home.Men.Select(m => m.Pos)) is "4-3-3" or "4-1-2-2-1" ? "4-3-3" : NowRule.Shape(f.Home.Men.Select(m => m.Pos)));
        Assert.False(b.Pitch(true, new List<NowSaid>())); Assert.False(b.Pitch(true, all.Take(5).ToList()));
        Assert.False(b.Pitch(true, Enumerable.Range(0, 11).Select(_ => new NowSaid()).ToList()));                // there, and nothing said of them yet
        Assert.Equal(11, f.Home.Men.Count);
        Assert.True(b.Pitch(true, Enumerable.Range(1, 11).Select(n => new NowSaid { No = n }).ToList()));         // their numbers only
        var m = f.Home.Men.Find(x => x.No == 4); Assert.Equal((12d, 6.5, "Man 4"), (m.V[NowRule.Pass], m.Rating, m.Shirt)); Assert.NotEqual(0, m.Pos);
    }

    [Fact]
    public void AGoalIsTimedAsItComesAndOneFromBeforeIsNot()
    {
        var f = new NowFacts { Minute = 30 }; var b = new NowBook(f); var all = Eleven(); all[10].Goals = 1; all[5].Goals = 0; all[5].Yellow = false;
        b.Pitch(true, all); b.Events(); Assert.Empty(f.Events);                 // scored before the page was there: when isn't known
        f.Minute = 41; all[5].Goals = 1; all[5].Yellow = true; b.Pitch(true, all); b.Events();
        Assert.Equal(new[] { (41, NowKind.Goal, "Man 6"), (41, NowKind.Yellow, "Man 6") }, f.Events.Select(e => (e.Minute, e.Kind, e.Who)).OrderBy(e => e.Kind));
        // FM's own word for it counts once, and a goal taken back goes
        b.Told(true, new[] { new NowEvent { Home = true, Minute = 40, Kind = NowKind.Goal, Who = "Man 6" } }); b.Events(); Assert.Equal(40, Assert.Single(f.Events, e => e.Kind == NowKind.Goal).Minute);
        b.Told(true, Array.Empty<NowEvent>()); all[5].Goals = 0; b.Pitch(true, all); b.Events(); Assert.DoesNotContain(f.Events, e => e.Kind == NowKind.Goal);
    }

    // FM opens its page anew after half-time: what was timed in the first half keeps its minute, whichever comes first
    [Fact]
    public void AGoalOfTheFirstHalfKeepsItsMinuteAfterHalfTime()
    {
        foreach (bool late in new[] { false, true })
        {
            var f = new NowFacts { Minute = 7 }; var was = new NowBook(f); var all = Eleven(); all[10].Goals = 0; all[5].Goals = 0; was.Pitch(true, all); all[10].Goals = 1; was.Pitch(true, all);
            var g = new NowFacts { Minute = 46 }; var b = new NowBook(g); if (!late) b.Before(was); b.Pitch(true, all); if (late) b.Before(was); b.Events(); Assert.Equal((7, "Man 11"), Assert.Single(g.Events, e => e.Kind == NowKind.Goal) is var e1 ? (e1.Minute, e1.Who) : default);
            g.Minute = 50; all[10].Goals = 2; b.Pitch(true, all); b.Events(); Assert.Equal(new[] { 7, 50 }, g.Events.Where(e => e.Kind == NowKind.Goal).Select(e => e.Minute).OrderBy(x => x));
        }
    }

    // 0.22.0: off in the 11th minute, there at half-time, missing at full time: FM's lists of the second half don't have him, and the book is a new one at each break
    [Fact]
    public void WhoWentOffEarlyIsStillThereAtTheEnd()
    {
        foreach (bool late in new[] { false, true })
        {
            var f = new NowFacts { Minute = 1 }; var b = new NowBook(f); var all = Eleven(); all[10].Rating = 7.3; all[10].Goals = 1; b.Pitch(true, all); f.Minute = 11; all[10] = Row(19, Spots.Mask("ST")); b.Pitch(true, all); b.Events();
            for (int i = 0; i < 3; i++) { var g = new NowFacts { Minute = 45 + i * 20 }; var next = new NowBook(g); if (!late) next.Before(b); next.Pitch(true, all); if (late) next.Before(b); next.Events(); (f, b) = (g, next); }
            var m = Assert.Single(f.Home.Rest); Assert.Equal((11, 7.3, 11, "Man 11", 1), (m.No, m.Rating, m.Off, m.Says, m.Goals)); Assert.Equal(11, f.Home.Men.Count); Assert.Single(f.Events, e => e.Kind == NowKind.Sub);
        }
    }

    [Fact]
    public void AChangeComesFromTheMinutesOfBoth()
    {
        var f = new NowFacts { Minute = 61 }; var b = new NowBook(f); var all = Eleven(); b.Pitch(false, all);
        all[10] = Row(19, Spots.Mask("ST")); all[10].On = 61; b.Pitch(false, all); b.Squad(false, new[] { new NowSaid { No = 11, Off = 61 } }); b.Events();
        Assert.Equal("Man 19 on for Man 11", NowRule.Said(Assert.Single(f.Events))); Assert.Contains(f.Away.Rest, m => m.No == 11); Assert.Equal(11, f.Away.Men.Count);
    }

    // Run 0211: a substitute's card said "all 42 minutes", because FM gave no minute with him
    [Fact]
    public void AChangeIsSeenWhereFmGivesNoMinutes()
    {
        foreach (bool late in new[] { false, true })
        {
            var f = new NowFacts { Minute = 1 }; var was = new NowBook(f); var all = Eleven(); was.Pitch(true, all.Take(9).ToList()); was.Pitch(true, all); Assert.DoesNotContain(f.Home.Men, m => m.On > 0);
            f.Minute = 38; all[10] = Row(19, Spots.Mask("ST")); was.Pitch(true, all); was.Events();
            Assert.Equal("Man 19 on for Man 11", NowRule.Said(Assert.Single(f.Events))); Assert.Equal("on since the 38th minute", MatchNowCard.Time(f, f.Home.Men.Find(m => m.No == 19)));
            var g = new NowFacts { Minute = 46 }; var b = new NowBook(g); all[2] = Row(20, Spots.Mask("DC")); if (!late) b.Before(was); b.Pitch(true, all); if (late) b.Before(was);
            b.Squad(true, new[] { Row(11, 0), Row(3, 0) }); b.Pitch(true, all); b.Before(new NowBook(g)); b.Events();
            Assert.Equal(new[] { "Man 19 on for Man 11", "Man 20 on for Man 3" }, g.Events.Select(NowRule.Said)); Assert.Equal(new[] { 38, 46 }, g.Events.Select(e => e.Minute));
            // a red card, then a change: the one sent off didn't go off for anybody
            g.Minute = 60; all[5].Red = true; b.Squad(true, new[] { all[5] }); all.RemoveAt(5); b.Pitch(true, all); b.Events(); Assert.Equal(2, g.Events.Count(e => e.Kind == NowKind.Sub));
            g.Minute = 70; all[0] = Row(21, Spots.Mask("GK")); b.Pitch(true, all); b.Events(); Assert.Equal("Man 21 on for Man 1", NowRule.Said(g.Events.Last()));
        }
    }

    [Fact]
    public void OneStillOnThePitchIsNotSaidToHaveGoneOff()
    {
        var f = new NowFacts { Minute = 70 }; var m = new NowMan { No = 4, Home = true, Off = 90 }; f.Home.Men.Add(m);
        Assert.Equal("all 70 minutes", MatchNowCard.Time(f, m)); m.On = 61; Assert.Equal("on since the 61st minute", MatchNowCard.Time(f, m));
        f.Home.Men.Clear(); f.Home.Rest.Add(m); Assert.Equal("on for 29 minutes", MatchNowCard.Time(f, m)); m.On = -1; Assert.Equal("off in the 90th minute", MatchNowCard.Time(f, m));
    }

    // ---- words and numbers --------------------------------------------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData("45+2'", 45)] [InlineData("61:20", 61)] [InlineData("", -1)] [InlineData(null, -1)]
    public void Minutes(string s, int n) => Assert.Equal(n, NowRule.Minute(s));

    [Theory]
    [InlineData(6.9, 6.9)] [InlineData(69, 6.9)] [InlineData(690, 6.9)]
    public void MarksHoweverFmKeepsThem(double fm, double says) => Assert.Equal(says, NowRule.Mark(fm), 3);

    // a goalkeeper, a left back and a striker, as FM may have drawn them: lying either way, standing either way
    [Fact]
    public void APassingMapFmHasntLaidOutYetIsNotTaken()
    {
        static List<NowNode> Men(Func<int, (float, float)> at) => Enumerable.Range(0, 11).Select(i => { var (x, y) = at(i); return new NowNode { No = i + 1, X = x, Y = y }; }).ToList();
        (float, float) Real(int i) => (0.06f + 0.07f * i, 0.5f + (i % 3 - 1) * 0.25f);
        Assert.True(NowRule.Placed(Men(Real))); Assert.True(NowRule.Placed(Men(i => i < 2 ? (0.5f, 0.5f) : Real(i))));             // two with the same average can be
        Assert.False(NowRule.Placed(Men(_ => (0, 0)))); Assert.False(NowRule.Placed(Men(_ => (0.02f, 0.03f))));                   // all in a heap, in the corner or near it
        Assert.False(NowRule.Placed(Men(i => i > 9 ? (0, 0) : Real(i)))); Assert.False(NowRule.Placed(Men(i => i > 7 ? (0.02f, 0.03f) : Real(i))));      // and some of them
    }

    [Theory]
    [InlineData(.05f, .5f, .3f, .1f, .8f, .5f)] [InlineData(.95f, .5f, .7f, .9f, .2f, .5f)] [InlineData(.5f, .95f, .1f, .7f, .5f, .2f)] [InlineData(.5f, .05f, .9f, .3f, .5f, .8f)]
    public void APassingMapAttacksToTheRightHoweverFmDrewIt(float gx, float gy, float bx, float by, float sx, float sy)
    {
        var l = new List<NowNode> { new() { X = bx, Y = by }, new() { X = gx, Y = gy }, new() { X = sx, Y = sy } }; NowRule.Lie(l, 1, false);
        foreach (var (n, x, y) in new[] { (l[1], .05f, .5f), (l[0], .3f, .1f), (l[2], .8f, .5f) }) { Assert.Equal((double)x, n.X, 3); Assert.Equal((double)y, n.Y, 3); }
        var without = new List<NowNode> { new() { X = .1f, Y = .7f } }; NowRule.Lie(without, -1, true); Assert.Equal(.3, without[0].X, 3); Assert.Equal(.1, without[0].Y, 3);
    }

    [Fact]
    public void ANameOfTwoHalvesIsShortenedAtItsFirst() { Assert.Equal("O-Chamberlain", NowRule.Halved("Oxlade-Chamberlain")); Assert.Equal("Papastathopoulos", NowRule.Halved("Papastathopoulos")); }

    [Fact]
    public void WhatTheDugoutSaysWithoutFmsMarks()
    {
        Assert.Equal("Hall scores", NowRule.Plain("<link=\"12\"><color=#fff>Hall</color></link> scores"));
        Assert.Equal(("Bournemouth move up to 2nd position", "BOU 0 - 0 BUR", false), NowRule.Tip(new[] { ("", "BOU"), ("", "0 - 0"), ("", "BUR"), ("Description", "Bournemouth move up to 2nd position") }));
        Assert.Equal(("We've been wasteful.", "Play with more patience", true), NowRule.Tip(new[] { ("PersonIcon", ""), ("text", "We've been wasteful."), ("PersonIcon", ""), ("verb_text", "Apply"), ("text", "Play with more patience") }));
        Assert.Equal("Remove Mark tightly", NowRule.Tip(new[] { ("Description", "They have found a way round it"), ("verb_text", "Remove"), ("text", "Mark tightly") }).Does); Assert.Equal(("", "", false), NowRule.Tip(Array.Empty<(string, string)>()));
    }

    // FM says with each stretch of play which minute it belongs to; what can't be minutes counts five each
    [Fact]
    public void AStretchStandsWhereFmSaysItWas()
    {
        Assert.Equal(new float[] { 0, 5, 10, 15 }, NowRule.Stretches(new[] { 0, 5, 10 })); Assert.Equal(new float[] { 0, 5, 10, 15 }, NowRule.Stretches(new[] { 5, 10, 15 })); Assert.Equal(new float[] { 0, 5, 10, 15 }, NowRule.Stretches(new[] { 0, 1, 2 }));
        Assert.Equal(new float[] { 0, 5, 10, 15 }, NowRule.Stretches(new[] { 0, 0, 0 })); Assert.Equal(new float[] { 0, 5 }, NowRule.Stretches(new[] { 7 })); Assert.Equal(new float[] { 0 }, NowRule.Stretches(Array.Empty<int>()));
        var at = NowRule.Stretches(new[] { 0, 5, 10, 15, 20, 25, 30, 35, 40, 45, 48, 53 }); Assert.Equal(48, at[10]); Assert.Equal(58, at[12]);
        Assert.Equal("Roda, since the 49th minute.", NowRule.OnTop(new[] { -.5f, -.5f, -.5f, -.5f, -.5f, -.5f, -.5f, -.5f, -.5f, -.4f, .5f, .6f }, 55, "Roda", "Ajax", at)); Assert.Equal("Ajax, from the start.", NowRule.OnTop(new[] { -.5f, -.5f, .5f }, 9, "Roda", "Ajax", new float[] { 0, 5, 10, 15 }));
    }

    [Fact]
    public void WhoIsOnTopFollowsTheLastTenMinutes()
    {
        Assert.Equal("Roda, since half time.", NowRule.OnTop(new[] { -.5f, -.5f, -.5f, -.5f, -.5f, -.5f, -.5f, -.5f, -.5f, .4f, .5f, .6f }, 59, "Roda", "Ajax"));
        Assert.Equal("Ajax, from the start.", NowRule.OnTop(new[] { -.5f, -.4f }, 9, "Roda", "Ajax")); Assert.Equal("", NowRule.OnTop(Array.Empty<float>(), 3, "Roda", "Ajax"));
    }

    [Fact]
    public void ASideIsOnTopOnceAStretchIsOver()
    {
        // 0.21.5, minute 31: "on top since the 31st minute"
        Assert.Equal("Roda, from the start.", NowRule.OnTop(new[] { -.4f, -.6f, -.4f, -.8f, -.8f, -.3f, 1f }, 31, "Ajax", "Roda")); Assert.Equal("Ajax, since the 31st minute.", NowRule.OnTop(new[] { -.4f, -.6f, -.4f, -.8f, -.8f, -.3f, 1f }, 35, "Ajax", "Roda"));
        Assert.Equal("", NowRule.OnTop(new[] { .4f }, 3, "Ajax", "Roda"));
    }

    // The table of 0.21.5 as FM gave it at 0-0 and after 0-2 (Roda play at Groningen)
    private static List<NowRow> Live(params (string Team, double P, double Diff, double Points)[] l) => l.Select((r, i) => new NowRow { Team = new Named { Name = r.Team }, Place = i + 1, Zone = i < 1 ? 1 : 0, Played = r.P, Diff = r.Diff, Points = r.Points }).ToList();
    private static string Say(List<NowRow> l) => string.Join(", ", l.Select(r => $"{r.Place} {r.Team.Name} {r.Diff} {r.Points}"));
    [Fact]
    public void TheLiveTableHasTheScoreBeforeFmsOwnDoes()
    {
        var level = Live(("Ajax", 8, 12, 20), ("Roda", 7, 19, 19), ("AZ", 8, 10, 16), ("NAC", 8, 4, 11), ("Groningen", 8, -2, 11), ("ADO", 8, -1, 10), ("Cambuur", 8, -5, 10)); (double, double)? was = (-2, 19);
        Assert.Same(level, NowTable.Now(level, "Groningen", "Roda", was, 0, 0)); Assert.Same(level, NowTable.Now(level, "Groningen", "Roda", null, 0, 1));
        var one = NowTable.Now(level, "Groningen", "Roda", was, 0, 1); Assert.Equal("1 Roda 20 21, 2 Ajax 12 20, 3 AZ 10 16, 4 NAC 4 11, 5 ADO -1 10, 6 Groningen -3 10, 7 Cambuur -5 10", Say(one));
        Assert.Equal((1, 1), (one[0].Move, one[0].Zone)); Assert.Equal((-1, 0), (one[1].Move, one[1].Zone)); Assert.Equal((-1, 1), (one[5].Move, one[4].Move)); Assert.Equal(19, level[1].Points);
        // FM's own table with 0-2 in it: as it is; with the own goal of 1-2 still to come: only the goals
        var two = Live(("Roda", 7, 21, 21), ("Ajax", 8, 12, 20), ("AZ", 8, 10, 16), ("NAC", 8, 4, 11), ("ADO", 8, -1, 10), ("Groningen", 8, -4, 10), ("Cambuur", 8, -5, 10)); Assert.Same(two, NowTable.Now(two, "Groningen", "Roda", was, 0, 2));
        Assert.Equal("1 Roda 20 21, 2 Ajax 12 20, 3 AZ 10 16, 4 NAC 4 11, 5 ADO -1 10, 6 Groningen -3 10, 7 Cambuur -5 10", Say(NowTable.Now(two, "Groningen", "Roda", was, 1, 2)));
        Assert.Equal("1 Ajax 12 20, 2 Roda 19 19, 3 AZ 10 16, 4 NAC 4 11, 5 Groningen -2 11, 6 ADO -1 10, 7 Cambuur -5 10", Say(NowTable.Now(two, "Groningen", "Roda", was, 2, 2)));
        // two that don't add up, or a club that isn't in it: FM's
        level[1].Diff = 18; Assert.Same(level, NowTable.Now(level, "Groningen", "Roda", was, 0, 1)); Assert.Same(two, NowTable.Now(two, "Groningen", "Ajaz", was, 0, 1));
    }

    [Fact]
    public void AnAdviceHasTheFaceOfWhoSaidJustThat()
    {
        var one = new Named { Name = "Rodrigo M\u00e9ndez" }; var l = new[] { (new Named(), new[] { "Ajax score", null }), (one, new[] { "Always mark tightly ", null }) };
        Assert.Same(one, NowRule.Whose("Always mark tightly", l)); Assert.Null(NowRule.Whose("Never mark", l)); Assert.Null(NowRule.Whose("", l)); Assert.Null(NowRule.Whose("Ajax score", l)); Assert.Null(NowRule.Whose("x", Array.Empty<(Named, string[])>()));
    }

    [Fact]
    public void OnlyTheRoomFmKeptForItsBarsIsTaken() { Assert.True(ShapeRule.Lifts(37)); Assert.False(ShapeRule.Lifts(0)); Assert.False(ShapeRule.Lifts(-12)); Assert.False(ShapeRule.Lifts(200)); Assert.False(ShapeRule.Lifts(float.NaN)); }

    [Fact]
    public void TheBandSaysWhatTheTableBesideItSays()
    {
        var f = new StageFacts(); var t = new Named { Name = "Roda JC Kerkrade" }; Assert.Equal("2nd, 18 points", MatchStage.Standing(f, t, "2nd, 18 points"));
        f.Table.Add(new CompRow { Pos = 1, Points = "21", Team = new Named { Name = "Roda JC Kerkrade" } }); Assert.Equal("1st, 21 points", MatchStage.Standing(f, t, "2nd, 18 points"));
    }

    [Fact]
    public void WhoeverFmDidntNameOnThePassingMapIsAskedForAgain()
    {
        Assert.True(NowRule.AskWho(true, -1, -1, 10)); Assert.False(NowRule.AskWho(false, -1, -1, 10));       // no record of him yet: nothing to ask
        Assert.False(NowRule.AskWho(true, 7, 3, 100));                                                        // known
        Assert.False(NowRule.AskWho(true, -1, 9, 10)); Assert.True(NowRule.AskWho(true, -1, 4, 10)); Assert.True(NowRule.AskWho(true, 0, 4, 10));
    }

    [Fact]
    public void WhatWasKnownBeforeTheBreakStandsThereUntilFmSaysItAgain()
    {
        var was = new NowFacts { Minute = 45 }; var old = new NowBook(was); foreach (bool home in new[] { true, false }) old.Pitch(home, Enumerable.Range(1, 11).Select(i => Row(i, Spots.Mask("DC"))).ToArray());
        was.Home.Men[3].Role = "BCB"; was.Home.Net = new NowNet(); was.Home.Heat.Pic = new Dots(); was.Home.Heat.Grids[4] = new float[2]; was.Momentum.Add(1); was.MomentumAt = new[] { 0f, 5f }; was.Home.S[0] = 0.9; was.Home.Shots[2] = (3, 0.4); was.Table.Add(new NowRow());
        var f = new NowFacts { Minute = 46 }; var b = new NowBook(f); f.Home.S[1] = 4; b.Before(old); f.Before(was);
        Assert.True(f.Known); Assert.Equal(11, f.Home.Men.Count); Assert.Equal(11, f.Away.Men.Count); Assert.Equal("BCB", f.Home.Men[3].Role); Assert.Same(was.Home.Net, f.Home.Net); Assert.Same(was.Home.Heat.Pic, f.Home.Heat.Pic); Assert.Single(f.Home.Heat.Grids);
        Assert.Equal(0.9, f.Home.S[0]); Assert.Equal(4, f.Home.S[1]); Assert.Equal((3, 0.4), f.Home.Shots[2]); Assert.Single(f.Momentum); Assert.Single(f.Table);
        // and FM's new list takes over: a change at the break
        b.Pitch(true, Enumerable.Range(2, 11).Select(i => Row(i, Spots.Mask("DC"))).ToArray()); Assert.DoesNotContain(f.Home.Men, m => m.No == 1); Assert.Contains(f.Home.Men, m => m.No == 12); Assert.Equal("BCB", f.Home.Men.Find(m => m.No == 4).Role);
    }

    // The first half ends in its 47th or 52nd minute and the second begins in the 45th: thrown away for that in 0.23.0, every graph was empty after the break
    [Theory, InlineData(47, 45), InlineData(58, 46), InlineData(45, 45), InlineData(97, 90), InlineData(108, 105), InlineData(31, 31), InlineData(63, 70)]
    public void AddedTimeIsNoReasonToForgetTheHalf(int last, int now) => Assert.True(NowRule.Resumed(last) <= now);
    [Theory, InlineData(94, 0), InlineData(47, 1), InlineData(94, 46), InlineData(30, 0)]
    public void ANewMatchOfTheSameTeamsBeginsEmpty(int last, int now) => Assert.True(NowRule.Resumed(last) > now);

    // The ground of our own, from the kick-off to the first highlight
    [Fact]
    public void OurOwnGroundHasItsLinesInPlaceAndPeopleInTheClubsColours()
    {
        foreach (var (x, y) in new[] { (0f, 0f), (20f, 34f), (-15f, -20f) }) { var (u, v) = MatchGroundPlan.Seen(x, y); var (bx, by) = MatchGroundPlan.Ground(u, v); Assert.InRange(bx, x - 0.02f, x + 0.02f); Assert.InRange(by, y - 0.02f, y + 0.02f); }
        Assert.InRange(MatchGroundPlan.Seen(0, 34).V, 0.325f, 0.345f); Assert.Equal(0.5, MatchGroundPlan.Seen(0, 0).U, 3);
        var d = MatchGroundPlan.Picture(0xE01010, 0xFFFFFF); Assert.Equal(d.W * d.H * 4, d.Rgba.Length); Assert.Equal(d.Rgba, MatchGroundPlan.Picture(0xE01010, 0xFFFFFF).Rgba);
        (double R, double G, double B) Mean(float from, float to) { double r = 0, g = 0, b = 0; int n = 0; for (int j = (int)(from * d.H); j < (int)(to * d.H); j++) for (int i = 0; i < d.W; i++) { int q = ((d.H - 1 - j) * d.W + i) * 4; r += d.Rgba[q]; g += d.Rgba[q + 1]; b += d.Rgba[q + 2]; n++; } return (r / n, g / n, b / n); }
        var stand = Mean(0.16f, 0.28f); var grass = Mean(0.4f, 0.99f); Assert.True(stand.R > stand.G * 1.3); Assert.True(grass.G > grass.R * 1.3 && grass.G > grass.B * 1.3);      // the stand at the top, the grass below
    }

    [Fact]
    public void ALastSmallStepOfFmsPageIsTheSamePlace()
    {
        Assert.True(ShapeRule.Nearly((524, 124, 1704, 670), (524, 122, 1704, 672))); Assert.False(ShapeRule.Nearly((524, 124, 1704, 670), (762, 124, 1466, 670)));
    }

    // The run of 0.46.1: Match Stats said 52.0 km beside a heat map with 52.7. FM's figure for a side is cut to whole kilometres
    [Fact]
    public void ASidesDistanceIsWhatItsPlayersRan()
    {
        int at = Array.FindIndex(NowRule.Stats, s => s.Path == "DistanceRan"); var d = new NowSide(); d.S[at] = 52; Assert.Equal(52, d.Figure(at));
        foreach (double km in new[] { 2.7, 4.1, 4.1, 5.4, 5.1, 4.7, 5.3, 5.3, 5.5, 5.2, 5.3 }) { var m = new NowMan(); m.V[NowRule.Km] = km; d.Men.Add(m); }
        Assert.Equal(52.7, d.Figure(at), 3); d.S[at] = 54; Assert.Equal(54, d.Figure(at)); d.S[at] = double.NaN; Assert.Equal(52.7, d.Figure(at), 3);
        d.S[0] = 0.69; Assert.Equal(0.69, d.Figure(0)); Assert.True(double.IsNaN(new NowSide().Figure(at)));
    }
}
