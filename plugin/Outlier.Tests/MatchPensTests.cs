using System;
using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;

// What a page drawn over one of FM's has to keep to at any size: every box in the one it stands in, parts apart, every line whole, nothing over its neighbour
internal static class Sound
{
    internal static IEnumerable<Bx> All(Bx b) => (b.Kids ?? new()).SelectMany(k => new[] { k }.Concat(All(k)));
    internal static (Bx Box, float X, float Y) Where(Bx page, Func<Bx, bool> of)
    {
        (Bx, float, float)? In(Bx b, float x, float y) { foreach (var k in (b.Clip ? null : b.Kids) ?? new()) { if (of(k)) return (k, x + k.X, y + k.Y); if (In(k, x + k.X, y + k.Y) is { } r) return r; } return null; }
        return In(page, 0, 0) ?? throw new Exception("not on the page");
    }

    internal static void Page(string name, Bx page)
    {
        var bad = new HashSet<string>(); void Check(bool ok, string what) { if (!ok) bad.Add(what); }
        var parts = page.Kids.Where(k => k.Key != "ground").ToList();
        foreach (var a in parts) foreach (var b in parts) if (a != b) Check(!(a.X + 1 < b.X + b.W && b.X + 1 < a.X + a.W && a.Y + 1 < b.Y + b.H && b.Y + 1 < a.Y + a.H), $"{a.Key} lies over {b.Key}");
        void Inside(string at, Bx b, bool tall)
        {
            foreach (var k in (b.Clip ? null : b.Kids) ?? new())
            {
                string here = $"{at}/{k.Key ?? k.Text ?? "box"}"; Check(k.W >= 0 && k.H >= 0, here + $" is {k.W} x {k.H}");
                float top = k.Y, foot = k.Y + k.H; if (!string.IsNullOrEmpty(k.Text) && k.Kids == null && !k.Wrap) { float mid = (top + foot) / 2; (top, foot) = (mid - k.Size * 0.62f, mid + k.Size * 0.62f); }
                Check(k.X >= -8 && top >= -3 && k.X + k.W <= b.W + 8 && (tall || foot <= b.H + 5), $"{here}: {k.X},{k.Y} {k.W}x{k.H} in {b.W}x{b.H}"); Inside(here, k, k.Scrolls);
            }
        }
        Inside("", page, false);
        foreach (var tile in page.Kids) foreach (var k in All(tile).Where(k => !string.IsNullOrEmpty(k.Text) && !k.Wrap))
            if (k.Narrow) Check(HomePlan.Slim(k.Text, k.Size) <= k.W + 1.5f, $"\"{k.Text}\" at {k.Size} in {k.W}"); else Check(Sheet.Wide(k.Text, k.Size, k.Bold) / 1.04f <= k.W + 4.5f, $"{tile.Key}: \"{k.Text}\" at {k.Size} in {k.W}");
        foreach (var row in page.Kids.SelectMany(All).Where(k => k.Kids?.Count(x => !string.IsNullOrEmpty(x.Text)) > 1))
        {
            var said = row.Kids.Where(k => !string.IsNullOrEmpty(k.Text) && !k.Wrap).Select(k => { float wide = Math.Min(k.W, Sheet.Wide(k.Text, k.Size, k.Bold)), x = k.Align > 0 ? k.X + k.W - wide : k.Align == 0 ? k.X + (k.W - wide) / 2 : k.X, mid = k.Y + k.H / 2; return (k.Text, X: x, To: x + wide, Top: mid - k.Size * 0.5f, Foot: mid + k.Size * 0.5f); }).ToList();
            for (int i = 0; i < said.Count; i++) for (int j = i + 1; j < said.Count; j++) { var (a, b) = (said[i], said[j]); Check(a.To - 3 <= b.X || b.To - 3 <= a.X || a.Foot <= b.Top + 1 || b.Foot <= a.Top + 1, $"\"{a.Text}\" {a.X:0} to {a.To:0} and \"{b.Text}\" {b.X:0} to {b.To:0}"); }
        }
        // what can be pressed doesn't lie under anything else that can
        Assert.True(bad.Count == 0, $"{name}: {bad.Count}:\n" + string.Join("\n", bad.Take(14)));
    }
}

