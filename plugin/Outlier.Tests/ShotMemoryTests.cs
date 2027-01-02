using System;
using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;

public class ShotMemoryTests
{
    // A little memory of its own, with a match in it
    private sealed class Mem
    {
        public readonly Dictionary<long, byte> B = new(); public const long File = 0x180000000, ListAt = 0x200000, VecAt = 0x208000, Client = 0x210000, M = 0x300000, P = 0x400000, Vec = 0x500000, NoteAt = 0x600000, Ids = 0x700000, Xgs = 0x800000; public int N;
        public void Put(long at, byte[] b) { for (int i = 0; i < b.Length; i++) B[at + i] = b[i]; }
        public void L(long at, long v) => Put(at, BitConverter.GetBytes(v)); public void I(long at, int v) => Put(at, BitConverter.GetBytes(v)); public void F(long at, float v) => Put(at, BitConverter.GetBytes(v));
        public bool Look(long at, byte[] into) { if (!B.ContainsKey(at)) return false; for (int i = 0; i < into.Length; i++) into[i] = B.GetValueOrDefault(at + i); return true; }
        public Mem()
        {
            I(File + 0x3c, 0x100); Put(File + 0x108, BitConverter.GetBytes(ShotMemory.Stamp)); Put(File + 0x150, BitConverter.GetBytes(ShotMemory.Size));
            L(File + ShotMemory.Watched, ListAt); L(ListAt + ShotMemory.First, VecAt); L(ListAt + ShotMemory.Last, VecAt + 16); L(VecAt, Client); L(Client, File + ShotMemory.Viewer); L(Client + ShotMemory.Held, M); L(M, File + ShotMemory.Match); L(M + ShotMemory.Pitch, P); F(P + ShotMemory.HalfWide, 34); F(P + ShotMemory.HalfLong, 52.5f); I(M + ShotMemory.Now, 900);
        }
        public void Add(int kind, float x, float y, int next = -1, float xg = 0, int side = 0)
        {
            int k = N++; long at = NoteAt + k * 0x80; Put(at, new byte[0x70]); F(at, x); F(at + 4, y); I(at + 0x40, k); I(at + 0x44, 100 + k); Put(at + 0x68, new[] { (byte)kind }); Put(at + 0x6a, new[] { (byte)side });
            if (next >= 0) { L(at + 0x30, Ids + next * 16); I(Ids + next * 16 + 4, next); }
            if (xg > 0) { long v = Xgs + k * 0x100, d = v + 0x40; L(at + 0x48, v); L(at + 0x50, v + 8); L(v, d); Put(d, new byte[0x38]); L(d, File + ShotMemory.Measured); F(d + 0x2c, xg); }
            I(Vec + k * 16, k); L(Vec + k * 16 + 8, at); L(M + ShotMemory.Notes, Vec); L(M + ShotMemory.Notes + 8, Vec + N * 16);
        }
        public ShotMemory Of() => new(File, Look);
    }

    [Fact]
    public void Only_the_file_it_was_made_on()
    {
        var m = new Mem(); Assert.True(ShotMemory.Right(Mem.File, m.Look)); m.I(Mem.File + 0x108, 5); Assert.False(ShotMemory.Right(Mem.File, m.Look)); Assert.False(ShotMemory.Right(0x999000, m.Look));
    }

    [Fact]
    public void A_shot_with_its_spot_its_xg_and_what_came_of_it()
    {
        var m = new Mem(); m.Add(0x36, 1, 1); m.Add(ShotMemory.Shot, 5, 41.5f, 2, 0.31f, 1); var r = m.Of(); Assert.True(r.Look()); var s = Assert.Single(r.Shots); Assert.Equal(0, r.Slot);
        Assert.Equal((5f, 41.5f, 1, 101), (s.X, s.Y, s.Side, s.Slice)); Assert.Contains(0.31f, s.Xg); Assert.Equal(0, s.End);
        m.Add(0x36, 5, 42, 3); r.Look(); Assert.Equal(0, s.End); m.Add(1, 0, 52.5f); m.Add(ShotMemory.Shot, 0, 40); m.Add(4, 0, 52); Assert.True(r.Look()); Assert.Same(s, r.Shots[0]); Assert.Equal(new[] { 1, 4 }, r.Shots.Select(q => q.End)); Assert.Equal("- - 2:54 -", s.Tied);
    }

    // As in a match of FM's own: the page's copy without a note, and the one that is played among the fixtures to play
    private static (Mem, long Real) Played(long fixtureOfIt, long fixtureOfPage)
    {
        var m = new Mem(); m.Add(ShotMemory.Shot, 5, 41.5f); const long real = 0x350000, all = 0x900000, vec = 0x908000, entry = 0x910000, basic = 0x918000;
        foreach (var (k, v) in m.B.Where(q => q.Key >= Mem.M && q.Key < Mem.M + 0x20000).ToList()) m.B[real + k - Mem.M] = v; m.L(real, Mem.File + ShotMemory.GameMatch); m.L(Mem.M + ShotMemory.Notes, 0); m.L(Mem.M + ShotMemory.Notes + 8, 0);
        m.L(Mem.File + ShotMemory.Playing, all); m.L(all, Mem.File + ShotMemory.Manager); foreach (int l in ShotMemory.Lists) { m.L(all + l, 0); m.L(all + l + 8, 0); } m.L(all + 0x20, vec); m.L(all + 0x28, vec + 16); m.L(vec, basic); m.L(vec + 8, entry); m.L(basic, Mem.File + 0x4e67e68);
        m.L(entry, Mem.File + ShotMemory.InFull); m.L(entry + ShotMemory.Fixture, fixtureOfIt); m.L(entry + ShotMemory.Played, real); m.L(Mem.Client + ShotMemory.Shown, fixtureOfPage);
        foreach (long f in new[] { 0xA00000L, 0xA10000L, 0xA20000L }) { m.L(f + 8, f + 0x100); m.I(f + 0x108, f == 0xA20000L ? 9 : 5); m.I(f + ShotMemory.Other, 77); } return (m, real);
    }

