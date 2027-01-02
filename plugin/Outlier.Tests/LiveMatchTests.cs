using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Outlier.Tests;

// The large live match (LiveRule.cs, MatchGridLive.cs)
public class LiveMatchTests
{
    private static LiveMan M(bool home, int no, float u, float v, uint back = 0) => new() { Home = home, No = no, U = u, V = v, Back = back == 0 ? home ? 0xFF0000u : 0x0000FFu : back };
    private static LivePlay Played(params (int Key, float U, float V)[] to)
    {
        var men = new List<LiveMan> { M(true, 4, 0.2f, 0.5f), M(true, 8, 0.35f, 0.5f), M(true, 9, 0.5f, 0.5f), M(false, 5, 0.6f, 0.5f) }; var p = new LivePlay(); float now = 1;
        foreach (var (key, u, v) in to) for (int i = 0; i < 20; i++) { p.Ball(now += 0.02f, 10, u, v); p.Men(now, men); } return p;
    }

    [Fact]
    public void A_move_counts_the_passes_of_one_side_and_ends_with_the_other()
    {
        var p = Played((0, .2f, .5f), (0, .35f, .5f), (0, .5f, .5f)); Assert.Equal(9, p.Key); Assert.Equal(2, p.Passes); Assert.Equal(3, p.Move.Count); Assert.True(p.On);
        p = Played((0, .2f, .5f), (0, .35f, .5f), (0, .5f, .5f), (0, .6f, .5f)); Assert.Equal(1005, p.Key); Assert.Equal(0, p.Passes); Assert.Single(p.Move);
    }
    [Fact]
    public void A_ball_that_flies_past_a_man_is_not_his()
    {
        var men = new List<LiveMan> { M(true, 4, 0.2f, 0.5f), M(true, 8, 0.3f, 0.5f), M(true, 9, 0.45f, 0.5f) }; var p = new LivePlay(); float now = 1; for (int i = 0; i < 20; i++) { p.Ball(now += 0.02f, 1, .2f, .5f); p.Men(now, men); }
        for (float u = .2f; u < .45f; u += .012f) { p.Ball(now += 0.02f, 1, u, .5f); p.Men(now, men); } for (int i = 0; i < 20; i++) { p.Ball(now += 0.02f, 1, .45f, .5f); p.Men(now, men); } Assert.Equal(9, p.Key); Assert.Equal(1, p.Passes);
    }
    [Fact]
    public void Another_highlight_begins_a_move_anew() { var p = Played((0, .2f, .5f), (0, .35f, .5f), (0, .95f, .1f)); Assert.Empty(p.Move); Assert.Equal(0, p.Passes); Assert.False(p.On); }

