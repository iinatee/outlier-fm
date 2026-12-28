using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Outlier.Tests;

public class ScoreRuleTests
{
    private static readonly int N = ScoreRule.Raws.Length;
    private static readonly string[] Positions = { "GK", "CB", "FB", "DM", "CM", "W", "AM", "ST" };

    // A made-up player: every figure he is asked for is part how good he is, part chance. alike: how much his figures go
    // together (a keeper's do, an outfield player's hardly)
    private static float[] Player(Random r, double good, double alike, int mins, bool keeper)
    {
        var row = new float[N + 3];
        double Draw() => Math.Sqrt(-2 * Math.Log(1 - r.NextDouble())) * Math.Cos(2 * Math.PI * r.NextDouble());
        for (int i = 0; i < N; i++)
        {
            row[i] = float.NaN;
            if (!ScoreRule.Asked(i, keeper ? 1 : 16)) continue;
            double z = alike * good + Math.Sqrt(1 - alike * alike) * Draw();
            if (ScoreRule.Raws[i].Low) z = -z;
            string k = ScoreRule.Raws[i].Key;
            row[i] = k is "Mis" or "YC" or "RC" ? (float)Math.Max(0, Math.Round(2 + z)) : k.EndsWith("%") ? (float)(60 + 8 * z) : (float)Math.Max(0.1, 5 + z);
        }
        // tries are always at least what came off
        foreach (var (tried, won) in new[] { ("CrA", "Cr"), ("PrsA", "Press"), ("Sh", "SoT") }) { int a = ScoreRule.At(tried), b = ScoreRule.At(won); if (!float.IsNaN(row[a])) row[a] = Math.Max(row[a], row[b]) + 0.5f; }
        row[N] = keeper ? 1 : 16; row[N + 1] = mins;
        return row;
    }

    private static (PeerPool Pool, List<float[]> Rows) League(string pos, int n, double alike, int seed = 5, Func<int, int> mins = null)
    {
        var r = new Random(seed);
        var rows = Enumerable.Range(0, n).Select(i => Player(r, Math.Sqrt(-2 * Math.Log(1 - r.NextDouble())) * Math.Cos(2 * Math.PI * r.NextDouble()), alike, mins?.Invoke(i) ?? 900, pos == "GK")).ToList();
        var p = new PeerPool("Eredivisie", true);
        p.Set(pos, rows, N);
        return (p, rows);
    }

    [Fact]
    public void Every_position_and_role_shares_out_a_hundred()
    {
        foreach (var s in ScoreRule.Sets)
        {
            Assert.Equal(100, ScoreRule.Share(s).Sum());
            foreach (var (a, _) in ScoreRule.Areas(s)) Assert.Contains(ScoreRule.Figs, f => f.In == a);
        }
        foreach (var p in Positions) Assert.NotNull(ScoreRule.Share(p));
        Assert.Null(ScoreRule.Share("XX")); Assert.Null(ScoreRule.Share(null));
        Assert.Equal(ScoreRule.Names.Length, Enum.GetValues<ScoreRule.Area>().Length);
        // the figures stand area by area, as the sum over them takes for granted
        var order = ScoreRule.Figs.Select(f => f.In).Distinct().ToList();
        Assert.Equal(ScoreRule.Figs.Select(f => f.In), order.SelectMany(a => ScoreRule.Figs.Where(f => f.In == a).Select(f => f.In)));
    }

    // As the drawing says: 35 figures for an outfield player, 13 for a keeper
    [Fact]
    public void The_drawing_counts_right()
    {
        bool Keeps(ScoreRule.Area a) => ScoreRule.Share("GK")[(int)a] > 0;
        Assert.Equal(35, ScoreRule.Figs.Count(f => !Keeps(f.In)));
        Assert.Equal(13, ScoreRule.Figs.Count(f => Keeps(f.In)));
    }

