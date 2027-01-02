using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;

// A press conference as a page (PressRoomPlan.cs). That every box and line has its room is tested with the other pages of a match day (MatchDayPlanTests)
public class PressRoomTests
{
    private static IEnumerable<Bx> All(Bx b) => (b.Kids ?? new()).SelectMany(All).Prepend(b);
    private static Bx Page(string name, float w = 2258) => PressRooms.Pages(w).Single(p => p.Item1 == name).Item2;

    private static RoomFacts Some(int writers, bool last) { var r = new RoomFacts { Boss = new Named { Name = "You", Raw = "You" } }; var f = r.Day; f.Ready = f.Settled = f.Known = f.OursHome = true; f.Open = MatchGrid.FactsOpen; for (int i = 0; i < writers; i++) r.Writers.Add(new Writer { P = new Named { Name = "Journalist " + i, Raw = "J" + i }, Paper = "Paper", Mood = "Pleased", Level = 7 }); var g = new Game { Opp = new Named { Name = "A", Raw = "A" }, Day = "1/11/2026", Over = true, Score = "1 - 0" }; if (last) f.Last.Add(g); return r; }

    [Fact]
    public void AFirstConferenceHasTheNextMatchesInTheRoomOfTheLast()
    {
        foreach (float w in new[] { 2258f, 1680 })
        {
            var first = MatchGrid.PressRoom(Some(3, false), w, 856); var before = MatchGrid.PressRoom(Some(3, true), w, 856); Assert.DoesNotContain(first.Kids, k => k.Key == "last"); Assert.Contains(before.Kids, k => k.Key == "last"); Assert.Contains(before.Kids, k => k.Key == "table");
            Assert.True(first.Kids.Single(k => k.Key == "next").H > 1.8f * before.Kids.Single(k => k.Key == "next").H);
        }
    }

    // The league and the matches are a press away in both shapes, and both shapes have the same parts
    [Fact]
    public void BothShapesHaveTheSameParts()
    {
        foreach (string page in new[] { "press-room-before", "press-room-many", "press-room-done" }) Assert.Equal(Page(page).Kids.Select(k => k.Key).OrderBy(k => k), Page(page + "-169", 1680).Kids.Select(k => k.Key).OrderBy(k => k));
        var closed = Page("press-room-before"); Assert.DoesNotContain(closed.Kids, k => k.Key is "table" or "next" or "last" or "shade"); Assert.Contains(closed.Kids, k => k.Do == "menu:" + MatchGrid.FactsOpen); Assert.Contains(closed.Kids, k => k.Do == "menu:" + MatchGrid.SaidOpen);
    }

    // However many come, each has a place of his own, and at most two rows of them stand over the middle
    [Theory] [InlineData(1)] [InlineData(5)] [InlineData(6)] [InlineData(9)] [InlineData(14)] [InlineData(23)]
    public void EveryJournalistHasAPlace(int n)
    {
        foreach (float w in new[] { 2258f, 1680 })
        {
            var r = Some(n, true); r.Day.Open = ""; var page = MatchGrid.PressRoom(r, w, 856); var at = page.Kids.Where(k => k.Key[0] == 'w' && char.IsDigit(k.Key[1])).ToList(); Assert.Equal(n, at.Count); Assert.InRange(at.Select(k => k.Y).Distinct().Count(), 1, 2); Assert.Equal(n, page.Kids.Count(k => k.Pop && k.Key[0] == 'r'));
            float say = page.Kids.Single(k => k.Key == "say").Y; Assert.All(at, k => Assert.True(k.X >= 0 && k.X + k.W <= w && k.Y + k.H <= say)); foreach (var a in at) Assert.DoesNotContain(at, b => a != b && a.Y == b.Y && a.X < b.X + b.W && b.X < a.X + a.W);
        }
    }

    [Fact]
    public void EveryAnswerCanBePressedUntilOneIs()
    {
        int Open(string page) => All(Page(page)).Count(b => b.Do?.StartsWith("say:") == true && b.W > 0); Assert.True(Open("press-room-before") >= 4); Assert.Equal(0, Open("press-room-said"));
        Assert.Equal(3, All(Page("press-room-more").Kids.Single(k => k.Key == "menu")).Count(b => b.Do?.StartsWith("say:more") == true));
    }

