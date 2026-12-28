using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Outlier.Tests;

// The transfer activity screen's facts (OfferRule, RecruitRule) and when the reading behind Targets is made again (RecruitWhen).
public class OfferRuleTests
{
    private static readonly Named Us = new("Our Club");
    private static OfferRule.Raw R(string id, string who, string buyer, string seller, bool listedIn, string fee = "\u00a31M", int code = 1, bool answer = false)
    {
        var r = new OfferRule.Raw(3) { ListedIn = listedIn };
        r.D.Id = id; r.D.Fee = fee; r.D.Code = code; r.D.Answer = answer; r.D.P.Id = who == "" ? "" : "p" + who; r.D.P.P.Name = who;
        r.Buyer.Name = buyer; r.Seller.Name = seller;
        return r;
    }
    private static List<Dealing> From(params OfferRule.Raw[] l) => OfferRule.From(l, Us, new Purse(), i => i == 2);

    // The owner 23 Dec 04:50: "Why is the same player listed both in and out?" FM has his bid in both of its lists
    [Fact]
    public void A_bid_in_both_of_fms_lists_is_one_offer_and_goes_in()
    {
        foreach (string id in new[] { "77", "" })
        {
            var l = From(R(id, "Bram Dekker", "Our Club", "Slavia Brno", true), R(id, "Bram Dekker", "Our Club", "Slavia Brno", false));
            var d = Assert.Single(l);
            Assert.True(d.In); Assert.Equal("Slavia Brno", d.Club.Name);
        }
        var o = Assert.Single(From(R("5", "Juan Laan", "Kirkford Town", "Our Club", true)));       // ours, though listed as one coming in
        Assert.False(o.In); Assert.Equal("Kirkford Town", o.Club.Name);
    }

    [Fact]
    public void Fms_own_word_on_whose_club_it_is_comes_before_the_name()
    {
        var r = R("1", "A", "Our Club", "Our Club", true); r.WeBuy = false; r.WeSell = true;       // a namesake
        Assert.False(Assert.Single(From(r)).In);
        var none = R("2", "B", "", "", false);
        Assert.False(Assert.Single(From(none)).In);                                               // nothing said: where FM listed it
        none = R("3", "C", "", "", true);
        Assert.True(Assert.Single(From(none)).In);
    }

    [Fact]
    public void Two_clubs_for_one_player_stay_two_offers_and_stand_together()
    {
        var l = From(R("1", "Juan Laan", "Kirkford Town", "Our Club", false, "\u00a358M", 1, true), R("2", "Bram Dekker", "Our Club", "Slavia Brno", true), R("3", "Juan Laan", "Real Almansa", "Our Club", false, "\u00a361M", 1, true));
        Assert.Equal(3, l.Count);
        var b = RecruitRule.ByPlayer(l);
        Assert.Equal(2, b.Count);
        Assert.Equal(new[] { "Real Almansa", "Kirkford Town" }, b[0].Offers.Select(d => d.Club.Name));
        Assert.True(b[0].Answer); Assert.False(b[0].In); Assert.True(b[1].In);
        Assert.Equal(2, b.Select(x => x.Key).Distinct().Count());
    }

    [Fact]
    public void A_player_fm_has_not_named_is_not_listed() => Assert.Empty(From(R("9", "", "Our Club", "Slavia Brno", true)));

    [Fact]
    public void A_loan_is_known_by_its_own_lists_in_any_language()
    {
        var r = R("1", "A", "Our Club", "B", true, "40% van het loon"); r.Lists[2].Add(("Aandeel", "40%")); r.Share = 40; r.D.P.Wage = 10e3;
        var d = Assert.Single(From(r));
        Assert.True(d.Loan); Assert.True(double.IsNaN(d.Sum)); Assert.Equal(4e3, d.Wage);
        Assert.True(double.IsNaN(RecruitRule.Does(d, new Purse()).Budget)); Assert.Equal(-4e3, RecruitRule.Does(d, new Purse()).Wages);
        r = R("1", "A", "Our Club", "B", true); r.D.Kind = "Loan"; Assert.True(Assert.Single(From(r)).Loan);
        r = R("1", "A", "Our Club", "B", true); r.Lists[2].Add(("", "")); Assert.False(Assert.Single(From(r)).Loan);
    }

    [Fact]
    public void The_terms_have_the_fee_once_and_first()
    {
        var r = R("1", "A", "Our Club", "B", true, "\u00a33.5M");
        r.Lists[0].Add(("Transfer Fee", "\u00a3 3.5M")); r.Lists[0].Add(("After 20 league games", "\u00a3500K")); r.Lists[1].Add(("Friendly", "")); r.Lists[1].Add(("After 20 league games", "\u00a3500K")); r.Lists[1].Add(("", "x"));
        var d = Assert.Single(From(r));
        Assert.Equal(new[] { ("Fee", "\u00a33.5M"), ("After 20 league games", "\u00a3500K"), ("Friendly", "Yes") }, d.Terms);
        Assert.Equal(3.5e6, d.Sum);
        From(r); Assert.Equal(3, d.Terms.Count);                                                  // made again from the same answers
    }

