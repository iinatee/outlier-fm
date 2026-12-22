using System;
using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;
using static Outlier.ManagerPlan;

public class ManagerPlanTests
{
    internal static Facts Arteta()
    {
        var f = new Facts { Settled = true, AllIn = true, Today = (2033, 10, 6), Born = (1982, 3, 26) };
        foreach (var (p, s) in new[] { ("FullContract.MainTeam.Name", "Arsenal"), ("FullContract.Wage.DisplayValue", "£350K p/w"), ("Personality", "Professional"), ("PreferredFormationString", "4-2-3-1 DM AM Wide"),
            ("PreferredOutOfPossessionFormationString", "4-4-2 2DM"), ("LanguagesSpokenText", "Spanish, English") }) f.T[p] = s;
        foreach (var (p, v) in new[] { ("FullContract.Wage", 350000d), ("TotalTransferFeesIn", 2.4e9), ("TotalTransferFeesOut", 1.1e9), ("CurrentClubTotalGamesPlayed", 701), ("CurrentClubTotalGamesWon", 436), ("CurrentClubTotalGamesDrawn", 134),
            ("CurrentClubTotalGamesLost", 131), ("CurrentClubTotalGoalsFor", 1444), ("CurrentClubTotalGoalsAgainst", 659), ("HighestWorldRanking", 11), ("NumberOfPlayersBought", 64) }) f.N[p] = v;
        f.Coaching.Add(new Attr { Name = "Attacking", Value = 15 }); f.Mental.Add(new Attr { Name = "Motivating", Value = 20, Key = true });
        return f;
    }

    private static string Cell(List<Bit> c, string what) => c.Where(b => b.Kind is K.Figures or K.Rows).SelectMany(b => b.Rows).First(r => r[0] == what)[1];

    [Fact]
    public void What_was_paid_and_received_stand_the_right_way_round()
    {
        var c = Columns(Arteta())[2];
        Assert.Equal("£2.4BN", Cell(c, "Spent"));   // FM's "Total Bought Transfer Value" is TotalTransferFeesIn
        Assert.Equal("£1.1BN", Cell(c, "Received"));
        Assert.Equal("11th", Cell(c, "In the world"));
        Assert.Equal("64", Cell(c, "Bought"));
        Assert.NotEqual("", Cell(c, "Net spend"));  // FM gave no record fee, and all is in: the totals speak
    }

    [Fact]
    public void A_figure_still_on_its_way_is_blank_not_a_dash()
    {
        var f = Arteta(); f.AllIn = false;
        Assert.Equal("", Cell(Columns(f)[2], "Record sale"));
    }

    [Fact]
    public void Each_page_has_four_columns_over_the_whole_grid()
    {
        foreach (bool own in new[] { false, true })
        {
            var f = Arteta(); f.Own = own;
            Assert.Equal(4, Columns(f).Length);
            Assert.Equal(27, Cells(own).Sum());
            Assert.All(Columns(f), c => Assert.Equal(K.Head, c[0].Kind));
        }
        Assert.Equal(4, Columns(new Facts()).Length);              // nothing in yet
        Assert.Equal(4, Columns(new Facts { Own = true }).Length);
    }

    [Fact]
    public void A_column_is_the_same_until_what_it_shows_changes()
    {
        var f = Arteta();
        var a = Columns(f).Select(Sign).ToArray();
        Assert.Equal(a, Columns(f).Select(Sign).ToArray());
        f.N["HighestWorldRanking"] = 9;
        var b = Columns(f).Select(Sign).ToArray();
        Assert.Equal(new[] { true, true, false, true }, a.Zip(b, (x, y) => x == y));
    }

    [Fact]
    public void The_record_is_worked_out_from_the_games()
    {
        var r = RecordOf(Arteta(), false);
        Assert.Equal(("701", "436", "134", "131", "62%", "2.06", "0.94"), (r.Games, r.Win, r.Draw, r.Loss, r.Rate, r.For, r.Against));
        var none = RecordOf(new Facts { Settled = true }, true);
        Assert.Equal(("-", "-", "-"), (none.Games, none.Rate, none.For));
    }

    [Theory]
    [InlineData(5023, "Manager since 2020, 13 yrs 9 mths")]
    [InlineData(0, "Manager since 2033, 0 days")]
    [InlineData(1, "Manager since 2033, 1 day")]
    [InlineData(40, "Manager since 2033, 1 mth")]
    [InlineData(double.NaN, "Manager")]
    [InlineData(-1, "Manager")]
    public void The_time_in_charge_is_counted_back_from_today(double days, string s) => Assert.Equal(s, Since("", days, (2033, 10, 6)));

    [Fact]
    public void Without_a_date_the_job_alone_is_named() => Assert.Equal("Caretaker", Since("Caretaker", 50, default));

