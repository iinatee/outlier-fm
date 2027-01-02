using System;
using System.Linq;
using Xunit;

namespace Outlier.Tests;

// The small formation on the match page has everyone where the large one has him (owner 2 Jan 2027, of 0.59.1: "This small formation is just incorrect.")
public class SmallFormationTests
{
    private static int At(string s) => s switch { "DCL" => 16 | Spots.LeftOf, "DCR" => 16 | Spots.RightOf, "DML" => 128 | Spots.LeftOf, "DMR" => 128 | Spots.RightOf, "MCL" => 1024 | Spots.LeftOf, "MCR" => 1024 | Spots.RightOf, "AMCL" => 8192 | Spots.LeftOf, "AMCR" => 8192 | Spots.RightOf, "STL" => 65536, "STR" => 32768, _ => Spots.Mask(s) };
    private static Bx[] Faces(string eleven, bool home, out Bx lawn)
    {
        var f = MatchStages.Start(); var s = f.Now.Of(home); s.Men.Clear(); int no = 1; foreach (string p in eleven.Split(' ')) { var q = p.Split('='); s.Men.Add(new NowMan { No = no++, Pos = At(q[0]), Home = home, Shirt = q.Length > 1 ? q[1] : "Jansen", P = new Named { Name = "A" } }); }
        var page = new Bx { W = 900, H = 900 }; MatchGrid.Shape(page, f, home ? "hshape" : "ashape", home, 0, 0, 312, 178); lawn = page.Kids[0].Kids.First(k => k.Sig == "lawn"); return lawn.Kids.Where(k => k.Do?.StartsWith("man:") == true).ToArray();
    }
    private const string Palace = "GK=Keller WBL=Chilwell DML=Massengo DMR=Timber DCL=Ahanor DC=Chaloupek DCR=Mingueza MR=Osorio AMCL=Mora AMCR=Kamada ST=Larsen";

    [Theory, InlineData(true), InlineData(false)]
    public void The_owners_lopsided_eleven_stands_as_on_the_large_one(bool home)
    {
        var m = Faces(Palace, home, out var b); float X(int i) => m[i].X + m[i].W / 2; float Y(int i) => m[i].Y + 20;
        Assert.True(Y(7) > b.H * 0.8f, "Osorio is wide on the right"); Assert.True(X(7) > X(3) && X(7) < X(8)); Assert.True(Y(1) < b.H * 0.2f, "Chilwell is wide on the left"); Assert.True(X(1) < X(2) - 2 && X(1) > X(4) + 2, "and deeper than the two beside him");
        Assert.Equal(X(2), X(3), 1f); Assert.True(Y(1) < Y(2) && Y(2) < Y(3)); Assert.Equal(X(8), X(9), 1f); Assert.All(b.Kids.Where(k => k.Narrow && k.Text != null), k => Assert.False(int.TryParse(k.Text, out _), k.Text));
    }

    // Across exactly as on the large one, but for the edge; along in the same order, and not far off
    [Theory, InlineData(Palace), InlineData("GK DR DCL DCR DL MR MCL MCR ML STL STR"), InlineData("GK DR DCL DCR DL DM MCL MCR AMR AML ST"), InlineData("GK WBR DCL DC DCR WBL MCL MC MCR STL STR"), InlineData("GK DR DCL DC DCR DL DM AMCL AMC AMCR ST"), InlineData("GK DR DCL DCR DL DM ML MCR AMR AMC ST"), InlineData("GK DCL DC DCR WBR DM MCL MCR AML STL STR"), InlineData("GK DR DCL DCR DL DML DMR MR AMC AML ST")]
    public void Every_formation_has_the_large_ones_places(string eleven)
    {
        var m = Faces(eleven, true, out var b); var f = MatchStages.Start(); var large = MatchWide.Places(eleven.Split(' ').Select(p => new NowMan { Pos = At(p.Split('=')[0]) }).ToList());
        for (int i = 0; i < 11; i++)
        {
            float y = (m[i].Y + (m[i].H + 14) / 2) / b.H, x = (m[i].X + m[i].W / 2) / b.W; Assert.True(Math.Abs(y - large[i].Across) < 0.045f, $"{i} across: {y:0.00}, {large[i].Across:0.00}"); Assert.True(Math.Abs(x - large[i].Along) < 0.13f, $"{i} along: {x:0.00}, {large[i].Along:0.00}");
            for (int j = 0; j < 11; j++) if (large[i].Along < large[j].Along - 0.001f) Assert.True(m[i].X <= m[j].X, $"{i} behind {j}");
        }
    }

    // FM's numbers for body language, as its logs have them
    [Theory, InlineData(2, 4), InlineData(3, 4), InlineData(12, 2), InlineData(13, 2), InlineData(14, 3), InlineData(18, 1), InlineData(19, 1), InlineData(21, 0), InlineData(22, 0), InlineData(-1, 2)]
    public void Body_language_is_one_of_five(int level, int way) => Assert.Equal(way, MatchGrid.Felt(level));
}
