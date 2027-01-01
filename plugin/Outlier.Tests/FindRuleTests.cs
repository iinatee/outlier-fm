using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using static Outlier.DealRule;

namespace Outlier.Tests;

public class FindRuleTests
{
    private static Prospect P(string name, double now = double.NaN, double could = double.NaN, int score = -1, double lo = double.NaN, double wage = double.NaN, double age = 24, By by = By.Scouts)
    {
        var p = new Prospect { Id = "r:" + name, Mask = 128, Words = "DM", Age = age, Score = score, Lo = lo, Hi = lo, Wage = wage, By = by, End = (2036, 6, 30) };
        p.P.Name = p.P.Raw = name;
        if (!double.IsNaN(now)) p.Now = Stars.Halves(now * 2, now * 2);
        if (!double.IsNaN(could)) p.Could = Stars.Halves(could * 2, could * 2);
        return p;
    }
    private static Prospect With(Prospect p, double each, params string[] keys) { foreach (var k in keys.Length > 0 ? keys : Keys) p.More.At[k] = (each, each); p.More.In = true; return p; }
    private static readonly string[] Keys = "Tackling|Passing|Positioning|Anticipation|Decisions|Composure|Work Rate|Teamwork".Split('|');

    private static (Recruiting F, Need N, FindView V) Club(params Prospect[] found)
    {
        var f = new Recruiting { Today = (2033, 10, 6), Told = Told.Attributes | Told.Back | Told.Joins | Told.Permit };
        f.Purse.Sign = "\u00a3"; f.Purse.Per = "p/w"; f.Purse.Transfer = 10e6; f.Purse.Wages = 100e3;
        var n = new Need { Mask = 128, At = Posn.Of(128) }; f.Needs.Add(n);
        var own = With(P("Cis Brandt", 3, 4, 50), 13); own.Ours = true; f.Own.Add(own); n.Own.Add(own);
        foreach (var p in found) { f.Found.Add(p); n.Targets.Add(p); }
        return (f, n, new FindView());
    }
    private static FindRule.Case Of(Prospect p, Action<FindView> how = null, Action<Recruiting> club = null) { var (f, n, v) = Club(p); how?.Invoke(v); club?.Invoke(f); return new FindRule.Seek(f, n, v).Of(p); }

    [Fact]
    public void Each_kind_counts_as_much_as_it_is_given()
    {
        var p = With(P("Jan Smit", 4, 5, 90, 2e6, 10e3, 20), 15);
        Assert.Equal(92, (int)FindRule.Evidence(0, p, 15, 13, new FindView(), new Purse()));
        Assert.Equal(94, FindRule.Evidence(1, p, 15, 13, new FindView(), new Purse()));
        int all = Of(p).Total, only = Of(p, v => v.W = new[] { 0, 0, 3, 0, 0 }).Total;
        Assert.Equal(90, only); Assert.InRange(all, 88, 95);
        Assert.Equal(50, Of(p, v => v.W = new int[5]).Total);
    }

    [Fact]
    public void What_is_not_known_counts_as_average_and_is_said_to_be_unknown()
    {
        var p = P("Jan Smit", by: By.Data); p.More.In = true;
        var c = Of(p);
        Assert.Equal(FindRule.Average, c.Total);
        Assert.Contains("ability", c.Unknown); Assert.Contains("attributes", c.Unknown); Assert.Contains("statistics", c.Unknown); Assert.Contains("whether they\u2019d join", c.Unknown);
        Assert.True(c.Dim); Assert.Empty(c.Against);
        // not asked yet: nothing is said about how much is known
        var q = P("Jan Bos"); Assert.True(double.IsNaN(Of(q).Known)); Assert.False(Of(q).Dim);
    }

    [Fact]
    public void Nobody_is_better_by_stars_he_does_not_have()
    {
        Assert.False(Of(P("A B", score: 99)).Better);
        Assert.True(Of(P("A B", 3.5)).Better);
        Assert.False(Of(With(P("A B", 3), 12)).Better);
        Assert.True(Of(With(P("A B", 3), 14)).Better);           // as many stars, and the role suits better
        Assert.Contains("Better than Brandt, your best there", Of(P("A B", 3.5)).For);
        Assert.Contains("Not as good as Brandt today", Of(P("A B", 2.5)).Against);
    }

