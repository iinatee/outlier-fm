using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Outlier.Tests;

// Performance Feedback's five tabs as boxes, for all of Feedbacks, at the size of the owner's screen beside the side list, at a wider
// one and at the least they take: nothing stands out of its parent, no words over other words, no words wider than their box but
// names and FM's own sentences.
public class FeedbackPagesTests
{
    public static IEnumerable<object[]> Sizes() => new[] { new object[] { 2061f, 842f }, new object[] { 2400f, 950f }, new object[] { FeedbackPlan.MinW, FeedbackPlan.MinH } };

    // every box with its place on the page; end: where the list it is in is cut off
    private static IEnumerable<(Bx B, float X, float Y, string Path)> All(Bx b, float x, float y, string path, float end = 1e6f)
    {
        if (y + b.H > end + 0.5f) yield break;                                  // scrolled out of sight
        yield return (b, x, y, path);
        float e = b.Edge != null ? 1 : 0;
        if (b.Scrolls) end = Math.Min(end, y + b.H);
        foreach (var k in b.Kids ?? new()) foreach (var q in All(k, x + e + k.X, y + e + k.Y, path + "/" + (k.Key ?? k.Text ?? "."), end)) yield return q;
    }

    [Theory, MemberData(nameof(Sizes))]
    public void Nothing_stands_out_of_its_parent(float w, float h)
    {
        var bad = new List<string>();
        void Look(Bx b, string path)
        {
            float e = b.Edge != null ? 2 : 0;
            foreach (var k in b.Kids ?? new())
            {
                string at = path + "/" + (k.Key ?? k.Text ?? ".");
                if (k.W < 0 || k.H < 0 || k.X < -0.6f || k.Y < -0.6f || k.X + k.W > b.W - e + 0.6f || !b.Scrolls && k.Y + k.H > b.H - e + 0.6f) bad.Add($"{at}: {k.X},{k.Y} {k.W}x{k.H} in {b.W}x{b.H}");
                Look(k, at);
            }
        }
        foreach (var (name, page) in Feedbacks.Pages(w, h)) Look(page, name);
        Assert.True(bad.Count == 0, $"{bad.Count}:\n" + string.Join("\n", bad.Take(30)));
    }

    [Theory, MemberData(nameof(Sizes))]
    public void No_words_over_other_words(float w, float h)
    {
        var bad = new List<string>();
        foreach (var (name, page) in Feedbacks.Pages(w, h))
            foreach (var tile in page.Kids)
            {
                // what the words take, not their box
                var words = All(tile, tile.X, tile.Y, tile.Key).Where(q => !string.IsNullOrEmpty(q.B.Text) && !q.B.Wrap).Select(q =>
                {
                    float tw = Math.Min(q.B.W, Sheet.Wide(q.B.Text, q.B.Size, q.B.Bold) * (q.B.Narrow ? q.B.Size > 16 ? 0.83f : 0.72f : 0.86f)), l = q.B.Align < 0 ? q.X : q.B.Align > 0 ? q.X + q.B.W - tw : q.X + (q.B.W - tw) / 2, m = q.Y + q.B.H / 2;
                    return (L: l, R: l + tw, T: m - q.B.Size * 0.5f, B: m + q.B.Size * 0.5f, S: q.B.Text);
                }).ToList();
                for (int i = 0; i < words.Count; i++)
                    for (int j = i + 1; j < words.Count; j++)
                        if (words[i].L < words[j].R - 0.5f && words[i].R > words[j].L + 0.5f && words[i].T < words[j].B && words[i].B > words[j].T) bad.Add($"{name}/{tile.Key}: \"{words[i].S}\" and \"{words[j].S}\"");
            }
        Assert.True(bad.Count == 0, $"{bad.Count}:\n" + string.Join("\n", bad.Distinct().Take(30)));
    }

    [Theory, MemberData(nameof(Sizes))]
    public void Words_fit_their_box(float w, float h)
    {
        var bad = new List<string>();
        foreach (var (name, page) in Feedbacks.Pages(w, h))
            foreach (var (b, _, _, path) in All(page, 0, 0, name))
            {
                if (b.Act != null && Sheet.Wide(b.Act.Text, 13, false) * 0.94f > b.W - 10) bad.Add($"{path}: the button {b.Act.Text} in {b.W:0}");      // stands in where FM's own words are too long
                if (string.IsNullOrEmpty(b.Text) || b.Link != null || b.Tip != null) continue;     // a name: as much as fits; more than any room holds: whole in the tip
                float wide = Sheet.Wide(b.Text, b.Size, b.Bold) * (b.Narrow ? b.Size > 16 ? 0.83f : 0.72f : 0.94f);      // FM's condensed face, measured on the owner's pictures of 0.10.22: 0.67 to 0.69 of it at 12 to 13.5, 0.74 to 0.81 at 17
                if (b.Wrap ? wide / b.W > Math.Floor(b.H / (b.Size * 1.3f)) : wide > b.W + 0.5f) bad.Add($"{path}: {wide:0} in {b.W:0}");
            }
        Assert.True(bad.Count == 0, $"{bad.Count}:\n" + string.Join("\n", bad.Distinct().Take(40)));
    }


