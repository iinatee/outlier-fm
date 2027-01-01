using System;
using Xunit;

namespace Outlier.Tests;

// The owner on 0.55.0, of Back from a player's page to Individual Training: "it should bring you back to the same place in the list - outlier screens should do this throughout."
public class PagePlacesRuleTests
{
    private int _tabs, _puts; private bool _tab, _long = true;
    private PagePlacesRule Look(PagePlacesRule r, float from, float to, bool there = true, bool touched = false)
    {
        for (float t = from; t < to - 0.001f; t += 0.01f) r.Look(t, there, touched, () => { _tabs++; return _tab; }, () => { _puts++; return _long; });
        return r;
    }

    [Fact]
    public void A_list_is_put_back_before_the_page_is_shown()
    {
        var r = Look(new PagePlacesRule(0f), 0f, 0.2f, there: false); Assert.Equal(0, _puts); Assert.False(r.Through);
        r.Look(0.2f, true, false, () => false, () => { _puts++; return true; }); Assert.Equal(1, _puts); Assert.False(r.Through);      // laid out once more before it is seen
        Look(r, 0.21f, 0.27f); Assert.True(r.Through);
    }

    [Fact]
    public void A_tab_comes_first_and_has_its_time()
    {
        _tab = true; var r = Look(new PagePlacesRule(0f), 0f, 0.14f);
        Assert.Equal(1, _tabs); Assert.Equal(0, _puts); Assert.False(r.Through);
        Look(r, 0.14f, 0.25f); Assert.Equal(1, _tabs); Assert.True(r.Through);
    }

    [Fact]
    public void A_list_that_fills_late_does_not_keep_the_page_and_is_put_back_all_the_same()
    {
        _long = false; var r = Look(new PagePlacesRule(0f), 0f, 0.55f); Assert.False(r.Through);
        Look(r, 0.55f, 0.65f); Assert.True(r.Through); Assert.False(r.Over); int n = _puts;
        Look(r, 0.65f, 1f); Assert.True(_puts > n);
    }

    [Fact]
    public void Whoever_scrolls_has_the_list()
    {
        var r = Look(new PagePlacesRule(0f), 0f, 0.3f); Assert.True(r.Through); Assert.False(r.Over);
        r.Look(0.3f, true, true, () => false, () => { _puts++; return true; }); int n = _puts;
        Assert.True(r.Over); Look(r, 0.31f, 1f); Assert.Equal(n, _puts);
    }

    [Fact]
    public void It_ends_by_itself()
    {
        Assert.True(Look(new PagePlacesRule(0f), 0f, PagePlacesRule.Stands + 0.2f).Over);
        Assert.True(Look(new PagePlacesRule(0f), 0f, PagePlacesRule.Opens + 0.2f, there: false).Over);          // the page never came
        _long = false; var r = Look(new PagePlacesRule(0f), 0f, PagePlacesRule.Stands + 0.2f); Assert.False(r.Over);      // a list that is still being read
        Assert.True(Look(r, PagePlacesRule.Stands + 0.2f, PagePlacesRule.Longest + 0.2f).Over);
    }

    // By FM's own number for that visit, which Back keeps, or for what the page is about. Fixtures go to the next match, and News to today's, once the game has gone on
    [Theory]
    [InlineData("TeamIndividualTrainingTool", 3, 5, false, true)]
    [InlineData("TeamIndividualTrainingTool", 3, 3, true, true)]
    [InlineData("CalendarToolFixturesTab", 3, 3, false, true)]
    [InlineData("CalendarToolFixturesTab", 3, 4, false, false)]
    [InlineData("CalendarToolFixturesTab", 3, 4, true, false)]
    [InlineData("NewsHomeSite", 3, 4, false, false)]
    [InlineData("PortalMessagesTool", 3, 3, true, false)]
    public void Which_places_still_hold(string page, int then, int today, bool back, bool holds) => Assert.Equal(holds, PagePlacesRule.Holds(page, then, today, back));

    private static string Source(string file)
    {
        for (var d = new System.IO.DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
            if (System.IO.Path.Combine(d.FullName, "plugin", "Outlier", file) is var p && System.IO.File.Exists(p)) return System.IO.File.ReadAllText(p);
        throw new System.IO.FileNotFoundException(file);
    }

    [Fact]
    public void Every_list_of_Outliers_has_a_name_to_be_found_by() => Assert.Contains("sv.name = \"olr-list \"", Source("ClubView.cs"));

    // In the log of 0.55.0 both lists were "as it was left", and then Individual Training went to the one who is chosen, at every visit
    [Fact]
    public void Individual_Training_goes_to_the_chosen_one_only_where_no_place_is_kept()
    {
        var l = new TrainLook { Turn = 4 }; Assert.Equal(4, l.Turns);
        l.Still = 4; Assert.Equal(0, l.Turns); l.Turn++; Assert.Equal(5, l.Turns);
        Assert.Contains("L.Still = ", Source("TrainingPages.cs")); Assert.Contains("l.Turns", Source("TrainingPeople.cs")); Assert.DoesNotContain("l.Turn,", Source("TrainingPeople.cs"));
    }

    [Fact]
    public void It_is_told_of_every_way_off_a_page_and_of_every_page_that_comes()
    {
        string s = Source("PagePicture.cs");
        Assert.Equal(3, s.Split(" Places(top);").Length + s.Split(" Places(Top());").Length - 2);      // the list, whatever else FM is asked to open, Back
        Assert.Contains("PagePlaces.Came(", s); Assert.Contains("PagePlaces.Through(top)", s);
        Assert.Contains("PagePlaces.NewSave()", Source("SaveLoad.cs"));
    }
}
