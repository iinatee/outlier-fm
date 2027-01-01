using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;

// "Team Selection": who has to be replaced, who comes in, and what can be pressed. (That boxes and lines fit: MatchDayPlanTests, which has these pages too.)
public class TeamGapsTests
{
    private static GapMan M(string name, string plays, double best, int status = 0) => new() { P = new Named { Name = name }, Plays = plays, Status = status, Best = DealRule.Stars.Halves(best * 2, best * 2) };
    private static GapMan As(GapMan m, int slot, double stars) { m.As[slot] = DealRule.Stars.Halves(stars * 2, stars * 2); return m; }
    private static IEnumerable<Bx> All(Bx b) => new[] { b }.Concat((b.Kids ?? new()).SelectMany(All));
    private static readonly Dictionary<int, int> Masks = new() { [0] = 1, [5] = 64, [6] = 1024 };

    // In the log of 0.55.0 Team Selection was out of sight for 0.9 s: Outlier's own 240 asks for this box kept it from counting as filled
    [Theory]
    [InlineData(true, 0.1f, false)]
    [InlineData(true, 1.4f, false)]
    [InlineData(true, 1.6f, true)]
    [InlineData(false, 0.1f, true)]
    public void It_reads_ahead_once_the_page_is_there(bool opening, float since, bool starts) => Assert.Equal(starts, TeamGapsPlan.Starts(opening, since));

    [Fact]
    public void OnlyThoseWhoCannotPlayAndEmptyPlacesInTheElevenAreListed()
    {
        var hurt = M("A", "WB (L)", 3, 1); var knock = M("B", "M (C)", 3, 0); knock.Hurt = true;                       // 0: slightly hurt, he can play
        var unsaid = M("C", "ST (C)", 3, GapMan.Unsaid); unsaid.Hurt = true; var named = M("D", "ST (C)", 3, -1); named.Named = true;
        var rows = GapRule.Find(new Dictionary<int, GapMan> { [14] = named, [5] = hurt, [6] = null, [7] = knock, [12] = null, [11] = unsaid }, Masks);
        Assert.Equal(new[] { 5, 6, 11, 14 }, rows.Select(r => r.Slot)); Assert.Equal(new[] { "WB (L)", "M (C)", "S1", "S4" }, rows.Select(r => r.Label));
    }

    [Fact]
    public void TheElevenIsFilledFirstAndNobodyTwice()
    {
        var sub = As(M("Sub", "WB (L)", 4), 5, 4); var outside = As(M("Outside", "D (L)", 3), 5, 2.5); var picked = As(M("Picked", "WB (L)", 5), 5, 5); var gone = As(M("Suspended", "WB (L)", 5, 3), 5, 5);
        var who = new Dictionary<int, GapMan> { [5] = M("Hurt", "WB (L)", 4, 1), [6] = picked, [14] = sub, [15] = M("HurtSub", "D (LC)", 2, 1) }; var rows = GapRule.Find(who, Masks);
        GapRule.Plan(rows, who, who.Values.Concat(new[] { outside, gone }).ToList());
        Assert.Same(sub, rows[0].For); Assert.Equal(14, rows[0].From); Assert.Same(outside, rows[1].For); Assert.Equal(-1, rows[1].From);
    }

    [Fact]
    public void AKeeperOnlyForAKeeperAndASubstituteForTheSamePart()
    {
        var keeper = As(As(M("Keeper", "GK", 5), 5, 5), 0, 2); var striker = As(As(M("Striker", "ST (C)", 4), 0, 1), 5, 1); var back = M("Back", "D (C)", 1);
        var who = new Dictionary<int, GapMan> { [0] = M("K", "GK", 3, 1), [13] = M("B", "D (RC)", 3, 1) }; var rows = GapRule.Find(who, Masks); var men = who.Values.Concat(new[] { keeper, striker, back }).ToList();
        GapRule.Plan(rows, who, men); Assert.Same(keeper, rows[0].For); Assert.Same(back, rows[1].For);
        men.Remove(keeper); men.Remove(back); GapRule.Plan(rows, who, men); Assert.Null(rows[0].For); Assert.Same(striker, rows[1].For);      // nobody like him: the best there is
    }

    [Fact]
    public void StarsBesideTheYouthTeamCountLess()
    {
        var young = M("Young", "WB (L)", 1); young.As[5] = new DealRule.Stars(10, 10); var man = As(M("Man", "WB (L)", 1), 5, 1); var g = new GapPlace { Slot = 5, Mask = 64 };
        Assert.True(young.As[5].Youth); Assert.Same(man, GapRule.Best(g, new[] { young, man }));
    }

    // FM's value for an empty place on the bench is a player without a name, whom it never says anything about (the owner's log of 0.36)
    [Fact]
    public void NobodyIsNeverPicked()
    {
        var blank = As(M("", "", 5), 5, 5); var man = As(M("Man", "WB (L)", 1), 5, 1); Assert.Same(man, GapRule.Best(new GapPlace { Slot = 5, Mask = 64 }, new[] { blank, man }));
        Assert.Null(GapRule.Best(new GapPlace { Slot = 12, Was = M("Sub", "D (C)", 2, 1) }, new[] { blank }));
    }

    [Fact]
    public void WhatCanBePressed()
    {
        var p = MatchDays.Gaps().ToDictionary(q => q.Item1, q => All(TeamGapsPlan.Page(q.Item2, 2258, 945)).ToList());
        string[] Do(string of) => p[of].Where(b => b.Do != null).Select(b => b.Do).ToArray(); bool Says(string of, string s) => p[of].Any(b => b.Text == s);
        Assert.Equal(new[] { "all", "auto:5", "auto:15", "ok" }, Do("opens")); Assert.Equal(new[] { "undo:5", "undo:15", "ok" }, Do("done")); Assert.Equal(new[] { "ok" }, Do("notable")); Assert.True(Says("notable", "Auto-pick needs the player list on Tactics > Team Shape.") && !Says("opens", "Auto-pick needs the player list on Tactics > Team Shape.")); Assert.Empty(Do("busy"));
        Assert.True(Says("done", "Every unavailable player is replaced.") && Says("done", "Picked") && Says("done", "Moved to WB (L)")); Assert.True(Says("failed", "Not changed. Pick on Tactics") && Says("failed", "Best available"));
        Assert.True(Says("opens", "WB/AM (L), from the bench (S4)") && Says("opens", "DM, M (RLC), not on the bench") && Says("opens", "Pulled hamstring, 3 weeks")); Assert.True(Says("long", "No player picked") && Says("long", "Sus") && Says("long", "Away"));
    }

    [Fact]
    public void InstantResultHasItsPlansOnlyWhereThereAreAnyAndFmsListOpensThere()
    {
        var f = MatchDays.Roda(); f.Title = "Are you sure you want to leave this match to your staff?"; var page = MatchCardsPlan.Instant(f, 2258, 945); Assert.DoesNotContain(All(page), b => b.Do == "plan"); float low = page.Kids[1].H;
        f.Plan = "Do not use match plan"; page = MatchCardsPlan.Instant(f, 2258, 945); Assert.Equal(new[] { "plan", "yes", "no" }, All(page).Where(b => b.Do != null).Select(b => b.Do)); Assert.Equal(low + 60, page.Kids[1].H);
        var box = page.Kids[1]; var list = box.Kids.Single(k => k.Kids?.Any(q => q.Do == "plan") == true); var at = MatchCardsPlan.PlanAt(f, 2258, 945);
        Assert.Equal((box.X + 1 + list.X, box.Y + 1 + list.Y, list.W, list.H), at);
    }
}
