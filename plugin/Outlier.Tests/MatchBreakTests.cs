using System;
using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;

// The reports at half-time and at full time and the interview after the match: a tile by the same name whatever it holds, every box in the one it stands in and
// every line whole in the room FM gives; and what is said of the chances, the date, the other matches, the next one and of who comes out of it hurt.
public class MatchBreakTests
{
    private readonly HashSet<string> _bad = new();
    private void Check(bool ok, string what) { if (!ok) _bad.Add(what); }
    private void Said() => Assert.True(_bad.Count == 0, _bad.Count + ":\n" + string.Join("\n", _bad.Take(14)));
    private static IEnumerable<Bx> All(Bx b) => (b.Kids ?? new()).SelectMany(k => new[] { k }.Concat(All(k)));
    private static BreakFacts Bare(bool over) => new() { Over = over, Score = "0 \u2013 0", Stage = MatchStages.Start() };

    [Fact]
    public void EveryPageStaysInItsBoxesAndItsLinesAreWhole()
    {
        foreach (var (name, page) in MatchReports.Pages())
        {
            Inside(name, page, page.W, page.H);
            foreach (var a in page.Kids) foreach (var b in page.Kids)
                if (a != b && a.W > 0 && b.W > 0) Check(!(a.X + 1 < b.X + b.W && b.X + 1 < a.X + a.W && a.Y + 1 < b.Y + b.H && b.Y + 1 < a.Y + a.H), $"{name}: {a.Key} and {b.Key}");
            foreach (var k in All(page).Where(k => !string.IsNullOrEmpty(k.Text) && !k.Wrap))
                Check((k.Narrow ? HomePlan.Slim(k.Text, k.Size) : Sheet.Wide(k.Text, k.Size, k.Bold) / 1.04f) <= k.W + 4.5f, $"{name}: \"{k.Text}\" at {k.Size} in {k.W}");
        }
        Said();
        void Inside(string at, Bx b, float iw, float ih)
        {
            foreach (var k in b.Kids ?? new())
            {
                string here = $"{at}/{k.Key ?? k.Text ?? "box"}"; float top = k.Y, foot = k.Y + k.H; if (!string.IsNullOrEmpty(k.Text) && k.Kids == null) { float mid = (top + foot) / 2; (top, foot) = (mid - k.Size * 0.62f, mid + k.Size * 0.62f); }
                float left = k.X, right = k.X + k.W; if (!string.IsNullOrEmpty(k.Text) && k.Align == 0) { float mid = (left + right) / 2, wide = Math.Min(k.W, Sheet.Wide(k.Text, k.Size, k.Bold)) / 2; (left, right) = (mid - wide, mid + wide); }          // words in the middle of a wide box
                Check(k.W >= 0 && k.H >= 0, here + $" is {k.W} x {k.H}"); Check(left >= -8 && top >= -3 && right <= iw + 8 && foot <= ih + 5, $"{here}: {k.X},{k.Y} {k.W}x{k.H} in {iw}x{ih}"); Inside(here, k, k.W, k.H);
            }
        }
    }

    // A page that is up is changed tile by tile: the names have to be the same whatever FM has said so far
    [Theory, InlineData(true), InlineData(false)]
    public void ATileKeepsItsNameWhateverItHolds(bool over)
    {
        foreach (var r in new[] { Bare(over), new BreakFacts { Over = over } }) foreach (float h in new[] { MatchStage.ReportLeastH, 860, 894 })
        {
            foreach (string k in MatchStage.ReportParts) Assert.Equal(k, MatchStage.ReportPart(r, k, 2257, h).Key);
            Assert.Equal(MatchStage.ReportParts, MatchStage.Report(r, 2257, h).Kids.Select(k => k.Key));
        }
    }

    [Fact]
    public void NobodyIsPressedOnceTheMatchIsOver()
    {
        var page = MatchReports.Pages().First(p => p.Item1 == "break-interview").Item2; Assert.DoesNotContain(All(page), k => k.Do?.StartsWith("man:") == true); Assert.Contains(All(page), k => k.Do?.StartsWith("say:") == true);
        var bare = MatchReports.Pages().First(p => p.Item1 == "break-interview-bare").Item2; Assert.Equal(new[] { "band", "asked" }, bare.Kids.Where(k => k.Key != null).Select(k => k.Key));
    }