    [Fact]
    public void The_figures_of_a_kind_are_asked_of_that_kind_only()
    {
        int Asks(int pos) => Enumerable.Range(0, N).Count(i => ScoreRule.Asked(i, pos));
        Assert.Equal(16, Asks(1));      // its saves and penalties are in no score (PeerScaleRule)
        Assert.Equal(N - 9, Asks(16384));
        Assert.Equal(Enumerable.Range(0, N).Count(), ScoreRule.Raws.Select(r => r.Key).Distinct().Count());
        // the first 18 as every screen has them, in that order
        Assert.Equal("xG Sh xA KP Cr Prog Drb Pas Pas% Press PossW Tck Int Hdr Hdr% xGP Sv% CS".Split(' '), ScoreRule.Raws.Take(ScoreRule.Shown).Select(r => r.Key));
        // whatever a kind's score is made of is asked of it
        foreach (bool keeper in new[] { true, false })
        {
            var r = Player(new Random(1), 0, 0, 900, keeper);
            foreach (var f in ScoreRule.Figs) if (ScoreRule.Share(keeper ? "GK" : "CB")[(int)f.In] > 0) Assert.False(float.IsNaN(f.Of(r)), f.Key);
        }
    }

    [Fact]
    public void A_page_waits_only_for_what_counts()
    {
        foreach (bool keeper in new[] { true, false })
        {
            var r = Player(new Random(2), 0, 0, 900, keeper);           // the other kind's figures never answered
            Assert.True(ScoreRule.Had(r));
            r[ScoreRule.At("Prog")] = float.NegativeInfinity;           // answered, no number
            Assert.True(ScoreRule.Had(r));
            r[ScoreRule.At("Prog")] = float.NaN; Assert.False(ScoreRule.Had(r));
            r[ScoreRule.At("Prog")] = 3; r[N] = float.NaN; Assert.False(ScoreRule.Had(r));
            r[N] = keeper ? 1 : 16; r[N + 1] = float.NaN; Assert.False(ScoreRule.Had(r));
        }
    }

    // The owner, 23 Dec: keepers "disproportionately high", nobody outfield above 70. A score means the same in every position.
    [Fact]
    public void Keepers_and_outfield_players_are_on_one_scale()
    {
        foreach (var (pos, alike) in new[] { ("GK", 0.85), ("CB", 0.25), ("ST", 0.25), ("CM", 0.0) })
        {
            var (pool, rows) = League(pos, 200, alike);
            var s = rows.Select(r => pool.Score(pos, r, pos).Value.Score).ToList();
            Assert.InRange(s.Count(x => x >= 70) / 200.0, 0.22, 0.38);
            Assert.InRange(s.Count(x => x >= 90) / 200.0, 0.04, 0.16);
            Assert.InRange(s.Count(x => x < 50) / 200.0, 0.40, 0.60);
            Assert.InRange(s.Min(), 1, 6); Assert.InRange(s.Max(), 94, 99);
        }
    }

    [Fact]
    public void Better_figures_never_lower_it()
    {
        var (pool, rows) = League("ST", 60, 0.3);
        foreach (var r in rows.Take(20))
        {
            double was = pool.Score("ST", r, "ST").Value.Exact;
            var b = (float[])r.Clone();
            b[ScoreRule.At("npxG")] += 2; b[ScoreRule.At("xA")] += 1; b[ScoreRule.At("Lost")] = 0.2f;
            Assert.True(pool.Score("ST", b, "ST").Value.Exact > was);
        }
    }

    [Fact]
    public void Few_minutes_keep_it_near_the_middle()
    {
        var (pool, rows) = League("CB", 80, 0.4);
        var best = rows.OrderByDescending(r => pool.Score("CB", r, "CB").Value.Exact).First();
        double At(int mins) { var r = (float[])best.Clone(); r[N + 1] = mins; return pool.Score("CB", r, "CB").Value.Exact; }
        Assert.True(At(300) < At(900)); Assert.True(At(900) < At(2700)); Assert.True(At(300) > 50);
        // half of the way at 300, three quarters at 900
        var p = pool.ForScore("CB", best);
        var share = ScoreRule.Share("CB");
        double full = ScoreRule.Of(p, share, 1e9f, out _);
        Assert.Equal(full / 2, ScoreRule.Of(p, share, 300, out _), 3);
        Assert.Equal(full * 0.75, ScoreRule.Of(p, share, 900, out _), 3);
        Assert.Equal(full / 2, ScoreRule.Of(p, share, float.NaN, out _), 3);
    }

