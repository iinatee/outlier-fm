using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;
using static Outlier.DealRule;

public class DealRuleTests
{
    private const double No = double.NaN;

    private static void Is(Line l, string fact, string word, Tone tone)
    {
        Assert.Equal(fact, l.Fact);
        Assert.Equal(word, l.Word);
        Assert.Equal(tone, l.Tone);
        foreach (var v in l.Ticks.Append(l.Dot).Append(l.Lo).Append(l.Hi)) Assert.True(double.IsNaN(v) || v is >= 0 and <= 1);
        if (!double.IsNaN(l.Lo) && !double.IsNaN(l.Hi)) Assert.True(l.Hi > l.Lo);
    }

    // Leoni in Nathan's picture of 0.10.14: £40.5M and £51M with what is added, valued at £41M to £56M
    [Fact]
    public void ThePriceAgainstTheValue()
    {
        Is(Price(40.5e6, 51e6, 41e6, 56e6, "£", false), "£51M with add-ons", "Fair", Tone.Fair);
        Is(Price(40.5e6, 40.5e6, 41e6, 56e6, "£", false), "£40.5M", "Good", Tone.Good);
        Is(Price(30e6, No, 41e6, 56e6, "£", false), "£30M", "Bargain", Tone.Great);
        Is(Price(60e6, No, 41e6, 56e6, "£", false), "£60M", "High", Tone.Weak);
        Is(Price(90e6, No, 41e6, 56e6, "£", false), "£90M", "Too high", Tone.Bad);
        Is(Price(No, No, 41e6, 56e6, "£", false), "No fee yet", "", Tone.None);
        Is(Price(5e6, No, No, No, "£", false), "£5M", "", Tone.None);
        // one figure for the value
        Is(Price(5e6, No, 5e6, 5e6, "£", false), "£5M", "Fair", Tone.Fair);
        // only what comes later: no fee now
        Is(Price(0, 3e6, 2e6, 4e6, "£", false), "£3M with add-ons", "Fair", Tone.Fair);
    }

    [Fact]
    public void ForAPlayerOfOursMoreIsBetter()
    {
        Is(Price(70e6, No, 41e6, 56e6, "£", true), "£70M", "Great", Tone.Great);
        Is(Price(30e6, No, 41e6, 56e6, "£", true), "£30M", "Too low", Tone.Bad);
        Is(Quality(80, new double[] { 60, 50 }, "", "", true), "Data score 80, best of 3", "Key", Tone.Bad);
        Is(Quality(10, new double[] { 60, 50 }, "", "", true), "Data score 10, 3rd of 3", "Surplus", Tone.Great);
        Is(Age(33, "CB", 0, true), "33, past the peak", "Good time", Tone.Good);
    }

