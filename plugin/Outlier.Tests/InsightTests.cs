using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Outlier.Tests;

[Collection("the scale")]      // compares colours, which ScaleTests changes: never at the same time
public class InsightTests
{
    // 18 clubs; ours (index 0) has the figures given
    private static List<Insight.Pt> Clubs(float x, float y, Func<int, float> fx, Func<int, float> fy, float played = 6, Func<int, float> joined = null) =>
        Enumerable.Range(0, 18).Select(i => new Insight.Pt { X = i == 0 ? x : fx(i), Y = i == 0 ? y : fy(i), Own = i == 0, Name = i == 0 ? "Roda" : "Club " + i, Played = played, Joined = joined?.Invoke(i) ?? float.NaN }).ToList();

    private static Insight.Plan Tackles(float rate, float played) =>
        Insight.Choose("Tackling", "Tackles Attempted per Game", "Tackles Won Ratio (%)", true, Clubs(17, rate, i => 14 + i * 0.4f, i => 70 + i % 5, played));

    [Fact]
    public void A_rate_and_its_tries_make_a_funnel_that_separates_chance_from_skill()
    {
        var early = Tackles(79.5f, 6);
        Assert.Equal(Insight.Kind.Funnel, early.Kind);
        Assert.True(early.Limits);
        Assert.Matches("^[0-9]+(st|nd|rd|th) of 18$", early.Chip); Assert.EndsWith("Within the normal range.", early.Take);
        Assert.EndsWith("Better than the median, outside the normal range.", Tackles(79.5f, 30).Take); Assert.Equal(early.Chip, Tackles(79.5f, 30).Chip);   // the same rate over five times the games
        Assert.Equal("18th of 18", Tackles(60f, 30).Chip); Assert.EndsWith("Worse than the median, outside the normal range.", Tackles(60f, 30).Take);
    }

    // The owner 27 Dec 2026: "Show the 50% as a dotted line and then include 25% and 75% when enlarged", "both mean and median when the statistic is hovered"
    [Theory]
    [InlineData("Tackling", "Tackles Attempted per Game", "Tackles Won Ratio (%)", true, 1)]
    [InlineData("Pitch Tilt", "Final Third Passes For per game", "Final Third Passes Against per game", true, 1)]
    [InlineData("Pressing Intensity", "Opposition Passes Per Defensive Action", "Average Defensive Line Height per game (Yards)", true, 2)]
    [InlineData("Assisting", "Key Passes/90 Minutes", "Open Play Expected Assists/90 Minutes", false, 1)]
    [InlineData("Goalkeeping", "Expected Goals Prevented", "Save Percentage (%)", false, 2)]
    public void A_graph_has_its_median_dotted_and_the_quarters_only_when_opened(string title, string x, string y, bool team, int medians)
    {
        var pts = Enumerable.Range(0, title == "Assisting" ? 60 : 18).Select(i => new Insight.Pt { X = 5 + i % 7 + i * .1f, Y = 40 + i % 9 + i * .2f, Own = i == 3, Name = "Name " + i, Played = 6 }).ToList();
        foreach (var (w, h) in new[] { (328f, 163f), (700f, 560f) })
        {
            var plan = Insight.Choose(title, x, y, team, pts);
            var shut = InsightScene.Build(plan, w, h); var open = InsightScene.Build(plan, w, h, true, true);
            int Lines(InsightScene.Scene s, bool faint) => s.Shapes.Count(q => q.Op == InsightScene.Op.Dots && q.A < 0.8f == faint && Math.Abs(q.W - q.X) + Math.Abs(q.H - q.Y) > 18f);
            Assert.Equal(medians, Lines(shut, false)); Assert.Equal(0, Lines(shut, true)); Assert.DoesNotContain(shut.Texts, t => t.S is "25%" or "75%");
            Assert.Equal(medians, Lines(open, false)); Assert.Equal(2 * medians, Lines(open, true)); Assert.Equal(medians, open.Texts.Count(t => t.S == "50%" && t.Size != 12f));
            Assert.All(shut.Hits, t => { Assert.Single(t.Rows, r => r.L == "Median"); Assert.Single(t.Rows, r => r.L == "Mean"); Assert.DoesNotContain(t.Rows, r => r.L == "75%"); });
            Assert.All(open.Hits, t => { Assert.Single(t.Rows, r => r.L == "25%"); Assert.Single(t.Rows, r => r.L == "75%"); });
            Assert.All(open.Texts, t => Assert.True(t.X >= -0.5f && t.X <= w + 0.5f && t.Y >= -0.5f && t.Y + t.Size * InsightScene.LineH <= h + 0.5f, t.S));
        }
    }

