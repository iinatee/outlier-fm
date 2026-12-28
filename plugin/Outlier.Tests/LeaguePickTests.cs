using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;
using static Outlier.LeaguePick;

public class LeaguePickTests
{
    private static Entry E(string name, string nation, double rep, int place = 0, string continent = "Europe", bool ours = false, int at = 0) =>
        new() { Name = name, Nation = nation, Rep = rep, Place = place, Continent = continent, Ours = ours, At = at };

    // The owner's save as far as his screenshot tells: the leagues of the drawing
    private static List<Entry> Save(bool rep = true, bool place = true)
    {
        var l = new List<Entry>
        {
            E("Eredivisie", "Netherlands", 7000, 7, ours: true), E("Premier League", "England", 9500, 1), E("Bundesliga", "Germany", 8900, 3), E("2. Bundesliga", "Germany", 6400, 12),
            E("LaLiga", "Spain", 9200, 2), E("LaLiga 2", "Spain", 6300, 13), E("Serie A", "Italy", 8800, 4), E("Serie BKT", "Italy", 6100, 15), E("Ligue 1 McDonald's", "France", 8300, 5),
            E("Ligue 2 BKT", "France", 5900, 17), E("Liga Portugal", "Portugal", 7100, 6), E("Liga Portugal 2", "Portugal", 5000, 25), E("Jupiler Pro League", "Belgium", 6800, 8),
            E("Challenger Pro League", "Belgium", 4800, 28), E("Série A", "Brazil", 7600, 1, "South America"), E("Liga Profesional de Fútbol", "Argentina", 7200, 2, "South America"), E("Liga BetPlay", "Colombia", 5800, 3, "South America"),
        };
        for (int i = 0; i < l.Count; i++) { l[i].At = i; if (!rep) l[i].Rep = double.NaN; if (!place) l[i].Place = 0; }
        Keys(l);
        return l;
    }

    private static Quick Q(List<Entry> l, string text) => Quicks(l).Single(q => q.Text == text);

    [Fact]
    public void Ours_stands_first_then_the_countries_by_their_strongest_league()
    {
        var c = Countries(Save());
        Assert.Equal(new[] { "Netherlands", "England", "Spain", "Germany", "Italy", "France", "Brazil", "Argentina", "Portugal", "Belgium", "Colombia" }, c.Select(x => x.Nation));
        Assert.Equal(new[] { "Bundesliga", "2. Bundesliga" }, c[3].Leagues.Select(e => e.Name));
    }

    [Fact]
    public void The_picks_are_the_drawings()
    {
        var l = Save();
        Assert.Equal(new[] { "My league", "My country", "Europe\u2019s top 5", "Europe\u2019s top 10", "Similar level to mine", "All 17" }, Quicks(l).Select(q => q.Text));
        Assert.Equal(new[] { "Premier League", "LaLiga", "Bundesliga", "Serie A", "Ligue 1 McDonald's" }, Q(l, "Europe\u2019s top 5").Keys);
        Assert.DoesNotContain("Série A", Q(l, "Europe\u2019s top 10").Keys);
        Assert.Equal(10, Q(l, "Europe\u2019s top 10").Keys.Count);
        // the three nearest above and the nearest below, ours among them, whatever their continent
        Assert.Equal(new[] { "Série A", "Liga Profesional de Fútbol", "Liga Portugal", "Eredivisie", "Jupiler Pro League", "2. Bundesliga", "LaLiga 2" }, Q(l, "Similar level to mine").Keys);
    }

    [Fact]
    public void By_FMs_ranking_alone_our_continent_comes_first_and_the_picks_stay_within_it()
    {
        var l = Save(rep: false);
        Assert.Equal(new[] { "Premier League", "LaLiga", "Bundesliga", "Serie A", "Ligue 1 McDonald's" }, Q(l, "Europe\u2019s top 5").Keys);
        Assert.All(Q(l, "Similar level to mine").Keys, k => Assert.DoesNotContain(k, new[] { "Série A", "Liga Profesional de Fútbol", "Liga BetPlay" }));
        Assert.Equal(new[] { "Brazil", "Argentina", "Colombia" }, Countries(l).Select(c => c.Nation).TakeLast(3));
    }

