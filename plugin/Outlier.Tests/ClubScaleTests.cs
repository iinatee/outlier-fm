using System;
using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;

// Outlier's own scale: a team graph's figures between the league's worst club (0) and its best (100), all of them or none; and a
// player's figures as percentiles among the players of the position (PeerScaleRule)
public class ClubScaleTests
{
    private static ClubScaleRule.Figure F(string n, double v, bool less = false) => new(n, v, less);

    // eight clubs; club i has i more of everything
    private static ClubScaleRule League(int clubs = 8)
    {
        var t = new ClubScaleRule(clubs);
        for (int i = 0; i < clubs; i++) { t.Add(i, "Goals per Game", 1 + i * 0.25); t.Add(i, "Shots per Game", 8 + i); t.Add(i, "Conceded per Game", 2.5 - i * 0.2); t.Add(i, "Pass Completion Ratio (%)", 70 + i * 2); }
        return t;
    }

    [Fact]
    public void Every_figure_of_a_graph_gets_the_leagues_ends_average_and_place()
    {
        var at = League().Fit(new[] { F("Goals per Game", 2.75), F("Shots per Game", 15), F("Conceded per Game", 1.1, true) }, out string why);
        Assert.Equal("", why); Assert.Equal(3, at.Length);
        Assert.Equal((1.0, 2.75, 1, 8), (at[0].Low, at[0].High, at[0].Rank, at[0].Of));
        Assert.Equal(11.5, at[1].Mean, 6);
        Assert.Equal((1, 1.1), (at[2].Rank, Math.Round(at[2].Low, 6)));      // fewest conceded is first
    }

    [Fact]
    public void One_figure_that_cant_be_placed_leaves_the_whole_graph_as_it_was()
    {
        var t = League();
        Assert.Null(t.Fit(new[] { F("Goals per Game", 2.75), F("Clean Sheets", 4) }, out string why)); Assert.Contains("Clean Sheets", why);
        t.Add(0, "Clean Sheets", 1); t.Add(7, "Clean Sheets", 4);
        Assert.Null(t.Fit(new[] { F("Goals per Game", 2.75), F("Clean Sheets", 4) }, out why)); Assert.Contains("2 of 8", why);
        for (int i = 1; i < 7; i++) if (i != 3) t.Add(i, "Clean Sheets", 2);
        var at = t.Fit(new[] { F("Goals per Game", 2.75), F("Clean Sheets", 4) }, out _); Assert.Equal(7, at[1].Of);      // one club without it is no harm
    }

    [Fact]
    public void Figures_of_another_day_or_competition_match_no_club()
    {
        Assert.Null(League().Fit(new[] { F("Goals per Game", 2.75), F("Shots per Game", 14) }, out string why));      // one club's goals with another's shots
        Assert.Equal("no club has these figures", why);
        Assert.NotNull(League().Fit(new[] { F("Goals per Game", 1.5), F("Shots per Game", 10) }, out _));               // another club's own, for its report
    }

    [Fact]
    public void A_reading_with_too_few_clubs_or_one_clubs_figures_for_two_is_not_used()
    {
        Assert.Equal("", League().Fault());
        var few = new ClubScaleRule(20); for (int i = 0; i < 9; i++) few.Add(i, "Goals per Game", i); Assert.Contains("9 of 20", few.Fault());
        var same = new ClubScaleRule(6); for (int c = 0; c < 6; c++) for (int m = 0; m < 8; m++) same.Add(c, "Figure " + m, c < 2 ? m + 1 : m + c);
        Assert.Contains("the very same", same.Fault());
        var start = new ClubScaleRule(6); for (int c = 0; c < 6; c++) for (int m = 0; m < 8; m++) start.Add(c, "Figure " + m, 0); Assert.Equal("", start.Fault());      // nobody has played yet
    }