    // Only what changes with a press is made anew: the panels round it have the same boxes
    [Fact]
    public void APressChangesNothingAroundIt()
    {
        var a = Page("press-room-before"); var b = Page("press-room-said"); Assert.Equal(a.Kids.Select(k => k.Key), b.Kids.Select(k => k.Key));
        Assert.NotEqual(All(a.Kids.Single(k => k.Key == "yours")).Select(k => k.Text), All(b.Kids.Single(k => k.Key == "yours")).Select(k => k.Text));
        foreach (string key in new[] { "asker", "you", "question", "say", "w0", "w1", "r0", "r1", "sum", "c1", "factsb", "saidb" }) Assert.Equal(All(a.Kids.Single(k => k.Key == key)).Select(k => (k.Text, k.X, k.Y)), All(b.Kids.Single(k => k.Key == key)).Select(k => (k.Text, k.X, k.Y)));
    }

    [Fact]
    public void NothingIsSaidOfWhatIsNotKnownYet()
    {
        List<string> Words(Bx b) => All(b).Where(k => k.Text != null).Select(k => k.Text).ToList(); var none = Some(0, false); none.Day.Settled = none.Day.Ready = false; var l = Words(MatchGrid.PressRoom(none, 2258, 856)); foreach (string s in new[] { "No matches scheduled", "No table in this competition", "Loading" }) Assert.DoesNotContain(s, l);
        var nation = Some(0, false); nation.NoTable = true; l = Words(MatchGrid.PressRoom(nation, 2258, 856)); foreach (string s in new[] { "No matches scheduled", "No table in this competition" }) Assert.Contains(s, l);
    }

    [Fact]
    public void TheOneWhoAsksIsLit() { var page = Page("press-room-before"); var lit = page.Kids.Single(k => k.Key == "speaks"); var at = page.Kids.Single(k => k.Key == "w1"); Assert.Equal((at.X, at.Y, at.W, at.H), (lit.X, lit.Y, lit.W, lit.H)); }

    [Fact]
    public void MatchesAreSplitIntoPlayedAndToCome()
    {
        Game G(string opp, string day, bool over, string score = "") => new() { Opp = new Named { Name = opp, Raw = opp }, Day = day, Over = over, Score = score };
        var (last, next) = RoomFacts.Split(new[] { G("A", "1/11/2026", true, "1 - 0"), G("B", "8/11/2026", true, "0 - 0"), G("D", "2/12/2026", false), G("C", "21/11/2026", false), G("", "28/11/2026", false), G("E", "9/11/2026", true) });
        Assert.Equal(new[] { "B", "A" }, last.Select(g => g.Opp.Name)); Assert.Equal(new[] { "C", "D" }, next.Select(g => g.Opp.Name));
    }

    // The next question comes before all of them have been read again: the list never loses anybody, or a mood, on the way
    [Fact]
    public void JournalistsStayUntilAllAreReadAgain()
    {
        Writer W(string name, string mood) => new() { P = new Named { Name = name, Raw = name }, Mood = mood, Paper = "P" }; var shown = new List<Writer> { W("A", "Pleased"), W("B", "Neutral") };
        Assert.Same(shown, RoomFacts.Take(shown, new())); Assert.Same(shown, RoomFacts.Take(shown, new() { W("A", "Annoyed"), W("", "") }));
        var now = RoomFacts.Take(shown, new() { W("A", "Annoyed"), W("B", "") }); Assert.Equal(new[] { "Annoyed", "Neutral" }, now.Select(w => w.Mood)); Assert.Single(RoomFacts.Take(new(), new() { W("A", ""), W("", "") }));
    }

    // How each took the last answer: against the mood before it, however often the same answer is read again
    [Fact]
    public void AMoodIsAnotherOneOnlySinceTheLastAnswer()
    {
        Writer W(string mood) => new() { P = new Named { Name = "A", Raw = "A" }, Mood = mood }; List<Writer> Then(List<Writer> shown, string mood, int turn) => RoomFacts.Take(shown, new() { W(mood) }, turn); bool Moved(List<Writer> l) => StageRule.Moved(l[0].From, l[0].Mood);
        var l = Then(new(), "Neutral", 0); Assert.False(Moved(l)); l = Then(l, "Neutral", 1); Assert.False(Moved(l)); l = Then(l, "Pleased", 1); Assert.True(Moved(l)); Assert.Equal("Neutral", l[0].From);
        l = Then(l, "Pleased", 1); Assert.True(Moved(l)); l = Then(l, "Pleased", 2); Assert.False(Moved(l));
        // the word comes a moment after the name
        l = Then(l, "", 3); Assert.False(Moved(l)); l[0].Mood = "Annoyed"; l = RoomFacts.Take(l, l, 3); Assert.True(Moved(l)); Assert.Equal("Pleased", l[0].From);
    }

