using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;

// Talks with players and agents (MeetingPlan.cs). That every box and line has its room is tested with the other pages of a match day (MatchDayPlanTests)
public class MeetingTests
{
    private static IEnumerable<Bx> All(Bx b) => (b.Kids ?? new()).SelectMany(All).Prepend(b);
    private static Bx Page(string name, float w = 2258) => Meetings.Pages(w).Single(p => p.Item1 == name).Item2;
    private static List<string> Words(Bx b) => All(b).Where(k => k.Text != null).Select(k => k.Text).ToList();
    private static Named N(string s) => new() { Name = s, Raw = s };
    private static readonly Named You = N("You"), He = N("He");
    private static (Named, string, bool) H(string s) => (He, s, false);
    private static (Named, string, bool) Y(string s) => (You, s, true);
    private static string Told(IEnumerable<(Named By, string Said, bool Mine)> l) => string.Join(" ", l.Select(q => (q.Mine ? "+" : "") + q.Said));

    // FM's history of a talk: all of it each time, only the last speaker's lines, or only the newest
    [Theory]
    [InlineData("a", "a +b c", "b", "a +b c")]
    [InlineData("a +b c", "a +b c", "", "a +b c")]
    [InlineData("a", "a c", "b", "a +b c")]
    [InlineData("a", "c", "b", "a +b c")]
    [InlineData("a +b c", "c e", "d", "a +b c +d e")]
    [InlineData("a", "", "b", "a +b")]
    [InlineData("", "a", "", "a")]
    public void WhatWasSaidIsKeptOnceAndInItsOrder(string had, string now, string owed, string then)
    {
        List<(Named By, string Said, bool Mine)> Of(string s) => s.Split(' ').Where(q => q != "").Select(q => q[0] == '+' ? Y(q[1..]) : H(q)).ToList();
        var past = Of(had); MeetRule.Join(past, Of(now), You, owed); Assert.Equal(then, Told(past));
    }

    [Fact]
    public void WhatStandsInTheMiddleIsNotAlsoInTheHistory()
    {
        var l = new List<(Named By, string Said, bool Mine)> { H("a"), Y("b"), H("c") }; Assert.Equal("a +b", Told(MeetRule.Before(l, "c", false))); Assert.Equal("a +b c", Told(MeetRule.Before(l, "", true)));
    }

    [Fact]
    public void AWorriedPlayerIsAmberAndAnAngryOneRed()
    {
        foreach (string s in new[] { "Pessimistic", "Unhappy", "Concerned" }) Assert.Equal(-2, MeetRule.Tone(s, 2)); Assert.NotEqual(-2, MeetRule.Tone("Annoyed", 1)); Assert.True(MeetRule.Tone("Annoyed", 1) < 0); Assert.True(MeetRule.Tone("Pleased", 7) > 0);
    }

    [Fact]
    public void TheContractsBarIsThePartThatIsOver()
    {
        Assert.InRange(MeetRule.Gone((2024, 7, 1), (2026, 7, 1), (2025, 7, 1)), 0.49f, 0.51f); Assert.True(float.IsNaN(MeetRule.Gone((0, 0, 0), (2026, 7, 1), (2025, 7, 1))));
    }

    [Theory]
    [InlineData("\u00a324M", 24e6, "", "\u00a324M")]
    [InlineData("", 24500000, "\u00a355K p/w", "\u00a324.5M")]
    [InlineData("24500000", 24500000, "\u20ac55K p/w", "\u20ac24.5M")]
    [InlineData("", 0, "\u00a355K", "")]
    public void AReleaseClauseIsReadableWhateverFmGives(string said, double n, string like, string then) => Assert.Equal(then, MeetRule.Fee(said, n, like));

    [Fact]
    public void SeasonsAreTheLatestFirst()
    {
        MeetSeason S(string y) => new() { Year = y }; Assert.Equal(new[] { "2025/26", "2024/25", "2019" }, MeetRule.Latest(new() { S("2019"), S("2025/26"), S("2024/25") }).Select(y => y.Year)); Assert.Equal(2, MeetRule.Latest(new() { S(""), S("") }).Count);
    }