    // FM's own texts, name and value, in the owner's pictures of 28 Dec: they lay over each other
    [Theory]
    [InlineData("Instalments (12 monthly)", "£9,000,000 over 3 Instalments", "3 instalments, every 12 months", "£9M")]
    [InlineData("Instalments (1 Monthly)", "£1,250,000 over 1 Instalment", "1 instalment, every month", "£1.25M")]
    [InlineData("Instalments", "£900 over 2 instalments", "2 instalments", "£900")]
    [InlineData("After League Appearances", "£2,400,000 after 20 league appearances", "After 20 league appearances", "£2.4M")]
    [InlineData("After League Appearances", "£400,000 after 50 league appearances", "After 50 league appearances", "£400K")]
    [InlineData("After International Appearances", "£2,500,000 after 1 international appearance", "After 1 international appearance", "£2.5M")]
    [InlineData("Minimum League Goals", "£3,600,000 after 10 league goals", "After 10 league goals", "£3.6M")]
    [InlineData("Percentage of Next Sale", "25% of next sale", "Of next sale", "25%")]
    // nothing is lost of an amount that has no short form, or of a name the value doesn't say again
    [InlineData("After League Appearances", "£2,456,789 after 20 league appearances", "After 20 league appearances", "£2,456,789")]
    [InlineData("Relegation", "£500,000 if the club stays up", "Relegation", "£500K if the club stays up")]
    // said once already
    [InlineData("Percentage of next sale", "15%", "Percentage of next sale", "15%")] [InlineData("Friendly match", "Yes", "Friendly match", "Yes")]
    [InlineData("After 20 league games", "£500K", "After 20 league games", "£500K")] [InlineData("Option to buy", "£6,000,000", "Option to buy", "£6M")]
    [InlineData("Lent back until", "30 June 2034", "Lent back until", "30 June 2034")] [InlineData("Paid over", "24 months", "Paid over", "24 months")]
    public void A_clause_is_said_once(string what, string much, string name, string sum) => Assert.Equal((name, sum), OfferRule.Clause(what, much));

    [Theory]
    [InlineData("£5M (£22.5M)", "", 5, "Up to £22.5M in all")] [InlineData("£5M (£22.5M)", "£30K p/w", 5, "Up to £22.5M in all")] [InlineData("£5M", "£30K p/w", 1, "No add-ons")] [InlineData("£5M", "", 1, "No add-ons")]
    [InlineData("£5M", "", 2, "")] [InlineData("£5M", "£2M in add-ons", 2, "£2M in add-ons")]
    public void Under_the_fee_stands_what_is_known(string fee, string more, int terms, string says)
    {
        var d = new Dealing { Fee = fee, FeeMore = more };
        for (int i = 0; i < terms; i++) d.Terms.Add(("x" + i, "y"));
        Assert.Equal(says, DealsPlan.More(d));
    }

    // The owner's picture: "£5M (£22.5M)" with "£30K p/w" under it
    [Fact]
    public void The_wage_is_one_of_the_terms()
    {
        var d = new Dealing { Fee = "£5M (£22.5M)", FeeMore = "£30K p/w" };
        Assert.Equal(new[] { ("Fee", "£5M"), ("Wage on offer", "£30K p/w") }, DealsPlan.Said(d));
        d.Terms.Add(("Fee", d.Fee)); d.Terms.Add(("After 10 league goals", "£3.6M"));
        Assert.Equal(new[] { ("Fee", "£5M"), ("Wage on offer", "£30K p/w"), ("After 10 league goals", "£3.6M") }, DealsPlan.Said(d));
        d.FeeMore = "£2M in add-ons";
        Assert.Equal(2, DealsPlan.Said(d).Count);
    }

    // Whatever FM says of a clause, its name and its value stay apart and inside the panel
    [Theory]
    [InlineData("After 10 international appearances", "£2.5M")] [InlineData("After 1 international appearance", "£2.5M")] [InlineData("Fee", "£88.88M (£99.99M)")]
    [InlineData("After International Appearances", "£2,500,000 after 1 international appearance")] [InlineData("Relegation", "£500K if the club stays in the Premier Division")]
    [InlineData("A clause whose name alone is already much longer than half of the panel is wide", "£2,456,789 after something that takes as many words as this")]
    public void A_clause_has_room(string what, string much)
    {
        foreach (float w in new[] { 240f, 279f, 320f })
        {
            var c = DealsPlan.Clause(what, much, w);
            float a = Sheet.Wide(what, 13.5f) * 0.94f, b = Sheet.Wide(much, 13.5f, true) * 0.94f;
            Assert.True(a <= c.Name * c.Lines && b <= c.Sum * c.SumLines && c.Name <= w && c.Sum <= w, $"{w}: {c}");
            Assert.True(c.Under || c.Name + c.Sum <= w - 7.9f, $"{w}: {c}");
            Assert.True(5.5f + (c.Lines + (c.Under ? c.SumLines : 0)) * 19 <= c.H, $"{w}: {c}");
        }
    }

    // His picture of 0.12: £127K left, £111K after, with the one bid out
    [Fact]
    public void With_one_offer_alive_the_wages_are_fms_own()
    {
        var p = new Purse { Wages = 127e3, WagesAfter = 111e3 };
        var r = R("1", "A", "Our Club", "B", true); r.D.P.Wage = 8e3;
        var dead = R("2", "C", "Our Club", "B", true, "\u00a32M", 4);
        var l = OfferRule.From(new[] { r, dead }, Us, p, _ => false);
        Assert.Equal(-16e3, RecruitRule.Does(l[0], p).Wages);
        l = OfferRule.From(new[] { r, R("3", "D", "Our Club", "B", true) }, Us, p, _ => false);    // of two, which costs what isn't known
        Assert.Equal(-8e3, RecruitRule.Does(l[0], p).Wages);
    }

    // The run of 0.48.1: £98.2K left and FM's sum £95.6K, with a bid out for a player on £220K a week. That sum isn't about the player
    [Fact]
    public void Fms_sum_is_not_taken_for_less_than_the_player_is_paid()
    {
        var p = new Purse { Wages = 98.2e3, WagesAfter = 95.6e3 };
        var r = R("1", "A", "Our Club", "B", true); r.D.P.Wage = 220e3;
        Assert.Equal(-220e3, RecruitRule.Does(OfferRule.From(new[] { r }, Us, p, _ => false)[0], p).Wages);
        r = R("1", "A", "Our Club", "B", true); var d = OfferRule.From(new[] { r }, Us, p, _ => false)[0];       // what the player is paid isn't known
        Assert.True(double.IsNaN(RecruitRule.Does(d, p).Wages));
    }

