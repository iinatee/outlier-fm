using System;
using System.Linq;
using Outlier;
using Xunit;

// 16:9, what the run of 0.47.1 showed (28 Dec 2026)
public class Run0471Tests
{
    const string D = " \u2193";
    static readonly string[] Team = { "Clean sheets", "Opp. conversion %" + D, "Fouls" + D, "Conceded" + D, "Goals", "Opp. set piece crosses" + D, "Opp. F3 passes" + D, "xGA" + D, "Pass %",
        "Defensive line (yards)", "npxG", "PPDA" + D, "Poss. won", "Opp. set piece xA" + D, "Tackles Attempted", "Clearances", "Blocks", "Tackles won %" };

    [Fact]
    public void A_teams_large_pizza_fills_its_place_with_eighteen_names_round_it()
    {
        var c = new UnityEngine.Vector2(306, 300); var inner = new UnityEngine.Rect(4, 2, 604, 596);
        PizzaLabels.FitNames(c, inner, 60f, 266f, 8f, Team, 13f, out _, out bool was, out _); Assert.False(was);       // what drew it at a third of its place
        float r = PizzaLabels.Largest(c, inner, 60f, 266f, 8f, Team, 13f, out var wrap, out bool ok);
        Assert.True(ok && r >= 165f, $"{r} {ok}"); Assert.Equal(18, wrap.Length);
        PizzaLabels.NameGeometry(Team, 13f, wrap, out var mids, out var sizes, out _);
        Assert.True(PizzaLabels.Valid(c, r, 8f, mids, sizes, inner, PizzaLabels.Place(c, r, 8f, mids, sizes, inner)));
    }

    [Fact]
    public void And_with_its_measures_in_any_order()
    {
        var dice = new Random(7); int small = 0; float least = 999; string bad = "";
        for (int k = 0; k < 300; k++)
        {
            float w = 560 + dice.Next(90), h = 560 + dice.Next(60); var names = Team.OrderBy(_ => dice.Next()).ToArray();
            float r = PizzaLabels.Largest(new(w / 2, h / 2), new UnityEngine.Rect(4, 2, w - 8, h - 4), 60f, h / 2 - 34, 8f, names, 13f, out _, out bool ok); least = Math.Min(least, ok ? r : 0); if (!ok || r < 130f) { small++; bad += $"\n{w}x{h} {string.Join('|', new[] { 0, 1, 7, 8, 9, 10, 16, 17 }.Select(i => i + names[i]))}"; }
        }
        Assert.True(small == 0, $"{small} of 300, least {least}{bad}");
    }

    [Theory]
    [InlineData("Raya", 56f, "Raya")]
    [InlineData("Bruno G.", 56f, "Bruno G.")]
    [InlineData("Lewis-Skelly", 56f, "L-Skelly")]
    [InlineData("Bruno G.", 30f, "Bruno")]
    public void A_name_in_the_lean_strip_keeps_what_says_who_he_is(string says, float w, string want) => Assert.Equal(want, MatchGrid.Leanest(says, w));

    [Fact]
    public void The_pages_beside_FMs_bar_are_narrower_on_a_16_9_screen_with_their_names_whole()
    {
        var p = MatchGrid.Pages(42, true); Assert.Equal(MatchGrid.PagesSlim, p.W); var parts = p.Kids[0].Kids.Where(k => k.Do != null).ToList(); Assert.Equal(3, parts.Count);
        foreach (var b in parts) Assert.True(Sheet.Wide(b.Kids[0].Text, 13) + 7 <= b.W, $"{b.Kids[0].Text} {Sheet.Wide(b.Kids[0].Text, 13)} in {b.W}");
        Assert.Equal(p.W - 2, parts[2].X + parts[2].W, 0.1f); Assert.Equal(268f, MatchGrid.Pages(42).W);
    }

    [Theory]
    [InlineData(0f, "1 \u00B7 0.17 xG")]
    [InlineData(90f, "1 \u00B7 0.17 xG")]
    [InlineData(64f, "1 \u00B7 0.17")]
    [InlineData(30f, "1")]
    public void An_area_of_the_shot_map_says_what_fits_in_it(float room, string want) => Assert.Equal(want, LastMatchPlan.InCell("", "1", "0.17 xG", room));
}
