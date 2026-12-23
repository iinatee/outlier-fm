using System;
using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;

// Home in its two layouts: every box inside the one it stands in, no tile over another or over FM's own two, the page full, every line
// whole, for each kind of day, at the sizes the page can have; and what the match at the top says on which day.
public class HomePlanTests
{
    public static IEnumerable<object[]> Sizes() => new[] { new object[] { 2061f, 889f }, new object[] { 1960f, 840f }, new object[] { 2257.5f, 889f }, new object[] { 2061f, 940f }, new object[] { 3000f, 1200f } };

    [Theory, MemberData(nameof(Sizes))]
    public void EveryBoxIsInsideItsParentAndThePageIsFull(float w, float h)
    {
        foreach (var (name, page) in Homes.Pages(w, h))
        {
            Inside(name, page, w, h);
            var cells = HomePlan.Cells(name.StartsWith("home-b") ? HomePlan.FrontPage : HomePlan.Matchday, w, h);
            var all = page.Kids.Select(k => (k.Key, k.X, k.Y, k.W, k.H)).ToList();
            void Fm(string key, HomePlan.Cell c) => all.Add((key, c.X, c.Y, c.W, c.H));
            Fm("fm messages", cells.Messages); Fm("fm news", cells.News);
            if (all.All(a => a.Key != "week")) Fm("fm week", cells.Week);
            Assert.Equal(7, all.Select(a => a.Key).Distinct().Count());
            foreach (var a in all) foreach (var b in all)
                if (a.Key != b.Key) Assert.False(a.X < b.X + b.W && b.X < a.X + a.W && a.Y < b.Y + b.H && b.Y < a.Y + a.H, $"{name}: {a.Key} and {b.Key}");
            Assert.Equal(14, all.Min(a => a.X), 1f); Assert.Equal(12, all.Min(a => a.Y), 1f);
            Assert.Equal(w - 14, all.Max(a => a.X + a.W), 1f); Assert.Equal(h - 12, all.Max(a => a.Y + a.H), 1f);
            // nothing left empty but the gaps
            float room = (w - 28 + 12) * (h - 24 + 12), used = all.Sum(a => (a.W + 12) * (a.H + 12));
            Assert.InRange(used / room, 0.998f, 1.002f);
            // FM's messages have five buttons and four signs in their head
            Assert.True(cells.Messages.W >= 460);
            Assert.All(all.Where(a => a.Key.StartsWith("fm")), a => Assert.True(a.W >= 390 && a.H >= 130, $"{name}: {a.Key} {a.W} x {a.H}"));
        }
        void Inside(string at, Bx b, float iw, float ih)
        {
            foreach (var k in b.Kids ?? new())
            {
                string here = $"{at}/{k.Key ?? k.Text ?? "box"}";
                Assert.True(k.W > 0 && k.H > 0, here + $" is {k.W} x {k.H}");
                Assert.True(k.X >= -1.5f && k.Y >= -1.5f && k.X + k.W <= iw + 1.5f && k.Y + k.H <= ih + 1.5f, $"{here}: {k.X},{k.Y} {k.W}x{k.H} in {iw}x{ih}");
                Inside(here, k, k.Edge != null ? k.W - 2 : k.W, k.Edge != null ? k.H - 2 : k.H);
            }
        }
    }

    // Nathan 23 Dec 00:32: "names should never appear cut off"
    [Theory, MemberData(nameof(Sizes))]
    public void EveryLineIsWhole(float w, float h)
    {
        foreach (var (name, page) in Homes.Pages(w, h)) foreach (var k in All(page).Where(k => !string.IsNullOrEmpty(k.Text)))
        {
            if (k.Wrap) Assert.True(ReportPlan.High(ReportPlan.Lines(k.Text, k.Size, k.W, k.Bold), k.Size) <= k.H + 1.5f, $"{name}: \"{k.Text}\" wraps past {k.H}");
            else if (k.Narrow) Assert.True(HomePlan.Slim(k.Text, k.Size) <= k.W + 1.5f || k.Size <= 16.5f, $"{name}: \"{k.Text}\" at {k.Size} in {k.W}");
            else Assert.True(Sheet.Wide(k.Text, k.Size, k.Bold) / 1.04f <= k.W + 1.5f, $"{name}: \"{k.Text}\" at {k.Size} in {k.W}");
        }
    }

    // The Layout button stands on nothing that says something or can be pressed
    [Theory, MemberData(nameof(Sizes))]
    public void TheLayoutButtonIsFree(float w, float h)
    {
        foreach (var (name, page) in Homes.Pages(w, h))
        {
            var c = HomePlan.Cells(name.StartsWith("home-b") ? HomePlan.FrontPage : HomePlan.Matchday, w, h).Button;
            Walk(page, 0, 0);
            void Walk(Bx b, float x, float y)
            {
                foreach (var k in b.Kids ?? new())
                {
                    float kx = x + k.X, ky = y + k.Y;
                    if (!string.IsNullOrEmpty(k.Text) || k.Badge != null || k.Face != null || k.Do != null)
                    {
                        float tw = k.Text != null && !k.Wrap && k.Align < 0 ? Math.Min(k.W, Sheet.Wide(k.Text, k.Size, k.Bold)) : k.W;
                        if (k.Badge == null) Assert.False(kx < c.X + c.W && c.X < kx + tw && ky < c.Y + c.H && c.Y < ky + k.H, $"{name} {w}x{h}: {k.Text ?? k.Do ?? "picture"} under the button");
                    }
                    Walk(k, kx, ky);
                }
            }
        }
    }

