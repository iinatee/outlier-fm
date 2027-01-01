using System;
using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;

// The reports at half-time and at full time and the interview after the match: a tile by the same name whatever it holds, no panel on another, every box in the one it
// stands in (MatchGridTests measures every word); and what is said of the chances, the date, the other matches, the next one and of who comes out of it hurt.
public class MatchBreakTests
{
    private readonly HashSet<string> _bad = new();
    private void Check(bool ok, string what) { if (!ok) _bad.Add(what); }
    private void Said() => Assert.True(_bad.Count == 0, _bad.Count + ":\n" + string.Join("\n", _bad.Take(14)));
    private static IEnumerable<Bx> All(Bx b) => (b.Kids ?? new()).SelectMany(k => new[] { k }.Concat(All(k)));
    private static BreakFacts Bare(bool over) => new() { Over = over, Score = "0 - 0", Stage = MatchStages.Start() };

    [Fact]
    public void EveryPageStaysInItsBoxesAndItsLinesAreWhole()
    {
        foreach (var (name, page) in MatchReports.Pages().Concat(MatchReports.Pages(1680).Select(q => (q.Item1 + " 1680", q.Item2))))
        {
            Inside(name, page, page.W, page.H);
            foreach (var a in page.Kids) foreach (var b in page.Kids)
                if (a != b && a.W > 0 && b.W > 0 && a.Key is not ("menu" or "hwide" or "awide") && b.Key is not ("menu" or "hwide" or "awide")) Check(!(a.X + 1 < b.X + b.W && b.X + 1 < a.X + a.W && a.Y + 1 < b.Y + b.H && b.Y + 1 < a.Y + a.H), $"{name}: {a.Key} and {b.Key}");
            foreach (var k in All(page).Where(k => !string.IsNullOrEmpty(k.Text) && !k.Wrap))
                Check((k.Narrow ? HomePlan.Slim(k.Text, k.Size) : Sheet.Wide(k.Text, k.Size, k.Bold) / 1.04f) <= k.W + 4.5f, $"{name}: \"{k.Text}\" at {k.Size} in {k.W}");
        }
        Said();
        void Inside(string at, Bx b, float iw, float ih)
        {
            foreach (var k in (b.Clip ? null : b.Kids) ?? new())
            {
                string here = $"{at}/{k.Key ?? k.Text ?? "box"}"; float top = k.Y, foot = k.Y + k.H; if (!string.IsNullOrEmpty(k.Text) && k.Kids == null) { float mid = (top + foot) / 2; (top, foot) = (mid - k.Size * 0.62f, mid + k.Size * 0.62f); }
                float left = k.X, right = k.X + k.W; if (!string.IsNullOrEmpty(k.Text) && k.Align == 0) { float mid = (left + right) / 2, wide = Math.Min(k.W, Sheet.Wide(k.Text, k.Size, k.Bold)) / 2; (left, right) = (mid - wide, mid + wide); }          // words in the middle of a wide box
                Check(k.W >= 0 && k.H >= 0, here + $" is {k.W} x {k.H}"); float over = b.Sig == "lawn" ? 14 : 8; Check(left >= -over && top >= -3 && right <= iw + over && foot <= ih + 5, $"{here}: {k.X},{k.Y} {k.W}x{k.H} in {iw}x{ih}"); Inside(here, k, k.W, k.H);
            }
        }
    }

    // A pitch is opened by a press on it, over its own side's columns, and put away by its own sign; the strip stays free
    [Theory, InlineData(true), InlineData(false)]
    public void APitchOpensAsOnTheMatchPage(bool over)
    {
        const float w = 2258, h = 883; var r = MatchReports.Facts(over); foreach (string side in new[] { "h", "a" }) foreach (var (view, _) in MatchGrid.Views) Assert.Equal($"wide:{side}:{view}", MatchGrid.BreakPart(r, side + view, w, h).Do);
        foreach (bool home in new[] { true, false }) foreach (var (view, _) in MatchGrid.Views)
        {
            r.Stage.Grid.Wide[0] = r.Stage.Grid.Wide[1] = ""; string key = home ? "hwide" : "awide"; Assert.Equal(0, MatchGrid.BreakPart(r, key, w, h).W); r.Stage.Grid.Wide[home ? 0 : 1] = view; var t = MatchGrid.BreakPart(r, key, w, h); var at = MatchGrid.BreakMan(w, h, home, over);
            Assert.Equal((at.X, at.Y, at.W, at.H, key), (t.X, t.Y, t.W, t.H, t.Key)); Assert.Contains(All(t), b => b.Do == $"wide:{(home ? "h" : "a")}:"); if (!over) Assert.True(t.Y + t.H < MatchGrid.BreakPart(r, "squad", w, h).Y);
        }
    }

