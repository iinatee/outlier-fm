using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Outlier.Tests;

[Collection("the scale")]   // one static state, shared with ScaleTests: never at the same time
public class RatingsTests : IDisposable
{
    public RatingsTests() => Dispose();
    public void Dispose() { Ratings.Clear(); Scale.Percentiles.Load(""); }

    // 230 players like an Eredivisie autumn: most between 6.6 and 7.3
    private static List<(float, float)> League(int n = 230)
    {
        var rnd = new Random(3);
        return Enumerable.Range(0, n).Select(_ => ((float)(6.95 + 0.28 * (rnd.NextDouble() + rnd.NextDouble() + rnd.NextDouble() - 1.5) * 1.6), 900f)).ToList();
    }

    // Nathan 21 Dec 22:59: "coloured the same as their percentile ranking when compared to other players in the league"
    [Fact]
    public void A_rating_has_the_colour_of_its_percentile()
    {
        var all = League();
        all.Add((7.94f, 640f));
        Ratings.Read(all);
        Assert.True(Ratings.Ready); Assert.Equal(231, Ratings.Players); Assert.Equal(300, Ratings.MinMinutes);
        Assert.Equal(100, Ratings.Pct(7.94f)); Assert.Equal(0, Ratings.Pct(all.Min(x => x.Item1)));
        foreach (var (r, _) in all)
        {
            int shown = (int)Math.Round(r * 100.0, MidpointRounding.AwayFromZero);
            int below = all.Count(x => (int)Math.Round(x.Item1 * 100.0, MidpointRounding.AwayFromZero) < shown), level = all.Count(x => (int)Math.Round(x.Item1 * 100.0, MidpointRounding.AwayFromZero) == shown);
            Assert.Equal(Scale.Percentile(below, level, all.Count), Ratings.Pct(r));
        }
        // what FM's own bands could not do: the sevens of the league are told apart
        Assert.True(new[] { 6.6f, 6.8f, 7.0f, 7.1f, 7.2f, 7.94f }.Select(r => Scale.Band(Ratings.Pct(r).Value)).Distinct().Count() >= 5);
    }

    [Fact]
    public void The_figure_as_shown_and_the_players_own_have_one_colour()
    {
        Ratings.Read(League());
        foreach (float r in new[] { 7.0833335f, 6.7666664f, 7.124f }) Assert.Equal(Ratings.Pct((float)Math.Round(r, 2)), Ratings.Pct(r));
        Assert.Equal(100, Ratings.Pct(9.9f)); Assert.Equal(0, Ratings.Pct(4.1f));
        Assert.Null(Ratings.Pct(0f)); Assert.Null(Ratings.Pct(float.NaN)); Assert.Null(Ratings.Pct(float.NegativeInfinity)); Assert.Null(Ratings.Pct(71f));
    }

    [Fact]
    public void Early_in_a_season_and_before_it()
    {
        var early = League(60).Select(x => (x.Item1, 180f)).ToList();
        Ratings.Read(early);
        Assert.Equal(90, Ratings.MinMinutes); Assert.Equal(60, Ratings.Players);
        int none = Ratings.Version;
        Ratings.Read(new List<(float, float)>());                   // a read that ranks nobody is news too: pills waiting for it go back to FM's colours
        Assert.True(Ratings.Version > none);
        int v = Ratings.Version;
        Ratings.Read(early.Take(12).ToList());   // too few to rank against
        Assert.False(Ratings.Ready); Assert.Null(Ratings.Pct(7f)); Assert.True(Ratings.Version > v);
        Ratings.Read(new List<(float, float)> { (float.NaN, 900f), (float.NegativeInfinity, 900f), (7f, float.NaN) });
        Assert.False(Ratings.Ready);
    }

    [Theory]
    [InlineData("7.15", 7.15f)] [InlineData("7,15", 7.15f)] [InlineData(" 14 ", 14f)] [InlineData("12-15", 13.5f)] [InlineData("12 \u2013 15", 13.5f)]
    [InlineData("-", float.NaN)] [InlineData("", float.NaN)] [InlineData(null, float.NaN)] [InlineData("Left", float.NaN)] [InlineData("6'0\"", float.NaN)] [InlineData("15-", float.NaN)]
    public void Figures_as_FM_writes_them(string s, float v) => Assert.Equal(v, Ratings.Parse(s));

    [Theory]
    [InlineData("average-rating", true)] [InlineData("international-average-rating", true)] [InlineData("average-club-rating", true)] [InlineData("average-rating-for-scope", true)]
    [InlineData("last-five-matches-rating", true)] [InlineData("last-five-club-matches-rating", true)] [InlineData("last-five-national-matches-rating", true)]
    [InlineData("loan-average-rating", true)] [InlineData("int-avg-rating", true)]
    [InlineData("training-rating", false)] [InlineData("stats-last-match-rating", false)] [InlineData("last-int-match-avg-rating", false)] [InlineData("matchrating", false)]
    [InlineData("star-rating", false)] [InlineData("hidden-preferred-job-rating", false)] [InlineData("reprating", false)] [InlineData("rating-compact", false)] [InlineData("rating", false)]
    [InlineData("attribute-concentration", false)] [InlineData(null, false)]
    public void Columns_of_averages(string column, bool yes) => Assert.Equal(yes, Ratings.Average(column, "PlayerStatsExpandedOverviewTable"));

    [Fact]
    public void Best_elevens_show_averages()
    {
        Assert.True(Ratings.Average("rating", "-/x/AllTimeBestXITableViewSettings")); Assert.True(Ratings.Average("rating", "ClubSeasonAwardsBestXITableViewSettings"));
        Assert.False(Ratings.Average("rating", null));
    }

    // the names around the pill in FM's templates (27.2.1), nearest first
    [Theory]
    [InlineData(true, "", "AverageRating", "HasPlayer")]                                  // PlayerMatchRatingCell
    [InlineData(true, "TemplateContainer", "Rating")]                                     // AllPlayerStatsRow, TeamFormationSubsRow
    [InlineData(true, "", "", "", "", "in-match", "is-in-match", "rating-and-cond")]      // PositionIndicatorDetails
    [InlineData(false, "", "", "", "", "out-of-match", "is-in-match", "rating-and-cond")]
    [InlineData(true, "AvgRating", "Details", "Frame")]                                   // MatchesWatched
    [InlineData(false, "data_display-average_rating-default-default-4", "", "AvgRating", "Frame")]   // SigningOfTheSeasonNewsBlock
    [InlineData(false, "", "", "Frame_AvR")]                                              // the comparison's Overview
    [InlineData(true, "data_display-average_rating-default-default-7", "", "Frame", "Frame", "Frame", "Frame", "", "NotablePerformance")]
    [InlineData(true, "", "TemplateContainer", "", "", "", "OlrFormCard")]
    public void Single_matches_are_told_by_the_names_around_them(bool one, params string[] around) => Assert.Equal(one, Ratings.OneMatch(around));
}
