using System;
using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;

// The small formation (owner 1 Jan 2027, of 0.55.0: "Small formations need to be cleaner when positions are tight."): straight lines, one size, no plates. Plates = the ground the letters take
public class SmallFormationTests
{
    private static readonly Dictionary<string, string> All = new()
    {
        ["4-2-3-1"] = "GK DR DCR DCL DL DMR DML AMR AMC AML ST", ["4-3-3"] = "GK DR DCR DCL DL DM MCR MCL AMR AML ST", ["3-4-2-1"] = "GK DCR DC DCL WBR DMR DML WBL AMCR AMCL ST",
        ["5-3-2"] = "GK DR DCR DC DCL DL MCR MC MCL STR STL", ["4-4-2"] = "GK DR DCR DCL DL MR MCR MCL ML STR STL", ["3-5-2"] = "GK DCR DC DCL WBR MCR DM MCL WBL STR STL", ["4-1-2-1-2"] = "GK DR DCR DCL DL DM MCR MCL AMC STR STL", ["4-2-2-2"] = "GK DR DCR DCL DL DMR DML AMCR AMCL STR STL"
    };
    public static IEnumerable<object[]> Every() => from k in All.Keys from w in new[] { (2258f, 786f), (2258f, 750f), (2100f, 700f) } select new object[] { k, w.Item1, w.Item2 };

    internal static (List<Bx> Plates, List<Bx> Faces) Drawn(string shape, float w, float h)
    {
        var f = MatchStages.Late(); var p = All[shape].Split(' '); for (int i = 0; i < 11; i++) f.Now.Away.Men[i].Pos = MatchStages.Pos(p[i]);
        var t = MatchGrid.Part(f, "ashape", w, h); var lawns = new List<Bx>(); void Go(Bx b) { if (b.Kids == null) return; if (b.Sig == "lawn") lawns.Add(b); foreach (var k in b.Kids) Go(k); } Go(t); var l = lawns.Single().Kids;
        return (l.Where(b => b.Text is { Length: > 1 } && b.Narrow && b.Bold).Select(b => new Bx { X = b.X, Y = b.Y + b.H / 2 - b.Size * 0.48f, W = b.W, H = b.Size * 0.96f, Size = b.Size, Text = b.Text }).ToList(), l.Where(b => b.W == b.H && b.W is >= 16 and <= 30 && b.Round == b.W / 2).Aggregate(new List<Bx>(), (o, b) => { if (!o.Any(q => Math.Abs(q.X - b.X) < 3 && Math.Abs(q.Y - b.Y) < 3)) o.Add(b); return o; }));
    }

    [Theory, MemberData(nameof(Every))]
    public void No_name_touches_another_or_a_face(string shape, float w, float h)
    {
        var (plates, faces) = Drawn(shape, w, h); Assert.True(plates.Count == 11 && faces.Count == 11, $"{shape} {w}: {plates.Count} names, {faces.Count} faces");
        Assert.True(plates.Max(p => p.Size) - plates.Min(p => p.Size) < 0.6f, $"{shape}: names of {plates.Min(p => p.Size)} and {plates.Max(p => p.Size)}"); Assert.Single(faces.Select(q => q.W).Distinct());
        Assert.All(MatchStages.Late().Now.Away.Men.Take(11), m => Assert.Contains(plates, p => m.Says.EndsWith(p.Text)));
        for (int i = 0; i < 11; i++) for (int j = 0; j < 11; j++)
        {
            if (i == j) continue; var a = plates[i]; var b = plates[j];
            float gx = Math.Max(a.X, b.X) - Math.Min(a.X + a.W, b.X + b.W), gy = Math.Max(a.Y, b.Y) - Math.Min(a.Y + a.H, b.Y + b.H); Assert.True(gx >= 2.9f || gy >= 1, $"{shape}: names {i} and {j}: {gx:0.0} across, {gy:0.0} down");
            var q = faces[j]; float fx = Math.Max(a.X, q.X) - Math.Min(a.X + a.W, q.X + q.W), fy = Math.Max(a.Y, q.Y) - Math.Min(a.Y + a.H, q.Y + q.H); Assert.True(fx >= 1 || fy >= 0, $"{shape}: name {i} and face {j}: {fx:0.0} across, {fy:0.0} down");
        }
    }
}
