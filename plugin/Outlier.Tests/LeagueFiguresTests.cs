using System.Linq;
using Outlier;
using Xunit;

// LeagueFigures: every club's figure for a team measure (from FM's Team Analytics scatters), looked up for a pizza's
// measure. Shots per game below are the 18 Eredivisie clubs' from the 0.7.83 run on the test save (19 Dec): FM's pizza
// called 15.9 the league's best and 11.2 its average; the clubs' best is 25.5 (ours) and their mean 13.05.
public class LeagueFiguresTests
{
    private const string Scope = "Eredivisie, This Season";
    private static readonly float[] Shots =
        { 25.5f, 17.3f, 16.6f, 16.0f, 15.0f, 14.4f, 14.1f, 12.6f, 12.0f, 11.9f, 11.7f, 11.1f, 11.1f, 10.7f, 9.7f, 9.3f, 8.6f, 7.3f };

    public LeagueFiguresTests() => LeagueFigures.Clear();

    [Fact]
    public void FedClubs_GiveTheLeaguesMeanRangeAndOurRank()
    {
        Assert.True(LeagueFigures.Feed(Scope, "Shots per Game", Shots));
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
        LeagueFigures.Feed(Scope, "Shots per Game", Shots);
        Assert.True(LeagueFigures.TryGet(Scope, "Shots per Game", 7.3f, true, out var low));
        Assert.Equal(1, low.Rank);
        Assert.True(LeagueFigures.TryGet(Scope, "Shots per Game", 25.5f, true, out var high));
        Assert.Equal(18, high.Rank);
    }

    [Fact]
    public void TiedClubs_ShareTheirRank()
    {
        LeagueFigures.Feed(Scope, "Shots per Game", Shots);
        // eleven clubs above 11.1; the two on 11.1 are both 12th
        Assert.True(LeagueFigures.TryGet(Scope, "Shots per Game", 11.1f, false, out var f));
        Assert.Equal(12, f.Rank);
        Assert.True(LeagueFigures.TryGet(Scope, "Shots per Game", 11.1f, true, out var g));
        Assert.Equal(6, g.Rank);   // five clubs below 11.1
    }

    [Fact]
    public void NamesAndScopes_MatchWhateverTheirSpacingCaseAndPunctuation()
    {
        LeagueFigures.Feed(Scope, "Shots per Game", Shots);
        Assert.True(LeagueFigures.TryGet("eredivisie  this season", "SHOTS PER GAME", 25.5f, false, out _));
        Assert.True(LeagueFigures.Knows("Eredivisie · This Season", "Shots per game"));
    }

    [Fact]
    public void AnotherCompetitionOrPeriod_GetsNothing()
    {
        LeagueFigures.Feed(Scope, "Shots per Game", Shots);
        Assert.False(LeagueFigures.TryGet("UEFA Champions League, This Season", "Shots per Game", 25.5f, false, out _));
        Assert.False(LeagueFigures.TryGet("Eredivisie, Last 5 Matches", "Shots per Game", 25.5f, false, out _));
        Assert.False(LeagueFigures.TryGet(Scope, "Shots on Target per Game", 25.5f, false, out _));
    }

    [Fact]
    public void AValueNoClubHas_GetsNothing()
    {
        // the figures are from before a match was played (ours has changed since): not used
        LeagueFigures.Feed(Scope, "Shots per Game", Shots);
        Assert.False(LeagueFigures.TryGet(Scope, "Shots per Game", 24.9f, false, out _));
        Assert.True(LeagueFigures.Knows(Scope, "Shots per Game"));
    }

    [Fact]
    public void Values_MatchWithinHalfOfTheLastDigitOutlierPrints()
    {
        LeagueFigures.Feed(Scope, "Shots per Game", Shots);
        Assert.True(LeagueFigures.TryGet(Scope, "Shots per Game", 25.46f, false, out _));
        Assert.False(LeagueFigures.TryGet(Scope, "Shots per Game", 25.43f, false, out _));
        float[] xga = { 0.54f, 0.61f, 0.88f, 1.02f, 1.10f, 1.31f, 1.47f, 1.62f, 2.03f };
        LeagueFigures.Feed(Scope, "Expected Goals Against per Game", xga);
        Assert.True(LeagueFigures.TryGet(Scope, "Expected Goals Against per Game", 0.543f, true, out var f));
        Assert.Equal(1, f.Rank);
        Assert.False(LeagueFigures.TryGet(Scope, "Expected Goals Against per Game", 0.55f, true, out _));
        float[] passes = { 59.3f, 88.1f, 101.4f, 120.6f, 133.2f, 161.0f };
        LeagueFigures.Feed(Scope, "Final Third Passes Against per Game", passes);
        Assert.True(LeagueFigures.TryGet(Scope, "Final Third Passes Against per Game", 160.6f, true, out var g));
        Assert.Equal(6, g.Rank);
    }

    [Fact]
    public void FewerThanFourClubsOrNoName_AreNotKept()
    {
        Assert.False(LeagueFigures.Feed(Scope, "Shots per Game", new[] { 1f, 2f, 3f }));
        Assert.False(LeagueFigures.Feed("", "Shots per Game", Shots));
        Assert.False(LeagueFigures.Feed(Scope, " ", Shots));
        Assert.False(LeagueFigures.Feed(null, null, Shots));
        Assert.Equal(0, LeagueFigures.Count);
        Assert.False(LeagueFigures.TryGet(Scope, "Shots per Game", 2f, false, out _));
    }

    [Fact]
    public void NotANumber_IsLeftOut()
    {
        var withNaN = Shots.Concat(new[] { float.NaN, float.PositiveInfinity }).ToArray();
        Assert.True(LeagueFigures.Feed(Scope, "Shots per Game", withNaN));
        Assert.True(LeagueFigures.TryGet(Scope, "Shots per Game", 25.5f, false, out var f));
        Assert.Equal(18, f.N);
        Assert.Equal(13.05, (double)f.Mean, 3);
        Assert.False(LeagueFigures.TryGet(Scope, "Shots per Game", float.NaN, false, out _));
    }

    [Fact]
    public void Version_MovesOnlyWhenTheFiguresChange()
    {
        int v0 = LeagueFigures.Version;
        Assert.True(LeagueFigures.Feed(Scope, "Shots per Game", Shots));
        Assert.Equal(v0 + 1, LeagueFigures.Version);
        // the same clubs read again, in another order: nothing new
        Assert.False(LeagueFigures.Feed(Scope, "Shots per Game", Shots.Reverse().ToArray()));
        Assert.Equal(v0 + 1, LeagueFigures.Version);
        var after = Shots.ToArray(); after[0] = 24.9f;
        Assert.True(LeagueFigures.Feed(Scope, "Shots per Game", after));
        Assert.Equal(v0 + 2, LeagueFigures.Version);
        LeagueFigures.Clear();
        Assert.Equal(v0 + 3, LeagueFigures.Version);
        LeagueFigures.Clear();
        Assert.Equal(v0 + 3, LeagueFigures.Version);
        Assert.False(LeagueFigures.Knows(Scope, "Shots per Game"));
    }
}