    [Theory] [InlineData(0xA00000L, "the same fixture")] [InlineData(0xA10000L, "the fixture's numbers")] [InlineData(0xA20000L, "the only one")]
    public void The_match_that_is_played_not_the_pages_copy(long page, string how)
    {
        var (m, real) = Played(0xA00000, page); var r = m.Of(); Assert.True(r.Look()); Assert.Equal((real, how), (r.Which, r.How)); Assert.Single(r.Shots); Assert.Equal("0/2/0 fixtures to play, 1 in full, 1 with a match", r.Found);
        // put away when it is over: what was seen stays
        m.L(0x900000 + 0x28, 0x908000 + 8); Assert.False(r.Look()); Assert.Single(r.Shots); Assert.Equal(real, r.Which);
    }

    [Fact]
    public void Of_several_matches_only_the_pages_own()
    {
        var (m, real) = Played(0xA00000, 0xA20000); const long second = 0x920000, other = 0x380000; m.L(0x900000 + 0x28, 0x908000 + 24); m.L(0x908000 + 16, second); m.L(second, Mem.File + ShotMemory.InFull); m.L(second + ShotMemory.Fixture, 0xA10000); m.L(second + ShotMemory.Played, other); m.L(other, Mem.File + ShotMemory.GameMatch);
        var r = m.Of(); r.Look(); Assert.Equal((Mem.M, "the page's copy"), (r.Which, r.How)); Assert.Empty(r.Shots); m.L(Mem.Client + ShotMemory.Shown, 0xA00000); r.Look(); Assert.Equal(real, r.Which); Assert.Single(r.Shots);
    }

    [Fact]
    public void Nothing_there_is_an_answer()
    {
        var m = new Mem(); m.L(Mem.ListAt + ShotMemory.Last, Mem.VecAt); var r = m.Of(); Assert.False(r.Look()); Assert.Equal("no match", r.Why); Assert.Empty(r.Shots);
        m = new Mem(); m.L(Mem.M, 77); Assert.False(m.Of().Look());                                       // not a match
        m = new Mem(); m.L(Mem.M, Mem.File + ShotMemory.GameMatch); Assert.True(m.Of().Look()); m.L(Mem.Client, 5); Assert.False(m.Of().Look());
        m = new Mem(); m.F(Mem.P + ShotMemory.HalfLong, 9000); Assert.False(m.Of().Look());                // no pitch
        m = new Mem(); m.Add(ShotMemory.Shot, 500, 3); Assert.True(m.Of().Look()); m.L(Mem.M + ShotMemory.Notes + 8, Mem.Vec + 7); Assert.False(m.Of().Look());
        m = new Mem(); m.Add(ShotMemory.Shot, 500, 3); r = m.Of(); r.Look(); Assert.Empty(r.Shots);        // a spot off the pitch is none
    }

    [Fact]
    public void Many_notes_come_in_over_a_few_looks_and_another_match_starts_anew()
    {
        var m = new Mem(); for (int i = 0; i < 600; i++) m.Add(i % 100 == 0 ? ShotMemory.Shot : 0x36, 0, 40); var r = m.Of(); r.Look(); Assert.Equal(350, r.Left); r.Look(); r.Look(); Assert.Equal(0, r.Left); Assert.Equal(6, r.Shots.Count);
        const long other = 0x350000; foreach (var (k, v) in m.B.Where(q => q.Key >= Mem.M && q.Key < Mem.M + 0x20000).ToList()) m.B[other + k - Mem.M] = v; m.L(Mem.Client + ShotMemory.Held, other); m.L(other + ShotMemory.Notes, 0); m.L(other + ShotMemory.Notes + 8, 0); r.Look(); Assert.Empty(r.Shots);
    }

    [Fact]
    public void Both_ways_of_play_lie_the_same_way_up()
    {
        var up = new EngineShot { X = 10, Y = 41.5f }; var down = new EngineShot { X = -10, Y = -41.5f };
        Assert.Equal((44f, 11f), ShotMemory.Drawn(up, 34, 52.5f, false)); Assert.Equal((44f, 11f), ShotMemory.Drawn(down, 34, 52.5f, false)); Assert.Equal((24f, 11f), ShotMemory.Drawn(up, 34, 52.5f, true));
        var spot = new EngineShot { X = 0, Y = 41.5f }; var (a, d) = ShotMemory.Drawn(spot, 34, 52.5f, false); Assert.Equal(4, ShotMemory.Cell(a, d, LastMatchPlan.Cells)); Assert.Equal(12, ShotMemory.Cell(30, 48, LastMatchPlan.Cells));
    }

    [Fact]
    public void Apart_is_nothing_when_FM_counts_the_same()
    {
        var l = new[] { new EngineShot { X = 0, Y = 41.5f }, new EngineShot { X = 15, Y = 45 } }; var fm = new (int N, double Xg)[13]; fm[4].N = 1; fm[6].N = 1;
        Assert.Equal(0, ShotMemory.Apart(l, 34, 52.5f, false, fm, LastMatchPlan.Cells)); Assert.Equal(2, ShotMemory.Apart(l, 34, 52.5f, true, fm, LastMatchPlan.Cells));
    }
}
