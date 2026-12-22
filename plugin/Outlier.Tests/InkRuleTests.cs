using System.Linq;
using Xunit;
using static Outlier.InkRule;

namespace Outlier.Tests;

[Collection("the scale")]
public class InkRuleTests
{
    public InkRuleTests() => Ratings.Forget();

    private const string Pill = "data_display-average_rating-default-default-rating-";

    [Theory]   // FM's classes, 27.2.1 (AverageRatingDataCollection, PlayerFormBarChartDataCollection, AttributesValueCell)
    [InlineData(Pill + "null", (int)Kind.Pill)] [InlineData(Pill + "less-than-6", (int)Kind.Pill)] [InlineData(Pill + "6", (int)Kind.Pill)] [InlineData(Pill + "9", (int)Kind.Pill)]
    [InlineData("form_bar_range_none", (int)Kind.Bar)] [InlineData("form_bar_range_0_to_59", (int)Kind.Bar)] [InlineData("form_bar_range_90_to_100", (int)Kind.Bar)]
    [InlineData("attribute-text-player-left", (int)Kind.Attribute)] [InlineData("attribute-text-player-right", (int)Kind.Attribute)] [InlineData("attribute-text-player-neutral", (int)Kind.Attribute)]
    // others its style setters set
    [InlineData("data_display-graphs-bar_chart-bar", (int)Kind.None)] [InlineData("attribute-colour-excellent", (int)Kind.None)] [InlineData("form-result-win", (int)Kind.None)]
    [InlineData("happiness-very-happy-colour", (int)Kind.None)] [InlineData("d", (int)Kind.None)] [InlineData("", (int)Kind.None)] [InlineData(null, (int)Kind.None)]
    public void Our_classes_among_all_of_FMs(string cls, int kind) => Assert.Equal((Kind)kind, Of(cls));

    [Fact]
    public void An_element_without_a_figure()
    {
        Assert.True(Empty(Kind.Pill, Pill + "null")); Assert.True(Empty(Kind.Bar, "form_bar_range_none"));
        Assert.False(Empty(Kind.Pill, Pill + "6")); Assert.False(Empty(Kind.Bar, "form_bar_range_0_to_59")); Assert.False(Empty(Kind.Attribute, "attribute-text-player-neutral"));
    }

    [Theory]
    [InlineData((int)Kind.Pill, 7.316, 7.32f)] [InlineData((int)Kind.Pill, 6.9, 6.9f)] [InlineData((int)Kind.Pill, 0, float.NaN)] [InlineData((int)Kind.Pill, -1, float.NaN)] [InlineData((int)Kind.Pill, double.NaN, float.NaN)]
    [InlineData((int)Kind.Bar, 68, 6.8f)] [InlineData((int)Kind.Bar, 100, 10f)] [InlineData((int)Kind.Bar, 8, 0.8f)] [InlineData((int)Kind.Bar, 0, float.NaN)] [InlineData((int)Kind.Bar, 710, float.NaN)]
    [InlineData((int)Kind.Attribute, 14, 14f)] [InlineData((int)Kind.Attribute, 0, float.NaN)] [InlineData((int)Kind.Attribute, 255, float.NaN)]
    public void The_figure_behind_a_class(int kind, double v, float figure) => Assert.Equal(figure, Figure((Kind)kind, v));

    [Theory]
    [InlineData((int)Kind.Pill, Pill + "6", 6.9f, true)] [InlineData((int)Kind.Pill, Pill + "7", 6.9f, true)]        // FM may cut or round
    [InlineData((int)Kind.Pill, Pill + "less-than-6", 5.4f, true)] [InlineData((int)Kind.Pill, Pill + "9", 9.8f, true)] [InlineData((int)Kind.Pill, Pill + "9", 10f, true)]
    [InlineData((int)Kind.Pill, Pill + "7", 9.1f, false)] [InlineData((int)Kind.Pill, Pill + "less-than-6", 7.2f, false)] [InlineData((int)Kind.Pill, Pill + "9", 6.8f, false)]
    [InlineData((int)Kind.Bar, "form_bar_range_60_to_70", 6.8f, true)] [InlineData((int)Kind.Bar, "form_bar_range_60_to_70", 7f, true)] [InlineData((int)Kind.Bar, "form_bar_range_90_to_100", 6.8f, false)]
    [InlineData((int)Kind.Bar, "form_bar_range_0_to_59", 5.9f, true)] [InlineData((int)Kind.Bar, "form_bar_range_other", 6.8f, true)]
    [InlineData((int)Kind.Attribute, "attribute-text-player-left", 3f, true)] [InlineData((int)Kind.Pill, Pill + "7", float.NaN, true)]
    public void A_figure_that_cannot_be_the_one_FM_went_by(int kind, string cls, float figure, bool fits) => Assert.Equal(fits, Fits((Kind)kind, cls, figure));

