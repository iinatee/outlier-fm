using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Outlier.Tests;

// The staff offers page (StaffOffersRule, StaffOffersPlan): where an offer belongs, whether there are enough of them, and what can be pressed
public class StaffOffersTests
{
    private static StaffJob J(string name, int count, int places, params string[] jobs)
    {
        var j = new StaffJob { Name = name, Type = "t" + name, Count = count, Limit = places, Places = places };
        for (int i = 0; i < jobs.Length; i++) j.Now.Add(new StaffMan { Key = name + i, Job = jobs[i], P = new Named(name + i) });
        return j;
    }
    private static List<StaffDept> Depts() => new()
    {
        new StaffDept { Name = "Coaching", Jobs = { J("Manager", 1, 1), J("Coaches", 3, 5, "Assistant Manager", "Coach", "Goalkeeping Coach"), J("Set Piece Coach", 0, 1), J("Performance Analyst", 2, 4) } },
        new StaffDept { Name = "Recruitment", Jobs = { J("Scouts", 11, 12), J("Loan Manager", 0, 1), J("Recruitment Analyst", 3, 3) } },
        new StaffDept { Name = "Medical", Jobs = { J("Physios", 3, 4), J("Doctor", 1, 1) } },
    };
    private static StaffMan O(string job, int code = 8, string key = "new", bool answer = false) => new() { Key = key, Job = job, Wage = "\u00a35K p/w", P = new Named(key), D = new Dealing { In = true, Code = code, Id = key, Answer = answer } };

    [Theory]
    [InlineData("Assistant Manager", "Coaches")]        // one of the staff has it
    [InlineData("Coach", "Coaches")]
    [InlineData("Fitness Coach", "Coaches")]            // nobody has it: a coach, by the word
    [InlineData("Under 21s Manager", "Coaches")]
    [InlineData("Manager", "Manager")]
    [InlineData("Set Piece Coach", "Set Piece Coach")]  // a coach with places of their own
    [InlineData("Performance Analyst", "Performance Analyst")]
    [InlineData("Recruitment Analyst", "Recruitment Analyst")]
    [InlineData("Scout", "Scouts")]
    [InlineData("Physio", "Physios")]
    [InlineData("Loan Manager", "Loan Manager")]
    public void An_offer_goes_to_the_group_its_job_is_in(string job, string group) => Assert.Equal(group, StaffOffersRule.Group(job, Depts())?.Name);

    [Fact]
    public void In_another_language_the_staff_and_fms_numbers_tell()
    {
        var d = new List<StaffDept> { new() { Name = "Coaching", Jobs = { J("Trainer", 2, 5, "Co-Trainer", "Trainer"), J("Standardtrainer", 0, 1) } } };
        d[0].Jobs[0].Type = "12";
        Assert.Equal("Trainer", StaffOffersRule.Group("Co-Trainer", d).Name);
        Assert.Null(StaffOffersRule.Group("Torwarttrainer", d));
        Assert.Equal("Trainer", StaffOffersRule.Group("Torwarttrainer", d, new[] { ("Arzt", "9"), ("Torwarttrainer", "12") }).Name);
    }

    [Fact]
    public void A_job_of_no_group_is_shown_without_a_verdict()
    {
        var d = Depts(); var j = StaffOffersRule.Place(O("Head of Player Care"), d);
        Assert.False(j.Known); Assert.Equal(0, j.Over); Assert.Equal("", StaffOffersRule.Says(j).Text); Assert.Contains(j, d.SelectMany(q => q.Jobs));
        Assert.Same(j, StaffOffersRule.Place(O("Head of Player Care", key: "other"), d)); Assert.Equal(2, j.Out);
    }

    [Theory]
    [InlineData(14, 15, 2, "1 too many")]
    [InlineData(14, 15, 1, "Enough")]
    [InlineData(2, 4, 1, "1 short")]
    [InlineData(0, 1, 0, "1 short")]
    [InlineData(1, 1, 0, "Full")]
    [InlineData(2, 1, 0, "1 too many")]
    public void Enough_too_many_or_short(int staff, int places, int offers, string says)
    {
        var j = J("Coaches", staff, places); for (int i = 0; i < offers; i++) j.Offers.Add(O("Coach", key: "o" + i));
        Assert.Equal(says, StaffOffersRule.Says(j).Text);
    }

