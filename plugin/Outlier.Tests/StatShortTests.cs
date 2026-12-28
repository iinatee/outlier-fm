using Outlier;
using Xunit;

public class StatShortTests
{
    [Theory]
    // FM's General Performance pizza on a team report's Overview (the owner's 0.10.12 shot of FC Groningen)
    [InlineData("Pass Completion Ratio (%)", "Pass %")]
    [InlineData("Shots On Target Ratio (%)", "On Target %")]
    [InlineData("Shots on Target Ratio (%)", "On Target %")]
    [InlineData("Tackles Won Ratio (%)", "Tackles Won %")]
    [InlineData("Shots per Game", "Shots/Game")]
    [InlineData("Goals per Game", "Goals/Game")]
    [InlineData("Expected Goals Against per Game", "xGA/Game")]
    [InlineData("Non Penalty Expected Goals per 90", "NPxG/90")]
    [InlineData("Conceded per Game", "Conceded/Game")]
    [InlineData("Expected Goals per 90", "xG/90")]
    [InlineData("Expected Assists per 90 Minutes", "xA/90")]
    [InlineData("Expected Goals Prevented", "xG Prevented")]
    [InlineData("Headers Won Ratio (%)", "Headers Won %")]
    [InlineData("Pass Completion %", "Pass Completion %")]
    // FM's own short labels, and words with none of the phrases, stay as they are
    [InlineData("Psn W/Gm", "Psn W/Gm")]
    [InlineData("OpPPDA", "OpPPDA")]
    [InlineData("Conc/Gm", "Conc/Gm")]
    [InlineData("Dribbles", "Dribbles")]
    [InlineData("", "")]
    public void FMs_long_stat_names_get_the_short_terms(string name, string shortForm)
    {
        Assert.Equal(shortForm, StatShort.Short(name));
    }

    [Fact]
    public void A_short_form_is_never_longer_and_shortening_twice_changes_nothing()
    {
        foreach (var n in new[] { "Expected Goals Against per Game", "Non Penalty Expected Goals per 90", "Tackles Won Ratio (%)", "Goals per Game" })
        {
            var s = StatShort.Short(n);
            Assert.True(s.Length < n.Length);
            Assert.Equal(s, StatShort.Short(s));
        }
        Assert.Equal("", StatShort.Short(null));
    }
}
