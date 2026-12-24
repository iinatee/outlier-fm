using System;
using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;

public class LastMatchTests
{
    private const string Passes = "The players shown on the pitch enjoyed some success at linking up.\n\nThe pass combinations were generally completed higher up the pitch, and on the left side.\n\nA. Eight was at the heart of everything good in the middle, exchanging a total of 107 passes with his team-mates, and linking up with 6 other players.";

    [Fact]
    public void The_pass_map_names_the_player_at_its_heart_and_ends_at_a_whole_thought() =>
        Assert.Equal("A. Eight was at the heart of everything good in the middle, exchanging a total of 107 passes with his team-mates.", LastMatchPlan.Sentence(Passes, 124, 2));

    [Fact]
    public void Paragraphs_are_added_while_they_fit()
    {
        const string s = "We have been shooting fairly well.\n\nCompared to expectation, we have had a high number of chances.\n\nThis one is too long to go in as well as the first two are.";
        Assert.Equal("We have been shooting fairly well. Compared to expectation, we have had a high number of chances.", LastMatchPlan.Sentence(s, 124));
        Assert.Equal("", LastMatchPlan.Sentence("-", 100)); Assert.Equal("", LastMatchPlan.Sentence(null, 100));
    }

    [Theory]
    [InlineData("Heat Map - S. Rodić", "S. Rodić")]
    [InlineData("HEAT MAP - S. RODIĆ", "S. Rodić")]
    [InlineData("Heat Map", "")]
    public void The_player_comes_from_the_title(string title, string who) => Assert.Equal(who, LastMatchPlan.Player(title));

    [Theory]
    [InlineData("Roda", "Utrecht", "Roda", true)]
    [InlineData("Utrecht", "Roda", "Roda", false)]
    [InlineData("Ajax", "Utrecht", "Roda", true)]
    public void Which_side_is_ours(string h, string a, string us, bool home) => Assert.Equal(home, LastMatchPlan.AtHome(h, a, us));

    [Fact]
    public void A_pair_gets_one_line_the_strongest_last()
    {
        var from = new List<IReadOnlyList<(int, float)>> { new[] { (1, 0.25f), (2, 1f) }, new[] { (0, 0.75f), (3, 0.5f) }, new[] { (0, 0.5f), (1, 0.2f), (11, 1f) }, null };
        var l = LastMatchPlan.Merge(from, true);
        Assert.Equal(new[] { new LastMatchPlan.Link(0, 1, 3), new LastMatchPlan.Link(0, 2, 4) }, l);
        Assert.Equal(3, LastMatchPlan.Merge(from, false).Count);
        // the same match with every figure a tenth as big, as FM may give them: the same lines
        Assert.Equal(l, LastMatchPlan.Merge(from.Select(f => (IReadOnlyList<(int, float)>)f?.Select(q => (q.Item1, q.Item2 / 10f)).ToList()).ToList(), true));
    }

    [Fact]
    public void Momentum_fits_its_room_with_ours_up()
    {
        var v = new[] { .62f, .45f, -.3f, .02f, .55f, 0f, .3f, .9f, -.1f, -.06f, .48f, .35f, .4f, .88f, .75f, .86f, .66f, .8f };
        var (bars, zero) = LastMatchPlan.Momentum(v, 978f, 272f);
        Assert.Equal(18, bars.Length);
        Assert.All(bars, b => Assert.True(b.Y >= LastMatchPlan.Over - .01f && b.Y + b.H <= 272f - LastMatchPlan.Foot + .01f && b.X >= 0 && b.X + b.W <= 978f));
        Assert.True(bars[0].Y < zero && bars[2].Y == zero && !bars[2].Ours && bars[5].H == 0f);
        // where FM itself had the goals: 0.21.4, 0.21.2 and Nathan's picture of 0.19.0
        foreach (var (chart, bar) in new[] { (62, 11), (69, 12), (74, 13), (91, 16) }) Assert.Equal(bar, LastMatchPlan.BarOf(chart, 18, 98f));
        foreach (var (chart, bar) in new[] { (5, 0), (53, 10), (72, 13), (82, 15), (95, 17) }) Assert.Equal(bar, LastMatchPlan.BarOf(chart, 18, 95f));
        foreach (float last in new[] { 92f, 95f, 98f, 104f }) Assert.Equal(.5f, LastMatchPlan.Half(18, last));
    }

