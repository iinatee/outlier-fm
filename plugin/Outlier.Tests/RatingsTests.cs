using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Outlier.Tests;

[Collection("the scale")]   // one static state, shared with ScaleTests: never at the same time
public class RatingsTests : IDisposable
{
    public RatingsTests() => Dispose();
    public void Dispose() { Ratings.Forget(); Scale.ChooseSet("gradient"); }

    // 230 players like an Eredivisie autumn: most between 6.6 and 7.3
    private static List<(float, float)> League(int n = 230)
    {
        var rnd = new Random(3);
        return Enumerable.Range(0, n).Select(_ => ((float)(6.95 + 0.28 * (rnd.NextDouble() + rnd.NextDouble() + rnd.NextDouble() - 1.5) * 1.6), 900f)).ToList();
    }

    // The owner, 29 Dec 2026 19:04, of 7.20 and 8.30 in one green: "Training ratings need more of a gradient. You'd usually praise someone with 8.00+"
    [Fact]
    public void A_training_rating_has_steps_of_its_own_and_the_last_two_begin_at_8_and_880()
    {
        foreach (var (r, step) in new[] { (5.4f, 0), (6.19f, 0), (6.2f, 1), (6.6f, 2), (6.7f, 2), (6.89f, 2), (6.9f, 3), (7.2f, 3), (7.3f, 4), (7.6f, 4), (7.7f, 5), (7.99f, 5), (8f, 6), (8.3f, 6), (8.79f, 6), (8.8f, 7), (10f, 7) }) Assert.Equal(step, Ratings.TrainingStep(r));
        Assert.Null(Ratings.TrainingStep(0)); Assert.Null(Ratings.TrainingStep(float.NaN)); int? match = Ratings.Step(7.2f);
        Ratings.Read(League()); Assert.Equal(3, Ratings.TrainingStep(7.2f)); Ratings.Forget(); Assert.Equal(match, Ratings.Step(7.2f)); Assert.NotEqual(InkRule.Rgb(InkRule.Kind.Pill, 7.3f), InkRule.Rgb(InkRule.Kind.Pill, 7.3f, true));
        // whatever set is chosen, 8.00 has a colour that 7.99 hasn't, and 8.80 one that is far from both (owner 1 Jan 2027: "Should be a clearer difference between 8.00 and 8.8+")
        foreach (var p in Scale.Presets) { Scale.ChooseSet(p.Key); var t = Scale.Training; Assert.True(Far(t.Plain(5), t.Plain(6)) > 60, p.Key); Assert.True(Far(t.Plain(6), t.Plain(7)) > 100, p.Key); Assert.NotEqual(Ratings.TrainingInk(7.99f), Ratings.TrainingInk(8f)); Assert.NotEqual(Ratings.TrainingInk(8.79f), Ratings.TrainingInk(8.8f)); }
        static double Far(uint a, uint b) { double r = (a >> 16 & 255) - (double)(b >> 16 & 255), g = (a >> 8 & 255) - (double)(b >> 8 & 255), q = (a & 255) - (double)(b & 255); return Math.Sqrt(r * r + g * g + q * q); }
        // limits that were never changed are written out in outlier.cfg: those of 0.54 and 0.55 are today's
        Assert.True(Scale.Training.LoadLimits("620, 650, 680, 710, 740, 770, 800")); Assert.False(Scale.Training.Moved); Assert.Equal(880, Scale.Training.From[7]);
    }

    // The owner 21 Dec 22:59: "coloured the same as their percentile ranking when compared to other players in the league"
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

    // The owner 21 Dec 23:56, on 0.10.12: "Rating colours gone" (grey until the league was read) and "Why is average rating
    // orange. Some of those are decent performances" (matches had FM's bands): every figure has its percentile's step
    [Fact]
    public void A_match_and_an_average_of_one_figure_have_one_step()
    {
        Ratings.Read(League());
        for (int h = 1; h <= 1000; h++) Assert.Equal(Scale.Percentiles.Step(Ratings.Pct(h / 100f).Value), Ratings.Step(h / 100f));
        Assert.Null(Ratings.Step(0f)); Assert.Null(Ratings.Step(float.NaN)); Assert.Null(Ratings.Step(float.NegativeInfinity)); Assert.Null(Ratings.Step(71f));
    }

    [Theory]   // the figures of his screenshots
    [InlineData(6.3f, 0), InlineData(6.7f, 2), InlineData(6.8f, 3), InlineData(6.9f, 4), InlineData(7.0f, 5), InlineData(7.15f, 5), InlineData(7.3f, 6), InlineData(7.84f, 6), InlineData(7.9f, 6), InlineData(8.4f, 7), InlineData(9.6f, 7)]
    public void Ratings_have_a_colour_before_any_league_was_read(float r, int step) { Assert.False(Ratings.Ready); Assert.Equal(step, Ratings.Step(r)); Assert.Null(Ratings.Pct(r)); }