    [Fact]
    public void HeIsAmongHisRivalsHoweverManyAreBetter()
    {
        Rival R(string n, int mask, int halves) => new() { P = N(n), Mask = mask, Now = DealRule.Stars.Halves(halves, halves) }; var him = new MeetMan { P = N("X"), Mask = 4 };
        var l = MeetRule.Rivals(new[] { R("A", 4, 8), R("B", 4, 9), R("C", 8, 10), R("X", 4, 2), R("D", 4, 7) }, him, 3); Assert.Equal(new[] { "B", "A", "X" }, l.Select(q => q.P.Name)); Assert.Single(l, q => q.Him);
    }

    // The next line comes before all of them have been read again: nobody, and no mood, is lost on the way
    [Fact]
    public void ThoseInTheMeetingStayUntilAllAreReadAgain()
    {
        Sat S(string n, string mood) => new() { P = N(n), Mood = mood, Standing = mood == "" ? "" : "Leader", Level = mood == "" ? -1 : 4 }; var shown = new List<Sat> { S("A", "Pleased"), S("B", "Neutral") };
        Assert.Same(shown, MeetRule.Take(shown, new(), true)); Assert.Same(shown, MeetRule.Take(shown, new() { S("A", "Annoyed"), S("", "") }, true));
        var now = MeetRule.Take(shown, new() { S("A", "Annoyed"), S("B", "") }, true); Assert.Equal(new[] { "Annoyed", "Neutral" }, now.Select(q => q.Mood)); Assert.Equal("Leader", now[1].Standing);
        Assert.All(MeetRule.Take(new(), new() { S("A", "Annoyed") }, false), q => Assert.Equal("", q.Mood));
    }

    [Theory]
    [InlineData("meeting-player", 10)] [InlineData("meeting-team", 4)] [InlineData("meeting-agent", 4)] [InlineData("meeting-chat", 3)] [InlineData("meeting-said", 0)] [InlineData("meeting-over", 0)]
    public void EveryAnswerCanBePressedUntilOneIs(string page, int many) => Assert.Equal(many, All(Page(page)).Where(b => b.Do?.StartsWith("say:") == true && b.W > 0).Select(b => b.Do).Distinct().Count());

    [Fact]
    public void AWindowHasOneCross() { foreach (var (name, b) in Meetings.Pages()) Assert.Equal(name.Contains("agent") || name.Contains("chat") ? 1 : 0, All(b).Count(k => k.Do == "close")); }

    [Fact]
    public void WithoutTheRoomOnlyStatisticsRivalsLeagueAndMatchesAreLeftOut()
    {
        var wide = Page("meeting-player").Kids.Select(k => k.Key).ToHashSet(); var slim = Page("meeting-player-169", 1680).Kids.Select(k => k.Key).ToHashSet(); Assert.InRange(wide.Except(slim).Count(), 1, 2); Assert.Empty(slim.Except(wide));
        Assert.Equal(Page("meeting-team").Kids.Select(k => k.Key).OrderBy(k => k), Page("meeting-team-169", 1680).Kids.Select(k => k.Key).OrderBy(k => k));
    }

    // However many are in the meeting each has a locker, and the middle stands where it did
    [Theory] [InlineData(0)] [InlineData(1)] [InlineData(7)] [InlineData(13)] [InlineData(14)] [InlineData(28)] [InlineData(36)] [InlineData(50)] [InlineData(68)]
    public void EverybodyHasALocker(int n)
    {
        float say = -1; foreach (float w in new[] { 2258f, 1680 })
        {
            var r = new MeetFacts { Kind = MeetKind.Team }; r.Day.Ready = r.Day.Settled = true; for (int i = 0; i < n; i++) r.In.Add(new Sat { P = N("Player " + i), Plays = "GK", Mood = "Pleased", Level = 7 }); var page = MatchGrid.Meeting(r, w, 856, true); var at = page.Kids.Where(k => k.Key[0] == 'm' && char.IsDigit(k.Key[1])).ToList(); Assert.Equal(n, at.Count); Assert.Equal(n, page.Kids.Count(k => k.Pop));
            float top = page.Kids.Single(k => k.Key == "say").Y; if (say >= 0) Assert.Equal(say, top); say = top; Assert.Equal(400, top); Assert.All(at, k => Assert.True(k.X >= 0 && k.X + k.W <= w && k.W >= 90 && k.Y + k.H <= top, $"{k.Key} {k.X} {k.Y} {k.W} {k.H}")); foreach (var a in at) Assert.DoesNotContain(at, b => a != b && a.X < b.X + b.W && b.X < a.X + a.W && a.Y < b.Y + b.H && b.Y < a.Y + a.H);
        }
    }

