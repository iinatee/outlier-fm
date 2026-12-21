using System;
using System.Linq;
using Xunit;

namespace Outlier.Tests;

[Collection("figures")]
public class ClubFiguresTests : IDisposable
{
    public ClubFiguresTests() => ClubFigures.Clear();
    public void Dispose() => ClubFigures.Clear();
    private const string S = "Eredivisie, This Season";

    private static void Season(Func<int, int> games, int seed = 3)
    {
        var r = new Random(seed);
        foreach (var m in new[] { "Shots per Game", "Tackles Attempted per Game", "Headers Attempted per Game", "Crosses Attempted per Game" })
            ClubFigures.Feed(S, m, Enumerable.Range(0, 18).Select(i => ("Club " + i, (float)r.Next(40, 160) / games(i))).ToList());
    }

    [Fact]
    public void Games_come_from_the_whole_counts_behind_the_per_game_figures()
    {
        Season(i => i % 3 == 0 ? 6 : 7);
        for (int i = 0; i < 18; i++) Assert.Equal(i % 3 == 0 ? 6 : 7, ClubFigures.Games(S, "Club " + i));
    }

    [Theory]
    [InlineData(1)] [InlineData(17)] [InlineData(34)]
    public void Any_stage_of_the_season(int g)
    {
        Season(_ => g);
        for (int i = 0; i < 18; i++) Assert.Equal(g, ClubFigures.Games(S, "Club " + i));
    }

    [Fact]
    public void Two_measures_or_rounded_figures_say_nothing()
    {
        ClubFigures.Feed(S, "Shots per Game", new[] { ("A", 25.5f) });
        ClubFigures.Feed(S, "Goals per Game", new[] { ("A", 3.5f) });
        Assert.True(float.IsNaN(ClubFigures.Games(S, "A")));
        foreach (var (m, v) in new[] { ("Shots per Game", 13.29f), ("Tackles Attempted per Game", 17.14f), ("Headers Attempted per Game", 21.43f), ("Crosses Attempted per Game", 11.71f) })
            ClubFigures.Feed(S, m, new[] { ("B", v) });
        Assert.True(float.IsNaN(ClubFigures.Games(S, "B")));
    }

    [Fact]
    public void One_odd_figure_among_many_does_not_hide_the_games()
    {
        Season(i => i % 3 == 0 ? 6 : 7);
        foreach (var m in new[] { "Blocks per Game", "Clearances per Game", "Fouls per Game" }) ClubFigures.Feed(S, m, Enumerable.Range(0, 18).Select(i => ("Club " + i, (float)(11 + i) / (i % 3 == 0 ? 6 : 7))).ToList());
        ClubFigures.Feed(S, "Dribbles Per Game", new[] { ("Club 1", 10.217f), ("Club 3", 8.331f) });
        Assert.Equal((7f, 6f), (ClubFigures.Games(S, "Club 1"), ClubFigures.Games(S, "Club 3")));
        Assert.Equal("dribblespergame 2", ClubFigures.Odd);
    }

    [Theory]
    [InlineData("Shots per Game", true)]
    [InlineData("Dribbles Per Game", true)]
    [InlineData("Expected Goals Against per Game", false)]
    [InlineData("Average Defensive Line Height per game (Yards)", false)]
    [InlineData("Tackles Won Ratio (%)", false)]
    public void Only_counts_count(string label, bool yes) => Assert.Equal(yes, ClubFigures.IsCount(label));

    [Fact]
    public void Figures_are_found_by_scope_club_and_measure_and_dropped_together()
    {
        ClubFigures.Feed(S, "Shots Faced per Game", new[] { ("Roda", 7f) });
        Assert.Equal(7f, ClubFigures.Get("eredivisie, this season", "Shots Faced per Game", "RODA"));
        Assert.True(float.IsNaN(ClubFigures.Get("Eredivisie, Last Season", "Shots Faced per Game", "Roda")));
        int v = ClubFigures.Version;
        Assert.False(ClubFigures.Feed(S, "Shots Faced per Game", new[] { ("Roda", 7f) }));
        Assert.Equal(v, ClubFigures.Version);
        ClubFigures.Clear();
        Assert.True(float.IsNaN(ClubFigures.Get(S, "Shots Faced per Game", "Roda")));
    }
}