// Penalties while a match is on: the page at any size and with any number of takers, where a drag looks for a row, and what is said of whom
public class MatchPensTests
{
    public static IEnumerable<object[]> Sizes() => new[] { new object[] { 2258f, 788f }, new object[] { 2230f, 760f }, new object[] { 2100f, 700f }, new object[] { MatchPensPlan.MinW, MatchPensPlan.NeedH }, new object[] { 2600f, 940f }, new object[] { 1900f, 1000f } };

    [Theory, MemberData(nameof(Sizes))]
    public void ThePageIsSound(float w, float h)
    {
        Assert.True(MatchPensPlan.Fits(w, h)); foreach (var (name, f) in MatchPenalties.All()) { var page = MatchPensPlan.Build(f, w, h); Assert.Equal(MatchPensPlan.Parts.Length, page.Kids.Count); Sound.Page($"{name} {w}x{h}", page); }
    }

    [Theory, MemberData(nameof(Sizes))]
    public void ARowIsWhereADragLooksForIt(float w, float h)
    {
        var f = MatchPenalties.Full(); var page = MatchPensPlan.Build(f, w, h);
        float men = page.Kids.Find(k => k.Key == "men").Y, takers = page.Kids.Find(k => k.Key == "takers").Y;
        if (page.Kids.Find(k => k.Key == "men").Kids.Exists(k => k.Scrolls)) Assert.Null(MatchPensPlan.ManAt(f, MatchPensPlan.RightX + 200, men + 100, w, h));          // a list that scrolls has only its buttons
        else foreach (var m in PenRule.Could(f))
        {
            var (b, x, y) = Sound.Where(page.Kids.Find(k => k.Key == "men"), k => k.Do == "man:" + m.M.Id); Assert.Same(m, MatchPensPlan.ManAt(f, MatchPensPlan.RightX + 200, men + y + b.H / 2, w, h));
        }
        for (int i = 0; i < f.Takers.Count; i++)
        {
            var (b, x, y) = Sound.Where(page.Kids.Find(k => k.Key == "takers"), k => k.Do == "man:" + f.Takers[i].Man.M.Id); Assert.Same(f.Takers[i], MatchPensPlan.TakerAt(f, 100, takers + y + b.H / 2, h));
            Assert.Equal(i, MatchPensPlan.DropAt(f, 100, takers + y + 3, h)); Assert.Equal(i + 1, MatchPensPlan.DropAt(f, 100, takers + y + b.H, h));
        }
        Assert.Null(MatchPensPlan.DropAt(f, 900, 100, h)); Assert.Null(MatchPensPlan.DropAt(f, 100, h - 20, h)); Assert.Null(MatchPensPlan.ManAt(f, 100, 100, w, h)); Assert.Null(MatchPensPlan.ManAt(f, w - 40, 100, w, h));      // the button beside a row isn't the row
    }

    [Fact]
    public void WhoTakesItIsTheFirstOnThePitch()
    {
        var f = MatchPenalties.Full(); Assert.Equal(0, PenRule.Now(f)); f.Of(9).On = false; f.Of(9).Gone = true; Assert.Equal(1, PenRule.Now(f)); Assert.Equal("Gone off", PenRule.Where(f.Takers[0])); Assert.Equal("WB (R)", PenRule.Where(f.Takers[1]));
        Assert.DoesNotContain(PenRule.Could(f), m => m.No == 9); foreach (var m in f.Men) m.On = false; Assert.Equal(-1, PenRule.Now(f)); Assert.Equal("On the bench", PenRule.Where(f.Takers[1]));
    }

