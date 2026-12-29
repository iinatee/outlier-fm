using Outlier;
using Xunit;

public class NewsSiteRuleTests
{
    [Theory]
    [InlineData("NewsHomeSite", true)]
    [InlineData("NewsForYouSite", true)]
    [InlineData("NewsTransfersHubSite", true)]
    [InlineData("PortalMessagesTool", false)]
    [InlineData("BreakingNews", false)]
    [InlineData("NewsItemCard", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Only_the_pages_of_news(string name, bool page) => Assert.Equal(page, NewsSiteRule.Page(name));

    [Fact]
    public void A_picture_of_another_days_stories_is_not_shown()
    {
        Assert.True(NewsSiteRule.Old("NewsHomeSite", 3, 4));
        Assert.False(NewsSiteRule.Old("NewsHomeSite", 4, 4));
        Assert.False(NewsSiteRule.Old("SquadScreen", 3, 4));         // every other page as before
    }

    [Fact]
    public void Whole_once_every_picture_has_come()
    {
        var w = new NewsSiteRule.Wait();
        Assert.False(w.Seen(0, 0));          // nothing laid out yet
        Assert.False(w.Seen(20, 20));        // the rows are there, their pictures on their way
        Assert.False(w.Seen(60, 12));
        Assert.False(w.Seen(60, 0));         // the last has come in this frame
        Assert.True(w.Seen(60, 0));
        Assert.Equal(60, w.All); Assert.Equal(20, w.Most);
    }

    [Fact]
    public void More_rows_begin_the_look_anew()
    {
        var w = new NewsSiteRule.Wait();
        Assert.False(w.Seen(30, 0));
        Assert.False(w.Seen(60, 0));
        Assert.True(w.Seen(60, 0));
        Assert.False(w.Seen(61, 1));         // one more came after all
        Assert.False(w.Seen(61, 0));
        Assert.True(w.Seen(61, 0));
    }

    [Fact]
    public void A_page_without_pictures_is_not_kept()
    {
        var w = new NewsSiteRule.Wait();
        w.Seen(0, 0);
        Assert.True(w.Seen(0, 0));
    }
}
