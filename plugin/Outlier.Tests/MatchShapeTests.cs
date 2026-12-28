using System;
using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;

// Tactics while a match is on: every box in the one it stands in, parts apart, every line whole at any width and with a bench of any length; the
// rows and buttons are where a drag and FM's own list of roles look for them; and what is said of changes, of who could come on and of the season.
public class MatchShapeTests
{
    public static IEnumerable<object[]> Sizes() => new[] { new object[] { 1697f, 668f }, new object[] { 1690f, 700f }, new object[] { 1209f, 668f }, new object[] { 1560f, 660f }, new object[] { 1734f, 760f }, new object[] { MatchShapePlan.MinW, MatchShapePlan.NeedH }, new object[] { 2300f, 760f } };
    private readonly HashSet<string> _bad = new();
    private void Check(bool ok, string what) { if (!ok) _bad.Add(what); }
    private void Said() => Assert.True(_bad.Count == 0, _bad.Count + ":\n" + string.Join("\n", _bad.Take(14)));
    private static IEnumerable<Bx> All(Bx b) => (b.Kids ?? new()).SelectMany(k => new[] { k }.Concat(All(k)));

    [Theory, MemberData(nameof(Sizes))]
    public void EveryBoxIsInsideItsParentAndPartsAreApart(float w, float h)
    {
        foreach (var (name, f) in MatchShapes.All())
        {
            var page = MatchShapePlan.Build(f, w, h); Inside(name, page, w, h);
            var parts = page.Kids; Assert.Equal(MatchShapePlan.Wide(w) ? 5 : 2, parts.Count);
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
                float top = k.Y, foot = k.Y + k.H; if (!string.IsNullOrEmpty(k.Text) && k.Kids == null) { float mid = (top + foot) / 2; (top, foot) = (mid - k.Size * 0.62f, mid + k.Size * 0.62f); }          // a line's box may be higher than its letters
                Check(k.X >= -8 && top >= -3 && k.X + k.W <= iw + 8 && foot <= ih + 5, $"{here}: {k.X},{k.Y} {k.W}x{k.H} in {iw}x{ih} ({w}x{h})");
                Inside(here, k, k.W, k.H);
            }
        }
    }

    [Theory, MemberData(nameof(Sizes))]
    public void EveryLineIsWhole(float w, float h)
    {
        foreach (var (name, f) in MatchShapes.All()) foreach (var tile in MatchShapePlan.Build(f, w, h).Kids) foreach (var k in All(tile).Where(k => !string.IsNullOrEmpty(k.Text)))
        {
            if (k.Narrow) Check(HomePlan.Slim(k.Text, k.Size) <= k.W + 1.5f, $"{name}: \"{k.Text}\" at {k.Size} in {k.W}");
            else Check(Sheet.Wide(k.Text, k.Size, k.Bold) / 1.04f <= k.W + 4.5f, $"{name}/{tile.Key} {w}x{h}: \"{k.Text}\" at {k.Size} in {k.W}");
        }
        Said();
    }

    // In a row nothing is written over anything else
    [Theory, MemberData(nameof(Sizes))]
    public void NothingInARowLiesOverItsNeighbour(float w, float h)
    {
        foreach (var (name, f) in MatchShapes.All()) foreach (var tile in MatchShapePlan.Build(f, w, h).Kids.Where(k => k.Key is "eleven" or "bench")) foreach (var row in tile.Kids.Where(k => k.Kids?.Count > 5))
        {
            var said = row.Kids.Where(k => !string.IsNullOrEmpty(k.Text)).Select(k => { float wide = Math.Min(k.W, Sheet.Wide(k.Text, k.Size, k.Bold)), x = k.Align > 0 ? k.X + k.W - wide : k.X; return (k.Text, X: x, To: x + wide); }).OrderBy(k => k.X).ToList();
            for (int i = 1; i < said.Count; i++) Check(said[i].X >= said[i - 1].To - 3, $"{name}/{tile.Key} {w}: \"{said[i - 1].Text}\" to {said[i - 1].To:0} and \"{said[i].Text}\" from {said[i].X:0}");
        }
        Said();
    }

    private static (Bx Box, float X, float Y) Where(Bx page, Func<Bx, bool> of)
    {
        (Bx, float, float)? In(Bx b, float x, float y) { foreach (var k in (b.Clip ? null : b.Kids) ?? new()) { if (of(k)) return (k, x + k.X, y + k.Y); if (In(k, x + k.X, y + k.Y) is { } r) return r; } return null; }
        return In(page, 0, 0) ?? throw new Exception("not on the page");
    }

    // FM's own list of roles opens under the button that was pressed
    [Theory, MemberData(nameof(Sizes))]
    public void TheButtonOfARoleIsWhereItIsLookedFor(float w, float h)
    {
        var f = MatchShapes.Full(); var page = MatchShapePlan.Build(f, w, h);
        foreach (var m in ShapeRule.Eleven(f)) foreach (bool with in new[] { true, false })
        {
            var (b, x, y) = Where(page, k => k.Do == $"role:{(with ? 1 : 0)}:{m.No}"); var r = MatchShapePlan.RoleAt(f, m.No, with, w, h)!.Value;
            Assert.InRange(Math.Abs(r.X - x) + Math.Abs(r.Y - y) + Math.Abs(r.W - b.W) + Math.Abs(r.H - b.H), 0, 3);
        }
        Assert.Null(MatchShapePlan.RoleAt(f, 5, true, w, h));                    // he is on the bench
    }

    // A drag begins and ends in the row that is seen there
    [Theory, MemberData(nameof(Sizes))]
    public void ARowIsFoundWhereItIsDrawn(float w, float h)
    {
        foreach (var (name, f) in MatchShapes.All())
        {
            var page = MatchShapePlan.Build(f, w, h); int n = 0;
            foreach (var m in ShapeRule.Eleven(f).Concat(ShapeRule.Bench(f)))
            {
                var (row, x, y) = Where(page.Kids.First(k => k.Key == (m.On ? "eleven" : "bench")), k => k.Kids?.Exists(q => ReferenceEquals(q.Face, m.M.P)) == true); var tile = page.Kids.First(k => k.Key == (m.On ? "eleven" : "bench"));
                var hit = MatchShapePlan.RowAt(f, tile.X + x + 60, tile.Y + y + row.H / 2, w, h); Check(hit?.Man == m && hit?.Bench == !m.On, $"{name} {w}x{h}: {m.M.Shirt} {m.No}, found {hit?.Man.No}"); n++;
            }
            if (n > 0) { Assert.Null(MatchShapePlan.RowAt(f, 300, 6, w, h)); Assert.Null(MatchShapePlan.RowAt(f, w + 20, 100, w, h)); }
        }
        Said();
    }

    [Fact]
    public void AChangeThatWaitsIsSaidByWhoTakesWhosePlace()
    {
        var f = MatchShapes.Full(); var s = Assert.Single(ShapeRule.Changes(f)); Assert.Equal((10, 5), (s.Off.No, s.On.No));
        Assert.Equal(("1 change waiting", "Scott on for Mora"), ShapeRule.Waiting(f));
        // two at once: each in the place of him he goes on for, however FM lists them
        f.Of(18).Slot = 16; f.Of(16).Slot = 5; Assert.Equal(new[] { (18, 16), (10, 5) }.OrderBy(x => x.Item1), ShapeRule.Changes(f).Select(x => (x.Off.No, x.On.No)).OrderBy(x => x.Item1));
        // only a place or a role: no name is made up
        var g = MatchShapes.Full(); g.Of(10).Slot = 9; g.Of(5).Slot = 14; Assert.Empty(ShapeRule.Changes(g)); Assert.Equal("Changes waiting", ShapeRule.Waiting(g).Count);
        Assert.Equal(("1 change waiting", "Tempo to Higher"), ShapeRule.Waiting(g, new[] { "Tempo to Higher" })); Assert.Equal(("7 changes waiting", "a, b, c, d, e and 2 more"), ShapeRule.Waiting(g, "a b c d e f g".Split(' ')));
        g.Waits = false; Assert.Equal(("", ""), ShapeRule.Waiting(g, new[] { "Tempo to Higher" }));
    }

    [Fact]
    public void NobodyIsPutForwardWhoCantComeOn()
    {
        var f = MatchShapes.Full(); var l = ShapeRule.Worth(f, 3); Assert.Equal(3, l.Count); Assert.True(l[0].Waits); Assert.All(l.Skip(1), s => Assert.False(s.Waits));
        Assert.Equal(6, l.SelectMany(s => new[] { s.Off.No, s.On.No }).Distinct().Count()); Assert.All(l, s => Assert.True(ShapeRule.Fits(s.On, s.Off)));
        foreach (var s in l.Skip(1)) s.On.Out = true;
        var other = ShapeRule.Worth(f, 3); Assert.DoesNotContain(other, s => s.On.Out); Assert.Equal(("Unavailable", true), ShapeRule.For(f, l[1].On));
        f.Subs = 1; Assert.Single(ShapeRule.Worth(f, 3));                          // the one that waits takes the last
    }

    // FM lets nobody play on before a hurt man has gone off: there is always somebody to press for him while anyone can come on
    [Fact]
    public void AHurtManAlwaysHasSomebodyToComeOn()
    {
        foreach (int no in new[] { 1, 12, 18, 9 })
        {
            var f = MatchShapes.Full(); f.Of(no).M.Hurt = true; foreach (var m in f.Men.Where(m => !m.On)) { m.M.Fit = 60; m.M.Pos = 0; } Assert.Contains(ShapeRule.Worth(f, 2), s => s.Off.No == no && !s.Waits);
            foreach (var m in f.Men.Where(m => !m.On && m.No != 44)) m.Out = true; Assert.Contains(ShapeRule.Worth(f, 2), s => s.Off.No == no && s.On.No == 44); f.Of(44).Out = true; Assert.DoesNotContain(ShapeRule.Worth(f, 2), s => s.Off.No == no);
        }
        var g = MatchShapes.Full(); g.Of(1).M.Hurt = true; Assert.Equal(20, ShapeRule.Worth(g, 3).First(s => s.Off.No == 1).On.No);                              // a goalkeeper for a goalkeeper
        g = MatchShapes.Full(); g.Of(13).M.Hurt = true; var l = ShapeRule.Worth(g, 1); Assert.Equal(13, Assert.Single(l).Off.No);                                    // before a change that waits already
    }

    [Fact]
    public void WhoWentOffOrWasSentOffIsInNeitherList()
    {
        var f = MatchShapes.Full(); f.Of(10).Went = true; f.Of(5).Came = true; f.Of(4).M.Red = true;
        var on = ShapeRule.Eleven(f).Select(m => m.No).ToList(); var off = ShapeRule.Bench(f).Select(m => m.No).ToList();
        Assert.DoesNotContain(10, on.Concat(off)); Assert.DoesNotContain(4, on.Concat(off)); Assert.Contains(5, on); Assert.Equal(10, on.Count);
    }

    // As FM gives them: 0 to 10 on the pitch, -1 for everybody else (run of 0.21.1, minute 35: Paul 8 > -1, Misffut -1 > 8)
    private static ShapeFacts AsFm()
    {
        var f = MatchShapes.Full(); f.Waits = false; int i = 0; foreach (var m in ShapeRule.Eleven(f).ToList()) m.Slot = m.Held = i++; foreach (var m in f.Men.Where(m => !m.On)) m.Slot = m.Held = -1; return f;
    }

    [Fact]
    public void WhoHasNoPlaceAnyMoreGoesOff()
    {
        var f = AsFm(); Assert.False(ShapeRule.Moving(f)); Assert.Empty(ShapeRule.Changes(f)); var (off, on) = (f.Of(10), f.Of(5)); on.Slot = off.Slot; off.Slot = -1; f.Waits = true;
        Assert.True(ShapeRule.Moving(f)); var s = Assert.Single(ShapeRule.Changes(f)); Assert.Equal((10, 5, true), (s.Off.No, s.On.No, s.Waits)); Assert.Equal(("1 change waiting", "Scott on for Mora"), ShapeRule.Waiting(f));
        Assert.Equal((10, 5, true), ShapeRule.Worth(f, 3).Select(x => (x.Off.No, x.On.No, x.Waits)).First()); Assert.Single(ShapeRule.Worth(f, 3), x => x.Off.No == 10);
        // not said is not gone, and a list FM is filling again takes nobody off
        var g = AsFm(); foreach (var m in g.Men) m.Slot = ShapeMan.Unsaid; Assert.False(ShapeRule.Moving(g)); Assert.Empty(ShapeRule.Changes(g)); foreach (var m in g.Men) m.Slot = -1; Assert.Empty(ShapeRule.Changes(g));
    }

    [Fact]
    public void AHurtManWhoGoesOffForNobodyIsStillOfferedSomebody()
    {
        var f = AsFm(); f.Of(9).M.Hurt = true; f.Of(9).Slot = -1; f.Waits = true; Assert.Contains(ShapeRule.Worth(f, 2), s => s.Off.No == 9 && s.On != null && !s.Waits);
        f.Subs = 0; Assert.Empty(ShapeRule.Worth(f, 2));
        // all that is left waits already: it stays in the list
        var g = AsFm(); g.Subs = 1; g.Of(5).Slot = g.Of(10).Slot; g.Of(10).Slot = -1; g.Of(9).M.Hurt = true; var one = Assert.Single(ShapeRule.Worth(g, 1)); Assert.Equal((10, 5, true), (one.Off.No, one.On.No, one.Waits));
    }

    [Fact]
    public void FmsWordsForWhoCantPlay()
    {
        Assert.Equal(new[] { false, true, true, false, false, false }, new[] { -1, 0, 1, 2, 3, 4 }.Select(ShapeRule.Hurt)); Assert.Equal(new[] { false, false, true, true, true, true }, new[] { -1, 0, 1, 2, 3, 4 }.Select(ShapeRule.Out));
    }

    // A press FM doesn't take must not end in nothing: then its own page is shown
    [Theory, InlineData(8, -1, -1, 8, false, true, true), InlineData(8, 8, -1, -1, false, false, false), InlineData(8, 8, -1, -1, false, true, true), InlineData(8, 8, -1, -1, true, true, false),
        InlineData(8, -1, -1, 8, true, true, true), InlineData(-2, -2, -2, -2, true, true, true), InlineData(-2, -2, -2, -2, false, false, false)]
    public void APressIsTakenWhenAPlaceChanges(int offWas, int offIs, int onWas, int onIs, bool waited, bool waits, bool took) => Assert.Equal(took, ShapeRule.Took(offWas, offIs, onWas, onIs, waited, waits));

    // What FM's pitches left of the page in the runs: 16:9 (0.47.0) and 21:9 (since 0.22)
    [Theory]
    [InlineData(1130, true)]
    [InlineData(642, false)]                    // 16:9 with both pitches: FM has its page until there is one again
    [InlineData(1704, true)]
    [InlineData(1216, true)]
    public void OursGoesAsideOnlyWhereBothPitchesLeaveTooLittle(float left, bool ours) => Assert.Equal(ours, left >= ShapeRule.Least);

    // The run of 0.21.4: FM's pitch to 510, our page given 524 and not shown yet, so without a place in FM's engine (0). It has to come on
    [Fact]
    public void APageNotShownYetBeginsWhereItWasPut()
    {
        Assert.True(ShapeRule.Begins(false, 0, 0, 524) > 510); Assert.True(ShapeRule.Begins(false, 0, 30, 494) > 510);
        Assert.Equal(480, ShapeRule.Begins(true, 480, 0, 524));                  // shown: where it really is
    }

    [Theory, InlineData(0.02f, 0.1f, false), InlineData(0.09f, 0.2f, true), InlineData(0.02f, 0.6f, true)]
    public void ItComesOnOnceItsPlaceStands(float still, float since, bool shown) => Assert.Equal(shown, ShapeRule.Settled(still, since));

    // Two seconds may go by from the mouse to the choice in FM's list, and a round may end without FM's answers
    [Theory, InlineData(2.9f, 5, false), InlineData(3.1f, 0, false), InlineData(3.1f, 1, false), InlineData(3.1f, 2, true), InlineData(7.9f, 1, false), InlineData(8.1f, 0, true)]
    public void FmHasItsTimeToTakeAPress(float since, int rounds, bool late) => Assert.Equal(late, ShapeRule.Late(since, rounds));

    // FM's steps of a man's happiness with his playing time (PlayingTimeHappinessDataCollection): a step holds up to its number
    [Theory, InlineData(double.NaN, 0), InlineData(-101, 0), InlineData(-100, 1), InlineData(-40, 1), InlineData(-39, 2), InlineData(-20, 3), InlineData(0, 4), InlineData(20, 4), InlineData(21, 5), InlineData(74, 6), InlineData(100, 7), InlineData(140, 7)]
    public void HappinessIsFmsOwnStep(double n, int step) { Assert.Equal(step, ShapeRule.Happy(n)); Assert.Equal(ShapeRule.HappyTo.Length, ShapeRule.HappyWords.Length); }

    [Theory, InlineData("Seemed calm coming onto the pitch", "Calm"), InlineData("Struggling to meet personal expectations", "Struggling"), InlineData("Looking ill-disciplined", "Looking ill-disciplined"), InlineData("Motivated", "Motivated")]
    public void ALongLookIsOneWordWhereThereIsNoRoom(string s, string brief) => Assert.Equal(brief, MatchShapePlan.Brief(s));

    [Fact]
    public void TweaksThatDontFitAreCounted()
    {
        var l = new[] { "Overload the Left Flank", "Hold a Higher Line", "Swap the Wide Men Over" };
        Assert.Equal((l[0], 2), MatchShapePlan.Listed(l, 260, 13)); Assert.Equal((string.Join(", ", l), 0), MatchShapePlan.Listed(l, 700, 13)); Assert.Equal(("", 0), MatchShapePlan.Listed(Array.Empty<string>(), 300, 13));
    }

    // 0.21.6: FM's bar still had Paul (10) in the eleven when Perez (35) stood in his place on the pitch, and no word said who comes on
    [Fact]
    public void ThePitchSaysWhoHasWhichPlace()
    {
        int[] nos = { 1, 2, 3, 4, 5, 6, 7, 8, 10, 20, 9 }, slots = Enumerable.Range(0, 11).ToArray(); var l = ShapeRule.Stand(nos, slots); Assert.Equal(11, l.Count); Assert.Equal(8, l[10]);
        int[] after = nos.Select(n => n == 10 ? 35 : n).ToArray(); l = ShapeRule.Stand(after, slots); Assert.Equal(8, l[35]); Assert.False(l.ContainsKey(10));
        // both pitches: the same twice; while one of them is behind, nothing is said
        Assert.Equal(11, ShapeRule.Stand(nos.Concat(nos).ToArray(), slots.Concat(slots).ToArray()).Count); Assert.Null(ShapeRule.Stand(after.Concat(nos).ToArray(), slots.Concat(slots).ToArray()));
        // ten men, and a marker of nobody; no places told; too few heard yet
        Assert.Equal(10, ShapeRule.Stand(nos.Select(n => n == 7 ? -1 : n).ToArray(), slots).Count); Assert.Equal(8, ShapeRule.Stand(nos, slots.Select(_ => -1).ToArray())[10]);
        Assert.Null(ShapeRule.Stand(nos.Select((n, i) => i < 6 ? n : -1).ToArray(), slots));
        l = ShapeRule.Stand(after, slots); Assert.Equal(8, ShapeRule.Slot(l, 35, 16)); Assert.Equal(-1, ShapeRule.Slot(l, 10, 8)); Assert.Equal(14, ShapeRule.Slot(l, 17, 14));
    }

    // As FM's pitch has it after a change in its list and before Confirm: the lists and the bar say who comes on for whom; and after it nobody "goes off" who came on
    [Fact]
    public void AChangeIsToldByThePitch()
    {
        var f = AsFm(); f.Waits = true; var off = ShapeRule.Eleven(f).First(m => m.Held == 8 || m.Slot == 8); var on = ShapeRule.Bench(f)[0]; foreach (var m in f.Men) m.Held = m.Slot;
        var nos = f.Men.Where(m => m.Slot is >= 0 and < 11).ToList(); var stand = ShapeRule.Stand(nos.Select(m => m == off ? on.No : m.No).ToArray(), nos.Select(m => m.Slot).ToArray());
        foreach (var m in f.Men) m.Slot = ShapeRule.Slot(stand, m.No, m.Slot);
        var swap = Assert.Single(ShapeRule.Changes(f)); Assert.Same(off, swap.Off); Assert.Same(on, swap.On); Assert.True(ShapeRule.Leaves(off)); Assert.Equal($"{on.M.Says} on for {off.M.Says}", ShapeRule.Waiting(f).Who);
        on.Came = on.Sub = true; off.Went = true; f.Waits = false; Assert.False(ShapeRule.Leaves(on)); Assert.Empty(ShapeRule.Changes(f)); Assert.False(ShapeRule.Moving(f));
    }

    // 0.21.5, minute 31: FM's bar gives no place to the two who came on, and no longer has the two they came on for
    [Fact]
    public void WhoCameOnDoesntGoOffAndWhoWentOffIsGone()
    {
        var f = AsFm(); var on = f.Of(5); var off = f.Of(10); on.Came = on.Sub = true; on.Slot = -1; on.Held = -1; Assert.True(on.On);
        Assert.Equal(12, ShapeRule.Eleven(f).Count); ShapeRule.Gone(f, f.Men.Where(m => m != off).Select(m => m.No), f.Men.Where(m => m.On && m != off).Select(m => m.No));
        Assert.True(off.Went); Assert.False(off.On); Assert.Equal(11, ShapeRule.Eleven(f).Count); Assert.DoesNotContain(off, ShapeRule.Bench(f)); Assert.Empty(ShapeRule.Changes(f)); Assert.False(ShapeRule.Moving(f));
        // the rows of FM's table have a place for him: taken off again, he goes off like anybody
        on.Slot = on.Held = 9; Assert.False(ShapeRule.Moving(f)); var next = ShapeRule.Bench(f)[0]; on.Slot = -1; next.Slot = 9; var s = Assert.Single(ShapeRule.Changes(f)); Assert.Equal((on, next), (s.Off, s.On)); Assert.True(ShapeRule.Moving(f));
    }

    [Theory, InlineData("Struggling to meet personal expectations", 2, "Struggling"), InlineData("Motivated", 1, "Motivated"), InlineData("Looks motivated and focused", 2, "Motivated")]
    public void HowHeLooksIsNeverCutOff(string mood, int lines, string word)
    {
        foreach (float high in new[] { 30f, 32, 36, 42 })
        {
            var r = new Bx { W = 400, H = high }; MatchShapePlan.Mood(r, 0, high, 120, 14, new NowMan { Mood = mood }); var t = Assert.Single(r.Kids); Assert.Contains(t.Text, new[] { word, mood }); Assert.True(t.Size >= 10.5f);      // 0.22.0: in letters of 10 among those of 14
            if (t.Wrap) { Assert.True(ReportPlan.Lines(t.Text, t.Size, 120) <= lines); Assert.True(t.H <= high + 0.5f && t.Y >= -0.5f && t.Size >= 9); } else Assert.True(Sheet.Wide(t.Text, t.Size) <= 120);
        }
    }

    [Fact]
    public void ThePageIsDrawnOnceItsPlaceStandsStill() { Assert.False(ShapeRule.Drawn(1, 0.1f)); Assert.False(ShapeRule.Drawn(3, 0.2f)); Assert.True(ShapeRule.Drawn(4, 0.1f)); Assert.True(ShapeRule.Drawn(1, 0.5f)); }

    [Fact]
    public void TheLogSaysHowSmoothlyAMenuCame()
    {
        var s = new Smooth(); Assert.False(s.Add(16)); Assert.False(s.Add(206)); Assert.False(s.Add(40)); for (int i = 0; i < 14; i++) Assert.False(s.Add(16)); Assert.True(s.Add(16));
        Assert.Equal("longest frame 206 ms (number 2 of 18 in 502 ms), 2 over 34 ms", s.Says);
    }
}