    [Fact]
    public void An_offer_nothing_comes_of_takes_no_place()
    {
        var j = J("Physio", 3, 4); j.Offers.Add(O("Physio", 13)); j.Offers.Add(O("Physio", 6, "b"));
        Assert.Equal(0, j.Out); Assert.Equal("1 short", StaffOffersRule.Says(j).Text);
        j.Offers.Add(O("Physio", 8, "c")); Assert.Equal("Enough", StaffOffersRule.Says(j).Text);
    }

    // Whether FM counts someone who only has an offer isn't known: once either way
    [Fact]
    public void Nobody_is_counted_twice()
    {
        var j = J("Coaches", 3, 3, "Coach", "Coach", "Coach"); j.Offers.Add(O("Coach", key: "Coaches1"));
        Assert.Equal((2, 1, 0), (j.Staff, j.Out, j.Over)); Assert.Equal("Enough", StaffOffersRule.Says(j).Text);
    }

    [Fact]
    public void One_who_leaves_leaves_a_place()
    {
        var j = J("Scout", 12, 12); Assert.Equal("1 short", StaffOffersRule.Says(j, 1).Text);
        j.Offers.Add(O("Scout")); Assert.Equal("1 too many", StaffOffersRule.Says(j).Text); Assert.Equal("Enough", StaffOffersRule.Says(j, 1).Text);
    }

    [Theory]
    [InlineData("\u00a3125K p/w", "", "\u00a395K")]
    [InlineData("\u00a3125K p/w", "\u00a331.5K p/w", "\u00a393.5K")]     // FM's own sum comes first
    [InlineData("\u00a3125K p/w", "(\u00a331.5K p/w)", "\u00a393.5K")]
    [InlineData("\u00a31.3M p/a", "\u00a310K p/w", "\u00a3780K")]
    [InlineData("\u00a320K p/w", "\u00a331.5K p/w", "\u221211.5K")]
    [InlineData("", "\u00a31K p/w", "")]
    [InlineData("\u00a3125K", "\u00a31K p/w", "")]
    public void Wages_left_once_all_have_signed(string left, string sum, string after)
    {
        string s = StaffOffersRule.After(left, sum, new[] { "\u00a315K p/w", "\u00a315K p/w" });
        Assert.Equal(after.Replace("\u2212", "\u2212\u00a3"), s);
    }
    [Fact] public void An_unknown_wage_leaves_the_sum_unsaid() => Assert.Equal("", StaffOffersRule.After("\u00a3125K p/w", "", new[] { "\u00a315K p/w", "" }));

    [Fact]
    public void One_that_needs_an_answer_is_shown_first()
    {
        var f = Hires.Facts(); Assert.Equal("Mateo Villacorta", f.Offers.First(o => o.Key == f.Chosen).P.Name);     // of a job with too many
        f = Hires.Facts(many: true); var chosen = f.Offers.First(o => o.Key == f.Chosen); Assert.True(chosen.Answer);
        var coaches = f.Jobs.First(j => j.Title == "Coaches"); Assert.True(coaches.Offers[0].Answer); Assert.True(coaches.Offers[^1].Over);
        string other = coaches.Offers[2].Key; f.Chosen = other; StaffOffersRule.Order(f); Assert.Equal(other, f.Chosen);       // the choice stays
        coaches.Offers.RemoveAt(2); StaffOffersRule.Order(f); Assert.NotEqual(other, f.Chosen);
    }

    private sealed class Desk : AnswerDesk
    {
        internal override bool Unsure => false;
        internal override string Says(FmAct act) => ""; internal override bool Current(FmAct act) => true; internal override void Heard(FmAct act) { }
        internal override bool Pressed(float now, FmAct act, bool can, bool going, int held) => true;
    }
    private static IEnumerable<Bx> In(Bx b) { yield return b; foreach (var k in b.Kids ?? new()) foreach (var q in In(k)) yield return q; }

    [Fact]
    public void Every_answer_stands_for_the_one_it_is_beside()
    {
        var desk = new Desk(); var f = Hires.Facts(2, many: true); var acts = In(StaffOffersPlan.Build(f, new() { Desk = desk }, 2061, 889)).Where(b => b.Act != null).Select(b => b.Act).ToList();
        var ends = acts.Where(a => a.Id == RecruitDraw.Do.WithdrawContract).ToList();
        Assert.Equal(f.Offers.Count(o => !o.Over) + 1, ends.Count);                          // one a row, and the chosen one's at the right; none for an offer that is over
        Assert.All(ends, a => { Assert.Equal("", a.Cell); Assert.Equal("", a.After); Assert.Same(desk, a.Desk); Assert.NotEqual("", a.Offer); Assert.NotEqual("", a.Key); });
        var cells = acts.Where(a => a.Cell != "").ToList(); Assert.Equal(6, cells.Count);
        Assert.All(cells, a => { Assert.Same(desk, a.Desk); Assert.NotEqual("", a.Offer); });       // not to be pressed while its own page is read again, whatever the transfer offers do
        Assert.Equal(new[] { "Accept", "Negotiate", "Reject" }, cells.Take(3).Select(a => a.Text));
    }

