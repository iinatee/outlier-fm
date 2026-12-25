using System;
using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;
using Rule = Outlier.TacticSetupRule;

// Create New Tactic: the formations' places, the best eleven, who moves without the ball, and the box at the right laid out
public class TacticSetupTests
{
    [Fact]
    public void EveryFormationHasElevenPlaces()
    {
        foreach (int id in Rule.Numbers)
        {
            var m = Rule.Places(id, ""); Assert.Equal(11, m.Length); Assert.Equal(1, m.Count(x => x == 1)); Assert.NotEqual("", Spots.Shape(m));
            var at = Spots.Place(m); for (int i = 0; i < 11; i++) for (int j = 0; j < i; j++) Assert.True(Math.Abs(at[i].X - at[j].X) + Math.Abs(at[i].Y - at[j].Y) > 0.06f, $"{id}: two in one place");
            Assert.All(at, p => { Assert.InRange(p.X, 0.05f, 0.95f); Assert.InRange(p.Y, 0.05f, 0.95f); });
        }
    }

    [Theory]
    [InlineData(21, "4-2-3-1 Wide", true)]
    [InlineData(4, "4-3-3 DM Wide", true)]              // a holding midfielder and two before him
    [InlineData(7, "4-4-2 Diamond Narrow", true)]
    [InlineData(22, "4-4-2 2DM", true)]
    [InlineData(15, "5-4-1 Diamond WB", true)]
    [InlineData(51, "4-2-4-0 DM Wide", true)]
    [InlineData(21, "4-4-2", false)]                    // FM's numbers changed: not drawn as something else
    [InlineData(3, "5-3-2", false)]
    [InlineData(3, "Mit Raute", true)]                  // a name without figures says nothing against it
    [InlineData(999, "4-4-2", false)]
    public void APlaceIsOnlyShownWhereTheNameAgrees(int id, string name, bool shown) => Assert.Equal(shown, Rule.Places(id, name) != null);

    [Theory]
    [InlineData("4-2-3-1 DM AM Wide", "4231")]
    [InlineData("4\u20134\u20132", "442")]
    [InlineData("3-1-3-1-2 DM", "31312")]
    [InlineData("4-4-1-1 2DM", "4411")]
    [InlineData("Blank", "")]
    [InlineData(null, "")]
    public void DigitsOfAName(string name, string digits) => Assert.Equal(digits, string.Concat(Rule.Digits(name)));

    [Fact]
    public void AnUnknownOneShowsItsNamesLines()
    {
        var d = Rule.Dots(23, "4-3-1-2"); Assert.Equal(11, d.Length); Assert.Equal(new[] { 1, 4, 3, 1, 2 }, d.GroupBy(p => p.Y).OrderByDescending(g => g.Key).Select(g => g.Count()));
        Assert.All(d, p => { Assert.InRange(p.X, 0.05f, 0.95f); Assert.InRange(p.Y, 0.05f, 0.95f); });
        Assert.Null(Rule.Dots(23, "")); Assert.Null(Rule.Dots(23, "4-3-3-2"));
    }

    private static Rule.Person P(string name, string plays, double stars) => new() { P = new Named(name), Can = Posn.Parse(plays), Best = Posn.First(plays), Stars = stars };

    [Fact]
    public void TheBestElevenIsTheBestOfAll()
    {
        // the better man on the right is the only one for the left: he goes there
        var squad = new List<Rule.Person> { P("Both", "D (RL)", 4), P("Right", "D (R)", 3), P("Keeper", "GK", 2), P("Spare", "D (R)", 2.5) };
        var got = Rule.Eleven(squad, new[] { 1, 4, 8 });
        Assert.Equal(new[] { "Keeper", "Right", "Both" }, got.Select(p => p.P.Name));
        // a keeper is never an outfield player, nor the other way round
        got = Rule.Eleven(new List<Rule.Person> { P("Keeper", "GK", 5), P("Back", "D (C)", 1) }, new[] { 1, 16, 16 });
        Assert.Equal("Keeper", got[0].P.Name); Assert.Single(got.Skip(1).Where(p => p != null));
        Assert.All(Rule.Eleven(new List<Rule.Person>(), new[] { 1, 4 }), Assert.Null);
        Assert.Null(Rule.Eleven(new List<Rule.Person> { P("Back", "D (C)", 1) }, new[] { 1 })[0]);
    }