    // most stand at nought (goals, assists): median and quarters on the graph's own edge, their names still apart and inside
    [Theory]
    [InlineData("Goalkeeping", "Expected Goals Prevented", "Save Percentage (%)", false, "Strips")]
    [InlineData("Movement", "Dribbles per Game", "Sprints per Game", true, "Map")]
    [InlineData("Set Piece Efficiency", "Expected Set Piece Assists per game", "Crosses from Set Pieces per Game", true, "Columns")]
    public void An_opened_graph_with_most_at_nought_is_drawn(string title, string x, string y, bool team, string kind)
    {
        foreach (bool top in new[] { false, true })
        {
            float V(int i) => i % 3 != 0 ? (top ? 9f : 0f) : 1 + i * .37f % 7;
            var pts = Enumerable.Range(0, 18).Select(i => new Insight.Pt { X = V(i), Y = kind == "Columns" ? 10 : V(i + 1), Own = i == 3, Name = "Name " + i, Played = 6 }).ToList();
            var plan = Insight.Choose(title, x, y, team, pts); Assert.Equal(kind, plan.Kind.ToString());
            for (float w = 240; w <= 900; w += 7.3f)
                for (float h = 140; h <= 700; h += 41.7f)
                {
                    var tags = InsightScene.Build(plan, w, h, true, true).Texts.Where(t => t.S is "25%" or "50%" or "75%").ToList();
                    Assert.Equal(kind == "Columns" ? 3 : 6, tags.Count); Assert.All(tags, t => Assert.InRange(t.X, 0f, w));
                }
        }
    }

    [Fact]
    public void A_funnel_stands_round_the_median_club()
    {
        var p = Tackles(79.5f, 30); var rates = p.Dots.Select(d => (double)d.Y).OrderBy(v => v).ToArray();
        Assert.Equal((rates[8] + rates[9]) / 2, p.All.Mid, 4); Assert.True(p.All.Mean > p.All.Mid);
        Assert.False(Insight.Choose("Tackling", "Tackles Attempted per Game", "Tackles Won Ratio (%)", true, Clubs(17, 50, i => 14, i => 0)).Limits);      // no normal range round nought
    }

    [Fact]
    public void Without_games_played_the_funnel_draws_no_limits_and_claims_none()
    {
        var p = Tackles(79.5f, float.NaN);
        Assert.False(p.Limits);
        Assert.Equal("1st of 18", p.Chip);
        Assert.DoesNotContain("chance", p.Take);
    }

    [Fact]
    public void A_lower_is_better_rate_reads_the_right_way_round()
    {
        var p = Insight.Choose("Defensive Efficiency", "Shots Faced per Game", "Opposition Conversion Rate (%)", true, Clubs(12, 2, i => 12, i => 12, 30));
        Assert.Equal("1st of 18", p.Chip);
        Assert.Contains("Better than the median", p.Take);
    }

    [Fact]
    public void A_rate_is_not_paired_with_tries_it_does_not_come_from()
    {
        var p = Insight.Choose("Goalkeeping", "Shots Faced per 90", "Pass Completion Ratio (%)", false, Clubs(4, 70, i => i, i => 60 + i));
        Assert.Equal(Insight.Kind.Strips, p.Kind);
        Assert.NotEqual(Insight.Kind.Funnel, Insight.Choose("x", "Shots Faced per Game", "Conversion Rate (%)", true, Clubs(4, 9, i => i, i => 8 + i)).Kind);
    }