    // A page that is up is changed tile by tile: the names have to be the same whatever FM has said so far
    [Theory, InlineData(true), InlineData(false)]
    public void ATileKeepsItsNameWhateverItHolds(bool over)
    {
        foreach (var r in new[] { Bare(over), new BreakFacts { Over = over }, new BreakFacts { Over = over, Settled = false } }) foreach (float h in new[] { MatchGrid.BreakH, 860, 894 })
        {
            foreach (string k in MatchGrid.BreakParts) Assert.Equal(k, MatchGrid.BreakPart(r, k, 2257, h).Key);
            Assert.Equal(MatchGrid.BreakParts, MatchGrid.Break(r, 2257, h).Kids.Select(k => k.Key));
            foreach (string k in MatchGrid.BreakParts) Assert.Equal(k, MatchGrid.BreakPart(r, k, 1680, h).Key); Assert.Equal(MatchGrid.BreakParts, MatchGrid.Break(r, 1680, h).Kids.Select(k => k.Key));
        }
    }

    // A panel FM has nothing for leaves no hole: its neighbours take its place, whatever is missing, and until FM has settled all of them keep theirs
    [Theory, InlineData(true, 2258f), InlineData(false, 2258f), InlineData(true, 1680f), InlineData(false, 1680f)]
    public void ThePanelsFillThePageWhateverIsMissing(bool over, float w)
    {
        const float h = 880; var plans = new HashSet<string>();
        for (int bits = 0; bits < 16; bits++)
        {
            var r = Bare(over); r.Now.NoTable = (bits & 1) == 0; r.Now.Table.Clear(); r.Now.Scores.Clear(); r.Stage.Meetings.Clear(); if (!r.Now.NoTable) r.Now.Table.Add(new NowRow { Team = N("A") });
            if ((bits & 2) != 0) { r.Now.Scores.Add(new NowScore { Home = N("A"), Away = N("B"), Result = "1-0" }); r.Others.Add((N("A"), N("B"), "1-0")); } if ((bits & 4) != 0) { r.Chances.Add((1, .1, 0)); r.Chances.Add((20, .4, .2)); } if ((bits & 8) != 0) r.Next = N("C");
            string plan = MatchGrid.Plan(r); plans.Add(plan); var l = MatchGrid.BreakParts.Where(k => k is not ("line" or "squad" or "bench" or "menu") && (w > 1900 || k is not ("hnet" or "hheat" or "anet" or "aheat"))).Select(k => (k, At: MatchGrid.Place(r, k, w, h))).Where(q => q.At != null).Select(q => (q.k, q.At.Value.X, q.At.Value.Y, q.At.Value.W, q.At.Value.H)).ToList();
            foreach (var a in l) foreach (var b in l) if (a != b) Check(!(a.X + 1 < b.X + b.W && b.X + 1 < a.X + a.W && a.Y + 1 < b.Y + b.H && b.Y + 1 < a.Y + a.H), $"{plan}: {a.k} on {b.k}");
            // a point in the middle of every field of the grid belongs to a panel
            float foot = l.Max(q => q.Y + q.H); for (float x = 40; x < w - 20; x += 46) for (float y = 20; y < foot - 10; y += 30) if (!l.Any(q => x >= q.X - 11 && x <= q.X + q.W + 11 && y >= q.Y - 11 && y <= q.Y + q.H + 11)) Check(false, $"{plan}: a hole at {x:0},{y:0}");
        }
        Assert.Equal(over ? 16 : 8, plans.Count); Said(); var none = new BreakFacts { Over = over, Settled = false }; none.Now.NoTable = false; Assert.Equal(over ? "rtsn" : "rts", MatchGrid.Plan(none));
    }

    [Fact]
    public void NobodyIsPressedOnceTheMatchIsOver()
    {
        var day = MatchDays.Pages(2258, 883).ToDictionary(p => p.Item1, p => p.Item2); foreach (string of in new[] { "day-i-over", "day-t-full", "day-t-half", "day-i-over-left" }) { Assert.DoesNotContain(All(day[of]), k => k.Do?.StartsWith("man:") == true); Assert.Contains(All(day[of]), k => k.Do?.StartsWith("say:") == true); }
        Assert.Equal(new[] { "ground", "asker", "you", "who", "mood", "question", "yours", "say", "asks", "saidb", "more" }, day["day-i-over-bare"].Kids.Select(k => k.Key));
    }

