using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Outlier.Tests;

// A list that gets one more column keeps what it has on the screen: only what is new is made (BxMend; the owner on 0.55.0: "List stutters when adding columns.")
[Collection("the scale")]      // compares colours, which ScaleTests changes: never at the same time
public class BxMendTests
{
    private static Bx B(float x, string text = null, string act = null, float w = 10) => new() { X = x, W = w, H = 10, Text = text, Do = act };
    private static Bx P(params Bx[] kids) => new() { W = 100, H = 20, Kids = kids.ToList() };
    private static string Ops(Bx a, Bx b, bool free = true) { var o = new List<BxMend.Op>(); return BxMend.Kids(a, b, free, o) ? string.Join(" ", o.Select(q => $"{q.What}{(q.Now ?? q.Was).Text}")) : "no"; }

    [Fact]
    public void Only_what_is_other_is_touched()
    {
        Assert.Equal("", Ops(P(B(0, "a"), B(10, "b")), P(B(0, "a"), B(10, "b")))); Assert.Equal("Moveb", Ops(P(B(0, "a"), B(10, "b")), P(B(0, "a"), B(20, "b")))); Assert.Equal("Sizea", Ops(P(B(0, "a")), P(B(0, "a", w: 30))));
        Assert.Equal("Moveb Addc", Ops(P(B(0, "a"), B(10, "b")), P(B(0, "a"), B(10, "c"), B(20, "b")))); Assert.Equal("Removea", Ops(P(B(0, "a"), B(10, "b")), P(B(10, "b"))));
        Assert.Equal("Removea Addc", Ops(P(B(0, "a")), P(B(0, "c")), false)); Assert.Equal("no", Ops(P(B(0, "a", "x")), P(B(0, "a", "y")), false)); Assert.Equal("Removea Adda", Ops(P(B(0, "a", "x")), P(B(0, "a", "y"))));      // something to press isn't swapped within a part
    }

    [Fact]
    public void What_is_up_is_handed_on_and_what_is_new_lies_over_the_one_before_it()
    {
        var a = P(B(0, "a"), B(10, "b")); for (int i = 0; i < 2; i++) a.Kids[i].Made = "e" + i; var b = P(B(0, "a"), B(10, "c"), B(20, "b")); var o = new List<BxMend.Op>(); Assert.True(BxMend.Kids(a, b, true, o)); Assert.Equal("e0", b.Kids[0].Made); Assert.Equal("e1", b.Kids[2].Made); Assert.Null(b.Kids[1].Made);
        var add = o.Single(q => q.What == BxMend.Kind.Add); Assert.Same(b.Kids[0], add.After); Assert.Same(b, add.In); Assert.True(b.Kids[1].Apart);
    }

    private static Bx Tile(bool dev, bool intensity, params string[] more)
    {
        var f = Trainings.Facts(); f.Of = Trainings.Says; f.Known = (_, _) => true; var l = intensity ? TrainingPeople.OfIntensity : dev ? TrainingPeople.OfDevelopment : TrainingPeople.OfIndividual; var v = Trainings.Chose(l, true, "", "Player", l.Standard.Skip(1).Concat(more).ToArray());
        return (intensity ? TrainingGroups.Intensity(f, v, 2030, 867) : dev ? TrainingPeople.Development(f, v, 2030, 867) : TrainingPeople.Individual(f, v, 2030, 867)).Kids.First(q => q.Key == "people");
    }

    [Theory]
    [InlineData(false, false)] [InlineData(true, false)] [InlineData(false, true)]
    public void One_more_column_makes_its_own_cells_and_none_of_FMs_buttons(bool dev, bool intensity)
    {
        var (a, b) = (Tile(dev, intensity), Tile(dev, intensity, "height")); Assert.True(a.Mends && b.Mends); Assert.Equal(BxMend.Self(a), BxMend.Self(b)); var o = new List<BxMend.Op>(); Assert.True(BxMend.Kids(a, b, true, o)); var (la, lb) = (a.Kids.Find(k => k.Scrolls), b.Kids.Find(k => k.Scrolls)); Assert.True(la.Rows == lb.Rows && la.Rows > 5); Assert.True(intensity || dev || la.Row(0).Any(k => k.Act != null));
        for (int i = 0; i < la.Rows; i++)
        {
            var row = new List<BxMend.Op>(); var was = la.Row(i); was.Made = "up"; Assert.True(BxMend.Whole(was, lb.Row(i), row), $"row {i}"); Assert.DoesNotContain(row, q => q.What is BxMend.Kind.Add or BxMend.Kind.Remove && (q.Now ?? q.Was).Any(k => k.Act != null)); Assert.InRange(row.Count(q => q.What == BxMend.Kind.Add), 1, 3);
        }
    }

