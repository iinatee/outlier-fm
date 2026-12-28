using System;
using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;

// The news after a match: every word whole in its box and apart from the next, panels apart and in the page, and what is worked out of the day
public class PressTests
{
    private readonly HashSet<string> _bad = new();
    private void Check(bool ok, string what) { if (!ok) _bad.Add(what); }
    private void Said() => Assert.True(_bad.Count == 0, _bad.Count + ":\n" + string.Join("\n", _bad.Take(14)));
    private static IEnumerable<Bx> All(Bx b) => (b.Kids ?? new()).SelectMany(k => new[] { k }.Concat(All(k)));
    private static float Needs(Bx b) => b.Narrow ? HomePlan.Slim(b.Text, b.Size) : Sheet.Wide(b.Text, b.Size, b.Bold);
    private static IEnumerable<(Bx B, float X, float Y)> Lines(Bx b, float x, float y) => ((b.Clip ? null : b.Kids) ?? new()).SelectMany(k => (!string.IsNullOrEmpty(k.Text) && !k.Wrap ? new[] { (k, x + k.X, y + k.Y) } : Array.Empty<(Bx, float, float)>()).Concat(Lines(k, x + k.X, y + k.Y)));
    private static string Words(Bx page, string key) => string.Join("|", All(page.Kids.First(k => k.Key == key)).Where(k => !string.IsNullOrEmpty(k.Text)).Select(k => k.Text));

    [Theory] [InlineData(2258, 884)] [InlineData(2100, 800)] [InlineData(2560, 900)]
    public void EveryPageStaysInItsBoxesAndEveryWordIsWhole(float w, float h)
    {
        foreach (var (name, page) in Presses.Pages(w, h))
        {
            Assert.All(page.Kids, k => Assert.Contains(k.Key, PressPlan.Parts)); Assert.Equal(page.Kids.Count, page.Kids.Select(k => k.Key).Distinct().Count());
            foreach (var a in page.Kids) { Check(a.X >= 0 && a.Y >= 0 && a.X + a.W <= w && a.Y + a.H <= h, $"{name}: {a.Key} leaves the page"); foreach (var b in page.Kids) if (a != b) Check(!(a.X < b.X + b.W && b.X < a.X + a.W && a.Y < b.Y + b.H && b.Y < a.Y + a.H), $"{name}: {a.Key} on {b.Key}"); }
            foreach (var tile in page.Kids)
            {
                Inside($"{name}/{tile.Key}", tile, tile.W, tile.H); foreach (var b in All(tile).Where(b => !string.IsNullOrEmpty(b.Text)))
                    if (b.Wrap) Check(b.Size * 1.3f * ReportPlan.Lines(b.Text, b.Size * (b.Narrow ? 0.8f : 1), b.W, b.Narrow) <= b.H + 3, $"{name}/{tile.Key}: '{b.Text}' is higher than {b.H}"); else Check(Needs(b) <= b.W + 0.5f, $"{name}/{tile.Key}: '{b.Text}' needs {Needs(b):0}, has {b.W:0}");
                var l = Lines(tile, 0, 0).Select(q => { float n = Needs(q.B), from = q.X + (q.B.Align < 0 ? 0 : q.B.Align == 0 ? (q.B.W - n) / 2 : q.B.W - n); return (q.B, From: from, To: from + n, Mid: q.Y + q.B.H / 2); }).OrderBy(q => q.From).ToList();
                for (int i = 0; i < l.Count; i++) for (int j = i + 1; j < l.Count && l[j].From < l[i].To + 2; j++) if (Math.Abs(l[i].Mid - l[j].Mid) < 7) Check(false, $"{name}/{tile.Key}: '{l[i].B.Text}' ends at {l[i].To:0}, '{l[j].B.Text}' begins at {l[j].From:0}");
            }
        }
        Said();
        void Inside(string at, Bx b, float iw, float ih) { foreach (var k in (b.Clip ? null : b.Kids) ?? new()) { Check(k.X >= -1 && k.Y >= -1 && k.X + k.W <= iw + 1 && (b.Scrolls || k.Y + k.H <= ih + 1), $"{at}: {k.Text ?? k.Sig ?? "box"} {k.X:0},{k.Y:0} {k.W:0}x{k.H:0} in {iw:0}x{ih:0}"); Inside(at, k, k.W, k.H); } }
    }