    [Fact]
    public void A_position_with_nobody_in_it_has_no_one_to_beat()
    {
        var p = P("A B", 2); var (f, n, v) = Club(p); n.Own.Clear();
        var c = new FindRule.Seek(f, n, v).Of(p);
        Assert.True(c.Better); Assert.Equal("You have nobody in this position", c.For[0]); Assert.DoesNotContain(c.For.Concat(c.Against), s => s.Contains("than ,"));
    }

    [Fact]
    public void The_role_is_known_from_six_in_ten_of_what_it_needs()
    {
        var p = With(P("A B"), 14, Keys.Take(5).ToArray());
        Assert.Equal(14, FindRule.Role(p, Keys), 3);
        p.More.At.Remove(Keys[0]); Assert.True(double.IsNaN(FindRule.Role(p, Keys)));
        // a range of more than four is no knowledge
        var q = P("A B"); foreach (var k in Keys) q.More.At[k] = (8, 15);
        Assert.True(double.IsNaN(FindRule.Role(q, Keys)));
    }

    [Fact]
    public void The_roles_are_the_tactics_until_others_are_chosen()
    {
        var (f, n, v) = Club();
        n.With.Add(new TacticRole { Mask = 4, Name = "Half back", With = true, Keys = new[] { "Marking", "Positioning", "Passing" } });
        n.With.Add(new TacticRole { Mask = 8, Name = "Playmaker", With = true, Own = true, Keys = new[] { "Passing", "Vision", "Technique" } });
        n.Without.Add(new TacticRole { Mask = 1, Name = "Holding", Own = true, Keys = new[] { "Tackling", "Passing" } });
        Assert.Equal(new[] { "Passing", "Vision", "Technique", "Tackling" }, FindRule.Keys(n, v));
        v.Roles["DM"] = (4, 0);
        Assert.Equal("Half back", FindRule.Roles(n, v).With.Name); Assert.Equal("Holding", FindRule.Roles(n, v).Without.Name);
        Assert.Contains("Marking", FindRule.Keys(n, v));
        n.With.Clear(); n.Without.Clear(); Assert.Equal(Keys, FindRule.Keys(n, v));       // FM names no role: the position's own
    }

    [Fact]
    public void Who_is_left_out_and_why()
    {
        var dear = P("Dear", 4, lo: 12e6); var hurt = P("Hurt", 4, lo: 1e6); hurt.More.Back = 90; var bruised = P("Bruised", 4, lo: 1e6); bruised.More.Back = 20; bruised.Injured = true;
        var alien = P("Alien", 4, lo: 1e6); alien.More.Allowed = -1; var proud = P("Proud", 4, lo: 1e6); proud.More.Joins = -1; var no = P("No", 4, lo: 1e6);
        var (f, n, v) = Club(dear, hurt, bruised, alien, proud, no); v.Turned.Add("r:No");
        var s = new FindRule.Seek(f, n, v);
        Assert.Equal(new[] { "Bruised" }, s.Left.Select(c => c.P.P.Name));
        foreach (var (cut, _) in FindRule.Cuts(f.Told, v.Way)) Assert.Equal(1, s.Out(cut));
        v.Cuts = Cut.All & ~Cut.Price; Assert.Equal(2, new FindRule.Seek(f, n, v).Left.Count);
        Assert.Contains("\u00a32M over your budget", s.Of(dear).Against);
    }

    [Fact]
    public void What_FM_does_not_answer_is_no_reason_to_leave_anyone_out()
    {
        Assert.Equal(new[] { Cut.Price, Cut.Hurt, Cut.Turned }, FindRule.Cuts(Told.None, DealWay.Any).Select(c => c.Of));
        Assert.Equal(5, FindRule.Cuts(Told.Joins | Told.Permit | Told.Back, DealWay.Any).Count());
        // without the days until fit, someone injured now
        var p = P("A B", 3); p.Injured = true; Assert.Equal(Cut.Hurt, Of(p, null, f => f.Told = Told.None).Out);
        Assert.DoesNotContain("whether they\u2019d join", Of(p, null, f => f.Told = Told.None).Unknown);
    }