    [Fact]
    public void Standard_errors_and_limits_agree()
    {
        var (lo, hi) = Insight.LimitsAt(50, 100);
        Assert.Equal(40.2, (double)lo, 1);
        Assert.Equal(59.8, (double)hi, 1);
        Assert.Equal(1.96, (double)Insight.ZOf(hi, 50, 100), 2);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Goal_output_is_for_and_against_whichever_axis_holds_which(bool swap)
    {
        const string f = "Non Penalty Expected Goals per 90", a = "Expected Goals Against per Game";
        var pts = swap ? Clubs(3, 0.54f, i => 1, i => 1 + i * .02f) : Clubs(0.54f, 3, i => 1 + i * .02f, i => 1);
        var p = Insight.Choose("Goal Output", swap ? f : a, swap ? a : f, true, pts);
        Assert.Equal(Insight.Kind.Mirror, p.Kind);
        Assert.Equal("+2.46", p.Value);
        Assert.Equal("1st of 18", p.Chip);
        Assert.Equal(("npxG", "xGA"), (p.UpName, p.DownName));
    }

    [Fact]
    public void Defending_is_judged_for_each_shot_faced_when_the_other_tile_is_known()
    {
        Assert.Equal("Shots Faced per Game", Insight.Needs("Defending", "Blocks per Game", "Clearances per Game", true));
        var with = Insight.Choose("Defending", "Blocks per Game", "Clearances per Game", true, Clubs(2, 11, i => 3, i => 20, 6, i => i == 0 ? 4 : 12));
        Assert.Equal(Insight.Kind.Columns, with.Kind);
        Assert.Equal("1st of 18", with.Chip);      // fewest blocks, best share of the shots
        var without = Insight.Choose("Defending", "Blocks per Game", "Clearances per Game", true, Clubs(2, 11, i => 3, i => 20));
        Assert.Equal(Insight.Kind.Map, without.Kind);
        Assert.Equal("Few clearances, few blocks", without.Chip);
    }

    // The owner 25 Dec 2026, on 0.33: "Why do these graphs change?"
    [Theory, InlineData("Defending", "Blocks per Game", "Clearances per Game"), InlineData("Goalkeeping", "Conceded per Game", "Shots Faced per Game")]
    public void A_graph_that_is_seen_keeps_its_measure_when_another_tiles_figures_come(string title, string x, string y)
    {
        var known = Clubs(2, 11, i => 3, i => 20, 6, i => i == 0 ? 4 : 12); var first = Insight.Choose(title, x, y, true, Clubs(2, 11, i => 3, i => 20)); var fresh = Insight.Choose(title, x, y, true, known);
        Assert.NotEqual(first.Head, fresh.Head); Assert.Equal(first.Head, Insight.Stay(first.Head, title, x, y, true, known).Head); Assert.Equal(fresh.Head, Insight.Stay(fresh.Head, title, x, y, true, known).Head);
        Assert.All(known, p => Assert.False(float.IsNaN(p.Joined)));
    }

    [Fact]
    public void Pressing_is_a_style_not_a_grade_and_fewer_passes_allowed_is_the_high_press()
    {
        var p = Insight.Choose("Pressing Intensity", "Opposition Passes Per Defensive Action", "Average Defensive Line Height per game (Yards)", true, Clubs(10, 49, i => 12 + i, i => 40));
        Assert.Equal("High line, more pressing", p.Chip);
        Assert.True(float.IsNaN(p.Score));
        Assert.Contains("(lowest)", p.Take);
        Assert.Contains("(highest)", p.Take);
    }

    [Fact]
    public void Level_clubs_share_a_rank()
    {
        var p = Insight.Choose("Goals from set pieces", "Set piece goals against", "Set piece goals scored", true, Clubs(1, 3, i => 1, i => i == 1 ? 3 : 1));
        Assert.Equal("Joint 1st of 18", p.Chip);
    }

    [Fact]
    public void Players_measure_and_expected_share_one_scale()
    {
        var pts = Enumerable.Range(0, 40).Select(i => new Insight.Pt { X = .1f + i * .001f, Y = i == 3 ? .5f : .1f, Own = i is 3 or 9, Name = "Player " + i }).ToList();
        var p = Insight.Choose("Assisting", "Expected Assists per 90", "Assists per 90", false, pts);
        Assert.Equal(Insight.Kind.Pairs, p.Kind);
        Assert.True(p.SameScale);
        Assert.Equal("Assists", p.AName);
        Assert.Equal("Player 3", p.Pairs[0].Name);
    }

    [Theory]
    [InlineData(null, "Shots per Game")]
    [InlineData("", "Shots per Game")]
    public void Missing_labels_keep_the_plain_scatter(string x, string y) => Assert.Null(Insight.Choose("t", x, y, true, Clubs(1, 1, i => i, i => i)));

    [Fact]
    public void Nobody_of_ours_or_too_few_dots_keep_the_plain_scatter()
    {
        var pts = Clubs(1, 1, i => i, i => i);
        Assert.Null(Insight.Choose("Tackling", "Tackles Attempted per Game", "Tackles Won Ratio (%)", true, pts.Take(5).ToList()));
        pts[0].Own = false;
        Assert.Null(Insight.Choose("Tackling", "Tackles Attempted per Game", "Tackles Won Ratio (%)", true, pts));
    }

    [Theory]
    [InlineData("Tackles Won Ratio (%)", "Tackles won %")]
    [InlineData("Expected Goals Against per Game", "xGA")]
    [InlineData("Non Penalty Expected Goals per 90", "npxG")]
    [InlineData("Average Defensive Line Height per game (Yards)", "Average defensive line height")]
    public void Labels_are_tidied(string raw, string tidy) => Assert.Equal(tidy, Insight.Tidy(raw));

    // the labels exactly as FM 27.2.1 has them (0.9.0's run, 21 Dec)
    [Theory]
    [InlineData("Blocks/90 Minutes", "Blocks")]
    [InlineData("Distance Covered / 90 Minutes", "Distance covered")]
    [InlineData("High Intensity Sprints/90 Minutes", "High intensity sprints")]
    [InlineData("Final Third Passes For per game", "Final third passes for")]
    [InlineData("Expected Goals per Shot", "xG per shot")]
    public void Units_are_taken_off_whole(string raw, string tidy) => Assert.Equal(tidy, Insight.Tidy(raw));

    [Theory]
    [InlineData("Pitch Tilt", "Final Third Passes For per game", "Final Third Passes Against per game", "Share of the final third passes", false)]
    [InlineData("Passing Dynamics", "Passes Completed", "Passes Completed Against", "Share of the completed passes", true)]
    public void The_same_measure_for_both_sides_becomes_our_share(string title, string x, string y, string head, bool style)
    {
        var p = Insight.Choose(title, x, y, true, Clubs(150, 50, i => 100 + i, i => 100));
        Assert.Equal((Insight.Kind.Columns, head, "75.0%", 50f), (p.Kind, p.Head, p.Value, p.Base));
        Assert.Equal("1st of 18", p.Chip);
        Assert.Equal(style, float.IsNaN(p.Score));
        Assert.Contains("150 for, 50 against", p.Take);
    }

    [Fact]
    public void Possession_is_won_minus_lost_and_shooting_has_a_good_corner()
    {
        var p = Insight.Choose("Possession", "Possession Lost per Game", "Possession Won per Game", true, Clubs(87, 82.5f, i => 90 + i, i => 82));
        Assert.Equal(("\u22124.5", "1st of 18"), (p.Value, p.Chip));
        var q = Insight.Choose("Shooting", "Expected Goals per Shot", "Shots on Target per Game", true, Clubs(.2f, 12.5f, i => .1f, i => 4 + i * .1f));
        Assert.Equal("Many shots, high quality", q.Chip);
        Assert.True(q.Score > 0.9f);
    }

    [Fact]
    public void A_lone_keeper_is_judged_by_name_on_the_shots_he_faced()
    {
        var p = Insight.Choose("Goalkeeping", "Saves/90 Minutes", "Save Percentage (%)", false, Clubs(3.5f, 91.3f, i => 3 + i % 4, i => 70 + i % 3, 6));
        Assert.Equal(Insight.Kind.Funnel, p.Kind);
        Assert.StartsWith("Roda ", p.Chip);
        Assert.Equal("91.3%", p.Value);
        Assert.Contains("shots on target faced", p.Take);
        Assert.DoesNotContain("our 1", p.Take);
    }

    private static List<Insight.Pt> Players(float own1x, float own1y, float own2x, float own2y) => Enumerable.Range(0, 60).Select(i => new Insight.Pt
        { X = i == 0 ? own1x : i == 1 ? own2x : 10 + i, Y = i == 0 ? own1y : i == 1 ? own2y : 10 + i, Own = i < 2, Name = "A Player" + i, Played = 6 }).ToList();

    [Fact]
    public void Nobody_is_called_the_best_below_the_median_and_losing_the_ball_less_is_named_for_what_it_is()
    {
        var p = Insight.Choose("Possession", "Possession Lost/90 Minutes", "Possession Won/90 Minutes", false, Players(80, 5, 81, 6));
        Assert.Equal("All our players below the median", p.Chip);
        Assert.Equal("Possession lost (fewest)", p.BName);
        Assert.Contains("possession lost (fewest)", p.Take);
        Assert.Contains("(540 minutes)", p.Take);
        Assert.Equal("Percentile among 60 players", p.Head); Assert.DoesNotContain("Percentile", p.Heading);      // the panel says what, the graph how
        Assert.Equal("Our highest: Player0", Insight.Choose("Possession", "Possession Lost/90 Minutes", "Possession Won/90 Minutes", false, Players(5, 90, 81, 6)).Chip);
    }

    [Fact]
    public void Goals_and_xG_written_short_share_one_scale() =>
        Assert.True(Insight.Choose("Scoring", "Non Penalty xG/90 Minutes", "Goals/90 Minutes", false, Players(1, 2, 3, 4)).SameScale);

    // Our dot anywhere on the graph, corners included: its name is there, inside the graph, off the dot itself.
    [Fact]
    public void Our_dot_always_has_its_name_beside_it()
    {
        foreach (var (title, xl, yl) in new[] { ("Tackling", "Tackles Attempted per Game", "Tackles Won Ratio (%)"), ("Pressing Intensity", "Opposition Passes Per Defensive Action", "Average Defensive Line Height per game (Yards)") })
            for (int gx = 0; gx <= 6; gx++)
                for (int gy = 0; gy <= 6; gy++)
                {
                    var pts = Clubs(10 + gx * 2, 60 + gy * 5, i => 10 + i * 12f / 17, i => 60 + i * 7 % 17 * 30f / 17);
                    pts[0].Name = "Roda JC Kerkrade";
                    var s = InsightScene.Build(Insight.Choose(title, xl, yl, true, pts), 328, 163);
                    var t = Assert.Single(s.Texts, q => q.Own);
                    float l = t.Align < 0 ? t.X : t.Align > 0 ? t.X - t.Max : t.X - t.Max / 2;
                    Assert.InRange(l, 0, 328 - t.Max);
                    var dot = s.Shapes.Last(q => q.Op == InsightScene.Op.Ring);
                    Assert.False(dot.X > l - 2 && dot.X < l + t.Max + 2 && dot.Y > t.Y - 2 && dot.Y < t.Y + t.Size * InsightScene.LineH + 2, $"{title} {gx},{gy}");
                }
    }

    [Fact]
    public void The_run_ahead_draws_every_kind() => Assert.True(Insight.Exercise() > 100);

    public static IEnumerable<object[]> Every() => new[]
    {
        ("Tackling", "Tackles Attempted per Game", "Tackles Won Ratio (%)", true), ("Goal Output", "Expected Goals Against per Game", "Non Penalty Expected Goals per 90", true),
        ("Movement", "Possession Lost per Game", "Dribbles Per Game", true), ("Set Piece Attacking Efficiency", "Crosses from Set Pieces per Game", "Expected Set Piece Assists per game", true),
        ("Assisting", "Expected Assists per 90", "Key Passes per 90", false), ("Pitch Tilt", "Final Third Passes For per game", "Final Third Passes Against per game", true), ("Shooting", "Expected Goals per Shot", "Shots on Target per Game", true), ("Something new", "Unheard Of per Game", "Other Thing", true),
    }.SelectMany(t => new[] { (325f, 110f), (325f, 132f), (560f, 440f), (558f, 569f), (452f, 600f), (353f, 132f), (900f, 700f) }.Select(z => new object[] { t.Item1, t.Item2, t.Item3, t.Item4, z.Item1, z.Item2 }));

    [Theory]
    [MemberData(nameof(Every))]
    public void Everything_drawn_stays_inside_the_graph(string title, string x, string y, bool team, float w, float h)
    {
        var pts = Clubs(20, 95, i => 3 + i, i => 30 + 3 * i);
        for (int i = 0; i < 20; i++) pts.Add(new Insight.Pt { X = 9 + i * .3f, Y = 50 + i, Name = "Extra " + i, Played = 6 });
        var plan = Insight.Choose(title, x, y, team, pts);
        foreach (bool named in new[] { false, true }) Inside(InsightScene.Build(plan, w, h, named), w, h);
    }

    // 0.21's first test version showed "00%" for 100%: the figures at the side of a graph large in its page have all the room they are drawn in
    [Theory]
    [InlineData(325f, 200f)]
    [InlineData(471f, 240f)]
    [InlineData(560f, 440f)]
    [InlineData(900f, 700f)]
    public void The_figures_beside_a_graph_are_whole(float w, float h)
    {
        var pts = Clubs(20, 95, i => 3 + i, i => 30 + 3 * i); pts.Add(new Insight.Pt { X = 5, Y = 100, Name = "All of them", Played = 6 });
        foreach (var t in InsightScene.Build(Insight.Choose("Tackling", "Tackles Attempted per Game", "Tackles Won Ratio (%)", false, pts), w, h, true).Texts)
            if (t.S.EndsWith("%") && t.Align > 0 && t.X < w / 2) Assert.True(t.X >= t.S.Length * t.Size * .62f + 4f, $"{t.S} at {t.X} in {t.Size}");
    }

    private static void Inside(InsightScene.Scene s, float w, float h)
    {
        Assert.NotEmpty(s.Hits);
        void In(float v, float max) => Assert.InRange(v, -0.5f, max + 0.5f);
        foreach (var q in s.Shapes)
        {
            Assert.False(float.IsNaN(q.X + q.Y + q.W + q.H));
            if (q.Pts != null) { for (int i = 0; i < q.Pts.Length; i += 2) { In(q.Pts[i], w); In(q.Pts[i + 1], h); } continue; }
            In(q.X, w); In(q.Y, h);
            if (q.Op == InsightScene.Op.Rect) { In(q.X + q.W, w); In(q.Y + q.H, h); }
        }
        foreach (var t in s.Texts)
        {
            float tw = Math.Min(t.Max, InsightScene.WidthOf(t.S, t.Size, t.Bold)), l = t.Align < 0 ? t.X : t.Align > 0 ? t.X - tw : t.X - tw / 2;
            In(l, w); In(l + tw, w); In(t.Y, h); In(t.Y + t.Size * InsightScene.LineH, h);
        }
        Assert.All(s.Hits, q => Assert.InRange(q.Shape, 0, s.Shapes.Count - 1));
    }

    // 0.9.5: a player of ours has the hover icon left of his name (his full name on it), clear of the graph's left edge; clubs have none.
    [Theory]
    [InlineData(325f, 150f)]
    [InlineData(560f, 560f)]
    [InlineData(452f, 600f)]
    public void OurPlayersCarryTheHoverIcon(float w, float h)
    {
        var names = new[] { "Joshua Schwirten", "Michael Breij", "Brian Koglin" };
        var pts = new List<Insight.Pt>();
        for (int i = 0; i < 40; i++) pts.Add(new Insight.Pt { X = 1 + i * 7 % 40 / 10f, Y = 1 + i * 11 % 40 / 10f, Own = i < 3, Name = i < 3 ? names[i] : "Player " + i });
        var plan = Insight.Choose("Tackling", "Tackles Won/90 Minutes", "Interceptions/90 Minutes", false, pts);
        Assert.Equal(Insight.Kind.Pairs, plan.Kind);
        var who = InsightScene.Build(plan, w, h).Texts.Where(t => t.Who != null).ToList();
        Assert.Equal(names.OrderBy(n => n), who.Select(t => t.Who).OrderBy(n => n));
        // 0.10.8: and his picture before it, no taller than the row on a tile
        Assert.All(who, t => Assert.True(t.Align == -1 && t.Face > 0f && t.X - FaceSize.RowRoom(t.Face) >= 0f));
        Assert.All(who, t => Assert.Equal(h > 200f ? FaceSize.Small : FaceSize.Tiny, t.Face));
        plan.Players = false;
        Assert.DoesNotContain(InsightScene.Build(plan, w, h).Texts, t => t.Who != null);
    }

    // 0.9.8: a long measure where less is better keeps its whole name on a strip (the arrow in place of the words).
    [Fact]
    public void AStripsLongNameIsNotCut()
    {
        var plan = Insight.Choose("Goalkeeping", "Opposition Crosses from Set Pieces per Game", "Save Percentage (%)", false, Clubs(4, 70, i => i, i => 60 + i));
        Assert.Equal(Insight.Kind.Strips, plan.Kind);
        var t = InsightScene.Build(plan, 288f, 156f).Texts.Single(q => q.S.StartsWith("Opposition crosses"));
        Assert.EndsWith("\u2193", t.S);
        Assert.True(InsightScene.WidthOf(t.S, t.Size) <= t.Max);
    }

    // The run of 0.46.1: -2.90, better than the median, stood in Arsenal's red. A figure has the colour of its place, as on the other graphs
    [Fact]
    public void AStripsFigureHasTheColourOfItsPlaceNotTheClubs()
    {
        var plan = Insight.Choose("Goalkeeping", "Opposition Crosses from Set Pieces per Game", "Save Percentage (%)", false, Clubs(4, 70, i => i, i => 60 + i)); Assert.Equal(Insight.Kind.Strips, plan.Kind); plan.Ink = 0xFF0102;
        var s = InsightScene.Build(plan, 480f, 200f); var o = plan.Dots.First(d => d.Own); Assert.DoesNotContain(s.Texts, t => t.Rgb == plan.Ink && t.Bold && t.Align == 1);
        Assert.Contains(s.Texts, t => t.Bold && t.Align == 1 && t.Rgb == InsightScene.Rated(plan.Dots.Select(d => d.Y).ToList(), o.Y, plan.FlipY));
        var l = new[] { 1f, 2f, 3f, 4f, 5f }; Assert.Equal(InsightScene.Rated(l, 1f, true), InsightScene.Rated(l, 5f, false)); Assert.NotEqual(InsightScene.Rated(l, 1f, false), InsightScene.Rated(l, 5f, false));
    }

    // Every player of the league in one graph (Everyone): our names stand beside their dots, though other players' dots lie under them, and the dots alike come together
    [Theory] [InlineData(325f, 163f, false)] [InlineData(560f, 560f, true)]
    public void OurNamesAreThereInACrowd(float w, float h, bool big)
    {
        var r = new System.Random(4);
        var pts = Enumerable.Range(0, 330).Select(i => new Insight.Pt { X = 0.5f + 4f * (float)r.NextDouble(), Y = 40 + 50 * (float)r.NextDouble(), Own = i is 3 or 40 or 77, Name = "A Player" + i, Played = 5 + 12 * (float)r.NextDouble() }).ToList();
        var s = InsightScene.Build(Insight.Choose("Tackling - Midfielders", "Tackles Attempted/90 Minutes", "Tackles Won Ratio (%)", false, pts), w, h, big, big);
        Assert.Equal(3, s.Texts.Count(t => t.Own && t.S.StartsWith("Player")));
        var others = s.Shapes.Where(q => q.Op == InsightScene.Op.Circle).Select(q => (q.Rgb, q.A, q.W)).Take(327).ToList();
        Assert.True(others.Zip(others.Skip(1)).Count(p => p.First != p.Second) <= 3);
    }
}