    [Fact]
    public void TheDayIsSaidAsItWas()
    {
        var f = Presses.Day(); var p = PressPlan.Build(f, 2258, 884); Assert.Contains("Eredivisie, Sunday 9 October", Words(p, "lead")); Assert.Contains("8 matches, 20 goals", Words(p, "games"));
        string games = Words(p, "games"); Assert.Contains("M. Bro Hansen|31' (pen)", games); Assert.Contains("F. Penot|41', 88'", games); Assert.Contains("D. Vermeer|77' (og)", games); Assert.DoesNotContain("Red", games);
        Assert.Equal(new[] { ("Behind Ajax", "4 points", "1st"), ("Behind AZ", "1 point", "2nd"), ("Ahead of Twente", "2 points", "4th"), ("Matches in hand", "1", "on all 3") }, PressRule.Position(f)); Assert.Contains("3rd of 18", Words(p, "position"));
        string next = Words(p, "next"); Assert.Contains("Home, in 3 days", next); Assert.Contains("9th", next); Assert.Contains("at Volendam|2 - 2|Result today", next); Assert.Contains("Feyenoord", next);
    }

    // Newcastle 0 - 3 Arsenal on 21 November, played with Instant Result (run of 27 Dec 2026 on 0.46.1): the page had Arsenal 2 - 0 Hull City of 7 November, and 0 - 1 among the results
    private static Named T(string n) => new() { Name = n, Raw = n };
    private static PressFacts Newcastle(string home, string away, string score, string day)
    {
        var f = new PressFacts { Score = score, Day = day, Today = "21/11/2026", Us = T("Arsenal") }; f.Home.Team = T(home); f.Away.Team = T(away);
        var g = new PressGame { Home = T("Newcastle"), Away = T("Arsenal"), HomeN = 0, AwayN = 1 }; g.Result.Raw = "\x02" + "0 - 1"; foreach (string who in new[] { "A", "B", "C" }) g.AwayBy.Add(new PressEvent { Who = who, When = "9", Kind = 0 }); f.Games.Add(g);
        var s = new PressStory { One = 0, Two = 3, Day = "21/11/2026" }; s.S.Title = "Arsenal win"; s.S.One = T("Newcastle"); s.S.Two = T("Arsenal"); f.Stories.Add(s); return f;
    }

    [Fact]
    public void TheMatchBeforeIsNotTakenForTheOneJustPlayed()
    {
        var f = Newcastle("Arsenal", "Hull City", "2 - 0", "7/11/2026"); Assert.False(PressRule.OfToday(f, 9)); Assert.True(PressRule.Ours(f.Games[0], f));
        Game G(string day, string one, string two) => new() { Day = day, One = T(one), Two = T(two) };
        Assert.True(PressRule.Ours(G("21/11/2026", "Newcastle", "Arsenal"), f)); Assert.False(PressRule.Ours(G("7/11/2026", "Arsenal", "Hull City"), f)); Assert.False(PressRule.Ours(G("21/11/2026", "Everton", "Fulham"), f)); Assert.False(PressRule.Ours(G("", "Newcastle", "Arsenal"), f));
        f.Day = "21/11/2026"; Assert.True(PressRule.OfToday(f, 0)); f.Day = ""; Assert.Null(PressRule.OfToday(f, 0.5f)); Assert.True(PressRule.OfToday(f, 2));
    }