    // 0.13 called a score of 88 "Poor", as the second of only two (Nathan's picture of 23 Dec 2026)
    [Fact]
    public void TheScoreItselfCountsFirst()
    {
        Is(Quality(88, new double[] { 94 }, "", "", false), "Data score 88, 2nd of 2", "Good", Tone.Good);
        Is(Quality(88, new double[] { 94, 91, 90 }, "", "", false), "Data score 88, 4th of 4", "Fair", Tone.Fair);
        Is(Quality(12, new double[] { 5 }, "", "", false), "Data score 12, best of 2", "Poor", Tone.Weak);
        Is(Quality(45, new double[] { 36, 47, 66 }, "", "", false), "Data score 45, 3rd of 4", "Fair", Tone.Fair);
        Is(Ability(4.5, new double[] { 5 }, false), "4.5 stars, 2nd of 2", "Good", Tone.Good);
        Is(Ability(1.5, new double[] { 1 }, false), "1.5 stars, best of 2", "Fair", Tone.Fair);
        // 0.14 called a red 12 "Fair", as the second of four; a red figure is poor whatever stands beside it
        Is(Quality(12, new double[] { 20, 8, 5 }, "", "", false), "Data score 12, 2nd of 4", "Poor", Tone.Weak);
        for (double score = 0; score < 30; score++)
            foreach (var ours in new[] { new double[0], new double[] { 1 }, new double[] { 1, 2, 3, 4 }, new double[] { 29.5, 1, 2 } })
            {
                Assert.Contains(Quality(score, ours, "", "", false).Word, new[] { "Poor", "Bad" });
                Assert.NotEqual("Good", Quality(score, ours, "", "", true).Word);
            }
        Is(Ability(1, new double[] { 0.5, 0.5, 0.5 }, false), "1 star, best of 4", "Poor", Tone.Weak);
        Is(Quality(12, new double[] { 20, 8, 5 }, "", "", true), "Data score 12, 2nd of 4", "Spare", Tone.Good);
        Is(Quality(12, new double[] { 9, 8, 5 }, "", "", true), "Data score 12, best of 4", "Fair", Tone.Fair);
        // and a green one never is
        for (double score = 75; score <= 100; score++)
            Assert.DoesNotContain(Quality(score, new double[] { 100, 100, 100, 100, 100 }, "", "", false).Word, new[] { "Poor", "Bad" });
        // the more there are to go by, the more the place says; never more than the score
        for (int n = 1; n < 8; n++)
            Assert.True(Quality(85, Enumerable.Repeat(90.0, n).ToList(), "", "", false).Points >= 0);
    }

    [Fact]
    public void AmongOurs()
    {
        Is(Quality(18, new double[] { 55, 72, 47 }, "Premier League", "centre-backs", false), "Data score 18, 4th of 4", "Bad", Tone.Bad);
        Is(Quality(67, new double[] { 66, 53, 62, No }, "Eredivisie", "full-backs", false), "Data score 67, best of 4", "Great", Tone.Great);
        Is(Quality(No, new double[] { 66 }, "", "", false), "Too few minutes to tell", "", Tone.None);
        Is(Quality(40, new double[0], "", "", false), "Data score 40", "Fair", Tone.Fair);
        Is(Quality(40, new double[] { 30 }, "", "", false), "Data score 40, best of 2", "Fair", Tone.Fair);
        Is(Ability(3, new double[] { 2.5, 3.5, 2 }, false), "3 stars, 2nd of 4", "Good", Tone.Good);
        Is(Ability(1, new double[] { 2.5, 3.5, 2 }, false), "1 star, 4th of 4", "Bad", Tone.Bad);
        Is(Ability(No, new double[] { 2 }, false), "Not scouted enough", "", Tone.None);
        Assert.Equal("72, 55, 47", Quality(18, new double[] { 55, 72, 47 }, "Premier League", "centre-backs", false).Tip[1].Value);
    }

    [Theory]
    [InlineData(26, "CB", 0.5, "26, at the peak until 31", "Good", 4)]
    [InlineData(21, "CB", 1.5, "21, best years from 25", "Great", 5)]
    [InlineData(21, "CB", double.NaN, "21, best years from 25", "Good", 4)]
    [InlineData(30, "CB", 0, "30, at the peak until 31", "Fair", 3)]
    [InlineData(31, "CB", 0, "31, last year at the peak", "Fair", 3)]
    [InlineData(33, "CB", 0, "33, past the peak", "Late", 2)]
    [InlineData(36, "ST", 0, "36, past the peak", "Too late", 1)]
    [InlineData(double.NaN, "ST", 0, "Not known", "", 0)]
    public void Ages(double age, string pos, double room, string fact, string word, int tone) => Is(Age(age, pos, room, false), fact, word, (Tone)tone);

    [Fact]
    public void WagesNow()
    {
        var ours = new double[] { 11e3, 51e3, 19e3 };
        Is(WageNow(95e3, ours, "£", false), "£44K above yours", "High", Tone.Weak);
        Is(WageNow(150e3, ours, "£", false), "£99K above yours", "Too high", Tone.Bad);
        Is(WageNow(51e3, ours, "£", false), "The same as your highest", "Fair", Tone.Fair);
        Is(WageNow(15e3, ours, "£", false), "3rd highest of 4", "Low", Tone.Good);
        Is(WageNow(No, ours, "£", false), "Not known", "", Tone.None);
        Is(WageNow(15e3, new double[0], "£", false), "£15K now", "", Tone.None);
    }