    [Fact]
    public void Its_verdict_and_words_come_from_the_same_scale()
    {
        var all = new[] { new ClubScaleRule.Said("Shots", 1f, 0.5f, 1, 20), new ClubScaleRule.Said("Goals", 0.8f, 0.5f, 3, 20), new ClubScaleRule.Said("Crosses", 0.1f, 0.4f, 19, 20), new ClubScaleRule.Said("Tackles", 0.6f, 0.5f, 8, 20) };
        Assert.Equal((1, "Better than average"), ClubScaleRule.Verdict(all));
        Assert.Equal("Better than the league average in 3 of 4 measures. In the league's top three for Shots and Goals. In its bottom three for Crosses.", ClubScaleRule.Summary(all));
        Assert.Equal("Shots: 1st of 20", ClubScaleRule.Points(all)[0]);
    }

    [Fact]
    public void Three_top_places_are_named_and_the_rest_counted()
    {
        string Said(int top) => ClubScaleRule.Summary(Enumerable.Range(0, 16).Select(i => new ClubScaleRule.Said("M" + i, i < 15 ? 0.8f : 0.1f, 0.5f, i < top ? 2 : 9, 20)).ToList());
        Assert.Equal("Better than the league average in 15 of 16 measures. In the league's top three for M0, M1, M2 and 2 more.", Said(5));
        Assert.EndsWith("top three for M0, M1, M2 and M3.", Said(4));
        Assert.EndsWith("top three for M0, M1 and M2.", Said(3));
    }

    [Fact]
    public void A_defenders_attacking_figures_are_known_too()
    {
        Assert.Equal(("xA/90", "Expected Assists per 90"), PeerScaleRule.Ours("op-xA", "Open Play Expected Assists"));      // FM's is a sum, ours a 90
        Assert.Equal(7f, PeerScaleRule.For("Drb/90", "").Get(Man(("Drb", 7f))));
        var cr = PeerScaleRule.For("Cr %", "Cross Completion (%)");
        var man = Man(("Cr", 1f), ("CrA", 4f)); man[ScoreRule.Raws.Length + 1] = 900f; Assert.Equal(25f, cr.Get(man));
        man[ScoreRule.Raws.Length + 1] = 90f; Assert.True(float.IsNaN(cr.Get(man)));      // four crosses say nothing
        Assert.True(PeerScaleRule.For("Pas %", "").League); Assert.True(PeerScaleRule.For("Fls/90", "").League); Assert.False(PeerScaleRule.For("Clr/90", "").League);
    }

    // 0.34's log: a keeper with 11 league games of 17, 6.97 in the league
    [Theory]
    [InlineData(17, 7.01f, 11, 6.97f, 17, 7.01f)]
    [InlineData(17, float.NaN, 11, 6.97f, 17, 6.97f)]
    [InlineData(0, float.NaN, 6, 6.77f, 6, 6.77f)]
    [InlineData(1, 5.7f, float.NaN, float.NaN, 1, 5.7f)]
    [InlineData(float.NaN, float.NaN, 6, 6.8f, 6, 6.8f)]
    public void Appearances_and_rating_are_of_the_same_games_as_the_minutes(float all, float allRating, float league, float leagueRating, float apps, float rating) =>
        Assert.Equal((apps, rating), ScoreRule.InAll(all, allRating, league, leagueRating));

    [Theory]
    [InlineData("19", 19)] [InlineData("3 (8)", 11)] [InlineData("0(5)", 5)] [InlineData("-", float.NaN)] [InlineData(null, float.NaN)]
    public void Appearances_as_text_count_the_substitutes(string s, float n) => Assert.Equal(n, ScoreRule.Games(s));

    [Fact]
    public void A_wheel_on_the_leagues_scale_speaks_for_itself()
    {
        Spoke S(string n, double v, bool league) => new() { Label = n, Whole = n, Value = v, Mean = 5, Low = 0, High = 10, Rank = 2, Of = 18, League = league };
        var ours = new[] { S("Shots", 9, true), S("Goals", 9, true), S("Passes", 9, true) };
        var (head, good, points) = ReportPlan.Told("Roda are performing below average statistically.", "Roda", ours);
        Assert.Equal(("Much better than average", 1, 3), (head, good, points.Count));
        ours[1].League = false;
        Assert.Equal("Below average", ReportPlan.Told("Roda are performing below average statistically.", "Roda", ours).Head, true);      // one without: FM's words for FM's range
    }