    [Fact]
    public void AScoreFromBeforeTheEndGivesWayToTheResult()
    {
        var f = Newcastle("Newcastle", "Arsenal", "0 - 1", "21/11/2026"); Assert.Contains("more scorers", PressRule.Doubt(f)); PressRule.Raise(f, true); Assert.Equal("0 - 3", f.Score); Assert.Equal((0, 3), (f.Games[0].HomeN, f.Games[0].AwayN)); Assert.Equal("", PressRule.Doubt(f));
        // known at full time: that stays; a meeting of another day says nothing; and never fewer goals
        f = Newcastle("Newcastle", "Arsenal", "1 - 3", "21/11/2026"); PressRule.Raise(f, false); Assert.Equal("1 - 3", f.Score); PressRule.Raise(f, true); Assert.Equal("1 - 3", f.Score); Assert.Contains("among the results", PressRule.Doubt(f));
        f = Newcastle("Newcastle", "Arsenal", "0 - 1", "21/11/2026"); f.Stories[0].Day = "3/1/2026"; PressRule.Raise(f, true); Assert.Equal("0 - 1", f.Score);
        f = Newcastle("Newcastle", "Arsenal", "0 - 3", "21/11/2026"); f.Games[0].AwayN = 3; f.Games[0].Result.Raw = "0 - 3"; Assert.Contains("without a link", PressRule.Doubt(f));
        var g = Newcastle("Newcastle", "Arsenal", "0 - 3", "21/11/2026"); Assert.NotEqual(PressRule.Says(f), PressRule.Says(g)); Assert.Equal(PressRule.Says(g), PressRule.Says(Newcastle("Newcastle", "Arsenal", "0 - 3", "21/11/2026")));
    }

    // The run of 0.48.1: Instant Result pressed before the match. FM's fixture had no score when it was asked, and the page gave up though the news and the results had it
    [Fact]
    public void AMatchWithoutAScoreGetsItFromTheNewsOrTheResults()
    {
        PressFacts F() { var f = Newcastle("Newcastle", "Arsenal", "", "21/11/2026"); (f.Games[0].HomeN, f.Games[0].AwayN, f.Games[0].Result.Raw) = (double.NaN, double.NaN, ""); f.Games[0].AwayBy.Clear(); return f; }
        var f = F(); PressRule.Raise(f, true); Assert.Equal("0 - 3", f.Score);
        f = F(); f.Stories.Clear(); (f.Games[0].HomeN, f.Games[0].AwayN, f.Games[0].Final) = (0, 0, true); PressRule.Raise(f, true); Assert.Equal("0 - 0", f.Score);
        f = F(); f.Stories.Clear(); (f.Games[0].Result.Raw, f.Games[0].Result.Name) = ("\x02" + "0 - 1", "0 - 1"); PressRule.Raise(f, true); Assert.Equal("0 - 1", f.Score);
        // nowhere yet: none is made up, not from the 0 - 0 before a kick-off either; the page waits for it, but not for ever, and is read again
        f = F(); f.Stories.Clear(); (f.Games[0].HomeN, f.Games[0].AwayN) = (0, 0); PressRule.Raise(f, true); Assert.Equal("", f.Score); Assert.NotEqual("", PressRule.Doubt(f));
        Assert.Equal("the news, the score", PressRule.Lacks(f, false, true)); Assert.Equal("the score", PressRule.Lacks(f, true, true)); Assert.Equal("", PressRule.Lacks(f, true, false)); Assert.Equal("the two teams, the news", PressRule.Lacks(new PressFacts(), false, false));
        f.Settled = true; Assert.Contains("Newcastle", Words(PressPlan.Build(f, 2258, 884), "lead"));
    }

    // On a slow PC the answers come one by one over seconds: a reading is not let go while they do, or every try would start from nothing and FM's own page come in the end
    [Fact]
    public void ASlowPcIsWaitedFor()
    {
        int Tries(float every, float last, bool all) { int n = 0; float from = 0; for (float t = 0; t < 6; t += 0.05f) { float age = t - from, heard = Math.Min(MathF.Floor(age / every) * every, last); if (all && age >= last) return n; if (PressRule.LetGo(false, age, age - heard, n)) { n++; from = t; } } return n; }
        Assert.Equal(0, Tries(0.4f, 5.5f, true)); Assert.Equal(0, Tries(0.9f, 5.4f, true));                 // all in after five and a half seconds, in the first reading
        Assert.Equal(2, Tries(0.4f, 0.4f, false));                                                          // silent after the first answers: asked again, later each time
        Assert.False(PressRule.LetGo(false, 1.7f, 1.7f, 0)); Assert.True(PressRule.LetGo(false, 1.8f, 1.8f, 0)); Assert.False(PressRule.LetGo(false, 3.1f, 3.1f, 1)); Assert.True(PressRule.LetGo(false, 3.2f, 3.2f, 1)); Assert.False(PressRule.LetGo(false, 4.9f, 4.9f, 2)); Assert.True(PressRule.LetGo(false, 5f, 5f, 7));
        Assert.False(PressRule.LetGo(true, 0.8f, 0, 0)); Assert.True(PressRule.LetGo(true, 0.9f, 0, 0));       // every answer in, and not enough: soon
    }