    // An answer makes no locker again: only what is said, the reactions that are other ones and the count
    [Fact]
    public void AnAnswerMakesNoLockerAgain()
    {
        MeetFacts R(string mood, int level) { var r = new MeetFacts { Kind = MeetKind.Team }; r.Day.Ready = r.Day.Settled = true; r.Room.Boss = N("You"); for (int i = 0; i < 20; i++) r.In.Add(new Sat { P = N("Player " + i), Plays = "GK", Standing = "Influential", Mood = i == 3 ? mood : mood == "" ? "" : "Neutral", Level = i == 3 ? level : 4, Speaks = i == level }); return r; }
        Dictionary<string, string> Of(MeetFacts r) => MatchGrid.Meeting(r, 2258, 856, true).Kids.ToDictionary(k => k.Key, BxMend.Sign); var none = Of(R("", -1)); var a = Of(R("Pleased", 7)); var b = Of(R("Annoyed", 1));
        foreach (string key in a.Keys.Where(k => k[0] == 'm' || k is "say" or "you" or "sum")) { Assert.Equal(none[key], a[key]); Assert.Equal(a[key], b[key]); } Assert.Equal(new[] { "r3" }, a.Keys.Where(k => k[0] == 'r' && a[k] != b[k]));
    }

    [Fact]
    public void NothingIsSaidOfWhatIsNotKnownYet()
    {
        foreach (string kind in new[] { "player", "team", "agent", "chat" }) { var l = Words(Page("meeting-empty-" + kind)); foreach (string s in new[] { "Unknown", "None", "Nothing said yet", "No demands are currently available", "The meeting has ended" }) Assert.DoesNotContain(s, l); }
    }

    [Fact]
    public void AFactFmDoesNotGiveIsLeftOut() { var l = Words(Page("meeting-bare")); foreach (string s in new[] { "Release clause", "Wage", "Morale" }) Assert.DoesNotContain(s, l); }

    // Owner 28 Dec 2026, 22:08: "can the conversation be clearer who is saying what"
    [Fact]
    public void YoursIsAtTheRightAndHisAtTheLeftInTheOrderItWasSaid()
    {
        var page = Page("meeting-chat-eze"); var said = All(page.Kids.Single(k => k.Key == "past")).Single(k => k.Sig == "spoken"); Assert.True(said.FromEnd);
        var l = said.Kids.Where(k => k.Kids?.Any(q => q.Wrap && q.Text != null) == true).Select(k => (k.X, Right: k.X + k.W, k.Y, Text: k.Kids.Single(q => q.Wrap).Text)).ToList();
        Assert.Equal(new[] { "You wanted to see me? Shall we get down to business?", "I think you've trained really well lately, keep it up!", "I appreciate you noticing, thanks.", "Thanks boss. See you at training." }, l.OrderBy(q => q.Y).Select(q => q.Text));
        foreach (int i in new[] { 0, 2, 3 }) { Assert.Equal(l[0].X, l[i].X); Assert.True(l[i].X < 70); } Assert.True(l[1].Right > said.W - 70); Assert.Equal(3, said.Kids.Count(k => k.Face != null || All(k).Any(q => q.Face != null)));
        Assert.DoesNotContain(page.Kids, k => k.Key == "yours");       // it stands in the conversation
    }
    [Fact]
    public void WhatFmSaysOfATalkIsNotPutInHisMouth() => Assert.Null(Page("meeting-chat-over").Kids.Single(k => k.Key == "question").Kids.FirstOrDefault(k => k.Draw != null));
    [Fact]
    public void TheWindowKeepsItsHeightThroughATalk() { foreach (var (name, b) in Meetings.Pages()) if (name.Contains("agent") || name.Contains("chat")) Assert.Equal(MatchGrid.MeetTall(name.Contains("agent") ? MeetKind.Agent : MeetKind.Chat), b.H); Assert.True(MatchGrid.MeetH + 20 <= 945); }