    // What only starts it isn't something you said
    [Fact]
    public void WhatYouSaidStaysBesideYouUntilTheNextAnswer()
    {
        var r = new RoomFacts(); Assert.Equal("", r.Yours(null)); Assert.Equal("a", r.Yours("a")); r.Day.Said = "b"; Assert.Equal("b", r.Yours("a")); r.Acts.Add("Start"); r.Day.Said = "Start"; Assert.Equal("", r.Yours("a")); r.Day.Said = ""; Assert.Equal("", r.Yours("Start"));
    }

    // Those who changed with the last answer come on one after the other and are counted up; with nobody changed all of them do, once; who answers quickly waits for none of it
    [Fact]
    public void ReactionsComeOnInTurn()
    {
        var page = Page("press-room-before"); float Late(int i) => page.Kids.Single(k => k.Key == "r" + i).Late; Assert.Equal(0, Late(0)); Assert.True(Late(1) < Late(6) && Late(6) < Late(7)); Assert.All(page.Kids.Where(k => k.Pop), k => Assert.True(k.Late <= 1));
        var c = page.Kids.Single(k => k.Key == "c1"); Assert.True(c.Counts); Assert.Equal(2, All(c).Single(k => k.Steps != null).Steps.Length); Assert.False(page.Kids.Single(k => k.Key == "c2").Counts);
        var r = Some(20, true); r.Day.Open = ""; Assert.InRange(MatchGrid.PressRoom(r, 2258, 856).Kids.Where(k => k.Pop).Max(k => k.Late), 0.5f, 1); r.Day.Brisk = true; Assert.All(MatchGrid.PressRoom(r, 2258, 856).Kids.Where(k => k.Pop), k => Assert.Equal(0, k.Late));
    }

    // FM's words for a talk, 0 to 8, as the five of the team talk
    [Theory]
    [InlineData("Very Happy", 8, 0)] [InlineData("Delighted", 7, 0)] [InlineData("Pleased", 7, 1)] [InlineData("Happy", 6, 1)] [InlineData("Neutral", 4, 2)] [InlineData("Expressionless", 4, 2)] [InlineData("Concerned", 2, 3)] [InlineData("Annoyed", 1, 4)] [InlineData("Very Unhappy", 0, 4)] [InlineData("", -1, -1)] [InlineData("-", 4, -1)] [InlineData("Tr\u00e8s content", 8, 0)] [InlineData("Content", 6, 1)]
    public void AReactionIsOneOfFive(string said, int level, int way) => Assert.Equal(way, MatchGrid.Took(said, level, true));

    // White on it can be read whatever the club's colour
    [Fact]
    public void TheWallIsNeverTooLight()
    {
        foreach (uint c in new uint[] { 0xFFFFFF, 0xFFFF00, 0x000000, 0xDB0007, 0x6CABDD, 0xE9C41F, 0x00A650, 0xFF8800, 0x8A8A8A }) { var (side, mid) = StageRule.Wall(c); Assert.True(ClubInk.Contrast(side, Olr.White) >= 6.9 && ClubInk.Contrast(mid, Olr.White) >= 6.9, $"{c:X6}: {side:X6} {mid:X6}"); }
    }
}

// When the pages come onto the screen (OpeningRule.cs)
public class OpeningTests
{
    [Fact]
    public void ItWaitsUntilAllIsThereAndNeverLongForPictures()
    {
        Assert.True(OpeningRule.Ready(true, false, false, false, false, 0)); Assert.False(OpeningRule.Ready(false, false, true, true, true, 5)); Assert.True(OpeningRule.Ready(false, true, true, true, true, 0));
        foreach (var (bar, pics, still) in new[] { (false, true, true), (true, false, true), (true, true, false) }) { Assert.False(OpeningRule.Ready(false, true, bar, pics, still, 0.05f)); Assert.True(OpeningRule.Ready(false, true, bar, pics, still, OpeningRule.Rest)); }
    }

