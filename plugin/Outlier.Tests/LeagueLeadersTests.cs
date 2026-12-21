using System.Linq;
using Outlier;
using Xunit;

public class LeagueLeadersTests
{
    // values: [measure 0, measure 1, position, minutes]
    private static LeagueLeaders.Player P(string name, float m0, float m1, float mins, string team = "T") =>
        new() { Name = name, Team = team, Values = new[] { m0, m1, 16f, mins } };

    [Fact]
    public void Top_ranks_by_value_and_needs_the_minutes()
    {
        var ps = new[] { P("A", 0.40f, 1, 900), P("B", 0.90f, 1, 200), P("C", 0.55f, 1, 300), P("D", 0.70f, 1, 1200) };
        var top = LeagueLeaders.Top(ps, 0, 3, 300, 3);
        Assert.Equal(new[] { "D", "C", "A" }, top.Select(p => p.Name));   // B: 200 minutes, under the floor
    }

    [Fact]
    public void Top_leaves_out_missing_figures_and_minutes()
    {
        var ps = new[]
        {
            P("A", float.NaN, 1, 900), P("B", float.NegativeInfinity, 1, 900), P("C", 0.2f, 1, float.NaN),
            P("D", 0.1f, 1, 400), null, new LeagueLeaders.Player { Name = "E" },
        };
        var top = LeagueLeaders.Top(ps, 0, 3, 300, 5);
        Assert.Equal(new[] { "D" }, top.Select(p => p.Name));
    }

    [Fact]
    public void Top_ties_go_to_more_minutes_then_name()
    {
        var ps = new[] { P("Zed", 0.5f, 1, 600), P("Amy", 0.5f, 1, 600), P("Bob", 0.5f, 1, 900) };
        var top = LeagueLeaders.Top(ps, 0, 3, 300, 3);
        Assert.Equal(new[] { "Bob", "Amy", "Zed" }, top.Select(p => p.Name));
    }

    [Fact]
    public void Top_keeps_the_callers_record()
    {
        var a = P("A", 0.3f, 2f, 500);
        a.Tag = "mine";
        var top = LeagueLeaders.Top(new[] { a, P("B", 0.9f, 1f, 500) }, 1, 3, 300, 1);
        Assert.Same(a, top[0]);
        Assert.Equal("mine", top[0].Tag);
    }

    [Fact]
    public void Top_with_a_bad_index_gives_none()
    {
        var ps = new[] { P("A", 0.3f, 2f, 500) };
        Assert.Empty(LeagueLeaders.Top(ps, 7, 3, 300, 3));
        Assert.Empty(LeagueLeaders.Top(ps, 0, 9, 300, 3));
    }

    [Fact]
    public void RowsFit_counts_whole_rows_up_to_the_most()
    {
        Assert.Equal(4, LeagueLeaders.RowsFit(148, 58, 22, 5));   // the 21:9 Eredivisie page: about 148 units under the table
        Assert.Equal(5, LeagueLeaders.RowsFit(400, 58, 22, 5));
        Assert.Equal(1, LeagueLeaders.RowsFit(80, 58, 22, 5));
        Assert.Equal(0, LeagueLeaders.RowsFit(70, 58, 22, 5));
        Assert.Equal(0, LeagueLeaders.RowsFit(float.NaN, 58, 22, 5));
        Assert.Equal(2, LeagueLeaders.RowsFit(102, 58, 22, 5));   // exactly two rows
    }

    [Fact]
    public void SameCompetition_needs_the_same_name()
    {
        Assert.True(LeagueLeaders.SameCompetition("Eredivisie", "Eredivisie"));
        Assert.True(LeagueLeaders.SameCompetition(" eredivisie ", "Eredivisie"));
        Assert.True(LeagueLeaders.SameCompetition("Sky Bet  League One", "Sky Bet League One"));
        Assert.False(LeagueLeaders.SameCompetition("Scottish League One", "League One"));
        Assert.False(LeagueLeaders.SameCompetition("Keuken Kampioen Divisie", "Eredivisie"));
        Assert.False(LeagueLeaders.SameCompetition("", ""));
        Assert.False(LeagueLeaders.SameCompetition(null, "Eredivisie"));
    }

    [Fact]
    public void Fit_keeps_the_whole_name_where_it_fits()
    {
        Assert.Equal("Mauricio Reyna", LeagueLeaders.Fit("Mauricio Reyna", 120, 6.6f));
        Assert.Equal("D. Moussiti Oko", LeagueLeaders.Fit("Davel Moussiti Oko", 100, 6.6f));
        Assert.Equal("Renzo", LeagueLeaders.Fit("Renzo", 10, 6.6f));   // one word: kept whole
        Assert.Equal("", LeagueLeaders.Fit(null, 100, 6.6f));
    }

    [Fact]
    public void Rate_has_two_places()
    {
        Assert.Equal("0.47", LeagueLeaders.Rate(0.4666f));
        Assert.Equal("-", LeagueLeaders.Rate(float.NaN));
        Assert.Equal("-", LeagueLeaders.Rate(float.NegativeInfinity));
    }

    [Fact]
    public void The_boards_name_real_measures()
    {
        var keys = new[] { "xG", "Sh", "xA", "KP", "Cr", "Prog", "Drb", "Pas", "Pas%", "Press", "PossW", "Tck", "Int", "Hdr", "Hdr%", "xGP", "Sv%", "CS" };
        foreach (var (_, k) in LeagueLeaders.WithBall.Concat(LeagueLeaders.WithoutBall)) Assert.Contains(k, keys);
        Assert.Equal(5, LeagueLeaders.WithBall.Length);
        Assert.Equal(5, LeagueLeaders.WithoutBall.Length);
    }
}
