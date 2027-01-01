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

    // The owner on 0.56.0: "Same place highlighted, not same place scrolled." In the log every visit by Back said "put back" and no word of a list: a name on a page is a link, and FM opens what it
    // leads to without a word to PanelManager.OnOpenPanelEvent, the only place it was noted in
    [Fact]
    public void A_page_that_is_left_by_a_name_on_it_is_noted_as_FM_begins_on_the_next()
    {
        string stay = Source("PageStay.cs"); int begins = stay.IndexOf("private static void Begins(", StringComparison.Ordinal), tells = stay.IndexOf("PagePicture.Begins(__instance)", StringComparison.Ordinal), broken = stay.IndexOf("if (_broken) return;", begins, StringComparison.Ordinal);
        Assert.True(begins > 0 && tells > begins && tells < broken);      // also where the page that is left isn't held
        string s = Source("PagePicture.cs"); int at = s.IndexOf("internal static void Begins(", StringComparison.Ordinal);
        s = s[at..s.IndexOf("catch (Exception x)", at, StringComparison.Ordinal)];
        Assert.Contains("Top(next)", s); Assert.Contains("Places(top);", s);
        Assert.Contains("CurrentState != 3", s);      // Training is made under Individual Training, and is at its beginning still: that is not how it was left
    }

    [Fact]
    public void A_picture_from_before_the_scrolling_is_not_shown()
    {
        (string, int) a = ("/olr-list men", 0), b = ("/olr-list traits", 0);
        bool Same((string, int)[] l, float[] at, (string, int)[] m, float[] was) => PagePlacesRule.Same(l, at, m, was);
        Assert.True(Same(new[] { a }, new[] { 300f }, new[] { a }, new[] { 301f }));
        Assert.False(Same(new[] { a }, new[] { 300f }, new[] { a }, new[] { 240f }));
        Assert.False(Same(new[] { a }, new[] { 300f }, Array.Empty<(string, int)>(), Array.Empty<float>()));      // it stood at its beginning
        Assert.False(Same(Array.Empty<(string, int)>(), Array.Empty<float>(), new[] { a }, new[] { 300f }));
        Assert.True(Same(new[] { a, b }, new[] { 300f, 20f }, new[] { b, a }, new[] { 20f, 300f }));
        Assert.Contains("!pic.Old && Fits(pic)", Source("PagePicture.cs"));
    }

    // Its rows are made as far as it is to be scrolled before the page is shown
    [Theory]
    [InlineData("/unity-content-and-vertical-scroll-container/olr-list men individual name/olr-view", "olr-list men individual name", true)]
    [InlineData("/unity-content-and-vertical-scroll-container/olr-list men individual name", "olr-list men individual name", true)]
    [InlineData("/unity-content-and-vertical-scroll-container/olr-list men individual name", "olr-list men individual", false)]
    [InlineData("/Body", "", false)]
    public void Which_list_a_place_is(string place, string list, bool its)
    {
        Assert.Equal(its, PagePlacesRule.In(place, list));
        Assert.Contains("PagePlaces.Ahead(sv.name)", Source("ClubView.cs"));
    }

    [Fact]
    public void It_is_told_of_every_way_off_a_page_and_of_every_page_that_comes()
    {
        string s = Source("PagePicture.cs");
        Assert.Equal(4, s.Split(" Places(top);").Length + s.Split(" Places(Top());").Length - 2);      // the list, whatever else FM is asked to open, Back, and what FM opens unasked
        Assert.Contains("PagePlaces.Came(", s); Assert.Contains("PagePlaces.Through(top)", s);
        Assert.Contains("PagePlaces.NewSave()", Source("SaveLoad.cs"));
    }
}