    // ---- a player's ------------------------------------------------------------------------------------------------------------------------

    private static float[] Man(params (string Key, float V)[] figs)
    {
        var r = Enumerable.Repeat(float.NaN, ScoreRule.Raws.Length + 2).ToArray();
        foreach (var (k, v) in figs) r[ScoreRule.At(k)] = v;
        return r;
    }

    [Theory]
    [InlineData("ShT/90", "Shots/90 Minutes", "Sh")]
    [InlineData("K Ps/90", "", "KP")]
    [InlineData("OP-xA/90", "", "xA")]
    [InlineData("Saves/90", "", "Sav")]
    public void FMs_figures_are_known_by_name(string s, string name, string key) => Assert.Equal(7f, PeerScaleRule.For(s, name).Get(Man((key, 7f))));

    [Fact]
    public void Figures_made_of_two_of_ours()
    {
        Assert.Equal(40.0, (double)PeerScaleRule.For("Sh Tar %", "").Get(Man(("Sh", 2.5f), ("SoT", 1f))), 3);
        Assert.Equal(50.0, (double)PeerScaleRule.For("Ps A/90", "").Get(Man(("Pas", 40f), ("Pas%", 80f))), 3);
        Assert.Equal(1.5, (double)PeerScaleRule.For("xG Conceded/90", "").Get(Man(("Con", 1.2f), ("xGP", 0.3f))), 3);
    }

    // 0.34 in game: FM's pizza counts the league's games, our figures all competitions, so none was level and nobody was found. Now by FM's own list
    [Fact]
    public void A_pizza_is_known_in_FMs_list_by_its_figures()
    {
        var list = new IReadOnlyList<double>[] { null, new double[0], new[] { 2.865, 87.283, .239 }, new[] { 2.865, 87.283, .4 }, new[] { 2.865, 87.283 } };
        Assert.Equal(3, PeerScaleRule.Same(new[] { (double)2.865f, (double)87.283f, (double).4f }, list));
        Assert.Equal(-1, PeerScaleRule.Same(new[] { 2.9, 87.283, .4 }, list));
        Assert.Equal(-1, PeerScaleRule.Same(new double[0], list));
        // an attacking midfielder of the save of Oct 2033: FM's figures of the league beside ours of all competitions
        var man = Man(("Sh", 2.4f), ("KP", 4.1f), ("Prog", 2.7f), ("npxG", .18f), ("xA", .60f), ("G", .2f), ("Ast", .3f));
        var figs = new[] { ("ShT/90", "", 2.865), ("K Ps/90", "", 4.5), ("Pr Passes/90", "", 3.103), ("np-xG/90", "", .25), ("OP-xA/90", "", .55), ("Gls/90", "", .239) };
        Assert.Equal(-1, PeerScaleRule.Whose(figs, new[] { man }, _ => false));
    }

    [Fact]
    public void Our_figure_stands_under_its_own_name()
    {
        Assert.Equal(("Cln/90", "Clean Sheets per 90"), PeerScaleRule.Ours("Cln", "Clean Sheets"));
        Assert.Equal(("xA/90", "Expected Assists per 90"), PeerScaleRule.Ours("OP-xA/90", ""));
        Assert.Null(PeerScaleRule.Ours("K Ps/90", "")); Assert.Null(PeerScaleRule.Ours("?", "?"));
        Assert.Equal(.6f, PeerScaleRule.For("Cln/90", "Clean Sheets per 90").Get(Man(("CS", .6f)))); Assert.False(PeerScaleRule.For("Cln/90", "").Total);
        Assert.Equal(.6f, PeerScaleRule.For("xA/90", "Expected Assists per 90").Get(Man(("xA", .6f))));
        Assert.Equal(91f, PeerScaleRule.Print("Sav %", .91f)); Assert.Equal(91f, PeerScaleRule.Print("Sav %", 91f)); Assert.Equal(.6f, PeerScaleRule.Print("Cln/90", .6f));
    }