    // Winklaar in his picture: £18.25K on offer, £44.5K the average for a regular starter
    [Fact]
    public void WagesOnOffer()
    {
        var squad = Enumerable.Range(1, 32).Select(i => i * 2000.0).ToList();
        Is(WageOffer(18250, squad, new double[] { 65e3, 13.5e3 }, 44.5e3, "£", "Regular Starter", true), "24th highest of 33", "Very low", Tone.Great);
        Is(WageOffer(44e3, squad, new double[] { 65e3 }, 44.5e3, "£", "", true), "11th highest of 33", "Fair", Tone.Fair);
        Is(WageOffer(80e3, squad, new double[] { 65e3 }, 44.5e3, "£", "", true), "The highest of 33", "Too high", Tone.Bad);
        Is(WageOffer(80e3, squad, new double[] { 65e3 }, No, "£", "", true), "The highest of 33", "Too high", Tone.Bad);
        Is(WageOffer(4e3, squad, new double[] { 65e3 }, No, "£", "", true), "31st highest of 33", "Very low", Tone.Great);
        Is(WageOffer(No, squad, new double[0], No, "£", "", true), "No wage yet", "", Tone.None);
    }

    [Fact]
    public void Lengths()
    {
        int now = 2033 * 12 + 9, jun38 = 2038 * 12 + 5, jun36 = 2036 * 12 + 5;
        Is(Length(now, jun38, jun38, 21, "FB"), "June 2038, as it is now", "No gain", Tone.Fair);
        Is(Length(now, jun36, jun38, 21, "FB"), "2 years more, to 2038", "Great", Tone.Great);
        Is(Length(now, jun38, jun36, 21, "FB"), "2 years less, to 2036", "Shorter", Tone.Weak);
        Is(Length(now, 0, jun38, 26, "CB"), "June 2038, at 30", "Great", Tone.Great);
        Is(Length(now, jun36, jun38, 33, "CB"), "2 years more, to 2038", "Too long", Tone.Bad);
        Is(Length(now, jun36, jun36 + 6, 24, "CB"), "6 months more, to 2036", "Great", Tone.Great);
        Is(Length(now, 0, 0, 24, "CB"), "No length yet", "", Tone.None);
    }

    [Fact]
    public void Costs()
    {
        Is(Cost(5.95e6, 651e3, 79e6, 104e6, "£"), "£6.6M for a £79M player", "Very low", Tone.Great);
        Is(Cost(5.95e6, 0, 5e6, 6e6, "£"), "£6M for a £5M player", "High", Tone.Weak);
        Is(Cost(5.95e6, 0, No, No, "£"), "£6M in all", "", Tone.None);
        Is(Cost(No, 0, 5e6, 6e6, "£"), "No wage yet", "", Tone.None);
    }

    [Fact]
    public void Promises()
    {
        Is(Minutes("Minutes", 0.57, "Regular Starter", false), "57% of the minutes so far", "Fits", Tone.Good);
        Is(Minutes("Next season", 0.57, "Important Player", true), "13% more minutes needed", "Stretch", Tone.Weak);
        Is(Minutes("Next season", 0.9, "Important Player", true), "Enough minutes already", "Fits well", Tone.Great);
        Is(Minutes("Minutes", 0.2, "Star Player", false), "20% of the minutes so far", "Too much", Tone.Bad);
        Is(Minutes("Minutes", 0.57, "Stammspieler", false), "57% of the minutes so far", "", Tone.None);
        var others = new List<(string, double)> { ("Regular Starter", 0.7), ("Squad Player", 0.4), ("Out On Loan", 0.6) };
        Is(Rivals("Regular Starter", "FB", others, 0.57), "1 other regular starter", "Fits", Tone.Good);
        Is(Rivals("Regular Starter", "GK", others, 0.57), "1 other regular starter", "Watch", Tone.Fair);
        Is(Rivals("Important Player", "ST", others.Append(("Star Player", 0.9)).ToList(), 0.57), "2 other regular starters", "Crowded", Tone.Weak);
        Is(Rivals("Regular Starter", "ST", new List<(string, double)>(), 0.57), "No other regular starter", "Fits well", Tone.Great);
        Is(Rivals("Squad Player", "ST", others, 0.3), "2 others promised as much", "Fits", Tone.Good);
    }

