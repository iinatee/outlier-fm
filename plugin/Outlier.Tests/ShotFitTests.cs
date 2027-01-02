using System;
using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;

public class ShotFitTests
{
    private static int _at = 100;
    // a shot of the engine's: across from the attacker's left and down from the goal line, at the end the side attacks. turned: the engine's pitch is the other way round
    private static EngineShot E(int side, float across, float down, int man = 1, bool up = true, bool turned = false, int kind = ShotMemory.Shot) { float x = across - 34; if (turned) x = -x; if (!up) x = -x; _at += 10; return new EngineShot { Key = _at, Slice = _at, Kind = kind, Side = side, Man = man, X = x, Y = up ? 52.5f - down : down - 52.5f }; }
    private static NowShot S(float across, float down, int no, int step) => new() { Cell = ShotMemory.Cell(across, down, LastMatchPlan.Cells), No = no, Step = step, Xg = .1 };
    private static readonly NowShot[] None = Array.Empty<NowShot>();
    private static void At(NowShot q, float across, float down) { Assert.Equal((double)across, q.Across, 2); Assert.Equal((double)down, q.Down, 2); }

    [Theory]
    [InlineData(0, 1, false)]
    [InlineData(1, 0, true)]
    [InlineData(1, 2, true)]
    public void Which_side_and_which_way_come_from_FMs_own_count(int home, int away, bool turned)
    {
        var f = new ShotFit(); var h = new[] { S(20, 10, 9, 1), S(50, 20, 7, 2) }; var a = new[] { S(33, 4, 5, 3), S(60, 10, 6, 4) };
        f.Take(1, 34, 52.5f, new[] { E(home, 20, 10, 1, true, turned), E(home, 50, 20, 2, false, turned), E(away, 33, 4, 3, true, turned), E(away, 60, 10, 4, false, turned) });
        Assert.True(f.Place(h, a)); At(h[0], 20, 10); At(h[1], 50, 20); At(a[0], 33, 4); At(a[1], 60, 10); Assert.Equal((home, away, turned), (f.Sure.Value.Home, f.Sure.Value.Away, f.Sure.Value.Turned)); Assert.False(f.Place(h, a));
    }

    [Fact]
    public void Nothing_is_placed_that_could_lie_on_the_other_side_too()
    {
        var f = new ShotFit(); var q = S(30, 9, 9, 1); var l = new List<EngineShot> { E(0, 30, 9) }; f.Take(1, 34, 52.5f, l); Assert.False(f.Place(new[] { q }, None)); Assert.False(q.Exact); Assert.Equal(2, f.Ways);
        var two = S(16, 12, 7, 2); l.Add(E(0, 16, 12)); f.Take(1, 34, 52.5f, l); Assert.True(f.Place(new[] { q, two }, None)); At(q, 30, 9); At(two, 16, 12);
    }

    [Fact]
    public void A_shot_FM_has_not_counted_yet_waits_and_one_that_lies_elsewhere_gets_no_spot()
    {
        var f = new ShotFit(); var l = new[] { E(0, 16, 12), E(0, 50, 20) }; f.Take(1, 34, 52.5f, l); var one = S(16, 12, 7, 1); Assert.True(f.Place(new[] { one }, None)); At(one, 16, 12);
        var wrong = S(60, 5, 7, 2); Assert.False(f.Place(new[] { one, wrong }, None)); Assert.False(wrong.Exact); At(one, 16, 12);
        Assert.False(new ShotFit().Place(new[] { S(16, 12, 7, 1) }, None));
    }

    [Fact]
    public void A_hair_over_the_edge_of_an_area_is_in_it_half_the_pitch_away_is_not()
    {
        var f = new ShotFit(); f.Take(1, 34, 52.5f, new[] { E(0, 16, 16.8f) }); var q = S(16, 12, 7, 1); Assert.True(f.Place(new[] { q }, None)); At(q, 16, 16.8f);
        f = new ShotFit(); f.Take(1, 34, 52.5f, new[] { E(0, 16, 12), E(0, 30, 60) }); q = S(16, 12, 7, 1); var far = S(30, 60, 7, 2); Assert.True(f.Place(new[] { q, far }, None)); Assert.False(far.Exact);
    }

