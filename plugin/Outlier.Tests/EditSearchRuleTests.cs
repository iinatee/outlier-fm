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
        var list = new[] { "Wage", "Age", "Goals", "On Shortlist", "Assists" };
        var b = Sort(list, G("Wage,Age", "Age", "Goals,Assists", null, null));
        Assert.Equal(new[] { "Overview", "Performance", "Other" }, b.Select(x => x.Head));
        Assert.Equal(new[] { "Age", "Wage" }, b[0].Items.Select(i => i.Name));                 // by name
        Assert.Equal(new[] { 0, 1, 2, 3, 4 }, b.SelectMany(x => x.Items).Select(i => i.At).OrderBy(i => i));
        Assert.All(b.SelectMany(x => x.Items), i => Assert.Equal(i.Name, list[i.At]));              // the place a press sends
    }

    [Fact]
    public void Fms_own_list_opens_when_the_groups_or_the_names_are_wanting()
    {
        var list = new[] { "a", "b", "c", "d" };
        bool Of(string[] l, IReadOnlyList<string>[] g) => Good(l, Sort(l, g));
        Assert.True(Of(list, G("a", "b", null, null, null)));                     // half of them in two groups
        Assert.False(Of(list, G("a,b,c,d", null, null, null, null)));             // one group is no sorting
        Assert.False(Of(list, G("a", null, null, null, null)));
        Assert.False(Of(list, G(null, null, null, null, null)));
        Assert.False(Of(new[] { "a", "", "c", "d" }, G("a,c", "d", null, null, null)));   // one that can't be named can't be left out
        Assert.False(Of(new string[0], G("a", "b", null, null, null)));
    }

    private static List<IReadOnlyList<float>> Of(float wide, params int[] counts) => counts.Select(c => (IReadOnlyList<float>)Enumerable.Repeat(wide, c).ToList()).ToList();
    private static int Used(Shape fit, List<Part> c) => c.Sum(p => p.Count) + (fit.Flows ? c.Where(p => p.From == 0).Sum(p => p == c[0] ? 1 : 2) : 0);

    // whatever FM gives, at both screen shapes: each condition is drawn once, whole, no column is longer than said, and nothing is wider than the page
    [Theory]
    [InlineData(2034f)]
    [InlineData(1456f)]
    public void Everything_is_drawn_once_and_fits(float pageW)
    {
        var rnd = new System.Random(4);
        for (int n = 0; n < 400; n++)
        {
            var names = Enumerable.Range(0, rnd.Next(2, 7)).Select(_ => (IReadOnlyList<float>)Enumerable.Range(0, rnd.Next(1, rnd.Next(2, 140))).Select(_ => (float)rnd.Next(30, 320)).ToList()).ToList();
            var fit = Fit(names, pageW, 864f);
            Assert.Equal(fit.Cols.Count, fit.Widths.Length);
            for (int b = 0; b < names.Count; b++)
                Assert.Equal(Enumerable.Range(0, names[b].Count), fit.Cols.SelectMany(c => c).Where(p => p.Block == b).OrderBy(p => p.From).SelectMany(p => Enumerable.Range(p.From, p.Count)));
            for (int c = 0; c < fit.Cols.Count; c++)
                foreach (var p in fit.Cols[c]) for (int i = p.From; i < p.From + p.Count; i++) Assert.True(names[p.Block][i] * fit.Text / Size + Beside <= fit.Widths[c] + 0.01f);
            Assert.All(fit.Cols, c => Assert.True(Used(fit, c) <= fit.Rows));
            Assert.True(fit.Wide <= pageW);
            Assert.Equal(fit.High > 856f, fit.Scrolls);
        }
    }

    [Fact]
    public void A_group_has_columns_of_its_own_while_the_page_has_the_room()
    {
        var few = Fit(Of(140f, 7, 7, 7, 7, 7), 2034f, 864f);
        Assert.False(few.Flows || few.Scrolls);
        Assert.Equal(Loose, few.RowH);
        Assert.Equal(7, few.Rows);
        Assert.Equal(5, few.Cols.Count);
        Assert.Equal(new[] { 8, 7 }, Fit(Of(140f, 15), 2034f, 864f).Cols.Select(c => c[0].Count));          // about as long
        Assert.False(Fit(Of(150f, 22, 18, 24, 24, 30, 2), 2034f, 864f).Flows);
        Assert.True(Fit(Of(240f, 22, 18, 24, 24, 30, 2), 1456f, 864f).Flows);
    }

    [Fact]
    public void No_heading_stands_alone_at_the_foot_of_a_column()
    {
        var fit = Fit(Of(240f, 22, 18, 24, 24, 30, 5), 1456f, 864f);
        Assert.True(fit.Flows);
        foreach (var c in fit.Cols) Assert.True(c[^1].From > 0 || c[^1].Count >= 2);
    }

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
    public void After_clear_all_the_panel_forgets_what_was_picked()          // Nathan 23 Dec 2026, on 0.15: "the previously picked positions return"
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

    [Fact]
    public void All_of_fms_conditions_stand_on_his_page_without_a_scroll_bar()          // his log of 0.15: 19, 37, 18, 16 and 129 in FM's groups
    {
        var rnd = new System.Random(7);
        var names = new[] { 19, 37, 18, 16, 129, 4 }.Select(c => (IReadOnlyList<float>)Enumerable.Range(0, c).Select(_ => (float)rnd.Next(40, 215)).ToList()).ToList();
        var fit = Fit(names, 2034f, 864f);
        Assert.False(fit.Scrolls);
        Assert.Equal(223, fit.Cols.Sum(c => c.Sum(p => p.Count)));
        Assert.Equal(223, Fit(names, 1456f, 864f).Cols.Sum(c => c.Sum(p => p.Count)));
    }
}