    [Fact]
    public void BestFirst()
    {
        var f = MatchPenalties.Full(); var l = PenRule.Could(f); Assert.Equal(20, l.Count); Assert.Equal(new[] { 9, 2, 8 }, l.Take(3).Select(m => m.No)); Assert.Equal(20, l[^1].No);
        for (int i = 1; i < l.Count; i++) Assert.True(l[i - 1].At.Taking + l[i - 1].At.Calm >= l[i].At.Taking + l[i].At.Calm);
    }

    [Fact]
    public void ATakerIsPutToHisMan()
    {
        var f = MatchPenalties.Full(); f.Of(9).M.Rec = 40; f.Of(2).M.Rec = 41; f.Takers.Clear(); var hall = new Named { Name = f.Of(8).M.P.Name };
        f.Takers.Add(new PenTaker { Rec = 41 }); f.Takers.Add(new PenTaker { No = 2, Rec = 99 }); f.Takers.Add(new PenTaker { No = 8, Rec = 7, P = hall }); f.Takers.Add(new PenTaker()); f.Takers.Add(new PenTaker { No = 9, Rec = 40 });
        PenRule.Match(f); Assert.Equal(2, f.Takers[0].Man.No); Assert.Null(f.Takers[1].Man); Assert.Equal(8, f.Takers[2].Man.No); Assert.Null(f.Takers[3].Man); Assert.Equal(9, f.Takers[4].Man.No); Assert.Equal("Not in today's squad", PenRule.Where(f.Takers[1]));       // another club's 2, or one who has left it
    }

    [Theory]
    [InlineData(6.4, 4, 6, "Rated 6.4 today, 4 of 6 shots on target saved.")]
    [InlineData(6.7, 0, 0, "Rated 6.7 today, no shot on target to save yet.")]
    [InlineData(7.1, 3, 2, "Rated 7.1 today, 3 saves.")]
    [InlineData(double.NaN, 1, 2, "1 of 2 shots on target saved.")]
    [InlineData(7.0, double.NaN, 2, "Rated 7.0 today.")]
    [InlineData(double.NaN, double.NaN, 0, "")]
    public void WhatTheKeeperHasDone(double rating, double saves, double on, string says)
    {
        var f = MatchPenalties.Full(); var k = PenRule.Keeper(f); Assert.Equal("Weiß", k.Says); k.Rating = rating; k.V[NowRule.Saves] = saves; int at = Array.FindIndex(NowRule.Stats, s => s.Path == "ShotsOnTarget"); f.Match.Home.S[at] = on; Assert.Equal(says, PenRule.Today(f, k));
        f.Match.Home.S[at] = double.NaN; foreach (var m in f.Match.Home.Men) m.V[NowRule.OnGoal] = double.NaN; f.Of(9).M.V[NowRule.OnGoal] = on; Assert.Equal(says, PenRule.Today(f, k));          // added up from the players' own
    }

    [Fact]
    public void WhatWasSaidOnceStays()
    {
        var a = new PenSkill { Taking = 15, Calm = 17, Taken = 2 }; a.Take(new PenSkill { Taking = 16, Scored = 1 }); Assert.Equal((16.0, 17.0, 1.0, 2.0), (a.Taking, a.Calm, a.Scored, a.Taken));
        var b = new PenSkill { Taken = 3 }; b.Fill(a); Assert.Equal((16.0, 17.0, 1.0, 3.0), (b.Taking, b.Calm, b.Scored, b.Taken));
    }

    [Fact]
    public void TheSeasonIsSaidOnlyWhereThereWasOne()
    {
        Assert.Equal("", new PenSkill { Scored = 0, Taken = 0 }.Season); Assert.Equal("", new PenSkill().Season); Assert.Equal("0 of 1", new PenSkill { Scored = 0, Taken = 1 }.Season); Assert.Equal("", new PenSkill { Taken = 2 }.Season);
    }
}