    [Fact]
    public void A_loan_goes_by_the_wage()
    {
        var p = P("A B", 3, lo: 50e6, wage: 20e3);
        Assert.Equal(Cut.Price, Of(p).Out); Assert.Equal(Cut.None, Of(p, v => v.Way = DealWay.Loan).Out);
        p.More.ForLoan = true; Assert.Equal(Cut.None, Of(p).Out); Assert.Equal(Cut.Price, Of(p, v => v.Way = DealWay.Buy).Out);
        Assert.Contains("Available on loan", Of(p, v => v.Way = DealWay.Loan).For);
        p.Wage = 120e3; Assert.Equal(Cut.Price, Of(p, v => v.Way = DealWay.Loan).Out);
    }

    [Fact]
    public void Everyone_once_and_every_source_counted()
    {
        var scouted = P("Scouted", 3, lo: 1e6); var both = P("Both", 3, lo: 1e6, by: By.Focus | By.Data); var data = P("Data", score: 80, lo: 1e6, by: By.Data);
        var listed = P("Listed", 3, lo: 1e6, by: By.Shortlist); var free = P("Free", 3, by: By.Scouts); free.Free = true; var dear = P("Dear", score: 70, lo: 20e6, by: By.Data);
        both.Hunts.Add(new Hunt { Name = "Central Europe" }); data.League = "Allsvenskan";
        var (f, n, v) = Club(scouted, both, data, listed, free, dear); f.Crowds["DM"] = new Crowd { All = 50, Over = 12 };
        var s = new FindRule.Seek(f, n, v);
        Assert.Equal(3, s.From(Src.Scouts)); Assert.Equal(1, s.From(Src.Shortlist)); Assert.Equal(50, s.From(Src.Leagues)); Assert.Equal(1, s.From(Src.Free));
        Assert.Equal(53, s.Checked);                              // 50 in the leagues, and three who aren't
        Assert.Equal(12, s.Out(Cut.Price)); Assert.Equal(5, s.Left.Count); Assert.Equal(41, s.Remain);
        Assert.Equal("Found by scouts, Central Europe", FindRule.FoundBy(both)); Assert.Equal("From your leagues, Allsvenskan", FindRule.FoundBy(data)); Assert.Equal("On your shortlist", FindRule.FoundBy(listed)); Assert.Equal("Found by your scouts", FindRule.FoundBy(scouted));
        v.From = Src.Shortlist | Src.Free; s = new FindRule.Seek(f, n, v);
        Assert.Equal(2, s.Checked); Assert.Equal(2, s.Remain); Assert.Equal(new[] { "Free", "Listed" }, s.Left.Select(c => c.P.P.Name).OrderBy(x => x));
        v.From = Src.None; Assert.Empty(new FindRule.Seek(f, n, v).Left); Assert.Equal(0, new FindRule.Seek(f, n, v).Checked);
    }

    [Fact]
    public void The_list_does_not_move_under_the_mouse()
    {
        var a = P("A", 3); var b = P("B", 3.5); var (f, n, v) = Club(a, b);
        string Now() => string.Join("", FindRule.Ordered(new FindRule.Seek(f, n, v)).Select(c => c.P.P.Name));
        Assert.Equal("BA", Now());
        a.Now = Stars.Halves(10, 10); Assert.Equal("BA", Now());              // what comes in while it is read changes nothing in the order
        var c = P("C", 5); f.Found.Add(c); n.Targets.Add(c); Assert.Equal("BAC", Now());
        n.Read = true; Assert.Equal("ACB", Now());                             // until all of it is in
        v.W = new[] { 0, 0, 0, 0, 3 }; b.Lo = 0; a.Lo = c.Lo = 9e6; Assert.Equal("BAC", Now());       // or something else is looked for
    }