    // At the top: each offer as its own panel counts it, or nothing (0.48.1: "£95.6K if both are completed", of two offers for one player who is on £220K)
    [Fact]
    public void The_money_at_the_top_is_the_sum_of_the_offers()
    {
        Dealing D(string id, string who, bool into, double sum, double wage) { var d = new Dealing { Id = id, In = into, Code = 1, Sum = sum }; d.P.P.Name = who; d.P.Wage = wage; return d; }
        (double, double) Sum(params Dealing[] l) { var f = new Recruiting(); f.Purse.Transfer = 152e6; f.Purse.Wages = 98e3; f.Purse.KeepsPercent = 100; f.Deals.AddRange(l); return RecruitRule.Through(f); }
        Assert.Equal((172e6, 318e3), Sum(D("1", "A", false, 20e6, 220e3)));
        Assert.Equal((22e6, -122e3), Sum(D("1", "B", true, 130e6, 220e3)));
        Assert.Equal((42e6, 98e3), Sum(D("1", "A", false, 20e6, 220e3), D("2", "B", true, 130e6, 220e3)));
        var none = (double.NaN, double.NaN);
        Assert.Equal(none, Sum(D("1", "A", false, 20e6, 220e3), D("2", "A", false, 20e6, 220e3)));                   // only one of the two can go through
        Assert.Equal(none, Sum());
        Assert.Equal((172e6, double.NaN), Sum(D("1", "A", false, 20e6, double.NaN)));
    }

    [Fact]
    public void Read_again_and_the_same_it_says_the_same()
    {
        OfferRule.Raw A() => R("1", "A", "Our Club", "B", true);
        var p = new Purse { Transfer = 1e6 };
        string one = OfferRule.Says(From(A()), p), two = OfferRule.Says(From(A()), new Purse { Transfer = 1e6 });
        Assert.Equal(one, two);
        foreach (Action<OfferRule.Raw> change in new Action<OfferRule.Raw>[] { r => r.D.Code = 3, r => r.D.Answer = true, r => r.D.Fee = "\u00a32M", r => r.D.CanStall = false, r => r.Lists[0].Add(("X", "1")), r => r.D.P.Clubs.Add(new Named("Z")), r => r.D.Status = "s", r => r.D.Ref = "7/2" })
        {
            var b = A(); change(b);
            Assert.NotEqual(one, OfferRule.Says(From(b), p));
        }
        Assert.NotEqual(one, OfferRule.Says(From(A()), new Purse { Transfer = 2e6 }));
    }

    [Fact]
    public void The_big_readings_figures_join_the_offers_player()
    {
        var p = new Prospect { Id = "x" }; p.P.Name = "A";
        var o = new Prospect { Id = "x", Score = 77, Grade = "A-", Days = 3, Mask = 16, Now = new DealRule.Stars(6, 6), Mins = 900 }; o.P.Name = "A";
        OfferRule.Join(p, new[] { new Prospect { Id = "y" }, o });
        Assert.Equal((77, "A-", 3, 16, 900.0), (p.Score, p.Grade, p.Days, p.Mask, p.Mins)); Assert.True(p.Now.Known);
        OfferRule.Join(p, new[] { p });
        Assert.Equal(77, p.Score);
    }

    [Theory]
    [InlineData(1, true, false, 0, false, "answered with new terms")] [InlineData(1, false, false, 0, false, "Waiting for B to answer")] [InlineData(3, false, false, 1, false, "accepted the fee")]
    [InlineData(8, false, false, 2, false, "contract talks")] [InlineData(9, false, false, 2, false, "work permit")] [InlineData(11, false, false, 3, false, "accepted the contract")]
    [InlineData(12, false, false, 3, false, "Deal agreed")] [InlineData(13, false, false, 2, true, "rejected the contract")] [InlineData(4, false, false, 0, true, "withdrawn")]
    public void What_is_happening_comes_from_fms_number(int code, bool answer, bool _, int step, bool over, string says)
    {
        var d = new Dealing { In = true, Code = code, Answer = answer, Club = new Named("B") };
        var k = RecruitRule.Where(d);
        Assert.Equal((step, over), (k.Step, k.Over)); Assert.Contains(says, k.Says);
    }

    // ---- when it is read ---------------------------------------------------------------------------------------------------------------------

    // The owner 23 Dec 04:45: 42 players from before he ticked more leagues, and 69 in their place 3.4 s after the page opened
    [Fact]
    public void More_leagues_ticked_are_read_before_targets_is_opened()
    {
        var w = new RecruitWhen();
        w.See(0, 1, false); w.Read();
        Assert.False(w.Behind); Assert.False(w.Due(100, 0));
        w.See(100, 2, true); Assert.True(w.Behind);
        for (float t = 100; t < 104; t += 0.1f) { w.See(t, 3, true); Assert.False(w.Due(t, 0)); }            // still being read
        w.See(104, 4, false); Assert.False(w.Due(104, 0)); Assert.False(w.Due(105, 0));
        w.See(105.6f, 4, false); Assert.True(w.Due(105.6f, 0));
        w.Read(); Assert.False(w.Behind); Assert.False(w.Due(106, 105.6f));
    }

    [Fact]
    public void A_list_that_never_rests_is_read_all_the_same_but_not_all_the_time()
    {
        var w = new RecruitWhen();
        w.See(0, 0, false); w.Read();
        float read = 0; int times = 0;
        for (float t = 1; t < 60; t += 0.1f) { w.See(t, (int)(t * 10), true); if (w.Due(t, read)) { w.Read(); read = t; times++; } }
        Assert.InRange(times, 3, 5);
    }