    // The run of 0.48.0: Aston Villa against Sunderland at 17:30 stood as 0 - 0 on the page after a match at 15:00, and as "D 0 - 0" for both in the table
    [Fact]
    public void AMatchStillToComeHasItsKickOffAndNoScore()
    {
        var f = Newcastle("Newcastle", "Arsenal", "1 - 2", "21/11/2026"); f.Settled = true; (f.Games[0].HomeN, f.Games[0].AwayN, f.Games[0].Time) = (1, 2, "15:00");
        var g = new PressGame { Home = T("Aston Villa"), Away = T("Sunderland"), HomeN = 0, AwayN = 0, Time = "17:30" }; g.Result.Raw = "0 - 0"; f.Games.Add(g); int i = 0; foreach (string t in new[] { "Arsenal", "Aston Villa", "Sunderland", "Newcastle" }) f.Table.Add(new CompRow { Pos = ++i, Team = T(t), Played = "11", Points = "20" });
        Assert.False(g.Played); Assert.Null(PressRule.Today(f, g.Home)); Assert.Null(PressRule.Today(f, g.Away)); Assert.Equal("", PressRule.Doubt(f));
        var p = PressPlan.Build(f, 2258, 884); Assert.Contains("17:30", Words(p, "games")); Assert.DoesNotContain("0 - 0", Words(p, "games")); Assert.DoesNotContain("0 - 0", Words(p, "table")); Assert.DoesNotContain("game:1", All(p).Select(b => b.Do));
        // one that began with yours has no result yet: read again
        g.Time = "15:00"; Assert.Contains("without a result", PressRule.Doubt(f)); g.Time = "17:30";
        // a goalless draw that is over is one, told by either of the two; a goal says it has begun
        string was = PressRule.Says(f); g.Final = true; Assert.True(g.Played); Assert.NotEqual(was, PressRule.Says(f)); Assert.Equal((0, 0), (PressRule.Today(f, g.Home).Value.Own, PressRule.Today(f, g.Home).Value.Their)); Assert.Contains("0 - 0", Words(PressPlan.Build(f, 2258, 884), "games"));
        g.Final = false; g.Result.Raw = "\x02" + "0 - 0"; Assert.True(g.Played); g.Result.Raw = "0 - 1"; g.AwayN = 1; Assert.True(g.Played);
    }

    [Fact]
    public void EveryPressOfFmsPageIsThere()
    {
        foreach (var (name, f) in Presses.All().Where(q => q.Item2.Settled && q.Item2.Lead.Is))
        {
            var p = PressPlan.Build(f, 2258, 884); var all = All(p).Where(b => b.Do != null).Select(b => b.Do).ToHashSet(); Assert.Contains("lead", all); foreach (string k in new[] { "all:news", "all:games", f.Cup ? "all:players" : "all:table" }) Assert.Contains(k, all);
            Assert.All(PressRule.Others(f), g => Assert.Equal(g.Played, all.Contains("game:" + f.Games.IndexOf(g)))); Assert.All(f.Stories.Where(s => s.Is), s => Assert.Contains("story:" + f.Stories.IndexOf(s), all)); Assert.All(All(p).Where(b => b.Do != null), b => Assert.True(b.Lit));
        }
    }