    // 0.22.0: "Laan", "Echchgra..." in the list of marks. "names should never appear cut off"
    [Fact]
    public void EverybodysNameIsWholeInTheListsAndOnThePitch()
    {
        foreach (string p in new[] { "break-close", "break-half", "break-full" })
        {
            var page = MatchReports.Pages().First(q => q.Item1 == p).Item2; var who = new HashSet<string>(All(page).Where(k => k.Do?.StartsWith("man:") == true && k.TipTitle != null).Select(k => k.Do));
            foreach (string side in new[] { "h", "a" })
            {
                var names = All(page.Kids.First(k => k.Key == side + "team")).Where(k => k.Text != null).Select(k => k.Text).ToHashSet(); var pitch = page.Kids.First(k => k.Key == side + "shape"); var men = All(pitch).Where(k => k.Do?.StartsWith("man:") == true).ToList(); Assert.Equal(11, men.Count);
                foreach (var k in All(pitch).Where(k => k.Text != null && k.Bold && !k.Narrow)) Check(names.Contains(k.Text), $"{p}: \"{k.Text}\" on the pitch");
            }
        }
        var close = All(MatchReports.Pages().First(p => p.Item1 == "break-close").Item2).Select(k => k.Text).ToList(); foreach (string s in new[] { "Van der Laan", "Echchgraoui", "Norchayev", "Nasreddine", "Capobianco" }) Assert.True(close.Count(t => t == s) >= 2, s); Said();
    }

    // The worst there can be on one line and in one column: names that long have no room beside each other, and then it is a surname or the number, never a part of a word
    [Theory, InlineData("Papastathopoulos"), InlineData("Christou-Papadopoulos"), InlineData("Van der Laan"), InlineData("Ng")]
    public void NamesUnderFacesAreNeverCutAndNeverOnEachOther(string name)
    {
        foreach (float h in new[] { 162f, 178f, 192f }) for (int form = 0; form < Forms.Length; form++)
        {
            var f = MatchStages.Start(); f.Now.Home.Men.Clear(); int no = 1; foreach (int pos in Forms[form]) f.Now.Home.Men.Add(new NowMan { No = no++, Pos = pos, Home = true, Shirt = name, P = N(name) });
            var page = new Bx { W = 900, H = 900 }; MatchGrid.Shape(page, f, "hshape", true, 0, 0, 312, h); var lawn = page.Kids[0].Kids.First(k => k.Sig == "lawn"); var words = lawn.Kids.Where(k => k.Text != null && k.Narrow).ToList(); Assert.Equal(11, words.Count);
            foreach (var k in words) Check(k.Text == name || k.Text == MatchStage.Brief(name) || int.TryParse(k.Text, out _), $"\"{k.Text}\""); foreach (var k in words) Check(HomePlan.Slim(k.Text, k.Size) * 1.03f <= k.W && k.Size >= 9 && lawn.X + k.X + (k.W - HomePlan.Slim(k.Text, k.Size) * 1.03f) / 2 >= 0 && lawn.X + k.X + (k.W + HomePlan.Slim(k.Text, k.Size) * 1.03f) / 2 <= 312, $"{name}: {k.Text} at {k.X:0} out of the panel");
            for (int i = 0; i < 11; i++) for (int j = i + 1; j < 11; j++)
            {
                var (a, b) = (words[i], words[j]); if (Math.Abs(a.Y - b.Y) >= 11) continue; float am = a.X + a.W / 2, bm = b.X + b.W / 2; Check(Math.Abs(am - bm) + 1.6f >= (HomePlan.Slim(a.Text, a.Size) + HomePlan.Slim(b.Text, b.Size)) * 1.03f / 2, $"form {form}, {h}: {a.Text} on {b.Text}");
            }
        }
        Said();
    }
    private static readonly int[][] Forms = MatchReports.Forms;

