using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;

// The Data Hub compares a player with those of the same part of the team (the owner, 1 Jan 2027, on 0.55)
public class GroupRuleTests
{
    [Theory]
    [InlineData("GK", "GK")] [InlineData("CB", "DEF")] [InlineData("FB", "DEF")] [InlineData("DM", "MID")] [InlineData("CM", "MID")] [InlineData("AM", "MID")]
    [InlineData("W", "ATT")] [InlineData("ST", "ATT")] [InlineData("", null)] [InlineData(null, null)]
    public void EachPositionHasItsPart(string pos, string part) => Assert.Equal(part, GroupRule.Of(pos));

    [Fact]
    public void TheWordsNameThePart()
    {
        Assert.Equal(new[] { "goalkeepers", "defenders", "midfielders", "attackers" }, GroupRule.Keys.Select(k => Guards.Group(k)));
        Assert.StartsWith("84 defenders in your league, Eredivisie", Guards.PeerPhrase(84, "DEF", "Eredivisie", true, 300));
    }

    // A full-back's crosses stand out among defenders, centre-backs with them, and not among full-backs alone
    [Fact]
    public void AFullBackIsComparedWithCentreBacksToo()
    {
        int cr = ScoreRule.At("Cr");
        float[] Row(float v) { var r = Enumerable.Repeat(float.NaN, ScoreRule.Raws.Length + 3).ToArray(); r[cr] = v; return r; }
        var cb = Enumerable.Range(0, 20).Select(i => Row(0.01f * i)).ToList(); var fb = Enumerable.Range(0, 20).Select(i => Row(1f + 0.1f * i)).ToList();
        var pool = new PeerPool("", true); pool.Set("FB", fb, ScoreRule.Raws.Length); pool.Set(GroupRule.Of("FB"), cb.Concat(fb).ToList(), ScoreRule.Raws.Length);
        Assert.True(pool.Pct("FB", cr, 1.5f, false) < 40);
        Assert.True(pool.Pct("DEF", cr, 1.5f, false) > 60);
    }
}
