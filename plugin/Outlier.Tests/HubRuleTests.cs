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
    public void The_owners_second_visit_in_0_17()      // Key Findings, Team, Player, Last Match: "asked for page 2, FM shows 1"
    {
        Assert.Equal(2, HubRule.Tab(Pre + "_TeamAnalysis", 1));
        Assert.Equal(3, HubRule.Tab(Pre + "_PlayerAnalytics", 2));
        Assert.Equal(1, HubRule.Tab(Pre + "_LastMatch", 3));
        Assert.Equal(4, HubRule.Tab("something new of FM's", 4));
        Assert.Equal(4, HubRule.Tab(null, 4));
    }

    private static IEnumerable<List<int>> Orders(List<int> left)
    {
        if (left.Count == 0) { yield return new(); yield break; }
        foreach (int t in left) foreach (var rest in Orders(left.Where(x => x != t).ToList())) { rest.Insert(0, t); yield return rest; }
    }
}