    [Fact]
    public void AWindowStaysOnlyForTheOneThatFollowsAnAnswer()
    {
        Assert.True(OpeningRule.Stays(true, true, false, false, 0.2f)); Assert.False(OpeningRule.Stays(false, true, false, false, 0.2f)); Assert.False(OpeningRule.Stays(true, true, true, false, 0.2f)); Assert.False(OpeningRule.Stays(true, true, false, true, 0.2f)); Assert.False(OpeningRule.Stays(true, true, false, false, 9));
        Assert.True(OpeningRule.Goes(true, false, 0)); Assert.False(OpeningRule.Goes(false, false, 0.1f)); Assert.True(OpeningRule.Goes(false, false, 0.31f)); Assert.False(OpeningRule.Goes(false, true, 0.5f)); Assert.True(OpeningRule.Goes(false, true, 1.1f));
    }

    // His logs of 0.53 to 0.55 (1 Jan 2027): words 55 ms after FM's window, and 200 ms more until FM's own opening was over, in 39 of 39. Now it is whole before that is
    [Fact]
    public void AWindowDoesNotWaitForFMsOwnOpening()
    {
        Assert.True(OpeningRule.May(true, 0)); Assert.False(OpeningRule.May(false, 0.05f)); Assert.True(OpeningRule.May(false, OpeningRule.Faced));
        Assert.True(0.055f + OpeningRule.Faced + OpeningRule.Comes < 0.25f);
        Assert.False(OpeningRule.Ready(false, true, true, true, false, 0.1f));       // FM's panel does, and ours goes into it then
        string open = System.IO.File.ReadAllText(System.IO.Path.Combine(AwayTests.Code(), "MatchDayOpen.cs")), day = System.IO.File.ReadAllText(System.IO.Path.Combine(AwayTests.Code(), "MatchDay.cs"));
        string loosed = open[open.IndexOf("static void Loosed(", System.StringComparison.Ordinal)..open.IndexOf("static void Seen(", System.StringComparison.Ordinal)];
        Assert.Contains("(p.Inked || !p.Loose) && OpeningRule.May(", day); Assert.Contains("Seen(p, 0)", loosed); Assert.Contains("if (p.Window) Loosed(p);", day);
        Assert.Contains("Coming && !p.Loose || p.Loose && !p.Shown", day);           // it can be pressed as soon as it is seen
    }

    // On the way in from Messages (owner 29 Dec 2026, 04:19): the whole screen stays as it was until the talk is there, then it is seen through to it evenly
    [Fact]
    public void TheScreenStaysUntilTheTalkIsThere()
    {
        Assert.False(OpeningRule.Clear(false, false, false, 0.15f)); Assert.False(OpeningRule.Clear(true, false, true, 0.9f)); Assert.True(OpeningRule.Clear(true, true, true, 0.4f));
        Assert.True(OpeningRule.Clear(false, false, true, 0.3f)); Assert.True(OpeningRule.Clear(false, false, false, OpeningRule.Begun));      // it went again, or never came
        var r = new PagePictureRule(); r.Hold(true); const float dt = 1 / 60f; float t = 0, was = 1; int steps = 0;
        for (; t < 0.4f; t += dt) { r.Look(dt, true, true, false, OpeningRule.Clear(t > 0.1f, false, t > 0.1f, t), 1); Assert.True(r.Shields); Assert.Equal(1, r.Alpha); }
        for (; r.At != PagePictureRule.Is.Off && steps < 60; steps++) { r.Look(dt, true, true, false, true, 1); Assert.True(r.Alpha <= was); was = r.Alpha; }
        Assert.InRange(steps, 6, 20);
        r.Hold(true); for (t = 0; t < PagePictureRule.Longest + 0.1f; t += dt) r.Look(dt, true, true, false, false, 1); Assert.False(r.Shields);          // never for good
    }
}

// How they leave it (AwayRule.cs)
public class AwayTests
{
    [Fact]
    public void AWindowLeavesAtOnceAndAnInterviewWaitsForTheNextPage()
    {
        Assert.True(AwayRule.Goes(true, true, 1, 0));
        Assert.False(AwayRule.Goes(false, false, 1, 0)); Assert.True(AwayRule.Goes(false, false, 2, 0.02f));
        Assert.False(AwayRule.Goes(false, true, 9, 0.3f)); Assert.True(AwayRule.Goes(false, true, 40, AwayRule.Next));
    }