    [Fact]
    public void The_leagues_best_by_each_purpose_are_asked_about()
    {
        var all = Enumerable.Range(0, 200).Select(i => (Who: i, Score: i % 100, Price: (i % 50) * 1e6, Age: 17.0 + i % 18)).ToList();
        var m = new Purse { Transfer = 20e6 };
        var t = FindRule.Top(all, FindRule.Weights(Want.Now), m, false, 24, 8);
        Assert.Equal(t.Count, t.Distinct().Count()); Assert.InRange(t.Count, 24, 48); Assert.All(t, i => Assert.True(all[i].Price <= 20e6));
        Assert.True(t.Take(24).Average(i => all[i].Score) > 60);
        Assert.Contains(FindRule.Top(all, FindRule.Weights(Want.Now), m, true, 24, 0), i => all[i].Price > 20e6);
    }

    [Fact]
    public void The_money_and_the_contract_speak_for_a_player()
    {
        var p = P("A B", 3, lo: 2.5e6, wage: 10e3); p.End = (2034, 6, 30);
        var c = Of(p); Assert.Contains("Uses 25% of your budget", c.For); Assert.Contains("Contract ends in June 2034", c.For);
        p.Free = true; Assert.Contains("No transfer fee", Of(p).For); Assert.DoesNotContain("Contract ends in June 2034", Of(p).For);
        var q = P("A B", 3); q.ValueText = "Not for sale"; Assert.Contains("Not for sale", Of(q).Against);
        q.Wage = 130e3; Assert.Contains("Wage is \u00a330K p/w more than you have left", Of(q).Against);
        Assert.Contains("No wage budget left", Of(q, null, f => f.Purse.Wages = -5e3).Against);
    }

    [Fact]
    public void An_injury_is_told_with_how_long()
    {
        var p = P("A B", 3); p.Injured = true; p.More.Back = 150; p.More.Hurt = "Torn knee ligaments";
        Assert.Equal("Torn knee ligaments, out for 5 months", Of(p).Against[0]);
        Assert.Equal("3 weeks", FindRule.For(21)); Assert.Equal("1 day", FindRule.For(1)); Assert.Equal("2 months", FindRule.For(60));
    }

    [Fact]
    public void Reports_wait_until_they_are_decided_on()
    {
        var a = P("A", 3); a.Grade = "B"; a.Days = 0; var b = P("B", 3); b.Grade = "B"; b.Days = 45; var c = P("C", 3, by: By.Data); c.Days = 0; var d = P("D", 3); d.Grade = "A"; d.Days = 2; d.Listed = true;
        var (f, _, v) = Club(a, b, c, d);
        Assert.Equal(new[] { "A" }, FindRule.News(f, v).Select(q => q.P.P.Name));
        v.Settled.Add("r:A"); Assert.Empty(FindRule.News(f, v));
    }

    [Fact]
    public void The_choice_is_kept()
    {
        var v = new FindView { Want = Want.Cover, W = new[] { 0, 1, 2, 3, 0 }, From = Src.Free, Cuts = Cut.None, Way = DealWay.Loan };
        var w = new FindView(); w.Take(v.Keep());
        Assert.Equal(v.Keep(), w.Keep());
        foreach (var s in new[] { "", null, "w=9,9,9,9,9;want=7;way=-1", "nonsense" }) { var x = new FindView(); x.Take(s); Assert.Equal(new FindView().Keep(), x.Keep()); }
    }

    [Fact]
    public void A_row_says_no_more_than_three_things()
    {
        foreach (var n in new double[] { 2, 3, 4 }) foreach (var at in new double[] { 9, 13, 17 })
        {
            var (f, a) = FindRule.Brief(Of(With(P("A B", n, 5, 80, 1e6, 1e3), at)));
            Assert.InRange(f.Count + a.Count, 1, 3); Assert.True(a.Count <= 1);
        }
    }

    // ---- what FM's words come to

    [Theory]
    [InlineData("Very interested", 1)] [InlineData("Would be keen to join", 1)] [InlineData("Likely", 1)]
    [InlineData("Might be interested", 0)] [InlineData("Would need persuading", 0)] [InlineData("Slightly interested", 0)]
    [InlineData("Not interested", -1)] [InlineData("Unlikely to join", -1)] [InlineData("No interest", -1)]
    [InlineData("", null)] [InlineData("Unknown", null)] [InlineData("N/A", null)]
    public void WhetherSomeoneWouldCome(string s, int? want) => Assert.Equal(want, FindRule.Joins(s));

