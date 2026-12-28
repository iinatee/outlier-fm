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
        foreach (var (page, most) in new[] { ("meeting-player", 2), ("meeting-team", 3) })
        {
            var wide = Page(page).Kids.Select(k => k.Key).ToHashSet(); var slim = Page(page + "-169", 1680).Kids.Select(k => k.Key).ToHashSet(); Assert.InRange(wide.Except(slim).Count(), 1, most); Assert.Empty(slim.Except(wide));
        }
    }

    [Fact]
    public void NothingIsSaidOfWhatIsNotKnownYet()
    {
        foreach (string kind in new[] { "player", "team", "agent", "chat" }) { var l = Words(Page("meeting-empty-" + kind)); foreach (string s in new[] { "Unknown", "None", "Nothing said yet", "No demands are currently available", "The meeting has ended" }) Assert.DoesNotContain(s, l); }
    }

    [Fact]
    public void AFactFmDoesNotGiveIsLeftOut() { var l = Words(Page("meeting-bare")); foreach (string s in new[] { "Release clause", "Wage", "Morale" }) Assert.DoesNotContain(s, l); }

    // FM asks an agent in its window for short talks (run of 0.48.0): "Player chat" was shown for him, without what he asks for
    [Fact]
    public void WhoSpeaksSaysWhoseWindowItIs()
    {
        Assert.Equal(MeetRule.Who.Player, MeetRule.With(true, false, "Declan Rice", "Declan Rice")); Assert.Equal(MeetRule.Who.Player, MeetRule.With(true, null, "Declan Rice", "Declan Rice"));
        Assert.Equal(MeetRule.Who.Agent, MeetRule.With(true, true, "Jay Smith", "Declan Rice")); Assert.Equal(MeetRule.Who.Agent, MeetRule.With(true, true, "", ""));
        Assert.Equal(MeetRule.Who.Else, MeetRule.With(true, false, "Jay Smith", "Declan Rice")); Assert.Equal(MeetRule.Who.Else, MeetRule.With(false, true, "Jay Smith", "Jay Smith"));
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
}
