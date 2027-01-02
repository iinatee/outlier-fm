using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;

// The board in the header of his own club's page (ClubBoard): what goes where at every width and with every name, and what FM's numbers for a request mean
public class ClubBoardTests
{
    private static IEnumerable<Bx> All(Bx b) => (b.Kids ?? new()).SelectMany(k => new[] { k }.Concat(All(k)));
    private static ClubFacts Club(string name = null, BoardFacts board = null) { var f = Clubs.Palace(); if (name != null) { f.Club.Name = name; f.Club.Raw = name; } if (board != null) f.Board = board; return f; }

    public static IEnumerable<object[]> Headers() =>
        from name in new[] { "Arsenal", "Crystal Palace", "Borussia M\u00f6nchengladbach", "Club Social y Deportivo Defensa y Justicia de Florencio Varela" }
        from w in new[] { 1980f, 2061.5f, 2257.5f, 2600f } from kits in new[] { 0, 2, 3 } from board in new[] { "full", "none", "empty", "long" } select new object[] { name, w, kits, board };

    [Theory, MemberData(nameof(Headers))]
    public void TheBoardHasItsPlaceAndNothingIsCut(string name, float w, int kits, string board)
    {
        var f = Club(name); var d = f.Board;
        if (board == "none") { d.Asked.Clear(); d.Advice = -1; }
        if (board == "empty") f.Board = d = new BoardFacts();
        if (board == "long") { d.Budget = "\u2212\u20ac1,234.56M"; d.Wages = "\u20ac1,234,567 p/w"; d.Advice = 128; d.Asked[0].Name = "Increase Junior Coaching and Youth Recruitment Budget"; d.Asked[0].Said = "Rejected by the board"; }
        for (int i = 0; i < 3; i++) f.Kits[i] = i < kits ? new Kit { Back = 1, Fore = 2 } : null;
        var page = ClubPlan.Build(f, w, 889f); var b = page.Kids.Single(k => k.Key == "banner"); var t = page.Kids.Single(k => k.Key == ClubBoard.Key); var deals = page.Kids.Single(k => k.Key == "transfers");
        var frames = b.Kids.Where(k => k.Y == 8 && k.H == 96).Append(t).OrderBy(k => k.X).ToList();
        for (int i = 1; i < frames.Count; i++) Assert.InRange(frames[i].X - frames[i - 1].X - frames[i - 1].W, 7.5f, 12.5f);       // one beside the other, nothing empty between them
        Assert.Equal(deals.X + deals.W, frames[^1].X + frames[^1].W, 0.6f);
        Assert.True(frames[0].X > b.Kids.Where(k => k.Text == name).Max(k => k.X + k.W), "over the club's name");
        // the grade and the requests are always there, and FM's own button lies over ours
        Assert.Contains(t.Kids, k => k.Do == "go:vision"); Assert.Contains(t.Kids, k => k.Do == "board:asked"); Assert.Contains(All(t), k => k.Text == ClubBoard.AskText);
        if (board != "empty") { var fm = t.Kids.Single(k => k.Act == d.Ask); Assert.Contains(t.Kids, k => k.Fill == Olr.Main && (k.X, k.Y, k.W, k.H) == (fm.X, fm.Y, fm.W, fm.H)); Assert.True(d.Ask.Bare); }
        Assert.DoesNotContain(All(page), k => k.Do == "fm");
        foreach (var k in All(t).Where(k => k.Text != null && !k.Wrap)) Assert.True(k.W >= Sheet.Wide(k.Text, k.Size, k.Bold), $"{k.Text} is cut: {k.W}");
        foreach (var k in All(t).Where(k => k.Wrap)) Assert.True(k.H >= FeedbackPlan.Lines(k.Text, k.Size, k.W) * FeedbackPlan.Line(k.Size), $"{k.Text} is cut");
        Inside(t);
        var side = t.Kids.Where(k => k.W > 1 && k.Act == null).OrderBy(k => k.X).ToList();
        for (int i = 0; i < side.Count; i++) for (int j = i + 1; j < side.Count; j++)
        {
            var (p, q) = (side[i], side[j]); if (q.FillA == 0.55f) continue;       // the veil over a button that can't be pressed
            Assert.False(p.X + 0.5f < q.X + q.W && q.X + 0.5f < p.X + p.W && p.Y + 2 < q.Y + q.H && q.Y + 2 < p.Y + p.H, $"{p.Text ?? p.Do} and {q.Text ?? q.Do} lie over each other");
        }
    }
    private static void Inside(Bx b) { foreach (var k in b.Kids ?? new()) { Assert.True(k.X >= -1.1f && k.Y >= -1.1f && k.X + k.W <= b.W + 0.6f && k.Y + k.H <= b.H + 0.6f, $"{k.Text ?? k.Do}: {k.X},{k.Y} {k.W}x{k.H} in {b.W}x{b.H}"); Inside(k); } }