    [Fact]
    public void After_a_continue_it_waits_for_the_data_list_unless_a_page_is_open()
    {
        var w = new RecruitWhen();
        w.See(0, 0, false); w.Read(); w.See(10, 0, true);
        Assert.True(w.AfterDay(10, 10, true, true));
        Assert.False(w.AfterDay(10, 10, false, false)); Assert.False(w.AfterDay(13, 10, false, true));
        Assert.True(w.AfterDay(13, 10, false, false)); Assert.True(w.AfterDay(22, 10, false, true));
    }

    [Fact]
    public void Coming_back_to_a_page_reads_only_what_is_old()
    {
        Assert.False(RecruitWhen.Aged(60, 0)); Assert.True(RecruitWhen.Aged(121, 0));
    }

    // ---- the page ---------------------------------------------------------------------------------------------------------------------------------

    // The owner 23 Dec 05:07: "be able to accept, decline or stall etc": every offer that waits for an answer has all four, and they are its own
    [Theory] [InlineData(2061f, 889f)] [InlineData(2226f, 889f)] [InlineData(RecruitDraw.MinW, RecruitDraw.MinH)]
    public void Every_offer_that_needs_an_answer_has_its_four_buttons(float w, float h)
    {
        var f = Recruits.Full();
        foreach (var d in f.Deals) { d.Tag = d.Id; d.Ref = "7/" + d.Id; }
        var acts = new List<FmAct>();
        void Look(Bx b) { if (b.Act is { Cell.Length: > 0 } a) acts.Add(a); foreach (var k in b.Kids ?? new()) Look(k); }
        Look(DealsPlan.Build(f, new RecruitView(), w, h).Kids.First(k => k.Key == "offers"));
        foreach (var d in f.Deals)
        {
            var mine = acts.Where(a => Equals(a.On, d.Tag)).ToList();
            Assert.All(mine, a => Assert.Equal($"{d.Id} 7/{d.Id}", a.Key));
            string[] want = RecruitRule.Where(d).Over ? Array.Empty<string>() : d.Answer ? new[] { "Accept", "Negotiate", "Stall", "Reject" } : new[] { "Negotiate", d.In ? "Withdraw" : "Call Off" };
            Assert.Equal(want, mine.Select(a => a.Text));
        }
    }

    // Whatever FM says of an offer, the words for it have room on its row
    [Theory] [InlineData(2061f, 889f)] [InlineData(2226f, 889f)] [InlineData(RecruitDraw.MinW, RecruitDraw.MinH)]
    public void Every_state_of_an_offer_fits_its_row(float w, float h)
    {
        var f = Recruits.Full(); var bad = new List<string>();
        f.Purse.Transfer = 88888888; f.Purse.Wages = -88880;         // as long as FM writes them
        for (int code = 0; code <= 14; code++)
            foreach (bool answer in new[] { false, true })
            {
                foreach (var d in f.Deals) { d.Code = code; d.Answer = answer; d.Status = "Waiting for response"; d.Club = new Named("Union Saint-Laurent-du-Var"); }
                void Look(Bx b)
                {
                    if (!string.IsNullOrEmpty(b.Text) && b.Link == null && !b.Wrap && Sheet.Wide(b.Text, b.Size, b.Bold) * (b.Narrow ? b.Size > 16 ? 0.83f : 0.72f : 0.94f) > b.W + 0.5f) bad.Add($"{code} {answer}: {b.Text} {b.W:0}");
                    foreach (var k in b.Kids ?? new()) Look(k);
                }
                foreach (var b in RecruitRule.ByPlayer(f.Deals)) Look(DealsPlan.Build(f, new RecruitView { Offer = b.Key }, w, h));
            }
        Assert.True(bad.Count == 0, string.Join("\n", bad.Distinct().Take(20)));
    }

    // Choosing another player's offers must not make the list anew
    [Fact]
    public void The_choice_does_not_change_the_list()
    {
        var f = Recruits.Full(); var keys = RecruitRule.ByPlayer(f.Deals).Select(b => b.Key).ToList();
        string Say(string key)
        {
            var s = new System.Text.StringBuilder();
            void Look(Bx b) { s.Append($"{b.X},{b.Y},{b.W},{b.H},{b.Text},{b.Fill},{b.Edge};"); foreach (var k in b.Kids ?? new()) Look(k); }
            Look(DealsPlan.Build(f, new RecruitView { Offer = key }, 2061, 889).Kids.First(k => k.Key == "offers"));
            return s.ToString();
        }
        Assert.True(keys.Count > 3);
        Assert.Single(keys.Select(Say).Distinct());
    }

    // A double click on an answer: one goes to FM, and none to the offer that moves up into its place. The next offer needn't wait for it
    [Fact]
    public void A_second_press_is_not_passed_on()
    {
        const string yes = "accept", no = "end";
        var l = new AnswerLock();
        Assert.False(l.Shut("a", 10f, false)); Assert.True(l.Shut("a", 10f, true));      // while the offers are being read again
        Assert.True(l.Down("a", yes, 10f)); Assert.False(l.Shut("a", 10.05f, false));    // held down: not hidden, or the first press would be lost
        Assert.False(l.Down("a", yes, 10.02f));                                          // both presses within one slow frame
        l.Pressed("a", 10.1f);
        Assert.True(l.Shut("a", 10.3f, false)); Assert.False(l.Down("a", yes, 10.5f));
        Assert.True(l.Down("a", no, 10.5f)); Assert.True(l.Shut("a", 10.5f, false));     // another answer to the same offer is heard, and waits its turn (HeldPress)
        Assert.False(l.Shut("b", 10.3f, false)); Assert.True(l.Down("b", yes, 10.3f));   // four offers for one player, answered one after the other
        Assert.False(l.Settling(10.5f));
        l.Moved(10.6f);                                                                  // the list has closed up: the buttons show that they can't be pressed
        Assert.True(l.Settling(11.05f));
        foreach (string any in new[] { "a", "b", "c" }) { Assert.True(l.Shut(any, 11.05f, false)); Assert.False(l.Down(any, yes, 11.05f)); }
        Assert.False(l.Settling(11.15f)); Assert.False(l.Shut("a", 11.15f, false)); Assert.True(l.Down("a", yes, 11.15f));
        l = new AnswerLock(); l.Pressed("a", 5f); l.Moved(5.01f);                        // the later of the two counts
        Assert.True(l.Shut("a", 5.65f, false)); Assert.False(l.Shut("b", 5.65f, false)); Assert.False(l.Shut("a", 5.75f, false));
    }

