using System;
using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;
using static Outlier.EditSearchRule;

public class EditSearchRuleTests
{
    private static IReadOnlyList<string>[] G(params string[] groups) => groups.Select(g => (IReadOnlyList<string>)(g == null ? null : g.Split(','))).ToArray();

    [Fact]
    public void Every_condition_stands_once_in_the_first_group_that_names_it()
    {
        var list = new[] { "Height", "Age", "Goals", "Of No Group", "Assists" };
        var b = Sort(list, G("Height,Age", "Age", "Goals,Assists", null, null));
        Assert.Equal(new[] { "Overview", "Performance", "Other" }, b.Select(x => x.Head));
        Assert.Equal(new[] { "Age", "Height" }, b[0].Items.Select(i => i.Name));                 // by name
        Assert.Equal(new[] { 0, 1, 2, 3, 4 }, b.SelectMany(x => x.Items).Select(i => i.At).OrderBy(i => i));
        Assert.All(b.SelectMany(x => x.Items), i => Assert.Equal(i.Name, list[i.At]));              // the place a press sends
    }

    [Fact]
    public void Fms_own_list_opens_only_while_names_are_wanting()          // up to 0.47.2 also without FM's groups: staff have none
    {
        Assert.True(Enough(new[] { "a", "b", "c" }, false));
        Assert.False(Enough(new[] { "a", "", "c", "d" }, false));             // asked for again first
        Assert.True(Enough(new[] { "a", "", "c", "d" }, true));               // then the fourth is reached by the line to FM's own list
        Assert.False(Enough(new[] { "a", "", "", "d", "" }, true));
        Assert.False(Enough(new string[0], true));
    }

    [Fact]
    public void Fms_groups_sort_a_list_when_two_of_them_name_half_of_it()
    {
        var list = new[] { "a", "b", "c", "d" };
        Assert.True(Covers(list, G("a", "b", null, null, null)));
        Assert.False(Covers(list, G("a,b,c,d", null, null, null, null)));     // one group is no sorting
        Assert.False(Covers(list, G("a", null, null, null, null)));
        Assert.False(Covers(list, G(null, null, null, null, null)));
    }

    // the staff search shares the page, and FM's groups are those of players (owner 28 Dec 2026: "This is now back?")
    private static readonly string[] Staff = { "Age", "Job", "Wage", "Contract Expiry Date", "Attacking", "Tactical", "Man Management", "Coaching Qualifications", "Preferred Formation", "Something Of Staff" },
        Tops = { "", "", "Contract", "Contract", "Attributes", "Attributes", "Attributes", "Coaching", "Coaching", "General" };

    [Fact]
    public void Staff_have_groups_by_fms_headings()
    {
        foreach (var groups in new[] { G(null, null, null, null, null), G("Age", "Nationality,Height", "Goals", null, "Assists") })
        {
            var b = Sort(Staff, groups, Tops, null, Tops);
            Assert.Equal(new[] { "General", "Contract", "Attributes", "Coaching" }, b.Select(x => x.Head));      // as FM has them
            Assert.Equal(new[] { "Age", "Job", "Something Of Staff" }, b[0].Items.Select(i => i.Name));
            Assert.Equal(Staff.Length, b.Sum(x => x.Items.Count));
            Assert.All(b.SelectMany(x => x.Items), i => Assert.Equal(i.Name, Staff[i.At]));
        }
    }

    [Fact]
    public void Staff_have_groups_when_fms_headings_have_no_name()
    {
        var b = Sort(Staff, G(null, null, null, null, null), null, new HashSet<string> { "Attacking", "Tactical", "Man Management" }, new string[10]);
        Assert.Equal(new[] { "Overview", "Personal", Contract, Coaching, Attributes, Rest }, b.Select(x => x.Head));
        Assert.Equal(new[] { "Something Of Staff" }, b[^1].Items.Select(i => i.Name));
        Assert.Equal(Staff.Length, b.Sum(x => x.Items.Count));
    }

