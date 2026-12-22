using System.Linq;
using System.Collections.Generic;
using Outlier;
using Xunit;
using Fact_ = Outlier.MenuFacts.Fact;

public class MenuFactsTests
{
    private static readonly string[] Squad = { "Overview", "First Team", "Roda JC Kerkrade B", "Dynamics", "Loans", "Youth Setup" };
    private static readonly string[] Side = { "First Team", "Tactics", "Medical Centre", "Fixture Schedule" };
    private static readonly string[] Recruit = { "Overview", "Player Database", "Scouting", "Planner" };

    [Fact]
    public void RowsAreToldApartByTheirMenu()
    {
        Assert.Equal(Fact_.Players, MenuFacts.Of("", Squad, "First Team"));
        Assert.Equal(Fact_.None, MenuFacts.Of("First Team", Side, "First Team"));
        Assert.Equal(Fact_.None, MenuFacts.Of("", Squad, "Overview"));
        Assert.Equal(Fact_.TransferBudget, MenuFacts.Of("", Recruit, "Overview"));
        Assert.Equal(Fact_.Injured, MenuFacts.Of("First Team", Side, "Medical Centre"));
        Assert.Equal(Fact_.None, MenuFacts.Of("Roda JC Kerkrade B", Side, "Medical Centre"));
        Assert.Equal(Fact_.Ending, MenuFacts.Of("Planner", new[] { "Squad Planner", "Contracts" }, "Contracts"));
    }

    [Fact]
    public void UnknownFiguresShowNothing()
    {
        var c = new MenuFacts.Club();
        foreach (Fact_ f in System.Enum.GetValues(typeof(Fact_))) Assert.Equal("", MenuFacts.Words(f, c));
    }

    [Fact]
    public void Words()
    {
        var c = new MenuFacts.Club { Players = 33, OnLoan = 4, Injured = 0, Ending = 1, Opponent = "FC Groningen", When = "In 3 days", Transfer = 9_170_000, Scouting = 270_000, Symbol = "£" };
        Assert.Equal("33 players", MenuFacts.Words(Fact_.Players, c));
        Assert.Equal("4 out", MenuFacts.Words(Fact_.OnLoan, c));
        Assert.Equal("none injured", MenuFacts.Words(Fact_.Injured, c));
        Assert.Equal("1 ends this season", MenuFacts.Words(Fact_.Ending, c));
        Assert.Equal("FC Groningen in 3 days", MenuFacts.Words(Fact_.NextMatch, c));
        Assert.Equal("£9.17M to spend", MenuFacts.Words(Fact_.TransferBudget, c));
    }

    [Fact]
    public void ContractsEndingThisSeason()
    {
        var oct = (2033, 10, 6);
        Assert.Equal(2, MenuFacts.EndingThisSeason(new[] { "30/6/2034", "30/6/2036", "31/12/2033" }, oct));
        Assert.Equal(-1, MenuFacts.EndingThisSeason(new[] { "30/6/2034", "" }, oct));
        Assert.Equal(-1, MenuFacts.EndingThisSeason(new[] { "30/6/2034" }, (0, 0, 0)));
        Assert.Equal(-1, MenuFacts.EndingThisSeason(new string[0], oct));
    }

    private static readonly string[] Wages = { "£20,500 p/w", "£28,000 p/w", "£36,500 p/w", "£46,000 p/w", "£57,000 p/w" };

    [Fact]
    public void WageList()
    {
        Assert.True(MenuFacts.IsMoney(Wages));
        Assert.True(MenuFacts.IsMoney(new[] { "£100K", "£1.2M", "£2M" }));
        Assert.False(MenuFacts.IsMoney(new[] { "Overall", "Home Record", "Last 5 Games" }));
        Assert.False(MenuFacts.IsMoney(new[] { "5 years", "4 years", "3 years" }));
        Assert.False(MenuFacts.IsMoney(new[] { "10%", "20%", "30%" }));
        Assert.Equal(2, MenuFacts.Same(Wages, "36500"));
        Assert.Equal(2, MenuFacts.Same(Wages, "£36,500 p/w"));
        Assert.Equal(-1, MenuFacts.Same(Wages, "36600"));
        Assert.Equal(3, MenuFacts.Nearest(Wages, "£45.5K p/w"));
        Assert.Equal(-1, MenuFacts.Nearest(Wages, "£2.4M p/a"));
        Assert.Equal(-1, MenuFacts.Nearest(Wages, "£90K p/w"));
        Assert.Equal(-1, MenuFacts.Nearest(new[] { "£100K", "£1.2M", "£2M" }, "£45.5K p/w"));
        Assert.Equal("£45.5K", MenuFacts.Bare("£45.5K p/w"));
        Assert.Equal("£45.5K", MenuFacts.Bare("£45.5K"));
    }

