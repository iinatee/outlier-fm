using System.Linq;
using Outlier;
using Xunit;

public class HandRuleTests
{
    private static HandRule.Role Of(string classes, bool idle = false) => HandRule.Of(classes.Split(' ').Contains, () => idle);

    [Theory]
    [InlineData("sibutton navigatable HasSIClickable")]                 // FM's button
    [InlineData("HasSIClickable cell-medium navigatable-no-cursor")]    // a link, a choice in a list
    [InlineData("unity-base-field unity-toggle radio-toggle")]
    [InlineData("unity-button")]
    public void What_takes_a_click_has_the_hand(string classes) => Assert.Equal(HandRule.Role.Clicks, Of(classes));

    [Theory]
    [InlineData("sitext body-md")]
    [InlineData("sitext sitext-hover-cursor")]                          // FM's hand class says nothing about a click
    [InlineData("")]
    public void The_rest_leaves_it_to_what_is_above(string classes) => Assert.Equal(HandRule.Role.None, Of(classes));

    [Fact]
    public void A_tile_that_opens_nothing_takes_no_click() => Assert.Equal(HandRule.Role.None, Of("sibutton HasSIClickable", idle: true));

    [Fact]
    public void The_tab_that_is_open_keeps_the_arrow() => Assert.Equal(HandRule.Role.Current, Of("HasSIClickable navigation-tab-default-default--active-true"));

    [Fact]
    public void Idle_is_only_asked_of_what_takes_clicks() => HandRule.Of(_ => false, () => throw new System.Exception("asked"));

    [Fact]
    public void Menus_on_the_panels_root_are_outside_FMs_styles()
    {
        Assert.True(HandRule.Outside("olr-marks-menu")); Assert.True(HandRule.Outside("olr-key-panel"));
        Assert.False(HandRule.Outside("root")); Assert.False(HandRule.Outside(null));
    }
}
