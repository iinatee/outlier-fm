using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;

public class HubRuleTests
{
    private const string Pre = "ScalableBindableGridLayoutElement";
    private static readonly string[] Parts = { "_KeyFindings", "_LastMatch", "_TeamAnalysis", "_PlayerAnalytics", "_FormationAnalysis", "_GoalAnalysis", "_SetPieceAnalysis" };

    // FM's switch: a part is added when its tab is first opened. Every order of first opening, and from each tab to each other one.
    [Fact]
    public void The_tab_is_right_in_every_order_of_opening_and_going_back_and_forth()
    {
        foreach (var order in Orders(Enumerable.Range(0, 7).ToList()))
        {
            var inside = new List<string>();
            foreach (int tab in order)
            {
                inside.Add(Pre + Parts[tab]);
                for (int place = 0; place < inside.Count; place++)
                    Assert.Equal(order[place], HubRule.Tab(inside[place], place));
            }
        }
    }

    [Fact]
    public void Nathans_second_visit_in_0_17()      // Key Findings, Team, Player, Last Match: "asked for page 2, FM shows 1"
    {
        Assert.Equal(2, HubRule.Tab(Pre + "_TeamAnalysis", 1));
        Assert.Equal(3, HubRule.Tab(Pre + "_PlayerAnalytics", 2));
        Assert.Equal(1, HubRule.Tab(Pre + "_LastMatch", 3));
        Assert.Equal(4, HubRule.Tab("something new of FM's", 4));
        Assert.Equal(4, HubRule.Tab(null, 4));
    }

    [Theory]
    [InlineData(28, 6, false)]      // a fresh copy says all are on while FM lists its own six: nobody selected them
    [InlineData(28, 25, true)]      // all selected, three have nothing to show
    [InlineData(0, 6, false)]
    [InlineData(10, 10, true)]
    [InlineData(10, -1, false)]
    public void Switches_count_only_where_they_fit_FMs_list(int on, int listed, bool fits) => Assert.Equal(fits, HubRule.Fits(on, listed));

    [Theory]
    [InlineData(0, 28, 6, true)]
    [InlineData(28, 28, 6, true)]
    [InlineData(28, 28, 25, false)]
    [InlineData(7, 28, 7, false)]
    [InlineData(28, 28, -1, false)]
    [InlineData(28, 28, 0, false)]     // FM has only just begun with the page
    public void FMs_own_set_is_known(int on, int all, int listed, bool own) => Assert.Equal(own, HubRule.Own(on, all, listed));

    private static IEnumerable<List<int>> Orders(List<int> left)
    {
        if (left.Count == 0) { yield return new(); yield break; }
        foreach (int t in left) foreach (var rest in Orders(left.Where(x => x != t).ToList())) { rest.Insert(0, t); yield return rest; }
    }

    // Three graphs on the page, a zone map among them whose tile reads "Team Analytics"; FM's 28 switches all still say on.
    [Fact]
    public void StaleSwitchesTickNothingThatIsNotOnThePage()
    {
        var names = Enumerable.Range(0, 28).Select(i => "graph " + i).ToArray();
        var shown = new HashSet<string> { "graph 3", "graph 9", "team analytics" };
        bool fits = HubRule.Fits(28, 3);
        Assert.Equal(new[] { "graph 3", "graph 9" }, names.Where(n => HubRule.Ticked(true, shown.Contains(n), true, true, fits)));
        // believable switches still tell which the third is
        Assert.Equal(new[] { "graph 3", "graph 9", "graph 20" },
            names.Where(n => HubRule.Ticked(true, shown.Contains(n), true, n is "graph 3" or "graph 9" or "graph 20", HubRule.Fits(3, 3))));
        // and before the page is read they are all there is
        Assert.True(HubRule.Ticked(false, false, false, true, false));
    }
}
