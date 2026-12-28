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
        Assert.Equal(Fact_.TransferBudget, MenuFacts.Of("", new[] { "Transfer Budget", "Scouting Budget" }, "Transfer Budget"));
        Assert.Equal(Fact_.ScoutingBudget, MenuFacts.Of("", new[] { "Transfer Budget", "Scouting Budget" }, "Scouting Budget"));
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
        Assert.Equal("3 days", MenuFacts.Short(Fact_.NextMatch, c));
        Assert.Equal("33", MenuFacts.Short(Fact_.Players, c));
        Assert.Equal("4", MenuFacts.Short(Fact_.OnLoan, c));
        Assert.Equal("", MenuFacts.Short(Fact_.Injured, c));
        Assert.Equal("1", MenuFacts.Short(Fact_.Ending, c));
        Assert.Equal("", MenuFacts.Short(Fact_.Unread, c));           // not known
        c.Unread = 0;
        Assert.Equal("", MenuFacts.Short(Fact_.Unread, c));
        Assert.Equal("none unread", MenuFacts.Words(Fact_.Unread, c));
        c.Unread = 12;
        Assert.Equal("12", MenuFacts.Short(Fact_.Unread, c));
        Assert.Equal("12 unread", MenuFacts.Words(Fact_.Unread, c));
        Assert.Equal("£9.17M", MenuFacts.Short(Fact_.TransferBudget, c));
        Assert.Equal("", MenuFacts.Short(Fact_.TransferBudget, new MenuFacts.Club()));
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

    [Fact]
    public void ContractsWaitForThePlayersList()
    {
        // 0.10.16: FM listed the players later than the wait for silent answers, so the wait was over before it began
        var c = new MenuFacts.Contracts { Today = (2033, 10, 6) };
        Assert.False(c.Due(30));
        c.Players = 3;
        Assert.False(c.Due(30));                  // listed, not asked yet
        c.Asked(0, 30); c.Asked(1, 30);
        Assert.False(c.Due(60));                  // the third is still to be asked
        c.Asked(2, 31);
        Assert.False(c.Due(34));
        Assert.True(c.Due(36));
        c.Ends[0] = "30/6/2034"; c.Ends[1] = "30/6/2036"; c.Ends[2] = "30/6/2034";
        Assert.Equal(-1, c.Ending());             // nobody's loan is known yet
        c.Settle();
        Assert.Equal(2, c.Ending());
        Assert.False(c.Due(60));                  // once only
    }

    [Fact]
    public void ContractsLeaveOutPlayersOnLoanToUs()
    {
        var c = new MenuFacts.Contracts { Today = (2033, 10, 6), Players = 2 };
        c.Asked(0, 1); c.Asked(1, 1);
        c.OnLoan(0, "True"); c.OnLoan(1, "False");
        c.Ends[1] = "30/6/2036";
        Assert.Equal(0, c.Ending());              // the loan player's own end date is not waited for
        Assert.False(c.Due(60));                  // everybody answered
        var late = new MenuFacts.Contracts { Today = (2033, 10, 6), Players = 1 };
        late.Asked(0, 1); late.Ends[0] = "30/6/2034"; late.Settle();
        Assert.Equal(1, late.Ending());
        late.OnLoan(0, "1");                      // a yes after the wait still counts
        Assert.Equal(-1, late.Ending());
        Assert.Contains("1 players", late.Story);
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

    [Theory]
    // side menus to the right: the arrow has its own section
    [InlineData(false, true, false, true, "Hidden")]
    [InlineData(false, false, false, true, "Hidden")]       // the speech bubble
    [InlineData(false, false, true, true, "AsIs")]          // a tick
    [InlineData(false, true, true, true, "BesideArrow")]
    [InlineData(true, false, false, true, "Picture")]
    // to the left (the owner's picture of 25 Dec 20:16): the arrow stands here, and stays
    [InlineData(false, true, false, false, "AsIs")]
    [InlineData(false, true, true, false, "AsIs")]
    [InlineData(false, false, false, false, "Hidden")]
    [InlineData(false, false, true, false, "AsIs")]
    [InlineData(true, false, false, false, "AsIs")]
    public void AnArrowIsNeverHidden(bool picture, bool opens, bool ticked, bool toTheRight, string part) =>
        Assert.Equal(part, MenuFacts.LeftPart(picture, opens, ticked, toTheRight).ToString());

    // The owner 25 Dec 2026, on 0.35.0: "The first 3 times you right click a player are each different."
    [Theory]
    [InlineData(false, false, true, "Head")]     // the first right-click: FM has not said which picture it is
    [InlineData(false, true, true, "Copy")]      // it is known, FM is loading it, Outlier has it
    [InlineData(false, false, false, "None")]    // a club: a head would be wrong
    [InlineData(false, true, false, "Copy")]
    [InlineData(true, true, true, "None")]       // FM's own is drawn
    [InlineData(true, false, true, "None")]
    public void SomethingStandsWhereTheFaceComes(bool drawn, bool kept, bool person, string stands) =>
        Assert.Equal(stands, MenuFacts.StandIn(drawn, kept, person).ToString());

    [Fact]
    public void TheTitleIsTheRowWithFmsLinkWhetherOrNotItsPictureIsThere()
    {
        Assert.True(MenuFacts.HasTitle(sideMenu: false, link: true, picture: false));
        Assert.True(MenuFacts.HasTitle(false, false, true));      // what the row does can't be read: by its picture, as before
        Assert.False(MenuFacts.HasTitle(false, false, false));    // "Report": the thing's own page has no link row
        Assert.False(MenuFacts.HasTitle(true, true, true));
    }

    [Fact]
    public void AMenuIsHeldForItsFaceForAMomentOnly()
    {
        Assert.True(MenuFacts.FaceDue(title: true, picture: false, held: 0.01f));
        Assert.False(MenuFacts.FaceDue(true, true, 0.01f));
        Assert.False(MenuFacts.FaceDue(false, false, 0.01f));
        Assert.False(MenuFacts.FaceDue(true, false, 0.06f));         // 0.35.0 waited 0.11 s, for nothing
    }

    [Fact]
    public void ASideMenuSaysTheSameOnce()
    {
        const string u21 = "Available For U21 Squad";
        Assert.Equal(new[] { u21, "Until Match Fit", "For Next Match" }, MenuFacts.Shorter(new[] { u21, u21 + " Until Match Fit", u21 + " For Next Match" }));
        Assert.Null(MenuFacts.Shorter(new[] { u21, "Until Match Fit", "For Next Match" }));                    // looked at again
        Assert.Null(MenuFacts.Shorter(new[] { "Move To U21 Squad", "Move To U18 Squad", "Move To Affiliate" }));
        Assert.Null(MenuFacts.Shorter(new[] { u21, u21 + " Until Match Fit", "Move To Affiliate" }));
        Assert.Null(MenuFacts.Shorter(new[] { "Loan", "Loan Out Now", "Loan Out Later" }));                                           // one word is no sentence
        Assert.Null(MenuFacts.Shorter(new[] { u21 }));
        Assert.Null(MenuFacts.Shorter(new[] { u21, u21 + "s Only", u21 + " For Next Match" }));
    }

    [Fact]
    public void ASideMenuJoinsItsMenu()
    {
        // his picture, in units: the menu, the Squad side menu, the one of Available For Under 21s
        var menu = (12f, 9f, 295f, 417f); var squad = (309.5f, 72f, 213f, 162f); var more = (525f, 136f, 330f, 98f);
        Assert.Equal(new MenuFacts.Joint(true, 2.5f, true, true), MenuFacts.Join(menu, squad));
        Assert.Equal(new MenuFacts.Joint(true, 2.5f, true, true), MenuFacts.Join(squad, more));
        Assert.Null(MenuFacts.Join(menu, more));                          // two menus along
        // it ends lower than its menu, or starts higher: that corner stays round
        Assert.Equal(new MenuFacts.Joint(true, 2.5f, true, false), MenuFacts.Join(menu, (309.5f, 380f, 213f, 100f)));
        Assert.Equal(new MenuFacts.Joint(true, 2.5f, false, true), MenuFacts.Join(menu, (309.5f, 2f, 213f, 100f)));
        // on the left
        Assert.Equal(new MenuFacts.Joint(false, 2f, true, true), MenuFacts.Join((500f, 9f, 295f, 417f), (285f, 72f, 213f, 162f)));
        Assert.Null(MenuFacts.Join(menu, (400f, 72f, 213f, 162f)));       // elsewhere
        Assert.Null(MenuFacts.Join(menu, (309.5f, 500f, 213f, 162f)));    // below it
        Assert.Null(MenuFacts.Join(menu, (300f, 72f, 213f, 162f)));       // over it, for want of room
        Assert.Null(MenuFacts.Join(menu, (float.NaN, 0f, 0f, 0f)));       // not laid out yet
        // a frame's rounding is no new place
        var j = MenuFacts.Join(menu, squad).Value;
        Assert.True(j.Like(MenuFacts.Join(menu, (309.9f, 72.3f, 212.6f, 162f)).Value));
        Assert.False(j.Like(MenuFacts.Join(menu, (309.5f, 72f, 213f, 400f)).Value));
    }

    private static string Groups(string above) => string.Concat(MenuFacts.Lines(above.Select(c => c == '|').ToList()).Select(b => b ? '|' : '.'));

    [Theory]
    // The owner's shot of 22 Dec 01:37: name | Squad, Agreed Playing Time, Planner | Training | Transfer, Discuss, Contract |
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

    // The owner 23 Dec 19:49: "Sidebar is slow to update."
    [Fact]
    public void A_figure_stands_until_FM_gives_the_new_one()
    {
        var c = new MenuFacts.Club { Players = 33, Injured = 4, Unread = 2 };
        var s = new MenuFacts.Standing();
        s.Asked("players", 10f, () => c.Players = -1); s.Asked("injured", 10f, () => c.Injured = -1); s.Asked("unread", 10f, () => c.Unread = -1);
        c.Injured = 0; s.Said("injured");                                                   // answered
        s.Nothing("unread", 10.1f, () => c.Unread = -1);                                    // answered with nothing: a figure may follow
        Assert.False(s.Look(10.9f));
        Assert.Equal((33, 0, 2), (c.Players, c.Injured, c.Unread));
        Assert.True(s.Look(11.2f));
        Assert.Equal((33, 0, -1), (c.Players, c.Injured, c.Unread));
        s.Asked("players", 17f, () => c.Players = -1);                                      // asked again before the wait was over: a new wait
        Assert.False(s.Look(19f));
        Assert.True(s.Look(25.1f));                                                         // never answered
        Assert.Equal(-1, c.Players);
        s.Nothing("injured", 30f, () => c.Injured = -1); s.Said("injured");                 // nothing, then the figure
        Assert.False(s.Look(99f));
        Assert.Equal(0, c.Injured);
    }

    [Fact]
    public void Figures_are_read_as_soon_as_the_Continue_card_has_gone()
    {
        var r = new MenuFacts.Readings(); bool quiet = true;
        MenuFacts.Reading At(float now, bool known = true, bool card = false) { var d = r.Due(now, known, card, () => quiet); r.Begun(d, now, known, card); return d; }
        Assert.Equal(MenuFacts.Reading.All, At(0, known: false));                           // the career is loaded
        Assert.Equal(MenuFacts.Reading.None, At(1));
        r.Day(); quiet = false;
        Assert.True(r.AfterDay);
        Assert.Equal(MenuFacts.Reading.None, At(2, card: true));
        Assert.Equal(MenuFacts.Reading.Figures, At(3));                                     // at once, though FM is filling its screen
        Assert.False(r.AfterDay);
        Assert.Equal(MenuFacts.Reading.None, At(4));
        quiet = true;
        Assert.Equal(MenuFacts.Reading.All, At(5.5f));                                      // the club and the contracts in a quiet moment
        Assert.Equal(MenuFacts.Reading.None, At(60));                                       // and no more: nothing has happened
        r.Day();
        Assert.Equal(MenuFacts.Reading.Figures, At(61));                                    // a Continue right after the other
        r.Day();
        Assert.Equal(MenuFacts.Reading.None, At(61.5f, card: true));
        Assert.Equal(MenuFacts.Reading.Figures, At(62));
        Assert.Equal(MenuFacts.Reading.All, At(65));
    }

    [Fact]
    public void Days_that_go_by_for_long_are_followed_and_the_end_is_read_too()
    {
        var r = new MenuFacts.Readings();
        MenuFacts.Reading At(float now, bool card) { var d = r.Due(now, true, card, () => false); r.Begun(d, now, true, card); return d; }
        r.Begun(MenuFacts.Reading.All, 0, true, false); r.Day();
        Assert.Equal(MenuFacts.Reading.None, At(19, true));
        Assert.Equal(MenuFacts.Reading.Figures, At(21, true));
        Assert.Equal(MenuFacts.Reading.None, At(30, true));
        Assert.Equal(MenuFacts.Reading.Figures, At(31, false));
        Assert.Equal(MenuFacts.Reading.None, At(32, false));
    }

    [Fact]
    public void Figures_are_read_with_another_page_but_not_with_each_press()
    {
        var r = new MenuFacts.Readings(); int asked = 0;
        MenuFacts.Reading At(float now) { var d = r.Due(now, true, false, () => { asked++; return true; }); r.Begun(d, now, true, false); return d; }
        r.Begun(MenuFacts.Reading.All, 0, true, false);
        r.Turn(10);
        Assert.Equal(MenuFacts.Reading.None, At(10.1f));                                    // the page first
        Assert.Equal(MenuFacts.Reading.Figures, At(10.5f));
        r.Turn(11);
        Assert.Equal(MenuFacts.Reading.None, At(12));
        Assert.Equal(MenuFacts.Reading.Figures, At(14.6f));                                 // not lost, only later
        Assert.Equal(MenuFacts.Reading.None, At(50));
        Assert.Equal(0, asked);
        r.Turn(121);
        Assert.Equal(MenuFacts.Reading.All, At(122));                                       // two minutes old: the contracts too
    }

    [Fact]
    public void A_club_FM_says_nothing_about_is_asked_for_again_a_while_and_after_each_Continue()
    {
        var r = new MenuFacts.Readings(); int n = 0;
        void Pass(float from, float to) { for (float t = from; t < to; t += 0.5f) { var d = r.Due(t, false, false, () => true); if (d == MenuFacts.Reading.All) n++; r.Begun(d, t, false, false); } }
        Pass(0, 1000);
        Assert.Equal(61, n);
        r.Day(); n = 0; Pass(1000, 1003);
        Assert.Equal(1, n);
    }

    [Fact]
    public void A_figure_in_a_tab_never_touches_its_name()
    {
        Assert.Equal(0f, MenuFacts.TabGap("")); Assert.Equal(0f, MenuFacts.TabGap("4"));
        Assert.Equal(5.4, MenuFacts.TabGap("55"), 2);                                      // "Loans55" in 0.18
        Assert.True(MenuFacts.TabGap("120") > 11f);
    }

    [Fact]
    public void Contracts_are_let_go_once_they_are_counted()
    {
        var c = new MenuFacts.Contracts { Today = (2033, 10, 6), Players = 1 };
        Assert.False(c.Over(50));                                                           // not asked yet
        c.Asked(0, 10); c.OnLoan(0, "False");
        Assert.False(c.Over(20));                                                           // no end date yet
        Assert.True(c.Over(41));                                                            // given up
        c.Ends[0] = "30/6/2034";
        Assert.False(c.Over(12)); Assert.True(c.Over(15));
    }

    [Fact]
    public void Cash_in_another_currency_is_left_out()
    {
        var c = new MenuFacts.Club { Transfer = 9_170_000, Scouting = 270_000, Symbol = "€" };
        Assert.Equal("", MenuFacts.Words(Fact_.TransferBudget, c));
        c.Symbol = "£";
        Assert.Equal("£270K left", MenuFacts.Words(Fact_.ScoutingBudget, c));
    }

    // 0.19.1, the owner 23 Dec 22:34: "Message notifications need to appear/disappear instantly."
    private static int Asks(MenuFacts.MailPace p, float from, float to, bool open = false, bool card = false)
    {
        int n = 0;
        for (int i = 0; from + i / 60f < to; i++) if (p.Due(from + i / 60f, open, card)) { p.Asked(from + i / 60f); n++; }
        return n;
    }

    [Fact]
    public void TheUnreadMessagesAreAskedForManyTimesASecondAfterAPress()
    {
        var p = new MenuFacts.MailPace();
        Assert.InRange(Asks(p, 10f, 20f), 19, 21);                            // nothing going on: twice a second
        p.Stir(20f);
        Assert.InRange(Asks(p, 20f, 21.5f), 22, 31);                          // no more than a few frames late
        Assert.InRange(Asks(p, 21.6f, 31.6f), 19, 21);
        Assert.InRange(Asks(p, 40f, 50f, open: true), 80, 101);               // the messages are open: one may be read without a press
    }

    [Fact]
    public void AndSeldomWhileFmWorksThroughTheDays()
    {
        var p = new MenuFacts.MailPace();
        p.Stir(10f);
        Assert.InRange(Asks(p, 10f, 15f, open: true, card: true), 5, 6);
        p.Stir(15f);                                                          // the card went
        Assert.True(p.Due(15.02f, false, false));
    }
}