    // A half-time talk stood over the second half, at the 60 frames a second a match has unless another rate is chosen (1 Jan 2027, on 0.54): what makes it go ran only in the frames
    // between two beats, and there are none then
    [Theory]
    [InlineData(30)] [InlineData(60)] [InlineData(74)] [InlineData(120)] [InlineData(180)]
    public void ATalkIsGoneAtEveryFrameRate(int rate)
    {
        string probe = System.IO.File.ReadAllText(System.IO.Path.Combine(Code(), "Probe.cs"));
        string Body(string from) { int at = probe.IndexOf(from, System.StringComparison.Ordinal); return probe[at..probe.IndexOf("\n    }", at, System.StringComparison.Ordinal)]; }
        const string Day = "if (MatchDay.Moving) Run(\"matchday\", BDay, t);";
        bool each = Body("private static void Moves(float t)").Contains(Day), between = each || Body("public static void Between()").Contains(Day);
        Assert.Contains("Moves(t);", Body("public static void Tick()")); Assert.Contains("Moves(t);", Body("public static void Between()"));
        foreach (bool window in new[] { false, true })
        {
            var pace = new FrameRule.Pace(); float dt = 1f / rate; for (int i = 0; i < 600; i++) pace.Frame(dt, false);
            double from = -1, t = 0; int frames = 0; bool gone = false;
            for (; t < 1.5 && !gone; t += dt)
            {
                bool beat = pace.Frame(dt, false);
                if (beat ? each : between) { frames++; if (from < 0 && AwayRule.Goes(window, t < 0.3, frames, (float)t)) from = t; }
                if (beat && from >= 0 && AwayRule.Seen(t - from, 1) <= 0) gone = true;
            }
            Assert.True(gone, $"{rate} frames a second: still there after {t:0.0} s");
        }
    }
    internal static string Code([System.Runtime.CompilerServices.CallerFilePath] string at = "") => System.IO.Path.Combine(System.IO.Path.GetDirectoryName(at)!, "..", "Outlier");

    [Fact]
    public void WhateverHoldsATalkUpItIsTakenOff()
    {
        Assert.False(AwayRule.Over(AwayRule.Next + AwayRule.Fade * 2)); Assert.True(AwayRule.Over(AwayRule.Limit)); Assert.True(AwayRule.Over(float.NaN));
        string away = System.IO.File.ReadAllText(System.IO.Path.Combine(Code(), "MatchDayAway.cs")), open = System.IO.File.ReadAllText(System.IO.Path.Combine(Code(), "MatchDayOpen.cs"));
        // ... once a beat, where the fade isn't asked; and its words go with it onto FM's screen, which has no font
        Assert.Contains("AwayRule.Over(since)", away[away.IndexOf("static void Away(", System.StringComparison.Ordinal)..]);
        Assert.True(away.IndexOf("Kept(p.Host, true)", System.StringComparison.Ordinal) is > 0 and var k && k < away.IndexOf("Raise(p.Host, root", System.StringComparison.Ordinal));
        Assert.True(open.IndexOf("Kept(p.Host, false)", System.StringComparison.Ordinal) is > 0 and var h && h < open.IndexOf("p.Host.RemoveFromHierarchy()", System.StringComparison.Ordinal));
    }

    [Fact]
    public void ThePageHeComesBackToIsWholeBeforeAnythingOfItIsSeen()
    {
        // Messages, which FM opens anew after a press conference: not Home, which stands there meanwhile
        Assert.False(AwayRule.Whole(true, false, true, true, true, 0.1f)); Assert.False(AwayRule.Whole(false, true, true, true, true, 0.1f)); Assert.True(AwayRule.Whole(true, true, true, true, true, 0.1f));
        Assert.True(AwayRule.Whole(true, false, true, true, true, AwayRule.Begins));                 // FM opened nothing
        Assert.True(AwayRule.Whole(true, false, false, true, true, AwayRule.Settles));               // a meeting: the page under it was there all the time
        // FM's own part still moving off, or the list not back: waited for, but not for good
        foreach (var (off, list) in new[] { (false, true), (true, false) }) { Assert.False(AwayRule.Whole(true, true, true, off, list, 0.3f)); Assert.True(AwayRule.Whole(true, true, true, off, list, AwayRule.Gone)); }
        Assert.False(AwayRule.Whole(false, true, true, true, true, 1));                              // never an empty page
    }