    [Theory]
    [InlineData(false, "", 1)] [InlineData(true, "", 0)] [InlineData(null, "", 0)] [InlineData(true, "Unlikely", -1)] [InlineData(true, "Likely", 1)] [InlineData(true, "Not required", 1)]
    [InlineData(true, "Uncertain", 0)] [InlineData(true, "Not eligible", -1)] [InlineData(true, "Eligible", 1)] [InlineData(true, "20%", -1)] [InlineData(true, "75%", 1)] [InlineData(true, "50%", 0)]
    public void TheWorkPermit(bool? needed, string s, int want) => Assert.Equal(want, FindRule.Allowed(needed, s));

    [Theory]
    [InlineData("Transfer Listed", "", true, false)] [InlineData("Listed For Loan", "", false, true)] [InlineData("Available For Transfer", "Available For Loan", true, true)]
    [InlineData("Not For Sale", "Not Available For Loan", false, false)] [InlineData("Not Set", "", false, false)] [InlineData("", "", false, false)] [InlineData("Listed For Transfer Or Loan", "", true, true)]
    public void WhetherTheClubOffersThem(string a, string b, bool sale, bool loan) => Assert.Equal((sale, loan), FindRule.Offered(a, b));

    [Fact]
    public void WhereTheElevenStand()
    {
        var needs = new[] { "GK", "DC", "DL", "WBR", "MC", "ST" }.Select(k => new Need { Mask = Posn.Named(k).Mask, At = Posn.Named(k) }).ToList();
        // a goalkeeper; a centre-back; a right-back who is one only without the ball; a winger nobody has a place for: the nearest
        Assert.Equal(new[] { 0, 1, 3, 2, -1 }, FindRule.Stand(needs, new[] { (1, 1), (16, 16), (2048, 32), (4096, 512), (0, 0) }));
    }

    [Theory]
    [InlineData("Centre-Back-BallPlaying", "Centre back ball playing")] [InlineData("OPCentralDefender-Stopping", "Central defender stopping")] [InlineData(null, "")]
    public void ARoleByItsPicture(string file, string want) => Assert.Equal(want, FindRule.Plain(file));

    [Fact]
    public void WhoWasTurnedDownIsKeptByCareer()
    {
        var b = TurnedBook.Read("# who\nA\tl:1\tl:2\nB\tl:1\r\n\n");
        Assert.Equal(new[] { "l:1", "l:2" }, b.Of("A")); Assert.Equal(new[] { "l:1" }, b.Of("B")); Assert.Empty(b.Of("C"));
        b.Put("A", new[] { "l:3", "l:3", "" }); b.Put("B", Array.Empty<string>()); b.Put("", new[] { "l:9" });
        Assert.Equal("A\tl:3\n", b.Write()); Assert.Equal(new[] { "l:3" }, TurnedBook.Read(b.Write()).Of("A"));
        for (int i = 0; i < 30; i++) b.Put("c" + i, new[] { "x" });
        Assert.Empty(b.Of("A")); Assert.Equal(20, b.Write().Split('\n', StringSplitOptions.RemoveEmptyEntries).Length);
    }

    [Fact]
    public void FmsOwnListCountsAsTurnedDownUntilTakenBack()
    {
        var p = P("A B", 3); p.Id = "l:7"; var (f, n, v) = Club(p); var r = new RecruitView { Pos = n.At.Key };
        r.Find.Fms.Add("l:7"); v.Fms.Add("l:7");
        Assert.True((FindRule.Outs(p, v, f.Purse, f.Told) & Cut.Turned) != 0);
        Assert.True(FindPress.Do(r, "no", "l:7").HasFlag(FindPress.Did.Turned)); Assert.False(r.Find.No("l:7"));
        FindPress.Do(r, "no", "l:7"); Assert.True(r.Find.No("l:7")); Assert.Contains("l:7", r.Find.Turned);
    }
}