    [Fact]
    public void Two_mens_counted_together_are_told_apart_by_the_engines_man_or_not_at_all()
    {
        var l = new List<EngineShot> { E(0, 15, 12, 4), E(0, 20, 13, 8), E(0, 16, 9, 4) }; var was = S(15, 12, 9, 1); var x = S(16, 9, 7, 2); var y = S(20, 13, 9, 2);
        var f = new ShotFit(); f.Take(1, 34, 52.5f, l); Assert.True(f.Place(new[] { was, x, y }, None)); Assert.False(x.Exact); At(y, 16, 9);
        l.Insert(0, E(0, 50, 20, 8)); l[0].Slice = l[0].Key = 1; var early = S(50, 20, 7, 0); f.Take(1, 34, 52.5f, l); Assert.True(f.Place(new[] { early, was, x, y }, None)); At(x, 20, 13);
    }

    [Fact]
    public void The_engines_notes_may_begin_anew_and_a_penalty_may_be_noted_apart()
    {
        var f = new ShotFit(); var one = S(16, 12, 7, 1); f.Take(1, 34, 52.5f, new[] { E(0, 16, 12) }); Assert.True(f.Place(new[] { one }, None)); var pen = S(34, 11, 9, 2);
        f.Take(1, 34, 52.5f, new[] { E(0, 34, 11, 2, false, false, ShotMemory.Kick) }); Assert.True(f.Place(new[] { one, pen }, None)); At(pen, 34, 11); Assert.True(f.Sure.Value.Kicks);
        f.Take(2, 34, 52.5f, Array.Empty<EngineShot>()); Assert.Null(f.Sure); Assert.False(f.Place(new[] { S(16, 12, 7, 1) }, None));
    }

    [Fact]
    public void A_report_needs_enough_of_them_to_be_this_match()
    {
        var f = new ShotFit(); f.Take(1, 34, 52.5f, new[] { E(0, 16, 12) }); var q = S(16, 12, 7, 1); Assert.False(f.Place(new[] { q }, None, 6)); Assert.False(q.Exact);
    }

    // ---- the drawing ----

    private static IEnumerable<Bx> All(Bx b) => new[] { b }.Concat((b.Kids ?? new()).SelectMany(All));
    private static string Words(Bx b) => string.Join("|", All(b).Where(k => k.Text != null).Select(k => k.Text));

    [Fact]
    public void Both_maps_have_the_same_figures_and_a_mark_for_each_shot()
    {
        var f = MatchGrids.Exact(MatchGrids.Over()); var s = f.Now.Away; var page = new Bx { W = 400, H = 300 }; ShotMap.Small(page, f, "ashots", false, 0, 0, 312, 212, "Shots"); var large = MatchWide.Build(f, false, "shots", 638, 742);
        foreach (var t in new[] { page, large }) { Assert.Equal(9, All(t).Count(k => k.Tip != null)); string w = Words(t); foreach (string q in new[] { "2|goals", "9|shots", "1.22|xG" }) Assert.Contains(q, w); } Assert.Contains("5|on target", Words(large)); Assert.DoesNotContain("exact spot", Words(large)); Assert.Contains("10 m", Words(large));
        var area = MatchWide.Build(MatchGrids.Over(), false, "shots", 638, 742); Assert.Contains("exact spot unknown", Words(area)); Assert.Contains("Box, centre", Words(area));
    }

    [Fact]
    public void A_far_shot_still_lies_on_the_map_and_loading_is_said()
    {
        var f = MatchGrids.Over(); var l = f.Now.Away.Log.All; l.Clear(); l.Add(new NowShot { Cell = 12, Minute = 3, No = 9, Xg = .01, Across = 30, Down = 41 }); var page = new Bx { W = 400, H = 300 }; ShotMap.Small(page, f, "ashots", false, 0, 0, 312, 212, "Shots");
        var g = All(page).First(k => k.Kids?.Any(q => q.Tip != null) == true); var m = g.Kids.Last(q => q.Tip != null); Assert.True(m.Y + m.H <= g.H + 0.5f);
        l.Clear(); f.Now.Away.Shots[3] = (1, .2); page = new Bx { W = 400, H = 300 }; ShotMap.Small(page, f, "ashots", false, 0, 0, 312, 212, "Shots"); Assert.Contains("Loading", Words(page));
    }
}