    // FM asks an agent in its window for short talks (run of 0.48.0): "Player chat" was shown for him, without what he asks for
    [Fact]
    public void WhoSpeaksSaysWhoseWindowItIs()
    {
        Assert.Equal(MeetRule.Who.Player, MeetRule.With(true, false, "Declan Rice", "Declan Rice")); Assert.Equal(MeetRule.Who.Player, MeetRule.With(true, null, "Declan Rice", "Declan Rice"));
        Assert.Equal(MeetRule.Who.Agent, MeetRule.With(true, true, "Jay Smith", "Declan Rice")); Assert.Equal(MeetRule.Who.Agent, MeetRule.With(true, true, "", ""));
        Assert.Equal(MeetRule.Who.Else, MeetRule.With(true, false, "Jay Smith", "Declan Rice")); 
        // an agent with an offer is the person it is with himself (1 Jan 2027); staff and journalists are FM's
        Assert.Equal(MeetRule.Who.Agent, MeetRule.With(false, true, "Jay Smith", "Jay Smith")); Assert.Equal(MeetRule.Who.Agent, MeetRule.With(false, true, "", ""));
        Assert.Equal(MeetRule.Who.Else, MeetRule.With(false, false, "Jay Smith", "Jay Smith")); Assert.Equal(MeetRule.Who.Unknown, MeetRule.With(false, null, "Jay Smith", "Jay Smith"));
        foreach (var w in new[] { MeetRule.With(true, null, "Jay Smith", "Declan Rice"), MeetRule.With(null, true, "A", "B"), MeetRule.With(true, null, "", "B") }) Assert.Equal(MeetRule.Who.Unknown, w);
    }

    // Demands are always on the page before one can agree to them
    [Fact]
    public void AnAgentIsOnlyAnsweredOnceHisDemandsAreKnown()
    {
        Assert.True(MeetRule.Told(true, true, true, false)); Assert.True(MeetRule.Told(false, true, false, false)); Assert.True(MeetRule.Told(false, false, true, true));
        Assert.False(MeetRule.Told(false, true, true, false)); Assert.False(MeetRule.Told(false, false, false, false)); Assert.False(MeetRule.Told(false, false, true, false));
        foreach (string page in new[] { "meeting-agent-later", "meeting-agent-long", "meeting-agent-much" }) Assert.NotEmpty(All(Page(page).Kids.Single(k => k.Key == "wants")).Where(b => b.Wrap && b.Text != null));
    }

    // An agent who names no demands stays in ours (owner 1 Jan 2027, 14:03: "the interaction screen reverts to FMs own"): after an answer FM is given its time to name some
    [Theory]
    [InlineData(false, true, true, 0.5f, false)][InlineData(false, true, true, 0.6f, true)][InlineData(false, false, true, 1.4f, false)]
    [InlineData(true, true, true, 0.25f, false)][InlineData(true, true, true, 0.3f, true)][InlineData(true, true, false, 0, true)][InlineData(true, false, true, 0.5f, false)][InlineData(true, false, true, 0.6f, true)]
    public void AnAgentWhoAsksForNothingCanBeAnswered(bool offer, bool answered, bool said, float since, bool may) => Assert.Equal(may, MeetRule.Told(false, answered, said, false, offer, true, since));
    // and an offer isn't answered before it is known whom it is about, unless FM doesn't say
    [Fact]
    public void AnOfferWaitsForThePlayersName() { Assert.False(MeetRule.Told(false, true, false, false, true, false, 0.5f)); Assert.True(MeetRule.Told(false, false, false, false, true, false, 0.6f)); }
    // What a club would pay is shown if FM has it (owner 1 Jan 2027, 18:18), and lines without a sum change nothing
    [Fact]
    public void ASumFMHasOfAnOfferIsShown()
    {
        Assert.True(MeetRule.Sum("around \u00a3105M")); Assert.False(MeetRule.Sum("Barcelona are interested")); Assert.False(MeetRule.Sum(null));
        var t = Page("meeting-agent-offer-sum").Kids.Single(k => k.Key == "wants"); Assert.Contains(All(t), q => q.Text?.Contains("\u00a3105M") == true); Assert.DoesNotContain(All(t), q => q.Text == "No demands are currently available");
    }
    [Theory]
    [InlineData("meeting-agent-offer")][InlineData("meeting-agent-offer-bare")]
    public void AnOfferHasItsAnswersAndSaysThatNothingIsAskedFor(string page)
    {
        var b = Page(page); Assert.Equal(3, All(b).Where(q => q.Do?.StartsWith("say:") == true && q.W > 0).Select(q => q.Do).Distinct().Count());
        Assert.Contains(All(b.Kids.Single(k => k.Key == "wants")), q => q.Text == "No demands are currently available");
    }