    // A press while the offers are being read (0.25 s, 2 s after a Continue) is held and goes to FM once, when the reading has ended
    [Fact]
    public void A_press_during_a_reading_is_passed_on_after_it()
    {
        var h = new HeldPress();
        Assert.False(h.Any); Assert.False(h.Is("7", "accept", 10f));
        h.Down("7", "accept"); Assert.False(h.Is("7", "accept", 10f));                   // not before it is let go
        Assert.True(h.Up("7", "accept", "3.1M", 10.1f));
        Assert.True(h.Is("7", "accept", 10.1f)); Assert.False(h.Is("7", "end", 10.1f)); Assert.False(h.Is("8", "accept", 10.1f));
        Assert.Equal("", h.Check("7", null, null, false, 11f));                          // still being read: whatever is known of it waits
        Assert.Equal("", h.Check("7", "3.1M", true, true, 12.2f));                       // read: the same offer, and it can be accepted
        Assert.Equal(2100, h.Go("7", "accept", 12.2f));                                  // milliseconds it was held
        Assert.Equal(-1, h.Go("7", "accept", 12.2f)); Assert.False(h.Any);               // once
    }

    [Theory]
    [InlineData(null, null, 11f, "gone")]                                                // withdrawn overnight
    [InlineData("2.5M", true, 11f, "changed")]                                           // never accepted for less than was on the page
    [InlineData("3.1M", false, 11f, "FM doesn't allow it")]
    [InlineData("3.1M", true, 15.2f, "too long")]
    [InlineData("3.1M", null, 11f, "")]                                                  // FM hasn't said: its button will
    public void A_held_press_is_let_go_where_the_offer_is_another(string says, bool? can, float now, string why)
    {
        var h = new HeldPress(); h.Down("7", "accept"); h.Up("7", "accept", "3.1M", 10f);
        Assert.Equal(why, h.Check("7", says, can, true, now));
        Assert.Equal(why == "", h.Is("7", "accept", now)); Assert.Equal(why == "", h.Any);
    }

    [Fact]
    public void A_held_press_counts_only_where_it_began_and_each_offer_has_its_own()
    {
        var h = new HeldPress();
        h.Down("7", "accept"); Assert.False(h.Up("8", "accept", "x", 1f)); Assert.False(h.Up("7", "accept", "x", 1f));      // let go on another
        h.Down("7", "accept"); h.Off(); Assert.False(h.Up("7", "accept", "x", 1f)); Assert.False(h.Any);                     // slid off
        h.Down("7", "accept"); h.Up("7", "accept", "x", 1f); h.Down("8", "accept"); h.Up("8", "accept", "y", 1.4f);          // two offers accepted while they are read
        Assert.Equal(new[] { "7", "8" }, h.Offers.OrderBy(o => o));
        h.Down("7", "end"); h.Up("7", "end", "x", 1.6f);                                                                     // thought better of it: the last word counts
        Assert.False(h.Is("7", "accept", 1.7f)); Assert.True(h.Is("7", "end", 1.7f)); Assert.Equal(-1, h.Go("7", "accept", 1.7f));
        h.Forget("7", "accept"); Assert.True(h.Is("7", "end", 1.7f)); h.Forget("7", "end"); Assert.False(h.Is("7", "end", 1.7f));
        h.Clear(); Assert.False(h.Any);                                                                                     // the page is left, or it is another day
    }

    // What has to be the same for a held press to count: everything of the offer that is on the page
    [Fact]
    public void An_offer_with_other_terms_is_not_the_same()
    {
        Dealing D() { var d = new Dealing { Id = "7", Code = 1, Answer = true, Fee = "\u00a33.1M", FeeMore = "\u00a31M in add-ons", Ref = "a" }; d.Terms.Add(("Percentage of next sale", "10%")); return d; }
        string one = OfferRule.Same(D());
        var again = D(); again.Ref = "b"; again.Place = 3; Assert.Equal(one, OfferRule.Same(again));
        foreach (var change in new Action<Dealing>[] { d => d.Fee = "\u00a32.5M", d => d.FeeMore = "", d => d.Code = 8, d => d.Answer = false, d => d.Length = "To 30 June", d => d.Terms.Clear(), d => d.Loan = true })
        { var d = D(); change(d); Assert.NotEqual(one, OfferRule.Same(d)); }
    }