    [Fact]
    public void The_thirds_are_of_five_minutes_and_turn_with_the_sides()
    {
        var p = new LivePlay { HomeLeft = true }; float now = 1; Assert.Null(p.Thirds()); void Time(int minute, float u) { for (int i = 0; i < 20; i++) p.Ball(now += 0.1f, minute, u, .5f); }
        Time(1, .1f); Time(7, .5f); Time(8, .9f); var s = p.Thirds(); Assert.Equal(0, s[0]); Assert.InRange(s[1], .4f, .6f); p.HomeLeft = false; Time(9, .9f); s = p.Thirds(); Assert.InRange(s[0], .25f, .4f);
        foreach (var q in new[] { new[] { .333f, .333f, .334f }, new[] { .005f, .005f, .99f }, new[] { 1f, 0, 0 } }) Assert.Equal(100, LivePlay.Whole(q).Sum());
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Each_man_is_of_his_own_side(bool awayFirst)
    {
        var home = new[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11 }; var away = new[] { 1, 22, 3, 24, 5, 26, 27, 8, 29, 30, 31 }; var l = new List<(int, uint)>(); foreach (bool h in awayFirst ? new[] { false, true } : new[] { true, false }) foreach (int no in h ? home : away) l.Add((no, no == 1 ? h ? 0x111111u : 0x222222u : h ? 0xFF0000u : 0xFFFFFFu));
        var s = LivePlay.Sides(l, home, away); for (int i = 0; i < 22; i++) Assert.Equal(i < 11 != awayFirst, s[i]);
        var men = Enumerable.Range(0, 22).Select(i => M(s[i] == true, l[i].Item1, i / 22f, .5f, l[i].Item2)).ToList(); foreach (bool h in new[] { true, false }) Assert.Equal(1, men[LivePlay.Keeper(men, h)].No);
        Assert.All(LivePlay.Sides(new List<(int, uint)>(), home, away), q => Assert.Null(q));
    }

    [Fact]
    public void Places_come_out_as_FM_draws_them_however_its_pitch_lies()
    {
        var m = LiveMap.Of(10, 20, 410, 20, 10, 280); Assert.Equal((.25f, .5f), m.At(.25f, .5f)); m = LiveMap.Of(410, 280, 10, 280, 410, 20); var (u, v) = m.At(.25f, .1f); Assert.Equal(.75f, u, 0.001f); Assert.Equal(.9f, v, 0.001f);
        m = LiveMap.Of(10, 280, 10, 20, 410, 280); (u, v) = m.At(.25f, .1f); Assert.Equal(.1f, u, 0.001f); Assert.Equal(.75f, v, 0.001f); Assert.False(LiveMap.Of(0, 0, 0, 0, 0, 0).Is); Assert.False(LiveMap.Of(float.NaN, 0, 1, 0, 0, 1).Is);
    }

    [Theory, MemberData(nameof(MatchGridTests.Rooms), MemberType = typeof(MatchGridTests))]
    public void It_has_its_place_on_every_screen(float w, float h)
    {
        var (x, y, sw, sh) = MatchGrid.SceneAt(w, h); foreach (string k in MatchGrid.UnderLive) { var (a, b, c, d) = MatchGrid.Place(k, w, h); Assert.True(a >= x - 1 && b >= y - 1 && a + c <= x + sw + 1 && b + d <= y + sh + 1, k); }
        var said = MatchGrid.SaidAt(w, h); Assert.True(y + sh <= said.Y); var (s, top) = MatchGrid.Standing(w, h); Assert.True(s.High > 150, $"{s.High}"); foreach (var (u, v) in new[] { (0f, 0f), (1f, 0f), (0f, 1f), (1f, 1f) }) { var (px, py) = s.At(u, v); Assert.InRange(px, 0, s.W); Assert.InRange(py, s.Top + MatchGrid.Stand.Back - 1, s.H - MatchGrid.Stand.Foot); }
        foreach (var f in new[] { MatchStages.Late(), MatchStages.Start(), new StageFacts() })
        {
            var page = MatchGrid.Scene(f, w, h); var play = new LivePlay(); var man = f.Now.Home.Men.FirstOrDefault(); page.Add(MatchGrid.FootTile(f, w, h, play, man, null)); page.Add(MatchGrid.GoalTile(f, w, h, new NowEvent { Kind = NowKind.Own, Who = "Papastathopoulos", Minute = 90 }, man)); page.Add(MatchGrid.MoveTile(w, h, play));
            Assert.Equal(page.Kids.Count, page.Kids.Select(k => k.Key).Distinct().Count()); Assert.All(page.Kids, t => Assert.True(t.X >= -0.5f && t.Y >= -0.5f && t.X + t.W <= sw + 0.5f && t.Y + t.H <= sh + 0.5f, t.Key));
            Assert.Equal(2, page.Kids.SelectMany(All).Count(b => b.Do == "live:small"));
        }
        static IEnumerable<Bx> All(Bx b) => new[] { b }.Concat((b.Kids ?? new()).SelectMany(All));
    }

    [Fact]
    public void Names_of_those_near_do_not_lie_on_one_another()
    {
        var s = MatchGrid.Standing(2258, 786).S; var dice = new Random(7); for (int t = 0; t < 50; t++)
        {
            var men = Enumerable.Range(1, 22).Select(i => M(i < 12, i, .5f + (float)dice.NextDouble() * .25f, .3f + (float)dice.NextDouble() * .4f)).ToList(); var who = men.Select(m => new NowMan { No = m.No, Shirt = "Aubameyang " + m.No }).ToList(); var l = MatchGrid.Named(s, men, who, .6f, .5f, 0); Assert.DoesNotContain(0, l);
            foreach (int a in l) foreach (int b in l) if (a < b) { var (ax, ay) = s.At(men[a].U, men[a].V); var (bx, by) = s.At(men[b].U, men[b].V); float need = (MatchGrid.NameW(who[a].Says) * MatchGrid.Stand.K(men[a].V) + MatchGrid.NameW(who[b].Says) * MatchGrid.Stand.K(men[b].V)) / 2; Assert.True(Math.Abs(ax - bx) >= need || Math.Abs(ay - by) >= 16); }
        }
    }
    [Fact]
    public void A_press_opens_the_stand_only_where_FM_can_be_read() { var g = new GridState { Scene = true, Large = true }; g.Begins(); Assert.False(g.Scene || g.Large); }

    // As FM gave them on 2 Jan 2027: both squads with their benches, 22 and 23, every one of them with a place on the pitch
    [Fact]
    public void Of_two_squads_only_the_elevens_play()
    {
        var sides = Enumerable.Range(0, 45).Select(i => (bool?)(i < 22)).ToList(); bool Eleven(int i) => i < 11 || i is >= 22 and < 33; var all = Enumerable.Repeat(true, 45).ToArray(); var eleven = Enumerable.Range(0, 45).Select(Eleven).ToArray();
        var (on, by) = LivePlay.Playing(sides, eleven, all, all); Assert.Equal((22, 0), (on.Count(q => q), by)); Assert.Equal(eleven, on);
        // the elevens aren't known yet, FM's pitch shows everybody: what FM calls them
        (on, by) = LivePlay.Playing(sides, new bool[45], all, eleven); Assert.Equal(2, by); Assert.Equal(eleven, on); (on, by) = LivePlay.Playing(sides, null, eleven, all); Assert.Equal(1, by);
        // a man sent off is still a match; two sides of everybody are not, nor is a list of another length
        var ten = eleven.ToArray(); ten[4] = false; Assert.Equal(21, LivePlay.Playing(sides, ten).On.Count(q => q)); (on, by) = LivePlay.Playing(sides, all, new bool[3]); Assert.Equal(-1, by); Assert.DoesNotContain(true, on);
    }
}
