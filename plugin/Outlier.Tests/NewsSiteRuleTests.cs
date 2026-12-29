using System.Linq;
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

    [Fact]
    public void The_large_ones_first_then_from_the_top_down()
    {
        var o = NewsSiteRule.Order(3, 40, 40, 40);
        Assert.Equal(3 + 10 + 5 + 5, o.Count);
        Assert.Equal(new[] { (0, 0), (0, 1), (0, 2), (1, 0), (2, 0), (3, 0), (1, 1) }, o.Take(7));
        Assert.Equal((1, 9), o.Last());
        Assert.Equal(o.Count, o.Distinct().Count());
    }

    [Fact]
    public void Only_what_there_is()
    {
        Assert.Empty(NewsSiteRule.Order(0, 0, 0, 0));
        Assert.Equal(new[] { (0, 0), (1, 0), (1, 1), (3, 0) }.OrderBy(x => x), NewsSiteRule.Order(1, 2, 0, 1).OrderBy(x => x));
    }

    [Fact]
    public void Given_up_where_it_would_be_felt()
    {
        var p = new NewsSiteRule.Pace();
        p.Took(200, true); p.Took(90, true);      // FM's templates with them
        Assert.False(p.Off); Assert.Equal(0, p.Longest);
        p.Took(60, false); Assert.False(p.Off);
        p.Took(5, false); p.Took(50, false); Assert.True(p.Off);
        Assert.Equal(5, p.Made); Assert.Equal(60, p.Longest);
    }
}