    // the page ends 12 above the bottom, on every tab, be it full or empty
    [Theory, MemberData(nameof(Sizes))]
    public void The_page_is_filled_to_its_bottom(float w, float h)
    {
        foreach (var (name, page) in Feedbacks.Pages(w, h))
        {
            Assert.Equal(h - 12, page.Kids.Max(k => k.Y + k.H), 1f);
            Assert.True(page.Kids.Where(k => k.X + k.W > w - 30).Max(k => k.Y + k.H) > h - 13, name + ": the right side ends early");
            // no two tiles over each other
            var t = page.Kids;
            for (int i = 0; i < t.Count; i++) for (int j = i + 1; j < t.Count; j++)
                Assert.False(t[i].X < t[j].X + t[j].W - 0.5f && t[j].X < t[i].X + t[i].W - 0.5f && t[i].Y < t[j].Y + t[j].H - 0.5f && t[j].Y < t[i].Y + t[i].H - 0.5f, $"{name}: {t[i].Key} over {t[j].Key}");
        }
    }
}

public class FeedbackTurnTests
{
    private static int Turned(FeedbackTurn t, int frames, int button, params string[] shown) => Enumerable.Range(0, frames).Count(_ => t.Look(shown.ToList(), button));

    // 0.12.0 changed tab every frame while FM showed both
    [Theory, InlineData("A", "B"), InlineData("B", "A")]
    public void One_turn_while_FM_shows_the_old_part_beside_the_new(string first, string second)
    {
        var t = new FeedbackTurn();
        Assert.Equal(1, Turned(t, 5, 0, "A")); Assert.Equal("A", t.On);
        Assert.Equal(0, Turned(t, 5, 1, "A"));                       // a button not seen before: FM's part is waited for
        Assert.Equal(1, Turned(t, 30, 1, first, second)); Assert.Equal("B", t.On);
        Assert.Equal(0, Turned(t, 30, 1, "B")); Assert.Equal("B", t.On);
    }

    [Fact]
    public void A_button_seen_before_turns_at_once_and_only_once()
    {
        var t = new FeedbackTurn();
        Turned(t, 3, 0, "A"); Turned(t, 3, 1, "A", "B"); Turned(t, 3, 1, "B");
        Assert.True(t.Look(new() { "B" }, 0)); Assert.True(t.ByButton); Assert.Equal("A", t.On);
        Assert.Equal(0, Turned(t, 20, 0, "B") + Turned(t, 20, 0, "A", "B") + Turned(t, 20, 0, "A")); Assert.Equal("A", t.On);
        Assert.Equal(0, Turned(t, 5, 0)); Assert.Equal("A", t.On);   // none on show for a moment
    }

    [Fact]
    public void Quick_clicks_end_on_the_last_tab()
    {
        var t = new FeedbackTurn();
        Turned(t, 3, 0, "A"); Turned(t, 2, 1, "A"); Turned(t, 2, 2, "A");
        Turned(t, 3, 2, "A", "B"); Turned(t, 3, 2, "B"); Turned(t, 3, 2, "B", "C"); Turned(t, 9, 2, "C");
        Assert.Equal("C", t.On);
        Turned(t, 3, 1, "C"); Turned(t, 3, 1, "B", "C"); Turned(t, 3, 1, "B"); Assert.Equal("B", t.On);
        Assert.True(t.Look(new() { "B" }, 2)); Assert.Equal("C", t.On);
    }

    [Fact]
    public void A_new_page_begins_afresh_but_keeps_the_buttons()
    {
        var t = new FeedbackTurn();
        Turned(t, 3, 0, "A"); Turned(t, 3, 1, "B"); t.Leave();
        Assert.True(t.Look(new() { "A" }, 0)); Assert.True(t.Look(new() { "A" }, 1)); Assert.Equal("B", t.On);
    }
}

public class FeedbackRuleTests
{
    [Fact]
    public void The_supporters_scale_runs_the_other_way()
    {
        Assert.Equal(12, FeedbackRule.Fans(0)); Assert.Equal(0, FeedbackRule.Fans(9)); Assert.Equal(0, FeedbackRule.Fans(double.NaN));
        for (int i = 1; i < 9; i++) Assert.True(FeedbackRule.Fans(i) < FeedbackRule.Fans(i - 1));
        Assert.Equal(5, FeedbackRule.Smile(12)); Assert.Equal(1, FeedbackRule.Smile(1)); Assert.Equal(0, FeedbackRule.Smile(0));
    }

    [Theory]
    [InlineData("FeedbackCardPerformanceGridCompositionSet", 0)]
    [InlineData("FeedbackCardSquadGridCompositionSet", 4)]
    [InlineData("FeedbackCardCompetitionGridCompositionSet", -1)]
    [InlineData("SomethingElse", -1)]
    public void The_tab_is_known_by_FMs_name_for_it(string set, int tab) => Assert.Equal(tab, FeedbackRule.TabOf(set) is { } t ? (int)t : -1);

