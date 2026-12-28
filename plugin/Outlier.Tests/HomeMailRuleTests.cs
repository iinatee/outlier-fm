using Outlier;
using Xunit;

// 0.48.0: six messages came in the night, and the list on Home stood half-way down
public class HomeMailRuleTests
{
    [Fact] public void New_messages_bring_the_list_to_the_top()
    {
        var r = new HomeMailRule();
        Assert.False(r.Look(true, false, 640f, 0f));                                       // where the user left it
        r.Came();
        Assert.True(r.Look(true, true, 640f, 1f)); Assert.False(r.Look(true, true, 0f, 1.3f)); Assert.True(r.Due);
        Assert.True(r.Look(true, false, 640f, 3f));                                        // FM puts it back as the list is made anew
        Assert.False(r.Look(true, false, 0f, 3.3f)); Assert.False(r.Look(true, false, 0f, 4.9f)); Assert.False(r.Due);
        Assert.False(r.Look(true, false, 300f, 6f));
    }

    [Fact] public void It_waits_until_Home_is_looked_at()
    {
        var r = new HomeMailRule(); r.Came();
        for (float t = 0f; t < 60f; t += 0.3f) Assert.False(r.Look(false, false, 0f, t));
        Assert.True(r.Due); Assert.False(r.Look(true, false, -1f, 61f)); Assert.True(r.Look(true, false, 500f, 61.3f));
    }

    [Fact] public void Who_scrolls_it_keeps_their_place_until_they_leave_or_go_on()
    {
        var r = new HomeMailRule();
        r.Look(true, false, 0f, 0f); r.Hand(); r.Came();
        Assert.False(r.Look(true, false, 300f, 1f)); Assert.False(r.Due);                   // a message came while they read on
        r.Came(); Assert.True(r.Look(true, true, 300f, 5f));                               // the next night
        r.Look(true, false, 0f, 6f); r.Hand();
        Assert.False(r.Look(true, false, 200f, 6.3f)); Assert.False(r.Due);
        r.Look(false, false, 200f, 8f); r.Came(); Assert.True(r.Look(true, false, 200f, 9f));       // away and back again
    }

    [Fact] public void FM_is_not_fought_for_ever()
    {
        var r = new HomeMailRule(); r.Came(); int n = 0;
        for (float t = 0f; t < 60f; t += 0.3f) if (r.Look(true, false, 640f, t)) n++;
        Assert.Equal(HomeMailRule.Most, n); Assert.False(r.Due);
    }
}