    // Reject asks for a second press, and a double click is not one. The one that waits for it stays so when its tile is made again
    [Fact]
    public void An_answer_that_ends_an_offer_is_confirmed()
    {
        var l = new AnswerLock(); string one = "offers|7", two = "offers|8";
        Assert.False(l.Asked(one, 10f)); Assert.False(l.Confirms(one, 10f)); Assert.False(l.Asked(null, 10f));
        l.Ask(one, 10f);
        Assert.True(l.Asked(one, 10.1f)); Assert.False(l.Confirms(one, 10.25f));           // the double click's second press
        l.Ask(one, 10.25f);                                                                // which doesn't start it anew
        Assert.True(l.Confirms("offers|" + 7, 10.4f)); Assert.False(l.Asked(two, 10.4f));  // the same button, made again
        Assert.False(l.Asked(one, 14.1f));                                                 // it has waited: as it was
        l.Ask(one, 20f); l.Ask(two, 21f);                                                  // one at a time
        Assert.False(l.Asked(one, 21f)); Assert.True(l.Confirms(two, 21.4f));
        Assert.True(l.Down("8", "end", 21.7f)); l.Pressed("8", 21.8f);                     // sent: the next offer starts from the beginning
        Assert.False(l.Asked(two, 21.8f)); Assert.False(l.Down("8", "end", 22f));
        l.Ask(one, 30f); l.Moved(31f); Assert.False(l.Asked(one, 31f));                    // the offers have changed under it
        l.Ask(one, 40f); l.Forget(two); Assert.True(l.Asked(one, 40f)); l.Forget(one); Assert.False(l.Asked(one, 40f));
    }

    // ---- what has been answered (28 Dec 2026) ----

    // The owner's picture of 0.47.2: four offers for one player, three of them accepted, and each still "Made you an offer" with a grey Accept
    private static List<Dealing> Four() => From(Enumerable.Range(1, 4).Select(i => { var r = R(i.ToString(), "Will", "Club " + i, "Our Club", false, "\u00a33.1M", 1, true); r.D.CanAccept = r.D.CanStall = r.D.CanEnd = true; return r; }).ToArray());
    private static string Ids(IEnumerable<Dealing> l) => string.Join(" ", RecruitRule.ByPlayer(l).SelectMany(b => b.Offers).Select(d => d.Id));

    [Fact]
    public void An_accepted_offer_says_so_at_once_and_nothing_moves()
    {
        var g = new Replies(); var l = g.Settle(Four(), null, 0f, true); string rows = OfferRule.Rows(l), says = OfferRule.Says(l, new Purse());
        Assert.All(l, d => Assert.True(RecruitRule.Waits(d)));
        g.Press(l[2], Reply.Accepted, 1f); l = g.Settle(l, l, 1f, true);                    // FM has said nothing yet
        var d = l.Single(x => x.Id == "3");
        Assert.Equal(Reply.Accepted, d.Reply); Assert.False(RecruitRule.Waits(d)); Assert.Equal(3, l.Count(RecruitRule.Waits));
        Assert.Equal("You accepted the offer from Club 3", RecruitRule.Where(d).Says); Assert.Equal(1, RecruitRule.Where(d).Step); Assert.False(RecruitRule.Where(d).Over);
        Assert.Equal(rows, OfferRule.Rows(l)); Assert.NotEqual(says, OfferRule.Says(l, new Purse()));
        d.CanAccept = false; l = g.Settle(l, l, 60f, true); Assert.Equal(Reply.Accepted, d.Reply);          // and goes on saying nothing
        var b = Assert.Single(RecruitRule.ByPlayer(l)); Assert.True(b.Answer); Assert.True(b.Asked);
        foreach (var x in l) { g.Press(x, Reply.Accepted, 61f); x.CanAccept = false; }
        l = g.Settle(l, l, 70f, true); b = Assert.Single(RecruitRule.ByPlayer(l));
        Assert.False(b.Answer); Assert.True(b.Asked);                                       // stays under "Needs You" while that is looked at
    }

    // The run of 0.48.1 (28 Dec 2026): 1.5 s after an answer each row was back at "Made you an offer". FM had taken all three at once, but an ask that is
    // still open for the offer never hears of it: only one that is made anew does
    [Theory]
    [InlineData((int)Reply.Accepted)] [InlineData((int)Reply.Rejected)] [InlineData((int)Reply.Ended)] [InlineData((int)Reply.Stalled)]
    public void An_answer_stays_whatever_the_old_reading_says(int which)
    {
        var g = new Replies(); var l = g.Settle(Four(), null, 0f, true); var d = l[0]; var r = (Reply)which;
        g.Press(d, r, 9f);
        foreach (float _ in new[] { 9f, 10.6f, 14f, 300f }) { l = g.Settle(l, l, 0f, true); Assert.Equal(r, d.Reply); Assert.False(RecruitRule.Waits(d)); Assert.Equal(3, l.Count(RecruitRule.Waits)); }
        Assert.Empty(g.Came);
    }

    [Fact]
    public void It_goes_when_fm_has_moved_the_offer_on()
    {
        var g = new Replies(); var l = g.Settle(Four(), null, 0f, true); g.Press(l[0], Reply.Accepted, 1f); l = g.Settle(l, l, 0f, true); string rows = OfferRule.Rows(l);
        var next = Four(); next[0].Code = 8; next[0].Answer = false; next[0].CanAccept = next[0].CanStall = next[0].CanEnd = false;
        l = g.Settle(next, l, 1.3f, true); var d = l[0];
        Assert.Equal(Reply.None, d.Reply); Assert.Equal(2, RecruitRule.Where(d).Step); Assert.Equal("In contract talks", RecruitRule.Where(d).Brief);
        Assert.Equal(rows, OfferRule.Rows(l)); Assert.True(Assert.Single(RecruitRule.ByPlayer(l)).Asked);
        Assert.Contains("state 8", Assert.Single(g.Came).How); g.Came.Clear();
        d.Code = 1; g.Settle(l, l, 2f, true); Assert.Equal(Reply.None, d.Reply);                                    // the old answer is not for a new offer
    }