    [Fact]
    public void ScreensNarrowerThanAnUltrawideKeepFmsTiles()
    {
        Assert.True(HomePlan.Fits(2061, 889)); Assert.True(HomePlan.Fits(2257.5f, 889));
        Assert.False(HomePlan.Fits(1680, 889)); Assert.False(HomePlan.Fits(2061, 700));
    }

    [Fact]
    public void NothingIsSaidToBeMissingBeforeFmHasAnswered()
    {
        for (int d = 0; d < 2; d++)
        {
            string[] Said(HomeFacts f) => All(HomePlan.Build(f, d, 2061, 889)).Where(b => b.Text != null).Select(b => b.Text).ToArray();
            Assert.DoesNotContain(Said(new HomeFacts()), s => s.StartsWith("No"));
            Assert.Contains("No match arranged", Said(new HomeFacts { Settled = true }));
        }
    }

    [Fact]
    public void WhatTheTopSaysGoesByTheDay()
    {
        Game On(string day, bool over) => new() { Day = day, Over = over, Score = over ? "2 - 0" : "", Opp = new Named { Name = "x" } };
        int Face((int, int, int) today, params Game[] g) { var f = new HomeFacts { Today = today, Settled = true }; f.Games.AddRange(g); return f.Face; }
        Assert.Equal(0, Face((2033, 10, 6), On("18/9/2033", true), On("9/10/2033", false)));
        Assert.Equal(1, Face((2033, 9, 19), On("18/9/2033", true), On("9/10/2033", false)));
        Assert.Equal(1, Face((2033, 9, 18), On("18/9/2033", true), On("9/10/2033", false)));
        Assert.Equal(0, Face((2033, 9, 19), On("18/9/2033", true), On("20/9/2033", false)));     // one tomorrow comes first
        Assert.Equal(2, Face((2033, 7, 1), On("20/5/2033", true), On("7/8/2033", false)));
        Assert.Equal(2, Face((2033, 6, 1)));
    }

    [Fact]
    public void TheLastMeetingIsSaidInWords()
    {
        var f = Homes.Days();
        Assert.Equal(("Eredivisie at Euroborg", "You won the last one 2 - 1, on 1 May"), HomePlan.About(f));
        f.Meeting.Score = "1 - 3"; f.Meeting.Result = -1; f.Meeting.Day = "28/12/2032";
        Assert.Equal("They won the last one 3 - 1, on 28 December 2032", HomePlan.About(f).Before);
        f.Meeting.Score = "0 - 0"; f.Meeting.Result = 0;
        Assert.Equal("The last one ended 0 - 0, on 28 December 2032", HomePlan.About(f).Before);
        Assert.Equal("In 3 days", HomePlan.InDays(f));
        f.Today = (2033, 10, 8); Assert.Equal("Tomorrow", HomePlan.InDays(f));
        f.Today = (2033, 10, 9); Assert.Equal("Today", HomePlan.InDays(f));
    }

    [Theory]
    [InlineData("Attacking Wings", 3)] [InlineData("Defending Set Pieces", 5)] [InlineData("Match Tactics", 2)] [InlineData("Rest", 6)] [InlineData("Travel", 6)]
    [InlineData("Physical", 1)] [InlineData("Goalkeeping", 8)] [InlineData("Defensive Shape", 4)] [InlineData("Quelque chose", 0)]
    public void ASessionHasItsColour(string name, int kind) => Assert.Equal(kind, HomePlan.KindOf(name));

    [Fact]
    public void TheBarsAreSharesOfTheWhole()
    {
        var (left, used) = HomePlan.Parts(9.17e6, 299e6, 125e3, 1.2e6);
        Assert.Equal(0.03, left, 2); Assert.Equal(0.91, used, 2);
        (left, used) = HomePlan.Parts(double.NaN, 1, -20e3, 1.2e6);
        Assert.True(double.IsNaN(left)); Assert.Equal(1, used);
    }

    [Fact]
    public void ALongTableIsShownRoundYourOwnRow()
    {
        var all = Enumerable.Range(1, 36).Select(i => new CompRow { Pos = i, Ours = i == 33 }).ToList();
        var near = HomePlan.Near(all, 24);
        Assert.Equal((24, 13, 36), (near.Count, near[0].Pos, near[^1].Pos));
        Assert.Contains(near, r => r.Ours);
    }

    [Fact]
    public void AShapeIsCutAtALine()
    {
        var v = HomePlan.Cut(new float[] { -10, 0, 10, 0, 10, 10, -10, 10 }, 1, 0, 0);
        for (int i = 0; i < v.Length; i += 2) Assert.True(v[i] >= 0);
        Assert.Equal(8, v.Length);
        Assert.Empty(HomePlan.Cut(new float[] { -10, 0, -5, 0, -5, 5 }, 1, 0, 0));
    }

    private static IEnumerable<Bx> All(Bx b) => (b.Kids ?? new()).SelectMany(k => All(k).Prepend(k));
}