    [Fact]
    public void The_limits_last_until_the_next_read_and_the_next_session()
    {
        Ratings.Read(League());
        string kept = Ratings.Save();
        var steps = Enumerable.Range(1, 1000).Select(h => Ratings.Step(h / 100f)).ToList();
        Ratings.Clear();                                            // another save is being loaded
        Assert.Equal(steps, Enumerable.Range(1, 1000).Select(h => Ratings.Step(h / 100f)));
        Ratings.Forget();
        Assert.NotEqual(kept, Ratings.Save());
        int v = Ratings.Version;
        Assert.True(Ratings.Load(kept + "\r\n")); Assert.True(Ratings.Version > v); Assert.Equal(kept, Ratings.Save());
        Assert.Equal(steps, Enumerable.Range(1, 1000).Select(h => Ratings.Step(h / 100f)));
        foreach (string bad in new[] { null, "", "6.56 6.68", "6.56 6.68 6.77 6.88 7.00 7.20 x", "6.56 6.68 6.77 6.70 7.00 7.20 8.38", "0.10 6.68 6.77 6.88 7.00 7.20 8.38", "6.56 6.68 6.77 6.88 7.00 7.20 83.8" })
            Assert.False(Ratings.Load(bad));
        Assert.Equal(kept, Ratings.Save());                         // a broken file changes nothing
    }

    [Fact]
    public void Early_in_a_season_and_before_it()
    {
        var early = League(60).Select(x => (x.Item1, 180f)).ToList();
        Ratings.Read(early);
        Assert.Equal(90, Ratings.MinMinutes); Assert.Equal(60, Ratings.Players);
        int none = Ratings.Version;
        Ratings.Read(new List<(float, float)>());                   // a read that ranks nobody is news too: there are no percentiles to name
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

    [Theory]   // every column of 27.2.1's table views with "rating" in its name, and form-with-value
    [InlineData("average-rating", true)] [InlineData("averagerating", true)] [InlineData("international-average-rating", true)] [InlineData("average-club-rating", true)] [InlineData("average-rating-for-scope", true)]
    [InlineData("last-five-matches-rating", true)] [InlineData("last-five-club-matches-rating", true)] [InlineData("last-five-national-matches-rating", true)]
    [InlineData("loan-average-rating", true)] [InlineData("int-avg-rating", true)] [InlineData("form-with-value", true)]
    [InlineData("stats-last-match-rating", true)] [InlineData("last-int-match-avg-rating", true)] [InlineData("matchrating", true)] [InlineData("rating", true)] [InlineData("rating-compact", true)]
    [InlineData("training-rating", false)] [InlineData("star-rating", false)] [InlineData("hidden-preferred-job-rating", false)] [InlineData("reprating", false)] [InlineData("prevreprating", false)]
    [InlineData("form", false)] [InlineData("attribute-concentration", false)] [InlineData(null, false)]
    public void Columns_of_ratings(string column, bool yes) => Assert.Equal(yes, Ratings.Column(column));

    [Theory]   // the columns of a player's small form bars
    [InlineData("form", true)] [InlineData("club-form", true)] [InlineData("international-form", true)] [InlineData("form-with-value", true)] [InlineData("club-form-small-bars", true)]
    [InlineData("average-rating", false)] [InlineData("formation", false)] [InlineData(null, false)]
    public void Columns_of_form_bars(string column, bool yes) => Assert.Equal(yes, Ratings.BarColumn(column));

    // the names around the pill in FM's templates (27.2.1), nearest first
    [Theory]
    [InlineData(true, "", "", "TrnRating", "", "ClubStats", "", "CarouselBody")]          // RecruitmentPlayerInfoCarouselWidget
    [InlineData(true, "", "", "Rating", "Border", "NonPhoneLayout")]                      // IndividualTrainingPlayerHeaderSmall_8x1
    [InlineData(true, "data_display-average_rating-default-default", "", "Frame", "Frame", "Frame", "SecondTeam")]   // YouthPerformanceTile_4x4
    [InlineData(true, "data_display-average_rating-default-default", "", "Frame", "Frame", "Frame", "", "")]         // YouthPerformanceTrainingReviewBlock
    [InlineData(false, "data_display-average_rating-default-default", "", "Frame", "Frame", "Frame", "Frame", "")]   // YouthDevelopmentStaffRecommendationsRow
    [InlineData(false, "data_display-average_rating-default-default", "Frame", "", "")]   // YouthPerformanceTeamRow
    [InlineData(false, "TemplateContainer", "Rating")]                                    // AllPlayerStatsRow, TeamFormationSubsRow: one match's
    [InlineData(false, "", "AverageRating", "HasPlayer")]                                 // PlayerMatchRatingCell
    [InlineData(false, "", "TemplateContainer", "", "", "", "OlrFormCard")]
    [InlineData(false, "", "", "OlrAvgRating", "OlrProfileState")]
    [InlineData(false)]
    public void Training_is_told_by_the_names_around_it(bool yes, params string[] around) => Assert.Equal(yes, Ratings.Training(around));
}
