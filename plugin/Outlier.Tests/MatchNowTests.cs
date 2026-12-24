using System;
using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;

// The match page and what opens over it: every box in the one it stands in, parts apart, every line whole and none over another, early and late,
// with little said and with everything; what it keeps while FM fills its lists again; and what its sentences say.
public class MatchNowTests
{
    public static IEnumerable<object[]> Sizes() => new[] { new object[] { 2239f, 754f }, new object[] { 2258f, 757f }, new object[] { 2296f, 754f }, new object[] { 2236f, 800f }, new object[] { 2900f, 754f } };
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
            var parts = page.Kids.Where(k => k.Key is not null and not "ground" and not "shade" and not "card" && k.Kids != null && k.Key != null).Where(k => MatchNowPlan.Parts.Contains(k.Key)).ToList();
            Assert.Equal(MatchNowPlan.Parts.Length - 1, parts.Count);
            foreach (var a in parts) foreach (var b in parts)
                if (a != b) Check(!(a.X + 1 < b.X + b.W && b.X + 1 < a.X + a.W && a.Y + 1 < b.Y + b.H && b.Y + 1 < a.Y + a.H), $"{name}: {a.Key} and {b.Key}");
        }
        Said();
        void Inside(string at, Bx b, float iw, float ih)
        {
            foreach (var k in b.Kids ?? new())
            {
                string here = $"{at}/{k.Key ?? k.Text ?? "box"}";
                Check(k.W >= 0 && k.H >= 0, here + $" is {k.W} x {k.H}");
                Check(k.X >= -8 && k.Y >= -2 && k.X + k.W <= iw + 8 && k.Y + k.H <= ih + 4, $"{here}: {k.X},{k.Y} {k.W}x{k.H} in {iw}x{ih} ({w}x{h})");
                Inside(here, k, k.W, k.H);
            }
        }
    }

    // Nathan 23 Dec 00:32: "names should never appear cut off"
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

    // FM's live pitch is seen through the page: nothing of it lies there but its heading and what it says
    [Theory, MemberData(nameof(Sizes))]
    public void NothingLiesOnFmsPitch(float w, float h)
    {
        var (px, py, pw, ph) = MatchNowPlan.Pitch(w);
        foreach (var (name, f) in MatchNows.All()) foreach (string part in MatchNowPlan.Parts) Look(MatchNowPlan.Part(f, part, w, h), 0, 0, $"{name}/{part}");
        Said();
        void Look(Bx b, float x, float y, string at)
        {
            x += b.X; y += b.Y;
            if (b.Fill != null || b.Text != null || b.Face != null || b.Pic is { Key: not null } && !at.EndsWith("ground")) Check(x + b.W <= px + 1 || x >= px + pw - 1 || y + b.H <= py + 1 || y >= py + ph - 1, $"{at}: {x},{y} {b.W}x{b.H} {b.Text}");
            foreach (var k in b.Kids ?? new()) Look(k, x, y, at);
        }
    }

    [Fact]
    public void EveryPlayerOpensHisMatchAndOnlyYoursCanBeTold()
    {
        var f = MatchNows.Full(); f.OursHome = true;
        foreach (var s in new[] { f.Home, f.Away }) foreach (var m in s.Men)
        {
            var row = All(MatchNowPlan.Part(f, m.Home ? "team0" : "team1", 2258, 757)).Single(b => b.Do == "man:" + m.Id);
            Assert.True(row.Lit);
            var card = MatchNowCard.Build(f, row.Do, 2258, 757); Assert.NotNull(card);
            Assert.Equal(m.Home ? 4 : 0, All(card).Count(b => b.Do?.StartsWith("say:") == true));
            Assert.Contains(All(card), b => b.Do == "close" && b.W == 2258);
        }
        Assert.Null(MatchNowCard.Build(f, "man:0:98", 2258, 757)); Assert.Null(MatchNowCard.Build(new NowFacts(), "table", 2258, 757));
    }

    [Fact]
    public void AmongAllThatPlayTheFewestLossesAndTheMostPassesAreFirst()
    {
        var f = MatchNows.Full(); var all = f.Home.Men.Concat(f.Away.Men).ToList();
        var most = all.OrderByDescending(m => m.V[NowRule.Pass]).First(); var least = all.OrderBy(m => m.V[NowRule.Lost]).First();
        Assert.Equal((1, 1f), MatchNowCard.Rank(f, most, NowRule.Pass, false)); Assert.Equal(1, MatchNowCard.Rank(f, least, NowRule.Lost, true).Rank);
        var none = all.First(m => m.V[NowRule.Key] == 0); Assert.Equal((0, 0f), MatchNowCard.Rank(f, none, NowRule.Key, false));
        most.V[NowRule.Pass] = double.NaN; Assert.Equal((0, 0f), MatchNowCard.Rank(f, most, NowRule.Pass, false));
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

    // ---- what is kept (Nathan 23 Dec 22:34: "The menu keeps flashing when playing the match") -----------------------------------------------------------------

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

    [Fact]
    public void AChangeComesFromTheMinutesOfBoth()
    {
        var f = new NowFacts { Minute = 61 }; var b = new NowBook(f); var all = Eleven(); b.Pitch(false, all);
        all[10] = Row(19, Spots.Mask("ST")); all[10].On = 61; b.Pitch(false, all); b.Squad(false, new[] { new NowSaid { No = 11, Off = 61 } }); b.Events();
        Assert.Equal("Man 19 on for Man 11", NowRule.Said(Assert.Single(f.Events))); Assert.Contains(f.Away.Rest, m => m.No == 11); Assert.Equal(11, f.Away.Men.Count);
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
        Assert.Equal("Bournemouth move up to 2nd position. BOU 0 - 0 BUR", NowRule.Advice(new[] { "BOU", "0 - 0", "BUR", "Bournemouth move up to 2nd position" })); Assert.Equal("", NowRule.Advice(Array.Empty<string>()));
    }

    [Fact]
    public void WhoIsOnTopFollowsTheLastTenMinutes()
    {
        Assert.Equal("Roda, since half time.", NowRule.OnTop(new[] { -.5f, -.5f, -.5f, -.5f, -.5f, -.5f, -.5f, -.5f, -.5f, .4f, .5f, .6f }, 59, "Roda", "Ajax"));
        Assert.Equal("Ajax, from the start.", NowRule.OnTop(new[] { -.5f, -.4f }, 9, "Roda", "Ajax")); Assert.Equal("", NowRule.OnTop(Array.Empty<float>(), 3, "Roda", "Ajax"));
    }
}
