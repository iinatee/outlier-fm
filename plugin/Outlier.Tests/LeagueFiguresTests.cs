using System.Linq;
using Outlier;
using Xunit;

// LeagueFigures: every club's figure for a team measure (from FM's Team Analytics scatters, with ours marked), looked
// up for a pizza's measure. Shots per game below are the 18 Eredivisie clubs' from the 0.7.83 run on the test save
// (19 Dec): FM's pizza called 15.9 the league's best and 11.2 its average; the clubs' best is 25.5 (ours) and their
// mean 13.05.
public class LeagueFiguresTests
{
    private const string Scope = "Eredivisie, This Season";
    private static readonly float[] Shots =
        { 25.5f, 17.3f, 16.6f, 16.0f, 15.0f, 14.4f, 14.1f, 12.6f, 12.0f, 11.9f, 11.7f, 11.1f, 11.1f, 10.7f, 9.7f, 9.3f, 8.6f, 7.3f };

    public LeagueFiguresTests() => LeagueFigures.Clear();

    [Fact]
    public void FedClubs_GiveTheLeaguesMeanRangeAndOurRank()
    {
        Assert.True(LeagueFigures.Feed(Scope, "Shots per Game", Shots, 25.5f));
        Assert.True(LeagueFigures.TryGet(Scope, "Shots per Game", 25.5f, false, out var f));
        Assert.Equal(13.05, (double)f.Mean, 3);
        Assert.Equal(7.3f, f.Lo);
        Assert.Equal(25.5f, f.Hi);
        Assert.Equal(1, f.Rank);
        Assert.Equal(18, f.N);
    }

    [Fact]
    public void LowerIsBetter_RanksFromTheLowest()
    {
        LeagueFigures.Feed(Scope, "Shots per Game", Shots, 7.3f);
        Assert.True(LeagueFigures.TryGet(Scope, "Shots per Game", 7.3f, true, out var low));
        Assert.Equal(1, low.Rank);
        LeagueFigures.Feed(Scope, "Shots per Game", Shots, 25.5f);
        Assert.True(LeagueFigures.TryGet(Scope, "Shots per Game", 25.5f, true, out var high));
        Assert.Equal(18, high.Rank);
    }

    [Fact]
    public void TiedClubs_ShareTheirRank()
    {
        LeagueFigures.Feed(Scope, "Shots per Game", Shots, 11.1f);
        // eleven clubs above 11.1; the two on 11.1 are both 12th
        Assert.True(LeagueFigures.TryGet(Scope, "Shots per Game", 11.1f, false, out var f));
        Assert.Equal(12, f.Rank);
        Assert.True(LeagueFigures.TryGet(Scope, "Shots per Game", 11.1f, true, out var g));
        Assert.Equal(6, g.Rank);   // five clubs below 11.1
    }

    [Fact]
    public void RankIsExact_ANearbyBetterClubCounts()
    {
        // review of 0.7.84: the matching tolerance (0.05 here) must not make a club 0.03 better level with ours
        float[] xg = { 2.10f, 1.95f, 1.80f, 1.71f, 1.66f, 1.60f, 1.52f, 1.49f, 1.40f, 1.33f, 1.21f, 1.10f };
        LeagueFigures.Feed(Scope, "Expected Goals per Game", xg, 1.49f);
        Assert.True(LeagueFigures.TryGet(Scope, "Expected Goals per Game", 1.49f, false, out var f));
        Assert.Equal(8, f.Rank);
        float[] conceded = { 0.80f, 0.95f, 1.02f, 1.06f, 1.20f, 1.31f, 1.44f, 1.58f };
        LeagueFigures.Feed(Scope, "Goals Conceded per Game", conceded, 1.06f);
        Assert.True(LeagueFigures.TryGet(Scope, "Goals Conceded per Game", 1.06f, true, out var g));
        Assert.Equal(4, g.Rank);
        float[] passes = { 401.0f, 433.9f, 450.2f, 450.6f, 470.0f, 512.3f };
        LeagueFigures.Feed(Scope, "Passes per Game", passes, 450.2f);
        Assert.True(LeagueFigures.TryGet(Scope, "Passes per Game", 450.2f, false, out var h));
        Assert.Equal(4, h.Rank);
    }

