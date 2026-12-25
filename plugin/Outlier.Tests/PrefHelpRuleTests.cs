using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Outlier.Tests;

// The line at the foot of Preferences: whose name, and whose explanation (PrefHelpRule.cs)
public class PrefHelpRuleTests
{
    private sealed class N { public string Is = ""; public N Up; public List<N> In = new(); }
    private sealed class Tree : PrefHelpRule.ITree<N>
    {
        public N Parent(N e) => e.Up;
        public List<N> Names(N e) => All(e).Where(n => n.Is.StartsWith("name")).ToList();
        public List<N> Abouts(N e) => All(e).Where(n => n.Is.StartsWith("about")).ToList();
        private static IEnumerable<N> All(N e) => e.In.SelectMany(All).Prepend(e);
    }
    private static N Of(string s, params N[] of) { var n = new N { Is = s, In = of.ToList() }; foreach (var k in of) k.Up = n; return n; }
    private static N Row(string n, bool about = true) => Of("row " + n, about ? Of("says", Of("name " + n), Of("about " + n)) : Of("says", Of("name " + n)), Of("control " + n, Of("button " + n)));
    private static IEnumerable<N> Under(N e) => e.In.SelectMany(Under).Prepend(e);
    private static (string, string) Say(N page, string at) { var (n, a) = PrefHelpRule.Of(new Tree(), Under(page).First(x => x.Is == at), page); return (n?.Is, a?.Is); }

    [Fact]
    public void The_whole_row_says_its_own()
    {
        var page = Of("page", Of("group", Row("a"), Row("b")), Of("group two", Row("c")));
        foreach (string at in new[] { "name a", "about a", "row a", "control a", "button a" }) Assert.Equal(("name a", "about a"), Say(page, at));
        Assert.Equal(("name c", "about c"), Say(page, "button c"));
    }

    [Fact]
    public void A_row_without_one_does_not_get_its_neighbours()
    {
        var page = Of("page", Of("group", Row("a"), Row("b", false)), Of("group two", Row("c")));
        foreach (string at in new[] { "name b", "row b", "button b" }) Assert.Equal(("name b", null), Say(page, at));
    }

    [Fact]
    public void One_line_for_all_the_rows_of_a_group_is_each_rows()
    {
        var page = Of("page", Of("group", Of("about both"), Row("a", false), Row("b", false)), Of("group two", Row("c")));
        Assert.Equal(("name a", "about both"), Say(page, "button a")); Assert.Equal(("name b", "about both"), Say(page, "button b"));
    }

    [Fact]
    public void Between_the_groups_nothing_of_several_is_picked()
    {
        var page = Of("page", Of("group", Row("a")), Of("space"), Of("group two", Row("c")));
        Assert.Null(Say(page, "space").Item2);
    }
}