    [Fact]
    public void Without_a_ranking_there_is_no_top_5_and_the_countries_go_by_name()
    {
        var l = Save(rep: false, place: false);
        Assert.False(Ranked(l));
        Assert.Equal(new[] { "My league", "My country", "All 17" }, Quicks(l).Select(q => q.Text));
        Assert.Equal(new[] { "Netherlands", "Argentina", "Belgium" }, Countries(l).Select(c => c.Nation).Take(3));
        Assert.Equal(new[] { "Bundesliga", "2. Bundesliga" }, Countries(l).Single(c => c.Nation == "Germany").Leagues.Select(e => e.Name));
        Assert.DoesNotContain(Quicks(l), q => q.Text.Contains("top"));
    }

    [Fact]
    public void A_figure_that_is_the_same_for_every_league_ranks_none()
    {
        var l = Save(place: false);
        foreach (var e in l) e.Rep = 1;
        Assert.False(Ranked(l));
    }

    [Fact]
    public void Ours_stays_ticked_beside_a_pick_and_does_not_put_its_light_out()
    {
        var l = Save();
        var q = Q(l, "Europe\u2019s top 5");
        var a = After(q, new[] { "Eredivisie", "Liga BetPlay" }, "Eredivisie");
        Assert.Equal(new[] { "Eredivisie", "Premier League", "LaLiga", "Bundesliga", "Serie A", "Ligue 1 McDonald's" }, a);
        Assert.True(Lit(q, a, "Eredivisie"));
        // unticked by hand: it stays out
        var b = After(q, new[] { "Liga BetPlay" }, "Eredivisie");
        Assert.DoesNotContain("Eredivisie", b);
        Assert.True(Lit(q, b, "Eredivisie"));
        Assert.False(Lit(q, a.Append("Liga BetPlay").ToList(), "Eredivisie"));
        // a pick with ours in it needs it
        var mine = Q(l, "My league");
        Assert.True(Lit(mine, new[] { "Eredivisie" }, "Eredivisie"));
        Assert.False(Lit(mine, new[] { "Premier League" }, "Eredivisie"));
        Assert.Equal(new[] { "Eredivisie" }, After(mine, b, "Eredivisie"));
    }

    [Fact]
    public void Never_more_than_twenty_and_ours_is_one_of_them()
    {
        var l = Enumerable.Range(0, 45).Select(i => E("League " + i, "Country " + i / 2, 9000 - 100 * i, i + 1, ours: i == 40, at: i)).ToList();
        Keys(l);
        var q = Quicks(l).Last();
        Assert.Equal("Strongest 20", q.Text);
        Assert.Equal(20, q.Keys.Count);
        Assert.Contains("League 40", q.Keys);
        Assert.Equal(20, After(q, new[] { "League 40" }, "League 40").Count);
        Assert.True(Lit(q, After(q, new[] { "League 40" }, "League 40"), "League 40"));
        // a country: as far as the room goes
        var full = Enumerable.Range(0, 19).Select(i => "League " + i).ToList();
        Assert.Equal(20, Country(l.Where(e => e.Nation == "Country 11").ToList(), full, _ => true).Count);
        full.Add("League 30");
        Assert.Equal(full, Country(l.Where(e => e.Nation == "Country 11").ToList(), full, _ => true));
    }