    [Fact]
    public void Players_keep_their_groups_when_fms_headings_have_names()
    {
        var list = new[] { "Height", "Age", "Goals", "Assists" }; var groups = G("Height,Age", null, "Goals,Assists", null, null);
        Assert.Equal(new[] { "Overview", "Performance" }, Sort(list, groups, null, null, new[] { "General", "General", "Stats", "Stats" }).Select(b => b.Head));
    }

    [Fact]
    public void What_fms_groups_leave_out_has_a_place_of_its_own()          // his log of 0.16: 153 of 348 stood under "Other"
    {
        var list = new[] { "Age", "Minimum Fee Release Clause", "Assists", "Assists per 90 minutes", "Reflexes", "Clean Sheet Bonus", "Relegation Wage Drop", "Scouted", "Scout's opinion of this player's current ability", "Clean Sheets", "Loan Fee" };
        var b = Sort(list, G("Loan Fee", "Age,Minimum Fee Release Clause", "Clean Sheets", null, "Assists,Assists per 90 minutes"), null, new HashSet<string> { "Reflexes", "Age" });
        string[] In(string head) => b.Single(x => x.Head == head).Items.Select(i => i.Name).ToArray();
        Assert.Equal(new[] { "Overview", "Personal", Clauses, "Performance", "Stats", Per90, Attributes }, b.Select(x => x.Head));
        Assert.Equal(new[] { "Clean Sheet Bonus", "Loan Fee", "Minimum Fee Release Clause", "Relegation Wage Drop" }, In(Clauses));
        Assert.Equal(new[] { "Age" }, In("Personal"));                       // FM's group comes before the attributes at the top
        Assert.Equal(new[] { "Assists per 90 minutes" }, In(Per90));
        Assert.Equal(new[] { "Reflexes" }, In(Attributes));
        Assert.Equal(new[] { "Scout's opinion of this player's current ability", "Scouted" }, In("Overview"));
        Assert.Equal(list.Length, b.Sum(x => x.Items.Count));
    }

    [Fact]
    public void Nothing_of_his_list_is_left_under_other()                  // his log of 0.17: these 59 were, of 348
    {
        const string left = "Adaptability|Agent and Relationship|Ambition|Based|Consistency|Controversy|Cup Competitions Played In|Current Ability|Current Reputation|Date Of Birth|Days since scout reports created|Dirtiness|Division|Drafted Club|Fouls Against|Fouls Made|Full/Part Time|Home Reputation|Home-Grown Status|Important Matches|Injury Proneness|International Caps|Is newgen|Knowledge|Last 5 First-Team Games|Last 5 Games|Last Club|Loyalty|Morale|On Loan From|One-Year Extension After League Games (Avoid Relegation Final Season)|One-Year Extension After League Games (Final Season)|One-Year Extension After League Games (Promoted Final Season)|Owner of Player Rights|Percentage Of Club Compensation Required For Managerial Role|Percentage of Gate Receipts paid to Player|Player Style|Position|Potential Ability|Pressure|Professionalism|Scouted|Set For Release|Sportsmanship|Starting Appearances|Strongest Area of Game|Team Goals|Temperament|Transfer Options|Versatility|Waive Club Compensation For Managerial Role|Weakest Area of Game|Work Permit Chance|Work Permit Required|World Reputation|World Reputation|WP Pts|Youth Apps|Youth Goals";
        var b = Sort(left.Split('|'), G(null, null, null, null, null));
        Assert.DoesNotContain(b, x => x.Head == Rest);
        Assert.Equal(59, b.Sum(x => x.Items.Count));
        Assert.Equal(new[] { "Agent and Relationship", "Full/Part Time", "On Loan From", "Owner of Player Rights", "Set For Release" }, b.Single(x => x.Head == Contract).Items.Select(i => i.Name));
    }