    [Theory]
    [InlineData("2032 Premier League winners", "Premier League winners", 2032)]
    [InlineData("2031/32 Premier League winners", "Premier League winners", 2032)]
    [InlineData("1999/00 Premier League winners", "Premier League winners", 2000)]
    [InlineData("Premier League winners (2032)", "Premier League winners", 2032)]
    [InlineData("First trophy as a manager", "First trophy as a manager", 0)]
    [InlineData("2032", "2032", 0)]
    [InlineData("", "", 0)]
    public void An_honours_year_is_taken_from_its_words(string s, string text, int year)
    {
        Assert.Equal(text, Undated(s, out int y));
        Assert.Equal(year, y);
    }

    [Fact]
    public void Honours_are_grouped_newest_first_without_transfers()
    {
        var g = Grouped(new[]
        {
            new Feat { Text = "2030 Premier League winners" }, new Feat { Text = "2032 Premier League winners" }, new Feat { Text = "Manager of the Year", Year = 2033, Category = 1 },
            new Feat { Text = "Joined Arsenal", Year = 2033, Category = Transfers }, new Feat { Text = "" },
        });
        Assert.Equal(new[] { (2033, "Manager of the Year", 1), (2032, "Premier League winners", 2) }, g);
    }

    [Theory]
    [InlineData("4-2-3-1 DM AM Wide")]
    [InlineData("4-4-2 2DM")]
    [InlineData("5-2-1-2 WB AM")]
    [InlineData("4-3-3 DM Wide")]
    [InlineData("3-4-3")]
    [InlineData("4-1-2-1-2 DM AM Narrow")]
    [InlineData("4 - 4 - 2")]
    [InlineData("3-4-2-1 WB")]
    public void Ten_stand_on_the_pitch_apart_from_each_other(string name)
    {
        var p = Pitch(name);
        Assert.Equal(10, p.Count);
        Assert.All(p, a => { Assert.InRange(a.X, .12f, .93f); Assert.InRange(a.Y, .05f, .95f); });
        // on a pitch 245 x 222 no two dots (13 across) touch
        for (int i = 0; i < 10; i++) for (int k = i + 1; k < 10; k++)
            Assert.True(Math.Sqrt(Math.Pow((p[i].X - p[k].X) * 245, 2) + Math.Pow((p[i].Y - p[k].Y) * 222, 2)) > 15, $"{name}: {p[i]} {p[k]}");
    }