    // 0.22.0: a goal four minutes after another had no name, and its ball lay on the other's
    [Fact]
    public void WhoScoredStandsBesideHisBallAndOnNobodyElses()
    {
        foreach (var at in new[] { new[] { 57f, 61, 63, 90 }, new[] { 11f, 29, 57, 61, 90 }, new[] { 1f, 1, 2 }, new[] { 88f, 89, 90, 90 }, new[] { 45f }, Array.Empty<float>() })
        {
            var x = at.Select(m => 20 + m * 8).ToList(); var wide = at.Select((_, i) => i % 2 == 0 ? 95f : 72).ToList(); var (balls, names) = MatchStage.Beside(x, wide, 12, 740);
            for (int i = 0; i < x.Count; i++)
            {
                Check(names[i].Line >= 0, $"{string.Join(" ", at)}: no name at {at[i]}"); Check(names[i].X >= 12 && names[i].X + wide[i] <= 740, "out of the room"); Check(Math.Abs(balls[i] - x[i]) < 60, "far from its minute");
                for (int k = 0; k < x.Count; k++)
                {
                    if (k != i) { Check(Math.Abs(balls[i] - balls[k]) >= 16.9f, "ball on ball"); Check(names[i].Line != names[k].Line || names[i].X + wide[i] <= names[k].X || names[k].X + wide[k] <= names[i].X, $"{string.Join(" ", at)}: name on name"); }
                    if (names[i].Line == 0) Check(balls[k] + 7.5f <= names[i].X || balls[k] - 7.5f >= names[i].X + wide[i], $"{string.Join(" ", at)}: ball {k} on name {i}");
                }
            }
        }
        var page = MatchReports.Pages().First(p => p.Item1 == "break-close").Item2; foreach (string s in new[] { "Amorim 11'", "Capobianco 29'", "Van der Laan 57'", "Amorim 61'", "Papastathopoulos 63'", "Renzo 90'" }) Check(All(page.Kids.First(k => k.Key == "story")).Count(k => k.Text == s) == 1, s);
        Said();
    }

    // 0.22.0: "Laan", "Echchgra..." in the list of marks
    [Fact]
    public void EverybodysNameIsWholeInTheMarks()
    {
        var page = MatchReports.Pages().First(p => p.Item1 == "break-close").Item2; var marks = All(page.Kids.First(k => k.Key == "marks")).Select(k => k.Text).ToList(); foreach (string s in new[] { "Van der Laan", "Echchgraoui", "Norchayev", "Nasreddine", "Capobianco" }) Assert.Contains(s, marks);
    }

    // 0.22.0: "3rd" in the band over a table with them second, and three columns with nothing in them
    [Fact]
    public void TheInterviewHasThePlaceOfItsTable()
    {
        var page = MatchReports.Pages().First(p => p.Item1 == "break-interview").Item2; var said = All(page).Select(k => k.Text).ToList(); Assert.Contains("2nd, 21 points", said); Assert.DoesNotContain("3rd", said);
        var heads = All(page.Kids.First(k => k.Key == "table")).Select(k => k.Text).ToList(); Assert.Contains("GD", heads); Assert.DoesNotContain("W", heads);
    }

    // FM's list of a played match says that he scored, not how often
    [Fact]
    public void HowOftenHeScoredIsOnlySaidWhereItIsKnown()
    {
        var s = new NowSide(); s.Men.Add(new() { P = N("A"), Goals = 2 }); s.Rest.Add(new() { P = N("B"), Goals = 1 }); s.Men.Add(new() { P = N("C") }); var by = NowRule.Scorers(s);
        Assert.Equal("2 goals, ", HomePlan.Scored(NowRule.Scored(by, new[] { "B", "A" }, "A"))); Assert.Equal("1 goal, ", HomePlan.Scored(NowRule.Scored(by, new[] { "B", "A" }, "B")));
        foreach (var other in new[] { new[] { "A" }, new[] { "A", "D" }, Array.Empty<string>() }) Assert.Equal("Scored, ", HomePlan.Scored(NowRule.Scored(by, other, "A")));
    }

    [Fact]
    public void AChangeThatIsMadeCantBeMadeAgain()
    {
        var page = MatchReports.Pages().First(p => p.Item1 == "break-half-860").Item2; Assert.Single(All(page), k => k.Do?.StartsWith("swap:") == true); Assert.Contains(All(page), k => k.Text == "Set");
    }