    // The talk and the interview that follow a report are about the match it was of; what 0.23.0 had beside the interview is there still
    [Fact]
    public void WhatFollowsAReportHasTheMatchBesideIt()
    {
        var day = MatchDays.Pages(2258, 883).ToDictionary(p => p.Item1, p => p.Item2); string[] Keys(string of) => day[of].Kids.Select(k => k.Key).ToArray(); List<string> Says(string of) => All(day[of]).Select(k => k.Text).ToList();
        foreach (string of in new[] { "day-t-half", "day-t-full" }) foreach (string k in new[] { "board1", "board2", "factsb", "sum", "m10", "s0" }) Assert.Contains(k, Keys(of)); var half = MatchReports.Spoken().First(q => q.Item1 == "day-t-half").Item3; half.Open = "facts"; var facts = MatchGrid.Speak(half, true, 2258, 883).Kids.Select(k => k.Key).ToList(); foreach (string k in new[] { "mom", "stats", "race", "events", "stand", "hshots", "ashots" }) Assert.Contains(k, facts);
        var over = MatchReports.Spoken().First(q => q.Item1 == "day-i-over").Item3; over.Open = "facts"; var beside = MatchGrid.Speak(over, false, 2258, 883); var talked = beside.Kids.Select(k => k.Key).ToList();
        foreach (string k in new[] { "mom", "stats", "race", "events", "stand", "table", "next" }) Assert.Contains(k, talked); Assert.Contains("After the match, Groningen 0 - 2 Roda JC", Says("day-i-over")); Assert.Contains("Talk reaction", All(beside).Select(k => k.Text)); Assert.DoesNotContain("Talk reaction", Says("day-i-over-left"));
        // the first look at the talk has the match, and the places of all the rest
        Assert.Equal(11, Keys("day-t-half-first").Count(k => k.StartsWith("m"))); foreach (string k in new[] { "ground", "board1", "board2", "talk", "sum" }) Assert.Contains(k, Keys("day-t-half-first"));
    }

    // FM names a second man beside some events: he set the goal up only where FM gives him an assist
    [Fact]
    public void WhoSetAGoalUpIsSaidOnlyWhereItIsSure()
    {
        NowMan M(string who, int assists) => new() { Shirt = who, P = N(who), Assists = assists }; NowEvent G(string who, string second, NowKind kind = NowKind.Goal, bool home = true) => new() { Home = home, Kind = kind, Who = who, Second = second, Minute = 9 };
        string Of(NowEvent[] l, params NowMan[] men) { NowRule.Assisted(l, true, men); return string.Join(",", l.Select(e => e.Assist)); }
        Assert.Equal("B", Of(new[] { G("A", "") }, M("A", 0), M("B", 1))); Assert.Equal("B", Of(new[] { G("A", "B") }, M("B", 1))); Assert.Equal("", Of(new[] { G("A", "C") }, M("B", 0), M("C", 0)));
        Assert.Equal("B,", Of(new[] { G("A", "B"), G("C", "D") }, M("B", 1), M("D", 0))); Assert.Equal(",", Of(new[] { G("A", ""), G("C", "") }, M("B", 1))); Assert.Equal("", Of(new[] { G("A", "B", NowKind.Pen) }, M("B", 1))); Assert.Equal(",", Of(new[] { G("A", ""), G("Z", "", NowKind.Pen) }, M("B", 1)));
        Assert.Equal("", Of(new[] { G("A", "") }, M("A", 1))); Assert.Equal("", Of(new[] { G("A", "", home: false) }, M("B", 1)));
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
Bx Of(string p) => MatchReports.Pages().First(q => q.Item1 == p).Item2; var made = All(Of("break-half-860")).ToList(); Assert.DoesNotContain(made, k => k.Do?.StartsWith("swap:") == true); Assert.Contains(made, k => k.Text == "Set"); Assert.Contains(made, k => k.Do == "tip:back"); Assert.DoesNotContain(made, k => k.Do == "tip:next");
        Assert.Single(All(Of("break-half-tip")), k => k.Do?.StartsWith("swap:") == true); Assert.DoesNotContain(All(Of("break-half")), k => k.Do?.StartsWith("swap:") == true); Assert.Contains(All(Of("break-half")), k => k.Do == "tip:next");
    }

    [Theory]
    [InlineData(45, false, "Half-time", "Suggested changes")] [InlineData(90, false, "Before extra time", "Suggested changes")] [InlineData(105, false, "Half-time in extra time", "Suggested changes")] [InlineData(90, true, "Full time", null)]
    public void TheBreakIsCalledWhatItIs(int minute, bool over, string called, string title)
    {
        var r = new BreakFacts { Over = over }; r.Now.Minute = minute; r.Changes.Add((new(), new(), "Hurt", "99%", "")); Assert.Equal(called, r.Called);
        r.Line = BreakRule.Line(called, "", "", ""); var page = MatchGrid.Break(r, 2257, 860); Assert.Contains(All(page), k => k.Text == called); if (title != null) Assert.Contains(All(page), k => k.Text?.ToLowerInvariant() == title.ToLowerInvariant()); if (minute > 60) Assert.Contains(All(page), k => k.Text == "60'");
    }

    // ---- the chances ----