    [Fact]
    public void ItFadesInOneGoAndNotAtAllWithoutMotion()
    {
        float was = 1.1f; for (float t = 0; t < AwayRule.Fade; t += 0.016f) { float now = AwayRule.Seen(t, 1); Assert.True(now < was); was = now; }
        Assert.Equal(1, AwayRule.Seen(0, 1)); Assert.Equal(0, AwayRule.Seen(AwayRule.Fade, 1)); Assert.Equal(0, AwayRule.Seen(0, 0)); Assert.True(AwayRule.Seen(0.05, 0.5f) < AwayRule.Seen(0.05, 1));
    }

    [Fact]
    public void ThePictureOfAPressConferenceFadesWhereThatOfAPageGoesAtOnce()
    {
        foreach (bool parts in new[] { false, true })
        {
            var r = new PagePictureRule(); r.Hold(parts); r.Look(0.016f, true, true, false, false, 1); Assert.True(r.Shields); Assert.Equal(1, r.Alpha);
            for (int i = 0; i < 2; i++) r.Look(0.016f, true, true, false, true, 1);
            Assert.Equal(parts ? PagePictureRule.Is.Leaves : PagePictureRule.Is.Off, r.At); if (!parts) continue;
            Assert.False(r.Shields); int n = 0; float was = 1; while (r.At == PagePictureRule.Is.Leaves && n++ < 60) { r.Look(0.016f, true, true, false, true, 1); Assert.True(r.Alpha <= was); was = r.Alpha; }
            Assert.InRange(n, 9, 12); r.Hold(); Assert.False(r.Parts);
        }
        // and where the page never comes, it still doesn't stay for good
        var s = new PagePictureRule(); s.Hold(true); for (int i = 0; i < 300; i++) s.Look(0.016f, true, true, false, false, 1); Assert.Equal(PagePictureRule.Is.Off, s.At);
    }
}

// Answers given one after the other without a pause (QuickRule)
public class QuickTests
{
    private static readonly string[] Old = { "Yes", "No" }, New = { "Never", "Always" };

    [Fact]
    public void AnotherQuestionIsShownAtOnceAndTheOldOneNeverForIt()
    {
        Assert.True(QuickRule.Other("How?", "Why?", Old, New, false)); Assert.False(QuickRule.Other("How?", "How?", Old, New, false)); Assert.False(QuickRule.Other("How?", "Why?", Old, Old, false));
        Assert.False(QuickRule.Other("How?", "Why?", Old, new[] { "Never", "" }, false)); Assert.False(QuickRule.Other("How?", "Why?", Old, System.Array.Empty<string>(), false)); Assert.False(QuickRule.Other("How?", "", Old, New, false)); Assert.True(QuickRule.Other("How?", "", Old, System.Array.Empty<string>(), true));
        Assert.True(QuickRule.In(true, true, true, 0.005f, 0.7f)); Assert.False(QuickRule.In(true, true, true, 0, 0.7f)); Assert.False(QuickRule.In(false, true, true, 0.3f, 0.7f));
        Assert.False(QuickRule.In(true, false, true, 0.1f, 0.7f)); Assert.True(QuickRule.In(true, false, true, 0.16f, 0.7f)); Assert.True(QuickRule.In(true, false, false, 0.06f, 0.7f)); Assert.True(QuickRule.In(false, false, false, 0.7f, 0.7f));
    }

    [Fact]
    public void APressAtHisPaceCountsAndOneInTheMomentNewTermsComeDoesNot()
    {
        // 0.4 s between two presses, the new window there after 0.13
        Assert.True(QuickRule.Meant(0.4f - 0.13f)); Assert.False(QuickRule.Meant(0.05f)); Assert.True(QuickRule.Brisk(0.6f)); Assert.False(QuickRule.Brisk(4));
    }

    [Fact]
    public void WhatWasKnownOfHimStaysInTheNextWindow()
    {
        var was = new MeetFacts { Kind = MeetKind.Agent, Sort = "National Agent", Bond = "Good" }; was.Man.P.Name = "A"; was.Man.Value = "\u00a35M"; was.Man.Age = 22; was.Man.Until = (2029, 6, 30);
        var now = new MeetFacts { Kind = MeetKind.Agent }; now.Man.P.Name = "A"; now.Man.Value = "\u00a36M"; MeetRule.Known(now, was);
        Assert.Equal("\u00a36M", now.Man.Value); Assert.Equal(22, now.Man.Age); Assert.Equal(2029, now.Man.Until.Year); Assert.Equal("National Agent", now.Sort); Assert.Empty(now.Wants);
    }
}
