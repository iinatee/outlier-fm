using Xunit;

namespace Outlier.Tests;

public class StillRuleTests
{
    private const float Frame = 1f / 60f;

    // One list, its names after two frames, its boxes after two more: seen once, when all of it is there
    [Fact]
    public void Rows_are_seen_once_they_say_the_same_for_two_frames()
    {
        var r = new StillRule(); float t = 5f;
        Assert.True(r.Comes(t));
        string[] says = { null, null, "Age", "Age", "Age 15", "Age 15", "Age 15" };
        for (int i = 0; i < says.Length; i++)
        {
            Assert.True(r.Still);
            Assert.Equal(i == says.Length - 1, r.Goes(t += Frame, says[i], says[i] != null));
        }
        Assert.False(r.Up); Assert.False(r.Still); Assert.True(r.Whole); Assert.Equal(7, r.Took); Assert.Equal(1, r.Lists);
    }

    // FM's list and then ours, or the same one without an attribute: one change
    [Fact]
    public void A_second_list_while_it_lasts_is_part_of_it()
    {
        var r = new StillRule();
        Assert.True(r.Comes(1f));
        Assert.False(r.Goes(1.02f, "a", true)); Assert.False(r.Goes(1.03f, "a", true));
        Assert.False(r.Comes(1.04f));
        Assert.False(r.Goes(1.05f, "a", true)); Assert.False(r.Goes(1.06f, "a", true)); Assert.True(r.Goes(1.07f, "a", true));
        Assert.Equal(2, r.Lists);
        Assert.True(r.Comes(2f));                                   // and the next one begins anew
        Assert.Equal(1, r.Lists);
    }

    [Fact]
    public void A_name_that_never_comes_holds_it_up_for_a_third_of_a_second()
    {
        var r = new StillRule(); float t = 1f; int n = 0;
        r.Comes(t);
        while (!r.Goes(t += Frame, null, false)) Assert.True(++n < 60);
        Assert.InRange(t, 1.34f, 1.38f); Assert.False(r.Whole);
    }

    // A + held: never whole. Seen as it is after a while, and no new picture of half a row
    [Fact]
    public void List_after_list_is_seen_after_a_while_until_rows_were_whole_once()
    {
        var r = new StillRule(); float t = 0f; int begun = 0, still = 0;
        for (int i = 0; i < 240; i++, t += Frame) { if (i % 3 == 0 && r.Comes(t)) begun++; r.Goes(t, i % 3 == 0 ? null : "Age", i % 3 != 0); if (r.Still) still++; }
        Assert.Equal(1, begun); Assert.InRange(still * Frame, StillRule.InAll - 0.1f, StillRule.InAll + 0.1f); Assert.True(r.Up);
        for (int i = 0; i < 4; i++) r.Goes(t += Frame, "Age 15", true);
        Assert.False(r.Up); Assert.True(r.Whole); Assert.True(r.Comes(t));
    }

    [Theory]
    [InlineData(200f, false, 400f, 0f, 200f)]                       // FM's begins at its top: back to where it stood
    [InlineData(200f, false, 120f, 0f, 120f)]                       // fewer rows now
    [InlineData(0f, true, 400f, 0f, 400f)]                          // the one just added is the last
    [InlineData(200f, false, 400f, 200.4f, null)]                   // there already
    [InlineData(200f, false, -30f, 0f, null)]                       // all of them have room
    [InlineData(0f, true, -30f, 0f, null)]
    public void The_list_stands_where_it_stood_or_shows_the_new_one(float stood, bool added, float room, float at, float? to) => Assert.Equal(to, StillRule.Place(stood, added, room, at));
}