    // Nathan 25 Dec 2026: "If penalties saved % can be calculated, it can be ranked", else "Replace it, don't just remove"
    [Fact]
    public void Penalties_saved_is_ranked_among_keepers_who_faced_some_and_else_another_figure_stands_there()
    {
        var f = PeerScaleRule.For("Pens S %", "Penalties Saved (%)");
        float[] K(float faced, float saved, float xgp) => Man(("PenF", faced), ("PenS", saved), ("xGP", xgp), ("Prog", 1f + xgp), ("Con", 1f));
        Assert.Equal(25f, f.Get(K(4, 1, 0f))); Assert.Equal(0f, f.Get(K(3, 0, 0f)));
        Assert.True(float.IsNaN(f.Get(K(2, 2, 0f)))); Assert.True(float.IsNaN(f.Get(K(0, 0, 0f)))); Assert.True(float.IsNaN(f.Get(Man())));
        var peers = new[] { K(4, 0, -.2f), K(5, 1, -.1f), K(4, 1, 0f), K(6, 2, .1f), K(4, 2, .2f), K(1, 1, .3f), K(0, 0, .4f) };
        Assert.Equal(5, PeerScaleRule.Place(f, peers[4], peers)?.Of);                           // the one with a single penalty saved is not the best
        Assert.True(PeerScaleRule.Place(f, peers[4], peers)?.Pct > PeerScaleRule.Place(f, peers[1], peers)?.Pct);
        Assert.Null(PeerScaleRule.Place(f, peers[5], peers));
        Assert.Null(PeerScaleRule.Place(f, peers[4], peers.Skip(1).ToList()));                  // four such keepers are too few
        var shown = new[] { ("Conc/90", ""), ("Pens S %", ""), ("Sav %", "") };
        Assert.Equal(("xGP/90", .3f), PeerScaleRule.Instead(shown, peers[5], peers) is { } a ? (a.Short, a.Value) : default);
        Assert.Equal("Pr Passes/90", PeerScaleRule.Instead(shown.Append(("xGP/90", "")).ToArray(), peers[5], peers)?.Short);   // never one the pizza has
        Assert.Null(PeerScaleRule.Instead(shown, peers[5], peers.Take(2).ToList()));
    }

    [Fact]
    public void Whose_pizza_it_is()
    {
        var men = new[] { Man(("KP", 3.164f), ("Prog", 6f), ("Ast", 0.3f), ("xA", 0.31f)), Man(("KP", 1f), ("Prog", 6f), ("Ast", 0.1f), ("xA", 0.1f)), null };
        var figs = new[] { ("K Ps/90", "", 3.164), ("Pr Passes/90", "", 6.0), ("Asts/90", "", 0.3), ("OP-xA/90", "", 0.25) };
        Assert.Equal(0, PeerScaleRule.Whose(figs, men, _ => false));
        Assert.Equal(1, PeerScaleRule.Whose(figs, men, i => i == 1));                         // named in FM's sentence
        Assert.Equal(-1, PeerScaleRule.Whose(figs, new[] { men[1], men[1] }, _ => false));     // nobody's for certain
        Assert.Equal(-1, PeerScaleRule.Whose(figs, men, i => i < 2));                          // two are named
    }

    [Fact]
    public void A_players_figure_is_his_percentile_and_none_without_enough_others()
    {
        var peers = Enumerable.Range(0, 11).Select(i => Man(("Fls", i))).ToList(); var f = PeerScaleRule.For("Fls/90", "");
        Assert.Equal((100, 5f, 11), PeerScaleRule.Place(f, peers[0], peers));                  // fewest fouls
        Assert.Equal(50, PeerScaleRule.Place(f, peers[5], peers)?.Pct);
        Assert.Null(PeerScaleRule.Place(f, peers[0], peers.Take(3).ToList()));
        Assert.Null(PeerScaleRule.Place(f, Man(), peers));
    }
}