    [Fact]
    public void Best_and_worst_are_left_out_where_all_are_level()
    {
        DealSaid D(string n, int g) { var d = new DealSaid { P = new Named(n) }; d.Board.Grade = g; return d; }
        var (b, w) = FeedbackRule.Ends(new[] { D("a", 7), D("b", 9), D("c", 3), D("d", 0) }, d => d.Board.Grade);
        Assert.Equal("b", b.P.Name); Assert.Equal("c", w.P.Name);
        (b, w) = FeedbackRule.Ends(new[] { D("a", 7), D("b", 7) }, d => d.Board.Grade);
        Assert.Equal("a", b.P.Name); Assert.Null(w);
        Assert.Equal((null, null), FeedbackRule.Ends(new[] { D("a", -1) }, d => d.Board.Grade));
    }

    [Fact]
    public void The_match_shown_is_the_last_one_played_until_one_is_chosen()
    {
        var f = Feedbacks.Matches(6);
        Assert.Equal("FC Utrecht", FeedbackRule.Shown(f.Matches, "").Opp.Name);
        Assert.Equal("FC Groningen", FeedbackRule.Shown(f.Matches, f.Matches[0].Key).Opp.Name);
        Assert.Equal("FC Utrecht", FeedbackRule.Shown(f.Matches, "gone").Opp.Name);
        Assert.Null(FeedbackRule.Shown(new List<MatchSaid>(), ""));
    }

    [Fact]
    public void Matches_are_listed_the_next_above_the_last()
    {
        var f = FeedbackRule.Unsaid(Fb.Match);
        void M(string day, bool next) => f.Matches.Add(new MatchSaid { Day = day, Next = next, Opp = new Named(day) });
        M("4/9/2033", false); M("16/10/2033", true); M("18/9/2033", false); M("9/10/2033", true);
        FeedbackRule.Arrange(f);
        Assert.Equal(new[] { "16/10/2033", "9/10/2033", "18/9/2033", "4/9/2033" }, f.Matches.Select(m => m.Day));
        Assert.Equal("18/9/2033", FeedbackRule.Shown(f.Matches, "").Day);
        f.Matches.RemoveAll(m => !m.Next);
        Assert.Equal("9/10/2033", FeedbackRule.Shown(f.Matches, "").Day);
    }

    [Fact]
    public void Figures_from_the_table()
    {
        var l = FeedbackRule.FromTable(new (double, double, double, double)[] { (5, 13, 11, 4), (5, 10, 14, 2), (0, 0, 0, 0) }, 0);
        Assert.Equal(new[] { ("Points a game", "2.6", 1), ("Goals in your games", "3.0", 2), ("Goals per game", "2.2", 2), ("Conceded per game", "0.8", 2) }, l.Select(t => (t.What, t.Value, t.Place)));
        Assert.Equal(0.02f, l[3].At); Assert.Equal(0.5f, l[3].Mid);          // few conceded is the long end
        Assert.Empty(FeedbackRule.FromTable(new (double, double, double, double)[] { (0, 0, 0, 0) }, 0));
    }

    [Fact]
    public void The_teams_own_figures_stand_in_their_areas_with_the_tables_place()
    {
        var table = FeedbackRule.FromTable(new (double, double, double, double)[] { (5, 13, 11, 4), (5, 10, 14, 2) }, 0);
        Spoke S(string whole, double v, double mean, double low, double high) => new() { Whole = whole, Label = whole, Value = v, Mean = mean, Median = mean, Low = low, High = high };
        var own = TeamFiguresRule.Pick(true, new[] { ("", S("Goals per Game", 2.25, 1.5, 0.5, 2.5)), ("Sh/Gm", S("Shots per Game", 17, 12, 7, 17)) });
        var l = FeedbackRule.Together(table, own);
        var goals = Assert.Single(l, g => g.What == "Goals per game");
        Assert.Equal((3, 2, "2.3"), (goals.Area, goals.Place, goals.Value)); Assert.Equal(0.5f, goals.Mid);
        Assert.Equal((3, 0, 1f), l.Where(g => g.What == "Shots per game").Select(g => (g.Area, g.Place, g.At)).Single());
        Assert.Equal(5, l.Count);
    }

    // a line the page has no place for would be asked for and never shown; the two left out are meant
    [Fact]
    public void Every_line_has_its_area_but_four() => Assert.Equal(new[] { "Fouls won per game", "Passes conceded in your defensive third", "Fouls per game", "Clean sheets" },
        TeamFiguresRule.With.Concat(TeamFiguresRule.Without).Where(n => FeedbackRule.Together(Array.Empty<TeamFigure>(), new[] { (n, new Spoke { Value = 1 }) }).Count == 0).Select(n => n.Name));

    [Theory, InlineData("5-2-2-1 DM AM", 4), InlineData("4-2-3-1 DM AM Wide", 4), InlineData("4-4-2", 3), InlineData("4-4", 0), InlineData("", 0), InlineData("Custom", 0)]
    public void The_lines_of_a_shape(string name, int lines) => Assert.Equal(lines, FeedbackPlan.LinesOf(name)?.Length ?? 0);
}
