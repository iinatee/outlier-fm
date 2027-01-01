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

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void No_word_before_a_fact_runs_into_the_fact(bool own)
    {
        var f = Arteta(); f.Own = own;
        foreach (string p in new[] { "MediaHandling", "InternationalCapsAndGoalsString", "CityOfBirth.Name", "CoachingBadges.CoachingQualificationBadgeString", "RelationshipWithHuman.RelationshipString", "RelationshipWithHuman.OpinionOfHuman",
            "SetPieceDeliveryPreferenceString", "SetPieceAimForPreferenceString", "SetPieceAttackingNumbersPreferenceString", "SetPieceDefensiveLinePreferenceString", "SetPieceMarkingPreferenceString", "SetPiecePostDefencePreferenceString", "SetPieceDefensiveNumbersPreferenceString" }) f.T[p] = "9 words";
        f.T["FavouredClubs.FavouredClubsListString"] = "Arsenal, Everton"; f.N["LongTermPlanListCount"] = 2;
        IEnumerable<Bit> All(IEnumerable<Bit> l) => l.SelectMany(b => new[] { b }.Concat(All(b.Left ?? new())).Concat(All(b.Right ?? new())));
        var words = All(Columns(f).SelectMany(c => c)).Where(b => b.Kind == K.Rows).SelectMany(b => b.Rows).Select(r => r[0]).ToList();
        Assert.Contains(own ? "Caps" : "Media handling", words); Assert.Contains("Favoured clubs", words);
        Assert.All(words, w => Assert.True(Sheet.Wide(w, 13) <= LabelW, w));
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
    [InlineData("\u0001QUJD\u0002Arsenal\u0001 enter Third Round on 9/1/2027", "Arsenal enter Third Round on 9/1/2027")]     // a cup not begun (0.46.1: the side list said "Arsenal")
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
        var f = new Facts { Settled = true, AllIn = true };   // The owner's own in 0.10.20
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

    // ---- the eleven on the pitch ------------------------------------------------------------------------------------------------

    private const int L = Spots.LeftOf, R = Spots.RightOf;
    public static TheoryData<string, int[]> Formations => new()
    {
        { "4-2-3-1", new[] { 1, 4, 8, 16 | L, 16 | R, 128 | L, 128 | R, 2048, 4096, 8192, 16384 } },
        { "3-4-2-1", new[] { 1, 16 | L, 16, 16 | R, 32, 64, 128 | L, 128 | R, 8192 | L, 8192 | R, 16384 } },
        { "5-3-2", new[] { 1, 4, 8, 16 | L, 16, 16 | R, 1024 | L, 1024, 1024 | R, 32768, 65536 } },
        { "5-2-1-2, wing-backs", new[] { 1, 32, 64, 16 | L, 16, 16 | R, 1024 | L, 1024 | R, 8192, 32768, 65536 } },
        { "4-3-3, wide", new[] { 1, 4, 8, 16 | L, 16 | R, 128, 1024 | L, 1024 | R, 2048, 4096, 16384 } },
        { "4-3-3, three in the middle", new[] { 1, 4, 8, 16 | L, 16 | R, 1024 | L, 1024, 1024 | R, 2048, 4096, 16384 } },
        { "4-3-3, narrow", new[] { 1, 4, 8, 16 | L, 16 | R, 1024 | L, 1024, 1024 | R, 16384, 32768, 65536 } },
        { "4-4-2", new[] { 1, 4, 8, 16 | L, 16 | R, 256, 512, 1024 | L, 1024 | R, 32768, 65536 } },
        { "4-1-2-1-2", new[] { 1, 4, 8, 16 | L, 16 | R, 128, 1024 | L, 1024 | R, 8192, 32768, 65536 } },
        { "4-5-1", new[] { 1, 4, 8, 16 | L, 16 | R, 256, 512, 1024 | L, 1024, 1024 | R, 16384 } },
        { "4-2-4", new[] { 1, 4, 8, 16 | L, 16 | R, 128 | L, 128 | R, 2048, 4096, 32768, 65536 } },
        { "3-4-3", new[] { 1, 16 | L, 16, 16 | R, 256, 512, 1024 | L, 1024 | R, 2048, 4096, 16384 } },
        { "4-6-0", new[] { 1, 4, 8, 16 | L, 16 | R, 1024 | L, 1024 | R, 2048, 4096, 8192 | L, 8192 | R } },
        { "2-3-5", new[] { 1, 16 | L, 16 | R, 32, 64, 128, 2048, 4096, 8192 | L, 8192 | R, 16384 } },
        { "4-2-2-2, wide", new[] { 1, 4, 8, 16 | L, 16 | R, 128 | L, 128 | R, 256, 512, 32768, 65536 } },
        { "one side each", new[] { 1, 4, 64, 16 | L, 16 | R, 128 | R, 1024 | L, 2048, 512, 8192, 16384 } },
        { "no places known", new[] { 1, 4, 8, 16 | L, 16 | R, 0, 1024 | L, 1024 | R, 2048, 4096, 16384 } },
    };

    // Both pages' pitches, as high as in game (598) and as low as in FM's own grid (557)
    [Theory, MemberData(nameof(Formations))]
    public void No_name_figure_or_picture_lies_over_another(string shape, int[] spots)
    {
        var names = "Gianluigi Donnarumma,Trent Alexander-Arnold,Christopher Bonsu Baah,Pieter van den Berg,Jan Paul van Hecke,Khvicha Kvaratskhelia,Dominik Szoboszlai,Gabriel,Robert Lewandowski,Viktor Gy\u00f6keres,Moise Vlad Paul".Split(',');
        const float figure = 119;   // "123 54 23" with a cap, a goal's and an assist's pictures
        foreach (var (w, h) in new[] { (485f, 557f), (485f, 598f), (560f, 581f), (560f, 598f) })
        {
            var at = Stand(spots, names, names.Select(_ => figure).ToList(), w, h);
            Assert.Equal(11, at.Length);
            var words = at.Select(a => { float q = Math.Max(figure, ClubPlan.NameWide(a.Name) * a.Fit) / 2; return (X0: a.At - q, X1: a.At + q, Y0: a.Y + Disc + 2, Y1: a.Y + ManH); }).ToList();
            for (int i = 0; i < 11; i++)
            {
                string who = $"{shape} {w}x{h}: {at[i].Name}";
                Assert.True(words[i].X0 >= 1 && words[i].X1 <= w - 1 && at[i].Y >= 4 && words[i].Y1 <= h - 4, who + " is off the pitch");
                Assert.True(at[i].Fit >= LeastFit - .001f, who + $" is too small: {at[i].Fit:0.00}");
                Assert.True(words[i].X0 < at[i].X - 8 && at[i].X + 8 < words[i].X1, who + " is not under his picture");
                for (int j = 0; j < 11; j++)
                {
                    if (i == j) continue;
                    if (i < j) Assert.False(words[i].X0 < words[j].X1 && words[j].X0 < words[i].X1 && words[i].Y0 < words[j].Y1 && words[j].Y0 < words[i].Y1, who + " over the words of " + at[j].Name);
                    Assert.False(words[i].X0 < at[j].X + Disc / 2 && at[j].X - Disc / 2 < words[i].X1 && words[i].Y0 < at[j].Y + Disc && at[j].Y < words[i].Y1, who + " over the picture of " + at[j].Name);
                }
                // his rating: on his own picture, at one of its upper corners, and clear of everything of the others
                var (px, py) = (at[i].PillX, at[i].PillY);
                Assert.True(px >= 1 && px + PillW <= w - 1 && py >= 1, who + ": rating is off the pitch");
                Assert.True(px < at[i].X + Disc / 2 - 8 && at[i].X - Disc / 2 + 8 < px + PillW && py + PillH > at[i].Y + 6 && py + PillH <= at[i].Y + Disc / 2, who + ": rating is not on his picture");
                Assert.True(px >= at[i].X + 4 || px + PillW <= at[i].X - 4, who + ": rating is over the middle of his face");
                for (int j = 0; j < 11; j++)
                {
                    if (i == j) continue;
                    bool Over(float l, float t, float r, float d) => px < r && l < px + PillW && py < d && t < py + PillH;
                    Assert.False(Over(words[j].X0, words[j].Y0, words[j].X1, words[j].Y1), who + ": rating over the words of " + at[j].Name);
                    Assert.False(Over(at[j].X - Disc / 2, at[j].Y, at[j].X + Disc / 2, at[j].Y + Disc), who + ": rating over the picture of " + at[j].Name);
                    Assert.False(Over(at[j].PillX, at[j].PillY, at[j].PillX + PillW, at[j].PillY + PillH), who + ": rating over the rating of " + at[j].Name);
                }
            }
        }
    }

    [Fact]
    public void A_name_is_whole_where_it_fits_and_has_an_initial_where_it_does_not()
    {
        var spots = new[] { 1, 4, 8, 16 | L, 16 | R, 128 | L, 128 | R, 2048, 4096, 8192, 16384 };
        var names = "David Raya,Jurri\u00ebn Timber,Riccardo Calafiori,William Saliba,Gabriel,Bruno Guimar\u00e3es,Declan Rice,Kai Havertz,Bukayo Saka,Max Dowman,Viktor Gy\u00f6keres".Split(',');
        Assert.Equal(names, Stand(spots, names, names.Select(_ => 128f).ToList(), 485, 598).Select(a => a.Name));
        Assert.Equal(("C. Bonsu Baah", "C. Baah", "Baah", "Gabriel"), (Short("Christopher Bonsu Baah", 0), Short("Christopher Bonsu Baah", 1), Short("Christopher Bonsu Baah", 2), Short("Gabriel", 2)));
        // no room at all for whole names
        var tight = Stand(spots, names, names.Select(_ => 60f).ToList(), 270, 598);
        Assert.Contains(tight, a => a.Name == "R. Calafiori");
    }

    // His own eleven of 23 Dec 12:44, where the left wing-back's name was cut at the touchline
    [Fact]
    public void The_owners_own_eleven_has_every_name_whole_at_its_full_size()
    {
        var spots = new[] { 1, 64, 32, 16 | L, 16, 16 | R, 128 | L, 128 | R, 8192 | L, 8192 | R, 16384 };
        var names = "Thabiso Bartlett,Christopher Bonsu Baah,Yahzion Winklaar,Ivandro Fl\u00f4r,Gilberto,Linson Martelo,Tatsuya Kimura,Yuki Yamamoto,Renzo,Moise Vlad Paul,Jorge Pascual".Split(',');
        foreach (float w in new[] { 485f, 497f })
        {
            var at = Stand(spots, names, names.Select(_ => 128f).ToList(), w, 598);
            Assert.Equal(names, at.Select(a => a.Name));
            Assert.All(at, a => Assert.True(a.Fit > .99f, a.Name));
            // moved aside only at the touchline
            Assert.All(at.Where(a => !a.Name.StartsWith("Chr")), a => Assert.Equal(a.X, a.At, 1f));
        }
    }

    // ---- assists ----------------------------------------------------------------------------------------------------------------

    private static Star Of(double games, double goals, params string[] seasons) => new() { Games = games, Goals = goals, Seasons = seasons.ToList() };
    private static Comp Kind(string kind, double starts, double subs, double goals, double assists) => new() { Kind = kind, Starts = starts, Subs = subs, Goals = goals, Assists = assists };

    // A season with its kinds of competition as rows; the first is the league, which FM's own line counts alone.
    private static Spell Year(int year, params Comp[] rows)
    {
        var s = new Spell { Year = year, Sure = true, LeagueGames = rows[0].Starts + rows[0].Subs, LeagueGoals = rows[0].Goals, LeagueAssists = rows[0].Assists };
        s.Rows.AddRange(rows);
        return s;
    }

    private static List<Spell> Added(params Spell[] l) { var all = l.ToList(); Add(all); return all; }

    // Four seasons with the league's 68 games, 25 goals and 14 assists and FM's 99 games and 29 goals in all: what the owner's
    // pictures show for one of the eleven (the profile's list and FM's best eleven).
    private static List<Spell> Career(bool together) => Added(new[]
    {
        (2030, Kind("League", 14, 6, 4, 2), Kind("Cup", 2, 1, 0, 1)),
        (2031, Kind("League", 18, 3, 9, 5), Kind("Cup", 7, 2, 1, 2)),
        (2032, Kind("League", 19, 2, 8, 6), Kind("Cup", 13, 2, 3, 4)),
        (2033, Kind("League", 4, 2, 4, 1), Kind("Cup", 3, 1, 0, 0)),
    }.Select(x => together ? Year(x.Item1, x.Item2, x.Item3, Kind("Total", x.Item2.Starts + x.Item3.Starts, x.Item2.Subs + x.Item3.Subs, x.Item2.Goals + x.Item3.Goals, x.Item2.Assists + x.Item3.Assists)) : Year(x.Item1, x.Item2, x.Item3)).ToArray());

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Assists_are_of_the_games_FM_counts(bool together)
    {
        var career = Career(together);
        Assert.Equal((68d, 25d, 14d), (career.Sum(s => s.LeagueGames), career.Sum(s => s.LeagueGoals), career.Sum(s => s.LeagueAssists)));
        var m = Of(99, 29);
        Assert.Equal("99 same", Assist(m, career, null, 2026));
        Assert.Equal((99d, 29d, 21d, 14d), (m.Games, m.Goals, m.Assists, m.League));
    }

    [Fact]
    public void A_row_of_all_together_is_not_counted_twice()
    {
        // wherever it stands and whatever it is called, also in a season with one kind only
        var l = Added(Year(2031, Kind("a", 30, 2, 5, 3), Kind("b", 4, 0, 1, 0), Kind("c", 34, 2, 6, 3)), Year(2032, Kind("a", 12, 1, 0, 2), Kind("c", 12, 1, 0, 2)));
        Assert.Equal(new[] { (36d, 6d, 3d), (13d, 0d, 2d) }, l.Select(s => (s.Games, s.Goals, s.Assists)));
        l = Added(Year(2031, Kind("", 34, 2, 6, 3), Kind("", 30, 2, 5, 3), Kind("", 4, 0, 1, 0)));
        Assert.Equal(36, l[0].Games);
        // two kinds that happen to be alike are both counted when other seasons have no such row
        l = Added(Year(2031, Kind("League", 5, 0, 0, 1), Kind("Cup", 5, 0, 0, 1)), Year(2032, Kind("League", 30, 0, 2, 4), Kind("Cup", 3, 0, 0, 0)));
        Assert.Equal(new[] { 10d, 33d }, l.Select(s => s.Games));
        // friendlies are no games to count, and nothing known is not none
        l = Added(Year(2031, Kind("League", 20, 0, 2, 1), Kind("Friendly", 6, 0, 3, 3)), new Spell { Year = 2032 });
        Assert.Equal((20d, 1d, true), (l[0].Games, l[0].Assists, double.IsNaN(l[1].Games)));
    }

    // The rows of three seasons as FM gave them in 0.12.0 (its log, 23 Dec 04:30): the last is the club's games together, and is not
    // the sum of all the others, for friendlies and the national team stand among those.
    private static List<Spell> Real(Func<string, string> named = null) => Added(new[]
    {
        Year(2031, Kind("League", 27, 6, 0, 8), Kind("Non Competitive", 5, 0, 1, 2), Kind("Cup", 4, 1, 0, 1), Kind("Continental", 15, 2, 2, 2), Kind("International", 0, 0, double.NaN, double.NaN), Kind("Overall (Club)", 46, 9, 2, 11)),
        Year(2032, Kind("League", 17, 16, 1, 6), Kind("Non Competitive", 3, 0, 1, 1), Kind("Cup", 2, 2, 0, 0), Kind("Continental", 6, 14, 1, 5), Kind("International", 1, 1, 0, 0), Kind("Overall (Club)", 25, 32, 2, 11)),
        Year(2033, Kind("League", 4, 1, 0, 0), Kind("Non Competitive", 0, 2, 1, 0), Kind("Cup", 1, 0, 0, 0), Kind("Continental", 2, 1, 0, 0), Kind("International", 0, 4, 0, 0), Kind("Overall (Club)", 7, 2, 0, 0)),
    }.Select(y => { foreach (var r in y.Rows) r.Kind = named?.Invoke(r.Kind) ?? r.Kind; return y; }).ToArray());

    [Fact]
    public void A_season_counts_the_clubs_games_once_and_no_others()
    {
        // by the row's name, by its figures alone (another language, or no names), and without such a row
        foreach (var l in new[] { Real(), Real(k => "x" + k.Length), Real(_ => "") })
            Assert.Equal(new[] { (55d, 46d, 2d, 11d), (57d, 25d, 2d, 11d), (9d, 7d, 0d, 0d) }, l.Select(s => (s.Games, s.Starts, s.Goals, s.Assists)));
        var without = Real(); without.ForEach(s => s.Rows.RemoveAt(5)); Add(without);
        Assert.Equal(new[] { (55d, 11d), (57d, 11d), (9d, 0d) }, without.Select(s => (s.Games, s.Assists)));
        // the row of all together not answered in one season: that season from its parts
        var part = Real(); part[1].Rows[5].Starts = double.NaN; Add(part);
        Assert.Equal((57d, 11d), (part[1].Games, part[1].Assists));
        // FM's best eleven counts what is in it, be it all of his games or those he started
        var m = Of(121, 4);
        Assert.Equal("121 same", Assist(m, Real(), null, 2026));
        Assert.Equal((121d, 4d, 22d), (m.Games, m.Goals, m.Assists));
        m = Of(78, 4);
        Assert.Equal("78 same, starts only", Assist(m, Real(), null, 2026));
        Assert.Equal((78d, 4d, 22d), (m.Games, m.Goals, m.Assists));
    }

    [Fact]
    public void Assists_are_of_the_seasons_FMs_own_games_are_of()
    {
        var l = Added(Year(2025, Kind("League", 38, 0, 12, 9)), Year(2026, Kind("League", 40, 0, 10, 7)), Year(2027, Kind("League", 41, 0, 14, 5)), Year(2028, Kind("League", 44, 0, 20, 8)));
        // all since the manager began, not the season before
        var m = Of(125, 44);
        Assert.Equal("125 same", Assist(m, l, null, 2026));
        Assert.Equal(20, m.Assists);
        // FM kept two of the years only: those the games and goals are of
        m = Of(81, 24);
        Assert.Equal("81 same, 2026 to 2027", Assist(m, l, null, 2026));
        Assert.Equal((81d, 24d, 12d), (m.Games, m.Goals, m.Assists));
        // the season he was picked in
        m = Of(41, 14, "2027/28");
        Assist(m, l, null, 2026);
        Assert.Equal(5, m.Assists);
        // none is a figure too
        m = Of(40, 0);
        Assist(m, Added(Year(2026, Kind("League", 40, 0, 0, 0))), null, 2026);
        Assert.Equal(0, m.Assists);
        // a year that is the one the season ended in
        l.ForEach(s => { s.Sure = false; s.Year++; });
        m = Of(40, 10, "2026/27");
        Assist(m, l, null, 2026);
        Assert.Equal(7, m.Assists);
    }

    [Fact]
    public void This_season_counts_once()
    {
        var now = new Spell { Year = 2033, Games = 9, Goals = 3, Assists = 4 };
        var before = Added(Year(2032, Kind("League", 40, 0, 10, 7)));
        var m = Of(49, 13);
        Assist(m, before, now, 2026);
        Assert.Equal(11, m.Assists);
        m = Of(49, 13);
        Assist(m, Added(Year(2032, Kind("League", 40, 0, 10, 7)), Year(2033, Kind("League", 9, 0, 3, 4))), now, 2026);
        Assert.Equal(11, m.Assists);
        m = Of(40, 10);   // FM's own figures without it
        Assist(m, before, now, 2026);
        Assert.Equal(7, m.Assists);
    }

    [Fact]
    public void Figures_that_do_not_belong_together_are_not_shown_together()
    {
        // more games than FM's best eleven counts, in no years that make up its figures: all three are his career's
        var l = Added(Year(2026, Kind("League", 40, 0, 10, 7)), Year(2027, Kind("League", 41, 0, 14, 5)), Year(2028, Kind("League", 44, 0, 20, 9)));
        var m = Of(60, 24);
        Assert.Equal("60/125 his career's", Assist(m, l, null, 2026));
        Assert.Equal((125d, 44d, 21d), (m.Games, m.Goals, m.Assists));
        // far fewer: something is missing
        m = Of(181, 54);
        Assert.Equal("181/125 fewer", Assist(m, l, null, 2026));
        Assert.Equal((181d, 54d, true, 21d), (m.Games, m.Goals, double.IsNaN(m.Assists), m.League));
        // a game or two apart is the same count
        m = Of(127, 45);
        Assist(m, l, null, 2026);
        Assert.Equal((127d, 45d, 21d), (m.Games, m.Goals, m.Assists));
        // the league alone is known
        m = Of(99, 29);
        Assert.Equal("99/league 68 only", Assist(m, new() { new Spell { Year = 2032, Sure = true, LeagueGames = 68, LeagueGoals = 25, LeagueAssists = 14 } }, null, 2026));
        Assert.Equal((true, 14d), (double.IsNaN(m.Assists), m.League));
        m = Of(81, 24);
        Assert.Equal("81/none", Assist(m, new(), null, 2026));
        Assert.True(double.IsNaN(m.Assists));
    }

    [Theory]
    [InlineData("30-34", 14, 14)]      // as the profile's list has it
    [InlineData("2030-2034", 14, 14)]
    [InlineData("33", 2, 2)]
    [InlineData("24-34", 60, double.NaN)]   // from before FM's best elevens
    [InlineData("", 14, double.NaN)]
    [InlineData("30-34", double.NaN, double.NaN)]
    public void League_assists_of_a_stay_at_the_club(string years, double n, double want) => Assert.Equal(want, Stays(new() { (years, n) }, 2026));

    [Fact]
    public void The_eleven_has_one_count_of_assists()
    {
        List<Star> Men(int know) => Enumerable.Range(0, 11).Select(i => new Star { Games = 200, Goals = 9, Assists = i < know ? 20 : double.NaN, League = 14 }).ToList();
        var men = Men(9);
        Assert.False(LeagueOnly(men, _ => (99, 7)));
        Assert.Equal(9, men.Count(m => m.Assists == 20));
        men = Men(4);   // of too few of them: the league's for everyone, beside FM's own games and goals
        Assert.True(LeagueOnly(men, _ => (99, 7)));
        Assert.All(men, m => Assert.Equal((99d, 7d, 14d), (m.Games, m.Goals, m.Assists)));
        men = Men(4); men.ForEach(m => m.League = double.NaN);
        Assert.False(LeagueOnly(men, _ => (99, 7)));
    }

    [Fact]
    public void The_words_over_the_pitch_are_the_figures_on_it()
    {
        var f = new Facts { Settled = true, Own = true, Eleven = BestEleven(SeasonOf("2032/33", i => "p" + i)), Led = new() { "since 2026" } };
        List<Bit> Xi() => Columns(f, true, () => { })[1];
        string Words() => string.Join(",", Xi().Single(b => b.Kind == K.Legend).Rows.Select(r => r[0]));
        Assert.Equal("Average rating,games,goals", Words());
        Assert.Equal("Your best players since 2026", Xi().Single(b => b.Kind == K.Legend).A);
        f.Eleven[3].Assists = 6; f.Eleven[4].Assists = 0; f.Eleven[0].Assists = 0;
        Assert.Equal("Average rating,games,goals,assists", Words());
        var rows = Xi().Single(b => b.Kind == K.Eleven).Rows;
        Assert.Equal(new[] { "7.00", "30", "", "" }, rows[0].Skip(2));   // the keeper: no goals and assists to speak of
        Assert.Equal(new[] { "0", "6" }, rows[3].Skip(4));
        Assert.Equal(new[] { "0", "0" }, rows[4].Skip(4));
        Assert.Equal("", rows[5][5]);                                    // not known is not none
        f.LeagueAssists = true;
        Assert.Equal("Average rating,games,goals,league assists", Words());
        Assert.Equal("Since 2026", Xi().Single(b => b.Kind == K.Legend).A);
        f.Own = false;   // on the narrower page
        Assert.Equal("Rating,games,goals,league assists", Words());
    }

    [Theory]
    [InlineData("2032/33", 2032)]
    [InlineData("32/33", 2032)]
    [InlineData("98/99", 1998)]
    [InlineData("2033", 2033)]
    [InlineData("", 0)]
    public void A_seasons_year(string s, int year) => Assert.Equal(year, SeasonStart(s));

    [Theory]
    [InlineData("2033/34", "-", "2", "so far")]
    [InlineData("2033/34", "", "0", "under way")]
    [InlineData("2033", "-", "", "under way")]
    [InlineData("2032/33", "1", "2", "1st")]
    [InlineData("2031/32", "-", "1", "")]
    public void A_season_still_being_played_has_no_place(string year, string place, string trophies, string shown) =>
        Assert.Equal(shown, Ended(new Season { Year = year, Place = place, Trophies = trophies }, (2033, 10, 6)));

    [Theory]
    [InlineData("7 U21 caps / 1 goal", "7 U21, 1 goal")]
    [InlineData("25 caps / 3 goals", "25, 3 goals")]
    [InlineData("1 cap", "1")]
    [InlineData("Uncapped", "Uncapped")]
    [InlineData("", "")]
    public void Caps_under_their_own_heading(string fm, string shown) => Assert.Equal(shown, Capped(fm));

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

    // ---- a reading that is not kept -----------------------------------------------------------------------------------------------

    private static Answers Reading(string asked, string open)
    {
        Answers.Forget();
        var a = new Answers("reading");
        var gone = open.Split(' ').ToHashSet();
        foreach (var k in asked.Split(' ')) { a.Sent(k); if (!gone.Contains(k)) a.In(k); }
        return a;
    }

    private const string First = "UniqueId IsClubManager Name Age Personality StaffHistory JobHistory ManagerKnownFor JobType JobString ShortTermPlanListCount LongTermPlanListCount NumberOfPlayersBought NumberOfPlayersSold NumberOfPlayersReleased AttributesCoaching AttributesCoachingMental AttributesCoachingKnowledge",
        Rest = "TotalTransferFeesIn TotalTransferFeesOut HighestFeeSpent HighestFeeReceived TotalAgentFees HighestNationalityRanking HighestNationRanking HighestContinentRanking HighestWorldRanking NumberOfClubsManaged NumberOfNationsManaged TotalGamesPlayed TotalGamesWon TotalGamesDrawn TotalGamesLost TotalGoalsFor TotalGoalsAgainst ClubTotalLeagueWins TotalCupsWins ClubTotalNoPromotions ClubTotalNoRelegations LongestTimeAtClub ClubManagedLongestPeriod HumanTotalCareerEarnings HumanTotalGameDays PlayerBiographyDescriptionHeader PlayerBiographyDescriptionBody CareerMilestones.MilestoneList HumanRelationshipPeopleCombinedList Division.CurrentStage.LeagueTable LeaguePosition";

    [Theory]
    // his 0.12.0 log, 23 Dec 04:49:56 and 04:49:57 (JobType and JobString: one of the two asked came)
    [InlineData(First, "ShortTermPlanListCount LongTermPlanListCount NumberOfPlayersBought NumberOfPlayersSold NumberOfPlayersReleased AttributesCoaching AttributesCoachingMental AttributesCoachingKnowledge", true)]
    [InlineData(Rest, "TotalTransferFeesIn TotalTransferFeesOut HighestFeeSpent HighestFeeReceived TotalAgentFees HighestNationalityRanking HighestNationRanking HighestContinentRanking HighestWorldRanking NumberOfClubsManaged NumberOfNationsManaged TotalGamesPlayed TotalGamesWon TotalGamesDrawn TotalGamesLost TotalGoalsFor TotalGoalsAgainst ClubTotalLeagueWins TotalCupsWins ClubTotalNoPromotions ClubTotalNoRelegations LongestTimeAtClub ClubManagedLongestPeriod CareerMilestones.MilestoneList HumanRelationshipPeopleCombinedList Division.CurrentStage.LeagueTable", true)]
    // every other reading in his logs so far: all in, or the attributes missing (0.10.16 to 0.10.22), or the league's table (0.10.16)
    [InlineData(First, "", false)]
    [InlineData(Rest, "", false)]
    [InlineData(First, "JobType AttributesCoaching AttributesCoachingMental AttributesCoachingKnowledge", false)]
    [InlineData(Rest, "Division.CurrentStage.LeagueTable", false)]
    // what needs no names says nothing about it
    [InlineData("UniqueId Name Age Personality StaffHistory", "Age Personality StaffHistory", false)]
    public void A_reading_FM_left_mostly_open_is_known(string asked, string open, bool want) => Assert.Equal(want, Hollow(Reading(asked, open)));

    [Fact]
    public void A_reading_that_lost_most_of_what_was_there_is_known()
    {
        Facts Full()
        {
            var f = new Facts();
            f.Coaching.Add(new Attr()); f.Mental.Add(new Attr()); f.Knowledge.Add(new Attr()); f.Feats.Add(new Feat()); f.Ties.Add(new Tie()); f.Career.Add(new Job()); f.Seasons.Add(new Season());
            f.N["TotalGamesPlayed"] = 22; f.N["NumberOfClubsManaged"] = 1; f.T["TotalTransferFeesIn"] = "\u00a310M"; f.T["LongestTimeAtClub"] = "7 years";
            return f;
        }
        Assert.False(Lost(Full(), Full()));
        var now = new Facts(); now.Career.Add(new Job()); now.Seasons.Add(new Season());   // as FM's silence left it
        Assert.True(Lost(Full(), now));
        now = Full(); now.Ties.Clear(); now.Feats.Clear();
        Assert.False(Lost(Full(), now));
        Assert.False(Lost(new Facts(), new Facts()));   // a manager there is little of
        var few = new Facts(); few.Career.Add(new Job()); few.Seasons.Add(new Season());
        Assert.False(Lost(few, new Facts()));
    }

    [Fact]
    public void No_answer_about_the_best_eleven_is_not_none()
    {
        var f = new Facts { Settled = true, Own = true };
        string Says() => Columns(f, true, () => { })[1].Single(b => b.Kind == K.Lines).A;
        Assert.Equal("Reading the best eleven of each season", Says());
        f.ElevenOpen = true;
        Assert.Equal("FM hasn't answered about the best eleven yet", Says());
        f.Eleven = new();
        Assert.Equal("FM hasn't answered about the best eleven yet", Says());
        f.ElevenOpen = false;
        Assert.Equal("FM has no best eleven for the seasons you were in charge", Says());
    }

    // ---- the role the attributes are looked at for (1 Jan 2027) ---------------------------------------------------------------

    private static readonly (string Kind, string[] Roles)[] FmRoles =
    {
        ("Managerial", new[] { "Manager", "Director of Football", "Technical Director" }),
        ("Coaching", new[] { "Assistant Manager", "Coach", "Loan Manager", "Head of Youth Development", "Goalkeeping Coach", "Fitness Coach", "Set Piece Coach" }),
        ("Scouting", new[] { "Scout", "Chief Scout", "Recruitment Analyst", "Performance Analyst", "Head Performance Analyst" }),
        ("Medical", new[] { "Physio", "Head Physio", "Sports Scientist", "Head of Sports Science" }),
    };

    private static Facts WithRoles(string job, Facts f = null)
    {
        f ??= Arteta(); f.T["JobString"] = job;
        foreach (var (kind, roles) in FmRoles) foreach (var r in roles) f.Roles.Add(new Attr { Kind = kind, Name = r, Value = 12 });
        return f;
    }

    [Theory]
    [InlineData("Manager", "Manager")]
    [InlineData("Assistant Manager", "Assistant Manager")]          // "Manager" is part of it
    [InlineData("Under 21s Manager", "Manager")]
    [InlineData("Head Performance Analyst", "Head Performance Analyst")]
    [InlineData("Free Agent", null)]
    [InlineData("", null)]
    public void The_role_is_their_job_until_another_is_picked(string job, string role)
    {
        var f = WithRoles(job);
        Assert.Equal(role, JobOf(f)?.Name);
        Assert.Equal(role ?? "Manager", Looked(f).Name);
        f.Role = "Scout";
        Assert.Equal("Scout", Looked(f).Name);
    }

    [Fact]
    public void Every_role_is_in_the_list_once_in_two_columns_about_as_long()
    {
        var two = RoleList(WithRoles("Manager"));
        Assert.Equal(2, two.Length);
        Assert.Equal(FmRoles.SelectMany(k => k.Roles), two.SelectMany(c => c).SelectMany(k => k.Roles).Select(r => r.Name));
        var high = two.Select(c => c.Sum(k => k.Roles.Count + 1)).ToArray();
        Assert.InRange(Math.Abs(high[0] - high[1]), 0, 2);
        Assert.All(RoleList(new Facts()), Assert.Empty);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_heading_has_the_role_and_what_it_needs_is_lit(bool own)
    {
        var f = WithRoles("Manager"); f.Own = own; bool pressed = false;
        var head = Columns(f, false, null, () => pressed = true)[0][0];
        Assert.Equal("Manager", head.For.Name); Assert.Equal("", head.B); head.Do(); Assert.True(pressed);
        IEnumerable<Bit> All(IEnumerable<Bit> l) => l.SelectMany(b => new[] { b }.Concat(All(b.Left ?? new())).Concat(All(b.Right ?? new())));
        string[] Lit() => All(Columns(f, false, null, () => { })[0]).Where(b => b.Attrs != null).SelectMany(b => b.Attrs).Where(a => a.Key).Select(a => a.Name).ToArray();
        Assert.Equal(new[] { "Motivating" }, Lit());               // as FM marks them for the job
        string before = Sign(Columns(f, false, null, () => { })[0]);
        f.Role = "Coach"; f.Needs = new() { "Attacking" };
        Assert.Equal(new[] { "Attacking" }, Lit());
        Assert.NotEqual(before, Sign(Columns(f, false, null, () => { })[0]));
        f.Needs = new(); Assert.Empty(Lit());                       // FM doesn't say
        Assert.Null(Columns(new Facts { Own = own }, false, null, () => { })[0][0].For);      // no roles at all: no button
    }

    [Fact]
    public void Analysis_and_medical_are_there_for_who_has_them()
    {
        var f = WithRoles("Manager");
        f.Analysis.Add(new Attr { Name = "Analysing Data", Value = 0, Text = "0" }); f.Medical.Add(new Attr { Name = "Physiotherapy", Value = 0, Text = "0" });
        IEnumerable<Bit> All(IEnumerable<Bit> l) => l.SelectMany(b => new[] { b }.Concat(All(b.Left ?? new())).Concat(All(b.Right ?? new())));
        Assert.DoesNotContain(All(Columns(f)[0]), b => b.A == "Analysis and medical");
        f.Analysis[0].Value = 9;
        Assert.Contains(All(Columns(f)[0]), b => b.A == "Analysis and medical");
        Assert.Equal(new[] { "Analysing Data", "Physiotherapy" }, All(Columns(f)[0]).Where(b => b.Attrs != null).SelectMany(b => b.Attrs).Select(a => a.Name).Where(n => n is "Analysing Data" or "Physiotherapy"));
    }

    [Fact]
    public void A_national_teams_scout_is_no_manager()
    {
        Assert.False(Manages(WithRoles("Scout"))); Assert.False(Manages(WithRoles("Assistant Manager"))); Assert.True(Manages(WithRoles("Manager"))); Assert.True(Manages(WithRoles("Under 21s Manager")));
        Assert.Null(Manages(WithRoles("")));
        // FM's names for the roles come one by one: "Assistant Manager" isn't a "Manager" before they are all in
        var f = WithRoles("Assistant Manager"); foreach (var r in f.Roles.Skip(1)) r.Name = "";
        Assert.Null(Manages(f));
        f = new Facts(); f.T["JobString"] = "Assistant Manager"; f.Roles.Add(new Attr { Kind = "Managerial", Name = "Manager" });
        Assert.Null(Manages(f));
    }
}
