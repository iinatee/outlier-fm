using Outlier;
using Xunit;

public class GoalRuleTests
{
    private static GoalRule Side() { var r = new GoalRule(); foreach (int n in new[] { 4, 9, 10 }) { r.See(true, n, 0, 0, 0); r.See(false, n, 0, 0, 0); } return r; }

    [Fact]
    public void The_defender_on_the_pop_up_gives_way_to_the_one_with_the_goal()
    {
        var r = Side(); Assert.Equal(0, r.Scorer(true, 4, 10));
        r.See(true, 9, 1, 0, 11); r.See(true, 10, 0, 1, 11); r.See(false, 10, 1, 0, 11);
        Assert.Equal(9, r.Scorer(true, 4, 12)); Assert.Equal(10, r.Helper(true, 12));
    }

    [Fact]
    public void A_name_that_is_right_stays()
    { var r = Side(); r.See(true, 9, 1, 0, 11); r.See(true, 4, 1, 0, 12); Assert.Equal(9, r.Scorer(true, 9, 13)); Assert.Equal(4, r.Scorer(true, 4, 13)); Assert.Equal(0, r.Scorer(true, 10, 13)); }

    [Fact]
    public void A_goal_of_before_says_nothing_about_this_one()
    {
        var r = Side(); r.See(true, 9, 1, 0, 11); r.Told(true); Assert.Equal(0, r.Scorer(true, 4, 12));
        r.See(true, 10, 1, 0, 20); Assert.Equal(0, r.Scorer(true, 4, 21 + GoalRule.Fresh)); Assert.Equal(10, r.Scorer(true, 4, 21));
        r.See(true, 10, 0, 0, 22); Assert.Equal(0, r.Scorer(true, 4, 23));
    }

    [Fact]
    public void Goals_there_when_the_match_is_first_read_are_not_new()
    { var r = new GoalRule(); r.See(true, 9, 2, 1, 5); Assert.Equal(0, r.Scorer(true, 4, 6)); r.See(true, 9, double.NaN, double.NaN, 7); r.See(true, 9, 2, 1, 8); Assert.Equal(0, r.Scorer(true, 4, 9)); }
}