    [Fact]
    public void Reasons()
    {
        Assert.Equal("Already in the offer", MenuFacts.Reason("Already in the offer."));
        Assert.Equal("", MenuFacts.Reason("FM.UI.Something"));
        Assert.Equal("", MenuFacts.Reason(null));
        Assert.Equal("", MenuFacts.Reason(new string('a', 61)));
    }

    [Fact]
    public void Headings()
    {
        var club = new[] { "Ajax Overview", "AFC Ajax Squad", "News" };
        Assert.Equal("AJAX", MenuFacts.Heading("Ajax", false, club));
        Assert.Equal("GILBERTO", MenuFacts.Heading("Gilberto", true, new[] { "Overview" }));
        Assert.Equal("", MenuFacts.Heading("Good", false, new[] { "Overview", "Goodbye" }));
        Assert.Equal("", MenuFacts.Heading("7", true, club));
        Assert.Equal("", MenuFacts.Heading("News", false, club));   // a row's whole name is not a name inside a row
    }

    private static string Groups(string above) => string.Concat(MenuFacts.Lines(above.Select(c => c == '|').ToList()).Select(b => b ? '|' : '.'));

    [Theory]
    // Nathan's shot of 22 Dec 01:37: name | Squad, Agreed Playing Time, Planner | Training | Transfer, Discuss, Contract |
    // Report | Interaction | Misc, In-Game Editor
    [InlineData(".|..||..|||.", ".|..|...|...")]
    [InlineData(".....", ".....")]                 // his side menu: no lines, none added
    [InlineData(".|.|.", ".|.|.")]
    [InlineData(".||.", ".|..")]
    [InlineData("..|.|", "..|..")]                 // the last row alone joins the group before
    [InlineData(".|", ".|")]
    [InlineData("|...", "....")]                   // nothing above the first row
    [InlineData("", "")]
    public void Lines(string fm, string ours)
    {
        Assert.Equal(ours, Groups(fm));
        Assert.Equal(ours, Groups(ours));          // looked at again: the same
    }

    [Theory]
    [InlineData("Available For B Team...", "Available For B Team")]
    [InlineData("Available For Under 19s \u2026", "Available For Under 19s")]
    [InlineData("Move To Affiliate", null)]
    [InlineData("...", null)]
    [InlineData(null, null)]
    public void NoDots(string a, string b) => Assert.Equal(b, MenuFacts.NoDots(a));

    [Theory]
    [InlineData("Distance/90 Minutes", "Distance/90")]
    [InlineData("Distance", null)]
    [InlineData("/90 Minutes", null)]
    [InlineData(null, null)]
    public void Per90(string a, string b) => Assert.Equal(b, MenuFacts.Per90(a));

    [Fact]
    public void A_new_reading_keeps_the_last_figures_until_it_has_its_own()
    {
        var last = new MenuFacts.Club { Players = 33, Injured = 4, Transfer = 9_170_000, Symbol = "£" };
        var now = new MenuFacts.Club { Injured = 0 };
        Assert.Equal("33 players", MenuFacts.Words(Fact_.Players, now, last));
        Assert.Equal("none injured", MenuFacts.Words(Fact_.Injured, now, last));
        Assert.Equal("", MenuFacts.Words(Fact_.Players, now, null));
    }

    [Fact]
    public void Cash_in_another_currency_is_left_out()
    {
        var c = new MenuFacts.Club { Transfer = 9_170_000, Scouting = 270_000, Symbol = "€" };
        Assert.Equal("", MenuFacts.Words(Fact_.TransferBudget, c));
        c.Symbol = "£";
        Assert.Equal("£270K left", MenuFacts.Words(Fact_.ScoutingBudget, c));
    }
}