    [Fact]
    public void A_country_is_ticked_whole_and_unticked_whole()
    {
        var de = Save().Where(e => e.Nation == "Germany").ToList();
        Assert.Equal(new[] { "Eredivisie", "Bundesliga", "2. Bundesliga" }, Country(de, new[] { "Eredivisie", "Bundesliga" }, _ => true));
        Assert.Equal(new[] { "Eredivisie" }, Country(de, new[] { "Eredivisie", "Bundesliga", "2. Bundesliga" }, _ => true));
        // one FM has nothing of can't be ticked, and doesn't keep the country from being unticked
        Assert.Equal(new[] { "Eredivisie" }, Country(de, new[] { "Eredivisie", "Bundesliga" }, k => k != "2. Bundesliga"));
        Assert.Equal("tick", CountryWords(1, false));
        Assert.Equal("untick both", CountryWords(2, true));
        Assert.Equal("tick all 3", CountryWords(3, false));
    }

    [Fact]
    public void Two_leagues_of_one_name_are_told_apart_and_ours_keeps_its_own()
    {
        var l = new List<Entry> { E("Premier League", "Ukraine", 5000), E("Premier League", "England", 9000, ours: true), E("Ligue 1", "France", 8000), E("Ligue 1", "Algeria", 4000), E("Liga", "", 1), E("liga", "", 2) };
        Keys(l);
        Assert.Equal(new[] { "Premier League (Ukraine)", "Premier League", "Ligue 1 (France)", "Ligue 1 (Algeria)", "Liga" }, l.Select(e => e.Key));
        Assert.Equal(l.Count, l.Select(e => e.Key).Distinct().Count());
    }

    [Fact]
    public void The_button_never_cuts_a_name_that_has_a_number_after_it()
    {
        Assert.Equal("None", Closed(new string[0], _ => true));
        Assert.Equal("Eredivisie", Closed(new[] { "Eredivisie" }, _ => false));
        Assert.Equal("Eredivisie +1", Closed(new[] { "Eredivisie", "Bundesliga" }, _ => true));
        Assert.Equal("3 leagues", Closed(new[] { "Liga Profesional de Fútbol", "a", "b" }, s => s.Length < 20));
        Assert.Equal("2 of 20 \u00b7 429 players", Count(2, 429, false));
        Assert.Equal("6 of 20 \u00b7 1 player so far", Count(6, 1, true));
        Assert.Equal("reading A and B\u2026", Reading(new[] { "A", "B" }));
        Assert.Equal("reading A and 4 more leagues\u2026", Reading(new[] { "A", "B", "C", "D", "E" }));
    }

    [Fact]
    public void The_choice_is_written_down_and_read_back()
    {
        string s = Keep(new[] { "Eredivisie", "Premier League", "Ligue 1 (Algeria)" }, "Eredivisie");
        Assert.Equal("(own league); Premier League; Ligue 1 (Algeria)", s);
        Assert.Equal(new[] { "Premier League", "Ligue 1 (Algeria)" }, Kept(s, out bool ours));
        Assert.True(ours);
        Assert.Equal(new[] { "LaLiga" }, Kept("LaLiga", out ours));
        Assert.False(ours);
        Assert.Empty(Kept("", out ours));
        Assert.True(ours);
        Assert.Empty(Kept(null, out ours));
        Assert.Equal(19, Kept("(own league);" + string.Join(";", Enumerable.Range(0, 60)), out _).Count);
    }

    [Fact]
    public void Countries_stay_whole_and_in_order_with_the_columns_as_even_as_can_be()
    {
        // the drawing's: one of one league, one of one, two of two, ...
        var h = new float[] { 67, 67, 96, 96, 96, 96, 96, 96, 67, 67, 67 };
        var at = Share(h, 3);
        Assert.Equal(at.OrderBy(x => x), at);
        Assert.Equal(new[] { 0, 1, 2 }, at.Distinct());
        float Tall(int c) => h.Where((_, i) => at[i] == c).Sum();
        Assert.True(Enumerable.Range(0, 3).Max(Tall) <= 326, string.Join(" ", at));
        Assert.Equal(new[] { 0, 0, 0 }, Share(new float[] { 10, 20, 30 }, 1));
        Assert.Empty(Share(new float[0], 3));
        Assert.Equal(new[] { 0 }, Share(new float[] { 500 }, 3));
    }
}
