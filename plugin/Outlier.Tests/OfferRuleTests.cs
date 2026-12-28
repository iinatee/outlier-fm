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
    [Theory] [InlineData(2061f, 889f)] [InlineData(RecruitDraw.MinW, RecruitDraw.MinH)]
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
    [Theory] [InlineData(2061f, 889f)] [InlineData(RecruitDraw.MinW, RecruitDraw.MinH)]
    public void Every_state_of_an_offer_fits_its_row(float w, float h)
    {
        var f = Recruits.Full(); var bad = new List<string>();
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
        d.CanAccept = false; l = g.Settle(l, l, 60f, true); Assert.Equal(Reply.Accepted, d.Reply);          // and has it until the next Continue
        var b = Assert.Single(RecruitRule.ByPlayer(l)); Assert.True(b.Answer); Assert.True(b.Asked);
        foreach (var x in l) { g.Press(x, Reply.Accepted, 61f); x.CanAccept = false; }
        l = g.Settle(l, l, 70f, true); b = Assert.Single(RecruitRule.ByPlayer(l));
        Assert.False(b.Answer); Assert.True(b.Asked);                                       // stays under "Needs You" while that is looked at
    }

    [Fact]
    public void What_fm_says_counts_in_the_end()
    {
        var g = new Replies(); var l = g.Settle(Four(), null, 0f, true); var d = l[0];
        g.Press(d, Reply.Accepted, 1f);
        Assert.Empty(g.Due(2f)); Assert.Equal(new[] { d.Id }, g.Due(1f + Replies.Slow)); Assert.Empty(g.Due(9f));   // looked at once more
        g.Settle(l, l, 2f, true); Assert.Equal(Reply.Accepted, d.Reply);
        g.Settle(l, l, 3f, true); Assert.Equal(Reply.None, d.Reply); Assert.True(RecruitRule.Waits(d));             // it can still be accepted: FM did not take it
        g.Press(d, Reply.Accepted, 10f); d.CanAccept = false; g.Settle(l, l, 20f, true); Assert.Equal(Reply.Accepted, d.Reply);
        g.Press(d, Reply.Rejected, 21f); d.CanAccept = true; d.CanEnd = false; g.Settle(l, l, 30f, true); Assert.Equal(Reply.Rejected, d.Reply);  // thought better of
        Assert.Equal("You rejected the offer from Club 1", RecruitRule.Where(d).Says);
        d.Code = 8; d.Answer = false; g.Settle(l, l, 40f, true); Assert.Equal(Reply.None, d.Reply);                 // FM has moved it on
        Assert.Equal(2, RecruitRule.Where(d).Step);
        d.Code = 1; g.Settle(l, l, 41f, true); Assert.Equal(Reply.None, d.Reply);                                   // and the old answer is not for a new offer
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
        g.Leave(); l = g.Settle(l.Where(x => !x.Left).ToList(), l, 4f, true); Assert.Equal("1 3 4", Ids(l));         // opened anew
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
        g.Leave(); l = g.Settle(l, l, 3f, true); Assert.Equal("9 4 2 3 1", Ids(l));         // opened anew: those that need an answer first, the most money first
        g.Press(l.Single(d => d.Id == "9"), Reply.Accepted, 4f); g.Leave(); l = g.Settle(l, l, 4f, true); Assert.Equal("9", Ids(l).Split(' ')[3]);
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