    // 0.21.2: 24, 53, 65 and 86 on FM's xG chart for goals of 20', 50', 61' and 83'
    [Fact]
    public void The_goals_stand_at_the_minutes_the_match_page_has()
    {
        static (int, List<int>) R(int kind, string at) => (kind, at == null ? null : LastMatchPlan.When(at));
        var told = new[] { R(38, "78'"), R(0, "83'"), R(1, "20'"), R(3, "61'"), R(2, "50'"), R(6, "12'"), R(41, "70'"), R(4, "33'") };          // cards, an injury, a goal ruled out, a penalty missed
        var when = LastMatchPlan.Scored(told, LastMatchPlan.Scores, 4); Assert.Equal(new[] { 20, 50, 61, 83 }, when);
        Assert.Null(LastMatchPlan.Scored(told, LastMatchPlan.Scores, 3)); Assert.Null(LastMatchPlan.Scored(told.Append(R(0, null)), LastMatchPlan.Scores, 5));      // not the goals on the chart, or one whose minute hasn't come
        Assert.Null(LastMatchPlan.Scored(Array.Empty<(int, List<int>)>(), LastMatchPlan.Scores, 2));
        // FM's list of a match that is over: a red card isn't a goal, and one man's two goals may be one row
        Assert.Equal(new[] { 45, 61, 68, 90 }, LastMatchPlan.Scored(new[] { R(0, "61', 68'"), R(3, "80'"), R(2, "45+2'"), R(1, "90+4'") }, LastMatchPlan.Ended, 4));
        Assert.Equal(new[] { 3, 91 }, LastMatchPlan.Scored(new[] { R(-1, "91"), R(-1, "3") }, LastMatchPlan.Ended, 2));      // no kinds said, as many as the goals
        Assert.True(LastMatchPlan.Same(new[] { 62f, 69f, 74f, 91f }, new[] { 61, 68, 72, 89 })); Assert.False(LastMatchPlan.Same(new[] { 24f, 53f }, new[] { 61, 68 }));
        var at = new[] { 24f, 53f, 65f, 86f };
        for (int i = 0; i < 4; i++) Assert.Equal(when[i], LastMatchPlan.Clock(at[i], at, when), .001f);
        Assert.Equal(0f, LastMatchPlan.Clock(0f, at, when)); Assert.Equal(94f, LastMatchPlan.Clock(97f, at, when), .001f);
        float was = -1f; for (float x = 0f; x <= 97f; x += .5f) { float m = LastMatchPlan.Clock(x, at, when); Assert.True(m >= was); was = m; }
        for (int m = 0; m <= 94; m++) Assert.Equal(m, LastMatchPlan.Clock(LastMatchPlan.Chart(m, at, when), at, when), .01f);
        Assert.Equal(40f, LastMatchPlan.Clock(40f, at, null)); Assert.Equal(40f, LastMatchPlan.Chart(40f, at, null));
        Assert.Equal(new[] { 5f, 5f }, new[] { 8f, 8f }.Select(x => LastMatchPlan.Clock(x, new[] { 8f, 8f }, new[] { 5, 5 })));      // two in one minute
        Assert.Equal("Goal", Assert.Single(LastMatchPlan.Tags(new[] { new LastMatchPlan.Goal(200f, 100f, -1, true) }, 0f, 800f, 0f, 250f)).Text);
    }