    [Fact]
    public void What_FM_leaves_out_is_left_out()
    {
        var (pool, rows) = League("W", 40, 0.3);
        int all = pool.Score("W", rows[0], "W").Value.Counted;
        Assert.Equal(30, all);                                          // the 35 but clearances, blocks and the three in the air
        var some = (float[])rows[0].Clone();
        foreach (var k in new[] { "npxG", "G", "Ast", "Spr" }) some[ScoreRule.At(k)] = float.NegativeInfinity;
        var s = pool.Score("W", some, "W").Value;
        Assert.Equal(all - 4, s.Counted);                                // goals, goals above xG, assists, sprints; xG stands in for the penalty-free one
        var none = Enumerable.Repeat(float.NaN, N + 3).ToArray(); none[N] = 16; none[N + 1] = 900;
        Assert.Null(pool.Score("W", none, "W"));
        none[ScoreRule.At("Tck")] = 3;                                   // 5 of the 100 in shares
        Assert.Null(pool.Score("W", none, "W"));
        Assert.Null(pool.Score("ST", rows[0], "ST"));                    // nobody of that position read
        Assert.Null(pool.Score("W", rows[0], "no such"));
    }

    // FM answers a figure for everybody with 0 where it doesn't follow a league that closely
    [Fact]
    public void A_figure_that_is_the_same_for_all_counts_for_nobody()
    {
        var (_, rows) = League("CM", 30, 0.2);
        foreach (var r in rows) { r[ScoreRule.At("Dist")] = 0; r[ScoreRule.At("Mis")] = 0; }
        var pool = new PeerPool("x", false); pool.Set("CM", rows, N);
        var p = pool.ForScore("CM", rows[3]);
        for (int f = 0; f < p.Length; f++) if (ScoreRule.Figs[f].Key is "Dist" or "Mis") Assert.Equal(-1, p[f]);
        Assert.NotNull(pool.Score("CM", rows[3], "CM"));
    }

    [Fact]
    public void Too_few_players_have_no_scale()
    {
        var (pool, rows) = League("GK", 4, 0.5);
        Assert.Null(pool.Score("GK", rows[0], "GK"));
        var (five, r5) = League("GK", 6, 0.5);
        Assert.NotNull(five.Score("GK", r5[0], "GK"));
    }

    [Fact]
    public void Figures_worked_out_of_two()
    {
        var r = new float[N + 3];
        double F(string key) => ScoreRule.Figs.First(f => f.Key == key).Of(r);
        void Put(string key, float v) => r[ScoreRule.At(key)] = v;
        r[N + 1] = 450;
        Put("G", 0.8f); Put("xG", 0.5f); Put("Sh", 2.5f); Put("SoT", 1f); Put("Cr", 1f); Put("CrA", 4f); Put("Press", 9f); Put("PrsA", 30f);
        Assert.Equal(0.3, F("G-xG"), 3); Assert.Equal(0.2, F("xG/Sh"), 3); Assert.Equal(0.4, F("SoT%"), 3); Assert.Equal(0.25, F("Cr%"), 3); Assert.Equal(0.3, F("Press%"), 3);
        Put("Mis", 2); Put("YC", 1); Put("RC", 1);
        Assert.Equal(0.4, F("Mis"), 3); Assert.Equal(0.8, F("Cards"), 3);
        Put("RC", float.NegativeInfinity);
        Assert.Equal(0.2, F("Cards"), 3);
        Put("Sv%", 74); Put("xSv%", 0.7f);                              // whichever way FM gives a rate
        Assert.Equal(4, F("Sv+"), 2);
        Put("xSv%", 71); Assert.Equal(3, F("Sv+"), 2);
        Put("xSv%", 0); Assert.True(double.IsNaN(F("Sv+")));
        Put("CrA", 0); Put("Sh", 0); Put("Held%", 0);
        Assert.True(double.IsNaN(F("Cr%"))); Assert.True(double.IsNaN(F("xG/Sh"))); Assert.True(double.IsNaN(F("SoT%"))); Assert.True(double.IsNaN(F("Held%")));
        Put("Tck", 2); Put("Tck%", 0); Assert.True(double.IsNaN(F("Tck%")));   // tackles won, and a rate of 0: FM left it empty
        Put("npxG", float.NaN); Assert.Equal(0.5, F("npxG"), 3);
    }