    [Fact]
    public void AValueOnlyAnotherClubHas_GetsNothing()
    {
        // review of 0.7.84: the pizza's value has to be ours as the scatter has it, not any club's
        LeagueFigures.Feed(Scope, "Shots per Game", Shots, 25.5f);
        Assert.False(LeagueFigures.TryGet(Scope, "Shots per Game", 11.9f, false, out _));
        Assert.False(LeagueFigures.TryGet(Scope, "Shots per Game", 11.86f, false, out _));
    }

    [Fact]
    public void NamesAndScopes_MatchWhateverTheirSpacingCaseAndPunctuation()
    {
        LeagueFigures.Feed(Scope, "Shots per Game", Shots, 25.5f);
        Assert.True(LeagueFigures.TryGet("eredivisie  this season", "SHOTS PER GAME", 25.5f, false, out _));
        Assert.True(LeagueFigures.Knows("Eredivisie · This Season", "Shots per game"));
        // a percentage is another measure than the count it is made of
        Assert.False(LeagueFigures.Knows(Scope, "Shots per Game %"));
    }

    [Fact]
    public void FmsRichTextScope_IsTheSameScopeAsItsPlainLine()
    {
        // 0.7.84 run (19 Dec 23:11): Key Findings read its tiles' line with FM's text tags still in it, and matched none of
        // the 35 measures Team Analytics had kept under the plain line
        const string keyFindings = "<color=\"#FFFFFF\"><link=\"0\"><style=\"Norml\">Eredivisie</style></link></color>, This Season";
        LeagueFigures.Feed(Scope, "Shots per Game", Shots, 25.5f);
        Assert.True(LeagueFigures.TryGet(keyFindings, "Shots per Game", 25.5f, false, out var f));
        Assert.Equal(1, f.Rank);
        Assert.Equal(LeagueFigures.Norm(Scope), LeagueFigures.Norm(keyFindings));
        // and the other way round: figures kept under a tagged line are found from the plain one
        LeagueFigures.Clear();
        LeagueFigures.Feed(keyFindings, "<b>Shots per Game</b>", Shots, 25.5f);
        Assert.True(LeagueFigures.Knows(Scope, "Shots per Game"));
        // a tag's own words never join the text: only what FM draws counts
        Assert.False(LeagueFigures.Knows("<style=\"Norml\">This Season</style>", "Shots per Game"));
        Assert.Equal("", LeagueFigures.Norm("<color=\"#FFFFFF\"></color>"));
        // code review: a '<' that opens no tag is text ("a < b > c" keeps b; "x<5" keeps 5)
        Assert.Equal("abc", LeagueFigures.Norm("a < b > c"));
        Assert.Equal("x5", LeagueFigures.Norm("x<5"));
        Assert.Equal("shots", LeagueFigures.Norm("<font=\"Inter SDF\">Shots</font>"));
    }

    [Fact]
    public void AnotherCompetitionOrPeriod_GetsNothing()
    {
        LeagueFigures.Feed(Scope, "Shots per Game", Shots, 25.5f);
        Assert.False(LeagueFigures.TryGet("UEFA Champions League, This Season", "Shots per Game", 25.5f, false, out _));
        Assert.False(LeagueFigures.TryGet("Eredivisie, Last 5 Matches", "Shots per Game", 25.5f, false, out _));
        Assert.False(LeagueFigures.TryGet(Scope, "Shots on Target per Game", 25.5f, false, out _));
    }

    [Fact]
    public void OursChangedSince_GetsNothing()
    {
        // the figures are from before a match was played (ours has changed since): not used
        LeagueFigures.Feed(Scope, "Shots per Game", Shots, 25.5f);
        Assert.False(LeagueFigures.TryGet(Scope, "Shots per Game", 24.9f, false, out _));
        Assert.True(LeagueFigures.Knows(Scope, "Shots per Game"));
    }