    [Theory]
    [InlineData(1980f, 800f)] [InlineData(2061.5f, 889f)] [InlineData(2600f, 900f)]
    public void TheListOfRequestsIsOnThePageAndWhole(float w, float h)
    {
        var f = Club(); var d = f.Board; for (int i = 0; i < 9; i++) d.Asked.Add(new BoardAsk { Name = "Increase Junior Coaching and Youth Recruitment Budget", Made = (2026, 11, 28), Over = (2027, 11, 28), Said = "An answer that takes some more words to say", Result = -1 });
        var page = ClubPlan.Build(f, w, h); var over = ClubBoard.Asked(f, page); Assert.Equal("menu", over.Key); page.Add(over); Inside(over);
        foreach (var k in All(over).Where(k => k.Text != null)) Assert.True(k.Wrap ? k.H >= FeedbackPlan.Lines(k.Text, k.Size, k.W) * FeedbackPlan.Line(k.Size) - 4 : k.W >= Sheet.Wide(k.Text, k.Size), $"{k.Text} is cut");
        Assert.Equal(12, All(over).Count(k => k.Text == "1 Mar 2027" || k.Text == "12 Jan 2027" || k.Text == "4 Dec 2026" || k.Text == "28 Nov 2026"));
        Assert.Equal("board:shut", over.Do); Assert.Equal("menu:stay", over.Kids.Single().Do);
    }

    // Until FM has said so, there are not "none"
    [Fact]
    public void WhatFmHasNotSaidIsNotCalledNone()
    {
        var f = Club(board: new BoardFacts()); var page = ClubPlan.Build(f, 2061.5f, 889f); var said = All(page.Kids.Single(k => k.Key == ClubBoard.Key)).Concat(All(ClubBoard.Asked(f, page))).Where(k => k.Text != null).Select(k => k.Text).ToList();
        Assert.DoesNotContain("None yet", said); Assert.DoesNotContain("No requests yet", said); Assert.DoesNotContain("0", said);
        f.Board.AskedIn = true; page = ClubPlan.Build(f, 2061.5f, 889f); said = All(page.Kids.Single(k => k.Key == ClubBoard.Key)).Concat(All(ClubBoard.Asked(f, page))).Where(k => k.Text != null).Select(k => k.Text).ToList();
        Assert.Contains("None yet", said); Assert.Contains("No requests yet", said);
    }

    // The board is his own club's alone; where it can't be read, the way to FM's page is there again
    [Fact]
    public void WithoutTheBoardThePageIsAsItWas()
    {
        var f = Club(); f.Board = null; f.Home = true; Assert.Contains(All(ClubPlan.Build(f, 2061.5f, 889f)), k => k.Do == "fm");
        f.Home = false; var page = ClubPlan.Build(f, 2061.5f, 889f); Assert.DoesNotContain(All(page), k => k.Do == "fm"); Assert.DoesNotContain(page.Kids, k => k.Key == ClubBoard.Key); Assert.Null(ClubBoard.Asked(f, page));
    }

    [Fact]
    public void WhatTheBoardSaysIsWholeOnItsCard()
    {
        var d = Clubs.Palace().Board; for (int i = 0; i < 9; i++) d.Points.Add(($"Point {i}, which takes a good few words more to say than there is room for in a single line of the card", i % 2 == 0));
        var c = ClubBoard.Says(d); Inside(c); Assert.InRange(c.H, 200, 780);
        foreach (var k in All(c).Where(k => k.Text != null)) Assert.True(k.Wrap ? k.H >= FeedbackPlan.Lines(k.Text, k.Size, k.W) * FeedbackPlan.Line(k.Size) : k.W >= Sheet.Wide(k.Text, k.Size, k.Bold) * (k.Narrow ? 0.9f : 1), $"{k.Text} is cut");
        Inside(ClubBoard.Says(new BoardFacts()));
    }

    [Theory]
    [InlineData(0, 0)] [InlineData(1, -1)] [InlineData(2, -1)] [InlineData(3, 0)] [InlineData(4, 0)] [InlineData(5, 1)] [InlineData(6, 0)] [InlineData(9, 0)]
    public void HowARequestStands(double state, int want) => Assert.Equal(want, BoardRule.Result(state));

    [Theory]
    [InlineData("Advice Insights (7)", 7)] [InlineData("Items (33)", 33)] [InlineData("Advice", -1)] [InlineData("(0)", 0)] [InlineData(null, -1)] [InlineData("(2026/27)", -1)]
    public void HowManyFmSays(string s, int want) => Assert.Equal(want, BoardRule.Counted(s));

    [Fact]
    public void ANewReadingTakesThePlaceOnlyWithSomethingNewAndNothingLost()
    {
        BoardFacts a = Clubs.Palace().Board, b = Clubs.Palace().Board; Assert.Equal(BoardRule.Sign(a), BoardRule.Sign(b));
        b.Advice = 3; Assert.Equal(BoardRule.Sign(a), BoardRule.Sign(b));                        // (comes from FM's button, later)
        b.Asked[0].Result = 1; Assert.NotEqual(BoardRule.Sign(a), BoardRule.Sign(b)); Assert.False(BoardRule.Less(b, a));
        b.Ask = null; Assert.True(BoardRule.Less(b, a)); Assert.False(BoardRule.Less(a, b)); Assert.False(BoardRule.Less(b, null));
        Assert.True(BoardRule.Less(new BoardFacts(), a));
    }

    [Fact]
    public void ADayIsSaidShort()
    {
        Assert.Equal("1 Mar", BoardRule.Day((2027, 3, 1), false)); Assert.Equal("1 Mar 2027", BoardRule.Day((2027, 3, 1), true)); Assert.Equal("", BoardRule.Day(default, true));
        Assert.True(BoardRule.Number((2027, 1, 2)) > BoardRule.Number((2026, 12, 31)));
    }
}