    // What a ClubView is given: every part at the top has a name of its own. The bar's title had none, so no team meeting and no page of a talk could open (run of 0.48.2)
    private static void Keyed(string at, Bx b)
    {
        var keys = b.Kids.Select(k => k.Key).ToList(); Assert.True(keys.All(k => !string.IsNullOrEmpty(k)), $"{at}: a part without a key after \"{keys.TakeWhile(k => !string.IsNullOrEmpty(k)).LastOrDefault()}\"");
        Assert.True(keys.Distinct().Count() == keys.Count, $"{at}: {string.Join(", ", keys.GroupBy(k => k).Where(g => g.Count() > 1).Select(g => g.Key))} twice");
        foreach (var k in b.Kids) { var live = All(k).Where(q => q.Live != null).Select(q => q.Live).ToList(); Assert.True(live.Distinct().Count() == live.Count, $"{at}/{k.Key}: a live part twice"); }
    }

    [Fact]
    public void EveryPartOfEveryPageHasAKeyOfItsOwn()
    {
        foreach (string club in new[] { "", "Arsenal", "Borussia M\u00f6nchengladbach" }) { foreach (string title in new[] { "Team Meeting", "Player Meeting" }) Keyed($"bar of {title}, {club}", MatchGrid.MeetBar(club, title)); Keyed("bar of a press conference, " + club, MatchGrid.PressBar(club)); }
        foreach (float w in new[] { 2258f, 1680 }) foreach (var (name, b) in Meetings.Pages(w, 856).Concat(PressRooms.Pages(w, 856))) Keyed(name, b);
    }

