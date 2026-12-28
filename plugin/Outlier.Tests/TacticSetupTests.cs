using System;
using System.Collections.Generic;
using System.Linq;
using Outlier;
using Xunit;
using Rule = Outlier.TacticSetupRule;

// Create New Tactic: the formations' places, who each position is natural to, who moves without the ball, and the box at the right laid out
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

    private static Rule.Person P(string name, string plays, double stars, string natural = null) => new() { P = new Named(name), Can = Posn.Parse(plays), Nat = natural == null ? 0 : Posn.Parse(natural), Stars = stars };
    private static string Of(IEnumerable<Rule.Person> men) => string.Join(" ", men.Select(p => p.P.Name));

    [Fact]
    public void CoverCountsThoseAPositionIsNaturalTo()
    {
        var squad = new List<Rule.Person> { P("K", "GK", 3, "GK"), P("C1", "D (C)", 2, "D (C)"), P("C2", "D (C)", 4), P("C3", "D (C)", 3, "D (C)"), P("B", "D (RLC)", 5, "D (R)"), P("W", "M/AM (L)", 3, "M/AM (L)"), P("A", "AM (L)", 4, "AM (L)"), P("S", "ST (C)", 4, "ST (C)"), new() };
        var a = Rule.Places(29, ""); var all = Rule.Covers(a, null, squad); Rule.Cover At(int mask) => all.Single(c => c.In == mask);
        Assert.Equal(11, all.Sum(c => c.Places.Count)); Assert.Equal(all.Count, all.Select(c => c.In).Distinct().Count()); Assert.All(all, c => Assert.Equal(c.In, c.Out));
        // the best first; one who can play there but isn't a natural doesn't count, unless FM named no natural position of his
        Assert.Equal("C2 C3 C1", Of(At(16).Men)); Assert.Equal("B", Of(At(4).Men)); Assert.Empty(At(8).Men); Assert.Equal(1, At(8).Short); Assert.Equal(2, At(128).Short); Assert.Equal(0, At(16).Short);
        Assert.Equal(new[] { 2, 1 }, At(16).Places.Select(i => Rule.Each(At(16), i))); Assert.Equal("A W", Of(At(4096).Men));
        Assert.Equal(6, Rule.Filled(all));                 // keeper, two centre-backs, right back, left wing, striker
        // without the ball: natural to him in both
        var both = Rule.Covers(a, Rule.Partner(a, Rule.Places(3, "")), squad); Assert.Equal("W", Of(both.Single(c => c.In == 4096 && c.Out == 512).Men)); Assert.Equal(11, both.Sum(c => c.Places.Count));
        // two strikers with sides of their own are strikers
        var two = Rule.Covers(new[] { 32768, 65536 }, null, squad); Assert.Equal(2, Assert.Single(two).Places.Count); Assert.Equal("S", Of(two[0].Men)); Assert.Equal(new[] { 1, 0 }, two[0].Places.Select(i => Rule.Each(two[0], i)));
        Assert.Equal(0, Rule.Filled(Rule.Covers(a, null, new List<Rule.Person>())));
    }

    [Fact]
    public void EveryPlaceIsInOneCover()
    {
        var squad = Enumerable.Range(0, 40).Select(i => P("P" + i, new[] { "GK", "D (C)", "D/WB (RL)", "DM, M (C)", "AM (RLC)", "ST (C)", "M (RL)" }[i % 7], i % 9 / 2.0)).ToList();
        foreach (int id in Rule.Numbers) foreach (int? to in new int?[] { null, 3, 15 })
        {
            var a = Rule.Places(id, ""); var all = Rule.Covers(a, to is { } o ? Rule.Partner(a, Rule.Places(o, "")) : null, squad);
            Assert.Equal(Enumerable.Range(0, 11), all.SelectMany(c => c.Places).OrderBy(i => i)); Assert.All(all, c => Assert.Equal(c.Men.Count, c.Places.Sum(i => Rule.Each(c, i)))); Assert.InRange(Rule.Filled(all), 0, 11);
        }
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

    // Every page in every room: nothing outside its box, no word cut, no two positions' names on each other
    [Theory, MemberData(nameof(Rooms))]
    public void NothingIsCut(float w, float h)
    {
        string[] names = { "Aleksandar Hudson-Odoi", "Ab", "Sokratis Papastathopoulos", "Alex Oxlade-Chamberlain", "Pierre-Emerick Aubameyang", "Ronaldinho" };
        string[] plays = { "GK", "D (C)", "D/WB (L)", "D/WB (R)", "DM, M (C)", "AM (RL)", "ST (C)", "M (RL)", "AM (C)" };
        var squad = Enumerable.Range(0, 54).Select(i => P(names[i / 9], plays[i % plays.Length], 3)).ToList();      // each position has every name
        var ids = Rule.Numbers.ToList();
        foreach (bool few in new[] { false, true }) foreach (int id in ids)
            foreach (int? other in new int?[] { null, 15, 3, 65 })
            {
                var a = Rule.Places(id, ""); var b = other is { } o ? Rule.Partner(a, Rule.Places(o, "")) : null;
                var page = TacticSetupPlan.Page(new() { With = b == null, In = a, Out = b, Squad = few ? squad.Take(7).ToList() : squad, InName = "4-1-4-1 DM Asymmetric AM (R)", OutName = "4-2-3-1 DM AM Wide" }, w, h);
                string at = $"{id}/{other} in {w}x{h}";
                Assert.Equal(new[] { "pitch", "marks", "side" }, page.Kids.Select(k => k.Key));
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
                Inside(TacticSetupPlan.Says(name, 96, 184, on), name);
        }
        Assert.Empty(TacticSetupPlan.Says((Rule.Style)null, 149, 80, false).Kids[0].Kids ?? new()); Inside(TacticSetupPlan.Key(360, 36), "the key");
    }

    [Theory]
    [InlineData("4-2-3-1 DM Wide", "4-2-3-1", "DM Wide")]
    [InlineData("4-4-1-1 2 DM", "4-4-1-1", "2 DM")]
    [InlineData("4-4-2", "4-4-2", "")]
    [InlineData("4 \u2013 4 \u2013 2 Raute", "4\u20134\u20132", "Raute")]
    [InlineData("Mit Raute", "Mit Raute", "")]
    [InlineData(null, "", "")]
    public void AFormationsNameInTwo(string name, string lines, string kind) => Assert.Equal((lines, kind), Rule.Halves(name));

    // Before one is chosen: the first recommended in the whole box, under its name
    [Fact]
    public void TheFirstRecommendedFillsTheBox()
    {
        foreach (int id in Rule.Numbers)
            foreach (bool with in new[] { true, false })
            {
                var a = Rule.Places(id, ""); var l = new TacticSetupPlan.Look { With = with, In = a, Out = with ? null : Rule.Partner(a, Rule.Places(3, "")), InName = "4-1-4-1 DM Asymmetric AM (R)", OutName = "4-4-2" };
                var page = TacticSetupPlan.First(l, 712, 790); Inside(page, id.ToString()); Assert.Equal(new[] { "pitch", "marks", "side", "name" }, page.Kids.Select(k => k.Key));
            }
    }

    // A position that changes stands with both its names, any other once; a position too thin says how many more it needs
    [Fact]
    public void TheListSaysWhatIsMissing()
    {
        var a = Rule.Places(29, ""); var squad = new List<Rule.Person> { P("K", "GK", 3), P("C", "D (C)", 3), P("S", "ST (C)", 3) };
        IEnumerable<Bx> In(Bx b) => (b.Kids ?? new()).SelectMany(k => In(k).Prepend(k));
        List<string> Of(int? to) => In(TacticSetupPlan.Page(new() { With = to == null, In = a, Out = to is { } o ? Rule.Partner(a, Rule.Places(o, "")) : null, Squad = squad }, 680, 724).Kids[2]).Select(k => k.Text).Where(t => t != null).ToList();
        var with = Of(null); Assert.Contains("3/11", with); Assert.Contains("1 more needed", with); Assert.Equal(6, with.Count(t => t == "None")); Assert.DoesNotContain("/", with);
        Assert.Equal(4, Of(3).Count(t => t == "/")); Assert.DoesNotContain("/", Of(29));
    }
}