    [Fact]
    public void ASquadOfAnySizeIsPlacedOnce()
    {
        var plays = new[] { "GK", "D (C)", "D/WB (L)", "DM, M (C)", "AM (RL)", "ST (C)", "D (R)", "M (RL)", "AM (C)" };
        foreach (int n in new[] { 1, 5, 11, 25, 80 })
        {
            var squad = Enumerable.Range(0, n).Select(i => P("P" + i, plays[i % plays.Length], i % 9 / 2.0)).ToList();
            foreach (int id in Rule.Numbers) { var got = Rule.Eleven(squad, Rule.Places(id, "")).Where(p => p != null).ToList(); Assert.Equal(got.Count, got.Distinct().Count()); }
        }
    }

    [Fact]
    public void DepthCountsThosePlayingThere()
    {
        var squad = new List<Rule.Person> { P("A", "D/WB (L)", 3), P("B", "D (LC)", 3), P("C", "WB (L)", 3) };
        Assert.Equal(2, Rule.Depth(squad, 8)); Assert.Equal(2, Rule.Depth(squad, 64)); Assert.Equal(1, Rule.Depth(squad, 16 | Spots.LeftOf)); Assert.Equal(0, Rule.Depth(squad, 1));
        Assert.Equal(Rule.MostDepth, Rule.Depth(Enumerable.Repeat(squad[0], 9), 8));
    }

    [Fact]
    public void WithoutTheBallEveryoneGoesTheShortestWay()
    {
        var with = Rule.Places(29, ""); var to = Rule.Partner(with, Rule.Places(3, ""));
        string Of(int i) => Spots.Name(with[i]) + "-" + Spots.Name(to[i]);
        Assert.Equal(new[] { "AMC-ST", "AML-ML", "AMR-MR", "DC-DC", "DC-DC", "DL-DL", "DM-MC", "DM-MC", "DR-DR", "GK-GK", "ST-ST" }, Enumerable.Range(0, 11).Select(Of).OrderBy(s => s, StringComparer.Ordinal));
        // the same formation: nobody moves, also not from one side of a pair to the other
        foreach (int id in Rule.Numbers)
        {
            var m = Rule.Places(id, ""); var same = Rule.Partner(m, m); var a = Spots.Place(m); var b = Spots.Place(same);
            for (int i = 0; i < 11; i++) { Assert.Equal(Spots.Plain(m[i]), Spots.Plain(same[i])); Assert.True(Math.Abs(a[i].X - b[i].X) < 0.01f, $"{id}: {Spots.Name(m[i])}"); }
        }
    }

    [Fact]
    public void EveryStyleHasAPictureOnThePitch()
    {
        for (int id = 0; id < 10; id++)
        {
            var s = Rule.StyleOf(id); Assert.NotNull(s); Assert.All(s.Men.Concat(s.Ways.SelectMany(w => w)), v => Assert.InRange(v, 5, 145));
            Assert.Equal(s.Ways.Length, s.Kinds.Length); Assert.All(s.Kinds, k => Assert.Contains(k, "brp"));
            Assert.All(s.Ways, w => Assert.True(w.Length >= 4 && w.Length % 2 == 0));
        }
        Assert.Null(Rule.StyleOf(10)); Assert.Null(Rule.StyleOf(-1));
    }

    public static IEnumerable<object[]> Rooms() => new[] { (680f, 756f), (680f, 724f), (680f, 668f), (680f, 640f), (640f, 700f) }.Select(r => new object[] { r.Item1, r.Item2 });

