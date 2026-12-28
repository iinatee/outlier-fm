using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;

// A press conference as a page (PressRoomPlan.cs). That every box and line has its room is tested with the other pages of a match day (MatchDayPlanTests)
public class PressRoomTests
{
    private static IEnumerable<Bx> All(Bx b) => (b.Kids ?? new()).SelectMany(All).Prepend(b);
    private static Bx Page(string name, float w = 2258) => PressRooms.Pages(w).Single(p => p.Item1 == name).Item2;

    [Fact]
    public void AFirstConferenceHasTheNextMatchesInTheRoomOfTheLast()
    {
        var first = Page("press-room-first"); var before = Page("press-room-before"); Assert.DoesNotContain(first.Kids, k => k.Key == "last"); Assert.Contains(before.Kids, k => k.Key == "last");
        Assert.True(first.Kids.Single(k => k.Key == "next").H > 1.8f * before.Kids.Single(k => k.Key == "next").H);
    }

    [Fact]
    public void WithoutTheRoomTheLeagueAndTheMatchesAreLeftOutAndNothingElse()
    {
        var wide = Page("press-room-before").Kids.Select(k => k.Key).ToHashSet(); var slim = Page("press-room-before-169", 1680).Kids.Select(k => k.Key).ToHashSet();
        Assert.Equal(new[] { "last", "next", "table" }, wide.Except(slim).OrderBy(k => k)); Assert.Empty(slim.Except(wide));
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
        foreach (string key in new[] { "table", "next", "last", "boss", "writers", "answers" }) Assert.Equal(All(a.Kids.Single(k => k.Key == key)).Select(k => (k.Text, k.X, k.Y)), All(b.Kids.Single(k => k.Key == key)).Select(k => (k.Text, k.X, k.Y)));
    }

    [Fact]
    public void NothingIsSaidOfWhatIsNotKnownYet()
    {
        var none = All(Page("press-room-empty")).Where(b => b.Text != null).Select(b => b.Text).ToList(); foreach (string s in new[] { "No matches scheduled", "No table in this competition", "No questions answered yet", "Loading" }) Assert.DoesNotContain(s, none);
        var nation = All(Page("press-room-nation")).Where(b => b.Text != null).Select(b => b.Text).ToList(); foreach (string s in new[] { "No matches scheduled", "No table in this competition", "No questions answered yet" }) Assert.Contains(s, nation);
    }

    [Fact]
    public void TheOneWhoAsksIsLit() => Assert.Single(Page("press-room-before").Kids.Single(k => k.Key == "writers").Kids, k => k.FillA == 1 && k.Fill == Olr.Picked);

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

    [Fact]
    public void WhatIsNotKnownOfYouIsADash()
    {
        Assert.Equal(6, RoomFacts.Record("", "", double.NaN, double.NaN, "", "").Count(r => r.Item2 == "-")); Assert.Contains(("Club manager jobs", "0"), RoomFacts.Record("Local", "", 0, 0, "1 day", "0 days"));
        Assert.Equal("21 years old (8/11/2004)", RoomFacts.Age(21, "8/11/2004")); Assert.Equal("", RoomFacts.Age(double.NaN, ""));
    }
}