    // the test match of 0.21.6, 3-6, as it stood in its picture (units: 944 x 244)
    [Fact]
    public void Nine_goals_have_their_room()
    {
        float w = 944f, h = 244f; float X(int c) => w * c / 97f;
        var v = new[] { .62f, .64f, .67f, .63f, .77f, -.42f, .22f, .24f, .07f, 1f, .85f, -.3f, .35f, -.2f, .22f, .43f, .12f, 0f };
        var goals = new[] { (6, true, 7), (15, true, 16), (17, true, 18), (30, false, 31), (33, true, 34), (40, true, 41), (57, true, 55), (70, false, 68), (80, false, 77) }.Select(g => (X(g.Item1), g.Item2, $"Goal {g.Item3}'")).ToList();
        foreach (var give in new[] { goals, goals.Select(g => (g.Item1, false, g.Item3)).ToList(), goals.Select(g => (g.Item1, true, g.Item3)).ToList() })
        {
            var (bars, zero, marks) = LastMatchPlan.Momentum(v, give, w, h); Assert.Equal(9, marks.Count);
            var r = marks.Select(m => { float l = LastMatchPlan.Wide(m.Text, 12f) + 11f; return (L: m.Ends ? m.X - l : m.X - 6f, R: m.Ends ? m.X + 6f : m.X + l, m.Y); }).ToList();
            for (int i = 0; i < 9; i++)
            {
                Assert.True(r[i].L >= 0f && r[i].R <= w && r[i].Y >= 7f && r[i].Y + 7f <= h - LastMatchPlan.Foot, $"{marks[i]}");
                Assert.DoesNotContain(bars, b => b.H > 0f && b.X < r[i].R && b.X + b.W > r[i].L && b.Y < r[i].Y + 7f && b.Y + b.H > r[i].Y - 7f);
                for (int j = 0; j < i; j++) Assert.True(r[i].R <= r[j].L || r[j].R <= r[i].L || MathF.Abs(r[i].Y - r[j].Y) >= 14f);
            }
            Assert.True(bars.Max(b => b.H) > 50f);
        }
        // the xG lines: each name at its own goal, "Goal 7'" as well
        float Px(float x) => (x - 218f) * 1.44f; float Py(float y) => (y - 135f) * 1.44f;
        var dots = new[] { (252f, 266f, 7), (296f, 247f, 16), (306f, 228f, 18), (370f, 254f, 31), (384f, 184f, 34), (419f, 166f, 41), (487f, 159f, 55), (551f, 233f, 68), (595f, 227f, 77) }.Select(d => new LastMatchPlan.Goal(Px(d.Item1), Py(d.Item2), d.Item3, true)).ToList();
        var ln = new List<(float, float, float, float)>();
        void Run(params (float X, float Y)[] s) { for (int i = 1; i < s.Length; i++) { float a = Px(s[i - 1].X), b = Px(s[i].X), c = Py(s[i - 1].Y), d = Py(s[i].Y); ln.Add((a, c - 2f, b, c + 2f)); ln.Add((b - 2f, MathF.Min(c, d), b + 2f, MathF.Max(c, d))); } }
        Run((218, 270), (252, 266), (273, 264), (282, 255), (296, 247), (306, 228), (340, 212), (384, 184), (419, 166), (487, 159), (560, 155), (678, 145)); Run((218, 278), (370, 254), (434, 249), (551, 233), (595, 227), (678, 224));
        var tags = LastMatchPlan.Tags(dots, 0f, Px(679f), -8f, Py(278f), ln);
        Assert.Equal(9, tags.Count); Assert.Equal(dots.Select(d => d.Minute), tags.Select(t => int.Parse(new string(t.Text.Where(char.IsDigit).ToArray()))));
        for (int i = 0; i < 9; i++)
        {
            float wide = LastMatchPlan.Wide(tags[i].Text, 12f), l = tags[i].Ends ? tags[i].X - wide : tags[i].X, t = tags[i].Y;
            float Off(LastMatchPlan.Goal g) => MathF.Max(MathF.Max(l - g.X, g.X - l - wide), 0f) + MathF.Max(MathF.Max(t - g.Y, g.Y - t - LastMatchPlan.TagH), 0f);
            Assert.True(Off(dots[i]) <= 20f, $"{tags[i]}"); Assert.DoesNotContain(ln, q => l < q.Item3 && l + wide > q.Item1 && t < q.Item4 && t + LastMatchPlan.TagH > q.Item2);
        }
    }

    // 2-2 in the test match of 0.21.7: goals of 6' and 8' at the start, 59' and 60' over each other
    [Fact]
    public void Goals_close_together_all_say_Goal()
    {
        static float Px(float x) => (x - 171f) * .6f; static float Py(float y) => (y - 77f) * .6f;
        var dots = new[] { (234f, 361f, 6), (255f, 345f, 8), (793f, 257f, 59), (803f, 316f, 60) }.Select(d => new LastMatchPlan.Goal(Px(d.Item1), Py(d.Item2), d.Item3, true)).ToList(); var ln = new List<(float L, float T, float R, float B)>();
        void Run(params (float X, float Y)[] s) { for (int i = 1; i < s.Length; i++) { float a = Px(s[i - 1].X), b = Px(s[i].X), c = Py(s[i - 1].Y), d = Py(s[i].Y); ln.Add((a, c - 2f, b, c + 2f)); ln.Add((b - 2f, MathF.Min(c, d), b + 2f, MathF.Max(c, d))); } }
        Run((171, 369), (234, 361), (345, 358), (524, 348), (643, 341), (772, 338), (803, 316), (898, 308), (1183, 293)); Run((171, 369), (245, 363), (255, 345), (275, 340), (495, 338), (763, 334), (793, 257), (835, 249), (1183, 246));
        var tags = LastMatchPlan.Tags(dots, 0f, Px(1183f), -8f, Py(369f), ln);
        Assert.Equal(new[] { "Goal 6'", "Goal 8'", "Goal 59'", "Goal 60'" }, tags.Select(t => t.Text));
        var r = tags.Select(t => { float w = LastMatchPlan.Wide(t.Text, 12f), l = t.Ends ? t.X - w : t.X; return (L: l, T: t.Y, R: l + w, B: t.Y + LastMatchPlan.TagH); }).ToList();
        for (int i = 0; i < 4; i++)
        {
            Assert.True(r[i].L >= -7f); Assert.DoesNotContain(ln.Concat(dots.Select(d => (L: d.X - 7f, T: d.Y - 7f, R: d.X + 7f, B: d.Y + 7f))), q => r[i].L < q.R && r[i].R > q.L && r[i].T < q.B && r[i].B > q.T);
            for (int j = 0; j < i; j++) Assert.False(r[i].L < r[j].R && r[i].R > r[j].L && r[i].T < r[j].B && r[i].B > r[j].T);
        }
    }