    // 0.49.0: "Head of Youth Develo..." twice in the panel of the chosen one, beside his name and in the row of who has the job now
    [Theory]
    [InlineData(2061, 889)]
    [InlineData(StaffOffersPlan.MinW, StaffOffersPlan.MinH)]
    public void The_longest_job_stands_whole_beside_the_chosen_one(float w, float h)
    {
        var words = In(StaffOffersPlan.Build(Hires.LongJob(), null, w, h)).Select(b => b.Text ?? "").ToList();
        Assert.Contains("Head of Youth Development", words); Assert.DoesNotContain(words, s => s.StartsWith("Head of Youth") && s.EndsWith("\u2026"));
        Assert.Contains("Compensation", words); Assert.Contains("Obscure", words);
    }

    [Fact]
    public void Nothing_is_said_to_be_none_before_fm_has_answered()
    {
        var words = In(StaffOffersPlan.Build(new StaffOffersFacts(), null, 2061, 889)).Select(b => b.Text ?? "").ToList();
        Assert.DoesNotContain(words, s => s == "None" || s.StartsWith("No ") || s.StartsWith("You have no")); Assert.Contains(words, s => s.StartsWith("Reading"));
    }

    [Fact]
    public void Said_is_another_when_anything_shown_is()
    {
        string was = StaffOffersRule.Said(Hires.Facts(1)); Assert.Equal(was, StaffOffersRule.Said(Hires.Facts(1)));
        foreach (var change in new Action<StaffOffersFacts>[] { f => f.Offers.First().D.Status = "x", f => f.Jobs.First().Places++, f => f.Jobs.First().Count++, f => f.Leaving[0].Man.D.CanAccept = false, f => f.Offers.First().D.Ref = "x", f => f.Wages = "x", f => f.Jobs.First(j => j.Now.Count > 0).Now[0].Wage = "x" })
        { var f = Hires.Facts(1); change(f); Assert.NotEqual(was, StaffOffersRule.Said(f)); }
    }

    [Theory]
    [InlineData(320, "Goalkeeping Coach, \u00a34.25K p/w")]
    [InlineData(200, "Goalkeeping Coach, \u00a34.25K")]
    public void A_wage_is_never_cut(float w, string says) => Assert.Equal(says, StaffOffersPlan.Pay("Goalkeeping Coach", "\u00a34.25K p/w", w));
    [Fact] public void A_job_is_cut_before_its_wage() { string s = StaffOffersPlan.Pay("Head of Youth Development", "\u00a34.25K p/w", 150); Assert.EndsWith("\u2026, \u00a34.25K", s); }

    // FM shows a moment later what came of an answer
    [Fact]
    public void An_answer_is_said_at_once_and_counts()
    {
        var f = Hires.Facts(2); var gone = f.Offers.First(o => o.Key == f.Chosen); var job = f.Jobs.First(j => j.Offers.Contains(gone)); int over = job.Over;
        gone.D.Reply = Reply.Ended; f.Leaving[0].Man.D.Reply = Reply.Accepted; f.Leaving[1].Man.D.Answer = true; f.Leaving[1].Man.D.Reply = Reply.Rejected;
        Assert.Equal(over - 1, job.Over); Assert.False(f.Leaving[0].Man.Answer);
        var all = In(StaffOffersPlan.Build(f, null, 2061, 889)).ToList(); string[] said = all.Select(b => b.Text ?? "").ToArray();
        Assert.Equal(2, said.Count(s => s == "Withdrawn")); Assert.Contains("Accepted", said); Assert.Contains("Rejected", said);
        Assert.DoesNotContain(all, b => b.Act is { } a && (a.Cell != "" || a.Offer == gone.D.Id));           // no button is left for one that was answered
    }

