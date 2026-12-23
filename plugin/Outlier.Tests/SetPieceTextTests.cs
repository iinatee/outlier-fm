using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;

public class SetPieceTextTests
{
    private static Insight.Plan Plan(string title, string x, string y, IEnumerable<(float X, float Y)> clubs, int own = 0, float played = float.NaN)
    {
        var pts = clubs.Select((c, i) => new Insight.Pt { X = c.X, Y = c.Y, Own = i == own, Name = "Club " + i, Played = played }).ToList();
        var p = Insight.Choose(title, x, y, true, pts);
        p.Games = played;
        return p;
    }

    private static Insight.Plan Goals(int own, float played, params (float, float)[] c) => Plan("Goals from Set Pieces", "Set piece goals scored", "Set piece goals against", c, own, played);
    private static Insight.Plan Crosses(bool opp, int own, params float[] xa) => Plan("Set Piece Efficiency", (opp ? "Opposition " : "") + "Expected Set Piece Assists per game",
        (opp ? "Opposition " : "") + "Crosses from Set Pieces per Game", xa.Select(v => (v / 10f, 10f)), own);

    [Fact]
    public void AsDrawn()
    {
        var opp = SetPieceText.Contacts(false, new[] { 19f, 6f, 100f });
        Assert.Equal("Best at the far post (100%), weakest in the centre (6%). A zone you rarely use can read 0% or 100% by chance.", opp.Says);
        Assert.Equal("First to the ball: their box", opp.Name);
        var own = SetPieceText.Contacts(true, new[] { 100f, 92f, 100f });
        Assert.Equal("You win nearly all of them. The centre is the lowest, at 92%.", own.Says);
        Assert.Equal("First to the ball: our box", own.Name);
        var g = SetPieceText.Of(Goals(0, 9f, (4, 0), (3, 1), (2, 1), (1, 1), (0, 1), (0, 3)), 9f).Value;
        Assert.Equal("4 scored and 0 conceded, the best difference of the 6. It is still early, so one goal moves clubs a long way.", g.Says);
        var d = SetPieceText.Of(Crosses(true, 0, 0.02f, 0.5f, 1f, 1.2f, 1.3f, 1.4f), float.NaN).Value;
        Assert.Equal("0.0 against a league average of 0.9, the best of the 6: their crosses have led to next to nothing.", d.Says);
        Assert.EndsWith("Lower is better.", d.Shows);
    }

    [Theory]
    [InlineData(0f, 0f, 0f, "Your players haven't been first to the ball in any zone yet.")]
    [InlineData(100f, 100f, 100f, "You have reached every one of them first.")]
    [InlineData(40f, 40f, 40f, "The same in all three zones: 40%.")]
    [InlineData(30f, 20f, 30f, "Best at both posts (30%), weakest in the centre (20%). They reach more of your deliveries first than you do.")]
    [InlineData(55f, 55f, 20f, "Best at the near post and in the centre (55%), weakest at the far post (20%).")]
    public void OtherBoxes(float a, float b, float c, string says)
    {
        var n = SetPieceText.Contacts(false, new[] { a, b, c });
        Assert.Equal(says, n.Says);
    }

    [Fact]
    public void NoFiguresYet()
    {
        Assert.StartsWith("Nothing yet", SetPieceText.Contacts(true, new float[0]).Says);
        Assert.Equal("", SetPieceText.Contacts(null, new[] { 1f, 2f }).Says);
        Assert.Null(SetPieceText.Of(null, 3f));
    }

    [Fact]
    public void BadAndLevelClubs()
    {
        var c = new (float, float)[] { (4, 0), (3, 1), (2, 1), (1, 1), (0, 3), (0, 3) };
        Assert.Equal("0 scored and 3 conceded, the joint worst difference of the 6.", SetPieceText.Of(Goals(5, 30f, c), 30f).Value.Says);
        Assert.Equal("3 scored and 1 conceded, the 2nd best difference of the 6.", SetPieceText.Of(Goals(1, float.NaN, c), float.NaN).Value.Says);
        var level = Enumerable.Repeat((0f, 0f), 6).ToArray();
        Assert.Equal("-3", SetPieceText.Of(Goals(5, 30f, c), 30f).Value.Value); Assert.Equal("+2", SetPieceText.Of(Goals(1, 30f, c), 30f).Value.Value);
        Assert.StartsWith("0 scored and 0 conceded, level with every other club. It is still early", SetPieceText.Of(Goals(2, 0f, level), 0f).Value.Says);
        Assert.EndsWith("the worst of the 6. Rivals get more from their crosses than against an average side.", SetPieceText.Of(Crosses(true, 5, 0.5f, 0.6f, 0.7f, 0.8f, 0.9f, 2f), 5f).Value.Says);
        Assert.EndsWith("the best of the 6. Your crosses give better chances than an average side's.", SetPieceText.Of(Crosses(false, 5, 0.5f, 0.6f, 0.7f, 0.8f, 0.9f, 2f), 5f).Value.Says);
    }

    // The room under a graph is two lines of about 65 letters for each part (setpieces.py, ultrawide.uss)
    [Fact]
    public void EveryPartFitsTwoLines()
    {
        var all = new List<SetPieceText.Note>();
        float[] v = { 0, 6, 33.3f, 50, 72.5f, 88.8f, 100 };
        foreach (var a in v) foreach (var b in v) foreach (var c in v) foreach (var own in new bool?[] { true, false, null }) all.Add(SetPieceText.Contacts(own, new[] { a, b, c }));
        for (int own = 0; own < 18; own++)
        {
            var f = Enumerable.Range(0, 18).Select(i => 0.3f + i / 2 * 0.2f).ToArray();
            foreach (var opp in new[] { true, false }) all.Add(SetPieceText.Of(Crosses(opp, own, f), 5f).Value);
            all.Add(SetPieceText.Of(Goals(own, 5f, Enumerable.Range(0, 18).Select(i => ((float)(28 - i / 2), 12f)).ToArray()), 5f).Value);
        }
        foreach (var n in all) foreach (var s in new[] { n.Shows, n.Says }) Assert.True(s.Length <= 134, s.Length + ": " + s);
    }
}