    [Fact]
    public void NothingIsSaidToBeMissingBeforeFmHasAnswered()
    {
        string all = string.Join(" ", PressPlan.Parts.Select(k => Words(PressPlan.Build(Presses.Bare(false), 2258, 884), k))); Assert.DoesNotContain("No ", all); Assert.Contains("FC Groningen", all);
        string bare = string.Join(" ", PressPlan.Parts.Select(k => Words(PressPlan.Build(Presses.Bare(true), 2258, 884), k))); foreach (string s in new[] { "No match report", "No other news", "No other matches", "No table yet", "No data yet", "No match scheduled" }) Assert.Contains(s, bare);
    }

    [Fact]
    public void PositionOfTheLeaderTheLastAndOfTeamsLevel()
    {
        var f = Presses.Day(); f.Us = f.Table[0].Team; Assert.Equal(new[] { "Ahead of AZ", "Ahead of Roda JC", "Ahead of Twente", "Matches in hand" }, PressRule.Position(f).Select(l => l.What)); Assert.Equal("None", PressRule.Position(f)[3].Value);
        f.Us = f.Table[^1].Team; Assert.Equal(new[] { "Behind Volendam", "Behind NEC", "Behind Utrecht" }, PressRule.Position(f).Take(3).Select(l => l.What));
        f.Us = f.Table[6].Team; Assert.Equal(("Level with ADO", "0 points", "6th"), PressRule.Position(f)[1]); f.Table[5].Played = "9"; Assert.Equal(("Matches in hand", "1", "on ADO"), PressRule.Position(f)[3]);
        f.Us = new Named("Somebody else"); Assert.Empty(PressRule.Position(f)); foreach (var r in f.Table) r.Points = ""; f.Us = f.Table[3].Team; Assert.Empty(PressRule.Position(f));
    }

    [Fact]
    public void WhereFmDoesNotSayWhatHappenedAllOfItIsShown()
    {
        var l = new List<PressEvent> { new() { Who = "A. One", When = "12'" }, new() { Who = "B. Two", When = "45+2" } }; Assert.Equal(new[] { ("A. One", "12'"), ("B. Two", "45+2'") }, PressRule.Scorers(l)); l[0].Kind = 3; l[1].Kind = 0; Assert.Equal(new[] { ("B. Two", "45+2'") }, PressRule.Scorers(l));
    }

    [Fact]
    public void AMatchStillToComeHasItsTimeAndNoResult()
    {
        var f = Presses.Groups(); var g = f.Games[0]; Assert.Null(PressRule.Today(f, g.Home)); string s = Words(PressPlan.Build(f, 2258, 884), "games"); Assert.Contains("20:00", s); Assert.Contains("Group A", s); Assert.Contains("Group B", s);
        Assert.Equal((0d, 1d), PressRule.Today(f, f.Away.Team) is { } d ? (d.Own, d.Their) : default);
    }

    [Fact]
    public void AScoreIsFmsLinkAndIsNotPressedWhereNothingOpens()
    {
        var f = Presses.Day(); var g = PressRule.Others(f)[0]; g.Result = new Named { Raw = "a\x02" + "1 - 0\x01", Name = "1 - 0" }; string act = "game:" + f.Games.IndexOf(g);
        var on = All(PressPlan.Build(f, 2258, 884)).First(b => b.Do == act); Assert.True(on.Lit); Assert.Same(g.Result, on.Kids[0].Link);
        f.Shut = true; var off = All(PressPlan.Build(f, 2258, 884)).ToList(); Assert.DoesNotContain(off, b => b.Do?.StartsWith("game:") == true); Assert.DoesNotContain(off, b => b.Link == g.Result);
    }

    [Theory] [InlineData(2258, 884)] [InlineData(2100, 800)]
    public void ElevenHeadlinesAreWholeAndFmsNumberIsNotShown(float w, float h)
    {
        var f = Presses.Seen(); var p = PressPlan.Build(f, w, h); string all = Words(p, "stories"); Assert.All(f.Stories, s => Assert.Contains(s.S.Title, all)); Assert.DoesNotContain("9", Words(p, "lead").Split('|')); Assert.Equal("Match", PressRule.Kind("Match"));
    }
}