    [Fact]
    public void Values_MatchOursWithinHalfOfTheLastDigitOutlierPrints()
    {
        LeagueFigures.Feed(Scope, "Shots per Game", Shots, 25.5f);
        Assert.True(LeagueFigures.TryGet(Scope, "Shots per Game", 25.46f, false, out _));
        Assert.False(LeagueFigures.TryGet(Scope, "Shots per Game", 25.43f, false, out _));
        float[] xga = { 0.54f, 0.61f, 0.88f, 1.02f, 1.10f, 1.31f, 1.47f, 1.62f, 2.03f };
        LeagueFigures.Feed(Scope, "Expected Goals Against per Game", xga, 0.54f);
        Assert.True(LeagueFigures.TryGet(Scope, "Expected Goals Against per Game", 0.543f, true, out var f));
        Assert.Equal(1, f.Rank);
        Assert.False(LeagueFigures.TryGet(Scope, "Expected Goals Against per Game", 0.55f, true, out _));
        float[] passes = { 59.3f, 88.1f, 101.4f, 120.6f, 133.2f, 161.0f };
        LeagueFigures.Feed(Scope, "Final Third Passes Against per Game", passes, 161.0f);
        Assert.True(LeagueFigures.TryGet(Scope, "Final Third Passes Against per Game", 160.6f, true, out var g));
        Assert.Equal(6, g.Rank);
    }

    [Fact]
    public void FewerThanFourClubsNoNameOrNoOwnValue_AreNotKept()
    {
        Assert.False(LeagueFigures.Feed(Scope, "Shots per Game", new[] { 1f, 2f, 3f }, 1f));
        Assert.False(LeagueFigures.Feed("", "Shots per Game", Shots, 25.5f));
        Assert.False(LeagueFigures.Feed(Scope, " ", Shots, 25.5f));
        Assert.False(LeagueFigures.Feed(null, null, Shots, 25.5f));
        Assert.False(LeagueFigures.Feed(Scope, "Shots per Game", Shots, float.NaN));
        Assert.False(LeagueFigures.Feed(Scope, "Shots per Game", Shots, 99f));   // ours is not one of the clubs given
        Assert.Equal(0, LeagueFigures.Count);
        Assert.False(LeagueFigures.TryGet(Scope, "Shots per Game", 2f, false, out _));
    }

    [Fact]
    public void NotANumber_IsLeftOut()
    {
        var withNaN = Shots.Concat(new[] { float.NaN, float.PositiveInfinity }).ToArray();
        Assert.True(LeagueFigures.Feed(Scope, "Shots per Game", withNaN, 25.5f));
        Assert.True(LeagueFigures.TryGet(Scope, "Shots per Game", 25.5f, false, out var f));
        Assert.Equal(18, f.N);
        Assert.Equal(13.05, (double)f.Mean, 3);
        Assert.False(LeagueFigures.TryGet(Scope, "Shots per Game", float.NaN, false, out _));
    }

    [Fact]
    public void Version_MovesOnlyWhenTheFiguresChange()
    {
        int v0 = LeagueFigures.Version;
        Assert.True(LeagueFigures.Feed(Scope, "Shots per Game", Shots, 25.5f));
        Assert.Equal(v0 + 1, LeagueFigures.Version);
        // the same clubs read again, in another order: nothing new
        Assert.False(LeagueFigures.Feed(Scope, "Shots per Game", Shots.Reverse().ToArray(), 25.5f));
        Assert.Equal(v0 + 1, LeagueFigures.Version);
        var after = Shots.ToArray(); after[0] = 24.9f;
        Assert.True(LeagueFigures.Feed(Scope, "Shots per Game", after, 24.9f));
        Assert.Equal(v0 + 2, LeagueFigures.Version);
        // the same values with another club marked ours (another save's team): new
        Assert.True(LeagueFigures.Feed(Scope, "Shots per Game", after, 17.3f));
        Assert.Equal(v0 + 3, LeagueFigures.Version);
        LeagueFigures.Clear();
        Assert.Equal(v0 + 4, LeagueFigures.Version);
        LeagueFigures.Clear();
        Assert.Equal(v0 + 4, LeagueFigures.Version);
        Assert.False(LeagueFigures.Knows(Scope, "Shots per Game"));
    }
}
