using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Outlier.Tests;

// A list that gets one more column keeps what it has on the screen: only what is new is made (BxMend; the owner on 0.55.0: "List stutters when adding columns.")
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
            var row = new List<BxMend.Op>(); Assert.True(BxMend.Row(la.Row(i), lb.Row(i), row), $"row {i}"); Assert.DoesNotContain(row, q => q.What is BxMend.Kind.Add or BxMend.Kind.Remove && (q.Now ?? q.Was).Any(k => k.Act != null)); Assert.InRange(row.Count(q => q.What == BxMend.Kind.Add), 1, 3);
        }
    }
}