    [Fact]
    public void One_that_is_answered_stays_under_needs_you_while_the_page_is_open()
    {
        var g = new Replies(); var one = Four().Take(1).ToList(); var l = g.Settle(one, null, 0f, true); g.Press(l[0], Reply.Accepted, 1f);
        var next = Four().Take(1).ToList(); next[0].Code = 8; next[0].Answer = false; l = g.Settle(next, l, 1.3f, true);
        var b = Assert.Single(RecruitRule.ByPlayer(l)); Assert.False(b.Answer); Assert.True(b.Asked);
        Assert.False(RecruitRule.Asked(l[0]));                                              // it has the buttons of a deal, not those of an offer to answer
        g.Leave(9f); l = g.Settle(next, l, 9f, true); Assert.False(Assert.Single(RecruitRule.ByPlayer(l)).Asked);
    }

    // Until FM shows what came of an answer the offers are read again, a few times and ever later
    [Fact]
    public void The_offers_are_read_again_until_fm_shows_it()
    {
        var g = new Replies(); var l = g.Settle(Four(), null, 0f, true); Assert.False(g.Look(5f));
        int Looks(float from, float to) { int n = 0; for (float t = from; t < to; t += 0.05f) if (g.Look(t)) n++; return n; }
        g.Press(l[0], Reply.Accepted, 10f); Assert.False(g.Look(10.1f)); Assert.True(g.Look(10.16f)); Assert.False(g.Look(10.4f));
        Assert.Equal(Replies.Looks.Length - 1, Looks(10.4f, 60f));                          // FM shows nothing: then no more
        g.Press(l[1], Reply.Rejected, 70f); Assert.True(g.Look(70.4f));
        l = g.Settle(Four().Where(d => d.Id != "2").ToList(), l, 70.4f, true); Assert.Equal(0, Looks(70.4f, 99f));  // gone from FM's lists: that is what came of it
        g.Press(l.Single(d => d.Id == "3"), Reply.Stalled, 100f); Assert.True(g.Look(100.4f));
        var next = Four(); next[2].CanStall = false; l = g.Settle(next, l, 100.4f, true); Assert.Equal(Reply.Stalled, l.Single(d => d.Id == "3").Reply); Assert.Equal(0, Looks(100.4f, 130f));
        g.Press(l.Single(d => d.Id == "4"), Reply.Accepted, 200f); Assert.True(g.Look(230f)); Assert.False(g.Look(230.1f));               // away for a while: once is enough
    }

    // As FM gives them in a new reading: each offer another thing of FM's
    private static List<Dealing> Anew(string which) { var l = Four(); foreach (var d in l) d.Ref = which + d.Id; return l; }

    // FM works a value out once for as long as anybody asks for it: what comes on the open page can be the old reading again, and that proves nothing
    [Fact]
    public void The_same_old_reading_takes_no_answer_back()
    {
        var g = new Replies(); var l = g.Settle(Anew("a"), null, 0f, true); g.Press(l[0], Reply.Accepted, 10f);
        foreach (float at in new[] { 10.35f, 11.5f, 14f, 20f, 90f }) { l = g.Settle(Anew("a"), l, at, true); Assert.Equal(Reply.Accepted, l[0].Reply); }
        Assert.Contains("the same old reading", Assert.Single(g.Came).How); g.Came.Clear();
        g.Leave(100f); l = g.Settle(Anew("a"), l, 100.1f, true); Assert.Equal(Reply.Accepted, l[0].Reply); Assert.Empty(g.Came);      // nor with the page opened again
    }

    // Another thing of FM's for the offer isn't certain to be from after the press while the page is open: FM's own page asks for the offers too
    [Fact]
    public void An_answer_fm_never_got_is_taken_back_once_the_page_was_left()
    {
        var g = new Replies(); var l = g.Settle(Anew("a"), null, 0f, true); g.Press(l[0], Reply.Accepted, 10f); g.Press(l[1], Reply.Stalled, 10f);
        foreach (float at in new[] { 10.35f, 14f, 20f }) { l = g.Settle(Anew("b"), l, at, true); Assert.Equal(Reply.Accepted, l[0].Reply); }
        Assert.Equal(2, g.Came.Count(c => c.How.Contains("nothing of it yet"))); g.Came.Clear();
        g.Leave(30f); l = g.Settle(l, l, 20f, true); Assert.Equal(Reply.Accepted, l[0].Reply);                      // what is known, until it is read anew
        l = g.Settle(Anew("c"), l, 30.1f, true); Assert.Equal(Reply.None, l[0].Reply); Assert.True(RecruitRule.Waits(l[0]));
        Assert.Contains("never got it", Assert.Single(g.Came).How);
        Assert.Equal(Reply.Stalled, l[1].Reply);                                            // whether FM lets one ask twice for time isn't known
    }

    [Fact]
    public void A_press_that_never_came_into_fms_line_is_taken_back_on_the_open_page()
    {
        var g = new Replies(); var l = g.Settle(Anew("a"), null, 0f, true); g.Press(l[0], Reply.Accepted, 10f, false);
        l = g.Settle(Anew("b"), l, 10.35f, true); Assert.Equal(Reply.Accepted, l[0].Reply);
        l = g.Settle(Anew("a"), l, 14f, true); Assert.Equal(Reply.Accepted, l[0].Reply);
        l = g.Settle(Anew("b"), l, 20f, true); Assert.Equal(Reply.None, l[0].Reply);
    }

    // Left within the second and opened again: what the page has asked for since may be from before FM came to it
    [Fact]
    public void An_answer_is_not_doubted_at_once()
    {
        var g = new Replies(); var l = g.Settle(Anew("a"), null, 0f, true); g.Press(l[0], Reply.Rejected, 10f); g.Leave(10.5f);
        l = g.Settle(Anew("b"), l, 10.6f, true); Assert.Equal(Reply.Rejected, l[0].Reply);
        l = g.Settle(Anew("c"), l, 20f, true); Assert.Equal(Reply.Rejected, l[0].Reply);
        g.Leave(25f); l = g.Settle(Anew("d"), l, 25.1f, true); Assert.Equal(Reply.None, l[0].Reply);
    }