    private static Line P(string label, double points, double weight = 1) => new() { Label = label, Points = points, Weight = weight };

    [Fact]
    public void Verdicts()
    {
        Assert.Equal("Fair Deal", Judge(new[] { P("Price", 0, 3), P("Quality", -2, 2), P("Ability", 1, 2), P("Age", 1), P("Wage", -1) }, false, "Price").Word);
        Assert.Equal("Poor Value", Judge(new[] { P("Price", 0, 3), P("Quality", -2, 2), P("Age", 1), P("Wage", -1) }, false, "Price").Word);
        Assert.Equal(5, Judge(new[] { P("Price", 2, 3), P("Quality", 2, 2) }, false, "Price").Steps);
        Assert.Equal("Bad Deal", Judge(new[] { P("Price", -2, 3), P("Quality", -1, 2) }, false, "Price").Word);
        Assert.Equal("Likely", Judge(new[] { P("Minutes", 1, 2), P("Rivals", 1), P("Quality", 2, 2), P("Next season", -1) }, true).Word);
        // without a fee, or with one line only, there is nothing to judge
        Assert.Equal("Not Enough Known", Judge(new[] { P("Price", No, 3), P("Quality", 2, 2), P("Age", 1) }, false, "Price").Word);
        Assert.Equal(0, Judge(new[] { P("Price", 1, 3) }, false, "Price").Steps);
    }

    // on the page a line's fact has about 25 letters of room beside its strip
    [Fact]
    public void FactsAreShort()
    {
        var all = new[]
        {
            Price(140.5e6, 151.5e6, 41e6, 56e6, "£", false), Quality(18, Enumerable.Repeat(50.0, 11).ToList(), "x", "y", false), Ability(3.5, Enumerable.Repeat(4.0, 11).ToList(), false),
            Age(31, "CB", 0, false), WageNow(395e3, new[] { 151e3 }, "£", false), WageOffer(5e3, Enumerable.Repeat(1e4, 40).ToList(), new double[0], No, "£", "", true),
            Length(2033 * 12, 2036 * 12, 2036 * 12 + 11, 22, "CB"), Cost(155.5e6, 0, 179e6, 199e6, "£"), Minutes("Next season", 0.3, "Star Player", true), Rivals("Squad Player", "CB", Enumerable.Repeat(("Squad Player", 0.4), 12).ToList(), 0.3),
        };
        foreach (var l in all) Assert.True(l.Fact.Length <= 27, l.Fact);
    }

    // FM's half stars and its class for each of the five
    [Theory]
    [InlineData(16, 16, 3.0, "FFFNN")]
    [InlineData(17, 17, 3.5, "FFFhN")]
    [InlineData(19, 19, 4.5, "FFFFh")]    // Renzo on 23 Dec 2026: gold in FM's own report beside our silver
    [InlineData(16, 19, 3.75, "FFFPp")]   // sure of three, perhaps four and a half
    [InlineData(15, 16, 2.75, "FFHNN")]
    [InlineData(6, 7, 3.25, "FFFpN")]     // beside the youth team
    public void Stars(int min, int max, double value, string drawn)
    {
        var s = new DealRule.Stars(min, max);
        Assert.True(s.Known);
        Assert.Equal(value, s.Value);
        string tail = min > 10 ? "-youth-false" : "-youth-true";
        for (int i = 0; i < 5; i++)
            Assert.Equal(drawn[i] switch
            {
                'F' => "ability-max-potential-level-fullfilled", 'h' => "ability-half-potential-level-none", 'H' => "ability-half-potential-level-half",
                'P' => "ability-minimum-potential-level-full", 'p' => "ability-minimum-potential-level-half", _ => "ability-minimum-potential-level-none",
            } + tail, s.Class(i));
    }