    [Theory]
    [InlineData("Saves Held", Keepers)]
    [InlineData("xG Prevented", Keepers)]
    [InlineData("Saves Held per 90 minutes", Per90)]
    [InlineData("Clean Sheet Bonus", Clauses)]
    [InlineData("Yearly Wage Rise", Contract)]
    [InlineData("Something new of FM's", Rest)]
    public void A_condition_stands_where_one_would_look_for_it(string name, string head) => Assert.Equal(head, Sort(new[] { name }, G(null, null, null, null, null)).Single().Head);

    // ---- how a group stands in the panel ----

    private static List<IReadOnlyList<float>> Of(float wide, params int[] counts) => counts.Select(c => (IReadOnlyList<float>)Enumerable.Repeat(wide, c).ToList()).ToList();

    // whatever FM gives, at both screen shapes: each condition has a place of its own, whole, inside the panel, and the panel is inside
    // the page: nothing scrolls, neither in it nor behind it (0.16: "This can cause to scroll off the screen")
    [Theory]
    [InlineData(2034f)]
    [InlineData(1456f)]
    public void Every_condition_has_a_place_and_nothing_hangs_out(float pageW)
    {
        var rnd = new System.Random(4);
        int across = 0;
        for (int n = 0; n < 400; n++)
        {
            var names = Enumerable.Range(0, rnd.Next(2, 11)).Select(_ => (IReadOnlyList<float>)Enumerable.Range(0, rnd.Next(1, rnd.Next(2, 90))).Select(_ => (float)(rnd.Next(12) == 0 ? rnd.Next(300, 560) : rnd.Next(30, 300))).ToList()).ToList();
            var fit = Fit(names, pageW, 311f, 415f, 856f);
            Assert.NotNull(fit);
            if (fit.At == Stand.Across) across++;
            Assert.True(fit.Wide <= pageW);
            Assert.True(fit.High <= (fit.At == Stand.Under ? 311f : fit.At == Stand.Over ? 415f : 856f));
            Assert.True(fit.Rows * fit.RowH + 2 * Pad <= fit.High);
            foreach (var g in names)
            {
                var at = Lay(Talls(g, fit), fit.Cols, fit.Rows);
                var taken = at.SelectMany(p => Enumerable.Range(p.Row, p.Tall).Select(r => (p.Col, r))).ToList();
                Assert.Equal(g.Count, at.Count);
                Assert.Equal(taken.Count, taken.Distinct().Count());
                Assert.All(taken, t => Assert.True(t.Col < fit.Cols && t.r < fit.Rows));
                for (int i = 0; i < g.Count; i++) Assert.True(g[i] * fit.Text / Size <= at[i].Tall * (fit.ColW - Beside));
            }
        }
        Assert.True(across < 80, $"{across} of 400 took the whole page");
    }

    [Fact]
    public void The_panel_hangs_from_the_button_while_there_is_the_room()
    {
        var his = Fit(Of(150f, 19, 20, 54, 18, 15, 70, 52, 47, 8, 45), 2034f, 311f, 415f, 856f);
        Assert.Equal(Stand.Under, his.At);
        Assert.Equal(26f, his.RowH);
        Assert.Equal(Stand.Over, Fit(Of(240f, 19, 20, 54, 18, 15, 70, 52, 47, 8, 45), 1456f, 311f, 415f, 856f).At);
        Assert.Null(Fit(Of(150f, 900), 1456f, 311f, 415f, 856f));                 // FM's own list opens
        Assert.False(Fit(Of(150f, 6, 5), 2034f, 311f, 415f, 856f).High > 200f);   // staff: no larger than it has to be
    }

    [Fact]
    public void A_short_group_is_not_one_long_column()
    {
        var at = Lay(Enumerable.Repeat(1, 15).ToList(), 6, 12);
        Assert.Equal(new[] { 8, 7 }, at.GroupBy(p => p.Col).Select(g => g.Count()));
        Assert.Equal(new[] { new Spot(0, 0, 2), new Spot(0, 2, 1), new Spot(1, 0, 3) }, Lay(new[] { 2, 1, 3 }, 2, 4));      // a long name isn't cut at the foot
        Assert.Null(Lay(new[] { 2, 2, 3 }, 1, 4));
    }

