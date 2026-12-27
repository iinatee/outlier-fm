using System.Linq;
using Outlier;
using Xunit;
using static Outlier.NamesApart;

namespace Outlier.Tests;

public class NamesApartTests
{
    // the places round a dot, as on the graph: right, left, above, below; Cost: 200 for each other dot of ours it covers
    private static Spot[] Round((float X, float Y) c, float w, (float X, float Y)[] dots) => new[] { (c.X + 17, c.Y - 9), (c.X - 17 - w, c.Y - 9), (c.X - w / 2, c.Y - 35), (c.X - w / 2, c.Y + 17) }
        .Select(p => new Spot(p.Item1, p.Item2, w, 18, 200 * dots.Count(d => d != c && d.X + 13 > p.Item1 && d.X - 13 < p.Item1 + w && d.Y + 13 > p.Item2 && d.Y - 13 < p.Item2 + 18))).ToArray();

    // The run of 0.46.1: Zubimendi's name lay over Rice's dot
    [Fact]
    public void NoNameOfOursCoversAnotherOfOursWhereThereIsAWayRound()
    {
        var dots = new[] { (122f, 260f), (149f, 281f), (231f, 281f) }; var w = new[] { 145f, 164f, 128f };
        var names = dots.Select((d, i) => Round(d, w[i], dots)).ToArray(); var at = Best(names);
        var l = at.Select((k, i) => names[i][k]).ToList();
        Assert.All(l, s => Assert.Equal(0f, s.Cost));
        for (int i = 0; i < l.Count; i++) for (int j = i + 1; j < l.Count; j++) Assert.False(l[i].Meets(l[j]));
    }

    [Fact]
    public void TheFirstNameGivesWayWhereOnlyThatHelps()
    {
        var only = new[] { new Spot(0, 0, 100, 18, 0) }; var two = new[] { new Spot(50, 0, 100, 18, 0), new Spot(50, 40, 100, 18, 6) };
        Assert.Equal(new[] { 1, 0 }, Best(new[] { two, only }));
        Assert.Equal(new[] { -1, 0 }, Best(new[] { System.Array.Empty<Spot>(), only }));
        Assert.Empty(Best(System.Array.Empty<Spot[]>()));
    }

    // A squad of twelve in one heap: an answer for each, and soon
    [Fact]
    public void AHeapOfThemIsSettledInTime()
    {
        var dots = Enumerable.Range(0, 12).Select(i => (100f + i % 4 * 9, 100f + i / 4 * 9)).ToArray(); var names = dots.Select(d => Round(d, 120, dots)).ToArray();
        var watch = System.Diagnostics.Stopwatch.StartNew(); var at = Best(names);
        Assert.All(at, k => Assert.True(k >= 0)); Assert.True(watch.ElapsedMilliseconds < 100, watch.ElapsedMilliseconds + " ms");
    }
}