    // Every page in every room: nothing outside its box, no name cut, no two names on each other
    [Theory, MemberData(nameof(Rooms))]
    public void NothingIsCut(float w, float h)
    {
        string[] names = { "Aleksandar Hudson-Odoi", "Ab", "Sokratis Papastathopoulos", "Alex Oxlade-Chamberlain", "Pierre-Emerick Aubameyang", "Ronaldinho" };
        string[] plays = { "GK", "D (C)", "D/WB (L)", "D/WB (R)", "DM, M (C)", "AM (RL)", "ST (C)", "M (RL)", "AM (C)" };
        var squad = Enumerable.Range(0, 54).Select(i => P(names[i / 9], plays[i % plays.Length], 3)).ToList();      // each position has every name
        var ids = Rule.Numbers.ToList();
        foreach (int id in ids)
            foreach (int? other in new int?[] { null, 15, 3, 65 })
            {
                var a = Rule.Places(id, ""); var b = other is { } o ? Rule.Partner(a, Rule.Places(o, "")) : null;
                var page = TacticSetupPlan.Page(new() { With = b == null, In = a, Out = b, Squad = squad, Men = Rule.Eleven(squad, a), Style = "Fluid Counter-Attack", InName = "4-1-4-1 DM Asymmetric AM (R)", OutName = "4-2-3-1 DM AM Wide" }, w, h);
                string at = $"{id}/{other} in {w}x{h}";
                Assert.Equal(new[] { "pitch", "side" }, page.Kids.Select(k => k.Key));
                Inside(page, at);
                var plates = page.Kids[0].Kids.Where(k => k.H == 20).ToList(); Assert.Equal(11, plates.Count);
                for (int i = 0; i < 11; i++) for (int j = 0; j < i; j++)
                    Assert.False(plates[i].X < plates[j].X + plates[j].W - 0.5f && plates[j].X < plates[i].X + plates[i].W - 0.5f && plates[i].Y < plates[j].Y + 20 && plates[j].Y < plates[i].Y + 20,
                        $"{at}: {plates[i].Kids[0].Text} on {plates[j].Kids[0].Text}");
            }
    }

    private static void Inside(Bx b, string at)
    {
        foreach (var k in b.Kids ?? new())
        {
            Assert.True(k.X >= -0.01f && k.Y >= -0.01f && k.X + k.W <= b.W + 0.5f && k.Y + k.H <= b.H + 0.5f, $"{at}: {k.Text ?? k.Key ?? "a box"} at {k.X:0},{k.Y:0} {k.W:0}x{k.H:0} in {b.W:0}x{b.H:0}");
            if (!string.IsNullOrEmpty(k.Text) && !k.Wrap) { Assert.True(Sheet.Wide(k.Text, k.Size) * (k.Narrow ? TacticSetupPlan.Slim : 1) <= k.W + 1.5f, $"{at}: \"{k.Text}\" {Sheet.Wide(k.Text, k.Size)} in {k.W}"); Assert.True(k.H >= k.Size * 1.35f, $"{at}: {k.Text} is {k.H} high for {k.Size}"); Assert.True(k.Size >= 8, $"{at}: {k.Text} of {k.Size}"); }
            Inside(k, at);
        }
    }

    // What a card says has room in it, whatever the style, the formation and the squad
    [Fact]
    public void ACardsWordsHaveRoom()
    {
        foreach (bool on in new[] { true, false })
        {
            for (int id = 0; id < 10; id++) Inside(TacticSetupPlan.Says(Rule.StyleOf(id), 149, 80, on), Rule.StyleOf(id).Name);
            foreach (string name in new[] { "4-2-3-1 DM Wide", "4-4-2 Diamond Narrow", "4-4-1-1 2 DM", "4-1-4-1 DM Asymmetric AM (R)", "3-1-3-1-2 DM", "4-4-2", "Mit Raute", "" })
                foreach (int? go in new int?[] { null, 0, 1, 10 }) foreach (int? n in new int?[] { null, 0, 11 }) Inside(TacticSetupPlan.Says(name, n, go, go == null, 96, 184, on), name);
        }
        Assert.Empty(TacticSetupPlan.Says(null, 149, 80, false).Kids[0].Kids ?? new()); Inside(TacticSetupPlan.Key(360, 36), "the key");
    }