    // ---- the search box ----

    private static List<string> Look(string typed, params string[] names) => Find(Index(new[] { new Block { Head = "x", Items = names.Select((n, i) => new Item { Name = n, Of = n, At = i }).ToList() } }), typed).Select(e => e.Item.Name).ToList();

    [Fact]
    public void What_begins_with_the_word_comes_first_and_the_short_one_before_the_long()
    {
        Assert.Equal(new[] { "Goals", "Goals Conceded", "Expected Goals", "Expected Goals per Shot" }, Look("Goals", "Expected Goals per Shot", "Goals Conceded", "Expected Goals", "Goals", "Age"));
        Assert.Equal(new[] { "Age", "Agent", "Wage", "Average Rating" }, Look("ag", "Wage", "Agent", "Age", "Average Rating"));
    }

    [Theory]
    [InlineData("goals 90", "Goals per 90 minutes|Expected Goals per 90 minutes")]                        // words in any order, parts of them too
    [InlineData("90 goal", "Goals per 90 minutes|Expected Goals per 90 minutes")]
    [InlineData("non penalty", "Non-Penalty Expected Goals")]
    [InlineData("xg", "Expected Goals|Expected Goals per 90 minutes|Non-Penalty Expected Goals")]
    [InlineData("xG 90", "Expected Goals per 90 minutes")]
    [InlineData("npxg", "Non-Penalty Expected Goals")]
    [InlineData("SCOUTS OPINION", "Scout's opinion of this player's current ability")]
    [InlineData("nationalite", "Nationalit\u00e9")]
    [InlineData("zzz", "")]
    [InlineData("  ", "")]
    [InlineData("-", "")]
    [InlineData(null, "")]
    public void A_condition_is_found_by_what_he_would_type(string typed, string found) => Assert.Equal(found.Split('|', System.StringSplitOptions.RemoveEmptyEntries),
        Look(typed, "Expected Goals", "Expected Goals per 90 minutes", "Goals per 90 minutes", "Non-Penalty Expected Goals", "Scout's opinion of this player's current ability", "Nationalit\u00e9", "Wage").Where(n => typed != "xG 90" || n.StartsWith("Exp")));

    [Fact]
    public void A_press_that_adds_nothing_is_known_after_a_second()
    {
        Assert.Equal(Came.Wait, Added(3, 3, 0.4f));
        Assert.Equal(Came.Yes, Added(3, 4, 0.4f));
        Assert.Equal(Came.Yes, Added(0, 1, 3f));
        Assert.Equal(Came.No, Added(3, 3, 1.3f));
        Assert.Equal(Came.No, Added(0, -1, 1.3f));
    }

    // ---- the pitch of positions: FM's panel adds a press to the ones it remembers, and nobody tells it that the search was cleared ----

    private const ulong St = 1UL << 22, Gk = 1UL << 0, Dc = 1UL << 3;

    [Fact]
    public void After_clear_all_the_panel_forgets_what_was_picked()          // The owner 23 Dec 2026, on 0.15: "the previously picked positions return"
    {
        var m = new Memory();
        ulong rule = 0, panel = 0;
        void Press(ulong p) { panel ^= p; rule = panel; }                  // FM's HandleClick, then its write to the search
        void See(float now) { if (m.Settle(rule, panel, now) is { } set) panel = set; }
        See(1f); Press(Dc); See(1.1f); Press(Gk); See(1.2f);
        rule = 0; See(2f);                                                 // Clear all
        Assert.Equal(0UL, panel);
        Press(St); See(2.1f);
        Assert.Equal(St, rule);
    }