    // 0.15 had a lime "Good" over a green one
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OneWordHasOneColour(bool selling)
    {
        var seen = new Dictionary<string, Tone>();
        void See(Line l)
        {
            if (l.Word == "") return;
            Assert.True(l.Word.Length <= 11, l.Word);
            if (seen.TryGetValue(l.Word, out var t)) Assert.True(t == l.Tone, $"{l.Label}: {l.Word} is {t} and {l.Tone}"); else seen[l.Word] = l.Tone;
        }
        var ours = new double[] { 20, 45, 60, 80 };
        for (double v = 0; v <= 100; v += 1)
        {
            See(Price(v * 1e6, No, 41e6, 56e6, "£", selling));
            See(Quality(v, ours, "", "", selling)); See(Quality(v, ours.Take(1).ToList(), "", "", selling));
            See(Ability(v / 20, new double[] { 2, 3, 4 }, selling));
            See(WageNow(v * 1e3 + 1, new double[] { 11e3, 20e3, 41e3 }, "£", selling));
            if (v is >= 15 and < 45) foreach (double room in new[] { No, 0, 0.5, 2 }) See(Age(v, "CM", room, selling));
            if (selling) continue;
            See(WageOffer(v * 1e3 + 1, ours, ours, 40e3, "£", "", true)); See(WageOffer(v + 1, ours, ours, No, "£", "", true));
            See(Cost(v * 1e6 + 1, 0, 30e6, 40e6, "£"));
            See(Minutes("Minutes", v / 100, "Regular Starter", false)); See(Minutes("Next season", v / 100, "Squad Player", true));
            for (int age = 17; age < 38; age += 2) { See(Length(24400, 24420, 24401 + (int)v, age, "CB")); See(Length(24400, 0, 24401 + (int)v, age, "CB")); }
            for (int n = 0; n < 5; n++) foreach (var job in new[] { "Star Player", "Squad Player" }) See(Rivals(job, "CB", Enumerable.Repeat(("Star Player", 0.5), n).ToList(), v / 100));
        }
        Assert.True(seen.Count > 8);
    }

    [Fact]
    public void HalfStarsOfOurOwnAreGold()
    {
        var s = DealRule.Stars.Halves(6, 8);
        Assert.False(s.Youth);
        Assert.Equal(3.5, s.Value);
        Assert.Equal(new DealRule.Stars(16, 18).Key, s.Key);
        Assert.False(DealRule.Stars.Halves(0, 0).Known);
        Assert.False(DealRule.Stars.Halves(double.NaN, double.NaN).Known);
    }

    [Fact]
    public void YouthStarsAreNotSetAgainstTheFirstTeams()
    {
        var first = new DealRule.Stars(16, 16); var youth = new DealRule.Stars(8, 8);
        Assert.Equal("3 stars, best of 2", Ability(first, new[] { new DealRule.Stars(14, 14), youth }, false).Fact);
        Assert.True(double.IsNaN(Ability(youth, new[] { first }, false).Points));
        Assert.True(Ability(new DealRule.Stars(7, 7), new[] { first }, false).Fact.Length <= 27);
        Assert.Equal("Not scouted enough", Ability(default(DealRule.Stars), new[] { first }, false).Fact);
        Assert.Equal(1.5, Room(first, new DealRule.Stars(19, 19)));
        Assert.True(double.IsNaN(Room(youth, first)));
    }

    [Theory]
    [InlineData(double.NaN, 4)]
    [InlineData(0, 0)]
    [InlineData(-1, 4)]
    public void NoStars(double min, double max)
    {
        Assert.False(new DealRule.Stars(min, max).Known);
        Assert.True(double.IsNaN(new DealRule.Stars(min, max).Value));
        Assert.False(default(DealRule.Stars).Known);
    }
}