    // 0.22.0, Utrecht: a goal of 4' whose line climbs right after it; then goals at any minute, on lines of any kind
    [Fact]
    public void A_goal_alone_says_Goal_wherever_it_is()
    {
        static List<(float, float, float, float)> Line(params (float X, float Y)[] s)
        {
            var ln = new List<(float, float, float, float)>();
            for (int i = 1; i < s.Length; i++) { ln.Add((s[i - 1].X, s[i - 1].Y - 2f, s[i].X, s[i - 1].Y + 2f)); ln.Add((s[i].X - 2f, MathF.Min(s[i - 1].Y, s[i].Y), s[i].X + 2f, MathF.Max(s[i - 1].Y, s[i].Y))); }
            return ln;
        }
        static float Px(float x) => (x - 275f) * .1317f; static float Py(float y) => 175f + (y - 630f) * .1317f;
        var ln = Line((0f, 175f), (Px(470), Py(605)), (Px(515), Py(545)), (Px(620), Py(510)), (607f, 30f)); ln.AddRange(Line((0f, 175f), (Px(520), Py(590)), (Px(1270), Py(580)), (607f, 100f)));
        Assert.Equal("Goal 4'", Assert.Single(LastMatchPlan.Tags(new[] { new LastMatchPlan.Goal(Px(470), Py(605), 4, true) }, 0f, 607f, -8f, 175f, ln)).Text);
        var r = new Random(4); int bare = 0;
        for (int k = 0; k < 4000; k++)
        {
            float w = 607f, h = 175f; int minute = 1 + k % 95; var dot = new LastMatchPlan.Goal();
            List<(float, float)> Side(bool goal)
            {
                var at = Enumerable.Range(0, r.Next(3, 14)).Select(_ => r.Next(1, 96)).ToList(); if (goal) at.Add(minute); at.Sort();
                var s = new List<(float, float)> { (0f, h) }; float y = h, each = h * .9f / at.Count; bool had = false;
                foreach (int m in at) { y -= (float)r.NextDouble() * each; s.Add((w * m / 96f, y)); if (goal && m == minute && !had) { had = true; dot = new LastMatchPlan.Goal(w * m / 96f, y, m, true); } }
                s.Add((w, y)); return s;
            }
            var all = Line(Side(true).ToArray()); all.AddRange(Line(Side(false).ToArray()));
            var t = LastMatchPlan.Tags(new[] { dot }, 0f, w, -8f, h, all); if (t.Count == 0 || !t[0].Text.StartsWith("Goal")) bare++;
        }
        Assert.True(bare <= 80, $"{bare} of 4000 without the word");
    }

    [Fact]
    public void Two_men_in_nearly_one_place_are_both_seen()
    {
        float[] x = { 100, 101, 300, 5, 300, 300 }, y = { 80, 88, 150, 5, 150, 160 }; var on = new[] { true, true, true, true, true, false };
        LastMatchPlan.Spread(x, y, on, 26f, 12f, 12f, 440f, 290f);
        for (int i = 0; i < 5; i++) { Assert.InRange(x[i], 5f, 440f); for (int j = 0; j < i; j++) Assert.True(MathF.Sqrt((x[i] - x[j]) * (x[i] - x[j]) + (y[i] - y[j]) * (y[i] - y[j])) > 25.5f); }
        Assert.True(MathF.Abs(x[0] - 100f) < 10f && MathF.Abs(y[0] - 80f) < 10f && x[5] == 300f && y[5] == 160f);
        float[] a = { 100, 200 }, b = { 50, 50 }; LastMatchPlan.Spread(a, b, new[] { true, true }, 26f, 12f, 12f, 440f, 290f); Assert.Equal(new[] { 100f, 200f }, a);
    }