    [Fact]
    public void HowAFormationSuitsTheSquad()
    {
        // ten good men, two of them strikers and one of those the best of all, and a reserve for every place
        var squad = new List<Rule.Person> { P("K", "GK", 3), P("K2", "GK", 2), P("R", "D (R)", 4), P("L", "D (L)", 4), P("C1", "D (C)", 4), P("C2", "D (C)", 4), P("D1", "DM", 4), P("M1", "M (C)", 4), P("M2", "M (C)", 4),
            P("W", "AM (L)", 4), P("S1", "ST (C)", 5), P("S2", "ST (C)", 4.5), P("r1", "AM (R)", 2), P("r2", "M (RL)", 2), P("r3", "AM (C)", 2), P("r4", "WB (RL)", 1) };
        int In(int id, out string left) { var m = Rule.Places(id, ""); var (n, l) = Rule.Suits(Rule.Eleven(squad, m), m, squad); left = string.Join(" ", l.Select(p => p.P.Name)); return n; }
        // 4-3-3 with a holding midfielder: the second striker has no place, the right winger is a reserve
        Assert.Equal(10, In(4, out var left)); Assert.Equal("S2", left);
        Assert.Equal(9, In(3, out left)); Assert.Equal("D1", left);       // the left winger stands at left midfield, which is not his
        // who shares the last place counts, but isn't said to be left out
        var (all, sure) = Rule.Best(Enumerable.Range(0, 14).Select(i => P("P" + i, "M (C)", i < 6 ? 4 : 3))); Assert.Equal(14, all.Count); Assert.Equal(6, sure.Count);
        Assert.Empty(Rule.Best(new List<Rule.Person>()).All); Assert.Equal((0, 0), (Rule.Suits(new Rule.Person[11], Rule.Places(3, ""), new List<Rule.Person>()).In, Rule.Own(new Rule.Person[11], Rule.Places(3, ""))));
        Assert.Equal(1, Rule.Own(new[] { P("C", "D (C)", 3), P("S", "ST (C)", 3) }, new[] { 16 | Spots.LeftOf, 8 }));
    }

    [Theory]
    [InlineData("4-2-3-1 DM Wide", "4-2-3-1", "DM Wide")]
    [InlineData("4-4-1-1 2 DM", "4-4-1-1", "2 DM")]
    [InlineData("4-4-2", "4-4-2", "")]
    [InlineData("4 \u2013 4 \u2013 2 Raute", "4\u20134\u20132", "Raute")]
    [InlineData("Mit Raute", "Mit Raute", "")]
    [InlineData(null, "", "")]
    public void AFormationsNameInTwo(string name, string lines, string kind) => Assert.Equal((lines, kind), Rule.Halves(name));

    [Fact]
    public void HowManyChangePosition()
    {
        var a = Rule.Places(29, ""); Assert.Equal(0, Rule.Moves(a, Rule.Partner(a, a))); Assert.Equal(5, Rule.Moves(a, Rule.Partner(a, Rule.Places(3, ""))));
    }

    // Before one is chosen: the first recommended in the whole box, under its name
    [Fact]
    public void TheFirstRecommendedFillsTheBox()
    {
        foreach (int id in Rule.Numbers)
            foreach (bool with in new[] { true, false })
            {
                var a = Rule.Places(id, ""); var l = new TacticSetupPlan.Look { With = with, Only = true, In = a, Out = with ? null : Rule.Partner(a, Rule.Places(3, "")), Men = new Rule.Person[11], InName = "4-1-4-1 DM Asymmetric AM (R)", OutName = "4-4-2" };
                var page = TacticSetupPlan.First(l, 712, 790); Inside(page, id.ToString()); Assert.Equal(new[] { "pitch", "side", "name" }, page.Kids.Select(k => k.Key));
                Assert.Equal(with ? 0 : 1, page.Kids[1].Every().Count(b => b.Text == "Not selected"));
            }
    }

    [Fact]
    public void OnlyThoseWhoChangePositionAreListed()
    {
        var a = Rule.Places(29, ""); var men = new Rule.Person[11];
        int Moves(int to) => TacticSetupPlan.Page(new() { In = a, Out = Rule.Partner(a, Rule.Places(to, "")), Men = men }, 680, 724).Kids[1].Every().SelectMany(k => k.Every()).Count(k => k.Text is "AML" or "AMR" or "AMC" or "DM");
        Assert.Equal(5, Moves(3)); Assert.Equal(0, Moves(29));
    }
}