    [Theory]
    [InlineData(45, false, "Half-time", "For the second half")] [InlineData(90, false, "Before extra time", "For extra time")] [InlineData(105, false, "Half-time in extra time", "For extra time")] [InlineData(90, true, "Full time", null)]
    public void TheBreakIsCalledWhatItIs(int minute, bool over, string called, string title)
    {
        var r = new BreakFacts { Over = over }; r.Now.Minute = minute; r.Changes.Add((new(), new(), "Hurt", "99%", "")); Assert.Equal(called, r.Called);
        var page = MatchStage.Report(r, 2257, 860); Assert.Contains(All(page), k => k.Text == called); if (title != null) Assert.Contains(All(page), k => k.Text?.ToLowerInvariant() == title.ToLowerInvariant()); if (minute > 60) Assert.Contains(All(page), k => k.Text == "75'");
    }

    // ---- the chances ----

    [Fact]
    public void ChancesOfBothSidesAreOneListOnTheClocksMinutes()
    {
        // 100 minutes wide, 2 high; the goal of 49' stands at 52 on FM's chart
        var home = new[] { (0f, 0f, false), (0.2f, 0.1f, false), (0.8f, 0.3f, false) }; var away = new[] { (0f, 0f, false), (0.52f, 0.4f, true), (0.95f, 0.5f, false) };
        var l = BreakRule.Chances(home, away, 100, 2, new[] { 49 }, 90);
        Assert.Equal(4, l.Count); Assert.Equal(49d, l[1].Minute, 1); Assert.Equal(0.8, l[1].Away, 3); Assert.Equal(0.2, l[1].Home, 3); Assert.Equal((0.6, 1.0), (l[3].Home, l[3].Away)); Assert.True(l[3].Minute <= 90);
        Assert.True(l.Zip(l.Skip(1)).All(q => q.First.Minute <= q.Second.Minute && q.First.Home <= q.Second.Home && q.First.Away <= q.Second.Away));
        // goals that don't match: FM's own minutes; no scale: nothing
        Assert.Equal(52d, (double)BreakRule.Chances(home, away, 100, 2, new[] { 10, 49 }, 90)[1].Minute, 1); Assert.Empty(BreakRule.Chances(home, away, 0, 2, new[] { 49 }, 90)); Assert.Empty(BreakRule.Chances(home, away, float.NaN, float.NaN, new[] { 49 }, 90));
    }

    [Fact]
    public void WhatWasSeenToGrowCountsOnlyFromEarlyOn()
    {
        var l = new List<(float Minute, double Home, double Away)>(); BreakRule.Grow(l, -1, 1, 1); BreakRule.Grow(l, 3, double.NaN, 1); BreakRule.Grow(l, 3, 0, 0); Assert.Empty(l);
        BreakRule.Grow(l, 5, .05, 0); BreakRule.Grow(l, 5, .05, .02); BreakRule.Grow(l, 9, .05, .02); BreakRule.Grow(l, 20, .4, .02); BreakRule.Grow(l, 12, .5, .02); BreakRule.Grow(l, 60, .4, .6);
        Assert.Equal(new (float, double, double)[] { (5, .05, .02), (20, .4, .02), (60, .4, .6) }, l); Assert.True(BreakRule.Followed(l));
        Assert.False(BreakRule.Followed(new (float, double, double)[] { (50, .7, .6), (60, .8, .6), (70, .9, .7) })); Assert.False(BreakRule.Followed(l.Take(2).ToList()));
    }

    // ---- the head ----

    [Fact]
    public void TheScoreIsFmsOrTheGoalsThatAreKnown()
    {
        var n = MatchStages.Start().Now; n.Events.Clear(); n.Events.Add(MatchStages.E(8, false, NowKind.Goal, "A")); n.Events.Add(MatchStages.E(20, false, NowKind.Pen, "B")); n.Events.Add(MatchStages.E(30, true, NowKind.Own, "C")); n.Events.Add(MatchStages.E(31, true, NowKind.Missed, "D"));
        Assert.Equal("3 \u2013 2", BreakRule.Score(3, 2, n)); Assert.Equal("1 \u2013 2", BreakRule.Score(double.NaN, 2, n)); Assert.Equal(new[] { 8, 20, 30 }, BreakRule.Scored(n));
    }

    [Theory]
    [InlineData("Eredivisie", "Euroborg", "2022-10-09", "Eredivisie at Euroborg, Sunday 9 October")]
    [InlineData("Eredivisie", "", "", "Eredivisie")]
    [InlineData("", "Euroborg", "nonsense", "Euroborg")]
    public void WhereAndWhen(string comp, string ground, string day, string said) => Assert.Equal(said, BreakRule.When(comp, ground, day));