    // ---- a whole list changed in place, with boxes that stand for what is on the screen: what ClubView does (Mend1, Commit), step by step. On 0.56.0 the new heading had no box to go into, and the
    // page was lost with the first column that was added

    private sealed class El { public El In; public readonly List<El> Kids = new(); public Bx B; public float X, Y, W, H; }
    private static El Put(El into, Bx b) { Assert.NotNull(into); var e = new El { In = into, B = b, X = b.X, Y = b.Y, W = b.W, H = b.H }; into.Kids.Add(e); b.Made = e; if (b.Mends && b.Kids != null) foreach (var k in b.Kids) k.Apart = !k.Scrolls; if (b.Kids != null) foreach (var k in b.Kids) if (!k.Scrolls) Put(e, k); return e; }
    private sealed class Up { public El Root = new(), List; public Bx Tile; public List<Bx> Rows = new(); }
    private static Bx RowAt(Bx tile, int i) { var r = tile.Kids.Find(k => k.Scrolls).Row(i); r.Mends = true; return r; }
    private static Up Fresh(Bx tile) { var u = new Up { Tile = tile }; var e = Put(u.Root, tile); var list = tile.Kids.Find(k => k.Scrolls); u.List = new El { In = e }; list.Made = u.List; e.Kids.Add(u.List); for (int i = 0; i < Math.Min(14, list.Rows); i++) { var r = RowAt(tile, i); Put(u.List, r); u.Rows.Add(r); } return u; }
    private static void Change(Up u, Bx to)
    {
        var ops = new List<BxMend.Op>(); Assert.True(BxMend.Whole(u.Tile, to, ops)); var rows = new List<Bx>(); void Adds(int from) { for (int i = from; i < ops.Count; i++) if (ops[i].What == BxMend.Kind.Add) { var op = ops[i]; var into = (El)op.In.Made; var e = Put(into, op.Now); if (op.After?.Made is El under) Assert.Same(into, under.In); } } Adds(0);
        for (int i = 0; i < u.Rows.Count; i++) { int from = ops.Count; var now = RowAt(to, i); Assert.True(BxMend.Whole(u.Rows[i], now, ops)); rows.Add(now); Adds(from); }
        foreach (var op in ops)
        {
            if (op.What == BxMend.Kind.Add) continue; var e = (El)op.Was.Made; if (op.What == BxMend.Kind.Remove) { Assert.True(e.In.Kids.Remove(e)); continue; } e.X = op.Now.X; e.Y = op.Now.Y; if (op.What == BxMend.Kind.Size) { e.W = op.Now.W; e.H = op.Now.H; }
        }
        u.Tile = to; u.Rows = rows;
    }
    private static string Seen(El e) => $"[{e.X:0.##},{e.Y:0.##},{e.W:0.##},{e.H:0.##} {(e.B == null ? "" : BxMend.Self(e.B))}{string.Concat(e.Kids.Select(Seen).OrderBy(x => x, StringComparer.Ordinal))}]";

    [Theory]
    [InlineData(false, false)] [InlineData(true, false)] [InlineData(false, true)]
    public void A_list_changed_in_place_is_the_same_as_one_made_anew(bool dev, bool intensity)
    {
        var l = intensity ? TrainingPeople.OfIntensity : dev ? TrainingPeople.OfDevelopment : TrainingPeople.OfIndividual; var f = Trainings.Facts(); f.Of = Trainings.Says; f.Known = (_, _) => true; var v = new TrainLook { Man = "p1" };
        Bx Now() => (intensity ? TrainingGroups.Intensity(f, v, 2030, 867) : dev ? TrainingPeople.Development(f, v, 2030, 867) : TrainingPeople.Individual(f, v, 2030, 867)).Kids.First(q => q.Key == "people"); bool Do(string s) => ColumnMenu.Press(s, v.Cols, l, v.Pick, _ => "position");
        var up = Fresh(Now()); string set = string.Join(",", ColumnSets.Fitting(l, ColumnSets.Of(l)[^1].Keys, 1200, 10));
        foreach (string s in new[] { "turn:height", "turn:foot", "turn:wage", "put:wage>position", "drop:foot", "right:position", "turn:a:pace", "set:4:" + set, "turn:height", "reset", "turn:expires", "reset" })
        { int was = v.Cols.Version; Assert.True(Do(s), s); Assert.NotEqual(was, v.Cols.Version); Change(up, Now()); Assert.Equal(Seen(Fresh(Now()).Root), Seen(up.Root)); Assert.NotNull(up.Tile.Made); }
    }
}
