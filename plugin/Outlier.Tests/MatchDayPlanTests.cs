using System;
using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;

// The screens around a match: every box inside the one it stands in, tiles apart from one another, every line whole and none over
// another, for each kind of day, at the sizes the pages can have; and what the pages say from what FM answers.
public class MatchDayPlanTests
{
    public static IEnumerable<object[]> Sizes() => new[] { new object[] { 2258f, 891f }, new object[] { 2061f, 835f }, new object[] { 2258f, 945f }, new object[] { 1680f, 891f }, new object[] { 1680f, 835f }, new object[] { 3010f, 891f } };

    [Theory, MemberData(nameof(Sizes))]
    public void EveryBoxIsInsideItsParentAndTilesAreApart(float w, float h)
    {
        foreach (var (name, page) in MatchDays.Pages(w, h))
        {
            bool card = name.StartsWith("card");
            Inside(name, page, w, card ? h + 54 : h);
            var keys = page.Kids.Select(k => k.Key).ToList();
            Assert.DoesNotContain(null, keys); Assert.Equal(keys.Count, keys.Distinct().Count());
            if (card) continue;
            foreach (var a in page.Kids) foreach (var b in page.Kids)
                if (a.Key != b.Key && a.Key is not "menu" and not "shade" && b.Key is not "menu" and not "shade") Check(!(a.X < b.X + b.W && b.X < a.X + a.W && a.Y < b.Y + b.H && b.Y < a.Y + a.H), $"{name}: {a.Key} and {b.Key}");
        }
        Said();
        void Inside(string at, Bx b, float iw, float ih)
        {
            foreach (var k in b.Kids ?? new())
            {
                string here = $"{at}/{k.Key ?? k.Text ?? "box"}";
                Check(k.W > 0 && k.H > 0, here + $" is {k.W} x {k.H}");
                Check(k.X >= -1.5f && k.Y >= -1.5f && k.X + k.W <= iw + 1.5f && (b.Scrolls || k.Y + k.H <= ih + 1.5f), $"{here}: {k.X},{k.Y} {k.W}x{k.H} in {iw}x{ih} ({w}x{h})");
                Inside(here, k, k.Edge != null ? k.W - 2 : k.W, k.Edge != null ? k.H - 2 : k.H);
            }
        }
    }

    // Nathan 23 Dec 00:32: "names should never appear cut off"
    [Theory, MemberData(nameof(Sizes))]
    public void EveryLineIsWhole(float w, float h)
    {
        foreach (var (name, page) in MatchDays.Pages(w, h)) foreach (var tile in page.Kids) foreach (var k in All(tile).Where(k => !string.IsNullOrEmpty(k.Text)))
        {
            if (k.Wrap) Check(ReportPlan.High(ReportPlan.Lines(k.Text, k.Size, k.W, k.Bold), k.Size) <= k.H + 1.5f, $"{name}: \"{k.Text}\" wraps past {k.H}");
            else if (k.Narrow) Check(HomePlan.Slim(k.Text, k.Size) <= k.W + 1.5f || k.Size <= 16.5f, $"{name}: \"{k.Text}\" at {k.Size} in {k.W}");
            else Check(Sheet.Wide(k.Text, k.Size, k.Bold) / 1.04f <= k.W + 1.5f, $"{name}/{tile.Key} {w}x{h}: \"{k.Text}\" at {k.Size} in {k.W}");
        }
        Said();
    }

    // No line of words on another's
    [Theory, MemberData(nameof(Sizes))]
    public void NoLineLiesOnAnother(float w, float h)
    {
        foreach (var (name, page) in MatchDays.Pages(w, h)) foreach (var tile in page.Kids)
        {
            var all = new List<(string Text, float X, float Y, float W, float H)>(); Walk(tile, 0, 0);
            for (int i = 0; i < all.Count; i++) for (int j = i + 1; j < all.Count; j++)
            {
                var (a, b) = (all[i], all[j]);
                Check(!(a.X + 1 < b.X + b.W && b.X + 1 < a.X + a.W && a.Y + 1 < b.Y + b.H && b.Y + 1 < a.Y + a.H), $"{name} {w}x{h}: \"{a.Text}\" and \"{b.Text}\"");
            }
            void Walk(Bx b, float x, float y)
            {
                foreach (var k in b.Kids ?? new())
                {
                    if (b.Scrolls && k.Y + k.H > b.H) continue;
                    if (!string.IsNullOrEmpty(k.Text))
                    {
                        float tw = k.Wrap ? k.W : Math.Min(k.W, Sheet.Wide(k.Text, k.Size, k.Bold) / 1.04f), th = k.Wrap ? Math.Min(k.H, ReportPlan.High(ReportPlan.Lines(k.Text, k.Size, k.W, k.Bold), k.Size)) : k.Size * 0.9f;
                        all.Add((k.Text, x + k.X + (k.Align < 0 ? 0 : k.Align > 0 ? k.W - tw : (k.W - tw) / 2), y + k.Y + (k.Wrap ? 0 : (k.H - th) / 2), tw, th));
                    }
                    Walk(k, x + k.X, y + k.Y);
                }
            }
        }
        Said();
    }

    [Fact]
    public void NothingIsSaidToBeMissingBeforeFmHasAnswered()
    {
        for (int p = 0; p < 3; p++)
            Assert.DoesNotContain(All(MatchDayPlan.Build(new DayFacts(), p, 2258, 891)).Where(b => b.Text != null), b => b.Text.StartsWith("No"));
    }