    // ---- the others and the next ----

    private static Named N(string s) => new() { Name = s };
    [Fact]
    public void OtherMatchesHaveAScoreAndAreNotThisOne()
    {
        var l = BreakRule.Others(new[]
        {
            new BreakRule.Other { Home = N("AZ"), Away = N("NEC"), HomeN = 2, AwayN = 1, Final = true }, new BreakRule.Other { Home = N("Groningen"), Away = N("Roda"), HomeN = 0, AwayN = 2, Final = true },
            new BreakRule.Other { Home = N("PSV"), Away = N("Ajax"), Ahead = true, HomeN = 0, AwayN = 0 }, new BreakRule.Other { Home = N("NAC"), Away = N("Twente"), Result = "1 - 1" }, new BreakRule.Other { Home = N("Utrecht"), Away = N("Sparta"), Result = "20:00" }, new BreakRule.Other { Home = N("Heerenveen") },
        }, N("Groningen"), N("Roda"));
        Assert.Equal(new[] { "AZ 2 \u2013 1 NEC", "NAC 1 \u2013 1 Twente" }, l.Select(o => $"{o.Home.Name} {o.Score} {o.Away.Name}"));
    }

    [Fact]
    public void TheNextMatchComesAfterToday()
    {
        Game G(string a, string b, string day, bool over = false) => new() { One = N(a), Two = N(b), Day = day, Over = over, Comp = N("Eredivisie") };
        var next = BreakRule.Next(new[] { G("Roda", "Ajax", "2022-10-20"), G("Groningen", "Roda", "2022-10-09"), G("Feyenoord", "Roda", "2022-10-12"), G("Roda", "NEC", "2022-10-10", true) }, "2022-10-09", "Roda");
        Assert.Equal("Feyenoord", next.Opp.Name); Assert.Equal("In 3 days", BreakRule.In("2022-10-09", next.Day)); Assert.Equal("Eredivisie, away", BreakRule.Where(next));
        Assert.Equal("Tomorrow", BreakRule.In("2022-10-09", "2022-10-10")); Assert.Equal("", BreakRule.In("2022-10-09", "")); Assert.Null(BreakRule.Next(new[] { G("Groningen", "Roda", "2022-10-09") }, "2022-10-09", "Roda"));
    }

    // ---- who comes out of it with something ----

    [Fact]
    public void HurtFirstThenSentOffThenTheEmptiest()
    {
        NowMan M(int no, double fit = 90, bool hurt = false, bool red = false, int off = -1) => new() { No = no, Fit = fit, Hurt = hurt, Red = red, Off = off, P = N("P" + no) };
        var l = BreakRule.After(new[] { M(1), M(2, 60), M(3, 55), M(4, 50, off: 70), M(5, red: true), M(6, 40, true, off: 43) }, m => "Twisted ankle");
        Assert.Equal(new[] { "6: Hurt in the 43rd minute, twisted ankle", "5: Sent off", "3: Tired, 55% condition" }, l.Select(x => $"{x.M.No}: {x.Why}")); Assert.Equal(new[] { true, true, false }, l.Select(x => x.Out));
        Assert.Equal("Hurt", BreakRule.After(new[] { M(6, hurt: true) }, _ => "").Single().Why); Assert.Equal("Hurt, ACL tear", BreakRule.After(new[] { M(6, hurt: true) }, _ => "ACL tear").Single().Why); Assert.Empty(BreakRule.After(new[] { M(1), M(2, double.NaN) }, _ => ""));
    }

    [Fact]
    public void AMatchDecidedOnPenaltiesSaysSo()
    {
        var f = new BreakFacts { Over = true }; f.Stage.Now = new NowFacts(); f.Now.Minute = 120; f.Now.Home.Team = new Named { Name = "FC Groningen", Brief = "Groningen" }; f.Now.Away.Team = new Named { Name = "Roda JC Kerkrade", Brief = "Roda JC" };
        Assert.Equal("After extra time", f.Called); f.Pens = (2, 4); Assert.Equal($"After extra time, {f.Now.Away.Short} won 4 \u2013 2 on penalties", f.Called); f.Pens = (0, 0); Assert.Equal("After extra time", f.Called);
        f.Now.Minute = 94; f.Pens = null; Assert.Equal("Full time", f.Called);
    }
}