    [Fact]
    public void Fm_saying_nothing_of_an_offer_is_no_answer()
    {
        var g = new Replies(); var l = g.Settle(Four(), null, 0f, true); g.Press(l[0], Reply.Rejected, 10f);
        var next = Four(); next[0].Code = 0; next[0].CanAccept = next[0].CanStall = next[0].CanEnd = null;
        l = g.Settle(next, l, 60f, true); Assert.Equal(Reply.Rejected, l[0].Reply);
    }

    [Fact]
    public void A_new_day_begins_without_the_answers_of_the_last()
    {
        var g = new Replies(); var l = g.Settle(Four(), null, 0f, true); g.Press(l[0], Reply.Stalled, 10f); g.Press(l[1], Reply.Stalled, 10f); g.Day(20f);
        l = g.Settle(l, l, 0f, true); Assert.Equal(Reply.Stalled, l[0].Reply);              // what is shown is still of yesterday
        l = g.Settle(Four(), l, 20.5f, true); Assert.All(l, d => Assert.True(RecruitRule.Waits(d)));
        g.Press(l[0], Reply.Stalled, 30f); l = g.Settle(Four(), l, 31f, true); Assert.Equal(Reply.Stalled, l[0].Reply);
    }

    [Fact]
    public void The_last_answer_counts()
    {
        var g = new Replies(); var l = g.Settle(Four(), null, 0f, true); var d = l[0];
        g.Press(d, Reply.Stalled, 1f); g.Press(d, Reply.Rejected, 2f); g.Settle(l, l, 0f, true); Assert.Equal(Reply.Rejected, d.Reply);
        Assert.Equal("You rejected the offer from Club 1", RecruitRule.Where(d).Says);
        g.Press(l[1], Reply.Stalled, 50f); g.Clear(); g.Settle(l, l, 50f, true); Assert.Equal(Reply.None, l[1].Reply);
    }

    [Fact]
    public void A_rejected_offer_keeps_its_place_until_the_page_is_left()
    {
        var g = new Replies(); var l = g.Settle(Four(), null, 0f, true); string rows = OfferRule.Rows(l), ids = Ids(l);
        g.Press(l[1], Reply.Rejected, 1f); l = g.Settle(l, l, 1f, true);
        var next = From(Enumerable.Range(1, 4).Where(i => i != 2).Select(i => R(i.ToString(), "Will", "Club " + i, "Our Club", false, "\u00a33.1M", 1, true)).ToArray());
        l = g.Settle(next, l, 2f, true);                                                    // FM's list is without it
        Assert.Equal(rows, OfferRule.Rows(l)); Assert.Equal(ids, Ids(l));
        var d = l.Single(x => x.Id == "2"); Assert.True(d.Left); Assert.True(RecruitRule.Where(d).Over); Assert.Equal("You rejected the offer from Club 2", RecruitRule.Where(d).Says);
        l = g.Settle(l.Where(x => !x.Left).ToList(), l, 3f, true); Assert.Equal(4, l.Count);                         // looked at again: still there
        g.Leave(4f); l = g.Settle(l.Where(x => !x.Left).ToList(), l, 4f, true); Assert.Equal("1 3 4", Ids(l));         // opened anew
        l = g.Settle(l.Where(x => x.Id != "3").ToList(), l, 5f, true); Assert.Equal("1 4", Ids(l));                  // one the club took back is gone at once
    }

    [Fact]
    public void Offers_keep_their_places_while_the_page_is_open()
    {
        var g = new Replies(); var l = g.Settle(Four(), null, 0f, true); string ids = Ids(l);
        l[3].Sum = 9e6; l[0].Answer = false; l[0].Code = 3;
        l = g.Settle(l, l, 1f, true); Assert.Equal(ids, Ids(l));
        var more = l.Concat(From(R("9", "Will", "Club 9", "Our Club", false, "\u00a399M", 1, true))).ToList();
        l = g.Settle(more, l, 2f, true); Assert.Equal(ids + " 9", Ids(l));                  // a new one goes under them
        g.Leave(3f); l = g.Settle(l, l, 3f, true); Assert.Equal("9 4 2 3 1", Ids(l));         // opened anew: those that need an answer first, the most money first
        g.Press(l.Single(d => d.Id == "9"), Reply.Accepted, 4f); g.Leave(4f); l = g.Settle(l, l, 4f, true); Assert.Equal("9", Ids(l).Split(' ')[3]);
    }

    [Theory]
    [InlineData(true, true, (int)Reply.Accepted, "Accepted", "You accepted the new terms from X")]
    [InlineData(true, true, (int)Reply.Rejected, "Rejected", "You rejected the new terms from X")]
    [InlineData(true, false, (int)Reply.Ended, "Withdrawn", "You withdrew your offer to X")]
    [InlineData(false, false, (int)Reply.Ended, "Called Off", "You called off the deal with X")]
    [InlineData(false, true, (int)Reply.Stalled, "Stalled", "You asked X to wait")]
    public void Each_answer_has_its_words(bool into, bool answer, int which, string word, string says)
    {
        var reply = (Reply)which;
        var d = new Dealing { In = into, Answer = answer, Code = 1, Reply = reply }; d.Club.Name = "X";
        Assert.Equal(word, RecruitRule.Word(reply, into)); Assert.Equal(says, RecruitRule.Where(d).Says);
        Assert.Equal(reply, RecruitDraw.ReplyBy(reply switch { Reply.Accepted => RecruitDraw.Cell.Accept, Reply.Stalled => RecruitDraw.Cell.Stall, _ => RecruitDraw.Cell.End }, new Dealing { Answer = answer, Code = 1 }));
        Assert.Equal(Reply.None, RecruitDraw.ReplyBy(RecruitDraw.Cell.Open, d));
    }
}