    // In a match FM's units are smaller: the same page larger, every part of it by as much
    // Nathan 23 Dec 22:34 on 0.19.0: "Team talk is unreactive then disappears." What was pressed is lit at once and nothing else can be said until FM is on
    [Fact]
    public void WhatWasSaidIsLitAndCannotBeSaidTwice()
    {
        Bx Page(string kind) => MatchDays.Pages(2258, 891).Single(p => p.Item1 == kind).Item2;
        static bool Says(Bx b) => b.Do != null && b.Do.StartsWith("say:opt");
        // an interview has one answer to a question; in a talk FM greys out what it no longer takes, and only that
        Assert.DoesNotContain(All(Page("day-i-after")), Says);
        var said = All(Page("day-t-after")).Single(b => b.Kids != null && b.Kids.Any(k => k.Text == "You said"));
        Assert.DoesNotContain(All(said), Says);
        foreach (string kind in new[] { "day-t-roda", "day-i-roda" }) Assert.Contains(All(Page(kind)), Says);
    }

    // Runs 0211 and 0212: the half-time talk still said "16:45" with the season's marks, "Do it" showed nothing, the box said nobody was picked
    [Fact]
    public void AtHalfTimeTheScoreAndTheMatchsMarksAreSaid()
    {
        var day = MatchDays.Pages(2258, 891).ToDictionary(p => p.Item1, p => All(p.Item2).Where(b => b.Text != null).Select(b => b.Text).ToList());
        Assert.Contains("0 \u2013 1", day["day-t-break"]); Assert.Contains(day["day-t-break"], s => s.StartsWith("Half-time")); Assert.DoesNotContain("16:45", day["day-t-break"]); Assert.Contains("7.6", day["day-t-break"]);
        Assert.Contains("Normal", day["day-t-break"]);
        Assert.Contains("Done, as advised", day["day-n-break"]); Assert.DoesNotContain("I'll sort it", day["day-n-break"]); Assert.Contains("I'll sort it", day["day-n-roda"]);
        var f = new DayFacts { Settled = true }; Assert.DoesNotContain(All(MatchCardsPlan.Box(f, 2258, 945)), b => b.Text == "No team picked yet");
        f.Picked = true; Assert.Contains(All(MatchCardsPlan.Box(f, 2258, 945)), b => b.Text == "No team picked yet");
    }

    [Fact]
    public void APageCanBeDrawnLarger()
    {
        var a = All(MatchDayPlan.Build(MatchDays.Roda(), 0, 2258, 891)).ToList(); var b = All(MatchDayPlan.Build(MatchDays.Roda(), 0, 2258, 891).Zoom(1.4f)).ToList();
        Assert.Equal(a.Count, b.Count);
        for (int i = 0; i < a.Count; i++)
        {
            Assert.Equal(a[i].X * 1.4f, b[i].X, 0.01f); Assert.Equal(a[i].W * 1.4f, b[i].W, 0.01f); Assert.Equal(a[i].H * 1.4f, b[i].H, 0.01f); Assert.Equal(a[i].Size * 1.4f, b[i].Size, 0.01f);
        }
        var seen = new List<float>(); new Bx { Draw = p => p.Disc(2, 3, 4, 0, 1) }.Zoom(2).Draw(new Spy(seen));
        Assert.Equal(new float[] { 4, 6, 8 }, seen);
    }
    private sealed class Spy : IPen
    {
        private readonly List<float> _to; public Spy(List<float> to) { _to = to; }
        public void Disc(float x, float y, float r, uint c, float a) => _to.AddRange(new[] { x, y, r });
        public void Rect(float x, float y, float w, float h, uint c, float a) { } public void Line(float x0, float y0, float x1, float y1, uint c, float a, float width, bool dashed) { }
        public void Path(float[] xy, uint c, float a, float width, bool closed) { } public void Area(float[] xy, uint c, float a) { } public void Ring(float x, float y, float r, uint c, float a, float width) { }
    }

    // 0.21.7: two good reactions stood in amber among the uneasy ones
    [Theory]
    [InlineData("Looked fired-up", 5, 1)]
    [InlineData("Seemed a little happier", 6, 1)]
    [InlineData("Seemed a little unhappier", 21, -1)]
    [InlineData("Became demotivated", 21, -1)]
    [InlineData("Looked nervous", 21, -2)]
    [InlineData("No reaction", 5, 0)]
    public void AReactionCountsAsWhatItsWordsSay(string said, int level, int tone) => Assert.Equal(tone, DayRule.Tone(said, level, true));

    [Fact]
    public void OrdersAreSaidInAFewWords()
    {
        Assert.Equal("Tight marking, press more", DayRule.Orders(new[] { "Tight marking", "Press more", "Normal", "" }));
        Assert.Equal("", DayRule.Orders(new[] { "None", "Default", null, "-" }));
        Assert.Equal("Mark tightly, press, show onto weaker foot", DayRule.Orders(new[] { DayRule.Order(0, 2, ""), DayRule.Order(1, 2, ""), DayRule.Order(2, 0, ""), DayRule.Order(3, 1, "Weaker foot") }));
        Assert.Equal("Don't press, tackle hard", DayRule.Orders(new[] { DayRule.Order(0, 0, ""), DayRule.Order(1, 1, ""), DayRule.Order(2, 3, ""), DayRule.Order(3, 0, "-") }));
        Assert.Equal("Show onto left foot", DayRule.Orders(new[] { "", "", "", "Show onto left foot" }));
    }

    // All that is wrong at once, not the first alone
    private readonly List<string> _wrong = new();
    private void Check(bool good, string what) { if (!good) _wrong.Add(what); }
    private void Said() => Assert.True(_wrong.Count == 0, $"{_wrong.Count}:\n" + string.Join("\n", _wrong.Distinct().Take(40)));

    // (what a list that scrolls has further down isn't in view)
    private static IEnumerable<Bx> All(Bx b) => (b.Kids ?? new()).SelectMany(k => All(k).Prepend(k));
}