    [Theory]
    [InlineData((int)Kind.Pill, "7.32", 7.32f)] [InlineData((int)Kind.Pill, "6,90", 6.9f)] [InlineData((int)Kind.Pill, "-", float.NaN)] [InlineData((int)Kind.Pill, null, float.NaN)]
    [InlineData((int)Kind.Attribute, "14", 14f)] [InlineData((int)Kind.Attribute, " 9 ", 9f)] [InlineData((int)Kind.Attribute, "12-15", 12f)] [InlineData((int)Kind.Attribute, "-", float.NaN)] [InlineData((int)Kind.Attribute, "0", float.NaN)] [InlineData((int)Kind.Attribute, "", float.NaN)]
    public void The_figure_a_cell_shows(int kind, string text, float figure) => Assert.Equal(figure, Shown((Kind)kind, text));

    [Fact]
    public void Figure_and_text_have_one_colour()
    {
        // a rating as FM's number, as its text, and as a bar: the same colour at every hundredth, and in every league's limits
        for (int h = 1; h <= 1000; h++)
        {
            string text = (h / 100m).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
            uint? rgb = Rgb(Kind.Pill, Figure(Kind.Pill, h / 100.0));
            Assert.NotNull(rgb);
            Assert.Equal(rgb, Rgb(Kind.Pill, Shown(Kind.Pill, text)));
            if (h % 10 == 0) Assert.Equal(rgb, Rgb(Kind.Bar, Figure(Kind.Bar, h / 10.0)));
        }
        foreach (int a in Enumerable.Range(1, 20)) { Assert.Equal(Scale.Attr(a), Rgb(Kind.Attribute, Figure(Kind.Attribute, a))); Assert.Equal(Scale.Attr(a), Rgb(Kind.Attribute, Shown(Kind.Attribute, a.ToString()))); }
        Assert.Null(Rgb(Kind.Pill, float.NaN)); Assert.Null(Rgb(Kind.Attribute, float.NaN));
    }

    [Fact]
    public void A_league_read_leaves_the_colours_on_screen_until_the_next_page()
    {
        var steps = Enumerable.Range(1, 1000).Select(h => Ratings.Step(h / 100f)).ToList();
        int v = Ratings.Version;
        var league = Enumerable.Range(0, 200).Select(i => (6.2f + i * 0.005f, 900f)).ToList();
        string before = Ratings.Save();
        Ratings.Read(league, now: false);
        Assert.True(Ratings.Waiting); Assert.True(Ratings.Ready); Assert.NotNull(Ratings.Pct(6.8f));      // percentiles can be named at once
        Assert.Equal(steps, Enumerable.Range(1, 1000).Select(h => Ratings.Step(h / 100f))); Assert.Equal(v, Ratings.Version);
        Assert.NotEqual(before, Ratings.Save());                                                         // and the next session starts with them
        Assert.True(Ratings.Adopt()); Assert.False(Ratings.Waiting); Assert.True(Ratings.Version > v);
        Assert.NotEqual(steps, Enumerable.Range(1, 1000).Select(h => Ratings.Step(h / 100f)));
        // the same limits again: nothing to repaint
        v = Ratings.Version;
        Ratings.Read(league, now: false);
        Assert.False(Ratings.Adopt()); Assert.Equal(v, Ratings.Version); Assert.False(Ratings.Waiting);
    }
}
