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

    // whatever FM gives, at both screen shapes: each condition is drawn once, no column is longer than said, and nothing is wider than the page
    [Theory]
    [InlineData(2034f)]
    [InlineData(1456f)]
    public void Everything_is_drawn_once_and_fits(float pageW)
    {
        var rnd = new System.Random(4);
        for (int n = 0; n < 400; n++)
        {
            var counts = Enumerable.Range(0, rnd.Next(2, 7)).Select(_ => rnd.Next(1, rnd.Next(2, 45))).ToList();
            float longest = rnd.Next(90, 330);
            var fit = Fit(counts, longest, pageW, 864f);
            var cols = Columns(counts, fit);
            for (int b = 0; b < counts.Count; b++)
                Assert.Equal(Enumerable.Range(0, counts[b]), cols.SelectMany(c => c).Where(p => p.Block == b).OrderBy(p => p.From).SelectMany(p => Enumerable.Range(p.From, p.Count)));
            Assert.All(cols, c => Assert.True(c.Sum(p => p.Count) + (fit.Flows ? c.Where(p => p.From == 0).Sum(p => p == c[0] ? 1 : 2) : 0) <= fit.Rows));
            Assert.True(cols.Count <= fit.Columns || fit.Flows && fit.Scrolls);
            Assert.True(fit.Columns * fit.Col + 32f <= pageW);
            Assert.Equal(fit.High > 856f, fit.Scrolls);
        }
    }

    [Fact]
    public void A_group_has_columns_of_its_own_while_the_page_has_the_room()
    {
        var few = Fit(new[] { 7, 7, 7, 7, 7 }, 190f, 2034f, 864f);
        Assert.False(few.Flows || few.Scrolls);
        Assert.Equal(Loose, few.RowH);
        Assert.Equal(7, few.Rows);
        Assert.Equal(new[] { 7, 6 }, Columns(new[] { 13 }, few).Select(c => c[0].Count));          // about as long
        var many = Fit(new[] { 22, 18, 24, 24, 30, 2 }, 255f, 2034f, 864f);
        Assert.False(many.Flows || many.Scrolls);
        Assert.True(Fit(new[] { 22, 18, 24, 24, 30, 2 }, 255f, 1456f, 864f).Flows);
    }

    [Fact]
    public void No_heading_stands_alone_at_the_foot_of_a_column()
    {
        var counts = new[] { 22, 18, 24, 24, 30, 5 };
        var fit = Fit(counts, 255f, 1456f, 864f);
        Assert.True(fit.Flows);
        foreach (var c in Columns(counts, fit)) Assert.True(c[^1].From > 0 || c[^1].Count >= 2);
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
}