    [Fact]
    public void A_search_that_has_positions_already_keeps_them_at_the_first_press()
    {
        var m = new Memory();
        Assert.Equal(Dc | Gk, m.Settle(Dc | Gk, 0, 1f));                   // opened, or loaded, with two set
        Assert.Null(m.Settle(Dc | Gk, Dc | Gk, 1.1f));
        Assert.Equal(Dc, m.Settle(Dc, Dc | Gk, 5f));                       // changed in the condition below
    }

    [Fact]
    public void A_press_has_time_to_reach_the_search()
    {
        var m = new Memory();
        m.Settle(Dc, 0, 1f); m.Settle(Dc, Dc, 1.1f);
        Assert.Null(m.Settle(Dc, Dc | Gk, 2f));                            // pressed, FM hasn't answered
        Assert.Null(m.Settle(Dc, Dc | Gk | St, 2.5f));                     // and again: its own time
        Assert.Null(m.Settle(Dc | Gk, Dc | Gk | St, 2.9f));                // the first answer is not taken for the last
        Assert.Null(m.Settle(Dc | Gk | St, Dc | Gk | St, 3f));
        Assert.Null(m.Settle(Dc | Gk | St, Dc | Gk, 4f));
        Assert.Equal(Dc | Gk | St, m.Settle(Dc | Gk | St, Dc | Gk, 4.7f)); // FM kept them: so does the pitch
    }

    [Fact]
    public void Nothing_is_dropped_while_fm_has_never_said_a_position()
    {
        var m = new Memory();
        for (float t = 1; t < 9; t += 0.3f) Assert.Null(m.Settle(0, Dc | Gk, t));
    }

    // his log of 0.16: "positions of the search read: 65535". Taken for picks, the first press took that one off and left the rest
    [Fact]
    public void With_nothing_picked_a_press_picks_that_one_alone()
    {
        Assert.True(Any(65535) && Any(0) && Any(OnPitch) && Any(0x7FFD) && Any(-1));
        Assert.False(Any(1) || Any(65535 & ~16384) || Any(65535 & ~1));
        var m = new Memory();
        Assert.Null(m.Settle(0, 0, 1f, any: true));                        // the panel's list stays empty
        Assert.Equal(0UL, m.Settle(0, Dc | Gk, 3f, any: true) ?? m.Settle(0, Dc | Gk, 3.7f, any: true));      // cleared: forgotten, though the search doesn't say 0
        var fresh = new Memory();
        fresh.Settle(0, Dc | Gk, 1f, any: true);
        Assert.Equal(0UL, fresh.Settle(0, Dc | Gk, 1.7f, any: true));      // also as the first word from FM
    }

    [Theory]
    [InlineData(0, "")]
    [InlineData(1, "GK")]
    [InlineData(16384, "ST (C)")]
    [InlineData(8 | 16 | 32 | 64 | 128 | 1024 | 4096 | 8192, "D (LC), WB (RL), DM, M (C), AM (LC)")]      // his eight
    [InlineData(0x7FFF & ~2, "GK, D (RLC), WB (RL), DM, M (RLC), AM (RLC), ST (C)")]
    public void Positions_the_way_fm_writes_them_on_a_player(int mask, string said) => Assert.Equal(said, Short(mask));

    [Theory]
    [InlineData(0, "Any")]
    [InlineData(1, "1 picked")]
    [InlineData(8, "8 picked")]
    public void How_many_stand_above_the_pitch(int n, string said) => Assert.Equal(said, Picked(n));

    // ---- FM's list on a PC: most conditions stand in lists of their own under a heading ----

    [Fact]
    public void Two_of_one_name_say_what_they_stand_under()
    {
        var blocks = Sort(new[] { "Goals", "Age", "Goals", "Wage" }, new[] { new[] { "Age" }, null, new[] { "Goals" }, null, new[] { "Wage" } }, new[] { "League", "", "Cup", "" });
        Assert.Equal(new[] { "Goals (Cup)", "Goals (League)" }, blocks.Single(b => b.Head == "Performance").Items.Select(i => i.Name));
        Assert.Equal(new[] { 2, 0 }, blocks.Single(b => b.Head == "Performance").Items.Select(i => i.At));
        Assert.All(blocks.Single(b => b.Head == "Performance").Items, i => Assert.Equal("Goals", i.Of));
        Assert.Equal("Age", blocks[0].Items[0].Name);
    }

