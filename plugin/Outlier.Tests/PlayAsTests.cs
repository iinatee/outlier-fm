using System.Linq;
using Xunit;

namespace Outlier.Tests;

public class PlayAsTests
{
    [Fact]
    public void AStrikerWhoCanPlayBehindCanBeComparedThere()
    {
        var l = PlayAsRule.Of(16384, Posn.Parse("AM (C), ST (C)")); Assert.Equal("ST", l[0].Short); Assert.Equal(new PlayAsRule.Choice("AM", "Attacking mid", 8192, true), l[1]);
        Assert.All(l.Skip(2), c => Assert.False(c.Fits)); Assert.Equal(7, l.Count); Assert.DoesNotContain(l, c => c.Short == "GK");
    }
    [Fact]
    public void AGoalkeeperAndSomebodyWithoutAPositionHaveNoChoice() { Assert.Empty(PlayAsRule.Of(1, 1)); Assert.Empty(PlayAsRule.Of(0, 0)); }
    [Fact]
    public void EveryChoiceIsOfItsOwnGroupAndKeepsTheSide()
    {
        foreach (var s in Posn.All) foreach (var c in PlayAsRule.Of(s.Mask, s.Mask)) Assert.Equal(c.Short, Posn.Of(c.Mask).Group);
        Assert.Equal(8, PlayAsRule.Of(4096, 4096).Single(c => c.Short == "FB").Mask); Assert.Equal(4, PlayAsRule.Of(2048, 2048).Single(c => c.Short == "FB").Mask); Assert.Equal(512, PlayAsRule.Of(8, 8 | 512).Single(c => c.Short == "W").Mask);
    }
    [Fact]
    public void ChoicesAreKeptForEachCareer()
    {
        var d = PlayAsRule.Read("a|1\tl:7\t8192\r\nb|1\tl:7\t16\nbroken\na|1\tl:8\t3\n"); Assert.Equal(2, d.Count); Assert.Equal(8192, d[("a|1", "l:7")]); Assert.Equal(16, d[("b|1", "l:7")]);
        Assert.Equal(d, PlayAsRule.Read(PlayAsRule.Write(d))); Assert.Equal("lx7", PlayAsRule.Plain("l\x01x\t7"));
    }
    [Fact]
    public void AnotherPositionIsShownAsSuch()
    {
        var f = SquadAreas.Facts(); var m = f.Men.Find(q => q.Chosen); Assert.Equal("MID", m.Part); var t = SquadAreaPlan.Table(f, 1400); var r = t.Kids.Find(b => b.Key == "man" + m.Id); var spot = r.Kids.Find(b => b.Do == "as:" + m.Id); Assert.Equal(("Position in FM", "ST"), spot.Tip[0]);
        Assert.True(r.Y < t.Kids.Find(b => b.Key == "partATT").Y); Assert.DoesNotContain(t.Kids.Where(b => b.Key?.StartsWith("man") == true), b => b.Kids.Exists(k => k.Do == "as:" + f.Men.Find(q => q.Part == "GK").Id));
        var menu = SquadAreaPlan.Menu(m, 1900, 700, 1800, 690); var box = menu.Kids[0]; Assert.True(box.X + box.W <= 1900 && box.Y + box.H <= 700); Assert.Equal(6, box.Kids.Count(k => k.Do != null && k.Do.Contains('>')));
    }
}