    [Theory]
    [InlineData("Custom")]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("4-4-3")]
    [InlineData("2033-34")]
    public void No_men_are_drawn_for_a_name_without_a_shape(string name) => Assert.Empty(Pitch(name));

    [Theory]
    [InlineData(350000, 350000, 1)]
    [InlineData(18200000, 350000, 1)]      // kept a year, shown a week
    [InlineData(350000, 402500, 1.15)]     // shown in another currency
    [InlineData(0, 100, 1)]
    [InlineData(double.NaN, 100, 1)]
    public void The_rate_is_not_mistaken_for_the_wages_period(double number, double shown, double rate) => Assert.Equal(rate, Rate(number, shown), 2);

    [Fact]
    public void A_sum_FM_writes_itself_is_shown_as_it_is()
    {
        var f = Arteta(); f.T["HighestFeeSpent"] = "£142M";
        Assert.Equal("£142M", Cash(f, "HighestFeeSpent"));
        f.T["HighestFeeSpent"] = "None";
        Assert.Equal("", Cash(f, "HighestFeeSpent"));
    }

    [Theory]
    [InlineData(0, 0, "No plans for the future")]
    [InlineData(1, 2, "1 short-term, 2 long-term")]
    [InlineData(0, 2, "2 long-term")]
    public void Plans_are_counted(double soon, double later, string s) => Assert.Equal(s, Plans(soon, later));

    [Fact]
    public void Only_the_roles_that_suit_best_are_shown()
    {
        var r = Best(new List<Attr> { new() { Name = "Coach", Value = 8 }, new() { Name = "Manager", Value = 19 }, new() { Name = "Manager", Value = 19 }, new() { Name = "Physio", Value = 0 }, new() { Name = "Scout", Value = 3 }, new() { Name = "Analyst", Value = 2 } }, 3);
        Assert.Equal(new[] { "Manager", "Coach", "Scout" }, r.Select(x => x.Name));
        Assert.Equal(1f, Ring(100)); Assert.Equal(.95f, Ring(19)); Assert.Equal(0f, Ring(double.NaN));
    }

    [Theory]
    [InlineData("Continental Pro Licence", 7)]
    [InlineData("Continental A Licence", 6)]
    [InlineData("National C Licence", 1)]
    [InlineData("National A Licence", 3)]
    [InlineData("No coaching qualifications", -1)]
    [InlineData("", -1)]
    public void The_ladder_follows_the_badges_name(string badge, int level) => Assert.Equal(level, Ladder(badge));

    [Theory]
    [InlineData("English (Fluent), Dutch (Fluent)", "English (Fluent), Dutch (Fluent)")]
    [InlineData("Spanish (Fluent), English (Fluent), French (Good), Catalan", "Spanish, English, French, Catalan")]
    public void Many_languages_go_without_how_well_each_is_spoken(string s, string shown) => Assert.Equal(shown, Languages(s, 52));

    [Theory]
    [InlineData("Arsenal", "Arsenal")]
    [InlineData("\u0001QUJD\u0002Arsenal\u0001", "Arsenal")]
    [InlineData("\u0001QUJD\u0002Arsenal\u0001 legend \u0001WFla\u0002Mikel Arteta\u0001 was born in 1982.", "Arsenal legend Mikel Arteta was born in 1982.")]
    [InlineData("Beat \u0001QUJD\u0002AZ\u0001 5-0,  a <b>record</b>", "Beat AZ 5-0, a record")]
    [InlineData("Ends in \u0001QUJD\u0002AZ", "Ends in AZ")]
    [InlineData("A mark\u0001 alone and \u0001QUJD\u0002AZ\u0001", "A mark alone and AZ")]
    [InlineData("", "")]
    public void A_text_keeps_all_its_words_whatever_links_are_in_it(string fm, string shown) => Assert.Equal(shown, Prose(fm));

    [Theory]
    [InlineData("2650 days", "7 yrs 3 mths")]
    [InlineData("2,650 days", "7 yrs 3 mths")]
    [InlineData("5 years, 20 days", "5 years, 20 days")]
    public void A_spell_in_days_is_given_in_years(string fm, string shown) => Assert.Equal(shown, Days(fm));

    private static Facts Games(double current, double total, double clubs)
    {
        var f = new Facts { Settled = true };
        f.N["CurrentClubTotalGamesPlayed"] = current; f.N["CurrentClubTotalGamesWon"] = current; f.N["CurrentClubTotalGoalsFor"] = current * 2; f.N["CurrentClubTotalGoalsAgainst"] = current;
        f.N["TotalGamesPlayed"] = total; f.N["TotalGamesWon"] = total; f.N["TotalGoalsFor"] = total * 3; f.N["TotalGoalsAgainst"] = total;
        f.N["NumberOfClubsManaged"] = clubs;
        return f;
    }

    [Fact]
    public void One_club_all_career_long_has_the_careers_games() => Assert.Equal(("400", "3.00"), (RecordOf(Games(22, 400, 1), false).Games, RecordOf(Games(22, 400, 1), false).For));

    [Fact]
    public void With_more_clubs_the_careers_games_are_not_this_clubs() => Assert.Equal("22", RecordOf(Games(22, 400, 2), false).Games);

    [Fact]
    public void Sums_given_as_texts_are_worked_with_too()
    {
        var f = new Facts { Settled = true, AllIn = true };   // Nathan's own in 0.10.20
        f.T["TotalTransferFeesIn"] = "\u00a3614M"; f.T["TotalTransferFeesOut"] = "\u00a3650M"; f.N["NumberOfPlayersBought"] = 126; f.T["FullContract.Wage.DisplayValue"] = "\u00a38.5K p/w";
        var row = Columns(f)[2].Where(b => b.Kind == K.Figures).ElementAt(1).Rows;
        Assert.Equal(("Average fee paid", "\u00a34.87M", "Net profit", "\u00a336M"), (row[0][0], row[0][1], row[1][0], row[1][1]));
        f.T["HighestFeeSpent"] = "\u00a342M"; f.T["HighestFeeReceived"] = "\u00a370M";
        row = Columns(f)[2].Where(b => b.Kind == K.Figures).ElementAt(1).Rows;
        Assert.Equal(("Record signing", "\u00a342M"), (row[0][0], row[0][1]));
    }

    private static List<Pick> Eleven(string season, string who) => new[] { 1, 4, 8, 16, 32, 128, 256, 512, 2048, 4096, 16384 }
        .Select((spot, i) => new Pick { Key = who + i, Name = who + i, Season = season, Spot = spot, Rating = 7, Games = 30, Goals = 1 }).ToList();

    [Fact]
    public void The_clubs_own_best_eleven_is_theirs_where_they_had_it_all_along()
    {
        var picks = Eleven("", "ever").Concat(Eleven("2031/32", "one")).ToList();
        var whole = Chosen(picks, true, 2026);
        Assert.Equal((11, "since 2026", true), (whole.Men.Count, whole.Led.Single(), whole.Men.All(m => m.Name.StartsWith("ever"))));
        var part = Chosen(picks, false, 2026);
        Assert.Equal((11, "2031/32", true), (part.Men.Count, part.Led.Single(), part.Men.All(m => m.Name.StartsWith("one"))));
        Assert.Empty(Chosen(Eleven("", "ever"), false, 2026).Men);   // others managed the club too: not theirs
        Assert.True(Began((2019, 12, 19), (2026, 7, 6)) && Began((2026, 7, 6), (2026, 7, 6)) && !Began((2028, 7, 1), (2026, 7, 6)));
    }

    [Theory]
    [InlineData("19-", 2019, 0, "2019 on")]
    [InlineData("16-19", 2016, 2019, "2016-19")]
    [InlineData("05-05", 2005, 2005, "2005")]
    [InlineData("99-02", 0, 0, "99-02")]
    public void A_jobs_years(string fm, int from, int to, string shown) => Assert.Equal(shown, Years(fm, from, to));

    [Fact]
    public void Without_a_record_fee_the_totals_say_something()
    {
        var f = new Facts { Settled = true, AllIn = true };
        f.N["TotalTransferFeesIn"] = 200e6; f.N["TotalTransferFeesOut"] = 500e6; f.N["NumberOfPlayersBought"] = 20;
        var row = Columns(f)[2].Where(b => b.Kind == K.Figures).ElementAt(1).Rows;
        Assert.Equal(("Average fee paid", "Net profit"), (row[0][0], row[1][0]));
        Assert.Contains("10M", row[0][1]); Assert.Contains("300M", row[1][1]);
    }

    private static readonly int[] FourFourTwo = { 1, 4, 8, 16 | Spots.LeftOf, 16 | Spots.RightOf, 256, 512, 1024 | Spots.LeftOf, 1024 | Spots.RightOf, 32768, 65536 };
    private static List<Pick> SeasonOf(string season, Func<int, string> who, double rating = 7, double games = 30) =>
        FourFourTwo.Select((spot, i) => new Pick { Season = season, Spot = spot, Key = who(i), Name = who(i), Rating = rating, Games = games, Goals = i == 9 ? 10 : 0 }).ToList();

    [Fact]
    public void One_season_gives_its_own_eleven()
    {
        var e = BestEleven(SeasonOf("2032/33", i => "p" + i));
        Assert.Equal(11, e.Count);
        Assert.Equal(11, e.Select(x => x.Name).Distinct().Count());
        Assert.Equal("p0", e[0].Name);
    }

    [Fact]
    public void Seasons_add_up_and_the_better_man_has_the_place()
    {
        var l = SeasonOf("2030/31", i => "p" + i).Concat(SeasonOf("2031/32", i => i == 0 ? "keeper" : "p" + i, 7.4)).ToList();
        var e = BestEleven(l);
        Assert.Equal("keeper", e[0].Name);
        var striker = e.Single(x => x.Name == "p9");
        Assert.Equal((60d, 20d, 7.2), (striker.Games, striker.Goals, Math.Round(striker.Rating, 2)));
    }

    [Fact]
    public void A_few_good_games_do_not_take_a_place_from_years_of_them()
    {
        var l = SeasonOf("2030/31", i => "p" + i, 7.3).Concat(SeasonOf("2031/32", i => i == 0 ? "guest" : "p" + i, 7.3)).ToList();
        foreach (var p in l.Where(p => p.Name == "guest")) { p.Rating = 7.6; p.Games = 2; }
        Assert.Equal("p0", BestEleven(l)[0].Name);
    }

    [Fact]
    public void No_one_stands_in_two_places_and_no_place_is_left_empty()
    {
        // p1 was right back one year and on the right of midfield the next
        var l = SeasonOf("2030/31", i => "p" + i).Concat(SeasonOf("2031/32", i => i == 5 ? "p1" : i == 1 ? "p1b" : "p" + i, 7.8)).ToList();
        var e = BestEleven(l);
        Assert.Equal(11, e.Count); Assert.Equal(11, e.Select(x => x.Name).Distinct().Count());
    }

    [Fact]
    public void Without_a_whole_eleven_there_is_none() => Assert.Empty(BestEleven(SeasonOf("2030/31", i => "p" + i).Take(9).ToList()));

    [Theory]
    [InlineData("2033/34", 2033, 7, 0, 0, true)]
    [InlineData("2032/33", 2033, 5, 0, 0, false)]
    [InlineData("2032/33", 2026, 7, 2032, 10, false)]
    [InlineData("2032/33", 2026, 7, 2033, 6, true)]
    [InlineData("2032", 2032, 2, 0, 0, true)]
    [InlineData("All Time", 2026, 7, 0, 0, false)]
    public void A_season_counts_when_they_had_the_club_for_most_of_it(string season, int y, int m, int ty, int tm, bool yes) =>
        Assert.Equal(yes, InCharge(season, (y, m, 1), ty == 0 ? default : (ty, tm, 1)));
}