    // 0.46.1 at half-time: FM's 0.695 stood as 0.69 in Match Stats and, its shots each rounded and added up, as 0.70 at the end of the line under it
    [Theory, InlineData(true), InlineData(false)]
    public void ExpectedGoalsAreOneFigureInStatsAndGraph(bool over)
    {
        var r = MatchReports.Facts(over); int xg = Array.FindIndex(NowRule.Stats, q => q.Path == "ExpectedGoals"); r.Now.Home.S[xg] = 0.695f; r.Now.Away.S[xg] = 1.234; r.Chances.Clear(); r.Chances.Add((9, .4, .5)); r.Chances.Add((40, .7, 1.25));
        List<string> Ends() => All(MatchGrid.BreakPart(r, "race", 2258, 883)).Where(k => k.Size == 15 && k.Bold && k.Text.Contains('.')).Select(k => k.Text).ToList();
        Assert.Equal(new[] { NowRule.Write(0.695f, 'g'), "1.23" }, Ends()); foreach (string s in Ends()) Assert.Contains(All(MatchGrid.BreakPart(r, "stats", 2258, 883)), k => k.Text == s);
        r.Now.Home.S[xg] = r.Now.Away.S[xg] = double.NaN; Assert.Equal(new[] { "0.70", "1.25" }, Ends());       // FM hasn't said: what its graph comes to
    }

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
        Assert.Equal("3 - 2", BreakRule.Score(3, 2, n)); Assert.Equal("1 - 2", BreakRule.Score(double.NaN, 2, n)); Assert.Equal(new[] { 8, 20, 30 }, BreakRule.Scored(n));
    }

    [Theory]
    [InlineData("Eredivisie", "Euroborg", "2022-10-09", "Eredivisie at Euroborg, Sunday 9 October")]
    [InlineData("Eredivisie", "", "", "Eredivisie")]
    [InlineData("", "Euroborg", "nonsense", "Euroborg")]
    public void WhereAndWhen(string comp, string ground, string day, string said) => Assert.Equal(said, BreakRule.When(comp, ground, day));
    [Fact]
    public void TheLineOfHalfTimeSaysWhereAndWhen()
    {
        Assert.Equal("Half-time at Euroborg, Eredivisie, Sunday 9 October", BreakRule.Line("Half-time", "Euroborg", "Eredivisie", "2022-10-09")); Assert.Equal("Before extra time", BreakRule.Line("Before extra time", "", "", ""));
    }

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
        Assert.Equal(new[] { "AZ 2 - 1 NEC", "NAC 1 - 1 Twente" }, l.Select(o => $"{o.Home.Name} {o.Score} {o.Away.Name}"));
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
        Assert.Equal(new[] { "6: Injured 43', twisted ankle", "5: Sent off", "3: Tired, 55% condition" }, l.Select(x => $"{x.M.No}: {x.Why}")); Assert.Equal(new[] { true, true, false }, l.Select(x => x.Out));
        Assert.Equal("Injured", BreakRule.After(new[] { M(6, hurt: true) }, _ => "").Single().Why); Assert.Equal("Injured, ACL tear", BreakRule.After(new[] { M(6, hurt: true) }, _ => "ACL tear").Single().Why); Assert.Empty(BreakRule.After(new[] { M(1), M(2, double.NaN) }, _ => ""));
    }

    [Fact]
    public void AMatchDecidedOnPenaltiesSaysSo()
    {
        var f = new BreakFacts { Over = true }; f.Stage.Now = new NowFacts(); f.Now.Minute = 120; f.Now.Home.Team = new Named { Name = "FC Groningen", Brief = "Groningen" }; f.Now.Away.Team = new Named { Name = "Roda JC Kerkrade", Brief = "Roda JC" };
        Assert.Equal("After extra time", f.Called); f.Pens = (2, 4); Assert.Equal($"After extra time, {f.Now.Away.Short} won 4 - 2 on penalties", f.Called); f.Pens = (0, 0); Assert.Equal("After extra time", f.Called);
        f.Now.Minute = 94; f.Pens = null; Assert.Equal("Full time", f.Called);
    }

    // FM says 0 and 0 of a match without one (0.47.1)
    [Fact]
    public void AShootOutIsShownOnlyWhereThereWasOne()
    {
        const float w = 2258, h = 883; var r = MatchReports.Facts(true); List<string> Said() => All(MatchGrid.BreakPart(r, "events", w, h)).Where(b => b.Text?.StartsWith("Penalties", StringComparison.Ordinal) == true).Select(b => b.Text).ToList();
        r.Pens = (0, 0); Assert.Null(r.Pens); Assert.Empty(Said()); r.Pens = (4, 3); Assert.Equal(new[] { "Penalties, 4-3" }, Said()); r.Pens = (0, 3); Assert.Equal(new[] { "Penalties, 0-3" }, Said());
    }
}