    // ---- conditions without the attributes ----

    private static bool[] B(string s) => s.Select(c => c == '#').ToArray();      // #: an attribute, or a row that is left out

    [Theory]
    [InlineData("...", "", null)]                    // no attribute: FM's own list
    [InlineData("", "", null)]
    [InlineData("##", "", "")]                       // attributes only: none under Conditions
    [InlineData(".#.#", "", "0,2")]
    [InlineData("#.", "", "1")]
    [InlineData(".#.#", "3", "0,2,3")]               // "Or" before an attribute: it stays in sight
    [InlineData("#.", "0", "1")]                     // the first has no word before it
    [InlineData(".#", "1", null)]
    public void An_attribute_stands_under_Attributes_alone(string rules, string or, string shown)
    {
        var o = or.Split(',', System.StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToHashSet();
        Assert.Equal(shown, Own(B(rules), o) is { } s ? string.Join(",", s) : null);
    }

    [Theory]
    [InlineData("Conditions (3)", 1, "Conditions (1)")]
    [InlineData("Conditions (12)", 0, "Conditions (0)")]
    [InlineData("3 conditions", 2, "2 conditions")]
    [InlineData("<size=12>Bedingungen (4)</size>", 2, "<size=12>Bedingungen (2)</size>")]
    [InlineData("Conditions", 2, "Conditions")]
    [InlineData("", 2, "")]
    [InlineData(null, 2, null)]
    public void The_count_of_the_title_is_of_what_shows(string words, int n, string said) => Assert.Equal(said, Counted(words, n));

    [Theory]
    [InlineData(".#.", "..#", true, 1)]              // up, past the attribute only: the second row once more
    [InlineData(".#.", "#..", false, 0)]             // down, the first row
    [InlineData("#..#.", "#...#", true, 2)]
    [InlineData(".#.", "..#", false, -1)]            // it was the other arrow
    [InlineData(".#.", ".#.", true, -1)]             // two that show changed places: seen
    [InlineData(".#.", ".#", true, -1)]              // one taken away
    [InlineData("#..#", "..##", true, -1)]           // another search
    [InlineData("##.", "#.#", true, 0)]              // another attribute stands before it: once more, then it is first
    [InlineData("#.#", ".##", true, 0)]
    public void An_arrow_that_only_passed_a_hidden_row_is_pressed_again(string was, string now, bool up, int row) => Assert.Equal(row, Passed(B(was), B(now), up));

    [Fact]
    public void Nothing_is_pressed_before_the_list_was_seen_once() => Assert.Equal(-1, Passed(null, B(".#"), true));

    // FM's switch before a condition is on for "And": read the other way round, every attribute stood under Conditions a second time
    [Theory]
    [InlineData(1d, "", true)] [InlineData(0d, "", false)] [InlineData(double.NaN, "True", true)] [InlineData(double.NaN, "false", false)] [InlineData(double.NaN, "", null)] [InlineData(double.NaN, null, null)]
    public void The_word_before_a_condition_is_and_when_the_switch_is_on(double n, string s, bool? and) => Assert.Equal(and, EditSearchRule.And(n, s));

    // The first row that shows: "Where", and the two words only when FM did say "Or" of it. On 0.57.0 they came back for a moment with every change
    [Theory]
    [InlineData(true, false, 9f, true)] [InlineData(false, false, 0f, false)] [InlineData(false, true, 0f, true)]
    [InlineData(null, false, 0.1f, true)] [InlineData(null, false, 1.5f, false)]
    public void Where_stands_first_until_fm_says_or(bool? said, bool lit, float waited, bool where) => Assert.Equal(where, Where(said, lit, waited));

    // ---- a name in its column: at the most two lines, which is what a row has room for ----

    // FM's letters run 1.35 times as wide as their font has them, a little more than what Drawn is made for
    private static (string Text, float Size, int Lines) Row(string name, bool slim)
    {
        float room = slim ? 150f : 223f, full = slim ? NameSlim : NameSize;
        float Wide(string s) => Sheet.Drawn(s, full) * 1.35f / 1.3f;
        var (text, size) = Called(name, room, slim, Wide);
        return (text, size, Takes(text, size > 0f ? room * full / size : room, Wide));
    }

    [Theory]
    [InlineData("Age")] [InlineData("Is newgen")] [InlineData("Media Handling Style")] [InlineData("Key Passes per 90 minutes")]
    [InlineData("Assistant manager's opinion of this player's best tactical role (In possession)")]
    [InlineData("Assistant manager's opinion of this player's best tactical role (Out of possession)")]
    [InlineData("Assistant manager's opinion of this player's potential ability")] [InlineData("Scout's opinion of potential ability in stars")]
    [InlineData("One Year Extension After League Games (Avoid Relegation Final Season)")] [InlineData("One Year Extension After League Games (Promoted Final Season)")]
    [InlineData("Minimum Fee Release Clause (Clubs In Continental Competitions)")] [InlineData("Minimum Fee Release Clause (Domestic Clubs in Higher Division)")]
    [InlineData("Seasonal Landmark Combined Goal And Assist Bonus")] [InlineData("Wage After Reaching Club Career League Games")]
    public void A_name_takes_two_lines_at_the_most(string name)
    {
        foreach (bool slim in new[] { false, true }) Assert.InRange(Row(name, slim).Lines, 1, 2);
    }

    [Fact]
    public void A_name_that_has_room_stays_as_fm_has_it()
    {
        Assert.Equal(("Transfer Value", 0f, 1), Row("Transfer Value", false));
        Assert.Equal(("Transfer Value", 0f, 1), Row("Transfer Value", true));
        Assert.Equal(("Clearances per 90 minutes", 13f, 1), Row("Clearances per 90 minutes", false));          // a little smaller, in one line
        var role = Row("Assistant manager's opinion of this player's best tactical role (In possession)", false);
        Assert.Contains("best tactical role (In possession)", role.Text); Assert.True(role.Size > 0f);
    }

    [Fact]
    public void Lines_break_between_words()
    {
        float Wide(string s) => s.Length;
        Assert.Equal(1, Takes("abc def", 7f, Wide)); Assert.Equal(2, Takes("abc def", 6f, Wide)); Assert.Equal(3, Takes("abc def ghi", 3f, Wide));
        Assert.Equal(99, Takes("abc defghijk", 6f, Wide));
    }

    // How wide words of a wage are was measured in the game: "£20,000 p/w" 100, "£0 p/w" 54 at 21:9; some 1/14 less at 16:9. "£20,000 p/w" had its end
    // cut in 0.59.1, and the row had 250 left
    [Theory]
    [InlineData(53, 0, false, 250, 0, 0, true, 1f)]              // £100M
    [InlineData(87, 0, false, 250, 0, 0, true, 1f)]
    [InlineData(100, 0, false, 250, 13, 0, true, 1f)]            // £20,000 p/w
    [InlineData(127, 0, false, 250, 40, 0, true, 1f)]            // £1,000,000 p/w
    [InlineData(260, 0, false, 250, 173, 0, true, 1f)]
    [InlineData(54, 100, false, 52, 0, 13, true, 1f)]            // is between: £0 and £20,000
    [InlineData(110, 110, false, 52, 23, 23, true, 1f)]
    [InlineData(127, 127, false, 52, 20, 20, false, 1f)]         // the arrows go, for both
    [InlineData(93, 0, true, 150, 20, 0, true, 1f)]              // 16:9
    [InlineData(118, 0, true, 150, 45, 0, true, 1f)]
    public void The_boxes_grow_until_the_amounts_are_whole(float a, float b, bool slim, float free, float x, float y, bool arrow, float size) =>
        Assert.Equal((x, y, arrow, 0f, size), EditSearchRule.Amounts(a, b, slim, free, 0f));

    [Fact]
    public void Without_room_at_the_rows_end_the_name_gives_way_and_then_the_letters_get_smaller()
    {
        Assert.Equal((20f, 27f, true, 44f, 1f), EditSearchRule.Amounts(93f, 100f, true, 3f, 105f));        // "Wage" at 16:9, on the narrowest page
        var (x, y, arrow, name, size) = EditSearchRule.Amounts(118f, 118f, true, 3f, 40f);
        Assert.InRange(name, 30f, 40f); Assert.True(x + y <= 43f && size is < 1f and >= 0.75f); Assert.True(118f * size + 2f <= EditSearchRule.AmountRoomSlim + x);
        // never more than there is, whatever is asked for
        for (float a = 40f; a < 400f; a += 7f)
            for (float b = 0f; b < 400f; b += 50f)
                foreach (bool slim in new[] { false, true })
                    foreach (float free in new[] { -5f, 0f, 30f, 250f })
                    {
                        var r = EditSearchRule.Amounts(a, b, slim, free, 20f);
                        Assert.True(r.A >= 0f && r.B >= 0f && r.Name is >= 0f and <= 20f && r.A + r.B <= Math.Max(0f, free) + r.Name);
                        if (r.Size == 1f) Assert.True(Math.Max(a - r.A, b - r.B) + 2f <= (slim ? EditSearchRule.AmountRoomSlim : EditSearchRule.AmountRoom + (r.Arrow ? 0f : EditSearchRule.AmountArrow)));
                    }
    }

    // pressing + again and again: "£19,750 p/w" is narrower than "£20,000 p/w", and the button stays where it is
    [Fact]
    public void A_box_doesnt_get_narrower_while_its_amount_is_stepped()
    {
        Assert.Equal((13f, 0f, true, 0f, 1f), EditSearchRule.Amounts(93f, 0f, false, 250f, 0f, 13f));
        Assert.Equal((0f, 13f, true, 0f, 1f), EditSearchRule.Amounts(54f, 93f, false, 52f, 0f, 0f, 13f));
        Assert.Equal((6f, 23f, true, 0f, 1f), EditSearchRule.Amounts(93f, 110f, false, 30f, 0f, 40f));      // but not at the cost of the other
    }

    // attributes beside "Must" and "Any", in FM's letters (wider than the font's own): on two lines at the most, and shorter only where two
    // values leave them the narrowest column (16:9). The ticks at the top and the line at the foot have the whole name
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void An_attribute_fits_beside_its_group(bool slim, bool two)
    {
        float room = EditSearchRule.GroupColumns(slim, two).Name - 1f; float wide(string s) => Sheet.Drawn(s, slim ? 12f : 14f) * 1.35f / 1.3f * 1.06f;      // FM has them semibold
        foreach (string n in "Attacking|Defending|Fitness|Goalkeeping|Possession|Set Pieces|Tactical|Technical|Working With Youngsters|Adaptability|Authority|Determination|Motivating|Negotiating|People Management|Physiotherapy|Sports Science|Analysing Data|Judging Player Ability|Judging Player Potential|Judging Staff Ability|Tactical Knowledge|Communication|Concentration|Rushing Out (Tendency)|Free Kick Taking|Off The Ball|Pace".Split('|'))
        {
            var (text, size) = EditSearchRule.Attribute(n, room, slim, wide); float full = slim ? 12f : 14f;
            Assert.True(EditSearchRule.Takes(text, room * full / (size > 0f ? size : full), wide) <= 2, $"{n}: {text} {size}");
            Assert.True(text.Split(' ').All(w => w == "Mgmt." || n.Contains(w.TrimEnd('…')) && w.TrimEnd('…').Length >= 3), text);
            if (!slim || !two) Assert.Equal(n, text);
        }
    }
}
