using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;

// Tactics during a match: which of FM's words are noise, and who comes on and goes off.
public class MatchTableRuleTests
{
    private static readonly string[] Eleven = { "Bartlett", "Martelo", "Spasojević", "Flôr", "Ortíz", "Capobianco", "Borowicz", "Willems", "Paul", "Renzo", "Amorim" };
    private static string[] With(string on, string off) => Eleven.Select(p => p == off ? on : p).ToArray();

    private static MatchTableRule.Eleven Known(float at = 0f)
    {
        var e = new MatchTableRule.Eleven(); e.Look(Eleven, false, at); e.Look(Eleven, false, at + 0.5f);
        Assert.True(e.Known); return e;
    }

    [Theory]
    [InlineData("Nothing to note at this time", true)]
    [InlineData("-", true)]
    [InlineData("", true)]
    [InlineData(null, true)]
    [InlineData("Carrying an injury", false)]
    [InlineData("Assist, five crosses", false)]
    public void Only_What_Stands_Out_Is_Shown(string s, bool quiet) => Assert.Equal(quiet, MatchTableRule.Quiet(s));

    [Fact]
    public void A_Substitution_Is_Said_By_Name()
    {
        var e = Known(); var w = e.Look(With("Breant", "Borowicz"), true, 9f);
        Assert.NotNull(w); Assert.Equal(new List<string> { "Breant" }, w.Value.On); Assert.Equal(new List<string> { "Borowicz" }, w.Value.Off);
        Assert.Null(e.Look(Eleven, true, 10f));                                         // taken back: something else still waits
    }

    [Fact]
    public void The_Table_May_Change_Before_FM_Says_Something_Waits()
    {
        var e = Known(); Assert.Null(e.Look(With("Breant", "Borowicz"), false, 9f)); Assert.True(e.Settling);
        Assert.Null(e.Look(With("Breant", "Borowicz"), false, 9.2f));
        Assert.Equal("Breant", e.Look(With("Breant", "Borowicz"), true, 9.3f)!.Value.On.Single());
    }

    [Fact]
    public void Confirmed_It_Is_The_Eleven_To_Compare_With()
    {
        var e = Known(); var on = With("Breant", "Borowicz"); e.Look(on, true, 9f);
        e.Look(on, false, 10f); e.Look(on, false, 10.5f); Assert.False(e.Settling);
        Assert.Null(e.Look(on, true, 11f)); Assert.Equal("Borowicz", e.Look(Eleven, true, 12f)!.Value.On.Single());
    }

    [Fact]
    public void Opened_With_Changes_Waiting_Nobody_Is_Named() => Assert.Null(new MatchTableRule.Eleven().Look(With("Breant", "Borowicz"), true, 1f));

    [Fact]
    public void Rows_FM_Is_Still_Filling_Say_Nothing()
    {
        var e = Known(); Assert.Null(e.Look(Eleven.Take(4).ToArray(), true, 9f)); Assert.Null(e.Look(Eleven.Append("Kadú").ToArray(), true, 9f));
        Assert.Null(e.Look(With("Paul", "Borowicz"), true, 9f));                        // two of one name
        Assert.NotNull(e.Look(With("Breant", "Borowicz"), true, 9f));
    }

    [Fact]
    public void Ten_Men_After_A_Red_Card()
    {
        var e = Known(); var ten = Eleven.Where(p => p != "Willems").ToArray(); e.Look(ten, false, 5f); e.Look(ten, false, 5.6f);
        var w = e.Look(ten.Select(p => p == "Paul" ? "Rodić" : p).ToArray(), true, 6f); Assert.Equal("Rodić", w!.Value.On.Single()); Assert.Equal("Paul", w.Value.Off.Single());
    }

    [Theory]
    [InlineData(1, "1 substitution waits")]
    [InlineData(3, "3 substitutions wait")]
    public void Counted_In_Words(int n, string s) => Assert.Equal(s, MatchTableRule.Count(n));
}