    // Any mix of what FM may leave out or give late, in every kind of talk: a page is made of it, and every part has its key
    [Fact]
    public void WhateverFmLeavesOutThereIsAPage()
    {
        var any = new System.Random(5); bool Yes() => any.Next(2) == 0; string S(params string[] l) => Yes() ? "" : l[any.Next(l.Length)]; Named M(string n) => Yes() ? N(n) : new Named();
        for (int i = 0; i < 4000; i++)
        {
            var kind = (MeetKind)(i % 4); var r = new MeetFacts { Kind = kind, Sort = S("National Agent"), Bond = S("No relationship with you"), Sum = S("He is pleased"), Wanted = Yes() }; var f = r.Day; r.Room.Boss = M("You"); r.Room.Mood = S("Tense"); r.Room.NoTable = Yes();
            f.Ready = Yes(); f.Settled = Yes(); f.Known = Yes(); f.Done = Yes(); f.Turning = Yes(); f.Asker = M("A 0"); f.Paper = S("Team leader"); f.AskerSaid = S("Annoyed", "Unheard of"); f.AskerLevel = any.Next(-1, 9); f.Question = S("What are you going to change?"); f.MoreName = S("Additional actions"); f.Said = S("Answer 0", "Gone");
            for (int k = any.Next(4); k > 0; k--) { var h = new Say { Head = Yes(), Text = S("Convince"), Path = "opt:" + k }; for (int j = any.Next(4); j > 0; j--) h.In.Add(new Say { Text = S("Answer 0", "Answer 1"), Path = $"opt:{k}/{j}", Off = Yes() }); f.Says.Add(h); }
            for (int k = any.Next(3); k > 0; k--) f.More.Add(new Say { Text = "End the meeting", Path = "exit:" + k }); f.Open = S("more");
            for (int k = any.Next(3) * any.Next(20); k > 0; k--) r.In.Add(new Sat { P = M("A " + k), Plays = S("GK", "D (C)", "AM (RLC), ST (C)", "?"), Mood = S("Annoyed", "Pleased", "Unheard of"), Level = any.Next(-1, 9), Standing = S("Influential"), Sort = S("Coach"), Nature = S("Balanced"), Glad = Yes() ? double.NaN : any.Next(-5, 90), Speaks = Yes() });
            r.In = MeetRule.Take(new(), MeetRule.Up(r.In), Yes()); for (int k = any.Next(5); k > 0; k--) r.Past.Add((M("A"), S("Something said"), Yes())); if (Yes()) r.Ended.Add(("Promises", new() { ("Said", S("3 months left")) })); for (int k = any.Next(9); k > 0; k--) r.Wants.Add(M("Demand " + k));
            for (int k = any.Next(24); k > 0; k--) f.Table.Add(new CompRow { Pos = any.Next(24), Team = M("Club " + k), Ours = Yes() }); for (int k = any.Next(9); k > 0; k--) { f.Last.Add(new Game { Opp = M("Club"), Day = S("1/11/2026"), Score = S("1 - 0", "-"), Over = true }); r.Room.Next.Add(new Game { Opp = M("Club"), Day = S("1/12/2026") }); }
            r.Man = new MeetMan { P = M("A 0"), Plays = S("ST (C)"), Mask = any.Next(3) * 4, Age = Yes() ? 20 : double.NaN, Until = Yes() ? (2027, 6, 30) : default, From = Yes() ? (2024, 1, 1) : default, Felt = Yes(), Promised = Yes(), Wage = S("\u00a31K p/w") }; for (int k = any.Next(5); k > 0; k--) { r.Man.Pleased.Add(M("Reason")); r.Man.Worried.Add(M("Reason")); r.Man.Years.Add(new MeetSeason { Year = S("2025/26") }); r.Man.Promises.Add(new MeetPromise { Said = S("A promise") }); r.Squad.Add(new Rival { P = M("A " + k), Mask = 4 }); }
            r.Man.Years = MeetRule.Latest(r.Man.Years); bool still = Yes(); Keyed($"{kind} {i}", r.Window ? MatchGrid.MeetWindow(r, still) : MatchGrid.Meeting(r, i % 8 < 4 ? 2258 : 1680, 856, still));
        }
    }

    // "The only way out, End Chat, is hidden inside Additional Actions" (the runner, 28 Dec 2026)
    [Theory]
    [InlineData(false, true)] [InlineData(false, false)] [InlineData(true, true)]
    public void WhatEndsATalkHasAButtonOfItsOwn(bool agent, bool more)
    {
        var r = new MeetFacts { Kind = agent ? MeetKind.Agent : MeetKind.Player, Man = new MeetMan { P = N("He") } }; var f = r.Day; f.Ready = f.Settled = true; f.MoreName = "Additional Actions"; if (more) f.More.Add(new Say { Text = "Hand over", Path = "more:0" }); f.More.Add(new Say { Text = "End Chat", Path = "exit:0" });
        MeetRule.WayOut(f); Assert.Equal("End Chat", f.Out.Text); Assert.Equal(more ? 1 : 0, f.More.Count); var page = r.Window ? MatchGrid.MeetWindow(r, true) : MatchGrid.Meeting(r, 2258, 856, true);
        var end = All(page).Single(b => b.Do == "say:exit:0"); Assert.Contains("End Chat", Words(end)); var menu = All(page).Where(b => b.Do == "menu:more").ToList(); Assert.Equal(more ? 1 : 0, menu.Count);
        if (more) Assert.True(menu[0].X >= 0 && menu[0].X + menu[0].W < end.X);
        f.Out = null; f.More.Clear(); for (int i = 0; i < 2; i++) f.More.Add(new Say { Text = "Way " + i, Path = "exit:" + i }); MeetRule.WayOut(f); Assert.Null(f.Out); Assert.Equal(2, f.More.Count);      // more than one: the list says which
    }