    [Fact]
    public void The_areas_say_where_a_player_stands_in_each()
    {
        var (pool, rows) = League("CB", 60, 0.2);
        var r = (float[])rows[0].Clone();
        foreach (var k in new[] { "Hdr", "Hdr%", "KHdr" }) r[ScoreRule.At(k)] = 500;
        foreach (var k in new[] { "Prog", "Pas", "Pas%" }) r[ScoreRule.At(k)] = 0.01f;
        foreach (var k in new[] { "Clr", "Blk" }) r[ScoreRule.At(k)] = float.NaN;
        var a = pool.Areas("CB", pool.ForScore("CB", r), 900, "CB");
        Assert.Equal(ScoreRule.Areas("CB").Select(x => (x.Area, x.Share)), a.Select(x => (x.Area, x.Share)));
        Assert.Equal(ScoreRule.Area.Winning, a[0].Area);                 // the biggest share first
        Assert.True(a.First(x => x.Area == ScoreRule.Area.Air).Score >= 95);
        Assert.True(a.First(x => x.Area == ScoreRule.Area.Passing).Score <= 5);
        Assert.Equal(-1, a.First(x => x.Area == ScoreRule.Area.Box).Score);
        Assert.Empty(pool.Areas("CB", null, 900, "CB"));
    }

    [Fact]
    public void A_role_ranks_the_same_players_by_other_shares()
    {
        var (pool, rows) = League("ST", 60, 0.2);
        var poach = (float[])rows[0].Clone();
        foreach (var k in new[] { "npxG", "xG", "G", "SoT" }) poach[ScoreRule.At(k)] = 500;
        foreach (var k in new[] { "Press", "PrsA", "Spr", "Dist" }) poach[ScoreRule.At(k)] = 0.01f;
        Assert.True(pool.Score("ST", poach, "POA").Value.Score > pool.Score("ST", poach, "PF").Value.Score);
        // a keeper scored as a centre-back: FM is asked nothing of the kind for him
        var (keepers, k0) = League("GK", 20, 0.5);
        Assert.Null(keepers.Score("GK", k0[0], "ST"));
    }

    [Fact]
    public void Read_anew_everything_is_worked_out_anew()
    {
        var (pool, rows) = League("DM", 40, 0.3);
        double was = pool.Score("DM", rows[0], "DM").Value.Exact;
        var better = rows.Select(r => { var c = (float[])r.Clone(); foreach (var k in new[] { "Tck", "Int", "PossW", "Prog" }) c[ScoreRule.At(k)] += 3; return c; }).ToList();
        pool.Set("DM", better, N);
        Assert.True(pool.Score("DM", rows[0], "DM").Value.Exact < was);
    }

    // A page asks for a position's first score while it opens: 60 players in well under a frame
    [Fact]
    public void It_is_quick()
    {
        // the best of eight goes: the other tests run at the same time
        double first = 1e9, all = 1e9;
        for (int go = 0; go < 8; go++)
        {
            var (pool, rows) = League("CB", 60, 0.3, 5 + go);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            pool.Score("CB", rows[0], "CB");
            first = Math.Min(first, sw.Elapsed.TotalMilliseconds);
            var figs = rows.Select(r => pool.ForScore("CB", r)).ToList();
            sw.Restart();
            for (int i = 0; i < 6000; i++) pool.Score("CB", figs[i % 60], 900, "CB");
            all = Math.Min(all, sw.Elapsed.TotalMilliseconds);
        }
        Assert.True(first < 10, $"first {first:0.00} ms");
        Assert.True(all < 60, $"6,000 scores {all:0.0} ms");
    }

    [Fact]
    public void It_says_what_it_means() => Assert.Equal("Better than about 93 in 100 attacking mids in Eredivisie", ScoreRule.Means(93, "AM", "Eredivisie"));
}