    [Fact]
    public void An_answered_offer_keeps_its_place()
    {
        var f = Hires.Facts(many: true); var g = new Replies(); void Settle() { g.Settle(f.Offers.Select(o => o.D).ToList(), null, 10, true); StaffOffersRule.Order(f); }
        Settle(); string rows = StaffOffersRule.Rows(f); var first = f.Jobs.First(j => j.Title == "Coaches").Offers[0];
        g.Press(first.D, Reply.Ended, 10); Settle(); Assert.Equal(Reply.Ended, first.D.Reply); Assert.Equal(rows, StaffOffersRule.Rows(f));
    }

    // FM's own words of 0.48.1's run: its name says which coaches it counts
    [Theory]
    [InlineData("Coach", true)]
    [InlineData("Goalkeeping Coach", true)]
    [InlineData("Fitness Coach", true)]
    [InlineData("Under 18s Coach", false)]
    [InlineData("Under 18s Manager", false)]
    public void Fms_name_says_which_coaches_share_their_places(string job, bool there)
    {
        var d = new List<StaffDept> { new() { Name = "Coaching", Jobs = { J("Assistant Manager", 1, 1, "Assistant Manager"), J(Hires.Coaches, 8, 13), J("Set Piece Coach", 1, 1) } } };
        Assert.Equal(there ? "Coaches" : null, StaffOffersRule.Group(job, d)?.Title);
        d[0].Jobs[1].Now.Add(new StaffMan { Key = "a", Job = job, P = new Named("a") }); Assert.Equal("Coaches", StaffOffersRule.Group(job, d).Title);       // one of them has it: then it does
    }
    [Fact] public void A_name_without_brackets_is_whole() { Assert.Equal("Scout", J("Scout", 1, 1).Title); Assert.Empty(J("Scout", 1, 1).Kinds); }

    // FM asks "Withdraw offer?" itself: ours asks nothing, and says nothing until that is answered
    private static FmQuestion Pressed_() { var q = new FmQuestion(); q.Press("7", 10); Assert.Equal(FmQuestion.End.None, q.Look(false, 10.1f)); Assert.True(q.Opened(10.2f)); Assert.Equal(FmQuestion.End.None, q.Look(false, 10.2f)); Assert.Equal(FmQuestion.End.None, q.Look(true, 10.3f)); return q; }
    [Fact] public void Yes_is_a_yes_once_the_window_is_gone() { var q = Pressed_(); q.Yes(); Assert.Equal(FmQuestion.End.None, q.Look(true, 40)); Assert.Equal(FmQuestion.End.Yes, q.Look(false, 40.1f)); q.Clear(); Assert.Equal(FmQuestion.End.None, q.Look(false, 41)); }
    [Fact] public void No_leaves_all_as_it_was_and_it_can_be_pressed_again()
    {
        var q = Pressed_(); Assert.Equal(FmQuestion.End.No, q.Look(false, 12)); q.Clear();
        var l = new AnswerLock(); Assert.True(l.Down("7", "w", 10)); l.Pressed("7", 10.1f); Assert.False(l.Shut("7", 12, false)); Assert.True(l.Down("7", "w", 12));
        q.Press("7", 12); Assert.True(q.Opened(12.1f)); q.Yes(); q.Look(true, 12.2f); Assert.Equal(FmQuestion.End.Yes, q.Look(false, 13));
    }
    // Esc closes the window without any of its buttons
    [Fact] public void Esc_is_no_yes_however_long_it_stood() { var q = Pressed_(); for (float t = 11; t < 60; t++) Assert.Equal(FmQuestion.End.None, q.Look(true, t)); Assert.Equal(FmQuestion.End.No, q.Look(false, 60)); }
    [Fact] public void A_yes_before_doesnt_count_for_the_next() { var q = Pressed_(); q.Yes(); q.Press("8", 20); Assert.True(q.Opened(20.1f)); q.Look(true, 20.2f); Assert.Equal(FmQuestion.End.No, q.Look(false, 21)); }
    [Fact] public void Another_question_much_later_isnt_ours() { var q = new FmQuestion(); q.Press("7", 10); q.Look(false, 13.5f); Assert.False(q.Opened(13.6f)); Assert.Null(q.Offer); q.Yes(); Assert.Equal(FmQuestion.End.None, q.Look(false, 14)); }
    [Fact] public void An_answer_taken_back_is_forgotten() { var g = new Replies(); var d = new Dealing { Id = "7", Code = 8 }; g.Press(d, Reply.Ended, 10); g.Undo("7"); g.Settle(new List<Dealing> { d }, null, 11, true); Assert.Equal(Reply.None, d.Reply); }
}