    // Once it is over (owner 29 Dec 2026, 01:21): one button in the middle, no second one in the corner, and its room is there before it is
    [Theory]
    [InlineData(0, 2258)] [InlineData(0, 1680)] [InlineData(1, 2258)] [InlineData(1, 1680)] [InlineData(2, 1080)] [InlineData(3, 1080)]
    public void OverItIsLeftFromTheMiddle(int of, int w)
    {
        var kind = new[] { MeetKind.Player, MeetKind.Team, MeetKind.Agent, MeetKind.Chat }[of]; foreach (int told in new[] { 0, 1, 14 }) foreach (bool more in new[] { false, true })
        {
            var r = new MeetFacts { Kind = kind, Man = new MeetMan { P = N("He") } }; var f = r.Day; f.Ready = f.Settled = f.Done = true; f.Out = new Say { Text = "End Chat", Path = "exit:0" }; if (more) f.More.Add(new Say { Text = "Hand over", Path = "more:0" });
            if (told > 0) r.Ended.Add(("Notable highlights", Enumerable.Range(0, told).Select(i => ("The conversation appeared to have a negative impact on his morale " + i, "")).ToList())); for (int i = 0; i < told; i++) r.Past.Add((N("He"), "Something was said here", i % 2 == 0));
            Bx Page() => r.Window ? MatchGrid.MeetWindow(r, true) : MatchGrid.Meeting(r, w, 856, true); var page = Page(); f.Done = false; var before = Page(); f.Done = true;
            Assert.DoesNotContain(All(before), b => b.Do == "leave"); var leave = page.Kids.Single(b => b.Do == "leave"); Assert.DoesNotContain(All(page), b => b.Do == "say:exit:0");
            Assert.True(leave.X >= 0 && leave.X + leave.W <= page.W && leave.Y + leave.H <= page.H - 8, $"{kind} {told}");
            foreach (var b in page.Kids.Where(b => b.Key is "outcome" or "more" or "heard" or "around")) Assert.False(b.X < leave.X + leave.W && leave.X < b.X + b.W && b.Y < leave.Y + leave.H && leave.Y < b.Y + b.H, $"{kind} {told} {b.Key}");
        }
    }
    [Fact]
    public void APressConferenceAndAnInterviewAreLeftFromTheMiddle()
    {
        var f = new DayFacts { Ready = true, Settled = true, Done = true }; Assert.Contains("Leave Interview", Words(All(MatchGrid.Speak(f, false, 2258, 883)).Single(b => b.Do == "leave")));
        var r = new RoomFacts(); r.Day.Ready = r.Day.Settled = r.Day.Done = true; Assert.Contains("Leave Press Conference", Words(All(MatchGrid.PressRoom(r, 2258, 856)).Single(b => b.Do == "leave"))); r.Day.Done = false; Assert.DoesNotContain(All(MatchGrid.PressRoom(r, 2258, 856)), b => b.Do == "leave");
        
    }
    // It is there at once (owner 29 Dec 2026, 04:08), and one more press meant for an answer doesn't leave
    [Fact]
    public void APressMeantForAnAnswerDoesNotLeave()
    {
        foreach (float next in new[] { 0.4f, 0.5f, 0.6f }) Assert.False(AwayRule.Meant(true, next - 0.1f, next));      // his own pace, the mouse where it was
        Assert.True(AwayRule.Meant(false, 0.25f, 0.35f));                                                             // it went to the button
        Assert.False(AwayRule.Meant(false, 0.05f, 0.4f));                                                            // nobody is that quick
        Assert.True(AwayRule.Meant(true, 0.6f, 0.75f)); Assert.True(AwayRule.Meant(true, 0.3f, 60));                   // it was over without an answer just before
    }
    // "in at least hal...": a long promise goes on on a second line
    [Fact]
    public void APromiseIsSaidInFull()
    {
        var r = new MeetFacts { Kind = MeetKind.Player, Man = new MeetMan { P = N("He"), Felt = true } }; const string vow = "Play him in his preferred position as an Attacking Midfielder (Centre) in a free role role in at least half of the matches"; r.Man.Promises.Add(new MeetPromise { Said = vow, Days = 200 });
        var t = MatchGrid.Meeting(r, 2258, 856, true).Kids.Single(k => k.Key == "feels"); var said = All(t).Single(b => b.Text != null && b.Text.StartsWith("Play him")); Assert.StartsWith(vow, said.Text); Assert.True(said.Wrap && said.Y + said.H <= t.H && said.H >= ReportPlan.High(2, 13));
    }
}