    [Fact]
    public void The_names_of_the_goals_stand_clear_of_each_other()
    {
        var goals = new[] { (20f, 200f, 3), (500f, 120f, 51), (512f, 110f, 52), (520f, 100f, 54), (790f, 20f, 91) }.Select(g => new LastMatchPlan.Goal(g.Item1, g.Item2, g.Item3, true)).ToList();
        var tags = LastMatchPlan.Tags(goals, 0f, 800f, 0f, 250f);
        Assert.Equal(5, tags.Count);
        // over neither line (0.20: "Goal 3'" lay on ours)
        var low = LastMatchPlan.Tags(goals.Take(1).ToList(), 0f, 800f, 0f, 250f, new[] { (20f, 178f, 800f, 182f), (20f, 198f, 22f, 200f) }); Assert.True(low.Count == 1 && (low[0].Y + LastMatchPlan.TagH <= 178f || low[0].Y >= 182f));
        var r = tags.Select(t => { float w = LastMatchPlan.Wide(t.Text, 12f); return t.Ends ? (t.X - w, t.X, t.Y) : (t.X, t.X + w, t.Y); }).ToList();
        for (int i = 0; i < r.Count; i++)
        {
            Assert.True(r[i].Item1 >= 0 && r[i].Item2 <= 800);
            for (int j = 0; j < i; j++) Assert.True(r[i].Item2 <= r[j].Item1 || r[j].Item2 <= r[i].Item1 || MathF.Abs(r[i].Y - r[j].Y) >= LastMatchPlan.TagH);
        }
    }

    [Theory]
    [InlineData(100f, 104f)]
    [InlineData(5f, 3f)]
    [InlineData(240f, 239f)]
    [InlineData(50f, 200f)]
    public void The_two_totals_never_meet(float a, float b)
    {
        var (x, y) = LastMatchPlan.Apart(a, b, 30f, 12f, 240f);
        Assert.True(MathF.Abs(x - y) >= 30f - .01f && MathF.Min(x, y) >= 12f - .01f && MathF.Max(x, y) <= 240.01f);
        Assert.Equal(a <= b, x <= y);
    }

    [Fact]
    public void The_zones_cover_the_half_once()
    {
        float area = LastMatchPlan.Cells.Sum(c => c.W * c.H);
        Assert.Equal(LastMatchPlan.Across * LastMatchPlan.Deep, area, 0.1f);
        Assert.Equal(13, LastMatchPlan.Cells.Length);
    }

    [Theory]
    [InlineData("1.27 xG", 1.27f)]
    [InlineData("0,13 xG", .13f)]
    [InlineData("9", 9f)]
    public void Numbers(string s, float v) => Assert.Equal(v, LastMatchPlan.Number(s).Value, 0.001f);

    [Fact]
    public void No_number() { Assert.Null(LastMatchPlan.Number("-")); Assert.Null(LastMatchPlan.Number(null)); }

    [Fact]
    public void Thirds_are_the_same_ground_for_both()
    {
        var t = LastMatchPlan.Thirds(new[] { 10, 37, 14 }, new[] { 10, 22, 6 });
        Assert.Equal(("Our third", 10, 6), t[0]); Assert.Equal(("Their third", 14, 10), t[2]);
    }

    [Fact]
    public void A_pale_club_gets_a_darker_opponent()
    {
        Assert.Equal(LastMatchPlan.Theirs, LastMatchPlan.Other(0xFFDE2E)); Assert.Equal(LastMatchPlan.TheirsBeside, LastMatchPlan.Other(0xF0F0F0));
        Assert.Equal(new[] { 0, 15, 30, 45, 60, 75, 90 }, LastMatchPlan.Minutes(94f)); Assert.Equal(120, LastMatchPlan.Minutes(121f).Last());
    }

    [Theory]
    [InlineData("A v B - League - 18/9/2033", "A", "B", "2 - 0", "A 2 - 0 B · League · 18/9/2033")]
    [InlineData("A v C - League - 18/9/2033", "A", "B", "2 - 0", "A v C · League · 18/9/2033")]
    [InlineData("A v B - League", "A", "B", "", "A v B · League")]
    [InlineData("", "", "", "", "")]
    public void The_pop_ups_match_line(string line, string home, string away, string result, string want) => Assert.Equal(want, LastMatchPlan.Match(line, home, away, result));

    [Fact]
    public void The_pop_up_says_who_it_shows()
    {
        Assert.Equal("We attack to the right. The eleven with most minutes together.", LastMatchPlan.Eleven("The team shown is the eleven players who played the most minutes together in the match."));
        Assert.Equal("Something else.", LastMatchPlan.Eleven("Something else."));
    }
}
